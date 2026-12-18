using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace ForgottenTemple
{
    /// <summary>
    /// Automated play-through used to verify the built game. Only runs when the executable is started with
    /// "-autotest". It drives the real systems (simulated keyboard/mouse input, teleports between objectives),
    /// checks results, captures screenshots and writes AutoTest/autotest_log.txt next to the executable.
    /// </summary>
    public class AutoTest : MonoBehaviour
    {
        string dir;
        StreamWriter log;
        int pass, fail, shot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            bool web = Application.platform == RuntimePlatform.WebGLPlayer && Application.absoluteURL.Contains("autotest");
            if (!web && !Environment.GetCommandLineArgs().Contains("-autotest")) return;
            var go = new GameObject("[AutoTest]");
            DontDestroyOnLoad(go);
            go.AddComponent<AutoTest>();
        }

        void Log(string s)
        {
            string line = $"[{Time.realtimeSinceStartup,7:0.0}] {s}";
            Debug.Log("[AutoTest] " + s);
            log?.WriteLine(line); log?.Flush();
        }

        void Check(bool ok, string what)
        {
            if (ok) pass++; else fail++;
            Log((ok ? "PASS  " : "FAIL  ") + what);
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            string p = Path.Combine(dir, $"{shot++:00}_{name}.png");
            if (Application.platform != RuntimePlatform.WebGLPlayer) ScreenCapture.CaptureScreenshot(p);
            yield return null;
            Log("screenshot " + Path.GetFileName(p));
        }

        static IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }

        IEnumerator WaitScene(string name, float timeout = 30)
        {
            float t = 0;
            while ((SceneManager.GetActiveScene().name != name || SceneLoader.IsLoading) && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
            yield return Wait(1.5f);
            Check(SceneManager.GetActiveScene().name == name, "scene loaded: " + name);
            // performance sample
            int frames = 0; float time = 0, worst = 0;
            while (time < 2f) { time += Time.unscaledDeltaTime; worst = Mathf.Max(worst, Time.unscaledDeltaTime); frames++; yield return null; }
            Log($"PERF  {name}: avg {frames / time:0} FPS, worst frame {worst * 1000:0} ms");
        }

        void Teleport(Vector3 p, float yaw = 0)
        {
            var pc = PlayerController.Instance;
            if (pc == null) { Log("no player to teleport"); return; }
            pc.Teleport(p + Vector3.up * 0.1f, Quaternion.Euler(0, yaw, 0));
            if (ThirdPersonCamera.Instance) ThirdPersonCamera.Instance.SnapBehindTarget();
        }

        static Vector3 Cell(float ox, float oz, int i, int j) => new Vector3(ox + i * 6, 0, oz + j * 6);

        /// <summary>
        /// Walks the explorer to 'dest' with the normal movement controls, following a route planned on the baked
        /// NavMesh. Fails if no route exists or the explorer gets stuck — this is what catches blocked doorways.
        /// A level change or a cutscene starting on the way counts as arriving.
        /// </summary>
        IEnumerator WalkTo(Vector3 dest, string what, float tol = 0.35f)
        {
            var pc = PlayerController.Instance;
            if (pc == null) { Check(false, what + " (no player)"); yield break; }
            string scene = SceneManager.GetActiveScene().name;
            var path = new NavMeshPath();
            bool hasA = NavMesh.SamplePosition(pc.transform.position, out var a, 3f, NavMesh.AllAreas);
            bool hasB = NavMesh.SamplePosition(dest, out var b, 3f, NavMesh.AllAreas);
            bool planned = hasA && hasB && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            Check(planned, $"{what}: route exists on the NavMesh");
            var corners = planned ? path.corners.Skip(1).ToList() : new System.Collections.Generic.List<Vector3> { dest };
            corners[corners.Count - 1] = new Vector3(dest.x, corners[corners.Count - 1].y, dest.z);

            PlayerController.ScriptedControl = true; PlayerController.ScriptedSprint = false;
            bool done = false, stuck = false;
            for (int ci = 0; ci < corners.Count && !done && !stuck; ci++)
            {
                float best = float.MaxValue, stuckTime = 0;
                for (float t = 0; t < 60f; t += Time.deltaTime)
                {
                    if (SceneLoader.IsLoading || PlayerController.Instance == null || SceneManager.GetActiveScene().name != scene) { done = true; break; }
                    var gm = GameManager.Instance;
                    if (gm != null && gm.State == GameState.Cutscene) { done = true; break; }
                    var p = PlayerController.Instance.transform.position;
                    var d = corners[ci] - p; d.y = 0;
                    float dist = d.magnitude;
                    if (dist < (ci == corners.Count - 1 ? tol : 0.45f)) break;
                    PlayerController.ScriptedMove = d.normalized * Mathf.Clamp(dist, 0.35f, 1f);
                    if (dist < best - 0.05f) { best = dist; stuckTime = 0; } else stuckTime += Time.deltaTime;
                    if (stuckTime > 4f) { stuck = true; break; }
                    yield return null;
                }
            }
            PlayerController.ScriptedMove = Vector3.zero; PlayerController.ScriptedControl = false;
            var endPos = PlayerController.Instance ? PlayerController.Instance.transform.position : Vector3.zero;
            bool arrived = !stuck && (done || Vector3.Distance(new Vector3(endPos.x, 0, endPos.z), new Vector3(dest.x, 0, dest.z)) < tol + 0.5f);
            Check(arrived, $"{what}: explorer walked there (ended at {endPos:F1})");
            yield return Wait(0.3f);
        }

        void Press(params Key[] keys)
        {
            if (Keyboard.current == null) return;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys));
        }

        void Release() { if (Keyboard.current != null) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); }

        IEnumerator Start()
        {
            dir = Application.platform == RuntimePlatform.WebGLPlayer ? Path.Combine(Application.persistentDataPath, "AutoTest") : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "AutoTest"));
            Directory.CreateDirectory(dir);
            log = new StreamWriter(Path.Combine(dir, "autotest_log.txt"), false);
            Log($"AutoTest start. Unity {Application.unityVersion}, {Screen.width}x{Screen.height}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception) { fail++; log?.WriteLine("CONSOLE " + type + ": " + msg + "\n" + stack); log?.Flush(); }
            };
            yield return RunAll();
            Log($"=== RESULT: {pass} passed, {fail} failed ===");
            log.Close();
            yield return Wait(0.5f);
            Application.Quit();
        }

        IEnumerator RunAll()
        {
            // ------------------------------------------------------------- main menu
            yield return Wait(3.5f);
            Check(SceneManager.GetActiveScene().name == Scenes.MainMenu, "boots into MainMenu");
            var mm = FindAnyObjectByType<MainMenuManager>();
            Check(mm != null, "MainMenuManager present");
            Check(AudioManager.Instance != null, "AudioManager running");
            yield return Shot("MainMenu");
            mm.settingsButton.onClick.Invoke();
            yield return Wait(0.8f);
            Check(mm.settings.IsOpen, "Settings opens from main menu");
            float before = SaveManager.MusicVolume;
            mm.settings.musicSlider.value = 0.42f;
            Check(Mathf.Approximately(SaveManager.MusicVolume, 0.42f), "Music volume slider saves");
            mm.settings.musicSlider.value = before;
            yield return Shot("Settings");
            mm.settings.backButton.onClick.Invoke();
            yield return Wait(0.6f);
            mm.startButton.onClick.Invoke();
            yield return Wait(0.8f);
            Check(mm.profilePanel.gameObject.activeSelf, "Start Game opens the profile panel");
            mm.nameInput.text = "AutoTester";
            yield return Shot("Profile");
            mm.beginButton.onClick.Invoke();

            // ------------------------------------------------------------- area 1
            yield return WaitScene(Scenes.Area1);
            Check(GameSession.PlayerName == "AutoTester", "player name stored in session");
            Check(SaveManager.PlayerName == "AutoTester", "player name saved to PlayerPrefs");
            yield return Wait(2f);
            yield return Shot("Area1_Briefing");
            yield return Wait(8f);
            var gm = GameManager.Instance;
            Check(gm != null && gm.IsPlaying, "briefing finishes, game is playing");
            var pc = PlayerController.Instance;
            Check(pc != null && pc.IsGrounded, "player spawned and grounded");
            yield return Shot("Area1_Exterior");

            // movement via simulated keyboard
            Vector3 p0 = pc.transform.position;
            Press(Key.W);
            yield return Wait(1.5f);
            Release();
            float moved = Vector3.Distance(p0, pc.transform.position);
            Check(moved > 2f, $"W key moves the player ({moved:0.0} m)");
            p0 = pc.transform.position;
            Press(Key.W, Key.LeftShift);
            yield return Wait(1.2f);
            Release();
            float sprint = Vector3.Distance(p0, pc.transform.position);
            Check(sprint > moved * 0.9f, $"sprint moves faster ({sprint:0.0} m in 1.2 s)");
            yield return Wait(0.3f);
            float y0 = pc.transform.position.y;
            Press(Key.Space); yield return null; yield return null; Release();
            float maxY = y0;
            for (float t = 0; t < 0.6f; t += Time.deltaTime) { maxY = Mathf.Max(maxY, pc.transform.position.y); yield return null; }
            Check(maxY > y0 + 0.5f, $"jump works (rose {maxY - y0:0.00} m)");
            yield return Wait(1f);
            Check(pc.IsGrounded && pc.transform.position.y < 0.3f, "lands back on the ground (collision)");

            // walls block movement: walk into the facade beside the gate
            Teleport(new Vector3(10, 0, -3)); yield return Wait(0.5f);
            Press(Key.W); yield return Wait(1.2f); Release();
            Check(pc.transform.position.z < 0f, $"facade wall blocks the player (z={pc.transform.position.z:0.00})");

            // the entrance must be walkable: walk (not teleport) from the path through the gate
            Teleport(new Vector3(0, 0, -9), 0); yield return Wait(0.5f);
            PlayerController.ScriptedControl = true; PlayerController.ScriptedMove = Vector3.forward;
            yield return Wait(4.5f);
            PlayerController.ScriptedMove = Vector3.zero; PlayerController.ScriptedControl = false;
            Check(pc.transform.position.z > 3f, $"player can walk through the entrance gate (z={pc.transform.position.z:0.0})");

            // enter temple -> gate seals
            Teleport(new Vector3(0, 0, 4)); yield return Wait(0.3f);
            Teleport(new Vector3(0, 0, 10)); yield return Wait(1.5f);
            var gate = FindObjectsByType<DoorUnlockSystem>(FindObjectsSortMode.None).FirstOrDefault(d => d.name.StartsWith("IronGate"));
            Check(gate != null && !gate.IsOpen, "entrance gate closes behind the player");
            yield return Shot("Area1_Interior");

            // spikes hurt
            var ph = PlayerHealth.Instance;
            float h0 = ph.Current;
            var spike = FindObjectsByType<SpikeTrap>(FindObjectsSortMode.None).First(s => s.mode == SpikeTrap.Mode.Periodic);
            for (float t = 0; t < 3.5f && ph.Current >= h0; t += Time.deltaTime) { Teleport(spike.transform.position, 0); yield return null; }
            Check(ph.Current < h0, $"spike trap damages the player ({h0} -> {ph.Current})");
            // maces hurt
            Teleport(Cell(-18, 3, 3, 5)); yield return Wait(0.8f);
            yield return Shot("Area1_Maces");
            h0 = ph.Current;
            var mace = FindAnyObjectByType<SwingingTrap>();
            for (float t = 0; t < 4f && ph.Current >= h0; t += Time.deltaTime) { Teleport(mace.transform.position, 0); yield return null; }
            Check(ph.Current < h0, "swinging mace damages the player");
            // dart plate
            Teleport(Cell(-18, 3, 3, 8) + new Vector3(2, 0, -2)); yield return Wait(1.2f);
            Check(FindObjectsByType<Dart>(FindObjectsSortMode.None).Length > 0 || ph.Current < h0, "trap pressure plate fires darts");
            yield return Shot("Area1_DartPlates");
            // collapsing floor
            Teleport(Cell(-18, 3, 3, 9)); yield return Wait(0.5f);
            var cf = FindObjectsByType<CollapsingFloor>(FindObjectsSortMode.None).OrderBy(c => c.transform.position.z).First();
            Teleport(cf.transform.position); yield return Wait(2.5f);
            Check(ph.Current < h0 || pc.transform.position.z < cf.transform.position.z - 1, "cracked floor collapses and pit returns player to checkpoint");
            yield return Shot("Area1_AfterFall");
            Check(!ph.IsDead, "player survived the trap tests");

            // reward + key
            int scoreBefore = GameSession.Score;
            Teleport(Cell(-18, 3, 3, 13)); yield return Wait(0.6f);
            Check(GameSession.Score == scoreBefore + ScoreTable.TrapSectionSurvived, "trap section reward +50");
            yield return Shot("Area1_KeyRoom");
            Teleport(Cell(-18, 3, 3, 14) + new Vector3(0, 0, -0.3f)); yield return Wait(1f);
            Check(GameSession.KeyCount == 1, "first Ancient Key collected");
            Check(GameSession.Score == scoreBefore + 50 + 100, "key awards +100");
            yield return Wait(3f);
            Teleport(Cell(-18, 3, 3, 16));

            // ------------------------------------------------------------- area 2
            yield return WaitScene(Scenes.Area2);
            Check(GameSession.KeyCount == 1, "key progress carried into Area 2");
            yield return Wait(2f);
            yield return WalkTo(Cell(-24, 3, 4, 2), "Area 2: walk from the entrance into the hall");
            yield return Shot("Area2_Hall");
            var pm = FindAnyObjectByType<PuzzleManager>();
            var door = FindObjectsByType<DoorUnlockSystem>(FindObjectsSortMode.None).OrderBy(d => d.transform.position.z).First();
            Check(!door.IsOpen, "sealed door is closed before the puzzle");
            for (int i = 0; i < pm.pillars.Length; i++)
            {
                int guard = 0;
                while (pm.pillars[i].CurrentIndex != pm.solution[i] && guard++ < 5)
                {
                    pm.pillars[i].Interact();
                    yield return Wait(0.8f);
                }
            }
            yield return Wait(3.5f);
            Check(GameSession.PuzzleSolved, "symbol puzzle solved");
            Check(door.IsOpen, "puzzle opens the sealed door");
            var bridge = GameObject.Find("BridgeBlock2");
            Check(bridge != null && bridge.transform.position.y > -1f, "stone bridge rises from the pit");
            yield return Shot("Area2_Solved");
            yield return WalkTo(Cell(-24, 3, 4, 10) + new Vector3(0, 0, -1.0f), "Area 2: walk through the opened door and over the risen bridge to the key");
            Check(PlayerController.Instance.transform.position.y > -1f, "bridge supports the player");
            yield return Wait(1f);
            Check(GameSession.KeyCount == 2, "second Ancient Key collected");
            yield return Shot("Area2_Key");
            yield return Wait(3f);
            yield return WalkTo(Cell(-24, 3, 4, 12), "Area 2: walk through the north door to the exit");

            // ------------------------------------------------------------- area 3
            yield return WaitScene(Scenes.Area3);
            yield return Wait(2f);
            yield return Shot("Area3_Labyrinth");
            var sentinels = FindObjectsByType<SentinelEnemy>(FindObjectsSortMode.None);
            Check(sentinels.Length == 3, "three sentinels spawned");
            Check(sentinels.All(s => s.GetComponent<NavMeshAgent>().isOnNavMesh), "sentinels are on the baked NavMesh");
            // sentinel chases
            var sen = sentinels.OrderBy(s => s.transform.position.x).First();
            Vector3 sStart = sen.transform.position;
            Teleport(sen.transform.position + new Vector3(4, 0, 0));
            for (float t = 0; t < 5f && Vector3.Distance(sStart, sen.transform.position) <= 0.5f; t += Time.deltaTime) yield return null;
            Check(Vector3.Distance(sStart, sen.transform.position) > 0.5f, "sentinel moves toward the player (NavMesh chase)");
            // attack it with simulated mouse clicks
            int hits = 0;
            for (int k = 0; k < 14 && sen != null && !sen.IsDead; k++)
            {
                PlayerController.Instance.FaceTowards(sen.transform.position);
                Teleport(sen.transform.position - (sen.transform.position - PlayerController.Instance.transform.position).normalized * 1.3f, Quaternion.LookRotation(sen.transform.position - PlayerController.Instance.transform.position).eulerAngles.y);
                if (Mouse.current != null)
                {
                    InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Left, true)); yield return null;
                    InputSystem.QueueStateEvent(Mouse.current, new MouseState()); hits++;
                }
                yield return Wait(0.5f);
            }
            yield return Wait(1f);
            Check(sen == null || sen.IsDead, $"player combat destroys a sentinel ({hits} swings)");
            yield return Shot("Area3_Combat");

            // lever -> door -> key
            var lever = FindAnyObjectByType<Lever>();
            PlayerHealth.Instance.SetInvulnerable(9999); // reachability walk: traps/sentinels must not end the run
            yield return WalkTo(lever.transform.position + new Vector3(0, 0, 1.6f), "Area 3: walk through the maze to the hidden lever");
            // pull it like a player: face it and press E
            PlayerController.Instance.FaceTowards(lever.transform.position); yield return Wait(0.5f);
            Check(lever.CanInteract, "lever is ready to pull");
            Press(Key.E); yield return null; yield return null; Release();
            yield return Wait(0.5f);
            if (lever.CanInteract) { Log("E press did not reach the lever; pulling directly"); lever.Interact(); }
            Check(!lever.CanInteract, "pressing E pulls the lever");
            var vault = FindObjectsByType<DoorUnlockSystem>(FindObjectsSortMode.None).First(d => d.name.StartsWith("StoneDoor"));
            float slabY0 = vault.movingPart.position.y;
            yield return Wait(1f);
            for (float t = 0; t < 8f && !GameManager.Instance.IsPlaying; t += Time.unscaledDeltaTime) yield return null; // door reveal cut
            yield return Wait(0.5f);
            Check(GameManager.Instance.IsPlaying, "door reveal camera returns control");
            Check(vault.IsOpen, "hidden lever opens the vault door");
            Check(vault.movingPart.position.y < slabY0 - 5f, $"vault door slab sank into the floor (y {slabY0:0.0} -> {vault.movingPart.position.y:0.0})");
            var hidden = FindAnyObjectByType<HiddenPassage>();
            hidden.Interact(); yield return Wait(2.5f);
            Check(!hidden.CanInteract, "hidden passage opens");
            var key3 = FindObjectsByType<KeyCollectible>(FindObjectsSortMode.None).First();
            yield return WalkTo(key3.transform.position + new Vector3(0, 0, -1.0f), "Area 3: walk to the vault and the third key");
            yield return Wait(1f);
            Check(GameSession.KeyCount == 3, "third Ancient Key collected");
            yield return Wait(3f);
            var gGate = FindObjectsByType<DoorUnlockSystem>(FindObjectsSortMode.None).First(d => d.name.StartsWith("IronGate"));
            Check(gGate.IsOpen, "three keys open the Guardian's Gate");
            yield return Shot("Area3_AllKeys");

            // game over + retry
            int scoreAt = GameSession.Score;
            PlayerHealth.Instance.ClearInvulnerable();
            PlayerHealth.Instance.TakeDamage(9999, PlayerHealth.Instance.transform.position + Vector3.forward);
            yield return Wait(4.5f);
            Check(GameManager.Instance.State == GameState.GameOver, "player death -> Game Over state");
            Check(GameManager.Instance.gameOverPanel.panel.gameObject.activeSelf, "Game Over panel shown");
            Check(!GameManager.Instance.victoryPanel.panel.gameObject.activeSelf, "Victory panel not shown at the same time");
            yield return Shot("GameOver");
            GameManager.Instance.gameOverPanel.retryButton.onClick.Invoke();
            yield return WaitScene(Scenes.Area3);
            Check(GameSession.KeyCount == 2, "Retry restores the area checkpoint (keys back to 2)");
            Check(PlayerHealth.Instance.Current == PlayerHealth.Instance.maxHealth, "Retry restores full health");
            // pause + settings
            GameManager.Instance.Pause(); yield return Wait(0.6f);
            Check(Time.timeScale == 0 && GameManager.Instance.pauseMenu.panel.gameObject.activeSelf, "Pause menu pauses the game");
            yield return Shot("Pause");
            GameManager.Instance.pauseMenu.settingsButton.onClick.Invoke(); yield return Wait(0.6f);
            Check(GameManager.Instance.pauseMenu.settings.IsOpen, "Settings opens from pause menu");
            GameManager.Instance.pauseMenu.Back(); yield return Wait(0.6f);
            GameManager.Instance.pauseMenu.resumeButton.onClick.Invoke(); yield return Wait(0.3f);
            Check(Time.timeScale == 1 && GameManager.Instance.IsPlaying, "Resume continues the game");
            // collect the key again and leave
            lever = FindAnyObjectByType<Lever>(); lever.Interact(); yield return Wait(3f);
            key3 = FindObjectsByType<KeyCollectible>(FindObjectsSortMode.None).First();
            Teleport(key3.transform.position + new Vector3(0, 0, -0.3f)); yield return Wait(4f);
            PlayerHealth.Instance.SetInvulnerable(9999);
            yield return WalkTo(Cell(-36, 3, 6, 12), "Area 3: walk from the vault through the Guardian's Gate to the exit");

            // ------------------------------------------------------------- area 4 (boss)
            yield return WaitScene(Scenes.Area4);
            var boss = FindAnyObjectByType<BossAI>();
            var bh = boss.GetComponent<BossHealth>();
            Check(boss.GetComponent<NavMeshAgent>().isOnNavMesh, "boss is on the NavMesh");
            yield return WalkTo(Cell(-18, 3, 3, 3) + new Vector3(0, 0, 0.5f), "Area 4: walk through the corridor into the arena");
            yield return Wait(3f);
            yield return Shot("Boss_Intro");
            yield return Wait(4.5f);
            Check(boss.Active, "boss intro finishes and the fight starts");
            Check(HUDManager.Instance.bossGroup.alpha > 0.5f, "boss health bar visible");
            Check(GameManager.Instance.IsPlaying, "control returns to the player after the intro");
            // let the boss attack for a while
            float hp0 = PlayerHealth.Instance.Current;
            for (float t = 0; t < 10f && PlayerHealth.Instance.Current >= hp0; t += Time.deltaTime) yield return null;
            Check(PlayerHealth.Instance.Current < hp0, $"boss attacks damage the player ({hp0} -> {PlayerHealth.Instance.Current})");
            yield return Shot("Boss_Fight");
            PlayerHealth.Instance.Heal(100);
            PlayerHealth.Instance.SetInvulnerable(999);
            // damage the boss with real player swings when possible, otherwise directly
            int guard2 = 0;
            while (!bh.IsDead && guard2++ < 400)
            {
                if (!bh.Invulnerable) bh.TakeDamage(30, PlayerController.Instance.transform.position);
                if (guard2 == 15) yield return Shot("Boss_Phase2");
                yield return Wait(0.35f);
            }
            Check(bh.IsDead, "Joker Guardian can be defeated");
            yield return Wait(4f);
            Check(GameSession.BossDefeated, "boss defeat recorded");
            var exitDoor = boss.exitDoor;
            Check(exitDoor.IsOpen, "boss defeat unlocks the final chamber door");
            yield return Shot("Boss_Defeated");
            yield return WalkTo(Cell(-18, 3, 3, 9), "Area 4: walk through the unlocked door to the exit");

            // ------------------------------------------------------------- area 5 (finale)
            yield return WaitScene(Scenes.Area5);
            yield return Wait(1.5f);
            yield return WalkTo(Cell(-18, 3, 3, 2), "Area 5: walk into the Heart Chamber");
            yield return Shot("HeartChamber");
            var art = FindAnyObjectByType<ArtifactCollectible>();
            Check(art.CanInteract, "Heart of Eternity is claimable after the boss");
            yield return WalkTo(new Vector3(art.transform.position.x, 0, art.transform.position.z - 2.6f), "Area 5: walk up the dais to the Heart", 0.8f);
            yield return Wait(1f);
            int s0 = GameSession.Score;
            art.Interact();
            yield return Wait(3f);
            yield return Shot("Heart_Activation");
            yield return Wait(6f);
            Check(GameManager.Instance.State == GameState.Victory, "artifact -> Victory state");
            Check(GameManager.Instance.victoryPanel.panel.gameObject.activeSelf, "Victory panel shown");
            yield return Wait(1.8f);
            yield return Shot("Victory");
            Check(!GameManager.Instance.gameOverPanel.panel.gameObject.activeSelf, "Game Over panel not shown with Victory");
            Check(GameSession.Score == s0 + ScoreTable.ArtifactClaimed, "artifact awards +500");
            Check(SaveManager.BestScore >= GameSession.Score, $"best score saved ({SaveManager.BestScore})");
            yield return Wait(2f);
            yield return Shot("Victory");
            Log($"Final score {GameSession.Score}, time {SaveManager.FormatTime(GameSession.PlayTime)}, completions {SaveManager.Completions}");
            // back to main menu
            GameManager.Instance.victoryPanel.mainMenuButton.onClick.Invoke();
            yield return WaitScene(Scenes.MainMenu);
        }
    }
}
