using System;
using System.Collections.Generic;
using UnityEngine;

namespace QueenPuzzle
{
    /// <summary>
    /// Builds a random spanning tree over the grid, cuts (R-1) tree edges,
    /// and produces exactly R connected regions.
    /// Component BFS uses only the spanning-tree edges so cuts split the tree predictably.
    /// </summary>
    public static class RegionPartitioner
    {
        struct Edge
        {
            public int A, B;
        }

        struct GrowthNode
        {
            public int Cell;
            public int Region;
            public float Cost;
        }

        sealed class GrowthProfile
        {
            public float Speed;
            public float Noise;
            public float AlignmentBias;
            public float NearOtherQueenPenalty;
            public int SoftTargetSize;
            public float OverTargetPenalty;
        }

        public static int[] BuildRegions(int width, int height, int regionCount, System.Random rng)
        {
            int n = width * height;
            if (regionCount < 1 || regionCount > n)
                throw new ArgumentOutOfRangeException(nameof(regionCount));

            if (regionCount == 1)
                return new int[n];

            var adj = new List<int>[n];
            for (int i = 0; i < n; i++) adj[i] = new List<int>(4);

            void AddUndirected(int a, int b)
            {
                adj[a].Add(b);
                adj[b].Add(a);
            }

            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    int id = r * width + c;
                    if (c + 1 < width) AddUndirected(id, id + 1);
                    if (r + 1 < height) AddUndirected(id, id + width);
                }
            }

            var treeEdges = new List<Edge>();
            int start = rng.Next(n);
            var stack = new List<int> { start };
            var visited = new bool[n];
            visited[start] = true;

            while (stack.Count > 0)
            {
                int u = stack[stack.Count - 1];
                var neigh = adj[u];
                int picked = -1;
                var order = new List<int>(neigh.Count);
                order.AddRange(neigh);
                ShuffleIndices(order, rng);
                foreach (int v in order)
                {
                    if (!visited[v])
                    {
                        picked = v;
                        break;
                    }
                }

                if (picked < 0)
                {
                    stack.RemoveAt(stack.Count - 1);
                    continue;
                }

                visited[picked] = true;
                treeEdges.Add(new Edge { A = u, B = picked });
                stack.Add(picked);
            }

            if (treeEdges.Count != n - 1)
                throw new InvalidOperationException("Failed to build spanning tree.");

            ShuffleEdges(treeEdges, rng);
            int cuts = regionCount - 1;
            var removed = new HashSet<(int, int)>();
            for (int i = 0; i < cuts; i++)
            {
                var e = treeEdges[i];
                int a = e.A, b = e.B;
                if (a > b) (a, b) = (b, a);
                removed.Add((a, b));
            }

            var treeAdj = new List<int>[n];
            for (int i = 0; i < n; i++) treeAdj[i] = new List<int>(4);

            foreach (var e in treeEdges)
            {
                int a = e.A, b = e.B;
                int na = a, nb = b;
                if (na > nb) (na, nb) = (nb, na);
                if (removed.Contains((na, nb))) continue;
                treeAdj[e.A].Add(e.B);
                treeAdj[e.B].Add(e.A);
            }

            var compId = new int[n];
            for (int i = 0; i < n; i++) compId[i] = -1;

            int label = 0;
            for (int i = 0; i < n; i++)
            {
                if (compId[i] >= 0) continue;
                BfsTreeComponent(i, treeAdj, compId, label);
                label++;
            }

            if (label != regionCount)
                throw new InvalidOperationException($"Region count mismatch: expected {regionCount}, got {label}.");

            return compId;
        }

        /// <summary>
        /// Seeds one region per queen cell, then grows connected regions outward.
        /// Growth is biased toward cells in the seed queen's row/column, which tends to
        /// reduce alternative one-per-region row/column transversals.
        /// </summary>
        public static int[] BuildRegionsFromQueens(int width, int height, int[] queenCellIndices, System.Random rng)
        {
            return BuildRegionsFromQueens(width, height, queenCellIndices, RegionGrowthStyle.Random, rng);
        }

        public static int[] BuildRegionsFromQueens(int width, int height, int[] queenCellIndices, RegionGrowthStyle style, System.Random rng)
        {
            int n = width * height;
            int rCount = queenCellIndices.Length;
            var region = new int[n];
            for (int i = 0; i < n; i++) region[i] = -1;

            var seen = new bool[n];
            var seedRows = new int[rCount];
            var seedCols = new int[rCount];
            for (int i = 0; i < rCount; i++)
            {
                int idx = queenCellIndices[i];
                if (idx < 0 || idx >= n)
                    throw new ArgumentOutOfRangeException(nameof(queenCellIndices));
                if (seen[idx])
                    throw new ArgumentException("Duplicate queen cell index.");
                seen[idx] = true;
                region[idx] = i;
                seedRows[i] = idx / width;
                seedCols[i] = idx % width;
            }

            var profiles = BuildGrowthProfiles(rCount, style, rng);
            var regionSizes = new int[rCount];
            for (int i = 0; i < rCount; i++)
                regionSizes[i] = 1;
            var frontier = new List<GrowthNode>();
            for (int i = 0; i < rCount; i++)
                AddGrowthNeighbors(queenCellIndices[i], i, 0f, width, height, seedRows, seedCols, region, regionSizes, profiles, frontier, rng);

            while (frontier.Count > 0)
            {
                int best = 0;
                for (int i = 1; i < frontier.Count; i++)
                {
                    if (frontier[i].Cost < frontier[best].Cost)
                        best = i;
                }

                var node = frontier[best];
                frontier[best] = frontier[frontier.Count - 1];
                frontier.RemoveAt(frontier.Count - 1);

                if (region[node.Cell] >= 0) continue;
                region[node.Cell] = node.Region;
                regionSizes[node.Region]++;
                AddGrowthNeighbors(node.Cell, node.Region, node.Cost, width, height, seedRows, seedCols, region, regionSizes, profiles, frontier, rng);
            }

            for (int i = 0; i < n; i++)
            {
                if (region[i] < 0)
                    throw new InvalidOperationException("Failed to assign all cells to a region.");
            }

            return region;
        }

        static GrowthProfile[] BuildGrowthProfiles(int count, RegionGrowthStyle style, System.Random rng)
        {
            var profiles = new GrowthProfile[count];
            int[] softTargets = BuildSoftTargetSizes(count, rng, style);
            for (int i = 0; i < count; i++)
            {
                RegionGrowthStyle resolvedStyle = style == RegionGrowthStyle.Random
                    ? (RegionGrowthStyle)rng.Next(1, 5)
                    : style;

                float minSpeed;
                float maxSpeed;
                float fastChance;
                float slowChance;
                float verySlowChance;
                float noiseMin;
                float noiseMax;

                switch (resolvedStyle)
                {
                    case RegionGrowthStyle.LogicSmall:
                        minSpeed = 0.18f;
                        maxSpeed = 6.5f;
                        fastChance = 0.30f;
                        slowChance = 0.55f;
                        verySlowChance = 0.34f;
                        noiseMin = 0.55f;
                        noiseMax = 4.8f;
                        break;
                    case RegionGrowthStyle.Easy:
                        minSpeed = 0.22f;
                        maxSpeed = 4.2f;
                        fastChance = 0.32f;
                        slowChance = 0.38f;
                        verySlowChance = 0.26f;
                        noiseMin = 0.8f;
                        noiseMax = 4.2f;
                        break;
                    case RegionGrowthStyle.Hard:
                        minSpeed = 0.6f;
                        maxSpeed = 1.8f;
                        fastChance = 0.08f;
                        slowChance = 0.08f;
                        verySlowChance = 0.03f;
                        noiseMin = 0.2f;
                        noiseMax = 1.2f;
                        break;
                    default:
                        minSpeed = 0.35f;
                        maxSpeed = 2.8f;
                        fastChance = 0.25f;
                        slowChance = 0.25f;
                        verySlowChance = 0.12f;
                        noiseMin = 0.35f;
                        noiseMax = 3.2f;
                        break;
                }

                // Low speed means cheaper growth, so that region tends to become larger.
                float sizeBias = Mathf.Lerp(minSpeed, maxSpeed, (float)rng.NextDouble());
                if (rng.NextDouble() < fastChance)
                    sizeBias *= 0.45f; // occasional aggressive/large region
                if (rng.NextDouble() < slowChance)
                    sizeBias *= 1.9f; // occasional slow/small region
                if (rng.NextDouble() < verySlowChance)
                    sizeBias *= 4.0f; // may naturally remain 1-2 cells

                profiles[i] = new GrowthProfile
                {
                    Speed = Mathf.Clamp(sizeBias, 0.18f, 9.0f),
                    Noise = Mathf.Lerp(noiseMin, noiseMax, (float)rng.NextDouble()),
                    AlignmentBias = Mathf.Lerp(0.05f, 0.75f, (float)rng.NextDouble()),
                    NearOtherQueenPenalty = Mathf.Lerp(0.4f, 2.8f, (float)rng.NextDouble()),
                    SoftTargetSize = softTargets[i],
                    OverTargetPenalty = resolvedStyle == RegionGrowthStyle.LogicSmall
                        ? Mathf.Lerp(4.0f, 10.0f, (float)rng.NextDouble())
                        : Mathf.Lerp(1.2f, 5.5f, (float)rng.NextDouble())
                };
            }

            return profiles;
        }

        static int[] BuildSoftTargetSizes(int regionCount, System.Random rng, RegionGrowthStyle style)
        {
            var targets = new int[regionCount];
            for (int i = 0; i < regionCount; i++)
            {
                RegionGrowthStyle resolvedStyle = style == RegionGrowthStyle.Random
                    ? (RegionGrowthStyle)rng.Next(1, 5)
                    : style;

                double roll = rng.NextDouble();
                switch (resolvedStyle)
                {
                    case RegionGrowthStyle.LogicSmall:
                        if (roll < 0.24) targets[i] = 1;                      // single-cell logic anchors
                        else if (roll < 0.48) targets[i] = 2;                 // two-cell candidate limits
                        else if (roll < 0.74) targets[i] = rng.Next(3, 6);    // small chain starters
                        else targets[i] = rng.Next(6, 14);                    // large regions keep variety
                        break;
                    case RegionGrowthStyle.Easy:
                        if (roll < 0.22) targets[i] = rng.Next(1, 3);          // tiny: 1-2
                        else if (roll < 0.58) targets[i] = rng.Next(3, 6);     // small
                        else targets[i] = rng.Next(6, 14);                    // medium/large
                        break;
                    case RegionGrowthStyle.Hard:
                        if (roll < 0.04) targets[i] = rng.Next(1, 3);          // rare tiny
                        else if (roll < 0.20) targets[i] = rng.Next(3, 6);
                        else targets[i] = rng.Next(5, 10);                    // more uniform
                        break;
                    default:
                        if (roll < 0.12) targets[i] = rng.Next(1, 3);          // occasional tiny
                        else if (roll < 0.42) targets[i] = rng.Next(3, 6);
                        else targets[i] = rng.Next(5, 13);
                        break;
                }

                // Extra jitter prevents repeated identical sizes from feeling patterned.
                if (rng.NextDouble() < 0.35)
                    targets[i] += rng.Next(-1, 2);
                targets[i] = Mathf.Max(1, targets[i]);
            }

            ShuffleInts(targets, rng);
            return targets;
        }

        static void AddGrowthNeighbors(
            int cell,
            int regionId,
            float baseCost,
            int width,
            int height,
            int[] seedRows,
            int[] seedCols,
            int[] region,
            int[] regionSizes,
            GrowthProfile[] profiles,
            List<GrowthNode> frontier,
            System.Random rng)
        {
            int r = cell / width;
            int c = cell % width;
            TryAddGrowthNode(r - 1, c, regionId, baseCost, width, height, seedRows, seedCols, region, regionSizes, profiles, frontier, rng);
            TryAddGrowthNode(r + 1, c, regionId, baseCost, width, height, seedRows, seedCols, region, regionSizes, profiles, frontier, rng);
            TryAddGrowthNode(r, c - 1, regionId, baseCost, width, height, seedRows, seedCols, region, regionSizes, profiles, frontier, rng);
            TryAddGrowthNode(r, c + 1, regionId, baseCost, width, height, seedRows, seedCols, region, regionSizes, profiles, frontier, rng);
        }

        static void TryAddGrowthNode(
            int r,
            int c,
            int regionId,
            float baseCost,
            int width,
            int height,
            int[] seedRows,
            int[] seedCols,
            int[] region,
            int[] regionSizes,
            GrowthProfile[] profiles,
            List<GrowthNode> frontier,
            System.Random rng)
        {
            if (r < 0 || r >= height || c < 0 || c >= width) return;
            int idx = r * width + c;
            if (region[idx] >= 0) return;

            GrowthProfile profile = profiles[regionId];
            bool aligned = r == seedRows[regionId] || c == seedCols[regionId];
            float stepCost = aligned ? profile.AlignmentBias : 1.0f;
            stepCost *= profile.Speed;

            int overTarget = regionSizes[regionId] - profile.SoftTargetSize;
            if (overTarget >= 0)
                stepCost += (overTarget + 1) * profile.OverTargetPenalty;

            // Make cells near other queens more likely to be split away from this region.
            for (int i = 0; i < seedRows.Length; i++)
            {
                if (i == regionId) continue;
                int dist = Mathf.Abs(r - seedRows[i]) + Mathf.Abs(c - seedCols[i]);
                if (dist <= 2)
                    stepCost += profile.NearOtherQueenPenalty / Mathf.Max(1, dist);
            }

            frontier.Add(new GrowthNode
            {
                Cell = idx,
                Region = regionId,
                Cost = baseCost + stepCost + (float)rng.NextDouble() * profile.Noise
            });
        }

        static void BfsTreeComponent(int start, List<int>[] treeAdj, int[] compId, int label)
        {
            var q = new Queue<int>();
            q.Enqueue(start);
            compId[start] = label;
            while (q.Count > 0)
            {
                int u = q.Dequeue();
                foreach (int v in treeAdj[u])
                {
                    if (compId[v] >= 0) continue;
                    compId[v] = label;
                    q.Enqueue(v);
                }
            }
        }

        static void ShuffleEdges(List<Edge> edges, System.Random rng)
        {
            for (int i = edges.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (edges[i], edges[j]) = (edges[j], edges[i]);
            }
        }

        static void ShuffleInts(int[] values, System.Random rng)
        {
            for (int i = values.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (values[i], values[j]) = (values[j], values[i]);
            }
        }

        static void ShuffleIndices(List<int> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
