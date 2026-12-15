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
        [Tooltip("The first run's own start: an island drawn by hand (its Layout), with the bushes and birches the " +
                 "lesson needs, the plots for the fields, the usual house and pier. Its bushes and birches stay " +
                 "hidden until the gathering step. A fresh run is built from it while the profile still owes the " +
                 "tutorial.")]
        public StartConfigDef startConfig;

        [Tooltip("The letter that marks the wheat's plots on the Start Config's Layout: one letter with no structure " +
                 "in its Layout Objects. As many fields are asked for as there are marks. The house sends its peep " +
                 "out through the first of them and through the first bamboo plot by turns.")]
        public string wheatMark = "w";

        [Tooltip("The same for the bamboo's plots.")]
        public string bambooMark = "m";

        [Tooltip("How the wheat's plots are drawn on the island while they are to be built on; alpha = the fill's.")]
        public Color wheatPlotColor = new(1f, 0.84f, 0.3f, 0.4f);

        [Tooltip("The same for the bamboo's plots.")]
        public Color bambooPlotColor = new(0.45f, 0.85f, 0.35f, 0.4f);

        [Tooltip("Alpha of the outline around the plots, in the same colour.")]
        [Range(0f, 1f)] public float plotOutlineAlpha = 0.9f;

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

        [Header("2. Gathering, wheat and bamboo")]
        public StructureDef wheat;
        public StructureDef bamboo;

        [Tooltip("Seconds between the resource bar popping up and the bushes and birches growing out of the ground. " +
                 "The peep waits at home until they all stand.")]
        [Min(0f)] public float natureDelay = 0.7f;

        [Tooltip("{0} = what all the marked plots cost together, as 'Food 1/5, Wood 4/5' — worked out from the " +
                 "prices, never typed in.")]
        public string gatherGoal = "Gather: {0}";

        public string gatherHint = "Bushes give food, trees give wood";

        [Tooltip("Seconds of play the gathering may take before the game is hurried.")]
        [Min(0f)] public float gatherPatience = 45f;

        [TextArea(2, 5)] public string buildWindow =
            "Your peep rests at home while you build. Place Wheat on the left plots and Bamboo on the right ones, under the house.";

        [Tooltip("{0} wheat fields built, {1} asked; {2} bamboo built, {3} asked.")]
        public string buildGoal = "Build Wheat {0}/{1}, Bamboo {2}/{3}";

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
            "Save up to EXPAND your island: new land brings new resources. Short on food? Spend spare wood on more Wheat fields.";

        [Tooltip("{0} = the price, as 'Food 3/10, Wood 16/16'.")]
        public string saveGoal = "Save for EXPAND: {0}";

        [Tooltip("Under the goal until the price is in hand. Only the Wheat and the Bamboo can be built meanwhile.")]
        public string saveHint = "Spare wood? Build more Wheat";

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
