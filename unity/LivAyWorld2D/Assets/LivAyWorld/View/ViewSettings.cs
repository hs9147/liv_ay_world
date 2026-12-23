using LivAy.World.Kernel.Math;
using UnityEngine;

namespace LivAy.World.View.Unity2D
{
    /// <summary>
    /// 논리 좌표 ↔ 화면 좌표 변환. VR-3: Fx→float 변환은 View 경계인 이 클래스에만 존재한다.
    /// 커널은 정수 그리드와 고정소수점만 다룬다 (ADR-015).
    /// </summary>
    public static class ViewSpace
    {
        /// <summary>기본 단위. 실제 격자 축척은 WorldViewRoot.CellSize로 지정한다.</summary>
        public const float TileSize = 1f;

        public static Vector3 ToScene(int gridX, int gridY) =>
            new Vector3(gridX * TileSize, gridY * TileSize, 0f);

        /// <summary>Fx → float. 여기 밖에서 호출 금지 (VR-3).</summary>
        public static float ToFloat(Fx value) => value.ToFloat();

        public static Vector2Int ToGrid(Vector3 scenePos,float cellSize=1f) => new Vector2Int(
            Mathf.RoundToInt(scenePos.x / (TileSize*cellSize)),
            Mathf.RoundToInt(scenePos.y / (TileSize*cellSize)));
    }
}
