namespace RTSEngine.Core.Helpers;

/// <summary>
/// Deterministic PRNG (SplitMix64).
///
/// System.Random's *seeded* stream is not stable across runtimes (.NET 6+ vs
/// Mono/netstandard), so every computation that must agree across peers uses
/// this instead - seeded streams would silently diverge between runtimes.
/// Unseeded Random remains acceptable in non-gameplay,
/// non-deterministic code (e.g. cosmetic jitter).
/// </summary>
public sealed class DeterministicRandom
{
    private ulong _state;

    public DeterministicRandom(int seed)
    {
        // Normalize through uint so negative seeds map deterministically.
        _state = (uint)seed;
    }

    /// <summary>
    /// Uniform integer in [minInclusive, maxExclusive) - same contract as
    /// Random.Next(int, int). Modulo bias is negligible for the current
    /// callers (map geometry); revisit if gameplay randomness depends on it.
    /// </summary>
    public int Next(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
            throw new ArgumentOutOfRangeException(
                nameof(maxExclusive), maxExclusive,
                "maxExclusive must be greater than minInclusive.");

        long range = (long)maxExclusive - minInclusive;
        return minInclusive + (int)(NextUInt64() % (ulong)range);
    }

    private ulong NextUInt64()
    {
        _state += 0x9E3779B97F4A7C15UL;
        ulong z = _state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
