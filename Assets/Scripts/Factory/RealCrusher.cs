using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;

namespace Factory
{
    /// <summary>
    /// Máquina de reciclar vidro (ver Conceitos/vidro-reciclar.png). Um tapete inclinado leva os cacos, um íman por cima tira o metal
    /// para uma caixa vermelha, o triturador amarelo moi o vidro, o crivo a tremer separa-o e ele cai numa caixa de aço e num saco.
    /// O pó vai pelo tubo para o filtro.
    /// Ocupa 2 × 1 células: x de -1 a 1 e z de -0,5 a 0,5. Os cacos entram em x = -1, à altura Top. A frente é -Z.
    /// </summary>
    public static class RealCrusher
    {
        public const float Top = 0.45f;
        /// <summary>Tambores do tapete: o de baixo, à entrada, e o de cima, por cima da tremonha.</summary>
        public static readonly Vector3 Tail = new Vector3(-0.925f, Top - R, 0), Head = new Vector3(-0.2f, 1.18f, 0);
        /// <summary>Raio até à face de cima da borracha, e largura dela.</summary>
        public const float R = 0.042f, Belt = 0.36f;
        public static readonly float Run = (Head - Tail).magnitude, Loop = 2 * Run + 2 * Mathf.PI * R;
        /// <summary>Travessas do tapete.</summary>
        public const int Bays = 12;
        /// <summary>Crivo: meio, e quanto desce para a saída.</summary>
        public static readonly Vector3 SieveAt = new Vector3(0.155f, 0.468f, 0);
        public const float SieveTilt = 6;

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static readonly Vector3 D = (Head - Tail).normalized, N = new Vector3(-D.y, D.x, 0);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        /// <summary>Um sítio do tapete inclinado: s ao comprido, n por cima do eixo.</summary>
        public static Vector3 Up(float s, float n, float z = 0) => Tail + D * s + N * n + Z * z;

        const string MotorBlue = "RealMotorBlue", Blue = "RealGrilleBlue", Net = "RealGrilleYellow";
        static readonly Vector3 Bin = V(0.768f, 0, -0.262f), Bag = V(0.768f, 0, 0.262f);

        static readonly Vector3 Case = V(-0.82f, 0, 0.39f);
        const float CaseW = 0.32f, CaseH = 1.24f, CaseD = 0.18f, Eyes = 1.0f;
        /// <summary>Para CrusherPanel: o ecrã do armário e a luz de baixo do sinal.</summary>
        public static Vector3 Desk => DeskAt(Case, CaseW, CaseD, Eyes).at;
        public static float DeskWide => DeskAt(Case, CaseW, CaseD, Eyes).wide;
        public static Vector3 Lamp => LampAt(Case, CaseW, CaseH);

        /// <summary>Tudo o que está parado.</summary>
        public static void Body(On k)
        {
            Incline(k);
            Magnet(k);
            Platform(k);
            Crusher(k);
            Drive(k);
            Boxes(k);
            Filter(k);
            Cabinet(k, Case, CaseW, CaseH, CaseD, Eyes, Flow, true, Dim);
            // Cabo do armário ao motor, por trás do tapete.
            Wire(k, 0.011f, 0.04f, V(-0.67f, 0.2f, 0.4f), V(-0.6f, 0.2f, 0.4f), V(-0.6f, 0.045f, 0.4f), V(-0.17f, 0.045f, 0.4f), V(-0.17f, 0.52f, 0.4f), V(-0.17f, 0.52f, 0.28f));
        }

        // ---------- Tapete inclinado ----------

        static void Incline(On k)
        {
            const float w = Belt / 2 + 0.014f, low = -0.055f, high = 0.088f;
            float len = Run + 0.035f;
            foreach (int s in Sides)
            {
                // Lado de chapa com as abas dobradas e as nervuras por fora.
                Vector3 mid = Up(len / 2, (low + high) / 2, s * (w + 0.004f));
                k(Dark, mid, D, N, Z).Plate(Oblong(len, high - low, 0.002f, 1), -0.004f, 0.004f, 0.001f, 0.7f);
                foreach (float n in new[] { low + 0.004f, high - 0.004f }) k(Dark, Up(len / 2, n, s * (w + 0.017f)), D, N, Z).Plate(Oblong(len, 0.008f, 0.001f, 1), -0.013f, 0.013f, 0.0015f, 0.8f);
                for (int i = 0; i < 6; i++) k(Dark, Up(0.075f + i * (len - 0.13f) / 5, (low + high) / 2, s * (w + 0.016f)), D, N, Z).Plate(Oblong(0.007f, high - low - 0.016f, 0), -0.011f, 0.011f, 0.001f, 0.7f);
                Bolts(k, Up(0.03f, high - 0.022f, s * (w + 0.008f)), Up(len - 0.03f, high - 0.022f, s * (w + 0.008f)), 11, Z * s, 0.009f);
                // Chumaceiras dos dois tambores.
                foreach (var (at, m) in new[] { (Tail, Dark), (Head, Dark) })
                {
                    k(m, at + Z * (s * (w + 0.014f)), D, N, Z * s).Plate(Oblong(0.1f, 0.06f, 0.012f, 3), -0.006f, 0.008f, 0.002f, 0.7f).Turn(24, (0.008f, 0.024f), (0.02f, 0.022f), (0.022f, 0.018f), (0.022f, 0));
                    foreach (int e in Sides) k(Bolt, at + D * (e * 0.038f) + Z * (s * (w + 0.022f)), D, N, Z * s).Bolt(0.012f, e);
                }
                // Guarda à entrada, até à borda da célula.
                Box(k, Dark, V(-0.955f, Top + 0.012f, s * (w + 0.004f)), 0.086f, 0.1f, 0.008f, 0.001f);
            }
            // Fundo, tambores e a chapa que recebe os cacos do tapete do jogo.
            k(Dark, Up(len / 2, low, 0), D, N, Z).Plate(Oblong(len - 0.06f, 0.006f, 0), -w, w, 0.001f, 0.5f);
            foreach (var at in new[] { Tail, Head }) Rod(k, Steel, at - Z * (Belt / 2 + 0.01f), at + Z * (Belt / 2 + 0.01f), R - 0.006f, 24);
            k(Inox, V(-0.966f, Top - 0.003f, 0), X, Y, Z).Plate(Oblong(0.066f, 0.004f, 0), -w, w, 0.001f, 0.6f);
            Box(k, Dark, V(-0.99f, Top - 0.03f, 0), 0.008f, 0.05f, w * 2, 0.001f);
            // Pernas, com travessas e chapas aparafusadas ao chão.
            foreach (var (s, foot) in new[] { (0.09f, -0.875f), (0.52f, -0.56f) })
                foreach (int e in Sides)
                {
                    float z = e * (w + 0.024f);
                    Vector3 top = Up(s, low + 0.01f, z);
                    top.x = foot;
                    top.y = Tail.y + (foot - Tail.x) * D.y / D.x + low / D.x + 0.02f;
                    Bar(k, Dark, V(foot, 0.008f, z), top, 0.036f, 0.036f);
                    Box(k, Dark, V(foot, 0.004f, z), 0.085f, 0.008f, 0.075f, 0.002f);
                    foreach (int b in Sides) At(k, Bolt, V(foot + b * 0.031f, 0.008f, z), Y).Bolt(0.012f, b + e);
                    k(Dark, top + V(0, 0.01f, 0), D, N, Z * e).Plate(Oblong(0.09f, 0.06f, 0.006f, 1), -0.014f, 0.012f, 0.002f, 0.7f);
                    foreach (int b in Sides) k(Bolt, top + V(0, 0.01f, e * 0.012f) + D * (b * 0.03f), D, N, Z * e).Bolt(0.011f, b);
                }
            foreach (int e in Sides)
            {
                float z = e * (w + 0.024f);
                Bar(k, Dark, V(-0.56f, 0.1f, z), V(-0.875f, 0.24f, z), 0.024f, 0.024f);
                Bar(k, Dark, V(-0.56f, 0.24f, z), V(-0.2f, 0.52f, e * 0.25f), 0.024f, 0.024f);
            }
            foreach (float x in new[] { -0.56f, -0.875f }) Bar(k, Dark, V(x, x < -0.7f ? 0.18f : 0.34f, -w - 0.02f), V(x, x < -0.7f ? 0.18f : 0.34f, w + 0.02f), 0.028f, 0.028f);
        }

        /// <summary>A borracha à volta dos dois tambores.</summary>
        public static void BeltLoop(On k)
        {
            int bend = Mold.Rough ? 4 : 12;
            var rows = new List<Vector3[]>();
            const float r = R - 0.001f;
            void Row(Vector3 c, float a) { Vector3 p = c + N * (Mathf.Cos(a) * r) + D * (Mathf.Sin(a) * r); rows.Add(new[] { p - Z * (Belt / 2), p + Z * (Belt / 2) }); }
            for (int i = 0; i <= bend; i++) Row(Head, i * Mathf.PI / bend);
            for (int i = 0; i <= bend; i++) Row(Tail, Mathf.PI + i * Mathf.PI / bend);
            rows.Add(rows[0]);
            k(Rubber, default, X, Y, Z).Loft(rows.ToArray(), p => { p.z = 0; float s = Mathf.Clamp(Vector3.Dot(p - Tail, D), 0, Run); return p - Tail - D * s; }, true);
        }

        /// <summary>Uma travessa da borracha, na origem: x ao comprido do tapete, y para fora.</summary>
        public static void Cleat(On k) =>
            k(Rubber, default, X, Y, Z).Plate(new[] { new Vector2(-0.012f, -0.001f), new Vector2(0.01f, -0.001f), new Vector2(0.004f, 0.03f), new Vector2(-0.003f, 0.03f) }, -Belt / 2 + 0.006f, Belt / 2 - 0.006f, 0.0015f, 0);

        /// <summary>Onde está um ponto da volta do tapete: s = 0 à entrada, Run lá em cima, e o resto por baixo.</summary>
        public static (Vector3 at, Quaternion turn) Place(float s)
        {
            s = Mathf.Repeat(s, Loop);
            float half = Mathf.PI * R;
            Vector3 c, n;
            if (s < Run) (c, n) = (Tail + D * s, N);
            else if (s < Run + half) { float a = (s - Run) / R; (c, n) = (Head, N * Mathf.Cos(a) + D * Mathf.Sin(a)); }
            else if (s < 2 * Run + half) (c, n) = (Head - D * (s - Run - half), -N);
            else { float a = (s - 2 * Run - half) / R; (c, n) = (Tail, -N * Mathf.Cos(a) - D * Mathf.Sin(a)); }
            return (c + n * (R - 0.001f), Quaternion.LookRotation(Z, n));
        }

        /// <summary>Os cacos entre duas travessas: pratos partidos, vidros com furo e bocados. Há quatro maneiras.</summary>
        public static void Scrap(On k, int kind)
        {
            float pitch = Loop / Bays;
            void Shard(float x, float z, float size, int seed, bool hole, float y)
            {
                var q = Quaternion.Euler(Dice(seed, kind, 1) * 14 - 7, Dice(seed, kind, 2) * 360, Dice(seed, kind, 3) * 14 - 7);
                int n = hole ? 22 : 5 + (int)(Dice(seed, kind, 4) * 3);
                var o = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2 / n, r = size;
                    // Redondo, mas com um bocado partido; os outros são bicudos.
                    if (hole) r *= a > 4.4f ? 0.72f + 0.12f * Dice(i, seed, 5) : 1; else r *= 0.62f + 0.5f * Dice(i, seed, 6);
                    o[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                }
                Vector3 at = V(x, y, z);
                Sheet(k, "RealShard", "RealShardCut", at, q * X, q * Z, q * Y, o, 0.0055f, 0.0008f);
                if (hole && !Mold.Rough) k(Black, at + q * Y * 0.0058f, q * X, q * Z, q * Y).Plate(Disc(size * 0.17f, 3), -0.0002f, 0);
            }
            float room = pitch * 0.5f;
            Shard(room - 0.012f, -0.085f, 0.068f, 1, kind != 2, 0.007f);
            Shard(room + 0.012f, 0.075f, 0.072f, 2, kind == 2, 0.007f);
            Shard(room - 0.03f, 0.005f, 0.05f, 3, false, 0.014f);
            if (Mold.Rough) return;
            Shard(room + 0.03f, -0.02f, 0.045f, 4, false, 0.02f);
            Shard(room - 0.04f, 0.13f, 0.034f, 5, false, 0.012f);
            Shard(room + 0.045f, -0.14f, 0.032f, 6, false, 0.012f);
            for (int i = 0; i < 12; i++) Chip(k, i % 4 == 3 ? "RealChipGlass" : "RealShard", V(0.02f + Dice(i, kind, 8) * (pitch - 0.045f), 0.004f, (Dice(i, kind, 9) - 0.5f) * 0.32f), i, kind + 40, 0.008f + 0.008f * Dice(i, kind, 10));
        }

        // ---------- Íman ----------

        /// <summary>Sítio do tambor do íman, e da caixa vermelha onde cai o metal.</summary>
        public static readonly Vector3 DrumAt = Up(0.545f, 0.175f), RedAt = DrumAt + new Vector3(-0.03f, -0.165f, -0.291f);
        static void Magnet(On k)
        {
            const float w = Belt / 2 + 0.014f;
            foreach (int s in Sides)
            {
                // Suporte dos dois lados, a partir do lado do tapete.
                k(Dark, Up(0.545f, 0.115f, s * (w + 0.018f)), D, N, Z).Plate(new[] { new Vector2(-0.06f, -0.075f), new Vector2(0.06f, -0.075f), new Vector2(0.032f, 0.085f), new Vector2(-0.032f, 0.085f) }, -0.006f, 0.006f, 0.002f, 0.7f);
                foreach (int e in Sides) k(Bolt, Up(0.545f + e * 0.042f, 0.062f, s * (w + 0.024f)), D, N, Z * s).Bolt(0.012f, e);
                At(k, Black, DrumAt + Z * (s * (w + 0.022f)), Z * s).Turn(32, (0, 0.034f), (0.018f, 0.032f), (0.022f, 0.026f), (0.022f, 0.012f), (0.032f, 0.011f), (0.032f, 0));
            }
            // Caixa vermelha, aberta, presa ao lado do tapete.
            Tub(k, "RealMagnet", RedAt, 0.17f, 0.1f, 0.115f, 0.015f, 0.004f);
            foreach (int s in Sides) k(Dark, RedAt + V(s * 0.06f, -0.035f, 0.055f), X, Y, Z).Plate(Oblong(0.014f, 0.07f, 0), -0.012f, 0.03f, 0.001f, 0.6f);
            Box(k, Dark, RedAt + V(0, -0.0565f, 0.01f), 0.14f, 0.007f, 0.11f, 0.001f);
            Metal(k, RedAt);
        }

        /// <summary>O tambor, na origem, com o eixo em Z: roda.</summary>
        public static void Drum(On k)
        {
            const float w = Belt / 2 + 0.022f, r = 0.07f;
            k("RealResin", default, X, Y, Z).Turn(40, (-w, 0), (-w, r * 0.9f), (-w + 0.006f, r), (-w + 0.05f, r), (-w + 0.052f, r - 0.003f), (w - 0.052f, r - 0.003f), (w - 0.05f, r), (w - 0.006f, r), (w, r * 0.9f), (w, 0));
            foreach (int s in Sides) k(Steel, V(0, 0, s * (w - 0.055f)), X, Y, Z).Turn(40, (-0.004f, r - 0.0025f), (-0.003f, r + 0.001f), (0.003f, r + 0.001f), (0.004f, r - 0.0025f));
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3;
                Vector3 o = V(Mathf.Cos(a), Mathf.Sin(a), 0);
                // Réguas de aço ao comprido, que arrastam o metal até ao lado, e avisos.
                k(Steel, o * (r - 0.002f), Vector3.Cross(o, Z), o, Z).Plate(Oblong(0.006f, 0.008f, 0.001f, 1), -w + 0.06f, w - 0.06f, 0.001f, 0.8f);
                if (i % 2 == 0 && !Mold.Rough) { Vector3 q = Quaternion.Euler(0, 0, 30) * o; Label(k, Sign, q * (r - 0.0022f), q, 0.045f, 0.045f, Danger); }
            }
        }

        static void Metal(On k, Vector3 c)
        {
            Box(k, "RealBitDark", c + V(0, 0.012f, 0), 0.155f, 0.01f, 0.1f, 0);
            if (Mold.Rough) return;
            for (int i = 0; i < 70; i++)
            {
                Vector3 at = c + V((Dice(i, 1, 60) - 0.5f) * 0.14f, 0.018f + 0.012f * Dice(i, 2, 60), (Dice(i, 3, 60) - 0.5f) * 0.085f);
                var q = Quaternion.Euler(Dice(i, 4, 60) * 80 - 40, Dice(i, 5, 60) * 360, 0);
                if (i % 5 == 0) k(Steel, at, q * X, q * Z, q * Y).Plate(Mold.Hex(0.012f, 0), 0, 0.005f, 0.0006f, 1);
                else if (i % 5 == 1) k(Steel, at, q * X, q * Y, q * Z).Turn(7, (0, 0), (0, 0.0022f), (0.03f, 0.0022f), (0.03f, 0));
                else Chip(k, i % 2 == 0 ? Steel : "RealGalva", at, i, 61, 0.008f);
            }
        }

        /// <summary>Caixa aberta em cima, com aba e lados um pouco inclinados. c é o meio.</summary>
        static void Tub(On k, string m, Vector3 c, float w, float h, float d, float slope, float t)
        {
            foreach (int s in Sides)
            {
                Vector3 up = V(s * slope, h, 0).normalized, o = V(up.y, -up.x, 0) * s;
                k(m, c + X * (s * (w / 2 - slope / 2)), Z, up, o).Plate(Oblong(d - slope, h, 0), -t, 0, 0.0008f, 0.7f);
                up = V(0, h, s * slope).normalized; o = V(0, -up.z, up.y) * s;
                k(m, c + Z * (s * (d / 2 - slope / 2)), X, up, o).Plate(Oblong(w - slope * 0.4f, h, 0), -t, 0, 0.0008f, 0.7f);
                Box(k, m, c + V(s * (w / 2 + 0.003f), h / 2, 0), 0.012f, 0.007f, d + 0.012f, 0.0015f, 0.8f);
                Box(k, m, c + V(0, h / 2, s * (d / 2 + 0.003f)), w + 0.012f, 0.007f, 0.012f, 0.0015f, 0.8f);
            }
            Box(k, m, c - Y * (h / 2 - t / 2), w - slope * 1.6f, t, d - slope * 1.6f, 0.001f);
        }

        // ---------- Estrutura ----------

        const float Deck = 0.6f;
        static void Platform(On k)
        {
            const float a = -0.2f, b = 0.525f, z0 = 0.25f, h = 0.05f;
            // Perfis em U dos lados, com as travessas.
            foreach (int s in Sides)
            {
                Box(k, Dark, V((a + b) / 2, Deck - h / 2, s * z0), b - a, h, 0.007f, 0.001f, 0.7f);
                foreach (int e in Sides) Box(k, Dark, V((a + b) / 2, Deck - h / 2 + e * (h / 2 - 0.0035f), s * (z0 + 0.01f)), b - a, 0.007f, 0.027f, 0.0015f, 0.8f);
                Bolts(k, V(a + 0.03f, Deck - h / 2, s * (z0 + 0.0035f)), V(a + 0.13f, Deck - h / 2, s * (z0 + 0.0035f)), 3, Z * s, 0.013f);
                Bolts(k, V(b - 0.13f, Deck - h / 2, s * (z0 + 0.0035f)), V(b - 0.03f, Deck - h / 2, s * (z0 + 0.0035f)), 3, Z * s, 0.013f);
                foreach (float x in new[] { a + 0.02f, b - 0.02f })
                {
                    Bar(k, Dark, V(x, 0.008f, s * z0), V(x, Deck - h + 0.004f, s * z0), 0.036f, 0.036f);
                    Box(k, Dark, V(x, 0.004f, s * z0), 0.08f, 0.008f, 0.08f, 0.002f);
                    foreach (int e in Sides) At(k, Bolt, V(x + e * 0.029f, 0.008f, s * (z0 + 0.026f)), Y).Bolt(0.012f, e + s);
                }
                // Base do crivo: viga entre as pernas.
                Box(k, Dark, V((a + b) / 2, 0.345f, s * z0), b - a - 0.04f, 0.045f, 0.03f, 0.003f, 0.7f);
                Label(k, Sign, V(0.16f, 0.345f, s * (z0 + 0.0156f)), Z * s, 0.04f, 0.04f, Danger);
            }
            foreach (float x in new[] { a, -0.03f, 0.2f, 0.33f, b }) Box(k, Dark, V(x, Deck - h / 2, 0), 0.03f, h - 0.004f, z0 * 2, 0.002f, 0.6f);
            foreach (float x in new[] { a + 0.02f, b - 0.02f }) Box(k, Dark, V(x, 0.345f, 0), 0.03f, 0.035f, z0 * 2, 0.002f, 0.6f);
            Box(k, Dark, V((0.33f + b) / 2, Deck + 0.003f, -0.02f), b - 0.32f, 0.006f, 0.4f, 0.001f, 0.6f);
            // Funil dos finos, por baixo do crivo.
            Frustum(k, Dark, V(0.16f, 0.17f, 0), 0.12f, 0.12f, V(0.16f, 0.345f, 0), 0.5f, 0.4f, 0.004f);
            Box(k, Galva, V(0.16f, 0.15f, 0), 0.13f, 0.05f, 0.13f, 0.003f);
            // Tabuleiro dos finos, no chão.
            Tub(k, Dark, V(0.16f, 0.06f, 0), 0.34f, 0.1f, 0.34f, 0.01f, 0.005f);
            Heap(k, V(0.16f, 0.055f, 0), 0.31f, 0.31f, 0.004f, 0.035f, default, 5, 30);
        }

        /// <summary>Funil de quatro lados em chapa, de um retângulo a outro, visto por dentro e por fora.</summary>
        static void Frustum(On k, string m, Vector3 a, float aw, float ad, Vector3 b, float bw, float bd, float t)
        {
            Vector3 C(Vector3 o, float w, float d, int x, int z) => o + V(x * w / 2, 0, z * d / 2);
            var turn = new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) };
            for (int i = 0; i < 4; i++)
            {
                var (x0, z0) = turn[i]; var (x1, z1) = turn[(i + 1) % 4];
                Vector3 outward = V(x0 + x1, 0, z0 + z1).normalized;
                Vector3 p = C(a, aw, ad, x0, z0), q = C(a, aw, ad, x1, z1), r = C(b, bw, bd, x0, z0), s = C(b, bw, bd, x1, z1);
                Vector3 n = Vector3.Cross(q - p, r - p).normalized;
                if (Vector3.Dot(n, outward) < 0) n = -n;
                k(m, default, X, Y, Z).Loft(new[] { new[] { p, q }, new[] { r, s } }, _ => n, true);
                k(m, default, X, Y, Z).Loft(new[] { new[] { p - n * t, q - n * t }, new[] { r - n * t, s - n * t } }, _ => -n, true);
            }
        }

        // ---------- Triturador ----------

        const float CX = 0.08f, CW = 0.4f, CD = 0.38f, CTop = 0.875f, Rim = 1.056f;
        static void Crusher(On k)
        {
            float f = -CD / 2;
            Box(k, Yellow, V(CX, (Deck + CTop) / 2, 0), CW, CTop - Deck, CD, 0.004f, 0.8f);
            // Abas em baixo e em cima, com parafusos a toda a volta.
            foreach (float y in new[] { Deck + 0.006f, CTop - 0.004f })
            {
                Box(k, Yellow, V(CX, y, 0), CW + 0.036f, 0.01f, CD + 0.036f, 0.0015f, 0.9f);
                foreach (int s in Sides) Bolts(k, V(CX - CW / 2, y + 0.005f, s * (CD / 2 + 0.009f)), V(CX + CW / 2, y + 0.005f, s * (CD / 2 + 0.009f)), 8, Y, 0.0095f);
            }
            Bolts(k, V(CX - CW / 2 + 0.014f, Deck + 0.035f, f), V(CX - CW / 2 + 0.014f, CTop - 0.03f, f), 5, -Z, 0.0095f);
            Bolts(k, V(CX + CW / 2 - 0.014f, Deck + 0.035f, f), V(CX + CW / 2 - 0.014f, CTop - 0.03f, f), 5, -Z, 0.0095f);
            // Porta de visita: chapa grossa, dobradiças à esquerda, asas e fechos.
            var d = V(CX - 0.055f, 0.735f, f);
            Box(k, Black, d - Z * 0.001f, 0.206f, 0.196f, 0.004f, 0.001f, 0);
            Box(k, Yellow, d - Z * 0.008f, 0.198f, 0.188f, 0.012f, 0.003f, 0.9f);
            Label(k, Sign, d + V(0.012f, 0.012f, -0.0145f), -Z, 0.06f, 0.06f, Danger);
            foreach (int e in Sides)
            {
                Handle(k, Black, d + V(e * 0.078f, -0.01f, -0.014f), Y, -Z, 0.07f, 0.026f, 0.0055f);
                At(k, Steel, d + V(-0.101f, e * 0.064f - 0.016f, -0.012f), Y).Turn(12, (0, 0), (0, 0.006f), (0.032f, 0.006f), (0.032f, 0));
                Box(k, Steel, d + V(0.096f, e * 0.066f, -0.016f), 0.03f, 0.014f, 0.007f, 0.002f, 0.7f);
                Bolts(k, d + V(-0.07f, e * 0.082f, -0.014f), d + V(0.07f, e * 0.082f, -0.014f), 4, -Z, 0.009f);
            }
            // Caixa elétrica ao lado da porta.
            var j = V(CX + 0.132f, 0.742f, f);
            Box(k, Dark, j - Z * 0.022f, 0.098f, 0.165f, 0.044f, 0.004f, 0.7f);
            Box(k, Dark, j - Z * 0.0465f, 0.09f, 0.157f, 0.006f, 0.002f, 0.9f);
            Label(k, Sign, j + V(0, 0.018f, -0.05f), -Z, 0.052f, 0.052f, Danger);
            foreach (int a in Sides) foreach (int b in Sides) At(k, Bolt, j + V(a * 0.037f, b * 0.07f, -0.0495f), -Z).Bolt(0.0085f, a + b);
            Wire(k, 0.0085f, 0.02f, j + V(0, -0.08f, -0.022f), j + V(0, -0.115f, -0.022f), j + V(0.1f, -0.115f, -0.022f));
            // Chumaceira do veio, do lado esquerdo, com a tampa amarela.
            var ax = V(CX - CW / 2, 0.735f, 0.02f);
            At(k, Dark, ax, -X).Turn(40, (0, 0.1f), (0.012f, 0.1f), (0.014f, 0.098f), (0.014f, 0.06f), (0.03f, 0.056f), (0.034f, 0.05f), (0.034f, 0));
            At(k, Yellow, ax, -X).Turn(40, (0.013f, 0.092f), (0.02f, 0.09f), (0.02f, 0.066f), (0.013f, 0.064f));
            At(k, Bolt, ax, -X).Axes(ax, Z, Y, -X).Bolts(8, 0.078f, 0.02f, 0.012f);
            // Tremonha: gola, funil de chapa com cantoneiras, e a borda.
            Box(k, Dark, V(CX, CTop + 0.006f, 0), CW + 0.03f, 0.01f, CD + 0.03f, 0.0015f, 0.8f);
            Vector3 low = V(CX, CTop + 0.01f, 0), high = V(CX, Rim, 0);
            const float hw = 0.62f, hd = 0.56f;
            Frustum(k, Dark, low, CW - 0.04f, CD - 0.03f, high, hw, hd, 0.005f);
            foreach (int a in Sides)
            {
                foreach (int b in Sides) Bar(k, Dark, low + V(a * (CW / 2 - 0.021f), 0, b * (CD / 2 - 0.016f)), high + V(a * hw / 2, 0, b * hd / 2), 0.012f, 0.012f, 0.002f);
                Box(k, Dark, high + V(a * (hw / 2 + 0.008f), 0, 0), 0.026f, 0.008f, hd + 0.042f, 0.0015f, 0.9f);
                Box(k, Dark, high + V(0, 0, a * (hd / 2 + 0.008f)), hw + 0.042f, 0.008f, 0.026f, 0.0015f, 0.9f);
                Bolts(k, high + V(-hw / 2 + 0.02f, 0.004f, a * (hd / 2 + 0.01f)), high + V(hw / 2 - 0.02f, 0.004f, a * (hd / 2 + 0.01f)), 9, Y, 0.009f);
                // Nervura a meio de cada chapa.
                Bar(k, Dark, low + V(0, 0, a * (CD / 2 - 0.014f)), high + V(0, 0, a * hd / 2), 0.007f, 0.018f, 0.001f);
                Bar(k, Dark, low + V(a * (CW / 2 - 0.02f), 0, 0), high + V(a * hw / 2, 0, 0), 0.018f, 0.007f, 0.001f);
            }
            // Vidro a cair lá dentro, para não se ver o fundo vazio.
            Heap(k, V(CX, CTop + 0.05f, 0), 0.43f, 0.4f, 0, 0.05f, new Vector2(-0.03f, 0), 9, 60);
        }

        // ---------- Motor e guarda da correia ----------

        static void Drive(On k)
        {
            var m = V(0.425f, Deck + 0.111f, -0.055f);
            const float r = 0.092f, len = 0.29f, z0 = 0.2f, z1 = 0.268f;
            Box(k, Dark, V(m.x, Deck + 0.014f, m.z), 0.2f, 0.018f, 0.22f, 0.002f, 0.7f);
            Motor(k, MotorBlue, Blue, m, -Z, r, len, r * 0.98f);
            Rod(k, Steel, m + Z * (len / 2 - 0.01f), V(m.x, m.y, z0 + 0.02f), 0.014f);
            // Guarda amarela: um cárter que passa pelas duas polias, com a rede em cima, do lado e atrás.
            Vector2 p = new Vector2(CX + 0.03f, 0.76f), q = new Vector2(m.x, m.y);
            float big = 0.125f, small = 0.095f;
            Vector2[] Loop2(float grow)
            {
                Vector2 dir = (q - p).normalized;
                float lean = Mathf.Acos((big - small) / (q - p).magnitude), way = Mathf.Atan2(dir.y, dir.x);
                var o = new List<Vector2>();
                const int n = 14;
                for (int i = 0; i <= n; i++) { float a = way - lean + 2 * lean * i / n; o.Add(q + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (small + grow)); }
                for (int i = 0; i <= n; i++) { float a = way + lean + (2 * Mathf.PI - 2 * lean) * i / n; o.Add(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (big + grow)); }
                return o.ToArray();
            }
            Vector2 mid = (p + q) / 2;
            k(Yellow, default, X, Y, Z).Fan(Loop2(0), mid, z0, z1, 0.003f, 0.9f);
            foreach (float z in new[] { z0 + 0.003f, z1 - 0.009f }) k(Yellow, default, X, Y, Z).Fan(Loop2(0.006f), mid, z, z + 0.006f, 0.001f, 0.9f);
            if (!Mold.Rough)
            {
                // A rede: por cima do cárter, um pouco para dentro das abas.
                var o = Loop2(0.0008f);
                var rows = new Vector3[o.Length + 1][];
                for (int i = 0; i <= o.Length; i++) { var a = o[i % o.Length]; rows[i] = new[] { V(a.x, a.y, z0 + 0.012f), V(a.x, a.y, z1 - 0.012f) }; }
                k(Net, default, X, Y, Z).Loft(rows, w => { Vector2 c = new Vector2(w.x, w.y), near = p + (q - p) * Mathf.Clamp01(Vector2.Dot(c - p, q - p) / (q - p).sqrMagnitude); return c - near; });
                foreach (var (z, way) in new[] { (z0 - 0.0006f, -Z), (z1 + 0.0006f, Z) }) k(Net, V(0, 0, z), X, Y, way).Fan(Loop2(-0.02f), mid, -0.0004f, 0);
                for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; Vector2 b = i < 3 ? p + new Vector2(Mathf.Cos(a + 2), Mathf.Sin(a + 2)) * (big - 0.01f) : q + new Vector2(Mathf.Cos(a + 2.1f), Mathf.Sin(a + 2.1f)) * (small - 0.01f); At(k, Bolt, V(b.x, b.y, z1), Z).Bolt(0.011f, i); }
            }
            Box(k, Yellow, V(m.x + 0.03f, Deck + 0.015f, (z0 + z1) / 2), 0.08f, 0.03f, z1 - z0 - 0.01f, 0.002f);
        }

        // ---------- Crivo ----------

        /// <summary>O crivo, na origem e direito: caixa com a rede, o vidro em cima, as presilhas amarelas e as duas bicas. Treme inteiro.</summary>
        public static void Sieve(On k)
        {
            const float w = 0.6f, d = 0.37f, h = 0.075f, t = 0.007f;
            foreach (int s in Sides)
            {
                Box(k, Dark, V(0, 0, s * (d / 2)), w, h, t, 0.0015f, 0.8f);
                Box(k, Dark, V(0, h / 2, s * (d / 2 + 0.008f)), w, 0.006f, 0.024f, 0.0015f, 0.9f);
                Box(k, Dark, V(0, -h / 2, s * (d / 2 + 0.008f)), w, 0.006f, 0.024f, 0.0015f, 0.9f);
                Bolts(k, V(-w / 2 + 0.03f, 0.012f, s * (d / 2 + t / 2)), V(w / 2 - 0.03f, 0.012f, s * (d / 2 + t / 2)), 7, Z * s, 0.01f);
                foreach (int e in Sides)
                {
                    // Presilha e olhal amarelos, e o apoio da mola.
                    Box(k, Yellow, V(e * 0.235f, -0.008f, s * (d / 2 + 0.012f)), 0.05f, 0.05f, 0.012f, 0.003f, 0.9f);
                    k(Yellow, V(e * 0.235f, 0.052f, s * (d / 2 + 0.01f)), X, Y, Z).Turn(18, (-0.005f, 0.008f), (-0.005f, 0.019f), (0.005f, 0.019f), (0.005f, 0.008f), (0.0051f, 0.008f));
                    Box(k, Dark, V(e * 0.235f, -0.036f, s * (d / 2 + 0.034f)), 0.055f, 0.008f, 0.055f, 0.0015f, 0.8f);
                    Bolts(k, V(e * 0.235f - 0.014f, -0.008f, s * (d / 2 + 0.018f)), V(e * 0.235f + 0.014f, -0.008f, s * (d / 2 + 0.018f)), 2, Z * s, 0.01f);
                }
            }
            Box(k, Dark, V(-w / 2, 0, 0), t, h, d, 0.0015f, 0.8f);
            Box(k, Dark, V(w / 2, -0.024f, 0), t, h - 0.048f, d, 0.0015f, 0.8f);
            // Rede e travessas.
            k("RealGrilleSteel", V(0, -0.005f, 0), X, Z, Y).Plate(Oblong(w - t, d - t, 0), -0.002f, 0);
            for (int i = 1; i < 6; i++) Box(k, Dark, V(-w / 2 + i * w / 6, -0.014f, 0), 0.01f, 0.016f, d - t, 0.001f, 0.5f);
            Heap(k, V(-0.02f, -0.002f, 0), w - 0.05f, d - 0.02f, 0.001f, 0.012f, new Vector2(-0.1f, 0), 3, 170);
            // Motor pequeno que o faz tremer, por baixo.
            Motor(k, "RealMotorGrey", "RealGrilleGrey", V(-0.02f, -0.072f, 0), -Z, 0.032f, 0.14f, 0);
            // Duas bicas: a da frente dá para a caixa e a de trás para o saco.
            foreach (int s in Sides)
            {
                const float long0 = 0.135f, wide = 0.12f;
                float z = s * 0.105f;
                Vector3 o = V(w / 2 + long0 / 2 - 0.004f, -0.016f, z), dir = V(1, -0.22f, 0).normalized, up = V(0.22f, 1, 0).normalized;
                k(Inox, o, dir, up, Z).Plate(Oblong(long0, 0.004f, 0), -wide / 2, wide / 2, 0.0008f, 0.8f);
                foreach (int e in Sides) k(Dark, o + up * 0.018f + Z * (e * wide / 2), dir, up, Z).Plate(new[] { new Vector2(-long0 / 2, -0.02f), new Vector2(long0 / 2, -0.02f), new Vector2(long0 / 2, 0), new Vector2(-long0 / 2, 0.024f) }, -0.002f, 0.002f, 0.0008f, 0.8f);
                Box(k, Yellow, V(w / 2 + 0.01f, 0, z + s * 0.073f), 0.05f, 0.05f, 0.01f, 0.002f, 0.9f);
                if (Mold.Rough) continue;
                for (int i = 0; i < 26; i++) Chip(k, i % 3 == 0 ? "RealShard" : "RealChipGlass", o + dir * ((Dice(i, s, 70) - 0.5f) * long0 * 0.95f) + up * 0.004f + Z * ((Dice(i, s, 71) - 0.5f) * wide * 0.8f), i, 72 + s, 0.005f + 0.006f * Dice(i, s, 73));
            }
        }

        /// <summary>As quatro molas, paradas: entre a base e o crivo.</summary>
        public static void Springs(On k)
        {
            foreach (int e in Sides) foreach (int s in Sides)
                {
                    float x = SieveAt.x + e * 0.235f * Mathf.Cos(SieveTilt * Mathf.Deg2Rad), z = s * (0.37f / 2 + 0.034f), a = 0.3675f, b = SieveAt.y - 0.043f - e * 0.235f * Mathf.Sin(SieveTilt * Mathf.Deg2Rad);
                    At(k, Steel, V(x, a, z), Y).Turn(14, (0, 0.021f), (0.004f, 0.021f), (0.005f, 0.008f), ((b - a) * 0.6f, 0.007f), ((b - a) * 0.6f, 0));
                    if (Mold.Rough) { At(k, Black, V(x, a, z), Y).Turn(12, (0, 0.015f), (b - a, 0.015f)); continue; }
                    const int turns = 4, per = 12;
                    var line = new List<Vector3[]>();
                    for (int i = 0; i <= turns * per; i++)
                    {
                        float t = i * Mathf.PI * 2 / per;
                        Vector3 o = V(Mathf.Cos(t), 0, Mathf.Sin(t)), c = V(x, Mathf.Lerp(a + 0.003f, b - 0.003f, i / (float)(turns * per)), z) + o * 0.0155f;
                        var ring = new Vector3[7];
                        for (int j = 0; j < 7; j++) { float q = j * Mathf.PI / 3; ring[j] = c + (o * Mathf.Cos(q) + Y * Mathf.Sin(q)) * 0.0036f; }
                        line.Add(ring);
                    }
                    k(Black, default, X, Y, Z).Loft(line.ToArray(), p => { Vector3 r = p - V(x, p.y, z); return r - r.normalized * 0.0155f; });
                }
        }

        // ---------- Caixa de aço e saco ----------

        static void Boxes(On k)
        {
            const float w = 0.425f, d = 0.45f, low = 0.052f, top = 0.33f, t = 0.006f;
            var c = Bin;
            foreach (int s in Sides)
            {
                Box(k, Dark, c + V(s * (w / 2 - t / 2), (low + top) / 2, 0), t, top - low, d, 0.001f, 0.7f);
                Box(k, Dark, c + V(0, (low + top) / 2, s * (d / 2 - t / 2)), w, top - low, t, 0.001f, 0.7f);
                // Aba de cima, cantos e nervuras a meio.
                Box(k, Dark, c + V(s * (w / 2 - 0.004f), top - 0.004f, 0), 0.018f, 0.014f, d + 0.008f, 0.002f, 1);
                Box(k, Dark, c + V(0, top - 0.004f, s * (d / 2 - 0.004f)), w + 0.008f, 0.014f, 0.018f, 0.002f, 1);
                Box(k, Dark, c + V(0, (low + top) / 2, s * (d / 2)), 0.022f, top - low - 0.01f, 0.01f, 0.0015f, 0.9f);
                foreach (int e in Sides) Box(k, Dark, c + V(s * (w / 2 - 0.01f), (0.004f + top) / 2, e * (d / 2 - 0.01f)), 0.026f, top - 0.012f, 0.026f, 0.002f, 0.9f);
                // Encaixes do empilhador.
                Box(k, Dark, c + V(s * 0.1f, 0.03f, 0), 0.08f, 0.045f, d - 0.03f, 0.002f, 0.8f);
                foreach (int e in Sides) Box(k, Black, c + V(s * 0.1f, 0.029f, e * (d / 2 - 0.0148f)), 0.066f, 0.031f, 0.001f, 0, 0);
            }
            Box(k, Dark, c + V(0, low + 0.003f, 0), w - 0.01f, 0.006f, d - 0.01f, 0.001f, 0);
            Heap(k, c + V(0, 0.262f, 0), w - 0.014f, d - 0.014f, -0.012f, 0.045f, new Vector2(-0.075f, 0.13f), 1, 190);
            Pallet(k, Bag);
            BigBag(k, Bag + Y * 0.062f);
        }

        static void Pallet(On k, Vector3 c)
        {
            const float w = 0.4f, d = 0.4f;
            for (int i = 0; i < 5; i++) Box(k, "RealPallet", c + V(0, 0.056f, (i - 2) * (d - 0.07f) / 4), w, 0.011f, 0.066f, 0.0015f, 0);
            for (int i = -1; i <= 1; i++)
            {
                for (int j = -1; j <= 1; j++) Box(k, "RealPallet", c + V(i * (w / 2 - 0.03f), 0.031f, j * (d / 2 - 0.035f)), 0.056f, 0.038f, 0.066f, 0.002f, 0);
                k("RealPallet", c + V(i * (w / 2 - 0.03f), 0.006f, 0), Z, Y, X).Plate(Oblong(d, 0.011f, 0.0015f, 1), -0.028f, 0.028f, 0.0015f, 0);
            }
        }

        static void BigBag(On k, Vector3 c)
        {
            const float w = 0.345f, h = 0.29f;
            int up = Mold.Rough ? 4 : 14, around = Mold.Rough ? 12 : 56;
            var rows = new Vector3[up + 4][];
            Vector3 At0(float v, float a, float shrink)
            {
                // Quadrado de cantos redondos, com a barriga a meio e as pregas do pano.
                float cs = Mathf.Cos(a), sn = Mathf.Sin(a), p = 3.4f;
                float q = 1 / Mathf.Pow(Mathf.Pow(Mathf.Abs(cs), p) + Mathf.Pow(Mathf.Abs(sn), p), 1 / p);
                float belly = 0.93f + 0.13f * Mathf.Sin(Mathf.Clamp01(v * 1.05f) * Mathf.PI) - 0.05f * Mathf.Clamp01(1 - v * 9);
                float fold = Mold.Rough ? 0 : (Mathf.PerlinNoise(a * 5 + 40, v * 5) - 0.5f) * 0.012f + Mathf.Sin(a * 22 + v * 7) * 0.0022f * (0.3f + v);
                return c + V(cs * q * w / 2 * belly, v * h, sn * q * w / 2 * belly) + V(cs, 0, sn) * (fold - shrink);
            }
            for (int i = 0; i < up + 4; i++)
            {
                rows[i] = new Vector3[around + 1];
                for (int j = 0; j <= around; j++)
                {
                    float a = j % around * Mathf.PI * 2 / around;
                    float wave = Mold.Rough ? 0 : (Mathf.PerlinNoise(a * 2.2f + 9, 3) - 0.5f) * 0.035f;
                    // A borda dobra para dentro e desce até ao vidro.
                    rows[i][j] = i <= up ? At0(i / (float)up, a, 0) + Y * (wave * i / up) : At0(1 - (i - up) * 0.055f, a, 0.004f + (i - up) * 0.002f) + Y * wave;
                }
            }
            k("RealBag", default, X, Y, Z).Loft(rows, p => p.y > c.y + h * 0.99f ? Y : V(p.x - c.x, 0, p.z - c.z));
            var inner = new Vector3[2][];
            for (int i = 0; i < 2; i++) { inner[i] = new Vector3[around + 1]; for (int j = 0; j <= around; j++) inner[i][j] = At0(0.99f - i * 0.3f, j % around * Mathf.PI * 2 / around, 0.014f); }
            k("RealBag", default, X, Y, Z).Loft(inner, p => V(c.x - p.x, 0, c.z - p.z));
            Heap(k, c + Y * 0.232f, w * 0.97f, w * 0.97f, 0, 0.042f, new Vector2(-0.09f, -0.09f), 2, 130, 0.2f);
            // Fitas azuis cosidas nos cantos, com a alça em cima.
            foreach (int s in Sides) foreach (int e in Sides)
                {
                    var o = V(s, 0, e).normalized;
                    float a = Mathf.Atan2(e, s);
                    var line = new List<Vector3[]>();
                    Vector3 side = Vector3.Cross(Y, o);
                    int n = Mold.Rough ? 3 : 8;
                    for (int i = 0; i <= n; i++) { Vector3 q = At0(0.1f + 0.9f * i / n, a, -0.002f); line.Add(new[] { q - side * 0.0115f, q + side * 0.0115f }); }
                    k("RealStrapBlue", default, X, Y, Z).Loft(line.ToArray(), _ => o);
                    // Alça: uma fita em arco, vista dos dois lados.
                    Vector3 root = At0(1, a, -0.001f);
                    var arc = new List<Vector3[]>();
                    int m = Mold.Rough ? 4 : 14;
                    for (int i = 0; i <= m; i++) { float t = i * Mathf.PI / m; Vector3 q = root + side * (-Mathf.Cos(t) * 0.026f) + Y * (Mathf.Sin(t) * 0.07f - 0.02f) + o * (Mathf.Sin(t) * 0.006f); arc.Add(new[] { q - o * 0.008f, q + o * 0.008f }); }
                    foreach (int f in Sides) k("RealStrapBlue", default, X, Y, Z).Loft(arc.ToArray(), p => (p - root - Y * 0.01f) * f);
                }
        }

        // ---------- Filtro do pó ----------

        static void Filter(On k)
        {
            const float w = 0.37f, d = 0.37f, low = 0.7f, mid = 0.765f, high = 1.12f, top = 1.25f;
            var c = V(0.775f, 0, 0.265f);
            foreach (int a in Sides) foreach (int b in Sides)
                {
                    Vector3 p = c + V(a * (w / 2 + 0.008f), 0, b * (d / 2 + 0.008f));
                    Bar(k, Dark, p + Y * 0.006f, p + Y * high, 0.026f, 0.026f, 0.002f);
                    Box(k, Dark, p + V(-a * 0.006f, 0.003f, -b * 0.006f), 0.05f, 0.006f, 0.05f, 0.001f);
                }
            foreach (int s in Sides)
            {
                Box(k, Dark, c + V(0, mid - 0.012f, s * (d / 2 + 0.008f)), w, 0.03f, 0.02f, 0.002f, 0.8f);
                Box(k, Dark, c + V(s * (w / 2 + 0.008f), mid - 0.012f, 0), 0.02f, 0.03f, d, 0.002f, 0.8f);
                Box(k, Dark, c + V(s * (w / 2), (mid + high) / 2, 0), 0.006f, high - mid, d, 0.001f, 0.7f);
            }
            Box(k, Dark, c + V(0, (mid + high) / 2, d / 2), w, high - mid, 0.006f, 0.001f, 0.7f);
            // À frente vê-se o pano plissado, entre duas ombreiras.
            foreach (int s in Sides) Box(k, Dark, c + V(s * (w / 2 - 0.028f), (mid + high) / 2, -d / 2), 0.056f, high - mid, 0.008f, 0.0015f, 0.8f);
            Box(k, Dark, c + V(0, high - 0.012f, -d / 2), w - 0.1f, 0.024f, 0.008f, 0.0015f, 0.8f);
            const float open = w - 0.112f;
            int pleats = Mold.Rough ? 6 : 15;
            var rows = new[] { new Vector3[pleats * 2 + 1], new Vector3[pleats * 2 + 1] };
            for (int i = 0; i < 2; i++) for (int j = 0; j <= pleats * 2; j++) rows[i][j] = c + V((j / (pleats * 2f) - 0.5f) * open, i == 0 ? mid : high - 0.02f, -d / 2 + (j % 2 == 0 ? 0.008f : 0.0155f));
            // Cada prega com a sua face, para o vinco se notar.
            for (int j = 0; j < pleats * 2; j++) k("RealPleat", default, X, Y, Z).Loft(new[] { new[] { rows[0][j], rows[0][j + 1] }, new[] { rows[1][j], rows[1][j + 1] } }, _ => -Z);
            foreach (int s in Sides) k(Inox, c + V(s * open / 6, (mid + high) / 2, -d / 2 + 0.004f), X, Y, Z).Plate(Oblong(0.01f, high - mid, 0), -0.003f, 0.003f, 0.0005f, 0.5f);
            // Funil do pó, com a válvula e a manga.
            Frustum(k, Dark, c + Y * 0.57f, 0.075f, 0.075f, c + Y * (mid - 0.012f), w, d, 0.004f);
            At(k, Galva, c + Y * 0.505f, Y).Turn(28, (0, 0), (0, 0.036f), (0.022f, 0.036f), (0.022f, 0.046f), (0.03f, 0.046f), (0.03f, 0.04f), (0.056f, 0.04f), (0.056f, 0.05f), (0.066f, 0.05f), (0.066f, 0));
            // Caixa de cima, com tampa e o ventilador azul.
            Box(k, Dark, c + Y * ((high + top) / 2), w + 0.02f, top - high, d + 0.02f, 0.003f, 0.8f);
            Box(k, Dark, c + Y * (high + 0.004f), w + 0.045f, 0.01f, d + 0.045f, 0.0015f, 0.9f);
            Box(k, Dark, c + Y * (top + 0.003f), w + 0.04f, 0.009f, d + 0.04f, 0.0015f, 0.9f);
            foreach (int s in Sides) { Bolts(k, c + V(-w / 2, top + 0.0075f, s * (d / 2 + 0.01f)), c + V(w / 2, top + 0.0075f, s * (d / 2 + 0.01f)), 6, Y, 0.0095f); Bolts(k, c + V(-w / 2, high + 0.009f, s * (d / 2 + 0.016f)), c + V(w / 2, high + 0.009f, s * (d / 2 + 0.016f)), 6, Y, 0.0095f); }
            Label(k, Sign, c + V(0.1f, (high + top) / 2, -d / 2 - 0.0105f), -Z, 0.06f, 0.06f, Danger);
            Motor(k, MotorBlue, Blue, c + V(0.03f, top + 0.064f, 0), -Z, 0.05f, 0.18f, 0.0555f);
            At(k, Dark, c + V(0.03f, top + 0.064f, 0.075f), Z).Turn(32, (0, 0), (0, 0.06f), (0.05f, 0.06f), (0.053f, 0.055f), (0.053f, 0));
            // Tubo galvanizado do triturador ao filtro, com as juntas em espiral.
            const float r = 0.045f;
            Vector3 p0 = V(0.2f, 0.985f, 0.165f), p1 = V(0.2f, 1.185f, 0.165f), p2 = V(c.x - w / 2 - 0.01f, 1.185f, 0.165f);
            k(Galva, default, X, Y, Z).Pipe(r, 0.075f, p0, p1, p2);
            At(k, Galva, p2 - X * 0.008f, X).Turn(30, (-0.006f, r), (-0.006f, r + 0.014f), (0.006f, r + 0.014f), (0.006f, r));
            if (!Mold.Rough)
            {
                for (float y = p0.y + 0.03f; y < p1.y - 0.075f; y += 0.026f) At(k, Galva, V(p1.x, y, p1.z), Y).Turn(30, (-0.0025f, r), (0, r + 0.0018f), (0.0025f, r));
                for (float x = p1.x + 0.08f; x < p2.x - 0.02f; x += 0.026f) At(k, Galva, V(x, p1.y, p1.z), X).Turn(30, (-0.0025f, r), (0, r + 0.0018f), (0.0025f, r));
            }
        }
    }

    /// <summary>
    /// Vidro moído ou metal a cair em fio: bocados soltos numa só malha, que se refaz a cada instante. Só vale a pena ao perto.
    /// </summary>
    public sealed class RealPour
    {
        public struct Fall { public Vector3 from, speed; public float drop, wide; public int count; }
        readonly Fall[] falls;
        readonly Mesh mesh;
        readonly Vector3[] v, n;
        readonly float size;
        public readonly GameObject go;
        static readonly Vector3[] corners = { new Vector3(0, 1, 0), new Vector3(0.9f, -0.5f, 0.2f), new Vector3(-0.5f, -0.4f, 0.8f), new Vector3(-0.4f, -0.5f, -0.8f) };
        static readonly int[] faces = { 0, 2, 1, 0, 3, 2, 0, 1, 3, 1, 2, 3 };

        public RealPour(Transform parent, Material mat, float size, params Fall[] falls)
        {
            (this.falls, this.size) = (falls, size);
            int all = 0;
            foreach (var f in falls) all += f.count;
            (v, n) = (new Vector3[all * 12], new Vector3[all * 12]);
            var tr = new int[v.Length];
            var place = new Vector2[v.Length];
            for (int i = 0; i < tr.Length; i++) { tr[i] = i; place[i] = new Vector2(i * 0.0137f % 1, i * 0.0071f % 1); }
            mesh = new Mesh { name = "Fio" };
            mesh.MarkDynamic();
            mesh.vertices = v;
            mesh.SetUVs(0, place);
            mesh.SetUVs(1, place);
            mesh.colors = new Color[v.Length];
            mesh.triangles = tr;
            go = new GameObject("Fio");
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        public int Triangles => v.Length / 3;

        public void Set(float seconds)
        {
            int at = 0, id = 0;
            foreach (var f in falls)
            {
                // Tempo que leva a cair desde a borda até ao monte.
                float g = 9.81f, down = -f.speed.y, time = (-down + Mathf.Sqrt(down * down + 2 * g * f.drop)) / g;
                for (int i = 0; i < f.count; i++, id++)
                {
                    float phase = Dice(i, id, 1), all = seconds / time + phase, t = Mathf.Repeat(all, 1) * time;
                    int lap = Mathf.FloorToInt(all);
                    float a = Dice(id, lap & 255, 2) - 0.5f, b = Dice(id, lap & 255, 3) - 0.5f, s = size * (0.55f + 0.75f * Dice(id, lap & 255, 4));
                    Vector3 p = f.from + new Vector3(a * 0.012f, b * 0.006f, a * f.wide) + f.speed * t * (0.86f + 0.28f * Dice(id, lap & 255, 5)) + Vector3.down * (g * t * t / 2);
                    p.y = Mathf.Max(p.y, f.from.y - f.drop);
                    var q = Quaternion.Euler(t * 900 * a + id * 40, id * 77, t * 1100 * b + id * 13);
                    for (int j = 0; j < 12; j += 3)
                    {
                        Vector3 x = q * corners[faces[j]] * s, y = q * corners[faces[j + 1]] * s, z = q * corners[faces[j + 2]] * s, face = Vector3.Cross(y - x, z - x).normalized;
                        if (Vector3.Dot(face, x + y + z) < 0) { (y, z) = (z, y); face = -face; }
                        (v[at], v[at + 1], v[at + 2]) = (p + x, p + y, p + z);
                        n[at] = n[at + 1] = n[at + 2] = face;
                        at += 3;
                    }
                }
            }
            mesh.vertices = v;
            mesh.normals = n;
            mesh.RecalculateBounds();
        }
    }
}
