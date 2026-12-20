using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Estação de entrada com o pormenor de uma a sério (ver Conceitos/estacao-5-entrada.jpg): mesa de rolos com lugar para
    /// 6 barrotes, correntes que sobem entre os rolos e levam um de cada vez ao meio, dois cilindros que o alinham, e um
    /// pórtico com luz e sensor à saída. Ocupa as mesmas 3 por 2 células da entrada do jogo. As peças andam para +Z e saem
    /// em x = 0; a empilhadora chega por -Z.
    /// </summary>
    public sealed class RealEntry
    {
        const float T = BeltPath.Top;
        /// <summary>Distância entre barrotes lado a lado, e onde fica a ponta de trás deles, em z.</summary>
        public const float Lane = 0.3f, Rest = -0.62f;
        /// <summary>Sítio do sensor e fim dos cilindros que alinham, em z.</summary>
        public const float SensorAt = 0.8f, Past = 0.6f;
        /// <summary>Quanto as correntes levantam um barrote.</summary>
        public const float Rise = 0.006f;
        const float Pitch = 0.12f, R = 0.034f, Half = 1.36f, Low = T - 0.27f, Front = 0.6f, Step = 0.0254f, GuideZ = 0.47f, PostX = 0.64f;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static readonly Rect Danger = new Rect(0, 0, 0.5f, 1), Plaque = new Rect(0.5f, 0, 0.5f, 0.5f);
        const string Teal = "RealTeal", Yellow = "RealYellow", Dark = "RealFrame", Grey = "RealCabinet", Bolt = "RealBolt", Steel = "RealSteel", Galva = "RealGalva",
            Rubber = "RealRubber", Alu = "RealAlu", Black = "RealBlack", Sign = "RealLabel", Red = "RealRed", Tube = "RealHose", Air = "RealAir";

        public readonly Transform t;
        public int Triangles { get; private set; }
        readonly List<Transform> rollers = new List<Transform>();
        readonly Link[] lifts = new Link[2], plates = new Link[2];
        readonly Transform[] chains = new Transform[2];
        readonly float[] moved = new float[2];
        readonly GameObject[] green, amber, red;
        /// <summary>O que o ecrã mostra: a andar, à espera e parada.</summary>
        readonly GameObject[] screens = new GameObject[3];
        readonly Link door, knob;
        readonly Transform ray;

        public RealEntry(Transform parent)
        {
            t = new GameObject("Entrada realista").transform;
            t.SetParent(parent, false);
            var table = new Link("Mesa", t);
            Table(table);
            Neck(table);
            Triangles += table.Show();
            var gate = new Link("Portal", t);
            Gate(gate);
            Triangles += gate.Show();
            // O quadro fica de lado, virado para quem passa, com o ecrã e o botão de stop à mão.
            door = new Link("Quadro", t);
            Cabinet(door);
            knob = new Link("Stop", door.t);
            Knob(knob);
            Triangles += door.Show() + knob.Show();
            door.t.localRotation = Turned;
            door.t.localPosition = Door - Turned * Box;
            for (int i = 0; i < 3; i++)
            {
                var glass = new Mold();
                glass.Axes(Box + ScreenAt - Z * 0.0136f, X, Y, -Z).Label(default, ScreenWide, ScreenHigh, 0, new Rect(0, 0, 1, 1));
                screens[i] = glass.Show("Ecrã", door.t, Faces[i]);
                screens[i].GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Rollers();
            for (int i = 0; i < 2; i++)
            {
                lifts[i] = new Link("Correntes", t);
                Lift(lifts[i], Sides[i]);
                var strand = new Link("Elos", lifts[i].t);
                Strand(strand, Sides[i]);
                chains[i] = strand.t;
                plates[i] = new Link("Guia", t);
                Guide(plates[i], Sides[i]);
                Triangles += lifts[i].Show() + strand.Show() + plates[i].Show();
            }
            Cables();

            GameObject[] Lights(Color bar, int lamp, int row)
            {
                var m = new Mold();
                foreach (int s in Sides) m.Axes(new Vector3(0, 1.8f, SensorAt + s * 0.1065f), X, Y, Z * s).Plate(Mold.Rect(0.72f, 0.034f, 0.012f, 4), 0, 0.005f, 0.0015f);
                var go = m.Show("Luz", t, RealControl.Glowing(bar, null));
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var top = RealSaw.Lamp(door.t, lamp, default);
                top.transform.localPosition = Tower + Y * ((0.71f + row * 0.04f) * Big);
                top.transform.localScale = Vector3.one * Big;
                return new[] { go, top };
            }
            green = Lights(new Color(0.06f, 1, 0.3f) * 2.4f, Pal.GlowGreen, 0);
            amber = Lights(new Color(1, 0.5f, 0.05f) * 2.2f, Pal.GlowWarm, 1);
            red = Lights(new Color(1, 0.06f, 0.03f) * 2.4f, Pal.GlowRed, 2);
            var beam = new Mold().Plate(Mold.Rect(1, 1, 0), 0, 1).Show("Laser", t, RealControl.Glowing(new Color(1, 0.05f, 0.03f) * 2.4f, null));
            beam.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ray = beam.transform;
            ray.localRotation = Quaternion.Euler(0, -90, 0);

            Ready(true);
            Seen(-9);
            for (int i = 0; i < 2; i++) { Carry(Sides[i], 0, 0); }
            Align(0);
        }

        // ---------- Mesa ----------

        static float RollZ(int i) => -0.92f + i * Pitch;

        /// <summary>Chapa comprida ao longo de um lado, com aba em cima e parafusos desencontrados.</summary>
        static void Panel(Link k, Vector3 a, Vector3 b, Vector3 outward, float top)
        {
            Vector3 along = (b - a).normalized, mid = (a + b) / 2;
            float len = (b - a).magnitude, high = top - Low;
            k.On(Teal, mid + Y * (Low + high / 2), along, Y, outward).Plate(Mold.Rect(len, high, 0.006f), -0.012f, 0, 0.0022f, 1);
            // Abas dobradas para dentro, em cima e em baixo.
            foreach (float y in new[] { top - 0.004f, Low + 0.004f })
                k.On(Teal, mid + Y * y - outward * 0.033f, along, outward, Y).Plate(Mold.Rect(len - 0.004f, 0.062f, 0.003f), -0.004f, 0.004f, 0.0012f, 1);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.34f));
            for (int i = 0; i < n; i++)
                foreach (float y in new[] { Low + 0.05f, top - 0.06f })
                    k.On(Bolt, a + along * (len * (i + 0.5f) / n + (y > Low + 0.1f ? 0.03f : -0.03f)) + Y * y, along, Y, outward).Bolt(0.016f, i * 1.7f + y * 9);
        }

        static void Table(Link k)
        {
            const float back = -0.985f, high = T + 0.02f, sill = T - 0.014f;
            Panel(k, new Vector3(-Half, 0, back), new Vector3(Half, 0, back), -Z, sill);
            foreach (int s in Sides)
            {
                Panel(k, new Vector3(s * 1.38f, 0, back + 0.006f), new Vector3(s * 1.38f, 0, Front), X * s, high);
                Panel(k, new Vector3(s * 0.47f, 0, Front), new Vector3(s * 1.37f, 0, Front), Z, high);
                // Calha por dentro, onde os veios dos rolos acabam.
                k.On(Dark, new Vector3(s * 1.335f, T - 0.06f, (back + Front) / 2), Z, Y, X * s).Plate(Mold.Rect(Front - back - 0.06f, 0.12f, 0.006f), -0.004f, 0.004f, 0.001f, 1);
                for (int i = 0; i < 13; i++) k.On(Bolt, new Vector3(s * 1.331f, T - R - 0.002f, RollZ(i)), Z, Y, X * -s).Bolt(0.016f, i * 1.3f);
                foreach (bool rear in new[] { true, false })
                {
                    // Cantos amarelos contra as pancadas da empilhadora. À frente, só uma chapa do lado de fora.
                    float y0 = Low + 0.004f, y1 = high + 0.004f;
                    if (rear)
                    {
                        var l = Mold.Thick(Mold.Bend(0.022f, 6, new Vector2(-0.12f, 0), new Vector2(0, 0), new Vector2(0, -0.12f)), 0.008f);
                        k.On(Yellow, new Vector3(s * 1.386f, 0, back - 0.006f), X * s, -Z, Y).Sweep(l, new List<(Vector3, Vector3, float)> { (Z * y0, X, 0), (Z * y1, X, y1 - y0) });
                        foreach (float y in new[] { y0 + 0.04f, y1 - 0.04f })
                        {
                            k.On(Bolt, new Vector3(s * 1.326f, y, back - 0.01f), X, Y, -Z).Bolt(0.014f, y * 40);
                            k.On(Bolt, new Vector3(s * 1.39f, y, back + 0.07f), Z, Y, X * s).Bolt(0.014f, y * 30);
                        }
                    }
                    // Pés de tubo quadrado, com prato regulável e chapa soldada em cima.
                    Vector3 leg = new Vector3(s * 1.3f, 0, rear ? -0.905f : 0.51f);
                    k.On(Teal, leg, X, Z, Y).Plate(Mold.Rect(0.11f, 0.11f, 0.012f, 4), 0.085f, T - 0.13f, 0.002f, 1);
                    k.On(Teal, leg, X, Z, Y).Plate(Mold.Rect(0.15f, 0.15f, 0.012f), Low - 0.008f, Low, 0.0015f, 1);
                    RealControl.Foot(k, leg, 0.085f);
                }
            }
            // Tabuleiro por baixo dos rolos, e as vigas que o seguram.
            k.On("RealBed", new Vector3(0, T - 0.17f, (back + Front) / 2), X, Z, Y).Plate(Mold.Rect(2.66f, 1.54f, 0.004f), -0.003f, 0.003f, 0.0008f);
            foreach (float z in new[] { -0.62f, -0.02f, 0.4f }) k.On(Galva, new Vector3(0, T - 0.205f, z), Z, Y, X).Plate(Mold.Rect(0.05f, 0.06f, 0.005f), -1.34f, 1.34f, 0.001f);
            // Motor dos rolos, pendurado por baixo, com alhetas.
            Vector3 m = new Vector3(0.72f, 0.15f, -0.32f);
            var fins = new List<(float, float)> { (-0.15f, 0), (-0.15f, 0.044f), (-0.145f, 0.052f), (-0.11f, 0.052f) };
            for (int i = 0; i < 13; i++) fins.AddRange(new[] { (-0.104f + i * 0.0125f, 0.0505f), (-0.103f + i * 0.0125f, 0.0585f), (-0.0995f + i * 0.0125f, 0.0585f), (-0.0985f + i * 0.0125f, 0.0505f) });
            fins.AddRange(new[] { (0.066f, 0.0505f), (0.068f, 0.062f), (0.08f, 0.062f), (0.082f, 0) });
            k.On("RealCast", m, Z, Y, X).Turn(32, fins.ToArray());
            k.On("RealCast", m + X * 0.14f, Z, Y, X).Plate(Mold.Rect(0.13f, 0.14f, 0.02f, 4), -0.06f, 0.06f, 0.006f, 1);
            k.On(Galva, new Vector3(m.x + 0.02f, Low + 0.012f, m.z), X, Z, Y).Plate(Mold.Rect(0.42f, 0.16f, 0.008f), -0.004f, 0.004f, 0.001f, 1);
            // Sinal e chapa de características.
            k.On(Sign, new Vector3(1.12f, 0, back - 0.0004f), -X, Y, -Z).Label(new Vector2(0, T - 0.14f), 0.12f, 0.12f, 0, Danger).Label(new Vector2(0.17f, T - 0.14f), 0.14f, 0.07f, 0, Plaque);
        }

        /// <summary>Bocado estreito entre a mesa e o tapete, por baixo do pórtico.</summary>
        static void Neck(Link k)
        {
            foreach (int s in Sides)
            {
                var c = Mold.Thick(Mold.Bend(0.006f, 3, new Vector2(s * 0.395f, T + 0.006f), new Vector2(s * 0.43f, T + 0.006f), new Vector2(s * 0.43f, T - 0.15f), new Vector2(s * 0.395f, T - 0.15f)), 0.004f);
                k.On(Galva, default, X, Y, Z).Sweep(c, new List<(Vector3, Vector3, float)> { (Z * (Front + 0.002f), X, 0), (Z * 0.985f, X, 0.383f) });
                for (int i = 0; i < 3; i++) k.On(Bolt, new Vector3(s * 0.432f, T - R - 0.002f, 0.67f + i * Pitch), Z, Y, X * s).Bolt(0.016f, i);
                Vector3 leg = new Vector3(s * 0.402f, 0, 0.93f);
                k.On(Galva, leg, X, Z, Y).Plate(Mold.Rect(0.046f, 0.056f, 0.007f), 0.08f, T - 0.04f, 0.001f, 1);
                RealControl.Foot(k, leg, 0.08f);
            }
            k.On(Galva, new Vector3(0, 0.17f, 0.93f), Z, Y, X).Plate(Mold.Rect(0.03f, 0.04f, 0.004f), -0.38f, 0.38f, 0.0008f);
        }

        void Rollers()
        {
            void Row(float half, int count, float from)
            {
                var one = new Mold();
                one.Turn(28, (-half - 0.02f, 0), (-half - 0.02f, 0.008f), (-half, 0.008f), (-half, R - 0.007f), (-half + 0.003f, R - 0.002f), (-half + 0.005f, R), (half - 0.005f, R), (half - 0.003f, R - 0.002f), (half, R - 0.007f),
                    (half, 0.008f), (half + 0.02f, 0.008f), (half + 0.02f, 0));
                Mesh mesh = null;
                for (int i = 0; i < count; i++)
                {
                    var go = mesh ? Kit.Show("Rolo", t, mesh, Mats.Sample("RealRoll")) : one.Show("Rolo", t, Mats.Sample("RealRoll"));
                    mesh = go.GetComponent<MeshFilter>().sharedMesh;
                    go.transform.localPosition = new Vector3(0, T - R - 0.001f, from + i * Pitch);
                    go.transform.localRotation = Quaternion.LookRotation(X, Y) * Quaternion.Euler(0, 0, i * 77);
                    rollers.Add(go.transform);
                    Triangles += one.Triangles;
                }
            }
            Row(1.305f, 13, RollZ(0));
            Row(0.385f, 3, 0.67f);
        }

        // ---------- Correntes ----------

        /// <summary>Cada lado tem duas correntes, em intervalos diferentes dos do outro, para todas chegarem ao meio.</summary>
        static float[] ChainZ(int side) => side > 0 ? new[] { RollZ(3) + Pitch / 2, RollZ(6) + Pitch / 2 } : new[] { RollZ(4) + Pitch / 2, RollZ(7) + Pitch / 2 };
        const float ChainFrom = -0.11f, ChainTo = 0.98f;

        /// <summary>Guias das correntes, com uma tampa redonda em cada ponta e um cilindro que as levanta.</summary>
        static void Lift(Link k, int side)
        {
            foreach (float z in ChainZ(side))
            {
                k.On(Dark, new Vector3(0, 0, z), X * side, Y, Z).Plate(Mold.Round(3, (ChainFrom, T - 0.1f, 0.01f), (ChainTo, T - 0.1f, 0.01f), (ChainTo, T - 0.017f, 0.004f), (ChainFrom, T - 0.017f, 0.004f)), -0.009f, 0.009f, 0.0015f, 1);
                foreach (float x in new[] { ChainFrom + 0.002f, ChainTo - 0.002f })
                {
                    k.On(Steel, new Vector3(x * side, T - 0.043f, z), X, Y, Z).Turn(24, (-0.0135f, 0), (-0.0135f, 0.036f), (-0.0125f, 0.037f), (0.0125f, 0.037f), (0.0135f, 0.036f), (0.0135f, 0));
                    k.On(Bolt, new Vector3(x * side, T - 0.043f, z - 0.0135f), X, Y, -Z).Bolt(0.013f, x);
                }
            }
            var all = ChainZ(side);
            foreach (float x in new[] { 0.14f, 0.82f })
            {
                k.On(Alu, new Vector3(x * side, T - 0.115f, (all[0] + all[1]) / 2), X, Y, Z).Plate(Mold.Rect(0.04f, 0.03f, 0.003f), -0.2f, 0.2f, 0.001f);
                k.On(Alu, new Vector3(x * side, 0, (all[0] + all[1]) / 2), X, Z, Y).Turn(20, (T - 0.165f, 0), (T - 0.165f, 0.026f), (T - 0.135f, 0.026f), (T - 0.135f, 0.01f), (T - 0.11f, 0.01f));
            }
        }

        /// <summary>Elos com uma almofada de borracha em cima. A corrente anda uma divisão e volta atrás: parece que não acaba.</summary>
        static void Strand(Link k, int side)
        {
            int n = Mathf.FloorToInt((ChainTo - ChainFrom - 0.1f) / Step);
            foreach (float z in ChainZ(side))
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = new Vector3((ChainFrom + 0.05f + i * Step) * side, T - 0.011f, z);
                    k.On(Rubber, p, X, Z, Y).Plate(Mold.Rect(0.02f, 0.023f, 0.004f, 2), 0.001f, 0.0085f, 0.0012f);
                    foreach (int s in Sides) k.On(Steel, p + Z * (s * 0.0105f), X, Y, Z).Plate(Mold.Rect(0.023f, 0.009f, 0.004f, 2), -0.0012f, 0.0012f);
                }
        }

        // ---------- Cilindros que alinham ----------

        const float Open = 0.33f, Shut = 0.088f;

        /// <summary>Chapa com borracha e a haste dela. A origem é a face que toca na madeira.</summary>
        static void Guide(Link k, int side)
        {
            Vector3 o = new Vector3(0, T + 0.062f, GuideZ), outward = X * side;
            k.On(Steel, o, Z, Y, outward).Plate(Mold.Round(4, (-0.1f, -0.052f, 0.006f), (0.1f, -0.052f, 0.006f), (0.1f, 0.052f, 0.014f), (-0.1f, 0.052f, 0.014f)), 0.006f, 0.013f, 0.001f);
            k.On(Rubber, o - Y * 0.012f, Z, Y, outward).Plate(Mold.Rect(0.186f, 0.066f, 0.006f), 0, 0.0065f, 0.002f);
            // Aba dobrada para fora, para o barrote não bater na ponta da chapa.
            k.On(Steel, o + new Vector3(side * 0.0095f, 0, -0.098f), (outward * 0.6f - Z).normalized, Y, (outward + Z * 0.6f).normalized).Plate(Mold.Rect(0.06f, 0.104f, 0.006f), -0.0035f, 0.0035f, 0.001f);
            k.On(Alu, o, Z, Y, outward).Plate(Mold.Rect(0.07f, 0.06f, 0.006f), 0.013f, 0.027f, 0.002f, 1);
            foreach (int a in Sides) k.On(Bolt, o + new Vector3(side * 0.027f, 0, a * 0.026f), Z, Y, outward).Bolt(0.011f, a);
            k.On(Steel, o, Z, Y, outward).Turn(20, (0.02f, 0), (0.02f, 0.0095f), (0.36f, 0.0095f), (0.36f, 0));
            foreach (int a in Sides) k.On(Steel, o + new Vector3(0, -0.03f, a * 0.034f), Z, Y, outward).Turn(16, (0.013f, 0), (0.013f, 0.006f), (0.36f, 0.006f), (0.36f, 0));
        }

        /// <summary>Corpo do cilindro, preso ao painel da frente por uma consola.</summary>
        static void Cylinder(Link k, int side)
        {
            Vector3 c = new Vector3(0, T + 0.062f, GuideZ), outward = X * side;
            const float a = 0.385f, b = 0.715f;
            RealControl.Bar(k, Alu, c + outward * a, c + outward * b, Y, RealControl.Extrusion(0.062f, 0.062f, 1, 1), new Vector2(0.062f, 0.062f), false);
            foreach (var (x0, x1) in new[] { (a - 0.022f, a + 0.004f), (b - 0.004f, b + 0.022f) })
            {
                k.On(Black, c, Z, Y, outward).Plate(Mold.Rect(0.07f, 0.07f, 0.006f), x0, x1, 0.002f, 1);
                foreach (int p in Sides) foreach (int q in Sides)
                        k.On(Bolt, c + new Vector3(side * (x0 < a ? x0 : x1), p * 0.025f, q * 0.025f), Z, Y, outward * (x0 < a ? -1 : 1)).Bolt(0.009f, p + q * 2);
            }
            // Casquilhos das guias.
            foreach (int q in Sides) k.On(Alu, c + new Vector3(0, -0.03f, q * 0.034f), Z, Y, outward).Turn(18, (a - 0.02f, 0.006f), (a - 0.02f, 0.013f), (a + 0.11f, 0.013f), (a + 0.11f, 0));
            foreach (float x in new[] { a + 0.02f, b - 0.02f })
                k.On(Air, c + new Vector3(side * x, 0.031f, 0), X, Z, Y).Plate(Mold.Hex(0.016f, 0), 0, 0.006f, 0.001f).Turn(16, (0.006f, 0.0075f), (0.018f, 0.0075f), (0.02f, 0.006f), (0.02f, 0));
            // Consola: chapa por cima dos rolos, com dois esquadros até ao painel.
            k.On(Dark, new Vector3(side * 0.55f, T + 0.024f, 0.51f), X, Z, Y).Plate(Mold.Rect(0.3f, 0.2f, 0.01f), -0.004f, 0.004f, 0.001f, 1);
            foreach (float x in new[] { 0.42f, 0.68f }) k.On(Bolt, new Vector3(side * x, T + 0.028f, 0.585f), X, Z, Y).Bolt(0.014f, x * 30);
        }

        // ---------- Pórtico e quadro ----------

        static void Gate(Link k)
        {
            const float w = 0.16f, d = 0.2f, high = 1.9f;
            foreach (int s in Sides)
            {
                Vector3 p = new Vector3(s * PostX, 0, SensorAt);
                k.On(Teal, p, X, Z, Y).Plate(Mold.Rect(w, d, 0.012f, 4), 0.012f, high - 0.2f, 0.001f, 1).Plate(Mold.Rect(0.27f, 0.36f, 0.012f), 0, 0.014f, 0.002f, 1);
                foreach (int a in Sides) foreach (int b in Sides)
                        k.On(Bolt, p + new Vector3(a * 0.107f, 0.014f, b * 0.15f), X, Z, Y).Turn(20, (0, 0.022f), (0.003f, 0.022f), (0.004f, 0.02f), (0.004f, 0)).Nut(0.004f, 0.026f, 0.012f, a + b).Thread(0.014f, 0.034f, 0.008f);
                // Esquadros soldados no pé.
                foreach (int e in Sides)
                    k.On(Teal, p + new Vector3(0, 0.014f, e * d / 2), Z * e, Y, X).Plate(new[] { new Vector2(0, 0), new Vector2(0.062f, 0), new Vector2(0.062f, 0.01f), new Vector2(0.01f, 0.1f), new Vector2(0, 0.1f) }, -0.005f, 0.005f, 0.001f, 1);
                // Sensor, com a janela virada para o meio, e a chapa que o prende.
                Vector3 eye = new Vector3(s * (PostX - w / 2), T + 0.05f, SensorAt);
                k.On(Yellow, eye, Z, Y, X * -s).Plate(Mold.Rect(0.09f, 0.15f, 0.008f), 0, 0.005f, 0.001f, 1);
                foreach (int b in Sides) k.On(Bolt, eye + new Vector3(-s * 0.005f, b * 0.06f, 0), Z, Y, X * -s).Bolt(0.011f, b);
                k.On(Tube, eye, Z, Y, X * -s).Plate(Mold.Rect(0.05f, 0.08f, 0.008f), 0.004f, 0.04f, 0.003f, 1);
                k.On(Red, eye - X * (s * 0.04f), Z, Y, X * -s).Turn(20, (0, 0.013f), (0.002f, 0.012f), (0.003f, 0));
                // Tampa de visita na face de trás, e um sinal.
                k.On(Teal, p + new Vector3(0, 1.2f, -d / 2), X, Y, -Z).Plate(Mold.Rect(0.1f, 0.2f, 0.012f), 0, 0.004f, 0.0012f, 1);
                foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, p + new Vector3(a * 0.038f, 1.2f + b * 0.088f, -d / 2 - 0.004f), X, Y, -Z).Bolt(0.009f, a + b);
                k.On(Sign, p + new Vector3(0, 0.95f, -d / 2 - 0.0006f), -X, Y, -Z).Label(default, 0.1f, 0.1f, 0, Danger);
            }
            // Travessa, com os cantos cortados em esquadria: vê-se a linha da soldadura.
            foreach (int s in Sides)
                k.On(Teal, new Vector3(s * PostX, high - 0.1f, SensorAt), X, Y, Z).Plate(Mold.Rect(w, 0.2f, 0.012f, 4), -d / 2, d / 2, 0.002f, 1);
            k.On(Teal, new Vector3(0, high - 0.1f, SensorAt), Z, Y, X).Plate(Mold.Rect(d, 0.2f, 0.012f, 4), -PostX + w / 2, PostX - w / 2, 0.001f, 1);
            // Caixa da barra de luz, dos dois lados.
            foreach (int s in Sides)
            {
                k.On(Tube, new Vector3(0, high - 0.1f, SensorAt + s * d / 2), X, Y, Z * s).Plate(Mold.Rect(0.78f, 0.066f, 0.02f, 5), 0, 0.0075f, 0.002f);
                foreach (int a in Sides) k.On(Bolt, new Vector3(a * 0.375f, high - 0.1f, SensorAt + s * (d / 2 + 0.0075f)), X, Y, Z * s).Bolt(0.008f, a);
            }
            foreach (int s in Sides) Cylinder(k, s);
            // Bloco das válvulas do ar, no painel da frente.
            Vector3 v = new Vector3(-0.98f, T - 0.1f, Front);
            k.On(Alu, v, X, Y, Z).Plate(Mold.Rect(0.22f, 0.05f, 0.005f), 0, 0.04f, 0.002f, 1);
            for (int i = 0; i < 4; i++)
            {
                k.On(Tube, v + new Vector3(-0.078f + i * 0.052f, 0.062f, 0.02f), X, Z, Y).Plate(Mold.Rect(0.044f, 0.036f, 0.004f), -0.038f, 0.03f, 0.002f, 1);
                k.On(Air, v + new Vector3(-0.078f + i * 0.052f, 0, 0.04f), X, Y, Z).Turn(14, (0, 0.0075f), (0.012f, 0.0075f), (0.014f, 0.006f), (0.014f, 0));
            }
        }

        static readonly Vector3 Box = new Vector3(1.1f, 1.2f, 0.7f);
        /// <summary>Coluna de luzes: a mesma da máquina, maior.</summary>
        const float Big = 1.5f;
        static readonly Vector3 Tower = new Vector3(Box.x - 0.1f, Box.y + 0.366f - 0.568f * Big, Box.z + 0.1f);

        /// <summary>Onde fica o meio da porta do quadro. O resto dele desenha-se como se estivesse em Box, virado para -Z.</summary>
        static readonly Vector3 Door = new Vector3(1.42f, 1.2f, 0.74f), ScreenAt = new Vector3(0, 0.205f, 0), StopAt = new Vector3(0.06f, 0.013f, 0);
        static readonly Quaternion Turned = Quaternion.Euler(0, -90, 0);
        const float ScreenWide = 0.304f, ScreenHigh = 0.19f;

        /// <summary>Cogumelo vermelho do botão de stop. Anda para dentro quando se carrega.</summary>
        static void Knob(Link k)
        {
            Vector3 stop = Box + StopAt;
            k.On(Dark, stop, X, Y, -Z).Turn(24, (0.014f, 0.026f), (0.019f, 0.0245f), (0.019f, 0));
            k.On(Red, stop, X, Y, -Z).Turn(32, (0.016f, 0.017f), (0.033f, 0.017f), (0.034f, 0.032f), (0.038f, 0.035f), (0.046f, 0.035f), (0.052f, 0.03f), (0.055f, 0.02f), (0.056f, 0));
        }

        static Material[] faces;
        static Material[] Faces => faces != null && faces[0] ? faces : faces = System.Array.ConvertAll(new[] { 0, 1, 2 }, i => RealControl.Glowing(Color.white * 1.15f, Picture(i)));

        /// <summary>Imagem do ecrã: o estado à esquerda, três comandos à direita e a roda das definições.</summary>
        static Texture2D Picture(int state)
        {
            const int w = 512, h = 320;
            Color ink = state == 0 ? new Color(0.16f, 0.85f, 0.32f) : state == 1 ? new Color(1, 0.62f, 0.12f) : new Color(1, 0.2f, 0.15f), grey = new Color(0.45f, 0.55f, 0.65f), blue = new Color(0.25f, 0.62f, 1);
            Vector2 disc = new Vector2(150, 140), gear = new Vector2(446, 272);
            static float Far(Vector2 p, Vector2 a, Vector2 b) { Vector2 d = b - a; return (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)).magnitude; }
            var all = new Color[w * h];
            System.Threading.Tasks.Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    var c = Color.Lerp(new Color(0.028f, 0.042f, 0.062f), new Color(0.05f, 0.075f, 0.105f), y / (float)h);
                    void Ink(Color k, float u) => c = Color.Lerp(c, k, Mathf.Clamp01(u));
                    if (y > 236) Ink(new Color(0.09f, 0.13f, 0.18f), 1);
                    Ink(ink, 3 - Mathf.Abs(y - 237));
                    for (int i = 0; i < 3; i++) Ink(i == 0 ? ink : grey, 8 - Far(p, new Vector2(40 + i * 62, 278), new Vector2(78 + i * 62, 278)));
                    float far = (p - disc).magnitude;
                    Ink(ink, 78 - far);
                    Ink(ink, 2.5f - Mathf.Abs(far - 92));
                    Vector2 q = p - disc;
                    if (state == 0) Ink(Color.white, Mathf.Min(q.x + 24, (46 - q.x - Mathf.Abs(q.y) * 1.7f) * 0.5f));
                    else if (state == 1) Ink(Color.white, Mathf.Min(8.5f - Mathf.Abs(Mathf.Abs(q.x) - 18), 36 - Mathf.Abs(q.y)));
                    else Ink(Color.white, 31 - Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.y)));
                    for (int i = 0; i < 3; i++)
                    {
                        float at = 198 - i * 56, knob = 320 + new[] { 96, 42, 124 }[i];
                        Ink(grey, (6 - Far(p, new Vector2(290, at), new Vector2(472, at))) * 0.6f);
                        Ink(blue, 6 - Far(p, new Vector2(290, at), new Vector2(knob, at)));
                        Ink(Color.white, 14 - (p - new Vector2(knob, at)).magnitude);
                    }
                    Vector2 g = p - gear;
                    float turn = Mathf.Atan2(g.y, g.x) * 8, r = 24 + Mathf.Clamp(Mathf.Cos(turn) * 9, -4, 4);
                    Ink(Color.white, Mathf.Min(r - g.magnitude, g.magnitude - 9.5f));
                    c.a = 1;
                    all[y * w + x] = c;
                }
            });
            var pic = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Ecrã da entrada", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            pic.SetPixels(all);
            pic.Apply(true, true);
            return pic;
        }

        internal Vector3 StopWorld => door.t.TransformPoint(Box + StopAt - Z * 0.04f);
        internal Vector3 ScreenWorld => door.t.TransformPoint(Box + ScreenAt);

        /// <summary>O que se tocou com o rato.</summary>
        public enum Touch { None, Stop, Screen }

        /// <summary>
        /// Este raio toca no botão de stop ou no quadro? Ao longe o botão é minúsculo: slack é o raio mínimo, em metros por
        /// metro de distância, para se acertar nele.
        /// </summary>
        public Touch Hit(Ray ray, float slack, out float far)
        {
            var to = door.t;
            var r = new Ray(to.InverseTransformPoint(ray.origin), to.InverseTransformDirection(ray.direction));
            far = float.MaxValue;
            var hit = Touch.None;
            if (new Bounds(Box + Z * 0.085f, new Vector3(0.47f, 0.73f, 0.18f)).IntersectRay(r, out float d)) (far, hit) = (d, Touch.Screen);
            Vector3 stop = Box + StopAt - Z * 0.03f, off = r.origin - stop;
            float size = Mathf.Clamp(off.magnitude * slack, 0.065f, 0.12f), b = Vector3.Dot(off, r.direction), k = b * b - off.sqrMagnitude + size * size;
            if (k >= 0 && -b - Mathf.Sqrt(k) is float e && e > 0 && e < far) (far, hit) = (e, Touch.Stop);
            return hit;
        }

        /// <summary>Quadro elétrico num poste.</summary>
        static void Cabinet(Link k)
        {
            const float w = 0.46f, h = 0.72f, deep = 0.17f;
            Vector3 front = -Z;
            // Poste galvanizado com base chumbada.
            Vector3 post = new Vector3(Box.x, 0, Box.z + deep + 0.052f);
            k.On(Galva, post, X, Z, Y).Plate(Mold.Rect(0.1f, 0.1f, 0.012f, 4), 0.01f, Box.y + 0.25f, 0.0015f, 1);
            k.On(Galva, post - Z * 0.045f, X, Z, Y).Plate(Mold.Rect(0.26f, 0.23f, 0.012f), 0, 0.012f, 0.002f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, post + new Vector3(a * 0.1f, 0.012f, b * 0.082f - 0.045f), X, Z, Y).Nut(0, 0.026f, 0.012f, a + b).Thread(0.01f, 0.032f, 0.008f);
            foreach (float y in new[] { -0.2f, 0.2f }) k.On(Galva, new Vector3(Box.x, Box.y + y, Box.z + deep + 0.002f), X, Y, Z).Plate(Mold.Rect(0.34f, 0.04f, 0.004f), -0.002f, 0.004f, 0.0008f, 1);

            k.On(Grey, Box + Z * deep, X, Y, front).Plate(Mold.Rect(w, h, 0.01f), 0, deep - 0.02f, 0.0018f, 0.4f).Plate(Mold.Rect(w - 0.008f, h - 0.008f, 0.012f), deep - 0.017f, deep, 0.003f, 0.6f);
            k.On(Rubber, Box + Z * deep, X, Y, front).Plate(Mold.Rect(w - 0.018f, h - 0.018f, 0.008f), deep - 0.03f, deep - 0.012f);
            k.On(Grey, Box + new Vector3(0, h / 2 + 0.003f, deep / 2 - 0.006f), X, Z, Y).Plate(Mold.Rect(w + 0.014f, deep + 0.03f, 0.008f), -0.003f, 0.003f, 0.0008f, 1);
            foreach (int s in Sides)
            {
                k.On(Steel, Box + new Vector3(w / 2 + 0.002f, s * 0.25f - 0.03f, 0.016f), X, Z, Y).Turn(14, (0, 0), (0, 0.008f), (0.06f, 0.008f), (0.06f, 0));
                // Fechos de chave.
                k.On(Dark, Box + new Vector3(-w / 2 + 0.03f, s * 0.22f, 0), X, Y, front).Turn(20, (0, 0.014f), (0.004f, 0.014f), (0.005f, 0.012f), (0.005f, 0)).Plate(Mold.Rect(0.005f, 0.018f, 0.001f), 0.005f, 0.0065f);
            }
            // Ecrã, com o aro à volta do vidro.
            k.On(Black, Box + ScreenAt, X, Y, front).Plate(Mold.Rect(ScreenWide + 0.034f, ScreenHigh + 0.034f, 0.01f, 4), 0, 0.0132f, 0.002f, 0.5f);
            foreach (int s in Sides)
            {
                k.On(Black, Box + ScreenAt + X * (s * (ScreenWide / 2 + 0.0075f)), X, Y, front).Plate(Mold.Rect(0.0135f, ScreenHigh + 0.03f, 0.005f), 0.01f, 0.018f, 0.0015f);
                k.On(Black, Box + ScreenAt + Y * (s * (ScreenHigh / 2 + 0.0075f)), X, Y, front).Plate(Mold.Rect(ScreenWide + 0.03f, 0.0135f, 0.005f), 0.01f, 0.018f, 0.0015f);
            }
            Vector3 stop = Box + StopAt;
            k.On(Yellow, stop, X, Y, front).Plate(Mold.Rect(0.095f, 0.095f, 0.01f), 0, 0.014f, 0.002f, 1);
            foreach (var (x, mat) in new[] { (-0.12f, "RealLens"), (-0.055f, Steel) })
                k.On(mat, Box + new Vector3(x, StopAt.y, 0), X, Y, front).Turn(24, (0, 0.016f), (0.005f, 0.016f), (0.006f, 0.013f), (0.014f, 0.013f), (0.016f, 0.01f), (0.016f, 0));
            k.On(Sign, Box - Z * 0.0006f, -X, Y, front).Label(new Vector2(0, -0.115f), 0.12f, 0.12f, 0, Danger).Label(new Vector2(0, -0.25f), 0.17f, 0.085f, 0, Plaque);
            foreach (float x in new[] { -0.12f, 0, 0.12f })
                k.On(Dark, Box + new Vector3(x, -h / 2, deep / 2), X, Z, -Y).Plate(Mold.Hex(0.04f, 0), 0, 0.014f, 0.002f).Turn(18, (0.014f, 0.019f), (0.024f, 0.019f), (0.034f, 0.024f), (0.038f, 0.024f), (0.038f, 0));

            Mold On(string mat) => k.On(mat, Tower, X * Big, Z * Big, Y * Big);
            On(Dark).Turn(24, (0.568f, 0.026f), (0.574f, 0.026f), (0.58f, 0.012f), (0.69f, 0.012f), (0.694f, 0.0235f), (0.706f, 0.0245f), (0.708f, 0.0245f), (0.708f, 0));
            foreach (float y in new[] { 0.744f, 0.784f, 0.824f }) On(Dark).Turn(24, (y, 0), (y, 0.0245f), (y + 0.004f, 0.0245f), (y + 0.004f, 0));
            On(Dark).Turn(24, (0.828f, 0.0245f), (0.835f, 0.021f), (0.838f, 0));
            On(Red).Turn(24, (0.788f, 0.0225f), (0.824f, 0.0225f));
            On("RealLens").Turn(24, (0.708f, 0.0222f), (0.784f, 0.0222f));
        }

        void Cables()
        {
            void Add(string mat, float r, float length, bool ribs, params Vector3[] p)
            {
                var h = new Hose(mat == Air ? "Tubo de ar" : "Cabo", t, Mats.Sample(mat), r, length, ribs);
                h.Set(p);
                Triangles += h.Triangles;
            }
            float low = Door.y - 0.398f, x0 = Door.x - 0.085f, z = Door.z;
            // Do quadro: um cabo para o pórtico e dois pelo poste abaixo, até à mesa.
            Add(Tube, 0.013f, 0.5f, true, new Vector3(x0, low, z + 0.12f), new Vector3(x0, low - 0.07f, z + 0.12f), new Vector3(1.2f, low - 0.14f, z + 0.12f), new Vector3(0.98f, low - 0.12f, z + 0.09f), new Vector3(PostX + 0.075f, low - 0.08f, SensorAt));
            foreach (int i in new[] { 0, 1 })
                Add(Tube, 0.013f, 1.1f, true, new Vector3(x0, low, z - i * 0.12f), new Vector3(x0, low - 0.06f, z - i * 0.12f), new Vector3(1.268f, low - 0.2f, z - i * 0.04f), new Vector3(1.268f, 0.36f, z - i * 0.04f),
                    new Vector3(1.262f, 0.2f, z - 0.07f - i * 0.03f), new Vector3(1.19f, 0.15f, 0.6f), new Vector3(1.08f, 0.14f, 0.48f), new Vector3(0.9f, 0.16f, 0.1f - i * 0.1f), new Vector3(0.8f, 0.19f, -0.3f));
            // Ar: das válvulas para os dois cilindros.
            Vector3 v = new Vector3(-0.98f, T - 0.1f, Front + 0.052f);
            for (int i = 0; i < 2; i++)
            {
                float far = i == 0 ? 0.695f : 0.405f;
                Add(Air, 0.005f, 0.6f, false, v + X * (0.026f + i * 0.052f), v + new Vector3(0.026f + i * 0.052f, 0, 0.03f), new Vector3(-0.9f + i * 0.03f, T + 0.02f, Front + 0.06f), new Vector3(-0.82f, T + 0.12f + i * 0.02f, Front - 0.02f), new Vector3(-far - 0.03f, T + 0.15f, GuideZ + 0.01f), new Vector3(-far, T + 0.112f, GuideZ));
                float near = i == 0 ? 0.405f : 0.695f;
                // Os do outro lado passam por baixo da saída.
                Add(Air, 0.005f, 2.2f, false, v + X * (-0.078f + i * 0.052f), v + new Vector3(-0.078f + i * 0.052f, 0, 0.03f), new Vector3(-0.96f + i * 0.02f, T - 0.2f, Front + 0.05f), new Vector3(-0.5f, 0.2f, Front + 0.04f), new Vector3(0, 0.19f, Front + 0.03f + i * 0.015f),
                    new Vector3(0.5f, 0.2f, Front + 0.03f), new Vector3(0.84f, T - 0.16f, Front + 0.03f), new Vector3(0.86f, T + 0.03f, Front + 0.04f), new Vector3(0.8f, T + 0.13f, Front - 0.04f), new Vector3(near + 0.03f, T + 0.15f, GuideZ + 0.01f), new Vector3(near, T + 0.112f, GuideZ));
            }
            // Sensores e barra de luz, encostados aos postes.
            foreach (int s in Sides)
                Add(Tube, 0.0055f, 0.9f, false, new Vector3(s * 0.54f, T + 0.09f, SensorAt), new Vector3(s * 0.538f, T + 0.15f, SensorAt), new Vector3(s * 0.553f, T + 0.26f, SensorAt + 0.02f), new Vector3(s * 0.553f, T + 0.6f, SensorAt + 0.03f), new Vector3(s * 0.553f, 1.5f, SensorAt + 0.03f), new Vector3(s * 0.553f, 1.71f, SensorAt + 0.03f));
        }

        // ---------- Movimento ----------

        /// <summary>Faz rodar os rolos.</summary>
        public void Roll(float distance)
        {
            if (distance == 0) return;
            foreach (var r in rollers) r.localRotation *= Quaternion.Euler(0, 0, distance / R * Mathf.Rad2Deg);
        }

        /// <summary>Anda com as correntes de um lado para o meio. raised = 0 em baixo, 1 a segurar os barrotes.</summary>
        public void Carry(int side, float distance, float raised)
        {
            int i = side > 0 ? 1 : 0;
            moved[i] = Mathf.Repeat(moved[i] + distance, Step);
            lifts[i].t.localPosition = Y * Mathf.Lerp(-0.004f, 0.0025f + Rise, raised);
            chains[i].localPosition = X * (-side * moved[i]);
        }

        /// <summary>Fecha ou abre as duas chapas que alinham o barrote. 0 = abertas, 1 = fechadas.</summary>
        public void Align(float u)
        {
            for (int i = 0; i < 2; i++) plates[i].t.localPosition = X * (Sides[i] * Mathf.Lerp(Open, Shut, Mathf.SmoothStep(0, 1, u)));
        }

        /// <summary>Encosta as duas chapas a uma peça com esta meia largura. As peças largas passam com elas abertas.</summary>
        public void Grip(float half)
        {
            for (int i = 0; i < 2; i++) plates[i].t.localPosition = X * (Sides[i] * Mathf.Clamp(half + 0.004f, Shut, Open));
        }

        /// <summary>Verde com madeira na mesa, amarelo à espera da empilhadora.</summary>
        public void Ready(bool stocked) => Show(stocked ? 0 : 1);

        /// <summary>Luzes e ecrã: 0 a andar, 1 à espera da empilhadora, 2 parada no botão de stop, que fica para dentro.</summary>
        public void Show(int state)
        {
            foreach (var g in green) g.SetActive(state == 0);
            foreach (var g in amber) g.SetActive(state == 1);
            foreach (var g in red) g.SetActive(state == 2);
            for (int i = 0; i < 3; i++) screens[i].SetActive(i == state);
            knob.t.localPosition = Z * (state == 2 ? 0.013f : 0);
        }

        /// <summary>O risco do sensor vai até ao outro lado, ou só até à peça. edge = lado da peça para +X, ou -9 sem peça.</summary>
        public void Seen(float edge)
        {
            const float from = PostX - 0.08f - 0.043f;
            ray.localPosition = new Vector3(from, T + 0.05f, SensorAt);
            ray.localScale = new Vector3(0.0022f, 0.0022f, from - Mathf.Max(edge, -from));
        }
    }
}
