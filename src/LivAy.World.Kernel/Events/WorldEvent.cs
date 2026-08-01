using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Ecs;

namespace LivAy.World.Kernel.Events
{
    /// <summary>이미 발생한 사실. Core Event 타입명은 기획서 §6.5를 따른다.</summary>
    public sealed class WorldEvent
    {
        public long Seq;
        public string Type = "";
        public long Tick;
        public EntityId? Source;
        public SortedDictionary<string, string> Data =
            new SortedDictionary<string, string>(StringComparer.Ordinal);
    }

    public static class CoreEvents
    {
        public const string WorldLoaded = "WORLD_LOADED";
        public const string EntitySpawned = "ENTITY_SPAWNED";
        public const string EntityDestroyed = "ENTITY_DESTROYED";
        public const string EntityMoved = "ENTITY_MOVED";
        public const string MoveBlocked = "MOVE_BLOCKED";
        public const string PropertyChanged = "PROPERTY_CHANGED";
        public const string CommandFailed = "COMMAND_FAILED";
    }
}
