using RTSEngine.Core.Map.Runtime;

namespace RTSEngine.Core.Entities.States;

public class BuildState
{
    public int? BuildingId { get; internal set; }

    public BuildPhase Phase { get; internal set; }

    public bool IsBuilding => Phase != BuildPhase.None;

    public BuildState()
    {
        Phase = BuildPhase.None;
    }
}