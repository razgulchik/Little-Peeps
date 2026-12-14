using UnityEngine;

namespace LittlePeeps
{
    // The first run's scenario, one small class per step (TutorialDirector.Step). Each says what it asks for
    // when it begins (Enter: its message), when it is over (IsDone, asked every frame while no message is up),
    // and what the goal line and the pointer show meanwhile. What the game may do on each step is the
    // director's rules table, not here.
    //
    // A step must never wait on something that cannot come: each IsDone has a way through for a run that went
    // otherwise (a peep that walked home by itself, a perk pick that offered nothing).
    internal abstract class TutorialStep
    {
        public abstract TutorialDirector.Step Id { get; }

        public virtual void Enter(TutorialDirector d) { }
        public virtual void Tick(TutorialDirector d, float dt) { }
        public abstract bool IsDone(TutorialDirector d);
        public virtual void Exit(TutorialDirector d) { }

        // The step after this one; the next in order unless the run took another turn.
        public virtual TutorialDirector.Step Next(TutorialDirector d) => Id + 1;

        // Where the player is, as "section.stage" — the plan's section (1 the peep … 7 the wrath and the wisdoms)
        // and a stage in it: one per thing the player is asked to do, the step's message going with its stage.
        // Shown on the plaque over the goal line (TutorialStepUI), for testing and bug reports.
        public abstract string Label(TutorialDirector d);

        public virtual string Goal(TutorialDirector d) => null;
        public virtual string Hint(TutorialDirector d) => null;
        public virtual TutorialPointer Pointer(TutorialDirector d) => TutorialPointer.None;

        public virtual void OnTapped(TutorialDirector d, PeepsTappedEvent e) { }
        public virtual void OnFieldHarvested(TutorialDirector d) { }
        public virtual void OnMessageRead(TutorialDirector d) { }

        public static TutorialStep Create(TutorialDirector.Step id) => id switch
        {
            TutorialDirector.Step.TapPeeps => new TapPeepsStep(),
            TutorialDirector.Step.TiredHome => new TiredHomeStep(),
            TutorialDirector.Step.BuildWheat => new BuildWheatStep(),
            TutorialDirector.Step.CollectFood => new CollectFoodStep(),
            TutorialDirector.Step.BuildBamboo => new BuildBambooStep(),
            TutorialDirector.Step.Offering1 => new OfferingStep(TutorialDirector.Step.Offering1),
            TutorialDirector.Step.Perk => new PerkStep(),
            TutorialDirector.Step.SaveForExpand => new SaveForExpandStep(),
            TutorialDirector.Step.PayOffering2 => new OfferingStep(TutorialDirector.Step.PayOffering2),
            TutorialDirector.Step.FreePlay => new FreePlayStep(),
            TutorialDirector.Step.Wrath => new WrathStep(),
            _ => new WisdomStep(),
        };

        // The pointer on the peep the player is to tap, while one is out.
        protected static TutorialPointer AtPeep(TutorialDirector d, bool tired = false)
        {
            var peep = d.PeepOnField(tired);
            return peep != null ? TutorialPointer.AtWorld(peep.transform.position) : TutorialPointer.None;
        }
    }

    // 1a. The peep, and the tap. Its stamina stands still meanwhile (the rules); once the taps are learned every
    // peep out has only a short outing left, so the tired lesson follows while this one is fresh.
    internal sealed class TapPeepsStep : TutorialStep
    {
        private int taps;

        public override TutorialDirector.Step Id => TutorialDirector.Step.TapPeeps;

        // Skip is offered to a profile that has seen this message before.
        public override void Enter(TutorialDirector d) =>
            d.Ask(d.Def.meetWindow, offerSkip: d.Prestige != null && d.Prestige.TutorialSeen);

        public override string Label(TutorialDirector d) => "1.1";

        public override void OnTapped(TutorialDirector d, PeepsTappedEvent e) => taps++;

        public override bool IsDone(TutorialDirector d) => taps >= d.Def.tapsToLearn;

        public override void Exit(TutorialDirector d)
        {
            if (d.Spawns == null) return;
            foreach (var unit in d.Spawns.ActiveUnits)
                if (unit != null && unit.IsOnField) unit.CapStamina(d.Def.staminaAfterTaps);
        }

        public override string Goal(TutorialDirector d) =>
            string.Format(d.Def.tapGoal, Mathf.Min(taps, d.Def.tapsToLearn), d.Def.tapsToLearn);

        public override TutorialPointer Pointer(TutorialDirector d) => AtPeep(d);
    }

    // 1b. The first tired peep: the game slows to a stop under the message, then a tap sends it home. A run whose
    // tired peeps go home by themselves (a wisdom) has nothing to teach here.
    internal sealed class TiredHomeStep : TutorialStep
    {
        private bool asked;
        private bool sent;

        public override TutorialDirector.Step Id => TutorialDirector.Step.TiredHome;

        // Waiting for the peep to tire, then the tap.
        public override string Label(TutorialDirector d) => asked ? "1.3" : "1.2";

        public override void Tick(TutorialDirector d, float dt)
        {
            if (asked || d.PeepOnField(tired: true) == null) return;
            asked = true;
            d.Ask(d.Def.tiredWindow, freezeSeconds: d.Def.tiredSlowdown);
        }

        public override void OnTapped(TutorialDirector d, PeepsTappedEvent e)
        {
            if (asked && e.SentHome > 0) sent = true;
        }

        // Sent home — or home by itself before the tap (it bumped into the house): no tired peep left to send.
        public override bool IsDone(TutorialDirector d) =>
            (d.Run != null && d.Run.tiredGoHome) || sent || (asked && d.PeepOnField(tired: true) == null);

        public override string Goal(TutorialDirector d) => asked ? string.Format(d.Def.sendHomeGoal, 0, 1) : null;

        public override TutorialPointer Pointer(TutorialDirector d) => asked ? AtPeep(d, tired: true) : TutorialPointer.None;
    }

    // 2. A field on a marked cell — on the peep's line, so it is harvested every outing.
    internal sealed class BuildWheatStep : TutorialStep
    {
        public override TutorialDirector.Step Id => TutorialDirector.Step.BuildWheat;

        public override string Label(TutorialDirector d) => "2.1";

        public override void Enter(TutorialDirector d)
        {
            d.WheatCell = d.ChooseCell(d.Def.wheat);
            d.Ask(d.Def.wheatWindow);
        }

        public override bool IsDone(TutorialDirector d) => d.CountOf(d.Def.wheat) >= 1;

        public override string Goal(TutorialDirector d) => string.Format(d.Def.wheatGoal, 0);

        public override TutorialPointer Pointer(TutorialDirector d) => d.BuildPointer(d.Def.wheat, d.WheatCell);
    }

    // 2. The field harvested a few times from the message on — the player watches it pay — and food enough for
    // the bamboo, which the bushes have nearly always brought in already. Hurried when it drags.
    internal sealed class CollectFoodStep : TutorialStep
    {
        private float waited;
        private int harvests;

        public override TutorialDirector.Step Id => TutorialDirector.Step.CollectFood;

        public override string Label(TutorialDirector d) => "2.2";

        public override void Enter(TutorialDirector d) => d.Ask(d.Def.foodWindow);

        public override void Tick(TutorialDirector d, float dt)
        {
            waited += dt;
            if (waited > d.Def.foodPatience) d.Hurry();
        }

        public override void OnFieldHarvested(TutorialDirector d) => harvests++;

        public override bool IsDone(TutorialDirector d) =>
            harvests >= d.Def.harvestsToLearn && d.Held(ResourceType.Food) >= Price(d);

        public override string Goal(TutorialDirector d) =>
            string.Format(d.Def.fieldGoal, Mathf.Min(harvests, d.Def.harvestsToLearn), d.Def.harvestsToLearn);

        public override string Hint(TutorialDirector d) => d.Def.foodHint;

        public override TutorialPointer Pointer(TutorialDirector d) => AtPeep(d);

        private static float Price(TutorialDirector d) => d.PriceOf(d.Def.bamboo, ResourceType.Food);
    }

    // 2. The bamboo, on its marked cell. No message: the goal line says it all.
    internal sealed class BuildBambooStep : TutorialStep
    {
        public override TutorialDirector.Step Id => TutorialDirector.Step.BuildBamboo;

        public override string Label(TutorialDirector d) => "2.3";

        public override void Enter(TutorialDirector d) => d.BambooCell = d.ChooseCell(d.Def.bamboo);

        public override bool IsDone(TutorialDirector d) => d.CountOf(d.Def.bamboo) >= 1;

        public override string Goal(TutorialDirector d) => string.Format(d.Def.bambooGoal, 0);

        public override TutorialPointer Pointer(TutorialDirector d) => d.BuildPointer(d.Def.bamboo, d.BambooCell);
    }

    // 3 and 5. An offering to pay: the first with a message and a look at the bar, the second after the
    // expansion. Held at its end until the stock covers it (the rules), and hurried if that drags.
    internal sealed class OfferingStep : TutorialStep
    {
        private readonly TutorialDirector.Step id;
        private float sinceRead;
        private float held;

        public OfferingStep(TutorialDirector.Step id) => this.id = id;

        public override TutorialDirector.Step Id => id;

        private bool First => id == TutorialDirector.Step.Offering1;

        // The first: on its way, held at its end short of the stock, paid. The second: saved for, paid.
        public override string Label(TutorialDirector d)
        {
            bool paying = d.Mode == UIMode.OfferingEnd;
            if (!First) return paying ? "5.5" : "5.4";
            return paying ? "3.3" : d.Offerings != null && d.Offerings.Held ? "3.2" : "3.1";
        }

        // The first cycle starts late, its offering already on its way (TutorialDef.firstOfferingSeconds): the
        // player is to earn it by tapping, not to find the stock long full. A run picked up again keeps its time.
        public override void Enter(TutorialDirector d)
        {
            if (!First) return;
            if (d.Offerings != null) d.Offerings.LeaveAtMost(d.Def.firstOfferingSeconds);
            d.Ask(d.Def.offeringWindow);
        }

        public override void Tick(TutorialDirector d, float dt)
        {
            sinceRead += dt;
            held = d.Offerings != null && d.Offerings.Held ? held + dt : 0f;
            if (held > d.Def.holdPatience) d.Hurry();
        }

        // Paid: the cycle has turned.
        public override bool IsDone(TutorialDirector d) =>
            d.Run != null && d.Run.offeringCycle > (First ? 1 : 2);

        public override string Goal(TutorialDirector d)
        {
            if (d.Mode == UIMode.OfferingEnd) return d.Def.payHint;
            return string.Format(First ? d.Def.offeringGoal : d.Def.offering2Goal, d.QuotaText());
        }

        public override string Hint(TutorialDirector d) =>
            !First && d.Mode != UIMode.OfferingEnd ? d.Def.offering2Hint : null;

        public override TutorialPointer Pointer(TutorialDirector d)
        {
            if (d.Mode == UIMode.OfferingEnd) return TutorialPointer.At(PointerKind.PayButton);
            return First && sinceRead < d.Def.timeBarPointer ? TutorialPointer.At(PointerKind.TimeBar) : TutorialPointer.None;
        }
    }

    // 4. The blessing: a set pick, one card takeable (the rules). Over when normal play is back — the pick
    // taken, or skipped for having nothing to offer.
    internal sealed class PerkStep : TutorialStep
    {
        public override TutorialDirector.Step Id => TutorialDirector.Step.Perk;

        public override string Label(TutorialDirector d) => "4.1";

        public override bool IsDone(TutorialDirector d) => d.Mode == UIMode.Playing;

        public override string Goal(TutorialDirector d) => d.Mode == UIMode.PerkPick ? d.Def.perkHint : null;

        public override TutorialPointer Pointer(TutorialDirector d) =>
            d.Mode == UIMode.PerkPick ? new TutorialPointer { Kind = PointerKind.PerkCard, Perk = d.Def.perkTarget }
                                      : TutorialPointer.None;
    }

    // 5. Saving for the expansion, nothing built meanwhile (the rules); the offering waits for it. Then the
    // Forest. Over when the new age is bought and the island has grown — normal play again.
    internal sealed class SaveForExpandStep : TutorialStep
    {
        private float held;

        public override TutorialDirector.Step Id => TutorialDirector.Step.SaveForExpand;

        // Saving, EXPAND in reach, the zone.
        public override string Label(TutorialDirector d) =>
            d.Mode == UIMode.ZonePick ? "5.3" : CanBuy(d) ? "5.2" : "5.1";

        public override void Enter(TutorialDirector d) => d.Ask(d.Def.expandWindow);

        public override void Tick(TutorialDirector d, float dt)
        {
            held = d.Offerings != null && d.Offerings.Held ? held + dt : 0f;
            if (held > d.Def.holdPatience) d.Hurry();
        }

        public override bool IsDone(TutorialDirector d) =>
            d.Run != null && d.Run.currentAge > RunContext.FirstAge && d.Mode == UIMode.Playing;

        public override string Goal(TutorialDirector d)
        {
            if (d.Mode == UIMode.ZonePick) return d.Def.zoneHint;
            return CanBuy(d) ? d.Def.pressExpandGoal : string.Format(d.Def.saveGoal, d.AgePriceText());
        }

        public override TutorialPointer Pointer(TutorialDirector d)
        {
            if (d.Mode == UIMode.ZonePick) return new TutorialPointer { Kind = PointerKind.ZoneCard, Biome = d.Def.zone };
            return d.Mode == UIMode.Playing && CanBuy(d) ? TutorialPointer.At(PointerKind.AgeAdvance) : TutorialPointer.None;
        }

        private static bool CanBuy(TutorialDirector d) => d.Ages != null && d.Ages.CanAdvance;
    }

    // 6. On their own. Over at the first offering they cannot pay — or at the run's end, if they faced the wrath
    // with the stock in hand.
    internal sealed class FreePlayStep : TutorialStep
    {
        public override TutorialDirector.Step Id => TutorialDirector.Step.FreePlay;

        public override string Label(TutorialDirector d) => "6.1";

        public override void Enter(TutorialDirector d) => d.Ask(d.Def.freePlayWindow);

        public override bool IsDone(TutorialDirector d) =>
            (d.Mode == UIMode.OfferingEnd && d.Offerings != null && !d.Offerings.CanOffer)
            || d.Mode == UIMode.MetaUpgrades;
    }

    // 7. The wrath. From here on the guide is done: whatever happens next, no fresh run is guided again.
    internal sealed class WrathStep : TutorialStep
    {
        public override TutorialDirector.Step Id => TutorialDirector.Step.Wrath;

        public override string Label(TutorialDirector d) => "7.1";

        public override void Enter(TutorialDirector d)
        {
            d.MarkDone();
            if (d.Mode == UIMode.OfferingEnd) d.AskOver(d.Def.wrathWindow);
        }

        public override bool IsDone(TutorialDirector d) => d.Mode == UIMode.MetaUpgrades;

        public override string Goal(TutorialDirector d) => d.Mode == UIMode.OfferingEnd ? d.Def.wrathGoal : null;

        public override TutorialPointer Pointer(TutorialDirector d) =>
            d.Mode == UIMode.OfferingEnd ? TutorialPointer.At(PointerKind.WrathButton) : TutorialPointer.None;
    }

    // 7. The wisdoms, in order (the rules), then the next island. Never over by itself: the next island is a
    // new run, which the guide does not follow.
    internal sealed class WisdomStep : TutorialStep
    {
        public override TutorialDirector.Step Id => TutorialDirector.Step.Wisdom;

        // A stage per wisdom of the list, in its order (7.2, 7.3 …): the first not taken yet. Then the next
        // island — the stage after them.
        public override string Label(TutorialDirector d)
        {
            var wisdoms = d.Def.wisdoms;
            int index = 0;
            while (index < wisdoms.Count && (wisdoms[index] == null || (d.Prestige != null && d.Prestige.IsTaken(wisdoms[index]))))
                index++;
            return "7." + (index + 2);
        }

        public override void Enter(TutorialDirector d)
        {
            d.MarkDone();
            if (d.Mode == UIMode.MetaUpgrades) d.AskOver(d.Def.wisdomWindow);
        }

        public override bool IsDone(TutorialDirector d) => false;

        public override string Goal(TutorialDirector d)
        {
            if (d.Mode != UIMode.MetaUpgrades) return null;
            var target = d.WisdomTarget();
            return target != null ? string.Format(d.Def.buyGoal, target.title) : d.Def.nextIslandGoal;
        }

        public override TutorialPointer Pointer(TutorialDirector d)
        {
            if (d.Mode != UIMode.MetaUpgrades) return TutorialPointer.None;
            var target = d.WisdomTarget();
            return target != null ? new TutorialPointer { Kind = PointerKind.Upgrade, Upgrade = target }
                                  : TutorialPointer.At(PointerKind.NextIsland);
        }
    }
}
