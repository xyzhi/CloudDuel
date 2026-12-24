using System;
using UnityEngine;

namespace CloudDuel
{
    // The play field is in reference pixels, centred on a canvas 1080 units tall.
    public sealed class PalmTrack
    {
        public const float Hold = 0.10f;
        public readonly Vector2[] Shape = new Vector2[21];
        public Vector2 Center { get; private set; }
        public Vector2 Cursor { get; private set; }
        public Vector2 Previous { get; private set; }
        public float Size { get; private set; }
        public float Span { get; private set; }
        public float Height { get; private set; }
        public float Seen { get; private set; } = float.NegativeInfinity;
        public bool Fresh { get; private set; }
        public bool Open { get; private set; }
        public bool Connected { get; private set; }
        public bool Visible(float now) => now - Seen <= Hold;

        public void BeginFrame() => Fresh = false;

        public void Forget()
        {
            Fresh = false;
            Connected = false;
            Seen = float.NegativeInfinity;
        }

        public static Vector2 FindCenter(Vector2[] points)
        {
            return (points[0] * 2 + points[5] + points[9] + points[13] + points[17]) / 6;
        }

        public void Sample(Vector2[] points, float now, float reach)
        {
            Vector2 center = FindCenter(points);
            float width = Vector2.Distance(points[5], points[17]);
            float height = Vector2.Distance(points[0], points[9]);
            if (!(width > .012f && height > .015f && width < 1 && height < 1))
                return;

            float gap = now - Seen;
            Vector2 cursor = center * (1080 * reach);
            Connected = gap < .145f && Vector2.Distance(cursor, Cursor) < 290;
            Previous = Connected ? Cursor : cursor;
            // Keep a fast sweep responsive but damp finger and palm jitter at rest.
            float blend = Connected ? Mathf.Lerp(.49f, .98f, (cursor - Cursor).magnitude / 56) : 1;
            Cursor = Vector2.Lerp(Previous, cursor, blend);
            Center = center;
            Span = width;
            Height = height;
            Size = .45f * width + .55f * height;
            float scale = Mathf.Clamp(Size * 570, 63, 105) / Size;
            for (int i = 0; i < Shape.Length; ++i)
                Shape[i] = Vector2.Lerp(Shape[i], (points[i] - center) * scale, Connected ? .64f : 1);

            int extended = 0;
            for (int tip = 8; tip <= 20; tip += 4)
            {
                float reachFromWrist = Vector2.Distance(points[tip], points[0]);
                float knuckleDistance = Vector2.Distance(points[tip - 3], points[0]);
                if (reachFromWrist > knuckleDistance * 1.31f)
                    extended++;
            }
            Open = extended >= 3 && width > height * .34f && height > width * .43f;
            Seen = now;
            Fresh = true;
        }
    }

    // A single camera gives relative depth. Require independent growth along both
    // palm axes to reject a flat sweep, a twist or simply spreading the fingers.
    public sealed class PalmPush
    {
        private struct Sample
        {
            public float time, width, height, size;
            public Vector2 center;
        }

        private readonly Sample[] history = new Sample[48];
        private int head, count, confirming;

        public void Reset()
        {
            count = 0;
            head = 0;
            confirming = 0;
        }

        public bool Read(PalmTrack hand, float now, float growth)
        {
            if (!hand.Fresh)
            {
                if (!hand.Visible(now)) Reset();
                return false;
            }
            if (!hand.Open || !hand.Connected)
                Reset();
            if (!hand.Open)
                return false;

            var sample = new Sample
            {
                time = now, width = hand.Span, height = hand.Height,
                size = hand.Size, center = hand.Center
            };
            bool expanding = false;
            for (int i = 0; i < count; ++i)
            {
                var past = history[(head + history.Length - 1 - i) % history.Length];
                float elapsed = now - past.time;
                if (elapsed > .56f) break;
                if (elapsed < .085f || i < 1) continue;
                if (sample.size < past.size * (1 + growth)) continue;
                if (sample.width < past.width * 1.095f || sample.height < past.height * 1.095f)
                    continue;
                if (Vector2.Distance(past.center, sample.center) > Mathf.Max(.18f, past.size * 2.1f))
                    continue;
                expanding = true;
                break;
            }
            history[head] = sample;
            head = (head + 1) % history.Length;
            count = Math.Min(count + 1, history.Length);
            confirming = expanding ? confirming + 1 : 0;
            return confirming >= 2;
        }
    }
}
