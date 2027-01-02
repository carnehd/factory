using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Junta tudo: cria o hangar, corre a simulação e trata do dinheiro e das encomendas.</summary>
    public sealed partial class Game : MonoBehaviour
    {
        public const int StartMoney = 1500;
        /// <summary>Enquanto o jogo se faz, abre sempre com pelo menos isto, para se poder experimentar tudo. Nos ensaios não conta.</summary>
        public const int TrialMoney = 100000000;
        /// <summary>O ensaio disto liga-o. Os outros contam com o dinheiro que lá puseram.</summary>
        public static bool trialMoneyInTests;
        /// <summary>O ensaio das estantes sem fim liga-as.</summary>
        public static bool endlessInTests;
        internal int gifts;
        public const int ScrapPrice = 2;

        public static Game I { get; private set; }

        public FactoryGrid grid;
        public BeltSystem belts;
        public BeltCare care;
        public FloorPlan floors;
        public BlueprintLibrary library;
        /// <summary>As máquinas com estrela, que aparecem na fila.</summary>
        public Favourites favourites;
        public SavedShapes shapes;
        public OrderBook orders;
        public CameraRig rig;
        public BuildController build;
        public Workshop workshop;
        public Showroom showroom;
        public LiftBench liftBench;
        public MaterialsBench materialsBench;
        public FloorsBench floorsBench;
        public RealBeltBench realBeltBench;
        public SoundBench soundBench;
        public LineMap lineMap;
        public Hud hud;
        public Dock dock;
        Delivery delivery;
        public Warehouse warehouse;
        public PartsShelf shelf;
        internal RoomLight room;
        internal PieceShade shade;
        public Transform world;

        /// <summary>No nível Livre nunca acaba.</summary>
        public int Money { get => Levels.Free ? Levels.Endless : purse; internal set => purse = value; }
        int purse = StartMoney;
        public Accounts accounts;
        public Power power;
        public Lines lines;
        public Groups groups;
        public Tubes tubes;
        public Zones zones;
        public int Delivered { get; private set; }
        public int Wrong { get; private set; }
        [System.NonSerialized] public int simSpeed = 1;
        /// <summary>Os ensaios abrem a fábrica parada.</summary>
        internal static int startSpeed = 1;
        /// <summary>Nível que se está a ver e onde se constrói. 0 é o rés do chão.</summary>
        public int ViewLevel { get; private set; }
        float lastWrongToast = -99;

        /// <summary>Tamanho de uma fábrica nova. Os ensaios usam outro, o de quando foram escritos.</summary>
        public static Vector2Int start = new Vector2Int(FactoryGrid.FirstWidth, FactoryGrid.FirstHeight);
        public static readonly Vector2Int testStart = new Vector2Int(FactoryGrid.MinWidth, FactoryGrid.MinHeight);

        /// <summary>Os testes usam outra pasta, para não mexer nas máquinas guardadas do jogador.</summary>
        public static string saveFolder;

        /// <summary>Os ensaios não guardam a fábrica, para começarem sempre do mesmo. Só o ensaio de guardar liga isto.</summary>
        public static bool saveInTests;
        /// <summary>Segundos entre cada vez que se guarda sozinha.</summary>
        public static float SaveEvery = 30;
        SaveFile file;
        float nextSave;

        /// <summary>Os ensaios entram direto, sem menu inicial. Só o do próprio menu liga isto.</summary>
        public static bool menuInTests;
        /// <summary>Está à vista o menu inicial. A fábrica que se vê por trás é a do último jogo, parada.</summary>
        public static bool AtMenu { get; private set; } = true;
        /// <summary>A pasta do jogo aberto, quando há vários.</summary>
        static string playing;
        bool many;
        /// <summary>A pasta onde estão os jogos guardados e as máquinas desenhadas.</summary>
        public string Root { get; private set; }
        /// <summary>O jogo que o Continuar abre, ou null.</summary>
        public SavedGames.Entry LastGame { get; private set; }
        public string StartTrouble { get; private set; }
        string later;
        (Vector3 pivot, float dist, float yaw, float pitch) usual;
        /// <summary>Só se guarda depois de tudo montado, e nunca depois de pedir uma fábrica nova.</summary>
        bool saves;

        /// <summary>Factory.exe -tapetes: abre só o mostruário de tapetes, sem montar a fábrica.</summary>
        public static bool BeltsOnly { get; private set; }
        /// <summary>Factory.exe -elevador: abre só a zona de testes do elevador de peças.</summary>
        public static bool LiftOnly { get; private set; }
        /// <summary>Factory.exe -materiais: abre só a zona de testes das matérias-primas.</summary>
        public static bool MaterialsOnly { get; private set; }
        /// <summary>Factory.exe -chao: abre só a zona de testes dos chãos.</summary>
        public static bool FloorsOnly { get; private set; }

        /// <summary>Factory.exe -mapa-antigo: abre o mapa de testes antigo, com as zonas todas. Também abre com -tapete-real e uma zona ou um ensaio dele.</summary>
        public static bool RealBeltOnly { get; private set; }
        /// <summary>Factory.exe -sons: abre só a zona de testes dos sons das máquinas.</summary>
        public static bool SoundOnly { get; private set; }
        /// <summary>Factory.exe -tapete-real: o mapa de testes, que é agora o da linha de montagem com a caixa da luz. Também abre com -mapa-luz.</summary>
        public static bool LineOnly { get; private set; }

        void Awake()
        {
            // Aqui e não no campo: os objetos da cena nascem antes de os ensaios escolherem a velocidade.
            simSpeed = startSpeed;
            I = this;
            SteadyMouse.Begin();
            Ui.UseFont(GetComponent<UIDocument>().rootVisualElement);
            var args = System.Environment.GetCommandLineArgs();
            FrameLimit.ForPlayer(args);
            LiftOnly = System.Array.IndexOf(args, "-elevador") >= 0;
            BeltsOnly = !LiftOnly && System.Array.IndexOf(args, "-tapetes") >= 0;
            MaterialsOnly = !LiftOnly && !BeltsOnly && System.Array.IndexOf(args, "-materiais") >= 0;
            FloorsOnly = !LiftOnly && !BeltsOnly && !MaterialsOnly && System.Array.IndexOf(args, "-chao") >= 0;
            bool test = !LiftOnly && !BeltsOnly && !MaterialsOnly && !FloorsOnly && System.Array.IndexOf(args, "-tapete-real") >= 0;
            RealBeltOnly = !LiftOnly && !BeltsOnly && !MaterialsOnly && !FloorsOnly && LineMap.Old(args, test);
            SoundOnly = !LiftOnly && !BeltsOnly && !MaterialsOnly && !FloorsOnly && !RealBeltOnly && !test && System.Array.IndexOf(args, "-sons") >= 0;
            LineOnly = !LiftOnly && !BeltsOnly && !MaterialsOnly && !FloorsOnly && !RealBeltOnly && !SoundOnly && (test || System.Array.IndexOf(args, "-mapa-luz") >= 0);
            if (LineOnly)
            {
                Lighting();
                lineMap = LineMap.Start(this);
                return;
            }
            if (SoundOnly)
            {
                Lighting();
                soundBench = SoundBench.Start(this);
                return;
            }
            if (RealBeltOnly)
            {
                Lighting();
                realBeltBench = RealBeltBench.Start(this);
                return;
            }
            if (FloorsOnly)
            {
                Lighting();
                floorsBench = FloorsBench.Start(this);
                return;
            }
            if (MaterialsOnly)
            {
                Lighting();
                materialsBench = MaterialsBench.Start(this);
                return;
            }
            if (BeltsOnly || LiftOnly)
            {
                FactoryGrid.SetSize(FactoryGrid.MinWidth, FactoryGrid.MinHeight);
                Lighting();
                rig = new CameraRig(Camera.main, Vector3.zero);
                var panel = GetComponent<UIDocument>().rootVisualElement;
                panel.pickingMode = PickingMode.Ignore;
                panel.AddToClassList("root");
                if (LiftOnly)
                {
                    liftBench = new LiftBench(this);
                    liftBench.BuildUi(panel);
                    liftBench.Open();
                    return;
                }
                showroom = new Showroom(this);
                showroom.BuildUi(panel);
                showroom.Open();
                return;
            }
            Fx.Clear();
            // O desenho para muitas máquinas está sempre ligado. Com -antes vê-se o de antes.
            Crowd.Ready = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-antes") < 0;
            Crowd.Set(Crowd.Ready, Crowd.Ready, Crowd.Ready, Crowd.Ready && AutoShadows);
            world = new GameObject("Fábrica").transform;
            Floors.Clear();
            grid = new FactoryGrid();
            belts = new BeltSystem(grid);
            senses = new Senses(this);
            flow = new OrderFlow(this);
            care = new BeltCare(this);
            floors = new FloorPlan(world, grid);
#if UNITY_EDITOR
            // Os testes do editor usam uma pasta só deles, nunca as máquinas de quem joga.
            string tests = UnityEditor.SessionState.GetString("Factory.saveFolder", "");
            if (tests != "") { saveFolder = tests; start = testStart; }
#endif
            string folder = saveFolder ?? (Trying ? TryFolder() : Application.persistentDataPath);
            Root = folder;
            many = saveFolder == null ? !Trying || NewLook || Fixing : menuInTests;
            string home = folder;
            if (many)
            {
                StartTrouble = SavedGames.Adopt(folder);
                if (playing == null && trial != null) (AtMenu, playing, trial) = (false, trial, null);
                else if (playing == null) AtMenu = true;
                if (AtMenu) playing = (LastGame = SavedGames.Latest(folder))?.folder;
                home = playing;
            }
            else AtMenu = false;
            if (home != null && (saveFolder == null || saveInTests || many)) file = new SaveFile(home);
            var saved = file?.Read();
            // O edifício monta-se já com o tamanho que a fábrica tinha.
            FactoryGrid.SetLevels(1);
            FactoryGrid.SetSize(start.x, start.y);
            var (exit, way) = (Delivery.Home, 1);
            var (entry, into) = (Dock.Home, 1);
            if (saved != null) { (exit, way) = saved.Shape(); (entry, into) = saved.FirstEntry(); }
            library = new BlueprintLibrary(Path.Combine(folder, "maquinas.json"));
            favourites = new Favourites(Path.Combine(folder, "favoritas.json"));
            shapes = new SavedShapes(Path.Combine(folder, "formas.json"));
            Levels.Now = saved != null ? (Hardness)Mathf.Clamp(saved.difficulty, 0, Levels.All.Length - 1) : Levels.next;
            Levels.next = Hardness.Normal;
            if (saved == null) purse = Levels.Money(Levels.Now);
            Setup.Apply();
            orders = new OrderBook(System.Environment.TickCount);
            library.ToCentimetres(orders);

            Hangar.Kind = saved != null ? Mathf.Clamp(saved.wall, 0, Hangar.Kinds.Length - 1) : 0;
            Hangar.Build(world);
            floors.Fit();
            dock = new Dock(world, entry, into);
            grid.Add(dock);
            grid.Add(delivery = new Delivery(world, exit, way));
            warehouse = new Warehouse(world, grid, dock);
            accounts = new Accounts(this);
            power = new Power(this);
            lines = new Lines(this);
            groups = new Groups(this);
            tubes = new Tubes(this);
            zones = new Zones(this);
            shelf = new PartsShelf(world);
            Lighting();
            room = new RoomLight(world);
            shade = new PieceShade(world);
            storeRoom = new StoreRoom(this, world);

            rig = new CameraRig(Camera.main, Workshop.Stage + Vector3.up * 0.45f);
            build = new BuildController(this);
            var root = GetComponent<UIDocument>().rootVisualElement;
            workshop = new Workshop(this);
            hud = new Hud(this, root);
            workshop.BuildUi(root);
            showroom = new Showroom(this);
            showroom.BuildUi(root);
            // W, A, S, D e as setas são da câmara: sem isto o Unity salta com elas para a primeira caixa de texto e escreve lá.
            root.panel.visualTree.RegisterCallback<NavigationMoveEvent>(e => { e.StopPropagation(); root.focusController?.IgnoreEvent(e); }, TrickleDown.TrickleDown);
            Resume(saved);
            orders.BringLantern();
            // Com "-teste -dinheiro -200" começa-se com esse valor.
            var args2 = System.Environment.GetCommandLineArgs();
            int put = System.Array.IndexOf(args2, "-dinheiro");
            if (Trying && put >= 0 && put + 1 < args2.Length && int.TryParse(args2[put + 1], out int n)) Money = n;
            else if (TrialPurse) Money = Mathf.Max(Money, TrialMoney);
            if (!AtMenu) EndlessGift();
            // Um jogo novo aparece logo na lista.
            if (saves && many && saved == null) Save(true);
            if (InspectorTrial.On) InspectorTrial.Begin(this);
            if (SandTrial.On) SandTrial.Begin(this);
            if (QueueTrial.On) QueueTrial.Begin(this);
            if (SketchTrial.On) SketchTrial.Begin(this);
            if (GlassTrial.On) GlassTrial.Begin(this);
            if (ColdTrial.On) ColdTrial.Begin(this);
            if (ShineTrial.On) ShineTrial.Begin(this);
            if (BendTrial.On) BendTrial.Begin(this);
            if (ClawTrial.On) ClawTrial.Begin(this);
            if (OvenTrial.On) OvenTrial.Begin(this);
            if (StrollTrial.On) StrollTrial.Begin(this);
            if (VatTrial.On) VatTrial.Begin(this);
            if (CrossTrial.On) CrossTrial.Begin(this);
            if (ReachTrial.On) ReachTrial.Begin(this);
            if (CheckerTrial.On) CheckerTrial.Begin(this);
            if (CareTrial.On) CareTrial.Begin(this);
            if (CrowdTrial.On) CrowdTrial.Begin(this);
            if (ThousandTrial.On) ThousandTrial.Begin(this);
            if (LiftTrial.On) LiftTrial.Begin(this);
            if (SorterMap.On) SorterMap.Begin(this);
        }

        // ---------- Guardar ----------

        /// <summary>Factory.exe -teste: joga-se numa cópia da fábrica, para experimentar uma versão sem mexer na que se guarda.</summary>
        static bool Trying => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-teste") >= 0 || Fixing || NewLook || Lantern.On || ShapesTower.On || InspectorTrial.On || SandTrial.On || SketchTrial.On || QueueTrial.On || GlassTrial.On || ColdTrial.On || ShineTrial.On || BendTrial.On || ClawTrial.On || OvenTrial.On || StrollTrial.On || VatTrial.On || CrossTrial.On || ReachTrial.On || CheckerTrial.On || CareTrial.On || CrowdTrial.On || ThousandTrial.On || LiftTrial.On || SorterMap.On;

        /// <summary>Factory.exe -layout: o ecrã de jogo novo, numa cópia da fábrica.</summary>
        static bool NewLook => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-layout") >= 0;

        /// <summary>Factory.exe -correcoes: uma cópia da fábrica tal como está agora, tirada de novo de cada vez que se abre. O que lá se jogou depois fica.</summary>
        static bool Fixing => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-correcoes") >= 0;

        /// <summary>Nas correções: a cópia do último jogo, que se abre logo.</summary>
        static string trial;
        static bool copied;

        static string TryFolder()
        {
            string to = Path.Combine(Application.persistentDataPath, Fixing ? "teste-correcoes" : SorterMap.On ? "teste-separador" : ShapesTower.On ? "teste-formas" : LiftTrial.On ? LiftTrial.Folder : ThousandTrial.On ? "teste-mil" : CrowdTrial.On ? "teste-linha" : CareTrial.On ? "teste-desgaste" : CheckerTrial.On ? CheckerTrial.Page ? "teste-pagina" : "teste-controlo" : ReachTrial.On ? "teste-extensao" : CrossTrial.On ? "teste-cruzar-2" : VatTrial.On ? "teste-tinta" : StrollTrial.On ? "teste-andar" : OvenTrial.On ? "teste-forno-2" : ClawTrial.On ? "teste-garras" : BendTrial.On ? "teste-dobrar" : ShineTrial.On ? "teste-polir" : ColdTrial.On ? "teste-vidro-frio" : GlassTrial.On ? "teste-vidro-2" : QueueTrial.On ? "teste-fila" : SketchTrial.On ? "teste-desenho" : SandTrial.On ? "teste-lixa" : InspectorTrial.Again ? "teste-centimetros" : InspectorTrial.On ? "teste-inspecao" : Lantern.On ? "teste-lampiao" : NewLook ? "teste-layout" : "teste");
            if (Directory.Exists(to) && !Fixing) return to;
            Directory.CreateDirectory(to);
            if (Fixing && SavedGames.All(Application.persistentDataPath).Count > 0)
            {
                // Uma cópia de todos os jogos, uma vez por cada arranque: as originais só se leem.
                if (copied) return to;
                copied = true;
                trial = SavedGames.CopyAll(Application.persistentDataPath, to);
                foreach (string f in new[] { "maquinas.json", "favoritas.json", "formas.json" })
                    if (File.Exists(Path.Combine(Application.persistentDataPath, f))) File.Copy(Path.Combine(Application.persistentDataPath, f), Path.Combine(to, f), true);
                return to;
            }
            if (ThousandTrial.On) { ThousandTrial.Copy(to); return to; }
            // Esta começa vazia, para montar a linha de experiência.
            if (InspectorTrial.On && !InspectorTrial.Again || SandTrial.On || SketchTrial.On || QueueTrial.On || GlassTrial.On || OvenTrial.On || VatTrial.On || CrossTrial.On || ReachTrial.On || CheckerTrial.On || CareTrial.On || CrowdTrial.On || LiftTrial.On || SorterMap.On) return to;
            string origin = InspectorTrial.Again ? Path.Combine(Application.persistentDataPath, "teste-inspecao") : Application.persistentDataPath;
            InspectorTrial.copied = InspectorTrial.Again;
            foreach (string f in new[] { "fabrica.json", "maquinas.json", "favoritas.json", "formas.json" })
            {
                // Com vários jogos, experimenta-se com o último.
                string from = Path.Combine(f == "fabrica.json" && SavedGames.Latest(origin) is SavedGames.Entry last ? last.folder : origin, f);
                if (File.Exists(from)) File.Copy(from, Path.Combine(to, f), true);
            }
            return to;
        }

        void Resume(FactoryData saved)
        {
            string say = file?.Trouble ?? file?.Refusal;
            if (saved != null)
            {
                int lost = saved.Into(this);
                Money = saved.money;
                gifts = saved.gifts;
                Delivered = saved.delivered;
                Wrong = saved.wrong;
                Floors.Build(world, grid);
                floors.Fit();
                RefreshBelts();
                saved.flow?.Into(this);
                ShowLevel(saved.level);
                hud.RefreshRaw();
                hud.ShowHelp(false);
                if (lost > 0)
                {
                    file.KeepOriginal();
                    say ??= $"{(lost == 1 ? "Uma coisa da fábrica guardada não deu" : lost + " coisas da fábrica guardada não deram")} para repor. Ficou uma cópia do ficheiro.";
                }
            }
            if (say != null && !AtMenu) hud.Toast(say, true);
            later = AtMenu ? say : null;
            nextSave = Time.unscaledTime + SaveEvery;
            openedAt = Time.unscaledTime;
            saves = file != null && !AtMenu;
            if (AtMenu) OpenStart();
        }

        /// <summary>Guarda já. Com wait só volta depois de estar no disco.</summary>
        public void Save(bool wait = false)
        {
            if (!saves) return;
            nextSave = Time.unscaledTime + SaveEvery;
            file.Write(FactoryData.From(this), wait);
        }

        void TickSave()
        {
            if (!saves) return;
            bool fine = file.Failed == null;
            file.Settle();
            if (fine && file.Failed != null) hud.Toast("Não consegui guardar a fábrica. Volto a tentar daqui a pouco.", true);
            if (Time.unscaledTime >= nextSave) Save();
        }

        /// <summary>Quando foi guardada, para o menu. Só vale com SaveTrouble a null.</summary>
        public string SaveStatus
        {
            get
            {
                if (file == null) return "neste modo não se guarda";
                if (file.SavedAt < 0) return "guarda-se sozinha";
                int s = Mathf.Max(0, Mathf.FloorToInt(Time.unscaledTime - file.SavedAt));
                return "guardada " + (s < 10 ? "agora mesmo" : s < 60 ? "há menos de 1 minuto" : s < 120 ? "há 1 minuto" : $"há {s / 60} minutos");
            }
        }

        /// <summary>Porque a fábrica não está guardada, ou null se está tudo bem.</summary>
        public string SaveTrouble => file == null ? null : file.Refusal?.TrimEnd('.') ?? (file.Failed != null ? "Não consegui guardar" : null);
        public bool CanSave => file != null;
        /// <summary>Segundos desde que ficou guardada ou, se ainda não ficou, desde que se abriu.</summary>
        public float SinceSave => Time.unscaledTime - (file != null && file.SavedAt >= 0 ? file.SavedAt : openedAt);
        float openedAt;

        /// <summary>A pasta do jogo aberto, e o nome dele.</summary>
        public string Playing => many ? playing : null;
        public string GameName => many && playing != null ? "Fábrica " + Path.GetFileName(playing) : "Fábrica";

        /// <summary>Fecha o jogo. Os ensaios trocam-na, para não acabarem a meio.</summary>
        public static System.Action quit = Application.Quit;

        // ---------- Menu inicial ----------

        void OpenStart()
        {
            usual = rig.Factory;
            var seen = grid.entities.Find(e => e is Machine) ?? grid.entities.Find(e => e is Belt) ?? (Entity)dock;
            menuAt = FactoryGrid.World(seen.cells[0]);
            hud.ShowStart(true);
        }

        Vector3 menuAt;
        void TickStart()
        {
            // Dá a volta muito devagar, com o que se vê à direita dos botões.
            float yaw = 32 + 14 * Mathf.Sin(Time.unscaledTime * 0.05f);
            rig.LookAt(menuAt + Quaternion.Euler(0, yaw, 0) * new Vector3(-2.6f, 0.6f, 1.2f), 11, yaw, 24);
            rig.Tick(false, false);
            room.Tick();
            storeRoom.Tick();
            floors.Reflect(rig.cam, ViewLevel, Reflections);
            belts.Show(0);
            warehouse.Show(0);
            senses.Show(0);
            hud.TickStart();
        }

        /// <summary>O último jogo já está montado por trás do menu: é só começar a andar.</summary>
        public void Continue()
        {
            if (!AtMenu || LastGame == null) return;
            AtMenu = false;
            EndlessGift();
            rig.LookAt(usual.pivot, usual.dist, usual.yaw, usual.pitch);
            hud.ShowStart(false);
            if (later != null) hud.Toast(later, true);
            nextSave = Time.unscaledTime + SaveEvery;
            openedAt = Time.unscaledTime;
            saves = file != null;
        }

        public bool NewGame(Hardness level = Hardness.Normal)
        {
            try
            {
                Levels.next = level;
                if (Change(SavedGames.Create(Root))) return true;
                Levels.next = Hardness.Normal;
                return false;
            }
            catch (System.Exception e) { Levels.next = Hardness.Normal; Debug.LogWarning("Não consegui criar o jogo novo: " + e.Message); return false; }
        }

        public bool LoadGame(string folder, bool anyway = false) => Change(folder, anyway);

        /// <summary>Por agora todas as fábricas abrem com muito dinheiro, para se testar o jogo.</summary>
        internal bool TrialPurse => saveFolder == null ? !Application.isEditor : trialMoneyInTests;

        /// <summary>Guarda o jogo e volta ao menu inicial.</summary>
        public void ToStart(bool anyway = false)
        {
            if (!many) return;
            if (!Change(null, anyway)) hud.Toast("Não consegui guardar a fábrica, por isso não saí dela.", true);
        }

        /// <summary>Há vários jogos: não é um ensaio nem uma experiência.</summary>
        public bool ManyGames => many;

        /// <summary>Guarda o que está aberto e abre outro jogo, ou o menu com null. Se não conseguir guardar, não muda nada, a não ser com anyway: quem joga já disse que sim.</summary>
        bool Change(string to, bool anyway = false)
        {
            if (saves)
            {
                Save(true);
                if (file.Failed != null && !anyway) return false;
            }
            saves = false;
            file?.Dispose();
            playing = to;
            AtMenu = to == null;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return true;
        }

        /// <summary>Começa do zero. As máquinas desenhadas ficam, e a fábrica antiga também: na lista dos jogos ou, nas experiências, num ficheiro à parte.</summary>
        public void NewFactory()
        {
            if (many) { if (!NewGame()) hud.Toast("Não consegui guardar a fábrica atual. Não mudei nada.", true); return; }
            if (file != null)
            {
                Save(true);
                if (file.Failed != null || !file.Retire()) { hud.Toast(file.Refusal ?? "Não consegui pôr de lado a fábrica atual. Não mudei nada.", true); return; }
                saves = false;
                file.Dispose();
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void OnApplicationFocus(bool on) { if (!on) Save(); }
        void OnApplicationQuit() => Save(true);

        void OnDestroy()
        {
            file?.Dispose();
            if (I == this) I = null;
        }

        static void Lighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.45f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.23f, 0.2f);
            // Reflexo simples para o metal não ficar preto.
            const int n = 32;
            var cube = new Cubemap(n, TextureFormat.RGBA32, true);
            for (int f = 0; f < 6; f++)
            {
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float up = f == 2 ? 1 : f == 3 ? -1 : 1 - 2f * (y + 0.5f) / n;
                        Color c = Color.Lerp(new Color(0.3f, 0.28f, 0.26f), new Color(0.82f, 0.86f, 0.9f), Mathf.SmoothStep(0, 1, up * 0.5f + 0.5f));
                        if (f == 2 && x / 5 % 2 == 0) c = Color.white;
                        px[y * n + x] = c;
                    }
                cube.SetPixels(px, (CubemapFace)f);
            }
            cube.Apply(true);
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
            RenderSettings.reflectionIntensity = 0.8f;
        }

        void Update()
        {
            if (LineOnly)
            {
                lineMap.Tick(Mathf.Min(Time.deltaTime, 0.05f));
                return;
            }
            if (SoundOnly)
            {
                soundBench.Tick(Mathf.Min(Time.deltaTime, 0.05f));
                return;
            }
            if (RealBeltOnly)
            {
                realBeltBench.Tick(Mathf.Min(Time.deltaTime, 0.05f));
                return;
            }
            if (FloorsOnly)
            {
                floorsBench.Tick();
                return;
            }
            if (MaterialsOnly)
            {
                materialsBench.Tick(Mathf.Min(Time.deltaTime, 0.05f));
                return;
            }
            if (LiftOnly)
            {
                rig.Tick(!liftBench.PointerOverUi(), true);
                liftBench.Tick(Mathf.Min(Time.deltaTime, 0.05f));
                return;
            }
            if (BeltsOnly)
            {
                rig.Tick(!showroom.PointerOverUi(), true);
                showroom.Tick(Mathf.Min(Time.deltaTime, 0.05f));
                return;
            }
            rig.ShowSky(!workshop.IsOpen && !showroom.IsOpen);
            if (AtMenu) { TickStart(); hud.TickWarm(); return; }
            bool keysFree = !hud.Typing;
            bool pointerFree = !hud.PointerOverUi();
            // Na Oficina, onde o tempo já está parado, o espaço faz o ensaio.
            if (keysFree && !hud.MenuOpen && !Driving && !workshop.IsOpen && !showroom.IsOpen && UnityEngine.InputSystem.Keyboard.current?.spaceKey.wasPressedThisFrame == true) hud.TogglePause();
            // Com o menu aberto nada mexe: nem a câmara, nem a fábrica.
            bool held = hud.MenuOpen, page = hud.PageOpen || held;
            if (Driving || Walking || Serving || page) { }
            else rig.Tick(pointerFree, keysFree);
            if (Driving || Walking || Serving || page) { }
            else if (workshop.IsOpen) workshop.Tick(pointerFree);
            else if (showroom.IsOpen) showroom.Tick(Mathf.Min(Time.deltaTime, 0.05f));
            else build.Tick(pointerFree, keysFree);
            room.Tick();
            floors.Reflect(rig.cam, ViewLevel, Reflections && !workshop.IsOpen && !showroom.IsOpen);
            // Na Oficina o tempo para: desenhar com calma não gasta o dia.
            if (workshop.IsOpen) Fx.Tick(Mathf.Min(Time.deltaTime, 0.05f)); else Simulate(held ? 0 : Time.deltaTime);
            if (Driving) Drive(Time.deltaTime, !pointerFree);
            if (Walking && !stroll.Tick(Time.unscaledDeltaTime)) StopWalking();
            if (Serving && !service.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.05f), !pointerFree)) StopServing();
            storeRoom.Tick();
            TickSave();
            hud.Tick();
            Crowd.Tick();
            // No fim, com as peças já no sítio desta imagem.
            shade.Tick();
        }

        /// <summary>O armazém das estantes como sala fechada.</summary>
        public StoreRoom storeRoom;
        bool? storeOpen;
        /// <summary>Ver as estantes e o pátio. Fica guardado neste computador; nos ensaios começa aberto.</summary>
        public bool StoreOpen
        {
            get => storeOpen ??= saveFolder != null ? System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-armazem-fechado") < 0 : PlayerPrefs.GetInt("armazem", 0) != 0;
            set { storeOpen = value; if (saveFolder == null) { PlayerPrefs.SetInt("armazem", value ? 1 : 0); PlayerPrefs.Save(); } }
        }

        bool? autoShadows;
        /// <summary>Opção do Menu, só com o desenho para muitas máquinas: encurta as sombras ao longe quando o jogo não chega aos 60.</summary>
        public bool AutoShadows
        {
            get => autoShadows ??= saveFolder != null || PlayerPrefs.GetInt("sombras", 1) != 0;
            set
            {
                autoShadows = value;
                Crowd.Set(Crowd.Batch, Crowd.Levels, Crowd.Still, value);
                if (saveFolder == null) { PlayerPrefs.SetInt("sombras", value ? 1 : 0); PlayerPrefs.Save(); }
            }
        }

        bool? reflections;
        /// <summary>Opção do Menu. Fica guardada, menos nos ensaios.</summary>
        public bool Reflections
        {
            get => reflections ??= saveFolder != null || PlayerPrefs.GetInt("reflexos", 1) != 0;
            set { reflections = value; if (saveFolder == null) { PlayerPrefs.SetInt("reflexos", value ? 1 : 0); PlayerPrefs.Save(); } }
        }

        /// <summary>
        /// A fábrica anda sempre em passos deste tamanho, em segundos. Assim, o que acontece não depende da velocidade do
        /// computador: só muda quantos passos cabem em cada imagem.
        /// </summary>
        public const float SimStep = 0.01f;
        /// <summary>Tempo de jogo que ainda não chegou para um passo.</summary>
        double owed;
        /// <summary>Passos dados desde que a fábrica abriu.</summary>
        public long Steps { get; private set; }

        internal void Simulate(float dt)
        {
            // Depois de uma imagem muito demorada a fábrica atrasa-se, em vez de dar tudo de seguida.
            dt = Mathf.Min(dt, 0.05f);
            owed += (double)dt * simSpeed;
            int n = 0;
            for (; owed >= SimStep - 1e-6; owed -= SimStep, n++) StepOnce();
            belts.Show(n * SimStep);
            warehouse.Show(dt);
            senses.Show(dt);
            if (n > 0) PartItem.Glow();
            Fx.Tick(dt);
        }

        void StepOnce()
        {
            Steps++;
            warehouse.Tick(SimStep);
            senses.Tick(SimStep);
            for (int i = 0; i < grid.entities.Count; i++) if (grid.entities[i] is var e && (!e.off || e.Leaving)) e.Tick(SimStep);
            belts.Tick(SimStep);
            tubes.Tick(SimStep);
            if (accounts.Step() is DayData day) CloseDay(day);
            if (Steps % 25 == 0) FollowOrder();
            if (Steps % BeltCare.Every == 0) { care.Step(); ArmCare.Step(this); Include(); Replenish(); WatchYard(); }
        }

        /// <summary>No fim do dia pagam-se as contas todas. Se o dinheiro não chegar, a fábrica fica em dívida e continua.</summary>
        void CloseDay(DayData d)
        {
            bool owed = InDebt;
            zones.CloseDay();
            Money -= d.Bills;
            hud.Toast($"Fim do dia {d.day}. Contas: {Ui.Euro(-d.Bills)}. Lucro: {Ui.Euro(d.Profit)}.{(!InDebt ? "" : $" {(owed ? "Continuas" : "Ficaste")} em dívida: faltam {Ui.Euro(-Money)}.")}", d.Profit < 0 || InDebt);
        }

        /// <summary>Deve dinheiro. A fábrica continua a trabalhar, mas não se compra nem se aumenta nada até pagar. Não há juros.</summary>
        public bool InDebt => Money < 0;

        /// <summary>Porque não se pode comprar uma coisa deste preço.</summary>
        public string Short(int price) => InDebt ? $"Em dívida: antes de comprar, faltam {Ui.Euro(-Money)}." : $"Faltam {Ui.Euro(price - Money)}.";

        /// <summary>O aviso de uma compra que se pode fazer mas que deixa a fábrica sem dinheiro para as contas de hoje. Null se chega.</summary>
        public string Tight(int price)
        {
            if (price <= 0 || Money < price) return null;
            int due = accounts.Due;
            return Money - price < due ? $"Ficas com {Ui.Euro(Money - price)}, e as contas de hoje são {Ui.Euro(due)}." : null;
        }

        /// <summary>Liga ou desliga tudo o que está neste retângulo.</summary>
        public bool SwitchPower(int level, RectInt r, bool on)
        {
            int n = power.Changes(level, r, on);
            if (n == 0) { hud.Toast(on ? "Esta zona já está ligada." : "Esta zona já está desligada.", true); return false; }
            power.Switch(level, r, on);
            hud.Toast(on ? "Zona ligada." : "Zona desligada. Deixa de gastar luz e água.", false);
            return true;
        }

        /// <summary>Paga, ou recebe de volta, uma coisa da fábrica.</summary>
        void Spend(int price)
        {
            Money -= price;
            accounts.Today.built += price;
        }

        // ---------- Encomendas ----------

        public bool Deliver(PartShape s)
        {
            var o = orders.Current;
            // Metades do material que veio incluído valem sempre o preço da encomenda simples, seja qual for o pedido atual.
            bool gift = freeHalves > 0 && (o == orders.simple || orders.simple.Accepts(s));
            if (gift) freeHalves--;
            if (o == orders.simple && included > 0) included--;
            if (!o.Accepts(s))
            {
                if (orders.PastFor(s) is Order past) { SellPast(past, gift); return true; }
                Wrong++;
                Money += ScrapPrice;
                accounts.Scrapped(ScrapPrice);
                // Uma linha inteira de peças erradas não precisa de um aviso por peça.
                if (workshop.IsOpen || Time.unscaledTime - lastWrongToast < 8) return false;
                lastWrongToast = Time.unscaledTime;
                string why = s.substance == Substance.Areia ? "A areia tem de passar primeiro no forno."
                    : o.stages != null ? Lantern.Closest(o, s, s.bodies.Count > 1) is (string near, _, true) && near != o.title ? $"{near}: está certa, mas a encomenda é «{o.title}», já com tudo junto." : $"A encomenda é «{o.title}», já com tudo junto e pintado."
                    : !o.MaterialOk(s) ? $"Material errado: a encomenda é de {o.target.substance.ToString().ToLower()}."
                    : o.join != null && s.bodies.Count < 2 ? "A encomenda é de duas peças já juntas."
                    : o.PaintOk(s) ? "Peça diferente da pedida." : o.paint < 0 ? "As cores não são as pedidas." : $"Falta a cor {FaceTag.PaintNames[o.paint].ToLower()}.";
                hud.Toast($"{why} Vai para a sucata: +{ScrapPrice} €", true);
                return false;
            }
            Money += o.price;
            accounts.Sold(o, o.price);
            Delivered++;
            if (o.project != null) shelf.Add(o, s);
            orders.Deliver();
            if (o.project != null && orders.Current != o && orders.ProjectReady)
            {
                hud.Toast($"Estante completa: tens as peças para {OrderBook.RocketCount} foguetões!", false);
                return true;
            }
            if (o == orders.simple)
            {
                // Repete-se sem parar: basta um aviso por cada encomenda completa.
                if (o.delivered == 0) hud.Toast($"Encomenda simples completa: +{o.price * o.quantity} €. Começa outra.", false);
                return true;
            }
            if (workshop.IsOpen && orders.Current == o) return true;
            hud.Toast(orders.Current != o ? $"Encomenda \"{o.title}\" completa! +{o.price} €" : $"Peça certa: +{o.price} €", false);
            return true;
        }

        /// <summary>Uma peça de um pedido já cumprido: vende-se por menos e não conta para o pedido atual.</summary>
        void SellPast(Order o, bool gift)
        {
            int pay = gift ? Mathf.Min(Balance.SimplePrice, o.PastPrice) : o.PastPrice;
            if (gift && included > 0) included--;
            Money += pay;
            accounts.Sold(o, pay);
            Delivered++;
            if (workshop.IsOpen || Time.unscaledTime - lastPastToast < 8) return;
            lastPastToast = Time.unscaledTime;
            hud.Toast($"{o.title}, de um pedido anterior: +{pay} €{(gift ? ", porque o material veio incluído" : "")}.", false);
        }
        float lastPastToast = -99;

        // Tudo o que o jogador muda na fábrica passa por aqui: os menus e o rato só pedem, nunca mudam diretamente.
        // É o que vai deixar enviar as ações aos outros jogadores. O ensaio ActionsTests vigia-o.

        public void SetSpeed(int v) => simSpeed = v;

        /// <summary>Encomenda matéria-prima e paga-a logo.</summary>
        public bool OrderRaw(RawKind kind, int count)
        {
            if (RefuseRaw(kind, count) is string no) { hud.Toast(no, true); return false; }
            int price = Balance.RawTotal(kind, count);
            Money -= price;
            accounts.Today.material += price;
            warehouse.Order(kind, count, price);
            LastOrder = (kind, count);
            return true;
        }

        /// <summary>A última encomenda feita à mão, para se poder repetir. A reposição automática não a muda.</summary>
        public (RawKind kind, int count)? LastOrder { get; internal set; }

        // ---------- Reposição automática ----------

        /// <summary>Já se comprou: cada estante pode ter um mínimo e o material encomenda-se sozinho.</summary>
        public bool Restock { get; internal set; }

        /// <summary>O que está a impedir a reposição, ou null.</summary>
        public string RestockNo { get; private set; }
        bool restockTold;
        int yardFull;

        public bool BuyRestock()
        {
            if (Restock) return false;
            if (Money < Balance.RestockPrice) { hud.Toast(Short(Balance.RestockPrice), true); return false; }
            Spend(Balance.RestockPrice);
            Restock = true;
            hud.Toast("Reposição automática comprada. Escolhe o mínimo em cada estante.", false);
            return true;
        }

        /// <summary>O mínimo de uma estante, em cargas inteiras. A zero, não se repõe.</summary>
        public void SetLeast(Shelf s, int least) => s.least = Mathf.Clamp(least, 0, Shelf.Capacity) / Warehouse.LoadSize * Warehouse.LoadSize;

        /// <summary>
        /// Encomenda o que está abaixo do mínimo, o mais em falta primeiro. Vem pelo menos um camião de duas cargas, que já tem
        /// desconto, mas nunca mais do que cabe nas estantes. Deixa sempre o dinheiro das contas de hoje, para não criar dívida.
        /// </summary>
        void Replenish()
        {
            var low = new List<(RawKind kind, float share)>();
            if (Restock)
                foreach (var s in warehouse.shelves)
                {
                    int want = warehouse.Least(s.kind);
                    if (want == 0 || low.Exists(l => l.kind == s.kind) || warehouse.Room(s.kind) < Warehouse.LoadSize) continue;
                    float share = warehouse.Stocked(s.kind) / (float)want;
                    if (share < 1) low.Add((s.kind, share));
                }
            low.Sort((a, b) => a.share.CompareTo(b.share));
            int spare = warehouse.yard.Spare, purse = Money - accounts.Due;
            string no = null;
            if (low.Count > 0 && InDebt) no = "Em dívida, a reposição automática está parada.";
            else if (low.Count > 0 && spare <= 0)
            {
                // Um pátio cheio é normal por um bocado. Só se avisa se não se esvaziar.
                if (++yardFull > 120) no = $"Reposição parada: pátio cheio, faltam {RawLoad.Name(low[0].kind)}.";
            }
            else
            {
                yardFull = 0;
                foreach (var (kind, _) in low)
                {
                    int need = warehouse.Least(kind) - warehouse.Stocked(kind);
                    int n = Mathf.Max((need + Warehouse.LoadSize - 1) / Warehouse.LoadSize, 2);
                    n = Mathf.Min(n, Mathf.Min(spare, warehouse.Room(kind) / Warehouse.LoadSize)) * Warehouse.LoadSize;
                    while (n > 0 && Balance.RawTotal(kind, n) > purse) n -= Warehouse.LoadSize;
                    if (n <= 0) { no ??= $"Reposição parada: o dinheiro não chega para {RawLoad.Name(kind)} e para as contas de hoje."; continue; }
                    int price = Balance.RawTotal(kind, n);
                    Money -= price;
                    accounts.Today.material += price;
                    warehouse.Order(kind, n, price);
                    // As outras ficam para a vez seguinte, já com as contas certas.
                    break;
                }
            }
            // Avisa uma vez. Só volta a avisar depois de ter estado tudo reposto.
            if (low.Count == 0) (restockTold, yardFull) = (false, 0);
            else if (no != null && !restockTold) { restockTold = true; hud.Toast(no, true); }
            RestockNo = no;
        }

        /// <summary>
        /// Porque não se pode encomendar, ou null se pode. Tem de haver estante para o material e lugar no pátio para as cargas
        /// todas. Em dívida, só o que falta para o pedido atual, e o custo soma-se a ela.
        /// </summary>
        public string RefuseRaw(RawKind kind, int count)
        {
            int most = InDebt ? Lacking(kind) : 0, spare = warehouse.yard.Spare;
            if (InDebt && most == 0) return "Em dívida, só podes encomendar o que falta para o pedido atual.";
            if (!warehouse.HasShelf(kind)) return $"Falta uma estante de {RawLoad.Name(kind)}.";
            if (spare <= 0) return "Pátio cheio. Espera que se arrume, ou devolve uma carga.";
            if ((count + Warehouse.LoadSize - 1) / Warehouse.LoadSize > spare) return $"No pátio só {(spare == 1 ? "há lugar para mais 1 carga" : $"há lugar para mais {spare} cargas")}.";
            if (!InDebt) return Money < Balance.RawTotal(kind, count) ? Short(Balance.RawTotal(kind, count)) : null;
            return count > most ? $"Em dívida: deste material, para o pedido atual, só podes encomendar {most} peças." : null;
        }

        /// <summary>O que se recebe por devolver esta carga.</summary>
        public static int ReturnOf(RawLoad l) => l.paid * Balance.RawReturn / 100;

        /// <summary>Devolve uma carga parada no pátio, por metade do que se pagou por ela.</summary>
        public bool ReturnRaw(int bay)
        {
            var yard = warehouse.yard;
            if (yard.LoadAt(bay) == null) return false;
            if (yard.Held(bay)) { hud.Toast("Já vem uma empilhadora buscar esta carga.", true); return false; }
            var l = yard.Clear(bay);
            int back = ReturnOf(l);
            Money += back;
            accounts.Today.material -= back;
            // Os cubos da encomenda simples podem voltar a vir, senão ela ficava sem material.
            if (l.paid == 0 && l.kind == orders.simple.raw) (included, freeHalves) = (Mathf.Max(0, included - l.count), Mathf.Max(0, freeHalves - 2 * l.count));
            hud.Toast($"{RawLoad.Title(l.kind, l.count)}: {(l.count == 1 ? "devolvida" : "carga devolvida")}{(back > 0 ? $", +{Ui.Euro(back)}" : "")}.", false);
            l.Destroy();
            return true;
        }

        /// <summary>Avisa quando uma carga fica presa no pátio e não há lugar para desviar a da frente.</summary>
        void WatchYard()
        {
            jammed = warehouse.Jam() == null ? 0 : jammed + 1;
            if (jammed == 6) hud.Toast(hud.Jammed(), true);
        }
        int jammed;

        /// <summary>Peças desta matéria-prima que faltam para acabar o pedido atual, em cargas inteiras.</summary>
        public int Lacking(RawKind kind)
        {
            var o = orders.Current;
            int n = o.Uses(kind) * (o.quantity - o.delivered) - warehouse.Have(kind);
            return Mathf.Max(0, n + Warehouse.LoadSize - 1) / Warehouse.LoadSize * Warehouse.LoadSize;
        }

        /// <summary>Cubos da encomenda simples que já vieram e ainda não foram entregues. Quem a larga e volta não recebe outros.</summary>
        internal int included;
        /// <summary>Metades que esse material ainda pode dar: cada cubo dá duas.</summary>
        internal int freeHalves;

        /// <summary>A encomenda simples traz o material: enquanto se faz, os camiões vão chegando sem se pagar nada.</summary>
        void Include()
        {
            const int truck = Warehouse.LoadSize * 2;
            var o = orders.simple;
            if (orders.Current != o || warehouse.Have(o.raw) >= Balance.SimpleCubes) return;
            int n = (Balance.SimpleCubes - included) / truck * truck;
            if (n <= 0) return;
            if (included == 0) hud.Toast($"Vem aí o material da encomenda simples: {RawLoad.Title(o.raw, n)}, sem pagar.{(warehouse.HasShelf(o.raw) ? "" : " Põe uma estante para ele.")}", false);
            included += n;
            freeHalves = Mathf.Min(freeHalves + 2 * n, 2 * Balance.SimpleCubes);
            warehouse.Order(o.raw, n);
        }

        public void SkipOrder() => orders.Skip();

        public void TakeSimpleOrder() => orders.TakeSimple();

        /// <summary>Para onde vai o que entra neste nível do elevador.</summary>
        public void SetRoute(LiftStation lift, int from, int to)
        {
            lift.SetRoute(from, to);
            RefreshBelts();
        }

        /// <summary>Tira o desenho da lista. As máquinas dele que já estão na fábrica ficam e continuam a trabalhar.</summary>
        public void RemoveDesign(MachineBlueprint bp) => library.Remove(bp);

        public void RemoveDesigns(ICollection<string> ids) => library.Remove(ids);
        public void RestoreDesigns(List<(MachineBlueprint bp, int at)> went) => library.Restore(went);

        /// <summary>Anula uma remoção: o desenho volta ao mesmo lugar da lista.</summary>
        public void RestoreDesign(MachineBlueprint bp, int at) => library.Restore(bp, at);

        /// <summary>Escolhe o que uma entrada recebe. Sem dizer qual, é a primeira.</summary>
        public void SetRaw(RawKind f, Dock to = null)
        {
            to ??= dock;
            if (to.Wanted == f) return;
            to.Wanted = f;
            // O que já estava na mesa volta para a estante. O que lá não couber segue para a linha.
            int kept = to.Return(warehouse.Store);
            if (kept > 0) hud.Toast($"{(kept == 1 ? "1 peça antiga não coube" : kept + " peças antigas não couberam")} na estante e {(kept == 1 ? "segue" : "seguem")} na linha.", true);
            hud.RefreshRaw();
        }

        /// <summary>O botão de stop de uma entrada: pára tudo o que está na mesa, ou volta a andar.</summary>
        public void HaltEntry(Dock d, bool stop)
        {
            d.Halt(stop);
            hud.Toast(stop ? $"{warehouse.NameOf(d)} parada. Carrega outra vez no botão para voltar a andar." : $"{warehouse.NameOf(d)} a andar.", false);
        }

        /// <summary>Devolve às estantes as peças que estão na mesa de uma entrada.</summary>
        public void EmptyEntry(Dock d)
        {
            int kept = d.Return(warehouse.Store);
            if (kept > 0) hud.Toast("As estantes não têm lugar para todas as peças. As que sobraram ficam na mesa.", true);
        }

        /// <summary>Compra outra entrada de linha.</summary>
        public Dock PlaceLoad(Vector2Int c, int rot)
        {
            if (warehouse.RefuseDock(c, rot, null, true) is string no) { hud.Toast(no, true); return null; }
            if (Money < Balance.OvalTable) { hud.Toast(Short(Balance.OvalTable), true); return null; }
            Spend(Balance.OvalTable);
            return PutDock(warehouse.docks[0].Wanted, c, rot, Balance.OvalTable, 0, true);
        }

        public Dock PlaceDock(RawKind kind, Vector2Int c, int rot)
        {
            if (warehouse.RefuseDock(c, rot) is string no) { hud.Toast(no, true); return null; }
            if (Money < Dock.Price) { hud.Toast(Short(Dock.Price), true); return null; }
            Spend(Dock.Price);
            return PutDock(kind, c, rot, Dock.Price);
        }

        internal Dock PutDock(RawKind kind, Vector2Int c, int rot, int paid, int id = 0, bool open = false)
        {
            var d = new Dock(world, c, rot, paid, open) { Wanted = kind, id = id };
            warehouse.docks.Add(d);
            grid.Add(d);
            RefreshBelts();
            return d;
        }

        // ---------- Construção ----------

        // ---------- Uma máquina no lugar de um tapete ----------

        /// <summary>Os tapetes que saem se uma máquina ficar nestas células. De um tapete largo sai a fila toda.</summary>
        public List<Belt> Under(IEnumerable<Vector2Int> cells)
        {
            var some = new List<Belt>();
            foreach (var c in cells) if (grid[c] is Belt b) some.Add(b);
            return BeltLanes.Whole(some);
        }

        /// <summary>O dinheiro desses tapetes, que volta.</summary>
        int UnderPrice(IEnumerable<Vector2Int> cells)
        {
            int sum = 0;
            foreach (var b in Under(cells)) sum += b.Refund;
            return sum;
        }

        /// <summary>O que voltou dos tapetes que deram o lugar a uma coisa que se está a mudar de sítio.</summary>
        int gaveBack;

        /// <summary>Põe a máquina na grelha. Os tapetes que lá estavam saem, e o dinheiro deles volta.</summary>
        void Sit(Entity e)
        {
            var under = Under(e.cells);
            foreach (var b in under) { Spend(-b.Refund); gaveBack += b.Refund; grid.Remove(b); }
            grid.Add(e);
            if (under.Count == 0) return;
            // O tapete de trás deixa de virar para onde já não entra nada, e fica livre para se ligar à máquina.
            foreach (var other in grid.entities)
                if (other is Belt { climb: 0 } b)
                    for (int d = 0; d < 4; d++)
                        if (b.HasOut(d) && grid[b.Ahead(d)] == e && !e.IsInput(b.Ahead(d), d)) b.outs &= ~(1 << d);
            DropLooseOuts();
        }

        // ---------- Tubos de tinta ----------

        /// <summary>Compra uma bomba de tinta, já com esta cor.</summary>
        public Pump PlacePump(int ink, Vector2Int c, int rot)
        {
            if (tubes.RefusePump(c, ink) is string no) { hud.Toast(no, true); return null; }
            if (Money + UnderPrice(new[] { c }) < Balance.PumpPrice) { hud.Toast(Short(Balance.PumpPrice), true); return null; }
            Spend(Balance.PumpPrice);
            return PutPump(new Pump(ink, c, rot, world));
        }

        /// <summary>Enche o tambor de uma bomba e paga logo a tinta. Se o dinheiro não chega para tudo, compra a que puder.</summary>
        public bool FillPump(Pump p)
        {
            int cost = Mathf.Min(p.FillPrice, Money);
            if (p.FillPrice <= 0) { hud.Toast("O tambor desta bomba já está cheio.", false); return false; }
            if (cost <= 0) { hud.Toast(Short(p.FillPrice), true); return false; }
            float litres = Mathf.Min(p.Used, (float)cost / Balance.InkPrice);
            Money -= cost;
            accounts.Today.material += cost;
            p.Refill(litres);
            tubes.Refresh();
            hud.Toast($"Compraste {Ui.Litres(litres)} de tinta: {Ui.Euro(cost)}.", false);
            return true;
        }

        Pump PutPump(Pump p)
        {
            Sit(p);
            tubes.Refresh();
            return p;
        }

        // ---------- Misturadora e depósito ----------

        /// <summary>As receitas de tinta desta fábrica. Vão no ficheiro dela.</summary>
        public readonly PaintBook recipes = new PaintBook(null);

        public Vat PlaceVat(VatKind kind, Vector2Int c, int rot)
        {
            if (tubes.RefuseVat(kind, c, rot) is string no) { hud.Toast(no, true); return null; }
            if (Money + UnderPrice(Vat.Footprint(kind, c, rot)) < Vat.Price(kind)) { hud.Toast(Short(Vat.Price(kind)), true); return null; }
            Spend(Vat.Price(kind));
            return PutVat(new Vat(kind, c, rot, world));
        }

        Vat PutVat(Vat v)
        {
            Sit(v);
            tubes.Refresh();
            return v;
        }

        /// <summary>Quanto custa passar esta misturadora para outra cor: a tinta que vai nos tubos dela perde-se.</summary>
        public int FlushCost(Vat v, int recipe) => Tubes.FlushPrice(tubes.Lost(v, recipe));

        /// <summary>Escolhe a cor que a misturadora faz.</summary>
        public bool SetRecipe(Vat v, int recipe)
        {
            if (!v.Mixes || !Paints.Exists(recipe) || Paints.IsBase(recipe)) return false;
            if (v.Recipe == recipe) return true;
            int cells = tubes.Lost(v, recipe), cost = Tubes.FlushPrice(cells);
            if (cost > 0 && Money < cost) { hud.Toast(Short(cost), true); return false; }
            Money -= cost;
            accounts.Today.material += cost;
            v.Recipe = recipe;
            tubes.Refresh();
            v.Redraw();
            if (cost > 0) hud.Toast($"O tubo limpou-se: perdeu-se a tinta de {(cells == 1 ? "1 célula" : cells + " células")}, {Ui.Euro(cost)}.", false);
            return true;
        }

        /// <summary>O que custa encher este depósito com esta cor: os litros que faltam, e a tinta de outra cor que vai nos tubos dele.</summary>
        public int FillCost(Vat v, int ink) => FlushCost(v, ink) + Mathf.CeilToInt(v.Room(ink) * Balance.InkPrice - 0.01f);

        /// <summary>Enche um depósito com uma cor, como a de uma bomba. Se o dinheiro não chega para o encher, leva o que der.</summary>
        public bool InkTank(Vat v, int ink)
        {
            if (v.Mixes || !Paints.Exists(ink)) return false;
            float room = v.Room(ink);
            if (v.Ink == ink && room < 0.05f) return true;
            int flush = FlushCost(v, ink);
            if (Money < flush + Balance.InkPrice) { hud.Toast(Short(FillCost(v, ink)), true); return false; }
            float litres = Mathf.Min(room, (Money - flush) / Balance.InkPrice);
            int cost = flush + Mathf.CeilToInt(litres * Balance.InkPrice - 0.01f);
            Money -= cost;
            accounts.Today.material += cost;
            // Se lhe chega outra cor por um tubo, fecha-se essa entrada, para não a trocar logo a seguir.
            bool shut = !v.Closed && v.from != null && v.from.next >= 0 && v.from.next != ink;
            if (shut) v.Closed = true;
            v.Put(ink, Balance.TankLitres - room + litres);
            tubes.Refresh();
            hud.Toast($"{Mathf.CeilToInt(litres - 0.01f)} litros de {hud.InkName(ink).ToLower()}, {Ui.Euro(cost)}." + (shut ? " A entrada do tubo ficou fechada, porque traz outra cor." : ""), false);
            return true;
        }

        /// <summary>Fecha a entrada de um depósito, que guarda a cor que tem, ou volta a abri-la.</summary>
        public void CloseTank(Vat v, bool closed)
        {
            v.Closed = closed;
            tubes.Refresh();
        }

        // ---------- Lixo ----------

        /// <summary>Porque é que o lixo não pode ficar aqui, ou null.</summary>
        public string RefuseBin(Vector2Int c, Bin moving = null) => grid.Barred(c, moving) ? "Aqui não cabe. O lixo ocupa 1 célula." : null;

        public Bin PlaceBin(Vector2Int c, int rot)
        {
            if (RefuseBin(c) is string no) { hud.Toast(no, true); return null; }
            if (Money + UnderPrice(new[] { c }) < Balance.BinPrice) { hud.Toast(Short(Balance.BinPrice), true); return null; }
            Spend(Balance.BinPrice);
            return PutBin(new Bin(c, rot, world));
        }

        Bin PutBin(Bin b)
        {
            Sit(b);
            // Os tapetes que já acabavam virados para aqui ficam ligados.
            foreach (var (belt, d) in EndsAt(new Dictionary<Vector2Int, int> { [b.cell] = 0 })) belt.outs |= 1 << d;
            RefreshBelts();
            return b;
        }

        // ---------- Mesa giratória ----------

        /// <summary>Porque é que uma mesa giratória não pode ficar aqui, ou null.</summary>
        public string RefuseTurner(Vector2Int c, Turner moving = null) => grid.Barred(c, moving) ? "Aqui não cabe. A mesa giratória ocupa 1 célula." : null;

        /// <param name="turns">Quartos de volta para a direita, de 1 a 3.</param>
        public Turner PlaceTurner(int turns, Vector2Int c, int rot)
        {
            if (RefuseTurner(c) is string no) { hud.Toast(no, true); return null; }
            if (Money + UnderPrice(new[] { c }) < Balance.TurnerPrice) { hud.Toast(Short(Balance.TurnerPrice), true); return null; }
            Spend(Balance.TurnerPrice);
            return PutTurner(new Turner(turns, c, rot, world));
        }

        Turner PutTurner(Turner t)
        {
            Sit(t);
            // Um tapete que já acabava em frente à entrada fica ligado.
            if (grid[t.FeedCell] is Belt b && b.outs == 0) b.outs = 1 << t.rot;
            RefreshBelts();
            return t;
        }

        // ---------- Inspeção ----------

        /// <summary>Porque é que uma fonte de material não pode ficar aqui, ou null.</summary>
        public string RefuseFeeder(Vector2Int c, Feeder moving = null) => grid.Barred(c, moving) ? "Aqui não cabe. A fonte de material ocupa 1 célula." : null;

        /// <summary>É só para testes: não custa nada, nem o que ela larga.</summary>
        public Feeder PlaceFeeder(RawKind kind, int rate, Vector2Int c, int rot)
        {
            if (RefuseFeeder(c) is string no) { hud.Toast(no, true); return null; }
            return PutFeeder(new Feeder(kind, c, rot, world, rate));
        }

        Feeder PutFeeder(Feeder f)
        {
            Sit(f);
            RefreshBelts();
            return f;
        }

        // ---------- Automatização ----------

        /// <summary>Os sinais da fábrica, e o que o pedido de agora ainda precisa.</summary>
        internal Senses senses;
        internal OrderFlow flow;

        public string RefuseSense(Vector2Int c, SenseBox moving = null) => grid.Barred(c, moving) ? "Aqui não cabe. Ocupa 1 célula." : null;

        /// <summary>O leitor de pedidos, o semáforo ou o botão, no chão.</summary>
        public SenseBox PlaceSense(SenseKind kind, Vector2Int c, int rot)
        {
            if (RefuseSense(c) is string no) { hud.Toast(no, true); return null; }
            if (Money < Sense.Price(kind)) { hud.Toast(Short(Sense.Price(kind)), true); return null; }
            Spend(Sense.Price(kind));
            return PutSense(new SenseBox(kind, c, rot, world));
        }

        SenseBox PutSense(SenseBox b)
        {
            Sit(b);
            senses.Name();
            RefreshBelts();
            return b;
        }

        /// <summary>O laser, o contador ou a câmara, ao lado deste tapete.</summary>
        public Sense PlaceSense(SenseKind kind, Belt b, int side)
        {
            if (b.Sense != null) return null;
            if (Sense.Refuse(grid, b, side, kind) is string no) { hud.Toast(no + ".", true); return null; }
            if (Money < Sense.Price(kind)) { hud.Toast(Short(Sense.Price(kind)), true); return null; }
            Spend(Sense.Price(kind));
            var s = new Sense(kind) { side = side };
            s.id = grid.NewId();
            b.Hang(s);
            grid.Touch();
            senses.Name();
            return s;
        }

        /// <summary>Tira-o do tapete e devolve o que custou.</summary>
        public void RemoveSense(Belt b)
        {
            if (b.Sense == null) return;
            Spend(-Sense.Price(b.Sense.kind));
            b.Unhang();
            grid.Touch();
        }

        /// <summary>As entradas que seguem o pedido passam sozinhas para o material que falta.</summary>
        void FollowOrder()
        {
            flow.Survey();
            foreach (var d in warehouse.docks)
                if (d.Follow == 2 && !d.off && !d.Stopped && !d.Leaving && flow.Wants(d.Wanted, d.Count == 0 || d.run >= Warehouse.LoadSize) is RawKind k)
                {
                    if (k != d.Wanted) SetRaw(k, d); else if (d.run < Warehouse.LoadSize) continue;
                    d.run = 0;
                }
        }

        /// <summary>Porque é que uma inspeção não pode ficar aqui, ou null.</summary>
        public string RefuseInspector(Vector2Int c, Inspector moving = null) => grid.Barred(c, moving) ? "Aqui não cabe. A inspeção ocupa 1 célula." : null;

        public Inspector PlaceInspector(Vector2Int c, int rot)
        {
            if (RefuseInspector(c) is string no) { hud.Toast(no, true); return null; }
            if (Money + UnderPrice(new[] { c }) < Balance.InspectorPrice) { hud.Toast(Short(Balance.InspectorPrice), true); return null; }
            Spend(Balance.InspectorPrice);
            return PutInspector(new Inspector(c, rot, world));
        }

        Inspector PutInspector(Inspector i)
        {
            Sit(i);
            // Um tapete que já acabava em frente à entrada fica ligado.
            if (grid[i.FeedCell] is Belt b && b.outs == 0) b.outs = 1 << i.rot;
            RefreshBelts();
            return i;
        }

        // ---------- Cruzar tapetes ----------

        /// <summary>Porque é que este cruzamento não pode ficar aqui, ou null. Os tapetes que lá estão dão-lhe o lugar.</summary>
        public string RefuseCross(CrossKind kind, Vector2Int c, int rot, Crossover moving = null, int? decks = null)
        {
            int up = decks ?? moving?.decks ?? 1;
            bool Shut(Vector2Int p) => !FactoryGrid.Inside(p) || grid[p] != null && grid[p] != moving && !(grid[p] is Belt { Wide: 1 }) || grid.Over(p) is Crossover b && b != moving || grid.Covered(p);
            foreach (var p in Crossover.Footprint(kind, c, rot))
                if (Shut(p)) return kind == CrossKind.Elevador ? "Aqui não cabe. O mini elevador ocupa 1 célula de cada lado do tapete de baixo, livre ou com um tapete." : kind == CrossKind.Ponte ? "Aqui não cabe. A ponte precisa de 7 células a direito: 3 livres de cada lado, e no meio só o tapete de baixo." : "Aqui não cabe. O cruzamento ocupa 1 célula, livre ou com um tapete.";
            if (!Crossover.Over(kind)) return null;
            if (kind == CrossKind.Elevador)
            {
                if (!FactoryGrid.Inside(c) || grid[c] != null && grid[c] != moving && !(grid[c] is Belt { Wide: 1, climb: 0 }) || grid.Over(c) is Crossover o && o != moving) return "Por baixo do mini elevador só cabem tapetes de uma célula de largura.";
                for (int k = 1; k <= FactoryGrid.Decks; k++)
                    if (grid[FactoryGrid.Up(c, k)] is Belt b)
                    {
                        if (b.climb != 0 || b.Wide > 1) return "Por baixo do mini elevador não pode passar uma subida nem um tapete largo.";
                        if (k >= up) return k == FactoryGrid.Decks ? "Aqui já passa um tapete à altura máxima." : $"Aqui já passa um tapete à altura {k}: o mini elevador tem de subir a {k + 1}.";
                    }
                if (HopRoof(c, rot, up) is string roof) return roof;
            }
            else if (Shut(c)) return "Por baixo da ponte só cabe um tapete de uma célula de largura.";
            // O de baixo tem de passar a direito, para o outro lado.
            return grid[c] is Belt { outs: > 0 } && Across(c, rot) < 0 ? kind == CrossKind.Elevador ? "O tapete de baixo tem de atravessar o mini elevador, e não ir com ele. Roda-o com R." : "O tapete de baixo tem de atravessar a ponte, e não ir com ela. Roda-a com R." : null;
        }

        /// <summary>O que há no teto que não deixa um mini elevador ir a esta altura, ou null.</summary>
        internal string HopRoof(Vector2Int c, int rot, int decks)
        {
            for (int i = -1; i <= 1; i++)
            {
                var p = c + Dir.Cell(rot) * i;
                if (decks > FactoryGrid.Highest(p)) return $"Com um andar por cima, o mini elevador sobe no máximo {FactoryGrid.Highest(p)} alturas.";
                if (decks > 1 && grid.tubes.ContainsKey(p)) return "Aqui passam tubos de tinta no teto. O mini elevador só pode subir uma altura.";
            }
            return null;
        }

        /// <summary>A altura mais baixa a que um mini elevador passa por cima do que está nesta célula.</summary>
        public int HopNeeds(Vector2Int c)
        {
            int k = FactoryGrid.Decks;
            while (k > 0 && grid[FactoryGrid.Up(c, k)] == null) k--;
            return Mathf.Clamp(k + 1, 1, FactoryGrid.Decks);
        }

        /// <summary>
        /// Para que lado virar uma ponte ou um mini elevador posto neste cruzamento, ou -1 se não cabe. Por cima vai a linha que já vem a direito de trás; a outra passa por
        /// baixo e segue em frente.
        /// </summary>
        public int BridgeWay(Vector2Int c, CrossKind kind = CrossKind.Ponte)
        {
            int best = -1, far = Crossover.Reach(kind);
            float top = 0;
            for (int d = 0; d < 4; d++)
            {
                if (!(grid[c] is Belt) || RefuseCross(kind, c, d, null, HopNeeds(c)) != null) continue;
                int low = Across(c, d);
                if (low < 0 || !(grid[c - Dir.Cell(d) * far] is Belt first) || (first.Ins & 1 << d) == 0) continue;
                // As células que ela tira têm de ir todas a direito: uma curva ou outra junção ficava cortada.
                bool straight = true;
                int laid = 0;
                foreach (var p in Crossover.Footprint(kind, c, d))
                {
                    if (!(grid[p] is Belt b)) continue;
                    laid++;
                    straight &= (b.outs & ~(1 << d)) == 0 && (b.Ins & ~(1 << d)) == 0;
                }
                if (!straight) continue;
                bool Goes(Vector2Int to, int dir) => grid[to] is Entity e && e.IsInput(to, dir);
                float worth = 1 + (Goes(c + Dir.Cell(d) * (far + 1), d) ? 4 : 0) + (Goes(c + Dir.Cell(low), low) ? 2 : 0) + laid * 0.1f;
                if (worth > top) (best, top) = (d, worth);
            }
            return best;
        }

        /// <summary>Põe uma ponte neste cruzamento de tapetes, virada para o lado certo.</summary>
        public Crossover BridgeOver(Vector2Int c)
        {
            int d = BridgeWay(c);
            if (d < 0) { hud.Toast("A ponte não cabe aqui. Um dos tapetes tem de ir a direito 4 células antes do cruzamento e ter 3 a direito ou livres depois.", true); return null; }
            var x = PlaceCross(CrossKind.Ponte, c, d);
            if (x != null && grid[x.OutCell(0)] == null) hud.Toast("Ponte montada. Falta um tapete à saída dela.", false);
            return x;
        }

        /// <summary>Põe um mini elevador neste cruzamento de tapetes, virado para o lado certo e à altura que for precisa.</summary>
        public Crossover HopOver(Vector2Int c)
        {
            int d = BridgeWay(c, CrossKind.Elevador);
            if (d < 0) { hud.Toast("O mini elevador não cabe aqui. Um dos tapetes tem de ir a direito 2 células antes do cruzamento e ter 1 a direito ou livre depois.", true); return null; }
            var x = PlaceCross(CrossKind.Elevador, c, d, HopNeeds(c));
            if (x != null && grid[x.OutCell(0)] == null) hud.Toast("Mini elevador montado. Falta um tapete à saída dele.", false);
            return x;
        }

        /// <summary>A altura seguinte a que este mini elevador pode ir, a voltar ao princípio no fim. A mesma se não há outra.</summary>
        public int NextHop(Crossover x)
        {
            for (int i = 1; i < FactoryGrid.Decks; i++)
            {
                int k = (x.decks - 1 + i) % FactoryGrid.Decks + 1;
                if (RefuseCross(x.kind, x.cell, x.rot, x, k) == null) return k;
            }
            return x.decks;
        }

        /// <summary>Muda a altura de um mini elevador. Paga-se ou recebe-se a diferença, e as peças que lá vão continuam.</summary>
        public Crossover SetHop(Crossover x, int decks)
        {
            if (decks == x.decks) return x;
            if (RefuseCross(x.kind, x.cell, x.rot, x, decks) is string no) { hud.Toast(no, true); return null; }
            int more = Crossover.Price(x.kind, decks) - Crossover.Price(x.kind, x.decks), paid = Mathf.Max(0, x.Refund + more);
            if (more > 0 && Money < more) { hud.Toast(Short(more), true); return null; }
            Spend(paid - x.Refund);
            var load = x.TakeOut();
            bool stopped = x.off;
            grid.Remove(x);
            var fresh = PutCross(new Crossover(x.kind, x.cell, x.rot, world, paid, x.Made, decks) { id = x.id, off = stopped });
            fresh.PutBack(load);
            return fresh;
        }

        public Crossover PlaceCross(CrossKind kind, Vector2Int c, int rot, int decks = 1)
        {
            if (RefuseCross(kind, c, rot, null, decks) is string no) { hud.Toast(no, true); return null; }
            int belts = 0;
            foreach (var p in Crossover.Footprint(kind, c, rot)) belts += grid[p] is Belt b ? b.Refund : 0;
            int price = Crossover.Price(kind, decks);
            if (Money + belts < price) { hud.Toast(Short(price), true); return null; }
            Spend(price);
            return PutCross(new Crossover(kind, c, rot, world, null, 0, decks));
        }

        /// <summary>Para que lado este tapete atravessa uma ponte virada para rot, ou -1 se só vai ao longo dela.</summary>
        int Across(Vector2Int c, int rot)
        {
            foreach (int d in new[] { rot + 1 & 3, rot + 3 & 3 }) if (grid[c - Dir.Cell(d)] is Belt f && f.HasOut(d)) return d;
            foreach (int d in new[] { rot + 1 & 3, rot + 3 & 3 }) if (grid[c] is Belt b && b.HasOut(d)) return d;
            return -1;
        }

        Crossover PutCross(Crossover x)
        {
            // Os tapetes que lá estavam saem, e o dinheiro deles volta. O de baixo da ponte deixa de se juntar ao de cima.
            foreach (var p in x.cells) if (grid[p] is Belt b) { Spend(-b.Refund); gaveBack += b.Refund; grid.Remove(b); }
            if (x.Spans && grid[x.cell] is Belt low && Across(x.cell, x.rot) is int side && side >= 0) low.outs = 1 << side;
            grid.Add(x);
            for (int l = 0; l < x.Lanes; l++) if (grid[x.FeedCell(l)] is Belt b && b.outs == 0) b.outs = 1 << (x.rot + l & 3);
            DropLooseOuts();
            RefreshBelts();
            return x;
        }

        // ---------- Controlo ----------

        /// <summary>O que custa o próximo controlo: o primeiro é grátis.</summary>
        public int CheckerPrice => grid.entities.Exists(e => e is Checker { Refund: 0 }) ? Balance.CheckerPrice : 0;

        /// <summary>Porque é que o controlo não pode ficar aqui, ou null.</summary>
        public string RefuseChecker(Vector2Int c, int rot, Checker moving = null)
        {
            foreach (var p in Checker.Footprint(c, rot)) if (grid.Barred(p, moving)) return "Aqui não cabe. O controlo precisa de 3 × 2 células livres.";
            return null;
        }

        public Checker PlaceChecker(Vector2Int c, int rot)
        {
            if (RefuseChecker(c, rot) is string no) { hud.Toast(no, true); return null; }
            int price = CheckerPrice;
            if (Money + UnderPrice(Checker.Footprint(c, rot)) < price) { hud.Toast(Short(price), true); return null; }
            Spend(price);
            return PutChecker(new Checker(c, rot, world, price));
        }

        Checker PutChecker(Checker k)
        {
            Sit(k);
            if (grid[k.FeedCell] is Belt b && b.outs == 0) b.outs = 1 << k.rot;
            RefreshBelts();
            return k;
        }

        // ---------- Separador ----------

        /// <summary>Porque é que o separador não pode ficar aqui, ou null.</summary>
        public string RefuseSorter(Vector2Int c, int rot, Sorter moving = null)
        {
            foreach (var p in Sorter.Footprint(c, rot)) if (grid.Barred(p, moving)) return "Aqui não cabe. O separador precisa de 2 células livres.";
            return null;
        }

        public Sorter PlaceSorter(Vector2Int c, int rot)
        {
            if (RefuseSorter(c, rot) is string no) { hud.Toast(no, true); return null; }
            if (Money + UnderPrice(Sorter.Footprint(c, rot)) < Balance.SorterPrice) { hud.Toast(Short(Balance.SorterPrice), true); return null; }
            Spend(Balance.SorterPrice);
            return PutSorter(new Sorter(c, rot, world, Balance.SorterPrice));
        }

        Sorter PutSorter(Sorter k)
        {
            Sit(k);
            if (grid[k.FeedCell] is Belt b && b.outs == 0) b.outs = 1 << k.rot;
            RefreshBelts();
            return k;
        }

        // ---------- Tapete oval ----------

        /// <summary>Porque é que um tapete oval deste comprimento não pode ficar aqui, ou null.</summary>
        public string RefuseOval(int length, Vector2Int c, int rot, Oval moving = null)
        {
            if (FactoryGrid.Level(c) != 0) return "O tapete oval fica só no rés do chão, onde andam as empilhadoras.";
            var cells = Oval.Footprint(c, rot, length);
            foreach (var p in cells) if (!FactoryGrid.Inside(p) || grid.Barred(p, moving)) return $"Aqui não cabe. O tapete oval precisa de {length} por 3 células livres.";
            return warehouse.RefuseSpace(cells);
        }

        public Oval PlaceOval(int length, Vector2Int c, int rot)
        {
            if (RefuseOval(length, c, rot) is string no) { hud.Toast(no, true); return null; }
            if (Money + UnderPrice(Oval.Footprint(c, rot, length)) < Oval.Price(length)) { hud.Toast(Short(Oval.Price(length)), true); return null; }
            Spend(Oval.Price(length));
            return PutOval(new Oval(c, rot, length, world, Oval.Price(length)));
        }

        Oval PutOval(Oval o)
        {
            Sit(o);
            RefreshBelts();
            o.Sync(true);
            return o;
        }

        // ---------- Pulmão ----------

        /// <summary>Porque é que um pulmão com estas medidas não pode ficar aqui, ou null.</summary>
        public string RefuseRack(RackSize size, Vector2Int c, int rot, BufferRack moving = null)
        {
            foreach (var p in BufferRack.Footprint(c, rot, size)) if (grid.Barred(p, moving)) return $"Aqui não cabe. Este pulmão precisa de {size.CellsLong} × {size.CellsWide} células livres.";
            foreach (var p in BufferRack.Above(c, rot, size)) if (grid.Taken(p, moving)) return "Este pulmão passa para o andar de cima, e lá esse sítio está ocupado.";
            if (size.height / 100f > 4.5f + (FactoryGrid.Levels - 1 - FactoryGrid.Level(c)) * Factory.Lift.LevelHeight) return "Aqui batia no telhado. Escolhe uma altura mais baixa.";
            foreach (var p in BufferRack.Footprint(c, rot, size)) if (BufferRack.HighAt(p, c, rot, size) && grid.tubes.ContainsKey(p)) return "Passa aqui um tubo de tinta, e a caixa chega ao teto.";
            foreach (var p in BufferRack.Above(c, rot, size)) if (grid.tubes.ContainsKey(p)) return "No andar de cima passa aqui um tubo de tinta.";
            return null;
        }

        public BufferRack PlaceRack(RackSize size, Vector2Int c, int rot)
        {
            if (RefuseRack(size, c, rot) is string no) { hud.Toast(no, true); return null; }
            int price = BufferRack.Price(size);
            if (Money + UnderPrice(BufferRack.Footprint(c, rot, size)) < price) { hud.Toast(Short(price), true); return null; }
            Spend(price);
            return PutRack(new BufferRack(c, rot, size, world, price));
        }

        BufferRack PutRack(BufferRack r)
        {
            Sit(r);
            if (grid[r.FeedCell] is Belt b && b.outs == 0) b.outs = 1 << r.rot;
            if (r.size.Floors > 1) { Floors.Build(world, grid); floors.Fit(); }
            RefreshBelts();
            return r;
        }

        // ---------- Fim da linha ----------

        /// <summary>Porque é que esta máquina não pode ficar aqui, ou null.</summary>
        public string RefuseGear(GearKind kind, Vector2Int c, int rot, Gear moving = null)
        {
            var all = Gear.Footprint(kind, c, rot);
            foreach (var p in all) if (grid.Barred(p, moving)) return all.Length == 1 ? "Aqui não cabe. Ocupa 1 célula." : all.Length == 2 ? "Aqui não cabe. São precisas 2 células livres, lado a lado." : $"Aqui não cabe. São precisas {all.Length / 2} × 2 células livres.";
            if (Gear.Tall(kind) && FactoryGrid.Level(c) == 0) foreach (var p in all)
            {
                if (grid.tubes.ContainsKey(p)) return "Passa aqui um tubo de tinta, e ela chega ao teto.";
            }
            return Gear.Grounded(kind) && FactoryGrid.Level(c) != 0 ? "Só fica no rés do chão: é lá que a empilhadora o vem buscar." : null;
        }

        public Gear PlaceGear(GearKind kind, Vector2Int c, int rot)
        {
            if (RefuseGear(kind, c, rot) is string no) { hud.Toast(no, true); return null; }
            if (Money + UnderPrice(Gear.Footprint(kind, c, rot)) < Gear.Price(kind)) { hud.Toast(Short(Gear.Price(kind)), true); return null; }
            Spend(Gear.Price(kind));
            return PutGear(Gear.Make(kind, c, rot, world));
        }

        Gear PutGear(Gear g)
        {
            Sit(g);
            foreach (var c in g.Feeds) if (grid[c] is Belt b && b.outs == 0) b.outs = 1 << g.rot;
            RefreshBelts();
            return g;
        }

        /// <summary>Uma caixa saiu da fábrica: cada peça vende-se como na saída, com um só aviso. Devolve o que se recebeu.</summary>
        internal int DeliverBox(List<PartItem> all, int boxes)
        {
            int start = Money;
            var o = orders.Current;
            int right = 0;
            hud.Quiet = true;
            try
            {
                foreach (var i in all)
                {
                    int was = Money;
                    bool ok = Deliver(i.Shape);
                    if (ok) right++;
                    Checker.End(i, ok ? 0 : Checker.Wrong, Money - was, ok ? null : "Peça diferente da pedida");
                }
            }
            finally { hud.Quiet = false; }
            string says = $"{(boxes == 1 ? "Uma caixa vendida" : $"{boxes} caixas vendidas")}: {all.Count} {(all.Count == 1 ? "peça" : "peças")}, +{Money - start} €";
            hud.Toast(orders.Current != o && o != null ? $"{says}. Encomenda «{o.title}» completa!" : right == 0 ? says + ". Não são as do pedido." : says, right == 0);
            return Money - start;
        }

        /// <summary>A sucata de um contentor saiu da fábrica.</summary>
        internal void Scrap(int euros, int pieces)
        {
            Money += euros;
            accounts.SoldScrap(euros);
            hud.Toast($"Sucata vendida: {pieces} {(pieces == 1 ? "peça" : "peças")}, +{euros} €", false);
        }

        // ---------- Arrefecer e reciclar vidro ----------

        /// <summary>Porque é que esta máquina de vidro não pode ficar aqui, ou null.</summary>
        public string RefusePlant(PlantKind kind, Vector2Int c, int rot, GlassPlant moving = null)
        {
            foreach (var p in GlassPlant.Footprint(c, rot)) if (grid.Barred(p, moving)) return "Aqui não cabe. São precisas 2 células livres, a direito.";
            if (kind == PlantKind.Secar && tubes.Over(GlassPlant.Footprint(c, rot))) return "Passa aqui um tubo de tinta, e a chaminé do túnel bate nele. Muda primeiro o tubo.";
            return kind == PlantKind.Reciclar && FactoryGrid.Level(c) != 0 ? "A de reciclar só fica no rés do chão: é lá que a empilhadora vem buscar a areia." : null;
        }

        public GlassPlant PlacePlant(PlantKind kind, Vector2Int c, int rot)
        {
            if (RefusePlant(kind, c, rot) is string no) { hud.Toast(no, true); return null; }
            if (Money + UnderPrice(GlassPlant.Footprint(c, rot)) < GlassPlant.Price(kind)) { hud.Toast(Short(GlassPlant.Price(kind)), true); return null; }
            Spend(GlassPlant.Price(kind));
            return PutPlant(new GlassPlant(kind, c, rot, world));
        }

        GlassPlant PutPlant(GlassPlant p)
        {
            Sit(p);
            // Um tapete que já acabava em frente à entrada fica ligado.
            if (grid[p.FeedCell] is Belt b && b.outs == 0) b.outs = 1 << p.rot;
            RefreshBelts();
            return p;
        }

        /// <summary>O que custa este caminho de tubo. Ao mudar um de sítio, as células que ele já tinha não se pagam outra vez.</summary>
        /// <returns>Negativo quando sobra tubo: é o que se recebe por ele.</returns>
        public int TubeCost(IReadOnlyList<Vector2Int> path, TubeKind kind, ICollection<Tube> moving = null, Tube from = null, Tube to = null)
        {
            int n = tubes.Fresh(path, moving, kind, from, to) - (moving?.Count ?? 0);
            return n >= 0 ? n * Tubes.Price(kind) : -(-n * Tubes.Price(kind) * Balance.TubeBack / 100);
        }

        /// <summary>Põe um tubo ao longo do caminho. Com moving, é o mesmo tubo que muda de sítio.</summary>
        public bool PlaceTube(IReadOnlyList<Vector2Int> path, TubeKind kind, List<Tube> moving = null, Tube from = null, Tube to = null)
        {
            if (path.Count < 2) return false;
            if (tubes.Refuse(path, kind, moving, from, to) is string no) { hud.Toast(no, true); return false; }
            int cost = TubeCost(path, kind, moving, from, to);
            if (cost > 0 && Money < cost) { hud.Toast(Short(cost), true); return false; }
            Spend(cost);
            if (moving != null) tubes.Cut(moving, false);
            tubes.Lay(path, kind, from, to);
            if (moving != null && tubes.Loose() is int spare && spare > 0) { Spend(-spare * Balance.TubeBack / 100); tubes.Refresh(); }
            if (cost < 0) hud.Toast($"Sobrou tubo. Recebes {Ui.Euro(-cost)}.", false);
            else if ((tubes.Inlet(path[0]) ?? tubes.Inlet(path[path.Count - 1])) is Machine m && m.Piped > 1) hud.Toast($"A cabine tem {m.Piped} tubos. Clica nela e em Cor para escolheres.", false);
            return true;
        }

        /// <summary>Apaga estes bocados de tubo e devolve parte do preço. Os que vão ao lado ficam.</summary>
        public int CutTubes(IEnumerable<Tube> cut)
        {
            int back = tubes.Cut(cut) * Balance.TubeBack / 100;
            Spend(-back);
            return back;
        }

        /// <summary>Quanto custa passar esta bomba para outra cor: a tinta que está no tubo perde-se.</summary>
        public int FlushCost(Pump p, int ink) => Tubes.FlushPrice(tubes.Lost(p, ink));

        /// <summary>Muda a cor de uma bomba. O tubo limpa-se sozinho, e as outras bombas do mesmo tubo mudam também.</summary>
        public bool InkPump(Pump p, int ink)
        {
            if (p.Ink == ink) return true;
            int cells = tubes.Lost(p, ink), cost = Tubes.FlushPrice(cells);
            if (cost > 0 && Money < cost) { hud.Toast(Short(cost), true); return false; }
            Money -= cost;
            accounts.Today.material += cost;
            if (tubes.At(p.cell) is Tube t) foreach (var o in tubes.PumpsOf(tubes.Net(t))) o.Fill(ink);
            p.Fill(ink);
            tubes.Refresh();
            if (cost > 0) hud.Toast($"O tubo limpou-se: perdeu-se a tinta de {(cells == 1 ? "1 célula" : cells + " células")}, {Ui.Euro(cost)}.", false);
            return true;
        }

        public bool CanPlace(Vector2Int c, int rot, MachineBlueprint bp = null)
        {
            foreach (var p in Machine.Footprint(c, rot, bp)) if (grid.Barred(p)) return false;
            return tubes.Refuse(bp, c, rot) == null;
        }

        /// <summary>Porque é que esta máquina não pode ficar neste chão. Null se pode.</summary>
        public string FloorNo(MachineBlueprint bp, Vector2Int c, int rot) =>
            bp.Winds ? FactoryGrid.Level(c) != 0 ? "A enroladora fica só no rés do chão, onde a empilhadora lhe troca o rolo de fio." : warehouse.RefuseSpace(new List<Vector2Int>(Machine.Footprint(c, rot, bp)))
            : bp.IsPlastic ? FactoryGrid.Level(c) != 0 ? "O forno de plástico fica só no rés do chão, onde a empilhadora lhe traz o grão." : warehouse.RefuseSpace(new List<Vector2Int>(Machine.Footprint(c, rot, bp)))
            : !bp.IsFurnace || floors.HoldsOven(Machine.Footprint(c, rot, bp)) ? null : "Nos níveis de cima, o forno só pode ficar em chão reforçado. Muda primeiro o chão.";

        /// <param name="aside">Ao lado do tapete: o braço tira as peças do que passa atrás e põe-nas no da frente.</param>
        public Machine PlaceMachine(MachineBlueprint bp, Vector2Int c, int rot, bool aside = false)
        {
            if (!CanPlace(c, rot, bp)) { hud.Toast(tubes.Refuse(bp, c, rot) is string over ? over : bp.IsBooth ? "Aqui não cabe. A cabine ocupa 2 por 2 células." : bp.Winds ? "Aqui não cabe. A enroladora precisa de 3 células em linha: o braço, a mesa e o rolo de fio." : bp.IsPlastic ? "Aqui não cabe. O forno de plástico precisa de 3 células em linha e mais 1 atrás, para o depósito." : bp.IsGlass ? "Aqui não cabe. Esta máquina ocupa 3 por 3 células." : bp.IsThrough ? "Aqui não cabe. São precisas 2 células livres, em fila: a do molde e, atrás, a da areia." : "Aqui não cabe. São precisas 2 células livres: a do tapete e a do braço.", true); return null; }
            if (FloorNo(bp, c, rot) is string no) { hud.Toast(no, true); return null; }
            if (Money + UnderPrice(Machine.Footprint(c, rot, bp)) < bp.Cost) { hud.Toast(Short(bp.Cost), true); return null; }
            Spend(bp.Cost);
            var made = new Machine(bp, c, rot, world, aside: aside);
            made.SetArm(1);
            return Put(made);
        }

        /// <summary>Compra a extensão do braço desta máquina. A máquina fica como está, com o que tem dentro.</summary>
        public bool ExtendArm(Machine m)
        {
            if (!m.HasArm || m.Extended) return false;
            if (Money < Balance.ExtendPrice) { hud.Toast(Short(Balance.ExtendPrice), true); return false; }
            Spend(Balance.ExtendPrice);
            m.Extend(Balance.ExtendPrice);
            hud.Toast($"Extensão montada em «{m.bp.name}»: o braço chega mais 30 cm.", false);
            return true;
        }

        /// <summary>Monta o óleo de corte ou a câmara no braço desta máquina.</summary>
        public bool FitExtra(Machine m, bool oil)
        {
            if (m.removed || (oil ? m.Oils || !Machine.CanOil(m.bp) : m.Sees || !m.CanSee)) return false;
            int price = oil ? Balance.OilPrice : Balance.EyePrice;
            if (Money < price) { hud.Toast(Short(price), true); return false; }
            Spend(price);
            if (oil) m.FitOil(); else m.FitEye();
            return true;
        }

        /// <summary>Monta o grampo na mesa desta máquina, se lá couber.</summary>
        public bool FitClamp(Machine m)
        {
            if (m.removed || m.clamp || m.ClampNo != null) return false;
            if (Money < Balance.ClampPrice) { hud.Toast(Short(Balance.ClampPrice), true); return false; }
            Spend(Balance.ClampPrice);
            m.FitClamp();
            return true;
        }

        /// <summary>O que custa encher o depósito de óleo desta máquina.</summary>
        public static int OilCost(Machine m) => m.Oils && m.oil < Balance.OilTank - 0.5f ? Mathf.CeilToInt((Balance.OilTank - m.oil) * Balance.OilLitre - 0.01f) : 0;
        public bool FillOil(Machine m)
        {
            int price = OilCost(m);
            if (price <= 0) return false;
            if (Money < price) { hud.Toast(Short(price), true); return false; }
            Spend(price);
            m.oil = Balance.OilTank;
            m.Core.Extras?.Level();
            return true;
        }

        /// <summary>Compra o nível seguinte de uma melhoria desta máquina: 0 velocidade, 1 energia, 2 manutenção.</summary>
        public bool Improve(Machine m, int which)
        {
            if (!m.HasArm || m.removed || m.levels[which] >= 2) return false;
            int price = Balance.ImprovePrice[which][m.levels[which] + 1];
            if (Money < price) { hud.Toast(Short(price), true); return false; }
            Spend(price);
            m.Improve(which, price);
            return true;
        }

        Machine Put(Machine m)
        {
            var (bp, c) = (m.bp, m.center);
            FactoryGrid.Paint(m.go, FactoryGrid.Level(c));
            Sit(m);
            // Um tapete que já acabava em frente à entrada fica ligado.
            if (!m.aside && !m.bp.IsPlastic && grid[m.FeedCell] is Belt b && b.outs == 0) b.outs = 1 << m.rot;
            for (int k = 0; k < 2 && bp.IsAssembler; k++)
                if (grid[m.Second - Dir.Cell(m.rot + k)] is Belt b2 && b2.outs == 0) b2.outs = 1 << ((m.rot + k) & 3);
            RefreshBelts();
            tubes.Refresh();
            return m;
        }

        /// <summary>Pode-se mudar para aqui? O lugar que a própria coisa ocupa conta como livre.</summary>
        public bool CanMove(Entity e, Vector2Int c, int rot)
        {
            if (e is Shelf s) return warehouse.RefuseMove(s, c, rot) == null;
            if (e is Dock d) return warehouse.RefuseDock(c, rot, d) == null;
            if (e is LiftStation l) return LiftFits(l.kind, c, rot, l, l.old);
            if (e is Pump w) return tubes.RefusePump(c, w.Ink, w) == null;
            if (e is Crossover x) return RefuseCross(x.kind, c, rot, x) == null;
            if (e is Vat a) return tubes.RefuseVat(a.kind, c, rot, a) == null;
            if (e is Bin t) return RefuseBin(c, t) == null;
            if (e is Turner u) return RefuseTurner(c, u) == null;
            if (e is Inspector v) return RefuseInspector(c, v) == null;
            if (e is Feeder source) return RefuseFeeder(c, source) == null;
            if (e is SenseBox box) return RefuseSense(c, box) == null;
            if (e is Checker k) return RefuseChecker(c, rot, k) == null;
            if (e is Oval ov) return RefuseOval(ov.length, c, rot, ov) == null;
            if (e is Sorter so) return RefuseSorter(c, rot, so) == null;
            if (e is GlassPlant q) return RefusePlant(q.kind, c, rot, q) == null;
            if (e is Gear gear) return RefuseGear(gear.kind, c, rot, gear) == null;
            if (e is BufferRack r) return RefuseRack(r.size, c, rot, r) == null;
            if (e is Machine b && tubes.Refuse(b.bp, c, rot) != null) return false;
            foreach (var p in e is Delivery ? Delivery.Footprint(c, rot) : (IEnumerable<Vector2Int>)Machine.Footprint(c, rot, (e as Machine)?.bp)) if (e is Machine ? grid.Barred(p, e) : grid.Taken(p, e)) return false;
            return !(e is Machine m) || FloorNo(m.bp, c, rot) == null;
        }

        /// <summary>Muda uma máquina, um elevador, uma estante, uma entrada ou a entrega de sítio, sem custos. Devolve-a no sítio novo, ou null se não couber.</summary>
        /// <param name="aside">Só nas máquinas: passa a ficar ao lado do tapete, ou deixa de estar. Sem isto, fica como estava.</param>
        public Entity Move(Entity e, Vector2Int c, int rot, bool? aside = null)
        {
            if (!CanMove(e, c, rot))
            {
                hud.Toast(e is Oval oval ? RefuseOval(oval.length, c, rot, oval) : e is Shelf k ? warehouse.RefuseMove(k, c, rot) : e is Dock n ? warehouse.RefuseDock(c, rot, n) : e is Pump w ? tubes.RefusePump(c, w.Ink, w) : e is Vat vat ? tubes.RefuseVat(vat.kind, c, rot, vat) : e is Crossover bridge ? RefuseCross(bridge.kind, c, rot, bridge) : e is Bin bin ? RefuseBin(c, bin) : e is Turner mesa ? RefuseTurner(c, mesa) : e is Inspector look ? RefuseInspector(c, look) : e is Feeder tap ? RefuseFeeder(c, tap) : e is SenseBox box0 ? RefuseSense(c, box0) : e is Checker judge ? RefuseChecker(c, rot, judge) : e is Sorter sorts ? RefuseSorter(c, rot, sorts) : e is BufferRack tall ? RefuseRack(tall.size, c, rot, tall) : e is GlassPlant cold ? RefusePlant(cold.kind, c, rot, cold) : e is Gear gear ? RefuseGear(gear.kind, c, rot, gear) : e is Machine u && tubes.Refuse(u.bp, c, rot) is string over ? over : e is LiftStation ? "Aqui não cabe. O elevador precisa do mesmo espaço livre em todos os níveis." : e is Delivery ? "Aqui não cabe. A entrega ocupa 2 por 3 células." : e is Machine o && FloorNo(o.bp, c, rot) is string no ? no : e is Machine { bp: { IsBooth: true } } ? "Aqui não cabe. A cabine ocupa 2 por 2 células." : "Aqui não cabe. São precisas 2 células livres.", true);
                return null;
            }
            if (e is Delivery) return MoveDelivery(c, rot);
            if (e is Dock entry)
            {
                grid.Shift(entry, () => entry.Sit(c, rot));
                DropLooseOuts();
                RefreshBelts();
                return entry;
            }
            int money = Money, built = accounts.Today.built;
            gaveBack = 0;
            Entity moved = null;
            if (e is Machine m)
            {
                RemoveEntity(m);
                var same = new Machine(m.bp, c, rot, world, m.Paid, m.Made, aside ?? m.aside) { id = m.id, Chosen = m.Chosen, free = m.free };
                same.SetArm(m.Arm);
                same.SetLevels(m.levels);
                same.SetDrive(m.Drive);
                same.SetWear(m.wear);
                same.SetExtras(m.oil, m.eye, m.caught, m.clamp);
                if (m.grain != null) same.grain?.Set(m.grain.Stock);
                moved = Put(same);
                tubes.Refresh();
            }
            else if (e is Pump p)
            {
                RemoveEntity(p);
                moved = PutPump(new Pump(p.Ink, c, rot, world, p.Paid, p.Used) { id = p.id });
            }
            else if (e is Crossover x)
            {
                RemoveEntity(x);
                moved = PutCross(new Crossover(x.kind, c, rot, world, x.Refund, x.Made, x.decks) { id = x.id });
            }
            else if (e is Vat q)
            {
                RemoveEntity(q);
                var t = new Vat(q.kind, c, rot, world, q.Refund) { id = q.id, Closed = q.Closed, Recipe = q.Recipe };
                if (!q.Mixes) t.Put(q.Ink, q.Litres, true);
                moved = PutVat(t);
            }
            else if (e is Turner r)
            {
                RemoveEntity(r);
                moved = PutTurner(new Turner(r.Turns, c, rot, world, r.Refund, r.Made) { id = r.id });
            }
            else if (e is Inspector n)
            {
                // Leva o histórico e a peça parada.
                var data = n.Data(c);
                RemoveEntity(n);
                moved = PutInspector(new Inspector(data, c, rot, world));
            }
            else if (e is Feeder source)
            {
                var data = source.Data(c);
                RemoveEntity(source);
                moved = PutFeeder(new Feeder(data, c, rot, world));
            }
            else if (e is SenseBox box)
            {
                var data = box.sense.Data(c, 0);
                RemoveEntity(box);
                moved = PutSense(new SenseBox(data, c, rot, world));
            }
            else if (e is Checker judge2)
            {
                var data = judge2.Data(c);
                RemoveEntity(judge2);
                moved = PutChecker(new Checker(data, c, rot, world));
            }
            else if (e is Oval ring)
            {
                // As peças voltam às estantes, e as áreas de carga ficam onde estavam.
                ring.Return(warehouse.Store);
                RemoveEntity(ring);
                moved = PutOval(new Oval(c, rot, ring.length, world, ring.Refund) { id = ring.id });
            }
            else if (e is Sorter sorter)
            {
                // Leva as regras e as contas.
                var data = sorter.Data(c);
                RemoveEntity(sorter);
                moved = PutSorter(new Sorter(data, c, rot, world));
            }
            else if (e is BufferRack rack)
            {
                // Leva as peças que tem guardadas.
                var data = rack.Data(c);
                RemoveEntity(rack);
                moved = PutRack(new BufferRack(data, c, rot, world));
            }
            else if (e is Gear g0)
            {
                // Leva o que tem dentro.
                var data = g0.Data(c);
                RemoveEntity(g0);
                moved = PutGear(Gear.Make(data, c, rot, world));
            }
            else if (e is GlassPlant y)
            {
                // Leva o que tem dentro, com o calor que tinha, e a areia já moída.
                var data = y.Data(c);
                y.TakeBox()?.Destroy();
                RemoveEntity(y);
                moved = PutPlant(new GlassPlant(data, c, rot, world));
            }
            else if (e is Bin b)
            {
                RemoveEntity(b);
                moved = PutBin(new Bin(c, rot, world, b.Refund, b.Gone) { id = b.id });
            }
            else if (e is Shelf s)
            {
                // Sai vazia: se não, o material ia para as outras estantes iguais e ficava a dobrar.
                int had = s.Count;
                for (int i = 0; i < Shelf.Slots; i++) s.Take(i)?.Destroy();
                RemoveEntity(s);
                var t = warehouse.Add(s.kind, c, rot, world, s.id, s.endless);
                t.Add(had);
                t.least = s.least;
                moved = t;
            }
            else if (e is LiftStation l)
            {
                var data = l.Data(l.origin);
                RemoveEntity(l);
                moved = PutLift(LiftStation.From(data, new Vector2Int(c.x, FactoryGrid.Z(c)), rot, world));
            }
            // As esperas e o seguir o pedido vão com ela.
            if (moved != null && moved != e)
            {
                (moved.gate, moved.held) = (e.gate, e.held);
                if (moved is Feeder to && e is Feeder was) to.Follow = was.Follow;
                grid.Touch();
            }
            Money = money + gaveBack;
            accounts.Today.built = built - gaveBack;
            return moved;
        }

        /// <summary>
        /// Coloca tapetes ao longo do caminho. Começar em cima de um tapete acrescenta-lhe uma saída (divisor);
        /// acabar num tapete junta as duas linhas.
        /// </summary>
        /// <param name="climbs">As células do caminho que são de uma subida ou descida (ver Climb).</param>
        public void PlaceBelts(IReadOnlyList<Vector2Int> path, bool free = false, IReadOnlyDictionary<Vector2Int, int> climbs = null)
        {
            if (PathNo(path, climbs) is string no) { hud.Toast(no, true); return; }
            bool poor = false;
            int price = Balance.BeltPrice(build.Kind);
            // Um clique num tapete, ou passar-lhe por cima, muda-o para a variante escolhida.
            var over = new List<Belt>();
            for (int i = path.Count == 1 ? 0 : 1; i < Mathf.Max(1, path.Count - 1); i++) if (grid[path[i]] is Belt old) over.Add(old);
            int Climbs(Vector2Int c) => climbs != null && climbs.TryGetValue(c, out int climb) ? climb : 0;
            int Cost(Vector2Int c) => Balance.BeltPrice(Climbs(c) == 0 ? build.Kind : Belt.Climbing(build.Kind)) + Balance.BeltHeight(FactoryGrid.Deck(c), Climbs(c));
            if (over.Count > 0) ChangeBelts(over, build.Kind, build.Corner, build.BeltLevel);
            var made = new List<Belt>();
            for (int i = 0; i < path.Count; i++)
            {
                if (grid.Free(path[i]))
                {
                    if (!free)
                    {
                        price = Cost(path[i]);
                        if (Money < price) { poor = true; break; }
                        Spend(price);
                    }
                    var b = new Belt(path[i], world, Climbs(path[i])) { free = free, kind = Climbs(path[i]) == 0 ? build.Kind : Belt.Climbing(build.Kind), corner = build.Corner, level = build.BeltLevel };
                    grid.Add(b);
                    made.Add(b);
                }
                if (i == 0 || !(grid[path[i - 1]] is Belt from)) continue;
                int d = Dir.From(path[i] - path[i - 1]);
                var to = grid[path[i]];
                if (from.climb != 0 || to is Belt { climb: not 0 }) { if (from.climb == 0) from.outs = i == 1 || from.row != null ? from.outs | 1 << d : 1 << d; if (to is Belt { climb: 0 } flat) flat.outs &= ~(1 << Dir.Opposite(d)); continue; }
                if (to is Belt next) next.outs &= ~(1 << Dir.Opposite(d));
                else if (to == null || !to.IsInput(path[i], d)) continue;
                // O primeiro tapete do caminho ganha uma saída; os do meio mudam de direção.
                // Uma faixa de um tapete largo segue como ia e ganha uma saída para o lado.
                from.outs = i - 1 == 0 || from.row != null ? from.outs | 1 << d : 1 << d;
            }
            if (path.Count > 1 && grid[path[path.Count - 1]] is Belt last && last.outs == 0)
            {
                int d = Dir.From(path[path.Count - 1] - path[path.Count - 2]);
                var ahead = last.Ahead(d);
                var e = grid[ahead];
                if (e != null && e.IsInput(ahead, d)) last.outs = 1 << d;
            }
            if (poor) hud.Toast(InDebt ? Short(price) : "Não há dinheiro para mais tapetes.", true);
            RefreshBelts();
            if (made.Count > 0 && build.BeltWide > 1 && !free) WidenBelts(made, build.BeltWide, build.BeltSide);
            if (!free && made.Count > 0)
            {
                var way = new Dictionary<Vector2Int, int>();
                foreach (var b in BeltLanes.Whole(made)) way[b.cell] = b.outs;
                var ends = EndsAt(way);
                foreach (var (b, d) in ends) b.outs |= 1 << d;
                if (ends.Count > 0) RefreshBelts();
            }
            if (!free) Warn(made.Count > 0 ? made : over);
        }

        /// <summary>Porque é que este caminho não se pode fazer, ou null. Uma subida só se faz inteira.</summary>
        public string PathNo(IReadOnlyList<Vector2Int> path, IReadOnlyDictionary<Vector2Int, int> climbs)
        {
            foreach (var c in path)
            {
                bool climb = climbs != null && climbs.ContainsKey(c);
                if (grid[c] is Belt { climb: not 0 } && (climb || path.Count > 1)) return "Aqui já há uma subida. Um tapete liga-se antes ou depois dela.";
                if (!climb) { if (FactoryGrid.Deck(c) > 0 && grid[c] == null && grid.HighNo(c) is string high) return high; continue; }
                var top = FactoryGrid.Up(c, 1);
                if (!FactoryGrid.Inside(c)) return "A subida não cabe dentro da fábrica. Cada altura precisa de 3 células a direito.";
                if ((FactoryGrid.Deck(c) > 0 ? grid.HighNo(c) : null) is string no) return no;
                if (grid.HighNo(top) is string roof) return roof;
                if (grid[c] != null || grid[top] != null) return "A subida não cabe aqui: há outra coisa no caminho. Cada altura precisa de 3 células livres a direito.";
                if (grid.Over(FactoryGrid.Ground(c)) is Crossover over) return over.Hops ? "Por baixo do mini elevador não dá para subir." : "Por baixo da ponte não dá para subir.";
            }
            return null;
        }

        /// <summary>
        /// Os tapetes sem saída que acabam virados para estas células novas, e a direção deles. São os que ficam ligados quando
        /// se põe um tapete à frente deles.
        /// </summary>
        /// <param name="cells">Cada célula nova, com os lados por onde ela sai.</param>
        public List<(Belt belt, int way)> EndsAt(Dictionary<Vector2Int, int> cells)
        {
            var all = new List<(Belt, int)>();
            foreach (var c in cells)
                for (int d = 0; d < 4; d++)
                {
                    var at = c.Key - Dir.Cell(d);
                    if ((c.Value >> Dir.Opposite(d) & 1) != 0 || cells.ContainsKey(at) || !(grid[at] is Belt b)) continue;
                    // Um tapete largo acaba na última fila, se ainda não sai por nenhuma das faixas dela.
                    bool ends = b.row == null ? b.outs == 0 && (b.Ins >> d & 1) != 0 : b.row.next == null && d == b.B && !b.row.cells.Exists(n => n.HasOut(n.B));
                    if (ends) all.Add((b, d));
                }
            return all;
        }

        public void RemoveEntity(Entity e) => RemoveThings(new[] { e });

        /// <summary>Apaga várias coisas de uma vez e devolve o dinheiro delas.</summary>
        public void RemoveThings(IReadOnlyList<Entity> things)
        {
            zones.CountMade();
            bool any = false, lift = false;
            foreach (var e in BeltLanes.Whole(things))
            {
                if (e.removed || !e.Removable) continue;
                any = true;
                lift |= e is LiftStation || e is BufferRack { size: { Floors: > 1 } };
                Take(e);
            }
            if (!any) return;
            if (lift) { Floors.Build(world, grid); floors.Fit(); }
            DropLooseOuts();
            RefreshBelts();
            tubes.Refresh();
        }

        void Take(Entity e)
        {
            Spend(-e.Refund);
            if (e is Dock d)
            {
                d.Return(warehouse.Store);
                warehouse.docks.Remove(d);
            }
            (e as GlassPlant)?.Return();
            (e as Gear)?.Settle();
            (e as Oval)?.Return(warehouse.Store);
            grid.Remove(e);
            if (e is Shelf s)
            {
                // O material foi pago: passa para as outras estantes dele.
                warehouse.shelves.Remove(s);
                int lost = s.Count > 0 && !s.endless ? warehouse.Store(s.kind, s.Count) : 0;
                if (lost > 0) hud.Toast($"Sem outra estante com lugar, {(lost == 1 ? "perdeu-se" : "perderam-se")} {RawLoad.Title(s.kind, lost)}.", true);
            }
        }

        // ---------- Grupos e seleção ----------

        /// <summary>Junta estes tapetes num grupo com nome. Cada tapete só pode estar num.</summary>
        public BeltGroup GroupBelts(IReadOnlyList<Belt> belts, string name) => groups.Make(name, belts);
        /// <summary>Junta estas coisas todas num grupo novo.</summary>
        public BeltGroup GroupThings(IReadOnlyList<Entity> things, string name = null) => groups.Make(name, things, true);
        public void RenameGroup(BeltGroup g, string name) => groups.Rename(g, name);
        public void BreakGroup(BeltGroup g) => groups.Break(g);

        /// <summary>Muda o tipo, os cantos ou o nível destes tapetes todos. Null deixa como está. Outro tipo paga, ou devolve, a diferença de preço.</summary>
        public bool ChangeBelts(IReadOnlyList<Belt> belts, ConveyorKind? kind, CornerKind? corner, int? level = null)
        {
            var all = BeltLanes.Whole(belts);
            int cost = 0;
            ConveyorKind To(Belt b, ConveyorKind k) => b.climb == 0 ? k : Belt.Climbing(k);
            if (kind is ConveyorKind k) foreach (var b in all) cost += Belt.Worth(To(b, k), b.resist, b.free) - Belt.Worth(b.kind, b.resist, b.free);
            if (cost > 0 && Money < cost) { hud.Toast(Short(cost), true); return false; }
            if (cost != 0) Spend(cost);
            foreach (var b in all)
            {
                if (kind != null && kind != b.kind) b.Forget();
                (b.kind, b.corner, b.level) = (kind is ConveyorKind to ? To(b, to) : b.kind, corner ?? b.corner, Mathf.Clamp(level ?? b.level, 0, Balance.BeltLevels - 1));
            }
            RefreshBelts();
            if (kind != null) Warn(all);
            return true;
        }

        /// <summary>Põe um ecrã na berma deste tapete, para este lado.</summary>
        public bool PlaceGauge(Belt b, int side)
        {
            if (b.gauge != 0) return false;
            if (Gauge.Refuse(grid, b, side) is string no) { hud.Toast(no + ".", true); return false; }
            if (Money < Balance.GaugePrice) { hud.Toast(Short(Balance.GaugePrice), true); return false; }
            Spend(Balance.GaugePrice);
            b.gauge = side + 1;
            b.FitGauge(grid);
            return true;
        }

        /// <summary>Tira o ecrã deste tapete e devolve o que custou.</summary>
        public void RemoveGauge(Belt b)
        {
            if (b.gauge == 0) return;
            b.gauge = 0;
            b.FitGauge(grid);
            Spend(-Balance.GaugePrice);
        }

        /// <summary>O cursor da velocidade destes tapetes, em percentagem do máximo.</summary>
        public void PaceBelts(IReadOnlyList<Belt> belts, int pace)
        {
            foreach (var b in BeltLanes.Whole(belts)) b.pace = Mathf.Clamp(pace, Balance.MinPace, 100);
            this.belts.Runs.Dirty = true;
        }

        /// <summary>O que custa pôr estes tapetes neste nível de resistência. Os que já lá estão não pagam.</summary>
        public static int ToughPrice(IReadOnlyList<Belt> belts, int resist)
        {
            int cost = 0;
            foreach (var b in BeltLanes.Whole(belts)) cost += Mathf.Max(0, Balance.BeltResistPrice(resist) - Balance.BeltResistPrice(b.resist));
            return cost;
        }

        /// <summary>Melhora a resistência destes tapetes e o peso que levam sem se gastarem mais. Nunca baixa.</summary>
        public bool ToughenBelts(IReadOnlyList<Belt> belts, int resist)
        {
            resist = Mathf.Clamp(resist, 0, Balance.ResistLevels - 1);
            int cost = ToughPrice(belts, resist);
            if (cost == 0) return false;
            if (Money < cost) { hud.Toast(Short(cost), true); return false; }
            Spend(cost);
            foreach (var b in BeltLanes.Whole(belts)) if (b.resist < resist) { b.resist = resist; b.Forget(); }
            this.belts.Runs.Dirty = true;
            return true;
        }

        /// <summary>Põe estes tapetes com 1, 2 ou 3 células de largura. Paga-se cada célula nova; as que se tiram são devolvidas.</summary>
        /// <param name="side">1 para a direita de quem anda com o tapete, -1 para a esquerda.</param>
        public bool WidenBelts(IReadOnlyList<Belt> belts, int wide, int side)
        {
            var plan = BeltLanes.Widen(grid, belts, Mathf.Clamp(wide, 1, 3), side < 0 ? -1 : 1);
            if (plan.no == null && plan.cost > 0 && Money < plan.cost) plan.no = Short(plan.cost);
            if (plan.no != null) { hud.Toast(plan.no, true); return false; }
            foreach (var b in plan.gone) Take(b);
            foreach (var b in plan.leads) b.lanes = 0;
            foreach (var p in plan.cells)
            {
                var like = p.Value.like;
                if (!(grid[p.Key] is Belt b))
                {
                    b = new Belt(p.Key, world, like.climb) { kind = like.kind, level = like.level, pace = like.pace, resist = like.resist, group = like.group, wear = like.wear };
                    Spend(Balance.BeltPrice(b.kind) + Balance.BeltResistPrice(b.resist) + Balance.BeltHeight(FactoryGrid.Deck(b.cell), b.climb));
                    grid.Add(b);
                }
                (b.lanes, b.corner) = (p.Value.lanes, CornerKind.Curva);
            }
            DropLooseOuts();
            RefreshBelts();
            return true;
        }

        /// <summary>Diz logo se o que vai chegar a estes tapetes para ou os gasta depressa.</summary>
        void Warn(IReadOnlyList<Belt> some)
        {
            foreach (var b in some)
                if (BeltRules.Warning(b) is string no) { hud.Toast(no, true); return; }
        }

        // ---------- Manutenção dos tapetes ----------

        /// <summary>Deixa como novos estes tapetes, ou todos.</summary>
        public void CareBelts(IReadOnlyList<Belt> some = null)
        {
            bool all = some == null;
            if (all) { var belts = new List<Belt>(); foreach (var e in grid.entities) if (e is Belt b) belts.Add(b); some = belts; }
            care.Renew(some);
            bool lifts = false;
            if (all) foreach (var e in grid.entities) if (e is LiftStation l) { l.wear = l.fault = l.broken = 0; lifts = true; }
            hud.Toast($"Manutenção feita. Os tapetes{(lifts ? " e os elevadores" : "")} estão como novos.", false);
        }

        public void RepairBelts(IReadOnlyList<Belt> some)
        {
            care.Repair(some);
            hud.Toast("Tapete reparado.", false);
        }

        public bool BuyCare()
        {
            if (care.Auto) return false;
            if (Money < Balance.CarePrice) { hud.Toast(Short(Balance.CarePrice), true); return false; }
            Spend(Balance.CarePrice);
            care.Auto = true;
            hud.Toast("Manutenção automática comprada. Os tapetes e os elevadores deixam de se gastar.", false);
            return true;
        }

        /// <summary>Liga ou desliga estas coisas, e só estas.</summary>
        public void SwitchThings(IReadOnlyList<Entity> things, bool on)
        {
            var cells = new List<Vector2Int>();
            foreach (var e in things) cells.AddRange(e.cells);
            power.Switch(cells, on);
            hud.Toast(on ? "Ligado." : "Desligado. Deixa de gastar luz e água.", false);
        }

        /// <summary>Guarda estas máquinas, tapetes e elevadores, ou pega neles para os mudar de sítio.</summary>
        public StoredLine StoreThings(int level, IReadOnlyList<Entity> things, string name)
        {
            var line = lines.Store(level, things);
            if (line == null) hud.Toast("Aqui não há nada para guardar.", true);
            else if (name != null) line.name = name;
            return line;
        }

        /// <summary>Os tapetes que iam dar a uma coisa que já não está lá deixam de ter essa saída.</summary>
        internal void DropLooseOuts()
        {
            foreach (var other in grid.entities)
                if (other is Belt { climb: 0 } b)
                    for (int d = 0; d < 4; d++)
                        if (b.HasOut(d) && (grid[b.Ahead(d)] == null || grid[b.Ahead(d)] is Belt { climb: not 0 } up && !up.IsInput(b.Ahead(d), d))) b.outs &= ~(1 << d);
        }

        Delivery MoveDelivery(Vector2Int c, int rot)
        {
            grid.Remove(delivery);
            DropLooseOuts();
            grid.Add(delivery = new Delivery(world, c, rot) { id = delivery.id });
            // Um tapete que já acabava em frente à entrada nova fica ligado.
            if (grid[c - Dir.Cell(rot)] is Belt b && b.outs == 0) b.outs = 1 << (rot & 3);
            RefreshBelts();
            return delivery;
        }

        /// <summary>Muda sempre que os tapetes ou o que está à volta deles mudam.</summary>
        public int BeltsVersion { get; private set; }

        /// <summary>O que a saída dos camiões paga agora por uma peça destas.</summary>
        public int PriceOf(PartShape s) => orders.Current.Accepts(s) ? orders.Current.price : orders.PastFor(s) is Order o ? o.PastPrice : ScrapPrice;

        public void RefreshBelts()
        {
            BeltLanes.Fit(grid);
            foreach (var e in grid.entities) if (e is Belt b) b.Rebuild(grid);
            int fell = 0;
            foreach (var e in grid.entities) if (e is Belt { gauge: not 0 } b && !b.FitGauge(grid)) fell++;
            if (fell > 0)
            {
                Spend(-Balance.GaugePrice * fell);
                hud?.Toast(fell == 1 ? $"O ecrã do tapete saiu, porque ali já não tem onde ficar. Recebeste {Ui.Euro(Balance.GaugePrice)}." : $"{fell} ecrãs de tapete saíram, porque ali já não têm onde ficar. Recebeste {Ui.Euro(Balance.GaugePrice * fell)}.", false);
            }
            int lost = 0;
            foreach (var e in grid.entities)
                if (e is Belt { Sense: Sense s } b && !b.FitSense(grid)) { lost++; Spend(-Sense.Price(s.kind)); b.Unhang(); }
            if (lost > 0)
            {
                grid.Touch();
                hud?.Toast(lost == 1 ? "Um sensor do tapete saiu, porque ali já não tem onde ficar. Recebeste o que custou." : $"{lost} sensores dos tapetes saíram, porque ali já não têm onde ficar. Recebeste o que custaram.", false);
            }
            belts.Runs.Dirty = true;
            BeltsVersion++;
            groups?.Tidy();
            power?.Fit();
            zones?.Fit();
            if (hud != null && shelf != null && warehouse.JustCut() is Dock cut) hud.Toast($"Isto corta o caminho da empilhadora até à {warehouse.NameOf(cut)}. Deixa-lhe uma passagem livre.", true);
        }

        public void BuildExample()
        {
            if (dock.cell != Dock.Home || dock.rot != 1 || Delivery.In.y != Dock.Out.y || Delivery.Way != 1 || Delivery.In.x < 12) { hud.Toast("A linha de exemplo só dá com a entrada no sítio do costume e a entrega em frente.", true); return; }
            for (int x = Dock.Out.x; x < Delivery.In.x; x++)
                for (int z = 6; z <= 8; z++)
                    if (!grid.Free(new Vector2Int(x, z))) { hud.Toast("Apaga primeiro o que está na fila do meio.", true); return; }
            var half = new MachineBlueprint { name = "Corte ao meio", steps = { new ToolStep { type = ToolType.Lamina, offcut = Offcut.Saida1 } } };
            var bp = library.items.Find(b => b.name == half.name) ?? half;
            if (PlaceMachine(bp, new Vector2Int(9, 7), 1) == null) return;
            Straight(Dock.Out, new Vector2Int(8, 7));
            Straight(new Vector2Int(10, 7), Delivery.In);
            SetRaw(RawForm.Cubo);
            // Uma estante já com uma carga, para a linha arrancar, e um camião a caminho com o resto.
            if (warehouse.HasShelf(RawForm.Cubo) || !warehouse.FindSpot(out var at, out int rot)) return;
            warehouse.Add(RawForm.Cubo, at, rot, world);
            warehouse.Store(RawForm.Cubo, Warehouse.LoadSize);
            warehouse.Order(RawForm.Cubo, 12);
        }

        /// <summary>Só para os ensaios: uma estante deste material que nunca se esvazia, e a linha a usá-lo.</summary>
        public void Supply(RawKind kind)
        {
            foreach (var s in warehouse.shelves.ToArray()) if (s.kind != kind) RemoveEntity(s);
            if (!warehouse.HasShelf(kind) && warehouse.FindSpot(out var at, out int rot)) warehouse.Add(kind, at, rot, world);
            warehouse.Endless = true;
            // O que sobrou do ensaio anterior não entra neste.
            if (dock.Wanted != kind) dock.ClearStock();
            SetRaw(kind);
        }

        // ---------- Linhas guardadas ----------

        /// <summary>Guarda as máquinas, os tapetes e os elevadores deste retângulo. Não custa nem devolve dinheiro.</summary>
        public StoredLine StoreLine(int level, RectInt r)
        {
            var line = lines.Store(level, r);
            if (line == null) hud.Toast("Aqui não há nada para guardar.", true);
            return line;
        }

        public bool PutLine(StoredLine line, int level, Vector2Int spot, int turn)
        {
            int cost = line.copy ? line.Value : 0;
            if (cost > 0 && Money < cost && lines.Fits(line, level, spot, turn)) { hud.Toast(Short(cost), true); return false; }
            if (lines.Put(line, level, spot, turn))
            {
                if (cost > 0) Spend(cost);
                return true;
            }
            hud.Toast(lines.Refusal(line, level, spot, turn), true);
            return false;
        }

        /// <summary>Pega numa zona com nome e em tudo o que lá está, para a pôr noutro sítio.</summary>
        public StoredLine LiftZone(ZoneData z) => lines.Store(z);

        /// <summary>Volta a pôr no sítio de onde saiu. Entretanto pode ter lá ficado outra coisa: então continua guardada.</summary>
        public void ReturnLine(StoredLine line)
        {
            if (!lines.Put(line, line.level, line.HomeSpot, 0)) hud.Toast($"{line.name} ficou guardada. Está em Máquinas, em \"Guardadas\".", false);
        }

        public void RenameLine(StoredLine line, string name) => line.name = string.IsNullOrWhiteSpace(name) ? "Linha" : name;

        /// <summary>Vende uma linha guardada pelo mesmo que se recebia ao apagá-la da fábrica.</summary>
        public void SellLine(StoredLine line)
        {
            if (!lines.all.Remove(line)) return;
            groups.Tidy();
            Spend(-line.Value);
            hud.Toast(line.Value > 0 ? $"{line.name} vendida: +{Ui.Euro(line.Value)}." : $"{line.name} apagada.", false);
        }

        // ---------- Zonas e marcações ----------

        /// <summary>Uma zona com nome, com a faixa à volta e a placa. Não ocupa células.</summary>
        public ZoneData AddZone(int level, RectInt r, string name, int color)
        {
            if (zones.Refuse(level, r) is string no) { hud.Toast(no, true); return null; }
            if (Money < Balance.ZonePrice) { hud.Toast(Short(Balance.ZonePrice), true); return null; }
            Spend(Balance.ZonePrice);
            var z = new ZoneData { name = string.IsNullOrWhiteSpace(name) ? zones.NewName() : name.Trim(), color = color, level = level, Rect = r };
            zones.Add(z);
            return z;
        }

        public void RemoveZone(ZoneData z) => zones.Remove(z);

        public void PaintZone(ZoneData z, int color)
        {
            z.color = color;
            zones.Show(z);
        }

        /// <summary>Muda o nome. As placas só se refazem com Show, para não ser a cada letra.</summary>
        public void RenameZone(ZoneData z, string name) => z.name = string.IsNullOrWhiteSpace(name) ? "Zona" : name.Trim();

        public void RemoveMark(MarkData m) => zones.Remove(m);

        /// <summary>Muda o que uma placa de pé diz, e a cor dela. Não se paga outra vez.</summary>
        public void WriteSign(MarkData m, string text, int color)
        {
            (m.text, m.color) = (string.IsNullOrWhiteSpace(text) ? "Aviso" : text.Trim(), color);
            zones.Show(m);
        }

        /// <summary>Pinta ou põe uma marcação e paga-a. Falso se não puder ficar aqui ou se faltar dinheiro.</summary>
        public bool AddMark(MarkData m)
        {
            if (!Zones.Fits(m)) return false;
            if (Money < m.Price) { hud.Toast(Short(m.Price), true); return false; }
            Spend(m.Price);
            zones.Add(m);
            return true;
        }

        // ---------- Empilhadoras ----------

        /// <summary>Junta uma empilhadora à fábrica. São todas grátis.</summary>
        public Forklift AddForklift(int type)
        {
            var f = warehouse.AddTruck(type);
            hud.Toast(f == null ? $"Já tens {Warehouse.MaxTrucks} empilhadoras, que é o máximo." : $"{warehouse.NameOf(f)}: já está no armazém.", f == null);
            return f;
        }

        /// <summary>Tira uma empilhadora. Fica sempre pelo menos uma.</summary>
        public bool RemoveForklift(Forklift f)
        {
            if (warehouse.trucks.Count < 2) { hud.Toast("Tem de ficar pelo menos uma empilhadora.", true); return false; }
            if (build.Mode == BuildMode.Route) build.SetMode(BuildMode.Select);
            string name = warehouse.NameOf(f);
            warehouse.RemoveTruck(f);
            hud.Toast($"{name}: saiu da fábrica.", false);
            return true;
        }

        ForkliftFloor seatFloor;
        /// <summary>O posto de condução, enquanto o jogador vai numa empilhadora.</summary>
        public DriveBench Seat { get; private set; }
        public ForkliftFloor SeatFloor => seatFloor;
        public bool Driving => Seat != null;

        /// <summary>O jogador entra numa empilhadora e passa a conduzi-la. A fábrica continua a andar.</summary>
        public void DriveForklift(Forklift f)
        {
            if (Driving || !f.Drivable) return;
            build.SetMode(BuildMode.Select);
            if (ViewLevel != 0) ShowLevel(0);
            seatFloor = new ForkliftFloor(this, world, f);
            Seat = new DriveBench(this, world, seatFloor.yard, hud.SetWorkshop, true);
            Seat.BuildUi(GetComponent<UIDocument>().rootVisualElement);
            Seat.Enter(0);
        }

        /// <summary>Sai da empilhadora, que volta a trabalhar sozinha.</summary>
        public void LeaveForklift()
        {
            if (!Driving) return;
            if (Seat.Seated) Seat.Leave();
            Seat = null;
            seatFloor.Close();
            seatFloor = null;
        }

        /// <param name="over">O rato está por cima de um painel.</param>
        /// <param name="deaf">Num ensaio: o rato e o teclado não contam.</param>
        internal void Drive(float dt, bool over, bool deaf = false)
        {
            seatFloor.Look();
            Seat.Tick(Mathf.Min(dt, 0.1f), true, over, deaf);
            if (!Seat.Seated) LeaveForklift();
            else if (seatFloor.Truck.Manual) seatFloor.Truck.Follow();
        }

        // ---------- Andar a pé ----------

        Stroll stroll;
        public Stroll Stroll => stroll;
        public bool Walking => stroll != null;

        /// <summary>Desce à fábrica, no sítio livre mais perto de onde a câmara está a olhar.</summary>
        public void StartWalking()
        {
            if (Walking || Serving || Driving || workshop.IsOpen || showroom.IsOpen) return;
            build.SetMode(BuildMode.Select);
            build.Drop();
            hud.ShowMenu(false);
            stroll = new Stroll(this, rig.Aim.pivot, rig.Aim.yaw);
        }

        public void StopWalking()
        {
            if (!Walking) return;
            var s = stroll;
            stroll = null;
            s.Leave();
        }

        // ---------- Manutenção dos braços ----------

        ArmService service;
        public ArmService Service => service;
        public bool Serving => service != null;

        /// <summary>Paga uma peça nova para um braço. Conta como manutenção do dia, e não como obra.</summary>
        internal void PayParts(int price) { Money -= price; accounts.Today.parts += price; }

        /// <summary>Troca já as peças gastas deste braço, pelo preço inteiro.</summary>
        public bool CareArm(Machine m)
        {
            var due = ArmCare.Due(m.wear);
            if (due.Count == 0) return false;
            int price = ArmCare.Price(due, false);
            if (Money < price) { hud.Toast(Short(price), true); return false; }
            PayParts(price);
            foreach (int z in due) m.wear[z] = 0;
            hud.Toast($"Manutenção feita em «{m.bp.name}», por {Ui.Euro(price)}: {string.Join(", ", due.ConvertAll(z => Balance.ArmParts[z].ToLower()))}.", false);
            return true;
        }

        /// <summary>Abre a manutenção à mão deste braço.</summary>
        public void StartServing(Machine m)
        {
            if (Walking || Serving || Driving || workshop.IsOpen || showroom.IsOpen || !m.HasArm || m.removed) return;
            build.SetMode(BuildMode.Select);
            build.Drop();
            hud.ShowMenu(false);
            service = new ArmService(this, m);
        }

        public void StopServing()
        {
            if (!Serving) return;
            var s = service;
            service = null;
            s.Leave();
        }

        // ---------- Trajetos das empilhadoras ----------

        /// <summary>Desenha ou apaga um bocado do trajeto de uma empilhadora. É grátis.</summary>
        /// <param name="who">O lugar dela na lista: ao princípio, 0 é a amarela e 1 a laranja.</param>
        public void PaintTrack(int who, List<Vector2Int> cells, bool erase) => warehouse.trucks[who].track.Paint(cells, erase);
        /// <summary>Apaga o trajeto todo: a empilhadora volta a andar por onde quiser.</summary>
        public void ClearTrack(int who) => warehouse.trucks[who].track.Clear();

        // ---------- Estantes ----------

        /// <summary>
        /// Enquanto o jogo se faz, cada material tem uma estante que nunca acaba, para se poder experimentar tudo. Cada uma só se dá uma vez.
        /// A que não couber fica para a próxima vez que o jogo abrir.
        /// </summary>
        void EndlessGift() { if (saveFolder == null ? !Application.isEditor && many : endlessInTests) GiveShelves(); }
        internal void GiveShelves()
        {
            var left = new List<string>();
            foreach (var m in Warehouse.Materials)
            {
                if ((gifts & 1 << (int)m) != 0) continue;
                if (!warehouse.FindSpot(out var at, out int rot)) { left.Add(m.ToString().ToLower()); continue; }
                warehouse.Add(Warehouse.Kind(RawForm.Cubo, m), at, rot, world, 0, true);
                gifts |= 1 << (int)m;
            }
            if (left.Count > 0) hud.Toast($"Não coube a estante sem fim de {string.Join(", ", left)}. Aumenta a zona das estantes em Espaço e volta a abrir o jogo.", true);
        }

        public Shelf PlaceShelf(RawKind kind, Vector2Int c, int rot)
        {
            string no = warehouse.Refuse(c, rot);
            if (no != null) { hud.Toast(no, true); return null; }
            return warehouse.Add(kind, c, rot, world);
        }

        // ---------- Chão ----------

        /// <summary>Muda o chão de um retângulo de células deste nível. Pode ter coisas em cima. Não devolve o chão antigo.</summary>
        public bool LayFloor(int level, RectInt r, int finish)
        {
            int n = floors.Changes(level, r, finish), price = floors.Price(level, r, finish);
            if (n == 0) { hud.Toast("Esta zona já tem este chão.", true); return false; }
            if (finish != FloorPlan.Steel && OvenOver(level, r)) { hud.Toast("Aqui há um forno. Nos níveis de cima, ele tem de ficar em chão reforçado.", true); return false; }
            if (price > 0 && Money < price) { hud.Toast(Short(price), true); return false; }
            Spend(price);
            floors.Lay(level, r, finish);
            hud.Toast($"{FloorFinish.All[finish].name} em {(n == 1 ? "1 célula" : n + " células")}: {(price == 0 ? "sem custos" : "-" + Ui.Euro(price))}.", false);
            return true;
        }

        bool OvenOver(int level, RectInt r)
        {
            if (level > 0) foreach (var c in r.allPositionsWithin) if (grid[FactoryGrid.On(level, c)] is Machine m && m.bp.IsFurnace) return true;
            return false;
        }

        // ---------- Níveis e elevadores ----------

        public void ShowLevel(int level)
        {
            level = Mathf.Clamp(level, 0, FactoryGrid.Levels - 1);
            if (level != ViewLevel)
            {
                ViewLevel = level;
                // Um tapete a meio não passa de um nível para o outro.
                build.Refresh();
            }
            rig.ShowLevel(level);
            hud.RefreshLevels();
        }

        /// <summary>
        /// Só para os ensaios: muda o número de níveis sem pagar, com a forma do rés do chão. Só tira os que estão vazios.
        /// </summary>
        public bool SetLevels(int n)
        {
            n = Mathf.Clamp(n, 1, Lift.MaxLevels);
            if (n == FactoryGrid.Levels) return true;
            var lifts = new List<LiftStation>();
            foreach (var e in grid.entities)
            {
                if (e is LiftStation s) { lifts.Add(s); continue; }
                if (e is BufferRack r && FactoryGrid.Level(r.cell) < n) continue;
                if (!e.cells.Exists(c => FactoryGrid.Level(c) >= n) && !grid.tubes.Keys.Any(c => FactoryGrid.Level(c) >= n)) continue;
                hud.Toast("O último nível ainda tem coisas lá. Apaga-as primeiro.", true);
                return false;
            }
            if (n == 1 && lifts.Count > 0) { hud.Toast("Apaga primeiro os elevadores.", true); return false; }
            FactoryGrid.SetLevels(n);
            Reland();
            return true;
        }

        // ---------- Espaço ----------

        /// <summary>A fábrica mudou de forma: refaz o edifício à volta dela. Nada do que está montado sai do sítio.</summary>
        void Reland()
        {
            foreach (var e in grid.entities)
            {
                if (e is BufferRack r)
                {
                    foreach (var c in r.cells) grid.map.Remove(c);
                    r.Sit();
                    foreach (var c in r.cells) grid.map[c] = r;
                    continue;
                }
                if (!(e is LiftStation s) || s.Levels == LiftStation.Reach(s.kind, s.origin, s.rot)) continue;
                foreach (var c in s.cells) grid.map.Remove(c);
                s.Resize();
                foreach (var c in s.cells) grid.map[c] = s;
            }
            warehouse.PlaceYard();
            Hangar.Resize(world);
            room.Retake();
            Floors.Build(world, grid);
            floors.Fit();
            shelf.Place();
            DropLooseOuts();
            RefreshBelts();
            tubes.Redraw();
            rig.Limit();
            ShowLevel(ViewLevel);
        }

        /// <summary>Troca as paredes. É de graça e guarda-se com a fábrica.</summary>
        public void SetWalls(int kind)
        {
            kind = Mathf.Clamp(kind, 0, Hangar.Kinds.Length - 1);
            if (kind == Hangar.Kind) return;
            Hangar.Kind = kind;
            Hangar.Resize(world);
            room.Retake();
        }

        /// <summary>Aumenta a fábrica com as células deste retângulo que ainda não são dela. Paga-se uma vez.</summary>
        public bool BuySpace(int level, RectInt r)
        {
            var o = Land.Buy(level, r);
            if (o.no != null) { hud.Toast(o.no, true); return false; }
            if (level > 0 && o.cells.Exists(c => grid.Covered(c - new Vector2Int(0, FactoryGrid.Stride), 2))) { hud.Toast("Por baixo há tapetes que sobem mais do que uma altura. Apaga-os primeiro.", true); return false; }
            if (level > 0 && o.cells.Exists(c => grid[c - new Vector2Int(0, FactoryGrid.Stride)] is Gear g && Gear.Tall(g.kind))) { hud.Toast("Por baixo há uma embalagem, que é mais alta do que um andar. Muda-a primeiro.", true); return false; }
            if (Money < o.price) { hud.Toast(Short(o.price), true); return false; }
            Spend(o.price);
            FactoryGrid.Extend(o.cells);
            Reland();
            hud.Toast($"Mais {(o.cells.Count == 1 ? "1 célula" : o.cells.Count + " células")}{(level > 0 ? $" no nível {level + 1}" : "")}: -{Ui.Euro(o.price)}.", false);
            return true;
        }

        /// <summary>Tira estas células à fábrica, se estiverem vazias. Não devolve o dinheiro.</summary>
        public bool GiveSpace(int level, RectInt r)
        {
            var o = Land.GiveBack(grid, level, r);
            if (o.no != null) { hud.Toast(o.no, true); return false; }
            FactoryGrid.Shrink(o.cells);
            Reland();
            hud.Toast(level >= FactoryGrid.Levels ? $"Andar {level + 1} removido." : $"Menos {(o.cells.Count == 1 ? "1 célula" : o.cells.Count + " células")}.", false);
            return true;
        }

        /// <summary>Aumenta a zona das estantes, ao mesmo preço da fábrica.</summary>
        public bool BuyStore(RectInt r)
        {
            var o = Land.BuyStore(r);
            if (o.no != null) { hud.Toast(o.no, true); return false; }
            if (Money < o.price) { hud.Toast(Short(o.price), true); return false; }
            Spend(o.price);
            FactoryGrid.ExtendStore(o.cells);
            Reland();
            hud.Toast($"Mais {(o.cells.Count == 1 ? "1 célula" : o.cells.Count + " células")} para as estantes: -{Ui.Euro(o.price)}.", false);
            return true;
        }

        /// <summary>Tira à zona das estantes o que se tinha juntado, se estiver vazio. Não devolve o dinheiro.</summary>
        public bool GiveStore(RectInt r)
        {
            var o = Land.GiveStoreBack(warehouse, r);
            if (o.no != null) { hud.Toast(o.no, true); return false; }
            FactoryGrid.ShrinkStore(o.cells);
            Reland();
            warehouse.Gather();
            hud.Toast($"Menos {(o.cells.Count == 1 ? "1 célula" : o.cells.Count + " células")} para as estantes.", false);
            return true;
        }

        // ---------- Elevadores ----------

        public bool CanPlaceLift(LiftKind kind, Vector2Int c, int rot, bool old = false) => LiftFits(kind, c, rot, null, old);

        bool LiftFits(LiftKind kind, Vector2Int c, int rot, Entity moving, bool old)
        {
            var origin = new Vector2Int(c.x, FactoryGrid.Z(c));
            int levels = LiftStation.Reach(kind, origin, rot, old);
            if (levels < 2) return false;
            foreach (var p in LiftStation.Footprint(kind, origin, rot, old))
                for (int l = 0; l < levels; l++)
                {
                    var at = FactoryGrid.On(l, p);
                    if (grid[at] != null && grid[at] != moving || grid.Over(at) != null || grid.Covered(at) || grid.tubes.ContainsKey(at)) return false;
                }
            return true;
        }

        /// <summary>Põe um elevador a atravessar os níveis todos que há neste sítio. São precisos pelo menos dois.</summary>
        public LiftStation PlaceLift(LiftKind kind, bool down, Vector2Int c, int rot)
        {
            if (!CanPlaceLift(kind, c, rot))
            {
                hud.Toast(FactoryGrid.Levels < 2 ? "Primeiro é preciso um segundo nível. Compra-o no \"+\", em cima." : "Aqui não cabe. O elevador precisa do mesmo espaço livre em pelo menos dois níveis seguidos, também sem tubos de tinta no teto.", true);
                return null;
            }
            int price = LiftPrice(kind, c, rot);
            if (Money < price) { hud.Toast(Short(price), true); return null; }
            Spend(price);
            return PutLift(new LiftStation(kind, down, new Vector2Int(c.x, FactoryGrid.Z(c)), rot, world) { paid = price });
        }

        /// <summary>O preço de um elevador neste sítio, conforme os níveis que lá atravessa.</summary>
        public static int LiftPrice(LiftKind kind, Vector2Int c, int rot) => Balance.LiftPrice(kind, LiftStation.Reach(kind, new Vector2Int(c.x, FactoryGrid.Z(c)), rot));

        /// <summary>Melhora um elevador até este nível. Nunca baixa.</summary>
        public bool RaiseLift(LiftStation l, int level)
        {
            if (level <= l.level) return false;
            int cost = Balance.LiftUpgrade(l.kind, l.level, level);
            if (Money < cost) { hud.Toast(Short(cost), true); return false; }
            Spend(cost);
            l.paid += cost;
            l.level = level;
            return true;
        }

        public void PaceLift(LiftStation l, int pace) => l.pace = Mathf.Clamp(pace, Balance.MinPace, 100);

        /// <summary>
        /// Acerta um elevador com os tapetes que o alimentam: ele passa a andar pelo menos ao fim do verde, e eles não entregam mais do que
        /// ele leva. Um tapete não anda abaixo do mínimo do cursor.
        /// </summary>
        public void MatchLift(LiftStation l)
        {
            if (l.Pace < Balance.GreenPace) PaceLift(l, Balance.GreenPace);
            foreach (var b in l.Feeders)
            {
                int pace = l.PaceFor(b);
                if (b.Pace > pace) PaceBelts(care.PiecesOf(new[] { b }).SelectMany(p => p).ToList(), pace);
            }
            hud.Toast($"Acertado. O elevador leva até {l.FullRate:0} peças por minuto.", false);
        }

        public void RepairLift(LiftStation l) { l.broken = l.fault = 0; hud.Toast("Elevador reparado.", false); }

        public void CareLift(LiftStation l) { l.wear = l.fault = l.broken = 0; hud.Toast("Manutenção feita. O elevador está como novo.", false); }

        LiftStation PutLift(LiftStation s)
        {
            grid.Add(s);
            // Os tapetes que já acabavam em frente a uma entrada ficam ligados.
            for (int l = 0; l < s.Levels; l++)
            {
                var feed = FactoryGrid.On(l, s.origin - Dir.Cell(s.rot));
                if (grid[feed] is Belt b && b.outs == 0 && s.IsInput(feed + Dir.Cell(s.rot), s.rot)) b.outs = 1 << s.rot;
            }
            Floors.Build(world, grid);
            floors.Fit();
            RefreshBelts();
            return s;
        }

        /// <summary>
        /// Só para os ensaios: uma fábrica retangular deste tamanho, sem pagar. A entrega acompanha a parede e o tapete
        /// que lá chegava é esticado. Só recusa encolher por cima de máquinas.
        /// </summary>
        public bool ResizeWarehouse(int width, int height)
        {
            int w = Mathf.Clamp(width, FactoryGrid.MinWidth, FactoryGrid.MaxSize), h = Mathf.Clamp(height, FactoryGrid.MinHeight, FactoryGrid.MaxSize);
            bool clamped = w != width || h != height;
            if (clamped) hud.Toast($"A largura vai de {FactoryGrid.MinWidth} a {FactoryGrid.MaxSize} e o comprimento de {FactoryGrid.MinHeight} a {FactoryGrid.MaxSize}.", true);
            if (w == FactoryGrid.Width && h == FactoryGrid.Height && FactoryGrid.Count(0) == w * h) return !clamped;

            int oldIn = Delivery.In.x, newIn = w - 2;
            var inTheWay = new List<Entity>();
            foreach (var e in grid.entities)
                if (e is Shelf ? e.cells.Exists(c => c.y > h + 2 || FactoryGrid.InAnnex(c)) : e != delivery && e.cells.Select(FactoryGrid.Ground).ToList().Exists(c => c.x >= w || FactoryGrid.Z(c) >= h || (c.x >= newIn && c.y >= 6 && c.y <= 8))) inTheWay.Add(e);
            if (inTheWay.Exists(e => !(e is Belt))) { hud.Toast("Há máquinas, elevadores ou estantes na zona que ia desaparecer. Apaga-os primeiro.", true); return false; }

            var feeder = new Vector2Int(Mathf.Min(oldIn, newIn) - 1, Delivery.In.y);
            bool linked = grid[feeder] is Belt b && b.HasOut(1);
            foreach (var e in inTheWay) RemoveEntity(e);
            if (newIn != oldIn) grid.Remove(delivery);
            FactoryGrid.SetSize(w, h);
            if (newIn != oldIn)
            {
                grid.Add(delivery = new Delivery(world, Delivery.Home, 1) { id = delivery.id });
                if (linked) Straight(feeder, Delivery.In, true);
            }
            Reland();
            rig.FitFactory();
            if (!clamped) hud.Toast($"Armazém com {w} de largura e {h} de comprimento.", false);
            return !clamped;
        }

        void Straight(Vector2Int a, Vector2Int b, bool free = false)
        {
            var p = new List<Vector2Int>();
            for (int x = a.x; x <= b.x; x++) p.Add(new Vector2Int(x, a.y));
            PlaceBelts(p, free);
        }

        // ---------- Mostruário de tapetes ----------

        public void OpenShowroom()
        {
            build.SetMode(BuildMode.Select);
            hud.ShowMenu(false);
            hud.SetWorkshop(true);
            showroom.Open();
        }

        public void CloseShowroom()
        {
            if (BeltsOnly) { Application.Quit(); return; }
            showroom.Close();
            rig.Switch(false);
            hud.SetWorkshop(false);
        }

        // ---------- Oficina ----------

        /// <param name="only">A máquina da fábrica que se está a editar, se for uma em especial.</param>
        /// <param name="part">Num pedido para montar: a peça que se vai desenhar, ou -1 para a montagem.</param>
        public void OpenWorkshop(MachineBlueprint bp, Machine only = null, int? part = null)
        {
            build.SetMode(BuildMode.Select);
            workshop.Open(bp, only, part);
            rig.Switch(true);
            hud.SetWorkshop(true);
        }

        /// <param name="only">Muda só esta máquina: as outras iguais ficam com o desenho de antes.</param>
        public void CloseWorkshop(MachineBlueprint saved, Machine only = null)
        {
            workshop.Close();
            rig.Switch(false);
            hud.SetWorkshop(false);
            if (saved == null) return;
            // A cabine de pintura não é um desenho: fica logo na mão, com a cor escolhida.
            if (saved.IsBooth) { build.SetMode(BuildMode.Machine, saved); return; }
            Keep(saved, only, true);
        }

        /// <summary>Guarda o desenho e muda as máquinas que o usam. Devolve-o como ficou guardado.</summary>
        /// <param name="hand">Uma máquina que ainda não está na fábrica fica na mão, pronta a colocar.</param>
        internal MachineBlueprint Keep(MachineBlueprint saved, Machine only, bool hand)
        {
            if (only != null)
            {
                bool fits = !saved.IsFurnace || floors.HoldsOven(only.cells);
                saved = saved.Clone(true);
                // Com versão, fica a seguinte que estiver livre.
                var (name, edition) = Edition.Split(saved.name);
                for (int n = 2; library.items.Exists(b => b.name == saved.name); n++) saved.name = edition > 0 ? Edition.Join(name, edition + n - 1) : name + " " + n;
                library.Save(saved);
                if (!only.bp.SameSpace(saved))
                {
                    hud.Toast("Essa máquina ocupa outro espaço, por isso fica como nova." + (hand ? " Escolhe onde a pôr." : ""), false);
                    if (hand) build.SetMode(BuildMode.Machine, saved);
                    return saved;
                }
                if (!fits) { hud.Toast("Essa máquina está num nível de cima sem chão reforçado. O forno ficou só nos teus desenhos.", true); return saved; }
                only.Refit(saved);
                FactoryGrid.Paint(only.go, FactoryGrid.Level(only.center));
                RefreshBelts();
                return saved;
            }
            if (saved.IsFurnace && grid.entities.Exists(e => e is Machine m && m.bp.id == saved.id && !floors.HoldsOven(m.cells)))
            {
                // As que já estão montadas num nível de cima, sem chão reforçado, não podem passar a forno.
                saved = saved.Clone(true);
                hud.Toast("Há máquinas destas num nível de cima sem chão reforçado, por isso o forno ficou como máquina nova.", true);
            }
            if (grid.entities.Exists(e => e is Machine m && m.bp.id == saved.id && !m.bp.SameSpace(saved)))
            {
                // As que já estão no chão ocupam outro espaço: ficam como estavam.
                saved = saved.Clone(true);
                hud.Toast("As que já tens na fábrica ocupam outro espaço, por isso esta ficou como máquina nova.", false);
            }
            library.Save(saved);
            foreach (var e in grid.entities) if (e is Machine m && m.bp.id == saved.id) { m.Refit(saved); FactoryGrid.Paint(m.go, FactoryGrid.Level(m.center)); }
            RefreshBelts();
            // Uma máquina que já está na fábrica fica logo alterada. Uma nova fica na mão, pronta a colocar.
            if (hand && !grid.entities.Exists(e => e is Machine m && m.bp.id == saved.id)) build.SetMode(BuildMode.Machine, saved);
            return saved;
        }
    }
}
