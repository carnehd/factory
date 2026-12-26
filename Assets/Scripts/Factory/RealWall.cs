using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Paredes realistas do pavilhão, uma por tipo de construção: duas faces em canto, com pilares, janelas e o que está
    /// preso a elas. A face de dentro fica em zero e o que sai para a sala não passa de Reach.
    /// </summary>
    public static class RealWall
    {
        public static readonly string[] Names = { "Antracite", "Chapa", "Tijolo", "Betão", "Blocos", "Preta" };
        public const float High = 5, Reach = 0.44f;
        /// <summary>Faixa das janelas altas, igual em quase todas.</summary>
        const float Sill = 3.65f, Lintel = 4.45f;

        /// <summary>Uma face da parede. s anda ao comprido a partir do canto e N aponta para dentro da sala.</summary>
        readonly struct Face
        {
            readonly Link k, light;
            readonly Vector3 o, A;
            public readonly Vector3 N;
            public readonly float length;
            public readonly int bays;

            public Face(Link k, Link light, Vector3 o, Vector3 A, Vector3 N, float length)
            {
                (this.k, this.light, this.o, this.A, this.N, this.length) = (k, light, o, A, N, length);
                bays = Mathf.Max(1, Mathf.RoundToInt(length / 4.8f));
            }

            public float Bay => length / bays;
            public Vector3 P(float s, float y, float inward) => o + A * s + Vector3.up * y + N * inward;
            /// <summary>Desenha de frente: x ao comprido da parede, y para cima, z para dentro da sala.</summary>
            public Mold On(string mat) => k.On(mat, o, A, Vector3.up, N).Other(0, 0);
            /// <summary>Desenha visto de cima, à volta de um ponto do chão, com z para cima.</summary>
            public Mold Up(string mat, float s, float inward) => k.On(mat, P(s, 0, inward), A, N, Vector3.up).Other(s * 0.37f, 0);
            /// <summary>Com o meio num ponto da face.</summary>
            public Mold At(string mat, float s, float y, float inward) => k.On(mat, P(s, y, inward), A, Vector3.up, N);

            /// <summary>Placa de s0 a s1 e de y0 a y1, com a frente em z1.</summary>
            public void Slab(string mat, float s0, float s1, float y0, float y1, float z0, float z1, float bevel = 0.003f, float other = 0) =>
                On(mat).Other(other, 0).Plate(new[] { new Vector2(s0, y0), new Vector2(s1, y0), new Vector2(s1, y1), new Vector2(s0, y1) }, z0, z1, bevel, 0.4f);

            /// <summary>A luz de fora numa janela, que só se vê nos reflexos.</summary>
            public void Light(string mat, float s0, float s1, float y0, float y1, float other) =>
                light.On(mat, o, A, Vector3.up, N).Other(other, 0).Plate(new[] { new Vector2(s0, y0), new Vector2(s1, y0), new Vector2(s1, y1), new Vector2(s0, y1) }, -0.07f, -0.06f);

            /// <summary>Barra que começa em p e segue por z, com a face larga virada para a sala.</summary>
            public Mold Along(string mat, Vector3 p, Vector3 z) => k.On(mat, p, Vector3.Cross(z, N).normalized, N, z);

            public void Pipe(string mat, float r, float bend, params Vector3[] p)
            {
                for (int i = 0; i < p.Length; i++) p[i] = P(p[i].x, p[i].y, p[i].z);
                k.On(mat, Vector3.zero, Vector3.right, Vector3.up, Vector3.forward).Pipe(r, bend, p);
            }
        }

        static readonly int[] Sides = { -1, 1 };

        /// <summary>Faz um dos tipos. As faces ficam ao fundo (+z) e à esquerda (-x) de uma sala de W por D.</summary>
        public static Transform Make(Transform parent, int kind, float W, float D)
        {
            var k = new Link("Parede " + Names[kind], parent);
            var light = new Link(Outer, k.t);
            Side(k, light, kind, new Vector3(-W / 2, 0, D / 2), Vector3.right, Vector3.back, W, true, false);
            Side(k, light, kind, new Vector3(-W / 2, 0, D / 2), Vector3.back, Vector3.right, D, true, false);
            // Nas zonas de testes não há céu: por trás do vidro fica a luz de sempre.
            k.Show();
            light.Show();
            return k.t;
        }

        /// <summary>
        /// As paredes do jogo: uma face por cada troço do contorno do edifício, em andares de High até chegarem a high.
        /// </summary>
        public static Transform Around(Transform parent, int kind, IEnumerable<Edge> edges, float high, out float top)
        {
            var k = new Link("Parede " + Names[kind], parent);
            int floors = Mathf.Max(1, Mathf.CeilToInt((high - 0.2f) / High));
            top = floors * High;
            var light = new Link(Outer, k.t);
            foreach (var e in edges)
                for (int i = 0; i < floors; i++)
                    Side(k, light, kind, e.Point(e.from - 0.5f, 0, i * High), e.Way, -e.Out, e.Count, e.openA, e.openB);
            Show(k, light);
            Crowd.Thin(k.t);
            return k.t;
        }

        /// <summary>O vidro das janelas, um pouco baço.</summary>
        public const string Pane = "RealSkyPane";
        const string Outer = "Luz de fora";

        static void Show(Link k, Link light)
        {
            k.Show();
            light.Show();
            Reflected(light.t);
        }

        /// <summary>Só aparece nos reflexos, e não tapa o sol.</summary>
        public static void Reflected(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                r.gameObject.layer = FloorMirror.Daylight;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>De onde até onde vão as janelas de cada tipo.</summary>
        static (float low, float high) Opening(int kind) => kind == 2 ? (2.88f, 4.48f) : kind == 5 ? (3.35f, 4.75f) : (Sill, Lintel);

        /// <param name="a0">No princípio o canto vira para fora: a parte de trás tapa-o.</param>
        static void Side(Link k, Link light, int kind, Vector3 o, Vector3 A, Vector3 N, float length, bool a0, bool b0)
        {
            var f = new Face(k, light, o, A, N, length);
            float s0 = a0 ? -0.2f : 0, s1 = length + (b0 ? 0.2f : 0);
            {
                // Por trás de tudo: tapa o sol e é o escuro que se vê nas juntas.
                var (low, high) = Opening(kind);
                f.Slab("RealWallSteel", s0, s1, 0, low, -0.2f, -0.06f, 0);
                f.Slab("RealWallSteel", s0, s1, high, High, -0.2f, -0.06f, 0);
                if (a0) f.Slab("RealWallSteel", s0, 0, low, high, -0.2f, -0.06f, 0);
                if (b0) f.Slab("RealWallSteel", length, s1, low, high, -0.2f, -0.06f, 0);
                f.Slab(Pane, 0, length, low, high, -0.046f, -0.036f, 0);
                f.Slab("RealFrame", s0, s1, High, High + 0.03f, -0.21f, 0.07f);
                for (int i = 0; i < f.bays; i++)
                {
                    float a = i * f.Bay, b = a + f.Bay;
                    if (kind == 0) Panels(f, a, b);
                    else if (kind == 1) Sheet(f, a, b, i);
                    else if (kind == 2) Brick(f, a, b, i);
                    else if (kind == 3) Concrete(f, a, b, i);
                    else if (kind == 4) Blocks(f, a, b, i);
                    else Cassettes(f, a, b);
                }
                for (int i = 0; i <= f.bays; i++)
                {
                    float s = i * f.Bay;
                    if (kind == 3) Pillar(f, s);
                    else if (kind == 2) Riveted(f, s);
                    else Steel(f, s, kind == 5 ? 0.18f : 0.24f, kind == 5 ? 0.2f : 0.24f);
                }
                if (kind == 1) Rail(f);
                if (kind == 4) Tray(f);
            }
        }

        // ---------- Comum ----------

        /// <summary>Pilar de aço em H, com chapa e parafusos no pé.</summary>
        static void Steel(Face f, float s, float wide, float deep)
        {
            const float skin = 0.014f;
            foreach (float z in new[] { skin / 2, deep - skin / 2 }) f.Up("RealFrame", s, z).Plate(Mold.Rect(wide, skin, 0), 0.02f, High, 0.002f, 0.6f);
            f.Up("RealFrame", s, deep / 2).Plate(Mold.Rect(0.01f, deep - skin * 2, 0), 0.02f, High);
            Foot(f, s, wide + 0.1f, deep + 0.05f);
        }

        static void Foot(Face f, float s, float wide, float deep)
        {
            f.Up("RealFrame", s, deep / 2).Plate(Mold.Rect(wide, deep, 0.006f, 1), 0, 0.02f, 0.003f, 1);
            foreach (int a in Sides) f.Up("RealBolt", s + a * (wide / 2 - 0.03f), deep - 0.03f).Nut(0.02f, 0.03f, 0.018f, a).Thread(0.03f, 0.055f, 0.009f, 0.006f);
        }

        /// <summary>Janela de um pilar ao outro: o caixilho. O vidro é um só, a todo o comprido, e vê-se o céu por ele.</summary>
        static void Window(Face f, float a, float b, float y0, float y1, int across, int up, string frame, string light = "RealWallDay", float bar = 0.035f)
        {
            f.Light(light, a, b, y0, y1, a * 0.31f);
            const float edge = 0.055f;
            f.Slab(frame, a, b, y0, y0 + edge, -0.05f, 0.03f);
            f.Slab(frame, a, b, y1 - edge, y1, -0.05f, 0.03f);
            for (int i = 1; i < across; i++)
            {
                float s = Mathf.Lerp(a, b, i / (float)across);
                f.Slab(frame, s - bar / 2, s + bar / 2, y0 + edge, y1 - edge, -0.05f, 0.022f);
            }
            for (int j = 1; j < up; j++)
            {
                float y = Mathf.Lerp(y0 + edge, y1 - edge, j / (float)up);
                f.Slab(frame, a, b, y - bar / 2, y + bar / 2, -0.05f, 0.016f);
            }
        }

        /// <summary>Cabeça redonda de rebite ou de parafuso, virada para a sala.</summary>
        static void Dome(Face f, string mat, float s, float y, float z, float r) => f.At(mat, s, y, z).Turn(7, (0, r), (r * 0.4f, r * 0.82f), (r * 0.62f, 0));

        /// <summary>Tubo elétrico que desce até uma caixa, com braçadeiras.</summary>
        static void Conduit(Face f, float s, float top, float box)
        {
            f.Pipe("RealGalva", 0.013f, 0.05f, new Vector3(s, top, 0.03f), new Vector3(s, box, 0.03f));
            for (float y = box + 0.45f; y < top; y += 0.8f) f.Slab("RealGalva", s - 0.035f, s + 0.035f, y - 0.011f, y + 0.011f, 0, 0.046f);
            f.Slab("RealGalva", s - 0.07f, s + 0.07f, box - 0.16f, box, 0, 0.075f, 0.006f);
            foreach (int a in Sides) Dome(f, "RealBolt", s + a * 0.05f, box - 0.08f + a * 0.06f, 0.075f, 0.006f);
        }

        // ---------- 1: painéis isolados ----------

        static void Panels(Face f, float a, float b)
        {
            const float low = 0.6f, gap = 0.006f;
            f.Slab("RealWallConcrete", a, b, 0, low, -0.05f, 0.05f, 0.006f, a * 0.7f);
            f.Slab("RealFrame", a, b, low, low + 0.025f, -0.05f, 0.065f);
            float y = low + 0.025f, tall = (Sill - y) / 3;
            for (int j = 0; j < 3; j++) f.Slab("RealWallRib", a, b, y + j * tall + gap, y + (j + 1) * tall - gap, -0.05f, 0, 0.005f);
            f.Slab("RealWallRib", a, b, Lintel + gap, High, -0.05f, 0, 0.005f);
            Window(f, a, b, Sill, Lintel, 4, 1, "RealFrame");
        }

        // ---------- 2: chapa ondulada ----------

        static void Sheet(Face f, float a, float b, int i)
        {
            const float low = 1.2f;
            f.Slab("RealWallDark", a, b, 0, low, -0.05f, 0.05f, 0.006f, a * 0.7f);
            f.Slab("RealFrame", a, b, low, low + 0.025f, -0.05f, 0.075f);
            Waves(f, a, b, low + 0.025f, Sill);
            Waves(f, a, b, Lintel, High);
            Window(f, a, b, Sill, Lintel, 3, 1, "RealFrame");
            // Travessas em C e, por cima e por baixo de cada uma, a fila de parafusos.
            foreach (float y in new[] { 2.42f, 3.56f })
            {
                f.Slab("RealFrame", a, b, y - 0.05f, y + 0.05f, 0.045f, 0.055f);
                foreach (int d in Sides) f.Slab("RealFrame", a, b, y + d * 0.046f - 0.004f, y + d * 0.046f + 0.004f, 0.055f, 0.1f);
            }
            for (int c = 0; c < Count(f); c++)
            {
                float s = (c + 0.5f) * f.length / Count(f);
                if (s < a || s >= b) continue;
                foreach (float y in new[] { 1.29f, 2.33f, 2.51f, 3.47f }) Dome(f, "RealBolt", s, y, 0.045f, 0.011f);
            }
            if (i != 0 && i != f.bays - 1) return;
            // Contraventamento em X, nos vãos dos cantos.
            foreach (int d in Sides)
            {
                Vector3 p = f.P(d < 0 ? a + 0.14f : b - 0.14f, 0.12f, 0.17f + d * 0.012f), q = f.P(d < 0 ? b - 0.14f : a + 0.14f, 3.5f, 0.17f + d * 0.012f), z = (q - p).normalized;
                f.Along("RealFrame", p, z).Plate(Mold.Rect(0.07f, 0.01f, 0), 0, (q - p).magnitude, 0.001f, 1);
            }
        }

        static int Count(Face f) => Mathf.RoundToInt(f.length / 0.25f);

        /// <summary>Chapa trapezoidal ao alto. As faces são planas, com a dobra viva.</summary>
        static void Waves(Face f, float a, float b, float y0, float y1)
        {
            float step = f.length / Count(f);
            // Uma onda: meia crista, descida, vale, subida, meia crista.
            var line = new[] { (0.0f, 0.005f), (0.16f, 0.005f), (0.28f, 0.045f), (0.72f, 0.045f), (0.84f, 0.005f), (1.0f, 0.005f) };
            var m = f.On("RealWallSlate");
            int first = Mathf.FloorToInt(a / step) - 1, last = Mathf.CeilToInt(b / step) + 1;
            for (int c = first; c <= last; c++)
                for (int j = 0; j + 1 < line.Length; j++)
                {
                    float s0 = (c + line[j].Item1) * step, s1 = (c + line[j + 1].Item1) * step, z0 = line[j].Item2, z1 = line[j + 1].Item2;
                    // O que passa do vão é do vizinho.
                    float lo = Mathf.Max(s0, a), hi = Mathf.Min(s1, b);
                    if (hi - lo < 1e-4f) continue;
                    float Z(float s) => Mathf.Lerp(z0, z1, (s - s0) / (s1 - s0));
                    var n = new Vector3(z0 - z1, 0, s1 - s0).normalized;
                    int x = m.Put(new Vector3(lo, y0, Z(lo)), n, new Vector2(lo, y0));
                    m.Put(new Vector3(hi, y0, Z(hi)), n, new Vector2(hi, y0));
                    m.Put(new Vector3(hi, y1, Z(hi)), n, new Vector2(hi, y1));
                    m.Put(new Vector3(lo, y1, Z(lo)), n, new Vector2(lo, y1));
                    m.Quad(x, x + 1, x + 2, x + 3);
                }
        }

        /// <summary>Guarda amarela a todo o comprido, com pés aparafusados ao chão.</summary>
        static void Rail(Face f)
        {
            const float z = 0.34f, y = 0.42f, end = 0.55f;
            f.Pipe("RealYellow", 0.04f, 0.13f, new Vector3(end, 0.01f, z), new Vector3(end, y, z), new Vector3(f.length - end, y, z), new Vector3(f.length - end, 0.01f, z));
            int posts = Mathf.RoundToInt((f.length - end * 2) / 2.1f);
            for (int i = 0; i <= posts; i++)
            {
                float s = Mathf.Lerp(end, f.length - end, i / (float)posts);
                if (i > 0 && i < posts) f.Up("RealYellow", s, z).Plate(Mold.Rect(0.06f, 0.06f, 0.008f, 2), 0.01f, y - 0.02f);
                f.Up("RealYellow", s, z).Plate(Mold.Rect(0.17f, 0.15f, 0.012f, 2), 0, 0.012f, 0.002f, 1);
                foreach (int a in Sides) f.Up("RealBolt", s + a * 0.062f, z).Nut(0.012f, 0.022f, 0.013f, a);
            }
        }

        // ---------- 3: tijolo ----------

        static void Brick(Face f, float a, float b, int i)
        {
            const float low = 1.2f, sill = 2.88f, top = 4.48f;
            f.Slab("RealWallBrickDark", a, b, 0, low, -0.05f, 0.004f, 0);
            f.Slab("RealWallBrick", a, b, low, sill, -0.05f, 0, 0);
            f.Slab("RealWallBrick", a, b, top + 0.2f, High, -0.05f, 0, 0);
            f.Slab("RealWallSteel", a, b, sill - 0.03f, sill, -0.05f, 0.07f);
            Window(f, a, b, sill, top, 6, 4, "RealWallSteel", bar: 0.022f);
            float mid = (a + b) / 2;
            f.Slab("RealWallSteel", mid - 0.035f, mid + 0.035f, sill, top, -0.05f, 0.045f);
            // Viga rebitada por cima das janelas.
            f.Slab("RealWallSteel", a, b, top, top + 0.2f, -0.05f, 0.1f);
            for (float s = a + 0.25f; s < b - 0.2f; s += 0.22f) foreach (float y in new[] { 0.045f, 0.155f }) Dome(f, "RealWallSteel", s, top + y, 0.1f, 0.014f);
            if (i % 2 == 0) Conduit(f, b - 0.55f, sill - 0.03f, 1.55f);
        }

        static void Riveted(Face f, float s)
        {
            const float wide = 0.3f, deep = 0.25f;
            foreach (float z in new[] { 0.01f, deep - 0.01f }) f.Up("RealWallSteel", s, z).Plate(Mold.Rect(wide, 0.02f, 0), 0.02f, High, 0.003f, 0.6f);
            f.Up("RealWallSteel", s, deep / 2).Plate(Mold.Rect(0.016f, deep - 0.04f, 0), 0.02f, High);
            // Cobrejunta a meio da aba, com uma fila de rebites de cada lado.
            f.Up("RealWallSteel", s, deep + 0.004f).Plate(Mold.Rect(wide * 0.5f, 0.008f, 0), 0.02f, High, 0.002f, 0.6f);
            for (float y = 0.14f; y < High - 0.05f; y += 0.17f) foreach (int a in Sides) Dome(f, "RealWallSteel", s + a * 0.113f, y, deep, 0.015f);
            Foot(f, s, wide + 0.1f, deep + 0.05f);
        }

        // ---------- 4: betão à vista ----------

        static void Concrete(Face f, float a, float b, int i)
        {
            const float gap = 0.005f;
            var rows = new[] { 0, 1.22f, 2.44f, Sill };
            for (int c = 0; c < 2; c++)
            {
                float s0 = Mathf.Lerp(a, b, c / 2f), s1 = Mathf.Lerp(a, b, (c + 1) / 2f);
                for (int j = 0; j < 3; j++)
                {
                    f.Slab("RealWallConcrete", s0 + gap, s1 - gap, rows[j] + (j > 0 ? gap : 0), rows[j + 1] - gap, -0.05f, 0, 0.004f, i * 1.73f + c * 2.9f + j * 1.31f);
                    // Furos da cofragem.
                    foreach (float u in new[] { 0.24f, 0.76f })
                    {
                        float s = Mathf.Lerp(s0, s1, u), y = (rows[j] + rows[j + 1]) / 2;
                        f.At("RealWallDark", s, y, 0).Turn(14, (0.0005f, 0.03f), (0.0012f, 0.024f), (0.0012f, 0));
                        f.At("RealRubber", s, y, 0).Turn(12, (0.0014f, 0.016f), (0.0018f, 0));
                    }
                }
                f.Slab("RealWallConcrete", s0 + gap, s1 - gap, Lintel + gap, High, -0.05f, 0, 0.004f, i * 2.3f + c * 1.7f);
            }
            Window(f, a, b, Sill, Lintel, 4, 1, "RealFrame");
        }

        static void Pillar(Face f, float s)
        {
            const float wide = 0.42f, deep = 0.3f;
            f.Slab("RealWallConcrete", s - wide / 2, s + wide / 2, 0, High, -0.05f, deep, 0.014f, s * 1.9f);
            // Proteção às riscas contra as pancadas.
            for (int i = 0; i < 7; i++) f.Slab(i % 2 == 0 ? "RealRubber" : "RealYellow", s - wide / 2 - 0.012f, s + wide / 2 + 0.012f, 0.004f + i * 0.11f, 0.004f + (i + 1) * 0.11f, 0, deep + 0.012f, 0.004f);
        }

        // ---------- 5: blocos pintados ----------

        static void Blocks(Face f, float a, float b, int i)
        {
            const float line = 2;
            f.Slab("RealWallGreen", a, b, 0, line, -0.05f, 0, 0);
            f.Slab("RealWallGrey", a, b, line, Sill, -0.05f, 0, 0);
            f.Slab("RealWallGrey", a, b, Lintel, High, -0.05f, 0, 0);
            f.Slab("RealWallLine", a, b, line - 0.005f, line + 0.055f, 0, 0.002f, 0);
            Window(f, a, b, Sill, Lintel, 4, 1, "RealFrame");
            if (i % 2 == 0) Conduit(f, b - 0.6f, 3.3f, 1.25f);
        }

        /// <summary>Esteira de cabos por cima das estantes, presa aos pilares.</summary>
        static void Tray(Face f)
        {
            const float y = 3.34f, z0 = 0.26f, z1 = 0.42f;
            foreach (float z in new[] { z0, z1 }) f.Slab("RealGalva", 0.3f, f.length - 0.3f, y, y + 0.055f, z - 0.004f, z + 0.004f, 0.001f);
            for (float s = 0.4f; s < f.length - 0.35f; s += 0.3f) f.Slab("RealGalva", s - 0.015f, s + 0.015f, y, y + 0.006f, z0, z1, 0);
            foreach (var (z, r) in new[] { (0.3f, 0.016f), (0.335f, 0.012f), (0.372f, 0.018f) }) f.Pipe("RealHose", r, 0.1f, new Vector3(0.32f, y + 0.006f + r, z), new Vector3(f.length - 0.32f, y + 0.006f + r, z));
            for (int i = 0; i <= f.bays; i++)
            {
                float s = Mathf.Clamp(i * f.Bay, 0.35f, f.length - 0.35f);
                f.Slab("RealGalva", s - 0.02f, s + 0.02f, y - 0.03f, y, 0.2f, z1 + 0.01f);
            }
        }

        // ---------- 6: painéis lisos ----------

        static void Cassettes(Face f, float a, float b)
        {
            const float low = 0.2f, top = 3.3f, gap = 0.006f, light = 4.75f;
            f.Slab("RealWallConcrete", a, b, 0, low, -0.05f, 0.05f, 0.006f, a * 0.7f);
            for (int c = 0; c < 3; c++)
                for (int j = 0; j < 3; j++)
                    f.Slab("RealWallNight", Mathf.Lerp(a, b, c / 3f) + gap, Mathf.Lerp(a, b, (c + 1) / 3f) - gap, Mathf.Lerp(low, top, j / 3f) + gap, Mathf.Lerp(low, top, (j + 1) / 3f) - gap, -0.05f, 0, 0.005f, a + c * 0.7f + j * 1.1f);
            // Calha de alumínio com a fita de luz por baixo.
            f.Slab("RealAlu", a, b, top, top + 0.05f, -0.05f, 0.1f);
            f.Slab("RealWallDay", a, b, top - 0.008f, top, 0.05f, 0.085f, 0);
            Window(f, a, b, top + 0.05f, light, 2, 1, "RealFrame", "RealWallMilk");
            f.Slab("RealWallNight", a, b, light + gap, High, -0.05f, 0, 0.005f, a);
        }
    }
}
