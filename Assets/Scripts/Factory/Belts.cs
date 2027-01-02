using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Percurso dentro de uma célula: reta, ou curva à volta do canto.</summary>
    public static class BeltPath
    {
        public const float Top = 0.45f;

        public static void Eval(int inDir, int outDir, float t, bool throughCenter, out Vector3 pos, out Quaternion rot)
        {
            Vector3 a = Dir.World(inDir), b = Dir.World(outDir);
            if (inDir == outDir)
            {
                pos = a * (t - 0.5f);
                rot = Dir.Yaw(inDir);
                return;
            }
            if (throughCenter)
            {
                // Vai a direito até ao meio, onde se sabe a saída, e daí sai para o lado sem dar um canto vivo.
                if (t < 0.5f) { pos = a * (t - 0.5f); rot = Dir.Yaw(inDir); return; }
                float u = 2 * t - 1;
                pos = a * (0.15f * u * (1 - u) * (1 - u)) + b * (0.5f * u * u * (2 - u));
                rot = Quaternion.Slerp(Dir.Yaw(inDir), Dir.Yaw(outDir), Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.1f, 1, u)));
                return;
            }
            float ang = t * Mathf.PI * 0.5f;
            Vector3 corner = (b - a) * 0.5f;
            pos = corner - b * (0.5f * Mathf.Cos(ang)) + a * (0.5f * Mathf.Sin(ang));
            rot = Quaternion.Slerp(Dir.Yaw(inDir), Dir.Yaw(outDir), t);
        }
    }

    public sealed class Belt : Entity
    {
        /// <summary>O preço do tapete simples, que é o do começo.</summary>
        public static int Price => Balance.BeltPrice(ConveyorKind.Atual);
        public readonly Vector2Int cell;
        /// <summary>Um bit por cada direção de saída. Mais do que uma faz um divisor.</summary>
        public int outs;
        public PartItem occupant;
        public int nextOut;
        int builtKey = -1;
        /// <summary>O número do grupo, ou zero.</summary>
        public int group;
        /// <summary>De que lados chegam peças, um bit por direção.</summary>
        public int Ins { get; private set; }
        /// <summary>Por onde a peça entra e por onde sai, quando é uma célula só de passagem.</summary>
        public int From { get; private set; }
        public int To { get; private set; }
        /// <summary>Faz parte de um tapete realista, ou é um cruzamento deles: o modelo é de BeltRuns.</summary>
        public bool InRun { get; private set; }
        public bool Crossing { get; private set; }

        /// <summary>Tapete oferecido pelo jogo: apagá-lo não dá dinheiro.</summary>
        public bool free;
        public override int Refund => Worth(kind, resist, free) + Balance.BeltHeight(FactoryGrid.Deck(cell), climb) + (gauge != 0 ? Balance.GaugePrice : 0) + (Sense != null ? Sense.Price(Sense.kind) : 0);
        /// <summary>O que se recebe por uma célula. Da que foi oferecida só conta o que se lhe acrescentou.</summary>
        public static int Worth(ConveyorKind kind, int resist, bool free) => Mathf.Max(0, Balance.BeltPrice(kind) + Balance.BeltResistPrice(resist) - (free ? Price : 0));
        public bool IsSplitter => (outs & (outs - 1)) != 0;

        /// <summary>Numa subida ou descida, que célula é dela (ver Climb). Zero num tapete plano.</summary>
        public readonly int climb;
        public readonly Climb ramp;

        public Belt(Vector2Int c, Transform parent, int climb = 0)
        {
            cell = c;
            cells.Add(c);
            if (climb != 0)
            {
                this.climb = climb;
                ramp = new Climb(climb);
                cells.Add(FactoryGrid.Up(c, 1));
                outs = 1 << ramp.dir;
            }
            go = new GameObject("Tapete " + c.x + "," + c.y);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(c);
            go.layer = FactoryGrid.Layer(FactoryGrid.Level(c));
        }

        /// <summary>A célula para onde se sai daqui nesta direção: no cimo de uma subida já é a altura de cima.</summary>
        public Vector2Int Ahead(int d) => FactoryGrid.Up(cell + Dir.Cell(d), climb != 0 && !ramp.down && ramp.Top && d == ramp.dir ? 1 : 0);
        /// <summary>A célula de onde vem quem chega aqui a andar nesta direção.</summary>
        public Vector2Int Behind(int d) => FactoryGrid.Up(cell - Dir.Cell(d), High(d) ? 1 : 0);
        /// <summary>A célula por onde se entra: no princípio de uma descida é a de cima.</summary>
        Vector2Int Door(int d) => FactoryGrid.Up(cell, High(d) ? 1 : 0);
        bool High(int d) => climb != 0 && ramp.down && ramp.Top && d == ramp.dir;
        /// <summary>Entrega peças a esta célula, a andar nesta direção?</summary>
        public bool Gives(Vector2Int c, int d) => HasOut(d) && Ahead(d) == c;
        /// <summary>O tapete que entrega a este por este lado, ou null.</summary>
        public Belt Feeder(FactoryGrid grid, int d) => (climb == 0 || d == ramp.dir) && grid[Behind(d)] is Belt b && b.Gives(Door(d), d) ? b : null;
        /// <summary>Uma subida não pode ser de rolos nem de rodinhas: as peças escorregavam para trás. Leva tela de borracha.</summary>
        public static ConveyorKind Climbing(ConveyorKind k) => BeltRules.Queues(k) ? ConveyorKind.Borracha : k;

        /// <summary>Variante do tapete e, quando ele vira, a maneira de virar.</summary>
        public ConveyorKind kind;
        public CornerKind corner;
        /// <summary>Nível, de 0 a 2. Cada um anda mais depressa do que o anterior.</summary>
        public int level;
        /// <summary>O cursor da velocidade, em percentagem do máximo. Zero, como nas fábricas antigas, é o normal.</summary>
        public int pace;
        public int Pace => pace == 0 ? Balance.NewPace : pace;
        /// <summary>Nível de resistência, de 0 a 2.</summary>
        public int resist;
        /// <summary>Desgaste de 0 a 1, dias com um erro por corrigir, e segundos que faltam para ficar reparado.</summary>
        public float wear, fault, broken;
        /// <summary>Os erros que o estão a gastar, para BeltCare.</summary>
        public int cause;
        internal int stuck;
        /// <summary>Contas de desgaste em que ainda valem as últimas peças pesadas ou quentes: entre uma e a outra o tapete pode ficar vazio.</summary>
        internal int rough;
        internal PartItem seen;
        /// <summary>Células por segundo, com o cursor e o desgaste. O normal do cursor dá a velocidade do nível.</summary>
        public float Speed => broken > 0 ? 0 : FullSpeed * Balance.WearSpeed(Balance.WearState(wear));
        /// <summary>A que andaria se estivesse novo.</summary>
        public float FullSpeed => Balance.BeltSpeed(kind, level) * Pace / Balance.NewPace;

        /// <summary>O lado onde tem um ecrã, a contar de 1, ou zero.</summary>
        public int gauge;
        public Gauge Gauge { get; private set; }
        /// <summary>Acerta o ecrã com o tapete à volta. Falso se ele deixou de ter onde ficar, e saiu.</summary>
        internal bool FitGauge(FactoryGrid grid)
        {
            bool kept = true;
            if (gauge != 0 && Gauge.Refuse(grid, this, gauge - 1) != null)
            {
                int other = gauge + 1 & 3;
                kept = Gauge.Refuse(grid, this, other) == null;
                gauge = kept ? other + 1 : 0;
            }
            if (gauge == 0)
            {
                if (Gauge != null) Kit.DestroyTree(Gauge.Root.gameObject);
                Gauge = null;
                return kept;
            }
            Gauge ??= new Gauge(this);
            Gauge.Put(gauge - 1, Gauge.SlideOf(grid, this, gauge - 1));
            return true;
        }

        /// <summary>O laser, o contador ou a câmara que tem ao lado, ou null.</summary>
        public Sense Sense { get; private set; }
        internal void Hang(Sense s) => (Sense = s).Sit(this);
        internal void Unhang() { if (Sense == null) return; Kit.DestroyTree(Sense.Root.gameObject); Sense = null; }
        /// <summary>Falso se deixou de ter onde ficar. Se só um dos lados serve, muda para ele.</summary>
        internal bool FitSense(FactoryGrid grid)
        {
            if (Sense.Refuse(grid, this, Sense.side, Sense.kind) == null) return true;
            int other = Sense.side + 1 & 3;
            if (Sense.Refuse(grid, this, other, Sense.kind) != null) return false;
            Sense.side = other;
            Sense.Sit(this);
            return true;
        }

        /// <summary>Largura, faixa e direções, num número que BeltLanes lê. Zero é um tapete de uma célula.</summary>
        public int lanes;
        public int Wide => lanes == 0 ? 1 : lanes & 3;
        public int Lane => lanes >> 2 & 3;
        public int Side => (lanes & 16) != 0 ? 1 : -1;
        public int A => lanes >> 5 & 3;
        public int B => lanes >> 7 & 3;
        /// <summary>A fila do tapete largo em que está, e o sítio na curva. Null num tapete estreito.</summary>
        public BeltLanes.Row row;
        public BeltLanes.Bend bend;

        public override bool Takes(PartItem item) => BeltRules.Takes(kind, item.Shape) && TooTall(item) == null;
        /// <summary>Porque é que esta peça não passa por baixo da ponte que está por cima desta célula, ou null.</summary>
        internal string TooTall(PartItem i) => Low(i) ?? Under(i);
        string Low(PartItem i) => i.HalfHeight * 2 > FactoryGrid.DeckClear && Game.I.grid.Raised > 0 && Game.I.grid[FactoryGrid.Up(cells[cells.Count - 1], 1)] != null
            ? $"a peça tem {Measures.Cm(i.HalfHeight * 2 / PartItem.Scale)} de altura, e por baixo do tapete de cima passam {Measures.Cm(Mathf.Floor(FactoryGrid.DeckClear / PartItem.Scale * 100) / 100)}" : null;
        string Under(PartItem i) => Game.I.grid.Over(FactoryGrid.Ground(cell)) is Crossover over && i.HalfHeight * 2 > over.Under(FactoryGrid.Deck(cell))
            ? $"a peça tem {Measures.Cm(i.HalfHeight * 2 / PartItem.Scale)} de altura, e por baixo {(over.Hops ? "do mini elevador" : "da ponte")} passam {Measures.Cm(Mathf.Round(over.Under(FactoryGrid.Deck(cell)) / PartItem.Scale * 100) / 100)}" : null;
        long refusedAt = -1000;
        string refused;
        bool told;
        /// <summary>Porque é que está a recusar a peça que tem à porta, ou null.</summary>
        public string Refusing => Game.I.Steps - refusedAt < 100 ? refused : null;
        /// <summary>Uma peça ficou à porta. O motivo diz-se uma vez, e depois fica no cartão.</summary>
        public override void Refuse(PartItem item)
        {
            if (Game.I.Steps - refusedAt >= 100 || refused == null) refused = TooTall(item) ?? BeltRules.Refuses(kind, item.Shape);
            refusedAt = Game.I.Steps;
            if (told || refused == null) return;
            told = true;
            Game.I.hud.Toast(TooTall(item) != null ? $"Uma peça parou antes de passar por baixo: {refused}." : $"Uma peça parou antes do tapete \"{Conveyor.Names[(int)kind]}\": {refused}.", true);
        }
        internal void Forget() => (told, refused, refusedAt, rough, cause) = (false, null, -1000, 0, 0);
        /// <summary>Mecanismo do canto, ou null se a peça segue a tela.</summary>
        public CornerDevice Device { get; private set; }
        int deviceIn;
        /// <summary>Peça que está mesmo em cima desta célula.</summary>
        public PartItem inside;
        /// <summary>O tapete inteiro de que esta célula faz parte: anda e para de uma vez.</summary>
        public BeltLine line;
        /// <summary>As peças que estão em cima desta célula, a da frente primeiro.</summary>
        internal readonly List<Rider> on = new List<Rider>();
        /// <summary>Até este passo do jogo as peças daqui não avançam: um braço está a tirar uma do meio delas.</summary>
        internal long waits = -1;
        internal override IEnumerable<PartItem> Pieces { get { foreach (var r in on) yield return r.item; if (inside != null) yield return inside; } }
        /// <summary>Num tapete que junta peças: a célula a seguir, onde esta começa no modelo, e quanto ela mede nele.</summary>
        internal Belt after;
        internal float from, run = 1;
        /// <summary>As peças encostam umas às outras, e pode haver mais do que uma por célula.</summary>
        public bool Queues => line != null && line.queue;
        internal bool Turns => bend != null || From != To;
        /// <summary>Quanto a peça anda nesta célula, em metros.</summary>
        internal float Path => Turns ? Mathf.PI / 4 : 1;
        internal float Radius => !Turns ? 0 : bend != null ? bend.count / 2f : 0.5f;
        /// <summary>O tapete inteiro está parado porque a peça da ponta não tem saída, ou porque avariou.</summary>
        public bool Halted => line != null && line.halted;
        /// <summary>Os tapetes que não fazem parte de um modelo inteiro andam e param sozinhos.</summary>
        internal void Show(float time)
        {
            if (off || InRun || Crossing) return;
            Still(Halted);
            if (!Halted) Spin(Speed * time);
        }
        readonly List<Spinner> spin = new List<Spinner>();

        public CornerDevice DeviceFrom(int dir) => dir == deviceIn ? Device : null;

        /// <summary>Roda os rolos e mexe o mecanismo do canto. p = onde vai a peça que está dentro, ou -1.</summary>
        /// <summary>Roda os rolos. É só para se ver: basta uma vez por imagem.</summary>
        public void Spin(float move)
        {
            foreach (var s in spin)
            {
                s.angle = Mathf.Repeat(s.angle + move * s.degrees, 360);
                s.t.localRotation = s.rest * Quaternion.AngleAxis(s.angle, Vector3.right);
            }
        }

        /// <summary>Mexe o mecanismo do canto. O sítio onde ele vai decide quando entra outra peça.</summary>
        public void Animate(float dt, float p)
        {
            var item = inside ?? occupant;
            float along = 0.3f, across = 0.3f;
            if (item != null) item.Halves(out along, out across);
            Device.Animate(dt, item != null, inside != null ? p : -1, along, across);
        }

        bool still;
        /// <summary>Um tapete desligado usa uma cópia da tela que não anda.</summary>
        public void Still(bool on)
        {
            if (still == on) return;
            still = on;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var m = BeltSystem.Stopped(r.sharedMaterial, on);
                if (m) r.sharedMaterial = m;
            }
        }

        public bool HasOut(int d) => (outs & (1 << d)) != 0;
        public int SingleOut { get { for (int d = 0; d < 4; d++) if (outs == 1 << d) return d; return -1; } }

        // Não aceita peças que venham de frente contra uma das suas saídas.
        public override bool IsInput(Vector2Int c, int dir) => climb == 0 ? !HasOut(Dir.Opposite(dir)) : dir == ramp.dir && c == Door(dir);
        // Um tapete parado não recebe peças, e um que as junta recebe enquanto houver lugar. Num canto com mecanismo só entra outra peça depois de ele voltar à posição de receber.
        public override bool CanEnter(Vector2Int c, int dir) => occupant == null && !Halted && IsInput(c, dir) && (Device == null || inside == null && Device.Ready) && (!Queues || Game.I.belts.Room(this, null));
        public override bool HasRoom(PartItem item, Vector2Int c, int dir) => Queues ? occupant == null && !Halted && IsInput(c, dir) && Game.I.belts.Room(this, item) : CanEnter(c, dir);
        public override void Reserve(PartItem item, Vector2Int c) => occupant = item;
        public override void Unreserve(PartItem item) { if (occupant == item) occupant = null; }
        public override void Enter(PartItem item, Vector2Int c, int dir, float overshoot) => Game.I.belts.Ride(item, this, dir, overshoot);
        public override void OnRemoved() => Game.I.belts.DropFrom(this);
        internal override void Pack(List<Moving> to) { foreach (var r in on) to.Add(new Moving { item = r.item, a = r.inDir, b = r.outDir, x = r.t, at = r.item.offset }); }
        internal override void Unpack(Moving f) => Game.I.belts.Restore(this, f);
        internal override void Rejoin() => Game.I.belts.Rejoin(this);

        public void Rebuild(FactoryGrid grid)
        {
            int ins = 0;
            for (int d = 0; d < 4; d++)
            {
                if (climb != 0 && d != ramp.dir) continue;
                var e = grid[Behind(d)];
                if (e is Belt near) { if (near.Gives(Door(d), d)) ins |= 1 << d; }
                else if (e is IEmitter m && m.EmitsTo(cell, d)) ins |= 1 << d;
            }
            int key = ins | outs << 4 | (int)kind << 8 | (int)corner << 12 | level << 16 | (lanes != 0 ? 1 << 18 : 0);
            if (key == builtKey) return;
            builtKey = key;
            Ins = ins;
            InRun = Crossing = false;
            still = false;
            for (int i = go.transform.childCount - 1; i >= 0; i--) if (go.transform.GetChild(i) is var part && part != Gauge?.Root && part != Sense?.Root) Kit.DestroyTree(go.transform.GetChild(i).gameObject);
            spin.Clear();
            Device = null;
            int a = Only(ins), b = Only(outs);
            // Divisores e junções têm todos a mesma placa com setas.
            if (a == -2 || b == -2 || (a >= 0 && b == Dir.Opposite(a)))
            {
                Crossing = RealBelt.Has(kind);
                if (!Crossing) BeltModel.Create(ins, outs, go.transform);
                return;
            }
            bool stop = b < 0 && a >= 0;
            if (a < 0) a = b >= 0 ? b : 1;
            if (b < 0) b = a;
            var surface = BeltSystem.Surface(kind, level);
            if (a != b && corner != CornerKind.Curva && lanes == 0 && FactoryGrid.Deck(cell) == 0)
            {
                deviceIn = a;
                Device = CornerDevice.Make(corner, a, b, go.transform, surface ? surface : BeltSystem.Surface(kind, level, true));
            }
            else if (RealBelt.Has(kind)) (InRun, From, To) = (true, a, b);
            else
            {
                Conveyor.Build(kind, a, b, go.transform, surface, spin);
                if (stop) new Kit().At(Dir.World(b) * 0.46f + Vector3.up * (BeltPath.Top + 0.06f), Dir.Yaw(b)).Box(Vector3.zero, new Vector3(0.8f, 0.16f, 0.06f), Pal.Red, 0.02f).Build("Batente", go.transform);
            }
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
        }

        /// <summary>De onde vem e para onde vai, se é só de passagem.</summary>
        public bool Way(out int from, out int to)
        {
            (from, to) = (Only(Ins), Only(outs));
            if (from == -2 || to == -2 || from < 0 && to < 0 || from >= 0 && to == Dir.Opposite(from)) return false;
            if (from < 0) from = to;
            if (to < 0) to = from;
            return true;
        }

        /// <summary>A única direção marcada, -1 se não há nenhuma, -2 se há várias.</summary>
        static int Only(int mask)
        {
            if (mask == 0) return -1;
            for (int d = 0; d < 4; d++) if (mask == 1 << d) return d;
            return -2;
        }
    }

    /// <summary>Entidades que largam peças em tapetes.</summary>
    public interface IEmitter { bool EmitsTo(Vector2Int cell, int dir); }

    /// <summary>Uma peça em cima de um tapete.</summary>
    sealed class Rider
    {
        public PartItem item;
        public Belt belt;
        public int inDir, outDir;
        public float t;
        public Entity next;
        /// <summary>Não andou neste passo.</summary>
        public bool still;
        /// <summary>Onde a peça foi posta da última vez, para não a pôr outra vez no mesmo sítio.</summary>
        internal (float t, int inDir, int outDir, int fit) put = (-1, 0, 0, 0);
        /// <summary>Já andou, mas a peça ainda não foi posta no sítio.</summary>
        internal bool late;
    }

    /// <summary>Move as peças pelos tapetes, sem física. Cada célula leva uma peça de cada vez, menos nos tapetes que as juntam em fila.</summary>
    public sealed class BeltSystem
    {
        readonly FactoryGrid grid;
        readonly List<Rider> riders = new List<Rider>();
        static readonly Dictionary<(ConveyorKind kind, int level), Material> surfaces = new Dictionary<(ConveyorKind kind, int level), Material>();

        /// <summary>Tela de uma variante num nível, igual para todas as células, ou null se ela só tem rolos. Com always, dá-lhe uma de borracha.</summary>
        public static Material Surface(ConveyorKind k, int level = 0, bool always = false)
        {
            string name = Conveyor.SurfaceMaterial(k);
            if (name == null && !always) return null;
            if (!surfaces.TryGetValue((k, level), out var m) || !m) surfaces[(k, level)] = m = name == null || name == "Belt" ? new Material(Mats.Belt) : Mats.Copy(name);
            return m;
        }

        static readonly Dictionary<Material, Material> stopped = new Dictionary<Material, Material>();
        /// <summary>A cópia parada desta tela, ou a que anda a partir da cópia. Null se não é uma tela.</summary>
        public static Material Stopped(Material m, bool on)
        {
            if (!on) { foreach (var p in stopped) if (p.Value == m) return p.Key; return null; }
            if (!m || !surfaces.ContainsValue(m)) return null;
            if (!stopped.TryGetValue(m, out var s) || !s) stopped[m] = s = new Material(m);
            return s;
        }

        readonly BeltRuns runs;
        public BeltRuns Runs => runs;
        public BeltSystem(FactoryGrid g) { grid = g; runs = new BeltRuns(g); }
        public int Count => riders.Count;

        public void Ride(PartItem item, Belt belt, int dir, float t)
        {
            if (belt.removed) { item.Destroy(); return; }
            // Num canto que não a roda, a peça fica como estava e é o caminho que muda: a forma passa logo a ser a que vai sair de lado.
            if (belt.DeviceFrom(dir) is CornerDevice { Spins: false } dev) item.Settle(-dev.Side);
            belt.inside = item;
            if (!belt.Queues) belt.occupant = item;
            else if (belt.occupant == item) belt.occupant = null;
            FactoryGrid.Paint(item.t.gameObject, FactoryGrid.Level(belt.cell));
            var r = new Rider { item = item, belt = belt, inDir = dir, outDir = -1, t = Mathf.Min(t, 0.4f) };
            item.t.localScale = Vector3.one * PartItem.Scale;
            riders.Add(r);
            belt.on.Add(r);
            belt.Gauge?.Pass();
            belt.Sense?.Pass(item);
            Place(r);
        }

        /// <summary>Uma peça gravada volta ao ponto do tapete onde ia.</summary>
        internal void Restore(Belt belt, Moving f)
        {
            var r = new Rider { item = f.item, belt = belt, inDir = f.a & 3, outDir = f.b < 0 ? -1 : f.b & 3, t = Mathf.Clamp(f.x, 0, 0.9999f) };
            f.item.offset = f.at;
            belt.inside = f.item;
            if (!belt.Queues && r.outDir < 0) belt.occupant = f.item;
            riders.Add(r);
            belt.on.Add(r);
        }

        /// <summary>As que já tinham saída voltam a marcar lugar, e todas se põem no sítio.</summary>
        internal void Rejoin(Belt belt)
        {
            foreach (var r in belt.on)
            {
                if (r.outDir >= 0 && (r.next = Entity.Hold(r.item, belt.Ahead(r.outDir), r.outDir)) == null)
                {
                    r.outDir = -1;
                    if (!belt.Queues) belt.occupant = r.item;
                }
                Put(r);
            }
        }

        /// <summary>Onde esta peça está e para onde vai, em metros por segundo. Falso se já não está neste tapete.</summary>
        internal bool Where(Belt b, PartItem item, out Vector3 at, out Quaternion turn, out Vector3 going)
        {
            var r = b.on.Find(o => o.item == item);
            (at, turn, going) = (default, Quaternion.identity, default);
            if (r == null) return false;
            Pose(r, out at, out turn);
            if (r.still || b.off || b.Halted) return true;
            float was = r.t;
            r.t = was < 0.98f ? was + 0.02f : was - 0.02f;
            Pose(r, out var then, out _);
            going = (then - at) / (r.t - was) * b.Speed;
            r.t = was;
            return true;
        }

        /// <summary>As peças deste tapete perto de um sítio: onde estão e como se mexem, por cada célula que ele anda.</summary>
        internal static void Loads(Belt b, Vector3 near, List<RealSwivel.Load> to, bool mine = false)
        {
            foreach (var r in b.on)
            {
                Pose(r, out var p, out var q);
                if (Mathf.Abs(p.x - near.x) + Mathf.Abs(p.z - near.z) > 1.7f) continue;
                var size = r.item.Shape.size * (PartItem.Scale / 2);
                var l = new RealSwivel.Load { at = p, yaw = q.eulerAngles.y, halfX = size.x, halfZ = size.z, exit = mine ? r.outDir + 1 : 0 };
                if (!r.still && !b.off && !b.Halted)
                {
                    const float step = 0.01f;
                    float was = r.t, way = was < 1 - step ? step : -step;
                    r.t = was + way;
                    Pose(r, out var then, out var turned);
                    r.t = was;
                    l.go = (then - p) / way;
                    l.spin = Mathf.DeltaAngle(l.yaw, turned.eulerAngles.y) * Mathf.Deg2Rad / way;
                }
                to.Add(l);
            }
        }

        /// <summary>Um braço tira esta peça do tapete, que continua a andar. O lugar que ela já tinha à frente fica livre.</summary>
        internal bool Take(Belt b, PartItem item)
        {
            var r = b.on.Find(o => o.item == item);
            if (r == null) return false;
            if (r.outDir >= 0) r.next?.Unreserve(item);
            Off(r);
            if (b.occupant == item) b.occupant = null;
            riders.Remove(r);
            // Longe da vista, a peça pode ainda não ter sido posta no sítio.
            Pose(r, out var p, out var q);
            item.t.SetPositionAndRotation(p, q);
            return true;
        }

        /// <summary>Tira estas peças dos tapetes, para sempre. As que não estão num tapete ficam. Devolve quantas saíram.</summary>
        public int Clear(ICollection<PartItem> items)
        {
            var all = new HashSet<PartItem>(items);
            int gone = 0;
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var r = riders[i];
                if (!all.Contains(r.item)) continue;
                r.next?.Unreserve(r.item);
                var b = r.belt;
                Off(r);
                if (b.occupant == r.item) b.occupant = null;
                r.item.Destroy();
                riders.RemoveAt(i);
                gone++;
            }
            return gone;
        }

        public bool Holds(PartItem item) => riders.Exists(r => r.item == item);

        public void DropFrom(Belt b)
        {
            for (int i = riders.Count - 1; i >= 0; i--)
            {
                var r = riders[i];
                if (r.belt != b) continue;
                r.next?.Unreserve(r.item);
                Off(r);
                r.item.Destroy();
                riders.RemoveAt(i);
            }
        }

        public void Tick(float dt)
        {
            // Os tapetes inteiros contam para o desgaste e para as avarias.
            if (runs.Dirty) runs.Fit();
            Halt();
            // Quem muda de tapete passa para o fim da lista e já andou neste passo: só conta no próximo.
            int count = riders.Count;
            for (int i = 0; i < count; i++)
            {
                var r = riders[i];
                if (r.belt.off && r.outDir < 0 || r.belt.waits >= Game.I.Steps) { r.still = true; continue; }
                if (r.belt.Queues) { if (!Flow(r, dt)) { riders.RemoveAt(i--); count--; } continue; }
                var dev = r.belt.DeviceFrom(r.inDir);
                float wait = Wait(r), was = r.t;
                bool stop = r.belt.Halted, back = false;
                if (!stop) r.t += dev != null ? dt / dev.Duration * r.belt.Speed / CornerDevice.Speed : r.belt.Speed * dt;

                // O destino foi apagado a meio do caminho: volta a esperar no centro.
                if (r.outDir >= 0 && r.next.removed)
                {
                    if (r.belt.occupant != null) { Off(r); r.item.Destroy(); riders.RemoveAt(i--); count--; continue; }
                    r.belt.occupant = r.item;
                    r.outDir = -1;
                    r.t = was = wait;
                    back = true;
                }

                // Parado o tapete, nada do que leva em cima se mexe.
                r.still = stop;
                if (stop) { if (back) Place(r); continue; }

                if (r.outDir < 0 && r.t >= wait && !ChooseExit(r))
                {
                    Moments++;
                    if (r.t - wait > 1e-4f && !Leaves(r)) Slips++;
                    // Um tapete que juntava peças e mudou de tipo pode ter alguma já passada do meio: não volta atrás.
                    r.t = Mathf.Max(wait, was);
                    r.still = r.t == was;
                }

                if (r.outDir >= 0 && r.t >= 1)
                {
                    riders.RemoveAt(i--);
                    count--;
                    r.item.offset = Vector3.zero;
                    Off(r);
                    if (dev != null) Leave(r, dev);
                    if (dev == null || !(r.next is Belt)) r.item.twist = 0;
                    r.next.Enter(r.item, r.belt.Ahead(r.outDir), r.outDir, r.t - 1);
                    continue;
                }
                Place(r);
            }

            // Só os cantos com mecanismo precisam de saber por onde vão as peças.
            progress.Clear();
            foreach (var e in grid.entities)
                if (e is Belt b && b.Device != null)
                {
                    if (progress.Count == 0) foreach (var r in riders) progress[r.belt] = r.t;
                    b.Animate(dt * b.Speed / CornerDevice.Speed, progress.TryGetValue(b, out float p) ? p : -1);
                }
        }

        /// <summary>Onde a peça espera por uma saída.</summary>
        static float Wait(Rider r) => r.belt.DeviceFrom(r.inDir) is CornerDevice dev ? dev.Handoff : 0.5f;

        /// <summary>Para os ensaios: passos em que uma peça esperou, e os que esperou a meio de um tapete que continuava a andar.</summary>
        internal int Moments, Slips;
        readonly List<Rider> fronts = new List<Rider>();

        /// <summary>
        /// Um tapete para inteiro quando a peça da ponta não tem saída, e quem está atrás dele para quando lá chega: pode ficar tudo parado em cadeia.
        /// Faz-se de novo a cada passo, a partir de tudo a andar, para um tapete nunca ficar parado por causa de si próprio.
        /// </summary>
        void Halt()
        {
            // Num tapete que junta peças cada uma para por si: só para inteiro se avariar.
            foreach (var l in runs.Lines) l.halted = l.first.broken > 0;
            fronts.Clear();
            foreach (var r in riders)
            {
                if (r.belt.off || r.belt.line == null || r.belt.line.halted || r.belt.line.queue) continue;
                if (r.outDir >= 0 ? !r.next.removed && r.next is Belt n && n.line != r.belt.line : r.t >= Wait(r) && Leaves(r)) fronts.Add(r);
            }
            for (bool more = true; more;)
            {
                more = false;
                for (int i = fronts.Count - 1; i >= 0; i--)
                {
                    var r = fronts[i];
                    if (!r.belt.line.halted)
                    {
                        // A meio da passagem para um tapete parado, a peça espera entre os dois.
                        if (r.outDir >= 0 ? !r.next.off && !((Belt)r.next).Halted : Exit(r) >= 0) continue;
                        r.belt.line.halted = more = true;
                    }
                    fronts.RemoveAt(i);
                }
            }
        }

        /// <summary>A peça está na ponta: dali não continua no mesmo tapete.</summary>
        bool Leaves(Rider r)
        {
            for (int d = 0; d < 4; d++) if (r.belt.HasOut(d) && grid[r.belt.Ahead(d)] is Belt n && n.line == r.belt.line) return false;
            return true;
        }

        /// <summary>O que se vê a andar nos tapetes, uma vez por imagem, com o tempo de jogo que passou.</summary>
        public void Show(float time)
        {
            runs.Show(time);
            foreach (var r in riders) if (r.late && Crowd.Sight(FactoryGrid.World(r.belt.cell) + Vector3.up, 3) < float.MaxValue) Put(r);
            foreach (var e in grid.entities) if (e is Belt { Gauge: Gauge screen }) screen.Show();
            if (time <= 0) return;
            foreach (var s in surfaces)
                if (s.Value) s.Value.SetTextureOffset("_BaseMap", new Vector2(0, Mathf.Repeat(s.Value.GetTextureOffset("_BaseMap").y - Balance.BeltSpeed(s.Key.kind, s.Key.level) * time, 1)));
            foreach (var e in grid.entities) if (e is Belt b) b.Show(time);
        }

        readonly Dictionary<Belt, float> progress = new Dictionary<Belt, float>();

        static void Off(Rider r)
        {
            if (r.late) Put(r);
            var on = r.belt.on;
            on.Remove(r);
            if (r.belt.inside == r.item) r.belt.inside = on.Count > 0 ? on[on.Count - 1].item : null;
        }

        /// <summary>Quanto a peça fica virada em relação ao tapete por onde sai de um canto com mecanismo, e quanto fica fora do meio dele.</summary>
        static float Leaving(PartItem item, CornerDevice dev, out Vector3 aside)
        {
            item.Halves(out float along, out float across);
            dev.Pose(1, along, across, out aside, out var turn);
            aside -= Dir.World(dev.Out) * 0.5f;
            aside.y = 0;
            return Mathf.DeltaAngle(dev.Out * 90, turn.eulerAngles.y + item.twist);
        }

        /// <summary>A peça sai do canto tal como lá estava: nem se endireita nem salta para o meio do tapete seguinte.</summary>
        static void Leave(Rider r, CornerDevice dev)
        {
            r.item.twist = Leaving(r.item, dev, out var aside);
            if (r.next is Belt || r.next is Machine) r.item.offset = aside;
            // Uma peça gravada a meio do canto por uma versão de antes ainda traz a volta por fazer.
            r.item.Settle(Mathf.RoundToInt(r.item.twist / 90));
        }

        // ---------- Peças em fila ----------

        /// <summary>Folga entre duas peças encostadas.</summary>
        const float Touch = 0.01f;

        /// <summary>O comprimento que cada curva faz perder a uma fila, por os cantos de dentro das peças se tocarem primeiro.</summary>
        static float Lost(Belt b, float half, float wide)
        {
            float r = b.Radius;
            return r == 0 ? 0 : 2 * Mathf.Max(0, 2 * r * Mathf.Atan(half / Mathf.Max(0.1f, r - wide)) - 2 * half) / (b.bend?.count ?? 1);
        }

        /// <summary>Meio comprimento da peça. A que ainda está a endireitar-se conta pelo lado maior.</summary>
        internal static float Half(PartItem p, out float across)
        {
            p.Halves(out float along, out across);
            if (p.twist != 0) along = across = Mathf.Max(along, across);
            return along;
        }

        /// <summary>A peça que vai à frente, até três células adiante, e a distância pelo caminho. Null se não há.</summary>
        Rider Ahead(Rider r, out float away, out bool turns)
        {
            Belt b = r.belt;
            int i = b.on.IndexOf(r);
            turns = b.Turns;
            away = 0;
            if (i > 0)
            {
                away = (b.on[i - 1].t - r.t) * b.Path;
                return b.on[i - 1];
            }
            int d = b.SingleOut;
            if (d < 0) return null;
            away = (1 - r.t) * b.Path;
            var n = b.after ?? grid[b.Ahead(d)] as Belt;
            for (int k = 0; k < 3 && n != null && n != b; k++, d = n.SingleOut, n = n.after)
            {
                turns |= n.Turns;
                if (n.on.Count == 0) { away += n.Path; continue; }
                var a = n.on[n.on.Count - 1];
                if (n.Device != null || a.inDir != d) return null;
                away += a.t * n.Path;
                return a;
            }
            return null;
        }

        /// <summary>Quanto falta para se tocarem, vistas de cima, com esta peça num certo ponto do caminho.</summary>
        static float Gap(Rider r, float t, PartItem other)
        {
            float was = r.t;
            r.t = t;
            Pose(r, out var p, out var q);
            r.t = was;
            Vector3 x = q * Vector3.right, z = q * Vector3.forward, ox = other.t.right, oz = other.t.forward, d = other.t.position - p;
            Vector3 mine = r.item.Shape.size * (PartItem.Scale / 2), its = other.Shape.size * (PartItem.Scale / 2);
            float gap = -9;
            for (int k = 0; k < 4; k++)
            {
                var axis = k == 0 ? x : k == 1 ? z : k == 2 ? ox : oz;
                float reach = Mathf.Abs(Vector3.Dot(x, axis)) * mine.x + Mathf.Abs(Vector3.Dot(z, axis)) * mine.z + Mathf.Abs(Vector3.Dot(ox, axis)) * its.x + Mathf.Abs(Vector3.Dot(oz, axis)) * its.z;
                gap = Mathf.Max(gap, Mathf.Abs(Vector3.Dot(d, axis)) - reach);
            }
            return gap;
        }

        /// <summary>Até onde a peça vai neste passo sem tocar na da frente.</summary>
        float Forward(Rider r, float step)
        {
            var a = Ahead(r, out float away, out bool turns);
            if (a == null) return r.t + step;
            float need = Half(r.item, out _) + Half(a.item, out _) + Touch, room = (away - need) / r.belt.Path;
            // A direito basta a distância pelo caminho; numa curva os cantos de dentro aproximam-se.
            if (!turns || away > 2 * need + 0.5f) return r.t + Mathf.Min(step, room);
            if (a.late) Put(a);
            float now = Gap(r, r.t, a.item);
            for (int k = 0; k < 4; k++, step /= 2)
            {
                float then = Gap(r, r.t + step, a.item);
                if (then >= Touch || then > now) return r.t + step;
            }
            return r.t;
        }

        /// <summary>
        /// Cabe mais uma peça no princípio desta fila? Mesmo que tudo à frente pare e encoste, ela tem de ficar toda em cima do tapete.
        /// Com a fila a andar, espera-se como nos outros tapetes que a última passe do meio.
        /// </summary>
        internal bool Room(Belt first, PartItem item)
        {
            float wide = 0.3f, mine = item != null ? Half(item, out wide) : 0.3f;
            if (first.on.Count > 0)
            {
                var last = first.on[first.on.Count - 1];
                if (!last.still && last.t < 0.5f) return false;
            }
            float room = mine, load = 0, front = 0, away = 0;
            bool met = false;
            for (var b = first; b != null; b = b.after != first ? b.after : null)
            {
                room += (b.after != null ? b.Path : b.Path / 2) - Lost(b, mine, wide);
                for (int i = b.on.Count - 1; i >= 0; i--)
                {
                    var r = b.on[i];
                    // A última, se está parada, já está encostada: o lugar que se vê é o que há.
                    if (!met && r.still) return away + r.t * b.Path >= Half(r.item, out _) + 2 * mine + Touch;
                    met = true;
                    // A que já vai a sair tem lugar noutro sítio.
                    if (r.outDir >= 0 && !(r.next is Belt n && n.Halted)) continue;
                    front = Half(r.item, out _);
                    load += 2 * front + Touch;
                }
                away += b.Path;
            }
            return load == 0 || room - mine + front >= load + 2 * mine;
        }

        /// <summary>Um passo de uma peça num tapete que as junta: avança até encostar à da frente. Falso se saiu desta célula.</summary>
        bool Flow(Rider r, float dt)
        {
            var b = r.belt;
            // O destino foi apagado a meio do caminho: volta ao meio, se ninguém lhe ocupou o lugar.
            if (r.outDir >= 0 && r.next.removed)
            {
                r.outDir = -1;
                r.next = null;
                if (b.after == null && r.t > 0.5f)
                {
                    float half = Half(r.item, out _), at = 0.5f;
                    if (b.on.Exists(o => o != r && b.on.IndexOf(o) > b.on.IndexOf(r) && (at - o.t) * b.Path < half + Half(o.item, out _))) { Off(r); r.item.Destroy(); return false; }
                    r.t = at;
                }
            }
            float was = r.t;
            if (!b.Halted && !(r.outDir >= 0 && r.next is Belt to && (to.off || to.Halted))) r.t = Mathf.Max(was, Forward(r, b.Speed * dt));
            if (r.outDir < 0 && b.after == null && r.t >= 0.5f && !b.Halted && !ChooseExit(r)) r.t = Mathf.Max(was, 0.5f);
            r.still = r.t - was < 1e-5f;
            if (r.t >= 1 && (r.outDir >= 0 || b.after != null))
            {
                int d = r.outDir >= 0 ? r.outDir : b.SingleOut;
                Off(r);
                r.item.offset = Vector3.zero;
                r.item.twist = 0;
                if (r.outDir >= 0) r.next.Enter(r.item, b.Ahead(d), d, r.t - 1);
                else Ride(r.item, b.after, d, r.t - 1);
                return false;
            }
            Place(r);
            return true;
        }

        /// <summary>A direção por onde a peça pode sair agora, ou -1.</summary>
        int Exit(Rider r)
        {
            // Para saber se cabe, conta virada como vai sair.
            float was = r.item.twist;
            if (was != 0 && r.belt.DeviceFrom(r.inDir) is CornerDevice dev) r.item.twist = Mathf.Round(Leaving(r.item, dev, out _));
            int d = Way(r);
            r.item.twist = was;
            return d;
        }

        int Way(Rider r)
        {
            for (int k = 0; k < 4; k++)
            {
                int d = (r.belt.nextOut + k) & 3;
                if (!r.belt.HasOut(d) || d == Dir.Opposite(r.inDir)) continue;
                var c = r.belt.Ahead(d);
                var e = grid[c];
                if (e == null || e.off || !e.HasRoom(r.item, c, d)) continue;
                // Dentro do mesmo tapete já não se recusa: a peça segue, mas gasta-o mais.
                if (e is Belt low && low.TooTall(r.item) != null || !(e is Belt n && n.kind == r.belt.kind && n.resist >= r.belt.resist) && !e.Takes(r.item, c)) { e.Refuse(r.item, c); continue; }
                return d;
            }
            return -1;
        }

        bool ChooseExit(Rider r)
        {
            int d = Exit(r);
            if (d < 0) return false;
            var c = r.belt.Ahead(d);
            r.next = grid[c];
            r.next.Reserve(r.item, c);
            // Num tapete que junta peças o lugar guardado é o de quem vem a chegar.
            if (!r.belt.Queues) r.belt.occupant = r.belt.on.Find(o => o != r && o.outDir < 0)?.item;
            r.outDir = d;
            r.belt.nextOut = (d + 1) & 3;
            return true;
        }

        /// <summary>Quantas vezes os tapetes mudaram de feitio.</summary>
        internal static int Fits;
        static void Place(Rider r)
        {
            // Com muitas máquinas, a peça só se põe no sítio uma vez por imagem, e só se alguém a vir (Settle).
            if (Crowd.Ready && Crowd.Still && !Crowd.Everything) { r.late = true; return; }
            Put(r);
        }

        static void Put(Rider r)
        {
            r.late = false;
            var now = (r.t, r.inDir, r.outDir, Fits);
            if (r.put == now) return;
            r.put = now;
            Pose(r, out var p, out var q);
            r.item.t.SetPositionAndRotation(p, q);
        }

        static void Pose(Rider r, out Vector3 p, out Quaternion q)
        {
            var dev = r.belt.DeviceFrom(r.inDir);
            if (dev != null)
            {
                r.item.Halves(out float along, out float across);
                dev.Pose(Mathf.Min(r.t, 1), along, across, out var at, out var turn);
                at += r.item.offset * (1 - Mathf.SmoothStep(0, 1, r.t / 0.25f));
                (p, q) = (FactoryGrid.World(r.belt.cell) + at + Vector3.up * (BeltPath.Top + r.item.HalfHeight), turn * Quaternion.Euler(0, r.item.twist, 0));
                return;
            }
            int single = r.belt.SingleOut;
            int o = r.outDir >= 0 ? r.outDir : single >= 0 && single != Dir.Opposite(r.inDir) ? single : r.inDir;
            BeltPath.Eval(r.inDir, o, r.t, single < 0, out p, out q);
            if (r.belt.bend != null && r.inDir == r.belt.A && o == r.belt.B)
            {
                r.belt.bend.Eval(r.t, out p, out q);
                p -= FactoryGrid.World(r.belt.cell);
            }
            p += r.item.offset * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.15f, 0.45f, r.t)));
            var way = q;
            if (r.item.twist != 0) q *= Quaternion.Euler(0, r.item.twist * (1 - Mathf.SmoothStep(0, 1, r.t / 0.9f)), 0);
            if (Game.I.grid.Ramps > 0 && Slopes(r, o, way, ref p, ref q)) return;
            p += FactoryGrid.World(r.belt.cell) + Vector3.up * (BeltPath.Top + r.item.HalfHeight);
        }

        /// <summary>
        /// Numa subida, e ao entrar e ao sair dela, a peça assenta nas duas pontas e inclina-se; na dobra de cima fica pousada na aresta.
        /// Falso se esta peça está toda numa parte plana.
        /// </summary>
        static bool Slopes(Rider r, int o, Quaternion way, ref Vector3 p, ref Quaternion q)
        {
            var b = r.belt;
            r.item.Halves(out float half, out _);
            float before = 0, after = 0;
            if (b.climb != 0) half /= Climb.Stretch;
            else
            {
                var grid = Game.I.grid;
                if (r.t < half && b.Feeder(grid, r.inDir) is Belt f && f.climb != 0) before = f.ramp.Slope;
                if (r.t > 1 - half && grid[b.Ahead(o)] is Belt n && n.climb != 0 && n.IsInput(b.Ahead(o), o)) after = n.ramp.Slope;
                if (before == 0 && after == 0) return false;
            }
            float High(float x) => b.climb == 0 ? x < 0 ? before * x : x > 1 ? after * (x - 1) : 0
                : b.ramp.At(b.ramp.First ? Mathf.Max(x, 0) : b.ramp.Last ? Mathf.Min(x, 1) : x);
            float a = r.t - half, z = r.t + half, ya = High(a), yz = High(z), up = (ya + yz) / 2;
            // Só a aresta de uma dobra para baixo passa acima da linha entre as duas pontas.
            for (int k = 0; k < 2; k++) if (a < k && k < z) up = Mathf.Max(up, (ya + yz) / 2 + High(k) - Mathf.Lerp(ya, yz, (k - a) / (z - a)));
            var lean = way * Quaternion.Euler(-Mathf.Atan2(yz - ya, z - a) * Mathf.Rad2Deg, 0, 0);
            q = lean * Quaternion.Inverse(way) * q;
            p += FactoryGrid.World(b.cell) + Vector3.up * (BeltPath.Top + up) + lean * Vector3.up * r.item.HalfHeight;
            return true;
        }
    }

    /// <summary>Modelos dos tapetes. Cada combinação de entradas e saídas é feita uma só vez.</summary>
    static class BeltModel
    {
        const float HalfWidth = 0.37f;
        sealed class Entry { public Mesh frame, surface; public Material[] mats; }
        static readonly Dictionary<int, Entry> cache = new Dictionary<int, Entry>();

        public static void Create(int ins, int outs, Transform parent)
        {
            int key = ins | outs << 4;
            if (!cache.TryGetValue(key, out var e) || !e.frame) cache[key] = e = Make(ins, outs);
            Kit.Show("Estrutura", parent, e.frame, e.mats);
            if (e.surface) Kit.Show("Tela", parent, e.surface, Mats.Belt);
        }

        static List<int> Bits(int mask)
        {
            var l = new List<int>();
            for (int d = 0; d < 4; d++) if ((mask & (1 << d)) != 0) l.Add(d);
            return l;
        }

        static Entry Make(int ins, int outs)
        {
            List<int> i = Bits(ins), o = Bits(outs);
            bool open = o.Count == 0;
            if (i.Count == 0) i.Add(o.Count > 0 ? o[0] : 1);
            if (o.Count == 0) o.Add(i[0]);

            var paths = new List<(int a, int b)>();
            foreach (int a in i) foreach (int b in o) if (b != Dir.Opposite(a)) paths.Add((a, b));
            if (paths.Count == 0) paths.Add((i[0], i[0]));

            var kit = new Kit();
            bool simple = paths.Count == 1;
            if (simple) Rails(kit, paths[0].a, paths[0].b);
            else
            {
                kit.Box(new Vector3(0, BeltPath.Top - 0.1f, 0), new Vector3(0.96f, 0.14f, 0.96f), Pal.SteelDark, 0.03f);
                int used = 0;
                foreach (int a in i) used |= 1 << Dir.Opposite(a);
                foreach (int b in o) used |= 1 << b;
                for (int d = 0; d < 4; d++)
                {
                    foreach (int side in new[] { -1, 1 })
                        kit.Box(Dir.World(d) * 0.44f + Dir.World(d + 1) * (0.44f * side) + Vector3.up * (BeltPath.Top + 0.03f),
                            new Vector3(0.1f, 0.16f, 0.1f), Pal.Orange, 0.02f);
                    if ((used & (1 << d)) == 0)
                        kit.At(Dir.World(d) * 0.44f + Vector3.up * (BeltPath.Top + 0.01f), Dir.Yaw(d))
                           .Box(Vector3.zero, new Vector3(0.78f, 0.12f, 0.07f), Pal.Orange, 0.02f).Reset();
                }
            }
            // Nos cruzamentos, uma placa com setas diz para onde saem as peças.
            if (!simple)
            {
                kit.Box(new Vector3(0, BeltPath.Top - 0.02f, 0), new Vector3(0.8f, 0.03f, 0.8f), Pal.Rubber);
                foreach (int b in o) kit.Arrow(Dir.World(b) * 0.2f + Vector3.up * BeltPath.Top, b * 90, o.Count > 1 ? 0.3f : 0.42f, Pal.Yellow);
            }
            // Pé central com sapata.
            kit.Box(new Vector3(0, 0.17f, 0), new Vector3(0.12f, 0.34f, 0.12f), Pal.Charcoal);
            kit.Box(new Vector3(0, 0.02f, 0), new Vector3(0.5f, 0.04f, 0.3f), Pal.Charcoal, 0.01f);
            if (open && ins != 0)
                kit.At(Dir.World(o[0]) * 0.46f + Vector3.up * (BeltPath.Top + 0.06f), Dir.Yaw(o[0]))
                   .Box(Vector3.zero, new Vector3(0.8f, 0.16f, 0.06f), Pal.Red, 0.02f).Reset();

            var e = new Entry { surface = simple ? Surface(paths[0].a, paths[0].b) : null };
            e.frame = kit.ToMesh("Tapete", out e.mats);
            Kit.Share(e.frame);
            Kit.Share(e.surface);
            return e;
        }

        static void Rails(Kit kit, int a, int b)
        {
            int seg = a == b ? 1 : 7;
            for (int s = 0; s < seg; s++)
            {
                BeltPath.Eval(a, b, s / (float)seg, false, out var p0, out _);
                BeltPath.Eval(a, b, (s + 1) / (float)seg, false, out var p1, out _);
                Vector3 n0 = Side(a, b, s / (float)seg), n1 = Side(a, b, (s + 1) / (float)seg);
                foreach (int side in new[] { -1, 1 })
                    Beam(kit, p0 + n0 * (side * 0.415f), p1 + n1 * (side * 0.415f), n0, n1, 0.045f, BeltPath.Top - 0.2f, BeltPath.Top + 0.06f, Pal.Yellow);
                Beam(kit, p0, p1, n0, n1, 0.37f, BeltPath.Top - 0.14f, BeltPath.Top - 0.02f, Pal.SteelDark);
            }
            if (a == b)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 c = Dir.World(a) * (-0.33f + 0.33f * k) + Vector3.up * (BeltPath.Top - 0.16f), w = Dir.World(a + 1);
                    kit.Rod(c - w * 0.4f, c + w * 0.4f, 0.045f, 6, Pal.Steel);
                }
        }

        static Vector3 Side(int a, int b, float t)
        {
            if (a == b) return Dir.World(a + 1);
            Vector3 f = Vector3.Slerp(Dir.World(a), Dir.World(b), t).normalized;
            return new Vector3(f.z, 0, -f.x);
        }

        static void Beam(Kit kit, Vector3 p0, Vector3 p1, Vector3 n0, Vector3 n1, float half, float y0, float y1, int color)
        {
            Vector3 up0 = Vector3.up * y0, up1 = Vector3.up * y1;
            Vector3 l0 = p0 - n0 * half, r0 = p0 + n0 * half, l1 = p1 - n1 * half, r1 = p1 + n1 * half;
            kit.Face(color, l0 + up1, l1 + up1, r1 + up1, r0 + up1);
            kit.Face(color, l0 + up0, l1 + up0, l1 + up1, l0 + up1);
            kit.Face(color, r1 + up0, r0 + up0, r0 + up1, r1 + up1);
            kit.Face(color, r0 + up0, l0 + up0, l0 + up1, r0 + up1);
            kit.Face(color, l1 + up0, r1 + up0, r1 + up1, l1 + up1);
        }

        static Mesh Surface(int a, int b)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tr = new List<int>();
            int seg = a == b ? 1 : 7;
            for (int s = 0; s <= seg; s++)
            {
                float t = s / (float)seg;
                BeltPath.Eval(a, b, t, false, out var p, out _);
                Vector3 w = Side(a, b, t) * HalfWidth;
                p.y = BeltPath.Top - 0.012f;
                if (s > 0) { int q = v.Count; tr.AddRange(new[] { q - 2, q, q - 1, q, q + 1, q - 1 }); }
                v.Add(p - w); v.Add(p + w);
                n.Add(Vector3.up); n.Add(Vector3.up);
                uv.Add(new Vector2(0, t)); uv.Add(new Vector2(1, t));
            }
            var m = new Mesh { name = "Tela" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tr, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
