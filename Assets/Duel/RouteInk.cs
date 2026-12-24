using UnityEngine;
using UnityEngine.UI;

namespace CloudDuel
{
    public sealed class RouteInk : MaskableGraphic
    {
        public SpiritOrb[] nodes;
        public bool closed;
        private const int Segments = 12;
        private int completed;

        public void Advance(int value)
        {
            if (completed == value) return;
            completed = value;
            SetVerticesDirty();
        }

        private Vector2 Point(int i)
        {
            int n = nodes.Length;
            int index = closed ? (i + n) % n : Mathf.Clamp(i, 0, n - 1);
            return nodes[index].Position;
        }

        private Vector2 Curve(int i, float t)
        {
            Vector2 a = Point(i - 1), b = Point(i), c = Point(i + 1), d = Point(i + 2);
            return Vector2.Lerp(b, c, t * t * (3 - 2 * t))
                + .5f * t * (1 - t) * ((1 - t) * (c - a) - t * (d - b));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (nodes == null || nodes.Length < 2) return;
            int length = closed ? nodes.Length : nodes.Length - 1;
            for (int i = 0; i < length; i++)
            {
                bool lit = i + 1 < completed || completed == nodes.Length;
                bool next = i + 1 == completed;
                Color glow = color;
                glow.a = lit ? .81f : next ? .86f : .46f;
                Color core = Color.Lerp(glow, Color.white, lit ? .81f : .44f);
                core.a = lit || next ? .97f : .56f;
                Color edge = glow;
                edge.a = 0;
                int strip = mesh.currentVertCount;
                for (int k = 0; k <= Segments; ++k)
                {
                    float t = k / (float)Segments;
                    Vector2 pos = Curve(i, t);
                    Vector2 side = Vector2.Perpendicular((Curve(i, t + .01f) - Curve(i, t - .01f)).normalized);
                    float half = lit ? 13 : next ? 10 : 5;
                    mesh.AddVert(pos - side * half, edge, Vector2.zero);
                    mesh.AddVert(pos - side * 2.8f, glow, Vector2.zero);
                    mesh.AddVert(pos, core, Vector2.zero);
                    mesh.AddVert(pos + side * 2.8f, glow, Vector2.zero);
                    mesh.AddVert(pos + side * half, edge, Vector2.zero);
                    if (k > 0)
                    {
                        for (int j = 0; j < 4; ++j)
                        {
                            int a = strip + 5 * k + j;
                            mesh.AddTriangle(a - 5, a - 4, a);
                            mesh.AddTriangle(a - 4, a + 1, a);
                        }
                    }
                    if (k != Segments || lit) continue;
                    pos = Curve(i, .5f);
                    side = Vector2.Perpendicular((Curve(i, .51f) - Curve(i, .49f)).normalized);
                    Vector2 forward = new Vector2(side.y, -side.x);
                    float size = next ? 10 : 6;
                    Color arrow = next ? new Color(1, .93f, .65f, 1) : Color.white;
                    int n = mesh.currentVertCount;
                    mesh.AddVert(pos + forward * size * 1.1f, arrow, Vector2.zero);
                    mesh.AddVert(pos - forward * size + side * size * .78f, arrow, Vector2.zero);
                    mesh.AddVert(pos - forward * size * .45f, arrow, Vector2.zero);
                    mesh.AddVert(pos - forward * size - side * size * .78f, arrow, Vector2.zero);
                    mesh.AddTriangle(n, n + 1, n + 2);
                    mesh.AddTriangle(n, n + 2, n + 3);
                }
            }
        }
    }
}
