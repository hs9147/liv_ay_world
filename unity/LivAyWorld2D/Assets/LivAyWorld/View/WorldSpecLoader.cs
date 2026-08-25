// Unity 컴파일은 nullable을 켜지 않는다. 이 파일은 테스트 프로젝트(nullable 켜짐)에도
// 링크되므로 실제 컴파일 조건을 명시해 경고 차이를 없앤다.
#nullable disable

using System.Collections.Generic;
using System.IO;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.WorldModel;
using Newtonsoft.Json.Linq;

namespace LivAy.World.View.Unity2D
{
    /// <summary>
    /// WorldSpec JSON → <see cref="WorldSpec"/> DTO (schemas/world-spec.schema.json).
    ///
    /// Headless의 동명 로더와 짝을 이룬다. 파싱 라이브러리만 다르고(Newtonsoft vs
    /// System.Text.Json — D-09) <b>월드 구성은 양쪽 모두 Kernel의
    /// <see cref="WorldSpec.Build"/>를 호출한다.</b> 결정론에 영향을 주는 코드가
    /// 한 곳에만 있어야 "같은 Spec이면 같은 State Hash"가 성립한다 (성공 기준 1).
    /// </summary>
    public static class WorldSpecLoader
    {
        public static KernelRuntime Load(string path) =>
            Parse(File.ReadAllText(path)).Build();

        public static WorldSpec Parse(string json)
        {
            var root = JObject.Parse(json);
            var spec = new WorldSpec
            {
                WorldId = (string)root["worldId"],
                Seed = ulong.Parse((string)root["seed"]),
                Mode = WorldSpec.ParseMode((string)root["spatialMode"]),
            };

            foreach (var n in (JArray)root["regions"])
            {
                var r = (JObject)n;
                var region = new RegionSpec
                {
                    Id = (string)r["id"],
                    Description = (string)r["description"] ?? "",
                    Width = (int)r["width"],
                    Height = (int)r["height"],
                };
                if (r["spawnPoints"] is JArray spawnPoints)
                    foreach (var sp in spawnPoints)
                        region.SpawnPoints.Add(new GridPos((int)sp["x"], (int)sp["y"]));
                if (r["blocked"] is JArray blocked)
                {
                    foreach (var cell in blocked)
                    {
                        var xy = (JArray)cell;
                        region.Blocked.Add(new GridPos((int)xy[0], (int)xy[1]));
                    }
                }
                spec.Regions.Add(region);
            }

            if (root["globals"] is JObject globals)
            {
                foreach (var kv in globals)
                    spec.Globals[kv.Key] = (string)kv.Value;
            }

            if (root["entities"] is JArray entities)
            {
                foreach (var n in entities)
                {
                    var e = (JObject)n;
                    var pos = (JObject)e["pos"];
                    var entity = new EntitySpec
                    {
                        RegionId = (string)e["regionId"],
                        Pos = new GridPos((int)pos["x"], (int)pos["y"]),
                        Asset = (string)e["asset"],
                        Speed = (int?)e["speed"],
                        Lifetime = (int?)e["lifetime"],
                    };
                    if (e["tags"] is JArray tags)
                    {
                        entity.Tags = new List<string>();
                        foreach (var t in tags)
                            entity.Tags.Add((string)t);
                    }
                    spec.Entities.Add(entity);
                }
            }
            return spec;
        }
    }
}
