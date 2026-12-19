using RTSEngine.Core.Map.Runtime;
namespace RTSEngine.Core.Entities.Resources;
public abstract class ResourceNode : Entity
{
    public int Amount { get; internal set; }

    public ResourceType ResourceType { get; internal set; }

    public bool IsDepleted => Amount <= 0;

    public override bool IsBlocking => !IsDepleted;

    protected ResourceNode(
        GridPosition position,
        int amount,
        ResourceType resourceType)
    {
        Position = position;
        Amount = amount;
        ResourceType = resourceType;
    }

    internal void Gather(int amount)
    {
        Amount -= amount;

        if (Amount < 0)
        {
            Amount = 0;
        }
    }
}
