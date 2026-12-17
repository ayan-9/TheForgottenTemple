using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>
    /// Ancient symbol puzzle: the mural above the sealed door shows four symbols. Rotate each pillar so the
    /// pillars (left to right) match the mural. Each pillar's lamp glows cyan when it is correct.
    /// Solving opens the sealed door and raises the stone bridge to the Second Ancient Key.
    /// </summary>
    public class PuzzleManager : MonoBehaviour
    {
        public SymbolPillar[] pillars;
        public int[] solution = { 2, 0, 3, 1 };
        public MonoBehaviour[] onSolved; // ITriggerable: door, rising platforms
        public Light muralLight;
        [TextArea] public string objectiveAfter = "Cross the risen bridge and claim the Second Ancient Key";

        bool solved;

        void Start()
        {
            foreach (var p in pillars) p.manager = this;
            if (GameSession.PuzzleSolved) { Solve(true); return; }
            Refresh();
        }

        public void OnPillarChanged()
        {
            if (solved) return;
            Refresh();
            for (int i = 0; i < pillars.Length; i++) if (pillars[i].CurrentIndex != solution[i]) return;
            Solve(false);
        }

        void Refresh()
        {
            for (int i = 0; i < pillars.Length; i++) pillars[i].SetLamp(pillars[i].CurrentIndex == solution[i], false);
        }

        void Solve(bool silent)
        {
            solved = true;
            foreach (var p in pillars) { p.Locked = true; p.SetLamp(true, true); }
            if (!silent)
            {
                GameSession.PuzzleSolved = true;
                GameSession.AddScore(ScoreTable.PuzzleSolved, "Ancient Puzzle Solved");
                AudioManager.Instance.Play("PuzzleSolved");
                ThirdPersonCamera.Shake(0.1f, 2f);
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.Notify("The ancient mechanism awakens!", UIStyle.Cyan);
                    GameManager.Instance.SetObjective(objectiveAfter);
                }
            }
            foreach (var m in onSolved) (m as ITriggerable)?.Trigger();
            if (muralLight) StartCoroutine(Pulse());
        }

        IEnumerator Pulse()
        {
            float baseI = muralLight.intensity;
            for (float t = 0; t < 2f; t += Time.deltaTime)
            {
                muralLight.intensity = baseI * (1 + 3 * Mathf.Sin(t / 2f * Mathf.PI));
                yield return null;
            }
            muralLight.color = UIStyle.Gold;
            muralLight.intensity = baseI;
        }
    }
}
