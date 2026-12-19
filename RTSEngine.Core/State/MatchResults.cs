using RTSEngine.Core.Players;

namespace RTSEngine.Core.State;

/// <summary>
/// Final standings of a finished match, captured from the world:
/// winner ids, per-player results ordered by score (highest first,
/// ties keep player order so the same world always yields the same
/// standings). Snapshot data only - mutating the world afterwards
/// does not change an already captured instance.
/// Read it from a MatchEnded subscriber, or any time after
/// <see cref="GameWorld.State"/> becomes Finished (polling path).
/// </summary>
public sealed record MatchResults
{
    /// <summary>Tick at which the match ended.</summary>
    public int Tick { get; init; }

    /// <summary>Winning player ids; empty means a draw (nobody won).</summary>
    public IReadOnlyList<int> Winners { get; init; } = [];

    /// <summary>Per-player results, ordered by score descending.</summary>
    public IReadOnlyList<PlayerResult> Standings { get; init; } = [];

    /// <summary>True when no player holds the victory (zero survivors case).</summary>
    public bool IsDraw => Winners.Count == 0;

    public static MatchResults Capture(GameWorld world)
    {
        var standings = world.Players
            .Select(p => new PlayerResult(
                p.Id,
                p.Name,
                p.Score,
                p.IsWinner))
            .OrderByDescending(r => r.Score)
            .ToList();

        return new MatchResults
        {
            Tick = world.CurrentTick,
            Winners = world.Players
                .Where(p => p.IsWinner)
                .Select(p => p.Id)
                .ToList(),
            Standings = standings
        };
    }
}

/// <summary>One player's final line in the standings.</summary>
/// <param name="Id">Player id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Score">Final score.</param>
/// <param name="IsWinner">Whether this player won the match.</param>
public sealed record PlayerResult(
    int Id,
    string Name,
    int Score,
    bool IsWinner);
