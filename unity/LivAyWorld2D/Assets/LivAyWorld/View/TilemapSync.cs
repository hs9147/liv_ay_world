using LivAy.World.Kernel.View;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LivAy.World.View.Unity2D
{
    /// <summary>
    /// Region 충돌 레이어 → Unity Tilemap. 판정은 커널이 하고 여기서는 표현만 한다
    /// (Unity 물리 미사용 — ADR-002).
    /// </summary>
    public sealed class TilemapSync
    {
        private readonly Tilemap _ground;
        private readonly Tilemap _blocked;
        private readonly TileBase _groundTile;
        private readonly TileBase _blockedTile;

        public TilemapSync(Tilemap ground, Tilemap blocked)
        {
            _ground = ground;
            _blocked = blocked;
            _groundTile = CreateTile(new Color(0.16f, 0.18f, 0.22f));
            _blockedTile = CreateTile(new Color(0.45f, 0.20f, 0.22f));
        }

        public void Apply(RegionViewDto region)
        {
            _ground.ClearAllTiles();
            _blocked.ClearAllTiles();

            for (int y = 0; y < region.Height; y++)
            {
                for (int x = 0; x < region.Width; x++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    _ground.SetTile(cell, _groundTile);
                    if (region.Collision[y * region.Width + x] != 0)
                        _blocked.SetTile(cell, _blockedTile);
                }
            }
        }

        public void Clear()
        {
            _ground.ClearAllTiles();
            _blocked.ClearAllTiles();
        }

        private static TileBase CreateTile(Color color)
        {
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.hideFlags = HideFlags.HideAndDontSave;
            tile.sprite = SpriteFactory.Solid(color);
            return tile;
        }
    }
}
