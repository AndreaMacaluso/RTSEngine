using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Entities.Definitions;

namespace RTSEngine.Core.Entities.States;
public class GatherState
{
    public int CurrentLoad { get; internal set; }

    public int Capacity { get; internal set; }

    public int? TargetResourceId { get; internal set; }

    public ResourceType? CarriedResource { get; internal set; }
    public GatherPhase Phase { get; internal set; }
    public GridPosition? DepositPosition { get; internal set; }
    public int WaitingForDepositTicks { get; internal set; }
    public bool IsFull => CurrentLoad >= Capacity;

    public bool IsEmpty => CurrentLoad == 0;

    public int RemainingCapacity => Capacity - CurrentLoad; 
    public GatherState(UnitDefinition definition)
    {
        Capacity = definition.GatherCapacity;
    }

    internal int AddLoad(int amount)
    {
        int collected = 0;
        if(!IsFull)
        {
               collected = Math.Min(amount, RemainingCapacity);

               CurrentLoad += collected;

               return collected;
        }
        return collected;
    }

    //this reset only the inventory not the resource type(needed to redirect the villager)
    internal void ClearInventory()
    {
        CurrentLoad = 0;
        WaitingForDepositTicks = 0;
    }
}