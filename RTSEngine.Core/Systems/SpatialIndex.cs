using RTSEngine.Core.Entities;
using RTSEngine.Core.Entities.Buildings;
using RTSEngine.Core.Entities.Resources;
using RTSEngine.Core.Entities.Units;
using RTSEngine.Core.Helpers;
using RTSEngine.Core.Map.Runtime;

namespace RTSEngine.Core.Systems;

/// <summary>
/// Derived spatial lookup index for entities.
///
/// This is NOT a source of truth — it is rebuilt each tick from RuntimeEntities.
/// Use this for spatial queries (e.g. "what is at tile (x, y)?").
/// For iteration, use RuntimeEntities.Units/Buildings/Resources instead.
///
/// Two families of getters:
///   - Alive lookups (GetUnitsAt/GetBuildingAt/GetResourceAt/IsBuildingAt):
///     what the simulation systems act on — never dead, never depleted.
///   - Presentation lookups (GetDead*/GetUnfinished*/GetDepleted*): what a
///     renderer or picker draws. Read-only, never add to _blockedTiles, so
///     corpses, construction sites and depleted nodes stay walkable.
///
/// Coherence:
///   - Rebuilt via RuntimeEntities.EnsureSpatialIndex().
///   - Mark dirty via RuntimeEntities.MarkSpatialDirty() after position changes.
/// </summary>
public class SpatialIndex
{
    private readonly Dictionary<GridPosition, List<Unit>> _units = new();
    private readonly Dictionary<GridPosition, Building> _buildings = new();
    private readonly Dictionary<GridPosition, ResourceNode> _resources = new();
    private readonly HashSet<GridPosition> _blockedTiles = new();

    // Presentation-only data: same rebuild pass, separate buckets so the
    // alive getters above keep their exact semantics.
    private readonly Dictionary<GridPosition, List<Unit>> _deadUnits = new();
    private readonly Dictionary<GridPosition, Building> _deadBuildings = new();
    private readonly Dictionary<GridPosition, Building> _unfinishedBuildings = new();
    private readonly Dictionary<GridPosition, ResourceNode> _depletedResources = new();

    public void Rebuild(
        ICollection<Unit> units,
        ICollection<Building> buildings,
        ICollection<ResourceNode> resources)
    {
        _units.Clear();
        _buildings.Clear();
        _resources.Clear();
        _blockedTiles.Clear();
        _deadUnits.Clear();
        _deadBuildings.Clear();
        _unfinishedBuildings.Clear();
        _depletedResources.Clear();

        foreach (var unit in units)
        {
            if (unit.IsDead)
            {
                AddToTileList(_deadUnits, unit.Position, unit);
                continue;
            }

            AddToTileList(_units, unit.Position, unit);
        }

        foreach (var building in buildings)
        {
            if (building.IsDead)
            {
                foreach (var tile in BuildingQueries.GetOccupiedTiles(building))
                {
                    _deadBuildings[tile] = building;
                }

                continue;
            }

            if (building.IsBlocking)
            {
                foreach (var tile in BuildingQueries.GetOccupiedTiles(building))
                {
                    _blockedTiles.Add(tile);
                    _buildings[tile] = building;
                }
            }
            else
            {
                _buildings[building.Position] = building;

                // Unfinished buildings do not block, but a renderer still
                // draws them across their whole footprint.
                foreach (var tile in BuildingQueries.GetOccupiedTiles(building))
                {
                    _unfinishedBuildings[tile] = building;
                }
            }
        }

        foreach (var resource in resources)
        {
            if (resource.IsDepleted)
            {
                _depletedResources[resource.Position] = resource;
            }
            else
            {
                _resources[resource.Position] = resource;
            }
        }
    }

    private static void AddToTileList(
        Dictionary<GridPosition, List<Unit>> map,
        GridPosition position,
        Unit unit)
    {
        if (!map.TryGetValue(position, out var list))
        {
            list = [];
            map[position] = list;
        }

        list.Add(unit);
    }

    public IReadOnlyList<Unit> GetUnitsAt(int x, int y)
    {
        var pos = new GridPosition(x, y);
        return _units.TryGetValue(pos, out var list) ? list : [];
    }

    public Building? GetBuildingAt(int x, int y)
    {
        return _buildings.GetValueOrDefault(new GridPosition(x, y));
    }

    public ResourceNode? GetResourceAt(int x, int y)
    {
        return _resources.GetValueOrDefault(new GridPosition(x, y));
    }

    public bool HasEntityAt(int x, int y)
    {
        var pos = new GridPosition(x, y);
        return _units.ContainsKey(pos) || _buildings.ContainsKey(pos) || _resources.ContainsKey(pos);
    }

    public bool IsBuildingAt(int x, int y)
    {
        return _blockedTiles.Contains(new GridPosition(x, y));
    }

    // --- Presentation lookups (renderers, pickers) ---
    // Same O(1) shape as the getters above, but for the entities the
    // simulation deliberately ignores: corpses, construction-site
    // footprints and depleted nodes. Never feed these to gameplay logic.

    public IReadOnlyList<Unit> GetDeadUnitsAt(int x, int y)
    {
        var pos = new GridPosition(x, y);
        return _deadUnits.TryGetValue(pos, out var list) ? list : [];
    }

    public Building? GetDeadBuildingAt(int x, int y)
    {
        return _deadBuildings.GetValueOrDefault(new GridPosition(x, y));
    }

    public Building? GetUnfinishedBuildingAt(int x, int y)
    {
        return _unfinishedBuildings.GetValueOrDefault(new GridPosition(x, y));
    }

    public ResourceNode? GetDepletedResourceAt(int x, int y)
    {
        return _depletedResources.GetValueOrDefault(new GridPosition(x, y));
    }
}
