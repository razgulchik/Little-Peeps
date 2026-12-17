using UnityEngine;
using UnityEngine.Rendering;

namespace LittlePeeps
{
    public class Unit : MonoBehaviour
    {
        public UnitDef def;

        [Tooltip("Container child holding every SpriteRenderer the unit is drawn from. Resting toggles " +
                 "this whole object, so hiding stays correct however many parts the art is built from.")]
        [SerializeField] private GameObject visualRoot;

        [Header("Bounce")]
        [Tooltip("After a bounce the unit never leaves closer than this to the wall's perpendicular: a " +
                 "head-on trajectory is bent this far to whichever side it already leaned. 0 = off. What " +
                 "keeps a unit from shuttling forever between two parallel fences.")]
        [SerializeField, Range(0f, 45f)] private float minBounceAngle = 10f;

        [Tooltip("Random turn added to a bounce, in degrees either way, so two units on the same line " +
                 "drift apart instead of tracing one path. 0 = off.")]
        [SerializeField, Range(0f, 30f)] private float bounceJitterDegrees = 3f;

        [Header("Autopilot")]
        [Tooltip("On: the unit goes on autopilot the moment it runs out of stamina and stays on it until a " +
                 "house takes it in. Off: only the tavern puts units on autopilot (its own checkbox).")]
        [SerializeField] private bool autopilotWhenTired = false;

        [Tooltip("A unit on autopilot looks for a house with a free slot within this distance (world units, " +
                 "to the house's root) at every bounce, and leaves toward it if the way is clear.")]
        [SerializeField, Min(0f)] private float autopilotRadius = 12f;

        [Tooltip("How far an autopilot bounce may turn off the physical reflection, in degrees either way. It " +
                 "never leaves into the wall or skimming along it, whatever this says.")]
        [SerializeField, Range(0f, 180f)] private float autopilotMaxTurnDegrees = 90f;

        [Header("Stuck")]
        [Tooltip("A unit that never gets further than this (world units) from where it stood at the start " +
                 "of a window is STUCK — wedged, sealed into a pocket or a pen — and SpawnSystem takes it " +
                 "home once it is tired. Sized so bouncing alone never trips it: a free unit crosses this " +
                 "disc in a fraction of a second.")]
        [SerializeField, Min(0f)] private float stuckRadius = 1f;

        [Tooltip("Length of one such window in seconds; the verdict lands between one and two windows " +
                 "after the unit stops getting anywhere. 0 = off.")]
        [SerializeField, Min(0f)] private float stuckWindow = 5f;

        // What the unit DOES right now — the id every profession read goes through: which sources pay
        // it (ResourceSourceDef.TryGetYield), the forge gate, the yield and speed modifiers. Derived
        // from `Profession`, never from the def: the def says what the unit was born as, and
        // population accounting (SpawnSystem) counts per def; this changes when a rack hands the unit
        // a tool. No profession at all (a def with none assigned) reads as Unassigned.
        public UnitType Type => Profession != null ? Profession.type : UnitType.Unassigned;

        // The profession the unit is working as this outing, look included (ProfessionView draws it).
        // Starts as the def's every time the unit comes out of the pool (OnEnable — the pool assigns
        // `def` before activating), a rack changes it through Equip, and Unequip puts it back when
        // the outing ends. A villager starts Unassigned and uses each source's yield for that type
        // until a rack gives it a profession.
        public ProfessionDef Profession { get; private set; }
        private ProfessionDef BornProfession => def != null ? def.profession : null;

        // The rack whose tool the unit is carrying, so the outing's end can hand it back. Null while
        // working as born. Compared with Unity's null on the way out: a rack sold mid-outing is a
        // destroyed component by then, and its tool simply goes with it (a new rack comes full).
        private ToolRack rack;

        // The building the unit is inside right now, so that leaving the game from there can give its place
        // back (LeaveBuilding) — the same two-way link as the rack's: the tavern or the mine that holds it
        // (EnterHold) or the house it rests in (EnterRest), never both. Null on the field: cleared when the
        // building lets the unit out (Resume).
        private HoldingBuilding holder;
        private Spawner shelter;

        // The cursor carrying the unit right now (PickUp), or flying it to where it comes down; null = nobody
        // is. Never together with a building: going into one ends it, like every other way on — back onto the
        // field, out of the game (LeaveHand).
        private CarrySystem carrier;
        private SortingGroup onTop;   // draws a carried unit over the island; made by its first pick-up

        // Autopilot: the unit finds its way home by itself. Two ways onto it, each enough on its own:
        //   - tired, with autopilotWhenTired on: from the moment stamina runs out until it is refilled;
        //   - drunk, if a building switched it on (EnterAutopilot — the tavern, for a tired guest it lets
        //     out drunk): for as long as the unit stays drunk. That switch, `autopilot`, is cleared on every
        //     way into a building and out of one (GoInside, Resume, OnEnable); being carried leaves it as it is.
        // On autopilot, every bounce looks for a house in sight and leaves toward it (see
        // OnCollisionEnter2D). No destination is kept — each bounce looks again from where the unit is — so
        // a knock from an animal, or a house that filled up meanwhile, only means the next bounce looks again.
        public bool IsOnAutopilot => (autopilotWhenTired && IsTired) || (autopilot && IsDrunk);
        private bool autopilot;

        // World-space radius of the unit's collider (used for spawn-clearance math).
        public float Radius => bodyCollider != null ? bodyCollider.bounds.extents.x : 0f;
        public IslandSystem Island => island;

        // Stamina: seconds of field work left. It ticks down in FixedUpdate the whole time the unit is
        // on the field, boosted or not — a boost makes the outing more productive, never longer — and
        // stands still while a building holds it (EnterHold) or the cursor carries it (PickUp). A unit with
        // stamina left is WORKING: it harvests and refuses every house (unless it is drunk — see IsDrunk). At
        // zero it is TIRED: it harvests nothing, moves at
        // def.tiredSpeedMultiplier of its speed, and the next house with a free slot takes it in. This
        // one flag is what CollisionTarget.HandleHit stops a unit at before the work path, and what a
        // house's door (Spawner.TryEnter) lets it in by. Only a house refills stamina (Launch); a tap
        // does so only if TapSystem says it does. Tired by default (stamina == 0) so a never-launched
        // unit isn't stuck.
        public bool IsTired => stamina <= 0f;
        private float stamina;

        // Drunk: a timed status a building puts on the unit (the tavern, on the way out — MakeDrunk). It
        // slows the unit by its own factor, multiplied with the tired one when both hold, and does
        // nothing else: the unit works, bounces and turns exactly as before, and stamina neither drains
        // faster nor refills. It wears off after the time it was given (simulation time, see
        // FixedUpdate); a house takes it off at once — resting is the house reset (EnterRest) — and so
        // does leaving the field for good (the pool, OnEnable). Where a drunk unit may go is each
        // building's own door rule (IEntrance): a house lets it in, a tavern turns it away.
        public bool IsDrunk => drunkTimer > 0f;
        private float drunkTimer;
        private float drunkSpeedMultiplier = 1f;

        // Whether the unit has stopped getting anywhere (see StuckWatch). A tired one cannot get home from
        // there, so SpawnSystem sweeps for this flag and sends a tired unit home. Ticked in FixedUpdate on
        // the field only; every way off the field (EnterRest, EnterHold, PickUp) and back onto it (Launch,
        // Resume) resets it, so a building never sees the verdict that brought the unit there.
        public bool IsStuck => stuckWatch.IsStuck;
        private StuckWatch stuckWatch;

        // Bounces since the unit last came out of a building (Resume, and so Launch, resets it). Read by
        // AimProbe, the autopilot diagnostics.
        private int bouncesSinceRelease;

        private Rigidbody2D rb;
        private Collider2D bodyCollider;
        private SpriteRenderer model;   // what ProfessionView draws the body on
        private float baseSpeed;

        // What the autopilot's eyes (BilliardAim) have to know to cast this unit's body the way the physics
        // moves it. Read from the collider's own fields, not its physics bounds, so they hold whether the
        // physics is on or not. BodyOffset: from the transform (the feet) to the body circle's centre.
        public Vector2 BodyOffset => bodyCollider != null
            ? (Vector2)(bodyCollider.transform.TransformPoint(bodyCollider.offset) - transform.position)
            : Vector2.zero;
        public float BodyRadius => bodyCollider is CircleCollider2D circle
            ? circle.radius * Mathf.Abs(circle.transform.lossyScale.x)
            : Radius;
        public int BodyLayer => bodyCollider != null ? bodyCollider.gameObject.layer : gameObject.layer;

        // The body itself and where its circle sits in the world, for whoever has to treat this unit as a
        // shape: a construction site letting it through its wall (Physics2D.IgnoreCollision) and telling
        // when it is out (ConstructionArea).
        public Collider2D Body => bodyCollider;
        public Vector2 BodyCenter => (Vector2)transform.position + BodyOffset;

        // The body as it is drawn, feet to head, in the world — the model alone, no tired icon, no shadow. For
        // whoever has to stay clear of the picture rather than the physics: the first run's pointer. A unit with
        // no model is the point it stands on.
        public Rect DrawnRect
        {
            get
            {
                if (model == null) return new Rect(transform.position, Vector2.zero);
                var bounds = model.bounds;
                return new Rect(bounds.min, bounds.size);
            }
        }

        // Where the unit is heading and how fast, world units per second — zero off the field. What a field it
        // crosses bends along (LeanView): a trigger never turns the unit, so on entry this is its path.
        public Vector2 Velocity => rb != null ? rb.linearVelocity : Vector2.zero;

        // For AimProbe, the autopilot diagnostics.
        public int BouncesSinceRelease => bouncesSinceRelease;
        public bool IsHeld => holder != null;

        // Out on the island, physics running — not resting in a house, not held in a tavern or a mine, not
        // carried by the cursor. The body is switched off exactly while one of them has the unit (LeaveField)
        // and back on the way out.
        public bool IsOnField => rb != null && rb.simulated;

        // The cursor has the unit: in sight, but off the field.
        public bool IsCarried => carrier != null;

        // Where the unit is, for whoever takes it off the island. While it rests that is its house: a unit
        // sent home never walked there, and its transform still stands where it vanished.
        public Vector2 Whereabouts => shelter != null
            ? (Vector2)shelter.transform.position
            : (Vector2)transform.position;

        private IslandSystem island;   // injected on spawn; kept for future island-aware behavior
        private RunStats stats;        // injected on spawn; applies the UnitSpeed modifier to def.speed
        private SpawnSystem spawns;    // injected on spawn; the houses it goes home to, and the sound system

        // Where this unit's sounds go: the scene wires the sound system once, on SpawnSystem. Null for a
        // unit nobody spawned (scene-placed) — it is then silent.
        private SoundSystem Sounds => spawns != null ? spawns.Sounds : null;

        // Decaying launch boost, ticked in FixedUpdate (physics-based acceleration).
        private float launchBoostTimer;
        private float launchTau;

        // The speed the unit moves at once no boost is decaying: its base speed, times the tired factor
        // while tired, times the drunk factor while drunk — both at once for a tired drunk. Every boost
        // settles back to THIS, and FixedUpdate holds the unit AT it (see there) — so the slowdowns, a
        // profession's speed, a perk, all are one number read in one place.
        private float TargetSpeed => baseSpeed
                                   * (IsTired ? TiredMultiplier : 1f)
                                   * (IsDrunk ? drunkSpeedMultiplier : 1f);
        private float TiredMultiplier => def != null ? def.tiredSpeedMultiplier : 1f;

        // How far the speed may drift from TargetSpeed before FixedUpdate writes it back — wide enough
        // that float noise from the solver never causes a write, far narrower than any real hit.
        private const float SpeedTolerance = 0.01f;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponentInChildren<Collider2D>(true);

            var view = GetComponentInChildren<ProfessionView>(true);
            if (view != null) model = view.GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            // Fresh out of the pool (or first activation): whatever the previous outing equipped is
            // gone with it — Despawn already returned the tool — so the unit starts as it was born.
            Profession = BornProfession;
            rack = null;
            holder = null;
            shelter = null;
            carrier = null;
            autopilot = false;
            baseSpeed = ResolveBaseSpeed();
            stuckWatch = default;   // a verdict from the previous outing must not survive the pool
            drunkTimer = 0f;        // nor a drink
            BirthHouse = null;      // nor a house: the next one tells it right after the spawn
        }

        private void Start()
        {
            if (visualRoot == null)
                Debug.LogError($"Unit on '{name}' has no visualRoot assigned.", this);
        }

        // Injected by SpawnSystem on spawn. Stored for future island-aware behavior.
        public void SetIsland(IslandSystem islandSystem) => island = islandSystem;

        // Injected by SpawnSystem on spawn. baseSpeed is re-resolved on each launch (which runs after
        // injection), so a speed bonus gained mid-run applies from the unit's next launch onward.
        public void SetStats(RunStats runStats) => stats = runStats;

        // The run's stat sheet, for what this unit carries that resolves its own numbers (an ability's
        // radius). Null for a unit nobody spawned — callers fall back to their base value.
        public RunStats Stats => stats;

        // Injected by SpawnSystem on spawn: where the autopilot finds the houses.
        public void SetSpawns(SpawnSystem spawnSystem) => spawns = spawnSystem;

        // The unit's own house: the one that spawned it, told by that house right after the spawn and never
        // changed while the unit lives, wherever it rests in between. Where the unit goes whenever it is
        // sent home (SpawnSystem.SendHome); sold, the house takes the unit out of the game with it
        // (SpawnSystem.RemoveResidents), so no unit outlives its house. The house keeps no slot for it in
        // return: its slots are open to any tired unit. Null for a unit nobody spawned.
        public Spawner BirthHouse { get; private set; }

        public void SetBirthHouse(Spawner house) => BirthHouse = house;

        // A sound this unit's action makes — an axe in a tree, a door. It stands for the unit's hit this
        // frame, so the plain bounce of the same contact stays silent (SoundSystem.PlayHit). Null = nothing.
        public void MakeSound(SoundDef sound)
        {
            var sounds = Sounds;
            if (sounds != null) sounds.PlayHit(sound, this);
        }

        // Base movement speed with the UnitSpeed modifier applied — keyed on the PROFESSION, so a
        // "lumberjacks walk faster" perk reaches a villager the moment it picks up an axe (Equip
        // re-resolves). Falls back to the raw def value when stats aren't injected yet (e.g. a
        // scene-placed unit, or before the first spawn injection).
        private float ResolveBaseSpeed()
        {
            if (def == null) return 0f;
            return stats != null ? stats.Apply(def.speed, StatId.UnitSpeed, Type) : def.speed;
        }

        // Full stamina for this unit: seconds of field work per outing, with the run modifier applied.
        // Same fallback rule as ResolveBaseSpeed. A perk that keeps units out longer is a POSITIVE
        // percent here — these are seconds, not a rate. Unscoped on purpose: this is resolved at
        // launch, before the unit has crossed any rack, so there is no profession to key on yet.
        private float ResolveMaxStamina()
        {
            if (def == null) return 0f;
            return stats != null
                ? stats.Apply(def.stamina, StatId.UnitStamina)
                : def.stamina;
        }

        // A rack hands the unit its tool: from here on it works as `profession` and owes the tool to
        // `rack`. Whether the unit may take one (it must be Unassigned) is the rack's call — this only
        // records the result. The base speed is cached at launch, so it is re-resolved here for the new
        // profession; FixedUpdate moves the unit to it on the next step.
        public void Equip(ProfessionDef profession, ToolRack rack)
        {
            this.rack = rack;
            Profession = profession;
            baseSpeed = ResolveBaseSpeed();
        }

        // The outing is over — the tool goes back on its rack and the unit is what it was born as.
        // Called on every way an outing ends (house rest, despawn) so a profession can never survive
        // into the next launch; a unit that never equipped anything is unaffected. `!= null` and not
        // `?.` on purpose: only the overloaded operator sees a destroyed rack as null. No speed work:
        // the callers stop the unit anyway, and the next launch re-resolves.
        public void Unequip()
        {
            if (rack != null) rack.ReturnTool(this);
            rack = null;
            Profession = BornProfession;
        }

        // Launch from a house in a direction, with full stamina — the house is what refills it. Otherwise
        // exactly a Resume: see there for the speed and the boost.
        public void Launch(Vector2 direction, float speedMultiplier = 1f, float boostDuration = 0f)
        {
            stamina = ResolveMaxStamina();
            Resume(direction, speedMultiplier, boostDuration);
        }

        // Back onto the field from whoever held the unit (EnterHold, PickUp) — with the stamina it went
        // in with, the profession and the tool it had: nothing here refills or resets, only a house does
        // (Launch). The caller has already put the unit where it steps out. It leaves at its speed *
        // speedMultiplier and a decaying braking force eases it back down over ~boostDuration seconds
        // (see FixedUpdate); 1 and 0 = it simply walks out. Direction is preserved through bounces.
        public void Resume(Vector2 direction, float speedMultiplier = 1f, float boostDuration = 0f)
        {
            holder = null;                          // out of the tavern, the mine or the house, whichever it was in
            shelter = null;
            LeaveHand();                            // or out of the cursor's hold
            autopilot = false;                      // a building putting it on autopilot says so after this
            bouncesSinceRelease = 0;
            stuckWatch.Reset(transform.position);   // we were put here — that jump is not travel
            ApplyLaunch(direction, speedMultiplier, boostDuration);
        }

        // Tap boost: accelerate along the current heading (random if nearly stopped), then let the
        // decaying brake in FixedUpdate ease the speed back to TargetSpeed over ~duration seconds.
        // Re-tapping mid-boost just re-launches, resetting the decay timer. Whether the tap also refills
        // stamina is the tap's business (TapSystem): off, the boost is speed only — a tired unit stays
        // tired, keeps its bars and just gets home faster; on, it is a full restart like a house launch.
        // AoE/radius is owned by TapSystem; this only takes the per-unit boost amount and how long it
        // lingers.
        public void Boost(float speedMultiplier, float duration, bool refreshStamina)
        {
            if (refreshStamina) stamina = ResolveMaxStamina();

            Vector2 dir = rb.linearVelocity.sqrMagnitude > 0.0001f
                ? rb.linearVelocity.normalized
                : Random.insideUnitCircle.normalized;
            ApplyLaunch(dir, speedMultiplier, duration);
        }

        // Vanish from wherever the unit is and rest at home, in its own house (SpawnSystem.SendHome says
        // which one when that is full). False — and nothing happens — when there is no free slot anywhere.
        // WHEN a unit goes home is the caller's business: a tap (TapSystem), stamina run out (OnBecameTired).
        public bool TryGoHome() => spawns != null && spawns.SendHome(this);

        // No more than `seconds` of field work left: the first run's guide shortens the outing it has just let
        // the player practise on, so the peep tires while the lesson is fresh (TutorialDirector). Never raises it.
        public void CapStamina(float seconds)
        {
            if (stamina > seconds) stamina = Mathf.Max(0f, seconds);
        }

        // Shared body of Resume (and so Launch) and Boost. Reads TargetSpeed AFTER the caller has settled
        // stamina, so a tired unit that is boosted or resumed without a refill leaves at its tired speed
        // times the multiplier and settles back to the tired speed — weaker all the way through, as it
        // should be.
        private void ApplyLaunch(Vector2 direction, float speedMultiplier, float boostDuration)
        {
            baseSpeed = ResolveBaseSpeed();

            // Coming back out of a building: re-enable physics and visuals (a no-op for a Boost on the
            // field). Toggling the whole visual root rather than one renderer's `enabled` also stops and
            // restarts the Animator that lives on it, so a running clip can never draw a hidden unit back
            // onto the screen. Stamina is already settled by the caller, so TiredView.OnEnable reads the
            // right state.
            rb.simulated = true;
            if (visualRoot != null) visualRoot.SetActive(true);

            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Random.insideUnitCircle.normalized;
            rb.linearVelocity = dir * TargetSpeed * Mathf.Max(1f, speedMultiplier);

            if (boostDuration > 0f && speedMultiplier > 1f)
            {
                launchBoostTimer = boostDuration;
                launchTau = boostDuration / 3f; // ~95% settled to TargetSpeed by boostDuration
            }
            else
            {
                launchBoostTimer = 0f;
            }
        }

        // Pull the unit inside a house to rest — the end of the outing. Resting is not working, so the
        // stamina is dropped — Launch refills it on the way out anyway; this only keeps IsTired truthful
        // while the unit is inside. Not through OnBecameTired: there is no velocity to touch. Going home
        // ends the outing, so the profession (and its tool) is given up here as well, and the house reset
        // sobers the unit up — a drunk one comes back out clean, at full stamina, Unassigned. The slot is
        // the house's own; the unit only remembers WHICH house, for LeaveBuilding.
        public void EnterRest(Spawner house)
        {
            shelter = house;
            stamina = 0f;
            drunkTimer = 0f;
            Unequip();
            GoInside();
        }

        // Put the Drunk status on (see IsDrunk): for `duration` seconds of simulation time the unit moves
        // at `speedMultiplier` of the speed it would otherwise have. A second call replaces the first —
        // nothing stacks. The numbers are the caller's (the tavern's tuning); the next FixedUpdate picks
        // the new speed up, with no rescale here.
        public void MakeDrunk(float duration, float speedMultiplier)
        {
            drunkTimer = duration;
            drunkSpeedMultiplier = speedMultiplier;
        }

        // Take the unit inside a building that keeps it AS IT IS — the tavern, the mine: not the end of the
        // outing, a stop in the middle of it. Stamina, profession and tool all stay; the stamina clock simply
        // stands still while the unit is off the field (FixedUpdate), and Resume brings it back out with
        // the same numbers. Whatever the building does to the unit is the building's own business; the
        // unit only remembers WHICH building, for LeaveBuilding.
        public void EnterHold(HoldingBuilding building)
        {
            holder = building;
            GoInside();
        }

        // Stamina a building takes from the unit it holds — the mine, for the work done inside: up to `seconds`
        // of it, never below zero. Returns what was really taken. Off the field, so running out changes nothing
        // yet: the building tells the unit once it has let it out (OnBecameTired).
        public float SpendStamina(float seconds)
        {
            float spent = Mathf.Min(Mathf.Max(0f, seconds), Mathf.Max(0f, stamina));
            stamina -= spent;
            return spent;
        }

        // The unit is leaving the game from inside a building (SpawnSystem.Despawn: its house sold, run
        // teardown): tell the building, so its place is free again and it never lets a pooled unit out.
        // `!= null`, not `?.`: a building torn down with the run is a destroyed component by then, and
        // there is nothing left to tell. Nothing to do for a unit on the field.
        public void LeaveBuilding()
        {
            if (holder != null) holder.Forget(this);
            if (shelter != null) shelter.Forget(this);
            holder = null;
            shelter = null;
        }

        // Switch the drunk's autopilot on (see IsOnAutopilot) — after Resume, which clears it. It lasts
        // while the unit is drunk, so a sober unit is put on it for nothing.
        public void EnterAutopilot() => autopilot = true;

        // The cursor takes the unit off the field (CarrySystem) and keeps it AS IT IS, the tavern's way: the
        // stamina clock stands still, the profession and the tool stay. Only it stays in sight, drawn on the
        // given sorting layer over everything standing on the island, and from here on the cursor moves it —
        // until PutDown, a door that takes it in, or the end of the game for it.
        public void PickUp(CarrySystem carrier, int sortingLayerId, int sortingOrder)
        {
            this.carrier = carrier;
            LeaveField();

            if (visualRoot == null) return;
            if (onTop == null) onTop = visualRoot.AddComponent<SortingGroup>();
            onTop.sortingLayerID = sortingLayerId;
            onTop.sortingOrder = sortingOrder;
            onTop.enabled = true;
        }

        // Back on the field where the cursor put it, heading `direction`; the two numbers are Resume's. The cursor
        // has only moved it, so the drunk's autopilot outlives the Resume.
        public void PutDown(Vector2 position, Vector2 direction, float speedMultiplier = 1f, float boostDuration = 0f)
        {
            bool wasOnAutopilot = autopilot;
            transform.position = position;
            Resume(direction, speedMultiplier, boostDuration);
            autopilot = wasOnAutopilot;
        }

        // Out of the cursor's hold, wherever to: the carrier is told, and the unit is drawn among the others
        // again. Nothing to do for a unit nobody carries.
        public void LeaveHand()
        {
            if (carrier == null) return;

            carrier.Forget(this);
            carrier = null;
            if (onTop != null) onTop.enabled = false;
        }

        // What every way off the field shares: stop and switch physics off. The boost is over, and the stuck
        // verdict goes too: a unit brought inside BECAUSE it was stuck must not read as stuck still, or the
        // next sweep would put it into a second slot.
        private void LeaveField()
        {
            launchBoostTimer = 0f;
            stuckWatch.Reset(transform.position);

            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }

        // What every way into a building shares: off the field, out of sight, the way home over — and no longer
        // the cursor's, if that is what brought it to the door.
        private void GoInside()
        {
            LeaveHand();
            LeaveField();
            autopilot = false;
            if (visualRoot != null) visualRoot.SetActive(false);
        }

        // Physics owns the unit's DIRECTION; its SPEED is ours. Bounciness 1 and no drag keep the
        // speed through a hit on anything static, but animals are moving kinematic bodies and a bounce
        // off one is taken in the animal's frame — head-on the unit comes away at its speed plus twice
        // the boar's, from behind at nearly nothing. So every step the magnitude is held at TargetSpeed
        // (or eased toward it while a boost decays), and a tired transition, a drink wearing on or off or
        // a new profession simply shows up here on the next step, with no rescale of its own anywhere else.
        private void FixedUpdate()
        {
            // The stamina clock runs whenever the unit is on the field, boosted or not — and only there.
            // Inside a building physics is off and the clock stands still: a resting unit sits at zero
            // anyway (EnterRest), a held one keeps what it went in with (EnterHold) — the whole
            // difference between a house and a tavern. So does a carried one (PickUp). A play rule can stop it
            // on the field too (IPlayRules.StaminaDrains): the first run's peep keeps working until the player
            // has learned to tap it.
            if (rb.simulated && stamina > 0f && (spawns == null || spawns.Rules.StaminaDrains))
            {
                stamina -= Time.fixedDeltaTime;
                if (stamina <= 0f) OnBecameTired();
            }

            // The drunk clock runs on simulation time, on the field or not — the doc's rule. Today it
            // makes no difference: the only building that takes a drunk unit in is a house, which sobers
            // it up on the spot. Wearing off needs nothing else: TargetSpeed stops reading the factor.
            if (drunkTimer > 0f) drunkTimer -= Time.fixedDeltaTime;

            // The stuck watch runs on the same clock, on the field only: a unit inside a building is off
            // the field, not stuck. Reads the transform, which the last simulation step has already synced.
            if (rb.simulated && stuckWindow > 0f)
                stuckWatch.Tick(transform.position, Time.fixedDeltaTime, stuckRadius, stuckWindow);

            // Inside a building or carried: physics is off, nothing to hold. Any other unit at a standstill is
            // WEDGED — a boar pinned it to a wall and the solver killed both components — and would sit
            // there forever, since nothing else ever writes its velocity. Kick it out in a random
            // direction; the boost is over either way.
            Vector2 velocity = rb.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 0.0001f)
            {
                launchBoostTimer = 0f;
                if (rb.simulated && TargetSpeed > 0f)
                    rb.linearVelocity = Random.insideUnitCircle.normalized * TargetSpeed;
                return;
            }

            // TargetSpeed is re-read every step, so a unit that tires mid-boost simply eases down to
            // its tired speed instead of its working one.
            float target = TargetSpeed;

            if (launchBoostTimer > 0f)
            {
                launchBoostTimer -= Time.fixedDeltaTime;
                if (launchBoostTimer > 0f)
                {
                    float factor = 1f - Mathf.Exp(-Time.fixedDeltaTime / launchTau);
                    target = Mathf.Lerp(speed, target, factor);
                }
            }

            // Write back only when something actually moved the speed — a hit on a moving body, a
            // transition, the decay — never for solver noise; the velocity set is the costly half.
            if (Mathf.Abs(speed - target) > SpeedTolerance)
                rb.linearVelocity = velocity * (target / speed);
        }

        // A bounce just happened (physics has already reflected the velocity; this runs after the
        // step). Perfect reflection keeps a head-on trajectory head-on, so a unit that once comes off a
        // corner or a double contact travelling perpendicular to two parallel fences shuttles between
        // them forever. Two corrections to the DIRECTION only — FixedUpdate keeps the speed:
        //   - never leave closer than minBounceAngle to the surface normal: a near-perpendicular exit
        //     is bent out to that angle on the side it already leaned (a coin toss if it is dead on),
        //     which walks the unit along the corridor and out in a couple of crossings;
        //   - a small random turn on top, so units never settle into one shared groove.
        // A unit on autopilot leaves toward a house in sight instead, if there is one; that leg is aimed,
        // and neither correction touches it.
        // Triggers (racks, fields, the market passage) are not bounces and never get here.
        private void OnCollisionEnter2D(Collision2D collision)
        {
            bouncesSinceRelease++;

            Vector2 velocity = rb.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 0.0001f) return;   // wedged — FixedUpdate's kick handles it

            Vector2 dir = velocity / speed;

            // Offered, not played: the sound system drops it if this contact turns out to have done
            // something with a sound of its own — an axe in a tree, a door (SoundSystem.Bounce).
            var sounds = Sounds;
            if (sounds != null) sounds.Bounce(this, collision.collider);

            if (IsOnAutopilot && TryAutopilot(collision, dir, out Vector2 home))
            {
                rb.linearVelocity = home * speed;
                return;
            }

            if (minBounceAngle > 0f && collision.contactCount > 0)
            {
                // Oriented along the way OUT: whichever way Unity reports it, the normal a bounce
                // leaves along is the one the unit is now moving away from the surface with.
                Vector2 normal = collision.GetContact(0).normal;
                if (Vector2.Dot(normal, dir) < 0f) normal = -normal;

                dir = BendAwayFromNormal(dir, normal, minBounceAngle, Random.value < 0.5f ? -1f : 1f);
            }

            if (bounceJitterDegrees > 0f)
                dir = Rotate(dir, Random.Range(-bounceJitterDegrees, bounceJitterDegrees));

            rb.linearVelocity = dir * speed;
        }

        // One autopilot bounce: the way to a house in sight from where the unit bounces, turned no more
        // than autopilotMaxTurnDegrees off `reflected` (BilliardAim); false = a plain bounce. Nothing to aim
        // if what it hit has just taken it in (physics off already).
        private bool TryAutopilot(Collision2D collision, Vector2 reflected, out Vector2 dir)
        {
            dir = reflected;
            if (spawns == null || !rb.simulated || collision.contactCount == 0) return false;

            // Out of the wall, toward the body: the contact lies on the body circle's rim, so this holds even
            // for a slide, where the velocity says nothing about which side is out.
            var contact = collision.GetContact(0);
            Vector2 bodyAt = rb.position + BodyOffset;
            Vector2 normal = contact.normal;
            if (Vector2.Dot(normal, bodyAt - contact.point) < 0f) normal = -normal;

            AimProbe.Begin();
            bool found = BilliardAim.TrySteer(this, spawns, autopilotRadius, bodyAt, normal, reflected,
                                              autopilotMaxTurnDegrees, out dir);
            AimProbe.Steered(this, found);
            return found;
        }

        // The bounce rule itself: a direction leaving closer than minAngle to the surface normal is bent
        // out to minAngle on the side it already leaned; exactly on the normal, `tieSide` (±1) picks the
        // side. `outwardNormal` must point the way the unit is leaving.
        public static Vector2 BendAwayFromNormal(Vector2 dir, Vector2 outwardNormal, float minAngle, float tieSide)
        {
            if (minAngle <= 0f) return dir;

            float angle = Vector2.SignedAngle(outwardNormal, dir);
            if (Mathf.Abs(angle) >= minAngle) return dir;

            float side = angle != 0f ? Mathf.Sign(angle) : tieSide;
            return Rotate(outwardNormal, side * minAngle);
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(r), sin = Mathf.Sin(r);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }

        // The one working → tired transition — from the clock, and from a building that used the last of the
        // stamina up while it held the unit and has just put it back on the field (Mine). Nothing to do with
        // the velocity here: the next FixedUpdate reads the new TargetSpeed and eases or snaps to it. Direction
        // is kept — the unit sags, it doesn't turn. The grumble is a sound of its own, not a hit's: it claims
        // no bounce.
        // In a run whose tired go home (SpawnSystem.TiredGoHome) the unit vanishes to its house here instead, and
        // the puff and the house's door are its sounds: no grumble. Every slot taken: it is tired like any other.
        public void OnBecameTired()
        {
            stamina = 0f;

            if (spawns != null && spawns.TiredGoHome && TryGoHome()) return;

            var sounds = Sounds;
            if (sounds != null && def != null) sounds.Play(def.tiredSound);
        }
    }
}
