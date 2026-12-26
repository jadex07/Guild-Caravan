using Game.Runtime;
using Game.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Editor
{
    /// <summary>Builds the Sprint 2 scenes (Boot, City), rebuilds the map and sets the build order.</summary>
    public static class SceneSetup
    {
        private const string Scenes = "Assets/_Project/Scenes/";
        private static readonly string[] BuildOrder = { SceneNames.Boot, SceneNames.Inn, SceneNames.WorldMap, SceneNames.City, SceneNames.Battle };

        [MenuItem("Kervan/Tum Sahneleri Kur")]
        public static void BuildAll()
        {
            BuildingPrefabs.BuildAll();
            if (AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/Units" }).Length == 0)
                CharacterAssembler.BuildAll();
            UIThemeBuilder.Build();
            BuildBoot();
            GoblinCave();
            WaysideEvents();
            Recruits();
            WorldMapSceneBuilder.Build();
            BuildCity();
            BuildBattle();

            var list = new EditorBuildSettingsScene[BuildOrder.Length];
            for (int i = 0; i < BuildOrder.Length; i++)
                list[i] = new EditorBuildSettingsScene(Scenes + BuildOrder[i] + ".unity", true);
            EditorBuildSettings.scenes = list;
            AssetDatabase.SaveAssets();
        }

        private static void BuildBoot()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            new GameObject("Bootstrap").AddComponent<Bootstrap>();
            InnLine line = new GameObject("InnLine").AddComponent<InnLine>();
            line.merchant = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Units/Merchant.prefab");
            line.envoy = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Units/Mage.prefab");
            line.march = WorldMapSceneBuilder.MarchController();
            EditorSceneManager.SaveScene(scene, Scenes + SceneNames.Boot + ".unity");
        }

        private static void BuildCity()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetUtil.Sun(new Vector3(42f, -40f, 0f), new Color(1f, 0.9f, 0.75f), 1.3f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.42f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.18f, 0.15f);

            // Houses ring a market square; the ground, nature and haze differ per town (CitySceneBuilder, CityLook).
            string[] houses = BuildingPrefabs.Paths;
            Transform town = AssetUtil.Group("Houses");
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f;
                var pos = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 14f;
                if (pos.z < -10f) continue; // leave the camera side open
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(houses[i % houses.Length]), town);
                go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos.normalized)); // doors sit on the -Z side, so face -Z to the square
            }

            Transform market = AssetUtil.Group("Market");
            string p = AssetUtil.Props;
            AssetUtil.Spawn(p + "Stall_Empty.fbx", market, new Vector3(-3.5f, 0f, 3f), Quaternion.Euler(0f, 160f, 0f));
            AssetUtil.Spawn(p + "Stall_Cart_Empty.fbx", market, new Vector3(3.5f, 0f, 2.5f), Quaternion.Euler(0f, 200f, 0f));
            AssetUtil.Spawn(p + "Barrel_Apples.fbx", market, new Vector3(-1.6f, 0f, 1.5f), Quaternion.identity);
            AssetUtil.Spawn(p + "Crate_Wooden.fbx", market, new Vector3(1.4f, 0f, 3.6f), Quaternion.Euler(0f, 25f, 0f));
            AssetUtil.Spawn(AssetUtil.Village + "Prop_Wagon.fbx", market, new Vector3(6.5f, 0f, -3f), Quaternion.Euler(0f, -60f, 0f));

            Transform people = AssetUtil.Group("People");
            Unit("Merchant", people, new Vector3(-3.4f, 0f, 1.6f), 20f);
            Unit("Guard", people, new Vector3(2.2f, 0f, -1.5f), -25f);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 11f, -17f), Quaternion.Euler(28f, 0f, 0f));
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            CitySceneBuilder.Dress(town, cam);

            EditorSceneManager.SaveScene(scene, Scenes + SceneNames.City + ".unity");
        }

        private const string Data = "Assets/_Project/Data/";

        /// <summary>Creates or updates a unit asset; data lives in assets, not code.</summary>
        private static UnitData UnitAsset(string file, string display, string prefab, int hp, int power, int speed, Reach reach, Move special = Move.Attack, int wage = 0)
        {
            AssetUtil.EnsureFolder(Data + "Units");
            string path = Data + "Units/" + file + ".asset";
            var u = AssetDatabase.LoadAssetAtPath<UnitData>(path);
            if (u == null)
            {
                u = ScriptableObject.CreateInstance<UnitData>();
                AssetDatabase.CreateAsset(u, path);
            }
            u.displayName = display;
            u.prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Units/" + prefab + ".prefab");
            u.hp = hp;
            u.power = power;
            u.speed = speed;
            u.special = special;
            u.reach = reach;
            u.wage = wage;
            EditorUtility.SetDirty(u);
            return u;
        }

        /// <summary>Creates or updates a loot asset.</summary>
        private static LootData LootAsset(string file, string display, int price, int weight)
        {
            AssetUtil.EnsureFolder(Data + "Loot");
            string path = Data + "Loot/" + file + ".asset";
            var l = AssetDatabase.LoadAssetAtPath<LootData>(path);
            if (l == null)
            {
                l = ScriptableObject.CreateInstance<LootData>();
                AssetDatabase.CreateAsset(l, path);
            }
            l.displayName = display;
            l.price = price;
            l.weight = weight;
            EditorUtility.SetDirty(l);
            return l;
        }

        /// <summary>The road ambush fight.</summary>
        private static EncounterData TestAmbush()
        {
            UnitData guard = UnitAsset("Guard", "Lider Şövalye", "Guard", 40, 6, 3, Reach.Melee, Move.Defend);
            guard.leader = true;
            UnitData goblin = UnitAsset("Goblin", "Goblin", "Goblin", 18, 4, 6, Reach.Melee);
            UnitData imp = UnitAsset("Imp", "İmp", "Imp", 26, 6, 2, Reach.Ranged);

            AssetUtil.EnsureFolder(Data + "Encounters");
            string path = Data + "Encounters/TestAmbush.asset";
            var e = AssetDatabase.LoadAssetAtPath<EncounterData>(path);
            if (e == null)
            {
                e = ScriptableObject.CreateInstance<EncounterData>();
                AssetDatabase.CreateAsset(e, path);
            }
            e.party = new[] { guard };
            e.wave = Wave("GoblinRaid", goblin, goblin, imp);
            e.reward = 30;
            e.loot = new[]
            {
                LootAsset("GoblinDagger", "Goblin Hançeri", 12, 2),
                LootAsset("SilverRing", "Gümüş Yüzük", 30, 1),
                LootAsset("ImpHorn", "İmp Boynuzu", 25, 3),
                LootAsset("IronIngot", "Demir Külçe", 40, 8)
            };
            EditorUtility.SetDirty(e);
            AssetDatabase.SaveAssets();
            return e;
        }

        /// <summary>The cave on the Han–Yesilvadi road: three goblins, then the goblins' guard with the treasure.</summary>
        private static CaveData GoblinCave()
        {
            EncounterData ambush = TestAmbush();
            UnitData goblin = ambush.Enemies[0], imp = ambush.Enemies[2];
            EncounterData first = Encounter("CaveRoom1", ambush.party, Wave("GoblinPack", goblin, goblin, goblin), 20, new LootData[0]);
            EncounterData last = Encounter("CaveRoom2", ambush.party, Wave("ImpGuard", goblin, goblin, imp), 40, new[]
            {
                LootAsset("CrystalCrown", "Kristal Taç", 60, 2),
                LootAsset("OldMap", "Eski Harita", 35, 1)
            });

            string path = Data + "Caves/GoblinCave.asset";
            AssetUtil.EnsureFolder(Data + "Caves");
            var cave = AssetDatabase.LoadAssetAtPath<CaveData>(path);
            if (cave == null)
            {
                cave = ScriptableObject.CreateInstance<CaveData>();
                AssetDatabase.CreateAsset(cave, path);
            }
            cave.displayName = "Goblin İni";
            cave.rooms = new[] { first, last };
            cave.roadA = SceneNames.HomeCity;
            cave.roadB = "Yesilvadi";
            cave.along = 0.75f;
            EditorUtility.SetDirty(cave);
            AssetDatabase.SaveAssets();
            return cave;
        }

        /// <summary>The soldiers for hire: two kinds at the inn and in every city.</summary>
        [MenuItem("Kervan/Askerleri Olustur")]
        public static void Recruits()
        {
            UnitData archer = UnitAsset("Archer", "Okçu", "Archer", 26, 9, 5, Reach.Ranged, wage: 8);
            UnitData mage = UnitAsset("Mage", "Büyücü", "Mage", 22, 7, 4, Reach.Ranged, Move.Spell, wage: 9);
            UnitData guard = UnitAsset("HiredGuard", "Muhafız", "Guard", 34, 6, 3, Reach.Melee, Move.Defend, wage: 5);
            UnitData mercenary = UnitAsset("Mercenary", "Paralı Asker", "Bandit", 28, 9, 4, Reach.Melee, wage: 6);

            AssetUtil.EnsureFolder("Assets/_Project/Resources");
            const string path = "Assets/_Project/Resources/Recruits.asset";
            var r = AssetDatabase.LoadAssetAtPath<RecruitData>(path);
            if (r == null)
            {
                r = ScriptableObject.CreateInstance<RecruitData>();
                AssetDatabase.CreateAsset(r, path);
            }
            r.offers = new[]
            {
                Offer(SceneNames.HomeCity, guard, 45), Offer(SceneNames.HomeCity, mercenary, 55),
                Offer("Kumkale", guard, 45), Offer("Kumkale", archer, 70),
                Offer("Demirgecit", mercenary, 55), Offer("Demirgecit", guard, 45),
                Offer("Yesilvadi", archer, 70), Offer("Yesilvadi", mage, 80),
                Offer("Tuzla", mage, 80), Offer("Tuzla", mercenary, 55)
            };
            EditorUtility.SetDirty(r);
            AssetDatabase.SaveAssets();
        }

        private static RecruitData.Offer Offer(string city, UnitData unit, int price) => new RecruitData.Offer { city = city, unit = unit, price = price };

        /// <summary>The bridge keeper, the wounded traveller and the trader, each on its own road.</summary>
        private static void WaysideEvents()
        {
            LootData goblet = LootAsset("SilverGoblet", "Gümüş Kadeh", 35, 2);
            Wayside("BridgeKeeper", RoadEvent.Bridge, "Köprü bekçisi", SceneNames.HomeCity, "Kumkale", 0.3f, 15, 20f, null);
            Wayside("WoundedTraveller", RoadEvent.Wounded, "Yaralı yolcu", SceneNames.HomeCity, "Demirgecit", 0.3f, 25, 10f, null);
            Wayside("Trader", RoadEvent.Trader, "Gezgin tüccar", "Yesilvadi", "Tuzla", 0.4f, 20, 0f, goblet);
            AssetDatabase.SaveAssets();
        }

        private static void Wayside(string file, RoadEvent kind, string display, string roadA, string roadB, float along, int gold, float delay, LootData loot)
        {
            AssetUtil.EnsureFolder(Data + "Wayside");
            string path = Data + "Wayside/" + file + ".asset";
            var w = AssetDatabase.LoadAssetAtPath<RoadEventData>(path);
            if (w == null)
            {
                w = ScriptableObject.CreateInstance<RoadEventData>();
                AssetDatabase.CreateAsset(w, path);
            }
            w.kind = kind;
            w.displayName = display;
            w.roadA = roadA;
            w.roadB = roadB;
            w.along = along;
            w.gold = gold;
            w.delay = delay;
            w.loot = loot;
            EditorUtility.SetDirty(w);
        }

        /// <summary>Creates or updates an enemy wave asset.</summary>
        private static EnemyWaveData Wave(string file, params UnitData[] enemies)
        {
            AssetUtil.EnsureFolder(Data + "Waves");
            string path = Data + "Waves/" + file + ".asset";
            var w = AssetDatabase.LoadAssetAtPath<EnemyWaveData>(path);
            if (w == null)
            {
                w = ScriptableObject.CreateInstance<EnemyWaveData>();
                AssetDatabase.CreateAsset(w, path);
            }
            w.enemies = enemies;
            EditorUtility.SetDirty(w);
            return w;
        }

        private static EncounterData Encounter(string file, UnitData[] party, EnemyWaveData wave, int reward, LootData[] loot)
        {
            string path = Data + "Encounters/" + file + ".asset";
            var e = AssetDatabase.LoadAssetAtPath<EncounterData>(path);
            if (e == null)
            {
                e = ScriptableObject.CreateInstance<EncounterData>();
                AssetDatabase.CreateAsset(e, path);
            }
            e.party = party;
            e.wave = wave;
            e.reward = reward;
            e.loot = loot;
            EditorUtility.SetDirty(e);
            return e;
        }

        /// <summary>A clearing with the test encounter lined up: party on the left, enemies on the right.</summary>
        private static void BuildBattle()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetUtil.Sun(new Vector3(48f, -30f, 0f), new Color(1f, 0.93f, 0.8f), 1.3f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.2f, 0.15f);

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            ground.GetComponent<Renderer>().sharedMaterial = AssetUtil.ColorMaterial("Assets/_Project/Art/Materials/BattleGround.mat", new Color(0.45f, 0.55f, 0.3f));

            Transform nature = AssetUtil.Group("Nature");
            string[] trees = { "CommonTree_1.fbx", "Pine_2.fbx", "CommonTree_3.fbx", "Pine_1.fbx", "CommonTree_2.fbx", "Pine_3.fbx" };
            for (int i = 0; i < 9; i++)
                AssetUtil.Spawn(AssetUtil.Nature + trees[i % trees.Length], nature, new Vector3(-12f + i * 3f, 0f, 8f + (i % 3) * 2.5f), Quaternion.Euler(0f, i * 40f, 0f), 1.4f);
            AssetUtil.Spawn(AssetUtil.Nature + "Rock_Medium_1.fbx", nature, new Vector3(-7f, 0f, 3f), Quaternion.identity);
            AssetUtil.Spawn(AssetUtil.Nature + "Rock_Medium_2.fbx", nature, new Vector3(7.5f, 0f, 4f), Quaternion.Euler(0f, 70f, 0f));

            EncounterData encounter = TestAmbush();
            Battle battle = encounter.ToBattle();
            Transform fighters = AssetUtil.Group("Fighters");
            var animators = new Animator[battle.Fighters.Length];
            int party = 0, enemy = 0;
            for (int i = 0; i < animators.Length; i++)
            {
                Fighter f = battle.Fighters[i];
                bool ours = f.Side == Side.Party;
                int row = ours ? party++ : enemy++;
                float x = 1.6f + row * 1.5f; // single file, front of the line nearest the enemy
                var pos = new Vector3(ours ? -x : x, 0f, 0f);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(encounter.Unit(i).prefab, fighters);
                go.name = f.Name;
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, ours ? 100f : -100f, 0f)); // models face +Z; turn slightly to camera
                var col = go.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 0.9f, 0f);
                col.height = 1.8f;
                col.radius = 0.45f;
                animators[i] = go.GetComponent<Animator>();
            }
            BattleView view = new GameObject("BattleView").AddComponent<BattleView>();
            view.encounter = encounter;
            view.fighters = animators;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 3.5f, -9f);
            camGo.transform.LookAt(new Vector3(0f, 1f, 0f));
            camGo.AddComponent<Camera>().fieldOfView = 45f;

            EditorSceneManager.SaveScene(scene, Scenes + SceneNames.Battle + ".unity");
        }

        private static void Unit(string name, Transform parent, Vector3 pos, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Units/" + name + ".prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        }

        /// <summary>Batch entry: render the game scenes to Logs/Screens (run after BuildAll in a separate launch).</summary>
        public static void Capture()
        {
            foreach (string name in new[] { SceneNames.Inn, SceneNames.WorldMap, SceneNames.City, SceneNames.Battle })
            {
                EditorSceneManager.OpenScene(Scenes + name + ".unity");
                AnimationClip idle = AssetUtil.Clip("Assets/ThirdParty/Quaternius/Animations/UAL1_Standard.fbx", "Sword_Idle");
                foreach (Animator a in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
                    idle.SampleAnimation(a.gameObject, 0.4f);
                AssetUtil.Screenshot(Camera.main, name + ".png");
                CityLook look = Object.FindAnyObjectByType<CityLook>();
                for (int i = 0; look != null && i < look.cities.Length; i++)
                {
                    look.Show(i);
                    AssetUtil.Screenshot(Camera.main, name + "_" + look.cities[i] + ".png");
                }
            }
        }
    }
}
