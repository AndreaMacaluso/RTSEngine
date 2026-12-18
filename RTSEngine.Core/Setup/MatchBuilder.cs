using RTSEngine.Core.Commands;
using RTSEngine.Core.Diagnostics;
using RTSEngine.Core.Entities.Definitions;
using RTSEngine.Core.Entities.Loaders;
using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Events;
using RTSEngine.Core.Map.Loading;
using RTSEngine.Core.Players;
using RTSEngine.Core.Settings;
using RTSEngine.Core.Simulation;
using RTSEngine.Core.State;
using RTSEngine.Core.Systems.Pathfinding;
using RTSEngine.Core.Triggers;

namespace RTSEngine.Core.Setup;

/// <summary>
/// Single entry point for match setup: absorbs DebugClient's
/// SimulationBootstrap and Unity's bootstrap so every consumer builds the
/// same world, players, definitions and triggers.
///
/// Two phases, mirroring the consumers' call structure:
/// <list type="number">
/// <item><see cref="Build"/> - construction only (map, players, definition
/// repositories, trigger files, RuntimeContext, runner). Never mutates
/// gameplay state.</item>
/// <item><see cref="SimulationRunner.ApplyStartingConditions"/> - world
/// mutation (grants, starting base, mode dispatch), an instance method on
/// the runner Build returns. Call it AFTER the consumer subscribed its
/// events, exactly like the old Program.cs order.</item>
/// </list>
/// </summary>
public sealed class MatchBuilder
{
    private readonly GameSettings _game;
    private EngineSettings? _engine;
    private string? _contentRoot;
    private IReadOnlyList<PlayerDescriptor>? _players;

    public MatchBuilder(GameSettings game)
        => _game = game ?? throw new ArgumentNullException(nameof(game));

    /// <summary>Engine settings; unset = Core defaults
    /// (<c>RuntimeContext.Engine</c> initializer).</summary>
    public MatchBuilder WithEngine(EngineSettings engine)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        return this;
    }

    /// <summary>Root that contains Data/ (units, buildings, maps, triggers):
    /// AppContext.BaseDirectory for DebugClient, StreamingAssets for Unity.
    /// Required - <see cref="Build"/> throws without it (no silent skip).</summary>
    public MatchBuilder WithContentRoot(string contentRoot)
    {
        if (string.IsNullOrWhiteSpace(contentRoot))
            throw new ArgumentException(
                "Content root must be a non-empty path.",
                nameof(contentRoot));

        _contentRoot = contentRoot;
        return this;
    }

    /// <summary>Required - <see cref="Build"/> throws without it: there is no
    /// derived-player path and no hidden all-AI default. The
    /// collection is the single authority for
    /// <see cref="Player.Controller"/>: the builder is agnostic about
    /// where it is called, so the caller declares every
    /// player - an all-AI arena passes an all-AI collection, a consumer
    /// with a human passes it as a descriptor. One spawn per descriptor
    /// (fail-fast).</summary>
    public MatchBuilder WithPlayers(IReadOnlyList<PlayerDescriptor> players)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        return this;
    }

    /// <summary>
    /// Phase 1 - context construction: map (JSON load ONLY - an empty
    /// MapPath throws), players (required),
    /// definition repositories, trigger files, RuntimeContext and
    /// SimulationRunner. Never mutates gameplay state; that is
    /// <see cref="SimulationRunner.ApplyStartingConditions"/>'s job.
    /// </summary>
    public SimulationRunner Build()
    {
        if (_contentRoot is null)
        {
            throw new InvalidOperationException(
                "MatchBuilder: content root not set - call WithContentRoot(...) before Build().");
        }

        if (_players is null)
        {
            // No derived-player path - every player (human or
            // AI) is declared by the caller; the builder carries no
            // consumer-specific default.
            throw new InvalidOperationException(
                "MatchBuilder: players not set - call WithPlayers(...) before Build() "
                + "declaring every player (id, color, controller, name).");
        }

        if (string.IsNullOrEmpty(_game.MapPath))
        {
            // The hand-rolled empty-map branch was removed;
            // every match starts from a map JSON (e.g. Data/Maps/empty_wave.json).
            throw new InvalidOperationException(
                "MatchBuilder: GameSettings.MapPath is empty - point it at a map JSON "
                + "(e.g. Data/Maps/empty_wave.json).");
        }

        // 1. map (verbatim port of SimulationBootstrap.LoadWorld).
        var mapData = new JsonMapLoader().Load(
            Path.Combine(_contentRoot, _game.MapPath));
        var world = WorldBuilder.Build(mapData, _game.Visibility);

        // 2. players - the collection is authoritative: no derived path,
        // no all-AI default; the caller declares every player's controller.
        foreach (var descriptor in _players)
        {
            if (!world.Spawns.Any(s => s.PlayerId == descriptor.Id))
            {
                throw new InvalidOperationException(
                    $"MatchBuilder: map '{mapData.Name}' has no spawn point "
                    + $"for player {descriptor.Id}.");
            }

            world.AddPlayer(new Player(
                descriptor.Id,
                descriptor.Name,
                descriptor.ColorId,
                descriptor.Controller));
        }

        // 3. definition repositories (verbatim SimulationBootstrap:48-49).
        var unitDefinitions = DefinitionLoader<UnitDefinition>.Load(
            Path.Combine(_contentRoot, "Data", "Units", "units.json"));
        var buildingDefinitions = DefinitionLoader<BuildingDefinition>.Load(
            Path.Combine(_contentRoot, "Data", "Buildings", "buildings.json"));

        // 4. triggers: unified mode/victory table -> load -> register.
        var triggerHandler = new TriggerHandler();
        foreach (var relativePath in TriggerFiles(_game))
        {
            var triggerPath = Path.Combine(_contentRoot, relativePath);
            DebugSession.Log.Debug($"[MatchBuilder] Trigger file: {triggerPath} (exists: {File.Exists(triggerPath)})");

            if (!File.Exists(triggerPath))
            {
                continue; // historical behavior: missing trigger files are skipped
            }

            var mission = MissionLoader.Load(triggerPath);
            if (mission is null)
            {
                continue;
            }

            foreach (var triggerDef in mission.Triggers)
            {
                triggerHandler.RegisterTrigger(TriggerFactory.Create(triggerDef));
            }
        }

        // 5. context + runner (the shared initializer, verbatim
        // SimulationBootstrap:53-63, plus Engine from the builder).
        var context = new RuntimeContext
        {
            World = world,
            UnitRepository = new UnitDefinitionRepository(unitDefinitions),
            BuildingRepository = new BuildingDefinitionRepository(buildingDefinitions),
            CommandQueue = new CommandQueue(),
            PathFinder = new AStarPathFinder(new GroundMovementFilter()),
            Settings = _game,
            Events = new EventBus(),
            TriggerHandler = triggerHandler,
            Engine = _engine ?? new EngineSettings()
        };

        return new SimulationRunner(context);
    }

    /// <summary>Unified mode/victory → trigger file table (single source of
    /// truth; replaces the two divergent consumer copies). Fail-fast on
    /// unknown victory types.</summary>
    public static IReadOnlyList<string> TriggerFiles(GameSettings settings)
    {
        var files = new List<string>();

        if (settings.Mode == GameMode.Wave)
            files.Add("Data/Triggers/CoreTrigger/wave_system.json");

        files.Add(settings.Victory switch
        {
            VictoryType.Conquest => "Data/Triggers/CoreTrigger/victory_conquest.json",
            VictoryType.Score => "Data/Triggers/CoreTrigger/victory_score.json",
            _ => throw new ArgumentOutOfRangeException(
                nameof(settings), settings.Victory, "Unknown victory type.")
        });

        return files;
    }
}
