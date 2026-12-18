using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ForgottenTemple.EditorTools
{
    /// <summary>Scene construction. Interiors are laid out on a 6 m grid from ASCII maps ('#' = wall).</summary>
    public static partial class TempleBuilder
    {
        // ======================================================================= grid
        class Grid
        {
            public readonly string[] Rows; public readonly int W, H; public readonly Vector3 Origin;
            public Grid(Vector3 origin, params string[] rows) { Rows = rows; H = rows.Length; W = rows[0].Length; Origin = origin; }
            public char At(int i, int j) => (i < 0 || j < 0 || i >= W || j >= H) ? '#' : Rows[H - 1 - j][i];
            /// <summary>Cells outside the map that must stay open (e.g. the exterior side of an entrance).</summary>
            public readonly HashSet<Vector2Int> Open = new HashSet<Vector2Int>();
            public bool Walk(int i, int j) => Open.Contains(new Vector2Int(i, j)) || At(i, j) != '#';
            public Vector3 C(int i, int j) => Origin + new Vector3(i * Cell, 0, j * Cell);
            public Vector3 C(Vector2Int p) => C(p.x, p.y);
            public List<Vector2Int> Find(char c)
            {
                var l = new List<Vector2Int>();
                for (int j = 0; j < H; j++) for (int i = 0; i < W; i++) if (At(i, j) == c) l.Add(new Vector2Int(i, j));
                return l;
            }
            public Vector2Int First(char c) => Find(c)[0];
        }

        static readonly Vector2Int[] Dirs = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };
        static Vector3 D3(Vector2Int d) => new Vector3(d.x, 0, d.y);

        static readonly string[] WallSet = { DD + "Walls/Wall_A.prefab", DD + "Walls/Wall_B.prefab", DD + "Walls/Wall_C.prefab", DD + "Walls/Wall_A.prefab", DD + "Walls/Wall_B.prefab" };

        static void PlaceWall(Transform parent, Vector3 edgeCenter, Vector2Int dir, float y, string prefab = null)
        {
            bool ns = dir.y != 0;
            var pos = edgeCenter + D3(dir) * 0.32f + Vector3.up * y;
            Place(prefab ?? Pick(WallSet), parent, pos, ns ? 90 : 0, 1, Anchor.Bottom, ns ? new Vector3(Cell + 0.04f, WallH, 0) : new Vector3(0, WallH, Cell + 0.04f));
        }

        /// <summary>Builds floors, walls, ceilings, colliders, corner pillars and torches for a grid map.</summary>
        static void BuildGrid(Grid g, Transform parent, int levels, string pitChars = "", bool egyptFloor = false, bool ceiling = true, int torchEvery = 2)
        {
            var floors = Group("Floors", parent).transform;
            var walls = Group("Walls", parent).transform;
            var cols = Group("Colliders", parent).transform;
            var lights = Group("Torches", parent).transform;
            var wallCells = new HashSet<Vector2Int>();
            float H = levels * WallH;

            for (int j = 0; j < g.H; j++)
                for (int i = 0; i < g.W; i++)
                {
                    if (!g.Walk(i, j)) continue;
                    char c = g.At(i, j);
                    bool pit = pitChars.IndexOf(c) >= 0;
                    var center = g.C(i, j);
                    if (!pit)
                    {
                        if (egyptFloor)
                        {
                            for (int a = 0; a < 2; a++) for (int b = 0; b < 2; b++)
                                    Place(EG + "Buildings/LVL_3/CGM_ENV_BLD_LVL3_roof_ground3.prefab", floors, center + new Vector3(-1.5f + a * 3, 0, -1.5f + b * 3), 0, 1, Anchor.Top, new Vector3(3.02f, 0, 3.02f));
                        }
                        else
                        {
                            Place(Pick(DD + "Floors/Floor_A.prefab", DD + "Floors/Floor_B.prefab"), floors, center, Pick(0, 90, 180, 270), 1, Anchor.Top, new Vector3(Cell + 0.02f, 0, Cell + 0.02f));
                            if (rng.NextDouble() < 0.3)
                                Place(DD + "Decals/Grunge_" + Pick("A", "B", "C", "D", "E", "F") + ".prefab", floors, center + Vector3.up * 0.015f, Pick(0, 90, 180, 270), 1, Anchor.Bottom, new Vector3(Cell * 0.9f, 0, Cell * 0.9f));
                        }
                        Solid(cols, center + Vector3.down * 0.5f, new Vector3(Cell, 1f, Cell), "Floor");
                    }
                    else
                    {
                        Prim(PrimitiveType.Cube, "PitBottom", floors, center + Vector3.down * 11f, new Vector3(Cell, 0.2f, Cell), M("Void"));
                    }
                    if (ceiling)
                    {
                        Place(DD + "Walls/Ceiling.prefab", floors, center + Vector3.up * H, 0, 1, Anchor.Bottom, new Vector3(Cell + 0.02f, 0, Cell + 0.02f));
                        Solid(cols, center + Vector3.up * (H + 0.5f), new Vector3(Cell, 1f, Cell), "Ceiling", LayerNoNav);
                    }

                    bool torchDone = false;
                    for (int d = 0; d < 4; d++)
                    {
                        var dir = Dirs[d]; var n = new Vector2Int(i + dir.x, j + dir.y);
                        var edge = center + D3(dir) * (Cell / 2f);
                        if (!g.Walk(n.x, n.y))
                        {
                            wallCells.Add(n);
                            for (int k = 0; k < levels; k++) PlaceWall(walls, edge, dir, k * WallH);
                            if (pit) PlaceWall(walls, edge, dir, -WallH);
                            if (!torchDone && torchEvery > 0 && (i * 7 + j * 3 + d) % torchEvery == 0)
                            {
                                torchDone = true;
                                Torch(lights, edge + Vector3.up * 2.6f, -D3(dir));
                            }
                        }
                        else if (pit && pitChars.IndexOf(g.At(n.x, n.y)) < 0)
                        {
                            // pit side wall below the neighbouring floor
                            Place(Pick(WallSet), walls, edge - D3(dir) * 0.32f + Vector3.down * WallH, dir.y != 0 ? 90 : 0, 1, Anchor.Bottom,
                                dir.y != 0 ? new Vector3(Cell, WallH, 0) : new Vector3(0, WallH, Cell));
                        }
                    }
                }

            foreach (var w in wallCells)
            {
                float bottom = -12f, top = H + 1f;
                Solid(cols, g.C(w) + Vector3.up * ((bottom + top) / 2f), new Vector3(Cell, top - bottom, Cell), "Wall");
            }

            // pillars at wall corners hide seams and add rhythm
            for (int vj = 0; vj <= g.H; vj++)
                for (int vi = 0; vi <= g.W; vi++)
                {
                    bool a = g.Walk(vi - 1, vj - 1), b = g.Walk(vi, vj - 1), c = g.Walk(vi - 1, vj), d = g.Walk(vi, vj);
                    int walk = (a ? 1 : 0) + (b ? 1 : 0) + (c ? 1 : 0) + (d ? 1 : 0);
                    if (walk == 0 || walk == 4) continue;
                    bool diagonal = walk == 2 && a == d;
                    if (walk == 2 && !diagonal) continue;
                    var pos = g.Origin + new Vector3((vi - 0.5f) * Cell, 0, (vj - 0.5f) * Cell);
                    for (int k = 0; k < levels; k++)
                        Place(DD + "Pillars/Pillar_A.prefab", walls, pos + Vector3.up * k * WallH, 0, 1, Anchor.Bottom, new Vector3(1.25f, WallH, 1.25f));
                }
        }

        // ======================================================================= common scene setup
        class LevelRefs { public GameManager gm; public PlayerController player; public ThirdPersonCamera cam; public Transform level; }

        static LevelRefs SetupGameplayScene(int levelIndex, string title, string subtitle, string objective, string music, Vector3 spawn, float yaw, bool exterior, bool briefing = false)
        {
            var refs = new LevelRefs();
            refs.level = Group("Level").transform;
            var cam = MakeCamera(spawn + new Vector3(0, 2.5f, -4.5f), Quaternion.Euler(12, yaw, 0), RenderSettings.fogColor, exterior);
            var player = Inst("Explorer", null, spawn, yaw);
            refs.player = player.GetComponent<PlayerController>();
            refs.player.cameraTransform = cam.transform;
            var tpc = cam.gameObject.AddComponent<ThirdPersonCamera>();
            tpc.target = player.transform;
            refs.cam = tpc;

            var gmGo = new GameObject("GameManager");
            var gm = gmGo.AddComponent<GameManager>();
            gm.levelIndex = levelIndex; gm.areaTitle = title; gm.areaSubtitle = subtitle; gm.startObjective = objective; gm.music = music; gm.showIntroBriefing = briefing;
            refs.gm = gm;
            BuildGameplayUI(gm);
            return refs;
        }

        static void FinishScene(UnityEngine.SceneManagement.Scene scene, string name, LevelRefs refs)
        {
            var nav = new GameObject("NavMesh");
            BakeNavMesh(nav, name);
            SaveScene(scene, name);
        }

        static Material InteriorSky => null;

        // ======================================================================= jungle exterior (menu + area 1)
        static void BuildJungleExterior(Transform parent, bool forMenu)
        {
            var ext = Group("JungleExterior", parent).transform;
            // ground
            Prim(PrimitiveType.Plane, "Grass", ext, new Vector3(0, -0.02f, -30), new Vector3(10, 1, 7), M("Grass"));
            Solid(ext, new Vector3(0, -0.5f, -30), new Vector3(100, 1, 70), "Ground");
            // stone path to the gate
            for (int k = 0; k < 7; k++)
                Place(Pick(DD + "Floors/Floor_A.prefab", DD + "Floors/Floor_B.prefab"), ext, new Vector3(0, 0.03f, -3 - k * 6), Pick(0, 90, 180, 270), 1, Anchor.Top, new Vector3(5f, 0, 6.02f));

            // facade: two storeys of dungeon wall with an opening for the gate
            var fac = Group("Facade", ext).transform;
            // wall segments are centred on multiples of 6 so the centre segment (x -3..3) is exactly the gate opening
            for (int x = -30; x <= 30; x += 6)
            {
                float cx = x;
                for (int k = 0; k < 2; k++)
                {
                    if (Mathf.Abs(cx) < 1f && k == 0) continue; // gate opening
                    Place(Pick(WallSet), fac, new Vector3(cx, k * WallH, -0.32f), 90, 1, Anchor.Bottom, new Vector3(Cell + 0.04f, WallH, 0));
                }
                if (Mathf.Abs(cx) > 1f) Solid(fac, new Vector3(cx, 6, -0.3f), new Vector3(Cell, 12, 0.6f), "FacadeCol");
            }
            Solid(fac, new Vector3(0, 8.7f, -0.3f), new Vector3(Cell, 5.8f, 0.6f), "LintelCol");
            for (int x = -33; x <= 33; x += 6) Place(DD + "Pillars/Pillar_A.prefab", fac, new Vector3(x, 0, -0.7f), 0, 1, Anchor.Bottom, new Vector3(1.4f, WallH * 2, 1.4f));
            // cornice + golden bands
            for (float x = -28.1f; x < 30; x += 3.76f)
            {
                Place(EG + "Buildings/LVL_3/CGM_ENV_BLD_LVL3_border2.prefab", fac, new Vector3(x, WallH * 2, -0.5f), 0, 1, Anchor.Bottom);
                Place(EG + "Buildings/LVL_3/CGM_ENV_BLD_LVL3_golden_decor3.prefab", fac, new Vector3(x, WallH - 0.2f, -0.95f), 0, 1, Anchor.Bottom);
            }
            // relief panels
            foreach (float x in new[] { -24f, -18f, 18f, 24f })
                GlyphPanel(fac, new Vector3(x, 1.2f, -0.68f), Vector3.back);
            // gate frame
            foreach (float x in new[] { -4.2f, 4.2f })
                Place(EG + "Buildings/LVL_3/Present_House_LVL_3/CGM_ENV_BLD_LVL3_fortress_pillar3.prefab", fac, new Vector3(x, 0, -1.6f), 0, 1, Anchor.Bottom, new Vector3(1.9f, 7.5f, 1.9f));
            Block(fac, new Vector3(0, 7.8f, -1.6f), new Vector3(10.6f, 0.9f, 2.2f), M("Sandstone"), "Lintel");
            Prim(PrimitiveType.Cube, "LintelGold", fac, new Vector3(0, 7.3f, -2.72f), new Vector3(10.6f, 0.15f, 0.06f), M("GoldMetal"));
            var emblem = Prim(PrimitiveType.Quad, "GateEmblem", fac, new Vector3(0, 9.6f, -0.75f), new Vector3(3, 3, 1), M("PillarFace2"));
            emblem.transform.rotation = Quaternion.identity;
            PointLight(fac, new Vector3(0, 9.6f, -2.5f), new Color(1f, 0.7f, 0.3f), 2f, 6f);
            foreach (float x in new[] { -12f, 12f })
            {
                Place(EG + "Buildings/LVL_3/Present_House_LVL_3/CGM_ENV_BLD_LVL3_sharp_pillar1.prefab", fac, new Vector3(x, 0, -5f), 0, 1.2f, Anchor.Bottom);
                Solid(fac, new Vector3(x, 5, -5f), new Vector3(2f, 10, 2f), "ObeliskCol");
            }
            foreach (float x in new[] { -25f, 25f })
                Place(EG + "Buildings/LVL_3/Present_House_LVL_3/CGM_ENV_BLD_LVL3_palace1.prefab", fac, new Vector3(x, 0, -7f), x < 0 ? 90 : -90, 1, Anchor.Bottom);
            Solid(fac, new Vector3(-25, 5, -7), new Vector3(10.5f, 10, 9f)); Solid(fac, new Vector3(25, 5, -7), new Vector3(10.5f, 10, 9f));
            Brazier(fac, new Vector3(-6.5f, 0, -6f)); Brazier(fac, new Vector3(6.5f, 0, -6f));
            Torch(fac, new Vector3(-6, 3, -0.7f), Vector3.back, true); Torch(fac, new Vector3(6, 3, -0.7f), Vector3.back, true);

            // ruins and jungle
            var veg = Group("Jungle", ext).transform;
            string[] palms = { "palm11", "palm4", "palm2", "palm4", "palm11" };
            for (int n = 0; n < 70; n++)
            {
                float x = Rnd(-46, 46), z = Rnd(-62, -3);
                if (Mathf.Abs(x) < 7f && z > -46) continue;        // keep the path clear
                if (Mathf.Abs(x) < 31f && z > -12f) continue;      // keep the facade visible
                if (Mathf.Abs(x) < 16f && z > -40f && !forMenu && rng.NextDouble() < 0.5) continue;
                Place(EG + "Vegetation/CGM_ENV_VEG_" + Pick(palms) + ".prefab", veg, new Vector3(x, 0, z), Rnd(0, 360), Rnd(0.8f, 1.3f));
                if (Mathf.Abs(x) < 30 && z > -50) Solid(veg, new Vector3(x, 2, z), new Vector3(0.7f, 4, 0.7f), "TrunkCol");
            }
            for (int n = 0; n < 160; n++)
            {
                float x = Rnd(-40, 40), z = Rnd(-55, -2);
                if (Mathf.Abs(x) < 3.2f) continue;
                string p = Pick("Vegetation/CGM_ENV_VEG_grass4", "Vegetation/CGM_ENV_VEG_grass5", "Vegetation/CGM_ENV_VEG_flower1", "Vegetation/CGM_ENV_VEG_flower11",
                                "Vegetation/CGM_ENV_VEG_flower13", "Vegetation/CGM_ENV_VEG_vine17", "Vegetation/CGM_ENV_VEG_flower17");
                Place(EG + p + ".prefab", veg, new Vector3(x, 0, z), Rnd(0, 360), Rnd(1.6f, 3.2f));
            }
            foreach (var (x, z) in new[] { (-10f, -18f), (11f, -24f), (-14f, -34f), (13f, -40f), (-8f, -46f) })
            {
                Place(EG + "Ground/CGM_ENV_GRD_broken_pillar" + Pick(2, 3) + ".prefab", veg, new Vector3(x, 0, z), Rnd(0, 360), Rnd(0.9f, 1.2f));
                Solid(veg, new Vector3(x, 2, z), new Vector3(1.4f, 4, 1.4f), "RuinCol");
            }
            foreach (var (x, z) in new[] { (-18f, -26f), (19f, -16f), (-22f, -44f), (20f, -50f) })
            {
                Place(EG + "Ground/CGM_ENV_GRD_rock4.prefab", veg, new Vector3(x, 0, z), Rnd(0, 360), Rnd(1f, 1.6f));
                Solid(veg, new Vector3(x, 1.2f, z), new Vector3(3, 2.4f, 4), "RockCol");
            }
            // invisible boundary
            Solid(ext, new Vector3(-32, 5, -30), new Vector3(1, 10, 70)); Solid(ext, new Vector3(32, 5, -30), new Vector3(1, 10, 70));
            Solid(ext, new Vector3(0, 5, -56), new Vector3(70, 10, 1));
            // atmosphere
            Dust(ext, new Vector3(0, 3, -20), new Vector3(50, 6, 40), new Color(1f, 0.95f, 0.6f, 0.6f), 40);
            var flies = Particles("Fireflies", ext, new Vector3(0, 1.5f, -20), new Color(0.8f, 1f, 0.4f), new Color(1f, 0.9f, 0.4f), 18, 6f, 0.3f, 0.09f, ParticleSystemShapeType.Box, new Vector3(50, 3, 40), 0, true, 0.6f);
            flies.transform.position = new Vector3(0, 1.5f, -20);
            for (int i = 0; i < 6; i++)
            {
                var fog = Particles("GroundFog", ext, new Vector3(Rnd(-25, 25), 0.6f, Rnd(-45, -8)), new Color(0.7f, 0.75f, 0.7f, 0.12f), new Color(0.6f, 0.7f, 0.65f, 0.08f), 3, 14, 0.2f, 9f, ParticleSystemShapeType.Box, new Vector3(14, 0.5f, 8), 0, true, 0.2f);
                fog.GetComponent<ParticleSystemRenderer>().sharedMaterial = M("Fog");
            }
        }

        static void ExteriorLighting()
        {
            var sky = SkyboxMat("JungleSky", new Color(0.55f, 0.6f, 0.62f), new Color(0.25f, 0.24f, 0.2f), 1.05f, 1.25f);
            SetupLighting(new Color(0.45f, 0.5f, 0.55f), new Color(0.3f, 0.32f, 0.27f), new Color(0.1f, 0.09f, 0.07f), new Color(0.42f, 0.48f, 0.44f), 0.012f, sky);
            Sun(new Color(1f, 0.8f, 0.58f), 1.45f, new Vector3(24, 25, 0));
        }

        static void InteriorLighting(Color fog, float density, float ambient = 1f)
        {
            SetupLighting(new Color(0.42f, 0.4f, 0.42f) * ambient, new Color(0.34f, 0.29f, 0.24f) * ambient, new Color(0.14f, 0.12f, 0.1f) * ambient, fog, density, null);
            var l = Sun(new Color(0.6f, 0.68f, 0.85f), 0.3f, new Vector3(60, 30, 0), false);
            l.name = "Moonlight Fill";
        }

        /// <summary>Sandstone relief panel with a glowing gold glyph, mounted on a wall facing 'outward'.</summary>
        static void GlyphPanel(Transform parent, Vector3 bottom, Vector3 outward, float height = 3f)
        {
            var g = Group("GlyphPanel", parent);
            g.transform.SetPositionAndRotation(bottom, Quaternion.LookRotation(outward));
            Prim(PrimitiveType.Cube, "Slab", g.transform, new Vector3(0, height / 2, 0), new Vector3(1.9f, height, 0.14f), M("Sandstone"));
            Prim(PrimitiveType.Cube, "TrimTop", g.transform, new Vector3(0, height - 0.06f, 0.02f), new Vector3(2.0f, 0.12f, 0.17f), M("GoldMetal"));
            Prim(PrimitiveType.Cube, "TrimBottom", g.transform, new Vector3(0, 0.06f, 0.02f), new Vector3(2.0f, 0.12f, 0.17f), M("GoldMetal"));
            var q = Prim(PrimitiveType.Quad, "Glyph", g.transform, new Vector3(0, height * 0.55f, 0.075f), new Vector3(1.55f, 1.55f, 1), M("PillarFace" + rng.Next(4)));
            q.transform.localRotation = Quaternion.LookRotation(Vector3.back);
        }

        // ======================================================================= MAIN MENU
        static void BuildMainMenuScene()
        {
            var scene = NewScene(Scenes.MainMenu);
            ExteriorLighting();
            RenderSettings.fogDensity = 0.016f;
            BuildJungleExterior(null, true);
            // a closed temple gate and the explorer looking at it
            var gate = Inst("IronGate", null, new Vector3(0, 0, 0));
            var statue = Inst("Explorer", null, new Vector3(1.2f, 0, -11f), 10);
            foreach (var mb in statue.GetComponentsInChildren<MonoBehaviour>()) if (!(mb is ProceduralRig)) Object.DestroyImmediate(mb);
            Object.DestroyImmediate(statue.GetComponent<CharacterController>());
            var cam = MakeCamera(new Vector3(0, 4, -26), Quaternion.identity, Color.black, true);
            var orbit = cam.gameObject.AddComponent<MenuCameraOrbit>();
            orbit.focus = new Vector3(0, 5f, -4f); orbit.radius = 25f; orbit.height = 1.2f; orbit.startAngle = 185f; orbit.swing = 18f; orbit.speed = 0.06f;
            PostVolume("MenuPost", 1.1f, 0.15f, 18, 8, new Color(1f, 0.96f, 0.9f), 0.35f);
            BuildMainMenuUI();
            SaveScene(scene, Scenes.MainMenu);
        }

        // ======================================================================= AREA 1
        static void BuildArea1()
        {
            var scene = NewScene(Scenes.Area1);
            ExteriorLighting();
            var r = SetupGameplayScene(1, "The Temple Entrance", "Area I", "Enter the Forgotten Temple", "Jungle", new Vector3(0, 0.05f, -40), 0, true, true);
            PostVolume("Area1Post", 0.9f, 0.3f, 15, 5, new Color(1f, 0.95f, 0.88f), 0.32f);
            BuildJungleExterior(r.level, false);

            var g = new Grid(new Vector3(-18, 0, 3),
                "###E###",  // 16 exit
                "###D###",  // 15 door
                "##KKK##",  // 14 key room
                "##RRR##",  // 13 reward
                "###T###",  // 12 tripwire
                "###C###",  // 11 collapse
                "###C###",  // 10 collapse
                "#h.c###",  // 9 checkpoint + side room
                "###A###",  // 8 dart plates
                "###W###",  // 7 mace
                "###W###",  // 6 mace
                "##.c.##",  // 5 checkpoint + alcoves
                "###S###",  // 4 spikes
                "###S###",  // 3 spikes
                "#.....#",  // 2 entry hall
                "#.....#",  // 1 entry hall
                "###G###"); // 0 gate
            g.Open.Add(new Vector2Int(3, -1)); // the jungle side of the entrance gate must not be walled off
            var interior = Group("Interior", r.level).transform;
            BuildGrid(g, interior, 1, "C", false, true, 2);

            // entrance gate (open at start, slams shut behind the player)
            var gate = Inst("IronGate", interior, new Vector3(0, 0, 0)).GetComponent<DoorUnlockSystem>();
            gate.startOpen = true; gate.openOffset = new Vector3(0, 6.3f, 0); gate.lockedPrompt = "The entrance is sealed";
            var seal = TriggerBox("GateSealTrigger", interior, g.C(3, 1) + new Vector3(0, 1.5f, 1), new Vector3(10, 3, 3)).AddComponent<StoryTrigger>();
            seal.closeDoors = new[] { gate }; seal.music = "Dungeon"; seal.shake = 0.3f; seal.setCheckpoint = true;
            seal.notification = "The entrance has sealed behind you!"; seal.notificationColor = UIStyle.Crimson;
            seal.objective = "Survive the trap corridor and find the First Ancient Key";

            // entry hall dressing
            foreach (var x in new[] { -9f, 9f })
                Place(EG + "Buildings/LVL_3/Present_House_LVL_3/CGM_ENV_BLD_LVL3_fortress_pillar3.prefab", interior, g.C(3, 2) + new Vector3(x, 0, 1.5f), 0, 1, Anchor.Bottom, new Vector3(1.4f, 5.6f, 1.4f));
            Place(DD + "Props/Barrel.prefab", interior, g.C(1, 1) + new Vector3(-1.5f, 0, -1.5f), 20);
            Place(DD + "Props/Crate_C.prefab", interior, g.C(5, 1) + new Vector3(1.6f, 0, -1.6f), 10);
            Place(DD + "Props/Crate_A.prefab", interior, g.C(5, 1) + new Vector3(1.6f, 0.9f, -1.6f), 40);
            Place(DD + "Props/Bucket.prefab", interior, g.C(1, 2) + new Vector3(-1.8f, 0, 1.5f), 0);
            Brazier(interior, g.C(2, 2) + new Vector3(0, 0, 2f)); Brazier(interior, g.C(4, 2) + new Vector3(0, 0, 2f));
            var sign = TriggerBox("HallHint", interior, g.C(3, 2) + Vector3.up * 1.5f, new Vector3(6, 3, 4)).AddComponent<StoryTrigger>();
            sign.notification = "Watch the floor. Time your steps."; sign.notificationColor = UIStyle.Amber;

            // spikes: 6 strips, a rolling wave
            int strip = 0;
            foreach (int j in new[] { 3, 4 })
                for (int s = -1; s <= 1; s++)
                {
                    var t = Inst("SpikeStrip", interior, g.C(3, j) + new Vector3(0, 0, s * 2f)).GetComponent<SpikeTrap>();
                    t.mode = SpikeTrap.Mode.Periodic; t.period = 2.6f; t.upTime = 0.95f; t.offset = -strip * 0.25f; t.damage = 20; // wave rolls forward: sprint right behind it
                    strip++;
                }
            AddCheckpoint(interior, g.C(3, 5));
            Place(DD + "Props/Floor_Cage.prefab", interior, g.C(2, 5) + new Vector3(-1, 0, 0), 0);
            Place(EG + "Weapons/CGM_ENV_WEP_shield1.prefab", interior, g.C(4, 5) + new Vector3(2.6f, 1.5f, 0), 0, 1.4f, Anchor.Center);
            Place(DD + "Props/Table_A.prefab", interior, g.C(4, 5) + new Vector3(1.4f, 0, 1.2f), 0);

            // maces
            var m1 = Inst("SwingingMace", interior, g.C(3, 6)).GetComponent<SwingingTrap>(); m1.phaseOffset = 0f;
            var m2 = Inst("SwingingMace", interior, g.C(3, 7)).GetComponent<SwingingTrap>(); m2.phaseOffset = 0.5f;

            // dart plates: safe plates show the cyan glyph
            var launchers = new DartLauncher[3];
            for (int row = 0; row < 3; row++)
            {
                var wallX = g.C(3, 8).x + 2.95f; float z = g.C(3, 8).z - 2 + row * 2;
                var lg = Group("DartLauncher" + row, interior); lg.transform.position = new Vector3(wallX, 0, z);
                lg.transform.rotation = Quaternion.LookRotation(Vector3.left);
                var dl = lg.AddComponent<DartLauncher>(); dl.dartMaterial = M("DarkIron");
                var mz = new List<Transform>();
                foreach (var y in new[] { 0.75f, 1.35f })
                {
                    Prim(PrimitiveType.Cube, "Muzzle", lg.transform, new Vector3(0, y, 0), new Vector3(0.3f, 0.3f, 0.12f), M("Sandstone"));
                    Prim(PrimitiveType.Cylinder, "Hole", lg.transform, new Vector3(0, y, 0.07f), new Vector3(0.12f, 0.02f, 0.12f), M("Void"), new Vector3(90, 0, 0));
                    var m = new GameObject("MuzzlePoint").transform; m.SetParent(lg.transform, false); m.localPosition = new Vector3(0, y, 0.3f); mz.Add(m);
                }
                dl.muzzles = mz.ToArray();
                launchers[row] = dl;
            }
            var safe = new HashSet<Vector2Int> { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(1, 2) };
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                {
                    var pos = g.C(3, 8) + new Vector3(-2 + col * 2, 0, -2 + row * 2);
                    bool isSafe = safe.Contains(new Vector2Int(col, row));
                    var plateRoot = Group("Plate", interior); plateRoot.transform.position = pos;
                    var plate = Prim(PrimitiveType.Cube, "Stone", plateRoot.transform, new Vector3(0, 0.04f, 0), new Vector3(1.9f, 0.1f, 1.9f), M(isSafe ? "PlateSafe" : "PlateTrap"));
                    if (!isSafe)
                    {
                        var pp = plateRoot.AddComponent<PressurePlate>(); pp.plate = plate.transform; pp.targets = new MonoBehaviour[] { launchers[row] }; pp.rearmTime = 1.2f;
                    }
                }
            var dartHint = TriggerBox("PlateHint", interior, g.C(3, 7) + new Vector3(0, 1.5f, 2.5f), new Vector3(6, 3, 1)).AddComponent<StoryTrigger>();
            dartHint.notification = "Only the glowing glyphs are safe to step on."; dartHint.notificationColor = UIStyle.Cyan;

            AddCheckpoint(interior, g.C(3, 9));
            Inst("HealthRelic", interior, g.C(1, 9));
            Place(DD + "Props/Hanging_Cage.prefab", interior, g.C(1, 9) + new Vector3(-1.5f, 1.0f, 1.5f), 0);

            // collapsing bridge over the pit
            string[] pattern = { "SXX", "SSX", "XSX", "XSS", "XXS", "XSS" };
            for (int row = 0; row < 6; row++)
                for (int col = 0; col < 3; col++)
                {
                    var pos = g.C(3, 10) + new Vector3(-2 + col * 2, 0, -2 + row * 2);
                    if (pattern[row][col] == 'S')
                        Block(interior, pos + Vector3.down * 0.2f, new Vector3(1.95f, 0.4f, 1.95f), M("StonePlain"), "SafeTile");
                    else
                    {
                        var cr = Group("CrackedTile", interior); cr.transform.position = pos;
                        var tile = Block(cr.transform, pos + Vector3.down * 0.2f, new Vector3(1.95f, 0.4f, 1.95f), M("StoneCracked"), "Tile");
                        tile.isStatic = false;
                        cr.AddComponent<CollapsingFloor>().tile = tile.transform;
                    }
                }
            TriggerBox("PitKillZone", interior, g.C(3, 10) + new Vector3(0, -7, 3), new Vector3(6, 2, 12)).AddComponent<KillZone>().damage = 20;
            var bridgeHint = TriggerBox("BridgeHint", interior, g.C(3, 9) + Vector3.up * 1.5f, new Vector3(6, 3, 6)).AddComponent<StoryTrigger>();
            bridgeHint.notification = "Cracked stones will not hold your weight!"; bridgeHint.notificationColor = UIStyle.Amber;

            // hidden tripwire: darts from both walls + rising spikes ahead
            var trip = Group("HiddenTripwire", interior); trip.transform.position = g.C(3, 12) + new Vector3(0, 0, -1.5f);
            var tw = trip.AddComponent<PressurePlate>(); tw.hidden = true; tw.zoneSize = new Vector3(5.8f, 0.6f, 0.8f); tw.rearmTime = 3f;
            // a barely visible wire at ankle height: observant explorers can jump over it
            Prim(PrimitiveType.Cylinder, "Tripwire", trip.transform, new Vector3(0, 0.3f, 0), new Vector3(0.025f, 2.95f, 0.025f), M("BronzeMetal"), new Vector3(0, 0, 90));
            var tripTargets = new List<MonoBehaviour>();
            for (int side = -1; side <= 1; side += 2)
            {
                var lg = Group("WallDarts", interior); lg.transform.position = g.C(3, 12) + new Vector3(2.95f * side, 0, side * 0.6f);
                lg.transform.rotation = Quaternion.LookRotation(new Vector3(-side, 0, 0));
                var dl = lg.AddComponent<DartLauncher>(); dl.dartMaterial = M("DarkIron"); dl.volley = 4;
                var m = new GameObject("MuzzlePoint").transform; m.SetParent(lg.transform, false); m.localPosition = new Vector3(0, 1.1f, 0.3f);
                Prim(PrimitiveType.Cube, "Muzzle", lg.transform, new Vector3(0, 1.1f, 0), new Vector3(0.3f, 0.3f, 0.12f), M("Sandstone"));
                dl.muzzles = new[] { m };
                tripTargets.Add(dl);
            }
            var trapSpikes = Inst("SpikeStrip", interior, g.C(3, 12) + new Vector3(0, 0, 1.8f)).GetComponent<SpikeTrap>();
            trapSpikes.mode = SpikeTrap.Mode.Triggered; trapSpikes.triggerDelay = 0.45f; tripTargets.Add(trapSpikes);
            tw.targets = tripTargets.ToArray();

            // reward + key room
            var reward = TriggerBox("TrapSectionComplete", interior, g.C(3, 13) + Vector3.up * 1.5f, new Vector3(16, 3, 4)).AddComponent<StoryTrigger>();
            reward.awardPoints = ScoreTable.TrapSectionSurvived; reward.awardReason = "Trap Corridor Survived";
            reward.notification = "Trap corridor survived!"; reward.objective = "Claim the First Ancient Key"; reward.setCheckpoint = true;
            var door = Inst("StoneDoor", interior, g.C(3, 15)).GetComponent<DoorUnlockSystem>();
            door.lockedPrompt = "Sealed  -  take the Ancient Key";
            KeyPedestal(interior, g.C(3, 14), 0, "Pass through the northern door and descend deeper", door);
            foreach (var x in new[] { -6f, 6f }) Brazier(interior, g.C(3, 14) + new Vector3(x, 0, 1.5f), null, 1.1f, 3f);
            GlyphPanel(interior, g.C(2, 14) + new Vector3(0, 0.6f, 2.92f), Vector3.back);
            GlyphPanel(interior, g.C(4, 14) + new Vector3(0, 0.6f, 2.92f), Vector3.back);

            var exit = TriggerBox("Exit_ToArea2", interior, g.C(3, 16) + Vector3.up * 1.5f, new Vector3(6, 3, 4)).AddComponent<LevelExit>();
            exit.nextScene = Scenes.Area2; exit.loadingTitle = "The Hall of Symbols"; exit.condition = DoorCondition.Keys; exit.requiredKeys = 1;
            exit.lockedMessage = "Find the First Ancient Key first.";

            Dust(interior, g.C(3, 8) + Vector3.up * 2.5f, new Vector3(6, 5, 90), new Color(1f, 0.8f, 0.55f, 0.5f), 30);
            FinishScene(scene, Scenes.Area1, r);
        }

        static void AddCheckpoint(Transform parent, Vector3 pos)
        {
            TriggerBox("Checkpoint", parent, pos + Vector3.up * 1.5f, new Vector3(5.6f, 3, 5.6f)).AddComponent<Checkpoint>();
        }

        static KeyCollectible KeyPedestal(Transform parent, Vector3 pos, int index, string objectiveAfter, params MonoBehaviour[] unlock)
        {
            Block(parent, pos + Vector3.up * 0.2f, new Vector3(2.4f, 0.4f, 2.4f), M("Sandstone"), "KeyDais");
            Prim(PrimitiveType.Cube, "DaisTrim", parent, pos + Vector3.up * 0.41f, new Vector3(2.5f, 0.04f, 2.5f), M("GoldMetal"));
            Block(parent, pos + Vector3.up * 0.75f, new Vector3(0.8f, 0.7f, 0.8f), M("Sandstone"), "KeyPlinth");
            var k = Inst("AncientKey", parent, pos + Vector3.up * 0.4f).GetComponent<KeyCollectible>();
            k.keyIndex = index; k.objectiveAfter = objectiveAfter; k.triggerOnCollect = unlock;
            SpotLight(parent, pos + new Vector3(0, 5.5f, -1.5f), pos + Vector3.up, new Color(1f, 0.8f, 0.45f), 6f, 10f, 40f, true);
            return k;
        }

        // ======================================================================= AREA 2
        static void BuildArea2()
        {
            var scene = NewScene(Scenes.Area2);
            InteriorLighting(new Color(0.11f, 0.095f, 0.08f), 0.012f, 1.4f);
            var g = new Grid(new Vector3(-24, 0, 3),
                "####E####", // 12
                "####D####", // 11
                "###KKK###", // 10
                "###PPP###", // 9
                "###PPP###", // 8
                "###LLL###", // 7
                "####M####", // 6
                "#.......#", // 5
                "#.......#", // 4
                "#.......#", // 3
                "#.......#", // 2
                "####.####", // 1
                "####S####");// 0
            var r = SetupGameplayScene(2, "The Hall of Symbols", "Area II", "Solve the ancient puzzle to open the sealed door", "Puzzle", g.C(4, 0), 0, false);
            PostVolume("Area2Post", 1.0f, 0.55f, 15, 5, new Color(1f, 0.95f, 0.88f), 0.35f);
            var lv = r.level;
            BuildGrid(g, lv, 2, "P", true, true, 2);

            // Egyptian dressing of the hall
            for (int i = 1; i <= 7; i++)
            {
                foreach (int j in new[] { 2, 5 })
                {
                    var dir = j == 2 ? Vector3.back : Vector3.forward;
                    if (g.Walk(i, j + (j == 2 ? -1 : 1))) continue;
                    var wallPt = g.C(i, j) + dir * 2.95f;
                    GlyphPanel(lv, wallPt + Vector3.up * 1.2f, -dir, 3.2f);
                    Place(EG + "Buildings/LVL_3/CGM_ENV_BLD_LVL3_golden_decor3.prefab", lv, wallPt + Vector3.up * WallH - dir * 0.08f, 0, 1, Anchor.Bottom, new Vector3(Cell, 0, 0));
                    Place(EG + "Buildings/LVL_3/CGM_ENV_BLD_LVL3_border2.prefab", lv, wallPt + Vector3.up * (WallH * 2 - 0.9f) - dir * 0.35f, 0, 1, Anchor.Bottom, new Vector3(Cell, 0, 0));
                }
            }
            foreach (var (i, j) in new[] { (1, 2), (7, 2), (1, 5), (7, 5) })
            {
                Place(EG + "Buildings/LVL_3/Present_House_LVL_3/CGM_ENV_BLD_LVL3_sharp_pillar1.prefab", lv, g.C(i, j) + new Vector3(i == 1 ? -1.5f : 1.5f, 0, j == 2 ? -1.5f : 1.5f), 0, 1.15f);
                Solid(lv, g.C(i, j) + new Vector3(i == 1 ? -1.5f : 1.5f, 5, j == 2 ? -1.5f : 1.5f), new Vector3(1.8f, 10, 1.8f), "ObeliskCol");
            }
            foreach (int i in new[] { 1, 7 }) foreach (int j in new[] { 3, 4 })
                    Brazier(lv, g.C(i, j) + new Vector3(i == 1 ? -1.6f : 1.6f, 0, 0), null, 1.2f, 3.5f);

            // pillars + mural
            var pm = new GameObject("PuzzleManager").AddComponent<PuzzleManager>();
            pm.solution = new[] { 2, 0, 3, 1 };
            int[] starts = { 0, 1, 1, 2 };
            var pillars = new List<SymbolPillar>();
            int idx = 0;
            foreach (int i in new[] { 2, 3, 5, 6 })
            {
                var p = Inst("SymbolPillar", lv, g.C(i, 3) + new Vector3(0, 0, 1)).GetComponent<SymbolPillar>();
                p.startIndex = starts[idx++];
                pillars.Add(p);
                SpotLight(lv, g.C(i, 3) + new Vector3(0, 10.5f, -3f), g.C(i, 3) + new Vector3(0, 2f, 1f), new Color(1f, 0.8f, 0.55f), 14f, 16f, 38f, i == 3);
                Prim(PrimitiveType.Cube, "Plaque", lv, g.C(i, 3) + new Vector3(0, 0.02f, -1.4f), new Vector3(1.4f, 0.04f, 0.6f), M("GoldMetal"));
            }
            pm.pillars = pillars.ToArray();
            float muralZ = g.C(4, 5).z + 2.93f;
            var mural = Prim(PrimitiveType.Quad, "Mural", lv, new Vector3(0, 7.6f, muralZ), new Vector3(13f, 3.25f, 1), M("Mural"));
            mural.transform.rotation = Quaternion.identity;
            Prim(PrimitiveType.Cube, "MuralFrame", lv, new Vector3(0, 7.6f, muralZ + 0.05f), new Vector3(13.6f, 3.8f, 0.1f), M("GoldMetal"));
            pm.muralLight = SpotLight(lv, new Vector3(0, 3.5f, muralZ - 7f), new Vector3(0, 7.6f, muralZ), new Color(0.3f, 0.95f, 1f), 9f, 16f, 45f);
            var hint = TriggerBox("PuzzleHint", lv, g.C(4, 2) + Vector3.up * 1.5f, new Vector3(30, 3, 4)).AddComponent<StoryTrigger>();
            hint.notification = "Turn the four pillars to match the mural above the sealed door."; hint.notificationColor = UIStyle.Cyan;

            // sealed door, landing, pit with rising bridge, key
            var sealedDoor = Inst("StoneDoor", lv, g.C(4, 6)).GetComponent<DoorUnlockSystem>();
            sealedDoor.lockedPrompt = "Sealed by an ancient mechanism"; sealedDoor.openedMessage = "The sealed door grinds open!";
            var b1 = Block(lv, g.C(4, 8) + Vector3.down * 0.6f, new Vector3(3f, 1.2f, Cell + 0.02f), M("Sandstone"), "BridgeBlock1");
            var b2 = Block(lv, g.C(4, 9) + Vector3.down * 0.6f, new Vector3(3f, 1.2f, Cell + 0.02f), M("Sandstone"), "BridgeBlock2");
            b1.isStatic = b2.isStatic = false;
            var rp1 = b1.AddComponent<RisingPlatform>(); rp1.delay = 1.2f;
            var rp2 = b2.AddComponent<RisingPlatform>(); rp2.delay = 2.0f;
            pm.onSolved = new MonoBehaviour[] { sealedDoor, rp1, rp2 };
            AddCheckpoint(lv, g.C(4, 7));
            TriggerBox("PitKillZone", lv, g.C(4, 8) + new Vector3(0, -7, 3), new Vector3(18, 2, 12)).AddComponent<KillZone>().damage = 20;
            var exitDoor = Inst("StoneDoor", lv, g.C(4, 11)).GetComponent<DoorUnlockSystem>();
            exitDoor.condition = DoorCondition.Keys; exitDoor.requiredKeys = 2;
            KeyPedestal(lv, g.C(4, 10), 1, "The way north is open. Enter the Labyrinth.");
            foreach (var x in new[] { -6f, 6f }) Brazier(lv, g.C(4, 10) + new Vector3(x, 0, 0), new Color(0.3f, 0.9f, 1f), 1.1f, 3f);
            var exit = TriggerBox("Exit_ToArea3", lv, g.C(4, 12) + Vector3.up * 1.5f, new Vector3(6, 3, 4)).AddComponent<LevelExit>();
            exit.nextScene = Scenes.Area3; exit.loadingTitle = "The Labyrinth"; exit.condition = DoorCondition.Keys; exit.requiredKeys = 2;
            Dust(lv, new Vector3(0, 4, 24), new Vector3(42, 8, 30), new Color(1f, 0.85f, 0.6f, 0.5f), 40);
            FinishScene(scene, Scenes.Area2, r);
        }

        // ======================================================================= AREA 3
        static void BuildArea3()
        {
            var scene = NewScene(Scenes.Area3);
            InteriorLighting(new Color(0.09f, 0.08f, 0.07f), 0.016f, 2.1f);
            var g = new Grid(new Vector3(-36, 0, 3),
                "######X######", // 12
                "######G######", // 11
                "#...#...#..h#", // 10
                "#.#.#.#.#.###", // 9
                "#.#...#.E.#K#", // 8
                "#.#####T###D#", // 7
                "#.E...#.#...#", // 6
                "###.#.#.#.###", // 5
                "#...#.H.#.E.#", // 4
                "#.###.#.#.#.#", // 3
                "#.T...#...#L#", // 2
                "#####.###.###", // 1
                "#####S#######");// 0
            var r = SetupGameplayScene(3, "The Labyrinth", "Area III", "Find the Third Ancient Key. Its vault (north-east) is locked: find the hidden lever (south-east dead end)", "Dungeon", g.C(5, 0), 0, false);
            PostVolume("Area3Post", 1.0f, 0.6f, 15, 0, new Color(1f, 0.95f, 0.9f), 0.38f);
            var lv = r.level;
            BuildGrid(g, lv, 1, "", false, true, 1);

            // hidden passage (cracked wall)
            var hp = g.First('H');
            var hpGo = Group("HiddenPassage", lv); hpGo.transform.position = g.C(hp);
            var crack = Block(hpGo.transform, g.C(hp) + Vector3.up * (WallH / 2), new Vector3(Cell - 0.1f, WallH, 2.5f), M("StoneCracked"), "CrackedWall");
            crack.transform.rotation = Quaternion.Euler(0, 90, 0); crack.isStatic = false;
            hpGo.AddComponent<HiddenPassage>().wall = crack.transform;
            Place(EG + "Vegetation/CGM_ENV_VEG_vine17.prefab", hpGo.transform, g.C(hp) + new Vector3(-1.3f, 3.5f, 0), 90, 3f, Anchor.Center);

            // lever-locked door + lever
            var door = Inst("StoneDoor", lv, g.C(g.First('D'))).GetComponent<DoorUnlockSystem>();
            door.lockedPrompt = "Locked  -  a hidden lever must be pulled";
            var lp = g.First('L');
            var lever = Inst("Lever", lv, g.C(lp) + new Vector3(0, 0, -2.95f), 0).GetComponent<Lever>();
            lever.targets = new MonoBehaviour[] { door };
            lever.objectiveAfter = "The sealed vault is open. Claim the Third Ancient Key.";

            // spikes
            foreach (var t in g.Find('T'))
            {
                bool eastWest = g.Walk(t.x - 1, t.y) && g.Walk(t.x + 1, t.y);
                for (int s = -1; s <= 1; s++)
                {
                    var off = eastWest ? new Vector3(s * 2f, 0, 0) : new Vector3(0, 0, s * 2f);
                    var st = Inst("SpikeStrip", lv, g.C(t) + off, eastWest ? 90 : 0).GetComponent<SpikeTrap>();
                    st.period = 2.2f; st.upTime = 0.9f; st.offset = t.x * 0.3f; // the three strips of a cell rise together
                }
            }
            // sentinels
            foreach (var e in g.Find('E')) Inst("Sentinel", lv, g.C(e), Rnd(0, 360));
            var warn = TriggerBox("SentinelWarning", lv, g.C(5, 2) + Vector3.up * 1.5f, new Vector3(6, 3, 6)).AddComponent<StoryTrigger>();
            warn.notification = "Stone sentinels guard these halls. Fight with Left Mouse, dodge with Right Mouse."; warn.notificationColor = UIStyle.Amber;
            // guidance: players could not find the key, so point at the cracked wall, the lever and the vault
            var crackHint = TriggerBox("CrackedWallHint", lv, g.C(5, 4) + Vector3.up * 1.5f, new Vector3(5, 3, 5)).AddComponent<StoryTrigger>();
            crackHint.notification = "That wall to the east looks cracked... press E to push it (shortcut!)"; crackHint.notificationColor = UIStyle.Cyan;
            var vaultHint = TriggerBox("VaultHint", lv, g.C(11, 6) + Vector3.up * 1.5f, new Vector3(5, 3, 5)).AddComponent<StoryTrigger>();
            vaultHint.notification = "The key vault is just ahead. If its door is still sealed, pull the hidden lever in the south-east dead end."; vaultHint.notificationColor = UIStyle.Amber;
            var leverHint = TriggerBox("LeverHint", lv, g.C(11, 4) + Vector3.up * 1.5f, new Vector3(5, 3, 5)).AddComponent<StoryTrigger>();
            leverHint.notification = "A red glow ahead... the hidden lever! Press E to pull it."; leverHint.notificationColor = UIStyle.Crimson;
            // a cyan beacon above the vault, visible over the maze walls' tops through the torch-lit haze
            PointLight(lv, g.C(11, 8) + Vector3.up * 3.5f, new Color(0.3f, 0.95f, 1f), 4f, 10f, false, true, "VaultBeacon");
            Inst("HealthRelic", lv, g.C(g.First('h')));
            Inst("HealthRelic", lv, g.C(1, 2));

            // key vault
            var kp = g.First('K');
            KeyPedestal(lv, g.C(kp), 2, "All keys found! Reach the Guardian's Gate at the north of the Labyrinth.");
            // guardian gate
            var gate = Inst("IronGate", lv, g.C(g.First('G'))).GetComponent<DoorUnlockSystem>();
            gate.condition = DoorCondition.Keys; gate.requiredKeys = 3; gate.openedMessage = "The Guardian's Gate opens...";
            foreach (var x in new[] { -2.4f, 2.4f }) Brazier(lv, g.C(6, 10) + new Vector3(x, 0, 1.6f), new Color(0.85f, 0.1f, 0.2f), 1f, 3f);
            var exit = TriggerBox("Exit_ToArea4", lv, g.C(g.First('X')) + Vector3.up * 1.5f, new Vector3(6, 3, 4)).AddComponent<LevelExit>();
            exit.nextScene = Scenes.Area4; exit.loadingTitle = "The Guardian's Arena"; exit.condition = DoorCondition.Keys; exit.requiredKeys = 3;
            exit.lockedMessage = "The gate needs all three Ancient Keys.";

            // dressing: props in dead ends, statues and decals
            Place(DD + "Props/Barrel.prefab", lv, g.C(9, 1) + new Vector3(1.5f, 0, -1.5f), 0);
            Place(DD + "Props/Crate_B.prefab", lv, g.C(9, 1) + new Vector3(-1.4f, 0, -1.4f), 30);
            Place(DD + "Props/Table_B.prefab", lv, g.C(1, 4) + new Vector3(-1.5f, 0, 0), 0);
            Place(DD + "Props/Stool_A_Broken.prefab", lv, g.C(1, 4) + new Vector3(-0.2f, 0, 1f), 0);
            Place(DD + "Props/Hanging_Cage.prefab", lv, g.C(3, 8) + new Vector3(0, 1.0f, 1.5f), 0);
            Place(DD + "Props/Floor_Cage.prefab", lv, g.C(10, 10) + new Vector3(0, 0, 1.5f), 0);
            Place(EG + "Ground/CGM_ENV_GRD_broken_pillar2.prefab", lv, g.C(4, 6) + new Vector3(1.5f, 0, 1.5f), 30, 0.8f);
            Place(EG + "Buildings/LVL_3/Present_House_LVL_3/CGM_ENV_BLD_LVL3_fortress_pillar3.prefab", lv, g.C(5, 10) + new Vector3(-1.6f, 0, 1.6f), 0, 1, Anchor.Bottom, new Vector3(1.4f, 5.6f, 1.4f));
            Place(EG + "Buildings/LVL_3/Present_House_LVL_3/CGM_ENV_BLD_LVL3_fortress_pillar3.prefab", lv, g.C(7, 10) + new Vector3(1.6f, 0, 1.6f), 0, 1, Anchor.Bottom, new Vector3(1.4f, 5.6f, 1.4f));
            Dust(lv, new Vector3(0, 2.5f, 39), new Vector3(78, 5, 78), new Color(1f, 0.8f, 0.55f, 0.45f), 50);
            FinishScene(scene, Scenes.Area3, r);
        }

        // ======================================================================= AREA 4
        static void BuildArea4()
        {
            var scene = NewScene(Scenes.Area4);
            InteriorLighting(new Color(0.11f, 0.07f, 0.07f), 0.012f, 1.9f);
            var g = new Grid(new Vector3(-18, 0, 3),
                "###X###", // 9
                "###D###", // 8
                "#.....#", // 7
                "#.....#", // 6
                "#.....#", // 5
                "#.....#", // 4
                "#.....#", // 3
                "###A###", // 2
                "###.###", // 1
                "###S###");// 0
            var r = SetupGameplayScene(4, "The Guardian's Arena", "Area IV", "Enter the arena", "Dungeon", g.C(3, 0), 0, false);
            PostVolume("Area4Post", 1.2f, 0.55f, 18, 0, new Color(1f, 0.9f, 0.9f), 0.4f);
            var lv = r.level;
            BuildGrid(g, lv, 2, "", false, true, 0);
            var center = g.C(3, 5);
            PointLight(lv, center + Vector3.up * 9.5f, new Color(1f, 0.72f, 0.5f), 5f, 30f, false, false, "ArenaOverhead");
            SpotLight(lv, center + new Vector3(0, 11f, -4f), g.C(3, 7) + Vector3.up * 1.5f, new Color(0.9f, 0.3f, 0.35f), 18f, 22f, 40f, true);

            // arena dressing
            var emblem = Prim(PrimitiveType.Quad, "FloorEmblem", lv, center + new Vector3(0, 0.02f, 3), new Vector3(9, 9, 1), M("PillarFace2"), new Vector3(90, 0, 0));
            foreach (var (x, z) in new[] { (-7.5f, -5f), (7.5f, -5f), (-7.5f, 6f), (7.5f, 6f) })
            {
                var p = center + new Vector3(x, 0, z);
                for (int k = 0; k < 2; k++) Place(DD + "Pillars/Pillar_A.prefab", lv, p + Vector3.up * k * WallH, 0, 1, Anchor.Bottom, new Vector3(1.8f, WallH, 1.8f));
                Solid(lv, p + Vector3.up * WallH, new Vector3(1.8f, WallH * 2, 1.8f), "PillarCol");
            }
            foreach (var (x, z, c) in new[] { (-12.5f, -12.5f, 0), (12.5f, -12.5f, 1), (-12.5f, 12.5f, 1), (12.5f, 12.5f, 0) })
                Brazier(lv, center + new Vector3(x, 0, z), c == 0 ? new Color(0.9f, 0.1f, 0.2f) : new Color(0.2f, 0.9f, 1f), 1.2f, 4.5f);
            foreach (var x in new[] { -14.5f, 14.5f })
                for (int k = -1; k <= 1; k++)
                {
                    var wp = center + new Vector3(x, 2.8f, k * 8f);
                    Torch(lv, wp, x < 0 ? Vector3.right : Vector3.left, k == 0);
                    Place(EG + "Weapons/CGM_ENV_WEP_shield3.prefab", lv, wp + new Vector3(x < 0 ? 0.15f : -0.15f, 3.2f, 0), 0, 1.6f, Anchor.Center);
                    Place(EG + "Weapons/CGM_ENV_WEP_spear5.prefab", lv, wp + new Vector3(x < 0 ? 0.25f : -0.25f, 3.2f, 0), 90, 1.4f, Anchor.Center);
                }
            foreach (var x in new[] { -13f, 13f })
                Place(EG + "Buildings/LVL_3/Present_House_LVL_3/CGM_ENV_BLD_LVL3_sharp_pillar1.prefab", lv, g.C(3, 7) + new Vector3(x * 0.45f, 0, 1.8f), 0, 1.1f);
            Solid(lv, g.C(3, 7) + new Vector3(-5.85f, 5, 1.8f), new Vector3(1.8f, 10, 1.8f)); Solid(lv, g.C(3, 7) + new Vector3(5.85f, 5, 1.8f), new Vector3(1.8f, 10, 1.8f));
            Block(lv, g.C(3, 7) + new Vector3(0, 0.15f, 0.5f), new Vector3(8, 0.3f, 4), M("Sandstone"), "Dais");

            // doors
            var entrance = Inst("StoneDoor", lv, g.C(3, 2)).GetComponent<DoorUnlockSystem>();
            entrance.startOpen = true; entrance.openOffset = new Vector3(0, -6.2f, 0); entrance.lockedPrompt = "There is no way back";
            var exitDoor = Inst("StoneDoor", lv, g.C(3, 8)).GetComponent<DoorUnlockSystem>();
            exitDoor.lockedPrompt = "Sealed by the Guardian's power";
            var exit = TriggerBox("Exit_ToArea5", lv, g.C(3, 9) + Vector3.up * 1.5f, new Vector3(6, 3, 4)).AddComponent<LevelExit>();
            exit.nextScene = Scenes.Area5; exit.loadingTitle = "The Heart Chamber"; exit.condition = DoorCondition.BossDefeated;
            exit.lockedMessage = "Defeat the Joker Guardian first.";

            // boss
            var boss = Inst("JokerGuardian", null, g.C(3, 7) + new Vector3(0, 0.3f, 0), 180).GetComponent<BossAI>();
            boss.exitDoor = exitDoor;
            var relic = Inst("HealthRelic", lv, center); relic.SetActive(false); relic.name = "HealthRelicTemplate";
            boss.healthPickupTemplate = relic;
            var s1 = new GameObject("PickupSpotW").transform; s1.position = center + new Vector3(-11, 0, 0);
            var s2 = new GameObject("PickupSpotE").transform; s2.position = center + new Vector3(11, 0, 0);
            boss.pickupSpots = new[] { s1, s2 };
            var trig = TriggerBox("BossArenaTrigger", lv, g.C(3, 3) + new Vector3(0, 1.5f, 0.5f), new Vector3(Cell * 5, 3, 3)).AddComponent<BossArenaTrigger>();
            trig.boss = boss; trig.entranceDoor = entrance;
            var camStart = new GameObject("IntroCameraStart").transform; camStart.position = g.C(3, 3) + new Vector3(0, 6, -2);
            trig.cameraStart = camStart;
            var warn = TriggerBox("ArenaWarning", lv, g.C(3, 1) + Vector3.up * 1.5f, new Vector3(6, 3, 4)).AddComponent<StoryTrigger>();
            warn.notification = "Something ancient stirs beyond this door..."; warn.notificationColor = UIStyle.Crimson;
            Inst("HealthRelic", lv, g.C(3, 1) + new Vector3(0, 0, -1));
            Dust(lv, center + Vector3.up * 5, new Vector3(30, 10, 30), new Color(1f, 0.5f, 0.4f, 0.4f), 40);
            FinishScene(scene, Scenes.Area4, r);
        }

        // ======================================================================= AREA 5
        static void BuildArea5()
        {
            var scene = NewScene(Scenes.Area5);
            InteriorLighting(new Color(0.05f, 0.09f, 0.11f), 0.01f, 1.2f);
            var g = new Grid(new Vector3(-18, 0, 3),
                "##HHH##", // 8
                "#.....#", // 7
                "#.....#", // 6
                "#.....#", // 5
                "#.....#", // 4
                "#.....#", // 3
                "##...##", // 2
                "###.###", // 1
                "###S###");// 0
            var r = SetupGameplayScene(5, "The Heart Chamber", "Area V", "Claim the Heart of Eternity", "Final", g.C(3, 0), 0, false);
            PostVolume("Area5Post", 1.6f, 0.45f, 16, 10, new Color(0.92f, 1f, 1f), 0.35f);
            var lv = r.level;
            BuildGrid(g, lv, 3, "", true, true, 0);
            float H = WallH * 3;

            // dais with steps (0.4 m rises so the player can walk up)
            var heartPos = g.C(3, 8);
            Block(lv, heartPos + new Vector3(0, 0.2f, -0.5f), new Vector3(18, 0.4f, 7), M("Sandstone"), "Step1");
            Block(lv, heartPos + new Vector3(0, 0.6f, 0.5f), new Vector3(12, 0.4f, 5), M("Sandstone"), "Step2");
            Prim(PrimitiveType.Cube, "StepTrim1", lv, heartPos + new Vector3(0, 0.41f, -4f), new Vector3(18, 0.03f, 0.1f), M("GoldMetal"));
            Prim(PrimitiveType.Cube, "StepTrim2", lv, heartPos + new Vector3(0, 0.81f, -2f), new Vector3(12, 0.03f, 0.1f), M("GoldMetal"));
            Block(lv, heartPos + new Vector3(0, 1.4f, 1f), new Vector3(2.6f, 1.2f, 2.6f), M("Sandstone"), "Pedestal");
            Prim(PrimitiveType.Cube, "PedestalTrim", lv, heartPos + new Vector3(0, 2.02f, 1f), new Vector3(2.8f, 0.06f, 2.8f), M("GoldMetal"));
            var heart = Inst("HeartOfEternity", lv, heartPos + new Vector3(0, 2.0f, 1f)).GetComponent<ArtifactCollectible>();

            // god ray and chamber lights
            var ray = MeshObj(coneMesh, "GodRay", lv, heartPos + new Vector3(0, H - 0.5f, 1f), new Vector3(7f, 15f, 7f), M("GodRay"), new Vector3(180, 0, 0));
            SpotLight(lv, heartPos + new Vector3(0, H - 1, 1f), heartPos + new Vector3(0, 2, 1f), new Color(0.4f, 0.95f, 1f), 30f, 22f, 35f, true);
            var chamberLights = new List<Light>();
            for (int j = 3; j <= 7; j++)
                foreach (var x in new[] { -9f, 9f })
                {
                    var p = new Vector3(x, 0, g.C(3, j).z);
                    Place(EG + "Buildings/LVL_3/Present_House_LVL_3/CGM_ENV_BLD_LVL3_sharp_pillar1.prefab", lv, p, 0, 1, Anchor.Bottom, new Vector3(2.2f, 14.5f, 2.2f));
                    Solid(lv, p + Vector3.up * 7, new Vector3(2.2f, 14, 2.2f), "PillarCol");
                    if (j % 2 == 1) chamberLights.Add(Brazier(lv, p + new Vector3(x < 0 ? 2.4f : -2.4f, 0, 0), new Color(1f, 0.72f, 0.3f), 1.1f, 3.5f).GetComponentInChildren<Light>());
                }
            heart.chamberLights = chamberLights.ToArray();
            // glowing inscriptions + Egyptian bands on the side walls
            foreach (var x in new[] { -14.9f, 14.9f })
            {
                for (int k = 0; k < 2; k++)
                {
                    var q = Prim(PrimitiveType.Quad, "Inscription", lv, new Vector3(x, 9f, g.C(3, 3).z + 6 + k * 12), new Vector3(11, 2.75f, 1), M("Mural"));
                    q.transform.rotation = Quaternion.LookRotation(new Vector3(x > 0 ? 1 : -1, 0, 0));
                }
                for (float z = g.C(3, 2).z - 3; z < g.C(3, 7).z + 3; z += 3.76f)
                {
                    Place(EG + "Buildings/LVL_3/CGM_ENV_BLD_LVL3_golden_decor3.prefab", lv, new Vector3(x - Mathf.Sign(x) * 0.05f, WallH, z + 1.88f), 90, 1, Anchor.Bottom);
                    Place(EG + "Buildings/LVL_3/CGM_ENV_BLD_LVL3_border2.prefab", lv, new Vector3(x - Mathf.Sign(x) * 0.3f, WallH * 2, z + 1.88f), 90, 1, Anchor.Bottom);
                }
                for (int j = 3; j <= 7; j += 2)
                    GlyphPanel(lv, new Vector3(x - Mathf.Sign(x) * 0.15f, 1f, g.C(3, j).z), new Vector3(-Mathf.Sign(x), 0, 0), 3.6f);
            }
            var back = Prim(PrimitiveType.Quad, "BackInscription", lv, new Vector3(0, 10f, g.C(3, 8).z + 2.9f), new Vector3(16, 4, 1), M("Mural"));
            back.transform.rotation = Quaternion.identity;
            Dust(lv, new Vector3(0, 6, g.C(3, 5).z), new Vector3(28, 12, 36), new Color(0.4f, 0.9f, 1f, 0.5f), 60);
            var hint = TriggerBox("HeartHint", lv, g.C(3, 3) + Vector3.up * 1.5f, new Vector3(30, 3, 4)).AddComponent<StoryTrigger>();
            hint.notification = "The Heart of Eternity awaits. Approach and press E."; hint.notificationColor = UIStyle.Cyan;
            FinishScene(scene, Scenes.Area5, r);
        }
    }
}
