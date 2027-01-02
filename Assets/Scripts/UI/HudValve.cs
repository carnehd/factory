using UnityEngine;

namespace Factory
{
    public sealed partial class Hud
    {
        /// <summary>A válvula em que se clicou.</summary>
        Tube valveAt;
        Tube ValveShown => valveAt?.valve != null && game.tubes.Holds(valveAt) && FactoryGrid.Level(valveAt.cell) == game.ViewLevel ? valveAt : null;

        /// <summary>Abre o painel desta válvula, à direita.</summary>
        internal void ShowValve(Tube t)
        {
            ShowCard(null);
            valveAt = t;
            RefreshRing(true);
        }

        string NameOf(Tubes.Arm a) => a.gives ? a.ink >= 0 ? InkName(a.ink) : "A misturadora" : a.thing != null ? (a.thing is Vat { Mixes: false } ? "o " : "a ") + char.ToLower(NameOf(a.thing)[0]) + NameOf(a.thing).Substring(1) : "tubo sem saída";
        string NameOf((int open, Tubes.Arm a, Tubes.Arm b) o) => o.b.gives ? NameOf(o.a) + ", dos dois lados" : First(NameOf(o.a) + (o.a.gives ? " para " : " e ") + NameOf(o.b));
        static string First(string s) => char.ToUpper(s[0]) + s.Substring(1);

        /// <summary>O que passa agora nesta válvula, numa frase.</summary>
        internal string StateOf(Tube t)
        {
            if (t.valve.open == 0) return "Fechada";
            foreach (var o in game.tubes.Turns(t)) if (o.open == t.valve.open) return NameOf(o);
            return "Aberta, sem tinta";
        }

        string ValveKey(Tube t) => $"v{t.GetHashCode()}|{t.valve.open}|{string.Join("/", game.tubes.Turns(t).ConvertAll(o => o.open + NameOf(o) + game.TurnCost(t, o.open)))}";

        void ValvePanel(Tube t)
        {
            SideBox("valve", "Válvula", () => { valveAt = null; RefreshRing(true); });
            SideSay("O que passa", 20, null, 0);
            void Row(string id, string text, int open)
            {
                var b = Choice(id, t.valve.open == open, () => { game.TurnValve(t, open); RefreshRing(true); }, Slab, SlabOver, 46, 12, 7);
                (b.style.marginBottom, b.style.justifyContent) = (6, UnityEngine.UIElements.Justify.FlexStart);
                b.Add(Cut(Say(text, 19)));
                senseBox.Add(b);
            }
            var all = game.tubes.Turns(t);
            int dear = 0;
            for (int i = 0; i < all.Count; i++)
            {
                Row("valve-" + i, NameOf(all[i]), all[i].open);
                if (all[i].open != t.valve.open) dear = Mathf.Max(dear, game.TurnCost(t, all[i].open));
            }
            Row("valve-shut", "Fechada", 0);
            if (dear > 0) SideSay($"Trocar de cor perde a tinta que está no tubo: {Ui.Euro(dear)}.", 18, Words, 4);
            if (t.Ways == 2) SideSay("Puxa outro tubo até à válvula para poderes trocar de cor ou de destino.", 18, Words, 4);
            SideButton("valve-remove", "trash", $"Tirar a válvula, recebes {Ui.Euro(Balance.ValvePrice * Balance.TubeBack / 100)}", () => { if (game.TakeValve(t)) valveAt = null; }, Slab, SlabOver);
        }
    }
}
