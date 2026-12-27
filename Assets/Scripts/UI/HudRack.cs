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
                : game.grid[r.OutCell] == null ? ("no", "warn", "Falta um tapete à saída")
                : r.Full ? ("no", "warn", r.Mode == RackMode.Devolver ? "Saída parada" : "Já não cabe mais nada")
                : r.Storing ? ("ok", "play", $"A guardar, {has}")
                : r.Giving ? ("ok", "play", $"A devolver, {has}")
                : ("ok", "check", has);
        }

        delegate void OptionRow(string label, string name, IReadOnlyList<string> texts, int now, Action<int> pick);

        /// <summary>As medidas, antes de o pousar.</summary>
        void RackOptions(OptionRow choices)
        {
            var s = game.build.RackInHand;
            void Pick(string label, string name, int[] all, int now, Func<int, RackSize> with) =>
                choices(label, name, Array.ConvertAll(all, n => n.ToString()), Array.IndexOf(all, now), i => game.build.StartRack(with(all[i])));
            Pick("Comprimento, em cm", "rack-length-", RackSize.Sides, s.length, n => new RackSize(n, s.width, s.height));
            Pick("Largura, em cm", "rack-width-", RackSize.Sides, s.width, n => new RackSize(s.length, n, s.height));
            Pick("Altura, em cm", "rack-height-", RackSize.Heights, s.height, n => new RackSize(s.length, s.width, n));
            var o = game.orders.Current;
            string own = o == null ? "" : $", ou {BufferRack.CountOf(s, o.target)} do pedido atual ({o.title})";
            options.Add(Ui.Text($"Ocupa {s.CellsLong} × {s.CellsWide} células e custa {Ui.Euro(BufferRack.Price(s))}. Leva {BufferRack.CountOf(s, PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira)))} cubos inteiros{own}.", "value", "wrap"));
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
                RackMode.Guardar => "Guarda tudo o que chega até encher. Depois, as peças seguem em frente.",
                RackMode.Devolver => "Devolve o que tem, uma de cada fila em cada viagem. O que chega segue em frente.",
                _ => "Guarda quando a linha à frente está parada e devolve quando há lugar."
            }, "muted", "strip-say"));
        }

        Item RackItem(BufferRack r) => new Item
        {
            id = "placed-rack-" + game.grid.entities.OfType<BufferRack>().ToList().IndexOf(r), name = NameOf(r), pic = thumbs.Buffer(), state = () => StateOf(r), click = () => GoTo(r), on = shown == r,
            sheet = to => Cells(to, ("shelf", "guardadas", () => r.Kept.ToString()), ("box", "cabem", () => r.Room.ToString()), ("bolt", "luz por dia", () => LightOf(r)))
        };
    }
}
