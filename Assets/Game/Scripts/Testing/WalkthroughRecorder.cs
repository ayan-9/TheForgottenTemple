using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

namespace ForgottenTemple
{
    /// <summary>
    /// Records a captioned video walkthrough of Level 1. Only active when the exe is started with "-walkthrough".
    /// The explorer is driven through the normal controller inputs (direction / sprint / jump) — no teleporting.
    /// Trap timing is chosen by predicting the spike and mace cycles from the traps' own parameters.
    /// Frames are rendered at a fixed 30 fps (Time.captureFramerate) and piped as raw video into ffmpeg;
    /// game audio is captured with AudioRenderer and muxed in at the end.
    /// Args: -walkthrough -ffmpeg "path\to\ffmpeg.exe" [-out "folder"]
    /// </summary>
    public class WalkthroughRecorder : MonoBehaviour
    {
        const int Fps = 30;
        string outDir, ffmpeg;
        Process encoder;
        Stream encoderIn;
        FileStream wav;
        long wavSamples;
        int channels = 2;
        bool recording;
        Texture2D frameTex;
        byte[] frameBytes;
        StreamWriter log;

        // overlay
        CanvasGroup captionGroup, cardGroup;
        Text stepText, captionText, cardTitle, cardSub;
        Image keyW, keyShift, keySpace;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            if (!args.Contains("-walkthrough")) return;
            var go = new GameObject("[Walkthrough]");
            DontDestroyOnLoad(go);
            go.AddComponent<WalkthroughRecorder>();
        }

        static string Arg(string name, string def)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : def;
        }

        void Log(string s)
        {
            Debug.Log("[Walkthrough] " + s);
            log?.WriteLine($"[{Time.frameCount,6}] {s}"); log?.Flush();
        }

        // ================================================================== lifecycle
        IEnumerator Start()
        {
            outDir = Path.GetFullPath(Arg("-out", Path.Combine(Application.dataPath, "..", "Walkthrough")));
            ffmpeg = Arg("-ffmpeg", "ffmpeg");
            Directory.CreateDirectory(outDir);
            log = new StreamWriter(Path.Combine(outDir, "walkthrough_log.txt"), false);
            Time.captureFramerate = Fps;
            // Also cap the real frame rate so UI timers (which use unscaled time) match the video's time base.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Fps;
            BuildOverlay();
            yield return null; yield return null;
            Log($"unscaledDeltaTime under capture = {Time.unscaledDeltaTime:0.0000} (expect {1f / Fps:0.0000}); screen {Screen.width}x{Screen.height}");

            StartEncoder();
            StartCoroutine(CaptureLoop());
            yield return Script();
            yield return Finish();
        }

        void StartEncoder()
        {
            int w = Screen.width & ~1, h = Screen.height & ~1;
            frameTex = new Texture2D(w, h, TextureFormat.RGB24, false);
            string video = Path.Combine(outDir, "video_only.mp4");
            encoder = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ffmpeg,
                    Arguments = $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {w}x{h} -r {Fps} -i - -vf vflip -c:v libopenh264 -b:v 9M -g 60 -pix_fmt yuv420p \"{video}\"",
                    UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true
                }
            };
            encoder.Start();
            encoderIn = encoder.StandardInput.BaseStream;

            channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            wav = new FileStream(Path.Combine(outDir, "audio.wav"), FileMode.Create);
            wav.Write(new byte[44], 0, 44); // header written at the end
            bool audioOk = AudioRenderer.Start();
            Log($"encoder started ({w}x{h}); audio capture {(audioOk ? "on" : "FAILED")}, {AudioSettings.outputSampleRate} Hz x{channels}");
            recording = true;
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

                // review thumbnails + position trace (the bundled ffmpeg cannot decode video for checking)
                if (Time.frameCount % (Fps * 3) == 0)
                {
                    Directory.CreateDirectory(Path.Combine(outDir, "thumbs"));
                    File.WriteAllBytes(Path.Combine(outDir, "thumbs", $"f{Time.frameCount:00000}.jpg"), frameTex.EncodeToJPG(70));
                }
                if (Time.frameCount % Fps == 0 && PlayerController.Instance != null)
                {
                    var gm = GameManager.Instance;
                    Log($"pos {PlayerController.Instance.transform.position:F2} state {(gm ? gm.State.ToString() : "-")} hp {(PlayerHealth.Instance ? PlayerHealth.Instance.Current : -1)} move {PlayerController.ScriptedMove:F2} scene {SceneManager.GetActiveScene().name}");
                }

                int n = AudioRenderer.GetSampleCountForCaptureFrame();
                if (n > 0)
                {
                    var buf = new NativeArray<float>(n * channels, Allocator.Temp);
                    AudioRenderer.Render(buf);
                    var bytes = new byte[buf.Length * 2];
                    for (int i = 0; i < buf.Length; i++)
                    {
                        short s = (short)Mathf.Clamp(Mathf.RoundToInt(buf[i] * 32767f), -32768, 32767);
                        bytes[i * 2] = (byte)(s & 0xff); bytes[i * 2 + 1] = (byte)((s >> 8) & 0xff);
                    }
                    wav.Write(bytes, 0, bytes.Length);
                    wavSamples += buf.Length;
                    buf.Dispose();
                }
            }
        }

        IEnumerator Finish()
        {
            yield return new WaitForEndOfFrame();
            recording = false;
            AudioRenderer.Stop();
            encoderIn.Flush(); encoderIn.Close();
            encoder.WaitForExit(180000);
            Log($"video encoder exit code {encoder.ExitCode}");

            // finish the WAV header
            int rate = AudioSettings.outputSampleRate;
            int dataBytes = (int)(wavSamples * 2);
            wav.Seek(0, SeekOrigin.Begin);
            using (var w = new BinaryWriter(wav))
            {
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + dataBytes); w.Write(new[] { 'W', 'A', 'V', 'E' });
                w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)channels);
                w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(dataBytes);
            }
            Log($"audio samples {wavSamples / channels} ({wavSamples / (float)channels / rate:0.0} s)");

            var mux = Process.Start(new ProcessStartInfo
            {
                FileName = ffmpeg,
                Arguments = $"-y -loglevel error -i \"{Path.Combine(outDir, "video_only.mp4")}\" -i \"{Path.Combine(outDir, "audio.wav")}\" -c:v copy -c:a aac -b:a 192k -shortest -movflags +faststart \"{Path.Combine(outDir, "Level1_Walkthrough.mp4")}\"",
                UseShellExecute = false, CreateNoWindow = true
            });
            mux.WaitForExit(180000);
            Log($"mux exit code {mux.ExitCode}; frames {Time.frameCount}");
            log.Close();
            Time.captureFramerate = 0;
            Application.Quit();
        }

        // ================================================================== overlay
        void BuildOverlay()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 2000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;

            // caption bar
            var bar = Rect("Caption", transform, new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1500, 150));
            captionGroup = bar.gameObject.AddComponent<CanvasGroup>(); captionGroup.alpha = 0;
            var bg = bar.gameObject.AddComponent<Image>(); bg.color = new Color(0.04f, 0.03f, 0.02f, 0.86f); bg.raycastTarget = false;
            var line = Rect("Line", bar, new Vector2(0.5f, 1), Vector2.zero, new Vector2(1500, 4)); line.gameObject.AddComponent<Image>().color = UIStyle.Bronze;
            stepText = Label(bar, "Step", 26, UIStyle.Amber, new Vector2(0.5f, 1), new Vector2(0, -32), new Vector2(1400, 40), UIStyle.HeadingFont);
            captionText = Label(bar, "Text", 32, UIStyle.Parchment, new Vector2(0.5f, 0.5f), new Vector2(0, -16), new Vector2(1420, 90), UIStyle.BodyFont);

            // key display
            keyW = Key("W", new Vector2(-330, 280), 70);
            keyShift = Key("SHIFT", new Vector2(-220, 280), 130);
            keySpace = Key("SPACE", new Vector2(-75, 280), 140);

            // title / end card
            var card = Rect("Card", transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000, 3000));
            cardGroup = card.gameObject.AddComponent<CanvasGroup>(); cardGroup.alpha = 0;
            card.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.015f, 0.01f, 0.96f);
            cardTitle = Label(card, "Title", 84, UIStyle.Gold, new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(1700, 130), UIStyle.HeadingFont);
            cardSub = Label(card, "Sub", 36, UIStyle.Cyan, new Vector2(0.5f, 0.5f), new Vector2(0, -50), new Vector2(1700, 160), UIStyle.HeadingFont);
        }

        Image Key(string label, Vector2 pos, float width)
        {
            var r = Rect("Key" + label, transform, new Vector2(1, 0), pos, new Vector2(width, 60));
            var img = r.gameObject.AddComponent<Image>(); img.color = new Color(0, 0, 0, 0.55f); img.raycastTarget = false;
            Label(r, "L", 24, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 60), UIStyle.HeadingFont).text = label;
            return img;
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
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, 0.9f); s.effectDistance = new Vector2(2, -2);
            return t;
        }

        void Update()
        {
            // Nothing on screen can be clicked during a recording (buttons are invoked by the script itself).
            GameManager.IgnorePauseKey = true;
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.enabled = false;

            var on = new Color(0.9f, 0.6f, 0.1f, 0.95f); var off = new Color(0, 0, 0, 0.55f);
            bool control = PlayerController.ScriptedControl;
            if (keyW) keyW.color = control && PlayerController.ScriptedMove.sqrMagnitude > 0.01f ? on : off;
            if (keyShift) keyShift.color = control && PlayerController.ScriptedSprint && PlayerController.ScriptedMove.sqrMagnitude > 0.01f ? on : off;
            if (keySpace && jumpFlash > 0) { jumpFlash -= Time.deltaTime; keySpace.color = on; } else if (keySpace) keySpace.color = off;
        }
        float jumpFlash;

        IEnumerator Caption(string step, string text, float hold = 0f)
        {
            if (captionGroup.alpha > 0.5f)
                for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime) { captionGroup.alpha = 1 - t / 0.25f; yield return null; }
            stepText.text = step; captionText.text = text;
            for (float t = 0; t < 0.35f; t += Time.unscaledDeltaTime) { captionGroup.alpha = t / 0.35f; yield return null; }
            captionGroup.alpha = 1;
            if (hold > 0) yield return Wait(hold);
        }

        IEnumerator HideCaption()
        {
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime) { captionGroup.alpha = 1 - t / 0.3f; yield return null; }
            captionGroup.alpha = 0;
        }

        IEnumerator Card(string title, string sub, float hold, bool fadeOut = true)
        {
            cardTitle.text = title; cardSub.text = sub;
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime) { cardGroup.alpha = t / 0.6f; yield return null; }
            cardGroup.alpha = 1;
            yield return Wait(hold);
            if (!fadeOut) yield break;
            for (float t = 0; t < 0.8f; t += Time.unscaledDeltaTime) { cardGroup.alpha = 1 - t / 0.8f; yield return null; }
            cardGroup.alpha = 0;
        }

        static IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.deltaTime) yield return null; }

        // ================================================================== movement
        Transform P => PlayerController.Instance.transform;

        static float SpeedFor(float dist, bool sprint) => (sprint ? 7f : 3.8f) * Mathf.Clamp(dist / 1.2f, 0.25f, 1f);

        IEnumerator MoveTo(float x, float z, bool sprint, float tol = 0.12f, float maxMag = 1f)
        {
            PlayerController.ScriptedSprint = sprint;
            for (int guard = 0; ; guard++)
            {
                var d = new Vector3(x - P.position.x, 0, z - P.position.z);
                float dist = d.magnitude;
                if (dist < tol) break;
                if (SceneLoader.IsLoading || PlayerController.Instance == null) break; // level transition started
                if (guard > Fps * 15) { Log($"WARNING: could not reach ({x},{z}) from {P.position:F2}"); break; }
                PlayerController.ScriptedMove = d.normalized * Mathf.Min(maxMag, Mathf.Clamp(dist / 1.2f, 0.25f, 1f));
                yield return null;
            }
            PlayerController.ScriptedMove = Vector3.zero;
        }

        IEnumerator Stop(float settle = 0.4f)
        {
            PlayerController.ScriptedMove = Vector3.zero;
            yield return Wait(settle);
        }

        IEnumerator FaceNorth(float seconds = 0.6f)
        {
            // tiny forward nudge so the explorer (and the follow camera) face down the corridor
            PlayerController.ScriptedSprint = false;
            PlayerController.ScriptedMove = Vector3.forward * 0.12f;
            yield return Wait(seconds * 0.4f);
            PlayerController.ScriptedMove = Vector3.zero;
            yield return Wait(seconds * 0.6f);
        }

        /// <summary>
        /// Predicts a sprint from rest (z0 -> z1, x fixed) with the controller's acceleration, and returns the
        /// earliest delay (seconds) at which no periodic spike strip or swinging mace would touch the explorer.
        /// </summary>
        float FindSafeDelay(float z1, float search = 12f)
        {
            var spikes = FindObjectsByType<SpikeTrap>(FindObjectsSortMode.None).Where(s => s.mode == SpikeTrap.Mode.Periodic).ToArray();
            var maces = FindObjectsByType<SwingingTrap>(FindObjectsSortMode.None);
            float x = P.position.x, z0 = P.position.z, dt = 1f / Fps;
            for (float delay = 0.2f; delay < search; delay += dt)
            {
                bool safe = true;
                float z = z0, v = 0, t = Time.time + delay;
                for (int k = 0; k < Fps * 8 && z < z1 - 0.15f && safe; k++)
                {
                    v = Mathf.MoveTowards(v, SpeedFor(z1 - z, true), 14f * dt);
                    z += v * dt; t += dt;
                    foreach (var s in spikes)
                    {
                        if (Mathf.Abs(z - s.transform.position.z) > 1.35f) continue;
                        float c = Mathf.Repeat(t + s.offset, s.period);
                        if (c >= s.period - s.upTime - 0.12f || c < 0.2f) { safe = false; break; }
                    }
                    if (!safe) break;
                    foreach (var m in maces)
                    {
                        float a = Mathf.Sin((t / m.period + m.phaseOffset) * Mathf.PI * 2f) * m.maxAngle * Mathf.Deg2Rad;
                        var pv = m.pivot.position;
                        var head = new Vector3(pv.x + 3.95f * Mathf.Sin(a), pv.y - 3.95f * Mathf.Cos(a), pv.z);
                        var body = new Vector3(x, Mathf.Clamp(head.y, 0.37f, 1.47f), z);
                        if (Vector3.Distance(head, body) < 0.95f + 0.35f + 0.35f) { safe = false; break; }
                    }
                }
                if (safe) return delay;
            }
            Log("no safe window found, going anyway");
            return 0.2f;
        }

        IEnumerator TimedSprint(float z1)
        {
            float delay = FindSafeDelay(z1);
            Log($"safe sprint to z={z1} after {delay:0.00}s");
            yield return Wait(delay);
            yield return MoveTo(P.position.x, z1, true, 0.15f);
            yield return Stop(0.25f);
        }

        // ================================================================== the walkthrough
        IEnumerator Script()
        {
            // ---------- main menu
            yield return Card("SECRETS OF THE JUNGLE TEMPLE", "Level 1 Walkthrough  —  The Temple Entrance", 3.2f);
            yield return Wait(1.5f);
            var mm = FindAnyObjectByType<MainMenuManager>();
            yield return Caption("GETTING STARTED", "Click START GAME on the main menu.", 1.8f);
            mm.startButton.onClick.Invoke();
            yield return Wait(1.0f);
            yield return Caption("GETTING STARTED", "Type your explorer name, then click BEGIN EXPEDITION.");
            mm.nameInput.text = "";
            foreach (char ch in "Ayan") { mm.nameInput.text += ch; yield return Wait(0.18f); }
            yield return Wait(1.2f);
            mm.beginButton.onClick.Invoke();
            yield return HideCaption();
            while (SceneManager.GetActiveScene().name != Scenes.Area1 || SceneLoader.IsLoading) yield return null;

            // ---------- briefing
            yield return Caption("THE BRIEFING", "Read your mission. (In the game you can press any key to continue.)");
            while (GameManager.Instance == null || !GameManager.Instance.IsPlaying) yield return null;
            PlayerController.ScriptedControl = true;
            ThirdPersonCamera.AutoFollow = true;
            ThirdPersonCamera.AutoYaw = 0f; // Level 1 runs south to north: keep the camera looking down the corridor
            var gm = GameManager.Instance;
            var ph = PlayerHealth.Instance;

            // ---------- approach
            yield return Caption("STEP 1  ·  ENTER THE TEMPLE", "Use W A S D to walk and the mouse to look. Follow the stone path to the gate.");
            yield return MoveTo(0, -28, false);
            yield return Caption("STEP 1  ·  ENTER THE TEMPLE", "Hold SHIFT to sprint. Head through the open gate.");
            yield return MoveTo(0, -2, true, 0.4f);
            yield return MoveTo(0, 10.5f, false);
            yield return Stop(0.3f);
            yield return Caption("THE GATE SEALS!", "The entrance slams shut behind you — the only way out is forward. Your objective is shown top-right.", 3.2f);

            // ---------- spikes
            yield return MoveTo(0, 15.6f, false);
            yield return Stop(0.4f);
            yield return Caption("STEP 2  ·  SPIKE FLOOR", "The spikes rattle just before they rise in a wave. Watch the rhythm, wait for a gap…", 2.5f);
            yield return Caption("STEP 2  ·  SPIKE FLOOR", "…then SPRINT straight across without stopping.");
            yield return TimedSprint(32.6f);
            Log($"after spikes health {ph.Current}");
            yield return Caption("CHECKPOINT", "Safe ground. If you fall into a pit later, you respawn at the last checkpoint.", 2.2f);

            // ---------- maces
            yield return MoveTo(0, 34.3f, false);
            yield return Stop(0.3f);
            yield return Caption("STEP 3  ·  SWINGING MACES", "Wait until the mace swings away from your path, then run past it.", 1.2f);
            yield return TimedSprint(42f);
            yield return Caption("STEP 3  ·  SWINGING MACES", "Pause between the two maces and time the second one the same way.", 0.8f);
            yield return TimedSprint(47.25f);
            Log($"after maces health {ph.Current}");

            // ---------- dart plates (safe plates: left-front, left-middle, centre-middle, centre-back)
            yield return MoveTo(-2f, 47.25f, false);
            yield return Stop(0.3f);
            yield return Caption("STEP 4  ·  PRESSURE PLATES", "Step ONLY on plates marked with the glowing cyan glyph. Plain plates fire darts from the wall!", 3.0f);
            yield return MoveTo(-2f, 49f, false, 0.1f, 0.55f);
            yield return MoveTo(-2f, 51f, false, 0.1f, 0.55f);
            yield return MoveTo(0f, 51f, false, 0.1f, 0.55f);
            yield return MoveTo(0f, 53f, false, 0.1f, 0.55f);
            yield return MoveTo(0f, 56.5f, false);
            yield return Stop(0.3f);
            Log($"after plates health {ph.Current}");
            yield return Caption("TIP", "A side passage to the west (left) of this room holds a green healing relic if you are hurt.", 2.4f);

            // ---------- collapsing bridge
            yield return MoveTo(-2f, 58.6f, false);
            yield return Stop(0.3f);
            yield return Caption("STEP 5  ·  COLLAPSING BRIDGE", "Cracked stones crumble the moment you step on them. Walk only on the smooth, uncracked tiles.", 2.4f);
            float[,] path = { { -2, 61 }, { -2, 63 }, { 0, 63 }, { 0, 65 }, { 0, 67 }, { 2, 67 }, { 2, 69.3f } };
            for (int i = 0; i < path.GetLength(0); i++) yield return MoveTo(path[i, 0], path[i, 1], false, 0.1f, 0.5f);
            yield return Stop(0.4f);
            Log($"after bridge health {ph.Current}");

            // ---------- tripwire
            yield return Caption("STEP 6  ·  HIDDEN TRIPWIRE", "Look closely — a thin wire crosses the floor ahead. Sprint and JUMP (SPACE) over it!", 2.6f);
            PlayerController.ScriptedSprint = true;
            bool jumped = false;
            for (int guard = 0; guard < Fps * 6 && P.position.z < 79.5f; guard++)
            {
                PlayerController.ScriptedMove = new Vector3(Mathf.Clamp(-P.position.x, -0.4f, 0.4f) * (P.position.z > 74f ? 1 : 0), 0, 1).normalized;
                if (!jumped && P.position.z >= 71.35f) { PlayerController.ScriptedJump = true; jumped = true; jumpFlash = 0.35f; Log($"jump at z={P.position.z:0.00}"); }
                yield return null;
            }
            yield return MoveTo(0, 80.5f, false);
            yield return Stop(0.3f);
            Log($"after tripwire health {ph.Current}");
            yield return Caption("TRAP CORRIDOR SURVIVED!", "You earn +50 points for getting through the trap corridor.", 2.4f);

            // ---------- key
            yield return Caption("STEP 7  ·  THE FIRST ANCIENT KEY", "Walk into the glowing key to collect it (+100 points). Watch the key counter top-right.");
            yield return MoveTo(0, 85.5f, false);
            yield return Stop(1.0f);
            Log($"keys {GameSession.KeyCount}, score {GameSession.Score}");
            yield return Wait(2.2f);

            // ---------- exit
            yield return Caption("STEP 8  ·  ONWARD", "The northern door grinds open. Walk through it to descend into Level 2: The Hall of Symbols.");
            yield return Wait(1.0f);
            float endHealth = ph.Current;
            // step around the key plinth, then straight through the doorway
            yield return MoveTo(-1.9f, 85.6f, false, 0.2f);
            yield return MoveTo(-1.9f, 89.3f, false, 0.2f);
            yield return MoveTo(0f, 90.6f, false, 0.3f);
            yield return MoveTo(0, 99f, false, 0.3f);
            PlayerController.ScriptedControl = false; // hand back control before the next level spawns its explorer
            PlayerController.ScriptedMove = Vector3.zero;
            yield return HideCaption();
            for (int guard = 0; guard < Fps * 20 && (SceneManager.GetActiveScene().name != Scenes.Area2 || SceneLoader.IsLoading); guard++) yield return null;
            yield return Wait(2.5f);
            PlayerController.ScriptedControl = false;
            yield return Card("LEVEL 1 COMPLETE", $"First Ancient Key collected  ·  Score {GameSession.Score}  ·  Health {Mathf.CeilToInt(endHealth)}/100", 4.5f, false);
            Log($"done. final score {GameSession.Score}");
        }
    }
}
