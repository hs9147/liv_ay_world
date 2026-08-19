namespace LivAy.World.Kernel.WorldModel
{
    /// <summary>공간 모드. MVP는 Grid2D만 구현하되 스키마는 4종을 예약한다 (기획서 §5.3).</summary>
    public enum SpatialMode { Grid2D = 0, Free2D = 1, Grid3D = 2, Free3D = 3 }

    public sealed class WorldMeta
    {
        public string WorldId = "";
        /// <summary>
        /// 분기 부모의 WorldId. 최초 세계는 null (R-5 계보).
        ///
        /// **StateHash에 넣지 않는다.** 이것은 출처이지 시뮬레이션 상태가 아니다 —
        /// 계보만 다른 두 세계는 같은 진행을 하고, 해시는 진행을 대조하는 값이다.
        /// </summary>
        public string? ParentWorldId;
        public SpatialMode Mode = SpatialMode.Grid2D;
        public ulong Seed;
        public string SchemaVersion = "1.0.0";
        public string RuntimeVersion = "0.1.0";
    }
}
