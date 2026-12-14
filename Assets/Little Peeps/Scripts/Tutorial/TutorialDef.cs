using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // The first run's guide as data: its island, every message and goal line, the numbers each step waits on.
    // TutorialDirector walks the steps; nothing of the step ORDER is here — that is code, the scenario.
    //
    // Texts are English and plain ASCII: the pixel font has no dash, ellipsis or arrow. A goal with numbers is a
    // format string — {0}, {1} as each tooltip says.
    [CreateAssetMenu(menuName = "Little Peeps/Tutorial", fileName = "Tutorial")]
    public class TutorialDef : ScriptableObject
    {
        [Header("Island")]
        [Tooltip("The first run's own start: a fixed island with the bushes and birches the lesson needs, the " +
                 "usual house and pier. A fresh run is built from it while the profile still owes the tutorial.")]
        public StartConfigDef startConfig;

        [Tooltip("What the first house aims its peep at: of the house's open sides, the one with most of these " +
                 "ahead of it. The peep leaves that way every time, with no jitter, until the player is on their own.")]
        public List<StructureDef> launchAlong = new();

        [Tooltip("How far ahead of the house (cells) a feature counts for the aim.")]
        [Min(1f)] public float launchReach = 6f;

        [Tooltip("How far to either side of the line (cells) a feature still counts for the aim.")]
        [Min(0f)] public float launchCorridor = 1.5f;

        [Header("When the player is stuck")]
        [Tooltip("The speed the game is hurried to when a step drags on — food that will not come, an offering " +
                 "held at its end. 1 = never hurried.")]
        [Min(1f)] public float hurryPace = 2f;

        [Tooltip("Seconds (real time) the game takes to reach the hurried speed, and to come back from it.")]
        [Min(0f)] public float hurryRamp = 1f;

        [Header("1. Peeps")]
        [TextArea(2, 5)] public string meetWindow =
            "Meet your peep! It flies around the island and gathers whatever it bumps into. Tap a peep to give it a burst of speed.";

        [Tooltip("{0} taps so far, {1} needed.")]
        public string tapGoal = "Tap your peep {0}/{1}";

        [Tooltip("Taps that count as learned. Until then the peep does not tire.")]
        [Min(1)] public int tapsToLearn = 3;

        [Tooltip("Seconds of work each peep on the field has left at most once the taps are learned — so the next " +
                 "lesson, a tired peep, comes soon.")]
        [Min(0f)] public float staminaAfterTaps = 5f;

        [TextArea(2, 5)] public string tiredWindow =
            "Your peep is tired and slow now. Tap a tired peep to send it home for a rest.";

        [Tooltip("{0} sent home, {1} needed.")]
        public string sendHomeGoal = "Send the tired peep home {0}/{1}";

        [Tooltip("Seconds (real time) the game takes to slow to a stop under the tired peep's message.")]
        [Min(0f)] public float tiredSlowdown = 1f;

        [Header("2. Wheat and bamboo")]
        public StructureDef wheat;

        [Tooltip("The resource the wheat field gives: its first harvest is part of the food lesson.")]
        public ResourceSourceDef wheatSource;

        public StructureDef bamboo;

        [TextArea(2, 5)] public string wheatWindow =
            "Time to grow food. Pick Wheat in the build panel and place it on the marked spot.";

        [Tooltip("{0} built.")]
        public string wheatGoal = "Build Wheat {0}/1";

        [TextArea(2, 5)] public string foodWindow =
            "Your peep harvests the field each time it flies through. Fields grow back.";

        [Tooltip("{0} harvests of the field since the message, {1} Harvests To Learn.")]
        public string fieldGoal = "Harvest the field {0}/{1}";

        [Tooltip("Harvests of the field the step waits for, counted from its message. The bamboo's price in food " +
                 "is asked for as well, unshown: the step never leads to a field the player cannot pay for.")]
        [Min(1)] public int harvestsToLearn = 2;

        public string foodHint = "Tap the peep to work faster";

        [Tooltip("Seconds of play the food may take before the game is hurried.")]
        [Min(0f)] public float foodPatience = 45f;

        [Tooltip("{0} built.")]
        public string bambooGoal = "Build Bamboo {0}/1";

        [Header("3. The first offering")]
        [TextArea(2, 5)] public string offeringWindow =
            "The gods demand an Offering. Gather what they ask before the years run out.";

        [Tooltip("{0} = what is asked, as 'Food 1/3, Wood 4/4'.")]
        public string offeringGoal = "Offering: {0}";

        public string payHint = "Pay the Offering";

        [Tooltip("Seconds the first offering's clock has left when its step starts: the cycle is let begin this " +
                 "late, so its icon is on its way at once. About what the time bar shows (4.5 years of 10 s) — " +
                 "less, and the icon appears already on the belt; more, and it waits on its stand first.")]
        [Min(0f)] public float firstOfferingSeconds = 45f;

        [Tooltip("Seconds the pointer shows the offering's bar after the message.")]
        [Min(0f)] public float timeBarPointer = 6f;

        [Tooltip("Seconds an offering may stand held at its end, short of the stock, before the game is hurried.")]
        [Min(0f)] public float holdPatience = 15f;

        [Header("4. The perk")]
        [Tooltip("The cards of the pick after the first offering, instead of a roll.")]
        public List<PerkDef> perkOffer = new();

        [Tooltip("The one of them that can be taken.")]
        public PerkDef perkTarget;

        public string perkHint = "A blessing for your Offering! Take Bamboo Jungle: bamboo grows much faster.";

        [Header("5. Expansion")]
        [TextArea(2, 5)] public string expandWindow =
            "Your island is small. Save up to EXPAND it: new land brings new resources. No building for now, every bit counts.";

        [Tooltip("{0} = the price, as 'Food 3/10, Wood 16/16'.")]
        public string saveGoal = "Save for EXPAND: {0}";

        public string pressExpandGoal = "Press EXPAND";

        [Tooltip("The zone the first expansion has to be: the other cards can only be looked at.")]
        public BiomeDef zone;

        public string zoneHint = "Choose the Forest: mushrooms and stone.";

        [Tooltip("{0} = what is asked, as 'Food 1/10, Wood 4/17'.")]
        public string offering2Goal = "Offering: {0}";

        public string offering2Hint = "The gods still wait";

        [Header("6. On their own")]
        [TextArea(2, 5)] public string freePlayWindow =
            "You're on your own now. Build, expand and keep the gods happy as long as you can.";

        [Header("7. Wrath and wisdom")]
        [TextArea(2, 5)] public string wrathWindow =
            "Not enough this time. Facing the Wrath ends this island, but your ancestors pass their wisdom on to the next one.";

        public string wrathGoal = "Hold Face the Wrath";

        [TextArea(2, 5)] public string wisdomWindow =
            "Wisdom points buy upgrades for every new island. Take Fast Forward and Care Package.";

        [Tooltip("The wisdoms the player is led to take, in order. Once they are taken the screen is theirs.")]
        public List<GlobalUpgradeDef> wisdoms = new();

        [Tooltip("{0} = the wisdom's title.")]
        public string buyGoal = "Buy {0} 0/1";

        public string nextIslandGoal = "Press Next Island";
    }
}
