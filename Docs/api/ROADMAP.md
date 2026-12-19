# RTSEngine — Public API Stabilization Roadmap

Derived from the audit (`PUBLIC_API_AUDIT.md`) and the P0 decisions taken in review.
**Goal:** declare the public API stable and tag **`v1.0.0`** (decided 2026-12-19, superseding the earlier `v0.1.0` plan), migrating both consumers fully onto it. SemVer is strict from the tag — breaking changes need a major bump and must be changelog'd — the *intent* is freeze: treat the frozen set as stable, break only with cause.

**Multiplayer stance (decided):** the engine must stay on a path to authoritative-server multiplayer (central server = source of truth, clients on other machines) without rework. Determinism is preserved in every phase (FixedPoint, command channel, seeded Core-owned PRNG), and Phase 5 declares the post-release multiplayer work explicitly.

**Definition of done (API stable):**
1. All Phase 0 items merged and verified (tests + DebugClient run + Unity play-mode check where affected; cross-runtime determinism check for P0-6).
2. `plans/api/API_STABILITY.md` exists, listing frozen vs experimental types.
3. Every consumer mutation is either (a) a command, (b) an Action, or (c) an explicitly documented initialization/lifecycle call — no gameplay-time raw setters outside the engine.
4. Engine repo tagged `v1.0.0`; Unity submodule pin points at that tag.

**Rules:**
- Every engine-repo change (Phases 0–2) is **D1-gated**: this document is the consent backlog — approval per phase, not blanket.
- Order below respects dependencies; items within a phase can shuffle.
- Estimates are working days for one developer with agent assistance, including tests.

---

## Phase 0 — P0: before declaring stable

**Total estimate: 8–11 days** (incl. promoted P2-3 + P0-6 + P0-7).

**Versioning strategy — DONE (2026-12-19):** the submodule pin is the source of truth (project decision D2); the release is a fast-forward merge `Api` → `main` + tag `v1.0.0` on the bump commit; the root `VERSION` file and `EngineInfo.Version` change in that same commit (a test asserts they match). Unity re-integration pins the submodule to the tag (Phase 4.3).

| # | Item | Depends on | Effort | Verification |
|---|---|---|---|---|
| P0-1 | Production cycle rework | — | 1.5–2 d | **APPLIED (2026-12-18)** — pay-on-process (`HandleQueueUnit` pays atomically; `ValidateCommand` checks id-existence + `CanAfford`), reserve-on-production-start with STALL on full pop (ADR-003), pending-commitment click admission (`TryTrainUnit` subtracts queued commitments), both reservation leaks fixed (building destroyed mid-production / spawn failure → `ReleaseReservedPopulation`). 5 tests updated + 3 manual reservations cleaned + 2 `CommandValidationTests` + new `ProductionCycleTests` (6). Suite **416 passed / 0 failed / 3 ignored** |
| P0-2 | `ResolveSpawnPoint` pure query (option B) | — | 0.5 d | **APPLIED** — 3 new pure tests; callers unchanged (plan decision 3); `ResolveSpawnPoint` pure, `EnsureSpawnPoint` = sanctioned writer |
| P0-3 | `ColorId` replaces `ConsoleColor` | — | 1 d | **APPLIED** (Core + DebugClient; Unity `PlayerColorFor` pending separate go-ahead) — build all 3 projects; DebugClient renders distinct colors |
| P0-4 | `MatchBuilder` (Core setup entry point) | P0-2 (uses resolved spawn-point logic) | 3–4 d | **APPLIED (2026-12-17, REVISED design — decisions 7-16)** — instance builder `new MatchBuilder(game).WithEngine/WithContentRoot/WithPlayers(...).Build()` → **`SimulationRunner`** (public `Context`); `WithPlayers` **required** (decision 15: no derived path, no hidden all-AI default — every controller caller-declared); phase 2 = `runner.ApplyStartingConditions()` instance method (decision 16); `empty_wave.json` replaces the generated empty map (decision 3 reversed); `MapPath` empty → throw; `TriggerFiles` unified table; DebugClient `SimulationBootstrap` + 4 starting-condition files **deleted**; 12 new tests (`MatchBuilderTests`); Unity rewire (T5) pending separate go-ahead |
| P0-5 | Surface classification + `API_STABILITY.md` | P0-1…P0-4 (surface settles first) | 1 d | **APPLIED** (in the apply session, before P0-1/P0-4, by explicit consent — all P0-5 trigger-table verifications re-run live) — full solution builds; tests pass after 30 `internal` demotions; `Docs/api/API_STABILITY.md` written. **Re-check executed post-P0-4 (2026-12-17):** +7 types demoted (`TriggerHandler`, `Trigger`, `MissionDefinition`, `TriggerDefinition`, `MissionLoader`, `TriggerFactory`, concrete `CommandQueue`) + `RuntimeContext.TriggerHandler` member; 6 commands + `ICommandQueue` **kept** (Unity `InputController`, audit §6.4); inventory 137 → **130** public types |
| P0-6 | Deterministic Core-owned PRNG (replaces `System.Random`) | — | 0.5 d | **APPLIED (2026-09-21)** — same seed → identical map cross-runtime; `DeterminismTests` extended with pinned output |
| P0-7 | Serialization contract: command round-trip + `GameSnapshot` functional check | P0-5 | 0.5 d | **APPLIED** — all **6** concrete `ICommand` types (+1 test-only `UnknownTestCommand`; count corrected from the stale "7") survive JSON round-trip; `GameSnapshot.Capture` → serialize → state matches |
| P2-3→0 | `RememberedEnemyBuildingIds` → `IReadOnlyCollection<int>` (promoted from Phase 2 — same file as P0-3, ~1 h; **corrected from the originally planned `IReadOnlySet<int>`: it does not exist on netstandard2.1, which is a binding API constraint for Core** — the Unity bridge compiles Core sources against it, `RTSEngine.UnityBridge.csproj:4`) | — | 0.2 d | **APPLIED** — solution builds; `VisibilitySystem` uses new `internal` mutators; readers/tests compile unchanged |

### P0-1 — Production cycle (decided: full cycle) — **APPLIED (2026-12-18)**

New contract, replacing the current "pay in `TryTrainUnit`" flow:

```
enqueue (ProductionCommand/QueueUnit)
  └─ HandleQueueUnit: CanAfford → pay resources → Production.Add        [CommandSystem.cs:397]
production starts (task becomes Current)
  └─ ProduceOneTick: TryReservePopulation — if full, STALL (no tick)     [ProductionActions.cs:18]
spawn
  └─ CompleteReservedPopulation → unit occupies pop                      [ProductionActions.cs:168]
```

- `ProductionActions.TryTrainUnit` (`:139-160`) loses payment + reservation; becomes validate-and-enqueue (keeps immediate-affordability feedback).
- `ReleaseReservedPopulation` now **has Core callers** (applied 2026-12-18): `ProductionActions.ReleaseTaskPopulation` (spawn-failure paths) and `CleanupSystem.ReleaseBuildingPopulation` (producing building destroyed — released before the `PopulationBonus <= 0` early return). It stays in place for a future cancel command.
- Accept: queue length no longer bounded by population (AoE-style: pay freely, production waits for pop space); no cancel/refund exists yet (`ProductionActionType` has no Cancel) — noted as future work.
- Fixes: free-units hole (audit §5.1) **and** the `Reserved` leak when the building dies between enqueue and processing (audit P0-1 Bug B).
- **MP relevance:** payment + validation move inside the command handler — exactly the server-side check an authoritative server runs before accepting a client command.

### P0-2 — Query purity (decided: option B) — **APPLIED (2026-09-21)**

- `WorldQueries.EnsureSpawnPoint` → split: pure `WorldQueries.ResolveSpawnPoint(world, building) → GridPosition?` (returns computed value, writes nothing); `EnsureSpawnPoint` stays as the single sanctioned writer (`if (ResolveSpawnPoint(...) is GridPosition point) SpawnPoint = point`).
- **Call sites unchanged** (plan decision 3, superseding the original "assignment moves to the callers" wording): `CommandSystem.cs:420`, `ConstructionActions.cs:112`, `ProductionActions.cs:52` still call `EnsureSpawnPoint`.
- No shim needed — no external consumer calls the old name today. Verify: 3 new pure tests in `WorldQueriesTests` + full suite green.

### P0-3 — Player color id (decided: `ColorId` 1–8) — **APPLIED (2026-09-21)** (Unity consumer side pending separate go-ahead)

- **`public int ColorId { get; }`** (no enum — the plan settled on the raw id space; the older "new `PlayerColorId` enum" wording here was superseded at approval): ctor validates `1-8` and throws `ArgumentOutOfRangeException`.
- `Player.Color` (`Player.cs:8`) and the `Player` ctor lose `ConsoleColor`.
- DebugClient: `ColorId → ConsoleColor` table lives in `ConsoleRenderer.ColorIdToConsole` (replacing the hard-coded owner colors); `GetOwnerColor` now takes `world` and reads the player's `ColorId`.
- Interim color source until P0-4: `spawn.PlayerId` (plan decision 2).
- Unity: `SimulationBridge.PlayerColorFor` becomes `ColorId → Color` (one hop instead of two) — **separate go-ahead required**.
- Verify: `PlayerTests` (ctor validation) + snapshot carries `color_id`.
- MAJOR-compatible now (pre-stable); trivial consumer port.

### P0-4 — `MatchBuilder` (decided: new Core entry point) — **APPLIED (2026-12-17, REVISED design)**

- **Name/location (decided):** `MatchBuilder` in `RTSEngine.Core` — new namespace **`RTSEngine.Core.Setup`** (3 files: `MatchBuilder.cs`, `PlayerDescriptor.cs`, `StartingConditions.cs`).
- **Surface (v1, REVISED 2026-12-17 — decisions 7-16, supersedes the original static 5-param sketch):**
  ```
  new MatchBuilder(GameSettings)                      [instance builder — decision 9]
      .WithEngine(EngineSettings)                    [absorbs P1-4 T1; default = Core defaults]
      .WithContentRoot(string)                       [required — Build throws without it]
      .WithPlayers(IReadOnlyList<PlayerDescriptor>)  [REQUIRED — decisions 7+15: the collection is
                                                      the single authority for Controller; no
                                                      derived path, no hidden all-AI default]
      .Build() → SimulationRunner                    [phase 1 — decision 8: returns the runner
                                                      directly; SimulationRunner.Context is public]
      ├─ load map (JsonMapLoader → WorldBuilder ONLY — empty MapPath THROWS, decision 10)
      ├─ players: the explicit PlayerDescriptor collection only
      │        (fail-fast: one spawn per descriptor; caller declares every controller)
      ├─ load definitions (units, buildings)         [DefinitionLoader]
      ├─ resolve + load trigger files (TriggerFiles: unified mode→file table, fail-fast)
      └─ build RuntimeContext (queue, pathfinder, bus, triggers, Engine)

  runner.ApplyStartingConditions()                   [phase 2 — instance method on the runner
                                                      Build returns (decision 16); world mutation,
                                                      called AFTER the consumer subscribed]
      ├─ RandomMap → TownCenter (BuildingFactory.CreateCompleted) + 3 villagers
      │              + IncreaseCap + WorldQueries.EnsureSpawnPoint + grants
      ├─ Wave → 4 watch towers per side (as-is port) + grants
      └─ grants → EconomyActions.Grant(200/200/100/100) [since the Grant API shipped; was Economy.Add]

  MatchBuilder.TriggerFiles(GameSettings) → IReadOnlyList<string>   [testable unified table]
  ```
- **`PlayerDescriptor` (decision 7):** `record(Id, ColorId, Controller, Name)` — configuration only, no runtime state (freshness guaranteed by the type), serializable for the future MP handshake; shields consumers from `Player` ctor growth (civilization/team to come). Rejected: passing `Player` directly (caller-held live entities, pre-fillable `Economy`/`Score`).
- **Decision 10 (reverses the old decision 3):** the empty-map branch (`MapPath == ""` → hand-rolled `TileMap` + spawn math) is **gone** — Wave points at `Data/Maps/empty_wave.json` (a generation recipe with zero resource clusters; single load path). The P0-6 generator stays in Core for a future procedural RandomMap; `GameSettings.Seed`/`MapGenerationDefinition.Default` T1 was **dropped**.
- Absorbs: `SimulationBootstrap` (DebugClient, **deleted**), `ScenarioBuilder`/`RandomMapStartingConditions`/`WaveStartingConditions`/`EntitySpawner` (**deleted**) — and at Unity T5 (separate go-ahead) `SimulationBridge` init block + `StartingConditions.cs`. The three duplicated starting-condition copies collapse into Core's `Setup/StartingConditions.cs`.
- Starting-conditions dispatch is **internal** (`Mode` switch inside `StartingConditions.Create`) — no `IStartingConditions` hook in v1.
- **Determinism guarantee (decided):** server and client must build the identical initial world from the same `GameSettings` + content root; `MatchBuilder` is the single place where world/players/setup are constructed for every consumer — no consumer may hand-roll setup afterwards.
- **Dependencies (I3):** needs P0-2 (spawn-point logic), P0-3 (`Player` ctor/`ColorId`), P0-6 (already applied) — order P0-2 → P0-3 → P0-6 → P0-4 held. **R4 split (I4):** P0-4 = player plumbing (`PlayerDescriptor`, replaces `humanPlayerId`); P1-3 = Unity enablement + test + snapshot.
- Verify: `RTSEngine.Tests/Setup/MatchBuilderTests.cs` — 12 tests (construction, fail-fast paths incl. missing `WithPlayers`, explicit player collection, grants, towers, spawn point). Suite at P0-4 close: **407 passed / 0 failed / 3 ignored** → **408** after the P1-1 test `CreateCompleted_SetsCompletedAndFullHealth`.

### P0-5 — Classification (decided: proceed) — **APPLIED (2026-09-21)**

- Demoted to `internal` (30 types — P0-5 trigger table re-verified live against DebugClient/Unity at apply): `AI/*` (12 types), `Player.AI` + `PlayerAIState`, `SequentialIdGenerator`, `TileTypeMapper`, `SymmetricMapGenerator`, `BuildingPlacementRules`, `FixedPointJsonConverter` (STJ instantiates it via attribute — snapshot round-trip tests green), 4 concrete conditions + 6 concrete effects + `ConditionFactory`/`EffectFactory`. `InternalsVisibleTo(RTSEngine.Tests)` already covers the tests — no additions needed.
- **Trigger-table outcome (re-check EXECUTED 2026-12-17, post-P0-4):** `RuntimeContext`, `EventBus` stay public (DebugClient bootstrap — `runner.Context` + `Events.Subscribe`). **Demoted to `internal`:** `TriggerHandler`, `Trigger`, `MissionDefinition`, `TriggerDefinition`, `MissionLoader`, `TriggerFactory` (the DebugClient `LoadTriggers`/`ScenarioBuilder` references are deleted by P0-4; `MatchBuilder` wires triggers internally; tests IVT-covered; Unity bridge source-compiles Core into its own assembly) **and** the concrete `CommandQueue` (composition roots only). **Kept public:** the 6 concrete commands + `ICommand`/`ICommandQueue` — Unity's `InputController` enqueues Move/Gather/Attack/Stop (audit §6.4) and Unity is not re-greppable from this workspace. `EventFactory`/`PlayerAction`/`MoveAction` command names from the audit **do not exist** (stale). Remaining candidate: `ITrigger` (no public producer/consumer left) — next pass.
- The ROADMAP's older "mark `experimental` in XML docs" list (`GameConfig`, `FixedPointJsonConverter`, `BuildingPlacementRules`, `SymmetricMapGenerator`, concrete conditions/effects) is **superseded**: demotion is the stronger, approved outcome (plan T1). `PlayerView` — no change (internal ctor already). `GameSnapshot` — deliberately NOT experimental.
- **`GameSnapshot` is deliberately NOT experimental (decided):** it must be *working* — it is the future foundation for desync detection, state sync and late-join (Phase 5). It is verified functional in P0-7 and documented as a known, frozen-shape foundation in `API_STABILITY.md` (shape may still evolve pre-`v1.0.0`, changes changelog'd).
- **`Docs/api/API_STABILITY.md` written** (tiers: Stable / Internal / De facto internal / Experimental; frozen set; D6 boundary rule; netstandard2.1 binding constraint; migration notes). D6 folded in per P1-7. **ADR-006 pre-1.0 demotion policy** recorded there instead of `Docs/adr` (user: everything in `Docs/api`).
- Doc updates (T5): `PUBLIC_API_INVENTORY` type tables + counts, `PUBLIC_API_AUDIT` §3/§7, README:450.

### P0-6 — Deterministic Core-owned PRNG (decided — multiplayer prerequisite) — **APPLIED (2026-09-21)**

- **Problem:** `SymmetricMapGenerator.cs:16` used `new Random(seed)` — .NET 6 changed the seeded algorithm, so Unity (Mono/netstandard) and the .NET DebugClient already generated **different maps from the same seed**. An authoritative .NET server with Unity clients would diverge before tick 0. **Resolved by `DeterministicRandom`** (SplitMix64, `RTSEngine.Core/Helpers/DeterministicRandom.cs`); `SymmetricMapGenerator` is its first consumer. `System.Random` no longer appears anywhere in Core.
- **Forward-looking rule (was ADR-001 note):** any future *gameplay* randomness (unit spread, crits, …) must route through `DeterministicRandom`; unseeded `System.Random` stays acceptable only for non-gameplay, non-deterministic code (cosmetic jitter).
- Existing seed outputs **changed** — acceptable because this lands pre-freeze; changelog entry required.
- Verify: `DeterministicRandomTests` pins the golden vector (first 8 outputs of `Next(0, int.MaxValue)` for seed 0) so a future algorithm/runtime change cannot silently alter generation; `SymmetricMapGeneratorTests` stayed green (property-based).

### P0-7 — Serialization contract (decided: test-only, no API change)

- **Commands:** all **6** concrete `ICommand` types JSON round-trip (serialize → deserialize → deep-equal; count corrected from the stale "7" — the 7th is the test-only `UnknownTestCommand`). Commands are the future network payload (D6); untested serialization fails silently at transport time. **APPLIED:** `CommandSerializer` (`{"type","payload"}` envelope, closed 6-tag registry, snake_case payload, string enums) + `CommandSerializerTests`; both wire contracts documented in `API_STABILITY.md` §9 — **the envelope is the seed of MP-2's versioned format** (MP-2 adds `"v"` to it; ADR-003 note recorded there per "everything in `Docs/api`").
- **`GameSnapshot` functional check (decided: it must work):** `Capture` → serialize → deserialize → compare against source state. Foundation for desync detection / state sync (Phase 5).

---

## Phase 1 — P1: consistency and usability

**Total estimate: 8–12 days.** D1-gated, approval after Phase 0 verification.

| # | Item | Depends on | Effort | Notes |
|---|---|---|---|---|
| P1-1 | Encapsulate `HealthComponent.CurrentHealth`, `Building.IsCompleted/ConstructionProgress` (`internal` + domain methods) | P0-4 (consumers need `CreateCompleted` first) | 1–2 d | **APPLIED (2026-12-17)** — remainder after the 2026-09-21 partial: the 3 setters (`HealthComponent.CurrentHealth`, `Building.IsCompleted`, `Building.ConstructionProgress`) → `internal set` (sole writers now Core's `ConstructionActions`/`BuildingFactory.CreateCompleted`; all external writers were test-only, IVT-covered → zero test churn); new test `CreateCompleted_SetsCompletedAndFullHealth`. `Player.Controller`/`Score` were already `internal` (partial apply). T3/T4 consumer edits obsolete (P0-4 deleted the DebugClient files; Unity `StartingConditions.cs` goes with T5). `Position`/`CurrentTask` stay public for now. **MP:** narrows what an authoritative client could tamper with |
| P1-2 | Unify AI intent with command channel (drop raw setter writes + direct `AssignMoveTarget`) | P0-1 | 2 d | ≤1-tick timing shift for AI; full test run required. **MP:** AI must use the same validated channel as networked clients — raw setters bypass server-side validation |
| P1-3 | Human-controller path: test `Human` vs `AI` player, fix Unity commented branch | P0-4 (controller set at setup) | 0.5–1 d | **APPLIED (2026-09-21, minus Unity):** `AiSystemTests.AiSystem_SkipsHumanPlayers_LeavingUnitsIdle` (the gate skips Human — brain-behavior assertions deliberately not pinned, per apply-session decision); `Controller` added to the `GameSnapshot` player projection + round-trip assertion. **DebugClient policy (decision 2): viewer/bot arena** — stays all-AI by design (its input is only Space/N/Esc, no unit commands), `humanPlayerId` defaults to 0. T1 Unity enablement deferred: needs P0-4's builder (now `WithPlayers` descriptors — applied 2026-12-17) + separate Unity go-ahead. closes audit R4 |
| P1-4 | `EngineSettings` configurable + wire `TickRate` (or delete) + `DebugSession` init ordering in both consumers | — | 1 d | **APPLIED (2026-09-21, DebugClient half):** `TickRate` moved to `GameSettings` (default 10, decisions 2-3); DebugClient builds `EngineSettings` from CLI (`--debug` semantics, default ON per decision 1) and initializes the logger **before** world creation (R6 ordering fixed); fail-once uninitialized-logging guard added to `DebugSession.Log` (decision 5 — `IsInitialized` now has a reader). Deferred: T3 Unity `UnityLogSink` = separate go-ahead. (T1 `EngineSettings` into setup = **absorbed by P0-4's `WithEngine`, applied 2026-12-17**.) closes audit R6 (DebugClient side). **MP:** lockstep requires every peer agreed on `TickRate` — it must be configuration, not a constant |
| P1-5 | Victory surfacing: `EndGameEffect` finalizes `IsWinner` (Conquest = last with buildings) | — | 1 d | **APPLIED (2026-09-21, Core side):** `EndGameEffect` finalizes `IsWinner` before `Finish()` — guard keeps `AssignVictoryEffect` winners, many survivors → last with buildings (decision 3), zero survivors → **no winner = DEFEAT screen** (decision 2, no `WorldState.Draw` for v1); 4 new `TriggerSystemTests` green. DebugClient display unchanged (decision 4). Unity `GameOverScreen` simplification pending (T3, separate go-ahead). |
| P1-6 | *merged into P0-4* (`MatchBuilder` is the bootstrap helper) | — | — | — |
| P1-7 | D6 boundary documentation | P0-5 | (folded into `API_STABILITY.md`) | — |
| — | Fixed-timestep host helper (`FixedTimestep`, uses `GameSettings.TickRate`) | P1-4 | 0.5 d | **IMPLEMENTED (2026-09-21):** `Core/Simulation/FixedTimestep.cs` (accumulator, `MaxTicksPerAdvance = 8` clamp, excess dropped), 7 `FixedTimestepTests`; **DebugClient adopted it** (`SimulationHost.Run`: `Stopwatch` delta × `Settings.Speed` multiplier, render on tick). Unity adoption pending (separate go-ahead; scene `ticksPerSecond` retired then). **MP:** the host loop becomes the server tick loop |

---

## Phase 2 — P2: refinements (optional, batch as time allows)

**Total estimate: 1.5–2.5 days** (P2-3 promoted to Phase 0).

| # | Item | Effort |
|---|---|---|
| P2-1 | `FixedPoint.ToInt()/ToTile()` helper (kill `.Raw / 1000` in DebugClient) — **APPLIED (2026-12-19)**: shipped as `FixedPoint.ToGrid()` (naming superseded `ToTile`; floors, inverse of `FromGrid`); DebugClient renderer's `.Raw / 1000` is gone | 0.5 d |
| P2-2 | Read-facade docs (canonical render-read path) + mark unused types experimental — read-path docs **DONE (2026-12-19)**: `API_REFERENCE` §5 recipe + `ReadTile`/`TileRead`; "mark unused experimental" superseded by the freeze-review classification | 0.5 d |
| P2-3 | ~~`RememberedEnemyBuildingIds` → `IReadOnlySet<int>`~~ **promoted to Phase 0** (same file as P0-3); final shape: `IReadOnlyCollection<int>` (netstandard2.1 constraint) — **APPLIED** | — |
| P2-4 | AI throttle magic number → `GameConfig` | 0.5 d |
| P2-5 | Disposal contract (doc-only) | 0.2 d |
| P2-6 | Rewrite `Docs/Architecture.md` (currently outdated: lists removed systems, misses Actions/Queries/Triggers/AI) + keep `plans/adr/README.md` index in sync | 0.5 d |

---

## Phase 3 — Consumer migration (Unity + DebugClient onto the APIs)

**Total estimate: 3–5 days.** This repo (RTSEngine3D) + DebugClient cleanup; not D1-gated for Unity-side files, but depends on Phase 0/1 engine APIs.

**MP relevance:** this phase is the client-side half of the multiplayer requirement — an authoritative-server client must never mutate state directly, so all 8 direct-mutation sites (audit §6.4) must be gone, not just tidied.

1. **Unity bootstrap → `MatchBuilder`** (T5 — **pending separate go-ahead**; P0-4 Core side applied 2026-12-17) — `SimulationBridge` init block (~16 Core calls) collapses to `new MatchBuilder(...).WithContentRoot(...).WithPlayers(descriptors).Build()` + `runner.ApplyStartingConditions()`; delete `StartingConditions` hand-rolls (grant, force-complete, spawn-point) — audit migration table §6.4 becomes all-green except documented lifecycle calls. Unity also gains the Wave starting-conditions branch it never had.
2. **Unity `PlayerColorFor` → `ColorId`** (P0-3 consumer side).
3. **Unity victory read → `IsWinner`** (P1-5 consumer side).
4. **Restore `Human` controller branch** in `SimulationBridge.cs:167-172` (P1-3).
5. **DebugClient**: ~~`SimulationBootstrap` → `MatchBuilder`~~ **DONE (P0-4, 2026-12-17 — 5 files deleted)**; renderer color table → `ColorId` (P0-3, done); ~~`.Raw / 1000` → helper~~ **DONE (2026-12-19, `FixedPoint.ToGrid()`)**; logger init order fix (P1-4, done).
6. **Adopt the consumer APIs shipped 2026-12-19** (Unity side; DebugClient already adopted them): `CommandIssuer` for input → commands, `WorldQueries.ReadTile` for the per-tile render read, `FixedPoint.ToGrid`, `EconomyActions.Grant`, `EventType.MatchEnded` + `MatchResults` (`GameOverScreen` should read results instead of re-deriving victory).
7. **Full regression**: DebugClient match run + Unity play test (menu → lobby → match → game over → restart).

Remaining "primitive" calls after migration: `GameWorld.Pause/Resume` only —
`RuntimeEntities.Add`, `AddPlayer`, `IncreaseCap`, `EnsureSpawnPoint` and every
other writer went `internal` in the sovereign sweep (2026-12-20); the setup
path lives entirely inside `MatchBuilder`.

---

## Phase 4 — Release

1. Changelog for the engine repo: breaking changes (`ConsoleColor`, setter demotions, `EnsureSpawnPoint` move, `IReadOnlyCollection` (corrected from `IReadOnlySet` — netstandard2.1), **PRNG output change**) + migration notes (consumer-side, no Unity-specific text in Core) — **APPLIED (2026-12-19): `CHANGELOG.md` at the repo root** (Keep-a-Changelog, `Unreleased` → `v1.0.0`).
2. Tag **`v1.0.0`** (decided 2026-12-19). SemVer is strict from the tag: breaking changes require a major bump and a changelog entry; the stability intent of `API_STABILITY.md` still holds.
3. Unity: `git submodule update` to the tag + `Engine/build.ps1` + commit (D10 discipline).

---

## Phase 5 - Multiplayer readiness (post-`v1.0.0`, declared scope)

**Total estimate: 8–15 days.** Not blocking the tag; declared here so the path is visible and Phases 0–3 are built as its prerequisites.

| # | Item | Depends on | Effort |
|---|---|---|---|
| MP-1 | Transport abstraction (interface + in-process loopback impl; engine stays net-lib agnostic) | Phase 4 | 2–3 d |
| MP-2 | Versioned wire format for commands + protocol doc | P0-7 | 1–2 d |
| MP-3 | Server-authoritative loop: validate command → tick → broadcast commands/snapshot | P0-1, P0-4, P1-2, P1-4 | 4–6 d |
| MP-4 | Desync detection: periodic `GameSnapshot` hash comparison across peers | P0-7 | 1–2 d |
| MP-5 | Late-join / resync from snapshot | MP-3, MP-4 | 2–3 d |

**Prerequisites already covered by Phases 0–3:** deterministic simulation (FixedPoint + P0-6 PRNG), single setup entry (`MatchBuilder` → identical server/client initial state), AI on the validated command channel (P1-2), agreed `TickRate` (P1-4), client-side zero direct mutation (Phase 3), command serialization proven (P0-7), `GameSnapshot` verified working (P0-7).

---

## Timeline (realistic, part-time cadence)

```
Week 1          Week 2          Week 3          Week 4
[Phase 0: P0 ██████████]  [Phase 1: P1 ████████████]
                [Phase 3: Unity migration ██████]        [Phase 2: P2 ███]
                                                        [Phase 4: release ██]
```

- **Phases 0+3 are the critical path** (P0-4 is the biggest single item).
- Phase 1 can interleave with Phase 3 where dependencies allow (e.g. P1-4, P1-5 independent).
- Phase 2 can slip without blocking `v1.0.0`.
- **Phase 5** (multiplayer) starts only after the tag and a full play-test of the migrated clients.

## Risks

| Risk | Mitigation |
|---|---|
| P0-1 behavior change breaks AI/tests | full `RTSEngine.Tests` run; AI stall behavior is new — explicit stall test added (`ProduceOneTick_Stalls_WhilePopulationFull`) |
| P0-4 scope creep (starting-condition scenarios) | v1 keeps consumer hook; only *mechanics* (grant, CreateCompleted) move to Core |
| Phase 0 stalls on D1 approvals | approve per item; P0-2/P0-3/P2-3 are independent and unblock immediately |
| Unity migration uncovers more divergences | expected — feed back into audit §5.3 duplication table before freeze |
| ~~`IReadOnlySet` needs netstandard2.1 polyfill~~ **resolved**: use `IReadOnlyCollection<int>` instead — `IReadOnlySet<T>` does not exist on netstandard2.1 (binding constraint for Core; compile-verified), `HashSet<T>` implements `IReadOnlyCollection<T>` there |
| P0-6 changes generated maps for existing seeds | expected and accepted — pre-freeze; changelog entry; pinned-output test guards future drift |
