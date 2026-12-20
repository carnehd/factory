using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Pátio de descarga: o camião entra por um telheiro, a ponte rolante tira a carga e pousa-a num dos oito lugares,
    /// e o camião sai pelo outro. É o mesmo no jogo, do lado de fora da fábrica, e na zona de testes dos materiais.
    /// No seu referencial o camião anda ao longo de x e os lugares ficam em duas filas, a de trás junto ao camião.
    /// </summary>
    public sealed class Yard
    {
        public const int Bays = 8;

        /// <summary>
        /// Onde fica o meio do pátio do jogo, em x. Se a fábrica avançar para a frente, ele chega-se para a esquerda e o
        /// espaço fica livre.
        /// </summary>
        public static float X => FactoryGrid.YardInTheWay ? -18.5f : -8;

        const float LaneZ = 3.4f, DeckTop = 0.8f, DeckX = 0.05f, Hidden = 10.6f, Gone = -10.2f, WheelRadius = 0.29f;
        /// <summary>Altura a que a ponte leva a carga, para passar por cima das outras, e folga entre a trave e a carga.</summary>
        const float Carry = 2.25f, Slack = 0.4f, RailTop = 5.2f, HookRest = 4.5f;
        /// <summary>Distância do meio do estrado a cada carga, quando vêm duas.</summary>
        const float Pair = 0.75f;

        sealed class Place
        {
            public RawLoad load;
            /// <summary>Já há uma carga a caminho, ou uma empilhadora a passar por cá.</summary>
            public bool taken;
            public int order;
        }

        readonly Place[] places = new Place[Bays];
        readonly Queue<List<(RawKind kind, int count, int paid)>> trucks = new Queue<List<(RawKind, int, int)>>();
        readonly Stack<IEnumerator> script = new Stack<IEnumerator>();
        public readonly Transform stage;
        Transform truck, bridge, trolley, spreader;
        readonly List<Transform> axles = new List<Transform>(), cables = new List<Transform>(), slings = new List<Transform>();
        RawLoad onHook;
        Vector3 hook = new Vector3(0, HookRest, LaneZ);
        float truckX, truckSpeed, dt, slingOut;
        bool leaving;

        public string Doing { get; private set; } = "À espera de encomendas.";
        public int Arrived { get; private set; }
        /// <summary>Camiões que ainda vêm a caminho.</summary>
        public int Coming => trucks.Count;
        public bool Busy => script.Count > 0 || trucks.Count > 0 || leaving;
        /// <summary>Uma carga acabou de ser pousada neste lugar.</summary>
        public System.Action<int> Landed;
        public RawLoad LoadAt(int bay) => places[bay].load;

        public static Vector3 BayAt(int i) => new Vector3((i % 4 - 1.5f) * 3.2f, 0, i < 4 ? 0.9f : -1.9f);
        /// <summary>O sítio de um lugar, no mundo.</summary>
        public Vector3 BayWorld(int i) => stage.TransformPoint(BayAt(i));

        public Yard(Transform parent, Vector3 at, float yaw)
        {
            stage = new GameObject("Pátio de descarga").transform;
            stage.SetParent(parent, false);
            stage.localPosition = at;
            stage.localRotation = Quaternion.Euler(0, yaw, 0);
            for (int i = 0; i < Bays; i++) places[i] = new Place();
            var k = new Kit();
            for (int i = 0; i < Bays; i++) Frame(k, BayAt(i), 2.9f, 2.0f);
            // Faixa do camião.
            foreach (int s in new[] { -1, 1 })
                for (int i = 0; i < 9; i++) k.Box(new Vector3((i - 4) * 1.55f, 0.003f, LaneZ + s * 1.1f), new Vector3(1.0f, 0.006f, 0.07f), Pal.Cream);
            foreach (int s in new[] { -1, 1 }) Shed(k, s);
            Runway(k);
            k.Build("Cais", stage);
            BuildTruck();
            BuildBridge();
            MoveTruck(Hidden);
            MoveHook(hook);
        }

        /// <summary>Retângulo amarelo pintado no chão.</summary>
        static void Frame(Kit k, Vector3 c, float w, float d)
        {
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(c + new Vector3(0, 0.003f, s * d / 2), new Vector3(w + 0.07f, 0.006f, 0.07f), Pal.Yellow);
                k.Box(c + new Vector3(s * w / 2, 0.003f, 0), new Vector3(0.07f, 0.006f, d - 0.07f), Pal.Yellow);
            }
        }

        /// <summary>Telheiro por onde o camião entra ou sai. Tapa-o por inteiro quando está parado lá dentro.</summary>
        static void Shed(Kit k, int side)
        {
            const float near = 7.6f, far = 13.2f, h = 3.2f, half = 1.25f;
            float mid = side * (near + far) / 2, len = far - near;
            foreach (int z in new[] { -1, 1 }) k.Box(new Vector3(mid, h / 2, LaneZ + z * half), new Vector3(len, h, 0.1f), Pal.WallLight);
            k.Box(new Vector3(side * far, h / 2, LaneZ), new Vector3(0.1f, h, half * 2 + 0.1f), Pal.WallDark);
            k.Box(new Vector3(mid, h + 0.05f, LaneZ), new Vector3(len + 0.3f, 0.1f, half * 2 + 0.4f), Pal.Teal, 0.02f);
            // Aro do portão, com as riscas de aviso.
            foreach (int z in new[] { -1, 1 })
            {
                k.Box(new Vector3(side * near, h / 2, LaneZ + z * half), new Vector3(0.16f, h, 0.2f), Pal.Charcoal, 0.012f);
                for (int i = 0; i < 4; i++) k.Box(new Vector3(side * near, 0.2f + i * 0.32f, LaneZ + z * half), new Vector3(0.17f, 0.15f, 0.21f), Pal.Yellow);
            }
            k.Box(new Vector3(side * near, h - 0.14f, LaneZ), new Vector3(0.18f, 0.28f, half * 2 + 0.2f), Pal.Charcoal, 0.012f);
            k.Box(new Vector3(side * (near - 0.1f), h - 0.14f, LaneZ), new Vector3(0.04f, 0.08f, 0.5f), side > 0 ? Pal.GlowGreen : Pal.GlowRed, 0.01f);
        }

        const float RailFront = -3.9f, RailBack = 5.2f, RailEnd = 6.9f;

        /// <summary>Pilares e vigas onde corre a ponte rolante.</summary>
        static void Runway(Kit k)
        {
            foreach (float z in new[] { RailFront, RailBack })
            {
                foreach (int s in new[] { -1, 1 })
                {
                    float x = s * RailEnd;
                    foreach (int f in new[] { -1, 1 }) k.Box(new Vector3(x + f * 0.09f, 2.45f, z), new Vector3(0.02f, 4.9f, 0.18f), Pal.Blue);
                    k.Box(new Vector3(x, 2.45f, z), new Vector3(0.16f, 4.9f, 0.018f), Pal.Blue);
                    k.Box(new Vector3(x, 0.015f, z), new Vector3(0.4f, 0.03f, 0.4f), Pal.SteelDark, 0.006f);
                    k.Box(new Vector3(x, 4.88f, z), new Vector3(0.36f, 0.04f, 0.24f), Pal.Blue, 0.006f);
                    foreach (int bx in new[] { -1, 1 })
                        foreach (int bz in new[] { -1, 1 }) k.Cyl(new Vector3(x + bx * 0.15f, 0.03f, z + bz * 0.15f), 0.022f, 0.022f, 0.025f, 6, Pal.SteelLight);
                    k.Rod(new Vector3(x - s * 0.1f, 4.1f, z), new Vector3(x - s * 0.8f, 4.9f, z), 0.035f, 8, Pal.Blue);
                }
                float w = RailEnd * 2 + 0.5f;
                k.Box(new Vector3(0, 4.915f, z), new Vector3(w, 0.02f, 0.18f), Pal.Blue);
                k.Box(new Vector3(0, 5.02f, z), new Vector3(w, 0.2f, 0.018f), Pal.Blue);
                k.Box(new Vector3(0, 5.13f, z), new Vector3(w, 0.02f, 0.18f), Pal.Blue);
                k.Box(new Vector3(0, 5.17f, z), new Vector3(w, 0.06f, 0.06f), Pal.Steel, 0.01f);
            }
        }

        void BuildTruck()
        {
            truck = new GameObject("Camião").transform;
            truck.SetParent(stage, false);
            var k = new Kit();
            // Quadro e estrado.
            foreach (int s in new[] { -1, 1 }) k.Box(new Vector3(-0.5f, 0.56f, s * 0.33f), new Vector3(4.3f, 0.14f, 0.09f), Pal.Charcoal, 0.01f);
            for (int i = 0; i < 5; i++) k.Box(new Vector3(-1.3f + i * 0.68f, 0.64f, 0), new Vector3(0.07f, 0.06f, 1.5f), Pal.SteelDark);
            k.Planks(new Vector3(DeckX, DeckTop - 0.03f, 0), new Vector3(3.1f, 0.06f, 1.56f), 8, Pal.WoodMid, 0.004f);
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(new Vector3(DeckX, DeckTop - 0.05f, s * 0.8f), new Vector3(3.16f, 0.12f, 0.04f), Pal.SteelDark, 0.008f);
                for (int i = 0; i < 4; i++) k.Box(new Vector3(-1.0f + i * 0.75f, DeckTop - 0.05f, s * 0.824f), new Vector3(0.12f, 0.035f, 0.01f), Pal.Orange);
                k.Box(new Vector3(0.95f, 0.4f, s * 0.83f), new Vector3(0.02f, 0.18f, 0.02f), Pal.Charcoal);
            }
            k.Box(new Vector3(1.63f, DeckTop - 0.05f, 0), new Vector3(0.04f, 0.12f, 1.64f), Pal.SteelDark, 0.008f);
            k.Box(new Vector3(1.62f, 0.5f, 0), new Vector3(0.06f, 0.08f, 1.5f), Pal.Red, 0.01f);
            foreach (int s in new[] { -1, 1 }) k.Box(new Vector3(1.655f, DeckTop - 0.05f, s * 0.62f), new Vector3(0.02f, 0.07f, 0.2f), Pal.GlowRed, 0.006f);
            // Resguardo da cabina.
            foreach (int s in new[] { -1, 0, 1 }) k.Box(new Vector3(-1.52f, 1.22f, s * 0.72f), new Vector3(0.06f, 0.86f, 0.06f), Pal.SteelDark, 0.008f);
            for (int i = 0; i < 4; i++) k.Box(new Vector3(-1.52f, 0.95f + i * 0.2f, 0), new Vector3(0.035f, 0.1f, 1.5f), Pal.SteelDark, 0.006f);
            // Cabina.
            k.Box(new Vector3(-2.2f, 0.95f, 0), new Vector3(1.1f, 0.72f, 1.56f), Pal.Teal, 0.06f);
            k.Box(new Vector3(-2.14f, 1.58f, 0), new Vector3(0.96f, 0.66f, 1.46f), Pal.Teal, 0.08f);
            k.Box(new Vector3(-2.625f, 1.58f, 0), new Vector3(0.02f, 0.44f, 1.24f), Pal.Window, 0.006f);
            k.Box(new Vector3(-2.64f, 1.35f, 0.2f), new Vector3(0.012f, 0.016f, 0.5f), Pal.Charcoal);
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(new Vector3(-2.24f, 1.58f, s * 0.732f), new Vector3(0.52f, 0.4f, 0.014f), Pal.Window, 0.006f);
                k.Box(new Vector3(-2.0f, 1.1f, s * 0.785f), new Vector3(0.14f, 0.03f, 0.02f), Pal.Charcoal, 0.006f);
                k.Box(new Vector3(-2.765f, 0.85f, s * 0.58f), new Vector3(0.03f, 0.13f, 0.22f), Pal.GlowWarm, 0.01f);
                k.Rod(new Vector3(-2.58f, 1.72f, s * 0.73f), new Vector3(-2.66f, 1.72f, s * 0.92f), 0.012f, 6, Pal.Charcoal);
                k.Box(new Vector3(-2.66f, 1.6f, s * 0.92f), new Vector3(0.05f, 0.28f, 0.14f), Pal.Charcoal, 0.015f);
                k.Box(new Vector3(-2.2f, 0.44f, s * 0.72f), new Vector3(0.28f, 0.05f, 0.14f), Pal.SteelDark, 0.008f);
            }
            for (int i = 0; i < 4; i++) k.Box(new Vector3(-2.76f, 0.98f + i * 0.07f, 0), new Vector3(0.025f, 0.035f, 0.8f), Pal.Charcoal, 0.006f);
            k.Box(new Vector3(-2.76f, 0.58f, 0), new Vector3(0.12f, 0.2f, 1.6f), Pal.SteelDark, 0.03f);
            k.Box(new Vector3(-2.2f, 1.95f, 0), new Vector3(0.1f, 0.08f, 0.5f), Pal.Orange, 0.02f);
            // Depósito e escape.
            k.At(new Vector3(-1.05f, 0.46f, -0.62f)).Lathe(20, false, (-0.36f, 0, Pal.Steel), (-0.36f, 0.14f, Pal.Steel), (-0.33f, 0.16f, Pal.Steel), (0.33f, 0.16f, Pal.Steel), (0.36f, 0.14f, Pal.Steel), (0.36f, 0, Pal.Steel));
            k.At(new Vector3(-1.05f, 0.46f, 0.62f)).Lathe(20, false, (-0.3f, 0, Pal.SteelDark), (-0.3f, 0.12f, Pal.SteelDark), (0.3f, 0.12f, Pal.SteelDark), (0.3f, 0, Pal.SteelDark));
            k.Reset();
            k.Cyl(new Vector3(-1.6f, 0.6f, 0.68f), 0.045f, 0.045f, 1.4f, 12, Pal.SteelLight);
            k.Build("Carroçaria", truck);
            foreach (float x in new[] { -2.2f, 0.5f, 1.15f }) axles.Add(Axle(x));
        }

        /// <summary>Um par de rodas com o veio, que roda todo junto.</summary>
        Transform Axle(float x)
        {
            var k = new Kit();
            foreach (int s in new[] { -1, 1 })
            {
                k.At(new Vector3(0, 0, s * 0.62f), Quaternion.Euler(0, 90, 0)).Lathe(28, false,
                    (-0.06f, 0, Pal.Steel), (-0.06f, 0.15f, Pal.SteelDark), (-0.1f, 0.175f, Pal.Rubber), (-0.1f, 0.26f, Pal.Rubber),
                    (-0.07f, WheelRadius, Pal.Rubber), (0.07f, WheelRadius, Pal.Rubber), (0.1f, 0.26f, Pal.Rubber), (0.1f, 0.175f, Pal.SteelDark), (0.06f, 0.15f, Pal.Steel), (0.06f, 0, Pal.Steel));
                k.Reset();
                for (int i = 0; i < 5; i++)
                {
                    float a = i * Mathf.PI * 2 / 5;
                    k.Box(new Vector3(Mathf.Cos(a) * 0.095f, Mathf.Sin(a) * 0.095f, s * 0.69f), new Vector3(0.028f, 0.028f, 0.03f), Pal.SteelLight, 0.005f);
                }
                k.Box(new Vector3(0, 0, s * 0.69f), new Vector3(0.07f, 0.07f, 0.04f), Pal.SteelDark, 0.01f);
            }
            k.Rod(new Vector3(0, 0, -0.58f), new Vector3(0, 0, 0.58f), 0.04f, 10, Pal.SteelDark);
            var t = k.Build("Eixo", truck).transform;
            t.localPosition = new Vector3(x, WheelRadius, 0);
            return t;
        }

        void BuildBridge()
        {
            bridge = new GameObject("Ponte rolante").transform;
            bridge.SetParent(stage, false);
            var k = new Kit();
            const float y = RailTop + 0.26f, mid = (RailFront + RailBack) / 2, span = RailBack - RailFront;
            foreach (int s in new[] { -1, 1 })
            {
                // Vigas principais e carros das pontas, com os rodados.
                k.Box(new Vector3(s * 0.42f, y, mid), new Vector3(0.16f, 0.3f, span), Pal.Yellow, 0.012f);
                k.Box(new Vector3(s * 0.42f, y + 0.17f, mid), new Vector3(0.05f, 0.04f, span - 0.2f), Pal.Steel);
                float z = s < 0 ? RailFront : RailBack;
                k.Box(new Vector3(0, RailTop + 0.13f, z), new Vector3(1.7f, 0.18f, 0.2f), Pal.Yellow, 0.02f);
                foreach (int x in new[] { -1, 1 })
                {
                    k.Box(new Vector3(x * 0.87f, RailTop + 0.13f, z), new Vector3(0.05f, 0.1f, 0.12f), Pal.Rubber, 0.01f);
                    k.At(new Vector3(x * 0.6f, RailTop + 0.08f, z), Quaternion.Euler(0, 90, 0)).Lathe(16, false, (-0.04f, 0, Pal.SteelDark), (-0.04f, 0.08f, Pal.SteelDark), (0.04f, 0.08f, Pal.SteelDark), (0.04f, 0, Pal.SteelDark));
                    k.Reset();
                }
                for (int i = 0; i < 5; i++) k.Box(new Vector3(s * 0.505f, y, mid + (i - 2) * 0.5f), new Vector3(0.012f, 0.16f, 0.24f), Pal.Charcoal);
            }
            k.Build("Vigas", bridge);

            trolley = new GameObject("Carro").transform;
            trolley.SetParent(bridge, false);
            k = new Kit();
            k.Box(new Vector3(0, y + 0.25f, 0), new Vector3(1.06f, 0.1f, 0.9f), Pal.Blue, 0.015f);
            k.At(new Vector3(0, y + 0.42f, -0.1f)).Lathe(24, false, (-0.34f, 0, Pal.SteelDark), (-0.34f, 0.17f, Pal.SteelDark), (-0.31f, 0.17f, Pal.Steel), (-0.31f, 0.12f, Pal.SteelLight), (0.31f, 0.12f, Pal.Steel), (0.31f, 0.17f, Pal.SteelDark), (0.34f, 0.17f, Pal.SteelDark), (0.34f, 0, Pal.SteelDark));
            k.Reset();
            k.Box(new Vector3(0.44f, y + 0.42f, -0.1f), new Vector3(0.16f, 0.26f, 0.3f), Pal.Blue, 0.02f);
            k.Box(new Vector3(-0.42f, y + 0.4f, -0.1f), new Vector3(0.1f, 0.22f, 0.26f), Pal.Blue, 0.02f);
            k.Box(new Vector3(0, y + 0.39f, 0.28f), new Vector3(0.5f, 0.18f, 0.22f), Pal.Charcoal, 0.015f);
            k.Build("Guincho", trolley);

            for (int i = 0; i < 4; i++)
            {
                k = new Kit();
                k.Cyl(Vector3.zero, 0.011f, 0.011f, 1, 6, Pal.SteelDark);
                cables.Add(k.Build("Cabo", stage).transform);
            }
            spreader = new GameObject("Trave").transform;
            spreader.SetParent(stage, false);
            k = new Kit();
            k.Box(new Vector3(0, 0, 0), new Vector3(1.9f, 0.12f, 0.12f), Pal.Orange, 0.012f);
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(new Vector3(s * 0.75f, 0, 0), new Vector3(0.1f, 0.1f, 1.66f), Pal.Orange, 0.012f);
                foreach (int z in new[] { -1, 1 }) k.Box(new Vector3(s * 0.75f, -0.01f, z * 0.78f), new Vector3(0.13f, 0.14f, 0.05f), Pal.SteelDark, 0.01f);
            }
            k.Box(new Vector3(0, 0.1f, 0), new Vector3(0.5f, 0.14f, 0.3f), Pal.Yellow, 0.03f);
            k.Build("Viga", spreader);
            for (int i = 0; i < 6; i++)
            {
                k = new Kit();
                k.Box(new Vector3(0, 0.5f, 0), new Vector3(0.05f, 1, 0.012f), Pal.Orange);
                slings.Add(k.Build("Cinta", stage).transform);
            }
        }

        // ---------- Movimentos ----------

        void MoveTruck(float x)
        {
            float moved = truckX - x;
            truckX = x;
            truck.localPosition = new Vector3(x, 0, LaneZ);
            foreach (var a in axles) a.localRotation *= Quaternion.AngleAxis(moved / WheelRadius * Mathf.Rad2Deg, Vector3.forward);
            bool seen = x > Gone + 0.01f && x < Hidden - 0.01f;
            if (truck.gameObject.activeSelf != seen) truck.gameObject.SetActive(seen);
        }

        /// <summary>Põe a trave neste sítio e leva atrás a ponte, o carro, os cabos, as cintas e a carga.</summary>
        void MoveHook(Vector3 p)
        {
            hook = p;
            bridge.localPosition = new Vector3(p.x, 0, 0);
            trolley.localPosition = new Vector3(0, 0, p.z);
            spreader.localPosition = p;
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1 : 1) * 0.2f, z = (i < 2 ? -1 : 1) * 0.1f;
                Stretch(cables[i], p + new Vector3(x, 0.15f, z), new Vector3(p.x + x * 1.2f, RailTop + 0.5f, p.z - 0.1f + z));
            }
            var load = onHook;
            if (load != null) load.t.localPosition = p - new Vector3(0, load.Height + Slack, 0);
            for (int i = 0; i < slings.Count; i++) slings[i].gameObject.SetActive(slingOut > 0.01f && load != null && (i < 4 || slingOut > 0.95f));
            if (load == null || slingOut <= 0.01f) return;
            float reach = load.Width / 2 + 0.02f, at = load.Length * 0.3f;
            var foot = p - new Vector3(0, load.Height + Slack - 0.05f, 0);
            for (int i = 0; i < 4; i++)
            {
                float sx = i % 2 == 0 ? -1 : 1, sz = i < 2 ? -1 : 1;
                Vector3 top = p + new Vector3(sx * 0.75f, -0.04f, sz * Mathf.Max(reach, 0.55f)), end = foot + new Vector3(sx * Mathf.Min(at, 0.75f), 0, sz * reach);
                Stretch(slings[i], top, Vector3.Lerp(top, end, slingOut));
            }
            // As duas que passam por baixo da carga.
            for (int i = 0; i < 2; i++)
            {
                float x = (i == 0 ? -1 : 1) * Mathf.Min(at, 0.75f);
                Stretch(slings[4 + i], foot + new Vector3(x, 0, -reach), foot + new Vector3(x, 0, reach));
            }
        }

        static void Stretch(Transform t, Vector3 a, Vector3 b)
        {
            t.localPosition = a;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            t.localScale = new Vector3(1, Mathf.Max(0.001f, (b - a).magnitude), 1);
        }

        IEnumerator HookTo(Vector3 to, float pace)
        {
            Vector3 from = hook;
            float time = Mathf.Max(0.3f, (to - from).magnitude / pace);
            for (float u = 0; u < 1;)
            {
                u = Mathf.Min(1, u + dt / time);
                MoveHook(Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, u)));
                yield return null;
            }
        }

        IEnumerator Slings(float to)
        {
            while (slingOut != to)
            {
                slingOut = Mathf.MoveTowards(slingOut, to, dt / 0.6f);
                MoveHook(hook);
                yield return null;
            }
        }

        // ---------- Encomendas ----------

        /// <summary>Lugares que ninguém ocupou nem prometeu.</summary>
        public int Free { get { int n = 0; foreach (var p in places) if (!p.taken && p.load == null) n++; return n; } }

        /// <summary>Lugares para encomendar: os que sobram depois de chegar tudo o que já vem a caminho. Pode dar menos de zero.</summary>
        public int Spare
        {
            get
            {
                int n = Bays - onTruck.Count;
                foreach (var t in trucks) n -= t.Count;
                foreach (var p in places) if (p.load != null) n--;
                return n;
            }
        }

        /// <summary>Um camião com uma ou duas cargas. Só entra quando houver lugar para todas.</summary>
        public void Send(List<(RawKind kind, int count, int paid)> loads) => trucks.Enqueue(loads);

        /// <summary>Peças deste material que ainda vêm de camião ou já estão cá fora.</summary>
        public int Count(RawKind kind)
        {
            int n = OnTruck(kind);
            foreach (var t in trucks) foreach (var l in t) if (l.kind == kind) n += l.count;
            foreach (var p in places) if (p.load != null && p.load.kind == kind) n += p.load.count;
            return n;
        }
        /// <summary>O que vem a caminho, por ordem de chegada. Fase 0: encomendado. 1: no camião. 2: lá fora, à espera da empilhadora.</summary>
        public List<(RawKind kind, int count, int stage)> OnTheWay()
        {
            var all = new List<(RawKind kind, int count, int stage)>();
            void Add(RawKind k, int n, int stage)
            {
                int i = all.FindIndex(a => a.kind == k && a.stage == stage);
                if (i < 0) all.Add((k, n, stage)); else all[i] = (k, all[i].count + n, stage);
            }
            foreach (var p in places) if (p.load != null) Add(p.load.kind, p.load.count, 2);
            foreach (var l in onTruck) Add(l.kind, l.count, 1);
            foreach (var t in trucks) foreach (var l in t) Add(l.kind, l.count, 0);
            return all;
        }
        readonly List<(RawKind kind, int count, int paid)> onTruck = new List<(RawKind, int, int)>();
        int OnTruck(RawKind kind) { int n = 0; foreach (var l in onTruck) if (l.kind == kind) n += l.count; return n; }

        /// <summary>Uma entrega do princípio ao fim: camião, gancho, lugares.</summary>
        IEnumerator Deliver(List<(RawKind kind, int count, int paid)> cargo, List<int> bays)
        {
            Doing = "O camião vem a entrar.";
            var loads = new List<RawLoad>();
            onTruck.AddRange(cargo);
            for (int i = 0; i < cargo.Count; i++)
            {
                var l = new RawLoad(cargo[i].kind, cargo[i].count, truck) { paid = cargo[i].paid };
                l.t.localPosition = new Vector3(DeckX + (cargo.Count > 1 ? (i * 2 - 1) * Pair : 0), DeckTop, 0);
                loads.Add(l);
            }
            // A ponte vai para cima da faixa enquanto o camião entra.
            var ready = HookTo(new Vector3(loads[0].t.localPosition.x, HookRest, LaneZ), 2.6f);
            for (float u = 0; u < 1;)
            {
                u = Mathf.Min(1, u + dt / 3.6f);
                // Trava devagar até parar debaixo da ponte.
                MoveTruck(Hidden * (1 - u) * (1 - u));
                ready.MoveNext();
                yield return null;
            }
            yield return ready;
            for (int i = 0; i < loads.Count; i++)
            {
                var load = loads[i];
                int bay = bays[i];
                Doing = "A ponte rolante prende a carga.";
                float x = load.t.localPosition.x, high = Carry + load.Height + Slack;
                if (i > 0) yield return HookTo(new Vector3(x, HookRest, LaneZ), 2.2f);
                yield return HookTo(new Vector3(x, DeckTop + load.Height + Slack, LaneZ), 1.5f);
                load.t.SetParent(stage, true);
                onHook = load;
                yield return Slings(1);
                Doing = "A descarregar.";
                yield return HookTo(new Vector3(x, high, LaneZ), 1.1f);
                if (i == loads.Count - 1) { leaving = true; truckSpeed = 0; }
                Vector3 at = BayAt(bay);
                yield return HookTo(new Vector3(at.x, high, at.z), 1.9f);
                yield return HookTo(new Vector3(at.x, load.Height + Slack, at.z), 1.3f);
                yield return Slings(0);
                onHook = null;
                load.t.localPosition = at;
                places[bay].load = load;
                places[bay].order = ++Arrived;
                onTruck.Remove(cargo[i]);
                Doing = $"Chegou: {RawLoad.Title(load.kind, load.count)}.";
                Landed?.Invoke(bay);
                yield return HookTo(new Vector3(at.x, HookRest, at.z), 1.8f);
            }
            while (leaving) yield return null;
        }

        /// <summary>Um passo da entrega. Um movimento pode chamar outro e só continua quando ele acabar.</summary>
        public void Tick(float time)
        {
            dt = time;
            if (leaving)
            {
                truckSpeed = Mathf.Min(4.5f, truckSpeed + 1.6f * dt);
                MoveTruck(Mathf.Max(Gone, truckX - truckSpeed * dt));
                if (truckX <= Gone) leaving = false;
            }
            if (script.Count == 0 && trucks.Count > 0 && Free >= trucks.Peek().Count)
            {
                var cargo = trucks.Dequeue();
                var bays = new List<int>();
                foreach (var _ in cargo)
                {
                    int b = System.Array.FindIndex(places, p => !p.taken && p.load == null);
                    places[b].taken = true;
                    bays.Add(b);
                }
                MoveTruck(Hidden);
                script.Push(Deliver(cargo, bays));
            }
            while (script.Count > 0)
            {
                var now = script.Peek();
                if (!now.MoveNext()) { script.Pop(); continue; }
                if (now.Current is IEnumerator inner) { script.Push(inner); continue; }
                break;
            }
        }

        // ---------- Guardar e repor ----------

        /// <summary>Cargas pousadas, da que chegou primeiro para a última.</summary>
        public List<(int bay, RawLoad load)> Landings()
        {
            var l = new List<(int bay, RawLoad load)>();
            for (int i = 0; i < Bays; i++) if (places[i].load != null) l.Add((i, places[i].load));
            l.Sort((a, b) => places[a.bay].order.CompareTo(places[b.bay].order));
            return l;
        }

        /// <summary>Camiões por chegar. O que está a ser descarregado conta só com o que ainda traz.</summary>
        public List<List<(RawKind kind, int count, int paid)>> Trucks()
        {
            var l = new List<List<(RawKind kind, int count, int paid)>>();
            if (onTruck.Count > 0) l.Add(new List<(RawKind kind, int count, int paid)>(onTruck));
            l.AddRange(trucks);
            return l;
        }

        /// <summary>Põe logo uma carga num lugar. Devolve false se ele não estiver livre.</summary>
        public bool Land(int bay, RawKind kind, int count, int paid = 0)
        {
            if (bay < 0 || bay >= Bays || places[bay].load != null || places[bay].taken) return false;
            var l = new RawLoad(kind, count, stage) { paid = paid };
            l.t.localPosition = BayAt(bay);
            places[bay].load = l;
            places[bay].order = ++Arrived;
            return true;
        }

        // ---------- Levantar cargas ----------

        /// <summary>Uma empilhadora, do lado dos lugares da frente, consegue chegar a esta carga?</summary>
        public bool Open(int bay) => places[bay].load == null && !places[bay].taken;
        public bool CanPick(int bay) => places[bay].load != null && (bay >= 4 || (places[bay + 4].load == null && !places[bay + 4].taken));
        /// <summary>Ordem de chegada da carga deste lugar.</summary>
        public int Order(int bay) => places[bay].order;
        /// <summary>
        /// Enquanto a empilhadora está num lugar, a ponte não pousa lá nada, nem no da frente, por onde ela passa.
        /// </summary>
        public void Hold(int bay, bool on)
        {
            if (on) held.Add(bay); else held.Remove(bay);
            places[bay].taken = on;
            if (bay < 4) places[bay + 4].taken = on;
        }

        readonly HashSet<int> held = new HashSet<int>();
        /// <summary>Uma empilhadora já vem buscar esta carga, ou vai passar por aqui para chegar à de trás.</summary>
        public bool Held(int bay) => held.Contains(bay) || held.Contains(bay - 4);

        /// <summary>O pátio mudou de sítio com tudo o que tem. A empilhadora que lá andava larga o lugar.</summary>
        public void MoveTo(Vector3 at)
        {
            foreach (int bay in new List<int>(held)) Hold(bay, false);
            stage.localPosition = at;
        }

        /// <summary>
        /// Um lugar vazio onde uma empilhadora consegue pousar uma carga que não tem para onde ir, ou -1. De preferência
        /// onde não prenda nenhuma: atrás, e só depois à frente de um lugar sem nada que se queira.
        /// </summary>
        /// <param name="stuck">Esta carga também não tem para onde ir?</param>
        /// <param name="bay">O lugar que se quer soltar. Nem ele nem o da frente servem.</param>
        public int Spot(System.Predicate<RawKind> stuck, int bay = -1)
        {
            int best = -1, least = 3;
            for (int i = 0; i < Bays; i++)
            {
                if (!Open(i) || (i < 4 && !Open(i + 4)) || (bay >= 0 && i % 4 == bay % 4)) continue;
                int harm = i < 4 ? 0 : places[i - 4].load == null || stuck(places[i - 4].load.kind) ? 1 : 2;
                if (harm < least) (best, least) = (i, harm);
            }
            return best;
        }

        /// <summary>Tira uma carga que não se quer. O lugar fica logo livre.</summary>
        public RawLoad Clear(int bay)
        {
            var l = Take(bay);
            places[bay].taken = false;
            return l;
        }

        /// <summary>A empilhadora devolve uma carga ao pátio. Conta como a mais antiga.</summary>
        public void Put(int bay, RawLoad l)
        {
            int first = 0;
            foreach (var p in places) if (p.load != null) first = Mathf.Min(first, p.order);
            places[bay].load = l;
            places[bay].order = first - 1;
            l.t.SetParent(stage, true);
        }

        /// <summary>Tira a carga do lugar. Ele só fica livre com Hold(bay, false).</summary>
        public RawLoad Take(int bay)
        {
            var l = places[bay].load;
            places[bay].load = null;
            return l;
        }
    }
}
