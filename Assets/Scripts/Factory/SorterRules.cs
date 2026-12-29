using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Factory
{
    /// <summary>O que se pode perguntar de uma peça. Vai em número para o ficheiro: os novos entram no fim.</summary>
    public enum SortField { Peça, Forma, Cor, Material, Peso, Estado }

    /// <summary>
    /// As regras de um separador. Vale a primeira que der certo, de cima para baixo; as peças que não entram em nenhuma vão para «o resto». Uma
    /// regra tem grupos juntos por OU, e cada grupo tem condições juntas por E. Uma linha sem nada escolhido não conta.
    /// </summary>
    [Serializable]
    public sealed class SorterRules
    {
        /// <summary>Quantas regras cabem.</summary>
        public const int Most = 8;
        public const int MostKilos = 999, FirstKilos = 20;

        /// <summary>Uma coisa escolhida numa condição. key é o que se compara; numa peça, shape é a forma dela, para quando a máquina que a fazia já não existe.</summary>
        [Serializable] public sealed class Value { public string key, name, shape; }
        /// <summary>«é» ou «não é» uma destas. No peso, «mais de» ou «até» estes quilos.</summary>
        [Serializable]
        public sealed class Cond
        {
            public int field, kilos = FirstKilos;
            public bool not;
            public List<Value> values = new List<Value>();
            public SortField Field => (SortField)field;
            public bool Full => Field == SortField.Peso || values.Count > 0;
            public bool Has(string key) => values.Exists(v => v.key == key);
        }
        [Serializable] public sealed class Group { public List<Cond> conds = new List<Cond>(); }
        [Serializable]
        public sealed class Rule
        {
            /// <summary>A saída, com os números de Sorter.</summary>
            public int way;
            public List<Group> groups = new List<Group>();
        }

        public List<Rule> rules = new List<Rule>();
        /// <summary>Por onde sai o resto.</summary>
        public int rest;

        /// <summary>A regra que apanha esta peça, ou -1 se é do resto.</summary>
        public int Which(PartShape s) => rules.FindIndex(r => Fits(r, s));
        public int WayOf(int rule) => rule < 0 || rule >= rules.Count ? rest : rules[rule].way;
        public bool Uses(int way) => rest == way || rules.Exists(r => r.way == way && r.groups.Exists(g => g.conds.Exists(c => c.Full)));

        public static bool Fits(Rule r, PartShape s)
        {
            foreach (var g in r.groups)
            {
                bool any = false, all = true;
                foreach (var c in g.conds)
                {
                    if (!c.Full) continue;
                    any = true;
                    if (!Is(c, s)) { all = false; break; }
                }
                if (any && all) return true;
            }
            return false;
        }

        static bool Is(Cond c, PartShape s)
        {
            bool yes = c.Field switch
            {
                SortField.Peça => c.values.Exists(v => SortPieces.Find(v) is PartShape t && BufferRack.Same(t, s)),
                SortField.Forma => c.Has(SortRead.Of(s).form),
                SortField.Cor => SortRead.Of(s).colours.Exists(k => c.Has(k.ToString())),
                SortField.Material => c.values.Exists(v => int.TryParse(v.key, out int m) && s.Has((Substance)m)),
                SortField.Peso => BeltRules.Kilos(s) > c.kilos,
                _ => c.Has(SortRead.Right(s) ? "1" : "0")
            };
            return yes != c.not;
        }

        /// <summary>Tira as linhas e as regras em que não se escolheu nada. Devolve quantas regras tirou.</summary>
        public int Tidy()
        {
            foreach (var r in rules)
            {
                foreach (var g in r.groups) g.conds.RemoveAll(c => !c.Full);
                r.groups.RemoveAll(g => g.conds.Count == 0);
            }
            return rules.RemoveAll(r => r.groups.Count == 0);
        }

        /// <summary>Uma cópia só com o que se percebe: um ficheiro estragado não deixa a máquina sem regras.</summary>
        public static SorterRules Clean(SorterRules d)
        {
            var all = new SorterRules();
            if (d == null) return all;
            all.rest = Mathf.Clamp(d.rest, 0, 2);
            foreach (var r in d.rules ?? new List<Rule>())
            {
                var to = new Rule { way = Mathf.Clamp(r.way, 0, 2) };
                foreach (var g in r.groups ?? new List<Group>())
                {
                    var into = new Group();
                    foreach (var c in g.conds ?? new List<Cond>())
                        if (Enum.IsDefined(typeof(SortField), c.field))
                            into.conds.Add(new Cond { field = c.field, not = c.not, kilos = Mathf.Clamp(c.kilos, 0, MostKilos),
                                values = (c.values ?? new List<Value>()).Where(v => !string.IsNullOrEmpty(v.key)).Select(v => new Value { key = v.key, name = v.name, shape = v.shape }).ToList() });
                    to.groups.Add(into);
                }
                all.rules.Add(to);
            }
            all.Tidy();
            if (all.rules.Count > Most) all.rules.RemoveRange(Most, all.rules.Count - Most);
            return all;
        }

        /// <summary>O que pode mudar a resposta sem ninguém mexer nas regras: as máquinas de onde vêm as peças escolhidas, e os pedidos.</summary>
        internal string Stamp()
        {
            string k = "";
            foreach (var r in rules) foreach (var g in r.groups) foreach (var c in g.conds)
            {
                if (c.Field == SortField.Peça) foreach (var v in c.values) k += SortPieces.Mark(v) + "/";
                else if (c.Field == SortField.Estado) k += Game.I.orders.Current?.title + Game.I.orders.done.Count + "/";
            }
            return k;
        }
    }

    /// <summary>O que a câmara lê de uma peça. Conta-se uma vez por forma.</summary>
    sealed class SortRead
    {
        public string form;
        /// <summary>As tintas que tem, ou só -1 se não tem nenhuma.</summary>
        public readonly List<int> colours = new List<int>();

        public const string Other = "Outra";
        public static readonly string[] Forms = { "Cubo", "Placa", "Barra", "Cilindro", "Disco", "Varão", "Rampa", Other };
        /// <summary>Uma tinta conta a partir desta parte da superfície.</summary>
        const double Enough = 0.05;

        static readonly ConditionalWeakTable<PartShape, SortRead> known = new ConditionalWeakTable<PartShape, SortRead>();
        public static SortRead Of(PartShape s) => known.GetValue(s, p => new SortRead(p));

        SortRead(PartShape s)
        {
            form = FormOf(s);
            double all = 0;
            var by = new Dictionary<int, double>();
            foreach (var p in s.polys)
            {
                double a = p.Area();
                all += a;
                int ink = p.tag - FaceTag.FirstPaint;
                if (p.tag >= FaceTag.FirstPaint && Paints.Exists(ink)) by[ink] = (by.TryGetValue(ink, out double had) ? had : 0) + a;
            }
            foreach (var kv in by) if (kv.Value > all * Enough) colours.Add(kv.Key);
            if (colours.Count == 0) colours.Add(-1);
        }

        /// <summary>A forma por fora: os furos e os rasgos não contam. Uma aresta quebrada também não.</summary>
        static string FormOf(PartShape s)
        {
            double flat = 0, slant = 0;
            var slants = new List<(V3d n, double a)>();
            var tops = new List<(V3d n, double top)>();
            foreach (var p in s.polys)
            {
                var n = p.plane.n;
                double at = V3d.Dot(n, p.v[0]);
                int i = tops.FindIndex(t => V3d.Dot(t.n, n) > 0.99995);
                if (i < 0)
                {
                    double top = double.MinValue;
                    foreach (var q in s.polys) foreach (var v in q.v) top = Math.Max(top, V3d.Dot(n, v));
                    i = tops.Count;
                    tops.Add((n, top));
                }
                // Só conta o que está mesmo por fora.
                if (at < tops[i].top - 0.004) continue;
                double a = p.Area();
                if (Math.Max(Math.Abs(n.x), Math.Max(Math.Abs(n.y), Math.Abs(n.z))) > 0.9995) flat += a;
                else { slant += a; slants.Add((n, a)); }
            }
            float[] d = { s.size.x, s.size.y, s.size.z };
            if (slant < 0.06 * (flat + slant))
            {
                Array.Sort(d);
                return d[2] < d[0] * 1.35f ? "Cubo" : d[1] > d[0] * 2.2f && d[2] < d[1] * 2.6f ? "Placa" : d[2] > d[1] * 1.6f ? "Barra" : d[1] > d[0] * 1.6f ? "Placa" : "Cubo";
            }
            // Redonda: tudo o que é inclinado está à volta do mesmo eixo.
            for (int k = 0; k < 3; k++)
            {
                double off = 0;
                foreach (var (n, a) in slants) if (Math.Abs(k == 0 ? n.x : k == 1 ? n.y : n.z) > 0.02) off += a;
                if (off > slant * 0.1) continue;
                var ways = new HashSet<int>();
                foreach (var (n, _) in slants) ways.Add((int)Math.Round((k == 0 ? Math.Atan2(n.z, n.y) : k == 1 ? Math.Atan2(n.x, n.z) : Math.Atan2(n.y, n.x)) * 18 / Math.PI));
                if (ways.Count <= 2) return "Rampa";
                float across = Mathf.Max(d[(k + 1) % 3], d[(k + 2) % 3]), ratio = d[k] / across;
                if (ways.Count < 8) return Other;
                return ratio < 0.65f ? "Disco" : ratio > 3 ? "Varão" : "Cilindro";
            }
            return slants.Select(x => x.n).Distinct().Count() <= 2 ? "Rampa" : Other;
        }

        // ---------- Certa ou errada ----------

        static readonly Dictionary<PartShape, bool> right = new Dictionary<PartShape, bool>();
        static (Order, int, Game) rightFor;
        /// <summary>Certa é a que é igual a uma peça do pedido de agora, ou de um já feito.</summary>
        public static bool Right(PartShape s)
        {
            var book = Game.I.orders;
            var now = (book.Current, book.done.Count, Game.I);
            if (rightFor != now || right.Count > 300) { right.Clear(); rightFor = now; }
            if (!right.TryGetValue(s, out bool yes)) right[s] = yes = book.Models().Exists(m => m.Ok(s));
            return yes;
        }
    }

    /// <summary>As peças que o jogador criou: as que saem das máquinas dele, as formas que guardou, e as que já passaram num separador.</summary>
    static class SortPieces
    {
        public sealed class Known
        {
            public string key, name, text;
            public PartShape shape;
            public SorterRules.Value Value => new SorterRules.Value { key = key, name = name, shape = text };
        }

        /// <summary>A forma de uma peça escolhida. A de uma máquina muda com ela; se a máquina já não existe, fica a última que se viu.</summary>
        public static PartShape Find(SorterRules.Value v)
        {
            if (v.key.StartsWith("m:", StringComparison.Ordinal))
            {
                int cut = v.key.LastIndexOf('#');
                if (cut > 2 && int.TryParse(v.key.Substring(cut + 1), out int which) && Game.I.library.Find(v.key.Substring(2, cut - 2)) is MachineBlueprint b
                    && PairPart.Final(b, Game.I.orders, Game.I.library, 0, which) is PartShape made) return made;
            }
            return Read(v.shape);
        }

        static readonly Dictionary<string, PartShape> read = new Dictionary<string, PartShape>();
        static PartShape Read(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            if (read.TryGetValue(text, out var s)) return s;
            try { s = ShapeText.Read(text); }
            catch (Exception e) { Debug.LogWarning("Peça de uma regra: " + e.Message); }
            return read[text] = s;
        }

        internal static string Mark(SorterRules.Value v)
        {
            int cut = v.key.LastIndexOf('#');
            return v.key.StartsWith("m:", StringComparison.Ordinal) && cut > 2 && Game.I.library.Find(v.key.Substring(2, cut - 2)) is MachineBlueprint b ? PairPart.FinalKey(b, Game.I.library) + v.key.Substring(cut) : v.key;
        }

        /// <summary>O que muda na lista.</summary>
        internal static string Key(Sorter k)
        {
            var g = Game.I;
            return string.Join("|", g.library.items.ConvertAll(b => b.id + b.name + PairPart.FinalKey(b, g.library))) + "|" + string.Join("|", g.shapes.List().ConvertAll(f => f.name)) + "|" + k.seen.Count + g.orders.done.Count;
        }

        public static List<Known> All(Sorter k)
        {
            var g = Game.I;
            var all = new List<Known>();
            var texts = new HashSet<string>();
            void Add(string key, string name, PartShape s)
            {
                if (s == null) return;
                string text = ShapeText.Of(s);
                if (texts.Add(text)) all.Add(new Known { key = key ?? "s:" + text, name = name, shape = s, text = text });
            }
            foreach (var b in g.library.items)
            {
                int n = 0;
                foreach (int which in PairPart.Outs(b))
                {
                    Add($"m:{b.id}#{which}", n == 0 ? b.name : $"{b.name}, {(b.Nests && which > 0 ? "peça" : "sobra")} {n}", PairPart.Final(b, g.orders, g.library, 0, which));
                    n++;
                }
            }
            foreach (var (name, shape) in g.shapes.List()) Add("f:" + name, name, shape);
            foreach (var (name, shape) in k.seen) Add(null, name, shape);
            return all;
        }
    }
}
