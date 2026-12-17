using System;
using UnityEngine;

namespace LittlePeeps
{
    // A mine's looks: one child root per side its door can be on (MineDoor), exactly one shown, and the light
    // inside — on while somebody works there, out when the mine is empty. Presentation only: it reads the Mine
    // next to it and never writes to it.
    //
    // Each root carries its door's collider too — the strip along that side — so the wall is always where the door
    // is drawn. Every root stands on the prefab's own root: the middle of the door, on the line between the rock
    // and the ground (MineSpot.Threshold).
    //
    // The side is told, not found (StructureSystem.PoseMine, for the ghost and the site's blueprint as for the
    // building). Show works on a disabled component, as the ghost's are.
    //
    // Cold state rule (as BloomeryView): the door's own sprite is drawn with the light OUT, and the light is a
    // layer over it, authored OFF, with a SpriteFlicker that picks its frame. So the ghost and the blueprint
    // show a dark mine.
    //
    // The renderers draw with the land's bending material, over the mountain and its corners: the door is part
    // of the rock, and nobody ever walks behind it.
    public class MineView : MonoBehaviour
    {
        [Serializable]
        private struct DoorLook
        {
            [Tooltip("Shown while the door is on this side, its collider with it.")]
            public GameObject root;

            [Tooltip("The light in the door, over its dark sprite. Author it OFF; it carries a SpriteFlicker.")]
            public SpriteRenderer light;
        }

        [SerializeField] private DoorLook south, west, east, north;

        private Mine mine;
        private MineDoor shown = MineDoor.South;

        private void Awake()
        {
            mine = GetComponent<Mine>();
            if (mine == null) Debug.LogError($"MineView on '{name}' has no Mine on it.", this);
            Check(south, "South");
            Check(west, "West");
            Check(east, "East");
            Check(north, "North");
        }

        private void Check(DoorLook look, string side)
        {
            if (look.root == null || look.light == null)
                Debug.LogError($"MineView on '{name}': the {side} door has no root or no light assigned.", this);
        }

        public void Show(MineDoor door)
        {
            shown = door;
            Set(south, shown == MineDoor.South);
            Set(west, shown == MineDoor.West);
            Set(east, shown == MineDoor.East);
            Set(north, shown == MineDoor.North);
        }

        private static void Set(DoorLook look, bool on)
        {
            if (look.root != null) look.root.SetActive(on);
        }

        private void LateUpdate()
        {
            if (mine == null) return;
            var light = Look(shown).light;
            bool lit = mine.Occupied > 0;
            if (light != null && light.enabled != lit) light.enabled = lit;
        }

        private DoorLook Look(MineDoor door) => door switch
        {
            MineDoor.West => west,
            MineDoor.East => east,
            MineDoor.North => north,
            _ => south,
        };
    }
}
