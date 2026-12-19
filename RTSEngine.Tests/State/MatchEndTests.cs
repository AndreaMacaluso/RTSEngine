using RTSEngine.Core.Commands;
using RTSEngine.Core.Entities.Definitions;
using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Events;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Players;
using RTSEngine.Core.Settings;
using RTSEngine.Core.State;
using RTSEngine.Core.Systems.Pathfinding;
using RTSEngine.Core.Triggers;
using RTSEngine.Tests.TestHelpers;

namespace RTSEngine.Tests.State;

/// <summary>
/// Match end: EndGameEffect must publish MatchEnded exactly once (the
/// transition guard matters because Step() does not check world state
/// and the end trigger is looping), and MatchResults.Capture must
/// produce the typed standings the UI shows.
/// </summary>
public class MatchEndTests
{
    private readonly RuntimeContext _context;
    private readonly GameWorld _world;
    private readonly List<GameEvent> _captured = new();

    public MatchEndTests()
    {
        _world = TestWorldFactory.CreateWorldWithTwoPlayers(width: 40, height: 40);
        _context = new RuntimeContext
        {
            World = _world,
            UnitRepository = new UnitDefinitionRepository(
                [TestDefinitionFactory.CreateVillager()]),
            BuildingRepository = new BuildingDefinitionRepository([]),
            CommandQueue = new CommandQueue(),
            PathFinder = new AStarPathFinder(new GroundMovementFilter()),
            Settings = new GameSettings(),
            Events = new EventBus()
        };

        _context.Events.Subscribe(_captured.Add);
    }

    private void AddCompletedBuilding(Player owner, GridPosition at)
    {
        var building = BuildingFactory.Create(
            TestDefinitionFactory.CreateTownCenter(), owner.Id, at);
        building.IsCompleted = true;
        _world.Entities.Add(building, owner);
    }

    private void EndMatch()
    {
        new EndGameEffect().Execute(_context);
        _context.Events.Flush();
    }

    // --- the signal ----------------------------------------------------

    [Fact]
    [Trait("Category", "MatchEnd")]
    public void EndGame_PublishesMatchEnded_WithWinnerIds()
    {
        var player1 = _world.GetPlayerById(1)!;
        AddCompletedBuilding(player1, new GridPosition(3, 3));

        EndMatch();

        var evt = Assert.Single(_captured);
        Assert.Equal(EventType.MatchEnded, evt.Type);
        Assert.Equal("1", evt.Payload);
        Assert.Equal(_world.CurrentTick, evt.Tick);
    }

    [Fact]
    [Trait("Category", "MatchEnd")]
    public void EndGame_WithoutSurvivors_PublishesEmptyPayload()
    {
        // No buildings at all -> nobody wins (draw).
        EndMatch();

        var evt = Assert.Single(_captured);
        Assert.Equal(EventType.MatchEnded, evt.Type);
        Assert.Equal("", evt.Payload);
    }

    [Fact]
    [Trait("Category", "MatchEnd")]
    public void EndGame_ExecutedTwice_PublishesOnlyOnce()
    {
        var player1 = _world.GetPlayerById(1)!;
        AddCompletedBuilding(player1, new GridPosition(3, 3));

        EndMatch();
        // A looping trigger (or a manual Step) can run the effect again
        // after the match ended - the signal must not repeat.
        new EndGameEffect().Execute(_context);
        _context.Events.Flush();

        Assert.Single(_captured);
        Assert.Equal(WorldState.Finished, _world.State);
    }

    [Fact]
    [Trait("Category", "MatchEnd")]
    public void MatchEnded_FlushesInSameTick_AsFinish()
    {
        var player1 = _world.GetPlayerById(1)!;
        AddCompletedBuilding(player1, new GridPosition(3, 3));

        int tickAtEnd = _world.CurrentTick;
        EndMatch();

        // Delivering before AdvanceTick keeps the tick consistent for
        // subscribers that log the event tick.
        Assert.Equal(tickAtEnd, _captured.Single().Tick);
        Assert.Equal(WorldState.Finished, _world.State);
    }

    // --- the typed results ---------------------------------------------

    [Fact]
    [Trait("Category", "MatchEnd")]
    public void Capture_OrdersStandingsByScore_Descending()
    {
        var player1 = _world.GetPlayerById(1)!;
        var player2 = _world.GetPlayerById(2)!;
        player1.Score = 300;
        player2.Score = 700;

        var results = MatchResults.Capture(_world);

        Assert.Equal(2, results.Standings.Count);
        Assert.Equal(2, results.Standings[0].Id);
        Assert.Equal(700, results.Standings[0].Score);
        Assert.Equal(1, results.Standings[1].Id);
        Assert.Equal(300, results.Standings[1].Score);
        Assert.False(results.Standings[0].IsWinner);
    }

    [Fact]
    [Trait("Category", "MatchEnd")]
    public void Capture_ReportsWinners_AndIsDraw()
    {
        var player1 = _world.GetPlayerById(1)!;
        AddCompletedBuilding(player1, new GridPosition(3, 3));

        EndMatch();

        var results = MatchResults.Capture(_world);

        Assert.Equal([1], results.Winners);
        Assert.False(results.IsDraw);
        Assert.Equal(_world.CurrentTick, results.Tick);
        Assert.True(results.Standings.Single(r => r.Id == 1).IsWinner);
    }

    [Fact]
    [Trait("Category", "MatchEnd")]
    public void Capture_NoWinners_IsDraw()
    {
        EndMatch();

        var results = MatchResults.Capture(_world);

        Assert.True(results.IsDraw);
        Assert.Empty(results.Winners);
    }

    [Fact]
    [Trait("Category", "MatchEnd")]
    public void Capture_TiedScores_KeepPlayerOrder()
    {
        var player1 = _world.GetPlayerById(1)!;
        var player2 = _world.GetPlayerById(2)!;
        player1.Score = 500;
        player2.Score = 500;

        var results = MatchResults.Capture(_world);

        // Stable tie-break: same world, same standings, every time.
        Assert.Equal(1, results.Standings[0].Id);
        Assert.Equal(2, results.Standings[1].Id);
    }
}
