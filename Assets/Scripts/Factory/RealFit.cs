using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;

namespace Factory
{
    /// <summary>
    /// Peças que se repetem nas máquinas do vidro (RealCooler, RealCrusher): caixas, varões, motores, armário com ecrã, sinal
    /// luminoso e pés. Só dependem de Mold. A frente das máquinas é -Z.
    /// </summary>
    public static class RealFit
    {
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        public const string Dark = "RealPanelGrey", Inox = "RealSatin", Yellow = "RealYellow", Steel = "RealSteel", Black = "RealBlack", Bolt = "RealBolt", Cab = "RealCabinet",
            Red = "RealRed", Galva = "RealGalva", Rubber = "RealRubber", Sign = "RealLabel", Panel = "RealScreens", Cable = "RealHose";
        public static readonly Rect Danger = new Rect(0, 0, 0.5f, 1), Plaque = new Rect(0.5f, 0, 0.5f, 0.5f);
        /// <summary>No desenho dos ecrãs: os cinco mostradores de temperatura e os dois ecrãs dos armários.</summary>
        public static Rect Zone(int i) => new Rect(i * 0.2f, 0.75f, 0.2f, 0.25f);
        public static readonly Rect Curve = new Rect(0, 0.375f, 0.5f, 0.375f), Flow = new Rect(0.5f, 0.375f, 0.5f, 0.375f);

        /// <summary>Número certo para cada trio, de 0 a 1: os modelos saem sempre iguais.</summary>
        public static float Dice(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + b * 668265263 + c * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }

        /// <summary>Retângulo de cantos quebrados. Ao longe fica só com os quatro cantos: a simplificação do Mold perdia um deles.</summary>
        public static Vector2[] Oblong(float w, float h, float r, int steps = 3) => Mold.Rect(w, h, Mold.Rough ? 0 : r, steps);

        public static void Box(On k, string m, Vector3 c, float x, float y, float z, float edge = 0.003f, float worn = 0.6f)
        {
            // Ao longe, o que tem menos de um palmo e é fino não chega a um ponto no ecrã.
            if (Mold.Rough && Mathf.Max(x, y, z) < 0.13f && x + y + z - Mathf.Max(x, y, z) < 0.075f) return;
            k(m, c, X, Y, Z).Plate(Oblong(x, y, edge, 1), -z / 2, z / 2, edge, worn);
        }

        /// <summary>Cabo ou tubo fino, com os cantos em curva. Ao longe não se vê.</summary>
        public static void Wire(On k, float r, float bend, params Vector3[] p)
        {
            if (!Mold.Rough) k(Cable, default, X, Y, Z).Pipe(r, bend, p);
        }

        /// <summary>Eixos com dir a sair, e up o mais perto que der da vertical.</summary>
        public static Mold At(On k, string m, Vector3 o, Vector3 dir, Vector3 up = default)
        {
            if (up == default) up = Mathf.Abs(dir.y) > 0.9f ? Z : Y;
            up = Vector3.ProjectOnPlane(up, dir).normalized;
            return k(m, o, Vector3.Cross(up, dir), up, dir);
        }

        /// <summary>Barra quadrada de a até b.</summary>
        public static void Bar(On k, string m, Vector3 a, Vector3 b, float w, float h, float edge = 0.003f)
        {
            Vector3 d = b - a;
            At(k, m, a, d.normalized).Plate(Oblong(w, h, edge, 1), 0, d.magnitude, edge, 0.6f);
        }

        public static void Rod(On k, string m, Vector3 a, Vector3 b, float r, int sides = 14)
        {
            Vector3 d = b - a;
            At(k, m, a, d.normalized).Turn(sides, (0, 0), (0, r), (d.magnitude, r), (d.magnitude, 0));
        }

        public static Vector2[] Disc(float r, int steps = 7) => Mold.Rect(r * 2, r * 2, r * 0.9999f, steps);

        /// <summary>Face virada para dir, com um bocado de uma textura.</summary>
        public static void Label(On k, string m, Vector3 c, Vector3 dir, float w, float h, Rect part)
        {
            Vector3 up = Mathf.Abs(dir.y) > 0.9f ? Z : Vector3.ProjectOnPlane(Y, dir).normalized;
            // right é o lado direito de quem olha para a face.
            k(m, c, Vector3.Cross(dir, up), up, dir).Label(default, w, h, 0, part);
        }

        /// <summary>Pé regulável: prato, fuso e porca, do chão até top.</summary>
        public static void Foot(On k, float x, float z, float top, float r = 0.032f)
        {
            var o = new Vector3(x, 0, z);
            At(k, Rubber, o, Y).Turn(20, (0, 0), (0, r), (0.004f, r));
            At(k, Steel, o, Y).Turn(24, (0.004f, r), (0.01f, r), (0.013f, r * 0.9f), (0.02f, r * 0.42f), (0.028f, r * 0.36f), (0.028f, 0));
            if (Mold.Rough) return;
            At(k, Steel, o, Y).Thread(0.026f, top + 0.004f, 0.0075f);
            At(k, Steel, o, Y).Nut(top - 0.012f, 0.022f, 0.01f);
        }

        /// <summary>
        /// Motor elétrico com aletas. dir é o lado da grelha do ventilador; r e len são os de fora. paint é a tinta e dots a
        /// mesma tinta com furos.
        /// </summary>
        public static void Motor(On k, string paint, string dots, Vector3 c, Vector3 dir, float r, float len, float foot, Vector3 up = default)
        {
            if (up == default) up = Mathf.Abs(dir.y) > 0.9f ? Z : Y;
            Vector3 side = Vector3.Cross(up, dir);
            float a = -len * 0.36f, b = len * 0.26f, end = len / 2;
            At(k, paint, c, dir, up).Turn(36, (-end, 0), (-end, r * 0.5f), (-end + len * 0.03f, r * 0.62f), (a - len * 0.03f, r * 0.9f), (a, r * 0.94f), (a, r * 0.86f), (b, r * 0.86f), (b, r), (b + len * 0.02f, r * 1.02f),
                (end - len * 0.04f, r * 1.02f), (end - len * 0.01f, r * 0.96f), (end, r * 0.88f), (end, 0));
            At(k, dots, c + dir * (end + 0.0006f), dir, up).Plate(Disc(r * 0.84f), -0.0004f, 0);
            At(k, paint, c + dir * end, dir, up).Turn(20, (0, r * 0.2f), (0.002f, r * 0.17f), (0.002f, 0));
            if (!Mold.Rough)
            {
                At(k, Bolt, c + dir * (end - len * 0.13f), dir, up).Axes(c + dir * (end - 0.001f), side, up, dir).Bolts(4, r * 0.92f, 0, r * 0.09f, 0.78f);
                const int fins = 30;
                for (int i = 0; i < fins; i++)
                {
                    float t = (i + 0.5f) * Mathf.PI * 2 / fins;
                    if (Mathf.Sin(t) > 0.86f || Mathf.Sin(t) < -0.93f) continue;
                    Vector3 o = side * Mathf.Cos(t) + up * Mathf.Sin(t);
                    k(paint, c + o * (r * 0.91f), Vector3.Cross(o, dir), o, dir).Plate(Oblong(r * 0.045f, r * 0.17f, 0), a + 0.001f, b);
                }
                At(k, Steel, c + up * (r * 0.93f) + dir * (len * 0.2f), side, up).Turn(14, (-r * 0.05f, r * 0.13f), (r * 0.05f, r * 0.13f));
            }
            // Caixa dos fios, com tampa, e as patas.
            k(paint, c + up * (r * 1.08f) - dir * (len * 0.06f), side, up, dir).Plate(Oblong(r * 0.8f, r * 0.42f, r * 0.06f, 2), -len * 0.15f, len * 0.15f, 0.002f, 0.6f);
            k(paint, c + up * (r * 1.32f) - dir * (len * 0.06f), side, up, dir).Plate(Oblong(r * 0.88f, r * 0.09f, r * 0.03f, 1), -len * 0.165f, len * 0.165f, 0.0015f, 0.6f);
            if (foot <= 0) return;
            foreach (int s in Sides)
            {
                k(paint, c - up * ((r * 0.75f + foot) / 2) + side * (s * r * 0.62f) - dir * (len * 0.05f), side, up, dir).Plate(Oblong(r * 0.12f, foot - r * 0.6f, 0), -len * 0.22f, len * 0.22f);
                k(paint, c - up * (foot - r * 0.05f) + side * (s * r * 0.78f) - dir * (len * 0.05f), side, up, dir).Plate(Oblong(r * 0.5f, r * 0.1f, 0.001f, 1), -len * 0.24f, len * 0.24f, 0.001f, 0.6f);
                foreach (int e in Sides) At(k, Bolt, c - up * (foot - r * 0.1f) + side * (s * r * 0.86f) + dir * (len * (e * 0.17f - 0.05f)), up, dir).Bolt(r * 0.16f, s + e);
            }
        }

        const float LampR = 0.0165f, LampFoot = 0.045f;
        /// <summary>Distância entre as lentes do sinal luminoso.</summary>
        public const float LampStep = 0.036f;
        /// <summary>Lentes apagadas, de baixo para cima. A acesa é a peça Lens, que RealPanel põe no sítio.</summary>
        public static readonly string[] Dim = { "RealTowerRedOff", "RealTowerAmberOff", "RealTowerGreenOff" };
        /// <summary>A lente acesa do sinal, um nada maior do que as apagadas para as tapar.</summary>
        public static void Lens(On k) => At(k, "RealTowerGreen", default, Y).Turn(24, (0, LampR + 0.0005f), (LampStep - 0.004f, LampR + 0.0005f));
        /// <summary>Onde fica a lente de baixo do sinal de um armário, com as medidas de Cabinet.</summary>
        public static Vector3 LampAt(Vector3 c, float w, float h) => c + new Vector3(w * 0.18f, h + 0.009f + LampFoot, 0);
        /// <summary>Meio do ecrã de um armário, já à face do vidro, e largura dele. A altura são três quartos.</summary>
        public static (Vector3 at, float wide) DeskAt(Vector3 c, float w, float d, float eyes) => (c + new Vector3(-0.012f, eyes, -d / 2 - 0.006f - 0.0108f), Mathf.Min(w * 0.58f, 0.18f));

        /// <summary>Sinal luminoso: três lentes empilhadas, de baixo para cima.</summary>
        public static void Tower(On k, Vector3 o, params string[] lights)
        {
            const float r = LampR, h = LampStep, foot = LampFoot;
            At(k, Black, o, Y).Turn(24, (0, 0.024f), (0.005f, 0.024f), (0.009f, 0.011f), (foot - 0.012f, 0.0095f), (foot - 0.01f, r + 0.001f), (foot, r + 0.001f), (foot, 0));
            for (int i = 0; i < lights.Length; i++)
            {
                At(k, lights[i], o + Y * (foot + i * h), Y).Turn(24, (0, r), (h - 0.004f, r));
                At(k, Black, o + Y * (foot + i * h + h - 0.004f), Y).Turn(24, (0, 0), (0, r + 0.0012f), (0.004f, r + 0.0012f), (0.004f, 0));
            }
            At(k, Black, o + Y * (foot + lights.Length * h), Y).Turn(24, (0, r), (0.004f, r * 0.9f), (0.007f, r * 0.5f), (0.008f, 0));
        }

        /// <summary>
        /// Armário de comando no chão, com a porta em -Z: ecrã, botões, paragem de emergência, fecho, grelha e o sinal em cima.
        /// c é o meio do fundo.
        /// </summary>
        public static void Cabinet(On k, Vector3 c, float w, float h, float d, float eyes, Rect screen, bool buttons, params string[] lights)
        {
            const float plinth = 0.06f;
            float f = -d / 2;
            Box(k, Dark, c + Y * (plinth / 2), w - 0.012f, plinth, d - 0.012f, 0.002f);
            Box(k, Cab, c + Y * ((plinth + h) / 2), w, h - plinth, d, 0.004f);
            Box(k, Cab, c + new Vector3(0, h + 0.004f, -0.002f), w + 0.012f, 0.01f, d + 0.004f, 0.003f);
            // Porta com a folga à volta, dobradiças e fecho.
            Box(k, Black, c + new Vector3(0, (plinth + h) / 2, f), w - 0.02f, h - plinth - 0.02f, 0.002f, 0.0008f, 0);
            Box(k, Cab, c + new Vector3(0, (plinth + h) / 2, f - 0.003f), w - 0.026f, h - plinth - 0.026f, 0.006f, 0.002f, 0.8f);
            float face = f - 0.006f;
            foreach (float y in new[] { 0.16f, 0.5f, 0.86f }) At(k, Steel, c + new Vector3(-w / 2 + 0.01f, plinth + (h - plinth) * y - 0.016f, face), Y).Turn(12, (0, 0), (0, 0.004f), (0.032f, 0.004f), (0.032f, 0));
            Box(k, Black, c + new Vector3(w / 2 - 0.03f, h * 0.52f, face - 0.004f), 0.014f, 0.075f, 0.009f, 0.003f, 0.5f);
            Box(k, Steel, c + new Vector3(w / 2 - 0.03f, h * 0.52f + 0.012f, face - 0.0095f), 0.007f, 0.036f, 0.004f, 0.001f, 0.5f);
            // Ecrã com moldura preta.
            float sw = Mathf.Min(w * 0.58f, 0.18f), sh = sw * 0.75f;
            var at = c + new Vector3(-0.012f, eyes, face);
            Box(k, Black, at - Z * 0.005f, sw + 0.022f, sh + 0.026f, 0.011f, 0.003f, 0.4f);
            Label(k, Panel, at - Z * 0.0108f, -Z, sw, sh, screen);
            // Paragem de emergência.
            var stop = c + new Vector3(-0.012f, eyes - sh / 2 - (buttons ? 0.105f : 0.075f), face);
            At(k, Yellow, stop, -Z).Turn(28, (0, 0.023f), (0.005f, 0.022f), (0.005f, 0));
            At(k, Red, stop, -Z).Turn(28, (0.005f, 0.009f), (0.014f, 0.009f), (0.015f, 0.0155f), (0.021f, 0.016f), (0.025f, 0.012f), (0.026f, 0));
            if (buttons)
                for (int i = 0; i < 5; i++)
                {
                    var p = c + new Vector3(-0.012f + (i - 2) * sw * 0.21f, eyes - sh / 2 - 0.045f, face);
                    At(k, Steel, p, -Z).Turn(16, (0, 0.0085f), (0.003f, 0.008f), (0.003f, 0));
                    At(k, i == 0 ? Red : i == 4 ? "RealTowerGreen" : i == 2 ? "RealTowerAmber" : Black, p, -Z).Turn(16, (0.003f, 0.0058f), (0.007f, 0.0055f), (0.0075f, 0));
                }
            Label(k, Sign, c + new Vector3(w * 0.27f, h - 0.07f, face - 0.0004f), -Z, 0.034f, 0.034f, Danger);
            Label(k, Sign, c + new Vector3(-w * 0.2f, plinth + 0.07f, face - 0.0004f), -Z, 0.06f, 0.03f, Plaque);
            // Grelhas de ar: em baixo na porta e no lado direito.
            if (!Mold.Rough)
            {
                for (int i = 0; i < 7; i++) Box(k, Black, c + new Vector3(w * 0.2f, plinth + 0.045f + i * 0.0085f, face - 0.0002f), 0.075f, 0.0036f, 0.0016f, 0.0004f, 0);
                foreach (int g in Sides) for (int i = 0; i < 8; i++) Box(k, Black, c + new Vector3(w / 2 + 0.0002f, h * (g < 0 ? 0.24f : 0.82f) + i * 0.0085f, 0.01f), 0.0016f, 0.0036f, d * 0.55f, 0.0004f, 0);
                foreach (int s in Sides) foreach (int e in Sides) At(k, Bolt, c + new Vector3(s * (w / 2 - 0.02f), h + 0.009f, e * (d / 2 - 0.02f)), Y).Bolt(0.011f, s + e);
            }
            Tower(k, c + new Vector3(w * 0.18f, h + 0.009f, 0), lights);
        }

        /// <summary>Parafusos em linha, de a até b, virados para dir.</summary>
        public static void Bolts(On k, Vector3 a, Vector3 b, int n, Vector3 dir, float across = 0.011f)
        {
            if (Mold.Rough) return;
            for (int i = 0; i < n; i++) At(k, Bolt, Vector3.Lerp(a, b, n < 2 ? 0 : i / (n - 1f)), dir).Bolt(across, i * 1.7f);
        }

        /// <summary>Asa preta: dois pés e o punho, com o ao comprido e dir a sair.</summary>
        public static void Handle(On k, string m, Vector3 c, Vector3 along, Vector3 dir, float w, float high, float r = 0.0065f)
        {
            if (Mold.Rough) return;
            k(m, c, along, Vector3.Cross(dir, along), dir).Pipe(r, high * 0.45f, new Vector3(-w / 2, 0, 0), new Vector3(-w / 2 + high * 0.15f, 0, high), new Vector3(w / 2 - high * 0.15f, 0, high), new Vector3(w / 2, 0, 0));
            foreach (int s in Sides) k(m, c + along * (s * w / 2), along, Vector3.Cross(dir, along), dir).Turn(16, (0, 0), (0, r * 1.9f), (0.004f, r * 1.8f), (0.007f, r));
        }

        /// <summary>Monte de vidro moído numa caixa de w por d: superfície ondulada, mais alta debaixo de peak, com cacos soltos em cima.</summary>
        public static void Heap(On k, Vector3 c, float w, float d, float low, float high, Vector2 peak, int seed, int chips, float round = 0)
        {
            int n = Mold.Rough ? 5 : 18;
            float Height(float x, float z)
            {
                float far = new Vector2((x - peak.x) / w, (z - peak.y) / d).magnitude;
                float bumps = Mathf.PerlinNoise(x * 38 + seed * 7.3f, z * 38 + 11) * 0.012f + Mathf.PerlinNoise(x * 95 + seed, z * 95) * 0.007f;
                return Mathf.Lerp(high, low, Mathf.SmoothStep(0, 1, far * 1.35f)) + (Mold.Rough ? 0.008f : bumps);
            }
            var rows = new Vector3[n + 1][];
            for (int i = 0; i <= n; i++)
            {
                rows[i] = new Vector3[n + 1];
                for (int j = 0; j <= n; j++)
                {
                    float x = (j / (float)n - 0.5f) * w, z = (i / (float)n - 0.5f) * d;
                    // Num saco os cantos são redondos.
                    if (round > 0) { float a = Mathf.Abs(x) / (w / 2), b = Mathf.Abs(z) / (d / 2), pull = 1 - round * a * a * b * b; x *= pull; z *= pull; }
                    rows[i][j] = c + new Vector3(x, Height(x, z), z);
                }
            }
            k("RealCullet", default, X, Y, Z).Loft(rows, _ => Y);
            if (Mold.Rough) return;
            for (int i = 0; i < chips; i++)
            {
                float x = (Dice(i, seed, 1) - 0.5f) * w * 0.9f, z = (Dice(i, seed, 2) - 0.5f) * d * 0.9f;
                if (round > 0 && Mathf.Abs(x) / w + Mathf.Abs(z) / d > 0.72f) continue;
                Chip(k, i % 3 == 0 ? "RealShard" : "RealChipGlass", c + new Vector3(x, Height(x, z) + 0.001f, z), i, seed, 0.005f + 0.008f * Dice(i, seed, 3));
            }
        }

        /// <summary>
        /// Chapa de vidro de contorno o, pousada em z = 0: as faces num material e o corte, mais verde ou mais em brasa, noutro.
        /// </summary>
        public static void Sheet(On k, string face, string cut, Vector3 at, Vector3 x, Vector3 y, Vector3 z, Vector2[] o, float thick, float edge)
        {
            k(face, at, x, y, z).Plate(o, 0, thick, edge, 1);
            Vector2 mid = default;
            foreach (var p in o) mid += p / o.Length;
            var rows = new Vector3[2][];
            for (int i = 0; i < 2; i++)
            {
                rows[i] = new Vector3[o.Length + 1];
                for (int j = 0; j <= o.Length; j++) { var p = o[j % o.Length]; p += (p - mid).normalized * 0.0004f; rows[i][j] = new Vector3(p.x, p.y, i == 0 ? edge * 0.6f : thick - edge * 0.6f); }
            }
            k(cut, at, x, y, z).Loft(rows, p => new Vector3(p.x - mid.x, p.y - mid.y, 0));
        }

        /// <summary>Um caco pequeno, torto.</summary>
        public static void Chip(On k, string m, Vector3 at, int i, int seed, float size)
        {
            var q = Quaternion.Euler(Dice(i, seed, 4) * 70 - 35, Dice(i, seed, 5) * 360, Dice(i, seed, 6) * 70 - 35);
            var o = new Vector2[3 + i % 2];
            for (int j = 0; j < o.Length; j++)
            {
                float a = -(j + 0.7f * Dice(i, seed, 7 + j)) * Mathf.PI * 2 / o.Length;
                o[j] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (size * (0.6f + 0.6f * Dice(i, seed, 12 + j)));
            }
            k(m, at, q * X, q * Z, q * Y).Plate(o, 0, size * 0.55f);
        }
    }
}
