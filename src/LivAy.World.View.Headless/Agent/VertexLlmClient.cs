using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Google.Apis.Auth.OAuth2;

namespace LivAy.World.View.Headless.Agent;

/// <summary>
/// Vertex AI Gemini 호출 (ADC 인증 — 키 파일 없음).
///
/// <b>왜 프록시가 아닌가.</b> D-5의 "backend 프록시 경유"는 **클라이언트에 자격증명을
/// 두지 않기 위한** 결정이다. 이 클라이언트는 게임이 아니라 **저작 도구**(CLI)가 쓰고,
/// 그것을 돌리는 사람의 머신에는 이미 ADC가 있다(`gcloud auth application-default login`)
/// — 노출될 키가 없으므로 프록시가 해결할 문제 자체가 없다. 런타임에서 LLM을 부르게
/// 되면 그때는 프록시가 맞다.
///
/// <b>순수 부분을 갈라 뒀다.</b> 프롬프트 조립(<see cref="BuildRequestBody"/>)과 응답
/// 해석(<see cref="ExtractJson"/>)은 망 없이 검증된다 — 실제로 깨지는 곳이 거기다.
/// HTTP는 그 사이의 얇은 층이다.
/// </summary>
public sealed class VertexLlmClient : ILlmClient, IDisposable
{
    private const string Scope = "https://www.googleapis.com/auth/cloud-platform";

    private readonly HttpClient _http;
    private readonly string _endpoint;

    public VertexLlmClient(string projectId, string location, string model,
        HttpClient? http = null)
    {
        if (string.IsNullOrEmpty(projectId))
            throw new ArgumentException("project id가 비어 있다", nameof(projectId));
        _endpoint = $"https://{location}-aiplatform.googleapis.com/v1/projects/{projectId}" +
                    $"/locations/{location}/publishers/google/models/{model}:generateContent";
        _http = http ?? new HttpClient();
    }

    /// <summary>
    /// <see cref="ILlmClient"/>가 동기 계약이므로 여기서 기다린다. 저작 도구(CLI)라
    /// 블로킹이 문제되지 않는다 — 런타임 경로에는 이 클라이언트가 없다.
    /// </summary>
    public LlmResult Complete(LlmRequest request)
    {
        try
        {
            return CompleteAsync(request).GetAwaiter().GetResult();
        }
        catch (Exception e)
        {
            return new LlmResult { Error = e.Message };
        }
    }

    private async Task<LlmResult> CompleteAsync(LlmRequest request)
    {
        var credential = (await GoogleCredential.GetApplicationDefaultAsync())
            .CreateScoped(Scope);
        string token = await credential.UnderlyingCredential
            .GetAccessTokenForRequestAsync(Scope);

        using var content = new StringContent(
            BuildRequestBody(request).ToJsonString(), Encoding.UTF8, "application/json");
        using var message = new HttpRequestMessage(HttpMethod.Post, _endpoint) { Content = content };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _http.SendAsync(message);
        string body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
            return new LlmResult { Error = $"vertex {(int)response.StatusCode}: {body}" };

        return ExtractJson(body);
    }

    /// <summary>
    /// 프롬프트 조립. **JSON만 돌려주도록 강제한다** (`responseMimeType`) — 산문이 섞이면
    /// 파싱이 깨지고, 그 실패는 저작 시점에 사람 시간을 먹는다.
    /// 세계 지도와 등장인물은 <see cref="LlmRequest.Context"/>에 이미 담겨 온다.
    /// </summary>
    public static JsonObject BuildRequestBody(LlmRequest request)
    {
        string instruction =
            "너는 서사 장면을 격자 세계에 배치한다. 주어진 지역 목록에서 하나를 고르고, " +
            "등장인물마다 칸 좌표를 정해라. 규칙: (1) blocked에 있는 칸을 쓰지 않는다. " +
            "(2) width/height 범위 안에만 둔다. (3) possessed=true인 인물에게는 좌표를 " +
            "주지 않는다 — 그 인격은 숙주의 몸 안에 있어 자기 몸이 없다. " +
            "(4) 두 인물을 같은 칸에 두지 않는다.";

        return new JsonObject
        {
            ["contents"] = new JsonArray
            {
                new JsonObject
                {
                    ["role"] = "user",
                    ["parts"] = new JsonArray
                    {
                        new JsonObject { ["text"] = instruction },
                        new JsonObject { ["text"] = $"장면: {request.Goal}" },
                        new JsonObject { ["text"] = request.Context.ToJsonString() },
                    },
                },
            },
            ["generationConfig"] = new JsonObject
            {
                ["responseMimeType"] = "application/json",
                // 저작 시점 산출물이므로 재현성 쪽에 둔다 — 같은 의도가 매번 크게 다른
                // 배치를 내면 검수가 의미를 잃는다.
                ["temperature"] = 0.2,
            },
        };
    }

    /// <summary>
    /// Vertex 응답 봉투에서 JSON을 꺼낸다. 여기가 실제로 깨지는 곳이다 —
    /// 후보가 비거나(안전 필터), 텍스트가 JSON이 아니거나, 봉투 모양이 바뀐다.
    /// </summary>
    public static LlmResult ExtractJson(string responseBody)
    {
        JsonObject root;
        try
        {
            root = (JsonObject)JsonNode.Parse(responseBody)!;
        }
        catch (Exception e)
        {
            return new LlmResult { Error = $"vertex 응답이 JSON이 아니다: {e.Message}" };
        }

        var candidates = root["candidates"]?.AsArray();
        if (candidates == null || candidates.Count == 0)
        {
            // 안전 필터에 걸리면 후보가 비고 이유만 온다. 삼키면 "LLM이 이상하다"로만 보인다.
            string? reason = (string?)root["promptFeedback"]?["blockReason"];
            return new LlmResult
            {
                Error = reason == null ? "vertex 응답에 후보가 없다" : $"vertex 차단: {reason}",
            };
        }

        string? text = (string?)candidates[0]?["content"]?["parts"]?[0]?["text"];
        if (string.IsNullOrEmpty(text))
            return new LlmResult { Error = "vertex 응답에 텍스트가 없다" };

        try
        {
            return new LlmResult
            {
                Json = (JsonObject)JsonNode.Parse(text)!,
                TokensIn = (int?)root["usageMetadata"]?["promptTokenCount"] ?? 0,
                TokensOut = (int?)root["usageMetadata"]?["candidatesTokenCount"] ?? 0,
            };
        }
        catch (Exception e)
        {
            return new LlmResult { Error = $"모델이 JSON이 아닌 것을 냈다: {e.Message}" };
        }
    }

    public void Dispose() => _http.Dispose();
}
