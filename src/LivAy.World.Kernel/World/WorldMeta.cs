namespace LivAy.World.Kernel.WorldModel
{
    /// <summary>공간 모드. MVP는 Grid2D만 구현하되 스키마는 4종을 예약한다 (기획서 §5.3).</summary>
    public enum SpatialMode { Grid2D = 0, Free2D = 1, Grid3D = 2, Free3D = 3 }

    public sealed class WorldMeta
    {
        public string WorldId = "";
        public SpatialMode Mode = SpatialMode.Grid2D;
        public ulong Seed;
        public string SchemaVersion = "1.0.0";
        public string RuntimeVersion = "0.1.0";
    }
}
