using UnityEngine;

namespace QueenPuzzle
{
    public enum PuzzleDifficultyTier
    {
        Normal,
        Hard
    }

    /// <summary>Difficulty is based on the logical solver's actual solving trace.</summary>
    public static class DifficultyEstimator
    {
        public const float HardMinLogicScore = 12f;

        public sealed class DifficultyReport
        {
            public PuzzleDifficultyTier Tier;
            public int Width;
            public int Height;
            public int RegionCount;
            public int HintCount;
            public float LogicScore;
            public int Chains;
            public int Steps;
            public int Eliminations;
            public int Deadlocks;
            public int Passes;
            public int PropagationIterations;
            public int ContradictionRemovals;
            public int IntersectionRemovals;
            public bool Solved;
            public string SolverMessage;
        }

        public static PuzzleDifficultyTier Estimate(QueenPuzzleLevel level, out string detail)
        {
            DifficultyReport report = Analyze(level);
            detail = FormatSummary(report);
            return report.Tier;
        }

        public static DifficultyReport Analyze(QueenPuzzleLevel level)
        {
            QueenPuzzleLogicalSolver.SolveResult result =
                QueenPuzzleLogicalSolver.SolveWithHints(level, level.InitialFixedQueenCells);
            float score = result.DifficultyScore;
            PuzzleDifficultyTier tier = score >= HardMinLogicScore
                ? PuzzleDifficultyTier.Hard
                : PuzzleDifficultyTier.Normal;

            return new DifficultyReport
            {
                Tier = tier,
                Width = level.Width,
                Height = level.Height,
                RegionCount = CountDistinctRegions(level.RegionIds),
                HintCount = level.InitialFixedQueenCount,
                LogicScore = score,
                Chains = result.ChainSteps,
                Steps = CountLogicSteps(result),
                Eliminations = result.CandidateRemovals,
                Deadlocks = result.Stuck ? 1 : 0,
                Passes = result.Passes,
                PropagationIterations = result.ChainSteps,
                ContradictionRemovals = result.ContradictionEliminations,
                IntersectionRemovals = result.IntersectionEliminations,
                Solved = result.Solved,
                SolverMessage = result.Message
            };
        }

        public static string FormatSummary(DifficultyReport report)
        {
            return
                $"Difficulty: {report.Tier}\n\n" +
                $"Size: {report.Width}x{report.Height}\n" +
                $"Regions: {report.RegionCount}\n" +
                $"Hints: {report.HintCount}\n\n" +
                $"Logic Score: {report.LogicScore:F1}\n" +
                $"Chains: {report.Chains}\n" +
                $"Steps: {report.Steps}";
        }

        public static string FormatDebug(DifficultyReport report)
        {
            return
                $"Eliminations: {report.Eliminations}\n" +
                $"Deadlocks: {report.Deadlocks}\n" +
                $"Passes: {report.Passes}\n" +
                $"Propagation Iterations: {report.PropagationIterations}\n" +
                $"Contradiction Removals: {report.ContradictionRemovals}\n" +
                $"Intersection Removals: {report.IntersectionRemovals}\n" +
                $"Solved: {(report.Solved ? "Yes" : "No")}\n" +
                $"Solver: {report.SolverMessage}";
        }

        static int CountLogicSteps(QueenPuzzleLogicalSolver.SolveResult result)
        {
            return result.Passes +
                result.ForcedSingles +
                result.IntersectionEliminations +
                result.ContradictionEliminations;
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
