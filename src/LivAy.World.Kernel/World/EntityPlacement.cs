using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.Math;

namespace LivAy.World.Kernel.WorldModel
{
    /// <summary>
    /// Entity의 Region 배치를 한 곳으로 모은다.
    ///
    /// 이유: <c>REGION_ENTERED</c>는 Story Adapter 이벤트 필터의 최우선 통과 항목이다
    /// (schemas/story-adapter/event-filter.json) — backend가 "누가 어느 지역에
    /// 들어왔는지"를 아는 유일한 경로다. 그런데 배치는 spawn Command와 Plugin 등
    /// 여러 곳에서 일어나므로, <see cref="GridPosition"/>을 각자 직접 쓰면 발행이
    /// 빠진다. 배치를 이 함수로만 하게 해서 그 누락을 구조적으로 막는다.
    ///
    /// WorldSpec의 초기 Entity는 여기를 거치지 않는다 — 저작된 초기 상태는 사건이
    /// 아니므로 Event를 발행하지 않는다 (Region을 얹는 것과 같은 취급).
    /// </summary>
    public static class EntityPlacement
    {
        /// <summary>
        /// Entity를 지정 Region·좌표에 놓고 Region이 바뀌었으면 전이 이벤트를 발행한다.
        /// 같은 Region 안에서의 좌표 변경은 전이가 아니므로 발행하지 않는다
        /// (그건 MovementSystem의 <c>ENTITY_MOVED</c> 소관이다).
        /// </summary>
        public static void Place(WorldState world, EventBus events,
            EntityId id, string regionId, GridPos pos)
        {
            var store = world.Components.Store<GridPosition>();
            bool had = store.TryGet(id, out var gp);
            string? from = had ? gp.RegionId : null;

            if (had)
            {
                gp.RegionId = regionId;
                gp.Value = pos;
            }
            else
            {
                store.Set(id, new GridPosition { RegionId = regionId, Value = pos });
            }

            if (from == regionId)
                return;

            if (from != null)
                events.EmitWithData(CoreEvents.RegionExited, id, ("regionId", from));
            events.EmitWithPositionData(CoreEvents.RegionEntered, id, pos.X, pos.Y,
                "regionId", regionId);
        }
    }
}
