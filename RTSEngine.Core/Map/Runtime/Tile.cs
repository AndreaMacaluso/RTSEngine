namespace RTSEngine.Core.Map.Runtime;
public class Tile
{
    public TileType TerrainType { get; internal set; }

    public ResourceType? ResourceType { get; internal set; }
}