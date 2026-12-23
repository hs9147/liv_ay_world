using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Plugins;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.View.Headless.Persistence;

/// <summary>
/// 저장 레이아웃 (설계서 §6.2):
///   {dir}/snapshots/{snapshotId}.snap.gz   헤더 + 본문 (gzip JSON)
///   {dir}/cmdlog/{segment:D4}.json         CommandEnvelope append-only, 세그먼트 롤링
///   {dir}/hashes.jsonl                     {tick, stateHash} — 주기 기록
///
/// Snapshot + Command Log 혼합 방식 (ADR-003). 순수 Event Sourcing은 채택하지 않는다.
/// </summary>
public static class SaveStore
{
    /// <summary>세그먼트당 Command 수. 롤링 동작을 실제로 타도록 작게 잡는다.</summary>
    public const int SegmentSize = 64;

    public sealed class SaveHeader
    {
        public string WorldId = "";
        /// <summary>분기 부모. 본문을 풀지 않고도 계보를 읽을 수 있게 헤더에 둔다.</summary>
        public string? ParentWorldId;
        public long Tick;
        public string SchemaVersion = "";
        public string RuntimeVersion = "";
        public string StateHash = "";
        /// <summary>
        /// 이 세계를 돌리던 Plugin id 목록 (사전순). <b>재생에 필요한 정보다</b> —
        /// Plugin이 등록한 Command는 그 Plugin 없이는 UNKNOWN_COMMAND이고,
        /// System이 돌지 않으면 상태가 갈린다. 적어 두지 않으면 잘못된 조합으로
        /// 재생해도 "재생이 실패했다"로만 보인다.
        /// </summary>
        public List<string> PluginIds = new List<string>();
    }

    // ── 쓰기 ──

    public static void Write(string dir, WorldState initial,
        IReadOnlyList<CommandEnvelope> log, IReadOnlyList<(long Tick, ulong Hash)> hashes,
        IReadOnlyList<string>? pluginIds = null)
    {
        Directory.CreateDirectory(Path.Combine(dir, "snapshots"));
        Directory.CreateDirectory(Path.Combine(dir, "cmdlog"));

        WriteSnapshot(dir, "initial", initial, pluginIds);

        // 세그먼트 롤링 — 하나의 거대 파일을 만들지 않는다
        int segment = 0;
        for (int i = 0; i < log.Count; i += SegmentSize, segment++)
        {
            var slice = new List<CommandEnvelope>();
            for (int j = i; j < System.Math.Min(i + SegmentSize, log.Count); j++)
                slice.Add(log[j]);
            File.WriteAllBytes(SegmentPath(dir, segment), CommandLogCodec.Encode(slice));
        }
        // 같은 저장 위치에 더 짧은 실행을 덮어쓸 때 이전의 뒷 세그먼트를 재생하지 않는다.
        foreach (var file in Directory.GetFiles(Path.Combine(dir, "cmdlog"), "*.json"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (name.Length == 4 && int.TryParse(name, out int index) && index >= segment) File.Delete(file);
        }

        var lines = new StringBuilder();
        foreach (var (tick, hash) in hashes)
            lines.Append('{').Append("\"tick\":").Append(tick)
                 .Append(",\"stateHash\":\"").Append(hash.ToString("x16")).Append("\"}\n");
        File.WriteAllText(Path.Combine(dir, "hashes.jsonl"), lines.ToString());
    }

    public static void WriteSnapshot(string dir, string snapshotId, WorldState world,
        IReadOnlyList<string>? pluginIds = null)
    {
        var ids = new JsonArray();
        foreach (var id in SortedIds(pluginIds))
            ids.Add(id);
        var header = new JsonObject
        {
            ["worldId"] = world.Meta.WorldId,
            ["parentWorldId"] = world.Meta.ParentWorldId,
            ["tick"] = world.Tick,
            ["schemaVersion"] = world.Meta.SchemaVersion,
            ["runtimeVersion"] = world.Meta.RuntimeVersion,
            ["stateHash"] = world.ComputeStateHash().ToString("x16"),
            ["plugins"] = ids,
        };
        byte[] body = new JsonSnapshotCodec().Encode(world);

        // 헤더는 압축 없이 앞에 두어 본문을 풀지 않고도 읽을 수 있게 한다
        string path = Path.Combine(dir, "snapshots", $"{snapshotId}.snap.gz");
        using var file = File.Create(path);
        byte[] headerBytes = Encoding.UTF8.GetBytes(header.ToJsonString());
        file.Write(BitConverter.GetBytes(headerBytes.Length));
        file.Write(headerBytes);
        using var gzip = new GZipStream(file, CompressionLevel.Optimal);
        gzip.Write(body);
    }

    // ── 읽기 ──

    public static (SaveHeader Header, WorldState World) ReadSnapshot(string dir, string snapshotId,
        params IWorldPlugin[] plugins)
    {
        string path = Path.Combine(dir, "snapshots", $"{snapshotId}.snap.gz");
        using var file = File.OpenRead(path);

        var lengthBytes = new byte[4];
        file.ReadExactly(lengthBytes);
        var headerBytes = new byte[BitConverter.ToInt32(lengthBytes)];
        file.ReadExactly(headerBytes);
        var json = (JsonObject)JsonNode.Parse(headerBytes)!;

        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var buffer = new MemoryStream();
        gzip.CopyTo(buffer);

        var header = new SaveHeader
        {
            WorldId = (string)json["worldId"]!,
            ParentWorldId = (string?)json["parentWorldId"],
            Tick = (long)json["tick"]!,
            SchemaVersion = (string)json["schemaVersion"]!,
            RuntimeVersion = (string)json["runtimeVersion"]!,
            StateHash = (string)json["stateHash"]!,
        };
        // 이 필드가 생기기 전의 저장본은 목록이 없다 — 빈 목록으로 읽고, 아래 대조는
        // "Plugin 없이 저장된 세계"로 판정한다.
        foreach (var id in (JsonArray?)json["plugins"] ?? new JsonArray())
            header.PluginIds.Add((string)id!);
        return (header, new JsonSnapshotCodec(plugins).Decode(buffer.ToArray()));
    }

    /// <param name="registry">
    /// Plugin Command의 payload 타입을 알려면 필요하다 — 로그는 이름만 담는다.
    /// Core만 있는 저장본은 없어도 읽힌다.
    /// </param>
    public static List<CommandEnvelope> ReadCommandLog(string dir, CommandRegistry? registry = null)
    {
        var log = new List<CommandEnvelope>();
        string cmdDir = Path.Combine(dir, "cmdlog");
        if (!Directory.Exists(cmdDir))
            return log;

        var files = Directory.GetFiles(cmdDir, "*.json");
        Array.Sort(files, StringComparer.Ordinal);   // 0000, 0001, ... 순서 보장
        foreach (var file in files)
            log.AddRange(CommandLogCodec.Decode(File.ReadAllBytes(file), registry));
        return log;
    }

    public static List<(long Tick, ulong Hash)> ReadHashes(string dir)
    {
        var result = new List<(long, ulong)>();
        string path = Path.Combine(dir, "hashes.jsonl");
        if (!File.Exists(path))
            return result;

        foreach (var line in File.ReadAllLines(path))
        {
            if (line.Length == 0) continue;
            var json = (JsonObject)JsonNode.Parse(line)!;
            result.Add(((long)json["tick"]!,
                Convert.ToUInt64((string)json["stateHash"]!, 16)));
        }
        return result;
    }

    /// <summary>Plugin id는 사전순으로 적는다 — 로드 순서가 결정론에 들어가므로(KR-4)
    /// 목록의 순서도 발견 순서에 흔들리면 안 된다.</summary>
    private static List<string> SortedIds(IReadOnlyList<string>? ids)
    {
        var sorted = new List<string>(ids ?? Array.Empty<string>());
        sorted.Sort(StringComparer.Ordinal);
        return sorted;
    }

    private static string SegmentPath(string dir, int segment) =>
        Path.Combine(dir, "cmdlog", $"{segment:D4}.json");

    // ── Replay ──

    public sealed class ReplayReport
    {
        public bool Match;
        public long TicksReplayed;
        public int CommandsReplayed;
        public int CheckpointsCompared;
        /// <summary>첫 발산 지점. Match=false일 때만 유효하다.</summary>
        public long? DivergedAtTick;
        public ulong ExpectedHash;
        public ulong ActualHash;
        /// <summary>복원된 시작 스냅샷의 해시 — 발산이 저장 단계인지 재생 단계인지 가른다.</summary>
        public ulong InitialHash;
        /// <summary>발산 구간에서 실행된 Command — 버그 재현의 출발점 (성공 기준 6).</summary>
        public List<string> SuspectCommands = new();
        /// <summary>
        /// 재생을 시작하지도 못한 이유. Plugin 조합이 저장 시점과 다르면 채워진다 —
        /// 이걸 두지 않으면 같은 상황이 UNKNOWN_COMMAND 더미와 해시 불일치로만 보이고,
        /// 원인이 "재생 로직 버그"로 오인된다.
        /// </summary>
        public string? SetupError;
    }

    /// <summary>
    /// initial snapshot을 복원해 Command Log를 tick 순서대로 재생하고, 기록된 해시와
    /// 대조한다. 불일치하면 첫 발산 Tick과 그 구간의 Command를 보고한다.
    /// </summary>
    public static ReplayReport Replay(string dir, params IWorldPlugin[] plugins)
    {
        var (header, world) = ReadSnapshot(dir, "initial", plugins ?? Array.Empty<IWorldPlugin>());
        var hashes = ReadHashes(dir);

        // 저장 시점의 Plugin 조합과 같은가. 다르면 재생을 **시작하지 않는다** —
        // 없는 Plugin의 Command는 UNKNOWN_COMMAND로 조용히 흘러가고, System이 안 돌아
        // 상태가 갈린 채 "해시 불일치"로만 나타난다. 원인을 이름으로 말해야 한다.
        var given = SortedIds(Array.ConvertAll(plugins ?? Array.Empty<IWorldPlugin>(),
            p => p.Manifest.Id));
        var saved = SortedIds(header.PluginIds);
        if (!given.SequenceEqual(saved))
            return new ReplayReport
            {
                Match = false,
                SetupError = $"Plugin 조합이 다르다 — 저장[{string.Join(",", saved)}] " +
                             $"재생[{string.Join(",", given)}]",
            };

        var rt = KernelBootstrap.CreateAround(world);
        if (plugins != null && plugins.Length > 0)
            rt.LoadPlugins(plugins);

        // 로그는 런타임을 세운 뒤에 읽는다 — Plugin Command의 payload 타입이
        // 그 Registry에만 있다.
        var log = ReadCommandLog(dir, rt.Registry);
        var scope = ExecScope.ForReplay();

        var byTick = new Dictionary<long, List<CommandEnvelope>>();
        long maxTick = world.Tick;
        foreach (var cmd in log)
        {
            if (!byTick.TryGetValue(cmd.Tick, out var list))
                byTick[cmd.Tick] = list = new List<CommandEnvelope>();
            list.Add(cmd);
            if (cmd.Tick > maxTick) maxTick = cmd.Tick;
        }
        foreach (var (tick, _) in hashes)
            if (tick > maxTick) maxTick = tick;

        var expected = new Dictionary<long, ulong>();
        foreach (var (tick, hash) in hashes)
            expected[tick] = hash;

        var report = new ReplayReport { Match = true };
        long startTick = world.Tick;
        report.InitialHash = world.ComputeStateHash();

        void Apply(long tick, CommandPhase phase)
        {
            if (!byTick.TryGetValue(tick, out var commands))
                return;
            foreach (var cmd in commands.OrderBy(c => c.Ordinal))
            {
                if (cmd.Phase != phase) continue;
                if (phase == CommandPhase.PreSystems) rt.Simulator.Submit(cmd, scope);
                else
                {
                    var applied = rt.Bus.Execute(cmd, scope, phase);
                    if (applied.Status != CommandStatus.Success)
                    { report.Match = false; report.SetupError = $"Recorded command rejected: {cmd.CommandId} ({applied.ErrorCode})"; }
                }
                report.CommandsReplayed++;
            }
        }

        // 기록 시점의 실행 순서를 그대로 따른다: 해당 Tick의 시스템이 돈 뒤에
        // 그 Tick에서 발행된 Command가 적용된다. 시작 Tick의 Command가 먼저다.
        Apply(startTick, CommandPhase.PostSystems);

        for (long tick = startTick + 1; tick <= maxTick; tick++)
        {
            Apply(tick, CommandPhase.PreSystems);
            rt.Simulator.RunTick();
            if (rt.Simulator.LastTickResults.Any(r => r.Status != CommandStatus.Success))
            { report.Match = false; report.SetupError = $"Recorded PreSystems input rejected at tick {tick}"; break; }
            Apply(tick, CommandPhase.PostSystems);
            if (!report.Match) break;

            if (!expected.TryGetValue(tick, out var want))
                continue;

            report.CheckpointsCompared++;
            ulong got = rt.World.ComputeStateHash();
            if (got == want)
                continue;

            report.Match = false;
            report.DivergedAtTick = tick;
            report.ExpectedHash = want;
            report.ActualHash = got;
            foreach (var cmd in log)
                if (cmd.Tick <= tick && cmd.Tick > PreviousCheckpoint(hashes, tick))
                    report.SuspectCommands.Add($"tick {cmd.Tick} {cmd.Type} ({cmd.CommandId})");
            break;
        }

        report.TicksReplayed = rt.World.Tick - startTick;
        return report;
    }

    /// <summary>
    /// 발산 구간 (previous, diverged]의 하한 — 직전 성공 체크포인트.
    /// 직전 체크포인트가 없으면 -1을 돌려 로그 처음부터를 구간으로 삼는다
    /// (시작 Tick에 발행된 Command도 용의선상에 있다).
    /// </summary>
    private static long PreviousCheckpoint(List<(long Tick, ulong Hash)> hashes, long divergedTick)
    {
        long previous = -1;
        foreach (var (tick, _) in hashes)
            if (tick < divergedTick && tick > previous)
                previous = tick;
        return previous;
    }
}
