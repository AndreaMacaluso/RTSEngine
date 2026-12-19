# Changelog — RTSEngine

Notable changes to the engine repository. Baseline: `main` → engine releases.
Format: [Keep a Changelog](https://keepachangelog.com/). Versioning: SemVer,
strict from `v1.0.0` — breaking changes require a major bump, additive changes
a minor, fixes a patch; everything is logged here. Tier definitions live in
`plans/api/API_STABILITY.md`.

**Version source of truth:** the Unity submodule pin; tags map the pinned
commit to `MAJOR.MINOR.PATCH` (`git describe` inside the submodule reports it).

## [Unreleased] — becomes `v2.0.0`

### Changed

- **Sovereign-simulation sweep** — the simulation is now closed to direct
  mutation: consumers read state, request via commands, react to events, and
  nothing else. The production spawn-point hole is also fixed (below).
- DebugClient input is dead after `GAME OVER` (only Escape quits), the
  console render shows terrain truthfully (`RenderMode.Extended`), and the
  file log sink is disposed on exit.

### Fixed

- **Produced units are never silently lost** — if the spawn tile is fully
  blocked, production now holds the task (reservation released, retry next
  tick) instead of dropping the paid unit. The stale `//@ToDo` describing
  this hole is gone.

### Breaking

Migration notes: `plans/api/API_STABILITY.md` §8 (sovereign sweep row).

- **All remaining public writers on the read surface are `internal`:**
  economy (`EconomyState.Add/Spend`, `EconomyActions.TryPay/Refund`),
  world (`GameWorld.Finish/AdvanceTick/AddPlayer`, `EventBus.Publish/Flush`,
  `RuntimeEntities` Add/Remove/`GenerateEntityId`/`MarkSpatialDirty`,
  `TileMap.SetTile` + `Tile` setters, `FogOfWar.Reveal`,
  `WorldQueries.EnsureSpawnPoint`), entities (`Entity.Position/CurrentTask`,
  `TakeDamage` family, `ResourceNode.Gather` + setters), state containers
  (`MovementState`/`CombatState`/`GatherState`/`BuildState`/
  `ProductionState`/`ProductionTask`/`PopulationState` setters and mutators),
  players (`Player.Name`), `PopulationActions` mutators,
  `ProjectileState` mutators. Reads and `Pause`/`Resume`/`Subscribe`/
  `Unsubscribe`/`CommandIssuer`/`EconomyActions.Grant` stay public.
- **`IHittable` and `DamageCalculator` are `internal`** (Core-only combat
  plumbing).
- Grants are `EconomyActions.Grant` only; setup is `MatchBuilder` only.

## [1.0.0] - 2026-12-19

### Added

- **`EngineInfo.Version`** — runtime-readable engine version (compile-time
  constant in Core), mirrored by the root `VERSION` file; both bump in the
  same commit the release tag points at. Versioning scheme: SemVer, strict
  from `v1.0.0`.
- **`CommandIssuer` / `CommandIssueResult`** — sanctioned entry for
  player-issued commands: stamps the player id, deep-copies unit lists,
  validates through `CommandSystem.ValidateCommand`, enqueues, and returns a
  synchronous accept/reject result (`CommandRejectReason`).
- **`EventType.MatchEnded` + `MatchResults` / `PlayerResult`** — end-of-match
  signal (fires exactly once, same tick as `Finish()`; payload = winner ids,
  `""` = draw) and the typed standings view (`MatchResults.Capture(world)` →
  winners, score-ordered standings, `IsDraw`).
- **`EconomyActions.Grant`** (two overloads, ≤ 0 ignored) — sanctioned
  resource grants; `StartingConditions` migrated off direct `Economy.Add`.
- **`WorldQueries.ReadTile` + `TileRead`** — the per-tile read for
  renderers/pickers: alive entity plus the presentation-only leftovers
  (corpses, construction footprints, depleted nodes) in one O(1) lookup.
- **`SpatialIndex` presentation getters** — `GetDeadUnitsAt`,
  `GetDeadBuildingAt`, `GetUnfinishedBuildingAt`, `GetDepletedResourceAt`
  (read-only; never block movement, placement or gameplay).
- **`FixedPoint.ToGrid()`** — deterministic floor conversion to tile
  coordinates (inverse of `FromGrid`); replaces hand-rolled `.Raw / 1000`.
- Command serialization contract (`CommandSerializer`, closed 6-tag envelope,
  round-trip tested — the seed of the versioned wire format).
- Deterministic Core PRNG (`DeterministicRandom`, SplitMix64, golden vector).
- `MatchBuilder` setup entry point (`WithContentRoot/WithEngine/WithPlayers`
  → `Build()` → `ApplyStartingConditions()`), `PlayerDescriptor`,
  `StartingConditions`.
- `FixedTimestep` host helper; DebugClient M/S/G command keys and explicit
  `WithPlayers` bootstrap.

### Changed

- **Production cycle rework** — pay-on-process (atomic payment at
  `QueueUnit`; validation checks id existence + affordability),
  reserve-on-production-start with STALL on full population; both reservation
  leaks fixed (building destroyed mid-production / spawn failure).
- `CommandSystem.ValidateCommand` is now **public** — single source of truth
  shared by the issuer and the queue.
- `ResolveSpawnPoint` is a pure query; `EnsureSpawnPoint` only persists a
  caller-computed point.
- `TickRate` moved `EngineSettings` → `GameSettings` (default 10).
- Remembered enemy buildings are now a read-only view
  (`IReadOnlyCollection<int>` + `Player.IsEnemyBuildingRemembered`).
- DebugClient `SimulationHost.Run`/`HandleInput` take the runtime context
  explicitly (DebugClient-local, no Core impact).

### Breaking

Migration notes: `plans/api/API_STABILITY.md` §8.

- **30+ types demoted to `internal`** — external .NET consumers lose access;
  the Unity bridge (source-compiled) and tests (`InternalsVisibleTo`) are
  unaffected.
- **`Player.Color` (`ConsoleColor`) removed → `Player.ColorId`** (`int`, 1-8,
  ctor-validated; snapshot carries `ColorId`) — consumers map id → palette.
- **Setter writes encapsulated behind Core** — `Player.Controller`/`Score`,
  `HealthComponent.CurrentHealth`, `Building.IsCompleted`/
  `ConstructionProgress` are `internal set`.
- **`Player.RememberedEnemyBuildingIds`** is `IReadOnlyCollection<int>`, not
  a mutable set.
- **Map output for existing seeds changed** (deterministic PRNG) — regenerate
  saved maps; no code change.
- **`SimulationBootstrap`-style setup replaced by `MatchBuilder`**; empty
  `MapPath` now throws; `WithPlayers(PlayerDescriptor[])` is required.
