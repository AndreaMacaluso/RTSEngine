using RTSEngine.Core.Actions;
using RTSEngine.Core.Commands;
using RTSEngine.Core.Entities.Buildings;
using RTSEngine.Core.Entities.Definitions;
using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Entities.States;
using RTSEngine.Core.Events;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Settings;
using RTSEngine.Core.State;
using RTSEngine.Core.Systems;
using RTSEngine.Core.Systems.Pathfinding;
using RTSEngine.Tests.TestHelpers;

namespace RTSEngine.Tests.Production;

// Pay-on-process, reserve-on-production-start, stall on no
// population space, pending-commitment admission, and both reservation-leak
// fixes (building destroyed mid-production, spawn failure).
public class ProductionCycleTests
{
    private static RuntimeContext CreateContext(GameWorld world)
    {
        var villager = TestDefinitionFactory.CreateVillager();
        villager.ProductionTimeTicks = 2;

        return new RuntimeContext
        {
            World = world,
            UnitRepository = new UnitDefinitionRepository([villager]),
            BuildingRepository = new BuildingDefinitionRepository(
                [TestDefinitionFactory.CreateTownCenter()]),
            CommandQueue = new CommandQueue(),
            PathFinder = new AStarPathFinder(new GroundMovementFilter()),
            Settings = new GameSettings(),
            Events = new EventBus()
        };
    }

    private static Building AddTownCenter(RuntimeContext context)
    {
        var player = context.World.GetPlayerById(1)!;
        var townCenter = BuildingFactory.Create(
            TestDefinitionFactory.CreateTownCenter(),
            1,
            new GridPosition(5, 5));
        context.World.Entities.Add(townCenter, player);
        return townCenter;
    }

    [Fact]
    [Trait("Category", "Production")]
    public void QueueUnit_Direct_PaysExactlyOnce_WhenProcessed()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var context = CreateContext(world);
        var building = AddTownCenter(context);
        var player = world.GetPlayerById(1)!;
        player.Economy.Add(ResourceType.Food, 100);

        // Bypass the click: enqueue the command directly (old free-units hole).
        context.CommandQueue.Enqueue(new ProductionCommand
        {
            PlayerId = 1,
            BuildingId = building.Id,
            Action = ProductionActionType.QueueUnit,
            ProductId = "villager"
        });

        CommandSystem.Update(context);

        Assert.Equal(50, player.Economy.Get(ResourceType.Food));
        Assert.NotNull(building.Production.Current);

        // Second drain: the queue is empty - no double payment.
        CommandSystem.Update(context);

        Assert.Equal(50, player.Economy.Get(ResourceType.Food));
    }

    [Fact]
    [Trait("Category", "Production")]
    public void TryTrainUnit_BlocksThirdClick_WhenPendingCommitmentsExhaustResources()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var context = CreateContext(world);
        var building = AddTownCenter(context);
        var player = world.GetPlayerById(1)!;
        player.Economy.Add(ResourceType.Food, 100);

        // 100 food buys exactly two villagers: the third click must be blocked
        // by the two QueueUnit commands still waiting in the command queue.
        Assert.True(ProductionActions.TryTrainUnit(context, building, "villager"));
        Assert.True(ProductionActions.TryTrainUnit(context, building, "villager"));
        Assert.False(ProductionActions.TryTrainUnit(context, building, "villager"));

        Assert.Equal(2, context.CommandQueue.Pending.Count);
        Assert.Equal(100, player.Economy.Get(ResourceType.Food));

        CommandSystem.Update(context);

        Assert.Equal(0, player.Economy.Get(ResourceType.Food));
        Assert.NotNull(building.Production.Current);
    }

    [Fact]
    [Trait("Category", "Production")]
    public void ProduceOneTick_ReservesPopulation_WhenProductionStarts()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var context = CreateContext(world);
        var building = AddTownCenter(context);
        var player = world.GetPlayerById(1)!;
        PopulationActions.IncreaseCap(player, 5);

        building.Production.Add(new ProductionTask("villager", 2));

        ProductionActions.ProduceOneTick(context, building);

        Assert.Equal(1, player.Population.Reserved);
        Assert.Equal(1, building.Production.Current!.RemainingTicks);

        ProductionActions.ProduceOneTick(context, building);

        Assert.Equal(0, player.Population.Reserved);
        Assert.Equal(1, player.Population.Current);
        Assert.Single(world.Entities.Units);
        Assert.Null(building.Production.Current);
    }

    [Fact]
    [Trait("Category", "Production")]
    public void ProduceOneTick_Stalls_WhilePopulationFull()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var context = CreateContext(world);
        var building = AddTownCenter(context);
        var player = world.GetPlayerById(1)!;
        // Capacity stays 0 (default): no population space at all.

        building.Production.Add(new ProductionTask("villager", 2));

        ProductionActions.ProduceOneTick(context, building);
        ProductionActions.ProduceOneTick(context, building);
        ProductionActions.ProduceOneTick(context, building);

        // Stall: the task does not tick while the population is full.
        Assert.Equal(2, building.Production.Current!.RemainingTicks);
        Assert.Equal(0, player.Population.Reserved);

        PopulationActions.IncreaseCap(player, 5);
        ProductionActions.ProduceOneTick(context, building);

        Assert.Equal(1, building.Production.Current!.RemainingTicks);
        Assert.Equal(1, player.Population.Reserved);
    }

    [Fact]
    [Trait("Category", "Production")]
    public void BuildingDestroyed_MidProduction_ReleasesReservation()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var context = CreateContext(world);
        var building = AddTownCenter(context);
        var player = world.GetPlayerById(1)!;
        PopulationActions.IncreaseCap(player, 5);

        building.Production.Add(new ProductionTask("villager", 2));
        ProductionActions.ProduceOneTick(context, building);

        Assert.Equal(1, player.Population.Reserved);

        building.CurrentTask = EntityState.Dead;
        CleanupSystem.Update(context);

        // Leak fix a: the task's reservation is released with the building.
        Assert.Equal(0, player.Population.Reserved);
    }

    [Fact]
    [Trait("Category", "Production")]
    public void SpawnFailure_ReleasesReservation()
    {
        // All-water map: the spawn tile is blocked and no adjacent walkable
        // tile exists, so the unit never enters the world.
        var world = TestWorldFactory.CreateWorldWithTwoPlayers(TileType.Water);
        var context = CreateContext(world);
        var building = AddTownCenter(context);
        var player = world.GetPlayerById(1)!;
        PopulationActions.IncreaseCap(player, 5);

        building.Production.SpawnPoint = new GridPosition(9, 9);
        building.Production.Add(new ProductionTask("villager", 1));

        ProductionActions.ProduceOneTick(context, building);

        // Leak fix b: spawn failure gives the population slot back.
        Assert.Equal(0, player.Population.Reserved);
        Assert.Empty(world.Entities.Units);
        // The paid unit is never silently lost: the completed task is held
        // so production retries on the next tick.
        Assert.NotNull(building.Production.Current);
        Assert.True(building.Production.Current!.Completed);
    }

    [Fact]
    [Trait("Category", "Production")]
    public void SpawnFailure_HoldsTask_RetriesWhenTileFrees()
    {
        // Same all-water trap as above, but the spawn tile becomes walkable
        // afterwards: the held task must then spawn the unit.
        var world = TestWorldFactory.CreateWorldWithTwoPlayers(TileType.Water);
        var context = CreateContext(world);
        var building = AddTownCenter(context);
        var player = world.GetPlayerById(1)!;
        PopulationActions.IncreaseCap(player, 5);

        building.Production.SpawnPoint = new GridPosition(9, 9);
        building.Production.Add(new ProductionTask("villager", 1));

        ProductionActions.ProduceOneTick(context, building);

        Assert.NotNull(building.Production.Current);   // held, not dropped
        Assert.Empty(world.Entities.Units);

        world.Map.SetTile(9, 9, new Tile { TerrainType = TileType.Grass });

        ProductionActions.ProduceOneTick(context, building);

        Assert.Null(building.Production.Current);      // settled this time
        Assert.Single(world.Entities.Units);
        Assert.Equal(1, player.Population.Current);
        Assert.Equal(0, player.Population.Reserved);
    }
}
