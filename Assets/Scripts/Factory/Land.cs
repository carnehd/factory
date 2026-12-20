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
            o.price = Balance.Space(level, FactoryGrid.Count(level), o.cells.Count);
            if (level >= Lift.MaxLevels) o.no = $"A fábrica tem no máximo {Lift.MaxLevels} níveis.";
            else if (o.cells.Count == 0) o.no = unsupported ? "Um andar precisa de fábrica por baixo." : "Este espaço já é teu.";
            else if (level == 0) foreach (var c in o.cells) o.no ??= Blocked(c);
            o.no ??= Touches(level, r, o.cells);
            return o;
        }

        /// <summary>O armazém das estantes e o pátio ficam onde estão: a fábrica cresce à volta deles.</summary>
        static string Blocked(Vector2Int c)
        {
            if (Mathf.Abs(c.x) > Far || Mathf.Abs(c.y) > Far) return "É longe demais.";
            if (c.x >= 0) return null;
            if (c.y < 0) return "Aí fica o pátio dos camiões.";
            return c.x >= FactoryGrid.StoreWest - 1 && c.y <= FactoryGrid.StoreNorth + 1 ? "Aí ficam as estantes." : null;
        }

        static string Touches(int level, RectInt r, List<Vector2Int> cells)
        {
            // O primeiro bocado de um andar pode ficar em qualquer sítio.
            if (level > 0 && FactoryGrid.Count(level) == 0)
                return r.width < Contact || r.height < Contact ? $"Um andar novo precisa de pelo menos {Contact} × {Contact} células." : null;
            // Cada bocado separado tem de encostar por si.
            var left = new HashSet<Vector2Int>(cells);
            while (left.Count > 0)
            {
                int touch = 0;
                foreach (var c in Piece(left, First(left)))
                    for (int d = 0; d < 4; d++) if (FactoryGrid.Inside(c + Dir.Cell(d))) touch++;
                if (touch < Contact) return $"Tem de encostar à fábrica em pelo menos {Contact} células.";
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
                if (e != null && !(e is LiftStation && level > 1)) o.no ??= "Há coisas em cima. Tira-as ou muda-as de sítio primeiro.";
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
