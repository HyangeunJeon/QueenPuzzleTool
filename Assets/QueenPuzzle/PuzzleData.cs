using System;
using UnityEngine;

namespace QueenPuzzle
{
    /// <summary>
    /// Serializable save data for one puzzle map.
    /// Kept simple so JsonUtility can save it without extra packages.
    /// </summary>
    [Serializable]
    public sealed class PuzzleData
    {
        public string mapName;
        public int width;
        public int height;
        public int regionCount;
        public string difficulty;
        public int[] queenPositions;
        public int[] hintPositions;
        public int[] regionData;
        public bool oneQueenPerRow;
        public string createdDate;
        public string hash;
        public bool isUsedInGame;
        public int assignedLevelNumber;
        public string assignedDate;
        [NonSerialized] public string storagePath;

        public string GroupName => $"{width}x{height}_Regions{regionCount}";
        public string UsageText => isUsedInGame
            ? $"Used: Lv.{assignedLevelNumber}"
            : "Unused";

        public string DisplayLine =>
            $"{GroupName} / {mapName}   {difficulty}   {UsageText}";

        public static PuzzleData FromLevel(QueenPuzzleLevel level, PuzzleDifficultyTier tier, string mapName)
        {
            var data = new PuzzleData
            {
                mapName = mapName,
                width = level.Width,
                height = level.Height,
                regionCount = CountDistinctRegions(level.RegionIds),
                difficulty = tier.ToString(),
                queenPositions = BuildQueenPositions(level),
                hintPositions = BuildHintPositions(level),
                regionData = (int[])level.RegionIds.Clone(),
                oneQueenPerRow = level.OneQueenPerRow,
                createdDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            };

            data.hash = PuzzleStorage.CalculateHash(data);
            return data;
        }

        public QueenPuzzleLevel ToLevel()
        {
            var level = new QueenPuzzleLevel
            {
                Width = width,
                Height = height,
                QueenCount = Mathf.Min(width, height),
                RegionIds = (int[])regionData.Clone(),
                OneQueenPerRow = oneQueenPerRow,
                QueenColumnsOrRows = BuildQueenColumnsOrRows(),
                InitialFixedQueenCells = BuildBoolMap(hintPositions, width * height),
                FixedQueenCells = BuildBoolMap(hintPositions, width * height),
                InitialFixedQueenCount = hintPositions == null ? 0 : hintPositions.Length,
                FixedQueenCount = hintPositions == null ? 0 : hintPositions.Length,
                PartitionNote = $"Loaded saved map: {mapName}"
            };

            return level;
        }

        static int[] BuildQueenPositions(QueenPuzzleLevel level)
        {
            var result = new int[level.QueenCount];
            for (int i = 0; i < level.QueenCount; i++)
            {
                int row = level.OneQueenPerRow ? i : level.QueenColumnsOrRows[i];
                int col = level.OneQueenPerRow ? level.QueenColumnsOrRows[i] : i;
                result[i] = row * level.Width + col;
            }

            return result;
        }

        static int[] BuildHintPositions(QueenPuzzleLevel level)
        {
            if (level.InitialFixedQueenCells == null)
                return new int[0];

            int count = 0;
            for (int i = 0; i < level.InitialFixedQueenCells.Length; i++)
                if (level.InitialFixedQueenCells[i]) count++;

            var result = new int[count];
            int write = 0;
            for (int i = 0; i < level.InitialFixedQueenCells.Length; i++)
                if (level.InitialFixedQueenCells[i]) result[write++] = i;

            return result;
        }

        int[] BuildQueenColumnsOrRows()
        {
            int queenCount = Mathf.Min(width, height);
            var result = new int[queenCount];
            if (queenPositions == null)
                return result;

            for (int i = 0; i < queenPositions.Length && i < queenCount; i++)
            {
                int cell = queenPositions[i];
                int row = cell / width;
                int col = cell % width;
                result[i] = oneQueenPerRow ? col : row;
            }

            return result;
        }

        static bool[] BuildBoolMap(int[] positions, int length)
        {
            var result = new bool[length];
            if (positions == null)
                return result;

            for (int i = 0; i < positions.Length; i++)
            {
                int index = positions[i];
                if (index >= 0 && index < result.Length)
                    result[index] = true;
            }

            return result;
        }

        static int CountDistinctRegions(int[] ids)
        {
            int max = 0;
            if (ids == null)
                return 0;

            for (int i = 0; i < ids.Length; i++)
                if (ids[i] > max) max = ids[i];

            return max + 1;
        }
    }
}
