using RTSEngine.Core.Players.States;
namespace RTSEngine.Core.Players;

public sealed class Player
{
    public int Id { get; }
    public string Name { get; internal set; } = "";
    /// <summary>Palette slot 1-8. Core owns the id space only; each consumer
    /// owns the actual palette (console colors, Unity colors, ...).</summary>
    public int ColorId { get; }
    // Setters internal (getters stay public) - Core's ScoreSystem is the
    // only writer; no consumer (DebugClient/Unity) assigns these.
    public PlayerControllerType Controller { get; internal set; }
    public int Score { get; internal set; } = 0;
    public bool IsWinner { get; internal set; }
    public EconomyState Economy { get; }
    public PopulationState Population { get; }
    internal PlayerAIState AI { get; }

    private readonly List<int> _unitIds = [];
    private readonly List<int> _buildingIds = [];

    public IReadOnlyList<int> UnitIds => _unitIds;
    public IReadOnlyList<int> BuildingIds => _buildingIds;

    private readonly HashSet<int> _rememberedEnemyBuildingIds = [];

    /// <summary>
    /// Enemy buildings seen at least once: they stay known after the tile
    /// falls back behind the fog.
    ///
    /// Read-only view; mutation goes through the internal mutators below so only
    /// the simulation can change it. The save iterates it sorted by id, so the set
    /// order never enters the computation and two clients cannot diverge on it.
    ///
    /// Type note: IReadOnlyCollection, NOT IReadOnlySet - IReadOnlySet does
    /// not exist on netstandard2.1, which is what the Unity bridge compiles
    /// Core against (a binding API constraint for Core).
    /// </summary>
    public IReadOnlyCollection<int> RememberedEnemyBuildingIds
        => _rememberedEnemyBuildingIds;

    /// <summary>
    /// Point query for fog checks ("was this building ever seen?") - the
    /// read-side counterpart of the internal mutators. Public because renderers
    /// outside Core (DebugClient) need it and are not covered by
    /// InternalsVisibleTo.
    /// </summary>
    public bool IsEnemyBuildingRemembered(int id)
        => _rememberedEnemyBuildingIds.Contains(id);

    internal void RememberEnemyBuilding(int id)
        => _rememberedEnemyBuildingIds.Add(id);

    internal void ForgetEnemyBuilding(int id)
        => _rememberedEnemyBuildingIds.Remove(id);

    public Player(
        int id,
        string name,
        int colorId,
        PlayerControllerType controller)
    {
        if (colorId is < 1 or > 8)
            throw new ArgumentOutOfRangeException(
                nameof(colorId), colorId, "ColorId must be in 1-8.");

        Id = id;
        Name = name;
        ColorId = colorId;
        Controller = controller;

        Economy = new EconomyState();
        Population = new PopulationState();
        AI = new PlayerAIState();
    }

    internal void AddUnit(int unitId) => _unitIds.Add(unitId);
    internal void RemoveUnit(int unitId) => _unitIds.Remove(unitId);
    internal void AddBuilding(int buildingId) => _buildingIds.Add(buildingId);
    internal void RemoveBuilding(int buildingId) => _buildingIds.Remove(buildingId);
}
