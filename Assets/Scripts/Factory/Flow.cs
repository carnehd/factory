using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Uma peça a meio do caminho, para se gravar e voltar ao sítio: em cima de um tapete, dentro de uma máquina ou num elevador.
    /// O que quer dizer cada número só o sabe quem a tem. Sem peça, é o estado do mecanismo que as leva.
    /// </summary>
    sealed class Moving
    {
        public PartItem item;
        /// <summary>A forma com que se grava, quando não é a que a peça tem agora.</summary>
        public PartShape shape;
        /// <summary>Que lugar é, dentro de quem a tem.</summary>
        public int spot;
        public int a, b;
        public float x, y;
        public Vector3 at;
        /// <summary>De que controlo saiu, ou o que o controlo onde está já decidiu.</summary>
        public CheckerLog.Ticket ticket;
    }

    /// <summary>Uma dessas peças no ficheiro: id é de quem a tem, s a forma, a contar de 1, ou 0 sem peça, e note o bilhete do controlo, a contar de 1.</summary>
    [Serializable] public sealed class FlowData { public int id, s, spot, a, b, note, asks; public float x, y, heat, share, twist; public Vector3 at; }
    [Serializable] public sealed class NoteData { public int s, checker, n, to, exit, day; public string name, why; }

    /// <summary>Todas as peças que vão a meio, e as formas delas em texto.</summary>
    [Serializable]
    public sealed class FlowSheet
    {
        public List<FlowData> all = new List<FlowData>();
        public List<string> shapes = new List<string>();
        public List<NoteData> notes = new List<NoteData>();

        internal static FlowSheet From(Game g)
        {
            var d = new FlowSheet();
            var known = new Dictionary<PartShape, int>();
            var texts = new Dictionary<string, int>();
            int Shape(PartShape s)
            {
                if (s == null) return 0;
                if (known.TryGetValue(s, out int i)) return i;
                string text = ShapeText.Of(s);
                if (!texts.TryGetValue(text, out i)) { d.shapes.Add(text); texts[text] = i = d.shapes.Count; }
                return known[s] = i;
            }
            var here = new List<Moving>();
            foreach (var e in g.grid.entities)
            {
                here.Clear();
                e.Pack(here);
                foreach (var f in here)
                {
                    var o = new FlowData { id = e.id, spot = f.spot, a = f.a, b = f.b, x = f.x, y = f.y, at = f.at };
                    if (f.item != null) (o.s, o.heat, o.share, o.twist) = (Shape(f.shape ?? f.item.Shape), f.item.Heat, f.item.share, f.item.twist);
                    if (f.item != null && f.item.asksOf == g.orders.Current) o.asks = f.item.asks;
                    if ((f.ticket ?? f.item?.ticket) is CheckerLog.Ticket t)
                    {
                        d.notes.Add(new NoteData { s = Shape(t.shape), checker = t.checker, n = t.n, to = t.to, exit = t.exit, day = t.day, name = t.name, why = t.why });
                        o.note = d.notes.Count;
                    }
                    d.all.Add(o);
                }
            }
            return d;
        }

        /// <summary>
        /// Volta a pôr as peças onde iam, já com a fábrica toda montada. Uma que não dê para repor perde-se, sem estragar o resto.
        /// Devolve quantas se perderam.
        /// </summary>
        internal int Into(Game g)
        {
            if (all == null || all.Count == 0) return 0;
            int lost = 0;
            // Os tapetes têm de saber já quais é que juntam peças.
            if (g.belts.Runs.Dirty) g.belts.Runs.Fit();
            var by = new Dictionary<int, Entity>();
            foreach (var e in g.grid.entities) by[e.id] = e;
            var read = new PartShape[shapes.Count];
            PartShape Shape(int i) => i <= 0 ? null : read[i - 1] ??= ShapeText.Read(shapes[i - 1]);
            // Vazio no ficheiro é o mesmo que nada.
            string Text(string s) => string.IsNullOrEmpty(s) ? null : s;
            var touched = new List<Entity>();
            foreach (var o in all)
            {
                PartItem item = null;
                try
                {
                    if (!by.TryGetValue(o.id, out var e)) { if (o.s > 0) lost++; continue; }
                    var f = new Moving { spot = o.spot, a = o.a, b = o.b, x = o.x, y = o.y, at = o.at };
                    if (o.note > 0)
                    {
                        var n = notes[o.note - 1];
                        f.ticket = new CheckerLog.Ticket { checker = n.checker, n = n.n, to = n.to, exit = n.exit, day = n.day, shape = Shape(n.s), name = Text(n.name), why = Text(n.why) };
                    }
                    if (o.s > 0)
                    {
                        f.item = item = new PartItem(Shape(o.s), g.world) { share = o.share, twist = o.twist, ticket = f.ticket };
                        if (o.heat > 21) item.Heat = o.heat;
                        if (o.asks > 0) g.flow.Tag(item, o.asks);
                        FactoryGrid.Paint(item.t.gameObject, FactoryGrid.Level(e.cells[0]));
                    }
                    e.Unpack(f);
                    if (touched.Count == 0 || touched[touched.Count - 1] != e) touched.Add(e);
                }
                catch (Exception e)
                {
                    lost++;
                    Debug.LogWarning("Peça guardada: " + e.Message);
                    if (item != null && item.t) item.Destroy();
                }
            }
            // Só com todas no sítio é que cada uma volta a marcar lugar no que tem à frente. Os tapetes primeiro: há máquinas que olham para eles.
            foreach (bool belts in new[] { true, false })
                foreach (var e in touched)
                    if (e is Belt == belts)
                        try { e.Rejoin(); } catch (Exception x) { Debug.LogWarning("Peça guardada, lugar à frente: " + x.Message); }
            return lost;
        }
    }
}
