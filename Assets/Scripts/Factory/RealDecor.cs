using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Objetos que dão vida à fábrica e não fazem nada. Os de parede têm a origem no chão, encostada à parede, com x ao
    /// comprido dela e z para dentro da sala.
    /// </summary>
    public static class RealDecor
    {
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Sign = "RealSigns", Galva = "RealGalva", Bolt = "RealBolt", Dark = "RealFrame", Black = "RealBlack", Steel = "RealSteel", Yellow = "RealYellow", Red = "RealRed", White = "RealPaintWhite", Alu = "RealAlu", Rubber = "RealRubber";

        /// <summary>Desenhos da folha dos sinais.</summary>
        public enum Drawing { Extintor, Capacete, Óculos, Ouvidos, Empilhadora, Eletricidade, Peões }

        static Rect Cell(Drawing d) => new Rect((int)d % 4 * 0.25f, (int)d < 4 ? 0.5f : 0, 0.25f, 0.5f);
        static readonly Rect Meter = new Rect(0.75f, 0.25f, 0.125f, 0.25f), Gauge = new Rect(0.875f, 0.25f, 0.125f, 0.25f), Notice = new Rect(0.75f, 0, 0.25f, 0.25f);

        /// <summary>Quantos triângulos tem o último objeto feito.</summary>
        public static int Triangles { get; private set; }

        static float Any(float i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + 4.1f) * 43758.547f, 1);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 V(float x, float y) => new Vector2(x, y);

        static Transform Done(Link k)
        {
            Triangles = k.Show();
            return k.t;
        }

        /// <summary>O que é fino ou está pintado não faz sombra.</summary>
        static void Flat(Transform t) { foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off; }

        // ---------- Peças comuns ----------

        /// <summary>Virado para a sala, à volta de um ponto.</summary>
        static Mold F(Link k, string mat, float x, float y, float z) => k.On(mat, V(x, y, z), X, Y, Z);
        /// <summary>Visto de cima, com o eixo para cima.</summary>
        static Mold U(Link k, string mat, float x, float y, float z) => k.On(mat, V(x, y, z), X, Z, Y);
        /// <summary>Com o eixo ao comprido da parede.</summary>
        static Mold A(Link k, string mat, float x, float y, float z) => k.On(mat, V(x, y, z), Z, Y, X);

        static void Box(Link k, string mat, float x0, float x1, float y0, float y1, float z0, float z1, float bevel = 0.002f, float worn = 0.6f) =>
            F(k, mat, (x0 + x1) / 2, (y0 + y1) / 2, 0).Plate(Mold.Rect(x1 - x0, y1 - y0, 0), z0, z1, bevel, worn);

        /// <summary>Chapa dobrada: a linha vê-se de frente e a largura é para a sala.</summary>
        static void Strip(Link k, string mat, Vector3 o, float thick, float wide, float bend, params Vector2[] line) =>
            k.On(mat, o, X, Y, Z).Sweep(Mold.Thick(Mold.Bend(bend, 4, line), thick), new List<(Vector3, Vector3, float)> { (Z * (-wide / 2), X, 0), (Z * (wide / 2), X, wide) }, 99, 1);

        static void Screw(Link k, float x, float y, float z, float r = 0.005f) => F(k, Bolt, x, y, z).Turn(10, (0, r), (r * 0.4f, r * 0.85f), (r * 0.6f, 0));

        /// <summary>Riscas inclinadas numa face de w por h: só o bocado de cada uma que cabe lá dentro.</summary>
        static void Stripes(Link k, string mat, Vector3 o, Vector3 u, Vector3 n, float w, float h, float step, float from, float lean)
        {
            for (float a = -step * 2 - w; a < h + w; a += step)
            {
                var p = new List<Vector2> { V(-w / 2, 0), V(w / 2, 0), V(w / 2, h), V(-w / 2, h) };
                foreach (int side in Sides)
                {
                    // Fica o que está entre as duas retas y = lean x + a + from (+ meia risca).
                    float D(Vector2 q) => (q.y - lean * q.x - a - from - (side > 0 ? 0 : step / 2)) * side;
                    var keep = new List<Vector2>();
                    for (int i = 0; i < p.Count; i++)
                    {
                        Vector2 s = p[i], e = p[(i + 1) % p.Count];
                        float ds = D(s), de = D(e);
                        if (ds >= 0) keep.Add(s);
                        if (ds >= 0 != de >= 0) keep.Add(Vector2.Lerp(s, e, ds / (ds - de)));
                    }
                    p = keep;
                }
                for (int i = p.Count - 1; i >= 0; i--) if (p.Count > 0 && (p[i] - p[(i + 1) % p.Count]).magnitude < 1e-4f) p.RemoveAt(i);
                if (p.Count >= 3) k.On(mat, o, u, Y, n).Plate(p.ToArray(), 0, 0.0012f);
            }
        }

        /// <summary>
        /// Um bocado da folha dos sinais colado num contorno, com size de lado ao todo. Para quem olha, a direita é o lado
        /// de -x, por isso a folha lê-se ao contrário de x.
        /// </summary>
        static void Print(Link k, float x, float y, float z, float w, float h, Rect part, Vector2[] o)
        {
            var m = F(k, Sign, x, y, z);
            Vector2 At(Vector2 p) => V(part.x + (0.5f - p.x / w) * part.width, part.y + (p.y / h + 0.5f) * part.height);
            int c = m.Put(default, Z, default, At(default), 0);
            for (int i = 0; i < o.Length; i++) m.Put(V(o[i].x, o[i].y, 0), Z, o[i], At(o[i]), 0);
            for (int i = 0; i < o.Length; i++) m.Tri(c, c + 1 + i, c + 1 + (i + 1) % o.Length);
        }

        /// <summary>Placa de alumínio com um desenho.</summary>
        static void Plaque(Link k, Drawing d, float x, float y, float z, float size)
        {
            const float t = 0.002f;
            Vector2[] o;
            if (d == Drawing.Extintor) F(k, Alu, x, y, z).Plate(o = Mold.Rect(size, size, size * 0.02f, 2), 0, t, 0.0004f, 1);
            else if (d is Drawing.Empilhadora or Drawing.Eletricidade)
            {
                // Os mesmos cantos do desenho, em 512 avos do lado.
                Vector3 P(float px, float py, float r) => V((px / 512 - 0.5f) * size, (0.5f - py / 512) * size, r / 512 * size);
                Vector3 a = P(14, 467, 33), b = P(498, 467, 33), c = P(256, 2, 33);
                F(k, Alu, x, y, z).Plate(o = Mold.Round(5, (a.x, a.y, a.z), (b.x, b.y, b.z), (c.x, c.y, c.z)), 0, t, 0.0004f, 1);
            }
            else F(k, Alu, x, y, z).Plate(o = Disc(size * 0.496f, 48), 0, t);
            Print(k, x, y, z + t + 0.0004f, size, size, Cell(d), Grow(o, -size * 0.004f));
        }

        // ---------- 1: extintor ----------

        public static Transform Extinguisher(Transform parent)
        {
            var k = new Link("Extintor", parent);
            const float y = 0.82f, z = 0.165f, r = 0.08f;
            U(k, Red, 0, y, z).Turn(44, (0, 0), (0, r - 0.012f), (0.004f, r - 0.005f), (0.014f, r - 0.0015f), (0.03f, r), (0.031f, r + 0.0012f), (0.036f, r + 0.0012f), (0.037f, r), (0.392f, r), (0.393f, r + 0.0012f), (0.398f, r + 0.0012f), (0.399f, r),
                (0.418f, r - 0.003f), (0.436f, r - 0.011f), (0.452f, r - 0.025f), (0.462f, r - 0.043f), (0.467f, 0.026f), (0.488f, 0.024f), (0.488f, 0));
            // Base de borracha, e a etiqueta colada à volta da frente.
            U(k, Black, 0, y, z).Turn(40, (-0.012f, 0), (-0.012f, r - 0.004f), (0.002f, r + 0.0025f), (0.02f, r + 0.003f), (0.022f, r - 0.002f));
            var rows = new Vector3[2][];
            const int n = 20;
            for (int i = 0; i < 2; i++)
            {
                rows[i] = new Vector3[n + 1];
                for (int j = 0; j <= n; j++) { float a = Mathf.Lerp(-64, 64, j / (float)n) * Mathf.Deg2Rad; rows[i][j] = V(Mathf.Sin(a) * (r + 0.0008f), i * 0.155f, Mathf.Cos(a) * (r + 0.0008f)); }
            }
            F(k, Sign, 0, y + 0.17f, z).Loft(rows, p => V(p.x, 0, p.z), true, (i, j) => V(Notice.x + Notice.width * (1 - j / (float)n), Notice.y + Notice.height * i));
            // Válvula: porca, corpo e manómetro virado para a frente.
            const float top = y + 0.488f;
            U(k, Steel, 0, top - 0.006f, z).Nut(0, 0.046f, 0.016f);
            U(k, "RealBrass", 0, top + 0.01f, z).Turn(24, (0, 0.017f), (0.01f, 0.017f), (0.012f, 0.014f), (0.046f, 0.014f), (0.048f, 0));
            A(k, "RealBrass", -0.034f, top + 0.032f, z).Turn(16, (0, 0.0085f), (0.034f, 0.0085f));
            F(k, Steel, 0, top + 0.03f, z + 0.008f).Turn(28, (0, 0.008f), (0.012f, 0.008f), (0.012f, 0.0165f), (0.024f, 0.0175f), (0.026f, 0.016f), (0.0245f, 0.0145f), (0.0245f, 0));
            Print(k, 0, top + 0.03f, z + 0.0332f, 0.029f, 0.029f, Gauge, Disc(0.0142f));
            // Pega em baixo, gatilho em cima, com o eixo, a cavilha e o selo.
            Strip(k, Black, V(0, top, z), 0.013f, 0.024f, 0.016f, V(-0.018f, 0.05f), V(0.026f, 0.048f), V(0.112f, 0.027f), V(0.126f, 0.008f));
            Strip(k, Black, V(0, top, z), 0.014f, 0.022f, 0.018f, V(-0.022f, 0.062f), V(0.006f, 0.08f), V(0.114f, 0.114f), V(0.134f, 0.108f));
            foreach (int s in Sides) F(k, Black, 0, 0, 0).Plate(new[] { V(-0.022f, top + 0.046f), V(0.018f, top + 0.046f), V(0.012f, top + 0.08f), V(-0.016f, top + 0.074f) }, z + s * 0.0125f - 0.001f, z + s * 0.0125f + 0.001f, 0, 1);
            F(k, Steel, -0.006f, top + 0.064f, z).Turn(10, (-0.018f, 0), (-0.018f, 0.004f), (0.018f, 0.004f), (0.018f, 0));
            F(k, Steel, 0.02f, top + 0.061f, z).Turn(8, (-0.02f, 0.0014f), (0.024f, 0.0014f));
            var ring = new Vector3[10];
            for (int i = 0; i < 10; i++) ring[i] = V(0.02f + Mathf.Sin(i * Mathf.PI / 4.5f) * 0.012f, top + 0.049f + Mathf.Cos(i * Mathf.PI / 4.5f) * 0.012f, z + 0.024f);
            k.On(Steel, default, X, Y, Z).Pipe(0.0012f, 0.004f, ring);
            F(k, Red, 0.031f, top + 0.03f, z + 0.024f).Plate(Mold.Rect(0.014f, 0.02f, 0.003f, 2), 0, 0.003f, 0.0005f);
            // Mangueira presa ao lado, com o bico para baixo.
            k.On("RealHose", default, X, Y, Z).Pipe(0.0095f, 0.055f, V(-0.034f, top + 0.032f, z), V(-0.108f, top + 0.032f, z), V(-0.108f, y + 0.2f, z));
            k.On(Black, V(-0.108f, y + 0.205f, z), X, Z, -Y).Turn(24, (0, 0.0095f), (0.001f, 0.0125f), (0.03f, 0.0135f), (0.034f, 0.011f), (0.05f, 0.0125f), (0.15f, 0.019f), (0.152f, 0.016f), (0.12f, 0));
            A(k, Steel, -0.046f, top + 0.032f, z).Turn(6, (0, 0.0135f), (0.013f, 0.0135f), (0.013f, 0.009f));
            U(k, Black, -0.108f, y + 0.25f, z).Turn(16, (0, 0.0095f), (0, 0.0125f), (0.016f, 0.0125f), (0.016f, 0.0095f));
            Box(k, Black, -0.098f, -0.076f, y + 0.25f, y + 0.266f, z - 0.005f, z + 0.005f, 0.001f);
            // Suporte: duas cintas com chapa à parede.
            foreach (float h in new[] { 0.09f, 0.36f })
            {
                U(k, Dark, 0, y + h, z).Turn(40, (0, r), (0, r + 0.003f), (0.022f, r + 0.003f), (0.022f, r));
                Box(k, Dark, -0.032f, 0.032f, y + h - 0.012f, y + h + 0.034f, 0.05f, 0.055f, 0.001f, 1);
                foreach (int s in Sides) { Box(k, Dark, s * 0.028f - 0.002f, s * 0.028f + 0.002f, y + h, y + h + 0.022f, 0.055f, z - 0.07f, 0.0005f, 1); Screw(k, s * 0.018f, y + h + 0.011f, 0.055f); }
            }
            Box(k, Dark, -0.02f, 0.02f, y + 0.05f, y + 0.44f, 0.046f, 0.052f, 0.001f, 1);
            Plaque(k, Drawing.Extintor, 0, 1.72f, 0.05f, 0.21f);
            foreach (int a in Sides) foreach (int b in Sides) Screw(k, a * 0.092f, 1.72f + b * 0.092f, 0.0524f, 0.004f);
            var t = Done(k);
            var floor = new Link("Marca no chão", t);
            U(floor, Red, 0, 0, 0.34f).Plate(Mold.Rect(0.52f, 0.34f, 0.004f, 1), 0, 0.0016f);
            Triangles += floor.Show();
            Flat(floor.t);
            return t;
        }

        // ---------- 2: quadro elétrico ----------

        /// <summary>Altura a que os tubos do quadro entram na calha do teto, e afastamento deles.</summary>
        public const float PipeEnd = 4.98f, PipeZ = 0.12f, PipeGap = 0.085f;

        public static Transform Cabinet(Transform parent)
        {
            var k = new Link("Quadro elétrico", parent);
            const string Grey = "RealCabinet";
            const float w = 1.2f, foot = 0.1f, top = 2, back = 0.07f, face = 0.47f, skin = 0.022f;
            Box(k, Dark, -w / 2 + 0.02f, w / 2 - 0.02f, 0, foot, back + 0.02f, face - 0.01f, 0.003f, 1);
            Box(k, Grey, -w / 2, w / 2, foot, top - 0.02f, back, face, 0.003f);
            Box(k, Grey, -w / 2 - 0.008f, w / 2 + 0.008f, top - 0.02f, top, back, face + skin + 0.008f, 0.004f);
            // O escuro que se vê nas juntas das portas.
            Box(k, Black, -w / 2 + 0.006f, w / 2 - 0.006f, foot + 0.006f, top - 0.026f, face, face + 0.002f, 0);
            foreach (int s in Sides)
            {
                float mid = s * (w / 4 - 0.001f);
                F(k, Grey, mid, (foot + top - 0.02f) / 2, 0).Other(s * 0.7f, 0).Plate(Mold.Rect(w / 2 - 0.012f, top - 0.02f - foot - 0.016f, 0.006f, 3), face + 0.002f, face + skin, 0.004f, 0.5f);
                k.On(Grey, default, X, Y, Z).Other(0, 0);
                foreach (float y in new[] { 0.34f, 1.05f, 1.76f })
                {
                    U(k, Black, s * (w / 2 - 0.002f), y - 0.045f, face + skin - 0.002f).Turn(14, (0, 0), (0, 0.009f), (0.043f, 0.009f), (0.0435f, 0.0075f), (0.0465f, 0.0075f), (0.047f, 0.009f), (0.09f, 0.009f), (0.09f, 0));
                    Box(k, Black, Mathf.Min(s * (w / 2 - 0.045f), s * (w / 2 - 0.004f)), Mathf.Max(s * (w / 2 - 0.045f), s * (w / 2 - 0.004f)), y - 0.04f, y + 0.04f, face + skin, face + skin + 0.006f, 0.002f, 0);
                }
                // Puxador de embutir, com o canhão da chave.
                float hx = s * 0.045f;
                F(k, Black, hx, 1.06f, face + skin).Plate(Mold.Rect(0.034f, 0.2f, 0.012f, 4), 0, 0.007f, 0.0015f);
                F(k, Black, hx, 1.075f, face + skin).Plate(Mold.Rect(0.023f, 0.13f, 0.009f, 4), 0.007f, 0.024f, 0.004f);
                F(k, Steel, hx, 0.984f, face + skin).Turn(16, (0.007f, 0.0095f), (0.011f, 0.009f), (0.011f, 0));
                F(k, Black, hx, 0.984f, face + skin).Plate(Mold.Rect(0.002f, 0.009f, 0), 0.011f, 0.0113f);
            }
            const float door = face + skin;
            // Grelha com filtro, em baixo da porta direita de quem olha.
            const float gx = -0.3f, gy = 0.36f, g = 0.25f;
            Box(k, Black, gx - g / 2 + 0.01f, gx + g / 2 - 0.01f, gy - g / 2 + 0.01f, gy + g / 2 - 0.01f, door, door + 0.002f, 0);
            foreach (int s in Sides) { Box(k, Grey, gx + s * (g / 2 - 0.011f) - 0.011f, gx + s * (g / 2 - 0.011f) + 0.011f, gy - g / 2, gy + g / 2, door, door + 0.014f, 0.003f); Box(k, Grey, gx - g / 2 + 0.02f, gx + g / 2 - 0.02f, gy + s * (g / 2 - 0.011f) - 0.011f, gy + s * (g / 2 - 0.011f) + 0.011f, door, door + 0.014f, 0.003f); }
            for (int i = 0; i < 11; i++) k.On(Grey, V(gx, gy - g / 2 + 0.032f + i * 0.0188f, door + 0.007f), X, (Y + Z * 0.75f).normalized, (Z - Y * 0.75f).normalized).Plate(Mold.Rect(g - 0.044f, 0.013f, 0), -0.0008f, 0.0008f);
            // Na outra porta: voltímetro, três sinalizadores e o interruptor geral.
            const float cx = 0.33f;
            F(k, Black, cx, 1.62f, door).Plate(Mold.Rect(0.1f, 0.1f, 0.005f, 2), 0, 0.011f, 0.0025f);
            Print(k, cx, 1.62f, door + 0.0114f, 0.084f, 0.084f, Meter, Mold.Rect(0.083f, 0.083f, 0));
            // O verde está aceso.
            new Kit().At(V(cx + 0.07f, 1.47f, door), Quaternion.Euler(90, 0, 0)).Cyl(Y * 0.004f, 0.0122f, 0.0118f, 0.008f, 20, Pal.GlowGreen).Cyl(Y * 0.012f, 0.0118f, 0.007f, 0.005f, 20, Pal.GlowGreen).Build("Luz", k.t);
            foreach (var (i, mat) in new[] { (-1, Black), (0, White), (1, Red) })
            {
                F(k, Steel, cx - i * 0.07f, 1.47f, door).Turn(24, (0, 0.016f), (0.005f, 0.0155f), (0.0065f, 0.0125f));
                if (i >= 0) F(k, mat, cx - i * 0.07f, 1.47f, door).Turn(20, (0.004f, 0.0122f), (0.012f, 0.0115f), (0.0165f, 0.008f), (0.018f, 0));
            }
            F(k, Yellow, cx, 1.27f, door).Plate(Mold.Rect(0.096f, 0.096f, 0.006f, 2), 0, 0.006f, 0.0015f);
            F(k, Red, cx, 1.27f, door).Turn(32, (0.006f, 0.034f), (0.018f, 0.032f), (0.02f, 0.029f), (0.02f, 0));
            F(k, Red, cx, 1.257f, door).Plate(Mold.Rect(0.02f, 0.078f, 0.009f, 4), 0.02f, 0.042f, 0.004f);
            foreach (int a in Sides) foreach (int b in Sides) Screw(k, cx + a * 0.04f, 1.27f + b * 0.04f, door + 0.006f, 0.0035f);
            Plaque(k, Drawing.Eletricidade, -0.3f, 1.5f, door, 0.2f);
            F(k, Alu, -0.5f, 1.9f, door).Plate(Mold.Rect(0.07f, 0.026f, 0.002f, 1), 0, 0.001f, 0.0002f, 1);
            // Tubos pela parede acima, com braçadeiras numa calha.
            for (int i = -1; i <= 1; i++)
            {
                k.On(Galva, default, X, Y, Z).Pipe(0.02f, 0.1f, V(i * PipeGap, top - 0.004f, PipeZ), V(i * PipeGap, PipeEnd, PipeZ));
                U(k, Galva, i * PipeGap, top, PipeZ).Turn(6, (0, 0.034f), (0.012f, 0.034f), (0.013f, 0.0215f)).Turn(20, (0.013f, 0.026f), (0.03f, 0.026f), (0.032f, 0.0205f));
                foreach (float y in new[] { 2.55f, 3.35f, 4.7f })
                {
                    U(k, Galva, i * PipeGap, y - 0.011f, PipeZ).Turn(20, (0, 0.0205f), (0, 0.0228f), (0.022f, 0.0228f), (0.022f, 0.0205f));
                    foreach (int s in Sides) Screw(k, i * PipeGap + s * 0.03f, y, PipeZ - 0.019f, 0.005f);
                }
            }
            foreach (float y in new[] { 2.55f, 3.35f, 4.7f }) Box(k, Galva, -0.16f, 0.16f, y - 0.02f, y + 0.02f, 0.05f, PipeZ - 0.02f, 0.002f);
            return Done(k);
        }

        // ---------- 3: calhas e condutas ----------

        /// <summary>
        /// Três linhas penduradas ao longo de z: cabos, ar e cabos finos. A origem é no chão, por baixo da calha larga, que
        /// começa encostada à parede; high é a face de baixo das vigas, que estão em x0 e x1.
        /// </summary>
        public static Transform Ceiling(Transform parent, float length, float high, float x0, float x1)
        {
            var k = new Link("Calhas e condutas", parent);
            // A z cresce para dentro da sala, como nos objetos de parede.
            const float duct = -1.2f, thin = -2.12f, r = 0.27f;
            float yd = high - 0.5f, yt = high - 0.46f, yn = high - 0.4f;
            float bar = high - 0.021f;
            int spans = Mathf.RoundToInt(length / 3);
            float span = length / spans;

            // Conduta: a costura em espiral é um anel inclinado a cada dois palmos.
            const float lean = 0.16f, seam = 0.24f;
            var ring = new List<(float, float)>();
            int seams = Mathf.FloorToInt((length - 0.2f) / seam);
            ring.Add((0.02f, r));
            for (int i = 1; i < seams; i++) { float z = 0.1f + i * seam; ring.Add((z - 0.0035f, r)); ring.Add((z, r + 0.005f)); ring.Add((z + 0.0035f, r)); }
            ring.Add((length - 0.02f, r));
            k.On(Galva, V(duct, yd, 0), X + Z * lean, Y, Z).Turn(30, ring.ToArray());
            foreach (float z in new[] { 0, length })
            {
                float s = z == 0 ? 1 : -1;
                k.On(Galva, V(duct, yd, z), X, Y, Z * s).Turn(30, (-0.03f, 0), (-0.03f, r + 0.006f), (0.07f, r + 0.006f), (0.07f, r));
            }
            for (int i = 0; i <= spans; i++)
            {
                float z = Mathf.Clamp(i * span, 0.35f, length - 0.35f);
                // Travessa de calha de viga a viga, e daí os varões.
                k.On(Galva, V((x0 + x1) / 2, bar, z), Z, Y, X).Plate(Mold.Rect(0.041f, 0.041f, 0.003f, 1), -(x1 - x0) / 2, (x1 - x0) / 2, 0.001f);
                foreach (float x in new[] { x0, x1 }) U(k, Dark, x, bar + 0.0205f, z).Plate(Mold.Rect(0.12f, 0.1f, 0.004f, 1), -0.006f, 0.001f, 0.001f);
                void Rod(float x, float low)
                {
                    U(k, Bolt, x, low, z).Turn(8, (0, 0.005f), (bar - low, 0.005f));
                    U(k, Bolt, x, bar - 0.034f, z).Nut(0, 0.018f, 0.009f);
                    U(k, Bolt, x, low, z).Nut(0.004f, 0.018f, 0.009f);
                }
                // Cinta da conduta, e junta entre dois troços ao lado dela.
                k.On(Galva, V(duct, yd, z), X, Y, Z).Turn(30, (-0.016f, r + 0.004f), (-0.016f, r + 0.0065f), (0.016f, r + 0.0065f), (0.016f, r + 0.004f));
                foreach (int s in Sides) { Box(k, Galva, duct + s * (r + 0.02f) - 0.022f, duct + s * (r + 0.02f) + 0.022f, yd - 0.004f, yd + 0.004f, z - 0.016f, z + 0.016f, 0.001f); Rod(duct + s * (r + 0.025f), yd - 0.014f); }
                if (i > 0 && i < spans) k.On(Galva, V(duct, yd, z + 0.12f), X, Y, Z).Turn(30, (0, r + 0.001f), (0, r + 0.016f), (0.004f, r + 0.017f), (0.008f, r + 0.0165f), (0.0085f, r + 0.013f), (0.01f, r + 0.0165f), (0.014f, r + 0.017f), (0.018f, r + 0.016f), (0.018f, r + 0.001f));
                // Trapézios das calhas.
                foreach (var (x, y, half) in new[] { (0f, yt, 0.27f), (thin, yn, 0.13f) })
                {
                    k.On(Galva, V(x, y - 0.022f, z), Z, Y, X).Plate(Mold.Rect(0.041f, 0.041f, 0.003f, 1), -half, half, 0.001f);
                    foreach (int s in Sides) Rod(x + s * (half - 0.025f), y - 0.058f);
                }
                if (i == spans) continue;
                // Saída de ar a meio de cada troço.
                float mid = z + span / 2;
                Box(k, Galva, duct - 0.2f, duct + 0.2f, yd - r - 0.09f, yd - r + 0.09f, mid - 0.13f, mid + 0.13f, 0.002f);
                Box(k, Galva, duct - 0.225f, duct + 0.225f, yd - r - 0.1f, yd - r - 0.088f, mid - 0.155f, mid + 0.155f, 0.002f);
                Box(k, Black, duct - 0.185f, duct + 0.185f, yd - r - 0.101f, yd - r - 0.099f, mid - 0.115f, mid + 0.115f, 0);
                for (int j = 0; j < 8; j++) k.On(Galva, V(duct, yd - r - 0.104f, mid - 0.098f + j * 0.028f), X, (Z + Y * 0.8f).normalized, (Y - Z * 0.8f).normalized).Plate(Mold.Rect(0.37f, 0.018f, 0), -0.0008f, 0.0008f);
            }

            // Calha em escada, com os cabos soltos por cima das travessas.
            foreach (int s in Sides) F(k, Galva, s * 0.2f, yt + 0.03f, 0).Plate(Mold.Rect(0.005f, 0.06f, 0), 0.03f, length, 0);
            for (float z = 0.18f; z < length - 0.05f; z += 0.3f) F(k, Galva, 0, yt + 0.012f, z).Plate(Mold.Rect(0.395f, 0.016f, 0), -0.014f, 0.014f, 0);
            void Cable(string mat, float x, float y, float cr, float seed)
            {
                int n = Mathf.CeilToInt(length / 1.1f);
                var p = new Vector3[n + 1];
                for (int i = 0; i <= n; i++) p[i] = V(x + (Any(seed + i) - 0.5f) * 0.008f, y + cr - (i % 3 == 1 ? 0.002f : 0), 0.03f + (length - 0.06f) * i / n);
                k.On(mat, default, X, Y, Z).Pipe(cr, 0.3f, p);
            }
            float at = -0.18f;
            foreach (float cr in new[] { 0.017f, 0.017f, 0.013f, 0.02f, 0.014f, 0.011f, 0.018f, 0.015f }) { Cable("RealHose", at + cr, yt + 0.02f, cr, at * 90); at += cr * 2 + 0.003f; }
            foreach (float cr in new[] { 0.009f, 0.009f, 0.009f }) { Cable("RealPaintOrange", at + cr + 0.008f, yt + 0.02f, cr, at * 70); at += cr * 2 + 0.002f; }
            // Calha estreita: fundo com rasgos.
            Box(k, Galva, thin - 0.075f, thin + 0.075f, yn, yn + 0.002f, 0.1f, length, 0);
            foreach (int s in Sides) Box(k, Galva, thin + s * 0.074f - 0.0015f, thin + s * 0.074f + 0.0015f, yn, yn + 0.045f, 0.1f, length, 0);
            for (float z = 0.2f; z < length - 0.1f; z += 0.15f) foreach (int s in Sides) k.On(Black, V(thin + s * 0.036f, yn, z), X, Z, -Y).Plate(Mold.Rect(0.011f, 0.05f, 0), 0, 0.0006f);
            foreach (var (x, cr, mat) in new[] { (-0.045f, 0.008f, "RealHose"), (-0.026f, 0.008f, "RealHose"), (0.0f, 0.01f, "RealAir"), (0.035f, 0.007f, "RealPaintOrange") }) Cable(mat, thin + x, yn + 0.002f, cr, x * 300);
            // O resto dos tubos que vêm do quadro.
            for (int i = -1; i <= 1; i++)
            {
                k.On(Galva, default, X, Y, Z).Pipe(0.02f, 0.1f, V(i * PipeGap, PipeEnd - 0.01f, PipeZ), V(i * PipeGap, yt - 0.04f, PipeZ));
                U(k, Black, i * PipeGap, yt - 0.04f, PipeZ).Turn(18, (0, 0.02f), (0, 0.025f), (0.03f, 0.025f), (0.06f, 0.016f), (0.07f, 0));
            }
            var t = Done(k);
            // Só se vê de baixo, como o resto do teto.
            foreach (var m in t.GetComponentsInChildren<MeshRenderer>()) m.gameObject.layer = FloorMirror.Ceiling;
            Flat(t);
            return t;
        }

        // ---------- 4: proteções ----------

        /// <summary>Pilar de aço no meio da sala, com a capa amarela em baixo.</summary>
        public static Transform Pillar(Transform parent, float high)
        {
            var k = new Link("Pilar protegido", parent);
            const float wide = 0.24f, skin = 0.014f;
            foreach (int s in Sides) U(k, Dark, 0, 0, s * (wide - skin) / 2).Plate(Mold.Rect(wide, skin, 0), 0.02f, high, 0.002f, 0.6f);
            U(k, Dark, 0, 0, 0).Plate(Mold.Rect(0.01f, wide - skin * 2, 0), 0.02f, high);
            U(k, Dark, 0, 0, 0).Plate(Mold.Rect(0.34f, 0.34f, 0.006f, 1), 0, 0.02f, 0.003f, 1);

            // Uma casca por cima da outra, com as cintas nos rebaixos entre elas.
            const float h = 0.235f, c = 0.06f, groove = 0.014f;
            Vector2[] Shell(float big)
            {
                var p = new List<(float, float, float)>();
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 2;
                    int cs = Mathf.RoundToInt(Mathf.Cos(a)), sn = Mathf.RoundToInt(Mathf.Sin(a));
                    void P(float x, float y, float r) => p.Add((x * cs - y * sn, x * sn + y * cs, r));
                    P(-big, -big, c);
                    P(-0.125f, -big, 0.008f); P(-0.11f, -big + groove, 0.008f); P(0.11f, -big + groove, 0.008f); P(0.125f, -big, 0.008f);
                }
                return Mold.Round(4, p.ToArray());
            }
            float low = 0.022f;
            foreach (var (y0, y1) in new[] { (low, 0.29f), (0.365f, 0.83f), (0.905f, 1.2f) }) U(k, Yellow, 0, 0, 0).Other(y0, y1).Plate(Shell(h), y0, y1, 0.012f, 0.8f);
            U(k, Yellow, 0, 0, 0).Other(0, 0);
            foreach (float y in new[] { 0.3275f, 0.8675f })
            {
                U(k, Yellow, 0, 0, 0).Plate(Mold.Rect(h * 2 - 0.034f, h * 2 - 0.034f, 0.05f, 5), y - 0.045f, y + 0.045f);
                U(k, "RealHose", 0, 0, 0).Plate(Mold.Rect(h * 2 - 0.014f, h * 2 - 0.014f, 0.056f, 6), y - 0.029f, y + 0.029f, 0.003f);
                Box(k, Black, 0.06f, 0.13f, y - 0.034f, y + 0.034f, h - 0.01f, h + 0.008f, 0.005f);
            }
            // Junta entre as duas metades.
            foreach (int s in Sides) foreach (var (y0, y1) in new[] { (low + 0.012f, 0.278f), (0.377f, 0.818f), (0.917f, 1.188f) }) Box(k, Rubber, s * (h - groove) - 0.0008f, s * (h - groove) + 0.0008f, y0, y1, -0.002f, 0.002f, 0);
            return Done(k);
        }

        /// <summary>Barreira baixa, ao longo de x, aparafusada ao chão.</summary>
        public static Transform Barrier(Transform parent, float length)
        {
            var k = new Link("Barreira", parent);
            const float r = 0.057f, high = 0.56f, y = 0.41f;
            foreach (int s in Sides)
            {
                float x = s * (length / 2 - 0.09f);
                U(k, Yellow, x, 0, 0).Plate(Mold.Rect(0.2f, 0.2f, 0.012f, 3), 0, 0.012f, 0.002f, 1);
                U(k, Yellow, x, 0, 0).Turn(36, (0.012f, r + 0.008f), (0.02f, r), (high - 0.006f, r), (high, r - 0.006f), (high, 0));
                // Riscas: anéis inclinados.
                foreach (float at in new[] { 0.13f, 0.29f }) k.On(Rubber, V(x, at, 0), X + Y * 0.75f, Z, Y).Turn(36, (0, r), (0, r + 0.0008f), (0.075f, r + 0.0008f), (0.075f, r));
                foreach (int a in Sides) foreach (int b in Sides) U(k, Bolt, x + a * 0.076f, 0, b * 0.076f).Nut(0.012f, 0.026f, 0.014f, a + b).Turn(8, (0.026f, 0.008f), (0.04f, 0.0075f), (0.04f, 0));
            }
            A(k, Yellow, 0, y, 0).Turn(32, (-length / 2 + 0.12f, 0.042f), (length / 2 - 0.12f, 0.042f));
            foreach (int s in Sides) A(k, Yellow, s * (length / 2 - 0.145f), y, 0).Turn(32, (-0.006f, 0.042f), (0, 0.0465f), (0.006f, 0.042f));
            return Done(k);
        }

        /// <summary>Proteção às riscas à volta de um pilar encostado à parede: tapa os dois cantos.</summary>
        public static Transform Corner(Transform parent)
        {
            var k = new Link("Canto protegido", parent);
            const float w = 0.46f, deep = 0.335f, t = 0.03f, high = 1.1f, step = 0.22f;
            foreach (int s in Sides)
            {
                // Cantoneira: a face da frente e a do lado, com a esquina redonda.
                var shape = Mold.Bend(0.016f, 4, V(s * (w / 2 - 0.1f), deep - t / 2), V(s * (w / 2 - t / 2), deep - t / 2), V(s * (w / 2 - t / 2), deep - 0.13f));
                var o = Mold.Thick(shape, t);
                int n = shape.Count;
                // Faz-se por troços retos, porque uma peça em L não tem um ponto que a veja toda.
                for (int i = 0; i + 1 < n; i++) U(k, Yellow, 0, 0, 0).Plate(new[] { o[i], o[i + 1], o[n * 2 - 2 - i], o[n * 2 - 1 - i] }, 0.012f, high, 0, 0.4f);
                Stripes(k, Rubber, V(s * (w / 2 - 0.065f), 0.016f, deep), X, Z, 0.07f, high - 0.02f, step, 0, s);
                Stripes(k, Rubber, V(s * w / 2, 0.016f, deep - 0.08f), Z * -s, X * s, 0.1f, high - 0.02f, step, 0.07f, s);
                foreach (float y in new[] { 0.1f, 0.55f, 1 }) Screw(k, s * (w / 2 - 0.065f), y, deep + 0.0012f, 0.008f);
            }
            // Chapa por trás, que as segura.
            Box(k, Dark, -w / 2 + 0.03f, w / 2 - 0.03f, 0.012f, high - 0.01f, deep - t - 0.004f, deep - t, 0.001f);
            foreach (int s in Sides) Box(k, Dark, s * (w / 2 - t - 0.002f) - 0.002f, s * (w / 2 - t - 0.002f) + 0.002f, 0.012f, high - 0.01f, 0.07f, deep - t, 0.001f);
            return Done(k);
        }

        // ---------- 5: painel de ferramentas ----------

        /// <summary>Bocado de uma ferramenta, visto de frente: serve para ela e para o contorno pintado na placa.</summary>
        readonly struct Part
        {
            public readonly Vector2[] o;
            public readonly string mat;
            public readonly float z0, z1, bevel;
            public Part(string mat, float z0, float z1, float bevel, Vector2[] o) => (this.mat, this.z0, this.z1, this.bevel, this.o) = (mat, z0, z1, bevel, o);
        }

        static Vector2[] At(Vector2[] o, float x, float y, float turn = 0)
        {
            float c = Mathf.Cos(turn * Mathf.Deg2Rad), s = Mathf.Sin(turn * Mathf.Deg2Rad);
            return System.Array.ConvertAll(o, p => V(x + p.x * c - p.y * s, y + p.x * s + p.y * c));
        }

        static Vector2[] Disc(float r, int n = 24)
        {
            var o = new Vector2[n];
            for (int i = 0; i < n; i++) o[i] = V(Mathf.Cos(i * Mathf.PI * 2 / n) * r, Mathf.Sin(i * Mathf.PI * 2 / n) * r);
            return o;
        }

        /// <summary>Contorno maior por igual: cada lado anda d para fora.</summary>
        static Vector2[] Grow(Vector2[] o, float d)
        {
            float area = 0;
            for (int i = 0; i < o.Length; i++) { var (a, b) = (o[i], o[(i + 1) % o.Length]); area += a.x * b.y - b.x * a.y; }
            var p = new Vector2[o.Length];
            for (int i = 0; i < o.Length; i++)
            {
                Vector2 N(Vector2 a, Vector2 b) { var e = ((b - a) * 100).normalized; return area > 0 ? V(e.y, -e.x) : V(-e.y, e.x); }
                Vector2 m = N(o[(i + o.Length - 1) % o.Length], o[i]), n = N(o[i], o[(i + 1) % o.Length]), t = (m + n).normalized;
                p[i] = o[i] + t * (d / Mathf.Max(0.5f, Vector2.Dot(t, n)));
            }
            return p;
        }

        public static Transform Tools(Transform parent)
        {
            var k = new Link("Painel de ferramentas", parent);
            const float w = 2, y0 = 1.02f, y1 = 2, face = 0.092f;
            F(k, "RealPeg", 0, (y0 + y1) / 2, 0).Plate(Mold.Rect(w - 0.02f, y1 - y0 - 0.02f, 0), face - 0.002f, face);
            foreach (int s in Sides)
            {
                Box(k, Dark, s * (w / 2 - 0.012f) - 0.012f, s * (w / 2 - 0.012f) + 0.012f, y0, y1, 0.05f, face + 0.006f, 0.002f, 1);
                float y = s < 0 ? y0 : y1 - 0.024f;
                Box(k, Dark, -w / 2 + 0.024f, w / 2 - 0.024f, y, y + 0.024f, 0.05f, face + 0.006f, 0.002f, 1);
                foreach (float a in new[] { -0.85f, 0, 0.85f }) Screw(k, a, y + 0.012f, face + 0.006f, 0.006f);
            }

            /// Desenha a ferramenta e, por baixo, a mancha branca com a forma dela.
            void Tool(float x, float y, bool there, Vector2[] hooks, params Part[] parts)
            {
                foreach (var p in parts)
                {
                    F(k, White, x, y, face).Plate(Grow(p.o, 0.0065f), 0, 0.0007f);
                    if (there) F(k, p.mat, x, y, face).Other(x, y).Plate(p.o, p.z0, p.z1, p.bevel, 0.8f);
                }
                F(k, White, x, y, face).Other(0, 0);
                foreach (var h in hooks)
                {
                    k.On(Galva, V(x, y, face), X, Y, Z).Pipe(0.0024f, 0.006f, V(h.x, h.y, -0.002f), V(h.x, h.y, 0.032f), V(h.x, h.y + 0.014f, 0.034f));
                    F(k, Galva, x + h.x, y + h.y, face).Plate(Mold.Rect(0.014f, 0.022f, 0.003f, 1), 0.0005f, 0.002f, 0.0004f, 1);
                }
            }

            // Chaves de bocas e luneta, da maior para a mais pequena.
            for (int i = 0; i < 9; i++)
            {
                float l = 0.31f - i * 0.0225f, r = 0.021f - i * 0.00135f, b = r * 1.05f, x = 0.9f - i * 0.072f + i * i * 0.0012f, y = 1.9f;
                const float a = 0.006f, t = 0.011f;
                var hook = new[] { V(0, 0.002f - r * 0.35f) };
                var shank = new[] { V(-r * 0.42f, -r), V(-r * 0.34f, -l + b), V(r * 0.34f, -l + b), V(r * 0.42f, -r) };
                // A boca: meia-lua em baixo e dois dentes inclinados quinze graus.
                var jaw = new List<Vector2>();
                for (int j = 0; j <= 10; j++) { float q = (180 + j * 18) * Mathf.Deg2Rad; jaw.Add(V(Mathf.Cos(q) * b * 1.12f, Mathf.Sin(q) * b * 1.12f)); }
                Tool(x, y, i != 5, hook,
                    new Part(Steel, a, t, 0.0012f, shank),
                    new Part(Steel, a - 0.001f, t + 0.001f, 0.001f, At(jaw.ToArray(), 0, -l, 195)),
                    new Part(Steel, a - 0.001f, t + 0.001f, 0.001f, At(new[] { V(-b * 1.12f, 0), V(-b * 0.55f, 0), V(-b * 0.55f, b * 0.95f), V(-b * 0.95f, b * 0.75f) }, 0, -l, 195)),
                    new Part(Steel, a - 0.001f, t + 0.001f, 0.001f, At(new[] { V(b * 1.12f, 0), V(b * 0.95f, b * 0.75f), V(b * 0.55f, b * 0.95f), V(b * 0.55f, 0) }, 0, -l, 195)));
                F(k, White, x, y, face).Plate(Disc(r + 0.0065f), 0, 0.0007f);
                if (i == 5) continue;
                F(k, Steel, x, y, face).Turn(28, (a - 0.001f, r * 0.58f), (a - 0.001f, r * 0.95f), (a, r), (t, r), (t + 0.001f, r * 0.95f), (t + 0.001f, r * 0.58f)).Turn(12, (t + 0.001f, r * 0.58f), (a - 0.001f, r * 0.58f));
            }

            // Quatro chaves de fendas em duas cores.
            for (int i = 0; i < 4; i++)
            {
                float l = 0.13f - i * 0.018f, x = 0.22f - i * 0.062f, y = 1.91f, r = 0.0155f - i * 0.001f;
                Tool(x, y, false, new Vector2[0], new Part(null, 0, 0, 0, Mold.Rect(r * 2, 0.1f, 0.008f, 3)), new Part(null, 0, 0, 0, At(Mold.Rect(0.007f, l, 0), 0, -0.05f - l / 2)));
                const float z = 0.022f;
                k.On(i % 2 == 0 ? Yellow : Red, V(x, y + 0.05f, face + z), X, Z, -Y).Turn(18, (0, 0), (0.001f, r * 0.7f), (0.007f, r), (0.05f, r), (0.06f, r * 0.8f), (0.072f, r * 0.72f), (0.084f, r * 0.9f), (0.09f, r * 0.6f));
                k.On(Black, V(x, y + 0.05f, face + z), X, Z, -Y).Turn(18, (0.016f, r), (0.017f, r + 0.0008f), (0.026f, r + 0.0008f), (0.027f, r)).Turn(18, (0.034f, r), (0.035f, r + 0.0008f), (0.044f, r + 0.0008f), (0.045f, r));
                k.On(Steel, V(x, y - 0.04f, face + z), X, Z, -Y).Turn(12, (0, 0.0032f), (l - 0.012f, 0.0032f), (l, 0.0034f), (l, 0));
                // Argola da calha onde entram.
                U(k, Galva, x, y - 0.045f, face + z).Turn(16, (0, 0.009f), (0, 0.0115f), (0.004f, 0.0115f), (0.004f, 0.009f));
                Box(k, Galva, x - 0.004f, x + 0.004f, y - 0.045f, y - 0.041f, face, face + z - 0.01f, 0);
            }

            // Martelos: cabo de madeira e cabeça de aço.
            var wood = new Kit();
            foreach (var (x, size) in new[] { (-0.1f, 1f), (-0.27f, 0.8f) })
            {
                float l = 0.3f * size, h = 0.016f * size;
                const float y = 1.9f;
                Tool(x, y, false, new[] { V(-0.035f, -h - 0.004f), V(0.035f, -h - 0.004f) }, new Part(null, 0, 0, 0, At(Mold.Rect(0.026f * size, l, 0.006f, 2), 0, -l / 2)), new Part(null, 0, 0, 0, Mold.Rect(0.12f * size, h * 2, 0.003f, 1)));
                const float z = 0.026f;
                wood.Box(V(x, y - l / 2 + h * 1.3f, face + z), V(0.023f * size, l + h * 2.4f, 0.017f), Pal.WoodLight, 0.007f);
                A(k, Steel, x, y, face + z).Plate(Mold.Rect(h * 1.9f, h * 1.9f, 0.004f, 2), -0.022f * size, 0.026f * size, 0.002f, 1);
                A(k, Steel, x, y, face + z).Turn(20, (0.026f * size, h * 0.8f), (0.044f * size, h * 0.8f), (0.046f * size, h), (0.058f * size, h), (0.06f * size, h * 0.88f), (0.06f * size, 0));
                F(k, Steel, x, y, face + z).Plate(new[] { V(-0.022f * size, -h), V(-0.022f * size, h), V(-0.058f * size, -h * 0.1f), V(-0.06f * size, -h * 0.75f) }, -h * 0.9f, h * 0.9f, 0.0015f, 1);
            }
            wood.Build("Cabos", k.t).GetComponent<MeshRenderer>().sharedMaterial = Mats.Sample("RealPine");

            // Dois alicates.
            foreach (var (x, grip) in new[] { (-0.46f, Red), (-0.59f, "RealPaintBlue") })
            {
                var p = new List<Part>();
                foreach (int s in Sides)
                {
                    p.Add(new Part(Steel, 0.008f, 0.018f, 0.0015f, s < 0 ? new[] { V(-0.013f, -0.008f), V(-0.001f, -0.008f), V(-0.001f, 0.052f), V(-0.007f, 0.052f), V(-0.013f, 0.018f) } : new[] { V(0.001f, -0.008f), V(0.013f, -0.008f), V(0.013f, 0.018f), V(0.007f, 0.052f), V(0.001f, 0.052f) }));
                    p.Add(new Part(grip, 0.007f, 0.02f, 0.004f, new[] { V(s * 0.006f, -0.006f), V(s * 0.017f, -0.01f), V(s * 0.032f, -0.07f), V(s * 0.024f, -0.07f) }));
                    p.Add(new Part(grip, 0.007f, 0.02f, 0.004f, At(Mold.Rect(0.0125f, 0.085f, 0.005f, 3), s * 0.0285f, -0.108f, s * 2)));
                }
                Tool(x, 1.86f, true, new[] { V(0, -0.026f) }, p.ToArray());
                F(k, Steel, x, 1.862f, face).Turn(18, (0.018f, 0.0085f), (0.0205f, 0.008f), (0.0205f, 0));
            }

            // Chave inglesa.
            Tool(-0.73f, 1.88f, true, new[] { V(0, -0.21f) },
                new Part(Steel, 0.007f, 0.015f, 0.002f, At(Mold.Round(3, (-0.009f, 0, 0.002f), (0.009f, 0, 0.002f), (0.013f, -0.2f, 0.01f), (-0.013f, -0.2f, 0.01f)), 0, 0)),
                new Part(Steel, 0.005f, 0.018f, 0.002f, new[] { V(-0.016f, -0.012f), V(0.02f, -0.012f), V(0.03f, 0.012f), V(-0.026f, 0.014f) }),
                new Part(Steel, 0.005f, 0.018f, 0.0015f, new[] { V(-0.026f, 0.012f), V(-0.008f, 0.012f), V(-0.007f, 0.05f), V(-0.02f, 0.045f) }),
                new Part(Steel, 0.006f, 0.017f, 0.0015f, new[] { V(0.01f, 0.012f), V(0.03f, 0.01f), V(0.026f, 0.04f), V(0.011f, 0.044f) }));
            A(k, Bolt, -0.725f, 1.884f, face + 0.0185f).Turn(14, (0, 0.006f), (0.016f, 0.006f));

            // Serrote de ferro: arco, lâmina e punho.
            {
                const float x = 0.52f, y = 1.4f;
                Tool(x, y, true, new[] { V(-0.1f, 0.074f), V(0.1f, 0.074f) },
                    new Part("RealPaintBlue", 0.01f, 0.02f, 0.002f, At(Mold.Rect(0.36f, 0.012f, 0.002f, 1), 0, 0.085f)),
                    new Part("RealPaintBlue", 0.01f, 0.02f, 0.002f, At(Mold.Rect(0.012f, 0.1f, 0.002f, 1), -0.18f, 0.04f)),
                    new Part("RealPaintBlue", 0.01f, 0.02f, 0.002f, At(Mold.Rect(0.012f, 0.1f, 0.002f, 1), 0.18f, 0.04f)),
                    new Part(Steel, 0.0145f, 0.0155f, 0, At(Mold.Rect(0.36f, 0.013f, 0), 0, 0)),
                    new Part(Black, 0.004f, 0.026f, 0.005f, Mold.Round(4, (0.186f, 0.052f, 0.006f), (0.186f, -0.012f, 0.004f), (0.218f, -0.05f, 0.012f), (0.25f, -0.044f, 0.012f), (0.232f, 0.03f, 0.01f))));
            }
            // Nível de bolha.
            {
                const float x = -0.04f, y = 1.4f;
                Tool(x, y, true, new[] { V(-0.22f, -0.034f), V(0.22f, -0.034f) }, new Part(Yellow, 0.005f, 0.028f, 0.002f, Mold.Rect(0.6f, 0.058f, 0.002f, 1)));
                foreach (int s in Sides) F(k, Black, x + s * 0.298f, y, face).Plate(Mold.Rect(0.012f, 0.06f, 0.002f, 1), 0.004f, 0.029f, 0.002f);
                foreach (float a in new[] { -0.22f, 0, 0.22f })
                {
                    F(k, Black, x + a, y + (a == 0 ? 0.014f : 0), face).Plate(a == 0 ? Mold.Rect(0.06f, 0.03f, 0.004f, 2) : Disc(0.023f), 0.028f, 0.029f, 0.0003f);
                    k.On("RealPaintGreen", V(x + a, y + (a == 0 ? 0.016f : 0), face + 0.029f), Z, a == 0 ? Y : X, a == 0 ? X : Y).Turn(12, (-0.018f, 0), (-0.018f, 0.005f), (0.018f, 0.005f), (0.018f, 0));
                    k.On(White, V(x + a, y + (a == 0 ? 0.016f : 0), face + 0.0295f), Z, a == 0 ? Y : X, a == 0 ? X : Y).Turn(12, (-0.004f, 0.0038f), (-0.002f, 0.0053f), (0.004f, 0.0053f), (0.006f, 0.0038f));
                }
            }
            // Fita métrica.
            Tool(-0.52f, 1.42f, true, new[] { V(0, 0.046f) }, new Part(Yellow, 0.004f, 0.038f, 0.004f, Mold.Round(5, (-0.034f, -0.032f, 0.004f), (0.036f, -0.032f, 0.004f), (0.034f, 0.034f, 0.02f), (-0.034f, 0.034f, 0.022f))));
            F(k, Black, -0.52f, 1.42f, face).Turn(30, (0.037f, 0.0265f), (0.0395f, 0.0255f), (0.0395f, 0.018f)).Plate(Mold.Rect(0.012f, 0.014f, 0), 0.037f, 0.0395f);
            Box(k, Steel, -0.56f, -0.553f, 1.386f, 1.402f, face + 0.01f, face + 0.032f, 0.0005f);

            // Prateleira com três caixas de parafusos.
            Box(k, Dark, -w / 2, w / 2, y0 - 0.006f, y0 - 0.002f, 0.05f, 0.25f, 0.001f, 1);
            Box(k, Dark, -w / 2, w / 2, y0 - 0.006f, y0 + 0.02f, 0.25f, 0.254f, 0.001f, 1);
            foreach (float x in new[] { -0.75f, 0, 0.75f }) F(k, Dark, x, 0, 0).Plate(new[] { V(-0.002f, y0 - 0.006f), V(-0.002f, y0 - 0.1f), V(0.002f, y0 - 0.1f), V(0.002f, y0 - 0.006f) }, 0.05f, 0.12f, 0);
            int no = 0;
            foreach (float x in new[] { 0.78f, 0.6f, 0.42f })
            {
                const float b = y0, hw = 0.075f, zb = 0.1f, zf = 0.235f, hb = 0.075f, hf = 0.035f, t = 0.003f;
                Box(k, Red, x - hw, x + hw, b, b + t, zb, zf, 0.001f, 1);
                Box(k, Red, x - hw, x + hw, b, b + hb, zb, zb + t, 0.001f, 1);
                Box(k, Red, x - hw, x + hw, b, b + hf, zf - t, zf, 0.001f, 1);
                foreach (int s in Sides) k.On(Red, V(x + s * (hw - t / 2), b, 0), Z, Y, X).Plate(new[] { V(zb, 0), V(zf, 0), V(zf, hf), V(zf - 0.045f, hb), V(zb, hb) }, -t / 2, t / 2, 0.0008f, 1);
                for (int i = 0; i < 34; i++, no++)
                {
                    var z = new Vector3(Any(no) - 0.5f, (Any(no + 0.2f) - 0.5f) * 0.7f, Any(no + 0.4f) - 0.5f).normalized;
                    var side = Vector3.Cross(z, Y).normalized;
                    float q = 0.0035f + (x == 0.6f ? 0.0015f : 0);
                    var p = V(x + (Any(no + 0.6f) - 0.5f) * 0.11f, b + 0.012f + Any(no + 0.7f) * 0.018f, Mathf.Lerp(zb + 0.02f, zf - 0.02f, Any(no + 0.8f)));
                    k.On(x == 0.42f ? "RealBrass" : Bolt, p, side, Vector3.Cross(z, side), z).Plate(Mold.Hex(q * 3.4f, i), 0, q * 1.2f, 0.0004f, 1).Turn(7, (q * 1.2f, q), (q * 7, q), (q * 7, 0));
                }
            }
            return Done(k);
        }

        // ---------- 6: paletes ----------

        /// <summary>Medidas da palete europeia.</summary>
        public const float PalletHigh = 0.144f;
        static readonly Transform[] pallets = new Transform[3];

        /// <summary>Palete vazia, com o comprido em x. Há três moldes diferentes, e todas as cópias usam as malhas deles.</summary>
        public static Transform Pallet(Transform parent, int kind)
        {
            kind %= pallets.Length;
            if (!pallets[kind])
            {
                var k = new Link("Palete vazia", null);
                var wood = new Kit();
                const float lx = 1.2f, lz = 0.8f;
                int Tone(int i) => Any(i + kind * 17.3f) > 0.62f ? Pal.WoodDark : Any(i + kind * 9.1f) > 0.35f ? Pal.WoodMid : Pal.WoodLight;
                int n = 0;
                foreach (int j in new[] { -1, 0, 1 })
                {
                    float wide = j == 0 ? 0.145f : 0.1f, z = j * (lz / 2 - 0.05f);
                    wood.Box(V((Any(n + kind) - 0.5f) * 0.006f, 0.011f, z), V(lx, 0.022f, wide), Tone(n++), 0.003f);
                    foreach (int i in new[] { -1, 0, 1 }) wood.Box(V(i * (lx / 2 - 0.0725f), 0.061f, z), V(0.145f, 0.078f, wide - 0.004f), Tone(n++), 0.004f);
                }
                foreach (int i in new[] { -1, 0, 1 }) wood.Box(V(i * (lx / 2 - 0.0725f), 0.111f, 0), V(0.145f, 0.022f, lz), Tone(n++), 0.003f);
                for (int j = -2; j <= 2; j++)
                {
                    float wide = j == 0 || Mathf.Abs(j) == 2 ? 0.145f : 0.1f, z = j * 0.1635f + (Any(n + kind * 3) - 0.5f) * 0.006f;
                    wood.Box(V((Any(n + kind * 5) - 0.5f) * 0.008f, 0.133f, z), V(lx - Any(n + kind) * 0.006f, 0.022f, wide), Tone(n++), 0.003f);
                    foreach (int i in new[] { -1, 0, 1 }) foreach (int a in Sides) foreach (int b in Sides)
                        U(k, "RealIron", i * (lx / 2 - 0.0725f) + a * (0.035f + Any(n + a + b) * 0.012f), PalletHigh, z + b * wide * 0.27f).Turn(6, (-0.001f, 0.0042f), (0.0006f, 0.0038f), (0.0006f, 0));
                }
                var g = wood.Build("Madeira", k.t);
                g.GetComponent<MeshRenderer>().sharedMaterial = Mats.Sample("RealPine");
                k.Show();
                foreach (var r in k.t.GetComponentsInChildren<MeshRenderer>()) if (r.gameObject != g) r.shadowCastingMode = ShadowCastingMode.Off;
                pallets[kind] = RealShelf.Keep(k.t);
            }
            return RealShelf.Copy(pallets[kind], parent);
        }

        /// <summary>Pilha de count paletes, um pouco tortas.</summary>
        public static Transform Stack(Transform parent, int count, int seed)
        {
            var t = new GameObject("Pilha de paletes").transform;
            t.SetParent(parent, false);
            for (int i = 0; i < count; i++)
            {
                var p = Pallet(t, seed + i * 2 + i / 3);
                p.localPosition = V((Any(seed + i) - 0.5f) * 0.03f, i * PalletHigh, (Any(seed + i + 0.3f) - 0.5f) * 0.026f);
                p.localRotation = Quaternion.Euler(0, (Any(seed + i + 0.6f) - 0.5f) * 2.4f + (i % 2) * 180, 0);
                // Os pregos só se veem na de cima.
                if (i + 1 < count) foreach (var r in p.GetComponentsInChildren<MeshRenderer>()) if (r.name != "Madeira") r.gameObject.SetActive(false);
            }
            return t;
        }

        /// <summary>Retângulo de riscas amarelas no chão, do meio para fora.</summary>
        internal static void Frame(Link k, float x, float z, float wide, float deep)
        {
            const float w = 0.08f;
            foreach (int s in Sides)
            {
                U(k, Yellow, x + s * wide / 2, 0, z).Plate(Mold.Rect(w, deep + w, 0), 0, 0.0016f);
                U(k, Yellow, x, 0, z + s * deep / 2).Plate(Mold.Rect(wide - w, w, 0), 0, 0.0016f);
            }
        }

        // ---------- 7: sinais ----------

        /// <summary>Seis sinais em duas filas, presos a duas calhas.</summary>
        public static Transform Signs(Transform parent)
        {
            var k = new Link("Sinais de segurança", parent);
            const float size = 0.3f, step = 0.36f, y = 1.62f, z = 0.07f;
            var all = new[] { Drawing.Capacete, Drawing.Óculos, Drawing.Ouvidos, Drawing.Empilhadora, Drawing.Eletricidade, Drawing.Peões };
            foreach (int row in new[] { 0, 1 }) foreach (int s in Sides)
            {
                float h = y + (row == 0 ? step : 0) + s * 0.075f;
                Box(k, Alu, -step - 0.11f, step + 0.11f, h - 0.011f, h + 0.011f, 0.05f, z, 0.001f);
            }
            for (int i = 0; i < 6; i++)
            {
                float x = (1 - i % 3) * step, h = y + (i < 3 ? step : 0);
                Plaque(k, all[i], x, h, z, size);
                if (i is 3 or 4) foreach (int s in Sides) Screw(k, x + s * 0.118f, h - 0.11f, z + 0.0022f, 0.0045f);
                else foreach (int s in Sides) Screw(k, x, h + s * 0.139f, z + 0.0022f, 0.0045f);
            }
            return Done(k);
        }

        // ---------- 8: marcas no chão ----------

        /// <summary>Pneus e óleo, desenhados por cima do chão. Os sítios são os do mapa, no plano do chão.</summary>
        public sealed class Marks
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> look = new List<Color>();
            readonly List<int> tr = new List<int>();

            int Put(Vector2 p, Vector2 at, float seen, float wet)
            {
                v.Add(V(p.x, 0.0024f, p.y));
                uv.Add(at);
                look.Add(new Color(seen, wet, 0));
                return v.Count - 1;
            }

            void Quad(int a, int b, int c, int d)
            {
                // Sempre virado para cima.
                bool up = Vector3.Cross(v[b] - v[a], v[c] - v[a]).y > 0;
                tr.AddRange(up ? new[] { a, b, c, a, c, d } : new[] { a, c, b, a, d, c });
            }

            /// <summary>Rasto de um pneu: forte diz quanto se vê, e desaparece nas pontas.</summary>
            public Marks Tyre(IReadOnlyList<Vector2> line, float wide, float strong, float fade = 0.7f)
            {
                float all = 0, s = 0;
                for (int i = 1; i < line.Count; i++) all += (line[i] - line[i - 1]).magnitude;
                for (int i = 0; i < line.Count; i++)
                {
                    if (i > 0) s += (line[i] - line[i - 1]).magnitude;
                    Vector2 d = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized, side = V(-d.y, d.x) * (wide / 2);
                    float seen = strong * Mathf.SmoothStep(0, 1, Mathf.Min(s, all - s) / fade);
                    Put(line[i] - side, V(0, s), seen, 0);
                    Put(line[i] + side, V(1, s), seen, 0);
                    int n = v.Count;
                    if (i > 0) Quad(n - 4, n - 3, n - 1, n - 2);
                }
                return this;
            }

            /// <summary>Mancha de óleo: velha e baça, ou fresca e a brilhar.</summary>
            public Marks Oil(Vector2 c, float size, float turn, bool fresh, float strong = 1)
            {
                Vector2 a = V(Mathf.Cos(turn), Mathf.Sin(turn)) * (size / 2), b = V(-a.y, a.x);
                float u = fresh ? 0.5f : 0;
                int n = v.Count;
                Put(c - a - b, V(u, 0), strong, fresh ? 1 : 0);
                Put(c + a - b, V(u + 0.5f, 0), strong, fresh ? 1 : 0);
                Put(c + a + b, V(u + 0.5f, 1), strong, fresh ? 1 : 0);
                Put(c - a + b, V(u, 1), strong, fresh ? 1 : 0);
                Quad(n, n + 1, n + 2, n + 3);
                return this;
            }

            public Transform Show(string name, Transform parent, string mat)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v);
                m.SetUVs(0, uv);
                m.SetColors(look);
                m.SetTriangles(tr, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                var g = Kit.Show(name, parent, m, Mats.Sample(mat));
                g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                return g.transform;
            }
        }
    }
}
