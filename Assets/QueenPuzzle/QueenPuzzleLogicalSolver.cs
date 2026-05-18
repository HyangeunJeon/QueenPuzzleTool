using System.Collections.Generic;
using UnityEngine;

namespace QueenPuzzle
{
    /// <summary>
    /// Human-style logical solver. It does not search full solution trees.
    /// It repeatedly places a queen when a row, column, or region has exactly one possible cell.
    /// If stuck, the hint finder reveals one or more solution queens and tries again.
    /// </summary>
    public static class QueenPuzzleLogicalSolver
    {
        public const int MaxHintCombinationChecks = 2500;

        public sealed class SolveResult
        {
            public bool Solved;
            public bool Stuck;
            public int PlacedQueens;
            public string Message;
            public int Passes;
            public int GivenHints;
            public int ForcedSingles;
            public int CandidateRemovals;
            public int IntersectionEliminations;
            public int ContradictionEliminations;
            public int ChainSteps;
            public float DifficultyScore;
        }

        public static bool TryFindMinimumHints(
            QueenPuzzleLevel level,
            int maxHints,
            out bool[] hintCells,
            out int hintCount,
            out string note)
        {
            maxHints = Mathf.Clamp(maxHints, 0, level.QueenCount);
            hintCells = BuildFullSolutionHintMap(level);

            MinimizeHints(level, hintCells, out SolveResult finalResult, out int removalAttempts, out int removedHints);
            hintCount = CountHints(hintCells);

            if (hintCount <= maxHints && finalResult.Solved)
            {
                note =
                    $"Initial fixed clues: {hintCount}\n" +
                    $"Logical solver: solved\n" +
                    $"Placed by logic: {finalResult.PlacedQueens}/{level.QueenCount}\n" +
                    $"Logic score: {finalResult.DifficultyScore:F1}\n" +
                    $"Passes: {finalResult.Passes}, singles: {finalResult.ForcedSingles}, chains: {finalResult.ChainSteps}\n" +
                    $"Eliminations: {finalResult.CandidateRemovals} total, {finalResult.IntersectionEliminations} intersection, {finalResult.ContradictionEliminations} contradiction\n" +
                    $"Hint minimization: removed {removedHints}, attempts {removalAttempts}";
                return true;
            }

            note =
                $"Logical solver rejected map.\n" +
                $"Minimized hints: {hintCount}, allowed max: {maxHints}\n" +
                $"Hint minimization: removed {removedHints}, attempts {removalAttempts}\n" +
                finalResult.Message;
            hintCells = new bool[level.Width * level.Height];
            hintCount = 0;
            return false;
        }

        public static bool CanSolveLogically(QueenPuzzleLevel level, bool[] hintCells, out SolveResult result)
        {
            result = SolveWithHints(level, hintCells);
            return result.Solved;
        }

        public static bool TryRemoveHint(QueenPuzzleLevel level, bool[] hintCells, int hintCell, out SolveResult result)
        {
            result = null;
            if (hintCells == null || hintCell < 0 || hintCell >= hintCells.Length || !hintCells[hintCell])
                return false;

            hintCells[hintCell] = false;
            if (CanSolveLogically(level, hintCells, out result))
                return true;

            hintCells[hintCell] = true;
            return false;
        }

        public static void MinimizeHints(QueenPuzzleLevel level, bool[] hintCells, out SolveResult finalResult, out int removalAttempts, out int removedHints)
        {
            removalAttempts = 0;
            removedHints = 0;

            if (hintCells == null)
            {
                hintCells = new bool[level.Width * level.Height];
            }

            bool changed;
            do
            {
                changed = false;
                int[] order = BuildHintRemovalOrder(level, hintCells);
                for (int i = 0; i < order.Length; i++)
                {
                    int cell = order[i];
                    if (!hintCells[cell]) continue;

                    removalAttempts++;
                    if (TryRemoveHint(level, hintCells, cell, out _))
                    {
                        removedHints++;
                        changed = true;
                    }
                }
            } while (changed);

            CanSolveLogically(level, hintCells, out finalResult);
        }

        public static SolveResult SolveWithHints(QueenPuzzleLevel level, bool[] hintCells)
        {
            var placed = new bool[level.Width * level.Height];
            var candidates = new bool[level.Width * level.Height];
            for (int i = 0; i < candidates.Length; i++)
                candidates[i] = true;

            int placedCount = 0;
            var log = new SolveResult();

            if (hintCells != null)
            {
                for (int i = 0; i < hintCells.Length && i < placed.Length; i++)
                {
                    if (!hintCells[i]) continue;
                    log.GivenHints++;
                    int r = i / level.Width;
                    int c = i % level.Width;
                    if (!level.IsQueen(r, c))
                    {
                        return new SolveResult
                        {
                            Solved = false,
                            Stuck = true,
                            PlacedQueens = placedCount,
                            Message = "A hint is not part of the target solution."
                        };
                    }

                    PlaceQueenAndPropagate(level, placed, candidates, i, ref placedCount, log);
                }
            }

            for (int pass = 0; pass < 200; pass++)
            {
                log.Passes = pass + 1;
                if (placedCount >= level.QueenCount)
                {
                    log.Solved = AllPlacedQueensMatchSolution(level, placed);
                    log.Stuck = false;
                    log.PlacedQueens = placedCount;
                    log.Message = "Solved by logical propagation.";
                    log.DifficultyScore = CalculateLogicalDifficultyScore(log);
                    return log;
                }

                bool changed = false;
                var forced = new HashSet<int>();

                if (!CollectForcedSingles(level, placed, candidates, forced, out string singleError))
                {
                    return new SolveResult
                    {
                        Solved = false,
                        Stuck = true,
                        PlacedQueens = placedCount,
                        Message = singleError
                    };
                }

                foreach (int cell in forced)
                {
                    if (placed[cell]) continue;
                    int r = cell / level.Width;
                    int c = cell % level.Width;
                    if (!level.IsQueen(r, c))
                    {
                        return new SolveResult
                        {
                            Solved = false,
                            Stuck = true,
                            PlacedQueens = placedCount,
                            Message = "A logical single points to a different solution."
                        };
                    }

                    PlaceQueenAndPropagate(level, placed, candidates, cell, ref placedCount, log);
                    log.ForcedSingles++;
                    log.ChainSteps++;
                    changed = true;
                }

                if (changed)
                    continue;

                if (ApplyIntersectionEliminations(level, placed, candidates, log))
                {
                    log.ChainSteps++;
                    continue;
                }

                if (ApplyOneStepContradictionEliminations(level, placed, candidates, log))
                {
                    log.ChainSteps++;
                    continue;
                }
            }

            log.Solved = false;
            log.Stuck = true;
            log.PlacedQueens = placedCount;
            log.Message = $"Stuck after placing {placedCount}/{level.QueenCount} queens.";
            log.DifficultyScore = CalculateLogicalDifficultyScore(log);
            return log;
        }

        static bool TryFindHintCombination(
            QueenPuzzleLevel level,
            int[] solutionCells,
            int targetCount,
            int start,
            int depth,
            int[] chosen,
            ref int checkedCombinations,
            out bool[] hintCells,
            out int hintCount,
            out string note)
        {
            if (depth == targetCount)
            {
                checkedCombinations++;
                var hints = new bool[level.Width * level.Height];
                for (int i = 0; i < chosen.Length; i++)
                    hints[chosen[i]] = true;

                SolveResult result = SolveWithHints(level, hints);
                if (result.Solved)
                {
                    hintCells = hints;
                    hintCount = targetCount;
                    note =
                        $"Initial fixed clues: {hintCount}\n" +
                        $"Logical solver: solved\n" +
                        $"Placed by logic: {result.PlacedQueens}/{level.QueenCount}\n" +
                        $"Checked hint combinations: {checkedCombinations}";
                    return true;
                }

                hintCells = null;
                hintCount = 0;
                note = null;
                return false;
            }

            if (checkedCombinations >= MaxHintCombinationChecks)
            {
                hintCells = null;
                hintCount = 0;
                note = null;
                return false;
            }

            int remaining = targetCount - depth;
            int maxStart = solutionCells.Length - remaining;
            for (int i = start; i <= maxStart; i++)
            {
                chosen[depth] = solutionCells[i];
                if (TryFindHintCombination(level, solutionCells, targetCount, i + 1, depth + 1, chosen, ref checkedCombinations, out hintCells, out hintCount, out note))
                    return true;
            }

            hintCells = null;
            hintCount = 0;
            note = null;
            return false;
        }

        static bool[] BuildFullSolutionHintMap(QueenPuzzleLevel level)
        {
            var hints = new bool[level.Width * level.Height];
            int[] solutionCells = BuildSolutionCellIndices(level);
            for (int i = 0; i < solutionCells.Length; i++)
                hints[solutionCells[i]] = true;
            return hints;
        }

        static int CountHints(bool[] hintCells)
        {
            if (hintCells == null) return 0;
            int count = 0;
            for (int i = 0; i < hintCells.Length; i++)
                if (hintCells[i]) count++;
            return count;
        }

        static int[] BuildHintRemovalOrder(QueenPuzzleLevel level, bool[] hintCells)
        {
            int count = CountHints(hintCells);
            var cells = new int[count];
            var scores = new float[count];
            int p = 0;

            int regionCount = CountDistinctRegions(level.RegionIds);
            var regionSizes = new int[regionCount];
            for (int r = 0; r < level.Height; r++)
            {
                for (int c = 0; c < level.Width; c++)
                {
                    int region = level.GetRegion(r, c);
                    if (region >= 0 && region < regionSizes.Length)
                        regionSizes[region]++;
                }
            }

            for (int i = 0; i < hintCells.Length; i++)
            {
                if (!hintCells[i]) continue;
                cells[p] = i;
                scores[p] = RemovalPriorityScore(level, i, regionSizes);
                p++;
            }

            // Higher score = less likely to be essential, so try removing it first.
            for (int i = 0; i < cells.Length - 1; i++)
            {
                int best = i;
                for (int j = i + 1; j < cells.Length; j++)
                {
                    if (scores[j] > scores[best])
                        best = j;
                }

                if (best == i) continue;
                (cells[i], cells[best]) = (cells[best], cells[i]);
                (scores[i], scores[best]) = (scores[best], scores[i]);
            }

            return cells;
        }

        static float RemovalPriorityScore(QueenPuzzleLevel level, int cell, int[] regionSizes)
        {
            int r = cell / level.Width;
            int c = cell % level.Width;
            int region = level.GetRegion(r, c);
            int regionSize = region >= 0 && region < regionSizes.Length ? regionSizes[region] : 1;

            int adjacentSolutionQueens = 0;
            for (int dr = -1; dr <= 1; dr++)
            {
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0) continue;
                    int rr = r + dr;
                    int cc = c + dc;
                    if (rr < 0 || rr >= level.Height || cc < 0 || cc >= level.Width) continue;
                    if (level.IsQueen(rr, cc))
                        adjacentSolutionQueens++;
                }
            }

            // Larger regions usually provide weaker direct information, so try removing them earlier.
            // Adjacent solution relationships are more constraining, so keep those clues a bit longer.
            return regionSize - adjacentSolutionQueens * 1.5f;
        }

        static bool[] BuildCandidateMap(QueenPuzzleLevel level, bool[] placed)
        {
            var candidates = new bool[level.Width * level.Height];
            var usedRows = new bool[level.Height];
            var usedCols = new bool[level.Width];
            int regionCount = CountDistinctRegions(level.RegionIds);
            var usedRegions = new bool[regionCount];

            for (int i = 0; i < placed.Length; i++)
            {
                if (!placed[i]) continue;
                int r = i / level.Width;
                int c = i % level.Width;
                usedRows[r] = true;
                usedCols[c] = true;
                int region = level.GetRegion(r, c);
                if (region >= 0 && region < usedRegions.Length)
                    usedRegions[region] = true;
            }

            for (int r = 0; r < level.Height; r++)
            {
                for (int c = 0; c < level.Width; c++)
                {
                    int idx = r * level.Width + c;
                    if (placed[idx]) continue;
                    if (usedRows[r] || usedCols[c]) continue;
                    int region = level.GetRegion(r, c);
                    if (region < 0 || region >= usedRegions.Length || usedRegions[region]) continue;
                    if (AdjacentToPlacedQueen(level, placed, r, c)) continue;
                    candidates[idx] = true;
                }
            }

            return candidates;
        }

        static void PlaceQueenAndPropagate(QueenPuzzleLevel level, bool[] placed, bool[] candidates, int cell, ref int placedCount, SolveResult log)
        {
            if (placed[cell]) return;

            placed[cell] = true;
            placedCount++;
            candidates[cell] = false;

            int row = cell / level.Width;
            int col = cell % level.Width;
            int region = level.GetRegion(row, col);

            for (int c = 0; c < level.Width; c++)
                RemoveCandidate(candidates, row * level.Width + c, log);

            for (int r = 0; r < level.Height; r++)
                RemoveCandidate(candidates, r * level.Width + col, log);

            for (int r = 0; r < level.Height; r++)
                for (int c = 0; c < level.Width; c++)
                    if (level.GetRegion(r, c) == region)
                        RemoveCandidate(candidates, r * level.Width + c, log);

            for (int dr = -1; dr <= 1; dr++)
            {
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0) continue;
                    int rr = row + dr;
                    int cc = col + dc;
                    if (rr < 0 || rr >= level.Height || cc < 0 || cc >= level.Width) continue;
                    RemoveCandidate(candidates, rr * level.Width + cc, log);
                }
            }
        }

        static bool RemoveCandidate(bool[] candidates, int index, SolveResult log)
        {
            if (index < 0 || index >= candidates.Length || !candidates[index])
                return false;

            candidates[index] = false;
            if (log != null)
                log.CandidateRemovals++;
            return true;
        }

        static bool CollectForcedSingles(QueenPuzzleLevel level, bool[] placed, bool[] candidates, HashSet<int> forced, out string error)
        {
            if (!CollectSingleCandidatesByRows(level, placed, candidates, forced, out error))
                return false;
            if (!CollectSingleCandidatesByCols(level, placed, candidates, forced, out error))
                return false;
            if (!CollectSingleCandidatesByRegions(level, placed, candidates, forced, out error))
                return false;

            error = null;
            return true;
        }

        static bool ApplyIntersectionEliminations(QueenPuzzleLevel level, bool[] placed, bool[] candidates, SolveResult log)
        {
            bool changed = false;
            int regionCount = CountDistinctRegions(level.RegionIds);

            for (int region = 0; region < regionCount; region++)
            {
                if (UnitHasPlacedQueenInRegion(level, placed, region)) continue;
                if (TryGetCandidateLineInRegion(level, candidates, region, out int sameRow, out int sameCol))
                {
                    if (sameRow >= 0)
                    {
                        for (int c = 0; c < level.Width; c++)
                        {
                            if (level.GetRegion(sameRow, c) == region) continue;
                            int idx = sameRow * level.Width + c;
                            if (!candidates[idx]) continue;
                            if (RemoveCandidate(candidates, idx, log))
                            {
                                log.IntersectionEliminations++;
                                changed = true;
                            }
                        }
                    }

                    if (sameCol >= 0)
                    {
                        for (int r = 0; r < level.Height; r++)
                        {
                            if (level.GetRegion(r, sameCol) == region) continue;
                            int idx = r * level.Width + sameCol;
                            if (!candidates[idx]) continue;
                            if (RemoveCandidate(candidates, idx, log))
                            {
                                log.IntersectionEliminations++;
                                changed = true;
                            }
                        }
                    }
                }
            }

            for (int row = 0; row < level.Height && row < level.QueenCount; row++)
            {
                if (UnitHasPlacedQueenInRow(level, placed, row)) continue;
                int sameRegion = GetSingleRegionForRowCandidates(level, candidates, row);
                if (sameRegion < 0) continue;

                for (int r = 0; r < level.Height; r++)
                {
                    if (r == row) continue;
                    for (int c = 0; c < level.Width; c++)
                    {
                        if (level.GetRegion(r, c) != sameRegion) continue;
                        int idx = r * level.Width + c;
                        if (!candidates[idx]) continue;
                        if (RemoveCandidate(candidates, idx, log))
                        {
                            log.IntersectionEliminations++;
                            changed = true;
                        }
                    }
                }
            }

            for (int col = 0; col < level.Width && col < level.QueenCount; col++)
            {
                if (UnitHasPlacedQueenInCol(level, placed, col)) continue;
                int sameRegion = GetSingleRegionForColCandidates(level, candidates, col);
                if (sameRegion < 0) continue;

                for (int r = 0; r < level.Height; r++)
                {
                    for (int c = 0; c < level.Width; c++)
                    {
                        if (c == col) continue;
                        if (level.GetRegion(r, c) != sameRegion) continue;
                        int idx = r * level.Width + c;
                        if (!candidates[idx]) continue;
                        if (RemoveCandidate(candidates, idx, log))
                        {
                            log.IntersectionEliminations++;
                            changed = true;
                        }
                    }
                }
            }

            return changed;
        }

        static bool ApplyOneStepContradictionEliminations(QueenPuzzleLevel level, bool[] placed, bool[] candidates, SolveResult log)
        {
            bool changed = false;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (!candidates[i]) continue;

                var placedCopy = (bool[])placed.Clone();
                var candidateCopy = (bool[])candidates.Clone();
                int count = CountPlaced(placedCopy);
                PlaceQueenAndPropagate(level, placedCopy, candidateCopy, i, ref count, null);

                if (HasUnitWithNoCandidate(level, placedCopy, candidateCopy))
                {
                    if (RemoveCandidate(candidates, i, log))
                    {
                        log.ContradictionEliminations++;
                        changed = true;
                    }
                }
            }

            return changed;
        }

        static bool TryGetCandidateLineInRegion(QueenPuzzleLevel level, bool[] candidates, int region, out int sameRow, out int sameCol)
        {
            sameRow = -1;
            sameCol = -1;
            bool hasCandidate = false;
            bool rowMixed = false;
            bool colMixed = false;

            for (int r = 0; r < level.Height; r++)
            {
                for (int c = 0; c < level.Width; c++)
                {
                    if (level.GetRegion(r, c) != region) continue;
                    int idx = r * level.Width + c;
                    if (!candidates[idx]) continue;

                    if (!hasCandidate)
                    {
                        sameRow = r;
                        sameCol = c;
                        hasCandidate = true;
                    }
                    else
                    {
                        if (sameRow != r) rowMixed = true;
                        if (sameCol != c) colMixed = true;
                    }
                }
            }

            if (!hasCandidate) return false;
            if (rowMixed) sameRow = -1;
            if (colMixed) sameCol = -1;
            return sameRow >= 0 || sameCol >= 0;
        }

        static int GetSingleRegionForRowCandidates(QueenPuzzleLevel level, bool[] candidates, int row)
        {
            int found = -1;
            for (int c = 0; c < level.Width; c++)
            {
                int idx = row * level.Width + c;
                if (!candidates[idx]) continue;
                int region = level.GetRegion(row, c);
                if (found < 0) found = region;
                else if (found != region) return -1;
            }
            return found;
        }

        static int GetSingleRegionForColCandidates(QueenPuzzleLevel level, bool[] candidates, int col)
        {
            int found = -1;
            for (int r = 0; r < level.Height; r++)
            {
                int idx = r * level.Width + col;
                if (!candidates[idx]) continue;
                int region = level.GetRegion(r, col);
                if (found < 0) found = region;
                else if (found != region) return -1;
            }
            return found;
        }

        static bool HasUnitWithNoCandidate(QueenPuzzleLevel level, bool[] placed, bool[] candidates)
        {
            for (int r = 0; r < level.Height && r < level.QueenCount; r++)
                if (!UnitHasPlacedQueenInRow(level, placed, r) && FindSingleCandidateInRow(level, candidates, r) == -1)
                    return true;

            for (int c = 0; c < level.Width && c < level.QueenCount; c++)
                if (!UnitHasPlacedQueenInCol(level, placed, c) && FindSingleCandidateInCol(level, candidates, c) == -1)
                    return true;

            int regionCount = CountDistinctRegions(level.RegionIds);
            for (int region = 0; region < regionCount; region++)
                if (!UnitHasPlacedQueenInRegion(level, placed, region) && FindSingleCandidateInRegion(level, candidates, region) == -1)
                    return true;

            return false;
        }

        static int CountPlaced(bool[] placed)
        {
            int count = 0;
            for (int i = 0; i < placed.Length; i++)
                if (placed[i]) count++;
            return count;
        }

        static bool CollectSingleCandidatesByRows(QueenPuzzleLevel level, bool[] placed, bool[] candidates, HashSet<int> forced, out string error)
        {
            error = null;
            for (int r = 0; r < level.Height && r < level.QueenCount; r++)
            {
                if (UnitHasPlacedQueenInRow(level, placed, r)) continue;
                int single = FindSingleCandidateInRow(level, candidates, r);
                if (single == -1)
                {
                    error = $"Row {r} has no candidate.";
                    return false;
                }
                if (single >= 0)
                    forced.Add(single);
            }
            return true;
        }

        static bool CollectSingleCandidatesByCols(QueenPuzzleLevel level, bool[] placed, bool[] candidates, HashSet<int> forced, out string error)
        {
            error = null;
            for (int c = 0; c < level.Width && c < level.QueenCount; c++)
            {
                if (UnitHasPlacedQueenInCol(level, placed, c)) continue;
                int single = FindSingleCandidateInCol(level, candidates, c);
                if (single == -1)
                {
                    error = $"Column {c} has no candidate.";
                    return false;
                }
                if (single >= 0)
                    forced.Add(single);
            }
            return true;
        }

        static bool CollectSingleCandidatesByRegions(QueenPuzzleLevel level, bool[] placed, bool[] candidates, HashSet<int> forced, out string error)
        {
            error = null;
            int regionCount = CountDistinctRegions(level.RegionIds);
            for (int region = 0; region < regionCount; region++)
            {
                if (UnitHasPlacedQueenInRegion(level, placed, region)) continue;
                int single = FindSingleCandidateInRegion(level, candidates, region);
                if (single == -1)
                {
                    error = $"Region {region} has no candidate.";
                    return false;
                }
                if (single >= 0)
                    forced.Add(single);
            }
            return true;
        }

        static int FindSingleCandidateInRow(QueenPuzzleLevel level, bool[] candidates, int row)
        {
            int found = -1;
            for (int c = 0; c < level.Width; c++)
            {
                int idx = row * level.Width + c;
                if (!candidates[idx]) continue;
                if (found >= 0) return -2;
                found = idx;
            }
            return found >= 0 ? found : -1;
        }

        static int FindSingleCandidateInCol(QueenPuzzleLevel level, bool[] candidates, int col)
        {
            int found = -1;
            for (int r = 0; r < level.Height; r++)
            {
                int idx = r * level.Width + col;
                if (!candidates[idx]) continue;
                if (found >= 0) return -2;
                found = idx;
            }
            return found >= 0 ? found : -1;
        }

        static int FindSingleCandidateInRegion(QueenPuzzleLevel level, bool[] candidates, int region)
        {
            int found = -1;
            for (int r = 0; r < level.Height; r++)
            {
                for (int c = 0; c < level.Width; c++)
                {
                    if (level.GetRegion(r, c) != region) continue;
                    int idx = r * level.Width + c;
                    if (!candidates[idx]) continue;
                    if (found >= 0) return -2;
                    found = idx;
                }
            }
            return found >= 0 ? found : -1;
        }

        static bool UnitHasPlacedQueenInRow(QueenPuzzleLevel level, bool[] placed, int row)
        {
            for (int c = 0; c < level.Width; c++)
                if (placed[row * level.Width + c]) return true;
            return false;
        }

        static bool UnitHasPlacedQueenInCol(QueenPuzzleLevel level, bool[] placed, int col)
        {
            for (int r = 0; r < level.Height; r++)
                if (placed[r * level.Width + col]) return true;
            return false;
        }

        static bool UnitHasPlacedQueenInRegion(QueenPuzzleLevel level, bool[] placed, int region)
        {
            for (int r = 0; r < level.Height; r++)
                for (int c = 0; c < level.Width; c++)
                    if (level.GetRegion(r, c) == region && placed[r * level.Width + c]) return true;
            return false;
        }

        static bool AdjacentToPlacedQueen(QueenPuzzleLevel level, bool[] placed, int row, int col)
        {
            for (int dr = -1; dr <= 1; dr++)
            {
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0) continue;
                    int rr = row + dr;
                    int cc = col + dc;
                    if (rr < 0 || rr >= level.Height || cc < 0 || cc >= level.Width) continue;
                    if (placed[rr * level.Width + cc]) return true;
                }
            }
            return false;
        }

        static bool AllPlacedQueensMatchSolution(QueenPuzzleLevel level, bool[] placed)
        {
            int count = 0;
            for (int r = 0; r < level.Height; r++)
            {
                for (int c = 0; c < level.Width; c++)
                {
                    bool p = placed[r * level.Width + c];
                    if (!p) continue;
                    count++;
                    if (!level.IsQueen(r, c)) return false;
                }
            }
            return count == level.QueenCount;
        }

        public static float CalculateLogicalDifficultyScore(SolveResult result)
        {
            if (result == null) return 0f;

            float score = 0f;
            score += result.Passes * 0.8f;
            score += result.ForcedSingles * 0.35f;
            score += result.ChainSteps * 1.2f;
            score += result.IntersectionEliminations * 0.9f;
            score += result.ContradictionEliminations * 1.8f;
            score += Mathf.Max(0, result.CandidateRemovals - result.ForcedSingles * 4) * 0.04f;
            score -= result.GivenHints * 1.5f;
            return Mathf.Max(0f, score);
        }

        static int[] BuildSolutionCellIndices(QueenPuzzleLevel level)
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

        static int CountDistinctRegions(int[] ids)
        {
            int max = 0;
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] > max) max = ids[i];
            return max + 1;
        }
    }
}
