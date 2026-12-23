using System;
using System.Collections.Generic;
using UnityEngine;

namespace LivAy.World.View.Unity2D
{
    /// <summary>논리 ID/태그 → 실제 3D 프리팹. 커널은 프리팹·머티리얼을 알지 않는다.</summary>
    [CreateAssetMenu(fileName = "LivAyAgentModels", menuName = "LivAy/3D Model Asset Profile")]
    public sealed class ModelAssetProfile : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string AssetId;
            public string Tag;
            public GameObject Prefab;
            public Vector3 Scale;
            public Vector3 EulerOffset;
            public Vector3 PositionOffset;
        }

        public Entry[] Entries = Array.Empty<Entry>();
        private Dictionary<string, Entry> _index;
        private void OnEnable() => Rebuild();
        public void Rebuild()
        {
            _index = new Dictionary<string, Entry>(StringComparer.Ordinal);
            foreach (var e in Entries)
                if (!string.IsNullOrEmpty(e.AssetId) && e.Prefab != null) _index[e.AssetId] = e;
        }

        public bool TryResolve(string assetId, string[] tags, out Entry entry)
        {
            if (_index == null) Rebuild();
            if (!string.IsNullOrEmpty(assetId) && _index.TryGetValue(assetId, out entry)) return true;
            // Profile의 우선순위 순서다. 예: guard가 일반 npc보다 먼저 온다.
            foreach (var e in Entries)
                if (e.Prefab != null && !string.IsNullOrEmpty(e.Tag) && tags != null
                    && Array.IndexOf(tags, e.Tag) >= 0) { entry = e; return true; }
            entry = default;
            return false;
        }
    }
}
