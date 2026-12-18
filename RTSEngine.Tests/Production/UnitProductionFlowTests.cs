using RTSEngine.Core.Commands;
using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Entities.Units;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Simulation;
using RTSEngine.Core.State;
using RTSEngine.Core.Systems;
using RTSEngine.Tests.TestHelpers;
using RTSEngine.Core.Entities.Definitions;
using RTSEngine.Core.Actions;
using RTSEngine.Core.Settings;
using RTSEngine.Core.Systems.Pathfinding;
using RTSEngine.Core.Events;

namespace RTSEngine.Tests.Production;


public class UnitProductionFlowTests
{

    private readonly RuntimeContext _context;
    private readonly GameWorld _world;


    public UnitProductionFlowTests()
    {
        _world =
            TestWorldFactory.CreateWorldWithTwoPlayers();


        var villager =
            TestDefinitionFactory.CreateVillager();

        villager.ProductionTimeTicks = 2;


        var townCenter =
            TestDefinitionFactory.CreateTownCenter();

        _context = new RuntimeContext
        {
            World = _world,

            UnitRepository =
            new UnitDefinitionRepository(
            [
                villager
            ]),

            BuildingRepository =
            new BuildingDefinitionRepository(
            [
                townCenter
            ]),
            CommandQueue = new CommandQueue(),
            PathFinder = new AStarPathFinder(new GroundMovementFilter()),
            Settings = new GameSettings(),
            Events = new EventBus()
        };
    }


    [Fact]
    [Trait("Category", "Production")]
    public void QueueCommand_ShouldCreateProductionTask()
    {
        var player = _world.GetPlayerById(1)!;
        var building =
            BuildingFactory.Create(
                TestDefinitionFactory.CreateTownCenter(),
                1,
                new GridPosition(3,3));


        _world.Entities.Add(building, player);

        // Payment is enforced at processing time - without funds the
        // queued command would be rejected as InsufficientResources.
        player.Economy.Add(ResourceType.Food, 50);


        _context.CommandQueue.Enqueue(
            new ProductionCommand
            {
                PlayerId = 1,
                BuildingId = building.Id,
                Action = ProductionActionType.QueueUnit,
                ProductId = "villager"
            });


        CommandSystem.Update(_context);


        Assert.NotNull(
            building.Production.Current);
    }



    [Fact]
    [Trait("Category", "Production")]
    public void TryTrainUnit_SucceedsWhenResourcesAndPopulationAllow()
    {
        var building =
            BuildingFactory.Create(
                TestDefinitionFactory.CreateTownCenter(),
                1,
                new GridPosition(3, 3));
        var player = _world.GetPlayerById(1)!;
        _world.Entities.Add(building, player);
        player.Economy.Add(ResourceType.Food, 50);
        player.Population.Capacity = 10;

        var result = ProductionActions.TryTrainUnit(
            _context,
            building,
            "villager");

        Assert.True(result);
        var pending = _context.CommandQueue.Pending.ToArray();
        Assert.Single(pending);
        Assert.IsType<ProductionCommand>(pending[0]);

        // Click = validate-and-enqueue only (no payment, no reserve).
        Assert.Equal(50, player.Economy.Get(ResourceType.Food));
        Assert.Equal(0, player.Population.Reserved);

        // Processing pays and creates the task (pay-on-process).
        CommandSystem.Update(_context);

        Assert.Equal(0, player.Economy.Get(ResourceType.Food));
        Assert.NotNull(building.Production.Current);
    }

    [Fact]
    [Trait("Category", "Production")]
    public void TryTrainUnit_FailsWhenInsufficientResources()
    {
        var building =
            BuildingFactory.Create(
                TestDefinitionFactory.CreateTownCenter(),
                1,
                new GridPosition(3, 3));
        var player = _world.GetPlayerById(1)!;
        _world.Entities.Add(building, player);
        player.Population.Capacity = 10;

        var result = ProductionActions.TryTrainUnit(
            _context,
            building,
            "villager");

        Assert.False(result);
        Assert.Null(building.Production.Current);
        Assert.Empty(_context.CommandQueue.Pending);
        Assert.Equal(0, player.Population.Reserved);
    }
}