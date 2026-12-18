using System.Collections.Generic;
using Game.Runtime;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Dresses the shared City scene: a cobbled square and, for each town, its own look — terrain, nature and haze —
    /// under one group that <see cref="CityLook"/> switches on at runtime.
    /// </summary>
    public static class CitySceneBuilder
    {
        private const float Half = 40f;
        private const string Dir = "Assets/_Project/Art/Terrain/City/";
        private const string N = InnSceneBuilder.NDir;

        // What grows where; counts are tries, a spot that overlaps the town is skipped.
        private sealed class Scatter
        {
            public string[] set; public int count; public float minR, maxR, minScale, maxScale; public bool solid;
            public Scatter(string[] set, int count, float minR, float maxR, float minScale = 0.8f, float maxScale = 1.2f, bool solid = false)
            { this.set = set; this.count = count; this.minR = minR; this.maxR = maxR; this.minScale = minScale; this.maxScale = maxScale; this.solid = solid; }
        }

        private sealed class Look
        {
            public string city; public Color ground, path, haze; public float hills; public string[] border; public Scatter[] scatter;
        }

        private static readonly string[] Common = { "CommonTree_1.fbx", "CommonTree_2.fbx", "CommonTree_3.fbx", "CommonTree_4.fbx", "CommonTree_5.fbx" };
        private static readonly string[] Pines = { "Pine_1.fbx", "Pine_2.fbx", "Pine_3.fbx", "Pine_4.fbx", "Pine_5.fbx" };
        private static readonly string[] Dead = { "DeadTree_1.fbx", "DeadTree_2.fbx", "DeadTree_3.fbx", "DeadTree_4.fbx", "DeadTree_5.fbx" };
        private static readonly string[] Rocks = { "Rock_Medium_1.fbx", "Rock_Medium_2.fbx", "Rock_Medium_3.fbx" };
        private static readonly string[] Pebbles = { "Pebble_Round_1.fbx", "Pebble_Round_3.fbx", "Pebble_Round_5.fbx", "Pebble_Square_2.fbx", "Pebble_Square_4.fbx" };
        private static readonly string[] DryGrass = { "Grass_Wispy_Short.fbx", "Grass_Wispy_Tall.fbx" };
        private static readonly string[] LushGrass = { "Grass_Common_Short.fbx", "Grass_Common_Tall.fbx", "Grass_Wispy_Short.fbx" };
        private static readonly string[] Bushes = { "Bush_Common.fbx", "Bush_Common_Flowers.fbx", "Fern_1.fbx", "Plant_1_Big.fbx" };
        private static readonly string[] Flowers = { "Flower_3_Group.fbx", "Flower_4_Group.fbx", "Flower_3_Single.fbx", "Clover_1.fbx", "Clover_2.fbx" };
        private static readonly string[] Shrooms = { "Mushroom_Common.fbx", "Mushroom_Laetiporus.fbx" };

        private static readonly Look[] Looks =
        {
            new Look { city = "Kumkale", ground = new Color(0.72f, 0.61f, 0.40f), path = new Color(0.56f, 0.45f, 0.31f), haze = new Color(0.80f, 0.70f, 0.55f),
                hills = 2.2f, border = Dead, scatter = new[] {
                    new Scatter(Dead, 10, 17f, 30f, 0.9f, 1.3f, true), new Scatter(Rocks, 22, 12f, 32f, 0.8f, 1.6f, true),
                    new Scatter(DryGrass, 60, 5f, 30f), new Scatter(Pebbles, 30, 4f, 24f) } },
            new Look { city = "Tuzla", ground = new Color(0.84f, 0.83f, 0.78f), path = new Color(0.62f, 0.60f, 0.55f), haze = new Color(0.82f, 0.85f, 0.88f),
                hills = 1.2f, border = Pines, scatter = new[] {
                    new Scatter(Pines, 8, 18f, 30f, 0.9f, 1.2f, true), new Scatter(Rocks, 16, 12f, 32f, 0.6f, 1.2f, true),
                    new Scatter(Pebbles, 50, 4f, 26f, 0.8f, 1.6f), new Scatter(DryGrass, 30, 6f, 30f), new Scatter(Flowers, 6, 6f, 20f) } },
            new Look { city = "Yesilvadi", ground = new Color(0.30f, 0.50f, 0.20f), path = new Color(0.50f, 0.39f, 0.25f), haze = new Color(0.66f, 0.78f, 0.72f),
                hills = 2.6f, border = Common, scatter = new[] {
                    new Scatter(Common, 26, 17f, 32f, 0.9f, 1.3f, true), new Scatter(Bushes, 34, 9f, 30f, 0.8f, 1.2f, true),
                    new Scatter(LushGrass, 80, 4f, 30f), new Scatter(Flowers, 70, 4f, 28f), new Scatter(Shrooms, 8, 12f, 28f) } },
            new Look { city = "Demirgecit", ground = new Color(0.37f, 0.39f, 0.31f), path = new Color(0.34f, 0.31f, 0.29f), haze = new Color(0.52f, 0.55f, 0.60f),
                hills = 5f, border = Pines, scatter = new[] {
                    new Scatter(Pines, 26, 17f, 32f, 0.9f, 1.4f, true), new Scatter(Rocks, 45, 9f, 32f, 0.8f, 2.2f, true),
                    new Scatter(Pebbles, 30, 4f, 24f, 0.8f, 1.5f), new Scatter(DryGrass, 30, 6f, 30f), new Scatter(new[] { "Fern_1.fbx" }, 12, 10f, 30f) } },
        };

        /// <summary>Adds the square and every town's look to the open City scene. <paramref name="town"/> holds the houses.</summary>
        public static void Dress(Transform town, Camera cam)
        {
            var blocked = new List<Bounds>();
            foreach (Transform t in town)
            {
                Bounds b = AssetUtil.MeasureBounds(t.gameObject);
                b.Expand(new Vector3(2.5f, 40f, 2.5f)); // tall, so nothing on a hill slips past in Y
                blocked.Add(b);
            }
            var square = new Bounds(new Vector3(0f, 0f, 1f), new Vector3(16f, 40f, 14f));
            var road = new Bounds(new Vector3(0f, 0f, -20f), new Vector3(4.5f, 40f, 28f));
            blocked.Add(square);
            blocked.Add(road);
            var zones = new List<Bounds>(blocked);

            Cobbles(AssetUtil.Group("Square"), square, road);

            AssetUtil.EnsureFolder("Assets/_Project/Art/Terrain/City");
            Transform looksRoot = AssetUtil.Group("Looks");
            var lookComp = looksRoot.gameObject.AddComponent<CityLook>();
            lookComp.cities = new string[Looks.Length];
            lookComp.looks = new GameObject[Looks.Length];
            lookComp.haze = new Color[Looks.Length];
            for (int i = 0; i < Looks.Length; i++)
            {
                Look l = Looks[i];
                Transform root = AssetUtil.Group(l.city, looksRoot);
                TerrainLayer[] layers =
                {
                    InnSceneBuilder.Layer(Dir + l.city + "_Ground.terrainlayer", l.ground, 8f),
                    InnSceneBuilder.Layer(Dir + l.city + "_Path.terrainlayer", l.path, 4f)
                };
                Terrain terrain = InnSceneBuilder.MakeTerrain(root, zones, Dir + l.city + ".asset", layers, Half, l.hills, 37f * (i + 1));
                var rng = new System.Random(1000 + i);
                Transform nature = AssetUtil.Group("Nature", root);
                var taken = new List<Bounds>(blocked);
                foreach (Scatter s in l.scatter)
                    Grow(s, nature, terrain, rng, taken);
                Border(l.border, nature, terrain, rng);
                lookComp.cities[i] = l.city;
                lookComp.looks[i] = root.gameObject;
                lookComp.haze[i] = l.haze;
            }
            lookComp.Show(0); // what the editor shows; the game picks by town in Awake

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.012f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.farClipPlane = 200f;
        }

        /// <summary>Square-cut stones over the market square and down the road towards the camera, gaps at the ragged edge.</summary>
        private static void Cobbles(Transform parent, Bounds square, Bounds road)
        {
            var rng = new System.Random(7);
            GameObject probe = AssetUtil.Spawn(N + "RockPath_Square_Wide.fbx", parent, Vector3.zero, Quaternion.identity);
            Bounds pb = AssetUtil.MeasureBounds(probe);
            Object.DestroyImmediate(probe);
            float sx = pb.size.x + 0.05f, sz = pb.size.z + 0.05f;
            foreach (Bounds area in new[] { square, road })
                for (float x = area.min.x + sx * 0.5f; x < area.max.x; x += sx)
                    for (float z = area.min.z + sz * 0.5f; z < area.max.z; z += sz)
                    {
                        bool edge = x - sx < area.min.x || x + sx > area.max.x || z - sz < area.min.z || z + sz > area.max.z;
                        if (edge && rng.NextDouble() < 0.35)
                            continue;
                        string piece = rng.NextDouble() < 0.8 ? "RockPath_Square_Wide.fbx" : "RockPath_Round_Wide.fbx";
                        GameObject go = AssetUtil.Spawn(N + piece, parent, Vector3.zero, Quaternion.Euler(0f, rng.Next(0, 4) * 90f, 0f));
                        Bounds b = AssetUtil.MeasureBounds(go);
                        go.transform.position += new Vector3(x - b.center.x, 0.01f, z - b.center.z);
                    }
        }

        private static void Grow(Scatter s, Transform parent, Terrain terrain, System.Random rng, List<Bounds> taken)
        {
            for (int i = 0; i < s.count; i++)
            {
                float a = Range(rng, 0f, Mathf.PI * 2f), r = Range(rng, s.minR, s.maxR);
                float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                if (s.solid && z < -8f && Mathf.Abs(x) < 14f)
                    continue; // keep the camera's view of the square open
                GameObject go = AssetUtil.Spawn(N + s.set[rng.Next(s.set.Length)], parent, new Vector3(x, Height(terrain, x, z), z),
                    Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f), Range(rng, s.minScale, s.maxScale));
                Bounds b = AssetUtil.MeasureBounds(go);
                if (Overlaps(b, taken))
                    Object.DestroyImmediate(go);
                else if (s.solid)
                    taken.Add(b);
            }
        }

        /// <summary>A ring of trees and rocks that hides the edge of the ground; open on the camera side.</summary>
        private static void Border(string[] trees, Transform parent, Terrain terrain, System.Random rng)
        {
            for (int i = 0; i < 70; i++)
            {
                float a = Range(rng, 0f, Mathf.PI * 2f), r = Range(rng, 31f, 39f);
                float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                if (z < -12f)
                    continue;
                string asset = i % 5 == 4 ? Rocks[rng.Next(Rocks.Length)] : trees[rng.Next(trees.Length)];
                AssetUtil.Spawn(N + asset, parent, new Vector3(x, Height(terrain, x, z), z), Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f), Range(rng, 1f, 1.5f));
            }
        }

        private static float Height(Terrain t, float x, float z) => t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y;

        private static bool Overlaps(Bounds b, List<Bounds> list)
        {
            for (int i = 0; i < list.Count; i++)
                if (b.Intersects(list[i]))
                    return true;
            return false;
        }

        private static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
    }
}
