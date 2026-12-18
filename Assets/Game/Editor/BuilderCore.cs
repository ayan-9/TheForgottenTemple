using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ForgottenTemple.EditorTools
{
    /// <summary>
    /// Builds the whole game from code: generated textures, materials, meshes and audio, character prefabs,
    /// UI, and the six scenes (MainMenu + five areas), then optionally the Windows player.
    /// Menu: Forgotten Temple > Build Everything / Build Windows Player.
    /// </summary>
    public static partial class TempleBuilder
    {
        public const string Root = "Assets/Game";
        const string Gen = Root + "/Generated";
        const string TexDir = Gen + "/Textures";
        const string MatDir = Gen + "/Materials";
        const string MeshDir = Gen + "/Meshes";
        const string NavDir = Gen + "/NavMesh";
        const string PrefabDir = Root + "/Prefabs";
        const string SceneDir = Root + "/Scenes";
        const string AudioDir = Root + "/Audio";
        const string DD = "Assets/ThirdParty/Decrepit Dungeon LITE/Prefabs/";
        const string EG = "Assets/ThirdParty/CGM_EgyptPack/Prefabs/";
        const string RustKeyPrefab = "Assets/ThirdParty/Rust Key/Prefabs/rust_key.prefab";
        public const float Cell = 6f;
        public const float WallH = 5.8f;

        const int LayerDefault = 0, LayerNoNav = 1, LayerPlayer = 2, LayerEnemy = 8;

        static System.Random rng = new System.Random(1234);
        static float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static T Pick<T>(params T[] items) => items[rng.Next(items.Length)];

        // ======================================================================= entry points
        [MenuItem("Forgotten Temple/Build Everything (Assets + Scenes)")]
        public static void BuildAll()
        {
            var t0 = DateTime.Now;
            rng = new System.Random(1234);
            EnsureFolders();
            ConfigureProject();
            GenerateTextures();
            GenerateMeshes();
            GenerateMaterials();
            GenerateAudio(false);
            BuildPrefabs();
            CapturePortrait();
            BuildMainMenuScene();
            BuildArea1();
            BuildArea2();
            BuildArea3();
            BuildArea4();
            BuildArea5();
            SetBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[TempleBuilder] Build Everything finished in {(DateTime.Now - t0).TotalSeconds:0.0}s");
        }

        [MenuItem("Forgotten Temple/Build Windows Player")]
        public static void BuildWindows()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../TheForgottenTemple/Build"));
            BuildWindowsTo(outDir);
        }

        public static void BuildWindowsTo(string outDir)
        {
            Directory.CreateDirectory(outDir);
            SetBuildScenes();
            var opts = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(outDir, "TheForgottenTemple.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[TempleBuilder] Windows build result: {report.summary.result}, size {report.summary.totalSize / (1024 * 1024)} MB, errors {report.summary.totalErrors}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Batch-mode entry point: build everything, then the Windows player.</summary>
        public static void BatchBuildAll()
        {
            BuildAll();
            string outDir = Environment.GetEnvironmentVariable("FT_BUILD_DIR");
            if (string.IsNullOrEmpty(outDir)) outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../TheForgottenTemple/Build"));
            BuildWindowsTo(outDir);
        }

        public static void BatchBuildScenesOnly() => BuildAll();

        /// <summary>Batch-mode entry point: WebGL player for GitHub Pages (env FT_WEB_DIR). Uses the already generated scenes.</summary>
        public static void BatchBuildWebGL()
        {
            string outDir = Environment.GetEnvironmentVariable("FT_WEB_DIR");
            if (string.IsNullOrEmpty(outDir)) outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../TheForgottenTemple/WebGL"));
            Directory.CreateDirectory(outDir);
            SetBuildScenes();
            // GitHub Pages can't send Content-Encoding headers, so the loader decompresses gzip itself.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.template = "APPLICATION:Default";
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = true;
            // smaller generated C++ = less memory for the wasm compiler on low-RAM machines
            PlayerSettings.SetIl2CppCodeGeneration(UnityEditor.Build.NamedBuildTarget.WebGL, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            Debug.Log($"[TempleBuilder] WebGL build result: {report.summary.result}, size {report.summary.totalSize / (1024 * 1024)} MB, errors {report.summary.totalErrors}");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        static void SetBuildScenes()
        {
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene($"{SceneDir}/{Scenes.MainMenu}.unity", true) };
            foreach (var s in Scenes.Gameplay) list.Add(new EditorBuildSettingsScene($"{SceneDir}/{s}.unity", true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void EnsureFolders()
        {
            foreach (var d in new[] { Gen, TexDir, MatDir, MeshDir, NavDir, PrefabDir, SceneDir, AudioDir, AudioDir + "/Music", AudioDir + "/SFX",
                         Root + "/Resources", Root + "/Resources/Materials", Gen + "/Profiles" })
                Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
        }

        static void ConfigureProject()
        {
            PlayerSettings.companyName = "NED University - CT-24279";
            PlayerSettings.productName = "The Forgotten Temple";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            // NavMesh agent: climb no higher than the explorer's CharacterController step (0.45 m), so the
            // baked navigation never routes over obstacles the player cannot cross (e.g. the 0.7 m key plinths).
            var navAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset");
            if (navAssets.Length > 0)
            {
                var navSo = new SerializedObject(navAssets[0]);
                var agents = navSo.FindProperty("m_Settings");
                for (int i = 0; agents != null && i < agents.arraySize; i++)
                {
                    var climb = agents.GetArrayElementAtIndex(i).FindPropertyRelative("agentClimb");
                    if (climb != null) climb.floatValue = 0.42f;
                }
                navSo.ApplyModifiedProperties();
            }
            // Layer 8 = Enemy (ignored by the camera probe and the NavMesh bake).
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layersProp = tagManager.FindProperty("layers");
            if (layersProp != null && layersProp.arraySize > LayerEnemy)
            {
                layersProp.GetArrayElementAtIndex(LayerEnemy).stringValue = "Enemy";
                tagManager.ApplyModifiedProperties();
            }
            // Make the PC quality level the default for Standalone.
            var names = QualitySettings.names;
            int pc = Array.IndexOf(names, "PC");
            if (pc >= 0) QualitySettings.SetQualityLevel(pc, true);
            // Slightly better URP defaults for torch-lit interiors.
            var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.shadowDistance = 45f;
                EditorUtility.SetDirty(urp);
            }
        }

        // ======================================================================= textures
        class Img
        {
            public readonly int W, H;
            public readonly Color[] P;
            public Img(int w, int h, Color fill) { W = w; H = h; P = Enumerable.Repeat(fill, w * h).ToArray(); }
            public Color Get(int x, int y) => P[Mathf.Clamp(y, 0, H - 1) * W + Mathf.Clamp(x, 0, W - 1)];
            public void Blend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= W || y >= H || a <= 0) return;
                int i = y * W + x; var d = P[i];
                a = Mathf.Clamp01(a * c.a);
                P[i] = new Color(Mathf.Lerp(d.r, c.r, a), Mathf.Lerp(d.g, c.g, a), Mathf.Lerp(d.b, c.b, a), Mathf.Max(d.a, a) + d.a * 0 );
                if (d.a < 1) P[i].a = a + d.a * (1 - a);
            }
            /// <summary>Anti-aliased thick line (coordinates in pixels).</summary>
            public void Line(float x0, float y0, float x1, float y1, float width, Color c)
            {
                int minX = (int)(Mathf.Min(x0, x1) - width), maxX = (int)(Mathf.Max(x0, x1) + width);
                int minY = (int)(Mathf.Min(y0, y1) - width), maxY = (int)(Mathf.Max(y0, y1) + width);
                var a = new Vector2(x0, y0); var b = new Vector2(x1, y1); var ab = b - a; float len2 = Mathf.Max(1e-5f, ab.sqrMagnitude);
                for (int y = minY; y <= maxY; y++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                        float d = Vector2.Distance(p, a + ab * t);
                        Blend(x, y, c, Mathf.Clamp01(width * 0.5f - d + 0.5f));
                    }
            }
            public void Polyline(IList<Vector2> pts, float width, Color c, bool closed = false)
            {
                for (int i = 0; i < pts.Count - 1; i++) Line(pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, width, c);
                if (closed) Line(pts[pts.Count - 1].x, pts[pts.Count - 1].y, pts[0].x, pts[0].y, width, c);
            }
            public void Disc(float cx, float cy, float r, Color c)
            {
                for (int y = (int)(cy - r - 2); y <= cy + r + 2; y++)
                    for (int x = (int)(cx - r - 2); x <= cx + r + 2; x++)
                        Blend(x, y, c, Mathf.Clamp01(r - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) + 0.5f));
            }
            public void Ring(float cx, float cy, float r, float width, Color c)
            {
                for (int y = (int)(cy - r - width); y <= cy + r + width; y++)
                    for (int x = (int)(cx - r - width); x <= cx + r + width; x++)
                    {
                        float d = Mathf.Abs(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - r);
                        Blend(x, y, c, Mathf.Clamp01(width * 0.5f - d + 0.5f));
                    }
            }
            public void Rect(int x0, int y0, int x1, int y1, Color c)
            {
                for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) Blend(x, y, c, 1);
            }
        }

        static float Noise(float x, float y, int oct = 4)
        {
            float v = 0, amp = 0.5f, f = 1;
            for (int i = 0; i < oct; i++) { v += Mathf.PerlinNoise(x * f + 13.1f * i, y * f + 7.7f * i) * amp; amp *= 0.5f; f *= 2; }
            return v;
        }

        static string SaveTex(Img img, string name, bool sprite = false, Vector4 border = default, bool repeat = false, bool mip = true, bool linear = false)
        {
            var tex = new Texture2D(img.W, img.H, TextureFormat.RGBA32, false);
            tex.SetPixels(img.P); tex.Apply();
            string path = $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (sprite) { ti.spriteImportMode = SpriteImportMode.Single; ti.spriteBorder = border; ti.mipmapEnabled = false; ti.alphaIsTransparency = true; }
            else ti.mipmapEnabled = mip;
            ti.sRGBTexture = !linear;
            ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
            return path;
        }

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");
        static Sprite Spr(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{TexDir}/{name}.png");

        static readonly Color Gold = new Color(0.91f, 0.72f, 0.29f);
        static readonly Color Bronze = new Color(0.72f, 0.53f, 0.04f);
        static readonly Color Clear = new Color(0, 0, 0, 0);

        static void GenerateTextures()
        {
            // ---------------- UI sprites
            {
                var img = new Img(128, 128, Clear);
                for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
                    {
                        float n = Noise(x * 0.05f, y * 0.05f, 3);
                        float v = 0.06f + n * 0.05f;
                        img.P[y * 128 + x] = new Color(v * 1.05f, v, v * 0.9f, 0.94f);
                    }
                for (int i = 0; i < 4; i++) { img.Line(2 + i, 2, 2 + i, 125, 1, Bronze); img.Line(125 - i, 2, 125 - i, 125, 1, Bronze); img.Line(2, 2 + i, 125, 2 + i, 1, Bronze); img.Line(2, 125 - i, 125, 125 - i, 1, Bronze); }
                img.Line(10, 10, 10, 117, 1.2f, new Color(Gold.r, Gold.g, Gold.b, 0.5f)); img.Line(117, 10, 117, 117, 1.2f, new Color(Gold.r, Gold.g, Gold.b, 0.5f));
                img.Line(10, 10, 117, 10, 1.2f, new Color(Gold.r, Gold.g, Gold.b, 0.5f)); img.Line(10, 117, 117, 117, 1.2f, new Color(Gold.r, Gold.g, Gold.b, 0.5f));
                foreach (var c in new[] { new Vector2(10, 10), new Vector2(117, 10), new Vector2(10, 117), new Vector2(117, 117) })
                    img.Polyline(new[] { c + new Vector2(0, 6), c + new Vector2(6, 0), c + new Vector2(0, -6), c + new Vector2(-6, 0) }, 2.5f, Gold, true);
                SaveTex(img, "ui_panel", true, new Vector4(24, 24, 24, 24));
            }
            {
                var img = new Img(128, 64, Clear);
                for (int y = 0; y < 64; y++) for (int x = 0; x < 128; x++)
                    {
                        float g = y / 63f;
                        var c = Color.Lerp(new Color(0.09f, 0.07f, 0.05f), new Color(0.24f, 0.17f, 0.08f), g);
                        float edge = Mathf.Min(Mathf.Min(x, 127 - x), Mathf.Min(y, 63 - y));
                        img.P[y * 128 + x] = edge < 1 ? Clear : new Color(c.r, c.g, c.b, 0.95f);
                    }
                for (int i = 0; i < 3; i++) { img.Line(1, 1 + i, 126, 1 + i, 1, Bronze); img.Line(1, 62 - i, 126, 62 - i, 1, Bronze); img.Line(1 + i, 1, 1 + i, 62, 1, Bronze); img.Line(126 - i, 1, 126 - i, 62, 1, Bronze); }
                img.Line(6, 8, 121, 8, 1, new Color(1, 0.85f, 0.5f, 0.25f));
                SaveTex(img, "ui_button", true, new Vector4(16, 16, 16, 16));
            }
            {
                var img = new Img(128, 64, Clear);
                for (int y = 0; y < 64; y++) for (int x = 0; x < 128; x++)
                    {
                        float edge = Mathf.Min(Mathf.Min(x, 127 - x), Mathf.Min(y, 63 - y));
                        float a = Mathf.Clamp01(1 - Mathf.Abs(edge - 4) / 6f) * 0.9f;
                        img.P[y * 128 + x] = new Color(1f, 0.6f, 0.2f, a);
                    }
                SaveTex(img, "ui_button_glow", true, new Vector4(16, 16, 16, 16));
            }
            {
                var img = new Img(64, 24, Clear);
                img.Rect(0, 0, 64, 24, new Color(0.05f, 0.04f, 0.03f, 0.9f));
                for (int i = 0; i < 2; i++) { img.Line(0, i + 0.5f, 64, i + 0.5f, 1, Bronze); img.Line(0, 23.5f - i, 64, 23.5f - i, 1, Bronze); img.Line(i + 0.5f, 0, i + 0.5f, 24, 1, Bronze); img.Line(63.5f - i, 0, 63.5f - i, 24, 1, Bronze); }
                SaveTex(img, "ui_bar", true, new Vector4(6, 6, 6, 6));
            }
            {
                var img = new Img(32, 32, Color.white);
                SaveTex(img, "ui_white", true, new Vector4(2, 2, 2, 2));
            }
            {
                var img = new Img(64, 64, Clear);
                img.Disc(32, 32, 26, Gold); img.Ring(32, 32, 26, 4, new Color(0.45f, 0.3f, 0.05f)); img.Disc(32, 32, 9, new Color(1f, 0.92f, 0.6f));
                SaveTex(img, "ui_knob", true);
            }
            {
                var img = new Img(256, 256, Clear);
                for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
                    {
                        float dx = (x - 127.5f) / 128f, dy = (y - 127.5f) / 128f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        img.P[y * 256 + x] = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (d - 0.45f) / 0.75f));
                    }
                SaveTex(img, "ui_vignette", true);
            }
            {
                var img = new Img(256, 8, Clear);
                for (int x = 0; x < 256; x++) for (int y = 0; y < 8; y++) img.P[y * 256 + x] = new Color(0, 0, 0, Mathf.Pow(1 - x / 255f, 1.4f));
                SaveTex(img, "ui_gradient", true);
            }
            {
                var img = new Img(64, 64, Clear);
                var c = Color.white;
                img.Ring(20, 44, 12, 7, c);
                img.Line(28, 36, 54, 10, 7, c);
                img.Line(46, 18, 54, 26, 6, c); img.Line(40, 24, 46, 30, 6, c);
                SaveTex(img, "ui_key", true);
            }
            {
                var img = new Img(512, 32, Clear);
                for (int x = 0; x < 512; x++)
                {
                    float a = Mathf.Clamp01(1 - Mathf.Abs(x - 256) / 256f);
                    img.Line(x, 16, x + 1, 16, 2.2f, new Color(Gold.r, Gold.g, Gold.b, a));
                }
                img.Polyline(new[] { new Vector2(256, 4), new Vector2(268, 16), new Vector2(256, 28), new Vector2(244, 16) }, 3, Gold, true);
                img.Disc(256, 16, 4, new Color(0f, 0.9f, 1f));
                img.Disc(228, 16, 3, Gold); img.Disc(284, 16, 3, Gold);
                SaveTex(img, "ui_divider", true);
            }
            {
                var img = new Img(128, 128, Clear);
                img.Ring(64, 64, 58, 8, Bronze); img.Ring(64, 64, 58, 3, Gold); img.Ring(64, 64, 50, 1.5f, new Color(Gold.r, Gold.g, Gold.b, 0.6f));
                SaveTex(img, "ui_ring", true);
            }
            {
                var img = new Img(128, 128, Clear);
                img.Disc(64, 64, 60, Color.white);
                SaveTex(img, "ui_circle", true);
            }
            {
                var img = new Img(64, 64, Clear);
                img.Polyline(new[] { new Vector2(14, 34), new Vector2(27, 20), new Vector2(52, 48) }, 7, Color.white);
                SaveTex(img, "ui_check", true);
            }
            // ---------------- particles
            {
                var img = new Img(64, 64, Clear);
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32)) / 32f;
                        float a = Mathf.Clamp01(1 - d); a = a * a;
                        img.P[y * 64 + x] = new Color(1, 1, 1, a);
                    }
                SaveTex(img, "particle_soft", false, default, false, true);
            }
            // ---------------- symbols
            for (int s = 0; s < 4; s++)
            {
                var img = new Img(256, 256, Clear);
                DrawSymbol(img, s, 128, 128, 100, 14, Gold);
                SaveTex(img, "symbol_" + s, false);
                var face = StoneTile(256, 256, new Color(0.55f, 0.47f, 0.36f), 0.12f, false);
                DrawSymbol(face, s, 128, 128, 92, 16, new Color(0.15f, 0.1f, 0.05f, 0.85f));
                DrawSymbol(face, s, 128, 128, 92, 9, Gold);
                SaveTex(face, "pillar_face_" + s, false);
            }
            // ---------------- mural (solution order 2,0,3,1 matches PuzzleManager default)
            {
                int[] order = { 2, 0, 3, 1 };
                var img = StoneTile(1024, 256, new Color(0.62f, 0.52f, 0.38f), 0.15f, false);
                for (int i = 0; i < 4; i++)
                {
                    float cx = 128 + i * 256;
                    img.Ring(cx, 128, 100, 6, new Color(0.3f, 0.2f, 0.08f, 0.8f));
                    DrawSymbol(img, order[i], cx, 128, 80, 18, new Color(0.12f, 0.08f, 0.04f, 0.9f));
                    DrawSymbol(img, order[i], cx, 128, 80, 10, new Color(0f, 0.9f, 1f));
                    // numerals (I..IV) as tally strokes under each symbol
                    for (int k = 0; k <= i; k++) img.Line(cx - (i * 9) + k * 18, 14, cx - (i * 9) + k * 18, 34, 6, Gold);
                }
                for (int x = 0; x < 1024; x++) { img.Line(x, 4, x + 1, 4, 6, Bronze); img.Line(x, 251, x + 1, 251, 6, Bronze); }
                SaveTex(img, "mural", false);
                var em = new Img(1024, 256, Color.black);
                for (int i = 0; i < 4; i++) DrawSymbol(em, order[i], 128 + i * 256, 128, 80, 10, new Color(0f, 0.9f, 1f));
                SaveTex(em, "mural_emission", false);
            }
            // ---------------- materials textures
            SaveTex(GrassTex(512), "grass", false, default, true);
            SaveTex(StoneTile(256, 256, new Color(0.42f, 0.4f, 0.36f), 0.2f, true), "stone_cracked", false, default, true);
            SaveTex(StoneTile(256, 256, new Color(0.45f, 0.43f, 0.39f), 0.12f, false), "stone_plain", false, default, true);
            SaveTex(StoneTile(256, 256, new Color(0.7f, 0.6f, 0.44f), 0.15f, false), "sandstone", false, default, true);
            SaveTex(Harlequin(256), "harlequin", false, default, true);
            SaveTex(MaskFace(256), "mask_face", false);
            SaveTex(ClothNoise(128), "cloth", false, default, true);
            {
                // safe glyph for trap plates
                var img = StoneTile(128, 128, new Color(0.4f, 0.38f, 0.34f), 0.1f, false);
                img.Ring(64, 64, 40, 5, new Color(0f, 0.9f, 1f));
                img.Polyline(new[] { new Vector2(64, 34), new Vector2(90, 64), new Vector2(64, 94), new Vector2(38, 64) }, 4, new Color(0f, 0.9f, 1f), true);
                SaveTex(img, "plate_safe", false);
                var img2 = StoneTile(128, 128, new Color(0.4f, 0.38f, 0.34f), 0.1f, false);
                img2.Ring(64, 64, 40, 4, new Color(0.25f, 0.2f, 0.15f));
                SaveTex(img2, "plate_trap", false);
            }
        }

        static void DrawSymbol(Img img, int s, float cx, float cy, float r, float w, Color c)
        {
            switch (s)
            {
                case 0: // spiral
                    {
                        var pts = new List<Vector2>();
                        for (float t = 0; t < Mathf.PI * 5.2f; t += 0.08f)
                        {
                            float rr = r * 0.08f + r * 0.92f * t / (Mathf.PI * 5.2f);
                            pts.Add(new Vector2(cx + Mathf.Cos(t) * rr, cy + Mathf.Sin(t) * rr));
                        }
                        img.Polyline(pts, w, c);
                        break;
                    }
                case 1: // eye in triangle
                    {
                        var a = new Vector2(cx, cy + r); var b = new Vector2(cx - r * 0.95f, cy - r * 0.7f); var d = new Vector2(cx + r * 0.95f, cy - r * 0.7f);
                        img.Polyline(new[] { a, b, d }, w, c, true);
                        var up = new List<Vector2>(); var dn = new List<Vector2>();
                        for (float t = 0; t <= 1.001f; t += 0.05f)
                        {
                            float x = cx + (t - 0.5f) * r * 1.0f; float h = Mathf.Sin(t * Mathf.PI) * r * 0.28f;
                            up.Add(new Vector2(x, cy - r * 0.12f + h)); dn.Add(new Vector2(x, cy - r * 0.12f - h));
                        }
                        img.Polyline(up, w * 0.7f, c); img.Polyline(dn, w * 0.7f, c);
                        img.Disc(cx, cy - r * 0.12f, r * 0.12f, c);
                        break;
                    }
                case 2: // sun
                    {
                        img.Ring(cx, cy, r * 0.38f, w, c);
                        img.Disc(cx, cy, r * 0.16f, c);
                        for (int k = 0; k < 12; k++)
                        {
                            float a = k * Mathf.PI / 6f;
                            float r0 = r * 0.55f, r1 = (k % 2 == 0) ? r : r * 0.8f;
                            img.Line(cx + Mathf.Cos(a) * r0, cy + Mathf.Sin(a) * r0, cx + Mathf.Cos(a) * r1, cy + Mathf.Sin(a) * r1, w * 0.8f, c);
                        }
                        break;
                    }
                default: // square maze
                    {
                        float o = r * 0.9f, m = r * 0.55f;
                        img.Polyline(new[] { new Vector2(cx - o, cy - o), new Vector2(cx + o, cy - o), new Vector2(cx + o, cy + o), new Vector2(cx - o * 0.3f, cy + o) }, w, c);
                        img.Line(cx - o, cy - o, cx - o, cy + o * 0.4f, w, c);
                        img.Polyline(new[] { new Vector2(cx - m, cy + m), new Vector2(cx - m, cy - m), new Vector2(cx + m, cy - m), new Vector2(cx + m, cy + m * 0.2f) }, w, c);
                        img.Line(cx + m * 0.1f, cy + m, cx + m, cy + m, w, c);
                        img.Disc(cx, cy, r * 0.17f, c);
                        break;
                    }
            }
        }

        static Img StoneTile(int w, int h, Color baseC, float var, bool cracks)
        {
            var img = new Img(w, h, baseC);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float n = Noise(x * 0.04f, y * 0.04f, 5) - 0.5f;
                    float m = Mathf.PerlinNoise(x * 0.15f + 50, y * 0.15f) * 0.06f;
                    var c = baseC * (1 + n * var * 3 + m);
                    c.a = 1; img.P[y * w + x] = c;
                }
            if (cracks)
            {
                var r = new System.Random(7);
                for (int k = 0; k < 7; k++)
                {
                    float x = r.Next(w), y = r.Next(h), ang = (float)r.NextDouble() * 6.28f;
                    for (int s = 0; s < 14; s++)
                    {
                        float nx = x + Mathf.Cos(ang) * 14, ny = y + Mathf.Sin(ang) * 14;
                        img.Line(x, y, nx, ny, 2.5f, new Color(0.08f, 0.07f, 0.06f, 0.9f));
                        x = nx; y = ny; ang += ((float)r.NextDouble() - 0.5f) * 1.4f;
                    }
                }
            }
            return img;
        }

        static Img GrassTex(int n)
        {
            var img = new Img(n, n, Color.black);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    // tileable: sample noise on a torus
                    float u = x / (float)n * Mathf.PI * 2, v = y / (float)n * Mathf.PI * 2;
                    float nx = Mathf.Cos(u) * 2 + 10, ny = Mathf.Sin(u) * 2 + 10, nz = Mathf.Cos(v) * 2 + 20, nw = Mathf.Sin(v) * 2 + 20;
                    float a = Mathf.PerlinNoise(nx * 1.3f + nz, ny * 1.3f + nw);
                    float b = Mathf.PerlinNoise(nx * 6f + nz * 3, ny * 6f + nw * 3);
                    float dirt = Mathf.SmoothStep(0.55f, 0.75f, a);
                    var grass = Color.Lerp(new Color(0.12f, 0.2f, 0.07f), new Color(0.24f, 0.33f, 0.12f), b);
                    var mud = Color.Lerp(new Color(0.22f, 0.16f, 0.1f), new Color(0.3f, 0.24f, 0.16f), b);
                    var c = Color.Lerp(grass, mud, dirt); c.a = 1;
                    img.P[y * n + x] = c;
                }
            return img;
        }

        static Img Harlequin(int n)
        {
            var img = new Img(n, n, Color.black);
            var crimson = new Color(0.62f, 0.02f, 0.1f); var black = new Color(0.05f, 0.04f, 0.05f);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 4f, v = (y + 0.5f) / n * 4f;
                    float a = u + v, b = u - v;
                    bool on = ((Mathf.FloorToInt(a) + Mathf.FloorToInt(b)) & 1) == 0;
                    float ea = Mathf.Abs(a - Mathf.Round(a)), eb = Mathf.Abs(b - Mathf.Round(b));
                    float line = Mathf.Clamp01(1 - Mathf.Min(ea, eb) / 0.04f);
                    var c = on ? crimson : black;
                    c = Color.Lerp(c, Gold, line * 0.9f);
                    float n2 = Mathf.PerlinNoise(x * 0.1f, y * 0.1f) * 0.15f;
                    c *= 0.9f + n2; c.a = 1;
                    img.P[y * n + x] = c;
                }
            return img;
        }

        static Img MaskFace(int n)
        {
            var img = new Img(n, n, Clear);
            float cx = n / 2f, cy = n / 2f;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = (x - cx) / (n * 0.42f), dy = (y - cy) / (n * 0.48f);
                    float d = dx * dx + dy * dy;
                    if (d < 1) { float sh = 0.85f + 0.15f * (1 - d); img.P[y * n + x] = new Color(0.93f * sh, 0.9f * sh, 0.86f * sh, 1); }
                }
            var crimson = new Color(0.8f, 0.02f, 0.12f);
            // diamond eyes
            foreach (var ex in new[] { -0.17f, 0.17f })
            {
                float ex0 = cx + ex * n, ey0 = cy + 0.08f * n;
                img.Polyline(new[] { new Vector2(ex0, ey0 + 34), new Vector2(ex0 + 17, ey0), new Vector2(ex0, ey0 - 34), new Vector2(ex0 - 17, ey0) }, 5, crimson, true);
                img.Disc(ex0, ey0 + 2, 8, Color.black);
                img.Disc(ex0, ey0 + 2, 3, new Color(1f, 0.3f, 0.3f));
            }
            // wide grin
            var grin = new List<Vector2>();
            for (float t = 0; t <= 1.001f; t += 0.04f) grin.Add(new Vector2(cx + (t - 0.5f) * n * 0.55f, cy - 0.2f * n - Mathf.Sin(t * Mathf.PI) * n * 0.1f + (Mathf.Abs(t - 0.5f) > 0.45f ? 6 : 0)));
            img.Polyline(grin, 7, Color.black);
            for (int k = 1; k < 8; k++)
            {
                var p = grin[k * 3];
                img.Line(p.x, p.y - 7, p.x, p.y + 7, 2, Color.black);
            }
            // gold brow markings
            img.Line(cx - 0.3f * n, cy + 0.26f * n, cx - 0.06f * n, cy + 0.2f * n, 5, Gold);
            img.Line(cx + 0.3f * n, cy + 0.26f * n, cx + 0.06f * n, cy + 0.2f * n, 5, Gold);
            img.Polyline(new[] { new Vector2(cx, cy + 0.36f * n), new Vector2(cx + 10, cy + 0.3f * n), new Vector2(cx, cy + 0.24f * n), new Vector2(cx - 10, cy + 0.3f * n) }, 3, Gold, true);
            return img;
        }

        static Img ClothNoise(int n)
        {
            var img = new Img(n, n, Color.white);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float weave = (Mathf.Sin(x * 1.6f) * Mathf.Sin(y * 1.6f)) * 0.04f;
                    float v = 0.88f + weave + (Mathf.PerlinNoise(x * 0.12f, y * 0.12f) - 0.5f) * 0.18f;
                    img.P[y * n + x] = new Color(v, v, v, 1);
                }
            return img;
        }

        // ======================================================================= meshes
        static Mesh coneMesh, octaMesh, torusMesh, wedgeMesh;

        static void GenerateMeshes()
        {
            coneMesh = SaveMesh(BuildCone(10, 0.5f, 1f), "Cone");
            octaMesh = SaveMesh(BuildOcta(), "Octahedron");
            torusMesh = SaveMesh(BuildTorus(32, 8, 0.5f, 0.06f), "Torus");
        }

        static Mesh SaveMesh(Mesh m, string name)
        {
            string path = $"{MeshDir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { existing.Clear(); EditorUtility.CopySerialized(m, existing); AssetDatabase.SaveAssets(); return existing; }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Flat-shaded cone, base at y=0 (radius r), tip at y=h.</summary>
        static Mesh BuildCone(int seg, float r, float h)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                var p0 = new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r); var p1 = new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                int b = v.Count; v.Add(p0); v.Add(new Vector3(0, h, 0)); v.Add(p1); t.Add(b); t.Add(b + 1); t.Add(b + 2);
                b = v.Count; v.Add(p0); v.Add(p1); v.Add(Vector3.zero); t.Add(b); t.Add(b + 1); t.Add(b + 2);
            }
            var m = new Mesh { name = "Cone" };
            m.SetVertices(v); m.SetTriangles(t, 0);
            var uv = v.Select(p => new Vector2(p.x + 0.5f, p.y)).ToList(); m.SetUVs(0, uv);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh BuildOcta()
        {
            Vector3[] p = { Vector3.up, Vector3.forward, Vector3.right, Vector3.back, Vector3.left, Vector3.down };
            int[][] f = { new[] { 0, 1, 2 }, new[] { 0, 2, 3 }, new[] { 0, 3, 4 }, new[] { 0, 4, 1 }, new[] { 5, 2, 1 }, new[] { 5, 3, 2 }, new[] { 5, 4, 3 }, new[] { 5, 1, 4 } };
            var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            foreach (var tri in f)
            {
                // clockwise winding seen from outside (Unity front faces)
                var a = p[tri[0]] * 0.5f; var b = p[tri[1]] * 0.5f; var c = p[tri[2]] * 0.5f;
                var n = Vector3.Cross(b - a, c - a);
                int i = v.Count;
                if (Vector3.Dot(n, a + b + c) > 0) { v.Add(a); v.Add(c); v.Add(b); } else { v.Add(a); v.Add(b); v.Add(c); }
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                uv.Add(new Vector2(0.5f, 1)); uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0));
            }
            var m = new Mesh { name = "Octahedron" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.SetUVs(0, uv);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh BuildTorus(int seg, int side, float R, float r)
        {
            var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                var c = new Vector3(Mathf.Cos(a) * R, 0, Mathf.Sin(a) * R);
                for (int j = 0; j <= side; j++)
                {
                    float b = j * Mathf.PI * 2 / side;
                    var n = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
                    v.Add(c + n * r); uv.Add(new Vector2(i / (float)seg, j / (float)side));
                }
            }
            for (int i = 0; i < seg; i++) for (int j = 0; j < side; j++)
                {
                    int a = i * (side + 1) + j, b = a + side + 1;
                    t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
            var m = new Mesh { name = "Torus" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.SetUVs(0, uv);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ======================================================================= materials
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        static Material Mat(string name, Color color, float smooth = 0.25f, float metal = 0f, Texture2D tex = null, Color? emission = null,
                            Texture2D emissionTex = null, Vector2? tiling = null, Texture2D normal = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = m == null;
            if (create) m = new Material(Lit);
            m.shader = Lit;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_BumpMap", normal);
            if (normal) m.EnableKeyword("_NORMALMAP");
            if (tiling.HasValue) m.SetTextureScale("_BaseMap", tiling.Value);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.SetTexture("_EmissionMap", emissionTex);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                // allow hit-flash / lamps via property blocks
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            if (create) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }

        static Material TransparentMat(string name, Color color, bool additive, Texture2D tex = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = m == null;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (create) m = new Material(sh);
            m.shader = sh;
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", additive ? 2 : 0);
            m.SetFloat("_SrcBlend", (float)(additive ? BlendMode.SrcAlpha : BlendMode.SrcAlpha));
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0);
            m.SetFloat("_Cull", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_BLENDMODE_ADD"); else m.DisableKeyword("_BLENDMODE_ADD");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            if (create) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }

        static Material CutoutMat(string name, Texture2D tex, Color emission)
        {
            var m = Mat(name, Color.white, 0.5f, 0f, tex, emission, tex);
            m.SetFloat("_AlphaClip", 1);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            return m;
        }

        static Material M(string name) => mats.TryGetValue(name, out var m) ? m : AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{name}.mat");

        /// <summary>A material from one of the third-party prefabs (keeps the pack's real textures).</summary>
        static Material PackMat(string prefabPath, int index = 0)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (go == null) return null;
            var r = go.GetComponentsInChildren<Renderer>(true).FirstOrDefault();
            if (r == null || r.sharedMaterials.Length == 0) return null;
            return r.sharedMaterials[Mathf.Min(index, r.sharedMaterials.Length - 1)];
        }

        static void GenerateMaterials()
        {
            var cloth = Tex("cloth");
            // explorer
            Mat("Skin", new Color(0.8f, 0.58f, 0.44f), 0.35f);
            Mat("Hair", new Color(0.24f, 0.14f, 0.07f), 0.3f, 0, cloth);
            Mat("Shirt", new Color(0.72f, 0.64f, 0.46f), 0.15f, 0, cloth, null, null, new Vector2(3, 3));
            Mat("Vest", new Color(0.36f, 0.21f, 0.11f), 0.45f, 0, cloth);
            Mat("Scarf", new Color(0.82f, 0.62f, 0.24f), 0.1f, 0, cloth, null, null, new Vector2(2, 2));
            Mat("Pants", new Color(0.44f, 0.38f, 0.26f), 0.15f, 0, cloth, null, null, new Vector2(3, 3));
            Mat("Boots", new Color(0.26f, 0.16f, 0.09f), 0.5f);
            Mat("Gloves", new Color(0.32f, 0.2f, 0.11f), 0.45f);
            Mat("Belt", new Color(0.18f, 0.11f, 0.06f), 0.55f);
            Mat("Eye", new Color(0.05f, 0.04f, 0.03f), 0.8f);
            // metals & glows
            Mat("GoldMetal", new Color(0.85f, 0.62f, 0.2f), 0.75f, 1f);
            Mat("BronzeMetal", new Color(0.55f, 0.38f, 0.12f), 0.6f, 1f);
            Mat("DarkIron", new Color(0.12f, 0.11f, 0.1f), 0.55f, 0.9f);
            Mat("Wood", new Color(0.3f, 0.19f, 0.1f), 0.2f, 0, cloth);
            Mat("CyanCrystal", new Color(0.3f, 0.95f, 1f), 0.95f, 0f, null, new Color(0f, 2.2f, 2.6f));
            Mat("WhiteCore", new Color(1, 1, 1), 0.9f, 0f, null, new Color(3f, 4f, 4f));
            Mat("CrimsonGlow", new Color(0.9f, 0.05f, 0.15f), 0.8f, 0f, null, new Color(4f, 0.1f, 0.3f));
            Mat("AmberGlow", new Color(1f, 0.55f, 0.15f), 0.8f, 0f, null, new Color(4f, 1.6f, 0.3f));
            Mat("GreenGlow", new Color(0.4f, 1f, 0.5f), 0.9f, 0f, null, new Color(0.6f, 3f, 0.9f));
            Mat("LampStone", new Color(0.3f, 0.28f, 0.25f), 0.6f, 0f, null, new Color(1f, 0.5f, 0.15f));
            Mat("Orb", Color.white, 0.9f, 0f, null, Color.white * 3f);
            // guardian
            Mat("Harlequin", Color.white, 0.35f, 0.1f, Tex("harlequin"), null, null, new Vector2(2, 2));
            Mat("BlackCloth", new Color(0.05f, 0.04f, 0.06f), 0.25f, 0, cloth);
            Mat("CrimsonCloth", new Color(0.55f, 0.02f, 0.1f), 0.3f, 0, cloth);
            Mat("Porcelain", new Color(0.92f, 0.9f, 0.86f), 0.75f);
            CutoutMat("MaskFace", Tex("mask_face"), new Color(0.06f, 0.06f, 0.06f));
            // environment
            Mat("Grass", Color.white, 0.1f, 0f, Tex("grass"), null, null, new Vector2(18, 18));
            Mat("StoneCracked", new Color(0.95f, 0.92f, 0.88f), 0.15f, 0f, Tex("stone_cracked"));
            Mat("StonePlain", Color.white, 0.2f, 0f, Tex("stone_plain"), null, null, new Vector2(2, 2));
            Mat("Sandstone", Color.white, 0.2f, 0f, Tex("sandstone"), null, null, new Vector2(2, 2));
            Mat("SentinelStone", new Color(0.62f, 0.58f, 0.5f), 0.15f, 0f, Tex("stone_plain"));
            Mat("PlateSafe", Color.white, 0.3f, 0f, Tex("plate_safe"), new Color(0f, 0.5f, 0.6f), Tex("plate_safe"));
            Mat("PlateTrap", Color.white, 0.3f, 0f, Tex("plate_trap"));
            Mat("Mural", Color.white, 0.25f, 0f, Tex("mural"), new Color(0f, 1.2f, 1.4f), Tex("mural_emission"));
            for (int s = 0; s < 4; s++) Mat("PillarFace" + s, Color.white, 0.3f, 0f, Tex("pillar_face_" + s), new Color(0.6f, 0.45f, 0.15f), Tex("symbol_" + s));
            Mat("Void", Color.black, 0f);
            Mat("KeyGold", new Color(1f, 0.78f, 0.38f), 0.7f, 1f, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Rust Key/Textures/rust_key_Albedo.png"),
                new Color(0.35f, 0.22f, 0.05f), null, null, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Rust Key/Textures/rust_key_Normal.png"));
            // transparent / additive
            TransparentMat("Telegraph", new Color(1f, 0.05f, 0.15f, 0.45f), true);
            TransparentMat("GodRay", new Color(0.2f, 0.9f, 1f, 0.12f), true);
            TransparentMat("Fog", new Color(0.6f, 0.65f, 0.6f, 0.08f), false, Tex("particle_soft"));
            var glow = TransparentMat("ParticleGlowSrc", Color.white, true, Tex("particle_soft"));
            // Resources copy for runtime VFX
            string resPath = Root + "/Resources/Materials/ParticleGlow.mat";
            var res = AssetDatabase.LoadAssetAtPath<Material>(resPath);
            if (res == null) { res = new Material(glow); AssetDatabase.CreateAsset(res, resPath); }
            else { res.CopyPropertiesFromMaterial(glow); res.shader = glow.shader; EditorUtility.SetDirty(res); }
            mats["ParticleGlow"] = res;
            AssetDatabase.SaveAssets();
        }

        // ======================================================================= audio
        static void GenerateAudio(bool force)
        {
            var lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(Root + "/Resources/AudioLibrary.asset");
            if (lib == null) { lib = ScriptableObject.CreateInstance<AudioLibrary>(); AssetDatabase.CreateAsset(lib, Root + "/Resources/AudioLibrary.asset"); }
            lib.clips.Clear();
            foreach (var id in ProceduralAudio.MusicIds.Concat(ProceduralAudio.SfxIds))
            {
                bool music = ProceduralAudio.IsMusic(id);
                string path = $"{AudioDir}/{(music ? "Music" : "SFX")}/{(music ? "Music_" : "SFX_")}{id}.wav";
                if (force || !File.Exists(path))
                {
                    var data = ProceduralAudio.Render(id, out int rate, out int ch);
                    WriteWav(path, data, rate, ch);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    var ai = (AudioImporter)AssetImporter.GetAtPath(path);
                    var s = ai.defaultSampleSettings;
                    s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = music ? 0.6f : 0.8f;
                    ai.defaultSampleSettings = s;
                    ai.SaveAndReimport();
                }
                lib.clips.Add(new AudioLibrary.Entry { id = id, clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path) });
            }
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
        }

        static void WriteWav(string path, float[] data, int rate, int channels)
        {
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int bytes = data.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E' });
                w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)channels);
                w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                foreach (var f in data) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(f * 32767f), -32768, 32767));
            }
        }

        // ======================================================================= scene helpers
        static Scene NewScene(string name)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = name;
            return scene;
        }

        static void SaveScene(Scene scene, string name)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, $"{SceneDir}/{name}.unity");
        }

        static GameObject Group(string name, Transform parent = null)
        {
            var g = new GameObject(name);
            if (parent) g.transform.SetParent(parent, false);
            return g;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Vector3 euler = default, bool keepCollider = false)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localEulerAngles = euler;
            g.transform.localScale = localScale;
            if (mat) g.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        static GameObject MeshObj(Mesh mesh, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Vector3 euler = default)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos; g.transform.localEulerAngles = euler; g.transform.localScale = localScale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        /// <summary>Invisible static collider (all walls/floors use these, so collision always matches the layout).</summary>
        static GameObject Solid(Transform parent, Vector3 center, Vector3 size, string name = "Collider", int layer = LayerDefault)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = center;
            g.AddComponent<BoxCollider>().size = size;
            g.layer = layer;
            g.isStatic = true;
            return g;
        }

        /// <summary>Visible cube with a collider.</summary>
        static GameObject Block(Transform parent, Vector3 center, Vector3 size, Material mat, string name = "Block", Vector3 euler = default)
        {
            var g = Prim(PrimitiveType.Cube, name, parent, Vector3.zero, size, mat, euler, true);
            g.transform.position = center;
            g.isStatic = true;
            return g;
        }

        static GameObject TriggerBox(string name, Transform parent, Vector3 center, Vector3 size)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = center;
            var b = g.AddComponent<BoxCollider>(); b.size = size; b.isTrigger = true;
            g.layer = LayerPlayer; // ignored by the camera probe and the NavMesh bake
            return g;
        }

        static Bounds WorldBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        public enum Anchor { Bottom, Center, Top }

        /// <summary>
        /// Instantiates a pack prefab, rotates it, optionally scales it to fit a world size, and positions it so its
        /// renderer bounds' bottom-centre (or centre) sits at 'pos'. Pack colliders are removed unless kept.
        /// </summary>
        static GameObject Place(string prefabPath, Transform parent, Vector3 pos, float yaw = 0, float scale = 1f, Anchor anchor = Anchor.Bottom,
                                Vector3? fit = null, bool keepColliders = false, bool uniformFit = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) { Debug.LogWarning("[TempleBuilder] Missing prefab " + prefabPath); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0) * go.transform.rotation;
            go.transform.localScale *= scale;
            if (fit.HasValue)
            {
                var b = WorldBounds(go);
                var f = fit.Value;
                var k = new Vector3(f.x > 0 ? f.x / Mathf.Max(0.001f, b.size.x) : 1, f.y > 0 ? f.y / Mathf.Max(0.001f, b.size.y) : 1, f.z > 0 ? f.z / Mathf.Max(0.001f, b.size.z) : 1);
                if (uniformFit) { float u = Mathf.Min(f.x > 0 ? k.x : 999, f.y > 0 ? k.y : 999, f.z > 0 ? k.z : 999); k = Vector3.one * u; }
                // convert world-axis factors into local axes (yaw is a multiple of 90 for fitted pieces)
                bool swap = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.7f;
                var local = swap ? new Vector3(k.z, k.y, k.x) : k;
                go.transform.localScale = Vector3.Scale(go.transform.localScale, local);
            }
            var bb = WorldBounds(go);
            Vector3 refPt = anchor == Anchor.Bottom ? new Vector3(bb.center.x, bb.min.y, bb.center.z) : anchor == Anchor.Top ? new Vector3(bb.center.x, bb.max.y, bb.center.z) : bb.center;
            go.transform.position += pos - refPt;
            if (!keepColliders) foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
            return go;
        }

        static Light PointLight(Transform parent, Vector3 pos, Color color, float intensity, float range, bool shadows = false, bool flicker = false, string name = "Light")
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var l = g.AddComponent<Light>();
            l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (flicker) { var f = g.AddComponent<TorchFlicker>(); f.baseIntensity = intensity; }
            return l;
        }

        static Light SpotLight(Transform parent, Vector3 pos, Vector3 target, Color color, float intensity, float range, float angle, bool shadows = false)
        {
            var g = new GameObject("Spot");
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.transform.rotation = Quaternion.LookRotation(target - pos);
            var l = g.AddComponent<Light>();
            l.type = LightType.Spot; l.color = color; l.intensity = intensity; l.range = range; l.spotAngle = angle; l.innerSpotAngle = angle * 0.5f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        static ParticleSystem Particles(string name, Transform parent, Vector3 localPos, Color c0, Color c1, float rate, float life, float speed,
                                        float size, ParticleSystemShapeType shape, Vector3 shapeScale, float gravity = 0, bool world = true, float noise = 0)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            var ps = g.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
            main.gravityModifier = gravity;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = 600;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = shape; sh.scale = shapeScale; sh.radius = 0.5f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = gr;
            if (noise > 0) { var n = ps.noise; n.enabled = true; n.strength = noise; n.frequency = 0.4f; }
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = M("ParticleGlow");
            r.renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        static ParticleSystem Fire(Transform parent, Vector3 localPos, float scale)
        {
            var ps = Particles("Flame", parent, localPos, new Color(1f, 0.55f, 0.12f), new Color(1f, 0.82f, 0.3f), 28 * scale, 0.7f, 1.2f * scale, 0.45f * scale,
                ParticleSystemShapeType.Cone, Vector3.one * 0.2f * scale, -0.15f, true);
            var sh = ps.shape; sh.angle = 12; sh.radius = 0.08f * scale;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.1f));
            ps.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var sparks = Particles("Sparks", parent, localPos + Vector3.up * 0.2f, new Color(1f, 0.6f, 0.2f), new Color(1f, 0.9f, 0.5f), 4 * scale, 1.4f, 1.5f * scale, 0.05f,
                ParticleSystemShapeType.Cone, Vector3.one * 0.2f, -0.2f, true, 0.6f);
            sparks.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            return ps;
        }

        /// <summary>Wall torch: iron bracket, wooden handle, flame particles and a flickering amber light.</summary>
        static GameObject Torch(Transform parent, Vector3 wallPoint, Vector3 outward, bool shadows = false, float intensity = 5f)
        {
            var g = Group("Torch", parent);
            g.transform.position = wallPoint;
            g.transform.rotation = Quaternion.LookRotation(outward);
            Prim(PrimitiveType.Cube, "Bracket", g.transform, new Vector3(0, 0, 0.08f), new Vector3(0.18f, 0.3f, 0.16f), M("DarkIron"));
            Prim(PrimitiveType.Cylinder, "Handle", g.transform, new Vector3(0, 0.22f, 0.28f), new Vector3(0.08f, 0.3f, 0.08f), M("Wood"), new Vector3(25, 0, 0));
            Prim(PrimitiveType.Cylinder, "Cup", g.transform, new Vector3(0, 0.5f, 0.42f), new Vector3(0.2f, 0.08f, 0.2f), M("DarkIron"));
            Fire(g.transform, new Vector3(0, 0.58f, 0.42f), 1f);
            PointLight(g.transform, g.transform.TransformPoint(new Vector3(0, 0.8f, 0.7f)), new Color(1f, 0.55f, 0.22f), intensity, 13f, shadows, true);
            return g;
        }

        /// <summary>Brazier: Egypt pack fire bowl on a stone plinth with a large fire.</summary>
        static GameObject Brazier(Transform parent, Vector3 pos, Color? lightColor = null, float plinth = 1.1f, float intensity = 4f)
        {
            var g = Group("Brazier", parent);
            g.transform.position = pos;
            Block(g.transform, pos + Vector3.up * plinth * 0.5f, new Vector3(0.9f, plinth, 0.9f), M("Sandstone"), "Plinth");
            Prim(PrimitiveType.Cube, "Trim", g.transform, new Vector3(0, plinth - 0.05f, 0), new Vector3(1.0f, 0.1f, 1.0f), M("GoldMetal"));
            var bowl = Place(EG + "Props/CGM_ENV_PRP_fire_bowl1.prefab", g.transform, pos + Vector3.up * plinth, 0, 1f, Anchor.Bottom, new Vector3(0, 1.1f, 0), false, true);
            float top = bowl ? WorldBounds(bowl).max.y - pos.y : plinth + 1f;
            var c = lightColor ?? new Color(1f, 0.55f, 0.2f);
            var f = Fire(g.transform, new Vector3(0, top - 0.1f, 0), 1.6f);
            if (lightColor.HasValue) { var main = f.main; main.startColor = new ParticleSystem.MinMaxGradient(c, Color.Lerp(c, Color.white, 0.4f)); }
            PointLight(g.transform, pos + Vector3.up * (top + 0.6f), c, intensity, 14f, false, true);
            return g;
        }

        static ParticleSystem Dust(Transform parent, Vector3 center, Vector3 size, Color color, float rate = 25)
        {
            var ps = Particles("DustMotes", parent, center, color, new Color(color.r, color.g, color.b, color.a * 0.5f), rate, 9f, 0.15f, 0.06f,
                ParticleSystemShapeType.Box, size, -0.005f, true, 0.25f);
            ps.transform.position = center;
            return ps;
        }

        static void SetupLighting(Color ambientSky, Color ambientEq, Color ambientGround, Color fogColor, float fogDensity, Material skybox = null)
        {
            var sl = new GameObject("SceneLighting").AddComponent<SceneLighting>();
            sl.sky = ambientSky; sl.equator = ambientEq; sl.ground = ambientGround; sl.intensity = 1f;
            sl.Apply();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEq;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.skybox = skybox;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = skybox ? 0.6f : 0.25f;
            var ls = new LightingSettings { bakedGI = false, realtimeGI = false, autoGenerate = false };
            Lightmapping.lightingSettings = ls;
        }

        static Light Sun(Color color, float intensity, Vector3 euler, bool shadows = true)
        {
            var g = new GameObject("Directional Light");
            g.transform.rotation = Quaternion.Euler(euler);
            var l = g.AddComponent<Light>();
            l.type = LightType.Directional; l.color = color; l.intensity = intensity;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowStrength = 0.85f;
            RenderSettings.sun = l;
            return l;
        }

        static Material SkyboxMat(string name, Color sky, Color ground, float exposure, float atmos)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Skybox/Procedural");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_SkyTint", sky); m.SetColor("_GroundColor", ground);
            m.SetFloat("_Exposure", exposure); m.SetFloat("_AtmosphereThickness", atmos); m.SetFloat("_SunSize", 0.03f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void PostVolume(string name, float bloom, float exposure, float contrast, float saturation, Color tint, float vignette)
        {
            string path = $"{Gen}/Profiles/{name}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
            foreach (var c in profile.components.ToArray()) { profile.Remove(c.GetType()); Object.DestroyImmediate(c, true); }

            var b = profile.Add<Bloom>(true); b.threshold.Override(0.95f); b.intensity.Override(bloom); b.scatter.Override(0.7f);
            var t = profile.Add<Tonemapping>(true); t.mode.Override(TonemappingMode.ACES);
            var ca = profile.Add<ColorAdjustments>(true); ca.postExposure.Override(exposure); ca.contrast.Override(contrast); ca.saturation.Override(saturation); ca.colorFilter.Override(tint);
            var v = profile.Add<Vignette>(true); v.intensity.Override(vignette); v.smoothness.Override(0.45f);
            var lgg = profile.Add<LiftGammaGain>(true); lgg.lift.Override(new Vector4(1f, 0.98f, 0.95f, 0.0f));
            foreach (var c in profile.components) { AssetDatabase.AddObjectToAsset(c, profile); c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var g = new GameObject("Post Processing");
            var vol = g.AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile;
        }

        static Camera MakeCamera(Vector3 pos, Quaternion rot, Color bg, bool skybox)
        {
            var g = new GameObject("Main Camera");
            g.tag = "MainCamera";
            g.transform.SetPositionAndRotation(pos, rot);
            var cam = g.AddComponent<Camera>();
            cam.fieldOfView = 60; cam.nearClipPlane = 0.08f; cam.farClipPlane = 300f;
            cam.clearFlags = skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            g.AddComponent<AudioListener>();
            var data = g.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            return cam;
        }

        static void BakeNavMesh(GameObject root, string sceneName)
        {
            var surf = root.AddComponent<NavMeshSurface>();
            surf.collectObjects = CollectObjects.All;
            surf.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surf.layerMask = ~((1 << LayerNoNav) | (1 << LayerPlayer) | (1 << LayerEnemy));
            surf.agentTypeID = 0;
            surf.BuildNavMesh();
            string path = $"{NavDir}/{sceneName}_NavMesh.asset";
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surf.navMeshData, path);
            surf.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            surf.AddData();
        }

        static void SetLayerRecursive(GameObject g, int layer)
        {
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
