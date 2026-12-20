using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O que a tela de borracha tem de seu (ver Conceitos/tapete-2-borracha.jpg): calhas e pernas quadradas pintadas de
    /// amarelo, chumaceiras de flange verdes, rolo de apoio com mangas pretas em cada ponta e um motorredutor. A tela tem
    /// nervuras em V. O motor fica por baixo da calha e não de fora, para não entrar na célula do lado.
    /// </summary>
    public sealed partial class RealBelt
    {
        /// <summary>Meio da perna, medido do meio do tapete, e meio do veio do motor.</summary>
        const float Post = Face - 0.035f, Drive = 0.185f;

        /// <summary>Par de pernas, com as chapas que as prendem à calha e a travessa.</summary>
        void Posts(Seg g, float s)
        {
            At(g, s, out var p, out var right, out var fwd);
            var near = Near(s);
            foreach (int e in Sides)
            {
                Stamp(near, Piece("perna", PostSide), p, fwd, Vector3.up, right * e);
                foreach (int x in Sides)
                {
                    foreach (float y in new[] { Low + 0.03f, T - 0.085f }) BoltAt(g, s + x * 0.032f, e, y, Face + 0.006f, 0.019f);
                    foreach (int z in Sides) near.bolts.Stamp(Screw(0.02f), p + fwd * (x * 0.052f) + right * (e * (0.414f + more + z * 0.053f)) + Vector3.up * 0.021f, fwd, right * e, Vector3.up);
                }
            }
            Stamp(near, Piece("travessa amarela", k =>
            {
                k.galva.Axes(Vector3.up * 0.1f, Vector3.right, Vector3.up, Vector3.forward).Plate(Mold.Rect(0.036f, 0.05f, 0.005f, 2), 0.034f - Post, Post - 0.034f, 0.0008f, 1).Reset();
                k.far.Axes(Vector3.up * 0.1f, Vector3.right, Vector3.up, Vector3.forward).Plate(Mold.Rect(0.036f, 0.05f, 0.005f, 1), 0.034f - Post, Post - 0.034f).Reset();
            }), p, fwd, Vector3.up, right);
        }

        /// <summary>Uma perna, para o lado Z do tapete, que anda em X.</summary>
        static void PostSide(Set k)
        {
            Vector3 fwd = Vector3.right, side = Vector3.forward;
            k.rubber.Axes(side * 0.414f, fwd, side, Vector3.up).Plate(Mold.Rect(0.162f, 0.16f, 0.006f, 1), 0, 0.009f, 0.0015f).Reset();
            k.galva.Axes(side * 0.414f, fwd, side, Vector3.up).Plate(Mold.Rect(0.15f, 0.148f, 0.008f, 2), 0.009f, 0.021f, 0.0015f, 1);
            k.galva.Axes(side * Post, fwd, side, Vector3.up).Plate(Mold.Rect(0.072f, 0.07f, 0.01f, 3), 0.021f, Low + 0.004f, 0.001f, 1)
                // Cordão de solda à volta da perna.
                .Plate(Mold.Rect(0.082f, 0.08f, 0.014f, 2), 0.02f, 0.027f, 0.004f);
            k.galva.Axes(side * Face, fwd, Vector3.up, side)
                .Plate(Mold.Round(2, (-0.052f, Low - 0.05f, 0.005f), (0.052f, Low - 0.05f, 0.005f), (0.052f, T - 0.055f, 0.005f), (-0.052f, T - 0.055f, 0.005f)), -0.002f, 0.006f, 0.0014f, 1).Reset();
            k.far.Axes(side * Post, fwd, side, Vector3.up).Plate(Mold.Rect(0.072f, 0.07f, 0.01f, 1), 0.02f, Low).Reset();
            k.far.Axes(side * 0.414f, fwd, side, Vector3.up).Plate(Mold.Rect(0.15f, 0.148f, 0.008f, 1), 0, 0.021f).Reset();
        }

        /// <summary>O lado Z de uma ponta virada para X: chapa com a frente dobrada, chumaceira de flange e suporte do rolo de apoio.</summary>
        static void RubberEndSide(Set k)
        {
            Vector3 outward = Vector3.right, side = Vector3.forward, up = Vector3.up;
            Mold galva = k.galva, bolts = k.bolts, cast = k.cast, rubber = k.rubber, steel = k.steel;
            const float front = 0.086f, plate = 0.009f;
            var sheet = new[] { (-0.135f, Low - 0.002f, 0.005f), (front, Low - 0.002f, 0.005f), (front, Top, 0.005f), (-0.135f, Top, 0.005f) };
            k.far.Axes(side * (Face - 0.002f), outward, up, side).Plate(Mold.Round(1, sheet), 0, plate);
            galva.Axes(side * (Face - 0.002f), outward, up, side).Plate(Mold.Round(3, sheet), 0, plate, 0.0016f, 1);
            // Abas dobradas: a de cima continua a da calha, a da frente tapa a ponta do rolo.
            galva.Axes(side * 0.4125f, outward, side, up).Plate(Mold.Round(2, (-0.112f, -0.0335f, 0.002f), (front, -0.0335f, 0.006f), (front, 0.032f, 0.002f), (-0.112f, 0.032f, 0.002f)), Top - 0.0075f, Top - 0.0005f, 0.0012f, 1);
            galva.Axes(outward * (front - 0.007f) + side * 0.4245f, side, up, outward).Plate(Mold.Round(2, (-0.02f, Low, 0.006f), (0.022f, Low, 0.002f), (0.022f, Top - 0.001f, 0.002f), (-0.02f, Top - 0.001f, 0.002f)), 0, 0.0075f, 0.0012f, 1);

            Vector3 wall = side * (Face - 0.002f + plate);
            int any = 0;
            void Bolt(float x, float y, float z = 0, float size = 0.019f) => bolts.Axes(wall + outward * x + up * y + side * z, outward, up, side).Bolt(size, any++ * 1.7f);
            foreach (float y in new[] { Top - 0.032f, Low + 0.032f }) Bolt(-0.112f, y);

            // Chumaceira de flange, de ferro fundido, com quatro parafusos.
            Vector3 b = wall + up * Axis;
            cast.Axes(b, outward, up, side)
                .Plate(Mold.Round(4, (-0.05f, -0.076f, 0.022f), (0.05f, -0.076f, 0.022f), (0.05f, 0.076f, 0.022f), (-0.05f, 0.076f, 0.022f)), 0, 0.016f, 0.004f, 1)
                .Turn(28, (0.014f, 0.053f), (0.02f, 0.05f), (0.03f, 0.047f), (0.034f, 0.044f), (0.034f, 0.034f), (0.028f, 0.034f));
            rubber.Axes(b, outward, up, side).Turn(28, (0.029f, 0.0345f), (0.0325f, 0.034f), (0.0325f, 0.0255f), (0.029f, 0.0255f));
            steel.Axes(b, outward, up, side).Turn(28, (0.03f, 0.026f), (0.037f, 0.026f), (0.0385f, 0.0245f), (0.0385f, 0.018f));
            foreach (int x in Sides) foreach (int y in Sides) Bolt(x * 0.034f, Axis + y * 0.058f, 0.016f);
            bolts.Axes(b + up * 0.047f + side * 0.024f, outward, side, up).Turn(10, (-0.002f, 0.0045f), (0.005f, 0.0045f), (0.006f, 0.003f), (0.011f, 0.0036f), (0.013f, 0.002f), (0.013f, 0));

            // Chapa que segura o rolo de apoio.
            galva.Axes(side * (Face - 0.034f), outward, up, side)
                .Plate(Mold.Round(3, (-0.022f, Idle - 0.036f, 0.01f), (0.064f, Idle - 0.036f, 0.01f), (0.064f, Low + 0.004f, 0.002f), (-0.022f, Low + 0.004f, 0.002f)), 0, 0.034f, 0.0014f, 1);
            Bolt(0.021f, Idle, -0.007f, 0.022f);
            foreach (var m in new[] { galva, bolts, cast, rubber, steel, k.far }) m.Reset();
        }

        /// <summary>Altura do meio do rolo de apoio das pontas.</summary>
        const float Idle = Skin - Wrap * 2 - 0.0265f;

        /// <summary>Rolo de apoio por baixo da ponta, de aço, com duas mangas de borracha.</summary>
        static void Support(Set k)
        {
            Vector3 x = Vector3.right, up = Vector3.up, z = Vector3.forward, o = x * 0.021f + up * Idle;
            k.steel.Axes(o, x, up, z).Turn(18, (-0.41f, 0), (-0.41f, 0.02f), (0.41f, 0.02f), (0.41f, 0)).Reset();
            foreach (var (a, b) in new[] { (-0.33f, 0.12f), (0.22f, 0.3f) })
                k.rubber.Axes(o, x, up, z).Turn(18, (a, 0.019f), (a, 0.0245f), (a + 0.002f, 0.026f), (b - 0.002f, 0.026f), (b, 0.0245f), (b, 0.019f)).Reset();
        }

        /// <summary>Motorredutor pendurado na calha, com o rolo forrado que puxa a tela de volta. Um por tapete.</summary>
        void Motor(Seg g, float s)
        {
            At(g, s, out var p, out var right, out var fwd);
            var near = Near(s);
            var made = kind == ConveyorKind.Rolos ? Piece("motor sem rolo", k => MotorSide(k, false)) : Piece("motor", k => MotorSide(k, true));
            motor.Stamp(made.cast, p, fwd, Vector3.up, right);
            Stamp(near, made, p, fwd, Vector3.up, right);
            foreach (int x in Sides) foreach (float y in new[] { Low + 0.035f, T - 0.085f }) BoltAt(g, s + x * 0.05f, 1, y, Face + 0.008f, 0.019f);
        }

        static void MotorSide(Set k, bool roll)
        {
            Vector3 x = Vector3.right, up = Vector3.up, z = Vector3.forward, o = up * Drive;
            Mold cast = k.cast, bolts = k.bolts;
            // Chapa amarela aparafusada à calha, que desce até à caixa de engrenagens.
            k.galva.Axes(z * Face, x, up, z).Plate(Mold.Round(2, (-0.075f, Drive - 0.066f, 0.008f), (0.075f, Drive - 0.066f, 0.008f), (0.075f, T - 0.055f, 0.006f), (-0.075f, T - 0.055f, 0.006f)), -0.001f, 0.008f, 0.0016f, 1).Reset();
            // Caixa: corpo com cantos redondos, tampa com parafusos à volta e bujões.
            cast.Axes(o, x, up, z).Plate(Mold.Rect(0.128f, 0.112f, 0.018f, 3), 0.315f, Face, 0.004f, 1).Plate(Mold.Rect(0.118f, 0.104f, 0.016f, 3), Face + 0.007f, Face + 0.024f, 0.004f, 1)
                .Turn(28, (Face + 0.023f, 0.043f), (Face + 0.03f, 0.041f), (Face + 0.032f, 0.037f), (Face + 0.032f, 0.02f), (Face + 0.028f, 0.018f), (Face + 0.028f, 0));
            foreach (int i in Sides) foreach (int j in Sides) bolts.Axes(o + new Vector3(i * 0.048f, j * 0.041f, Face + 0.024f), x, up, z).Bolt(0.013f, i + j * 2);
            bolts.Axes(o + z * (Face + 0.028f), x, up, z).Bolt(0.018f, 0.4f);
            // Motor ao comprido do tapete, com alhetas e a tampa da ventoinha.
            var fins = new List<(float, float)> { (0.06f, 0.046f), (0.078f, 0.046f), (0.08f, 0.052f), (0.088f, 0.052f), (0.089f, 0.0405f) };
            for (int i = 0; i < 9; i++) fins.AddRange(new[] { (0.095f + i * 0.0125f, 0.041f), (0.0955f + i * 0.0125f, 0.049f), (0.1f + i * 0.0125f, 0.049f), (0.1005f + i * 0.0125f, 0.041f) });
            fins.AddRange(new[] { (0.208f, 0.041f), (0.209f, 0.0505f), (0.248f, 0.0505f), (0.256f, 0.044f), (0.256f, 0.03f), (0.252f, 0.028f), (0.252f, 0) });
            Vector3 m = o + z * 0.4f;
            cast.Axes(m, up, z, x).Turn(22, fins.ToArray());
            // Caixa de ligações, virada para fora.
            cast.Axes(m + x * 0.148f, x, up, z).Plate(Mold.Rect(0.066f, 0.056f, 0.006f, 2), 0.03f, 0.066f, 0.003f, 1);
            foreach (int i in Sides) bolts.Axes(m + new Vector3(0.148f + i * 0.024f, i * 0.019f, 0.066f), x, up, z).Bolt(0.008f, i);
            // Veio e rolo forrado de borracha, encostado à tela por baixo.
            k.steel.Axes(o, x, up, z).Turn(16, (-0.43f, 0), (-0.43f, 0.013f), (0.318f, 0.013f));
            if (roll) k.rubber.Axes(o, x, up, z).Turn(24, (-0.375f, 0.012f), (-0.375f, 0.058f), (-0.372f, 0.061f), (0.277f, 0.061f), (0.28f, 0.058f), (0.28f, 0.012f));
            // Do outro lado o veio roda num apoio amarelo.
            k.galva.Axes(-z * Face, x, up, -z).Plate(Mold.Round(2, (-0.04f, Drive - 0.035f, 0.02f), (0.04f, Drive - 0.035f, 0.02f), (0.04f, T - 0.12f, 0.006f), (-0.04f, T - 0.12f, 0.006f)), -0.001f, 0.007f, 0.0014f, 1);
            foreach (var l in new[] { k.galva, bolts, cast, k.rubber, k.steel }) l.Reset();
        }
    }
}
