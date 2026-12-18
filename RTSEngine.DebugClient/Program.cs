using RTSEngine.Core.Setup;
using RTSEngine.Core.Simulation;
using RTSEngine.DebugClient.Runtime;
using RTSEngine.Core.Diagnostics;
using RTSEngine.Core.Events;
using RTSEngine.Core.Settings;
namespace RTSEngine.DebugClient;

class Program
{
    static void Main(string[] args)
    {
        Console.WriteLine("RTS Debug Client");

        var baseDirectory = AppContext.BaseDirectory;

        var logsDirectory = Path.Combine(baseDirectory, "Logs");

        Directory.CreateDirectory(logsDirectory);

        var logPath = Path.Combine(
            logsDirectory,
            $"session_{DateTime.Now:yyyyMMdd_HHmmss}.log");

        // DebugMode comes from the CLI and defaults ON
        // (this IS the debug client) - "--debug" is the explicit form,
        // "--no-debug" opts out. EngineSettings is a real input
        // (it could never be set by a consumer before).
        var engineSettings = new EngineSettings
        {
            DebugMode = !args.Contains("--no-debug")
        };

        // Ordering fix: initialize the logger BEFORE the world is
        // created - TriggerLoader/MissionLoader log during bootstrap and the
        // default logger has no sinks, so that output used to be dropped.
        var logger = new Logger(engineSettings.DebugMode);
        logger.AddSink(new FileLogSink(logPath));
        DebugSession.Initialize(logger);

        // SimulationBootstrap is gone - MatchBuilder builds the match
        // (phase 1: map, players, definitions, triggers, context, runner).
        var runner = new MatchBuilder(MatchPresets.WaveBattle)
            .WithContentRoot(baseDirectory)
            .WithEngine(engineSettings)
            .Build();

        var context = runner.Context;

        //var runner = new MatchBuilder(MatchPresets.RandomMapConquest)...;

        context.Events.Subscribe(gameEvent =>
        {
            if (gameEvent.Type == EventType.CommandRejected)
            {
                DebugSession.Log.Warning(
                    $"Command rejected at tick {gameEvent.Tick}: {gameEvent.Payload}");
            }
        });

        DebugSession.Log.Info("Simulation Starting");

        try
        {
            DebugSession.Log.Info("context Created");
            DebugSession.Log.Info("ApplyStartingConditions");
            runner.ApplyStartingConditions();
            DebugSession.Log.Info("Create Simulation Runners");

            SimulationHost.Run(
                context.World,
                runner,
                context);
        }
        catch (Exception ex)
        {
            DebugSession.Log.Error(
                "Simulation failed",
                exception: ex);
            throw;
        }
    }
}
