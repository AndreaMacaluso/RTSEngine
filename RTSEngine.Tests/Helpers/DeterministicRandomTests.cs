using RTSEngine.Core.Helpers;
using Xunit;

namespace RTSEngine.Tests.Helpers;

/// <summary>SplitMix64 pinned against accidental algorithm swaps -
/// the golden vector IS the contract (cross-runtime determinism).</summary>
public class DeterministicRandomTests
{
    [Fact]
    [Trait("Category", "Determinism")]
    public void SameSeed_ProducesSameSequence()
    {
        var a = new DeterministicRandom(48291);
        var b = new DeterministicRandom(48291);

        for (int i = 0; i < 100; i++)
            Assert.Equal(a.Next(0, 1000), b.Next(0, 1000));
    }

    [Fact]
    [Trait("Category", "Determinism")]
    public void DifferentSeeds_ProduceDifferentSequences()
    {
        var a = new DeterministicRandom(1);
        var b = new DeterministicRandom(2);

        bool anyDifferent = false;
        for (int i = 0; i < 100 && !anyDifferent; i++)
            anyDifferent = a.Next(0, 1000) != b.Next(0, 1000);

        Assert.True(anyDifferent, "seed 1 and seed 2 produced identical sequences");
    }

    [Fact]
    [Trait("Category", "Determinism")]
    public void Next_RespectsBounds()
    {
        var random = new DeterministicRandom(7);

        for (int i = 0; i < 1000; i++)
        {
            int value = random.Next(10, 20);
            Assert.InRange(value, 10, 19);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => random.Next(5, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.Next(5, 4));
    }

    [Fact]
    [Trait("Category", "Determinism")]
    public void KnownVector_IsStable()
    {
        var random = new DeterministicRandom(0);

        // Golden vector: first 8 outputs of Next(0, int.MaxValue) for seed 0.
        // FROZEN - do not regenerate: an accidental algorithm swap is exactly
        // what this test exists to catch (cross-runtime determinism).
        int[] expected =
        [
            1063198245, 2125112010, 227671936, 1667494720,
            136021872, 471195908, 2018142301, 1411305908
        ];

        for (int i = 0; i < expected.Length; i++)
            Assert.Equal(expected[i], random.Next(0, int.MaxValue));
    }
}
