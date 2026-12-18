using RTSEngine.Core.Commands;
using RTSEngine.Core.Entities.Definitions;
using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Entities.Units;
using RTSEngine.Core.Events;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Settings;
using RTSEngine.Core.State;
using RTSEngine.Core.Systems;
using RTSEngine.Core.Systems.Pathfinding;
using RTSEngine.Tests.TestHelpers;

namespace RTSEngine.Tests.Commands;

/// <summary>
/// CommandIssuer is the consumer-facing validate-then-enqueue path:
/// every method must accept with the same rules the tick-time
/// validation uses, reject without touching the queue otherwise, and
/// report synchronously (no CommandRejected event on the sync path -
/// the event stays reserved for state changes between issue and
/// processing).
/// </summary>
public class CommandIssuerTests
{
    private readonly RuntimeContext _context;
    private readonly GameWorld _world;
    private readonly List<GameEvent> _captured = new();

    public CommandIssuerTests()
    {
        _world = TestWorldFactory.CreateWorldWithTwoPlayers();
        _context = new RuntimeContext
        {
            World = _world,
            // QueueUnit validation resolves the product id (Exists +
            // CanAfford) - a repo with the villager exercises both paths.
            UnitRepository = new UnitDefinitionRepository(
            [
                TestDefinitionFactory.CreateVillager()
            ]),
            BuildingRepository = new BuildingDefinitionRepository([]),
            CommandQueue = new CommandQueue(),
            PathFinder = new AStarPathFinder(new GroundMovementFilter()),
            Settings = new GameSettings(),
            Events = new EventBus()
        };

        _context.Events.Subscribe(_captured.Add);
    }

    private CommandIssuer IssuerFor(int playerId = 1)
        => new(_context, playerId);

    private Unit AddUnit(int ownerId, GridPosition position)
    {
        var player = _world.GetPlayerById(ownerId)!;
        var unit = UnitFactory.Create(
            TestDefinitionFactory.CreateVillager(),
            ownerId,
            position);

        _world.Entities.Add(unit, player);
        return unit;
    }

    // --- accepted path -------------------------------------------------

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void Move_Accepted_EnqueuesAndProcessesOnTick()
    {
        var unit = AddUnit(1, new GridPosition(1, 1));

        var result = IssuerFor().Move(
            [unit.Id],
            new GridPosition(5, 5));

        Assert.True(result.Accepted);
        Assert.Equal(CommandRejectReason.None, result.Reason);
        Assert.Equal(1, _context.CommandQueue.Count);

        CommandSystem.Update(_context);

        Assert.Equal(
            new GridPosition(5, 5),
            unit.Movement.Destination);
        Assert.Empty(_captured);
    }

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void Stop_Accepted_Enqueues()
    {
        var unit = AddUnit(1, new GridPosition(1, 1));

        var result = IssuerFor().Stop([unit.Id]);

        Assert.True(result.Accepted);
        Assert.Equal(1, _context.CommandQueue.Count);
    }

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void Attack_EntityWithoutTarget_RejectedMissingTarget()
    {
        var unit = AddUnit(1, new GridPosition(1, 1));

        var result = IssuerFor().Attack(
            [unit.Id],
            AttackMode.Entity);

        Assert.False(result.Accepted);
        Assert.Equal(CommandRejectReason.MissingTarget, result.Reason);
        Assert.Empty(_context.CommandQueue.Pending);
    }

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void IssuedCommand_HoldsItsOwnUnitList()
    {
        var unit = AddUnit(1, new GridPosition(1, 1));
        var selection = new List<int> { unit.Id };

        IssuerFor().Move(selection, new GridPosition(5, 5));

        // The command sits in the queue until the next tick: mutating
        // the caller's selection afterwards must not rewrite it.
        selection.Clear();

        var queued = Assert.IsType<MoveCommand>(
            Assert.Single(_context.CommandQueue.Pending));

        Assert.Equal([unit.Id], queued.UnitIds);
    }

    // --- sync rejections: reported, never enqueued, no event -----------

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void Move_EmptySelection_RejectedEmpty()
    {
        var result = IssuerFor().Move(
            [],
            new GridPosition(5, 5));

        Assert.False(result.Accepted);
        Assert.Equal(CommandRejectReason.Empty, result.Reason);
        Assert.Empty(_context.CommandQueue.Pending);
        Assert.Empty(_captured);
    }

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void Move_ForeignUnit_RejectedNotOwner()
    {
        var enemyUnit = AddUnit(2, new GridPosition(8, 8));

        var result = IssuerFor(1).Move(
            [enemyUnit.Id],
            new GridPosition(5, 5));

        Assert.False(result.Accepted);
        Assert.Equal(CommandRejectReason.NotOwner, result.Reason);
        Assert.Empty(_context.CommandQueue.Pending);
        Assert.Empty(_captured);
    }

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void Move_TooManyUnits_RejectedTooManyUnits()
    {
        var result = IssuerFor().Move(
            Enumerable.Repeat(1, 257).ToList(),
            new GridPosition(5, 5));

        Assert.False(result.Accepted);
        Assert.Equal(CommandRejectReason.TooManyUnits, result.Reason);
        Assert.Empty(_context.CommandQueue.Pending);
    }

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void Gather_MissingResource_RejectedMissingTarget()
    {
        var unit = AddUnit(1, new GridPosition(1, 1));

        var result = IssuerFor().Gather([unit.Id], resourceId: 0);

        Assert.False(result.Accepted);
        Assert.Equal(CommandRejectReason.MissingTarget, result.Reason);
        Assert.Empty(_context.CommandQueue.Pending);
    }

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void Build_MissingBuilding_RejectedMissingTarget()
    {
        var unit = AddUnit(1, new GridPosition(1, 1));

        var result = IssuerFor().Build([unit.Id], buildingId: 0);

        Assert.False(result.Accepted);
        Assert.Equal(CommandRejectReason.MissingTarget, result.Reason);
        Assert.Empty(_context.CommandQueue.Pending);
    }

    // --- production ----------------------------------------------------

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void QueueUnit_WithoutResources_RejectedInsufficientResources()
    {
        // Player 1 starts with no food; the villager costs 50.
        var result = IssuerFor().QueueUnit(
            buildingId: 999,
            productId: "villager");

        Assert.False(result.Accepted);
        Assert.Equal(
            CommandRejectReason.InsufficientResources,
            result.Reason);
        Assert.Empty(_context.CommandQueue.Pending);
        Assert.Empty(_captured);
    }

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void QueueUnit_WithResources_Enqueues()
    {
        var player = _world.GetPlayerById(1)!;
        player.Economy.Add(ResourceType.Food, 50);

        var result = IssuerFor().QueueUnit(
            buildingId: 999,
            productId: "villager");

        Assert.True(result.Accepted);
        Assert.Equal(1, _context.CommandQueue.Count);
        Assert.Empty(_captured);
    }

    [Fact]
    [Trait("Category", "CommandIssuer")]
    public void SetSpawnPoint_Accepted_Enqueues()
    {
        var result = IssuerFor().SetSpawnPoint(
            buildingId: 999,
            target: new GridPosition(4, 4));

        Assert.True(result.Accepted);
        Assert.Equal(1, _context.CommandQueue.Count);
    }
}
