using System;
using System.Collections.Generic;
using UnityEngine;

namespace QueenPuzzle
{
    /// <summary>
    /// Rules: one queen per row/column (min(W,H) queens), and no diagonally adjacent queens.
    /// Long diagonal attacks are intentionally not checked.
    /// </summary>
    public static class QueenSolutionGenerator
    {
        static bool AdjacentDiagonal(int r1, int c1, int r2, int c2)
        {
            return Mathf.Abs(r1 - r2) == 1 && Mathf.Abs(c1 - c2) == 1;
        }

        /// <summary>One queen per row; columns are unique. queenCols[row] = col.</summary>
        public static bool TryGenerateRowMajor(int width, int height, System.Random rng, out int[] queenCols)
        {
            queenCols = null;
            if (width <= 0 || height <= 0) return false;
            if (height > width) return false;

            var colsUsed = new bool[width];
            var assignment = new int[height];

            bool Backtrack(int row)
            {
                if (row == height)
                    return true;

                var order = new List<int>(width);
                for (int c = 0; c < width; c++) order.Add(c);
                Shuffle(order, rng);

                foreach (int col in order)
                {
                    if (colsUsed[col]) continue;

                    bool ok = true;
                    for (int pr = 0; pr < row; pr++)
                    {
                        int pc = assignment[pr];
                        if (AdjacentDiagonal(row, col, pr, pc))
                        {
                            ok = false;
                            break;
                        }
                    }

                    if (!ok) continue;

                    colsUsed[col] = true;
                    assignment[row] = col;
                    if (Backtrack(row + 1)) return true;
                    colsUsed[col] = false;
                }

                return false;
            }

            if (!Backtrack(0)) return false;
            queenCols = assignment;
            return true;
        }

        /// <summary>One queen per column; rows are unique. queenRows[col] = row.</summary>
        public static bool TryGenerateColMajor(int width, int height, System.Random rng, out int[] queenRows)
        {
            queenRows = null;
            if (width <= 0 || height <= 0) return false;
            if (width > height) return false;

            var rowsUsed = new bool[height];
            var assignment = new int[width];

            bool Backtrack(int col)
            {
                if (col == width)
                    return true;

                var order = new List<int>(height);
                for (int r = 0; r < height; r++) order.Add(r);
                Shuffle(order, rng);

                foreach (int row in order)
                {
                    if (rowsUsed[row]) continue;

                    bool ok = true;
                    for (int pc = 0; pc < col; pc++)
                    {
                        int pr = assignment[pc];
                        if (AdjacentDiagonal(row, col, pr, pc))
                        {
                            ok = false;
                            break;
                        }
                    }

                    if (!ok) continue;

                    rowsUsed[row] = true;
                    assignment[col] = row;
                    if (Backtrack(col + 1)) return true;
                    rowsUsed[row] = false;
                }

                return false;
            }

            if (!Backtrack(0)) return false;
            queenRows = assignment;
            return true;
        }

        static void Shuffle(List<int> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
