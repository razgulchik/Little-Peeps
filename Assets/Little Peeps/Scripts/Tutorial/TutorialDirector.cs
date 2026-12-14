using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The first run's guide. The first run is a real run, directed: the player is led through it one step at
    // a time (TutorialSteps.cs), and for a while the game plays by other rules — this class IS those rules
    // (IPlayRules), and what the UI reads to guide the player (ITutorialGuide). Nothing in the game asks for
    // it by name: the systems ask the rules, the UI reads the guide.
    //
    // Which step the run is on is the run's own number (RunContext.tutorialStep), saved with it, so the rules
    // always answer for the run as it stands — the run under the main menu included. The steps themselves are
    // live objects built from that number when the run is first ticked (Bind): a continued run starts its step
    // over, message and all, and a step whose work is already done is passed at once.
    //
    // Built once by GameBootstrap and ticked by GameplayContainerState through every screen of the game. Its
    // messages over normal play are TutorialWindowState, opened by the container like any screen; over the
    // screens that already wait on the player (the offering's question, the meta screen) it shows them itself.
    //
    // The profile keeps two flags (MetaContext): seen — the first message has been shown, so it offers Skip —
    // and done — the guide was finished or skipped, so the next fresh run is an ordinary one.
    public sealed class TutorialDirector : IPlayRules, ITutorialGuide
    {
        // In the order they come. The numbers are saved (RunContext.tutorialStep): append, never reorder.
        public enum Step
        {
            TapPeeps,       // 1a: tap the peep; it does not tire meanwhile
            TiredHome,      // 1b: the first tired peep, sent home by a tap
            BuildWheat,     // 2:  wheat, on the marked cell
            CollectFood,    // 2:  the field's harvest and the bamboo's price
            BuildBamboo,    // 2:  bamboo, on the marked cell
            Offering1,      // 3:  the gods start counting; the first offering
            Perk,           // 4:  the blessing for it, set
            SaveForExpand,  // 5:  save for the age, nothing built; the Forest
            PayOffering2,   // 5:  the second offering
            FreePlay,       // 6:  on their own, until an offering they cannot pay
            Wrath,          // 7:  face the wrath
            Wisdom,         // 7:  the wisdoms (the run is over; this is the meta screen)
        }

        internal readonly TutorialDef Def;
        internal readonly PrestigeSystem Prestige;
        internal readonly SpawnSystem Spawns;
        internal readonly ResourceSystem Resources;
        internal readonly OfferingSystem Offerings;
        internal readonly AgeSystem Ages;
        private readonly RunManager runs;
        private readonly IslandSystem island;
        private readonly TutorialWindowUI window;

        // The screen the game shows (UIModeChangedEvent) — several steps wait on one.
        internal UIMode Mode { get; private set; } = UIModeChangedEvent.BootMode;

        // The run the live step belongs to: a new run, or the same one continued, is bound afresh.
        private RunContext bound;
        private TutorialStep step;

        // The house the peep is aimed from and the heading (TryLaunchDirection), worked out once per run.
        private readonly List<Vector2> exits = new();
        private bool aimTried;
        private bool aimed;
        private Vector2Int houseCell;
        private Vector2 houseCentre;
        private Vector2 launchHeading;

        // The cells the wheat and the bamboo must go on (AllowsCell), chosen as their steps begin.
        private Vector2Int? wheatCell;
        private Vector2Int? bambooCell;

        // A message waiting to be shown, and the one on screen.
        private string pendingText;
        private bool pendingSkip;
        private bool pendingOverlay;
        public float PendingFreezeSeconds { get; private set; }
        public bool WindowOpen { get; private set; }

        public TutorialDirector(TutorialDef def, RunManager runs, PrestigeSystem prestige, SpawnSystem spawns,
                                ResourceSystem resources, OfferingSystem offerings, AgeSystem ages,
                                IslandSystem island, TutorialWindowUI window)
        {
            Def = def;
            this.runs = runs;
            Prestige = prestige;
            Spawns = spawns;
            Resources = resources;
            Offerings = offerings;
            Ages = ages;
            this.island = island;
            this.window = window;

            // For the whole session: the bus is cleared before every play (EventBus.ClearAll).
            EventBus<UIModeChangedEvent>.Subscribe(e => Mode = e.Mode);
            EventBus<PeepsTappedEvent>.Subscribe(OnTapped);
            EventBus<HarvestedEvent>.Subscribe(OnHarvested);
        }

        // Whether the profile still owes the guide — RunManager builds the next fresh run as the guide's while it
        // does (RunManager.UseTutorialStart).
        public bool IsDue => Def != null && Def.startConfig != null && Prestige != null && !Prestige.TutorialDone;

        internal RunContext Run => runs != null ? runs.CurrentRun : null;

        // The step the run is on, read off the run itself; null for a run nobody guides.
        private Step? Current
        {
            get
            {
                var run = Run;
                if (Def == null || run == null || run.tutorialStep < 0) return null;
                return run.tutorialStep <= (int)Step.Wisdom ? (Step)run.tutorialStep : null;
            }
        }

        private bool Guiding(Step s) => Current == s;
        private bool Before(Step s) => Current is Step c && c < s;
        private bool AtOrAfter(Step s) => Current is Step c && c >= s;
        private bool Between(Step from, Step to) => Current is Step c && c >= from && c <= to;

        // --- The run, step by step -----------------------------------------------------------------------

        public void Tick()
        {
            var run = Run;
            if (run != bound) Bind(run);
            if (step == null) return;

            // Over another screen than normal play a waiting message speaks for itself, if it is meant to.
            if (pendingText != null && pendingOverlay) OpenOverlay();
            if (WindowBusy) return;

            step.Tick(this, Time.deltaTime);
            if (WindowBusy) return;   // the step has just asked for a message

            // A step can be over the moment it begins (its work already done, on a continued run): walk on
            // until one is not.
            while (step != null && !WindowBusy && step.IsDone(this)) Advance();
        }

        private bool WindowBusy => WindowOpen || pendingText != null;

        // A run is guided from its own step, from the start of that step.
        private void Bind(RunContext run)
        {
            bound = run;
            step = null;
            aimTried = aimed = false;
            wheatCell = bambooCell = null;
            DropWindow();
            Unhurry(instant: true);

            if (Current is Step s) Enter(s);
            EventBus<PlayRulesChangedEvent>.Publish(new PlayRulesChangedEvent());
        }

        private void Enter(Step s)
        {
            Run.tutorialStep = (int)s;
            step = TutorialStep.Create(s);
            step.Enter(this);
        }

        private void Advance()
        {
            step.Exit(this);
            Unhurry(instant: false);

            var next = step.Next(this);
            step = null;
            Enter(next);
            EventBus<PlayRulesChangedEvent>.Publish(new PlayRulesChangedEvent());
        }

        // Skip, from the first message: the run goes on as an ordinary one, and no fresh run is guided again.
        private void Skip()
        {
            var run = Run;
            if (run != null) run.tutorialStep = RunContext.NoTutorial;
            step = null;
            if (Prestige != null) Prestige.MarkTutorialDone();
            Unhurry(instant: false);
            EventBus<PlayRulesChangedEvent>.Publish(new PlayRulesChangedEvent());
        }

        internal void MarkDone()
        {
            if (Prestige != null) Prestige.MarkTutorialDone();
        }

        // --- Messages ----------------------------------------------------------------------------------------

        // A message for the next time normal play is on screen (TutorialWindowState), the game frozen under it
        // over `freezeSeconds`. `offerSkip` puts Skip beside OK.
        internal void Ask(string text, bool offerSkip = false, float freezeSeconds = 0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            pendingText = text;
            pendingSkip = offerSkip;
            pendingOverlay = false;
            PendingFreezeSeconds = freezeSeconds;
        }

        // A message over the screen the game is showing now — one that already waits on the player, frozen.
        internal void AskOver(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            pendingText = text;
            pendingSkip = false;
            pendingOverlay = true;
            PendingFreezeSeconds = 0f;
        }

        // For the container: a message waits for normal play.
        public bool HasPendingWindow => step != null && pendingText != null && !pendingOverlay;

        // TutorialWindowState, on its way in: the waiting message goes up, and `onClosed` is called when it is
        // answered — after the guide has acted on the answer. False when there is no window to show it in: the
        // message is dropped and the step goes on, never stuck behind a window that cannot appear.
        public bool OpenPendingWindow(System.Action onClosed)
        {
            if (!HasPendingWindow) return false;

            string text = pendingText;
            bool skip = pendingSkip;
            pendingText = null;

            if (window == null || !window.Show(text, skip, () => Answered(onClosed), () => Skipped(onClosed)))
                return false;

            WindowOpen = true;
            if (Prestige != null) Prestige.MarkTutorialSeen();
            return true;
        }

        // TutorialWindowState, on its way out, whichever way: nothing of the message stays up.
        public void CloseWindow()
        {
            if (!WindowOpen) return;
            WindowOpen = false;
            if (window != null) window.Hide();
        }

        private void OpenOverlay()
        {
            string text = pendingText;
            pendingText = null;
            if (window == null || !window.Show(text, false, () => Answered(null), null)) return;

            WindowOpen = true;
            if (Prestige != null) Prestige.MarkTutorialSeen();
        }

        private void Answered(System.Action then)
        {
            CloseWindow();
            if (step != null) step.OnMessageRead(this);
            then?.Invoke();
        }

        private void Skipped(System.Action then)
        {
            CloseWindow();
            Skip();
            then?.Invoke();
        }

        private void DropWindow()
        {
            pendingText = null;
            CloseWindow();
        }

        // --- Hurrying a stretch that drags --------------------------------------------------------------------

        private bool hurried;

        internal void Hurry()
        {
            if (hurried || Def == null) return;
            hurried = true;
            GameTime.SetPace(Def.hurryPace, Def.hurryRamp);
        }

        private void Unhurry(bool instant)
        {
            if (!hurried && Mathf.Approximately(GameTime.Pace, 1f)) return;
            hurried = false;
            GameTime.SetPace(1f, instant || Def == null ? 0f : Def.hurryRamp);
        }

        // --- What the steps look at ----------------------------------------------------------------------------

        private void OnTapped(PeepsTappedEvent e)
        {
            if (step != null && !WindowBusy) step.OnTapped(this, e);
        }

        // The wheat field gave a harvest — told to the step that is on now, which counts from its own start.
        private void OnHarvested(HarvestedEvent e)
        {
            if (step != null && Def != null && e.Source != null && e.Source == Def.wheatSource)
                step.OnFieldHarvested(this);
        }

        // A peep out on the field, the first found; a tired one if `tired`. Null when there is none.
        internal Unit PeepOnField(bool tired = false)
        {
            if (Spawns == null) return null;
            foreach (var unit in Spawns.ActiveUnits)
                if (unit != null && unit.IsOnField && !unit.IsCarried && (!tired || unit.IsTired)) return unit;
            return null;
        }

        internal float Held(ResourceType type) => Resources != null ? Resources.GetResource(type) : 0f;

        // The price of `def`'s next one in `type`, 0 when it asks for none.
        internal float PriceOf(StructureDef def, ResourceType type)
        {
            if (def == null || def.cost == null) return 0f;
            int standing = Run != null ? Run.CountOf(def) : 0;
            for (int i = 0; i < def.cost.Count; i++)
                if (def.cost[i] != null && def.cost[i].resourceType == type) return def.CostAt(i, standing);
            return 0f;
        }

        internal int CountOf(StructureDef def) => def != null && Run != null ? Run.CountOf(def) : 0;

        // "Food 2/3, Wood 4/4" for the offering asked now.
        internal string QuotaText() =>
            Offerings != null ? TutorialLayout.Amounts(Offerings.Quota, Held) : string.Empty;

        // The same for the next age's price.
        internal string AgePriceText()
        {
            var next = Ages != null ? Ages.NextAge : null;
            return next != null ? TutorialLayout.Amounts(next.resourceCost, Held) : string.Empty;
        }

        // --- The island: where the peep is aimed, where the fields go -----------------------------------------

        // The first house, its open sides, and the one with most of the features ahead (TutorialDef.launchAlong).
        private void Aim()
        {
            if (aimTried) return;
            aimTried = true;

            var run = Run;
            var grid = island != null ? island.Grid : null;
            var houseDef = Def != null && Def.startConfig != null ? Def.startConfig.house : null;
            if (run == null || grid == null || houseDef == null) return;

            StructureInstance house = null;
            var targets = new List<Vector2>();
            foreach (var instance in run.structures.Values)
            {
                if (instance?.Def == null) continue;
                if (instance.Def == houseDef && house == null) house = instance;
                if (Def.launchAlong.Contains(instance.Def))
                    targets.Add(grid.OriginToWorldCenter(instance.Cell, instance.Def.size));
            }
            if (house == null) return;

            StructureExits.CollectAllowedDirections(grid, house.Cell, houseDef.Footprint, houseDef.border, exits);
            houseCentre = grid.OriginToWorldCenter(house.Cell, houseDef.size);
            int best = TutorialLayout.BestDirection(exits, houseCentre, targets,
                                                    Def.launchReach * grid.CellSize, Def.launchCorridor * grid.CellSize);
            if (best < 0) return;

            aimed = true;
            houseCell = house.Cell;
            launchHeading = exits[best];
        }

        // The first cell on the house's line that takes `def`; failing that, the free cell nearest the house.
        // Null when the island has none at all — the step then lets it go anywhere.
        internal Vector2Int? ChooseCell(StructureDef def)
        {
            Aim();
            var grid = island != null ? island.Grid : null;
            if (!aimed || grid == null || def == null) return null;

            float reach = Def.launchReach * grid.CellSize;
            foreach (var cell in TutorialLayout.CellsAlong(grid, houseCentre, launchHeading, 0f, reach))
                if (grid.CanPlace(cell, def)) return cell;

            Vector2Int? nearest = null;
            float best = float.PositiveInfinity;
            foreach (var cell in grid.Cells.Keys)
            {
                if (!grid.CanPlace(cell, def)) continue;
                float d = (grid.OriginToWorldCenter(cell, def.size) - houseCentre).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = cell;
                }
            }
            return nearest;
        }

        internal Vector2Int? WheatCell { get => wheatCell; set => wheatCell = value; }
        internal Vector2Int? BambooCell { get => bambooCell; set => bambooCell = value; }

        internal TutorialPointer BuildPointer(StructureDef def, Vector2Int? cell)
        {
            var grid = island != null ? island.Grid : null;
            return new TutorialPointer
            {
                Kind = PointerKind.Build,
                Structure = def,
                HasCell = cell.HasValue && grid != null,
                World = cell.HasValue && grid != null ? grid.OriginToWorldCenter(cell.Value, def.size) : Vector2.zero,
            };
        }

        // --- IPlayRules ------------------------------------------------------------------------------------------

        // The peep does not tire until it has been tapped enough (step 1a).
        public bool StaminaDrains => !Guiding(Step.TapPeeps);

        // The first tired peep waits on the field for the tap the step teaches (step 1b): the house's door stays
        // shut to it, and stuck, it is not sent home either.
        public bool TiredWalkIn => !Guiding(Step.TiredHome);

        // The first house aims its peep along the features while the player is led; on their own, it is theirs.
        public bool TryLaunchDirection(Vector2Int origin, out Vector2 direction)
        {
            direction = Vector2.zero;
            if (!Before(Step.FreePlay)) return false;

            Aim();
            if (!aimed || origin != houseCell) return false;

            direction = launchHeading;
            return true;
        }

        // The build panel hands out one card at a time early on, all of them around the first offering, none
        // while saving for the expansion — and all of them again once the island has grown, for its new ground.
        public bool IsBuildable(StructureDef def)
        {
            if (Current is not Step s) return true;
            return s switch
            {
                Step.BuildWheat => def == Def.wheat,
                Step.BuildBamboo => def == Def.bamboo,
                Step.Offering1 or Step.Perk => true,
                _ => s >= Step.PayOffering2,
            };
        }

        public bool AllowsCell(StructureDef def, Vector2Int origin)
        {
            if (Guiding(Step.BuildWheat) && def == Def.wheat && wheatCell.HasValue) return origin == wheatCell.Value;
            if (Guiding(Step.BuildBamboo) && def == Def.bamboo && bambooCell.HasValue) return origin == bambooCell.Value;
            return true;
        }

        public bool CanSell => Current == null || AtOrAfter(Step.FreePlay);

        // The gods start counting once the fields are built.
        public bool OfferingClockRuns => Current == null || AtOrAfter(Step.Offering1);

        // The first two offerings wait at their end for the stock, and the second one for the expansion as well.
        public bool OfferingMayEnd(bool canOffer)
        {
            if (Current is not Step s) return true;
            return s switch
            {
                Step.Offering1 or Step.PayOffering2 => canOffer,
                Step.SaveForExpand => false,
                _ => true,
            };
        }

        public bool CanAdvanceAge => Current == null || AtOrAfter(Step.SaveForExpand);

        // The pick after the first offering is set. It opens in the same frame the offering is paid, a tick
        // before this guide steps on to Perk, so the offering's own step counts as well.
        public IReadOnlyList<PerkDef> FixedPerkOffer =>
            Between(Step.Offering1, Step.Perk) && Def.perkOffer.Count > 0 ? Def.perkOffer : null;

        public bool IsPerkPickable(PerkDef perk) =>
            !Between(Step.Offering1, Step.Perk) || Def.perkTarget == null || perk == Def.perkTarget;

        public bool IsZonePickable(ZoneOffer offer) =>
            !Guiding(Step.SaveForExpand) || Def.zone == null || (offer != null && offer.Biome == Def.zone);

        // Never false with the stock short: the question must keep an answer.
        public bool CanFaceWrath(bool canOffer) => !canOffer || Current == null || AtOrAfter(Step.FreePlay);

        // The meta screen: the wisdoms in their order, then the screen is the player's.
        public bool IsUpgradePickable(GlobalUpgradeDef def)
        {
            var target = WisdomTarget();
            return target == null || def == target;
        }

        public bool CanReturnUpgrade(GlobalUpgradeDef def) =>
            WisdomTarget() == null || !Def.wisdoms.Contains(def);

        public bool CanStartNextIsland => WisdomTarget() == null;

        // The wisdom the player is led to now: the first of the list not taken yet. Null when nobody is led — not
        // on that step, all taken, or the next one cannot be paid for (then the screen is simply theirs).
        internal GlobalUpgradeDef WisdomTarget()
        {
            if (!Guiding(Step.Wisdom) || Prestige == null) return null;
            foreach (var def in Def.wisdoms)
            {
                if (def == null || Prestige.IsTaken(def)) continue;
                return Prestige.CanTake(def) ? def : null;
            }
            return null;
        }

        // The HUD a part at a time: the build panel with the fields (hidden while saving for the expansion, back
        // once it is bought), the offering's bar
        // with the offering, the perks with the first blessing, the age with the expansion, selling last.
        public bool IsHudShown(HudPart part)
        {
            if (Current is not Step s) return true;
            return part switch
            {
                HudPart.BuildPanel => s is Step.BuildWheat or Step.BuildBamboo or Step.Offering1 or Step.Perk
                                      || s >= Step.PayOffering2,
                HudPart.Sell => s >= Step.FreePlay,
                HudPart.OfferingBar => s >= Step.Offering1,
                HudPart.AgePanel => s >= Step.SaveForExpand,
                HudPart.PerkPanel => s >= Step.Perk,
                _ => true,
            };
        }

        // --- ITutorialGuide ----------------------------------------------------------------------------------------

        public string Goal => step != null && !WindowBusy ? step.Goal(this) : null;
        public string StepLabel => step != null ? step.Label(this) : null;
        public string Hint => step != null && !WindowBusy ? step.Hint(this) : null;
        public TutorialPointer Pointer => step != null && !WindowBusy ? step.Pointer(this) : TutorialPointer.None;
    }
}
