using UnityEditor;

namespace LittlePeeps.EditorTools
{
    // Inspector for UnlockSourcePerkDef: the default fields, plus the two authoring mistakes this perk can
    // carry — pointing at a source that was never locked, so picking it changes nothing, and leaving the card
    // blank, since a source has no name for the card to be generated from.
    [CustomEditor(typeof(UnlockSourcePerkDef))]
    public class UnlockSourcePerkDefEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var perk = (UnlockSourcePerkDef)target;
            if (perk.source != null && !perk.source.lockedUntilPerk)
                EditorGUILayout.HelpBox($"'{perk.source.name}' is not marked Locked Until Perk: it pays from the " +
                                        "start and this perk does nothing. Tick the box on the ResourceSourceDef.",
                                        MessageType.Warning);
            if (string.IsNullOrWhiteSpace(perk.description))
                EditorGUILayout.HelpBox("The card is worded by hand: a source has no name to build a line from. " +
                                        "Write the Description.", MessageType.Warning);
        }
    }
}
