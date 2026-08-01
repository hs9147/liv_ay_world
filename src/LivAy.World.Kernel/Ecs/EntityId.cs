using System;

namespace LivAy.World.Kernel.Ecs
{
    /// <summary>
    /// Index + Generation. 슬롯 재사용 시 Generation이 증가해 dangling 참조를 검출한다.
    /// 순회·해시는 항상 이 타입의 오름차순(Index, Generation)을 기준으로 한다 (KR-4).
    /// </summary>
    public readonly struct EntityId : IEquatable<EntityId>, IComparable<EntityId>
    {
        public readonly int Index;
        public readonly int Generation;

        public EntityId(int index, int generation)
        {
            Index = index;
            Generation = generation;
        }

        public bool Equals(EntityId other) => Index == other.Index && Generation == other.Generation;
        public override bool Equals(object? obj) => obj is EntityId id && Equals(id);
        public override int GetHashCode() => (Index, Generation).GetHashCode();

        public int CompareTo(EntityId other)
        {
            int c = Index.CompareTo(other.Index);
            return c != 0 ? c : Generation.CompareTo(other.Generation);
        }

        public static bool operator ==(EntityId a, EntityId b) => a.Equals(b);
        public static bool operator !=(EntityId a, EntityId b) => !a.Equals(b);

        /// <summary>로그·Tool 응답용 표기: "e{Index}g{Generation}"</summary>
        public override string ToString() => $"e{Index}g{Generation}";

        public static bool TryParse(string text, out EntityId id)
        {
            id = default;
            if (text.Length < 4 || text[0] != 'e') return false;
            int g = text.IndexOf('g', 1);
            if (g < 0) return false;
            if (!int.TryParse(text.Substring(1, g - 1), out int index)) return false;
            if (!int.TryParse(text.Substring(g + 1), out int gen)) return false;
            id = new EntityId(index, gen);
            return true;
        }
    }
}
