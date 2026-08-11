using System.Collections.Generic;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;

namespace LivAy.World.Kernel.WorldModel
{
    /// <summary>
    /// 플레이어 소유 엔티티는 세계의 일부가 아니라 <b>방문자</b>다.
    ///
    /// 사용자는 한 명의 비아토레이고 유일한 존재다 — 과거나 미래로 가도 자기 자신을
    /// 만나지 않는다. 그런데 세계를 <b>다른 세계의 상태로부터</b> 만드는 연산은
    /// 그 상태에 있던 비아토레까지 복제한다. 분기 발행이 첫 사례이고,
    /// 스냅샷 적재(과거·미래로의 이동)가 그다음이다.
    ///
    /// 따라서 규칙은 분기에 국한되지 않는다: <b>다른 세계의 상태로 세계를 만들 때
    /// 방문자는 따라오지 않는다.</b> 비아토레가 그 세계로 가는 것은 복제가 아니라
    /// 이동이며, 이동은 이 커널 밖(Control Plane)에서 일어난다.
    /// </summary>
    public static class VisitorPresence
    {
        /// <summary>
        /// <see cref="Ownership.OwnerType"/>의 플레이어 값. 스키마가 예고한 어휘다
        /// (schemas/components/Ownership.schema.json — "생성자·플러그인·플레이어 소유권").
        /// </summary>
        public const string PlayerOwnerType = "player";

        /// <summary>
        /// 방문자를 제거한다. 제거한 수를 돌려준다.
        /// Event를 발행하지 않는다 — 새로 만들어지는 세계는 그들을 가진 적이 없다.
        /// </summary>
        public static int StripFrom(WorldState world)
        {
            List<EntityId>? doomed = null;
            foreach (var kv in world.Components.Store<Ownership>().Ordered())
            {
                if (kv.Value.OwnerType != PlayerOwnerType)
                    continue;
                doomed = doomed ?? new List<EntityId>();
                doomed.Add(kv.Key);
            }
            if (doomed == null)
                return 0;

            // Ordered()는 EntityId 오름차순이므로 그 순서를 그대로 따른다 (ADR-015)
            for (int i = 0; i < doomed.Count; i++)
            {
                world.Components.RemoveAll(doomed[i]);
                world.Entities.Destroy(doomed[i]);
            }
            return doomed.Count;
        }
    }
}
