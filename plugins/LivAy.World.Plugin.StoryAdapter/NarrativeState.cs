using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Hashing;

namespace LivAy.World.Plugin.StoryAdapter
{
    /// <summary>
    /// 한 인물이 다른 인물에게 갖는 감정 (backend <c>relationships</c> 4축).
    ///
    /// 네 축을 **한 레코드로 묶는다** — 축마다 맵을 두면 호의만 있고 신뢰는 없는 상대가
    /// 표현 가능해지는데, backend는 그런 값을 낼 수 없다. 낼 수 없는 상태를 담을 수 있는
    /// 자료구조는 언젠가 그 상태로 채워진다.
    /// </summary>
    public struct Relation : IEquatable<Relation>
    {
        /// <summary>호의 0~100.</summary>
        public int Affection;
        /// <summary>악의 0~100.</summary>
        public int Hostility;
        /// <summary>신뢰 0~100.</summary>
        public int Trust;
        /// <summary>두려움 0~100.</summary>
        public int Fear;

        public bool Equals(Relation other) =>
            Affection == other.Affection && Hostility == other.Hostility
            && Trust == other.Trust && Fear == other.Fear;

        public override bool Equals(object? obj) => obj is Relation r && Equals(r);

        public override int GetHashCode() =>
            (Affection * 397 ^ Hostility) * 397 ^ (Trust * 397 ^ Fear);
    }

    /// <summary>
    /// 캐릭터의 서사 상태 (schemas/story-adapter/narrative-state.schema.json).
    /// Story Manager 상태 모델의 World 측 사본이며 원본 소유권은 backend에 있다.
    ///
    /// <b>어휘는 backend를 따른다.</b> 감정 희·노·애·락 = <c>joy/anger/sadness/pleasure</c>
    /// (<c>story_manager._EMO_EN_KO</c>), 관계 호의·악의·신뢰·두려움 =
    /// <c>affection/hostility/trust/fear</c> (<c>content.CharacterRelationship</c>).
    /// world가 이름을 따로 지으면 어댑터마다 매핑표를 다시 쓰게 된다.
    ///
    /// 관계 맵은 SortedDictionary다 — 해시가 삽입 순서에 흔들리면 안 된다 (KR-4).
    /// </summary>
    [ComponentSchema("NarrativeState", 2)]
    public sealed class NarrativeState : IComponent
    {
        public const int MinValue = 0;
        public const int MaxValue = 100;

        /// <summary>Story Manager 캐릭터 ID — 교차 참조 키.</summary>
        public string CharacterId = "";

        public int Joy = 50;
        public int Anger = 50;
        public int Sadness = 50;
        public int Pleasure = 50;

        /// <summary>상대 characterId → 그 상대에 대한 감정 4축.</summary>
        public SortedDictionary<string, Relation> Relations =
            new SortedDictionary<string, Relation>(StringComparer.Ordinal);

        public static int Clamp(int value) =>
            value < MinValue ? MinValue : value > MaxValue ? MaxValue : value;

        public void HashInto(StateHasher h)
        {
            h.Add(CharacterId);
            h.Add(Joy); h.Add(Anger); h.Add(Sadness); h.Add(Pleasure);
            h.Add(Relations.Count);
            foreach (var kv in Relations)
            {
                h.Add(kv.Key);
                h.Add(kv.Value.Affection);
                h.Add(kv.Value.Hostility);
                h.Add(kv.Value.Trust);
                h.Add(kv.Value.Fear);
            }
        }

        public IComponent Clone() => new NarrativeState
        {
            CharacterId = CharacterId,
            Joy = Joy, Anger = Anger, Sadness = Sadness, Pleasure = Pleasure,
            Relations = new SortedDictionary<string, Relation>(Relations, StringComparer.Ordinal),
        };
    }
}
