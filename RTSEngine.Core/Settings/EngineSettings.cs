namespace RTSEngine.Core.Settings;

public sealed class EngineSettings
{
    // TickRate moved to GameSettings - lockstep peers agree on match
    // config, so pacing lives there; read by the fixed-timestep host helper
    // from context.Settings.TickRate, default 10.
    public int DecayTicks { get; init; } = 5;
    public bool DebugMode { get; init; } = false;
    public int MaxUnitsPerCommand { get; init; } = 256;
}
