using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A página Fábrica, numa gaveta à esquerda, com tudo o que está montado, e os avisos por baixo do pedido.</summary>
    public sealed partial class Hud
    {
        VisualElement drawer, band;
        int drawerTab;
        public bool DrawerOpen { get; private set; }
        public int DrawerTab => drawerTab;
        StoredLine chosenLine;
        string drawerKey;
        readonly List<Action> drawerLive = new List<Action>();
        static readonly (string icon, string name)[] drawerTabs = { ("warn", "Problemas"), ("arm", "Máquinas"), ("belt", "Tapetes"), ("shelf", "Armazém"), ("floor", "Espaço") };

        /// <summary>A largura da lista. À direita dela, em baixo, fica a faixa do que está escolhido.</summary>
        const float DrawerWide = 500;

        void BuildDrawer()
        {
            drawer = Dark("drawer");
            Place(drawer, 20, 90, width: DrawerWide);
            band = Dark("band");
            Place(band, 20 + DrawerWide + 12, null, 16, 122);
            (band.style.flexDirection, band.style.alignItems, band.style.minHeight) = (FlexDirection.Row, Align.Center, 74);
            VisualElement Dark(string id)
            {
                var b = Ui.Box();
                b.name = id;
                (b.style.backgroundColor, b.style.color, b.style.paddingLeft, b.style.paddingRight, b.style.paddingTop, b.style.paddingBottom, b.style.display) = (Panel, Words, 14, 14, 10, 12, DisplayStyle.None);
                Border(b, 2, Gold);
                Round(b, 8);
                factoryUi.Add(Ui.Narrow(b));
                return b;
            }
        }

        /// <summary>Abre em Problemas, se houver algum. Outra vez, fecha.</summary>
        public void ToggleFactory()
        {
            if (DrawerOpen) { CloseDrawer(); return; }
            if (opened != Window.None) Open(Window.None);
            TickProblems();
            OpenDrawer(problems.Count > 0 ? 0 : 1);
        }

        void OpenDrawer(int tab)
        {
            if (MenuOpen) ShowMenu(false);
            ShowHelp(false);
            if (game.build.Mode != BuildMode.Select) game.build.SetMode(BuildMode.Select);
            DrawerOpen = true;
            drawerTab = tab;
            drawer.style.display = DisplayStyle.Flex;
            RefreshDrawer(true);
            // Com a lista aberta, os números do que está escolhido ficam na faixa, e os painéis da esquerda saem.
            RefreshRing(true);
            RefreshBulk(true);
            RefreshBar();
        }

        void CloseDrawer()
        {
            if (!DrawerOpen) return;
            DrawerOpen = false;
            drawer.style.display = band.style.display = DisplayStyle.None;
            drawer.Clear();
            band.Clear();
            drawerLive.Clear();
            chosenLine = null;
            RefreshRing(true);
            RefreshBulk(true);
            RefreshBar();
        }

        /// <summary>O que se escolhe na fábrica fica também marcado na gaveta.</summary>
        void FollowInDrawer(int tab)
        {
            if (!DrawerOpen) return;
            chosenLine = null;
            if (drawerTab != 0) drawerTab = tab;
            RefreshDrawer(true);
        }

        // ---------- Linhas de tapetes ----------

        sealed class BeltLine { public string name; public BeltGroup group; public List<Belt> belts; }
        readonly List<BeltLine> beltLines = new List<BeltLine>();
        string linesKey;

        /// <summary>Os grupos com nome e, depois, os tapetes ligados entre si.</summary>
        List<BeltLine> BeltLinesNow()
        {
            string key = game.grid.Version.ToString();
            foreach (var g in game.groups.all) key += "|" + g.name + game.groups.Members(g).Count;
            if (key == linesKey) return beltLines;
            linesKey = key;
            beltLines.Clear();
            var seen = new HashSet<Belt>();
            foreach (var g in game.groups.all)
            {
                var all = game.groups.Members(g);
                // Um grupo todo numa linha guardada não está na fábrica.
                if (all.Count == 0) continue;
                beltLines.Add(new BeltLine { name = g.name, group = g, belts = all });
                seen.UnionWith(all);
            }
            int n = 0;
            foreach (var e in game.grid.entities)
            {
                if (!(e is Belt b) || seen.Contains(b)) continue;
                var all = BeltLanes.Whole(game.build.LineOf(b)).OfType<Belt>().Where(o => !seen.Contains(o)).ToList();
                if (all.Count == 0) all.Add(b);
                seen.UnionWith(all);
                beltLines.Add(new BeltLine { name = "Linha " + ++n, belts = all });
            }
            return beltLines;
        }

        string LineName(List<Belt> belts) => BeltLinesNow().Find(l => l.belts.Contains(belts[0]))?.name ?? "Tapetes";

        // ---------- Problemas ----------

        sealed class Problem { public Entity e; public string name, why; public RawKind? order; public Action go; }
        readonly List<Problem> problems = new List<Problem>();
        /// <summary>Quantos problemas há agora na fábrica.</summary>
        internal int Troubles => problems.Count;

        void FindProblems()
        {
            problems.Clear();
            var w = game.warehouse;
            foreach (var e in game.grid.entities)
            {
                if (e.off || (e is Dock { Stopped: true }) || e is Belt || e is Delivery) continue;
                if (!(e is Machine || e is Turner || e is Inspector || e is Feeder || e is GlassPlant || e is Gear || e is Checker || e is Sorter || e is Oval || e is BufferRack || e is Dock || e is LiftStation || e is Shelf)) continue;
                var state = StateOf(e);
                if (state.kind != "no" && e is Machine { HasArm: true } worn && Balance.WearState(worn.Wear) == 3) state = ("no", "warn", "Braço muito gasto");
                if (state.kind != "no") continue;
                problems.Add(new Problem
                {
                    e = e, name = NameOf(e), why = state.text, go = () => GoTo(e is Machine { DryPump: Pump dry } ? dry : e),
                    order = e is Shelf s ? s.kind : e is Dock { open: false } d && w.Reaches(d) && w.HasShelf(d.Wanted) && w.Stored(d.Wanted) + w.Outside(d.Wanted) == 0 ? d.Wanted : (RawKind?)null
                });
            }
            if (YardWarning() is string yard) problems.Add(new Problem { name = "Armazém", why = yard, go = () => Open(Window.Material) });
        }

        int problemsShown;

        /// <summary>Quantos problemas há, no cartão Mais. A lista está na Fábrica, em Problemas.</summary>
        void TickProblems()
        {
            FindProblems();
            alert.text = problems.Count.ToString();
            alert.style.display = problems.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (strip == Strip.More && !Pressing && problems.Count != problemsShown) RefreshStrip();
            problemsShown = problems.Count;

            if (DrawerOpen)
            {
                RefreshDrawer();
                foreach (var a in drawerLive) a();
            }
        }

        /// <summary>A câmara vai até lá e a coisa fica escolhida.</summary>
        void GoTo(Entity e)
        {
            if (opened != Window.None) Open(Window.None);
            if (game.build.Mode != BuildMode.Select) game.build.SetMode(BuildMode.Select);
            if (!(e is LiftStation)) game.ShowLevel(FactoryGrid.Level(e.cells[0]));
            game.rig.LookAt(FactoryGrid.World(e.cells[0]), 17);
            if (e is Belt b) PickBelt(b); else ShowCard(e);
        }

        // ---------- A lista ----------

        /// <summary>Uma coisa da fábrica: o cartão dela na lista e o que a faixa diz quando está escolhida.</summary>
        sealed class Item
        {
            public string id, name, icon, count;
            /// <summary>Os iguais juntam-se num cartão só. Null: fica sozinho.</summary>
            public string same, all;
            public Func<VisualElement> pic;
            public Func<(string kind, string icon, string text)> state;
            public Action go;
            public bool on;
            public (string say, Func<string> value)[] facts = new (string, Func<string>)[0];
            public Func<(string id, string icon, string text, Action click, string no)> fix;
            /// <summary>O nome escreve-se na própria faixa.</summary>
            public Func<VisualElement> field;
            public Action open;
            public (string id, string icon, string text, Action click)[] more = new (string, string, string, Action)[0];
        }

        string DrawerKey()
        {
            var s = new System.Text.StringBuilder();
            s.Append(drawerTab).Append(shown?.GetHashCode()).Append(shownTruck?.GetHashCode()).Append(shownZone?.id).Append(chosenLine?.GetHashCode()).Append('|');
            if (drawerTab == 0) foreach (var p in problems) s.Append(p.e?.GetHashCode()).Append(p.why);
            s.Append(problems.Count).Append('|').Append(game.grid.Version).Append('|').Append(Belts is List<Belt> l ? l.Count + "" + l[0].cell : "");
            foreach (var g in game.groups.all) s.Append(g.name);
            foreach (var l2 in game.lines.all) s.Append(l2.GetHashCode()).Append(' ');
            foreach (var z in game.zones.all) s.Append(z.id).Append(z.color).Append(' ');
            foreach (var f in game.warehouse.trucks) s.Append(f.GetHashCode()).Append(' ');
            foreach (var d in game.warehouse.docks) s.Append(d.Wanted).Append(' ');
            return s.ToString();
        }

        void RefreshDrawer(bool now = false)
        {
            if (!DrawerOpen) return;
            string key = DrawerKey();
            if (!now && (key == drawerKey || Pressing || Typing && (drawer.Contains(Focused) || band.Contains(Focused)))) return;
            drawerKey = key;
            var at = drawer.Q<ScrollView>()?.scrollOffset ?? default;
            bool same = drawer.userData is int was && was == drawerTab;
            drawer.userData = drawerTab;
            drawer.Clear();
            drawerLive.Clear();
            drawer.style.maxHeight = Mathf.Max(300, factoryUi.layout.height - 90 - 122);

            var head = Line();
            (head.style.justifyContent, head.style.flexShrink, head.style.marginBottom) = (Justify.SpaceBetween, 0, 6);
            head.Add(Big("Fábrica", 24));
            var x = Leave(CloseDrawer);
            x.name = "drawer-close";
            head.Add(x);
            drawer.Add(head);

            var entities = game.grid.entities;
            var w = game.warehouse;
            bool Lines(Entity e) => e is LiftStation or Crossover or Oval;
            bool Stores(Entity e) => e is Shelf or Dock;
            var machines = entities.FindAll(e => e is not (Belt or Delivery) && !Lines(e) && !Stores(e) && ItemOf(e) != null);
            int[] counts = { problems.Count, machines.Count, BeltLinesNow().Count + entities.Count(Lines) + game.lines.all.Count, w.shelves.Count + w.docks.Count + w.trucks.Count, game.zones.all.Count };
            var nav = Line();
            (nav.style.flexShrink, nav.style.marginBottom, nav.style.marginRight) = (0, 9, -6);
            for (int i = 0; i < drawerTabs.Length; i++)
            {
                int ii = i;
                bool on = drawerTab == i;
                var b = Tap("drawer-tab-" + i, () => { Let(); chosenLine = null; drawerTab = ii; RefreshDrawer(true); }, on ? Words : Slab, on ? Words : SlabOver, 6);
                (b.style.flexGrow, b.style.flexBasis, b.style.height, b.style.marginRight, b.style.flexDirection, b.style.color) = (1, 0, 56, 6, FlexDirection.Column, on ? Panel : Words);
                if (on) b.AddToClassList("on");
                var top = Line();
                top.Add(new Icon(drawerTabs[i].icon, 19));
                if (i > 0 || counts[i] > 0)
                {
                    var n = Big(counts[i].ToString(), 16, i == 0 ? Color.white : on ? new Color32(0x9A, 0x6A, 0, 255) : Gold);
                    n.style.marginLeft = 6;
                    if (i == 0) { (n.style.backgroundColor, n.style.paddingLeft, n.style.paddingRight) = (Stop, 7, 7); Round(n, 10); }
                    top.Add(n);
                }
                b.Add(top);
                b.Add(Say(drawerTabs[i].name, 16, on ? Panel : (Color?)null));
                nav.Add(b);
            }
            drawer.Add(nav);

            var items = new List<Item>();
            switch (drawerTab)
            {
                case 0: foreach (var p in problems) items.Add(ProblemItem(p)); break;
                case 1: foreach (var e in machines) items.Add(ItemOf(e)); break;
                case 2:
                    foreach (var l in BeltLinesNow()) items.Add(LineItem(l));
                    foreach (var e in entities) if (Lines(e)) items.Add(ItemOf(e));
                    foreach (var l in game.lines.all) items.Add(StoredItem(l));
                    break;
                case 3:
                    foreach (var s in w.shelves) items.Add(ItemOf(s));
                    foreach (var d in w.docks) items.Add(ItemOf(d));
                    foreach (var f in w.trucks) items.Add(TruckItem(f));
                    break;
                default: foreach (var z in game.zones.all) items.Add(ZoneItem(z)); break;
            }
            var list = Scroll("drawer-list");
            drawer.Add(list);
            if (items.Count == 0)
            {
                var none = Ui.Box();
                (none.style.alignItems, none.style.paddingTop, none.style.paddingBottom, none.style.color) = (Align.Center, 26, 26, drawerTab == 0 ? Gain : Faint);
                none.Add(new Icon(drawerTab == 0 ? "check" : drawerTabs[drawerTab].icon, 40));
                var say = Say(drawerTab switch { 0 => "Tudo a trabalhar", 1 => "Ainda sem máquinas", 2 => "Ainda sem tapetes", 3 => "Ainda sem estantes", _ => "Ainda sem zonas" }, 18);
                say.style.marginTop = 8;
                none.Add(say);
                list.Add(none);
            }
            var grid = Ui.Box("row");
            (grid.style.flexWrap, grid.style.marginRight) = (Wrap.Wrap, -8);
            list.Add(grid);
            VisualElement chosen = null;
            (List<Item> all, int at)? open = null;
            foreach (var g in items.GroupBy(i => i.same ?? i.id))
            {
                var all = g.ToList();
                // As setas começam pelas que têm problema.
                var order = all.OrderBy(i => i.state().kind == "no" ? 0 : 1).ToList();
                int on = order.FindIndex(i => i.on);
                var tile = DrawerTile(all[0].id, order, on >= 0);
                grid.Add(tile);
                if (on >= 0 && open == null) (chosen, open) = (tile, (order, on));
            }
            if (drawerTab == 2)
            {
                // Guardar por zona e tratar de todos os tapetes de uma vez.
                var foot = Line();
                (foot.style.flexShrink, foot.style.marginTop, foot.style.marginRight) = (0, 4, -8);
                VisualElement Wide(string id, string icon, string text, string tip, Action click)
                {
                    var b = PageButton(id, icon, text, click, Slab, true, 40);
                    (b.style.flexGrow, b.style.flexBasis, b.style.marginRight, b.tooltip) = (1, 0, 8, tip);
                    foot.Add(b);
                    return b;
                }
                Wide("store-zone", "box", "Guardar zona", "Escolhes uma zona e sai tudo de uma vez. Voltar a pôr é grátis.", () => { CloseDrawer(); game.build.SetMode(BuildMode.Store); });
                var care = Wide("belts-care", "gear", "Tratar de todos", "Deixa todos os tapetes e elevadores como novos e repara os avariados.", () => { game.CareBelts(); RefreshDrawer(true); });
                void Allow()
                {
                    bool yes = entities.Exists(e => e is Belt b && (b.wear > 0.005f || b.broken > 0) || e is LiftStation l && (l.wear > 0.005f || l.broken > 0));
                    care.SetEnabled(yes);
                    care.style.opacity = yes ? 1 : 0.4f;
                }
                Allow();
                drawerLive.Add(Allow);
                drawer.Add(foot);
            }
            if (chosen != null && !same) list.schedule.Execute(() => { if (chosen.panel != null) list.ScrollTo(chosen); }).StartingIn(60);
            else if (same && at != default) list.schedule.Execute(() => list.scrollOffset = at);
            band.Clear();
            if (open is var (some, i0)) FillBand(some, i0);
        }

        VisualElement DrawerTile(string id, List<Item> all, bool on)
        {
            var i = all[0];
            var b = Tap(id, () => (all.Find(o => o.on) ?? i).go(), on ? Gold : Slab, on ? Gold : SlabOver, 6);
            (b.style.width, b.style.height, b.style.minHeight, b.style.marginRight, b.style.marginBottom, b.style.justifyContent, b.style.paddingLeft, b.style.paddingRight) = (229, StyleKeyword.Auto, 62, 8, 8, Justify.FlexStart, 6, 8);
            (b.style.paddingTop, b.style.paddingBottom) = (3, 3);
            if (on) b.AddToClassList("on");
            var hold = Ui.Box();
            (hold.style.width, hold.style.height, hold.style.flexShrink, hold.style.marginRight, hold.style.alignItems, hold.style.justifyContent) = (56, 48, 0, 8, Align.Center, Justify.Center);
            if (i.pic?.Invoke() is VisualElement pic)
            {
                Bare(pic);
                (pic.style.width, pic.style.height, pic.style.flexGrow) = (56, 48, 0);
                hold.Add(pic);
            }
            else hold.Add(new Icon(i.icon, 28));
            if (all.Count > 1 || i.count != null)
            {
                var n = Place(Say(all.Count > 1 ? "×" + all.Count : i.count, 16), 0, null, null, -3);
                (n.style.backgroundColor, n.style.paddingLeft, n.style.paddingRight) = (Panel, 4, 4);
                Round(n, 4);
                hold.Add(n);
            }
            b.Add(hold);
            var names = Ui.Box();
            (names.style.flexGrow, names.style.flexShrink, names.style.flexBasis) = (1, 1, 0);
            var title = Big(all.Count > 1 ? i.all : i.name, 17, on ? Panel : (Color?)null);
            title.style.whiteSpace = WhiteSpace.Normal;
            names.Add(title);
            var under = Say("", 16);
            (under.style.whiteSpace, under.style.maxHeight, under.style.overflow) = (WhiteSpace.Normal, 38, Overflow.Hidden);
            names.Add(under);
            b.Add(names);
            void Read()
            {
                int bad = all.Count(o => o.state().kind == "no"), run = all.Count(o => o.state().kind == "ok");
                var s = i.state();
                string text = all.Count == 1 ? s.text : run == all.Count ? "Todas a trabalhar" : all.TrueForAll(o => o.state().text == s.text) ? s.text : bad > 0 ? bad + " com problema" : run > 0 ? run + " a trabalhar" : "Paradas";
                if (under.text != text) under.text = text;
                under.style.color = on ? Panel : bad > 0 ? Wrong : s.kind == "hm" && all.Count == 1 ? Gold : Faint;
                Border(b, 2, on ? Gold : bad > 0 ? Stop : Color.clear);
                b.tooltip = (all.Count > 1 ? i.all : i.name) + (text != "" ? ": " + text : "");
            }
            Read();
            drawerLive.Add(Read);
            return b;
        }

        // ---------- A faixa ----------

        void FillBand(List<Item> all, int at)
        {
            var i = all[at];
            if (all.Count > 1)
            {
                void To(int n) => all[n].go();
                band.Add(Arrow("band-before", true, at > 0, () => To(at - 1), 38, 46, 17, Slab, SlabOver));
                var n = Big($"{at + 1} de {all.Count}", 17);
                (n.style.marginLeft, n.style.marginRight) = (10, 10);
                band.Add(n);
                var next = Arrow("band-next", false, at < all.Count - 1, () => To(at + 1), 38, 46, 17, Slab, SlabOver);
                next.style.marginRight = 14;
                band.Add(next);
            }
            var names = Ui.Box();
            (names.style.flexGrow, names.style.flexShrink, names.style.flexBasis, names.style.marginRight) = (1, 1, 0, 14);
            if (i.field != null)
            {
                var f = i.field();
                (f.style.maxWidth, f.style.marginLeft, f.style.marginTop, f.style.marginBottom) = (300, 0, 0, 3);
                names.Add(f);
            }
            else { var name = Cut(Big(i.name, 20)); name.name = "band-name"; names.Add(name); }
            var line = Line();
            var mark = LiveBox(drawerLive, () => i.state().icon, () => new Icon(i.state().icon, 14));
            mark.style.marginRight = 6;
            line.Add(mark);
            var say = Say("", 16);
            say.name = "band-state";
            line.Add(say);
            names.Add(line);
            band.Add(names);
            void See()
            {
                var s = i.state();
                if (say.text != s.text) say.text = s.text;
                line.style.color = s.kind == "ok" ? Fine : s.kind == "no" ? Wrong : Gold;
                line.style.display = s.text == "" ? DisplayStyle.None : DisplayStyle.Flex;
            }
            See();
            drawerLive.Add(See);
            foreach (var (what, value) in i.facts)
            {
                var c = Ui.Box();
                (c.style.marginRight, c.style.flexShrink) = (18, 0);
                c.Add(Say(what, 16, Faint));
                var v = Big("", 18);
                void Read() { string now = value(); if (v.text != now) v.text = now; }
                Read();
                drawerLive.Add(Read);
                c.Add(v);
                band.Add(c);
            }
            void Button(string id, string icon, string text, Action click, Color back, string no = null)
            {
                var b = PageButton(id, icon, text, click, back, true, 46);
                (b.style.marginLeft, b.style.flexShrink, b.tooltip) = (6, 0, no);
                b.SetEnabled(no == null);
                b.style.opacity = no == null ? 1 : 0.4f;
                band.Add(b);
            }
            if (i.fix != null)
            {
                var box = LiveBox(drawerLive, () => { var f = i.fix(); return f.id + f.text + f.no; }, () =>
                {
                    var (id, icon, text, click, no) = i.fix();
                    if (id == null) return Ui.Box();
                    var b = PageButton(id, icon, text, click, Gold, true, 46);
                    (b.style.marginLeft, b.tooltip) = (6, no);
                    b.SetEnabled(no == null);
                    b.style.opacity = no == null ? 1 : 0.4f;
                    return b;
                });
                box.style.flexShrink = 0;
                band.Add(box);
            }
            foreach (var (id, icon, text, click) in i.more) Button(id, icon, text, click, id.StartsWith("line-put") ? Gold : id.StartsWith("line-sell") ? Stop : Slab);
            if (i.open != null) Button("band-open", "info", "Abrir", i.open, Slab);
        }

        /// <summary>O nome, para escrever por cima.</summary>
        static TextField NameField(string id, string now, int max, Action<string> done)
        {
            var f = new TextField { maxLength = max, value = now };
            f.name = id;
            f.AddToClassList("sheet-name");
            string was = now;
            void Done() { if (f.value != was) { was = f.value; done(was); } }
            f.RegisterCallback<FocusOutEvent>(_ => Done());
            f.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) Done(); }, TrickleDown.TrickleDown);
            return f;
        }

        string LightOf(params Entity[] all)
        {
            double sum = 0;
            foreach (var e in all) sum += Accounts.Of(e, true).light;
            return Ui.Euro(Mathf.RoundToInt((float)sum));
        }

        // ---------- Cada coisa ----------

        Item ProblemItem(Problem p)
        {
            var i = p.e != null ? ItemOf(p.e) : new Item { name = p.name, icon = "truck", go = p.go };
            (i.id, i.state, i.on) = ("problem-" + problems.IndexOf(p), () => ("no", "warn", p.why), p.e != null && p.e == shown);
            if (i.same != null) i.same += p.why;
            return i;
        }

        Item ItemOf(Entity e)
        {
            string Whole(int n) => n.ToString("N0", Pt);
            int At<T>() where T : Entity => game.grid.entities.OfType<T>().ToList().IndexOf((T)e);
            var light = ("Luz por dia", (Func<string>)(() => LightOf(e)));
            var i = new Item { name = NameOf(e), state = () => StateOf(e), go = () => GoTo(e), on = shown == e, fix = () => FixOf(e) };
            i.open = () => { if (e is Machine mine) { OpenMachine(mine, Window.Machine); return; } CloseDrawer(); ShowCard(e); };
            switch (e)
            {
                case Machine m:
                    (i.id, i.pic, i.same, i.all) = ("placed-machine-" + At<Machine>(), () => thumbs.Machine(m.bp), "machine" + (m.bp.IsBooth ? "booth" : m.bp.id), m.bp.name);
                    var pace = ("Por minuto", (Func<string>)(() => PaceOf(m).ToString()));
                    var made = ("Feitas", (Func<string>)(() => Whole(m.Made)));
                    i.facts = m.HasArm ? new (string, Func<string>)[] { pace, made, ("Braço", () => Balance.WearNames[Balance.WearState(m.Wear)]) } : new (string, Func<string>)[] { pace, made, light };
                    break;
                case Pump p:
                    (i.id, i.pic) = ("placed-pump-" + At<Pump>(), () => thumbs.Pump());
                    i.facts = new (string, Func<string>)[] { ("Cor", () => Paints.Name(p.Ink)), ("Tubo", () => (game.tubes.At(p.cell) is Tube t ? game.tubes.Net(t).Count : 0) + " células"), light };
                    break;
                case Vat v:
                    (i.id, i.pic) = ("placed-vat-" + At<Vat>(), () => thumbs.Vat(v.kind));
                    i.facts = new (string, Func<string>)[] { ("Cor", () => (v.Ink >= 0 ? v.Ink : v.Recipe) is int ink && ink >= 0 ? InkName(ink) : "Nenhuma"), ("Dá tinta a", () => v.Feeds.ToString()), light };
                    break;
                case Turner t:
                    (i.id, i.pic, i.same, i.all) = ("placed-turner-" + At<Turner>(), () => thumbs.Turner(t.Turns), "turner" + t.Turns, "Mesa de rodar");
                    i.facts = new (string, Func<string>)[] { ("Roda", () => Turner.Names[t.Turns]), ("Rodadas", () => Whole(t.Made)), light };
                    break;
                case Feeder f:
                    (i.id, i.pic, i.same, i.all) = ("placed-feeder-" + At<Feeder>(), () => thumbs.Feeder(), "feeder", "Fontes de material");
                    i.facts = new (string, Func<string>)[] { ("Largou", () => Whole(f.Sent)), ("Por minuto", () => f.PerMinute.ToString()) };
                    break;
                case SenseBox x:
                    (i.id, i.pic, i.same, i.all) = ("placed-sense-" + At<SenseBox>(), () => thumbs.Sense(x.sense.kind), "sense" + x.sense.kind, Sense.Names[(int)x.sense.kind]);
                    i.facts = new (string, Func<string>)[] { ("Usado por", () => UsersOf(x.sense).Count.ToString()) };
                    break;
                case Inspector v:
                    (i.id, i.pic) = ("placed-inspector-" + At<Inspector>(), () => thumbs.Inspector());
                    i.facts = new (string, Func<string>)[] { light };
                    break;
                case Checker k:
                    (i.id, i.pic) = ("placed-checker-" + At<Checker>(), () => thumbs.Checker());
                    i.facts = new (string, Func<string>)[] { ("Vendidas", () => Whole(k.log.Count(true, 0))), ("No armazém", () => Whole(k.log.Count(true, 1))), ("No lixo", () => Whole(k.log.Count(true, 2))) };
                    break;
                case Sorter k:
                    (i.id, i.pic) = ("placed-sorter-" + At<Sorter>(), () => thumbs.Sorter());
                    i.facts = new (string, Func<string>)[] { ("Esquerda", () => Whole(k.By[Sorter.Left])), ("Em frente", () => Whole(k.By[Sorter.Front])), ("Direita", () => Whole(k.By[Sorter.Right])) };
                    break;
                case Gear g:
                    (i.id, i.pic, i.same, i.all) = ("placed-gear-" + At<Gear>(), () => thumbs.Gear(g.kind), "gear" + g.kind, Gear.Names[(int)g.kind]);
                    i.facts = g is Skip skip ? new (string, Func<string>)[] { ("Lá dentro", () => $"{skip.Count} de {Skip.Room}"), ("Já rendeu", () => Ui.Euro(skip.Earned)) }
                        : g is OffcutRack rack ? new (string, Func<string>)[] { ("Guardadas", () => $"{rack.Count} de {OffcutRack.Room}"), ("Material", () => rack.Of?.ToString() ?? "Nenhum") } : g is Packing pack ? new (string, Func<string>)[] { ("Caixas", () => Whole(pack.Boxes)), ("Na palete", () => $"{pack.Stacked} de {pack.Per}"), ("Já rendeu", () => Ui.Euro(pack.Earned)), light } : new (string, Func<string>)[0];
                    break;
                case GlassPlant g:
                    (i.id, i.pic) = ("placed-plant-" + At<GlassPlant>(), () => thumbs.Plant(g.kind));
                    i.facts = g.Dries ? new (string, Func<string>)[] { ("Secas", () => Whole(g.Made)), ("No túnel", () => "4 s"), light } : g.Cools ? new (string, Func<string>)[] { ("Arrefecidas", () => Whole(g.Made)), ("No túnel", () => "4 s"), light } : new (string, Func<string>)[] { ("Areia na caixa", () => g.Ready ? "Cheia" : $"{g.Ground:0.0} de {GlassPlant.Box}"), ("Moídas", () => Whole(g.Made)), light };
                    break;
                case Bin b:
                    (i.id, i.pic, i.same, i.all) = ("placed-bin-" + At<Bin>(), () => thumbs.Bin(), "bin", "Lixos");
                    i.facts = new (string, Func<string>)[] { ("Peças fora", () => Whole(b.Gone)), light };
                    break;
                case BufferRack r:
                    (i.id, i.pic) = ("placed-rack-" + At<BufferRack>(), () => thumbs.Buffer());
                    i.facts = new (string, Func<string>)[] { ("Guardadas", () => r.Kept.ToString()), ("Cabem", () => r.Room.ToString()), light };
                    break;
                case Crossover x:
                    (i.id, i.pic, i.name, i.same, i.all) = ("placed-cross-" + At<Crossover>(), () => thumbs.Cross(x.kind), Crossover.Names[(int)x.kind], "cross" + x.kind, Crossover.Names[(int)x.kind]);
                    i.facts = new (string, Func<string>)[] { ("Passaram", () => Whole(x.Made)), light };
                    break;
                case Oval o:
                    (i.id, i.pic) = ("placed-oval-" + At<Oval>(), () => thumbs.Oval());
                    i.facts = new (string, Func<string>)[] { ("Às voltas", () => $"{o.Count} de {o.Capacity}"), ("Saídas", () => o.Exits.Count.ToString()), ("Já saíram", () => Whole(o.Exits.Sum(a => a.Sent))) };
                    break;
                case LiftStation l:
                    (i.id, i.pic, i.name) = ("placed-lift-" + At<LiftStation>(), () => thumbs.Elevator(l.kind), Lift.Names[(int)l.kind]);
                    i.facts = new (string, Func<string>)[] { ("Níveis", () => l.Levels.ToString()), ("Leva agora", () => l.Carrying.ToString()), ("Por minuto", () => Mathf.RoundToInt(l.Rate).ToString()) };
                    break;
                case Shelf s:
                    (i.id, i.name, i.pic) = ("placed-shelf-" + game.warehouse.shelves.IndexOf(s), s.endless ? s.kind.substance + ", sem fim" : "Estante de " + RawLoad.Name(s.kind).ToLower(), () => thumbs.Rack(s.kind));
                    i.facts = s.endless ? new (string, Func<string>)[] { ("Tem", (Func<string>)(() => "Sem fim")) } : new (string, Func<string>)[] { ("Na estante", () => $"{s.Count} de {Shelf.Capacity}"), ("Mínimo", () => game.Restock ? s.least.ToString() : "–"), ("A caminho", () => game.warehouse.Outside(s.kind).ToString()) };
                    break;
                case Dock d:
                    (i.id, i.pic) = ("placed-dock-" + game.warehouse.docks.IndexOf(d), () => d.open ? thumbs.Load() : thumbs.Dock());
                    i.facts = new (string, Func<string>)[] { ("Na mesa", () => $"{d.Count} de {Warehouse.LoadSize}"), ("Nas estantes", () => d.open && d.Count == 0 ? "–" : game.warehouse.Unlimited(d.Wanted) ? "Sem fim" : game.warehouse.Stored(d.Wanted).ToString()), ("Já mandou", () => Whole(d.Sent)) };
                    break;
                default: return null;
            }
            return i;
        }

        Item LineItem(BeltLine l)
        {
            var i = new Item
            {
                id = "belt-line-" + beltLines.IndexOf(l), name = l.name, count = l.belts.Count.ToString(), pic = () => thumbs.Belt(l.belts[0].kind), state = () => l.belts.Exists(b => b.removed) ? ("hm", "pause", "") : StateOf(l.belts),
                on = Belts is List<Belt> now && now.Exists(l.belts.Contains), go = () => GoTo(l.belts[l.belts.Count / 2]), fix = () => l.belts.Exists(b => b.removed) ? default : FixOf(l.belts), open = CloseDrawer
            };
            i.facts = new (string, Func<string>)[] { ("Células", () => l.belts.Count.ToString()), ("Células por segundo", () => Range(l.belts, b => b.Speed, v => v.ToString("0.0", Pt))), ("Luz por dia", (Func<string>)(() => LightOf(l.belts.ToArray()))) };
            // Dar nome a uma linha faz dela um grupo.
            i.field = () => NameField("belt-line-name", l.name, Groups.NameLength, t =>
            {
                if (l.group != null) game.RenameGroup(l.group, t);
                else if (t.Trim() != "") game.build.SelectGroup(game.GroupBelts(l.belts, t));
                RefreshDrawer(true);
            });
            return i;
        }

        /// <summary>Uma linha guardada. Não está na fábrica: põe-se, vende-se e muda-se-lhe o nome na faixa.</summary>
        Item StoredItem(StoredLine l)
        {
            int n = game.lines.all.IndexOf(l);
            return new Item
            {
                id = "line-" + n, name = l.name, pic = () => Plan(l), state = () => ("hm", "box", "Guardada: " + l.Contents), on = chosenLine == l,
                go = () => { var was = chosenLine; if (game.build.Mode != BuildMode.Select) game.build.SetMode(BuildMode.Select); Let(); chosenLine = was == l ? null : l; RefreshDrawer(true); },
                facts = new (string, Func<string>)[] { ("Tamanho", () => $"{l.size.x} × {l.size.y}"), ("Valor", (Func<string>)(() => Ui.Euro(l.Value))) },
                field = () => NameField("line-name", l.name, 28, t => { game.RenameLine(l, t); RefreshDrawer(true); }),
                more = new (string, string, string, Action)[] { ("line-sell-" + n, "trash", "Vender", (Action)(() => { game.SellLine(l); chosenLine = null; RefreshDrawer(true); })), ("line-put-" + n, "move", "Pôr na fábrica", () => { CloseDrawer(); game.build.StartLine(l); }) }
            };
        }

        Item TruckItem(Forklift f) => new Item
        {
            id = "placed-truck-" + game.warehouse.trucks.IndexOf(f), name = game.warehouse.NameOf(f), pic = () => thumbs.Truck(f.type), state = () => StateOf(f), on = shownTruck == f,
            go = () =>
            {
                game.ShowLevel(0);
                game.rig.LookAt(f.Position, 17);
                ShowTruck(f);
            },
            open = () => { CloseDrawer(); ShowTruck(f); },
            facts = new (string, Func<string>)[] { ("Trajeto", () => f.track.Any ? "Desenhado" : "Livre"), ("Leva", () => f.Load is RawLoad l ? l.count.ToString() : "0"), ("Por dia", (Func<string>)(() => Ui.Euro(Mathf.RoundToInt((float)Balance.ForkliftUpkeep)))) }
        };

        Item ZoneItem(ZoneData z)
        {
            int n = game.zones.all.IndexOf(z);
            return new Item
            {
                id = "zone-see-" + n, name = z.name, state = () => ZoneOff(z) ? ("hm", "pause", "Desligada") : ("ok", "play", $"{z.size.x} × {z.size.y} células"), on = shownZone == z,
                pic = () =>
                {
                    var colour = Ui.Box();
                    colour.style.backgroundColor = Pal.Get(Zones.Colors[z.color].pal);
                    var hold = Ui.Box();
                    (hold.style.alignItems, hold.style.justifyContent) = (Align.Center, Justify.Center);
                    (colour.style.width, colour.style.height) = (36, 36);
                    Round(colour, 6);
                    hold.Add(colour);
                    return hold;
                },
                go = () =>
                {
                    game.ShowLevel(z.level);
                    game.rig.LookAt(new Vector3(z.Rect.center.x - 0.5f, z.level * Lift.LevelHeight, z.Rect.center.y - 0.5f), Mathf.Max(17, Mathf.Max(z.size.x, z.size.y) * 2));
                    ShowZone(z);
                },
                open = () => { CloseDrawer(); ShowZone(z); },
                facts = new (string, Func<string>)[] { ("Peças hoje", () => z.today.made.ToString("N0", Pt)), ("Ontem", () => game.accounts.Today.day > 1 ? z.last.made.ToString("N0", Pt) : "–"), ("Máquinas", () => game.grid.entities.FindAll(e => e is Machine && z.Has(e.cells[0])).Count.ToString()), ("Luz por dia", (Func<string>)(() => Ui.Euro(game.accounts.PowerOf(z.level, z.Rect)))) },
                field = () => NameField("zone-rename-" + n, z.name, Zones.NameLength, t => { game.RenameZone(z, t); game.zones.Show(z); RefreshDrawer(true); })
            };
        }
    }
}
