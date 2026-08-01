using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Persistence
{
    /// <summary>
    /// Snapshot 직렬화 추상화 (D-09). Kernel은 인터페이스만 알고,
    /// 구현은 View 측 어셈블리에 둔다 (Headless: System.Text.Json, Unity: Newtonsoft).
    /// </summary>
    public interface ISnapshotCodec
    {
        byte[] Encode(WorldState world);
        WorldState Decode(byte[] data);
    }
}
