namespace RTSEngine.Core.Players.States;
public sealed class PopulationState
{
    public int Current {get; internal set;}
    public int Capacity {get; internal set;}
    public int Reserved { get; internal set; }
}
