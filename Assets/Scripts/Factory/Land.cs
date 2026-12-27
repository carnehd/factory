using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Comprar e devolver espaço. Só vê o que se pode fazer e quanto custa; quem muda a fábrica é o Game.
    /// </summary>
    public static class Land
    {
        /// <summary>Células que têm de encostar à fábrica, para caber um tapete e uma empilhadora.</summary>
        public const int Contact = 3;
        /// <summary>O mapa dos níveis não chega mais longe do que isto.</summary>
        const int Far = 400;

        /// <summary>O que um retângulo acrescenta ou tira: as células que contam, o preço, e porque é que não pode ser.</summary>
        public sealed class Offer
        {
            public readonly List<Vector2Int> cells = new List<Vector2Int>();
            public int price;
            /// <summary>Null se pode.</summary>
            public string no;
        }

        /// <summary>Aumentar com este retângulo. As células que já são da fábrica não contam.</summary>
        public static Offer Buy(int level, RectInt r)
        {
            var o = new Offer();
            bool unsupported = false;
            foreach (var c in r.allPositionsWithin)
            {
                var at = FactoryGrid.On(level, c);
                if (FactoryGrid.Inside(at)) continue;
                if (level > 0 && !FactoryGrid.Inside(FactoryGrid.On(level - 1, c))) { unsupported = true; continue; }
                o.cells.Add(at);
            }
            o.price = Balance.Space(level, FactoryGrid.Paid(level), o.cells.Count);
            if (level >= Lift.MaxLevels) o.no = $"A fábrica tem no máximo {Lift.MaxLevels} níveis.";
            else if (o.cells.Count == 0) o.no = unsupported ? "Um andar precisa de fábrica por baixo." : "Este espaço já é teu.";
            else if (level == 0) foreach (var c in o.cells) o.no ??= Blocked(c);
            // O primeiro bocado de um andar pode ficar em qualquer sítio.
            if (level > 0 && FactoryGrid.Count(level) == 0) o.no ??= r.width < Contact || r.height < Contact ? $"Um andar novo precisa de pelo menos {Contact} × {Contact} células." : null;
            else o.no ??= Touches(o.cells, FactoryGrid.Inside, "à fábrica");
            return o;
        }

        /// <summary>Aumentar a zona das estantes. Cresce para a esquerda e para o fundo, ao mesmo preço da fábrica.</summary>
        public static Offer BuyStore(RectInt r)
        {
            var o = new Offer();
            foreach (var c in r.allPositionsWithin) if (!FactoryGrid.InStore(c)) o.cells.Add(c);
            o.price = Balance.Space(0, FactoryGrid.Paid(0), o.cells.Count);
            if (o.cells.Count == 0) o.no = "Este espaço já é das estantes.";
            foreach (var c in o.cells)
                o.no ??= Mathf.Abs(c.x) > Far || Mathf.Abs(c.y) > Far ? "É longe demais."
                    : FactoryGrid.Inside(c) ? "Aí já é a fábrica."
                    : c.y < FactoryGrid.StoreSouth ? "Aí fica o pátio dos camiões."
                    : c.x > FactoryGrid.StoreEast ? "As estantes só crescem para a esquerda e para o fundo."
                    : FactoryGrid.ByLand(c) ? "Tem de ficar uma célula livre entre as estantes e a fábrica." : null;
            o.no ??= Touches(o.cells, FactoryGrid.InStore, "às estantes");
            return o;
        }

        /// <summary>Devolver o que se juntou às estantes. O armazém com que se começa fica sempre.</summary>
        public static Offer GiveStoreBack(Warehouse store, RectInt r)
        {
            var o = new Offer();
            foreach (var c in r.allPositionsWithin) if (FactoryGrid.InAnnex(c)) o.cells.Add(c);
            if (o.cells.Count == 0) { o.no = "Aí não há espaço comprado para as estantes."; return o; }
            var gone = new HashSet<Vector2Int>(o.cells);
            o.no = store.RefuseLess(gone);
            if (o.no != null) return o;
            var left = new HashSet<Vector2Int>();
            foreach (var c in FactoryGrid.StoreBounds.allPositionsWithin) if (FactoryGrid.InStore(c) && !gone.Contains(c)) left.Add(c);
            Piece(left, new Vector2Int(FactoryGrid.StoreWest, FactoryGrid.StoreSouth));
            if (left.Count > 0) o.no = "Assim ficava um bocado solto.";
            return o;
        }

        /// <summary>O armazém das estantes e o pátio ficam onde estão: a fábrica cresce à volta deles.</summary>
        static string Blocked(Vector2Int c)
        {
            if (Mathf.Abs(c.x) > Far || Mathf.Abs(c.y) > Far) return "É longe demais.";
            if (c.x >= 0) return null;
            if (c.y < 0) return "Aí fica o pátio dos camiões.";
            return FactoryGrid.ByStore(c) ? "Aí ficam as estantes. Para aumentar a zona delas, escolhe Estantes." : null;
        }

        static string Touches(List<Vector2Int> cells, System.Predicate<Vector2Int> has, string what)
        {
            // Cada bocado separado tem de encostar por si.
            var left = new HashSet<Vector2Int>(cells);
            while (left.Count > 0)
            {
                int touch = 0;
                foreach (var c in Piece(left, First(left)))
                    for (int d = 0; d < 4; d++) if (has(c + Dir.Cell(d))) touch++;
                if (touch < Contact) return $"Tem de encostar {what} em pelo menos {Contact} células.";
            }
            return null;
        }

        /// <summary>Devolver este retângulo. Só o que está vazio, e sem partir a fábrica em duas.</summary>
        public static Offer GiveBack(FactoryGrid grid, int level, RectInt r)
        {
            var o = new Offer();
            foreach (var c in r.allPositionsWithin)
            {
                var at = FactoryGrid.On(level, c);
                if (!FactoryGrid.Inside(at)) continue;
                o.cells.Add(at);
                if (FactoryGrid.Inside(FactoryGrid.On(level + 1, c))) o.no ??= "Há um andar por cima. Tira-o primeiro.";
                var e = grid[at];
                // Um elevador pode perder os níveis de cima, desde que fique com dois.
                if (grid.tubes.ContainsKey(at)) o.no ??= "Há tubos de tinta no teto. Apaga-os ou muda-os de sítio primeiro.";
                if (grid.Covered(at)) o.no ??= "Passa um tapete por cima. Apaga-o primeiro.";
                if (e != null && !(e is LiftStation && level > 1) && !(e is BufferRack k && FactoryGrid.Level(k.cell) != level)) o.no ??= "Há coisas em cima. Tira-as ou muda-as de sítio primeiro.";
            }
            if (o.cells.Count == 0) { o.no = "Aí não há fábrica."; return o; }
            if (o.no != null) return o;
            var gone = new HashSet<Vector2Int>(o.cells);
            var left = new HashSet<Vector2Int>();
            foreach (var c in FactoryGrid.Cells(level)) if (!gone.Contains(c)) left.Add(c);
            if (left.Count == 0) return o;
            Piece(left, First(left));
            if (left.Count > 0) o.no = "Assim a fábrica ficava partida em duas.";
            return o;
        }

        static Vector2Int First(HashSet<Vector2Int> s) { foreach (var c in s) return c; return default; }

        /// <summary>Tira de all as células ligadas a esta, e devolve-as.</summary>
        static List<Vector2Int> Piece(HashSet<Vector2Int> all, Vector2Int first)
        {
            var l = new List<Vector2Int> { first };
            all.Remove(first);
            for (int i = 0; i < l.Count; i++)
                for (int d = 0; d < 4; d++)
                    if (all.Remove(l[i] + Dir.Cell(d))) l.Add(l[i] + Dir.Cell(d));
            return l;
        }
    }
}
