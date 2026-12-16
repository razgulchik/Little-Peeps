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
        // In the order they come. The numbers are saved (RunContext.tutorialStep): append, never reorder. 4 was a
        // step of its own for the bamboo: no step now, and a run left on it goes on unguided (Current).
        public enum Step
        {
            TapPeeps = 0,       // 1a: tap the peep; it does not tire meanwhile. The island is bare
            TiredHome = 1,      // 1b: the first tired peep, sent home by a tap
            Gather = 2,         // 2:  the resource bar, the bushes and birches; the price of all the plots
            BuildFields = 3,    // 2:  wheat and bamboo on the plots, the peep at home meanwhile
            Offering1 = 5,      // 3:  the gods start counting; the first offering
            Perk = 6,           // 4:  the blessing for it, set
            SaveForExpand = 7,  // 5:  save for the age, more fields to get there sooner; the Forest
            PayOffering2 = 8,   // 5:  the second offering
            FreePlay = 9,       // 6:  on their own, until an offering they cannot pay
            Wrath = 10,         // 7:  face the wrath
            Wisdom = 11,        // 7:  the wisdoms (the run is over; this is the meta screen)
        }

        internal readonly TutorialDef Def;
        internal readonly PrestigeSystem Prestige;
        internal readonly SpawnSystem Spawns;
        internal readonly ResourceSystem Resources;
        internal readonly OfferingSystem Offerings;
        internal readonly AgeSystem Ages;
        internal readonly TutorialPlots Plots;
        private readonly RunManager runs;
        private readonly IslandSystem island;
        private readonly TutorialWindowUI window;
        private readonly IslandRisePlayer rise;          // grows the bushes and birches; null = they just appear
        private readonly ZonePreviewOverlay overlay;     // draws the plots; null = only the pointer shows them
        private readonly System.Func<ResourceType, float> held;

        // The screen the game shows (UIModeChangedEvent) — several steps wait on one.
        internal UIMode Mode { get; private set; } = UIModeChangedEvent.BootMode;

        // The run the live step belongs to: a new run, or the same one continued, is bound afresh.
        private RunContext bound;
        private TutorialStep step;

        // The house the peep is aimed from and its headings, one by one (TryLaunchDirection): worked out once per
        // run, at its first launch.
        private readonly List<Vector2> headings = new();
        private bool aimTried;
        private Vector2Int houseCell;
        private int launches;

        // What grows on the start island, kept switched off until the gathering step (HideNature, GrowNature).
        private enum Nature { Standing, Hidden, Growing }
        private readonly List<StructureInstance> hiddenNature = new();
        private Nature nature;

        private bool plotsMarked;
        private int plotsSeen;   // TutorialPlots.Version the plots were last looked at

        // A message waiting to be shown, and the one on screen.
        private string pendingText;
        private bool pendingSkip;
        private bool pendingOverlay;
        public float PendingFreezeSeconds { get; private set; }
        public bool WindowOpen { get; private set; }

        public TutorialDirector(TutorialDef def, RunManager runs, PrestigeSystem prestige, SpawnSystem spawns,
                                ResourceSystem resources, OfferingSystem offerings, AgeSystem ages,
                                IslandSystem island, TutorialWindowUI window, IslandRisePlayer rise,
                                ZonePreviewOverlay overlay)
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
            this.rise = rise;
            this.overlay = overlay;
            held = Held;
            Plots = ReadPlots();

            // For the whole session: the bus is cleared before every play (EventBus.ClearAll). The first run
            // starts after this, so its RunStartedEvent is heard too.
            EventBus<UIModeChangedEvent>.Subscribe(OnModeChanged);
            EventBus<PeepsTappedEvent>.Subscribe(OnTapped);
            EventBus<RunStartedEvent>.Subscribe(OnRunStarted);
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
                if (Def == null || run == null) return null;
                return System.Enum.IsDefined(typeof(Step), run.tutorialStep) ? (Step)run.tutorialStep : null;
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
            LookAtPlots();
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

        // A run has just been built, fresh or from a save — this is the same frame. The guide itself picks it up
        // when it is first ticked (Bind); this is what cannot wait till then: its first launch and its first frame
        // on screen may come under the main menu.
        private void OnRunStarted(RunStartedEvent e)
        {
            aimTried = false;
            headings.Clear();
            launches = 0;
            Plots.Forget();
            HideNature();
        }

        // A run is guided from its own step, from the start of that step.
        private void Bind(RunContext run)
        {
            bound = run;
            step = null;
            DropWindow();
            Unhurry(instant: true);
            LookAtPlots();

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
            GrowNature();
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

        // A peep out on the field, the first found; a tired one if `tired`. Null when there is none.
        internal Unit PeepOnField(bool tired = false)
        {
            if (Spawns == null) return null;
            foreach (var unit in Spawns.ActiveUnits)
                if (unit != null && unit.IsOnField && !unit.IsCarried && (!tired || unit.IsTired)) return unit;
            return null;
        }

        internal float Held(ResourceType type) => Resources != null ? Resources.GetResource(type) : 0f;

        // Everybody out on the field rests at home from now on: the gathering is over.
        internal void SendPeepsHome()
        {
            if (Spawns == null) return;
            foreach (var unit in Spawns.ActiveUnits)   // going home keeps a unit active: the list stays as it is
                if (unit != null && unit.IsOnField) unit.TryGoHome();
        }

        // "Food 2/3, Wood 4/4" for the offering asked now.
        internal string QuotaText() =>
            Offerings != null ? TutorialLayout.Amounts(Offerings.Quota, held) : string.Empty;

        // The same for the next age's price.
        internal string AgePriceText()
        {
            var next = Ages != null ? Ages.NextAge : null;
            return next != null ? TutorialLayout.Amounts(next.resourceCost, held) : string.Empty;
        }

        // The same for the plots still to be built on, and whether the stock covers them all.
        internal string PlotsPriceText() => TutorialLayout.Amounts(Plots.Price, held);
        internal bool PlotsCovered => TutorialLayout.Covers(Plots.Price, held);

        // Whether any wheat or bamboo is still a construction site.
        internal bool FieldsUnderConstruction
        {
            get
            {
                var run = Run;
                if (run == null) return false;
                foreach (var instance in run.structures.Values)
                    if (instance != null && instance.UnderConstruction && IsField(instance.Def)) return true;
                return false;
            }
        }

        // --- The bushes and birches, kept for the gathering step ------------------------------------------------

        // A run whose first lessons are still ahead starts on a bare island, so there is nothing to pile up while
        // the peep cannot tire: all that grows on it is there, in its place, and switched off. In the same frame
        // it was placed, before it was ever drawn — the way an age's zone waits for its rise. Asked at every run's
        // start; a run further on keeps what it has.
        private void HideNature()
        {
            hiddenNature.Clear();
            nature = Nature.Standing;
            if (!Before(Step.Gather)) return;

            var sections = island != null && island.Generator != null ? island.Generator.Sections : null;
            var content = sections != null && sections.Count > 0 ? sections[0].Content : null;
            if (content == null) return;

            foreach (var cell in content.Natural())
                if (Run.structures.TryGetValue(cell, out var instance) && instance?.RuntimeObject != null)
                {
                    instance.RuntimeObject.gameObject.SetActive(false);
                    hiddenNature.Add(instance);
                }
            if (hiddenNature.Count > 0) nature = Nature.Hidden;
        }

        internal bool NatureStands => nature == Nature.Standing;

        // Up it all comes, as a new zone's bushes and trees do. Nothing when it is up, or on its way.
        internal void GrowNature()
        {
            if (nature != Nature.Hidden) return;

            var run = Run;
            var content = new List<StructureInstance>(hiddenNature);
            hiddenNature.Clear();
            nature = Nature.Growing;

            if (rise == null)
            {
                foreach (var instance in content)
                    if (instance.RuntimeObject != null) instance.RuntimeObject.gameObject.SetActive(true);
                nature = Nature.Standing;
                return;
            }
            // Another run may have started by the time this one's are up: they are not its to speak of.
            rise.PlayContent(content, () => { if (Run == run) nature = Nature.Standing; });
        }

        // --- The island: the plots, where the peep is aimed ------------------------------------------------------

        // The plots the start config's drawing marks. Without them the steps that ask for fields ask for none and
        // are passed at once — so a mark that is not on the drawing is an error in the assets, said once.
        private TutorialPlots ReadPlots()
        {
            var plots = new TutorialPlots(() => island != null ? island.Grid : null,
                                          def => Run != null ? Run.CountOf(def) : 0);
            if (Def == null || Def.startConfig == null) return plots;

            var layout = Def.startConfig.ReadLayout(out _);   // RunManager reports what is wrong with the drawing
            plots.Add(Def.wheat, Marked(layout, Def.wheatMark), Def.wheatPlotColor);
            plots.Add(Def.bamboo, Marked(layout, Def.bambooMark), Def.bambooPlotColor);
            return plots;
        }

        private IReadOnlyList<Vector2Int> Marked(IslandLayout layout, string mark)
        {
            var cells = layout != null && !string.IsNullOrEmpty(mark) ? layout.CellsOf(mark[0])
                                                                      : System.Array.Empty<Vector2Int>();
            if (cells.Count == 0)
                Debug.LogError($"[TutorialDirector] no plot is marked '{mark}' on the Layout of " +
                               $"'{Def.startConfig.name}' — the first run asks for no field there.", Def);
            return cells;
        }

        // What stands on the plots, looked at every frame: what is built there decides which card is open, so the
        // rules have changed with it.
        private void LookAtPlots()
        {
            bool changed = Plots.Version != plotsSeen;
            plotsSeen = Plots.Version;
            MarkPlots(changed);
            if (changed && Guiding(Step.BuildFields))
                EventBus<PlayRulesChangedEvent>.Publish(new PlayRulesChangedEvent());
        }

        // The plots drawn on the island while there is something to build on them and the island is what the
        // player looks at.
        private void MarkPlots(bool changed)
        {
            bool mark = Guiding(Step.BuildFields) && !Plots.AllTaken
                        && Mode is UIMode.Playing or UIMode.Tutorial or UIMode.Pause;
            if (mark == plotsMarked && !(mark && changed)) return;
            plotsMarked = mark;

            if (overlay == null) return;
            if (mark) overlay.ShowBlocks(Plots.Marks(Def.plotOutlineAlpha));
            else overlay.Hide();
        }

        // The main menu is out of the guide's own reach (it is not ticked there), so the plots' marks answer to
        // the screen changing as well.
        private void OnModeChanged(UIModeChangedEvent e)
        {
            Mode = e.Mode;
            MarkPlots(changed: false);
        }

        // The first house, and the lines from it through the first plot of each kind.
        private void Aim()
        {
            if (aimTried) return;
            aimTried = true;

            var run = Run;
            var grid = island != null ? island.Grid : null;
            var houseDef = Def != null && Def.startConfig != null ? Def.startConfig.house : null;
            if (run == null || grid == null || houseDef == null) return;

            StructureInstance house = null;
            foreach (var instance in run.structures.Values)
                if (instance?.Def == houseDef)
                {
                    house = instance;
                    break;
                }
            if (house == null) return;

            houseCell = house.Cell;
            Vector2 centre = grid.OriginToWorldCenter(house.Cell, houseDef.size);
            foreach (var def in new[] { Def.wheat, Def.bamboo })
                if (Plots.First(def) is Vector2Int cell)
                    headings.Add((grid.OriginToWorldCenter(cell, def.size) - centre).normalized);
        }

        internal TutorialPointer BuildPointer(StructureDef def, Vector2Int? cell)
        {
            var grid = island != null ? island.Grid : null;
            bool hasCell = cell.HasValue && grid != null;
            return new TutorialPointer
            {
                Kind = PointerKind.Build,
                Structure = def,
                HasCell = hasCell,
                World = hasCell ? new Rect(grid.OriginToWorldCenter(cell.Value, def.size), Vector2.zero) : Rect.zero,
            };
        }

        // --- IPlayRules ------------------------------------------------------------------------------------------

        // The peep does not tire until it has been tapped enough (step 1a).
        public bool StaminaDrains => !Guiding(Step.TapPeeps);

        // The first tired peep waits on the field for the tap the step teaches (step 1b): the house's door stays
        // shut to it, and stuck, it is not sent home either.
        public bool TiredWalkIn => !Guiding(Step.TiredHome);

        // The peep waits at home for the bushes and birches to stand, and then while the player builds — it has
        // gathered what that costs, and more would pile up while the gods are not counting yet. If the stock does
        // fall short of the plots, it works on: the step must not wait for what cannot come.
        public bool HouseLaunches => Current switch
        {
            Step.Gather => NatureStands,
            Step.BuildFields => !PlotsCovered,
            _ => true,
        };

        // The first house sends its peep through the wheat's plots and through the bamboo's by turns, while the
        // player is led; on their own, it is theirs.
        public bool TryLaunchDirection(Vector2Int origin, out Vector2 direction)
        {
            direction = Vector2.zero;
            if (!Before(Step.FreePlay)) return false;

            Aim();
            if (headings.Count == 0 || origin != houseCell) return false;

            direction = headings[launches++ % headings.Count];
            return true;
        }

        // The build panel is the two fields' alone until the island has grown, the same two cards all along — then
        // everything, for the new ground.
        public bool IsBuildCardShown(StructureDef def) => !FieldsOnly || IsField(def);

        // The other tabs would open on nothing meanwhile.
        public bool IsBuildTabPickable(BuildTab tab) => !FieldsOnly || tab.structures.Exists(IsField);

        // The two cards open for the plots, each until its own are built on; stand locked around the first offering,
        // where the stock is to be saved for the gods and not spent on one more field; and open again, for as many
        // as the player likes, while they save for the expansion — the wood that has piled up by then is what grows
        // the missing food.
        public bool IsBuildable(StructureDef def)
        {
            if (Current is not Step s) return true;
            return s switch
            {
                Step.BuildFields => Plots.IsLeft(def),
                Step.SaveForExpand => IsField(def),
                _ => s >= Step.PayOffering2,
            };
        }

        private bool FieldsOnly => Before(Step.PayOffering2);

        private bool IsField(StructureDef def) => def != null && (def == Def.wheat || def == Def.bamboo);

        public bool AllowsCell(StructureDef def, Vector2Int origin) =>
            !Guiding(Step.BuildFields) || Plots.Allows(def, origin);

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

        // The HUD a part at a time: the resource bar with the gathering, the build panel with the fields, the
        // offering's bar with the offering, the perks with the first blessing, the age with the expansion, selling
        // last.
        public bool IsHudShown(HudPart part)
        {
            if (Current is not Step s) return true;
            return part switch
            {
                HudPart.Resources => s >= Step.Gather,
                HudPart.BuildPanel => s >= Step.BuildFields,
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
