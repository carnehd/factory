using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// O modelo do lixo: um triturador baixo, com a boca aberta à altura dos tapetes e dois veios de dentes que puxam a peça
    /// para baixo. Cabe numa célula e recebe dos quatro lados, por isso nada passa acima do rebordo.
    /// </summary>
    public static class RealBin
    {
        const string Green = "RealPaintGreen", Yellow = RealPlumbing.Yellow, Dark = RealPlumbing.Dark, Steel = RealPlumbing.Metal, Galva = RealPlumbing.Galva, Bolt = RealPlumbing.Bolt, White = "RealPaintWhite";
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };

        /// <summary>Meia largura e meia profundidade do corpo, altura a que a boca começa a abrir, e o rebordo.</summary>
        const float W = 0.36f, D = 0.43f, Neck = 0.27f, Rim = 0.415f, Edge = 0.462f;
        /// <summary>Onde os dois veios estão, e o raio dos dentes.</summary>
        const float Shaft = 0.168f, High = 0.2f, Tooth = 0.178f;
        /// <summary>Altura a que os dentes apanham a peça.</summary>
        public const float Bite = 0.3f;

        /// <summary>Monta o lixo e devolve os dois veios, que rodam à volta de Z.</summary>
        public static Transform[] Make(Transform root)
        {
            var g = new Part.Group();
            // O balde pintado fica virado para a câmara, e o motor para trás.
            Part.Get("Lixo", Body).Show(root, g).localRotation = Quaternion.Euler(0, 180, 0);
            var left = Part.Get("Lixo, veio", k => Teeth(k, 0)).Show(root, g);
            var right = Part.Get("Lixo, veio do outro lado", k => Teeth(k, 1)).Show(root, g);
            left.localPosition = new Vector3(-Shaft, High, 0);
            right.localPosition = new Vector3(Shaft, High, 0);
            g.Close(root.gameObject);
            return new[] { left, right };
        }

        static void Body(Link k)
        {
            // Pés e fundo.
            foreach (int a in Sides) foreach (int b in Sides)
            {
                k.On(Dark, new Vector3(a * (W - 0.05f), 0, b * (D - 0.05f)), X, Z, Y).Plate(Mold.Rect(0.09f, 0.09f, 0.012f), 0, 0.012f, 0.002f, 1);
            }
            k.On(Dark, Y * 0.012f, X, Z, Y).Plate(Mold.Rect(W * 2, D * 2, 0.01f), 0, 0.006f, 0.001f);
            for (int s = 0; s < 4; s++)
            {
                // Um lado de cada vez: n para fora, u ao longo dele.
                Vector3 n = s switch { 0 => X, 1 => -X, 2 => Z, _ => -Z }, u = Vector3.Cross(Y, n);
                float far = s < 2 ? W : D, half = s < 2 ? D : W;
                // Chapa do corpo, com um reforço em baixo e outro onde a boca começa a abrir.
                k.On(Green, n * (far - 0.008f) + Y * ((Neck + 0.018f) / 2), u, Y, n).Plate(Mold.Rect(half * 2, Neck - 0.018f, 0), 0, 0.008f, 0.001f, 1);
                k.On(Dark, n * (far - 0.009f) + Y * ((Neck + 0.018f) / 2), u, Y, -n).Plate(Mold.Rect(half * 2 - 0.02f, Neck - 0.018f, 0), 0, 0.002f);
                foreach (float y in new[] { 0.034f, Neck - 0.012f })
                    k.On(Green, n * far + Y * y, u, Y, n).Plate(Mold.Rect(half * 2 + 0.02f, 0.024f, 0.004f), 0, 0.01f, 0.003f, 1);
                foreach (int a in Sides) k.On(Green, n * far + Y * (Neck / 2) + u * (a * (half - 0.012f)), u, Y, n).Plate(Mold.Rect(0.026f, Neck - 0.05f, 0.003f), 0, 0.009f, 0.003f, 1);
                // A boca abre-se até ao rebordo: verde por fora, aço gasto por dentro.
                Vector3 low = n * far + Y * Neck, high = n * Edge + Y * Rim, up = (high - low).normalized, face = Vector3.Cross(u, up);
                if (Vector3.Dot(face, n) < 0) face = -face;
                float tall = (high - low).magnitude;
                var flare = new[] { new Vector2(-half, 0), new Vector2(half, 0), new Vector2(Edge, tall), new Vector2(-Edge, tall) };
                k.On(Green, low, u, up, face).Plate(flare, -0.004f, 0, 0.0005f, 1);
                k.On(Steel, low, u, up, face).Plate(flare, -0.009f, -0.0045f, 0.0005f, 1);
                // Rebordo de tubo quadrado, pintado de amarelo e preto para se ver de cima.
                float bar = Edge + 0.008f;
                k.On(Yellow, n * bar + Y * (Rim + 0.006f), u, n, Y).Plate(Mold.Rect(s < 2 ? bar * 2 - 0.026f : bar * 2 + 0.026f, 0.026f, 0.004f), -0.014f, 0.014f, 0.003f, 1);
                for (int i = -3; i <= 3; i++)
                {
                    float x = i * 0.13f;
                    k.On(Dark, n * bar + Y * (Rim + 0.006f), u, n, Y).Plate(new[] { new Vector2(x - 0.043f, -0.0125f), new Vector2(x + 0.017f, -0.0125f), new Vector2(x + 0.043f, 0.0125f), new Vector2(x - 0.017f, 0.0125f) }, 0.0135f, 0.0148f);
                }
                foreach (int a in Sides) foreach (float y in new[] { 0.07f, Neck - 0.05f })
                    k.On(Bolt, n * (far + 0.009f) + Y * y + u * (a * (half - 0.012f)), u, Y, n).Bolt(0.013f, a + y * 40);
                if (s > 0) Icon(k, n * (far + 0.0002f) + Y * 0.05f, u, n);
            }
            // Chumaceiras dos veios.
            foreach (int a in Sides) foreach (int b in Sides)
            {
                Vector3 c = new Vector3(a * Shaft, High, b * D);
                k.On(Dark, c, X, Y, Z * b).Turn(28, (0, 0), (0, 0.044f), (0.012f, 0.044f), (0.018f, 0.038f), (0.026f, 0.036f), (0.028f, 0.02f), (0.028f, 0));
                k.On(Bolt, c, X, Y, Z * b).Bolts(4, 0.036f, 0.014f, 0.01f);
            }
            // Motor redutor, por baixo da aba da boca.
            Vector3 m = new Vector3(W + 0.058f, 0.115f, -0.05f);
            k.On(Dark, m, X, Y, Z).Turn(36, (-0.24f, 0), (-0.24f, 0.034f), (-0.236f, 0.043f), (-0.2f, 0.046f), (-0.198f, 0.041f), (0.02f, 0.041f), (0.022f, 0.048f), (0.034f, 0.048f), (0.034f, 0));
            for (int i = 0; i < 9; i++) k.On(Dark, m + Z * (-0.18f + i * 0.021f), X, Y, Z).Turn(30, (0, 0.04f), (0.001f, 0.0465f), (0.005f, 0.0465f), (0.006f, 0.04f));
            k.On(Galva, m + Z * 0.034f, X, Y, Z).Plate(Mold.Rect(0.1f, 0.13f, 0.014f), 0, 0.1f, 0.005f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, m + new Vector3(a * 0.036f, b * 0.05f, 0.034f), X, Y, -Z).Bolt(0.011f, a + b);
            k.On(Dark, m + new Vector3(-0.055f, -0.06f, -0.08f), X, Z, Y).Plate(Mold.Rect(0.1f, 0.16f, 0.004f), -0.008f, 0, 0.001f, 1);
            foreach (float z in new[] { -0.13f, -0.03f }) k.On(Dark, m + new Vector3(0, -0.055f, z), X, Y, Z).Plate(Mold.Rect(0.05f, 0.05f, 0.003f), -0.006f, 0.006f, 0.001f);
            k.On(RealPlumbing.Sign, new Vector3(W + 0.0095f, 0.15f, 0.28f), Z, Y, X).Label(default, 0.1f, 0.1f, 0, new Rect(0, 0, 0.5f, 1));
        }

        /// <summary>O balde do lixo pintado na chapa. p = meio da base do desenho.</summary>
        static void Icon(Link k, Vector3 p, Vector3 u, Vector3 n)
        {
            var m = k.On(White, p, u, Y, n);
            m.Plate(new[] { new Vector2(-0.038f, 0), new Vector2(0.038f, 0), new Vector2(0.05f, 0.105f), new Vector2(-0.05f, 0.105f) }, 0, 0.001f);
            m.Plate(new[] { new Vector2(-0.062f, 0.114f), new Vector2(0.062f, 0.114f), new Vector2(0.062f, 0.128f), new Vector2(-0.062f, 0.128f) }, 0, 0.001f);
            m.Plate(new[] { new Vector2(-0.02f, 0.13f), new Vector2(0.02f, 0.13f), new Vector2(0.016f, 0.143f), new Vector2(-0.016f, 0.143f) }, 0, 0.001f);
            foreach (float x in new[] { -0.022f, 0, 0.022f })
                k.On(Green, p, u, Y, n).Plate(new[] { new Vector2(x - 0.0045f, 0.014f), new Vector2(x + 0.0045f, 0.014f), new Vector2(x * 1.2f + 0.0045f, 0.092f), new Vector2(x * 1.2f - 0.0045f, 0.092f) }, 0, 0.0016f);
        }

        /// <summary>Um veio com discos de dentes em gancho. Os do outro veio passam no intervalo destes.</summary>
        static void Teeth(Link k, int side)
        {
            k.On(Steel, default, X, Y, Z).Plate(Mold.Hex(0.09f, 0), -D + 0.012f, D - 0.012f, 0.002f, 1);
            const int discs = 9, hooks = 7;
            const float pitch = (D * 2 - 0.05f) / (discs * 2);
            int way = side == 0 ? 1 : -1;
            for (int i = 0; i < discs; i++)
            {
                float z = -D + 0.025f + (i * 2 + side + 0.5f) * pitch;
                var o = new List<Vector2>();
                for (int h = 0; h < hooks; h++)
                    foreach (var (a, r) in new[] { (0f, 0.118f), (0.3f, 0.124f), (0.62f, 0.14f), (0.86f, Tooth), (0.98f, Tooth - 0.004f) })
                    {
                        // Cada disco roda um pouco em relação ao anterior: os dentes não mordem todos ao mesmo tempo.
                        float q = (h + a + i * 0.31f) * Mathf.PI * 2 / hooks;
                        o.Add(new Vector2(Mathf.Cos(q) * way, Mathf.Sin(q)) * r);
                    }
                if (way < 0) o.Reverse();
                k.On(Steel, Z * z, X, Y, Z).Other(i * 0.17f, i * 0.23f).Fan(o.ToArray(), default, -pitch * 0.46f, pitch * 0.46f, 0.0025f, 1);
            }
        }
    }
}
