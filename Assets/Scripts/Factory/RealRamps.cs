using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;

namespace Factory
{
    /// <summary>Percurso de retas e arcos em (z, y), como o Track do jogo: r tem um raio por canto.</summary>
    public sealed class RealTrack
    {
        struct Seg { public Vector2 a, d, c; public float at, len, r, turn; }
        readonly List<Seg> segs = new List<Seg>();
        readonly bool closed;
        public float Length { get; private set; }

        public RealTrack(bool closed, Vector2[] p, float[] r)
        {
            this.closed = closed;
            int n = p.Length;
            Vector2 from = closed ? Corner(p, r, 0, out _, out _, out _) : p[0];
            for (int i = 1; i <= (closed ? n : n - 1); i++)
            {
                int j = i % n;
                if (!closed && j == n - 1) { Straight(from, p[j]); break; }
                Vector2 to = Corner(p, r, j, out var start, out var centre, out float turn);
                Straight(from, start);
                if (Mathf.Abs(turn) > 1e-4f)
                {
                    float len = r[j] * Mathf.Abs(turn);
                    segs.Add(new Seg { a = start, d = (p[j] - p[(j + n - 1) % n]).normalized, c = centre, r = r[j], turn = Mathf.Sign(turn), len = len, at = Length });
                    Length += len;
                }
                from = to;
            }
        }

        void Straight(Vector2 a, Vector2 b)
        {
            float len = (b - a).magnitude;
            if (len < 1e-5f) return;
            segs.Add(new Seg { a = a, d = (b - a) / len, len = len, at = Length });
            Length += len;
        }

        static Vector2 Corner(Vector2[] p, float[] r, int i, out Vector2 start, out Vector2 centre, out float turn)
        {
            int n = p.Length;
            Vector2 d0 = (p[i] - p[(i + n - 1) % n]).normalized, d1 = (p[(i + 1) % n] - p[i]).normalized;
            turn = Mathf.Atan2(d0.x * d1.y - d0.y * d1.x, Vector2.Dot(d0, d1));
            float t = r[i] * Mathf.Tan(Mathf.Abs(turn) * 0.5f);
            start = p[i] - d0 * t;
            centre = start + new Vector2(-d0.y, d0.x) * (r[i] * Mathf.Sign(turn));
            return p[i] + d1 * t;
        }

        static Vector2 Turned(Vector2 v, float a) { float c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }

        /// <summary>Sítio e direção depois de andar s. Num percurso aberto continua a direito para lá das pontas.</summary>
        public Vector2 At(float s, out Vector2 dir)
        {
            if (closed) s = Mathf.Repeat(s, Length);
            int i = 0;
            while (i < segs.Count - 1 && s >= segs[i].at + segs[i].len) i++;
            var g = segs[i];
            float u = s - g.at;
            if (g.r <= 0 || u < 0) { dir = g.d; return g.a + g.d * u; }
            float a = g.turn * Mathf.Min(u, g.len) / g.r;
            dir = Turned(g.d, a);
            return g.c + Turned(g.a - g.c, a);
        }

        /// <summary>Os pontos que é preciso visitar de s0 a s1 para as curvas saírem lisas.</summary>
        public List<float> Stops(float s0, float s1, float step)
        {
            var r = new List<float> { s0 };
            foreach (var g in segs)
            {
                int n = g.r > 0 ? Mathf.Max(1, Mathf.CeilToInt(g.len / g.r / step)) : 1;
                for (int i = 0; i <= n; i++) { float s = g.at + g.len * i / n; if (s > r[r.Count - 1] + 0.001f && s < s1 - 0.001f) r.Add(s); }
            }
            r.Add(s1);
            return r;
        }
    }

    /// <summary>
    /// Rampa com travessas: um tapete de módulos de plástico que começa deitado, sobe (ou desce) inclinado e acaba deitado no nível ao
    /// lado. Há uma por cada par de níveis, umas por cima das outras. Tem os sítios e os movimentos do RampLift do jogo: 5 células de
    /// comprido por 3 de largo. A origem de cada rampa é o piso do nível de onde ela parte.
    /// </summary>
    public static class RealRamps
    {
        /// <summary>Meio comprimento da tela, sítio onde começa a inclinar, raio dos tambores e das dobras.</summary>
        public const float End = 2.4f, Bend = 1.9f, Drum = 0.07f, Fold = 0.6f, Edge = 2.5f, Wide = 0.36f;
        /// <summary>
        /// Folga entre a travessa e a peça, e altura da travessa. São 4 cm em vez dos 7 de hoje: ao dar a volta ao tambor, a ponta das
        /// de 7 anda mais depressa do que a peça e entrava-lhe por trás.
        /// </summary>
        public const float Gap = 0.03f, Cleat = 0.042f;
        const string Paint = "RealPaintGreen", Belt = "RealStrapBlue";

        /// <summary>A parte de cima da tela, de um tambor ao outro.</summary>
        public static RealTrack Top(bool down)
        {
            float b = T + (down ? -Level : Level), start = End - Drum;
            return new RealTrack(false, new[] { new Vector2(-start, T), new Vector2(-Bend, T), new Vector2(Bend, b), new Vector2(start, b) }, new[] { 0, Fold, Fold, 0f });
        }

        /// <summary>A volta toda da tela, a começar no princípio da parte de cima.</summary>
        public static RealTrack Loop(bool down)
        {
            const float thick = Drum * 2;
            float turn = down ? -1 : 1, b = T + turn * Level, shift = thick * Mathf.Tan(Mathf.Atan2(b - T, Bend * 2) / 2);
            return new RealTrack(true, new[]
            {
                new Vector2(-End, T), new Vector2(-Bend, T), new Vector2(Bend, b), new Vector2(End, b),
                new Vector2(End, b - thick), new Vector2(Bend + shift, b - thick), new Vector2(-Bend + shift, T - thick), new Vector2(-End, T - thick)
            }, new[] { Drum, Fold, Fold, Drum, Drum, Fold - turn * thick, Fold + turn * thick, Drum });
        }

        /// <summary>Número certo de módulos na volta, aos pares, com cerca de 5 cm cada.</summary>
        public static int Modules(RealTrack loop) => 2 * Mathf.RoundToInt(loop.Length / 0.1f);

        /// <summary>
        /// Onde assenta uma peça com o meio em s: a base e a rotação. Nas dobras a peça não se dobra: fica pousada nas pontas ou ao meio,
        /// no que estiver mais alto.
        /// </summary>
        public static Vector3 Seat(RealTrack top, float s, float half, out Quaternion turn)
        {
            Vector2 a = top.At(s - half, out _), b = top.At(s + half, out _), d = (b - a).normalized, n = new Vector2(-d.y, d.x), p = (a + b) / 2;
            float most = 0;
            for (int i = -6; i <= 6; i++) most = Mathf.Max(most, Vector2.Dot(top.At(s + half * i / 6, out _) - p, n));
            p += n * most;
            turn = Quaternion.LookRotation(new Vector3(0, d.y, d.x), new Vector3(0, n.y, n.x));
            return new Vector3(0, p.y, p.x);
        }

        /// <summary>
        /// Um módulo da tela, centrado, com o cimo em y = 0. As juntas entre blocos vão desencontradas de um módulo para o outro, como nos
        /// tijolos. São poucas faces porque há centenas deles a mexer.
        /// </summary>
        public static void Module(Mold m, float pitch, bool odd)
        {
            float h = pitch / 2 - 0.0012f, e = 0.0035f;
            var cuts = odd ? new[] { -Wide, -0.24f, 0, 0.24f, Wide } : new[] { -Wide, -0.12f, 0.12f, Wide };
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float worn)
            {
                Vector2 Uv(Vector3 p) => new Vector2(p.x, p.z + p.y);
                int i = m.Put(a, n, Uv(a), worn);
                m.Put(b, n, Uv(b), worn);
                m.Put(c, n, Uv(c), worn);
                m.Put(d, n, Uv(d), worn);
                m.Quad(i, i + 1, i + 2, i + 3);
            }
            for (int i = 1; i < cuts.Length; i++)
            {
                float x0 = cuts[i - 1] + 0.001f, x1 = cuts[i] - 0.001f;
                Face(V(x0 + e, 0, -h + e), V(x1 - e, 0, -h + e), V(x1 - e, 0, h - e), V(x0 + e, 0, h - e), Y, 0);
                Face(V(x0, -e, -h), V(x1, -e, -h), V(x1 - e, 0, -h + e), V(x0 + e, 0, -h + e), (Y - Z).normalized, 1);
                Face(V(x0, -e, h), V(x1, -e, h), V(x1 - e, 0, h - e), V(x0 + e, 0, h - e), (Y + Z).normalized, 1);
                Face(V(x0, -e, -h), V(x0, -e, h), V(x0 + e, 0, h - e), V(x0 + e, 0, -h + e), (Y - X).normalized, 1);
                Face(V(x1, -e, -h), V(x1, -e, h), V(x1 - e, 0, h - e), V(x1 - e, 0, -h + e), (Y + X).normalized, 1);
            }
            foreach (int s in Sides)
            {
                Face(V(-Wide, -0.014f, s * h), V(Wide, -0.014f, s * h), V(Wide, -e, s * h), V(-Wide, -e, s * h), Z * s, 0);
                Face(V(s * Wide, -0.014f, -h), V(s * Wide, -0.014f, h), V(s * Wide, -e, h), V(s * Wide, -e, -h), X * s, 0.5f);
            }
            Face(V(-Wide, -0.0055f, -h), V(Wide, -0.0055f, -h), V(Wide, -0.0055f, h), V(-Wide, -0.0055f, h), Y, 0);
            Face(V(-Wide, -0.014f, -h), V(Wide, -0.014f, -h), V(Wide, -0.014f, h), V(-Wide, -0.014f, h), -Y, 0);
        }

        /// <summary>Travessa da mesma cor da tela, com reforços atrás. A origem é a superfície da tela e anda para +Z.</summary>
        public static void Flight(On k)
        {
            Box(k, Belt, V(0, 0.0025f, -0.009f), 0.68f, 0.005f, 0.034f, 0.002f, 1);
            k(Belt, default, Z, Y, X).Plate(new[] { V2(-0.0085f, 0.003f), V2(0.0065f, 0.003f), V2(0.004f, 0.012f), V2(0.003f, Cleat - 0.001f), V2(0.002f, Cleat), V2(-0.002f, Cleat), V2(-0.003f, Cleat - 0.001f), V2(-0.005f, 0.012f) }, -0.33f, 0.33f, 0.001f, 1);
            if (Mold.Rough) return;
            for (int i = -3; i <= 3; i++) k(Belt, V(i * 0.1f, 0, 0), Z, Y, X).Plate(new[] { V2(-0.023f, 0.004f), V2(-0.003f, 0.004f), V2(-0.003f, Cleat - 0.007f) }, -0.003f, 0.003f, 0.0005f, 1);
        }

        static Vector2 V2(float x, float y) => new Vector2(x, y);
        static Vector2[] Flat(float x0, float x1, float y0, float y1) => new[] { V2(x0, y0), V2(x1, y0), V2(x1, y1), V2(x0, y1) };

        /// <summary>A estrutura de uma rampa: calhas, guardas, treliça, pernas nos dois níveis, tambores e motor na ponta de cima.</summary>
        public static void Body(On k, bool down)
        {
            var top = Top(down);
            float len = top.Length, b = T + (down ? -Level : Level), fine = Mold.Rough ? 0.35f : 0.09f;
            void Bar(string m, float s0, float s1, Vector2[] o, float worn = 0.6f, RealTrack on = null)
            {
                var path = new List<(Vector3, Vector3, Vector3)>();
                foreach (float s in (on ?? top).Stops(s0, s1, fine)) { Vector2 p = (on ?? top).At(s, out var d); path.Add((V(0, p.y, p.x), X, V(0, d.x, -d.y))); }
                Along(k(m, default, X, Y, Z), o, path, on == null, worn);
            }
            // Ponto a esta distância da tela, medida a direito com ela, e os eixos aí.
            Vector3 By(float s, float x, float y) { Vector2 p = top.At(s, out var d); return V(x, p.y + d.x * y, p.x - d.y * y); }
            Mold Across(string m, float s, float x, float y) { top.At(s, out var d); return k(m, By(s, x, y), X, V(0, d.x, -d.y), V(0, d.y, d.x)); }

            if (Mold.Rough) { var loop = Loop(down); Bar(Belt, 0, loop.Length, Flat(-Wide, Wide, -0.014f, 0), 0, loop); }
            float from = -0.06f, to = len + 0.06f, s0 = End - Bend + 0.35f, s1 = len - s0;
            foreach (float x in new[] { -0.24f, 0, 0.24f }) Bar(Black, 0.05f, len - 0.05f, Flat(x - 0.02f, x + 0.02f, -0.028f, -0.0155f), 0);
            foreach (int s in Sides)
            {
                Vector2[] Side(float x0, float x1, float y0, float y1) => s > 0 ? Flat(x0, x1, y0, y1) : Flat(-x1, -x0, y0, y1);
                // Calha em C, com a borda de cima abaixo da tela: a peça mais larga passa por cima dela.
                Bar(Paint, from, to, Side(0.396f, 0.404f, -0.17f, -0.004f));
                foreach (float y in new[] { -0.17f, -0.011f }) Bar(Paint, from, to, Side(0.404f, 0.436f, y, y + 0.007f));
                Bar(Shine, 0.02f, len - 0.02f, Ring(s * 0.4385f, 0.2f, 0.0125f), 0);
                int posts = 9;
                for (int i = 0; i < posts; i++)
                {
                    float at = Mathf.Lerp(0.05f, len - 0.05f, i / (posts - 1f));
                    Across(Galva, at, s * 0.4425f, 0.06f).Plate(Oblong(0.008f, 0.26f, 0.001f, 1), -0.015f, 0.015f, 0.001f, 1);
                    if (Mold.Rough) continue;
                    foreach (float y in new[] { -0.055f, -0.025f }) At(k, Bolt, By(at, s * 0.4465f, y), X * s).Bolt(0.013f, i);
                }
                // Treliça por baixo da parte inclinada, para ela não vergar ao meio.
                Bar(Paint, s0, s1, Side(0.392f, 0.424f, -0.4f, -0.366f));
                const int bays = 6;
                for (int i = 0; i <= bays; i++)
                {
                    float at = Mathf.Lerp(s0 + 0.03f, s1 - 0.03f, i / (float)bays), next = Mathf.Lerp(s0 + 0.03f, s1 - 0.03f, (i + 1f) / bays);
                    RealFit.Bar(k, Paint, By(at, s * 0.408f, -0.37f), By(at, s * 0.408f, -0.168f), 0.024f, 0.024f);
                    if (i < bays) RealFit.Bar(k, Paint, By(at, s * 0.408f, -0.375f), By(next, s * 0.408f, -0.17f), 0.018f, 0.018f, 0.002f);
                    if (Mold.Rough) continue;
                    // Cantoneiras aparafusadas nos nós.
                    top.At(at, out var d);
                    k(Paint, By(at, s * 0.4225f, -0.195f), V(0, d.y, d.x), V(0, d.x, -d.y), X).Plate(new[] { V2(-0.05f, 0.026f), V2(0.05f, 0.026f), V2(0.05f, 0), V2(0.02f, -0.035f), V2(-0.02f, -0.035f), V2(-0.05f, 0) }, -0.003f, 0.003f, 0.001f, 1);
                    foreach (int e in Sides) At(k, Bolt, By(at + e * 0.032f, s * 0.4255f, -0.186f), X * s).Bolt(0.012f, i + e);
                }
                // Pernas nas duas pontas, cada uma no piso do seu nível, com pé regulável.
                foreach (var (z, y) in new[] { (-2.2f, T), (2.2f, b) })
                {
                    float floor = y - T;
                    Box(k, Paint, V(s * 0.4f, floor + 0.05f + (T - 0.215f) / 2, z), 0.05f, T - 0.215f, 0.05f, 0.004f, 1);
                    Box(k, Paint, V(s * 0.4f, floor + 0.055f, z), 0.07f, 0.01f, 0.07f, 0.002f, 1);
                    Box(k, Steel, V(s * 0.4f, floor + 0.006f, z), 0.13f, 0.012f, 0.11f, 0.002f, 1);
                    Rod(k, Steel, V(s * 0.4f, floor + 0.012f, z), V(s * 0.4f, floor + 0.052f, z), 0.011f, 12);
                    if (!Mold.Rough) At(k, Bolt, V(s * 0.4f, floor + 0.012f, z), Y).Nut(0.003f, 0.028f, 0.011f, z);
                    Bolts(k, V(s * 0.4f - 0.05f, floor + 0.012f, z - 0.035f), V(s * 0.4f + 0.05f, floor + 0.012f, z + 0.035f), 2, Y, 0.013f);
                }
            }
            foreach (var (z, y) in new[] { (-2.2f, T), (2.2f, b) }) Box(k, Paint, V(0, y - T + 0.15f, z), 0.75f, 0.04f, 0.03f, 0.003f, 1);
            foreach (float s in new[] { 0.3f, len * 0.35f, len * 0.65f, len - 0.3f }) Across(Paint, s, 0, -0.185f).Plate(Oblong(0.84f, 0.03f, 0.003f, 1), -0.025f, 0.025f, 0.003f, 1);
            foreach (float s in new[] { s0 + 0.03f, (s0 + s1) / 2, s1 - 0.03f }) Across(Paint, s, 0, -0.383f).Plate(Oblong(0.79f, 0.028f, 0.003f, 1), -0.014f, 0.014f, 0.003f, 1);

            // Tambores com rodas dentadas, chumaceiras e, na ponta de cima, o motor com redutor.
            foreach (var (z, y) in new[] { (-End + Drum, T - Drum), (End - Drum, b - Drum) })
            {
                var o = V(0, y, z);
                Rod(k, Shine, o - X * 0.44f, o + X * 0.44f, 0.018f, 20);
                foreach (float x in new[] { -0.28f, -0.14f, 0, 0.14f, 0.28f }) At(k, "RealPaintWhite", o + X * x, X).Turn(24, (-0.02f, 0), (-0.02f, Drum - 0.018f), (0.02f, Drum - 0.018f), (0.02f, 0));
                foreach (int s in Sides)
                {
                    var p = o + X * (s * 0.404f);
                    At(k, "RealMotorGrey", p, X * s).Plate(Oblong(0.1f, 0.1f, 0.02f, 4), 0, 0.012f, 0.002f, 0.8f);
                    At(k, "RealMotorGrey", p, X * s).Turn(26, (0.012f, 0.036f), (0.026f, 0.032f), (0.026f, 0));
                    foreach (int u in Sides) foreach (int v in Sides) Bolts(k, p + V(s * 0.012f, u * 0.037f, v * 0.037f), default, 1, X * s, 0.012f);
                }
            }
            const string motor = "RealMotorBlue";
            float high = Mathf.Max(T, b), mz = down ? Drum - End : End - Drum, inw = down ? 1 : -1;
            var g = V(0.5f, high - Drum, mz);
            At(k, motor, g, X).Plate(Oblong(0.15f, 0.16f, 0.03f, 5), -0.05f, 0.05f, 0.01f, 0.7f);
            foreach (int u in Sides) foreach (int v in Sides) Bolts(k, g + V(0.05f, u * 0.055f, v * 0.055f), default, 1, X, 0.012f);
            Label(k, Sign, g + V(0, 0.0005f, inw * -0.0755f), Z * -inw, 0.05f, 0.025f, Plaque);
            Motor(k, motor, "RealGrilleBlue", g + X * 0.17f, X, 0.064f, 0.23f, 0);
            Box(k, Steel, g + V(-0.02f, -0.02f, inw * 0.11f), 0.012f, 0.04f, 0.14f, 0.002f, 1);
            Vector3 box = g + V(0.156f, 0.09f, 0), pipe = V(0.412f, high - 0.095f, mz + inw * 0.2f);
            At(k, Black, pipe - X * 0.008f, X).Turn(14, (0, 0.016f), (0.014f, 0.016f), (0.018f, 0.011f), (0.026f, 0.011f), (0.026f, 0));
            Wire(k, 0.007f, 0.035f, box, box + V(0, 0.045f, inw * 0.02f), V(pipe.x + 0.1f, pipe.y + 0.03f, pipe.z), pipe);
        }

        static Vector2[] Ring(float x, float y, float r)
        {
            int n = Mold.Rough ? 3 : 8;
            var p = new Vector2[n];
            for (int i = 0; i < n; i++) { float t = i * Mathf.PI * 2 / n; p[i] = V2(x + Mathf.Cos(t) * r, y + Mathf.Sin(t) * r); }
            return p;
        }

        /// <summary>O que cada nível tem: batente e semáforo onde se entra, número, guardas à volta do buraco e, em baixo, o quadro elétrico.</summary>
        public static void Floor(On k, int level, int levels, bool down)
        {
            float y = level * Level, z = -Edge - 0.06f;
            Number(k, level, y, z);
            if (down ? level > 0 : level < levels - 1) Gate(k, y, -Edge, z);
            if (level > 0) foreach (int s in Sides) Rail(k, V(s * 0.66f, y, -2), V(s * 0.66f, y, 2));
            else
            {
                // Quadro num pé, do lado de quem vê, por baixo da parte alta da rampa.
                Vector3 c = V(0.82f, 1.3f, down ? -1.3f : 1.3f);
                foreach (int s in Sides) Box(k, Galva, V(c.x - 0.02f, 0.77f, c.z + s * 0.085f), 0.04f, 1.52f, 0.025f, 0.002f, 1);
                Box(k, Galva, V(c.x - 0.02f, 0.006f, c.z), 0.2f, 0.012f, 0.3f, 0.002f, 1);
                foreach (int s in Sides) Bolts(k, V(c.x - 0.09f, 0.012f, c.z + s * 0.13f), V(c.x + 0.05f, 0.012f, c.z + s * 0.13f), 2, Y, 0.014f);
                Board(k, c, 0.14f);
            }
        }
    }
}
