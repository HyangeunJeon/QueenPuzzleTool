using UnityEngine;

namespace QueenPuzzle
{
    /// <summary>
    /// Tries visible clue queens directly: first no clue, then each single solution queen,
    /// then pairs. The first clue set that makes the answer unique is used.
    /// </summary>
    public static class QueenPuzzleUniquenessFixer
    {
        public const int DefaultMaxFixedQueens = 4;
        public const int MaxAlternativeSearchNodes = 20000;
        public const int MaxFixedCombinationChecks = 1200;

        public static void AddFixedQueensUntilUnique(QueenPuzzleLevel level)
        {
            TryAddFixedQueensUntilUnique(level, DefaultMaxFixedQueens, out _);
        }

        public static bool TryAddFixedQueensUntilUnique(QueenPuzzleLevel level, int maxFixedQueens, out string note)
        {
            int regionCount = CountDistinctRegions(level.RegionIds);
            if (regionCount != level.QueenCount)
            {
                level.FixedQueenCells = new bool[level.Width * level.Height];
                level.FixedQueenCount = 0;
                level.InitialFixedQueenCells = new bool[level.Width * level.Height];
                level.InitialFixedQueenCount = 0;
                note = "Uniqueness fixer skipped: region count must equal queen count.";
                return false;
            }

            level.FixedQueenCells = new bool[level.Width * level.Height];
            level.FixedQueenCount = 0;
            level.InitialFixedQueenCells = new bool[level.Width * level.Height];
            level.InitialFixedQueenCount = 0;
            maxFixedQueens = Mathf.Clamp(maxFixedQueens, 0, level.QueenCount);

            if (!TryFindAlternative(level, out _, out bool searchExceeded))
            {
                if (searchExceeded)
                {
                    note = "Rejected: solver search budget exceeded.";
                    return false;
                }

                note = BuildFixedNote(level, true);
                return true;
            }

            int[] targetQueenCells = BuildTargetQueenCellIndices(level);
            int combinationChecks = 0;
            for (int fixedCount = 1; fixedCount <= maxFixedQueens; fixedCount++)
            {
                var chosen = new int[fixedCount];
                bool combinationSearchExceeded = false;
                if (TryFindUniqueFixedCombination(level, targetQueenCells, fixedCount, 0, 0, chosen, ref combinationSearchExceeded, ref combinationChecks))
                {
                    ApplyVisibleClues(level, chosen);
                    note = BuildFixedNote(level, true);
                    return true;
                }

                if (combinationSearchExceeded)
                {
                    level.FixedQueenCells = new bool[level.Width * level.Height];
                    level.FixedQueenCount = 0;
                    level.InitialFixedQueenCells = new bool[level.Width * level.Height];
                    level.InitialFixedQueenCount = 0;
                    note = "Rejected: solver search budget exceeded.";
                    return false;
                }
            }

            level.FixedQueenCells = new bool[level.Width * level.Height];
            level.FixedQueenCount = 0;
            level.InitialFixedQueenCells = new bool[level.Width * level.Height];
            level.InitialFixedQueenCount = 0;
            note = BuildFixedNote(level, false);
            return false;
        }

        static bool TryFindUniqueFixedCombination(
            QueenPuzzleLevel level,
            int[] targetQueenCells,
            int fixedCount,
            int start,
            int depth,
            int[] chosen,
            ref bool searchExceeded,
            ref int combinationChecks)
        {
            if (depth == fixedCount)
            {
                combinationChecks++;
                if (combinationChecks > MaxFixedCombinationChecks)
                {
                    searchExceeded = true;
                    return false;
                }

                ApplyFixedCells(level, chosen);
                bool hasAlternative = TryFindAlternative(level, out _, out bool exceeded);
                if (exceeded)
                {
                    searchExceeded = true;
                    return false;
                }

                return !hasAlternative;
            }

            int remainingSlots = fixedCount - depth;
            int maxStart = targetQueenCells.Length - remainingSlots;
            for (int i = start; i <= maxStart; i++)
            {
                chosen[depth] = targetQueenCells[i];
                if (TryFindUniqueFixedCombination(level, targetQueenCells, fixedCount, i + 1, depth + 1, chosen, ref searchExceeded, ref combinationChecks))
                    return true;
                if (searchExceeded)
                    return false;
            }

            return false;
        }

        static void ApplyFixedCells(QueenPuzzleLevel level, int[] fixedCellIndices)
        {
            level.FixedQueenCells = new bool[level.Width * level.Height];
            level.FixedQueenCount = fixedCellIndices.Length;
            for (int i = 0; i < fixedCellIndices.Length; i++)
                level.FixedQueenCells[fixedCellIndices[i]] = true;
        }

        static void ApplyVisibleClues(QueenPuzzleLevel level, int[] clueCellIndices)
        {
            ApplyFixedCells(level, clueCellIndices);
            level.InitialFixedQueenCells = new bool[level.Width * level.Height];
            level.InitialFixedQueenCount = clueCellIndices.Length;
            for (int i = 0; i < clueCellIndices.Length; i++)
                level.InitialFixedQueenCells[clueCellIndices[i]] = true;
        }

        static void DeriveVisibleInitialClues(QueenPuzzleLevel level)
        {
            level.InitialFixedQueenCells = new bool[level.Width * level.Height];
            level.InitialFixedQueenCount = 0;

            if (level.FixedQueenCells == null || level.FixedQueenCount == 0)
                return;

            int[] internalFixed = CollectFixedCellIndices(level.FixedQueenCells);

            // Prefer showing a single real input clue if that clue already forces the other
            // internal fixed cells in every possible solution. Those other cells are inferred,
            // so they should stay hidden at puzzle start.
            for (int i = 0; i < internalFixed.Length; i++)
            {
                int candidate = internalFixed[i];
                if (CandidateForcesAllOtherInternalFixedCells(level, candidate, internalFixed))
                {
                    level.InitialFixedQueenCells[candidate] = true;
                    level.InitialFixedQueenCount = 1;
                    return;
                }
            }

            // Fallback for display: the internal solver may keep multiple constraints to certify
            // uniqueness, but the player-facing puzzle should expose only the real starting clue.
            // The rest are treated as inferred and must remain hidden at puzzle start.
            level.InitialFixedQueenCells[internalFixed[0]] = true;
            level.InitialFixedQueenCount = 1;
        }

        static bool CandidateForcesAllOtherInternalFixedCells(QueenPuzzleLevel level, int candidateCell, int[] internalFixed)
        {
            bool[] originalFixed = level.FixedQueenCells;
            int originalCount = level.FixedQueenCount;

            level.FixedQueenCells = new bool[level.Width * level.Height];
            level.FixedQueenCells[candidateCell] = true;
            level.FixedQueenCount = 1;

            bool foundCounterexample = TryFindAlternativeMissingAnyCell(level, internalFixed, candidateCell, out bool exceeded);

            level.FixedQueenCells = originalFixed;
            level.FixedQueenCount = originalCount;

            return !exceeded && !foundCounterexample;
        }

        static int[] CollectFixedCellIndices(bool[] flags)
        {
            int count = 0;
            for (int i = 0; i < flags.Length; i++)
                if (flags[i]) count++;

            var result = new int[count];
            int p = 0;
            for (int i = 0; i < flags.Length; i++)
                if (flags[i]) result[p++] = i;

            return result;
        }

        static void MinimizeFixedCells(QueenPuzzleLevel level)
        {
            if (level.FixedQueenCells == null || level.FixedQueenCount <= 1)
                return;

            bool changed;
            do
            {
                changed = false;
                for (int i = 0; i < level.FixedQueenCells.Length; i++)
                {
                    if (!level.FixedQueenCells[i]) continue;

                    level.FixedQueenCells[i] = false;
                    int oldCount = level.FixedQueenCount;
                    level.FixedQueenCount--;

                    bool hasAlternative = TryFindAlternative(level, out _, out bool exceeded);
                    if (!exceeded && !hasAlternative)
                    {
                        // Removing this clue still leaves a unique solution, so it was redundant.
                        changed = true;
                        break;
                    }

                    level.FixedQueenCells[i] = true;
                    level.FixedQueenCount = oldCount;
                }
            } while (changed && level.FixedQueenCount > 1);
        }

        static int[] BuildTargetQueenCellIndices(QueenPuzzleLevel level)
        {
            var cells = new int[level.QueenCount];
            for (int i = 0; i < level.QueenCount; i++)
            {
                cells[i] = level.OneQueenPerRow
                    ? i * level.Width + level.QueenColumnsOrRows[i]
                    : level.QueenColumnsOrRows[i] * level.Width + i;
            }

            return cells;
        }

        static bool TryFindAlternative(QueenPuzzleLevel level, out int[] alternative, out bool searchExceeded)
        {
            alternative = null;
            return level.OneQueenPerRow
                ? TryFindRowMajorAlternative(level, out alternative, out searchExceeded)
                : TryFindColMajorAlternative(level, out alternative, out searchExceeded);
        }

        static bool TryFindAlternativeMissingAnyCell(QueenPuzzleLevel level, int[] requiredCellsToTest, int ignoredCandidateCell, out bool searchExceeded)
        {
            return level.OneQueenPerRow
                ? TryFindRowMajorSolutionMissingAnyCell(level, requiredCellsToTest, ignoredCandidateCell, out searchExceeded)
                : TryFindColMajorSolutionMissingAnyCell(level, requiredCellsToTest, ignoredCandidateCell, out searchExceeded);
        }

        static bool TryFindRowMajorSolutionMissingAnyCell(QueenPuzzleLevel level, int[] requiredCellsToTest, int ignoredCandidateCell, out bool searchExceeded)
        {
            int width = level.Width;
            int rows = level.QueenCount;
            int regionCount = CountDistinctRegions(level.RegionIds);
            var usedCols = new bool[width];
            var usedRegions = new bool[regionCount];
            var cur = new int[rows];
            var requiredColByRow = BuildRequiredColByRow(level);
            int searchedNodes = 0;
            bool exceededLocal = false;

            bool Dfs(int row)
            {
                if (exceededLocal) return false;
                searchedNodes++;
                if (searchedNodes > MaxAlternativeSearchNodes)
                {
                    exceededLocal = true;
                    return false;
                }

                if (row == rows)
                    return AssignmentMissingAnyRequiredCell(level, cur, requiredCellsToTest, ignoredCandidateCell);

                int start = 0;
                int end = width;
                if (requiredColByRow[row] >= 0)
                {
                    start = requiredColByRow[row];
                    end = start + 1;
                }

                for (int col = start; col < end; col++)
                {
                    if (usedCols[col]) continue;
                    int region = level.GetRegion(row, col);
                    if (region < 0 || region >= regionCount || usedRegions[region]) continue;
                    if (ViolatesAdjacentDiagonal(row, col, cur, row)) continue;

                    usedCols[col] = true;
                    usedRegions[region] = true;
                    cur[row] = col;
                    if (Dfs(row + 1)) return true;
                    if (exceededLocal) return false;
                    usedRegions[region] = false;
                    usedCols[col] = false;
                }

                return false;
            }

            bool found = Dfs(0);
            searchExceeded = exceededLocal;
            return found;
        }

        static bool TryFindColMajorSolutionMissingAnyCell(QueenPuzzleLevel level, int[] requiredCellsToTest, int ignoredCandidateCell, out bool searchExceeded)
        {
            int height = level.Height;
            int cols = level.QueenCount;
            int regionCount = CountDistinctRegions(level.RegionIds);
            var usedRows = new bool[height];
            var usedRegions = new bool[regionCount];
            var cur = new int[cols];
            var requiredRowByCol = BuildRequiredRowByCol(level);
            int searchedNodes = 0;
            bool exceededLocal = false;

            bool Dfs(int col)
            {
                if (exceededLocal) return false;
                searchedNodes++;
                if (searchedNodes > MaxAlternativeSearchNodes)
                {
                    exceededLocal = true;
                    return false;
                }

                if (col == cols)
                    return AssignmentMissingAnyRequiredCell(level, cur, requiredCellsToTest, ignoredCandidateCell);

                int start = 0;
                int end = height;
                if (requiredRowByCol[col] >= 0)
                {
                    start = requiredRowByCol[col];
                    end = start + 1;
                }

                for (int row = start; row < end; row++)
                {
                    if (usedRows[row]) continue;
                    int region = level.GetRegion(row, col);
                    if (region < 0 || region >= regionCount || usedRegions[region]) continue;
                    if (ViolatesAdjacentDiagonalColMajor(row, col, cur, col)) continue;

                    usedRows[row] = true;
                    usedRegions[region] = true;
                    cur[col] = row;
                    if (Dfs(col + 1)) return true;
                    if (exceededLocal) return false;
                    usedRegions[region] = false;
                    usedRows[row] = false;
                }

                return false;
            }

            bool found = Dfs(0);
            searchExceeded = exceededLocal;
            return found;
        }

        static bool TryFindRowMajorAlternative(QueenPuzzleLevel level, out int[] alternative, out bool searchExceeded)
        {
            int width = level.Width;
            int rows = level.QueenCount;
            int regionCount = CountDistinctRegions(level.RegionIds);
            var usedCols = new bool[width];
            var usedRegions = new bool[regionCount];
            var cur = new int[rows];
            var requiredColByRow = BuildRequiredColByRow(level);
            int[] foundAlternative = null;
            int searchedNodes = 0;
            bool exceededLocal = false;

            bool Dfs(int row)
            {
                if (exceededLocal) return false;
                searchedNodes++;
                if (searchedNodes > MaxAlternativeSearchNodes)
                {
                    exceededLocal = true;
                    return false;
                }

                if (row == rows)
                {
                    if (SameAssignment(cur, level.QueenColumnsOrRows))
                        return false;

                    foundAlternative = (int[])cur.Clone();
                    return true;
                }

                int start = 0;
                int end = width;
                if (requiredColByRow[row] >= 0)
                {
                    start = requiredColByRow[row];
                    end = start + 1;
                }

                for (int col = start; col < end; col++)
                {
                    if (usedCols[col]) continue;
                    int region = level.GetRegion(row, col);
                    if (region < 0 || region >= regionCount || usedRegions[region]) continue;
                    if (ViolatesAdjacentDiagonal(row, col, cur, row)) continue;

                    usedCols[col] = true;
                    usedRegions[region] = true;
                    cur[row] = col;
                    if (Dfs(row + 1)) return true;
                    if (exceededLocal) return false;
                    usedRegions[region] = false;
                    usedCols[col] = false;
                }

                return false;
            }

            bool found = Dfs(0);
            alternative = foundAlternative;
            searchExceeded = exceededLocal;
            return found;
        }

        static bool TryFindColMajorAlternative(QueenPuzzleLevel level, out int[] alternative, out bool searchExceeded)
        {
            int height = level.Height;
            int cols = level.QueenCount;
            int regionCount = CountDistinctRegions(level.RegionIds);
            var usedRows = new bool[height];
            var usedRegions = new bool[regionCount];
            var cur = new int[cols];
            var requiredRowByCol = BuildRequiredRowByCol(level);
            int[] foundAlternative = null;
            int searchedNodes = 0;
            bool exceededLocal = false;

            bool Dfs(int col)
            {
                if (exceededLocal) return false;
                searchedNodes++;
                if (searchedNodes > MaxAlternativeSearchNodes)
                {
                    exceededLocal = true;
                    return false;
                }

                if (col == cols)
                {
                    if (SameAssignment(cur, level.QueenColumnsOrRows))
                        return false;

                    foundAlternative = (int[])cur.Clone();
                    return true;
                }

                int start = 0;
                int end = height;
                if (requiredRowByCol[col] >= 0)
                {
                    start = requiredRowByCol[col];
                    end = start + 1;
                }

                for (int row = start; row < end; row++)
                {
                    if (usedRows[row]) continue;
                    int region = level.GetRegion(row, col);
                    if (region < 0 || region >= regionCount || usedRegions[region]) continue;
                    if (ViolatesAdjacentDiagonalColMajor(row, col, cur, col)) continue;

                    usedRows[row] = true;
                    usedRegions[region] = true;
                    cur[col] = row;
                    if (Dfs(col + 1)) return true;
                    if (exceededLocal) return false;
                    usedRegions[region] = false;
                    usedRows[row] = false;
                }

                return false;
            }

            bool found = Dfs(0);
            alternative = foundAlternative;
            searchExceeded = exceededLocal;
            return found;
        }

        static int[] BuildRequiredColByRow(QueenPuzzleLevel level)
        {
            var required = new int[level.QueenCount];
            for (int i = 0; i < required.Length; i++) required[i] = -1;

            if (level.FixedQueenCells == null) return required;

            for (int r = 0; r < level.Height && r < level.QueenCount; r++)
            {
                for (int c = 0; c < level.Width; c++)
                {
                    if (!level.FixedQueenCells[r * level.Width + c]) continue;
                    required[r] = c;
                }
            }

            return required;
        }

        static int[] BuildRequiredRowByCol(QueenPuzzleLevel level)
        {
            var required = new int[level.QueenCount];
            for (int i = 0; i < required.Length; i++) required[i] = -1;

            if (level.FixedQueenCells == null) return required;

            for (int c = 0; c < level.Width && c < level.QueenCount; c++)
            {
                for (int r = 0; r < level.Height; r++)
                {
                    if (!level.FixedQueenCells[r * level.Width + c]) continue;
                    required[c] = r;
                }
            }

            return required;
        }

        static bool ViolatesAdjacentDiagonal(int row, int col, int[] previousCols, int count)
        {
            for (int pr = 0; pr < count; pr++)
            {
                int pc = previousCols[pr];
                if (Mathf.Abs(row - pr) == 1 && Mathf.Abs(col - pc) == 1)
                    return true;
            }

            return false;
        }

        static bool ViolatesAdjacentDiagonalColMajor(int row, int col, int[] previousRows, int count)
        {
            for (int pc = 0; pc < count; pc++)
            {
                int pr = previousRows[pc];
                if (Mathf.Abs(row - pr) == 1 && Mathf.Abs(col - pc) == 1)
                    return true;
            }

            return false;
        }

        static bool SameAssignment(int[] a, int[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }

            return true;
        }

        static bool AssignmentMissingAnyRequiredCell(QueenPuzzleLevel level, int[] assignment, int[] requiredCellsToTest, int ignoredCandidateCell)
        {
            for (int i = 0; i < requiredCellsToTest.Length; i++)
            {
                int cell = requiredCellsToTest[i];
                if (cell == ignoredCandidateCell) continue;

                int r = cell / level.Width;
                int c = cell % level.Width;
                bool containsCell = level.OneQueenPerRow
                    ? r >= 0 && r < assignment.Length && assignment[r] == c
                    : c >= 0 && c < assignment.Length && assignment[c] == r;

                if (!containsCell)
                    return true;
            }

            return false;
        }

        static int CountDistinctRegions(int[] ids)
        {
            int max = 0;
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] > max) max = ids[i];
            return max + 1;
        }

        static string BuildFixedNote(QueenPuzzleLevel level, bool unique)
        {
            string minimizationNote = level.InitialFixedQueenCount <= 1
                ? "A single visible clue was enough."
                : $"No smaller visible clue set made the solution unique; using {level.InitialFixedQueenCount} clues.";

            return
                $"Initial fixed clues: {level.InitialFixedQueenCount}\n" +
                $"Solver clue constraints: {level.FixedQueenCount}\n" +
                $"{minimizationNote}\n" +
                (unique
                    ? "Solution is unique with the selected visible clue set."
                    : "Rejected: the allowed fixed clues cannot force a unique solution.");
        }
    }
}
