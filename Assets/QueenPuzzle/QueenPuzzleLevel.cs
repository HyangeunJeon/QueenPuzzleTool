using System;
using UnityEngine;

namespace QueenPuzzle
{
    /// <summary>Generated puzzle data: regions and solution queen positions.</summary>
    [Serializable]
    public sealed class QueenPuzzleLevel
    {
        public int Width;
        public int Height;
        public int QueenCount;
        /// <summary>row-major: RegionIds[r * Width + c]</summary>
        public int[] RegionIds;
        /// <summary>Queen column per row, or queen row per column in column-major mode. Length = QueenCount.</summary>
        public int[] QueenColumnsOrRows;
        /// <summary>If true, each row has one queen and QueenColumnsOrRows[row] is the column.</summary>
        public bool OneQueenPerRow;

        /// <summary>Short note explaining how regions were partitioned.</summary>
        public string PartitionNote;

        /// <summary>Internal solver constraints used to prove uniqueness.</summary>
        public bool[] FixedQueenCells;

        public int FixedQueenCount;

        /// <summary>Visible pre-filled clue queens shown to the player at puzzle start.</summary>
        public bool[] InitialFixedQueenCells;

        public int InitialFixedQueenCount;

        public int GetRegion(int r, int c) => RegionIds[r * Width + c];

        public bool IsFixedQueen(int r, int c)
        {
            if (FixedQueenCells == null) return false;
            int index = r * Width + c;
            return index >= 0 && index < FixedQueenCells.Length && FixedQueenCells[index];
        }

        public bool IsInitialFixedQueen(int r, int c)
        {
            if (InitialFixedQueenCells == null) return false;
            int index = r * Width + c;
            return index >= 0 && index < InitialFixedQueenCells.Length && InitialFixedQueenCells[index];
        }

        public bool IsQueen(int r, int c)
        {
            if (OneQueenPerRow)
            {
                if (r < 0 || r >= QueenCount) return false;
                return QueenColumnsOrRows[r] == c;
            }

            if (c < 0 || c >= QueenCount) return false;
            return QueenColumnsOrRows[c] == r;
        }
    }
}
