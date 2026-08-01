using System;
using LivAy.World.Kernel.Hashing;

namespace LivAy.World.Kernel.Ecs
{
    /// <summary>
    /// Component는 상태 데이터만 보유하는 POCO다.
    /// HashInto는 결정론 검증(StateHash)의 일부 — 모든 권위 필드를 순서 고정으로 기여해야 한다.
    /// </summary>
    public interface IComponent
    {
        void HashInto(StateHasher h);

        /// <summary>
        /// 깊은 복사 (Staging 생성용, D-05). 구현 누락은 WorldHost.Begin의
        /// 해시 동등성 검증이 런타임에 잡아낸다.
        /// </summary>
        IComponent Clone();
    }

    /// <summary>Component 이름·스키마 버전. 직렬화·Tool 응답·Template이 이 이름을 공유한다.</summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class ComponentSchemaAttribute : Attribute
    {
        public string Name { get; }
        public int Version { get; }

        public ComponentSchemaAttribute(string name, int version)
        {
            Name = name;
            Version = version;
        }
    }
}
