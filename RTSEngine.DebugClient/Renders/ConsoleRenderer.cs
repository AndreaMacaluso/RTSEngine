using RTSEngine.Core.Entities;
using RTSEngine.Core.Entities.Resources;
using RTSEngine.Core.Entities.Units;
using RTSEngine.Core.Map;
using RTSEngine.Core.Map.Definitions;
using RTSEngine.Core.Map.Visibility;
using RTSEngine.Core.Settings;
using RTSEngine.Core.State;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Entities.Buildings;
using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Helpers;

namespace RTSEngine.DebugClient.Renders;

public static class ConsoleRenderer
{
    // For now we prefer to see every player in the debug render: leave
    // playerId null (the default) and the fog is ignored, drawing all
    // players' units and buildings. Pass an id to watch the world through
    // that player's fog view instead.
    public static void Render(
        GameWorld world,
        RenderMode mode = RenderMode.Extended,
        int? playerId = null)
    {
        Console.WriteLine();

        var projectilesByTile = BucketProjectiles(world);

        for (int y = 0; y < world.Map.Height; y++)
        {
            for (int x = 0; x < world.Map.Width; x++)
            {
                RenderTile(world, x, y, mode, playerId, projectilesByTile);
            }

            Console.WriteLine();
        }
        RenderPlayerStats(world);
        Console.ResetColor();
    }

    // One pass over the projectile list per frame instead of scanning it
    // for every tile. First projectile on a tile wins, matching the old
    // per-tile search. Projectiles are not in the spatial index, so their
    // tile comes from the deterministic FixedPoint conversion.
    private static Dictionary<GridPosition, Projectile> BucketProjectiles(
        GameWorld world)
    {
        var byTile = new Dictionary<GridPosition, Projectile>();

        foreach (var projectile in world.Projectiles.All)
        {
            if (!projectile.IsActive)
            {
                continue;
            }

            var tile = new GridPosition(
                projectile.X.ToGrid(),
                projectile.Y.ToGrid());

            byTile.TryAdd(tile, projectile);
        }

        return byTile;
    }

    private static void RenderTile(
        GameWorld world,
        int x,
        int y,
        RenderMode mode,
        int? playerId,
        IReadOnlyDictionary<GridPosition, Projectile> projectilesByTile)
    {
        var position = new GridPosition(x, y);
        var visibility = playerId is int viewer
            ? world.Fog.Get(viewer, position)
            : TileVisibility.Visible;

        if (visibility == TileVisibility.Hidden)
        {
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write("░░");
            return;
        }

        // On Explored you see the terrain but not enemy units and not
        // projectiles. Resources stay drawable. dimmed only gates what is
        // drawn; console colors stay the same for visible and explored.
        bool dimmed = visibility == TileVisibility.Explored;

        var tile = world.Map.GetTile(x, y);

        var read = WorldQueries.ReadTile(world, x, y);

        var unit = read.Unit ?? read.DeadUnit;

        if (unit != null && (unit.OwnerId == playerId || !dimmed))
        {
            RenderUnit(world, unit);

            return;
        }

        var building = read.Building ?? read.DeadBuilding;

        if (building != null
            && (building.OwnerId == playerId
                || !dimmed
                || IsRemembered(world, playerId, building)))
        {
            RenderBuilding(world, building, position);

            return;
        }

        if (read.Resource is { } resource)
        {
            RenderResource(resource);

            return;
        }

        var spawn = world.Spawns
            .FirstOrDefault(s => s.X == x && s.Y == y);

        if (spawn != null)
        {
            RenderSpawn(world, spawn);

            return;
        }

        if (projectilesByTile.TryGetValue(position, out var projectile)
            && !dimmed)
        {
            RenderProjectile(projectile);

            return;
        }

        RenderTerrain(tile.TerrainType, mode);
    }

    private static bool IsRemembered(GameWorld world, int? playerId, Building building)
        => playerId is int viewer
            && world.GetPlayerById(viewer)
                ?.IsEnemyBuildingRemembered(building.Id) == true;

    private static void RenderTerrain(
        TileType type,
        RenderMode mode)
    {
        if (mode == RenderMode.Minimal)
        {
            Console.Write("  ");

            return;
        }

        Console.ForegroundColor = GetTileColor(type);

        string symbol = type switch
        {
            TileType.Grass => "██",
            TileType.Water => "██",
            TileType.Mountain => "██",
            TileType.Sand => "██",
            _ => "??"
        };

        Console.Write(symbol);
    }

    private static void RenderUnit(GameWorld world, Unit unit)
    {
        if (unit.IsDead)
        {
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write("x ");
            return;
        }

        Console.ForegroundColor = GetOwnerColor(world, unit.OwnerId);

        string symbol = unit.Definition.Category switch
        {
            EntityCategory.Villager => "● ",
            EntityCategory.Infantry => "▲ ",
            EntityCategory.Ranged => "* ",
            EntityCategory.Cavalry => "♦ ",
            EntityCategory.Siege => "⊕ ",
            _ => "? "
        };

        Console.Write(symbol);
    }

    private static void RenderProjectile(Projectile projectile)
    {
        Console.ForegroundColor = projectile.IsSingleTarget
            ? ConsoleColor.Yellow
            : ConsoleColor.Red;

        Console.Write("· ");
    }

    private static void RenderBuilding(
        GameWorld world,
        Building building,
        GridPosition position)
    {
        Console.ForegroundColor = GetOwnerColor(world, building.OwnerId);

        var symbol = building.IsCompleted
            ? GetBuildingSymbol(building, position)
            : "░░";

        Console.Write(symbol);
    }

    private static string GetBuildingSymbol(
        Building building,
        GridPosition position)
    {
        if (position != building.Position)
        {
            return "▓▓";
        }

        return building.Definition.Id switch
        {
            EntityIds.TownCenter => "TC",
            EntityIds.House => "H ",
            EntityIds.LumberCamp => "LC",
            EntityIds.MineCamp => "MC",
            EntityIds.Mill => "ML",
            EntityIds.Barracks => "BR",
            EntityIds.ArcheryRange => "AR",
            EntityIds.Stable => "SB",
            EntityIds.SiegeWorkshop => "SW",
            EntityIds.WatchTower => "WT",
            _ => "B "
        };
    }

    private static void RenderResource(
        ResourceNode resource)
    {
        Console.ForegroundColor = GetResourceColor(resource);

        Console.Write(GetResourceSymbol(resource));
        Console.Write(" ");
    }

    private static void RenderSpawn(
        GameWorld world,
        SpawnPointDefinition spawn)
    {
        Console.ForegroundColor = GetOwnerColor(world, spawn.PlayerId);

        Console.Write("⌂ ");
    }

    private static ConsoleColor ColorIdToConsole(int colorId) => colorId switch
    {
        1 => ConsoleColor.Blue,
        2 => ConsoleColor.Red,
        3 => ConsoleColor.Yellow,
        4 => ConsoleColor.Green,
        5 => ConsoleColor.Cyan,
        6 => ConsoleColor.Magenta,
        7 => ConsoleColor.White,
        8 => ConsoleColor.Gray,
        _ => ConsoleColor.White
    };

    private static ConsoleColor GetOwnerColor(GameWorld world, int ownerId)
    {
        var player = world.GetPlayerById(ownerId);
        return player is null
            ? ConsoleColor.White
            : ColorIdToConsole(player.ColorId);
    }

    private static ConsoleColor GetTileColor(
        TileType type)
    {
        return type switch
        {
            TileType.Grass => ConsoleColor.Green,

            TileType.Water => ConsoleColor.Blue,

            TileType.Mountain => ConsoleColor.DarkGray,

            TileType.Sand => ConsoleColor.Yellow,

            _ => ConsoleColor.White
        };
    }

    private static ConsoleColor GetResourceColor(
        ResourceNode resource)
    {
        return resource switch
        {
            Tree => ConsoleColor.DarkGreen,

            BerryBush => ConsoleColor.DarkRed,

            GoldMine => ConsoleColor.DarkYellow,

            StoneMine => ConsoleColor.Gray,

            _ => ConsoleColor.White
        };
    }

    private static string GetResourceSymbol(
        ResourceNode resource)
    {
        return resource switch
        {
            Tree => "♣",

            BerryBush => "♣",//"♦",

            GoldMine => "■",

            StoneMine => "■",

            _ => "?"
        };
    }

    public static void RenderPlayerStats(GameWorld world)
    {
        Console.WriteLine();
        Console.WriteLine("=== PLAYERS ===                                                                                           ");

        foreach (var player in world.Players)
        {
            Console.ForegroundColor = GetOwnerColor(world, player.Id);

            var units = world.Entities.Units
                .Where(u => u.OwnerId == player.Id && !u.IsDead)
                .ToList();

            int economic = units.Count(u => !u.Definition.CanAttack);
            int military = units.Count(u => u.Definition.CanAttack);
            int alive = units.Count;
            int dead = world.Entities.Units
                .Count(u => u.OwnerId == player.Id && u.IsDead);
            int idle = units.Count(u => u.CurrentTask == EntityState.Idle);

            Console.WriteLine(
                $"P{player.Id} {player.Name} | " +
                $"Pop {player.Population.Current}/{player.Population.Capacity} | " +
                $"U {alive} D {dead} | " +
                $"I {idle} | " +
                $"W {player.Economy.Get(ResourceType.Wood),-4} " +
                $"F {player.Economy.Get(ResourceType.Food),-4} " +
                $"G {player.Economy.Get(ResourceType.Gold),-4} " +
                $"S {player.Economy.Get(ResourceType.Stone),-4} " +
                $"| {player.Score}pt                                                                                           ");
        }

        Console.ResetColor();
    }
}
