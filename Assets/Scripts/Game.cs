using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Junta tudo: cria o hangar, corre a simulação e trata do dinheiro e das encomendas.</summary>
    public sealed class Game : MonoBehaviour
    {
        public const int StartMoney = 1500;
        public const int ScrapPrice = 2;

        public static Game I { get; private set; }

        public FactoryGrid grid;
        public BeltSystem belts;
        public FloorPlan floors;
        public BlueprintLibrary library;
        public OrderBook orders;
        public CameraRig rig;
        public BuildController build;
        public Workshop workshop;
        public Showroom showroom;
        public LiftBench liftBench;
        public MaterialsBench materialsBench;
        public FloorsBench floorsBench;
        public Hud hud;
        public Dock dock;
        Delivery delivery;
        public Warehouse warehouse;
        public PartsShelf shelf;
        public Transform world;

        public int Money { get; private set; } = StartMoney;
        public int Delivered { get; private set; }
        public int Wrong { get; private set; }
        public int simSpeed = 1;
        /// <summary>Nível que se está a ver e onde se constrói. 0 é o rés do chão.</summary>
        public int ViewLevel { get; private set; }
        float lastWrongToast = -99;

        /// <summary>Os testes usam outra pasta, para não mexer nas máquinas guardadas do jogador.</summary>
        public static string saveFolder;

        /// <summary>Os ensaios não guardam a fábrica, para começarem sempre do mesmo. Só o ensaio de guardar liga isto.</summary>
        public static bool saveInTests;
        /// <summary>Segundos entre cada vez que se guarda sozinha.</summary>
        public static float SaveEvery = 30;
        SaveFile file;
        float nextSave;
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

        void Awake()
        {
            I = this;
            Ui.UseFont(GetComponent<UIDocument>().rootVisualElement);
            var args = System.Environment.GetCommandLineArgs();
            FrameLimit.ForPlayer(args);
            LiftOnly = System.Array.IndexOf(args, "-elevador") >= 0;
            BeltsOnly = !LiftOnly && System.Array.IndexOf(args, "-tapetes") >= 0;
            MaterialsOnly = !LiftOnly && !BeltsOnly && System.Array.IndexOf(args, "-materiais") >= 0;
            FloorsOnly = !LiftOnly && !BeltsOnly && !MaterialsOnly && System.Array.IndexOf(args, "-chao") >= 0;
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
            world = new GameObject("Fábrica").transform;
            Floors.Clear();
            grid = new FactoryGrid();
            belts = new BeltSystem(grid);
            floors = new FloorPlan(world, grid);
#if UNITY_EDITOR
            // Os testes do editor usam uma pasta só deles, nunca as máquinas de quem joga.
            string tests = UnityEditor.SessionState.GetString("Factory.saveFolder", "");
            if (tests != "") saveFolder = tests;
#endif
            string folder = saveFolder ?? Application.persistentDataPath;
            if (saveFolder == null || saveInTests) file = new SaveFile(folder);
            var saved = file?.Read();
            // O edifício monta-se já com o tamanho que a fábrica tinha.
            FactoryGrid.SetSize(saved?.width ?? FactoryGrid.MinWidth, saved?.height ?? FactoryGrid.MinHeight);
            FactoryGrid.SetLevels(saved?.levels ?? 1);
            library = new BlueprintLibrary(Path.Combine(folder, "maquinas.json"));
            orders = new OrderBook(System.Environment.TickCount);

            Hangar.Build(world);
            floors.Fit();
            dock = new Dock(world);
            grid.Add(dock);
            grid.Add(delivery = new Delivery(world));
            warehouse = new Warehouse(world, grid, dock);
            shelf = new PartsShelf(world);
            Lighting();

            rig = new CameraRig(Camera.main, Workshop.Stage + Vector3.up * 0.45f);
            build = new BuildController(this);
            var root = GetComponent<UIDocument>().rootVisualElement;
            workshop = new Workshop(this);
            hud = new Hud(this, root);
            workshop.BuildUi(root);
            showroom = new Showroom(this);
            showroom.BuildUi(root);
            Resume(saved);
        }

        // ---------- Guardar ----------

        void Resume(FactoryData saved)
        {
            string say = file?.Trouble ?? file?.Refusal;
            if (saved != null)
            {
                int lost = saved.Into(this);
                Money = saved.money;
                Delivered = saved.delivered;
                Wrong = saved.wrong;
                Floors.Build(world, grid);
                floors.Fit();
                RefreshBelts();
                ShowLevel(saved.level);
                hud.RefreshRaw();
                hud.ShowHelp(false);
                if (lost > 0)
                {
                    file.KeepOriginal();
                    say ??= $"{(lost == 1 ? "Uma coisa da fábrica guardada não deu" : lost + " coisas da fábrica guardada não deram")} para repor. Ficou uma cópia do ficheiro.";
                }
            }
            if (say != null) hud.Toast(say, true);
            nextSave = Time.unscaledTime + SaveEvery;
            saves = file != null;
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

        /// <summary>O que o Menu diz sobre a fábrica guardada.</summary>
        public string SaveStatus
        {
            get
            {
                if (file == null) return "Neste modo a fábrica não se guarda.";
                if (file.Refusal != null) return file.Refusal;
                if (file.Failed != null) return "Não consegui guardar. Volto a tentar daqui a pouco.";
                if (file.SavedAt < 0) return "Guarda-se sozinha, e também quando sais.";
                int s = Mathf.Max(0, Mathf.FloorToInt(Time.unscaledTime - file.SavedAt));
                return $"Guarda-se sozinha. Última vez: {(s < 5 ? "agora mesmo" : s < 60 ? $"há {s} s" : $"há {s / 60} min")}.";
            }
        }

        /// <summary>Começa do zero. As máquinas desenhadas ficam, e a fábrica antiga também, num ficheiro à parte.</summary>
        public void NewFactory()
        {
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
            bool keysFree = !hud.Typing;
            bool pointerFree = !hud.PointerOverUi();
            rig.Tick(pointerFree, keysFree);
            if (workshop.IsOpen) workshop.Tick(pointerFree);
            else if (showroom.IsOpen) showroom.Tick(Mathf.Min(Time.deltaTime, 0.05f));
            else build.Tick(pointerFree, keysFree);
            floors.Reflect(rig.cam, ViewLevel, Reflections && !workshop.IsOpen && !showroom.IsOpen);
            Simulate(Time.deltaTime);
            TickSave();
            hud.Tick();
        }

        bool? reflections;
        /// <summary>Opção do Menu. Fica guardada, menos nos ensaios.</summary>
        public bool Reflections
        {
            get => reflections ??= saveFolder != null || PlayerPrefs.GetInt("reflexos", 1) != 0;
            set { reflections = value; if (saveFolder == null) { PlayerPrefs.SetInt("reflexos", value ? 1 : 0); PlayerPrefs.Save(); } }
        }

        internal void Simulate(float dt)
        {
            dt = Mathf.Min(dt, 0.05f);
            for (int n = 0; n < simSpeed; n++)
            {
                warehouse.Tick(dt);
                for (int i = 0; i < grid.entities.Count; i++) grid.entities[i].Tick(dt);
                belts.Tick(dt);
            }
            Fx.Tick(dt);
        }

        // ---------- Encomendas ----------

        public bool Deliver(PartShape s)
        {
            var o = orders.Current;
            if (!o.Accepts(s))
            {
                Wrong++;
                Money += ScrapPrice;
                // Uma linha inteira de peças erradas não precisa de um aviso por peça.
                if (workshop.IsOpen || Time.unscaledTime - lastWrongToast < 8) return false;
                lastWrongToast = Time.unscaledTime;
                string why = s.substance == Substance.Areia ? "A areia tem de passar primeiro no forno."
                    : !o.MaterialOk(s) ? $"Material errado: a encomenda é de {o.target.substance.ToString().ToLower()}."
                    : o.join != null && s.bodies.Count < 2 ? "A encomenda é de duas peças já juntas."
                    : o.PaintOk(s) ? "Peça diferente da pedida." : o.paint < 0 ? "As cores não são as pedidas." : $"Falta a cor {FaceTag.PaintNames[o.paint].ToLower()}.";
                hud.Toast($"{why} Vai para a sucata: +{ScrapPrice} €", true);
                return false;
            }
            Money += o.price;
            Delivered++;
            if (o.project != null) shelf.Add(o, s);
            orders.Deliver();
            if (o.project != null && orders.Current != o && orders.ProjectReady)
            {
                hud.Toast($"Estante completa: tens as peças para {OrderBook.RocketCount} foguetões!", false);
                return true;
            }
            if (workshop.IsOpen && orders.Current == o) return true;
            hud.Toast(orders.Current != o ? $"Encomenda \"{o.title}\" completa! +{o.price} €" : $"Peça certa: +{o.price} €", false);
            return true;
        }

        public void SetRaw(RawKind f)
        {
            if (warehouse.Wanted == f) return;
            warehouse.Wanted = f;
            // O que já estava na entrada volta para a estante.
            foreach (var left in dock.ClearStock()) warehouse.Store(left.Key, left.Value);
            hud.RefreshRaw();
        }

        // ---------- Construção ----------

        public bool CanPlace(Vector2Int c, int rot)
        {
            foreach (var p in Machine.Footprint(c, rot)) if (!grid.Free(p)) return false;
            return true;
        }

        public Machine PlaceMachine(MachineBlueprint bp, Vector2Int c, int rot)
        {
            if (!CanPlace(c, rot)) { hud.Toast("Aqui não cabe. São precisas 2 células livres: a do tapete e a do braço.", true); return null; }
            if (Money < bp.Cost) { hud.Toast($"Faltam {bp.Cost - Money} € para esta máquina.", true); return null; }
            Money -= bp.Cost;
            return Put(new Machine(bp, c, rot, world));
        }

        Machine Put(Machine m)
        {
            var (bp, c) = (m.bp, m.center);
            FactoryGrid.Paint(m.go, FactoryGrid.Level(c));
            grid.Add(m);
            // Um tapete que já acabava em frente à entrada fica ligado.
            if (grid[m.FeedCell] is Belt b && b.outs == 0) b.outs = 1 << m.rot;
            for (int k = 0; k < 2 && bp.IsAssembler; k++)
                if (grid[m.Second - Dir.Cell(m.rot + k)] is Belt b2 && b2.outs == 0) b2.outs = 1 << ((m.rot + k) & 3);
            RefreshBelts();
            return m;
        }

        /// <summary>Pode-se mudar para aqui? O lugar que a própria coisa ocupa conta como livre.</summary>
        public bool CanMove(Entity e, Vector2Int c, int rot)
        {
            if (e is Shelf s) return warehouse.RefuseMove(s, c, rot) == null;
            if (e is LiftStation l) return LiftFits(l.kind, c, rot, l);
            foreach (var p in Machine.Footprint(c, rot)) if (!FactoryGrid.Inside(p) || (grid[p] != null && grid[p] != e)) return false;
            return true;
        }

        /// <summary>Muda uma máquina, um elevador ou uma estante de sítio, sem custos. Devolve-a no sítio novo, ou null se não couber.</summary>
        public Entity Move(Entity e, Vector2Int c, int rot)
        {
            if (!CanMove(e, c, rot))
            {
                hud.Toast(e is Shelf k ? warehouse.RefuseMove(k, c, rot) : e is LiftStation ? "Aqui não cabe. O elevador precisa do mesmo espaço livre em todos os níveis." : "Aqui não cabe. São precisas 2 células livres.", true);
                return null;
            }
            int money = Money;
            Entity moved = null;
            if (e is Machine m)
            {
                RemoveEntity(m);
                moved = Put(new Machine(m.bp, c, rot, world, m.Refund, m.Made));
            }
            else if (e is Shelf s)
            {
                int had = s.Count;
                RemoveEntity(s);
                var t = warehouse.Add(s.kind, c, rot, world);
                t.Add(had);
                moved = t;
            }
            else if (e is LiftStation l)
            {
                var routes = new int[FactoryGrid.Levels];
                for (int i = 0; i < routes.Length; i++) routes[i] = l.Route(i);
                RemoveEntity(l);
                var t = PlaceLift(l.kind, l.down, c, rot);
                for (int i = 0; i < routes.Length; i++) t.SetRoute(i, routes[i]);
                RefreshBelts();
                moved = t;
            }
            Money = money;
            return moved;
        }

        /// <summary>
        /// Coloca tapetes ao longo do caminho. Começar em cima de um tapete acrescenta-lhe uma saída (divisor);
        /// acabar num tapete junta as duas linhas.
        /// </summary>
        public void PlaceBelts(IReadOnlyList<Vector2Int> path, bool free = false)
        {
            bool poor = false;
            // Um clique num tapete, ou passar-lhe por cima, muda-o para a variante escolhida.
            for (int i = path.Count == 1 ? 0 : 1; i < Mathf.Max(1, path.Count - 1); i++)
                if (grid[path[i]] is Belt old) { old.kind = build.Kind; old.corner = build.Corner; }
            for (int i = 0; i < path.Count; i++)
            {
                if (grid.Free(path[i]))
                {
                    if (!free)
                    {
                        if (Money < Belt.Price) { poor = true; break; }
                        Money -= Belt.Price;
                    }
                    grid.Add(new Belt(path[i], world) { free = free, kind = build.Kind, corner = build.Corner });
                }
                if (i == 0 || !(grid[path[i - 1]] is Belt from)) continue;
                int d = Dir.From(path[i] - path[i - 1]);
                var to = grid[path[i]];
                if (to is Belt next) next.outs &= ~(1 << Dir.Opposite(d));
                else if (to == null || !to.IsInput(path[i], d)) continue;
                // O primeiro tapete do caminho ganha uma saída; os do meio mudam de direção.
                from.outs = i - 1 == 0 ? from.outs | 1 << d : 1 << d;
            }
            if (path.Count > 1 && grid[path[path.Count - 1]] is Belt last && last.outs == 0)
            {
                int d = Dir.From(path[path.Count - 1] - path[path.Count - 2]);
                var ahead = last.cell + Dir.Cell(d);
                var e = grid[ahead];
                if (e != null && e.IsInput(ahead, d)) last.outs = 1 << d;
            }
            if (poor) hud.Toast("Não há dinheiro para mais tapetes.", true);
            RefreshBelts();
        }

        public void RemoveEntity(Entity e)
        {
            if (!e.Removable) return;
            Money += e.Refund;
            grid.Remove(e);
            if (e is Shelf s) warehouse.shelves.Remove(s);
            if (e is LiftStation) { Floors.Build(world, grid); floors.Fit(); }
            foreach (var other in grid.entities)
                if (other is Belt b)
                    for (int d = 0; d < 4; d++)
                        if (b.HasOut(d) && grid[b.cell + Dir.Cell(d)] == null) b.outs &= ~(1 << d);
            RefreshBelts();
        }

        public void RefreshBelts()
        {
            foreach (var e in grid.entities) if (e is Belt b) b.Rebuild(grid);
        }

        public void BuildExample()
        {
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
            SetRaw(kind);
        }

        // ---------- Estantes ----------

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
            if (Money < price) { hud.Toast($"Faltam {price - Money} € para este chão.", true); return false; }
            Money -= price;
            floors.Lay(level, r, finish);
            hud.Toast($"{FloorFinish.All[finish].name} em {(n == 1 ? "1 célula" : n + " células")}: {(price == 0 ? "sem custos" : "-" + Ui.Euro(price))}.", false);
            return true;
        }

        // ---------- Níveis e elevadores ----------

        public void ShowLevel(int level)
        {
            level = Mathf.Clamp(level, 0, FactoryGrid.Levels - 1);
            if (level != ViewLevel)
            {
                ViewLevel = level;
                // Um tapete a meio não passa de um nível para o outro.
                build.SetMode(build.Mode, build.Placing, build.Moving);
            }
            rig.ShowLevel(level);
            hud.RefreshLevels();
        }

        /// <summary>Muda o número de níveis. Só tira os que estão vazios. Os elevadores são refeitos à medida.</summary>
        public bool SetLevels(int n)
        {
            n = Mathf.Clamp(n, 1, Lift.MaxLevels);
            if (n == FactoryGrid.Levels) return true;
            var lifts = new List<LiftStation>();
            foreach (var e in grid.entities)
            {
                if (e is LiftStation s) { lifts.Add(s); continue; }
                if (!e.cells.Exists(c => FactoryGrid.Level(c) >= n)) continue;
                hud.Toast("O último nível ainda tem coisas lá. Apaga-as primeiro.", true);
                return false;
            }
            if (n == 1 && lifts.Count > 0) { hud.Toast("Apaga primeiro os elevadores.", true); return false; }
            foreach (var s in lifts) foreach (var c in s.cells) grid.map.Remove(c);
            FactoryGrid.SetLevels(n);
            foreach (var s in lifts)
            {
                s.Resize();
                foreach (var c in s.cells) grid.map[c] = s;
            }
            Hangar.Resize(world);
            Floors.Build(world, grid);
            floors.Fit();
            RefreshBelts();
            ShowLevel(ViewLevel);
            return true;
        }

        public bool CanPlaceLift(LiftKind kind, Vector2Int c, int rot) => LiftFits(kind, c, rot, null);

        bool LiftFits(LiftKind kind, Vector2Int c, int rot, Entity moving)
        {
            foreach (var p in LiftStation.Footprint(kind, new Vector2Int(c.x, FactoryGrid.Z(c)), rot))
                for (int l = 0; l < FactoryGrid.Levels; l++)
                {
                    var at = FactoryGrid.On(l, p);
                    if (!FactoryGrid.Inside(at) || (grid[at] != null && grid[at] != moving)) return false;
                }
            return true;
        }

        /// <summary>Põe um elevador a atravessar todos os níveis. Se a fábrica só tiver um, ganha logo o segundo.</summary>
        public LiftStation PlaceLift(LiftKind kind, bool down, Vector2Int c, int rot)
        {
            if (!CanPlaceLift(kind, c, rot)) { hud.Toast("Aqui não cabe. O elevador precisa do mesmo espaço livre em todos os níveis.", true); return null; }
            if (FactoryGrid.Levels < 2) { SetLevels(2); hud.Toast("A fábrica ganhou o segundo nível. Muda de nível em cima.", false); }
            var s = new LiftStation(kind, down, new Vector2Int(c.x, FactoryGrid.Z(c)), rot, world);
            grid.Add(s);
            // Os tapetes que já acabavam em frente a uma entrada ficam ligados.
            for (int l = 0; l < FactoryGrid.Levels; l++)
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
        /// Muda o tamanho do armazém. A entrada fica no sítio; a entrega acompanha a parede e o tapete que
        /// lá chegava é esticado. Só recusa encolher por cima de máquinas.
        /// </summary>
        public bool ResizeWarehouse(int width, int height)
        {
            int w = Mathf.Clamp(width, FactoryGrid.MinWidth, FactoryGrid.MaxSize), h = Mathf.Clamp(height, FactoryGrid.MinHeight, FactoryGrid.MaxSize);
            bool clamped = w != width || h != height;
            if (clamped) hud.Toast($"A largura vai de {FactoryGrid.MinWidth} a {FactoryGrid.MaxSize} e o comprimento de {FactoryGrid.MinHeight} a {FactoryGrid.MaxSize}.", true);
            if (w == FactoryGrid.Width && h == FactoryGrid.Height) return !clamped;

            int oldIn = Delivery.In.x, newIn = w - 2;
            var inTheWay = new List<Entity>();
            foreach (var e in grid.entities)
                if (e is Shelf ? e.cells.Exists(c => c.y > h + 2) : e != delivery && e.cells.Exists(c => c.x >= w || FactoryGrid.Z(c) >= h || (c.x >= newIn && c.y >= 6 && c.y <= 8))) inTheWay.Add(e);
            if (inTheWay.Exists(e => !(e is Belt))) { hud.Toast("Há máquinas, elevadores ou estantes na zona que ia desaparecer. Apaga-os primeiro.", true); return false; }

            var feeder = new Vector2Int(Mathf.Min(oldIn, newIn) - 1, Delivery.In.y);
            bool linked = grid[feeder] is Belt b && b.HasOut(1);
            foreach (var e in inTheWay) RemoveEntity(e);
            if (newIn != oldIn) grid.Remove(delivery);
            FactoryGrid.SetSize(w, h);
            if (newIn != oldIn)
            {
                grid.Add(delivery = new Delivery(world));
                if (linked) Straight(feeder, Delivery.In, true);
            }
            RefreshBelts();
            Hangar.Resize(world);
            Floors.Build(world, grid);
            floors.Fit();
            shelf.Place();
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

        public void OpenWorkshop(MachineBlueprint bp)
        {
            build.SetMode(BuildMode.Select);
            workshop.Open(bp);
            rig.Switch(true);
            hud.SetWorkshop(true);
        }

        public void CloseWorkshop(MachineBlueprint saved)
        {
            workshop.Close();
            rig.Switch(false);
            hud.SetWorkshop(false);
            if (saved == null) return;
            library.Save(saved);
            foreach (var e in grid.entities) if (e is Machine m && m.bp.id == saved.id) { m.Refit(saved); FactoryGrid.Paint(m.go, FactoryGrid.Level(m.center)); }
            RefreshBelts();
            // Uma máquina que já está na fábrica fica logo alterada. Uma nova fica na mão, pronta a colocar.
            if (!grid.entities.Exists(e => e is Machine m && m.bp.id == saved.id)) build.SetMode(BuildMode.Machine, saved);
        }
    }
}
