using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>As peças com que se fazem as filas do Armazém, do Espaço e dos Pedidos: a explicação em cima, os separadores e os cartões. São as medidas da fila dos Tapetes.</summary>
    public sealed partial class Hud
    {
        /// <summary>A faixa por cima dos separadores: o que está escolhido, as escolhas e os botões.</summary>
        sealed class Slip
        {
            public readonly VisualElement box = Ui.Box("row");
            readonly VisualElement says = Ui.Box();

            public Slip(string id, float wide)
            {
                box.name = id;
                box.pickingMode = PickingMode.Position;
                (box.style.alignSelf, box.style.backgroundColor, box.style.maxWidth, box.style.marginBottom) = (Align.Center, Glassy, wide, 7);
                (box.style.paddingLeft, box.style.paddingRight, box.style.paddingTop, box.style.paddingBottom) = (14, 10, 9, 9);
                Round(box, D(12));
                (says.style.flexShrink, says.style.marginRight, says.style.minHeight, says.style.justifyContent) = (1, 24, 60, Justify.Center);
                box.Add(says);
            }

            /// <summary>Uma linha da explicação. A primeira é o nome.</summary>
            public Label Tell(string text, Color? colour = null)
            {
                bool first = says.childCount == 0;
                var t = Say(text, first ? 17 : 16, colour ?? (says.childCount > 1 ? Faint : (Color?)null));
                (t.style.whiteSpace, t.style.flexShrink) = (WhiteSpace.Normal, 1);
                if (first) t.style.unityFontStyleAndWeight = FontStyle.Bold;
                says.Add(t);
                return t;
            }

            public VisualElement Choices(string title)
            {
                var all = Ui.Box();
                (all.style.flexShrink, all.style.marginRight) = (0, 16);
                all.Add(Say(title, 16, Faint));
                var row = Line();
                row.style.marginTop = 4;
                all.Add(row);
                box.Add(all);
                return row;
            }

            public void Pick(VisualElement to, string id, string text, bool on, Action click, float least = 34, string tip = null, string icon = null)
            {
                var b = Choice(id, on, click, Slab, SlabOver, 30, 8, 5);
                (b.style.minWidth, b.tooltip) = (least, tip);
                if (to.childCount > 0) b.style.marginLeft = 4;
                if (icon != null) b.Add(Mark(icon, 17, text == null ? 0 : 7));
                if (text != null) b.Add(Say(text, 16));
                to.Add(b);
            }

            public void Colours(VisualElement to, string id, int on, Action<int> pick) => Swatches(to, id, on, pick, 30);

            /// <summary>Um botão da ponta: o principal a amarelo, os outros a cinzento.</summary>
            public VisualElement Do(string id, string icon, string text, Action click, bool main = true, bool works = true, string tip = null)
            {
                var b = Tap(id, click, main ? Gold : Slab, main ? GoldOver : SlabOver, D(12), works);
                (b.style.height, b.style.paddingLeft, b.style.paddingRight, b.style.color, b.style.marginLeft, b.tooltip) = (44, 14, 16, main ? Panel : Words, 6, tip);
                b.Add(Mark(icon, 16, 8));
                b.Add(Say(text, 18));
                box.Add(b);
                return b;
            }
        }

        /// <summary>As oito cores das zonas e das marcas.</summary>
        static void Swatches(VisualElement to, string id, int on, Action<int> pick, float wide)
        {
            for (int i = 0; i < Zones.Colors.Length; i++)
            {
                int c = i;
                var colour = Pal.Get(Zones.Colors[i].pal);
                var b = Tap(id + i, () => pick(c), colour, colour, 5);
                (b.style.width, b.style.height, b.tooltip) = (wide, 30, Zones.Colors[i].name);
                if (i > 0) b.style.marginLeft = 4;
                Border(b, 3, on == i ? Words : new Color(0, 0, 0, 0.35f));
                if (on == i) b.AddToClassList("on");
                to.Add(b);
            }
        }

        /// <summary>Os separadores de uma fila, ao meio. À direita ficam as setas das páginas, se houver mais do que uma, e um botão a mais.</summary>
        void FileTabs(string id, string[] names, string[] icons, int on, Action<int> pick, (int at, int last, Action<int> to)? pages = null, VisualElement more = null, Func<int, string> count = null)
        {
            var tabs = Ui.Box("row");
            (tabs.style.justifyContent, tabs.style.height, tabs.style.marginBottom) = (Justify.Center, D(84), D(22));
            for (int i = 0; i < names.Length; i++)
            {
                int t = i;
                var b = Choice(id + i, on == i, () => pick(t), Glassy, Inset, D(84), D(32), D(12));
                b.Add(Mark(icons[i], D(40), D(17)));
                b.Add(Say(names[i], D(43)));
                if (count?.Invoke(i) is string n)
                {
                    var l = Say(n, D(43), on == i ? new Color32(0x9A, 0x6A, 0, 255) : Gold);
                    l.style.marginLeft = 7;
                    b.Add(l);
                }
                if (i > 0) b.style.marginLeft = D(15);
                tabs.Add(b);
            }
            if (more != null) { more.style.marginLeft = D(15); tabs.Add(more); }
            if (pages is var (at, last, to) && last > 0)
            {
                var before = Arrow(id + "before", true, at > 0, () => to(at - 1), D(107), D(84), D(44), Panel, Inset);
                var next = Arrow(id + "next", false, at < last, () => to(at + 1), D(107), D(84), D(44), Panel, Inset);
                (before.style.marginLeft, next.style.marginLeft) = (D(40), D(8));
                tabs.Add(before);
                tabs.Add(next);
            }
            stripBox.Add(tabs);
        }

        /// <summary>Quantos cartões cabem de uma vez.</summary>
        static int CardsIn(float wide) => Mathf.Clamp(Mathf.FloorToInt((wide + D(14)) / D(235)), 1, 14);

        VisualElement FileRow(string id)
        {
            var row = Ui.Box("row");
            row.name = id;
            row.style.justifyContent = Justify.Center;
            stripBox.Add(row);
            return row;
        }

        /// <summary>Um cartão de uma fila, com as medidas dos das máquinas.</summary>
        static VisualElement FileCard(VisualElement row, string id, string name, string under, VisualElement pic, bool on, Action choose, string tip = null, Color? ink = null, bool warn = false, bool shut = false)
        {
            var c = Tap(id, choose, on ? Gold : Dark, on ? Gold : Dark, D(15));
            (c.style.width, c.style.height, c.style.flexDirection, c.style.alignItems, c.style.justifyContent, c.style.overflow, c.tooltip) = (D(221), D(275), FlexDirection.Column, Align.Stretch, Justify.FlexStart, Overflow.Hidden, tip);
            Border(c, D(3), on ? Gold : Edge);
            if (on) c.AddToClassList("on");
            else
            {
                c.RegisterCallback<PointerEnterEvent>(_ => Border(c, D(3), EdgeOver));
                c.RegisterCallback<PointerLeaveEvent>(_ => Border(c, D(3), Edge));
            }
            if (row.childCount > 0) c.style.marginLeft = D(14);
            var back = Ui.Box();
            back.name = "card-back";
            // Sem nada por baixo do nome, a imagem enche o cartão.
            (back.style.height, back.style.backgroundColor, back.style.flexShrink) = (D(under == null ? 207 : 172), Shade, 0);
            if (under == null && !(pic is Icon)) Fill(pic);
            if (pic is Icon) (back.style.alignItems, back.style.justifyContent) = (Align.Center, Justify.Center);
            else { pic.AddToClassList("piece-pic"); pic.style.bottom = 0; }
            if (shut) pic.style.opacity = 0.4f;
            back.Add(pic);
            c.Add(back);
            void Badge(string icon, Color colour, Color mark)
            {
                var b = Place(Ui.Box(), right: 3, top: 3, width: 22, height: 22);
                (b.style.backgroundColor, b.style.alignItems, b.style.justifyContent, b.style.color) = (colour, Align.Center, Justify.Center, mark);
                Round(b, 11);
                b.Add(new Icon(icon, 13));
                back.Add(b);
            }
            if (warn) Badge("warn", Stop, Color.white);
            if (shut) Badge("lock", Panel, Words);
            var l = Cut(Say(name, D(29), on ? Panel : shut ? Faint : (Color?)null));
            (l.style.unityTextAlign, l.style.marginTop) = (TextAnchor.UpperCenter, D(11));
            c.Add(l);
            row.Add(c);
            if (under == null) return c;
            var p = Cut(Say(under, D(29), on ? Panel : ink ?? (shut ? Faint : Gold)));
            (p.name, p.style.unityTextAlign, p.style.marginTop) = ("card-under", TextAnchor.UpperCenter, D(3));
            c.Add(p);
            return c;
        }

        /// <summary>A imagem até às bordas, em vez de caber inteira.</summary>
        static void Fill(VisualElement pic) => (pic.style.top, pic.style.backgroundSize) = (0, new BackgroundSize(BackgroundSizeType.Cover));

        /// <summary>O que aparece ao passar o rato por um cartão de adicionar.</summary>
        static string Costs(string name, string price) => $"{name}: {char.ToLower(price[0])}{price.Substring(1)}";

        /// <summary>A barra fininha por baixo do desenho de um cartão: o que há, o que vem a caminho e, a vermelho, o que está a acabar.</summary>
        static void CardBar(VisualElement card, float has, float coming, bool low)
        {
            var bar = Place(Ui.Box("row"), 6, right: 6, bottom: 5, height: 5);
            (bar.style.backgroundColor, bar.style.overflow, bar.style.alignItems) = (Panel, Overflow.Hidden, Align.Stretch);
            Round(bar, 2.5f);
            void Part(float share, Color c)
            {
                if (share <= 0) return;
                var b = Ui.Box();
                (b.style.width, b.style.backgroundColor, b.style.flexShrink) = (Length.Percent(Mathf.Clamp01(share) * 100), c, 0);
                bar.Add(b);
            }
            Part(has, low ? Stop : Green);
            Part(Mathf.Min(coming, 1 - has), Blue);
            card.Q("card-back").Add(bar);
        }

        static readonly Color Green = new Color32(0x2A, 0xA1, 0x86, 255), Blue = new Color32(0x4A, 0x97, 0xEE, 255);

        /// <summary>A barra dos painéis da esquerda, com o número grande por cima.</summary>
        VisualElement Amount(VisualElement pic, Func<int> has, Func<int> room)
        {
            var box = Line();
            (box.style.backgroundColor, box.style.height, box.style.marginTop, box.style.paddingLeft, box.style.paddingRight) = (Inset, 66, 8, 8, 12);
            Round(box, 5);
            if (pic != null)
            {
                pic.AddToClassList("piece-pic");
                var hold = Ui.Box();
                (hold.style.width, hold.style.height, hold.style.flexShrink, hold.style.marginRight) = (60, 60, 0, 8);
                (pic.style.position, pic.style.left, pic.style.right, pic.style.top, pic.style.bottom) = (Position.Absolute, 0, 0, 0, 0);
                hold.Add(pic);
                box.Add(hold);
            }
            var right = Ui.Box();
            right.style.flexGrow = 1;
            var line = Line();
            line.style.alignItems = Align.FlexEnd;
            var n = Say("", 23);
            (n.name, n.style.unityFontStyleAndWeight, n.style.marginRight) = ("panel-has", FontStyle.Bold, 6);
            var of = Say("", 16, Faint);
            of.style.marginBottom = 2;
            line.Add(n);
            line.Add(of);
            right.Add(line);
            var bar = Ui.Box();
            (bar.style.height, bar.style.backgroundColor, bar.style.marginTop, bar.style.overflow) = (7, Panel, 5, Overflow.Hidden);
            Round(bar, 3.5f);
            var fill = Ui.Box();
            fill.style.height = 7;
            bar.Add(fill);
            right.Add(bar);
            box.Add(right);
            void See()
            {
                int h = has(), r = room();
                (n.text, of.text) = (h.ToString(), "de " + r);
                fill.style.width = Length.Percent(r <= 0 ? 0 : Mathf.Clamp01(h / (float)r) * 100);
                fill.style.backgroundColor = pic != null && h < Warehouse.LoadSize ? Stop : Green;
            }
            See();
            bulkLive.Add(See);
            bulk.Add(box);
            return box;
        }

        /// <summary>Os botões de baixo de um painel. O vermelho apaga ou tira.</summary>
        void PanelDoing(params (string id, string icon, string text, Color? back, Action click)[] all)
        {
            var row = Line();
            (row.style.marginTop, row.style.marginRight) = (8, -6);
            foreach (var (id, icon, text, back, click) in all)
            {
                var b = Tap(id, click, back ?? Slab, back == Gold ? GoldOver : back ?? SlabOver, 5);
                (b.style.height, b.style.flexGrow, b.style.flexBasis, b.style.flexDirection, b.style.marginRight) = (52, 1, 0, FlexDirection.Column, 6);
                if (back == Gold) b.style.color = Panel;
                b.Add(Mark(icon, 19));
                var l = Say(text, 16);
                (l.style.unityFontStyleAndWeight, l.style.marginTop) = (FontStyle.Bold, 2);
                b.Add(l);
                row.Add(b);
            }
            bulk.Add(row);
        }

        /// <summary>Escolhas numa linha do painel, todas da mesma largura.</summary>
        void PanelChoices(string title, params (string id, string text, bool on, Action click)[] all)
        {
            var head = Say(title, 16, Faint);
            head.style.marginTop = 8;
            bulk.Add(head);
            var row = Line();
            (row.style.marginTop, row.style.marginRight) = (4, -5);
            foreach (var (id, text, on, click) in all)
            {
                var b = Choice(id, on, click, Slab, SlabOver, 32, 4, 5);
                (b.style.flexGrow, b.style.flexBasis, b.style.marginRight) = (all.Length > 4 ? 1 : text.Length, 0, 5);
                b.Add(Say(text, 16));
                row.Add(b);
            }
            bulk.Add(row);
        }

        Label PanelSay(Func<string> what, Color? colour = null, float top = 8)
        {
            var l = Say(what(), 16, colour);
            (l.style.whiteSpace, l.style.marginTop) = (WhiteSpace.Normal, top);
            bulkLive.Add(() => { string now = what(); if (l.text != now) l.text = now; });
            bulk.Add(l);
            return l;
        }
    }
}
