using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>Small modular houses (same recipe as the inn's cottages) saved as prefabs for the map and cities.</summary>
    public static class BuildingPrefabs
    {
        public const string Dir = "Assets/_Project/Prefabs/Buildings";

        private static readonly (string name, string wall, string corner, int cols, int rows, string roof, string gable)[] Specs =
        {
            ("House_Plaster_Small", "Wall_Plaster", "Corner_Exterior_Wood.fbx", 2, 2, "Roof_RoundTiles_4x4.fbx", "Roof_Front_Brick4.fbx"),
            ("House_Brick_Small", "Wall_UnevenBrick", "Corner_Exterior_Brick.fbx", 2, 2, "Roof_RoundTiles_4x4.fbx", "Roof_Front_Brick4.fbx"),
            ("House_Plaster_Long", "Wall_Plaster", "Corner_Exterior_Wood.fbx", 2, 3, "Roof_RoundTiles_4x6.fbx", "Roof_Front_Brick4.fbx"),
        };

        public static string[] Paths
        {
            get
            {
                var p = new string[Specs.Length];
                for (int i = 0; i < Specs.Length; i++) p[i] = Dir + "/" + Specs[i].name + ".prefab";
                return p;
            }
        }

        [MenuItem("Kervan/Ev Prefablarini Olustur")]
        public static void BuildAll()
        {
            AssetUtil.EnsureFolder(Dir);
            foreach (var s in Specs)
            {
                GameObject root = Build(s.name, s.wall, s.corner, s.cols, s.rows, s.roof, s.gable);
                PrefabUtility.SaveAsPrefabAsset(root, Dir + "/" + s.name + ".prefab");
                Object.DestroyImmediate(root);
            }
        }

        private static GameObject Build(string name, string wall, string corner, int cols, int rows, string roof, string gable)
        {
            string v = AssetUtil.Village;
            Transform root = AssetUtil.Group(name);
            GameObject sample = AssetUtil.Spawn(v + wall + "_Straight.fbx", root, Vector3.zero, Quaternion.identity);
            Bounds wb = AssetUtil.MeasureBounds(sample);
            float w = wb.size.x > 0.1f ? wb.size.x : 2f, h = wb.size.y > 0.1f ? wb.size.y : 3.1f;
            float halfW = cols * w * 0.5f, halfD = rows * w * 0.5f;
            Object.DestroyImmediate(sample);

            for (int i = 0; i < cols; i++)
            {
                float x = -halfW + (i + 0.5f) * w;
                var front = new Vector3(x, 0f, -halfD);
                if (i == cols / 2)
                {
                    AssetUtil.Spawn(v + wall + "_Door_Flat.fbx", root, front, Quaternion.identity);
                    AssetUtil.Spawn(v + "DoorFrame_Flat_WoodDark.fbx", root, front, Quaternion.identity);
                    AssetUtil.Spawn(v + "Door_1_Flat.fbx", root, front, Quaternion.identity);
                }
                else
                {
                    AssetUtil.Spawn(v + wall + "_Window_Wide_Flat.fbx", root, front, Quaternion.identity);
                    AssetUtil.Spawn(v + "Window_Wide_Flat1.fbx", root, front, Quaternion.identity);
                }
                AssetUtil.Spawn(v + wall + "_Straight.fbx", root, new Vector3(x, 0f, halfD), Quaternion.Euler(0f, 180f, 0f));
            }
            for (int j = 0; j < rows; j++)
            {
                float z = -halfD + (j + 0.5f) * w;
                AssetUtil.Spawn(v + wall + "_Straight.fbx", root, new Vector3(-halfW, 0f, z), Quaternion.Euler(0f, 90f, 0f));
                AssetUtil.Spawn(v + wall + "_Straight.fbx", root, new Vector3(halfW, 0f, z), Quaternion.Euler(0f, -90f, 0f));
            }

            float cw = halfW + 0.1f, cd = halfD + 0.1f, roofY = h - 0.12f;
            for (int cx = -1; cx <= 1; cx += 2)
                for (int cz = -1; cz <= 1; cz += 2)
                    AssetUtil.Spawn(v + corner, root, new Vector3(cx * cw, 0f, cz * cd), Quaternion.identity);
            AssetUtil.Spawn(v + roof, root, new Vector3(0f, roofY, 0f), Quaternion.identity);
            AssetUtil.Spawn(v + gable, root, new Vector3(0f, roofY, -halfD), Quaternion.identity);
            AssetUtil.Spawn(v + gable, root, new Vector3(0f, roofY, halfD), Quaternion.Euler(0f, 180f, 0f));
            AssetUtil.Spawn(v + "Prop_Chimney.fbx", root, new Vector3(halfW * 0.45f, roofY + 0.4f, halfD * 0.3f), Quaternion.identity);
            return root.gameObject;
        }
    }
}
