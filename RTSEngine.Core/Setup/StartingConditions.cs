using RTSEngine.Core.Actions;
using RTSEngine.Core.Entities.Buildings;
using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Entities.Units;
using RTSEngine.Core.Helpers;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Players;
using RTSEngine.Core.Settings;
using RTSEngine.Core.State;

namespace RTSEngine.Core.Setup;

/// <summary>
/// Phase 2 of match setup - world mutation after the consumer subscribed its
/// events: grants economy, spawns the starting base, dispatches on
/// <see cref="GameSettings.Mode"/>. Absorbs DebugClient's
/// ScenarioBuilder/RandomMapStartingConditions/WaveStartingConditions/
/// EntitySpawner and Unity's StartingConditions.cs - the three
/// duplicated copies collapse here.
/// </summary>
public static class StartingConditions
{
    /// <summary>Wave mode: watch towers per side at fixed X (3 / 36) and
    /// fixed Y positions, then grants. Pre-existing asymmetry kept: towers
    /// get no population cap and no spawn point (they produce nothing).</summary>
    private static readonly int[] TowerYPositions = [5, 15, 25, 35];

    public static void Create(RuntimeContext context)
    {
        foreach (var player in context.World.Players)
        {
            var spawn = context.World.Spawns
                .First(s => s.PlayerId == player.Id);

            switch (context.Settings.Mode)
            {
                case GameMode.Wave:
                    SpawnTowers(
                        context,
                        player.Id,
                        new GridPosition(spawn.X, spawn.Y));
                    break;

                case GameMode.RandomMap:
                default:
                    CreateStartingBase(
                        context,
                        player.Id,
                        new GridPosition(spawn.X, spawn.Y));
                    break;
            }

            GrantStartingResources(player);
        }
    }

    private static void CreateStartingBase(
        RuntimeContext context,
        int ownerId,
        GridPosition spawnCorner)
    {
        var definition = context.BuildingRepository.Get(EntityIds.TownCenter);
        var halfW = definition.Width / 2;
        var halfH = definition.Height / 2;
        var center = new GridPosition(
            spawnCorner.X + halfW,
            spawnCorner.Y + halfH);

        var townCenter = SpawnTownCenter(context, ownerId, center);

        // The sanctioned spawn-point writer (replaces the hand-rolled
        // FindAdjacentWalkableTile copy that lived in EntitySpawner).
        WorldQueries.EnsureSpawnPoint(context.World, townCenter);

        SpawnVillager(
            context,
            ownerId,
            new GridPosition(center.X + 4, center.Y));

        SpawnVillager(
            context,
            ownerId,
            new GridPosition(center.X - 4, center.Y));

        SpawnVillager(
            context,
            ownerId,
            new GridPosition(center.X, center.Y + 4));
    }

    private static void SpawnTowers(
        RuntimeContext context,
        int ownerId,
        GridPosition spawnCenter)
    {
        bool isLeftSide = spawnCenter.X < context.World.Map.Width / 2;
        int towerX = isLeftSide ? 3 : 36;

        foreach (var y in TowerYPositions)
        {
            SpawnWatchTower(context, ownerId, new GridPosition(towerX, y));
        }
    }

    private static Unit SpawnVillager(
        RuntimeContext context,
        int ownerId,
        GridPosition position)
    {
        var definition = context.UnitRepository.Get(EntityIds.Villager);

        var unit = UnitFactory.Create(definition, ownerId, position);

        var player = GetPlayer(context, ownerId);
        context.World.Entities.Add(unit, player);

        PopulationActions.AddPopulation(player, 1);

        return unit;
    }

    private static Building SpawnTownCenter(
        RuntimeContext context,
        int ownerId,
        GridPosition position)
    {
        var definition = context.BuildingRepository.Get(EntityIds.TownCenter);

        // Setup-only completed building.
        var building = BuildingFactory.CreateCompleted(
            definition, ownerId, position);

        var player = GetPlayer(context, ownerId);
        context.World.Entities.Add(building, player);

        PopulationActions.IncreaseCap(
            player, definition.PopulationBonus, context.Settings.PopulationCap);

        return building;
    }

    private static void SpawnWatchTower(
        RuntimeContext context,
        int ownerId,
        GridPosition position)
    {
        var definition = context.BuildingRepository.Get(EntityIds.WatchTower);

        // Wave towers: no cap, no spawn point - ported as-is (asymmetry kept).
        var building = BuildingFactory.CreateCompleted(
            definition, ownerId, position);

        var player = GetPlayer(context, ownerId);
        context.World.Entities.Add(building, player);
    }

    private static Player GetPlayer(RuntimeContext context, int ownerId)
        => context.World.GetPlayerById(ownerId)
            ?? throw new InvalidOperationException(
                $"Cannot spawn starting entities for unknown player {ownerId}.");

    private static void GrantStartingResources(Player player)
    {
        EconomyActions.Grant(player, ResourceType.Wood, 200);
        EconomyActions.Grant(player, ResourceType.Food, 200);
        EconomyActions.Grant(player, ResourceType.Gold, 100);
        EconomyActions.Grant(player, ResourceType.Stone, 100);
    }
}
