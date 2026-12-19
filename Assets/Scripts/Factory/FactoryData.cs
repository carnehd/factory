using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Tudo o que se guarda da fábrica. Os enums vão em número, por isso os valores novos entram sempre no fim.
    /// Ficam de fora as peças que vão a meio: nos tapetes, nas máquinas e nos elevadores.
    /// </summary>
    [Serializable]
    public sealed class FactoryData
    {
        /// <summary>Aumenta quando um ficheiro antigo precisar de ser convertido ao abrir.</summary>
        public const int Current = 1;

        [Serializable] public sealed class BeltData { public Vector2Int cell; public int outs, kind, corner, next; public bool free; }
        [Serializable] public sealed class MachineData { public Vector2Int cell; public int rot, design, paid, made; }
        [Serializable] public sealed class LiftData { public Vector2Int cell; public int rot, kind; public bool down; public int[] routes; }
        [Serializable] public sealed class ShelfData { public Vector2Int cell; public int rot, form, substance; public int[] loads; }
        /// <summary>Uma fila de células seguidas com o mesmo chão.</summary>
        [Serializable] public sealed class FloorData { public Vector2Int cell; public int length, finish; }
        [Serializable] public sealed class LoadData { public int form, substance, count, bay; }
        [Serializable] public sealed class TruckData { public List<LoadData> loads = new List<LoadData>(); }
        [Serializable] public sealed class OrderData { public string title; public int delivered, special, form, substance, quantity, price; public List<ToolStep> steps; }

        public int version;
        public int width, height, levels, level;
        public int money, delivered, wrong;
        public int wantedForm, wantedSubstance;
        public List<BeltData> belts = new List<BeltData>();
        /// <summary>Os desenhos que estão montados, mesmo os que já foram apagados da lista do jogador.</summary>
        public List<MachineBlueprint> designs = new List<MachineBlueprint>();
        public List<MachineData> machines = new List<MachineData>();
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

        static LoadData Load(RawKind k, int count, int bay = -1) => new LoadData { form = (int)k.form, substance = (int)k.substance, count = count, bay = bay };
        static bool Real<T>(int v) where T : Enum => Enum.IsDefined(typeof(T), v);
        static RawKind Kind(int form, int substance)
        {
            if (!Real<RawForm>(form) || !Real<Substance>(substance)) throw new ArgumentException("material desconhecido");
            return new RawKind((RawForm)form, (Substance)substance);
        }

        // ---------- Tirar da fábrica ----------

        public static FactoryData From(Game g)
        {
            var w = g.warehouse;
            var d = new FactoryData
            {
                version = Current, width = FactoryGrid.Width, height = FactoryGrid.Height, levels = FactoryGrid.Levels, level = g.ViewLevel,
                money = g.Money, delivered = g.Delivered, wrong = g.Wrong,
                wantedForm = (int)w.Wanted.form, wantedSubstance = (int)w.Wanted.substance
            };
            foreach (var e in g.grid.entities)
                if (e is Belt b) d.belts.Add(new BeltData { cell = b.cell, outs = b.outs, kind = (int)b.kind, corner = (int)b.corner, next = b.nextOut, free = b.free });
                else if (e is Machine m)
                {
                    int i = d.designs.IndexOf(m.bp);
                    if (i < 0) { i = d.designs.Count; d.designs.Add(m.bp); }
                    d.machines.Add(new MachineData { cell = m.center, rot = m.rot, design = i, paid = m.Refund, made = m.Made });
                }
                else if (e is LiftStation l) d.lifts.Add(new LiftData { cell = l.origin, rot = l.rot, kind = (int)l.kind, down = l.down, routes = Enumerable.Range(0, FactoryGrid.Levels).Select(l.Route).ToArray() });
                else if (e is Shelf s) d.shelves.Add(new ShelfData { cell = s.origin, rot = s.rot, form = (int)s.kind.form, substance = (int)s.kind.substance, loads = Enumerable.Range(0, Shelf.Slots).Select(i => s.LoadAt(i)?.count ?? 0).ToArray() });

            FloorData run = null;
            foreach (var c in g.floors.Laid.OrderBy(c => c.Key.y).ThenBy(c => c.Key.x))
            {
                if (run != null && run.finish == c.Value && run.cell.y == c.Key.y && run.cell.x + run.length == c.Key.x) { run.length++; continue; }
                d.floors.Add(run = new FloorData { cell = c.Key, length = 1, finish = c.Value });
            }

            foreach (var s in g.dock.Stock()) d.dock.Add(Load(s.Key, s.Value));
            foreach (var f in new[] { w.feeder, w.receiver }) if (f.Load != null) d.carried.Add(Load(f.Load.kind, f.Load.count));
            foreach (var (bay, load) in w.yard.Landings()) d.yard.Add(Load(load.kind, load.count, bay));
            foreach (var t in w.yard.Trucks()) d.trucks.Add(new TruckData { loads = t.ConvertAll(l => Load(l.kind, l.count)) });
            g.orders.Save(d);
            return d;
        }

        // ---------- Voltar a montar ----------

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

            foreach (var l in lifts) Try("elevador", () =>
            {
                Need(Real<LiftKind>(l.kind), "tipo desconhecido");
                var at = LiftStation.Footprint((LiftKind)l.kind, l.cell, l.rot);
                Room(Enumerable.Range(0, FactoryGrid.Levels).SelectMany(n => at.Select(c => FactoryGrid.On(n, c))), FactoryGrid.Inside);
                var s = new LiftStation((LiftKind)l.kind, l.down, l.cell, l.rot, g.world);
                for (int i = 0; i < FactoryGrid.Levels && i < l.routes.Length; i++) s.SetRoute(i, l.routes[i]);
                g.grid.Add(s);
            });
            // As máquinas continuam ligadas aos desenhos do jogador. Os que ele já apagou vêm do ficheiro.
            var mine = designs.ConvertAll(b => g.library.Find(b.id) ?? b);
            foreach (var m in machines) Try("máquina", () =>
            {
                Room(Machine.Footprint(m.cell, m.rot), FactoryGrid.Inside);
                var made = new Machine(mine[m.design], m.cell, m.rot, g.world, m.paid, m.made);
                FactoryGrid.Paint(made.go, FactoryGrid.Level(m.cell));
                g.grid.Add(made);
            });
            foreach (var b in belts) Try("tapete", () =>
            {
                Need(Real<ConveyorKind>(b.kind) && Real<CornerKind>(b.corner), "tipo desconhecido");
                Room(new[] { b.cell }, FactoryGrid.Inside);
                g.grid.Add(new Belt(b.cell, g.world) { outs = b.outs & 15, kind = (ConveyorKind)b.kind, corner = (CornerKind)b.corner, nextOut = b.next & 3, free = b.free });
            });
            foreach (var s in shelves) Try("estante", () =>
            {
                var kind = Kind(s.form, s.substance);
                Room(Shelf.Footprint(s.cell, s.rot), FactoryGrid.InStore);
                g.warehouse.Add(kind, s.cell, s.rot, g.world).Fill(s.loads);
            });
            Try("chão", () => g.floors.Restore(floors));

            Try("material em uso", () => g.warehouse.Wanted = Kind(wantedForm, wantedSubstance));
            foreach (var s in dock) Try("entrada", () => { if (s.count > 0) g.dock.Unload(Kind(s.form, s.substance), s.count); });
            var again = new List<(RawKind kind, int count)>();
            // O que ia nos garfos volta para a estante. Se ela já estiver cheia, vem outra vez de camião.
            foreach (var s in carried) Try("empilhadora", () =>
            {
                int over = g.warehouse.Store(Kind(s.form, s.substance), Mathf.Min(s.count, Warehouse.LoadSize));
                if (over > 0) again.Add((Kind(s.form, s.substance), over));
            });
            foreach (var s in yard) Try("pátio", () =>
            {
                int n = Mathf.Clamp(s.count, 1, Warehouse.LoadSize);
                if (!g.warehouse.yard.Land(s.bay, Kind(s.form, s.substance), n)) again.Add((Kind(s.form, s.substance), n));
            });
            foreach (var l in again) g.warehouse.yard.Send(new List<(RawKind kind, int count)> { l });
            foreach (var t in trucks) Try("camião", () =>
            {
                var loads = new List<(RawKind kind, int count)>();
                foreach (var s in t.loads) loads.Add((Kind(s.form, s.substance), Mathf.Clamp(s.count, 1, Warehouse.LoadSize)));
                Need(loads.Count is 1 or 2, "carga impossível");
                g.warehouse.yard.Send(loads);
            });
            Try("pedidos", () => g.orders.Load(this));
            Try("estante de peças", () => { foreach (var o in g.orders.projectParts) for (int i = 0; i < o.delivered; i++) g.shelf.Add(o, o.target); });
            return lost;
        }
    }
}
