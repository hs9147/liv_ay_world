using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Plugins;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.View.Headless.Persistence;

/// <summary>
/// 월드의 <b>소멸 = 하역(unload)</b>. 서버 최적화가 소멸을 주관하지만, 자원 압박은
/// 일시적이고 세계는 사용자가 만든 것이므로 영구 삭제가 아니라 하역으로 구현한다
/// (설정 분석 §12). 사용자에게는 소멸로 보여도 데이터는 남는다.
///
/// 모순으로 무너지는 붕괴(R-6)는 여기 넣지 않는다 — 원인이 다르면 결과도 달라야 한다.
/// 자원 때문에 내리는 것과 모순 때문에 무너지는 것을 한 연산으로 묶으면 둘 다
/// 설명할 수 없게 된다.
/// </summary>
public static class WorldArchive
{
    /// <summary>
    /// 현재 상태를 스냅샷으로, 이력을 Command Log로 남긴다. 메모리에서 내려가는 것은
    /// 호출자가 참조를 놓는 것으로 완료된다 (K-12 실측 잔존 6.3%).
    ///
    /// 순서는 호출자가 지킨다 — <b>비아토레가 안에 있으면 먼저 내보낸다</b>. 커널은
    /// 월드 1개만 알아서 강제할 수 없고, 세계 목록을 아는 계층의 불변식이다.
    /// </summary>
    public static void Unload(WorldHost host, string dir)
    {
        var world = host.Live.World;
        SaveStore.Write(dir, world, host.Live.Bus.ExecutedLog,
            new[] { (world.Tick, world.ComputeStateHash()) });
    }

    /// <summary>
    /// 하역한 월드를 되살린다. <b>저장에서 세계를 만드는 유일한 경로다</b> —
    /// <see cref="SaveStore.ReadSnapshot"/>을 직접 써서 살아 있는 월드를 만들면
    /// 아래 규칙을 건너뛴다.
    ///
    /// 방문자는 돌아오지 않는다 (R-13). 비아토레는 그 사이 다른 세계에 있으므로
    /// 스냅샷의 사본을 되살리면 같은 존재가 둘이 된다 — "과거나 미래로 가도 자기
    /// 자신을 만나지 않는다"가 가리키던 바로 그 경로다.
    /// </summary>
    public static WorldHost Revive(string dir, params IWorldPlugin[] plugins)
    {
        var (_, world) = SaveStore.ReadSnapshot(dir, "initial");
        VisitorPresence.StripFrom(world);
        return new WorldHost(KernelBootstrap.CreateAround(world), plugins);
    }
}
