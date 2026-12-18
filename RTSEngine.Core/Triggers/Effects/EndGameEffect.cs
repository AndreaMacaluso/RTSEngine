using RTSEngine.Core.Entities.Runtime;

namespace RTSEngine.Core.Triggers;

internal sealed class EndGameEffect : ITriggerEffect
{
    public void Execute(RuntimeContext context)
    {
        context.World.Finish();
    }
}
