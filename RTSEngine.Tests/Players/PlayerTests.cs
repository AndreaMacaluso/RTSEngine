using RTSEngine.Core.Players;
using Xunit;

namespace RTSEngine.Tests.Players;

/// <summary>ColorId is the only color surface on Player - Core owns
/// the 1-8 id space, consumers own the palettes.</summary>
public class PlayerTests
{
    [Theory]
    [Trait("Category", "Players")]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(-1)]
    public void Player_InvalidColorId_Throws(int colorId)
        => Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Player(1, "P1", colorId, PlayerControllerType.AI));

    [Theory]
    [Trait("Category", "Players")]
    [InlineData(1)]
    [InlineData(8)]
    public void Player_ValidColorId_IsStored(int colorId)
    {
        var player = new Player(1, "P1", colorId, PlayerControllerType.AI);

        Assert.Equal(colorId, player.ColorId);
    }
}
