using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Hashing;
using LivAy.World.Kernel.Math;

namespace LivAy.World.Kernel.Domain.Components
{
    // Core Component 9종 (기획서 §5.1, v1.3 명명 정본).

    /// <summary>논리 위치·회전·스케일. 2D는 Z=0, 회전은 밀리도(0~359999).</summary>
    [ComponentSchema("SpatialTransform", 1)]
    public sealed class SpatialTransform : IComponent
    {
        public FxVec2 Position;
        public Fx Z;
        public int RotationMilliDeg;
        public FxVec2 Scale = FxVec2.One;

        public void HashInto(StateHasher h)
        {
            h.Add(Position.X.Raw); h.Add(Position.Y.Raw); h.Add(Z.Raw);
            h.Add(RotationMilliDeg);
            h.Add(Scale.X.Raw); h.Add(Scale.Y.Raw);
        }

        public IComponent Clone() => new SpatialTransform
        {
            Position = Position, Z = Z, RotationMilliDeg = RotationMilliDeg, Scale = Scale,
        };
    }

    /// <summary>논리 그리드 좌표. Region 소속을 포함한다.</summary>
    [ComponentSchema("GridPosition", 1)]
    public sealed class GridPosition : IComponent
    {
        public string RegionId = "";
        public GridPos Value;

        public void HashInto(StateHasher h)
        {
            h.Add(RegionId);
            h.Add(Value.X); h.Add(Value.Y);
        }

        public IComponent Clone() => new GridPosition { RegionId = RegionId, Value = Value };
    }

    /// <summary>표현 자산의 논리 참조. 실제 자산 해석은 View의 Asset Profile 소관.</summary>
    [ComponentSchema("VisualRef", 1)]
    public sealed class VisualRef : IComponent
    {
        public string AssetId = "";

        public void HashInto(StateHasher h) => h.Add(AssetId);

        public IComponent Clone() => new VisualRef { AssetId = AssetId };
    }

    public enum CollisionKind { Box = 0, Circle = 1 }

    /// <summary>차원 독립 충돌 형상. Adapter가 2D/3D 형상으로 변환한다.</summary>
    [ComponentSchema("CollisionShape", 1)]
    public sealed class CollisionShape : IComponent
    {
        public CollisionKind Kind;
        public Fx Width = Fx.One;
        public Fx Height = Fx.One;

        public void HashInto(StateHasher h)
        {
            h.Add((int)Kind);
            h.Add(Width.Raw); h.Add(Height.Raw);
        }

        public IComponent Clone() => new CollisionShape { Kind = Kind, Width = Width, Height = Height };
    }

    /// <summary>
    /// 이동 속도와 목표. 속도는 밀리타일/Tick — 누적치가 1000을 넘을 때마다 1타일 이동.
    /// </summary>
    [ComponentSchema("Movement", 1)]
    public sealed class Movement : IComponent
    {
        public int MilliTilesPerTick = 1000;
        public int AccumMilli;
        public bool HasTarget;
        public GridPos Target;

        public void HashInto(StateHasher h)
        {
            h.Add(MilliTilesPerTick);
            h.Add(AccumMilli);
            h.Add(HasTarget);
            h.Add(Target.X); h.Add(Target.Y);
        }

        public IComponent Clone() => new Movement
        {
            MilliTilesPerTick = MilliTilesPerTick, AccumMilli = AccumMilli,
            HasTarget = HasTarget, Target = Target,
        };
    }

    /// <summary>검색·규칙용 태그. 소유측이 정렬 삽입을 유지한다(해시는 저장 순서를 따른다).</summary>
    [ComponentSchema("Tags", 1)]
    public sealed class Tags : IComponent
    {
        public List<string> Values = new List<string>();

        public void HashInto(StateHasher h)
        {
            h.Add(Values.Count);
            for (int i = 0; i < Values.Count; i++)
                h.Add(Values[i]);
        }

        public IComponent Clone() => new Tags { Values = new List<string>(Values) };
    }

    /// <summary>임시 객체 수명(Tick). 0 도달 시 LifetimeSystem이 제거한다(후속 구현).</summary>
    [ComponentSchema("Lifetime", 1)]
    public sealed class Lifetime : IComponent
    {
        public int RemainingTicks;

        public void HashInto(StateHasher h) => h.Add(RemainingTicks);

        public IComponent Clone() => new Lifetime { RemainingTicks = RemainingTicks };
    }

    /// <summary>생성자·플러그인·플레이어 소유권.</summary>
    [ComponentSchema("Ownership", 1)]
    public sealed class Ownership : IComponent
    {
        public string OwnerType = "";
        public string OwnerId = "";

        public void HashInto(StateHasher h)
        {
            h.Add(OwnerType); h.Add(OwnerId);
        }

        public IComponent Clone() => new Ownership { OwnerType = OwnerType, OwnerId = OwnerId };
    }

    /// <summary>저장 대상 여부.</summary>
    [ComponentSchema("Persistence", 1)]
    public sealed class Persistence : IComponent
    {
        public bool Save = true;

        public void HashInto(StateHasher h) => h.Add(Save);

        public IComponent Clone() => new Persistence { Save = Save };
    }
}
