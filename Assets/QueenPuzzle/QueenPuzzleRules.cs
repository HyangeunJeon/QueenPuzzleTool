using System.Collections.Generic;
using UnityEngine;

namespace QueenPuzzle
{
    /// <summary>Validates row, column, and diagonal-adjacency rules.</summary>
    public static class QueenPuzzleRules
    {
        public static bool VerifyPlacement(QueenPuzzleLevel level, out string error)
        {
            error = null;
            int expected = Mathf.Min(level.Width, level.Height);
            var cells = new List<(int r, int c)>();
            for (int r = 0; r < level.Height; r++)
            {
                for (int c = 0; c < level.Width; c++)
                {
                    if (level.IsQueen(r, c))
                        cells.Add((r, c));
                }
            }

            if (cells.Count != expected)
            {
                error = $"Queen count {cells.Count} != expected {expected}.";
                return false;
            }

            var rows = new HashSet<int>();
            var cols = new HashSet<int>();
            foreach (var (r, c) in cells)
            {
                if (!rows.Add(r))
                {
                    error = "Two queens share a row.";
                    return false;
                }

                if (!cols.Add(c))
                {
                    error = "Two queens share a column.";
                    return false;
                }
            }

            for (int i = 0; i < cells.Count; i++)
            {
                for (int j = i + 1; j < cells.Count; j++)
                {
                    var (r1, c1) = cells[i];
                    var (r2, c2) = cells[j];
                    if (Mathf.Abs(r1 - r2) == 1 && Mathf.Abs(c1 - c2) == 1)
                    {
                        error = "Two queens are diagonally adjacent.";
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>Checks whether each colored region has exactly one queen.</summary>
        public static bool VerifyOneQueenPerRegion(QueenPuzzleLevel level, out string error)
        {
            error = null;
            int regions = MaxRegionId(level.RegionIds) + 1;
            var count = new int[regions];
            for (int r = 0; r < level.Height; r++)
            {
                for (int c = 0; c < level.Width; c++)
                {
                    if (!level.IsQueen(r, c)) continue;
                    int id = level.GetRegion(r, c);
                    if (id < 0 || id >= regions)
                    {
                        error = "Invalid region id.";
                        return false;
                    }

                    count[id]++;
                }
            }

            for (int i = 0; i < regions; i++)
            {
                if (count[i] != 1)
                {
                    error = $"Region {i} has {count[i]} queens (need exactly 1).";
                    return false;
                }
            }

            return true;
        }

        static int MaxRegionId(int[] ids)
        {
            int m = 0;
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] > m) m = ids[i];
            return m;
        }
    }
}
