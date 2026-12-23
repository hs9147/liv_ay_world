#nullable disable
using System;
using System.Threading.Tasks;
using LivAy.World.Kernel.Transactions;
using LivAy.World.View.Unity2D;
using UnityEngine;

namespace LivAy.World.Shell.Unity2D.Driver
{
    /// <summary>적용된 서버 장면마다 이미지를 비동기로 생성하고 View에 전달한다.</summary>
    public sealed class RealtimeSceneImageDriver : MonoBehaviour
    {
        private RemoteSceneDriver _remote;
        private WorldViewRoot _root;
        private SceneImageView _view;
        private HttpSceneImageTransport _transport;
        private SceneImageSource _source;
        private Func<string> _token;
        private Task _pending;
        private string _displayedKey;
        private string _failedKey;
        private bool _destroyed;
        private float _retryAt;
        public string Status { get; private set; } = "장면 대기";

        public void Initialize(RemoteSceneDriver remote, string mediaBaseUrl, Func<string> token)
        {
            _remote = remote;
            _root = GetComponent<WorldViewRoot>();
            if (_root == null) throw new InvalidOperationException("WorldViewRoot와 같은 오브젝트에 배치한다");
            _token = token;
            _transport = new HttpSceneImageTransport(mediaBaseUrl, token);
            _source = new SceneImageSource(_transport);
            var go = new GameObject("Generated Scene Image");
            go.transform.SetParent(_root.transform, false);
            _view = go.AddComponent<SceneImageView>();
        }

        private void Update()
        {
            if (_source == null || !_remote.enabled || _remote.Host == null || _root.Mode != WorldMode.Play
                || string.IsNullOrEmpty(_token?.Invoke()) || string.IsNullOrEmpty(_remote.AppliedSceneId)
                || (_pending != null && !_pending.IsCompleted) || Time.unscaledTime < _retryAt) return;
            string key = Key();
            if (key == _displayedKey || key == _failedKey) return;
            _pending = LoadAsync(key, _remote.SessionId, _remote.AppliedSceneId, _root.CurrentRegionId);
        }

        private string Key() => _remote.SessionId + "\n" + _remote.AppliedSceneId;

        private async Task LoadAsync(string key, string sessionId, string sceneId, string regionId)
        {
            string url;
            Status = "이미지 생성 중 (장면당 2보석)";
            try { url = await _source.GenerateAsync(sessionId, sceneId, _remote.ImageStyle); }
            catch (Exception e)
            {
                if (_destroyed) return;
                _failedKey = key;
                Status = e.Message + " — 자동 재생성 중단";
                Debug.LogWarning(Status);
                return;
            }
            if (!IsCurrent(key, regionId)) return;
            Texture2D texture = null;
            try
            {
                Status = "이미지 다운로드 중";
                byte[] bytes = await _transport.DownloadAsync(url);
                if (!IsCurrent(key, regionId)) return;
                bool webp = bytes.Length >= 12 && bytes[0] == 'R' && bytes[1] == 'I'
                    && bytes[2] == 'F' && bytes[3] == 'F' && bytes[8] == 'W'
                    && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P';
                if (webp)
                {
                    texture = WebP.Texture2DExt.CreateTexture2DFromWebP(bytes, false, false, out var error);
                    if (error != WebP.Error.Success || texture == null)
                        throw new FormatException("WebP 디코딩 실패: " + error);
                }
                else
                {
                    texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!ImageConversion.LoadImage(texture, bytes)) throw new FormatException("이미지 디코딩 실패");
                }
                var region = _remote.Host.Live.World.Regions[regionId];
                _view.Apply(texture, region.Width, region.Height, _root.GroundTilemap?.gameObject);
                texture = null; // View가 소유한다.
                _displayedKey = key;
                Status = "이미지 적용: " + sceneId;
            }
            catch (Exception e)
            {
                if (_destroyed) return;
                Status = "이미지 수신 실패: " + e.Message;
                Debug.LogWarning(Status);
                _retryAt = Time.unscaledTime + 10f; // 생성 URL을 재사용하므로 추가 과금 없음.
            }
            finally { if (texture != null) Destroy(texture); }
        }

        private bool IsCurrent(string key, string regionId) => !_destroyed && enabled && _remote.enabled
            && key == Key() && regionId == _root.CurrentRegionId && _root.Mode == WorldMode.Play;

        private void OnDestroy()
        {
            _destroyed = true;
            _transport?.Dispose();
            if (_view != null) Destroy(_view.gameObject);
        }
    }
}
