using RTSEngine.Core.Commands;
using RTSEngine.Core.Entities.Resources;
using RTSEngine.Core.Entities.Units;

namespace RTSEngine.Core.AI.Actions;

internal static class GatherAIActions
{
    public static void AssignGatherTask(
        ICommandQueue commandQueue,
        Unit villager,
        ResourceNode resource)
    {
        commandQueue.Enqueue(new GatherCommand
        {
            UnitIds = [villager.Id],
            PlayerId = villager.OwnerId,
            ResourceId = resource.Id
        });
    }
}