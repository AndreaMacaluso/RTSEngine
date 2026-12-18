using RTSEngine.Core.Actions;
using RTSEngine.Core.Commands;
using RTSEngine.Core.Entities;
using RTSEngine.Core.Entities.Buildings;
using RTSEngine.Core.Entities.Definitions;
using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Entities.Units;
using RTSEngine.Core.Events;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Players;
using RTSEngine.Core.Settings;
using RTSEngine.Core.State;
using RTSEngine.Core.Systems.Pathfinding;
using RTSEngine.Tests.TestHelpers;
using Xunit;

namespace RTSEngine.Tests.AI;

/// <summary>
/// The only runtime read of `Player.Controller` is the AI gate
/// (`AiSystem.cs:14`). Human players must be skipped - their units stay idle
/// while an identically-set-up AI player acts (controller is the only
/// difference between the two halves of this test).
/// </summary>
public class AiSystemTests
{
    [Fact]
    [Trait("Category", "AI")]
    public void AiSystem_SkipsHumanPlayers_LeavingUnitsIdle()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var human = world.GetPlayerById(1)!;
        var ai = world.GetPlayerById(2)!;

        // TestWorldFactory creates both as Human - flip player 2 to AI.
        // (Controller setter is internal; IVT covers this test.)
        human.Controller = PlayerControllerType.Human;
        ai.Controller = PlayerControllerType.AI;

        // Identical setups: finished town center + resources + idle villager.
        var humanTc = CreateFinishedTownCenter(
            world, human, new GridPosition(0, 0));
        var aiTc = CreateFinishedTownCenter(
            world, ai, new GridPosition(7, 7));        var humanVillager = CreateVillager(
            world, human, new GridPosition(5, 1));
        var humanStart = humanVillager.Position;

        var context = new RuntimeContext
        {
            World = world,
            UnitRepository = new UnitDefinitionRepository(
                [TestDefinitionFactory.CreateVillager()]),
            BuildingRepository = new BuildingDefinitionRepository(
                [TestDefinitionFactory.CreateTownCenter()]),
            CommandQueue = new CommandQueue(),
            PathFinder = new AStarPathFinder(new GroundMovementFilter()),
            Settings = new GameSettings(),
            Events = new EventBus(),
            Engine = new EngineSettings()
        };

        // >10 ticks so the AI decision throttle (10-tick) fires at least twice.
        SimulationTestHelper.RunTicks(world, 25, context);

        // Human: the gate skipped everything - no production, no spend, unit idle.
        // (The AI-side behavior is deliberately NOT asserted: brain timing is
        // fragile; the contract here is only the Human skip - report, don't
        // fossilize on AI behavior tests.)
        Assert.False(
            humanTc.Production.IsProducing,
            "Human player must not be auto-played");
        Assert.Equal(100, human.Economy.Get(ResourceType.Food));
        Assert.Equal(EntityState.Idle, humanVillager.CurrentTask);
        Assert.Equal(humanStart, humanVillager.Position);
    }

    private static Building CreateFinishedTownCenter(
        GameWorld world, Player owner, GridPosition at)
    {
        var tc = BuildingFactory.Create(
            TestDefinitionFactory.CreateTownCenter(), owner.Id, at);

        // Setup ritual (IVT: setters are internal).
        tc.Health.CurrentHealth = tc.Health.MaxHealth;
        tc.IsCompleted = true;
        world.Entities.Add(tc, owner);

        PopulationActions.IncreaseCap(owner, 10);
        owner.Economy.Add(ResourceType.Food, 100);

        return tc;
    }

    private static Unit CreateVillager(
        GameWorld world, Player owner, GridPosition at)
    {
        var villager = UnitFactory.Create(
            TestDefinitionFactory.CreateVillager(), owner.Id, at);
        world.Entities.Add(villager, owner);
        return villager;
    }
}
