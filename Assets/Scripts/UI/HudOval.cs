using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O menu de uma saída do tapete oval, à direita: o que sai por aqui. É o do desenho aprovado.</summary>
    public sealed partial class Hud
    {
        Oval.Exit ovalExit;
        VisualElement ovalBox;
        string ovalKey;

        /// <summary>Abre o menu de uma saída. Sem saída nenhuma, diz como se faz.</summary>
        internal void ShowExit(Oval o, Oval.Exit e)
        {
            if (shown != o) ShowCard(o);
            if (e == null) { Toast("Ainda não há saídas. Encosta ao oval um tapete que ande para fora.", false); return; }
            ovalExit = e;
            RefreshRing(true);
        }

        /// <summary>Acabado de pôr, falta quem lhe traga o material.</summary>
        internal void OvalPlaced()
        {
            game.build.SetMode(BuildMode.Load);
            Toast("Agora encosta-lhe as áreas de carga. Depois faz as saídas com tapetes.", false);
        }

        string NameOf(Oval o)
        {
            var all = game.grid.entities.FindAll(e => e is Oval);
            return all.Count > 1 ? "Tapete oval " + (all.IndexOf(o) + 1) : "Tapete oval";
        }

        (string kind, string icon, string text) StateOf(Oval o)
        {
            if (o.off) return ("hm", "pause", "Desligado");
            if (o.Exits.Count == 0) return ("no", "warn", "Falta fazer uma saída");
            if (o.Unchosen is Oval.Exit e) return ("no", "warn", $"{o.NameOf(e)} sem material");
            if (o.Lost is RawKind k) return ("no", "warn", $"{k.substance} sem saída");
            if (!o.Tables.Any()) return ("no", "warn", "Falta uma área de carga");
            if (o.Kinds().Count == 0) return ("no", "warn", "Falta uma estante do material");
            if (o.Full is Oval.Exit f) return ("hm", "pause", $"{o.NameOf(f)} cheia");
            return o.Count > 0 ? ("ok", "play", "A trabalhar") : ("hm", "truck", "À espera da empilhadora");
        }

        (string kind, string icon, string text) StateOfLoad(Dock d) =>
            d.Stopped ? ("hm", "pause", "Parada")
            : d.Around is not Oval o ? ("no", "warn", "Falta o tapete oval")
            : !game.warehouse.Reaches(d) ? ("no", "warn", "A empilhadora não passa")
            : o.off ? ("hm", "pause", "O oval está desligado")
            : d.Count > 0 ? ("ok", "play", RawLoad.Title(d.Wanted, d.Count))
            : ("hm", "pause", "Vazia");

        void RefreshOval()
        {
            if (ovalExit != null && (ringKey == null || shown is not Oval on || !on.Exits.Contains(ovalExit))) ovalExit = null;
            string key = ovalExit == null ? null : OvalKey();
            if (key == ovalKey) return;
            ovalKey = key;
            ovalBox?.RemoveFromHierarchy();
            ovalBox = null;
            if (key != null) FillOval((Oval)shown, ovalExit);
        }

        string OvalKey()
        {
            var o = (Oval)shown;
            return string.Join("|", o.Exits.Select(e => $"{e.GetHashCode()}{e.rest}{string.Join(",", e.kinds.OrderBy(k => k.GetHashCode()))}")) + "/" + ovalExit.GetHashCode() + string.Join(",", game.warehouse.shelves.Select(s => s.kind).Distinct());
        }

        static readonly Substance[] ovalOrder = { Substance.Madeira, Substance.Ferro, Substance.Alumínio, Substance.Vidro, Substance.Areia };

        void FillOval(Oval o, Oval.Exit e)
        {
            var box = ovalBox = new VisualElement { name = "oval-exit", pickingMode = PickingMode.Position };
            Place(box, top: 90, right: 22, width: 372);
            (box.style.backgroundColor, box.style.color) = (SortBack, Words);
            (box.style.paddingLeft, box.style.paddingRight, box.style.paddingTop, box.style.paddingBottom) = (17, 17, 14, 17);
            Border(box, 3, Gold);
            Round(box, 12);
            root.Insert(root.IndexOf(factoryUi) + 1, box);

            var top = Line();
            var title = Say(o.NameOf(e), 30);
            (title.name, title.style.unityFontStyleAndWeight, title.style.flexGrow) = ("oval-title", FontStyle.Bold, 1);
            top.Add(title);
            var shut = Tap("oval-close", () => { ovalExit = null; RefreshRing(true); }, Color.clear, SlabOver, 8);
            (shut.style.width, shut.style.height) = (40, 40);
            shut.Add(Mark("x", 22));
            top.Add(shut);
            box.Add(top);

            // As outras saídas, à distância de um clique.
            var exits = o.Exits;
            if (exits.Count > 1)
            {
                var row = Line();
                (row.style.flexWrap, row.style.marginTop) = (Wrap.Wrap, 6);
                for (int i = 0; i < exits.Count; i++)
                {
                    var x = exits[i];
                    var b = Choice("oval-tab-" + (i + 1), x == e, () => { ovalExit = x; RefreshRing(true); }, Slab, SlabOver, 34, 0, 7);
                    (b.style.width, b.style.marginRight, b.style.marginBottom, b.tooltip) = (38, 6, 4, "Saída " + (i + 1));
                    b.Add(Say((i + 1).ToString(), 19));
                    row.Add(b);
                }
                box.Add(row);
            }

            var about = Say("O que sai por aqui", 20, Faint);
            (about.style.marginTop, about.style.marginBottom) = (10, 8);
            box.Add(about);
            void Pick(Action change) { change(); game.hud.RefreshRing(true); }

            var had = game.warehouse.shelves.Select(s => s.kind).Concat(e.kinds).Distinct().ToList();
            var grid = Ui.Box();
            (grid.style.flexDirection, grid.style.flexWrap, grid.style.justifyContent) = (FlexDirection.Row, Wrap.Wrap, Justify.SpaceBetween);
            foreach (var s in ovalOrder)
            {
                var forms = had.FindAll(k => k.substance == s).OrderBy(k => (int)k.form).ToList();
                if (s == Substance.Areia && forms.Count == 0) continue;
                bool on = e.kinds.Any(k => k.substance == s);
                var plain = forms.Count > 0 ? forms[0] : new RawKind(RawForm.Cubo, s);
                var c = Tap("oval-" + s, () => Pick(() =>
                {
                    // Escolhe-se primeiro uma forma só: misturadas, as máquinas da linha não sabiam o que lhes calhava.
                    if (on) foreach (var k in e.kinds.Where(k => k.substance == s).ToArray()) o.Choose(e, k, false);
                    else o.Choose(e, plain, true);
                }), on ? SortLit : Inset, on ? SortLit : SlabOver, 9);
                (c.style.width, c.style.height, c.style.flexDirection, c.style.marginBottom) = (160, 132, FlexDirection.Column, 9);
                Border(c, 3, on ? Gold : Color.clear);
                if (on) c.AddToClassList("on");
                var pic = thumbs.Raw(plain);
                (pic.style.width, pic.style.height, pic.style.flexGrow, pic.style.flexShrink, pic.pickingMode) = (116, 86, 0, 0, PickingMode.Ignore);
                (pic.style.alignSelf, pic.style.marginLeft, pic.style.marginRight) = (Align.Center, 0, 0);
                c.Add(pic);
                c.Add(Say(s == Substance.Areia ? "Areia" : s.ToString(), 20));
                if (forms.Count == 0) { c.style.opacity = 0.75f; c.tooltip = "Ainda não tens uma estante deste material"; }
                if (on) { var ok = Mark("check", 22); (ok.style.position, ok.style.right, ok.style.top, ok.style.color) = (Position.Absolute, 8, 6, Gold); c.Add(ok); }
                grid.Add(c);
            }
            box.Add(grid);

            // De um material que chega em várias formas, quais é que saem.
            foreach (var s in ovalOrder)
            {
                var forms = had.FindAll(k => k.substance == s).OrderBy(k => (int)k.form).ToList();
                if (forms.Count < 2 || !e.kinds.Any(k => k.substance == s)) continue;
                var name = Say(s.ToString(), 17, Faint);
                (name.style.marginTop, name.style.marginBottom) = (2, 4);
                box.Add(name);
                var row = Line();
                row.style.flexWrap = Wrap.Wrap;
                foreach (var k in forms)
                {
                    bool on = e.kinds.Contains(k);
                    var b = Choice($"oval-{s}-{k.form}", on, () => Pick(() => o.Choose(e, k, !on)), Slab, SlabOver, 32, 11, 7);
                    (b.style.marginRight, b.style.marginBottom) = (6, 6);
                    b.Add(Say(k.form.ToString(), 18));
                    row.Add(b);
                }
                box.Add(row);
            }

            var rest = Tap("oval-rest", () => Pick(() => o.ChooseRest(e, !e.rest)), e.rest ? SortLit : Inset, e.rest ? SortLit : SlabOver, 9);
            (rest.style.height, rest.tooltip) = (50, "O que nenhuma outra saída leva");
            Border(rest, 3, e.rest ? Gold : Color.clear);
            if (e.rest) { rest.AddToClassList("on"); var ok = Mark("check", 20, 9); ok.style.color = Gold; rest.Add(ok); }
            rest.Add(Say("Tudo o resto", 20));
            box.Add(rest);
        }

        /// <summary>A linha à volta da placa e do empurrador de uma saída.</summary>
        void TraceExit(Oval.Exit e, Color color)
        {
            if (e.body == null) return;
            void Box(Vector3 low, Vector3 high)
            {
                var all = Corners(low, high);
                for (int i = 0; i < 8; i++) all[i] = e.body.t.TransformPoint(all[i]);
                Around(all, color);
            }
            var half = new Vector3(RealOval.BoardWide, RealOval.BoardHigh, 0.05f) / 2;
            Box(RealOval.Board - half, RealOval.Board + half);
            Box(new Vector3(-0.45f, BeltPath.Top, -1.5f), new Vector3(0.45f, BeltPath.Top + 0.02f, -0.5f));
        }
    }
}
