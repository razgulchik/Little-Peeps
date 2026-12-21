# Little Peeps — Architecture

> Status note (the whole document re-synced with the code on 2026-09-29; prestige, the meta screen,
> the pier and the non-stat meta perks on 2026-10-08; real-time building on 2026-10-15; the offering
> cycle on 2026-10-16; how systems reach the UI — `UIServices` — on 2026-10-18; the build panel as four
> widgets, one owner per state, and the HUD perk panel on 2026-10-19; the working time strip — time in
> segments, years, the offering tooltip, no early offering — on 2026-10-20; the age panel as one panel
> after the UI03 mockup — the age and its bonus, the price, the Expand Island button — on 2026-10-22; the
> end-of-cycle window of its own after the Gods Blessing mockup, every label on whole pixels, on 2026-10-23; the hit
> feedback on 2026-10-28; perk and meta levels inside one asset, Flat / Percent as a choice, on 2026-10-29; the run, prestige
> and meta perks — play time pays, the first ages free, test mode — and the goose coop, bridges, bamboo, drawn
> fences, mountain art and the building tax, the whole stat table, the zone cards and the island rise's effects —
> on 2026-11-25; the main menu, the pause, the settings and both saves — the profile and the run's bookmark —
> on 2026-11-26; one set of input actions for the game and the UI, the mouse and a finger alike, on 2026-12-18): the run loop is closed
> end to end in code. **Building happens in the running game** — there is no build mode:
> the palette is up for the whole of normal play, Place / Sell tools, a paid placement goes up as a
> **construction site** that becomes the building once nobody stands on its spot, a sale settles
> whoever the building held (homeless residents leave in a puff), fences on grid edges, ghost, the
> grid as a spot around the cursor, shaped footprints. **The island is generated** from a seed, zone by
> zone, out of biomes. **Ages + the RunStats bonus system** are in (buy age → spend + apply stat
> modifiers → pick one of the zones on offer → the zone **rises out of the sea** → banner; no fade).
> Ages only grow the island and grant their bonus. **The offering cycle** gives the run its frame and
> its perks: every cycle (a whole number of "years" of play) the gods want a quota of resources, paid
> out of the stock in a window when the time is up — a **time strip** at the top of the HUD shows the
> years crawling toward it; an offering earns a **perk pick** (common, or special every N-th cycle — off in today's schedule). An unpaid cycle can only end in the **gods' wrath**, which is
> the one way a run ends. **Perks** are authored as assets, in two pools (common / special), and picked
> on their own screen (hold-to-confirm). **Prestige** pays for what a run beat of the profile's records and for the
> time it was played when the run ends, and the **Ancestral Wisdom screen** spends prestige points on meta perks (one icon, one upgrade, a price; free re-spend)
> before Next Island starts the next run with them — stat bonuses, starting resources, a perk pick at the
> start, or the run's first ages for free.
> **Animals** (mobile resource nodes) and **harvest feedback** (particles + floating numbers) are in, and so
> is **hit feedback**: every hit is judged Useful / Blocked / Useless and shown by its verdict — a squash and
> a wave on what units bounce off, a lean on what they walk through, a ripple where they hit the coast.
> **Stamina** is aligned to the design doc: an outing is a stamina clock, only a house refills it,
> a tired unit moves slower and a house takes in only the tired and the drunk. **Professions** come
> from tool racks. The **tavern** serves a drink, holds its guest and lets it out **Drunk**; a tired
> guest walks home on **autopilot**. What is on screen is **one table per UI mode**; the sea is
> **our own shader on one quad**, with the coast's waves, the island's shadow and the structures' projections
> lying on it.
> The game boots into a **main menu** over the first island, frozen; Esc or the HUD's ≡ **pauses** normal play, and the
> **settings** (volume, fullscreen, Reset Progress) open from both. **The profile is saved** to disk after
> every change to it; **a run is saved as a bookmark** — written only when the game is left, deleted the
> moment it is continued (see *Saves*). Still empty: `BootState` (the place for asynchronous loading).

## Layer Diagram

```
┌────────────────────────────────────────────────────────────────────┐
│  UI  (UIRoot + UIServices · UIVisibility · ResourcePanel ·         │
│       AgeAdvancePanel · AgeCostPanel ·                             │
│       BuildPanelToggle · BuildTabBar · BuildPaletteUI ·            │
│       SellButtonUI · ZoneSelectionUI · PerkSelectionUI ·           │
│       PerkPanel · HintView · TimePanel · OfferingTooltip ·         │
│       OfferingWarning · OfferingWindow · MetaUpgradesUI ·          │
│       MainMenuUI · PauseMenuUI · PauseButtonUI · SettingsUI)       │
│  Reads ReactiveValue<T>.OnChanged and EventBus<T>; what is on      │
│  screen is one table per UIMode (UIVisibility); systems come in    │
│  only through UIServices, handed to every IUIElement               │
└──────────────────────────┬─────────────────────────────────────────┘
                           │ reads / fires events
┌──────────────────────────▼─────────────────────────────────────────┐
│  States  (AppState FSM / GameplayState FSM)                        │
│  Commands  (TriggerAgeCmd)                                         │
└──────────────────────────┬─────────────────────────────────────────┘
                           │ calls
┌──────────────────────────▼─────────────────────────────────────────┐
│  Systems  (RunManager · IslandSystem + IslandGenerator ·           │
│   ResourceSystem · StructureSystem · SpawnSystem · UnitSystem ·    │
│   TapSystem · AgeSystem · AgeSequencer · IslandRisePlayer ·        │
│   PerkSystem · OfferingSystem · PrestigeSystem · WaterSystem ·     │
│   CameraController · PlacementController + tools · Harvest* ·      │
│   BumpVfxSystem · SaveSystem · …)                                  │
│  Save  (SafeFile · ProfileFile + ProfileStore · RunFile ·          │
│   RunSnapshot · IslandSnapshot)                                    │
│  Rendering  (IslandBend · CoastBounce · CornerTexture ·            │
│   UnscaledShaderTimeFeature)                                       │
└──────┬──────────────────────────────────────────┬──────────────────┘
       │ uses                                     │ routes each hit to, by unit state
┌──────▼──────────────────────────┐    ┌──────────▼──────────────────┐
│  Entities                       │    │  Effects                    │
│  CollisionTarget (base)         │    │  Entrances (IEntrance):     │
│   ├ Structure                   │    │  Spawner · Tavern           │
│  Unit · Spawner · Tavern · Mill │    │  ICollisionEffect impls:    │
│  ToolRack · Pier · ForgeHeat    │    │  ResourceSource · ToolRack  │
│  GooseCoop · WaterBed           │    │  GooseCoop · Structure      │
│  RicePaddy · ResourceSource     │    │  Gates (IHitGate impls):    │
│  Animal · AnimalSpawner         │    │  VisitZone · ForgeHeat ·    │
│  AnimalWander · Sawmill · Goose │    │  Mill · RicePaddy · Sawmill │
│  IStructureSpawner (contract)   │    │  Yield (IYieldScale impls): │
│  ConstructionSite · OneWayWall  │    │  ForgeHeat · Mill           │
│  IRunState (saved state)        │    │                             │
│  + their views on the root      │    │                             │
│    (ResourceSourceView,         │    │                             │
│    BumpView, LeanView, …)       │    │                             │
│  CoastBump (on the coast)       │    │                             │
└──────┬──────────────────────────┘    └─────────────────────────────┘
       │ uses
┌──────▼─────────────────────────────────────────────────────────────┐
│  Core  (EventBus<T> · StateMachine · ReactiveValue<T> · RunStats · │
│         StatModifierText · ResourceFormat · RomanNumeral ·         │
│         GameSettings · Statistics · AppQuit)                       │
│  Core/Context  (RunContext · MetaContext · SessionContext)         │
└──────┬─────────────────────────────────────────────────────────────┘
       │ defined by
┌──────▼─────────────────────────────────────────────────────────────┐
│  Data  (ScriptableObjects + Enums)                                 │
│  StructureDef · StructureCatalogueDef · UnitDef · ProfessionDef ·  │
│  ResourceSourceDef ·                                               │
│  AgeDef · BiomeDef (IslandBiome) · StartConfigDef (IslandRules) ·  │
│  PerkDef / StatPerkDef / UnlockStructurePerkDef (PerkGrade,        │
│  PerkRarity) · PerkCatalogueDef ·                                  │
│  OfferingScheduleDef (OfferingQuota) ·                             │
│  GlobalUpgradeDef / StatUpgradeDef / Start*UpgradeDef /            │
│  FreeAgeUpgradeDef · GlobalUpgradeCatalogueDef ·                   │
│  BuildPaletteDef · PrestigeFormula · StatModifier · StatId ·       │
│  IslandRiseProfile · IslandTileSet · TerrainBorderSet ·            │
│  ResourceIconSet · LevelledModifier · ModifierKind · …             │
└────────────────────────────────────────────────────────────────────┘
```

Rule: layers only depend downward. UI never writes to Systems directly — it reads ReactiveValues and
fires events. Two deliberate exceptions, both presentation or input routing and never run state: the
build palette selects the `PlacementController`'s tool, and the zone screen drives its preview
overlay and the camera. A third, never run state either: the meta screen spends prestige points
through `PrestigeSystem` (`TryTake` / `TryReturn`) — PROFILE state, while the run underneath is
frozen and already cashed in. A fourth: the settings window writes the machine's settings itself
(`GameSettings` — the volume, the window mode, sending statistics), which belong to neither the run nor
the profile. The menus decide nothing: a click goes back to the state that opened the menu, through
the callbacks it handed to `Show`.

How the UI gets hold of a system at all: only through `UIServices`. `GameBootstrap` packs the
systems the Canvas may use, `UIRoot` hands the set to every `IUIElement` under the Canvas, and no
Canvas element holds a serialized reference into the scene (see the App FSM section).

---

## Unified "Structure" model

Everything that stands on the grid is a **Structure**; behaviour lives in components:

- `CollisionTarget` (base MonoBehaviour) — owns the collision callbacks and routes each hit in two
  steps: first every `IEntrance` on the root, whatever the unit's state — a building that lets the
  unit in ends the hit; then, for a WORKING unit only, the `ICollisionEffect` components after every
  `IHitGate` on the target has let the hit through (see *Stamina and Tired* below). Dispatch is
  **local**: there is no global collision event.
- `Structure : CollisionTarget` — adds placement identity: `def` (`StructureDef`). No health — a
  structure is removed by selling it, never by damage. It is an `ICollisionEffect` of its own too: the
  building TAX, see below.
- A structure carries one (or more) behaviour components:
  - `Spawner` (produces units; the house — an `IEntrance`) — `[RequireComponent(typeof(Structure))]`.
  - `Tavern` (serves a drink and holds the guest — an `IEntrance`) — `[RequireComponent(typeof(Structure))]`.
  - `ResourceSource` (produces resources — the one payer, see below) — `[RequireComponent(typeof(CollisionTarget))]`.
  - `ToolRack` (hands out a profession — an `ICollisionEffect` on a walk-through trigger).
  - `AnimalSpawner` (produces animals — mobile resource nodes) — `[RequireComponent(typeof(Structure))]`.
  - `VisitZone` (rations hits per visit — a gate, not an effect) — on a trigger CHILD of the target,
    `[RequireComponent(Collider2D, Rigidbody2D)]`.
  - `ForgeHeat` (heat per paying hit — a gate AND an `IYieldScale`) —
    `[RequireComponent(typeof(ResourceSource))]`.
  - `Mill` (grinds Food into a store of sacks; a hit carries the store off — a gate AND an
    `IYieldScale` over its source) — `[RequireComponent(typeof(ResourceSource))]`.
  - `RicePaddy` (grows a crop while nobody stands on the field — a gate over its source) —
    `[RequireComponent(typeof(ResourceSource))]`.
  - `Sawmill` (waits for one end of the bench, then the other — a gate over its source that asks
    WHERE the hit landed) — `[RequireComponent(typeof(ResourceSource))]`.
  - `GooseCoop` (keeps a fixed flock; a working hit lets the ready birds out — an `ICollisionEffect` and an
    `IStructureSpawner`) — `[RequireComponent(typeof(Structure))]`.
  - `WaterBed` (a river cell's wall: off while a bridge stands over it).
- Examples: House = Structure + Spawner · Tavern = Structure + Tavern · Market = Structure +
  ResourceSource (`Depletion.Never`) + VisitZone (the passage) · Smithy = Structure + ResourceSource
  (`Never`) + ForgeHeat + `ForgeHeatView` · Tree/Wheat/Bamboo/Rock/Bush = Structure + ResourceSource
  (`Regrow`) + `ResourceSourceView` (the rock + `RandomVariant`) · Tool rack = Structure + ToolRack · Stable/Den = Structure +
  AnimalSpawner · Watermill = Structure + ResourceSource (`Never`) + Mill + WaterSideVisual · Rice
  paddy = Structure + ResourceSource (`Regrow`, 1 hit) + RicePaddy + `RicePaddyView` · Sawmill =
  Structure + ResourceSource (`Never`) + Sawmill + `SawmillView` · Goose coop = Structure + GooseCoop +
  `GoosePenView` · Bridge = a bare Structure with no collider at all (`onWater`) · Mountain =
  Structure + `MountainVisual` (a wall the generator places; `canSell` off) · River = the same kind of wall, one
  cell each, + `RiverVisual` + `WaterBed` (its def is `isWater`).
- Who may take a building's resource, and how much, is ALWAYS its `ResourceSourceDef.workerYields` —
  a node, the tavern, the mill and the paddy alike. "Anyone can" means the def lists every
  profession; no component skips the list, and an unlisted worker gets a plain bounce.
- Looks are components too, and never gameplay: `SpriteShadow` (a drop shadow made from the sprite
  at Start, so the placement ghost — every behaviour disabled — never gets one), `WaterProjection`
  (the blocks a structure throws on the water), `DualVisual` (one of two roots: a fence by orientation, a forest by
  grid-row parity — the caller decides), `WaterSideVisual` (one of three roots, plus the south one
  mirrored: a watermill by the side its river runs along), `RiverVisual` (one of three pieces, turned
  to join the river cells beside it), `MountainVisual` (one of nine pieces and the inner corners over it),
  `RandomVariant` (one of several looks, picked once when the object spawns — the rock's three; nothing in the
  game reads the choice, so it stays out of the island's seed), `GoosePenView`, `TiredView`, `ProfessionView`, `ResourceSourceView`,
  `ForgeHeatView`, `RicePaddyView`, `SawmillView`, and the hit feedback's `BumpView` and `LeanView`
  (*Hit feedback* below).

**One payer, add-ons around it, a view per kind.** Everything a hit pays for pays through its
`ResourceSource`: the def (who, how much, the pickup effect), the credit through `AddHarvest`, the
`fxAnchor` the number leaves from, and the node lifecycle (`depletion`). A building with rules of its
own never pays a second time beside it; it is an add-on on the same object, the way the forge has
always been: an `IHitGate` says WHETHER a hit pays, an `IYieldScale` HOW MUCH, and the source's events
tell it what happened — `Paid` (after the credit, before any depletion), `Depleted`, `Regrown`; it reads
`IsReady` / `Def` / `Accepts`. So `ForgeHeat` (heat), `Mill` (a store of sacks), `RicePaddy` (a crop) and
`Sawmill` (the end it waits for) hold only their own state, and the def, the payout and the effect live
in one place for all. Two things pay without one. The tavern charges at the door (`IEntrance`), not on
a hit, and so calls `AddHarvest` itself. And any building may pay a TAX: `Structure` is an effect every
building has, paying on each working hit — after the gates, like any payer — the extra amount the run's
`AdditionalResourcePerHit` modifiers name for its def (the Taxes perk: houses, 0.1 Coins), through the
`AddHarvest` overload that takes no source, out of `taxFxAnchor` (empty = the root; apart from a source's own
`fxAnchor`). The base is 0, so a building no modifier names stays the plain wall it was; a construction site
pays nothing (only what `StructureSystem` has put up is given the `ResourceSystem`). Each kind's LOOK is its own view component, on the prefab ROOT (next to what it
shows; the renderers it drives are wired in by reference, so where they sit is the prefab's business):
`ResourceSourceView` is shared by the nodes — tree, field, bush, rock, alpaca — because they happen to
look alike (ready and harvested roots, the reap fade and squash); buildings get their own
(`ForgeHeatView`, `RicePaddyView`, `SawmillView`, a `MillView` once there is art). Views are presentation
only — they
read the logic (poll it or listen to its events) and never write to it, so a source with no view
simply keeps its authored look.

**Footprints and exits.** `StructureDef.size` is the footprint's box; `footprintMask` paints which
of its cells the structure really takes (`StructureDef.Footprint`, e.g. the smithy's staircase), and
the grid, placement, halo, animals and exits all follow that shape. `border` claims a ring of cells
around it. `passable` (units cross it: bush, field, rack) and `animalsAvoid` (AI only) are separate
flags. Where a unit may LEAVE a structure is `StructureExits` (static): an exit is a land cell one
step outside the claimed territory that shares an unfenced edge with it and holds no solid occupant;
`TryPickExit` picks one at random and puts the unit where the straight line to it leaves the footprint, plus
its radius and a gap (`ExitPoint`). The jitter turns only the HEADING: a turned line can come out past the
building's corner, over a cell nobody checked — the sea behind the coast's outline, the far side of a fence.
A bridge still going up is no exit (`IsSolid`). A house launches, a tavern lets its guests out, a stable or den
its animals and a coop its birds this way; sealed in on every side, each keeps
them inside and tries again later.

**Hit gates** (`IHitGate.TryConsume(unit, hit)`) sit between a collision and its effects. `HandleHit`
asks every gate on the target (root + children) and drops the hit on the first refusal — the unit
still bounces, it just pays nothing. A gate is handed the hit as it ARRIVED — `HitReport` with its
`Contact`, `Point` and `Side` (the unit, the verdict and `Final` are not settled yet: they are what the
gates and effects decide) — for a gate whose answer depends on where the hit landed; the rest ignore
it. `TryConsume` decides AND spends in one call, so a rationing
gate can never hand out a budget it can't then debit; the flip side is that gates are asked in
order, and a gate that consumed before a later one refused has spent a hit for nothing — keep ONE
rationing gate per target. A gate is effect-agnostic and prefab-composable: it knows nothing about
what the hit would have paid, so the same component can sit on any building or animal. Five so far:
`VisitZone` (Market — `hitsPerVisit` counted hits per stay inside the passage trigger, then nothing
until the unit leaves and re-enters; a unit outside the zone never counts, so the zone also decides
WHICH surfaces pay — inside the passage a unit can only touch the inner walls), `ForgeHeat`
(refuses while overheated; it asks its sibling `ResourceSource` whether the worker is one it pays,
so a lumberjack bouncing off never heats the forge), `Mill` (refuses on an empty store),
`RicePaddy` (refuses unless the crop is ripe) and `Sawmill` (refuses anything but a bounce on the end
it waits for — the one gate that reads the hit). The last three are plain looks that spend nothing:
what they hold is settled on the source's own events once the hit has really paid, so they never
count as a rationing gate. The per-visit number lives on the component, not in `ResourceSourceDef`,
and is the `MarketVisitHits` stat, resolved on entry — a unit already inside finishes the budget it
came in with.

**Hit feedback — one verdict per hit.** Every way through `HandleHit` (and `HitFromRange`) ends in
`CollisionTarget.Resolve`, which raises the target's C# event `HitResolved` with a `HitReport`. The hit is
judged there and nowhere else, because only there is all of it in view: a view listening to the physics
would see the bounce but not what it did, and the hit itself changes what there is to see (a tree stops
being ready, a forge overheats on this very hit). The verdict (`HitVerdict`) takes two questions. Did it
work — an entrance took the unit in, or an effect's `OnHit` returned `HitOutcome.Worked` / `UsedUp`? →
**Useful**. If not: is anything on the target FOR this unit at all, the moment aside — `IEntrance.Serves` /
`ICollisionEffect.Serves` (a house: the tired and the drunk, full or not; a tavern: every worker its coin
source lists; a source: every worker its def lists, ready or not; a rack: an Unassigned worker, the stand
full or empty)? → **Blocked** (tired, a full house, an overheated forge, the market from outside), else
**Useless** (a house wall to a working unit, a tree to a farmer). Gates never take part: they say whether
now, never whom for. `UsedUp` — the hit that depletes or despawns its source — sets `Final`: that hit shows
as the reap, not as a bump. The report also says how the unit got there (`HitContact`): `Bounce`, with the
contact `Point` and the struck face as `Side` (`CollisionTarget.FaceOf`: the larger axis of the contact
normal, turned outward); `Pass` through a trigger, with `Point` = the middle of the trigger crossed;
`Ranged`, with neither. When a unit leaves one of its triggers the target raises `PassEnded` (looked up only
while someone listens). The verdicts run weakest to strongest, so a throttle can let a stronger one through
a weaker one's cooldown and never the reverse. Views hang off the event, opt-in per prefab and presentation
only:
- `BumpView` — what units bounce off. Squashes its `squashTarget` (the prefab's `Visual`, scaled from its
  origin at the base — never the root, the colliders would scale too) along `squashHeight`, the width
  following (`widthFollows`), by verdict: the whole curve for Useful, `blockedSquash` / `uselessSquash` of
  it otherwise. A bump inside `minInterval` of the last one shown is skipped unless its verdict is
  stronger. With `waves` on and a face to run from, it publishes `BumpedEvent`. A `Final` hit cuts the
  squash short and shows nothing; a `Pass` shows nothing. On every building; the resource nodes (tree,
  rock) keep the squash with `waves` off — a forest full of arcs is only noise.
- `LeanView` — what units walk through (fields, bushes, racks). The top of `leanTarget` is dragged along
  the unit's path while the base stays — sideways a tilt, up the screen a stretch, down it a squat — and
  springs back. Each crossing kicks once: when the unit is past the middle (moving away from the report's
  `Point` — the middle for a field of any size, no timing), or on `PassEnded` if it leaves sooner. Kicks
  add up (capped), and the damped spring (`frequency`, `damping`) is solved exactly per step, so it swings
  the same at any frame rate — a tween would return to where it started and jump when kicked mid-swing.
  `Final` (the farmer reaping the wheat) bends nothing and drops the crossings still waiting.
- `BumpVfxSystem` draws the wave of every `BumpedEvent`: one `SharedEmitter` per verdict (`usefulWave` —
  white arcs; `blockedWave` — thin amber bolts, shorter; `uselessWave` — none by default, the squash alone
  says it). Each is a pixel-art flipbook drawn ONCE for a top face and turned by quarter turns for the other
  three (`TurnFor`, through `SharedEmitter.EmitAt` with a rotation), its centre snapped to the art's pixel
  grid so the one-pixel lines land on whole pixels; a bump off screen is skipped.
- `CoastBump` — the island's edge as a bumper, on the `Ground` tilemap's object (its composite outline IS
  the coast). Not a `CollisionTarget`: nothing there pays, lets a unit in or shakes, and `SoundSystem`
  tells a coast bounce by exactly that. The contact is stepped out to where the art's water starts (the
  outline is drawn on the water cells: `southOutline` / `sideOutline` / `northOutline` pixels) and
  throttled per PLACE rather than per object — the coast is one object round the whole island — then
  `CoastBumpedEvent` has `BumpVfxSystem` play its `coastRipple`, sorted above the water and under the
  island's tiles, so the land hides the half of the ring that would lie on it. The coast also GIVES under the
  hit: the corners on its grid line near the hit are pushed toward the water and spring back (`bulgePixels`,
  `bulgeReach`, `bulgeFrequency`, `bulgeDamping`; the spring is `LeanView`'s, every corner in whole art pixels).
  It is the land's own sheet moving — `CoastBounce`, a second layer over the bend of a rise, read per vertex by
  the same shader — so tiles, trims, waves and the shadow's edge bulge together; the collider and what stands on
  the land stay put.

The prefab convention that comes with it: `Visual` holds everything that squashes or bends, its origin at
the base; whatever must keep still — the forge's heat bar, and on anything that squashes the `fxAnchor` a
harvest number leaves from (a source that never runs out pays while it squashes) — sits on the root,
outside `Visual`.

**Stamina and Tired** (design doc: *Stamina and Tired*, *Population and identity*). An outing is a
stamina clock: `UnitDef.stamina` seconds of field work (× `UnitStamina`), ticking in
`Unit.FixedUpdate` the whole time the unit is out of a house, boosted or not — a boost makes the
outing more productive, never longer. Stamina > 0 = WORKING; 0 = TIRED. `Unit.IsTired` is the one
derived flag; there is no second variable. The state decides exactly two things:
- **Dispatch.** `CollisionTarget.HandleHit` asks every `IEntrance` on the target first, for every
  unit: WHO may come in is each building's own door rule (`TryEnter` decides and takes the unit in
  one call) — a house takes the tired and the drunk, a tavern anyone sober it serves with a seat
  free. Past the entrances a tired unit stops; a working one goes on to gates → effects. So a tired
  unit pays nothing anywhere (no market visit is debited, the forge does not heat, the mill keeps its
  sacks) and a working unit gets into a house only drunk. Entrances check the unit's state
  themselves, on purpose — every door differs; gates and effects never do.
- **Speed.** `Unit.TargetSpeed` = base (`UnitSpeed`) × `UnitDef.tiredSpeedMultiplier` while tired ×
  the drunk factor while drunk (`tiredSpeedMultiplier` is `[Range(0.1, 1)]` — never zero, a tired
  unit must stay distinct from a stopped one). `FixedUpdate` holds the speed AT TargetSpeed every
  step — a bounce off a moving (kinematic) animal is taken in the animal's frame and would otherwise
  fling or stall the unit — and every boost decays to it, so a unit that tires or sobers mid-boost
  eases instead of snapping. `Unit.OnBecameTired()` is the single working→tired transition and only
  zeroes the clock; the next step reads the new speed. A unit at a standstill on the field is WEDGED
  (a boar pinned it and the solver killed its velocity) and gets kicked out in a random direction.

Only a house refills stamina: `Spawner.TryEnter` (tired or drunk) → `TryShelter` → `Unit.EnterRest`
(stamina zeroed while inside, sobered up, the rack's tool handed back; the unit stays counted in the
population) → `restDuration` (× `SpawnerRecharge`) → `Unit.Launch` with a full clock, through an
open side. Any house takes any such unit, whichever house launched it and whatever it worked as — a
house provides population, not professions; a full house is a plain wall. There is **no lockout**
after a launch: the unit that just left is rested and sober, so the door keeps it out. A tap is speed
only (`Unit.Boost`); `TapSystem.refreshStamina` (default off) turns it into a full restart — the hook
for a future perk. `TiredView` (the bars over the head) polls `IsTired` and is presentation only.
Planned on this skeleton, not built: `Unit.SpendStamina` for buildings that charge per paying hit or
per work period (calls the same `OnBecameTired`); more buildings that hold a worker without a reset
(mine, bakery — `EnterHold` is built, for the tavern); a state-neutral hook for things like spring
towers.

**Professions (tool racks).** Houses provide the population, racks the professions. A `ToolRack` is
a one-cell walk-through structure holding ONE tool of one `ProfessionDef`: an Unassigned worker that
crosses it while the tool is on the stand takes it (`Unit.Equip`) and works as that profession for
the rest of the outing; the tool goes back only when the outing ends (`Unit.Unequip`: house entry,
despawn). So the number of racks IS the number of workers of that profession at once. `Unit.Type` is
derived from `Unit.Profession`, and every yield table and stat scope keys on it. `ProfessionDef` (one
per `UnitType`, Unassigned included) also carries the look — frames that `ProfessionView` cycles
itself (no Animator).

**Tavern, Drunk and the autopilot** (design doc: *Tavern*). The `Tavern` (`IEntrance`) lets in a
SOBER unit with a seat free, working or tired, if its coin source serves it: `coinSource.workerYields`
lists who is served and the price, paid ONCE on entry through `AddHarvest(coinSource, …)` — the
service exception: a tired worker, who may not work, still pays. An unlisted one bounces off.
Inside, the unit is HELD, not rested (`Unit.EnterHold`): it keeps its stamina, profession and tool,
and its stamina clock stands still. The unit remembers its tavern (`holder`) so a despawn from inside
gives the seat back (`SpawnSystem.Despawn` → `Unit.LeaveHold` → `Tavern.Forget`). After
`stayDuration` it leaves through an open side, walking, and **Drunk** (`Unit.MakeDrunk(duration,
speedMultiplier)`): a timed status in `Unit`, ticking on simulation time, whose only effect is the
speed factor. A house takes a drunk unit in and sobers it; a tavern turns it away — so tavern → house
is a legitimate loop. Trap: tired × drunk below ~0.12 of base speed reads as STUCK (see below).

A tired guest with `Tavern.autopilot` on leaves on **autopilot** — the lore: a drunk finds the way
home without knowing how. The tavern only switches it on (`Unit.EnterAutopilot`, after `Resume`); the
unit does the rest: `IsOnAutopilot` = switched on AND drunk, so it ends when the unit sobers up (then
it is on its own — it may walk into a tavern again, and pay again) and on every way off or onto the
field. At every bounce on autopilot `Unit.OnCollisionEnter2D` asks `BilliardAim.TrySteer` (static,
the autopilot's eyes): the houses with a free slot within `Unit.autopilotRadius` (from `SpawnSystem`,
injected on spawn), shuffled; a way to one is taken if it turns no more than
`autopilotMaxTurnDegrees` off the physical reflection, leaves at least 15° off the wall, and the first
thing a cast of the unit's body circle meets along it is a free house (animals ignored). Otherwise
the bounce is a plain one. No destination is kept — every bounce looks again from where the unit is
— so a knock from an animal or a house that filled up meanwhile is just another bounce. Cost: under
one `CircleCast` per bounce (most houses fail the angle test first), ~0.05 ms in the editor. Tried
and dropped (2026-09-29, measured): predicting the whole path at release (banks off walls) — ~12 ms
per aim in one frame for a 360-direction sweep, 1.3 ms once cut to the first shot that works, and no
better at getting units home than looking at each bounce; aiming the tavern's exit at a house — every
guest went to the one house in sight and the first ones filled it.
`AimProbe` (end of `BilliardAim.cs`) logs every look and outcome with a running TOTAL line; it is
`[Conditional("AIM_PROBE")]`, so it compiles away unless that scripting define is set.

**Watermill** (design doc: *Mill*). The `Mill` grinds Food by itself into a store of WHOLE sacks — one
per `secondsPerSack` of game time, up to `capacity` — and a working hit by a worker its source's def
lists carries the whole store off: sacks × that worker's `workerYields` amount (the worth of ONE sack).
It pays through its `ResourceSource` (def `Never` — the mill runs empty, never out; `Start` says so if
the def is anything else) as an add-on: the gate refuses on an empty store, the `IYieldScale` is the
number of sacks, and `Paid` empties the store — an unlisted worker is not paid, so the store stays for
someone who may take it. While the store is full the clock stands at zero — nothing is ground ahead —
which is the doc's tradeoff: enough visits that it never sits full, and past that, more traffic adds
nothing. Whole sacks rather than a running amount, so a double bounce never pays "+0.03" and a sack on
screen is a sack in the store. The clock and the cap live on the component. The store belongs to the
object and goes with it (a sale, the run's end). `Stored` / `Capacity` / `IsFull` are there for the
view (sacks around the mill, the wheel's frames when full), which waits for art. Where a mill may
stand: *One placement rule* below.

**Rice paddy** (design doc: *Rice Paddy*). A 3×1 walk-through field (`passable`, a trigger) with a crop
that goes round: **Growing** — `growTime` seconds of EMPTY field: any unit on it, working or tired,
drunk, any profession, holds the growth where it is (never resets it); **Ripe** — the first working
unit the def lists to ENTER harvests it whole, one payout; **Harvested** — bare ground for the def's
`regrowTime` × `SourceRespawn`, whatever stands on it, then Growing again from nothing. A new field
starts Growing. Entering is the hit (`CollisionTarget`'s trigger path, a tired unit stopped as
everywhere); `RicePaddy` is the gate that lets it through only while ripe, and the source pays and
uses the crop up — its def is `Regrow` with ONE hit, so Harvested → regrow time → back IS the node
lifecycle (`Start` says so if the def is anything else). `RicePaddy` holds only the growth: it starts
from zero on `Regrown`, and the phase is derived (source not ready → Harvested; grown → Ripe).
Who is on the field is asked of the physics every frame while growing (`Collider2D.Overlap` on the
field's own colliders, units only — animals never count), not kept as an enter/exit list: a unit that
leaves the field from inside it (a house, the tavern, the pool) has its BODY switched off
(`simulated = false`), and `callbacksOnDisable` only promises an exit for a disabled collider — a list
that missed one would hold the field still forever. `RicePaddyView` draws it with one renderer: the
growing sprites split the growth time equally (dry, the water coming in, sprouts), then ripe, then
harvested; every change of look plays a stretch-and-squash (a Y curve on its own clock, the sprite
swapping at `swapAt`), none on first show. The field sits on the Ground sorting layer above
the Island layer every island tilemap is on, so it lies over the land whatever the orders, and units
(on Entities) always walk over it. Units parting
the crop as they cross waits for art.

**Sawmill** (design doc: *Sawmill*). A solid 3×1 bench whose working faces are its two ENDS, one at a
time: the `Sawmill` waits for the left end or for the right; a working lumberjack (its def lists no one
else) striking the awaited end is paid, and from then on it waits for the other. Everything else is a
plain bounce that changes nothing — the end it is not waiting for (the doc: no pay, no reset), the long
sides, a walk-through, an arrow, a bounce the physics reported no contact point for — so a stream on one
side pays once and then stands at a wall: the traffic has to reach BOTH ends. Idle time resets nothing.
The end belongs to the bench, so two lumberjacks on opposite sides take turns; a new sawmill waits for
the left end. It pays through its `ResourceSource` (def `Never`; `Start` says so if it is anything else)
as an add-on: the gate (`Sawmill.Strikes`) reads the hit's `Side` and `Point`, and `Paid` switches the
end and raises `Cut(struck)` — an unlisted worker is let through by the gate and refused by the source,
so it switches nothing. "The end" is more than the end face: `endReach` (cells, 0.5 by default, capped at
half the bench so the ends never overlap; 0 = the end faces alone) also counts a bounce off the top or
bottom edge whose contact point lies that close to an end, measured against the bench's own solid
colliders at the moment of the hit, so it follows the body; the two zones are drawn as gizmos while the
sawmill is selected. A general "active zones" component was considered and left for when a second
building needs one (the market's surfaces are settled by its passage trigger already); zones as
separate colliders — the body cut into pieces — were rejected for the crooked bounces at their seams.

`SawmillView` draws it. The blade always heads for `Awaited`, at one speed (`travelTime` from end to
end), spinning through its frames (`spinFps` travelling, `idleSpinFps` standing); a `Cut` sends it
across the log, and at the far end the log comes apart: its two halves take its place, roll off
backwards and forwards (`backRollPixels` / `frontRollPixels`) and fade (`splitTime`), and the next log
drops onto the bench (`newLogDelay`, `dropTime`, `dropPixels`). The state is derived, not queued, so the
picture never lags behind the rule: two cuts while the blade travels turn it round (one split), and a
cut while the bench is empty puts the log down at once. Only the halves fade — the log drops in rather
than fading in, so the sell-hover tint, which captures and restores each renderer's colour, can never put
it back half-faded. Every move is in whole art pixels from the authored pose; the blade is authored at
the left end and the right end is its mirror. The prefab's `Visual` is a `SortingGroup` — the bench sorts
as one building, by its base — with the pieces in `sortingOrder` steps of ten (yard, table back, back
half, log back, blade, log front, table front, front half): the blade runs BETWEEN the two halves of the
log and of the table, which no y-sort can order, and the steps leave room for `SpriteShadow`'s order − 1.
The art is a placeholder.

**Goose coop.** A building with a FIXED flock. A working hit by a profession it is for (`GooseCoop.releasedBy`:
a list, empty = any peep; the prefab lists every worker, the Unassigned villager included) lets every ready
bird out at once, each through its own random free side. A hit that finds nobody ready, or a coop sealed in on
every side, lets nothing out and reads Blocked; hitting it more cannot replace birds that are still out. The
books are `GooseFlock` (plain C#): every bird is ready, out or resting — exactly one of the three — so working
the flock never changes its size. The size is `flockSize` × `DenCapacity`, scoped by the BIRD's def (read off
its prefab), so "Geese x3" leaves the dens alone; it is pushed like a house's slots (`RefreshFromStats`) and the
new birds arrive ready. A bird back in the pen rests `restTime` (0 in the prefab: ready at once). `GoosePenView`
draws the READY ones in the pen, so what stands there is exactly what the next hit lets out.

A `Goose` is neither a unit nor a den's animal. It flies by physics at a held speed, with a unit's two bounce
corrections, and since it is not a `Unit` every building is a plain wall to it — doors, gates and taps pass over
it. It carries two colliders: a solid one on the `Goose` layer, which collides with walls and not with units or
other birds, and a trigger on `Default`, so units cross it without turning. That crossing is the harvest: an
ordinary `ResourceSource` (`Despawn`, one hit; 1 Food to an Unassigned or a Farmer, 2 to a Hunter) beside a bare
`CollisionTarget`. For `releaseImmunity` seconds after the release the trigger is off, so the unit that hit the
coop does not catch the bird on the doorstep. A bird that is stuck (a `StuckWatch` of its own), or that a wall
has come up over (a construction site, the river under a sold bridge — `Goose.SendHomeFrom`), goes home unpaid
in a small puff. Every way out ends in its `OnDestroy`, which tells the coop, so the bird is back in the pen
whatever took it; a sale puffs the birds that are out and drops them (`Teardown`).

**Stuck rescue.** A unit that cannot get anywhere cannot free itself (a tired one can't chop, a
farmer never could). `StuckWatch` (on `Unit`, field only) cuts time into `stuckWindow` windows (5 s):
a window in which the unit never got further than `stuckRadius` (1) from where it started it = STUCK
— pinned inside a regrown tree, wedged, sealed into a pocket; bouncing alone never trips it.
`SpawnSystem` sweeps every `stuckSweepInterval` (0.5 s) and shelters each stuck unit in the nearest
house with a free slot (`Spawner.TryShelter`, no door rule — any unit); with none free it tries again
next sweep. Every way off or onto the field resets the watch.

**Two placement kinds** (`StructureDef.placement`): `Cell` — a footprint of cells (the default), keyed
by `Vector2Int` in `RunContext.structures`; `Edge` — sits on the boundary line between two cells
(fences), keyed by `Edge` in `RunContext.fences`. Cells and edges share one integer lattice
(`Edge.cs`), so there is no offset between the two coordinate spaces. `StructureDef.requiredAge`
gates a card in the build palette until the run reaches that age (the player's number, compared to
`currentAge` as it stands). `canSell` says whether the Sell tool may take a structure — off for the
generated mountains and rivers, which are part of the island rather than something the player owns;
generated trees and the starting house stay sellable (there is no "player-placed" distinction, only
what a def allows). `PlacementTarget` answers it, so the hover tint and the click agree. There is no
moving: a structure stays where it was built until it is sold.

**Fences are drawn by a stroke.** A fence fits a free edge with land on at least one side that is not INSIDE a
structure — both cells held by the same one (`IslandGrid.CanPlaceEdge`; `CanPlace` keeps the same rule from the
other side, so nothing goes up over a fence). Two plain classes over the grid do the aiming, tested without a
scene:
- `EdgeAim` — which edge the ghost stands on. The nearest edge alone flickers in the middle of a cell, so the
  ghost HOLDS its edge and moves only when the cursor comes up to another line (0.15 of a cell), or has gone far
  from its own. Near the END of a wall (a corner where exactly one fence stops, within 1.25 cells) it is PULLED
  to that end, carrying the wall straight on; it offers the turn once the cursor is clearly off the wall's line
  (0.3 of a cell, more ahead of the end). The middle of a wall never pulls. The press reads the same answer, so
  a click builds the edge the ghost showed.
- `EdgeStroke` — press, hold and lead the cursor along the grid lines: a path of cell corners with a dead zone
  between them. Backing up erases, a jump is filled in step by step with the corner turned the way the line was
  heading. It starts on the edge the ghost stood on; a release before it grew is the plain click, one drawn and
  erased back to its start builds nothing.

`PlaceTool` shows the whole stroke as ghosts — green what will go up, red what won't (a refused edge, past the
limit, past what the purse pays at the growing price) — and builds and charges only on the release. `SellTool`
sells along the same path: a press on a fence starts a sell stroke that takes fences only, a press on a
structure sells it at once. A right-click drops either stroke, and over the UI a stroke holds still.

**Building in the running game** (since 2026-10-15). There is no build mode: the old one paused the
game, despawned every unit and re-spawned them all on exit, which made a build-mode toggle a reset
the player could abuse; it went together with its 5 s re-entry cooldown and the Move tool. The palette
is up for the whole of normal play and the island keeps working under it. A paid placement
(`StructureSystem.PlaceStructure` / `PlaceEdgeStructure`) never drops the building on whoever stands
there — it puts up a **construction site** (`ConstructionSite`), which already holds everything the
building will: its cells (or edge) on the grid, its entry in `run.structures` / `run.bridges` / `run.fences`, its slot
in the count (the next one already costs more, the limit already counts it), and a sale refunds it like
a finished one. Only the object differs:
- **A wall that lets out, never lets in** (`OneWayWall`, shared with the river under a sold bridge). Static body, one box per cell of the footprint's MASK merged
  into one `CompositeCollider2D` (a fence: a strip along its edge, `fenceThickness`), so units bounce
  off a site as cleanly as off a building. Every unit standing on the spot at placement gets
  `Physics2D.IgnoreCollision` against the wall and gets it back the moment its body has fully left —
  exceptions named, not directions guessed. Who is inside is plain geometry (`ConstructionArea`:
  circle against the cell rects, over `SpawnSystem.ActiveUnits`), never a physics query. A unit that leaves the
  field while it is let through (home in a puff, carried away) has no body to give the wall back to; it stays on
  the books until it has one again, but no longer counts as inside.
- **Animals are kinematic** — no wall stops them, only cells they refuse to step onto. A site's cells
  refuse animals (`StructureInstance.UnderConstruction`, read by `AnimalSpawner.IsBlocked`), an animal
  already on refused ground may always walk off it, and a CELL site also waits until no animal stands
  on it (`AnimalWander.Alive`). A fence's site does not wait: animals pass fences, finished or not. A coop's bird
  over the spot goes home in a puff for as long as the site stands: it has a pen to go to.
- **The look** is built in code, no prefab: the building's visible sprites copied as plain tinted
  renderers from a copy of the prefab under an INACTIVE holder (it never wakes — nothing of the
  building's behaviour can answer for the site), posed by the same `PoseOnCell` / `PoseOnEdge` as the
  real one, over a faint ground patch. Colours, sorting and the fence strip are `ConstructionSiteLook`
  on `StructureSystem`.

When nobody is inside (`FixedUpdate`, so a frozen screen holds a site as it is; re-checked for anyone
who got onto the spot past the wall — a neighbour launching through a side the site leaves open),
`CompleteSite` / `CompleteEdgeSite` swaps the site for the real prefab ON THE SAME INSTANCE: grid, run
and count already hold it, so only `RuntimeObject` changes — and `PlacementTarget` snapshots the
object it saw, so a hovered site turning into its building counts as a new target. Generated content
(`PlaceInitial`: a zone's content, the starting house, the pier) is built at once — it lands before
anyone walks there. Planned, not built: the building is put up by HITS from outside (`buildHits`,
scaffold art, a knock); that progress then belongs on the instance, not on the site object, so a save
can carry it.

**Removal in the running game.** A sale (`SellStructure` → `RemoveStructure`) frees the grid, drops the
instance, recounts, and settles whoever the building held BEFORE destroying it (`ReleaseOccupants`): a
tavern lets its guests out where it stood, drunk (`Tavern.EvictAll`); a den's animals and a coop's birds go in a puff;
every spawner gives its books back NOW (`IStructureSpawner.Teardown` — resting units to the pool,
capacity off the cap, unregistered — not in the deferred `OnDestroy`), so that
`SpawnSystem.TrimSurplus` sees the room that is left and takes the residents a sold house leaves
without a home: units of that kind on the field or in a tavern (a resting one fills a slot another
house still has), nearest to the sold house first, each in a puff (`SpawnSystem.Puff`: a shared
emitter and a sound, both optional). A rack sold with its tool out is simply gone; the tool goes with
it when the worker's outing ends. A building with occupants of a new kind adds its case to
`ReleaseOccupants`.

**One placement rule, and a look taken from the place.** Every path that puts a structure on cells —
the player's build, generated content, the pier — asks `IslandGrid.CanPlace(origin, def)`: the cell rule
(land, free, allowed terrain, border) plus whatever the def adds on top, so the placement ghost can never
promise a spot the builder then refuses. A def adds two things today: `onWater` (the bridge, below) and
`needsWaterSide` (the watermill):
one WHOLE side along water (`WaterSides.Find`). Water is a cell holding a structure whose def is
`isWater` — the river, under a bridge too; the sea is no cell at all and never counts. Only a whole side counts (every
cell just outside it), so a river that turns away at the building's corner leaves the spot refused,
and one step along it fits; a side follows the footprint's outline, not its box. Where the river bends
round a corner two sides qualify and the first of South → West → East wins; North never counts, the
wheel would hide behind the building. That order is the watermill's art, so it is code, not data.
Such a def needs `border` 0 — the river's cells are taken, so a border ring could never reach them.
`WaterSides.Find` also takes "what is water" as a predicate, so a generator's own cell sets can run
the same rule.

**A bridge stands over the river** (`StructureDef.onWater`). Every cell of its footprint must be a bare river
cell — the occupancy rule turned round — so nothing goes over water twice and nothing ordinary goes on it. The
river stays where it is: `IslandGrid.Place` keeps what the bridge covers as `Cell.beneath`, `Remove` gives the
cell back to it. The two share a cell, so bridges have a registry of their own, `RunContext.bridges`
(`StructureSystem.RegistryOf`), swept before the rest in `ClearAll`. Water under a bridge is still water
(`WaterSides.IsWater` asks the occupant and what is beneath), so the river's pieces and a watermill's side do
not change. What changes is the wall: `WaterBed`, on the River root, is off from the moment the bridge STANDS
until it goes (`OpenWater` / `CloseWater`); while the bridge is a site the river is still closed to units,
animals and a house's launch. Once it stands it is `passable`, carries no collider at all, and neighbouring
bridges have nothing between them; a fence may run along any side of it. Sold with someone on it, the river
comes back as a `OneWayWall`: they walk off, nobody walks on (an animal on refused ground may always leave, a
bird goes home). The bridges the generator plans with only keep a zone reachable; the player may build one on
any river cell.

The look a structure takes from WHERE it stands is `StructureSystem.ApplyPlacementVisual(go, grid,
origin, footprint)`: a forest's `DualVisual` by row parity, a watermill's `WaterSideVisual` by the side
its river runs along (a root per side, each fully authored in the prefab — the wheel hangs over a
different neighbour each time; no side → the south root, so a red ghost is always the plain front
view; where the river stops or turns under the south wheel and runs on past the other end, the south
art shows mirrored — `WaterSides.FlipSouth`), a river cell's `RiverVisual` by the river beside it, a mountain
cell's `MountainVisual` by the mountain around it (both below). It runs wherever a structure lands or is shown landing — the building (`CreateStructure`),
its site's blueprint and the placement ghost — so the preview is exactly what lands. Water and mountains are the
two neighbours that re-dress what already stands: when one lands or leaves (placed — as a site already —,
completed, removed), `StructureSystem.RefreshNeighbours` runs `ApplyPlacementVisual` again on everything beside
it — for a mountain its diagonals too, for water what is beneath a bridge as well. So a river or a mountain laid
cell by cell comes out joined whatever the order, and a watermill beside a river cell that comes or goes re-picks
its art. Nothing else re-dresses a standing structure.
Extending: another "look by place" is one component + one line in `ApplyPlacementVisual`. A building
tied to ANOTHER neighbour (a mine by the mountains) keeps the geometry, the one placement check and the
visual hook, but needs the water-only parts made general: the neighbour flag (`isWater`), the
requirement (`needsWaterSide`) and the side order (fixed to the mill's art).

**The river is drawn from three pieces.** A river is a chain of 1×1 `isWater` structures that the
generator lays one cell wide, never touching itself or another zone's river, both ends inland — so
every river cell has one river neighbour (an end) or two (opposite: a straight run; at a right angle: a
bend). `RiverShapes.Pick` turns the four neighbours into a piece and a number of counter-clockwise
quarter turns from the way the art draws it: the end open to the WEST, the straight run WEST–EAST, the
corner joining EAST and SOUTH. A cell the generator never makes (no river neighbour, a junction) shows
a straight run. `RiverVisual` sets the sprite and turns only the model, about the cell's centre — the
collider stays put; the river has no drop shadow, which would turn with the piece. As in `WaterSides`,
"what is river" is a predicate (`RiverShapes.Of`), so the tests run it on the generator's own paths:
every cell of every generated river opens exactly towards the cells before and after it. The
island-rise window places its pictures without the placement path, so its rivers stay the prefab's
straight piece.

**The mountain is drawn from nine pieces and four corners.** The generator grows mountains out of 2×2 blocks,
so every mountain cell lies in such a block, and that is what makes the set enough. `MountainShapes.Pick` turns
the eight neighbours into a `MountainShape`: the piece (top / middle / bottom row × left / middle / right
column, named by the cell's open edges — the massif sheet's reading order) and the inner corners drawn OVER it,
where the massif turns in: mountain on both sides of the corner, none on the diagonal between. A cell carries
no corner, one, or two opposite ones. Overlays rather than whole tiles, so four serve every piece; the art is
never mirrored (the light comes from the left), and a corner with no sprite yet does not show — none is drawn so
far. A cell is mountain when its object carries a `MountainVisual`, not by a def flag; as with the river, "what is
mountain" is a predicate, so the tests run it on generated mountains.

Units are villagers: a unit leaves a house as its `UnitDef` was born (the Unassigned villager) and
works as whatever profession it picks up (Farmer / Lumberjack / Hunter / Miner / Blacksmith — see
*Professions* above); military (Swordsman) is a later second kind.
**Animals (Alpaca/Boar/Fox) are NOT units** — they are mobile resource nodes: a standalone
`CollisionTarget` (not a `Structure`: no def, no grid cell — the first direct use of the base class)
+ an ordinary `ResourceSource` (the harvest, read from its `ResourceSourceDef` like a tree's) +
`Animal` (only the link back to the den, so it can refill the slot) + `AnimalWander` (kinematic
wandering). An animal is identified by its `ResourceSourceDef` asset, like a tree. It comes out of
its stable or den through a free side (`StructureExits`, see *Footprints and exits*) and wanders the
den's territory; a kinematic body gets no callbacks against terrain or other kinematic bodies, so
`AnimalWander` polls instead — a look-ahead probe stops it at the island's edge, at structures
flagged `animalsAvoid` and at construction sites (a refused cell stops a step INTO it, never one off
refused ground — a building that went up around an animal must not trap it), and a comfort distance
parts two animals that come too close.

**Depletion** is one axis on `ResourceSourceDef.depletion`, and every source is one of three:
`Regrow` (after `hitsToDeplete` paying hits it stays in place and comes back after `regrowTime` ×
`SourceRespawn` — tree, field, rock, bush, the rice paddy's crop; its colliders switch off meanwhile
unless `keepBodyWhileDepleted`, as the shorn alpaca keeps walking), `Despawn` (used up and destroyed,
the den or the coop brings a new one — boar, fox, goose; never a structure, which would leave its cells taken) and
`Never` (pays on every hit its gates let through — market, smithy, mill).

**A regrow waits for its cells to be clear.** A source that gave its body up comes back on the first frame after
its time when no unit's body, and no bird's, touches the cells its STRUCTURE stands on (`ConstructionArea` — the
rule a construction site goes up by, over the same rects, handed to every source by `StructureSystem`). The
cells, not the source's own collider: all the trees of a forest cell ask about the same ground, so none can
close a clearing around someone, and everything that is due comes back the moment they leave. A source that
keeps its body, and an animal, which stands on no cells, wait for nothing. Debug, in Play Mode: Deplete Now /
Regrow Now on a `ResourceSource`, Deplete / Regrow Sources on a `Structure` (a whole forest cell at once).

All three spawner kinds implement **`IStructureSpawner`** — `Warmup` (once, on placement: register, a
resting unit per slot / the den's animals let out / the coop's pen filled), `RefreshFromStats` (the sheet changed) and
`Teardown` (give everything back synchronously, for a run teardown and a sale; `OnDestroy` is too
late for both) — and `SpawnSystem`'s registry reaches every live one through it. Nothing empties a
spawner mid-run. Internals are deliberately NOT shared: the unit launch→return→rest slot cycle,
the animal die→cooldown→replace cycle and the coop's fixed flock have nothing in common beyond that contract.

---

## The Island — generation, zones, drawing

**Generation** is a port of `Prototypes/IslandShapeLab` (its README is the spec). The island grows
section by section — the start, then one zone per age — and `IslandGenerator` (plain C#) decides only
which cells exist:
- `GenerateStart()` / `Propose(n)` sample candidate shapes, each valid on its own against the island
  as it stands (`IslandShape`: area within ±10% of the target, `minWidth` everywhere, connected, no
  holes, narrow bays filled, a broad join, a usable interior). Sampling is grouped by shape FAMILY
  (translations and rotations), so a shape proposed often gains no odds.
- `Populate(candidate, biome, house)` fills one with a biome's content (`IslandContent`: reservations
  first, then mountains, a river and scattered objects, each only where the island stays reachable —
  counting the PLANNED bridges as walkable). Content draws from its own rng streams
  (`IslandRng.Derive`), so populating three candidates never changes the shapes still to come.
- `Commit(candidate, content)` makes it an `IslandSection`: permanent cells, plus the
  `IslandSectionContent` (biome, features, and the generator's own reservations, which the game never
  sees). A candidate proposed before another commit is stale, and the generator throws.

Everything is drawn from `IslandRng` (PCG32, not `System.Random`, whose sequence differs between
runtimes), so a seed plus the same picks rebuilds the same island. The rules are `IslandRules` on the
`StartConfigDef` (with `islandSeed`: 0 = random, and the seed used is logged). They are hard
constraints, never loosened on the fly: when no valid zone exists, that is reported and the age goes
on without growing — the seed sweep in `IslandShapeTests` is what keeps a tuning from failing in
play. A biome is a
`BiomeDef` asset: the `IslandBiome` profile (terrain, budgets in % of the zone, river chance,
mountain and river defs, `IslandObjectRule`s — chance, min..max, weight, clustered), its tile set,
and the zone card's name, description, collage and preview colour. The start is `StartConfigDef.startBiome` (a
gentle profile) plus `house` and `pier`, whose footprints the start zone keeps clear. The pier is
start content that stays put for the whole run: `IslandContent.PierSlot` puts it on the start's east
coast (rightmost column first, no land east of it in its rows), and `PierLane` keeps the sea in front
of it open to the horizon — `Propose` rejects any later zone whose cells, repair fill included, would
cross it, so the island can never grow over or around the pier. Mountains and rivers are
STRUCTURES, not terrain: `TerrainType` (Grass / Forest / Desert) is a zone's ground, read by
`allowedTerrain` and the painter, and the sea is simply the absence of a cell. `IslandSystem`
validates every biome at run start (a bad one is reported and skipped) and places a zone's content
through `StructureSystem.PlaceInitial` — the same registry as anything the player builds.

**The zone pick.** `IslandSystem.ProposeZones()` → `ZoneOffers.Build`: one proposal per biome, biome
i starting on shape i and falling through to the others; a biome that fits nothing gets no card (a
warning). Each `ZoneOffer` (biome + shape + content + counts per `StructureDef`) is populated BEFORE
the pick, so the pick commits exactly the shape that was shown. It runs
synchronously on the frame the age is bought — a few ms for three biomes even on a late island.
An age a meta perk makes FREE (`RunContext.freeAgesLeft`) goes through the same pick: the player still
presses the button and chooses the zone, only the price is gone.
`ZoneSelectionUI` puts up a `ZoneCardUI` per offer: the biome's name, a window onto its collage and a line on
what it is like (the counts are no longer on it). While the pointer rests on a card its window travels round the
collage (`ZoneCollageView`); hovering a card gives it the focus, which is
sticky: only the focused zone is drawn (`ZonePreviewOverlay`, a quad mesh in the biome's preview
colour) and the camera goes to it (`CameraController.SetExtraBounds` lets the clamp reach the water,
`FocusOn`); the focused card stands up out of the row. A plain click publishes `ZoneSelectedEvent`. There is no cancel — the age is paid on entry.

**Drawing.** The grid is the truth; `IslandDrawing` (plain C#) only decides which of its cells the
island's tilemaps SHOW — ground, decor, trim and the borders — which is what lets a committed zone stay
hidden and then rise. `IslandTilePainter` (static) picks each cell's piece from its neighbours, each
terrain in its biome's `IslandTileSet`; the coastline outline is drawn on WATER cells, on two
collider-less tilemaps of its own, so the grid stays exactly the playable cells: the HORIZONTAL trim
(the band under land to the north) and the VERTICAL trim (the column beside land to the east or west),
drawn over it. Each piece has one owner, the land cell that shapes it, and takes that cell's terrain;
a bay's inner corner is simply one of each, so it needs no art of its own and a corner between two
biomes draws each piece in its own biome's colours. Decor (the tile set's light/dark
lists) lands on a share of the land cells, on its own tilemap; whether a cell has one and which are two
per-cell hashes of the island seed, so a cell keeps its decor through a rise and a new run gets new decor.
Every island tilemap sits on the `Island` sorting layer; what lies ON the land — a field, a stump,
stubble, rubble — is on `Ground` right above it (the zone preview and the build territory too, at
1001; the build grid draws on `Mesh`, over everything), so no Order on one side can ever compete with
the other. During a rise `IslandBend` bends the land as one sheet: a height per grid corner in a small texture
that the "Little Peeps/Sprite Lit Bend" shader reads per vertex, so neighbouring tiles never come
apart; the old island is pinned, and what stands on the land rides up by the height under its root. A rising
zone's own ground tiles are drawn as the pieces they will be in the FINISHED zone from the moment they land
(`IslandTilePainter.Land.ShapesAsLand`), so no tile turns from a corner into a plain one as its neighbours come;
the coast around them and the old land follow what is on screen.

**The rise's effects** are slots on `IslandRiseProfile`, each a shared emitter (real particles), timed by
`IslandRiseSchedule` off the clock, so the count is the same however time is cut into frames: bubbles over each
cell until its tile breaks the surface, at a rate climbing from `bubblesPerSecondAtStart` to
`bubblesPerSecondAtBreach`, so the water comes to the boil ahead of the wave (a phase per cell keeps the zone from
pulsing); a splash at the breach (`splashShare` of the tiles); a touch-down; clods where a structure pops (none off
a river cell); and sparkles at the finale that travel with the breath (`finaleShare` of the cells). The shares are
drawn once per cell, so raising one only adds cells to those already going off.

**Borders between biomes.** Terrains CASCADE: `IslandSystem.borders` lists them top first (meadow
over forest over desert; a terrain left out lies under all of them), and where two meet the upper one
draws the border with its own `TerrainBorderSet` on its own tilemap — a fringe (`Over…`) on the lower
cell, an edge (`Edge…`) on its own. So a covering terrain needs one set of art whatever lies under it,
and a cell where three terrains meet just carries a piece on each of two layers. The art may only use
its own terrain's colours (and neutral in-betweens) — a pixel of the neighbour's colour would tie it to
that one neighbour. `IslandBorderPainter` (static) decides from the 4 side neighbours on the drawn land,
so a cell turning land or water changes only the 3×3 around it and `RepaintAround` stays exact. A set
can reach further than the cascade: `edgeAllRound` edges its terrain toward everything else and the
sea, `overSea` spills its fringe onto the sea's cells along the shore (the sea lies under every
terrain) — but a fringe never goes onto a terrain ABOVE its own: that border is the upper terrain's,
and that is what keeps the cascade. A row without art still holds its terrain's place (the meadow,
until it has a set, so the forest does not take it for lower). 16 pieces per set are enough because
the generator never squeezes a cell between one other terrain — or the sea — on two opposite sides
(zones are ≥ 2 thick, the island ≥ `minWidth`, sea gaps narrower than `minBay` are filled). The order
lives in ONE place: `IslandDrawing` sorts the border tilemaps by the list (on the ground's sorting
layer — `Island` — over ground, decor and both trim layers, the lowest covering terrain first),
whatever their renderers say.
The model is per-terrain layering flattened: with opaque ground tiles, a lower terrain's fringe under
an upper terrain's ground would never be seen, so it is simply not drawn — one ground tilemap keeps
the coast collider and the rise as they are.

**Water.** `WaterSystem` draws the sea: one quad in the "Little Peeps/Water" shader, which puts its corners
on the screen's corners, so it covers every frame and nothing has to follow the camera. Colour and flow
strokes are `M_Water`'s; `WaterFlowStrokes` maps the artist's tile at start so that each stroke lives on its
own. What lies on the sea along the coast belongs to the island: `IslandDrawing` draws it on the `Island`
layer, under the land. The waves are the outline's third layer, the artist's frames (`CoastWaveSet`) swapped
tile by tile on real time (`CoastWaveTiles`); the island's shadow is one tile under each band of the outline;
a structure's `WaterProjection` is a dark block and a lighter one hanging from its footprint, which land to
the south simply covers. From the bottom: sea → gradient canvas (`Water` layer, order 1) → shadow and
projections → waves → island. In a rise the waves and the shadow's top edge bend with the land, and a
projection rides with its structure.
`UnscaledShaderTimeFeature` (a URP renderer feature) feeds shaders unscaled time, so the sea keeps
moving through every pause.
The gradient canvas is the `WaterGradient` prefab: plain Images in screen space, so it does not move with the
camera. The RIVER's water is a stand-in until the artist draws frames: `RiverMaterial` turns on `_RIVER_WATER` in
"Little Peeps/Sprite Lit Bend" (`RiverWater.hlsl`), which lights up a share of the art's deep texels now and then.
Nothing flows — a straight piece is laid both ways round, so a current would run against itself — and the art must
be a whole texture, not a sheet's slice.

---

## The Offering Cycle — the run's frame

Ages expand the island and grant production bonuses. Offerings ask for resources at fixed intervals
of play time and award perk picks. The normal island has 30 offerings. Paying the last one awards
its perk pick and lets the player continue building and advancing ages.

**Offering schedule.** `OfferingScheduleDef` stores the length of a segment in seconds, a list of
cycles and their resource quotas, and the frequency of special cycles. The normal schedule sets
`stopAfterLastCycle`. Schedules that repeat their final entry use `growthPastEnd` to scale it.
`QuotaFor` sums duplicate resource rows before rounding and payment. `SegmentsFor`, `SecondsFor` and
`StartSegmentFor` determine each cycle's duration and position on the time strip.

**Balance baseline.** A run starts in Age I and can buy 19 expansions through Age XX. Each row below
gives the price to enter that age and the timed offerings that use its resource mix. Ages II–XII
each supply the mix for two offerings. Ages XIII–XX each supply the mix for one.

Offerings 1–5 cost 7, 27, 100, 316 and 1,000 units respectively. Offering 6 costs 1,189 units.
Totals reach 7,500 at offering 10, 75,000 at 20 and 750,000 at 30.
To reproduce offerings 6–30, interpolate geometrically between the original milestones of
1,000 at 5, 10,000 at 10, 100,000 at 20 and 1,000,000 at 30. Round each total to the nearest
unit, multiply by 0.75 and round again, with halves rounded up. Split the result in proportion
to the corresponding age's prices. Assign whole units first and give any remaining units to the
largest fractional shares. The schedule stores the resulting amounts. Advancing an age preserves
the current quota and elapsed play time.

| Entering age | Food | Wood | Stone | Coins | Metal | Offering cycles |
|---|---:|---:|---:|---:|---:|---|
| II | 10 | 16 | — | — | — | 1–2 |
| III | 24 | 36 | 6 | — | — | 3–4 |
| IV | — | 55 | 22 | 8 | — | 5–6 |
| V | — | — | 40 | 24 | 12 | 7–8 |
| VI | 50 | 60 | 32 | 20 | 16 | 9–10 |
| VII | 75 | 85 | 50 | — | — | 11–12 |
| VIII | — | 100 | 65 | 35 | 30 | 13–14 |
| IX | 95 | — | 75 | 50 | 42 | 15–16 |
| X | 100 | 120 | 65 | 55 | 40 | 17–18 |
| XI | 165 | 175 | 85 | — | — | 19–20 |
| XII | — | 195 | 110 | 85 | 55 | 21–22 |
| XIII | 180 | — | 130 | 100 | 75 | 23 |
| XIV | 220 | 250 | — | 100 | — | 24 |
| XV | 185 | 215 | 125 | 85 | 75 | 25 |
| XVI | — | 300 | 180 | 135 | 115 | 26 |
| XVII | 300 | — | 220 | 155 | 145 | 27 |
| XVIII | 370 | 400 | 170 | — | — | 28 |
| XIX | — | 420 | 275 | 195 | 175 | 29 |
| XX | 360 | 400 | 240 | 180 | 160 | 30 |

The first two offerings cost 3 Food and 4 Wood at 1:30, then 10 Food and 17 Wood at 3:30.
The first Stone payment is 9 Stone at 6:00, the first Coin payment is 94 Coins at 10:00, and
the first Metal payment is 297 Metal at 16:00. Segments last 10 seconds. The first five cycles
last 90, 120, 150, 120 and 120 seconds. Cycles 6–30 each last 180 seconds, so offering 6 is due
at 13:00 and offering 30 is due after 85 minutes of play.
Every cycle offers common perks (`specialEvery` is 0).

Each purchased age adds 10% to production, except Ages IX and XX, which each add 20%.
Together they grant +210% by Age XX. Age cards generate their bonus text from the same modifiers.

**Building prices.** Each building costs a single resource. The number of standing copies determines
the price of the next copy.

| Buildable item | Base price | Existing growth per standing copy |
|---|---|---|
| House | 6 Food | +3 Food |
| Hunter rack | 5 Food | +1 Food |
| Miner rack | 5 Food | +1 Food |
| Blacksmith rack | 8 Food | +1 Food |
| Stable | 20 Food | +5 Food |
| Tavern | 30 Food | +4 Food |
| Goose Coop | 8 Food | none |
| Bamboo | 4 Food | +1 Food |
| Wheat | 4 Wood | +1 Wood |
| Farmer rack | 3 Wood | +1 Wood |
| Lumberjack rack | 3 Wood | +1 Wood |
| Fence | 1 Wood | +5% of base, rounded |
| Bridge | 5 Wood | +1 Wood |
| Quarry | 20 Wood | doubles |
| Bloomery | 20 Wood | +3 Wood |
| Market | 25 Stone | +5 Stone |
| Smithy | 30 Stone | +5 Stone |
| Mill | 20 Stone | +3 Stone |
| Sawmill | 20 Stone | +3 Stone |
| Iron Sand Sluice | 20 Stone | +3 Stone |
| Rice Paddy | 20 Stone | +4 Stone |

The starting House is free and counts toward price growth, so the next House costs 9 Food.
The starting stock of 10 Wood can fund a Wheat field. Unassigned workers gather 0.5 Food from ripe
Wheat and 0.5 Wood from ripe Bamboo, half as much as from a berry bush or birch respectively.
Farmers gather 1.5 Food from Wheat and Lumberjacks gather 1.5 Wood from Bamboo. Both crops regrow
in 20 seconds before modifiers.

| Age | Buildings unlocked |
|---|---|
| I | House, Wheat, Bamboo, Fence |
| II | Farmer’s Rack, Lumberjack’s Rack, Bridge, Quarry |
| III | Miner’s Rack, Hunter’s Rack, Market, Goose Coop |
| IV | Mill, Sawmill, Bloomery |
| V | Smithy, Stable, Iron Sand Sluice |
| VI | Blacksmith’s Rack, Tavern |

Rice Paddy appears in Tier I when the player picks its unlock perk. Ages VII–XX grant land and
production bonuses. Building-specific perks start appearing once their buildings become available.

In Age II, unassigned workers can gather Stone from natural rocks or work a Quarry. The Quarry starts
at 0.5 Stone per hit for unassigned workers and 2 for Miners, before impact speed and bonuses.
Age III opens the Market, which costs 25 Stone and pays Coins to visiting workers. It can stand on
cleared ground in every biome. Hunters can also earn Coins from foxes. In Age IV, an unassigned
worker can earn Metal at the Bloomery by burning nearby trees or Bamboo. Its third hit pays Metal
after two fuel hits. This provides Metal before the Smithy and Iron Sand Sluice open in Age V.

**`OfferingSystem`** holds the schedule and does three things: runs the clock (`Advance`, stopping AT
the end so it still reads "time's up" when the caller acts), pays the WHOLE quota out of the stock or
nothing (`CanOffer`, `TryOffer` — through `AddResource`, never the harvest gateway), and turns the
cycle (`NextCycle`). It decides nothing about WHEN: `GameplayContainerState` advances the clock only
while `PlayingState` is current and opens `OfferingEndState` when the cycle runs out — the only place an
offering is paid. The state is on `RunContext` (`offeringCycle` / `offeringElapsed`), so the system
holds nothing a new run must reset; `Duration` is the current cycle's own (its segments ×
`SegmentSeconds`); the current quota is cached per (run, cycle) because the HUD asks every frame. `RewardGrade`
(special cycle → `PerkGrade.Special`) is read before `NextCycle` so the final offering awards its usual pick.
After the last payment, `offeringCycle` points past the list and the HUD hides the offering clock.
Loading that island preserves its completion. A new island starts at offering 1.
No schedule or an empty one = the cycle is off (a warning): no quotas, no wrath, no perks from offerings.

**Time is counted in segments.** A segment always lasts `segmentSeconds` and is always as long on the
strip, so the strip moves at ONE speed for the whole run — a longer cycle is just more years before its
offering — and `segmentSeconds` is the one knob for the pace of a run. A cycle is a whole number of
segments, so every cycle starts and ends on a tick of the strip. There is no early offering: the quota
is paid in the end-of-cycle window or not at all. Overshoot earns nothing extra.

**Two perk pools.** `PerkDef.grade` (`Common` / `Special`). An ordinary offering and the start-of-run
pick roll the common pool, a special cycle's offering the special one; the pools never mix. Fewer
special perks than cards are offered as they are; an EMPTY special pool (none authored, all taken, none
unlocked at this age) falls back to the common one (logged) — the offering was paid. The mechanism is idle
today: the schedule has no special cycles (`specialEvery` 0) and every perk is authored `Common`.

**The end of a run.** The gods' wrath, accepted in the end-of-cycle window, is the only way a run ends:
`CashIn` (no age gate — a run too young to beat a record is paid only for the time it was played) → the meta
screen. Between the two the run's times go to the statistics (`Statistics.RunEnded`, see *Statistics*). The pier no longer ends a run; its `Pier` marker stays on the prefab for whatever the pier becomes next.

**HUD.** `TimePanel` — the time strip at the top: a belt of years crawling toward NOW (the circle), the
offering waiting at its right end and, once the belt brings its place there, riding it into the circle
— and its `OfferingTooltip` (years left and the quota, red where the stock is short). Under the strip,
`OfferingWarning`: "NOT ENOUGH FOR OFFERING:" and what is still missing, up only in the last few years
before the offering and only while the stock is short — it goes the moment the quota is covered.
All three are laid out from the clock, never animated on their own (see the UI table) — the warning's
breathing aside, which is real time. The end-of-cycle
window is `OfferingWindow`, a screen of its own: what the gods want, **Pay the Offering** (dead while the
stock is short) and **Face the Wrath** (held to confirm — it ends the run).

---

## Three Contexts

### RunContext — resets on prestige
**Owner:** `RunManager` creates it in `StartNewRun()`. Long-lived FSM states take the `RunManager`
and read `CurrentRun` at the point of use; MonoBehaviour systems that cache it re-bind on
`RunStartedEvent`. Never hold a `RunContext` in an object that outlives the run — that exact bug
shipped once (see `GameplayContainerState`).

| Field | Type | Purpose |
|-------|------|---------|
| `seed` | `int` | The run's seed, chosen by `RunManager.StartNewRun` (the start config's `islandSeed`, else a random one): the island is generated from it, and every roll the run makes is derived from it and the roll's number — so a game closed on a choice and continued is offered the same choice (see *Saves*) |
| `perkRolls` | `int` | How many perk rolls the run has made; the next roll's dice are `IslandRng.Derive(seed, Hash("perks"), perkRolls)` (`PerkSystem.RollPerks` counts it). Carried by the save |
| `resources` | `Dictionary<ResourceType, float>` | The wallet: current resource amounts (float; display floors at show time). Holds the starting amounts until the run-scoped systems start (the start config's, the meta perks' — or the save's, on Continue); from `ResourceSystem.Initialize` on, `ResourceSystem` keeps it equal to the bar — `AddResource`, the one place the wallet changes, writes every new amount into it — and the save takes it from here. During a run change it through `ResourceSystem`: a write here alone does not reach the bar |
| `structures` | `Dictionary<Vector2Int, StructureInstance>` | Live cell-structure registry (origin cell → instance) |
| `bridges` | `Dictionary<Vector2Int, StructureInstance>` | What stands OVER another structure (`onWater`), by its cell — apart from `structures`, where the river it covers keeps its own entry at that same cell |
| `fences` | `Dictionary<Edge, EdgeInstance>` | Live edge-structure registry |
| `currentAge` | `int` | The age NUMBER the player sees: a run starts in the Age I (`RunContext.FirstAge = 1`, the field's default), each transition bought adds one. `requiredAge` and `minAge` are on the same scale and compared as they stand — no `+1` anywhere; transitions bought = `currentAge − FirstAge` |
| `perksChosen` | `List<PerkDef>` | Every perk LEVEL taken this run, in the order taken — a perk at level 3 stands here three times. `PerkLevel(perk)` counts them; the HUD panel reads the first-taken order and the level off the same list, so nothing beside it can disagree |
| `offeringCycle` / `offeringElapsed` | `int` / `double` | The offering cycle (`OfferingSystem`): the cycle the run is in (1-based) and the seconds of play it has run. Plain numbers, so a save carries them like the age. The seconds are a double for `playSeconds`' sake, see there |
| `playSeconds` | `double` | Seconds of normal play so far — what prestige pays the time term for. Counted by `GameplayContainerState` beside the offering clock, not read off it, so the time counts with the cycle switched off too. Both clocks are doubles: a run can only end where a cycle ends, which may be exactly on a paid interval, and a long float sum of frame times drifts — the cycle clock would end the run a moment short and lose the point |
| `runSeconds` | `double` | Seconds the run has lasted, the windows over it included (perk and zone picks, the island rising, the offering window) — everything but the pause and the meta screen after the end. Real time, each frame capped at `Time.maximumDeltaTime`; counted by `GameplayContainerState.TickRunTime`, carried by the save. Not used by the game: it goes to the statistics with `playSeconds` when the run ends — the gap between the two is the time spent in windows |
| `perkPicksOwed` | `int` | Perk picks owed at the run's start, shown in a row before play begins: one from Start Perk Pick. Common pool. Dropped whole when a roll comes up empty |
| `freeAgesLeft` | `int` | Ages the run can still enter without paying (Free Age). While it is above zero the next age is free, so these are always the run's first ones; `TriggerAgeCmd` uses them up, the Expand Island button and the price tag read it |
| `chosenZoom` | `int` | The view the player picked with + and − this run, an index into `CameraController`'s zoom levels; `NotChosen` (−1) until the first press, and while it is, the view follows the age. Set by `CameraController`, carried by the save, so a continued run looks the way the left one did |
| `upgrades` | `List<GlobalUpgradeDef>` | The meta perks in effect this run, each once: what the profile holds and what the start config gives. Put in by `Grant(upgrade)` and nothing else — it records the upgrade and applies it, a second grant of the same one does nothing. Decided while the run is built and never after; perks that wait for one read it (`PerkDef.requiresUpgrade`) |
| `standing` | `Dictionary<StructureDef, int>` | How many of each structure stand, generated ones included — `CountOf(def)`, for the build limit and the growing price. Kept by `StructureSystem`; derivable from the registries, so it needs no place in a save |
| `unlockedStructures` | `HashSet<StructureDef>` | Structures a perk has opened this run (Unlock Structure Perk), for defs marked `lockedUntilPerk`. Derived from `perksChosen` |
| `harvested` | `Dictionary<ResourceType, float>` | Everything PRODUCED this run, credited by `AddHarvest` only — the prestige ledger; spends/refunds never land here |
| `stats` | `RunStats` | Accumulated bonus layer; see below |

`StructureInstance` = `Def` + `RuntimeObject` (`Structure`) + `Cell` + `UnderConstruction` (still a
site: `RuntimeObject` is the `ConstructionSite`, not the building); `EdgeInstance` is the same with an
`Edge`, and keeps its own `UnderConstruction` too (a saved run puts a fence site back up as one).
`RuntimeObject` is never saved — it is rebuilt from the def. **Rule:** do not introduce run state that
cannot be rebuilt from a def + an id, beyond the few numbers a structure's parts declare themselves
(`IRunState`); that is what keeps a run save small. The island is the one thing saved whole: a snapshot
of its sections (`IslandSnapshot`), not its seed plus the zones picked — a retuned biome would spend its
rolls differently, and the same seed and picks would then rebuild another island under the saved
structures.

**Lifecycle:** `StartNewRun` first lets the saved run go (`SaveSystem.DiscardRun` — a fresh run must
never be followed by the one it replaced), tears the previous run down (`EndRun`: structures → spawn
system), creates a fresh context, seeds it from `StartConfigDef` (baseline modifiers, resources, then the meta
perks the config itself gives, `startingUpgrades`), adds the meta perks bought with prestige
(`PrestigeSystem.ApplyUpgrades`), initialises the run-scoped systems, picks the run's `seed`, generates the
island from it and the same config (rules, start biome, house and pier — the start zone places its own
content), and publishes `RunStartedEvent` LAST so observers re-bind to a fully built run. The meta screen's
Play, the main menu's Play after a progress reset and the debug "Restart Run" context menu
all go through this one path. The other way a run is built is `TryRestoreRun` — a saved run put back, see
*Saves*; it too tears the previous run down first and announces the new one last.

### MetaContext — persists to disk (JSON, `meta.json`)
**Owner:** `SaveSystem` loads it at boot (a fresh one when there is no readable file); `PrestigeSystem` is
the one writer — it earns (`CashIn` → `BankPayout`), spends (the screen's `TryTake` / `TryReturn`), reads
`globalUpgrades` into every new run (`ApplyUpgrades`) and resets it (`ResetProfile` → `ResetProgress`,
Settings → Reset Progress). `ResetProgress` clears the object IN PLACE: `PrestigeSystem` holds this one,
and a fresh instance would leave it banking into the old. `ForgetUnknown` drops taken upgrades the
catalogue no longer has (renamed or removed since the save) — their points come back as free, and
`PrestigeSystem.Initialize` saves the profile without them at once; with no catalogue assigned nothing is
dropped.

| Field | Type | Purpose |
|-------|------|---------|
| `prestigePoints` | `int` | Everything ever banked. Never spent DOWN: a taken upgrade holds its price |
| `agePointsAwarded` | `int` | Record: age-term points already paid to this profile |
| `harvestPointsAwarded` | `int` | Record: harvest-term points already paid |
| `globalUpgrades` | `Dictionary<string, int>` | The meta perks taken: `GlobalUpgradeDef.id` → the points it holds (`[NonSerialized]`); one returned leaves no row |

`payout = max(0, ageTerm − agePointsAwarded) + max(0, harvestTerm − harvestPointsAwarded) + timeTerm`.
Two terms are RECORDS, paid only for what a run BEATS; the third is paid in full by every run
(`PrestigeFormula`, on `PrestigeSystem`):
- **Ages** — the sum of `agePoints` over the ages entered: a list, element 0 the Age II; past its end the
  last element repeats, an empty list pays nothing. The scene pays 1 per age.
- **Harvest** — `floor(coefficient × weightedHarvest ^ exponent)` over `RunContext.harvested`. The scene's
  `coefficient` is 0: the harvest pays nothing today.
- **Time** — `pointsPerInterval` per WHOLE `minutesPerInterval` of `RunContext.playSeconds` (the scene: 1 per
  5 minutes; 0 minutes = off), so a run that beats nothing is still worth something. No record, and the
  remainder is lost with the run: carried over, points could be gathered by idling through first cycles and
  taking the wrath, never paying an offering.

`BankPayout` raises each record with `Max`, never assignment. The records are stored as POINTS so both
terms subtract the same way; the cost is that retuning `PrestigeFormula` does not re-price what was
already paid.

**Spending:** an upgrade is taken whole, once, for its price (`GlobalUpgradeDef.Cost`).
`globalUpgrades` maps id → the points that upgrade holds (its price when taken); absent = not taken.
`PointsInvested` = Σ held, `FreePoints = prestigePoints − PointsInvested` — the number the screen
shows. `TryTake(id, cost)` needs the whole price free and refuses a second take (`CanTake` is that rule, and
the price's colour reads it too, so the screen can never promise a purchase that is then refused);
`TryReturn(id)` gives back exactly what the upgrade holds, so re-spending is free and there is no second
balance to keep in step. The rules take plain ids and prices, not defs, so they are tested offline. There are no levels:
a bigger step of the same bonus is another upgrade with its own icon and price.

**Lifecycle:** loaded in `GameBootstrap.Awake` → earned on a cash-in, spent on the meta screen → saved
after EVERY change (`PrestigeSystem.SaveProfile`): the cash-in, each take and each return, and again on
the meta screen's Play, before the next run reads it. So quitting at any moment loses nothing of it, and
there is no save on quit.

**Serialization note:** `Dictionary<>` is not supported by `JsonUtility`; `ProfileFile` writes
`globalUpgrades` as a list of (id, points held), sorted by id, so the same profile always writes the same
file (see *Saves*).

### SessionContext — runtime only, never saved
**Currently not instantiated and referenced by nothing** — a drag-era leftover kept as the future
home for session-scoped data. Its fields (`unitPool`, `draggedStructure`, `hoveredCell`) are stale;
`PlacementController` and the tools keep their own state.

---

## Saves — the profile and the run's bookmark

Two files in `Application.persistentDataPath` (on Windows `AppData/LocalLow/<company>/<product>/`). The
folder follows Player Settings → Company Name, still `DefaultCompany`: set it before release, since a
later change moves the saves out of the game's reach. The settings are not saves: they belong to the
machine, in `PlayerPrefs` (`GameSettings` — sending statistics among them), so a progress reset never
touches them.

| File | Holds | Written | Deleted |
|------|-------|---------|---------|
| `meta.json` | the profile — `MetaContext` in `ProfileFile`'s format | after every change to it (see *MetaContext*) | Reset Progress (`SaveSystem.DeleteSave`) |
| `run.json` | the run left in the middle — `RunSnapshot` in `RunFile`'s format | only when the game is LEFT: the pause's Main Menu, Quit, the window closed (Alt+F4 included), Play stopped in the editor (`GameBootstrap.OnApplicationQuit`) | Continue (`ConsumeRun`), a fresh run (`StartNewRun` → `DiscardRun`), the cash-in — FIRST, before a point is banked, so a paid run can never be continued and paid again — and Reset Progress |

Test mode plays on `meta_test.json` / `run_test.json` beside them (`TestMode.Apply` →
`SaveSystem.UseFiles`, before the profile is loaded), so test runs never touch the real profile, and
Reset Progress in test mode resets only the test one.

**Writing safely — `SafeFile`.** Text in, text out; what the text means is the caller's. `Write` puts the
new text in `<file>.tmp` and swaps it in with `File.Replace`, keeping what it replaces as `<file>.bak` —
at every moment one complete file is on disk, and a failed write leaves the files as they were.
`TryLoad` reads the main file, then the backup. A file that is there but unreadable is set aside as
`<file>.unreadable-<time>` — never deleted or overwritten, so nothing is lost for good and a player's
report can still be looked into. `SafeFile` only reports; `SaveSystem` says in the console what happened,
once (`[Save] …`).

**The format.** Plain, readable JSON with a `version` and a `checksum` (SHA-256, `SafeFile.Checksum`).
The checksum is a DAMAGE check, not a lock: a write cut short or a flipped byte reads as another file, and
loading falls back to the backup instead of reading nonsense. A local save can always be edited —
encryption would not help with the key shipped inside the game — and in a single-player game that only
spoils the editor's own game (decided 2026-11-26). The version is checked BEFORE the checksum, so a file
from a newer game is reported as that, not as damaged.
- `ProfileFile` (version 1): indented; the checksum is over the data re-serialized compactly, so the
  file's layout does not matter, only what it says. Upgrades sorted by id.
- `RunFile` (version 2): compact; the checksum is over the file's own TEXT with the checksum left empty,
  not over a re-serialization — a field added later reads as its default in an older file and leaves that
  file's text, and so its checksum, as it was. Adding to the format needs no new version; only a change an
  older file cannot be read under does. Version 1 files are refused (only the team had any); once
  players have saves, an older version is to be read, not refused.

**The run is a bookmark.** Written only when the game is left, deleted the moment the run is continued:
while a run is being played there is nothing on disk to go back to, so killing the game cannot roll a
run back (frequent saves would be abused in a roguelite: restart whenever something goes wrong). The
price, accepted: a crash or a killed process loses the run — never the profile. What gets written is the
snapshot HELD in memory (`SaveSystem.HoldRun`): `PlayingState` calls back on every `Exit` (`onLeave` →
`GameBootstrap.CaptureRun` → `RunManager.Capture`), so leaving normal play for any window — a zone or perk
pick, the end of a cycle, the pause — holds the run as it stood just before it, and a game closed in that
window comes back to it with the window opening again. Closing from normal play itself snapshots afresh
(`GameplayContainerState.InNormalPlay`). Nothing held — no run entered this session, or the bookmark
already on disk is the latest — writes nothing. That is why the start perk pick is taken off the debt by
`PerkSelectionState.Enter` (`ForOwedPick`) and not by its caller: the snapshot taken as normal play is
left must still owe it.

At boot a readable saved run is restored (`RunManager.TryRestoreRun`) and is the main menu's backdrop,
offered as Continue; its file stays until Continue is chosen (or the progress is reset), so quitting from
the menu keeps it. A run that reads but cannot be put back (a zone's biome is gone, no structure catalogue) is set
aside (`SetAsideRun`), not deleted — fix the cause, rename the file back, and it continues — and a fresh
run is built instead.

**What a save holds — `RunSnapshot`.** Plain numbers and ids only, so `Capture` is a copy made in a
moment (its time is logged) that can wait in memory: the seed and `perkRolls`; the island's sections
(`SectionSave`: the cells AND the zone's whole generation plan, `IslandSectionContent` — rivers,
mountains, kept passages, the pier lane; every future zone is planned around the old ones, so the plan
must come back exactly, not just the land); everything that stands, natural features included — the
ground first, then what stands over water (a bridge needs its river under it), then the fences — each as
id + cell or edge + still a site; the wallet as it stands and the harvest ledger (types by NAME, so a
reordered enum cannot shift them); the age; the perks by id in the order taken (a perk at level 3 three
times); the meta perks the run was built with (by id — as they were then, not as the profile is now); the
offering cycle and its clock, the play time and the run's whole time (`runSeconds`, for the statistics; an
older file reads it as 0), the owed picks, the free ages, `tiredGoHome`, the view picked with + and −
(`chosenZoom`; an older file reads it as not chosen). Lists are written in a fixed order, so the same run
writes the same file.

**`Capture` reads `RunContext` and the structures' parts (`IRunState`) — nothing else.** Run state kept
only inside a system is lost on every Continue, with no error anywhere. The wallet was exactly that until
2026-12-03: its live amounts were only in `ResourceSystem`'s `ReactiveValue`s, `RunContext.resources` kept
the starting ones, and every continued run came back with the wallet it began with. Now `ResourceSystem`
writes each change into `RunContext.resources` (`RunWalletTests`), as it already did with `harvested`. A
new number a run must keep goes on `RunContext` (or into a part's `IRunState`), then into `RunSnapshot`,
`Capture` and `TryRestoreRun`.

Not stored, rebuilt on load:
- **The stat sheet** — every modifier in it comes from somewhere, so stored ones could only disagree:
  the start config's `startingModifiers` → each meta perk's `GlobalUpgradeDef.AddStats` → the ages
  entered (`AgeSystem.DefOf`) → the perks replayed level by level (`ApplyPerk`, which also reopens the
  structures they unlock). **Rule for meta perks:** a kind that writes the stat sheet does it in
  `AddStats` and calls that from its `ApplyToRun`; anything else it puts into the run (resources, a pick
  owed, free ages, a start structure, a flag, a perk already taken — `StartPerkUpgradeDef` puts it into
  `perksChosen`, which the save replays like a picked one) stays in `ApplyToRun` only — it happens once, and
  the save carries its result. Written straight from `ApplyToRun`, the bonus is lost in every continued run; a
  one-time grant in `AddStats` would be granted twice.
- **The units** — fresh, each in its house, as at a run's start. Nothing of theirs is lost: a profession
  lasts one outing (the tool goes back to its rack at home) and a unit at home has its stamina back. They
  rest `restDuration` and fly out together. Animals come out of their dens again, geese as when a coop
  starts. Saving units, animals and geese where they are is a separate task for later (`RunFile` takes
  new fields without a new version).
- `standing`, `unlockedStructures` (from the perks), the drawing.

**Structures by id — `StructureCatalogueDef`.** A saved structure is found again through
`RunManager.structureCatalogue` (the asset `ScriptableObjects/StructureDef/Structure Catalogue Def`) — the
one list that knows every structure, since the palette, the biomes and the start config each know only
their own. **A new `StructureDef` goes into that list**, or every continued run drops it with a warning;
`StructureCatalogueTests` fails as soon as one is missing (and on an empty slot, an empty or a doubled
id). With no catalogue assigned, `TryRestoreRun` refuses loudly and the save is set aside rather than
come back as a bare island. Perks are found through `PerkSystem.FindPerk` (the perk catalogue), meta perks
through `PrestigeSystem.FindUpgrade` and the start config's `startingUpgrades`, a zone's biome by its
profile id among `IslandSystem.biomes` and the start biome. Whatever is gone from the game — or no longer
fits where it stood, a rule having changed — is left out with ONE warning naming all of it, and the run
goes on.

Putting it back: `IslandSystem.TryRestoreForRun` — a blank island on the saved seed (the same
`NewIsland` a fresh run builds), each section `IslandGenerator.Restore`d (not a `Commit`: there is no
proposal to check it against, the save is the record that it was valid) and committed to the grid with
its biome's ground, drawn once at the end; nothing is placed. Then `StructureSystem.RestoreStructure` /
`RestoreEdgeStructure` for everything that stood — validated like generated content, free (the cost was
paid), a site back up as a site that finishes as usual.

**A structure's parts — `IRunState`.** A component whose state a save carries declares a `StateKey` and
writes a few floats (`SaveState` / `LoadState`). `RunManager` collects them per structure with
`GetComponentsInChildren<IRunState>(true)` into `StructureSave.states` and puts them back in that order
RIGHT after the structure is instantiated, before any `Start` — so the views come up already showing it
and nothing replays (a felled tree is a stump, not a tree being reaped; no `Depleted` is published). A part
whose key is not where the save had it — the prefab changed since — keeps its fresh state, reported once
with the structure; `LoadState` must accept any numbers and clamp them. A site carries none.

| Key | Component | Values |
|-----|-----------|--------|
| `source` | `ResourceSource` | hits left, harvested or not, regrow timer (a harvested body is switched off as in `Deplete`) |
| `forge` | `ForgeHeat` | heat, overheated |
| `paddy` | `RicePaddy` | grown |
| `mill` | `Mill` | sacks stored, progress of the one grinding |
| `sawmill` | `Sawmill` | the end awaited |
| `den` | `AnimalSpawner` | animals out, the wait for the next — the first `Warmup` lets out no more than were out, so leaving does not undo a hunt |
| `bloomery` | `Bloomery` | the fuel charges the furnace holds (0 to `chargesToSmelt`) |
| `sluice` | `Sluice` | the stage the tray has settled to, the time toward the next one (none while it is full) |

`GooseCoop` carries nothing: its geese start over.

**No reroll by quitting.** Perks and zones are drawn with dice that depend only on the run's seed and the
number of the choice. `PerkSystem.RollPerks` draws from `IslandRng.Derive(seed, Hash("perks"),
perkRolls++)`, never `Random.value`; `IslandGenerator` redraws its shape dice after every `Commit` and
`Restore` from `Derive(Seed, Hash("expansion"), sections.Count)` (`ExpansionRng`), so what an age offers
depends on the seed and the island standing, not on how often anything was proposed before. Without it the
bookmark would be a free reroll: close the game on the zone or perk window, continue, buy again — new
cards. A change to the generator is checked with the explicit `Sweep` seed sweeps (`IslandContentTests`).

---

## Statistics — what the team is sent

`Statistics` (static, `Core/`) sends the team how long people play, through Unity Analytics (Unity Gaming
Services, package `com.unity.services.analytics`). Two numbers, and only one of them is ours:

- **Time in the game** — every session, the menus and the pause included — is Unity's own: the SDK's
  automatic events (`gameStarted`, a `gameRunning` every minute, `gameEnded`) make it on the dashboard.
- **Time in a run** — the event `runEnded`, sent once as the run ends on the wrath (`OfferingEndState`,
  after the cash-in): `runSeconds` (`RunContext.runSeconds`, the whole run with its screens) and
  `playSeconds` (normal play only), each in whole seconds. Their difference is the time spent in windows. A
  run thrown away by Reset Progress sends nothing.

**On by default, no question asked.** The player turns it off in the settings (`GameSettings.SendStatistics`,
in `PlayerPrefs`); off also asks Unity to delete what this machine has sent (`RequestDataDeletion`). If the
services did not start that session, the deletion is owed (a `PlayerPrefs` flag) and asked at the next start
that reaches them. The setting reaches the SDK as Unity's end-user consent (`EndUserConsent`,
`AnalyticsIntent` granted / denied) and is written there at every launch — our setting is the truth, the
consent only follows it. That API supersedes the SDK's `StartDataCollection` / `StopDataCollection`, which
must not be mixed with it.

**Never in the game's way.** `GameBootstrap.Awake` calls `Initialize` and nothing waits for it: Unity
Services start in the background, and without a network or a linked project the log says so once and the
statistics stay off for the session. The editor and development builds report to the `development`
environment, release builds to the default one (`production`), so play-testing never mixes with the
players' numbers.

**The dashboard keeps only what it knows:** `runEnded` and its two parameters are set up in the Event
Manager of each environment, or the event is dropped without a word. A new event or parameter is set up
there first (see SCENE_SETUP, *Statistics*).

---

## Stat System (RunStats) — base + modifiers

Game parameters follow a **base + modifiers** split, so bonuses stay data-driven and reset cleanly on prestige:

- **Base** values live in configs and never change: `UnitDef.speed`, `UnitDef.stamina`,
  `ResourceSourceDef.workerYields[worker].amount`, `ResourceSourceDef.regrowTime`, `Spawner`'s rest
  duration, etc.
- **Modifiers** accumulate on `RunContext.stats` (`RunStats`, plain C#). Sources only push
  `StatModifier` data: `StartConfigDef.startingModifiers` (run baseline, seeded by `RunManager`),
  `AgeDef.modifiers` (via `TriggerAgeCmd.Execute` — for a paid age and a free one alike),
  `StatPerkDef.modifiers` (via `ApplyPerk(run, level)` — the step of the level taken),
  and the meta perks at run start (`StatUpgradeDef.modifiers`, plain `StatModifier`s, added
  once by `RunContext.Grant` for every upgrade the profile or the start config gives).
- **One formula, everywhere:** `final = (base + Σflat) * (1 + Σpercent)`. Durations are ordinary
  stats on this same formula: a modifier scales the SECONDS, so "regrows faster" is authored as a
  NEGATIVE percent. No clamp, on purpose — a negative duration just fires instantly.

`StatModifier` (Data, `[Serializable]` struct) = `id` (`StatId`) + `unitScope` (`UnitType`, or
`anyProfession`) + `resourceScope` (`ResourceType`) + `sourceScope` (`ResourceSourceDef`, may be EMPTY) +
`structureScope` (`StructureDef`, may be EMPTY) + `kind` (`ModifierKind`: `Flat` / `Percent`) + one
`value`. One kind per modifier — a bonus that needs both is two modifiers; `Flat` / `Percent` are the
value as each bucket of the formula sees it. Drawn by `Editor/StatModifierDrawer`, which reads
`StatMeta.ScopeOf` and shows only the scope fields the stat actually uses.

`LevelledModifier` (Data, `[Serializable]` struct) — the same stat and scope fields under the same names,
with `steps` (one per level, what THAT level adds; 0 = no growth on it) in place of `value`. The bonus of
a perk bought in levels: `StatPerkDef.modifiers`, with a `levels`
count the step lists follow (`FitSteps` in `OnValidate`; a new level repeats the last step). `StepAt` /
`TotalAt(level)`; `With(value)` turns it into a plain `StatModifier`. The same drawer draws it, a
"Level N" row per step.

| `StatId` | Scope | Consumer (`stats.Apply` site) |
|----------|-------|-------------------------------|
| `ProductionGlobal` | none | `ResourceSystem.AddHarvest` — multiplier on every credited harvest |
| `ResourceYield` | profession × resource × source | `ResourceSystem.AddHarvest` — amount per hit |
| `YieldPerStructure` | resource × structure | `ResourceSystem.AddHarvest` via `PercentOf` — a yield percent for EVERY such building standing (`RunContext.standing`, sites counted), added into `ResourceYield`'s percents, so it is taken off the base and never compounds. Percent only |
| `AdditionalResourcePerHit` | resource × structure | `Structure.OnHit` — what a working hit on the building pays on top (the tax, see *One payer*). The base is 0 everywhere: Flat sets the amount, a percent only scales that flat |
| `UnitSpeed` | profession | `Unit.ResolveBaseSpeed` — re-resolved on every launch / resume / boost and on `Equip`, so "lumberjacks walk faster" reaches a villager the moment it takes an axe |
| `ShootRadius` | profession | `ArcherAbility` — how far a unit with a bow sees a target, on every search |
| `SpawnerRecharge` | none | `Spawner` — seconds a unit rests inside before launching |
| `UnitStamina` | none | `Unit.ResolveMaxStamina` — seconds of field work per outing (resolved on each launch) |
| `SourceRespawn` | source | `ResourceSource` — seconds a depleted source takes to regrow |
| `ForgeHeatPerHit` / `ForgeMaxHeat` / `ForgeCoolingTime` / `ForgeHotYield` | none | `ForgeHeat` — heat per paying hit, overheat cap, full cool-down seconds, yield multiplier at full heat (×1 until a perk adds to it) |
| `HouseCapacity` | none | `Spawner.ResolveCapacity` via `ApplyCount` — the one **materialised** stat: turned into slots + the global cap at `Warmup`, so a mid-run change is PUSHED (`RunStats.Changed` → `SpawnSystem` → `Spawner.RefreshFromStats`, growth only — `DecreaseCapacity` is a stub) |
| `MarketVisitHits` | none | `VisitZone.ResolveHitsPerVisit` via `ApplyCount` — counted hits per visit, resolved on entry |
| `DenCapacity` | source (the ANIMAL's def) | `AnimalSpawner` and `GooseCoop` via `ApplyCount` — animals one den (stable, coop) keeps; empty = every one of them. A den compares it with its live animals on every check; the coop's flock is grown by `RefreshFromStats` |
| `StructureLimit` | structure | `StructureDef.LimitIn` via `ApplyCount` — how many may stand (base `maxCount`). Never limits a structure left at 0, and none has a limit today |
| `TapRadius` / `TapBoostMultiplier` | none | `TapSystem.Radius` / `BoostMultiplier` — the ring at the cursor (a hold picks up by the same one) and the speed a tapped or let-go unit leaves at; read on every use |
| `CarryCapacity` | none | `CarrySystem.Capacity` via `ApplyCount` — units the hand carries at once. The base is 0: the first modifier is what OPENS carrying (the Peep Magnetism meta perk), later ones are room for more |

**The unit axis is the PROFESSION** (`Unit.Type`, what the worker does now — not what it was born
as). Only a stat read while the unit is out working can carry it: the house, the launch and the
stamina clock all happen before a villager has crossed a rack, so `SpawnerRecharge`, `UnitStamina`
and `HouseCapacity` are unscoped on purpose (a house rests whoever comes home).

**Counts** (`HouseCapacity`, `MarketVisitHits`, `DenCapacity`, `StructureLimit`, `CarryCapacity`) resolve through
`ApplyCount`: the formula's float rounded DOWN, so "+1" is authored as Flat and a percent on a small base does
nothing until it reaches the next whole. The floor (a house has at least one slot) is the caller's.

**Scope normalisation:** `StatMeta.ScopeOf` gives each id's mask; `RunStats.MakeKey` zeroes the
dimensions a stat does not use and derives `resource` from `source` when both are present, in
**both** `Add` and `Apply`, so authored data and the query can never silently miss each other.
**Trap:** the `_ => StatScope.None` default means a new `StatId` without its own line there becomes
GLOBAL — every scoped stat has a test pinning its mask; add one for each new scoped stat.

**The "any" buckets:** an EMPTY `sourceScope` or `structureScope` means *any*, not *its own bucket*, and the
unit axis has the `anyProfession` flag for the same (a flag beside the enum: `Unassigned` is its zero and a real
profession). `Apply` sums the exact bucket with every "any" one and runs the formula ONCE (twice would multiply
the percents). `Unassigned` / `Food` are enum zeros, not wildcards: a `ResourceYield` modifier left on
`Unassigned` reaches the plain villager alone. `anyProfession` on a yield reaches only whom the source pays — the
`workerYields` check comes first. `extraPercent` is a percent the caller worked out itself that belongs in the
same sum (`YieldPerStructure`, which depends on what stands).

**Perf:** one O(1) dictionary hit on a struct key (`IEquatable`, identity hash on the source and the
structure, no boxing) — two for a stat with one "any" axis, four for `ResourceYield`, which has two. Reads can be
per-hit; modifiers change a few times per run.
`RunStats` is never serialised: saves store the sources and the sheet is rebuilt.

**Extending:** a bonus on an already-wired param = pure data. A new param = one `StatId` entry + its
`ScopeOf` line + one `Apply` at the consumer (+ the scope test). A new scope dimension = a field on
`RunStats.Key`/`MakeKey` once. Designer-facing details: `BONUS_SYSTEM_GUIDE.md`.

---

## EventBus

`EventBus<T>` is a generic static publish-subscribe bus, allocation-free on `Publish` (a cached
subscriber array is rebuilt only when the subscriber set changes). Each event type gets its own
static subscriber list. **Snapshot semantics are a contract:** a handler unsubscribed mid-dispatch
still receives the event in flight. `EventBus.ClearAll()` runs on
`[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`, so a play-mode restart with domain reload
off never carries stale subscribers over.

```csharp
EventBus<AgeStartedEvent>.Subscribe(OnAgeStarted);
EventBus<AgeStartedEvent>.Publish(new AgeStartedEvent { Age = 2 });
EventBus<AgeStartedEvent>.Unsubscribe(OnAgeStarted);   // always unsubscribe in OnDisable/Exit
```

**Event catalogue** (`Core/GameEvents.cs`, which also holds the `[Flags] UIMode` enum — flags so a UI
group can be authored as "visible in THESE modes"; an event always carries exactly one):

| Struct | Published by | Consumed by |
|--------|-------------|-------------|
| `RunStartedEvent` (`Run`) | `RunManager.StartNewRun` and `RunManager.TryRestoreRun`, as their LAST step | `AgeSystem`, `OfferingSystem`, `TapSystem`, `AgeAdvancePanel`, `AgeCostPanel`, `BuildPaletteUI`, `PerkPanel` (rebuilds from the new run's `perksChosen`), `CameraController` (re-reads the new island's bounds and cuts to the start view), `CarrySystem`; and the effect systems that outlive a run — `HarvestNumbers`, `HarvestVfxSystem`, `BumpVfxSystem` — drop what is still in flight over the old island (the puffs go in `SpawnSystem.ResetForNewRun`) — every MonoBehaviour that caches the run re-binds here. On the very first run it reaches nobody (their `OnEnable` has not run yet), which is why `GameBootstrap` still injects by hand (`AgeSystem` / `OfferingSystem` directly; the Canvas elements read the first run off `RunManager.CurrentRun`, which `UIServices` hands them) |
| `ResourceChangedEvent` (`ResourceType`, `NewValue`) | `ResourceSystem.AddResource` | `AgeAdvancePanel`, `AgeCostPanel`, `OfferingTooltip` (red / plain amounts while it is up), `BuildPaletteUI` (affordability — the game harvests under the open palette; the palette folds a burst into one refresh per frame). The resource bar does NOT use it — `ResourcePanel` binds each row to the type's `ReactiveValue`, which is why `ResourceSystem.Initialize` must REUSE those objects across runs rather than replace them |
| `HarvestedEvent` (`Source`, `Type`, `Amount`, `Position`) | `ResourceSystem.AddHarvest` — the production gateway itself, NOT its callers | `HarvestVfxSystem` (pickup particles), `HarvestNumbers` (the "+1.2k"). Published from inside the gateway on purpose: any future production path gets its feedback for free. Carries the whole `ResourceSourceDef`, so a visual is keyed on the source FIRST and only then on the type (Wheat and Boar are both Food); `Source` is null for a gain that comes from no source (the building tax), which then has the resource's look alone. `Amount` is the CREDITED figure, after both multipliers |
| `BumpedEvent` (`Position`, `Side`, `Verdict`) | `BumpView`, for a bounce it shows that has a face (outside its throttle, not `Final`, `waves` on) | `BumpVfxSystem` — the verdict's wave out of `Position`, turned to `Side` (the struck face's outward axis — up, down, left or right: footprints are boxes on the grid, and the art may only turn by quarter turns). On the bus because one system draws every structure's wave; the hit itself stays local (`CollisionTarget.HitResolved`) |
| `CoastBumpedEvent` (`Position`) | `CoastBump` (on `Ground`), throttled per place | `BumpVfxSystem` — the coast ripple. `Position` is already on the waterline |
| `AgeStartedEvent` (`Age`) | `AgeSequencer` (banner step, after the rise) | `CameraController` (re-clamp bounds), `AgeAdvancePanel`, `AgeCostPanel`, `BuildPaletteUI` (unlock cards by `requiredAge`) |
| `AgeAdvanceRequestedEvent` | `AgeAdvancePanel` (Expand Island button) | `GameplayContainerState` — enters `ZoneSelectionState` only from `PlayingState` and only if the next age is free or affordable |
| `ZoneSelectedEvent` (`Offer`) | `ZoneSelectionUI` (a zone card clicked; every card locks at once) | `ZoneSelectionState` — records the pick; its next `Tick` hands the offer to a new `AgeTransitionState`. Same split as the perk pick: the UI shows and reports, the state acts |
| `BuildPanelToggleRequestedEvent` | `GameHotkeys` (B) | `BuildPanelToggle` — shows the sell button, the tabs and the palette if hidden, hides them if shown (its own click flips the same state directly). Not a mode: the game runs the same either way |
| `BuildPanelShownEvent` (`Shown`) | `BuildPanelToggle`, whenever the player shows or hides the panel (hiding also puts down the tool in hand) | `UIVisibility` (the rows marked `followsBuildPanel`) |
| `SellModeRequestedEvent` | `GameHotkeys` (X) | `SellButtonUI` (takes the sell tool or puts it down, exactly as its click; `PlacementController` refuses outside normal play), `BuildPanelToggle` (brings a hidden panel back, normal play only) |
| `BuildTabRequestedEvent` (`Index`, 0 = key 1) | `GameHotkeys` (1–9, top row or numpad) | `BuildTabBar` — opens that tab during normal play; an index past the last tab is ignored. `BuildPanelToggle` brings a hidden panel back |
| `BuildTabChangedEvent` (`Tab`) | `BuildTabBar`, on every change of the open tab — the first one at its `Start` | `BuildPaletteUI` — shows that tab's cards, spawning them the first time the tab opens. Carries the `BuildTab` itself rather than an index, so the palette needs no copy of which tabs got a button |
| `BackRequestedEvent` | `GameHotkeys` (Esc — the Game map's `Back`) — one step back from wherever the player is | `GameplayContainerState` — in normal play it pushes the pause, on the pause it is the pause's own step back (`PauseState.Back`: the settings, then the pause itself); ONE handler for both, since two listeners of one key would each see the other's change within the same publish. `MainMenuState` — closes the settings; the menu itself has nothing to go back to. The screens that freeze the game for a decision (zone or perk pick, the end of a cycle, the meta screen, the age transition) ignore it. Replaced `ExitToMenuRequestedEvent` |
| `PauseRequestedEvent` | `PauseButtonUI` — the HUD's ≡ button (top right) | `GameplayContainerState` — pushes the pause from normal play only (over every other screen the HUD is hidden, and a click that slipped through must not cut into a decision the game waits on). Not `BackRequestedEvent`: over the pause, "back" would close it again |
| `UIModeChangedEvent` (`Mode`: `Playing` / `ZonePick` / `PerkPick` / `AgeTransition` / `MetaUpgrades` / `OfferingEnd` / `MainMenu` / `Pause`; bits `1 << 1` (the old `Build`) and `1 << 5` (the old `PrestigeConfirm`) are left unused so masks authored before keep their meaning) | Each state with a screen — the gameplay states, `PauseState`, `MainMenuState` — at the moment its screen actually goes up — never at the top of `Enter`, so a state that bails out (an age whose cost moved, an empty perk roll) never makes the mode blink | `UIVisibility` (the one table of what is on screen per mode), `CameraController` (hands off on `MainMenu` and `Pause`), `BuildPaletteUI` (wakes / puts its cards to sleep on the crossing into or out of `Playing` only), `BuildTabBar` (digits only in `Playing`; a tab drops its hover on the way out), `BuildPanelToggle` (the keys bring the panel back only in `Playing`). The first event fires inside `GameBootstrap.Awake` (the main menu) and may come before a listener subscribes, so each starts out in a mode of its own: `UIVisibility` and `CameraController` in `UIModeChangedEvent.BootMode` (`MainMenu` — one constant, so they cannot disagree about where the game starts), the build widgets as if in `Playing`. `PlayingState` announces it on every way back — that is the whole "put the HUD back" story |
| `BuildDeniedEvent` (`Def`) | `PlaceTool` — a valid spot the player cannot afford (a blocked spot publishes nothing: the ghost is already red) | `BuildPaletteUI` → the card of that structure plays its denied cue |
| `StructureCountChangedEvent` (`Def`, `Count`) | `StructureSystem.Recount` — one more or one fewer of a structure stands (built, generated, sold, removed) | `BuildPaletteUI` — the count drives that card's price and limit |
| `PerkSelectedEvent` (`Perk`) | `PerkSelectionUI` (a card's hold completed) | `PerkSelectionState` — applies via `PerkSystem`, then shows the next pick the run still owes, or hides the screen and returns to `PlayingState` |
| `PerkAppliedEvent` (`Perk`, `Level`) | `PerkSystem.ApplyPerk`, once the level has taken effect and stands in `perksChosen` — the one place a perk enters a run | `PerkPanel` — adds the perk's cell, or raises the number on the cell it has. Not `PerkSelectedEvent`: that one is the screen's request, and the panel (subscribed before the state) would hear it before the perk is applied |
| `HintShowEvent` (`Owner`, `Content`, `Anchor`, `Side`) | Anything with a hint while the pointer rests on it — `BuildCardUI`, `PerkSlotUI` | `HintView` — shows `Content` beside `Anchor` after its delay; `Side`: `Above` (the default; below when the Canvas top is too close) or `Left` (on the right when the left edge is too close). The same `Owner` again refreshes the window in place |
| `HintHideEvent` (`Owner`) | The same source, when the pointer leaves or the source is disabled | `HintView` — closes only if that owner's hint is up or waiting, so the element just left cannot close the next one's |

> **No events for:** unit spawn/despawn (`SpawnSystem` calls `UnitSystem.Add/Remove` directly — single
> consumer), collisions (`CollisionTarget` dispatches to its own `ICollisionEffect`s, and its hit report is a
> C# event, `HitResolved`, heard only by the views on the same prefab), structure
> place/remove beyond the count below (callers use the `StructureSystem` return values), unit boosts. The skeleton's
> `CollisionEvent` / `Structure*Event` / `UnitBoostedEvent` were removed as dead.

---

## State Machines

`StateMachine` contract, pinned by tests: `Push` runs the new state's `Enter` over the current one;
`Pop` runs the revealed state's `Enter` a SECOND time; `Clear` runs only the top state's `Exit` and drops
the rest WITHOUT entering any (each below was already exited by the push over it) — for leaving a whole
layer at once, the gameplay states on the way to the main menu. Do not insert a state inside a transition
that must not re-run its `Enter` (that is why every screen — the perk pick, the end-of-cycle window — is a
sibling reached by `ChangeState`, never a push on top of another). The one push is the pause, over normal
play only: `PlayingState`'s `Exit` / `Enter` around it are exactly what every screen does anyway (the
tool in hand put down and the run snapshotted, then `UIMode.Playing` announced again).

### App FSM  (`appStateMachine` in GameBootstrap)

```
Boot ──(synchronous)──▶ MainMenu                       (over the first island, frozen)
MainMenu ──Play / Continue──▶ GameplayContainer
GameplayContainer ──the pause's Main Menu──▶ MainMenu  (the run kept: written as the bookmark)
```

The meta screen is NOT an app state: it is reached only at the end of a run, so it lives in the
gameplay FSM below (`MetaUpgradesState` began as an app-FSM stub meant for a main-menu button; the main
menu has no such button).

`GameBootstrap.Awake` does all wiring (order-independent: every `Awake` completes before any
`Start`, so systems must not read injected state before `Start`), in this order: the input (`WireInput` —
see *Input*); the saved settings
(`GameSettings.ApplySaved` — the volume, before anything can make a sound); the statistics
(`Statistics.Initialize` — Unity Services start in the background, nothing waits for them); with test mode on,
`TestMode.Apply` — its presets and its own save files, before anything reads them, so the profile loaded
next and the first island are already the test ones (see the `TestMode` row); the profile
(`SaveSystem.Load`) into `PrestigeSystem.Initialize`; `RunManager.Initialize(prestige, ages, perks,
saves)` — so every run it builds starts with the meta perks, and a saved run can be rebuilt with the ages
and perks it replays — injected rather than scene fields, because a forgotten field would silently start
every run without them. Then the first run: the saved one when it reads and can be put back
(`SaveSystem.LoadRun` → `RunManager.TryRestoreRun`; one that cannot is set aside), else a fresh one
(`StartNewRun`) — either way the main menu's backdrop. It pushes `BootState` (empty: the place for
asynchronous loading) and `ChangeState`s straight into `MainMenuState`. The long-lived states are built
there too — `PlayingState`, `PerkSelectionState`, `PauseState`, `MetaUpgradesState`, `OfferingEndState`,
`GameplayContainerState`, and `MainMenuState` last, since it enters the gameplay container (the pause
reaches it through a variable filled in before anything can be clicked) — and all of them receive the
`RunManager`, never a `RunContext`. `AgeSystem` and
`OfferingSystem` get the first run by `Initialize` (a missing `OfferingSystem` is an error, not fatal:
the cycle is off). The UI is ONE reference on it: `UIRoot`, on the Canvas prefab, and two directions
go through it, each with exactly one way:

- **In — what a Canvas element needs from the world.** Bootstrap packs it once into `UIServices`: the
  systems (`ResourceSystem`, `AgeSystem`, `OfferingSystem`, `PlacementController`), `RunManager` for
  the current run, two world objects only the UI uses (`CameraController`, `ZonePreviewOverlay`) and the
  game's input actions (`InputActions`) — one field per entry, named after its type; `WarnMissing` names an
  empty one at boot.
  `UIRoot.Initialize` hands the set to every `IUIElement` under the Canvas, inactive ones included:
  found, not listed, so a new element is "implement the interface, put it under the Canvas" — no field
  on `UIRoot`, no drag, no scene override. A system the UI has never used before is one field in
  `UIServices` plus one line in bootstrap. `Initialize` can arrive before the element's own `Awake`
  (bootstrap's `Awake` may run first), so an element only takes what it needs there and draws from
  `Start`. The run is not in the set: an element reads `RunManager.CurrentRun` or keeps what
  `RunStartedEvent` brings, like every long-lived object.
- **Out — what the game drives.** The screens a state shows (`ZoneScreen`, `PerkScreen`,
  `OfferingWindow`, `MetaScreen`), the menus (`MainMenu`, `PauseMenu`, `Settings`) and
  the age banner the `AgeSequencer` plays (`AgeBanner` / `AgeTitle`, handed over by
  `AgeSequencer.Initialize`) are listed on `UIRoot`, which complains in `Start` about a missing one.

So `SampleScene.unity` holds one link into the Canvas and the Canvas none into the scene: no
override for a Revert or a merge to wipe — which is how the build panel once lost its
`PlacementController`. Deliberately not a singleton and without logic: a panel that wants another
hidden asks by mode, a panel that wants another's data asks the EventBus.

**`MainMenuState`** — the title screen, over the run `GameBootstrap` built, frozen (`GameTime.Freeze`,
`UIMode.MainMenu`). It sits around the island, not on it: the title above, the big button below (Play, or
Continue in Play's place), Settings and Quit as icons in the top-right corner. There is no New Run: a run
ends only on the gods' wrath and the next one starts from the meta screen, so the game is one stream of
runs and the menu never throws one away. The buttons follow whether there is a run to continue
(`runEntered`: restored at boot, or the player has been in this session): Play / Settings / Quit, or
Continue / Settings / Quit (`MainMenuUI.Show`). Play and Continue just go into the run under the menu —
Continue first takes the bookmark out (`SaveSystem.ConsumeRun`). Every way in enters the gameplay
container FIRST and only then replaces the run when it has to (`StartNewRun` — Play after a progress
reset), the order the meta screen's Play has always replaced it in: unfrozen and in normal play. Leaving is a hand-over, not a
cut: `Exit` wakes the island over `WakeSeconds` (0.6 s, `GameTime.RunOver` — the peeps pick up speed rather
than jump into it) while `UIVisibility` fades the menu and the dim out and the HUD in. Settings open over
the menu (its buttons and icons put away, the title stays) and give it back when closed; Reset Progress is offered there only from here
(`PrestigeSystem.ResetProfile`: the profile reset in place, its file deleted, the saved run discarded) —
the run under the menu was built with the perks the reset takes away, so the menu marks it stale
(`runFresh = false`) and the next Play builds a fresh one. Quit asks nothing: a run left in the middle was
written on the way here, and one saved last time is still on disk (`AppQuit.Quit` — in the editor it stops
Play instead). Without its screen the state goes straight into the game (an error, acted on in `Tick`).

### Gameplay FSM  (`innerFsm` inside `GameplayContainerState`)

```
Playing ──AgeAdvanceRequestedEvent (free or affordable)──▶ ZoneSelection
ZoneSelection ──zone picked / nothing to offer──▶ AgeTransition
ZoneSelection ──aborted (cost changed)──▶ Playing         (no age bought)
AgeTransition ──sequencer done──▶ Playing                  (an age gives no perk)
Playing ──run.perkPicksOwed > 0 (start of a run)──▶ PerkSelection   (the owed picks in a row, common)
Playing ──cycle's time up──▶ OfferingEnd
OfferingEnd ──Pay the Offering (the stock covers it)──▶ PerkSelection   (the paid cycle's pool; next cycle on)
OfferingEnd ──Face the Wrath (held): CashIn──▶ MetaUpgrades ──Play──▶ Playing, then StartNewRun
OfferingEnd ──nothing to ask with──▶ PerkSelection if paid / Playing if not   (never ends the run)
PerkSelection ──perk confirmed / nothing to offer──▶ Playing
Playing ──Esc / HUD ≡──▶ Pause (pushed)  ──Resume / Esc──▶ Playing (popped)
Pause ──Main Menu: the run written──▶ the app FSM's MainMenu   (the inner FSM cleared)
```

**`GameplayContainerState` is the gameplay coordinator:** it subscribes to `AgeAdvanceRequestedEvent`,
`BackRequestedEvent` and `PauseRequestedEvent` and switches the inner FSM. An age advance starts only from `PlayingState` — which is also what keeps
it out of every other screen; so does the pause (Esc or the HUD's ≡ in normal play pushes it; on the pause,
Esc is `PauseState.Back`). It builds a fresh
`ZoneSelectionState` per request, which builds the `AgeTransitionState` (the states allowed to hold a
`RunContext`: they die with the transition). `Enter` starts from normal play; `Exit` (back to the main
menu) `Clear`s the inner FSM, so the pause's screen goes away and the next `Enter` starts on a machine
that holds nothing stale — the run itself outlives both, so Continue picks the same run up again.
`InNormalPlay` tells `GameBootstrap.OnApplicationQuit` whether the run can be snapshotted as it stands.
Its `Tick` opens the perk picks a run is owed at its start
(`TryOpenStartPerkPick`, from `PlayingState` only; `PerkSelectionState.ForOwedPick` takes the pick off the
debt as it enters, after normal play is left, so the snapshot taken then still owes it): one check
here covers every way a run starts — the first run, the meta screen's Play, Play on the main menu after a
progress reset, a continued run that still owed picks, the debug restart. Then
`TickPlayTime` adds the frame to `run.playSeconds`, the time prestige pays for, and
`TickOffering` runs the offering clock (`OfferingSystem.Advance(Time.deltaTime)`) — both
only while `PlayingState` is current, so every screen over the game stops the two clocks by construction,
with no pause flag to keep in sync — and when the time is up enters `OfferingEndState` (with no end state
wired, it just starts the next cycle: a run is never ended unasked). Between the two, `TickRunTime` adds
the frame to `run.runSeconds`, the run's whole time for the statistics: in every inner state but
`PauseState` and `MetaUpgradesState` (the player away, the run over), in real time — the screens it
counts stop the game's clock — and no more a frame than `Time.maximumDeltaTime`, so a hitch or a paused
editor does not count as play. The container gets `MetaUpgradesState` from the bootstrap for this alone.

**What is on screen** follows the FSM: each inner state publishes `UIModeChangedEvent` with its own
mode at the moment its screen goes up, and `UIVisibility` maps the mode onto CanvasGroups from one
inspector table (a row per group that differs from its parent — alpha multiplies down the chain).
Per-mode visibility lives nowhere else, and no panel reaches across to hide another: the HUD going
down under the zone cards is a row in that table, not a field on the zone panel. A screen a state
drives stays ACTIVE and is hidden by its CanvasGroup — an inactive panel would run its `Awake` inside
the very reveal that shows it. (The age banner is the sequencer's own fade, not a mode.) A row may fade
instead of cutting — its own `fadeIn` after `fadeInDelay`, `fadeOut` (real seconds: the menus fade over a
frozen game) and `slide`; a change of mode fades, the boot and the build panel switch cut.

**`ZoneSelectionState`:** on `Enter` runs `TriggerAgeCmd` (spend the price, or use up one of the
run's free ages, + `currentAge++` + `stats.Add(ageDef.modifiers)`), freezes the game (`GameTime.Freeze`), announces `UIMode.ZonePick` and puts
`IslandSystem.ProposeZones()` on the zone screen. The pick (or there being nothing to offer — the
age then goes on without growing) hands the chosen `ZoneOffer` to a new `AgeTransitionState`; an
abort (the cost changed between click and spend) goes straight back to `PlayingState`, because no age
happened. A missing zone screen is a wiring error: it logs and takes the first offer rather than
softlock or stunt the island.

**`AgeTransitionState`:** freezes the game (`GameTime.Freeze` — the sim stops AND `TapSystem` ignores
world clicks: it early-returns at timeScale 0) and starts the `AgeSequencer`, on unscaled time:
`IslandSystem.CommitZone(offer, forRise: true)` commits the zone whole but hidden → the camera goes to
it → **the island rise** (`IslandRisePlayer`: the zone comes up out of the sea tile by tile, its
structures pop up, it breathes) → "Age IV"-style banner (the number in Roman, from code) +
`AgeStartedEvent`. No fade: people and animals
stand frozen while their island grows. The sequencer takes its own taps from `InputHandler.OnAnyClick`
— over UI too, since the banner is UI (first ×3, second → skip to the finale, one on the banner closes it
after a short grace). Completion goes back to
`PlayingState` — no perk follows an age; perks come from the offerings.

**`PerkSelectionState`:** the pick as its own MODE (it waits on a human, and a world-changing perk
needs the world to exist and be visible when it applies). Its ways in: right after an offering is paid
in the end-of-cycle window (`OfferingEndState`), and the picks a run is owed at its start. The caller names the pool with
`For(grade)` right before entering (`fsm.ChangeState(pick.For(offerings.RewardGrade))`); `Enter` takes
it and resets it to `Common`, so an entry that names none — the owed start picks — is common by
construction and a special grade never lingers into the next pick. `Enter` rolls via
`PerkSystem.RollPerks(age, run, grade)` and shows `PerkSelectionUI` at `timeScale 0` (unscaled timers
everywhere — the EventSystem still runs); an empty roll skips the screen entirely.
`PerkSelectedEvent` → `PerkSystem.ApplyPerk` (which announces `PerkAppliedEvent`) → back to `PlayingState`. After each pick it re-rolls and
re-shows the screen in place while start picks are still owed (common), never dropping to play in
between; an empty roll or a missing screen drops the rest of the debt.

**`PlayingState`:** normal play, building included — and nothing else: `PlayingState(placement, onLeave)`
holds no run and no way to end one. `Enter` announces `UIMode.Playing` and calls
`PlacementController.Begin`; `Exit` calls `End`, so every other screen (a perk pick, an age transition,
the end-of-cycle window, the pause) starts by putting down whatever tool was in hand, and then `onLeave`
— `GameBootstrap` snapshots the run there, the bookmark a game closed in the next window is saved from
(see *Saves*). Every screen is entered from
here by `GameplayContainerState` and comes back here, which is what makes it the one place for both. Nothing is ever held off the grid (moving is
gone), so `run.structures` + `run.fences` are complete at every moment — a site included — and the
debug "Restart Run" works with the panel up.

**`PauseState`** — Resume / Settings / Main Menu / Quit (`PauseMenuUI`, a window), pushed over normal play by
Esc or the HUD's ≡ button (`PauseRequestedEvent`) and popped back onto it by Resume or Esc. Being on top of
`PlayingState` is the whole pause as far as the run is concerned — the offering clock, the play time and the
age advance run only while normal play is current; time eases to a stop under the opening window
(`GameTime.FreezeOver`, `FreezeSeconds` 0.15 s) and gathers speed again on the way out (`RunOver`,
`ResumeSeconds` 0.25 s — on the way to the main menu, its `Enter` freezes straight after and `GameTime`
drops the ramp), and `UIMode.Pause` takes the player's hands off the camera too. The HUD stays on screen
under the window (`Hud` is visible in `Pause`), behind the `Dim` that catches the clicks.
`Back` is one step at a time: the settings, then the pause itself. Settings take the
pause's place on screen, without Reset Progress (the run being paused was built with the profile).
Main Menu asks nothing — it keeps the run: `SaveSystem.WriteRun` writes the snapshot held when the pause
was pushed, and the app FSM goes to the main menu, whose Continue picks it up. Quit writes it too, on the
way out (`OnApplicationQuit`). Without its screen Esc does not pause (an error, the game plays on). `Exit`,
whichever way the pause is left, hides the settings and the menu and unfreezes.

**`OfferingEndState`** — the end of every cycle: the run's one way to end, and so
it never ends one unasked. `Enter` asks through the `OfferingWindow` FIRST — `Show(quota, canOffer,
onOffer, onWrath)`: the quota, **Pay the Offering** dead unless the stock covers it, **Face the Wrath**
always live but held to confirm — and only then freezes and announces `UIMode.OfferingEnd` (the window's
own `UIVisibility` row): a window that cannot take an answer (inactive, a button missing) must not leave
the game frozen with nothing to answer. Pay → `TryOffer` → the paid cycle's grade is read →
`NextCycle` → `PerkSelectionState.For(grade)` (play resumes with the next timed offering, or with the offering clock hidden after the final pick).
Wrath → `PrestigeSystem.CashIn` (which discards the run's bookmark before banking a point) →
`Statistics.RunEnded` (the run's two times, sent if statistics are on) → `MetaUpgradesState` — the run ends even if the cash-in is refused, since the player chose to end it. Wrath is the player's to accept at a full stock too, so this
is also the way to end a run on purpose. Without a window (a wiring error, logged) the gods take what
they can — paid if the stock covers it (pick next), forgiven if not — and the run goes on. `Exit` calls
the window's `Hide` whichever way the state is left (it drops the answers; the next state's mode hides
the window), so a late click can never reach a state that is no longer current.

**`MetaUpgradesState`** — the meta screen: freezes, announces `UIMode.MetaUpgrades`, fills
`MetaUpgradesUI`. The cashed-in run waits frozen underneath; Play → back to `PlayingState` FIRST
(unfrozen, in normal play — the order a prestige has always replaced the run in), then
`SaveProfile` + `RunManager.StartNewRun`, so the next run is built with what was just bought (each take
and return has already been saved as it happened). A missing screen starts the next run at once: the old
run is already paid for and must never be returned to — and a game closed on this screen writes no
bookmark, since the cash-in has discarded it.

**The prestige order, in one line:** bank on wrath, replace the run on Play — never `StartNewRun`
before the spending.

---

## Input — one set of actions for the game and the UI

The game and the UI read ONE set of actions: the asset `Assets/Little Peeps/Scripts/Input/InputSystem_Actions.inputactions`
and the class Unity generates from it beside it, `InputSystem_Actions` (Generate C# Class on, namespace `LittlePeeps`).
Both sit in the runtime assembly's folder: a class the generator leaves in `Assets/` belongs to `Assembly-CSharp`,
which an asmdef assembly cannot see. The class is regenerated by Unity whenever the asset is saved in the Input
Actions editor — never edit the `.cs`. Nothing in the game reads the devices directly (`Mouse.current`,
`Keyboard.current`) or the old Input Manager (`UnityEngine.Input`), and no key sits in an inspector: a key or
a binding is changed in one place, the asset.

- **Game** map — `Point` (where the pointer is: the mouse, a pen, the primary touch), `Press` (the left button, a pen's
  tip, the touch), `SecondaryPress` (the right button), `Pan` (WASD / arrows, a digital 2D vector — ±1 per axis),
  `EdgePan` (the mouse position alone: a finger resting by the edge never pans), `ZoomIn` / `ZoomOut` (`=` and numpad +,
  `-` and numpad −), `BuildPanel` (B), `Sell` (X), `Back` (Esc), `Tab1`–`Tab9` (the digits, top row and numpad).
- **UI** map — the Input System's default one, as it came: the same action ids as the package's `DefaultInputActions`,
  which the `InputSystemUIInputModule` used before.

`GameBootstrap.WireInput`, the first step of its `Awake`, makes the one instance (`new InputSystem_Actions()` — the
class builds its own copy of the asset), enables the Game map and hands the instance over: `UseInput` on `InputHandler`,
`CameraController` and `GameHotkeys` (each takes its actions and polls them in `Update`, so the handover is order-free
like the rest of `Awake`), the module's `actionsAsset` (the module enables the UI map itself) and the Canvas through
`UIServices.InputActions` (a build card's hover reads the UI map's `Point`, where the EventSystem sees the pointer).
`OnDestroy` takes it back from the module and disposes it. The module's actions in the scene point at the same asset,
so the UI also works in a scene without `GameBootstrap` — then from a copy of its own. **Project-wide Actions** stay
**None** (Project Settings → Input System Package): the game makes its own instance, and a project-wide one would be
a second set enabled beside it that nothing reads.

A finger is a mouse with one button — for testers without a mouse, not mobile controls. `Point` and `Press` bind the
mouse, the pen and the touch, so a tap is a left click everywhere: a tap on the world, a press on a button, a hover
that stays where the finger came up. The right button, the screen edge and the keys stay the mouse's and the
keyboard's. Two rules keep the finger working:

- `Point` is **pass-through**, not a value: a value action follows the control with the largest magnitude, so the
  mouse resting far from the corner would shadow the finger. (`EdgePan`, the mouse's alone, is pass-through for
  another reason: it performs on the first real move, and `CameraController` waits for it — before that the
  position reads the corner.)
- Whether a press lands on the UI is asked **afresh at the press point** (`InputHandler.PressLandsOnUI` —
  `EventSystem.RaycastAll`), not taken from the EventSystem's last raycast (`IsPointerOverUI`): a finger has no hover,
  so until the EventSystem has run this frame its last answer is about the previous touch. `IsPointerOverUI` stays for
  a pointer that is already somewhere — a stroke being drawn, a hold being carried.

---

## Physics Setup

| Object | Collider | Rigidbody | Notes |
|--------|----------|-----------|-------|
| Unit | CircleCollider2D | Rigidbody2D (Dynamic) | Bounces off obstacles; passes through interactables |
| Structure (obstacle) | BoxCollider2D `isTrigger=false` | none (Static) | Unit bounces — `OnCollisionEnter2D` fires on the `CollisionTarget` |
| Structure (interactable) | BoxCollider2D `isTrigger=true` | none (Static) | Unit passes through — `OnTriggerEnter2D` fires; `SetColliderEnabled(false)` on source depletion (unless the def says `keepBodyWhileDepleted`) |
| Construction site | one BoxCollider2D per footprint cell (`Merge`) → one CompositeCollider2D (Polygons), built in code | Rigidbody2D (Static, root) | A wall for every unit except the ones it was placed on, which pass through it (`Physics2D.IgnoreCollision`) until each is fully out. Not a trigger, no hit dispatch of its own: a bounce off a site pays nothing. Animals are kept off by the grid (`UnderConstruction`), not by the collider |
| Animal (alpaca/boar/fox) | Collider2D `isTrigger=false` (child) | Rigidbody2D (**Kinematic**, root) | Units (Dynamic) bounce off it — that bounce IS the harvest hit. The kinematic body itself passes through everything, so `AnimalWander` steers by polling: destinations from the den's territory, a look-ahead probe that stops at the island's edge, at `animalsAvoid` structures and at construction sites, a comfort distance to other animals |
| Goose | CircleCollider2D `isTrigger=false` on a `Physics` child (layer `Goose`) + CircleCollider2D `isTrigger=true` on a `Hitbox` child (layer `Default`) | Rigidbody2D (Dynamic, root) | Bounces off walls only: the layer matrix has Goose × Unit and Goose × Goose off. Units cross the trigger without turning, and that crossing is the harvest hit; the trigger is off for a moment after the release |
| River cell (`WaterBed`) | BoxCollider2D `isTrigger=false` (on a `Physics` child) | Rigidbody2D (Static, root) | A wall until a bridge stands over it, then switched off; the bridge itself has no collider. Back on when the bridge goes, as a `OneWayWall` |
| Island boundary | TilemapCollider2D on the ground tilemap (Composite Operation: Merge) + CompositeCollider2D (Outlines) | Rigidbody2D (Static) | Follows the tiles as they are painted — a rising zone joins the outline as its tiles land (the sim is frozen meanwhile). The coastline trim sits on its own two tilemaps WITHOUT a collider, or the coast would grow a cell outward; the decor and border tilemaps have none either |
| Pier | BoxCollider2D `isTrigger=false` (on a `Physics` child) | Rigidbody2D (Static, root) | An ordinary structure that units bounce off. NOT clickable, and it no longer ends a run; the empty `Pier` marker may sit anywhere in the prefab |
| Market passage (`VisitZone`) | BoxCollider2D `isTrigger=true` on a `Passage` child (the two walls are ordinary obstacle boxes on the `Physics` child) | Rigidbody2D (Static) on that **same child** | The zone's own body is not optional: Unity delivers a trigger callback to the collider's GameObject AND to the GameObject of the Rigidbody2D it belongs to, so hung off the root body the passage's `OnTriggerEnter2D` would also reach `CollisionTarget`, which treats a trigger entry as a hit — walking in would pay a coin by itself. Sizing: across the passage the trigger overlaps the walls by 1–2 px (a unit can't be inside a wall, so this only guards a seam); along it, it stops one unit radius short of each mouth, so a unit sliding along the outside never counts as inside |

**Collision dispatch lives in `CollisionTarget`** (the base). Both `OnCollisionEnter2D` (obstacle
path) and `OnTriggerEnter2D` (interactable path) call the same `HandleHit(unit, report)`. Every unit is
offered first to each `IEntrance.TryEnter` on the root (the first that takes it in ends the hit);
past them a TIRED unit stops, and a WORKING unit goes through every `IHitGate.TryConsume(unit, hit)` on
the target (root + children; the first refusal ends the hit as a plain bounce) →
`effect.OnHit(...)` for each `ICollisionEffect` component on the root. Every path ends in `Resolve` →
`HitResolved` (see *Hit feedback*); `OnTriggerExit2D` only raises `PassEnded`. `Structure :
CollisionTarget` adds `def`. The Rigidbody2D sits on the root so callbacks fire there; the colliders
may live on children (fetched via `GetComponentsInChildren`) — except a `VisitZone`'s trigger, which
brings its own body precisely so its events do NOT reach the root (see the table).

**Obstacle vs Interactable** — set via `isTrigger` on the prefab's collider; same `HandleHit` path
for both. No separate CollisionSystem.

**Per-structure colliders (no CompositeCollider2D on structures)** — each has its own BoxCollider2D
so it can be enabled/disabled individually on resource-source depletion. The one composite is a
construction site's wall, which is never switched and only has to bounce cleanly.
`SetColliderEnabled` toggles every collider under the target, a `VisitZone` trigger included; with
`Physics2D.callbacksOnDisable` on (it is, in Physics2DSettings) that exits every unit inside, and a
despawning unit exits the same way — a visit can't leak past the unit that started it.

**Pauses** (zone pick, age transition, perk pick, the end-of-cycle window, the meta screen, the main
menu, the pause itself) all use `Time.timeScale = 0` (not `Physics2D.simulationMode`), written ONLY through
`GameTime`: `Freeze` / `Run` at once, `FreezeOver` / `RunOver` eased over real time (the main menu and the
pause). One writer because a ramp spans frames — a state's own ramp would write over the next state's
freeze; here every call drops the running ramp, so the last state to ask wins. Building is NOT a pause: the game runs under
the palette, and a site waits on physics time like the units it waits for. The offering clock needs
neither: it advances only while `PlayingState` is current, so every screen stops it.
What must move during a pause runs on unscaled time: the camera, the UI, the sea's shader
(`UnscaledShaderTimeFeature`), the coast's waves, and the island rise — whose particle effects
therefore need **Use Unscaled Time**, and whose camera kick switches
`CinemachineImpulseManager.IgnoreTimeScale` on.

---

## Assemblies & Tests

One runtime assembly, `LittlePeeps.Runtime` (single `namespace LittlePeeps`; folders give the
structure; besides the engine's packages it references `Unity.Services.Core`, `Unity.Services.Core.Environments`
and `Unity.Services.Analytics`, for `Statistics` alone; the generated `InputSystem_Actions` is in it too, in
`Scripts/Input` — see *Input*), plus `LittlePeeps.Editor` and `LittlePeeps.Tests.EditMode` under
`Assets/Little Peeps/Tests/EditMode` (it references `Unity.InputSystem`: `BuildCardUI.Init` takes the pointer's action). The editor assembly holds the drawers (`StatModifierDrawer`,
`FootprintMaskDrawer`), the inspectors (`AgeDefEditor`, `StatPerkDefEditor`, `UnlockStructurePerkDefEditor`,
`StatUpgradeDefEditor`, `FreeAgeUpgradeDefEditor` and the two `Start*UpgradeDefEditor`s on the shared `BonusOverrideEditor` base —
a live preview of the generated card text over the override field, and for an asset bought in levels
the texts of levels II and up in a note, `LevelsNote`;
`ResourceSourceDefEditor`, which hides the depletion fields the chosen mode never reads) and two Edit
Mode tools that run the game's own code: `HarvestFeedbackWindow` (a reaped node — its
`ResourceSourceView` — its particles and its number, via `HarvestFade` / `HarvestNumberMotionDef` /
`HarvestNumberFormat`) and
`IslandRiseWindow` (the rise of a sample island's next zone, scrubbable both ways).
`StructureDefEditor` previews a structure's growing price (the first few, in both growth modes).
`PrefabFootprintGrid` (Little Peeps → Footprint Grid In Prefabs, per machine) draws over Prefab Mode: the cells the
edited structure takes, from its def, a pixel lattice, and each selected sprite's canvas and sort line — all from
the prefab's ROOT, the one point the game places.
`TestModeMenu` is the test mode's switch (Little Peeps → Test Mode, see the `TestMode` row).
`SaveMenu` (Little Peeps → Saves) opens the save folder and deletes the real or the test profile / saved
run, each behind a dialog and never while playing (the running game would write them back).
`SceneGridGizmo` is a runtime-assembly component whose drawing compiles out of a build.

Tests cover the risk points, one file each: `RunStats`, `IslandGrid` (+ a grid smoke test),
`EventBus`, `StateMachine` (`Clear` included), structure exits, water sides, river pieces (every generated river drawn
joined), mountain pieces (every generated mountain cell finds its own), the bridge (placement, the river beneath, who
crosses), the fence ghost's hold and pull (`EdgeAim`) and the drawn stroke (`EdgeStroke`), a coop's books
(`GooseFlock`), footprints, the stuck watch, the unit's
bounce rule, run teardown, harvest ledger, prestige formula (the time term included) + payout, the offering schedule (quotas,
growth past the list, special cycles), the end-of-cycle state's refusal paths, its window (one answer,
a dead Pay, the quota's rows) and the hold-to-confirm button, the meta
screen (its refusal paths), meta perk spending (take / return, price, what
the free points cover; a progress reset; a gone upgrade's points freed), the free ages, the meta perks a run is granted (each once),
perk roll (the two pools and the fallback; the same roll of the same run offers the same cards, the rolls
counted), perk state + card,
the modifier card text, placement target (a site turning into its building is a new target), house
capacity, the hit's verdict cell by cell (house, tavern, forge, mill, market, sawmill — the ends taking
turns and the end's reach — tree, wheat, paddy, rack, fence, an arrow), which hit strikes a sawmill end
(`SawmillStrikeTests`), the bump's face, turn and throttle, the lean's spring (the same swing at any
frame rate) and pose, the coast's waterline, per-place throttle and bulge, the waves' frames, the flow strokes' map, a projection's
blocks, the crowd's volume (`SoundCrowdTests`), the growing price, what a card is locked by, its hint's text and the
cards' draw order, `BumpView` and `LeanView` on a real
`CollisionTarget`'s report, a construction site's area (`ConstructionArea`), the animals' blocking rule (a site refuses
newcomers, never one already on it), the island's shape rules (with a seed
sweep, so tuned rules can never fail in play), island content, zone offers, the zone pick state, the
island rise's schedule and notes, the coast painter (tile-by-tile repaint must equal a full repaint at every step, a zone of
another biome too; a bay's corner is the band of the land above plus the column of its wall), the
border painter (the same promise, plus the cascade itself and the generator never needing a two-sided piece) and the
drawing's border sorting (`IslandDrawingTests` — real tilemaps, so Unity's Test Runner only; so are
`HitVerdictTests`, `BumpViewTests` and `LeanViewTests`, which build real GameObjects).
The saves (`ProfileSaveTests`, `RunSaveTests`): the profile's format (round trip, the same profile writes
the same file, a changed number fails the checksum, reformatting does not, a newer game's file refused as
such) and its store in a temp folder (the backup, a damaged file set aside, the fallback); the island
snapshot (every zone with its whole plan, a masked footprint, a restored island the same land that grows
on and is offered the same zones, earlier proposals shifting no later offer, a gone biome refused); the
run's format (round trip, the checksum, a file from before a field existed still reads, another version
refused); the parts' states (`IRunState` round trips, each kind its own key, clamping); the structure
catalogue (`StructureCatalogueTests` — every `StructureDef` asset in it, ids set and unique; it loads the
shipped assets); the meta perks' rebuilt stats (`AddStats` = what `ApplyToRun` gave, a one-time grant
adds none). Only the island snapshot runs offline; the rest needs Unity's Test Runner (`JsonUtility` is
native, and the others build components, ScriptableObjects or read the asset database).
Two shared fixtures keep the rest free of assets: `TestIsland` (a rectangle of cells, for the grid and
exit geometry) and `TestBiomes` (the prototype's biome profiles, built in code). Physics casts (the
autopilot's `BilliardAim`) have no Edit Mode test: they need a live physics scene. **Edit Mode runs
NO MonoBehaviour lifecycle callbacks** (no `[ExecuteAlways]` anywhere), so a test may never depend on
Unity invoking `Start`/`OnDestroy` — call the method by hand. Anything that must prove a callback
belongs in a PlayMode assembly (none yet).

---

## Systems & Entities Overview

| Component | Type | Responsibility |
|-----------|------|---------------|
| `RunManager` | MB | The one way a run starts and ends. `StartNewRun` = `SaveSystem.DiscardRun` (a fresh run replaces whatever run was saved) + `EndRun` + fresh `RunContext` seeded from `StartConfigDef` (baseline modifiers, resources, `startingUpgrades` — meta perks the config itself gives, after its resources because a meta perk may add to those) → the meta perks of the profile (`PrestigeSystem.ApplyUpgrades`, injected through `Initialize`; outside the config check, so a missing config never costs the player what they paid for) → init resource/structure/spawn systems → the run's `seed` (the config's `islandSeed`, 0 = a random one — chosen here, not by the island, since every roll of the run derives from it) → `IslandSystem.GenerateForRun(seed, rules, start biome, house, pier, start structures)` — the start zone brings its own content, house and pier included → `RunStartedEvent`. Saved runs (see *Saves*): `Capture()` — the run as a `RunSnapshot`, a copy (null without a run or an island); `TryRestoreRun(snapshot)` — `EndRun`, a context with the saved numbers, the stat sheet rebuilt (config → meta perks' `AddStats` → ages → perks replayed), the island (`IslandSystem.TryRestoreForRun`), every structure by id through `structureCatalogue` (`StructureCatalogueDef` — refuses without it), the parts' `IRunState` before any `Start`, one warning for whatever is gone, `RunStartedEvent`; false when the island cannot be put back. `Initialize(prestige, ages, perks, saves)` injects what a run is built and rebuilt with. `EndRun` tears down structures → spawn system (each spawner gives its capacity back and despawns its resting units against books that are still whole, then SpawnSystem collects the roamers). `UseStartConfig(config)` — another config for every later run of this play session (`TestMode`). `[ContextMenu("Restart Run")]` debug trigger (fine with the build panel up — nothing is ever held off the grid); it moves no points, but the meta perks apply as on any start |
| `IslandGrid` | Plain C# | Grid data: sparse cells (`terrain` + `occupant` + `beneath`: what the occupant was built over, the river under a bridge), placement validation (`CanPlace/Place/Remove` with footprint, allowed terrain, border, no fence inside; `CanPlace(origin, def)` adds the def's extras — a side along water, or water under every cell — and is the one every placement path asks), edge registry (`CanPlaceEdge/PlaceEdge/RemoveEdge`: never inside a structure), the lattice of cell corners a fence stroke walks (`WorldToNode`, `DistanceToEdge`), world↔grid and world↔edge conversion; `CellBounds` / `WorldBounds` for the camera |
| `IslandSystem` | MB | Owns Grid + Generator + `Drawing`, the `biomes` list (validated at run start — a bad biome is reported and skipped) and the `borders` cascade (a repeated terrain, or a tilemap another row, the ground or either trim layer already uses, is reported and dropped; a row keeps its rank even without a tilemap), the decor tilemap (refused, with an error, if another layer draws on it) and the two trim tilemaps (`trimHorizontalTilemap`, `trimVerticalTilemap`; without the vertical one its columns go on the horizontal one, with a warning). `GenerateForRun(seed, rules, startBiome, house, pier, startStructures)`; `TryRestoreForRun(seed, rules, startBiome, sections, out problem)` — a saved run's island, section by section (`IslandSnapshot.TryLoad` → `Generator.Restore` → the grid), drawn once, nothing placed; false with the reason when a section cannot be read (its biome gone) — both share `NewIsland`, so a fresh and a saved island draw and grow alike; `ProposeZones()` (one populated offer per biome) and `CommitZone(offer, forRise)` — driven explicitly by `AgeSequencer`, not an event. Places every zone's content through `StructureSystem.PlaceInitial` (house first, then mountains and river, then objects). `forRise` commits the zone whole (grid, run, structures) but hides its land and switches its structures off in the same frame, so their `Start` waits for the rise to switch them on. Remembers `LastSection` / `LastContent` (what the rise brings up); steps the coast's waves on real time in `LateUpdate`. `[ContextMenu] Generate Island` previews one in the editor |
| `IslandGenerator` | Plain C# | Decides which cells exist, section by section (the prototype's `island_shapes.py`): `GenerateStart` / `Propose(n)` sample valid shapes grouped by family, `Populate` fills one with a biome's content, `Commit` makes it a section; a stale candidate throws. `Restore(cells, content)` puts back a saved section as it was committed (no proposal to check against). The shape dice are the seed's own stream for the start, then a fresh one per expansion drawn at every `Commit` / `Restore` from the seed and the number of sections (`ExpansionRng`) — so the zones offered depend only on the island standing, and a restored island is offered what the original was. Knows nothing of tiles, terrain or structures. `Seed` / `Land` / `Sections` / `LastAttempts` |
| `IslandShape` / `IslandContent` | static | The generator's two halves: shape checks and operations on sets of signed cells (width, holes, bays, joins, connectivity; every set sorted before sampling, so a seed reproduces); a zone's content (the prototype's `island_resources.py`: reservations, mountains grown in 2×2 blocks, a river, the biome's objects — each only where the island stays reachable, planned bridges counted) |
| `IslandRng` | Plain C# | PCG32, the generator's only random source; `Derive(seed, parts…)` makes the independent streams content draws from |
| `IslandSection` / `IslandCandidate` / `IslandSectionContent` | Plain C# | A committed piece of the island (permanent cells, content or bare); a proposal, valid against the island version it was proposed on; what a zone holds — biome, features, and the generator-only reservations the game never sees |
| `ZoneOffer` / `ZoneOffers` | Plain C# | One zone on offer: biome + shape + content already generated + counts per `StructureDef` (no longer shown on the card). `ZoneOffers.Build` pairs biomes with shapes — pure, tested offline |
| `BiomeDef` / `IslandBiome` / `IslandRules` | SO / data | A biome asset (profile + tile set + the card's name, description, collage and preview colour); the profile the generator reads (terrain, budgets, `IslandObjectRule`s); the shape rules on `StartConfigDef` |
| `IslandDrawing` | Plain C# | The island as DRAWN: the ground, decor, horizontal and vertical trim and border tilemaps painted from the grid, minus the cells held back (`HideLand` / `HideOnly` / `RevealLand` — the last repaints only the 3×3 — / `RevealAllLand`); per-cell tint (`TintLand` — the cell's decor and border pieces get wet with it); `FinalGroundTileOf` (the tile a rising cell has for good); the cells held back by `HideLand` count as rising until `RevealAllLand`. On construction makes the vertical trim draw as the horizontal one does — its material (which bends it in a rise), sorting layer, one order up (`MatchTrimVertical`) — and sorts the border tilemaps by the cascade over both (`StackBorderLayers`). The waves and the coast shadow draw as the trim does, under the whole island (`MatchUnderIsland`); `ShowWavesAt` swaps the waves' tiles to a frame, `ProjectionLook` is how structures draw their projections. Plain so the rise's tuning window can draw an island of its own |
| `IslandTilePainter` | static | The autotiler: `PaintOf(land, cell)` decides a land cell's ground piece, or a water cell's two outline pieces — horizontal (the band under land to the north) and vertical (the column beside land to the east or west) — from its neighbours, each in the terrain of the land cell that defines it (its biome's `IslandTileSet`), plus the decor (a rising zone's ground pieces are shaped by the finished zone, `Land.ShapesAsLand`); `Repaint` (all) and `RepaintAround` (the 3×3 one cell can change) both go through it — tested to agree at every step |
| `IslandBorderPainter` / `TerrainBorderSet` | static / SO | The soft borders between terrains: `Cascade` (the order, top first), `PieceOf(land, cell, covering, …)` from the 4 side neighbours, `Plan` / `Repaint` / `RepaintAround` per `IslandBorderLayer` (terrain + set + tilemap, a row of `IslandSystem.borders`). The set: 8 `Over` + 8 `Edge` tiles, `edgeAllRound`, `overSea`. Tested offline like the coast painter |
| `IslandBend` | Plain C# | The land bent as one sheet during a rise: a height per grid corner in a small half-float texture, read per vertex through shader globals by "Little Peeps/Sprite Lit Bend". A material bends when its weight is above 0; `HeightAt` lifts what stands on the land. One bend at a time — whoever begins it ends it. Its texture is a `CornerTexture` |
| `CornerTexture` / `CoastBounce` | Plain C# | Values at every corner of the grid as a small texture the shaders look up by world position, filtered between corners: one channel = a height (`IslandBend`), two = a push across the screen (`CoastBounce`, the coast's bulge under a hit, owned by `CoastBump`). Each layer has a texture and a rect of its own, so neither has to know who began the other; `CoastBounce` switches itself off when every push is 0 |
| `IslandRiseSchedule` | Plain C# | The rise as a function of time, worked out once: each cell's start (wave order modes, noise, jitter, crescendo; normalised so any zone takes the cascade's length), its phases (under water → hop → squash → settled), note rank, the structures' pops (after their land; the river runs in from its source), the breath from the join, the finale and the banner time; which cells splash and sparkle, and how many bubbles a cell gives off between two moments (`BubblesBetween`). No engine calls — fully unit-tested |
| `IslandRise` | Plain C# | Plays a schedule on an `IslandDrawing`: pooled stand-in sprites for tiles in flight (swapped for the real tile as each settles), drying via tile colour, standing neighbours bounce, the new zone breathes — the land bending as one sheet (`IslandBend`), the old island pinned, what stands on it riding up by the height under its root and a den's animals by the height under their feet — structures pop by root scale (a den's animals with it), effects / notes / camera kick on forward play only. `Tick` (forward) / `Seek` (any time, both ways) / `SpeedUp` / `SkipToFinale` / `Finish`. The SAME code runs in the game and in the tuning window |
| `IslandRisePlayer` | MB | The game's driver of `IslandRise`: `Play(section, content, onDone)` on unscaled time, capped per frame by the profile's slow-frame setting; the tap's `SpeedUp` / `SkipToFinale`; finishes whatever cuts it short (nothing is ever left hidden). `[ContextMenu] Replay Last Zone` for Play Mode tuning |
| `IslandRiseProfile` | SO | Every knob of the rise: `timing` (plain `IslandRiseTiming`: wave, tile phases, act 2, river, finale + breath) and the looks (depth scale/tint, hop, squash, wetness, pops + per-`StructureDef` overrides, bounce, breath, pixel snap, effect slots with their counts, rates and shares, sound slots, shake, tap speed-up, slow frames). Read live — game and window alike |
| `SharedEmitter` | static | The one-shared-ParticleSystem-per-effect rule (World space, looping, no self-emission; `pausedPlay` also demands Use Unscaled Time): `Create` validates loudly and refuses, `EmitAt` moves + emits; its overload with a rotation turns every particle of that one emission (clockwise — the opposite of a Transform's Z), for art drawn in one direction. Used by `HarvestVfxSystem`, `BumpVfxSystem` and the rise |
| `WaterSystem` | MB | The sea: one quad in the "Little Peeps/Water" shader (`waterMaterial`, `M_Water`), covering the frame from the shader so nothing follows the camera; its strokes' map from `WaterFlowStrokes`, which needs Read/Write on the tile |
| `WaterFlowStrokes` | static | Reads the flow tile once: for each texel, where it sits in its stroke and how long the stroke is, so the shader can give each stroke a life of its own. Tested offline |
| `CoastWaveSet` | SO | The coast's waves: frames of the artist's sprites (one per outline piece, plus optional inner corners) and the steps that time them. `FrameAt` and `CornerOf` are pure, tested offline |
| `CoastWaveTiles` | Plain C# | The waves' tiles, made in memory from a `CoastWaveSet` in Play Mode (the right side mirrors the left); `Swap` moves a tilemap from one frame to another without a repaint. Its owner disposes it |
| `UnscaledShaderTimeFeature` | URP renderer feature | Shader time from unscaled time — always, since switching at a pause would jump every wave's phase — for every camera on the 2D renderer, so the sea keeps moving through the picks and the age transition |
| `StructureSystem` | MB | Place / Sell / Remove for BOTH cell and edge structures (two parallel paths, addressed by cell or by `Edge`). `PlaceStructure` / `PlaceEdgeStructure` validate (spot, limit, price), spend and put up a construction site that is registered at once (grid, run, count); `CompleteSite` / `CompleteEdgeSite` swap it for the building on the same instance. `PlaceInitial` is the free, instant path for generated content (zone content, the starting house) and the pier — still validated, it warns and skips a blocked cell; returns the created instance (the island keeps a zone's content by it). `RestoreStructure(def, cell, site)` / `RestoreEdgeStructure(def, edge, site)` put a saved run's structures back: validated like generated content, free (the cost was paid), a site back up as a site that finishes as usual; null / false when the spot no longer takes it, and the instance is returned so its parts' state can go back before their `Start`. `RemoveStructure` settles the occupants first (`ReleaseOccupants`: tavern guests out, den animals and coop birds puffed, spawners torn down, `SpawnSystem.TrimSurplus`); a bridge opens the river under it when it stands and closes it when it goes (`OpenWater` / `CloseWater`), from its own registry; `ClearAll` sweeps the run's registries on `EndRun`. `Recount` is the one writer of `run.standing` and publishes `StructureCountChangedEvent`. `ApplyPlacementVisual` = the look a structure takes from where it lands (a forest's row, a watermill's river side, a river or mountain cell's piece), shared with the placement ghost and a site's blueprint; water or a mountain landing or leaving re-dresses everything beside it (`RefreshNeighbours`). Holds the sites' look (`ConstructionSiteLook`) |
| `ConstructionSite` / `ConstructionSiteLook` | MB / serializable | A paid structure that does not stand yet, built entirely in code by `Create` (no prefab): `Structure` + static body + composite wall over the footprint's mask (a strip for a fence), a tinted blueprint of the building's visible sprites (read from a never-woken copy), a ground patch. The units on the spot at placement pass through the wall (`OneWayWall`) until each is out; nobody else gets in; a cell site also waits for the animals on it, and a coop's birds over it go home. Calls back once when empty (`FixedUpdate`, physics time) |
| `OneWayWall` | Plain C# | A wall that has come up where units stand: the ones inside walk out through it (`Physics2D.IgnoreCollision`, each given the wall back once its body is out), nobody gets in. `AdoptUnitsInside` / `LetOut` / `IsWhole`, called by its owner on physics time: a `ConstructionSite`, or a `WaterBed` whose bridge was sold |
| `WaterBed` | MB | On the River root: the cell's wall (`wall`), off while a bridge stands over it (`Open`), back as a `OneWayWall` when it goes (`Close`) — it ticks only while someone is still walking off. Given its cells and `SpawnSystem` by `StructureSystem` |
| `ConstructionArea` | static | A site's ground as world rects — one per footprint cell (`CellRects`, the mask's cells only) or a strip along an edge (`EdgeRect`) — and the one question asked of it, `Overlaps(rects, centre, radius)`; touching counts. Pure, tested offline |
| `PlacementController` | MB | Holds the tool in hand and routes building input to it, active between `Begin()` / `End()` (called by `PlayingState` — the whole of normal play). The ONE owner of what is in hand: the build UI only asks — `Select(def)` (a card) → `PlaceTool`, `SelectSell()` (the sell button) → `SellTool`, `PutDown()` → the EMPTY HAND (a private null-object tool, so no path checks for null) — and a request outside normal play is refused. `ToolChanged` (C# event) fires on EVERY change, whoever made it (a card, the sell button, a right-click, a limit reached, `End`); the UI draws from `HeldStructure` / `HoldsSell` instead of keeping its own copy, so a card and the sell button can never both look selected. `HoldsTool` = something in hand: then the next left click is placement's, otherwise it is a tap (`TapSystem` asks this). The grid shows as a spot around the cursor only while `HoldsTool`. The tool stays in hand after a placement; a right CLICK puts it down — over the panel too, on the release; a right-drag pans instead and never cancels. Clicks over UI never reach it: `InputHandler` keeps them out of `OnWorldClick`. The cursor it ticks the tool and the grid spot with is `InputHandler.WorldPointerPosition`, not its own conversion — so the ghost and the fence stroke hold still while a right-drag moves the map. Owns the inspector-authored `PlacementVisuals` |
| `IPlacementTool` / `PlaceTool` / `SellTool` | Plain C# | One tool active at a time: `Enter` / `Exit`, `Tick(cursor)`, `Press` / `Release` (the button down on the world and up again wherever the cursor is by then), `Cancel`. Contract: `Exit` leaves NOTHING behind (no ghost, no tint, no stroke). `PlaceTool` is one instance per `StructureDef` (ghost, cell or edge); a cell builds on the press, a fence on the release, alone or as the drawn stroke. `SellTool` refunds `sellRefundPercent` and asks the target's `CanSell`; a press on a fence sells on the release, along the stroke; `Sold` fires once per act. `Cancel` (right-click) drops a stroke under way; with none, the tool is put down |
| `EdgeAim` / `EdgeStroke` | Plain C# | The fence's aiming and path over `IslandGrid` (see *Fences are drawn by a stroke*): `EdgeAim.Update` — the edge the ghost holds, pulled to a wall's end; `EdgeStroke` — `Begin` / `Extend` / `Collect` (to build) / `CollectFences` (to sell) / `Clear`. Distances are fractions of a cell and measured to the edge's segment. Tested without a scene |
| `PlacementTarget` | struct | THE answer to "what is under the cursor" — fence on an edge, structure on a cell, or nothing — and whether its def may be sold; shared by Sell and the hover highlight, so the fence-wins rule exists once. The NEAREST fence within 0.35 of a cell (to its segment) wins over the cell; fences are searched for directly, not through the cell's nearest side, so none is missed near a corner. Snapshots the `RuntimeObject` it saw and compares it by reference, so a site turning into its building under the cursor is a new target |
| `PlacementVisuals` / `HoverHighlight` / `GridOverlay` | Plain (serialized on the controller) / Plain / MB | Everything placement DRAWS that is not a real structure: ghost + territory halo (a quad per claimed cell — the footprint's shape plus its border) + the sell tint (visuals; a shadow is never tinted, the ghost has none); the fence ghost travels to its new edge and snaps onto it (`glideDuration`, `glideEase`, `flightScale`, `snapScale`, `snapDuration`), and a stroke is a row of ghosts; the sellable structure under the cursor tinted (highlight); the grid as a SPOT around the cursor — the cells' lines and the occupied cells' fill within `spotRadius`, fading to the rim, rebuilt every frame it shows from the grid as it is (overlay — `Track` / `Hide`; thin quads, not `MeshTopology.Lines`, which URP 2D draws unreliably) |
| `UnitPool` | MB | Pool per UnitDef; `Get` / `Release` |
| `UnitSystem` | MB | Live-unit registry (`ActiveUnits`); fed by **direct `SpawnSystem` Add/Remove** (no events); home for future bulk ops |
| `SpawnSystem` | MB | Bridges Spawner ↔ UnitPool; the population cap per `UnitDef` (houses register their slots — never per profession); syncs UnitSystem; owns the **spawner registry** (`IStructureSpawner`: unit Spawners, AnimalSpawners, GooseCoops); nothing empties the field mid-run — a unit leaves the island only through a house, the run's end or a PUFF: `TrimSurplus(near)` takes the residents a sold house leaves without a home (units of an over-cap kind on the field or in a tavern, nearest first) and `Puff(pos)` is the effect + sound (`puffFx` shared emitter, `puffParticles`, `puffSound` — all optional), `SmallPuff` the same for a coop's bird with art of its own size (`smallPuffFx`: scaling the big sheet would break the pixel grid); `ActiveUnits` for the construction sites; `ResetForNewRun`; injects the island, `RunStats` and itself into each spawned unit; `Despawn` hands a tool back and frees a tavern seat (`LeaveHold`). Sweeps for STUCK units every `stuckSweepInterval` and shelters each in the nearest house with a free slot; `CollectHousesWithFreeSlot(from, radius, buffer)` for the autopilot |
| `ResourceSystem` | MB | One `ReactiveValue<float>` per resource type, REUSED across runs (`Initialize` assigns into the existing slot — replacing it froze the bar after a prestige). `AddHarvest(source, worker, base, position)` is the single production gateway (applies `ResourceYield`, with the per-building percents in the same sum, then `ProductionGlobal`, books `harvested`, publishes `HarvestedEvent`); the overload that takes a resource type instead of a source is for a gain that comes from none — only source-agnostic yield bonuses reach it; `AddResource` / `Spend` / `CanAfford` stay raw for spends and refunds |
| `TapSystem` | MB | Click on the world: boosts units in an AoE radius around the cursor — speed only by default, `refreshStamina` (off) also refills stamina (radius and multiplier through `TapRadius` / `TapBoostMultiplier`); a `TapRadiusVisual` ring follows the cursor while a tap is possible. The pier is not clickable. Taps only with time running AND an empty hand (`CanTap`: `timeScale ≠ 0` and not `PlacementController.HoldsTool`, the controller injected through `Initialize`) — every pause is an input block, and a card or the sell tool in hand makes the click placement's (the ring hides then too); a click on UI never arrives at all (`OnWorldClick`). Every live tap clicks (`tapClip`, `PlayOneShot` with a small pitch jitter), whether it reaches anyone or not, on an `AudioSource` it adds to itself. Re-binds on `RunStartedEvent` |
| `AgeSystem` | MB | Owns the ordered `List<AgeDef>` of the ages that are BOUGHT — the first entry is the Age II. The Age I is where every run starts, never bought, so it has no `AgeDef` (what a run starts with lives on `StartConfigDef`; age bonuses never expire, so an "Age I bonus" would be the same thing). `DefOf(age)` is the one lookup — the price of entering that age and the bonus it grants, null for the Age I and past the end; never index the list directly. `NextAge` (= `DefOf(currentAge + 1)`) / `LastAge` / `CanAdvance` — free or affordable, by `TriggerAgeCmd.CanEnter`, the one rule the purchase asks too; `CanAdvanceIn(run)` asks it of a given run, for a caller that learned the run from an event payload. Current age lives on `RunContext`, so the system is stateless between runs; re-binds on `RunStartedEvent` |
| `AgeSequencer` | MB | Coroutine chain for an age transition, unscaled time, no fade: commit the zone for the rise → camera to it (`RefreshBounds` + `FocusOn` — the bounds would otherwise catch up only at the banner) → `IslandRisePlayer.Play` → "Age N" banner (its `CanvasGroup` faded in and out; N in Roman from the age number — `AgeDef.title` is never shown, only logged next to it, so the console shows a list out of step with its asset names). Taps from `InputHandler.OnAnyClick` (over UI too — the banner is UI): ×3, then skip, then close the banner after `bannerTapGrace`. Without a rise player the zone simply appears. The banner lives in the Canvas: `GameBootstrap` hands it over from `UIRoot` (`Initialize(banner, title)`, which also sets the idle state — alpha 0, no raycast block), so the sequencer holds no reference into the prefab; without one an age changes unannounced. Signals completion via callback. Pure choreography: every step takes a KNOWN time — the zone pick, which waits on a human, is a state instead; no perk pick follows an age |
| `PerkSystem` | MB | `RollPerks(age, run, grade = Common)`: weighted draw WITHOUT replacement from `PerkCatalogueDef`, filtered by `PerkDef.grade` (the two pools never mix), `minAge` (player's age number: `minAge 3` = offered once the run stands in the Age III) and the levels taken (`run.PerkLevel(perk) < perk.MaxLevel`: a perk comes back as its next level until the last is taken; `requires` = another perk taken at any level — one perk opening another; `requiresUpgrade` = a meta perk the run must have, `run.upgrades` — a perk that only makes sense on top of what the meta perk opens), fewer than `choicesOffered` when fewer are eligible (never filler). The dice are the run's: `IslandRng.Derive(run.seed, Hash("perks"), run.perkRolls++)`, never a global random — the same run at the same roll, with the same perks taken, is offered the same cards, so quitting on the pick cannot reroll it (without a run the roll is merely random). A special roll that finds NOTHING special eligible rolls the common pool instead (logged, same dice) — the offering was paid. `FindPerk(id)` — how a saved run finds its perks again. `ApplyPerk` takes the NEXT level: calls `perk.ApplyPerk(run, level)`, records it, then publishes `PerkAppliedEvent` (`Perk`, `Level`) — after both, so a listener already finds the level in `perksChosen`; a perk at its last level is left alone. Validates ids at startup (empty / duplicate = a future lost-perk bug). Never casts to `StatPerkDef` — a perk with behaviour is its own `PerkDef` subclass |
| `PerkDef` / `StatPerkDef` / `UnlockStructurePerkDef` / `PerkCatalogueDef` | SO | A perk: `id` (the save key), `title`, `description` (empty = it describes itself), `icon` (the card, 29×29) and `smallIcon` (the HUD cell, 20×20 — a separate drawing), `grade` (the pool), `rarity` (`PerkRarity`, the colour of the card's frame and nothing else), `weight`, `minAge`, `requires`, `requiresUpgrade`; `MaxLevel`, `DescriptionAt(level)`, `GetResources`, `ApplyPerk(run, level)`. One subclass per KIND of effect: `StatPerkDef` = `LevelledModifier`s with `levels`; `UnlockStructurePerkDef` opens a `lockedUntilPerk` building (one level). The catalogue is the list that is rolled |
| `OfferingSystem` | MB | The offering cycle (see its section): holds the `OfferingScheduleDef` and the `ResourceSystem`; the state lives on `RunContext` (re-bound on `RunStartedEvent`). `Advance(dt)` runs the clock and stops AT the end (`IsOver`); `CanOffer` / `TryOffer` pay the WHOLE quota out of the stock or nothing (`AddResource`, never the harvest gateway); `NextCycle` turns it. The clock for the strip: `Duration` (the current cycle's segments × `SegmentSeconds`), `Elapsed`, `TimeLeft`, `SegmentsOf(cycle)` (to place the offerings after this one), `StartSegmentOf(cycle)` (the years gone, for the strip's numbers). `Quota` is cached per (run, cycle) for the HUD; `IsSpecial`, `RewardGrade` (read BEFORE `NextCycle`). `UseSchedule(def)` — another schedule for this play session (`TestMode`). Decides nothing about WHEN — `GameplayContainerState` and `OfferingEndState` do. No schedule = the cycle is off (a warning) |
| `OfferingScheduleDef` / `OfferingQuota` | SO | The cycle as data (LittlePeeps/Offering Schedule): `segmentSeconds` (one year of the strip, for the whole run), `cycles` (one `OfferingQuota` per cycle, cycle 1 first: `segments` — its length, at least one — and `resources`; a class of its own, since Unity cannot serialize a list of lists), `stopAfterLastCycle` (finish offerings on the last entry), `growthPastEnd` for repeating schedules (the last set repeats ×growth per extra cycle, ceil; its length repeats as it is), `specialEvery`. `QuotaOf` returns a fresh list; `SegmentsOf` / `SecondsOf` / `StartSegmentOf`; the rules are static (`QuotaFor`, `SegmentsFor`, `SecondsFor`, `StartSegmentFor`, `IsSpecialCycle`) |
| `PrestigeSystem` | MB | The prestige economy, both halves; starts no run itself. EARN: `Calculate` = `PrestigeFormula.Points(run, meta)` — an age term (`agePoints` summed over the ages entered) and a harvest term, each paid only for what it BEATS of the profile's record, plus a time term every run is paid in full (see *MetaContext*); `CashIn` discards the run's bookmark FIRST (a run continued after it was paid could be paid twice; dying between the two loses one payout, never repeats one), then reads the payout and the gross terms BEFORE banking, banks, logs, saves — no age gate: the gods' wrath ends a run in any age (`OfferingEndState`), and a run too young to beat a record is paid only for its time. SPEND: the `upgrades` catalogue (`Upgrades`, in screen order; ids validated in `Start`; `FindUpgrade(id)` for a saved run), `FreePoints` / `IsTaken` / `CanTake` / `TryTake` / `TryReturn` over `MetaContext` — each take and return saves the profile. APPLY: `ApplyUpgrades(run)` — every taken upgrade through `RunContext.Grant`, called by `RunManager.StartNewRun`. `Initialize(meta)` forgets the taken upgrades the catalogue no longer has (their points free again) and saves at once. `SaveProfile` — after every change. `ResetProfile` (Settings → Reset Progress, main menu only): the profile reset in place, its file deleted, the saved run discarded |
| `GlobalUpgradeDef` / `StatUpgradeDef` / `Start*UpgradeDef` / `FreeAgeUpgradeDef` / `GlobalUpgradeCatalogueDef` | SO | A meta perk: abstract base (`id` — the save key, `title`, `description` override over the generated text, `icon` — the cell's picture, `cost` + `Cost` (≥ 1) — the price in prestige points; no levels, one icon is one upgrade; `ApplyToRun(run)`; `AddStats(stats)` — the stat-sheet part of `ApplyToRun` and only that, what a continued run rebuilds its sheet with (a kind that writes the sheet does it there and calls it from `ApplyToRun`; one-time grants stay in `ApplyToRun`, see *Saves*); text: `ScreenText` = the override, else `GeneratedDescription()`), one subclass per KIND of effect like `PerkDef`. `StatUpgradeDef` (LittlePeeps/Meta/Stat Upgrade) = plain `StatModifier`s, through `AddStats`. `StartResourcesUpgradeDef` (…/Start Resources) = resources, ADDED to the config's into `run.resources` (not harvest — it can never pay prestige). `StartPerkPickUpgradeDef` (…/Start Perk Pick) = one owed pick at the start. `FreeAgeUpgradeDef` (…/Free Age) = the run's first `freeAges` ages cost nothing (several such upgrades add up): it only raises `run.freeAgesLeft`; the player still presses Expand Island and picks the zone, and a free age grants its bonus and counts for prestige like a paid one. It replaced Start Age, which skipped ages while the run was built. What opens carrying (Peep Magnetism) is a plain Stat Upgrade on `CarryCapacity`. The catalogue (LittlePeeps/Meta/Upgrade Catalogue) is the screen's list, one cell each, in its order; registration is explicit |
| `SaveSystem` | MB | The two saves on disk (see *Saves*): picks the files (`meta.json`, `run.json`; `UseFiles` for test mode) and says in the console what happened. Profile: `Load` (never null — a fresh profile when nothing reads), `Save`, `DeleteSave`. Run: `LoadRun` (null when there is none or none reads), `HoldRun(snapshot, ms)` — the snapshot to write later, `WriteRun` — writes what is held (nothing held, nothing written), `ConsumeRun` (Continue: the file goes, the held snapshot stays the latest), `DiscardRun` (a new run, the cash-in, a reset: the file and the held snapshot go), `SetAsideRun` (a run that reads but cannot be put back: kept aside, not deleted) |
| `SafeFile` / `SaveSource` | Plain C# / enum | One save file written so a crash or a full disk mid-write can never cost what was there: `Write` through `<file>.tmp` → `File.Replace` with `<file>.bak`; `TryLoad(parse, …)` the main file, then the backup (`SaveSource` says which); an unreadable file set aside as `<file>.unreadable-<time>`, never deleted; `SetAsideMain`, `Delete` (the set-aside files stay — evidence); `Checksum` (SHA-256 hex). Over a folder and a name, so the tests run it in a temp folder; reports, never logs |
| `ProfileFile` / `ProfileStore` | static / Plain C# | The profile's format (`ToJson` / `TryRead`: version 1, the checksum over the data re-serialized compactly, upgrades sorted by id, a newer version refused as such) and that format in a `SafeFile` (`Save`, `Load` → `ProfileLoad` with the meta, the source and the problems, `Delete`) |
| `RunFile` / `RunSnapshot` / `IslandSnapshot` | static / serializable / static | The run's format: version 2, compact, the checksum over the file's own text — fields can be added without a new version. The snapshot: plain numbers and ids (`StructureSave` with its parts' `StateSave`s, `FenceSave`, `AmountSave` by resource name, `SectionSave` + `FootprintSave` / `ObjectSave`). `IslandSnapshot.Save` / `TryLoad` — a committed section with its whole generation plan, and back; pure C#, tested offline |
| `IRunState` | interface | A structure's part whose state a saved run carries: `StateKey` (stable — it goes to disk), `SaveState(List<float>)`, `LoadState(IReadOnlyList<float>)` — the latter right after the structure is instantiated, before its `Start`, accepting any numbers and clamping them. Implemented by `ResourceSource`, `ForgeHeat`, `RicePaddy`, `Mill`, `Sawmill`, `AnimalSpawner` (table in *Saves*) |
| `StructureCatalogueDef` | SO | Every structure in the game (LittlePeeps/Structure Catalogue; the asset `StructureDef/Structure Catalogue Def` on `RunManager.structureCatalogue`): the one place a saved run finds a `StructureDef` by id again (`Find`). Registration is explicit — **a new StructureDef goes in here**, or continued runs drop it; `StructureCatalogueTests` fails on one missing |
| `TestMode` | MB | Presets that stand in for the real ones during a playtest: `startConfig` (→ `RunManager.UseStartConfig`) and `offeringSchedule` (→ `OfferingSystem.UseSchedule`), an empty field = the real one. It plays on save files of its own (`meta_test.json` / `run_test.json`, → `SaveSystem.UseFiles`), so the real profile is never touched and Reset Progress in test mode resets only the test one. `GameBootstrap` calls `Apply` once, before the profile is loaded and the first run is built, and it holds for every run of that play session; a `[TEST MODE]` warning lists what was swapped. The switch is not on the component: it is a checked menu item (Little Peeps → Test Mode) stored per machine in EditorPrefs, so it never dirties the scene or reaches a teammate; in a build `IsOn` is always false |
| `GameHotkeys` | MB | Discrete hotkeys → events (B shows / hides the build panel, X sell, Esc one step back; digits 1–9, top row or numpad, open build tabs — the key IS the tab's position). The keys are the Game map's `BuildPanel`, `Sell`, `Back`, `Tab1`–`Tab9`, bound in the asset (see *Input*), handed over by `GameBootstrap` (`UseInput`); no fields of its own. Runs in `Update`, past UI raycasts and timeScale — consumers guard |
| `InputHandler` | MB | Raw input router (screen → world), and the one place that splits the pointer between the game and the UI. The pointer is the Game map's `Point` / `Press` — the mouse, a pen or a finger alike (see *Input*), handed over by `GameBootstrap` (`UseInput`); the right button (`SecondaryPress`) is the mouse's alone. The game's mouse has two buttons — no wheel, no middle. `OnWorldClick` (`PlacementController`, `TapSystem`) fires only when the press does NOT land on UI — `PressLandsOnUI`, a fresh raycast at the press point — and `OnWorldRelease` closes it when that press comes up, wherever the pointer is by then; `OnAnyClick` (`AgeSequencer` — the rise's taps, whose banner is UI) and `OnRightClick` (cancel) are unfiltered on purpose. The right button is two things, told apart by the EventSystem's Drag Threshold (the UI's own click-vs-drag line): released within it → `OnRightClick`, on the RELEASE; carried past it → a drag, never a cancel, and if it went down on the world (not over UI) `OnPan` reports each frame's screen-pixel move, counted from the press, while `IsPanning` (`CameraController`). `WorldPointerPosition` is THE world cursor for everything that follows it (the tool's ghost and stroke, the grid spot, the tap ring; `ScreenPointerPosition` is the same on the screen, `HasPointer` whether any pointing device is there); while a right press on the world is held it stays on the press point, so nothing slides across the island while the camera catches up — worked out on read, so Update order does not matter. All report at any time scale. `PressLandsOnUI` and `IsPointerOverUI()` (static — the EventSystem's last raycast, for a pointer already somewhere: a stroke, a hold) ask the EventSystem's raycasters, so any graphic with Raycast Target on counts, transparent or not: a screen that should leave the world usable needs its backdrop off (ZoneScreen's is, or the zone pick loses the right-drag), and the other way round the menus' `Dim` is fully transparent and still catches every click |
| `CameraController` | MB | The camera's brain, on its own object: pans a `CameraTarget` that the Cinemachine camera follows — WASD / arrows and the screen edge (the Game map's `Pan` and `EdgePan`, handed over by `GameBootstrap` — `UseInput` — and polled here, on unscaled time; the edge is the mouse's alone, and only after its first real move) and the right-drag (`InputHandler.OnPan`: the right button is also cancel, so only `InputHandler` may decide which a press is; keys and edge sit out while `IsPanning`). Zoom is `+` / `−` (`ZoomIn` / `ZoomOut`: the main row's `=` and `-`, and the numpad) over `zoomLevels` — vcam ortho sizes far → close, 16.875 / 11.25 / 8.4375 = ×2 / ×3 / ×4 on 1080p — as a cut, toward the screen centre, stopping at the ends. Whole pixels are not this class's doing: the `PixelPerfectCamera` on Main Camera (PPU 16, reference 640×360) and the `CinemachinePixelPerfect` extension on the vcam snap any ortho size to the nearest whole pixel scale of the screen, which is also why no zoom glides — every size in between is a broken one. Keys aim at nothing and work over UI. `ResetView` on `Start` and `RunStartedEvent`: the island centred at `startZoomLevel` (the classic view), as a cut (`PreviousStateIsValid = false`) — every run starts from one view; the vcam lens's own ortho size is overwritten. Clamped to `IslandGrid.WorldBounds` + a margin: `RefreshBounds` on `AgeStartedEvent` and `RunStartedEvent` (a new run's island, maybe grown by skipped ages; the first run is covered by `Start`), and when `AgeSequencer` asks, at the start of a rise; `SetExtraBounds` / `ClearExtraBounds` widen the clamp to the zone offers; `FocusOn(point, offsetY)` sends the target to a point. On the menus over the game (`UIMode.MainMenu` / `Pause`) the player's hands are off — keys, edge, zoom and the right-drag; a drag begun just before does not carry on under the menu. Every other frozen screen keeps the pan (the zone pick needs it). Starts from `UIModeChangedEvent.BootMode`, for `UIVisibility`'s reason |
| `HarvestVfxSystem` | MB | Pickup particles for every harvest. The effect is the source def's own `pickupFx`, else the resource's (`ResourceIconSet`, the `resources` field). **One shared emitter per effect PREFAB** (the `SharedEmitter` rule), made on its first harvest and reused — wheat, the mill and a boar flying the same ear share one (one system emitting many particles = one draw call). Moves the emitter and `Emit`s — deliberately not `EmitParams`, so the authored Shape module keeps working. **Validates instead of silently fixing** a prefab that isn't World-space/looping. Skips off-screen harvests |
| `HarvestNumbers` | MB | The floating "+1.2k" — universal, one prefab and one set of curves for every resource. Pooled world-space `TextMeshPro`, driven by one flat loop over a fixed-size array (no coroutine, no MonoBehaviour per popup); `SetText` overloads format in place, nothing lands on the GC. Cap + recycle-nearest-death. This owns the plumbing; **the feel lives in `HarvestNumberMotionDef`**, an asset shared with the `HarvestFeedbackWindow` |
| `HarvestFade` / `HarvestNumberFormat` | static | One implementation each of a reaped node's fade + squash and of the number's spelling ("+1", "+2.5", "+1.2k"), shared by the game and the `HarvestFeedbackWindow` so the preview cannot drift |
| `CollisionTarget` | MB (base) | Collision callbacks → `IEntrance` (root) for every unit, the first that takes it in ends the hit → a tired unit stops there → working: `IHitGate` check (root + children) → `ICollisionEffect` dispatch (root) → `Resolve`: the hit's verdict, raised as `HitResolved` (`HitReport`); `PassEnded` when a unit leaves one of its triggers; `FaceOf` (the struck face from a contact normal, shared with `CoastBump`); `SetColliderEnabled` toggles every collider under it, a `VisitZone` trigger included |
| `HitReport` / `HitVerdict` / `HitOutcome` / `HitContact` | plain C# | One hit once `CollisionTarget` has run it: the unit, the verdict (Useless < Blocked < Useful), `Final`, how it got there (Bounce / Pass / Ranged), `Point`, `Side`. The gates see it earlier, as it arrived — `Contact`, `Point` and `Side` only. `HitOutcome` (None < Worked < UsedUp) is what one effect did; the hit counts as the most any of them did |
| `BumpView` | MB | A bounce's squash of `squashTarget` (`Visual`) by verdict — `squashHeight` curve, `widthFollows`, `squashDuration`, `blockedSquash` / `uselessSquash` — throttled by `minInterval` (a stronger verdict always gets through), and its wave announced as `BumpedEvent` unless `waves` is off. Listens to the nearest `CollisionTarget` on it or above it; `Final` and `Pass` show nothing. LitMotion for the squash |
| `LeanView` | MB | A walk-through object bending after a unit crossing it: tilt / stretch / squat of `leanTarget` (`Visual`) from a damped spring of its own (`frequency`, `damping`, solved exactly per step), kicked once per crossing — past the middle, or on `PassEnded` if sooner — by verdict (`blockedLean`, `uselessLean`); kicks add up to a cap. `maxTilt`, `maxStretch`, `squatOnly` |
| `BumpVfxSystem` | MB | Every `BumpedEvent` → the wave of its verdict (`usefulWave` / `blockedWave` / `uselessWave`, empty = none), every `CoastBumpedEvent` → `coastRipple`. One shared emitter each; the art is drawn for a top face and turned by quarter turns (`TurnFor`), its centre snapped to `pixelsPerUnit`; skips off-screen bumps (`viewCamera`, `offscreenMargin`) |
| `CoastBump` | MB | On the `Ground` tilemap: a unit bouncing off the coast → `CoastBumpedEvent` at the waterline (`Waterline`: the contact stepped out by the art's outline, `southOutline` / `sideOutline` / `northOutline` px), throttled per place (`RecentPlaces`: `minDistance`, `minInterval`). The coast bulges under the hit and springs back through `CoastBounce` (`bulgePixels`, 0 = off; `bulgeReach`, `bulgeFrequency`, `bulgeDamping`), on scaled time |
| `Structure` | MB : CollisionTarget, `ICollisionEffect` | Placement identity: `def` (`StructureDef`). And the building tax: on a working hit pays whatever `AdditionalResourcePerHit` names for its def, out of `taxFxAnchor` (empty = the root); `Initialize(ResourceSystem)` only for what `StructureSystem` has put up, so a site pays nothing |
| `IEntrance` | interface | `TryEnter(unit)` — a building a unit can go INTO; decides by its own door rule and takes the unit off the field in one call, asked for every unit before anything else. `Serves(unit)` — whom the building is for, full or not; it decides nothing, it only tells a Blocked hit from a Useless one. Implemented by `Spawner` (tired or drunk) and `Tavern` (sober, served, seat free) |
| `IHitGate` | interface | `TryConsume(unit, in hit)` — decides AND spends in one call; asked before any effect, one refusal = plain bounce. `hit` is the hit as it arrived (`Contact`, `Point`, `Side`; no verdict yet), for a gate that cares where it landed. Effect-agnostic, so a gate composes onto any target; one rationing gate per target. Implemented by `VisitZone` and `ForgeHeat` (rationing), `Mill`, `RicePaddy` and `Sawmill` (plain looks that spend nothing; only `Sawmill` reads the hit) |
| `ICollisionEffect` | interface | `OnHit(unit, target)` — what a hit by a WORKING unit does once every gate let it through, returned as a `HitOutcome`; the worker check lives inside. `Serves(unit)` — whom the effect is for, the moment aside (for the verdict only). Implemented by `ResourceSource`, `ToolRack`, `GooseCoop` and `Structure` (the tax) |
| `IYieldScale` | interface | `Factor(unit)` — a per-hit multiplier on what a `ResourceSource` pays, UNDER the run's modifiers; asked only for a hit that pays, must not mutate. Implemented by `ForgeHeat` and `Mill` |
| `VisitZone` | MB, `IHitGate` | Per-visit hit ration (`hitsPerVisit` on the component, not in a def): `Dictionary<Unit,int>` filled on trigger enter, debited per hit, dropped on exit. Sits on its own child with the trigger AND a Static Rigidbody2D so its trigger events stay off the root; `Reset()` sets both up, `Awake` errors if the collider isn't a trigger |
| `ForgeHeat` | MB, `IHitGate`, `IYieldScale`, `IRunState` | The smithy's heat: every paying hit adds heat (only hits the source actually pays for); reaching the cap OVERHEATS it — plain bounces until it has cooled all the way to zero; cooling never stops. Hot yield = `ForgeHotYield` (×1 until a perk) shaped by the `hotness` curve, sampled after the hit's own heat. All four numbers are stats, resolved at use; `HitPaid` for presentation |
| `ForgeHeatView` | MB | On the smithy's root, next to `ForgeHeat`. The heat bar in the smithy's window: a flat cover shrinks over a fixed gradient (the fill never moves or stretches); overheat darkens the fill and lights overlays that fade with the HEAT, not a clock. Authored cold, so the build ghost shows a cold forge. Presentation only |
| `IStructureSpawner` | interface | The contract `SpawnSystem` reaches all three spawner kinds (`Spawner`, `AnimalSpawner`, `GooseCoop`) through: `Warmup` (once, on placement), `RefreshFromStats` (sheet changed), `Teardown` (give everything back NOW — run teardown and a sale; safe twice, leaves `OnDestroy` a no-op) |
| `Spawner` | MB, `IEntrance`, `IStructureSpawner` | The house. Per-slot spawn → travel → rest cycle, slot = `Free ↔ Occupied` (no lockout); the door (`TryEnter`) takes a tired or drunk unit into any free slot, whichever house launched it and whatever it works as; `TryShelter` is the same without the door rule (stuck rescue); launches through an open side (`StructureExits`); self-registers with SpawnSystem; base `capacity` × `HouseCapacity` materialised into slots at `Warmup`, grown on `RefreshFromStats`; rest duration through `SpawnerRecharge`; launch boost (`launchSpeedMultiplier` / `launchBoostDuration`) |
| `Tavern` | MB, `IEntrance` | Lets in a sober unit its `coinSource` serves (`workerYields`: who, and the price), with a seat free (`capacity`), and charges that price once on entry; holds it `stayDuration` (`Unit.EnterHold`), lets it out Drunk through an open side; with `autopilot` on, a tired guest leaves on autopilot. Sealed in → keeps its guests and tries again after another stay. Injected by StructureSystem (resources, grid, instance); `Forget(unit)` frees a seat on despawn; `EvictAll` (a sale) lets every guest out at once from where it stood, drunk, in any direction; `Occupied` / `Capacity` for a future occupancy view |
| `Mill` | MB, `IHitGate`, `IYieldScale`, `IRunState` | The watermill's store, an add-on over its `ResourceSource` (def `Never`): grinds whole sacks of Food on game time (`secondsPerSack`, up to `capacity`; the clock stands at zero while full); the gate refuses on an empty store, the scale is the number of sacks (the def's amount is per sack), `Paid` empties the store — an unlisted worker isn't paid, so the store stays. `Stored` / `Capacity` / `IsFull` for the future view |
| `RicePaddy` | MB, `IHitGate`, `IRunState` | The rice paddy's crop, an add-on over its `ResourceSource` (def `Regrow`, 1 hit): grows `growTime` seconds of empty field — any unit on it (a `Collider2D.Overlap` each frame, not an enter/exit list) holds it; the gate lets a hit through only while ripe, the source pays and uses the crop up; `Regrown` starts it again from zero. `Current` (Growing / Ripe / Harvested, derived) and `GrowthProgress` for the view |
| `RicePaddyView` | MB | The paddy's look on one renderer: growing sprites over the growth time in equal parts, ripe, harvested; a stretch-and-squash on every change of look (Y curve on its own clock, sprite swapped at `swapAt`), none on first show. Polls `RicePaddy`, presentation only |
| `Sawmill` | MB, `IHitGate`, `IRunState` | The sawmill's ends, an add-on over its `ResourceSource` (def `Never`): `Awaited` (Left / Right; a new one waits for Left); the gate lets through only a bounce that `Strikes` the awaited end — its face, or any face whose contact point is within `endReach` cells of it (capped at half the bench, measured against the bench's solid colliders at the hit); `Paid` switches the end and raises `Cut(struck)`. Zones drawn as gizmos when selected |
| `SawmillView` | MB | The sawmill drawn, next to `Sawmill` on the root: the blade heads for `Awaited` at one speed (`travelTime`) spinning through `bladeFrames`; on arrival after a `Cut` the log splits — the halves roll (`backRollPixels` / `frontRollPixels`) and fade (`splitTime`), the next log drops in (`newLogDelay`, `dropTime`, `dropPixels`). Derived, never queued: two cuts in flight turn the blade round, a cut with no log down puts it down at once. Authored at rest (blade left, log whole, halves off); only the halves' colour is touched. Presentation only |
| `Unit` | MB | Bouncing villager: stamina clock (`UnitDef.stamina` × `UnitStamina`, ticks whenever on the field) → `IsTired`; Drunk (`MakeDrunk`, timed) → `IsDrunk`; `TargetSpeed` (`UnitSpeed` × tired factor × drunk factor) held every step; profession for the outing (`Equip` / `Unequip`, `Type`); `Launch` (house — refills), `Resume` (out of a hold — refills nothing), `Boost(mult, duration, refreshStamina)` (tap), `EnterRest` (house: stamina 0, sober, tool back), `EnterHold` / `LeaveHold` (tavern), `OnBecameTired` (the one transition); the bounce rule (`minBounceAngle` bend + `bounceJitterDegrees` turn, `BendAwayFromNormal`), or the autopilot's turn to a house (`EnterAutopilot`, `autopilotRadius`, `autopilotMaxTurnDegrees`); `StuckWatch` → `IsStuck`; wedged kick; `IsOnField` (body simulated — not resting in a house, not held in a tavern), `IsHeld`, `Body` / `BodyCenter` (for a construction site's wall and area); injected with the island, `RunStats` and `SpawnSystem` on spawn |
| `StuckWatch` | struct | Fixed windows: a window the unit never left a disc of `radius` = stuck; the verdict clears once it gets out. No dependency beyond `Vector2` — tested offline |
| `StructureExits` | static | Where a unit or an animal may leave a structure on the grid (`CollectAllowedDirections`, `IsOpenExit`) and where it is put (`ExitPoint`: the ray from the box centre out of the footprint, plus a clearance); `TryPickExit` is both at once, a random exit's point and heading, the jitter turning the heading only. A bridge that is still a site counts as solid. Parameterised by grid + origin + footprint + border, not components — tested on a bare `IslandGrid` |
| `WaterSides` | static | Which side of a footprint runs along water: a WHOLE side (its outline, not its box), first of South → West → East, never North; water = a cell whose structure's def is `isWater`, or the one beneath a bridge (the sea never counts). `Find(grid, …)` for the island, `Find(origin, footprint, isWater)` over any predicate — the geometry tested offline. `FlipSouth` — the river stops or turns under the south wheel and runs on past the other end, so the art shows mirrored. Behind `IslandGrid.CanPlace(origin, def)` for `needsWaterSide` and behind `WaterSideVisual` |
| `RiverShapes` | static | A river cell's piece from its four neighbours: `Pick(n, e, s, w)` → `RiverShape` (End / Straight / Corner + counter-clockwise quarter turns from the drawn orientation: end open west, straight west–east, corner east+south); no neighbour or a junction = straight. `At(grid, cell)` on the island (river = `WaterSides.IsWater`), `Of(cell, isRiver)` over any predicate — tested offline, the generator's rivers included. Behind `RiverVisual` |
| `MountainShapes` / `MountainVisual` | static / MB | A mountain cell's look from its eight neighbours: `Pick(…)` → `MountainShape` (one of nine pieces + the inner corners over it); `At(grid, cell)` on the island (a mountain = a structure with a `MountainVisual`), `Of(cell, isMountain)` over any predicate — tested offline, the generator's mountains included; `Around` = the cells a change reaches. `MountainVisual` holds the nine sprites and the four corner renderers and only shows what it is told (`Show`); an empty corner sprite = not drawn yet |
| `BilliardAim` | static | The autopilot's eyes: `TrySteer` — the way to a house with a free slot in sight from a bounce (radius, turn limit, ≥15° off the wall, a body-circle `CircleCast` whose first hit must be that free house; animals ignored). Decides nothing; shared buffers, main thread only |
| `AimProbe` | static | Autopilot diagnostics (cost per look, what blocks the view, where units end up, running TOTAL). Every method `[Conditional("AIM_PROBE")]` — compiled away without that scripting define |
| `ToolRack` | MB, `ICollisionEffect` | One tool of one `ProfessionDef` on a walk-through trigger: an Unassigned worker crossing it takes the tool for the outing (`Unit.Equip`); Available / Taken visual roots. The five `Rack_*` prefabs are variants of `BaseRack`, each with its own def, profession, sprites and model height. No system injection: the tool only ever comes back through the unit holding it |
| `ProfessionDef` / `ProfessionView` | SO / MB | A profession per `UnitType` (Unassigned included): its `type` is what yields and stat scopes key on, its frames are the look; the view cycles those frames itself — the walk animation, no Animator, presentation only |
| `TiredView` | MB | The bars over a tired unit's head: polls `Unit.IsTired`, presentation only, sits under the visual root as a SIBLING of the model — it hides with the unit inside a house, and the walk frames, a flip and the shadow never touch it |
| `ResourceSource` | MB, `ICollisionEffect`, `IRunState` | The one payer for every hit that pays, static, a building or an animal: grants `def.resource` per allowed-worker hit (yield via `ResourceSourceDef.TryGetYield` × any `IYieldScale` on the object, e.g. `ForgeHeat`, `Mill`) through `AddHarvest`, from `fxAnchor`; after `hitsToDeplete` does what `def.depletion` says — `Regrow` in place after `regrowTime` × `SourceRespawn` (colliders off unless `keepBodyWhileDepleted`; a source that gave its body up also waits until nobody touches its structure's cells), `Despawn` (destroyed — animals and birds only), `Never`. No look of its own: `IsReady` / `Def` / `Accepts` / `Stats` and the events `Paid`, `Depleted`, `Regrown` are what add-ons and views read |
| `ResourceSourceView` | MB | The nodes' look (tree, field, bush, rock, alpaca), next to their `ResourceSource` on the root: Ready / Harvested visual roots (`swapStateVisuals`: swap, or harvested as an always-on base); on `Depleted` the ready root **fades and squashes** (`fadeOutTime`; `fadeCurve` on alpha via `SpriteRenderer.color`, `fadeScaleY` on the root — per prefab, through `HarvestFade`), dropped on `Regrown`. Regrow sources only; gameplay ends at the hit, so the fade can never hand out a free harvest |
| `Animal` | MB | A den's animal: only the link back to its `AnimalSpawner`, so the den can refill the slot when it despawns. The harvest is the `ResourceSource` beside it; movement is `AnimalWander` |
| `AnimalWander` | MB | Kinematic wander: point in the owner's territory → walk straight → pause → repeat. A look-ahead probe (`AnimalSpawner.IsBlocked(from, to)`: off-island, an `animalsAvoid` structure or a construction site — a refused cell stops a step into it, never one off refused ground) and a comfort distance to other animals stop it and send it off the other way — polled, since kinematic pairs get no callbacks. Without an owner it wanders a plain circle around its start. `Alive` (static) lists every wandering animal, for the crowding check and the sites |
| `AnimalSpawner` | MB, `IStructureSpawner`, `IRunState` | Keeps ≤ `maxAnimals` animals in the structure's territory (land cells within `territoryRadiusCells`); each comes OUT through a free side (`StructureExits`, `releaseGap` + jitter) — sealed in, nobody leaves until a side opens; one replacement per `spawnCooldown`; an animal that regrows (a shorn alpaca) keeps its slot. Territory around `instance.Cell`. `IsBlocked` has a pure static overload over any grid (tested without a scene). `Animals` (read-only) lets the island rise pop a new den's animals up with it |
| `GooseCoop` / `GooseFlock` | MB, `ICollisionEffect`, `IStructureSpawner` / Plain C# | The goose coop (see its section): `releasedBy` (professions, empty = any), `flockSize` × `DenCapacity` (scoped by the bird's def), `restTime`, `releaseGap` / `releaseJitterDegrees`, `releaseSound`, `pen`. A working hit lets every ready bird out through `StructureExits.TryPickExit`; `NotifyGone` takes one back, `Flying` is read by a sale. `GooseFlock` is the books — ready / out / resting — tested without a scene |
| `Goose` | MB | A bird that is out: dynamic body at a held `speed`, a unit's bounce corrections, `releaseImmunity` with its trigger off, its own stuck watch. `GoHome` (unpaid, a small puff), `SendHomeFrom(rects)` for a wall that came up over it, `Alive` (static) for the sites and the regrowing trees; every end goes through `OnDestroy` → the coop |
| `GoosePenView` | MB | The ready birds standing in the pen: a clone of `modelTemplate` each, on its own pixel-snapped spot inside `penArea`, turning now and then (`turnInterval`). Presentation only; the placement ghost shows an empty pen |
| `RandomVariant` | MB | Leaves one of `variants` on and the rest off for good, in `Awake` (so a variant that goes off never makes its shadows). The rock's three looks; not seeded |
| `Pier` | MB (marker) | Marks the run's pier (anywhere in the prefab). Empty and read by nothing since the prestige button left with the offering cycle; kept for whatever the pier becomes next, which can find the run's pier by it among the start structures |
| `SpriteShadow` | MB | A drop shadow built at Start from the `SpriteRenderer` beside it (black, translucent, one sorting step behind, a few pixels off) and re-synced every frame (sprite, flip, sorting). The ghost never Starts, so it never has one, and a site's blueprint copies plain renderers only |
| `WaterProjection` | MB | On a structure's root: the dark and light blocks it throws on the water, children of the root so a squash does not stretch them. `StructureSystem` calls `Show` only on what it really places, so the ghost and a site's blueprint have none. The art and the sorting come from `IslandSystem.ProjectionLook`; `lightInsetPixels` on the prefab |
| `DualVisual` | MB | Shows one of two child roots — a fence by edge orientation, a forest by grid-row parity (neighbours interlock). The caller decides (`StructureSystem.ApplyPlacementVisual` for a forest); the placement ghost and a site's blueprint use it too |
| `WaterSideVisual` | MB | Shows one of three child roots — the watermill's art for its river side (south / west / east, each authored in full in the prefab); no side = south; `southFlippedRoot` (empty = the plain south root) where `WaterSides.FlipSouth` says so. Set by `StructureSystem.ApplyPlacementVisual`, for the ghost too |
| `RiverVisual` | MB | A river cell's art, on the River root: `model` + the `end` / `straight` / `corner` sprites as drawn; `Show(RiverShape)` sets the sprite and turns only the model (so it must sit on the cell's centre — and carry no `SpriteShadow`, which would turn with it). Set by `StructureSystem.ApplyPlacementVisual` and re-set when a neighbouring river cell comes or goes |
| `StatModifierText` | static | A modifier as card text ("+5% FOOD (FARMER)") — mechanical on purpose, durations named as durations so a sign never reads inverted. Behind `AgeDef.BonusText`, `StatPerkDef.GeneratedDescription(level)` and `StatUpgradeDef`'s: an empty override keeps a card following the data. A levelled bonus reads its step, then the total once the run already holds some: "+20% TAP RADIUS [TOTAL +40%]" (square brackets — the parentheses belong to the scope); a 0 step gives no line |
| `ResourceFormat` / `RomanNumeral` | static | The one abbreviation rule for amounts (wallet and prices must shorten alike): always floored; below 100 one decimal (`42.9`), 100–9999 whole, from 10000 ≤ 4 digits + k / M / B / T (`1256k`, `12M`). The only difference is a trailing ".0" below 100: `Abbreviate` (prices, quotas, hints) drops it (`50`, `0.5`), `AbbreviateBalance` (the live wallet in `ResourceUnit`) keeps it (`15.0`), so the bar's resources read alike side by side. Float noise is dropped through `decimal` (0.1 × 3 shows `0.3`), the separator is always a dot whatever the OS locale; ages in roman numerals everywhere the player sees one |
| `UIRoot` | MB (UI) | The UI's front door on the Canvas prefab, two directions. In: `Initialize(UIServices)` hands the set to every `IUIElement` under the Canvas, inactive ones included — found, never listed. Out: what the game drives — the screens a state shows (`ZoneScreen`, `PerkScreen`, `OfferingWindow`, `MetaScreen`), the menus (`MainMenu`, `PauseMenu`, `Settings`) and the age banner (`AgeBanner` CanvasGroup + `AgeTitle` text, for the `AgeSequencer`). `GameBootstrap` holds this one reference. Not a singleton, no logic; errors in `Start` on a missing screen, the offering window (without it the end of a cycle cannot ask, so no run can ever end) or the main menu (the game then starts straight into the run), warns on a missing pause, settings or banner. Its fields must point at objects IN the Canvas — a prefab asset dragged in from the Project window is not in any scene, reports itself inactive and can never show |
| `UIServices` / `IUIElement` | Plain C# / interface (UI) | The one way a system reaches the UI. `UIServices` = the long-lived things the Canvas may use — `ResourceSystem`, `AgeSystem`, `OfferingSystem`, `RunManager` (the current run, never a cached `RunContext`), `PlacementController`, `CameraController`, `ZonePreviewOverlay` — one field each, named after its type, packed once by `GameBootstrap`; `WarnMissing` names an empty one at boot. Plus `InputActions` — the game's one `InputSystem_Actions` (see *Input*), for an element that follows the pointer itself; always made by bootstrap, so not in `WarnMissing`. `IUIElement.Initialize(UIServices)` is implemented by every Canvas element that needs one (`BuildPaletteUI`, `SellButtonUI`, `BuildPanelToggle`, `ResourcePanel`, `ZoneSelectionUI`, the three age panels, `TimePanel`, `OfferingTooltip`, `PerkPanel`); it may arrive before the element's own `Awake`, so it only stores, and drawing starts in `Start`. Runtime-spawned UI (cards, resource units) does not implement it — its spawner passes what it needs |
| `UIVisibility` | MB (UI) | The one table of what is on screen: a row per `CanvasGroup` with the `UIMode`s it is visible in, every row applied on each `UIModeChangedEvent` (alpha, interactable and blocksRaycasts together) — faded when the row has timings (`fadeIn` after `fadeInDelay`, `fadeOut`, real seconds; `slide` — canvas pixels it leaves toward and arrives from; clicks follow the target at once), through a `CanvasGroupFader` per row; a row already in step is left alone, a fade in flight turns round. The boot and the build panel switch cut. One switch besides the mode: a row ticked `followsBuildPanel` is visible only while its mode says so AND the player has the build panel shown (`BuildPanelShownEvent`) — still the table's row, so the group keeps one owner. Boots into `UIModeChangedEvent.BootMode` (the main menu) in its own `Awake`, so its order against `GameBootstrap` cannot matter. A group that is NOT a mode's business has no row and one owner of its own — the settings, open over two modes, own a `CanvasGroupFader`; a group with a row is set by the table and nobody else |
| `CanvasGroupFader` | Plain C# | Shows or hides ONE `CanvasGroup` — at once (`Set`) or over real time (`Fade(visible, duration, delay, slide)`: LitMotion on `UpdateIgnoreTimeScale`, OutCubic, from wherever the group is, so an interrupted fade turns round). Interactable and blocksRaycasts follow the target at once, not the alpha; only a group with a `slide` is moved. Belongs to the group's one owner — a `UIVisibility` row, or `SettingsUI` |
| `TimePanel` | MB (UI) | The time strip (`Hud/TimePanel`): the offering clock as a belt of years crawling left toward NOW, the circle. A segment is always `segmentWidth` (58) px, so the belt moves at one speed; it is laid out FROM the clock — tick k of the current cycle at `nowX + k·58 − moved`, `moved` = elapsed in whole SCREEN pixels (the root canvas's `scaleFactor`: finer than the art's pixels, so it glides, yet every piece lands on a screen pixel and stays crisp) — and laid out again only when it has moved one, so it stops wherever the clock stops and the offering reaches the circle exactly when the cycle runs out. The pieces are made at runtime and pooled: the line and the year ticks on `Belt` (its RectMask2D runs from the circle's edge to the dots); where a cycle ends, an offering tick in the year tick's place, CUT IN THREE at `Start` (`Sprite.Create` from the sprite's texture rect — so the offering sprite must not be tightly packed in an atlas): its line ends go on `Belt` with the line, round the big diamond; its middle, the small diamond (`diamondWidth`), is what holds the stand. The offering waits at the STAND, the strip's right end: the big diamond (`Offering/Point`, `bigDiamond`) with the hands (`Offering/Icon`) under it. When the belt brings its place there, it leaves with the hands — `Point` is hidden and the belt carries a copy of it on `Riders` (whose clip, `Track`, reaches from inside the circle to the stand) from the same column, no jump — and rides into the circle. Once it is off the stand, the small diamond comes in from behind the right edge at the belt's speed and holds the place until the offering is made; then the next one's big diamond and the hands stand there again. The dots between the belt and the stand (`dots`, made Filled from the right) stay while the last year before the offering comes out. Just before it leaves, the line comes out over them toward the stand AT THE BELT'S SPEED: the code moves `Belt`'s right edge to `dotsRight − toGo` (`toGo` = how far the waiting offering's place still is from the stand), so it starts when that is the dots' length away and reaches the diamond the moment it sets off — nothing to tune, it follows `segmentSeconds` and `segmentWidth`. The dots show only right of the line and of a big diamond leaving over them, never through it. Under the stand, three more dots (`standDots` = `StandDots`, optional, one pixel after `Dots`), hidden while the big diamond stands: they show behind it as it leaves and go out `standGap` short of the small diamond coming in (the gap `Dots` keeps from the stand, read from the prefab) — Filled, the origin switched per layout, since only one side is ever cut at a time. Every position is counted from the panel's LEFT edge (an odd width with a centred pivot would put the pivot between pixels and every rounded piece half a pixel off); when the cycle is over the belt has moved the whole cycle exactly, so the diamond sits right in the circle under the end-of-cycle window. Under every tick its year (`StartSegmentOf(cycle) + k`: years since the run's start, again from 1 next run), copies of the `Years/Year` template label, centred on whole pixels; the tick the hands ride to has none. The panel's own Image catches the pointer: while it is on the strip, `OfferingTooltip` is up. An `IUIElement` (`OfferingSystem` from `UIServices`) |
| `OfferingTooltip` | MB (UI) | The offering's tooltip under the strip (`TimePanel/Tooltip`): "N years until Offering" (years left counted up; "Offering" in `highlight`) and the quota — one `ResourceUnit` per resource in a two-column grid, the amount in `shortColor` while the stock is short of it. Up while the pointer is on the strip (`TimePanel` calls `Show` / `Hide`); live while up — the years count down, the colours follow `ResourceChangedEvent`, a new cycle brings its quota. Its top-right corner (the tail) stands at the hands' bottom-right + `offset`, followed in `LateUpdate`. Sizes itself as `HintView` does (Vertical Layout Group, no Content Size Fitter), one pixel wider when that would leave the centred grid on a half pixel. CanvasGroup: never takes a click. An `IUIElement` (`OfferingSystem`, `ResourceSystem`) |
| `OfferingWarning` | MB (UI) | The line under the strip (`TimePanel/OfferingWarning`): "NOT ENOUGH FOR OFFERING:" and each resource still missing — a `ResourceUnit` (icon + how much is missing, cut to its number with `FitToAmount`, tinted the prefix's colour), comma-separated. Up within `warnSegments` (3) years of the offering and only while something is short: its point is that the player has to act, so a covered quota says nothing. Live — the amounts fall as the stock grows, it fades out the moment the quota is covered and back if the stock falls short again; gone when the time is up (the offering window takes over). While up it breathes (alpha between `alphaLow` and `alphaHigh`, `breathSeconds` a breath); the breathing and the fades are real time, whether it is up follows the offering clock. Laid out in code, in whole pixels, from the `prefix` label (a child, authored in the unit's number font and row; the commas are copies of it), the line centred in the object's width. CanvasGroup: never takes a click, so the strip's tooltip still opens through it. A prefix that is not a child or no unit prefab — a warning in the log, no line. An `IUIElement` (`OfferingSystem`, `ResourceSystem`) |
| `OfferingWindow` | MB (UI) | The end-of-cycle window (`Screens/OfferingWindow`, `UIVisibility` row `OfferingEnd` only, stays ACTIVE — its `CanvasGroup` hides it; the root's 0.7 black swallows the clicks). An `IUIElement` for `ResourceSystem` only: the stock colours the amounts, whether the quota can be paid is the caller's word. `Show(quota, canOffer, onOffer, onWrath)` → whether it can take an answer (false when inactive or a button is missing); wires the buttons there, idempotently, so a second `Show` adds no second listener. Pay is dead while `canOffer` is false (not interactable, the whole button at `payDisabledAlpha` through its own `CanvasGroup`, and `OnPay` checks too); Face the Wrath is a `HoldButton`. One answer per question: one call, made after both callbacks are dropped; `Hide` drops them. The quota: one `ResourceUnit` per resource (the light *Variant For Offering*, pooled), `shortColor` where the stock is short, laid out in code — rows of `perRow`, each row centred on its own, the block centred in `costArea`, Floor-rounded to whole pixels (a grid would leave a short row hanging on the left) |
| `HoldButton` | MB (UI) | A button that answers on a HOLD, for answers that cannot be taken back — `PerkCardUI`'s interaction without the card: press and keep holding `holdDuration` (unscaled time); letting go early or sliding off cancels, coming back does not resume; 0 = a click confirmed on RELEASE. `Confirmed` event; `Interactable`. The optional `fill` grows from its left edge in whole pixels (its authored rect is the FULL fill; an Image without a sprite cannot be Filled) |
| `PixelSnapText` | MB (UI), ExecuteAlways | Puts every line of a TMP label on whole canvas pixels, from TMP's `OnPreRenderText` (after layout, before the upload, so multi-line, rich-text and changing text alike): a centred line so its INK is centred, Floor-rounded (the `AgeAdvancePanel.SetCentred` rule), any other line so its ink starts on a pixel; each baseline to a whole pixel below the box's top. Measured from the box's EDGES, never its pivot — the box must sit on whole pixels, and the font must be at a crisp size (m6x11plus 18 / 36, Micro5 11): it moves lines, it cannot fix a glyph drawn at a fractional scale. On every label of the offering window |
| `MainMenuUI` / `PauseMenuUI` | MB (UI) | The title screen's and the pause's buttons (`Canvas/MainMenu`, `Canvas/PauseMenu`; `UIVisibility` rows `MainMenu` / `Pause`; stay ACTIVE). The title screen sits around the island, not on it: the title (an image of three layers) above, Play — or Continue in its place, in a Vertical Layout Group, so the one put away leaves no gap — below, Settings and Quit as icons in the top-right corner. The pause is a `MenuWindow`: Resume / Settings / Main Menu / Quit. Their buttons and windows are instances of four shared prefabs (`Prefabs/Elements`): `TextButton` (the `res_panel` plate and a Micro5 label — the pause's and the settings' buttons), `BigButton` (a VARIANT of `TextButton`: `bttn_age_expand` and a gold m6x11plus 36 label — Play, Continue), `IconButton` (a 24×24 plate and an icon — ⚙, the door, the HUD's ≡) and `MenuWindow` (the offering window's frame — its two halves stretched over the window, so the window's own size is the only one to set — and the title). Each instance keeps only what is its own (the name, the label, the width; Reset Progress also its red tint, `HoldButton` and fill; ≡ its `PauseButtonUI`), so a change of look is made once, in the prefab. Both lie over the shared `Dim` (its own row, `MainMenu` and `Pause`, so the hand-over between them never crossfades two dims; fully transparent now, at the game designer's request, and still catching the clicks). Decide nothing: `Show(…callbacks)` wires where the clicks go, `Hide` drops them; `MainMenuUI.SetRunInProgress` swaps Play for Continue; `SetPanelShown(false)` puts away the main menu's `controls` (the buttons and the icons — the title stays above the settings) or the pause's window while the settings stand in their place. A missing button: error on the main menu (it is the only way into the game), warning on the pause (Esc still resumes) |
| `SettingsUI` | MB (UI) | The settings (`Canvas/Settings`), one window for both places it opens from: `Show(onClose, onReset = null)` — the caller brings what Back returns to and whether Reset Progress is on offer (the main menu only). Volume (a whole-number `Slider`, its value in % beside it), fullscreen and Send Statistics (On / Off, read back from the setting) apply the moment they change (`GameSettings`) — no Apply button, Back only closes; `Hide` writes `PlayerPrefs`. Reset Progress is a `HoldButton` — the hold is the confirmation; one reset per opening (the button then locks and says so). `Close` (Back, Esc) hands the screen back, `Hide` (the caller's `Exit`) does not. A `MenuWindow`, like the pause. Its visibility is its own, not a row (it opens over two modes): a `CanvasGroupFader` that fades it in (0.12 s, real time) and closes it at once, so it never overlaps the window it hands back to. Stays active |
| `PauseButtonUI` | MB (UI) | The HUD's ≡ button (`Hud/MenuButton`, the top-right corner — where the main menu's icons stand): a click publishes `PauseRequestedEvent`, and `GameplayContainerState` opens the pause from normal play only. Decides nothing. No button — a warning; Esc still pauses |
| `GameSettings` / `AppQuit` | static | The machine's settings, in `PlayerPrefs` (never the profile, so a reset leaves them alone): `Volume` = `AudioListener.volume`, the whole game's (no mixer, no music yet), applied at boot (`ApplySaved`); `SetFullscreen` — the display's size, or a window of the largest whole multiple of 640×360 smaller than the display (the window mode itself Unity remembers between launches); `SendStatistics` — on unless turned off, a change goes straight to `Statistics.SettingChanged`. `AppQuit.Quit` — `Application.Quit`, or in the editor leaving Play mode, so the same click means "stop the game" in both |
| `Statistics` | static | Unity Analytics, see *Statistics*. `Initialize` (from `GameBootstrap.Awake`; writes the setting into the end-user consent, starts Unity Services in the background — `development` environment in the editor and development builds — and asks an owed deletion), `SettingChanged` (from `GameSettings`: the consent, and on Off a data deletion — owed in `PlayerPrefs` if the services are not up), `RunEnded(run)` (from `OfferingEndState` on the wrath: the event `runEnded` with `runSeconds` and `playSeconds` in whole seconds; nothing if the services did not start) |
| `GameTime` | static | The one writer of `Time.timeScale` (see *Pauses*): `Freeze` / `Run` at once — the screens that interrupt play to ask — and `FreezeOver(seconds)` / `RunOver(seconds)` over real time: slowing eases out, waking eases in (LitMotion on `UpdateIgnoreTimeScale`, no scene object, so a ramp outlives the state that started it). Every call first drops the running ramp. Every freezing state goes through it; only the main menu (`WakeSeconds`) and the pause (`FreezeSeconds` / `ResumeSeconds`) ease |
| `MetaUpgradesUI` / `MetaUpgradeSlotUI` / `MetaUpgradeTipUI` | MB (UI) | The Ancestral Wisdom window (`Screens/MetaScreen`, `UIVisibility` row `MetaUpgrades`, stays active): the free points beside a star, a cell per catalogue entry instantiated per `Show` from the slot PREFAB (the icon bright when taken, dim when not; the price in the corner only while there is something to pay — blue when the free points cover it, red when they fall short, `PrestigeSystem.CanTake`), a footer, and the Next Island button. Left click → `PrestigeSystem.TryTake`, right click → `TryReturn`, then every cell is redrawn (one point moving changes what the rest can afford). While the pointer rests on a cell, `MetaUpgradeTipUI` — its own window, not `HintView`, with no delay — shows the name and `GlobalUpgradeDef.ScreenText`. Next Island is one-shot (button locked, callback dropped before the call) and hands back to `MetaUpgradesState` |
| `ResourcePanel` / `ResourceUnit` | MB (UI) | Top resource bar: one `ResourceUnit` per `ResourceIconSet` entry, bound to its `ReactiveValue`; the icon set's order IS the display order (the set also carries each resource's pickup effect, see `HarvestVfxSystem`). An `IUIElement`: `ResourceSystem` comes from `UIServices`, the row is built in `Start`. `ResourceUnit` is the one icon + amount widget for the wallet and for every price; its optional `ring` — a one-pixel outline round the icon's silhouette, drawn by the "Little Peeps/UI Icon Ring" shader — stays off unless a caller asks (`ShowRing`; only the age price does). The bar and the price grids keep the prefab's fixed cell; `FitToAmount` cuts a unit to its number instead, for a line of units laid end to end (`OfferingWarning`) |
| `AgeAdvancePanel` / `AgeCostPanel` | MB (UI) | The age panel — one sliced background that grows by price rows (layout only, the button pinned to its bottom). `AgeAdvancePanel`: the age we are IN — "AGE IV" and the bonus it grants in two lines (the data's "+10% ALL PRODUCTION" split at the first space); an age without one (the Age I has no AgeDef) shows `noBonusText` in a single line midway between the two. The labels are centred by their INK on whole pixels — TMP's own centring lands a line of odd width on half a pixel and a pixel font blurs there; the advance would carry the empty column after the last letter. And the Expand Island button — the one control that BUYS an age, interactable while it is free or affordable (`AgeSystem.CanAdvanceIn`). `AgeCostPanel`: the price of the NEXT age, one `ResourceUnit` per cost entry (the age variant of the bar's prefab — digits a pixel further right, room for the ring), hidden on the last age; while the next age is free it hides too and its sibling `freeLabel` ("FREE") stands in its place; an amount the player can't pay is `unaffordableColor` and rings its icon. The age comes from event payloads, never read back off `AgeSystem`, so subscriber order cannot matter. Both `IUIElement`s: `AgeSystem` (and `ResourceSystem` for the price) from `UIServices`, the first run's age from `RunManager.CurrentRun`. `AgeTimelinePanel` / `AgeTimelineCard` (+ `AgeCard.prefab`) — the earlier ladder of ages — are still in the project but on no object |
| `BuildPanelToggle` / `BuildTabBar` / `BuildPaletteUI` / `SellButtonUI` | MB (UI) | The build panel: four sibling widgets under `Hud`, each in its own corner and each OWNING one state; they talk through `PlacementController` and the EventBus, never through each other. The sell button, the tabs and the palette each have a `UIVisibility` row ticked `followsBuildPanel`. **Toggle** — shown / hidden (starts shown, kept across screens and runs) → `BuildPanelShownEvent`; a click or B flips it, X or a digit brings a hidden panel back (normal play only); hiding puts down the tool in hand — a tool held by an invisible panel would turn the next tap into a building; optional label swap (`hideLabel` / `showLabel`). Not a mode. **Tab bar** — the open tab: a button per tier in `BuildPaletteDef` (Tier I covers Age I, Tier II covers Ages II–III, Tier III covers Ages IV–VI, and Tier IV covers Ages VII–XX. `showEmptyTabs` keeps all four selectable), digits 1–9 in normal play, `BuildTabChangedEvent` on every change (the first from its `Start`); the open tab survives other screens and runs. **Palette** — the cards only: a tab's cards are spawned the first time it opens, then a switch only shows / hides them (a card keeps its state, the strip jumps to its start), locked below `requiredAge`; a click ASKS the controller (`Select`, or `PutDown` for the card in hand) and the highlight is read back from `ToolChanged`, hidden cards included; prices, counts and locks follow the age, the run (read in `Initialize` — the first run starts before it can hear `RunStartedEvent`), every build or sale and `ResourceChangedEvent` (the game harvests under it), at most once a frame and only while live; a card that fills its limit leaves the hand. Live in `UIMode.Playing`, asleep over any other screen. **Sell button** — a click or X takes the sell tool or puts it down; its frame comes from `ToolChanged`. The widgets boot live (as if in `Playing`), so the order of their subscriptions against `GameBootstrap.Awake` cannot matter. Palette, sell button and toggle are `IUIElement`s (`PlacementController`, the palette's wallet and `RunManager` from `UIServices`); the tab bar needs no system |
| `BuildTabUI` / `BuildCardUI` / `BuildCardRow` / `BuildPanelScroller` | MB (UI) | One tab, spawned by the tab bar (fixed root = layout / click slot and the only raycast target, `Visual` child slides right while hovered or open, LitMotion on unscaled time, pixel-snapped); one card, spawned by the palette (fixed root = slot, `AnimatedVisual` child moves, LitMotion; every size and lift from the shared `BuildCardMotionProfile` asset). The card in hand is OPEN — selected and open are one state (`SetSelected`): its slot widens, so the row moves the neighbours apart, and it shows the name, the description and the terrains the building may stand on. The terrains are `terrainChips` — pairs {`TerrainType`, chip object} wired in the card prefab (`CardBody/Info/Terrains`, one chip per terrain), each chip on by `IslandGrid.IsTerrainAllowed`, the placement rule itself (empty `allowedTerrain` = every terrain). **Rework when a second place shows terrain chips** (likely — a zone card, a hint): the chips' colours are typed into their Images inside BuildCard.prefab (a light fill + two dark quarters per terrain), so a second place would copy them and the copies would drift. Then move the row into its own prefab with a component that takes the allowed terrains (`Show(TerrainType[])`), and the colours into ONE asset `TerrainType → light / dark` (or a chip sprite per terrain from the artist) that every place reads. A card the player cannot pay for stays opaque: every Image of its `artwork` turns grey (the profile's `unaffordableMaterial`) and its price red, the in-hand frame keeps its colour; a locked one keeps its colours under the lock overlay. `BuildCardRow` is the row's Horizontal Layout Group that also owns the DRAW order: a raised card only records its priority, and the row reorders its children in `LateUpdate`, so a card never loses its place and nothing reorders while the row is being switched on or off. The hover hint is off on the card prefab (`showHint`), since the open card says it all. A card's hover reads the UI map's `Point` (the palette passes it in `Init`, from `UIServices.InputActions`) — the point the EventSystem hovers the buttons with, so a card and its button agree, for a finger too. `BuildPanelScroller` is the palette's pixel-snapped drag / wheel strip — a drag swallows the click it started with |
| `ZoneSelectionUI` / `ZoneCardUI` / `ZoneCollageView` | MB (UI) | The zone screen: a card per offer (the biome's name, a window onto its collage, its description); the focused card's `body` is raised by `focusLift` and framed, the root stays where the row put it. `ZoneCollageView` is the window (a RectMask2D over a larger collage): it travels the collage clockwise at `speed` while the pointer is on the card, on unscaled time, in whole pixels, and stops where it is. The screen owns the preview and the camera focus (sticky, from hover; `focusOffsetY` keeps the zone clear of the cards; `ZonePreviewOverlay` and `CameraController` come from `UIServices`, both optional); a plain click publishes `ZoneSelectedEvent` and locks every card; holds no run. Written apart from the perk card on purpose |
| `ZonePreviewOverlay` | MB | Draws the focused offer on the water: one quad mesh (fill in the biome's `previewColor` + an inset outline), built like `GridOverlay` in world space, so the object stays at the origin. `WorldBounds` / `WorldCentre` for the camera |
| `PerkSelectionUI` / `PerkCardUI` | MB (UI) | The perk screen: owns the cards and nothing else — places them from code in whole pixels (`spacing`, up to `MaxCards` = 3, fewer centred in the room of three; no layout group on the container), publishes `PerkSelectedEvent`, holds no run. On screen per `UIVisibility` (`PerkPick`); stays ACTIVE and is hidden by its `CanvasGroup` (an inactive panel's `Awake` would run inside the reveal). `Show(perks, run)`: each card offers the level after what the run has taken — its roman numeral is that level, its text `DescriptionAt(level)`, the numbers in it painted by the card (`numberColor`). The icon's frame is the perk's `rarity` (`rarityFrames`: a sprite per `PerkRarity`), and a row of icons shows the resources the perk acts on (`PerkDef.GetResources`, read from its data). A card confirms on HOLD (release, never press, even at `holdDuration 0`), unscaled time; the lit look = hover, scale = press (LitMotion), the fill inside Hold to Claim = hold — three independent visuals |
| `PerkPanel` / `PerkSlotUI` | MB (UI) | The HUD's taken perks, top-right under the resource bar: one `PerkSlotUI` cell per perk in `perksChosen`, in the order first taken, two columns filled right to left (Grid Layout Group with Start Corner AND Child Alignment Upper Right — with fewer cells than columns the grid shrinks to them and places the block by the alignment, so a lone perk would sit left otherwise). No empty places: cells appear as perks are taken. Built from the run in `Start` and on `RunStartedEvent`, one new cell or one level up per `PerkAppliedEvent`; spare cells are switched off and reused. A cell shows the perk's `smallIcon` (none = the bare frame) and, under the pointer, a `HintView` hint — `title` + `DescriptionAt(level)`, the text the selection card of that level showed — to its LEFT (`HintSide.Left`: the column stands at the right edge, a window above would cover the perks over it). The corner digit is the perk's level (`levelLabel`). `PerkPanel` is an `IUIElement` (`RunManager` from `UIServices`) |
| `HintView` / `HintContent` | MB / plain C# (UI) | The one hint window: a child of the Canvas root, outside `Screens`, so no UI mode hides it; never takes a click. A source keeps one `HintContent` (title, body, price lines, footer — every part optional, an empty one switches its section off) and publishes `HintShowEvent` / `HintHideEvent`. Appears after `showDelay` (unscaled time), at once when another hint closed within `chainWindow`; sizes itself to its longest line up to `maxWidth`, then to the height that needs; placed by the event's `Side` (above / left, flipping when there is no room), kept inside the Canvas, in whole pixels. Build cards fill it through `StructureHint` |
