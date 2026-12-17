using System;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Point values awarded for each scoring action (see README for the full table).</summary>
    public static class ScoreTable
    {
        public static readonly int[] KeyPoints = { 100, 150, 200 };
        public const int PuzzleSolved = 150;
        public const int TrapSectionSurvived = 50;
        public const int EnemyDefeated = 25;
        public const int BossDefeated = 500;
        public const int ArtifactClaimed = 500;
    }

    /// <summary>
    /// Holds the state of the current expedition (one play-through). It survives scene loads because it is static.
    /// A snapshot is taken when each area starts so that "Retry"/"Restart" puts the player back at the start
    /// of the area with exactly the progress they had when they entered it.
    /// </summary>
    public static class GameSession
    {
        public static bool Active { get; private set; }
        public static string PlayerName = "Explorer";
        public static int Score { get; private set; }
        public static readonly bool[] Keys = new bool[3];
        public static bool PuzzleSolved;
        public static bool BossDefeated;
        public static bool ArtifactClaimed;
        public static float PlayTime;
        public static bool IntroShown;

        public static event Action ScoreChanged;
        public static event Action<int> KeyCollected;
        public static event Action<string, int> PointsAwarded;

        struct Snapshot
        {
            public int score; public bool[] keys; public bool puzzle, boss; public float time;
        }
        static Snapshot checkpoint;

        public static int KeyCount
        {
            get { int c = 0; foreach (var k in Keys) if (k) c++; return c; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Active = false; ScoreChanged = null; KeyCollected = null; PointsAwarded = null;
        }

        /// <summary>Starts a brand new expedition.</summary>
        public static void NewRun(string playerName)
        {
            Active = true;
            PlayerName = string.IsNullOrWhiteSpace(playerName) ? "Explorer" : playerName.Trim();
            Score = 0;
            for (int i = 0; i < Keys.Length; i++) Keys[i] = false;
            PuzzleSolved = BossDefeated = ArtifactClaimed = false;
            PlayTime = 0f;
            IntroShown = false;
            SaveCheckpoint();
        }

        /// <summary>Used when a gameplay scene is played directly from the editor: grants the progress earlier areas would have given.</summary>
        public static void EnsureForLevel(int levelIndex)
        {
            if (Active) return;
            NewRun(SaveManager.PlayerName);
            IntroShown = levelIndex > 1;
            if (levelIndex > 1) { Keys[0] = true; Score += ScoreTable.KeyPoints[0]; }
            if (levelIndex > 2) { Keys[1] = true; PuzzleSolved = true; Score += ScoreTable.KeyPoints[1] + ScoreTable.PuzzleSolved; }
            if (levelIndex > 3) { Keys[2] = true; Score += ScoreTable.KeyPoints[2]; }
            if (levelIndex > 4) { BossDefeated = true; Score += ScoreTable.BossDefeated; }
            SaveCheckpoint();
        }

        public static void SaveCheckpoint()
        {
            checkpoint = new Snapshot { score = Score, keys = (bool[])Keys.Clone(), puzzle = PuzzleSolved, boss = BossDefeated, time = PlayTime };
        }

        public static void RestoreCheckpoint()
        {
            if (checkpoint.keys == null) return;
            Score = checkpoint.score;
            Array.Copy(checkpoint.keys, Keys, Keys.Length);
            PuzzleSolved = checkpoint.puzzle;
            BossDefeated = checkpoint.boss;
            ArtifactClaimed = false;
            PlayTime = checkpoint.time;
            ScoreChanged?.Invoke();
        }

        public static void AddScore(int points, string reason)
        {
            Score += points;
            ScoreChanged?.Invoke();
            PointsAwarded?.Invoke(reason, points);
        }

        public static void CollectKey(int index)
        {
            if (index < 0 || index >= Keys.Length || Keys[index]) return;
            Keys[index] = true;
            AddScore(ScoreTable.KeyPoints[index], "Ancient Key");
            KeyCollected?.Invoke(index);
        }

        public static void EndRun()
        {
            Active = false;
        }
    }
}
