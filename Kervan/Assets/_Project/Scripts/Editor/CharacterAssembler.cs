using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Builds unit prefabs: a Superhero base skeleton (Humanoid) wearing a Regular outfit, with the base body
    /// cut down to its head so nothing clips through the clothes. Monsters get the shared controller only.
    /// </summary>
    public static class CharacterAssembler
    {
        private const string Q = "Assets/ThirdParty/Quaternius/";
        private const string OutDir = "Assets/_Project/Prefabs/Units";
        private const string GenDir = "Assets/_Project/Art/Generated";
        public const string ControllerPath = "Assets/_Project/Art/Generated/Unit.controller";

        private struct Spec
        {
            public string name, body, outfit, hair, beard, outfitTex, rightHand, leftHand;
            public Vector3? rightEuler;
        }

        private static readonly Spec[] Units =
        {
            new Spec { name = "Guard", body = "Male", outfit = "Male_Peasant", hair = "Hair_Buzzed", rightHand = "Props/Models/Sword_Bronze", leftHand = "Props/Models/Shield_Wooden" },
            new Spec { name = "Archer", body = "Female", outfit = "Female_Ranger" },
            new Spec { name = "Mage", body = "Female", outfit = "Female_Peasant", hair = "Hair_Buns", outfitTex = "T_Peasant_2_BaseColor" },
            new Spec { name = "Merchant", body = "Male", outfit = "Male_Peasant", hair = "Hair_SimpleParted", beard = "Hair_Beard" },
            new Spec { name = "Bandit", body = "Male", outfit = "Male_Ranger", outfitTex = "T_Ranger_3_BaseColor", rightHand = "Props/Models/Axe_Bronze", rightEuler = new Vector3(180f, 0f, -90f) },
        };

        [MenuItem("Kervan/Karakterleri Olustur")]
        public static void BuildAll()
        {
            AssetUtil.EnsureFolder(OutDir);
            AssetUtil.EnsureFolder(GenDir);
            AnimatorController controller = BuildController();

            foreach (Spec s in Units)
                BuildUnit(s, controller);

            BuildMonster("Goblin", "Puglin", 1f, null, controller);
            BuildMonster("Imp", "Imp", 1f, null, controller);
            BuildMonster("BossImp", "Imp", 1.8f, "T_Imp_BaseColor_3", controller);
            AssetDatabase.SaveAssets();
        }

        private static AnimatorController BuildController()
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine sm = c.layers[0].stateMachine;
            AnimatorState idle = AddState(c, sm, "Idle", "Sword_Idle");
            sm.defaultState = idle;
            AddTriggered(c, sm, idle, "Attack", "Sword_Attack", true);
            AddTriggered(c, sm, idle, "Cast", "Spell_Simple_Shoot", true);
            AddTriggered(c, sm, idle, "Hit", "Hit_Chest", true);
            AddTriggered(c, sm, idle, "Die", "Death01", false);
            return c;
        }

        private static AnimatorState AddState(AnimatorController c, AnimatorStateMachine sm, string name, string clipName)
        {
            AnimatorState st = sm.AddState(name);
            st.motion = AssetUtil.Clip(Q + "Animations/UAL1_Standard.fbx", clipName);
            return st;
        }

        private static void AddTriggered(AnimatorController c, AnimatorStateMachine sm, AnimatorState idle, string trigger, string clip, bool returns)
        {
            c.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
            AnimatorState st = AddState(c, sm, trigger, clip);
            AnimatorStateTransition t = sm.AddAnyStateTransition(st);
            t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            t.duration = 0.1f;
            t.canTransitionToSelf = false;
            if (returns)
            {
                AnimatorStateTransition back = st.AddTransition(idle);
                back.hasExitTime = true;
                back.exitTime = 0.9f;
                back.duration = 0.15f;
            }
        }

        private static void BuildUnit(Spec s, AnimatorController controller)
        {
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Q + "Characters/Superhero_" + s.body + "_FullBody.fbx");
            GameObject root = Object.Instantiate(basePrefab);
            root.name = s.name;

            // Keep only the head of the base body; the outfit supplies everything below the neck.
            foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.name.StartsWith("Super", System.StringComparison.OrdinalIgnoreCase))
                    smr.sharedMesh = HeadOnlyMesh(smr, s.body);
            }

            Material outfitMat = s.outfitTex != null ? VariantMaterial(Q + "Outfits/Outfits/" + s.outfit + ".fbx", "Outfits/Textures/" + s.outfitTex) : null;
            Graft(root, Q + "Outfits/Outfits/" + s.outfit + ".fbx", outfitMat);
            if (s.hair != null) Graft(root, Q + "Characters/Hair/" + s.hair + ".fbx", null);
            if (s.beard != null) Graft(root, Q + "Characters/Hair/" + s.beard + ".fbx", null);
            if (s.rightHand != null) Attach(root, "hand_r", s.rightHand, s.rightEuler ?? new Vector3(0f, 0f, 90f));
            if (s.leftHand != null) Attach(root, "hand_l", s.leftHand, new Vector3(180f, 90f, 0f));

            Finish(root, controller);
        }

        private static void BuildMonster(string name, string model, float scale, string tex, AnimatorController controller)
        {
            GameObject root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Q + "Monsters/" + model + ".fbx"));
            root.name = name;
            root.transform.localScale = Vector3.one * scale;
            if (tex != null)
            {
                Material m = VariantMaterial(Q + "Monsters/" + model + ".fbx", "Monsters/Textures/" + tex);
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                    r.sharedMaterial = m;
            }
            Finish(root, controller);
        }

        private static void Finish(GameObject root, AnimatorController controller)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = Matte(mats[i]);
                r.sharedMaterials = mats;
            }

            Animator anim = root.GetComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(root, OutDir + "/" + root.name + ".prefab");
            Object.DestroyImmediate(root);
        }

        /// <summary>Moves every skinned mesh of a model onto <paramref name="root"/>'s skeleton, matching bones by name.</summary>
        private static void Graft(GameObject root, string modelPath, Material overrideMat)
        {
            GameObject src = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            foreach (SkinnedMeshRenderer smr in src.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var go = new GameObject(smr.name);
                go.transform.SetParent(root.transform, false);
                SkinnedMeshRenderer dst = go.AddComponent<SkinnedMeshRenderer>();
                dst.sharedMesh = smr.sharedMesh;
                Material[] mats = smr.sharedMaterials;
                if (overrideMat != null)
                {
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] != null && !mats[i].name.Contains("Regular")) mats[i] = overrideMat;
                }
                dst.sharedMaterials = mats;
                var bones = new Transform[smr.bones.Length];
                for (int i = 0; i < bones.Length; i++)
                    bones[i] = smr.bones[i] != null ? FindDeep(root.transform, smr.bones[i].name) : null;
                dst.bones = bones;
                dst.rootBone = smr.rootBone != null ? FindDeep(root.transform, smr.rootBone.name) : null;
                dst.localBounds = smr.localBounds;
                dst.updateWhenOffscreen = true;
            }
            Object.DestroyImmediate(src);
        }

        private static void Attach(GameObject root, string bone, string propPath, Vector3 euler)
        {
            Transform hand = FindDeep(root.transform, bone);
            GameObject prop = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Q + propPath + ".fbx"), hand, false);
            prop.name = propPath.Substring(propPath.LastIndexOf('/') + 1);
            prop.transform.localRotation = Quaternion.Euler(euler);
        }

        private static Mesh HeadOnlyMesh(SkinnedMeshRenderer smr, string body)
        {
            string path = GenDir + "/" + body + "_Head.asset";
            var cached = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (cached != null) return cached;

            Mesh src = smr.sharedMesh;
            var keep = new bool[smr.bones.Length];
            for (int i = 0; i < keep.Length; i++)
            {
                string n = smr.bones[i].name.ToLowerInvariant();
                keep[i] = n.StartsWith("head") || n.StartsWith("neck") || n.Contains("eye") || n.Contains("jaw");
            }

            BoneWeight[] w = src.boneWeights;
            Mesh head = Object.Instantiate(src);
            head.name = body + "_Head";
            for (int sub = 0; sub < src.subMeshCount; sub++)
            {
                int[] tris = src.GetTriangles(sub);
                int count = 0;
                var kept = new int[tris.Length];
                for (int t = 0; t < tris.Length; t += 3)
                {
                    if (!keep[w[tris[t]].boneIndex0] || !keep[w[tris[t + 1]].boneIndex0] || !keep[w[tris[t + 2]].boneIndex0])
                        continue;
                    kept[count++] = tris[t];
                    kept[count++] = tris[t + 1];
                    kept[count++] = tris[t + 2];
                }
                var trimmed = new int[count];
                System.Array.Copy(kept, trimmed, count);
                head.SetTriangles(trimmed, sub);
            }
            AssetDatabase.CreateAsset(head, path);
            return head;
        }

        private static Material VariantMaterial(string modelPath, string texRelPath)
        {
            string path = GenDir + "/" + texRelPath.Substring(texRelPath.LastIndexOf('/') + 1) + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            Material baseMat = null;
            foreach (Renderer r in AssetDatabase.LoadAssetAtPath<GameObject>(modelPath).GetComponentsInChildren<Renderer>())
                foreach (Material m in r.sharedMaterials)
                    if (baseMat == null && m != null && !m.name.Contains("Regular")) baseMat = m;
            var mat = new Material(baseMat);
            mat.SetTexture("_BaseMap", AssetUtil.FindTexture(Q + texRelPath));
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>
        /// The packs ship ORM maps that URP Lit reads as metallic, which makes cloth look like chrome.
        /// Cached copies drop the metallic map and keep base colour + normal.
        /// </summary>
        private static Material Matte(Material m)
        {
            if (m == null || AssetDatabase.GetAssetPath(m).StartsWith(GenDir + "/Matte_")) return m;
            string path = GenDir + "/Matte_" + m.name + ".mat";
            var cached = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (cached != null) return cached;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", m.GetTexture("_BaseMap"));
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.2f);
            Texture normal = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            Texture emission = m.HasProperty("_EmissionMap") ? m.GetTexture("_EmissionMap") : null;
            if (emission != null)
            {
                mat.SetTexture("_EmissionMap", emission);
                mat.SetColor("_EmissionColor", Color.white);
                mat.EnableKeyword("_EMISSION");
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        public static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
