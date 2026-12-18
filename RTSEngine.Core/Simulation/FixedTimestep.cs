namespace RTSEngine.Core.Simulation;

/// <summary>
/// Host-side pacing: turns wall-clock deltas into whole simulation ticks at
/// GameSettings.TickRate ticks per second (it used to live on
/// EngineSettings). The simulation itself never sees fractional time -
/// determinism requires whole-tick steps only.
/// </summary>
public sealed class FixedTimestep
{
    /// <summary>Safety valve: never run more than this many ticks in one
    /// Advance, so a long stall cannot cause an unbounded catch-up spiral.</summary>
    public const int MaxTicksPerAdvance = 8;

    private readonly double _tickSeconds;
    private double _accumulator;

    public FixedTimestep(int tickRate)
    {
        if (tickRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(tickRate));

        _tickSeconds = 1.0 / tickRate;
    }

    /// <summary>Add elapsed time; return how many whole ticks to run now
    /// (0 is the normal case). Excess time beyond the clamp is dropped so
    /// the game slows down instead of spiralling.</summary>
    public int Advance(double deltaSeconds)
    {
        if (deltaSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds));

        _accumulator += deltaSeconds;

        int ticks = 0;
        while (_accumulator >= _tickSeconds && ticks < MaxTicksPerAdvance)
        {
            _accumulator -= _tickSeconds;
            ticks++;
        }

        if (ticks == MaxTicksPerAdvance)
            _accumulator = 0.0;   // stalled long: drop the backlog

        return ticks;
    }
}
