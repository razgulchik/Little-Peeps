using UnityEngine;

namespace LittlePeeps
{
    // Which stretch of which mountain side the mine in hand stands on: the one whose door is nearest the cursor.
    // Nobody turns a mine by hand — led along the mountain, it goes round it by itself.
    //
    // With a hold, as the fence ghost has (EdgeAim): on a small mountain the middle is equally near every side,
    // and a one-pixel move would flip the ghost between them. So it stays where it is until another door is
    // clearly nearer.
    //
    // Over the rock the nearest side is taken however far it is; over the ground only a near one, so the ghost
    // follows the cursor about the island and goes to a mountain when it comes up to one.
    //
    // What stands there already is not asked: over a side that is taken the ghost stays on it and turns red
    // (IslandGrid.CanPlaceMine), rather than jump to another one nobody pointed at.
    //
    // Pure C# over IslandGrid. The press reads the same answer (PlaceTool), so a click builds where the ghost stood.
    public sealed class MineAim
    {
        private static readonly MineDoor[] Sides = { MineDoor.South, MineDoor.West, MineDoor.East, MineDoor.North };

        // How much nearer another door has to be, as a fraction of a cell, to take the ghost over.
        private const float HoldFraction = 0.15f;

        // How near a door the cursor has to come over open ground, as a fraction of a cell. Over a cell: one right
        // in front of the stretch, at its far end, is already that far from the door.
        private const float GroundReachFraction = 1.25f;

        // How far around the cursor's cell to look, in cells: enough for the middle of a 4×4 mountain.
        private const int SearchRadius = 2;

        private bool holding;
        private MineSpot current;

        // Follow the cursor. False = no mountain side to stand on here; `spot` is then the one under the cursor,
        // facing south, for the ghost to show itself red on.
        public bool Update(IslandGrid grid, Vector2 world, out MineSpot spot)
        {
            float reach = MountainShapes.IsMountain(grid, grid.WorldToGrid(world))
                ? float.MaxValue
                : grid.CellSize * GroundReachFraction;

            if (!TryNearest(grid, world, reach, out spot, out float distance))
            {
                holding = false;
                spot = new MineSpot(grid.WorldToOrigin(world, new Vector2Int(MineSpot.Length, 1)), MineDoor.South);
                return false;
            }

            bool stays = holding && current.IsSide(grid)
                         && DistanceToDoor(grid, current, world) <= distance + grid.CellSize * HoldFraction;
            if (!stays) current = spot;
            holding = true;
            spot = current;
            return true;
        }

        private static bool TryNearest(IslandGrid grid, Vector2 world, float reach, out MineSpot nearest, out float distance)
        {
            nearest = default;
            distance = float.MaxValue;
            Vector2Int centre = grid.WorldToGrid(world);

            // From one cell further west and south: a spot is named by the first of its two cells.
            for (int x = -SearchRadius - 1; x <= SearchRadius; x++)
                for (int y = -SearchRadius - 1; y <= SearchRadius; y++)
                    foreach (var side in Sides)
                    {
                        var spot = new MineSpot(centre + new Vector2Int(x, y), side);
                        float d = DistanceToDoor(grid, spot, world);
                        if (d > reach || d >= distance || !spot.IsSide(grid)) continue;
                        nearest = spot;
                        distance = d;
                    }
            return distance < float.MaxValue;
        }

        private static float DistanceToDoor(IslandGrid grid, MineSpot spot, Vector2 world)
            => (spot.Threshold(grid) - world).magnitude;
    }
}
