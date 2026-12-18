using RTSEngine.Core.State;
using RTSEngine.Core.Setup;
using RTSEngine.Core.Systems;
using RTSEngine.Core.Entities.Runtime;

namespace RTSEngine.Core.Simulation;

public class SimulationRunner
{
    private readonly RuntimeContext _context;

    // Build() returns the runner directly, so consumers
    // need the context for event subscription, rendering and setup calls.
    public RuntimeContext Context => _context;

    public SimulationRunner(
        RuntimeContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Phase 2 of the match setup: world mutation -
    /// grants economy, spawns the starting base, dispatches on
    /// <see cref="GameSettings.Mode"/>. Absorbs DebugClient's
    /// ScenarioBuilder/RandomMapStartingConditions/WaveStartingConditions/
    /// EntitySpawner and Unity's StartingConditions.cs - the three
    /// duplicated copies collapse in Core's <c>Setup/StartingConditions</c>.
    /// Call AFTER you subscribed your events (the old Program.cs order:
    /// subscribe, then scenario); nothing is published during setup today,
    /// but the order keeps setup events observable if that ever changes.
    /// </summary>
    public void ApplyStartingConditions()
        => StartingConditions.Create(_context);

    public void Tick()
    {
        if (_context.World.State != WorldState.Running)
        {
            return;
        }

        Step();
    }

    public void Step()
    {
        _context.World.Entities.EnsureSpatialIndex(forceRebuild: true);

        _context.TriggerHandler.Update(_context);

        CommandSystem.Update(_context);

        AISystem.Update(_context);

        MovementSystem.Update(_context);

        VisibilitySystem.Update(_context);

        CombatSystem.Update(_context);

        ProjectileSystem.Update(_context);

        GatherSystem.Update(_context);

        ConstructionSystem.Update(_context);

        ProductionSystem.Update(_context);

        ScoreSystem.Update(_context);

        CleanupSystem.Update(_context);

        _context.Events.Flush();
        _context.World.AdvanceTick();
    }
}
