using RTSEngine.Core.Entities.Buildings;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Entities.Definitions;

namespace RTSEngine.Core.Entities.Runtime;
public static class BuildingFactory
{
    public static Building Create(
        BuildingDefinition definition,
        int ownerId,
        GridPosition position)
    {
        return new Building(
            ownerId,
            position,
            definition);
    }

    /// <summary>
    /// Setup-only: a building that starts the match already finished (starting
    /// bases, scenarios). Gameplay completion goes through
    /// ConstructionActions.CompleteConstruction, which also grants population
    /// cap and the spawn point - callers of this method must do likewise when
    /// the building provides those (see StartingConditions).
    /// </summary>
    public static Building CreateCompleted(
        BuildingDefinition definition, int ownerId, GridPosition position)
    {
        var building = Create(definition, ownerId, position);
        // Health BEFORE completion: Building.IsDead => IsCompleted &&
        // Health.IsDead, and fresh entities start at CurrentHealth = 0 -
        // the "completed ⇒ alive" invariant must never dip in between.
        building.Health.CurrentHealth = building.Health.MaxHealth;
        building.IsCompleted = true;
        return building;
    }
}