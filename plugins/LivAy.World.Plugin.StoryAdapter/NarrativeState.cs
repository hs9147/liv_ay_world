using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Hashing;

namespace LivAy.World.Plugin.StoryAdapter
{
    /// <summary>
    /// 캐릭터의 서사 상태 (schemas/story-adapter/narrative-state.schema.json).
    /// Story Manager 상태 모델(감정 희·노·애·락, 관계 호의/악의)의 World 측 사본이며
    /// 원본 소유권은 backend에 있다.
    ///
    /// 관계 맵은 SortedDictionary다 — 해시가 삽입 순서에 흔들리면 안 된다 (KR-4).
    /// </summary>
    [ComponentSchema("NarrativeState", 1)]
    public sealed class NarrativeState : IComponent
    {
        public const int MinValue = 0;
        public const int MaxValue = 100;

        /// <summary>Story Manager 캐릭터 ID — 교차 참조 키.</summary>
        public string CharacterId = "";

        public int Joy = 50;
        public int Anger = 50;
        public int Sorrow = 50;
        public int Pleasure = 50;

        /// <summary>상대 characterId → 호의 0~100.</summary>
        public SortedDictionary<string, int> Affinity =
            new SortedDictionary<string, int>(StringComparer.Ordinal);

        /// <summary>상대 characterId → 악의 0~100.</summary>
        public SortedDictionary<string, int> Hostility =
            new SortedDictionary<string, int>(StringComparer.Ordinal);

        public static int Clamp(int value) =>
            value < MinValue ? MinValue : value > MaxValue ? MaxValue : value;

        public void HashInto(StateHasher h)
        {
            h.Add(CharacterId);
            h.Add(Joy); h.Add(Anger); h.Add(Sorrow); h.Add(Pleasure);
            HashMap(h, Affinity);
            HashMap(h, Hostility);
        }

        private static void HashMap(StateHasher h, SortedDictionary<string, int> map)
        {
            h.Add(map.Count);
            foreach (var kv in map)
            {
                h.Add(kv.Key);
                h.Add(kv.Value);
            }
        }

        public IComponent Clone() => new NarrativeState
        {
            CharacterId = CharacterId,
            Joy = Joy, Anger = Anger, Sorrow = Sorrow, Pleasure = Pleasure,
            Affinity = new SortedDictionary<string, int>(Affinity, StringComparer.Ordinal),
            Hostility = new SortedDictionary<string, int>(Hostility, StringComparer.Ordinal),
        };
    }
}
