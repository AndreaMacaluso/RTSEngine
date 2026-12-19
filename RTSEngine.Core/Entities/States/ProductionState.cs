using RTSEngine.Core.Map.Runtime;
namespace RTSEngine.Core.Entities.States;

public sealed class ProductionState
{
    private readonly Queue<ProductionTask> _queue = new();
    public GridPosition? SpawnPoint { get; internal set; }
    public GridPosition? RallyPoint { get; internal set; }

    public bool IsProducing => Current != null;
    public ProductionTask? Current =>
        _queue.Count > 0
        ? _queue.Peek()
        : null;

    internal void Add(ProductionTask task)
    {
        _queue.Enqueue(task);
    }

    internal void RemoveCurrent()
    {
        if(_queue.Count > 0)
            _queue.Dequeue();
    }
}