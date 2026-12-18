using RTSEngine.Core.Settings;

namespace RTSEngine.DebugClient;

public static class MatchPresets
{
    public static GameSettings RandomMapConquest => new()
    {
        MapPath = "Data/Maps/map_00.json",
        Mode = GameMode.RandomMap,
        Victory = VictoryType.Conquest,
        NumPlayers = 2
    };

    // Wave now loads a real (empty) map JSON - the
    // hand-rolled MapPath == "" branch was removed. Width/Height moved to
    // the map file (Data/Maps/empty_wave.json).
    public static GameSettings WaveBattle => new()
    {
        MapPath = "Data/Maps/empty_wave.json",
        Mode = GameMode.Wave,
        Victory = VictoryType.Score,
        NumPlayers = 2
    };
}
