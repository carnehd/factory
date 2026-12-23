using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;

namespace Factory
{
    /// <summary>
    /// Acessório do braço para polir metal: roda de pano às camadas, com o eixo na direção da ponta, resguardo em meia-lua e a
    /// saída por onde se aspira o pó. Trabalha com a ponta deitada: +Z da flange fica para cima, e o pano toca por baixo.
    /// </summary>
    public static class RealBuff
    {
        /// <summary>Raio do pano, da flange ao meio dele, e a largura.</summary>
        public const float R = 0.1f, At = 0.195f, Wide = 0.0612f;
        /// <summary>Quanto o pano se amassa a trabalhar.</summary>
        public const float Press = 0.0015f;
        /// <summary>Onde entra a mangueira do pó, no espaço da flange, vinda de +Z.</summary>
        public static readonly Vector3 Dust = new Vector3(0, -0.19f, 0.152f);

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        const string Gun = "RealGunmetal", Steel = "RealSteel", Inox = "RealSatin", Black = "RealBlack", Cloth = "RealFelt", Gold = "RealCotton";

        const float HoodR = 0.1135f, HoodFrom = 0.1475f, HoodTo = 0.236f;

        /// <summary>Um sítio no resguardo: ângulo à volta (90 graus é em cima), distância à flange e raio.</summary>
        static Vector3 Ring(float deg, float z, float r) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad) * r, Mathf.Sin(deg * Mathf.Deg2Rad) * r, z);

        /// <summary>O que não roda: motor, veio, resguardo e a boca da aspiração.</summary>
        public static void Body(On k)
        {
            RealGrab.Neck(k, 0.016f, 0.04f);
            var d = RealPolish.Down(k, Black).Turn(56, (0.0145f, 0.036f), (0.0145f, 0.0505f), (0.016f, 0.052f), (0.0245f, 0.052f), (0.0255f, 0.05f));
            RealPolish.Around(k, 8, 0.0518f, -0.0202f, 0.0052f, 1 / 16f);
            RealPolish.Down(k, Inox).Turn(72, (0.0252f, 0.0495f), (0.0265f, 0.0515f), (0.0385f, 0.0515f), (0.039f, 0.0504f), (0.0402f, 0.0504f), (0.0407f, 0.0515f), (0.0895f, 0.0515f), (0.09f, 0.0504f), (0.0912f, 0.0504f), (0.0917f, 0.0515f),
                (0.1015f, 0.0515f), (0.103f, 0.05f), (0.103f, 0.042f), (0.1115f, 0.042f), (0.1125f, 0.041f), (0.1125f, 0.025f));
            RealPolish.Around(k, 6, 0.0513f, -0.0966f, 0.0048f, 1 / 12f);
            for (int i = 0; i < 6; i++) RealBend.Cap(k, RealPolish.Round(i / 6f, 0.0465f, -0.1028f), -Y, 0.0032f);
            RealPolish.Feed(k, 0.047f);
            RealPolish.Down(k, Black).Turn(40, (0.112f, 0.026f), (0.1235f, 0.026f), (0.1245f, 0.025f), (0.1245f, 0.02f));
            RealPolish.Down(k, Steel).Turn(44, (0.124f, 0.0225f), (0.1345f, 0.0225f), (0.1355f, 0.0335f), (0.137f, 0.035f), (0.1435f, 0.035f), (0.145f, 0.0335f), (HoodFrom, 0.0335f));
            RealPolish.Around(k, 5, 0.0348f, -0.1402f, 0.0042f, 0.05f);
            // Fundo do resguardo: uma meia-lua que passa um pouco abaixo do eixo.
            var back = new List<Vector2>();
            int n = Mold.Rough ? 12 : 44;
            for (int i = 0; i <= n; i++) { var q = Ring(Mathf.Lerp(-14, 194, i / (float)n), 0, HoodR); back.Add(new Vector2(q.x, q.y)); }
            back.Add(new Vector2(-0.034f, -0.05f));
            back.Add(new Vector2(0.034f, -0.05f));
            RealPolish.Down(k, Gun).Fan(RealBend.Shut(back.ToArray()), new Vector2(0, 0.01f), HoodFrom - 0.0025f, HoodFrom, 0.0006f, 1);
            // A chapa curva, por fora e por dentro, com as bordas; abre um pouco para a frente.
            const float t = 0.0022f;
            Vector3[] Line(float z, float r, float from, float to) { var l = new Vector3[n + 1]; for (int i = 0; i <= n; i++) l[i] = Ring(Mathf.Lerp(from, to, i / (float)n), z, r); return l; }
            Vector3[] Fore(float r, float more) => Line(HoodTo + more, HoodR + r, 14, 176);
            Vector3[] Aft(float r) => Line(HoodFrom - 0.0024f, HoodR + r - 0.0002f, -4, 184);
            Vector3[] Mid(float r) => Line((HoodFrom + HoodTo) / 2, HoodR + r + 0.0012f, 4, 180);
            Vector3 Out(Vector3 p) => new Vector3(p.x, p.y, 0);
            RealPolish.Down(k, Gun).Loft(new[] { Aft(0), Mid(0), Fore(0.0045f, 0) }, Out).Loft(new[] { Aft(-t), Mid(-t), Fore(0.0045f - t, 0) }, p => -Out(p)).Loft(new[] { Fore(0.0045f, 0), Fore(0.0045f - t, 0) }, _ => Vector3.forward, true);
            foreach (int e in new[] { 0, n })
            {
                Vector3 a = Aft(0)[e], b = Aft(-t)[e], c = Mid(0)[e], d1 = Mid(-t)[e], f = Fore(0.0045f, 0)[e], g = Fore(0.0045f - t, 0)[e], way = e == 0 ? new Vector3(0.2f, -1, 0) : new Vector3(-0.2f, -1, 0);
                RealPolish.Down(k, Gun).Loft(new[] { new[] { a, c, f }, new[] { b, d1, g } }, _ => way);
            }
            // Boca da aspiração, com a braçadeira de aço.
            var o = new Vector3(0, Dust.y, 0.1f);
            k(Gun, o, X, Y, Z).Turn(40, (0.004f, 0.0385f), (0.0125f, 0.037f), (0.0165f, 0.0325f), (0.0215f, 0.0275f), (0.0275f, 0.026f), (0.0535f, 0.026f), (0.0535f, 0.022f));
            k(Inox, o, X, Y, Z).Turn(40, (0.034f, 0.026f), (0.034f, 0.0283f), (0.0345f, 0.0288f), (0.0445f, 0.0288f), (0.045f, 0.0283f), (0.045f, 0.026f));
            RealBend.Block(k, Steel, o + new Vector3(0.0305f, 0, 0.0395f), new Vector3(0.0075f, 0.017f, 0.009f), 0.001f, 0.0007f);
            k("RealBolt", o + new Vector3(0.031f, 0.0085f, 0.0395f), X, Z, Y).Bolt(0.0062f, 0.4f);
        }

        /// <summary>O que roda, à volta de Y: nove camadas de pano cosidas, duas delas amareladas, entre dois pratos de aço.</summary>
        public static void Wheel(On k)
        {
            const int layers = 9;
            const float pitch = Wide / layers, first = At - Wide / 2;
            var dice = new System.Random(11);
            float D(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            int n = Mold.Rough ? 18 : 84;
            // O bordo: cada camada tem a sua barriga e o pano está desfiado.
            for (int i = 0; i < layers; i++)
            {
                float z = first + i * pitch, off = D(0, 9), high = D(-0.0012f, 0);
                var line = Mold.Rough ? new[] { (0f, 0.001f), (1f, 0.001f) } : new[] { (0f, 0.0075f), (0.16f, 0.0016f), (0.5f, 0f), (0.84f, 0.0016f), (1f, 0.0075f) };
                var rows = new Vector3[line.Length][];
                var ragged = new float[n];
                for (int j = 0; j < n; j++) ragged[j] = Mold.Rough ? 0 : D(-0.0011f, 0.0003f) + 0.0004f * Mathf.Sin(j * 0.9f + off);
                for (int a = 0; a < rows.Length; a++)
                {
                    rows[a] = new Vector3[n + 1];
                    for (int j = 0; j <= n; j++)
                    {
                        float w = j % n * Mathf.PI * 2 / n, r = R + high - line[a].Item2 + ragged[j % n];
                        rows[a][j] = new Vector3(Mathf.Cos(w) * r, Mathf.Sin(w) * r, z + line[a].Item1 * pitch + (Mold.Rough ? 0 : 0.0007f * Mathf.Sin(w * 7 + off)));
                    }
                }
                RealPolish.Down(k, i == 3 || i == 5 ? Gold : Cloth).Loft(rows, p => new Vector3(p.x, p.y, 0));
            }
            // As duas faces, acolchoadas entre as costuras.
            var seams = new[] { 0.034f, 0.047f, 0.06f, 0.073f, 0.085f };
            foreach (int s in new[] { -1, 1 })
            {
                float z = s < 0 ? first : first + Wide;
                var rows = new List<Vector3[]>();
                void Row(float r, float up)
                {
                    int c = Mold.Rough ? 18 : 60;
                    var l = new Vector3[c + 1];
                    for (int j = 0; j <= c; j++) { float w = j % c * Mathf.PI * 2 / c; l[j] = new Vector3(Mathf.Cos(w) * r, Mathf.Sin(w) * r, z + s * (up + (Mold.Rough ? 0 : 0.0004f * Mathf.Sin(w * 9 + r * 400)))); }
                    rows.Add(l);
                }
                Row(0.02f, 0);
                if (!Mold.Rough) for (int i = 0; i < seams.Length; i++) { Row(seams[i], -0.0006f); Row(seams[i] + 0.0065f, 0.0014f); }
                Row(0.0925f, 0);
                RealPolish.Down(k, Cloth).Loft(rows.ToArray(), _ => Vector3.forward * s);
                if (Mold.Rough || s < 0) continue;
                foreach (float r in seams)
                {
                    int c = Mathf.RoundToInt(r * Mathf.PI * 2 / 0.0062f);
                    var pen = RealPolish.Down(k, Gold);
                    for (int j = 0; j < c; j++)
                    {
                        float a = (j + 0.2f) * Mathf.PI * 2 / c, b = (j + 0.75f) * Mathf.PI * 2 / c;
                        Vector3 P(float w, float q) => new Vector3(Mathf.Cos(w) * q, Mathf.Sin(w) * q, z + 0.0006f);
                        pen.Loft(new[] { new[] { P(a, r - 0.0005f), P(b, r - 0.0005f) }, new[] { P(a, r + 0.0005f), P(b, r + 0.0005f) } }, _ => Vector3.forward, true);
                    }
                }
            }
            // Fios soltos no bordo.
            if (!Mold.Rough)
                for (int i = 0; i < 380; i++)
                {
                    float w = D(0, Mathf.PI * 2), z = first + D(0.02f, 0.98f) * Wide, tall = D(0.0002f, 0.0015f), lean = D(-0.03f, 0.03f), half = D(0.004f, 0.009f);
                    Vector3 P(float a, float r, float dz) => new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z + dz);
                    float slip = D(-0.002f, 0.002f);
                    var row = new[] { new[] { P(w - half, R - 0.004f, 0), P(w + lean - half * 0.3f, R + tall, slip) }, new[] { P(w + half, R - 0.004f, 0), P(w + lean + half * 0.3f, R + tall, slip) } };
                    foreach (int s in new[] { -1, 1 }) RealPolish.Down(k, Cloth).Loft(row, _ => Vector3.forward * s, true);
                }
            RealPolish.Down(k, Steel).Turn(44, (HoodFrom - 0.001f, 0.012f), (first - 0.0048f, 0.012f), (first - 0.0048f, 0.0285f), (first - 0.0038f, 0.0295f), (first + 0.0005f, 0.0295f));
            const float end = first + Wide;
            RealPolish.Down(k, Steel).Turn(44, (end - 0.0008f, 0.0295f), (end + 0.0032f, 0.0295f), (end + 0.0042f, 0.0285f), (end + 0.0042f, 0.0142f), (end + 0.0178f, 0.0142f), (end + 0.0192f, 0.0128f), (end + 0.0192f, 0.0062f), (end + 0.0135f, 0.0056f), (end + 0.0135f, 0));
        }
    }
}
