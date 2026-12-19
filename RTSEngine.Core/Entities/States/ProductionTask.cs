namespace RTSEngine.Core.Entities.States;

public sealed class ProductionTask
{
    public string ProductId { get; }
    public int RemainingTicks { get; private set; }

    // True while this task holds one population reservation
    // (taken when production starts, converted on spawn,
    //  released on spawn failure or building destruction).
    public bool PopulationReserved { get; internal set; }

    public ProductionTask(
        string productId,
        int productionTime)
    {
        ProductId = productId;
        RemainingTicks = productionTime;
    }
    internal void Tick()
    {
        RemainingTicks--;
    }
    public bool Completed =>
        RemainingTicks <= 0;
}