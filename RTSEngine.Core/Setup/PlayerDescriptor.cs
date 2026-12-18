using RTSEngine.Core.Players;

namespace RTSEngine.Core.Setup;

/// <summary>
/// Configuration-only description of one player: no
/// runtime state, so a fresh unattached instance is guaranteed by
/// construction - unlike <see cref="Player"/>, a descriptor cannot carry
/// pre-filled Economy/Score into the match. Serializable: this is the
/// shape an MP server would send to its clients (id, color, controller,
/// name; civilization/team to come).
/// </summary>
/// <param name="Id">Must match a spawn point in the map (fail-fast).</param>
/// <param name="ColorId">Palette slot 1-8 (<see cref="Player"/> ctor validates).</param>
/// <param name="Controller">Human or AI.</param>
/// <param name="Name">Display name.</param>
public sealed record PlayerDescriptor(
    int Id,
    int ColorId,
    PlayerControllerType Controller,
    string Name);
