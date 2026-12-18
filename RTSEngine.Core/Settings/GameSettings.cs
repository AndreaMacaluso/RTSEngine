namespace RTSEngine.Core.Settings;

public sealed class GameSettings
{
    public string MapPath { get; set; } = "";
    public int Width { get; set; } = 40;
    public int Height { get; set; } = 40;
    public int NumPlayers { get; set; } = 2;
    public int PopulationCap { get; set; } = 200;
    public GameSpeed Speed { get; set; } = GameSpeed.Normal;
    public MapVisibility Visibility { get; set; } = MapVisibility.Normal;
    public GameMode Mode { get; set; } = GameMode.RandomMap;
    public VictoryType Victory { get; set; } = VictoryType.Conquest;
    // The single documented pacing knob - lockstep peers
    // must agree on it, so it is match config. Default 10 (was the dead
    // EngineSettings.TickRate = 16; Unity already ran at 10).
    public int TickRate { get; set; } = 10;
    //@ToDo ScoreTarget should be read from trigger definition, not settings
    //public int ScoreTarget { get; set; } = 1000;
}
