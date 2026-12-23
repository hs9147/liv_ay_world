using System.Collections.Generic;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.View
{
    /// <summary>WorldState → View DTO 투영. 순수 변환 — 상태를 갖지 않는다.</summary>
    public static class ViewProjector
    {
        public static WorldViewSnapshot Snapshot(WorldState world)
        {
            var regions = new List<RegionViewDto>(world.Regions.Count);
            foreach (var kv in world.Regions)
                regions.Add(Region(kv.Value));

            var entities = new List<EntityViewDto>(world.Entities.AliveCount);
            foreach (var id in world.Entities.OrderedAlive())
            {
                var dto = Entity(world, id);
                if (dto != null)
                    entities.Add(dto);
            }

            return new WorldViewSnapshot
            {
                WorldId = world.Meta.WorldId,
                Tick = world.Tick,
                Regions = regions.ToArray(),
                Entities = entities.ToArray(),
            };
        }

        public static RegionViewDto Region(Region region) => new RegionViewDto
        {
            RegionId = region.RegionId,
            Width = region.Width,
            Height = region.Height,
            Collision = region.ExportCollision(),
        };

        /// <summary>GridPosition 없는 Entity는 표현 대상이 아니다 (null 반환).</summary>
        public static EntityViewDto? Entity(WorldState world, EntityId id)
        {
            if (!world.Components.Store<GridPosition>().TryGet(id, out var gp))
                return null;

            var dto = new EntityViewDto
            {
                Id = id.ToString(),
                RegionId = gp.RegionId,
                X = gp.Value.X,
                Y = gp.Value.Y,
            };
            var metric=Simulation.MetricSpace.Motion(world,id);
            if(metric!=null) { dto.MetricPosition=true;dto.PositionMillimetresX=metric.PositionMillimetresX;dto.PositionMillimetresY=metric.PositionMillimetresY;dto.SpeedMillimetresPerSecond=metric.SpeedMillimetresPerSecond; }
            if (world.Components.Store<VisualRef>().TryGet(id, out var visual))
                dto.AssetId = visual.AssetId;
            if (world.Components.Store<Tags>().TryGet(id, out var tags))
                dto.Tags = tags.Values.ToArray();
            foreach (var store in world.Components.Ordered())
                if (typeof(IVisualStateSource).IsAssignableFrom(store.ComponentType) && store.Has(id))
                { var state=((IVisualStateSource)store.GetBoxed(id)).GetVisualState(world.Tick);if(state.Length>0) { dto.VisualState=state;break; } }
            foreach (var store in world.Components.Ordered())
                if (typeof(IPropertyViewSource).IsAssignableFrom(store.ComponentType) && store.Has(id))
                    foreach (var property in ((IPropertyViewSource)store.GetBoxed(id)).PublicProperties())
                        dto.Properties[property.Key]=property.Value;
            return dto;
        }

        public static ChangeSetViewDto ChangeSet(WorldState world, ChangeSet changes)
        {
            var created = new List<EntityViewDto>(changes.Created.Count);
            foreach (var id in changes.Created)
            {
                var dto = Entity(world, id);
                if (dto != null) created.Add(dto);
            }

            var updated = new List<EntityViewDto>(changes.Updated.Count);
            foreach (var id in changes.Updated)
            {
                var dto = Entity(world, id);
                if (dto != null) updated.Add(dto);
            }

            var destroyed = new List<string>(changes.Destroyed.Count);
            foreach (var id in changes.Destroyed)
                destroyed.Add(id.ToString());

            var regions = new List<RegionViewDto>(changes.ChangedRegions.Count);
            foreach (var regionId in changes.ChangedRegions)
                if (world.Regions.TryGetValue(regionId, out var region))
                    regions.Add(Region(region));

            return new ChangeSetViewDto
            {
                ChangeSetId = changes.ChangeSetId,
                Created = created.ToArray(),
                Updated = updated.ToArray(),
                Destroyed = destroyed.ToArray(),
                ChangedRegions = regions.ToArray(),
            };
        }

        public static WorldEventDto Event(Events.WorldEvent e) => new WorldEventDto
        {
            Seq = e.Seq,
            Type = e.Type,
            Source = e.Source?.ToString(),
        };
    }
}
