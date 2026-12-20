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
        [Serializable] public sealed class LinkData { public Vector2Int cell; public int way; }

        public string name;
        /// <summary>De onde saiu, e o tamanho.</summary>
        public Vector2Int home, size;
        public int level;
        public List<FactoryData.BeltData> belts = new List<FactoryData.BeltData>();
        public List<MachineBlueprint> designs = new List<MachineBlueprint>();
        public List<FactoryData.MachineData> machines = new List<FactoryData.MachineData>();
        public List<FactoryData.LiftData> lifts = new List<FactoryData.LiftData>();
        /// <summary>Tapetes de fora que entregavam a esta linha, e para que lado.</summary>
        public List<LinkData> links = new List<LinkData>();

        /// <summary>O que se recebe se for vendida: o mesmo que apagar tudo uma coisa de cada vez.</summary>
        public int Value => belts.Count(b => !b.free) * Belt.Price + machines.Sum(m => m.paid);

        static string Some(int n, string one, string many) => n == 0 ? null : n == 1 ? "1 " + one : n + " " + many;
        public string Contents => string.Join(", ", new[] { Some(machines.Count, "máquina", "máquinas"), Some(belts.Count, "tapete", "tapetes"), Some(lifts.Count, "elevador", "elevadores") }.Where(t => t != null));

        public bool Sound => belts.Count + machines.Count + lifts.Count > 0 && machines.All(m => m.design >= 0 && m.design < designs.Count)
            && belts.All(b => Enum.IsDefined(typeof(ConveyorKind), b.kind) && Enum.IsDefined(typeof(CornerKind), b.corner)) && lifts.All(l => Enum.IsDefined(typeof(LiftKind), l.kind) && l.routes != null);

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

        public static int Turn(int outs, int turn) { turn &= 3; return (outs << turn | outs >> (4 - turn)) & 15; }
    }

    /// <summary>Linhas guardadas. Enquanto estão guardadas não produzem nem gastam luz, água ou manutenção, e voltar a pô-las é grátis.</summary>
    public sealed class Lines
    {
        readonly Game game;
        public readonly List<StoredLine> all = new List<StoredLine>();

        public Lines(Game game) => this.game = game;

        static Vector2Int Flat(Vector2Int c) => new Vector2Int(c.x, FactoryGrid.Z(c));

        string NewName()
        {
            for (int i = 1; ; i++) if (!all.Exists(l => l.name == "Linha " + i)) return "Linha " + i;
        }

        /// <summary>Tira da fábrica o que este retângulo apanha, nem que seja em parte, e guarda-o. Null se não há nada.</summary>
        public StoredLine Store(int level, RectInt r)
        {
            var set = game.power.Touched(level, r);
            if (set.Count == 0) return null;
            // Pela ordem em que estão na fábrica, para o ficheiro sair sempre igual.
            var things = game.grid.entities.Where(set.Contains).ToList();
            var cells = things.SelectMany(e => e.cells).Select(Flat).ToList();
            var min = cells.Aggregate(Vector2Int.Min);
            var line = new StoredLine { name = NewName(), home = min, size = cells.Aggregate(Vector2Int.Max) - min + Vector2Int.one, level = level };
            foreach (var e in things)
                if (e is Belt b) line.belts.Add(new FactoryData.BeltData { cell = Flat(b.cell) - min, outs = b.outs, kind = (int)b.kind, corner = (int)b.corner, next = b.nextOut, free = b.free });
                else if (e is Machine m)
                {
                    int i = line.designs.IndexOf(m.bp);
                    if (i < 0) { i = line.designs.Count; line.designs.Add(m.bp); }
                    line.machines.Add(new FactoryData.MachineData { cell = Flat(m.center) - min, rot = m.rot, design = i, paid = m.Refund, made = m.Made });
                }
                else if (e is LiftStation l) line.lifts.Add(new FactoryData.LiftData { cell = l.origin - min, rot = l.rot, kind = (int)l.kind, down = l.down, routes = Enumerable.Range(0, l.Levels).Select(l.Route).ToArray() });
            foreach (var e in game.grid.entities)
                if (e is Belt b && !set.Contains(b) && FactoryGrid.Level(b.cell) == level)
                    for (int d = 0; d < 4; d++)
                        if (b.HasOut(d) && game.grid[b.cell + Dir.Cell(d)] is Entity to && set.Contains(to)) line.links.Add(new StoredLine.LinkData { cell = Flat(b.cell) - min, way = d });
            foreach (var e in things) game.grid.Remove(e);
            all.Add(line);
            Settle(line);
            return line;
        }

        void Settle(StoredLine line)
        {
            if (line.lifts.Count > 0) { Floors.Build(game.world, game.grid); game.floors.Fit(); }
            game.DropLooseOuts();
            game.RefreshBelts();
        }

        /// <summary>Todas as células que a linha ocupa neste sítio, se cabem, e para que lado anda cada uma, ou -1.</summary>
        public bool Fits(StoredLine line, int level, Vector2Int spot, int turn, List<(Vector2Int cell, bool ok, int way)> cells = null)
        {
            bool all = true;
            void Cell(Vector2Int c, bool ok, int way) { all &= ok; cells?.Add((c, ok, way)); }
            foreach (var b in line.belts)
            {
                var c = FactoryGrid.On(level, line.At(b.cell, spot, turn));
                int outs = StoredLine.Turn(b.outs, turn), way = -1;
                for (int d = 0; d < 4; d++) if (outs == 1 << d) way = d;
                Cell(c, game.grid.Free(c), way);
            }
            foreach (var m in line.machines)
                foreach (var c in Machine.Footprint(FactoryGrid.On(level, line.At(m.cell, spot, turn)), m.rot + turn)) Cell(c, game.grid.Free(c), -1);
            foreach (var l in line.lifts)
            {
                var at = line.At(l.cell, spot, turn);
                // Tem de chegar ao nível da linha, senão fica sem ligação a ela.
                bool ok = game.CanPlaceLift((LiftKind)l.kind, at, l.rot + turn) && LiftStation.Reach((LiftKind)l.kind, at, l.rot + turn & 3) > level;
                foreach (var c in LiftStation.Footprint((LiftKind)l.kind, at, l.rot + turn)) Cell(FactoryGrid.On(level, c), ok, -1);
            }
            return all;
        }

        /// <summary>Volta a montar a linha neste sítio, sem custos. Falso, sem mexer em nada, se não couber.</summary>
        public bool Put(StoredLine line, int level, Vector2Int spot, int turn)
        {
            if (!all.Contains(line) || !Fits(line, level, spot, turn)) return false;
            turn &= 3;
            var put = new HashSet<Entity>();
            void Add(Entity e) { game.grid.Add(e); put.Add(e); }
            foreach (var l in line.lifts)
            {
                var s = new LiftStation((LiftKind)l.kind, l.down, line.At(l.cell, spot, turn), l.rot + turn & 3, game.world);
                for (int i = 0; i < s.Levels && i < l.routes.Length; i++) s.SetRoute(i, l.routes[i]);
                Add(s);
            }
            foreach (var m in line.machines)
            {
                var bp = line.designs[m.design];
                var made = new Machine(game.library.Find(bp.id) ?? bp, FactoryGrid.On(level, line.At(m.cell, spot, turn)), m.rot + turn & 3, game.world, m.paid, m.made);
                FactoryGrid.Paint(made.go, level);
                Add(made);
            }
            foreach (var b in line.belts)
                Add(new Belt(FactoryGrid.On(level, line.At(b.cell, spot, turn)), game.world) { outs = StoredLine.Turn(b.outs, turn), kind = (ConveyorKind)b.kind, corner = (CornerKind)b.corner, nextOut = b.next + turn & 3, free = b.free });
            all.Remove(line);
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
                        var c = b.cell + Dir.Cell(d);
                        if (b.HasOut(d) && !Takes(grid[c], c, d)) b.outs &= ~(1 << d);
                    }
            foreach (var l in line.links)
            {
                int d = l.way + turn & 3;
                var c = at(l.cell);
                // Noutro sítio, um tapete que já vai para outro lado não passa a divisor sem o jogador pedir.
                if (!(grid[c] is Belt b) || put.Contains(b) || (!same && b.outs != 0)) continue;
                var to = c + Dir.Cell(d);
                if (grid[to] is Entity e && put.Contains(e) && Takes(e, to, d)) b.outs |= 1 << d;
            }
            foreach (var b in grid.entities.OfType<Belt>().ToList())
            {
                if (b.outs != 0 || FactoryGrid.Level(b.cell) != level) continue;
                int d = Flow(b);
                if (d < 0) continue;
                var to = b.cell + Dir.Cell(d);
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
                var from = game.grid[b.cell - Dir.Cell(d)];
                if (!(from is Belt n && n.HasOut(d)) && !(from is IEmitter m && m.EmitsTo(b.cell, d))) continue;
                if (found >= 0) return -1;
                found = d;
            }
            return found;
        }
    }
}
