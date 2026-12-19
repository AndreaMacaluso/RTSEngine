using RTSEngine.Core.Helpers;

namespace RTSEngine.Tests.Helpers;

public class FixedPointTests
{
    [Fact]
    [Trait("Category", "Helpers")]
    public void ToGrid_ShouldRoundTrip_FromGrid()
    {
        for (int tile = -5; tile <= 20; tile++)
        {
            Assert.Equal(tile, FixedPoint.FromGrid(tile).ToGrid());
        }
    }

    [Theory]
    [Trait("Category", "Helpers")]
    [InlineData(5000, 5)]    // exactly on the boundary
    [InlineData(5999, 5)]    // just below the next boundary
    [InlineData(4999, 4)]    // just below this boundary
    [InlineData(0, 0)]
    public void ToGrid_ShouldFloor_AtTileBoundary(int raw, int expected)
    {
        Assert.Equal(expected, new FixedPoint(raw).ToGrid());
    }

    [Theory]
    [Trait("Category", "Helpers")]
    [InlineData(-1, -1)]
    [InlineData(-999, -1)]
    [InlineData(-1000, -1)]
    [InlineData(-1001, -2)]
    public void ToGrid_ShouldFloor_ForNegativeValues(int raw, int expected)
    {
        // Truncation toward zero would map -1 and -1001 to 0 and -1.
        Assert.Equal(expected, new FixedPoint(raw).ToGrid());
    }
}
