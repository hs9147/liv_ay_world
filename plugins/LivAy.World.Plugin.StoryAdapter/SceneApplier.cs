using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Plugin.StoryAdapter
{
    // ── ScenePayload (schemas/story-adapter/scene-payload.schema.json) ──
    // JSON 파싱은 앱 셸이 한다 — 이 어셈블리는 POCO만 다룬다 (D-10).

    public sealed class SceneCast
    {
        public string CharacterId = "";
        public string TemplateId = "";
        public bool HasSpawn;
        public GridPos Spawn;
        /// <summary>빙의한 인격이면 숙주의 characterId. <see cref="CastMember.HostCharacterId"/> 참고.</summary>
        public string HostCharacterId = "";
    }

    public sealed class SceneStateDelta
    {
        public string CharacterId = "";
        public int? Joy, Anger, Sorrow, Pleasure;
        public SortedDictionary<string, int> Affinity =
            new SortedDictionary<string, int>(StringComparer.Ordinal);
        public SortedDictionary<string, int> Hostility =
            new SortedDictionary<string, int>(StringComparer.Ordinal);
    }

    public sealed class ScenePayload
    {
        public string SceneId = "";
        public string RegionId = "";
        /// <summary>backend char_links (temp→real 병합). cast 배치보다 먼저 적용된다.</summary>
        public List<(string TempCharacterId, string RealCharacterId)> CharLinks =
            new List<(string, string)>();
        public List<SceneCast> Cast = new List<SceneCast>();
        public List<SceneStateDelta> StateDeltas = new List<SceneStateDelta>();
        public List<(string EventId, int Value)> Progress = new List<(string, int)>();
        public List<(string FlagId, bool Value)> Flags = new List<(string, bool)>();

        /// <summary>월드에서 빠지는 인물. 마지막에 적용된다 — 떠나는 인물도 이 장면의
        /// 상태 변화를 먼저 받아야 한다.</summary>
        public List<string> Exits = new List<string>();
    }

    public sealed class SceneApplyResult
    {
        public string SceneId = "";
        public bool Applied;
        public int CommandsIssued;
        public List<string> SpawnedEntities = new List<string>();
        public List<string> ExitedCharacters = new List<string>();
        public List<string> Warnings = new List<string>();
        public string? ErrorCode;
    }

    /// <summary>
    /// 앱 셸의 진입점 — ScenePayload를 Command 열로 변환해 Bus에 발행한다 (설계서 §10.1 ②).
    /// 모든 변경이 Command를 거치므로 Replay·Undo·감사 로그가 그대로 적용된다.
    ///
    /// 실패 시 앞선 Command를 되돌리지 않는다. 원자성이 필요하면 호출측이
    /// Transaction 안에서 실행한다 (Edit 모드 + Staging).
    /// </summary>
    public static class SceneApplier
    {
        /// <summary>
        /// <b>앱 셸의 정식 진입점.</b> Edit 모드 중에는 거절한다.
        ///
        /// 거절하는 이유: Edit 모드에서 Commit은 Live를 Staging 사본으로 <b>통째 교체</b>한다
        /// (WorldHost.Commit). 트랜잭션이 열린 뒤 Live에 적용된 장면은 그 교체로 사라지는데
        /// Command Log에는 남는다 — 로그를 재생하면 커밋된 월드와 다른 월드가 나온다
        /// (성공 기준 6 위반). 실측으로 확인했다: 어머니가 커밋 후 cottage, 로그 재생은
        /// mother_room이었다.
        ///
        /// 따라서 앱 셸은 Edit 모드가 끝날 때까지 장면을 <b>큐잉해야 한다.</b>
        /// </summary>
        public static SceneApplyResult ApplyScene(WorldHost host, ScenePayload payload,
            ExecScope scope)
        {
            if (host.Mode == WorldMode.Edit)
                return new SceneApplyResult
                {
                    SceneId = payload.SceneId,
                    Applied = false,
                    ErrorCode = ErrorCodes.WorldInEditMode,
                    Warnings = { "Edit 모드 중에는 장면을 적용하지 않는다 — 앱 셸이 큐잉한다" },
                };
            return ApplyScene(host.Live, payload, scope);
        }

        /// <summary>
        /// 런타임을 직접 지정하는 경로. <b>Staging(Transaction) 안에서 장면을 적용할 때</b>
        /// 쓴다 — 그때는 교체 대상이 그 Staging 자신이므로 위 문제가 없다.
        /// Live에 직접 쓰려면 위 WorldHost 오버로드를 쓴다.
        /// </summary>
        public static SceneApplyResult ApplyScene(KernelRuntime runtime, ScenePayload payload,
            ExecScope scope)
        {
            var result = new SceneApplyResult { SceneId = payload.SceneId };
            int sequence = 0;

            CommandResult Issue(string type, object commandPayload)
            {
                var envelope = new CommandEnvelope
                {
                    CommandId = $"story_{payload.SceneId}_{++sequence}",
                    Type = type,
                    Source = scope.Actor,
                    Payload = commandPayload,
                };
                var outcome = runtime.Bus.Execute(envelope, scope);
                if (outcome.Status == CommandStatus.Success)
                    result.CommandsIssued++;
                return outcome;
            }

            // 0) temp→real 병합이 가장 먼저다. cast 배치 뒤에 하면 같은 인물에
            //    엔티티가 둘 생겼다가 하나를 지우게 되어 화면이 깜빡인다.
            foreach (var (tempId, realId) in payload.CharLinks)
            {
                var outcome = Issue(StoryAdapterPlugin.MergeCharacter, new MergeCharacterPayload
                {
                    TempCharacterId = tempId,
                    RealCharacterId = realId,
                });
                if (outcome.Status != CommandStatus.Success)
                    result.Warnings.Add($"병합 {tempId}→{realId} 거절: {outcome.ErrorCode}");
            }

            // 1) 장면 전환 — cast 배치가 선행되어야 이후 상태 변경이 대상을 찾는다
            var enterScene = new EnterScenePayload
            {
                SceneId = payload.SceneId,
                RegionId = payload.RegionId,
            };
            foreach (var member in payload.Cast)
                enterScene.Cast.Add(new CastMember
                {
                    CharacterId = member.CharacterId,
                    TemplateId = member.TemplateId,
                    HasSpawn = member.HasSpawn,
                    Spawn = member.Spawn,
                    HostCharacterId = member.HostCharacterId,
                });

            var scene = Issue(StoryAdapterPlugin.EnterScene, enterScene);
            if (scene.Status != CommandStatus.Success)
            {
                result.ErrorCode = scene.ErrorCode;
                result.Warnings.Add($"enter_scene 거절: {scene.Message}");
                return result;
            }
            foreach (var id in scene.CreatedEntities)
                result.SpawnedEntities.Add(id.ToString());

            // 2) 상태 변화 — 개별 실패는 경고로 남기고 나머지를 계속 적용한다
            foreach (var delta in payload.StateDeltas)
            {
                var outcome = Issue(StoryAdapterPlugin.ApplyStateDelta, new ApplyStateDeltaPayload
                {
                    CharacterId = delta.CharacterId,
                    Joy = delta.Joy, Anger = delta.Anger,
                    Sorrow = delta.Sorrow, Pleasure = delta.Pleasure,
                    Affinity = delta.Affinity,
                    Hostility = delta.Hostility,
                });
                if (outcome.Status != CommandStatus.Success)
                    result.Warnings.Add($"{delta.CharacterId} 상태 변경 거절: {outcome.ErrorCode}");
            }

            // 3) 사건 진행도·플래그
            foreach (var (eventId, value) in payload.Progress)
            {
                var outcome = Issue(StoryAdapterPlugin.SetProgress,
                    new SetProgressPayload { EventId = eventId, Value = value });
                if (outcome.Status != CommandStatus.Success)
                    result.Warnings.Add($"progress {eventId} 거절: {outcome.ErrorCode}");
            }
            foreach (var (flagId, value) in payload.Flags)
            {
                var outcome = Issue(StoryAdapterPlugin.SetFlag,
                    new SetFlagPayload { FlagId = flagId, Value = value });
                if (outcome.Status != CommandStatus.Success)
                    result.Warnings.Add($"flag {flagId} 거절: {outcome.ErrorCode}");
            }

            // 4) 퇴장 — 가장 마지막이다. 떠나는 인물도 이 장면의 상태 변화를 먼저
            //    받아야 하고(마지막 감정이 기록된다), 그 뒤에 월드에서 빠진다.
            foreach (var characterId in payload.Exits)
            {
                var outcome = Issue(StoryAdapterPlugin.ExitScene,
                    new ExitScenePayload { CharacterId = characterId });
                if (outcome.Status != CommandStatus.Success)
                    result.Warnings.Add($"exit {characterId} 거절: {outcome.ErrorCode}");
                else
                    result.ExitedCharacters.Add(characterId);
            }

            result.Applied = true;
            return result;
        }

        /// <summary>
        /// World Event → 스토리 컨텍스트 통과 규칙 (schemas/story-adapter/event-filter.json).
        /// 필터링 주체는 앱 셸이다 — Plugin에는 network 권한이 없다.
        /// </summary>
        public static readonly string[] PassEventTypes =
        {
            "REGION_ENTERED", "ENTITY_DESTROYED", "story.", "interaction.",
        };

        public static readonly string[] SummaryOnlyEventTypes = { "ENTITY_MOVED" };

        public enum EventDisposition { Pass, SummaryOnly, Block }

        /// <summary>
        /// backend로 보낼 이벤트 요약 (schemas/story-adapter/event-report.schema.json).
        /// <b>값 복사본이다</b> — <see cref="WorldEvent"/>는 링버퍼가 인스턴스를 재사용하므로
        /// 참조를 Tick 경계 밖으로 들고 나가면 나중에 다른 이벤트로 덮인다
        /// (성능가이드라인 §2.4).
        /// </summary>
        public sealed class EventReport
        {
            public string WorldId = "";
            /// <summary>직전 전송의 <see cref="ToSeq"/> (배타). 최초는 0.</summary>
            public long FromSeq;
            /// <summary>담긴 마지막 이벤트의 seq (포함). 다음 전송의 커서다.</summary>
            public long ToSeq;
            public List<ReportedEvent> Events = new List<ReportedEvent>();
            /// <summary>summaryOnly 이벤트의 타입별 개수. 개별 항목은 보내지 않는다.</summary>
            public SortedDictionary<string, int> Summary =
                new SortedDictionary<string, int>(StringComparer.Ordinal);
        }

        public sealed class ReportedEvent
        {
            public long Seq;
            public long Tick;
            public string Type = "";
            public string? Entity;
            public int? X, Y;
            public SortedDictionary<string, string>? Data;
        }

        /// <summary>
        /// <paramref name="afterSeq"/> 초과 이벤트에 event-filter 규칙을 적용해 보고를 만든다.
        /// 통과분은 열거하고 summaryOnly는 개수만 센다. 차단분은 담기지 않는다.
        ///
        /// 링버퍼가 한 바퀴 돌면 오래된 이벤트는 사라진다 — 앱 셸이 충분히 자주 불러야
        /// 유실되지 않는다. 반환된 <see cref="EventReport.ToSeq"/>를 다음 호출의
        /// <paramref name="afterSeq"/>로 넘긴다.
        ///
        /// 전송은 하지 않는다 — 이 Plugin은 network 권한이 없다 (D-10). 직렬화·전송은
        /// 앱 셸 소관이다 (D-09).
        /// </summary>
        public static EventReport BuildReport(WorldState world, long afterSeq)
        {
            var report = new EventReport
            {
                WorldId = world.Meta.WorldId,
                FromSeq = afterSeq,
                ToSeq = afterSeq,
            };

            foreach (var e in world.Events.All())
            {
                if (e.Seq <= afterSeq)
                    continue;
                if (e.Seq > report.ToSeq)
                    report.ToSeq = e.Seq;

                switch (Classify(e.Type))
                {
                    case EventDisposition.Pass:
                        var copy = new ReportedEvent
                        {
                            Seq = e.Seq,
                            Tick = e.Tick,
                            Type = e.Type,
                            Entity = e.Source?.ToString(),
                        };
                        if (e.HasPos)
                        {
                            copy.X = e.X;
                            copy.Y = e.Y;
                        }
                        if (e.Data != null && e.Data.Count > 0)
                            copy.Data = new SortedDictionary<string, string>(e.Data, StringComparer.Ordinal);
                        report.Events.Add(copy);
                        break;

                    case EventDisposition.SummaryOnly:
                        report.Summary.TryGetValue(e.Type, out int n);
                        report.Summary[e.Type] = n + 1;
                        break;
                }
            }
            return report;
        }

        public static EventDisposition Classify(string eventType)
        {
            foreach (var pattern in PassEventTypes)
                if (pattern.EndsWith(".", StringComparison.Ordinal)
                        ? eventType.StartsWith(pattern, StringComparison.Ordinal)
                        : eventType == pattern)
                    return EventDisposition.Pass;

            foreach (var pattern in SummaryOnlyEventTypes)
                if (eventType == pattern)
                    return EventDisposition.SummaryOnly;

            return EventDisposition.Block;
        }
    }
}
