using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Que máquina da fábrica fez cada elemento de uma peça. Compara-se a forma, virada para qualquer lado e sem contar a cor: a cabine
    /// pinta, não cria. Ganha a que faz o elemento sozinho; só sem nenhuma conta a montagem onde ele acabou de ficar assim.
    /// </summary>
    public sealed class ShapeMakers
    {
        /// <summary>A máquina, ou null. Comprado: a forma é a de um material tal como chega.</summary>
        public sealed class Found { public Machine machine; public bool bought; }
        public readonly Found[] of;
        readonly IEnumerator<bool> work;
        public bool Done { get; private set; }

        public ShapeMakers(Game g, PieceBits bits)
        {
            of = new Found[bits.all.Count];
            work = Look(g, bits);
        }

        /// <summary>Um bocado do trabalho por imagem, para o jogo não prender numa fábrica grande.</summary>
        public void Step(float ms)
        {
            float until = Time.realtimeSinceStartup + ms / 1000;
            while (!Done && Time.realtimeSinceStartup < until) Done = !work.MoveNext();
        }

        sealed class Output { public Machine machine; public PieceBit bit; public int bodies; public bool shaped; }

        IEnumerator<bool> Look(Game g, PieceBits bits)
        {
            var all = new List<Output>();
            var had = new HashSet<PartShape>();
            var drawn = new HashSet<string>();
            void Take(Machine m, PartShape s)
            {
                if (s == null || !had.Add(s)) return;
                // Quem só lixa ou vira recebe a forma já feita.
                bool shaped = m.bp.IsAssembler || !(PairPart.Input(m.bp, g.orders, g.library) is PartShape i) || Mathf.Abs(i.volume - s.volume) > 1e-5f;
                foreach (var b in s.bodies) all.Add(new Output { machine = m, bit = PieceBits.One(b), bodies = s.bodies.Count, shaped = shaped });
            }
            foreach (var m in g.grid.entities.OfType<Machine>().ToArray())
            {
                if (m.bp.IsBooth || m.removed) continue;
                for (int i = 0; i < 2; i++) Take(m, m.LastOut(m.OutCell(i)));
                if (drawn.Add(m.bp.id)) foreach (int n in PairPart.Outs(m.bp).ToArray()) { Take(m, PairPart.Final(m.bp, g.orders, g.library, 0, n)); yield return true; }
            }
            for (int i = 0; i < of.Length; i++)
            {
                var want = bits.all[i];
                Output best = null;
                (int, int, int, float) score = default;
                foreach (var o in all)
                {
                    if (!Near(want, o.bit)) continue;
                    float like = Like(want, o.bit);
                    yield return true;
                    if (like < Enough) continue;
                    bool exact = Mathf.Abs(want.shape.volume - o.bit.shape.volume) < want.shape.volume * 1e-4f;
                    var now = (exact ? 0 : 1, o.bodies, o.shaped ? 0 : 1, -like);
                    if (best == null || now.CompareTo(score) < 0) (best, score) = (o, now);
                }
                bool bought = false;
                if (best == null || best.bodies > 1 || !best.shaped)
                    foreach (RawForm f in System.Enum.GetValues(typeof(RawForm)))
                    {
                        var kind = new RawKind(f, want.shape.substance);
                        if (bought || want.shape.substance == Substance.Areia || kind.Bulk) continue;
                        var raw = PieceBits.One(PartShape.Raw(kind).bodies[0]);
                        bought = Near(want, raw) && Mathf.Abs(want.shape.volume - raw.shape.volume) < want.shape.volume * 1e-3f && Like(want, raw) >= Enough;
                        yield return true;
                    }
                of[i] = new Found { machine = bought ? null : best?.machine, bought = bought };
                yield return true;
            }
        }

        const float Enough = 0.97f;
        static float Like(PieceBit a, PieceBit b) => a.Straight.Similarity(b.Straight, Enough - 0.01f);

        /// <summary>Do mesmo material, com o mesmo volume e as mesmas medidas, seja para que lado for. Poupa quase todas as comparações.</summary>
        static bool Near(PieceBit a, PieceBit b)
        {
            if (a.shape.substance != b.shape.substance || Mathf.Min(a.shape.volume, b.shape.volume) < 0.97f * Mathf.Max(a.shape.volume, b.shape.volume)) return false;
            float[] x = { a.size.x, a.size.y, a.size.z }, y = { b.size.x, b.size.y, b.size.z };
            System.Array.Sort(x);
            System.Array.Sort(y);
            for (int i = 0; i < 3; i++) if (Mathf.Abs(x[i] - y[i]) > 0.012f) return false;
            return true;
        }
    }
}
