using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Tapetes de peças presas umas às outras: lâminas de aço numa corrente, malha de arame em varões e elos de plástico
    /// (ver Conceitos/tapete-5 a 7). As peças de cada troço são uma só malha, que avança até ao sítio da peça seguinte e volta
    /// atrás, por isso uma linha comprida custa o mesmo que uma curta. Nas pontas cada peça anda sozinha, para dobrar à volta do rolo.
    /// </summary>
    public sealed partial class RealBelt
    {
        /// <summary>Filas diferentes na textura: cada peça leva sempre a mesma enquanto anda.</summary>
        const int Rows = 8;
        /// <summary>De uma peça à seguinte.</summary>
        float Pitch => kind == ConveyorKind.Laminas ? 0.1f : kind == ConveyorKind.Modular ? 0.0833f : 0.0625f;

        /// <summary>Uma fila de peças que anda junta: a direito, ou à volta do canto.</summary>
        struct Row { public Transform t; public Vector3 home, step; public float turn; }
        /// <summary>Uma ponta, com as peças que dobram nela.</summary>
        sealed class Bow { public int end; public float r, ext; public Transform[] links; public MeshFilter[] looks; }

        readonly List<Row> rows = new List<Row>();
        readonly List<Bow> bows = new List<Bow>();
        float phase;
        int passed;

        void Chained()
        {
            float p = Pitch;
            Bow Make(int end)
            {
                bool open = end == 0 ? openStart : openEnd;
                var w = new Bow { end = end, r = open ? Nip : Wrap };
                int n = Mathf.CeilToInt(1 + Mathf.PI * w.r / p - 1e-3f);
                w.ext = n * p - p - Mathf.PI * w.r;
                w.links = new Transform[n];
                return w;
            }
            Bow a = Make(0), b = Make(1);
            int at = 0;
            void Links(Bow w)
            {
                for (int i = 0; i < w.links.Length; i++)
                {
                    var go = Kit.Show("Elo", t, LinkMesh(kind, at++ % Rows), skin);
                    go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    w.links[i] = go.transform;
                    Triangles += (int)go.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3;
                }
                bows.Add(w);
            }
            Links(a);
            for (int i = 0; i < segs.Count; i++) Stretch(segs[i], a.r + a.ext, Length - b.r - p, false, ref at);
            Links(b);
            for (int i = segs.Count - 1; i >= 0; i--) Stretch(segs[i], openStart ? Snub : a.r + p, openEnd ? Length - Snub : Length - b.r - b.ext, true, ref at);
            Place();
        }

        /// <summary>As peças de um troço, por cima ou na volta por baixo.</summary>
        void Stretch(Seg g, float from, float to, bool back, ref int at)
        {
            from = Mathf.Max(from, g.from);
            to = Mathf.Min(to, g.from + g.length);
            if (to - from < Pitch * 0.35f) return;
            // Uma linha comprida vai aos bocados, para só se desenhar o que se vê e com o pormenor de cada distância.
            int n = Mathf.Max(1, Mathf.RoundToInt((to - from) / Pitch)), parts = Mathf.Max(1, Mathf.RoundToInt((to - from) / Chunk));
            float step = (to - from) / n;
            for (int i = 0; i < parts; i++)
            {
                int a = n * i / parts, b = n * (i + 1) / parts;
                if (back) Piecewise(g, to - b * step, to - a * step, b - a, true, ref at);
                else Piecewise(g, from + a * step, from + b * step, b - a, false, ref at);
            }
            if (g.path.curve && !back) Under(g);
        }

        void Piecewise(Seg g, float from, float to, int n, bool back, ref int at)
        {
            float step = (to - from) / n, turn = g.path.curve ? step / g.length * 90 : 0;
            At(g, (from + to) / 2, out var mid, out var right, out var fwd);
            Vector3 home = g.path.curve ? Centre(g) : mid;
            Mold near = new Mold(), far = new Mold();
            for (int i = 0; i < n; i++)
            {
                At(g, back ? to - (i + 0.5f) * step : from + (i + 0.5f) * step, out var p, out var side, out var f);
                // Na curva as peças ficam um nada mais baixas: a última da reta passa-lhes por cima.
                float y = back ? Skin - Wrap * 2 : Skin - (g.path.curve ? 0.0012f : 0);
                int row = at++ % Rows;
                near.Stamp(Shape(kind, row, step, turn * g.path.inner, back ? Cut.Under : Cut.Full), p - home + Vector3.up * y, side, back ? Vector3.down : Vector3.up, back ? -f : f);
                if (!back) far.Stamp(Shape(kind, row, step, turn * g.path.inner, Cut.Far), p - home + Vector3.up * y, side, Vector3.up, f);
            }
            var go = new GameObject(back ? "Volta" : "Andar").transform;
            go.SetParent(t, false);
            go.localPosition = home;
            Renderer[] Put(string name, Mold m)
            {
                // A sombra é a da mesa e das calhas.
                var r = m.Show(name, go, skin).GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Triangles += m.Triangles;
                return new[] { r };
            }
            // A volta por baixo só se vê de perto.
            Apart(go.gameObject, Put(back ? "Tela de volta" : "Tela", near), back ? new Renderer[0] : Put("Tela ao longe", far));
            rows.Add(new Row { t = go, home = home, step = g.path.curve ? Vector3.zero : fwd * (back ? -step : step), turn = turn * g.path.inner * (back ? -1 : 1) });
        }

        /// <summary>O ponto à volta do qual um canto roda.</summary>
        static Vector3 Centre(Seg g)
        {
            At(g, g.from, out var p, out var side, out _);
            return p + side * (g.path.inner * 0.5f * g.wide);
        }

        /// <summary>Chapa da mesma cor por baixo das peças da curva, que abrem de um lado e fecham do outro.</summary>
        void Under(Seg g)
        {
            if (kind == ConveyorKind.Malha) return;
            var m = new Mold();
            var cuts = Cuts(g, g.from, g.from + g.length);
            float half = (kind == ConveyorKind.Laminas ? Slat : Half) + more;
            for (int i = 0; i < cuts.Count; i++)
            {
                foreach (int s in Sides) m.Put(cuts[i].Item1 + cuts[i].Item2 * (s * half) + Vector3.up * (Skin - 0.005f), Vector3.up, new Vector2(0.985f, 0.5f));
                if (i > 0) m.Quad(i * 2 - 2, i * 2, i * 2 + 1, i * 2 - 1);
            }
            m.Show("Fundo", t, skin);
            Triangles += m.Triangles;
        }

        /// <summary>Um ponto da tela à volta de uma ponta, a uma distância do princípio dela.</summary>
        Vector3 Round(Bow w, float u, out Vector3 side)
        {
            float p = Pitch, arc = Mathf.PI * w.r, up = w.end == 1 ? 1 : -1;
            float c = w.end == 1 ? Length - w.r : w.r;
            float y = Skin - w.r;
            Vector3 at;
            if (u < p) { At(c - up * (p - u) * 1f, out at, out side, out _); return at + Vector3.up * (y + up * w.r); }
            if (u > p + arc) { At(c - up * (u - p - arc), out at, out side, out _); return at + Vector3.up * (y - up * w.r); }
            At(c, out at, out side, out var fwd);
            float a = (u - p) / w.r;
            return at + Vector3.up * y + (Vector3.up * Mathf.Cos(a) + fwd * Mathf.Sin(a)) * (up * w.r);
        }

        /// <summary>Põe cada peça no sítio dela.</summary>
        void Place()
        {
            foreach (var r in rows)
            {
                if (r.turn != 0) r.t.localRotation = Quaternion.Euler(0, r.turn * phase, 0);
                else r.t.localPosition = r.home + r.step * phase;
            }
            foreach (var w in bows)
                for (int i = 0; i < w.links.Length; i++)
                {
                    Vector3 a = Round(w, (i + phase) * Pitch, out var s0), b = Round(w, (i + 1 + phase) * Pitch, out var s1), f = (b - a).normalized;
                    w.links[i].localPosition = (a + b) / 2;
                    w.links[i].localRotation = Quaternion.LookRotation(f, Vector3.Cross(f, s0 + s1));
                }
        }

        void Advance(float distance)
        {
            phase += distance / Pitch;
            int whole = Mathf.FloorToInt(phase);
            phase -= whole;
            // Ao voltar atrás, cada sítio passa a mostrar a fila que lá chegou.
            if (whole != 0) skin.SetTextureOffset("_BaseMap", new Vector2(0, -(passed = (passed + whole) % Rows) / (float)Rows));
            Place();
        }

        // ---------- Uma peça ----------

        /// <summary>Meia largura da lâmina e meio da corrente, e meia largura da rede.</summary>
        const float Slat = 0.327f, ChainAt = 0.3535f, Net = 0.33f;

        static readonly Dictionary<string, Mold> shapes = new Dictionary<string, Mold>();
        static readonly Dictionary<(ConveyorKind, int, int), Mesh> links = new Dictionary<(ConveyorKind, int, int), Mesh>();

        Mesh LinkMesh(ConveyorKind kind, int row)
        {
            if (links.TryGetValue((kind, row, wide), out var m) && m) return m;
            m = Shape(kind, row, kind == ConveyorKind.Laminas ? 0.1f : kind == ConveyorKind.Modular ? 0.0833f : 0.0625f, 0, Cut.Full).Mesh("Elo");
            Kit.Share(m);
            return links[(kind, row, wide)] = m;
        }

        /// <summary>A peça toda, só a face que se vê por baixo, ou o que chega para ao longe.</summary>
        enum Cut { Full, Under, Far }

        /// <summary>Uma peça deitada: X para a direita, Y para fora, Z para a frente, com o meio em zero. turn = graus que ela abre numa curva.</summary>
        Mold Shape(ConveyorKind kind, int row, float step, float turn, Cut cut)
        {
            string key = $"{(int)kind} {row} {Mathf.RoundToInt(step * 5000)} {Mathf.RoundToInt(turn * 20)} {(int)cut} {wide}";
            bool back = cut != Cut.Full;
            if (shapes.TryGetValue(key, out var m)) return m;
            var b = new Bent { m = m = shapes[key] = new Mold(), row = row, step = step, turn = turn * Mathf.Deg2Rad, wide = wide };
            if (kind == ConveyorKind.Laminas)
            {
                float chain = ChainAt + more;
                b.Block(-Slat - more, Slat + more, -0.0065f, 0, 0.472f, back ? 0 : 0.0018f, 0, 0.88f, back);
                if (cut == Cut.Far) foreach (int s in Sides) b.Strip(s * chain, 0.036f, -0.004f, 0.48f, 0.92f);
                if (back) return m;
                foreach (int s in Sides)
                {
                    b.Head(s * (0.292f + more), -0.27f, 0.0088f, 0.0045f);
                    // Corrente: dois rolos por lâmina, com as chapas desencontradas de cada lado.
                    foreach (float f in new[] { -0.25f, 0.25f }) b.Rod(s * chain - 0.011f, s * chain + 0.011f, -0.0125f, f, 0.0112f, 6, 0.89f, 0.96f);
                    foreach (int e in Sides)
                    {
                        b.Bar(s * chain + e * 0.0125f, 0.0028f, -0.021f, -0.004f, -0.36f, 0.36f, 0.9f);
                        b.Bar(s * chain + e * 0.0165f, 0.0028f, -0.021f, -0.004f, 0.16f, 0.84f, 0.93f);
                    }
                }
            }
            else if (kind == ConveyorKind.Modular) b.Block(-Half - more, Half + more, -0.012f, 0, 0.487f, back ? 0 : 0.0022f, 0, 0.94f, back);
            else
            {
                b.Sheet(-Net - more, Net + more, -0.0045f, 0, 0.9f, cut != Cut.Far);
                if (cut == Cut.Far)
                {
                    b.Strip(0, 0.7f + more * 2, -0.001f, 0.0042f / step, 0.935f);
                    foreach (int s in Sides) b.Strip(s * (0.347f + more), 0.026f, -0.0005f, 0.44f, 0.985f);
                    return m;
                }
                b.Rod(-0.352f - more, 0.352f + more, -0.0042f, 0, 0.0042f, back ? 4 : 6, 0.9f, 0.97f);
                foreach (int s in Sides) b.Bar(s * (0.347f + more), 0.026f, -0.0125f, -0.0005f, -0.44f, 0.44f, 0.985f);
            }
            return m;
        }

        /// <summary>Uma lâmina solta, para as mesas das máquinas: sem cabeças de parafuso, para nada ficar mais alto do que ela.</summary>
        /// <param name="half">Meia largura, já com as correntes.</param>
        internal static Mold Slab(float half, float step, bool far)
        {
            var b = new Bent { m = new Mold(), row = 2, step = step, wide = 1 };
            float chain = half - 0.021f, edge = chain - 0.0265f;
            b.Block(-edge, edge, -0.0065f, 0, 0.474f, far ? 0 : 0.0018f, 0, 0.88f, far);
            if (far) { foreach (int s in Sides) b.Strip(s * chain, 0.036f, -0.004f, 0.48f, 0.92f); return b.m; }
            foreach (int s in Sides)
            {
                foreach (float f in new[] { -0.25f, 0.25f }) b.Rod(s * chain - 0.011f, s * chain + 0.011f, -0.0125f, f, 0.0105f, 6, 0.89f, 0.96f);
                foreach (int e in Sides)
                {
                    b.Bar(s * chain + e * 0.0125f, 0.0028f, -0.021f, -0.004f, -0.36f, 0.36f, 0.9f);
                    b.Bar(s * chain + e * 0.0165f, 0.0028f, -0.021f, -0.004f, 0.16f, 0.84f, 0.93f);
                }
            }
            return b.m;
        }

        /// <summary>Faz bocados de uma peça, a direito ou já abertos para a curva. f vai de -0.5 a 0.5 ao longo dela.</summary>
        struct Bent
        {
            public Mold m;
            public int row;
            public float step, turn;
            public int wide;

            /// <summary>Num tapete largo a textura repete-se em cada célula, de um lado para o outro e de volta, em vez de esticar.</summary>
            float Across(float u0, float u1, float at)
            {
                if (wide == 1) return Mathf.Lerp(u0, u1, at);
                return Mathf.Lerp(u0, u1, Mathf.PingPong(at * wide, 1));
            }

            Vector3 At(float x, float y, float f)
            {
                if (turn == 0) return new Vector3(x, y, f * step);
                // turn > 0 vira para a direita, com o centro meia largura para esse lado.
                float way = Mathf.Sign(turn), mid = 0.5f * wide, r = mid - x * way, a = f * Mathf.Abs(turn);
                return new Vector3(way * (mid - r * Mathf.Cos(a)), y, r * Mathf.Sin(a));
            }

            Vector3 Turned(Vector3 n, float f) => turn == 0 ? n : Quaternion.Euler(0, f * turn * Mathf.Rad2Deg, 0) * n;

            int Put(float x, float y, float f, Vector3 n, float u, float worn = 0)
            {
                var uv = new Vector2(u, (row + 0.5f + f) / Rows);
                return m.Put(At(x, y, f), Turned(n, f), uv, uv, worn);
            }

            void Face(Vector3 n, (float x, float y, float f, float u) a, (float x, float y, float f, float u) b, (float x, float y, float f, float u) c, (float x, float y, float f, float u) d)
            {
                int i = Put(a.x, a.y, a.f, n, a.u);
                Put(b.x, b.y, b.f, n, b.u);
                Put(c.x, c.y, c.f, n, c.u);
                Put(d.x, d.y, d.f, n, d.u);
                m.Quad(i, i + 1, i + 2, i + 3);
            }

            /// <summary>A chapa de lado a lado. only = só a face de fora, para a volta por baixo.</summary>
            public void Block(float x0, float x1, float y0, float y1, float half, float bevel, float u0, float u1, bool only)
            {
                // Aberta para a curva, vai às tiras: senão a textura dobrava a meio.
                int n = (turn == 0 ? 1 : 5) * wide;
                float e = bevel / step, w = x1 - x0, inner = half - e;
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(x0 + bevel, x1 - bevel, i / (float)n), b = Mathf.Lerp(x0 + bevel, x1 - bevel, (i + 1f) / n);
                    float ua = Across(u0, u1, i / (float)n), ub = Across(u0, u1, (i + 1f) / n);
                    Face(Vector3.up, (a, y1, -inner, ua), (b, y1, -inner, ub), (b, y1, inner, ub), (a, y1, inner, ua));
                    if (only) continue;
                    foreach (int s in Sides)
                    {
                        Vector3 f = Vector3.forward * s;
                        Face((Vector3.up + f).normalized, (a, y1, s * inner, ua), (b, y1, s * inner, ub), (b, y1 - bevel, s * half, ub), (a, y1 - bevel, s * half, ua));
                        Face(f, (a, y1 - bevel, s * half, ua), (b, y1 - bevel, s * half, ub), (b, y0, s * half, ub), (a, y0, s * half, ua));
                    }
                }
                if (only) return;
                foreach (int s in Sides)
                {
                    float o = s < 0 ? x0 : x1, i = o - s * bevel, u = s < 0 ? u0 : u1, v = Mathf.Lerp(u0, u1, 0.5f + s * 0.498f);
                    Face((Vector3.up + Vector3.right * s).normalized, (i, y1, -inner, v), (i, y1, inner, v), (o, y1 - bevel, half, v), (o, y1 - bevel, -half, v));
                    Face(Vector3.right * s, (o, y1 - bevel, -half, v), (o, y1 - bevel, half, v), (o, y0, half, v), (o, y0, -half, v));
                }
            }

            /// <summary>A rede, vista dos dois lados.</summary>
            public void Sheet(float x0, float x1, float y, float u0, float u1, bool both)
            {
                int n = (turn == 0 ? 1 : 5) * wide;
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(x0, x1, i / (float)n), b = Mathf.Lerp(x0, x1, (i + 1f) / n), ua = Across(u0, u1, i / (float)n), ub = Across(u0, u1, (i + 1f) / n);
                    foreach (int s in Sides) if (both || s > 0) Face(Vector3.up * s, (a, y + s * 0.0002f, -0.5f, ua), (b, y + s * 0.0002f, -0.5f, ub), (b, y + s * 0.0002f, 0.5f, ub), (a, y + s * 0.0002f, 0.5f, ua));
                }
            }

            /// <summary>Só o cimo de uma barra: chega para ao longe.</summary>
            public void Strip(float x, float wide, float y, float half, float u) => Face(Vector3.up, (x - wide / 2, y, -half, u), (x + wide / 2, y, -half, u), (x + wide / 2, y, half, u), (x - wide / 2, y, half, u));

            /// <summary>Barra ao comprido da peça: em cima e dos lados.</summary>
            public void Bar(float x, float wide, float y0, float y1, float f0, float f1, float u)
            {
                float a = x - wide / 2, b = x + wide / 2;
                Face(Vector3.up, (a, y1, f0, u), (b, y1, f0, u + 0.004f), (b, y1, f1, u + 0.004f), (a, y1, f1, u));
                foreach (int s in Sides)
                {
                    float o = s < 0 ? a : b;
                    Face(Vector3.right * s, (o, y0, f0, u), (o, y0, f1, u), (o, y1, f1, u + 0.008f), (o, y1, f0, u + 0.008f));
                }
                if (wide < 0.01f) return;
                foreach (int s in Sides) { float f = s < 0 ? f0 : f1; Face(Vector3.forward * s, (a, y0, f, u), (b, y0, f, u), (b, y1, f, u), (a, y1, f, u)); }
            }

            /// <summary>Varão de um lado ao outro.</summary>
            public void Rod(float x0, float x1, float y, float f, float r, int sides, float u0, float u1)
            {
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2 / sides;
                    var n = new Vector3(0, Mathf.Cos(a), Mathf.Sin(a));
                    int q = Put(x0, y + n.y * r, f + n.z * r / step, n, u0);
                    Put(x1, y + n.y * r, f + n.z * r / step, n, u1);
                    if (i > 0) m.Quad(q - 2, q, q + 1, q - 1);
                }
            }

            /// <summary>Cabeça de parafuso, redonda e baixa.</summary>
            public void Head(float x, float f, float r, float h)
            {
                const int sides = 8;
                int mid = Put(x, h, f, Vector3.up, 0.925f);
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2 / sides, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    var n = new Vector3(c, 0.5f, s).normalized;
                    int q = Put(x + c * r, 0, f + s * r / step, n, 0.9f);
                    Put(x + c * r * 0.72f, h, f + s * r * 0.72f / step, n, 0.91f);
                    Put(x + c * r * 0.72f, h, f + s * r * 0.72f / step, Vector3.up, 0.915f);
                    if (i == 0) continue;
                    m.Quad(q - 3, q, q + 1, q - 2);
                    m.Tri(mid, q - 1, q + 2);
                }
            }
        }

        // ---------- Pontas ----------

        /// <summary>O veio da ponta, com as rodas dentadas que puxam as peças.</summary>
        static Mold Axle(ConveyorKind kind)
        {
            var m = new Mold();
            float reach = kind == ConveyorKind.Modular ? 0.478f : 0.43f, shaft = kind == ConveyorKind.Laminas ? 0.026f : 0.019f;
            m.Turn(24, (-reach, 0), (-reach, shaft - 0.002f), (0.002f - reach, shaft), (reach - 0.002f, shaft), (reach, shaft - 0.002f), (reach, 0));
            void Cog(float x, float wide, float r, float tooth, int teeth, float hub)
            {
                var o = new Vector2[teeth * 4];
                for (int i = 0; i < o.Length; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2 / o.Length, k = i % 4 < 2 ? r : r - tooth;
                    o[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * k;
                }
                m.Plate(o, x - wide / 2, x + wide / 2, 0.0015f, 1);
                m.Turn(24, (x - wide / 2 - 0.014f, shaft), (x - wide / 2 - 0.014f, hub), (x + wide / 2 + 0.014f, hub), (x + wide / 2 + 0.014f, shaft));
            }
            if (kind == ConveyorKind.Laminas)
            {
                foreach (int s in Sides) Cog(s * ChainAt, 0.013f, 0.092f, 0.014f, 18, 0.048f);
                m.Turn(28, (-0.3f, 0.02f), (-0.3f, 0.076f), (0.3f, 0.076f), (0.3f, 0.02f));
            }
            else if (kind == ConveyorKind.Malha)
            {
                foreach (int s in Sides) Cog(s * 0.347f, 0.02f, 0.094f, 0.012f, 20, 0.05f);
                m.Turn(28, (-0.32f, 0.06f), (-0.32f, 0.082f), (0.32f, 0.082f), (0.32f, 0.06f));
            }
            else foreach (float x in new[] { -0.352f, -0.18f, 0, 0.18f, 0.352f }) Cog(x, 0.022f, 0.086f, 0.013f, 16, 0.04f);
            return m;
        }

        /// <summary>O lado Z de uma ponta em inox, virada para X: a calha vai até ao fim e o veio roda num mancal.</summary>
        static void InoxEnd(Set k, bool links)
        {
            Vector3 outward = Vector3.right, side = Vector3.forward, up = Vector3.up;
            int any = 0;
            float face = Face - 0.002f + 0.006f, front = links ? -0.035f : 0.05f;
            var sheet = new[] { (-0.135f, Low, 0.004f), (front, Low, 0.004f), (front, Top, 0.004f), (-0.135f, Top, 0.004f) };
            k.galva.Axes(side * (Face - 0.002f), outward, up, side).Plate(Mold.Round(2, sheet), 0, 0.006f, 0.0012f, 1);
            k.far.Axes(side * (Face - 0.002f), outward, up, side).Plate(Mold.Round(1, sheet), 0, 0.006f);
            // A aba de cima continua a da calha.
            k.galva.Axes(side * 0.4105f, outward, side, up).Plate(Mold.Round(1, (-0.112f, -0.0315f, 0.002f), (front, -0.0315f, 0.002f), (front, 0.0325f, 0.002f), (-0.112f, 0.0325f, 0.002f)), Top - 0.0055f, Top - 0.0005f, 0.001f, 1);
            void Bolt(float x, float y, float z, float size)
            {
                k.steel.Axes(side * z + outward * x + up * y, outward, up, side).Turn(16, (0, size * 0.85f), (0.0025f, size * 0.85f), (0.003f, size * 0.8f), (0.003f, 0));
                k.bolts.Axes(side * (z + 0.003f) + outward * x + up * y, outward, up, side).Plate(Mold.Hex(size, any++ * 1.7f), 0, size * 0.55f, size * 0.07f, 1);
            }
            if (links)
            {
                // Chapa grossa de cantos redondos, que leva o veio para fora da calha.
                k.galva.Axes(side * face, outward, up, side).Plate(Mold.Round(6, (-0.085f, Axis - 0.088f, 0.026f), (0.064f, Axis - 0.088f, 0.026f), (0.064f, Axis + 0.088f, 0.026f), (-0.085f, Axis + 0.088f, 0.026f)), 0, 0.009f, 0.0018f, 1);
                k.far.Axes(side * face, outward, up, side).Plate(Mold.Round(2, (-0.085f, Axis - 0.088f, 0.026f), (0.064f, Axis - 0.088f, 0.026f), (0.064f, Axis + 0.088f, 0.026f), (-0.085f, Axis + 0.088f, 0.026f)), 0, 0.009f);
                foreach (int x in Sides) foreach (int y in Sides) Bolt(-0.0105f + x * 0.053f, Axis + y * 0.066f, face + 0.009f, 0.017f);
                foreach (int y in Sides) Bolt(-0.115f, Axis + y * 0.06f, face, 0.017f);
                k.steel.Axes(side * (face + 0.009f) + up * Axis, outward, up, side).Turn(24, (0, 0.033f), (0.008f, 0.033f), (0.01f, 0.031f), (0.01f, 0.0195f));
            }
            else
            {
                Bolt(0.018f, Top - 0.035f, face, 0.018f);
                Bolt(0, Axis, face, 0.026f);
                foreach (float y in new[] { Top - 0.05f, Low + 0.03f }) Bolt(-0.112f, y, face, 0.018f);
                // Mancal redondo do lado de dentro, com a tampa partida e dois parafusos.
                k.steel.Axes(side * 0.3805f + up * Axis, outward, up, side).Turn(28, (0, 0.021f), (0, 0.044f), (0.003f, 0.047f), (0.034f, 0.047f), (0.036f, 0.056f), (0.054f, 0.056f));
                foreach (int s in Sides) k.bolts.Axes(side * 0.4165f + up * (Axis + s * 0.0525f) + outward * 0.006f, outward, up, side * -1).Bolt(0.014f, s);
                // Pé em L por baixo da calha, com o rolete que segura a volta.
                k.galva.Axes(side * (Face - 0.045f) + up * (Low - 0.022f), outward, up, side).Plate(Mold.Rect(0.045f, 0.05f, 0.004f), 0, 0.04f, 0.001f, 1);
            }
            foreach (var m in new[] { k.galva, k.bolts, k.steel, k.far }) m.Reset();
        }

        // ---------- Calhas e guias ----------

        /// <summary>Varões onde a rede assenta, com travessas por baixo. Não há mesa: vê-se o chão através dela.</summary>
        void Rails(Seg g, float from, float to)
        {
            int bars = wide * 4 - 1;
            for (int i = 0; i < bars; i++) if (Mathf.Lerp(-0.22f - more, 0.22f + more, i / (bars - 1f)) is float x) dark.Sweep(Offset(Mold.Rect(0.012f, 0.014f, 0.003f, 1), x, T - 0.0215f), Cuts(g, from, to));
            for (float s = g.from + 0.25f; s < g.from + g.length; s += 0.5f)
            {
                if (s < from || s > to) continue;
                At(g, s, out var p, out var right, out var fwd);
                Near(s).steel.Stamp(Piece("varão", k => k.steel.Turn(10, (-0.43f, 0), (-0.43f, 0.009f), (0.43f, 0.009f), (0.43f, 0))).steel, p + Vector3.up * (T - 0.038f), fwd, Vector3.up, right);
            }
        }

        static Vector2[] Offset(Vector2[] o, float x, float y)
        {
            for (int i = 0; i < o.Length; i++) o[i] += new Vector2(x, y);
            return o;
        }

        /// <summary>Guias brancas dos elos, em postes com manípulo preto por fora da calha.</summary>
        void Guides(Seg g, float from, float to)
        {
            foreach (int e in Sides)
            {
                white.Sweep(Offset(Mold.Rect(0.02f, 0.046f, 0.004f, 1), e * (0.431f + more), T + 0.06f), Cuts(g, from, to));
                galva.Sweep(Offset(Mold.Rect(0.008f, 0.03f, 0.002f, 1), e * (0.4452f + more), T + 0.06f), Cuts(g, from, to));
            }
            int n = g.path.curve ? 2 * wide : Mathf.Max(1, Mathf.RoundToInt((to - from) / 0.75f));
            for (int i = 0; i < n; i++)
            {
                float s = Mathf.Lerp(from, to, (i + 0.5f) / n);
                At(g, s, out var p, out var right, out var fwd);
                foreach (int e in Sides)
                {
                    // Do lado de dentro de uma curva só cabe um.
                    if (g.path.curve && e == g.path.inner && i > 0) continue;
                    float q = g.path.curve && e == g.path.inner ? g.from + g.length / 2 : s;
                    if (q != s) At(g, q, out p, out right, out fwd);
                    Stamp(Near(q), Piece("poste da guia", GuidePost), p, fwd, Vector3.up, right * e);
                    if (q != s) At(g, s, out p, out right, out fwd);
                }
            }
        }

        static void GuidePost(Set k)
        {
            Vector3 x = Vector3.right, up = Vector3.up, z = Vector3.forward;
            // Bloco preso à calha, haste e braço até à guia.
            k.galva.Axes(z * Face, x, up, z).Plate(Offset(Mold.Rect(0.05f, 0.105f, 0.004f, 1), 0, T - 0.07f), 0, 0.026f, 0.0014f, 1);
            k.steel.Axes(z * (Face + 0.028f), x, z, up).Turn(12, (T - 0.02f, 0.0075f), (T + 0.1f, 0.0075f), (T + 0.1f, 0));
            k.galva.Axes(z * (Face + 0.028f), x, z, up).Plate(Mold.Rect(0.034f, 0.034f, 0.003f, 1), T + 0.04f, T + 0.08f, 0.0014f, 1);
            foreach (int s in Sides) k.bolts.Axes(z * (Face + 0.026f) + up * (T - 0.07f + s * 0.034f), x, up, z).Bolt(0.014f, s);
            // Manípulo de plástico preto, com cinco bicos.
            var star = new Vector2[20];
            for (int i = 0; i < star.Length; i++) { float a = i * Mathf.PI * 2 / star.Length, r = 0.0195f + 0.0035f * Mathf.Cos(a * 5); star[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
            k.rubber.Axes(z * (Face + 0.028f), x, z, up).Turn(12, (T + 0.08f, 0.012f), (T + 0.096f, 0.01f)).Plate(star, T + 0.095f, T + 0.113f, 0.003f);
            k.far.Axes(z * (Face + 0.028f), x, z, up).Plate(Mold.Rect(0.03f, 0.034f, 0, 1), T - 0.1f, T + 0.09f);
            foreach (var m in new[] { k.galva, k.steel, k.bolts, k.rubber, k.far }) m.Reset();
        }
    }
}
