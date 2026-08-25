using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Events;
using LivAy.World.Kernel.Hashing;
using LivAy.World.Kernel.Simulation;

namespace LivAy.World.Plugin.StoryAdapter
{
    /// <summary>
    /// 이 인물은 지금 숙고 중이다 — backend의 AI 호출이 도는 동안 붙어 있다.
    ///
    /// <b>지연이 세계에 들어오는 단위는 초가 아니라 Tick이다.</b> 커널에는 실시간이
    /// 없고(<c>DateTime</c>·<c>Stopwatch</c> 0개) 지속시간은 전부 Tick이다. 앱 셸이
    /// 호출 시작에 <c>story.begin_thinking</c>, 응답 도착에 <c>story.end_thinking</c>을
    /// 발행하면 그 사이의 Tick 수가 곧 생각의 길이가 되고, <see cref="CommandEnvelope.Tick"/>이
    /// 로그에 남으므로 <b>Replay가 같은 길이의 생각을 재현한다</b>. 벽시계 값을 상태에
    /// 넣었다면 재현되지 않았을 것이다.
    ///
    /// 재생 때는 LLM을 다시 부르지 않는다 — 부를 이유가 없다. 그래서 재생이 보여주는
    /// 것은 "지금 얼마나 걸리나"가 아니라 <b>그 세계가 실제로 겪은 시간</b>이다.
    /// </summary>
    [ComponentSchema("Thinking", 1)]
    public sealed class Thinking : IComponent
    {
        /// <summary>
        /// Story Manager 캐릭터 ID — 교차 참조 키 (<see cref="NarrativeState.CharacterId"/>와 같은 이유).
        /// 상한으로 끝날 때 앱 셸에 <b>누구의</b> 생각이 끝났는지 알리는 유일한 경로다.
        /// </summary>
        public string CharacterId = "";

        /// <summary>
        /// 상한까지 남은 Tick. 0에 닿으면 생각이 끝난다 — 호출이 실패했거나 응답이
        /// 영영 오지 않아도 인물이 영원히 멈춰 있지 않게 한다 (<c>Lifetime</c>과 같은 꼴).
        /// </summary>
        public int RemainingTicks;

        public void HashInto(StateHasher h)
        {
            h.Add(CharacterId);
            h.Add(RemainingTicks);
        }

        public IComponent Clone() =>
            new Thinking { CharacterId = CharacterId, RemainingTicks = RemainingTicks };
    }

    /// <summary>
    /// 생각의 상한을 Tick으로 센다. <see cref="LivAy.World.Kernel.Simulation.LifetimeSystem"/>과
    /// 같은 꼴이다 — 순회 중 제거하지 않고 모았다가 EntityId 오름차순으로 처리해
    /// 여럿이 동시에 만료돼도 Event 순서와 State Hash가 결정적이다.
    ///
    /// <b>생각하는 동안에도 세계는 돈다.</b> Tick을 세우지 않으므로 한 인물이 숙고하는
    /// 사이 다른 인물은 계속 움직인다 — 다인 세계에서 한 사람 때문에 세계가 서면 안 된다(R-13).
    /// </summary>
    public sealed class ThinkingSystem : ISystem
    {
        public string Id => "story.thinking";

        public void Update(SimContext ctx)
        {
            var thinking = ctx.World.Components.Store<Thinking>();
            List<EntityId>? ended = null;

            foreach (var kv in thinking.Ordered())
            {
                var t = kv.Value;
                if (t.RemainingTicks > 0)
                    t.RemainingTicks--;
                if (t.RemainingTicks == 0)
                {
                    if (ended == null)
                        ended = new List<EntityId>();
                    ended.Add(kv.Key);
                }
            }

            if (ended == null)
                return;

            // 상한 초과도 그냥 "끝났다"이다. World는 생각이 **끝났다**만 말하고 그것이
            // 실패였는지 완료였는지는 말하지 않는다 — exits가 "더 이상 이 세계에 없다"만
            // 말하고 죽음인지 퇴장인지는 backend가 갖는 것과 같은 규칙이다.
            for (int i = 0; i < ended.Count; i++)
            {
                string characterId = thinking.Get(ended[i]).CharacterId;
                thinking.Remove(ended[i]);
                ctx.Events.EmitWithData(StoryAdapterPlugin.ThinkingEndedEvent, ended[i],
                    ("characterId", characterId));
            }
        }
    }
}
