using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Ponta do braço robô para uma ferramenta, com o pormenor das imagens aprovadas (Conceitos/maquina-1 a maquina-5). O eixo Y
    /// local aponta da peça para fora; o encaixe (mount) é onde o punho agarra a ponta.
    /// </summary>
    public sealed partial class ToolVisual
    {
        const float S = PartItem.Scale;
        /// <summary>Fração do passo em que o braço chega ao sítio, antes de começar a trabalhar.</summary>
        const float Arrive = 0.16f;
        /// <summary>Até esta fundura o corte faz-se com o disco; mais fundo é com a serra de corrente.</summary>
        const float DiscDepth = 0.25f;

        public readonly GameObject root;
        readonly Transform body, neck;
        /// <summary>A ponta sem o que fica na mesa.</summary>
        internal Transform TipBody => body;
        Transform spin, extra, rig;
        readonly Transform[] fingers = new Transform[2], heads = new Transform[2], jaws = new Transform[2];
        internal readonly ToolStep step;
        /// <summary>Motor da ponta, no espaço da ponta: é aí que o punho agarra, do lado que der mais jeito.</summary>
        Vector3 hub;
        float hubRadius;
        Vector3 mount, mountDir = Vector3.up;
        /// <summary>O encaixe segue a ponta em vez de ficar virado para cima.</summary>
        bool aligned;
        /// <summary>O punho agarra a ponta pelas costas, viradas para o braço.</summary>
        bool backed;
        /// <summary>Quanto o encaixe se inclina para o lado de onde a ponta vem.</summary>
        float lean = 0.12f;
        /// <summary>Onde a mangueira do braço entra, e para que lado.</summary>
        Vector3 plug, plugDir;
        bool plugged;
        /// <summary>A broca vem de cima, com o motor comprido; de lado tem uma cabeça de 90°.</summary>
        readonly bool upright;
        readonly float bitR;

        /// <param name="of">O material com que a máquina foi desenhada: nas pontas que dependem dele, é a que se vê até chegar uma peça.</param>
        public ToolVisual(ToolStep step, Transform parent, Substance of = Substance.Ferro)
        {
            this.step = step;
            root = new GameObject(Tools.Name(step.type));
            root.transform.SetParent(parent, false);
            root.layer = parent.gameObject.layer;
            body = new GameObject("Ponta").transform;
            body.SetParent(root.transform, false);
            body.gameObject.layer = root.layer;
            neck = new GameObject("Encaixe").transform;
            neck.SetParent(body, false);
            var g = new Part.Group();

            switch (step.type)
            {
                case ToolType.Lamina:
                    // A forma do corte só se sabe com a peça: o disco ou a corrente fazem-se em Fit.
                    Fit(0.09f);
                    break;
                case ToolType.Fresa when step.Marks:
                    Wear(of == Substance.Vidro ? Point.Diamante : Point.Laser);
                    if (step.Turns) Turntable();
                    break;
                case ToolType.Rebarbar: Wear(Point.Lima); break;
                case ToolType.Enrolar: Wear(Point.Fio); Lathe(); break;
                case ToolType.Dobrar:
                    Wear(Point.Prensa);
                    Block();
                    break;
                case ToolType.Polir:
                    Wear(of == Substance.Vidro ? Point.Feltro : Point.Pano);
                    if (step.faces != 1) Turntable();
                    break;
                case ToolType.Broca:
                case ToolType.Fresa:
                {
                    // As brocas finas têm mesmo a largura do furo. A bucha só aperta a haste, que nas largas é mais fina.
                    bool drill = step.type == ToolType.Broca;
                    bitR = Mathf.Max(drill ? 0.003f : 0.012f, step.diameter * 0.5f * S);
                    float held = drill ? step.Cup ? 0.011f : RealBits.ShankR(bitR) : bitR;
                    upright = Mathf.Abs(step.Direction.y) > 0.7f;
                    string key = drill ? "da broca " + Mathf.Round(held * 2000) : Mathf.Round(bitR * 200).ToString();
                    if (upright)
                    {
                        Part.Get("Berbequim " + key, k => RealTips.Drill(k, held)).Show(body, g);
                        Part.Get("Encaixe", RealTips.Neck).Show(neck, g);
                        hub = new Vector3(0, 0.24f, 0);
                        hubRadius = 0.05f;
                        plug = new Vector3(0.077f, 0.242f, 0);
                        // O braço agarra o motor pela chapa das costas: fica mais baixo e chega com uma broca comprida.
                        if (drill) (hub, hubRadius, backed) = (new Vector3(0, 0.185f, 0), 0.068f, true);
                    }
                    else
                    {
                        Part.Get("Cabeça de 90° " + key, k => RealTips.Angle(k, held)).Show(body, g);
                        Part.Get("Motor de pé", RealTips.Upright).Show(neck, g);
                        hub = new Vector3(0, 0.09f, 0);
                        hubRadius = 0.21f;
                    }
                    spin = new GameObject("Broca").transform;
                    spin.SetParent(body, false);
                    plugDir = Vector3.up;
                    plugged = upright;
                    if (step.Turns) Turntable();
                    break;
                }
                case ToolType.Torno:
                    Part.Get("Cinzel", RealTips.Chisel).Show(body, g);
                    Part.Get("Encaixe", RealTips.Neck).Show(neck, g);
                    hub = new Vector3(0, 0.17f, 0);
                    hubRadius = 0.05f;
                    Lathe();
                    break;
                case ToolType.Prensa:
                    Part.Get("Prensa", RealTips.Press).Show(body, g);
                    Part.Get("Encaixe", RealTips.Neck).Show(neck, g);
                    hub = new Vector3(0, 0.3f, 0);
                    hubRadius = 0.07f;
                    (plug, plugDir, plugged) = (new Vector3(0.105f, 0.382f, 0), Vector3.up, true);
                    break;
                case ToolType.Rotador:
                {
                    spin = new GameObject("Garra").transform;
                    spin.SetParent(body, false);
                    // A trave é feita ao longo de x: para apertar ao longo de z roda um quarto de volta.
                    var beam = new GameObject("Trave").transform;
                    beam.SetParent(spin, false);
                    if (Lateral == 2) beam.localRotation = Quaternion.Euler(0, 90, 0);
                    Part.Get("Trave da garra", RealTips.Beam).Show(beam, g);
                    for (int i = 0; i < 2; i++)
                    {
                        fingers[i] = new GameObject("Dedo").transform;
                        fingers[i].SetParent(beam, false);
                        var f = Part.Get("Dedo da garra", RealTips.Claw).Show(fingers[i], g);
                        if (i == 0) f.localRotation = Quaternion.Euler(0, 180, 0);
                    }
                    Part.Get("Encaixe", RealTips.Neck).Show(neck, g);
                    if (step.axis != 1) lean = 0.5f;
                    Grip(PartShape.Raw(RawForm.Cubo));
                    break;
                }
                case ToolType.Lixa:
                    Part.Get("Lixadeira", RealTips.Sander).Show(body, g);
                    spin = Part.Get("Prato da lixa", RealTips.SandPad).Show(body, g);
                    Part.Get("Encaixe", RealTips.Neck).Show(neck, g);
                    hub = new Vector3(0, 0.145f, 0);
                    hubRadius = 0.06f;
                    (plug, plugDir, plugged) = (new Vector3(0.112f, 0.2f, 0), Vector3.up, true);
                    // Para os lados, a mesa roda a peça e a lixa trabalha sempre do mesmo sítio.
                    if (step.faces != 1) Turntable();
                    break;
                case ToolType.Molde:
                    oven = new Oven(step, root.transform);
                    return;
                default:
                {
                    // A pistola da cabine de pintura, com o bico 52 cm acima do meio da peça.
                    const float nozzle = 0.52f;
                    var gun = new GameObject("Pistola").transform;
                    gun.SetParent(body, false);
                    gun.localPosition = Vector3.up * (nozzle + RealBooth.Nose);
                    Part.Get("Pistola", RealBooth.Spray).Show(gun, g);
                    var cup = Part.Get("Copo", RealTips.Cup).Show(gun, g);
                    cup.localPosition = new Vector3(0.075f, -0.074f, 0);
                    new Kit().Cyl(new Vector3(0, 0.002f, 0), 0.046f, 0.05f, 0.1f, 20, PaintColor(step.color)).Build("Tinta", cup);
                    var c = Paints.Of(step.color);
                    var mesh = new Kit().Cyl(new Vector3(0, 0.12f, 0), 0.22f, 0.02f, 0.38f, 12, Pal.Cream).ToMesh("Jato", out _);
                    c.a = 0.4f;
                    extra = Kit.Show("Jato", body, mesh, Mats.Ghost(c)).transform;
                    extra.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    extra.gameObject.SetActive(false);
                    hub = new Vector3(0, nozzle + RealBooth.Nose - RobotArm.Flange, 0);
                    hubRadius = 0;
                    aligned = true;
                    (plug, plugDir, plugged) = (new Vector3(0.075f, nozzle + RealBooth.Nose - 0.074f + 0.136f, 0), Vector3.up, true);
                    break;
                }
            }
            g.Close(root);
            Layer();
            Hold(Quaternion.identity, Vector3.up);
        }

        /// <summary>Tudo na camada da ponta: a Oficina e as fotografias só veem essa camada.</summary>
        void Layer()
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.layer;
        }

        static int PaintColor(int c) => new[] { Pal.Red, Pal.Blue, Pal.Yellow, Pal.Green, Pal.Cream, Pal.Charcoal }[c < 6 ? c : 4];

        static float Ease(float a, float b, float u) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, u));

        /// <summary>Centro da peça quando está pousada na câmara da máquina.</summary>
        public static Vector3 Center(PartShape s) => new Vector3(0, BeltPath.Top + s.size.y * 0.5f * S, 0);

        static Vector3 Axis(int a) => a == 0 ? Vector3.right : a == 1 ? Vector3.up : Vector3.forward;

        int Lateral => step.axis == 2 ? 0 : 2;

        // ---------- Peças que mudam com a peça a trabalhar ----------

        /// <summary>Disco ou corrente, e o tamanho, para esta fundura de corte.</summary>
        string cutKey;
        Transform cutter;
        bool disc;
        float discR, chainL;

        /// <summary>Com o grampo na mesa a serra de corrente começa encostada à peça, para não bater nele.</summary>
        internal bool clamped;
        /// <summary>Esta fundura de corte (metade dela) faz-se com um disco? E o raio dele.</summary>
        internal static bool Round(float depth, out float r) { r = DiscFor(depth * 2); return depth * 2 <= DiscDepth; }
        static float DiscFor(float deep) => Mathf.Ceil((deep + 0.085f) / 0.02f) * 0.02f;
        static float ChainFor(float deep) => Mathf.Ceil((deep + 0.04f) / 0.05f) * 0.05f;

        /// <summary>Molda um dos tamanhos de serra que esta peça pode pedir ao inclinar o corte. Falso se já estão todos.</summary>
        internal static bool Prepare(PartShape shape)
        {
            Vector3 e = shape.size * S;
            for (float deep = Mathf.Min(e.x, e.y, e.z); deep <= e.magnitude + 0.01f; deep += 0.01f)
            {
                float r = DiscFor(deep), l = ChainFor(deep);
                bool round = deep <= DiscDepth;
                if (Part.Has(round ? "Disco " + r : "Corrente " + l)) continue;
                if (round) Part.Get("Disco " + r, k => RealSaw.Saw(k, r)); else Part.Get("Corrente " + l, k => RealTips.Chain(k, l));
                return true;
            }
            return false;
        }

        void Fit(float depth)
        {
            bool round = depth * 2 <= DiscDepth;
            float r = DiscFor(depth * 2), l = ChainFor(depth * 2);
            string key = round ? "d" + r : "c" + l;
            if (key == cutKey) return;
            cutKey = key;
            if (cutter) Kit.DestroyTree(cutter.gameObject);
            cutter = new GameObject("Corte").transform;
            cutter.SetParent(body, false);
            cutter.gameObject.layer = root.layer;
            var g = new Part.Group();
            disc = round;
            if (round)
            {
                // O motor da serra aprovada, no espaço do punho dela. Um disco grande afasta-se mais, para não bater no garfo.
                discR = r;
                float off = RealSaw.CutAt + (r > 0.19f ? 0.07f : 0);
                var frame = new GameObject("Motor da serra").transform;
                frame.SetParent(cutter, false);
                frame.localPosition = new Vector3(RealSaw.Drop, off, 0);
                frame.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.right);
                Part.Get("Motor da serra", RealSaw.Motor).Show(frame, g);
                if (off > RealSaw.CutAt) Part.Get("Veio comprido", k => RealTips.Spindle(k, off)).Show(frame, g).localPosition = new Vector3(-off, -RealSaw.Drop, 0);
                spin = Part.Get("Disco " + r, k => RealSaw.Saw(k, r)).Show(frame, g);
                spin.localPosition = new Vector3(-off, -RealSaw.Drop, 0);
                hub = new Vector3(RealSaw.Drop - RobotArm.Flange, off, 0);
                hubRadius = 0;
                aligned = true;
                (plug, plugDir, plugged) = (new Vector3(RealSaw.Drop - 0.18f + 0.033f, off + 0.108f, 0), Vector3.right, true);
                neck.gameObject.SetActive(false);
            }
            else
            {
                chainL = l;
                Part.Get("Serra de corrente", RealTips.ChainBody).Show(cutter, g);
                spin = Part.Get("Corrente " + l, k => RealTips.Chain(k, l)).Show(cutter, g);
                if (neck.childCount == 0) Part.Get("Encaixe", RealTips.Neck).Show(neck, g);
                neck.gameObject.SetActive(true);
                hub = new Vector3(0.09f, 0, 0);
                hubRadius = 0.075f;
                aligned = false;
                lean = 0.3f;
                (plug, plugDir, plugged) = (new Vector3(0.085f, 0.127f, 0.05f), Vector3.up, true);
            }
            g.Close(cutter.gameObject);
            Layer();
        }

        /// <summary>A fresa, com este comprimento à vista.</summary>
        string bitKey;
        float bitL;
        Transform bit;

        MillTip Form => step.Square ? MillTip.Direita : step.form;

        void Bit(float length)
        {
            string key = "F" + (int)Form + " " + Mathf.Round(bitR * 200) + " " + length;
            if (key == bitKey) return;
            bitKey = key;
            bitL = length;
            if (bit) Kit.DestroyTree(bit.gameObject);
            var g = new Part.Group();
            bit = Part.Get("Broca " + key, k => RealTips.EndMill(k, Form, bitR, length)).Show(spin, g);
            g.Close(bit.gameObject);
            Layer();
        }

        // ---------- Broca: a ponta tem sempre o mesmo tamanho; só a haste, e a parede do copo, crescem ----------

        /// <summary>A parte que corta, a haste, e no copo também o prato e a parede.</summary>
        Transform bitTip, bitStem, cupTop, cupWall;
        float tipLong;

        /// <summary>Monta a broca. most é o que ela pode ter à vista: numa curta, os canais também encurtam.</summary>
        void DrillBit(float most, bool wood)
        {
            most = Mathf.Floor(most * 100 + 0.01f) / 100;
            float wide = Mathf.Round(bitR * 2000) / 10;
            string key = step.Cup ? "copo " + wide : (wood ? "madeira " : "metal ") + wide + (RealBits.HeadLength(bitR) > most ? " " + most : "");
            if (key == bitKey) return;
            bitKey = key;
            if (bit) Kit.DestroyTree(bit.gameObject);
            bit = new GameObject("Broca").transform;
            bit.SetParent(spin, false);
            var g = new Part.Group();
            if (step.Cup)
            {
                bitTip = Part.Get("Dentes do " + key, k => RealBits.CupTeeth(k, bitR, 0, 0.04f)).Show(bit, g);
                cupWall = Part.Get("Parede do " + key, k => RealBits.CupWall(k, bitR, 0, -1, 0.15f, 0.15f)).Show(bit, g);
                cupTop = Part.Get("Prato do " + key, k => RealBits.CupTop(k, bitR)).Show(bit, g);
                bitStem = Part.Get("Veio do copo", RealBits.Arbor).Show(bit, g);
            }
            else
            {
                tipLong = RealBits.HeadLength(bitR, most);
                bitTip = Part.Get("Broca de " + key, k => RealBits.Head(k, bitR, wood ? RealBits.Tip.Madeira : RealBits.Tip.Metal, most)).Show(bit, g);
                bitStem = Part.Get("Haste " + Mathf.Round(RealBits.ShankR(bitR) * 2000) / 10, k => RealBits.Shank(k, bitR)).Show(bit, g);
            }
            g.Close(bit.gameObject);
            Layer();
        }

        /// <summary>Põe a ponta a esta distância da bucha. deep é o fundo do copo.</summary>
        void DrillAt(float shown, float deep)
        {
            const float inside = 0.015f;
            float stem;
            if (step.Cup)
            {
                deep = Mathf.Min(deep, shown - RealBits.CupCollar);
                bitTip.localPosition = Vector3.down * shown;
                cupWall.localPosition = Vector3.down * (shown - deep);
                cupWall.localScale = new Vector3(1, Mathf.Max(0.001f, deep - RealBits.CupRim), 1);
                stem = shown - deep - RealBits.CupCollar;
                cupTop.localPosition = Vector3.down * stem;
            }
            else
            {
                stem = shown - tipLong;
                bitTip.localPosition = Vector3.down * stem;
            }
            bitStem.localPosition = Vector3.down * stem;
            bitStem.localScale = new Vector3(1, stem + inside, 1);
        }

        /// <summary>A broca toca na peça, chega ao fundo do furo, e está outra vez cá fora.</summary>
        const float DrillIn = 0.22f, DrillEnd = 0.6f, DrillOut = 0.8f;
        /// <summary>O mais que se vê da broca: de cima até onde o braço chega, de lado até caber ao pé da peça. Do lado contrário ao braço, menos.</summary>
        const float DrillTall = 0.58f, DrillSide = 0.3f;

        /// <summary>Parte do caminho que a broca já fez, de DrillPath: 0 antes de tocar na peça, 1 no fundo do furo.</summary>
        static float Drilled(float u, float gap) => u < DrillIn ? gap * Ease(Arrive, DrillIn, u) : Mathf.Lerp(gap, 1, Mathf.Clamp01(Mathf.InverseLerp(DrillIn, DrillEnd, u)));
        float drillGap;

        /// <summary>Boca do furo, e para que lado fica, no espaço da máquina.</summary>
        public Vector3 Mouth { get; private set; }
        public Vector3 Outward { get; private set; }
        int chipped = -1;
        /// <summary>Se é altura de saltarem mais aparas.</summary>
        public bool Chip(float u)
        {
            int n = u <= DrillIn || u >= DrillEnd ? -1 : (int)(Mathf.InverseLerp(DrillIn, DrillEnd, u) * 24);
            bool yes = n >= 0 && n != chipped;
            chipped = n;
            return yes;
        }

        /// <summary>Cantos da mesa onde estão os braços pequenos do torno, em diagonal: um de cada lado, fora do caminho da peça.</summary>
        static readonly Vector3[] Corner = { new Vector3(-0.47f, 0, -0.43f), new Vector3(0.47f, 0, 0.43f) };
        readonly Transform[] turrets = new Transform[2], uppers = new Transform[2], fores = new Transform[2];

        /// <summary>Os dois braços pequenos do torno deitado. Agarram a peça pelas pontas, levantam-na e fazem-na rodar.</summary>
        void Lathe()
        {
            rig = new GameObject("Braços do torno").transform;
            rig.SetParent(root.transform, false);
            var g = new Part.Group();
            for (int i = 0; i < 2; i++)
            {
                Part.Get("Coluna do braço pequeno", RealTips.MiniColumn).Show(rig, g).localPosition = Corner[i];
                turrets[i] = Part.Get("Torre do braço pequeno", RealTips.MiniTurret).Show(rig, g);
                turrets[i].localPosition = Corner[i] + Vector3.up * RealTips.MiniStand;
                uppers[i] = Part.Get("Elo do braço pequeno", RealTips.MiniArm).Show(rig, g);
                fores[i] = Part.Get("Elo do braço pequeno", RealTips.MiniArm).Show(rig, g);
                // Um com o motor e a bucha, que faz rodar a peça; o outro com o contraponto.
                bool motor = i == 0;
                heads[i] = Part.Get(motor ? "Cabeça do torno" : "Contraponto do torno", k => RealTips.MiniHead(k, motor)).Show(rig, g);
                jaws[i] = motor ? Part.Get("Bucha do torno", RealTips.Jaws).Show(heads[i], g) : Part.Get("Ponto rotativo", RealTips.Centre).Show(heads[i], g);
            }
            g.Close(rig.gameObject);
            Layer();
            for (int i = 0; i < 2; i++) Hand(i, 0, default, default, 0);
        }

        /// <summary>Mesa rotativa da fresa: um prato ao nível dos rolos que levanta a peça e a roda entre os cortes.</summary>
        void Turntable()
        {
            table = new GameObject("Mesa rotativa").transform;
            table.SetParent(root.transform, false);
            var g = new Part.Group();
            Part.Get("Base da mesa rotativa", RealTips.TurnBase).Show(table, g);
            plate = Part.Get("Prato da mesa rotativa", RealTips.TurnPlate).Show(table, g);
            g.Close(table.gameObject);
            Layer();
        }

        Transform table, plate;
        const float TableLift = 0.05f;

        /// <summary>Quanto a mesa rotativa levanta e roda a peça. O prato desce ao mesmo tempo que a peça assenta.</summary>
        (float lift, float angle) Indexed(float u)
        {
            int n = Mill.Copies(step);
            float x = Mathf.InverseLerp(Start, MillEnd, u) * n;
            int cut = Mathf.Min((int)x, n - 1);
            // Num lado longe do braço, a peça dá meia volta antes de começar e acaba como entrou.
            float first = step.Far ? 180 : 0, each = 360f / n, turn = cut == n - 1 ? each - first : each;
            float down = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(SwapAt(ToolType.Fresa), 1, u));
            return (TableLift * Ease(0.1f, MillStart, u) * (1 - down), first * Ease(0.14f, Start, u) + each * cut + turn * Ease(0.82f, 1, x - cut));
        }

        /// <summary>Os acessórios presos à máquina (os braços pequenos do torno, a mesa rotativa da fresa) ficam sempre à vista,
        /// mesmo quando o braço grande está a trabalhar com outra ponta. Se um passo anterior já tem um igual, usa-se esse.</summary>
        public void Keep(Transform machine, System.Collections.Generic.List<ToolVisual> all = null)
        {
            ToolVisual arms = null, turning = null, blocks = null;
            if (all != null) foreach (var t in all)
                {
                    if (t == this) break;
                    if (t.rig) arms = arms ?? t;
                    if (t.table) turning = turning ?? t;
                    if (t.die) blocks = blocks ?? t;
                }
            if (rig && arms != null)
            {
                Kit.DestroyTree(rig.gameObject);
                rig = arms.rig;
                for (int i = 0; i < 2; i++) (turrets[i], uppers[i], fores[i], heads[i], jaws[i]) = (arms.turrets[i], arms.uppers[i], arms.fores[i], arms.heads[i], arms.jaws[i]);
            }
            else if (rig) rig.SetParent(machine, false);
            if (table && turning != null)
            {
                Kit.DestroyTree(table.gameObject);
                (table, plate) = (turning.table, turning.plate);
            }
            else if (table) table.SetParent(machine, false);
            if (die && blocks != null) { Kit.DestroyTree(die.gameObject); die = blocks.die; }
            else if (die) die.SetParent(machine, false);
        }

        /// <summary>Põe um braço pequeno com a cabeça encostada à ponta da peça em p (k = 1) ou encolhido no canto (k = 0).</summary>
        void Hand(int i, float k, Vector3 p, Vector3 outward, float turn)
        {
            const float l = RealTips.MiniLink;
            Vector3 up = Vector3.up, foot = Corner[i] + up * RealTips.MiniStand, shoulder = foot + up * RealTips.MiniShoulder;
            Vector3 inward = new Vector3(-Corner[i].x, 0, -Corner[i].z).normalized;
            // Encolhido, de pé no canto, com a cabeça virada para o meio da mesa.
            Vector3 restOut = -inward, restWrist = shoulder + up * 0.46f + inward * 0.06f;
            Vector3 o = k <= 0 ? restOut : Vector3.Slerp(restOut, outward, k).normalized;
            Vector3 wrist = Vector3.Lerp(restWrist, p + outward * RealTips.MiniReach, k);
            Vector3 d = wrist - shoulder, h = new Vector3(d.x, 0, d.z);
            h = h.sqrMagnitude > 1e-4f ? h.normalized : inward;
            float du = Vector3.Dot(d, h), dist = Mathf.Clamp(Mathf.Sqrt(du * du + d.y * d.y), 0.05f, l * 2 - 0.001f);
            float a = Mathf.Atan2(d.y, du) + Mathf.Acos(Mathf.Clamp(dist / (2 * l), -1, 1));
            Vector3 elbow = shoulder + (h * Mathf.Cos(a) + up * Mathf.Sin(a)) * l;
            // A cabeça fica onde o antebraço chega, mesmo que a peça esteja longe de mais.
            wrist = elbow + (wrist - elbow).normalized * l;
            Vector3 side = Vector3.Cross(h, up);
            turrets[i].localRotation = Quaternion.LookRotation(h, up);
            uppers[i].localPosition = shoulder;
            uppers[i].localRotation = Quaternion.LookRotation(side, (elbow - shoulder).normalized);
            fores[i].localPosition = elbow;
            fores[i].localRotation = Quaternion.LookRotation(side, (wrist - elbow).normalized);
            heads[i].localPosition = wrist - o * RealTips.MiniReach;
            heads[i].localRotation = Quaternion.LookRotation(-o, Mathf.Abs(o.y) > 0.9f ? inward : up);
            jaws[i].localRotation = Quaternion.Euler(0, 0, turn);
        }

        void Hold(Quaternion rot, Vector3 outward)
        {
            if (backed) mountDir = Vector3.left;
            else if (!aligned) mountDir = Quaternion.Inverse(rot) * (outward * lean + Vector3.up).normalized;
            else if (disc) mountDir = Vector3.right;
            else mountDir = Vector3.up;
            mount = hub + mountDir * hubRadius;
            neck.localPosition = mount;
            neck.localRotation = Quaternion.FromToRotation(Vector3.up, mountDir);
        }

        /// <summary>Abre a garra à medida da peça.</summary>
        void Grip(PartShape shape)
        {
            float h = shape.size[step.axis] * S, palm = Mathf.Max(h * 0.5f + 0.045f, 0.25f), half = shape.size[Lateral] * 0.5f * S + 0.004f;
            spin.localPosition = new Vector3(0, palm, 0);
            for (int i = 0; i < 2; i++) fingers[i].localPosition = Vector3.right * (i == 0 ? -half : half);
            hub = new Vector3(0, palm + 0.06f, 0);
            hubRadius = 0.056f;
        }

        /// <summary>Coloca a ponta e o braço no instante <paramref name="u"/> (0 a 1) do passo.</summary>
        public void Pose(PartShape shape, float u, RobotArm arm, bool travel = true)
        {
            if (step.type == ToolType.Molde) { oven.Pose(u, travel && shape.substance == Substance.Areia); return; }
            Vector3 c = Center(shape), pos = c, outward = Vector3.up;
            Quaternion rot = Quaternion.identity;
            bool working = u > Arrive && u < 0.85f;
            switch (step.type)
            {
                case ToolType.Lamina:
                {
                    // A serra entra pelo lado do braço, ou por cima.
                    Vector3 n = step.Direction, e = shape.size * 0.5f * S, side = Vector3.ProjectOnPlane(new Vector3(-0.15f, 1, 0), n);
                    side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.ProjectOnPlane(Vector3.left, n).normalized;
                    float depth = Extent(side, e);
                    Fit(depth);
                    Vector3 f = Vector3.Cross(side, n);
                    Vector3 at = c + n * Vector3.Dot(Processor.ToolPoint(shape, step) * S, n);
                    cutAt = at + side * depth;
                    if (disc)
                    {
                        // O motor fica do lado da entrada ou do braço, longe da saída. O disco desce, corta de uma ponta à outra e sobe.
                        if (Vector3.Dot(n, new Vector3(-0.4f, 0.2f, -1)) < 0) { n = -n; f = -f; }
                        float wide = Mathf.Max(0, Extent(f, e) - 0.03f), into = Ease(Arrive, 0.3f, u) - Ease(0.68f, 0.8f, u);
                        rot = Quaternion.LookRotation(f, n);
                        pos = at + side * (discR - depth - 0.004f + (1 - into) * (depth * 2 + 0.06f)) + f * Mathf.Lerp(-wide, wide, Ease(0.3f, 0.68f, u));
                        if (working) spin.localRotation *= Quaternion.Euler(-2300 * Time.deltaTime, 0, 0);
                    }
                    else
                    {
                        // A corrente atravessa a peça toda e avança para a entrada: deixa a saída livre.
                        if (f.x * 0.3f + f.z > 0) { n = -n; f = -f; }
                        float wide = Extent(f, e) + (clamped ? Clamping.ChainFree : 0.09f);
                        rot = Quaternion.LookRotation(f, n);
                        pos = at + side * (depth + 0.03f + 0.15f * Ease(0.85f, 1, u)) + f * Mathf.Lerp(-wide, wide, Ease(Arrive, 0.8f, u));
                        spin.localPosition = new Vector3(working ? Mathf.Sin(Time.time * 70) * 0.006f : 0, 0, 0);
                    }
                    outward = side;
                    break;
                }
                case ToolType.Broca:
                {
                    outward = Processor.DrillPath(shape, step, out var a, out var b);
                    rot = Quaternion.FromToRotation(Vector3.up, outward);
                    float full = Vector3.Distance(a, b), length = Processor.DrillLength(shape, step) * S;
                    drillGap = Processor.DrillGap / full;
                    // De lado a lado basta espreitar do outro lado.
                    float deep = full * S - (Processor.DrillThrough(shape, step) ? 0.04f : 0), end = -deep * (u < DrillEnd ? Drilled(u, drillGap) : 1 - Ease(DrillEnd + 0.02f, DrillOut, u));
                    float most = Mathf.Lerp(upright ? DrillTall : DrillSide, 0.1f, outward.x * 1.3f), shown = Mathf.Min(length + (step.Cup ? RealBits.CupCollar + 0.02f : 0), most);
                    DrillBit(shown, shape.Has(Substance.Madeira));
                    // O motor para à face da peça: numa broca mais comprida do que o que se vê, a haste sai mais de dentro dele.
                    float head = Mathf.Max(end + shown, 0.005f - Processor.DrillGap * S);
                    DrillAt(head - end, length);
                    above = head;
                    Mouth = c + (a - outward * Processor.DrillGap) * S;
                    Outward = outward;
                    // Um motor ao lado da peça sobe no fim, para ela poder sair.
                    pos = c + a * S + outward * head + Vector3.up * ((1 - Mathf.Abs(outward.y)) * 0.6f * Ease(DrillOut, 1, u));
                    if (working) spin.Rotate(0, 1000 * Time.deltaTime, 0, Space.Self);
                    break;
                }
                case ToolType.Fresa:
                {
                    if (step.Marks) Wear(shape.Has(Substance.Vidro) ? Point.Diamante : Point.Laser);
                    if (shape != millFor)
                    {
                        millFor = shape;
                        dips = null;
                        int n = Mill.Copies(step);
                        millFrames = new Mill.Frame[n];
                        millRoutes = new Mill.Route[n];
                        for (int i = 0; i < n; i++) millRoutes[i] = Mill.RouteOf(shape, millFrames[i] = Mill.FrameOf(shape, step, i), step);
                    }
                    var f = step.Far ? millFrames[0].Turned(180) : millFrames[0];
                    outward = f.n;
                    rot = Quaternion.FromToRotation(Vector3.up, outward);
                    int passes = Mill.Passes(step), copy = 0;
                    float deep = f.top - Mill.Reach(f, step);
                    if (!step.Marks) Bit(upright ? Mathf.Min(Mathf.Ceil((deep * S + 0.05f) / 0.05f) * 0.05f, 0.45f) : Mathf.Clamp(Mathf.Ceil((deep * S + 0.05f) / 0.05f) * 0.05f, 0.1f, 0.3f));
                    if (!step.Marks) spin.localScale = Vector3.one;
                    // Repetido à volta: a ponta corta, recua enquanto a mesa roda a peça, e volta a cortar.
                    float whole = Mathf.InverseLerp(Start, MillEnd, u), away = 0, clear = 0.06f / S;
                    if (step.Turns)
                    {
                        whole *= millFrames.Length;
                        int cut = Mathf.Min((int)whole, millFrames.Length - 1);
                        copy = (millFrames.Length - cut) % millFrames.Length;
                        whole -= cut;
                        away = Ease(0.74f, 0.82f, whole);
                        whole = Mathf.InverseLerp(0, 0.74f, whole);
                        var (lift, angle) = Indexed(u);
                        c += Vector3.up * lift;
                        plate.localPosition = Vector3.up * lift;
                        plate.localRotation = Quaternion.Euler(0, angle, 0);
                    }
                    float top = millFrames[copy].top, bottom = step.Marks ? top : Mill.Reach(millFrames[copy], step), hover = top + clear;
                    // De lado, recua o bastante para os cantos da peça passarem enquanto roda.
                    if (step.Turns && !upright) hover = new Vector2(shape.size.x, shape.size.z).magnitude * 0.5f + clear;
                    var route = millRoutes[copy];
                    float x = whole * passes;
                    int pass = Mathf.Min((int)x, passes - 1);
                    float a = x - pass, before = pass == 0 ? hover : Mathf.Lerp(top, bottom, pass / (float)passes), level = Mathf.Lerp(top, bottom, (pass + 1f) / passes);
                    // Quando o caminho não acaba onde começa, a ponta vai e volta; num fechado dá sempre a volta no mesmo sentido.
                    float go = Mathf.InverseLerp(0.1f, 1, a);
                    bool back = Mill.Live.Returns(step);
                    if (back && pass % 2 == 1) go = 1 - go;
                    if (away > 0) go = back && passes % 2 == 0 ? 0 : 1;
                    level = Mathf.Lerp(Mathf.Lerp(before, level, Ease(0, 0.1f, a)), hover, away);
                    if (u < Start) { level = hover; go = 0; }
                    if (u > MillEnd) { level = step.Turns ? hover : Mathf.Lerp(bottom, hover, Ease(MillEnd, 0.9f, u)); go = back && passes % 2 == 0 ? 0 : 1; }
                    var spot = route.At(go, out float fly);
                    level = Mathf.Lerp(level, Mathf.Max(level, top + 0.03f / S), fly);
                    pos = c + f.At(spot, level) * S + outward * bitL;
                    above = bitL;
                    // De lado, a ponta sobe no fim, para a peça poder sair.
                    pos += Vector3.up * ((1 - Mathf.Abs(outward.y)) * 0.6f * Ease(0.88f, 1, u));
                    if (step.Marks) Score(shape, f, copy, spot, go, level, top, c, rot, u > Start && u < MillEnd && fly < 0.01f && away <= 0 && a > 0.1f, ref pos);
                    if (working && spin) spin.Rotate(0, 1600 * Time.deltaTime, 0, Space.Self);
                    break;
                }
                case ToolType.Torno:
                {
                    // A peça está deitada e a rodar. O cinzel vem de cima e faz duas passagens de desbaste e uma de acabamento,
                    // sempre pelo perfil da forma pedida: cada forma dá um caminho diferente.
                    var (hold, _, _) = Held(shape, u);
                    Vector3 a = Axis(step.axis), w = Working;
                    int pass = u < Passes[1].from ? 0 : u < Passes[2].from ? 1 : 2;
                    var (from, to, deep) = Passes[pass];
                    float t = Ease(from + 0.01f, to - 0.01f, u), k = pass == 1 ? 1 - 2 * t : 2 * t - 1;
                    float r = Processor.TurnRadius(shape, step, k, out float along);
                    float e1 = shape.size[(step.axis + 1) % 3] * 0.5f, e2 = shape.size[(step.axis + 2) % 3] * 0.5f;
                    r = Mathf.Lerp(Mathf.Sqrt(e1 * e1 + e2 * e2), r, deep);
                    // Entre passagens o cinzel sobe um pouco; antes e depois fica mais longe.
                    float near = Mathf.Min(Ease(from, from + 0.012f, u), 1 - Ease(to - 0.012f, to, u));
                    float away = 0.03f * (1 - near) + 0.15f * (1 - Ease(0.12f, Passes[0].from, u) + Ease(Passes[2].to, 0.84f, u));
                    outward = Vector3.up;
                    pos = hold + w * (along * S) + outward * (r * S + away);
                    rot = Quaternion.identity;
                    Heads(shape, u);
                    break;
                }
                case ToolType.Lixa:
                case ToolType.Polir:
                {
                    if (shape != sandFor) (sandFor, sandIdle, rubbed, rub) = (shape, Processor.ApplyCached(shape, step).missed, -1, Sanding.TipFor(shape, step));
                    if (step.type == ToolType.Polir) Wear(rub == Sanding.Rub.Feltro ? Point.Feltro : rub == Sanding.Rub.Almofada ? Point.Almofada : Point.Pano);
                    var k = SandAt(shape, u);
                    outward = k.normal;
                    rot = Quaternion.FromToRotation(Vector3.up, outward);
                    pos = c + (k.at + Vector3.up * k.lift) * S;
                    (Mouth, Outward, rubbing) = (pos, outward, k.on);
                    if (plate)
                    {
                        plate.localPosition = Vector3.up * k.lift * S;
                        plate.localRotation = Quaternion.Euler(0, k.angle, 0);
                    }
                    // Roda e treme ao mesmo tempo, como uma lixadeira orbital.
                    Recoil(k.on);
                    if (working && !sandIdle && step.type == ToolType.Polir) spin.Rotate(0, (rub == Sanding.Rub.Pano ? 1500 : 800) * Time.deltaTime, 0, Space.Self);
                    else if (working && !sandIdle)
                    {
                        spin.Rotate(0, 900 * Time.deltaTime, 0, Space.Self);
                        spin.localPosition = Quaternion.Euler(0, Time.time * 2900, 0) * new Vector3(0.003f, 0, 0);
                    }
                    break;
                }
                case ToolType.Rebarbar:
                {
                    var k = Deburring.Path.For(shape).At(Deburring.Of(shape) == 1 ? Mathf.InverseLerp(SandStart, SandEnd, u) : 0);
                    outward = k.normal;
                    rot = Quaternion.FromToRotation(Vector3.up, outward);
                    pos = c + k.at * S;
                    if (working && k.on) spin.Rotate(0, 1900 * Time.deltaTime, 0, Space.Self);
                    grit.localScale = k.on && u < SandEnd ? Vector3.one : Vector3.zero;
                    break;
                }
                case ToolType.Enrolar:
                    Wind(shape, u, out pos, out rot);
                    break;
                case ToolType.Dobrar:
                    Fold(shape, u, out pos, out rot);
                    break;
                case ToolType.Prensa:
                    pos = new Vector3(0, PlateHeight(shape, u), 0);
                    break;
                case ToolType.Rotador:
                {
                    Grip(shape);
                    // De cima, do lado do braço ou do lado da entrada.
                    float sign = step.axis == 1 ? 1 : -1;
                    pos = c + Carry(shape, u);
                    outward = Axis(step.axis) * sign;
                    rot = Quaternion.FromToRotation(Vector3.up, outward);
                    spin.localRotation = Quaternion.Euler(0, sign * step.angle * Turned(u), 0);
                    break;
                }
                default:
                    rot = Quaternion.Euler(0, 0, Mathf.Lerp(45, -30, Ease(Arrive, 0.85f, u)));
                    extra.gameObject.SetActive(u > Arrive + 0.02f && u < 0.85f);
                    break;
            }
            Hold(rot, outward);
            Place(arm, pos, rot, travel ? Ease(0, Arrive, u) : 1);
        }

        /// <summary>Passagens do cinzel: início, fim e quanto da forma final já se tira (1 é a medida certa).</summary>
        static readonly (float from, float to, float deep)[] Passes = { (0.22f, 0.37f, 0.45f), (0.38f, 0.53f, 0.8f), (0.55f, 0.72f, 1f) };

        /// <summary>No torno a peça roda sempre deitada: ao comprido, ou de frente para trás se for assim que está.</summary>
        Vector3 Working => step.axis == 2 || step.type == ToolType.Enrolar ? Vector3.forward : Vector3.right;

        /// <summary>A forma com que a peça vai ser pousada no fim (a nova, depois da troca).</summary>
        PartShape landing;

        /// <summary>Onde está a peça no torno: os braços pequenos agarram-na (0 a 0,1), levantam-na e deitam-na (até 0,2),
        /// ela roda durante as passagens, e no fim volta a ser pousada como estava (0,74 a 0,84) e largada.</summary>
        (Vector3 at, Quaternion rot, float spin) Held(PartShape shape, float u)
        {
            Vector3 a = Axis(step.axis);
            float m = Ease(0.1f, 0.2f, u) - Ease(0.74f, 0.84f, u);
            var tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(a, Working), m);
            // Sobe o suficiente para os cantos da peça não baterem nos rolos ao rodar.
            float e1 = shape.size[(step.axis + 1) % 3] * 0.5f * S, e2 = shape.size[(step.axis + 2) % 3] * 0.5f * S;
            Vector3 high = new Vector3(0, BeltPath.Top + Mathf.Sqrt(e1 * e1 + e2 * e2) + 0.05f, 0);
            Vector3 ground = Vector3.Lerp(Center(shape), Center(landing ?? shape), Ease(0.6f, 0.74f, u));
            float spin = step.type == ToolType.Enrolar ? 360 * Rounds * Done(u) : 360 * 9 * Mathf.Clamp01((u - Passes[0].from + 0.02f) / (Passes[2].to + 0.02f - Passes[0].from + 0.02f));
            return (Vector3.Lerp(ground, high, m), tilt, spin);
        }

        /// <summary>Os braços pequenos vêm dos cantos, agarram a peça pelas pontas e seguram-na enquanto ela roda.
        /// No fim largam-na em cima da mesa e voltam ao canto, para ela seguir pelo tapete.</summary>
        void Heads(PartShape shape, float u)
        {
            float k = Ease(0.0f, 0.1f, u) - Ease(0.84f, 0.94f, u);
            var (c, tilt, spin) = Held(shape, u);
            Vector3 a = Axis(step.axis);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1 : 1;
                float half = (landing != null && u > 0.6f ? landing : shape).size[step.axis] * 0.5f * S;
                Vector3 o = tilt * (a * s);
                Hand(i, k, c + o * half, o, -s * spin);
            }
        }

        /// <summary>Meia largura de uma caixa numa direção.</summary>
        static float Extent(Vector3 d, Vector3 half) => Mathf.Abs(d.x) * half.x + Mathf.Abs(d.y) * half.y + Mathf.Abs(d.z) * half.z;

        /// <summary>Altura das chamas do forno: 0 é só a chama-piloto.</summary>

        /// <summary>Recolhe o braço para o lado, com a ponta virada para baixo.</summary>
        public void Rest(RobotArm arm, float k)
        {
            if (step.type == ToolType.Molde) return;
            if (step.type == ToolType.Tinta) extra.gameObject.SetActive(false);
            Dark();
            if (die) Lower(0);
            if (rig) for (int i = 0; i < 2; i++) Hand(i, 0, default, default, 0);
            if (plate) { plate.localPosition = Vector3.zero; plate.localRotation = Quaternion.identity; }
            // Agarrada pelas costas, a broca continua de pé, mais alto para a peça passar por baixo.
            var rot = backed ? Quaternion.identity : Quaternion.FromToRotation(mountDir, Vector3.up);
            Place(arm, arm.restAt + (backed ? new Vector3(-0.06f, 0.25f, 0) : Vector3.zero) - rot * mount, rot, k);
        }

        /// <summary>A ponta pendurada, com o braço parado para manutenção.</summary>
        internal void Serve(RobotArm arm, float k)
        {
            Rest(arm, 1);
            var rot = Quaternion.FromToRotation(mountDir, Vector3.up);
            Place(arm, arm.restAt - rot * mount, rot, k);
        }

        /// <summary>Onde a ponta toca na peça, na máquina, e quanto isso fica abaixo da origem dela.</summary>
        internal Vector3 Work { get; private set; }
        internal Transform Body => body;
        float above;
        Vector3? cutAt;

        void Place(RobotArm arm, Vector3 pos, Quaternion rot, float k)
        {
            arm.Blend(mount, mountDir, k, ref pos, ref rot);
            body.localPosition = pos;
            body.localRotation = rot;
            Work = cutAt ?? pos - rot * Vector3.up * above;
            cutAt = null;
            if (plugged) arm.Reach(pos + rot * mount, rot * mountDir, pos + rot * plug, rot * plugDir);
            else arm.Reach(pos + rot * mount, rot * mountDir);
            arm.Carry(leads, leads == null ? default : pos + rot * cutter.localPosition, leads == null ? Quaternion.identity : rot * cutter.localRotation);
            if (step.type == ToolType.Enrolar) Follow(pos, rot);
        }

        float Squash(PartShape shape) => Processor.Squash(shape, step);

        /// <summary>Altura do prato da prensa ao longo do passo.</summary>
        float PlateHeight(PartShape shape, float u)
        {
            float h = shape.size.y * S;
            return Mathf.Lerp(Mathf.Max(1.2f, BeltPath.Top + h + 0.12f), BeltPath.Top + h * Squash(shape), Ease(Arrive, 0.5f, u) - Ease(0.65f, 1, u));
        }

        /// <summary>Parte da rotação já feita pela garra, de 0 a 1.</summary>
        static float Turned(float u) => Ease(0.24f, 0.9f, u);


        static float Bell(float u) => Mathf.Sin(Mathf.PI * Mathf.InverseLerp(Arrive, 1, u));

        /// <summary>Folga entre a peça e a mesa a meio da volta, em metros.</summary>
        const float Hop = 0.04f;
        PartShape tippedFor;
        float tippedBy;
        /// <summary>Quanto a peça desce abaixo do meio dela em cada momento da volta, e para onde esse meio vai parar no fim.</summary>
        float[] below;
        Vector3 aside;

        /// <summary>Quanto o meio da peça sai do sítio enquanto roda. O ponto mais baixo fica sempre acima da mesa, e no fim ela
        /// está pousada como vai ficar, mesmo que tenha outra altura.</summary>
        Vector3 Carry(PartShape s, float u)
        {
            Tip(s);
            float turn = Turned(u);
            if (step.axis == 1) return Vector3.up * ((s.size.magnitude - s.size.y) * 0.5f * S * Bell(u)) + aside * turn;
            float at = turn * (below.Length - 1);
            int i = Mathf.Min((int)at, below.Length - 2);
            return Vector3.up * ((Mathf.Lerp(below[i], below[i + 1], at - i) - s.size.y * 0.5f) * S + Hop * Bell(u)) + aside * turn;
        }

        void Tip(PartShape s)
        {
            if (s == tippedFor && step.angle == tippedBy) return;
            (tippedFor, tippedBy) = (s, step.angle);
            int n = step.axis == 1 ? 1 : Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(step.angle) / 5));
            below = new float[n + 1];
            var to = Quaternion.AngleAxis(step.angle, Axis(step.axis));
            Vector3 min = Vector3.one * 1e9f, max = -min;
            var rows = new Vector2[n + 1];
            for (int i = 0; i <= n; i++) rows[i] = new Vector2(Mathf.Sin(step.angle * i / n * Mathf.Deg2Rad), Mathf.Cos(step.angle * i / n * Mathf.Deg2Rad));
            foreach (var p in s.polys)
                foreach (var v in p.v)
                {
                    var at = v.ToVector3();
                    if (step.axis != 1)
                    {
                        // A altura do ponto a rodar à volta de X ou de Z.
                        float side = step.axis == 0 ? -at.z : at.x;
                        for (int i = 0; i <= n; i++) below[i] = Mathf.Max(below[i], -(side * rows[i].x + at.y * rows[i].y));
                    }
                    at = to * at;
                    (min, max) = (Vector3.Min(min, at), Vector3.Max(max, at));
                }
            aside = (min + max) * -0.5f * S;
            aside.y = 0;
        }

        /// <summary>Entre estes momentos a fresa anda a cortar.</summary>
        const float MillStart = 0.2f, MillEnd = 0.8f;
        float Start => step.Far ? 0.34f : MillStart;
        PartShape millFor;
        /// <summary>As medidas do passo mudaram (na Oficina): o caminho da fresa faz-se outra vez.</summary>
        public void Changed() { millFor = null; oven?.Changed(); }

        /// <summary>Só no passo Molde: o forno a trabalhar.</summary>
        internal Oven oven;

        /// <summary>Passagens que a fresa já fez neste momento do passo, contando todos os lados e a parte da que vai a meio.</summary>
        public float Milled(float u)
        {
            if (step.type == ToolType.Broca) return Drilled(u, drillGap);
            float whole = Mathf.InverseLerp(Start, MillEnd, u);
            int n = Mill.Copies(step), cut = 0, passes = Mill.Passes(step);
            if (step.Turns)
            {
                cut = Mathf.Min((int)(whole * n), n - 1);
                whole = Mathf.InverseLerp(0, 0.74f, whole * n - cut);
            }
            float x = whole * passes;
            int pass = Mathf.Min((int)x, passes - 1);
            // No princípio de cada passagem a ponta ainda está a descer.
            return cut * passes + pass + Mathf.InverseLerp(0.1f, 1, x - pass);
        }

        Mill.Frame[] millFrames;
        Mill.Route[] millRoutes;

        // ---------- Lixa ----------

        /// <summary>Entre estes momentos a lixa anda pela peça.</summary>
        const float SandStart = 0.1f, SandEnd = 0.93f;
        PartShape sandFor;
        /// <summary>Não há nada para lixar: a ponta chega, espera, e deixa passar a peça.</summary>
        bool sandIdle;
        bool rubbing;
        Sanding.Rub rub;
        int rubbed = -1;
        Sanding.Key SandAt(PartShape shape, float u) => Sanding.Path.For(shape, step.faces, rub).At(sandIdle ? 0 : Mathf.InverseLerp(SandStart, SandEnd, u));
        /// <summary>A peça já sem rebarba até onde a lima passou.</summary>
        public static PartShape Deburred(PartShape shape, float u) => Deburring.Path.For(shape).Now(Mathf.InverseLerp(SandStart, SandEnd, u));
        /// <summary>A peça já lisa até onde a lixa passou.</summary>
        public PartShape Sanded(PartShape shape, float u) => Sanding.Path.For(shape, step.faces, rub).Now(Mathf.InverseLerp(SandStart, SandEnd, u));
        /// <summary>Se é altura de sair mais pó.</summary>
        public bool Rubs(float u)
        {
            int n = rubbing ? (int)(u * 50) : -1;
            bool yes = n >= 0 && n != rubbed;
            rubbed = n;
            return yes;
        }

        /// <summary>Momento do passo em que a forma muda.</summary>
        public static float SwapAt(ToolType t) => t switch
        {
            ToolType.Lamina => 0.8f, ToolType.Fresa => MillEnd + 0.02f, ToolType.Broca => DrillEnd + 0.01f, ToolType.Rotador => 1f, ToolType.Torno => 0.55f, ToolType.Enrolar => WindB + 0.005f, ToolType.Lixa or ToolType.Polir or ToolType.Rebarbar => SandEnd, ToolType.Dobrar => FoldEnd, _ => 0.5f
        };

        /// <summary>Anima a própria peça antes da troca: rodar ou esmagar.</summary>
        public void DeformPart(PartItem item, PartShape shape, float u, out Vector3 localPos, out Quaternion localRot)
        {
            localPos = Center(shape);
            localRot = Quaternion.identity;
            if (step.type == ToolType.Rotador)
            {
                localPos += Carry(shape, u);
                localRot = Quaternion.AngleAxis(step.angle * Turned(u), Axis(step.axis));
            }
            else if (step.type is ToolType.Torno or ToolType.Enrolar)
            {
                landing = item.Shape;
                var (at, tilt, spin) = Held(shape, u);
                localPos = at;
                localRot = tilt * Quaternion.AngleAxis(spin, Axis(step.axis));
            }
            else if (step.type == ToolType.Dobrar) Folded(shape, u, ref localPos, ref localRot);
            else if (step.Rubs)
            {
                var k = SandAt(shape, u);
                localPos += Vector3.up * k.lift * S;
                localRot = Quaternion.Euler(0, k.angle, 0);
            }
            else if (step.Turns)
            {
                var (lift, angle) = Indexed(u);
                localPos += Vector3.up * lift;
                localRot = Quaternion.Euler(0, angle, 0);
            }
            else if (step.type == ToolType.Prensa)
            {
                float h = shape.size.y * S;
                float k = Mathf.Clamp((PlateHeight(shape, u) - BeltPath.Top) / h, Squash(shape), 1), w = 1 / Mathf.Sqrt(k);
                item.t.localScale = new Vector3(w, k, w) * S;
                localPos.y = BeltPath.Top + h * 0.5f * k;
            }
        }
    }
}
