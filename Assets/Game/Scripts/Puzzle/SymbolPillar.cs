using System.Collections;
using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>
    /// Rotating stone pillar with an ancient symbol on each of its four faces. Each use turns it 90 degrees.
    /// Face k of the rotor shows symbol k; the face pointing at the player (local -Z) is the current symbol.
    /// </summary>
    public class SymbolPillar : MonoBehaviour, IInteractable
    {
        public Transform rotor;
        public Light lampLight;
        public Renderer lampRenderer;
        public int startIndex;
        public PuzzleManager manager;

        public int CurrentIndex { get; private set; }
        public bool Locked { get; set; }
        bool turning;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock mpb;

        void Awake()
        {
            CurrentIndex = startIndex;
            rotor.localRotation = Quaternion.Euler(0, -90f * CurrentIndex, 0);
            mpb = new MaterialPropertyBlock();
        }

        public string Prompt => "Rotate the symbol pillar";
        public bool CanInteract => !Locked && !turning;

        public void Interact()
        {
            if (!CanInteract) return;
            StartCoroutine(Turn());
        }

        IEnumerator Turn()
        {
            turning = true;
            AudioManager.Instance.PlayAt("PuzzleClick", transform.position);
            AudioManager.Instance.PlayAt("DoorOpen", transform.position, 0.35f, 1.6f);
            var from = rotor.localRotation;
            CurrentIndex = (CurrentIndex + 1) % 4;
            var to = Quaternion.Euler(0, -90f * CurrentIndex, 0);
            for (float t = 0; t < 0.55f; t += Time.deltaTime)
            {
                rotor.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t / 0.55f));
                yield return null;
            }
            rotor.localRotation = to;
            turning = false;
            if (manager) manager.OnPillarChanged();
        }

        public void SetLamp(bool correct, bool solved)
        {
            Color c = solved ? UIStyle.Gold : (correct ? UIStyle.Cyan : UIStyle.Amber * 0.6f);
            if (lampLight) { lampLight.color = c; lampLight.intensity = correct || solved ? 3f : 0.8f; }
            if (lampRenderer)
            {
                lampRenderer.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionId, c * (correct || solved ? 4f : 0.8f));
                lampRenderer.SetPropertyBlock(mpb);
            }
        }
    }
}
