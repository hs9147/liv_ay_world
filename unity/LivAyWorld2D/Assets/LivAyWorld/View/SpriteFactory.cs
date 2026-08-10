using System.Collections.Generic;
using UnityEngine;

namespace LivAy.World.View.Unity2D
{
    /// <summary>
    /// 절차적 스프라이트 생성기. MVP는 아트 자산 없이 색상 사각형으로 표현한다.
    /// 실제 Asset Profile(논리 Asset ID → Sprite/Prefab) 해석은 후속 구현이며,
    /// 그때도 커널 계약은 논리 ID만 실어 보낸다 (D-13 가드레일 3).
    /// </summary>
    public static class SpriteFactory
    {
        private static readonly Dictionary<Color32, Sprite> Cache = new Dictionary<Color32, Sprite>();

        public static Sprite Solid(Color color)
        {
            var key = (Color32)color;
            if (Cache.TryGetValue(key, out var cached))
                return cached;

            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color32[64];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = key;
            texture.SetPixels32(pixels);
            texture.Apply();

            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            Cache[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// AssetProfile에 등록된 Sprite를 반환한다. 없으면 태그 색상 사각형으로 폴백.
        /// </summary>
        public static Sprite Resolve(string assetId, string[] tags, AssetProfile profile)
        {
            if (profile != null)
            {
                var sprite = profile.TryGet(assetId);
                if (sprite != null)
                    return sprite;
            }
            return Solid(ColorFor(tags));
        }

        /// <summary>태그 기반 색상. 논리 Asset ID가 붙기 전의 임시 표현.</summary>
        public static Color ColorFor(string[] tags)
        {
            foreach (var tag in tags)
            {
                switch (tag)
                {
                    case "guard": return new Color(0.85f, 0.35f, 0.30f);
                    case "npc": return new Color(0.35f, 0.65f, 0.90f);
                    case "prop": return new Color(0.70f, 0.60f, 0.35f);
                }
            }
            return new Color(0.80f, 0.80f, 0.80f);
        }
    }
}
