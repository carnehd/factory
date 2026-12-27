using System.Collections.Generic;
using UnityEngine;
using On = Factory.RealGrab.On;
using static Factory.RealFit;
using static Factory.RealLift;

namespace Factory
{
    /// <summary>
    /// Forno de vidro de passar: a areia entra por trás (-X) e a peça sai pela frente (+X). Dos lados não entra nem sai nada e tudo
    /// fica dentro da célula, por isso encostam-se uns aos outros, de metro a metro. É a cuba e o molde do forno de hoje
    /// (RealFurnace), já com as alturas que ele tem no jogo. Ocupa as mesmas duas células: x = 0 com o molde e x = -1 com a areia.
    /// As metades do molde são iguais às de hoje: no jogo usam-se as dele (MoldForm), aqui há só peças redondas para mostrar.
    /// Só depende de Mold.
    /// </summary>
    public static class RealKiln
    {
        /// <summary>Fundo do molde, vigas que seguram a cuba, bico por onde o vidro cai e altura do braço do sopro.</summary>
        public const float Floor = T + 0.0095f, Beam = T + 1.335f, Tip = T + 0.745f, Blow = T + 0.72f, Roof = T + 0.47f;
        /// <summary>Barras que guiam as metades, e fusos que as levantam.</summary>
        public const float Guide = 0.393f, Rail = 0.465f;
        /// <summary>Quanto o prato recua, quanto a porta sobe e quanto o braço do sopro recua.</summary>
        public const float DishBack = 0.68f, DoorUp = 0.62f, BlowBack = 0.42f;
        /// <summary>A caixa de areia: até onde entra, quanto sobe para passar por cima do prato, e onde rodam as abas da entrada.</summary>
        public const float SandIn = -0.83f, SandUp = 0.0135f, FlapX = Rear + 0.008f, FlapZ = 0.308f, FlapWide = 0.302f;
        public const int Buckets = 5, Rolls = 4;
        /// <summary>Altura do tapete.</summary>
        public const float T0 = T;
        const float Seat = Beam + 0.03f, Front = -0.52f, Rear = -1.43f, Px = 0.45f, Post = -1.465f;
        const string Mould = "RealMould", Clay = "RealClay", Shaft = "RealRoll", Metal = "RealSteel", Frame = "RealFrame", Grey = "RealCabinet", Brass = "RealBrass", Pane = "RealPane", Iron = "RealIron", Hot = "RealHeater", Sand = "RealSand";

        /// <summary>A altura que cada coisa da cuba tem no jogo, para o forno caber debaixo do nível de cima.</summary>
        static float Up(float y)
        {
            float q = y - Seat;
            return y - 0.07f * Mathf.InverseLerp(0.09f, 0.195f, q) - 0.07f * Mathf.InverseLerp(0.373f, 0.45f, q);
        }

        static void Span(On k, string m, Vector3 a, Vector3 b, float bevel = 0.002f, float worn = 0.6f)
        {
            Vector3 c = (a + b) / 2, d = b - a;
            k(m, V(c.x, a.y, c.z), X, Z, Y).Plate(Mold.Rect(d.x, d.z, bevel * 1.5f, 1), 0, d.y, bevel, worn);
        }

        static void Tube(On k, Vector3 a, Vector3 b, float w = 0.06f)
        {
            Vector3 d = (b - a).normalized;
            At(k, Frame, a, d).Plate(Oblong(w, w, w * 0.13f), 0, (b - a).magnitude, 0.0012f, 0.8f);
        }

        /// <summary>O mesmo molde, rodado à volta de Y e levado para at.</summary>
        static On Turned(On k, float turn, Vector3 at)
        {
            var q = Quaternion.Euler(0, turn, 0);
            return (m, o, x, y, z) => k(m, at + q * o, q * x, q * y, q * z);
        }

        static void Flange(On k, Vector3 p, Vector3 d, float r, int bolts = 6)
        {
            float o = r + Mathf.Max(0.014f, r * 0.45f);
            var m = At(k, Metal, p, d);
            m.Turn(28, (-0.009f, r), (-0.009f, o - 0.001f), (-0.008f, o), (-0.001f, o), (-0.001f, o - 0.002f), (0.001f, o - 0.002f), (0.001f, o), (0.008f, o), (0.009f, o - 0.001f), (0.009f, r));
            if (!Mold.Rough) At(k, RealFit.Bolt, p, d).Bolts(bolts, (r + o) / 2 + 0.001f, 0.009f, 0.009f);
        }

        // ---------- O que está parado ----------

        public static void Body(On k)
        {
            Stand(k);
            Bed(Turned(k, 90, default));
            Crucible(k);
            Housing(k);
            Feed(k);
            Rails(k);
            Oil(k);
            Gauge(k);
            Desk(k);
            foreach (int s in Sides)
            {
                // Guias do braço do sopro.
                Tube(k, V(-Px, Blow, s * 0.06f), V(-Px, Blow, s * 0.435f), 0.04f);
                k(Black, V(-0.53f, Blow, s * 0.042f), X, Y, Z).Plate(Mold.Rect(0.12f, 0.05f, 0.005f), -0.012f, 0.012f, 0.002f, 1);
                k(Black, V(-0.53f, Blow + s * 0.029f, 0), X, Z, Y).Plate(Mold.Rect(0.12f, 0.108f, 0.005f), -0.006f, 0.006f, 0.002f, 1);
            }
        }

        static void Stand(On k)
        {
            foreach (int s in Sides)
            {
                foreach (float x in new[] { Px, -Px, Post })
                {
                    float high = x == Post ? Roof + 0.055f : Up(2.3f);
                    Tube(k, V(x, 0.01f, s * Rail), V(x, high, s * Rail));
                    k(Frame, V(x, 0, s * Rail), X, Z, Y).Plate(Mold.Rect(0.069f, 0.069f, 0.004f), 0, 0.01f, 0.0015f, 1).Plate(Mold.Rect(0.05f, 0.05f, 0.004f), high, high + 0.004f, 0.001f);
                    k(RealFit.Bolt, V(x - 0.05f * Mathf.Sign(x), 0, s * (Rail - 0.06f)), X, Z, Y).Plate(Mold.Rect(0.06f, 0.06f, 0.004f), 0, 0.008f, 0.0015f).Bolt(0.02f, x * 3 + s);
                }
                foreach (float y in new[] { 0.1f, 0.3f }) Tube(k, V(Post + 0.03f, y, s * Rail), V(Px - 0.03f, y, s * Rail), y < 0.2f ? 0.056f : 0.04f);
                Tube(k, V(-Px + 0.03f, Beam, s * Rail), V(Px - 0.03f, Beam, s * Rail));
                Tube(k, V(Post + 0.03f, Roof + 0.03f, s * Rail), V(-Px - 0.03f, Roof + 0.03f, s * Rail), 0.05f);
                // De onde saem as mangueiras das metades.
                Tube(k, V(-0.49f, 1.38f, s * 0.26f), V(-0.49f, 1.38f, s * 0.44f), 0.036f);
                foreach (float z in new[] { 0.3f, 0.35f }) k(Brass, V(-0.478f, 1.364f, s * z), X, Z, -Y).Plate(Mold.Hex(0.02f, 0), -0.002f, 0.01f, 0.001f, 1);
                foreach (int e in Sides)
                {
                    Vector3 o = V(e * Px, Beam - 0.03f, s * Rail), into = X * -e;
                    k(Frame, o + into * 0.03f, into, -Y, Z).Plate(Mold.Round(2, (0, 0, 0), (0.1f, 0, 0.004f), (0.1f, 0.02f, 0.004f), (0.02f, 0.1f, 0.004f), (0, 0.1f, 0.004f)), -0.005f, 0.005f, 0.001f, 1);
                    // Calha dos fusos: mancal em baixo e motor em cima.
                    o = V(e * Guide, 0, s * Rail);
                    k(Black, o + Y * (T + 0.003f), X, Z, Y).Plate(Mold.Rect(0.05f, 0.052f, 0.006f), 0, 0.022f, 0.002f, 1);
                    k(Black, o + Y * (Beam + 0.03f), X, Z, Y).Plate(Mold.Rect(0.052f, 0.058f, 0.006f), 0, 0.02f, 0.002f, 1).Turn(24, (0.02f, 0.025f), (0.13f, 0.025f), (0.134f, 0.021f), (0.134f, 0));
                    if (!Mold.Rough) for (int i = 0; i < 5; i++) k(Black, o + Y * (Beam + 0.06f + i * 0.017f), X, Z, Y).Turn(24, (0, 0.025f), (0, 0.028f), (0.006f, 0.028f), (0.006f, 0.025f));
                }
            }
            foreach (float x in new[] { Px, -Px, Post })
            {
                Tube(k, V(x, 0.1f, -Rail + 0.03f), V(x, 0.1f, Rail - 0.03f), 0.056f);
                if (x == Post) { Tube(k, V(x, Roof + 0.03f, -Rail + 0.03f), V(x, Roof + 0.03f, Rail - 0.03f), 0.05f); continue; }
                Tube(k, V(x, Beam, -Rail + 0.03f), V(x, Beam, Rail - 0.03f));
                Tube(k, V(x, Up(2.25f), -Rail + 0.03f), V(x, Up(2.25f), Rail - 0.03f), 0.04f);
            }
            // Chapas amarelas aparafusadas aos cantos da frente. Em cima ficam mais altas do que hoje, para a porta caber entre elas.
            foreach (int s in Sides)
                foreach (var (low, high) in new[] { (0.02f, 0.17f), (0.26f, 0.44f), (1.7f, 1.87f) })
                {
                    float mid = (low + high) / 2, tall = high - low;
                    k(Yellow, V(0.48f, mid, s * 0.46f), Z, Y, X).Plate(Mold.Rect(0.076f, tall, 0.006f), 0, 0.006f, 0.0015f, 1);
                    k(Yellow, V(0.448f, mid, s * 0.495f), X, Y, Z * s).Plate(Mold.Rect(0.076f, tall, 0.006f), -0.002f, 0.003f, 0.001f, 1);
                    foreach (int e in Sides)
                    {
                        k(RealFit.Bolt, V(0.486f, mid + e * (tall / 2 - 0.026f), s * 0.455f), Z, Y, X).Bolt(0.017f, mid * 9 + e);
                        k(RealFit.Bolt, V(0.44f, mid + e * (tall / 2 - 0.026f), s * 0.4935f), X, Y, Z * s).Plate(Mold.Hex(0.017f, e), 0, 0.006f, 0.001f, 1);
                    }
                }
            // Paragem de emergência no poste da frente, à mão de quem lá está.
            Box(k, Yellow, V(0.484f, 1, -Rail), 0.008f, 0.1f, 0.056f, 0.003f, 1);
            At(k, Red, V(0.488f, 1.012f, -Rail), X).Turn(24, (0, 0.009f), (0.003f, 0.009f), (0.004f, 0.017f), (0.008f, 0.0175f), (0.011f, 0.012f), (0.0115f, 0));
        }

        /// <summary>A cama do tapete, a andar para +Z: quem a chama roda-a para a frente do forno.</summary>
        static void Bed(On k)
        {
            foreach (int s in Sides)
            {
                foreach (int e in Sides) k(Shaft, V(s * 0.402f, T - 0.075f, e * 0.2485f), Z, Y, X * s).Plate(Mold.Rect(0.494f, 0.135f, 0.006f), -0.004f, 0.004f, 0.0012f, 1);
                for (int i = 0; i < 6; i++)
                    foreach (int e in Sides) k(RealFit.Bolt, V(s * 0.406f, T - 0.075f + e * 0.045f, -0.43f + i * 0.172f), Z, Y, X * s).Bolt(0.014f, i + e);
                foreach (int e in Sides) k(Black, V(s * 0.4f, T - 0.047f, e * 0.45f), Z, Y, X * s).Turn(24, (-0.02f, 0.034f), (0.01f, 0.034f), (0.014f, 0.026f), (0.016f, 0.018f), (0.016f, 0));
            }
            Span(k, "RealBed", V(-0.385f, T - 0.022f, -0.41f), V(0.385f, T - 0.012f, 0.41f));
            foreach (float z in new[] { -0.28f, 0, 0.28f }) Span(k, Frame, V(-0.395f, T - 0.06f, z - 0.015f), V(0.395f, T - 0.022f, z + 0.015f));
            foreach (float z in new[] { -0.3f, 0.3f }) Span(k, Frame, V(-0.45f, 0.285f, z - 0.02f), V(0.45f, 0.318f, z + 0.02f));
        }

        static void Crucible(On k)
        {
            const float low = Seat, r = 0.37f;
            float H(float y) => Up(low + y);
            // Prato de ferro em cima das vigas, e a cuba de barro, um pouco torta.
            k(Black, default, X, Z, Y).Turn(64, (low, 0.12f), (low, 0.412f), (low + 0.004f, 0.416f), (low + 0.02f, 0.416f), (low + 0.024f, 0.412f), (low + 0.024f, 0.3f)).Bolts(16, 0.398f, low + 0.024f, 0.016f, 0.1f);
            k(Clay, default, -X, -Z, Y).Turn(72, (low + 0.02f, r - 0.006f), (H(0.1f), r + 0.001f), (H(0.2f), r - 0.002f), (H(0.32f), r + 0.002f), (H(0.43f), r - 0.001f), (H(0.52f), r - 0.004f), (H(0.535f), r - 0.016f), (H(0.537f), r - 0.05f));
            foreach (float y in new[] { 0.034f, H(0.235f) - low, H(0.452f) - low })
            {
                k(Black, default, X, Z, Y).Turn(72, (low + y, r), (low + y, r + 0.009f), (low + y + 0.002f, r + 0.011f), (low + y + 0.046f, r + 0.011f), (low + y + 0.048f, r + 0.009f), (low + y + 0.048f, r));
                if (Mold.Rough) continue;
                const float a = 0.95f;
                Vector3 d = V(Mathf.Cos(a), 0, Mathf.Sin(a)), w = Vector3.Cross(Y, d);
                foreach (int s in Sides) k(Black, d * (r + 0.024f) + w * (s * 0.02f) + Y * (low + y + 0.024f), d, Y, w).Plate(Mold.Rect(0.03f, 0.044f, 0.004f), -0.003f, 0.003f, 0.001f, 1);
                k(RealFit.Bolt, d * (r + 0.028f) - w * 0.036f + Y * (low + y + 0.024f), d, Y, w).Thread(0, 0.072f, 0.005f).Nut(0.05f, 0.016f, 0.009f).Nut(0.006f, 0.016f, 0.008f);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 4;
                Vector3 d = V(Mathf.Cos(a), 0, Mathf.Sin(a)), w = Vector3.Cross(Y, d);
                k(Black, d * (r + 0.009f) + Y * ((low + 0.033f + H(0.503f)) / 2), w, Y, d).Plate(Mold.Rect(0.042f, H(0.503f) - low - 0.033f, 0.004f), 0, 0.011f, 0.0015f, 1);
                foreach (float y in new[] { 0.058f, H(0.259f) - low, H(0.476f) - low }) foreach (int s in Sides) k(RealFit.Bolt, d * (r + 0.02f) + w * (s * 0.011f) + Y * (low + y), w, Y, d).Bolt(0.011f, i + s);
            }
            k(Iron, default, X, Z, Y).Turn(64, (H(0.53f), 0.3f), (H(0.53f), 0.352f), (H(0.575f), 0.356f), (H(0.58f), 0.364f), (H(0.588f), 0.364f), (H(0.592f), 0.358f), (H(0.592f), 0.335f), (H(0.575f), 0.33f), (H(0.57f), 0.12f), (H(0.6f), 0.1f), (H(0.6f), 0));
            // Visor redondo na frente.
            Vector3 port = V(0, Up(2.1f), 0);
            k(Iron, port, Z, Y, X).Turn(40, (0.35f, 0.084f), (0.386f, 0.084f), (0.39f, 0.08f), (0.39f, 0.054f), (0.386f, 0.046f), (0.38f, 0.046f)).Bolts(8, 0.067f, 0.39f, 0.013f, 0.2f);
            k(Pane, port, Z, Y, X).Turn(32, (0.4005f, 0.05f), (0.402f, 0.046f), (0.402f, 0));
            k(Shaft, port, Z, Y, X).Turn(32, (0.39f, 0.055f), (0.403f, 0.055f), (0.405f, 0.051f), (0.403f, 0.046f), (0.39f, 0.046f));
            // Bico: um cone comprido, para as metades do molde subirem dos lados dele.
            k(Clay, default, -X, -Z, Y).Turn(48, (Tip, 0.04f), (Tip, 0.05f), (Tip + 0.006f, 0.054f), (Tip + 0.2f, 0.07f), (Tip + 0.42f, 0.09f), (Tip + 0.51f, 0.101f), (Tip + 0.52f, 0.112f), (low - 0.02f, 0.235f), (low + 0.002f, 0.25f));
            foreach (float y in new[] { 0.045f, 0.4f })
            {
                float q = Mathf.Lerp(0.0555f, 0.09f, y / 0.42f);
                k(Black, default, X, Z, Y).Turn(40, (Tip + y, q), (Tip + y, q + 0.006f), (Tip + y + 0.024f, q + 0.008f), (Tip + y + 0.024f, q));
            }
            foreach (int a in Sides) foreach (int b in Sides)
            {
                k(RealFit.Bolt, V(a * 0.3f, Beam - 0.03f, b * Rail), X, Z, -Y).Bolt(0.024f, a + b);
                k(Shaft, V(a * 0.3f, Beam + 0.03f, b * 0.45f), X, Z, Y).Turn(16, (0, 0.013f), (0.03f, 0.013f), (0.03f, 0));
            }
        }

        /// <summary>Caixa fechada onde a areia entra, aberta só por trás, com a mesa que passa por cima do prato recuado.</summary>
        static void Housing(On k)
        {
            const float w = 0.36f, low = T - 0.035f;
            float mid = (low + Roof) / 2, tall = Roof - low;
            foreach (int s in Sides)
            {
                foreach (int e in Sides) k(Grey, V((Front + Rear) / 2 + e * 0.2285f, mid, s * w), X, Y, Z * s).Plate(Mold.Rect(0.452f, tall, 0.006f), -0.004f, 0.004f, 0.0015f, 1);
                for (int i = 0; i < 6; i++) foreach (int e in Sides) k(RealFit.Bolt, V(Mathf.Lerp(Rear + 0.03f, Front - 0.03f, i / 5f), mid + e * 0.2f, s * (w + 0.004f)), X, Y, Z * s).Bolt(0.013f, i + e);
                k(Yellow, V(Rear, mid, s * 0.341f), Z, Y, -X).Plate(Mold.Rect(0.046f, tall, 0.004f), -0.004f, 0.006f, 0.0012f, 1);
                for (int i = 0; i < 5; i++) k(RealFit.Bolt, V(Rear - 0.006f, mid + (i - 2) * 0.11f, s * 0.345f), Z, Y, -X).Bolt(0.011f, i);
                // Calhas dos rolos da entrada e apoio da mesa.
                Span(k, Metal, V(-1.49f, T - 0.06f, s * 0.306f - 0.006f), V(-1.235f, T - 0.006f, s * 0.306f + 0.006f), 0.001f, 1);
                Span(k, Metal, V(-1.225f, T - 0.02f, s * 0.343f - 0.012f), V(-0.54f, T + 0.0115f, s * 0.343f + 0.012f), 0.001f, 1);
            }
            Span(k, Grey, V(Rear, Roof - 0.004f, -w), V(Front + 0.006f, Roof + 0.006f, w), 0.002f, 1);
            k(Yellow, V(Rear, Roof - 0.022f, 0), Z, Y, -X).Plate(Mold.Rect(0.64f, 0.044f, 0.004f), -0.004f, 0.006f, 0.0012f, 1);
            for (int i = 0; i < 7; i++) k(RealFit.Bolt, V(Rear - 0.006f, Roof - 0.018f, -0.27f + i * 0.09f), Z, Y, -X).Bolt(0.011f, i);
            // Parede da frente, com a fresta por onde passa o prato.
            k(Grey, V(Front, (T + 0.03f + Roof) / 2, 0), Z, Y, X).Plate(Mold.Rect(w * 2, Roof - T - 0.03f, 0.004f), -0.004f, 0.004f, 0.0012f, 1);
            Span(k, Metal, V(-1.225f, T + 0.0115f, -0.33f), V(-0.54f, T + SandUp - 0.0002f, 0.33f), 0.0004f, 1);
            // Cilindro que empurra o prato, por baixo da mesa.
            foreach (float x in new[] { -1.225f, -0.513f }) Span(k, Black, V(x - 0.012f, T - 0.13f, -0.036f), V(x + 0.012f, T - 0.082f, 0.036f), 0.003f, 1);
            Rod(k, Alu, V(-1.22f, T - 0.106f, 0), V(-0.515f, T - 0.106f, 0), 0.017f, 20);
            foreach (float x in new[] { -1.225f, -0.513f }) Tube(k, V(x, T - 0.145f, -0.445f), V(x, T - 0.145f, 0.445f), 0.03f);
            RealFit.Label(k, Sign, V(Rear - 0.0066f, Roof - 0.1f, 0.341f), -X, 0.04f, 0.04f, Danger);
        }

        /// <summary>Elevador da areia por cima da caixa, com a janela dos baldes virada para trás, parafuso sem-fim, ar e gás.</summary>
        static void Feed(On k)
        {
            const float x0 = -1.45f, x1 = -1.25f, w = 0.15f, a = 1.36f, b = 1.7f, mid = (x0 + x1) / 2;
            float high = Up(2.46f), c = (Roof + high) / 2, tall = high - Roof;
            k(Galva, V(x1, c, 0), Z, Y, X).Plate(Mold.Rect(w * 2, tall, 0.004f), -0.003f, 0.001f, 0.001f, 1);
            foreach (int s in Sides) k(Galva, V(mid, c, s * w), X, Y, Z * s).Plate(Mold.Rect(x1 - x0, tall, 0.004f), -0.003f, 0.001f, 0.001f, 1);
            foreach (var (p, q) in new[] { (Roof, a), (b, high) }) k(Galva, V(x0, (p + q) / 2, 0), Z, Y, -X).Plate(Mold.Rect(w * 2, q - p, 0.004f), -0.003f, 0.001f, 0.001f, 1);
            foreach (int s in Sides) k(Galva, V(x0, (a + b) / 2, s * 0.109f), Z, Y, -X).Plate(Mold.Rect(0.082f, b - a, 0.001f), -0.003f, 0.001f);
            k(Pane, V(x0, (a + b) / 2, 0), Z, Y, -X).Plate(Mold.Rect(0.137f, b - a, 0), -0.002f, 0);
            foreach (int s in Sides)
            {
                k(Frame, V(x0, (a + b) / 2, s * 0.074f), Z, Y, -X).Plate(Mold.Rect(0.016f, b - a + 0.03f, 0.003f), 0.001f, 0.007f, 0.001f, 1);
                k(Frame, V(x0, s > 0 ? b + 0.007f : a - 0.007f, 0), Z, Y, -X).Plate(Mold.Rect(0.132f, 0.016f, 0.003f), 0.001f, 0.007f, 0.001f, 1);
                for (int i = 0; i < 4; i++) k(RealFit.Bolt, V(x0 - 0.007f, Mathf.Lerp(a, b, (i + 0.5f) / 4), s * 0.074f), Z, Y, -X).Bolt(0.008f, i);
            }
            // Corrente que leva os baldes, atrás deles.
            Span(k, Black, V(-1.336f, Roof + 0.01f, -0.02f), V(-1.332f, high, 0.02f), 0.0005f, 1);
            foreach (float y in new[] { 1.1f, Up(1.95f), high - 0.012f })
                foreach (int s in Sides)
                {
                    k(Galva, V(mid, y, s * (w + 0.008f)), X, Y, Z * s).Plate(Mold.Rect(x1 - x0 + 0.028f, 0.03f, 0.002f), -0.009f, 0.004f, 0.001f, 1);
                    for (int i = -1; i <= 1; i++) k(RealFit.Bolt, V(mid + i * 0.075f, y, s * (w + 0.012f)), X, Y, Z * s).Bolt(0.011f, i + y);
                }
            // Cabeça do elevador, com o motor.
            Span(k, Galva, V(x0 - 0.01f, high, -w - 0.01f), V(x1 + 0.01f, high + 0.16f, w + 0.01f), 0.004f, 1);
            k(Black, V(mid, high + 0.09f, w + 0.01f), X, Y, Z).Plate(Mold.Rect(0.11f, 0.11f, 0.01f), 0, 0.05f, 0.003f, 1).Turn(28, (0.05f, 0.048f), (0.19f, 0.048f), (0.196f, 0.04f), (0.196f, 0));
            if (!Mold.Rough) for (int i = 0; i < 7; i++) k(Black, V(mid, high + 0.09f, w + 0.072f + i * 0.017f), X, Y, Z).Turn(28, (0, 0.048f), (0, 0.055f), (0.006f, 0.055f), (0.006f, 0.048f));

            // Tubo do sem-fim, e a descida para a cuba.
            float y0 = high + 0.075f;
            At(k, Shaft, V(x1 + 0.01f, y0, 0), X).Turn(36, (0, 0.055f), (1.4f, 0.055f), (1.404f, 0.05f), (1.404f, 0));
            foreach (float x in new[] { x1 + 0.03f, -0.62f, 0.055f }) Flange(k, V(x, y0, 0), X, 0.055f, 8);
            At(k, Shaft, V(0, y0, 0), -Y).Turn(32, (0.03f, 0.048f), (0.155f, 0.048f));
            Flange(k, V(0, y0 - 0.085f, 0), Y, 0.048f, 8);
            k(Black, V(0.164f, y0, 0), Z, Y, X).Plate(Mold.Rect(0.1f, 0.1f, 0.01f), 0, 0.05f, 0.003f, 1).Turn(28, (0.05f, 0.045f), (0.2f, 0.045f), (0.206f, 0.038f), (0.206f, 0));
            if (!Mold.Rough) for (int i = 0; i < 7; i++) k(Black, V(0.236f + i * 0.017f, y0, 0), Z, Y, X).Turn(28, (0, 0.045f), (0, 0.052f), (0.006f, 0.052f), (0.006f, 0.045f));
            foreach (int s in Sides) Tube(k, V(-Px, Up(2.27f), s * 0.09f), V(-Px, y0 - 0.02f, s * 0.09f), 0.03f);
            At(k, Galva, V(-Px, y0, 0), X).Turn(32, (-0.018f, 0.055f), (-0.018f, 0.061f), (0.018f, 0.061f), (0.018f, 0.055f));
            k(Galva, V(-Px, y0 - 0.02f, 0), X, Z, Y).Plate(Mold.Rect(0.034f, 0.22f, 0.003f), -0.004f, 0.004f, 0.001f, 1);

            // Ventilador em cima da caixa e o tubo de ar até à cuba.
            Vector3 fan = V(-0.76f, Roof + 0.125f, 0.2f);
            float air = Up(2.12f), z0 = 0.262f;
            Span(k, Frame, V(-1.03f, Roof + 0.006f, 0.12f), V(-0.7f, Roof + 0.018f, 0.28f), 0.002f, 1);
            Span(k, Frame, V(-0.785f, Roof + 0.018f, 0.15f), V(-0.735f, Roof + 0.05f, 0.25f), 0.002f, 1);
            At(k, "RealMotorBlue", fan, X).Turn(40, (-0.036f, 0), (-0.036f, 0.092f), (-0.032f, 0.096f), (0.032f, 0.096f), (0.036f, 0.092f), (0.036f, 0.05f), (0.05f, 0.045f), (0.05f, 0.036f), (0.03f, 0.034f), (0.03f, 0)).Bolts(8, 0.082f, 0.036f, 0.009f);
            Motor(k, "RealMotorBlue", "RealGrilleBlue", fan - X * 0.14f, -X, 0.055f, 0.2f, 0.107f);
            k(Shaft, default, X, Y, Z).Pipe(0.034f, 0.07f, V(fan.x, fan.y, z0), V(fan.x, air, z0), V(-0.24f, air, z0));
            foreach (float y in new[] { 1.17f, 1.7f }) Flange(k, V(fan.x, y, z0), Y, 0.034f, 8);
            Flange(k, V(-0.52f, air, z0), X, 0.034f, 8);
            Valve(k, V(fan.x, 1.44f, z0), 0.034f);
            // Tubo do gás, mais fino, com válvula automática.
            k(Brass, default, X, Y, Z).Pipe(0.014f, 0.04f, V(-0.6f, Roof + 0.006f, -0.31f), V(-0.6f, Up(2), -0.31f), V(-0.6f, Up(2), -0.2f), V(-0.3f, Up(2), -0.2f));
            Box(k, Brass, V(-0.6f, 1.5f, -0.31f), 0.044f, 0.06f, 0.044f, 0.006f, 1);
            Box(k, Black, V(-0.6f, 1.5f, -0.375f), 0.07f, 0.09f, 0.08f, 0.01f, 0.7f);
            Box(k, Red, V(-0.6f, 1.552f, -0.375f), 0.03f, 0.014f, 0.03f, 0.004f, 0.4f);
            foreach (float y in new[] { 1.1f, 1.72f }) Flange(k, V(-0.6f, y, -0.31f), Y, 0.014f);
            Wire(k, 0.006f, 0.03f, V(-0.64f, 1.5f, -0.375f), V(-0.7f, 1.5f, -0.375f), V(-0.7f, Roof + 0.04f, -0.375f), V(-1.3f, Roof + 0.02f, -0.375f), V(-1.38f, Roof + 0.02f, -0.36f));
        }

        static void Valve(On k, Vector3 p, float r)
        {
            At(k, Brass, p, Y).Turn(28, (-0.05f, r), (-0.05f, r + 0.008f), (-0.034f, r + 0.008f), (-0.026f, r + 0.014f), (0.026f, r + 0.014f), (0.034f, r + 0.008f), (0.05f, r + 0.008f), (0.05f, r));
            At(k, Metal, p + X * (r + 0.01f), X).Turn(14, (0, 0.012f), (0.018f, 0.012f), (0.018f, 0));
            k(Yellow, p + X * (r + 0.03f), Z, Y, X).Plate(Mold.Round(3, (-0.012f, -0.012f, 0.004f), (0.012f, -0.012f, 0.004f), (0.012f, 0.13f, 0.008f), (-0.012f, 0.13f, 0.008f)), -0.003f, 0.003f, 0.001f, 1);
        }

        /// <summary>Calhas por onde a porta sobe, por dentro dos postes da frente, e o resguardo fixo por cima dela.</summary>
        static void Rails(On k)
        {
            const float low = 1.125f, high = 1.665f, x = 0.4865f, end = 0.47f;
            foreach (int s in Sides)
            {
                Span(k, Alu, V(0.437f, T + 0.014f, s * 0.4245f - 0.009f), V(0.473f, Beam - 0.031f, s * 0.4245f + 0.009f), 0.002f, 1);
                Span(k, Black, V(0.449f, T + 0.03f, s * 0.415f - 0.001f), V(0.461f, Beam - 0.04f, s * 0.415f + 0.001f), 0.0003f, 0);
            }
            foreach (float y in new[] { low, high }) At(k, Shaft, V(x, y, -end), Z).Turn(16, (0, 0), (0, 0.0085f), (end * 2, 0.0085f), (end * 2, 0));
            foreach (float z in new[] { -end, end }) At(k, Shaft, V(x, low, z), Y).Turn(16, (0, 0.0085f), (high - low, 0.0085f));
            foreach (int s in Sides)
                foreach (float y in new[] { low, high }) Corner(k, V(x + 0.004f, y + (y == low ? 0.02f : -0.02f), s * (end - 0.014f)));
        }

        static void Corner(On k, Vector3 p)
        {
            k(Yellow, p, Z, Y, X).Plate(Mold.Rect(0.05f, 0.062f, 0.006f), 0, 0.005f, 0.0012f, 1);
            if (!Mold.Rough) foreach (int s in Sides) k(RealFit.Bolt, p + V(0.0045f, s * 0.018f, 0), Z, Y, X).Turn(12, (0, 0.006f), (0.002f, 0.0055f), (0.003f, 0.003f), (0.003f, 0));
        }

        /// <summary>O vidro do resguardo de cima. À parte, para não fazer sombra.</summary>
        public static void GuardPane(On k) => Span(k, "RealGuard", V(0.485f, 1.125f, -0.47f), V(0.488f, 1.665f, 0.47f), 0, 0);

        const float DoorX = 0.455f, DoorLow = T + 0.027f, DoorHigh = 1.105f, DoorZ = 0.4f;
        /// <summary>A porta por onde a peça sai, fechada. Sobe DoorUp.</summary>
        public static void Door(On k)
        {
            foreach (float y in new[] { DoorLow, DoorHigh }) At(k, Shaft, V(DoorX, y, -DoorZ), Z).Turn(16, (0, 0), (0, 0.0085f), (DoorZ * 2, 0.0085f), (DoorZ * 2, 0));
            foreach (int s in Sides)
            {
                At(k, Shaft, V(DoorX, DoorLow, s * DoorZ), Y).Turn(16, (0, 0.0085f), (DoorHigh - DoorLow, 0.0085f));
                foreach (float y in new[] { DoorLow, DoorHigh })
                {
                    float into = y == DoorLow ? 1 : -1;
                    Corner(k, V(DoorX + 0.007f, y + into * 0.02f, s * (DoorZ - 0.016f)));
                    // Patins que correm na calha.
                    Box(k, Black, V(DoorX, y + into * 0.05f, s * 0.4095f), 0.022f, 0.07f, 0.011f, 0.002f, 0.6f);
                }
            }
        }
        public static void DoorPane(On k) => Span(k, "RealGuard", V(DoorX - 0.0015f, DoorLow, -DoorZ), V(DoorX + 0.0015f, DoorHigh, DoorZ), 0, 0);

        /// <summary>Depósito do óleo, acumulador e tubos por baixo do tapete.</summary>
        static void Oil(On k)
        {
            Span(k, Frame, V(-0.36f, 0.128f, -0.43f), V(0.37f, 0.136f, 0.43f));
            Span(k, Black, V(-0.1f, 0.136f, -0.02f), V(0.36f, 0.262f, 0.4f), 0.004f, 1);
            Span(k, Black, V(-0.11f, 0.262f, -0.03f), V(0.37f, 0.27f, 0.41f), 0.002f, 1);
            for (int i = 0; i < 5; i++) k(RealFit.Bolt, V(0.355f, 0.27f, 0.01f + i * 0.09f), X, Z, Y).Bolt(0.012f, i);
            k(Shaft, V(0.36f, 0.2f, 0.3f), Z, Y, X).Turn(20, (0, 0.022f), (0.006f, 0.022f), (0.008f, 0.015f), (0.0085f, 0));
            RealFit.Label(k, Sign, V(0.3606f, 0.2f, 0.12f), X, 0.1f, 0.05f, Plaque);
            k(Shaft, V(0.27f, 0, -0.14f), X, Z, Y).Turn(32, (0.136f, 0.05f), (0.146f, 0.05f), (0.148f, 0.042f), (0.262f, 0.042f), (0.272f, 0.036f), (0.278f, 0.02f), (0.282f, 0));
            k(Shaft, default, X, Y, Z).Pipe(0.013f, 0.03f, V(0.27f, 0.2f, -0.17f), V(0.27f, 0.2f, -0.29f), V(0.1f, 0.2f, -0.29f), V(0.1f, 0.2f, -0.1f), V(0.1f, 0.2f, 0))
                .Pipe(0.009f, 0.025f, V(0.3f, 0.18f, -0.18f), V(0.36f, 0.18f, -0.25f), V(0.36f, 0.25f, -0.4f), V(0.41f, 0.3f, -0.43f));
            Flange(k, V(0.19f, 0.2f, -0.29f), X, 0.013f);
            if (!Mold.Rough) foreach (float z in new[] { -0.34f, -0.38f }) k("RealHose", default, X, Y, Z).Pipe(0.009f, 0.04f, V(0.16f, 0.14f, z), V(0.16f, 0.24f, z), V(-0.42f, 0.24f, z), V(-0.5f, 0.4f, z * 1.05f));
        }

        /// <summary>Quadro de comando ao lado do elevador, virado para trás, e o pé da coluna de luzes à frente.</summary>
        static void Desk(On k)
        {
            RealLine.Control(Turned(k, 180, V(-1.435f, 1.26f, -0.315f)), default, 0.21f, 0.42f, 0.075f);
            foreach (int s in Sides) Tube(k, V(-1.38f, Roof + 0.006f, -0.315f + s * 0.07f), V(-1.38f, 1.44f, -0.315f + s * 0.07f), 0.03f);
            RealLine.Signal(k, LampAt);
        }
        /// <summary>O pé da coluna de luzes: as acesas são RealLine.Glow.</summary>
        public static readonly Vector3 LampAt = V(0.45f, Up(2.25f) + 0.02f, -0.33f);

        // ---------- Mostrador da areia ----------

        public const float Window = 0.215f;
        /// <summary>Onde assenta a areia do mostrador e onde se escreve o algarismo.</summary>
        public static readonly Vector3 SandAt = V(0.4715f, 1.952f, 0.336f), DigitAt = V(0.4718f, 1.894f, 0.35f);

        static void Gauge(On k)
        {
            const float x = 0.45f, z = 0.35f, low = 1.817f, high = 2.228f, mid = (low + high) / 2, wide = 0.086f, at = z - 0.014f, sill = 1.952f;
            k(Frame, V(x, mid, z), Z, Y, X).Plate(Mold.Rect(0.146f, high - low, 0.01f, 3), -0.022f, 0.02f, 0.003f, 1);
            k(Black, V(x, mid, z), Z, Y, X).Plate(Mold.Rect(0.132f, high - low - 0.014f, 0.006f), 0.019f, 0.0215f, 0.0008f);
            foreach (int a in Sides) foreach (int b in Sides) k(RealFit.Bolt, V(x + 0.0215f, mid + a * ((high - low) / 2 - 0.013f), z + b * 0.059f), Z, Y, X).Bolt(0.008f, a + b);
            foreach (int s in Sides) k(Shaft, V(x + 0.0215f, sill + Window / 2, at + s * (wide / 2 + 0.003f)), Z, Y, X).Plate(Mold.Rect(0.006f, Window + 0.012f, 0.001f), 0, 0.011f, 0.001f, 1);
            foreach (int s in Sides) k(Shaft, V(x + 0.0215f, sill + Window / 2 + s * (Window / 2 + 0.003f), at), Z, Y, X).Plate(Mold.Rect(wide, 0.006f, 0.001f), 0, 0.011f, 0.001f, 1);
            k(Pane, V(x + 0.0215f, sill + Window / 2, at), Z, Y, X).Plate(Mold.Rect(wide, Window, 0), 0.009f, 0.01f);
            if (Mold.Rough) return;
            for (int i = 0; i <= 8; i++) k(Shaft, V(x + 0.0215f, sill + Window * i / 8, at + wide / 2 + 0.008f + (i % 2 == 0 ? 0.0075f : 0.0045f)), Z, Y, X).Plate(Mold.Rect(i % 2 == 0 ? 0.015f : 0.009f, 0.0028f, 0), 0, 0.0008f);
            Write(k, "AREIA", V(x + 0.0215f, high - 0.031f, z), 0.023f);
            Write(k, "PECAS", V(x + 0.0215f, 1.834f, z), 0.0125f);
        }

        /// <summary>A areia do mostrador cheio: encolhe-se em Y.</summary>
        public static void GaugeSand(On k) => k(Sand, default, X, Z, Y).Plate(new[] { V2(0, -0.043f), V2(0.008f, -0.043f), V2(0.008f, 0.043f), V2(0, 0.043f) }, 0, Window);
        static Vector2 V2(float x, float y) => new Vector2(x, y);

        static readonly (float u, float v, bool flat)[] strokes = { (0.5f, 1f, true), (1f, 0.75f, false), (1f, 0.25f, false), (0.5f, 0f, true), (0f, 0.25f, false), (0f, 0.75f, false), (0.5f, 0.5f, true) };
        static readonly int[] lit = { 0b0111111, 0b0000110, 0b1011011, 0b1001111, 0b1100110, 0b1101101, 0b1111101, 0b0000111, 0b1111111, 0b1101111 };
        /// <summary>O número de peças que a areia ainda dá: verde, amarelo na última e vermelho sem areia.</summary>
        public static void Digit(On k, int number)
        {
            const float w = 0.034f, h = 0.074f, d = 0.0085f;
            for (int i = 0; i < 7; i++)
            {
                if ((lit[number] >> i & 1) == 0) continue;
                var (u, v, flat) = strokes[i];
                k(number == 0 ? "RealBeamRed" : number == 1 ? Hot : "RealLed", V(0, (v - 0.5f) * h, (u - 0.5f) * w), Z, Y, X).Plate(flat ? Mold.Rect(w - d, d, 0.001f) : Mold.Rect(d, h / 2 - d, 0.001f), 0, 0.0012f);
            }
        }

        /// <summary>Letras feitas de traços direitos, ao centro de um ponto, viradas para a frente.</summary>
        static void Write(On k, string word, Vector3 at, float tall)
        {
            float w = tall * 0.6f, step = tall * 0.86f;
            for (int i = 0; i < word.Length; i++)
            {
                string path = word[i] switch
                {
                    'A' => "00 04 24 20|02 22", 'R' => "00 04 24 22 02|12 20", 'E' => "24 04 00 20|02 22", 'I' => "10 14",
                    'P' => "00 04 24 22 02", 'C' => "24 04 00 20", 'S' => "24 04 02 22 20 00", _ => ""
                };
                float left = (i - (word.Length - 1) / 2f) * step - w / 2;
                foreach (string line in path.Split('|'))
                {
                    var p = System.Array.ConvertAll(line.Split(' '), q => new Vector2(left + (q[0] - '0') * w / 2, ((q[1] - '0') / 4f - 0.5f) * tall));
                    for (int j = 0; j + 1 < p.Length; j++)
                    {
                        Vector2 d = (p[j + 1] - p[j]).normalized, m = (p[j] + p[j + 1]) / 2;
                        Vector3 along = Z * d.x + Y * d.y;
                        k(Shaft, at + Z * m.x + Y * m.y, along, Vector3.Cross(X, along), X).Plate(Mold.Rect((p[j + 1] - p[j]).magnitude + tall * 0.12f, tall * 0.12f, 0), 0, 0.0008f);
                    }
                }
            }
        }

        // ---------- O que mexe ----------

        /// <summary>A rede do tapete, fechada à volta dos dois rolos. O material (BeltMesh) desliza em V: ver Slide.</summary>
        public static void Net(On k)
        {
            const float reach = 0.45f, r = 0.045f, y0 = T - 0.047f;
            var rows = new List<Vector3[]>();
            var at = new List<float>();
            float along = 0;
            int bend = Mold.Rough ? 3 : 10;
            void Row(float x, float y)
            {
                var p = new[] { V(x, y, 0.37f), V(x, y, -0.37f) };
                if (rows.Count > 0) along += (p[0] - rows[rows.Count - 1][0]).magnitude;
                rows.Add(p);
                at.Add(along);
            }
            for (int i = 0; i <= bend; i++) { float a = Mathf.PI * (0.5f - i / (float)bend); Row(reach + Mathf.Cos(a) * r, y0 + Mathf.Sin(a) * r); }
            for (int i = 0; i <= bend; i++) { float a = Mathf.PI * (1.5f - i / (float)bend); Row(-reach + Mathf.Cos(a) * r, y0 + Mathf.Sin(a) * r); }
            Row(reach, y0 + r);
            float full = along;
            k("BeltMesh", default, X, Y, Z).Loft(rows.ToArray(), p => V(Mathf.Abs(p.x) > reach ? p.x - Mathf.Sign(p.x) * reach : 0, p.y - y0, 0), true, (i, j) => new Vector2(j, -at[i] / full * 2));
        }
        /// <summary>Quanto o material da rede desliza quando o tapete anda um metro.</summary>
        public const float Slide = 2 / 2.083f;

        /// <summary>Rolo do tapete, em (±RollerX, RollerY, 0).</summary>
        public static void Roller(On k) => k(Metal, default, Y, X, Z).Turn(28, (-0.4f, 0), (-0.4f, 0.016f), (-0.372f, 0.016f), (-0.372f, 0.042f), (0.372f, 0.042f), (0.372f, 0.016f), (0.4f, 0.016f), (0.4f, 0));
        public const float RollerX = 0.45f, RollerY = T - 0.047f, RollerR = 0.045f;

        /// <summary>Rolinho da entrada da areia. Sobem um pouco de uns para os outros, até à altura da mesa.</summary>
        public static void Roll(On k) => k(Metal, default, Y, X, Z).Turn(20, (-0.3f, 0), (-0.3f, 0.007f), (-0.292f, 0.007f), (-0.292f, RollR), (0.292f, RollR), (0.292f, 0.007f), (0.3f, 0.007f), (0.3f, 0));
        public const float RollR = 0.022f;
        public static Vector3 RollAt(int i) => V(-1.472f + i * 0.0705f, T + SandUp * (i + 1) / Rolls - RollR, 0);
        /// <summary>A altura da caixa de areia com a frente em x.</summary>
        public static float SandHigh(float front) => T + SandUp * Mathf.Clamp01((front + 1.49f) / 0.25f);

        /// <summary>Fuso que levanta as metades, em (±Guide, 0, ±Rail). Uma volta sobe 2 cm.</summary>
        public static void Screw(On k) => k(Shaft, default, X, Z, Y).Thread(T + 0.02f, Beam - 0.03f, 0.0125f, 0.02f);

        /// <summary>Prato de grafite que tapa o molde por baixo, com a travessa que o cilindro empurra. Recua DishBack.</summary>
        public static void Dish(On k)
        {
            k("RealGraphite", V(0, T + 0.0005f, 0), X, Z, Y).Plate(Mold.Rect(0.72f, 0.66f, 0.01f), 0, 0.008f, 0.002f, 1);
            foreach (int s in Sides) Span(k, Shaft, V(-0.535f, T + 0.001f, s * 0.22f - 0.015f), V(-0.34f, T + 0.0098f, s * 0.22f + 0.015f), 0.001f, 1);
            Span(k, Shaft, V(-0.535f, T - 0.088f, -0.24f), V(-0.521f, T + 0.0095f, 0.24f), 0.0015f, 1);
            Span(k, Black, V(-0.548f, T - 0.13f, -0.028f), V(-0.508f, T - 0.082f, 0.028f), 0.003f, 1);
        }

        public static void Arm(On k)
        {
            Span(k, Shaft, V(-0.62f, Blow - 0.016f, -0.022f), V(-0.04f, Blow + 0.016f, 0.022f), 0.002f, 1);
            k(Black, V(0, Blow, 0), X, Z, Y).Turn(32, (-0.019f, 0), (-0.019f, 0.042f), (-0.016f, 0.045f), (0.016f, 0.045f), (0.019f, 0.042f), (0.019f, 0)).Bolts(6, 0.033f, 0.019f, 0.009f);
        }
        /// <summary>Haste do sopro, com um metro: estica-se em Y a partir de Blow - 0,018.</summary>
        public static void Stem(On k) => k(Shaft, default, X, Z, -Y).Turn(24, (0, 0.016f), (1, 0.016f));
        public static void Nozzle(On k) => k(Metal, default, X, Z, Y).Turn(36, (0, 0.012f), (0, 0.05f), (0.006f, 0.056f), (0.016f, 0.056f), (0.026f, 0.03f), (0.034f, 0.022f), (0.034f, 0));

        /// <summary>Aba da entrada da areia do lado s, fechada, com a dobradiça na origem. Abre para dentro, encostada à parede: ver FlapTurn.</summary>
        public static void Flap(On k, int s)
        {
            const float low = T + 0.022f, high = Roof - 0.048f, mid = (low + high) / 2, tall = high - low, w = FlapWide;
            float c = -s * w / 2;
            Box(k, Grey, V(0.0045f, mid, c), 0.007f, tall, w - 0.012f, 0.001f, 1);
            Box(k, Rubber, V(0.0045f, mid, -s * (w - 0.007f)), 0.009f, tall, 0.014f, 0.002f, 0.3f);
            Box(k, Rubber, V(0.0045f, low + 0.004f, c), 0.009f, 0.02f, w - 0.004f, 0.002f, 0.3f);
            Box(k, Yellow, V(0.0002f, low + 0.055f, c), 0.003f, 0.05f, w - 0.03f, 0.0008f, 1);
            Box(k, Black, V(0, mid + 0.075f, c), 0.004f, 0.13f, 0.16f, 0.001f, 0.5f);
            Box(k, Pane, V(-0.0012f, mid + 0.075f, c), 0.003f, 0.108f, 0.138f, 0.0005f, 0);
            Rod(k, Metal, V(0.004f, low + 0.01f, 0), V(0.004f, high - 0.005f, 0), 0.0055f, 12);
        }
        public static Vector3 FlapAt(int s) => V(FlapX, 0, s * FlapZ);
        /// <summary>Volta da aba do lado s: open de 0 (fechada) a 1 (aberta).</summary>
        public static Quaternion FlapTurn(int s, float open) => Quaternion.Euler(0, -90 * s * open, 0);

        public static void Bucket(On k)
        {
            k(Metal, default, Z, X, Y).Cast((0, -0.012f, Mold.Rect(0.09f, 0.05f, 0.012f)), (0.05f, 0, Mold.Rect(0.11f, 0.09f, 0.01f)), (0.052f, 0, Mold.Rect(0.104f, 0.084f, 0.01f)));
            k(Sand, default, Z, X, Y).Cast((0.05f, 0, Mold.Rect(0.1f, 0.08f, 0.01f)), (0.064f, 0, Mold.Rect(0.06f, 0.045f, 0.01f)), (0.068f, 0, Mold.Rect(0.02f, 0.016f, 0.004f)));
        }
        /// <summary>Onde vai cada balde: run é o caminho andado.</summary>
        public static Vector3 BucketAt(int i, float run) => V(-1.386f, 1.2f + Mathf.Repeat(run + i * 0.13f, Buckets * 0.13f), 0);

        /// <summary>O fio de vidro a cair, com um metro: estica-se em Y a partir de Tip.</summary>
        public static void Stream(On k) => k(Hot, default, X, Z, -Y).Turn(20, (0, 0.034f), (0.04f, 0.026f), (0.14f, 0.015f), (0.4f, 0.0095f), (0.8f, 0.0085f), (1, 0.012f), (1, 0));
        public static void Pool(On k) => k(Hot, default, X, Z, Y).Turn(32, (0, 1), (0.0001f, 0));
        /// <summary>O que brilha sempre: a boca do bico e o visor da cuba.</summary>
        public static void Ember(On k)
        {
            k(Hot, V(0, Tip - 0.001f, 0), X, Z, -Y).Turn(24, (0, 0.04f), (0.0005f, 0));
            k(Hot, V(0.394f, Up(2.1f), 0), Z, Y, X).Turn(32, (0, 0.046f), (0.0015f, 0.04f), (0.002f, 0));
        }

        // ---------- Molde ----------

        /// <summary>O molde de uma peça redonda, com as contas do MoldForm do jogo.</summary>
        public sealed class Form
        {
            const float Slack = 0.0015f, Wall = 0.045f, Neck = 0.032f, Least = 0.13f;
            public readonly float[] radii;
            public readonly float h, top, hx, depth, open, lift, most;
            readonly float widest;
            /// <param name="r">Raio maior da peça, e as partes dele de baixo para cima.</param>
            public Form(float r, float high, params float[] parts)
            {
                radii = System.Array.ConvertAll(parts, a => a * r);
                h = high;
                top = h + Mathf.Max(0.05f, 0.16f - h);
                float thin = 9, need = 0;
                for (int i = 0; i <= 128; i++) { float q = Radius(h * i / 128); if (q > most + 1e-5f) (most, widest) = (q, h * i / 128); }
                for (int i = 0; i <= 128; i++)
                {
                    float q = Radius(h * i / 128);
                    thin = Mathf.Min(thin, Cavity(h * i / 128));
                    if (q > thin) need = Mathf.Max(need, Mathf.Sqrt(q * q - thin * thin) + 0.0005f);
                }
                hx = depth = Mathf.Max(most + Wall, Least);
                float far = 0.5f - depth;
                if (need > far) throw new System.Exception($"Este molde não abre: precisa de {need:0.000} e tem {far:0.000}");
                open = Mathf.Min(far, Mathf.Max(0.125f, need));
                lift = Mathf.Max(h + 0.03f, 0.25f);
                float closed = 0.437f - depth - 0.022f;
                Stage = closed - open;
                int n = Stage > 0.03f ? Mathf.CeilToInt(closed / Stage - 0.02f) : 99;
                Stages = n <= 5 ? Mathf.Max(n, 2) : 0;
            }
            public float Radius(float y) => RealCooler.Radius(radii, h > 0 ? Mathf.Clamp01(y / h) : 0) + Slack;
            public float Cavity(float y) => y > widest ? Mathf.Max(Radius(y), Neck) : Radius(y);
            public float Mid => Floor + top / 2;
            public float[] Bars => top < 0.26f ? new[] { Mid } : new[] { Floor + top * 0.24f, Floor + top * 0.76f };
            public float Lug => Mathf.Clamp(depth * 0.5f - 0.025f, 0.035f, 0.2f);
            /// <summary>Anéis do cilindro que abre a metade, e o comprimento de cada um. Nos moldes largos não há sítio para ele.</summary>
            public readonly int Stages;
            public readonly float Stage;
            /// <summary>Onde está o anel j da metade s, com ela afastada open.</summary>
            public Vector3 RingAt(int s, int j, float open) => V(0, 0, s * (0.437f - (0.437f - depth - 0.022f - open - Stage) * j / Mathf.Max(1, Stages - 1)));
        }

        /// <summary>Carro de uma metade: um bloco em cada fuso, com as barras por onde ela corre.</summary>
        public static void Car(On k, int s, Form f)
        {
            var bars = f.Bars;
            float low = bars[0] - 0.036f, high = bars[bars.Length - 1] + 0.036f, end = 0.44f - Mathf.Max(f.Lug - 0.012f, 0.012f);
            foreach (int e in Sides)
            {
                k(Black, V(e * 0.3915f, low, s * Rail), X, Z, Y).Plate(Mold.Rect(0.053f, 0.056f, 0.006f), 0, high - low, 0.002f, 1);
                foreach (float y in new[] { low - 0.008f, high }) k(Brass, V(e * Guide, y, s * Rail), X, Z, Y).Turn(24, (0, 0.013f), (0, 0.021f), (0.008f, 0.021f), (0.008f, 0.013f));
                foreach (float y in bars)
                {
                    At(k, Shaft, V(e * Guide, y, s * 0.437f), Z * -s).Turn(24, (0, 0.013f), (end - 0.003f, 0.013f), (end, 0.01f), (end, 0));
                    At(k, Metal, V(e * Guide, y, s * 0.437f), Z * -s).Turn(24, (0, 0.023f), (0.006f, 0.023f), (0.008f, 0.02f), (0.008f, 0.013f));
                }
            }
            if (f.Stages == 0) return;
            k(Black, V(0, f.Mid, s * Rail), X, Y, Z).Plate(Mold.Rect(0.735f, 0.07f, 0.006f), -0.026f, 0.026f, 0.003f, 1);
            At(k, Black, V(0, f.Mid, s * 0.44f), Z * -s).Turn(36, (0, 0.066f), (0.01f, 0.066f), (0.012f, 0.063f), (0.012f, 0.05f)).Bolts(6, 0.057f, 0.011f, 0.011f);
        }

        public static void Ring(On k, int s, int j, Form f)
        {
            float r = 0.047f - j * 0.0065f, l = f.Stage;
            At(k, Shaft, V(0, f.Mid, 0), Z * -s).Turn(36, (0, r), (l - 0.004f, r), (l - 0.002f, r - 0.0015f), (l, r - 0.003f), (l, r - 0.008f));
        }

        /// <summary>Metade do molde: a cavidade, a face onde as duas se juntam, o bloco à volta e as orelhas que correm nas barras.</summary>
        public static void Half(On k, int s, Form f)
        {
            Mold m() => k(Mould, Y * Floor, X, Y, Z * s);
            float Flare(float y) => y > f.top - 0.02f ? (y - f.top + 0.02f) * 0.8f : 0;
            int n = Mold.Rough ? 6 : 32, round = Mold.Rough ? 6 : 16;
            var ys = new List<float>();
            for (int i = 0; i <= n; i++) ys.Add(f.h * i / n);
            var high = new List<float> { f.h, f.top - 0.02f, f.top };
            var angles = new List<float>();
            for (int i = 0; i <= round; i++) angles.Add(Mathf.PI * i / round);
            float corner = Mathf.Atan2(f.depth, f.hx);
            angles.Add(corner);
            angles.Add(Mathf.PI - corner);
            angles.Sort();
            for (int i = angles.Count - 1; i > 0; i--) if (angles[i] - angles[i - 1] < 1e-4f) angles.RemoveAt(i);
            Vector2 Ray(float a)
            {
                var d = new Vector2(Mathf.Cos(a), Mathf.Max(0, Mathf.Sin(a)));
                return d * Mathf.Min(Mathf.Abs(d.x) > 1e-5f ? f.hx / Mathf.Abs(d.x) : 99, d.y > 1e-5f ? f.depth / d.y : 99);
            }
            Vector3 In(float a, float y) { float r = f.Cavity(Mathf.Min(y, f.h)) + Flare(y); return V(Mathf.Cos(a) * r, y, Mathf.Max(0, Mathf.Sin(a)) * r); }
            foreach (var part in new[] { ys, high.GetRange(0, 2), high.GetRange(1, 2) })
            {
                var rows = new Vector3[part.Count][];
                for (int i = 0; i < part.Count; i++) { rows[i] = new Vector3[angles.Count]; for (int j = 0; j < angles.Count; j++) rows[i][j] = In(angles[j], part[i]); }
                m().Loft(rows, p => V(-p.x, 0.002f, -p.z));
            }
            // Face de junção, maquinada: o retângulo menos o perfil da peça.
            var all = new List<float>(ys) { f.top - 0.02f, f.top };
            foreach (int e in Sides)
            {
                var rows = new Vector3[all.Count][];
                for (int i = 0; i < all.Count; i++) rows[i] = new[] { V(e * f.hx, all[i], 0), V(Mathf.Abs(In(0, all[i]).x) * e, all[i], 0) };
                k("RealMouldFace", Y * Floor, X, Y, Z * s).Loft(rows, _ => -Z, true);
            }
            foreach (var (y, up) in new[] { (f.top, Y), (0, -Y) })
            {
                var rows = new[] { new Vector3[angles.Count], new Vector3[angles.Count] };
                for (int j = 0; j < angles.Count; j++) { rows[0][j] = In(angles[j], y); var q = Ray(angles[j]); rows[1][j] = V(q.x, y, q.y); }
                m().Loft(rows, _ => up, true);
            }
            const float cut = 0.008f;
            var rim = new[] { V2(f.hx, 0), V2(f.hx, f.depth - cut), V2(f.hx - cut, f.depth), V2(cut - f.hx, f.depth), V2(-f.hx, f.depth - cut), V2(-f.hx, 0) };
            for (int i = 0; i + 1 < rim.Length; i++)
            {
                var (from, to) = (rim[i], rim[i + 1]);
                Vector2 d = (to - from).normalized;
                m().Loft(new[] { new[] { V(from.x, 0, from.y), V(to.x, 0, to.y) }, new[] { V(from.x, f.top, from.y), V(to.x, f.top, to.y) } }, _ => V(d.y, 0, -d.x), true);
            }
            // Cintas aparafusadas dos lados, pinos que acertam as metades e bocas da água que arrefece o molde.
            float deep = Mathf.Min(f.depth - 0.03f, 0.2f), at = f.depth - 0.012f - deep / 2;
            foreach (int e in Sides)
            {
                foreach (float y in new[] { 0.028f, f.top - 0.028f })
                {
                    k(Metal, V(e * f.hx, Floor + y, s * at), Z, Y, X * e).Plate(Mold.Rect(deep, 0.034f, 0.004f), -0.001f, 0.008f, 0.0015f, 1);
                    foreach (int q in Sides) k(RealFit.Bolt, V(e * (f.hx + 0.008f), Floor + y, s * (at + q * (deep / 2 - 0.018f))), Z, Y, X * e).Bolt(0.0135f, q + y * 20);
                }
                if (s < 0 && f.hx - Mathf.Abs(In(0, f.top - 0.02f).x) > 0.03f)
                    k(Brass, V(e * (f.hx - 0.016f), Floor + f.top - 0.014f, 0), X, Y, Z).Turn(16, (-0.001f, 0.0065f), (0.008f, 0.0065f), (0.012f, 0.004f), (0.012f, 0));
                foreach (float y in f.Bars)
                {
                    k(Black, V(0, y, s * (f.Lug + 0.025f)), X * e, Y, Z).Plate(Mold.Round(3, (f.hx - 0.004f, -0.034f, 0.003f), (Guide - 0.012f, -0.026f, 0.004f), (Guide - 0.012f, 0.026f, 0.004f), (f.hx - 0.004f, 0.034f, 0.003f)), -0.016f, 0.016f, 0.002f, 1);
                    k(Black, V(e * Guide, y, s * (f.Lug + 0.025f)), X, Y, Z).Turn(28, (-0.027f, 0.013f), (-0.027f, 0.022f), (-0.025f, 0.0245f), (0.025f, 0.0245f), (0.027f, 0.022f), (0.027f, 0.013f));
                }
            }
            foreach (int q in Sides)
                k(Brass, V(-f.hx, f.Mid, s * (f.depth * 0.5f + q * 0.045f)), Z, Y, -X).Plate(Mold.Hex(0.024f, 0), -0.002f, 0.012f, 0.0015f, 1).Turn(18, (0.012f, 0.01f), (0.03f, 0.0085f), (0.03f, 0));
            if (f.Stages > 0) At(k, Metal, V(0, f.Mid, s * f.depth), Z * s).Turn(40, (-0.002f, 0.076f), (0.012f, 0.076f), (0.015f, 0.073f), (0.015f, 0.05f), (0.022f, 0.046f), (0.022f, 0)).Bolts(8, 0.062f, 0.015f, 0.013f);
        }

        /// <summary>Os pontos da mangueira da água j da metade s: do bloco ao tubo de trás.</summary>
        public static Vector3[] HoseAt(int s, int j, Form f, float open, float rise)
        {
            Vector3 from = V(-f.hx - 0.026f, f.Mid + rise, s * (f.depth * 0.5f + (j * 2 - 1) * 0.045f + open)), to = V(-0.475f, 1.36f, s * (0.3f + j * 0.05f));
            return new[] { from, from + V(-0.06f, -0.02f, 0), Vector3.Lerp(from, to, 0.5f) + V(-0.07f, -0.05f, 0), to + V(-0.02f, -0.12f, 0), to };
        }

        // ---------- Só da demonstração ----------

        /// <summary>A peça de vidro, oca, com a base em y = 0.</summary>
        public static void Glass(On k, Form f)
        {
            const float wall = 0.012f;
            int n = Mold.Rough ? 8 : 28, round = Mold.Rough ? 14 : 44;
            float R(float y) => f.Radius(y) - 0.002f;
            void Skin(string m, float a, float b, float inset)
            {
                var rows = new Vector3[n + 1][];
                for (int i = 0; i <= n; i++)
                {
                    float y = Mathf.Lerp(a, b, i / (float)n), r = R(y) - inset;
                    rows[i] = new Vector3[round + 1];
                    for (int j = 0; j <= round; j++) { float t = j % round * Mathf.PI * 2 / round; rows[i][j] = V(Mathf.Cos(t) * r, y, Mathf.Sin(t) * r); }
                }
                k(m, default, X, Y, Z).Loft(rows, p => inset > 0 ? V(-p.x, 0, -p.z) : V(p.x, 0, p.z));
            }
            Skin("RealGlassFace", 0, f.h, 0);
            Skin("RealGlassFace", wall, f.h, wall);
            At(k, "RealGlassFace", default, Y).Turn(round, (0, 0), (0, R(0)));
            At(k, "RealGlassCut", Y * f.h, Y).Turn(round, (0, R(f.h)), (0.0015f, R(f.h) - wall * 0.5f), (0.0016f, R(f.h) - wall));
            At(k, "RealGlassFace", Y * wall, Y).Turn(round, (0, R(wall) - wall), (0.0002f, 0));
        }

        /// <summary>Caixa de areia do jogo: 57 x 57 x 36 cm, de tábuas com cantos de aço.</summary>
        public const float Crate = 0.57f, CrateHigh = 0.36f;
        public static void SandBox(On k)
        {
            const float a = Crate, h = CrateHigh, wall = 0.026f, half = a / 2 - wall - 0.0005f;
            for (int b = 0; b < 3; b++)
                foreach (int s in Sides)
                {
                    float y = (b + 0.5f) * h / 3;
                    Box(k, "Wood", V(0, y, s * (a - wall) / 2), a, h / 3 - 0.003f, wall, 0.003f, 1);
                    Box(k, "Wood", V(s * (a - wall) / 2, y, 0), wall, h / 3 - 0.003f, a - wall * 2, 0.003f, 1);
                }
            Box(k, "Wood", V(0, 0.012f, 0), a - wall * 2, 0.018f, a - wall * 2, 0.001f, 0);
            foreach (int sx in Sides) foreach (int sz in Sides) foreach (float y in new[] { h / 6, h * 5 / 6 })
            {
                Vector3 c = V(sx * a / 2, y, sz * a / 2);
                foreach (var (q, d, u) in new[] { (c - X * (sx * 0.032f), Z * sz, X), (c - Z * (sz * 0.032f), X * sx, Z) })
                    k(Frame, q, u, Y, d).Plate(Mold.Rect(0.066f, 0.052f, 0.003f, 1), -0.0005f, 0.0022f, 0.0006f, 1);
            }
            int n = Mold.Rough ? 5 : 16;
            var rows = new Vector3[n + 1][];
            for (int i = 0; i <= n; i++)
            {
                rows[i] = new Vector3[n + 1];
                for (int j = 0; j <= n; j++)
                {
                    float x = j * 2f / n - 1, z = i * 2f / n - 1, far = Mathf.Clamp01(1 - new Vector2(x + 0.1f, z - 0.08f).magnitude * 0.86f);
                    rows[i][j] = V(x * half, h - 0.03f + 0.05f * Mathf.SmoothStep(0, 1, far) + (Mathf.PerlinNoise(x * 2.2f + 9, z * 2.2f + 5) - 0.5f) * 0.03f, z * half);
                }
            }
            k(Sand, default, X, Y, Z).Loft(rows, _ => Y);
        }
    }
}
