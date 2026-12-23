using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Máquina de corte com o pormenor de uma a sério (ver Conceitos/maquina-1-braco-robo.jpg): pedestal soldado, braço
    /// robô de ferro fundido pintado, serra circular, mesa de rolos e quadro elétrico. Ocupa as mesmas 2 células e os
    /// mesmos lados da máquina do jogo: a peça anda para +Z em x = 0 e o braço está em x = -1.
    /// Por agora só existe na zona de testes (Factory.exe -tapete-real).
    /// </summary>
    public sealed class RealSaw
    {
        const float T = BeltPath.Top;
        /// <summary>Comprimento do braço e do antebraço, do punho ao eixo do disco, e raio do disco.</summary>
        internal const float Link1 = 0.72f, Link2 = 0.76f;
        internal const float Drop = 0.25f;
        const float Disc = 0.16f;
        /// <summary>Sítio do corte ao longo da linha: o intervalo entre dois rolos.</summary>
        public const float CutAt = 0.055f;
        /// <summary>Altura do punho a cortar, com o disco a passar 8 mm abaixo da peça, e já por cima dela.</summary>
        const float Deep = T - 0.008f + Disc + Drop, Clear = Deep + 0.19f;
        const float Pitch = 0.11f, RollR = 0.036f;
        internal static readonly Vector3 Foot = new Vector3(-1, 0, 0), Shoulder = new Vector3(0, 0.83f, 0.07f);
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        static readonly Rect Danger = new Rect(0, 0, 0.5f, 1), Plaque = new Rect(0.5f, 0, 0.5f, 0.5f);
        const string Yellow = "RealYellow", Dark = "RealFrame", Grey = "RealCabinet", Bolt = "RealBolt", Steel = "RealSteel", Rubber = "RealRubber",
            Sign = "RealLabel", Lens = "RealLens", Red = "RealRed";

        /// <summary>Peça que se mexe inteira: uma malha por material.</summary>
        internal sealed class Link
        {
            public readonly Transform t;
            readonly Dictionary<string, Mold> molds = new Dictionary<string, Mold>();

            public Link(string name, Transform parent)
            {
                t = new GameObject(name).transform;
                t.SetParent(parent, false);
            }

            /// <summary>Só para moldar: quem o faz é que mostra as malhas.</summary>
            internal Link() { }
            /// <summary>Desvio de tudo o que se molda a seguir.</summary>
            internal Vector3 at;
            internal IEnumerable<KeyValuePair<string, Mold>> Molds => molds;

            /// <summary>Começa a moldar num sítio, com os eixos dados.</summary>
            public Mold On(string mat, Vector3 o, Vector3 x, Vector3 y, Vector3 z)
            {
                if (!molds.TryGetValue(mat, out var m)) molds[mat] = m = new Mold();
                return m.Axes(o + at, x, y, z);
            }

            public int Show()
            {
                int sum = 0;
                foreach (var p in molds)
                {
                    p.Value.Show(p.Key.Substring(4), t, Mats.Sample(p.Key));
                    sum += p.Value.Triangles;
                }
                return sum;
            }
        }

        public readonly Transform t;
        public int Triangles { get; private set; }
        /// <summary>Maior erro entre o punho e o sítio pedido. Tem de ser zero: o braço não estica.</summary>
        public float Missed { get; private set; }
        /// <summary>Até onde o disco já cortou, em x.</summary>
        public float Front { get; private set; }

        readonly Link turret, upper, fore, hand, blade;
        readonly Hose main, air, cable;
        readonly List<Transform> rollers = new List<Transform>();
        readonly GameObject green, amber;
        readonly Chips chips;
        float spin;

        public RealSaw(Transform parent)
        {
            t = new GameObject("Máquina realista").transform;
            t.SetParent(parent, false);
            var body = new Link("Estrutura", t);
            Pedestal(body);
            Cabinet(body, new Vector3(-1.11f, 0.4f, 0.235f));
            Table(body);
            Triangles += body.Show();
            Rollers();
            green = Lamp(t, Pal.GlowGreen, new Vector3(-1.19f, 0.71f, 0.31f));
            amber = Lamp(t, Pal.GlowWarm, new Vector3(-1.19f, 0.75f, 0.31f));

            var robot = new GameObject("Robô").transform;
            robot.SetParent(t, false);
            robot.localPosition = Foot;
            robot.localRotation = Quaternion.Euler(0, 90, 0);
            turret = new Link("Torre", robot);
            upper = new Link("Braço", turret.t);
            fore = new Link("Antebraço", turret.t);
            hand = new Link("Punho", turret.t);
            blade = new Link("Disco", hand.t);
            blade.t.localPosition = new Vector3(-CutAt, -Drop, 0);
            Turret(turret);
            Upper(upper);
            Fore(fore);
            Hand(hand);
            Saw(blade);
            foreach (var l in new[] { turret, upper, fore, hand, blade }) Triangles += l.Show();

            main = new Hose("Mangueira", turret.t, Mats.Sample("RealHose"), 0.0215f, 2.15f, true);
            air = new Hose("Tubo de ar", turret.t, Mats.Sample("RealAir"), 0.0055f, 2.2f, false);
            cable = new Hose("Cabo", turret.t, Mats.Sample("RealHose"), 0.0075f, 1.2f, false);
            var low = new Hose("Cabos do quadro", t, Mats.Sample("RealHose"), 0.02f, 0.42f, true);
            low.Set(new Vector3(-1.1f, 0.2f, 0.305f), new Vector3(-1.1f, 0.14f, 0.31f), new Vector3(-1.07f, 0.085f, 0.305f), new Vector3(-1, 0.075f, 0.275f), new Vector3(-0.96f, 0.1f, 0.2f));
            var nozzle = new Hose("Bico de ar", hand.t, Mats.Sample(Steel), 0.0042f, 0.1f, false);
            nozzle.Set(new Vector3(-0.012f, -0.19f, 0.066f), new Vector3(-0.02f, -0.192f, 0.086f), new Vector3(-0.034f, -0.21f, 0.102f), new Vector3(-0.041f, -0.245f, 0.112f));
            Triangles += main.Triangles + air.Triangles + cable.Triangles + low.Triangles + nozzle.Triangles;
            Sawdust();
            chips = new Chips(t);
            Work(0);
        }

        // ---------- Estrutura ----------

        /// <summary>Base chumbada ao chão, caixa soldada com esquadros, e o anel onde o robô assenta.</summary>
        internal static void Pedestal(Link k)
        {
            const float top = 0.5f, half = 0.215f;
            k.On(Dark, Foot, X, Z, Y).Plate(Mold.Rect(0.82f, 0.82f, 0.02f), 0, 0.016f, 0.0025f, 1)
                .Plate(Mold.Rect(half * 2, half * 2, 0.014f, 5), 0.014f, top, 0.001f)
                .Plate(Mold.Rect(0.48f, 0.48f, 0.02f), top, top + 0.016f, 0.0025f, 1)
                .Turn(56, (top + 0.016f, 0), (top + 0.016f, 0.205f), (top + 0.019f, 0.208f), (top + 0.03f, 0.208f), (top + 0.034f, 0.203f), (top + 0.04f, 0.176f),
                    (top + 0.078f, 0.166f), (top + 0.082f, 0.17f), (top + 0.096f, 0.17f), (top + 0.098f, 0.166f), (top + 0.098f, 0));
            k.On(Bolt, Foot, X, Z, Y).Bolts(12, 0.191f, top + 0.033f, 0.017f, 0.13f);
            foreach (int a in Sides)
                foreach (int b in Sides)
                {
                    // Varões de chumbar, com anilha, porca e contraporca.
                    k.On(Bolt, Foot + new Vector3(a * 0.355f, 0.016f, b * 0.355f), X, Z, Y)
                        .Turn(24, (0, 0.03f), (0.004f, 0.03f), (0.005f, 0.028f), (0.005f, 0)).Nut(0.005f, 0.034f, 0.015f, a + b * 0.3f).Nut(0.021f, 0.034f, 0.01f, a * 0.4f).Thread(0.02f, 0.058f, 0.0105f);
                    k.On(Bolt, Foot + new Vector3(a * 0.217f, top + 0.016f, b * 0.217f), X, Z, Y).Bolt(0.018f, a * b);
                    // Esquadros soldados entre a caixa e a base.
                    var rib = new[] { new Vector2(0, 0), new Vector2(0.085f, 0), new Vector2(0.085f, 0.012f), new Vector2(0.012f, 0.1f), new Vector2(0, 0.1f) };
                    foreach (bool turn in new[] { false, true })
                    {
                        Vector3 o = turn ? X * a : Z * a, w = turn ? Z * b : X * b;
                        k.On(Dark, Foot + o * half + w * 0.15f + Y * 0.016f, o, Y, w).Plate(rib, -0.005f, 0.005f, 0.001f, 1);
                    }
                }
            // Cordão de soldadura à volta da caixa, em cima e em baixo.
            foreach (float y in new[] { 0.017f, top - 0.001f })
                foreach (int s in Sides)
                    foreach (bool turn in new[] { false, true })
                    {
                        Vector3 o = turn ? X * s : Z * s, w = turn ? Z : X;
                        var bead = new List<(float, float)> { (-0.205f, 0) };
                        for (int i = 0; i <= 82; i++) bead.Add((-0.205f + i * 0.005f, 0.0048f + (i & 1) * 0.0014f));
                        bead.Add((0.206f, 0));
                        k.On(Dark, Foot + o * half + Y * y, o, Y, w).Turn(8, bead.ToArray());
                    }
            // Tampa de inspeção, com parafusos, e a chapa com as características.
            foreach (var (o, w) in new[] { (Vector3.left, Z), (Z, X) })
            {
                Vector3 at = Foot + o * half + Y * 0.27f + (o == Z ? X * 0.115f : default);
                var size = o == Z ? new Vector2(0.15f, 0.3f) : new Vector2(0.3f, 0.34f);
                k.On(Dark, at, w, Y, o).Plate(Mold.Rect(size.x, size.y, 0.014f), 0, 0.005f, 0.0015f, 1);
                foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, at + w * (a * (size.x / 2 - 0.018f)) + Y * (b * (size.y / 2 - 0.018f)) + o * 0.005f, w, Y, o).Bolt(0.012f, a + b * 2);
            }
            k.On(Sign, Foot + new Vector3(-half - 0.0057f, 0.33f, 0), -Z, Y, -X).Label(default, 0.13f, 0.065f, 0, Plaque).Label(new Vector2(0, -0.12f), 0.09f, 0.09f, 0, Danger);
        }

        /// <summary>Quadro elétrico com porta, botão de emergência e coluna de luzes.</summary>
        internal static void Cabinet(Link k, Vector3 c)
        {
            k.On(Dark, c - Z * 0.02f, X, Y, Z).Plate(Mold.Rect(0.16f, 0.26f, 0.006f), 0, 0.022f, 0.001f);
            k.On(Grey, c, X, Y, Z).Plate(Mold.Rect(0.25f, 0.33f, 0.008f), 0, 0.128f, 0.0015f, 0.4f).Plate(Mold.Rect(0.242f, 0.322f, 0.01f), 0.131f, 0.146f, 0.003f, 0.6f);
            k.On(Rubber, c, X, Y, Z).Plate(Mold.Rect(0.234f, 0.314f, 0.006f), 0.12f, 0.133f);
            // Aba contra a água, por cima da porta.
            k.On(Grey, c + new Vector3(0, 0.168f, 0.076f), X, Z, Y).Plate(Mold.Rect(0.262f, 0.164f, 0.006f), -0.002f, 0.002f, 0.0006f, 1);
            foreach (int s in Sides)
            {
                // Dobradiças de um lado, fechos do outro.
                k.On(Steel, c + new Vector3(0.127f, s * 0.11f - 0.022f, 0.134f), X, Z, Y).Turn(14, (0, 0), (0, 0.0065f), (0.044f, 0.0065f), (0.044f, 0));
                k.On(Dark, c + new Vector3(-0.104f, s * 0.11f, 0.146f), X, Y, Z).Turn(18, (0, 0.0105f), (0.003f, 0.0105f), (0.004f, 0.009f), (0.004f, 0)).Plate(Mold.Rect(0.004f, 0.014f, 0.001f), 0.004f, 0.0055f);
            }
            // Emergência: chapa amarela, anel e cogumelo vermelho.
            Vector3 stop = c + new Vector3(0.045f, 0.075f, 0.146f);
            k.On(Yellow, stop, X, Y, Z).Plate(Mold.Rect(0.072f, 0.072f, 0.008f), 0, 0.012f, 0.002f, 1);
            k.On(Dark, stop, X, Y, Z).Turn(24, (0.012f, 0.0195f), (0.016f, 0.0185f), (0.016f, 0));
            k.On(Red, stop, X, Y, Z).Turn(32, (0.014f, 0.0125f), (0.026f, 0.0125f), (0.027f, 0.024f), (0.03f, 0.0262f), (0.036f, 0.0262f), (0.041f, 0.0225f), (0.0435f, 0.015f), (0.0445f, 0));
            foreach (var (x, mat) in new[] { (-0.052f, Lens), (-0.018f, Steel) })
                k.On(mat, c + new Vector3(x, 0.075f, 0.146f), X, Y, Z).Turn(22, (0, 0.0115f), (0.004f, 0.0115f), (0.005f, 0.0095f), (0.011f, 0.0095f), (0.0125f, 0.0075f), (0.0125f, 0));
            k.On(Sign, c + Z * 0.1466f, X, Y, Z).Label(new Vector2(0.01f, -0.03f), 0.07f, 0.07f, 0, Danger).Label(new Vector2(0.01f, -0.105f), 0.1f, 0.05f, 0, Plaque);
            // Bucins por baixo, por onde entram os cabos.
            foreach (float x in new[] { 0.01f, 0.07f, -0.05f })
                k.On(Dark, c + new Vector3(x, -0.165f, 0.07f), X, Z, -Y).Plate(Mold.Hex(0.034f, 0), 0, 0.012f, 0.002f).Turn(18, (0.012f, 0.0165f), (0.02f, 0.0165f), (0.03f, 0.021f), (0.033f, 0.021f), (0.033f, 0));

            // Coluna de luzes: só uma está acesa de cada vez (ver Lamp).
            Vector3 tower = c + new Vector3(-0.08f, -0.4f, 0.075f);
            k.On(Dark, tower, X, Z, Y).Turn(24, (0.568f, 0.026f), (0.574f, 0.026f), (0.58f, 0.012f), (0.69f, 0.012f), (0.694f, 0.0235f), (0.706f, 0.0245f), (0.708f, 0.0245f), (0.708f, 0));
            foreach (float y in new[] { 0.744f, 0.784f, 0.824f }) k.On(Dark, tower, X, Z, Y).Turn(24, (y, 0), (y, 0.0245f), (y + 0.004f, 0.0245f), (y + 0.004f, 0));
            k.On(Dark, tower, X, Z, Y).Turn(24, (0.828f, 0.0245f), (0.835f, 0.021f), (0.838f, 0));
            k.On(Red, tower, X, Z, Y).Turn(24, (0.788f, 0.0225f), (0.824f, 0.0225f));
            k.On(Lens, tower, X, Z, Y).Turn(24, (0.708f, 0.0222f), (0.784f, 0.0222f));
        }

        /// <summary>Vidro aceso da coluna de luzes. at = fundo do vidro.</summary>
        internal static GameObject Lamp(Transform t, int color, Vector3 at) =>
            new Kit().At(at, Quaternion.Euler(0, 0, 90)).Lathe(24, false, (0, 0.0229f, color), (0.034f, 0.0229f, color)).Build("Luz", t);

        /// <summary>Mesa de rolos: calhas aparafusadas, quatro pés reguláveis, travessas e guia.</summary>
        /// <param name="side">Meia largura até à calha.</param>
        /// <param name="guide">Onde fica a guia, ou 0 se não a leva.</param>
        internal static void Table(Link k, float side = 0.428f, float guide = 0.215f)
        {
            const float low = T - 0.118f, reach = 0.475f;
            var c = Mold.Thick(Mold.Bend(0.006f, 3, new Vector2(0.034f, T - 0.008f), new Vector2(0, T - 0.008f), new Vector2(0, low), new Vector2(0.034f, low)), 0.005f);
            foreach (int s in Sides)
            {
                var l = System.Array.ConvertAll(c, q => new Vector2(q.x * s, q.y));
                k.On(Dark, default, X, Y, Z).Sweep(l, new List<(Vector3, Vector3, float)> { (new Vector3(s * side, 0, -reach), X, 0), (new Vector3(s * side, 0, reach), X, reach * 2) });
                Vector3 o = X * s;
                // O veio de cada rolo acaba num parafuso.
                for (int i = -4; i <= 4; i++) k.On(Bolt, new Vector3(s * (side + 0.0025f), T - RollR - 0.006f, i * Pitch), Z, Y, o).Bolt(0.016f, i * 1.3f);
                foreach (int e in Sides)
                {
                    Vector3 leg = new Vector3(s * (side + 0.022f), 0, e * 0.385f);
                    k.On(Dark, leg, X, Z, Y).Plate(Mold.Rect(0.044f, 0.056f, 0.007f, 4), 0.1f, T - 0.07f, 0.001f, 1).Plate(Mold.Rect(0.034f, 0.046f, 0.005f), 0.076f, 0.11f, 0.001f);
                    foreach (float y in new[] { T - 0.085f, 0.175f }) k.On(Bolt, leg + o * 0.022f + Y * y, Z, Y, o).Bolt(0.017f, y * 40 + e);
                    k.On(Bolt, leg, X, Z, Y).Thread(0.024f, 0.085f, 0.0095f).Nut(0.032f, 0.027f, 0.012f, e).Nut(0.06f, 0.027f, 0.012f, s).Turn(24, (0.018f, 0.032f), (0.024f, 0.032f), (0.032f, 0.018f), (0.032f, 0));
                    k.On(Rubber, leg, X, Z, Y).Turn(28, (0, 0), (0, 0.041f), (0.003f, 0.044f), (0.012f, 0.044f), (0.018f, 0.04f), (0.021f, 0.034f), (0.021f, 0));
                }
                // Travessa ao comprido, entre os pés.
                k.On(Dark, new Vector3(s * (side + 0.022f), 0.175f, 0), X, Y, Z).Plate(Mold.Rect(0.026f, 0.04f, 0.005f), -0.36f, 0.36f, 0.001f);
            }
            foreach (int e in Sides) k.On(Dark, new Vector3(0, 0.2f, e * 0.385f), Y, Z, X).Plate(Mold.Rect(0.04f, 0.026f, 0.005f), -side - 0.002f, side + 0.002f, 0.001f);

            // Guia do outro lado, onde a madeira encosta, presa com dois suportes. Está aberta onde o disco passa.
            float rail = guide;
            if (guide > 0) foreach (float z in new[] { -0.33f, 0.33f })
            {
                k.On(Grey, new Vector3(rail + (side - rail) * 0.517f, T + 0.026f, z), X, Z, Y).Plate(Mold.Rect((side - rail) * 1.034f, 0.034f, 0.005f), 0, 0.005f, 0.0008f);
                k.On(Grey, new Vector3(side - 0.01f, T + 0.008f, z), Z, Y, X).Plate(Mold.Rect(0.034f, 0.044f, 0.004f), 0, 0.005f, 0.0008f);
                k.On(Bolt, new Vector3(rail + 0.035f, T + 0.031f, z), X, Z, Y).Bolt(0.014f, z * 9);
                k.On(Bolt, new Vector3(side - 0.045f, T + 0.031f, z), X, Z, Y).Bolt(0.014f, z * 5);
            }
            if (guide > 0) k.On(Steel, new Vector3(rail, T + 0.028f, 0), Z, Y, X).Plate(Mold.Round(3, (-0.46f, -0.02f, 0.012f), (0.02f, -0.02f, 0.004f), (0.02f, 0.02f, 0.004f), (-0.46f, 0.02f, 0.012f)), 0, 0.006f, 0.001f)
                .Plate(Mold.Round(3, (0.085f, -0.02f, 0.004f), (0.46f, -0.02f, 0.012f), (0.46f, 0.02f, 0.012f), (0.085f, 0.02f, 0.004f)), 0, 0.006f, 0.001f);

            // Célula que vê a peça chegar.
            Vector3 eye = new Vector3(-side + 0.02f, T + 0.035f, 0.4f);
            k.On(Grey, eye - Y * 0.015f, Z, Y, X).Plate(Mold.Rect(0.026f, 0.07f, 0.004f), -0.003f, 0, 0.0006f);
            k.On(Dark, eye, Z, Y, X).Plate(Mold.Rect(0.022f, 0.044f, 0.004f), 0, 0.026f, 0.0015f);
            k.On(Red, eye + X * 0.026f, Z, Y, X).Turn(16, (0, 0.0075f), (0.0015f, 0.007f), (0.0015f, 0));
        }

        /// <summary>Um rolo ao longo de Z, com esta metade do comprimento.</summary>
        internal static Mold Roller(Mold m, float h) =>
            m.Turn(28, (-h, 0), (-h, 0.008f), (-h + 0.022f, 0.008f), (-h + 0.022f, 0.026f), (-h + 0.026f, 0.0285f), (-h + 0.027f, RollR - 0.002f), (-h + 0.029f, RollR),
                (h - 0.029f, RollR), (h - 0.027f, RollR - 0.002f), (h - 0.026f, 0.0285f), (h - 0.022f, 0.026f), (h - 0.022f, 0.008f), (h, 0.008f), (h, 0));

        /// <summary>Os nove rolos da mesa, parados.</summary>
        internal static void Rolls(Link k, float h)
        {
            for (int i = -4; i <= 4; i++) Roller(k.On("RealRoll", new Vector3(0, T - RollR, i * Pitch), Z, Y, X), h);
        }

        void Rollers()
        {
            var one = Roller(new Mold(), 0.424f);
            Mesh mesh = null;
            for (int i = -4; i <= 4; i++)
            {
                var go = mesh ? Kit.Show("Rolo", t, mesh, Mats.Sample("RealRoll")) : one.Show("Rolo", t, Mats.Sample("RealRoll"));
                mesh = go.GetComponent<MeshFilter>().sharedMesh;
                go.transform.localPosition = new Vector3(0, T - RollR, i * Pitch);
                go.transform.localRotation = Quaternion.LookRotation(X, Y) * Quaternion.Euler(0, 0, i * 77);
                rollers.Add(go.transform);
                Triangles += one.Triangles;
            }
        }

        // ---------- Robô (z para a frente, x para a direita) ----------

        /// <summary>Tampa de motor: disco escuro com rebordo, parafusos à volta e um ressalto ao meio.</summary>
        static void Cover(Link k, Vector3 at, Vector3 axis, float r, float deep, int bolts)
        {
            Vector3 x = Vector3.Cross(Y, axis);
            k.On(Dark, at, x, Y, axis).Turn(40, (0, r), (deep - 0.008f, r), (deep - 0.002f, r - 0.004f), (deep, r - 0.009f), (deep, r * 0.5f), (deep + 0.003f, r * 0.46f), (deep + 0.003f, 0));
            k.On(Bolt, at, x, Y, axis).Bolts(bolts, r * 0.74f, deep, r * 0.13f, 0.2f);
        }

        internal static Vector2[] S(float x, float z, float r) => Mold.Rect(x, z, r, 6);

        internal static void Turret(Link k)
        {
            k.On(Yellow, default, X, Z, Y).Turn(56, (0.6f, 0), (0.6f, 0.17f), (0.604f, 0.175f), (0.63f, 0.175f), (0.637f, 0.168f), (0.637f, 0))
                .Cast((0.636f, 0, S(0.32f, 0.32f, 0.158f)), (0.655f, 0.01f, S(0.296f, 0.296f, 0.13f)), (0.69f, 0.035f, S(0.262f, 0.24f, 0.07f)), (0.72f, 0.055f, S(0.244f, 0.212f, 0.035f)), (0.738f, 0.06f, S(0.238f, 0.204f, 0.025f)));
            k.On(Bolt, default, X, Z, Y).Bolts(16, 0.1655f, 0.634f, 0.01f);
            var cheek = Mold.Round(8, (-0.095f, -0.11f, 0.004f), (0.095f, -0.11f, 0.004f), (0.094f, 0.094f, 0.0925f), (-0.094f, 0.094f, 0.0925f));
            foreach (int s in Sides)
            {
                k.On(Yellow, Shoulder, Z, Y, X * s).Plate(cheek, 0.067f, 0.12f, 0.006f, 1);
                k.On(Steel, Shoulder, Z, Y, X * s).Turn(40, (0.0655f, 0.081f), (0.068f, 0.081f));
            }
            Cover(k, Shoulder - X * 0.12f, -X, 0.083f, 0.04f, 8);
            Cover(k, Shoulder + X * 0.12f, X, 0.078f, 0.024f, 8);
            // Motor do ombro, com alhetas de arrefecimento.
            var fins = new List<(float, float)> { (0.14f, 0.056f), (0.152f, 0.056f) };
            for (int i = 0; i < 7; i++) fins.AddRange(new[] { (0.154f + i * 0.0095f, 0.057f), (0.158f + i * 0.0095f, 0.057f), (0.1592f + i * 0.0095f, 0.049f), (0.1625f + i * 0.0095f, 0.049f) });
            fins.AddRange(new[] { (0.222f, 0.055f), (0.238f, 0.055f), (0.243f, 0.05f), (0.243f, 0f) });
            k.On(Dark, Shoulder, Z, Y, X).Turn(32, fins.ToArray());
            // Caixa de ligações atrás, de onde saem as mangueiras.
            Vector3 box = new Vector3(0, 0.665f, -0.145f);
            k.On(Dark, box, X, Z, Y).Plate(Mold.Rect(0.2f, 0.085f, 0.01f), -0.025f, 0.05f, 0.003f, 1);
            foreach (int x in Sides) k.On(Bolt, box + new Vector3(x * 0.085f, 0.0125f, -0.0425f), X, Y, -Z).Bolt(0.011f, x);
            k.On(Sign, box + new Vector3(0, 0.0125f, -0.0432f), -X, Y, -Z).Label(default, 0.1f, 0.05f, 0, Plaque);
            foreach (var (x, r) in new[] { (-0.055f, 0.027f), (0.005f, 0.013f), (0.045f, 0.011f) })
                k.On(r > 0.02f ? Dark : Steel, box + new Vector3(x, 0.05f, 0), X, Z, Y).Plate(Mold.Hex(r * 2, 0.3f), 0, 0.012f, 0.0015f, 1).Turn(20, (0.012f, r * 0.9f), (0.03f, r * 0.9f), (0.032f, r * 0.8f), (0.032f, 0));
        }

        internal static void Upper(Link k)
        {
            k.On(Yellow, default, Z, Y, X).Turn(44, (-0.064f, 0), (-0.064f, 0.08f), (-0.06f, 0.085f), (0.06f, 0.085f), (0.064f, 0.08f), (0.064f, 0));
            k.On(Yellow, Y * Link1, Z, Y, X).Turn(40, (-0.054f, 0), (-0.054f, 0.066f), (-0.05f, 0.071f), (0.05f, 0.071f), (0.054f, 0.066f), (0.054f, 0));
            k.On(Yellow, default, X, Z, Y).Cast((0, 0, S(0.11f, 0.15f, 0.03f)), (0.07f, 0, S(0.112f, 0.158f, 0.032f)), (0.12f, -0.002f, S(0.114f, 0.156f, 0.036f)), (0.2f, -0.005f, S(0.112f, 0.146f, 0.038f)),
                (0.36f, -0.008f, S(0.108f, 0.128f, 0.038f)), (0.52f, -0.006f, S(0.104f, 0.118f, 0.036f)), (0.62f, -0.002f, S(0.1f, 0.118f, 0.032f)), (Link1, 0, S(0.096f, 0.124f, 0.03f)));
            foreach (int s in Sides)
            {
                // Tampa lateral do braço, com parafusos.
                Vector3 at = new Vector3(s * 0.0525f, 0.355f, -0.008f);
                k.On(Yellow, at, Z, Y, X * s).Plate(Mold.Rect(0.062f, 0.33f, 0.024f, 5), -0.004f, 0.0065f, 0.002f, 1);
                foreach (int a in Sides) foreach (float y in new[] { -0.135f, -0.045f, 0.045f, 0.135f }) k.On(Bolt, at + new Vector3(s * 0.0065f, y, a * 0.021f), Z, Y, X * s).Bolt(0.0085f, y * 70 + a);
                k.On(Sign, at + X * (s * 0.0071f), Z * -s, Y, X * s).Label(new Vector2(0, 0.092f), 0.034f, 0.034f, 0, Danger);
            }
            foreach (float y in new[] { 0.19f, 0.5f }) Clamp(k, new Vector3(-0.055f, y, -0.125f), -0.06f);
        }

        /// <summary>Abraçadeira que segura a mangueira ao braço, com o pé que a prende.</summary>
        static void Clamp(Link k, Vector3 c, float to)
        {
            k.On(Dark, c, X, Z, Y).Turn(24, (-0.015f, 0.021f), (-0.015f, 0.027f), (-0.013f, 0.029f), (0.013f, 0.029f), (0.015f, 0.027f), (0.015f, 0.021f));
            k.On(Dark, new Vector3(c.x + 0.012f, c.y, 0), X, Z, Y).Plate(new[] { new Vector2(-0.016f, c.z + 0.02f), new Vector2(0.016f, c.z + 0.02f), new Vector2(0.016f, to + 0.012f), new Vector2(-0.016f, to + 0.012f) }, -0.011f, 0.011f, 0.0015f);
            k.On(Bolt, c - X * 0.0275f, Z, Y, -X).Bolt(0.009f, c.y * 30);
        }

        internal static void Fore(Link k) { Forearm(k); Fork(k); }

        /// <summary>O antebraço até à junta onde o garfo roda.</summary>
        internal static void Forearm(Link k)
        {
            var cheek = Mold.Round(8, (-0.083f, -0.083f, 0.0815f), (0.083f, -0.083f, 0.0815f), (0.083f, 0.19f, 0.01f), (-0.083f, 0.19f, 0.01f));
            foreach (int s in Sides)
            {
                k.On(Yellow, default, Z, Y, X * s).Plate(cheek, 0.057f, 0.102f, 0.006f, 1);
                k.On(Steel, default, Z, Y, X * s).Turn(36, (0.0555f, 0.068f), (0.058f, 0.068f));
            }
            Cover(k, -X * 0.102f, -X, 0.074f, 0.046f, 8);
            Cover(k, X * 0.102f, X, 0.068f, 0.02f, 8);
            k.On(Yellow, default, X, Z, Y).Cast((0.155f, 0, S(0.2f, 0.162f, 0.02f)), (0.19f, 0, S(0.202f, 0.164f, 0.032f)), (0.225f, 0, S(0.19f, 0.158f, 0.046f)), (0.262f, 0, S(0.158f, 0.146f, 0.058f)), (0.3f, 0, S(0.138f, 0.138f, 0.068f)))
                .Turn(44, (0.298f, 0.07f), (0.3f, 0.08f), (0.303f, 0.083f), (0.321f, 0.083f), (0.324f, 0.08f), (0.324f, 0.066f), (0.332f, 0.063f), (0.36f, 0.061f), (0.542f, 0.052f), (0.55f, 0.054f),
                    (0.55f, 0.065f), (0.553f, 0.068f), (0.571f, 0.068f), (0.574f, 0.065f), (0.574f, 0));
            k.On(Bolt, default, X, Z, Y).Bolts(12, 0.0735f, 0.324f, 0.0095f);
            k.On(Bolt, default, X, Z, -Y).Bolts(10, 0.06f, -0.55f, 0.0085f);
            // Motor que roda o punho, pousado em cima, e a ficha dele.
            Vector3 servo = new Vector3(0.048f, 0, -0.128f);
            k.On(Yellow, servo, X, Z, Y).Plate(Mold.Rect(0.092f, 0.1f, 0.012f), 0.158f, 0.186f, 0.003f, 1);
            k.On(Dark, servo, X, Z, Y).Plate(Mold.Rect(0.076f, 0.076f, 0.01f), 0.048f, 0.158f, 0.002f, 1).Plate(Mold.Rect(0.07f, 0.07f, 0.016f), 0.018f, 0.05f, 0.005f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, servo + new Vector3(a * 0.037f, 0.186f, b * 0.04f), X, Z, Y).Bolt(0.0085f, a + b);
            k.On(Steel, servo + new Vector3(0, 0.07f, -0.038f), X, Y, -Z).Turn(20, (0, 0.013f), (0.012f, 0.013f), (0.014f, 0.0115f), (0.022f, 0.0115f), (0.022f, 0));
            k.On(Sign, new Vector3(-0.1026f, 0.135f, 0), Z, Y, -X).Label(default, 0.05f, 0.05f, 0, Danger);
            foreach (float y in new[] { 0.31f, 0.56f }) Clamp(k, new Vector3(-0.045f, y, y < 0.4f ? -0.12f : -0.108f), -0.05f);
        }

        /// <summary>Garfo do punho, que roda na ponta do antebraço.</summary>
        internal static void Fork(Link k)
        {
            k.On(Yellow, default, X, Z, Y).Cast((0.573f, 0, S(0.12f, 0.112f, 0.054f)), (0.6f, 0, S(0.136f, 0.106f, 0.044f)), (0.635f, 0, S(0.154f, 0.1f, 0.026f)), (0.665f, 0, S(0.154f, 0.098f, 0.018f)));
            var fork = Mold.Round(7, (-0.05f, -0.12f, 0.006f), (0.05f, -0.12f, 0.006f), (0.05f, 0.05f, 0.049f), (-0.05f, 0.05f, 0.049f));
            foreach (int s in Sides)
            {
                k.On(Yellow, Y * Link2, Z, Y, X * s).Plate(fork, 0.047f, 0.079f, 0.004f, 1);
                Cover(k, new Vector3(s * 0.079f, Link2, 0), X * s, 0.045f, s < 0 ? 0.024f : 0.012f, 6);
            }
        }

        /// <summary>Punho e ferramenta: flange, suporte e motor com alhetas. O disco é à parte, porque roda.</summary>
        static void Hand(Link k) { Knuckle(k); Motor(k); }

        /// <summary>Punho e a flange onde se prende qualquer ponta.</summary>
        internal static void Knuckle(Link k)
        {
            k.On(Yellow, default, Z, Y, X).Turn(36, (-0.044f, 0), (-0.044f, 0.044f), (-0.041f, 0.047f), (0.041f, 0.047f), (0.044f, 0.044f), (0.044f, 0));
            k.On(Yellow, default, X, Z, -Y).Cast((0, 0, S(0.082f, 0.088f, 0.02f)), (0.05f, 0, S(0.084f, 0.09f, 0.028f)), (0.08f, 0, S(0.088f, 0.088f, 0.04f)), (0.094f, 0, S(0.09f, 0.09f, 0.0445f)));
            k.On(Dark, default, X, Z, -Y).Turn(36, (0.094f, 0.047f), (0.096f, 0.049f), (0.108f, 0.049f), (0.11f, 0.044f), (0.114f, 0.044f), (0.114f, 0));
            k.On(Steel, default, X, Z, -Y).Turn(36, (0.113f, 0.044f), (0.114f, 0.051f), (0.126f, 0.051f), (0.128f, 0.049f), (0.128f, 0));
        }

        /// <summary>Motor da serra, no espaço do punho.</summary>
        internal static void Motor(Link k)
        {
            // O suporte fica todo para o lado do motor, para o disco não lhe tocar.
            k.On(Dark, X * 0.014f, X, Z, -Y).Plate(Mold.Rect(0.108f, 0.1f, 0.01f), 0.128f, 0.141f, 0.002f, 1);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, new Vector3(0.014f + a * 0.044f, -0.128f, b * 0.041f), X, Z, Y).Bolt(0.01f, a * 2 + b);

            // Suporte de alumínio que abraça o motor, com o rasgo de aperto à frente.
            Vector3 c = Y * -Drop;
            k.On(Steel, c, Z, Y, X).Plate(Mold.Round(6, (-0.06f, -0.056f, 0.048f), (0.06f, -0.056f, 0.048f), (0.06f, 0.11f, 0.006f), (-0.06f, 0.11f, 0.006f)), -0.018f, 0.068f, 0.003f);
            k.On(Dark, c + new Vector3(0.025f, 0.06f, 0.0602f), X, Y, Z).Plate(Mold.Rect(0.078f, 0.003f, 0), -0.002f, 0.0004f);
            foreach (int a in Sides) foreach (float y in new[] { 0.04f, 0.085f }) k.On(Bolt, c + new Vector3(0.025f + a * 0.028f, y, 0.06f), X, Y, Z).Bolt(0.011f, y * 50 + a);
            var motor = new List<(float, float)> { (-0.045f, 0), (-0.045f, 0.026f), (-0.034f, 0.03f), (-0.03f, 0.046f), (-0.018f, 0.0475f), (0.068f, 0.0475f), (0.07f, 0.051f) };
            for (int i = 0; i < 7; i++) motor.AddRange(new[] { (0.071f + i * 0.009f, 0.0515f), (0.0745f + i * 0.009f, 0.0515f), (0.0755f + i * 0.009f, 0.0445f), (0.079f + i * 0.009f, 0.0445f) });
            motor.AddRange(new[] { (0.135f, 0.05f), (0.152f, 0.05f), (0.157f, 0.044f), (0.157f, 0f) });
            k.On(Dark, c, Z, Y, X).Turn(36, motor.ToArray());
            k.On(Bolt, c, Z, Y, X).Bolts(6, 0.034f, 0.157f, 0.008f);
            // Caixa de ligações do motor, onde entra a mangueira.
            k.On(Dark, c + new Vector3(0.108f, 0.07f, 0), X, Z, Y).Plate(Mold.Rect(0.066f, 0.07f, 0.008f), -0.028f, 0.018f, 0.003f, 1).Turn(20, (0.018f, 0.0255f), (0.03f, 0.0255f), (0.033f, 0.024f), (0.033f, 0));
            // Ligação do ar comprimido.
            k.On(Steel, c + new Vector3(-0.012f, 0.06f, 0.06f), X, Y, Z).Plate(Mold.Rect(0.016f, 0.036f, 0.003f), 0, 0.014f, 0.001f);
            k.On(Bolt, c + new Vector3(-0.012f, 0.078f, 0.067f), X, Z, Y).Plate(Mold.Hex(0.013f, 0), 0, 0.01f, 0.001f);
        }

        /// <summary>Disco de serra com dentes de pastilha, entre duas flanges.</summary>
        internal static void Saw(Link k) => Saw(k, Disc);
        internal static void Saw(Link k, float disc)
        {
            int teeth = Mathf.RoundToInt(48 * disc / Disc);
            // Daqui para fora é tudo igual em qualquer tamanho; um disco maior só tem mais chapa.
            float more = disc - Disc;
            if (Mold.Rough)
            {
                k.On("RealBlade", default, Z, Y, X).Turn(80, (-0.0014f, 0), (-0.0014f, disc - 0.005f), (0.0014f, disc - 0.005f), (0.0014f, 0));
                k.On(Steel, default, Z, Y, X).Turn(36, (-0.007f, 0), (-0.007f, 0.033f), (0.01f, 0.033f), (0.01f, 0));
                return;
            }
            var o = new List<Vector2>();
            for (int i = 0; i < teeth; i++)
                foreach (var (a, r) in new[] { (0f, 0.1475f), (0.1f, 0.1532f), (0.2f, Disc), (0.46f, 0.1582f), (0.66f, 0.1515f), (0.82f, 0.1478f) })
                {
                    float q = (i + a) * Mathf.PI * 2 / teeth;
                    o.Add(new Vector2(Mathf.Cos(q), Mathf.Sin(q)) * (r + more));
                }
            k.On("RealBlade", default, Z, Y, X).Plate(o.ToArray(), -0.0014f, 0.0014f);
            // Faces retificadas, com os riscos às voltas.
            foreach (int s in Sides) k.On("RealBlade", default, Z, Y, X * s).Turn(64, (0.0014f, 0.145f + more), (0.0016f, 0.1445f + more), (0.0016f, 0.03f));
            // Pastilhas soldadas, um pouco mais largas do que o disco.
            for (int i = 0; i < teeth; i++)
            {
                float q = (i + 0.24f) * Mathf.PI * 2 / teeth;
                Vector3 d = Y * Mathf.Sin(q) + Z * Mathf.Cos(q);
                k.On(Bolt, d * (0.1565f + more), d, Vector3.Cross(d, X), X).Plate(Mold.Rect(0.0075f, 0.0032f, 0), -0.0021f, 0.0021f);
            }
            k.On(Steel, default, Z, Y, -X).Turn(36, (-0.01f, 0), (-0.01f, 0.033f), (-0.0014f, 0.035f), (0.0014f, 0.035f), (0.005f, 0.0335f), (0.007f, 0.028f), (0.007f, 0)).Turn(36, (0.0013f, 0.052f), (0.0021f, 0.0515f), (0.0021f, 0.03f));
            k.On(Bolt, default, Z, Y, -X).Nut(0.007f, 0.026f, 0.011f).Thread(0.016f, 0.026f, 0.0075f);
        }

        // ---------- Movimento ----------

        /// <summary>Leva o punho a um sítio da máquina. yaw roda a torre; pitch inclina a ferramenta.</summary>
        void Pose(float x, float y, float yaw, float pitch)
        {
            turret.t.localRotation = Quaternion.Euler(0, yaw, 0);
            var d = new Vector2(x - Foot.x - Shoulder.z, y - Shoulder.y);
            float far = Mathf.Clamp(d.magnitude, 0.3f, (Link1 + Link2) * 0.999f);
            float bend = Mathf.Acos((Link1 * Link1 + far * far - Link2 * Link2) / (2 * Link1 * far)), rise = Mathf.Atan2(d.y, d.x) + bend;
            var elbow = new Vector2(Mathf.Cos(rise), Mathf.Sin(rise)) * Link1;
            Vector2 rest = d - elbow;
            Missed = Mathf.Max(Missed, Mathf.Abs(rest.magnitude - Link2));
            upper.t.localPosition = Shoulder;
            upper.t.localRotation = Quaternion.Euler(90 - rise * Mathf.Rad2Deg, 0, 0);
            fore.t.localPosition = Shoulder + new Vector3(0, elbow.y, elbow.x);
            fore.t.localRotation = Quaternion.Euler(90 - Mathf.Atan2(rest.y, rest.x) * Mathf.Rad2Deg, 0, 0);
            hand.t.localPosition = Shoulder + new Vector3(0, d.y, d.x);
            hand.t.localRotation = Quaternion.Euler(pitch, 0, 0);

            // As mangueiras passam pelas abraçadeiras e fazem folga nas juntas.
            Vector3 U(float a, float b, float c) => upper.t.localPosition + upper.t.localRotation * new Vector3(a, b, c);
            Vector3 F(float a, float b, float c) => fore.t.localPosition + fore.t.localRotation * new Vector3(a, b, c);
            Vector3 H(float a, float b, float c) => hand.t.localPosition + hand.t.localRotation * new Vector3(a, b, c);
            main.Set(new Vector3(-0.055f, 0.74f, -0.145f), new Vector3(-0.055f, 0.82f, -0.15f), U(-0.055f, 0.19f, -0.125f), U(-0.055f, 0.35f, -0.122f), U(-0.055f, 0.5f, -0.125f), U(-0.055f, 0.69f, -0.155f),
                F(-0.05f, 0.1f, -0.15f), F(-0.045f, 0.31f, -0.12f), F(-0.045f, 0.44f, -0.11f), F(-0.045f, 0.56f, -0.108f), F(0.02f, 0.72f, -0.13f), H(0.108f, -0.02f, 0.02f), H(0.108f, -0.14f, 0), H(0.108f, -0.16f, 0));
            air.Set(new Vector3(0.005f, 0.74f, -0.145f), new Vector3(0.005f, 0.82f, -0.145f), U(-0.018f, 0.19f, -0.115f), U(-0.02f, 0.35f, -0.104f), U(-0.02f, 0.5f, -0.112f), U(-0.018f, 0.7f, -0.13f),
                F(-0.012f, 0.1f, -0.125f), F(-0.01f, 0.31f, -0.105f), F(-0.014f, 0.44f, -0.088f), F(-0.01f, 0.56f, -0.095f), F(-0.03f, 0.74f, -0.1f), H(-0.062f, 0.03f, 0.08f), H(-0.035f, -0.08f, 0.1f), H(-0.012f, -0.15f, 0.07f), H(-0.012f, -0.166f, 0.067f));
            cable.Set(new Vector3(0.045f, 0.74f, -0.145f), new Vector3(0.045f, 0.82f, -0.145f), U(0.012f, 0.19f, -0.105f), U(0.012f, 0.35f, -0.094f), U(0.012f, 0.5f, -0.1f), U(0.02f, 0.72f, -0.115f),
                F(0.03f, 0.03f, -0.19f), F(0.048f, 0.07f, -0.2f), F(0.048f, 0.07f, -0.18f));
        }

        /// <summary>Sítios por onde o punho passa: parado, por cima, dentro, fim do corte, a subir e outra vez parado.</summary>
        static readonly (float at, float x, float y, float yaw, float pitch)[] Steps =
        {
            (0, -0.3f, Clear + 0.12f, -13, 6), (0.2f, -0.27f, Clear, 0, 0), (0.32f, -0.27f, Deep, 0, 0), (0.74f, 0.15f, Deep, 0, 0), (0.83f, 0.13f, Clear, 0, 0), (1, -0.3f, Clear + 0.12f, -13, 6)
        };

        /// <summary>Segundos de um corte, do princípio ao fim, e a parte dele em que o disco já subiu.</summary>
        public const float Seconds = 3.4f, Free = 0.83f;

        /// <summary>Põe o braço num instante do corte, de 0 a 1.</summary>
        public void Work(float u)
        {
            int i = 0;
            while (i < Steps.Length - 2 && u > Steps[i + 1].at) i++;
            var (a, b) = (Steps[i], Steps[i + 1]);
            float k = Mathf.SmoothStep(0, 1, (u - a.at) / (b.at - a.at)), x = Mathf.Lerp(a.x, b.x, k);
            Pose(x, Mathf.Lerp(a.y, b.y, k), Mathf.Lerp(a.yaw, b.yaw, k), Mathf.Lerp(a.pitch, b.pitch, k));
            Front = u <= Steps[2].at ? -9 : u >= Steps[3].at ? 9 : x + 0.12f;
        }

        /// <summary>Faz rodar o disco e voar a serradura. cutting = o disco está dentro da madeira.</summary>
        public void Tick(float dt, bool busy, bool cutting, float rolled)
        {
            spin = Mathf.MoveTowards(spin, busy ? 2300 : 0, dt * 2600);
            blade.t.localRotation *= Quaternion.Euler(spin * dt, 0, 0);
            foreach (var r in rollers) r.localRotation *= Quaternion.Euler(0, 0, rolled / RollR * Mathf.Rad2Deg);
            green.SetActive(!busy);
            amber.SetActive(busy);
            chips.Tick(dt, cutting, new Vector3(Front - 0.1f, T + 0.03f, CutAt));
        }

        // ---------- Serradura ----------

        /// <summary>Serradura que já caiu: aparas miúdas no chão, por baixo do corte, e nas calhas.</summary>
        void Sawdust()
        {
            var k = new Link("Serradura", t);
            Dust(k, 7000);
            Triangles += k.Show();
        }

        internal static void Dust(Link k, int count)
        {
            var r = new System.Random(5);
            float R() => (float)r.NextDouble();
            float Bell() => (R() + R() + R() + R() - 2) / 2;
            for (int i = 0; i < count; i++)
            {
                bool floor = i % 13 != 0;
                Vector3 p = floor ? new Vector3(Bell() * (0.35f + R() * 0.5f) - 0.06f, 0.0015f, CutAt + Bell() * (0.3f + R() * 0.5f)) : new Vector3(Sides[r.Next(2)] * (0.434f + R() * 0.024f), T - 0.114f, Bell() * 0.5f);
                // Por cima da base do pedestal pousa na chapa.
                if (floor && p.x < -0.585f) p.y += 0.016f;
                float size = 0.0017f + 0.0046f * R() * R(), a = R() * 6.28f;
                Vector3 x = new Vector3(Mathf.Cos(a), (R() - 0.5f) * 0.5f, Mathf.Sin(a)).normalized, y = Vector3.Cross(Y, x).normalized, up = Vector3.Cross(x, y);
                var m = k.On("RealDust", p + Y * (size * 0.25f), x, y, up.y < 0 ? -up : up);
                int q = m.Put(new Vector3(-size, -size * 0.6f, 0), Z, new Vector2(i * 0.137f, 0));
                m.Put(new Vector3(size, -size * 0.45f, 0), Z, new Vector2(i * 0.137f, 0.01f));
                m.Put(new Vector3(size * 0.7f, size * 0.6f, 0), Z, new Vector2(i * 0.137f, 0.02f));
                m.Put(new Vector3(-size * 0.8f, size * 0.5f, 0), Z, new Vector2(i * 0.137f, 0.03f));
                m.Quad(q, q + 1, q + 2, q + 3);
            }
        }

        /// <summary>Aparas no ar, numa só malha.</summary>
        sealed class Chips
        {
            const int Count = 170;
            readonly Vector3[] at = new Vector3[Count], speed = new Vector3[Count], v = new Vector3[Count * 4], n = new Vector3[Count * 4];
            readonly float[] life = new float[Count];
            readonly Mesh mesh;
            float due;
            int next;
            bool flying;

            public Chips(Transform parent)
            {
                var tr = new List<int>();
                for (int i = 0; i < Count; i++) foreach (int q in new[] { 0, 1, 2, 0, 2, 3, 0, 3, 1, 1, 3, 2 }) tr.Add(i * 4 + q);
                for (int i = 0; i < n.Length; i++) n[i] = Vector3.up;
                mesh = new Mesh { name = "Aparas" };
                mesh.MarkDynamic();
                mesh.vertices = v;
                mesh.normals = n;
                mesh.SetUVs(0, new Vector2[v.Length]);
                mesh.SetUVs(1, new Vector2[v.Length]);
                mesh.colors = new Color[v.Length];
                mesh.SetTriangles(tr, 0);
                mesh.bounds = new Bounds(new Vector3(0, 0.4f, 0), Vector3.one * 4);
                Kit.Show("Aparas", parent, mesh, Mats.Sample("RealDust")).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            public void Tick(float dt, bool on, Vector3 from)
            {
                // Sem aparas no ar não há nada a fazer.
                if (!on && !flying) return;
                flying = on;
                due = on ? due + dt * 210 : 0;
                for (; due >= 1; due--)
                {
                    next = (next + 1) % Count;
                    at[next] = from + Random.insideUnitSphere * 0.02f;
                    // O disco atira as aparas para trás e para cima, em leque.
                    speed[next] = new Vector3(-Random.Range(0.5f, 1.9f), Random.Range(0.3f, 1.7f), Random.Range(-0.45f, 0.45f));
                    life[next] = 0.9f;
                }
                for (int i = 0; i < Count; i++)
                {
                    float size = 0;
                    int q = i * 4;
                    if (life[i] <= 0)
                    {
                        v[q] = v[q + 1] = v[q + 2] = v[q + 3] = at[i];
                        continue;
                    }
                    flying = true;
                    {
                        life[i] -= dt;
                        speed[i] = speed[i] * Mathf.Exp(-1.6f * dt) + Vector3.down * (6.5f * dt);
                        at[i] += speed[i] * dt;
                        if (at[i].y < 0.003f) life[i] = 0;
                        size = life[i] > 0 ? 0.0022f + 0.0026f * (i * 7 % 11) / 10f : 0;
                    }
                    Vector3 a = Quaternion.Euler(i * 47 + life[i] * 900, i * 91 + life[i] * 500, 0) * Vector3.forward;
                    Vector3 b = Vector3.Cross(a, Mathf.Abs(a.y) > 0.9f ? Vector3.right : Vector3.up).normalized, c = Vector3.Cross(a, b);
                    v[q] = at[i] + a * size;
                    v[q + 1] = at[i] + b * size;
                    v[q + 2] = at[i] - b * (size * 0.6f) + c * (size * 0.8f);
                    v[q + 3] = at[i] - b * (size * 0.6f) - c * (size * 0.5f);
                    n[q] = a;
                    n[q + 1] = b;
                    n[q + 2] = c;
                    n[q + 3] = -c;
                }
                mesh.vertices = v;
                mesh.normals = n;
            }
        }
    }
}
