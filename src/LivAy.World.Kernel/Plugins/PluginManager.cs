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
    /// <summary>
    /// Plugin 수명 주기 중 Validate → Load → Register 구간 (기획서 §6.9).
    /// MVP는 Hot Reload를 지원하지 않으므로 Suspend/Unload는 프로세스 재시작으로 갈음한다.
    ///
    /// 로딩 순서는 pluginId 사전순으로 고정한다 — System 실행 순서가 결정론에 들어가므로
    /// 발견 순서(파일 시스템 순서)에 의존해서는 안 된다 (KR-4).
    /// </summary>
    public sealed class PluginManager
    {
        private readonly List<PluginManifest> _loaded = new List<PluginManifest>();

        public IReadOnlyList<PluginManifest> Loaded => _loaded;

        public void LoadAll(IEnumerable<IWorldPlugin> plugins, PluginHost host)
        {
            var ordered = new List<IWorldPlugin>(plugins);
            ordered.Sort((a, b) => string.CompareOrdinal(a.Manifest.Id, b.Manifest.Id));

            foreach (var plugin in ordered)
                Load(plugin, host);
        }

        public void Load(IWorldPlugin plugin, PluginHost host)
        {
            var manifest = plugin.Manifest;
            Validate(manifest, host.World.Meta.Mode);

            foreach (var dependency in manifest.Dependencies)
                if (!_loaded.Exists(m => m.Id == dependency))
                    throw new PluginLoadError("PLUGIN_DEPENDENCY_MISSING", manifest.Id,
                        $"의존 Plugin이 먼저 로드되지 않았다: {dependency}");

            if (_loaded.Exists(m => m.Id == manifest.Id))
                throw new PluginLoadError("PLUGIN_DUPLICATE", manifest.Id, "이미 로드됨");

            plugin.Register(new Registrar(manifest, host));
            _loaded.Add(manifest);
        }

        private static void Validate(PluginManifest manifest, SpatialMode worldMode)
        {
            if (string.IsNullOrEmpty(manifest.Id))
                throw new PluginLoadError("PLUGIN_MANIFEST_INVALID", "(none)", "id가 비었다");

            foreach (char c in manifest.Id)
                if (!(char.IsLower(c) || char.IsDigit(c) || c == '_' || c == '.'))
                    throw new PluginLoadError("PLUGIN_MANIFEST_INVALID", manifest.Id,
                        "id는 소문자·숫자·'_'·'.'만 허용한다");

            if (manifest.SupportedSpatialModes.Count == 0)
                throw new PluginLoadError("PLUGIN_MANIFEST_INVALID", manifest.Id,
                    "supportedSpatialModes가 비었다");

            if (!manifest.SupportedSpatialModes.Contains(worldMode))
                throw new PluginLoadError("PLUGIN_SPATIAL_MODE_UNSUPPORTED", manifest.Id,
                    $"World의 {worldMode}를 지원하지 않는다");

            // MVP는 외부 네트워크를 금지한다 (기획서 §6.9, D-10)
            if (manifest.Permissions.Contains(PluginPermission.ExternalNetwork))
                throw new PluginLoadError("PLUGIN_PERMISSION_DENIED", manifest.Id,
                    "external.network은 MVP에서 금지 — 네트워크는 앱 셸이 전담한다");
        }

        /// <summary>
        /// 권한은 등록 시점에 선언적으로 집행한다. 실행 시점의 세밀한 집행
        /// (변경 API 호출마다 대조)은 후속 — 그때는 가드된 World 파사드가 필요하다.
        /// </summary>
        private sealed class Registrar : IPluginRegistrar
        {
            private readonly PluginManifest _manifest;
            private readonly PluginHost _host;

            public Registrar(PluginManifest manifest, PluginHost host)
            {
                _manifest = manifest;
                _host = host;
            }

            public string PluginId => _manifest.Id;

            public void AddComponent<T>() where T : class, IComponent
            {
                Require(PluginPermission.WorldWrite, "Component 등록");
                // Staging·승격 런타임에는 복제된 World가 이미 스토어를 갖고 있다
                _host.World.Components.RegisterIfAbsent<T>();
            }

            public void AddSystem(ISystem system)
            {
                Require(PluginPermission.WorldWrite, "System 등록");
                if (!system.Id.StartsWith(_manifest.Id + ".", StringComparison.Ordinal))
                    throw new PluginLoadError("PLUGIN_NAMESPACE_VIOLATION", _manifest.Id,
                        $"System id는 '{_manifest.Id}.' 프리픽스를 써야 한다: {system.Id}");
                _host.AddSystem(system);
            }

            public void AddCommand(CommandDescriptor descriptor)
            {
                if (!descriptor.Type.StartsWith(_manifest.Id + ".", StringComparison.Ordinal))
                    throw new PluginLoadError("PLUGIN_NAMESPACE_VIOLATION", _manifest.Id,
                        $"Command 타입은 '{_manifest.Id}.' 프리픽스를 써야 한다: {descriptor.Type}");

                foreach (var permission in descriptor.RequiredPermissions)
                    Require(permission, $"Command '{descriptor.Type}' 등록");

                _host.Registry.Register(descriptor);
            }

            public void AddValidator(IValidator validator)
            {
                Require(PluginPermission.WorldRead, "Validator 등록");
                _host.Validation.Register(validator);
            }

            public RngStream GetRngStream() => _host.World.Rng.GetStream($"plugin.{_manifest.Id}");

            public IPluginState State => new PluginState(_manifest.Id, _host.World);

            private void Require(PluginPermission permission, string what)
            {
                if (!_manifest.Permissions.Contains(permission))
                    throw new PluginLoadError("PLUGIN_PERMISSION_DENIED", _manifest.Id,
                        $"{what}에 {permission} 권한이 필요하다");
            }
        }

        private sealed class PluginState : IPluginState
        {
            private readonly string _prefix;
            private readonly WorldState _world;

            public PluginState(string pluginId, WorldState world)
            {
                _prefix = $"plugin.{pluginId}.";
                _world = world;
            }

            public string? Get(string key) =>
                _world.Globals.TryGetValue(_prefix + key, out var value) ? value : null;

            public void Set(string key, string value) => _world.Globals[_prefix + key] = value;
        }
    }

    /// <summary>Plugin이 등록 대상으로 접근하는 Kernel 표면.</summary>
    public sealed class PluginHost
    {
        public WorldState World { get; }
        public CommandRegistry Registry { get; }
        public ValidationService Validation { get; }
        private readonly Action<ISystem> _addSystem;

        public PluginHost(WorldState world, CommandRegistry registry,
            ValidationService validation, Action<ISystem> addSystem)
        {
            World = world;
            Registry = registry;
            Validation = validation;
            _addSystem = addSystem;
        }

        internal void AddSystem(ISystem system) => _addSystem(system);
    }
}
