using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Factory
{
    /// <summary>O que se escolhe de uma área.</summary>
    public enum AreaPick { Tudo, Máquinas, Tapetes, Peças }

    public enum BuildMode { Select, Belt, Machine, Delete, Lift, Shelf, Move, Floor, Space, Power, Store, Put, Mark, Dock, Route, Tube, Pump, Bin, Turner, Inspector, Plant, Vat, Cross, Checker, Rack, Sorter, Oval, Load, Feeder, Gauge, Sense, Gear }

    /// <summary>O que se faz aos tubos de tinta.</summary>
    public enum TubeTool { Pôr, Mudar, Apagar, Válvula }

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
        /// <summary>Uma máquina de vidro na mão: os braços e os tapetes dela.</summary>
        GlassCell ghostCell;
        PlasticCell ghostMelt;
        GameObject machineGhost, shelfGhost, dockGhost, pumpGhost, tubeGhost;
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
        /// <summary>Quantos tapetes saem se a máquina que se tem na mão ficar aqui.</summary>
        public int Replaces { get; private set; }

        /// <summary>As células que a máquina na mão vai ocupar, ou null se não é uma máquina.</summary>
        IEnumerable<Vector2Int> InPlace(Vector2Int c) => (Mode, Moving) switch
        {
            (BuildMode.Machine, _) => Machine.Footprint(c, Rotation, Placing),
            (BuildMode.Move, Machine m) => Machine.Footprint(c, Rotation, m.bp),
            (BuildMode.Bin or BuildMode.Turner or BuildMode.Inspector or BuildMode.Pump or BuildMode.Feeder, _) or (BuildMode.Move, Bin or Turner or Inspector or Pump or Feeder or SenseBox) => new[] { c },
            (BuildMode.Sense, _) when !Factory.Sense.OnBelt(SenseInHand) => new[] { c },
            (BuildMode.Checker, _) or (BuildMode.Move, Checker) => Checker.Footprint(c, Rotation),
            (BuildMode.Sorter, _) or (BuildMode.Move, Sorter) => Sorter.Footprint(c, Rotation),
            (BuildMode.Oval, _) => Oval.Footprint(c, Rotation, OvalLong),
            (BuildMode.Move, Oval o) => Oval.Footprint(c, Rotation, o.length),
            (BuildMode.Plant, _) or (BuildMode.Move, GlassPlant) => GlassPlant.Footprint(c, Rotation),
            (BuildMode.Gear, _) => Factory.Gear.Footprint(GearInHand, c, Rotation),
            (BuildMode.Move, Gear g) => Factory.Gear.Footprint(g.kind, c, Rotation),
            (BuildMode.Rack, _) => BufferRack.Footprint(c, Rotation, RackInHand),
            (BuildMode.Move, BufferRack r) => BufferRack.Footprint(c, Rotation, r.size),
            (BuildMode.Vat, _) => Factory.Vat.Footprint(VatInHand, c, Rotation),
            (BuildMode.Move, Vat v) => Factory.Vat.Footprint(v.kind, c, Rotation),
            _ => null
        };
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
        /// <summary>As células que o retângulo está a apanhar: azul a escolher, vermelho claro a apagar.</summary>
        static readonly Color boxColor = new Color(0.2f, 0.6f, 1, 0.5f), wipeColor = new Color(1, 0.33f, 0.25f, 0.24f);
        static readonly Color chosenColor = new Color(1, 0.76f, 0.12f, 0.45f);
        bool held, boxing, redrawSelection;
        Vector2 heldAt;
        Vector2Int boxFrom, boxTo;
        Entity heldOn;
        Forklift heldTruck;

        /// <summary>Foi escolhido a arrastar no chão ou com Shift, e não com um clique numa coisa só.</summary>
        public bool Boxed { get; private set; }

        /// <summary>O grupo, se o que está selecionado é tudo o que ele tem e mais nada.</summary>
        public BeltGroup SelectedGroup
        {
            get
            {
                if (Selected.Count == 0 || !(game.groups.Of(Selected[0]) is BeltGroup g)) return null;
                return Selected.TrueForAll(e => game.groups.Of(e) == g) && game.groups.Things(g).Count == Selected.Count ? g : null;
            }
        }

        /// <summary>Tudo o que a última área apanhou, mesmo o que os botões do painel deixaram de fora.</summary>
        readonly List<Entity> area = new List<Entity>();
        /// <summary>O botão aceso no painel. Nulo se se escolheu só uma parte, pela lista.</summary>
        public AreaPick? Choice { get; private set; }
        /// <summary>As peças escolhidas, com Objetos: as que lá estavam nesse instante. Seguem escolhidas enquanto andam.</summary>
        public readonly List<PartItem> Loose = new List<PartItem>();
        /// <summary>E o material que estava nas estantes da área.</summary>
        public readonly List<(RawLoad load, Renderer[] seen)> Stock = new List<(RawLoad, Renderer[])>();
        public bool ByPieces => Boxed && Choice == AreaPick.Peças;
        public bool Chosen => Selected.Count > 0 || ByPieces;

        static bool Carries(Entity e) => e is Belt or Crossover or Oval;
        static bool Fits(Entity e, AreaPick p) => p == AreaPick.Tudo || p == AreaPick.Tapetes && Carries(e) || p == AreaPick.Máquinas && !Carries(e);
        public int InArea(AreaPick p) => area.Count(e => !e.removed && Fits(e, p));

        /// <summary>Fica só com as máquinas da área, com os tapetes, com as peças que lá estão, ou outra vez com tudo.</summary>
        public void Choose(AreaPick p)
        {
            var there = area.Where(e => !e.removed).ToList();
            Select(there.FindAll(e => p != AreaPick.Peças && Fits(e, p)), true, true);
            Choice = p;
            if (p != AreaPick.Peças) return;
            Loose.AddRange(there.SelectMany(e => e.Pieces).Where(i => i != null && i.t).Distinct());
            foreach (var e in there)
                if (e is Shelf { endless: false } s)
                    for (int i = 0; i < Shelf.Slots; i++) if (s.LoadAt(i) is RawLoad l && l.t) Stock.Add((l, l.t.GetComponentsInChildren<Renderer>()));
        }

        /// <summary>De entre as peças escolhidas, fica só com estas.</summary>
        public void Narrow(System.Predicate<PartItem> item, System.Predicate<RawLoad> load)
        {
            Loose.RemoveAll(i => !item(i));
            Stock.RemoveAll(s => !load(s.load));
            Changed();
        }

        /// <summary>As que já saíram da fábrica deixam de estar escolhidas.</summary>
        public void Prune()
        {
            Loose.RemoveAll(i => !i.t);
            Stock.RemoveAll(s => !s.load.t);
        }

        /// <param name="inside">Uma parte da área que já lá está: os botões ainda a sabem toda.</param>
        public void Select(IEnumerable<Entity> things, bool boxed = false, bool inside = false)
        {
            // Um tapete largo escolhe-se sempre inteiro de um lado ao outro.
            var now = BeltLanes.Whole(things);
            if (!inside) { area.Clear(); if (boxed) area.AddRange(now); }
            Loose.Clear();
            Stock.Clear();
            Choice = !boxed ? null : !inside ? AreaPick.Tudo : new[] { AreaPick.Tudo, AreaPick.Máquinas, AreaPick.Tapetes }.Cast<AreaPick?>().FirstOrDefault(p => now.Count == InArea(p.Value) && now.TrueForAll(e => Fits(e, p.Value)));
            if (now.Count > 0) game.hud.ShowCard(null);
            Boxed = boxed;
            Selected.Clear();
            Selected.AddRange(now);
            Changed();
        }

        public void SelectGroup(BeltGroup g) => Select(game.groups.Things(g));

        /// <summary>Faz uma cópia do que está selecionado e deixa-a na mão. Só se paga ao pousá-la.</summary>
        public void CopySelected()
        {
            var line = game.lines.Copy(game.ViewLevel, Selected);
            if (line == null) { game.hud.Toast("Aqui não há nada que se possa duplicar.", true); return; }
            line.group = SelectedGroup?.name;
            Drop();
            StartLine(line);
        }

        /// <summary>O que se copiou com Ctrl+C. Fica até se copiar outra coisa.</summary>
        public StoredLine Clip { get; private set; }

        /// <summary>Copia o que está escolhido, para colar depois quantas vezes se quiser. O que está escolhido fica como estava.</summary>
        public void CopyToClip()
        {
            var things = Selected.Count > 0 ? new List<Entity>(Selected) : game.hud.Shown is Entity one ? new List<Entity> { one } : new List<Entity>();
            if (things.Count == 0) { game.hud.Toast("Seleciona primeiro o que queres copiar.", true); return; }
            var line = game.lines.Copy(game.ViewLevel, things);
            if (line == null) { game.hud.Toast(things[0] is Delivery ? "A saída não se copia." : "Aqui não há nada que se possa copiar.", true); return; }
            line.group = SelectedGroup?.name;
            Clip = line;
            bool tubes = things.Exists(e => (e is Pump || e is Factory.Vat || e is Machine { bp: { IsBooth: true } }) && e.cells.Exists(c => game.tubes.All(c) != null));
            game.hud.Toast($"Copiado: {line.Contents}. Ctrl+V cola, {(line.Value > 0 ? $"por {Ui.Euro(line.Value)} de cada vez" : "sem custos")}.{(tubes ? " Os tubos de tinta não vão." : "")}", false);
        }

        /// <summary>Põe na mão uma cópia do que se copiou. Só se paga ao pousá-la.</summary>
        public void Paste()
        {
            if (Clip == null) { game.hud.Toast("Ainda não copiaste nada. Seleciona e carrega em Ctrl+C.", true); return; }
            game.hud.ShowCard(null);
            StartLine(Clip.Again());
        }

        /// <summary>Leva a câmara até ao grupo e escolhe-o.</summary>
        public void SeeGroup(BeltGroup g)
        {
            var all = game.groups.Things(g);
            if (all.Count == 0) return;
            int level = FactoryGrid.Level(all[0].cells[0]);
            game.ShowLevel(level);
            Vector3 low = FactoryGrid.World(all[0].cells[0]), high = low;
            foreach (var e in all) foreach (var c in e.cells) if (FactoryGrid.Level(c) == level) { low = Vector3.Min(low, FactoryGrid.World(c)); high = Vector3.Max(high, FactoryGrid.World(c)); }
            game.rig.LookAt((low + high) / 2, Mathf.Max(16, (high - low).magnitude * 1.6f));
            Select(all);
        }

        /// <summary>O que está debaixo do rato sem nada na mão, para o ecrã lhe pôr o nome e o contorno.</summary>
        public Entity Hovered { get; private set; }
        /// <summary>A placa de pé debaixo do rato.</summary>
        public MarkData HoveredSign { get; private set; }

        public void SelectLine(Belt from) => Select(LineOf(from));

        /// <summary>Todos os tapetes ligados a este, para trás e para a frente.</summary>
        public List<Belt> LineOf(Belt from)
        {
            var all = new List<Belt> { from };
            var seen = new HashSet<Belt>(all);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].row != null) foreach (var n in all[i].row.cells) if (seen.Add(n)) all.Add(n);
                for (int d = 0; d < 4; d++)
                {
                    if (all[i].HasOut(d) && grid[all[i].Ahead(d)] is Belt n && seen.Add(n)) all.Add(n);
                    if (all[i].Feeder(grid, d) is Belt p && seen.Add(p)) all.Add(p);
                }
            }
            return all;
        }

        /// <summary>Larga o que está selecionado.</summary>
        public void Drop() { if (Chosen) Select(new Entity[0]); }

        void Changed()
        {
            Armed = false;
            redrawSelection = true;
            SelectionChanged?.Invoke();
        }

        public void RemoveSelected()
        {
            if (!Armed) { Changed(); Armed = true; SelectionChanged?.Invoke(); return; }
            if (ByPieces)
            {
                int gone = game.belts.Clear(Loose);
                Prune();
                Changed();
                game.hud.Toast(gone == 1 ? "1 peça apagada." : $"{gone} peças apagadas.", false);
                return;
            }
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
            game.hud.Toast($"{line.name} guardada: {line.Contents}. Está na Fábrica, em Tapetes.", false);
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

        /// <summary>O tapete fora do chão que está debaixo do rato, ou null. Acerta-se com SeenCell.</summary>
        Vector2Int? high;

        /// <summary>O tapete alto, ou a subida, em que este raio bate primeiro.</summary>
        bool HighCell(Ray ray, out Vector2Int cell)
        {
            cell = default;
            if (grid.Raised == 0 || ray.direction.y > -1e-4f) return false;
            // De cima para baixo: as alturas certas, e a meio delas as subidas.
            for (int half = FactoryGrid.Decks * 2; half > 0; half--)
            {
                float y = game.ViewLevel * Factory.Lift.LevelHeight + BeltPath.Top + half * FactoryGrid.DeckHeight / 2, d = (y - ray.origin.y) / ray.direction.y;
                if (d < 0) continue;
                var p = ray.GetPoint(d);
                cell = FactoryGrid.Up(FactoryGrid.On(game.ViewLevel, new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z))), half / 2);
                if (grid[cell] is Belt b && b.cell == cell && b.climb != 0 == (half % 2 == 1)) return true;
            }
            return false;
        }

        /// <summary>A célula que se vê debaixo do rato: o que lá está em cima, ou o chão se não há nada.</summary>
        bool SeenCell(Vector2 at, out Vector2Int cell)
        {
            high = null;
            if (!AnyCell(at, out cell)) return false;
            // Um tapete alto está à frente do que tem por trás: é ele que se vê.
            if (HighCell(game.rig.cam.ScreenPointToRay(at), out var top))
            {
                high = top;
                cell = FactoryGrid.Ground(top);
                cell.y = FactoryGrid.Z(cell);
                return true;
            }
            if (grid[FactoryGrid.On(game.ViewLevel, cell)] != null) return true;
            var ray = game.rig.cam.ScreenPointToRay(at);
            var p = ray.GetPoint((game.ViewLevel * Factory.Lift.LevelHeight - ray.origin.y) / ray.direction.y);
            cell = new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            return true;
        }

        static RectInt Box(Vector2Int a, Vector2Int b)
        {
            var min = Vector2Int.Min(a, b);
            return new RectInt(min, Vector2Int.Max(a, b) - min + Vector2Int.one);
        }

        /// <summary>Põe em boxed o que este retângulo apanha.</summary>
        void Catch(RectInt r, int level, System.Predicate<Entity> which)
        {
            boxed.Clear();
            foreach (var e in grid.entities)
                if (which(e) && (!(e is Shelf) || game.storeRoom.Open) && e.cells.Exists(c => FactoryGrid.Level(c) == level && r.Contains(new Vector2Int(FactoryGrid.Ground(c).x, FactoryGrid.Z(c))))) boxed.Add(e);
        }

        GameObject boxMark;
        /// <summary>As marcas do retângulo, para os ensaios.</summary>
        internal GameObject BoxMark => boxMark;
        Mesh boxMesh;

        /// <summary>Marca no chão, uma a uma, as células do retângulo. As do que foi apanhado ficam de fora: têm a cor delas.</summary>
        void ShowBoxed(RectInt? show, int level, Color color)
        {
            if (show == null) { if (boxMark) boxMark.SetActive(false); return; }
            if (!boxMark)
            {
                boxMesh = new Mesh { name = "Células escolhidas", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                boxMark = Kit.Show("Células escolhidas", ghostRoot, boxMesh, Mats.Ghost(color));
            }
            boxMark.SetActive(true);
            boxMark.GetComponent<MeshRenderer>().sharedMaterial = Mats.Ghost(color);
            var taken = new HashSet<Vector2Int>();
            foreach (var e in boxed) taken.UnionWith(e.cells);
            var at = new List<Vector3>();
            var up = new List<Vector3>();
            var tri = new List<int>();
            const float half = 0.46f;
            foreach (var flat in show.Value.allPositionsWithin)
            {
                var c = FactoryGrid.On(level, flat);
                if (taken.Contains(c)) continue;
                Vector3 p = FactoryGrid.World(c) + Vector3.up * (grid[c] is Belt ? BeltPath.Top + 0.03f : 0.05f);
                int n = at.Count;
                foreach (var (x, z) in new[] { (-half, -half), (-half, half), (half, half), (half, -half) }) { at.Add(p + new Vector3(x, 0, z)); up.Add(Vector3.up); }
                foreach (int i in new[] { 0, 1, 2, 0, 2, 3 }) tri.Add(n + i);
            }
            boxMesh.Clear();
            boxMesh.SetVertices(at);
            boxMesh.SetNormals(up);
            boxMesh.SetTriangles(tri, 0);
        }

        // ---------- Apagar ----------

        bool wiping;
        Tube wipeTube;

        /// <summary>Um clique apaga uma coisa, arrastar apaga o que estiver no retângulo. Só ao largar o botão.</summary>
        void TickDelete(Mouse mouse, bool pointerFree)
        {
            var at = mouse.position.ReadValue();
            int level = game.ViewLevel;
            bool over = SeenCell(at, out var cell), busy = wiping || wipeTube != null;
            // Um tubo passa por cima de tudo: se o rato está nele, é ele que se apaga.
            var tube = !wiping && (pointerFree || busy) ? TubeUnder(mouse) : null;
            if (mouse.leftButton.wasPressedThisFrame && pointerFree && over)
            {
                (heldAt, boxFrom, boxTo) = (at, cell, new Vector2Int(int.MinValue, 0));
                wipeTube = tube;
                wiping = tube == null;
            }
            // Quem carregou num tubo e arrastou quer o retângulo.
            else if (wipeTube != null && over && (at - heldAt).magnitude > Screen.height * 0.012f) (wipeTube, wiping, tube) = (null, true, null);
            var cut = wipeTube ?? tube;
            if (cut != null)
            {
                boxed.Clear();
                ShowBoxed(null, level, wipeColor);
                var run = Picked(cut);
                ShowCut(run, cut);
                if (wipeTube == null || mouse.leftButton.isPressed) return;
                wipeTube = null;
                CutTubes(run);
                return;
            }
            ShowTubeGhost(null, bad, null);
            RectInt? r = wiping ? Box(boxFrom, over ? cell : boxTo.x == int.MinValue ? boxFrom : boxTo) : over && pointerFree ? new RectInt(cell, Vector2Int.one) : (RectInt?)null;
            if (over) boxTo = cell;
            tiles.Clear();
            boxed.Clear();
            if (r != null)
            {
                // Uma célula só: apaga-se o que se está a ver, e não o que passa por cima ou por baixo.
                if (r.Value.size == Vector2Int.one && over) { if (grid[high ?? FactoryGrid.On(level, cell)] is Entity e && e.Removable && (!(e is Shelf) || game.storeRoom.Open)) boxed.Add(e); }
                else Catch(r.Value, level, e => e.Removable);
            }
            var all = BeltLanes.Whole(boxed);
            foreach (var e in all) foreach (var c in e.cells) if (FactoryGrid.Level(c) == level) tiles.Add((c, bad, -1));
            ShowTiles();
            if (all.Count > 0) HoverText = $"Apagar {(all.Count == 1 ? game.hud.NameOf(all[0]) : all.Count + " objetos")}: recebes {Ui.Euro(all.Sum(e => e.Refund))}";
            if (!wiping || boxFrom == boxTo) ShowBoxed(null, level, wipeColor);
            else if (r != wiped || !boxMark || !boxMark.activeSelf) ShowBoxed(r, level, wipeColor);
            wiped = r;
            if (!wiping || mouse.leftButton.isPressed) return;
            wiping = false;
            ShowBoxed(null, level, wipeColor);
            if (all.Count > 0) game.RemoveThings(all);
            boxed.Clear();
            tiles.Clear();
            ShowTiles();
        }

        RectInt? wiped;

        /// <summary>Um clique abre o cartão; arrastar seleciona. Com Shift junta-se ao que já estava.</summary>
        void TickSelect(Mouse mouse, bool pointerFree)
        {
            var at = mouse.position.ReadValue();
            int level = game.ViewLevel;
            bool over = SeenCell(at, out var cell);
            var sign = mouse.leftButton.wasPressedThisFrame && pointerFree ? SignAt(at, MouseCell(out var behind) ? grid[behind] : null) : null;
            var tap = mouse.leftButton.wasPressedThisFrame && pointerFree ? ValveUnder(at) : null;
            if (mouse.leftButton.wasPressedThisFrame && pointerFree && (over || sign != null || tap != null))
            {
                heldValve = tap;
                heldSign = sign;
                (held, boxing, heldAt, boxFrom) = (true, false, at, cell);
                heldTruck = sign != null ? null : TruckAt(at);
                (heldOval, heldExit) = sign == null ? OvalAt(at) : default;
                heldOn = heldTruck == null && sign == null && MouseCell(out var c) && (Pickable(grid[c]) || grid[c] is Delivery) ? grid[c] : null;
                if (heldExit != null && heldTruck == null) heldOn = heldOval;
                // Uma peça a chegar a um separador, ou ele próprio: arrastar até uma saída escolhe o que lá vai. Com Shift, seleciona como sempre.
                heldSort = tap == null && sign == null && heldTruck == null && heldExit == null && !(Keyboard.current != null && Keyboard.current.shiftKey.isPressed) && game.hud.GrabSort(at, heldOn as Sorter);
            }
            if (!held)
            {
                if (pointerFree && HoverText == "") HoverText = game.hud.SortHint(at, Hovered);
                return;
            }
            bool more = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            if (heldSort && (game.hud.Sorts || (at - heldAt).magnitude > Screen.height * 0.012f))
            {
                if (game.hud.PullSort(at)) { if (mouse.leftButton.isPressed) return; game.hud.LetSort(at); }
                // Esc a meio: nada muda, e o resto do gesto também não faz nada.
                else if (mouse.leftButton.isPressed) return;
                held = heldSort = false;
                return;
            }
            if (!boxing && (at - heldAt).magnitude > Screen.height * 0.012f)
            {
                boxing = true;
                boxTo = new Vector2Int(int.MinValue, 0);
                game.hud.ShowCard(null);
            }
            if (boxing && over && cell != boxTo)
            {
                boxTo = cell;
                var r = Box(boxFrom, boxTo);
                Catch(r, level, Pickable);
                ShowBoxed(r, level, boxColor);
                redrawSelection = true;
            }
            if (mouse.leftButton.isPressed) return;
            bool dragged = boxing;
            held = boxing = false;
            ShowBoxed(null, level, boxColor);
            redrawSelection = true;
            if (dragged)
            {
                var all = more ? new List<Entity>(ByPieces ? area : Selected) : new List<Entity>();
                foreach (var e in boxed) if (!all.Contains(e)) all.Add(e);
                boxed.Clear();
                if (all.Count == 1 && !more) { Drop(); if (all[0] is Belt b1) game.hud.PickBelt(b1); else game.hud.ShowCard(all[0]); } else Select(all, true);
                return;
            }
            if (heldValve != null && game.tubes.Holds(heldValve) && !more) { Drop(); game.hud.ShowValve(heldValve); return; }
            var one = heldOn != null && !heldOn.removed ? heldOn : null;
            if (more && one != null && Pickable(one))
            {
                var all = new List<Entity>(ByPieces ? area : Selected);
                if (!all.Contains(one)) all.Add(one);
                else foreach (var e in BeltLanes.Whole(new[] { one })) all.Remove(e);
                Select(all, true);
            }
            // Um clique numa coisa de um grupo escolhe-o todo. Com ele já escolhido, escolhe só essa.
            else if (one != null && game.groups.Of(one) is BeltGroup g && one is not Belt && SelectedGroup != g && game.hud.Shown != one) SelectGroup(g);
            else if (one is Belt b2 && SelectedGroup is BeltGroup now && game.groups.Of(b2) == now) game.hud.PickOne(b2);
            else if (one is Belt b) game.hud.PickBelt(b);
            else
            {
                Drop();
                if (heldSign != null && game.zones.marks.Contains(heldSign)) game.hud.ShowSign(heldSign);
                else if (heldTruck != null && game.warehouse.trucks.Contains(heldTruck)) game.hud.ShowTruck(heldTruck);
                else if (one is Oval ring && ring == heldOval && heldExit != null) game.hud.ShowExit(ring, heldExit);
                else if (one != null) game.hud.ShowCard(one);
                else game.hud.ShowZone(MouseCell(out var floor) ? game.zones.all.Find(z => z.Has(floor)) : null);
            }
        }

        MarkData heldSign;
        bool heldSort;
        Oval heldOval;
        Oval.Exit heldExit;

        /// <summary>A saída de um tapete oval debaixo do rato: a placa dela vê-se por cima do que estiver atrás.</summary>
        (Oval, Oval.Exit) OvalAt(Vector2 at)
        {
            if (game.ViewLevel != 0) return default;
            var ray = game.rig.cam.ScreenPointToRay(at);
            var thing = MouseCell(out var c) ? grid[c] : null;
            float near = float.MaxValue;
            (Oval, Oval.Exit) best = default;
            foreach (var e in grid.entities)
                if (e is Oval o && o.ExitAt(ray, out float far, thing != o) is Oval.Exit x && far < near) (near, best) = (far, (o, x));
            return best;
        }
        /// <summary>A saída por cima da qual está o rato.</summary>
        public (Oval oval, Oval.Exit exit) HoveredExit { get; private set; }

        /// <summary>A placa de pé debaixo do rato, se não houver nada à frente dela.</summary>
        MarkData SignAt(Vector2 at, Entity thing)
        {
            if (game.zones.marks.Count == 0) return null;
            var ray = game.rig.cam.ScreenPointToRay(at);
            var sign = game.zones.PostAt(ray, game.ViewLevel, out float far);
            if (sign == null || thing == null || thing.removed) return sign;
            var (low, high) = Hud.BoxOf(thing);
            return new Bounds((low + high) / 2, high - low).IntersectRay(ray, out float d) && d < far ? null : sign;
        }

        /// <summary>A empilhadora debaixo do rato, a mais perto da câmara.</summary>
        Forklift TruckAt(Vector2 at)
        {
            if (game.ViewLevel != 0) return null;
            var ray = game.rig.cam.ScreenPointToRay(at);
            Forklift best = null;
            float near = float.MaxValue;
            foreach (var f in game.warehouse.trucks)
            {
                if (f.Hidden) continue;
                var b = f.Body;
                // No referencial da empilhadora, a caixa fica direita.
                var turn = Quaternion.Inverse(Quaternion.LookRotation(new Vector3(b.u.x, 0, b.u.y)));
                var box = new Bounds(Vector3.up * (b.y0 + b.y1) / 2, new Vector3(b.h.x * 2, b.y1 - b.y0, b.h.y * 2));
                var mine = new Ray(turn * (ray.origin - new Vector3(b.c.x, 0, b.c.y)), turn * ray.direction);
                if (box.IntersectRay(mine, out float far) && far < near) (near, best) = (far, f);
            }
            return best;
        }

        /// <summary>Pinta de azul o que está selecionado, e o que o retângulo está a apanhar.</summary>
        void ShowSelected()
        {
            if (Selected.RemoveAll(e => e.removed) > 0) Changed();
            if (!redrawSelection) return;
            redrawSelection = false;
            tiles.Clear();
            var done = new HashSet<Entity>();
            // Só tapetes: chega o contorno amarelo.
            foreach (var l in Selected.TrueForAll(e => e is Belt) ? new[] { boxed } : new[] { Selected, boxed })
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

        /// <summary>Escolhe um andar de cima inteiro para o tirar. Só sai ao confirmar, e só se estiver vazio.</summary>
        public void StartDrop(int level)
        {
            if (level < 1 || level >= FactoryGrid.Levels) return;
            StartSpace(level, true);
            Zone = FactoryGrid.Bounds(level);
            ShowSpace(Zone);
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
            game.hud.Toast($"{line.name} guardada: {line.Contents}. Está na Fábrica, em Tapetes.", false);
        }

        public void Turn() { if (Mode == BuildMode.Gauge || Mode == BuildMode.Sense && Factory.Sense.OnBelt(SenseInHand)) gaugeFlip = !gaugeFlip; else if (Mode == BuildMode.Mark) markRot = markRot + 1 & 3; else Rotation = (Rotation + 1) & 3; }

        /// <summary>Pega numa coisa para a mudar de sítio. Nada muda até se clicar no sítio novo.</summary>
        /// <param name="once">Depois de a pousar, larga a ferramenta.</param>
        public void StartMove(Entity e, bool once)
        {
            if (e is Machine m) Rotation = m.rot;
            else if (e is Shelf s) Rotation = s.rot;
            else if (e is LiftStation l) Rotation = l.rot;
            else if (e is Delivery d) Rotation = d.rot;
            else if (e is Dock n) Rotation = n.rot;
            else if (e is Pump p) Rotation = p.rot;
            else if (e is Bin b) Rotation = b.rot;
            else if (e is Turner t) Rotation = t.rot;
            else if (e is Inspector v) Rotation = v.rot;
            else if (e is Feeder source) Rotation = source.rot;
            else if (e is SenseBox box) Rotation = box.rot;
            else if (e is GlassPlant g) Rotation = g.rot;
            else if (e is Gear gear) Rotation = gear.rot;
            else if (e is Checker k) Rotation = k.rot;
            else if (e is Sorter sort) Rotation = sort.rot;
            else if (e is Oval oval) Rotation = oval.rot;
            else if (e is BufferRack rack) Rotation = rack.rot;
            else if (e is Vat q) Rotation = q.rot;
            else if (e is Crossover x) Rotation = x.rot;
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
            if (m != BuildMode.Belt) Deck = 0;
            climbs.Clear();
            slope = null;
            (held, boxing, heldOn) = (false, false, null);
            (wiping, wipeTube) = (false, null);
            boxed.Clear();
            ShowBoxed(null, 0, boxColor);
            Selected.Clear();
            Loose.Clear();
            Stock.Clear();
            Choice = null;
            Armed = false;
            FeedCopy = false;
            Placing = m == BuildMode.Machine ? bp : null;
            Moving = m == BuildMode.Move ? moving : null;
            var body = Placing ?? (Moving as Machine)?.bp;
            Aside = Moving is Machine { aside: true };
            dragging = false;
            path.Clear();
            ShowPath();
            Zone = null;
            if (zoneMark) zoneMark.SetActive(false);
            ShowMark(null);
            ShowSpace(null);
            ShowSpaceGrid(m == BuildMode.Space);
            game.rig.beyond = m == BuildMode.Space ? 40 : 0;
            ghostCell?.Destroy();
            ghostCell = null;
            ghostMelt?.Destroy();
            ghostMelt = null;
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
            if (tableGhost) tableGhost.SetActive(false);
            if (m == BuildMode.Load || Moving is Dock { open: true })
            {
                if (!tableGhost)
                {
                    tableGhost = new GameObject("Área de carga a colocar");
                    tableGhost.transform.SetParent(ghostRoot, false);
                    RealOval.Load(tableGhost.transform);
                }
                tableGhost.SetActive(false);
            }
            if (m == BuildMode.Dock || Moving is Dock { open: false }) EntryGhost();
            if (dockGhost) dockGhost.SetActive(false);
            if (pumpGhost) Kit.DestroyTree(pumpGhost);
            pumpGhost = null;
            if (m == BuildMode.Pump || Moving is Pump)
            {
                pumpGhost = new GameObject("Bomba a colocar");
                pumpGhost.transform.SetParent(ghostRoot, false);
                foreach (var r in RealTube.Pump(pumpGhost.transform)) r.sharedMaterial = RealInk.Ready(Moving is Pump had ? had.Ink : PumpInk);
                pumpGhost.SetActive(false);
            }
            if (binGhost) Kit.DestroyTree(binGhost);
            binGhost = null;
            if (m == BuildMode.Turner || Moving is Turner)
            {
                binGhost = new GameObject("Mesa a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                RealTurner.Make(binGhost.transform, Moving is Turner had2 ? had2.Turns : TurnBy);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Inspector || Moving is Inspector)
            {
                binGhost = new GameObject("Inspeção a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                RealInspector.Make(binGhost.transform).stop.SetActive(false);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Feeder || Moving is Feeder)
            {
                binGhost = new GameObject("Fonte a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                RealFeeder.Make(binGhost.transform);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Sense || Moving is SenseBox)
            {
                gaugeFlip = false;
                binGhost = new GameObject("Automatização a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                SenseBody.Look(Moving is SenseBox had8 ? had8.sense.kind : SenseInHand, binGhost.transform);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Checker || Moving is Checker)
            {
                binGhost = new GameObject("Controlo a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                Checker.Look(binGhost.transform);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Sorter || Moving is Sorter)
            {
                binGhost = new GameObject("Separador a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                Sorter.Look(binGhost.transform);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Gauge)
            {
                gaugeFlip = false;
                binGhost = new GameObject("Ecrã a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                RealGauge.Make(binGhost.transform);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Oval || Moving is Oval)
            {
                binGhost = new GameObject("Tapete oval a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                Oval.Look(binGhost.transform, ghostLong = Moving is Oval had7 ? had7.length : OvalLong);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Rack || Moving is BufferRack)
            {
                binGhost = new GameObject("Pulmão a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                BufferRack.Look(Moving is BufferRack had6 ? had6.size : RackInHand, binGhost.transform);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Gear || Moving is Gear)
            {
                binGhost = new GameObject("Fim da linha a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                Factory.Gear.Look(Moving is Gear had9 ? had9.kind : GearInHand, binGhost.transform);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Plant || Moving is GlassPlant)
            {
                binGhost = new GameObject("Máquina de vidro a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                GlassPlant.Look(Moving is GlassPlant had3 ? had3.kind : PlantInHand, binGhost.transform);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Cross || Moving is Crossover)
            {
                binGhost = new GameObject("Cruzamento a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                ghostDecks = (Moving as Crossover)?.decks ?? HopDecks;
                Crossover.Look(Moving is Crossover had5 ? had5.kind : CrossInHand, binGhost.transform, ghostDecks);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Vat || Moving is Vat)
            {
                binGhost = new GameObject("Tinta a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                Factory.Vat.Look(Moving is Vat had4 ? had4.kind : VatInHand, binGhost.transform);
                binGhost.SetActive(false);
            }
            if (m == BuildMode.Bin || Moving is Bin)
            {
                binGhost = new GameObject("Lixo a colocar");
                binGhost.transform.SetParent(ghostRoot, false);
                RealBin.Make(binGhost.transform);
                binGhost.SetActive(false);
            }
            valveGhost?.Destroy();
            (valveGhost, valveSeen) = (null, default);
            if (m != BuildMode.Tube) TubeMoving = null;
            tubeKey = null;
            ShowTubeGhost(null, good, null);
            if (m == BuildMode.Put)
            {
                lineGhost = new GameObject("Linha a colocar");
                lineGhost.transform.SetParent(ghostRoot, false);
                foreach (var d in Line.machines) MachineModel.Body(game.library.Find(Line.designs[d.design].id) ?? Line.designs[d.design], lineGhost.transform);
                // Depois das máquinas, pela mesma ordem em que TickPut as arruma.
                Transform Extra() { var t = new GameObject("Máquina pequena").transform; t.SetParent(lineGhost.transform, false); return t; }
                foreach (var _ in Line.bins) RealBin.Make(Extra());
                foreach (var t in Line.turners) RealTurner.Make(Extra(), Mathf.Clamp(t.turns, 1, 3));
                foreach (var v in Line.inspectors) { var (go, stop) = RealInspector.Make(Extra()); (v.stopping ? go : stop).SetActive(false); }
                foreach (var _ in Line.feeders) RealFeeder.Make(Extra());
                foreach (var p in Line.plants) GlassPlant.Look((PlantKind)p.kind, Extra());
                foreach (var p in Line.gears) Factory.Gear.Look((GearKind)p.kind, Extra());
                foreach (var x in Line.crosses) Crossover.Look((CrossKind)x.kind, Extra(), Mathf.Clamp(x.decks, 1, FactoryGrid.Decks));
                foreach (var _ in Line.checkers) Checker.Look(Extra());
                foreach (var _ in Line.sorters) Sorter.Look(Extra());
                foreach (var r in Line.racks) BufferRack.Look(new RackSize(r.length, r.width, r.height), Extra());
                foreach (var p in Line.pumps) foreach (var r in RealTube.Pump(Extra())) r.sharedMaterial = RealInk.Ready(p.ink);
                foreach (var v in Line.vats) Factory.Vat.Look((VatKind)v.kind, Extra());
                foreach (var s in Line.shelves) Shelf.Frame(Extra(), Warehouse.Kind((RawForm)s.form, (Substance)s.substance));
                foreach (var e in Line.entries)
                {
                    // O modelo da entrada demora a fazer: faz-se um, e os outros são cópias dele.
                    if (e.open) RealOval.Load(Extra()); else Object.Instantiate(EntryGhost(), lineGhost.transform, false).SetActive(true);
                }
                foreach (var o in Line.ovals) Oval.Look(Extra(), o.length);
                foreach (var s in Line.senses) SenseBody.Look((SenseKind)s.kind, Extra());
                lineGhost.SetActive(false);
            }
            if (body != null) GhostOf(body);
            ModeChanged?.Invoke();
        }

        GameObject EntryGhost()
        {
            if (!dockGhost)
            {
                new RealEntry((dockGhost = new GameObject("Entrada a colocar")).transform).t.parent.SetParent(ghostRoot, false);
                dockGhost.SetActive(false);
            }
            return dockGhost;
        }

        /// <summary>A máquina que se tem na mão fica ao lado do tapete, e não nele.</summary>
        public bool Aside { get; private set; }
        public bool AsideFits => Machine.CanAside(Placing ?? (Mode == BuildMode.Move ? (Moving as Machine)?.bp : null));
        public void SetAside(bool on)
        {
            if (!AsideFits || Aside == on) return;
            Aside = on;
            if (machineGhost) Kit.DestroyTree(machineGhost);
            GhostOf(Placing ?? ((Machine)Moving).bp);
        }

        void GhostOf(MachineBlueprint body)
        {
            {
                machineGhost = MachineModel.Body(body, ghostRoot);
                RobotArm.For(body, machineGhost.transform);
                bool wide = body.IsGlass, pass = body.IsThrough, melt = body.IsPlastic, winds = body.Winds;
                if (winds) new WireStand(machineGhost.transform).Fill(0);
                if (melt) ghostMelt = new PlasticCell(body, machineGhost.transform, null);
                if (wide) ghostCell = new GlassCell(body, machineGhost.transform, null);
                footprint = Kit.Show("Base", machineGhost.transform, melt ? new Kit().Box(new Vector3(0, 0.02f, 0), new Vector3(3, 0.04f, 1), Pal.Cream).Box(new Vector3(1, 0.02f, -1), new Vector3(1, 0.04f, 1), Pal.Cream).ToMesh("Base", out _) : new Kit().Box(new Vector3(wide || pass || winds ? 0 : -0.5f, 0.02f, body.IsBooth ? 0.5f : pass ? -0.5f : 0), wide ? new Vector3(3, 0.04f, 3) : pass ? new Vector3(1, 0.04f, 2) : new Vector3(winds ? 3 : 2, 0.04f, body.IsBooth ? 2 : 1), Pal.Cream).ToMesh("Base", out _), Mats.Ghost(good)).GetComponent<MeshRenderer>();
                // Setas nas células vizinhas: onde o tapete chega e de onde sai.
                // No forno de plástico é por trás do depósito que a empilhadora chega.
                var arrows = new Kit().Arrow(melt ? new Vector3(1, 0.06f, -2) : new Vector3(0, BeltPath.Top + 0.06f, wide || pass ? -2 : -1), 0, 0.6f, Outlet.In).Arrow(new Vector3(wide ? 1 : 0, BeltPath.Top + 0.06f, wide || body.IsBooth ? 2 : 1), 0, 0.6f, Outlet.One);
                if (winds) arrows.Arrow(new Vector3(1, 0.06f, -1), 0, 0.6f, Outlet.In);
                if (wide && body.UsesSecondOutlet) arrows.Arrow(new Vector3(0, BeltPath.Top + 0.06f, 2), 0, 0.6f, Outlet.Two);
                else if (body.UsesSecondOutlet) arrows.Arrow(new Vector3(1, BeltPath.Top + 0.06f, 0), 90, 0.6f, Outlet.Two);
                if (body.IsAssembler) arrows.Arrow(new Vector3(-1, BeltPath.Top + 0.06f, -1), 0, 0.6f, Outlet.In).Arrow(new Vector3(-2, BeltPath.Top + 0.06f, 0), 90, 0.6f, Outlet.In);
                arrows.Build("Setas", machineGhost.transform);
                // Ao lado, os dois tapetes passam a direito: um atrás, de onde tira, e um à frente, onde põe.
                if (Aside)
                    foreach (int z in new[] { -1, 1 })
                        Kit.Show("Tapete", machineGhost.transform, new Kit().Box(new Vector3(-0.5f, BeltPath.Top, z), new Vector3(3, 0.03f, 0.62f), Pal.Cream).ToMesh("Tapete", out _), Mats.Ghost(new Color(1, 1, 1, 0.3f)));
                machineGhost.SetActive(false);
            }
        }

        public bool MouseCell(out Vector2Int cell)
        {
            cell = default;
            if (Mouse.current == null) return false;
            var ray = game.rig.cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (Mode == BuildMode.Select && game.storeRoom.Hides(ray)) return false;
            int level = game.ViewLevel;
            bool belts = Mode == BuildMode.Belt;
            if ((belts && !dragging || Mode == BuildMode.Select || Mode == BuildMode.Delete || (Mode == BuildMode.Move && Moving == null) || Hopping) && HighCell(ray, out cell)) return true;
            // Ao tocar em E ou Q o tapete não foge do rato: até o largar, conta o sítio onde se começou. Só um tapete já feito, à mesma altura, o puxa.
            if (belts && dragging && Deck > 0 && HighCell(ray, out var near) && FactoryGrid.Deck(near) == Deck && grid[near] is Belt { climb: 0 }) { cell = near; return true; }
            int plane = !belts ? 0 : dragging ? FactoryGrid.Deck(stem[0].cell) : Deck;
            float y = level * Factory.Lift.LevelHeight + (plane > 0 ? plane * FactoryGrid.DeckHeight + BeltPath.Top : 0) + (Mode == BuildMode.Select || Mode == BuildMode.Delete || (Mode == BuildMode.Move && Moving == null) ? BeltPath.Top : 0);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float d = (y - ray.origin.y) / ray.direction.y;
            if (d < 0) return false;
            Vector3 p = ray.GetPoint(d);
            var flat = new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            cell = FactoryGrid.Up(FactoryGrid.On(level, flat), belts ? Deck : 0);
            if (Mode == BuildMode.Route) return level == 0 && game.warehouse.Floor(flat);
            // Uma cópia com estantes vai de um lado ao outro, e fica vermelha onde não cabe.
            if (Mode == BuildMode.Put && level == 0 && Line.shelves.Count > 0)
            {
                var (hall, shed) = (FactoryGrid.Bounds(0), FactoryGrid.StoreBounds);
                hall.SetMinMax(Vector2Int.Min(hall.min, shed.min), Vector2Int.Max(hall.max, shed.max));
                return hall.Contains(flat);
            }
            // As estantes ficam fora da zona de construção, no rés do chão.
            if (level == 0 && (Mode == BuildMode.Select || Mode == BuildMode.Delete || Mode == BuildMode.Shelf || (Mode == BuildMode.Move && (Moving == null || Moving is Shelf))) && FactoryGrid.InStore(flat)) return game.storeRoom.Open;
            return FactoryGrid.Inside(cell);
        }

        Vector2 rightAt;
        bool rightMoved;

        public void Tick(bool pointerFree, bool keysFree)
        {
            HoverText = "";
            Replaces = 0;
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (kb != null && keysFree)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    // Primeiro larga o que se está a fazer; sem nada na mão, fecha o que estiver aberto ou abre o menu.
                    if (game.hud.StopSort()) { }
                    else if (ZoneReady) DropZone();
                    else if (Chosen) Drop();
                    else if (Mode != BuildMode.Select) game.hud.LetGo(); else game.hud.Back();
                }
                if (kb.enterKey.wasPressedThisFrame && ZoneReady) ConfirmZone();
                // Com Ctrl, o V não começa a andar a pé e o X não apaga.
                if (kb.ctrlKey.isPressed)
                {
                    if (kb.cKey.wasPressedThisFrame && Mode == BuildMode.Select) CopyToClip();
                    if (kb.vKey.wasPressedThisFrame) Paste();
                }
                else
                {
                    if (kb.rKey.wasPressedThisFrame) Turn();
                    if (Mode == BuildMode.Belt && kb.eKey.wasPressedThisFrame) Raise(1);
                    if (Mode == BuildMode.Cross && Hopping && kb.eKey.wasPressedThisFrame) RaiseHop(HopNow + 1);
                    if (Mode == BuildMode.Belt && kb.qKey.wasPressedThisFrame) Raise(-1);
                    if (Mode == BuildMode.Cross && Hopping && kb.qKey.wasPressedThisFrame) RaiseHop(HopNow - 1);
                    if (AsideFits && kb.eKey.wasPressedThisFrame) SetAside(!Aside);
                    if (Mode == BuildMode.Oval && kb.eKey.wasPressedThisFrame) OvalLong++;
                    if (Mode == BuildMode.Oval && kb.qKey.wasPressedThisFrame) OvalLong--;
                    if (kb.pageUpKey.wasPressedThisFrame) game.ShowLevel(game.ViewLevel + 1);
                    if (kb.pageDownKey.wasPressedThisFrame) game.ShowLevel(game.ViewLevel - 1);
                    if (kb.digit1Key.wasPressedThisFrame) game.hud.Press(1);
                    if (kb.digit2Key.wasPressedThisFrame) game.hud.Press(2);
                    if (kb.digit3Key.wasPressedThisFrame) game.hud.Press(3);
                    if (kb.digit4Key.wasPressedThisFrame) game.hud.Press(4);
                    if (kb.digit5Key.wasPressedThisFrame) game.hud.Press(5);
                    if (kb.digit6Key.wasPressedThisFrame) game.hud.Press(6);
                    if (kb.digit7Key.wasPressedThisFrame) game.hud.Press(7);
                    if (kb.mKey.wasPressedThisFrame) game.hud.Hold(BuildMode.Move);
                    if (kb.fKey.wasPressedThisFrame) game.hud.ToggleFactory();
                    if (kb.vKey.wasPressedThisFrame) { game.StartWalking(); return; }
                    if (kb.pKey.wasPressedThisFrame) game.hud.ToggleOrders();
                    if (kb.xKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) { if (Chosen) RemoveSelected(); else if (!game.hud.RemoveShown()) game.hud.Hold(BuildMode.Delete); }
                }
            }
            Hovered = null;
            HoveredSign = null;
            HoveredExit = default;
            if (mouse == null) return;
            // Um clique com o botão direito, sem rodar a câmara, larga o que se tem na mão ou o que está escolhido.
            if (mouse.rightButton.wasPressedThisFrame) (rightAt, rightMoved) = (mouse.position.ReadValue(), !pointerFree);
            if (mouse.rightButton.isPressed && (mouse.position.ReadValue() - rightAt).magnitude > Screen.height * 0.008f) rightMoved = true;
            if (mouse.rightButton.wasReleasedThisFrame && !rightMoved)
            {
                if (Chosen) Drop();
                else if (Mode != BuildMode.Select) SetMode(BuildMode.Select);
                else game.hud.ShowCard(null);
            }
            if (Mode == BuildMode.Floor) { TickFloor(mouse, pointerFree); return; }
            if (Mode == BuildMode.Space) { TickSpace(mouse, pointerFree); return; }
            if (Mode == BuildMode.Mark) { TickMark(mouse, pointerFree); return; }
            if (Mode == BuildMode.Power || Mode == BuildMode.Store) { TickPower(mouse, pointerFree); return; }
            bool on = MouseCell(out var cell) && (pointerFree || dragging);
            bool press = mouse.leftButton.wasPressedThisFrame && pointerFree && on;
            if (on && InPlace(cell) is IEnumerable<Vector2Int> place) Replaces = game.Under(place).Count;
            switch (Mode)
            {
                case BuildMode.Belt: TickBelt(mouse, on, press, cell); break;
                case BuildMode.Route: TickRoute(mouse, on, press, cell); break;
                case BuildMode.Tube: TickTube(mouse, on, press, cell, pointerFree); break;
                case BuildMode.Pump: TickPump(on, press, cell); break;
                case BuildMode.Bin: TickBin(on, press, cell); break;
                case BuildMode.Turner: TickTurner(on, press, cell); break;
                case BuildMode.Inspector: TickInspector(on, press, cell); break;
                case BuildMode.Feeder: TickFeeder(on, press, cell); break;
                case BuildMode.Plant: TickPlant(on, press, cell); break;
                case BuildMode.Gear: TickGear(on, press, cell); break;
                case BuildMode.Checker: TickChecker(on, press, cell); break;
                case BuildMode.Sorter: TickSorter(on, press, cell); break;
                case BuildMode.Oval: TickOval(on, press, cell); break;
                case BuildMode.Load: TickDock(on, press, cell); break;
                case BuildMode.Gauge: TickGauge(on, press, cell); break;
                case BuildMode.Sense: TickSense(on, press, cell); break;
                case BuildMode.Rack: TickRack(on, press, cell); break;
                case BuildMode.Vat: TickVat(on, press, cell); break;
                case BuildMode.Cross: TickCross(on, press, cell); break;
                case BuildMode.Machine: TickMachine(on, press, cell); break;
                case BuildMode.Lift: TickLift(on, press, cell); break;
                case BuildMode.Shelf: TickShelf(on, press, cell); break;
                case BuildMode.Dock: TickDock(on, press, cell); break;
                case BuildMode.Move: TickMove(on, press, cell); break;
                case BuildMode.Put: TickPut(on, press, cell); break;
                case BuildMode.Delete: TickDelete(mouse, pointerFree); break;
                default:
                    ShowSelected();
                    if (!held && pointerFree && Touched(mouse.position.ReadValue(), out var entry) is var touch && touch != RealEntry.Touch.None)
                    {
                        bool stop = touch == RealEntry.Touch.Stop;
                        HoverText = $"{game.warehouse.NameOf(entry)}: " + (!stop ? "escolher o que recebe" : entry.Stopped ? "voltar a andar" : "parar");
                        // O menu só abre ao largar: se abrisse logo, o mesmo clique carregava no que aparecesse debaixo do rato.
                        if (mouse.leftButton.wasPressedThisFrame)
                        {
                            if (stop) game.HaltEntry(entry, !entry.Stopped);
                            touched = stop ? null : entry;
                        }
                        else if (mouse.leftButton.wasReleasedThisFrame && touched != null)
                        {
                            if (touched == entry && !stop) game.hud.ShowCard(entry);
                            touched = null;
                        }
                        break;
                    }
                    if (!on && pointerFree && game.storeRoom.Hides(game.rig.cam.ScreenPointToRay(mouse.position.ReadValue()))) HoverText = "Armazém fechado. Em Armazém, em baixo, carrega em \"Ver por dentro\".";
                    else if (!held && pointerFree && ValveUnder(mouse.position.ReadValue()) is Tube tap) HoverText = "Válvula: " + game.hud.StateOf(tap);
                    else if (!held && pointerFree && TubeUnder(mouse) is Tube over) HoverText = $"Tubo de {Tubes.NameOf(over.kind)}: {(over.ink >= 0 ? Paints.Name(over.ink).ToLower() : "vazio")}, {game.tubes.Net(over).Count} células";
                    else if (SignAt(mouse.position.ReadValue(), pointerFree && on ? grid[cell] : null) is MarkData sign && pointerFree) HoveredSign = sign;
                    else if (pointerFree && OvalAt(mouse.position.ReadValue()) is (Oval ring, Oval.Exit way)) (Hovered, HoveredExit) = (ring, (ring, way));
                    else if (on) Hovered = grid[cell];
                    TickSelect(mouse, pointerFree);
                    if (game.hud.Sorting) (Hovered, HoveredSign, HoveredExit, HoverText) = (null, null, default, "");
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
                if (Mode == BuildMode.Put) return Line.copy ? Line.Value : 0;
                if (Mode == BuildMode.Dock) return Factory.Dock.Price;
                if (Mode == BuildMode.Pump) return Balance.PumpPrice;
                if (Mode == BuildMode.Bin) return Balance.BinPrice;
                if (Mode == BuildMode.Turner) return Balance.TurnerPrice;
                if (Mode == BuildMode.Inspector) return Balance.InspectorPrice;
                if (Mode == BuildMode.Checker) return game.CheckerPrice;
                if (Mode == BuildMode.Sorter) return Balance.SorterPrice;
                if (Mode == BuildMode.Oval) return Oval.Price(OvalLong);
                if (Mode == BuildMode.Load) return Balance.OvalTable;
                if (Mode == BuildMode.Gauge) return GaugeOff ? 0 : Balance.GaugePrice;
                if (Mode == BuildMode.Sense) return Factory.Sense.Price(SenseInHand);
                if (Mode == BuildMode.Rack) return BufferRack.Price(RackInHand);
                if (Mode == BuildMode.Plant) return GlassPlant.Price(PlantInHand);
                if (Mode == BuildMode.Gear) return Factory.Gear.Price(GearInHand);
                if (Mode == BuildMode.Tube && Tubing == TubeTool.Válvula) return Balance.ValvePrice;
                if (Mode == BuildMode.Cross) return Crossover.Price(CrossInHand, HopNow);
                if (Mode == BuildMode.Vat) return Factory.Vat.Price(VatInHand);
                if (Mode == BuildMode.Tube) return Tubing == TubeTool.Apagar || path.Count < 2 ? 0 : Mathf.Max(0, game.TubeCost(path, TubeKind, TubeMoving));
                if (Mode == BuildMode.Lift) return liftPrice;
                if (Mode == BuildMode.Mark) return Marking == MarkTool.Zona ? Zone != null ? Balance.ZonePrice : 0 : mark?.Price ?? 0;
                if (Mode != BuildMode.Belt) return 0;
                int sum = 0;
                int Cost(Vector2Int c) => climbs.TryGetValue(c, out int climb) ? Balance.BeltPrice(Belt.Climbing(Kind)) + Balance.BeltHeight(FactoryGrid.Deck(c), climb) : Balance.BeltPrice(Kind) + Balance.BeltHeight(FactoryGrid.Deck(c), 0);
                // A célula da faixa principal ao lado desta, se for de uma subida.
                Vector2Int Beside(Vector2Int c)
                {
                    foreach (var (at, code) in climbs)
                        for (int i = 1; i < BeltWide; i++)
                            if (c == at + Dir.Cell(new Climb(code).dir + 1) * i || c == at - Dir.Cell(new Climb(code).dir + 1) * i) return at;
                    return c;
                }
                foreach (var c in path) if (grid.Free(c)) sum += Cost(c);
                // As outras faixas custam o mesmo que a primeira, à altura delas.
                if (path.Count > 1 && BeltWide > 1) foreach (var c in BeltLanes.Cells(path, BeltWide, BeltSide)) if (grid.Free(c) && !path.Contains(c)) sum += Cost(Beside(c));
                return sum;
            }
        }

        void TickBelt(Mouse mouse, bool on, bool press, Vector2Int cell)
        {
            if (press)
            {
                if (grid[cell] is Belt { climb: not 0 }) { game.hud.Toast("Começa antes ou depois da subida.", true); return; }
                dragging = true;
                Deck = FactoryGrid.Deck(cell);
                stem.Clear();
                stem.Add((cell, 0));
                slope = null;
                alongX = null;
                mouseAt = cell;
                Draw();
            }
            else if (dragging && on && FactoryGrid.Level(cell) == FactoryGrid.Level(stem[0].cell)) { mouseAt = cell; Draw(); }
            if (!dragging)
            {
                path.Clear();
                climbs.Clear();
                if (on) path.Add(cell);
            }
            ShowPath();
            if (!dragging || mouse.leftButton.isPressed) return;
            dragging = false;
            game.PlaceBelts(path, false, climbs);
            path.Clear();
            climbs.Clear();
            slope = null;
            ShowPath();
        }

        // ---------- Subir e descer ----------

        /// <summary>A altura a que se está a desenhar: zero é o chão. Muda-se com E e Q, antes ou a meio de um tapete.</summary>
        public int Deck { get; private set; }
        /// <summary>As células do caminho que são de uma subida ou descida (ver Climb).</summary>
        readonly Dictionary<Vector2Int, int> climbs = new Dictionary<Vector2Int, int>();
        /// <summary>O que já não muda com o rato: o caminho até ao sítio onde se carregou na tecla.</summary>
        readonly List<(Vector2Int cell, int climb)> stem = new List<(Vector2Int, int)>();
        /// <summary>A última subida, logo a seguir a stem: para que lado, quantas alturas (negativo desce), e se o rato já passou dela.</summary>
        sealed class Slope { public int dir, decks; public bool passed; }
        Slope slope;
        Vector2Int mouseAt;

        /// <summary>
        /// Sobe ou desce uma altura. A meio de um tapete a subida começa logo na célula onde ele vai, e cada toque a seguir, sem sair dali,
        /// soma mais uma altura à mesma subida.
        /// </summary>
        public void Raise(int by)
        {
            if (!dragging)
            {
                Deck = Mathf.Clamp(Deck + by, 0, FactoryGrid.Decks);
                return;
            }
            bool same = slope != null && path.Count == stem.Count + Mathf.Abs(slope.decks) * Climb.Long + Landing;
            var from = same ? stem[stem.Count - 1].cell : path[path.Count - 1];
            int decks = same ? slope.decks + by : by, to = FactoryGrid.Deck(from) + decks;
            if (to < 0) { game.hud.Toast("O tapete já está no chão.", true); return; }
            if (to > FactoryGrid.Highest(from)) { game.hud.Toast(grid.HighNo(FactoryGrid.Up(from, decks)), true); return; }
            if (same) { slope.decks = decks; if (decks == 0) slope = null; }
            else
            {
                int dir = path.Count > 1 ? Dir.From(path[path.Count - 1] - path[path.Count - 2]) : grid[from] is Belt b && b.SingleOut >= 0 ? b.SingleOut : grid[from] is Belt e && e.Way(out _, out int way) ? way : Rotation;
                stem.Clear();
                foreach (var c in path) stem.Add((c, climbs.TryGetValue(c, out int climb) ? climb : 0));
                slope = new Slope { dir = dir, decks = by };
            }
            alongX = null;
            Deck = to;
            // O rato continua no mesmo sítio do ecrã: a célula acerta-se à altura nova na próxima imagem.
            mouseAt = FactoryGrid.Up(FactoryGrid.Ground(mouseAt), to);
            Draw();
            ShowPath();
        }

        /// <summary>Células planas a seguir a uma subida: num tapete largo, as que um canto precisa.</summary>
        int Landing => BeltWide;

        /// <summary>O primeiro lado do L vai ao longo de X. Null enquanto não se saiu da célula onde se começou.</summary>
        bool? alongX;

        /// <summary>
        /// O caminho todo: o que já estava decidido, a última subida e, daí até ao rato, sempre uma linha reta, ou um L se mudou a linha e a
        /// coluna. O caminho que o rato fez não conta: o L começa para o lado para onde se arrancou, e voltar à linha ou à coluna do início
        /// deixa escolher outra vez.
        /// </summary>
        void Draw()
        {
            path.Clear();
            climbs.Clear();
            foreach (var (c, climb) in stem) { path.Add(c); if (climb != 0) climbs[c] = climb; }
            if (slope != null) Slant();
            var from = path[path.Count - 1];
            var d = FactoryGrid.Ground(mouseAt) - FactoryGrid.Ground(from);
            if (slope != null)
            {
                // Depois de uma subida não se volta para trás por cima dela.
                var fwd = Dir.Cell(slope.dir);
                int along = d.x * fwd.x + d.y * fwd.y;
                if (along < 0) d -= fwd * along;
            }
            if (d == Vector2Int.zero) alongX = null;
            else if (d.x == 0 || d.y == 0) alongX = d.x != 0;
            else alongX ??= slope != null ? slope.dir % 2 == 1 : Mathf.Abs(d.x) >= Mathf.Abs(d.y);
            Vector2Int sx = new Vector2Int(System.Math.Sign(d.x), 0), sy = new Vector2Int(0, System.Math.Sign(d.y)), at = from;
            bool first = alongX ?? true;
            for (int side = 0; side < 2; side++)
            {
                bool x = side == 0 == first;
                for (int i = Mathf.Abs(x ? d.x : d.y); i > 0; i--) path.Add(at += x ? sx : sy);
            }
        }

        /// <summary>A subida. Vai para o lado para onde o rato está, até ele passar o fim dela: daí em diante já não vira.</summary>
        void Slant()
        {
            var from = path[path.Count - 1];
            var d = FactoryGrid.Ground(mouseAt) - FactoryGrid.Ground(from);
            int count = Mathf.Abs(slope.decks) * Climb.Long;
            if (!slope.passed && d != Vector2Int.zero)
            {
                int to = Mathf.Abs(d.x) == Mathf.Abs(d.y) ? slope.dir : Dir.From(Mathf.Abs(d.x) > Mathf.Abs(d.y) ? new Vector2Int(d.x, 0) : new Vector2Int(0, d.y));
                if (path.Count < 2 || to != Dir.Opposite(Dir.From(from - path[path.Count - 2]))) slope.dir = to;
            }
            Vector2Int fwd = Dir.Cell(slope.dir), at = from;
            if (d.x * fwd.x + d.y * fwd.y > count) slope.passed = true;
            // Num tapete largo o canto precisa de mais células antes de começar a subir.
            bool down = slope.decks < 0;
            if (BeltWide > 1 && path.Count > 1 && Dir.From(from - path[path.Count - 2]) != slope.dir) for (int i = 1; i < BeltWide; i++) path.Add(at += fwd);
            int low = Mathf.Min(FactoryGrid.Deck(from), FactoryGrid.Deck(from) + slope.decks);
            var ground = FactoryGrid.Ground(at);
            for (int i = 0; i < count; i++)
            {
                int climb = Climb.Pack(slope.dir, i, count, down);
                var c = FactoryGrid.Up(ground += fwd, low + new Climb(climb).Deck);
                path.Add(c);
                climbs[c] = climb;
            }
            for (int i = 0; i < Landing; i++) path.Add(FactoryGrid.Up(ground += fwd, FactoryGrid.Deck(from) + slope.decks));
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
            string refused = Mode == BuildMode.Belt && !deleting ? game.PathNo(path, climbs) : null;
            if (refused != null && dragging) HoverText = refused;
            for (int i = 0; i < path.Count; i++)
            {
                var e = grid[path[i]];
                bool ok = refused == null && (e == null || e is Belt || i == 0 || i == path.Count - 1);
                int arrow = deleting || path.Count < 2 ? -1 : Dir.From(i + 1 < path.Count ? path[i + 1] - path[i] : path[i] - path[i - 1]);
                tiles.Add((path[i], deleting || !ok ? bad : good, arrow));
            }
            // As outras faixas de um tapete largo.
            if (Mode == BuildMode.Belt && !deleting && BeltWide > 1 && path.Count > 1)
                foreach (var c in BeltLanes.Cells(path, BeltWide, BeltSide)) if (!path.Contains(c)) tiles.Add((c, grid.Free(c) ? good : bad, -1));
            // Os que acabam virados para este vão ficar ligados a ele.
            if (Mode == BuildMode.Belt && !deleting && path.Count > 1)
            {
                var way = new Dictionary<Vector2Int, int>();
                int start = 1 << Dir.From(path[1] - path[0]), end = 1 << Dir.From(path[path.Count - 1] - path[path.Count - 2]);
                if (BeltWide > 1) foreach (var c in BeltLanes.Cells(path, BeltWide, BeltSide)) way[c] = start | end;
                for (int i = 0; i < path.Count; i++) way[path[i]] = i + 1 < path.Count ? 1 << Dir.From(path[i + 1] - path[i]) : end;
                foreach (var c in new List<Vector2Int>(way.Keys)) if (!grid.Free(c)) way.Remove(c);
                foreach (var (b, d) in game.EndsAt(way)) if (!path.Contains(b.cell)) tiles.Add((b.cell, good, d));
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
                Kit.Show("Altura", go.transform, new Kit().Box(new Vector3(0, -0.5f, 0), new Vector3(0.06f, 1, 0.06f), Pal.Steel).ToMesh("Altura", out _), Mats.Ghost(path1));
                marks.Add(go);
            }
            for (int i = 0; i < marks.Count; i++)
            {
                // Uma subida ocupa duas alturas, mas só se pinta uma vez.
                bool on = i < tiles.Count && !(grid[tiles[i].cell] is Belt own && own.cell != tiles[i].cell);
                if (marks[i].activeSelf != on) marks[i].SetActive(on);
                if (!on) continue;
                var (cell, color, dir) = tiles[i];
                int climb = climbs.TryGetValue(cell, out int c) ? c : grid[cell] is Belt { climb: not 0 } up ? up.climb : 0, deck = FactoryGrid.Deck(cell);
                var slant = climb == 0 ? Quaternion.identity : Dir.Yaw(new Climb(climb).dir) * Quaternion.Euler(new Climb(climb).down ? Climb.Angle : -Climb.Angle, 0, 0) * Quaternion.Inverse(Dir.Yaw(new Climb(climb).dir));
                float lift = climb != 0 ? BeltPath.Top + 0.02f + new Climb(climb).At(0.5f) : deck > 0 || grid[cell] is Belt ? BeltPath.Top + 0.02f : 0;
                marks[i].transform.SetPositionAndRotation(FactoryGrid.World(cell) + Vector3.up * lift, slant);
                // Enquanto se desenha, um risco até ao chão mostra por cima de que célula se está.
                var drop = marks[i].transform.GetChild(1);
                bool hangs = Mode == BuildMode.Belt && (deck > 0 || climb != 0);
                if (drop.gameObject.activeSelf != hangs) drop.gameObject.SetActive(hangs);
                if (hangs) { drop.rotation = Quaternion.identity; drop.localScale = new Vector3(1, lift + deck * FactoryGrid.DeckHeight, 1); drop.GetComponent<MeshRenderer>().sharedMaterial = Mats.Ghost(color); }
                marks[i].GetComponent<MeshRenderer>().sharedMaterial = Mats.Ghost(color);
                var arrow = marks[i].transform.GetChild(0).gameObject;
                if (arrow.activeSelf != dir >= 0) arrow.SetActive(dir >= 0);
                if (dir >= 0) arrow.transform.localRotation = Dir.Yaw(dir);
            }
        }

        // ---------- Elevadores e estantes ----------

        void TickLift(bool on, bool press, Vector2Int cell)
        {
            liftPrice = Game.LiftPrice(Lifting, cell, Rotation);
            ShowLiftCells(on, cell, Lifting, on && game.CanPlaceLift(Lifting, cell, Rotation));
            if (press) game.PlaceLift(Lifting, LiftDown, cell, Rotation);
        }

        /// <summary>O preço no sítio onde está o rato: depende dos níveis que lá há.</summary>
        int liftPrice;

        void ShowLiftCells(bool on, Vector2Int cell, LiftKind kind, bool ok, bool old = false)
        {
            tiles.Clear();
            if (on)
            {
                var c = ok ? good : bad;
                // A primeira e a última célula são a entrada e a saída.
                var all = LiftStation.Footprint(kind, cell, Rotation, old);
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
            bool load = Mode == BuildMode.Load || Moving is Dock { open: true };
            var ghost = load ? tableGhost : dockGhost;
            ghost.SetActive(on);
            // A área de carga vira-se sozinha para o oval que tem ao lado.
            if (load && on && !(grid[cell + Dir.Cell(Rotation)] is Oval)) for (int d = 0; d < 4; d++) if (grid[cell + Dir.Cell(d)] is Oval) { Rotation = d; break; }
            if (on)
            {
                // Tal como nas estantes, procurar o caminho só quando muda alguma coisa.
                if (cell != dockCell || Rotation != dockRot || press || Time.unscaledTime > dockAt)
                {
                    (dockCell, dockRot, dockAt) = (cell, Rotation, Time.unscaledTime + 0.5f);
                    dockNo = game.warehouse.RefuseDock(cell, Rotation, Moving as Dock, load);
                }
                HoverText = dockNo ?? "";
                foreach (var c in Factory.Dock.Footprint(cell, Rotation)) tiles.Add((c, dockNo == null ? good : bad, -1));
                foreach (var c in Factory.Dock.Aisle(cell, Rotation)) tiles.Add((c, path1, -1));
                // Por aqui saem as peças.
                tiles.Add((cell + Dir.Cell(Rotation), dockNo == null ? good : bad, Rotation));
                Factory.Dock.Place(ghost.transform, cell, Rotation);
            }
            ShowTiles();
            // Acabada de pôr, fica logo escolhida: falta dizer-lhe o que recebe.
            // Ficam várias seguidas ao longo do oval: continua na mão.
            if (press && Mode == BuildMode.Load) game.PlaceLoad(cell, Rotation);
            if (press && Mode == BuildMode.Dock && game.PlaceDock(game.hud.Picked, cell, Rotation) is Dock fresh) { SetMode(BuildMode.Select); game.hud.ShowCard(fresh); }
        }

        // ---------- Tubos de tinta ----------

        public TubeTool Tubing { get; private set; }
        public TubeKind TubeKind { get; private set; }
        /// <summary>A cor da bomba que se vai pôr.</summary>
        public int PumpInk;
        /// <summary>O troço que se está a mudar de sítio, ou null. Fica onde está até haver um caminho novo.</summary>
        public List<Tube> TubeMoving { get; private set; }
        /// <summary>O tubo de onde se puxa e aquele em que o rato está, quando a célula tem algum.</summary>
        Tube tubeFrom, tubeTo;
        readonly List<Tube> cutting = new List<Tube>();
        /// <summary>Células do tubo que se está a desenhar.</summary>
        public int TubeLength => path.Count;
        string tubeKey;

        public void StartTube(TubeTool tool, TubeKind kind = TubeKind.Plástico)
        {
            (Tubing, TubeKind, TubeMoving) = (tool, kind, null);
            SetMode(BuildMode.Tube);
        }

        public void StartPump(int ink)
        {
            PumpInk = ink;
            SetMode(BuildMode.Pump);
        }

        GameObject binGhost;
        void TickBin(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            binGhost.SetActive(on);
            if (on)
            {
                string no = game.RefuseBin(cell, Moving as Bin);
                HoverText = no ?? "";
                tiles.Add((cell, no == null ? good : bad, -1));
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            if (press && Mode == BuildMode.Bin) game.PlaceBin(cell, Rotation);
        }

        /// <summary>Quanto roda a próxima mesa giratória que se puser: o último que se escolheu.</summary>
        public int TurnBy = 1;
        void TickTurner(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            binGhost.SetActive(on);
            if (on)
            {
                string no = game.RefuseTurner(cell, Moving as Turner);
                HoverText = no ?? "";
                tiles.Add((cell, no == null ? good : bad, Rotation));
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            // Acabada de pôr, fica escolhida: é ali que se escolhe quanto roda.
            if (press && Mode == BuildMode.Turner && game.PlaceTurner(TurnBy, cell, Rotation) is Turner fresh) { SetMode(BuildMode.Select); game.hud.ShowCard(fresh); }
        }

        /// <summary>O que a próxima fonte vai largar, e quantas por minuto: o mesmo que se escolheu na última.</summary>
        internal RawKind Feed = new RawKind(RawForm.Cubo, Substance.Madeira);
        internal int FeedRate = Factory.Feeder.Usual;
        /// <summary>O que se tem na mão é a cópia de uma fonte: continua na mão depois de a pôr, para se porem várias.</summary>
        internal bool FeedCopy { get; private set; }

        /// <summary>Põe na mão outra fonte igual a esta: o mesmo material, a mesma forma, a mesma velocidade e virada para o mesmo lado.</summary>
        internal void CopyFeeder(Feeder f)
        {
            SetMode(BuildMode.Feeder);
            (Feed, FeedRate, Rotation, FeedCopy) = (f.Kind, f.PerMinute, f.rot, true);
        }

        void TickFeeder(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            binGhost.SetActive(on);
            if (on)
            {
                string no = game.RefuseFeeder(cell, Moving as Feeder);
                HoverText = no ?? "";
                tiles.Add((cell, no == null ? good : bad, Rotation));
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            // Acabada de pôr, fica escolhida: é ali que se escolhe o que larga.
            if (press && Mode == BuildMode.Feeder && game.PlaceFeeder(Feed, FeedRate, cell, Rotation) is Feeder fresh && !FeedCopy) { SetMode(BuildMode.Select); game.hud.ShowCard(fresh); }
        }

        void TickInspector(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            binGhost.SetActive(on);
            if (on)
            {
                string no = game.RefuseInspector(cell, Moving as Inspector);
                HoverText = no ?? "";
                tiles.Add((cell, no == null ? good : bad, Rotation));
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            // Acabada de pôr, fica escolhida: é nos detalhes que se diz se para as peças.
            if (press && Mode == BuildMode.Inspector && game.PlaceInspector(cell, Rotation) is Inspector fresh) { SetMode(BuildMode.Select); game.hud.ShowCard(fresh); }
        }

        /// <summary>A máquina de vidro pronta que se tem na mão.</summary>
        public GearKind GearInHand { get; private set; }
        public void StartGear(GearKind kind)
        {
            GearInHand = kind;
            SetMode(BuildMode.Gear);
        }

        void TickGear(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            binGhost.SetActive(on);
            var had = Moving as Gear;
            var kind = had?.kind ?? GearInHand;
            if (on)
            {
                string no = game.RefuseGear(kind, cell, Rotation, had);
                HoverText = no ?? "";
                foreach (var c in Factory.Gear.Footprint(kind, cell, Rotation)) tiles.Add((c, no == null ? good : bad, c == cell ? Rotation : -1));
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            if (press && Mode == BuildMode.Gear) game.PlaceGear(kind, cell, Rotation);
        }

        public PlantKind PlantInHand { get; private set; }
        public void StartPlant(PlantKind kind)
        {
            PlantInHand = kind;
            SetMode(BuildMode.Plant);
        }

        void TickPlant(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            binGhost.SetActive(on);
            var had = Moving as GlassPlant;
            var kind = had?.kind ?? PlantInHand;
            if (on)
            {
                string no = game.RefusePlant(kind, cell, Rotation, had);
                HoverText = no ?? "";
                foreach (var c in GlassPlant.Footprint(cell, Rotation)) tiles.Add((c, no == null ? good : bad, Rotation));
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            if (press && Mode == BuildMode.Plant) game.PlacePlant(kind, cell, Rotation);
        }

        /// <summary>As medidas do pulmão que se tem na mão. Ficam para o próximo.</summary>
        public RackSize RackInHand { get; private set; } = RackSize.First;
        public void StartRack(RackSize size)
        {
            RackInHand = size;
            SetMode(BuildMode.Rack);
        }

        void TickRack(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            binGhost.SetActive(on);
            var had = Moving as BufferRack;
            var size = had?.size ?? RackInHand;
            if (on)
            {
                string no = game.RefuseRack(size, cell, Rotation, had);
                HoverText = no ?? "";
                // As setas mostram por onde passa o tapete dele. O resto é a estante.
                var all = BufferRack.Footprint(cell, Rotation, size);
                for (int i = 0; i < all.Count; i++) tiles.Add((all[i], no == null ? good : bad, i < size.CellsLong ? Rotation : -1));
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            if (press && Mode == BuildMode.Rack && game.PlaceRack(size, cell, Rotation) is BufferRack fresh) { SetMode(BuildMode.Select); game.hud.ShowCard(fresh); }
        }

        void TickChecker(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            binGhost.SetActive(on);
            if (on)
            {
                string no = game.RefuseChecker(cell, Rotation, Moving as Checker);
                HoverText = no ?? "";
                // As setas mostram a entrada e as três saídas.
                foreach (var (c, way) in Checker.Ways(cell, Rotation)) tiles.Add((c, no == null ? good : bad, way));
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            if (press && Mode == BuildMode.Checker && game.PlaceChecker(cell, Rotation) is Checker fresh) { SetMode(BuildMode.Select); game.hud.ShowCard(fresh); }
        }

        void TickSorter(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            binGhost.SetActive(on);
            if (on)
            {
                string no = game.RefuseSorter(cell, Rotation, Moving as Sorter);
                HoverText = no ?? "";
                foreach (var (c, way) in Sorter.Ways(cell, Rotation)) tiles.Add((c, no == null ? good : bad, way));
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            if (press && Mode == BuildMode.Sorter && game.PlaceSorter(cell, Rotation) is Sorter fresh) { SetMode(BuildMode.Select); game.hud.ShowCard(fresh, false); }
        }

        /// <summary>O comprimento, em células, do tapete oval que se tem na mão.</summary>
        public int OvalLong { get => ovalLong; set => ovalLong = Mathf.Clamp(value, Oval.Shortest, Oval.Longest); }
        int ovalLong = Oval.Usual, ghostLong;
        GameObject tableGhost;

        void TickOval(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            var had = Moving as Oval;
            int length = had?.length ?? OvalLong;
            if (length != ghostLong)
            {
                ghostLong = length;
                for (int i = binGhost.transform.childCount - 1; i >= 0; i--) Object.Destroy(binGhost.transform.GetChild(i).gameObject);
                Oval.Look(binGhost.transform, length);
            }
            binGhost.SetActive(on);
            if (on)
            {
                string no = game.RefuseOval(length, cell, Rotation, had);
                HoverText = no ?? "";
                foreach (var c in Oval.Footprint(cell, Rotation, length)) tiles.Add((c, no == null ? good : bad, -1));
                Oval.Place(binGhost.transform, cell, Rotation, length);
            }
            ShowTiles();
            if (press && Mode == BuildMode.Oval && game.PlaceOval(length, cell, Rotation) != null) game.hud.OvalPlaced();
        }

        /// <summary>Com um ecrã na mão, o rato está num tapete que já tem um: o clique tira-o.</summary>
        public bool GaugeOff { get; private set; }
        /// <summary>O ecrã que se tem na mão vai para o outro lado do tapete.</summary>
        bool gaugeFlip;

        void TickGauge(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            var b = on ? grid[cell] as Belt : null;
            GaugeOff = b is { gauge: not 0 };
            string no = null;
            int side = 0;
            if (b != null && !GaugeOff)
            {
                var looking = game.rig.cam.transform.forward;
                looking.y = 0;
                side = Factory.Gauge.Best(grid, b, looking);
                if (gaugeFlip) side = side + 2 & 3;
                no = Factory.Gauge.Refuse(grid, b, side);
                Factory.Gauge.Place(binGhost.transform, FactoryGrid.World(cell), side, b.SingleOut < 0 ? side + 1 : b.SingleOut, Factory.Gauge.SlideOf(grid, b, side));
            }
            binGhost.SetActive(b != null && !GaugeOff && no == null);
            if (b != null) tiles.Add((cell, no == null && !GaugeOff ? good : bad, -1));
            HoverText = no ?? "";
            ShowTiles();
            if (!press || b == null) return;
            if (GaugeOff) game.RemoveGauge(b); else game.PlaceGauge(b, side);
        }

        /// <summary>A peça de automatização que se tem na mão.</summary>
        public SenseKind SenseInHand { get; private set; }

        public void StartSense(SenseKind kind)
        {
            SenseInHand = kind;
            SetMode(BuildMode.Sense);
            // Virado para quem está a ver.
            var to = -game.rig.cam.transform.forward;
            if (!Factory.Sense.OnBelt(kind)) Rotation = Mathf.Abs(to.x) > Mathf.Abs(to.z) ? to.x > 0 ? 1 : 3 : to.z > 0 ? 0 : 2;
        }

        void TickSense(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            HoverText = "";
            if (Moving is SenseBox || !Factory.Sense.OnBelt(SenseInHand))
            {
                binGhost.SetActive(on);
                if (on)
                {
                    string bar = game.RefuseSense(cell, Moving as SenseBox);
                    HoverText = bar ?? "";
                    tiles.Add((cell, bar == null ? good : bad, Rotation));
                    binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Factory.Sense.Facing(Rotation));
                }
                ShowTiles();
                // Acabada de pôr, fica escolhida: é ali que se escolhe o que faz.
                if (press && Mode == BuildMode.Sense && game.PlaceSense(SenseInHand, cell, Rotation) is SenseBox fresh) { SetMode(BuildMode.Select); game.hud.ShowCard(fresh); }
                return;
            }
            var b = on ? grid[cell] as Belt : null;
            string no = null;
            int side = 0;
            if (b != null)
            {
                var looking = game.rig.cam.transform.forward;
                looking.y = 0;
                side = Factory.Sense.Best(grid, b, looking, SenseInHand);
                if (gaugeFlip) side = side + 2 & 3;
                no = b.Sense != null ? $"Nesta célula já está: {b.Sense.Name}" : Factory.Sense.Refuse(grid, b, side, SenseInHand);
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Factory.Sense.Facing(side));
            }
            binGhost.SetActive(b != null && no == null);
            if (b != null) tiles.Add((cell, no == null ? good : bad, -1));
            HoverText = no ?? "";
            ShowTiles();
            if (press && b != null && game.PlaceSense(SenseInHand, b, side) != null) { SetMode(BuildMode.Select); game.hud.ShowCard(b); }
        }

        /// <summary>O cruzamento que se tem na mão. O rato fica no meio dele.</summary>
        public CrossKind CrossInHand { get; private set; }
        public void StartCross(CrossKind kind)
        {
            CrossInHand = kind;
            SetMode(BuildMode.Cross);
        }

        /// <summary>Tem-se na mão um mini elevador, novo ou a mudar de sítio.</summary>
        bool Hopping => Mode == BuildMode.Cross ? CrossInHand == CrossKind.Elevador : Moving is Crossover { Hops: true };
        /// <summary>A altura escolhida para o próximo mini elevador, de 1 a 3, e a que leva aqui: sobe sozinha se por baixo já passa um tapete alto.</summary>
        public int HopDecks { get; private set; } = 1;
        public int HopNow => CrossInHand != CrossKind.Elevador ? 1 : Mathf.Max(HopDecks, hopNeeds);
        int hopNeeds = 1, ghostDecks;
        public void RaiseHop(int to) { HopDecks = Mathf.Clamp(to, 1, FactoryGrid.Decks); }

        void TickCross(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            binGhost.SetActive(on);
            var had = Moving as Crossover;
            var kind = had?.kind ?? CrossInHand;
            cell = FactoryGrid.Ground(cell);
            hopNeeds = on && kind == CrossKind.Elevador ? game.HopNeeds(cell) : 1;
            int decks = had?.decks ?? HopNow;
            if (kind == CrossKind.Elevador && decks != ghostDecks)
            {
                ghostDecks = decks;
                for (int i = binGhost.transform.childCount - 1; i >= 0; i--) Object.Destroy(binGhost.transform.GetChild(i).gameObject);
                Crossover.Look(kind, binGhost.transform, decks);
            }
            if (on)
            {
                // Por cima de um tapete que vai no mesmo sentido, a ponte e o mini elevador viram-se sozinhos para o atravessar.
                if (Crossover.Over(kind) && grid[cell] is Belt && game.RefuseCross(kind, cell, Rotation, had, decks) != null && game.RefuseCross(kind, cell, Rotation + 3 & 3, had, decks) == null) Rotation = Rotation + 3 & 3;
                string no = game.RefuseCross(kind, cell, Rotation, had, decks);
                HoverText = no ?? "";
                foreach (var c in Crossover.Footprint(kind, cell, Rotation)) tiles.Add((c, no == null ? good : bad, Rotation));
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            if (press && Mode == BuildMode.Cross) game.PlaceCross(kind, cell, Rotation, decks);
        }

        /// <summary>A misturadora ou o depósito que se tem na mão.</summary>
        public VatKind VatInHand { get; private set; }
        public void StartVat(VatKind kind)
        {
            VatInHand = kind;
            SetMode(BuildMode.Vat);
        }

        void TickVat(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            binGhost.SetActive(on);
            var had = Moving as Vat;
            var kind = had?.kind ?? VatInHand;
            if (on)
            {
                string no = game.tubes.RefuseVat(kind, cell, Rotation, had);
                HoverText = no ?? "";
                foreach (var c in Factory.Vat.Footprint(kind, cell, Rotation)) tiles.Add((c, no == null ? good : bad, -1));
                binGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            // Acabada de pôr, fica escolhida: é ali que se escolhe a cor e de onde se puxa o tubo.
            if (press && Mode == BuildMode.Vat && game.PlaceVat(kind, cell, Rotation) is Vat fresh) { SetMode(BuildMode.Select); game.hud.ShowCard(fresh); if (!fresh.Mixes && fresh.Ink < 0) game.hud.ShowFill(); }
        }

        void TickPump(bool on, bool press, Vector2Int cell)
        {
            tiles.Clear();
            pumpGhost.SetActive(on);
            if (on)
            {
                string no = game.tubes.RefusePump(cell, Moving is Pump p ? p.Ink : PumpInk, Moving as Pump);
                HoverText = no ?? "";
                tiles.Add((cell, no == null ? good : bad, -1));
                pumpGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            }
            ShowTiles();
            // Acabada de pôr, fica escolhida: é dali que se puxa o tubo.
            if (press && Mode == BuildMode.Pump && game.PlacePump(PumpInk, cell, Rotation) is Pump fresh) { SetMode(BuildMode.Select); game.hud.ShowCard(fresh); }
        }

        ValveBody valveGhost;
        (Tube, int) valveSeen;

        void TickTube(Mouse mouse, bool on, bool press, Vector2Int cell, bool pointerFree)
        {
            var tubes = game.tubes;
            // O tubo está no teto: vale aquele em que o rato toca, e só depois o que passa por cima da célula do chão.
            var seen = pointerFree || dragging ? TubeUnder(mouse) : null;
            if (seen != null) (on, cell, press) = (true, seen.cell, pointerFree && mouse.leftButton.wasPressedThisFrame);
            else if (on) seen = tubes.Near(cell, FloorPoint(mouse, cell));
            if (Tubing == TubeTool.Válvula)
            {
                path.Clear();
                string bar = on && seen != null ? tubes.RefuseValve(seen) : null;
                HoverText = bar ?? "";
                tiles.Clear();
                if (on) tiles.Add((cell, seen != null && bar == null ? good : bad, -1));
                ShowTiles();
                ShowTubes(on && seen != null ? new List<Tube> { seen } : new List<Tube>(), bar == null ? good : bad);
                if (seen != null && valveSeen != (seen, seen.links))
                {
                    valveGhost?.Destroy();
                    valveGhost = new ValveBody(ghostRoot, seen.kind, 0);
                    valveGhost.root.SetPositionAndRotation(FactoryGrid.World(seen.cell), Dir.Yaw(TubeValve.Turn(seen.links)));
                    valveSeen = (seen, seen.links);
                }
                valveGhost?.root.gameObject.SetActive(on && seen != null && bar == null);
                // Acabada de pôr, fica escolhida: é ali que se diz o que passa.
                if (press && seen != null && game.PlaceValve(seen)) { SetMode(BuildMode.Select); game.hud.ShowValve(seen); }
                return;
            }
            if (Tubing == TubeTool.Apagar)
            {
                path.Clear();
                if (press) { dragging = true; cutting.Clear(); }
                if (!dragging) cutting.Clear();
                // A arrastar, segue-se o tubo em que se começou: os que vão ao lado ficam.
                if (on && cutting.Count > 0 && tubes.All(cell) is List<Tube> here) seen = here.Find(t => tubes.Net(cutting[0]).Contains(t));
                if (on && seen != null && !cutting.Contains(seen)) cutting.Add(seen);
                // Um clique leva uma célula, a arrastar vão as células por onde se passa, e com Shift o percurso todo.
                var cut = cutting.Count > 0 && Whole ? Stretch(cutting[0]) : cutting;
                ShowCut(cut, cutting.Count == 1 ? cutting[0] : null);
                if (!dragging || mouse.leftButton.isPressed) return;
                dragging = false;
                if (cut.Count > 0) CutTubes(cut);
                cutting.Clear();
                return;
            }
            if (Tubing == TubeTool.Mudar && TubeMoving == null)
            {
                // Escolhe-se um troço: o que vai de ramal a ramal.
                var run = on ? tubes.Run(seen) : new List<Tube>();
                tiles.Clear();
                foreach (var t in run) tiles.Add((t.cell, good, -1));
                ShowTiles();
                ShowTubes(run, good);
                if (run.Count > 0) HoverText = "Clica para pegar neste troço. Depois desenha-o no sítio novo.";
                else if (on && seen != null) HoverText = "Aqui juntam-se vários tubos. Escolhe um dos troços ao lado.";
                if (press && run.Count > 0) (TubeMoving, TubeKind) = (run, seen.kind);
                path.Clear();
                return;
            }

            tubeDoor = -1;
            if (on) cell = Port(mouse, cell);
            if (TubeMoving != null && TubeMoving.Contains(seen)) seen = null;
            tubeTo = seen != null && seen.cell == cell ? seen : null;
            if (press)
            {
                dragging = true;
                path.Clear();
                straight = null;
                tubeFrom = tubeTo;
                path.Add(cell);
            }
            else if (dragging && on && path.Count > 0) Pull(cell);
            if (!dragging)
            {
                path.Clear();
                tubeFrom = null;
                if (on) path.Add(cell);
            }
            var tip = path.Count > 1 && path[path.Count - 1] == cell ? tubeTo : null;
            string no = path.Count > 0 ? tubes.Refuse(path, TubeKind, TubeMoving, tubeFrom, tip) : null;
            // O rato pode estar num sítio por onde o tubo não passa: diz-se porquê, sem estragar o que já está desenhado.
            if (no == null && dragging && on && path[path.Count - 1] != cell) no = tubes.Refuse(new[] { cell }, TubeKind, TubeMoving);
            if (no == null && dragging && on && path[path.Count - 1] != cell) no = "Daqui não há por onde passar sem cruzar outro tubo.";
            HoverText = no ?? (path.Count > 1 && tubes.Beside(path, TubeKind, TubeMoving, tubeFrom, tip) is string why ? why + " Fica ao lado." : "");
            bool fine = no == null && (path.Count < 2 || game.Money >= game.TubeCost(path, TubeKind, TubeMoving, tubeFrom, tip));
            tiles.Clear();
            foreach (var c in path) tiles.Add((c, fine ? good : bad, -1));
            // As pontas onde se pode ligar.
            foreach (var e in grid.entities)
            {
                if (e is Vat v)
                {
                    foreach (var c in v.cells) if (FactoryGrid.Level(c) == game.ViewLevel && !path.Contains(c) && (tubes.All(c)?.Count ?? 0) < (c == v.cell ? v.Holds : 1)) tiles.Add((c, path1, -1));
                    continue;
                }
                if (!(e is Pump) && !(e is Machine { bp: { IsBooth: true } })) continue;
                foreach (var c in e.cells) if (FactoryGrid.Level(c) == game.ViewLevel && (e is Machine ? tubes.Room(c, TubeMoving) : tubes.At(c) == null) && !path.Contains(c)) tiles.Add((c, path1, -1));
            }
            if (TubeMoving != null) foreach (var t in TubeMoving) if (!path.Contains(t.cell)) tiles.Add((t.cell, new Color(1, 1, 1, 0.3f), -1));
            ShowTiles();
            ShowTubeGhost(path.Count == 0 ? null : string.Join(" ", path) + TubeKind + TubeMoving?.Count + tubeFrom?.at + tip?.at, fine ? good : bad, () => tubes.Preview(path, TubeKind, TubeMoving, tubeFrom, tip));
            if (!dragging || mouse.leftButton.isPressed) return;
            dragging = false;
            if (path.Count > 1 && game.PlaceTube(path, TubeKind, TubeMoving, tubeFrom, tip)) TubeMoving = null;
            tubeFrom = null;
            path.Clear();
        }

        Tube ValveUnder(Vector2 at) => game.tubes.ValveUnder(game.rig.cam.ScreenPointToRay(at), game.ViewLevel);
        Tube heldValve;

        Tube TubeUnder(Mouse mouse)
        {
            var cam = game.rig.cam;
            return game.tubes.Under(cam.ScreenPointToRay(mouse.position.ReadValue()), game.ViewLevel, 7 * 2 * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2) / Screen.height);
        }

        /// <summary>Com Shift apaga-se o percurso todo do tubo, em vez de uma célula.</summary>
        static bool Whole => Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
        /// <summary>O que um clique neste bocado de tubo apaga.</summary>
        List<Tube> Picked(Tube t) => Whole ? Stretch(t) : new List<Tube> { t };

        /// <summary>O percurso de um tubo, de ramal a ramal. Numa junção, só ela.</summary>
        List<Tube> Stretch(Tube t) => game.tubes.Run(t) is { Count: > 0 } run ? run : new List<Tube> { t };

        /// <summary>Onde o rato aponta, no chão desta célula.</summary>
        Vector3 FloorPoint(Mouse mouse, Vector2Int cell)
        {
            var ray = game.rig.cam.ScreenPointToRay(mouse.position.ReadValue());
            Vector3 at = FactoryGrid.World(cell);
            return Mathf.Abs(ray.direction.y) < 1e-4f ? at : ray.GetPoint((at.y - ray.origin.y) / ray.direction.y);
        }

        void ShowTubes(List<Tube> all, Color color) => ShowTubeGhost(all.Count == 0 ? null : string.Join(" ", all.Select(t => $"{t.cell} {t.at} {t.links}")), color, () =>
            all.SelectMany(t => game.tubes.Lines(t).Select(l => System.Array.ConvertAll(l.p, p => p + FactoryGrid.World(t.cell)))).ToList());

        /// <param name="one">O bocado em que o rato está, para dizer quanto mais o Shift levava.</param>
        void ShowCut(List<Tube> cut, Tube one = null)
        {
            tiles.Clear();
            foreach (var t in cut) tiles.Add((t.cell, bad, -1));
            ShowTiles();
            ShowTubes(cut, bad);
            if (cut.Count > 0) HoverText = $"Apagar {(cut.Count == 1 ? "1 célula" : cut.Count + " células")} de tubo: recebes {Ui.Euro(cut.Sum(Tubes.Paid) * Balance.TubeBack / 100)}"
                + (one != null && !Whole && Stretch(one).Count is > 1 and int all ? $". Com Shift apagas o percurso todo: {all} células" : "");
        }

        void CutTubes(List<Tube> cut)
        {
            game.hud.Toast($"Tubo apagado. Recebes {Ui.Euro(game.CutTubes(cut))}.", false);
            ShowCut(new List<Tube>());
            HoverText = "";
        }

        /// <summary>A bomba em que o rato toca, ou a célula da cabine em que toca, com o lado dela que está mais perto e ainda tem lugar. Senão, a célula do chão.</summary>
        Vector2Int Port(Mouse mouse, Vector2Int cell)
        {
            var ray = game.rig.cam.ScreenPointToRay(mouse.position.ReadValue());
            Entity best = null;
            float near = float.MaxValue;
            foreach (var e in grid.entities)
            {
                bool booth = e is Machine { bp: { IsBooth: true } };
                if (!booth && !(e is Pump) && !(e is Vat) || FactoryGrid.Level(e.cells[0]) != game.ViewLevel) continue;
                var box = new Bounds(FactoryGrid.World(e.cells[0]) + Vector3.up * (booth ? 1 : 0.5f), new Vector3(0.9f, booth || e is Vat ? 2 : 1, 0.9f));
                foreach (var c in e.cells) box.Encapsulate(new Bounds(FactoryGrid.World(c) + Vector3.up, new Vector3(0.9f, 0.1f, 0.9f)));
                if (box.IntersectRay(ray, out float far) && far < near) (near, best) = (far, e);
            }
            if (best is Pump) return best.cells[0];
            if (best is Vat vat)
            {
                // Das duas células dela, a que o rato aponta.
                Vector3 q = ray.GetPoint(near + 0.45f);
                return vat.cells.OrderBy(c => (new Vector2(c.x, FactoryGrid.Z(c)) - new Vector2(q.x, q.z)).sqrMagnitude).First();
            }
            if (!(best is Machine m)) return cell;
            // Onde o rato aponta, à altura dos tubos.
            float roof = game.ViewLevel * Factory.Lift.LevelHeight + RealBooth.Top;
            Vector3 p = ray.GetPoint(Mathf.Abs(ray.direction.y) < 1e-4f ? near : Mathf.Max(near, (roof - ray.origin.y) / ray.direction.y));
            var port = cell;
            float least = float.MaxValue;
            foreach (var c in m.cells)
                for (int d = 0; d < 4; d++)
                {
                    if (game.tubes.Count(c, TubeMoving) >= game.tubes.Most(c) || game.tubes.Door(c, d, TubeMoving) != null) continue;
                    var w = FactoryGrid.World(c) + Dir.World(d) * 0.18f;
                    float away = new Vector2(p.x - w.x, p.z - w.z).magnitude;
                    if (away < least) (least, port, tubeDoor) = (away, c, d);
                }
            return port;
        }

        /// <summary>O lado da cabine para onde o rato aponta, ou -1.</summary>
        int tubeDoor = -1;

        /// <summary>O caminho de antes de o tubo ter dado uma volta sozinho, ou null. Se o rato voltar atrás, a volta desfaz-se.</summary>
        List<Vector2Int> straight;

        /// <summary>Leva o tubo até à célula do rato, a dar a volta ao que estiver no caminho.</summary>
        void Pull(Vector2Int cell)
        {
            var from = path[path.Count - 1];
            var before = path.ToArray();
            Reach(cell);
            var tip = path[path.Count - 1];
            if (tip == from) return;
            if (straight != null)
            {
                var now = path.ToArray();
                path.Clear();
                path.AddRange(straight);
                Reach(cell);
                if (path[path.Count - 1] == tip && path.Count < now.Length) { straight = null; return; }
                path.Clear();
                path.AddRange(now);
            }
            else if (path.Count - before.Length > Mathf.Abs(tip.x - from.x) + Mathf.Abs(tip.y - from.y)) straight = new List<Vector2Int>(before);
        }

        void Reach(Vector2Int cell)
        {
            var to = cell;
            if (path[path.Count - 1] == to)
            {
                // Na mesma célula da cabine, o rato pode ter passado para o outro lado dela.
                if (tubeDoor >= 0 && path.Count > 1 && Dir.From(path[path.Count - 2] - to) != tubeDoor) Arrive(to);
                return;
            }
            if (game.tubes.Inlet(to) != null && Arrive(to)) return;
            // O rato saiu de cima da cabine: o tubo continua de onde lá tinha chegado.
            if (trail != null && trail.Count > 0 && trail[0] == path[0] && game.tubes.Inlet(to) == null && game.tubes.Inlet(path[path.Count - 1]) != null) { path.Clear(); path.AddRange(trail); }
            trail = null;
            int at = path.IndexOf(to);
            if (at >= 0) { path.RemoveRange(at + 1, path.Count - at - 1); return; }
            var tubes = game.tubes;
            if (tubes.Refuse(new[] { to }, TubeKind, TubeMoving) != null) return;
            // Uma ponta que tocou numa cabine, ou num sítio onde não cabem mais, só fica lá se se largar ali.
            while (path.Count > 1 && !tubes.Passes(path[path.Count - 1], TubeMoving)) path.RemoveAt(path.Count - 1);
            at = path.IndexOf(to);
            if (at >= 0) { path.RemoveRange(at + 1, path.Count - at - 1); return; }
            var way = tubes.Route(path, to, TubeMoving, tubeFrom, tubeDoor) ?? tubes.Route(path, to, TubeMoving, tubeFrom);
            if (way != null) { path.AddRange(way); return; }
            // Por onde se veio não dá: talvez dê por outro lado, desde o princípio.
            var start = new[] { path[0] };
            way = tubes.Route(start, to, TubeMoving, tubeFrom);
            // Numa cabine tanto faz a célula: serve a que não obrigue a cruzar.
            if (way == null && tubes.Inlet(to) is Machine m)
                foreach (var c in m.cells)
                    if ((way = tubes.Route(path, c, TubeMoving, tubeFrom) is { } more ? path.Skip(1).Concat(more).ToList() : tubes.Route(start, c, TubeMoving, tubeFrom)) != null) break;
            if (way == null) return;
            path.RemoveRange(1, path.Count - 1);
            path.AddRange(way);
        }

        /// <summary>Por onde o tubo ia antes de o rato chegar a cima da cabine.</summary>
        List<Vector2Int> trail;

        /// <summary>
        /// O tubo entra nesta célula da cabine, pelo lado para onde o rato aponta. Se de onde vinha tem de dar uma volta, vai antes
        /// pelo caminho mais curto a contar de um dos últimos sítios por onde passou, para não andar à roda da cabine atrás do rato.
        /// </summary>
        bool Arrive(Vector2Int to)
        {
            var tubes = game.tubes;
            var m = tubes.Inlet(to);
            if (m == tubes.Inlet(path[0]) || tubes.Refuse(new[] { to }, TubeKind, TubeMoving) != null) return false;
            if (trail == null || trail.Count == 0 || trail[0] != path[0] || tubes.Inlet(path[path.Count - 1]) != m)
            {
                trail = new List<Vector2Int>(path);
                while (trail.Count > 1 && !tubes.Passes(trail[trail.Count - 1], TubeMoving)) trail.RemoveAt(trail.Count - 1);
            }
            List<Vector2Int> best = null;
            foreach (int door in tubeDoor >= 0 ? new[] { tubeDoor, -1 } : new[] { -1 })
            {
                for (int k = trail.Count; k > 0 && k >= trail.Count - 10; k -= k > 2 ? 2 : 1)
                {
                    var head = trail.GetRange(0, k);
                    if (tubes.Route(head, to, TubeMoving, tubeFrom, door) is not { } way || best != null && k + way.Count >= best.Count) continue;
                    // De onde o rato vinha chega-se lá a direito: fica como ele desenhou.
                    Vector2Int gate = way.Count > 1 ? way[way.Count - 2] : head[k - 1], away = gate - head[k - 1];
                    head.AddRange(way);
                    best = head;
                    if (k == trail.Count && way.Count <= Mathf.Abs(away.x) + Mathf.Abs(away.y) + 1) break;
                }
                if (best != null) break;
            }
            if (best == null) return false;
            path.Clear();
            path.AddRange(best);
            return true;
        }

        /// <summary>Um tubo de luz no teto, por onde o verdadeiro vai passar.</summary>
        void ShowTubeGhost(string key, Color color, System.Func<List<Vector3[]>> lines)
        {
            if (key != null) key += color;
            if (key == tubeKey && tubeGhost == (key != null)) return;
            tubeKey = key;
            if (tubeGhost) Kit.DestroyTree(tubeGhost);
            tubeGhost = null;
            if (key == null) return;
            var k = new Kit();
            foreach (var line in lines())
                for (int i = 1; i < line.Length; i++)
                {
                    Vector3 on = (line[i] - line[i - 1]).normalized * 0.012f;
                    k.Rod(line[i - 1] - on, line[i] + on, 0.045f, 8, Pal.Cream);
                }
            tubeGhost = Kit.Show("Tubo a desenhar", ghostRoot, k.ToMesh("Tubo", out _), Mats.Ghost(color));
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

        /// <summary>Está a arrastar com a ferramenta na mão.</summary>
        public bool Dragging => dragging;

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
                // Cria-se ao largar o rato, e fica logo escolhida.
                if (ZoneReady) ConfirmZone();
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
                int next = Line.machines.Count;
                void Extra(Vector2Int c, int rot) => lineGhost.transform.GetChild(next++).SetPositionAndRotation(FactoryGrid.World(FactoryGrid.On(level, Line.At(c, spot, Rotation))), Dir.Yaw(rot + Rotation));
                foreach (var b in Line.bins) Extra(b.cell, b.rot);
                foreach (var t in Line.turners) Extra(t.cell, t.rot);
                foreach (var v in Line.inspectors) Extra(v.cell, v.rot);
                foreach (var f in Line.feeders) Extra(f.cell, f.rot);
                foreach (var p in Line.plants) Extra(p.cell, p.rot);
                foreach (var p in Line.gears) Extra(p.cell, p.rot);
                foreach (var x in Line.crosses) Extra(x.cell, x.rot);
                foreach (var k in Line.checkers) Extra(k.cell, k.rot);
                foreach (var k in Line.sorters) Extra(k.cell, k.rot);
                foreach (var r in Line.racks) Extra(r.cell, r.rot);
                foreach (var p in Line.pumps) Extra(p.cell, p.rot);
                foreach (var v in Line.vats) Extra(v.cell, v.rot);
                Vector2Int Spot(Vector2Int c) => FactoryGrid.On(level, Line.At(c, spot, Rotation));
                foreach (var s in Line.shelves) lineGhost.transform.GetChild(next++).SetPositionAndRotation(FactoryGrid.World(Spot(s.cell)) - Dir.World(s.rot + Rotation & 3) * 0.5f, Dir.Yaw(s.rot + Rotation));
                foreach (var e in Line.entries) Factory.Dock.Place(lineGhost.transform.GetChild(next++), Spot(e.cell), e.rot + Rotation & 3);
                foreach (var o in Line.ovals) Oval.Place(lineGhost.transform.GetChild(next++), Spot(o.cell), o.rot + Rotation & 3, o.length);
                foreach (var s in Line.senses)
                {
                    bool hangs = Factory.Sense.OnBelt((SenseKind)s.kind);
                    lineGhost.transform.GetChild(next++).SetPositionAndRotation(FactoryGrid.World(hangs ? FactoryGrid.Up(Spot(s.cell), s.deck) : Spot(s.cell)), Factory.Sense.Facing((hangs ? s.side - 1 : s.side) + Rotation));
                }
                // Com Shift, fica outra na mão para pôr a seguir.
                var more = press && Line.copy && Keyboard.current?.shiftKey.isPressed == true ? Line.Again() : null;
                if (press && game.PutLine(Line, level, spot, Rotation))
                {
                    string say = Line.copy ? $"Cópia feita, {(Line.Value > 0 ? "por " + Ui.Euro(Line.Value) : "sem custos")}." : $"{Line.name} {(lineMoving ? "no sítio novo" : "de volta à fábrica")}.";
                    int turned = Rotation;
                    Line = null;
                    SetMode(BuildMode.Select);
                    if (more != null) { StartLine(more); Rotation = turned; }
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
                if (!(SpaceStore ? SpaceBack ? game.GiveStore(r) : game.BuyStore(r) : SpaceBack ? game.GiveSpace(SpaceLevel, r) : game.BuySpace(SpaceLevel, r))) return;
                // Sem o andar já não há nada para diminuir: volta-se ao de baixo.
                if (SpaceBack && SpaceLevel >= FactoryGrid.Levels) SetMode(BuildMode.Select);
                else StartSpace(SpaceLevel, SpaceBack, SpaceStore);
                return;
            }
            if (Mode == BuildMode.Mark)
            {
                if (!ZoneReady) return;
                var made = game.AddZone(game.ViewLevel, Zone.Value, ZoneName, MarkColor);
                Zone = null;
                if (made == null) return;
                ZoneName = null;
                SetMode(BuildMode.Select);
                game.hud.ShowZone(made);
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
                if (e is Machine || e is Shelf || e is LiftStation || e is Delivery || e is Dock || e is Pump || e is Bin || e is Turner || e is Inspector || e is Feeder || e is SenseBox || e is GlassPlant || e is Gear || e is Checker || e is Sorter || e is Oval || e is Vat || e is Crossover || e is BufferRack)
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
            else if (held is Pump) TickPump(on, press, cell);
            else if (held is Bin) TickBin(on, press, cell);
            else if (held is Turner) TickTurner(on, press, cell);
            else if (held is Inspector) TickInspector(on, press, cell);
            else if (held is Feeder) TickFeeder(on, press, cell);
            else if (held is SenseBox) TickSense(on, press, cell);
            else if (held is GlassPlant) TickPlant(on, press, cell);
            else if (held is Gear) TickGear(on, press, cell);
            else if (held is Checker) TickChecker(on, press, cell);
            else if (held is Sorter) TickSorter(on, press, cell);
            else if (held is Oval) TickOval(on, press, cell);
            else if (held is BufferRack) TickRack(on, press, cell);
            else if (held is Vat) TickVat(on, press, cell);
            else if (held is Crossover) TickCross(on, press, cell);
            else if (held is LiftStation l) ShowLiftCells(on, cell, l.kind, game.CanMove(l, cell, Rotation), l.old);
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
            var moved = game.Move(held, cell, Rotation, held is Machine ? Aside : null);
            if (moved == null) return;
            if (moveOnce) { SetMode(BuildMode.Select); game.hud.ShowCard(moved, false); }
            else SetMode(BuildMode.Move);
        }

        // ---------- Máquinas ----------

        void TickMachine(bool on, bool press, Vector2Int cell)
        {
            machineGhost.SetActive(on);
            if (!on) return;
            string floor = game.FloorNo(Placing, cell, Rotation);
            HoverText = floor ?? "";
            bool ok = floor == null && game.CanPlace(cell, Rotation, Placing);
            machineGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            footprint.sharedMaterial = Mats.Ghost(!ok || game.Money < Placing.Cost ? bad : game.Tight(Placing.Cost) != null ? path1 : good);
            if (press) game.PlaceMachine(Placing, cell, Rotation, Aside);
        }

        void Remove(Entity e) => game.RemoveEntity(e);
    }
}
