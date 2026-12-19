# RTSEngine — Consumer API Reference

**Audience:** anyone embedding the engine (Unity bridge, DebugClient, tests).
**Scope:** the public surface as it exists today, with pseudo request/response
examples for every call a consumer actually makes.
**Not covered:** the deferred items listed in [§9](#9-api-status--shipped-vs-to-add).

Everything below lives in `RTSEngine.Core` unless stated otherwise. All types
mentioned are `public` — that is the supported contract (see `plans/api/API_STABILITY.md`).

---

## 0. The shape of a session

```
MatchBuilder ──Build()──► SimulationRunner ──Tick()/Step()──► world advances
                                │                                  │
                                ├── ApplyStartingConditions()      │
                                ├── Context (RuntimeContext)       ├── events flush
                                └── CommandIssuer (consumer side)  └── state readable
```

One rule drives everything: **consumers read state and issue intents; Core
owns transitions.** The only sanctioned writers outside Core are the setup
actions in §7.

**Engine version:** `EngineInfo.Version` — a compile-time constant readable at
runtime by any consumer (log banners, debug UI, future network handshake). It
mirrors the root `VERSION` file: both change in the same commit, and the
release tag points at that commit.

---

## 1. Bootstrap — build a match

### Request

```csharp
var runner = new MatchBuilder(gameSettings)          // required
    .WithContentRoot(baseDirectory)                  // required: where Data/ lives
    .WithEngine(engineSettings)                      // optional, Core defaults if omitted
    .WithPlayers(                                    // required: no derived players
    [
        new PlayerDescriptor(1, 1, PlayerControllerType.Human, "Alice"),
        new PlayerDescriptor(2, 2, PlayerControllerType.AI,    "Bob"),
    ])
    .Build();                                        // → SimulationRunner
```

### Response

```csharp
runner.Context          // RuntimeContext: World, CommandQueue, Events,
                        // Settings, Engine, repositories, PathFinder
runner.ApplyStartingConditions();   // mutates world: starting units/buildings/resources
```

### Failure modes (fail-fast, `InvalidOperationException` with instructions)

| Mistake | Message |
|---|---|
| no `WithContentRoot` | `content root not set - call WithContentRoot(...)` |
| no `WithPlayers` | `players not set - call WithPlayers(...)` |
| empty `MapPath` | map loader throws (empty-map branch is gone) |
| missing map/trigger file | loader throws with the path it tried |

### Settings

```csharp
// GameSettings — the match
MapPath, Width, Height, NumPlayers, PopulationCap,
Speed (Normal=1, Fast=2, VeryFast=4),   // delta multiplier, not ticks/s
Visibility (Normal | Explored | AllVisible),
Mode (RandomMap | Wave), Victory (Conquest | Score),
TickRate = 10                            // ticks per second, base

// EngineSettings — the runtime
DebugMode = false, DecayTicks = 5, MaxUnitsPerCommand = 256
```

`MatchBuilder.TriggerFiles(settings)` (static) returns the trigger files for a
mode — the mapping lives in Core, consumers never hand-resolve it.

---

## 2. The loop — advance time

### Request

```csharp
// whole-tick pacing from wall clock
var step = new FixedTimestep(context.Settings.TickRate);
int ticks = step.Advance(elapsedSeconds * (double)context.Settings.Speed);

for (int i = 0; i < ticks; i++)
    runner.Tick();        // one full simulation tick

// or single-step (pause/debug)
runner.Step();
```

### Response

- `step.Advance` returns **whole ticks only**, clamped at
  `FixedTimestep.MaxTicksPerAdvance = 8` (a stall can never cause a death spiral).
- After each `Tick()`: systems run in order, then **all pending events are
  flushed to subscribers**, then the tick counter advances.

### World lifecycle

```csharp
world.State      // Running | Paused | Finished
world.Pause(); world.Resume();
world.CurrentTick
```

Pause/resume is the one lifecycle exception to the "no direct mutation" rule:
there is no pause command, and this is the official API for it. `Finish()` and
`AdvanceTick()` are engine-internal — a match ends through its end conditions,
never by consumer hand.

---

## 3. Commands — turn input into orders ★ new

`CommandIssuer` is the single entry point for player intent. One instance per
local player; it stamps the player id on every command, validates with the
exact rules the simulation applies at processing time, and only enqueues on
success.

### Request

```csharp
var issuer = new CommandIssuer(context, playerId: 1);

CommandIssueResult r = issuer.Move(
    unitIds: selection,               // your selection, as ids
    target:  new GridPosition(12, 7),
    formation: FormationType.None);   // optional: Line | Box | Staggered
```

### Response — synchronous, same tick

```csharp
r.Accepted == true    →  the command is in the queue; processed next tick
r.Accepted == false   →  r.Reason says why; nothing was enqueued:
    CommandRejectReason.Empty              // no units selected
    CommandRejectReason.TooManyUnits       // > EngineSettings.MaxUnitsPerCommand
    CommandRejectReason.NotOwner           // a unit isn't yours
    CommandRejectReason.MissingTarget      // no target for that command/mode
    CommandRejectReason.InsufficientResources  // QueueUnit, at issue time
    CommandRejectReason.UnknownCommand
```

### All methods

| Call | Notes |
|---|---|
| `Move(unitIds, target, formation = None)` | |
| `Attack(unitIds, mode, targetEntityId?, targetPosition?, formation?)` | `AttackMode`: `Entity`, `Guard`, `AttackMove`, `Ground`; the matching target is **required** per mode or → `MissingTarget` |
| `Gather(unitIds, resourceId)` | `ResourceId <= 0` → `MissingTarget` |
| `Build(unitIds, buildingId)` | `BuildingId <= 0` → `MissingTarget` |
| `Stop(unitIds)` | |
| `QueueUnit(buildingId, productId)` | product must exist in the repo **and** be affordable → else `MissingTarget` / `InsufficientResources` |
| `SetSpawnPoint(buildingId, target)` | target required |
| `SetRallyPoint(buildingId, target)` | target required |

### Response — asynchronous, at dequeue (the authority)

State can change between issue and processing (resources spent in the
meantime). The tick-time check still runs and, if it now fails, publishes:

```csharp
GameEvent {
    Type    = EventType.CommandRejected,
    Payload = "InsufficientResources:ProductionCommand",   // "Reason:CommandType"
    Tick    = world.CurrentTick
}
```

**The two channels do not overlap:** the sync result is the pre-check (fast UI
feedback), the event is the authority (what actually happened). A consumer
that only wants "did my click stick?" reads the result; a consumer that wants
to audit every rejection subscribes to the event.

---

## 4. Events — react to what happened

### Request

```csharp
context.Events.Subscribe(e =>
{
    if (e.Type == EventType.UnitDied)
        ShowCasualty(e.EntityId, e.Position);
});
```

### Response

Events are **delivered at the end of the tick**, in publish order, inline —
never mid-system, never on another thread.

| `EventType` | meaning | key fields |
|---|---|---|
| `UnitDied` / `UnitRemoved` | unit killed / cleaned up | `EntityId`, `Position` |
| `UnitSpawned` | unit entered the world | `EntityId`, `OwnerId` |
| `BuildingDied` / `BuildingRemoved` | building destroyed / cleaned up | `EntityId`, `OwnerId` |
| `ConstructionCompleted` | a building finished | `EntityId`, `OwnerId` |
| `DamageDealt` | a hit landed | `EntityId`, `OwnerId` |
| `CommandRejected` | a queued command failed validation at processing | `Payload = "Reason:CommandType"` |
| `MatchEnded` | the match finished (fires once, same tick as `Finish()`) | `Payload = "1,2"` winner ids, `""` = draw |

`GameEvent` = `{ int Tick, EventType Type, int EntityId, int OwnerId,
GridPosition Position, string? Payload }`.

### Match results

On `MatchEnded` (or any time after `world.State == Finished`), capture the
typed standings:

```csharp
var results = MatchResults.Capture(world);
results.Tick          // tick at which the match ended
results.Winners       // [1]  — empty list = draw
results.IsDraw        // true when nobody won
results.Standings     // per player: Id, Name, Score, IsWinner
                      // ordered by score desc, ties keep player order
```

`MatchResults` is a snapshot: later world changes do not alter a captured
instance. The `MatchEnded` signal fires exactly once — the publisher guards
the `→ Finished` transition, so a looping trigger or a manual `Step()` after
the end cannot repeat it.

**Subscriber contract (determinism):** observe only — never mutate the world,
never throw. Callbacks run in subscribe order within the flushing tick, so the
same ticks replay to the same callbacks. `Unsubscribe`/`Subscribe` during a
dispatch take effect at the next flush.

---

## 5. Reading state — render and query

### 5.0 The per-tile read recipe (renderers, pickers, minimap)

One O(1) call per tile — never scan `world.Entities` inside a tile loop
(that is O(width × height × entities) per frame):

```csharp
var read = WorldQueries.ReadTile(world, x, y);
read.Unit          // alive unit (topmost on the tile)
read.DeadUnit      // corpse in decay — draw it, it never blocks
read.Building      // completed, or under construction (whole footprint)
read.DeadBuilding  // ruined corpse — presentation only
read.Resource      // includes depleted nodes
```

This is *the* read path for anything tile-oriented: fog first
(`view.IsVisible(pos)`, §5.3), then `ReadTile`, then terrain. The
presentation slots (dead, unfinished, depleted) are read-only views —
nothing in them blocks movement or gameplay.

Projectiles are **not** spatially indexed (they live in
`world.Projectiles` with `FixedPoint` positions): if you draw tile-by-tile,
bucket them once per frame with `FixedPoint.ToGrid()` (§6).

Simulation systems keep using `Spatial.Get*At` directly (§5.2) — those
only ever return alive, non-depleted entities.

### 5.1 Direct reads (hot path)

```csharp
world.Entities.Units / .Buildings / .Resources     // IReadOnlyList<>
world.Entities.GetUnitById(id)                     // Unit? (null if gone)
world.Entities.GetBuildingById(id) / GetResourceById(id)
world.Entities.GetUnits(player) / GetBuildings(player)
world.Players / world.GetPlayerById(id) / world.Spawns / world.Map
world.ViewFor(playerId)                            // → PlayerView, §5.3
```

Per-entity:

```csharp
unit.OwnerId, unit.Position, unit.CurrentTask, unit.IsDead
unit.Definition      // static data: Id, Name, MaxHealth, CanGather/CanBuild/CanAttack…
unit.Health          // CurrentHealth / MaxHealth
unit.Movement        // Destination, CurrentStep, Speed, Progress (PathQueue is engine-internal)
unit.Gather, unit.Build, unit.Combat

building.IsCompleted, building.ConstructionProgress, building.Production
building.Production.SpawnPoint / .RallyPoint / .IsProducing / .Current
```

`Entity.Id` is `internal set` — ids are Core's; consumers can read but not
forge them.

### 5.2 Spatial — per-tile lookups (use these, not scans)

```csharp
var spatial = world.Entities.Spatial;
spatial.GetUnitsAt(x, y)      // IReadOnlyList<Unit>
spatial.GetBuildingAt(x, y)   // Building?
spatial.GetResourceAt(x, y)   // ResourceNode?
spatial.HasEntityAt(x, y) / IsBuildingAt(x, y)
// presentation-only (dead / unfinished / depleted): GetDeadUnitsAt,
// GetDeadBuildingAt, GetUnfinishedBuildingAt, GetDepletedResourceAt
```

Need corpses, construction footprints or depleted nodes in one call?
→ `WorldQueries.ReadTile` (§5.0).

### 5.3 Fog of war — what a player may see

```csharp
var view = world.ViewFor(playerId);
view.Units / view.Buildings / view.Resources   // already visibility-filtered
view.IsVisible(pos) / view.IsSeen(pos) / view.At(pos)   // TileVisibility
```

`FogQueries` for question-shaped reads:

```csharp
FogQueries.IsVisible(world, scope, pos)
FogQueries.GetVisibleEnemies(world, scope)
FogQueries.FindNearestEnemyEntity(world, scope)   // (Entity, OwnerId)?
FogQueries.FindClosestVisibleResource(world, scope)
FogQueries.HasEnemies(world, scope)
```

### 5.4 Helper queries — the question shapes

```csharp
// WorldQueries — world-level
WorldQueries.ReadTile(world, x, y)              // → TileRead: the per-tile render/pick view (§5.0)
WorldQueries.IsInsideBounds(world, x, y)
WorldQueries.IsTileBlocked(world, x, y)          // terrain + resources + buildings + blockers
WorldQueries.DistanceSquared(a, b) / ChebyshevDistance(a, b)
WorldQueries.FindBuilding(world, player, "town_center") / HasBuilding(...)
WorldQueries.FindClosestDeposit(world, player, pos, resourceType)
WorldQueries.FindBuildPosition(world, player, definition)   // placement hint
WorldQueries.ResolveSpawnPoint(world, building)   // pure decision, writes nothing
WorldQueries.EnsureSpawnPoint(world, building)    // engine-internal (composition root / production only)

// UnitQueries — player-level counts and filters
UnitQueries.CountUnits(world, player, "villager")
UnitQueries.CountGatherers(world, player, ResourceType.Wood)
UnitQueries.FindIdleVillagers(world, player)
UnitQueries.FindIdleMilitary(world, player)
UnitQueries.FindDeadUnits(world)

// BuildingQueries — tile geometry
BuildingQueries.OccupiesTile(building, pos)
BuildingQueries.GetOccupiedTiles(...) / GetAdjacentTiles(...) / GetCenterTile(...)
```

### 5.5 Snapshot — coarse capture for tools

```csharp
var snap = GameSnapshot.Capture(world);   // { Tick, State, Units[], Buildings[], … }
string wire = snap.Serialize();           // JSON
GameSnapshot? back = GameSnapshot.Deserialize(wire);
```

Intended for debugging/telemetry, not for per-frame rendering.

---

## 6. FixedPoint — the deterministic number

Positions and speeds are `FixedPoint` (1/1000 units, integer math → identical
on .NET and Mono).

```csharp
fp.Raw                 // underlying int (×1000) — avoid in consumer code
fp.ToFloat()           // for display/physics
fp.ToGrid()            // tile this value falls into (floor) — inverse of FromGrid
FixedPoint.FromFloat(f) / FixedPoint.FromGrid(tileCoord)
FixedPoint.Zero / One / Half
// int↔FixedPoint converts implicitly; float needs an explicit cast
```

`ToGrid()` floors instead of truncating, so a value just below a tile
boundary — and negative values — map to the tile they actually sit in.
Use it instead of hand-rolling `.Raw / 1000`.

---

## 7. Setup-time actions — the sanctioned writers

These are the only places a consumer may mutate gameplay state, and they are
**setup-time** (before the first tick) unless noted.

```csharp
// population
PopulationActions.CanAddPopulation(player, amount)
PopulationActions.TryReservePopulation / CompleteReservedPopulation / ReleaseReservedPopulation
// AddPopulation / IncreaseCap / DecreaseCap: engine-internal (spawn/despawn/setup only)

// economy
EconomyActions.CanAfford(player, costs)      // bool
EconomyActions.Grant(player, costs)          // give resources (setup, bonuses) — the sanctioned grant path
EconomyActions.Grant(player, type, amount)   // single-resource overload; <= 0 ignored
// TryPay / Refund are engine-internal: commands and systems pay inside
// the simulation; consumers only ever Grant.

// entities at setup
BuildingFactory.Create(definition, ownerId, position)
BuildingFactory.CreateCompleted(definition, ownerId, position)   // starting bases
UnitFactory.Create(definition, ownerId, position)
world.Entities.Add(unit, player) / Add(building, player) / Add(resource)
```

`StartingConditions` (Core/Setup) is the reference implementation: starting
units, completed town centers, spawn points, starting resources.

⚠️ Gameplay-time transitions (construction finishing, training a unit,
gathering a tick) go through `ConstructionActions` / `ProductionActions` /
`GatherActions` — those are normally driven *by* Core systems; call them only
if you are writing your own system.

---

## 8. Minimal end-to-end example

```csharp
// --- setup ----------------------------------------------------------
var runner = new MatchBuilder(new GameSettings { MapPath = "Data/Maps/map_00.json" })
    .WithContentRoot(baseDirectory)
    .WithPlayers([ new PlayerDescriptor(1, 1, PlayerControllerType.Human, "P1"),
                   new PlayerDescriptor(2, 2, PlayerControllerType.AI,    "P2") ])
    .Build();

var context = runner.Context;
var world   = context.World;
var issuer  = new CommandIssuer(context, playerId: 1);

context.Events.Subscribe(e =>
{
    Debug.Log($"{e.Type} @ tick {e.Tick} {e.Payload}");

    if (e.Type == EventType.MatchEnded)
    {
        var results = MatchResults.Capture(world);
        ShowGameOverScreen(results);        // winners, standings, draw
    }
});

runner.ApplyStartingConditions();

// --- loop -----------------------------------------------------------
var clock = new FixedTimestep(context.Settings.TickRate);
while (running)
{
    foreach (var _ in Enumerable.Range(0, clock.Advance(DeltaTime())))
        runner.Tick();                        // events flush inside here

    // input → command
    if (ClickedMove)
    {
        var result = issuer.Move(SelectionIds(), ClickTile());
        if (!result.Accepted)
            ShowTooltip(result.Reason);       // immediate, same frame
    }

    // render from state
    foreach (var u in world.ViewFor(1).Units)
        Draw(u.Position, u.Health.CurrentHealth);
}
```

---

## 9. API status — shipped vs to add

| API | Status |
|---|---|
| `CommandIssuer` + `CommandIssueResult` — issue & sync result | ✅ shipped |
| `EventType.MatchEnded` + `MatchResults.Capture` — end-of-match signal/results | ✅ shipped |
| `EconomyActions.Grant` — sanctioned resource grants | ✅ shipped |
| `WorldQueries.ReadTile` / `TileRead` + `SpatialIndex` presentation getters | ✅ shipped |
| `FixedPoint.ToGrid` — deterministic FixedPoint → tile | ✅ shipped |
| `EngineInfo.Version` — runtime-readable engine version (`VERSION` file + tag) | ✅ shipped |
| Winner flag on `GameSnapshot` players | ➕ optional — `MatchResults` is the canonical read today |
| Cancel / refund a production order | ⏳ deferred by decision (`ProductionActionType` = `QueueUnit`, `SetSpawnPoint`, `SetRallyPoint`) |
| Versioned wire format on commands (`"v"` field) | ⏳ deferred — `CommandSerializer` (JSON `{"type","payload"}`, 6-tag registry) exists and is test-covered; versioning comes with the transport work |
| Network transport / server-authoritative loop | ⏳ deferred — post-`v1.0.0` phase |
| Building placement overlapping a construction site | ⏳ deferred — the read path sees the full footprint today (`GetUnfinishedBuildingAt`), placement still allows the overlap |
| Cancel a construction in progress | ⚠️ API exists (`BuildingPlacementActions.RemoveFoundation` + `EconomyActions.Refund`) but has **no caller** — no command or consumer can trigger it yet |
| Input → command with real selection semantics | consumer-side: Core takes ids; selection UI is the consumer's (see `CommandIssuer`) |

Not available yet — do not re-invent them silently; track them here.

---

*Generated from the live source tree; verify signatures against the code when
in doubt. This file is documentation-only and intentionally uncommitted; the
planning docs live in `plans/` (git-ignored), the roadmap in `Docs/api/`.*
