using LivAy.World.Kernel.Plugins;
using LivAy.World.Kernel.WorldModel;
namespace LivAy.World.Plugin.Town
{
    public sealed class TownPlugin : IWorldPlugin
    {
        public PluginManifest Manifest { get; } = new PluginManifest {
            Id="town",Version="0.1.0",RuntimeVersion="1.x",SupportedSpatialModes={SpatialMode.Grid2D},Permissions={PluginPermission.WorldWrite}
        };
        public void Register(IPluginRegistrar registrar) => registrar.AddComponent<ObjectProfile>();
    }
}
