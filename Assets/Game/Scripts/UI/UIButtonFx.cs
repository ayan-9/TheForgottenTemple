using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ForgottenTemple
{
    /// <summary>Hover scale, glow and click/hover sounds for every menu button (added by the scene builder).</summary>
    public class UIButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Image glow;
        Vector3 baseScale = Vector3.one;
        float target = 1f;
        Button button;

        void Awake()
        {
            baseScale = transform.localScale;
            button = GetComponent<Button>();
            if (button) button.onClick.AddListener(() => AudioManager.Instance.Play("UIClick", 0.8f));
            if (glow) glow.canvasRenderer.SetAlpha(0);
        }

        void OnDisable()
        {
            target = 1f; transform.localScale = baseScale;
            if (glow) glow.canvasRenderer.SetAlpha(0);
        }

        public void OnPointerEnter(PointerEventData e) => Hover(true);
        public void OnPointerExit(PointerEventData e) => Hover(false);

        void Hover(bool on)
        {
            if (button != null && !button.interactable) return;
            target = on ? 1.06f : 1f;
            if (glow) glow.CrossFadeAlpha(on ? 1 : 0, 0.15f, true);
            if (on) AudioManager.Instance.Play("UIHover", 0.5f);
        }

        void Update()
        {
            transform.localScale = Vector3.Lerp(transform.localScale, baseScale * target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        }
    }
}
