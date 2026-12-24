using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CloudDuel
{
    public sealed class SpiritPalm : MonoBehaviour
    {
        public RawImage surface;
        public CanvasGroup opacity;
        public TrailInk trace;
        public TextMeshProUGUI pushLabel;
        public PromptEcho pushEcho;
        private float nextEcho;
        private Vector2 labelOffset;
        private const float PulseScale = 1.18f;
        private readonly Vector4[] joints = new Vector4[21];
        private Material spirit;
        private static readonly int Joint = Shader.PropertyToID("_Joint");
        private static readonly int Energy = Shader.PropertyToID("_Energy");

        private void Awake()
        {
            spirit = new Material(surface.material);
            surface.material = spirit;
            labelOffset = pushLabel.rectTransform.anchoredPosition;
        }

        public void Display(PalmTrack hand, float clock, bool show, bool charging)
        {
            bool visible = show && hand.Visible(clock);
            bool prompt = charging && visible;
            if (pushLabel.gameObject.activeSelf != prompt) pushLabel.gameObject.SetActive(prompt);
            float fade = visible ? 1 - Mathf.InverseLerp(.065f, PalmTrack.Hold, clock - hand.Seen) : 0;
            // A shared parent pulses at 2 Hz even between webcam samples. The
            // gesture detector continues to use the unscaled landmark positions.
            float pulse = prompt ? .5f + .5f * Mathf.Sin(clock * 4 * Mathf.PI) : 0;
            float scale = Mathf.Lerp(1, PulseScale, pulse);
            transform.localScale = Vector3.one * scale;
            opacity.alpha = fade * (prompt ? .70f + .30f * pulse : 1);
            if (prompt)
            {
                if (clock >= nextEcho)
                {
                    pushEcho.Play(pushLabel.text, clock);
                    nextEcho = clock + 1;
                }
                pushEcho.Display(clock);
                var bounds = ((RectTransform)transform.parent).rect;
                var label = pushLabel.rectTransform;
                Vector2 offset = labelOffset;
                Vector2 limits = (bounds.size - label.rect.size * PulseScale) * .5f;
                if (Mathf.Abs(hand.Cursor.x + offset.x * PulseScale) > limits.x)
                    offset.x = -offset.x;
                offset.y = (Mathf.Clamp(hand.Cursor.y + offset.y * scale, -limits.y, limits.y) - hand.Cursor.y) / scale;
                label.anchoredPosition = offset;
            }
            else if (!charging) nextEcho = 0;
            if (hand.Fresh && visible)
            {
                ((RectTransform)transform).anchoredPosition = hand.Cursor;
                float size = Vector2.Distance(hand.Shape[0], hand.Shape[9]);
                float unit = Mathf.Clamp(size, 55, 108);
                for (int i = 0; i < joints.Length; i++)
                {
                    Vector2 p = hand.Shape[i];
                    joints[i] = new Vector4(p.x, p.y, 0, 0);
                }
                spirit.SetVectorArray(Joint, joints);
                spirit.SetVector(Energy, new Vector4(unit, charging && hand.Open ? 1 : 0, 0, 0));
            }
            trace.Record(visible && hand.Fresh, hand.Cursor, hand.Connected, clock);
        }

        private void OnDestroy()
        {
            if (spirit) Destroy(spirit);
        }
    }
}
