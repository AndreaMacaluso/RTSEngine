using RTSEngine.Core.Entities.Resources;
using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Helpers;
using RTSEngine.Core.Players;
using RTSEngine.Core.State;
using RTSEngine.Tests.TestHelpers;

namespace RTSEngine.Tests.Systems;

public class WorldQueriesTests
{
    [Fact]
    public void IsAdjacent_ShouldReturnTrue_ForAdjacentTiles()
    {
        var a = new GridPosition(5, 5);
        var b = new GridPosition(6, 5);

        Assert.True(WorldQueries.IsAdjacent(a, b));
    }

    [Fact]
    public void IsAdjacent_ShouldReturnFalse_ForSameTile()
    {
        var position = new GridPosition(5, 5);

        Assert.False(WorldQueries.IsAdjacent(position, position));
    }

    [Fact]
    public void IsAdjacent_ShouldReturnFalse_ForFarTiles()
    {
        var a = new GridPosition(5, 5);
        var b = new GridPosition(8, 8);

        Assert.False(WorldQueries.IsAdjacent(a, b));
    }

    [Fact]
    public void FindAdjacentWalkableTile_ShouldReturnAdjacentTile()
    {
        var world = TestWorldFactory.CreateWorld();

        var resource = new Tree(new GridPosition(10, 10));

        world.Entities.Add(resource);

        var result =
            WorldQueries.FindAdjacentWalkableTile(
                world,
                resource.Position);

        Assert.NotNull(result);

        Assert.True(
            WorldQueries.IsAdjacent(
                result!.Value,
                resource.Position));
    }

    [Fact]
    public void FindClosestResource_ShouldReturnNearestResource()
    {
        var world = TestWorldFactory.CreateWorld();

        var tree = new Tree(new GridPosition(5, 5));
        var gold = new GoldMine(new GridPosition(20, 20));

        world.Entities.Add(tree);
        world.Entities.Add(gold);

        // WorldQueries.FindClosestResource was folded into
        // FogQueries.FindClosestVisibleResource (fog refactor).
        var result =
            FogQueries.FindClosestVisibleResource(
                world,
                world.Fog.ScopeFor(1),
                new GridPosition(3, 3));

        Assert.Equal(tree.Id, result!.Id);
    }

    [Fact]
    public void FindClosestResourceByType_ShouldReturnCorrectType()
    {
        var world = TestWorldFactory.CreateWorld();

        var tree = new Tree(new GridPosition(5, 5));
        var gold = new GoldMine(new GridPosition(6, 6));

        world.Entities.Add(tree);
        world.Entities.Add(gold);
        
        var result =
            FogQueries.FindClosestVisibleResource(
                world,
                world.Fog.ScopeFor(1),
                new GridPosition(3, 3),
                ResourceType.Gold);
        Assert.NotNull(result);
        Assert.Equal(gold.Id, result!.Id);
    }

    [Fact]
    public void FindClosestDeposit_ShouldReturnNearestBuilding()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var player1 = world.GetPlayerById(1)!;

        var definition = TestDefinitionFactory.CreateTownCenter();

        var near = BuildingFactory.Create(
            definition,
            1,
            new GridPosition(5, 5));
        near.IsCompleted = true;

        var far = BuildingFactory.Create(
            definition,
            1,
            new GridPosition(20, 20));
        far.IsCompleted = true;

        world.Entities.Add(near, player1);
        world.Entities.Add(far, player1);

        var result = WorldQueries.FindClosestDeposit(
            world,
            player1,
            new GridPosition(8, 8),
            ResourceType.Wood);

        Assert.Equal(near.Id, result!.Id);
    }

    [Fact]
    public void DistanceSquared_ShouldReturnCorrectDistance()
    {
        var a = new GridPosition(0, 0);
        var b = new GridPosition(3, 4);

        Assert.Equal(25,
            WorldQueries.DistanceSquared(a, b));
    }

    [Fact]
    [Trait("Category", "WorldQueries")]
    public void FindBuilding_ShouldRespect_CompletionAndOwnership()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var player1 = world.GetPlayerById(1)!;
        var player2 = world.GetPlayerById(2)!;

        var tc1 = BuildingFactory.Create(
            TestDefinitionFactory.CreateTownCenter(), player1.Id, new GridPosition(5, 5));
        tc1.IsCompleted = true;
        world.Entities.Add(tc1, player1);

        var tc2 = BuildingFactory.Create(
            TestDefinitionFactory.CreateTownCenter(), player1.Id, new GridPosition(8, 5));
        tc2.IsCompleted = false;
        world.Entities.Add(tc2, player1);

        var tc3 = BuildingFactory.Create(
            TestDefinitionFactory.CreateTownCenter(), player2.Id, new GridPosition(5, 8));
        tc3.IsCompleted = true;
        world.Entities.Add(tc3, player2);

        Assert.Equal(tc1.Id, WorldQueries.FindBuilding(world, player1, "town_center")!.Id);
        Assert.Null(WorldQueries.FindBuilding(world, player1, "house"));
        Assert.Equal(tc3.Id, WorldQueries.FindBuilding(world, player2, "town_center")!.Id);
    }

    [Fact]
    [Trait("Category", "WorldQueries")]
    public void HasBuilding_ShouldMatch_FindBuilding()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var player = world.GetPlayerById(1)!;

        Assert.False(WorldQueries.HasBuilding(world, player, "town_center"));

        var tc = BuildingFactory.Create(
            TestDefinitionFactory.CreateTownCenter(), player.Id, new GridPosition(5, 5));
        tc.IsCompleted = true;
        world.Entities.Add(tc, player);

        Assert.True(WorldQueries.HasBuilding(world, player, "town_center"));

        tc.IsCompleted = false;
        Assert.False(WorldQueries.HasBuilding(world, player, "town_center"));
    }

    [Fact]
    [Trait("Category", "WorldQueries")]
    public void CountBuildings_ShouldCountCompletedAndOwnerFiltered()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var player1 = world.GetPlayerById(1)!;
        var player2 = world.GetPlayerById(2)!;

        var houseDef = TestDefinitionFactory.CreateHouseWithCost();

        var h1 = BuildingFactory.Create(houseDef, player1.Id, new GridPosition(1, 1));
        h1.IsCompleted = true;
        world.Entities.Add(h1, player1);

        var h2 = BuildingFactory.Create(houseDef, player1.Id, new GridPosition(3, 1));
        h2.IsCompleted = false;
        world.Entities.Add(h2, player1);

        var h3 = BuildingFactory.Create(houseDef, player1.Id, new GridPosition(5, 1));
        h3.IsCompleted = true;
        world.Entities.Add(h3, player1);

        var h4 = BuildingFactory.Create(houseDef, player2.Id, new GridPosition(7, 1));
        h4.IsCompleted = true;
        world.Entities.Add(h4, player2);

        Assert.Equal(2, WorldQueries.CountBuildings(world, player1, "house"));
        Assert.Equal(1, WorldQueries.CountBuildings(world, player2, "house"));
    }

    // ------------------------------------------------------------------
    // ResolveSpawnPoint (pure decision) + EnsureSpawnPoint (writer)
    // ------------------------------------------------------------------

    [Fact]
    [Trait("Category", "SpawnPoint")]
    public void ResolveSpawnPoint_RallyPoint_WinsOverExistingPoint()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();

        var building = BuildingFactory.Create(
            TestDefinitionFactory.CreateTownCenter(),
            ownerId: 1,
            position: new GridPosition(5, 5));

        // Town center 3x3 at (5,5) -> center (6,6). Building NOT registered
        // in the world: this test isolates the decision, not occupancy.
        building.Production.SpawnPoint = new GridPosition(1, 1);
        building.Production.RallyPoint = new GridPosition(8, 8);

        var result = WorldQueries.ResolveSpawnPoint(world, building);

        // Center's neighbors are all walkable; the one closest to the rally
        // (8,8) is (7,7) - the rally governs, not the existing point.
        Assert.Equal(new GridPosition(7, 7), result);
        Assert.NotEqual(new GridPosition(1, 1), result);
    }

    [Fact]
    [Trait("Category", "SpawnPoint")]
    public void ResolveSpawnPoint_KeepsExistingPoint_WhenNoRally()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();

        var building = BuildingFactory.Create(
            TestDefinitionFactory.CreateTownCenter(),
            ownerId: 1,
            position: new GridPosition(5, 5));

        var existing = new GridPosition(9, 9);
        building.Production.SpawnPoint = existing;

        var result = WorldQueries.ResolveSpawnPoint(world, building);

        Assert.Equal(existing, result);
    }

    [Fact]
    [Trait("Category", "SpawnPoint")]
    public void ResolveSpawnPoint_FallsBackToAdjacentThenRightTile()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var player = world.GetPlayerById(1)!;

        var building = BuildingFactory.Create(
            TestDefinitionFactory.CreateTownCenter(),
            ownerId: 1,
            position: new GridPosition(5, 5));

        // Registering the 3x3 building (full health + completed -> IsBlocking)
        // blocks every neighbor of its center (6,6): both adjacency lookups
        // fail -> hard fallback (X + Width, Y).
        building.Health.CurrentHealth = building.Health.MaxHealth;
        building.IsCompleted = true;
        world.Entities.Add(building, player);

        Assert.Null(building.Production.RallyPoint);
        Assert.Null(building.Production.SpawnPoint);

        var result = WorldQueries.ResolveSpawnPoint(world, building);

        Assert.Equal(new GridPosition(8, 5), result);

        // The sanctioned writer stores exactly what the decision returned.
        WorldQueries.EnsureSpawnPoint(world, building);
        Assert.Equal(result, building.Production.SpawnPoint);
    }

    // ------------------------------------------------------------------
    // ReadTile — the per-tile presentation read
    // ------------------------------------------------------------------

    [Fact]
    [Trait("Category", "Queries")]
    public void ReadTile_ShouldSplitAliveUnit_FromCorpse()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var player = world.GetPlayerById(1)!;

        var alive = UnitFactory.Create(
            TestDefinitionFactory.CreateVillager(), 1, new GridPosition(2, 2));
        var dead = UnitFactory.Create(
            TestDefinitionFactory.CreateVillager(), 1, new GridPosition(2, 2));

        world.Entities.Add(alive, player);
        world.Entities.Add(dead, player);

        dead.Health.CurrentHealth = dead.Health.MaxHealth;
        dead.Health.TakeDamage(dead.Health.CurrentHealth);
        world.Entities.EnsureSpatialIndex(forceRebuild: true);

        var read = WorldQueries.ReadTile(world, 2, 2);

        // Alive wins the unit slot; the corpse stays reachable for the
        // decay mark instead of vanishing from the view.
        Assert.Same(alive, read.Unit);
        Assert.Same(dead, read.DeadUnit);
    }

    [Fact]
    [Trait("Category", "Queries")]
    public void ReadTile_ShouldExposeUnfinishedBuilding_AcrossFootprint()
    {
        var world = TestWorldFactory.CreateWorldWithTwoPlayers();
        var player = world.GetPlayerById(1)!;

        var building = BuildingFactory.Create(
            TestDefinitionFactory.CreateHouse(), 1, new GridPosition(5, 5));
        building.IsCompleted = false;
        building.Health.CurrentHealth = building.Health.MaxHealth;
        world.Entities.Add(building, player);

        var origin = WorldQueries.ReadTile(world, 5, 5);
        var edge = WorldQueries.ReadTile(world, 6, 5);

        Assert.Same(building, origin.Building);
        Assert.Same(building, edge.Building);

        // The construction site is readable but still walkable.
        Assert.False(WorldQueries.IsTileBlocked(world, 6, 5));
    }

    [Fact]
    [Trait("Category", "Queries")]
    public void ReadTile_ShouldExposeDepletedResource()
    {
        var world = TestWorldFactory.CreateWorld();

        var tree = new Tree(new GridPosition(4, 4)) { Amount = 0 };
        world.Entities.Add(tree);

        var read = WorldQueries.ReadTile(world, 4, 4);

        Assert.Same(tree, read.Resource);
    }

    [Fact]
    [Trait("Category", "Queries")]
    public void ReadTile_ShouldBeEmpty_OnBareTerrain()
    {
        var world = TestWorldFactory.CreateWorld();

        var read = WorldQueries.ReadTile(world, 7, 7);

        Assert.Null(read.Unit);
        Assert.Null(read.DeadUnit);
        Assert.Null(read.Building);
        Assert.Null(read.DeadBuilding);
        Assert.Null(read.Resource);
    }
}
