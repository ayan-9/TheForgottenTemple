using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

namespace ForgottenTemple
{
    /// <summary>
    /// Records the cinematic game trailer with real in-game graphics. Only active with "-trailer".
    /// Every shot is scheduled on the music's timeline (video time = captured frames / 30), so cuts and titles
    /// land on the beats. Frames are piped to ffmpeg; the music is muxed in afterwards.
    /// Args: -trailer -ffmpeg "ffmpeg.exe" -music "music.wav" -out "folder"
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public class TrailerDirector : MonoBehaviour
    {
        const int Fps = 30;
        const float Length = 80.4f;
        string outDir, ffmpeg, music;
        Process encoder; Stream encoderIn;
        Texture2D frameTex; byte[] frameBytes;
        int framesWritten;
        bool recording;
        StreamWriter log;

        float T => framesWritten / (float)Fps;

        // ------------------------------------------------------------ camera shot state
        Func<float, Vector3> shotPos, shotLook;
        Func<float, float> shotFov;
        float shotStart, shotEnd, shotHandheld;
        bool shotEaseIn = true;

        // ------------------------------------------------------------ overlay
        Image black, flash, barTop, barBottom, titleLine;
        CanvasGroup cardGroup, titleGroup, subGroup, footGroup;
        Text cardSmall, cardMain, title, subtitle, footer;
        RectTransform cardRect, titleRect;
        float blackTarget, blackSpeed = 99f, flashAmount;
        Volume grade;
        Light fill;
        bool fillOn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Environment.GetCommandLineArgs().Contains("-trailer")) return;
            var go = new GameObject("[Trailer]");
            DontDestroyOnLoad(go);
            go.AddComponent<TrailerDirector>();
        }

        static string Arg(string name, string def)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : def;
        }

        void Log(string s) { Debug.Log("[Trailer] " + s); log?.WriteLine($"[{T,6:0.00}] {s}"); log?.Flush(); }

        // ================================================================== lifecycle
        IEnumerator Start()
        {
            outDir = Path.GetFullPath(Arg("-out", Path.Combine(Application.dataPath, "..", "Trailer")));
            ffmpeg = Arg("-ffmpeg", "ffmpeg");
            music = Arg("-music", "");
            Directory.CreateDirectory(outDir);
            Directory.CreateDirectory(Path.Combine(outDir, "thumbs"));
            log = new StreamWriter(Path.Combine(outDir, "trailer_log.txt"), false);
            Time.captureFramerate = Fps;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Fps;
            AudioListener.volume = 0f; // only the trailer music is used
            GameSession.IntroShown = true;
            BuildOverlay();
            BuildGrade();
            var fl = new GameObject("Fill"); fl.transform.SetParent(transform, false); fill = fl.AddComponent<Light>(); fill.type = LightType.Point; fill.color = new Color(1f, 0.78f, 0.55f); fill.intensity = 0; fill.range = 16f; fill.shadows = LightShadows.None;
            blackTarget = 1; black.color = Color.black;
            yield return null; yield return null;

            StartEncoder();
            StartCoroutine(CaptureLoop());
            yield return Script();
            yield return Finish();
        }

        void StartEncoder()
        {
            int w = Screen.width & ~1, h = Screen.height & ~1;
            frameTex = new Texture2D(w, h, TextureFormat.RGB24, false);
            encoder = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ffmpeg,
                    Arguments = $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {w}x{h} -r {Fps} -i - -vf vflip -c:v libopenh264 -b:v {Arg("-bitrate", "14M")} -g 60 -pix_fmt yuv420p \"{Path.Combine(outDir, "video_only.mp4")}\"",
                    UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true
                }
            };
            encoder.Start();
            encoderIn = encoder.StandardInput.BaseStream;
            recording = true;
            Log($"encoder started {w}x{h}");
        }

        IEnumerator CaptureLoop()
        {
            var wait = new WaitForEndOfFrame();
            while (true)
            {
                yield return wait;
                if (!recording) yield break;
                frameTex.ReadPixels(new Rect(0, 0, frameTex.width, frameTex.height), 0, 0, false);
                var raw = frameTex.GetRawTextureData<byte>();
                if (frameBytes == null || frameBytes.Length != raw.Length) frameBytes = new byte[raw.Length];
                raw.CopyTo(frameBytes);
                try { encoderIn.Write(frameBytes, 0, frameBytes.Length); }
                catch (Exception e) { Log("encoder write failed: " + e.Message); recording = false; }
                if (framesWritten % 15 == 0)
                    File.WriteAllBytes(Path.Combine(outDir, "thumbs", $"t{framesWritten / (float)Fps:00.0}.jpg"), frameTex.EncodeToJPG(60));
                framesWritten++;
            }
        }

        IEnumerator Finish()
        {
            yield return new WaitForEndOfFrame();
            recording = false;
            encoderIn.Flush(); encoderIn.Close();
            encoder.WaitForExit(300000);
            Log($"video encoder exit {encoder.ExitCode}, frames {framesWritten} ({T:0.0} s)");
            if (!string.IsNullOrEmpty(music) && File.Exists(music))
            {
                var mux = Process.Start(new ProcessStartInfo
                {
                    FileName = ffmpeg,
                    Arguments = $"-y -loglevel error -i \"{Path.Combine(outDir, "video_only.mp4")}\" -i \"{music}\" -c:v copy -c:a aac -b:a 256k -af \"afade=t=out:st={Length - 2.2f:0.0}:d=2\" -shortest -movflags +faststart \"{Path.Combine(outDir, "TheForgottenTemple_Trailer.mp4")}\"",
                    UseShellExecute = false, CreateNoWindow = true
                });
                mux.WaitForExit(300000);
                Log($"mux exit {mux.ExitCode}");
            }
            log.Close();
            Time.captureFramerate = 0;
            Application.Quit();
        }

        // ================================================================== per-frame
        void Update()
        {
            GameManager.IgnorePauseKey = true;
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.enabled = false;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.gameObject != gameObject && c.name != "ArtifactFlash" && c.enabled && c.isRootCanvas) c.enabled = false;
            if (PlayerHealth.Instance) PlayerHealth.Instance.SetInvulnerable(5f);
            Cursor.visible = false;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null && shotPos != null)
            {
                if (ThirdPersonCamera.Instance) ThirdPersonCamera.Instance.BeginCinematic();
                float k = Mathf.Clamp01((T - shotStart) / Mathf.Max(0.01f, shotEnd - shotStart));
                float e = shotEaseIn ? Mathf.SmoothStep(0, 1, k) : 1f - (1f - k) * (1f - k); // ease-out for cut-ins
                var p = shotPos(e); var l = shotLook(e);
                if (shotHandheld > 0)
                {
                    float t = T * 0.9f;
                    p += new Vector3(Mathf.PerlinNoise(t, 3.1f) - 0.5f, Mathf.PerlinNoise(7.7f, t) - 0.5f, 0) * shotHandheld;
                    l += new Vector3(Mathf.PerlinNoise(t * 0.8f, 11f) - 0.5f, Mathf.PerlinNoise(13f, t * 0.8f) - 0.5f, 0) * shotHandheld * 1.5f;
                }
                cam.transform.position = p;
                var dir = l - p;
                if (dir.sqrMagnitude > 0.0001f) cam.transform.rotation = Quaternion.LookRotation(dir);
                cam.fieldOfView = shotFov != null ? shotFov(e) : 50f;
                fill.transform.position = p + cam.transform.right * 0.8f + Vector3.up * 0.6f;
                fill.intensity = Mathf.MoveTowards(fill.intensity, fillOn ? 3.2f : 0f, 0.5f);
            }

            // overlay animation (video-time based)
            float dt = 1f / Fps;
            var bc = black.color; bc.a = Mathf.MoveTowards(bc.a, blackTarget, blackSpeed * dt); black.color = bc;
            flashAmount = Mathf.MoveTowards(flashAmount, 0, dt * 2.2f);
            flash.color = new Color(1f, 0.93f, 0.8f, flashAmount);
        }

        // ================================================================== helpers
        IEnumerator At(float t) { while (T < t) yield return null; }

        void Shot(float start, float end, Func<float, Vector3> pos, Func<float, Vector3> look, float fovA = 50, float fovB = float.NaN, float handheld = 0.08f, bool easeIn = true)
        {
            shotStart = start; shotEnd = end; shotPos = pos; shotLook = look;
            float fb = float.IsNaN(fovB) ? fovA : fovB;
            shotFov = k => Mathf.Lerp(fovA, fb, k);
            shotHandheld = handheld; shotEaseIn = easeIn;
        }

        void Line(float start, float end, Vector3 a, Vector3 b, Vector3 la, Vector3 lb, float fovA = 50, float fovB = float.NaN, float handheld = 0.08f)
            => Shot(start, end, k => Vector3.Lerp(a, b, k), k => Vector3.Lerp(la, lb, k), fovA, fovB, handheld);

        IEnumerator Load(string scene)
        {
            blackTarget = 1; blackSpeed = 99f;
            yield return null;
            shotPos = null;
            SceneManager.LoadScene(scene);
            yield return null; yield return null;
            AudioListener.volume = 0f;
            if (ThirdPersonCamera.Instance) ThirdPersonCamera.Instance.BeginCinematic();
            PlayerController.ScriptedControl = true;
            PlayerController.ScriptedMove = Vector3.zero;
            PlayerController.ScriptedSprint = false;
            Log("loaded " + scene);
        }

        void Reveal(float fadeSeconds = 0f) { blackTarget = 0; blackSpeed = fadeSeconds <= 0 ? 99f : 1f / fadeSeconds; }
        void FadeOut(float seconds) { blackTarget = 1; blackSpeed = 1f / seconds; }
        void Flash(float a = 0.85f) { flashAmount = a; }

        static Transform Player => PlayerController.Instance ? PlayerController.Instance.transform : null;
        static Vector3 PP => Player ? Player.position : Vector3.zero;

        void PlacePlayer(Vector3 pos, float yaw)
        {
            if (PlayerController.Instance) PlayerController.Instance.Teleport(pos, Quaternion.Euler(0, yaw, 0));
            PlayerController.ScriptedMove = Vector3.zero;
        }

        /// <summary>Steers the explorer to (x,z) through the normal controller.</summary>
        IEnumerator RunTo(float x, float z, bool sprint, float until, float speed = 1f)
        {
            PlayerController.ScriptedSprint = sprint;
            while (T < until && Player)
            {
                var d = new Vector3(x - PP.x, 0, z - PP.z);
                if (d.magnitude < 0.25f) break;
                PlayerController.ScriptedMove = d.normalized * Mathf.Min(speed, Mathf.Clamp(d.magnitude / 1.2f, 0.25f, 1f));
                yield return null;
            }
            PlayerController.ScriptedMove = Vector3.zero;
        }

        IEnumerator Swing()
        {
            if (Mouse.current == null) yield break;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Left, true)); yield return null;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState()); yield return null;
        }

        // ================================================================== text
        IEnumerator Card(string small, string main, float start, float end, Color? mainColor = null)
        {
            yield return At(start);
            cardSmall.text = small; cardMain.text = main;
            cardMain.color = mainColor ?? UIStyle.Parchment;
            while (T < end)
            {
                float k = (T - start) / (end - start);
                float a = Mathf.Min(Mathf.Clamp01((T - start) / 0.7f), Mathf.Clamp01((end - T) / 0.6f));
                cardGroup.alpha = a;
                cardRect.localScale = Vector3.one * Mathf.Lerp(1.07f, 1.0f, 1f - (1f - k) * (1f - k));
                cardSmall.rectTransform.anchoredPosition = new Vector2(0, 62 + 10 * (1 - a));
                yield return null;
            }
            cardGroup.alpha = 0;
        }

        // ================================================================== the trailer
        IEnumerator Script()
        {
            // ---------------------------------------------------------- 0 - 8  : the jungle (calm intro)
            yield return Load(Scenes.Area1);
            PlacePlayer(new Vector3(0, 0.05f, -41), 0);
            yield return At(1.3f);
            Reveal(1.6f);
            Line(1.3f, 8.0f, new Vector3(3.2f, 1.1f, -48f), new Vector3(2.2f, 3.4f, -37f), new Vector3(0, 3f, -22f), new Vector3(0, 6.5f, -1f), 52, 46, 0.06f);
            StartCoroutine(RunTo(0, -31, false, 8.0f, 0.45f));
            StartCoroutine(Card("DEEP IN THE JUNGLE", "A temple lies forgotten", 1.8f, 4.7f));
            yield return Card("FOR A THOUSAND YEARS", "it has guarded its secrets", 4.9f, 7.8f);

            // ---------------------------------------------------------- 8 - 22 : traps and riddles (build)
            yield return At(7.9f);
            blackTarget = 1; blackSpeed = 99f;
            yield return null;
            PlacePlayer(new Vector3(0, 0.05f, 10f), 0);
            fillOn = true; fill.intensity = 3.2f;
            yield return null;
            Reveal(); Flash(0.35f);
            // runner through the entry hall towards the spike floor (follow cam, low)
            Shot(8.0f, 11.0f, k => PP + new Vector3(0.9f, 0.55f, -3.2f + 0.6f * k), k => PP + new Vector3(0, 1.1f, 6f), 58, 52, 0.07f);
            StartCoroutine(RunTo(0, 19.5f, true, 11.0f));
            StartCoroutine(Card("SURVIVE", "its ancient traps", 8.4f, 10.8f));

            yield return At(11.0f);
            PlacePlayer(new Vector3(-0.4f, 0.05f, 15f), 0);
            Shot(11.0f, 14.5f, k => new Vector3(2.4f, 0.55f, Mathf.Lerp(19.0f, 26.5f, k)), k => PP + Vector3.up * 0.9f + Vector3.forward * 1.5f, 60, 54, 0.05f);
            StartCoroutine(RunTo(-0.4f, 33f, true, 14.5f));

            yield return At(14.5f);
            PlacePlayer(new Vector3(-0.6f, 0.05f, 34.5f), 0);
            Line(14.5f, 17.5f, new Vector3(2.0f, 0.45f, 35.5f), new Vector3(1.6f, 0.6f, 37.5f), new Vector3(-0.4f, 3.2f, 45f), new Vector3(-0.4f, 2.4f, 45f), 56, 50, 0.06f);
            StartCoroutine(RunTo(-0.6f, 49f, true, 17.5f));
            StartCoroutine(Card("EVERY STEP", "could be your last", 14.8f, 17.3f));

            yield return At(17.4f);
            fillOn = false; fill.intensity = 0;
            yield return Load(Scenes.Area2);
            PlacePlayer(new Vector3(0, 0.05f, 14f), 0);
            Reveal(0.3f);
            Shot(17.5f, 22.0f, k => { float a = Mathf.Lerp(215f, 150f, k) * Mathf.Deg2Rad; return new Vector3(0, 0, 22f) + new Vector3(Mathf.Sin(a) * 10.5f, Mathf.Lerp(4.6f, 2.4f, k), Mathf.Cos(a) * 10.5f); },
                 k => new Vector3(0, 1.8f, 23f), 55, 48, 0.05f);
            StartCoroutine(RunTo(0, 18f, false, 22.0f, 0.4f));
            StartCoroutine(Card("SOLVE THE RIDDLES", "of forgotten gods", 17.9f, 21.8f));

            // ---------------------------------------------------------- 22 - 38 : the labyrinth (first hit)
            yield return At(21.95f);
            yield return Load(Scenes.Area3);
            foreach (var s in FindObjectsByType<SentinelEnemy>(FindObjectsSortMode.None)) s.enabled = s.transform.position.x < -15f; // keep the far ones still
            PlacePlayer(new Vector3(-6f, 0.05f, 9f), 0);
            fillOn = true;
            Reveal(); Flash(1f);
            Shot(22.0f, 26.0f, k => PP + new Vector3(0.6f, Mathf.Lerp(2.4f, 1.6f, k), -3.6f), k => PP + new Vector3(0, 1.2f, 6f), 62, 54, 0.1f);
            StartCoroutine(RunTo(-6f, 37.5f, true, 26.0f));
            StartCoroutine(Card("ESCAPE", "the living labyrinth", 22.3f, 25.7f));

            yield return At(26.0f);
            var sen = FindObjectsByType<SentinelEnemy>(FindObjectsSortMode.None).OrderBy(s => s.transform.position.x).FirstOrDefault();
            PlacePlayer(new Vector3(-13.5f, 0.05f, 39f), 270);
            if (sen)
            {
                sen.enabled = true;
                var ag = sen.GetComponent<NavMeshAgent>();
                if (ag && ag.isOnNavMesh) ag.Warp(new Vector3(-25f, 0, 39f));
                else sen.transform.position = new Vector3(-25f, 0, 39f);
                sen.transform.rotation = Quaternion.Euler(0, 90, 0);
            }
            Vector3 senPos() => sen ? sen.transform.position : new Vector3(-24, 0, 39);
            Shot(26.0f, 30.0f, k => PP + new Vector3(Mathf.Lerp(1.6f, 1.2f, k), 1.25f, 0.75f), k => senPos() + Vector3.up * 1.4f, 44, 36, 0.07f);
            StartCoroutine(Card("ITS GUARDIANS", "never sleep", 26.3f, 29.7f, new Color(1f, 0.55f, 0.45f)));

            yield return At(30.0f);
            // the fight: orbit around both
            Shot(30.0f, 34.0f, k =>
            {
                var c = (PP + senPos()) * 0.5f; float a = Mathf.Lerp(150f, 215f, k) * Mathf.Deg2Rad;
                return c + new Vector3(Mathf.Sin(a) * 1.9f, 1.7f, Mathf.Cos(a) * 1.9f) + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 2.6f;
            }, k => (PP + senPos()) * 0.5f + Vector3.up * 1.1f, 58, 52, 0.12f);
            Flash(0.4f);
            while (T < 33.8f && sen && !sen.IsDead)
            {
                var d = senPos() - PP; d.y = 0;
                if (d.magnitude > 1.5f) { PlayerController.ScriptedSprint = false; PlayerController.ScriptedMove = d.normalized * 0.8f; yield return null; continue; }
                PlayerController.ScriptedMove = Vector3.zero;
                PlayerController.Instance.FaceTowards(senPos());
                yield return Swing();
                float w = T + 0.55f; while (T < w) yield return null;
            }
            PlayerController.ScriptedMove = Vector3.zero;

            yield return At(34.0f);
            var key = FindAnyObjectByType<KeyCollectible>();
            Vector3 kp = key ? key.transform.position : new Vector3(30, 0.4f, 51);
            PlacePlayer(new Vector3(-6f, 0.05f, 3f), 0); // out of the way of the vault
            Shot(34.0f, 37.9f, k => { float a = Mathf.Lerp(200f, 150f, k) * Mathf.Deg2Rad; return kp + new Vector3(Mathf.Sin(a) * 3.0f, Mathf.Lerp(2.2f, 1.6f, k), Mathf.Cos(a) * 3.0f); },
                 k => kp + Vector3.up * 0.9f, 46, 38, 0.03f);
            Flash(0.3f);
            StartCoroutine(Card("CLAIM", "the three Ancient Keys", 34.3f, 37.6f, UIStyle.Gold));
            yield return At(37.6f);
            FadeOut(0.35f);

            // ---------------------------------------------------------- 39 - 60 : the guardian (climax)
            yield return At(38.6f);
            fillOn = false;
            yield return Load(Scenes.Area4);
            var trig = FindAnyObjectByType<BossArenaTrigger>(); if (trig) trig.enabled = false;
            var boss = FindAnyObjectByType<BossAI>();
            Vector3 bp() => boss ? boss.transform.position : new Vector3(0, 0, 45);
            PlacePlayer(new Vector3(0, 0.05f, 27f), 0);
            yield return At(39.0f);
            Reveal(); Flash(0.9f);
            if (boss) StartCoroutine(boss.Intro());
            Shot(39.0f, 45.0f, k => new Vector3(0.6f, Mathf.Lerp(0.5f, 1.1f, k), Mathf.Lerp(35.5f, 39.5f, k)), k => bp() + Vector3.up * Mathf.Lerp(1.0f, 2.7f, k), 46, 36, 0.05f);
            StartCoroutine(Card("THE HEART HAS A GUARDIAN", "THE JOKER GUARDIAN", 41.0f, 44.7f, new Color(1f, 0.32f, 0.3f)));

            yield return At(45.0f);
            PlacePlayer(new Vector3(0, 0.05f, 35f), 0);
            if (boss) { boss.Activate(); boss.transform.rotation = Quaternion.Euler(0, 180, 0); }
            Flash(0.6f);
            var bh = boss ? boss.GetComponent<BossHealth>() : null;
            StartCoroutine(Card("A BATTLE", "for the fate of eternity", 45.4f, 48.3f));
            StartCoroutine(Fight(boss, 60.0f));
            // wide, high
            Shot(45.0f, 47.5f, k => new Vector3(Mathf.Lerp(9f, 6f, k), Mathf.Lerp(8.5f, 7f, k), Mathf.Lerp(27f, 30f, k)), k => (PP + bp()) * 0.5f + Vector3.up, 55, 50, 0.08f);
            yield return At(47.5f);
            Shot(47.5f, 49.5f, k => PP - (bp() - PP).normalized * 3.6f + Vector3.up * 1.9f + Vector3.Cross(Vector3.up, (bp() - PP).normalized) * 0.9f, k => bp() + Vector3.up * 1.8f, 52, 46, 0.14f);
            yield return At(49.5f);
            Shot(49.5f, 52.0f, k => { float a = Mathf.Lerp(-40f, 30f, k) * Mathf.Deg2Rad; return bp() + new Vector3(Mathf.Sin(a) * 5.5f, 0.6f, -Mathf.Cos(a) * 5.5f); }, k => bp() + Vector3.up * 2.2f, 42, 40, 0.1f);
            yield return At(52.0f);
            if (bh && bh.Current > bh.maxHealth * 0.52f) bh.TakeDamage(bh.Current - bh.maxHealth * 0.46f, PP); // phase two
            Flash(0.8f);
            Shot(52.0f, 54.5f, k => bp() + boss.transform.forward * Mathf.Lerp(4.5f, 3.4f, k) + Vector3.up * 2.4f, k => bp() + Vector3.up * 2.4f, 40, 34, 0.12f);
            yield return At(54.5f);
            Shot(54.5f, 57.0f, k => { float a = Mathf.Lerp(120f, 200f, k) * Mathf.Deg2Rad; var c = (PP + bp()) * 0.5f; return c + new Vector3(Mathf.Sin(a) * 9f, 4.5f, Mathf.Cos(a) * 9f); }, k => (PP + bp()) * 0.5f + Vector3.up, 50, 46, 0.1f);
            StartCoroutine(Card("ONLY THE WORTHY", "will survive", 55.6f, 59.6f));
            yield return At(57.0f);
            Shot(57.0f, 60.0f, k => (PP + bp()) * 0.5f + Vector3.Cross(Vector3.up, (bp() - PP).normalized) * Mathf.Lerp(7.5f, 6.0f, k) + Vector3.up * 0.7f, k => (PP + bp()) * 0.5f + Vector3.up * 1.7f, 48, 42, 0.1f);

            // ---------------------------------------------------------- 60 - 67.5 : the Heart
            yield return At(59.95f);
            yield return Load(Scenes.Area5);
            GameSession.BossDefeated = true;
            var heart = FindAnyObjectByType<ArtifactCollectible>();
            Vector3 hp = heart ? heart.transform.position : new Vector3(0, 2, 52);
            PlacePlayer(new Vector3(0, 0.05f, 30f), 0);
            Reveal(); Flash(0.7f);
            Line(60.0f, 67.5f, new Vector3(-1.5f, 1.3f, 24f), new Vector3(-1.0f, 2.4f, 38f), hp + Vector3.up * 0.5f, hp + Vector3.up * 1.4f, 50, 40, 0.04f);
            StartCoroutine(RunTo(0, 45.5f, false, 63.2f, 0.75f));
            StartCoroutine(Card("CLAIM", "the Heart of Eternity", 60.4f, 63.9f, UIStyle.Cyan));
            yield return At(63.2f);
            if (heart) { PlayerController.Instance.FaceTowards(hp); heart.Interact(); }
            StartCoroutine(Card("BEFORE THE TEMPLE", "claims you forever", 64.2f, 67.3f));
            yield return At(67.0f);
            FadeOut(0.9f);

            // ---------------------------------------------------------- 68 - 71.5 : the breath before the title
            cardRect.anchoredPosition = new Vector2(0, -10);
            yield return Card("THREE KEYS  ·  ONE GUARDIAN", "One Heart", 68.2f, 70.9f, UIStyle.Gold);
            yield return Load(Scenes.Area1);
            PlacePlayer(new Vector3(0, 0.05f, 40f), 0);
            Line(71.4f, Length, new Vector3(0, 1.6f, -27f), new Vector3(0, 2.6f, -19f), new Vector3(0, 6.5f, 0), new Vector3(0, 6.8f, 0), 50, 44, 0.03f);
            yield return At(71.45f);

            // ---------------------------------------------------------- 71.5 - 80 : title
            blackTarget = 0.6f; blackSpeed = 99f;
            Flash(1f);
            StartCoroutine(Title());
            yield return At(Length - 2.6f);
            FadeOut(2.0f);
            yield return At(Length);
        }

        IEnumerator Fight(BossAI boss, float until)
        {
            while (T < until && boss)
            {
                var d = boss.transform.position - PP; d.y = 0;
                if (d.magnitude > 2.6f) { PlayerController.ScriptedSprint = d.magnitude > 6f; PlayerController.ScriptedMove = d.normalized; yield return null; continue; }
                PlayerController.ScriptedMove = Vector3.zero;
                PlayerController.Instance.FaceTowards(boss.transform.position);
                yield return Swing();
                float w = T + 0.5f; while (T < w) yield return null;
                if (UnityEngine.Random.value < 0.3f) // step back
                {
                    float w2 = T + 0.5f;
                    while (T < w2) { PlayerController.ScriptedMove = -d.normalized * 0.8f; yield return null; }
                    PlayerController.ScriptedMove = Vector3.zero;
                }
            }
            PlayerController.ScriptedMove = Vector3.zero;
        }

        IEnumerator Title()
        {
            float t0 = T;
            title.text = "THE FORGOTTEN TEMPLE";
            subtitle.text = "THE HEART OF ETERNITY AWAITS";
            footer.text = "AVAILABLE NOW ON WINDOWS PC";
            while (T < Length)
            {
                float e = T - t0;
                titleGroup.alpha = Mathf.Clamp01(e / 0.35f);
                titleRect.localScale = Vector3.one * Mathf.Lerp(1.18f, 1.0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(e / 1.4f), 3f)) * (1f + 0.006f * e);
                titleLine.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(0, 900, Mathf.SmoothStep(0, 1, (e - 0.5f) / 1.4f)), 3);
                subGroup.alpha = Mathf.Clamp01((e - 1.4f) / 0.9f);
                footGroup.alpha = Mathf.Clamp01((e - 2.8f) / 0.9f);
                yield return null;
            }
        }

        // ================================================================== build UI + grading
        void BuildOverlay()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 3000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;

            flash = Full("Flash", new Color(1, 1, 1, 0));
            black = Full("Black", Color.black);

            // text card
            cardRect = Rect("Card", transform, new Vector2(0.5f, 0.5f), new Vector2(0, -250), new Vector2(1700, 300));
            cardGroup = cardRect.gameObject.AddComponent<CanvasGroup>(); cardGroup.alpha = 0;
            cardSmall = Label(cardRect, "Small", 30, UIStyle.Amber, new Vector2(0.5f, 0.5f), new Vector2(0, 62), new Vector2(1700, 50), UIStyle.HeadingFont);
            cardMain = Label(cardRect, "Main", 70, UIStyle.Parchment, new Vector2(0.5f, 0.5f), new Vector2(0, -12), new Vector2(1800, 120), UIStyle.HeadingFont);

            // title
            titleRect = Rect("Title", transform, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1900, 200));
            titleGroup = titleRect.gameObject.AddComponent<CanvasGroup>(); titleGroup.alpha = 0;
            title = Label(titleRect, "T", 120, UIStyle.Gold, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1900, 200), UIStyle.HeadingFont);
            var glow = title.gameObject.AddComponent<Outline>(); glow.effectColor = new Color(1f, 0.55f, 0.1f, 0.35f); glow.effectDistance = new Vector2(3, -3);
            titleLine = Rect("Line", transform, new Vector2(0.5f, 0.5f), new Vector2(0, -62), new Vector2(0, 3)).gameObject.AddComponent<Image>();
            titleLine.color = UIStyle.Bronze; titleLine.raycastTarget = false;
            var sub = Rect("Sub", transform, new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(1700, 60));
            subGroup = sub.gameObject.AddComponent<CanvasGroup>(); subGroup.alpha = 0;
            subtitle = Label(sub, "S", 34, UIStyle.Cyan, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700, 60), UIStyle.HeadingFont);
            var foot = Rect("Foot", transform, new Vector2(0.5f, 0), new Vector2(0, 175), new Vector2(1700, 50));
            footGroup = foot.gameObject.AddComponent<CanvasGroup>(); footGroup.alpha = 0;
            footer = Label(foot, "F", 24, UIStyle.Parchment, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1700, 50), UIStyle.HeadingFont);

            // 2.39:1 letterbox (drawn over everything)
            barTop = Rect("BarTop", transform, new Vector2(0.5f, 1), Vector2.zero, new Vector2(4000, 0)).gameObject.AddComponent<Image>();
            barBottom = Rect("BarBottom", transform, new Vector2(0.5f, 0), Vector2.zero, new Vector2(4000, 0)).gameObject.AddComponent<Image>();
            foreach (var b in new[] { barTop, barBottom })
            {
                b.color = Color.black; b.raycastTarget = false;
                b.rectTransform.pivot = new Vector2(0.5f, b == barTop ? 1 : 0);
                b.rectTransform.sizeDelta = new Vector2(4000, 138);
            }
        }

        Image Full(string n, Color c)
        {
            var r = Rect(n, transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false;
            return i;
        }

        static RectTransform Rect(string n, Transform p, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(p, false);
            var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = anchor; r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        static Text Label(Transform p, string n, int size, Color c, Vector2 anchor, Vector2 pos, Vector2 box, Font f)
        {
            var t = Rect(n, p, anchor, pos, box).gameObject.AddComponent<Text>();
            t.font = f; t.fontSize = size; t.color = c; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, 0.85f); s.effectDistance = new Vector2(3, -3);
            return t;
        }

        void BuildGrade()
        {
            var g = new GameObject("TrailerGrade"); g.transform.SetParent(transform, false);
            grade = g.AddComponent<Volume>(); grade.isGlobal = true; grade.priority = 100;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            var grain = p.Add<FilmGrain>(); grain.type.Override(FilmGrainLookup.Thin2); grain.intensity.Override(0.32f); grain.response.Override(0.75f);
            var vig = p.Add<Vignette>(); vig.intensity.Override(0.42f); vig.smoothness.Override(0.45f);
            var split = p.Add<SplitToning>(); split.shadows.Override(new Color(0.32f, 0.46f, 0.52f)); split.highlights.Override(new Color(0.85f, 0.62f, 0.38f)); split.balance.Override(-15f);
            var ca = p.Add<ChromaticAberration>(); ca.intensity.Override(0.12f);
            var adj = p.Add<ColorAdjustments>(); adj.contrast.Override(22f);
            grade.sharedProfile = p;
        }
    }
}
