using System.Collections.Generic;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Events;

namespace LivAy.World.Kernel.Simulation
{
    /// <summary>
    /// Lifetime 처리. 매 Tick 남은 수명을 1 줄이고 0에 도달한 Entity를 제거한다
    /// (기획서 §5.1 Lifetime — "임시 객체 수명").
    ///
    /// 실행 위치는 Movement 다음이다: 마지막 Tick에 이동을 마친 뒤 사라지게 해서,
    /// 같은 Tick에 "이동했는데 없어진" 대신 "이동하고 없어진"이 되게 한다.
    ///
    /// 제거는 순회를 마친 뒤 EntityId 오름차순으로 한다 — Ordered()가 그 순서를
    /// 보장하므로 여러 개가 동시에 만료돼도 Event 순서와 State Hash가 결정적이다.
    /// </summary>
    public sealed class LifetimeSystem : ISystem
    {
        public string Id => "sys.lifetime";

        public void Update(SimContext ctx)
        {
            var lifetimes = ctx.World.Components.Store<Lifetime>();
            List<EntityId>? expired = null;

            foreach (var kv in lifetimes.Ordered())
            {
                var l = kv.Value;
                if (l.RemainingTicks > 0)
                    l.RemainingTicks--;
                if (l.RemainingTicks == 0)
                {
                    if (expired == null)
                        expired = new List<EntityId>();
                    expired.Add(kv.Key);
                }
            }

            if (expired == null)
                return;

            for (int i = 0; i < expired.Count; i++)
            {
                var id = expired[i];
                ctx.World.Components.RemoveAll(id);
                ctx.World.Entities.Destroy(id);
                ctx.Events.Emit(CoreEvents.EntityDestroyed, id);
            }
        }
    }
}
