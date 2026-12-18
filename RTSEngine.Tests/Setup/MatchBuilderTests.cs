using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Players;
using RTSEngine.Core.Setup;
using RTSEngine.Core.Settings;
using RTSEngine.Core.Simulation;
using RTSEngine.Core.Helpers;

namespace RTSEngine.Tests.Setup;

/// <summary>
/// MatchBuilder phase 1 (construction, fail-fast paths, explicit
/// player collection) and phase 2 (runner.ApplyStartingConditions: base,
/// towers, grants). Content root = AppContext.BaseDirectory (Data/ is
/// copied to output).
/// </summary>
public class MatchBuilderTests
{
    /// <summary>Both maps provide spawns for players 1 and 2; the
    /// collection is REQUIRED (no derived path).</summary>
    private static List<PlayerDescriptor> TwoAiPlayers() =>
    [
        new(1, 1, PlayerControllerType.AI, "Player 1"),
        new(2, 2, PlayerControllerType.AI, "Player 2")
    ];

    private static GameSettings RandomMapSettings() => new()
    {
        MapPath = "Data/Maps/map_00.json",
        Mode = GameMode.RandomMap,
        Victory = VictoryType.Conquest,
        NumPlayers = 2
    };

    private static GameSettings WaveSettings() => new()
    {
        MapPath = "Data/Maps/empty_wave.json",
        Mode = GameMode.Wave,
        Victory = VictoryType.Score,
        NumPlayers = 2
    };

    private static MatchBuilder NewBuilder(GameSettings game)
        => new MatchBuilder(game)
            .WithContentRoot(AppContext.BaseDirectory)
            .WithPlayers(TwoAiPlayers());

    // ----- Phase 1: construction ------------------------------------------

    [Fact]
    public void Setup_RandomMap_CreatesWorldPlayersDefinitionsContext()
    {
        var runner = NewBuilder(RandomMapSettings()).Build();
        var context = runner.Context;

        Assert.NotNull(context.World);
        Assert.Equal(2, context.World.Players.Count);
        Assert.NotNull(context.UnitRepository);
        Assert.NotNull(context.BuildingRepository);
        Assert.NotNull(context.PathFinder);
        Assert.NotNull(context.Events);
        // Conquest-only table: the victory file registered at least one trigger.
        Assert.True(context.TriggerHandler.TriggerCount > 0);
    }

    [Fact]
    public void TriggerFiles_WaveScore_ReturnsBoth()
    {
        var files = MatchBuilder.TriggerFiles(WaveSettings());

        Assert.Equal(
            new[]
            {
                "Data/Triggers/CoreTrigger/wave_system.json",
                "Data/Triggers/CoreTrigger/victory_score.json"
            },
            files);
    }

    [Fact]
    public void Setup_EmptyMapPath_Throws()
    {
        // The hand-rolled empty-map branch is gone.
        var game = RandomMapSettings();
        game.MapPath = "";

        Assert.Throws<InvalidOperationException>(
            () => NewBuilder(game).Build());
    }

    [Fact]
    public void Setup_Wave_EmptyJsonMap_Loads()
    {
        var runner = NewBuilder(WaveSettings()).Build();
        var world = runner.Context.World;

        Assert.Equal(2, world.Spawns.Count);
        Assert.Equal(2, world.Players.Count);
    }

    [Fact]
    public void Setup_PlayersCollection_AppliesDescriptors()
    {
        var players = new List<PlayerDescriptor>
        {
            new(1, 3, PlayerControllerType.Human, "Alice"),
            new(2, 5, PlayerControllerType.AI, "Bob")
        };

        var world = NewBuilder(RandomMapSettings())
            .WithPlayers(players) // overrides the TwoAiPlayers() default
            .Build()
            .Context.World;

        var alice = world.GetPlayerById(1)!;
        var bob = world.GetPlayerById(2)!;

        Assert.Equal(PlayerControllerType.Human, alice.Controller);
        Assert.Equal(3, alice.ColorId);
        Assert.Equal("Alice", alice.Name);

        Assert.Equal(PlayerControllerType.AI, bob.Controller);
        Assert.Equal(5, bob.ColorId);
        Assert.Equal("Bob", bob.Name);
    }

    [Fact]
    public void Setup_WithoutPlayers_Throws()
    {
        // No derived-player path - the collection is required,
        // there is no hidden all-AI default.
        Assert.Throws<InvalidOperationException>(
            () => new MatchBuilder(RandomMapSettings())
                .WithContentRoot(AppContext.BaseDirectory)
                .Build());
    }

    [Fact]
    public void Setup_PlayerWithoutSpawn_Throws()
    {
        // Descriptor99 has no spawn point in the map - fail-fast.
        var players = new List<PlayerDescriptor>
        {
            new(1, 1, PlayerControllerType.AI, "One"),
            new(99, 2, PlayerControllerType.AI, "Ghost")
        };

        Assert.Throws<InvalidOperationException>(
            () => NewBuilder(RandomMapSettings())
                .WithPlayers(players)
                .Build());
    }

    [Fact]
    public void Setup_UnknownVictory_Throws()
    {
        var game = RandomMapSettings();
        game.Victory = (VictoryType)999;

        Assert.Throws<ArgumentOutOfRangeException>(
            () => MatchBuilder.TriggerFiles(game));
    }

    [Fact]
    public void Setup_MissingContentRoot_FailsLoudly()
    {
        // No WithContentRoot(...) call: Build must throw (the old
        // DebugClient skipped silently).
        Assert.Throws<InvalidOperationException>(
            () => new MatchBuilder(RandomMapSettings())
                .WithPlayers(TwoAiPlayers())
                .Build());
    }

    // ----- Phase 2: starting conditions (runner.ApplyStartingConditions) --

    [Fact]
    public void ApplyStartingConditions_RandomMap_GrantsBaseAndResources()
    {
        var runner = NewBuilder(RandomMapSettings()).Build();
        runner.ApplyStartingConditions();

        var world = runner.Context.World;

        // One completed TownCenter per player + 3 villagers per player.
        var townCenters = world.Entities.Buildings
            .Where(b => b.Definition.Id == EntityIds.TownCenter)
            .ToList();
        Assert.Equal(2, townCenters.Count);
        Assert.All(townCenters, b => Assert.True(b.IsCompleted));

        var villagers = world.Entities.Units
            .Where(u => u.Definition.Id == EntityIds.Villager)
            .ToList();
        Assert.Equal(6, villagers.Count);

        // Grants: 200/200/100/100 per player.
        foreach (var player in world.Players)
        {
            Assert.Equal(200, player.Economy.Get(ResourceType.Wood));
            Assert.Equal(200, player.Economy.Get(ResourceType.Food));
            Assert.Equal(100, player.Economy.Get(ResourceType.Gold));
            Assert.Equal(100, player.Economy.Get(ResourceType.Stone));

            // Population cap raised by the TownCenter bonus (<= cap).
            Assert.True(player.Population.Capacity > 0);
            Assert.True(
                player.Population.Capacity <= runner.Context.Settings.PopulationCap);
        }
    }

    [Fact]
    public void ApplyStartingConditions_Wave_TowersAndGrants()
    {
        var runner = NewBuilder(WaveSettings()).Build();
        runner.ApplyStartingConditions();

        var world = runner.Context.World;

        // 4 watch towers per side (port of WaveStartingConditions as-is).
        var towers = world.Entities.Buildings
            .Where(b => b.Definition.Id == EntityIds.WatchTower)
            .ToList();
        Assert.Equal(8, towers.Count);
        Assert.All(towers, b => Assert.True(b.IsCompleted));

        // No TownCenter in Wave mode.
        Assert.DoesNotContain(world.Entities.Buildings,
            b => b.Definition.Id == EntityIds.TownCenter);

        // Grants still apply.
        foreach (var player in world.Players)
        {
            Assert.Equal(200, player.Economy.Get(ResourceType.Wood));
            Assert.Equal(200, player.Economy.Get(ResourceType.Food));
            Assert.Equal(100, player.Economy.Get(ResourceType.Gold));
            Assert.Equal(100, player.Economy.Get(ResourceType.Stone));
        }
    }

    [Fact]
    public void ApplyStartingConditions_TownCenter_HasSpawnPoint()
    {
        // Divergence fixed by the port: Unity's copy never set this.
        var runner = NewBuilder(RandomMapSettings()).Build();
        runner.ApplyStartingConditions();

        var townCenters = runner.Context.World.Entities.Buildings
            .Where(b => b.Definition.Id == EntityIds.TownCenter)
            .ToList();

        Assert.NotEmpty(townCenters);
        Assert.All(townCenters, b =>
            Assert.NotNull(b.Production.SpawnPoint));
    }
}
