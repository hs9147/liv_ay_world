using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.Math;

namespace LivAy.World.Kernel.Simulation
{
    /// <summary>
    /// Movement + GridPosition 처리. 밀리타일 누적이 1000을 넘을 때마다 목표 방향으로
    /// 1타일 이동한다. 축 우선순위는 X → Y로 고정(결정론). 두 축 모두 차단이면
    /// MOVE_BLOCKED를 발행하고 목표를 해제한다.
    /// </summary>
    public sealed class MovementSystem : ISystem
    {
        public string Id => "sys.movement";

        public void Update(SimContext ctx)
        {
            var movements = ctx.World.Components.Store<Movement>();
            var positions = ctx.World.Components.Store<GridPosition>();

            foreach (var kv in movements.Ordered())
            {
                var entity = kv.Key;
                var m = kv.Value;
                if (!m.HasTarget)
                    continue;
                if (!positions.TryGet(entity, out var gp))
                    continue;

                var region = ctx.World.GetRegion(gp.RegionId);
                m.AccumMilli += m.MilliTilesPerTick;

                while (m.AccumMilli >= 1000 && m.HasTarget)
                {
                    m.AccumMilli -= 1000;

                    var cur = gp.Value;
                    if (cur == m.Target)
                    {
                        m.HasTarget = false;
                        m.AccumMilli = 0;
                        break;
                    }

                    int dx = m.Target.X > cur.X ? 1 : m.Target.X < cur.X ? -1 : 0;
                    int dy = m.Target.Y > cur.Y ? 1 : m.Target.Y < cur.Y ? -1 : 0;

                    // 축 우선순위 X → Y, 차단 시 대체 축 시도
                    GridPos next;
                    if (dx != 0 && !region.IsBlocked(new GridPos(cur.X + dx, cur.Y)))
                        next = new GridPos(cur.X + dx, cur.Y);
                    else if (dy != 0 && !region.IsBlocked(new GridPos(cur.X, cur.Y + dy)))
                        next = new GridPos(cur.X, cur.Y + dy);
                    else
                    {
                        ctx.Events.Emit(CoreEvents.MoveBlocked, entity,
                            ("x", cur.X.ToString()), ("y", cur.Y.ToString()));
                        m.HasTarget = false;
                        m.AccumMilli = 0;
                        break;
                    }

                    gp.Value = next;
                    ctx.Events.Emit(CoreEvents.EntityMoved, entity,
                        ("x", next.X.ToString()), ("y", next.Y.ToString()));

                    if (next == m.Target)
                    {
                        m.HasTarget = false;
                        m.AccumMilli = 0;
                    }
                }
            }
        }
    }
}
