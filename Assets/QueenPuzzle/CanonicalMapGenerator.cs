using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace QueenPuzzle
{
    /// <summary>
    /// Builds a canonical hash so rotated/flipped versions of the same puzzle are treated as duplicates.
    /// The signature includes region layout, solution queens, and starting hint queens.
    /// </summary>
    public static class CanonicalMapGenerator
    {
        public static string CalculateCanonicalHash(PuzzleData data)
        {
            string signature = BuildCanonicalSignature(data);
            return Sha256(signature);
        }

        public static string BuildCanonicalSignature(PuzzleData data)
        {
            var source = new SymmetryUtility.MapShape
            {
                Width = data.width,
                Height = data.height,
                RegionData = data.regionData,
                QueenPositions = data.queenPositions,
                HintPositions = data.hintPositions
            };

            SymmetryUtility.MapShape[] variants = SymmetryUtility.GenerateAllSymmetries(source);
            string best = null;

            for (int i = 0; i < variants.Length; i++)
            {
                string signature = BuildSignature(variants[i]);
                if (best == null || string.CompareOrdinal(signature, best) < 0)
                    best = signature;
            }

            return best ?? string.Empty;
        }

        static string BuildSignature(SymmetryUtility.MapShape shape)
        {
            int[] normalizedRegions = NormalizeRegionIds(shape.RegionData);
            var sb = new StringBuilder();
            sb.Append(shape.Width).Append('x').Append(shape.Height).Append('|');
            sb.Append("R:");
            AppendArray(sb, normalizedRegions);
            sb.Append("|Q:");
            AppendArray(sb, shape.QueenPositions);
            sb.Append("|H:");
            AppendArray(sb, shape.HintPositions);
            return sb.ToString();
        }

        static int[] NormalizeRegionIds(int[] regionData)
        {
            var normalized = new int[regionData.Length];
            var map = new Dictionary<int, int>();
            int next = 0;

            for (int i = 0; i < regionData.Length; i++)
            {
                int original = regionData[i];
                if (!map.TryGetValue(original, out int id))
                {
                    id = next;
                    map.Add(original, id);
                    next++;
                }

                normalized[i] = id;
            }

            return normalized;
        }

        static void AppendArray(StringBuilder sb, int[] values)
        {
            if (values == null)
                return;

            for (int i = 0; i < values.Length; i++)
                sb.Append(values[i]).Append(',');
        }

        static string Sha256(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = Encoding.UTF8.GetBytes(value);
                byte[] hash = sha.ComputeHash(bytes);
                var hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }
    }
}
