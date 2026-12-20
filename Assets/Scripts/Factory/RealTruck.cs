using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Empilhadora automática que traz os barrotes (ver Conceitos/estacao-5-entrada.jpg). Os garfos levam uma chapa larga, e
    /// um braço em tesoura empurra os 6 barrotes para a mesa ou puxa-os da estante com ventosas. Os garfos estão em +Z e roda
    /// em volta da origem. No jogo leva paletes: só tem os dois garfos, sem chapa, braço nem pernas.
    /// </summary>
    public sealed class RealTruck
    {
        /// <summary>Ponta da chapa e onde as ventosas estão com o braço recolhido, em z.</summary>
        public const float Tip = 1.48f, Cup = 0.655f;
        const float Wide = 0.85f, Bar = 0.5f, Hinge = 0.5f;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static readonly Rect Danger = new Rect(0, 0, 0.5f, 1), Plaque = new Rect(0.5f, 0, 0.5f, 0.5f);
        static string Yellow = "RealYellow";
        const string Dark = "RealFrame", Plastic = "RealHose", Bolt = "RealBolt", Steel = "RealSteel", Rubber = "RealRubber", Grey = "RealCabinet",
            Black = "RealBlack", Alu = "RealAlu", Sign = "RealLabel", Red = "RealRed", Air = "RealAir";

        public readonly Transform t;
        public int Triangles { get; private set; }
        readonly Link carriage, pusher, rod;
        readonly List<Transform> bars = new List<Transform>();
        readonly Hose hose;

        readonly bool pallets;
        float posed = -1;

        /// <param name="pallets">A do jogo: dois garfos para entrarem por baixo das paletes.</param>
        /// <param name="paint">Material da carroçaria.</param>
        public RealTruck(Transform parent, bool pallets = false, string paint = "RealYellow")
        {
            this.pallets = pallets;
            Yellow = paint;
            t = new GameObject("Empilhadora realista").transform;
            t.SetParent(parent, false);
            var body = new Link("Corpo", t);
            Body(body);
            Mast(body, pallets);
            Triangles += body.Show();
            carriage = new Link("Carro dos garfos", t);
            Carriage(carriage, pallets);
            if (!pallets)
            {
                pusher = new Link("Empurrador", carriage.t);
                Pusher(pusher);
                Triangles += pusher.Show();
            }
            rod = new Link("Haste", t);
            rod.On(Steel, default, X, Z, Y).Turn(24, (0, 0), (0, 0.016f), (1, 0.016f), (1, 0));
            Triangles += carriage.Show() + rod.Show();
            if (!pallets) Scissors();
            hose = new Hose("Cabo", t, Mats.Sample(Plastic), 0.011f, 1.6f, true);
            Triangles += hose.Triangles;
            // Farol verde: anda sozinha.
            var lamp = RealSaw.Lamp(t, Pal.GlowGreen, default);
            lamp.transform.localPosition = new Vector3(0, 2.125f, 0.3f);
            lamp.transform.localScale = Vector3.one * 1.9f;
            Pose(0.45f, 0);
            Yellow = "RealYellow";
        }

        // ---------- Corpo ----------

        static void Body(Link k)
        {
            const float z0 = -1.46f, z1 = 0.22f, w = 0.9f;
            Vector3 mid = new Vector3(0, 0, (z0 + z1) / 2);
            float len = z1 - z0;
            // Saia preta, com o para-choques de borracha à volta, e a carroçaria amarela.
            k.On(Dark, mid, X, Z, Y).Plate(Mold.Rect(w, len, 0.1f, 6), 0.045f, 0.3f, 0.008f, 1);
            k.On(Rubber, mid, X, Z, Y).Plate(Mold.Rect(w + 0.03f, len + 0.03f, 0.11f, 6), 0.09f, 0.155f, 0.012f);
            k.On(Yellow, mid, X, Z, Y).Plate(Mold.Rect(w - 0.02f, len - 0.02f, 0.11f, 8), 0.306f, 0.93f, 0.022f, 0.5f);
            // Tampa do motor, com uma rampa para trás.
            k.On(Plastic, new Vector3(0, 0.93f, 0), Z, Y, X).Plate(Mold.Round(5, (z0 + 0.1f, -0.005f, 0.004f), (z1 - 0.05f, -0.005f, 0.004f), (z1 - 0.05f, 0.17f, 0.03f), (-0.55f, 0.17f, 0.05f), (z0 + 0.16f, 0.06f, 0.04f)), -w / 2 + 0.06f, w / 2 - 0.06f, 0.014f, 0.5f);
            foreach (int s in Sides)
            {
                Vector3 o = X * s;
                float face = w / 2 - 0.01f;
                // Portas: da bateria, atrás, e dos comandos, à frente. A junta preta por baixo é que as desenha.
                foreach (var (z, wide) in new[] { (-0.93f, 0.72f), (-0.17f, 0.6f) })
                {
                    k.On(Rubber, new Vector3(s * face, 0.615f, z), Z, Y, o).Plate(Mold.Rect(wide + 0.012f, 0.512f, 0.036f, 5), -0.004f, 0.0015f);
                    k.On(Yellow, new Vector3(s * face, 0.615f, z), Z, Y, o).Plate(Mold.Rect(wide, 0.5f, 0.032f, 5), -0.004f, 0.007f, 0.003f, 0.8f);
                    k.On(Dark, new Vector3(s * (face + 0.007f), 0.78f, z + wide / 2 - 0.06f), Z, Y, o).Plate(Mold.Rect(0.05f, 0.1f, 0.012f), 0, 0.006f, 0.002f, 1).Plate(Mold.Rect(0.02f, 0.07f, 0.008f), 0.005f, 0.018f, 0.004f, 1);
                    foreach (float y in new[] { 0.42f, 0.8f }) k.On(Bolt, new Vector3(s * (face + 0.007f), y, z - wide / 2 + 0.04f), Z, Y, o).Bolt(0.015f, y * 20);
                }
                // Grelha de ventilação.
                for (int i = 0; i < 9; i++) k.On(Plastic, new Vector3(s * (face + 0.0065f), 0.43f + i * 0.02f, -1.02f), Z, Y, o).Plate(Mold.Rect(0.3f, 0.009f, 0.004f, 2), 0, 0.0035f, 0.001f);
                k.On(Sign, new Vector3(s * (face + 0.0075f), 0, -0.17f), Z * -s, Y, o).Label(new Vector2(0, 0.7f), 0.15f, 0.15f, 0, Danger).Label(new Vector2(0, 0.52f), 0.17f, 0.085f, 0, Plaque);
                // Emergência de cada lado, na tampa.
                Vector3 stop = new Vector3(s * 0.29f, 1.1f, -0.02f);
                k.On(Grey, stop, X, Z, Y).Plate(Mold.Rect(0.1f, 0.1f, 0.012f), -0.004f, 0.016f, 0.003f, 1);
                k.On(Red, stop, X, Z, Y).Turn(32, (0.014f, 0.016f), (0.034f, 0.016f), (0.035f, 0.032f), (0.039f, 0.035f), (0.047f, 0.035f), (0.053f, 0.03f), (0.056f, 0.02f), (0.057f, 0));
                // Rodas de apoio atrás: só se vê a parte de baixo.
                k.On(Rubber, new Vector3(s * 0.31f, 0.075f, -1.2f), Z, Y, X).Turn(32, (-0.03f, 0), (-0.03f, 0.067f), (-0.024f, 0.074f), (0.024f, 0.074f), (0.03f, 0.067f), (0.03f, 0));
                // Varredor laser nos cantos de trás, que vê se há alguém no caminho.
                Vector3 eye = new Vector3(s * 0.38f, 0, -1.385f);
                k.On(Yellow, eye, X, Z, Y).Turn(32, (0.16f, 0), (0.16f, 0.055f), (0.166f, 0.06f), (0.205f, 0.06f), (0.21f, 0.052f), (0.21f, 0));
                k.On(Plastic, eye, X, Z, Y).Turn(32, (0.209f, 0.05f), (0.25f, 0.05f), (0.252f, 0.0495f), (0.252f, 0));
                k.On(Yellow, eye, X, Z, Y).Turn(32, (0.25f, 0), (0.25f, 0.06f), (0.278f, 0.06f), (0.284f, 0.054f), (0.284f, 0));
            }
            // Roda motriz, ao meio.
            k.On(Rubber, new Vector3(0, 0.115f, 0), Z, Y, X).Turn(40, (-0.045f, 0), (-0.045f, 0.105f), (-0.038f, 0.1145f), (0.038f, 0.1145f), (0.045f, 0.105f), (0.045f, 0));
            // Ecrã e chave, na tampa, e o painel da carga atrás.
            k.On(Plastic, new Vector3(0, 1.1f, -0.1f), X, (Z + Y * 0.5f).normalized, (Y - Z * 0.5f).normalized).Plate(Mold.Rect(0.24f, 0.16f, 0.014f, 4), -0.04f, 0.03f, 0.004f, 1);
            k.On("RealLens", new Vector3(0, 1.1f, -0.1f), X, (Z + Y * 0.5f).normalized, (Y - Z * 0.5f).normalized).Plate(Mold.Rect(0.2f, 0.12f, 0.006f), 0.028f, 0.0312f, 0.0005f);
            k.On(Plastic, new Vector3(0, 0.6f, z0 + 0.008f), X, Y, -Z).Plate(Mold.Rect(0.46f, 0.4f, 0.03f, 5), -0.004f, 0.006f, 0.003f, 1);
            for (int i = 0; i < 12; i++) k.On(Dark, new Vector3(0, 0.45f + i * 0.026f, z0 + 0.002f), X, Y, -Z).Plate(Mold.Rect(0.4f, 0.012f, 0.005f, 2), 0, 0.006f, 0.0015f, 1);
            k.On(Sign, new Vector3(0, 0.85f, z0 + 0.0094f), -X, Y, -Z).Label(default, 0.1f, 0.1f, 0, Danger);
        }

        /// <summary>Mastro de dois perfis, com correntes, cilindro ao meio, cabeça de navegação em cima e as pernas de apoio.</summary>
        static void Mast(Link k, bool pallets)
        {
            const float z = 0.335f, top = 1.98f;
            // Com paletes, as pernas não podem passar do encosto: batiam nas tábuas e nas vigas das estantes.
            float leg = pallets ? -0.5f : 0;
            foreach (int s in Sides)
            {
                // Perfil em C, aberto para dentro, onde os rolamentos do carro correm.
                foreach (float e in new[] { -0.07f, 0.07f })
                    k.On(Plastic, new Vector3(s * 0.325f, 0, z + e), X, Z, Y).Plate(Mold.Rect(0.075f, 0.018f, 0.004f), 0.1f, top, 0.001f, 1);
                k.On(Plastic, new Vector3(s * 0.355f, 0, z), X, Z, Y).Plate(Mold.Rect(0.018f, 0.15f, 0.004f), 0.1f, top, 0.001f, 1);
                // Corrente de elevação, elo a elo.
                for (int i = 0; i < 72; i++)
                    k.On(i % 2 == 0 ? Steel : Dark, new Vector3(s * 0.2f, 0.16f + i * 0.0245f, z + 0.02f), Z, Y, X).Plate(Mold.Rect(0.014f, 0.027f, 0.0065f, 2), -0.007f, 0.007f, 0.001f);
                k.On(Steel, new Vector3(s * 0.2f, top - 0.05f, z), Z, Y, X).Turn(28, (-0.014f, 0), (-0.014f, 0.04f), (-0.01f, 0.04f), (-0.008f, 0.032f), (0.008f, 0.032f), (0.01f, 0.04f), (0.014f, 0.04f), (0.014f, 0));
                // Perna de apoio, por baixo dos garfos, com uma roda na ponta.
                k.On(Plastic, new Vector3(s * 0.42f, 0.085f, 0.2f), X, Y, Z).Plate(Mold.Rect(0.085f, 0.075f, 0.01f), 0, 0.66f + leg, 0.003f, 1);
                foreach (int a in Sides) k.On(Plastic, new Vector3(s * 0.42f + a * 0.036f, 0, leg), Z, Y, X).Plate(Mold.Round(6, (0.82f, 0.03f, 0.02f), (0.98f, 0.03f, 0.035f), (0.97f, 0.12f, 0.04f), (0.82f, 0.122f, 0.004f)), -0.006f, 0.006f, 0.0015f, 1);
                k.On(Yellow, new Vector3(s * 0.42f, 0.055f, 0.92f + leg), Z, Y, X).Turn(32, (-0.028f, 0), (-0.028f, 0.048f), (-0.022f, 0.054f), (0.022f, 0.054f), (0.028f, 0.048f), (0.028f, 0));
                k.On(Bolt, new Vector3(s * 0.462f, 0.055f, 0.92f + leg), Z, Y, X * s).Bolt(0.02f, s);
                // Escora do mastro ao corpo.
                k.On(Plastic, new Vector3(s * 0.36f, 0, 0), Z, Y, X).Plate(new[] { new Vector2(0.1f, 1.02f), new Vector2(0.28f, 1.02f), new Vector2(0.28f, 1.5f), new Vector2(0.24f, 1.5f) }, -0.012f, 0.012f, 0.003f, 1);
            }
            foreach (var (y, h) in new[] { (top - 0.02f, 0.07f), (1.1f, 0.09f), (0.2f, 0.1f) })
                k.On(Plastic, new Vector3(0, y, z - 0.09f), Z, Y, X).Plate(Mold.Rect(0.035f, h, 0.006f), -0.36f, 0.36f, 0.003f, 1);
            k.On(Plastic, new Vector3(0, top, z), X, Z, Y).Plate(Mold.Rect(0.74f, 0.19f, 0.016f, 4), 0, 0.016f, 0.003f, 1);
            // Corpo do cilindro; a haste é à parte, porque sobe com o carro.
            k.On(Plastic, new Vector3(0, 0, z - 0.02f), X, Z, Y).Turn(28, (0.1f, 0), (0.1f, 0.034f), (0.5f, 0.034f), (0.502f, 0.04f), (0.535f, 0.04f), (0.54f, 0.034f), (0.54f, 0.016f));
            // Cabeça que lê onde está: tambor com uma janela a toda a volta. O farol fica por cima.
            Vector3 head = new Vector3(0, top + 0.016f, 0.3f);
            k.On(Plastic, head, X, Z, Y).Turn(36, (0, 0.07f), (0.012f, 0.07f), (0.018f, 0.062f), (0.04f, 0.062f), (0.042f, 0.054f), (0.042f, 0)).Turn(36, (0.085f, 0), (0.085f, 0.062f), (0.108f, 0.062f), (0.124f, 0.048f), (0.128f, 0.046f), (0.128f, 0));
            k.On("RealLens", head, X, Z, Y).Turn(36, (0.04f, 0.056f), (0.087f, 0.056f));
            k.On(Plastic, head, X, Z, Y).Turn(30, (0.192f, 0), (0.192f, 0.046f), (0.2f, 0.046f), (0.206f, 0.036f), (0.207f, 0));
        }

        // ---------- Garfos ----------

        /// <summary>Carro, encosto, garfos e a chapa larga. A altura zero é o cimo da chapa, onde a madeira pousa.</summary>
        static void Carriage(Link k, bool pallets)
        {
            const float z = 0.45f;
            foreach (float y in new[] { -0.02f, 0.3f })
                k.On(Dark, new Vector3(0, y, z), Z, Y, X).Plate(Mold.Rect(0.035f, 0.1f, 0.006f), -0.46f, 0.46f, 0.003f, 1);
            foreach (int s in Sides)
            {
                k.On(Dark, new Vector3(s * 0.25f, 0.14f, z - 0.02f), X, Y, Z).Plate(Mold.Rect(0.06f, 0.42f, 0.006f), -0.015f, 0.015f, 0.003f, 1);
                // Rolamentos dentro do mastro.
                foreach (float y in new[] { 0, 0.28f }) k.On(Steel, new Vector3(s * 0.3f, y, 0.335f), Z, Y, X).Turn(26, (-0.016f, 0), (-0.016f, 0.05f), (-0.013f, 0.054f), (0.016f, 0.054f), (0.018f, 0.05f), (0.018f, 0));
                k.On(Dark, new Vector3(s * 0.275f, 0.14f, 0.385f), Z, Y, X).Plate(Mold.Rect(0.1f, 0.4f, 0.01f), -0.008f, 0.008f, 0.002f, 1);
                k.On(Dark, new Vector3(s * 0.2f, 0.36f, 0.365f), X, Z, Y).Plate(Mold.Rect(0.05f, 0.05f, 0.006f), -0.02f, 0.02f, 0.002f, 1);
                // Encosto: moldura com duas barras.
                k.On(Dark, new Vector3(s * 0.46f, 0.36f, z), X, Z, Y).Plate(Mold.Rect(0.03f, 0.03f, 0.005f), -0.4f, 0.34f, 0.002f, 1);
                k.On(Dark, new Vector3(s * 0.155f, 0.52f, z), X, Z, Y).Plate(Mold.Rect(0.018f, 0.018f, 0.004f), -0.18f, 0.17f, 0.001f, 1);
                foreach (float x in new[] { 0.2f, 0.62f })
                {
                    if (pallets && x > 0.4f) continue;
                    // Garfo: sobe atrás, encostado ao carro, e afina para a ponta.
                    Vector3 at = new Vector3(s * x, 0, 0);
                    if (x < 0.4f) k.On(Black, at + new Vector3(0, 0.14f, z + 0.034f), X, Y, Z).Plate(Mold.Rect(0.1f, 0.42f, 0.006f), -0.016f, 0.016f, 0.003f, 1);
                    k.On(Black, at, Z, Y, X).Plate(Mold.Round(3, (z + 0.018f, -0.052f, 0.01f), (Tip - 0.2f, -0.03f, 0.02f), (Tip - 0.012f, -0.018f, 0.002f), (Tip - 0.012f, -0.012f, 0.002f), (z + 0.018f, -0.012f, 0.002f)), -0.05f, 0.05f, 0.002f, 1);
                }
            }
            // Viga que segura os garfos de fora.
            if (!pallets) k.On(Dark, new Vector3(0, -0.032f, 0.52f), Z, Y, X).Plate(Mold.Rect(0.07f, 0.038f, 0.006f), -0.68f, 0.68f, 0.002f, 1);
            k.On(Dark, new Vector3(0, 0.7f, z), Z, Y, X).Plate(Mold.Rect(0.03f, 0.03f, 0.005f), -0.475f, 0.475f, 0.002f, 1);
            if (pallets) return;
            // Chapa de aço polida, com a ponta afiada e os lados virados para cima.
            k.On(Steel, new Vector3(0, 0, 0), Z, Y, X).Plate(new[] { new Vector2(0.56f, -0.012f), new Vector2(Tip - 0.05f, -0.012f), new Vector2(Tip, -0.003f), new Vector2(Tip, -0.0005f), new Vector2(Tip - 0.004f, 0), new Vector2(0.56f, 0) }, -Wide, Wide, 0.0008f);
            foreach (int s in Sides)
            {
                k.On(Yellow, new Vector3(s * (Wide + 0.004f), 0, 0), Z, Y, X).Plate(Mold.Round(4, (0.56f, -0.016f, 0.003f), (Tip - 0.06f, -0.016f, 0.004f), (Tip - 0.14f, 0.045f, 0.02f), (0.56f, 0.045f, 0.01f)), -0.004f, 0.004f, 0.001f, 1);
                for (int i = 0; i < 4; i++) k.On(Bolt, new Vector3(s * (Wide + 0.008f), 0.014f, 0.64f + i * 0.2f), Z, Y, X * s).Bolt(0.013f, i);
            }
            // Calha onde as barras da tesoura sobem e descem.
            foreach (int s in Sides) k.On(Alu, new Vector3(s * 0.36f, 0.32f, Hinge - 0.012f), X, Y, Z).Plate(Mold.Rect(0.05f, 0.62f, 0.005f), -0.012f, 0.006f, 0.0015f, 1);
        }

        /// <summary>Barra que empurra, com uma ventosa por barrote. A origem é a ponta das ventosas.</summary>
        static void Pusher(Link k)
        {
            k.On(Alu, new Vector3(0, 0.052f, -0.036f), Z, Y, X).Plate(RealControl.Extrusion(0.03f, 0.066f, 1, 2, 0.004f, 0.007f), -Wide + 0.02f, Wide - 0.02f);
            foreach (int s in Sides)
            {
                k.On(Rubber, new Vector3(s * (Wide - 0.02f), 0.052f, -0.036f), Z, Y, X * s).Plate(Mold.Rect(0.032f, 0.068f, 0.004f), 0, 0.004f, 0.001f);
                k.On(Alu, new Vector3(s * 0.36f, 0.32f, -0.052f), X, Y, Z).Plate(Mold.Rect(0.05f, 0.62f, 0.005f), -0.006f, 0.006f, 0.0015f, 1);
                k.On(Dark, new Vector3(s * 0.335f, 0.11f, -0.045f), Z, Y, X).Plate(new[] { new Vector2(0, -0.03f), new Vector2(0.024f, -0.03f), new Vector2(0.024f, -0.02f), new Vector2(0.006f, 0.11f), new Vector2(0, 0.11f) }, -0.004f, 0.004f, 0.001f, 1);
                for (int i = 0; i < 3; i++)
                {
                    float x = s * RealEntry.Lane * (i + 0.5f);
                    Vector3 p = new Vector3(x, 0.045f, 0);
                    k.On(Bolt, p, X, Y, Z).Turn(20, (-0.024f, 0), (-0.024f, 0.011f), (-0.014f, 0.011f), (-0.014f, 0));
                    // Ventosa de fole.
                    k.On(Rubber, p, X, Y, Z).Turn(28, (-0.016f, 0.012f), (-0.013f, 0.021f), (-0.01f, 0.014f), (-0.006f, 0.023f), (-0.0035f, 0.018f), (0, 0.029f), (0, 0));
                    k.On(Air, p + new Vector3(0, 0.034f, -0.036f), X, Z, Y).Plate(Mold.Hex(0.014f, 0), 0.0055f, 0.011f, 0.001f).Turn(14, (0.011f, 0.0065f), (0.022f, 0.0065f), (0.022f, 0));
                }
            }
            // Tubo do vácuo, de uma ventosa à outra.
            k.On(Air, default, X, Y, Z).Pipe(0.0048f, 0.015f, new Vector3(-0.78f, 0.104f, -0.036f), new Vector3(0.78f, 0.104f, -0.036f));
            k.On(Yellow, new Vector3(0, 0.145f, -0.04f), X, Y, Z).Plate(Mold.Rect(0.34f, 0.05f, 0.01f), -0.004f, 0.004f, 0.0015f, 1);
        }

        /// <summary>Duas tesouras de três cruzes, uma de cada lado.</summary>
        void Scissors()
        {
            var one = new Mold();
            one.Axes(default, Y, Z, X).Plate(Mold.Rect(0.03f, Bar + 0.03f, 0.0145f, 5), -0.004f, 0.004f, 0.0012f, 1);
            foreach (float e in new[] { -Bar / 2, 0, Bar / 2 }) foreach (int s in Sides) one.Axes(new Vector3(0, 0, e), Z, Y, X * s).Turn(16, (0.0035f, 0.009f), (0.0065f, 0.009f), (0.0075f, 0.007f), (0.0075f, 0));
            Mesh mesh = null;
            for (int i = 0; i < 12; i++)
            {
                var go = mesh ? Kit.Show("Barra", carriage.t, mesh, Mats.Sample(Dark)) : one.Show("Barra", carriage.t, Mats.Sample(Dark));
                mesh = go.GetComponent<MeshFilter>().sharedMesh;
                bars.Add(go.transform);
                Triangles += one.Triangles;
            }
        }

        /// <summary>Altura a que a madeira pousa, e quanto o empurrador já avançou.</summary>
        public void Pose(float high, float reach)
        {
            carriage.t.localPosition = Y * high;
            rod.t.localPosition = new Vector3(0, 0.5f, 0.315f);
            rod.t.localScale = new Vector3(1, Mathf.Max(0.05f, high - 0.12f), 1);
            if (pallets)
            {
                // O cabo volta a ser moldado de cada vez: só quando os garfos mexem.
                if (Mathf.Abs(high - posed) < 0.001f) return;
                posed = high;
            }
            else pusher.t.localPosition = Z * (Cup + reach);
            float from = Hinge, step = (Cup + reach - 0.058f - from) / 3, tall = Mathf.Sqrt(Mathf.Max(0.0001f, Bar * Bar - step * step));
            const float low = 0.06f;
            for (int i = 0; i < bars.Count; i++)
            {
                int cell = i / 4, side = Sides[i % 2];
                bool up = i % 4 < 2;
                bars[i].localPosition = new Vector3(side * (0.36f + (up ? 0.0045f : -0.0045f)), low + tall / 2, from + (cell + 0.5f) * step);
                bars[i].localRotation = Quaternion.LookRotation(new Vector3(0, up ? tall : -tall, step), Y);
            }
            hose.Set(new Vector3(0.12f, 1.14f, 0.1f), new Vector3(0.12f, 1.3f, 0.13f), new Vector3(0.12f, 1.42f, 0.22f), new Vector3(0.12f, Mathf.Lerp(1.3f, high + 0.5f, 0.6f), 0.36f), new Vector3(0.12f, high + 0.45f, 0.4f), new Vector3(0.12f, high + 0.32f, 0.43f));
        }
    }

    /// <summary>
    /// Estante de onde a empilhadora tira os barrotes: cada prateleira são duas vigas, para a chapa dos garfos encostar e as
    /// ventosas puxarem os 6 de uma vez. A frente está em z = 0, virada para -Z.
    /// </summary>
    public sealed class RealRack
    {
        public const int Levels = 5;
        /// <summary>Onde fica a ponta de trás dos barrotes.</summary>
        public const float Rest = 0.02f;
        public static float High(int level) => 0.3f + level * 0.25f;
        public readonly Transform t;
        public int Triangles { get; }

        public RealRack(Transform parent)
        {
            t = new GameObject("Estante realista").transform;
            t.SetParent(parent, false);
            var k = new Link("Estante", t);
            Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
            const float wide = 0.99f, top = 1.66f;
            var depth = new[] { 0.1f, 0.62f };
            var post = RealControl.Extrusion(0.08f, 0.07f, 1, 1, 0.012f, 0.02f);
            foreach (int s in new[] { -1, 1 })
            {
                foreach (float z in depth)
                {
                    Vector3 p = new Vector3(s * wide, 0, z);
                    k.On("RealTeal", p, X, Z, Y).Plate(post, 0.008f, top, 0.001f, 1);
                    k.On("RealTeal", p, X, Z, Y).Plate(Mold.Rect(0.16f, 0.15f, 0.01f), 0, 0.01f, 0.002f, 1);
                    k.On("RealRubber", p, X, Z, Y).Plate(Mold.Rect(0.084f, 0.074f, 0.006f), top - 0.001f, top + 0.006f, 0.002f);
                    foreach (int a in new[] { -1, 1 }) k.On("RealBolt", p + new Vector3(a * 0.06f, 0.01f, 0), X, Z, Y).Nut(0, 0.022f, 0.011f, a + z).Thread(0.01f, 0.028f, 0.007f);
                    // Furos de encaixe ao longo do poste.
                    for (float y = 0.12f; y < top - 0.05f; y += 0.05f) k.On("RealBlack", p + new Vector3(s * 0.04f, y, 0), Z, Y, X * s).Plate(Mold.Rect(0.014f, 0.022f, 0.005f, 2), 0, 0.0006f);
                }
                // Travessas de lado, a direito e na diagonal.
                for (int i = 0; i < 3; i++)
                {
                    Vector3 a = new Vector3(s * wide, 0.2f + i * 0.46f, depth[i % 2]), b = new Vector3(s * wide, 0.66f + i * 0.46f, depth[1 - i % 2]), d = (b - a).normalized;
                    k.On("RealGalva", a, X, Vector3.Cross(d, X), d).Plate(Mold.Rect(0.02f, 0.032f, 0.004f), 0.03f, (b - a).magnitude - 0.03f, 0.001f, 1);
                }
                foreach (float y in new[] { 0.14f, 1.58f }) k.On("RealGalva", new Vector3(s * wide, y, 0), X, Y, Z).Plate(Mold.Rect(0.02f, 0.032f, 0.004f), depth[0] + 0.03f, depth[1] - 0.03f, 0.001f, 1);
                // Proteção amarela no pé da frente.
                k.On("RealYellow", new Vector3(s * wide, 0.185f, depth[0] - 0.06f), X, Y, -Z).Plate(Mold.Rect(0.13f, 0.34f, 0.012f), -0.005f, 0.005f, 0.002f, 1);
            }
            for (int i = 0; i < Levels; i++)
                foreach (float z in depth)
                {
                    float y = High(i);
                    k.On("RealYellow", new Vector3(0, y - 0.0325f, z), Z, Y, X).Plate(Mold.Rect(0.045f, 0.065f, 0.006f), -wide + 0.045f, wide - 0.045f, 0.001f, 1);
                    foreach (int s in new[] { -1, 1 })
                    {
                        k.On("RealYellow", new Vector3(s * (wide - 0.042f), y - 0.05f, z), Z, Y, X).Plate(Mold.Rect(0.066f, 0.13f, 0.006f), -0.003f, 0.003f, 0.001f, 1);
                        k.On("RealBolt", new Vector3(s * (wide - 0.046f), y - 0.095f, z), Z, Y, X * -s).Bolt(0.014f, i + s);
                    }
                }
            k.On("RealLabel", new Vector3(0, High(0) - 0.0325f, depth[0] - 0.0232f), -X, Y, -Z).Label(new Vector2(-0.6f, 0), 0.1f, 0.05f, 0, new Rect(0.5f, 0, 0.5f, 0.5f));
            Triangles = k.Show();
        }
    }
}
