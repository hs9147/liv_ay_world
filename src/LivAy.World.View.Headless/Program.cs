namespace LivAy.World.View.Headless;

/// <summary>livay-world-cli — Headless View (설계서 §9.3).</summary>
public static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            return args.Length == 0 ? Usage() : args[0] switch
            {
                "verify-slice" => VerifySlice.Run(),
                "bench" => Bench.Run(),
                "run" => RunWorld(args),
                _ => Usage(),
            };
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"error: {e.Message}");
            return 2;
        }
    }

    private static int RunWorld(string[] args)
    {
        string? worldPath = null;
        int ticks = 100;
        for (int i = 1; i < args.Length - 1; i++)
        {
            if (args[i] == "--world") worldPath = args[i + 1];
            if (args[i] == "--ticks") ticks = int.Parse(args[i + 1]);
        }
        if (worldPath == null)
        {
            Console.Error.WriteLine("run: --world <spec.json> 필요");
            return 2;
        }

        var rt = WorldSpecLoader.Load(worldPath);
        rt.Simulator.RunTicks(ticks);
        Console.WriteLine($"world {rt.World.Meta.WorldId}: tick {rt.World.Tick}, " +
            $"entities {rt.World.Entities.AliveCount}, hash {rt.World.ComputeStateHash():x16}");
        return 0;
    }

    private static int Usage()
    {
        Console.WriteLine("livay-world-cli <command>");
        Console.WriteLine("  verify-slice                       수직 슬라이스 검증 (설계서 §14)");
        Console.WriteLine("  bench                              성능 게이트 K-1/K-2/K-8 (성능가이드라인 §2)");
        Console.WriteLine("  run --world <spec.json> [--ticks N]  WorldSpec 실행");
        return 2;
    }
}
