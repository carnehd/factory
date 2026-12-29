using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O pulmão: as medidas ao comprar, o que faz às peças, e quantas tem.</summary>
    public sealed partial class Hud
    {
        string NameOf(BufferRack r)
        {
            var all = game.grid.entities.FindAll(e => e is BufferRack);
            return "Pulmão" + (all.Count > 1 ? " " + (all.IndexOf(r) + 1) : "");
        }

        (string kind, string icon, string text) StateOf(BufferRack r)
        {
            string has = $"{r.Kept} de {r.Room}";
            return r.off ? ("hm", "pause", "Desligado")
                : game.grid[r.OutCell] == null && (r.Mode != RackMode.Guardar || r.Full || r.Stranger) ? ("no", "warn", r.Mode == RackMode.Devolver ? "Falta um tapete à saída" : r.Full ? "Cheio, e falta um tapete à saída" : r.Stranger ? "Veio outra peça, e falta um tapete à saída" : "Falta um tapete à saída")
                : r.Blocked && r.Mode == RackMode.Devolver ? ("no", "warn", "Saída parada")
                : r.Blocked && r.Full ? ("no", "warn", "Cheio, e a saída está parada")
                : r.Stranger ? ("no", "warn", "Só aceita um tipo de peça, e veio outra")
                : r.Storing ? ("ok", "play", $"A guardar, {has}")
                : r.Giving ? ("ok", "play", $"A devolver, {has}")
                : ("ok", "check", has);
        }

        delegate void OptionRow(string label, string name, IReadOnlyList<string> texts, int now, Action<int> pick);

        /// <summary>As medidas, antes de o pousar.</summary>
        void RackOptions(OptionRow choices)
        {
            var s = game.build.RackInHand;
            void Pick(string label, string name, int[] all, int now, Func<int, RackSize> with, int more = 0) =>
                choices(label, name, Array.ConvertAll(all, n => (n + more).ToString()), Array.IndexOf(all, now), i => game.build.StartRack(with(all[i])));
            Pick("Comprimento", "rack-length-", RackSize.Lengths, s.length, n => new RackSize(n, s.width, s.height), 100);
            Pick("Largura", "rack-width-", RackSize.Widths, s.width, n => new RackSize(s.length, n, s.height));
            Pick("Altura", "rack-height-", RackSize.Heights, s.height, n => new RackSize(s.length, s.width, n));
            var o = game.orders.Current;
            string own = o == null ? "" : $", ou {BufferRack.CountOf(s, o.target)} do pedido atual ({o.title})";
            options.Add(Ui.Text($"Medidas em cm. Ocupa {s.CellsLong} × {s.CellsWide} células e custa {Ui.Euro(BufferRack.Price(s))}. Leva {BufferRack.CountOf(s, PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira)))} cubos inteiros{own}. Aceita um só tipo de peça de cada vez.", "value", "wrap"));
            if (s.Floors > 1) options.Add(Ui.Text("Com esta altura passa para o andar de cima, se o houver: lá também precisa do lugar livre.", "muted", "wrap"));
        }

        void RackStrip(VisualElement row, BufferRack r)
        {
            var box = Boxed(row, "O que faz às peças");
            for (int i = 0; i < BufferRack.Modes.Length; i++)
            {
                var m = (RackMode)i;
                var b = Ui.Button(BufferRack.Modes[i], () => { r.Set(m); RefreshStrip(); }, "text", "tall");
                b.name = "rack-mode-" + i;
                b.EnableInClassList("on", r.Mode == m);
                box.Add(b);
            }
            row.Add(Ui.Text(r.Mode switch
            {
                RackMode.Guardar => "Guarda as peças do tipo da primeira, até encher. As outras seguem em frente.",
                RackMode.Devolver => "Devolve o que tem, uma a uma. O que chega segue em frente.",
                _ => "Guarda quando a linha à frente está parada e devolve quando há lugar. Só um tipo de peça de cada vez."
            }, "muted", "strip-say"));
        }

        Item RackItem(BufferRack r) => new Item
        {
            id = "placed-rack-" + game.grid.entities.OfType<BufferRack>().ToList().IndexOf(r), name = NameOf(r), pic = thumbs.Buffer(), state = () => StateOf(r), click = () => GoTo(r), on = shown == r,
            sheet = to => Cells(to, ("shelf", "guardadas", () => r.Kept.ToString()), ("box", "cabem", () => r.Room.ToString()), ("bolt", "luz por dia", () => LightOf(r)))
        };
    }
}
