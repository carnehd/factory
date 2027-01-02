using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Zona de testes da linha realista, sem o resto da fábrica (Factory.exe -tapete-real). Uma empilhadora leva barrotes à
    /// estação de entrada, e um tapete com um canto leva-os à máquina, que os corta ao meio. As metades são pintadas na cabine, com a tinta que vem dos
    /// tanques pela misturadora, e seguem para o controlo final, que tem três saídas: vender, stock e erradas. Ao lado fica
    /// o armazém, com uma carga de cada matéria-prima. Um botão compara com o que o jogo tem.
    /// </summary>
    public sealed class RealBeltBench
    {
        public static readonly Vector3 Stage = new Vector3(0, 0, -2000);
        const float W = 28.5f, D = 37;
        /// <summary>Meio do pavilhão, em x: a linha fica à esquerda e o armazém à direita.</summary>
        const float MidX = 5.25f, Left = MidX - W / 2;
        /// <summary>Meio do pavilhão, em z: a linha anda quase toda para -Z, e para lá dela fica o pátio das empilhadoras.</summary>
        const float Mid = -10.5f;
        /// <summary>O chão todo, com o canto em Stage.</summary>
        public static readonly Rect Room = new Rect(Left, Mid - D / 2, W, D);
        /// <summary>Camada das paredes que faltam: só servem para o metal ter o que refletir.</summary>
        const int Unseen = 29;

        public enum View { Entrada, Empilhadora, Pintura, Tanques, Misturadora, Controlo, Validação, Cruzamento, Forno, Molde, Máquina, Serra, Braço, Foto, Perto, Geral, Paredes, Estantes, Madeira, Ferro, Alumínio, Areia, Cobre, Plástico, Tinta }
        static readonly string[] ViewNames = { "Entrada", "Empilhadora", "Pintura", "Tanques", "Misturadora", "Controlo", "Validação", "Cruzamento", "Forno", "Molde", "Máquina", "Serra", "Braço", "Tapete", "Rolo", "Geral", "Paredes", "Todas", "Madeira", "Ferro", "Alumínio", "Areia", "Cobre", "Plástico", "Tinta" };

        /// <summary>Barrote, ou metade dele. s é o meio da peça no percurso todo: tapete, mesa da máquina e tapete.</summary>
        sealed class Plank
        {
            public Transform t;
            public float s, half;
            public GameObject whole;
            public Mesh raw;
            /// <summary>Durante o corte: as duas metades e a fita de madeira que o disco ainda não comeu.</summary>
            public Transform front, back, rest;
            public bool done, held;
            /// <summary>Saída de cada metade e o que o controlo já viu dela. Uma metade com saída "errada" tem o canto partido.</summary>
            public int exit, exit2;
            public bool seen, passed, aside, bad;
            /// <summary>Velocidade, e quanto já andou para o lado a partir do meio do cruzamento.</summary>
            public float v, d;
            /// <summary>A madeira de uma metade, a tinta por cima dela, e se já está toda pintada.</summary>
            public Transform wood;
            public MeshRenderer coat;
            public bool painted;
            /// <summary>Cor com que foi pintada, ou está a ser (ver Paints).</summary>
            public int color = -1;
        }

        /// <summary>Metade da largura e da altura dos barrotes, e do rasgo do disco.</summary>
        const float Wide = 0.075f, Tall = 0.085f, Kerf = 0.0021f;
        readonly Game game;
        Transform stage, props;
        GameObject old;
        RealBelt belt, after, last;
        RealSupply<Plank> supply;
        /// <summary>Saídas do controlo, pela ordem de RealControl: vender, stock e erradas.</summary>
        readonly RealBelt[] exits = new RealBelt[3];
        RealSaw saw;
        RealControl control;
        RealBooth booth;
        RealMixer mixer;
        RealTanks tanks;
        RealStore store;
        FurnaceBench bake;
        /// <summary>O forno de vidro, que trabalha à parte da linha.</summary>
        public FurnaceBench Bake => bake;
        /// <summary>Está-se a ver o forno, ou a conduzir e a andar, e por isso que painel fica à direita.</summary>
        bool baking, quiet;
        public RealStore Store => store;
        DriveBench drive;
        public DriveBench Drive => drive;
        WalkBench walk;
        /// <summary>Andar a pé pelo pavilhão.</summary>
        public WalkBench Walk => walk;
        VisualElement side;
        RobotArm oldArm;
        ToolVisual oldTool;
        PartShape oldPart;
        Transform near;
        /// <summary>Cada tipo de parede, ao fundo e à frente. O primeiro é a parede que o mapa já tinha.</summary>
        readonly List<GameObject> back = new List<GameObject>(), front = new List<GameObject>();
        MeshRenderer[] nearParts;
        bool nearSeen = true;
        GameObject lamps, ground;
        LightBench light;
        public LightBench Light => light;
        DecorBench decor;
        public DecorBench Decor => decor;
        ServiceBench service;
        /// <summary>O braço em manutenção, que se abre com o rato.</summary>
        public ServiceBench Service => service;
        DrillBench drills;
        /// <summary>As brocas novas, com o engenho de furar.</summary>
        public DrillBench Drills => drills;
        ReachBench reach;
        public ReachBench Reach => reach;
        CrossBench cross;
        public CrossBench Cross => cross;
        GarageBench garage;
        public GarageBench Garage => garage;
        PrepBench prep;
        public PrepBench Prep => prep;
        VisionBench vision;
        public VisionBench Vision => vision;
        GlassBench glass;
        public GlassBench Glass => glass;
        RotateBench rotate;
        /// <summary>Rodar peças com setas à volta.</summary>
        public RotateBench Rotate => rotate;
        HallOutside outside;
        public HallOutside Outside => outside;
        public static readonly string[] WallNames = { "Antiga", "Antracite", "Chapa", "Tijolo", "Betão", "Blocos", "Preta" };
        public int Wall { get; private set; }
        public Transform Back => back[Wall].transform;
        FloorMirror mirror;
        public FloorMirror Mirror => mirror;
        ReflectionProbe probe;
        readonly List<Vector2Int> cells = new List<Vector2Int>(), cells2 = new List<Vector2Int>();
        readonly List<Plank> planks = new List<Plank>();
        readonly float[] hold = new float[3], pace = new float[3];
        float feed, lead, mid, chain, scroll, job = -1, push = -1, paint = -1;
        Plank pushed, wet;
        /// <summary>Tinta que está na misturadora, e a que está no tubo e na cabine.</summary>
        RealInk mixed, sent;
        int[] recipe = { 1, 1, 0, 0, 0 };
        float brew = -1;
        PaintPanel paints;
        int made;
        bool running = true;

        VisualElement root;
        Label text;
        Button run;
        readonly List<Button> kindButtons = new List<Button>(), viewButtons = new List<Button>(), wallButtons = new List<Button>();

        public bool ShowsNew { get; private set; }
        public RealBelt Belt => belt;
        public RealBelt After => after;
        public RealBelt Last => last;
        public RealBooth Booth => booth;
        public RealEntry Entry => supply.entry;
        public RealTruck Truck => supply.truck;
        public RealRack Rack => supply.rack;
        /// <summary>Viagens da empilhadora, barrotes na mesa, e se ela está a empurrar ou a puxar.</summary>
        public int Trips => supply.Trips;
        public int OnTable => supply.OnTable;
        public bool Pushing6 => supply.Pushing;
        public bool Pulling6 => supply.Pulling;
        /// <summary>Maior intervalo entre dois barrotes seguidos no tapete: cresce se a entrada atrasar a linha.</summary>
        public float Widest { get; private set; }
        /// <summary>Barrotes inteiros que estão na linha: a ponta da frente e a de trás, no percurso.</summary>
        public IEnumerable<(float front, float back)> Whole { get { foreach (var p in planks) if (!p.done) yield return (p.s + p.half, p.s - p.half); } }
        public RealMixer Mixer => mixer;
        public RealTanks Tanks => tanks;
        /// <summary>Instante da pintura, ou -1, e quantas peças já foram pintadas.</summary>
        public float Painting => paint;
        public int Coats { get; private set; }
        public PaintPanel Panel => paints;
        /// <summary>Cor que chega à cabine, a que a misturadora está a fazer, e em que ponto vai, ou -1.</summary>
        public int Colour { get; private set; } = Paints.Id(1, 1, 0, 0, 0);
        public int Next { get; private set; } = Paints.Id(1, 1, 0, 0, 0);
        public float Brewing => brew;
        /// <summary>Cor da tinta que se vê em cada peça já pintada, e o número da que devia ser.</summary>
        public IEnumerable<(Color seen, int color)> Painted { get { foreach (var p in planks) if (p.painted && p.coat) yield return (p.coat.sharedMaterial.GetColor("_BaseColor"), p.color); } }
        public RealSaw Saw => saw;
        public RealControl Control => control;
        public RealBelt[] Exits => exits;
        /// <summary>Peças entregues em cada saída.</summary>
        public readonly int[] Out = new int[3];
        /// <summary>Parte da peça que o laser já viu, ou -1, e o instante do empurrão.</summary>
        public float Scanned { get; private set; }
        public float Pushing => push;
        public int Cuts { get; private set; }
        /// <summary>Onde o corte fica no percurso todo.</summary>
        float CutS => belt.Length + 0.5f + RealSaw.CutAt;
        /// <summary>Meio do cruzamento, em z e no percurso.</summary>
        const int CrossZ = -8;
        float CrossS => belt.Length + 0.5f - CrossZ;
        /// <summary>Meio da cabine de pintura, em z e no percurso; onde a peça para a ser pintada e onde a corrente acaba.</summary>
        const float BoothZ = -3.5f;
        float BoothS => belt.Length + 0.5f - BoothZ;
        float PaintS => BoothS + RealBooth.Spot;
        float ChainEnd => BoothS + 1;
        public bool Reflected { get; private set; }

        RealBeltBench(Game game) { this.game = game; }

        /// <summary>Monta a zona em vez da fábrica.</summary>
        public static RealBeltBench Start(Game game)
        {
            FactoryGrid.SetSize(FactoryGrid.MinWidth, FactoryGrid.MinHeight);
            game.rig = new CameraRig(Camera.main, Vector3.zero);
            game.rig.cam.cullingMask &= ~(1 << Unseen);
            var panel = game.GetComponent<UIDocument>().rootVisualElement;
            panel.pickingMode = PickingMode.Ignore;
            panel.AddToClassList("root");
            var b = new RealBeltBench(game);
            b.Build();
            b.BuildUi(panel);
            game.rig.EnterShowroom(Stage + new Vector3(MidX, 0, Mid), new Vector3(W / 2, 0, D / 2));
            b.Show(true);
            b.Look(View.Entrada);
            b.Walls(1);
            // Uma opção nova aqui tem de entrar também em LineMap.OldZones: sem ela, -tapete-real abre o mapa da linha.
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-manutencao") >= 0) b.Serve();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-brocas") >= 0) b.Drill();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-alcance") >= 0) b.Reaching();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cruzar") >= 0) b.Crossing();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-garagem") >= 0) b.Garaging();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-preprocessamento") >= 0) b.Preparing();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-inspecao-nova") >= 0) b.Inspecting();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vidro") >= 0) b.Glazing();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-rodar") >= 0) b.Rotating();
            return b;
        }

        void Build()
        {
            stage = new GameObject("Zona do tapete").transform;
            stage.position = Stage;
            props = new GameObject("Pavilhão").transform;
            props.SetParent(stage, false);
            // As paredes ficam ao fundo e à direita, que é para onde se olha.
            var hall = new GameObject("Paredes").transform;
            hall.SetParent(props, false);
            hall.localRotation = Quaternion.Euler(0, 90, 0);
            hall.localPosition = new Vector3(MidX, 0, Mid);
            FloorsBench.Walls(hall, D, W);
            back.Add(hall.GetChild(0).gameObject);
            for (int i = 0; i < RealWall.Names.Length; i++) back.Add(RealWall.Make(hall, i, D, W).gameObject);
            // As outras duas só se mostram com a câmara cá dentro, para não a taparem.
            near = new GameObject("Paredes da frente").transform;
            near.SetParent(props, false);
            near.localRotation = Quaternion.Euler(0, 270, 0);
            near.localPosition = new Vector3(MidX, 0, Mid);
            foreach (var w in back) front.Add(Object.Instantiate(w, near, false));
            nearParts = near.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in nearParts) r.shadowCastingMode = ShadowCastingMode.Off;
            FloorMirror.Roof(props, new Rect(Left, Mid - D / 2, W, D), 6.6f);
            outside = new HallOutside(stage, new Rect(Left, Mid - D / 2, W, D));
            ground = System.Array.Find(FloorFinish.All, f => f.name == "Betão polido").Lay(new Rect(Left, Mid - D / 2, W, D), props);
            mirror = new FloorMirror(game.rig.cam, Stage.y);
            mirror.Set(true);

            var k = new Kit();
            FloorsBench.Mill(k, new Vector3(4.6f, 0, 6.4f), Pal.Blue);
            k.Build("Máquinas", props);
            foreach (var (at, yaw) in new[] { (new Vector3(-0.35f, 0, 6.2f), 4f), (new Vector3(1.15f, 0, 6.3f), -2f), (new Vector3(7.5f, 0, 2.9f), 88f) })
            {
                var l = RealLoad.Make("Madeira", RealLoad.Tábuas, props);
                l.localPosition = at;
                l.localRotation = Quaternion.Euler(0, yaw, 0);
            }

            for (int x = -2; x <= 0; x++) cells.Add(new Vector2Int(x, 3));
            for (int z = 2; z >= 1; z--) cells.Add(new Vector2Int(0, z));
            var cells3 = new List<Vector2Int>();
            for (int z = -1; z >= -2; z--) cells2.Add(new Vector2Int(0, z));
            for (int z = -5; z > CrossZ; z--) cells3.Add(new Vector2Int(0, z));
            belt = new RealBelt(cells, stage);
            after = new RealBelt(cells2, stage);
            last = new RealBelt(cells3, stage, openEnd: true);
            var ways = new[] { new Vector2Int(0, -1), new Vector2Int(1, 0), new Vector2Int(-1, 0) };
            // O jogo ainda não tem pintura: do lado "Atual" o tapete passa a direito pelo sítio da cabine.
            var plain = new List<Vector2Int>();
            for (int z = -1; z > CrossZ; z--) plain.Add(new Vector2Int(0, z));
            var all = new List<List<Vector2Int>> { cells, plain };
            for (int i = 0; i < 3; i++)
            {
                var way = new List<Vector2Int>();
                for (int c = 1; c <= 3; c++) way.Add(new Vector2Int(0, CrossZ) + ways[i] * c);
                exits[i] = new RealBelt(way, stage, openStart: true);
                all.Add(way);
            }
            all[2].Insert(0, new Vector2Int(0, CrossZ));
            control = new RealControl(stage);
            control.t.localPosition = new Vector3(0, 0, CrossZ);
            saw = new RealSaw(stage);
            saw.t.localRotation = Quaternion.Euler(0, 180, 0);
            booth = new RealBooth(stage);
            booth.t.localPosition = new Vector3(0, 0, BoothZ);
            booth.t.localRotation = Quaternion.Euler(0, 180, 0);
            mixer = new RealMixer(stage);
            mixer.t.localPosition = new Vector3(3.7f, 0, -4);
            tanks = new RealTanks(stage, new Vector3(3, 0, -1), mixer.t.localPosition, booth.t.localPosition + booth.t.localRotation * RealBooth.Inlet);
            mixed = new RealInk(mixer.t);
            sent = new RealInk(tanks.t, booth.t);
            mixed.Set(Paints.Of(Colour));
            sent.Set(Paints.Of(Colour));
            booth.Ink = Paints.Of(Colour);
            store = new RealStore(stage);
            bake = new FurnaceBench(stage);
            old = new GameObject("Como é agora");
            old.transform.SetParent(stage, false);
            RealStore.Old(old.transform);
            // A entrada do jogo está nas células 0 e 1, de 6 a 8: aqui fica encostada ao princípio do tapete.
            var dock = new Dock(old.transform);
            dock.go.transform.localPosition += new Vector3(cells[0].x - Dock.Out.x, 0, cells[0].y - Dock.Out.y);
            OldMachine();
            foreach (var cells in all)
            for (int i = 0; i < cells.Count; i++)
            {
                var cell = new GameObject("Célula").transform;
                cell.SetParent(old.transform, false);
                cell.localPosition = new Vector3(cells[i].x, 0, cells[i].y);
                int Way(Vector2Int d) { for (int w = 0; w < 4; w++) if (Dir.Cell(w) == d) return w; return 0; }
                int b = i + 1 < cells.Count ? Way(cells[i + 1] - cells[i]) : Way(cells[i] - cells[i - 1]), a = i > 0 ? Way(cells[i] - cells[i - 1]) : b;
                Conveyor.Build(ConveyorKind.Atual, a, b, cell, Mats.Belt, null);
            }
            for (float s = belt.Length - 0.6f; s > 0.8f; s -= Gap) planks.Add(Raw(s));
            supply = new RealSupply<Plank>(stage, new Vector3(cells[0].x - 1.5f, 0, cells[0].y), 90, () => Raw(0), p => p.t, p => p.half);
            Lines();
            Place();
            decor = new DecorBench(stage, Mid + D / 2, game.rig.cam, Item, Panels);
            service = new ServiceBench(stage, game.rig, Panels);
            drills = new DrillBench(stage, game.rig, Panels);
            reach = new ReachBench(stage, game.rig, Panels);
            cross = new CrossBench(stage, game.rig, Panels);
            garage = new GarageBench(stage, game.rig, Panels);
            prep = new PrepBench(stage, game.rig, outside.shell, Panels);
            vision = new VisionBench(stage, game.rig, Panels);
            glass = new GlassBench(stage, game.rig, Panels);
            rotate = new RotateBench(stage, game.rig, Panels);
            Yard();

            Surround();
            light = new LightBench(props, Room, ground, Check ? null : System.IO.Path.Combine(Application.persistentDataPath, "luz-teste.json"), Picture, Panels);
            LightBench.Casters(stage, 1);
        }

        /// <summary>As seis empilhadoras, no fundo do pavilhão. Batem nas máquinas, e não entram no sítio da outra.</summary>
        void Yard()
        {
            var still = new List<Transform> { supply.entry.t, supply.rack.t, belt.t, after.t, last.t, booth.t, mixer.t, tanks.t, saw.t, control.t, exits[0].t, exits[1].t, exits[2].t };
            still.AddRange(bake.Solid);
            still.AddRange(decor.solid);
            still.AddRange(service.arm.solid);
            still.AddRange(drills.solid);
            still.AddRange(reach.solid);
            still.AddRange(cross.solid);
            still.AddRange(garage.solid);
            foreach (Transform p in props) if (p.name == "Máquinas" || p.name.StartsWith("Madeira")) still.Add(p);
            var yard = new ForkliftYard(stage, Room, store, still, game.GetComponent<UIDocument>().panelSettings);
            int own = yard.walls.Count;
            yard.walls.Add(new ForkliftYard.Slab(new Vector2(-6.4f, 3.6f), new Vector2(1.85f, 2.6f), 0, 0, 3));
            void Quiet(bool on) { side.style.display = on ? DisplayStyle.None : DisplayStyle.Flex; quiet = on; Panels(); }
            drive = new DriveBench(game, stage, yard, Quiet);
            walk = new WalkBench(game, stage, drive, still, supply.truck.t, still.Count, own, Quiet);
        }

        /// <summary>À direita fica o painel das tintas, ou o do forno quando é ele que se está a ver.</summary>
        void Panels()
        {
            bool free = ShowsNew && !quiet && !light.Open && !service.On && !drills.On && !reach.On && !cross.On && !garage.On && !prep.On && !vision.On && !glass.On && !rotate.On;
            paints.Visible(free && !baking && !decor.Open);
            bake.Panel.Visible(free && baking && !decor.Open);
            decor.Visible(free && decor.Open);
            light.Visible(!quiet && light.Open);
            service.Visible(service.On);
            drills.Visible(drills.On);
            reach.Visible(reach.On);
            cross.Visible(cross.On);
            garage.Visible(garage.On);
            prep.Visible(prep.On);
            vision.Visible(vision.On);
            glass.Visible(glass.On);
            rotate.Visible(rotate.On);
        }

        /// <summary>A máquina que o jogo tem agora, no mesmo sítio.</summary>
        void OldMachine()
        {
            var t = new GameObject("Máquina atual").transform;
            t.SetParent(old.transform, false);
            t.localRotation = Quaternion.Euler(0, 180, 0);
            var step = new ToolStep { type = ToolType.Lamina, offcut = Offcut.Saida1, tilt = 90, yaw = 90 };
            var bp = new MachineBlueprint { name = "Corte ao meio", steps = { step } };
            MachineModel.Body(bp, t);
            oldArm = RobotArm.For(bp, t);
            oldTool = new ToolVisual(step, t);
            oldPart = PartShape.Raw(new RawKind(RawForm.Barra, Substance.Madeira));
        }

        /// <summary>Distância entre barrotes.</summary>
        const float Gap = 2.6f;

        Plank Raw(float s)
        {
            int kind = made % 3, i = made++ % 7;
            var one = new Kit();
            float length = 0.64f + i * 37 % 5 * 0.03f;
            // O bocado de tronco depende de quantas caixas já há no modelo: estas ficam lá dentro, escondidas.
            for (int h = 0; h < i; h++) one.Box(new Vector3(0, Tall / 2, 0), Vector3.one * 0.01f, Pal.WoodLight);
            one.Box(new Vector3(0, Tall / 2, 0), new Vector3(Wide * 2, Tall, length), Pal.WoodLight, 0.003f);
            var p = new Plank { s = s, half = length / 2, t = new GameObject("Barrote").transform };
            p.t.SetParent(stage, false);
            p.whole = one.Build("Inteiro", p.t);
            p.whole.GetComponent<MeshRenderer>().sharedMaterial = Mats.Sample("RealPine");
            p.raw = p.whole.GetComponent<MeshFilter>().sharedMesh;
            (p.exit, p.exit2) = kind == 0 ? (RealControl.Sell, RealControl.Stock) : kind == 1 ? (RealControl.Wrong, RealControl.Sell) : (RealControl.Stock, RealControl.Sell);
            if (p.bad = p.exit == RealControl.Wrong) p.whole.GetComponent<MeshFilter>().sharedMesh = Broken(p.raw, p.half);
            return p;
        }

        /// <summary>Bocado de um barrote, de z0 a z1 e de x0 a x1. O veio continua de um bocado para o outro.</summary>
        Transform Piece(Plank p, string name, float z0, float z1)
        {
            var mesh = Object.Instantiate(p.raw);
            var v = mesh.vertices;
            var place = new List<Vector3>();
            mesh.GetUVs(1, place);
            for (int i = 0; i < v.Length; i++)
            {
                // As caixas escondidas ficam encolhidas num ponto, dentro do bocado.
                float z = Mathf.Abs(v[i].z) < 0.02f ? (z0 + z1) / 2 : v[i].z > 0 ? z1 - (p.half - v[i].z) : z0 + (v[i].z + p.half);
                place[i] += new Vector3(0, 0, (z - v[i].z) / PartItem.Scale);
                v[i].z = z;
            }
            mesh.vertices = v;
            mesh.SetUVs(1, place);
            mesh.RecalculateBounds();
            return Kit.Show(name, p.t, mesh, p.whole.GetComponent<MeshRenderer>().sharedMaterials).transform;
        }

        /// <summary>Até onde o canto partido vai, para o lado, para baixo e para trás.</summary>
        static readonly Vector3 Gone = new Vector3(0.1f, 0.21f, 0.15f);

        /// <summary>Cópia de um barrote com o canto da frente partido: um corte às farpas. front = sítio da ponta.</summary>
        static Mesh Broken(Mesh from, float front)
        {
            var (v, n, uv, look, tris) = (from.vertices, from.normals, from.uv, from.colors, from.triangles);
            var place = new List<Vector3>();
            from.GetUVs(1, place);
            float Keep(Vector3 p) => (Wide - p.x) / Gone.x + (Tall - p.y) / Gone.y + (front - p.z) / Gone.z - 1;
            var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var P = new List<Vector3>(); var L = new List<Color>(); var T = new List<int>();
            void Add(Vector3 p, Vector3 normal, Vector2 u, Vector3 at, Color c) { V.Add(p); N.Add(normal); U.Add(u); P.Add(at); L.Add(c); }
            var rim = new List<Vector3>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                int start = V.Count;
                for (int k = 0; k < 3; k++)
                {
                    int a = tris[i + k], b = tris[i + (k + 1) % 3];
                    float ka = Keep(v[a]), kb = Keep(v[b]);
                    if (ka >= 0) Add(v[a], n[a], uv[a], place[a], look[a]);
                    if (ka >= 0 == kb >= 0) continue;
                    float w = ka / (ka - kb);
                    Vector3 cut = Vector3.Lerp(v[a], v[b], w);
                    Add(cut, n[a], uv[a], Vector3.Lerp(place[a], place[b], w), look[a]);
                    if (!rim.Exists(q => (q - cut).sqrMagnitude < 1e-8f)) rim.Add(cut);
                }
                for (int k = start + 1; k + 1 < V.Count; k++) { T.Add(start); T.Add(k); T.Add(k + 1); }
            }
            // O veio segue pelo lado partido. A última caixa do modelo é a que se vê.
            int z = v.Length - 1;
            Vector3 Grain(Vector3 p) => place[z] + new Vector3(p.y - v[z].y, p.x - v[z].x, p.z - v[z].z) / PartItem.Scale;
            void Side(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                Vector3 g = Vector3.Cross((b - a) * 100, (c - a) * 100).normalized;
                if (Vector3.Dot(g, outward) < 0) { g = -g; (b, c) = (c, b); }
                var tone = look[z];
                tone.r = Mathf.Abs(g.z);
                foreach (var p in new[] { a, b, c }) { T.Add(V.Count); Add(p, g, uv[z], Grain(p), tone); }
            }
            Vector3 face = new Vector3(1 / Gone.x, 1 / Gone.y, 1 / Gone.z).normalized, mid = default, x = Vector3.Cross(face, Vector3.up).normalized, y = Vector3.Cross(x, face);
            foreach (var p in rim) mid += p / rim.Count;
            rim.Sort((a, b) => Mathf.Atan2(Vector3.Dot(a - mid, y), Vector3.Dot(a - mid, x)).CompareTo(Mathf.Atan2(Vector3.Dot(b - mid, y), Vector3.Dot(b - mid, x))));
            for (int i = 0; i < rim.Count; i++) Side(mid, rim[i], rim[(i + 1) % rim.Count], face);
            // Farpas ao comprido do veio.
            float Any(float k) => Mathf.Repeat(Mathf.Sin(k * 12.9898f) * 43758.547f, 1);
            for (int i = 0; i < 46; i++)
            {
                Vector3 c = Vector3.Lerp(mid, Vector3.Lerp(rim[i % rim.Count], rim[(i + 1) % rim.Count], Any(i + 0.3f)), Mathf.Sqrt(Any(i + 0.7f)) * 0.93f) - face * 0.002f;
                float wide = 0.003f + Any(i + 1.1f) * 0.005f, reach = 0.01f + Any(i + 1.7f) * Any(i + 2.3f) * 0.05f;
                Vector3 tip = c + new Vector3((Any(i + 3.1f) - 0.5f) * 0.006f, (Any(i + 3.7f) - 0.5f) * 0.004f, Mathf.Min(reach, front - c.z));
                Vector3 a = c + x * wide, b = c - x * wide * 0.5f + y * wide, d = c - x * wide * 0.5f - y * wide;
                foreach (var (e, f) in new[] { (a, b), (b, d), (d, a) }) Side(e, f, tip, (e + f) / 2 - c);
            }
            var mesh = new Mesh { name = "Canto partido" };
            mesh.SetVertices(V);
            mesh.SetNormals(N);
            mesh.SetUVs(0, U);
            mesh.SetUVs(1, P);
            mesh.SetColors(L);
            mesh.SetTriangles(T, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>O disco chegou à madeira: passa a haver duas metades, com uma fita no meio que vai desaparecendo.</summary>
        void Split(Plank p)
        {
            p.front = Piece(p, "Metade da frente", Kerf, p.half);
            p.back = Piece(p, "Metade de trás", -p.half, -Kerf);
            if (p.bad)
            {
                var f = p.front.GetComponent<MeshFilter>();
                var clean = f.sharedMesh;
                f.sharedMesh = Broken(clean, p.half);
                Object.Destroy(clean);
            }
            var fill = new Kit().Box(new Vector3(-0.5f, Tall / 2, 0), new Vector3(1, Tall - 0.006f, Kerf * 2 + 0.001f), Pal.WoodLight);
            p.rest = fill.Build("Por cortar", p.t).transform;
            p.rest.GetComponent<MeshRenderer>().sharedMaterial = Mats.Sample("RealPine");
            p.rest.localPosition = new Vector3(Wide - 0.003f, 0, 0);
            p.whole.SetActive(false);
        }

        /// <summary>Corte acabado: cada metade passa a ser uma peça.</summary>
        void Part(Plank p)
        {
            planks.Remove(p);
            foreach (var (piece, ahead) in new[] { (p.front, true), (p.back, false) })
            {
                var q = new Plank { t = new GameObject("Metade").transform, half = (p.half - Kerf) / 2, done = true, held = true, wood = piece, exit = ahead ? p.exit : p.exit2, bad = ahead && p.bad };
                float mid = (p.half + Kerf) / 2 * (ahead ? 1 : -1);
                q.s = p.s + mid;
                q.t.SetParent(stage, false);
                piece.SetParent(q.t, false);
                piece.localPosition = new Vector3(0, 0, -mid);
                planks.Add(q);
            }
            Kit.DestroyTree(p.t.gameObject);
            if (p.bad) Object.Destroy(p.raw);
            Cuts++;
        }

        /// <summary>Riscas amarelas no chão à volta do sítio onde a empilhadora anda.</summary>
        void Lines()
        {
            const float x0 = -8.2f, x1 = -4.64f, z0 = 1.05f, z1 = 6.2f, w = 0.08f;
            var m = new Mold();
            void Line(float ax, float az, float bx, float bz) => m.Axes(new Vector3((ax + bx) / 2, 0, (az + bz) / 2), Vector3.right, Vector3.forward, Vector3.up).Plate(Mold.Rect(bx - ax + w, bz - az + w, 0), 0, 0.0016f);
            Line(x0, z0, x1, z0);
            Line(x0, z1, x1, z1);
            Line(x0, z0 + w, x0, z1 - w);
            Line(x1, z0 + w, x1, z1 - w);
            m.Show("Riscas", props, Mats.Sample("RealYellow")).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>
        /// Fotografa o pavilhão à volta do tapete, uma só vez, para o metal o refletir. Só nesta fotografia as janelas da
        /// frente e da esquerda têm luz.
        /// </summary>
        void Surround()
        {
            var k = new Kit();
            for (int i = 0; i < 4; i++) k.Box(new Vector3((i - 1.5f) * 4.4f, 3.3f, Mid - D / 2 + 0.3f), new Vector3(2.6f, 1.5f, 0.1f), Pal.GlowWarm);
            for (int i = 0; i < 3; i++) k.Box(new Vector3(Left + 0.3f, 3.3f, Mid + (i - 1) * 5), new Vector3(0.1f, 1.5f, 2.6f), Pal.GlowWarm);
            var g = lamps = k.Build("Só para reflexos", props);
            g.layer = Unseen;
            g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Desligado na qualidade do jogo, porque refaz os reflexos a toda a hora; aqui é só uma vez.
            QualitySettings.realtimeReflectionProbes = true;
            probe = new GameObject("Reflexos").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(stage, false);
            probe.transform.localPosition = new Vector3(-4.6f, 1.7f, -2.6f);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.cullingMask = ~0;
            probe.resolution = 512;
            probe.hdr = true;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.5f, 0.53f, 0.56f);
            probe.nearClipPlane = 0.05f;
            probe.farClipPlane = 60;
            probe.size = Vector3.one * 0.01f;
            probe.importance = 0;
            shot = probe.RenderProbe();
        }

        int shot = -1;

        /// <summary>Volta a fotografar a sala, para os metais refletirem o que lá está agora.</summary>
        void Picture()
        {
            shot = probe.RenderProbe();
            Reflected = false;
        }

        /// <summary>No ensaio as receitas e a luz não ficam em disco.</summary>
        static bool Check => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ensaio-tapete") >= 0;

        /// <summary>Troca as paredes do pavilhão. Os metais voltam a fotografar a sala, para refletirem a parede nova.</summary>
        public void Walls(int which)
        {
            Wall = which;
            for (int i = 0; i < back.Count; i++)
            {
                back[i].SetActive(i == which);
                front[i].SetActive(i == which);
                wallButtons[i].EnableInClassList("on", i == which);
            }
            // As novas já têm janelas dos quatro lados.
            lamps.SetActive(which == 0);
            Picture();
        }

        // ---------- Tábuas ----------

        void Place()
        {
            foreach (var p in planks)
            {
                Vector3 at, fwd;
                if (p.s <= belt.Length) belt.At(p.s, out at, out _, out fwd);
                else (at, fwd) = (new Vector3(p.exit == RealControl.Stock ? p.d : -p.d, 0, belt.Length + 0.5f - p.s), Vector3.back);
                p.t.localPosition = at + Vector3.up * (BeltPath.Top - 0.001f);
                p.t.localRotation = Quaternion.LookRotation(fwd, Vector3.up);
            }
        }

        /// <summary>Anda com os tapetes, a mesa e o braço. Devolve quanto andaram os rolos da mesa.</summary>
        float Work(float dt)
        {
            // O primeiro barrote inteiro para debaixo do disco; o tapete de entrada espera que a mesa fique livre.
            Plank head = null, rear = null, tail = null;
            foreach (var p in planks)
            {
                if (!p.done && (head == null || p.s > head.s)) head = p;
                if (!p.done && (tail == null || p.s < tail.s)) tail = p;
                if (p.done && (rear == null || p.s < rear.s)) rear = p;
            }
            bool busyTable = rear != null && rear.s - rear.half < belt.Length + 1.02f;
            if (head != null && job < 0 && head.s >= CutS - 1e-4f) job = 0;
            bool go = running && job < 0 && !(busyTable && head != null && head.s + head.half > belt.Length - 0.12f);
            float step = 0, left = head != null ? CutS - head.s : 99;
            // Trava antes de chegar ao sítio, em vez de parar de repente.
            feed = Mathf.MoveTowards(feed, go ? Mathf.Min(1.2f, 0.08f + Mathf.Sqrt(Mathf.Max(0, left) * 5)) : 0, dt * 4);
            if (go || feed > 0) step = Mathf.Min(feed * dt, Mathf.Max(0, left));
            if (job >= 0) step = 0;
            foreach (var p in planks) if (!p.done) p.s += step;
            // Até ao princípio do tapete, quem leva o barrote são os rolos da entrada.
            float Entered(Plank p) => RealEntry.Rest + p.half - 1;
            if (supply.Next != null && (tail == null || tail.s > Entered(supply.Next) + Gap))
            {
                var p = supply.Take();
                p.s = Entered(p);
                if (tail != null) Widest = Mathf.Max(Widest, tail.s - p.s);
                planks.Add(p);
                tail = p;
            }
            supply.Tick(running ? dt : 0, step, tail != null ? tail.s - tail.half + 1 : 99);
            float edge = -9;
            foreach (var p in planks) if (!p.done && Mathf.Abs(p.s + 1 - RealEntry.SensorAt) < p.half) edge = Wide;
            supply.entry.Seen(edge);
            belt.Move(step);

            float table = Sort(dt);
            scroll = Mathf.Repeat(scroll + step, 1);
            return table > 0 ? table : step;
        }

        const float BrewSeconds = 6, Empty = 0.22f, Pumped = 0.66f;

        /// <summary>Manda a misturadora fazer outra cor. Uma de cada vez: devolve falso se estiver ocupada ou já for essa.</summary>
        public bool Make(int[] parts)
        {
            int id = Paints.Id(parts);
            if (id < 0 || brew >= 0 || id == Colour) return false;
            (Next, recipe, brew) = (id, Paints.Parts(id), 0);
            return true;
        }

        /// <summary>Despeja a cor que lá estava, deita as partes novas, mistura, e manda pelo tubo até à cabine.</summary>
        void Brew(float dt)
        {
            if (!running) return;
            if (brew >= 0)
            {
                float was = brew;
                brew += dt / BrewSeconds;
                if (was < Empty && brew >= Empty)
                {
                    mixer.Fill(recipe);
                    mixed.Set(Paints.Of(Next));
                }
                mixer.Full = brew < Empty ? 1 - brew / Empty : Mathf.SmoothStep(0, 1, (brew - Empty) / 0.4f);
                if (was < Pumped && brew >= Pumped) sent.Set(Paints.Of(Next), true);
                if (brew >= 1)
                {
                    (brew, Colour) = (-1, Next);
                    booth.Stain(Paints.Of(Colour));
                }
            }
            sent.Tick(dt);
        }

        /// <summary>
        /// Da máquina até ao fim da cabine: o tapete e a corrente levam uma metade para debaixo da pistola, esperam que o
        /// robô a pinte, e seguem. Devolve quanto andaram.
        /// </summary>
        float Coat(float dt, bool blocked)
        {
            Plank next = null;
            foreach (var p in planks) if (p.done && !p.painted && (next == null || p.s > next.s)) next = p;
            if (paint < 0 && next != null && next.s >= PaintS - 1e-4f)
            {
                (paint, wet) = (0, next);
                next.color = Colour;
                booth.Ink = Paints.Of(Colour);
                next.coat = RealBooth.Coat(next.wood, Paints.Of(Colour));
                next.coat.gameObject.SetActive(ShowsNew);
            }
            if (paint >= 0)
            {
                if (running) paint += dt / RealBooth.Seconds;
                booth.Work(Mathf.Min(paint, 1));
                if (wet != null && booth.Spraying) RealBooth.Edge(wet.coat, booth.Gun - RealBooth.Spot - wet.wood.localPosition.z);
                if (wet != null && paint >= RealBooth.Free)
                {
                    RealBooth.Done(wet.coat, wet.color);
                    wet.painted = true;
                    wet = null;
                    Coats++;
                }
                if (paint >= 1) { paint = -1; booth.Work(0); }
            }
            float left = wet != null ? 0 : next != null && !next.painted ? PaintS - next.s : 99;
            mid = wet != null || blocked ? 0 : Mathf.MoveTowards(mid, running ? Mathf.Min(1.2f, 0.08f + Mathf.Sqrt(Mathf.Max(0, left) * 5)) : 0, dt * 4);
            return Mathf.Min(mid * dt, left);
        }

        /// <summary>Da máquina para a frente: o laser vê cada metade, e os rolos ou a pá levam-na para a saída dela.</summary>
        float Sort(float dt)
        {
            Plank next = null, under = null;
            float scan = CrossS - RealControl.ScanAt, table = 0;
            foreach (var p in planks)
            {
                if (!p.done || p.aside) continue;
                if (p.exit != RealControl.Sell && (next == null || p.s > next.s)) next = p;
                float front = p.s + p.half - scan;
                if (front > 0 && !p.seen) { p.seen = true; control.Verdict(-1); }
                if (front > p.half * 2 && !p.passed) { p.passed = true; control.Verdict(p.exit); }
                if (front > 0 && front < p.half * 2) under = p;
            }
            Scanned = -1;
            if (under != null)
            {
                float front = under.s + under.half - scan;
                Scanned = front / (under.half * 2);
                control.Scan(under.bad && front < Gone.z ? Gone.x * (1 - front / Gone.z) - Wide : -Wide, Wide, Tall);
            }
            else control.Scan(0, 0, 0);

            // Uma peça que vai para o lado para no meio do cruzamento, e as outras esperam que a pá acabe.
            if (push < 0 && next != null && next.s >= CrossS - 1e-4f)
            {
                (push, pushed) = (0, next);
                next.aside = true;
                next = null;
            }
            bool busy = push >= 0 && push < RealControl.Free;
            float left = next != null ? CrossS - next.s : 99;
            lead = busy ? 0 : Mathf.MoveTowards(lead, running ? Mathf.Min(1.2f, 0.08f + Mathf.Sqrt(Mathf.Max(0, left) * 5)) : 0, dt * 4);
            float rolled = Mathf.Min(lead * dt, left);
            last.Move(rolled);
            control.Roll(rolled);

            // Uma peça a sair da cabine espera se o tapete a seguir estiver parado.
            bool blocked = false;
            foreach (var p in planks) if (p.painted && p.s < ChainEnd && p.s + p.half > ChainEnd - 0.02f && busy) blocked = true;
            chain = Coat(dt, blocked);
            after.Move(chain);

            // Nas pontas das saídas param até serem levadas.
            var ends = new Plank[3];
            float start = CrossS + RealControl.Edge;
            foreach (var p in planks)
            {
                if (!p.done) continue;
                float far = p.aside ? p.d + Wide - RealControl.Edge : p.s + p.half - start;
                if (far > exits[p.exit].Length - 0.2f) ends[p.exit] = p;
            }
            for (int i = 0; i < 3; i++)
            {
                hold[i] = ends[i] != null ? hold[i] + dt : 0;
                if (hold[i] > 0.9f)
                {
                    planks.Remove(ends[i]);
                    Kit.DestroyTree(ends[i].t.gameObject);
                    Out[i]++;
                    hold[i] = 0;
                }
                pace[i] = Mathf.MoveTowards(pace[i], running && ends[i] == null ? 1.2f : 0, dt * 4);
                exits[i].Move(pace[i] * dt);
            }

            foreach (var p in planks)
            {
                if (!p.done) continue;
                if (p.aside) { if (p.d > 0.45f) p.d += pace[p.exit] * dt; continue; }
                if (p.s > start) { p.s += pace[RealControl.Sell] * dt; continue; }
                // A de trás espera pela da frente, para o ecrã e a pá tratarem de uma de cada vez.
                if (p.held)
                {
                    float ahead = 99;
                    foreach (var q in planks) if (q != p && q.done && !q.aside && q.s > p.s) ahead = Mathf.Min(ahead, q.s - q.half - p.s - p.half);
                    if (ahead < 0.85f) continue;
                    p.held = false;
                }
                p.v = Mathf.Min(p.s < ChainEnd ? mid : lead, p.v + dt * 4);
                p.s += p.v * dt;
                if (!p.painted) p.s = Mathf.Min(p.s, PaintS);
                if (p.exit != RealControl.Sell) p.s = Mathf.Min(p.s, CrossS);
                if (p.s - p.half < belt.Length + 1) table = Mathf.Max(table, p.v * dt);
            }

            if (push >= 0)
            {
                int side = pushed.exit == RealControl.Stock ? 1 : -1;
                if (running) push += dt / RealControl.PushSeconds;
                control.Push(Mathf.Min(push, 1), side);
                if (control.Low && push > 0.3f) pushed.d = Mathf.Max(pushed.d, control.Paddle * side + RealControl.Thick + Wide);
                if (push >= 1) (push, pushed) = (-1, null);
            }
            return table;
        }

        void Cut(float dt, float rolled)
        {
            bool cutting = false;
            if (job >= 0)
            {
                Plank p = null;
                foreach (var q in planks) if (!q.done && (p == null || q.s > p.s)) p = q;
                float was = job;
                if (running) job += dt / RealSaw.Seconds;
                saw.Work(Mathf.Min(job, 1));
                if (p != null && was < RealSaw.Free)
                {
                    if (saw.Front > -Wide && p.front == null) Split(p);
                    if (p.front != null)
                    {
                        float rest = Mathf.Clamp(Wide - 0.003f - saw.Front, 0, Wide * 2 - 0.006f);
                        p.rest.gameObject.SetActive(rest > 0);
                        p.rest.localScale = new Vector3(Mathf.Max(rest, 0.001f), 1, 1);
                        cutting = running && saw.Front - 0.18f < Wide;
                    }
                    if (job >= RealSaw.Free && p.front != null) Part(p);
                }
                if (!ShowsNew) oldTool.Pose(oldPart, Mathf.Clamp01(job), oldArm);
                if (job >= 1) { job = -1; saw.Work(0); }
            }
            else if (!ShowsNew) oldTool.Rest(oldArm, 1);
            saw.Tick(dt, job >= 0 && running, cutting, rolled);
        }

        /// <summary>Milésimos de segundo que a linha leva a calcular, sem contar com o desenho.</summary>
        public float Thinking { get; private set; }
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();

        public void Tick(float dt)
        {
            clock.Restart();
            Advance(dt);
            Thinking = (float)clock.Elapsed.TotalMilliseconds;
        }

        void Advance(float dt)
        {
            if (shot >= 0 && !Reflected && probe.IsFinishedRendering(shot) && probe.realtimeTexture)
            {
                RenderSettings.customReflectionTexture = probe.realtimeTexture;
                RenderSettings.reflectionIntensity = 1;
                Shader.SetGlobalVector("_RoomMin", Stage + new Vector3(Left, 0, Mid - D / 2));
                Shader.SetGlobalVector("_RoomMax", Stage + new Vector3(Left + W, 6.6f, Mid + D / 2));
                Vector4 from = probe.transform.position;
                from.w = 1;
                Shader.SetGlobalVector("_RoomProbe", from);
                Reflected = true;
            }
            long at = clock.ElapsedTicks;
            void Lap(int i) { long now = clock.ElapsedTicks; Laps[i] += (now - at) * 1000f / System.Diagnostics.Stopwatch.Frequency; at = now; }
            float rolled = Work(dt);
            Lap(0);
            Cut(dt, rolled);
            Lap(1);
            Brew(dt);
            paints.Tick(Colour, Next, brew);
            Lap(2);
            foreach (var p in planks) if (p.done && !p.aside && Mathf.Abs(p.s - BoothS) < 2) booth.Pass(p.s - BoothS, p.half, Wide, Tall);
            booth.Tick(dt, paint >= 0, running, chain);
            if (running) mixer.Tick(dt);
            bake.Tick(dt, running);
            Lap(3);
            Mats.Belt.SetTextureOffset("_BaseMap", new Vector2(0, -scroll));
            Place();
            Lap(4);

            bool over = Deaf || PointerOverUi();
            if (!over && UnityEngine.InputSystem.Mouse.current?.leftButton.wasPressedThisFrame == true) paints.Leave();
            drive.Tick(dt, running, over, Deaf);
            walk.Tick(dt);
            decor.Tick();
            light.Tick(Time.unscaledDeltaTime);
            service.Tick(dt, service.fake != null ? false : over, Deaf);
            drills.Tick(dt, over, Deaf);
            reach.Tick(dt, over, Deaf);
            cross.Tick(dt, over, Deaf);
            garage.Tick(dt, over, Deaf);
            prep.Tick(dt, over, Deaf);
            vision.Tick(dt, over, Deaf);
            glass.Tick(dt, over, Deaf);
            rotate.Tick(dt, over, Deaf);
            bool roaming = !drive.Seated && !walk.On && !service.On && !drills.On && !reach.On && !cross.On && !garage.On && !prep.On && !vision.On && !glass.On && !rotate.On;
            outside.Before(game.rig);
            if (!drive.Seated && !walk.On && !service.On && !drills.On && !reach.On && !cross.On && !garage.On && !prep.On && !vision.On && !glass.On && !rotate.On) game.rig.Roam(!over, !Deaf && !paints.Typing, Stage.y + BeltPath.Top);
            outside.After(game.rig, roaming, !over && !Deaf);
            Vector3 eye = game.rig.cam.transform.position - Stage;
            // De fora não se desenham, mas continuam lá para a fotografia dos reflexos.
            bool inside = eye.x > 0.4f + Left && eye.z > 0.4f + Mid - D / 2;
            if (inside != nearSeen)
            {
                nearSeen = inside;
                foreach (var r in nearParts) r.gameObject.layer = inside ? 0 : Unseen;
            }
            mirror.Follow();
            Lap(5);
        }

        /// <summary>Tempo gasto, somado desde o princípio: levar peças, cortar, tintas, cabine, pôr no sítio e câmara.</summary>
        public readonly float[] Laps = new float[6];

        /// <summary>Nos ensaios o rato e o teclado de quem está ao computador não contam.</summary>
        static readonly bool Deaf = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.StartsWith("-ensaio"));

        // ---------- Interface ----------

        public void Show(bool real)
        {
            walk.Leave();
            ShowsNew = real;
            foreach (var p in planks) if (p.coat) p.coat.gameObject.SetActive(real);
            supply.Show(real);
            foreach (var t in new[] { store.t, belt.t, after.t, last.t, booth.t, mixer.t, tanks.t, saw.t, control.t, exits[0].t, exits[1].t, exits[2].t }) t.gameObject.SetActive(real);
            old.SetActive(!real);
            bake.Show(real);
            decor.t.gameObject.SetActive(real && decor.Shown);
            service.arm.t.gameObject.SetActive(real);
            drills.t.gameObject.SetActive(real);
            reach.t.gameObject.SetActive(real);
            cross.t.gameObject.SetActive(real);
            garage.t.gameObject.SetActive(real);
            prep.Show(real);
            vision.Show(real);
            glass.Show(real);
            rotate.t.gameObject.SetActive(real);
            Closed();
            quiet = false;
            Panels();
            drive.Show(real);
            for (int i = 0; i < 2; i++) kindButtons[i].EnableInClassList("on", i == 0 == real);
            text.text = real
                ? "A cor que fizeres à direita pinta as peças seguintes."
                : "O que o jogo usa agora, ainda sem pintura nem controlo.";
        }

        /// <summary>Abre a manutenção do braço: só fica o painel dela.</summary>
        public void Serve()
        {
            Look(View.Geral);
            if (!ShowsNew) Show(true);
            if (light.Open) light.Show(false);
            side.style.display = DisplayStyle.None;
            drive.Bar(false);
            service.Enter();
        }

        /// <summary>Abre as brocas novas: só fica o painel delas.</summary>
        public void Drill()
        {
            Look(View.Geral);
            if (!ShowsNew) Show(true);
            if (light.Open) light.Show(false);
            side.style.display = DisplayStyle.None;
            drive.Bar(false);
            drills.Enter();
        }

        /// <summary>Abre o alcance do braço: o de hoje e o com extensão telescópica.</summary>
        public void Reaching()
        {
            Look(View.Geral);
            if (!ShowsNew) Show(true);
            if (light.Open) light.Show(false);
            side.style.display = DisplayStyle.None;
            drive.Bar(false);
            reach.Enter();
        }

        /// <summary>Abre os três cruzamentos de tapetes: ponte, com vez e prato.</summary>
        public void Crossing()
        {
            Look(View.Geral);
            if (!ShowsNew) Show(true);
            if (light.Open) light.Show(false);
            side.style.display = DisplayStyle.None;
            drive.Bar(false);
            cross.Enter();
        }

        /// <summary>Abre a garagem de casa com as ferramentas de mão.</summary>
        public void Garaging()
        {
            Look(View.Geral);
            if (!ShowsNew) Show(true);
            if (light.Open) light.Show(false);
            side.style.display = DisplayStyle.None;
            drive.Bar(false);
            garage.Enter();
        }

        /// <summary>Abre o anexo de pré-processamento com as nove máquinas.</summary>
        public void Preparing()
        {
            Look(View.Geral);
            if (!ShowsNew) Show(true);
            if (light.Open) light.Show(false);
            side.style.display = DisplayStyle.None;
            drive.Bar(false);
            prep.Enter();
        }

        /// <summary>Abre a inspeção nova, ao lado da de agora.</summary>
        public void Inspecting()
        {
            Look(View.Geral);
            if (!ShowsNew) Show(true);
            if (light.Open) light.Show(false);
            side.style.display = DisplayStyle.None;
            drive.Bar(false);
            vision.Enter();
        }

        /// <summary>Abre o braço com as pontas para vidro: jato de água e broca de diamante.</summary>
        public void Glazing()
        {
            Look(View.Geral);
            if (!ShowsNew) Show(true);
            if (light.Open) light.Show(false);
            side.style.display = DisplayStyle.None;
            drive.Bar(false);
            glass.Enter();
        }

        /// <summary>Abre o rodar com setas: só fica o painel dele.</summary>
        public void Rotating()
        {
            Look(View.Geral);
            if (!ShowsNew) Show(true);
            if (light.Open) light.Show(false);
            side.style.display = DisplayStyle.None;
            drive.Bar(false);
            rotate.Enter();
        }

        /// <summary>Sai do painel da garagem e começa a andar a pé lá dentro.</summary>
        void GarageWalk()
        {
            Look(View.Geral);
            decor.Show(false);
            walk.Enter();
            walk.Put(garage.Inside);
        }

        /// <summary>Sai da manutenção ou das brocas, se lá se estava.</summary>
        void Closed()
        {
            if (!service.On && !drills.On && !reach.On && !cross.On && !garage.On && !prep.On && !vision.On && !glass.On && !rotate.On) return;
            service.Leave();
            drills.Leave();
            reach.Leave();
            cross.Leave();
            garage.Leave();
            prep.Leave();
            vision.Leave();
            glass.Leave();
            rotate.Leave();
            side.style.display = DisplayStyle.Flex;
            drive.Bar(true);
        }

        public void Look(View v)
        {
            Closed();
            walk.Leave();
            if (drive.Seated) drive.Leave();
            drive.Forget();
            // O painel tapa a esquerda do ecrã, por isso aponta-se um pouco para esse lado.
            if (v == View.Entrada) game.rig.ShowFrom(Stage + new Vector3(-3.75f, 0.68f, 2.75f), 6.1f, 42, 24);
            else if (v == View.Empilhadora) game.rig.ShowFrom(Stage + new Vector3(-6f, 0.85f, 4f), 5.6f, -34, 24);
            else if (v == View.Pintura) game.rig.ShowFrom(Stage + new Vector3(0.3f, 0.98f, -3.45f), 4.3f, 68, 12);
            else if (v == View.Tanques) game.rig.ShowFrom(Stage + new Vector3(5f, 1, -1), 7f, -14, 13);
            else if (v == View.Misturadora) game.rig.ShowFrom(Stage + new Vector3(3.3f, 1.2f, -4), 3.3f, -10, 9);
            else if (v == View.Forno) bake.Look(game.rig);
            else if (v == View.Molde) bake.Near(game.rig);
            else if (v == View.Foto) game.rig.ShowFrom(Stage + new Vector3(0, 0.36f, CrossZ - 2.5f), 3.5f, -33, 24);
            else if (v == View.Geral) game.rig.ShowFrom(Stage + new Vector3(1.8f, 0.4f, -2.8f), 18f, -24, 34);
            else if (v == View.Controlo) game.rig.ShowFrom(Stage + new Vector3(0.12f, 0.66f, CrossZ + 0.57f), 4.2f, 155, 21);
            else if (v == View.Validação) game.rig.ShowFrom(Stage + new Vector3(-0.06f, 0.86f, CrossZ + 1.05f), 2.5f, 165, 15);
            else if (v == View.Cruzamento) game.rig.ShowFrom(Stage + new Vector3(-0.12f, 0.5f, CrossZ + 0.02f), 1.75f, -36, 36);
            else if (v == View.Máquina) game.rig.ShowFrom(Stage + new Vector3(0.22f, 0.62f, 0), 3.5f, -38, 20);
            else if (v == View.Serra) game.rig.ShowFrom(Stage + new Vector3(-0.08f, 0.56f, -0.05f), 1.35f, -24, 20);
            else if (v == View.Braço) game.rig.ShowFrom(Stage + new Vector3(0.6f, 0.95f, 0), 2.1f, -58, 12);
            else if (v == View.Perto) game.rig.ShowFrom(Stage + new Vector3(0.28f, 0.3f, CrossZ - 3.3f), 1.65f, -48, 14);
            else if (v == View.Paredes) game.rig.ShowFrom(Stage + new Vector3(14.6f, 2.15f, 7.2f), 7.4f, 24, 4);
            else if (v == View.Estantes) game.rig.ShowFrom(Stage + new Vector3(14.1f, 1.1f, -3.2f), 17.5f, 3, 12);
            else if (v == View.Madeira) Aisle(true, 3.5f, 8, 48);
            else if (v == View.Ferro) Aisle(true, -2.5f, 8, 48);
            else if (v == View.Alumínio) Aisle(true, -8.5f, 8, 132);
            else if (v == View.Areia) Aisle(false, -10, 6.4f);
            else if (v == View.Cobre) Aisle(false, -7, 6.4f);
            else if (v == View.Plástico) Aisle(false, -4, 6.4f);
            else if (v == View.Tinta) Aisle(false, 0.5f, 8, 54);
            baking = v is View.Forno or View.Molde;
            decor.Show(false);
            Panels();
            for (int i = 0; i < viewButtons.Count; i++) viewButtons[i].EnableInClassList("on", i == (int)v);
        }

        /// <summary>Olha para um dos objetos da decoração.</summary>
        public void Item(int i)
        {
            Closed();
            walk.Leave();
            if (drive.Seated) drive.Leave();
            drive.Forget();
            if (!ShowsNew) Show(true);
            if (light.Open) light.Show(false);
            if (!decor.Open) decor.Show(true);
            decor.Look(game.rig, i);
            foreach (var b in viewButtons) b.EnableInClassList("on", false);
        }

        /// <summary>Uma ou duas estantes, vistas do corredor.</summary>
        void Aisle(bool back, float z, float far, float turn = 68) => game.rig.ShowFrom(Stage + new Vector3(back ? RealStore.Back - 0.6f : RealStore.Front + 0.6f, 1.5f, z), far, back ? turn : -turn, 7);

        bool PointerOverUi()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (root.panel == null || mouse == null) return false;
            Vector2 m = mouse.position.ReadValue();
            var hit = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(m.x, Screen.height - m.y)));
            return hit != null && hit != root && hit != root.panel.visualTree;
        }

        void BuildUi(VisualElement root)
        {
            this.root = root;
            var ui = Ui.Box("showroom");
            root.Insert(0, ui);
            var left = Ui.Box("panel", "mat-panel");
            left.Add(Ui.Text("Linha realista", "title"));
            var row = Ui.Box("row", "segment");
            foreach (bool real in new[] { true, false })
            {
                var b = Ui.Button(real ? "Novo" : "Atual", () => Show(real), "small");
                kindButtons.Add(b);
                row.Add(b);
            }
            left.Add(row);
            left.Add(text = Ui.Text("", "muted", "wrap", "mat-sample-text"));
            text.style.minHeight = 0;
            left.Add(row = Ui.Box("row", "segment"));
            row.Add(run = Ui.Button("Parar tudo", () => { running = !running; run.text = running ? "Parar tudo" : "Pôr a andar"; }, "small"));
            var stroll = Ui.Button("Andar a pé", () => { if (!ShowsNew) Show(true); decor.Show(false); walk.Enter(); }, "small", "primary");
            stroll.style.marginTop = stroll.style.marginBottom = 0;
            row.Add(stroll);
            left.Add(Ui.Text("Vista", "section"));
            for (int i = 0; i < ViewNames.Length; i++)
            {
                int n = i;
                if (i == (int)View.Estantes) left.Add(Ui.Text("Estantes", "section"));
                if (i < (int)View.Estantes ? i % 3 == 0 : (i - (int)View.Estantes) % 4 == 0) left.Add(row = Ui.Box("row", "segment", "tight"));
                viewButtons.Add(Ui.Button(ViewNames[i], () => Look((View)n), "small"));
                row.Add(viewButtons[i]);
                if (i == (int)View.Paredes) row.Add(Ui.Button("Manutenção", Serve, "small"));
                if (i == (int)View.Paredes) row.Add(Ui.Button("Brocas", Drill, "small"));
                if (i == (int)View.Paredes) { left.Add(row = Ui.Box("row", "segment", "tight")); row.Add(Ui.Button("Alcance", Reaching, "small")); row.Add(Ui.Button("Cruzar", Crossing, "small")); row.Add(Ui.Button("Garagem", Garaging, "small")); row.Add(Ui.Button("Vidro", Glazing, "small")); }
                if (i == (int)View.Paredes) { left.Add(row = Ui.Box("row", "segment", "tight")); row.Add(Ui.Button("Pré-processamento", Preparing, "small")); row.Add(Ui.Button("Inspeção nova", Inspecting, "small")); row.Add(Ui.Button("Rodar", Rotating, "small")); foreach (var x in row.Children()) x.style.flexBasis = StyleKeyword.Auto; }
            }
            left.Add(Ui.Text("Parede", "section"));
            for (int i = 0; i < WallNames.Length; i++)
            {
                int n = i;
                if (i % 4 == 0) left.Add(row = Ui.Box("row", "segment", "tight"));
                wallButtons.Add(Ui.Button(WallNames[i], () => Walls(n), "small"));
                row.Add(wallButtons[i]);
            }
            left.Add(Ui.Text("Luz", "section"));
            left.Add(light.Switch());
            left.Add(Ui.Text("Decoração", "section"));
            left.Add(decor.Switch());
            left.Add(Ui.Text("Roda do rato aproxima, esquerdo arrasta, direito roda. W A S D, Q e E andam.", "muted", "wrap"));
            left.Add(Ui.Button("Sair", () => Application.Quit(), "mat-exit"));
            ui.Add(side = left);
            drive.BuildUi(ui);
            walk.BuildUi(ui);
            light.BuildUi(ui);
            decor.BuildUi(ui);
            service.BuildUi(ui, () => Look(View.Geral));
            drills.BuildUi(ui, () => Look(View.Geral));
            reach.BuildUi(ui, () => Look(View.Geral));
            cross.BuildUi(ui, () => Look(View.Geral));
            garage.BuildUi(ui, () => Look(View.Geral), GarageWalk);
            prep.BuildUi(ui, () => Look(View.Geral));
            vision.BuildUi(ui, () => Look(View.Geral));
            glass.BuildUi(ui, () => Look(View.Geral));
            rotate.BuildUi(ui, () => Look(View.Geral));
            paints = new PaintPanel(ui, new PaintBook(Check ? null : System.IO.Path.Combine(Application.persistentDataPath, "tintas-teste.json")), recipe, Make);
            bake.BuildUi(ui, Check ? null : System.IO.Path.Combine(Application.persistentDataPath, "maquinas.json"));
        }
    }
}
