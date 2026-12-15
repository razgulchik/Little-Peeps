using System.Collections.Generic;
using UnityEngine;

namespace LittlePeeps
{
    // A start island drawn by hand, as rows of text with the north row first — for a start that has to be
    // exactly so (the first run's), where the generator would give a different shape for every seed:
    //
    //     ~.HH.~
    //     ..HH..
    //     T.wb.P
    //
    //   ~ or a space   water
    //   .              open land
    //   H              the house: as many cells as its footprint, standing together
    //   P              the pier, the same
    //   any other      land as well. A letter given a structure (StartConfigDef.layoutObjects) grows it on its
    //                  cells; a letter given none is a MARK: land kept open under a name, for whoever asks for
    //                  those cells by it (CellsOf — the first run's plots).
    //
    // Only the drawing: whether it makes a valid start is the generator's to say (IslandGenerator.TryStartFrom,
    // IslandContent.FromLayout). The island is centred on the origin, as a generated one is.
    public sealed class IslandLayout
    {
        private const char Water = '~';
        private const char OpenLand = '.';
        private const char House = 'H';
        private const char Pier = 'P';

        private static readonly IReadOnlyList<Vector2Int> NoCells = new Vector2Int[0];

        private readonly HashSet<Vector2Int> land = new();
        private readonly Dictionary<char, List<Vector2Int>> byLetter = new();
        private readonly Dictionary<Vector2Int, StructureDef> objects = new();

        public IReadOnlyCollection<Vector2Int> Land => land;

        // What grows on it, by cell.
        public IReadOnlyDictionary<Vector2Int, StructureDef> Objects => objects;

        public IReadOnlyList<Vector2Int> HouseCells => CellsOf(House);
        public IReadOnlyList<Vector2Int> PierCells => CellsOf(Pier);

        // Land with nothing on it and no name: where the generator may still put something of its own (a start
        // extra — a meta perk's tent).
        public IReadOnlyList<Vector2Int> OpenCells => CellsOf(OpenLand);

        // The cells drawn with this letter, from the north down, west to east. None when it is not on the drawing.
        public IReadOnlyList<Vector2Int> CellsOf(char letter) =>
            byLetter.TryGetValue(letter, out var cells) ? cells : NoCells;

        // `objectOf`: what each letter grows; may be null. False, with the reason, for a drawing with no land on it.
        public static bool TryParse(string text, IReadOnlyDictionary<char, StructureDef> objectOf,
                                    out IslandLayout layout, out string problem)
        {
            layout = null;
            problem = null;

            var drawn = new List<(Vector2Int cell, char letter)>();
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            var max = new Vector2Int(int.MinValue, int.MinValue);
            string[] rows = (text ?? string.Empty).Split('\n');
            for (int row = 0; row < rows.Length; row++)
                for (int x = 0; x < rows[row].Length; x++)
                {
                    char letter = rows[row][x];
                    if (letter == Water || char.IsWhiteSpace(letter)) continue;

                    var cell = new Vector2Int(x, -row);
                    drawn.Add((cell, letter));
                    min = Vector2Int.Min(min, cell);
                    max = Vector2Int.Max(max, cell);
                }

            if (drawn.Count == 0)
            {
                problem = "there is no land on it";
                return false;
            }

            // Centred as IslandShape.OrientMass centres a generated one.
            var size = max - min;
            var shift = min + new Vector2Int((size.x + 1) / 2, (size.y + 1) / 2);

            layout = new IslandLayout();
            foreach (var (at, letter) in drawn)
            {
                var cell = at - shift;
                layout.land.Add(cell);
                if (!layout.byLetter.TryGetValue(letter, out var cells)) layout.byLetter[letter] = cells = new List<Vector2Int>();
                cells.Add(cell);
                if (objectOf != null && objectOf.TryGetValue(letter, out var def) && !ReferenceEquals(def, null))
                    layout.objects[cell] = def;
            }
            return true;
        }
    }
}
