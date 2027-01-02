using System.Collections.Generic;

namespace Factory
{
    /// <summary>
    /// A peça final de cada máquina da fábrica aberta: a primeira metade da lista de formas da Oficina. Nada disto se guarda em ficheiro. Faz-se dos
    /// desenhos sempre que se abre a lista, por isso mudar uma máquina muda o cartão dela, e tirá-la da fábrica tira-o.
    /// </summary>
    public static class MadeShapes
    {
        public sealed class Made
        {
            /// <summary>As máquinas que fazem esta peça: uma ou mais, com o mesmo cartão.</summary>
            public readonly List<MachineBlueprint> by = new List<MachineBlueprint>();
            public PartShape shape;
        }

        /// <summary>A peça que sai no fim desta máquina. A cabine não faz nenhuma: pinta a que lá chega.</summary>
        static PartShape Of(MachineBlueprint b, Game g) => b.IsBooth ? null : PairPart.Final(b, g.orders, g.library, 0, PairPart.Main(b));

        /// <summary>Uma por peça diferente, da última máquina que se pôs para a primeira.</summary>
        /// <param name="except">O desenho que se tem aberto: uma máquina não parte da peça que ela própria faz.</param>
        public static List<Made> List(Game g, string except)
        {
            var all = new List<Made>();
            var seen = new HashSet<string> { except };
            var on = g.grid.entities;
            for (int i = on.Count - 1; i >= 0; i--)
            {
                if (!(on[i] is Machine m) || !seen.Add(m.bp.id) || !(Of(m.bp, g) is PartShape s)) continue;
                var same = all.Find(x => RealPiece.Same(x.shape, s));
                if (same == null) all.Add(same = new Made { shape = s });
                same.by.Add(m.bp);
            }
            return all;
        }

        /// <summary>A peça que a máquina de origem faz agora, se já não é a que se escolheu. Sem máquina na fábrica não há nada a dizer.</summary>
        public static bool Moved(Game g, MachineBlueprint chosen, out MachineBlueprint by, out PartShape now)
        {
            (by, now) = (null, null);
            if (!(RealPiece.Source(chosen) is string from)) return false;
            foreach (var e in g.grid.entities) if (e is Machine m && m.bp.id == from) { by = m.bp; break; }
            if (by != null) now = Of(by, g);
            return now != null && !RealPiece.Same(now, RealPiece.Shape(chosen));
        }
    }
}
