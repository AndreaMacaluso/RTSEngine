using RTSEngine.Core.Simulation;
using RTSEngine.Core.State;
using RTSEngine.DebugClient.Renders;
using RTSEngine.Core.Commands;
using RTSEngine.Core.Diagnostics;
using RTSEngine.Core.Helpers;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Settings;
using RTSEngine.Core.Entities.Runtime;
using System.Diagnostics;

namespace RTSEngine.DebugClient.Runtime;

public static class SimulationHost
{
    // The debug keys M/S/G issue orders for this player (the map
    // generator always emits spawns 1 and 2; see the PlayerDescriptor
    // pair in Program.Main).
    private const int DebugPlayerId = 1;

    public static void Run(
        SimulationRunner simulation,
        RuntimeContext context)
    {
        // Fixed-timestep pacing at GameSettings.TickRate
        // (Settings.Speed is the delta multiplier - Fast (2)
        // = 2x ticks/s). Render decoupled: only when a tick ran.
        var step = new FixedTimestep(context.Settings.TickRate);
        var lastTimestamp = Stopwatch.GetTimestamp();

        while (true)
        {
            if (!HandleInput(simulation, context))
            {
                return;
            }

            var now = Stopwatch.GetTimestamp();
            var elapsed =
                (now - lastTimestamp) / (double)Stopwatch.Frequency;
            lastTimestamp = now;

            int ticks = step.Advance(
                elapsed * (double)context.Settings.Speed);

            for (int i = 0; i < ticks; i++)
            {
                simulation.Tick();
            }

            if (ticks > 0)
            {
                RenderFrame(context);
            }

            Thread.Sleep(1);
        }
    }

    private static bool HandleInput(
        SimulationRunner simulation,
        RuntimeContext context)
    {
        if (!Console.KeyAvailable)
        {
            return true;
        }

        var key = Console.ReadKey(true);

        // Match over: only Escape quits - orders and pause keys are dead
        // (a finished world must not accept new input).
        if (context.World.State == WorldState.Finished
            && key.Key != ConsoleKey.Escape)
        {
            return true;
        }

        switch (key.Key)
        {
            case ConsoleKey.Spacebar:
                DebugSession.Log.Info("input.Spacebar.Pause");
                TogglePause(context);
                return true;

            case ConsoleKey.N:
                DebugSession.Log.Info("input.N.Advance");
                if (context.World.State == WorldState.Paused)
                {
                    simulation.Step();
                }
                return true;

            case ConsoleKey.Escape:
                DebugSession.Log.Info("input.Escape.Stop");
                return false;

            // M/S/G exercise the consumer command path end-to-end with
            // the same CommandIssuer a real client would use. There is
            // no selection UI here, so player 1's live units stand in
            // as the selection.
            case ConsoleKey.M:
                IssueMove(context);
                return true;

            case ConsoleKey.S:
                IssueStop(context);
                return true;

            case ConsoleKey.G:
                IssueGather(context);
                return true;

            default:
                return true;
        }
    }

    private static void IssueMove(RuntimeContext context)
    {
        var world = context.World;
        var issuer = new CommandIssuer(context, DebugPlayerId);
        var center = new GridPosition(
            world.Map.Width / 2,
            world.Map.Height / 2);

        var result = issuer.Move(PlayerUnitIds(context), center);
        DebugSession.Log.Info($"input.M.Issue {Describe(result)}");
    }

    private static void IssueStop(RuntimeContext context)
    {
        var issuer = new CommandIssuer(context, DebugPlayerId);

        var result = issuer.Stop(PlayerUnitIds(context));
        DebugSession.Log.Info($"input.S.Issue {Describe(result)}");
    }

    private static void IssueGather(RuntimeContext context)
    {
        var world = context.World;
        var unitIds = PlayerUnitIds(context);
        var origin = unitIds.Count > 0
            ? world.Entities.GetUnitById(unitIds[0])?.Position
                ?? CenterOf(context)
            : CenterOf(context);

        var resource = world.Entities.Resources
            .OrderBy(r => WorldQueries.DistanceSquared(origin, r.Position))
            .FirstOrDefault();

        if (resource is null)
        {
            DebugSession.Log.Info("input.G.Issue skipped: no resources");
            return;
        }

        var issuer = new CommandIssuer(context, DebugPlayerId);
        var result = issuer.Gather(unitIds, resource.Id);
        DebugSession.Log.Info($"input.G.Issue {Describe(result)}");
    }

    private static List<int> PlayerUnitIds(RuntimeContext context)
    {
        var world = context.World;
        var player = world.GetPlayerById(DebugPlayerId);

        return player is null
            ? []
            : world.Entities.GetUnits(player).Select(u => u.Id).ToList();
    }

    private static GridPosition CenterOf(RuntimeContext context)
        => new(context.World.Map.Width / 2, context.World.Map.Height / 2);

    private static string Describe(CommandIssueResult result)
        => result.Accepted ? "accepted" : $"rejected:{result.Reason}";

    private static void TogglePause(RuntimeContext context)
    {
        var world = context.World;

        if (world.State == WorldState.Paused)
        {
            world.Resume();
        }
        else
        {
            world.Pause();
        }
    }

    private static void RenderFrame(RuntimeContext context)
    {
        var world = context.World;

        Console.SetCursorPosition(0, 0);
        Console.WriteLine($"Tick: {world.CurrentTick}    ");
        Console.WriteLine(
            world.State == WorldState.Paused
                ? "PAUSED "
                : world.State == WorldState.Finished
                    ? "GAME OVER"
                    : "RUNNING");

        ConsoleRenderer.Render(
            world,
            RenderMode.Extended);
    }
}