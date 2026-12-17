using System;
using UnityEngine;

namespace LittlePeeps
{
    // The side of a mountain a mine is dug in from: where its door is drawn, the only side it takes a miner in by,
    // and where it lets one out. None = not a mine (StructureInstance.Side).
    public enum MineDoor { None, South, West, East, North }

    // Where a mine goes: a stretch of a mountain's SIDE, two cells long, with the door in the middle. The mine
    // takes no cell — the rock behind it stays a plain mountain, whole and counted as one — only the two grid
    // edges its stretch is made of, as a fence takes one. So one corner cell can carry a mine on each of its two
    // open sides, and a 2×2 mountain takes four: one a side.
    //
    // Named by the rock: `Cell` is the western (south, north) or the southern (west, east) of the two mountain
    // cells behind the door, `Side` the way out. Each stretch has exactly one such name, so it is a safe key.
    //
    // What counts as a side (IsSide) is settled by the land alone and never changes while a mine stands: the rock
    // and the rivers are the island's own, and what it grows by is new land. What stands on the ground in front
    // does change, and is a different question (IsClear).
    public readonly struct MineSpot : IEquatable<MineSpot>
    {
        public const int Length = 2;

        public readonly Vector2Int Cell;
        public readonly MineDoor Side;

        public MineSpot(Vector2Int cell, MineDoor side)
        {
            Cell = cell;
            Side = side;
        }

        private bool Horizontal => Side == MineDoor.South || Side == MineDoor.North;

        // From the first cell of the stretch to the second, and the way out through the door; one cell long.
        private Vector2Int Along => Horizontal ? Vector2Int.right : Vector2Int.up;

        public Vector2Int Out => Side switch
        {
            MineDoor.South => Vector2Int.down,
            MineDoor.West => Vector2Int.left,
            MineDoor.East => Vector2Int.right,
            MineDoor.North => Vector2Int.up,
            _ => Vector2Int.zero,
        };

        // The stretch's `i`-th (0, 1) mountain cell, the ground cell in front of it, and the edge between them.
        public Vector2Int Rock(int i) => Cell + Along * i;
        public Vector2Int Front(int i) => Rock(i) + Out;
        public Edge EdgeAt(int i) => new Edge(FirstNode + Along * i, Horizontal);

        // The two cells as a box: at Cell they are the rock, at Front(0) the ground before it.
        public Footprint Footprint => Horizontal ? Footprint.Rect(Length, 1) : Footprint.Rect(1, Length);

        // The lattice node the stretch starts at, and the one its door is centred on, between its two edges.
        private Vector2Int FirstNode => Side switch
        {
            MineDoor.North => Cell + Vector2Int.up,
            MineDoor.East => Cell + Vector2Int.right,
            _ => Cell,
        };
        private Vector2Int DoorNode => FirstNode + Along;

        // The middle of the door, on the line between the rock and the ground, in the world. Where the mine's root
        // stands (StructureSystem) and its miners step out.
        public Vector2 Threshold(IslandGrid grid) => grid.NodeToWorld(DoorNode);

        // Whether the mountain has a side here at all: rock on both cells, open ground in front of both.
        public bool IsSide(IslandGrid grid)
        {
            if (Side == MineDoor.None) return false;
            for (int i = 0; i < Length; i++)
                if (!MountainShapes.IsMountain(grid, Rock(i)) || !IsOpenGround(grid, Front(i))) return false;
            return true;
        }

        // Land that is neither mountain nor water (a river stays a river under its bridge), whatever stands on it.
        // The sea is no cell, so it never counts.
        private static bool IsOpenGround(IslandGrid grid, Vector2Int cell)
            => grid.GetCell(cell) != null && !WaterSides.IsWater(grid, cell) && !MountainShapes.IsMountain(grid, cell);

        // Whether a miner can step out right now. The door is in the middle, so both cells before it have to be
        // free to stand on (StructureExits), with no fence running out from the door between them.
        public bool IsClear(IslandGrid grid)
        {
            for (int i = 0; i < Length; i++)
                if (!StructureExits.IsOpenExit(grid, Cell, Footprint, 0, Front(i))) return false;
            return grid.GetEdge(Edge.Between(DoorNode, DoorNode + Out)) == null;
        }

        // Whether a body centred at `body` is out in front of the stretch: past the line it stands on. One against
        // another side of the same rock is level with it, or behind it.
        public bool IsInFront(IslandGrid grid, Vector2 body)
            => Side != MineDoor.None && Vector2.Dot(body - Threshold(grid), Out) > 0f;

        public bool Equals(MineSpot other) => Cell == other.Cell && Side == other.Side;
        public override bool Equals(object obj) => obj is MineSpot other && Equals(other);
        public override int GetHashCode() => (Cell.GetHashCode() * 397) ^ (int)Side;
        public override string ToString() => $"MineSpot({Cell}, {Side})";
    }
}
