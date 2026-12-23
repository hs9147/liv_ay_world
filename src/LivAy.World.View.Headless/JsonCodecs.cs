using System.Text.Json.Nodes;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Persistence;
using LivAy.World.Kernel.Plugins;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.View.Headless;

/// <summary>Component별 JSON 변환 (D-09: 직렬화는 Kernel 밖). 스키마 이름은 [ComponentSchema]와 일치.</summary>
public static class ComponentJsonCodecs
{
    public delegate JsonObject Writer(IComponent component);
    public delegate IComponent Reader(JsonObject json);

    private static readonly Dictionary<string, (Writer Write, Reader Read)> Codecs = new()
    {
        ["SpatialTransform"] = (
            c => { var t = (SpatialTransform)c; return new JsonObject
            {
                ["px"] = t.Position.X.Raw, ["py"] = t.Position.Y.Raw, ["z"] = t.Z.Raw,
                ["rot"] = t.RotationMilliDeg,
                ["sx"] = t.Scale.X.Raw, ["sy"] = t.Scale.Y.Raw,
            }; },
            j => new SpatialTransform
            {
                Position = new FxVec2(Fx.FromRaw((long)j["px"]!), Fx.FromRaw((long)j["py"]!)),
                Z = Fx.FromRaw((long)j["z"]!),
                RotationMilliDeg = (int)j["rot"]!,
                Scale = new FxVec2(Fx.FromRaw((long)j["sx"]!), Fx.FromRaw((long)j["sy"]!)),
            }),

        ["GridPosition"] = (
            c => { var g = (GridPosition)c; return new JsonObject
            {
                ["region"] = g.RegionId, ["x"] = g.Value.X, ["y"] = g.Value.Y,
            }; },
            j => new GridPosition
            {
                RegionId = (string)j["region"]!,
                Value = new GridPos((int)j["x"]!, (int)j["y"]!),
            }),

        ["VisualRef"] = (
            c => new JsonObject { ["asset"] = ((VisualRef)c).AssetId },
            j => new VisualRef { AssetId = (string)j["asset"]! }),

        ["CollisionShape"] = (
            c => { var s = (CollisionShape)c; return new JsonObject
            {
                ["kind"] = (int)s.Kind, ["w"] = s.Width.Raw, ["h"] = s.Height.Raw,
            }; },
            j => new CollisionShape
            {
                Kind = (CollisionKind)(int)j["kind"]!,
                Width = Fx.FromRaw((long)j["w"]!),
                Height = Fx.FromRaw((long)j["h"]!),
            }),

        ["Movement"] = (
            c => { var m = (Movement)c; return new JsonObject
            {
                ["speed"] = m.MilliTilesPerTick, ["accum"] = m.AccumMilli,
                ["hasTarget"] = m.HasTarget, ["tx"] = m.Target.X, ["ty"] = m.Target.Y,
            }; },
            j => new Movement
            {
                MilliTilesPerTick = (int)j["speed"]!,
                AccumMilli = (int)j["accum"]!,
                HasTarget = (bool)j["hasTarget"]!,
                Target = new GridPos((int)j["tx"]!, (int)j["ty"]!),
            }),

        ["Tags"] = (
            c => { var arr = new JsonArray();
                foreach (var v in ((Tags)c).Values) arr.Add(v);
                return new JsonObject { ["values"] = arr }; },
            j => { var t = new Tags();
                foreach (var n in (JsonArray)j["values"]!) t.Values.Add((string)n!);
                return t; }),

        ["Lifetime"] = (
            c => new JsonObject { ["remaining"] = ((Lifetime)c).RemainingTicks },
            j => new Lifetime { RemainingTicks = (int)j["remaining"]! }),

        ["Ownership"] = (
            c => { var o = (Ownership)c; return new JsonObject
            {
                ["type"] = o.OwnerType, ["id"] = o.OwnerId,
            }; },
            j => new Ownership { OwnerType = (string)j["type"]!, OwnerId = (string)j["id"]! }),

        ["Persistence"] = (
            c => new JsonObject
            {
                ["save"] = ((LivAy.World.Kernel.Domain.Components.Persistence)c).Save,
            },
            j => new LivAy.World.Kernel.Domain.Components.Persistence
            {
                Save = (bool)j["save"]!,
            }),
    };

    /// <summary>
    /// 등록되지 않은 스키마는 <b>이름을 대고</b> 멈춘다. 사전 miss를 그대로 흘리면
    /// <c>KeyNotFoundException</c>만 남아 어느 Component 때문인지도, 왜 없는지도
    /// 알 수 없다 — 옆의 Command 코덱은 이미 이름을 댄다.
    ///
    /// 지금 여기 없는 것은 대부분 <b>Plugin이 정의한 Component</b>다. Headless가
    /// 코덱을 전부 소유하는데 성공 기준 5(Plugin은 Kernel 재컴파일 없이 설치·제거)
    /// 때문에 Plugin을 참조할 수 없어서 등록될 자리가 없다. 코덱을 Plugin이 내도록
    /// 여는 것이 후속이고, 그때까지는 조용히 빠뜨리는 대신 여기서 멈춘다.
    /// </summary>
    public static JsonObject Write(string schemaName, IComponent component)
    {
        if (Codecs.TryGetValue(schemaName, out var codec))
            return codec.Write(component);

        // Core가 아닌 것 — Plugin Component다. 스스로 저장될 수 있으면 그렇게 한다.
        if (component is IPortableComponent portable)
        {
            var fields = new SortedDictionary<string, string>(StringComparer.Ordinal);
            portable.WriteFields(fields);
            var json = new JsonObject();
            foreach (var kv in fields)
                json[kv.Key] = kv.Value;
            return json;
        }
        throw new NotSupportedException(
            $"no component codec for schema: {schemaName} — Core 코덱에도 없고 " +
            $"{nameof(IPortableComponent)}도 구현하지 않았다");
    }

    /// <summary>
    /// Core Component 전용. Plugin Component가 올 수 없는 자리(MCP Tool 인자,
    /// SetComponent payload)가 쓴다 — 타입을 알 길이 없는 대신 Core만 받는다.
    /// </summary>
    public static IComponent Read(string schemaName, JsonObject json)
    {
        if (Codecs.TryGetValue(schemaName, out var codec))
            return codec.Read(json);
        throw new NotSupportedException(
            $"no component codec for schema: {schemaName} — 이 자리는 Core Component만 받는다");
    }

    /// <summary>
    /// <paramref name="componentType"/>은 저장본의 스키마 이름으로 찾은 스토어의 타입이다.
    /// Core는 사전이, Plugin은 스스로가 읽는다.
    /// </summary>
    public static IComponent Read(string schemaName, Type componentType, JsonObject json)
    {
        if (Codecs.TryGetValue(schemaName, out var codec))
            return codec.Read(json);

        var instance = Activator.CreateInstance(componentType);
        if (instance is IPortableComponent portable)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in json)
                fields[kv.Key] = (string)kv.Value!;
            portable.ReadFields(fields);
            return portable;
        }
        throw new NotSupportedException(
            $"no component codec for schema: {schemaName} — Core 코덱에도 없고 " +
            $"{nameof(IPortableComponent)}도 구현하지 않았다");
    }
}

/// <summary>WorldState 전체의 JSON Snapshot 코덱 (ISnapshotCodec 구현).</summary>
public sealed class JsonSnapshotCodec : ISnapshotCodec
{
    private readonly Dictionary<string, Type> _pluginComponents = new(StringComparer.Ordinal);

    /// <param name="plugins">
    /// 이 세계를 돌리던 Plugin. <b>복원에 필요하다</b> — 저장본은 스키마 <i>이름</i>만
    /// 담는데, 그 이름으로 스토어를 만들려면 타입이 있어야 하고 View는 Plugin 타입을
    /// 참조할 수 없다(성공 기준 5). Plugin 인스턴스를 받아 한 번 적재해 이름→타입을 얻는다.
    /// </param>
    public JsonSnapshotCodec(params IWorldPlugin[] plugins)
    {
        if (plugins == null || plugins.Length == 0)
            return;
        var scratch = KernelBootstrap.Create(new WorldMeta { WorldId = "codec_scratch" });
        scratch.LoadPlugins(plugins);
        foreach (var store in scratch.World.Components.Ordered())
            _pluginComponents[store.SchemaName] = store.ComponentType;
    }

    public byte[] Encode(WorldState world)
    {
        var root = new JsonObject
        {
            ["meta"] = new JsonObject
            {
                ["worldId"] = world.Meta.WorldId,
                // 계보. 없으면 넣지 않는다 — 최초 세계와 "부모가 null이라고 적힌 세계"를
                // 구별할 이유가 없고, 기존 스냅샷도 이 키 없이 그대로 읽힌다.
                ["parentWorldId"] = world.Meta.ParentWorldId,
                ["mode"] = (int)world.Meta.Mode,
                ["seed"] = world.Meta.Seed.ToString(),
                ["schemaVersion"] = world.Meta.SchemaVersion,
                ["runtimeVersion"] = world.Meta.RuntimeVersion,
            },
            ["tick"] = world.Tick,
            ["eventSeq"] = world.EventSeq,
        };

        var rng = new JsonArray();
        foreach (var (id, state, inc) in world.Rng.Export())
            rng.Add(new JsonObject { ["id"] = id, ["state"] = state.ToString(), ["inc"] = inc.ToString() });
        root["rng"] = rng;

        var (generations, alive, free) = world.Entities.Export();
        root["allocator"] = new JsonObject
        {
            ["generations"] = ToArray(generations),
            ["alive"] = ToArray(alive),
            ["free"] = ToArray(free),
        };

        var components = new JsonObject();
        foreach (var store in world.Components.Ordered())
        {
            var entries = new JsonArray();
            foreach (var kv in store.OrderedBoxed())
            {
                entries.Add(new JsonObject
                {
                    ["e"] = new JsonArray { kv.Key.Index, kv.Key.Generation },
                    ["d"] = ComponentJsonCodecs.Write(store.SchemaName, kv.Value),
                });
            }
            components[store.SchemaName] = entries;
        }
        root["components"] = components;

        var regions = new JsonArray();
        foreach (var kv in world.Regions)
        {
            regions.Add(new JsonObject
            {
                ["id"] = kv.Value.RegionId,
                ["description"] = kv.Value.Description,
                ["spawnPoints"] = SpawnArray(kv.Value.SpawnPoints),
                ["width"] = kv.Value.Width,
                ["height"] = kv.Value.Height,
                ["collision"] = Convert.ToBase64String(kv.Value.ExportCollision()),
            });
        }
        root["regions"] = regions;

        var globals = new JsonObject();
        foreach (var kv in world.Globals)
            globals[kv.Key] = kv.Value;
        root["globals"] = globals;

        return System.Text.Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    private static JsonArray SpawnArray(System.Collections.Generic.List<GridPos> points)
    {
        var arr = new JsonArray();
        foreach (var p in points)
            arr.Add(new JsonObject { ["x"] = p.X, ["y"] = p.Y });
        return arr;
    }

    public WorldState Decode(byte[] data)
    {
        var root = (JsonObject)JsonNode.Parse(data)!;

        var metaJson = (JsonObject)root["meta"]!;
        var meta = new WorldMeta
        {
            WorldId = (string)metaJson["worldId"]!,
            ParentWorldId = (string?)metaJson["parentWorldId"],
            Mode = (SpatialMode)(int)metaJson["mode"]!,
            Seed = ulong.Parse((string)metaJson["seed"]!),
            SchemaVersion = (string)metaJson["schemaVersion"]!,
            RuntimeVersion = (string)metaJson["runtimeVersion"]!,
        };

        var world = KernelBootstrap.CreateCoreWorld(meta);
        world.RestoreCounters((long)root["tick"]!, (long)root["eventSeq"]!);

        foreach (var n in (JsonArray)root["rng"]!)
        {
            var s = (JsonObject)n!;
            world.Rng.Import((string)s["id"]!,
                ulong.Parse((string)s["state"]!), ulong.Parse((string)s["inc"]!));
        }

        var alloc = (JsonObject)root["allocator"]!;
        world.Entities.Import(
            ((JsonArray)alloc["generations"]!).Select(n => (int)n!).ToArray(),
            ((JsonArray)alloc["alive"]!).Select(n => (bool)n!).ToArray(),
            ((JsonArray)alloc["free"]!).Select(n => (int)n!).ToArray());

        foreach (var n in (JsonArray)root["regions"]!)
        {
            var r = (JsonObject)n!;
            var region = new Region((string)r["id"]!, (int)r["width"]!, (int)r["height"]!)
            {
                // 이 필드가 생기기 전의 저장본에는 없다 — 없으면 빈 문자열이다.
                Description = (string?)r["description"] ?? "",
            };
            foreach (var sp in (JsonArray?)r["spawnPoints"] ?? new JsonArray())
            {
                var o = (JsonObject)sp!;
                region.SpawnPoints.Add(new GridPos((int)o["x"]!, (int)o["y"]!));
            }
            region.ImportCollision(Convert.FromBase64String((string)r["collision"]!));
            world.Regions.Add(region.RegionId, region);
        }

        foreach (var kv in (JsonObject)root["components"]!)
        {
            // Core가 아닌 스키마는 아직 스토어가 없다 — Plugin이 알려 준 타입으로 만든다.
            if (!world.Components.HasSchema(kv.Key) && _pluginComponents.TryGetValue(kv.Key, out var t))
                world.Components.RegisterIfAbsent(t);
            var store = world.Components.StoreByName(kv.Key);
            foreach (var n in (JsonArray)kv.Value!)
            {
                var entry = (JsonObject)n!;
                var e = (JsonArray)entry["e"]!;
                var id = new EntityId((int)e[0]!, (int)e[1]!);
                store.SetBoxed(id, ComponentJsonCodecs.Read(
                    kv.Key, store.ComponentType, (JsonObject)entry["d"]!));
            }
        }

        foreach (var kv in (JsonObject)root["globals"]!)
            world.Globals[kv.Key] = (string)kv.Value!;

        return world;
    }

    private static JsonArray ToArray(int[] values)
    {
        var arr = new JsonArray();
        foreach (var v in values) arr.Add(v);
        return arr;
    }

    private static JsonArray ToArray(bool[] values)
    {
        var arr = new JsonArray();
        foreach (var v in values) arr.Add(v);
        return arr;
    }
}

/// <summary>Command Log 직렬화 — Replay의 원천 (기획서 §6.7).</summary>
public static class CommandLogCodec
{
    public static byte[] Encode(IReadOnlyList<CommandEnvelope> log)
    {
        var arr = new JsonArray();
        foreach (var cmd in log)
        {
            arr.Add(new JsonObject
            {
                ["id"] = cmd.CommandId,
                ["type"] = cmd.Type,
                ["actorKind"] = (int)cmd.Source.Kind,
                ["actorId"] = cmd.Source.Id,
                ["tick"] = cmd.Tick,
                ["logVersion"] = 2,
                ["phase"] = (int)cmd.Phase,
                ["ordinal"] = cmd.Ordinal,
                ["payload"] = WritePayload(cmd.Type, cmd.Payload),
            });
        }
        return System.Text.Encoding.UTF8.GetBytes(arr.ToJsonString());
    }

    public static List<CommandEnvelope> Decode(byte[] data, CommandRegistry? registry = null)
    {
        var result = new List<CommandEnvelope>();
        foreach (var n in (JsonArray)JsonNode.Parse(data)!)
        {
            var c = (JsonObject)n!;
            int version = (int?)c["logVersion"] ?? 1;
            if (version != 1 && version != 2)
                throw new FormatException($"Unsupported command log version: {version}");
            if (version == 2 && (c["phase"] == null || c["ordinal"] == null))
                throw new FormatException("v2 command requires phase and ordinal");
            int phase = (int?)c["phase"] ?? 0;
            if (phase < 0 || phase > 1) throw new FormatException("Unknown command phase");
            string type = (string)c["type"]!;
            result.Add(new CommandEnvelope
            {
                CommandId = (string)c["id"]!,
                Type = type,
                Source = new ActorRef((ActorKind)(int)c["actorKind"]!, (string)c["actorId"]!),
                Tick = (long)c["tick"]!,
                Phase = (CommandPhase)phase,
                Ordinal = (long?)c["ordinal"] ?? result.Count,
                Payload = ReadPayload(type, (JsonObject)c["payload"]!, registry),
            });
        }
        return result;
    }

    private static JsonObject WritePayload(string type, object payload) => type switch
    {
        CoreCommands.SpawnEntity => WriteSpawn((SpawnEntityPayload)payload),
        CoreCommands.MoveEntity => new JsonObject
        {
            ["entity"] = ((MoveEntityPayload)payload).Entity.ToString(),
            ["tx"] = ((MoveEntityPayload)payload).Target.X,
            ["ty"] = ((MoveEntityPayload)payload).Target.Y,
        },
        CoreCommands.DestroyEntity => new JsonObject
        {
            ["entity"] = ((DestroyEntityPayload)payload).Entity.ToString(),
        },
        CoreCommands.SetGlobal => new JsonObject
        {
            ["key"] = ((SetGlobalPayload)payload).Key,
            ["value"] = ((SetGlobalPayload)payload).Value,
        },
        CoreCommands.SetComponent => WriteSetComponent((SetComponentPayload)payload),
        _ => WritePortablePayload(type, payload),
    };

    /// <summary>
    /// Core가 아닌 Command — Plugin이 등록한 것이다. payload가 스스로 적을 수 있으면
    /// 그렇게 한다 (<see cref="IPortable"/>). Component 쪽과 같은 규칙이다.
    /// </summary>
    private static JsonObject WritePortablePayload(string type, object payload)
    {
        if (payload is not IPortable portable)
            throw new NotSupportedException(
                $"no payload codec for command: {type} — Core도 아니고 " +
                $"payload가 {nameof(IPortable)}도 구현하지 않았다");
        var fields = new SortedDictionary<string, string>(StringComparer.Ordinal);
        portable.WriteFields(fields);
        var json = new JsonObject();
        foreach (var kv in fields)
            json[kv.Key] = kv.Value;
        return json;
    }

    private static object ReadPayload(string type, JsonObject json,
        CommandRegistry? registry) => type switch
    {
        CoreCommands.SpawnEntity => ReadSpawn(json),
        CoreCommands.MoveEntity => new MoveEntityPayload
        {
            Entity = ParseEntity((string)json["entity"]!),
            Target = new GridPos((int)json["tx"]!, (int)json["ty"]!),
        },
        CoreCommands.DestroyEntity => new DestroyEntityPayload
        {
            Entity = ParseEntity((string)json["entity"]!),
        },
        CoreCommands.SetGlobal => new SetGlobalPayload
        {
            Key = (string)json["key"]!,
            Value = (string)json["value"]!,
        },
        CoreCommands.SetComponent => new SetComponentPayload
        {
            Entity = ParseEntity((string)json["entity"]!),
            // Core Component만 온다 — Plugin Command의 payload 코덱은 아직 없다.
            Component = ComponentJsonCodecs.Read(
                (string)json["schema"]!, (JsonObject)json["d"]!),
        },
        _ => ReadPortablePayload(type, json, registry),
    };

    /// <summary>
    /// 로그는 Command 타입 <b>이름</b>만 담으므로 payload를 만들려면 타입이 있어야 하고,
    /// View는 Plugin 타입을 참조할 수 없다(성공 기준 5). Plugin이 등록 시 선언한
    /// <see cref="CommandDescriptor.PayloadType"/>에서 가져온다.
    /// </summary>
    private static object ReadPortablePayload(string type, JsonObject json,
        CommandRegistry? registry)
    {
        var payloadType = registry?.Resolve(type)?.PayloadType;
        if (payloadType == null)
            throw new NotSupportedException(
                $"no payload codec for command: {type} — Core도 아니고 " +
                "Plugin이 payloadType을 선언하지 않았거나 그 Plugin이 적재되지 않았다");
        var instance = Activator.CreateInstance(payloadType);
        if (instance is not IPortable portable)
            throw new NotSupportedException(
                $"no payload codec for command: {type} — payload가 " +
                $"{nameof(IPortable)}을 구현하지 않았다");
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kv in json)
            fields[kv.Key] = (string)kv.Value!;
        portable.ReadFields(fields);
        return portable;
    }

    private static JsonObject WriteSpawn(SpawnEntityPayload p)
    {
        var components = new JsonArray();
        foreach (var c in p.Components)
        {
            var attr = (ComponentSchemaAttribute)Attribute.GetCustomAttribute(
                c.GetType(), typeof(ComponentSchemaAttribute))!;
            components.Add(new JsonObject
            {
                ["schema"] = attr.Name,
                ["d"] = ComponentJsonCodecs.Write(attr.Name, c),
            });
        }
        return new JsonObject
        {
            ["region"] = p.RegionId,
            ["x"] = p.Pos.X,
            ["y"] = p.Pos.Y,
            ["components"] = components,
        };
    }

    private static JsonObject WriteSetComponent(SetComponentPayload p)
    {
        var attr = (ComponentSchemaAttribute)Attribute.GetCustomAttribute(
            p.Component.GetType(), typeof(ComponentSchemaAttribute))!;
        return new JsonObject
        {
            ["entity"] = p.Entity.ToString(),
            ["schema"] = attr.Name,
            ["d"] = ComponentJsonCodecs.Write(attr.Name, p.Component),
        };
    }

    private static SpawnEntityPayload ReadSpawn(JsonObject json)
    {
        var p = new SpawnEntityPayload
        {
            RegionId = (string)json["region"]!,
            Pos = new GridPos((int)json["x"]!, (int)json["y"]!),
        };
        foreach (var n in (JsonArray)json["components"]!)
        {
            var entry = (JsonObject)n!;
            p.Components.Add(ComponentJsonCodecs.Read(
                (string)entry["schema"]!, (JsonObject)entry["d"]!));
        }
        return p;
    }

    private static EntityId ParseEntity(string text)
    {
        if (!EntityId.TryParse(text, out var id))
            throw new FormatException($"invalid entity id: {text}");
        return id;
    }
}
