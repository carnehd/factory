using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Garagem de casa para a zona de testes: paredes de bloco, portão seccionado aberto lá em cima, painel de furos com
    /// ferramentas, duas bancadas de madeira velha e as oito coisas de fazer peças à mão (ver Conceitos/manual):
    /// serrote e caixa de corte, berbequim de coluna de manivela, torno de pedal, prensa de alavanca, plaina com formão e
    /// maço, martelo com cola, pregos e grampos, pincel com lata de tinta e spray, e o carrinho de mão. Tudo em tamanho real.
    /// Contas no espaço da garagem: chão em 0, a parede do fundo em +Z e o portão em -Z.
    /// </summary>
    internal static class RealGarage
    {
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Wood = "RealLog", Pine = "RealPine", Handle = "RealTan", Steel = "RealSteel", Blade = "RealBlade", Iron = "RealFrame",
            Green = "RealPaintGreen", Bolt = "RealBolt", Brass = "RealBrass", Red = "RealRed", White = "RealPaintWhite", Rubber = "RealRubber",
            Card = "RealCard", Chrome = "RealInox", Wall = "RealWallGrey", Floor = "RealWallConcrete", Blue = "RealPaintBlue", Black = "RealVinyl";

        /// <summary>Meia largura e meio fundo por dentro, altura das paredes e da bancada.</summary>
        public const float HalfW = 3.5f, HalfD = 1.7f, High = 2.6f, Bench = 0.9f, Door = 1.6f;

        // ---------- Ajudas ----------

        static void Box(Link k, string m, Vector3 c, float w, float h, float d, float r = 0.003f)
        {
            r = Mathf.Min(r, Mathf.Min(w, d) * 0.3f);
            k.On(m, c, X, Z, Y).Plate(Mold.Rect(w, d, r), -h / 2, h / 2, Mathf.Min(r, h * 0.3f), 1);
        }

        static (Vector3, Vector3) Across(Vector3 d)
        {
            var x = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Y : X).normalized;
            return (x, Vector3.Cross(d, x));
        }

        /// <summary>Varão de a até b.</summary>
        static void Rod(Link k, string m, Vector3 a, Vector3 b, float r, int sides = 12)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            var (x, y) = Across(d / len);
            k.On(m, a, x, y, d / len).Turn(sides, (0, 0), (0, r), (len, r), (len, 0));
        }

        /// <summary>Peça torneada ao longo de dir, a partir de a.</summary>
        static Mold Lathe(Link k, string m, Vector3 a, Vector3 dir, int sides, params (float z, float r)[] p)
        {
            var (x, y) = Across(dir.normalized);
            return k.On(m, a, x, y, dir.normalized).Turn(sides, p);
        }

        /// <summary>Barra de secção quadrada de a até b, com o lado "up" para cima.</summary>
        static void Bar(Link k, string m, Vector3 a, Vector3 b, float w, float h, Vector3 up, float r = 0.003f)
        {
            Vector3 d = (b - a).normalized, side = Vector3.Cross(up, d).normalized;
            k.On(m, (a + b) / 2, side, Vector3.Cross(d, side), d).Plate(Mold.Rect(w, h, Mathf.Min(r, Mathf.Min(w, h) * 0.3f)), -(b - a).magnitude / 2, (b - a).magnitude / 2, Mathf.Min(r, 0.003f), 1);
        }

        /// <summary>Roda de raios: aro, cubo e n raios, à volta de axis.</summary>
        static void Wheel(Link k, string rim, string spoke, Vector3 c, Vector3 axis, float r, float thick, float rimW, int n, float hub)
        {
            Lathe(k, rim, c - axis.normalized * thick / 2, axis, 40, (0, r - rimW), (0, r), (thick, r), (thick, r - rimW));
            Lathe(k, spoke, c - axis.normalized * thick * 0.8f, axis, 20, (0, 0), (0, hub), (thick * 1.6f, hub), (thick * 1.6f, 0));
            var (x, y) = Across(axis.normalized);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n;
                Vector3 d = x * Mathf.Cos(a) + y * Mathf.Sin(a);
                Rod(k, spoke, c + d * hub * 0.8f, c + d * (r - rimW * 0.5f), thick * 0.28f, 8);
            }
        }

        // ---------- Garagem ----------

        /// <summary>Chão de cimento, três paredes de bloco, a frente com o vão do portão e o portão aberto lá em cima, nas calhas.</summary>
        public static void Room(Link k)
        {
            k.On(Floor, new Vector3(0, 0, 0), X, Z, Y).Plate(Mold.Rect(HalfW * 2 + 0.3f, HalfD * 2 + 0.3f, 0.01f), -0.002f, 0.006f, 0.002f);
            const float t = 0.15f;
            Box(k, Wall, new Vector3(0, High / 2, HalfD + t / 2), HalfW * 2 + 2 * t, High, t, 0.01f);
            foreach (int s in Sides)
            {
                if (s > 0) Box(k, Wall, new Vector3(s * (HalfW + t / 2), High / 2, 0), t, High, HalfD * 2, 0.01f);
                else Window(k, -HalfW - t / 2, t);
                float w = HalfW + t - Door;
                Box(k, Wall, new Vector3(s * (Door + w / 2), High / 2, -HalfD - t / 2), w, High, t, 0.01f);
                // Calhas do portão: de pé junto ao vão, a curvar para dentro e a correr por baixo do teto.
                var c = new Vector3(s * (Door - 0.05f), 0, -HalfD + 0.04f);
                Bar(k, Steel, c, c + Y * 2.2f, 0.035f, 0.035f, -Z * s);
                Bar(k, Steel, c + Y * 2.32f + Z * 0.12f, c + Y * 2.32f + Z * 2.9f, 0.035f, 0.035f, Y);
                Rod(k, Steel, c + Y * 2.2f, c + Y * 2.32f + Z * 0.12f, 0.018f, 8);
                Rod(k, Steel, c + Y * 2.32f + Z * 2.6f, new Vector3(c.x, High, c.z + 2.6f), 0.012f, 8);
            }
            Box(k, Wall, new Vector3(0, (2.25f + High) / 2, -HalfD - t / 2), Door * 2, High - 2.25f, t, 0.01f);
            // O portão aberto: quatro painéis brancos deitados, com nervuras e dobradiças.
            for (int i = 0; i < 4; i++)
            {
                float z = -HalfD + 0.25f + i * 0.62f;
                Box(k, White, new Vector3(0, 2.34f, z + 0.3f), Door * 2 - 0.12f, 0.04f, 0.6f, 0.006f);
                foreach (float x in new[] { -1.0f, 0, 1.0f }) Box(k, Steel, new Vector3(x, 2.315f, z + 0.6f), 0.08f, 0.01f, 0.05f, 0.002f);
                for (int j = 0; j < 2; j++) Box(k, White, new Vector3(0, 2.316f, z + 0.15f + j * 0.3f), Door * 2 - 0.2f, 0.006f, 0.02f, 0.002f);
            }
            Box(k, Steel, new Vector3(0, 2.31f, -HalfD + 0.25f), 0.3f, 0.02f, 0.06f, 0.004f);
            // Lâmpada de tubo no teto, para lá do portão aberto.
            Box(k, White, new Vector3(0, High - 0.03f, 1.3f), 1.25f, 0.05f, 0.12f, 0.01f);
            // Painel de furos atrás das bancadas.
            float x0 = -2.15f, x1 = 2.4f, y0 = 1.02f, y1 = 2.05f, zp = HalfD - 0.025f;
            k.On("RealPeg", new Vector3((x0 + x1) / 2, (y0 + y1) / 2, zp), X, Y, Z).Plate(Mold.Rect(x1 - x0, y1 - y0, 0.004f), -0.003f, 0.003f, 0.001f);
            foreach (int s in Sides) Box(k, Wood, new Vector3(s > 0 ? x1 + 0.02f : x0 - 0.02f, (y0 + y1) / 2, zp), 0.04f, y1 - y0 + 0.04f, 0.03f);
            Hung(k, zp - 0.005f);
        }

        /// <summary>Teto de placas, numa camada que só se vê de dentro, a pé: de cima vê-se a garagem aberta.</summary>
        public static void Ceiling(Link k)
        {
            Box(k, White, new Vector3(0, High + 0.03f, 0), HalfW * 2 + 0.3f, 0.06f, HalfD * 2 + 0.3f, 0.005f);
            for (float x = -HalfW + 0.6f; x < HalfW; x += 0.6f) Box(k, Steel, new Vector3(x, High - 0.005f, 0), 0.03f, 0.01f, HalfD * 2, 0.002f);
        }

        /// <summary>O que está pendurado no painel: chaves de fendas, chaves de boca, um esquadro e um serrote de costas.</summary>
        static void Hung(Link k, float z)
        {
            string[] tops = { Red, Blue, Handle, Red, Blue, Handle, Red, Blue };
            for (int i = 0; i < 8; i++)
            {
                var a = new Vector3(-1.95f + i * 0.07f, 1.86f, z - 0.03f);
                Lathe(k, tops[i], a, -Y, 14, (0, 0), (0, 0.01f), (0.015f, 0.014f), (0.09f, 0.013f), (0.1f, 0.009f), (0.1f, 0));
                Rod(k, Steel, a - Y * 0.1f, a - Y * (0.22f + (i % 3) * 0.04f), 0.003f, 8);
            }
            for (int i = 0; i < 6; i++)
            {
                float len = 0.13f + i * 0.025f;
                var a = new Vector3(-1.2f + i * 0.08f, 1.9f, z - 0.006f);
                k.On(Chrome, a - Y * len / 2, X, Y, Z).Plate(Mold.Round(3, (-0.008f, -len / 2, 0.004f), (0.008f, -len / 2, 0.004f), (0.008f, len / 2, 0.004f), (-0.008f, len / 2, 0.004f)), -0.003f, 0.003f, 0.001f);
                foreach (int e in Sides)
                    k.On(Chrome, a - Y * (len / 2 - e * len / 2), X, Y, Z).Plate(Mold.Round(4, (-0.02f, -0.012f, 0.008f), (0.02f, -0.012f, 0.008f), (0.012f, 0.014f, 0.003f), (-0.012f, 0.014f, 0.003f)), -0.004f, 0.004f, 0.001f);
            }
            // Esquadro.
            k.On(Steel, new Vector3(-0.55f, 1.62f, z - 0.004f), X, Y, Z).Plate(new[] { new Vector2(0, 0), new Vector2(0.3f, 0), new Vector2(0.3f, 0.03f), new Vector2(0.03f, 0.03f), new Vector2(0.03f, 0.2f), new Vector2(0, 0.2f) }, -0.0015f, 0.0015f);
            k.On(Handle, new Vector3(-0.55f, 1.62f, z - 0.008f), X, Y, Z).Plate(Mold.Rect(0.02f, 0.18f, 0.003f), -0.008f, 0.008f, 0.002f);
            // Serrote de costas e um arco de serra.
            k.On(Blade, new Vector3(-0.1f, 1.62f, z - 0.004f), X, Y, Z).Plate(Mold.Rect(0.3f, 0.08f, 0.002f), -0.0008f, 0.0008f);
            Box(k, Brass, new Vector3(-0.1f, 1.665f, z - 0.004f), 0.3f, 0.014f, 0.006f, 0.001f);
            k.On(Handle, new Vector3(0.1f, 1.64f, z - 0.004f), X, Y, Z).Plate(Mold.Round(4, (0, -0.05f, 0.015f), (0.07f, -0.06f, 0.02f), (0.08f, 0.04f, 0.02f), (0, 0.035f, 0.01f)), -0.011f, 0.011f, 0.003f);
            var f = new Vector3(0.6f, 1.55f, z - 0.01f);
            Rod(k, Iron, f, f + X * 0.32f, 0.005f, 8);
            Rod(k, Iron, f, f + Y * 0.12f, 0.005f, 8);
            Rod(k, Iron, f + X * 0.32f, f + X * 0.32f + Y * 0.12f, 0.005f, 8);
            Rod(k, Iron, f + Y * 0.12f, f + X * 0.32f + Y * 0.12f, 0.004f, 8);
            Lathe(k, Handle, f + X * 0.32f, X, 12, (0, 0), (0, 0.014f), (0.1f, 0.016f), (0.11f, 0));
        }

        /// <summary>Bancada de madeira velha: tampo grosso, quatro pés, travessas e prateleira em baixo, com uma caixa de ferramentas.</summary>
        public static void Workbench(Link k, float w, bool box)
        {
            const float d = 0.7f;
            Box(k, Wood, new Vector3(0, Bench - 0.03f, 0), w, 0.06f, d, 0.006f);
            foreach (int x in Sides)
                foreach (int z in Sides)
                    Box(k, Wood, new Vector3(x * (w / 2 - 0.08f), (Bench - 0.06f) / 2, z * (d / 2 - 0.07f)), 0.08f, Bench - 0.06f, 0.08f, 0.004f);
            foreach (int z in Sides) Box(k, Wood, new Vector3(0, Bench - 0.12f, z * (d / 2 - 0.11f)), w - 0.3f, 0.1f, 0.04f, 0.004f);
            Box(k, Wood, new Vector3(0, 0.2f, 0), w - 0.16f, 0.03f, d - 0.1f, 0.004f);
            foreach (int x in Sides) Box(k, Wood, new Vector3(x * (w / 2 - 0.08f), 0.17f, 0), 0.06f, 0.05f, d - 0.14f, 0.004f);
            if (!box) return;
            // Caixa de ferramentas de chapa, na prateleira.
            var b = new Vector3(-w / 4, 0.215f, 0);
            Box(k, Red, b + Y * 0.09f, 0.48f, 0.18f, 0.22f, 0.008f);
            Box(k, Red, b + Y * 0.19f, 0.49f, 0.02f, 0.23f, 0.006f);
            Rod(k, Black, b + new Vector3(-0.1f, 0.24f, 0), b + new Vector3(0.1f, 0.24f, 0), 0.01f);
            foreach (int x in Sides) Rod(k, Steel, b + new Vector3(x * 0.1f, 0.2f, 0), b + new Vector3(x * 0.1f, 0.245f, 0), 0.005f, 8);
            Box(k, Pine, new Vector3(w / 4, 0.215f + 0.09f, 0), 0.36f, 0.18f, 0.3f, 0.004f);
        }

        // ---------- Janela e decoração ----------

        /// <summary>Janela da parede da esquerda, ao pé do fundo.</summary>
        public const float WinZ0 = 0.45f, WinZ1 = 1.35f, WinY0 = 1.0f, WinY1 = 1.9f;

        /// <summary>A parede da esquerda com o vão da janela, o aro de madeira, os vidros, o parapeito e dois vasos.</summary>
        static void Window(Link k, float x, float t)
        {
            void Piece(float z0, float z1, float y0, float y1) => Box(k, Wall, new Vector3(x, (y0 + y1) / 2, (z0 + z1) / 2), t, y1 - y0, z1 - z0, 0.01f);
            Piece(-HalfD, WinZ0, 0, High);
            Piece(WinZ1, HalfD, 0, High);
            Piece(WinZ0, WinZ1, 0, WinY0);
            Piece(WinZ0, WinZ1, WinY1, High);
            float zm = (WinZ0 + WinZ1) / 2, ym = (WinY0 + WinY1) / 2, f = 0.05f;
            Box(k, Wood, new Vector3(x, WinY0 + f / 2, zm), t, f, WinZ1 - WinZ0, 0.004f);
            Box(k, Wood, new Vector3(x, WinY1 - f / 2, zm), t, f, WinZ1 - WinZ0, 0.004f);
            Box(k, Wood, new Vector3(x, ym, WinZ0 + f / 2), t, WinY1 - WinY0, f, 0.004f);
            Box(k, Wood, new Vector3(x, ym, WinZ1 - f / 2), t, WinY1 - WinY0, f, 0.004f);
            Box(k, Wood, new Vector3(x, ym, zm), 0.04f, WinY1 - WinY0 - 2 * f, 0.03f, 0.003f);
            Box(k, Wood, new Vector3(x, ym, zm), 0.04f, 0.03f, WinZ1 - WinZ0 - 2 * f, 0.003f);
            k.On("Glass", new Vector3(x, ym, zm), Z, Y, X).Plate(Mold.Rect(WinZ1 - WinZ0 - 2 * f, WinY1 - WinY0 - 2 * f, 0), -0.002f, 0.002f);
            // Parapeito por dentro e dois vasos de barro com plantas.
            Box(k, Wood, new Vector3(x + t / 2 + 0.07f, WinY0 - 0.015f, zm), 0.16f, 0.03f, WinZ1 - WinZ0 + 0.1f, 0.004f);
            Pot(k, new Vector3(x + t / 2 + 0.08f, WinY0, zm - 0.22f), 0.06f, 9, 0.22f);
            Pot(k, new Vector3(x + t / 2 + 0.08f, WinY0, zm + 0.24f), 0.05f, 7, 0.32f);
        }

        /// <summary>Vaso de barro com terra e folhas compridas a sair do meio, abertas em leque.</summary>
        static void Pot(Link k, Vector3 at, float r, int leaves, float tall)
        {
            Lathe(k, "RealClay", at, Y, 20, (0, 0), (0, r * 0.75f), (r * 1.3f, r), (r * 1.3f, r * 1.12f), (r * 1.55f, r * 1.12f), (r * 1.55f, r * 0.95f), (r * 1.35f, r * 0.9f));
            Lathe(k, "RealBitGround", at + Y * r * 1.3f, Y, 16, (0, r * 0.92f), (0.002f, 0));
            for (int i = 0; i < leaves; i++)
            {
                float a = i * 2.39996f, lean = 20 + (i % 3) * 18, len = tall * (0.6f + (i % 4) * 0.13f);
                var q = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0) * Quaternion.Euler(lean, 0, 0);
                Vector3 up = q * Y, side = q * X, face = q * Z;
                var leaf = new[] { new Vector2(-0.004f, 0), new Vector2(-0.016f, len * 0.35f), new Vector2(-0.008f, len * 0.8f), new Vector2(0, len), new Vector2(0.008f, len * 0.8f), new Vector2(0.016f, len * 0.35f), new Vector2(0.004f, 0) };
                k.On(Green, at + Y * r * 1.2f, side, up, face).Plate(leaf, -0.0008f, 0.0008f);
            }
        }

        /// <summary>Formões e alicates no painel, à direita das outras ferramentas.</summary>
        static void MoreHung(Link k, float z)
        {
            for (int i = 0; i < 5; i++)
            {
                var a = new Vector3(1.3f + i * 0.06f, 1.9f, z - 0.03f);
                float w = 0.006f + i * 0.004f;
                Lathe(k, Handle, a, -Y, 14, (0, 0), (0, 0.011f), (0.1f, 0.013f), (0.11f, 0.009f), (0.11f, 0));
                Lathe(k, Brass, a - Y * 0.11f, -Y, 12, (0, 0.009f), (0.012f, 0.007f), (0.012f, 0));
                k.On(Steel, a - Y * 0.12f, X, -Y, Z).Plate(Mold.Rect(w, 0.004f, 0.0005f), 0, 0.12f, 0.0005f);
            }
            foreach (float x in new[] { 1.75f, 1.95f })
            {
                var a = new Vector3(x, 1.85f, z - 0.01f);
                foreach (int s in Sides)
                {
                    var d = new Vector3(s * 0.035f, -0.17f, 0);
                    Bar(k, Steel, a, a + new Vector3(-s * 0.008f, 0.06f, 0), 0.008f, 0.006f, Z);
                    Lathe(k, Red, a + Vector3.down * 0.01f, d, 12, (0, 0.006f), (0.02f, 0.008f), (0.15f, 0.007f), (0.17f, 0.005f), (0.17f, 0));
                }
                Lathe(k, Steel, a, Z, 12, (-0.005f, 0), (-0.005f, 0.007f), (0.005f, 0.007f), (0.005f, 0));
            }
        }

        /// <summary>Miudezas, no espaço da garagem: prateleira com frascos, caneca com lápis e pincéis, caixa de madeira e tabuleiro na bancada, serradura e aparas no chão, papel pardo e cartão no canto da pintura.</summary>
        public static void Bits(Link k)
        {
            MoreHung(k, HalfD - 0.03f);
            // Prateleira de madeira com esquadros, na parede do fundo, ao canto.
            var sh = new Vector3(-2.85f, 1.78f, HalfD - 0.13f);
            Box(k, Wood, sh, 0.95f, 0.025f, 0.24f, 0.003f);
            foreach (int s in Sides) Box(k, Iron, sh + new Vector3(s * 0.38f, -0.08f, 0.1f), 0.02f, 0.14f, 0.02f, 0.002f);
            for (int i = 0; i < 3; i++) Lathe(k, "Glass", sh + new Vector3(-0.35f + i * 0.1f, 0.0125f, 0), Y, 16, (0, 0), (0, 0.035f), (0.11f, 0.035f), (0.12f, 0.025f), (0.12f, 0));
            for (int i = 0; i < 3; i++) Lathe(k, i == 1 ? Brass : Iron, sh + new Vector3(-0.35f + i * 0.1f, 0.0125f + 0.12f, 0), Y, 16, (0, 0.027f), (0.015f, 0.027f), (0.015f, 0));
            Box(k, Pine, sh + new Vector3(0.18f, 0.0125f + 0.07f, 0), 0.28f, 0.14f, 0.18f, 0.004f);
            Lathe(k, Chrome, sh + new Vector3(0.39f, 0.0125f, 0), Y, 20, (0, 0), (0, 0.05f), (0.12f, 0.05f), (0.125f, 0.045f), (0.125f, 0));
            // Na bancada do fundo: caneca com lápis e pincéis, caixa de madeira e tabuleiro de parafusos.
            var mug = new Vector3(-1.15f, Bench, 1.55f);
            Lathe(k, "RealClay", mug, Y, 20, (0, 0), (0, 0.038f), (0.11f, 0.04f), (0.11f, 0.034f), (0.01f, 0.032f), (0.01f, 0));
            string[] kinds = { "RealYellow", Red, Pine, Blue, "RealYellow", Handle };
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.05f;
                var b = mug + new Vector3(Mathf.Cos(a) * 0.015f, 0.01f, Mathf.Sin(a) * 0.015f);
                var d = new Vector3(Mathf.Cos(a) * 0.12f, 1, Mathf.Sin(a) * 0.12f).normalized;
                Lathe(k, kinds[i], b, d, 6, (0, 0.0035f), (0.15f + (i % 3) * 0.02f, 0.0035f), (0.16f + (i % 3) * 0.02f, 0));
                if (i % 3 == 2) k.On("RealBitDark", b + d * (0.17f + (i % 3) * 0.02f), Vector3.Cross(d, Z).normalized, d, Z).Plate(Mold.Rect(0.012f, 0.004f, 0.001f), -0.001f, 0.025f, 0.001f);
            }
            var box = new Vector3(0.75f, Bench, 1.5f);
            foreach (int s in Sides)
            {
                Box(k, Pine, box + new Vector3(s * 0.12f, 0.06f, 0), 0.012f, 0.12f, 0.16f, 0.002f);
                Box(k, Pine, box + new Vector3(0, 0.06f, s * 0.074f), 0.228f, 0.12f, 0.012f, 0.002f);
            }
            Box(k, Pine, box + Y * 0.005f, 0.24f, 0.01f, 0.16f, 0.002f);
            Rod(k, Wood, box + new Vector3(-0.12f, 0.17f, 0), box + new Vector3(0.12f, 0.17f, 0), 0.01f);
            foreach (int s in Sides) Box(k, Pine, box + new Vector3(s * 0.12f, 0.15f, 0), 0.012f, 0.06f, 0.03f, 0.002f);
            var tray = new Vector3(-1.75f, Bench, 1.55f);
            Box(k, Chrome, tray + Y * 0.002f, 0.24f, 0.004f, 0.14f, 0.004f);
            foreach (int s in Sides)
            {
                Box(k, Chrome, tray + new Vector3(s * 0.12f, 0.02f, 0), 0.003f, 0.04f, 0.14f, 0.001f);
                Box(k, Chrome, tray + new Vector3(0, 0.02f, s * 0.07f), 0.24f, 0.04f, 0.003f, 0.001f);
            }
            for (int i = 0; i < 14; i++)
            {
                var p = tray + new Vector3(-0.09f + (i * 0.37f % 1) * 0.18f, 0.012f, -0.05f + (i * 0.61f % 1) * 0.1f);
                k.On(Bolt, p, X, Z, Y).Bolt(0.01f, i * 0.4f);
            }
            // Serradura e aparas no chão, junto da caixa de corte e do torno de pedal.
            Dust(k, new Vector3(-1.6f, 0, 0.75f), 0.45f, 0.3f, 4);
            Dust(k, new Vector3(1.75f, 0, 0.75f), 0.6f, 0.35f, 9);
            Dust(k, new Vector3(2.75f, 0, 0.2f), 0.3f, 0.5f, 5);
            // Papel pardo em rolo e cartão encostado, no canto da pintura.
            Lathe(k, Card, new Vector3(-3.2f, 0, 0.72f), new Vector3(0.12f, 1, 0.05f), 18, (0, 0), (0, 0.07f), (0.9f, 0.07f), (0.9f, 0));
            var c = new Vector3(-HalfW + 0.08f, 0, 1.05f);
            k.On(Card, c + Y * 0.38f, Quaternion.Euler(0, 0, 10) * Z, Quaternion.Euler(0, 0, -6) * Y, Quaternion.Euler(0, 0, -6) * X).Plate(Mold.Rect(0.6f, 0.76f, 0.01f), -0.004f, 0.004f, 0.002f);
        }

        /// <summary>Serradura espalhada e aparas enroladas num retângulo do chão.</summary>
        static void Dust(Link k, Vector3 c, float w, float d, int curls)
        {
            for (int i = 0; i < 5; i++)
            {
                float u = (i * 0.37f) % 1 - 0.5f, v = (i * 0.61f) % 1 - 0.5f, r = 0.07f + (i % 3) * 0.04f;
                k.On(Pine, c + new Vector3(u * w, 0.0015f + i * 0.0003f, v * d), X, Z, Y).Plate(Mold.Round(4, (-r, -r * 0.6f, r * 0.5f), (r * 0.9f, -r * 0.7f, r * 0.5f), (r, r * 0.5f, r * 0.6f), (-r * 0.5f, r * 0.8f, r * 0.5f)), -0.0012f, 0.0012f, 0.001f);
            }
            for (int i = 0; i < curls; i++)
            {
                float u = (i * 0.53f) % 1 - 0.5f, v = (i * 0.29f) % 1 - 0.5f;
                Lathe(k, Pine, c + new Vector3(u * w, 0.008f, v * d), Quaternion.Euler(0, i * 47, 0) * X, 12, (0, 0.0075f), (0.03f, 0.0085f), (0.03f, 0.006f), (0, 0.0055f));
            }
        }

        /// <summary>Estante de chapa com caixas de cartão, caixas azuis e o gaveteiro de parafusos. Encostada para +X, ao comprido de Z.</summary>
        public static void Shelves(Link k)
        {
            const float w = 0.8f, d = 0.4f, h = 1.8f;
            foreach (int x in Sides) foreach (int z in Sides) Box(k, Iron, new Vector3(x * (d / 2 - 0.015f), h / 2, z * (w / 2 - 0.015f)), 0.03f, h, 0.03f, 0.002f);
            float[] levels = { 0.12f, 0.55f, 1.0f, 1.45f, 1.78f };
            foreach (float y in levels) Box(k, Steel, new Vector3(0, y, 0), d, 0.02f, w, 0.003f);
            Box(k, Card, new Vector3(0, 0.13f + 0.14f, -0.17f), 0.34f, 0.28f, 0.36f, 0.006f);
            Box(k, Card, new Vector3(0.02f, 0.13f + 0.11f, 0.2f), 0.3f, 0.22f, 0.3f, 0.006f);
            for (int i = 0; i < 3; i++) Box(k, Blue, new Vector3(0, 0.56f + 0.08f, -0.26f + i * 0.26f), 0.32f, 0.16f, 0.22f, 0.01f);
            Box(k, Card, new Vector3(0, 1.01f + 0.17f, -0.15f), 0.32f, 0.34f, 0.42f, 0.006f);
            Lathe(k, Chrome, new Vector3(0, 1.01f, 0.24f), Y, 20, (0, 0), (0, 0.08f), (0.18f, 0.08f), (0.19f, 0.075f), (0.19f, 0));
            // Gaveteiro de parafusos: caixa azul com três filas de gavetas brancas.
            var g = new Vector3(0.02f, 1.46f, -0.1f);
            Box(k, Blue, g + Y * 0.12f, 0.18f, 0.24f, 0.34f, 0.006f);
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                {
                    var p = g + new Vector3(-0.092f, 0.04f + r * 0.074f, -0.12f + c * 0.08f);
                    Box(k, White, p, 0.008f, 0.062f, 0.072f, 0.002f);
                    Box(k, White, p + new Vector3(-0.007f, 0, 0), 0.008f, 0.012f, 0.03f, 0.002f);
                }
            Box(k, Pine, new Vector3(0, 1.46f + 0.08f, 0.24f), 0.3f, 0.16f, 0.22f, 0.004f);
        }

        /// <summary>Armário preto de gavetas, com puxadores. Frente para +X.</summary>
        public static void Drawers(Link k)
        {
            const float w = 0.46f, d = 0.5f, h = 0.86f;
            Box(k, "RealBlack", new Vector3(0, 0.05f + h / 2, 0), d, h, w, 0.006f);
            foreach (int x in Sides) foreach (int z in Sides) Lathe(k, Rubber, new Vector3(x * 0.2f, 0, z * 0.18f), Y, 12, (0, 0), (0, 0.025f), (0.05f, 0.025f), (0.05f, 0));
            float y = 0.07f;
            float[] tall = { 0.1f, 0.1f, 0.14f, 0.18f, 0.24f };
            foreach (float t in tall)
            {
                Box(k, "RealBlack", new Vector3(d / 2 + 0.004f, y + t / 2, 0), 0.01f, t - 0.012f, w - 0.03f, 0.003f);
                Box(k, Chrome, new Vector3(d / 2 + 0.018f, y + t / 2, 0), 0.016f, 0.012f, 0.18f, 0.003f);
                y += t;
            }
            Box(k, Red, new Vector3(0, 0.05f + h + 0.005f, 0), d, 0.01f, w, 0.003f);
        }

        /// <summary>Banco de madeira de três pés.</summary>
        public static void Stool(Link k)
        {
            Lathe(k, Wood, new Vector3(0, 0.6f, 0), Y, 24, (0, 0), (0, 0.16f), (0.035f, 0.16f), (0.035f, 0));
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3;
                Vector3 o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Rod(k, Wood, o * 0.2f, o * 0.1f + Y * 0.6f, 0.02f, 10);
                Rod(k, Wood, o * 0.17f + Y * 0.2f, Quaternion.Euler(0, -120, 0) * o * 0.17f + Y * 0.2f, 0.012f, 8);
            }
        }

        /// <summary>Tábuas de pinho encostadas à parede, que fica em z = 0 e para -Z.</summary>
        public static void Boards(Link k)
        {
            for (int i = 0; i < 4; i++)
            {
                float lean = 6 + i * 2.5f, len = 1.8f + (i % 2) * 0.25f;
                var q = Quaternion.Euler(-lean, 0, 0);
                var a = new Vector3(i * 0.17f, 0, Mathf.Sin(lean * Mathf.Deg2Rad) * len + 0.015f);
                k.On(Pine, a + q * Y * (len / 2), X, q * Z, q * Y).Plate(Mold.Rect(0.15f, 0.022f, 0.002f), -len / 2, len / 2, 0.002f, 1);
            }
        }

        /// <summary>Um bocado de jardim à frente do portão: dois canteiros de pinho com terra e arbustos, um de cada lado da entrada.</summary>
        public static void Garden(Link k)
        {
            foreach (int s in Sides)
            {
                var c = new Vector3(s * 2.6f, 0, -HalfD - 0.75f);
                const float w = 1.5f, d = 0.6f;
                foreach (int z in Sides) Box(k, Pine, c + new Vector3(0, 0.15f, z * (d / 2 - 0.02f)), w, 0.3f, 0.04f, 0.004f);
                foreach (int x in Sides) Box(k, Pine, c + new Vector3(x * (w / 2 - 0.02f), 0.15f, 0), 0.04f, 0.3f, d - 0.08f, 0.004f);
                Box(k, "RealBitGround", c + Y * 0.135f, w - 0.08f, 0.27f, d - 0.08f, 0.01f);
                for (int i = 0; i < 6; i++)
                {
                    float u = (i + 0.5f) / 6 - 0.5f, r = 0.16f + (i * 0.37f % 1) * 0.06f;
                    var b = c + new Vector3(u * (w - 0.25f), 0.27f + r * 0.8f, ((i % 2) - 0.5f) * 0.12f);
                    Lathe(k, Green, b - Y * r, Y, 14, (0, 0), (r * 0.25f, r * 0.8f), (r * 0.7f, r), (r * 1.3f, r * 0.85f), (r * 1.75f, r * 0.4f), (r * 1.85f, 0));
                }
            }
        }

        // ---------- 1. Serrote e caixa de corte ----------

        /// <summary>Caixa de corte de pinho com os golpes a 90° e 45°, um barrote lá dentro, o serrote no golpe e dois grampos em C a prendê-la.</summary>
        public static void Saw(Link k)
        {
            const float L = 0.36f, W = 0.13f, H = 0.1f, t = 0.02f;
            Box(k, Pine, new Vector3(0, t / 2, -0.02f), L, t, W + 0.04f);
            foreach (int s in Sides)
            {
                Box(k, Pine, new Vector3(0, H / 2, s * (W / 2 - t / 2)), L, H, t);
                // Golpes: a 90° no meio, a 45° para cada lado.
                foreach (float x in new[] { 0f, -0.11f, 0.11f }) Box(k, Iron, new Vector3(x + (x == 0 ? 0 : s * 0.012f * Mathf.Sign(x)), H - 0.025f, s * (W / 2 - t / 2)), 0.0025f, 0.05f, t + 0.001f, 0);
            }
            Box(k, Pine, new Vector3(0.03f, t + 0.035f, 0), 0.42f, 0.07f, 0.07f, 0.004f);
            // Serrote: lâmina que estreita para a ponta, dentes, cabo de madeira fechado com três parafusos de latão.
            var at = new Vector3(0.02f, H + 0.03f, 0);
            var shape = new List<Vector2> { new Vector2(-0.52f, 0.015f), new Vector2(-0.52f, 0.05f), new Vector2(0.03f, 0.12f) };
            var teeth = new List<Vector2>();
            for (float x = 0.03f; x > -0.52f; x -= 0.005f) { teeth.Add(new Vector2(x, 0)); teeth.Add(new Vector2(x - 0.0025f, -0.004f)); }
            shape.AddRange(teeth);
            var blade = shape.ToArray();
            var m = Quaternion.Euler(0, 0, -12);
            k.On(Blade, at, m * X, m * Y, Z).Fan(blade, new Vector2(-0.2f, 0.04f), -0.0005f, 0.0005f);
            var grip = new[] { (0.02f, -0.005f, 0.01f), (0.16f, 0.01f, 0.02f), (0.17f, 0.15f, 0.03f), (0.1f, 0.17f, 0.02f), (0.02f, 0.14f, 0.01f) };
            Vector3 h = at + m * new Vector3(0.0f, 0, 0);
            // O cabo é um aro: quatro bocados à volta do buraco da mão.
            k.On(Handle, h, m * X, m * Y, Z).Plate(Mold.Round(4, (0.02f, -0.005f, 0.01f), (0.17f, 0.01f, 0.02f), (0.17f, 0.04f, 0.01f), (0.02f, 0.035f, 0.005f)), -0.011f, 0.011f, 0.003f);
            k.On(Handle, h, m * X, m * Y, Z).Plate(Mold.Round(4, (0.13f, 0.01f, 0.01f), (0.175f, 0.02f, 0.02f), (0.18f, 0.15f, 0.03f), (0.14f, 0.15f, 0.01f)), -0.011f, 0.011f, 0.003f);
            k.On(Handle, h, m * X, m * Y, Z).Plate(Mold.Round(4, (0.01f, 0.11f, 0.01f), (0.17f, 0.12f, 0.01f), (0.15f, 0.17f, 0.03f), (0.03f, 0.15f, 0.03f)), -0.011f, 0.011f, 0.003f);
            k.On(Handle, h, m * X, m * Y, Z).Plate(Mold.Round(4, (0.0f, 0.0f, 0.005f), (0.05f, 0.0f, 0.01f), (0.05f, 0.14f, 0.01f), (0.0f, 0.13f, 0.005f)), -0.011f, 0.011f, 0.003f);
            foreach (var p in new[] { new Vector2(0.025f, 0.03f), new Vector2(0.025f, 0.09f), new Vector2(0.07f, 0.06f) })
                foreach (int s in Sides) k.On(Brass, h + m * new Vector3(p.x, p.y, 0), m * X, m * Y, Z * s).Turn(14, (0.011f, 0.007f), (0.013f, 0.006f), (0.0135f, 0));
            _ = grip;
            // Dois grampos em C a prender a caixa ao tampo, por cima da borda da frente.
            foreach (int s in Sides) CClamp(k, new Vector3(s * 0.13f, t, -W / 2 - 0.022f), t + 0.06f);
        }

        /// <summary>Grampo em C azul: a maxila de cima pousada em c, a de baixo grip mais abaixo, o arco por fora (-Z) e o fuso com a manivela por baixo.</summary>
        static void CClamp(Link k, Vector3 c, float grip)
        {
            Box(k, Blue, c + new Vector3(0, 0.012f, -0.012f), 0.025f, 0.024f, 0.05f, 0.005f);
            Box(k, Blue, c + new Vector3(0, (-grip - 0.018f) / 2, -0.048f), 0.025f, grip + 0.066f, 0.022f, 0.005f);
            Box(k, Blue, c + new Vector3(0, -grip - 0.03f, -0.012f), 0.025f, 0.024f, 0.05f, 0.005f);
            Rod(k, Steel, c + new Vector3(0, -grip - 0.1f, 0), c + new Vector3(0, -grip - 0.006f, 0), 0.006f);
            Rod(k, Steel, c + new Vector3(-0.045f, -grip - 0.095f, 0), c + new Vector3(0.045f, -grip - 0.095f, 0), 0.004f);
            Lathe(k, Steel, c + new Vector3(0, -grip - 0.006f, 0), Y, 14, (0, 0), (0, 0.012f), (0.006f, 0.012f), (0.006f, 0));
        }

        // ---------- 2. Berbequim de coluna de manivela ----------

        /// <summary>Base de ferro com rasgos, coluna, cabeça com a bucha e a broca, volante grande de lado com punho, alavanca de descer com bola, e um torno de máquina com uma peça.</summary>
        public static void Drill(Link k)
        {
            Box(k, Green, new Vector3(0, 0.02f, 0), 0.3f, 0.04f, 0.24f, 0.01f);
            Box(k, Green, new Vector3(0, 0.05f, 0.06f), 0.18f, 0.03f, 0.1f, 0.01f);
            foreach (int s in Sides)
            {
                Box(k, Iron, new Vector3(s * 0.06f, 0.0405f, -0.03f), 0.012f, 0.001f, 0.12f, 0);
                k.On(Bolt, new Vector3(s * 0.13f, 0.04f, 0.09f), X, Z, Y).Bolt(0.012f, s);
            }
            Lathe(k, Green, new Vector3(0, 0.06f, 0.08f), Y, 24, (0, 0.05f), (0.03f, 0.03f), (0.48f, 0.028f), (0.48f, 0));
            // Cabeça: caixa fundida à volta da coluna, com o veio e a bucha à frente.
            var head = new Vector3(0, 0.46f, 0.03f);
            Box(k, Green, head, 0.1f, 0.16f, 0.14f, 0.025f);
            Lathe(k, Green, head + new Vector3(0, -0.08f, -0.03f), -Y, 24, (0, 0.035f), (0.04f, 0.03f), (0.04f, 0));
            Lathe(k, Steel, head + new Vector3(0, -0.12f, -0.03f), -Y, 20, (0, 0.012f), (0.04f, 0.012f), (0.045f, 0.02f), (0.09f, 0.017f), (0.1f, 0.006f), (0.1f, 0));
            Lathe(k, "RealBitDark", head + new Vector3(0, -0.22f, -0.03f), -Y, 10, (0, 0.003f), (0.05f, 0.003f), (0.056f, 0));
            Lathe(k, Green, head + new Vector3(0, 0.08f, -0.03f), Y, 20, (0, 0.03f), (0.06f, 0.028f), (0.07f, 0.02f), (0.07f, 0));
            // Volante de lado com o punho de madeira.
            var w = head + new Vector3(0.12f, 0.02f, 0);
            Lathe(k, Steel, head + new Vector3(0.05f, 0.02f, 0), X, 12, (0, 0.012f), (0.08f, 0.012f), (0.08f, 0));
            Wheel(k, Iron, Iron, w, X, 0.13f, 0.02f, 0.016f, 4, 0.03f);
            var grip = w + new Vector3(0.012f, -0.1f, -0.05f);
            Lathe(k, Handle, grip, X, 14, (0, 0.008f), (0.02f, 0.014f), (0.08f, 0.014f), (0.09f, 0.008f), (0.09f, 0));
            // Alavanca de descer, do outro lado, com a bola.
            var lever = head + new Vector3(-0.06f, -0.02f, 0);
            Lathe(k, Green, lever, -X, 16, (0, 0.022f), (0.025f, 0.022f), (0.025f, 0));
            Rod(k, Steel, lever - X * 0.02f, lever + new Vector3(-0.05f, 0.14f, -0.06f), 0.006f);
            Lathe(k, Iron, lever + new Vector3(-0.05f, 0.14f, -0.06f), Y, 16, (-0.02f, 0), (-0.018f, 0.01f), (0, 0.02f), (0.018f, 0.01f), (0.02f, 0));
            // Torno de máquina na base, com um bocado de pinho.
            var v = new Vector3(0, 0.04f, -0.03f);
            Box(k, Iron, v + Y * 0.01f, 0.16f, 0.02f, 0.11f, 0.004f);
            foreach (int s in Sides) Box(k, Iron, v + new Vector3(s * 0.05f, 0.04f, 0), 0.025f, 0.04f, 0.1f, 0.003f);
            Box(k, Pine, v + new Vector3(0, 0.05f, 0), 0.075f, 0.04f, 0.06f, 0.003f);
            Rod(k, Steel, v + new Vector3(-0.065f, 0.035f, 0), v + new Vector3(-0.13f, 0.035f, 0), 0.005f);
            Rod(k, Steel, v + new Vector3(-0.13f, 0.035f, -0.04f), v + new Vector3(-0.13f, 0.035f, 0.04f), 0.004f);
        }

        // ---------- 3. Torno de pedal ----------

        /// <summary>Torno de madeira ao comprido de Z: dois cavaletes, a cama, cabeçote com polia, contraponto, apoio da ferramenta, volante grande em baixo, pedal e a correia.</summary>
        public static void Treadle(Link k)
        {
            const float L = 1.4f, top = 0.86f;
            foreach (int s in Sides)
            {
                // Cavaletes: duas pernas abertas, travessa e pé no chão.
                float z = s * (L / 2 - 0.15f);
                foreach (int x in Sides)
                    Bar(k, Wood, new Vector3(x * 0.25f, 0, z), new Vector3(x * 0.08f, top - 0.08f, z), 0.07f, 0.07f, Z);
                Box(k, Wood, new Vector3(0, 0.35f, z), 0.4f, 0.06f, 0.05f, 0.004f);
                Box(k, Wood, new Vector3(0, top - 0.05f, z), 0.3f, 0.07f, 0.08f, 0.004f);
                foreach (int x in Sides) Box(k, Bolt, new Vector3(x * 0.1f, top - 0.05f, z - 0.042f), 0.012f, 0.012f, 0.004f, 0.002f);
            }
            // Cama: duas vigas com uma folga no meio.
            foreach (int x in Sides) Box(k, Wood, new Vector3(x * 0.05f, top + 0.04f, 0), 0.06f, 0.08f, L, 0.005f);
            Bar(k, Wood, new Vector3(0, 0.15f, -L / 2 + 0.15f), new Vector3(0, 0.15f, L / 2 - 0.15f), 0.05f, 0.05f, Y);
            // Cabeçote e contraponto.
            var hz = -L / 2 + 0.2f;
            Box(k, Wood, new Vector3(0, top + 0.17f, hz), 0.1f, 0.18f, 0.12f, 0.006f);
            Box(k, Wood, new Vector3(0, top + 0.17f, L / 2 - 0.22f), 0.1f, 0.18f, 0.12f, 0.006f);
            float axis = top + 0.2f;
            Lathe(k, Wood, new Vector3(0, axis, hz - 0.14f), Z, 24, (0, 0), (0, 0.075f), (0.025f, 0.075f), (0.028f, 0.06f), (0.035f, 0.06f), (0.038f, 0.075f), (0.06f, 0.075f), (0.06f, 0));
            Rod(k, Steel, new Vector3(0, axis, hz - 0.08f), new Vector3(0, axis, hz + 0.12f), 0.01f);
            Rod(k, Steel, new Vector3(0, axis, L / 2 - 0.34f), new Vector3(0, axis, L / 2 - 0.12f), 0.01f);
            Lathe(k, Steel, new Vector3(0, axis, L / 2 - 0.12f), Z, 12, (0, 0.03f), (0.02f, 0.03f), (0.02f, 0));
            Rod(k, Steel, new Vector3(0, axis, L / 2 - 0.1f), new Vector3(0.07f, axis, L / 2 - 0.1f), 0.005f);
            // A peça a tornear: um fuso de pinho com contas.
            Lathe(k, Pine, new Vector3(0, axis, hz + 0.12f), Z, 24, (0, 0), (0, 0.025f), (0.06f, 0.025f), (0.08f, 0.032f), (0.1f, 0.022f), (0.18f, 0.03f), (0.3f, 0.034f),
                (0.36f, 0.024f), (0.4f, 0.03f), (0.44f, 0.022f), (0.52f, 0.025f), (0.52f, 0));
            // Apoio da ferramenta e o formão de tornear pousado.
            var rest = new Vector3(0.09f, top + 0.08f, -0.05f);
            Box(k, Wood, rest, 0.06f, 0.08f, 0.06f, 0.004f);
            Box(k, Iron, rest + new Vector3(-0.02f, 0.09f, 0), 0.012f, 0.1f, 0.012f, 0.002f);
            Box(k, Iron, rest + new Vector3(-0.03f, 0.145f, 0), 0.02f, 0.012f, 0.2f, 0.002f);
            Rod(k, Steel, rest + new Vector3(-0.02f, 0.155f, 0.02f), rest + new Vector3(0.18f, 0.17f, 0.06f), 0.005f);
            Lathe(k, Handle, rest + new Vector3(0.18f, 0.17f, 0.06f), new Vector3(1, 0.08f, 0.2f), 14, (0, 0.012f), (0.02f, 0.016f), (0.16f, 0.015f), (0.17f, 0));
            // Volante grande em baixo, no eixo de manivela, e a correia de couro até à polia.
            var fly = new Vector3(-0.21f, 0.36f, hz - 0.11f);
            Wheel(k, Wood, Wood, fly, X, 0.3f, 0.05f, 0.05f, 6, 0.05f);
            Rod(k, Steel, fly - X * 0.05f, fly + X * 0.24f, 0.012f);
            var crank = new Vector3(0.12f, 0.36f, hz - 0.11f);
            Bar(k, Iron, crank, crank + new Vector3(0, -0.08f, 0), 0.02f, 0.01f, Z);
            foreach (int s in Sides)
            {
                Vector3 a = new Vector3(-0.21f, 0.36f + s * 0.29f, hz - 0.11f), b = new Vector3(0, axis + s * 0.05f, hz - 0.11f);
                Bar(k, Handle, a, b, 0.003f, 0.025f, X);
            }
            // Pedal: tábua deitada presa à frente, com a biela até à manivela.
            Bar(k, Wood, new Vector3(0.0f, 0.06f, L / 2 - 0.05f), new Vector3(0.05f, 0.12f, hz - 0.05f), 0.2f, 0.025f, Y);
            Rod(k, Steel, new Vector3(0.12f, 0.28f, hz - 0.11f), new Vector3(0.06f, 0.12f, hz + 0.05f), 0.008f);
        }

        // ---------- 4. Prensa de alavanca ----------

        /// <summary>Prensa de cremalheira verde: base, corpo em arco, a cremalheira de dentes, a caixa do pinhão e a alavanca com a bola.</summary>
        public static void Press(Link k)
        {
            Box(k, Green, new Vector3(0, 0.025f, 0), 0.22f, 0.05f, 0.28f, 0.01f);
            foreach (int x in Sides) foreach (int z in Sides) k.On(Bolt, new Vector3(x * 0.09f, 0.05f, z * 0.115f), X, Z, Y).Bolt(0.014f, x + z);
            Box(k, Steel, new Vector3(0, 0.055f, -0.05f), 0.1f, 0.012f, 0.1f, 0.004f);
            // Corpo em arco por trás, até à cabeça.
            k.On(Green, new Vector3(0, 0, 0.06f), Z, Y, X).Plate(Mold.Round(5, (-0.03f, 0.05f, 0.005f), (0.08f, 0.05f, 0.01f), (0.08f, 0.38f, 0.04f), (-0.12f, 0.4f, 0.03f),
                (-0.12f, 0.3f, 0.01f), (-0.03f, 0.27f, 0.06f)), -0.04f, 0.04f, 0.006f, 1);
            var head = new Vector3(0, 0.34f, -0.05f);
            Box(k, Green, head, 0.1f, 0.12f, 0.09f, 0.012f);
            // Cremalheira: barra quadrada com dentes, a descer até ao batente.
            Box(k, Steel, head + new Vector3(0, -0.12f, 0), 0.028f, 0.26f, 0.028f, 0.002f);
            for (int i = 0; i < 22; i++) Box(k, Steel, head + new Vector3(0, -0.02f + 0.24f - i * 0.012f - 0.12f + 0.1f, 0.016f), 0.024f, 0.005f, 0.006f, 0.001f);
            Box(k, Steel, head + new Vector3(0, 0.09f, 0), 0.028f, 0.06f, 0.028f, 0.002f);
            Box(k, Steel, head + new Vector3(0, -0.255f, 0), 0.04f, 0.02f, 0.04f, 0.003f);
            // Pinhão de lado e a alavanca com a bola preta.
            var p = head + new Vector3(0.05f, -0.01f, 0.01f);
            Lathe(k, Green, p, X, 24, (0, 0.04f), (0.03f, 0.04f), (0.035f, 0.03f), (0.035f, 0));
            Rod(k, Steel, p + X * 0.03f, p + new Vector3(0.06f, 0.0f, 0), 0.012f);
            Rod(k, Steel, p + new Vector3(0.055f, 0, 0), p + new Vector3(0.06f, 0.16f, -0.24f), 0.008f);
            Lathe(k, Black, p + new Vector3(0.06f, 0.16f, -0.24f), Y, 18, (-0.026f, 0), (-0.022f, 0.016f), (0, 0.026f), (0.022f, 0.016f), (0.026f, 0));
        }

        // ---------- 5. Plaina, formão e maço ----------

        /// <summary>Plaina de ferro com punho e bola de madeira, formão de cabo de madeira, maço redondo, aparas, e um torno de bancada a segurar uma tábua com um rebaixo.</summary>
        public static void Plane(Link k)
        {
            var at = new Vector3(-0.2f, 0, 0.05f);
            var r = Quaternion.Euler(0, -25, 0);
            Vector3 px = r * X, pz = r * Z;
            // Plaina ao comprido de pz.
            k.On(Iron, at, px, Y, pz).Plate(Mold.Rect(0.06f, 0.006f, 0.001f), -0.12f, 0.12f, 0.001f);
            foreach (int s in Sides) k.On(Iron, at + px * s * 0.028f, pz, Y, px).Plate(Mold.Round(3, (-0.12f, 0, 0.002f), (0.12f, 0, 0.002f), (0.1f, 0.05f, 0.02f), (-0.1f, 0.05f, 0.02f)), -0.002f, 0.002f, 0.001f);
            k.On(Iron, at + Y * 0.03f, px, Vector3.Cross(pz, px), pz).Plate(Mold.Rect(0.05f, 0.05f, 0.002f), -0.02f, 0.02f, 0.001f);
            k.On(Steel, at + Y * 0.05f + pz * -0.01f, px, Quaternion.AngleAxis(-45, px) * Y, Quaternion.AngleAxis(-45, px) * pz).Plate(Mold.Rect(0.048f, 0.003f, 0.0005f), -0.06f, 0.06f, 0.0005f);
            Lathe(k, Brass, at + Y * 0.08f + pz * -0.01f, px, 16, (-0.012f, 0), (-0.012f, 0.012f), (0.012f, 0.012f), (0.012f, 0));
            k.On(Handle, at + pz * -0.08f + Y * 0.006f, pz, Y, px).Plate(Mold.Round(4, (-0.03f, 0, 0.005f), (0.03f, 0, 0.005f), (0.01f, 0.1f, 0.02f), (-0.035f, 0.11f, 0.015f), (-0.04f, 0.05f, 0.01f)), -0.012f, 0.012f, 0.004f);
            Lathe(k, Handle, at + pz * 0.09f + Y * 0.006f, Y, 16, (0, 0.012f), (0.01f, 0.022f), (0.03f, 0.024f), (0.05f, 0.016f), (0.055f, 0));
            // Formão.
            var c = new Vector3(-0.2f, 0.012f, -0.15f);
            var cd = Quaternion.Euler(0, 70, 0) * Z;
            k.On(Steel, c, Vector3.Cross(Y, cd), Y, cd).Plate(Mold.Rect(0.022f, 0.004f, 0.0005f), 0, 0.13f, 0.0005f);
            Lathe(k, Brass, c + cd * 0.13f, cd, 14, (0, 0.006f), (0.012f, 0.01f), (0.02f, 0.012f), (0.02f, 0));
            Lathe(k, Handle, c + cd * 0.15f, cd, 14, (0, 0.012f), (0.02f, 0.014f), (0.11f, 0.016f), (0.12f, 0.01f), (0.12f, 0));
            // Maço: cabeça redonda de madeira e cabo.
            var m = new Vector3(0.04f, 0.045f, 0.2f);
            Lathe(k, Wood, m - X * 0.065f, X, 20, (0, 0.035f), (0.005f, 0.045f), (0.125f, 0.045f), (0.13f, 0.035f), (0.13f, 0));
            Lathe(k, Handle, m + new Vector3(0, -0.02f, 0.02f), new Vector3(0.1f, -0.15f, 1), 14, (0, 0.012f), (0.25f, 0.014f), (0.26f, 0));
            // Aparas enroladas.
            for (int i = 0; i < 9; i++)
            {
                var a = new Vector3(-0.32f + (i % 3) * 0.05f + i * 0.01f, 0.008f, -0.03f + (i / 3) * 0.05f);
                Lathe(k, Pine, a, Quaternion.Euler(0, i * 37, 0) * X, 12, (0, 0.0075f), (0.03f, 0.0085f), (0.03f, 0.006f), (0, 0.0055f));
            }
        }

        /// <summary>Torno de bancada de ferro, aparafusado na borda da frente, e a tábua de pinho com um rebaixo a todo o comprido. Fica virado para -Z.</summary>
        public static void Vise(Link k)
        {
            Box(k, Iron, new Vector3(0, 0.015f, 0.08f), 0.18f, 0.03f, 0.16f, 0.008f);
            foreach (int s in Sides) k.On(Bolt, new Vector3(s * 0.07f, 0.03f, 0.12f), X, Z, Y).Bolt(0.014f, s);
            Box(k, Iron, new Vector3(0, 0.07f, 0.02f), 0.16f, 0.09f, 0.05f, 0.008f);
            Box(k, Iron, new Vector3(0, 0.05f, -0.1f), 0.16f, 0.13f, 0.05f, 0.008f);
            Box(k, Iron, new Vector3(0, 0.01f, -0.04f), 0.06f, 0.04f, 0.16f, 0.006f);
            foreach (float z in new[] { 0.0f, -0.075f }) Box(k, Steel, new Vector3(0, 0.1f, z - 0.004f + (z < 0 ? -0.0f : 0)), 0.15f, 0.03f, 0.006f, 0.001f);
            Rod(k, Steel, new Vector3(0, 0.03f, -0.12f), new Vector3(0, 0.03f, -0.2f), 0.01f);
            Rod(k, Steel, new Vector3(-0.1f, 0.03f, -0.2f), new Vector3(0.1f, 0.03f, -0.2f), 0.006f);
            foreach (int s in Sides) Lathe(k, Steel, new Vector3(s * 0.1f, 0.03f, -0.2f), X * s, 12, (0, 0.01f), (0.01f, 0.01f), (0.01f, 0));
            // Tábua entre as maxilas, com o rebaixo por cima.
            var b = new Vector3(0.2f, 0.12f, -0.0375f);
            Box(k, Pine, b + new Vector3(0, 0, -0.015f), 0.6f, 0.07f, 0.04f, 0.003f);
            Box(k, Pine, b + new Vector3(0, -0.012f, 0.012f), 0.6f, 0.046f, 0.016f, 0.003f);
        }

        // ---------- 6. Martelo, cola, pregos e grampos ----------

        /// <summary>Duas peças de pinho coladas, apertadas por dois grampos de barra com cabo vermelho; o martelo de orelhas, a caixa de pregos e o frasco de cola.</summary>
        public static void Glue(Link k)
        {
            var b = new Vector3(0, 0, 0.1f);
            Box(k, Pine, b + Y * 0.035f, 0.42f, 0.07f, 0.1f, 0.003f);
            Box(k, Pine, b + Y * 0.105f, 0.42f, 0.07f, 0.1f, 0.003f);
            Box(k, White, b + Y * 0.0705f, 0.418f, 0.0012f, 0.102f, 0);
            foreach (int s in Sides)
            {
                var g = b + X * s * 0.14f;
                Box(k, Steel, g + new Vector3(0, 0.12f, 0.065f), 0.025f, 0.3f, 0.008f, 0.001f);
                Box(k, Iron, g + new Vector3(0, 0.27f, 0.035f), 0.03f, 0.03f, 0.075f, 0.004f);
                Box(k, Iron, g + new Vector3(0, -0.005f + 0.012f, 0.035f), 0.03f, 0.024f, 0.075f, 0.004f);
                Rod(k, Steel, g + new Vector3(0, 0.27f, 0.0f), g + new Vector3(0, 0.15f, 0.0f), 0.005f);
                Lathe(k, Steel, g + new Vector3(0, 0.15f, 0), -Y, 12, (0, 0.012f), (0.008f, 0.012f), (0.008f, 0));
                Lathe(k, Red, g + new Vector3(0, 0.29f, 0), Y, 14, (0, 0.011f), (0.01f, 0.014f), (0.09f, 0.013f), (0.1f, 0.009f), (0.1f, 0));
            }
            // Martelo de orelhas deitado.
            var h = new Vector3(-0.3f, 0.017f, -0.12f);
            var d = Quaternion.Euler(0, 30, 0) * X;
            var side = Vector3.Cross(Y, d);
            Lathe(k, Black, h, d, 14, (0, 0.012f), (0.01f, 0.017f), (0.12f, 0.016f), (0.13f, 0.012f), (0.13f, 0));
            Lathe(k, Steel, h - d * 0.05f, d, 12, (0, 0.011f), (0.05f, 0.012f), (0.05f, 0));
            var top = h + d * 0.135f;
            k.On(Steel, top, d, Y, side).Plate(new[] { new Vector2(-0.016f, -0.07f), new Vector2(-0.016f, 0.05f), new Vector2(-0.01f, 0.06f), new Vector2(0, 0.06f), new Vector2(0.016f, 0.04f),
                new Vector2(0.03f, -0.05f), new Vector2(0.02f, -0.1f), new Vector2(0.012f, -0.05f), new Vector2(0.0f, -0.02f) }, -0.012f, 0.012f, 0.002f);
            Lathe(k, Steel, top + side * 0.06f, side, 14, (0, 0.014f), (0.012f, 0.014f), (0.014f, 0.012f), (0.014f, 0));
            // Caixa de pregos.
            var n = new Vector3(-0.08f, 0, -0.12f);
            Box(k, Chrome, n + Y * 0.003f, 0.13f, 0.006f, 0.1f, 0.006f);
            foreach (int s in Sides)
            {
                Box(k, Chrome, n + new Vector3(s * 0.063f, 0.025f, 0), 0.004f, 0.05f, 0.1f, 0.001f);
                Box(k, Chrome, n + new Vector3(0, 0.025f, s * 0.048f), 0.13f, 0.05f, 0.004f, 0.001f);
            }
            for (int i = 0; i < 26; i++)
            {
                float a = i * 2.4f, u = (i * 0.37f) % 1, w = (i * 0.61f) % 1;
                var p = n + new Vector3(-0.05f + u * 0.1f, 0.012f + (i % 3) * 0.005f, -0.035f + w * 0.07f);
                var dir = new Vector3(Mathf.Cos(a), 0.12f, Mathf.Sin(a)).normalized;
                Rod(k, Steel, p, p + dir * 0.06f, 0.0012f, 6);
                Lathe(k, Steel, p + dir * 0.06f, dir, 8, (0, 0.003f), (0.001f, 0.003f), (0.001f, 0));
            }
            // Frasco de cola branca.
            var c = new Vector3(0.32f, 0, -0.1f);
            Lathe(k, White, c, Y, 20, (0, 0), (0, 0.028f), (0.13f, 0.028f), (0.15f, 0.02f), (0.16f, 0.012f), (0.17f, 0.011f), (0.2f, 0.004f), (0.22f, 0.002f), (0.22f, 0));
        }

        // ---------- 7. Pincel, lata e spray ----------

        /// <summary>Mesa baixa com papel por baixo e cartão atrás; uma bola de pinho meia pintada de vermelho num suporte, a lata aberta com o pincel por cima e a lata de spray.</summary>
        public static void Paint(Link k)
        {
            const float top = 0.8f;
            Box(k, Wood, new Vector3(0, top - 0.02f, 0), 0.6f, 0.04f, 0.9f, 0.004f);
            foreach (int x in Sides) foreach (int z in Sides) Box(k, Wood, new Vector3(x * 0.25f, (top - 0.04f) / 2, z * 0.38f), 0.05f, top - 0.04f, 0.05f, 0.003f);
            Box(k, Wood, new Vector3(0, 0.15f, 0), 0.5f, 0.02f, 0.8f, 0.003f);
            k.On(Card, new Vector3(0, top + 0.0008f, 0), X, Z, Y).Plate(Mold.Rect(0.5f, 0.7f, 0.01f), 0, 0.0006f);
            for (int i = 0; i < 9; i++) k.On(Red, new Vector3(-0.15f + (i * 0.13f) % 0.3f, top + 0.0016f, -0.25f + i * 0.06f), X, Z, Y).Turn(10, (0, 0.006f + (i % 3) * 0.004f), (0.0004f, 0.006f + (i % 3) * 0.004f), (0.0004f, 0));
            k.On(Card, new Vector3(0.27f, top + 0.3f, 0), Z, Y, X).Plate(Mold.Rect(0.8f, 0.6f, 0.005f), -0.004f, 0.004f, 0.001f);
            // Suporte de pinho e a bola meia pintada.
            var s = new Vector3(-0.05f, top, -0.2f);
            Lathe(k, Pine, s, Y, 24, (0, 0.07f), (0.02f, 0.07f), (0.025f, 0.02f), (0.09f, 0.02f), (0.095f, 0.065f), (0.11f, 0.065f), (0.11f, 0));
            var ball = s + Y * 0.19f;
            var half = new List<(float, float)>();
            for (int i = 0; i <= 10; i++) { float a = i / 10f * Mathf.PI / 2; half.Add((-0.08f * Mathf.Cos(a), 0.08f * Mathf.Sin(a))); }
            Lathe(k, Red, ball, -Z, 28, half.ToArray());
            Lathe(k, Pine, ball, Z, 28, half.ToArray());
            // Lata aberta com tinta vermelha e pingos, pincel por cima.
            var can = new Vector3(0.0f, top, 0.1f);
            Lathe(k, Chrome, can, Y, 28, (0, 0), (0, 0.055f), (0.003f, 0.056f), (0.11f, 0.056f), (0.114f, 0.058f), (0.118f, 0.058f), (0.118f, 0.052f), (0.11f, 0.052f));
            Lathe(k, Red, can + Y * 0.1f, Y, 28, (0, 0.052f), (0.004f, 0.052f), (0.004f, 0));
            for (int i = 0; i < 5; i++)
            {
                float a = 1.2f + i * 0.4f;
                var p = can + new Vector3(Mathf.Cos(a) * 0.0565f, 0.07f - i * 0.01f, Mathf.Sin(a) * 0.0565f);
                Box(k, Red, p, 0.008f, 0.05f + i * 0.008f, 0.0015f, 0.0006f);
            }
            var b = can + new Vector3(-0.05f, 0.125f, 0);
            var bd = new Vector3(1, 0.15f, 0.15f).normalized;
            Lathe(k, Pine, b + bd * 0.04f, bd, 14, (0, 0.009f), (0.02f, 0.01f), (0.14f, 0.008f), (0.15f, 0.01f), (0.16f, 0.006f), (0.16f, 0));
            k.On(Chrome, b, Vector3.Cross(Y, bd).normalized, Y, bd).Plate(Mold.Rect(0.05f, 0.014f, 0.004f), 0, 0.04f, 0.002f);
            k.On(Handle, b, Vector3.Cross(Y, bd).normalized, Y, bd).Plate(Mold.Rect(0.048f, 0.012f, 0.003f), -0.035f, 0, 0.002f);
            k.On(Red, b, Vector3.Cross(Y, bd).normalized, Y, bd).Plate(Mold.Rect(0.049f, 0.013f, 0.003f), -0.05f, -0.025f, 0.002f);
            // Lata de spray com tampa.
            var sp = new Vector3(0.12f, top, 0.3f);
            Lathe(k, Chrome, sp, Y, 24, (0, 0), (0, 0.03f), (0.004f, 0.033f), (0.17f, 0.033f), (0.18f, 0.03f), (0.195f, 0.015f), (0.2f, 0));
            Lathe(k, White, sp + Y * 0.19f, Y, 14, (0, 0.012f), (0.02f, 0.012f), (0.024f, 0.006f), (0.024f, 0));
            Box(k, Red, sp + Y * 0.1f + Z * -0.033f, 0.04f, 0.09f, 0.002f, 0.001f);
        }

        // ---------- 8. Carrinho de mão ----------

        /// <summary>Carrinho de duas rodas de tubo verde, com a pá no chão, pegas pretas e três caixas de pinho em cima. Encostado para +Z.</summary>
        public static void Truck(Link k)
        {
            const float lean = 12;
            var tilt = Quaternion.Euler(-lean, 0, 0);
            Vector3 up = tilt * Y, back = tilt * Z;
            // Pá no chão e o quadro.
            Box(k, Green, new Vector3(0, 0.006f, -0.1f), 0.36f, 0.012f, 0.2f, 0.004f);
            foreach (int s in Sides)
            {
                var a = new Vector3(s * 0.17f, 0.012f, 0.0f);
                Rod(k, Green, a, a + up * 1.15f, 0.013f, 12);
                Rod(k, Green, a + up * 1.15f, a + up * 1.22f + back * 0.06f + X * s * -0.02f, 0.013f, 12);
                Lathe(k, Black, a + up * 1.22f + back * 0.06f + X * s * -0.02f, up + back * 0.6f, 14, (0, 0.016f), (0.12f, 0.016f), (0.125f, 0.01f), (0.125f, 0));
                // Roda de borracha com jante.
                var w = new Vector3(s * 0.25f, 0.13f, 0.12f);
                Lathe(k, Rubber, w - X * s * 0.035f, X * s, 30, (0, 0.085f), (0.006f, 0.12f), (0.064f, 0.12f), (0.07f, 0.085f));
                Lathe(k, Chrome, w - X * s * 0.03f, X * s, 20, (0, 0.06f), (0.005f, 0.085f), (0.055f, 0.085f), (0.06f, 0.05f), (0.06f, 0));
                Rod(k, Green, new Vector3(s * 0.17f, 0.13f, 0.12f), w, 0.01f);
                Rod(k, Green, a + up * 0.15f, new Vector3(s * 0.17f, 0.13f, 0.12f), 0.01f, 10);
            }
            Rod(k, Steel, new Vector3(-0.3f, 0.13f, 0.12f), new Vector3(0.3f, 0.13f, 0.12f), 0.01f);
            foreach (float h in new[] { 0.35f, 0.7f, 1.0f }) Rod(k, Green, new Vector3(-0.17f, 0.012f, 0) + up * h, new Vector3(0.17f, 0.012f, 0) + up * h, 0.01f, 10);
            Rod(k, Green, new Vector3(-0.15f, 0.012f, 0) + up * 1.19f, new Vector3(0.15f, 0.012f, 0) + up * 1.19f, 0.011f, 10);
            // Três caixas de pinho, encostadas ao quadro.
            for (int i = 0; i < 3; i++)
            {
                var c = new Vector3(0, 0.012f, -0.115f) + up * (0.1f + i * 0.195f);
                k.On(Pine, c, X, back, up).Plate(Mold.Rect(0.24f, 0.2f, 0.006f), -0.096f, 0.096f, 0.003f, 1);
            }
        }
    }
}
