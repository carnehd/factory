using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;
using P = Factory.RealPlumbing;

namespace Factory
{
    /// <summary>
    /// A cavidade do molde: a mesma forma que o Processor dá ao vidro, em unidades do mundo e a contar da base da peça.
    /// </summary>
    public sealed class MoldForm
    {
        /// <summary>Folga entre o vidro e o molde, espessura mínima da parede, e até onde uma metade pode ir.</summary>
        public const float Slack = 0.0015f, Wall = 0.045f, Reach = 0.5f;
        const float S = PartItem.Scale, Neck = 0.032f, Least = 0.13f;
        const int Sides = 32;
        static readonly float grow = 1 / Mathf.Cos(Mathf.PI / Sides);

        public readonly ToolStep step;
        public readonly bool box;
        /// <summary>Altura da peça, altura do molde, meia largura e fundura de cada metade.</summary>
        public readonly float h, top, hx, depth;
        /// <summary>Meia largura e meio fundo de um bloco, com a folga.</summary>
        public readonly float bx, bz;
        /// <summary>Quanto uma metade tem de se afastar da peça para poder subir, e quanto se afasta.</summary>
        public readonly float need, open;
        /// <summary>A peça não deixa as duas abrirem ao mesmo tempo: sobe uma, e a seguir a outra.</summary>
        public readonly bool turns;
        /// <summary>Quanto as metades sobem para a peça passar por baixo.</summary>
        public readonly float lift;
        readonly float widest;

        /// <param name="least">O que as metades sobem no mínimo, para o que entra passar por baixo delas.</param>
        public MoldForm(ToolStep s, float least = 0.3f)
        {
            step = s;
            box = s.profile == TurnProfile.Bloco;
            h = (s.profile == TurnProfile.Esfera ? s.size.x : s.size.y) * S;
            top = h + Mathf.Max(0.05f, 0.16f - h);
            (bx, bz) = (s.size.x * S / 2 + Slack, s.size.z * S / 2 + Slack);
            float most = 0;
            if (!box)
            {
                for (int i = 0; i <= 128; i++)
                {
                    float y = h * i / 128f, r = Radius(y);
                    if (r > most + 1e-5f) (most, widest) = (r, y);
                }
                // Por baixo da parte mais larga o molde é mais estreito do que a peça que tem de passar.
                float thin = 9;
                for (int i = 0; i <= 128; i++)
                {
                    float r = Radius(h * i / 128f);
                    thin = Mathf.Min(thin, Cavity(h * i / 128f));
                    if (r > thin) need = Mathf.Max(need, Mathf.Sqrt(r * r - thin * thin));
                }
                if (need > 0) need += 0.0005f;
            }
            hx = Mathf.Max((box ? bx : most) + Wall, Least);
            depth = Mathf.Max((box ? bz : most) + Wall, Least);
            float far = Reach - depth;
            turns = need > far;
            open = turns ? far : Mathf.Min(far, Mathf.Max(0.125f, need));
            lift = Mathf.Max(h + 0.03f, least);
        }

        /// <summary>Raio da peça a uma altura da base, por fora dos 32 lados, com a folga.</summary>
        public float Radius(float y)
        {
            float u = h > 0 ? Mathf.Clamp01(y / h) : 0, r = step.size.x * S / 2;
            if (step.profile == TurnProfile.Esfera) return r * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(u * 2 - 1, 2))) * grow + Slack;
            float k = step.profile == TurnProfile.Cone ? Mathf.Lerp(1, step.tip, u) : step.profile == TurnProfile.Desenho ? step.RadiusAt(u) : 1;
            return r * k * grow + Slack;
        }

        /// <summary>Raio do molde: igual ao da peça, mas por cima nunca fecha, para o vidro poder entrar.</summary>
        public float Cavity(float y) => y > widest ? Mathf.Max(Radius(y), Neck) : Radius(y);

        /// <summary>Alturas onde o molde tem contornos.</summary>
        public List<float> Rows()
        {
            int n = step.profile switch { TurnProfile.Esfera => 24, TurnProfile.Desenho => step.straight ? 8 : 32, _ => 1 };
            var l = new List<float>();
            for (int i = 0; i <= n; i++) l.Add(step.profile == TurnProfile.Esfera ? h / 2 * (1 - Mathf.Cos(Mathf.PI * i / n)) : h * i / n);
            return l;
        }
    }

    /// <summary>
    /// Forno de vidro com cuba e molde (ver Conceitos/forno-3-cuba.jpg). A areia entra de um lado, é puxada para trás e
    /// sobe num elevador fechado até à cuba. O vidro cai num molde de duas metades, que têm a forma do passo Molde. Ocupa as
    /// duas células do forno do jogo: o tapete na célula x = 0, ao longo de Z, e o resto em x = -1.
    /// Aqui está inteiro, como na zona de testes (Factory.exe -tapete-real). O do jogo usa as mesmas partes: ver <see cref="Oven"/>.
    /// </summary>
    public sealed class RealFurnace
    {
        public enum Phase { Entra, Puxa, Fecha, Deita, Sopra, Arrefece, Larga, Abre, Sai }
        /// <summary>
        /// Só no jogo: quanto a boca é mais alta, para passar a caixa de areia, e quanto a cuba é mais baixa, para o forno caber
        /// debaixo do nível de cima. Quem molda as partes do jogo põe-nos e volta a tirá-los.
        /// </summary>
        internal static float Taller, Lower;
        const float Seat = Beam + 0.03f;
        /// <summary>A altura a que fica, no jogo, o que aqui está a esta altura. Só se encurtam os bocados lisos entre as cintas da cuba.</summary>
        static float Up(float y)
        {
            float k = Lower / 0.14f, q = y - Seat;
            return y - k * (0.07f * Mathf.InverseLerp(0.09f, 0.195f, q) + 0.07f * Mathf.InverseLerp(0.373f, 0.45f, q));
        }
        public static readonly string[] Says =
        {
            "A entrar a areia", "A areia vai para o elevador", "O molde fecha", "O vidro cai no molde", "O ar abre a peça por dentro",
            "O vidro arrefece", "O prato sai de baixo da peça", "As metades abrem e sobem", "A peça sai, ainda quente"
        };

        const float T = BeltPath.Top, S = PartItem.Scale;
        /// <summary>Prato por baixo do molde, e fundo do molde.</summary>
        const float Dish = 0.0085f, Floor = T + 0.0095f;
        /// <summary>Vigas que seguram a cuba, ponta por onde o vidro cai, e altura do braço do sopro.</summary>
        const float Beam = T + 1.335f, Tip = T + 0.745f, Blow = T + 0.72f;
        /// <summary>Barras que guiam as metades, e fusos que as levantam.</summary>
        const float Guide = 0.393f, Rail = 0.465f;
        /// <summary>Até onde o tabuleiro é puxado, e onde espera antes de entrar.</summary>
        const float Pulled = 0.86f;
        public const float Wait = -0.8f, Speed = 0.9f;
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        const string Mould = "RealMould", Clay = "RealClay", Steel = P.Steel, Metal = P.Metal, Bolt = P.Bolt, Dark = P.Dark, Grey = P.Grey, Yellow = P.Yellow, Rubber = P.Rubber, Black = "RealBlack";

        public readonly Transform t;
        public int Triangles => still + still1 + halves[0].triangles + halves[1].triangles;
        readonly int still;
        public MoldForm Form { get; private set; }
        public ToolStep Step { get; private set; }
        public PartShape Shape { get; private set; }

        /// <summary>Uma metade do molde: o carro sobe nos fusos e o bloco abre ao longo das barras.</summary>
        sealed class Half
        {
            public Transform root, block;
            public readonly List<Transform> stages = new List<Transform>();
            public float stage, from;
            public int triangles;
            public Hose[] hoses;
        }
        readonly Half[] halves = { new Half(), new Half() };
        readonly Link dish, fork, blow, stem;
        readonly Transform[] fingers = new Transform[2], screws = new Transform[4], rollers = new Transform[2], buckets = new Transform[5], strips = new Transform[9];
        readonly Transform stream, pool, poolBox;
        readonly Material mesh, glow;
        readonly Light lamp;
        readonly GameObject green, amber;
        /// <summary>Tabuleiro que está a entrar, e a peça que está a ser feita.</summary>
        public Transform Tray { get; private set; }
        public PartItem Piece { get; private set; }
        static GameObject pan;

        public Phase Now { get; private set; }
        public float U { get; private set; }
        /// <summary>Calor do vidro, de 1 (acabado de cair) a 0.</summary>
        public float Heat { get; private set; }
        /// <summary>Afastamento e altura de cada metade, e sítio da peça no tapete.</summary>
        public readonly float[] Open = new float[2], Rise = new float[2];
        public float At { get; private set; }
        public float Under { get; private set; }
        float scroll, clock, raised, lifting;

        /// <summary>
        /// Areia que cada tabuleiro traz, e a que está agora na cuba, na medida de volume das peças (1 = um cubo de 100 cm).
        /// A cuba enche à parte do molde: enquanto der para outra peça, o ciclo salta a entrada da areia.
        /// </summary>
        public float PerTray = 0.81f * 0.81f * 0.52f;
        public float Sand { get; private set; }
        /// <summary>Areia que a peça gasta: o volume dela. E quantas peças ainda dá a que está na cuba.</summary>
        public float Dose => Shape.volume;
        public int Left => Mathf.FloorToInt(Sand / Dose + 0.001f);
        Phase Next => Left > 0 ? Phase.Fecha : Phase.Entra;

        readonly float rises = Taller > 0 ? 0.42f : 0.3f;

        public RealFurnace(Transform parent)
        {
            t = new GameObject("Forno realista").transform;
            t.SetParent(parent, false);
            glow = RealControl.Glowing(new Color(5.2f, 1.75f, 0.28f), null);
            mesh = Mats.Copy("BeltMesh");

            var k = new Link("Estrutura", t);
            Frame(k);
            Belt(k);
            Crucible(k);
            Housing(k);
            Feed(k);
            Guard(k);
            Hydraulics(k);
            still += P.Finish(k);
            k.t.Find("Guard").GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var cab = new Link("Quadro", t);
            cab.t.localPosition = new Vector3(-0.95f, 1.36f, -0.3f);
            cab.t.localRotation = Quaternion.Euler(0, 180, 0);
            RealSaw.Cabinet(cab, default);
            still += P.Finish(cab);
            green = RealSaw.Lamp(cab.t, Pal.GlowGreen, new Vector3(-0.08f, -0.4f + 0.71f, 0.075f));
            amber = RealSaw.Lamp(cab.t, Pal.GlowWarm, new Vector3(-0.08f, -0.4f + 0.75f, 0.075f));

            for (int i = 0; i < 2; i++)
            {
                var r = new Link("Rolo " + i, t);
                r.t.localPosition = new Vector3(0, T - 0.047f, Sides[i] * 0.45f);
                r.On(Metal, default, Z, Y, X).Turn(28, (-0.4f, 0), (-0.4f, 0.016f), (-0.372f, 0.016f), (-0.372f, 0.042f), (0.372f, 0.042f), (0.372f, 0.016f), (0.4f, 0.016f), (0.4f, 0));
                still += P.Finish(r);
                rollers[i] = r.t;
            }
            for (int i = 0; i < 4; i++)
            {
                var r = new Link("Fuso " + i, t);
                r.t.localPosition = new Vector3(i < 2 ? Guide : -Guide, 0, i % 2 == 0 ? -Rail : Rail);
                r.On(Steel, default, X, Z, Y).Thread(T + 0.02f, Beam - 0.03f, 0.0125f, 0.02f);
                still += P.Finish(r);
                screws[i] = r.t;
            }
            Elevator();
            Gauge();

            dish = new Link("Prato", t);
            dish.On("RealGraphite", new Vector3(0, T + 0.0005f, 0), X, Z, Y).Plate(Mold.Rect(0.72f, 0.66f, 0.01f), 0, Dish - 0.0005f, 0.002f, 1);
            foreach (int s in Sides) dish.On(Steel, new Vector3(-0.36f, T + 0.0055f, s * 0.22f), Y, Z, -X).Plate(Mold.Rect(0.009f, 0.03f, 0.001f), -0.02f, 0.18f, 0.001f);
            still += P.Finish(dish);
            Fork(out fork);
            (blow, stem) = Blower();
            Curtain();

            stream = Lit("Vidro a cair", new Mold().Axes(default, X, Z, -Y).Turn(20, (0, 0.034f), (0.04f, 0.026f), (0.14f, 0.015f), (0.4f, 0.0095f), (0.8f, 0.0085f), (1, 0.012f), (1, 0)));
            pool = Lit("Vidro no molde", new Mold().Axes(default, X, Z, Y).Turn(32, (0, 1), (0.0001f, 0)));
            poolBox = Lit("Vidro no molde", new Mold().Axes(default, X, Z, Y).Plate(Mold.Rect(2, 2, 0), -0.001f, 0));
            Lit("Boca", new Mold().Axes(new Vector3(0, Tip - 0.001f, 0), X, Z, -Y).Turn(24, (0, 0.04f), (0.0005f, 0)));
            Lit("Visor", new Mold().Axes(new Vector3(0.394f, 2.1f, 0), Z, Y, X).Turn(32, (0, 0.046f), (0.0015f, 0.04f), (0.002f, 0)));
            lamp = new GameObject("Claridade").AddComponent<Light>();
            lamp.transform.SetParent(t, false);
            (lamp.type, lamp.range, lamp.color, lamp.shadows) = (LightType.Point, 1.5f, new Color(1, 0.48f, 0.16f), LightShadows.None);

            Sand = PerTray;
            Set(Bottle());
        }

        /// <summary>Peça que dá luz própria, da cor do vidro derretido.</summary>
        Transform Lit(string name, Mold m)
        {
            var g = m.Show(name, t, glow);
            g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            still1 += m.Triangles;
            return g.transform;
        }
        int still1;

        /// <summary>Garrafa pequena, como a da imagem.</summary>
        public static ToolStep Bottle() => new ToolStep
        {
            type = ToolType.Molde, profile = TurnProfile.Desenho, size = new Vector3(0.36f, 0.7f, 0.36f), hollow = true,
            radii = new[] { 0.94f, 1, 1, 1, 0.97f, 0.62f, 0.42f, 0.42f, 0.48f }
        };

        // ---------- Estrutura ----------

        static void Box(Link k, string mat, Vector3 from, Vector3 to, float bevel = 0.002f, float worn = 0.6f)
        {
            Vector3 c = (from + to) / 2, d = to - from;
            k.On(mat, new Vector3(c.x, from.y, c.z), X, Z, Y).Plate(Mold.Rect(d.x, d.z, bevel * 1.5f, 1), 0, d.y, bevel, worn);
        }

        static void Tube(Link k, string mat, Vector3 a, Vector3 b, float w = 0.06f) =>
            k.On(mat, a, Vector3.Cross(Mathf.Abs((b - a).normalized.y) > 0.8f ? Z : Y, (b - a).normalized), Mathf.Abs((b - a).normalized.y) > 0.8f ? Z : Y, (b - a).normalized).Plate(Mold.Rect(w, w, w * 0.13f, 3), 0, (b - a).magnitude, 0.0012f, 0.8f);

        static void Frame(Link k)
        {
            const float px = 0.45f, pz = Rail, back = -1.465f;
            foreach (int s in Sides)
            {
                foreach (float x in new[] { px, -px, back })
                {
                    float high = x == back ? 0.83f : Up(2.3f);
                    Tube(k, Dark, new Vector3(x, 0.01f, s * pz), new Vector3(x, high, s * pz));
                    k.On(Dark, new Vector3(x, 0, s * pz), X, Z, Y).Plate(Mold.Rect(0.069f, 0.069f, 0.004f), 0, 0.01f, 0.0015f, 1).Plate(Mold.Rect(0.05f, 0.05f, 0.004f), high, high + 0.004f, 0.001f);
                    k.On(Bolt, new Vector3(x - 0.05f * Mathf.Sign(x) , 0.0f, s * (pz - 0.06f)), X, Z, Y).Plate(Mold.Rect(0.06f, 0.06f, 0.004f), 0, 0.008f, 0.0015f).Bolt(0.02f, x * 3 + s);
                }
                // Vigas de baixo, do tapete e de cima, ao comprido da máquina.
                foreach (float y in new[] { 0.1f, 0.3f }) Tube(k, Dark, new Vector3(back + 0.03f, y, s * pz), new Vector3(px - 0.03f, y, s * pz), y < 0.2f ? 0.056f : 0.04f);
                Tube(k, Dark, new Vector3(-px + 0.03f, Beam, s * pz), new Vector3(px - 0.03f, Beam, s * pz));
                Tube(k, Dark, new Vector3(back + 0.03f, 0.8f, s * pz), new Vector3(-px - 0.03f, 0.8f, s * pz), 0.05f);
                // De onde saem as mangueiras das metades.
                Tube(k, Dark, new Vector3(-0.49f, 1.38f, s * 0.26f), new Vector3(-0.49f, 1.38f, s * 0.44f), 0.036f);
                foreach (float z in new[] { 0.3f, 0.35f }) k.On(P.Brass, new Vector3(-0.478f, 1.364f, s * z), X, Z, -Y).Plate(Mold.Hex(0.02f, 0), -0.002f, 0.01f, 0.001f, 1);
                // Escoras entre os postes e as vigas da cuba.
                foreach (int e in Sides)
                {
                    Vector3 o = new Vector3(e * px, Beam - 0.03f, s * pz), into = X * -e;
                    k.On(Dark, o + into * 0.03f, into, -Y, Z).Plate(Mold.Round(2, (0, 0, 0), (0.1f, 0, 0.004f), (0.1f, 0.02f, 0.004f), (0.02f, 0.1f, 0.004f), (0, 0.1f, 0.004f)), -0.005f, 0.005f, 0.001f, 1);
                }
                // Calha dos fusos: mancal em baixo e motor em cima.
                foreach (int e in Sides)
                {
                    Vector3 o = new Vector3(e * Guide, 0, s * pz);
                    k.On(Black, o + Y * (T + 0.003f), X, Z, Y).Plate(Mold.Rect(0.05f, 0.052f, 0.006f), 0, 0.022f, 0.002f, 1);
                    k.On(Black, o + Y * (Beam + 0.03f), X, Z, Y).Plate(Mold.Rect(0.052f, 0.058f, 0.006f), 0, 0.02f, 0.002f, 1).Turn(24, (0.02f, 0.025f), (0.13f, 0.025f), (0.134f, 0.021f), (0.134f, 0));
                    for (int i = 0; i < 5; i++) k.On(Black, o + Y * (Beam + 0.06f + i * 0.017f), X, Z, Y).Turn(24, (0, 0.025f), (0, 0.028f), (0.006f, 0.028f), (0.006f, 0.025f));
                }
            }
            foreach (float x in new[] { px, -px, back })
            {
                Tube(k, Dark, new Vector3(x, 0.1f, -pz + 0.03f), new Vector3(x, 0.1f, pz - 0.03f), 0.056f);
                if (x != back) Tube(k, Dark, new Vector3(x, Beam, -pz + 0.03f), new Vector3(x, Beam, pz - 0.03f));
                if (x != back) Tube(k, Dark, new Vector3(x, Up(2.25f), -pz + 0.03f), new Vector3(x, Up(2.25f), pz - 0.03f), 0.04f);
                else Tube(k, Dark, new Vector3(x, 0.8f, -pz + 0.03f), new Vector3(x, 0.8f, pz - 0.03f), 0.05f);
            }
            // Chapas amarelas aparafusadas aos cantos da frente, como na imagem.
            foreach (int s in Sides)
                foreach (var (low, high) in new[] { (0.02f, 0.17f), (0.26f, 0.49f), (1.24f, 1.4f) })
                {
                    float mid = (low + high) / 2, tall = high - low;
                    k.On(Yellow, new Vector3(0.48f, mid, s * 0.46f), Z, Y, X).Plate(Mold.Rect(0.076f, tall, 0.006f), 0, 0.006f, 0.0015f, 1);
                    k.On(Yellow, new Vector3(0.448f, mid, s * 0.495f), X, Y, Z * s).Plate(Mold.Rect(0.076f, tall, 0.006f), -0.002f, 0.003f, 0.001f, 1);
                    foreach (int e in Sides)
                    {
                        k.On(Bolt, new Vector3(0.486f, mid + e * (tall / 2 - 0.026f), s * 0.455f), Z, Y, X).Bolt(0.017f, mid * 9 + e);
                        k.On(Bolt, new Vector3(0.44f, mid + e * (tall / 2 - 0.026f), s * 0.4935f), X, Y, Z * s).Plate(Mold.Hex(0.017f, e), 0, 0.006f, 0.001f, 1);
                    }
                }
        }

        void Belt(Link k)
        {
            foreach (int s in Sides)
            {
                // Chapas de aço escovado de cada lado, com parafusos e uma junta.
                foreach (int e in Sides) k.On(Steel, new Vector3(s * 0.402f, T - 0.075f, e * 0.2485f), Z, Y, X * s).Plate(Mold.Rect(0.494f, 0.135f, 0.006f), -0.004f, 0.004f, 0.0012f, 1);
                for (int i = 0; i < 6; i++)
                    foreach (int e in Sides) k.On(Bolt, new Vector3(s * 0.406f, T - 0.075f + e * 0.045f, -0.43f + i * 0.172f), Z, Y, X * s).Bolt(0.014f, i + e);
                foreach (int e in Sides) k.On(Black, new Vector3(s * 0.4f, T - 0.047f, e * 0.45f), Z, Y, X * s).Turn(24, (-0.02f, 0.034f), (0.01f, 0.034f), (0.014f, 0.026f), (0.016f, 0.018f), (0.016f, 0));
            }
            Box(k, "RealBed", new Vector3(-0.385f, T - 0.022f, -0.41f), new Vector3(0.385f, T - 0.012f, 0.41f));
            foreach (float z in new[] { -0.28f, 0, 0.28f }) Box(k, Dark, new Vector3(-0.395f, T - 0.06f, z - 0.015f), new Vector3(0.395f, T - 0.022f, z + 0.015f));
            foreach (float z in new[] { -0.3f, 0.3f }) Box(k, Dark, new Vector3(-0.45f, 0.285f, z - 0.02f), new Vector3(0.45f, 0.318f, z + 0.02f));

            // Rede fechada à volta dos dois rolos.
            const float reach = 0.45f, r = 0.045f, y0 = T - 0.047f;
            float round = reach * 4 + Mathf.PI * 2 * r, along = 0;
            var rows = new List<Vector3[]>();
            var at = new List<float>();
            void Row(float z, float y)
            {
                var p = new[] { new Vector3(-0.37f, y, z), new Vector3(0.37f, y, z) };
                if (rows.Count > 0) along += (p[0] - rows[rows.Count - 1][0]).magnitude;
                rows.Add(p);
                at.Add(along);
            }
            for (int i = 0; i <= 10; i++) { float a = Mathf.PI * (0.5f - i / 10f); Row(reach + Mathf.Cos(a) * r, y0 + Mathf.Sin(a) * r); }
            for (int i = 0; i <= 10; i++) { float a = Mathf.PI * (1.5f - i / 10f); Row(-reach + Mathf.Cos(a) * r, y0 + Mathf.Sin(a) * r); }
            Row(reach, y0 + r);
            float full = along;
            var m = new Mold().Loft(rows.ToArray(), p => new Vector3(0, p.y - y0, Mathf.Abs(p.z) > reach ? p.z - Mathf.Sign(p.z) * reach : 0), true, (i, j) => new Vector2(j, -at[i] / full * 2));
            m.Show("Rede", t, mesh).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            still1 += m.Triangles;
        }

        // ---------- Cuba ----------

        static void Crucible(Link k)
        {
            const float low = Seat, r = 0.37f;
            float H(float y) => Up(low + y);
            Vector3 o = default;
            // Prato de ferro em cima das vigas, e a cuba de barro, um pouco torta.
            k.On(Black, o, X, Z, Y).Turn(64, (low, 0.12f), (low, 0.412f), (low + 0.004f, 0.416f), (low + 0.02f, 0.416f), (low + 0.024f, 0.412f), (low + 0.024f, 0.3f)).Bolts(16, 0.398f, low + 0.024f, 0.016f, 0.1f);
            k.On(Clay, o, -X, -Z, Y).Turn(72, (low + 0.02f, r - 0.006f), (H(0.1f), r + 0.001f), (H(0.2f), r - 0.002f), (H(0.32f), r + 0.002f), (H(0.43f), r - 0.001f), (H(0.52f), r - 0.004f), (H(0.535f), r - 0.016f), (H(0.537f), r - 0.05f));
            foreach (float y in new[] { 0.034f, H(0.235f) - low, H(0.452f) - low })
            {
                k.On(Black, o, X, Z, Y).Turn(72, (low + y, r), (low + y, r + 0.009f), (low + y + 0.002f, r + 0.011f), (low + y + 0.046f, r + 0.011f), (low + y + 0.048f, r + 0.009f), (low + y + 0.048f, r));
                // Fecho da cinta: dois esquadros e um parafuso que os aperta.
                float a = 0.95f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), w = Vector3.Cross(Y, d);
                foreach (int s in Sides) k.On(Black, d * (r + 0.024f) + w * (s * 0.02f) + Y * (low + y + 0.024f), d, Y, w).Plate(Mold.Rect(0.03f, 0.044f, 0.004f), -0.003f, 0.003f, 0.001f, 1);
                k.On(Bolt, d * (r + 0.028f) - w * 0.036f + Y * (low + y + 0.024f), d, Y, w).Thread(0, 0.072f, 0.005f).Nut(0.05f, 0.016f, 0.009f).Nut(0.006f, 0.016f, 0.008f);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 4;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), w = Vector3.Cross(Y, d);
                k.On(Black, d * (r + 0.009f) + Y * ((low + 0.033f + H(0.503f)) / 2), w, Y, d).Plate(Mold.Rect(0.042f, H(0.503f) - low - 0.033f, 0.004f), 0, 0.011f, 0.0015f, 1);
                foreach (float y in new[] { 0.058f, H(0.259f) - low, H(0.476f) - low }) foreach (int s in Sides) k.On(Bolt, d * (r + 0.02f) + w * (s * 0.011f) + Y * (low + y), w, Y, d).Bolt(0.011f, i + s);
            }
            // Aro de cima, de ferro queimado, e a tampa com a entrada da areia.
            k.On("RealIron", o, X, Z, Y).Turn(64, (H(0.53f), 0.3f), (H(0.53f), 0.352f), (H(0.575f), 0.356f), (H(0.58f), 0.364f), (H(0.588f), 0.364f), (H(0.592f), 0.358f), (H(0.592f), 0.335f), (H(0.575f), 0.33f), (H(0.57f), 0.12f), (H(0.6f), 0.1f), (H(0.6f), 0));

            // Visor redondo na frente.
            Vector3 port = new Vector3(0, Up(2.1f), 0);
            k.On("RealIron", port, Z, Y, X).Turn(40, (0.35f, 0.084f), (0.386f, 0.084f), (0.39f, 0.08f), (0.39f, 0.054f), (0.386f, 0.046f), (0.38f, 0.046f)).Bolts(8, 0.067f, 0.39f, 0.013f, 0.2f);
            k.On(P.Pane, port, Z, Y, X).Turn(32, (0.4005f, 0.05f), (0.402f, 0.046f), (0.402f, 0));
            k.On(Steel, port, Z, Y, X).Turn(32, (0.39f, 0.055f), (0.403f, 0.055f), (0.405f, 0.051f), (0.403f, 0.046f), (0.39f, 0.046f));

            // Bico: um cone comprido, para as metades do molde subirem dos lados dele.
            k.On(Clay, o, -X, -Z, Y).Turn(48, (Tip, 0.04f), (Tip, 0.05f), (Tip + 0.006f, 0.054f), (Tip + 0.2f, 0.07f), (Tip + 0.42f, 0.09f), (Tip + 0.51f, 0.101f), (Tip + 0.52f, 0.112f), (low - 0.02f, 0.235f), (low + 0.002f, 0.25f));
            foreach (float y in new[] { 0.045f, 0.4f })
            {
                float q = Mathf.Lerp(0.0555f, 0.09f, y / 0.42f);
                k.On(Black, o, X, Z, Y).Turn(40, (Tip + y, q), (Tip + y, q + 0.006f), (Tip + y + 0.024f, q + 0.008f), (Tip + y + 0.024f, q));
            }
            // Pés que prendem o prato às vigas.
            foreach (int a in Sides) foreach (int b in Sides)
            {
                Vector3 p = new Vector3(a * 0.3f, Beam - 0.03f, b * Rail);
                k.On(Bolt, p, X, Z, -Y).Bolt(0.024f, a + b);
                k.On(Steel, new Vector3(a * 0.3f, Beam + 0.03f, b * 0.45f), X, Z, Y).Turn(16, (0, 0.013f), (0.03f, 0.013f), (0.03f, 0));
            }
        }

        // ---------- Areia ----------

        const float Front = -0.52f, Rear = -1.43f;
        static float Roof => T + 0.335f + Taller;

        /// <summary>Caixa fechada para onde o tabuleiro é puxado.</summary>
        static void Housing(Link k)
        {
            const float w = 0.36f, low = T - 0.035f;
            Box(k, Metal, new Vector3(Rear, low, -w), new Vector3(Front, low + 0.012f, w));
            foreach (int s in Sides)
            {
                foreach (int e in Sides) k.On(Grey, new Vector3((Front + Rear) / 2 + e * 0.2285f, (low + Roof) / 2, s * w), X, Y, Z * s).Plate(Mold.Rect(0.452f, Roof - low, 0.006f), -0.004f, 0.004f, 0.0015f, 1);
                for (int i = 0; i < 6; i++) foreach (int e in Sides) k.On(Bolt, new Vector3(Mathf.Lerp(Rear + 0.03f, Front - 0.03f, i / 5f), (low + Roof) / 2 + e * 0.16f, s * (w + 0.004f)), X, Y, Z * s).Bolt(0.013f, i + e);
                k.On(Grey, new Vector3(Front, (low + Roof) / 2, s * 0.34f), Z, Y, X).Plate(Mold.Rect(0.046f, Roof - low, 0.004f), -0.004f, 0.006f, 0.0012f, 1);
            }
            k.On(Grey, new Vector3(Rear, (low + Roof) / 2, 0), Z, Y, -X).Plate(Mold.Rect(w * 2, Roof - low, 0.006f), -0.004f, 0.004f, 0.0015f, 1);
            Box(k, Grey, new Vector3(Rear, Roof - 0.004f, -w), new Vector3(Front + 0.006f, Roof + 0.006f, w), 0.002f, 1);
            k.On(Grey, new Vector3(Front, Roof - 0.03f, 0), Z, Y, X).Plate(Mold.Rect(0.64f, 0.06f, 0.004f), -0.004f, 0.006f, 0.0012f, 1);
            for (int i = 0; i < 7; i++) k.On(Bolt, new Vector3(Front + 0.006f, Roof - 0.018f, -0.27f + i * 0.09f), Z, Y, X).Bolt(0.011f, i);
            k.On(P.Sign, new Vector3(-0.86f, T + 0.18f, -w - 0.0046f), -X, Y, -Z).Label(default, 0.09f, 0.09f, 0, new Rect(0, 0.5f, 0.5f, 0.5f));
        }

        /// <summary>Caixa do elevador, parafuso sem-fim por cima, e o ventilador que alimenta os queimadores.</summary>
        static void Feed(Link k)
        {
            const float x0 = -1.45f, x1 = -1.25f, w = 0.15f, a = 1.36f, b = 1.7f;
            float high = Up(2.46f), mid = (x0 + x1) / 2;
            foreach (float x in new[] { x0, x1 }) k.On(Galva, new Vector3(x, (Roof + high) / 2, 0), Z, Y, X * (x == x0 ? -1 : 1)).Plate(Mold.Rect(w * 2, high - Roof, 0.004f), -0.003f, 0.001f, 0.001f, 1);
            k.On(Galva, new Vector3(mid, (Roof + high) / 2, w), X, Y, Z).Plate(Mold.Rect(x1 - x0, high - Roof, 0.004f), -0.003f, 0.001f, 0.001f, 1);
            // A frente tem uma janela por onde se veem os baldes a subir.
            foreach (var (c, d) in new[] { (Roof, a), (b, high) }) k.On(Galva, new Vector3(mid, (c + d) / 2, -w), X, Y, -Z).Plate(Mold.Rect(x1 - x0, d - c, 0.004f), -0.003f, 0.001f, 0.001f, 1);
            foreach (int s in Sides) k.On(Galva, new Vector3(mid + s * 0.0825f, (a + b) / 2, -w), X, Y, -Z).Plate(Mold.Rect(0.035f, b - a, 0.001f), -0.003f, 0.001f);
            k.On(P.Pane, new Vector3(mid, (a + b) / 2, -w), X, Y, -Z).Plate(Mold.Rect(0.135f, b - a, 0), -0.002f, 0);
            foreach (int s in Sides)
            {
                k.On(Dark, new Vector3(mid + s * 0.073f, (a + b) / 2, -w), X, Y, -Z).Plate(Mold.Rect(0.016f, b - a + 0.03f, 0.003f), 0.001f, 0.007f, 0.001f, 1);
                k.On(Dark, new Vector3(mid, s > 0 ? b + 0.007f : a - 0.007f, -w), X, Y, -Z).Plate(Mold.Rect(0.13f, 0.016f, 0.003f), 0.001f, 0.007f, 0.001f, 1);
                for (int i = 0; i < 4; i++) k.On(Bolt, new Vector3(mid + s * 0.073f, Mathf.Lerp(a, b, (i + 0.5f) / 4), -w - 0.007f), X, Y, -Z).Bolt(0.008f, i);
            }
            foreach (float y in new[] { 1.1f, Up(1.95f), high - 0.012f })
                foreach (int s in Sides)
                {
                    k.On(Galva, new Vector3(mid, y, s * (w + 0.008f)), X, Y, Z * s).Plate(Mold.Rect(x1 - x0 + 0.028f, 0.03f, 0.002f), -0.009f, 0.004f, 0.001f, 1);
                    for (int i = -1; i <= 1; i++) k.On(Bolt, new Vector3(mid + i * 0.075f, y, s * (w + 0.012f)), X, Y, Z * s).Bolt(0.011f, i + y);
                }
            // Cabeça do elevador, com o motor.
            Box(k, Galva, new Vector3(x0 - 0.01f, high, -w - 0.01f), new Vector3(x1 + 0.01f, high + 0.16f, w + 0.01f), 0.004f, 1);
            k.On(Black, new Vector3(mid, high + 0.09f, w + 0.01f), X, Y, Z).Plate(Mold.Rect(0.11f, 0.11f, 0.01f), 0, 0.05f, 0.003f, 1).Turn(28, (0.05f, 0.048f), (0.19f, 0.048f), (0.196f, 0.04f), (0.196f, 0));
            for (int i = 0; i < 7; i++) k.On(Black, new Vector3(mid, high + 0.09f, w + 0.072f + i * 0.017f), X, Y, Z).Turn(28, (0, 0.048f), (0, 0.055f), (0.006f, 0.055f), (0.006f, 0.048f));

            // Tubo do sem-fim, e a descida para a cuba.
            float y0 = high + 0.075f;
            P.Along(k, Steel, new Vector3(x1 + 0.01f, y0, 0), X).Turn(36, (0, 0.055f), (1.4f, 0.055f), (1.404f, 0.05f), (1.404f, 0));
            foreach (float x in new[] { x1 + 0.03f, -0.62f, 0.055f }) P.Flange(k, new Vector3(x, y0, 0), X, 0.055f, 8);
            P.Along(k, Steel, new Vector3(0, y0, 0), -Y).Turn(32, (0.03f, 0.048f), (0.155f, 0.048f));
            P.Flange(k, new Vector3(0, y0 - 0.085f, 0), Y, 0.048f, 8);
            k.On(Black, new Vector3(0.164f, y0, 0), Z, Y, X).Plate(Mold.Rect(0.1f, 0.1f, 0.01f), 0, 0.05f, 0.003f, 1).Turn(28, (0.05f, 0.045f), (0.2f, 0.045f), (0.206f, 0.038f), (0.206f, 0));
            for (int i = 0; i < 7; i++) k.On(Black, new Vector3(0.236f + i * 0.017f, y0, 0), Z, Y, X).Turn(28, (0, 0.045f), (0, 0.052f), (0.006f, 0.052f), (0.006f, 0.045f));
            // Apoio do tubo no pórtico de trás.
            foreach (int s in Sides) Tube(k, Dark, new Vector3(-0.45f, Up(2.27f), s * 0.09f), new Vector3(-0.45f, y0 - 0.02f, s * 0.09f), 0.03f);
            P.Along(k, Galva, new Vector3(-0.45f, y0, 0), X).Turn(32, (-0.018f, 0.055f), (-0.018f, 0.061f), (0.018f, 0.061f), (0.018f, 0.055f));
            k.On(Galva, new Vector3(-0.45f, y0 - 0.02f, 0), X, Z, Y).Plate(Mold.Rect(0.034f, 0.22f, 0.003f), -0.004f, 0.004f, 0.001f, 1);

            // Ventilador e o tubo de ar até à cuba.
            Vector3 fan = new Vector3(-0.72f, Roof + 0.006f, 0.13f), mouth = fan + Y * P.Axle + Z * P.Mouth;
            P.Pump(k, fan, -X);
            k.On(Steel, default, X, Y, Z).Pipe(0.036f, 0.08f, mouth, new Vector3(mouth.x, mouth.y, 0.36f), new Vector3(mouth.x, Up(2.12f), 0.36f), new Vector3(mouth.x, Up(2.12f), 0.2f), new Vector3(-0.28f, Up(2.12f), 0.2f));
            foreach (float y in new[] { 1.15f, 1.75f }) P.Flange(k, new Vector3(mouth.x, y, 0.36f), Y, 0.036f, 8);
            P.Flange(k, new Vector3(-0.5f, Up(2.12f), 0.2f), X, 0.036f, 8);
            P.BallValve(k, new Vector3(mouth.x, 1.45f, 0.36f), Y, Z, Y, 0.036f);
            // Tubo do gás, mais fino, com válvula automática.
            k.On("RealBrass", default, X, Y, Z).Pipe(0.014f, 0.04f, new Vector3(-0.6f, 0.83f, -0.4f), new Vector3(-0.6f, Up(2), -0.4f), new Vector3(-0.6f, Up(2), -0.2f), new Vector3(-0.3f, Up(2), -0.2f));
            P.Actuated(k, new Vector3(-0.6f, 1.55f, -0.4f), Y, -Z, 0.014f);
            foreach (float y in new[] { 1.1f, Up(1.85f) }) P.Flange(k, new Vector3(-0.6f, y, -0.4f), Y, 0.014f);
            // Poste do quadro, e cabos que descem dele.
            foreach (float x in new[] { -1.03f, -0.87f }) Tube(k, Dark, new Vector3(x, 0.82f, -0.28f), new Vector3(x, 1.5f, -0.28f), 0.03f);
            foreach (float x in new[] { -0.96f, -1.02f, -0.9f }) k.On("RealHose", default, X, Y, Z).Pipe(0.008f, 0.03f, new Vector3(x, 1.17f, -0.37f), new Vector3(x, 0.92f, -0.37f), new Vector3(x, 0.86f, -0.33f), new Vector3(x, 0.78f, -0.33f));
        }
        const string Galva = P.Galva;

        /// <summary>Grade de vidro à frente, com rebordos de aço e cantos amarelos.</summary>
        static void Guard(Link k)
        {
            const float low = 0.5f, high = 1.21f, x = 0.4885f, end = 0.47f;
            Box(k, "RealGuard", new Vector3(x - 0.0035f, low, -end), new Vector3(x - 0.0005f, high, end), 0, 0);
            foreach (float y in new[] { low, high }) P.Along(k, Steel, new Vector3(x - 0.002f, y, -end), Z).Turn(16, (0, 0), (0, 0.0085f), (end * 2, 0.0085f), (end * 2, 0));
            foreach (float z in new[] { -end, -0.19f, end }) P.Along(k, Steel, new Vector3(x - 0.002f, low, z), Y).Turn(16, (0, 0.0085f), (high - low, 0.0085f));
            foreach (float z in new[] { -end, -0.19f, end })
                foreach (float y in new[] { low, high })
                {
                    float into = y == low ? 1 : -1, w = z == -0.19f ? 0 : -Mathf.Sign(z) * 0.014f;
                    k.On(Yellow, new Vector3(x + 0.003f, y + into * 0.02f, z + w), Z, Y, X).Plate(Mold.Rect(0.05f, 0.062f, 0.006f), 0, 0.005f, 0.0012f, 1);
                    foreach (int s in Sides) k.On(Bolt, new Vector3(x + 0.0075f, y + into * 0.02f + s * 0.018f, z + w), Z, Y, X).Turn(12, (0, 0.006f), (0.002f, 0.0055f), (0.003f, 0.003f), (0.003f, 0));
                }
        }

        /// <summary>Depósito do óleo, bomba e tubos por baixo do tapete.</summary>
        static void Hydraulics(Link k)
        {
            Box(k, Dark, new Vector3(-0.36f, 0.128f, -0.43f), new Vector3(0.37f, 0.136f, 0.43f));
            Box(k, Black, new Vector3(-0.1f, 0.136f, -0.02f), new Vector3(0.36f, 0.262f, 0.4f), 0.004f, 1);
            Box(k, Black, new Vector3(-0.11f, 0.262f, -0.03f), new Vector3(0.37f, 0.27f, 0.41f), 0.002f, 1);
            for (int i = 0; i < 5; i++) k.On(Bolt, new Vector3(0.355f, 0.27f, 0.01f + i * 0.09f), X, Z, Y).Bolt(0.012f, i);
            k.On(Steel, new Vector3(0.36f, 0.2f, 0.3f), Z, Y, X).Turn(20, (0, 0.022f), (0.006f, 0.022f), (0.008f, 0.015f), (0.005f, 0.014f), (0.005f, 0));
            k.On(P.Sign, new Vector3(0.3606f, 0.2f, 0.12f), -Z, Y, X).Label(default, 0.1f, 0.05f, 0, new Rect(0.5f, 0, 0.5f, 0.5f));
            // Acumulador de aço ao alto, e os tubos que o ligam.
            Vector3 c = new Vector3(0.27f, 0, -0.14f);
            k.On(Steel, c, X, Z, Y).Turn(32, (0.136f, 0.05f), (0.146f, 0.05f), (0.148f, 0.042f), (0.262f, 0.042f), (0.272f, 0.036f), (0.278f, 0.02f), (0.282f, 0));
            k.On(Steel, default, X, Y, Z).Pipe(0.013f, 0.03f, new Vector3(0.27f, 0.2f, -0.17f), new Vector3(0.27f, 0.2f, -0.29f), new Vector3(0.1f, 0.2f, -0.29f), new Vector3(0.1f, 0.2f, -0.1f), new Vector3(0.1f, 0.2f, 0))
                .Pipe(0.009f, 0.025f, new Vector3(0.3f, 0.18f, -0.18f), new Vector3(0.36f, 0.18f, -0.25f), new Vector3(0.36f, 0.25f, -0.4f), new Vector3(0.41f, 0.3f, -0.43f));
            P.Flange(k, new Vector3(0.19f, 0.2f, -0.29f), X, 0.013f);
            foreach (float z in new[] { -0.34f, -0.38f }) k.On("RealHose", default, X, Y, Z).Pipe(0.009f, 0.04f, new Vector3(0.16f, 0.14f, z), new Vector3(0.16f, 0.24f, z), new Vector3(-0.42f, 0.24f, z), new Vector3(-0.5f, 0.4f, z));
        }

        void Elevator()
        {
            for (int i = 0; i < buckets.Length; i++)
            {
                var b = new Link("Balde " + i, t);
                b.On(Metal, default, X, Z, Y).Cast((0, 0.012f, Mold.Rect(0.09f, 0.05f, 0.012f)), (0.05f, 0, Mold.Rect(0.11f, 0.09f, 0.01f)), (0.052f, 0, Mold.Rect(0.104f, 0.084f, 0.01f)));
                b.On("RealSand", default, X, Z, Y).Cast((0.05f, 0, Mold.Rect(0.1f, 0.08f, 0.01f)), (0.064f, 0, Mold.Rect(0.06f, 0.045f, 0.01f)), (0.068f, 0, Mold.Rect(0.02f, 0.016f, 0.004f)));
                b.On(Dark, new Vector3(0, 0.03f, 0.055f), X, Y, Z).Plate(Mold.Rect(0.05f, 0.124f, 0.003f), 0, 0.004f);
                still1 += P.Finish(b);
                buckets[i] = b.t;
            }
        }

        // ---------- Indicador da areia ----------

        /// <summary>Mostrador ao lado da cuba: uma janela com a areia que resta, e o número de peças para que ainda dá.</summary>
        Transform column;
        readonly List<GameObject> bars = new List<GameObject>();
        readonly Material[] digits = new Material[3];
        float shown = -1;
        int told = -1;
        /// <summary>Areia que enche o mostrador: a de uma caixa, mais a que pode sobrar da anterior.</summary>
        public float Fills => PerTray + Dose;
        /// <summary>O que o mostrador marca, de 0 a 1. Sobe e desce devagar, como a areia.</summary>
        public float Level => Mathf.Clamp01(shown / Fills);
        const float Window = 0.215f, Sill = 1.952f;

        static readonly (float u, float v, bool flat)[] strokes = { (0.5f, 1f, true), (1f, 0.75f, false), (1f, 0.25f, false), (0.5f, 0f, true), (0f, 0.25f, false), (0f, 0.75f, false), (0.5f, 0.5f, true) };
        /// <summary>Um traço de um algarismo: a, b, c, d, e, f, g, como nos mostradores de sete traços.</summary>
        static Mold Bar(Mold m, int place, int i)
        {
            const float w = 0.034f, h = 0.074f, d = 0.0085f;
            var (u, v, flat) = strokes[i];
            return m.Axes(new Vector3(0.4718f, 1.857f, 0.306f + place * 0.052f) + Z * (u * w) + Y * (v * h), Z, Y, X).Plate(flat ? Mold.Rect(w - d, d, 0.001f) : Mold.Rect(d, h / 2 - d, 0.001f), 0, 0.0012f);
        }

        void Gauge()
        {
            const float x = 0.45f, z = 0.35f, low = 1.817f, high = 2.228f;
            var k = new Link("Mostrador", t);
            k.On(Dark, new Vector3(x, (low + high) / 2, z), Z, Y, X).Plate(Mold.Rect(0.146f, high - low, 0.01f, 3), -0.022f, 0.02f, 0.003f, 1);
            k.On(Black, new Vector3(x, (low + high) / 2, z), Z, Y, X).Plate(Mold.Rect(0.132f, high - low - 0.014f, 0.006f), 0.019f, 0.0215f, 0.0008f);
            foreach (int a in Sides) foreach (int b in Sides) k.On(Bolt, new Vector3(x + 0.0215f, (low + high) / 2 + a * ((high - low) / 2 - 0.013f), z + b * 0.059f), Z, Y, X).Bolt(0.008f, a + b);
            // Janela com moldura de aço, e os traços de um quarto em um quarto.
            const float wide = 0.086f, at = z - 0.014f;
            foreach (int s in Sides) k.On(Steel, new Vector3(x + 0.0215f, Sill + Window / 2, at + s * (wide / 2 + 0.003f)), Z, Y, X).Plate(Mold.Rect(0.006f, Window + 0.012f, 0.001f), 0, 0.011f, 0.001f, 1);
            foreach (int s in Sides) k.On(Steel, new Vector3(x + 0.0215f, Sill + Window / 2 + s * (Window / 2 + 0.003f), at), Z, Y, X).Plate(Mold.Rect(wide, 0.006f, 0.001f), 0, 0.011f, 0.001f, 1);
            k.On(P.Pane, new Vector3(x + 0.0215f, Sill + Window / 2, at), Z, Y, X).Plate(Mold.Rect(wide, Window, 0), 0.009f, 0.01f);
            for (int i = 0; i <= 8; i++) k.On(Steel, new Vector3(x + 0.0215f, Sill + Window * i / 8, at + wide / 2 + 0.008f + (i % 2 == 0 ? 0.0075f : 0.0045f)), Z, Y, X).Plate(Mold.Rect(i % 2 == 0 ? 0.015f : 0.009f, 0.0028f, 0), 0, 0.0008f);
            Write(k, "AREIA", new Vector3(x + 0.0215f, high - 0.031f, z), 0.023f);
            Write(k, "PECAS", new Vector3(x + 0.0215f, 1.834f, z), 0.0125f);
            still1 += P.Finish(k);

            var c = new Link("Areia do mostrador", t);
            c.t.localPosition = new Vector3(x + 0.0215f, Sill, at);
            c.On("RealSand", default, X, Z, Y).Plate(new[] { new Vector2(0, -wide / 2), new Vector2(0.008f, -wide / 2), new Vector2(0.008f, wide / 2), new Vector2(0, wide / 2) }, 0, Window);
            still1 += P.Finish(c);
            column = c.t;

            // Dois algarismos de luz, verdes com areia que chegue, amarelos na última peça e vermelhos sem areia.
            digits[0] = RealControl.Glowing(new Color(3.2f, 0.12f, 0.06f), null);
            digits[1] = RealControl.Glowing(new Color(3.1f, 1.45f, 0.1f), null);
            digits[2] = RealControl.Glowing(new Color(0.25f, 2.7f, 0.55f), null);
            for (int n = 0; n < 2; n++)
            {
                for (int i = 0; i < 7; i++)
                {
                    var bar = Bar(new Mold(), n, i).Show("Traço", t, digits[2]);
                    bar.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    bars.Add(bar);
                }
            }
        }

        /// <summary>Letras feitas de traços direitos, ao centro de um ponto, viradas para a frente.</summary>
        static void Write(Link k, string word, Vector3 at, float tall)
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
                        k.On(Steel, at + Z * m.x + Y * m.y, along, Vector3.Cross(X, along), X).Plate(Mold.Rect((p[j + 1] - p[j]).magnitude + tall * 0.12f, tall * 0.12f, 0), 0, 0.0008f);
                    }
                }
            }
        }

        static readonly int[] lit = { 0b0111111, 0b0000110, 0b1011011, 0b1001111, 0b1100110, 0b1101101, 0b1111101, 0b0000111, 0b1111111, 0b1101111 };

        /// <summary>O número que se lê nos traços acesos, para os ensaios.</summary>
        internal int Reads()
        {
            int Digit(int from) { int m = 0; for (int i = 0; i < 7; i++) if (bars[from + i].activeSelf) m |= 1 << i; return m == 0 ? 0 : System.Array.IndexOf(lit, m); }
            return Digit(0) * 10 + Digit(7);
        }

        void Read(float dt)
        {
            shown = shown < 0 ? Sand : Mathf.MoveTowards(shown, Sand, dt * Mathf.Max(PerTray / 5, Mathf.Abs(Sand - shown) * 1.5f));
            column.gameObject.SetActive(Level > 0.004f);
            column.localScale = new Vector3(1, Mathf.Max(Level, 0.004f), 1);
            int n = Mathf.Min(Left, 99);
            if (n == told) return;
            told = n;
            for (int i = 0; i < 14; i++)
            {
                int digit = i < 7 ? n / 10 : n % 10;
                bars[i].SetActive((i >= 7 || n >= 10) && (lit[digit] >> i % 7 & 1) != 0);
                bars[i].GetComponent<MeshRenderer>().sharedMaterial = digits[Mathf.Min(n, 2)];
            }
        }

        // ---------- Tabuleiro, garfo, cortina e sopro ----------

        /// <summary>Tabuleiro de aço com um monte de areia. A base fica em y = 0.</summary>
        public Transform NewTray()
        {
            if (!pan)
            {
                var k = new Link("Tabuleiro", null);
                const float hx = 0.28f, hz = 0.225f, h = 0.115f;
                Vector2[] R(float o) => Mold.Rect((hx + o) * 2, (hz + o) * 2, 0.04f, 5);
                // Por fora, rebordo dobrado, e por dentro até à areia.
                var rings = new (float y, float o)[] { (0, -0.035f), (0.004f, -0.031f), (h - 0.004f, -0.004f), (h, 0), (h + 0.004f, 0), (h + 0.004f, -0.012f), (h - 0.02f, -0.018f) };
                var rows = new Vector3[rings.Length][];
                for (int i = 0; i < rings.Length; i++)
                {
                    var o = R(rings[i].o);
                    rows[i] = new Vector3[o.Length + 1];
                    for (int j = 0; j <= o.Length; j++) rows[i][j] = new Vector3(o[j % o.Length].x, rings[i].y, o[j % o.Length].y);
                }
                for (int i = 0; i + 1 < rows.Length; i++)
                {
                    int n = i;
                    k.On(Metal, default, X, Y, Z).Loft(new[] { rows[i], rows[i + 1] }, p => n < 3 ? new Vector3(p.x, 0, p.z) : n == 3 ? Y * 9 + p : new Vector3(-p.x, 0.5f, -p.z));
                }
                k.On(Metal, default, X, Z, Y).Plate(R(-0.035f), 0, 0.002f);
                const int a = 26, b = 22;
                var sand = new Vector3[a][];
                for (int i = 0; i < a; i++)
                {
                    sand[i] = new Vector3[b];
                    for (int j = 0; j < b; j++)
                    {
                        float u = i / (a - 1f) * 2 - 1, v = j / (b - 1f) * 2 - 1, d = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                        float bump = (Mathf.PerlinNoise(u * 4 + 9, v * 4 + 3) - 0.5f) * 0.02f + (Mathf.PerlinNoise(u * 11 + 5, v * 11 + 7) - 0.5f) * 0.006f;
                        sand[i][j] = new Vector3(u * (hx - 0.016f), h - 0.016f + (1 - d * d) * (0.042f + bump) , v * (hz - 0.016f));
                    }
                }
                k.On("RealSand", default, X, Y, Z).Loft(sand, _ => Y);
                foreach (int s in Sides)
                    k.On(Bolt, default, X, Y, Z).Pipe(0.0055f, 0.018f, new Vector3(-0.07f, h - 0.035f, s * (hz - 0.014f)), new Vector3(-0.07f, h - 0.035f, s * (hz + 0.018f)), new Vector3(0.07f, h - 0.035f, s * (hz + 0.018f)), new Vector3(0.07f, h - 0.035f, s * (hz - 0.014f)));
                P.Finish(k);
                pan = k.t.gameObject;
                pan.SetActive(false);
            }
            var copy = Object.Instantiate(pan, t);
            copy.name = "Tabuleiro";
            copy.SetActive(true);
            return copy.transform;
        }

        static float Over => T + 0.2f + (Taller > 0 ? 0.185f : 0);

        /// <summary>Dois braços que passam por cima do tabuleiro, com um gancho que desce à frente dele.</summary>
        void Fork(out Link k)
        {
            k = new Link("Garfo", t);
            for (int i = 0; i < 2; i++)
            {
                float z = Sides[i] * 0.2f;
                Box(k, Steel, new Vector3(-0.58f, Over, z - 0.013f), new Vector3(0.305f, Over + 0.022f, z + 0.013f), 0.0015f, 1);
                k.On(Yellow, new Vector3(0.28f, Over + 0.011f, z), X, Y, Z).Plate(Mold.Rect(0.044f, 0.034f, 0.006f), -0.019f, 0.019f, 0.0015f, 1);
                var f = new Link("Gancho " + i, k.t);
                f.t.localPosition = new Vector3(0.298f, Over + 0.011f, z);
                f.On(Steel, default, X, Y, Z).Plate(Mold.Round(3, (-0.009f, -0.155f, 0.006f), (0.005f, -0.155f, 0.004f), (0.009f, 0.01f, 0.006f), (-0.009f, 0.01f, 0.006f)), -0.01f, 0.01f, 0.0015f, 1);
                f.On(Rubber, new Vector3(-0.009f, -0.12f, 0), Z, Y, -X).Plate(Mold.Rect(0.018f, 0.06f, 0.003f), 0, 0.004f, 0.001f);
                still1 += P.Finish(f);
                fingers[i] = f.t;
            }
            Box(k, Steel, new Vector3(-0.58f, Over + 0.002f, -0.2f), new Vector3(-0.55f, Over + 0.02f, 0.2f), 0.0015f, 1);
            still1 += P.Finish(k);
        }

        (Link, Link) Blower()
        {
            var fixedTo = new Link("Guia do sopro", t);
            foreach (int s in Sides) Tube(fixedTo, Dark, new Vector3(-0.45f, Blow, s * 0.06f), new Vector3(-0.45f, Blow, s * 0.435f), 0.04f);
            foreach (int s in Sides) fixedTo.On(Black, new Vector3(-0.53f, Blow, s * 0.042f), X, Y, Z).Plate(Mold.Rect(0.12f, 0.05f, 0.005f), -0.012f, 0.012f, 0.002f, 1);
            foreach (int s in Sides) fixedTo.On(Black, new Vector3(-0.53f, Blow + s * 0.029f, 0), X, Z, Y).Plate(Mold.Rect(0.12f, 0.108f, 0.005f), -0.006f, 0.006f, 0.002f, 1);
            still1 += P.Finish(fixedTo);
            var k = new Link("Braço do sopro", t);
            Box(k, Steel, new Vector3(-0.62f, Blow - 0.016f, -0.022f), new Vector3(-0.04f, Blow + 0.016f, 0.022f), 0.002f, 1);
            k.On(Black, new Vector3(0, Blow, 0), X, Z, Y).Turn(32, (-0.019f, 0), (-0.019f, 0.042f), (-0.016f, 0.045f), (0.016f, 0.045f), (0.019f, 0.042f), (0.019f, 0)).Bolts(6, 0.033f, 0.019f, 0.009f);
            still1 += P.Finish(k);
            // Haste que desce até ao molde: cresce para baixo.
            var h = new Link("Haste", k.t);
            h.t.localPosition = new Vector3(0, Blow - 0.018f, 0);
            h.On(Steel, default, X, Z, -Y).Turn(24, (0, 0.016f), (1, 0.016f));
            still1 += P.Finish(h);
            var e = new Link("Bocal", k.t);
            e.On(Metal, default, X, Z, Y).Turn(36, (0, 0.012f), (0, 0.05f), (0.006f, 0.056f), (0.016f, 0.056f), (0.026f, 0.03f), (0.034f, 0.022f), (0.034f, 0));
            still1 += P.Finish(e);
            nozzle = e.t;
            return (k, h);
        }
        Transform nozzle;

        void Curtain()
        {
            for (int i = 0; i < strips.Length; i++)
            {
                var k = new Link("Tira " + i, t);
                k.t.localPosition = new Vector3(Front + (i % 2) * 0.004f - 0.012f, Roof - 0.045f, (i - 4) * 0.0715f);
                k.On(Rubber, new Vector3(0, -0.14f - Taller / 2, 0), Z, Y, X).Plate(Mold.Rect(0.074f, 0.282f + Taller, 0.004f), -0.0018f, 0.0018f, 0.0006f);
                still1 += P.Finish(k);
                strips[i] = k.t;
            }
        }

        // ---------- Molde ----------

        /// <summary>Troca o molde. As metades voltam a ser feitas com a forma nova, e o ciclo recomeça; se a areia não chegar, pede outro tabuleiro.</summary>
        public void Set(ToolStep step)
        {
            Step = step.Clone();
            Form = new MoldForm(Step, rises);
            Shape = Processor.Apply(PartShape.Raw(RawKind.Sand), Step).main;
            for (int i = 0; i < 2; i++) Make(halves[i], Sides[i]);
            Piece?.Destroy();
            Piece = null;
            Again();
        }

        void Make(Half half, int s)
        {
            if (half.root) { half.root.gameObject.SetActive(false); Kit.DestroyTree(half.root.gameObject); }
            half.stages.Clear();
            var f = Form;
            half.root = new GameObject(s < 0 ? "Metade da entrada" : "Metade da saída").transform;
            half.root.SetParent(t, false);
            half.triangles = 0;

            float mid = Floor + f.top / 2;
            float[] bars = f.top < 0.26f ? new[] { mid } : new[] { Floor + f.top * 0.24f, Floor + f.top * 0.76f };
            float lug = Mathf.Clamp(f.depth * 0.5f - 0.025f, 0.035f, 0.2f);

            // Carro: um bloco em cada fuso, com as barras por onde a metade corre.
            var car = new Link("Carro", half.root);
            foreach (int e in Sides)
            {
                float low = bars[0] - 0.036f, high = bars[bars.Length - 1] + 0.036f;
                car.On(Black, new Vector3(e * 0.3915f, low, s * Rail), X, Z, Y).Plate(Mold.Rect(0.053f, 0.056f, 0.006f), 0, high - low, 0.002f, 1);
                foreach (float y in new[] { low - 0.008f, high }) car.On(P.Brass, new Vector3(e * Guide, y, s * Rail), X, Z, Y).Turn(24, (0, 0.013f), (0, 0.021f), (0.008f, 0.021f), (0.008f, 0.013f));
                foreach (float y in bars)
                {
                    P.Along(car, Steel, new Vector3(e * Guide, y, s * 0.437f), Z * -s).Turn(24, (0, 0.013f), (0.437f - Mathf.Max(lug - 0.012f, 0.012f), 0.013f), (0.44f - Mathf.Max(lug - 0.012f, 0.012f), 0.01f), (0.44f - Mathf.Max(lug - 0.012f, 0.012f), 0));
                    P.Along(car, Metal, new Vector3(e * Guide, y, s * 0.437f), Z * -s).Turn(24, (0, 0.023f), (0.006f, 0.023f), (0.008f, 0.02f), (0.008f, 0.013f));
                }
            }
            // Cilindro do meio, em anéis que se recolhem, quando há sítio para ele.
            float closed = 0.437f - f.depth - 0.022f, opened = closed - f.open;
            int n = opened > 0.03f ? Mathf.CeilToInt(closed / opened - 0.02f) : 99;
            bool ram = n <= 5;
            if (ram)
            {
                n = Mathf.Max(n, 2);
                car.On(Black, new Vector3(0, mid, s * Rail), X, Y, Z).Plate(Mold.Rect(0.735f, 0.07f, 0.006f), -0.026f, 0.026f, 0.003f, 1);
                P.Along(car, Black, new Vector3(0, mid, s * 0.44f), Z * -s).Turn(36, (0, 0.066f), (0.01f, 0.066f), (0.012f, 0.063f), (0.012f, 0.05f)).Bolts(6, 0.057f, 0.011f, 0.011f);
                half.stage = opened;
                half.from = 0.437f;
                for (int i = 0; i < n; i++)
                {
                    float r = 0.047f - i * 0.0065f;
                    var g = new Link("Anel", half.root);
                    P.Along(g, Steel, new Vector3(0, mid, 0), Z * -s).Turn(36, (0, r), (opened - 0.004f, r), (opened - 0.002f, r - 0.0015f), (opened, r - 0.003f), (opened, r - 0.008f));
                    half.triangles += P.Finish(g);
                    half.stages.Add(g.t);
                }
            }
            half.triangles += P.Finish(car);

            var k = new Link("Bloco", half.root);
            half.block = k.t;
            k.t.localPosition = Vector3.zero;
            Block(k, s, f);
            foreach (int e in Sides)
                foreach (float y in bars)
                {
                    // Orelhas que correm nas barras.
                    k.On(Black, new Vector3(0, y, s * (lug + 0.025f)), X * e, Y, Z).Plate(Mold.Round(3, (f.hx - 0.004f, -0.034f, 0.003f), (Guide - 0.012f, -0.026f, 0.004f), (Guide - 0.012f, 0.026f, 0.004f), (f.hx - 0.004f, 0.034f, 0.003f)), -0.016f, 0.016f, 0.002f, 1);
                    k.On(Black, new Vector3(e * Guide, y, s * (lug + 0.025f)), X, Y, Z).Turn(28, (-0.027f, 0.013f), (-0.027f, 0.022f), (-0.025f, 0.0245f), (0.025f, 0.0245f), (0.027f, 0.022f), (0.027f, 0.013f));
                }
            if (ram) P.Along(k, Metal, new Vector3(0, mid, s * f.depth), Z * s).Turn(40, (-0.002f, 0.076f), (0.012f, 0.076f), (0.015f, 0.073f), (0.015f, 0.05f), (0.022f, 0.046f), (0.022f, 0)).Bolts(8, 0.062f, 0.015f, 0.013f);
            half.triangles += P.Finish(k);

            half.hoses = new Hose[2];
            for (int i = 0; i < 2; i++)
            {
                half.hoses[i] = new Hose("Mangueira", half.root, Mats.Sample("RealHose"), 0.0085f, 1.1f, false);
                half.triangles += half.hoses[i].Triangles;
            }
        }

        /// <summary>Metade do molde: a cavidade, a face onde as duas se juntam, e o bloco à volta.</summary>
        static void Block(Link k, int s, MoldForm f)
        {
            Mold m() => k.On(Mould, new Vector3(0, Floor, 0), X, Y, Z * s);
            var ys = f.Rows();
            float Flare(float y) => y > f.top - 0.02f ? (y - f.top + 0.02f) * 0.8f : 0;
            var high = new List<float> { f.h, f.top - 0.02f, f.top };

            // Todos os ângulos a que a cavidade ou o bloco têm um ponto.
            var angles = new List<float>();
            for (int i = 0; i <= 16; i++) angles.Add(Mathf.PI * i / 16);
            void Corner(float x, float z) { float a = Mathf.Atan2(z, x); angles.Add(a); angles.Add(Mathf.PI - a); }
            Corner(f.hx, f.depth);
            if (f.box) Corner(f.bx, f.bz);
            angles.Sort();
            for (int i = angles.Count - 1; i > 0; i--) if (angles[i] - angles[i - 1] < 1e-4f) angles.RemoveAt(i);
            static Vector2 Ray(float a, float x, float z)
            {
                var d = new Vector2(Mathf.Cos(a), Mathf.Max(0, Mathf.Sin(a)));
                return d * Mathf.Min(Mathf.Abs(d.x) > 1e-5f ? x / Mathf.Abs(d.x) : 99, d.y > 1e-5f ? z / d.y : 99);
            }
            Vector3 In(float a, float y)
            {
                float o = Flare(y);
                Vector2 p = f.box ? Ray(a, f.bx + o, f.bz + o) : new Vector2(Mathf.Cos(a), Mathf.Max(0, Mathf.Sin(a))) * (f.Cavity(Mathf.Min(y, f.h)) + o);
                return new Vector3(p.x, y, p.y);
            }
            // Um bloco tem três paredes direitas; uma peça redonda tem uma só, curva.
            var walls = new List<(int from, int to)>();
            if (f.box)
            {
                float c = Mathf.Atan2(f.bz, f.bx);
                int a = angles.FindIndex(x => Mathf.Abs(x - c) < 1e-3f), b = angles.FindIndex(x => Mathf.Abs(x - Mathf.PI + c) < 1e-3f);
                walls.AddRange(new[] { (0, a), (a, b), (b, angles.Count - 1) });
            }
            else walls.Add((0, angles.Count - 1));
            foreach (var (from, to) in walls)
                foreach (var part in new[] { ys, high.GetRange(0, 2), high.GetRange(1, 2) })
                {
                    if (part[part.Count - 1] - part[0] < 1e-4f) continue;
                    var rows = new Vector3[part.Count][];
                    for (int i = 0; i < part.Count; i++)
                    {
                        rows[i] = new Vector3[to - from + 1];
                        for (int j = from; j <= to; j++) rows[i][j - from] = In(angles[j], part[i]);
                    }
                    m().Loft(rows, p => new Vector3(-p.x, 0.002f, -p.z));
                }

            // Face de junção, maquinada: o retângulo menos o perfil da peça.
            var all = new List<float>(ys) { f.top - 0.02f, f.top };
            foreach (int e in Sides)
            {
                var rows = new Vector3[all.Count][];
                for (int i = 0; i < all.Count; i++) rows[i] = new[] { new Vector3(e * f.hx, all[i], 0), new Vector3(Mathf.Abs(In(0, all[i]).x) * e, all[i], 0) };
                k.On("RealMouldFace", new Vector3(0, Floor, 0), X, Y, Z * s).Loft(rows, _ => -Z, true);
            }
            // Por cima e por baixo.
            foreach (var (y, up) in new[] { (f.top, Y), (0, -Y) })
            {
                var rows = new[] { new Vector3[angles.Count], new Vector3[angles.Count] };
                for (int j = 0; j < angles.Count; j++)
                {
                    rows[0][j] = In(angles[j], y);
                    var q = Ray(angles[j], f.hx, f.depth);
                    rows[1][j] = new Vector3(q.x, y, q.y);
                }
                m().Loft(rows, _ => up, true);
            }
            // Por fora.
            const float cut = 0.008f;
            var rim = new[] { new Vector2(f.hx, 0), new Vector2(f.hx, f.depth - cut), new Vector2(f.hx - cut, f.depth), new Vector2(cut - f.hx, f.depth), new Vector2(-f.hx, f.depth - cut), new Vector2(-f.hx, 0) };
            for (int i = 0; i + 1 < rim.Length; i++)
            {
                var (from, to) = (rim[i], rim[i + 1]);
                Vector2 d = (to - from).normalized;
                Vector3 n = new Vector3(d.y, 0, -d.x);
                m().Loft(new[] { new[] { new Vector3(from.x, 0, from.y), new Vector3(to.x, 0, to.y) }, new[] { new Vector3(from.x, f.top, from.y), new Vector3(to.x, f.top, to.y) } }, _ => n, true);
            }

            // Cintas aparafusadas dos lados, e bocas da água que arrefece o molde.
            float deep = Mathf.Min(f.depth - 0.03f, 0.2f), at = f.depth - 0.012f - deep / 2;
            foreach (int e in Sides)
            {
                foreach (float y in new[] { 0.028f, f.top - 0.028f })
                {
                    k.On(Metal, new Vector3(e * f.hx, Floor + y, s * at), Z, Y, X * e).Plate(Mold.Rect(deep, 0.034f, 0.004f), -0.001f, 0.008f, 0.0015f, 1);
                    foreach (int q in Sides) k.On(Bolt, new Vector3(e * (f.hx + 0.008f), Floor + y, s * (at + q * (deep / 2 - 0.018f))), Z, Y, X * e).Bolt(0.0135f, q + y * 20);
                }
                // Pinos que acertam as duas metades.
                if (s < 0 && f.hx - Mathf.Abs(In(0, f.top - 0.02f).x) > 0.03f)
                    k.On(P.Brass, new Vector3(e * (f.hx - 0.016f), Floor + f.top - 0.014f, 0), X, Y, Z).Turn(16, (-0.001f, 0.0065f), (0.008f, 0.0065f), (0.012f, 0.004f), (0.012f, 0));
            }
            foreach (int q in Sides)
                k.On(P.Brass, new Vector3(-f.hx, Floor + f.top / 2, s * (f.depth * 0.5f + q * 0.045f)), Z, Y, -X).Plate(Mold.Hex(0.024f, 0), -0.002f, 0.012f, 0.0015f, 1).Turn(18, (0.012f, 0.01f), (0.03f, 0.0085f), (0.03f, 0));
        }

        // ---------- Movimento ----------

        /// <summary>Segundos de cada fase. O sopro só existe nas peças ocas.</summary>
        public float Seconds(Phase p) => p switch
        {
            Phase.Entra => 1.4f, Phase.Puxa => 1.7f, Phase.Fecha => 1.7f, Phase.Deita => 2.8f, Phase.Sopra => Hollow ? 2.2f : 0,
            Phase.Arrefece => 1.2f, Phase.Larga => 0.9f, Phase.Abre => Form.turns ? 4.2f : 1.7f, _ => 2 * (Out - LeaveFrom) / Speed
        };
        bool Hollow => Step.hollow && Processor.CanBeHollow(Step);
        float LeaveFrom => Form.turns ? -Form.open : 0;
        /// <summary>Onde a peça fica entregue ao tapete seguinte: já toda fora da célula.</summary>
        public float Out => 0.52f + Shape.size.z * S / 2;

        float shine;
        static float Ease(float a, float b, float u) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, u));

        /// <summary>Gasta a areia de uma peça sem a fazer, para os ensaios.</summary>
        internal void Pour() => Sand = Mathf.Max(0, Sand - Dose);

        /// <summary>Entrega um tabuleiro que está à espera em <see cref="Wait"/>. Só entre ciclos.</summary>
        public void Take(Transform tray) { Tray = tray; Show(Phase.Entra, 0); }
        public bool Ready => Now == Phase.Entra && Tray == null;
        /// <summary>Peça acabada, para o tapete seguinte a levar.</summary>
        public PartItem Deliver()
        {
            if (Now != Phase.Sai || U < 1) return null;
            var p = Piece;
            Piece = null;
            Again();
            return p;
        }

        /// <summary>Começa outra peça com a areia que há, ou fica à espera de um tabuleiro.</summary>
        void Again()
        {
            if (Tray) Object.Destroy(Tray.gameObject);
            Tray = null;
            Show(Next, 0);
        }

        public void Tick(float dt)
        {
            if (lifting > 0) { lifting -= dt; clock += dt; }
            shine += dt;
            Read(dt);
            if (dt > 0 && !Ready && !(Now == Phase.Sai && U >= 1))
            {
                float long1 = Seconds(Now), u = U + (long1 > 0 ? dt / long1 : 1);
                var p = Now;
                while (u >= 1 && p < Phase.Sai)
                {
                    float over = (u - 1) * Seconds(p);
                    if (p == Phase.Puxa)
                    {
                        (Sand, lifting) = (Sand + PerTray, 7);
                        if (Next == Phase.Entra) { Again(); return; }
                    }
                    if (p == Phase.Deita) Sand = Mathf.Max(0, Sand - Dose);
                    p++;
                    u = Seconds(p) > 0 ? over / Seconds(p) : 1;
                }
                Show(p, Mathf.Min(u, 1));
            }
            // Os baldes sobem depois de cada tabuleiro, esteja o molde a fazer o que estiver.
            for (int i = 0; i < buckets.Length; i++) buckets[i].localPosition = new Vector3(-1.35f, 1.2f + Mathf.Repeat(clock * 0.16f + i * 0.13f, 0.65f), -0.095f);
            float flick = 0.94f + 0.06f * Mathf.PerlinNoise(shine * 7, 0.3f);
            glow.SetColor("_EmissionColor", new Color(5.2f, 1.75f, 0.28f) * flick);
        }

        /// <summary>Põe a máquina num instante do ciclo. O sítio de cada coisa só depende da fase.</summary>
        public void Show(Phase phase, float u)
        {
            (Now, U) = (phase, u);
            var f = Form;
            float tray = Wait, pull = 0, arms = 0, hook = 0, plate = 0, level = 0, pour = 0, air = 0, down = 0, piece = 0, drop = 0;
            bool made = phase >= Phase.Sopra, showTray = phase <= Phase.Puxa;
            for (int i = 0; i < 2; i++) (Open[i], Rise[i]) = (f.open, f.lift);
            switch (phase)
            {
                case Phase.Entra:
                    tray = Mathf.Lerp(Wait, 0, Ease(0, 0.85f, u));
                    arms = Tray ? Ease(0, 0.6f, u) : 0;
                    hook = Ease(0.86f, 1, u);
                    break;
                case Phase.Puxa:
                    tray = 0;
                    pull = Ease(0.02f, 0.9f, u);
                    arms = 1 - pull;
                    hook = 1 - Ease(0.92f, 1, u);
                    break;
                case Phase.Fecha:
                    plate = Ease(0, 0.4f, u);
                    for (int i = 0; i < 2; i++) (Rise[i], Open[i]) = (f.lift * (1 - Ease(0.3f, 0.72f, u)), f.open * (1 - Ease(0.7f, 1, u)));
                    break;
                case Phase.Larga:
                    plate = 1 - Ease(0.05f, 0.95f, u);
                    break;
                // Com o prato já fora, quem segura a peça é o molde: só pousa no tapete quando as metades se afastam.
                case Phase.Abre:
                    drop = f.turns ? Ease(0.58f, 0.64f, u) : Ease(0.32f, 0.42f, u);
                    break;
                case Phase.Sai:
                    drop = 1;
                    break;
                default:
                    plate = 1;
                    break;
            }
            if (phase is Phase.Deita or Phase.Sopra or Phase.Arrefece or Phase.Larga) for (int i = 0; i < 2; i++) (Open[i], Rise[i]) = (0, 0);
            if (phase == Phase.Deita)
            {
                level = Mathf.InverseLerp(0.12f, 0.93f, u) * f.h;
                pour = Ease(0, 0.12f, u) * (1 - Ease(0.92f, 1, u));
                made = u > 0.97f;
            }
            if (phase == Phase.Sopra) (air, down) = (Ease(0, 0.28f, u) - Ease(0.74f, 1, u), Ease(0.28f, 0.4f, u) - Ease(0.62f, 0.73f, u));
            if (phase == Phase.Abre)
            {
                if (!f.turns)
                    for (int i = 0; i < 2; i++) (Open[i], Rise[i]) = (f.open * Ease(0, 0.42f, u), f.lift * Ease(0.42f, 1, u));
                else
                {
                    // Uma recua com a peça presa na outra, e sobe; a peça volta para esse lado, e sobe a outra.
                    float apart = Ease(0, 0.18f, u), back = Ease(0.5f, 0.66f, u);
                    (Open[0], Rise[0]) = (f.open * apart, f.lift * Ease(0.18f, 0.48f, u));
                    (Open[1], Rise[1]) = (f.open * apart, f.lift * Ease(0.68f, 1, u));
                    piece = Mathf.Lerp(f.open * apart, -f.open, back);
                }
            }
            if (phase == Phase.Sai) piece = Mathf.Lerp(LeaveFrom, Out, u * u);
            Heat = phase switch
            {
                Phase.Arrefece => Mathf.Lerp(1, 0.82f, u), Phase.Larga => Mathf.Lerp(0.82f, 0.74f, u), Phase.Abre => Mathf.Lerp(0.74f, 0.56f, u), Phase.Sai => Mathf.Lerp(0.56f, 0.45f, u), _ => 1
            };

            if (Tray)
            {
                Tray.localPosition = new Vector3(-Pulled * pull, T + 0.002f + (phase == Phase.Puxa ? 0.009f * Ease(0.02f, 0.1f, u) : 0), tray);
                if (!showTray) { Object.Destroy(Tray.gameObject); Tray = null; }
            }
            if (made && Piece == null) Piece = new PartItem(Shape, t);
            if (!made && Piece != null) { Piece.Destroy(); Piece = null; }
            Under = Mathf.Lerp(Floor, T + 0.001f, drop);
            At = piece;
            if (Piece != null)
            {
                Piece.t.localPosition = new Vector3(0, Under + Piece.HalfHeight, piece);
                Warm(Piece, Heat);
            }

            dish.t.localPosition = X * (-0.88f * (1 - plate));
            fork.t.localPosition = X * (-Pulled * (1 - arms));
            // Os ganchos descem de lado, à frente do tabuleiro, sem passarem pela areia.
            for (int i = 0; i < 2; i++) fingers[i].localRotation = Quaternion.Euler(-90 * Sides[i] * (1 - hook), 0, 0);
            blow.t.localPosition = X * (-0.42f * (1 - air));
            float reach = Mathf.Lerp(0.05f, Blow - 0.018f - Floor - f.top - 0.03f, down);
            stem.t.localScale = new Vector3(1, Mathf.Max(reach, 0.01f), 1);
            nozzle.localPosition = new Vector3(0, Blow - 0.018f - Mathf.Max(reach, 0.01f) - 0.03f, 0);

            for (int i = 0; i < 2; i++)
            {
                var h = halves[i];
                h.root.localPosition = Y * Rise[i];
                h.block.localPosition = Z * (Sides[i] * Open[i]);
                for (int j = 0; j < h.stages.Count; j++)
                {
                    float gap = h.from - f.depth - 0.022f - Open[i];
                    h.stages[j].localPosition = Z * (Sides[i] * (h.from - (gap - h.stage) * j / (h.stages.Count - 1f)));
                }
                for (int j = 0; j < 2; j++)
                {
                    float z = f.depth * 0.5f + (j * 2 - 1) * 0.045f;
                    Vector3 from = new Vector3(-f.hx - 0.026f, Floor + f.top / 2, Sides[i] * (z + Open[i])), to = new Vector3(-0.475f, 1.36f - Rise[i], Sides[i] * (0.3f + j * 0.05f));
                    h.hoses[j].Set(from, from + new Vector3(-0.06f, -0.02f, 0), Vector3.Lerp(from, to, 0.5f) + new Vector3(-0.07f, -0.05f, 0), to + new Vector3(-0.02f, -0.12f, 0), to);
                }
            }
            if (Mathf.Abs(Rise[0] + Rise[1] - raised) > 1e-5f)
            {
                raised = Rise[0] + Rise[1];
                for (int i = 0; i < 4; i++) screws[i].localRotation = Quaternion.Euler(0, Rise[i % 2] / 0.02f * 360, 0);
            }

            // As tiras desviam-se do tabuleiro, e as de lado também dos braços do garfo.
            float gone = pull * Pulled, lean = -62 * Mathf.Clamp01(Mathf.Min((gone - 0.2f) / 0.05f, (0.84f - gone) / 0.05f)), aside = -62 * Mathf.Clamp01((arms - 0.02f) / 0.06f);
            for (int i = 0; i < strips.Length; i++) strips[i].localRotation = Quaternion.Euler(0, 0, Mathf.Abs(i - 4) == 4 ? 0 : Mathf.Abs(i - 4) == 3 ? Mathf.Min(lean, aside) : lean);

            bool falling = pour > 0.01f;
            stream.gameObject.SetActive(falling);
            float surface = Floor + level;
            if (falling)
            {
                // Primeiro a gota desce, e no fim o fio fica fino e corta-se.
                float bottom = Mathf.Lerp(Tip, surface, Mathf.InverseLerp(0.02f, 0.12f, u));
                stream.localPosition = new Vector3(0, Tip, 0);
                stream.localScale = new Vector3(pour, Mathf.Max(0.01f, Tip - bottom), pour);
            }
            bool full = phase == Phase.Deita && u > 0.12f && !made;
            pool.gameObject.SetActive(full && !f.box);
            poolBox.gameObject.SetActive(full && f.box);
            if (full)
            {
                float r = f.box ? 0 : f.Cavity(level) * 0.985f;
                (f.box ? poolBox : pool).localPosition = new Vector3(0, surface + 0.001f, 0);
                (f.box ? poolBox : pool).localScale = f.box ? new Vector3(f.bx, 1, f.bz) : new Vector3(r, 1, r);
            }
            float bright = falling ? 1 : made ? Heat * 0.5f : 0.35f;
            lamp.intensity = 1.5f * bright;
            lamp.transform.localPosition = new Vector3(0.17f, falling ? Mathf.Lerp(Tip, Floor + f.top, 0.4f) : made ? Under + f.h + 0.1f : Tip - 0.06f, 0);
            green.SetActive(phase != Phase.Deita);
            amber.SetActive(phase == Phase.Deita);
        }

        static readonly Color hot = new Color(1, 0.42f, 0.1f, 0.96f);

        /// <summary>Cor do vidro conforme o calor que ainda tem. Frio, volta a ser transparente.</summary>
        public static void Warm(PartItem p, float heat)
        {
            if (heat <= 0) { p.Tint(null); return; }
            // A cor de brasa dura mais do que a brasa: primeiro vê-se através do vidro, ainda laranja.
            Color cold = Mats.Glass.GetColor("_BaseColor"), c = Color.Lerp(cold, hot, 1 - Mathf.Pow(1 - heat, 2.6f));
            c.a = Mathf.Lerp(cold.a, hot.a, heat);
            p.Tint(c);
        }

        /// <summary>Anda com a rede do tapete.</summary>
        public void Move(float step)
        {
            if (step == 0) return;
            scroll = Mathf.Repeat(scroll + step / 2.083f * 2, 1);
            mesh.SetTextureOffset("_BaseMap", new Vector2(0, scroll));
            foreach (var r in rollers) r.localRotation *= Quaternion.Euler(step / 0.045f * Mathf.Rad2Deg, 0, 0);
        }

        /// <summary>O bloco de cada metade, para os ensaios.</summary>
        internal Transform Block(int i) => halves[i].block;
        internal Transform Carrier(int i) => halves[i].root;
        /// <summary>Para o forno do jogo: os anéis do cilindro, a altura do visor, os algarismos e a escala da rede.</summary>
        internal (int count, float stage, float from) Rings => (halves[0].stages.Count, halves[0].stage, halves[0].from);
        internal readonly float Port = Up(2.1f);
        internal Material[] Digits => digits;
        internal Vector2 NetScale => mesh.GetTextureScale("_BaseMap");
        internal void Digit(Mold m, int place, int number)
        {
            for (int i = 0; i < 7; i++) if ((lit[number] >> i & 1) != 0) Bar(m, place, i);
        }
    }
}
