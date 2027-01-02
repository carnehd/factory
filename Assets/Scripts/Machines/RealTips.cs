using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// As pontas do braço robô e o corpo das máquinas, com o pormenor da máquina de corte realista (ver Conceitos/maquina-1 a
    /// maquina-5). Nas pontas, salvo onde se diz outra coisa, y = 0 é onde a ponta toca na peça e +Y aponta para o braço.
    /// </summary>
    static class RealTips
    {
        const float T = BeltPath.Top, S = PartItem.Scale;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static readonly Rect Danger = new Rect(0, 0, 0.5f, 1);
        const string Dark = "RealFrame", Grey = "RealCabinet", Bolt = "RealBolt", Steel = "RealSteel", Rubber = "RealRubber",
            Sign = "RealLabel", Red = "RealRed", Alu = "RealAlu", Brass = "RealBrass", Hose = "RealHose", Black = "RealBlack";

        static Vector2[] Shift(Vector2[] p, float x, float y) => System.Array.ConvertAll(p, q => q + new Vector2(x, y));

        /// <summary>As mangueiras que se veem ao longe: um tubo direito, preso ao braço e ao antebraço.</summary>
        internal static void Tubes(Link k, bool upper)
        {
            if (!Mold.Rough) return;
            var m = k.On(Hose, default, X, Y, Z);
            if (upper) m.Pipe(0.021f, 0.05f, new Vector3(-0.055f, 0, -0.16f), new Vector3(-0.055f, 0.19f, -0.125f), new Vector3(-0.055f, 0.5f, -0.125f), new Vector3(-0.055f, 0.72f, -0.16f));
            else m.Pipe(0.021f, 0.05f, new Vector3(-0.05f, 0, -0.16f), new Vector3(-0.045f, 0.31f, -0.12f), new Vector3(-0.045f, 0.6f, -0.11f));
        }

        // ---------- Encaixes: y = 0 é a flange, e o resto vai para baixo até dentro da ponta ----------

        internal static void Neck(Link k)
        {
            k.On(Steel, default, X, Z, -Y).Turn(36, (0, 0), (0, 0.047f), (0.001f, 0.049f), (0.012f, 0.049f), (0.014f, 0.047f), (0.014f, 0.034f), (0.11f, 0.034f));
            k.On(Bolt, default, X, Z, -Y).Bolts(6, 0.0405f, 0.014f, 0.009f);
        }

        /// <summary>Motor de pé, para as pontas de lado: a força vira a 90° na caixa.</summary>
        internal static void Upright(Link k)
        {
            k.On(Steel, default, X, Z, -Y).Turn(36, (0, 0), (0, 0.047f), (0.001f, 0.049f), (0.012f, 0.049f), (0.014f, 0.047f), (0.014f, 0.036f), (0.03f, 0.036f));
            Finned(k, -0.155f, -0.026f, 0.044f);
            k.On(Alu, default, X, Z, -Y).Turn(32, (0.155f, 0), (0.155f, 0.047f), (0.157f, 0.049f), (0.172f, 0.049f), (0.174f, 0.047f), (0.174f, 0.036f), (0.21f, 0.036f));
            k.On(Bolt, default, X, Z, Y).Bolts(6, 0.0405f, -0.155f, 0.0085f);
            Plug(k, new Vector3(0.066f, -0.06f, 0));
        }

        /// <summary>Motor elétrico ao longo de Y, com as alhetas ao comprido.</summary>
        static void Finned(Link k, float y0, float y1, float r)
        {
            float h = y1 - y0;
            k.On(Dark, Y * y0, X, Z, Y).Turn(32, (0, 0), (0, r - 0.001f), (0.002f, r + 0.001f), (0.012f, r + 0.001f), (0.014f, r - 0.006f), (h - 0.022f, r - 0.006f), (h - 0.02f, r + 0.001f), (h - 0.004f, r + 0.001f), (h, r - 0.004f), (h, 0));
            if (Mold.Rough) return;
            for (int i = 0; i < 26; i++)
            {
                float a = i * Mathf.PI * 2 / 26;
                Vector3 d = X * Mathf.Cos(a) + Z * Mathf.Sin(a);
                k.On(Dark, d * (r - 0.003f) + Y * (y0 + h * 0.5f - 0.003f), d, Vector3.Cross(Y, d), Y).Plate(Mold.Rect(0.009f, 0.0028f, 0), -h * 0.5f + 0.016f, h * 0.5f - 0.018f);
            }
        }

        /// <summary>Caixa de ligações ao lado do motor, com o bucim virado para cima.</summary>
        static void Plug(Link k, Vector3 at)
        {
            k.On(Dark, at, X, Z, Y).Plate(Mold.Rect(0.05f, 0.058f, 0.008f), -0.034f, 0.01f, 0.003f, 1).Turn(20, (0.01f, 0.0255f), (0.024f, 0.0255f), (0.027f, 0.024f), (0.027f, 0));
            foreach (int s in Sides) k.On(Bolt, at + new Vector3(0.025f, -0.012f, s * 0.02f), Z, Y, X).Bolt(0.008f, s);
        }

        // ---------- Lâmina: x = para o braço, y = a direito com o corte, z = para onde anda ----------

        /// <summary>Corpo da serra de corrente, para os cortes fundos onde o disco não chega. A régua começa em x = 0.</summary>
        internal static void ChainBody(Link k)
        {
            k.On(Dark, new Vector3(0.075f, 0, 0), Z, X, Y).Plate(Mold.Rect(0.15f, 0.14f, 0.028f, 5), -0.05f, 0.052f, 0.005f, 1);
            // Tampa do carreto, do lado da corrente.
            k.On(Grey, new Vector3(0.062f, -0.05f, 0), Z, X, -Y).Plate(Mold.Rect(0.126f, 0.112f, 0.03f, 5), 0, 0.014f, 0.004f, 1);
            foreach (int a in Sides) k.On(Bolt, new Vector3(0.05f, -0.064f, a * 0.03f), Z, X, -Y).Nut(0, 0.02f, 0.009f, a);
            k.On(Sign, new Vector3(0.075f, 0.0526f, 0), -Z, X, Y).Label(default, 0.075f, 0.075f, 0, Danger);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, new Vector3(0.075f + b * 0.052f, 0.052f, a * 0.056f), Z, X, Y).Bolt(0.011f, a + b);
            // Motor deitado ao lado, com as alhetas à volta.
            var fins = new List<(float, float)> { (0.052f, 0.048f), (0.06f, 0.05f) };
            for (int i = 0; i < 6; i++) fins.AddRange(new[] { (0.062f + i * 0.009f, 0.05f), (0.0655f + i * 0.009f, 0.05f), (0.0665f + i * 0.009f, 0.043f), (0.07f + i * 0.009f, 0.043f) });
            fins.AddRange(new[] { (0.118f, 0.048f), (0.134f, 0.048f), (0.139f, 0.042f), (0.139f, 0f) });
            k.On(Dark, new Vector3(0.085f, 0, 0), Z, X, Y).Turn(32, fins.ToArray());
            Plug(k, new Vector3(0.085f, 0.11f, 0.05f));
            // Amortecedor onde a madeira encosta.
            k.On(Steel, new Vector3(-0.004f, 0.016f, 0), Z, X, Y).Plate(Mold.Rect(0.1f, 0.016f, 0.003f), 0, 0.02f, 0.002f, 1);
        }

        /// <summary>Régua e corrente, com este comprimento para dentro da peça.</summary>
        internal static void Chain(Link k, float length)
        {
            const float half = 0.034f;
            var o = new List<Vector2> { new Vector2(0.06f, -half), new Vector2(0.06f, half) };
            float nose = -length + half;
            for (int i = 0; i <= 12; i++) { float a = Mathf.PI / 2 + Mathf.PI * i / 12; o.Add(new Vector2(nose + Mathf.Cos(a) * half, Mathf.Sin(a) * half)); }
            k.On(Steel, default, X, Z, Y).Plate(o.ToArray(), -0.0032f, 0.0032f, 0.0006f, 1);
            if (Mold.Rough)
            {
                k.On(Dark, new Vector3((0.05f - length) / 2, 0, 0), X, Z, Y).Plate(Mold.Rect(length + 0.05f, half * 2 + 0.014f, half), -0.0025f, 0.0025f);
                return;
            }
            // Estrela da ponta e os rebites.
            k.On(Dark, new Vector3(nose, 0, 0), X, Z, Y).Turn(20, (-0.0036f, 0), (-0.0036f, 0.02f), (0.0036f, 0.02f), (0.0036f, 0));
            foreach (int s in Sides) k.On(Bolt, new Vector3(nose, 0, 0), X, Z, Y * s).Bolts(5, 0.012f, 0.0036f, 0.004f);
            float flat = 0.06f - nose, turn = Mathf.PI * half, all = flat * 2 + turn;
            int links = Mathf.RoundToInt(all / 0.0135f);
            for (int i = 0; i < links; i++)
            {
                float s = all * i / links, a = Mathf.Clamp01((s - flat) / turn) * Mathf.PI;
                // Vai por um lado da régua, dá a volta na ponta e volta pelo outro.
                Vector3 outward = Z * Mathf.Cos(a) - X * Mathf.Sin(a), along = -X * Mathf.Cos(a) - Z * Mathf.Sin(a);
                float x = s < flat ? 0.06f - s : s > flat + turn ? nose + s - flat - turn : nose;
                Vector3 at = new Vector3(x, 0, 0) + outward * half;
                k.On(Dark, at + outward * 0.001f, along, outward, Y).Plate(Mold.Rect(0.0125f, 0.007f, 0.003f, 2), -0.0046f, 0.0046f, 0.0006f);
                if (i % 3 == 0)
                    k.On(Bolt, at + outward * 0.0072f, along, outward, Y).Plate(new[] { new Vector2(-0.006f, -0.004f), new Vector2(0.006f, -0.004f), new Vector2(0.0065f, 0.0055f), new Vector2(-0.004f, 0.003f) }, -0.0052f, 0.0052f, 0.0005f, 1);
            }
        }

        /// <summary>Veio que afasta um disco grande do punho, ao longo de x, a partir do disco.</summary>
        internal static void Spindle(Link k, float length) =>
            k.On(Steel, default, Z, Y, X).Turn(28, (0.004f, 0.026f), (0.012f, 0.026f), (0.014f, 0.022f), (length - 0.012f, 0.022f), (length - 0.01f, 0.03f), (length + 0.015f, 0.03f));

        // ---------- Broca ----------

        /// <summary>Broca de duas navalhas, do pé em y = 0 até à ponta em y = -length.</summary>
        internal static void Bit(Link k, float r, float length)
        {
            int around = Mold.Rough ? 8 : 28, along = Mold.Rough ? 8 : 60;
            float tip = Mathf.Min(r * 0.7f, 0.06f), turns = Mathf.Max(1.2f, length / Mathf.Max(0.07f, r * 4.2f));
            var rows = new Vector3[along + 1][];
            for (int i = 0; i <= along; i++)
            {
                // Mais cortes na ponta, onde afunila.
                float y = i < 5 ? tip * i / 5 : Mathf.Lerp(tip, length, (i - 5) / (float)(along - 5)), wide = i < 5 ? Mathf.Lerp(0.08f, 1, i / 5f) : 1, spin = y / length * turns * Mathf.PI * 2;
                rows[i] = new Vector3[around + 1];
                for (int j = 0; j <= around; j++)
                {
                    float a = (j % around) * Mathf.PI * 2 / around, flute = Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 1.6f), q = r * wide * Mathf.Lerp(1, 0.5f, flute * flute);
                    rows[i][j] = new Vector3(Mathf.Cos(a + spin) * q, y - length, Mathf.Sin(a + spin) * q);
                }
            }
            k.On(Steel, default, X, Y, Z).Loft(rows, p => new Vector3(p.x, 0, p.z));
            // Pé liso, dentro da bucha.
            k.On(Steel, Y * -0.012f, X, Z, Y).Turn(20, (0, r * 0.8f), (0.05f, r * 0.8f));
        }

        /// <summary>Fresa com a silhueta escolhida (direita, bola, bico ou curva) e quatro navalhas em espiral, do pé em y = 0 até y = -length.</summary>
        internal static void EndMill(Link k, MillTip form, float r, float length)
        {
            var side = Mill.Profile(form, r, 0.0012f, Mill.Pilot * PartItem.Scale);
            float high = side[side.Count - 1].z, wide = side[side.Count - 1].r;
            float cut = Mathf.Min(length * 0.85f, Mathf.Max(high * 1.25f, Mathf.Max(r * (form == MillTip.Direita ? 3 : 1.4f), 0.03f))), turns = cut / Mathf.Max(0.06f, r * 5);
            // Primeiro os pontos da silhueta, depois o corpo direito por cima.
            var ys = new List<float> { 0, 0 };
            int fine = Mold.Rough ? 1 : 4, body = Mold.Rough ? 2 : 30, around = Mold.Rough ? 8 : 32;
            for (int i = 1; i < side.Count; i++) for (int j = 1; j <= fine; j++) ys.Add(Mathf.Min(cut, Mathf.Lerp(side[i - 1].z, side[i].z, j / (float)fine)));
            float from = Mathf.Min(cut, high);
            if (cut - from > 1e-4f) for (int i = 1; i <= body; i++) ys.Add(Mathf.Lerp(from, cut, i / (float)body));
            var rows = new Vector3[ys.Count][];
            for (int i = 0; i < rows.Length; i++)
            {
                // A primeira volta fecha a ponta.
                float y = ys[i], q0 = Mill.RadiusAt(side, y) * (i == 0 ? 0.05f : 1), twist = y / cut * turns * Mathf.PI * 2;
                rows[i] = new Vector3[around + 1];
                for (int j = 0; j <= around; j++)
                {
                    float a = (j % around) * Mathf.PI * 2 / around, flute = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 2)), 2f), q = q0 * Mathf.Lerp(1, 0.72f, flute);
                    rows[i][j] = new Vector3(Mathf.Cos(a + twist) * q, y - length, Mathf.Sin(a + twist) * q);
                }
            }
            k.On(Steel, default, X, Y, Z).Loft(rows, p => new Vector3(p.x, 0, p.z));
            // Haste lisa e fina, até à bucha.
            k.On(Steel, Y * -length, X, Z, Y).Turn(24, (cut - 0.002f, 0), (cut - 0.002f, wide * 0.7f), (length + 0.012f, wide * 0.7f));
        }

        /// <summary>Aro fixo da mesa rotativa, encostado por cima dos rolos.</summary>
        internal static void TurnBase(Link k)
        {
            k.On(Dark, Y * T, X, Z, Y).Turn(48, (-0.012f, 0), (-0.012f, 0.196f), (-0.002f, 0.2f), (0.0006f, 0.198f), (0.0006f, 0));
            k.On(Bolt, Y * T, X, Z, Y).Bolts(8, 0.189f, -0.001f, 0.008f);
        }

        /// <summary>Prato de aço com quatro tiras de borracha, e o êmbolo que o levanta.</summary>
        internal static void TurnPlate(Link k)
        {
            k.On(Steel, Y * T, X, Z, Y).Turn(48, (-0.01f, 0), (-0.01f, 0.176f), (0, 0.178f), (0.0014f, 0.176f), (0.0014f, 0));
            for (int i = 0; i < 4; i++)
            {
                var d = Quaternion.Euler(0, 45 + i * 90, 0) * X;
                k.On(Black, Y * T + d * 0.105f, d, Vector3.Cross(Y, d), Y).Plate(Mold.Rect(0.1f, 0.022f, 0.006f, 3), 0.001f, 0.0024f, 0.0004f, 1);
            }
            k.On(Steel, Y * T, X, Z, Y).Turn(28, (-0.12f, 0), (-0.12f, 0.045f), (-0.01f, 0.045f));
        }

        /// <summary>Bucha que aperta a broca.</summary>
        static void Chuck(Link k, float r, float top)
        {
            float w = Mathf.Max(0.03f, r * 1.18f);
            k.On(Steel, default, X, Z, Y).Turn(32, (0, 0), (0, r * 1.02f), (0.004f, w * 0.82f), (0.018f, w), (0.03f, w), (0.031f, w - 0.002f), (0.034f, w - 0.002f), (0.035f, w), (top - 0.004f, w), (top, w - 0.004f));
            if (Mold.Rough) return;
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3;
                Vector3 d = X * Mathf.Cos(a) + Z * Mathf.Sin(a);
                k.On(Dark, d * (w + 0.0004f) + Y * 0.027f, Vector3.Cross(Y, d), Y, d).Turn(12, (-0.002f, 0.005f), (0.0005f, 0.005f), (0.0005f, 0));
            }
        }

        /// <summary>Berbequim comprido, para furar de cima: bucha, veio, bloco de alumínio e motor.</summary>
        internal static void Drill(Link k, float r)
        {
            float w = Mathf.Max(0.036f, r * 1.1f);
            Chuck(k, r, 0.05f);
            k.On(Black, default, X, Z, Y).Turn(32, (0.046f, w), (0.048f, w + 0.003f), (0.053f, w + 0.003f), (0.055f, w + 0.0005f), (0.059f, w + 0.0005f), (0.061f, w + 0.003f), (0.068f, w + 0.003f), (0.07f, w));
            k.On(Steel, default, X, Z, Y).Turn(32, (0.068f, w), (0.07f, w + 0.005f), (0.09f, w + 0.005f), (0.092f, w + 0.003f));
            float b = Mathf.Max(0.118f, w * 2 + 0.03f);
            k.On(Alu, default, X, Z, Y).Plate(Mold.Rect(b, b, 0.016f, 4), 0.088f, 0.122f, 0.003f, 1);
            foreach (int s in Sides) foreach (int c in Sides)
                {
                    k.On(Bolt, new Vector3(s * (b / 2 - 0.013f), 0.088f, c * (b / 2 - 0.013f)), X, Z, -Y).Bolt(0.011f, s + c);
                    k.On(Bolt, new Vector3(s * b / 2, 0.105f, c * 0.03f), Z, Y, X * s).Bolt(0.009f, s * c);
                }
            Finned(k, 0.122f, 0.262f, 0.053f);
            k.On(Alu, default, X, Z, Y).Turn(32, (0.26f, 0.044f), (0.262f, 0.046f), (0.276f, 0.046f), (0.278f, 0.044f), (0.278f, 0));
            // Chapa de alumínio por trás, que segura o motor ao bloco.
            k.On(Alu, new Vector3(-0.059f, 0, 0), Z, Y, -X).Plate(Mold.Round(3, (-0.035f, 0.095f, 0.004f), (0.035f, 0.095f, 0.004f), (0.028f, 0.272f, 0.008f), (-0.028f, 0.272f, 0.008f)), 0, 0.009f, 0.002f, 1);
            foreach (float y in new[] { 0.115f, 0.25f }) foreach (int s in Sides) k.On(Bolt, new Vector3(-0.068f, y, s * 0.018f), Z, Y, -X).Bolt(0.01f, y * 30 + s);
            Plug(k, new Vector3(0.077f, 0.215f, 0));
        }

        /// <summary>Cabeça curta de 90°, para furar de lado. O motor fica de pé, no encaixe (Upright).</summary>
        internal static void Angle(Link k, float r)
        {
            float w = Mathf.Max(0.05f, r * 1.15f);
            Chuck(k, r, 0.045f);
            k.On(Alu, default, X, Z, Y).Turn(36, (0.043f, w - 0.008f), (0.048f, w), (0.06f, w + 0.002f), (0.12f, w + 0.002f), (0.128f, w - 0.004f), (0.136f, w - 0.02f), (0.136f, 0));
            k.On(Bolt, default, X, Z, Y).Bolts(6, w - 0.026f, 0.136f, 0.009f);
            k.On(Dark, default, X, Z, Y).Turn(36, (0.05f, w + 0.0025f), (0.052f, w + 0.004f), (0.056f, w + 0.004f), (0.058f, w + 0.0025f));
        }

        // ---------- Lixa ----------

        /// <summary>Lixadeira orbital: saia de borracha, corpo de alumínio, motor, e o tubo que leva o pó.</summary>
        internal static void Sander(Link k)
        {
            k.On(Black, default, X, Z, Y).Turn(40, (0.021f, 0), (0.021f, 0.088f), (0.023f, 0.092f), (0.034f, 0.092f), (0.046f, 0.082f), (0.052f, 0.07f), (0.052f, 0.05f));
            k.On(Alu, default, X, Z, Y).Turn(40, (0.05f, 0.064f), (0.052f, 0.067f), (0.074f, 0.067f), (0.08f, 0.061f), (0.086f, 0.061f));
            k.On(Bolt, default, X, Z, Y).Bolts(6, 0.0735f, 0.043f, 0.008f);
            Finned(k, 0.084f, 0.19f, 0.057f);
            k.On(Alu, default, X, Z, Y).Turn(32, (0.188f, 0.05f), (0.19f, 0.052f), (0.203f, 0.052f), (0.205f, 0.05f), (0.205f, 0));
            k.On(Steel, default, X, Z, Y).Turn(36, (0.058f, 0.0675f), (0.06f, 0.069f), (0.066f, 0.069f), (0.068f, 0.0675f));
            // A boca do pó sai da saia e sobe ao lado do motor.
            k.On(Alu, default, X, Y, Z).Pipe(0.017f, 0.03f, new Vector3(0.06f, 0.036f, 0), new Vector3(0.112f, 0.05f, 0), new Vector3(0.112f, 0.18f, 0));
            k.On(Dark, new Vector3(0.112f, 0, 0), X, Z, Y).Turn(24, (0.165f, 0.018f), (0.167f, 0.021f), (0.196f, 0.021f), (0.2f, 0.019f), (0.2f, 0));
        }

        /// <summary>O que roda: prato, espuma e a folha de lixa, que encosta à peça em y = 0.</summary>
        internal static void SandPad(Link k)
        {
            k.On("RealClay", default, X, Z, -Y).Turn(48, (-0.0035f, 0.0998f), (-0.001f, 0.1f), (0, 0.0992f), (0, 0));
            k.On(Rubber, default, X, Z, Y).Turn(48, (0.0035f, 0.097f), (0.005f, 0.098f), (0.013f, 0.098f), (0.0145f, 0.096f));
            k.On(Steel, default, X, Z, Y).Turn(48, (0.0145f, 0.095f), (0.019f, 0.095f), (0.0205f, 0.093f), (0.0205f, 0));
        }

        // ---------- Torno ----------

        internal static void Chisel(Link k)
        {
            // Ferro de corte, afiado de um lado só.
            k.On(Steel, default, X, Y, Z).Loft(new[] { Box(0.012f, 0.0015f, 0.001f, 0), Box(0.013f, 0.005f, 0.02f, -0.001f), Box(0.012f, 0.0085f, 0.05f, 0), Box(0.01f, 0.0085f, 0.1f, 0) }, p => new Vector3(p.x, 0, p.z));
            k.On(Steel, default, X, Z, Y).Turn(32, (0.07f, 0), (0.07f, 0.015f), (0.082f, 0.02f), (0.1f, 0.02f), (0.102f, 0.03f), (0.104f, 0.032f), (0.128f, 0.032f), (0.13f, 0.03f), (0.132f, 0.038f), (0.134f, 0.04f), (0.165f, 0.04f), (0.168f, 0.037f),
                (0.17f, 0.043f), (0.173f, 0.046f), (0.2f, 0.046f), (0.206f, 0.04f), (0.206f, 0));
            k.On(Dark, default, X, Z, Y).Turn(32, (0.14f, 0.0405f), (0.142f, 0.0425f), (0.15f, 0.0425f), (0.152f, 0.0405f));
            // Parafusos que apertam o ferro e a coroa.
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 2;
                Vector3 d = X * Mathf.Cos(a) + Z * Mathf.Sin(a);
                k.On(Bolt, d * 0.0315f + Y * 0.116f, Vector3.Cross(Y, d), Y, d).Bolt(0.01f, i);
                k.On(Bolt, d * 0.0455f + Y * 0.187f, Vector3.Cross(Y, d), Y, d).Bolt(0.009f, i + 1);
            }
        }

        static Vector3[] Box(float x, float z, float y, float shift) =>
            new[] { new Vector3(-x, y, -z + shift), new Vector3(x, y, -z + shift), new Vector3(x, y, z + shift), new Vector3(-x, y, z + shift), new Vector3(-x, y, -z + shift) };

        /// <summary>Cabeçote fixo do torno (Conceitos/maquina-3-torno): caixa das engrenagens, tampa aparafusada e o mancal da árvore.
        /// Sobe de dentro da mesa e segura a peça por uma ponta. O eixo é z, virado para a peça.</summary>
        internal static void Headstock(Link k)
        {
            const float back = -0.27f, front = -0.075f, mid = (back + front) / 2;
            k.On(Dark, default, X, Y, Z).Plate(Mold.Round(4, (-0.1f, -0.115f, 0.006f), (0.1f, -0.115f, 0.006f), (0.1f, 0.072f, 0.026f), (-0.1f, 0.072f, 0.026f)), back, front, 0.006f, 1);
            // Tampa por cima, com parafusos e uma pega.
            k.On(Grey, default, X, Y, Z).Plate(Shift(Mold.Rect(0.17f, 0.014f, 0.004f), 0, 0.078f), back + 0.012f, front - 0.012f, 0.003f, 1);
            foreach (int a in Sides) foreach (float z in new[] { back + 0.03f, front - 0.03f }) k.On(Bolt, new Vector3(a * 0.072f, 0.085f, z), X, Z, Y).Bolt(0.011f, a + z * 9);
            k.On(Steel, default, X, Y, Z).Pipe(0.006f, 0.012f, new Vector3(-0.035f, 0.085f, mid), new Vector3(-0.035f, 0.11f, mid), new Vector3(0.035f, 0.11f, mid), new Vector3(0.035f, 0.085f, mid));
            // Placa de assento, mais larga, com os parafusos à mesa.
            k.On(Dark, default, X, Y, Z).Plate(Shift(Mold.Rect(0.27f, 0.018f, 0.003f), 0, -0.124f), back - 0.02f, front + 0.01f, 0.003f, 1);
            foreach (int a in Sides) foreach (float z in new[] { back - 0.005f, front - 0.005f }) k.On(Bolt, new Vector3(a * 0.118f, -0.115f, z), X, Z, Y).Bolt(0.014f, a * 3 + z);
            // Nervuras de lado e a chapa de aviso.
            foreach (int a in Sides) for (int i = 0; i < 3; i++)
                    k.On(Dark, new Vector3(a * 0.1f, -0.02f, back + 0.045f + i * 0.05f), Y, Z, X * a).Plate(Mold.Rect(0.15f, 0.012f, 0.003f), 0, 0.008f, 0.002f, 1);
            k.On(Sign, new Vector3(-0.1085f, 0.03f, mid), Z, Y, -X).Label(default, 0.045f, 0.045f, 0, Danger);
            // Mancal da árvore, entre a caixa e a bucha.
            k.On(Steel, default, X, Y, Z).Turn(36, (front - 0.002f, 0.072f), (front + 0.012f, 0.072f), (front + 0.014f, 0.066f), (front + 0.022f, 0.052f), (-0.045f, 0.04f));
            k.On(Bolt, new Vector3(0, 0, front + 0.012f), X, Y, Z).Bolts(6, 0.06f, 0, 0.01f);
            // Colunas que sobem com ele, de dentro da mesa.
            foreach (int s in Sides) k.On(Steel, new Vector3(s * 0.06f, 0, mid), X, Z, Y).Turn(18, (-0.55f, 0.014f), (-0.13f, 0.014f));
        }

        /// <summary>Contraponto: corpo, canhão, volante atrás e a alavanca de aperto. O ponto rotativo é à parte (Centre).</summary>
        internal static void Tailstock(Link k)
        {
            const float back = -0.22f, front = -0.07f, mid = (back + front) / 2;
            k.On(Dark, default, X, Y, Z).Plate(Shift(Mold.Rect(0.2f, 0.03f, 0.004f), 0, -0.11f), back - 0.03f, front + 0.005f, 0.004f, 1);
            k.On(Dark, default, X, Y, Z).Plate(Mold.Round(4, (-0.065f, -0.095f, 0.004f), (0.065f, -0.095f, 0.004f), (0.05f, 0.042f, 0.036f), (-0.05f, 0.042f, 0.036f)), back, front, 0.005f, 1);
            foreach (int a in Sides) foreach (float z in new[] { back - 0.012f, front - 0.012f }) k.On(Bolt, new Vector3(a * 0.085f, -0.095f, z), X, Z, Y).Bolt(0.013f, a + z * 7);
            // Canhão que avança, com a escala gravada.
            k.On(Steel, default, X, Y, Z).Turn(28, (back + 0.02f, 0.029f), (-0.03f, 0.029f), (-0.028f, 0.025f), (-0.026f, 0.025f));
            k.On(Dark, default, X, Y, Z).Turn(28, (front - 0.004f, 0.038f), (front + 0.006f, 0.038f), (front + 0.008f, 0.0295f));
            // Volante atrás: cubo, aro, três raios e a pega.
            const float wheel = back - 0.035f, rim = 0.058f;
            k.On(Steel, default, X, Y, Z).Turn(20, (back, 0.018f), (wheel - 0.012f, 0.018f), (wheel - 0.014f, 0.012f), (wheel - 0.014f, 0));
            var ring = new Vector3[17];
            for (int i = 0; i <= 16; i++) { float a = i * Mathf.PI * 2 / 16; ring[i] = new Vector3(Mathf.Cos(a) * rim, Mathf.Sin(a) * rim, wheel); }
            k.On(Steel, default, X, Y, Z).Pipe(0.0055f, 0.02f, ring);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3 + 0.5f;
                k.On(Steel, default, X, Y, Z).Pipe(0.004f, 0.01f, new Vector3(0, 0, wheel), new Vector3(Mathf.Cos(a) * rim, Mathf.Sin(a) * rim, wheel));
            }
            k.On(Black, new Vector3(rim, 0, wheel), X, Y, -Z).Turn(14, (0, 0.007f), (0.045f, 0.008f), (0.048f, 0.006f), (0.048f, 0));
            // Alavanca de aperto do canhão, com a bola na ponta.
            k.On(Steel, default, X, Y, Z).Pipe(0.005f, 0.015f, new Vector3(0.02f, 0.035f, front - 0.03f), new Vector3(0.02f, 0.075f, front - 0.03f), new Vector3(0.06f, 0.1f, front - 0.03f));
            k.On(Black, new Vector3(0.062f, 0.101f, front - 0.03f), X, Z, Y).Turn(12, (-0.012f, 0), (-0.011f, 0.007f), (0, 0.012f), (0.011f, 0.007f), (0.012f, 0));
            k.On(Sign, new Vector3(0.0655f, -0.03f, mid), -Z, Y, X).Label(default, 0.04f, 0.04f, 0, Danger);
            foreach (int s in Sides) k.On(Steel, new Vector3(s * 0.05f, 0, mid), X, Z, Y).Turn(18, (-0.55f, 0.013f), (-0.12f, 0.013f));
        }

        /// <summary>Ponto rotativo do contraponto, que roda com a peça. A ponta fica em z = 0.02.</summary>
        internal static void Centre(Link k) =>
            k.On(Steel, default, X, Y, Z).Turn(24, (-0.03f, 0), (-0.03f, 0.024f), (-0.006f, 0.024f), (-0.004f, 0.017f), (0.02f, 0));

        // ---------- Braços pequenos do torno: seguram a peça pelas pontas enquanto ela roda ----------

        internal const float MiniStand = T - 0.07f, MiniShoulder = 0.12f, MiniLink = 0.33f, MiniReach = 0.17f;

        /// <summary>Coluna que sobe do chão até ao lado da mesa.</summary>
        internal static void MiniColumn(Link k)
        {
            k.On(Dark, default, X, Z, Y).Turn(32, (0, 0), (0, 0.09f), (0.016f, 0.09f), (0.018f, 0.086f), (0.03f, 0.052f), (MiniStand - 0.02f, 0.052f), (MiniStand - 0.016f, 0.075f), (MiniStand, 0.075f), (MiniStand, 0));
            k.On(Bolt, default, X, Z, Y).Bolts(4, 0.072f, 0.016f, 0.014f, 0.785f).Bolts(6, 0.064f, MiniStand, 0.01f);
            k.On(Sign, new Vector3(0, 0.25f, -0.0525f), -X, Y, -Z).Label(default, 0.05f, 0.05f, 0, Danger);
        }

        /// <summary>Base que roda, com o motor do ombro de lado.</summary>
        internal static void MiniTurret(Link k)
        {
            k.On(Grey, default, X, Z, Y).Turn(32, (0, 0.07f), (0.012f, 0.07f), (0.016f, 0.062f), (0.07f, 0.055f), (0.09f, 0.04f), (0.09f, 0));
            k.On(Dark, default, X, Z, Y).Turn(32, (0.012f, 0.071f), (0.016f, 0.071f));
            k.On(Grey, Y * MiniShoulder, Z, Y, X).Turn(28, (-0.05f, 0), (-0.05f, 0.042f), (-0.046f, 0.046f), (0.046f, 0.046f), (0.05f, 0.042f), (0.05f, 0));
            k.On(Dark, Y * MiniShoulder, Z, Y, X).Turn(24, (0.05f, 0.034f), (0.085f, 0.034f), (0.088f, 0.03f), (0.088f, 0));
            foreach (int s in Sides) k.On(Bolt, Y * MiniShoulder + X * s * 0.05f, Z, Y, X * s).Bolts(4, 0.03f, 0, 0.008f, 0.785f);
        }

        /// <summary>Um elo do braço pequeno, de y = 0 até ao eixo seguinte, com a articulação em cima.</summary>
        internal static void MiniArm(Link k)
        {
            const float l = MiniLink;
            k.On(Grey, default, X, Y, Z).Plate(Mold.Round(4, (-0.034f, 0, 0.026f), (0.034f, 0, 0.026f), (0.026f, l, 0.022f), (-0.026f, l, 0.022f)), -0.026f, 0.026f, 0.006f, 1);
            k.On(Grey, Y * l, X, Y, Z).Turn(28, (-0.034f, 0), (-0.034f, 0.036f), (-0.031f, 0.039f), (0.031f, 0.039f), (0.034f, 0.036f), (0.034f, 0));
            foreach (int s in Sides) k.On(Dark, Y * l, X, Y, Z * s).Turn(24, (0.034f, 0.026f), (0.04f, 0.026f), (0.042f, 0.022f), (0.042f, 0));
            foreach (int s in Sides) k.On(Bolt, Y * l + Z * s * 0.042f, X, Y, Z * s).Bolts(4, 0.014f, 0, 0.007f);
            k.On(Sign, new Vector3(0, l * 0.5f, 0.0262f), X, Y, Z).Label(default, 0.03f, 0.03f, 0, Danger);
            k.On(Hose, default, X, Y, Z).Pipe(0.008f, 0.03f, new Vector3(0.036f, 0.04f, 0), new Vector3(0.044f, l * 0.5f, 0), new Vector3(0.036f, l - 0.05f, 0));
        }

        /// <summary>Cabeça do braço pequeno: o motor que faz rodar a peça (bucha) ou o contraponto. A peça fica em z &gt; 0; o braço liga em z = -MiniReach.</summary>
        internal static void MiniHead(Link k, bool motor)
        {
            float back = -MiniReach;
            k.On(Dark, default, X, Y, Z).Plate(Mold.Rect(0.1f, 0.1f, 0.014f, 4), back + 0.02f, -0.044f, 0.004f, 1);
            k.On(Grey, new Vector3(0, 0, back), Y, Z, X).Turn(24, (-0.05f, 0), (-0.05f, 0.03f), (0.05f, 0.03f), (0.05f, 0));
            foreach (int s in Sides) foreach (int b in Sides) k.On(Bolt, new Vector3(s * 0.05f, b * 0.03f, -0.1f), Z, Y, X * s).Bolt(0.009f, s + b);
            if (motor)
            {
                // Motor por cima, com as alhetas, e o mancal à frente.
                k.On(Dark, new Vector3(0, 0.09f, -0.1f), X, Y, Z).Turn(28, (-0.06f, 0), (-0.06f, 0.036f), (0.04f, 0.036f), (0.045f, 0.03f), (0.045f, 0));
                if (!Mold.Rough) for (int i = 0; i < 12; i++)
                    {
                        float a = i * Mathf.PI * 2 / 12;
                        k.On(Dark, new Vector3(Mathf.Cos(a) * 0.035f, 0.09f + Mathf.Sin(a) * 0.035f, -0.1f), X, Y, Z).Plate(Mold.Rect(0.005f, 0.005f, 0), -0.055f, 0.035f);
                    }
                k.On(Dark, new Vector3(0, 0.05f, -0.1f), X, Y, Z).Plate(Mold.Rect(0.05f, 0.03f, 0.004f), -0.03f, 0.03f, 0.002f, 1);
                k.On(Steel, default, X, Y, Z).Turn(32, (-0.046f, 0.05f), (-0.044f, 0.052f), (-0.04f, 0.04f));
            }
            else
            {
                // Mola e canhão do contraponto, que encosta o ponto rotativo à peça.
                k.On(Steel, default, X, Y, Z).Turn(24, (-0.046f, 0.03f), (-0.03f, 0.03f), (-0.028f, 0.026f));
                k.On(Black, new Vector3(0.05f, 0.02f, -0.09f), Z, Y, X).Turn(12, (0, 0.006f), (0.04f, 0.006f), (0.044f, 0.01f), (0.056f, 0.01f), (0.058f, 0));
            }
            k.On(Sign, new Vector3(0.0505f, 0, -0.1f), -Z, Y, X).Label(default, 0.035f, 0.035f, 0, Danger);
        }

        /// <summary>Aparas de madeira enroladas que o torno deixa cair ao lado da mesa.</summary>
        internal static void Curls(Link k)
        {
            var rnd = new System.Random(11);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            int count = Mold.Rough ? 5 : 14, rows = Mold.Rough ? 10 : 28;
            for (int c = 0; c < count; c++)
            {
                // No chão, de um lado e do outro da mesa, e algumas em cima da travessa.
                bool up = c % 5 == 0;
                Vector3 at = up ? new Vector3(R(-0.2f, 0.2f), T - 0.055f, R(-0.42f, 0.42f)) : new Vector3(R(-0.35f, 0.45f), 0.006f, (c % 2 == 0 ? 1 : -1) * R(0.3f, 0.65f));
                float yaw = R(0, Mathf.PI), r = R(0.012f, 0.024f), length = R(0.09f, 0.2f), turns = R(2, 4), wide = R(0.012f, 0.02f);
                Vector3 a = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw)), b = Vector3.up, d = Vector3.Cross(a, b);
                var line = new Vector3[rows + 1][];
                var mids = new Vector3[rows + 1];
                for (int i = 0; i <= rows; i++)
                {
                    float t = i / (float)rows, ang = t * turns * Mathf.PI * 2;
                    Vector3 n = b * Mathf.Cos(ang) + d * Mathf.Sin(ang), mid = at + a * (t - 0.5f) * length + n * r + b * r;
                    Vector3 w = a * wide * 0.5f, h = n * 0.0007f;
                    mids[i] = mid;
                    line[i] = new[] { mid - w - h, mid + w - h, mid + w + h, mid - w + h, mid - w - h };
                }
                k.On("RealDust", default, X, Y, Z).Loft(line, p =>
                {
                    // Fora é para longe do meio da fita mais perto.
                    Vector3 best = mids[0];
                    foreach (var m in mids) if ((m - p).sqrMagnitude < (best - p).sqrMagnitude) best = m;
                    return p - best;
                });
            }
        }

        /// <summary>Bucha de três grampos, que roda com a peça.</summary>
        internal static void Jaws(Link k)
        {
            k.On(Steel, default, X, Y, Z).Turn(40, (-0.045f, 0.03f), (-0.045f, 0.064f), (-0.042f, 0.067f), (-0.014f, 0.067f), (-0.011f, 0.064f), (-0.011f, 0.015f), (-0.018f, 0.013f), (-0.018f, 0));
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3;
                Vector3 d = X * Mathf.Cos(a) + Y * Mathf.Sin(a);
                k.On(Dark, default, Vector3.Cross(Z, d), d, Z).Plate(Bar(0.012f, 0.02f, 0.06f), -0.013f, -0.004f, 0.001f, 1).Plate(Bar(0.01f, 0.026f, 0.046f), -0.005f, 0.001f, 0.001f, 1);
            }
        }

        static Vector2[] Bar(float w, float from, float to) => new[] { new Vector2(-w, from), new Vector2(w, from), new Vector2(w, to), new Vector2(-w, to) };

        // ---------- Prensa ----------

        internal static void Press(Link k)
        {
            k.On(Steel, default, X, Z, Y).Plate(Mold.Rect(0.66f, 0.66f, 0.012f), 0, 0.034f, 0.003f, 1);
            k.On(Dark, default, X, Z, Y).Turn(40, (0.034f, 0.095f), (0.05f, 0.095f), (0.053f, 0.092f), (0.053f, 0.06f), (0.072f, 0.06f), (0.074f, 0.088f), (0.086f, 0.09f), (0.11f, 0.09f), (0.114f, 0.086f), (0.114f, 0.05f), (0.13f, 0.05f))
                .Plate(Mold.Rect(0.42f, 0.42f, 0.01f), 0.13f, 0.16f, 0.003f, 1);
            foreach (int a in Sides) foreach (int b in Sides)
                {
                    // Guias, com casquilho e porca por cima da chapa.
                    Vector3 at = new Vector3(a * 0.165f, 0, b * 0.165f);
                    k.On(Steel, at, X, Z, Y).Turn(24, (0.034f, 0.024f), (0.04f, 0.026f), (0.066f, 0.026f), (0.068f, 0.021f), (0.1f, 0.021f), (0.102f, 0.026f), (0.129f, 0.026f), (0.13f, 0.02f));
                    k.On(Bolt, at, X, Z, Y).Turn(24, (0.16f, 0.03f), (0.164f, 0.03f), (0.164f, 0)).Nut(0.164f, 0.044f, 0.022f, a + b * 0.4f).Thread(0.185f, 0.2f, 0.013f);
                }
            // Cilindro hidráulico: haste cromada, corpo e tampa.
            k.On(Steel, default, X, Z, Y).Turn(36, (0.158f, 0.056f), (0.176f, 0.056f), (0.178f, 0.04f), (0.215f, 0.04f));
            k.On(Black, default, X, Z, Y).Turn(40, (0.21f, 0.052f), (0.212f, 0.062f), (0.216f, 0.066f), (0.33f, 0.066f), (0.335f, 0.061f), (0.337f, 0.05f), (0.356f, 0.048f), (0.356f, 0));
            k.On(Bolt, default, X, Z, Y).Bolts(8, 0.054f, 0.3355f, 0.01f);
            k.On(Steel, default, X, Z, Y).Turn(40, (0.225f, 0.0665f), (0.227f, 0.068f), (0.236f, 0.068f), (0.238f, 0.0665f));
            // Ligações do óleo, com os joelhos.
            foreach (var (y, z) in new[] { (0.245f, -0.022f), (0.305f, 0.022f) })
            {
                k.On(Steel, new Vector3(0.06f, y, z), Z, Y, X).Plate(Mold.Hex(0.026f, 0), 0, 0.016f, 0.001f, 1);
                k.On(Steel, default, X, Y, Z).Pipe(0.0085f, 0.02f, new Vector3(0.07f, y, z), new Vector3(0.105f, y, z), new Vector3(0.105f, 0.345f, z));
                k.On(Brass, new Vector3(0.105f, 0.345f, z), X, Z, Y).Plate(Mold.Hex(0.026f, 0.3f), -0.012f, 0.014f, 0.001f, 1);
            }
            k.On(Dark, new Vector3(0.105f, 0.362f, 0), X, Z, Y).Plate(Mold.Rect(0.05f, 0.08f, 0.012f), -0.006f, 0.02f, 0.003f, 1);
        }

        // ---------- Garra ----------

        /// <summary>Trave da garra, por cima da peça. As garras deslizam ao longo de x.</summary>
        internal static void Beam(Link k)
        {
            k.On(Alu, Y * 0.03f, Z, Y, X).Plate(Mold.Rect(0.062f, 0.044f, 0.006f), -0.36f, 0.36f, 0.002f, 1);
            foreach (int s in Sides)
            {
                // Guias de aço e topos.
                k.On(Steel, new Vector3(0, 0.03f, s * 0.031f), Z, Y, X).Plate(Mold.Rect(0.008f, 0.014f, 0.002f), -0.34f, 0.34f);
                k.On(Dark, new Vector3(s * 0.36f, 0.03f, 0), Z, Y, X * s).Plate(Mold.Rect(0.066f, 0.048f, 0.006f), 0, 0.01f, 0.002f, 1);
                k.On(Bolt, new Vector3(s * 0.37f, 0.03f, 0), Z, Y, X * s).Bolt(0.013f, s);
                foreach (float x in new[] { 0.055f, 0.085f }) foreach (int b in Sides) k.On(Bolt, new Vector3(s * x, 0.052f, b * 0.018f), X, Z, Y).Bolt(0.01f, x * 40 + b);
                // Tubos de ar para os dois lados.
                k.On("RealAir", default, X, Y, Z).Pipe(0.0045f, 0.03f, new Vector3(s * 0.04f, 0.082f, 0.02f), new Vector3(s * 0.14f, 0.1f, 0.026f), new Vector3(s * 0.2f, 0.056f, 0.026f));
                k.On(Brass, new Vector3(s * 0.2f, 0.052f, 0.026f), X, Z, Y).Plate(Mold.Hex(0.014f, 0), 0, 0.012f, 0.001f);
            }
            k.On(Alu, Y * 0.05f, X, Z, Y).Plate(Mold.Rect(0.2f, 0.062f, 0.008f), 0, 0.012f, 0.002f, 1);
            k.On(Steel, default, X, Z, Y).Turn(36, (0.06f, 0.044f), (0.074f, 0.044f), (0.076f, 0.048f), (0.1f, 0.048f), (0.102f, 0.044f), (0.102f, 0));
            k.On(Dark, default, X, Z, Y).Turn(36, (0.082f, 0.0485f), (0.084f, 0.05f), (0.092f, 0.05f), (0.094f, 0.0485f));
        }

        /// <summary>Uma das garras: a borracha encosta à peça em x = 0, e o resto fica para +x.</summary>
        internal static void Claw(Link k)
        {
            k.On(Dark, new Vector3(0.034f, 0.03f, 0), Z, Y, X).Plate(Mold.Rect(0.086f, 0.062f, 0.008f), -0.03f, 0.03f, 0.003f, 1);
            foreach (int s in Sides) foreach (int b in Sides) k.On(Bolt, new Vector3(0.034f + b * 0.017f, 0.03f, s * 0.043f), X, Y, Z * s).Bolt(0.011f, s + b);
            k.On(Alu, default, Z, Y, X).Plate(Mold.Round(3, (-0.034f, -0.31f, 0.006f), (0.034f, -0.31f, 0.006f), (0.028f, 0, 0.004f), (-0.028f, 0, 0.004f)), 0.022f, 0.038f, 0.003f, 1);
            // Nervura por fora.
            k.On(Alu, default, X, Y, Z).Plate(new[] { new Vector2(0.036f, -0.27f), new Vector2(0.046f, -0.27f), new Vector2(0.064f, -0.002f), new Vector2(0.036f, -0.002f) }, -0.005f, 0.005f, 0.001f, 1);
            Pad(k, -0.195f, -0.31f, 0.066f, 0.022f);
        }

        /// <summary>Borracha às riscas, para a peça não escorregar. Encosta em x = 0.</summary>
        static void Pad(Link k, float top, float low, float wide, float deep)
        {
            var face = Shift(Mold.Rect(wide, top - low, 0.004f, 2), 0, (top + low) / 2);
            k.On(Rubber, default, Z, Y, X).Plate(face, deep * 0.3f, deep, 0.001f);
            if (Mold.Rough) { k.On(Rubber, default, Z, Y, X).Plate(face, 0, deep * 0.4f); return; }
            int n = Mathf.Max(2, Mathf.RoundToInt((top - low) / 0.0125f));
            for (int i = 0; i < n; i++) k.On(Rubber, Y * Mathf.Lerp(low, top, (i + 0.5f) / n), Z, Y, X).Plate(Mold.Rect(wide * 0.96f, 0.0085f, 0.002f, 2), 0, deep * 0.4f, 0.0015f);
        }

        // ---------- Montagem ----------

        const float Wide = Grip.Wide * S, Thick = Grip.Thick * S;

        /// <summary>Trave da garra das montagens, com 1 de comprimento: estica conforme os dedos.</summary>
        internal static void Palm(Link k)
        {
            k.On(Alu, Y * 0.027f, Z, Y, X).Plate(Mold.Rect(Wide, 0.05f, 0.005f), -0.5f, 0.5f, 0, 1);
            foreach (int s in Sides) k.On(Steel, new Vector3(0, 0.03f, s * Wide / 2), Z, Y, X).Plate(Mold.Rect(0.005f, 0.012f, 0.001f), -0.48f, 0.48f);
        }

        internal static void PalmHub(Link k)
        {
            k.On(Dark, Y * 0.05f, X, Z, Y).Plate(Mold.Rect(0.1f, 0.072f, 0.01f), 0, 0.014f, 0.002f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, new Vector3(a * 0.04f, 0.064f, b * 0.027f), X, Z, Y).Bolt(0.009f, a + b);
            k.On(Steel, default, X, Z, Y).Turn(32, (0.06f, 0.034f), (0.074f, 0.034f), (0.076f, 0.036f), (0.112f, 0.036f), (0.114f, 0.047f), (0.116f, 0.049f), (0.13f, 0.049f), (0.13f, 0));
        }

        /// <summary>Dedo das montagens: a borracha encosta em x = 0.</summary>
        internal static void AsmFinger(Link k)
        {
            const float f = Grip.Finger * S;
            k.On(Dark, new Vector3(0.014f + Thick / 2, 0.026f, 0), Z, Y, X).Plate(Mold.Rect(Wide + 0.016f, 0.05f, 0.005f), -Thick / 2 - 0.004f, Thick / 2 + 0.004f, 0.002f, 1);
            k.On(Alu, default, Z, Y, X).Plate(Mold.Round(2, (-Wide / 2, -f, 0.004f), (Wide / 2, -f, 0.004f), (Wide / 2, 0.004f, 0.002f), (-Wide / 2, 0.004f, 0.002f)), 0.013f, 0.013f + Thick * 0.6f, 0.002f, 1);
            foreach (int s in Sides) k.On(Bolt, new Vector3(0.018f + Thick, 0.026f, s * 0.018f), Z, Y, X).Bolt(0.009f, s);
            Pad(k, -f + Grip.Pad * S, -f, Wide * 0.95f, 0.013f);
        }

        internal static void Glue(Link k)
        {
            k.On(Brass, default, X, Z, Y).Turn(24, (0, 0), (0, 0.004f), (0.05f, 0.0105f), (0.056f, 0.0135f), (0.07f, 0.0135f), (0.072f, 0.02f)).Plate(Mold.Hex(0.04f, 0.2f), 0.066f, 0.08f, 0.001f, 1);
            k.On(Steel, default, X, Z, Y).Turn(32, (0.078f, 0.022f), (0.084f, 0.046f), (0.087f, 0.048f), (0.104f, 0.048f), (0.106f, 0.044f));
            k.On("RealPaintWhite", default, X, Z, Y).Turn(32, (0.1f, 0.043f), (0.25f, 0.043f));
            k.On(Steel, default, X, Z, Y).Turn(32, (0.248f, 0.044f), (0.25f, 0.048f), (0.268f, 0.048f), (0.27f, 0.036f), (0.296f, 0.036f), (0.298f, 0.049f), (0.31f, 0.049f), (0.31f, 0));
            k.On(Sign, new Vector3(0, 0.18f, 0.0435f), X, Y, Z).Label(default, 0.04f, 0.04f, 0, Danger);
            // Três tirantes apertam o cartucho.
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2 / 3 + 0.5f;
                k.On(Steel, new Vector3(Mathf.Cos(a) * 0.0465f, 0, Mathf.Sin(a) * 0.0465f), X, Z, Y).Turn(12, (0.1f, 0.004f), (0.252f, 0.004f));
            }
        }

        internal static void Nailer(Link k)
        {
            k.On(Steel, default, X, Z, Y).Turn(20, (0, 0), (0, 0.011f), (0.004f, 0.013f), (0.05f, 0.013f), (0.054f, 0.02f), (0.07f, 0.02f));
            k.On(Dark, default, X, Z, Y).Plate(Mold.Rect(0.05f, 0.056f, 0.008f), 0.062f, 0.086f, 0.002f, 1);
            k.On(Red, default, X, Z, Y).Plate(Mold.Rect(0.088f, 0.1f, 0.02f, 4), 0.084f, 0.186f, 0.005f, 1);
            k.On(Dark, default, X, Z, Y).Turn(32, (0.184f, 0.04f), (0.188f, 0.044f), (0.198f, 0.044f), (0.2f, 0.036f), (0.216f, 0.036f), (0.218f, 0.049f), (0.23f, 0.049f), (0.23f, 0));
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, new Vector3(a * 0.044f, 0.135f + b * 0.034f, 0), Z, Y, X * a).Bolt(0.01f, a + b);
            // Carregador dos pregos, inclinado.
            Vector3 along = new Vector3(1, 0.35f, 0).normalized;
            k.On(Alu, new Vector3(0.012f, 0.05f, 0), Vector3.Cross(Z, along), Z, along).Plate(Mold.Rect(0.034f, 0.024f, 0.003f), 0, 0.15f, 0.002f, 1);
            k.On(Dark, new Vector3(0.012f, 0.05f, 0) + along * 0.15f, Vector3.Cross(Z, along), Z, along).Plate(Mold.Rect(0.04f, 0.03f, 0.005f), 0, 0.012f, 0.002f, 1);
            k.On(Sign, new Vector3(0, 0.135f, 0.0502f), X, Y, Z).Label(default, 0.05f, 0.05f, 0, Danger);
        }

        internal static void Torch(Link k)
        {
            k.On("RealCopper", default, X, Z, Y).Turn(24, (0, 0.0085f), (0, 0.011f), (0.004f, 0.0135f), (0.03f, 0.0155f), (0.07f, 0.0155f), (0.072f, 0.014f));
            k.On(Brass, default, X, Z, Y).Turn(12, (-0.004f, 0), (-0.004f, 0.0016f), (0.01f, 0.0016f), (0.01f, 0.0085f));
            k.On(Black, default, X, Z, Y).Turn(24, (0.068f, 0.0165f), (0.072f, 0.019f), (0.092f, 0.019f), (0.094f, 0.017f), (0.15f, 0.017f));
            k.On(Steel, default, X, Z, Y).Turn(28, (0.145f, 0.018f), (0.148f, 0.024f), (0.17f, 0.024f), (0.172f, 0.03f));
            k.On(Dark, default, X, Z, Y).Turn(28, (0.17f, 0.03f), (0.172f, 0.036f), (0.235f, 0.036f), (0.24f, 0.03f));
            foreach (int s in Sides) k.On(Grey, new Vector3(0, 0.205f, 0), X, Z * s, Y).Plate(Shift(Mold.Rect(0.09f, 0.03f, 0.005f), 0, 0.034f), -0.022f, 0.022f, 0.003f, 1);
            k.On(Steel, default, X, Z, Y).Turn(32, (0.235f, 0.034f), (0.275f, 0.034f), (0.277f, 0.047f), (0.279f, 0.049f), (0.29f, 0.049f), (0.29f, 0));
        }

        /// <summary>Aperto das montagens: haste e barra com 1 de comprimento, e a sapata.</summary>
        internal static void ClampPost(Link k) => k.On(Steel, default, X, Z, Y).Turn(18, (0, 0.014f), (1, 0.014f), (1, 0));
        internal static void ClampBar(Link k) => k.On(Dark, default, Z, Y, X).Plate(Mold.Rect(0.024f, 0.024f, 0.004f), -0.5f, 0.5f, 0, 1);
        internal static void ClampPad(Link k)
        {
            k.On(Dark, default, Z, Y, X).Plate(Mold.Rect(0.078f, 0.088f, 0.008f), 0.012f, 0.026f, 0.002f, 1);
            foreach (int s in Sides) k.On(Bolt, new Vector3(0.026f, s * 0.03f, 0), Z, Y, X).Bolt(0.01f, s);
            Pad(k, 0.04f, -0.04f, 0.07f, 0.012f);
        }

        // ---------- Corpo da máquina ----------

        /// <summary>Pedestal, mesa com tela de lâminas e a caleira dos cabos entre os dois.</summary>
        /// <param name="clamp">Leva o grampo: fica sem a régua onde a peça encosta.</param>
        internal static void Body(Link k, bool outlet, bool clamp = false)
        {
            RealSaw.Pedestal(k);
            // As peças do jogo chegam a ter 60 cm: a guia fica mais para fora, e não há guia onde as sobras saem.
            RealSaw.Table(k, 0.428f, outlet || clamp ? 0 : 0.33f);
            RealTread.Fixed(k, 0.424f);
            if (outlet)
            {
                // Uma chapa leva as sobras da tela até ao tapete do lado.
                k.On(Steel, new Vector3(0.461f, T - 0.001f, 0), X, Z, Y).Plate(Mold.Rect(0.07f, 0.78f, 0.003f), -0.005f, 0, 0.001f, 1);
                foreach (int s in Sides) k.On(Dark, new Vector3(0.478f, T - 0.045f, s * 0.4f), X, Y, Z * s).Plate(Mold.Rect(0.04f, 0.07f, 0.008f), 0, 0.006f, 0.001f, 1);
            }
            Tray(k, -0.785f, -0.46f, 0.37f);
            k.On(Hose, default, X, Y, Z).Pipe(0.02f, 0.06f, new Vector3(-1.1f, 0.21f, 0.305f), new Vector3(-1.1f, 0.06f, 0.31f), new Vector3(-0.96f, 0.06f, 0.27f), new Vector3(-0.96f, 0.1f, 0.19f));
        }

        /// <summary>Tampa de chapa por cima dos cabos. É onde estão pintadas as setas.</summary>
        static void Tray(Link k, float x0, float x1, float half)
        {
            float w = x1 - x0;
            k.On(Dark, new Vector3((x0 + x1) / 2, 0.29f, 0), X, Z, Y).Plate(Mold.Rect(w, half * 2, 0.006f), 0, 0.012f, 0.002f, 1);
            foreach (int s in Sides) k.On(Dark, new Vector3((x0 + x1) / 2, 0.29f, s * half), X, Y, Z * s).Plate(Shift(Mold.Rect(w, 0.05f, 0.004f), 0, -0.02f), -0.004f, 0, 0.001f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, new Vector3((x0 + x1) / 2 + a * (w / 2 - 0.025f), 0.302f, b * (half - 0.02f)), X, Z, Y).Bolt(0.012f, a + b);
        }

        /// <summary>Montagem: uma mesa estreita para cada peça e, na faixa entre as duas, a coluna do braço.</summary>
        internal static void TwoTables(Link k)
        {
            const float side = 0.262f;
            foreach (int x in new[] { 0, -1 })
            {
                k.at = X * x;
                RealSaw.Table(k, side, 0);
                RealTread.Fixed(k, side - 0.004f);
            }
            k.at = default;
            // A peça 2 também pode entrar pelo lado de fora. À frente tem um batente.
            k.On(Steel, new Vector3(-1.378f, T - 0.001f, 0), X, Z, Y).Plate(Mold.Rect(0.234f, 0.6f, 0.003f), -0.005f, 0, 0.001f, 1);
            foreach (int s in Sides) k.On(Dark, new Vector3(-1.39f, T - 0.05f, s * 0.3f), X, Y, Z * s).Plate(Mold.Rect(0.2f, 0.075f, 0.006f), 0, 0.006f, 0.001f, 1);
            k.On(Dark, new Vector3(-1, T + 0.03f, 0.45f), X, Y, Z).Plate(Mold.Rect(0.56f, 0.12f, 0.01f), 0, 0.016f, 0.003f, 1);
            k.On(Rubber, new Vector3(-1, T + 0.04f, 0.45f), X, Y, -Z).Plate(Mold.Rect(0.5f, 0.07f, 0.006f), 0, 0.012f, 0.002f);
            foreach (int s in Sides) k.On(Bolt, new Vector3(-1 + s * 0.25f, T - 0.005f, 0.466f), X, Y, Z).Bolt(0.014f, s);
            // Coluna redonda, com a mesma coroa em cima.
            Vector3 foot = RobotArm.Between;
            k.On(Dark, foot, X, Z, Y).Turn(48, (0, 0.19f), (0.014f, 0.19f), (0.016f, 0.188f), (0.016f, 0.13f), (0.02f, 0.126f), (0.5f, 0.126f), (0.504f, 0.13f), (0.506f, 0.188f), (0.508f, 0.19f), (0.534f, 0.19f), (0.537f, 0.186f),
                (0.542f, 0.172f), (0.578f, 0.164f), (0.582f, 0.168f), (0.598f, 0.168f), (0.598f, 0));
            k.On(Bolt, foot, X, Z, Y).Bolts(8, 0.16f, 0.016f, 0.02f).Bolts(12, 0.179f, 0.534f, 0.013f);
            k.On(Sign, foot + new Vector3(0, 0.33f, -0.1265f), -X, Y, -Z).Label(default, 0.08f, 0.08f, 0, Danger);
            Tray(k, -0.7f, -0.3f, 0.3f);
        }

        internal static void Sawdust(Link k) => RealSaw.Dust(k, 3200);

        /// <summary>Copo da tinta na pistola, com a tampa. A cor vem à parte.</summary>
        internal static void Cup(Link k)
        {
            k.On(Alu, default, X, Z, Y).Turn(28, (0.1f, 0.047f), (0.102f, 0.05f), (0.116f, 0.05f), (0.12f, 0.044f), (0.122f, 0.02f), (0.134f, 0.02f), (0.134f, 0));
            k.On(Steel, default, X, Z, Y).Turn(20, (-0.05f, 0.012f), (-0.02f, 0.012f), (-0.004f, 0.03f), (0, 0.046f), (0.002f, 0.046f));
        }
    }
}
