using System;
using System.Collections.Generic;
using UnityEngine;

namespace LivAy.World.View.Unity2D
{
    /// <summary>
    /// 논리 AssetId → Sprite 매핑 테이블 (설계서 §9.2, D-13 가드레일 3).
    /// 커널은 논리 ID만 실어 보내고, 실제 자산 해석은 이 ScriptableObject 소관이다.
    /// Addressables 미도입 단계에서 Resources/Sprites 폴더 스프라이트를 직접 참조한다.
    /// </summary>
    [CreateAssetMenu(fileName = "AssetProfile", menuName = "LivAy/Asset Profile")]
    public sealed class AssetProfile : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string AssetId;
            public Sprite Sprite;
        }

        public Entry[] Entries = Array.Empty<Entry>();

        private Dictionary<string, Sprite> _index;

        private void OnEnable() => Rebuild();

        public void Rebuild()
        {
            _index = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (var e in Entries)
                if (!string.IsNullOrEmpty(e.AssetId) && e.Sprite != null)
                    _index[e.AssetId] = e.Sprite;
        }

        /// <summary>AssetId에 해당하는 Sprite. 없으면 null.</summary>
        public Sprite TryGet(string assetId)
        {
            if (_index == null) Rebuild();
            return !string.IsNullOrEmpty(assetId) && _index.TryGetValue(assetId, out var s) ? s : null;
        }
    }
}
