using System;

namespace QueenPuzzle
{
    /// <summary>Creates rotated/flipped copies of puzzle layout data.</summary>
    public static class SymmetryUtility
    {
        public sealed class MapShape
        {
            public int Width;
            public int Height;
            public int[] RegionData;
            public int[] QueenPositions;
            public int[] HintPositions;
        }

        public static MapShape Identity(MapShape source)
        {
            return CopyWithTransform(source, source.Width, source.Height, (r, c, w, h) => r * w + c);
        }

        public static MapShape Rotate90(MapShape source)
        {
            return CopyWithTransform(source, source.Height, source.Width, (r, c, w, h) =>
            {
                int newRow = c;
                int newCol = h - 1 - r;
                return newRow * h + newCol;
            });
        }

        public static MapShape Rotate180(MapShape source)
        {
            return CopyWithTransform(source, source.Width, source.Height, (r, c, w, h) =>
            {
                int newRow = h - 1 - r;
                int newCol = w - 1 - c;
                return newRow * w + newCol;
            });
        }

        public static MapShape Rotate270(MapShape source)
        {
            return CopyWithTransform(source, source.Height, source.Width, (r, c, w, h) =>
            {
                int newRow = w - 1 - c;
                int newCol = r;
                return newRow * h + newCol;
            });
        }

        public static MapShape FlipHorizontal(MapShape source)
        {
            return CopyWithTransform(source, source.Width, source.Height, (r, c, w, h) =>
            {
                int newRow = r;
                int newCol = w - 1 - c;
                return newRow * w + newCol;
            });
        }

        public static MapShape FlipVertical(MapShape source)
        {
            return CopyWithTransform(source, source.Width, source.Height, (r, c, w, h) =>
            {
                int newRow = h - 1 - r;
                int newCol = c;
                return newRow * w + newCol;
            });
        }

        public static MapShape[] GenerateAllSymmetries(MapShape source)
        {
            // Includes the requested rotations/flips plus rotated flips, covering all square-board symmetries.
            MapShape horizontal = FlipHorizontal(source);
            return new[]
            {
                Identity(source),
                Rotate90(source),
                Rotate180(source),
                Rotate270(source),
                horizontal,
                Rotate90(horizontal),
                Rotate180(horizontal),
                Rotate270(horizontal),
            };
        }

        static MapShape CopyWithTransform(MapShape source, int newWidth, int newHeight, Func<int, int, int, int, int> transform)
        {
            int oldWidth = source.Width;
            int oldHeight = source.Height;
            var result = new MapShape
            {
                Width = newWidth,
                Height = newHeight,
                RegionData = new int[newWidth * newHeight],
                QueenPositions = TransformPositions(source.QueenPositions, oldWidth, oldHeight, transform),
                HintPositions = TransformPositions(source.HintPositions, oldWidth, oldHeight, transform)
            };

            for (int r = 0; r < oldHeight; r++)
            {
                for (int c = 0; c < oldWidth; c++)
                {
                    int oldIndex = r * oldWidth + c;
                    int newIndex = transform(r, c, oldWidth, oldHeight);
                    result.RegionData[newIndex] = source.RegionData[oldIndex];
                }
            }

            Array.Sort(result.QueenPositions);
            Array.Sort(result.HintPositions);
            return result;
        }

        static int[] TransformPositions(int[] positions, int width, int height, Func<int, int, int, int, int> transform)
        {
            if (positions == null)
                return new int[0];

            var result = new int[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                int index = positions[i];
                int r = index / width;
                int c = index % width;
                result[i] = transform(r, c, width, height);
            }

            return result;
        }
    }
}
