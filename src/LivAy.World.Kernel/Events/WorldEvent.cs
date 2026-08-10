using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;

namespace LivAy.World.Kernel.Events
{
    /// <summary>
    /// 이미 발생한 사실. Core Event 타입명은 기획서 §6.5를 따른다.
    /// 계약은 schemas/events/world-event.schema.json.
    ///
    /// 인스턴스는 <see cref="EventLog"/>가 재사용한다 — Tick 경계를 넘겨 보관하지
    /// 않는다. 필요하면 값을 복사해 둔다 (<c>ViewProjector.Event</c>가 그렇게 한다).
    /// </summary>
    public sealed class WorldEvent
    {
        public long Seq;
        public string Type = "";
        public long Tick;
        public EntityId? Source;

        /// <summary>
        /// 좌표 payload. 문자열 맵에 담지 않는 이유는 이동 이벤트가 Tick당 엔티티
        /// 수만큼 발행되기 때문이다 — 딕셔너리와 <c>int.ToString()</c>이 Tick 할당
        /// 예산(K-10)을 그대로 잡아먹는다 (성능가이드라인 KR-2·§2.4).
        /// </summary>
        public int X;
        public int Y;
        public bool HasPos;

        /// <summary>
        /// 그 밖의 문자열 payload. <b>쓰지 않으면 null</b>이라 할당이 없다.
        /// 발행 빈도가 낮은 경로(Command·Plugin) 전용이다.
        /// </summary>
        public SortedDictionary<string, string>? Data;

        /// <summary>재사용 슬롯을 새 이벤트로 초기화한다. 이전 payload는 버린다.</summary>
        internal void Reset(long seq, string type, long tick, EntityId? source)
        {
            Seq = seq;
            Type = type;
            Tick = tick;
            Source = source;
            X = 0;
            Y = 0;
            HasPos = false;
            Data?.Clear();   // 딕셔너리 자체는 남겨 재사용한다
        }

        internal void SetData(string key, string value)
        {
            Data ??= new SortedDictionary<string, string>(StringComparer.Ordinal);
            Data[key] = value;
        }

        /// <summary>payload 조회. 좌표는 <see cref="X"/>·<see cref="Y"/>에 있다.</summary>
        public string? GetData(string key) =>
            Data != null && Data.TryGetValue(key, out var v) ? v : null;
    }

    public static class CoreEvents
    {
        public const string WorldLoaded = "WORLD_LOADED";
        public const string EntitySpawned = "ENTITY_SPAWNED";
        public const string EntityDestroyed = "ENTITY_DESTROYED";
        public const string EntityMoved = "ENTITY_MOVED";
        public const string MoveBlocked = "MOVE_BLOCKED";
        public const string RegionEntered = "REGION_ENTERED";
        public const string RegionExited = "REGION_EXITED";
        public const string PropertyChanged = "PROPERTY_CHANGED";
        public const string CommandFailed = "COMMAND_FAILED";
    }
}
