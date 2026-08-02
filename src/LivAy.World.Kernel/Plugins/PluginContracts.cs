using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Rng;
using LivAy.World.Kernel.Simulation;
using LivAy.World.Kernel.Validation;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Plugins
{
    /// <summary>schemas/plugin-manifest.schema.json의 permissions와 1:1.</summary>
    public enum PluginPermission
    {
        WorldRead, WorldWrite, EntitySpawn, EntityDestroy,
        EventEmit, AssetLoad, PersistenceWrite, ExternalNetwork,
    }

    /// <summary>
    /// Plugin 선언. schemas/plugin-manifest.schema.json이 정본이고 코드가 이를 따른다(D-08).
    /// Kernel은 의존성 0이라 JSON을 파싱하지 않는다 — Manifest는 코드로 선언하고,
    /// plugin.json과의 일치는 테스트가 대조한다.
    /// </summary>
    public sealed class PluginManifest
    {
        public string Id = "";
        public string Version = "0.1.0";
        public string RuntimeVersion = "1.x";
        public List<string> Dependencies = new List<string>();
        public List<SpatialMode> SupportedSpatialModes = new List<SpatialMode>();
        public List<PluginPermission> Permissions = new List<PluginPermission>();
    }

    /// <summary>Plugin 진입점. 시작 시 Register가 1회 호출된다.</summary>
    public interface IWorldPlugin
    {
        PluginManifest Manifest { get; }
        void Register(IPluginRegistrar r);
    }

    /// <summary>
    /// Plugin이 Kernel에 요소를 등록하는 유일한 통로. 모든 등록은 Manifest 권한과
    /// 대조되며, Command 타입은 "{pluginId}." 프리픽스가 강제된다 (설계서 §6.3).
    /// </summary>
    public interface IPluginRegistrar
    {
        string PluginId { get; }

        void AddComponent<T>() where T : class, IComponent;
        void AddSystem(ISystem system);
        void AddCommand(CommandDescriptor descriptor);
        void AddValidator(IValidator validator);

        /// <summary>"plugin.{pluginId}" 전용 RNG 스트림 (ADR-015).</summary>
        RngStream GetRngStream();

        /// <summary>PluginStates[pluginId] 접근. 저장·복원 대상이다.</summary>
        IPluginState State { get; }
    }

    /// <summary>Plugin별 영속 상태. 문자열 키/값만 — Snapshot 직렬화를 단순하게 유지한다.</summary>
    public interface IPluginState
    {
        string? Get(string key);
        void Set(string key, string value);
    }

    /// <summary>Manifest 검증·권한 위반 사유.</summary>
    public sealed class PluginLoadError : Exception
    {
        public string Code { get; }
        public string PluginId { get; }

        public PluginLoadError(string code, string pluginId, string message)
            : base($"[{code}] {pluginId}: {message}")
        {
            Code = code;
            PluginId = pluginId;
        }
    }
}
