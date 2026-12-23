using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.Math;

namespace LivAy.World.Kernel.Simulation
{
    /// <summary>
    /// IMetricMotion이 있으면 정수 mm/s와 A*로 연속 이동한다.
    /// 기본 Movement + GridPosition은 밀리타일 누적이 1000을 넘을 때마다 목표 방향으로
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

            LivAy.World.Kernel.Ecs.IComponentStore? metricStore=null;
            System.Collections.Generic.List<LivAy.World.Kernel.Ecs.IComponentStore>? lockStores=null;
            foreach(var store in ctx.World.Components.Ordered())
            {
                if(typeof(IMetricMotion).IsAssignableFrom(store.ComponentType)) metricStore=store;
                if(typeof(IMovementLock).IsAssignableFrom(store.ComponentType))
                { if(lockStores==null) lockStores=new System.Collections.Generic.List<LivAy.World.Kernel.Ecs.IComponentStore>();lockStores.Add(store); }
            }
            foreach (var kv in movements.Ordered())
            {
                var entity = kv.Key;
                var m = kv.Value;
                if (!m.HasTarget)
                    continue;
                if (!positions.TryGet(entity, out var gp))
                    continue;

                bool locked=false;
                if(lockStores!=null) foreach(var store in lockStores)
                    if(store.Has(entity) && ((IMovementLock)store.GetBoxed(entity)).MovementLocked(ctx.World.Tick)) { locked=true;break; }
                if(locked) continue;
                var metric=metricStore!=null && metricStore.Has(entity) ? (IMetricMotion)metricStore.GetBoxed(entity) : null;
                if(metric!=null) { UpdateMetric(ctx,entity,m,gp,metric);continue; }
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
                        ctx.Events.Emit(CoreEvents.MoveBlocked, entity, cur.X, cur.Y);
                        m.HasTarget = false;
                        m.AccumMilli = 0;
                        break;
                    }

                    gp.Value = next;
                    ctx.Events.Emit(CoreEvents.EntityMoved, entity, next.X, next.Y);

                    if (next == m.Target)
                    {
                        m.HasTarget = false;
                        m.AccumMilli = 0;
                    }
                }
            }
        }
        private static void UpdateMetric(SimContext ctx,LivAy.World.Kernel.Ecs.EntityId entity,
            Movement movement,GridPosition gp,IMetricMotion metric)
        {
            var region=ctx.World.GetRegion(gp.RegionId);
            metric.FractionRemainder+=metric.SpeedMillimetresPerSecond;
            int budget=metric.FractionRemainder/metric.TickRate;
            metric.FractionRemainder%=metric.TickRate;
            long travelled=0;
            while(budget>0 && movement.HasTarget)
            {
                if(!metric.SegmentActive)
                {
                    if(gp.Value==movement.Target) { movement.HasTarget=false;break; }
                    var path=LivAy.World.Kernel.Spatial.GridPathfinder.FindPath(region,gp.Value,movement.Target,additionalBlocked:MetricSpace.ClosedPassages(ctx.World,entity,gp.RegionId).Contains);
                    if(!path.Found || path.Path.Count<2)
                    { movement.HasTarget=false;ctx.Events.Emit(CoreEvents.MoveBlocked,entity,gp.Value.X,gp.Value.Y);break; }
                    metric.NextX=path.Path[1].X;metric.NextY=path.Path[1].Y;metric.SegmentActive=true;
                }
                var next=new GridPos(metric.NextX,metric.NextY);
                if(!region.InBounds(next) || region.IsBlocked(next))
                { movement.HasTarget=false;ctx.Events.Emit(CoreEvents.MoveBlocked,entity,gp.Value.X,gp.Value.Y);break; }
                bool returning=movement.Target==gp.Value && metric.ProgressMillimetres>0;
                int distance=returning ? metric.ProgressMillimetres : metric.CellMillimetres-metric.ProgressMillimetres;
                int step=System.Math.Min(budget,distance);budget-=step;travelled+=step;
                metric.ProgressMillimetres+=returning ? -step : step;
                if(returning && metric.ProgressMillimetres==0) { metric.SegmentActive=false;movement.HasTarget=false; }
                else if(metric.ProgressMillimetres==metric.CellMillimetres)
                {
                    gp.Value=next;metric.ProgressMillimetres=0;metric.SegmentActive=false;
                    if(gp.Value==movement.Target) movement.HasTarget=false;
                }
            }
            metric.PositionMillimetresX=(long)gp.Value.X*metric.CellMillimetres+(metric.SegmentActive ? (metric.NextX-gp.Value.X)*metric.ProgressMillimetres : 0);
            metric.PositionMillimetresY=(long)gp.Value.Y*metric.CellMillimetres+(metric.SegmentActive ? (metric.NextY-gp.Value.Y)*metric.ProgressMillimetres : 0);
            metric.TravelledMillimetres+=travelled;
            if(ctx.World.Components.Store<SpatialTransform>().TryGet(entity,out var spatial))
                spatial.Position=new FxVec2(Fx.FromMilli(metric.PositionMillimetresX*1000/metric.CellMillimetres),Fx.FromMilli(metric.PositionMillimetresY*1000/metric.CellMillimetres));
            if(travelled>0) ctx.Events.Emit(CoreEvents.EntityMoved,entity,gp.Value.X,gp.Value.Y);
        }
    }
}
