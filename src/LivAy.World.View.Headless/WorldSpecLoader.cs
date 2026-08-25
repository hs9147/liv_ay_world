using System.Text.Json.Nodes;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.View.Headless;

/// <summary>
/// WorldSpec JSON → <see cref="WorldSpec"/> DTO (schemas/world-spec.schema.json).
/// 월드 구성은 Kernel의 <see cref="WorldSpec.Build"/>가 담당한다 — Unity 로더와
/// 같은 코드를 쓰기 위해서다.
/// </summary>
public static class WorldSpecLoader
{
    public static KernelRuntime Load(string path) => Parse(File.ReadAllText(path)).Build();

    public static WorldSpec Parse(string json)
    {
        var root = (JsonObject)JsonNode.Parse(json)!;
        var spec = new WorldSpec
        {
            WorldId = (string)root["worldId"]!,
            Seed = ulong.Parse(root["seed"]!.ToString()),
            Mode = WorldSpec.ParseMode((string?)root["spatialMode"]),
        };

        foreach (var n in (JsonArray)root["regions"]!)
        {
            var r = (JsonObject)n!;
            var region = new RegionSpec
            {
                Id = (string)r["id"]!,
                Description = (string?)r["description"] ?? "",
                Width = (int)r["width"]!,
                Height = (int)r["height"]!,
            };
            if (r["spawnPoints"] is JsonArray spawnPoints)
                foreach (var sp in spawnPoints)
                {
                    var o = (JsonObject)sp!;
                    region.SpawnPoints.Add(new GridPos((int)o["x"]!, (int)o["y"]!));
                }
            if (r["blocked"] is JsonArray blocked)
            {
                foreach (var cell in blocked)
                {
                    var xy = (JsonArray)cell!;
                    region.Blocked.Add(new GridPos((int)xy[0]!, (int)xy[1]!));
                }
            }
            spec.Regions.Add(region);
        }

        if (root["globals"] is JsonObject globals)
        {
            foreach (var kv in globals)
                spec.Globals[kv.Key] = (string)kv.Value!;
        }

        if (root["entities"] is JsonArray entities)
        {
            foreach (var n in entities)
            {
                var e = (JsonObject)n!;
                var pos = (JsonObject)e["pos"]!;
                var entity = new EntitySpec
                {
                    RegionId = (string)e["regionId"]!,
                    Pos = new GridPos((int)pos["x"]!, (int)pos["y"]!),
                    Asset = (string?)e["asset"],
                    Speed = (int?)e["speed"],
                    Lifetime = (int?)e["lifetime"],
                };
                if (e["tags"] is JsonArray tags)
                {
                    entity.Tags = new List<string>();
                    foreach (var t in tags)
                        entity.Tags.Add((string)t!);
                }
                spec.Entities.Add(entity);
            }
        }
        return spec;
    }
}
