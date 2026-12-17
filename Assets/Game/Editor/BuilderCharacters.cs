using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace ForgottenTemple.EditorTools
{
    /// <summary>Low-poly characters (built from primitives + pack weapons) and gameplay prefabs.</summary>
    public static partial class TempleBuilder
    {
        static string P(string name) => $"{PrefabDir}/{name}.prefab";
        static GameObject LoadPrefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(P(name));

        static GameObject Inst(string name, Transform parent, Vector3 pos, float yaw = 0)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab(name), parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            return go;
        }

        static void MakeDynamic(GameObject g) { foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false; }

        static void SavePrefab(GameObject g, string name)
        {
            MakeDynamicIfCharacter(g);
            PrefabUtility.SaveAsPrefabAsset(g, P(name));
            Object.DestroyImmediate(g);
        }

        static void MakeDynamicIfCharacter(GameObject g) => MakeDynamic(g);

        static Transform Joint(string name, Transform parent, Vector3 localPos)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            return g.transform;
        }

        static void BuildPrefabs()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SavePrefab(BuildExplorer(), "Explorer");
            SavePrefab(BuildJoker(), "JokerGuardian");
            SavePrefab(BuildSentinel(), "Sentinel");
            SavePrefab(BuildKey(), "AncientKey");
            SavePrefab(BuildHeart(), "HeartOfEternity");
            SavePrefab(BuildHealthRelic(), "HealthRelic");
            SavePrefab(BuildSpikeStrip(), "SpikeStrip");
            SavePrefab(BuildMace(), "SwingingMace");
            SavePrefab(BuildSymbolPillar(), "SymbolPillar");
            SavePrefab(BuildStoneDoor(false), "StoneDoor");
            SavePrefab(BuildStoneDoor(true), "IronGate");
            SavePrefab(BuildLever(), "Lever");
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ explorer
        static GameObject BuildExplorer()
        {
            var root = new GameObject("Explorer");
            root.tag = "Player";
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.92f, 0); cc.stepOffset = 0.45f; cc.slopeLimit = 50; cc.skinWidth = 0.05f;
            root.AddComponent<PlayerHealth>();
            root.AddComponent<PlayerController>();
            root.AddComponent<PlayerCombat>();
            root.AddComponent<PlayerInteractor>();
            var anim = root.AddComponent<PlayerAnimator>();

            var visual = new GameObject("Visual"); visual.transform.SetParent(root.transform, false);
            var rig = visual.AddComponent<ProceduralRig>();
            anim.rig = rig;
            var body = Joint("Body", visual.transform, new Vector3(0, 0.95f, 0)); rig.body = body;
            var hips = Joint("Hips", body, Vector3.zero); rig.hips = hips;

            // legs
            for (int s = -1; s <= 1; s += 2)
            {
                var leg = Joint(s < 0 ? "LegL" : "LegR", hips, new Vector3(0.12f * s, -0.04f, 0));
                Prim(PrimitiveType.Capsule, "Thigh", leg, new Vector3(0, -0.22f, 0), new Vector3(0.19f, 0.25f, 0.19f), M("Pants"));
                Prim(PrimitiveType.Cube, "Pocket", leg, new Vector3(0.1f * s, -0.24f, 0.01f), new Vector3(0.05f, 0.16f, 0.14f), M("Pants"));
                var shin = Joint("Shin", leg, new Vector3(0, -0.45f, 0));
                Prim(PrimitiveType.Capsule, "Calf", shin, new Vector3(0, -0.19f, 0), new Vector3(0.16f, 0.22f, 0.16f), M("Pants"));
                Prim(PrimitiveType.Cylinder, "BootTop", shin, new Vector3(0, -0.3f, 0), new Vector3(0.18f, 0.08f, 0.18f), M("Boots"));
                Prim(PrimitiveType.Cube, "Boot", shin, new Vector3(0, -0.41f, 0.05f), new Vector3(0.17f, 0.13f, 0.3f), M("Boots"));
                Prim(PrimitiveType.Cube, "Sole", shin, new Vector3(0, -0.475f, 0.05f), new Vector3(0.18f, 0.03f, 0.31f), M("Belt"));
                if (s < 0) { rig.legL = leg; rig.shinL = shin; } else { rig.legR = leg; rig.shinR = shin; }
            }
            Prim(PrimitiveType.Cube, "Pelvis", hips, new Vector3(0, 0.03f, 0), new Vector3(0.38f, 0.22f, 0.24f), M("Pants"));
            Prim(PrimitiveType.Cube, "Belt", hips, new Vector3(0, 0.12f, 0), new Vector3(0.4f, 0.07f, 0.26f), M("Belt"));
            Prim(PrimitiveType.Cube, "Buckle", hips, new Vector3(0, 0.12f, 0.135f), new Vector3(0.07f, 0.06f, 0.02f), M("BronzeMetal"));
            Prim(PrimitiveType.Cube, "PouchL", hips, new Vector3(-0.2f, 0.06f, 0.06f), new Vector3(0.08f, 0.12f, 0.1f), M("Vest"));
            Prim(PrimitiveType.Cube, "PouchR", hips, new Vector3(0.2f, 0.06f, 0.06f), new Vector3(0.08f, 0.12f, 0.1f), M("Vest"));
            Prim(PrimitiveType.Cube, "PouchB", hips, new Vector3(0.12f, 0.06f, -0.14f), new Vector3(0.12f, 0.12f, 0.07f), M("Vest"));

            // torso
            var spine = Joint("Spine", hips, new Vector3(0, 0.12f, 0)); rig.spine = spine;
            Prim(PrimitiveType.Cube, "Shirt", spine, new Vector3(0, 0.27f, 0), new Vector3(0.42f, 0.46f, 0.24f), M("Shirt"));
            Prim(PrimitiveType.Cube, "Chest", spine, new Vector3(0, 0.36f, 0.01f), new Vector3(0.46f, 0.22f, 0.26f), M("Shirt"));
            Prim(PrimitiveType.Cube, "VestL", spine, new Vector3(-0.14f, 0.28f, 0.005f), new Vector3(0.18f, 0.44f, 0.275f), M("Vest"));
            Prim(PrimitiveType.Cube, "VestR", spine, new Vector3(0.14f, 0.28f, 0.005f), new Vector3(0.18f, 0.44f, 0.275f), M("Vest"));
            Prim(PrimitiveType.Cube, "VestBack", spine, new Vector3(0, 0.28f, -0.03f), new Vector3(0.47f, 0.44f, 0.22f), M("Vest"));
            Prim(PrimitiveType.Cube, "Strap", spine, new Vector3(0, 0.3f, 0.145f), new Vector3(0.06f, 0.56f, 0.02f), M("Belt"), new Vector3(0, 0, 38));
            Prim(PrimitiveType.Cube, "StrapBack", spine, new Vector3(0, 0.3f, -0.145f), new Vector3(0.06f, 0.56f, 0.02f), M("Belt"), new Vector3(0, 0, -38));
            Prim(PrimitiveType.Cube, "Satchel", spine, new Vector3(-0.27f, 0.02f, -0.02f), new Vector3(0.1f, 0.2f, 0.24f), M("Vest"));
            Prim(PrimitiveType.Cube, "SatchelFlap", spine, new Vector3(-0.32f, 0.07f, -0.02f), new Vector3(0.02f, 0.12f, 0.25f), M("Belt"));
            Prim(PrimitiveType.Cube, "Pack", spine, new Vector3(0, 0.25f, -0.19f), new Vector3(0.3f, 0.32f, 0.12f), M("Pants"));
            Prim(PrimitiveType.Cylinder, "Bedroll", spine, new Vector3(0, 0.44f, -0.2f), new Vector3(0.12f, 0.17f, 0.12f), M("Scarf"), new Vector3(0, 0, 90));
            Prim(PrimitiveType.Cylinder, "Scarf", spine, new Vector3(0, 0.52f, 0), new Vector3(0.3f, 0.05f, 0.27f), M("Scarf"));
            Prim(PrimitiveType.Cube, "ScarfKnot", spine, new Vector3(0.04f, 0.45f, 0.13f), new Vector3(0.09f, 0.14f, 0.04f), M("Scarf"), new Vector3(0, 0, -12));

            // arms
            for (int s = -1; s <= 1; s += 2)
            {
                var arm = Joint(s < 0 ? "ArmL" : "ArmR", spine, new Vector3(0.27f * s, 0.47f, 0));
                Prim(PrimitiveType.Sphere, "Shoulder", arm, new Vector3(0, -0.02f, 0), new Vector3(0.15f, 0.13f, 0.15f), M("Shirt"));
                Prim(PrimitiveType.Capsule, "Upper", arm, new Vector3(0, -0.15f, 0), new Vector3(0.13f, 0.16f, 0.13f), M("Shirt"));
                Prim(PrimitiveType.Cylinder, "Cuff", arm, new Vector3(0, -0.27f, 0), new Vector3(0.14f, 0.03f, 0.14f), M("Shirt"));
                var fore = Joint("Forearm", arm, new Vector3(0, -0.3f, 0));
                Prim(PrimitiveType.Capsule, "Lower", fore, new Vector3(0, -0.12f, 0), new Vector3(0.11f, 0.14f, 0.11f), M("Skin"));
                Prim(PrimitiveType.Cylinder, "GloveCuff", fore, new Vector3(0, -0.2f, 0), new Vector3(0.12f, 0.04f, 0.12f), M("Gloves"));
                Prim(PrimitiveType.Cube, "Glove", fore, new Vector3(0, -0.29f, 0.01f), new Vector3(0.1f, 0.13f, 0.1f), M("Gloves"));
                if (s < 0) { rig.armL = arm; rig.forearmL = fore; }
                else
                {
                    rig.armR = arm; rig.forearmR = fore;
                    var hand = Joint("WeaponSocket", fore, new Vector3(0, -0.3f, 0.02f));
                    // yaw 270: hilt (pommel gem) toward the back, blade pointing forward
                    var w = Place(EG + "Weapons/CGM_ENV_WEP_khopesh4.prefab", hand, hand.position, 270, 1, Anchor.Center, new Vector3(0, 0, 0.95f), false, true);
                    if (w)
                    {
                        // put the grip (just ahead of the pommel, at the top of the bounds) into the glove
                        var wb = WorldBounds(w);
                        var grip = new Vector3(wb.center.x, wb.max.y - 0.035f, wb.min.z + 0.09f);
                        w.transform.position += hand.position - grip;
                        w.transform.RotateAround(hand.position, Vector3.right, -18f); // tip slightly raised
                        w.name = "Khopesh"; rig.weapon = w.transform; MakeDynamic(w);
                    }
                }
            }

            // head
            var head = Joint("Head", spine, new Vector3(0, 0.56f, 0)); rig.head = head;
            Prim(PrimitiveType.Cylinder, "Neck", head, new Vector3(0, 0.0f, 0), new Vector3(0.12f, 0.06f, 0.12f), M("Skin"));
            Prim(PrimitiveType.Sphere, "Skull", head, new Vector3(0, 0.16f, 0), new Vector3(0.23f, 0.27f, 0.25f), M("Skin"));
            Prim(PrimitiveType.Sphere, "Hair", head, new Vector3(0, 0.22f, -0.02f), new Vector3(0.25f, 0.21f, 0.26f), M("Hair"));
            Prim(PrimitiveType.Cube, "Fringe", head, new Vector3(0.02f, 0.27f, 0.08f), new Vector3(0.2f, 0.06f, 0.08f), M("Hair"), new Vector3(10, 0, -8));
            Prim(PrimitiveType.Sphere, "Beard", head, new Vector3(0, 0.075f, 0.06f), new Vector3(0.205f, 0.14f, 0.15f), M("Hair"));
            Prim(PrimitiveType.Sphere, "Mouth", head, new Vector3(0, 0.1f, 0.128f), new Vector3(0.05f, 0.012f, 0.01f), M("Eye"));
            Prim(PrimitiveType.Cube, "Moustache", head, new Vector3(0, 0.11f, 0.125f), new Vector3(0.11f, 0.025f, 0.02f), M("Hair"));
            Prim(PrimitiveType.Cube, "Nose", head, new Vector3(0, 0.15f, 0.125f), new Vector3(0.035f, 0.06f, 0.04f), M("Skin"));
            Prim(PrimitiveType.Sphere, "EyeL", head, new Vector3(-0.045f, 0.19f, 0.112f), Vector3.one * 0.022f, M("Eye"));
            Prim(PrimitiveType.Sphere, "EyeR", head, new Vector3(0.045f, 0.19f, 0.112f), Vector3.one * 0.022f, M("Eye"));
            Prim(PrimitiveType.Cube, "BrowL", head, new Vector3(-0.045f, 0.215f, 0.115f), new Vector3(0.05f, 0.012f, 0.015f), M("Hair"));
            Prim(PrimitiveType.Cube, "BrowR", head, new Vector3(0.045f, 0.215f, 0.115f), new Vector3(0.05f, 0.012f, 0.015f), M("Hair"));
            Prim(PrimitiveType.Sphere, "EarL", head, new Vector3(-0.115f, 0.16f, 0), new Vector3(0.03f, 0.06f, 0.04f), M("Skin"));
            Prim(PrimitiveType.Sphere, "EarR", head, new Vector3(0.115f, 0.16f, 0), new Vector3(0.03f, 0.06f, 0.04f), M("Skin"));

            // warm "lantern" fill so the dark dungeon stays readable around the explorer
            PointLight(root.transform, new Vector3(0, 2.2f, 0.4f), new Color(1f, 0.78f, 0.5f), 1.3f, 8f, false, false, "LanternFill");
            SetLayerRecursive(root, LayerPlayer);
            return root;
        }

        // ------------------------------------------------------------------ joker guardian
        static GameObject BuildJoker()
        {
            var root = new GameObject("JokerGuardian");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.8f; agent.height = 3f; agent.speed = 3.6f; agent.angularSpeed = 400; agent.acceleration = 14; agent.baseOffset = 0;
            var col = root.AddComponent<CapsuleCollider>(); col.radius = 0.85f; col.height = 3.2f; col.center = new Vector3(0, 1.6f, 0);
            root.AddComponent<HitFlash>();
            root.AddComponent<BossHealth>();
            var ai = root.AddComponent<BossAI>();
            ai.projectileMaterial = M("Orb"); ai.telegraphMaterial = M("Telegraph");

            var visual = new GameObject("Visual"); visual.transform.SetParent(root.transform, false);
            var rig = visual.AddComponent<ProceduralRig>(); ai.rig = rig;
            var body = Joint("Body", visual.transform, new Vector3(0, 1.55f, 0)); rig.body = body;
            var hips = Joint("Hips", body, Vector3.zero); rig.hips = hips;
            // floating robe (cone pointing up, cut by torso)
            MeshObj(coneMesh, "Robe", hips, new Vector3(0, -1.3f, 0), new Vector3(1.7f, 1.9f, 1.7f), M("Harlequin"));
            MeshObj(torusMesh, "Hem", hips, new Vector3(0, -1.26f, 0), new Vector3(1.66f, 1.2f, 1.66f), M("GoldMetal"));
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var tip = MeshObj(coneMesh, "HemPoint", hips, Quaternion.Euler(0, a, 0) * new Vector3(0, -1.32f, 0.78f), new Vector3(0.22f, 0.35f, 0.22f), M(i % 2 == 0 ? "CrimsonCloth" : "BlackCloth"), new Vector3(180, a, 0));
                tip.transform.localRotation = Quaternion.Euler(0, a, 0) * Quaternion.Euler(165, 0, 0);
            }

            var spine = Joint("Spine", hips, new Vector3(0, -0.1f, 0)); rig.spine = spine;
            Prim(PrimitiveType.Cube, "Torso", spine, new Vector3(0, 0.45f, 0), new Vector3(0.66f, 0.85f, 0.4f), M("Harlequin"));
            Prim(PrimitiveType.Cube, "Sash", spine, new Vector3(0, 0.12f, 0), new Vector3(0.7f, 0.12f, 0.44f), M("GoldMetal"));
            Prim(PrimitiveType.Cube, "Gem", spine, new Vector3(0, 0.12f, 0.23f), new Vector3(0.1f, 0.1f, 0.03f), M("CrimsonGlow"), new Vector3(0, 0, 45));
            Prim(PrimitiveType.Cylinder, "RuffA", spine, new Vector3(0, 0.9f, 0), new Vector3(1.0f, 0.05f, 0.8f), M("CrimsonCloth"));
            Prim(PrimitiveType.Cylinder, "RuffB", spine, new Vector3(0, 0.95f, 0), new Vector3(0.85f, 0.05f, 0.68f), M("BlackCloth"));
            for (int i = 0; i < 10; i++)
            {
                float a = i * 36f;
                var spk = MeshObj(coneMesh, "RuffSpike", spine, new Vector3(0, 0.92f, 0) + Quaternion.Euler(0, a, 0) * new Vector3(0, 0, 0.42f), new Vector3(0.12f, 0.3f, 0.12f), M(i % 2 == 0 ? "GoldMetal" : "CrimsonCloth"));
                spk.transform.localRotation = Quaternion.Euler(0, a, 0) * Quaternion.Euler(80, 0, 0);
            }
            Prim(PrimitiveType.Sphere, "PadL", spine, new Vector3(-0.42f, 0.8f, 0), new Vector3(0.3f, 0.22f, 0.3f), M("GoldMetal"));
            Prim(PrimitiveType.Sphere, "PadR", spine, new Vector3(0.42f, 0.8f, 0), new Vector3(0.3f, 0.22f, 0.3f), M("GoldMetal"));

            for (int s = -1; s <= 1; s += 2)
            {
                var arm = Joint(s < 0 ? "ArmL" : "ArmR", spine, new Vector3(0.45f * s, 0.78f, 0));
                Prim(PrimitiveType.Capsule, "Upper", arm, new Vector3(0, -0.27f, 0), new Vector3(0.18f, 0.29f, 0.18f), M("BlackCloth"));
                var fore = Joint("Forearm", arm, new Vector3(0, -0.55f, 0));
                Prim(PrimitiveType.Capsule, "Lower", fore, new Vector3(0, -0.25f, 0), new Vector3(0.16f, 0.27f, 0.16f), M("CrimsonCloth"));
                Prim(PrimitiveType.Cylinder, "Bracer", fore, new Vector3(0, -0.4f, 0), new Vector3(0.2f, 0.08f, 0.2f), M("GoldMetal"));
                Prim(PrimitiveType.Cube, "Hand", fore, new Vector3(0, -0.55f, 0.02f), new Vector3(0.14f, 0.16f, 0.12f), M("Porcelain"));
                for (int f = -1; f <= 1; f++)
                {
                    var claw = MeshObj(coneMesh, "Claw", fore, new Vector3(f * 0.045f, -0.62f, 0.04f), new Vector3(0.05f, 0.16f, 0.05f), M("GoldMetal"));
                    claw.transform.localRotation = Quaternion.Euler(170, 0, 0);
                }
                if (s < 0) { rig.armL = arm; rig.forearmL = fore; }
                else
                {
                    rig.armR = arm; rig.forearmR = fore;
                    var staff = Joint("Staff", fore, new Vector3(0, -0.56f, 0.06f));
                    staff.localRotation = Quaternion.Euler(-90, 0, 0); // points forward when arm hangs; up when raised
                    rig.weapon = staff;
                    Prim(PrimitiveType.Cylinder, "Shaft", staff, new Vector3(0, 0.5f, 0), new Vector3(0.07f, 1.35f, 0.07f), M("GoldMetal"));
                    Prim(PrimitiveType.Cylinder, "Grip", staff, new Vector3(0, 0.1f, 0), new Vector3(0.09f, 0.25f, 0.09f), M("BlackCloth"));
                    MeshObj(torusMesh, "Crescent", staff, new Vector3(0, 1.95f, 0), new Vector3(0.75f, 0.9f, 0.75f), M("GoldMetal"), new Vector3(90, 0, 0));
                    MeshObj(octaMesh, "StaffGem", staff, new Vector3(0, 1.95f, 0), new Vector3(0.28f, 0.42f, 0.28f), M("CyanCrystal"));
                    var tip = Joint("StaffTip", staff, new Vector3(0, 1.95f, 0)); ai.staffTip = tip;
                    var sl = PointLight(tip, tip.position, new Color(0f, 0.9f, 1f), 1.5f, 6f); sl.transform.SetParent(tip, true); ai.staffLight = sl;
                }
            }

            var head = Joint("Head", spine, new Vector3(0, 0.98f, 0)); rig.head = head;
            Prim(PrimitiveType.Sphere, "Skull", head, new Vector3(0, 0.27f, 0), new Vector3(0.44f, 0.52f, 0.42f), M("Porcelain"));
            var face = Prim(PrimitiveType.Quad, "Mask", head, new Vector3(0, 0.27f, 0.212f), new Vector3(0.42f, 0.5f, 1f), M("MaskFace"), new Vector3(0, 180, 0));
            Prim(PrimitiveType.Cylinder, "HatBand", head, new Vector3(0, 0.47f, 0), new Vector3(0.48f, 0.05f, 0.46f), M("GoldMetal"));
            (Vector3 rot, string mat)[] horns = { (new Vector3(0, 0, 55), "CrimsonCloth"), (new Vector3(0, 0, -55), "BlackCloth"), (new Vector3(-35, 0, 0), "CrimsonCloth") };
            foreach (var (rot, mat) in horns)
            {
                var pivot = Joint("Horn", head, new Vector3(0, 0.48f, 0));
                pivot.localRotation = Quaternion.Euler(rot);
                MeshObj(coneMesh, "HornCone", pivot, Vector3.zero, new Vector3(0.24f, 0.75f, 0.24f), M(mat));
                Prim(PrimitiveType.Sphere, "Bell", pivot, new Vector3(0, 0.78f, 0), Vector3.one * 0.13f, M("GoldMetal"));
            }
            var eye = PointLight(head, head.position + new Vector3(0, 0.33f, 0.45f), new Color(0.9f, 0.05f, 0.2f), 0.8f, 1.6f, false, false, "EyeGlow");
            eye.transform.SetParent(head, true); ai.eyeLight = eye;
            SetLayerRecursive(root, LayerEnemy);
            return root;
        }

        // ------------------------------------------------------------------ sentinel
        static GameObject BuildSentinel()
        {
            var root = new GameObject("Sentinel");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.5f; agent.height = 2.2f; agent.speed = 3.2f; agent.angularSpeed = 360; agent.acceleration = 12; agent.stoppingDistance = 1.6f;
            var col = root.AddComponent<CapsuleCollider>(); col.radius = 0.5f; col.height = 2.2f; col.center = new Vector3(0, 1.1f, 0);
            root.AddComponent<HitFlash>();
            var en = root.AddComponent<SentinelEnemy>();
            var visual = new GameObject("Visual"); visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = Vector3.one * 1.15f;
            var rig = visual.AddComponent<ProceduralRig>(); en.rig = rig;
            var stone = M("SentinelStone"); var band = M("Sandstone"); var gold = M("BronzeMetal");
            var body = Joint("Body", visual.transform, new Vector3(0, 0.95f, 0)); rig.body = body;
            var hips = Joint("Hips", body, Vector3.zero); rig.hips = hips;
            for (int s = -1; s <= 1; s += 2)
            {
                var leg = Joint(s < 0 ? "LegL" : "LegR", hips, new Vector3(0.13f * s, -0.04f, 0));
                Prim(PrimitiveType.Cube, "Thigh", leg, new Vector3(0, -0.22f, 0), new Vector3(0.2f, 0.44f, 0.2f), stone);
                var shin = Joint("Shin", leg, new Vector3(0, -0.45f, 0));
                Prim(PrimitiveType.Cube, "Calf", shin, new Vector3(0, -0.2f, 0), new Vector3(0.18f, 0.42f, 0.18f), stone);
                Prim(PrimitiveType.Cube, "Wrap", shin, new Vector3(0, -0.12f, 0), new Vector3(0.2f, 0.06f, 0.2f), band);
                Prim(PrimitiveType.Cube, "Foot", shin, new Vector3(0, -0.43f, 0.05f), new Vector3(0.19f, 0.1f, 0.3f), stone);
                if (s < 0) { rig.legL = leg; rig.shinL = shin; } else { rig.legR = leg; rig.shinR = shin; }
            }
            Prim(PrimitiveType.Cube, "Kilt", hips, new Vector3(0, -0.05f, 0), new Vector3(0.46f, 0.3f, 0.3f), band);
            Prim(PrimitiveType.Cube, "KiltGold", hips, new Vector3(0, 0.08f, 0), new Vector3(0.48f, 0.06f, 0.32f), gold);
            var spine = Joint("Spine", hips, new Vector3(0, 0.12f, 0)); rig.spine = spine;
            Prim(PrimitiveType.Cube, "Torso", spine, new Vector3(0, 0.28f, 0), new Vector3(0.5f, 0.5f, 0.3f), stone);
            Prim(PrimitiveType.Cube, "Collar", spine, new Vector3(0, 0.5f, 0), new Vector3(0.56f, 0.1f, 0.34f), gold);
            for (int k = 0; k < 3; k++) Prim(PrimitiveType.Cube, "Band", spine, new Vector3(0, 0.1f + k * 0.13f, 0), new Vector3(0.52f, 0.04f, 0.32f), band, new Vector3(0, 0, k % 2 == 0 ? 6 : -6));
            for (int s = -1; s <= 1; s += 2)
            {
                var arm = Joint(s < 0 ? "ArmL" : "ArmR", spine, new Vector3(0.32f * s, 0.47f, 0));
                Prim(PrimitiveType.Cube, "Upper", arm, new Vector3(0, -0.15f, 0), new Vector3(0.15f, 0.32f, 0.15f), stone);
                var fore = Joint("Forearm", arm, new Vector3(0, -0.3f, 0));
                Prim(PrimitiveType.Cube, "Lower", fore, new Vector3(0, -0.14f, 0), new Vector3(0.14f, 0.3f, 0.14f), stone);
                Prim(PrimitiveType.Cube, "Bracer", fore, new Vector3(0, -0.12f, 0), new Vector3(0.16f, 0.08f, 0.16f), gold);
                Prim(PrimitiveType.Cube, "Fist", fore, new Vector3(0, -0.32f, 0), new Vector3(0.14f, 0.12f, 0.14f), stone);
                if (s < 0) { rig.armL = arm; rig.forearmL = fore; } else { rig.armR = arm; rig.forearmR = fore; }
            }
            var head = Joint("Head", spine, new Vector3(0, 0.56f, 0)); rig.head = head;
            Prim(PrimitiveType.Cube, "Skull", head, new Vector3(0, 0.15f, 0), new Vector3(0.26f, 0.26f, 0.28f), stone);
            Prim(PrimitiveType.Cube, "Snout", head, new Vector3(0, 0.1f, 0.2f), new Vector3(0.12f, 0.1f, 0.2f), stone);
            Prim(PrimitiveType.Cube, "Headdress", head, new Vector3(0, 0.12f, -0.08f), new Vector3(0.36f, 0.3f, 0.2f), band);
            MeshObj(coneMesh, "EarL", head, new Vector3(-0.09f, 0.27f, -0.02f), new Vector3(0.1f, 0.28f, 0.06f), stone);
            MeshObj(coneMesh, "EarR", head, new Vector3(0.09f, 0.27f, -0.02f), new Vector3(0.1f, 0.28f, 0.06f), stone);
            Prim(PrimitiveType.Sphere, "EyeL", head, new Vector3(-0.07f, 0.18f, 0.14f), Vector3.one * 0.05f, M("AmberGlow"));
            Prim(PrimitiveType.Sphere, "EyeR", head, new Vector3(0.07f, 0.18f, 0.14f), Vector3.one * 0.05f, M("AmberGlow"));
            var l = PointLight(head, head.position + new Vector3(0, 0.2f, 0.3f), new Color(1f, 0.5f, 0.1f), 1.5f, 3f, false, false, "EyeGlow");
            l.transform.SetParent(head, true); en.eyeLight = l;
            SetLayerRecursive(root, LayerEnemy);
            return root;
        }

        // ------------------------------------------------------------------ items
        static GameObject BuildKey()
        {
            var root = new GameObject("AncientKey");
            var kc = root.AddComponent<KeyCollectible>();
            var visual = new GameObject("Visual"); visual.transform.SetParent(root.transform, false); visual.transform.localPosition = new Vector3(0, 1.2f, 0);
            var key = Place(RustKeyPrefab, visual.transform, visual.transform.position, 0, 1, Anchor.Center, new Vector3(0, 0, 0.85f), false, true);
            if (key)
            {
                foreach (var r in key.GetComponentsInChildren<Renderer>()) r.sharedMaterials = System.Linq.Enumerable.Repeat(M("KeyGold"), r.sharedMaterials.Length).ToArray();
                key.transform.localRotation = Quaternion.Euler(90, 0, 0) * key.transform.localRotation;
                key.transform.localPosition = Vector3.zero;
                // recentre after the rotation
                var b = WorldBounds(key); key.transform.position += visual.transform.position - b.center;
            }
            kc.visual = visual.transform;
            var glow = PointLight(root.transform, root.transform.position + Vector3.up * 1.3f, new Color(1f, 0.75f, 0.3f), 2.5f, 6f, false, false, "KeyGlow");
            kc.glow = glow;
            Particles("Sparkles", root.transform, new Vector3(0, 1.2f, 0), new Color(1f, 0.85f, 0.4f), new Color(1f, 1f, 0.7f), 12, 1.4f, 0.4f, 0.08f, ParticleSystemShapeType.Sphere, Vector3.one * 0.8f, -0.05f, true, 0.3f);
            MeshObj(torusMesh, "Halo", root.transform, new Vector3(0, 0.05f, 0), new Vector3(2.2f, 1f, 2.2f), M("AmberGlow"));
            MakeDynamic(root);
            return root;
        }

        static GameObject BuildHeart()
        {
            var root = new GameObject("HeartOfEternity");
            var art = root.AddComponent<ArtifactCollectible>();
            var sc = root.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 2.2f; sc.center = new Vector3(0, 2f, 0);
            root.layer = LayerPlayer;
            var crystal = Joint("Crystal", root.transform, new Vector3(0, 2.3f, 0));
            MeshObj(octaMesh, "Outer", crystal, Vector3.zero, new Vector3(0.95f, 1.55f, 0.95f), M("CyanCrystal"));
            MeshObj(octaMesh, "Core", crystal, Vector3.zero, new Vector3(0.4f, 0.65f, 0.4f), M("WhiteCore"), new Vector3(0, 45, 0));
            for (int i = 0; i < 4; i++)
            {
                var claw = MeshObj(coneMesh, "Claw", crystal, Quaternion.Euler(0, i * 90 + 45, 0) * new Vector3(0, -0.55f, 0.42f), new Vector3(0.14f, 0.9f, 0.14f), M("GoldMetal"));
                claw.transform.localRotation = Quaternion.Euler(0, i * 90 + 45, 0) * Quaternion.Euler(-25, 0, 0);
            }
            MeshObj(torusMesh, "Cradle", crystal, new Vector3(0, -0.6f, 0), new Vector3(1.1f, 1.5f, 1.1f), M("GoldMetal"));
            art.crystal = crystal;
            var r1 = MeshObj(torusMesh, "RingGold", root.transform, new Vector3(0, 2.3f, 0), new Vector3(3.2f, 1.6f, 3.2f), M("GoldMetal"), new Vector3(70, 0, 0));
            var r2 = MeshObj(torusMesh, "RingCyan", root.transform, new Vector3(0, 2.3f, 0), new Vector3(2.6f, 1.6f, 2.6f), M("CyanCrystal"), new Vector3(0, 0, 70));
            r1.AddComponent<Spinner>().degreesPerSecond = new Vector3(0, 0, 25);
            r2.AddComponent<Spinner>().degreesPerSecond = new Vector3(25, 0, 0);
            art.rings = new[] { r1.transform, r2.transform };
            art.mainLight = PointLight(root.transform, root.transform.position + Vector3.up * 2.4f, new Color(0.2f, 0.95f, 1f), 6f, 22f, true, false, "HeartLight");
            PointLight(root.transform, root.transform.position + Vector3.up * 1.2f, new Color(1f, 0.75f, 0.3f), 2.5f, 10f, false, false, "GoldBounce");
            art.ambientParticles = Particles("HeartMotes", root.transform, new Vector3(0, 1.8f, 0), new Color(0.3f, 0.95f, 1f), new Color(1f, 0.85f, 0.4f), 30, 3f, 0.6f, 0.1f, ParticleSystemShapeType.Sphere, Vector3.one * 2.5f, -0.08f, true, 0.4f);
            MakeDynamic(root);
            return root;
        }

        static GameObject BuildHealthRelic()
        {
            var root = new GameObject("HealthRelic");
            var hp = root.AddComponent<HealthPickup>();
            var v = Joint("Visual", root.transform, new Vector3(0, 1f, 0));
            MeshObj(octaMesh, "Gem", v, Vector3.zero, new Vector3(0.35f, 0.55f, 0.35f), M("GreenGlow"));
            MeshObj(torusMesh, "Band", v, Vector3.zero, new Vector3(0.6f, 1.2f, 0.6f), M("GoldMetal"));
            hp.visual = v;
            PointLight(root.transform, root.transform.position + Vector3.up, new Color(0.4f, 1f, 0.5f), 2f, 5f, false, false, "Glow");
            Particles("Motes", root.transform, new Vector3(0, 1f, 0), new Color(0.4f, 1f, 0.5f), new Color(0.8f, 1f, 0.8f), 8, 1.5f, 0.3f, 0.07f, ParticleSystemShapeType.Sphere, Vector3.one * 0.6f, -0.05f);
            MakeDynamic(root);
            return root;
        }

        // ------------------------------------------------------------------ traps & mechanisms
        static GameObject BuildSpikeStrip()
        {
            var root = new GameObject("SpikeStrip");
            var st = root.AddComponent<SpikeTrap>();
            Prim(PrimitiveType.Cube, "Grate", root.transform, new Vector3(0, -0.02f, 0), new Vector3(5.8f, 0.06f, 1.9f), M("DarkIron"));
            for (int x = 0; x < 9; x++) for (int z = 0; z < 3; z++)
                    Prim(PrimitiveType.Cylinder, "Hole", root.transform, new Vector3(-2.6f + x * 0.65f, 0.012f, -0.6f + z * 0.6f), new Vector3(0.16f, 0.005f, 0.16f), M("Void"));
            var spikes = Joint("Spikes", root.transform, new Vector3(0, -0.75f, 0));
            for (int x = 0; x < 9; x++) for (int z = 0; z < 3; z++)
                    MeshObj(coneMesh, "Spike", spikes, new Vector3(-2.6f + x * 0.65f, 0, -0.6f + z * 0.6f), new Vector3(0.14f, 0.75f, 0.14f), M("DarkIron"));
            st.spikes = spikes;
            st.zoneSize = new Vector3(5.6f, 1.6f, 1.8f);
            MakeDynamic(root);
            return root;
        }

        static GameObject BuildMace()
        {
            var root = new GameObject("SwingingMace");
            var sw = root.AddComponent<SwingingTrap>();
            Prim(PrimitiveType.Cube, "Mount", root.transform, new Vector3(0, 5.6f, 0), new Vector3(0.8f, 0.3f, 0.8f), M("DarkIron"));
            var pivot = Joint("Pivot", root.transform, new Vector3(0, 5.5f, 0));
            Prim(PrimitiveType.Cylinder, "Rod", pivot, new Vector3(0, -1.9f, 0), new Vector3(0.09f, 1.9f, 0.09f), M("DarkIron"));
            var head = Joint("Head", pivot, new Vector3(0, -3.95f, 0));
            Prim(PrimitiveType.Sphere, "Ball", head, Vector3.zero, Vector3.one * 0.95f, M("DarkIron"));
            Vector3[] dirs = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back, new Vector3(1, 1, 1).normalized, new Vector3(-1, -1, 1).normalized, new Vector3(1, -1, -1).normalized, new Vector3(-1, 1, -1).normalized };
            foreach (var d in dirs)
            {
                var s = MeshObj(coneMesh, "Spike", head, d * 0.4f, new Vector3(0.22f, 0.45f, 0.22f), M("BronzeMetal"));
                s.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d);
            }
            sw.pivot = pivot; sw.head = head;
            MakeDynamic(root);
            return root;
        }

        static GameObject BuildSymbolPillar()
        {
            var root = new GameObject("SymbolPillar");
            var sp = root.AddComponent<SymbolPillar>();
            var bc = root.AddComponent<BoxCollider>(); bc.size = new Vector3(1.9f, 4.4f, 1.9f); bc.center = new Vector3(0, 2.2f, 0);
            Prim(PrimitiveType.Cube, "Base", root.transform, new Vector3(0, 0.25f, 0), new Vector3(2.2f, 0.5f, 2.2f), M("Sandstone"));
            Prim(PrimitiveType.Cube, "BaseTrim", root.transform, new Vector3(0, 0.52f, 0), new Vector3(2.0f, 0.06f, 2.0f), M("GoldMetal"));
            var rotor = Joint("Rotor", root.transform, new Vector3(0, 0.55f, 0));
            Prim(PrimitiveType.Cube, "Core", rotor, new Vector3(0, 1.7f, 0), new Vector3(1.6f, 3.4f, 1.6f), M("Sandstone"));
            for (int k = 0; k < 4; k++)
            {
                Vector3 n = Quaternion.Euler(0, 90 * k, 0) * Vector3.back;
                var q = Prim(PrimitiveType.Quad, "Face" + k, rotor, n * 0.81f + Vector3.up * 1.9f, new Vector3(1.4f, 1.4f, 1), M("PillarFace" + k));
                q.transform.localRotation = Quaternion.LookRotation(-n);
            }
            Prim(PrimitiveType.Cube, "Cap", rotor, new Vector3(0, 3.45f, 0), new Vector3(1.8f, 0.15f, 1.8f), M("GoldMetal"));
            var lamp = Prim(PrimitiveType.Sphere, "Lamp", root.transform, new Vector3(0, 4.25f, 0), Vector3.one * 0.45f, M("LampStone"));
            sp.lampRenderer = lamp.GetComponent<Renderer>();
            sp.lampLight = PointLight(root.transform, new Vector3(0, 4.6f, 0), new Color(1f, 0.5f, 0.2f), 1f, 6f, false, false, "LampLight");
            sp.rotor = rotor;
            MakeDynamic(root);
            return root;
        }

        static GameObject BuildStoneDoor(bool iron)
        {
            var root = new GameObject(iron ? "IronGate" : "StoneDoor");
            var door = root.AddComponent<DoorUnlockSystem>();
            var slab = new GameObject("Slab"); slab.transform.SetParent(root.transform, false);
            slab.transform.localPosition = new Vector3(0, WallH / 2, 0);
            var col = slab.AddComponent<BoxCollider>(); col.size = new Vector3(Cell, WallH, 0.8f);
            var obs = slab.AddComponent<NavMeshObstacle>(); obs.carving = true; obs.shape = NavMeshObstacleShape.Box; obs.size = new Vector3(Cell, WallH, 0.8f);
            if (iron)
            {
                for (int i = 0; i < 9; i++) Prim(PrimitiveType.Cylinder, "Bar", slab.transform, new Vector3(-2.6f + i * 0.65f, 0, 0), new Vector3(0.14f, WallH / 2, 0.14f), M("DarkIron"));
                for (int j = 0; j < 4; j++) Prim(PrimitiveType.Cube, "Cross", slab.transform, new Vector3(0, -2.2f + j * 1.5f, 0), new Vector3(Cell, 0.18f, 0.2f), M("DarkIron"));
                for (int i = 0; i < 9; i++) MeshObj(coneMesh, "Tip", slab.transform, new Vector3(-2.6f + i * 0.65f, -WallH / 2 - 0.25f, 0), new Vector3(0.18f, 0.3f, 0.18f), M("DarkIron"), new Vector3(180, 0, 0));
            }
            else
            {
                Prim(PrimitiveType.Cube, "Stone", slab.transform, Vector3.zero, new Vector3(Cell, WallH, 0.7f), M("StonePlain"));
                Prim(PrimitiveType.Cube, "TrimTop", slab.transform, new Vector3(0, 2.3f, 0), new Vector3(Cell + 0.02f, 0.25f, 0.8f), M("GoldMetal"));
                Prim(PrimitiveType.Cube, "TrimBottom", slab.transform, new Vector3(0, -2.3f, 0), new Vector3(Cell + 0.02f, 0.25f, 0.8f), M("GoldMetal"));
                Prim(PrimitiveType.Cube, "Seam", slab.transform, Vector3.zero, new Vector3(0.06f, WallH, 0.75f), M("DarkIron"));
                for (int side = -1; side <= 1; side += 2)
                {
                    var q = Prim(PrimitiveType.Quad, "Emblem", slab.transform, new Vector3(0, 0.3f, 0.36f * side), new Vector3(2.2f, 2.2f, 1), M("PillarFace" + (side < 0 ? 2 : 1)));
                    q.transform.localRotation = Quaternion.LookRotation(new Vector3(0, 0, -side));
                }
            }
            door.movingPart = slab.transform;
            SetLayerRecursive(root, LayerNoNav);
            MakeDynamic(root);
            return root;
        }

        static GameObject BuildLever()
        {
            var root = new GameObject("Lever");
            var lever = root.AddComponent<Lever>();
            var bc = root.AddComponent<BoxCollider>(); bc.size = new Vector3(1f, 1.4f, 0.6f); bc.center = new Vector3(0, 1.4f, 0.2f);
            Prim(PrimitiveType.Cube, "Plate", root.transform, new Vector3(0, 1.4f, 0.05f), new Vector3(0.9f, 1.2f, 0.1f), M("BronzeMetal"));
            var q = Prim(PrimitiveType.Quad, "Glyph", root.transform, new Vector3(0, 1.4f, 0.11f), new Vector3(0.7f, 0.7f, 1), M("PillarFace0"));
            q.transform.localRotation = Quaternion.LookRotation(Vector3.back);
            var handle = Joint("Handle", root.transform, new Vector3(0, 1.4f, 0.15f));
            handle.localRotation = Quaternion.Euler(40, 0, 0);
            Prim(PrimitiveType.Cylinder, "Shaft", handle, new Vector3(0, 0.35f, 0), new Vector3(0.07f, 0.35f, 0.07f), M("DarkIron"));
            Prim(PrimitiveType.Sphere, "Knob", handle, new Vector3(0, 0.72f, 0), Vector3.one * 0.16f, M("CrimsonGlow"));
            lever.handle = handle;
            PointLight(root.transform, new Vector3(0, 2.2f, 0.6f), new Color(0.9f, 0.1f, 0.2f), 3f, 7f, false, true, "Glow");
            MakeDynamic(root);
            return root;
        }

        // ------------------------------------------------------------------ portrait
        static void CapturePortrait()
        {
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var e = (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab("Explorer"));
                e.transform.rotation = Quaternion.Euler(0, 180, 0);
                var camGo = new GameObject("PortraitCam");
                var cam = camGo.AddComponent<Camera>();
                cam.transform.position = new Vector3(0.12f, 1.83f, -1.3f);
                cam.transform.LookAt(new Vector3(0, 1.76f, 0));
                cam.fieldOfView = 24; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.16f, 0.12f, 0.07f);
                var lg = new GameObject("Key"); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; l.color = new Color(1f, 0.85f, 0.65f);
                lg.transform.rotation = Quaternion.Euler(20, 200, 0);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.35f, 0.3f, 0.28f);
                var rt = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); tex.Apply();
                RenderTexture.active = null; cam.targetTexture = null;
                string path = $"{TexDir}/portrait.png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex); rt.Release();
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Sprite; ti.mipmapEnabled = false; ti.SaveAndReimport();
            }
            catch (System.Exception ex) { Debug.LogWarning("[TempleBuilder] Portrait capture failed: " + ex.Message); }
        }
    }
}
