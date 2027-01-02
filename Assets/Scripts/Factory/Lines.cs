using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Um bocado de linha guardado: máquinas, tapetes e elevadores, com tudo o que estava escolhido. As células contam-se a
    /// partir do canto da zona, sem o nível. Os desenhos vão juntos, para o caso de o jogador apagar algum da lista.
    /// </summary>
    [Serializable]
    public sealed class StoredLine
    {
        [Serializable] public sealed class LinkData { public Vector2Int cell; public int way, deck; }

        public string name;
        /// <summary>De onde saiu, e o tamanho.</summary>
        public Vector2Int home, size;
        public int level;
        public List<FactoryData.BeltData> belts = new List<FactoryData.BeltData>();
        public List<MachineBlueprint> designs = new List<MachineBlueprint>();
        public List<FactoryData.MachineData> machines = new List<FactoryData.MachineData>();
        public List<FactoryData.LiftData> lifts = new List<FactoryData.LiftData>();
        public List<FactoryData.BinData> bins = new List<FactoryData.BinData>();
        public List<FactoryData.TurnerData> turners = new List<FactoryData.TurnerData>();
        public List<FactoryData.InspectorData> inspectors = new List<FactoryData.InspectorData>();
        public List<FactoryData.PlantData> plants = new List<FactoryData.PlantData>();
        public List<FactoryData.CheckerData> checkers = new List<FactoryData.CheckerData>();
        public List<FactoryData.RackData> racks = new List<FactoryData.RackData>();
        public List<FactoryData.SorterData> sorters = new List<FactoryData.SorterData>();
        public List<FactoryData.CrossData> crosses = new List<FactoryData.CrossData>();
        /// <summary>Tapetes de fora que entregavam a esta linha, e para que lado.</summary>
        public List<LinkData> links = new List<LinkData>();
        /// <summary>A zona com nome, quando se pegou nela inteira, e as marcações que lá estavam.</summary>
        public List<ZoneData> zones = new List<ZoneData>();
        public List<MarkData> marks = new List<MarkData>();

        /// <summary>O que se recebe se for vendida: o mesmo que apagar tudo uma coisa de cada vez.</summary>
        public int Value => belts.Sum(b => Belt.Worth((ConveyorKind)b.kind, b.resist, b.free) + Balance.BeltHeight(b.deck, b.climb)) + machines.Sum(m => Mathf.Max(0, m.paid - ArmCare.Owed(m.wear))) + bins.Sum(b => b.paid) + turners.Sum(t => t.paid) + inspectors.Sum(v => v.paid) + plants.Sum(p => p.paid) + checkers.Sum(k => k.paid) + sorters.Sum(k => k.paid) + racks.Sum(r => r.paid) + crosses.Sum(x => x.paid) + lifts.Sum(l => l.paid);

        /// <summary>Uma cópia para comprar: não está guardada, e o que se paga é o que vale. Com group, a cópia fica num grupo com este nome.</summary>
        [NonSerialized] internal bool copy;
        [NonSerialized] internal string group;
        /// <summary>Os números das coisas que cá estão, sem os tapetes.</summary>
        internal IEnumerable<int> Ids => machines.Select(m => m.id).Concat(lifts.Select(l => l.id)).Concat(bins.Select(b => b.id)).Concat(turners.Select(t => t.id)).Concat(inspectors.Select(v => v.id))
            .Concat(plants.Select(p => p.id)).Concat(checkers.Select(k => k.id)).Concat(racks.Select(r => r.id)).Concat(sorters.Select(k => k.id)).Concat(crosses.Select(x => x.id));

        static string Some(int n, string one, string many) => n == 0 ? null : n == 1 ? "1 " + one : n + " " + many;
        public string Contents => string.Join(", ", new[] { Some(zones.Count, "zona", "zonas"), Some(machines.Count + bins.Count + turners.Count + inspectors.Count + plants.Count + crosses.Count + checkers.Count + racks.Count + sorters.Count, "máquina", "máquinas"), Some(belts.Count, "tapete", "tapetes"), Some(lifts.Count, "elevador", "elevadores"), Some(marks.Count, "marcação", "marcações") }.Where(t => t != null));

        public bool Sound => belts.Count + machines.Count + bins.Count + turners.Count + inspectors.Count + plants.Count + crosses.Count + checkers.Count + racks.Count + sorters.Count + lifts.Count + zones.Count > 0 && zones.All(Zones.Sound) && marks.All(Zones.Sound) && machines.All(m => m.design >= 0 && m.design < designs.Count)
            && belts.All(b => Enum.IsDefined(typeof(ConveyorKind), b.kind) && Enum.IsDefined(typeof(CornerKind), b.corner) && b.deck >= 0 && b.deck <= FactoryGrid.Decks && Climb.Sound(b.climb)) && lifts.All(l => Enum.IsDefined(typeof(LiftKind), l.kind) && l.routes != null);

        // ---------- Rodar e mudar de sítio ----------

        Vector2Int Pivot => new Vector2Int((size.x - 1) / 2, (size.y - 1) / 2);
        /// <summary>Onde se põe a linha para ficar como estava.</summary>
        public Vector2Int HomeSpot => home + Pivot;

        /// <summary>Uma célula da linha, com o meio dela neste sítio e rodada tantos quartos de volta.</summary>
        public Vector2Int At(Vector2Int cell, Vector2Int spot, int turn)
        {
            var p = cell - Pivot;
            for (int i = 0; i < (turn & 3); i++) p = new Vector2Int(p.y, -p.x);
            return spot + p;
        }

        /// <summary>O mesmo para o canto de uma célula, onde ficam as faixas e as placas.</summary>
        public Vector2Int CornerAt(Vector2Int corner, Vector2Int spot, int turn)
        {
            var p = corner - Pivot;
            for (int i = 0; i < (turn & 3); i++) p = new Vector2Int(p.y, 1 - p.x);
            return spot + p;
        }

        /// <summary>Onde fica uma zona desta linha.</summary>
        public RectInt ZoneAt(ZoneData z, Vector2Int spot, int turn)
        {
            Vector2Int a = CornerAt(z.at, spot, turn), b = CornerAt(z.at + z.size, spot, turn), min = Vector2Int.Min(a, b);
            return new RectInt(min, Vector2Int.Max(a, b) - min);
        }

        public static int Turn(int outs, int turn) { turn &= 3; return (outs << turn | outs >> (4 - turn)) & 15; }
    }

    /// <summary>Linhas guardadas. Enquanto estão guardadas não produzem nem gastam luz, água ou manutenção, e voltar a pô-las é grátis.</summary>
    public sealed class Lines
    {
        readonly Game game;
        public readonly List<StoredLine> all = new List<StoredLine>();

        public Lines(Game game) => this.game = game;

        static Vector2Int Flat(Vector2Int c) => new Vector2Int(FactoryGrid.Ground(c).x, FactoryGrid.Z(c));

        string NewName()
        {
            for (int i = 1; ; i++) if (!all.Exists(l => l.name == "Linha " + i)) return "Linha " + i;
        }

        /// <summary>Tira da fábrica o que este retângulo apanha, nem que seja em parte, e guarda-o. Null se não há nada.</summary>
        public StoredLine Store(int level, RectInt r) => Store(level, r, null);

        /// <summary>Pega numa zona com nome: a zona, as marcações e tudo o que lá está montado.</summary>
        public StoredLine Store(ZoneData zone) => Store(zone.level, zone.Rect, zone);

        /// <summary>O que se pode guardar com uma linha. As estantes e as entradas ficam.</summary>
        public static bool Keeps(Entity e) => e is Machine || e is Belt || e is LiftStation || e is Bin || e is Turner || e is Inspector || e is GlassPlant || e is Crossover || e is Checker || e is Sorter || e is BufferRack;

        /// <summary>Guarda só estas coisas, estejam onde estiverem neste nível.</summary>
        public StoredLine Store(int level, IEnumerable<Entity> things) => Store(level, default, null, Here(level, things));
        /// <summary>De um grupo que passa por vários níveis, só vai o que está neste.</summary>
        static HashSet<Entity> Here(int level, IEnumerable<Entity> things) => new HashSet<Entity>(things.Where(e => Keeps(e) && e.cells.Exists(c => FactoryGrid.Level(c) == level)));

        /// <summary>
        /// Uma cópia nova destas coisas, por comprar: sem peças, sem desgaste e sem histórico, com as mesmas definições. A fábrica fica como está.
        /// Null se não há nada que se possa copiar.
        /// </summary>
        public StoredLine Copy(int level, IEnumerable<Entity> things)
        {
            var set = Here(level, things);
            if (set.Count == 0) return null;
            var line = Pack(level, default, null, new HashSet<Entity>(BeltLanes.Whole(set)), true);
            (line.name, line.copy) = ("Cópia", true);
            foreach (var b in line.belts) (b.id, b.group, b.free, b.wear, b.fault, b.broken) = (0, 0, false, 0, 0, 0);
            foreach (var m in line.machines) (m.id, m.made, m.wear, m.passed, m.paid) = (0, 0, null, null, line.designs[m.design].Cost + (m.arm == 2 ? Balance.ExtendPrice : 0));
            foreach (var b in line.bins) (b.id, b.gone, b.paid) = (0, 0, Balance.BinPrice);
            foreach (var t in line.turners) (t.id, t.made, t.paid) = (0, 0, Balance.TurnerPrice);
            foreach (var v in line.inspectors)
            {
                (v.id, v.at, v.held, v.let, v.log, v.paid) = (0, 0, false, false, "", Balance.InspectorPrice);
                v.pieces.Clear();
            }
            foreach (var p in line.plants)
            {
                (p.id, p.made, p.sand, p.kilos, p.paid) = (0, 0, 0, 0, GlassPlant.Price((PlantKind)p.kind));
                p.parts.Clear();
            }
            foreach (var x in line.crosses) (x.id, x.made, x.paid) = (0, 0, Crossover.Price((CrossKind)x.kind, Mathf.Clamp(x.decks, 1, FactoryGrid.Decks)));
            for (int i = 0; i < line.checkers.Count; i++)
            {
                var k = line.checkers[i];
                line.checkers[i] = new FactoryData.CheckerData { cell = k.cell, rot = k.rot, current = k.current, to = k.to, paid = Balance.CheckerPrice, wants = k.wants.ConvertAll(w => new FactoryData.WantData { name = w.name, stock = w.stock }) };
            }
            foreach (var k in line.sorters)
            {
                (k.id, k.by, k.last, k.rule, k.paid) = (0, new int[3], null, -1, Balance.SorterPrice);
                k.seen.Clear();
            }
            foreach (var r in line.racks)
            {
                (r.id, r.fit, r.paid) = (0, default, BufferRack.Price(SizeOf(r)));
                r.shapes.Clear();
                r.parts.Clear();
            }
            foreach (var l in line.lifts)
                (l.id, l.era, l.wear, l.fault, l.broken, l.paid) = (0, 1, 0, 0, 0, Balance.LiftPrice((LiftKind)l.kind, l.routes.Length) + Balance.LiftUpgrade((LiftKind)l.kind, 0, l.level));
            return line;
        }

        StoredLine Store(int level, RectInt r, ZoneData zone) => Store(level, r, zone, game.power.Touched(level, r));

        StoredLine Store(int level, RectInt r, ZoneData zone, HashSet<Entity> set)
        {
            if (set.Count == 0 && zone == null) return null;
            set = new HashSet<Entity>(BeltLanes.Whole(set));
            game.zones.CountMade();
            var line = Pack(level, r, zone, set, false);
            var min = line.home;
            if (zone != null)
            {
                foreach (var m in game.zones.Within(level, r))
                {
                    game.zones.Remove(m);
                    (m.at, m.to) = (m.at - min, m.to - min);
                    line.marks.Add(m);
                }
                game.zones.Remove(zone);
                zone.at -= min;
                line.zones.Add(zone);
            }
            foreach (var e in game.grid.entities.Where(set.Contains).ToList()) game.grid.Remove(e);
            all.Add(line);
            Settle(line);
            return line;
        }

        /// <summary>Escreve estas coisas numa linha. Não tira nada da fábrica.</summary>
        StoredLine Pack(int level, RectInt r, ZoneData zone, HashSet<Entity> set, bool copy)
        {
            // Pela ordem em que estão na fábrica, para o ficheiro sair sempre igual.
            var things = game.grid.entities.Where(set.Contains).ToList();
            var cells = things.SelectMany(e => e.cells).Select(Flat).ToList();
            if (zone != null) { cells.Add(r.min); cells.Add(r.max - Vector2Int.one); }
            var min = cells.Aggregate(Vector2Int.Min);
            var line = new StoredLine { name = zone?.name ?? NewName(), home = min, size = cells.Aggregate(Vector2Int.Max) - min + Vector2Int.one, level = level };
            foreach (var e in things)
                if (e is Belt b) line.belts.Add(FactoryData.BeltData.Of(b, Flat(b.cell) - min));
                else if (e is Machine m)
                {
                    int i = line.designs.IndexOf(m.bp);
                    if (i < 0) { i = line.designs.Count; line.designs.Add(m.bp); }
                    line.machines.Add(new FactoryData.MachineData { cell = Flat(m.center) - min, rot = m.rot, design = i, paid = m.Paid, made = m.Made, id = m.id, test = m.Chosen + 1, arm = m.Arm, wear = (float[])m.wear.Clone() });
                }
                else if (e is Bin n) line.bins.Add(new FactoryData.BinData { cell = Flat(n.cell) - min, rot = n.rot, paid = n.Refund, gone = n.Gone, id = n.id });
                else if (e is Turner u) line.turners.Add(new FactoryData.TurnerData { cell = Flat(u.cell) - min, rot = u.rot, turns = u.Turns, paid = u.Refund, made = u.Made, id = u.id });
                else if (e is Inspector v) line.inspectors.Add(v.Data(Flat(v.cell) - min));
                else if (e is Crossover x) line.crosses.Add(new FactoryData.CrossData { cell = Flat(x.cell) - min, kind = (int)x.kind, rot = x.rot, paid = x.Refund, made = x.Made, id = x.id, decks = x.Hops ? x.decks : 0 });
                else if (e is Checker k) line.checkers.Add(k.Data(Flat(k.cell) - min));
                else if (e is Sorter sort) line.sorters.Add(sort.Data(Flat(sort.cell) - min));
                else if (e is BufferRack r2) line.racks.Add(r2.Data(Flat(r2.cell) - min));
                else if (e is GlassPlant y) { line.plants.Add(y.Data(Flat(y.cell) - min)); if (!copy) y.TakeBox()?.Destroy(); }
                else if (e is LiftStation l) line.lifts.Add(l.Data(l.origin - min));
            if (copy) return line;
            foreach (var e in game.grid.entities)
                if (e is Belt b && !set.Contains(b) && FactoryGrid.Level(b.cell) == level)
                    for (int d = 0; d < 4; d++)
                        if (b.HasOut(d) && game.grid[b.Ahead(d)] is Entity to && set.Contains(to)) line.links.Add(new StoredLine.LinkData { cell = Flat(b.cell) - min, way = d, deck = FactoryGrid.Deck(b.cell) });
            return line;
        }

        void Settle(StoredLine line)
        {
            if (line.lifts.Count + line.racks.Count > 0) { Floors.Build(game.world, game.grid); game.floors.Fit(); }
            game.DropLooseOuts();
            game.RefreshBelts();
        }

        /// <summary>O desenho de uma máquina guardada. Se o jogador ainda o tem, vale o dele, que pode já ter mudado.</summary>
        public MachineBlueprint Design(StoredLine line, FactoryData.MachineData m) => game.library.Find(line.designs[m.design].id) ?? line.designs[m.design];

        /// <summary>Todas as células que a linha ocupa neste sítio, se cabem, e para que lado anda cada uma, ou -1.</summary>
        public bool Fits(StoredLine line, int level, Vector2Int spot, int turn, List<(Vector2Int cell, bool ok, int way)> cells = null)
        {
            bool all = true;
            void Cell(Vector2Int c, bool ok, int way) { all &= ok; cells?.Add((c, ok, way)); }
            foreach (var b in line.belts)
            {
                var c = FactoryGrid.Up(FactoryGrid.On(level, line.At(b.cell, spot, turn)), b.deck);
                int outs = StoredLine.Turn(b.outs, turn), way = -1;
                for (int d = 0; d < 4; d++) if (outs == 1 << d) way = d;
                Cell(c, game.grid.Free(c) && (b.climb == 0 || game.grid.Free(FactoryGrid.Up(c, 1))), way);
            }
            foreach (var m in line.machines)
            {
                var at = Machine.Footprint(FactoryGrid.On(level, line.At(m.cell, spot, turn)), m.rot + turn, Design(line, m));
                bool holds = !Design(line, m).IsFurnace || game.floors.HoldsOven(at);
                holds &= game.tubes.Refuse(Design(line, m), FactoryGrid.On(level, line.At(m.cell, spot, turn)), m.rot + turn) == null;
                foreach (var c in at) Cell(c, !game.grid.Taken(c) && holds, -1);
            }
            void Small(Vector2Int cell, int way)
            {
                var c = FactoryGrid.On(level, line.At(cell, spot, turn));
                Cell(c, !game.grid.Taken(c), way);
            }
            foreach (var b in line.bins) Small(b.cell, -1);
            foreach (var t in line.turners) Small(t.cell, t.rot + turn & 3);
            foreach (var v in line.inspectors) Small(v.cell, v.rot + turn & 3);
            foreach (var p in line.plants)
            {
                var at = FactoryGrid.On(level, line.At(p.cell, spot, turn));
                foreach (var c in GlassPlant.Footprint(at, p.rot + turn & 3)) Cell(c, !game.grid.Taken(c) && Floored(p, level), p.rot + turn & 3);
            }
            foreach (var k in line.checkers) foreach (var c in Checker.Footprint(FactoryGrid.On(level, line.At(k.cell, spot, turn)), k.rot + turn & 3)) Cell(c, !game.grid.Taken(c), k.rot + turn & 3);
            foreach (var k in line.sorters) foreach (var c in Sorter.Footprint(FactoryGrid.On(level, line.At(k.cell, spot, turn)), k.rot + turn & 3)) Cell(c, !game.grid.Taken(c), k.rot + turn & 3);
            foreach (var r in line.racks)
            {
                var at = FactoryGrid.On(level, line.At(r.cell, spot, turn));
                bool ok = game.RefuseRack(SizeOf(r), at, r.rot + turn & 3) == null;
                foreach (var c in BufferRack.Footprint(at, r.rot + turn & 3, SizeOf(r))) Cell(c, ok, c == at ? r.rot + turn & 3 : -1);
            }
            foreach (var x in line.crosses)
            {
                var at = FactoryGrid.On(level, line.At(x.cell, spot, turn));
                bool under = !Crossover.Over((CrossKind)x.kind) || !game.grid.Taken(at) && (x.decks < 2 || game.HopRoof(at, x.rot + turn & 3, x.decks) == null);
                foreach (var c in Crossover.Footprint((CrossKind)x.kind, at, x.rot + turn & 3)) Cell(c, under && !game.grid.Taken(c), x.rot + turn & 3);
            }
            foreach (var z in line.zones) all &= game.zones.Refuse(level, line.ZoneAt(z, spot, turn)) == null;
            foreach (var l in line.lifts)
            {
                var at = line.At(l.cell, spot, turn);
                // Tem de chegar ao nível da linha, senão fica sem ligação a ela.
                bool ok = game.CanPlaceLift((LiftKind)l.kind, at, l.rot + turn, l.era == 0) && LiftStation.Reach((LiftKind)l.kind, at, l.rot + turn & 3, l.era == 0) > level;
                foreach (var c in LiftStation.Footprint((LiftKind)l.kind, at, l.rot + turn, l.era == 0)) Cell(FactoryGrid.On(level, c), ok, -1);
            }
            return all;
        }

        static RackSize SizeOf(FactoryData.RackData r) => new RackSize(r.length, r.width, r.height);

        /// <summary>A de reciclar precisa da empilhadora, que só anda no rés do chão.</summary>
        static bool Floored(FactoryData.PlantData p, int level) => level == 0 || p.kind != (int)PlantKind.Reciclar;

        /// <summary>Porque é que a linha não pode ficar aqui.</summary>
        public string Refusal(StoredLine line, int level, Vector2Int spot, int turn)
        {
            foreach (var z in line.zones) if (game.zones.Refuse(level, line.ZoneAt(z, spot, turn)) is string no) return no;
            foreach (var m in line.machines) if (game.tubes.Refuse(Design(line, m), FactoryGrid.On(level, line.At(m.cell, spot, turn)), m.rot + turn) is string no) return no;
            foreach (var m in line.machines) if (game.FloorNo(Design(line, m), FactoryGrid.On(level, line.At(m.cell, spot, turn)), m.rot + turn) is string no) return no;
            if (!line.plants.All(p => Floored(p, level))) return "A máquina de reciclar vidro só fica no rés do chão.";
            return line.lifts.Count > 0 ? "Aqui não cabe. As células têm de estar livres, e o elevador precisa do mesmo espaço nos outros níveis." : "Aqui não cabe. As células têm de estar todas livres.";
        }

        /// <summary>Volta a montar a linha neste sítio, sem custos. Falso, sem mexer em nada, se não couber.</summary>
        public bool Put(StoredLine line, int level, Vector2Int spot, int turn)
        {
            if (!line.copy && !all.Contains(line) || !Fits(line, level, spot, turn)) return false;
            turn &= 3;
            var put = new HashSet<Entity>();
            void Add(Entity e) { game.grid.Add(e); put.Add(e); }
            foreach (var l in line.lifts)
            {
                Add(LiftStation.From(l, line.At(l.cell, spot, turn), l.rot + turn & 3, game.world));
            }
            foreach (var m in line.machines)
            {
                var made = new Machine(Design(line, m), FactoryGrid.On(level, line.At(m.cell, spot, turn)), m.rot + turn & 3, game.world, m.paid, m.made) { id = m.id };
                if (m.test > 0 && m.test <= RealBooth.Inlets) made.Chosen = m.test - 1;
                made.SetArm(m.arm);
                made.SetWear(m.wear);
                FactoryGrid.Paint(made.go, level);
                Add(made);
            }
            foreach (var b in line.bins) Add(new Bin(FactoryGrid.On(level, line.At(b.cell, spot, turn)), b.rot + turn, game.world, b.paid, b.gone) { id = b.id });
            foreach (var t in line.turners) Add(new Turner(t.turns, FactoryGrid.On(level, line.At(t.cell, spot, turn)), t.rot + turn, game.world, t.paid, t.made) { id = t.id });
            foreach (var v in line.inspectors) Add(new Inspector(v, FactoryGrid.On(level, line.At(v.cell, spot, turn)), v.rot + turn, game.world));
            foreach (var x in line.crosses) Add(new Crossover((CrossKind)x.kind, FactoryGrid.On(level, line.At(x.cell, spot, turn)), x.rot + turn & 3, game.world, x.paid, x.made, x.decks) { id = x.id });
            foreach (var k in line.checkers) Add(new Checker(k, FactoryGrid.On(level, line.At(k.cell, spot, turn)), k.rot + turn & 3, game.world));
            foreach (var k in line.sorters) Add(new Sorter(k, FactoryGrid.On(level, line.At(k.cell, spot, turn)), k.rot + turn & 3, game.world));
            foreach (var r in line.racks) Add(new BufferRack(r, FactoryGrid.On(level, line.At(r.cell, spot, turn)), r.rot + turn & 3, game.world));
            foreach (var p in line.plants) Add(new GlassPlant(p, FactoryGrid.On(level, line.At(p.cell, spot, turn)), p.rot + turn & 3, game.world));
            foreach (var b in line.belts)
                Add(b.Make(FactoryGrid.On(level, line.At(b.cell, spot, turn)), game.world, turn));
            foreach (var z in line.zones)
            {
                z.Rect = line.ZoneAt(z, spot, turn);
                z.level = level;
                game.zones.Add(z);
            }
            foreach (var m in line.marks)
            {
                (m.at, m.to) = m.OnCorner ? (line.CornerAt(m.at, spot, turn), line.CornerAt(m.to, spot, turn)) : (line.At(m.at, spot, turn), line.At(m.to, spot, turn));
                (m.level, m.rot) = (level, m.rot + turn & 3);
                game.zones.Add(m);
            }
            all.Remove(line);
            if (line.group != null) game.groups.Make(line.group, put, true);
            Join(line, level, put, level == line.level && turn == 0 && spot == line.HomeSpot, l => FactoryGrid.On(level, line.At(l, spot, turn)), turn);
            Settle(line);
            return true;
        }

        /// <summary>Liga as pontas da linha ao que está à volta.</summary>
        void Join(StoredLine line, int level, HashSet<Entity> put, bool same, Func<Vector2Int, Vector2Int> at, int turn)
        {
            var grid = game.grid;
            foreach (var e in put)
                if (e is Belt b)
                    for (int d = 0; d < 4; d++)
                    {
                        var c = b.Ahead(d);
                        if (b.climb == 0 && b.HasOut(d) && !Takes(grid[c], c, d)) b.outs &= ~(1 << d);
                    }
            foreach (var l in line.links)
            {
                int d = l.way + turn & 3;
                var c = FactoryGrid.Up(at(l.cell), l.deck);
                // Noutro sítio, um tapete que já vai para outro lado não passa a divisor sem o jogador pedir.
                if (!(grid[c] is Belt b) || put.Contains(b) || (!same && b.outs != 0)) continue;
                var to = b.Ahead(d);
                if (grid[to] is Entity e && put.Contains(e) && Takes(e, to, d)) b.outs |= 1 << d;
            }
            foreach (var b in grid.entities.OfType<Belt>().ToList())
            {
                if (b.outs != 0 || FactoryGrid.Level(b.cell) != level) continue;
                int d = Flow(b);
                if (d < 0) continue;
                var to = b.Ahead(d);
                if (grid[to] is Entity e && put.Contains(e) != put.Contains(b) && e.IsInput(to, d)) b.outs = 1 << d;
            }
        }

        /// <summary>Se aqui se entrega. A entrada de um elevador conta mesmo com esse nível fechado: ao abri-lo, o tapete já lá está ligado.</summary>
        static bool Takes(Entity e, Vector2Int cell, int d) => e != null && (e.IsInput(cell, d) || e is LiftStation l && l.rot == d && cell == FactoryGrid.On(FactoryGrid.Level(cell), l.origin));

        /// <summary>Para que lado anda um tapete que acaba aqui, por quem lhe entrega. -1 se não se sabe.</summary>
        int Flow(Belt b)
        {
            int found = -1;
            for (int d = 0; d < 4; d++)
            {
                var from = game.grid[b.Behind(d)];
                if (!(from is Belt n && n.Gives(b.cell, d)) && !(from is IEmitter m && m.EmitsTo(b.cell, d))) continue;
                if (found >= 0) return -1;
                found = d;
            }
            return found;
        }
    }
}
