using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Controlo final com o pormenor de um a sério (ver Conceitos/estacao-2-controlo.jpg): um pórtico com câmaras e laser
    /// valida a peça, e num cruzamento de rolos da largura do tapete uma pá empurra-a para um dos lados. Em frente levam-na
    /// os rolos. A peça entra por +Z e anda para -Z; o cruzamento está na origem. Ocupa 3 células de largo por 2 de comprido.
    /// Por agora só existe na zona de testes (Factory.exe -tapete-real).
    /// </summary>
    public sealed class RealControl
    {
        /// <summary>O que fazer à peça: vender (em frente), guardar em stock (para +X) ou tirar por estar errada (para -X).</summary>
        public const int Sell = 0, Stock = 1, Wrong = 2;
        const float T = BeltPath.Top;
        /// <summary>Do meio do cruzamento à ponta de cada tapete.</summary>
        public const float Edge = 0.5f - RealBelt.Reach;
        /// <summary>Meio do pórtico e sítio do laser, ao longo da entrada.</summary>
        const float G = 1.02f;
        public const float ScanAt = G - 0.06f;
        /// <summary>Segundos de um empurrão, a parte em que a pá já largou a peça e a parte em que já subiu.</summary>
        public const float PushSeconds = 1.9f, Let = 0.72f, Free = 0.84f;
        const float Pitch = 0.067f, RollR = 0.027f, RailZ = -0.26f, Side = 0.53f;
        /// <summary>Quanto o pórtico e a calha da pá sobem, enquanto se faz o do jogo: lá passam peças mais altas do que na zona de testes.</summary>
        static float Rise, Lift;
        static float High => 1.3f + Rise;
        static float RailY => T + 0.345f + Lift;
        readonly float high = High, chainY = ChainY;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Black = "RealBlack", Alu = "RealAlu", Galva = "RealGalva", Yellow = "RealYellow", Dark = "RealFrame", Grey = "RealCabinet",
            Bolt = "RealBolt", Steel = "RealSteel", Rubber = "RealRubber", Tube = "RealHose";

        public readonly Transform t;
        public int Triangles { get; private set; }
        /// <summary>Sítio do meio da pá, e se está em baixo, capaz de empurrar.</summary>
        public float Paddle { get; private set; }
        public bool Low { get; private set; }
        /// <summary>O fundo da pá, a contar do tapete.</summary>
        internal float Under => paddle.localPosition.y + 0.009f;
        /// <summary>Resultado que está no ecrã.</summary>
        public int Shown { get; private set; }
        /// <summary>Metade da grossura da pá com a borracha.</summary>
        public const float Thick = 0.017f;

        readonly Transform carriage, paddle;
        readonly RealTread tread;
        readonly List<Transform> rollers = new List<Transform>(), links = new List<Transform>();
        readonly GameObject green, amber, red;
        readonly GameObject[] screens = new GameObject[4];
        readonly Transform beam, left, right, top, edgeA, edgeB;

        public RealControl(Transform parent)
        {
            t = new GameObject("Controlo realista").transform;
            t.SetParent(parent, false);
            var gate = new Link("Pórtico", t);
            Gate(gate);
            var box = Box;
            Triangles += gate.Show();
            green = RealSaw.Lamp(t, Pal.GlowGreen, box + new Vector3(-0.08f, 0.31f, 0.075f));
            amber = RealSaw.Lamp(t, Pal.GlowWarm, box + new Vector3(-0.08f, 0.35f, 0.075f));
            red = RealSaw.Lamp(t, Pal.GlowRed, box + new Vector3(-0.08f, 0.39f, 0.075f));

            var cross = new Link("Cruzamento", t);
            Crossing(cross);
            Rail(cross);
            Triangles += cross.Show();
            Rollers();
            Link car = new Link("Carro", t), push = new Link("Pá", t);
            Carriage(car);
            Blade(push);
            Triangles += car.Show() + push.Show();
            (carriage, paddle) = (car.t, push.t);
            Chain();
            Cables(box);

            (beam, left, right, top, edgeA, edgeB) = Shine();
            var lamp = new GameObject("Claridade").AddComponent<Light>();
            lamp.transform.SetParent(t, false);
            lamp.transform.localPosition = new Vector3(0.1f, High - 0.3f, G - 0.04f);
            lamp.transform.localRotation = Quaternion.Euler(90, 0, 0);
            lamp.type = LightType.Spot;
            lamp.spotAngle = 78;
            lamp.innerSpotAngle = 30;
            lamp.range = 1.5f;
            lamp.intensity = 1.6f;
            lamp.color = new Color(0.93f, 0.97f, 1);
            lamp.shadows = LightShadows.None;

            Verdict(-1);
            Scan(0, 0, 0);
            Push(0, 1);
        }

        /// <summary>
        /// O do jogo: o mesmo modelo, com o pórtico e a calha mais altos, partes que servem para todos e o desenho mais leve ao longe.
        /// </summary>
        /// <param name="rise">Quanto sobe o pórtico.</param>
        /// <param name="lift">Quanto sobe a calha da pá.</param>
        internal RealControl(Transform parent, float rise, float lift)
        {
            (Rise, Lift) = (rise, lift);
            try
            {
                (high, chainY) = (High, ChainY);
                t = new GameObject("Controlo").transform;
                t.SetParent(parent, false);
                var g = new Part.Group();
                Part.Get("Controlo, pórtico", Gate).Show(t, g);
                Part.Get("Controlo, cruzamento", k =>
                {
                    Crossing(k);
                    RealTread.Fixed(k, 0.376f, 0, false);
                    // As erradas e as de stock saem para os lados.
                    foreach (int s in Sides) k.On("RealSteel", new Vector3(s * 0.426f, T - 0.001f, 0), X, Z, Y).Plate(Mold.Rect(0.098f, 0.75f, 0.003f), -0.005f, 0, 0.001f, 1);
                }).Show(t, g);
                tread = RealTread.Show(t, g, 0.376f);
                Part.Get("Controlo, calha", Rail).Show(t, g);
                carriage = Part.Get("Controlo, carro", Carriage).Show(t, g);
                paddle = Part.Get("Controlo, pá", Blade).Show(t, g);
                var known = new HashSet<Renderer>(t.GetComponentsInChildren<Renderer>(true));
                green = RealSaw.Lamp(t, Pal.GlowGreen, Box + new Vector3(-0.08f, 0.31f, 0.075f));
                amber = RealSaw.Lamp(t, Pal.GlowWarm, Box + new Vector3(-0.08f, 0.35f, 0.075f));
                red = RealSaw.Lamp(t, Pal.GlowRed, Box + new Vector3(-0.08f, 0.39f, 0.075f));
                (beam, left, right, top, edgeA, edgeB) = Shine();
                // Isto também se vê ao longe. Os cabos e a corrente não.
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) if (known.Add(r)) { g.Near(r); g.Far(r); }
                Chain();
                Cables(Box);
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) if (known.Add(r)) g.Near(r);
                g.Close(t.gameObject);
            }
            finally { (Rise, Lift) = (0, 0); }
            Verdict(-1);
            Scan(0, 0, 0);
            Push(0, 1);
        }
        static readonly Material[] lit = new Material[6];
        static Material Lit(int i, System.Func<Material> make) => lit[i] ? lit[i] : lit[i] = make();

        /// <summary>Tudo o que dá luz. Devolve os riscos do laser.</summary>
        (Transform, Transform, Transform, Transform, Transform, Transform) Shine()
        {
            // Tudo o que dá luz: anéis das câmaras, barra, laser e ecrã.
            var white = Lit(4, () => Glowing(new Color(0.93f, 0.97f, 1) * 2.6f, null));
            var glass = new Mold();
            for (int i = 0; i < 3; i++)
                glass.Axes(new Vector3(0.365f - i * 0.13f, High - 0.085f - 0.1975f, G - 0.06f), X, Z, -Y).Turn(40, (0, 0.051f), (0.004f, 0.049f), (0.0045f, 0.029f), (0, 0.027f));
            glass.Axes(new Vector3(0.4455f, T + 0.165f, G), Z, (Y + X * 0.35f).normalized, (-X + Y * 0.35f).normalized).Plate(Mold.Rect(0.4f, 0.03f, 0.006f), 0, 0.004f, 0.001f);
            glass.Reset().Show("Luz", t, white).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var line = Lit(5, () => Glowing(new Color(1, 0.05f, 0.03f) * 2.4f, null));
            Transform Strip(string name)
            {
                var go = new Mold().Plate(Mold.Rect(1, 1, 0), -0.5f, 0.5f).Show("Laser", t, line);
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return go.transform;
            }
            var strips = (Strip("Feixe"), Strip("Esquerda"), Strip("Direita"), Strip("Topo"), Strip("Aresta"), Strip("Aresta"));
            for (int i = 0; i < 4; i++)
            {
                var m = new Mold();
                int n = i - 1;
                m.Axes(ScreenAt + ScreenTurn * Z * 0.0012f, ScreenTurn * -X, ScreenTurn * Y, ScreenTurn * Z).Label(default, 0.424f, 0.265f, 0, new Rect(0, 0, 1, 1));
                screens[i] = m.Show("Ecrã", t, Lit(i, () => Glowing(Color.white * 1.15f, Picture(n))));
                screens[i].GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return strips;
        }

        /// <summary>Material que dá luz própria, com uma imagem ou todo da mesma cor.</summary>
        internal static Material Glowing(Color c, Texture2D picture)
        {
            var m = new Material(Mats.Glow);
            m.SetTexture("_BaseMap", picture ? picture : Texture2D.whiteTexture);
            m.SetTexture("_EmissionMap", picture ? picture : Texture2D.whiteTexture);
            m.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.02f));
            m.SetColor("_EmissionColor", c);
            m.SetFloat("_Smoothness", picture ? 0.82f : 0.3f);
            return m;
        }

        // ---------- Peças que se repetem ----------

        /// <summary>Corte de um perfil de alumínio, com a e b rasgos ao comprido de cada lado.</summary>
        internal static Vector2[] Extrusion(float w, float h, int a, int b, float mouth = 0.0048f, float deep = 0.01f)
        {
            var o = new List<Vector2>();
            void Line(Vector2 from, Vector2 to, int n)
            {
                Vector2 d = (to - from).normalized, into = new Vector2(-d.y, d.x) * deep;
                float len = (to - from).magnitude;
                o.Add(from + d * 0.003f);
                for (int i = 0; i < n; i++)
                {
                    float c = len * (i + 0.5f) / n;
                    Vector2 p = from + d * (c - mouth), q = from + d * (c + mouth);
                    o.AddRange(new[] { p, p + into, q + into, q });
                }
                o.Add(to - d * 0.003f);
            }
            Vector2 A = new Vector2(-w / 2, -h / 2), B = new Vector2(w / 2, -h / 2), C = new Vector2(w / 2, h / 2), D = new Vector2(-w / 2, h / 2);
            Line(A, B, a);
            Line(B, C, b);
            Line(C, D, a);
            Line(D, A, b);
            return o.ToArray();
        }

        /// <summary>Perfil de um sítio a outro, com uma tampa de plástico em cada ponta que fique à vista.</summary>
        internal static void Bar(Link k, string mat, Vector3 a, Vector3 b, Vector3 up, Vector2[] o, Vector2 size, bool caps = true)
        {
            Vector3 z = (b - a).normalized, x = Vector3.Cross(up, z);
            float len = (b - a).magnitude;
            k.On(mat, a, x, up, z).Plate(o, 0, len);
            if (!caps) return;
            k.On(Rubber, a, x, up, z).Plate(Mold.Rect(size.x, size.y, 0.004f), -0.003f, 0.0005f, 0.001f).Plate(Mold.Rect(size.x, size.y, 0.004f), len - 0.0005f, len + 0.003f, 0.001f);
        }

        /// <summary>Pé regulável: prato de borracha, varão roscado e porcas.</summary>
        internal static void Foot(Link k, Vector3 p, float reach)
        {
            k.On(Bolt, p, X, Z, Y).Thread(0.024f, reach + 0.01f, 0.0095f).Nut(0.032f, 0.028f, 0.012f, p.x * 5).Nut(reach - 0.013f, 0.028f, 0.012f, p.z * 7).Turn(24, (0.018f, 0.032f), (0.024f, 0.032f), (0.032f, 0.018f), (0.032f, 0));
            k.On(Rubber, p, X, Z, Y).Turn(28, (0, 0), (0, 0.042f), (0.003f, 0.045f), (0.012f, 0.045f), (0.018f, 0.041f), (0.021f, 0.034f), (0.021f, 0));
        }

        // ---------- Pórtico ----------

        static readonly Vector3 Box = new Vector3(0.735f, 0.78f, G + 0.2f);

        /// <summary>O pórtico com tudo o que leva: câmaras, laser, ecrã e quadro.</summary>
        static void Gate(Link k)
        {
            Gantry(k);
            for (int i = 0; i < 3; i++) Eye(k, new Vector3(0.365f - i * 0.13f, High - 0.085f, G - 0.06f));
            Scanner(k);
            Monitor(k);
            var box = Box;
            RealSaw.Cabinet(k, box);
            foreach (float y in new[] { 0.1f, -0.1f })
            {
                // Esquadros que prendem o quadro ao pilar.
                k.On(Galva, new Vector3(Side + 0.045f, box.y + y, box.z - 0.02f), X, Y, Z).Plate(Mold.Round(2, (0, -0.02f, 0.003f), (0.16f, -0.02f, 0.003f), (0.16f, 0.02f, 0.003f), (0, 0.02f, 0.003f)), -0.006f, 0, 0.001f, 1);
                k.On(Galva, new Vector3(Side + 0.045f, box.y + y, box.z - 0.02f), Z, Y, X).Plate(Mold.Round(2, (-0.006f, -0.02f, 0.003f), (0.07f, -0.02f, 0.003f), (0.07f, 0.02f, 0.003f), (-0.006f, 0.02f, 0.003f)), 0, 0.006f, 0.001f, 1);
                k.On(Bolt, new Vector3(Side + 0.051f, box.y + y, box.z + 0.03f), Z, Y, X).Bolt(0.014f, y * 9);
            }
        }

        static void Gantry(Link k)
        {
            const float w = 0.09f, z = 0.25f;
            var post = Extrusion(w, w, 2, 2);
            var thin = Extrusion(0.045f, w, 1, 2);
            var size = new Vector2(w, w);
            foreach (int s in Sides)
            {
                foreach (int e in Sides)
                {
                    Vector3 p = new Vector3(s * Side, 0, G + e * z);
                    Bar(k, Black, p + Y * 0.075f, p + Y * High, Z, post, size);
                    Foot(k, p, 0.075f);
                    k.On(Galva, p, X, Z, Y).Plate(Mold.Rect(w, w, 0.006f), 0.066f, 0.0755f, 0.001f);
                    // Chapa com quatro parafusos que prende o pilar à calha do tapete.
                    Vector3 c = new Vector3(s * 0.4645f, T - 0.055f, p.z);
                    k.On(Dark, c, Z, Y, X * s).Plate(Mold.Rect(0.07f, 0.085f, 0.008f), -0.023f, 0.0205f, 0.002f, 1);
                }
                // Longarinas em cima e travessa em baixo, de um pilar ao outro.
                Bar(k, Black, new Vector3(s * Side, High - w / 2, G - z + w / 2), new Vector3(s * Side, High - w / 2, G + z - w / 2), Y, post, size, false);
                Bar(k, Black, new Vector3(s * Side, 0.2f, G - z + w / 2), new Vector3(s * Side, 0.2f, G + z - w / 2), Y, thin, size, false);
            }
            foreach (int e in Sides)
                Bar(k, Black, new Vector3(-Side + w / 2, High - w / 2, G + e * z), new Vector3(Side - w / 2, High - w / 2, G + e * z), Y, post, size, false);
            // Travessa do meio, onde estão as câmaras e o laser.
            Bar(k, Black, new Vector3(-Side + w / 2, High - 0.045f, G - 0.06f), new Vector3(Side - w / 2, High - 0.045f, G - 0.06f), Y, thin, size, false);

            // Chapas amarelas: esquadros em cima, nas duas faces, e quadradas à altura do tapete.
            var corner = Mold.Round(4, (-0.052f, 0.052f, 0.008f), (-0.052f, -0.175f, 0.008f), (0.04f, -0.175f, 0.008f), (0.052f, -0.13f, 0.02f), (0.13f, -0.052f, 0.02f), (0.175f, -0.04f, 0.008f), (0.175f, 0.052f, 0.008f));
            foreach (int s in Sides)
                foreach (int e in Sides)
                {
                    Vector3 p = new Vector3(s * Side, High - w / 2, G + e * (z + w / 2));
                    // O contorno vê-se todo a partir do canto de dentro, que fica deslocado para lá.
                    Corner(k, p, X * -s, Y, Z * e, corner);
                    foreach (var (a, b) in new[] { (-0.022f, 0.022f), (-0.022f, -0.06f), (-0.022f, -0.145f), (0.022f, -0.145f), (0.06f, 0.022f), (0.145f, 0.022f), (0.145f, -0.02f), (0.062f, -0.062f) })
                        k.On(Bolt, p + X * (-s * a) + Y * b + Z * (e * 0.0085f), X, Y, Z * e).Bolt(0.017f, a * 40 + b * 9);
                    Vector3 q = new Vector3(s * Side, T + 0.015f, G + e * (z + w / 2));
                    k.On(Yellow, q, X, Y, Z * e).Plate(Mold.Rect(0.104f, 0.15f, 0.01f), 0, 0.0085f, 0.0018f, 1);
                    foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, q + new Vector3(a * 0.032f, b * 0.053f, e * 0.0085f), X, Y, Z * e).Bolt(0.017f, a + b * 0.6f);
                    // A mesma chapa dobra para o lado de fora do pilar.
                    Vector3 o = new Vector3(s * (Side + w / 2), T + 0.015f, G + e * z);
                    k.On(Yellow, o, Z, Y, X * s).Plate(Mold.Rect(0.104f, 0.15f, 0.01f), 0, 0.0085f, 0.0018f, 1);
                    foreach (int b in Sides) k.On(Bolt, o + new Vector3(s * 0.0085f, b * 0.053f, 0), Z, Y, X * s).Bolt(0.017f, b + e);
                }

            // Barra de luz ao lado do tapete, com as pontas de plástico e dois braços.
            Vector3 bar = new Vector3(0.459f, T + 0.16f, G), face = (-X + Y * 0.35f).normalized, up = (Y + X * 0.35f).normalized;
            k.On(Black, bar, Z, up, face).Plate(Mold.Rect(0.42f, 0.044f, 0.005f), -0.016f, 0.0135f, 0.0015f, 1);
            foreach (int e in Sides)
            {
                k.On(Rubber, bar + Z * (e * 0.21f), X, Y, Z * e).Plate(Mold.Rect(0.034f, 0.048f, 0.005f), 0, 0.008f, 0.0015f);
                k.On(Yellow, new Vector3(0.478f, T + 0.13f, G + e * 0.185f), X, Y, Z).Plate(Mold.Rect(0.03f, 0.07f, 0.004f), -0.012f, 0.012f, 0.0015f, 1);
                k.On(Bolt, new Vector3(0.478f, T + 0.145f, G + e * 0.185f + 0.012f), X, Y, Z).Bolt(0.011f, e);
            }
        }

        /// <summary>Esquadro com um canto reentrante: duas chapas e o reforço na diagonal, cada um visto todo do seu meio.</summary>
        static void Corner(Link k, Vector3 p, Vector3 x, Vector3 y, Vector3 z, Vector2[] o) => k.On(Yellow, p, x, y, z).Fan(o, new Vector2(0, 0), 0, 0.0085f, 0.0018f, 1);

        /// <summary>Câmara industrial virada para baixo, com anel de luz.</summary>
        static void Eye(Link k, Vector3 p)
        {
            k.On(Black, p + Y * 0.006f, X, Z, Y).Plate(Mold.Rect(0.07f, 0.05f, 0.005f), -0.012f, 0.004f, 0.001f, 1);
            k.On(Steel, p + new Vector3(0.026f, -0.012f, 0), Z, Y, X).Plate(Mold.Rect(0.034f, 0.05f, 0.004f), 0, 0.004f, 0.0008f);
            k.On(Bolt, p + new Vector3(0.03f, -0.024f, 0), Z, Y, X).Bolt(0.01f, p.x * 20);
            k.On(Black, p, X, Z, -Y).Turn(32, (0.004f, 0), (0.004f, 0.024f), (0.03f, 0.024f), (0.032f, 0.034f), (0.036f, 0.036f), (0.082f, 0.036f), (0.085f, 0.033f), (0.09f, 0.033f), (0.093f, 0.036f), (0.112f, 0.036f), (0.115f, 0.033f),
                (0.121f, 0.033f), (0.126f, 0.043f), (0.15f, 0.051f), (0.156f, 0.054f), (0.192f, 0.054f), (0.196f, 0.052f), (0.196f, 0.027f));
            k.On(Dark, p, X, Z, -Y).Turn(28, (0.18f, 0.027f), (0.197f, 0.0265f), (0.1975f, 0.0245f), (0.186f, 0.021f));
            // A lente, funda e muito lisa.
            k.On("RealLens", p, X, Z, -Y).Turn(28, (0.186f, 0.0215f), (0.189f, 0.014f), (0.19f, 0));
            k.On(Steel, p + new Vector3(0, -0.058f, -0.036f), X, Y, -Z).Turn(16, (0, 0.009f), (0.01f, 0.009f), (0.011f, 0.0075f), (0.018f, 0.0075f), (0.018f, 0));
        }

        /// <summary>Caixa do laser, com a janela por baixo.</summary>
        static void Scanner(Link k)
        {
            Vector3 p = new Vector3(-0.03f, High - 0.09f, G - 0.06f);
            k.On(Galva, p - Y * 0.004f, X, Z, Y).Plate(Mold.Rect(0.06f, 0.06f, 0.005f), 0, 0.006f, 0.001f);
            k.On(Black, p, X, Z, -Y).Plate(Mold.Rect(0.034f, 0.034f, 0.004f), 0.002f, 0.04f, 0.001f).Plate(Mold.Rect(0.082f, 0.07f, 0.007f, 4), 0.035f, 0.19f, 0.003f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, p + new Vector3(a * 0.031f, -0.11f + b * 0.062f, 0.035f), X, Y, Z).Bolt(0.008f, a + b);
            k.On("RealLabel", p + new Vector3(0, -0.095f, 0.0353f), -X, Y, Z).Label(default, 0.034f, 0.034f, 0, new Rect(0, 0, 0.5f, 1)).Label(new Vector2(0, -0.042f), 0.05f, 0.025f, 0, new Rect(0.5f, 0, 0.5f, 0.5f));
            k.On("RealRed", p - Y * 0.19f, X, Z, -Y).Plate(Mold.Rect(0.05f, 0.016f, 0.004f), 0, 0.0015f);
            k.On(Steel, p + new Vector3(0.02f, -0.06f, -0.035f), X, Y, -Z).Turn(16, (0, 0.009f), (0.01f, 0.009f), (0.011f, 0.0075f), (0.018f, 0.0075f), (0.018f, 0));
        }

        static readonly Quaternion ScreenTurn = Quaternion.Euler(5, -12, 0);
        static readonly Vector3 ScreenAt = new Vector3(-0.87f, 1.16f, G + 0.36f);

        /// <summary>Ecrã num braço com duas rótulas, virado para quem vem da entrada.</summary>
        static void Monitor(Link k)
        {
            Vector3 x = ScreenTurn * X, y = ScreenTurn * Y, z = ScreenTurn * Z;
            k.On(Black, ScreenAt, x, y, z).Plate(Mold.Rect(0.452f, 0.293f, 0.01f, 4), -0.024f, 0.001f, 0.003f, 0.5f).Plate(Mold.Rect(0.3f, 0.19f, 0.02f, 4), -0.05f, -0.022f, 0.006f);
            // Aro à volta do vidro.
            foreach (int s in Sides)
            {
                k.On(Black, ScreenAt + x * (s * 0.219f), x, y, z).Plate(Mold.Rect(0.0135f, 0.293f, 0.005f), 0, 0.0045f, 0.0015f);
                k.On(Black, ScreenAt + y * (s * 0.1395f), x, y, z).Plate(Mold.Rect(0.45f, 0.0135f, 0.005f), 0, 0.0045f, 0.0015f);
            }
            k.On(Dark, ScreenAt, x, y, -z).Plate(Mold.Rect(0.1f, 0.1f, 0.006f), 0.05f, 0.055f, 0.001f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, ScreenAt + x * (a * 0.0375f) + y * (b * 0.0375f) - z * 0.055f, x, y, -z).Bolt(0.009f, a - b);

            Vector3 wall = new Vector3(-Side - 0.045f, 1.1f, G + 0.25f), knee = new Vector3(-0.7f, 1.1f, G + 0.17f), back = ScreenAt - z * 0.085f;
            k.On(Dark, wall, Z, Y, -X).Plate(Mold.Rect(0.075f, 0.12f, 0.008f), 0, 0.007f, 0.0015f, 1);
            foreach (int b in Sides) k.On(Bolt, wall + new Vector3(-0.007f, b * 0.045f, 0), Z, Y, -X).Bolt(0.014f, b);
            void Arm(Vector3 a, Vector3 b)
            {
                Vector3 d = (b - a).normalized;
                k.On(Black, a, Y, Vector3.Cross(d, Y), d).Plate(Mold.Rect(0.042f, 0.026f, 0.009f, 4), 0, (b - a).magnitude, 0.001f);
            }
            void Joint(Vector3 p) => k.On(Dark, p, X, Z, Y).Turn(28, (-0.034f, 0), (-0.034f, 0.021f), (-0.031f, 0.024f), (0.031f, 0.024f), (0.034f, 0.021f), (0.034f, 0.01f), (0.037f, 0.009f), (0.037f, 0));
            Vector3 root = wall - X * 0.032f;
            Arm(wall, root);
            Arm(root, knee);
            Arm(knee, back);
            Arm(back, ScreenAt - z * 0.05f);
            foreach (var p in new[] { root, knee, back }) Joint(p);
        }

        // ---------- Cruzamento ----------

        /// <summary>Quatro postes nos cantos, onde as calhas acabam, com esquadros, travessas, motor e as chapas que levam os rolos.</summary>
        /// <param name="high">Fora do chão: os postes acabam por baixo das calhas, e quem segura o cruzamento é o pórtico. O motor vai dentro dos rolos.</param>
        internal static void Crossing(Link k, bool high = false)
        {
            const float at = 0.4115f, w = 0.063f;
            foreach (int a in Sides)
                foreach (int b in Sides)
                {
                    Vector3 p = new Vector3(a * at, 0, b * at);
                    k.On(Galva, p, X, Z, Y).Plate(Mold.Rect(w, w, 0.004f), high ? T - 0.2f : 0.07f, T + 0.0075f, 0.0015f, 1);
                    k.On(Rubber, p, X, Z, Y).Plate(Mold.Rect(w * 0.8f, w * 0.8f, 0.004f), T + 0.0065f, T + 0.0095f, 0.001f);
                    if (!high) Foot(k, p, 0.07f);
                    // Esquadros no canto de fora, um em cada calha.
                    foreach (bool turn in new[] { false, true })
                    {
                        Vector3 o = turn ? Z * b : X * a, l = turn ? X * a : Z * b, c = o * 0.4402f + l * 0.4955f + Y * (T - 0.1f);
                        k.On(Galva, c, l, Y, o).Plate(Mold.Rect(0.104f, 0.17f, 0.006f), 0, 0.005f, 0.0012f, 1);
                        foreach (int i in Sides) foreach (int j in Sides) k.On(Bolt, c + l * (i * 0.03f) + Y * (j * 0.055f) + o * 0.005f, l, Y, o).Bolt(0.018f, i * 2 + j + a);
                    }
                }
            foreach (int s in Sides)
            {
                // Travessas de um poste ao outro: em cima, por baixo da volta das telas, e junto ao chão.
                foreach (float y in high ? new[] { T - 0.165f } : new[] { T - 0.165f, 0.13f })
                {
                    k.On(Galva, new Vector3(0, y, s * at), Y, Z, X).Plate(Mold.Rect(0.04f, 0.04f, 0.004f), -at + w / 2, at - w / 2, 0.0008f);
                    k.On(Galva, new Vector3(s * at, y, 0), X, Y, Z).Plate(Mold.Rect(0.04f, 0.04f, 0.004f), -at + w / 2, at - w / 2, 0.0008f);
                }
                // Chapa fina onde os rolos rodam, mais baixa do que o topo deles para a peça passar para o lado.
                k.On(Dark, new Vector3(s * 0.3775f, T - 0.083f, 0), Z, Y, X * s).Plate(Mold.Rect(0.748f, 0.135f, 0.006f), -0.0025f, 0.0025f, 0.0008f, 0.6f);
                k.On(Dark, new Vector3(s * 0.386f, T - 0.145f, 0), X, Y, Z).Plate(Mold.Rect(0.022f, 0.012f, 0.002f), -0.37f, 0.37f, 0.0008f);
                // Rebordo entre o último rolo e a tela da entrada e da saída.
                k.On(Dark, new Vector3(0, T - 0.034f, s * 0.373f), Y, Z * s, X).Plate(Mold.Rect(0.05f, 0.004f, 0.001f), -0.375f, 0.375f, 0.0006f);
            }

            if (high) return;
            // Motor que faz andar os rolos, com redutor e proteção da corrente.
            Vector3 m = new Vector3(-0.13f, T - 0.245f, 0.06f);
            k.On(Dark, new Vector3(0, T - 0.327f, 0.06f), X, Z, Y).Plate(Mold.Rect(0.56f, 0.17f, 0.008f), -0.004f, 0.004f, 0.001f, 1);
            foreach (int s in Sides)
            {
                k.On(Galva, new Vector3(s * 0.25f, T - 0.327f, 0), X, Y, Z).Plate(Mold.Rect(0.04f, 0.02f, 0.002f), -0.4f, 0.4f, 0.0008f);
                foreach (int e in Sides) k.On(Galva, new Vector3(s * 0.25f, 0, e * 0.395f), X, Z, Y).Plate(Mold.Rect(0.04f, 0.012f, 0.002f), T - 0.337f, T - 0.16f, 0.0008f);
            }
            var fins = new List<(float, float)> { (-0.16f, 0), (-0.16f, 0.044f), (-0.155f, 0.051f), (-0.122f, 0.051f), (-0.12f, 0.055f), (-0.112f, 0.055f), (-0.11f, 0.05f) };
            for (int i = 0; i < 13; i++) fins.AddRange(new[] { (-0.104f + i * 0.0125f, 0.0505f), (-0.103f + i * 0.0125f, 0.0585f), (-0.0995f + i * 0.0125f, 0.0585f), (-0.0985f + i * 0.0125f, 0.0505f) });
            fins.AddRange(new[] { (0.066f, 0.0505f), (0.068f, 0.062f), (0.08f, 0.062f), (0.082f, 0.04f), (0.082f, 0) });
            k.On("RealCast", m, Z, Y, X).Turn(36, fins.ToArray()).Plate(Mold.Rect(0.1f, 0.02f, 0.004f), -0.06f, 0.04f, 0.001f);
            k.On("RealCast", m - Y * 0.064f, X, Z, Y).Plate(Mold.Rect(0.1f, 0.12f, 0.006f), -0.016f, 0.012f, 0.002f, 1);
            k.On("RealCast", m + new Vector3(0.145f, 0, 0), Z, Y, X).Plate(Mold.Rect(0.13f, 0.14f, 0.02f, 4), -0.065f, 0.055f, 0.006f, 1);
            k.On(Bolt, m + new Vector3(0.145f, 0, 0), Z, Y, X).Bolts(6, 0.046f, 0.055f, 0.011f);
            k.On(Dark, m + new Vector3(-0.03f, 0.058f, 0.02f), X, Z, Y).Plate(Mold.Rect(0.08f, 0.065f, 0.008f), -0.006f, 0.026f, 0.003f, 1);
            k.On(Yellow, new Vector3(0.12f, T - 0.18f, 0.06f), Z, Y, X).Plate(Mold.Round(6, (-0.055f, -0.115f, 0.05f), (0.055f, -0.115f, 0.05f), (0.04f, 0.085f, 0.035f), (-0.04f, 0.085f, 0.035f)), 0, 0.03f, 0.004f, 1);
            foreach (float y in new[] { -0.065f, 0.045f }) k.On(Bolt, new Vector3(0.15f, T - 0.18f + y, 0.06f), Z, Y, X).Bolt(0.012f, y * 30);
        }

        void Rollers()
        {
            rollers.AddRange(Rollers(t, null, out var one));
            Triangles += one.vertexCount == 0 ? 0 : (int)one.GetIndexCount(0) / 3 * rollers.Count;
        }

        /// <summary>Os rolos do cruzamento. Sem malha, faz uma, que serve para outros cruzamentos.</summary>
        internal static List<Transform> Rollers(Transform t, Mesh mesh, out Mesh made)
        {
            var rollers = new List<Transform>();
            var one = new Mold();
            one.Turn(26, (-0.378f, 0), (-0.378f, 0.007f), (-0.3735f, 0.007f), (-0.3735f, RollR - 0.005f), (-0.3715f, RollR - 0.002f), (-0.3695f, RollR), (0.3695f, RollR), (0.3715f, RollR - 0.002f), (0.3735f, RollR - 0.005f),
                (0.3735f, 0.007f), (0.378f, 0.007f), (0.378f, 0));
            for (int i = -5; i <= 5; i++)
            {
                var go = mesh ? Kit.Show("Rolo", t, mesh, Mats.Sample("RealRoll")) : one.Show("Rolo", t, Mats.Sample("RealRoll"));
                mesh = go.GetComponent<MeshFilter>().sharedMesh;
                go.transform.localPosition = new Vector3(0, T - RollR - 0.001f, i * Pitch);
                go.transform.localRotation = Quaternion.LookRotation(X, Y) * Quaternion.Euler(0, 0, i * 77);
                rollers.Add(go.transform);
            }
            made = mesh;
            return rollers;
        }

        /// <summary>Faz rodar rolos destes com o andamento do tapete.</summary>
        internal static void Roll(List<Transform> rollers, float distance)
        {
            var turn = Quaternion.Euler(0, 0, distance / RollR * Mathf.Rad2Deg);
            foreach (var r in rollers) r.localRotation *= turn;
        }

        // ---------- Pá ----------

        static float ChainY => RailY + 0.052f;
        const float ChainR = 0.032f, ChainFree = 0.5f, ChainZ = RailZ - 0.012f;

        /// <summary>Calha de alumínio por cima do cruzamento, em dois postes presos às calhas dos tapetes do lado.</summary>
        static void Rail(Link k)
        {
            const float end = 0.7f;
            Bar(k, Alu, new Vector3(-end, RailY, RailZ), new Vector3(end, RailY, RailZ), Y, Extrusion(0.06f, 0.08f, 1, 2), new Vector2(0.06f, 0.08f));
            // Guia de aço polido na frente, onde o carro corre.
            k.On(Steel, new Vector3(0, RailY, RailZ + 0.03f), Y, Z, X).Plate(Mold.Rect(0.022f, 0.016f, 0.002f), -end + 0.05f, end - 0.05f, 0.001f);
            foreach (int s in Sides)
            {
                Vector3 p = new Vector3(s * 0.62f, 0, -0.4685f);
                Bar(k, Alu, p + Y * (T - 0.13f), p + Y * (RailY - 0.04f), Z, Extrusion(0.06f, 0.045f, 1, 1), new Vector2(0.06f, 0.045f));
                // Chapa que o prende à calha, por fora.
                k.On(Galva, new Vector3(p.x, T - 0.075f, -0.4402f), X, Y, -Z).Plate(Mold.Rect(0.15f, 0.12f, 0.008f), 0, 0.006f, 0.0012f, 1);
                foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, new Vector3(p.x + a * 0.055f, T - 0.075f + b * 0.04f, -0.4462f), X, Y, -Z).Bolt(0.016f, a + b * 3);
                // Braço que avança até à calha, com esquadro.
                Bar(k, Alu, new Vector3(p.x, RailY - 0.0625f, -0.491f), new Vector3(p.x, RailY - 0.0625f, RailZ + 0.03f), Y, Extrusion(0.06f, 0.045f, 1, 1), new Vector2(0.06f, 0.045f));
                foreach (int e in Sides)
                {
                    k.On(Black, new Vector3(p.x + e * 0.0305f, RailY - 0.085f, -0.446f), Z, Y, X * e).Plate(new[] { new Vector2(0, 0), new Vector2(0, -0.075f), new Vector2(0.012f, -0.075f), new Vector2(0.075f, -0.012f), new Vector2(0.075f, 0) }, -0.0045f, 0, 0.001f, 1);
                    k.On(Bolt, new Vector3(p.x + e * 0.048f, RailY - 0.0395f, RailZ), X, Z, Y).Plate(Mold.Rect(0.034f, 0.04f, 0.003f), -0.0005f, 0.006f, 0.001f, 1).Axes(new Vector3(p.x + e * 0.052f, RailY - 0.0335f, RailZ), X, Z, Y).Bolt(0.012f, e);
                }
            }
            // Servomotor numa ponta, que puxa o carro por uma correia.
            Vector3 o = new Vector3(end + 0.004f, RailY, RailZ);
            k.On(Alu, o, Z, Y, X).Plate(Mold.Rect(0.078f, 0.098f, 0.008f), 0, 0.055f, 0.003f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, o + new Vector3(0.055f, a * 0.038f, b * 0.028f), Z, Y, X).Bolt(0.011f, a + b);
            k.On(Black, o + new Vector3(0.028f, 0, -0.039f), X, Y, -Z).Plate(Mold.Rect(0.064f, 0.064f, 0.008f), 0, 0.1f, 0.002f, 1).Plate(Mold.Rect(0.058f, 0.058f, 0.014f), 0.098f, 0.128f, 0.005f, 1);
            k.On(Steel, o + new Vector3(0.028f, 0.032f, -0.11f), X, Z, Y).Turn(18, (0, 0.012f), (0.012f, 0.012f), (0.014f, 0.0105f), (0.022f, 0.0105f), (0.022f, 0));
            Vector3 q = new Vector3(-end - 0.004f, RailY, RailZ);
            k.On(Alu, q, Z, Y, -X).Plate(Mold.Rect(0.078f, 0.098f, 0.008f), 0, 0.05f, 0.003f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, q + new Vector3(-0.05f, a * 0.038f, b * 0.028f), Z, Y, -X).Bolt(0.011f, a - b);
            // Correia, à vista no rasgo de cima, e o tabuleiro onde a corrente de cabos pousa.
            k.On(Galva, new Vector3(0, ChainY - 0.0105f, ChainZ), Y, Z, X).Plate(Mold.Rect(0.0025f, 0.034f, 0.0005f), -0.06f, 0.56f, 0.0005f);
        }

        /// <summary>Carro que corre na calha, com o cilindro que sobe e desce a pá.</summary>
        static void Carriage(Link k)
        {
            float z = RailZ + 0.044f;
            foreach (int s in Sides) k.On(Steel, new Vector3(s * 0.034f, RailY, RailZ + 0.037f), X, Y, Z).Plate(Mold.Rect(0.05f, 0.046f, 0.004f), -0.006f, 0.008f, 0.0012f);
            k.On(Alu, new Vector3(0, RailY + 0.008f, z), X, Y, Z).Plate(Mold.Rect(0.13f, 0.13f, 0.007f), 0, 0.011f, 0.0015f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, new Vector3(a * 0.052f, RailY + 0.008f + b * 0.052f, z + 0.011f), X, Y, Z).Bolt(0.012f, a * 2 + b);
            // Corpo do cilindro, com as ligações de ar.
            Vector3 c = new Vector3(0, RailY, z + 0.04f);
            k.On(Alu, c, X, Z, Y).Plate(Mold.Rect(0.084f, 0.058f, 0.006f), -0.05f, 0.1f, 0.0015f, 1);
            k.On(Black, c, X, Z, Y).Plate(Mold.Rect(0.088f, 0.062f, 0.006f), 0.1f, 0.112f, 0.0015f, 1).Plate(Mold.Rect(0.088f, 0.062f, 0.006f), -0.0615f, -0.05f, 0.0015f, 1);
            foreach (float y in new[] { -0.03f, 0.08f }) k.On("RealAir", c + new Vector3(-0.02f, y, 0.029f), X, Y, Z).Plate(Mold.Hex(0.016f, 0), 0, 0.006f, 0.001f).Turn(16, (0.006f, 0.0075f), (0.016f, 0.0075f), (0.018f, 0.006f), (0.018f, 0));
            // Braço onde a corrente de cabos acaba.
            k.On(Galva, new Vector3(0, RailY + 0.073f, RailZ + 0.044f), X, Y, Z).Plate(Mold.Rect(0.05f, 0.1f, 0.004f), -0.0005f, 0.003f, 0.0006f, 1);
            k.On(Galva, new Vector3(0, ChainY + ChainR * 2 + 0.0105f, RailZ + 0.01f), X, Z, Y).Plate(Mold.Rect(0.05f, 0.072f, 0.004f), 0, 0.003f, 0.0006f, 1);
            foreach (int s in Sides) k.On(Bolt, new Vector3(s * 0.015f, ChainY + ChainR * 2 + 0.0135f, ChainZ), X, Z, Y).Bolt(0.008f, s);
        }

        /// <summary>A pá e as hastes que a seguram. A altura zero é com ela em baixo.</summary>
        static void Blade(Link k)
        {
            float z = RailZ + 0.084f;
            Vector3 c = new Vector3(0, T + 0.075f, 0);
            var plate = Mold.Round(4, (-0.185f, -0.066f, 0.01f), (0.165f, -0.066f, 0.01f), (0.165f, 0.05f, 0.016f), (-0.12f, 0.066f, 0.016f), (-0.205f, 0.066f, 0.006f), (-0.205f, -0.03f, 0.016f));
            k.On(Steel, c, Z, Y, X).Plate(plate, -0.004f, 0.004f, 0.001f);
            // Borracha nas duas faces, onde toca na peça.
            foreach (int s in Sides)
            {
                k.On(Rubber, c + new Vector3(s * 0.004f, -0.024f, -0.005f), Z, Y, X * s).Plate(Mold.Rect(0.325f, 0.078f, 0.008f), 0, Thick - 0.004f, 0.003f);
                foreach (float a in new[] { -0.12f, 0, 0.12f }) k.On(Bolt, c + new Vector3(s * 0.004f, 0.032f, a - 0.01f), Z, Y, X * s).Bolt(0.011f, a * 20);
            }
            // Pé das hastes e os dois reforços.
            k.On(Alu, new Vector3(0, T + 0.1435f, z), X, Z, Y).Plate(Mold.Rect(0.084f, 0.058f, 0.006f), -0.008f, 0.008f, 0.0015f, 1);
            foreach (int s in Sides)
            {
                k.On(Alu, new Vector3(s * 0.004f, T + 0.136f, z), Z, Y, X * s).Plate(Mold.Rect(0.05f, 0.05f, 0.005f), 0, 0.007f, 0.001f, 1);
                k.On(Steel, new Vector3(s * 0.029f, T + 0.15f, z), X, Z, Y).Turn(18, (0, 0.0055f), (0.23f + Lift, 0.0055f), (0.231f + Lift, 0.0045f), (0.231f + Lift, 0));
                k.On(Bolt, new Vector3(s * 0.011f, T + 0.122f, z + 0.012f), Z, Y, X * s).Bolt(0.01f, s);
            }
            k.On(Steel, new Vector3(0, T + 0.15f, z), X, Z, Y).Turn(20, (0, 0.0085f), (0.21f + Lift, 0.0085f), (0.21f + Lift, 0));
            k.On(Bolt, new Vector3(0, T + 0.1515f, z), X, Z, Y).Nut(0, 0.024f, 0.009f);
        }

        /// <summary>Corrente de plástico que leva os cabos até ao carro, elo a elo.</summary>
        void Chain()
        {
            int count = Mathf.RoundToInt((ChainFree + Mathf.PI * ChainR) / 0.0215f);
            var one = new Mold();
            foreach (int s in Sides)
                one.Axes(new Vector3(s * 0.0155f, 0, 0), Z, Y, X * s).Plate(Mold.Round(3, (-0.0125f, -0.009f, 0.007f), (0.0125f, -0.009f, 0.007f), (0.0125f, 0.009f, 0.007f), (-0.0125f, 0.009f, 0.007f)), -0.0025f, 0.0015f, 0.0007f);
            foreach (int s in Sides) one.Axes(new Vector3(0, s * 0.008f, 0), X, Z, Y).Plate(Mold.Rect(0.03f, 0.009f, 0.002f), -0.001f, 0.001f, 0.0003f);
            Mesh mesh = null;
            for (int i = 0; i < count; i++)
            {
                var go = mesh ? Kit.Show("Elo", t, mesh, Mats.Sample(Tube)) : one.Show("Elo", t, Mats.Sample(Tube));
                mesh = go.GetComponent<MeshFilter>().sharedMesh;
                links.Add(go.transform);
                Triangles += one.Triangles;
            }
        }

        void Cables(Vector3 box)
        {
            var hose = Mats.Sample(Tube);
            void Add(float r, float length, bool ribs, params Vector3[] p)
            {
                var h = new Hose("Cabo", t, hose, r, length, ribs);
                h.Set(p);
                Triangles += h.Triangles;
            }
            // Do quadro para dentro do pilar, e de lá para o motor do cruzamento.
            for (int i = 0; i < 3; i++)
            {
                float x = box.x + new[] { -0.05f, 0.01f, 0.07f }[i], y = box.y - 0.197f;
                Add(0.0105f, 0.5f, true, new Vector3(x, y, box.z + 0.07f), new Vector3(x, y - 0.06f, box.z + 0.07f), new Vector3(x - 0.03f, y - 0.14f - i * 0.03f, box.z + 0.04f), new Vector3(0.605f + i * 0.02f, y - 0.2f, G + 0.2f - i * 0.02f),
                    new Vector3(0.594f, y - 0.34f, G + 0.215f - i * 0.03f), new Vector3(0.594f, 0.2f, G + 0.215f - i * 0.03f), new Vector3(0.56f, 0.13f, G + 0.13f - i * 0.02f));
            }
            Add(0.009f, 1.5f, false, new Vector3(0.56f, 0.13f, G + 0.13f), new Vector3(0.53f, 0.03f, G), new Vector3(0.44f, 0.012f, 0.72f), new Vector3(0.2f, 0.012f, 0.5f), new Vector3(-0.02f, 0.012f, 0.3f), new Vector3(-0.14f, 0.05f, 0.2f), new Vector3(-0.17f, T - 0.2f, 0.15f), new Vector3(-0.16f, T - 0.178f, 0.1f));
            // Câmaras e laser: um cabo para cada, que sobe até à travessa e segue para o pilar.
            foreach (float x in new[] { 0.365f, 0.235f, 0.105f, -0.01f })
                Add(0.0052f, 0.6f, false, new Vector3(x, High - 0.15f, G - 0.112f), new Vector3(x, High - 0.14f, G - 0.14f), new Vector3(x + 0.01f, High - 0.08f, G - 0.135f), new Vector3(x + 0.04f, High - 0.012f, G - 0.098f), new Vector3(Mathf.Min(0.42f, x + 0.16f), High + 0.004f, G - 0.085f), new Vector3(0.455f, High + 0.004f, G - 0.07f), new Vector3(0.5f, High + 0.005f, G - 0.02f));
            Add(0.0085f, 0.9f, false, new Vector3(0.5f, High + 0.005f, G - 0.06f), new Vector3(0.545f, High + 0.0085f, G + 0.08f), new Vector3(0.585f, High - 0.02f, G + 0.15f), new Vector3(0.589f, High - 0.12f, G + 0.19f), new Vector3(0.589f, High - 0.26f, G + 0.215f), new Vector3(0.6f, box.y + 0.13f, box.z - 0.03f));
            // Ecrã: pelo braço.
            Vector3 z = ScreenTurn * Z;
            Add(0.005f, 0.6f, false, ScreenAt - z * 0.05f - Y * 0.06f, ScreenAt - z * 0.09f - Y * 0.075f, new Vector3(-0.71f, 1.045f, G + 0.17f), new Vector3(-0.62f, 1.05f, G + 0.2f), new Vector3(-0.581f, 1.06f, G + 0.2f));
            // Servomotor da pá: pelo poste abaixo.
            Add(0.0075f, 1.7f, false, new Vector3(0.732f, RailY + 0.054f, RailZ - 0.149f), new Vector3(0.732f, RailY + 0.085f, RailZ - 0.155f), new Vector3(0.71f, RailY + 0.07f, RailZ - 0.21f), new Vector3(0.67f, RailY - 0.03f, -0.499f), new Vector3(0.62f, RailY - 0.14f, -0.499f), new Vector3(0.62f, T - 0.02f, -0.499f), new Vector3(0.6f, T - 0.18f, -0.48f), new Vector3(0.52f, T - 0.25f, -0.43f), new Vector3(0.32f, T - 0.28f, -0.34f), new Vector3(0.02f, T - 0.25f, -0.18f), new Vector3(-0.12f, T - 0.2f, -0.02f), new Vector3(-0.15f, T - 0.175f, 0.06f));
        }

        // ---------- Movimento ----------

        /// <summary>Põe a pá num instante do empurrão, de 0 a 1. side = 1 empurra para +X, -1 para -X.</summary>
        public void Push(float u, int side) => Push(u, side, 0.2f, 0.43f, 0.115f);

        /// <param name="back">Onde a pá desce, do outro lado da peça, a contar do meio.</param>
        /// <param name="reach">Até onde a empurra.</param>
        /// <param name="up">Quanto a pá sobe, para as peças passarem por baixo.</param>
        internal void Push(float u, int side, float back, float reach, float up)
        {
            float K(float a, float b) => Mathf.SmoothStep(0, 1, (u - a) / (b - a));
            float from = -back * side, to = reach * side;
            Paddle = u < 0.34f ? Mathf.Lerp(0, from, K(0, 0.2f)) : u < Free ? Mathf.Lerp(from, to, K(0.34f, 0.7f)) : Mathf.Lerp(to, 0, K(Free, 1));
            float down = K(0.2f, 0.34f) - K(Let, Free);
            Low = down > 0.9f;
            carriage.localPosition = new Vector3(Paddle, 0, 0);
            paddle.localPosition = new Vector3(Paddle, (1 - down) * up, 0);

            // A corrente fica deitada, dá a volta e segue por cima até ao carro.
            float bend = (ChainFree + Paddle) / 2, arc = Mathf.PI * ChainR;
            for (int i = 0; i < links.Count; i++)
            {
                float d = (i + 0.5f) / links.Count * (ChainFree + arc);
                Vector3 p, along;
                if (d < bend) (p, along) = (new Vector3(d, 0, 0), X);
                else if (d < bend + arc)
                {
                    float a = (d - bend) / ChainR;
                    (p, along) = (new Vector3(bend + Mathf.Sin(a) * ChainR, ChainR - Mathf.Cos(a) * ChainR, 0), new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0));
                }
                else (p, along) = (new Vector3(bend - (d - bend - arc), ChainR * 2, 0), -X);
                links[i].localPosition = p + new Vector3(0, chainY, ChainZ);
                links[i].localRotation = Quaternion.LookRotation(along, new Vector3(-along.y, along.x, 0));
            }
        }

        /// <summary>Mostra o resultado no ecrã e na coluna de luzes. -1 = à espera.</summary>
        /// <param name="exit">A saída por onde vai, se não for a do costume.</param>
        public void Verdict(int v, int exit = -1)
        {
            Shown = v;
            if (v >= 0) Point(v, exit < 0 ? v : exit);
            for (int i = 0; i < 4; i++) screens[i].SetActive(i == v + 1);
            green.SetActive(v == Sell || v == Stock);
            red.SetActive(v == Wrong);
            amber.SetActive(v < 0);
        }

        /// <summary>Risca a peça que está debaixo do laser. Sem peça, o risco fica só no tapete.</summary>
        /// <param name="a">Até onde a peça vai para -X, neste sítio dela.</param>
        /// <param name="b">O mesmo para +X.</param>
        public void Scan(float a, float b, float tall)
        {
            bool any = b > a;
            const float thin = 0.0026f, reach = 0.36f;
            float ground = T + 0.0008f, x = -0.03f, high = this.high - 0.2815f;
            void Set(Transform s, Vector3 a, Vector3 b, float w)
            {
                Vector3 d = b - a;
                s.gameObject.SetActive(d.magnitude > 0.0005f);
                s.localPosition = (a + b) / 2;
                s.localScale = new Vector3(Mathf.Max(Mathf.Abs(d.x), w), Mathf.Max(Mathf.Abs(d.y), w * 0.5f), w);
            }
            Vector3 P(float px, float py) => new Vector3(px, py, ScanAt);
            Set(beam, P(x, high), P(x, any && x > a && x < b ? T + tall : ground), 0.0016f);
            Set(left, P(-reach, ground), P(any ? a : 0, ground), thin);
            Set(right, P(any ? b : 0, ground), P(reach, ground), thin);
            Set(top, P(a, T + tall + 0.0006f), P(b, T + tall + 0.0006f), thin);
            Set(edgeA, P(a - 0.0006f, ground), P(a - 0.0006f, any ? T + tall : ground), thin);
            Set(edgeB, P(b + 0.0006f, ground), P(b + 0.0006f, any ? T + tall : ground), thin);
        }

        /// <summary>Faz rodar os rolos do cruzamento.</summary>
        public void Roll(float distance)
        {
            tread?.Advance(distance);
            foreach (var r in rollers) r.localRotation *= Quaternion.Euler(0, 0, -distance / RollR * Mathf.Rad2Deg);
        }

        // ---------- Imagens do ecrã ----------

        readonly int[] pointed = { Sell, Stock, Wrong };
        static readonly Dictionary<int, Material> turned = new Dictionary<int, Material>();
        /// <summary>A imagem deste resultado com a seta virada para esta saída. Só se faz na primeira vez que é precisa.</summary>
        void Point(int v, int exit)
        {
            if (pointed[v] == exit) return;
            pointed[v] = exit;
            if (!turned.TryGetValue(v * 3 + exit, out var m) || !m) turned[v * 3 + exit] = m = Glowing(Color.white * 1.15f, Picture(v, exit));
            screens[v + 1].GetComponent<MeshRenderer>().sharedMaterial = m;
        }

        /// <summary>Contorno da peça, o visto ou a cruz, e a seta da saída. A seta é como se vê da entrada.</summary>
        static Texture2D Picture(int v, int exit = -1)
        {
            if (exit < 0) exit = v;
            const int w = 512, h = 320;
            var lines = new List<(Vector2 a, Vector2 b, float r, Color c)>();
            Color ink = v switch { Sell => new Color(0.16f, 0.85f, 0.32f), Stock => new Color(0.25f, 0.62f, 1), Wrong => new Color(1, 0.22f, 0.17f), _ => new Color(0.5f, 0.58f, 0.66f) };
            Vector2 A = new Vector2(52, 120), B = new Vector2(112, 92), C = new Vector2(282, 176), D = new Vector2(222, 204), up = new Vector2(0, 58);
            void L(Vector2 a, Vector2 b, float r = 1.9f, float k = 1) => lines.Add((a, b, r, Color.Lerp(new Color(0.05f, 0.075f, 0.1f), ink, k)));
            L(A, B); L(B, C); L(A, A + up); L(B, B + up); L(A + up, B + up); L(A + up, D + up);
            L(A, D, 1.3f, 0.35f); L(D, C, 1.3f, 0.35f); L(D, D + up, 1.3f, 0.35f);
            if (v == Wrong)
            {
                // O canto partido, aos bicos.
                Vector2 p = Vector2.Lerp(B, C, 0.72f) + up, q = Vector2.Lerp(D, C, 0.3f) + up;
                L(B + up, p);
                L(D + up, q);
                var zig = new[] { p, p + new Vector2(6, -14), p + new Vector2(20, 2), p + new Vector2(24, -12), q + new Vector2(8, -12), q };
                for (int i = 0; i + 1 < zig.Length; i++) L(zig[i], zig[i + 1], 2.4f);
                L(C, C + up * 0.4f);
                L(p + new Vector2(6, -14), C + up * 0.4f);
            }
            else { L(C, C + up); L(B + up, C + up); L(D + up, C + up); }
            Vector2 disc = new Vector2(410, 196);
            if (v >= 0)
            {
                Vector2 n = new Vector2(410, 72), d = exit == Sell ? Vector2.up : exit == Stock ? Vector2.left : Vector2.right, e = new Vector2(-d.y, d.x);
                L(n - d * 28, n + d * 26, 6);
                L(n + d * 28, n + d * 6 + e * 22, 6);
                L(n + d * 28, n + d * 6 - e * 22, 6);
            }
            var white = new List<(Vector2 a, Vector2 b)>();
            if (v == Wrong) white.AddRange(new[] { (disc + new Vector2(-20, -20), disc + new Vector2(20, 20)), (disc + new Vector2(-20, 20), disc + new Vector2(20, -20)) });
            else if (v >= 0) white.AddRange(new[] { (disc + new Vector2(-25, 0), disc + new Vector2(-7, -19)), (disc + new Vector2(-7, -19), disc + new Vector2(26, 19)) });
            static float Far(Vector2 p, Vector2 a, Vector2 b)
            {
                Vector2 d = b - a;
                return (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)).magnitude;
            }
            var all = new Color[w * h];
            System.Threading.Tasks.Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    var c = Color.Lerp(new Color(0.028f, 0.042f, 0.062f), new Color(0.05f, 0.075f, 0.105f), y / (float)h);
                    // Moldura à volta do contorno, com uma grelha muito leve.
                    if (x > 26 && x < 318 && y > 40 && y < 290)
                    {
                        if (x < 29 || x > 315 || y < 43 || y > 287) c = Color.Lerp(c, ink, 0.4f);
                        else if (x % 24 < 1 || y % 24 < 1) c = Color.Lerp(c, ink, 0.07f);
                    }
                    foreach (var (a, b, r, k) in lines) c = Color.Lerp(c, k, Mathf.Clamp01(r + 0.5f - Far(p, a, b)));
                    float far = (p - disc).magnitude;
                    if (v >= 0) c = Color.Lerp(c, ink, Mathf.Clamp01(54 - far));
                    else c = Color.Lerp(c, ink, Mathf.Clamp01(3 - Mathf.Abs(far - 44)));
                    foreach (var (a, b) in white) c = Color.Lerp(c, Color.white, Mathf.Clamp01(7.5f - Far(p, a, b)));
                    c.a = 1;
                    all[y * w + x] = c;
                }
            });
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Ecrã do controlo", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            t.SetPixels(all);
            t.Apply(true, true);
            return t;
        }
    }
}
