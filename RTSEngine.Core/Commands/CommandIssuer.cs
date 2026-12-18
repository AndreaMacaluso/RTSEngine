using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Systems;

namespace RTSEngine.Core.Commands;

/// <summary>
/// Consumer-facing entry point that turns player intent into queued
/// commands. One instance per local player: the issuer stamps the
/// player id on every command, so callers never touch the required
/// fields of the six command types and cannot issue orders as someone
/// else's player by accident.
///
/// Each method builds the command, validates it with the exact rules
/// the simulation applies at processing time (same
/// <see cref="CommandSystem.ValidateCommand"/>, no second policy), and
/// only enqueues on success - the caller gets an immediate
/// <see cref="CommandIssueResult"/> instead of discovering the
/// rejection one tick later through the CommandRejected event. The
/// event still fires for commands whose state changed between issue
/// and processing; this pre-check does not replace it.
/// </summary>
public sealed class CommandIssuer
{
    private readonly RuntimeContext _context;
    private readonly int _playerId;

    /// <param name="context">Runtime context of the match to issue into.</param>
    /// <param name="playerId">Player the commands are issued for (ownership is validated per command).</param>
    public CommandIssuer(RuntimeContext context, int playerId)
    {
        _context = context;
        _playerId = playerId;
    }

    /// <summary>Player these commands are issued for.</summary>
    public int PlayerId => _playerId;

    public CommandIssueResult Move(
        IReadOnlyList<int> unitIds,
        GridPosition target,
        FormationType formation = FormationType.None)
    {
        return Issue(new MoveCommand
        {
            UnitIds = Copy(unitIds),
            PlayerId = _playerId,
            Target = target,
            Formation = formation
        });
    }

    public CommandIssueResult Attack(
        IReadOnlyList<int> unitIds,
        AttackMode mode,
        int? targetEntityId = null,
        GridPosition? targetPosition = null,
        FormationType formation = FormationType.None)
    {
        return Issue(new AttackCommand
        {
            UnitIds = Copy(unitIds),
            PlayerId = _playerId,
            Mode = mode,
            TargetEntityId = targetEntityId,
            TargetPosition = targetPosition,
            Formation = formation
        });
    }

    public CommandIssueResult Gather(
        IReadOnlyList<int> unitIds,
        int resourceId)
    {
        return Issue(new GatherCommand
        {
            UnitIds = Copy(unitIds),
            PlayerId = _playerId,
            ResourceId = resourceId
        });
    }

    public CommandIssueResult Build(
        IReadOnlyList<int> unitIds,
        int buildingId)
    {
        return Issue(new BuildCommand
        {
            UnitIds = Copy(unitIds),
            PlayerId = _playerId,
            BuildingId = buildingId
        });
    }

    public CommandIssueResult Stop(IReadOnlyList<int> unitIds)
    {
        return Issue(new StopCommand
        {
            UnitIds = Copy(unitIds),
            PlayerId = _playerId
        });
    }

    public CommandIssueResult QueueUnit(int buildingId, string productId)
    {
        return Issue(new ProductionCommand
        {
            PlayerId = _playerId,
            BuildingId = buildingId,
            Action = ProductionActionType.QueueUnit,
            ProductId = productId
        });
    }

    public CommandIssueResult SetSpawnPoint(
        int buildingId,
        GridPosition target)
    {
        return Issue(new ProductionCommand
        {
            PlayerId = _playerId,
            BuildingId = buildingId,
            Action = ProductionActionType.SetSpawnPoint,
            Target = target
        });
    }

    public CommandIssueResult SetRallyPoint(
        int buildingId,
        GridPosition target)
    {
        return Issue(new ProductionCommand
        {
            PlayerId = _playerId,
            BuildingId = buildingId,
            Action = ProductionActionType.SetRallyPoint,
            Target = target
        });
    }

    /// <summary>
    /// Validate-then-enqueue: the same validation the simulation runs
    /// at dequeue time, so a command accepted here is accepted for the
    /// same reasons there (modulo state changes in between, which are
    /// reported through the CommandRejected event).
    /// </summary>
    private CommandIssueResult Issue(ICommand command)
    {
        if (!CommandSystem.ValidateCommand(command, _context, out var reason))
        {
            return CommandIssueResult.Rejected(reason);
        }

        _context.CommandQueue.Enqueue(command);
        return CommandIssueResult.Ok();
    }

    // Commands outlive the call (they sit in the queue until the next
    // tick), so the caller's list must not be able to change under them
    // - always a fresh copy, even when the caller already owns a List.
    private static List<int> Copy(IReadOnlyList<int> unitIds)
    {
        return new List<int>(unitIds);
    }
}
