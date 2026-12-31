using System.Collections.Generic;
using UnityEngine;

public static class PlainsRockScatter
{
    const float TreeGap = 5f;
    const float RockGap = 6f;
    const float GroupGap = 16f;
    const float Sink = 0.12f;
    const float SoloChance = 0.65f;
    const float NearTreeChance = 0.48f;

    public static void Spawn(Terrain[] terrains, Vector2 centre, System.Random rng,
        GameObject[] prefabs, int budget, ProceduralBiomeGenerator biome,
        List<Vector2> trees, float exclusion, System.Func<float, float, bool, Transform> parentAt)
    {
        if (budget <= 0 || prefabs == null || terrains == null || terrains.Length == 0) return;
        var bag = new List<GameObject>();
        foreach (var p in prefabs) if (p) bag.Add(p);
        if (bag.Count == 0) return;
        var trunks = new Grid();
        foreach (var t in trees) trunks.Add(t);
        var rocks = new Grid();
        int next = bag.Count;
        float Range(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        Vector2 Around(Vector2 p, float min, float max)
        {
            float angle = Range(0f, Mathf.PI * 2f);
            return p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) *
                Mathf.Sqrt(Range(min * min, max * max));
        }
        GameObject Pick()
        {
            if (next == bag.Count)
            {
                for (int i = bag.Count - 1; i > 0; --i)
                {
                    int j = rng.Next(i + 1);
                    GameObject swap = bag[i]; bag[i] = bag[j]; bag[j] = swap;
                }
                next = 0;
            }
            return bag[next++];
        }

        float groupStrength = 0f;
        bool Place(Vector2 p, bool first)
        {
            if ((p - centre).sqrMagnitude < exclusion * exclusion ||
                trunks.Near(p, TreeGap) || rocks.Near(p, first ? GroupGap : RockGap)) return false;
            foreach (Terrain tile in terrains)
            {
                if (!tile || !tile.terrainData) continue;
                Vector3 o = tile.transform.position, s = tile.terrainData.size;
                float x = p.x - o.x, z = p.y - o.z;
                // Keep a margin on both sides of independently streamed chunk seams.
                if (x < RockGap * .5f || z < RockGap * .5f || x >= s.x - RockGap * .5f ||
                    z >= s.z - RockGap * .5f) continue;
                biome.GetBiomeBlend(p.x, p.y, out float snow, out float plains, out float desert, out float swamp);
                if (plains < .85f || biome.IsInsidePlainsBossArena(p.x, p.y)) return false;
                float slope = tile.terrainData.GetSteepness(x / s.x, z / s.z);
                if (slope > 36f) return false;
                float patch = biome.PlainsOutcrop(p.x, p.y, slope);
                if (first)
                {
                    bool nearby = trunks.Near(p, 18f);
                    float cover = biome.EnvironmentSpawner != null
                        ? biome.EnvironmentSpawner.PlainsCover(p.x, p.y, biome.seed) : 0f;
                    float edge = 4f * cover * (1f - cover);
                    groupStrength = Mathf.Max(patch, nearby ? .45f + .45f * edge : .22f * edge);
                    // Spend a finite number of attempts so empty ground can stay empty.
                    if (rng.NextDouble() > .018f + .85f * groupStrength * groupStrength) return false;
                }
                float size = first ? Range(2.2f, 3.8f) * Mathf.Lerp(.7f, 1.08f, groupStrength)
                                   : Range(1.05f, 1.9f);
                Vector3 pos = new Vector3(p.x, 0, p.y);
                pos.y = tile.SampleHeight(pos) + o.y - (Sink + .075f * Mathf.InverseLerp(5f, 32f, slope)) * size;
                var obj = Object.Instantiate(Pick(), pos, Quaternion.Euler(Range(-5f, 5f), Range(0, 360), Range(-5f, 5f)),
                    parentAt(p.x, p.y, false));
                obj.transform.localScale *= size;
                rocks.Add(p);
                return true;
            }
            return false;
        }

        int placed = 0;
        for (int attempts = 0; attempts < budget * 4 && placed < budget; ++attempts)
        {
            Vector2 anchor;
            if (trees.Count > 0 && rng.NextDouble() < NearTreeChance)
                anchor = Around(trees[rng.Next(trees.Count)], TreeGap, 10f);
            else
            {
                var tile = terrains[rng.Next(terrains.Length)];
                if (!tile || !tile.terrainData) continue;
                Vector3 origin = tile.transform.position, size = tile.terrainData.size;
                anchor = new Vector2(origin.x + Range(0, size.x), origin.z + Range(0, size.z));
            }
            if (!Place(anchor, true)) continue;
            placed++;
            if (rng.NextDouble() < Mathf.Lerp(.92f, SoloChance - .23f, groupStrength)) continue;
            int extras = Mathf.Min(rng.Next(1, 4), budget - placed);
            for (int i = 0; i < extras; ++i)
                for (int trial = 0; trial < 6; ++trial)
                    if (Place(Around(anchor, RockGap, 10f), false)) { placed++; break; }
        }
    }

    sealed class Grid
    {
        readonly Dictionary<Vector2Int, List<Vector2>> cells = new Dictionary<Vector2Int, List<Vector2>>();
        Vector2Int Key(Vector2 p) => Vector2Int.FloorToInt(p / GroupGap);
        public void Add(Vector2 p)
        {
            var key = Key(p);
            if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<Vector2>();
            list.Add(p);
        }
        public bool Near(Vector2 p, float distance)
        {
            var k = Key(p);
            int n = Mathf.CeilToInt(distance / GroupGap);
            for (int x = -n; x <= n; ++x)
                for (int y = -n; y <= n; ++y)
                    if (cells.TryGetValue(new Vector2Int(k.x + x, k.y + y), out var list))
                        foreach (var q in list)
                            if ((p - q).sqrMagnitude < distance * distance) return true;
            return false;
        }
    }
}
