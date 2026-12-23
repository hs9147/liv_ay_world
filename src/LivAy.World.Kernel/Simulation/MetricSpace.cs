using System;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.WorldModel;
using LivAy.World.Kernel.Math;

namespace LivAy.World.Kernel.Simulation
{
    /// <summary>선택형 실제 단위 이동. 플러그인 상태의 모든 값은 정수 mm·초·Tick이다.</summary>
    public interface IMetricMotion
    {
        int CellMillimetres { get; }
        int TickRate { get; }
        int SpeedMillimetresPerSecond { get; }
        int ProgressMillimetres { get; set; }
        int FractionRemainder { get; set; }
        int NextX { get; set; }
        int NextY { get; set; }
        bool SegmentActive { get; set; }
        long PositionMillimetresX { get; set; }
        long PositionMillimetresY { get; set; }
        long TravelledMillimetres { get; set; }
    }
    public interface ITraversalBarrier { bool IsBarrier { get; } bool AllowsTraversal(EntityId actor,long tick); }
    public interface IMovementLock { bool MovementLocked(long tick); }
    public static class MetricSpace
    {
        public static System.Collections.Generic.HashSet<GridPos> ClosedPassages(WorldState world,EntityId actor,string region)
        {
            var result=new System.Collections.Generic.HashSet<GridPos>();
            foreach(var store in world.Components.Ordered())
                if(typeof(ITraversalBarrier).IsAssignableFrom(store.ComponentType))
                    foreach(var item in store.OrderedBoxed())
                    {
                        var barrier=(ITraversalBarrier)item.Value;
                        if(barrier.IsBarrier && !barrier.AllowsTraversal(actor,world.Tick)
                            && world.Components.Store<Domain.Components.GridPosition>().TryGet(item.Key,out var at) && at.RegionId==region) result.Add(at.Value);
                    }
            return result;
        }
        public static IMetricMotion? Motion(WorldState world,EntityId entity)
        {
            foreach(var store in world.Components.Ordered())
                if(typeof(IMetricMotion).IsAssignableFrom(store.ComponentType) && store.Has(entity))
                    return (IMetricMotion)store.GetBoxed(entity);
            return null;
        }
        public static int CellMillimetres(WorldState world)
        {
            foreach(var store in world.Components.Ordered())
                if(typeof(IMetricMotion).IsAssignableFrom(store.ComponentType))
                    foreach(var item in store.OrderedBoxed()) return ((IMetricMotion)item.Value).CellMillimetres;
            return 1000;
        }
        public static long DistanceSquared(WorldState world,EntityId a,EntityId b)
        {
            var positions=world.Components.Store<Domain.Components.GridPosition>();
            if(!positions.TryGet(a,out var x) || !positions.TryGet(b,out var y) || x.RegionId!=y.RegionId) return long.MaxValue;
            int cell=CellMillimetres(world);var ma=Motion(world,a);var mb=Motion(world,b);
            long dx=(ma?.PositionMillimetresX ?? (long)x.Value.X*cell)-(mb?.PositionMillimetresX ?? (long)y.Value.X*cell);
            long dy=(ma?.PositionMillimetresY ?? (long)x.Value.Y*cell)-(mb?.PositionMillimetresY ?? (long)y.Value.Y*cell);
            return dx*dx+dy*dy;
        }
        public static bool InRange(WorldState world,EntityId a,EntityId b,int radiusMillimetres) =>
            radiusMillimetres>=0 && DistanceSquared(world,a,b)<=(long)radiusMillimetres*radiusMillimetres;
        public static long TravelTicks(WorldState world,EntityId entity,GridPos target)
        {
            var m=Motion(world,entity);if(m==null) return 60;
            var gp=world.Components.Store<Domain.Components.GridPosition>().Get(entity);
            var path=Spatial.GridPathfinder.FindPath(world.GetRegion(gp.RegionId),gp.Value,target);
            return path.Found ? ((long)path.Cost*m.CellMillimetres*m.TickRate+m.SpeedMillimetresPerSecond-1)/m.SpeedMillimetresPerSecond+m.TickRate*2L : m.TickRate*2L;
        }
    }
}
