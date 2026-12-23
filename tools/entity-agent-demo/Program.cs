using LivAy.World.AgentRuntime;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Math;
using LivAy.World.Plugin.EntityAgent;
using LivAy.World.View.Headless.Persistence;

int ticks = 60;
string output = Path.GetFullPath("artifacts/entity-agent-demo");
bool allowPassage = true;
int agents = 3;
var interactionCounts=new SortedDictionary<string,int>(StringComparer.Ordinal);
bool town = false;
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--ticks" && i + 1 < args.Length) ticks = int.Parse(args[++i]);
    else if (args[i] == "--out" && i + 1 < args.Length) output = Path.GetFullPath(args[++i]);
    else if (args[i] == "--town") town = true;
    else if (args[i] == "--deny-passage") allowPassage = false;
    else if (args[i] == "--agents" && i + 1 < args.Length) agents = int.Parse(args[++i]);
    else throw new ArgumentException("Unknown/incomplete option: " + args[i]);
}
if (ticks < 1 || ticks > 10000) throw new ArgumentOutOfRangeException(nameof(ticks));
if (agents < 3 || agents > 10000) throw new ArgumentOutOfRangeException(nameof(agents));
var host = AgentVillageScenario.CreateHost(allowPassage, town);
for (int i = 3; i < agents; i++)
    AgentVillageScenario.AddAgent(host, "guard_" + i, "guard", new GridPos(1, 1), new GridPos(8, 1));
var initial = host.Live.World.Clone();
using var runtime = new EntityAgentRuntime(host);
var hashes = new List<(long, ulong)>();
var samples = new List<double>();
long allocated = 0;
host.Live.Events.Published += e =>
{
    if(e.Type=="village.INTERACTION_COMPLETED")
    { string action=e.GetData("action") ?? "";interactionCounts.TryGetValue(action,out var count);interactionCounts[action]=count+1; }
    if (e.Type == "agent.PASSAGE_DECIDED")
        Console.WriteLine($"tick={e.Tick} {e.Type} {e.GetData("outcome")} target={e.GetData("target")}");
};
for (int i = 0; i < ticks; i++)
{
    long before = GC.GetAllocatedBytesForCurrentThread();
    long start = System.Diagnostics.Stopwatch.GetTimestamp();
    host.RunTick();
    samples.Add(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    allocated += GC.GetAllocatedBytesForCurrentThread() - before;
    hashes.Add((host.Live.World.Tick, host.Live.World.ComputeStateHash()));
}
foreach (var kv in host.Live.World.Components.Store<AgentState>().Ordered().Take(3))
{
    var pos = host.Live.World.Components.Store<GridPosition>().Get(kv.Key).Value;
    Console.WriteLine($"{kv.Value.LogicalId}: position={pos} goal={kv.Value.Goal} decisions={kv.Value.DecisionRevision} reason={kv.Value.Reason}");
}
SaveStore.Write(output, initial, host.Live.Bus.ExecutedLog, hashes, town ? new[] { "agent", "story", "town", "village" } : new[] { "agent" });
if(town)
{
    TownProfileExport.Write(output,host.Live.World);
    var physical=host.Live.World.Components.Store<LivAy.World.Plugin.Village.PhysicalMotion>().Ordered().Select(x=>new {
        entity=x.Key.ToString(),speed_mps=x.Value.SpeedMillimetresPerSecond/1000m,
        x_m=x.Value.PositionMillimetresX/1000m,y_m=x.Value.PositionMillimetresY/1000m,travelled_m=x.Value.TravelledMillimetres/1000m });
    File.WriteAllText(Path.Combine(output,"simulation.json"),System.Text.Json.JsonSerializer.Serialize(new {
        seconds=host.Live.World.Tick/(decimal)LivAy.World.Plugin.Village.VillagePlugin.TickRate,
        cell_m=2,width_m=96,height_m=72,interactions=interactionCounts,actors=physical
    },new System.Text.Json.JsonSerializerOptions { WriteIndented=true }));
    Console.WriteLine("interactions: "+string.Join(", ",interactionCounts.Select(x=>x.Key+"="+x.Value)));
}
var replay = SaveStore.Replay(output, town ? new LivAy.World.Kernel.Plugins.IWorldPlugin[] { new EntityAgentPlugin(), new LivAy.World.Plugin.StoryAdapter.StoryAdapterPlugin(),new LivAy.World.Plugin.Town.TownPlugin(),new LivAy.World.Plugin.Village.VillagePlugin() } : new LivAy.World.Kernel.Plugins.IWorldPlugin[] { new EntityAgentPlugin() });
Console.WriteLine($"tick={host.Live.World.Tick} hash={host.Live.World.ComputeStateHash():x16} commands={host.Live.Bus.ExecutedLog.Count}");
Console.WriteLine($"replay: {(replay.Match ? "MATCH" : "MISMATCH")} checkpoints={replay.CheckpointsCompared} policyFailures={runtime.PolicyFailures}");
samples.Sort();
Console.WriteLine($"host+runtime: agents={host.Live.World.Components.Store<AgentState>().Ordered().Count(x=>x.Value.Role!="dormant")} p50={samples[samples.Count / 2]:F3}ms p95={samples[(int)((samples.Count - 1) * 0.95)]:F3}ms allocatedMean={allocated / ticks}B/tick (includes cold start; hash/save excluded)");
return replay.Match ? 0 : 1;
