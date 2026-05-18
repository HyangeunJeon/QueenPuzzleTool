using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace QueenPuzzle
{
    /// <summary>JSON file storage for saved puzzle maps.</summary>
    public static class PuzzleStorage
    {
        const string FolderName = "SavedQueenPuzzles";
        static HashSet<string> cachedHashes;

        public static string SaveFolder =>
            Path.Combine(Application.persistentDataPath, FolderName);

        public static List<PuzzleData> LoadAll()
        {
            EnsureFolder();
            var result = new List<PuzzleData>();
            string[] files = Directory.GetFiles(SaveFolder, "*.json", SearchOption.AllDirectories);

            for (int i = 0; i < files.Length; i++)
            {
                try
                {
                    string json = File.ReadAllText(files[i]);
                    var data = JsonUtility.FromJson<PuzzleData>(json);
                    if (data != null && data.regionData != null)
                    {
                        data.hash = CalculateHash(data);
                        data.storagePath = files[i];
                        result.Add(data);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"Could not load puzzle file: {files[i]}\n{ex.Message}");
                }
            }

            result.Sort(ComparePuzzleData);
            return result;
        }

        public static bool ContainsHash(string hash)
        {
            if (string.IsNullOrEmpty(hash))
                return false;

            EnsureHashCache();
            return cachedHashes.Contains(hash);
        }

        public static bool ContainsLevel(QueenPuzzleLevel level)
        {
            return ContainsHash(CalculateHash(level));
        }

        public static PuzzleData Save(QueenPuzzleLevel level, PuzzleDifficultyTier tier)
        {
            EnsureFolder();
            string mapName = BuildNextMapName(level.Width, level.Height, CountDistinctRegions(level.RegionIds));
            PuzzleData data = PuzzleData.FromLevel(level, tier, mapName);

            if (ContainsHash(data.hash))
                return null;

            string path = BuildFilePath(data.mapName, data);
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(path, json, Encoding.UTF8);
            data.storagePath = path;
            EnsureHashCache();
            cachedHashes.Add(data.hash);
            return data;
        }

        public static bool Delete(PuzzleData data)
        {
            if (data == null)
                return false;

            string path = !string.IsNullOrEmpty(data.storagePath)
                ? data.storagePath
                : BuildFilePath(data.mapName, data);
            if (!File.Exists(path))
                return false;

            File.Delete(path);
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder) && folder != SaveFolder && Directory.Exists(folder) && Directory.GetFiles(folder).Length == 0)
                Directory.Delete(folder);

            if (cachedHashes != null && !string.IsNullOrEmpty(data.hash))
                cachedHashes.Remove(data.hash);
            return true;
        }

        public static bool MarkUsed(PuzzleData data, int levelNumber)
        {
            if (data == null || levelNumber < 1)
                return false;

            data.isUsedInGame = true;
            data.assignedLevelNumber = levelNumber;
            data.assignedDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            return SaveMetadata(data);
        }

        public static bool MarkUnused(PuzzleData data)
        {
            if (data == null)
                return false;

            data.isUsedInGame = false;
            data.assignedLevelNumber = 0;
            data.assignedDate = null;
            return SaveMetadata(data);
        }

        public static string CalculateHash(QueenPuzzleLevel level)
        {
            var temp = PuzzleData.FromLevel(level, PuzzleDifficultyTier.Normal, "HashOnly");
            return temp.hash;
        }

        public static string CalculateHash(PuzzleData data)
        {
            return CanonicalMapGenerator.CalculateCanonicalHash(data);
        }

        static void EnsureFolder()
        {
            if (!Directory.Exists(SaveFolder))
                Directory.CreateDirectory(SaveFolder);
        }

        static bool SaveMetadata(PuzzleData data)
        {
            string path = !string.IsNullOrEmpty(data.storagePath)
                ? data.storagePath
                : BuildFilePath(data.mapName, data);

            if (string.IsNullOrEmpty(path))
                return false;

            data.hash = CalculateHash(data);
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(path, json);
            data.storagePath = path;
            return true;
        }

        static void EnsureHashCache()
        {
            if (cachedHashes != null)
                return;

            cachedHashes = new HashSet<string>();
            List<PuzzleData> all = LoadAll();
            for (int i = 0; i < all.Count; i++)
            {
                if (!string.IsNullOrEmpty(all[i].hash))
                    cachedHashes.Add(all[i].hash);
            }
        }

        static string BuildNextMapName(int width, int height, int regionCount)
        {
            int max = 0;
            string folder = BuildGroupFolder(width, height, regionCount);
            if (!Directory.Exists(folder))
                return "Map_001";

            string[] files = Directory.GetFiles(folder, "Map_*.json");
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileNameWithoutExtension(files[i]);
                if (string.IsNullOrEmpty(name) || !name.StartsWith("Map_"))
                    continue;

                string numberPart = name.Substring(4);
                if (int.TryParse(numberPart, out int number) && number > max)
                    max = number;
            }

            return $"Map_{max + 1:000}";
        }

        static string BuildFilePath(string mapName, PuzzleData data)
        {
            string folder = BuildGroupFolder(data.width, data.height, data.regionCount);

            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            string safeName = string.IsNullOrWhiteSpace(mapName) ? "Map_Unknown" : mapName;
            foreach (char c in Path.GetInvalidFileNameChars())
                safeName = safeName.Replace(c, '_');

            return Path.Combine(folder, safeName + ".json");
        }

        static string BuildGroupFolder(int width, int height, int regionCount)
        {
            return Path.Combine(SaveFolder, $"{width}x{height}_Regions{regionCount}");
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

        static int ComparePuzzleData(PuzzleData a, PuzzleData b)
        {
            int group = string.CompareOrdinal(a.GroupName, b.GroupName);
            if (group != 0)
                return group;

            return string.CompareOrdinal(a.mapName, b.mapName);
        }
    }
}
