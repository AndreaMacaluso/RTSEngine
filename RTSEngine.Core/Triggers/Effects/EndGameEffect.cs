using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Players;

namespace RTSEngine.Core.Triggers;

// Finalizes winners BEFORE finishing, using Core's own
// rule (mirrors LastWithBuildingsCondition: last player still holding
// buildings), and never overrides an AssignVictoryEffect decision.
// (Internal - effect types are not consumer API.)
internal sealed class EndGameEffect : ITriggerEffect
{
    public void Execute(RuntimeContext context)
    {
        var world = context.World;

        bool victoryAlreadyAssigned = false;
        foreach (var player in world.Players)
        {
            if (player.IsWinner)
            {
                victoryAlreadyAssigned = true;
                break;
            }
        }

        if (!victoryAlreadyAssigned)
        {
            // Conquest (and any mode without AssignVictory): the winner is
            // the last player still holding buildings - the same rule the
            // firing condition (LastWithBuildingsCondition) checked for the
            // single-survivor case, generalized: with 1 survivor it wins,
            // with many the last in iteration order wins (future triggers),
            // with zero nobody wins (draw -> consumers show DEFEAT).
            Player? survivor = null;
            foreach (var player in world.Players)
            {
                if (player.BuildingIds.Count > 0)
                    survivor = player;
            }

            if (survivor is not null)
                survivor.IsWinner = true;
        }

        world.Finish();
    }
}
