using System;
using UnityEngine;

namespace QueenPuzzle
{
    /// <summary>Validates input, generates a solution, partitions regions, and prepares level data.</summary>
    public static class QueenPuzzleLevelGenerator
    {
        public const int MaxGenerationAttempts = 50;
        const int MinStructuralRetryAttempts = 24;
        const int RegionVariantsPerSolution = 8;

        public static bool TryGenerate(int width, int height, int regionCount, int randomSeed, out QueenPuzzleLevel level, out string error)
        {
            return TryGenerate(width, height, regionCount, randomSeed, QueenPuzzleUniquenessFixer.DefaultMaxFixedQueens, RegionGrowthStyle.Random, out level, out error);
        }

        public static bool TryGenerate(int width, int height, int regionCount, int randomSeed, int maxFixedQueens, out QueenPuzzleLevel level, out string error)
        {
            return TryGenerate(width, height, regionCount, randomSeed, maxFixedQueens, RegionGrowthStyle.Random, out level, out error);
        }

        public static bool TryGenerate(int width, int height, int regionCount, int randomSeed, int maxFixedQueens, RegionGrowthStyle growthStyle, out QueenPuzzleLevel level, out string error)
        {
            level = null;
            error = null;

            if (width < 1 || height < 1)
            {
                error = "Width and height must be at least 1.";
                return false;
            }

            int cells = width * height;
            if (regionCount < 1 || regionCount > cells)
            {
                error = $"Region count must be from 1 to {cells}.";
                return false;
            }

            int queenCount = Mathf.Min(width, height);
            bool shouldForceUniqueness = regionCount == queenCount;
            string lastRejectReason = null;

            for (int attempt = 0; attempt < MaxGenerationAttempts; attempt++)
            {
                int seed = randomSeed ^ ((attempt + 1) * 73856093);
                var rng = new System.Random(seed);
                if (!TryBuildSolutionSkeleton(width, height, queenCount, rng, out var skeleton, out int[] primaryAssignment, out bool rowMajor, out string candidateError))
                {
                    lastRejectReason = candidateError;
                    continue;
                }

                QueenPuzzleLevel bestCandidate = null;
                float bestScore = float.MaxValue;

                for (int variant = 0; variant < RegionVariantsPerSolution; variant++)
                {
                    int variantSeed = seed ^ ((variant + 1) * 19349663);
                    var variantRng = new System.Random(variantSeed);
                    RegionGrowthStyle attemptStyle = ResolveGrowthStyle(growthStyle, variantRng, attempt + variant);
                    QueenPuzzleLevel candidate = CloneSolutionSkeleton(skeleton);
                    FillRegions(candidate, regionCount, queenCount, primaryAssignment, rowMajor, attemptStyle, variantRng);

                    if (regionCount == queenCount && !QueenPuzzleRules.VerifyOneQueenPerRegion(candidate, out string regionErr))
                    {
                        lastRejectReason = "Internal error (regions): " + regionErr;
                        continue;
                    }

                    if (!TryPrepareLogicalCandidate(candidate, shouldForceUniqueness, maxFixedQueens, cells, queenCount, attempt, variantRng, out float candidateScore, out string rejectReason))
                    {
                        lastRejectReason = rejectReason;
                        continue;
                    }

                    if (!QueenPuzzleRules.VerifyPlacement(candidate, out string verifyErr))
                    {
                        lastRejectReason = "Internal error: " + verifyErr;
                        continue;
                    }

                    if (candidateScore < bestScore)
                    {
                        bestCandidate = candidate;
                        bestScore = candidateScore;
                    }
                }

                if (bestCandidate != null)
                {
                    bestCandidate.PartitionNote += $"\nSelected best of {RegionVariantsPerSolution} region variants. Structure score: {bestScore:F1}";
                    level = bestCandidate;
                    return true;
                }
            }

            error =
                $"Could not generate a unique puzzle with <= {maxFixedQueens} internal fixed constraints after {MaxGenerationAttempts} attempts." +
                (string.IsNullOrEmpty(lastRejectReason) ? string.Empty : "\nLast rejected map: " + lastRejectReason);
            return false;
        }

        static RegionGrowthStyle ResolveGrowthStyle(RegionGrowthStyle style, System.Random rng, int attempt)
        {
            if (style != RegionGrowthStyle.Random)
            {
                if (attempt >= 2 && attempt < MinStructuralRetryAttempts && rng.NextDouble() < 0.45)
                    return RegionGrowthStyle.LogicSmall;
                return style;
            }

            if (attempt >= 2 && attempt < MinStructuralRetryAttempts && rng.NextDouble() < 0.55)
                return RegionGrowthStyle.LogicSmall;

            return (RegionGrowthStyle)rng.Next(1, 5);
        }

        static bool TryBuildSolutionSkeleton(int width, int height, int queenCount, System.Random rng, out QueenPuzzleLevel level, out int[] primaryAssignment, out bool rowMajor, out string error)
        {
            level = null;
            primaryAssignment = null;
            error = null;

            rowMajor = height <= width;
            if (rowMajor)
            {
                if (!QueenSolutionGenerator.TryGenerateRowMajor(width, height, rng, out primaryAssignment))
                {
                    error = "Could not find a valid solution. Try a different size.";
                    return false;
                }

                level = new QueenPuzzleLevel
                {
                    Width = width,
                    Height = height,
                    QueenCount = queenCount,
                    OneQueenPerRow = true,
                    QueenColumnsOrRows = primaryAssignment,
                    PartitionNote = null
                };
            }
            else
            {
                if (!QueenSolutionGenerator.TryGenerateColMajor(width, height, rng, out primaryAssignment))
                {
                    error = "Could not find a valid solution. Try a different size.";
                    return false;
                }

                level = new QueenPuzzleLevel
                {
                    Width = width,
                    Height = height,
                    QueenCount = queenCount,
                    OneQueenPerRow = false,
                    QueenColumnsOrRows = primaryAssignment,
                    PartitionNote = null
                };
            }

            return true;
        }

        static QueenPuzzleLevel CloneSolutionSkeleton(QueenPuzzleLevel source)
        {
            return new QueenPuzzleLevel
            {
                Width = source.Width,
                Height = source.Height,
                QueenCount = source.QueenCount,
                OneQueenPerRow = source.OneQueenPerRow,
                QueenColumnsOrRows = (int[])source.QueenColumnsOrRows.Clone(),
                PartitionNote = null
            };
        }

        static void FillRegions(QueenPuzzleLevel level, int regionCount, int queenCount, int[] primaryAssignment, bool rowMajor, RegionGrowthStyle growthStyle, System.Random rng)
        {
            int width = level.Width;
            int height = level.Height;

            if (regionCount == queenCount)
            {
                var queenCells = new int[queenCount];
                if (rowMajor)
                {
                    for (int r = 0; r < height; r++)
                        queenCells[r] = r * width + primaryAssignment[r];
                }
                else
                {
                    for (int c = 0; c < width; c++)
                        queenCells[c] = primaryAssignment[c] * width + c;
                }

                level.RegionIds = RegionPartitioner.BuildRegionsFromQueens(width, height, queenCells, growthStyle, rng);
                level.PartitionNote =
                    $"One queen per colored region.\n(region count = queen count).\nRegion style: {growthStyle}";
            }
            else
            {
                level.RegionIds = RegionPartitioner.BuildRegions(width, height, regionCount, rng);
                level.PartitionNote =
                    "Region count differs from queen count.\n" +
                    "Some regions may have 0 or 2+ queens (not one-per-region).";
            }
        }

        static bool TryPrepareLogicalCandidate(
            QueenPuzzleLevel candidate,
            bool shouldForceUniqueness,
            int maxFixedQueens,
            int cells,
            int queenCount,
            int attempt,
            System.Random rng,
            out float score,
            out string rejectReason)
        {
            score = 0f;
            rejectReason = null;

            if (!shouldForceUniqueness)
            {
                candidate.FixedQueenCells = new bool[cells];
                candidate.InitialFixedQueenCells = new bool[cells];
                candidate.FixedQueenCount = 0;
                candidate.InitialFixedQueenCount = 0;
                return true;
            }

            var emptyHints = new bool[cells];
            QueenPuzzleLogicalSolver.SolveResult noHintResult =
                QueenPuzzleLogicalSolver.SolveWithHints(candidate, emptyHints);
            RegionStats stats = AnalyzeRegionSizes(candidate);

            if (noHintResult.Solved)
            {
                candidate.FixedQueenCells = emptyHints;
                candidate.FixedQueenCount = 0;
                candidate.InitialFixedQueenCells = emptyHints;
                candidate.InitialFixedQueenCount = 0;
                candidate.PartitionNote += "\n" + BuildStructureNote("Solved without starting hints.", noHintResult, stats);
                score = ScoreCandidate(0, noHintResult, stats);
                return true;
            }

            if (ShouldRetryStructureBeforeHints(noHintResult, stats, queenCount, attempt, rng, out string structuralReason))
            {
                rejectReason = structuralReason;
                return false;
            }

            if (!QueenPuzzleLogicalSolver.TryFindMinimumHints(candidate, maxFixedQueens, out bool[] hintCells, out int hintCount, out string fixedNote))
            {
                rejectReason = fixedNote;
                return false;
            }

            candidate.FixedQueenCells = hintCells;
            candidate.FixedQueenCount = hintCount;
            candidate.InitialFixedQueenCells = hintCells;
            candidate.InitialFixedQueenCount = hintCount;
            candidate.PartitionNote += "\n" + BuildStructureNote("Used hints after comparing region variants.", noHintResult, stats);
            candidate.PartitionNote += "\n" + fixedNote;
            score = ScoreCandidate(hintCount, noHintResult, stats);
            return true;
        }

        static float ScoreCandidate(int hintCount, QueenPuzzleLogicalSolver.SolveResult noHintResult, RegionStats stats)
        {
            float score = hintCount * 100f;
            score -= stats.Singles * 8f;
            score -= stats.Twos * 5f;
            score -= noHintResult.ChainSteps * 4f;
            score -= noHintResult.ForcedSingles * 2f;
            score += noHintResult.Stuck ? 20f : 0f;
            score += noHintResult.PlacedQueens <= 1 ? 20f : 0f;
            return score;
        }

        sealed class RegionStats
        {
            public int Singles;
            public int Twos;
            public int SmallRegions;
            public int RegionCount;
        }

        static RegionStats AnalyzeRegionSizes(QueenPuzzleLevel level)
        {
            int regionCount = 0;
            for (int i = 0; i < level.RegionIds.Length; i++)
                if (level.RegionIds[i] + 1 > regionCount) regionCount = level.RegionIds[i] + 1;

            var sizes = new int[regionCount];
            for (int i = 0; i < level.RegionIds.Length; i++)
            {
                int id = level.RegionIds[i];
                if (id >= 0 && id < sizes.Length)
                    sizes[id]++;
            }

            var stats = new RegionStats { RegionCount = regionCount };
            for (int i = 0; i < sizes.Length; i++)
            {
                if (sizes[i] == 1) stats.Singles++;
                if (sizes[i] == 2) stats.Twos++;
                if (sizes[i] <= 2) stats.SmallRegions++;
            }

            return stats;
        }

        static bool ShouldRetryStructureBeforeHints(
            QueenPuzzleLogicalSolver.SolveResult noHintResult,
            RegionStats stats,
            int queenCount,
            int attempt,
            System.Random rng,
            out string reason)
        {
            reason = null;

            if (attempt >= MinStructuralRetryAttempts)
                return false;

            int wantedSmallRegions = Mathf.Max(1, queenCount / 4);
            bool lacksSmallRegions = stats.SmallRegions < wantedSmallRegions;
            bool lacksChainStarters = noHintResult.ChainSteps < 2 && noHintResult.PlacedQueens < queenCount;
            bool earlyDeadlock = noHintResult.PlacedQueens <= Mathf.Max(1, queenCount / 3);

            if (!lacksSmallRegions && !lacksChainStarters && !earlyDeadlock)
                return false;

            // Keep variety: not every rejected map is forced into many tiny regions.
            if (attempt > 8 && rng.NextDouble() < 0.25)
                return false;

            reason = BuildStructureNote("Rejected before hints; retrying region structure.", noHintResult, stats);
            return true;
        }

        static string BuildStructureNote(string header, QueenPuzzleLogicalSolver.SolveResult noHintResult, RegionStats stats)
        {
            return
                header + "\n" +
                $"No-hint solver: {(noHintResult.Solved ? "solved" : "stuck")} after {noHintResult.PlacedQueens} queens, chains {noHintResult.ChainSteps}, passes {noHintResult.Passes}\n" +
                $"Small regions: 1-cell {stats.Singles}, 2-cell {stats.Twos}, total tiny {stats.SmallRegions}/{stats.RegionCount}";
        }
    }
}
