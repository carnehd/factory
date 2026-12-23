using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Quadro onde se traça o perfil do torno ou do molde do forno. É espelhado, porque a peça é redonda.</summary>
    public sealed class ProfileCanvas : VisualElement
    {
        const int Rows = ToolStep.ProfilePoints;
        const float Pad = 14;
        static readonly Color wood = new Color(0.82f, 0.64f, 0.42f), glass = new Color(0.5f, 0.74f, 0.78f), line = new Color(0.09f, 0.23f, 0.37f, 0.13f), dot = new Color(0.09f, 0.23f, 0.37f), guideColor = new Color(0.184f, 0.49f, 0.82f);

        readonly ToolStep step;
        readonly float[] guide;
        readonly Action changed, begin, end;
        readonly bool dark;
        Vector2 last;
        int startRow;
        float startRadius;
        bool stroke;

        public ProfileCanvas(ToolStep step, float[] guide, Action changed, Action begin = null, Action end = null)
        {
            this.step = step;
            this.guide = guide;
            this.changed = changed;
            (this.begin, this.end) = (begin, end);
            // Na Oficina o quadro é escuro e estreito.
            dark = begin != null;
            name = "profile-canvas";
            AddToClassList("profile");
            generateVisualContent += Draw;
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                begin?.Invoke();
                this.CapturePointer(e.pointerId);
                last = e.localPosition;
                stroke = false;
                startRow = NearestRow(last.y);
                startRadius = RadiusOf(last.x);
                Set(startRow, startRadius, e.shiftKey);
                Apply();
                e.StopPropagation();
            });
            RegisterCallback<PointerMoveEvent>(e => { if (this.HasPointerCapture(e.pointerId)) Move(e.localPosition, e.shiftKey); });
            RegisterCallback<PointerUpEvent>(e =>
            {
                if (!this.HasPointerCapture(e.pointerId)) return;
                this.ReleasePointer(e.pointerId);
                end?.Invoke();
            });
        }

        /// <summary>Sítio de um ponto do perfil: altura e raio, de 0 a 1.</summary>
        public Vector2 At(float height, float radius)
        {
            var r = contentRect;
            return new Vector2(r.center.x + radius * (r.width / 2 - Pad), r.yMax - Pad - height * (r.height - 2 * Pad));
        }

        float RowAt(float y) { float bottom = At(0, 0).y, top = At(1, 0).y; return (bottom - y) / (bottom - top) * (Rows - 1); }
        int NearestRow(float y) => Mathf.Clamp(Mathf.RoundToInt(RowAt(y)), 0, Rows - 1);
        float RadiusOf(float x) => Mathf.Abs(x - At(0, 0).x) / (At(0, 1).x - At(0, 0).x);

        void Set(int row, float radius, bool fine)
        {
            float s = fine ? 0.01f : 0.05f;
            step.Radii[row] = Mathf.Clamp(Mathf.Round(radius / s) * s, row == 0 || row == Rows - 1 ? 0 : ToolStep.MinRadius, 1);
        }

        void Move(Vector2 p, bool fine)
        {
            if (!stroke)
            {
                if (Mathf.Abs(RowAt(p.y) - startRow) < 0.6f)
                {
                    // Ainda na mesma altura: é só um ponto a ser puxado para o lado.
                    Set(startRow, RadiusOf(p.x), fine);
                    last = p;
                    Apply();
                    return;
                }
                stroke = true;
                Set(startRow, startRadius, fine);
            }
            // Cada altura fica com o raio que o traço tinha ao passar por ela.
            float a = RowAt(last.y), b = RowAt(p.y);
            for (int i = 0; i < Rows; i++)
                if ((i - a) * (i - b) <= 0 && Mathf.Abs(b - a) > 1e-4f) Set(i, RadiusOf(Mathf.Lerp(last.x, p.x, (i - a) / (b - a))), fine);
                // O traço pode parar um pouco antes da linha seguinte, sobretudo nas pontas.
                else if ((i - b) * (b - a) > 0 && Mathf.Abs(i - b) < 0.2f) Set(i, RadiusOf(p.x), fine);
            last = p;
            Apply();
        }

        void Apply() { MarkDirtyRepaint(); changed(); }

        void Draw(MeshGenerationContext c)
        {
            var g = c.painter2D;
            const int n = 96;
            g.lineWidth = 1;
            g.strokeColor = dark ? new Color(1, 1, 1, 0.14f) : line;
            for (int i = 0; i < Rows; i++)
            {
                g.BeginPath();
                g.MoveTo(At(i / (Rows - 1f), -1));
                g.LineTo(At(i / (Rows - 1f), 1));
                g.Stroke();
            }
            g.fillColor = step.type == ToolType.Molde ? glass : wood;
            g.BeginPath();
            for (int i = 0; i <= n; i++) { var p = At(i / (float)n, step.RadiusAt(i / (float)n)); if (i == 0) g.MoveTo(p); else g.LineTo(p); }
            for (int i = n; i >= 0; i--) g.LineTo(At(i / (float)n, -step.RadiusAt(i / (float)n)));
            g.ClosePath();
            g.Fill();
            if (guide != null)
            {
                g.strokeColor = dark ? Color.white : guideColor;
                g.lineWidth = 2;
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i + 1 < guide.Length; i += 2)
                    {
                        g.BeginPath();
                        g.MoveTo(At(i / (guide.Length - 1f), side * guide[i]));
                        g.LineTo(At((i + 1) / (guide.Length - 1f), side * guide[i + 1]));
                        g.Stroke();
                    }
            }
            g.fillColor = dark ? new Color(1, 0.765f, 0.12f) : dot;
            for (int i = 0; i < Rows; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    g.BeginPath();
                    g.Arc(At(i / (Rows - 1f), side * step.Radii[i]), 4, 0, 360);
                    g.Fill();
                }
        }

        /// <summary>Contorno de uma peça redonda, para servir de guia. Se não for redonda, não há guia.</summary>
        public static float[] Outline(PartShape s)
        {
            if (Mathf.Abs(s.size.x - s.size.z) > 0.02f * s.size.x || !s.polys.Exists(p => p.smooth)) return null;
            var r = new float[49];
            float max = 0;
            for (int i = 0; i < r.Length; i++)
            {
                double h = s.size.y * (Mathf.Clamp(i / (r.Length - 1f), 0.002f, 0.998f) - 0.5f), best = 0;
                foreach (var p in s.polys)
                    for (int k = 0; k < p.v.Length; k++)
                    {
                        V3d a = p.v[k], b = p.v[(k + 1) % p.v.Length];
                        if ((a.y - h) * (b.y - h) > 0 || Math.Abs(a.y - b.y) < 1e-9) continue;
                        V3d q = a + (b - a) * ((h - a.y) / (b.y - a.y));
                        best = Math.Max(best, q.x * q.x + q.z * q.z);
                    }
                r[i] = (float)Math.Sqrt(best);
                max = Mathf.Max(max, r[i]);
            }
            for (int i = 0; i < r.Length; i++) r[i] /= max;
            return r;
        }
    }
}
