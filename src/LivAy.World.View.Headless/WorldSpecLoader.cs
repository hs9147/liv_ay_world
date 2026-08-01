using System.Text.Json.Nodes;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.View.Headless;

/// <summary>
/// WorldSpec JSON 로더 (schemas/world-spec.schema.json의 최소 부분집합).
/// { "worldId", "seed", "regions": [{ "id", "width", "height", "blocked": [[x,y],...] }] }
/// </summary>
public static class WorldSpecLoader
{
    public static KernelRuntime Load(string path)
    {
        var root = (JsonObject)JsonNode.Parse(File.ReadAllBytes(path))!;
        var meta = new WorldMeta
        {
            WorldId = (string)root["worldId"]!,
            Seed = ulong.Parse(root["seed"]!.ToString()),
        };
        var rt = KernelBootstrap.Create(meta);

        foreach (var n in (JsonArray)root["regions"]!)
        {
            var r = (JsonObject)n!;
            var region = new Region((string)r["id"]!, (int)r["width"]!, (int)r["height"]!);
            if (r["blocked"] is JsonArray blocked)
            {
                foreach (var cell in blocked)
                {
                    var xy = (JsonArray)cell!;
                    region.SetBlocked(new GridPos((int)xy[0]!, (int)xy[1]!), true);
                }
            }
            rt.World.Regions.Add(region.RegionId, region);
        }
        return rt;
    }
}
