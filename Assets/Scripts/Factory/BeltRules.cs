using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>O que cada tipo de tapete leva e não leva. Os números estão em Balance.</summary>
    public static class BeltRules
    {
        public static readonly string[] Good =
        {
            "Tudo, para começar", "Quase tudo, no início", "Peças grandes e planas", "Esperas, com pouca luz", "Metal pesado", "Peças quentes", "Curvas, com pouca manutenção"
        };
        public static readonly string[] Bad =
        {
            "Peças quentes ou pesadas gastam-no depressa", "Peças quentes do forno", "Peças pequenas ou sem base plana", "Peças pequenas ou pesadas", "Peças muito pequenas", "Peças pesadas", "Peças muito quentes"
        };

        /// <summary>Peso de uma peça, em quilos.</summary>
        public static float Weight(PartShape s)
        {
            float sum = 0;
            for (int i = 0; i < 5; i++) if (s.Has((Substance)i)) sum += s.Share((Substance)i) * s.volume * Balance.Weight((Substance)i);
            return sum;
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PartShape, float[]> known = new System.Runtime.CompilerServices.ConditionalWeakTable<PartShape, float[]>();
        /// <summary>Peso e parte do fundo que assenta no tapete, contados uma só vez por forma.</summary>
        static float[] Of(PartShape s) => known.GetValue(s, p => new[] { Weight(p), Flat(p) });
        public static float Kilos(PartShape s) => Of(s)[0];

        static float Flat(PartShape s)
        {
            double low = -s.size.y / 2 + 0.01, area = 0;
            foreach (var p in s.polys)
            {
                if (System.Array.Exists(p.v, q => q.y >= low)) continue;
                for (int i = 2; i < p.v.Length; i++) area += System.Math.Abs((p.v[i - 1].x - p.v[0].x) * (p.v[i].z - p.v[0].z) - (p.v[i - 1].z - p.v[0].z) * (p.v[i].x - p.v[0].x)) / 2;
            }
            return (float)area / Mathf.Max(1e-4f, s.size.x * s.size.z);
        }

        public static string Kg(float kilos) => kilos < 10 ? kilos.ToString("0.#", new System.Globalization.CultureInfo("pt-PT")) + " kg" : Mathf.RoundToInt(kilos) + " kg";

        enum Why { Nothing, Weight, Burns, Melts, Falls, Rolls, Gaps, Jams }

        static Why Check(ConveyorKind kind, int resist, PartShape s, float heat)
        {
            if (kind == ConveyorKind.Atual) return Why.Nothing;
            float longest = Mathf.Max(s.size.x, s.size.z) * PartItem.Scale, shortest = Mathf.Min(s.size.x, s.size.z) * PartItem.Scale, limit = Balance.BeltMaxWeight(kind, resist);
            if (Kilos(s) > limit) return Why.Weight;
            if (kind == ConveyorKind.Borracha && heat > Balance.Hot) return Why.Burns;
            if (kind == ConveyorKind.Modular && heat > Balance.VeryHot) return Why.Melts;
            if (kind == ConveyorKind.Rolos && shortest < Balance.SmallPart) return Why.Falls;
            if (kind == ConveyorKind.Rolos && Of(s)[1] < 0.2f) return Why.Rolls;
            if (kind == ConveyorKind.Roldanas && shortest < Balance.SmallPart) return Why.Gaps;
            if (kind == ConveyorKind.Laminas && longest < Balance.TinyPart) return Why.Jams;
            return Why.Nothing;
        }

        /// <summary>Serve aqui? É só a conta, sem fazer a frase: pergunta-se a cada passo.</summary>
        /// <param name="heat">Graus a que a peça está.</param>
        public static bool Takes(ConveyorKind kind, int resist, PartShape s, float heat) => Check(kind, resist, s, heat) == Why.Nothing;

        /// <summary>Porque é que esta peça não pode ir neste tapete, ou null se pode.</summary>
        public static string Refuses(ConveyorKind kind, int resist, PartShape s, float heat) => Check(kind, resist, s, heat) switch
        {
            Why.Weight => $"a peça pesa {Kg(Kilos(s))} e aqui só vão até {Kg(Balance.BeltMaxWeight(kind, resist))}",
            Why.Burns => "a peça vem quente do forno e queimava a tela",
            Why.Melts => "a peça ainda está muito quente e derretia o plástico",
            Why.Falls => "a peça é pequena e caía entre os rolos",
            Why.Rolls => "a peça não tem base plana e rebolava nos rolos",
            Why.Gaps => "a peça é pequena e caía entre as rodinhas",
            Why.Jams => "a peça é muito pequena e prendia-se entre as lâminas",
            _ => null
        };

        /// <summary>O que vai chegar a este tapete e ele não aceita, ou null. Só conta como quente o que sai do forno mesmo para aqui.</summary>
        public static string Warning(Belt b)
        {
            foreach (var (shape, from) in Coming(b))
                if (Refuses(b.kind, b.resist, shape, from is Machine m && m.bp.IsFurnace && (m.OutCell(0) == b.cell || m.OutCell(1) == b.cell) ? Balance.OvenHeat : 20) is string no) return no;
            return null;
        }

        /// <summary>O tapete simples aceita tudo, mas estas peças gastam-no mais.</summary>
        public static bool Rough(Belt b, PartItem p) => b.kind == ConveyorKind.Atual ? p.Heat > Balance.Hot || Kilos(p.Shape) > Balance.BeltMaxWeight(b.kind, b.resist) : !b.Takes(p);
        public static bool Heavy(Belt b, PartItem p) => Kilos(p.Shape) > Balance.BeltMaxWeight(b.kind, b.resist) / 2;

        /// <summary>O que deve chegar a este tapete, pelo que está antes dele: uma peça por cada origem, e de onde vem. O que não se sabe fica de fora.</summary>
        public static List<(PartShape shape, Entity from)> Coming(Belt to)
        {
            var found = new List<(PartShape, Entity)>();
            var seen = new HashSet<Entity> { to };
            var open = new Queue<Entity>();
            open.Enqueue(to);
            var grid = Game.I.grid;
            while (open.Count > 0 && seen.Count < 3000)
            {
                var e = open.Dequeue();
                foreach (var c in e.cells)
                    for (int d = 0; d < 4; d++)
                        if (grid[c - Dir.Cell(d)] is Entity from && !seen.Contains(from) && (from is Belt b ? b.HasOut(d) : from is IEmitter m && m.EmitsTo(c, d)))
                        {
                            seen.Add(from);
                            if (from is Belt || from is LiftStation) open.Enqueue(from);
                            else if (from is Dock dock) found.Add((PartShape.Raw(dock.Wanted), dock));
                            else if (from is Machine x && x.LastOut(c) is PartShape s) found.Add((s, x));
                        }
            }
            return found;
        }
    }
}
