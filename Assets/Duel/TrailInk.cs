using UnityEngine;
using UnityEngine.UI;

namespace CloudDuel
{
    // A short, tapered silk stroke centred on the palm's actual hit point.
    public sealed class TrailInk : MaskableGraphic
    {
        private const float Life = .24f;
        private readonly Vector2[] points = new Vector2[24];
        private readonly float[] times = new float[24];
        private int count;
        private float now;

        public void Record(bool fresh, Vector2 point, bool connected, float clock)
        {
            now = clock;
            int before = count;
            while (count > 0 && clock - times[count - 1] > Life) count--;
            if (fresh && !connected) count = 0;
            if (fresh && (count == 0 || (points[0] - point).sqrMagnitude > 25))
            {
                count = Mathf.Min(times.Length, count + 1);
                System.Array.Copy(points, 0, points, 1, count - 1);
                System.Array.Copy(times, 0, times, 1, count - 1);
                points[0] = point;
                times[0] = clock;
            }
            if (before > 0 || count > 0) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (count < 2) return;
            for (int i = 0; i < count; ++i)
            {
                float k = 1 - (now - times[i]) / Life;
                Vector2 tangent = points[Mathf.Max(0, i - 1)] - points[Mathf.Min(count - 1, i + 1)];
                Vector2 flank = Vector2.Perpendicular(tangent.normalized) * (k * 19);
                Color transparent = color;
                transparent.a = 0;
                Color tint = Color.Lerp(color, Color.white, .39f);
                tint.a = .71f * k;
                mesh.AddVert(points[i] - flank, transparent, Vector2.zero);
                mesh.AddVert(points[i], tint, Vector2.zero);
                mesh.AddVert(points[i] + flank, transparent, Vector2.zero);
                if (i == 0) continue;
                int start = (i - 1) * 3;
                for (int col = 0; col < 2; col++)
                {
                    int a = start + col;
                    mesh.AddTriangle(a, a + 1, a + 3);
                    mesh.AddTriangle(a + 1, a + 4, a + 3);
                }
            }
        }
    }
}
