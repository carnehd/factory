using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A peça em grande vista por dentro: separar os elementos, ver um sozinho com as medidas dele, e medir entre dois pontos.</summary>
    public sealed partial class PieceView
    {
        static readonly System.Globalization.CultureInfo Pt = new System.Globalization.CultureInfo("pt-PT");
        static readonly Color Mark = new Color(1, 0.765f, 0.12f);
        /// <summary>Liga os elementos e a régua nesta vista.</summary>
        public bool Examine { get; private set; }
        /// <summary>Escolheu-se outro elemento, ou nenhum, na própria peça.</summary>
        public Action chose;

        public List<PieceBit> Bits => bits?.all;
        PieceBits bits;
        readonly List<Transform> models = new List<Transform>();
        Transform frame;
        VisualElement marks;
        Label far;
        readonly List<Label> numbers = new List<Label>();
        float apart;
        /// <summary>Os elementos estão separados, ou a caminho disso.</summary>
        public bool Apart { get; set; }
        /// <summary>O elemento que se vê sozinho, ou -1.</summary>
        public int Only { get; private set; } = -1;
        /// <summary>O que está debaixo do rato, na peça ou na lista, ou -1.</summary>
        public int Over { get; private set; } = -1;
        int pointed = -1;
        Vector2? mouse;
        (Vector2?, Quaternion, float, float, int, bool, PieceBits, float) seen;

        bool measuring;
        readonly List<(int bit, Vector3 at)> picks = new List<(int, Vector3)>();
        (int bit, Vector3 at, bool stuck)? aim;
        readonly List<(int bit, Vector3 at)> centres = new List<(int, Vector3)>();
        public bool Measuring { get => measuring; set { measuring = value; picks.Clear(); (aim, seen) = (null, default); } }
        /// <summary>Quantos pontos já se marcaram.</summary>
        public int Picks => picks.Count;
        /// <summary>De um ponto ao outro, com a peça junta.</summary>
        public Vector3 Between => picks.Count == 2 ? picks[1].at - picks[0].at : default;

        public void Pick(int bit) { Only = bits != null && bit >= 0 && bit < bits.all.Count && bits.all.Count > 1 ? bit : -1; seen = default; }
        /// <summary>O rato está por cima deste na lista.</summary>
        public void Point(int bit) { pointed = bit; seen = default; }

        public static string Cm(float v) => (v * 100).ToString("0.#", Pt) + " cm";

        internal PieceView Examining()
        {
            Examine = true;
            marks = Ui.Box("handles");
            marks.generateVisualContent += Draw;
            marks.Add(far = Ui.Text("", "ws-dim"));
            (far.style.fontSize, far.style.color, far.style.display) = (20, Mark, DisplayStyle.None);
            view.Add(marks);
            view.RegisterCallback<PointerMoveEvent>(e => mouse = e.localPosition);
            view.RegisterCallback<PointerLeaveEvent>(_ => mouse = null);
            return this;
        }

        /// <summary>Um clique sem arrastar: marca um ponto, ou mostra sozinho o elemento que lá está.</summary>
        void Clicked(Vector2 at)
        {
            mouse = at;
            seen = default;
            Aim();
            if (measuring)
            {
                if (!(aim is (int b, Vector3 p, _))) return;
                if (picks.Count == 2) picks.Clear();
                picks.Add((b, p));
            }
            else if (bits.all.Count > 1)
            {
                Pick(Only >= 0 ? -1 : Over);
                chose?.Invoke();
            }
            seen = default;
        }

        /// <summary>A peça mudou: começa junta, inteira e sem nada marcado.</summary>
        void Take(PartShape s)
        {
            bits = PieceBits.Of(s);
            foreach (var m in models) UnityEngine.Object.Destroy(m.gameObject);
            models.Clear();
            if (!frame) { frame = new GameObject("Medidas").transform; frame.SetParent(part, false); }
            if (bits.all.Count > 1)
                foreach (var b in bits.all)
                {
                    var m = new GameObject("Elemento", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                    m.SetParent(part, false);
                    m.GetComponent<MeshFilter>().sharedMesh = b.shape.Mesh;
                    m.GetComponent<MeshRenderer>().sharedMaterials = Mats.ForShape(b.shape);
                    models.Add(m);
                }
            while (numbers.Count < bits.all.Count)
            {
                var l = Ui.Text((numbers.Count + 1).ToString(), "ws-dim");
                l.style.fontSize = Hud.Least;
                marks.Add(l);
                numbers.Add(l);
            }
            (Only, Over, pointed, apart, Apart, Measuring) = (-1, -1, -1, 0, false, false);
        }

        float Eased => apart * apart * (3 - 2 * apart);
        bool Shows(int i) => Only < 0 || Only == i;
        Vector2 On(Vector3 world) { var p = cam.WorldToViewportPoint(world); return new Vector2(p.x * view.layout.width, (1 - p.y) * view.layout.height); }
        Vector2 On(int bit, Vector3 at) => On(part.TransformPoint(at + bits.all[bit].apart * Eased));

        void Look(PartShape s)
        {
            if (bits == null || bits != PieceBits.Of(s)) Take(s);
            apart = Mathf.MoveTowards(apart, Apart ? 1 : 0, Time.unscaledDeltaTime * 3);
            float e = Eased;
            Vector3 lo = Vector3.one * 1e9f, hi = -lo;
            for (int i = 0; i < bits.all.Count; i++)
                if (Shows(i)) (lo, hi) = (Vector3.Min(lo, bits.all[i].min + bits.all[i].apart * e), Vector3.Max(hi, bits.all[i].max + bits.all[i].apart * e));
            // Separada, os cantos da caixa ficam vazios: pode ver-se de mais perto.
            float big = (hi - lo).magnitude * (Only < 0 ? Mathf.Lerp(1, 0.78f, e) : 1);
            part.localScale = Vector3.one / big;
            part.localPosition = part.localRotation * ((lo + hi) / -2) / big;
            bool whole = models.Count == 0 || e == 0 && Only < 0;
            part.GetComponent<MeshRenderer>().enabled = whole;
            for (int i = 0; i < models.Count; i++)
            {
                models[i].gameObject.SetActive(!whole && Shows(i));
                models[i].localPosition = bits.all[i].center + bits.all[i].apart * e;
            }
            if (view.panel == null || !(view.layout.width > 1)) return;
            var now = (mouse, turn, zoom, e, Only, measuring, bits, view.layout.width);
            if (!now.Equals(seen))
            {
                seen = now;
                Aim();
                Number();
                marks.MarkDirtyRepaint();
            }

            // As medidas: do que está debaixo do rato, do que se vê sozinho, ou da peça toda.
            dims.Begin();
            int of = Only >= 0 ? Only : models.Count > 0 ? Over : -1;
            if (!measuring && (of >= 0 || e == 0))
            {
                var b = bits.all.Count == 1 ? bits.all[0] : of >= 0 ? bits.all[of] : null;
                (frame.localPosition, frame.localRotation) = b != null ? (b.middle + b.apart * e, b.turn) : (Vector3.zero, Quaternion.identity);
                dims.Add(frame, b?.size ?? s.size, of >= 0 && Only < 0 ? Mark : Color.white, null, On, big * 0.055f, true);
            }
            dims.End();
        }

        /// <summary>Separados, cada um tem o número que tem na lista.</summary>
        void Number()
        {
            for (int i = 0; i < numbers.Count; i++)
            {
                bool on = i < bits.all.Count && models.Count > 0 && apart > 0.6f && Only < 0 && !measuring && Over != i;
                numbers[i].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) continue;
                var at = On(i, bits.all[i].middle);
                (numbers[i].style.left, numbers[i].style.top) = (at.x, at.y);
            }
            bool both = picks.Count == 2 && Shows(picks[0].bit) && Shows(picks[1].bit);
            far.style.display = both ? DisplayStyle.Flex : DisplayStyle.None;
            if (!both) return;
            var mid = (On(picks[0].bit, picks[0].at) + On(picks[1].bit, picks[1].at)) / 2;
            far.text = Cm(Between.magnitude);
            (far.style.left, far.style.top) = (mid.x, mid.y - 20);
        }

        // ---------- O rato ----------

        /// <summary>O que o rato está a apontar: o elemento e, a medir, o ponto. Perto de um canto ou de um centro, cola-se a ele.</summary>
        void Aim()
        {
            (aim, Over) = (null, pointed);
            centres.Clear();
            if (measuring)
                for (int i = 0; i < bits.all.Count; i++)
                    if (Shows(i)) foreach (var m in bits.all[i].middles) if (Clear(i, m)) centres.Add((i, m));
            if (!(mouse is Vector2 at) || grab != null && Dragged) return;
            var hit = Hit(cam.ViewportPointToRay(new Vector3(at.x / view.layout.width, 1 - at.y / view.layout.height)));
            if (hit is (int bit, Vector3 p)) { Over = bit; if (measuring) aim = (bit, p, false); }
            if (!measuring) return;
            float near = 18;
            foreach (var (i, m) in centres)
            {
                float d = (On(i, m) - at).magnitude;
                if (d < near) (near, aim) = (d, (i, m, true));
            }
            if (aim?.stuck == true) return;
            near = 14;
            for (int i = 0; i < bits.all.Count; i++)
                if (Shows(i))
                    foreach (var c in bits.all[i].corners)
                    {
                        float d = (On(i, c) - at).magnitude;
                        if (d < near && Clear(i, c)) (near, aim) = (d, (i, c, true));
                    }
        }

        /// <summary>Nada tapa este ponto a quem está a ver.</summary>
        bool Clear(int bit, Vector3 at)
        {
            Vector3 to = part.TransformPoint(at + bits.all[bit].apart * Eased), eye = cam.transform.position;
            return !(Hit(new Ray(eye, to - eye)) is (int b, Vector3 p)) || (part.TransformPoint(p + bits.all[b].apart * Eased) - eye).magnitude > (to - eye).magnitude - 0.006f;
        }

        /// <summary>A primeira face virada para quem vê em que o raio bate, e em que ponto da peça junta.</summary>
        (int bit, Vector3 at)? Hit(Ray ray)
        {
            Vector3 eye = part.InverseTransformPoint(ray.origin), way = part.InverseTransformDirection(ray.direction).normalized;
            double best = double.MaxValue;
            (int, Vector3)? found = null;
            for (int i = 0; i < bits.all.Count; i++)
            {
                if (!Shows(i)) continue;
                var b = bits.all[i];
                var o = eye - b.apart * Eased;
                var box = new Bounds();
                box.SetMinMax(b.min - Vector3.one * 0.001f, b.max + Vector3.one * 0.001f);
                if (!box.IntersectRay(new Ray(o, way))) continue;
                foreach (var f in b.faces)
                {
                    V3d n = f.plane.n;
                    double speed = n.x * way.x + n.y * way.y + n.z * way.z;
                    if (speed > -1e-6) continue;
                    double t = (f.plane.d - n.x * o.x - n.y * o.y - n.z * o.z) / speed;
                    if (t < 1e-5 || t >= best) continue;
                    var p = new V3d(o.x + way.x * t, o.y + way.y * t, o.z + way.z * t);
                    bool inside = true;
                    for (int k = 0; k < f.v.Length && inside; k++) inside = V3d.Dot(V3d.Cross(f.v[(k + 1) % f.v.Length] - f.v[k], p - f.v[k]), n) > -1e-7;
                    if (inside) (best, found) = (t, (i, p.ToVector3()));
                }
            }
            return found;
        }

        void Draw(MeshGenerationContext c)
        {
            if (bits == null || !measuring) return;
            var g = c.painter2D;
            void Dot(Vector2 at, float r, Color fill, Color edge)
            {
                (g.fillColor, g.strokeColor, g.lineWidth) = (fill, edge, 2);
                g.BeginPath();
                g.Arc(at, r, 0, 360);
                g.ClosePath();
                g.Fill();
                g.Stroke();
            }
            Color dark = new Color(0.05f, 0.08f, 0.11f);
            foreach (var (i, m) in centres) Dot(On(i, m), 3.5f, Color.white, dark);
            var ends = picks.FindAll(p => Shows(p.bit)).ConvertAll(p => On(p.bit, p.at));
            if (picks.Count == 1 && ends.Count == 1 && aim is (int ab, Vector3 to, _)) ends.Add(On(ab, to));
            if (ends.Count == 2)
            {
                (g.strokeColor, g.lineWidth) = (Mark, 3);
                g.BeginPath();
                g.MoveTo(ends[0]);
                g.LineTo(ends[1]);
                g.Stroke();
            }
            foreach (var p in picks) if (Shows(p.bit)) Dot(On(p.bit, p.at), 6, Mark, dark);
            if (aim is (int bit, Vector3 at, bool stuck)) Dot(On(bit, at), stuck ? 7.5f : 4, stuck ? Mark : Color.white, dark);
        }
    }
}
