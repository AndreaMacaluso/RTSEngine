using RTSEngine.Core.Simulation;
using Xunit;

namespace RTSEngine.Tests.Simulation;

/// <summary>
/// Helper item: host-side fixed-timestep accumulator. The sim only ever
/// advances in whole ticks (determinism); the clamp bounds catch-up after a
/// stall (MaxTicksPerAdvance = 8).
/// </summary>
public class FixedTimestepTests
{
    [Fact]
    [Trait("Category", "Simulation")]
    public void Advance_SubTickTime_ReturnsZero()
    {
        var step = new FixedTimestep(10); // 0.1 s per tick

        Assert.Equal(0, step.Advance(0.05));
    }

    [Fact]
    [Trait("Category", "Simulation")]
    public void Advance_AccumulatesAcrossCalls()
    {
        var step = new FixedTimestep(10);

        // Three 0.4-tick calls = 1.2 ticks total -> exactly 1 tick, the
        // remaining 0.2 stays in the accumulator (no drift). Margin over the
        // 0.1 threshold is 0.02 - robust against double rounding.
        Assert.Equal(0, step.Advance(0.04));
        Assert.Equal(0, step.Advance(0.04));
        Assert.Equal(1, step.Advance(0.04));
    }

    [Fact]
    [Trait("Category", "Simulation")]
    public void Advance_AccumulatesExactly_WithBinaryExactTick()
    {
        // tickRate 8 -> 0.125 s per tick, exact in binary: continuation is
        // asserted without any double-rounding ambiguity (five half-tick
        // calls = 2.5 ticks -> exactly 2 ticks, no drift).
        var step = new FixedTimestep(8);

        Assert.Equal(0, step.Advance(0.0625));
        Assert.Equal(1, step.Advance(0.0625)); // 0.125 exact
        Assert.Equal(0, step.Advance(0.0625));
        Assert.Equal(1, step.Advance(0.0625)); // 0.125 exact again
        Assert.Equal(0, step.Advance(0.0625));
    }

    [Fact]
    [Trait("Category", "Simulation")]
    public void Advance_ClampsBacklog()
    {
        var step = new FixedTimestep(10);

        // 10 s stall -> exactly MaxTicksPerAdvance, backlog dropped.
        Assert.Equal(FixedTimestep.MaxTicksPerAdvance, step.Advance(10.0));
        Assert.Equal(0, step.Advance(0.0));
    }

    [Fact]
    [Trait("Category", "Simulation")]
    public void Advance_NegativeDelta_Throws()
    {
        var step = new FixedTimestep(10);

        Assert.Throws<ArgumentOutOfRangeException>(() => step.Advance(-0.1));
    }

    [Theory]
    [Trait("Category", "Simulation")]
    [InlineData(0)]
    [InlineData(-1)]
    public void TickRateNonPositive_Throws(int tickRate)
        => Assert.Throws<ArgumentOutOfRangeException>(
            () => new FixedTimestep(tickRate));
}
