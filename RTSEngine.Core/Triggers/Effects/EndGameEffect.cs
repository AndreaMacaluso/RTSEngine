using RTSEngine.Core.Entities.Runtime;
using RTSEngine.Core.Events;
using RTSEngine.Core.Players;
using RTSEngine.Core.State;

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

        // Transition guard: Step() does not check world state, so a
        // looping trigger (or a manual Step after the match ended) can
        // run this again - the signal must fire exactly once, on the
        // Running/Paused -> Finished edge only.
        bool alreadyFinished = world.State == WorldState.Finished;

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

        // Signal before the state flips: published within this tick's
        // flush (the runner flushes at end of Step, before the tick
        // counter advances), so subscribers see it in the same tick the
        // match ended - and Tick() early-returns afterwards, so this is
        // the last chance to deliver it. Payload = winner ids, "" = draw;
        // the typed shape is MatchResults.Capture(world).
        if (!alreadyFinished)
        {
            context.Events.Publish(new GameEvent
            {
                Tick = world.CurrentTick,
                Type = EventType.MatchEnded,
                Payload = string.Join(",", world.Players
                    .Where(p => p.IsWinner)
                    .Select(p => p.Id))
            });
        }

        world.Finish();
    }
}
