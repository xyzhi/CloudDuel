using UnityEngine;
using UnityEngine.UI;

namespace CloudDuel
{
    public sealed class SpiritOrb : MonoBehaviour
    {
        public RectTransform core;
        public GameObject focus;
        public CanvasGroup opacity;
        public RectTransform PositionRoot => (RectTransform)transform;
        public Vector2 Position => PositionRoot.anchoredPosition;
        private float hitAt = float.NegativeInfinity;

        public void ResetOrb()
        {
            hitAt = float.NegativeInfinity;
            opacity.alpha = 1;
            core.localScale = Vector3.one;
            focus.SetActive(false);
        }

        public void Burst(float clock) => hitAt = clock;

        public void Display(int number, int next, float clock)
        {
            bool current = number == next;
            if (focus.activeSelf != current) focus.SetActive(current);
            if (number < next)
            {
                float t = Mathf.Clamp01((clock - hitAt) / .16f);
                opacity.alpha = 1 - t;
                core.localScale = Vector3.one * (1.13f + t * .6f);
                return;
            }
            float pulse = .5f + .5f * Mathf.Sin(5 * clock);
            float scale = current ? 1.14f + .09f * pulse : .96f + .017f * Mathf.Sin(clock * 2 + number);
            core.localScale = Vector3.one * scale;
            opacity.alpha = current ? 1 : .87f;
        }
    }
}
