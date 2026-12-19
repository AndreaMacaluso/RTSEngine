using System.Collections.Generic;
using RTSEngine.Core.Entities.Buildings;
using RTSEngine.Core.Entities.Definitions;
using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Entities.States;
using RTSEngine.Core.Entities.Units;
using RTSEngine.Core.Commands;
using RTSEngine.Core.Diagnostics;
using RTSEngine.Core.Events;
using RTSEngine.Core.Helpers;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Players;
using RTSEngine.Core.State;
using RTSEngine.Core.Systems;
namespace RTSEngine.Core.Actions;

public static class ProductionActions
{
    public static void ProduceOneTick(
        RuntimeContext context,
        Building building)
    {
        var task = building.Production.Current;

        if (task == null)
        {
            return;
        }

        if (!task.PopulationReserved)
        {
            var owner = context.World.GetPlayerById(building.OwnerId);

            if (owner == null
                || !PopulationActions.TryReservePopulation(owner, 1))
            {
                // Stall: no population space - the task does not tick
                // until a slot frees up (the cycle's pay-on-process contract).
                return;
            }

            task.PopulationReserved = true;
        }

        task.Tick();

        if (!task.Completed)
        {
            return;
        }

        if (!SpawnUnit(
            context,
            building,
            task))
        {
            // Spawn tile unavailable (fully blocked): hold the task -
            // production retries next tick instead of silently dropping
            // the paid unit. The population reservation was released, so
            // the slot returns to the pool while we wait.
            DebugSession.Log.Warning(
                "Production held: no free spawn tile",
                [
                    ("BuildingId", building.Id),
                    ("ProductId", task.ProductId)
                ]);
            return;
        }

        building.Production.RemoveCurrent();
    }

    // Returns true when the task is settled (unit spawned, or permanently
    // abandoned with the reservation released); false when the task must be
    // held for a retry.
    private static bool SpawnUnit(
        RuntimeContext context,
        Building building,
        ProductionTask task)
    {
        var definition =
            context.UnitRepository.Get(task.ProductId);

        WorldQueries.EnsureSpawnPoint(context.World, building);

        var spawnPosition = building.Production.SpawnPoint;

        if (spawnPosition is null)
        {
            ReleaseTaskPopulation(context, building, task);
            return false;
        }

        var world = context.World;
        var position = spawnPosition.Value;

        if (WorldQueries.IsTileBlocked(world, position.X, position.Y))
        {
            var fallback = WorldQueries.FindAdjacentWalkableTile(
                world,
                position);

            if (fallback is GridPosition freeTile)
            {
                position = freeTile;
            }
            else
            {
                ReleaseTaskPopulation(context, building, task);
                return false;
            }
        }
        
        Unit unit = UnitFactory.Create(
            definition,
            building.OwnerId,
            position);

        var unitPlayer = world.GetPlayerById(building.OwnerId) as Player;
        if (unitPlayer is null)
        {
            // The unit never entered the world: give the population slot
            // back and drop the task (an ownerless building never spawns).
            ReleaseTaskPopulation(context, building, task);
            return true;
        }

        world.Entities.Add(unit, unitPlayer);

        context.Events.Publish(new GameEvent
        {
            Tick = world.CurrentTick,
            Type = EventType.UnitSpawned,
            EntityId = unit.Id,
            OwnerId = building.OwnerId,
            Position = unit.Position
        });

        DebugSession.Log.Debug(
            "UnitSpawned",
            [
                ("UnitId", unit.Id),
                ("UnitType", definition.Id),
                ("PlayerId", building.OwnerId),
                ("Position", position)
            ]);

        if (building.Production.RallyPoint.HasValue)
        {
            var rallyPoint = building.Production.RallyPoint.Value;
            unit.CurrentTask = EntityState.Moving;
            CommandSystem.AssignMoveTarget(unit, rallyPoint, context);
        }

        CompleteUnitSpawned(context, building, task);
        return true;
    }

    private static bool TrainUnit(
    RuntimeContext context,
    Building building,
    UnitDefinition unitDefinition)
    {
        context.CommandQueue.Enqueue(
            new ProductionCommand
            {
                PlayerId = building.OwnerId,
                BuildingId = building.Id,
                Action = ProductionActionType.QueueUnit,
                ProductId = unitDefinition.Id
            });

        return true;
    }

    // TryTrainUnit is the only entry point for unit production.
    // Do not call TrainUnit directly — all production must go through TryTrainUnit
    // to ensure costs are validated before queuing.
    //
    // Click-time contract: validate-and-enqueue. Payment happens later,
    // atomically, in CommandSystem.HandleQueueUnit; population is reserved when
    // production starts. Affordability subtracts the costs of
    // production commands still waiting in the command queue, so rapid clicks
    // can never queue more units than the player can pay for.
    public static bool TryTrainUnit(
    RuntimeContext context,
    Building building,
    string unitId)
    {
        if (!context.UnitRepository.Exists(unitId)) { return false; }
        if (!building.Definition.Produces.Contains(unitId)) { return false; }

        var unitDefinition = context.UnitRepository.Get(unitId);
        var player = context.World.GetPlayerById(building.OwnerId);
        if (player == null) { return false; }

        var pending = CollectPendingProductionCosts(context, player.Id);

        foreach (var cost in unitDefinition.Costs)
        {
            var committed = pending.GetValueOrDefault(cost.Type);

            if (player.Economy.Get(cost.Type) - committed < cost.Amount)
            {
                return false;
            }
        }

        return TrainUnit(context, building, unitDefinition);
    }

    // Costs of every QueueUnit command for this player still waiting in the
    // command queue (they will pay when they are processed).
    private static Dictionary<ResourceType, int> CollectPendingProductionCosts(
        RuntimeContext context,
        int playerId)
    {
        var pending = new Dictionary<ResourceType, int>();

        foreach (var queued in context.CommandQueue.Pending)
        {
            if (queued is not ProductionCommand command
                || command.Action != ProductionActionType.QueueUnit
                || command.PlayerId != playerId
                || string.IsNullOrEmpty(command.ProductId)
                || !context.UnitRepository.Exists(command.ProductId))
            {
                continue;
            }

            foreach (var cost in context.UnitRepository.Get(command.ProductId).Costs)
            {
                pending[cost.Type] = pending.GetValueOrDefault(cost.Type) + cost.Amount;
            }
        }

        return pending;
    }

    private static void CompleteUnitSpawned(
        RuntimeContext context,
        Building building,
        ProductionTask task)
    {
        if (!task.PopulationReserved)
        {
            return;
        }

        var player = context.World.GetPlayerById(building.OwnerId);
        if (player == null) { return; }

        PopulationActions.CompleteReservedPopulation(player, 1);
        task.PopulationReserved = false;
    }

    // Give a held reservation back without converting it - spawn-failure
    // paths and the owner-player-null path (no unit is produced there).
    private static void ReleaseTaskPopulation(
        RuntimeContext context,
        Building building,
        ProductionTask task)
    {
        if (!task.PopulationReserved)
        {
            return;
        }

        var player = context.World.GetPlayerById(building.OwnerId);
        if (player == null) { return; }

        PopulationActions.ReleaseReservedPopulation(player, 1);
        task.PopulationReserved = false;
    }
}