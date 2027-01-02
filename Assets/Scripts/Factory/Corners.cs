using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Formas de virar 90°, copiadas das fábricas. Curva = o próprio tapete faz a curva.</summary>
    public enum CornerKind { Curva, Elevacao, Prato, Esferas, Desviador }

    /// <summary>Os cantos que o mostruário mostra, com o tapete que leva as peças até eles.</summary>
    public static class Corner
    {
        public static readonly CornerKind[] Shown = { CornerKind.Elevacao, CornerKind.Prato, CornerKind.Esferas, CornerKind.Desviador };
        public static readonly ConveyorKind[] Belt = { ConveyorKind.Rolos, ConveyorKind.Borracha, ConveyorKind.Rolos, ConveyorKind.Borracha };
        public static readonly string[] Names = { "Elevação", "Prato giratório", "Mesa de esferas", "Braço desviador" };
        public static readonly string[] About =
        {
            "Os rolos levam a peça ao meio e param. Correias finas sobem entre os rolos, levantam-na e levam-na para o lado. A peça não roda: segue virada como vinha.",
            "A peça pára num prato com tapete. O prato roda 90° com ela, manda-a para a saída e volta para receber a seguinte.",
            "A peça desliza sobre esferas até ao batente e um cilindro pneumático empurra-a para o lado. A peça não roda: segue virada como vinha.",
            "O braço fecha-se na diagonal por cima do tapete e encaminha a peça para o lado, sem a parar. A peça vira com ele."
        };
    }

    /// <summary>
    /// Mecanismo de um canto: recebe a peça pela entrada a e larga-a pela saída b. Diz onde a peça está
    /// em cada momento e mexe as suas partes. Os tempos são em segundos à velocidade normal.
    /// </summary>
    public abstract class CornerDevice
    {
        protected const float T = BeltPath.Top;
        /// <summary>Células por segundo à velocidade normal.</summary>
        public const float Speed = 1.6f;
        protected static readonly int[] Sides = { -1, 1 };
        protected readonly int a, b;
        /// <summary>1 se a saída fica à direita de quem entra, -1 se fica à esquerda.</summary>
        protected readonly int s;
        /// <summary>Referencial da entrada: z para a frente, x para a direita.</summary>
        protected readonly Transform root;

        protected CornerDevice(int a, int b, Transform cell)
        {
            this.a = a;
            this.b = b;
            s = b == ((a + 1) & 3) ? 1 : -1;
            root = new GameObject("Mecanismo").transform;
            root.SetParent(cell, false);
            root.localRotation = Dir.Yaw(a);
        }

        /// <summary>Quanto tempo a peça fica no canto.</summary>
        public abstract float Duration { get; }
        /// <summary>A peça vira-se para o lado da saída. Falso se vai para o lado sem rodar.</summary>
        public virtual bool Spins => true;
        /// <summary>Para onde sai, e quartos de volta entre a entrada e a saída: 1 para a direita, -1 para a esquerda.</summary>
        public int Out => b;
        public int Side => s;
        /// <summary>A partir daqui a peça só continua se a célula seguinte estiver livre.</summary>
        public abstract float Handoff { get; }
        /// <summary>Já voltou à posição de receber outra peça.</summary>
        public virtual bool Ready => true;

        /// <summary>
        /// Sítio da peça a contar do meio da célula (y = quanto sobe acima do tapete) e para onde está virada,
        /// sem contar com a rotação própria da peça. along e across = metade da peça na entrada e na saída.
        /// </summary>
        public abstract void Pose(float p, float along, float across, out Vector3 at, out Quaternion turn);

        /// <summary>Mexe o mecanismo. held = há uma peça a caminho ou no canto; p = onde ela vai, ou -1 se ainda não entrou.</summary>
        public abstract void Animate(float dt, bool held, float p, float along, float across);

        public static CornerDevice Make(CornerKind k, int a, int b, Transform cell, Material surface) => k switch
        {
            CornerKind.Elevacao => new LiftTransfer(a, b, cell),
            CornerKind.Prato => new Turntable(a, b, cell),
            CornerKind.Esferas => new BallTable(a, b, cell),
            CornerKind.Desviador => new Diverter(a, b, cell, surface),
            _ => null
        };

        /// <summary>Ponto da célula: fwd no sentido da entrada, out no sentido da saída.</summary>
        protected Vector3 Cell(float fwd, float toExit, float up = 0) => Dir.World(a) * fwd + Dir.World(b) * toExit + Vector3.up * up;

        protected static float Phase(float p, float from, float to) => Mathf.Clamp01((p - from) / (to - from));
        protected static float EaseOut(float x) => 1 - (1 - x) * (1 - x);

        /// <summary>Quatro pernas com sapata e uma travessa, num quadrado de 80 cm.</summary>
        protected static void Legs(Kit k, int color, float top)
        {
            foreach (int x in Sides)
            {
                foreach (int z in Sides)
                {
                    k.Box(new Vector3(x * 0.4f, top * 0.5f, z * 0.4f), new Vector3(0.05f, top, 0.05f), color, 0.007f);
                    k.Box(new Vector3(x * 0.4f, 0.012f, z * 0.4f), new Vector3(0.11f, 0.024f, 0.11f), Pal.SteelDark, 0.006f);
                }
                k.Box(new Vector3(x * 0.4f, 0.14f, 0), new Vector3(0.034f, 0.034f, 0.8f), color, 0.006f);
            }
        }

        /// <summary>Superfície plana que leva a textura de um tapete, para a fazer andar.</summary>
        protected static Mesh Flat(string name, List<Vector3> v, List<Vector2> uv, List<int> tr)
        {
            var n = new List<Vector3>();
            var c = new List<Color>();
            for (int i = 0; i < v.Count; i++) { n.Add(Vector3.up); c.Add(Color.black); }
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetUVs(1, uv);
            m.SetColors(c);
            m.SetTriangles(tr, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Faixa ao comprido de z, de x = -half a half.</summary>
        protected static void Lane(List<Vector3> v, List<Vector2> uv, List<int> tr, float half, float z0, float z1, float y)
        {
            int q = v.Count;
            v.Add(new Vector3(-half, y, z0)); v.Add(new Vector3(-half, y, z1)); v.Add(new Vector3(half, y, z1)); v.Add(new Vector3(half, y, z0));
            uv.Add(new Vector2(0, z0)); uv.Add(new Vector2(0, z1)); uv.Add(new Vector2(1, z1)); uv.Add(new Vector2(1, z0));
            tr.AddRange(new[] { q, q + 1, q + 2, q, q + 2, q + 3 });
        }

        /// <summary>Faixa ao comprido de x, centrada em z.</summary>
        protected static void Strip(List<Vector3> v, List<Vector2> uv, List<int> tr, float x0, float x1, float z, float half, float y)
        {
            int q = v.Count;
            v.Add(new Vector3(x0, y, z - half)); v.Add(new Vector3(x0, y, z + half)); v.Add(new Vector3(x1, y, z + half)); v.Add(new Vector3(x1, y, z - half));
            uv.Add(new Vector2(0, x0)); uv.Add(new Vector2(1, x0)); uv.Add(new Vector2(1, x1)); uv.Add(new Vector2(0, x1));
            tr.AddRange(new[] { q, q + 1, q + 2, q, q + 2, q + 3 });
        }
    }

    /// <summary>
    /// Transferência por elevação: rolos levam a peça ao meio; correias finas sobem entre eles,
    /// levantam-na e levam-na para o lado. A peça não roda.
    /// </summary>
    sealed class LiftTransfer : CornerDevice
    {
        /// <summary>Quanto sobem as correias; o topo delas fica 1,15 cm abaixo do topo dos rolos.</summary>
        const float Rise = 0.05f, Below = 0.0115f, R = 0.05f;
        static readonly float[] RollerZ = { -0.4f, -0.2f, 0, 0.2f, 0.4f }, StripZ = { -0.3f, -0.1f, 0.1f, 0.3f };
        readonly Transform lifter;
        readonly List<Transform> rollers = new List<Transform>();
        readonly Material belts;
        float lift, roll, slide;

        public override float Duration => 1.0f;
        public override bool Spins => false;
        public override float Handoff => 0.5f;
        public override bool Ready => lift < 0.02f;

        public LiftTransfer(int a, int b, Transform cell) : base(a, b, cell)
        {
            var k = new Kit();
            Legs(k, Pal.Blue, T - 0.1f);
            foreach (int x in Sides)
            {
                // Calhas dos lados, à altura dos rolos, e travessas por baixo.
                k.Box(new Vector3(x * 0.43f, T - 0.06f, 0), new Vector3(0.022f, 0.1f, 0.96f), Pal.Blue, 0.004f);
                k.Box(new Vector3(0, T - 0.13f, x * 0.45f), new Vector3(0.86f, 0.03f, 0.03f), Pal.SteelDark, 0.004f);
            }
            // Resguardo ao fundo e sensor que vê a peça chegar ao meio.
            k.Box(new Vector3(0, T + 0.03f, 0.475f), new Vector3(0.9f, 0.1f, 0.025f), Pal.Yellow, 0.006f);
            k.Box(new Vector3(-s * 0.47f, T + 0.06f, 0), new Vector3(0.04f, 0.06f, 0.05f), Pal.Charcoal, 0.005f);
            k.Box(new Vector3(-s * 0.449f, T + 0.07f, 0), new Vector3(0.004f, 0.014f, 0.014f), Pal.GlowGreen);
            k.Box(new Vector3(-s * 0.47f, T + 0.01f, 0), new Vector3(0.02f, 0.04f, 0.02f), Pal.Charcoal);
            // Cilindro pneumático que sobe as correias.
            k.Cyl(new Vector3(0, 0.04f, 0), 0.04f, 0.04f, 0.2f, 12, Pal.SteelLight);
            k.Box(new Vector3(0, 0.02f, 0), new Vector3(0.12f, 0.04f, 0.12f), Pal.SteelDark, 0.006f);
            k.Build("Estrutura", root);

            var roller = Conveyor.Roller(0.405f, R, R);
            foreach (float z in RollerZ)
            {
                var r = Kit.Show("Rolo", root, roller.mesh, roller.mats).transform;
                r.localPosition = new Vector3(0, T - R, z);
                rollers.Add(r);
            }

            lifter = new GameObject("Correias").transform;
            lifter.SetParent(root, false);
            var lk = new Kit();
            foreach (float z in StripZ) lk.Box(new Vector3(0, T - 0.024f, z), new Vector3(0.8f, 0.024f, 0.034f), Pal.Rubber);
            foreach (int x in Sides)
            {
                foreach (float z in StripZ) lk.Rod(new Vector3(x * 0.4f, T - 0.024f, z - 0.022f), new Vector3(x * 0.4f, T - 0.024f, z + 0.022f), 0.014f, 8, Pal.SteelLight);
                lk.Box(new Vector3(x * 0.3f, T - 0.12f, 0), new Vector3(0.03f, 0.02f, 0.7f), Pal.SteelDark, 0.004f);
                foreach (float z in StripZ) lk.Box(new Vector3(x * 0.3f, T - 0.075f, z), new Vector3(0.014f, 0.08f, 0.014f), Pal.SteelDark);
            }
            lk.Box(new Vector3(0, T - 0.13f, 0), new Vector3(0.62f, 0.02f, 0.06f), Pal.SteelDark, 0.004f);
            lk.Rod(new Vector3(0, 0.24f, 0), new Vector3(0, T - 0.13f, 0), 0.014f, 8, Pal.SteelLight);
            lk.Build("Estrutura das correias", lifter);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tr = new List<int>();
            foreach (float z in StripZ) Strip(v, uv, tr, -0.4f, 0.4f, z, 0.017f, T - 0.0115f);
            belts = Mats.Copy("Belt");
            Kit.Show("Correias", lifter, Flat("Correias", v, uv, tr), belts);
        }

        public override void Pose(float p, float along, float across, out Vector3 at, out Quaternion turn)
        {
            turn = Dir.Yaw(a);
            float y = Mathf.Max(0, Rise * Mathf.SmoothStep(0, 1, lift) - Below);
            if (p < 0.3f) at = Cell(-0.5f + 0.5f * p / 0.3f, 0);
            else if (p < 0.5f) at = Cell(0, 0, y);
            else at = Cell(0, 0.5f * Phase(p, 0.5f, 1), y);
        }

        public override void Animate(float dt, bool held, float p, float along, float across)
        {
            lift = Mathf.MoveTowards(lift, held && p >= 0.3f && p < 0.86f ? 1 : 0, dt / 0.16f);
            lifter.localPosition = Vector3.up * (Rise * Mathf.SmoothStep(0, 1, lift));
            // Os rolos andam enquanto a peça vem a caminho do meio.
            if (held && p < 0.3f) roll = Mathf.Repeat(roll + dt * Speed * Mathf.Rad2Deg / R, 360);
            foreach (var r in rollers) r.localRotation = Quaternion.AngleAxis(roll, Vector3.right);
            if (held && p >= 0.5f) slide = Mathf.Repeat(slide + dt * Speed, 1);
            belts.SetTextureOffset("_BaseMap", new Vector2(0, -s * slide));
        }
    }

    /// <summary>Prato giratório: a peça pára num prato com tapete, que roda 90° com ela e depois volta.</summary>
    sealed class Turntable : CornerDevice
    {
        readonly Transform plate;
        readonly Material belt;
        float angle, run;

        public override float Duration => 1.3f;
        public override float Handoff => 0.7f;
        public override bool Ready => Mathf.Abs(angle) < 0.5f;

        public Turntable(int a, int b, Transform cell) : base(a, b, cell)
        {
            var k = new Kit();
            Legs(k, Pal.Teal, T - 0.16f);
            foreach (int x in Sides)
            {
                k.Box(new Vector3(x * 0.44f, T - 0.175f, 0), new Vector3(0.03f, 0.03f, 0.9f), Pal.Teal, 0.004f);
                k.Box(new Vector3(0, T - 0.175f, x * 0.44f), new Vector3(0.9f, 0.03f, 0.03f), Pal.Teal, 0.004f);
            }
            // Coroa onde o prato assenta e motor com redutor por baixo.
            k.Cyl(new Vector3(0, T - 0.19f, 0), 0.14f, 0.12f, 0.05f, 20, Pal.SteelDark);
            k.Box(new Vector3(0, T - 0.25f, 0), new Vector3(0.18f, 0.1f, 0.18f), Pal.Teal, 0.01f);
            k.Rod(new Vector3(0.09f, T - 0.25f, 0), new Vector3(0.28f, T - 0.25f, 0), 0.05f, 12, Pal.Teal);
            k.Box(new Vector3(0, T - 0.175f, 0), new Vector3(0.9f, 0.02f, 0.06f), Pal.Teal, 0.004f);
            k.Box(new Vector3(0, T - 0.175f, 0), new Vector3(0.06f, 0.02f, 0.9f), Pal.Teal, 0.004f);
            k.Build("Estrutura", root);

            plate = new GameObject("Prato").transform;
            plate.SetParent(root, false);
            var pk = new Kit();
            pk.Cyl(new Vector3(0, T - 0.165f, 0), 0.47f, 0.47f, 0.03f, 40, Pal.SteelDark);
            // Marca no bordo, para se ver o prato a rodar.
            pk.Box(new Vector3(0, T - 0.133f, 0.43f), new Vector3(0.05f, 0.004f, 0.06f), Pal.Yellow);
            pk.Box(new Vector3(0, T - 0.08f, 0), new Vector3(0.64f, 0.12f, 0.74f), Pal.Teal, 0.01f);
            foreach (int x in Sides) pk.Box(new Vector3(x * 0.335f, T, 0), new Vector3(0.025f, 0.1f, 0.74f), Pal.Teal, 0.006f);
            foreach (int z in Sides) pk.Rod(new Vector3(-0.31f, T - 0.03f, z * 0.36f), new Vector3(0.31f, T - 0.03f, z * 0.36f), 0.026f, 10, Pal.SteelLight);
            pk.Build("Prato", plate);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tr = new List<int>();
            Lane(v, uv, tr, 0.31f, -0.37f, 0.37f, T - 0.008f);
            belt = Mats.Copy("Belt");
            Kit.Show("Tela", plate, Flat("Tela do prato", v, uv, tr), belt);
        }

        public override void Pose(float p, float along, float across, out Vector3 at, out Quaternion turn)
        {
            if (p < 0.25f) { at = Cell(-0.5f + 0.5f * p / 0.25f, 0); turn = Dir.Yaw(a); }
            else if (p < 0.7f) { at = Vector3.zero; turn = Dir.Yaw(a) * Quaternion.Euler(0, s * 90 * Mathf.SmoothStep(0, 1, Phase(p, 0.25f, 0.7f)), 0); }
            else { at = Cell(0, 0.5f * Phase(p, 0.7f, 1)); turn = Dir.Yaw(b); }
        }

        public override void Animate(float dt, bool held, float p, float along, float across)
        {
            if (held && p >= 0.25f) angle = s * 90 * Mathf.SmoothStep(0, 1, Phase(p, 0.25f, 0.7f));
            else angle = Mathf.MoveTowards(angle, 0, dt * 90 / 0.5f);
            plate.localRotation = Quaternion.Euler(0, angle, 0);
            if (held && (p < 0.25f || p >= 0.7f)) run = Mathf.Repeat(run + dt * Speed, 1);
            belt.SetTextureOffset("_BaseMap", new Vector2(0, -run));
        }
    }

    /// <summary>Mesa de esferas: a peça desliza até ao batente e um cilindro pneumático empurra-a para o lado.</summary>
    sealed class BallTable : CornerDevice
    {
        /// <summary>Onde fica a cara do empurrador recolhido e a cara do batente, a contar do meio.</summary>
        const float Home = -0.44f, StopFace = 0.317f, PushY = T + 0.07f;
        readonly Transform pusher;
        float face = Home;

        public override float Duration => 1.4f;
        public override bool Spins => false;
        public override float Handoff => 0.45f;
        public override bool Ready => face <= Home + 0.01f;

        public BallTable(int a, int b, Transform cell) : base(a, b, cell)
        {
            var k = new Kit();
            Legs(k, Pal.Green, T - 0.05f);
            foreach (int x in Sides)
            {
                k.Box(new Vector3(x * 0.44f, T - 0.07f, 0), new Vector3(0.03f, 0.06f, 0.9f), Pal.Green, 0.004f);
                k.Box(new Vector3(0, T - 0.07f, x * 0.44f), new Vector3(0.9f, 0.06f, 0.03f), Pal.Green, 0.004f);
            }
            k.Box(new Vector3(0, T - 0.035f, 0), new Vector3(0.88f, 0.03f, 0.88f), Pal.SteelLight, 0.006f);
            const float r = 0.022f;
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 5; j++)
                {
                    var c = new Vector3(-0.32f + 0.16f * i, T - 0.02f, -0.32f + 0.16f * j);
                    k.Cyl(c, 0.03f, 0.026f, 0.007f, 10, Pal.SteelDark);
                    k.At(new Vector3(c.x, T - r, c.z)).Lathe(8, false,
                        (-r, 0, Pal.SteelLight), (-0.7f * r, 0.71f * r, Pal.SteelLight), (0, r, Pal.SteelLight), (0.7f * r, 0.71f * r, Pal.SteelLight), (r, 0, Pal.SteelLight)).Reset();
                }
            // Batente com borracha ao fundo, preso às calhas.
            k.Box(new Vector3(0, T + 0.04f, StopFace + 0.03f), new Vector3(0.86f, 0.12f, 0.04f), Pal.Yellow, 0.008f);
            k.Box(new Vector3(0, T + 0.04f, StopFace + 0.005f), new Vector3(0.8f, 0.08f, 0.01f), Pal.Rubber);
            foreach (int x in Sides) k.Box(new Vector3(x * 0.43f, T - 0.01f, StopFace + 0.03f), new Vector3(0.03f, 0.12f, 0.03f), Pal.Yellow);
            // Cilindro pneumático, por fora do lado contrário à saída.
            Vector3 c0 = new Vector3(-s * 0.52f, PushY, 0), c1 = new Vector3(-s * 1.1f, PushY, 0);
            k.Rod(c0, c1, 0.042f, 12, Pal.SteelLight);
            k.Box(c0, new Vector3(0.03f, 0.1f, 0.1f), Pal.Charcoal, 0.006f);
            k.Box(c1, new Vector3(0.03f, 0.1f, 0.1f), Pal.Charcoal, 0.006f);
            k.Box(new Vector3(-s * 0.81f, PushY * 0.5f, 0), new Vector3(0.05f, PushY, 0.05f), Pal.Green, 0.006f);
            k.Box(new Vector3(-s * 0.81f, 0.012f, 0), new Vector3(0.14f, 0.024f, 0.14f), Pal.SteelDark, 0.006f);
            k.Build("Estrutura", root);

            pusher = new GameObject("Empurrador").transform;
            pusher.SetParent(root, false);
            var pk = new Kit();
            pk.Box(new Vector3(-s * 0.0125f, 0, 0), new Vector3(0.025f, 0.12f, 0.5f), Pal.Yellow, 0.006f);
            pk.Rod(new Vector3(-s * 0.025f, 0, 0), new Vector3(-s * 0.72f, 0, 0), 0.015f, 8, Pal.SteelLight);
            pk.Build("Empurrador", pusher);
            pusher.localPosition = new Vector3(s * face, PushY, 0);
        }

        public override void Pose(float p, float along, float across, out Vector3 at, out Quaternion turn)
        {
            turn = Dir.Yaw(a);
            float stop = StopFace - along;
            if (p < 0.45f) at = Cell(Mathf.Lerp(-0.5f, stop, EaseOut(p / 0.45f)), 0);
            else at = Cell(stop, Mathf.Max(0, Push(p, across) + across));
        }

        static float Push(float p, float across) => Mathf.Lerp(Home, 0.5f - across, Phase(p, 0.45f, 1));

        public override void Animate(float dt, bool held, float p, float along, float across)
        {
            face = held && p >= 0.45f ? Push(p, across) : Mathf.MoveTowards(face, Home, dt * 3);
            pusher.localPosition = new Vector3(s * face, PushY, 0);
        }
    }

    /// <summary>Braço desviador: fecha-se na diagonal por cima do tapete e encaminha a peça para o lado, sem a parar.</summary>
    sealed class Diverter : CornerDevice
    {
        readonly Transform arm;
        float close;

        public override float Duration => 0.65f;
        public override float Handoff => 0.5f;

        public Diverter(int a, int b, Transform cell, Material surface) : base(a, b, cell)
        {
            // O tapete continua a direito: é o braço que manda a peça para o lado.
            var path = new Conveyor.Path(a, a);
            var k = new Kit();
            Conveyor.Bar(k, path, -s * 0.428f, 0.011f, T - 0.2f, T + 0.04f, Pal.Yellow);
            Conveyor.Bar(k, path, -s * 0.452f, 0.014f, T + 0.026f, T + 0.04f, Pal.Yellow);
            Conveyor.Bar(k, path, -s * 0.452f, 0.014f, T - 0.2f, T - 0.186f, Pal.Yellow);
            // Do lado da saída a calha fica abaixo da tela, para a peça passar.
            Conveyor.Bar(k, path, s * 0.428f, 0.011f, T - 0.2f, T - 0.03f, Pal.Yellow);
            // Saia que tapa a borda da tela, só do lado de onde a peça não sai.
            Conveyor.Bar(k, path, -s * 0.394f, 0.023f, T - 0.03f, T + 0.012f, Pal.Charcoal);
            Conveyor.Bar(k, path, 0, 0.372f, T - 0.05f, T - 0.014f, Pal.SteelDark);
            Conveyor.Bar(k, path, 0, 0.36f, T - 0.155f, T - 0.14f, Pal.Rubber);
            Conveyor.Legs(k, path, Pal.Charcoal, T - 0.2f, 0.05f);
            k.Build("Estrutura", cell);
            Conveyor.Show("Tela", cell, Conveyor.Sheet(path, T - 0.006f, 0.37f, false), surface, true);

            var lk = new Kit();
            // Fim do tapete: tambor e tampa.
            lk.Rod(new Vector3(-0.4f, T - 0.035f, 0.47f), new Vector3(0.4f, T - 0.035f, 0.47f), 0.03f, 12, Pal.SteelLight);
            lk.Box(new Vector3(0, T - 0.07f, 0.5f), new Vector3(0.86f, 0.1f, 0.02f), Pal.Yellow, 0.005f);
            // Pilar e atuador do braço, por fora do tapete.
            // Na diagonal a cara do braço fica a 32 cm do meio da peça, que é o que mede meio cubo mais o braço.
            Vector3 pivot = new Vector3(-s * 0.5f, 0, -0.54f);
            lk.Cyl(pivot, 0.03f, 0.03f, T + 0.13f, 10, Pal.Charcoal);
            lk.Box(pivot + Vector3.up * 0.012f, new Vector3(0.12f, 0.024f, 0.12f), Pal.SteelDark, 0.006f);
            lk.Box(pivot + Vector3.up * (T + 0.15f), new Vector3(0.1f, 0.06f, 0.1f), Pal.Yellow, 0.01f);
            lk.Build("Pilar", root);

            arm = new GameObject("Braço").transform;
            arm.SetParent(root, false);
            arm.localPosition = pivot + Vector3.up * (T + 0.065f);
            var ak = new Kit();
            ak.Box(new Vector3(0, 0, 0.65f), new Vector3(0.04f, 0.1f, 1.3f), Pal.Yellow, 0.008f);
            for (int i = 0; i < 10; i++) ak.Cyl(new Vector3(s * 0.034f, -0.045f, 0.1f + i * 0.12f), 0.018f, 0.018f, 0.09f, 8, Pal.Orange);
            ak.Build("Braço", arm);
        }

        public override void Pose(float p, float along, float across, out Vector3 at, out Quaternion turn)
        {
            at = Vector3.Lerp(Cell(-0.5f, 0), Cell(0, 0.5f), p);
            turn = Quaternion.Slerp(Dir.Yaw(a), Dir.Yaw(b), Mathf.SmoothStep(0, 1, p));
        }

        public override void Animate(float dt, bool held, float p, float along, float across)
        {
            close = Mathf.MoveTowards(close, held ? 1 : 0, dt / (held ? 0.18f : 0.3f));
            arm.localRotation = Quaternion.Euler(0, s * 45 * Mathf.SmoothStep(0, 1, close), 0);
        }
    }
}
