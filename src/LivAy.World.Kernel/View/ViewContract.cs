using System.Collections.Generic;

namespace LivAy.World.Kernel.View
{
    /// <summary>플러그인이 표현에 공개하는 논리 상태. 엔진/모델을 참조하지 않는다.</summary>
    public interface IVisualStateSource { string GetVisualState(long tick); }
    public interface IPropertyViewSource { IEnumerable<KeyValuePair<string,string>> PublicProperties(); }
    // View Contract (설계서 §9.1). D-13 가드레일:
    //  1) 여기를 통과하는 모든 타입은 직렬화 가능한 DTO — 콜백·델리게이트·Kernel 내부 참조 금지
    //  2) View→Kernel 질의 없음 — 단방향 푸시만
    //  3) Unity 전용 개념(Addressables 키, GameObject 경로) 유입 금지 — 논리 ID만

    public sealed class EntityViewDto
    {
        public string Id = "";
        public string RegionId = "";
        public int X;
        public int Y;
        /// <summary>논리 Asset ID. 실제 자산 해석은 View의 Asset Profile 소관.</summary>
        public string? AssetId;
        public string VisualState = "";
        public bool MetricPosition;
        public long PositionMillimetresX,PositionMillimetresY;
        public int SpeedMillimetresPerSecond;
        public Dictionary<string,string> Properties = new Dictionary<string,string>();
        public string[] Tags = System.Array.Empty<string>();
    }

    public sealed class RegionViewDto
    {
        public string RegionId = "";
        public int Width;
        public int Height;
        /// <summary>행 우선 충돌 레이어 (0=통과, 1=차단).</summary>
        public byte[] Collision = System.Array.Empty<byte>();
    }

    public sealed class WorldViewSnapshot
    {
        public string WorldId = "";
        public long Tick;
        public RegionViewDto[] Regions = System.Array.Empty<RegionViewDto>();
        public EntityViewDto[] Entities = System.Array.Empty<EntityViewDto>();
    }

    public sealed class ChangeSetViewDto
    {
        public string ChangeSetId = "";
        public EntityViewDto[] Created = System.Array.Empty<EntityViewDto>();
        public EntityViewDto[] Updated = System.Array.Empty<EntityViewDto>();
        public string[] Destroyed = System.Array.Empty<string>();
        public RegionViewDto[] ChangedRegions = System.Array.Empty<RegionViewDto>();
    }

    public sealed class WorldEventDto
    {
        public long Seq;
        public string Type = "";
        public string? Source;
    }

    /// <summary>Kernel → View 단방향 푸시. View 상태는 언제든 버려도 되는 캐시다.</summary>
    public interface IViewProjection
    {
        void OnWorldLoaded(WorldViewSnapshot snapshot);
        void OnTickAdvanced(long tick, IReadOnlyList<WorldEventDto> events);
        void OnChangeSetApplied(ChangeSetViewDto changeSet);
        void OnModeChanged(int mode);   // 0 = Play, 1 = Edit (WorldMode)
    }
}
