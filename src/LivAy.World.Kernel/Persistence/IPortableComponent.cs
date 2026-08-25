using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;

namespace LivAy.World.Kernel.Persistence
{
    /// <summary>
    /// 스스로 저장될 수 있는 것 — Component와 Command payload가 이것을 구현한다.
    /// <b>Plugin이 정의한 것이 저장되는 유일한 길이다.</b>
    ///
    /// <b>왜 필요한가.</b> 코덱은 View 어셈블리에 있고(D-09), View는 성공 기준 5(Plugin은
    /// Kernel 재컴파일 없이 설치·제거) 때문에 Plugin을 참조할 수 없다. 그래서 Plugin이
    /// 정의한 Component는 코덱 사전에 등록될 자리가 없었고 — 세계가 통째로 저장 불가능했다.
    /// 성공 기준 5와 6이 구현 위에서 충돌하던 지점이다.
    ///
    /// <b>왜 평탄한 문자열 맵인가.</b> Kernel은 의존성 0이므로(D-01) JSON을 알면 안 된다.
    /// <see cref="IComponent.HashInto"/>가 <c>StateHasher</c>라는 중립 싱크에 필드를 적는
    /// 것과 같은 꼴이다 — 여기서는 싱크가 맵이고, 그것을 JSON으로 만드는 일은 View 몫이다.
    /// 값이 문자열인 덕에 View가 어떤 라이브러리를 쓰든(System.Text.Json / Newtonsoft)
    /// 해석이 갈리지 않는다.
    ///
    /// <b>규칙.</b> 숫자는 <c>InvariantCulture</c>로 적는다 — 로케일에 따라 소수점·자릿수
    /// 구분이 달라지면 같은 세계가 기계마다 다르게 저장된다. 중첩 값은 키를 합성한다
    /// (예: <c>rel.char_el.affection</c>). <c>HashInto</c>가 기여하는 필드는 여기에도
    /// 전부 있어야 한다 — 빠진 필드는 왕복에서 조용히 기본값이 되고, 그 세계는 다른 세계다.
    /// </summary>
    public interface IPortable
    {
        /// <summary>자신을 평탄한 필드로 적는다.</summary>
        void WriteFields(IDictionary<string, string> fields);

        /// <summary>적힌 필드에서 자신을 복원한다. 새 인스턴스에 대고 호출된다.</summary>
        void ReadFields(IReadOnlyDictionary<string, string> fields);
    }

    /// <summary>스스로 저장될 수 있는 Component. 위 규칙을 그대로 따른다.</summary>
    public interface IPortableComponent : IComponent, IPortable
    {
    }
}
