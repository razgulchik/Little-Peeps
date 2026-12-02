using System;
using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // One tab of the build panel: a button (label and/or icon, whichever the tab prefab shows) and the
    // structures listed under it. Which tab a structure sits in is the palette's call, not the def's —
    // StructureDef carries no category, so regrouping the panel is an edit to this asset only.
    [Serializable]
    public class BuildTab
    {
        public string name;   // first string field — the inspector titles the list element with it
        public Sprite icon;
        public List<StructureDef> structures = new();
    }

    // Tab order sets the order of the buttons and their number keys. Structure order sets card order.
    [CreateAssetMenu(menuName = "LittlePeeps/BuildPalette")]
    public class BuildPaletteDef : ScriptableObject
    {
        public List<BuildTab> tabs = new();

        [Tooltip("Keep a button and number key for each tier even when it has no buildings.")]
        public bool showEmptyTabs;
    }
}
