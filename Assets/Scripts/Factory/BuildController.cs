using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Factory
{
    public enum BuildMode { Select, Belt, Machine, Delete, Lift, Shelf, Move, Floor, Space, Power, Store, Put, Mark, Dock, Route }

    /// <summary>O que se está a marcar no chão.</summary>
    public enum MarkTool { Zona, Faixa, Seta, Simbolo, Placa, Apagar }

    /// <summary>Construir na fábrica com o rato: desenhar tapetes, colocar, mover e apagar.</summary>
    public sealed class BuildController
    {
        readonly Game game;
        readonly FactoryGrid grid;
        readonly List<Vector2Int> path = new List<Vector2Int>();
        readonly List<GameObject> marks = new List<GameObject>();
        readonly Transform ghostRoot;
        GameObject machineGhost, shelfGhost, dockGhost;
        MeshRenderer footprint;
        Mesh cellMesh, arrowMesh;
        bool dragging;

        static readonly Color good = new Color(0.39f, 0.88f, 0.5f, 0.45f), bad = new Color(1, 0.33f, 0.25f, 0.45f), path1 = new Color(0.95f, 0.7f, 0.2f, 0.5f), orange = new Color(1, 0.42f, 0.1f, 0.55f);

        public BuildMode Mode { get; private set; }
        public MachineBlueprint Placing { get; private set; }
        /// <summary>O que se tem na mão para mudar de sítio. Null em modo Move quer dizer que ainda se está a escolher.</summary>
        public Entity Moving { get; private set; }
        bool moveOnce;
        public int Rotation { get; private set; } = 1;
        /// <summary>Variante dos tapetes que se vão desenhar, e como viram nos cantos.</summary>
        public ConveyorKind Kind;
        public CornerKind Corner;
        /// <summary>Nível dos tapetes que se vão pôr, de 0 a 2.</summary>
        public int BeltLevel;
        /// <summary>Largura dos tapetes que se vão desenhar, em células, e o lado para onde crescem: 1 para a direita de quem anda com eles.</summary>
        public int BeltWide = 1, BeltSide = 1;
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
        /// <summary>É a zona das estantes que se está a aumentar ou a diminuir?</summary>
        public bool SpaceStore { get; private set; }
        /// <summary>O que dá o retângulo escolhido.</summary>
        public Land.Offer Offer { get; private set; }
        public string HoverText { get; private set; } = "";
        /// <summary>Linha guardada que se tem na mão.</summary>
        public StoredLine Line { get; private set; }
        /// <summary>A linha está só a mudar de sítio: largá-la deixa-a onde estava.</summary>
        bool lineMoving;
        int rotationBefore;
        GameObject lineGhost;
        public event System.Action ModeChanged, SelectionChanged;

        // ---------- Selecionar ----------

        /// <summary>O que está selecionado. Arrastar com o botão esquerdo, sem nada na mão, escolhe tudo o que o retângulo apanha.</summary>
        public readonly List<Entity> Selected = new List<Entity>();
        /// <summary>Já se carregou uma vez em apagar: a segunda apaga mesmo.</summary>
        public bool Armed { get; private set; }
        readonly List<Entity> boxed = new List<Entity>();
        static readonly Color chosenColor = new Color(0.2f, 0.55f, 1, 0.5f);
        bool held, boxing, redrawSelection;
        Vector2 heldAt;
        Vector2Int boxFrom, boxTo;
        Entity heldOn;

        /// <summary>O grupo, se o que está selecionado são os tapetes todos dele e mais nada.</summary>
        public BeltGroup SelectedGroup
        {
            get
            {
                if (Selected.Count == 0 || !(Selected[0] is Belt first) || !(game.groups.Of(first) is BeltGroup g)) return null;
                return Selected.TrueForAll(e => e is Belt b && b.group == g.id) && game.groups.Members(g).Count == Selected.Count ? g : null;
            }
        }

        public void Select(IEnumerable<Entity> things)
        {
            // Um tapete largo escolhe-se sempre inteiro de um lado ao outro.
            var now = BeltLanes.Whole(things);
            if (now.Count > 0) game.hud.ShowCard(null);
            Selected.Clear();
            Selected.AddRange(now);
            Changed();
        }

        public void SelectGroup(BeltGroup g) => Select(game.groups.Members(g));

        /// <summary>Leva a câmara até ao grupo e escolhe-o.</summary>
        public void SeeGroup(BeltGroup g)
        {
            var all = game.groups.Members(g);
            if (all.Count == 0) return;
            int level = FactoryGrid.Level(all[0].cell);
            game.ShowLevel(level);
            Vector3 low = FactoryGrid.World(all[0].cell), high = low;
            foreach (var b in all) if (FactoryGrid.Level(b.cell) == level) { low = Vector3.Min(low, FactoryGrid.World(b.cell)); high = Vector3.Max(high, FactoryGrid.World(b.cell)); }
            game.rig.LookAt((low + high) / 2, Mathf.Max(16, (high - low).magnitude * 1.6f));
            Select(all);
        }

        /// <summary>Todos os tapetes ligados a este, para trás e para a frente.</summary>
        public void SelectLine(Belt from)
        {
            var all = new List<Belt> { from };
            var seen = new HashSet<Belt>(all);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].row != null) foreach (var n in all[i].row.cells) if (seen.Add(n)) all.Add(n);
                for (int d = 0; d < 4; d++)
                    if (grid[all[i].cell + Dir.Cell(d)] is Belt n && (all[i].HasOut(d) || n.HasOut(Dir.Opposite(d))) && seen.Add(n)) all.Add(n);
            }
            Select(all);
        }

        /// <summary>O tapete inteiro de que esta célula faz parte, para o regular.</summary>
        public void SelectPiece(Belt b) => Select(game.care.PiecesOf(new[] { b })[0]);

        /// <summary>Larga o que está selecionado.</summary>
        public void Drop() { if (Selected.Count > 0) Select(new Entity[0]); }

        void Changed()
        {
            Armed = false;
            redrawSelection = true;
            SelectionChanged?.Invoke();
        }

        public void RemoveSelected()
        {
            if (!Armed) { Changed(); Armed = true; SelectionChanged?.Invoke(); return; }
            game.RemoveThings(Selected.ToArray());
            Drop();
        }

        /// <summary>Guarda o que está selecionado. Com move fica logo na mão, para o pôr noutro sítio.</summary>
        public void StoreSelected(bool move)
        {
            var line = game.StoreThings(game.ViewLevel, Selected, SelectedGroup?.name);
            if (line == null) return;
            Drop();
            if (move) { StartLine(line, true); return; }
            game.hud.Toast($"{line.name} guardada: {line.Contents}. Está em Máquinas, em \"Guardadas\".", false);
        }

        static bool Pickable(Entity e) => e != null && (e.Removable || e is Factory.Dock);

        /// <summary>A célula debaixo do rato à altura dos tapetes, mesmo fora da fábrica.</summary>
        bool AnyCell(Vector2 at, out Vector2Int cell)
        {
            cell = default;
            var ray = game.rig.cam.ScreenPointToRay(at);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float d = (game.ViewLevel * Factory.Lift.LevelHeight + BeltPath.Top - ray.origin.y) / ray.direction.y;
            if (d < 0 || d > 500) return false;
            var p = ray.GetPoint(d);
            cell = new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            return true;
        }

        /// <summary>Um clique abre o cartão; arrastar seleciona. Com Shift junta-se ao que já estava.</summary>
        void TickSelect(Mouse mouse, bool pointerFree)
        {
            var at = mouse.position.ReadValue();
            int level = game.ViewLevel;
            bool over = AnyCell(at, out var cell);
            if (mouse.leftButton.wasPressedThisFrame && pointerFree && over)
            {
                (held, boxing, heldAt, boxFrom) = (true, false, at, cell);
                heldOn = MouseCell(out var c) && Pickable(grid[c]) ? grid[c] : null;
            }
            if (!held) return;
            bool more = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            if (!boxing && (at - heldAt).magnitude > Screen.height * 0.012f)
            {
                boxing = true;
                boxTo = new Vector2Int(int.MinValue, 0);
                game.hud.ShowCard(null);
            }
            if (boxing && over && cell != boxTo)
            {
                boxTo = cell;
                var min = Vector2Int.Min(boxFrom, boxTo);
                var r = new RectInt(min, Vector2Int.Max(boxFrom, boxTo) - min + Vector2Int.one);
                boxed.Clear();
                foreach (var e in grid.entities)
                    if (Pickable(e) && (!(e is Shelf) || game.storeRoom.Open) && e.cells.Exists(c => FactoryGrid.Level(c) == level && r.Contains(new Vector2Int(c.x, FactoryGrid.Z(c))))) boxed.Add(e);
                ShowZone(r, level, path1, BeltPath.Top);
                redrawSelection = true;
            }
            if (mouse.leftButton.isPressed) return;
            bool dragged = boxing;
            held = boxing = false;
            ShowZone(null, level, path1);
            redrawSelection = true;
            if (dragged)
            {
                var all = more ? new List<Entity>(Selected) : new List<Entity>();
                foreach (var e in boxed) if (!all.Contains(e)) all.Add(e);
                boxed.Clear();
                if (all.Count == 1 && !more) { Drop(); game.hud.ShowCard(all[0]); } else Select(all);
                return;
            }
            var one = heldOn != null && !heldOn.removed ? heldOn : null;
            if (more && one != null)
            {
                var all = new List<Entity>(Selected);
                if (!all.Contains(one)) all.Add(one);
                else foreach (var e in BeltLanes.Whole(new[] { one })) all.Remove(e);
                Select(all);
            }
            else if (one is Belt b && game.groups.Of(b) is BeltGroup g) SelectGroup(g);
            else { Drop(); game.hud.ShowCard(one); }
        }

        /// <summary>Pinta de azul o que está selecionado, e o que o retângulo está a apanhar.</summary>
        void ShowSelected()
        {
            if (Selected.RemoveAll(e => e.removed) > 0) Changed();
            if (!redrawSelection) return;
            redrawSelection = false;
            tiles.Clear();
            var done = new HashSet<Entity>();
            foreach (var l in new[] { Selected, boxed })
                foreach (var e in l)
                    if (!e.removed && done.Add(e))
                        foreach (var c in e.cells) if (FactoryGrid.Level(c) == game.ViewLevel) tiles.Add((c, chosenColor, -1));
            ShowTiles();
        }

        public BuildController(Game game)
        {
            this.game = game;
            grid = game.grid;
            ghostRoot = new GameObject("Marcas de construção").transform;
            cellMesh = new Kit().Box(new Vector3(0, 0.03f, 0), new Vector3(0.94f, 0.04f, 0.94f), Pal.Cream).ToMesh("Célula", out _);
            arrowMesh = new Kit().Arrow(new Vector3(0, 0.08f, 0), 0, 0.6f, Pal.Cream).ToMesh("Seta", out _);
        }

        /// <summary>Pega na ferramenta do espaço, para este nível.</summary>
        /// <param name="store">A zona das estantes, em vez da fábrica. Só no rés do chão.</param>
        public void StartSpace(int level, bool back, bool store = false)
        {
            SpaceStore = store && level == 0;
            SpaceBack = back && level < FactoryGrid.Levels;
            SpaceLevel = Mathf.Clamp(level, 0, Mathf.Min(FactoryGrid.Levels, Factory.Lift.MaxLevels - 1));
            SetMode(BuildMode.Space);
            game.ShowLevel(Mathf.Min(SpaceLevel, FactoryGrid.Levels - 1));
        }

        /// <summary>A empilhadora cujo trajeto se desenha, pelo lugar dela na lista. E se se está a apagar.</summary>
        public int RouteOf { get; private set; }
        public bool RouteErase { get; private set; }

        public void StartRoute(int who, bool erase)
        {
            (RouteOf, RouteErase) = (who, erase);
            if (game.ViewLevel != 0) game.ShowLevel(0);
            SetMode(BuildMode.Route);
        }

        static Color Own(Color c) { c.a = 0.55f; return c; }

        void TickRoute(Mouse mouse, bool on, bool press, Vector2Int cell)
        {
            if (press) { dragging = true; path.Clear(); path.Add(cell); }
            else if (dragging && on) Extend(cell);
            if (!dragging) { path.Clear(); if (on) path.Add(cell); }
            // Uma célula ocupada fica de fora: o trajeto passa a ter aí um corte.
            path.RemoveAll(c => !game.warehouse.Floor(c));
            tiles.Clear();
            foreach (var c in path) tiles.Add((c, RouteErase || !game.warehouse.Free(c) ? bad : Own(game.warehouse.trucks[RouteOf].Colour), -1));
            ShowTiles();
            if (!dragging || mouse.leftButton.isPressed) return;
            dragging = false;
            if (!RouteErase) path.RemoveAll(c => !game.warehouse.Free(c));
            game.PaintTrack(RouteOf, path, RouteErase);
            path.Clear();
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

        /// <summary>Pega numa zona com nome, com tudo o que lá está, para a pôr noutro sítio.</summary>
        public void MoveZone(ZoneData z)
        {
            SetMode(BuildMode.Select);
            game.ShowLevel(z.level);
            StartLine(game.LiftZone(z), true);
        }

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

        public void Turn() { if (Mode == BuildMode.Mark) markRot = markRot + 1 & 3; else Rotation = (Rotation + 1) & 3; }

        /// <summary>Pega numa coisa para a mudar de sítio. Nada muda até se clicar no sítio novo.</summary>
        /// <param name="once">Depois de a pousar, larga a ferramenta.</param>
        public void StartMove(Entity e, bool once)
        {
            if (e is Machine m) Rotation = m.rot;
            else if (e is Shelf s) Rotation = s.rot;
            else if (e is LiftStation l) Rotation = l.rot;
            else if (e is Delivery d) Rotation = d.rot;
            else if (e is Dock n) Rotation = n.rot;
            moveOnce = once;
            SetMode(BuildMode.Move, null, e);
        }

        public void SetMode(BuildMode m, MachineBlueprint bp = null, Entity moving = null)
        {
            if (m != BuildMode.Put && Line != null)
            {
                var (line, back) = (Line, lineMoving);
                (Line, lineMoving) = (null, false);
                if (back) game.ReturnLine(line);
            }
            if (Mode == BuildMode.Put && m != BuildMode.Put) Rotation = rotationBefore;
            if (lineGhost) Kit.DestroyTree(lineGhost);
            lineGhost = null;
            Mode = m;
            (held, boxing, heldOn) = (false, false, null);
            boxed.Clear();
            Selected.Clear();
            Armed = false;
            Placing = m == BuildMode.Machine ? bp : null;
            Moving = m == BuildMode.Move ? moving : null;
            var body = Placing ?? (Moving as Machine)?.bp;
            dragging = false;
            path.Clear();
            ShowPath();
            Zone = null;
            if (zoneMark) zoneMark.SetActive(false);
            ShowMark(null);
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
            // O modelo da entrada demora a fazer: faz-se uma vez e fica escondido.
            if ((m == BuildMode.Dock || Moving is Dock) && !dockGhost) new RealEntry((dockGhost = new GameObject("Entrada a colocar")).transform).t.parent.SetParent(ghostRoot, false);
            if (dockGhost) dockGhost.SetActive(false);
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
            if (Mode == BuildMode.Select && game.storeRoom.Hides(ray)) return false;
            int level = game.ViewLevel;
            float y = level * Factory.Lift.LevelHeight + (Mode == BuildMode.Select || Mode == BuildMode.Delete || (Mode == BuildMode.Move && Moving == null) ? BeltPath.Top : 0);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float d = (y - ray.origin.y) / ray.direction.y;
            if (d < 0) return false;
            Vector3 p = ray.GetPoint(d);
            var flat = new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            cell = FactoryGrid.On(level, flat);
            if (Mode == BuildMode.Route) return level == 0 && game.warehouse.Floor(flat);
            // As estantes ficam fora da zona de construção, no rés do chão.
            if (level == 0 && (Mode == BuildMode.Select || Mode == BuildMode.Delete || Mode == BuildMode.Shelf || (Mode == BuildMode.Move && (Moving == null || Moving is Shelf))) && FactoryGrid.InStore(flat)) return game.storeRoom.Open;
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
                    else if (Selected.Count > 0) Drop();
                    else if (Mode != BuildMode.Select) SetMode(BuildMode.Select); else game.hud.Back();
                }
                if (kb.enterKey.wasPressedThisFrame && ZoneReady) ConfirmZone();
                if (kb.rKey.wasPressedThisFrame) Turn();
                if (kb.pageUpKey.wasPressedThisFrame) game.ShowLevel(game.ViewLevel + 1);
                if (kb.pageDownKey.wasPressedThisFrame) game.ShowLevel(game.ViewLevel - 1);
                if (kb.digit1Key.wasPressedThisFrame) SetMode(BuildMode.Belt);
                if (kb.xKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) { if (Selected.Count > 0) RemoveSelected(); else SetMode(BuildMode.Delete); }
            }
            if (mouse == null) return;
            if (Mode == BuildMode.Floor) { TickFloor(mouse, pointerFree); return; }
            if (Mode == BuildMode.Space) { TickSpace(mouse, pointerFree); return; }
            if (Mode == BuildMode.Mark) { TickMark(mouse, pointerFree); return; }
            if (Mode == BuildMode.Power || Mode == BuildMode.Store) { TickPower(mouse, pointerFree); return; }
            bool on = MouseCell(out var cell) && (pointerFree || dragging);
            bool press = mouse.leftButton.wasPressedThisFrame && pointerFree && on;
            switch (Mode)
            {
                case BuildMode.Belt: TickBelt(mouse, on, press, cell); break;
                case BuildMode.Route: TickRoute(mouse, on, press, cell); break;
                case BuildMode.Machine: TickMachine(on, press, cell); break;
                case BuildMode.Lift: TickLift(on, press, cell); break;
                case BuildMode.Shelf: TickShelf(on, press, cell); break;
                case BuildMode.Dock: TickDock(on, press, cell); break;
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
                    ShowSelected();
                    if (!held && pointerFree && Touched(mouse.position.ReadValue(), out var entry) is var touch && touch != RealEntry.Touch.None)
                    {
                        bool stop = touch == RealEntry.Touch.Stop;
                        HoverText = $"{game.warehouse.NameOf(entry)}: " + (!stop ? "abrir as definições." : entry.Stopped ? "voltar a andar." : "parar.");
                        // O menu só abre ao largar: se abrisse logo, o mesmo clique carregava no que aparecesse debaixo do rato.
                        if (mouse.leftButton.wasPressedThisFrame)
                        {
                            if (stop) game.HaltEntry(entry, !entry.Stopped);
                            touched = stop ? null : entry;
                        }
                        else if (mouse.leftButton.wasReleasedThisFrame && touched != null)
                        {
                            if (touched == entry && !stop) game.hud.ShowEntry(entry);
                            touched = null;
                        }
                        break;
                    }
                    if (!on && pointerFree && game.storeRoom.Hides(game.rig.cam.ScreenPointToRay(mouse.position.ReadValue()))) HoverText = "Armazém fechado. Carrega em Armazém, lá em cima, para o veres por dentro.";
                    else if (on && grid[cell] is Entity { off: true }) HoverText = "Está numa zona desligada. Liga-a outra vez em Contas.";
                    else if (on && grid[cell] is Machine m)
                    {
                        HoverText = m.Core.Blocked
                            ? $"{m.bp.name}: saída bloqueada. Liga um tapete à seta laranja."
                            : m.Core.Problem != null ? $"{m.bp.name} não juntou: {m.Core.Problem}"
                            : m.Core.Waiting ? $"{m.bp.name}: à espera da peça 2, que entra pela célula do braço."
                            : $"{m.bp.name}: {(m.Made == 1 ? "1 peça feita" : m.Made + " peças feitas")}. Clica para a editar ou mover.";
                    }
                    else if (on && grid[cell] is Belt { broken: > 0 }) HoverText = "Este tapete está avariado. Clica nele para o reparar.";
                    else if (on && grid[cell] is Belt { Refusing: string no }) HoverText = $"Está uma peça parada antes deste tapete: {no}.";
                    else if (on && grid[cell] is Belt t && game.groups.Of(t) is BeltGroup g)
                    {
                        HoverText = $"{g.name}: grupo de tapetes. Clica para mudar todos de uma vez.";
                    }
                    else if (on && grid[cell] is Shelf s)
                    {
                        HoverText = $"Estante de {RawLoad.Name(s.kind)}: {s.Count} de {Shelf.Capacity}.";
                    }
                    else if (on && grid[cell] is Dock n)
                    {
                        HoverText = $"{game.warehouse.NameOf(n)}: recebe {RawLoad.Name(n.Wanted)}. Clica para escolher outro material ou mudá-la de sítio.";
                    }
                    else if (on && grid[cell] is LiftStation l)
                    {
                        HoverText = l.Blocked >= 0 ? $"{l.Title}. Falta um tapete à saída do nível {l.Blocked + 1}." : $"{l.Title}. Clica para escolher para onde vão as peças de cada nível.";
                    }
                    TickSelect(mouse, pointerFree);
                    break;
            }
        }

        /// <summary>O ecrã em que se carregou, até se largar.</summary>
        Dock touched;

        /// <summary>O botão de stop ou o ecrã de uma entrada que está debaixo do rato. Ganha a mais perto da câmara.</summary>
        RealEntry.Touch Touched(Vector2 at, out Dock dock)
        {
            dock = null;
            var best = RealEntry.Touch.None;
            if (game.ViewLevel != 0) return best;
            var cam = game.rig.cam;
            var ray = cam.ScreenPointToRay(at);
            float near = float.MaxValue, slack = 9 * 2 * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2) / Screen.height;
            foreach (var d in game.warehouse.docks)
                if (d.Hit(ray, slack, out float far) is var hit && hit != RealEntry.Touch.None && far < near) (near, best, dock) = (far, hit, d);
            return best;
        }

        // ---------- Tapetes ----------

        /// <summary>O que custa o que se tem na mão: a máquina, ou o tapete que se está a desenhar.</summary>
        public int Price
        {
            get
            {
                if (Mode == BuildMode.Machine) return Placing.Cost;
                if (Mode == BuildMode.Dock) return Factory.Dock.Price;
                if (Mode == BuildMode.Mark) return Marking == MarkTool.Zona ? Zone != null ? Balance.ZonePrice : 0 : mark?.Price ?? 0;
                if (Mode != BuildMode.Belt) return 0;
                int n = 0;
                foreach (var c in path) if (grid.Free(c)) n++;
                if (path.Count > 1 && BeltWide > 1) n = BeltLanes.Cells(path, BeltWide, BeltSide).FindAll(grid.Free).Count;
                return n * Balance.BeltPrice(Kind);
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
            // As outras faixas de um tapete largo.
            if (Mode == BuildMode.Belt && !deleting && BeltWide > 1 && path.Count > 1)
                foreach (var c in BeltLanes.Cells(path, BeltWide, BeltSide)) if (!path.Contains(c)) tiles.Add((c, grid.Free(c) ? path1 : bad, -1));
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

        Vector2Int dockCell = new Vector2Int(-99, 0);
        int dockRot;
        string dockNo;
        float dockAt;

        void TickDock(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            dockGhost.SetActive(on);
            if (on)
            {
                // Tal como nas estantes, procurar o caminho só quando muda alguma coisa.
                if (cell != dockCell || Rotation != dockRot || press || Time.unscaledTime > dockAt)
                {
                    (dockCell, dockRot, dockAt) = (cell, Rotation, Time.unscaledTime + 0.5f);
                    dockNo = game.warehouse.RefuseDock(cell, Rotation, Moving as Dock);
                }
                HoverText = dockNo ?? "";
                foreach (var c in Factory.Dock.Footprint(cell, Rotation)) tiles.Add((c, dockNo == null ? good : bad, -1));
                foreach (var c in Factory.Dock.Aisle(cell, Rotation)) tiles.Add((c, path1, -1));
                // Por aqui saem as peças.
                tiles.Add((cell + Dir.Cell(Rotation), dockNo == null ? good : bad, Rotation));
                Factory.Dock.Place(dockGhost.transform, cell, Rotation);
            }
            ShowTiles();
            if (press && Mode == BuildMode.Dock) game.PlaceDock(game.hud.Picked, cell, Rotation);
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
        void ShowZone(RectInt? show, int level, Color color, float up = 0)
        {
            if (!zoneMark) zoneMark = Kit.Show("Zona de chão", ghostRoot, new Kit().Box(new Vector3(0, 0.03f, 0), new Vector3(1, 0.04f, 1), Pal.Cream).ToMesh("Zona", out _), Mats.Ghost(path1));
            zoneMark.SetActive(show != null);
            if (show is RectInt r) ShowBox(r.center - Vector2.one * 0.5f, new Vector2(r.width - 0.06f, r.height - 0.06f), level, color);
            if (up > 0) zoneMark.transform.position += Vector3.up * up;
        }

        void ShowBox(Vector2 centre, Vector2 size, int level, Color color)
        {
            zoneMark.SetActive(true);
            zoneMark.transform.position = new Vector3(centre.x, level * Factory.Lift.LevelHeight, centre.y);
            zoneMark.transform.localScale = new Vector3(size.x, 1, size.y);
            zoneMark.GetComponent<MeshRenderer>().sharedMaterial = Mats.Ghost(color);
        }

        // ---------- Zonas e marcações ----------

        public MarkTool Marking { get; private set; }
        public int MarkColor, MarkStyle, MarkSymbol = 10;
        public string MarkText = "Aviso", ZoneName;
        int markRot;
        Vector2Int stripeFrom;
        /// <summary>A marcação que se tem na mão, já desenhada no sítio. Null se não pode ficar aqui.</summary>
        MarkData mark;
        GameObject markGhost;
        string markKey;

        public void StartMark(MarkTool tool)
        {
            if (Mode != BuildMode.Mark || Marking != tool) markRot = tool == MarkTool.Seta ? 1 : 0;
            Marking = tool;
            SetMode(BuildMode.Mark);
        }

        void ShowMark(MarkData m)
        {
            mark = m;
            string key = m == null ? null : JsonUtility.ToJson(m);
            if (key == markKey) return;
            markKey = key;
            if (markGhost) Kit.DestroyTree(markGhost);
            markGhost = m == null ? null : game.zones.Draw(m, ghostRoot);
        }

        void TickMark(Mouse mouse, bool pointerFree)
        {
            int level = game.ViewLevel;
            if (Marking == MarkTool.Zona)
            {
                var show = DragZone(mouse, pointerFree, level, FloorPlan.Area(level), c => FloorPlan.Covers(level, c));
                string no = Zone is RectInt z ? game.zones.Refuse(level, z) : null;
                HoverText = no ?? "";
                ShowZone(show, level, Zone == null ? path1 : no != null || game.Money < Balance.ZonePrice ? bad : good);
                return;
            }
            ShowZone(null, level, path1);
            var ray = game.rig.cam.ScreenPointToRay(mouse.position.ReadValue());
            float d = (level * Factory.Lift.LevelHeight - ray.origin.y) / ray.direction.y;
            bool on = Mathf.Abs(ray.direction.y) > 1e-4f && d > 0 && (pointerFree || dragging);
            if (!on) { ShowMark(null); return; }
            Vector3 hit = ray.GetPoint(d);
            var p = new Vector2(hit.x, hit.z);
            bool press = mouse.leftButton.wasPressedThisFrame && pointerFree;
            if (Marking == MarkTool.Apagar)
            {
                var near = game.zones.Near(level, p);
                if (near == null) return;
                HoverText = "Clica para apagar.";
                Vector2 a = near.at, b = near.Kind == MarkKind.Faixa ? near.to : near.at;
                var size = near.Kind switch { MarkKind.Faixa => new Vector2(Mathf.Abs(b.x - a.x) + 0.3f, Mathf.Abs(b.y - a.y) + 0.3f), MarkKind.Placa => Vector2.one * 0.6f, _ => Vector2.one * 0.94f };
                ShowBox((a + b) / 2 - (near.OnCorner ? Vector2.one * 0.5f : Vector2.zero), size, level, bad);
                if (press) game.RemoveMark(near);
                return;
            }
            Vector2Int cell = Vector2Int.RoundToInt(p), corner = Vector2Int.RoundToInt(p + Vector2.one * 0.5f);
            var m = new MarkData { kind = (int)Marking - 1, level = level, color = MarkColor, at = cell, to = cell, rot = markRot };
            if (Marking == MarkTool.Simbolo) m.style = MarkSymbol;
            if (Marking == MarkTool.Placa) { m.at = m.to = corner; m.text = MarkText; }
            if (Marking != MarkTool.Faixa)
            {
                ShowMark(Zones.Fits(m) ? m : null);
                if (press && mark != null && game.AddMark(m.Copy())) ShowMark(null);
                return;
            }
            if (press) { dragging = true; stripeFrom = corner; }
            if (!dragging)
            {
                // Mostra o canto onde a faixa vai começar.
                ShowMark(null);
                if (FloorPlan.Covers(level, cell)) ShowBox(corner - Vector2.one * 0.5f, Vector2.one * 0.26f, level, path1);
                return;
            }
            // Sempre a direito, para o lado em que se andou mais.
            var to = corner - stripeFrom;
            (m.at, m.to, m.rot, m.style) = (stripeFrom, stripeFrom + (Mathf.Abs(to.x) >= Mathf.Abs(to.y) ? new Vector2Int(to.x, 0) : new Vector2Int(0, to.y)), 0, MarkStyle);
            bool fits = Zones.Fits(m);
            if (m.Length > 0 && !fits) HoverText = "A faixa tem de ficar toda dentro da fábrica.";
            ShowMark(fits ? m : null);
            if (mouse.leftButton.isPressed) return;
            dragging = false;
            if (fits) game.AddMark(m.Copy());
            ShowMark(null);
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
            if (!on && zoneMark) zoneMark.SetActive(false);
            if (on)
            {
                int level = game.ViewLevel;
                var spot = new Vector2Int(cell.x, FactoryGrid.Z(cell));
                lineCells.Clear();
                if (!game.lines.Fits(Line, level, spot, Rotation, lineCells)) HoverText = game.lines.Refusal(Line, level, spot, Rotation);
                if (Line.zones.Count > 0) ShowZone(Line.ZoneAt(Line.zones[0], spot, Rotation), level, HoverText == "" ? good : bad);
                foreach (var (c, ok, way) in lineCells) tiles.Add((c, ok ? good : bad, way));
                for (int i = 0; i < Line.machines.Count; i++)
                    lineGhost.transform.GetChild(i).SetPositionAndRotation(FactoryGrid.World(FactoryGrid.On(level, Line.At(Line.machines[i].cell, spot, Rotation))), Dir.Yaw(Line.machines[i].rot + Rotation));
                if (press && game.PutLine(Line, level, spot, Rotation))
                {
                    string say = $"{Line.name} {(lineMoving ? "no sítio novo" : "de volta à fábrica")}.";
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
            // Ao tirar espaço às estantes, a empilhadora que lá andava pode já ter saído.
            bool again = SpaceStore && SpaceBack && Time.frameCount % 30 == 0;
            if (!again && Equals(show, spaceShown) && spaceMoney == game.Money && spaceCells == FactoryGrid.Paid(SpaceLevel)) return;
            (spaceMoney, spaceCells) = (game.Money, FactoryGrid.Paid(SpaceLevel));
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
            Offer = SpaceStore ? SpaceBack ? Land.GiveStoreBack(game.warehouse, r) : Land.BuyStore(r) : SpaceBack ? Land.GiveBack(grid, SpaceLevel, r) : Land.Buy(SpaceLevel, r);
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
            var s = FactoryGrid.StoreBounds;
            // No rés do chão também se vê à volta das estantes.
            if (SpaceLevel == 0) b.SetMinMax(Vector2Int.Min(b.min, s.min + Vector2Int.one * 10), Vector2Int.Max(b.max, s.max));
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
                if (!ZoneReady) return;
                var r = Zone.Value;
                if (SpaceStore ? SpaceBack ? game.GiveStore(r) : game.BuyStore(r) : SpaceBack ? game.GiveSpace(SpaceLevel, r) : game.BuySpace(SpaceLevel, r)) StartSpace(SpaceLevel, SpaceBack, SpaceStore);
                return;
            }
            if (Mode == BuildMode.Mark)
            {
                if (!ZoneReady || game.AddZone(game.ViewLevel, Zone.Value, ZoneName, MarkColor) == null) return;
                ZoneName = null;
                SetMode(BuildMode.Mark);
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
                if (e is Machine || e is Shelf || e is LiftStation || e is Delivery || e is Dock)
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
            else if (held is Dock) TickDock(on, press, cell);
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
            string floor = game.FloorNo(Placing, cell, Rotation);
            HoverText = floor ?? "";
            bool ok = floor == null && game.CanPlace(cell, Rotation);
            machineGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            footprint.sharedMaterial = Mats.Ghost(!ok || game.Money < Placing.Cost ? bad : game.Tight(Placing.Cost) != null ? path1 : good);
            if (press) game.PlaceMachine(Placing, cell, Rotation);
        }

        void Remove(Entity e) => game.RemoveEntity(e);
    }
}
