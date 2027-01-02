using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// As contas de um controlo: as últimas 100 peças, e quantas de cada objeto foram para cada sítio, hoje e desde o início. Uma peça conta onde
    /// acaba, e o dinheiro é só o que a saída dos camiões pagou por ela. Aqui nunca se paga nada.
    /// </summary>
    public sealed class CheckerLog
    {
        public const int Most = 100;

        /// <summary>Um objeto: a forma, o nome, e quantas foram para cada sítio (vender, armazém, lixo), com o que renderam.</summary>
        public sealed class Kind
        {
            public PartShape shape;
            public string name, text;
            public readonly int[] today = new int[3], ever = new int[3];
            public int wonToday, won;
            public int Count(bool all, int to) => all ? ever[to] : today[to];
            public int Won(bool all) => all ? won : wonToday;
        }

        /// <summary>Uma peça que passou.</summary>
        public sealed class Entry { public int n, at, to, money; public Kind kind; public string why; }

        /// <summary>O que uma peça leva com ela depois de sair do controlo, para se saber de qual veio quando chegar ao fim.</summary>
        public sealed class Ticket { public int checker, n = -1, to, exit, day; public PartShape shape; public string name, why; }

        public readonly List<Kind> kinds = new List<Kind>();
        /// <summary>A mais antiga primeiro.</summary>
        public readonly List<Entry> last = new List<Entry>();
        /// <summary>As que já tinha contado antes de haver histórico: não se sabe de que objeto eram.</summary>
        public readonly int[] old = new int[3];
        readonly ConditionalWeakTable<PartShape, Kind> seen = new ConditionalWeakTable<PartShape, Kind>();
        int next, day = -1;
        /// <summary>Muda sempre que há alguma coisa nova para mostrar.</summary>
        public int Version { get; private set; }

        /// <summary>Num dia novo, as contas de hoje começam do zero.</summary>
        public void Roll()
        {
            int now = Game.I.accounts.Today.day;
            if (now == day) return;
            day = now;
            Version++;
            foreach (var k in kinds) { Array.Clear(k.today, 0, 3); k.wonToday = 0; }
        }

        public int Count(bool all, int to) => (all ? old[to] : 0) + kinds.Sum(k => k.Count(all, to));
        public int Won(bool all) => kinds.Sum(k => k.Won(all));

        Kind KindOf(PartShape s, string name)
        {
            if (!seen.TryGetValue(s, out var k))
            {
                string text = ShapeText.Of(s);
                k = kinds.Find(o => o.text == text);
                if (k == null) kinds.Add(k = new Kind { shape = s, text = text });
                seen.Add(s, k);
            }
            k.name = name ?? k.name;
            return k;
        }

        static void Sum(Kind k, int to, int n, int money, bool today)
        {
            k.ever[to] += n;
            k.won += money;
            if (!today) return;
            k.today[to] += n;
            k.wonToday += money;
        }

        /// <summary>Uma peça foi para o armazém ou para o lixo, ou acabou de ser vendida.</summary>
        void Add(Ticket t, int to, int money, string why)
        {
            Roll();
            Version++;
            var k = KindOf(t.shape, t.name);
            Sum(k, to, 1, money, true);
            last.Add(new Entry { n = t.n = next++, at = InspectionLog.Now, to = to, money = money, kind = k, why = why });
            (t.to, t.day) = (to, day);
            if (last.Count > Most) last.RemoveAt(0);
        }

        /// <summary>Saiu do controlo. As de vender só contam quando a saída dos camiões as pagar.</summary>
        internal void Out(Ticket t) { if (t.to != Checker.Sell) Add(t, t.to, 0, t.why); }

        /// <summary>Chegou ao fim: conta aí, e com o dinheiro que entrou. Se já contava noutro sítio, muda.</summary>
        internal void End(Ticket t, int to, int money, string why)
        {
            if (t.n < 0) { Add(t, to, money, t.why ?? why); return; }
            if (to == t.to && money == 0) return;
            Roll();
            Version++;
            var e = last.Find(o => o.n == t.n);
            var k = KindOf(t.shape, t.name);
            // A que saiu ontem e só hoje chegou ao fim já não estava nas contas de hoje.
            bool same = t.day == day;
            Sum(k, t.to, -1, 0, same);
            Sum(k, to, 1, money, true);
            (t.to, t.day) = (to, day);
            if (e == null) return;
            (e.to, e.money, e.why) = (to, money, to == Checker.Wrong ? e.why ?? why : null);
            if (!same) e.at = InspectionLog.Now;
        }

        // ---------- Gravar ----------

        internal void Save(FactoryData.CheckerData d)
        {
            Roll();
            (d.sold, d.stocked, d.wrong) = (old[0], old[1], old[2]);
            (d.day, d.next) = (day, next);
            foreach (var k in kinds)
            {
                d.kinds.Add(new FactoryData.PieceData { shape = k.text, name = k.name });
                d.sums.AddRange(k.today);
                d.sums.Add(k.wonToday);
                d.sums.AddRange(k.ever);
                d.sums.Add(k.won);
            }
            foreach (var e in last)
            {
                int why = e.why == null ? -1 : d.whys.IndexOf(e.why);
                if (e.why != null && why < 0) { why = d.whys.Count; d.whys.Add(e.why); }
                d.last.AddRange(new[] { kinds.IndexOf(e.kind), e.to, e.money, e.at, why });
            }
        }

        internal void Load(FactoryData.CheckerData d)
        {
            (old[0], old[1], old[2]) = (Mathf.Max(0, d.sold), Mathf.Max(0, d.stocked), Mathf.Max(0, d.wrong));
            // As fábricas de antes não têm histórico.
            if (d.kinds == null || d.sums == null || d.last == null || d.whys == null || d.sums.Count != d.kinds.Count * 8 || d.last.Count % 5 != 0) return;
            (day, next) = (d.day, d.next);
            for (int i = 0; i < d.kinds.Count; i++)
            {
                var k = new Kind { shape = ShapeText.Read(d.kinds[i].shape), text = d.kinds[i].shape, name = string.IsNullOrEmpty(d.kinds[i].name) ? null : d.kinds[i].name };
                for (int j = 0; j < 3; j++) (k.today[j], k.ever[j]) = (d.sums[i * 8 + j], d.sums[i * 8 + 4 + j]);
                (k.wonToday, k.won) = (d.sums[i * 8 + 3], d.sums[i * 8 + 7]);
                kinds.Add(k);
            }
            int n = d.last.Count / 5;
            for (int i = 0; i < n; i++)
            {
                int kind = d.last[i * 5], to = d.last[i * 5 + 1], why = d.last[i * 5 + 4];
                if (kind < 0 || kind >= kinds.Count || to < 0 || to > 2 || why >= d.whys.Count) throw new ArgumentException("histórico estragado");
                last.Add(new Entry { n = next - n + i, kind = kinds[kind], to = to, money = d.last[i * 5 + 2], at = d.last[i * 5 + 3], why = why < 0 ? null : d.whys[why] });
            }
        }
    }

    /// <summary>Onde acaba uma linha de tapetes.</summary>
    public enum LineEnd { Nada, Camiões, Triturador, NãoSeSabe }

    static class Follow
    {
        /// <summary>Segue os tapetes a partir desta célula, no sentido dir. Se a linha se divide ou entra noutra máquina, não se sabe onde acaba.</summary>
        public static LineEnd From(Vector2Int c, int dir)
        {
            var grid = Game.I.grid;
            for (int i = 0; i < 4000; i++)
            {
                if (!(grid[c] is Entity e) || !e.IsInput(c, dir)) return LineEnd.Nada;
                switch (e)
                {
                    case Belt b:
                        int to = b.SingleOut;
                        if (to < 0) { for (int d = 0; d < 4; d++) if (b.HasOut(d)) return LineEnd.NãoSeSabe; return LineEnd.Nada; }
                        (c, dir) = (b.Ahead(to), to);
                        break;
                    case Turner t: c = t.OutCell; break;
                    case Inspector v: c = v.OutCell; break;
                    case Crossover x: c = x.Through(c, dir); break;
                    case Delivery _: return LineEnd.Camiões;
                    case Bin or Skip: return LineEnd.Triturador;
                    case Packing _: return LineEnd.Camiões;
                    default: return LineEnd.NãoSeSabe;
                }
            }
            // Anda em círculo.
            return LineEnd.Nada;
        }

        /// <summary>O mesmo, dito numa frase curta: a primeira coisa a que o tapete chega.</summary>
        public static string Say(Vector2Int c, int dir)
        {
            var grid = Game.I.grid;
            for (int i = 0; i < 4000; i++)
            {
                if (!(grid[c] is Entity e) || !e.IsInput(c, dir)) return "Não acaba em nada";
                switch (e)
                {
                    case Belt b:
                        int to = b.SingleOut;
                        if (to < 0) { for (int d = 0; d < 4; d++) if (b.HasOut(d)) return "O tapete divide-se"; return "Não acaba em nada"; }
                        (c, dir) = (b.Ahead(to), to);
                        break;
                    case Turner t: c = t.OutCell; break;
                    case Inspector v: c = v.OutCell; break;
                    case Crossover x: c = x.Through(c, dir); break;
                    case Delivery _: return "Acaba nos camiões";
                    case Bin _: return "Acaba no lixo";
                    case Skip _: return "Vai para a sucata";
                    case Packing _: return "Vai para a embalagem";
                    case OffcutRack _: return "Vai para a estante de sobras";
                    case BufferRack _: return "Vai para o pulmão";
                    case Checker _: return "Vai para o controlo";
                    case Sorter _: return "Vai para outro separador";
                    case LiftStation _: return "Vai para o elevador";
                    case GlassPlant g: return g.Dries ? "Vai secar" : g.Cools ? "Vai arrefecer" : "Vai para reciclar";
                    case Machine m: return m.bp.IsBooth ? "Vai para a pintura" : "Vai para " + m.bp.name;
                    default: return "";
                }
            }
            return "Anda à roda";
        }
    }
}
