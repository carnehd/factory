using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Tapetes de 2 e 3 células de largura. Cada célula continua a ser um tapete, com a sua peça: um tapete largo são faixas lado
    /// a lado. Na primeira fila as peças espalham-se pelas faixas e na última juntam-se na que tem saída, sobre rolos.
    /// Cada célula sabe a faixa e a direção. As filas, os cantos e as saídas de dentro fazem-se aqui, a partir disso.
    /// </summary>
    public static class BeltLanes
    {
        /// <summary>Uma fila de células de um lado ao outro ou, num canto, o quadrado inteiro.</summary>
        public sealed class Row
        {
            public readonly List<Belt> cells = new List<Belt>();
            /// <summary>Da faixa principal: a primeira e a última célula.</summary>
            public Belt first, last;
            public int wide, side, a, b;
            public Vector3 mid;
            public Row next, prev;
            public bool Corner => a != b;
        }

        /// <summary>O sítio de uma célula na curva de um canto largo.</summary>
        public sealed class Bend
        {
            public Vector3 pivot;
            public int a, b, index, count;

            public void Eval(float t, out Vector3 pos, out Quaternion rot)
            {
                float f = (index + t) / count, ang = f * Mathf.PI / 2, r = count / 2f;
                pos = pivot - Dir.World(b) * (r * Mathf.Cos(ang)) + Dir.World(a) * (r * Mathf.Sin(ang));
                rot = Quaternion.Slerp(Dir.Yaw(a), Dir.Yaw(b), f);
            }
        }

        // ---------- O que cada célula guarda ----------

        /// <summary>Largura, faixa, lado e direções num só número. Zero é um tapete de uma célula.</summary>
        static int Pack(int wide, int lane, int side, int a, int b) => wide | lane << 2 | (side > 0 ? 16 : 0) | (a & 3) << 5 | (b & 3) << 7;
        public static int Turn(int lanes, int turn) => lanes == 0 ? 0 : lanes & 31 | ((lanes >> 5) + turn & 3) << 5 | ((lanes >> 7) + turn & 3) << 7;

        /// <summary>As células de um canto, faixa a faixa e pela ordem em que as peças passam. c é onde vira a faixa principal.</summary>
        static IEnumerable<(Vector2Int cell, int lanes, int index, int count)> Block(Vector2Int c, int wide, int side, int a, int b)
        {
            int turn = b == (a + 1 & 3) ? 1 : -1;
            for (int k = 0; k < wide; k++)
            {
                var t = c + (Dir.Cell(a + 1) + Dir.Cell(b + 1)) * (side * k);
                int m = side == turn ? wide - 1 - k : k;
                for (int i = -m; i <= m; i++)
                    yield return (i < 0 ? t + Dir.Cell(a) * i : t + Dir.Cell(b) * i, Pack(wide, k, side, i <= 0 ? a : b, i < 0 ? a : b), i + m, 2 * m + 1);
            }
        }

        static IEnumerable<(Vector2Int cell, int lanes, int index, int count)> Across(Vector2Int c, int wide, int side, int a)
        {
            for (int k = 0; k < wide; k++) yield return (c + Dir.Cell(a + 1) * (side * k), Pack(wide, k, side, a, a), 0, 1);
        }

        // ---------- Acertar ----------

        /// <summary>Faz as filas, estreita o que ficou incompleto e acerta as saídas de dentro. Chama-se sempre que a fábrica muda.</summary>
        public static void Fit(FactoryGrid grid)
        {
            var belts = new List<Belt>();
            foreach (var e in grid.entities)
                if (e is Belt b)
                {
                    b.row = null;
                    b.bend = null;
                    if (b.lanes != 0) belts.Add(b);
                }
            if (belts.Count == 0) return;
            var rows = new List<Row>();
            foreach (bool corner in new[] { true, false })
                foreach (var b in belts)
                    if (b.Lane == 0 && b.row == null && (b.A != b.B) == corner && Make(grid, b) is Row r) rows.Add(r);
            foreach (var b in belts) if (b.row == null) b.lanes = 0;
            foreach (var r in rows)
                if (grid[r.last.Ahead(r.b)] is Belt n && n.IsInput(r.last.Ahead(r.b), r.b) && n.row is Row q && q != r && q.first == n && q.a == r.b && q.wide == r.wide && q.side == r.side) (r.next, q.prev) = (q, r);
            // Primeiro as últimas filas: são elas que dizem por onde sai cada tapete largo.
            foreach (var r in rows) if (r.next == null) Outs(grid, r);
            foreach (var r in rows) if (r.next != null) Outs(grid, r);
        }

        static Row Make(FactoryGrid grid, Belt lead)
        {
            var r = new Row { wide = lead.Wide, side = lead.Side, a = lead.A, b = lead.B };
            foreach (var (cell, lanes, _, _) in r.Corner ? Block(lead.cell, r.wide, r.side, r.a, r.b) : Across(lead.cell, r.wide, r.side, r.a))
            {
                if (!(grid[cell] is Belt b) || b.cell != cell || b.row != null || b.lanes != lanes || b.climb != lead.climb) return null;
                r.cells.Add(b);
            }
            r.first = r.cells[0];
            foreach (var b in r.cells)
            {
                b.row = r;
                if (b.Lane == 0) r.last = b;
            }
            float half = r.side * (r.wide - 1) / 2f;
            r.mid = FactoryGrid.World(lead.cell) + (r.Corner ? Dir.World(r.a + 1) + Dir.World(r.b + 1) : Dir.World(r.a + 1)) * half;
            if (!r.Corner) return r;
            var pivot = r.mid + (Dir.World(r.b) - Dir.World(r.a)) * (r.wide / 2f);
            foreach (var (cell, _, index, count) in Block(lead.cell, r.wide, r.side, r.a, r.b))
                ((Belt)grid[cell]).bend = new Bend { pivot = pivot, a = r.a, b = r.b, index = index, count = count };
            return r;
        }

        static void Outs(FactoryGrid grid, Row r)
        {
            // As saídas que o jogador ligou para fora, pelos lados, ficam.
            int Own(Belt b)
            {
                int keep = 0;
                for (int d = 0; d < 4; d++)
                    if (b.HasOut(d) && d != b.B && d != Dir.Opposite(b.A) && grid[b.Ahead(d)] is Entity e && !(e is Belt n && n.row == r)) keep |= 1 << d;
                return keep;
            }
            bool Ahead(Belt b)
            {
                var c = b.Ahead(b.B);
                return b.HasOut(b.B) && grid[c] is Entity e && (e.IsInput(c, b.B) || e is LiftStation);
            }
            if (r.first.climb != 0) { foreach (var b in r.cells) b.outs = 1 << r.a; return; }
            if (r.Corner)
            {
                foreach (var b in r.cells) b.outs = Own(b) | (r.next != null || grid[b.cell + Dir.Cell(b.B)] is Belt n && n.row == r || Ahead(b) ? 1 << b.B : 0);
                return;
            }
            int up = r.side > 0 ? r.a + 1 & 3 : r.a + 3 & 3, down = Dir.Opposite(up);
            var gates = new List<int>();
            var outs = new int[r.wide];
            bool last = r.next == null;
            for (int k = 0; k < r.wide; k++)
            {
                var b = r.cells[k];
                outs[k] = Own(b);
                if (last ? Ahead(b) : r.prev == null && Fed(grid, b)) gates.Add(k);
                if (!last || gates.Contains(k)) outs[k] |= 1 << r.a;
            }
            for (int k = 0; k < r.wide && gates.Count > 0; k++)
            {
                if (gates.Contains(k)) continue;
                int near = gates[0];
                foreach (int g in gates) if (Mathf.Abs(g - k) < Mathf.Abs(near - k)) near = g;
                // No fim cada faixa empurra para o lado da saída; no princípio é a entrada que empurra até chegar a todas.
                if (last) outs[k] |= 1 << (near > k ? up : down);
                else for (int j = near; j != k; j += k > near ? 1 : -1) outs[j] |= 1 << (k > near ? up : down);
            }
            for (int k = 0; k < r.wide; k++) r.cells[k].outs = outs[k];
        }

        /// <summary>Chegam aqui peças de fora do tapete largo?</summary>
        static bool Fed(FactoryGrid grid, Belt b)
        {
            for (int d = 0; d < 4; d++)
                if (grid[b.Behind(d)] is Entity e && (e is Belt n ? n.row != b.row && n.Gives(b.cell, d) : e is IEmitter m && m.EmitsTo(b.cell, d))) return true;
            return false;
        }

        /// <summary>Estas células com o resto das filas delas: um tapete largo mexe-se sempre inteiro, e uma subida também.</summary>
        public static List<Belt> Whole(IEnumerable<Belt> some)
        {
            var all = new List<Belt>();
            foreach (var e in Whole((IEnumerable<Entity>)some)) all.Add((Belt)e);
            return all;
        }

        public static List<Entity> Whole(IEnumerable<Entity> some)
        {
            var all = new List<Entity>();
            var seen = new HashSet<Entity>();
            void Take(Entity e)
            {
                if (!seen.Add(e)) return;
                all.Add(e);
                if (!(e is Belt b)) return;
                if (b.row != null) foreach (var n in b.row.cells) Take(n);
                if (b.climb != 0 && !b.removed)
                    for (int j = 0; j < b.ramp.count; j++)
                        if (Game.I.grid[b.ramp.Mate(b.cell, j)] is Belt n && n.climb != 0 && n.ramp.dir == b.ramp.dir && n.ramp.index == j) Take(n);
            }
            foreach (var e in some) Take(e);
            return all;
        }

        // ---------- Alargar ----------

        public sealed class Plan
        {
            /// <summary>Porque não dá, ou null.</summary>
            public string no;
            /// <summary>O que cada célula passa a ser, e de que célula da faixa principal copia o tipo e o resto.</summary>
            public readonly Dictionary<Vector2Int, (int lanes, Belt like)> cells = new Dictionary<Vector2Int, (int, Belt)>();
            /// <summary>Faixas que deixam de existir, e a faixa principal do que já era largo.</summary>
            public readonly List<Belt> gone = new List<Belt>(), leads = new List<Belt>();
            public int added, cost;
        }

        /// <summary>O que é preciso para estes tapetes ficarem com esta largura, para este lado de quem anda com eles. Não muda nada.</summary>
        public static Plan Widen(FactoryGrid grid, IEnumerable<Belt> some, int wide, int side)
        {
            var plan = new Plan();
            var way = new Dictionary<Belt, (int a, int b)>();
            foreach (var b in Whole(some))
                if (b.row == null) { if (b.Way(out int f, out int t)) way[b] = (f, t); }
                else if (b.Lane == 0) { way[b] = (b.A, b.B); plan.leads.Add(b); }
                else plan.gone.Add(b);
            Belt Next(Belt b) => grid[b.Ahead(way[b].b)] is Belt n && n != b && n.IsInput(b.Ahead(way[b].b), way[b].b) && way.TryGetValue(n, out var w) && w.a == way[b].b && n.kind == b.kind ? n : null;
            var after = new HashSet<Belt>();
            foreach (var b in way.Keys) if (Next(b) is Belt n) after.Add(n);
            var seen = new HashSet<Belt>();
            var chains = new List<List<Belt>>();
            void Chain(Belt from)
            {
                var l = new List<Belt>();
                for (var b = from; b != null && seen.Add(b); b = Next(b)) l.Add(b);
                if (l.Count > 0) chains.Add(l);
            }
            foreach (var b in way.Keys) if (!after.Contains(b)) Chain(b);
            // O que anda em roda começa a meio de uma reta.
            foreach (var b in way.Keys) if (!seen.Contains(b) && way[b].a == way[b].b && Next(b) is Belt n && way[n].a == way[n].b) Chain(n);
            if (wide > 1)
            {
                bool any = false;
                foreach (var l in chains) any |= Lay(plan, l, way, wide, side);
                if (plan.no == null && !any) plan.no = way.Count == 0 ? "Aqui só há cruzamentos. Escolhe uma parte do tapete sem divisões." : "É preciso um bocado a direito maior para alargar.";
                if (plan.no != null) return plan;
            }
            int blocked = 0;
            foreach (var p in plan.cells)
            {
                if (grid[p.Key] is Belt b && (b == p.Value.like || plan.gone.Contains(b) || way.ContainsKey(b) && (p.Value.lanes >> 2 & 3) == 0)) continue;
                if (!grid.Free(p.Key) || p.Value.like.climb != 0 && !grid.Free(FactoryGrid.Up(p.Key, 1))) { blocked++; continue; }
                plan.added++;
                plan.cost += Balance.BeltPrice(p.Value.like.kind) + Balance.BeltResistPrice(p.Value.like.resist) + Balance.BeltHeight(FactoryGrid.Deck(p.Key), p.Value.like.climb);
            }
            if (blocked > 0) plan.no = $"Não cabe para a {(side > 0 ? "direita" : "esquerda")}: {(blocked == 1 ? "há 1 célula ocupada ou fora da fábrica" : $"há {blocked} células ocupadas ou fora da fábrica")}.";
            plan.gone.RemoveAll(b => plan.cells.ContainsKey(b.cell));
            foreach (var b in plan.gone) plan.cost -= b.Refund;
            return plan;
        }

        /// <summary>Todas as células que um caminho destes ocupa com esta largura, para mostrar enquanto se desenha.</summary>
        public static List<Vector2Int> Cells(IReadOnlyList<Vector2Int> path, int wide, int side)
        {
            var all = new List<Vector2Int>();
            var seen = new HashSet<Vector2Int>();
            for (int i = 0; i < path.Count; i++)
            {
                int b = Dir.From(i + 1 < path.Count ? path[i + 1] - path[i] : path[i] - path[i - 1]), a = i > 0 ? Dir.From(path[i] - path[i - 1]) : b;
                foreach (var (cell, _, _, _) in a == b ? Across(path[i], wide, side, a) : Block(path[i], wide, side, a, b)) if (seen.Add(cell)) all.Add(cell);
            }
            return all;
        }

        static bool Lay(Plan plan, List<Belt> l, Dictionary<Belt, (int a, int b)> way, int wide, int side)
        {
            bool Turns(int i) => way[l[i]].a != way[l[i]].b;
            // Quantas células a direito é que o canto come antes e depois dele, quando a faixa principal vai por fora.
            int Eats(int i) => (way[l[i]].b == (way[l[i]].a + 1 & 3)) == side > 0 ? wide - 1 : 0;
            int from = 0, to = l.Count - 1;
            // Nas pontas tem de sobrar uma fila a direito, para a junção. Um canto que não deixe isso fica estreito.
            for (int i = 0; i <= to; i++) if (Turns(i)) { if (i - from >= Eats(i) + 1) break; from = i + 1; }
            for (int i = to; i >= from; i--) if (Turns(i)) { if (to - i >= Eats(i) + 1) break; to = i - 1; }
            if (to < from) return false;
            int was = -1;
            var eaten = new HashSet<int>();
            for (int i = from; i <= to; i++)
            {
                if (!Turns(i)) continue;
                int eats = Eats(i);
                if (was >= 0 && i - was - 1 < Eats(was) + eats) { plan.no = "As curvas estão demasiado perto uma da outra para esta largura."; return false; }
                was = i;
                for (int k = -eats; k <= eats; k++)
                {
                    if (l[i + k].climb != 0) { plan.no = "Com esta largura, a subida tem de ficar mais longe da curva."; return false; }
                    eaten.Add(i + k);
                }
                Put(Block(l[i].cell, wide, side, way[l[i]].a, way[l[i]].b), l[i]);
            }
            for (int i = from; i <= to; i++) if (!eaten.Contains(i)) Put(Across(l[i].cell, wide, side, way[l[i]].a), l[i]);
            return true;

            void Put(IEnumerable<(Vector2Int cell, int lanes, int index, int count)> cells, Belt like)
            {
                foreach (var (cell, lanes, _, _) in cells)
                    if (plan.cells.ContainsKey(cell)) plan.no = "O tapete passaria por cima de si próprio.";
                    else plan.cells[cell] = (lanes, like);
            }
        }
    }
}
