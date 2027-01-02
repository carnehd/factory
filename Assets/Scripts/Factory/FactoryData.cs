using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Tudo o que se guarda da fábrica. Os enums vão em número, por isso os valores novos entram sempre no fim.
    /// As peças que vão a meio, nos tapetes, nas máquinas e nos elevadores, vão em flow (ver FlowSheet).
    /// </summary>
    [Serializable]
    public sealed class FactoryData
    {
        /// <summary>Aumenta quando um ficheiro antigo precisar de ser convertido ao abrir.</summary>
        public const int Current = 2;

        [Serializable]
        public sealed class BeltData
        {
            public Vector2Int cell;
            public int outs, kind, corner, next;
            public bool free;
            /// <summary>Daqui para a frente, zero é como era antes de isto existir.</summary>
            public int id, group, level, pace, resist, lanes, gauge;
            /// <summary>A altura dentro do piso, e que célula é de uma subida (ver Climb).</summary>
            public int deck, climb;
            public float wear, fault, broken;

            /// <param name="cell">Sem a altura, que vai à parte.</param>
            public static BeltData Of(Belt b, Vector2Int cell) => new BeltData
            {
                cell = cell, outs = b.outs, kind = (int)b.kind, corner = (int)b.corner, next = b.nextOut, free = b.free, id = b.id, group = b.group, level = b.level,
                pace = b.pace, resist = b.resist, lanes = b.lanes, wear = b.wear, fault = b.fault, broken = b.broken, deck = FactoryGrid.Deck(b.cell), climb = b.climb, gauge = b.gauge
            };

            /// <param name="turn">Quartos de volta que deu desde que foi guardado.</param>
            public Belt Make(Vector2Int at, Transform parent, int turn = 0) => new Belt(FactoryGrid.Up(at, deck), parent, Climb.Turn(climb, turn))
            {
                outs = StoredLine.Turn(outs & 15, turn), kind = (ConveyorKind)kind, corner = (CornerKind)corner, nextOut = next + turn & 3, free = free, id = id, group = group,
                level = Mathf.Clamp(level, 0, Balance.BeltLevels - 1), pace = pace == 0 ? 0 : Mathf.Clamp(pace, Balance.MinPace, 100), resist = Mathf.Clamp(resist, 0, Balance.ResistLevels - 1),
                gauge = gauge < 1 || gauge > 4 ? 0 : (gauge - 1 + turn & 3) + 1, lanes = (lanes & 3) < 2 ? 0 : BeltLanes.Turn(lanes & 511, turn), wear = Mathf.Clamp01(wear), fault = Mathf.Max(0, fault), broken = Mathf.Clamp(broken, 0, Balance.RepairTime)
            };
        }
        /// <summary>Numa cabine, test é a entrada de tinta escolhida mais 1, ou 0.</summary>
        [Serializable] public sealed class MachineData { public Vector2Int cell; public int rot, design, paid, made, id, test, tap, arm, drive; /* O óleo (litros mais 1) e a câmara (o que faz, mais 1): 0 não tem. */ public float oil, grain; public int eye, caught; public bool aside, clamp; public float[] wear; public int[] levels; public int[] passed; }
        /// <summary>Uma célula de tubo de tinta e os lados para onde continua. E uma bomba, com a cor que leva.</summary>
        [Serializable] public sealed class TubeData { public Vector2Int cell; public int kind, links, at; /* A válvula: 0 não tem; senão, os lados ligados mais 1. */ public int valve; }
        [Serializable] public sealed class VatData { public Vector2Int cell; public int kind, rot, ink, recipe, paid, id; public bool closed; /* Os litros mais 1; 0 é de um ficheiro de antes, em que estava sempre cheio. */ public float fill; }
        [Serializable] public sealed class CrossData { public Vector2Int cell; public int kind, rot, paid, made, id, decks; }
        /// <summary>used são os litros que já faltam no tambor: uma fábrica guardada antes de a tinta se gastar abre com as bombas cheias.</summary>
        [Serializable] public sealed class PumpData { public Vector2Int cell; public int rot, ink, paid, id; public float used; }
        [Serializable] public sealed class BinData { public Vector2Int cell; public int rot, paid, gone, id; }
        [Serializable] public sealed class TurnerData { public Vector2Int cell; public int rot, turns, paid, made, id; }
        /// <summary>Uma peça que passou numa inspeção: a forma, em texto, e a que pedido corresponde.</summary>
        [Serializable] public sealed class PieceData { public string shape, name; }
        /// <summary>at é a peça que lá está, a contar de 1 em pieces, ou 0. log é o histórico (ver InspectionLog).</summary>
        [Serializable] public sealed class InspectorData { public Vector2Int cell; public int rot, paid, id, at; public float heat, share; public bool stopping, held, let; public List<PieceData> pieces = new List<PieceData>(); public string log; }
        /// <summary>Uma peça dentro de uma máquina: a forma, em texto, os graus a que está, que parte é da peça de origem, e onde vai.</summary>
        /// <summary>Uma máquina do fim da linha: o que lá está, o que vale e já rendeu, e o que se escolheu. Nas peças, x é a caixa da estante.</summary>
        [Serializable] public sealed class GearData { public Vector2Int cell; public int kind, rot, paid, made, id, mode, count, earned; public float value; public List<HotData> parts = new List<HotData>(); }
        [Serializable] public sealed class HotData { public string shape; public float heat, share, x; }
        /// <summary>Uma máquina de arrefecer ou de reciclar vidro. sand é a areia já moída, em peças, e kilos o vidro moído ao todo.</summary>
        /// <summary>Uma peça que o controlo aceita: o nome dela, quantas vão para stock antes de se vender (-1 são todas), e quantas já foram.</summary>
        [Serializable] public sealed class WantData { public string name; public int stock, sent; }
        [Serializable] public sealed class CheckerData { public Vector2Int cell; public int rot, paid, id, sold, stocked, wrong; public bool current = true; public List<WantData> wants = new List<WantData>(); public string why, piece;
            /// <summary>Para onde vai cada saída, e o histórico: por objeto, 3 contas e o dinheiro de hoje e as mesmas do total; e 5 números por peça.</summary>
            public int[] to; public int day, next; public List<PieceData> kinds = new List<PieceData>(); public List<int> sums = new List<int>(), last = new List<int>(); public List<string> whys = new List<string>(); }
        /// <summary>Um separador: as regras, quantas saíram por cada lado, a última peça com a regra que a apanhou, e as peças que já viu.</summary>
        [Serializable] public sealed class OvalData { public Vector2Int cell; public int rot, length, paid, id; public List<OvalExit> exits = new List<OvalExit>(); }
        [Serializable] public sealed class OvalExit { public Vector2Int at; public int dir, sent; public bool rest; public List<int> kinds = new List<int>(); }
        [Serializable] public sealed class SorterData { public Vector2Int cell; public int rot, paid, id, rule = -1; public SorterRules rules = new SorterRules(); public int[] by; public string last; public List<PieceData> seen = new List<PieceData>(); }
        [Serializable] public sealed class PlantData { public Vector2Int cell; public int kind, rot, paid, made, id; public float sand, kilos; public List<HotData> parts = new List<HotData>(); }
        /// <summary>Uma peça num pulmão: a forma, a contar de 0 em shapes, e a prateleira e a fila. Com lane -1 vai no tapete dele, em z.</summary>
        [Serializable] public sealed class RackPart { public int s, shelf, lane; public float z, heat, share, twist; }
        /// <summary>Um pulmão: as medidas em centímetros, o que faz, a peça a que tem as prateleiras acertadas e as peças, pela ordem em que entraram.</summary>
        [Serializable] public sealed class RackData { public Vector2Int cell; public int rot, length, width, height, mode, paid, id; public Vector3 fit; public List<string> shapes = new List<string>(); public List<RackPart> parts = new List<RackPart>(); }
        [Serializable] public sealed class LiftData
        {
            public Vector2Int cell; public int rot, kind; public bool down; public int[] routes; public int id;
            /// <summary>1 nos comprados. Os de antes de haver preços ficam com 0: andam como andavam e não se cobra nada.</summary>
            public int era;
            public int level, pace, paid;
            public float wear, fault, broken;
        }
        [Serializable] public sealed class ShelfData { public Vector2Int cell; public int rot, form, substance; public int[] loads; public int id, least; public bool endless; }
        /// <summary>Uma fila de células seguidas com o mesmo chão.</summary>
        [Serializable] public sealed class FloorData { public Vector2Int cell; public int length, finish; }
        [Serializable] public sealed class LoadData { public int form, substance, count, bay, paid; }
        /// <summary>Uma empilhadora da fábrica: o tipo, a cor e o trajeto dela.</summary>
        [Serializable] public sealed class TruckKindData { public int type, color; public List<FloorData> track = new List<FloorData>(); }
        [Serializable] public sealed class TruckData { public List<LoadData> loads = new List<LoadData>(); }
        /// <summary>Na primeira entrada, o que está na mesa vai em "dock", como antes.</summary>
        [Serializable] public sealed class EntryData { public Vector2Int cell; public int rot, form, substance, paid, id, sent; public bool stopped, open; public List<LoadData> table = new List<LoadData>(); }
        [Serializable] public sealed class OrderData { public string title; public int delivered, special, form, substance, quantity, price; public List<ToolStep> steps; }

        public int version;
        /// <summary>Os materiais que já receberam a estante sem fim, um bit cada. Quem a apagar não a recebe outra vez.</summary>
        public int gifts;
        /// <summary>As peças que iam a meio. Vazio nos ficheiros de antes disto: essas perderam-se.</summary>
        public FlowSheet flow = new FlowSheet();
        /// <summary>Só na versão 1, em que a fábrica era sempre um retângulo.</summary>
        public int width, height, levels;
        public int level;
        /// <summary>A forma da fábrica em todos os níveis, em filas de células.</summary>
        public List<FloorData> land = new List<FloorData>();
        /// <summary>O que se juntou à zona das estantes. Vem vazio das fábricas de antes de se poder aumentar.</summary>
        public List<FloorData> store = new List<FloorData>();
        public int storeNorth, exitWay;
        public Vector2Int exit;
        public int money, delivered, wrong;
        public int wantedForm, wantedSubstance;
        public List<BeltData> belts = new List<BeltData>();
        /// <summary>Os desenhos que estão montados, mesmo os que já foram apagados da lista do jogador.</summary>
        public List<MachineBlueprint> designs = new List<MachineBlueprint>();
        public List<MachineData> machines = new List<MachineData>();
        /// <summary>As peças que passaram por último nas máquinas, em texto. Em passed vêm aos pares: por onde passou (-1 e -2 são as entradas, 0 ou mais as saídas) e qual destas é.</summary>
        public List<string> seen = new List<string>();

        static int[] Passed(MachineCore c, List<string> seen, Dictionary<string, int> at)
        {
            var all = new List<int>();
            void One(int where, PartShape s)
            {
                if (s == null) return;
                string text = ShapeText.Of(s);
                if (!at.TryGetValue(text, out int i)) { at[text] = i = seen.Count; seen.Add(text); }
                all.Add(where);
                all.Add(i);
            }
            for (int i = 0; i < 2; i++) One(-1 - i, c.came[i]);
            foreach (var kv in c.made) One(kv.Key, kv.Value);
            return all.ToArray();
        }

        /// <summary>Só servem para mostrar na Oficina: uma estragada fica por saber até passar outra.</summary>
        void Remember(MachineCore c, int[] passed, PartShape[] read)
        {
            for (int i = 0; passed != null && i + 1 < passed.Length; i += 2)
            {
                int where = passed[i], n = passed[i + 1];
                if (n < 0 || n >= read.Length) continue;
                try { read[n] ??= ShapeText.Read(seen[n]); } catch (Exception) { continue; }
                if (where >= 0) c.made[where] = read[n]; else if (where >= -2) c.came[-1 - where] = read[n];
            }
        }
        public List<LiftData> lifts = new List<LiftData>();
        public List<ShelfData> shelves = new List<ShelfData>();
        public List<FloorData> floors = new List<FloorData>();
        /// <summary>Material na entrada da linha, nos garfos das empilhadoras e pousado lá fora, por ordem de chegada.</summary>
        public List<LoadData> dock = new List<LoadData>(), carried = new List<LoadData>(), yard = new List<LoadData>();
        public List<TruckData> trucks = new List<TruckData>();
        public OrderData order;
        public List<OrderData> orders = new List<OrderData>(), done = new List<OrderData>();
        /// <summary>Pedidos fixos que esta versão do jogo já tinha. Os que aparecerem depois entram no fim da fila.</summary>
        public List<string> known = new List<string>();
        public int special, olderDone;
        /// <summary>Cubos da encomenda simples já enviados e ainda por entregar.</summary>
        public int included;
        public int freeHalves;
        /// <summary>Já se comprou a reposição automática?</summary>
        public bool restock;
        /// <summary>Já se comprou a manutenção automática dos tapetes? E há quantos dias foi a última avaria: zero é nunca.</summary>
        public bool care;
        public float sinceBreak;
        /// <summary>A última encomenda feita à mão. Vazio, ainda não houve.</summary>
        public List<LoadData> repeat = new List<LoadData>();
        /// <summary>O dia de jogo e as contas. Vem vazio das fábricas guardadas antes de haver contas.</summary>
        public AccountsData accounts;
        /// <summary>Células das zonas desligadas.</summary>
        public List<FloorData> off = new List<FloorData>();
        public List<StoredLine> lines = new List<StoredLine>();
        /// <summary>Os grupos de tapetes com nome. Vem vazio das fábricas de antes de os haver.</summary>
        public List<BeltGroup> groups = new List<BeltGroup>();
        /// <summary>O último número dado. Vem a zero das fábricas antigas: então as coisas ganham número ao abrir.</summary>
        public int lastId;
        public List<ZoneData> zones = new List<ZoneData>();
        public List<MarkData> marks = new List<MarkData>();
        /// <summary>As entradas das linhas, a primeira incluída. Vem vazio das fábricas guardadas quando só havia uma.</summary>
        public List<EntryData> entries = new List<EntryData>();
        /// <summary>O tipo de parede. A zero, que é o das fábricas antigas, é o primeiro.</summary>
        public int wall;
        /// <summary>A dificuldade (ver Hardness). Zero é o Normal, como eram todas.</summary>
        public int difficulty;
        /// <summary>O trajeto de cada empilhadora, em filas de células. Vazio, anda por onde quiser.</summary>
        public List<FloorData> trackYellow = new List<FloorData>(), trackOrange = new List<FloorData>();
        /// <summary>As empilhadoras. Vem vazio das fábricas antigas, que tinham sempre a amarela e a laranja.</summary>
        public List<TruckKindData> fleet = new List<TruckKindData>();

        /// <summary>Tubos e bombas de tinta. Vêm vazios das fábricas de antes de os haver.</summary>
        public List<TubeData> tubes = new List<TubeData>();
        public List<PumpData> pumps = new List<PumpData>();
        public List<VatData> vats = new List<VatData>();
        public List<CrossData> crosses = new List<CrossData>();
        /// <summary>Receitas de tinta que o jogador guardou com nome.</summary>
        public List<PaintBook.Entry> recipes = new List<PaintBook.Entry>();
        public List<BinData> bins = new List<BinData>();
        public List<TurnerData> turners = new List<TurnerData>();
        public List<InspectorData> inspectors = new List<InspectorData>();
        [Serializable] public sealed class FeederData { public Vector2Int cell; public int rot, form, of, rate, sent, id; }
        public List<FeederData> feeders = new List<FeederData>();
        /// <summary>As peças da automatização, e o que espera por sinais ou segue o pedido.</summary>
        public List<SenseData> senses = new List<SenseData>();
        public List<GateData> gates = new List<GateData>();
        public List<PlantData> plants = new List<PlantData>();
        public List<GearData> gears = new List<GearData>();
        public List<CheckerData> checkers = new List<CheckerData>();
        public List<RackData> racks = new List<RackData>();
        public List<SorterData> sorters = new List<SorterData>();
        public List<OvalData> ovals = new List<OvalData>();

        static LoadData Load(RawKind k, int count, int bay = -1, int paid = 0) => new LoadData { form = (int)k.form, substance = (int)k.substance, count = count, bay = bay, paid = paid };
        static bool Real<T>(int v) where T : Enum => Enum.IsDefined(typeof(T), v);
        static RawKind Kind(int form, int substance)
        {
            if (!Real<RawForm>(form) || !Real<Substance>(substance)) throw new ArgumentException("material desconhecido");
            return new RawKind((RawForm)form, (Substance)substance);
        }

        // ---------- Tirar da fábrica ----------

        public static FactoryData From(Game g)
        {
            g.zones.CountMade();
            // Um tapete que acabou de mudar ainda não igualou o desgaste das células.
            if (g.belts.Runs.Dirty) g.belts.Runs.Fit();
            var w = g.warehouse;
            var d = new FactoryData
            {
                version = Current, gifts = g.gifts, level = g.ViewLevel, storeNorth = FactoryGrid.StoreNorth, exit = Delivery.In, exitWay = Delivery.Way,
                money = g.Money, difficulty = (int)Levels.Now, included = g.included, freeHalves = g.freeHalves, delivered = g.Delivered, wrong = g.Wrong, accounts = g.accounts.Save(), wall = Hangar.Kind,
                wantedForm = (int)w.Wanted.form, wantedSubstance = (int)w.Wanted.substance
            };
            var texts = new Dictionary<string, int>();
            foreach (var e in g.grid.entities)
                if (e is Belt b) d.belts.Add(BeltData.Of(b, FactoryGrid.Ground(b.cell)));
                else if (e is Machine m)
                {
                    int i = d.designs.IndexOf(m.bp);
                    if (i < 0) { i = d.designs.Count; d.designs.Add(m.bp); }
                    d.machines.Add(new MachineData { cell = m.center, rot = m.rot, design = i, paid = m.Paid, made = m.Made, id = m.id, tap = m.Chosen + 1, arm = m.Arm, drive = m.Drive, oil = m.oil + 1, eye = m.eye + 1, caught = m.caught, clamp = m.clamp, grain = m.grain?.Stock ?? 0, levels = (int[])m.levels.Clone(), aside = m.aside, wear = (float[])m.wear.Clone(), passed = Passed(m.Core, d.seen, texts) });
                }
                else if (e is Pump p) d.pumps.Add(new PumpData { cell = p.cell, rot = p.rot, ink = p.Ink, paid = p.Paid, id = p.id, used = p.Used });
                else if (e is Crossover x) d.crosses.Add(new CrossData { cell = x.cell, kind = (int)x.kind, rot = x.rot, paid = x.Refund, made = x.Made, id = x.id, decks = x.Hops ? x.decks : 0 });
                else if (e is Vat q) d.vats.Add(new VatData { cell = q.cell, kind = (int)q.kind, rot = q.rot, ink = q.Ink + 1, recipe = q.Recipe + 1, closed = q.Closed, paid = q.Refund, id = q.id, fill = q.Mixes ? 0 : q.Litres + 1 });
                else if (e is Bin t) d.bins.Add(new BinData { cell = t.cell, rot = t.rot, paid = t.Refund, gone = t.Gone, id = t.id });
                else if (e is Turner u) d.turners.Add(new TurnerData { cell = u.cell, rot = u.rot, turns = u.Turns, paid = u.Refund, made = u.Made, id = u.id });
                else if (e is Inspector v) d.inspectors.Add(v.Data(v.cell));
                else if (e is Feeder source) d.feeders.Add(source.Data(source.cell));
                else if (e is GlassPlant y) d.plants.Add(y.Data(y.cell));
                else if (e is Gear gear) d.gears.Add(gear.Data(gear.cell));
                else if (e is Checker k) d.checkers.Add(k.Data(k.cell));
                else if (e is Oval oval) d.ovals.Add(oval.Data());
                else if (e is Sorter sort) d.sorters.Add(sort.Data(sort.cell));
                else if (e is BufferRack r) d.racks.Add(r.Data(r.cell));
                else if (e is LiftStation l) d.lifts.Add(l.Data(l.origin));
                else if (e is Shelf s) d.shelves.Add(new ShelfData { cell = s.origin, rot = s.rot, form = (int)s.kind.form, substance = (int)s.kind.substance, loads = Enumerable.Range(0, Shelf.Slots).Select(i => s.LoadAt(i)?.count ?? 0).ToArray(), id = s.id, least = s.least, endless = s.endless });

            Senses.Pack(g.grid.entities, FactoryGrid.Ground, d.senses, d.gates);
            d.flow = FlowSheet.From(g);
            d.tubes = g.tubes.Save();
            d.recipes = new List<PaintBook.Entry>(g.recipes.Recipes);
            d.restock = g.Restock;
            (d.care, d.sinceBreak) = (g.care.Auto, g.care.Since);
            if (g.LastOrder is var (what, many)) d.repeat.Add(Load(what, many));
            d.floors = Runs(g.floors.Laid);
            d.lines = new List<StoredLine>(g.lines.all);
            d.groups = new List<BeltGroup>(g.groups.all);
            d.zones = new List<ZoneData>(g.zones.all);
            d.marks = new List<MarkData>(g.zones.marks);
            d.lastId = g.grid.LastId;
            d.off = Runs(g.power.Cells.Select(c => new KeyValuePair<Vector2Int, int>(c, 0)));
            foreach (var f in w.trucks) d.fleet.Add(new TruckKindData { type = f.type, color = f.color, track = Runs(f.track.Cells.Select(c => new KeyValuePair<Vector2Int, int>(c, 0))) });
            d.store = Runs(FactoryGrid.Annex.Select(c => new KeyValuePair<Vector2Int, int>(c, 0)));
            d.land = Runs(FactoryGrid.AllLand.Select(c => new KeyValuePair<Vector2Int, int>(c, 0)));

            foreach (var s in g.dock.Stock()) d.dock.Add(Load(s.Key, s.Value));
            foreach (var e in w.docks)
            {
                var n = new EntryData { cell = e.cell, rot = e.rot, form = (int)e.Wanted.form, substance = (int)e.Wanted.substance, paid = e.Refund, id = e.id, sent = e.Sent, stopped = e.Stopped, open = e.open };
                if (e != g.dock) foreach (var s in e.Stock()) n.table.Add(Load(s.Key, s.Value));
                d.entries.Add(n);
            }
            foreach (var f in w.trucks) if (f.Load is { thing: null }) d.carried.Add(Load(f.Load.kind, f.Load.count, -1, f.Load.paid));
            foreach (var (bay, load) in w.yard.Landings()) d.yard.Add(Load(load.kind, load.count, bay, load.paid));
            foreach (var t in w.yard.Trucks()) d.trucks.Add(new TruckData { loads = t.ConvertAll(l => Load(l.kind, l.count, -1, l.paid)) });
            g.orders.Save(d);
            return d;
        }

        static List<FloorData> Runs(IEnumerable<KeyValuePair<Vector2Int, int>> cells)
        {
            var all = new List<FloorData>();
            FloorData run = null;
            foreach (var c in cells.OrderBy(c => c.Key.y).ThenBy(c => c.Key.x))
            {
                if (run != null && run.finish == c.Value && run.cell.y == c.Key.y && run.cell.x + run.length == c.Key.x) { run.length++; continue; }
                all.Add(run = new FloorData { cell = c.Key, length = 1, finish = c.Value });
            }
            return all;
        }

        // ---------- Voltar a montar ----------

        /// <summary>
        /// Dá à fábrica a forma guardada, antes de se montar seja o que for. Devolve onde fica a entrega. Uma fábrica da
        /// versão 1 fica com o tamanho e os níveis que tinha.
        /// </summary>
        public (Vector2Int exit, int way) Shape()
        {
            if (version < 2 || land.Count == 0)
            {
                FactoryGrid.SetSize(Mathf.Clamp(width, FactoryGrid.MinWidth, FactoryGrid.MaxSize), Mathf.Clamp(height, FactoryGrid.MinHeight, FactoryGrid.MaxSize));
                FactoryGrid.SetLevels(levels);
                return (Delivery.Home, 1);
            }
            var cells = new HashSet<Vector2Int>();
            foreach (var r in land) for (int i = 0; i < r.length && i < 1000; i++) cells.Add(r.cell + new Vector2Int(i, 0));
            // A entrada e a entrega têm sempre de ter chão.
            var (entry, into) = FirstEntry();
            foreach (var c in Dock.Footprint(entry, into)) cells.Add(c);
            cells.Add(entry + Dir.Cell(into));
            foreach (var c in Delivery.Footprint(exit, exitWay)) for (int l = FactoryGrid.Level(c); l >= 0; l--) cells.Add(FactoryGrid.On(l - FactoryGrid.Level(c), c));
            var more = (store ?? new List<FloorData>()).SelectMany(r => Enumerable.Range(0, Mathf.Clamp(r.length, 0, 1000)).Select(i => r.cell + new Vector2Int(i, 0)));
            FactoryGrid.SetLand(cells, Mathf.Clamp(storeNorth, 12, 200), more);
            return (exit, exitWay & 3);
        }

        /// <summary>Onde fica a primeira entrada. Uma entrada fora do rés do chão não faz sentido: volta ao sítio do costume.</summary>
        public (Vector2Int cell, int rot) FirstEntry() => version > 1 && entries != null && entries.Count > 0 && FactoryGrid.Level(entries[0].cell) == 0 ? (entries[0].cell, entries[0].rot & 3) : (Dock.Home, 1);

        /// <summary>
        /// Monta tudo outra vez numa fábrica acabada de criar, já com o tamanho certo. O que não fizer sentido fica de
        /// fora sem estragar o resto. Devolve quantas coisas ficaram de fora.
        /// </summary>
        public int Into(Game g)
        {
            int lost = 0;
            void Try(string what, Action a)
            {
                try { a(); }
                catch (Exception e) { lost++; Debug.LogWarning($"Fábrica guardada, {what}: {e.Message}"); }
            }
            void Need(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
            void Room(IEnumerable<Vector2Int> cells, Predicate<Vector2Int> inside) =>
                Need(cells.All(c => inside(c) && g.grid[c] == null), "não cabe no sítio onde estava");

            // Peças que já não cabem onde estavam: vão para a estante ou vêm outra vez de camião, no fim.
            var loose = new List<(RawKind kind, int count)>();
            void Over(RawKind kind, int n) { if (n > 0) loose.Add((kind, n)); }

            g.grid.Seen(lastId);
            var used = new HashSet<int>(g.grid.entities.Select(e => e.id));
            // Um número repetido ou em falta é trocado por um novo.
            int Id(int id) => id > 0 && used.Add(id) ? id : 0;

            foreach (var l in lifts) Try("elevador", () =>
            {
                Need(Real<LiftKind>(l.kind), "tipo desconhecido");
                var at = LiftStation.Footprint((LiftKind)l.kind, l.cell, l.rot, l.era == 0);
                int tall = LiftStation.Reach((LiftKind)l.kind, l.cell, l.rot, l.era == 0);
                Need(tall > 1, "já não chega a nenhum nível");
                Room(Enumerable.Range(0, tall).SelectMany(n => at.Select(c => FactoryGrid.On(n, c))), FactoryGrid.Inside);
                var s = LiftStation.From(l, l.cell, l.rot, g.world);
                s.id = Id(l.id);
                g.grid.Add(s);
            });
            foreach (var o in ovals ?? new List<OvalData>()) Try("tapete oval", () =>
            {
                Need(o.length >= Oval.Shortest && o.length <= Oval.Longest, "tamanho desconhecido");
                Room(Oval.Footprint(o.cell, o.rot, o.length), FactoryGrid.Inside);
                g.grid.Add(new Oval(o, g.world) { id = Id(o.id) });
            });
            foreach (var e in (entries ?? new List<EntryData>()).Skip(1)) Try("entrada", () =>
            {
                var kind = Kind(e.form, e.substance);
                Need(FactoryGrid.Level(e.cell) == 0, "só há entradas no rés do chão");
                Room(Dock.Footprint(e.cell, e.rot), FactoryGrid.Inside);
                var made = g.PutDock(kind, e.cell, e.rot, Mathf.Max(1, e.paid), Id(e.id), e.open);
                made.Sent = e.sent;
                made.Halt(e.stopped);
                foreach (var s in e.table ?? new List<LoadData>()) if (s.count > 0) Over(Kind(s.form, s.substance), made.Unload(Kind(s.form, s.substance), s.count));
            });
            // As máquinas continuam ligadas aos desenhos do jogador. Os que ele já apagou vêm do ficheiro.
            var mine = designs.ConvertAll(b => g.library.Find(b.id) ?? b);
            var read = new PartShape[seen?.Count ?? 0];
            foreach (var m in machines) Try("máquina", () =>
            {
                Room(Machine.Footprint(m.cell, m.rot, mine[m.design]), FactoryGrid.Inside);
                var made = new Machine(mine[m.design], m.cell, m.rot, g.world, m.paid, m.made, m.aside) { id = Id(m.id) };
                if (m.tap > 0 && m.tap <= BoothRoof.Inlets) made.Chosen = m.tap - 1; else if (m.test > 0) made.oldInlet = Mathf.Min(m.test - 1, 2);
                made.SetArm(m.arm);
                made.SetLevels(m.levels);
                made.SetDrive(m.drive);
                made.SetWear(m.wear);
                made.SetExtras(m.oil - 1, m.eye - 1, m.caught, m.clamp);
                made.grain?.Set(m.grain);
                Remember(made.Core, m.passed, read);
                FactoryGrid.Paint(made.go, FactoryGrid.Level(m.cell));
                g.grid.Add(made);
            });
            foreach (var p in pumps ?? new List<PumpData>()) Try("bomba de tinta", () =>
            {
                Room(new[] { p.cell }, FactoryGrid.Inside);
                g.grid.Add(new Pump(Mathf.Max(0, p.ink), p.cell, p.rot, g.world, Mathf.Max(0, p.paid), p.used) { id = Id(p.id) });
            });
            foreach (var x in crosses ?? new List<CrossData>()) Try("cruzamento de tapetes", () =>
            {
                Need(Real<CrossKind>(x.kind), "tipo desconhecido");
                Room(Crossover.Footprint((CrossKind)x.kind, x.cell, x.rot), FactoryGrid.Inside);
                g.grid.Add(new Crossover((CrossKind)x.kind, x.cell, x.rot, g.world, Mathf.Max(0, x.paid), Mathf.Max(0, x.made), x.decks) { id = Id(x.id) });
            });
            Try("receitas de tinta", () => g.recipes.Restore(recipes));
            foreach (var q in vats ?? new List<VatData>()) Try("misturadora ou depósito de tinta", () =>
            {
                Need(Real<VatKind>(q.kind), "tipo desconhecido");
                Room(Vat.Footprint((VatKind)q.kind, q.cell, q.rot), FactoryGrid.Inside);
                var made = new Vat((VatKind)q.kind, q.cell, q.rot, g.world, Mathf.Max(0, q.paid)) { id = Id(q.id), Closed = q.closed, Recipe = Paints.Exists(q.recipe - 1) ? q.recipe - 1 : -1 };
                if (!made.Mixes && Paints.Exists(q.ink - 1)) made.Put(q.ink - 1, q.fill > 0 ? q.fill - 1 : Balance.TankLitres, true);
                g.grid.Add(made);
            });
            foreach (var b in bins ?? new List<BinData>()) Try("lixo", () =>
            {
                Room(new[] { b.cell }, FactoryGrid.Inside);
                g.grid.Add(new Bin(b.cell, b.rot, g.world, Mathf.Max(0, b.paid), Mathf.Max(0, b.gone)) { id = Id(b.id) });
            });
            foreach (var t in turners ?? new List<TurnerData>()) Try("mesa giratória", () =>
            {
                Room(new[] { t.cell }, FactoryGrid.Inside);
                g.grid.Add(new Turner(t.turns, t.cell, t.rot, g.world, Mathf.Max(0, t.paid), Mathf.Max(0, t.made)) { id = Id(t.id) });
            });
            foreach (var v in inspectors ?? new List<InspectorData>()) Try("inspeção", () =>
            {
                Room(new[] { v.cell }, FactoryGrid.Inside);
                g.grid.Add(new Inspector(v, v.cell, v.rot, g.world) { id = Id(v.id) });
            });
            foreach (var f in feeders ?? new List<FeederData>()) Try("fonte de material", () =>
            {
                Room(new[] { f.cell }, FactoryGrid.Inside);
                g.grid.Add(new Feeder(f, f.cell, f.rot, g.world) { id = Id(f.id) });
            });
            foreach (var s in senses ?? new List<SenseData>()) Try("automatização", () =>
            {
                Need(Senses.Real(s), "tipo desconhecido");
                if (Sense.OnBelt((SenseKind)s.kind)) return;
                Room(new[] { s.cell }, FactoryGrid.Inside);
                s.id = Id(s.id);
                g.grid.Add(new SenseBox(s, s.cell, s.side, g.world));
            });
            foreach (var k in checkers ?? new List<CheckerData>()) Try("controlo", () =>
            {
                Room(Checker.Footprint(k.cell, k.rot), FactoryGrid.Inside);
                g.grid.Add(new Checker(k, k.cell, k.rot, g.world) { id = Id(k.id) });
            });
            foreach (var k in sorters ?? new List<SorterData>()) Try("separador", () =>
            {
                Room(Sorter.Footprint(k.cell, k.rot), FactoryGrid.Inside);
                g.grid.Add(new Sorter(k, k.cell, k.rot, g.world) { id = Id(k.id) });
            });
            foreach (var r in racks ?? new List<RackData>()) Try("pulmão", () =>
            {
                var size = new RackSize(r.length, r.width, r.height);
                Room(BufferRack.Footprint(r.cell, r.rot, size), FactoryGrid.Inside);
                Room(BufferRack.Above(r.cell, r.rot, size), FactoryGrid.Inside);
                g.grid.Add(new BufferRack(r, r.cell, r.rot, g.world) { id = Id(r.id) });
            });
            foreach (var p in plants ?? new List<PlantData>()) Try("máquina de vidro", () =>
            {
                Need(Real<PlantKind>(p.kind), "tipo desconhecido");
                Room(GlassPlant.Footprint(p.cell, p.rot), FactoryGrid.Inside);
                g.grid.Add(new GlassPlant(p, p.cell, p.rot, g.world) { id = Id(p.id) });
            });
            // A embalagem pequena deixou de haver, e a de agora é maior: só no fim se sabe se há lugar para ela.
            foreach (var p in gears ?? new List<GearData>()) if (p.kind != (int)GearKind.Embalar) Try("máquina do fim da linha", () =>
            {
                Need(Real<GearKind>(p.kind), "tipo desconhecido");
                Room(Gear.Footprint((GearKind)p.kind, p.cell, p.rot), FactoryGrid.Inside);
                p.id = Id(p.id);
                g.grid.Add(Gear.Make(p, p.cell, p.rot, g.world));
            });
            Try("tubos de tinta", () => lost += g.tubes.Load(tubes));
            foreach (var b in belts) Try("tapete", () =>
            {
                Need(Real<ConveyorKind>(b.kind) && Real<CornerKind>(b.corner), "tipo desconhecido");
                Need(b.deck >= 0 && b.deck <= FactoryGrid.Decks && Climb.Sound(b.climb), "altura desconhecida");
                Room(b.climb == 0 ? new[] { FactoryGrid.Up(b.cell, b.deck) } : new[] { FactoryGrid.Up(b.cell, b.deck), FactoryGrid.Up(b.cell, b.deck + 1) }, FactoryGrid.Inside);
                var made = b.Make(b.cell, g.world);
                made.id = Id(b.id);
                g.grid.Add(made);
            });
            foreach (var s in senses ?? new List<SenseData>()) if (Senses.Real(s) && Sense.OnBelt((SenseKind)s.kind)) Try("automatização", () =>
            {
                s.id = Id(s.id);
                Need(Senses.Hang(g.grid, s, FactoryGrid.Up(s.cell, s.deck), 0), "falta o tapete onde estava");
            });
            foreach (var x in gates ?? new List<GateData>()) Try("espera por sinais", () => Senses.Apply(g.grid, x, FactoryGrid.Up(x.cell, x.deck)));
            foreach (var s in shelves) Try("estante", () =>
            {
                var kind = Kind(s.form, s.substance);
                Room(Shelf.Footprint(s.cell, s.rot), FactoryGrid.InStore);
                var t = g.warehouse.Add(kind, s.cell, s.rot, g.world, Id(s.id), s.endless);
                if (s.endless) return;
                t.Fill(s.loads);
                t.least = Mathf.Clamp(s.least, 0, Shelf.Capacity) / Warehouse.LoadSize * Warehouse.LoadSize;
            });
            Try("chão", () => g.floors.Restore(floors));
            foreach (var l in lines) Try("linha guardada", () =>
            {
                Need(l.Sound, "não dá para ler");
                g.lines.all.Add(l);
            });
            Try("grupos de tapetes", () => g.groups.Load(groups));
            Try("zonas", () => g.zones.Load(zones, marks, Id));
            Try("zonas desligadas", () => g.power.Restore(off));
            Try("trajetos", () =>
            {
                var w = g.warehouse;
                void Draw(Forklift f, List<FloorData> runs)
                {
                    if (runs != null && runs.Count > 0) f.track.Paint(runs.SelectMany(r => Enumerable.Range(0, Mathf.Clamp(r.length, 0, 1000)).Select(i => r.cell + new Vector2Int(i, 0))).ToList(), false);
                }
                var mine = fleet?.Where(k => k.type >= 0 && k.type < Forklift.Types).Take(Warehouse.MaxTrucks).ToList();
                if (mine == null || mine.Count == 0)
                {
                    Draw(w.feeder, trackYellow);
                    Draw(w.receiver, trackOrange);
                    return;
                }
                w.SetTrucks(mine.Select(k => (k.type, k.color)).ToList());
                for (int i = 0; i < mine.Count; i++) Draw(w.trucks[i], mine[i].track);
            });
            Try("contas", () => g.accounts.Load(accounts));

            if (entries != null && entries.Count > 0) { g.dock.Sent = entries[0].sent; g.dock.Halt(entries[0].stopped); }
            Try("material em uso", () => g.warehouse.Wanted = Kind(wantedForm, wantedSubstance));
            foreach (var s in dock) Try("entrada", () => { if (s.count > 0) Over(Kind(s.form, s.substance), g.dock.Unload(Kind(s.form, s.substance), s.count)); });
            var again = new List<(RawKind kind, int count, int paid)>();
            foreach (var l in loose)
                for (int n = g.warehouse.Store(l.kind, l.count); n > 0; n -= Warehouse.LoadSize) again.Add((l.kind, Mathf.Min(n, Warehouse.LoadSize), 0));
            // O que ia nos garfos volta para a estante. Se ela já estiver cheia, vem outra vez de camião.
            foreach (var s in carried) Try("empilhadora", () =>
            {
                int over = g.warehouse.Store(Kind(s.form, s.substance), Mathf.Min(s.count, Warehouse.LoadSize));
                if (over > 0) again.Add((Kind(s.form, s.substance), over, Mathf.Max(0, s.paid)));
            });
            foreach (var s in yard) Try("pátio", () =>
            {
                int n = Mathf.Clamp(s.count, 1, Warehouse.LoadSize);
                if (!g.warehouse.yard.Land(s.bay, Kind(s.form, s.substance), n, Mathf.Max(0, s.paid))) again.Add((Kind(s.form, s.substance), n, Mathf.Max(0, s.paid)));
            });
            foreach (var l in again) g.warehouse.yard.Send(new List<(RawKind kind, int count, int paid)> { l });
            foreach (var t in trucks) Try("camião", () =>
            {
                var loads = new List<(RawKind kind, int count, int paid)>();
                foreach (var s in t.loads) loads.Add((Kind(s.form, s.substance), Mathf.Clamp(s.count, 1, Warehouse.LoadSize), Mathf.Max(0, s.paid)));
                Need(loads.Count is 1 or 2, "carga impossível");
                g.warehouse.yard.Send(loads);
            });
            Try("pedidos", () => g.orders.Load(this));
            g.included = Mathf.Clamp(included, 0, Balance.SimpleCubes);
            // Uma fábrica de antes disto não o tem: conta-se o material que ainda lá está.
            g.freeHalves = Mathf.Clamp(Mathf.Max(freeHalves, g.included), 0, 2 * Balance.SimpleCubes);
            g.Restock = restock;
            (g.care.Auto, g.care.Since) = (care, sinceBreak <= 0 ? 99 : sinceBreak);
            Try("última encomenda", () => { if (repeat != null && repeat.Count > 0 && Array.IndexOf(Warehouse.Amounts, repeat[0].count) >= 0) g.LastOrder = (Kind(repeat[0].form, repeat[0].substance), repeat[0].count); });
            Try("estante de peças", () => { foreach (var o in g.orders.projectParts) for (int i = 0; i < o.delivered; i++) g.shelf.Add(o, o.target); });
            foreach (var p in gears ?? new List<GearData>()) if (p.kind == (int)GearKind.Embalar) Try("embalagem pequena", () =>
            {
                bool room = Gear.Footprint(GearKind.EmbalarGrande, p.cell, p.rot).All(c => g.grid[c] == null) && g.RefuseGear(GearKind.EmbalarGrande, p.cell, p.rot) == null;
                if (!room) money += Mathf.Max(0, p.paid);
                Need(room, "a embalagem de agora não cabe no sítio dela: o dinheiro foi devolvido");
                p.id = Id(p.id);
                g.grid.Add(Gear.Make(p, p.cell, p.rot, g.world));
            });
            return lost;
        }
    }
}
