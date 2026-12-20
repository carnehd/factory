using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Factory
{
    public enum BuildMode { Select, Belt, Machine, Delete, Lift, Shelf, Move, Floor, Space, Power, Store, Put }

    /// <summary>Construir na fábrica com o rato: desenhar tapetes, colocar, mover e apagar.</summary>
    public sealed class BuildController
    {
        readonly Game game;
        readonly FactoryGrid grid;
        readonly List<Vector2Int> path = new List<Vector2Int>();
        readonly List<GameObject> marks = new List<GameObject>();
        readonly Transform ghostRoot;
        GameObject machineGhost, shelfGhost;
        MeshRenderer footprint;
        Mesh cellMesh, arrowMesh;
        bool dragging;

        static readonly Color good = new Color(0.39f, 0.88f, 0.5f, 0.45f), bad = new Color(1, 0.33f, 0.25f, 0.45f), path1 = new Color(0.95f, 0.7f, 0.2f, 0.5f);

        public BuildMode Mode { get; private set; }
        public MachineBlueprint Placing { get; private set; }
        /// <summary>O que se tem na mão para mudar de sítio. Null em modo Move quer dizer que ainda se está a escolher.</summary>
        public Entity Moving { get; private set; }
        bool moveOnce;
        public int Rotation { get; private set; } = 1;
        /// <summary>Variante dos tapetes que se vão desenhar, e como viram nos cantos.</summary>
        public ConveyorKind Kind;
        public CornerKind Corner;
        /// <summary>Elevador que se vai colocar.</summary>
        public LiftKind Lifting;
        public bool LiftDown;
        /// <summary>Chão que se vai aplicar, pelo número em FloorFinish.All.</summary>
        public int Laying = 1;
        /// <summary>Retângulo de chão escolhido, ou a ser arrastado. Só se paga ao confirmar.</summary>
        public RectInt? Zone { get; private set; }
        public bool ZoneReady => Zone != null && !dragging;
        Vector2Int zoneFrom;
        GameObject zoneMark, spaceMark, spaceGrid;
        /// <summary>Nível a que se está a acrescentar ou tirar espaço. Pode ser o primeiro que ainda não existe.</summary>
        public int SpaceLevel { get; private set; }
        /// <summary>Está a tirar espaço, em vez de acrescentar.</summary>
        public bool SpaceBack { get; private set; }
        /// <summary>O que dá o retângulo escolhido.</summary>
        public Land.Offer Offer { get; private set; }
        public string HoverText { get; private set; } = "";
        /// <summary>Linha guardada que se tem na mão.</summary>
        public StoredLine Line { get; private set; }
        /// <summary>A linha está só a mudar de sítio: largá-la deixa-a onde estava.</summary>
        bool lineMoving;
        int rotationBefore;
        GameObject lineGhost;
        public event System.Action ModeChanged;

        public BuildController(Game game)
        {
            this.game = game;
            grid = game.grid;
            ghostRoot = new GameObject("Marcas de construção").transform;
            cellMesh = new Kit().Box(new Vector3(0, 0.03f, 0), new Vector3(0.94f, 0.04f, 0.94f), Pal.Cream).ToMesh("Célula", out _);
            arrowMesh = new Kit().Arrow(new Vector3(0, 0.08f, 0), 0, 0.6f, Pal.Cream).ToMesh("Seta", out _);
        }

        /// <summary>Pega na ferramenta do espaço, para este nível.</summary>
        public void StartSpace(int level, bool back)
        {
            SpaceBack = back && level < FactoryGrid.Levels;
            SpaceLevel = Mathf.Clamp(level, 0, Mathf.Min(FactoryGrid.Levels, Factory.Lift.MaxLevels - 1));
            SetMode(BuildMode.Space);
            game.ShowLevel(Mathf.Min(SpaceLevel, FactoryGrid.Levels - 1));
        }

        /// <summary>Pega numa linha guardada para a pôr na fábrica.</summary>
        public void StartLine(StoredLine line, bool moving = false)
        {
            SetMode(BuildMode.Select);
            Line = line;
            lineMoving = moving;
            rotationBefore = Rotation;
            Rotation = 0;
            SetMode(BuildMode.Put);
        }

        /// <summary>Mudou o nível à vista: o que se estava a arrastar larga-se, o que se tem na mão fica.</summary>
        public void Refresh() => SetMode(Mode, Placing, Moving);

        /// <summary>Guarda a zona escolhida. Com move fica logo na mão, para a pôr noutro sítio.</summary>
        public void StoreZone(bool move)
        {
            if (!ZoneReady) return;
            var line = game.StoreLine(game.ViewLevel, Zone.Value);
            if (line == null) return;
            if (move) { StartLine(line, true); return; }
            Zone = null;
            game.hud.Toast($"{line.name} guardada: {line.Contents}. Está em Máquinas, em \"Guardadas\".", false);
        }

        public void Turn() => Rotation = (Rotation + 1) & 3;

        /// <summary>Pega numa coisa para a mudar de sítio. Nada muda até se clicar no sítio novo.</summary>
        /// <param name="once">Depois de a pousar, larga a ferramenta.</param>
        public void StartMove(Entity e, bool once)
        {
            if (e is Machine m) Rotation = m.rot;
            else if (e is Shelf s) Rotation = s.rot;
            else if (e is LiftStation l) Rotation = l.rot;
            else if (e is Delivery d) Rotation = d.rot;
            moveOnce = once;
            SetMode(BuildMode.Move, null, e);
        }

        public void SetMode(BuildMode m, MachineBlueprint bp = null, Entity moving = null)
        {
            if (m != BuildMode.Put && Line != null)
            {
                var (line, back) = (Line, lineMoving);
                (Line, lineMoving) = (null, false);
                // Entretanto pode ter lá ficado outra coisa: então continua guardada.
                if (back && !game.lines.Put(line, line.level, line.HomeSpot, 0)) game.hud.Toast($"{line.name} ficou guardada. Está em Máquinas, em \"Guardadas\".", false);
            }
            if (Mode == BuildMode.Put && m != BuildMode.Put) Rotation = rotationBefore;
            if (lineGhost) Kit.DestroyTree(lineGhost);
            lineGhost = null;
            Mode = m;
            Placing = m == BuildMode.Machine ? bp : null;
            Moving = m == BuildMode.Move ? moving : null;
            var body = Placing ?? (Moving as Machine)?.bp;
            dragging = false;
            path.Clear();
            ShowPath();
            Zone = null;
            if (zoneMark) zoneMark.SetActive(false);
            ShowSpace(null);
            ShowSpaceGrid(m == BuildMode.Space);
            game.rig.beyond = m == BuildMode.Space ? 40 : 0;
            if (machineGhost) Kit.DestroyTree(machineGhost);
            machineGhost = null;
            if (shelfGhost) Kit.DestroyTree(shelfGhost);
            shelfGhost = null;
            if (m == BuildMode.Shelf || Moving is Shelf)
            {
                shelfGhost = new GameObject("Estante a colocar");
                shelfGhost.transform.SetParent(ghostRoot, false);
                Shelf.Frame(shelfGhost.transform, Moving is Shelf old ? old.kind : game.hud.Picked);
                shelfGhost.SetActive(false);
            }
            if (m == BuildMode.Put)
            {
                lineGhost = new GameObject("Linha a colocar");
                lineGhost.transform.SetParent(ghostRoot, false);
                foreach (var d in Line.machines) MachineModel.Body(game.library.Find(Line.designs[d.design].id) ?? Line.designs[d.design], lineGhost.transform);
                lineGhost.SetActive(false);
            }
            if (body != null)
            {
                machineGhost = MachineModel.Body(body, ghostRoot);
                RobotArm.For(body, machineGhost.transform);
                footprint = Kit.Show("Base", machineGhost.transform, new Kit().Box(new Vector3(-0.5f, 0.02f, 0), new Vector3(2, 0.04f, 1), Pal.Cream).ToMesh("Base", out _), Mats.Ghost(good)).GetComponent<MeshRenderer>();
                // Setas nas células vizinhas: onde o tapete chega e de onde sai.
                var arrows = new Kit().Arrow(new Vector3(0, BeltPath.Top + 0.06f, -1), 0, 0.6f, Pal.Green).Arrow(new Vector3(0, BeltPath.Top + 0.06f, 1), 0, 0.6f, Pal.Orange);
                if (body.UsesSecondOutlet) arrows.Arrow(new Vector3(1, BeltPath.Top + 0.06f, 0), 90, 0.6f, Pal.Orange);
                if (body.IsAssembler) arrows.Arrow(new Vector3(-1, BeltPath.Top + 0.06f, -1), 0, 0.6f, Pal.Green).Arrow(new Vector3(-2, BeltPath.Top + 0.06f, 0), 90, 0.6f, Pal.Green);
                arrows.Build("Setas", machineGhost.transform);
                machineGhost.SetActive(false);
            }
            ModeChanged?.Invoke();
        }

        public bool MouseCell(out Vector2Int cell)
        {
            cell = default;
            if (Mouse.current == null) return false;
            var ray = game.rig.cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            int level = game.ViewLevel;
            float y = level * Factory.Lift.LevelHeight + (Mode == BuildMode.Select || Mode == BuildMode.Delete || (Mode == BuildMode.Move && Moving == null) ? BeltPath.Top : 0);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float d = (y - ray.origin.y) / ray.direction.y;
            if (d < 0) return false;
            Vector3 p = ray.GetPoint(d);
            var flat = new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            cell = FactoryGrid.On(level, flat);
            // As estantes ficam fora da zona de construção, no rés do chão.
            if (level == 0 && (Mode == BuildMode.Select || Mode == BuildMode.Delete || Mode == BuildMode.Shelf || (Mode == BuildMode.Move && (Moving == null || Moving is Shelf))) && FactoryGrid.InStore(flat)) return true;
            return FactoryGrid.Inside(cell);
        }

        public void Tick(bool pointerFree, bool keysFree)
        {
            HoverText = "";
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (kb != null && keysFree)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    // Primeiro larga o que se está a fazer; sem nada na mão, fecha o que estiver aberto ou abre o menu.
                    if (ZoneReady) DropZone();
                    else if (Mode != BuildMode.Select) SetMode(BuildMode.Select); else game.hud.Back();
                }
                if (kb.enterKey.wasPressedThisFrame && ZoneReady) ConfirmZone();
                if (kb.rKey.wasPressedThisFrame) Turn();
                if (kb.pageUpKey.wasPressedThisFrame) game.ShowLevel(game.ViewLevel + 1);
                if (kb.pageDownKey.wasPressedThisFrame) game.ShowLevel(game.ViewLevel - 1);
                if (kb.digit1Key.wasPressedThisFrame) SetMode(BuildMode.Belt);
                if (kb.xKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) SetMode(BuildMode.Delete);
            }
            if (mouse == null) return;
            if (Mode == BuildMode.Floor) { TickFloor(mouse, pointerFree); return; }
            if (Mode == BuildMode.Space) { TickSpace(mouse, pointerFree); return; }
            if (Mode == BuildMode.Power || Mode == BuildMode.Store) { TickPower(mouse, pointerFree); return; }
            bool on = MouseCell(out var cell) && (pointerFree || dragging);
            bool press = mouse.leftButton.wasPressedThisFrame && pointerFree && on;
            switch (Mode)
            {
                case BuildMode.Belt: TickBelt(mouse, on, press, cell); break;
                case BuildMode.Machine: TickMachine(on, press, cell); break;
                case BuildMode.Lift: TickLift(on, press, cell); break;
                case BuildMode.Shelf: TickShelf(on, press, cell); break;
                case BuildMode.Move: TickMove(on, press, cell); break;
                case BuildMode.Put: TickPut(on, press, cell); break;
                case BuildMode.Delete:
                {
                    path.Clear();
                    var e = on ? grid[cell] : null;
                    if (e != null && e.Removable)
                    {
                        path.AddRange(e.cells);
                        if (mouse.leftButton.isPressed && pointerFree && (press || e is Belt)) { Remove(e); path.Clear(); }
                    }
                    ShowPath(true);
                    break;
                }
                default:
                    if (on && grid[cell] is Entity { off: true }) HoverText = "Está numa zona desligada. Liga-a outra vez em Contas.";
                    else if (on && grid[cell] is Machine m)
                    {
                        HoverText = m.Core.Blocked
                            ? $"{m.bp.name}: saída bloqueada. Liga um tapete à seta laranja."
                            : m.Core.Problem != null ? $"{m.bp.name} não juntou: {m.Core.Problem}"
                            : m.Core.Waiting ? $"{m.bp.name}: à espera da peça 2, que entra pela célula do braço."
                            : $"{m.bp.name}: {(m.Made == 1 ? "1 peça feita" : m.Made + " peças feitas")}. Clica para a editar ou mover.";
                    }
                    else if (on && grid[cell] is Shelf s)
                    {
                        HoverText = $"Estante de {RawLoad.Name(s.kind)}: {s.Count} de {Shelf.Capacity}.";
                    }
                    else if (on && grid[cell] is LiftStation l)
                    {
                        HoverText = l.Blocked >= 0 ? $"{l.Title}. Falta um tapete à saída do nível {l.Blocked + 1}." : $"{l.Title}. Clica para escolher para onde vão as peças de cada nível.";
                    }
                    if (press) game.hud.ShowCard(grid[cell] is Entity e2 && e2.Removable ? e2 : null);
                    break;
            }
        }

        // ---------- Tapetes ----------

        /// <summary>O que custa o que se tem na mão: a máquina, ou o tapete que se está a desenhar.</summary>
        public int Price
        {
            get
            {
                if (Mode == BuildMode.Machine) return Placing.Cost;
                if (Mode != BuildMode.Belt) return 0;
                int n = 0;
                foreach (var c in path) if (grid.Free(c)) n++;
                return n * Belt.Price;
            }
        }

        void TickBelt(Mouse mouse, bool on, bool press, Vector2Int cell)
        {
            if (press)
            {
                dragging = true;
                path.Clear();
                path.Add(cell);
            }
            else if (dragging && on) Extend(cell);
            if (!dragging)
            {
                path.Clear();
                if (on) path.Add(cell);
            }
            ShowPath();
            if (!dragging || mouse.leftButton.isPressed) return;
            dragging = false;
            game.PlaceBelts(path);
            path.Clear();
            ShowPath();
        }

        /// <summary>Segue o rato célula a célula. Voltar atrás encurta o caminho.</summary>
        void Extend(Vector2Int to)
        {
            int at = path.IndexOf(to);
            if (at >= 0) { path.RemoveRange(at + 1, path.Count - at - 1); return; }
            while (path[path.Count - 1] != to)
            {
                var last = path[path.Count - 1];
                var d = to - last;
                var next = last + (Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? new Vector2Int(System.Math.Sign(d.x), 0) : new Vector2Int(0, System.Math.Sign(d.y)));
                at = path.IndexOf(next);
                if (at >= 0) path.RemoveRange(at + 1, path.Count - at - 1); else path.Add(next);
                if (path.Count > 400) break;
            }
        }

        void ShowPath(bool deleting = false)
        {
            tiles.Clear();
            for (int i = 0; i < path.Count; i++)
            {
                var e = grid[path[i]];
                bool ok = e == null || e is Belt || i == 0 || i == path.Count - 1;
                int arrow = deleting || path.Count < 2 ? -1 : Dir.From(i + 1 < path.Count ? path[i + 1] - path[i] : path[i] - path[i - 1]);
                tiles.Add((path[i], deleting || !ok ? bad : path1, arrow));
            }
            ShowTiles();
        }

        readonly List<(Vector2Int cell, Color color, int arrow)> tiles = new List<(Vector2Int, Color, int)>();

        /// <summary>Pinta células no chão, algumas com uma seta. arrow é a direção, ou -1.</summary>
        void ShowTiles()
        {
            while (marks.Count < tiles.Count)
            {
                var go = Kit.Show("Marca", ghostRoot, cellMesh, Mats.Ghost(path1));
                Kit.Show("Seta", go.transform, arrowMesh, Mats.Matte);
                marks.Add(go);
            }
            for (int i = 0; i < marks.Count; i++)
            {
                bool on = i < tiles.Count;
                if (marks[i].activeSelf != on) marks[i].SetActive(on);
                if (!on) continue;
                var (cell, color, dir) = tiles[i];
                marks[i].transform.position = FactoryGrid.World(cell) + Vector3.up * (grid[cell] is Belt ? BeltPath.Top + 0.02f : 0);
                marks[i].GetComponent<MeshRenderer>().sharedMaterial = Mats.Ghost(color);
                var arrow = marks[i].transform.GetChild(0).gameObject;
                if (arrow.activeSelf != dir >= 0) arrow.SetActive(dir >= 0);
                if (dir >= 0) arrow.transform.localRotation = Dir.Yaw(dir);
            }
        }

        // ---------- Elevadores e estantes ----------

        void TickLift(bool on, bool press, Vector2Int cell)
        {
            ShowLiftCells(on, cell, Lifting, on && game.CanPlaceLift(Lifting, cell, Rotation));
            if (press) game.PlaceLift(Lifting, LiftDown, cell, Rotation);
        }

        void ShowLiftCells(bool on, Vector2Int cell, LiftKind kind, bool ok)
        {
            tiles.Clear();
            if (on)
            {
                var c = ok ? good : bad;
                // A primeira e a última célula são a entrada e a saída.
                var all = LiftStation.Footprint(kind, cell, Rotation);
                for (int i = 0; i < all.Count; i++) tiles.Add((all[i], c, i == 0 || i == all.Count - 1 ? Rotation : -1));
            }
            ShowTiles();
        }

        Vector2Int shelfCell = new Vector2Int(-99, 0);
        int shelfRot;
        string shelfNo;
        float shelfAt;

        void TickShelf(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            shelfGhost.SetActive(on);
            if (on)
            {
                // Ver se todas as estantes continuam com caminho custa tempo: só quando muda alguma coisa.
                if (cell != shelfCell || Rotation != shelfRot || press || Time.unscaledTime > shelfAt)
                {
                    shelfCell = cell;
                    shelfRot = Rotation;
                    shelfAt = Time.unscaledTime + 0.5f;
                    shelfNo = Moving is Shelf old ? game.warehouse.RefuseMove(old, cell, Rotation) : game.warehouse.Refuse(cell, Rotation);
                }
                HoverText = shelfNo ?? "";
                foreach (var c in Shelf.Footprint(cell, Rotation)) tiles.Add((c, shelfNo == null ? good : bad, -1));
                foreach (var c in Shelf.Aisle(cell, Rotation)) tiles.Add((c, path1, -1));
                shelfGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell) - Dir.World(Rotation) * 0.5f, Dir.Yaw(Rotation));
            }
            ShowTiles();
            if (press && Mode == BuildMode.Shelf) game.PlaceShelf(game.hud.Picked, cell, Rotation);
        }

        // ---------- Chão ----------

        /// <summary>Arrasta-se um retângulo; ao largar fica marcado, à espera da confirmação no painel.</summary>
        void TickFloor(Mouse mouse, bool pointerFree)
        {
            int level = game.ViewLevel;
            var area = FloorPlan.Area(level);
            var show = DragZone(mouse, pointerFree, level, area, c => FloorPlan.Covers(level, c));
            ShowZone(show, level, Zone == null ? path1 : game.Money < game.floors.Price(level, show.Value, Laying) ? bad : good);
        }

        /// <summary>Pinta o retângulo escolhido por cima do chão.</summary>
        void ShowZone(RectInt? show, int level, Color color)
        {
            if (!zoneMark) zoneMark = Kit.Show("Zona de chão", ghostRoot, new Kit().Box(new Vector3(0, 0.03f, 0), new Vector3(1, 0.04f, 1), Pal.Cream).ToMesh("Zona", out _), Mats.Ghost(path1));
            zoneMark.SetActive(show != null);
            if (show == null) return;
            var r = show.Value;
            zoneMark.transform.position = new Vector3(r.center.x - 0.5f, level * Factory.Lift.LevelHeight, r.center.y - 0.5f);
            zoneMark.transform.localScale = new Vector3(r.width - 0.06f, 1, r.height - 0.06f);
            zoneMark.GetComponent<MeshRenderer>().sharedMaterial = Mats.Ghost(color);
        }

        // ---------- Ligar e desligar ----------

        void TickPower(Mouse mouse, bool pointerFree)
        {
            int level = game.ViewLevel;
            var show = DragZone(mouse, pointerFree, level, FactoryGrid.Bounds(level), c => FactoryGrid.Inside(FactoryGrid.On(level, c)));
            ShowZone(show, level, path1);
            // Pinta o que vai ser apanhado, porque uma máquina só em parte na zona também vai.
            tiles.Clear();
            if (show != null && (dragging || ZoneReady))
                foreach (var e in game.power.Touched(level, show.Value))
                    foreach (var c in e.cells) if (FactoryGrid.Level(c) == level) tiles.Add((c, good, -1));
            ShowTiles();
        }

        // ---------- Pôr uma linha guardada ----------

        readonly List<(Vector2Int cell, bool ok, int way)> lineCells = new List<(Vector2Int, bool, int)>();

        void TickPut(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            lineGhost.SetActive(on);
            if (on)
            {
                int level = game.ViewLevel;
                var spot = new Vector2Int(cell.x, FactoryGrid.Z(cell));
                lineCells.Clear();
                game.lines.Fits(Line, level, spot, Rotation, lineCells);
                foreach (var (c, ok, way) in lineCells) tiles.Add((c, ok ? good : bad, way));
                for (int i = 0; i < Line.machines.Count; i++)
                    lineGhost.transform.GetChild(i).SetPositionAndRotation(FactoryGrid.World(FactoryGrid.On(level, Line.At(Line.machines[i].cell, spot, Rotation))), Dir.Yaw(Line.machines[i].rot + Rotation));
                if (press && game.PutLine(Line, level, spot, Rotation))
                {
                    string say = $"{Line.name} de volta à fábrica.";
                    Line = null;
                    SetMode(BuildMode.Select);
                    game.hud.Toast(say, false);
                    return;
                }
            }
            ShowTiles();
        }

        public void SwitchZone(bool on) { if (ZoneReady && game.SwitchPower(game.ViewLevel, Zone.Value, on)) Zone = null; }

        /// <summary>Retângulo arrastado com o rato no chão de um nível. Devolve o que se deve mostrar, ou null.</summary>
        RectInt? DragZone(Mouse mouse, bool pointerFree, int level, RectInt area, System.Predicate<Vector2Int> from)
        {
            var ray = game.rig.cam.ScreenPointToRay(mouse.position.ReadValue());
            float d = (level * Factory.Lift.LevelHeight - ray.origin.y) / ray.direction.y;
            bool on = Mathf.Abs(ray.direction.y) > 1e-4f && d > 0;
            Vector3 p = on ? ray.GetPoint(d) : default;
            var cell = new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            bool over = on && pointerFree && area.Contains(cell) && from(cell);
            if (over && mouse.leftButton.wasPressedThisFrame)
            {
                dragging = true;
                zoneFrom = cell;
            }
            if (dragging && on)
            {
                // Para lá da parede conta a última célula.
                cell.Clamp(area.min, area.max - Vector2Int.one);
                var min = Vector2Int.Min(zoneFrom, cell);
                Zone = new RectInt(min, Vector2Int.Max(zoneFrom, cell) - min + Vector2Int.one);
            }
            if (dragging && !mouse.leftButton.isPressed) dragging = false;
            return Zone ?? (over ? new RectInt(cell, Vector2Int.one) : (RectInt?)null);
        }

        // ---------- Espaço ----------

        RectInt? spaceShown;
        int spaceMoney, spaceCells;

        /// <summary>Como no chão: arrasta-se, vê-se o preço, e só se paga ao confirmar.</summary>
        void TickSpace(Mouse mouse, bool pointerFree)
        {
            var b = FactoryGrid.Bounds(0);
            var area = new RectInt(b.x - 60, b.y - 60, b.width + 120, b.height + 120);
            var show = DragZone(mouse, pointerFree, SpaceLevel, area, _ => true);
            if (Equals(show, spaceShown) && spaceMoney == game.Money && spaceCells == FactoryGrid.Count(SpaceLevel)) return;
            (spaceMoney, spaceCells) = (game.Money, FactoryGrid.Count(SpaceLevel));
            ShowSpace(show);
        }

        /// <summary>Pinta as células que contam: verde se pode, vermelho se não.</summary>
        void ShowSpace(RectInt? show)
        {
            spaceShown = show;
            if (spaceMark) Kit.DestroyTree(spaceMark);
            spaceMark = null;
            Offer = null;
            if (Mode != BuildMode.Space || show == null) return;
            var r = show.Value;
            Offer = SpaceBack ? Land.GiveBack(grid, SpaceLevel, r) : Land.Buy(SpaceLevel, r);
            bool fine = Offer.no == null && (SpaceBack || game.Money >= Offer.price);
            float y = SpaceLevel * Factory.Lift.LevelHeight + 0.05f;
            var k = new Kit();
            var set = new HashSet<Vector2Int>();
            foreach (var c in Offer.cells) set.Add(new Vector2Int(c.x, FactoryGrid.Z(c)));
            foreach (var p in set.Count > 0 ? Outline.Rects(set.Contains, r) : new List<RectInt> { r })
                k.Box(new Vector3(p.center.x - 0.5f, y, p.center.y - 0.5f), new Vector3(p.width - 0.04f, 0.05f, p.height - 0.04f), Pal.Cream);
            spaceMark = Kit.Show("Espaço escolhido", ghostRoot, k.ToMesh("Espaço", out _), Mats.Ghost(Zone == null ? path1 : fine ? good : bad));
        }

        /// <summary>Linhas das células à volta da fábrica, para se ver onde se está a arrastar.</summary>
        void ShowSpaceGrid(bool on)
        {
            if (spaceGrid) Kit.DestroyTree(spaceGrid);
            spaceGrid = null;
            if (!on) return;
            var b = FactoryGrid.Bounds(SpaceLevel > 0 ? SpaceLevel - 1 : 0);
            int far = SpaceLevel > 0 ? 0 : 30;
            float y = SpaceLevel * Factory.Lift.LevelHeight + 0.015f, x0 = b.xMin - far - 0.5f, x1 = b.xMax + far - 0.5f, z0 = b.yMin - far - 0.5f, z1 = b.yMax + far - 0.5f;
            var k = new Kit();
            void Line(float ax, float az, float bx, float bz) =>
                k.Face(Pal.Cream, new Vector3(ax, y, az), new Vector3(ax, y, bz), new Vector3(bx, y, bz), new Vector3(bx, y, az));
            for (float x = x0; x <= x1; x++) Line(x - 0.015f, z0, x + 0.015f, z1);
            for (float z = z0; z <= z1; z++) Line(x0, z - 0.015f, x1, z + 0.015f);
            spaceGrid = Kit.Show("Grelha do espaço", ghostRoot, k.ToMesh("Grelha", out _), Mats.Ghost(new Color(1, 1, 1, 0.22f)));
        }

        public void DropZone() { Zone = null; if (Mode == BuildMode.Space) ShowSpace(null); }

        public void ConfirmZone()
        {
            if (Mode == BuildMode.Space)
            {
                if (ZoneReady && (SpaceBack ? game.GiveSpace(SpaceLevel, Zone.Value) : game.BuySpace(SpaceLevel, Zone.Value))) StartSpace(SpaceLevel, SpaceBack);
                return;
            }
            if (Mode == BuildMode.Store) { StoreZone(false); return; }
            if (Mode == BuildMode.Power) { if (ZoneReady) SwitchZone(game.power.Changes(game.ViewLevel, Zone.Value, false) == 0); return; }
            if (ZoneReady && game.LayFloor(game.ViewLevel, Zone.Value, Laying)) Zone = null;
        }

        // ---------- Mover ----------

        void TickMove(bool on, bool press, Vector2Int cell)
        {
            if (Moving != null && Moving.removed) { SetMode(BuildMode.Select); return; }
            if (Moving == null)
            {
                // Ainda a escolher: pinta o que se pode pegar.
                tiles.Clear();
                var e = on ? grid[cell] : null;
                if (e is Machine || e is Shelf || e is LiftStation || e is Delivery)
                {
                    foreach (var c in e.cells) if (FactoryGrid.Level(c) == game.ViewLevel) tiles.Add((c, good, -1));
                    HoverText = "Clica para pegar. Depois clica no sítio novo.";
                }
                ShowTiles();
                if (!press) return;
                if (tiles.Count > 0) StartMove(e, false);
                else if (e is Belt) game.hud.Toast("Os tapetes não se movem: apaga-os e desenha outra vez.", true);
                return;
            }
            var held = Moving;
            if (held is Shelf) TickShelf(on, press, cell);
            else if (held is LiftStation l) ShowLiftCells(on, cell, l.kind, game.CanMove(l, cell, Rotation));
            else if (held is Delivery)
            {
                tiles.Clear();
                if (on)
                {
                    var c = game.CanMove(held, cell, Rotation) ? good : bad;
                    // A primeira célula é por onde as peças entram.
                    foreach (var p in Delivery.Footprint(cell, Rotation)) tiles.Add((p, c, p == cell ? Rotation : -1));
                }
                ShowTiles();
            }
            else
            {
                machineGhost.SetActive(on);
                if (on)
                {
                    machineGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
                    footprint.sharedMaterial = Mats.Ghost(game.CanMove(held, cell, Rotation) ? good : bad);
                }
            }
            if (!press) return;
            var moved = game.Move(held, cell, Rotation);
            if (moved == null) return;
            if (moveOnce) { SetMode(BuildMode.Select); game.hud.ShowCard(moved); }
            else SetMode(BuildMode.Move);
        }

        // ---------- Máquinas ----------

        void TickMachine(bool on, bool press, Vector2Int cell)
        {
            machineGhost.SetActive(on);
            if (!on) return;
            bool ok = game.CanPlace(cell, Rotation);
            machineGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            footprint.sharedMaterial = Mats.Ghost(!ok || game.Money < Placing.Cost ? bad : game.Tight(Placing.Cost) != null ? path1 : good);
            if (press) game.PlaceMachine(Placing, cell, Rotation);
        }

        void Remove(Entity e) => game.RemoveEntity(e);
    }
}
