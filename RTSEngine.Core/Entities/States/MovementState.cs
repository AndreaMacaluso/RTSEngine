using RTSEngine.Core.Helpers;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Entities.Definitions;

namespace RTSEngine.Core.Entities.States;
public class MovementState
{
    public FixedPoint Speed { get; internal set; }

    public FixedPoint Progress { get; internal set; }

    public GridPosition? Destination { get; internal set; }

    public GridPosition? CurrentStep { get; internal set; }

    internal Queue<GridPosition> PathQueue { get; } = [];

    public int BlockedTicks { get; internal set; } = 0;

    public bool NeedsRepath { get; internal set; }

    public MovementState(UnitDefinition definition)
    {
        Speed = definition.MovementSpeed;
    }
}