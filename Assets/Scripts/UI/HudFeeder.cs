using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O menu da fonte de material, à direita: o que larga, em que forma, e quantas peças por minuto.</summary>
    public sealed partial class Hud
    {
        VisualElement feedBox;
        string feedKey;
        bool feedShut;
        Entity feedOf;

        string NameOf(Feeder f)
        {
            var all = game.grid.entities.FindAll(e => e is Feeder);
            return all.Count > 1 ? "Fonte de material " + (all.IndexOf(f) + 1) : "Fonte de material";
        }

        static (string kind, string icon, string text) StateOf(Feeder f) =>
            f.held && !f.shut ? Waiting(f)
            : f.off ? ("hm", "pause", "Parada")
            : f.Loose ? ("no", "warn", "Falta um tapete à saída")
            : f.Follow > 0 && !Game.I.senses.HasReader ? ("no", "warn", "Falta um leitor de pedidos")
            : f.Enough ? ("hm", "check", "O pedido não precisa de mais")
            : f.Refused != null ? ("no", "warn", "O tapete não serve")
            : f.Blocked ? ("hm", "pause", "À espera de lugar no tapete")
            : ("ok", "play", "A largar " + (f.Kind.substance == Substance.Areia ? "areia" : f.Kind.ToString().ToLower()));

        void RefreshFeeder()
        {
            var f = ringKey != null && !Bulk ? shown as Feeder : null;
            if (f != feedOf) (feedOf, feedShut) = (f, false);
            string key = f == null || feedShut || autoFor != null ? null : $"{f.id}{f.GetHashCode()}{f.Kind}{f.PerMinute}";
            if (key == feedKey) return;
            feedKey = key;
            feedBox?.RemoveFromHierarchy();
            feedBox = null;
            if (key != null) FillFeeder(f);
        }

        void FillFeeder(Feeder f)
        {
            var box = feedBox = new VisualElement { name = "feeder", pickingMode = PickingMode.Position };
            Place(box, top: 90, right: 22, width: 372);
            (box.style.backgroundColor, box.style.color) = (SortBack, Words);
            (box.style.paddingLeft, box.style.paddingRight, box.style.paddingTop, box.style.paddingBottom) = (17, 17, 14, 12);
            Border(box, 3, Gold);
            Round(box, 12);
            root.Insert(root.IndexOf(factoryUi) + 1, box);

            var top = Line();
            var title = Say(NameOf(f), 28);
            (title.name, title.style.unityFontStyleAndWeight, title.style.flexGrow) = ("feeder-title", FontStyle.Bold, 1);
            top.Add(title);
            var shut = Tap("feeder-close", () => { feedShut = true; RefreshRing(true); }, Color.clear, SlabOver, 8);
            (shut.style.width, shut.style.height) = (40, 40);
            shut.Add(Mark("x", 22));
            top.Add(shut);
            box.Add(top);

            void Pick(Action change) { change(); (game.build.Feed, game.build.FeedRate) = (f.Kind, f.PerMinute); RefreshRing(true); }
            void Title(string text)
            {
                var t = Say(text, 20, Faint);
                (t.style.marginTop, t.style.marginBottom) = (8, 6);
                box.Add(t);
            }
            VisualElement Grid()
            {
                var g = Ui.Box();
                (g.style.flexDirection, g.style.flexWrap) = (FlexDirection.Row, Wrap.Wrap);
                box.Add(g);
                return g;
            }
            void Card(VisualElement grid, string name, string text, RawKind kind, bool on, float wide, float high, bool last, Action click)
            {
                var c = Tap(name, () => Pick(click), on ? SortLit : Inset, on ? SortLit : SlabOver, 9);
                (c.style.width, c.style.height, c.style.flexDirection, c.style.marginBottom, c.style.marginRight) = (wide, high, FlexDirection.Column, 7, last ? 0 : 7);
                (c.style.paddingLeft, c.style.paddingRight) = (0, 0);
                Border(c, 3, on ? Gold : Color.clear);
                if (on) c.AddToClassList("on");
                var pic = thumbs.Raw(kind);
                (pic.style.width, pic.style.height, pic.style.flexGrow, pic.style.flexShrink, pic.pickingMode) = (wide - 22, high - 40, 0, 0, PickingMode.Ignore);
                (pic.style.alignSelf, pic.style.marginLeft, pic.style.marginRight) = (Align.Center, 0, 0);
                c.Add(pic);
                c.Add(Say(text, 18));
                grid.Add(c);
            }

            Title("Material");
            var stuff = Grid();
            for (int i = 0; i < ovalOrder.Length; i++)
            {
                var s = ovalOrder[i];
                Card(stuff, "feeder-" + s, s.ToString(), Feeder.Fit(new RawKind(f.Kind.form, s)), f.Kind.substance == s, 106, 104, i % 3 == 2, () => f.Choose(new RawKind(f.Kind.form, s)));
            }

            Title("Forma");
            var forms = Feeder.FormsOf(f.Kind.substance);
            var shapes = Grid();
            for (int i = 0; i < forms.Length; i++)
            {
                var k = new RawKind(forms[i], f.Kind.substance);
                Card(shapes, "feeder-" + forms[i], k == RawKind.Sand ? "Caixa" : forms[i].ToString(), k, f.Kind == k, 77.5f, 88, i % 4 == 3, () => f.Choose(k));
            }

            Title("Peças por minuto");
            var row = Line();
            for (int i = 0; i < Feeder.Rates.Length; i++)
            {
                int n = Feeder.Rates[i];
                var b = Choice("feeder-rate-" + n, f.PerMinute == n, () => Pick(() => f.PerMinute = n), Slab, SlabOver, 40, 0, 7);
                (b.style.width, b.style.marginRight, b.style.marginBottom, b.tooltip) = (60.5f, i == Feeder.Rates.Length - 1 ? 0 : 7, 6, n == 60 ? "Uma por segundo, se o tapete tiver lugar" : $"Uma a cada {60 / n} segundos");
                if (f.PerMinute == n) b.AddToClassList("on");
                b.Add(Say(n.ToString(), 20));
                row.Add(b);
            }
            box.Add(row);
        }
    }
}
