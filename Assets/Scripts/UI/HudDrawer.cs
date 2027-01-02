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
        VisualElement drawer, alerts;
        int drawerTab;
        public bool DrawerOpen { get; private set; }
        public int DrawerTab => drawerTab;
        StoredLine chosenLine;
        string drawerKey;
        readonly List<Action> drawerLive = new List<Action>();
        static readonly (string icon, string name)[] drawerTabs = { ("warn", "Problemas"), ("arm", "Máquinas"), ("belt", "Tapetes"), ("shelf", "Armazém"), ("floor", "Espaço") };

        void BuildDrawer()
        {
            drawer = Ui.Box("panel", "dk", "drawer");
            drawer.name = "drawer";
            drawer.style.display = DisplayStyle.None;
            factoryUi.Add(drawer);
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
            RefreshBar();
        }

        void CloseDrawer()
        {
            if (!DrawerOpen) return;
            DrawerOpen = false;
            drawer.style.display = DisplayStyle.None;
            drawer.Clear();
            drawerLive.Clear();
            chosenLine = null;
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

        void FindProblems()
        {
            problems.Clear();
            var w = game.warehouse;
            foreach (var e in game.grid.entities)
            {
                if (e.off || (e is Dock { Stopped: true }) || e is Belt || e is Delivery) continue;
                if (!(e is Machine || e is Turner || e is Inspector || e is GlassPlant || e is Checker || e is Sorter || e is Oval || e is BufferRack || e is Dock || e is LiftStation || e is Shelf)) continue;
                var state = StateOf(e);
                if (state.kind != "no") continue;
                problems.Add(new Problem
                {
                    e = e, name = NameOf(e), why = state.text, go = () => GoTo(e is Machine { DryPump: Pump dry } ? dry : e),
                    order = e is Shelf s ? s.kind : e is Dock { open: false } d && w.Reaches(d) && w.HasShelf(d.Wanted) && w.Stored(d.Wanted) + w.Outside(d.Wanted) == 0 ? d.Wanted : (RawKind?)null
                });
            }
            if (YardWarning() is string yard) problems.Add(new Problem { name = "Armazém", why = yard, go = () => Open(Window.Material) });
        }

        string alertsKey;
        int problemsShown;

        /// <summary>Os avisos à direita: um por problema, e as encomendas que os resolvem.</summary>
        void TickProblems()
        {
            FindProblems();
            alert.text = problems.Count.ToString();
            alert.style.display = problems.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (strip == Strip.More && !Pressing && problems.Count != problemsShown) RefreshStrip();
            problemsShown = problems.Count;

            var w = game.warehouse;
            var show = new List<(string kind, string icon, string name, string text, Action go, RawKind? order)>();
            if (game.InDebt) show.Add(("no", "coin", "Dívida", "Vê como a pagar", () => Open(Window.Accounts), null));
            var kinds = new HashSet<RawKind>();
            foreach (var p in problems)
            {
                // Uma entrada e uma estante sem o mesmo material resolvem-se com a mesma encomenda.
                if (p.order is RawKind k && !kinds.Add(k)) continue;
                show.Add(("no", p.order != null ? "box" : "warn", p.order is RawKind o ? Capital(RawLoad.Name(o)) : p.name, p.why, p.go, p.order));
            }
            foreach (var d in w.docks)
                if (w.Outside(d.Wanted) > 0 && w.Stored(d.Wanted) < Warehouse.LoadSize && kinds.Add(d.Wanted))
                {
                    var k = d.Wanted;
                    show.Add(("ok", "truck", Capital(RawLoad.Name(k)), w.Outside(k) + " a caminho", () => { Pick(k); Open(Window.Material); }, null));
                }
            // No máximo quatro: o resto está na Fábrica, em Problemas.
            const int fit = 4;
            int more = Mathf.Max(0, show.Count - fit);
            if (more > 0) show.RemoveRange(fit, more);
            string key = more + string.Join("|", show.ConvertAll(a => a.kind + a.name + a.text + (a.order is RawKind k ? game.RefuseRaw(k, EntryOrder) : "")));
            if (key != alertsKey && !Pressing)
            {
                alertsKey = key;
                alerts.Clear();
                for (int i = 0; i < show.Count; i++)
                {
                    var a = show[i];
                    var b = Ui.Button("", a.go, "warn-card", a.kind);
                    b.name = "alert-" + i;
                    b.tooltip = a.name + ": " + a.text;
                    b.Add(new Icon(a.icon, 30));
                    var t = Ui.Box("warn-text");
                    t.Add(Ui.Text(a.name, "warn-name"));
                    // Um texto comprido faz crescer o aviso, em vez de ficar cortado.
                    var why = Ui.Text(a.text, "warn-why");
                    why.style.maxHeight = StyleKeyword.None;
                    t.Add(why);
                    b.style.flexShrink = t.style.flexShrink = why.style.flexShrink = 0;
                    b.Add(t);
                    if (a.order is RawKind k)
                    {
                        var buy = Inner(Ui.Button("", () => { if (game.OrderRaw(k, EntryOrder)) TickProblems(); }, "warn-buy", "primary"));
                        buy.name = "alert-order-" + i;
                        var top = Ui.Box("row");
                        top.Add(new Icon("truck", 20));
                        top.Add(Ui.Text(EntryOrder.ToString(), "warn-many"));
                        buy.Add(top);
                        buy.Add(Ui.Text(Ui.Euro(Balance.RawTotal(k, EntryOrder)), "warn-price"));
                        string no = game.RefuseRaw(k, EntryOrder);
                        buy.SetEnabled(no == null);
                        buy.tooltip = no ?? "Encomendar " + EntryOrder;
                        b.Add(buy);
                    }
                    alerts.Add(b);
                }
                if (more > 0)
                {
                    var b = Ui.Button($"Mais {more}", () => OpenDrawer(0), "warn-card", "no");
                    b.name = "alert-more";
                    b.style.minHeight = b.style.height = 38;
                    b.style.justifyContent = Justify.Center;
                    alerts.Add(b);
                }
            }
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

        // ---------- A gaveta ----------

        sealed class Item
        {
            public string id, name, count;
            public VisualElement pic;
            public string icon;
            public Func<(string kind, string icon, string text)> state;
            public Func<float> fill;
            public Action click;
            public bool on, why;
            public Action<VisualElement> sheet;
        }

        string DrawerKey()
        {
            var s = new System.Text.StringBuilder();
            s.Append(drawerTab).Append(game.Restock).Append(shown?.GetHashCode()).Append(shownTruck?.GetHashCode()).Append(shownZone?.id).Append(chosenLine?.GetHashCode()).Append('|');
            if (drawerTab == 0) foreach (var p in problems) s.Append(p.e?.GetHashCode()).Append(p.why);
            s.Append(problems.Count).Append('|').Append(game.grid.Version).Append('|').Append(Belts is List<Belt> l ? l.Count + "" + l[0].cell : "");
            foreach (var g in game.groups.all) s.Append(g.name);
            foreach (var l2 in game.lines.all) s.Append(l2.GetHashCode()).Append(' ');
            foreach (var z in game.zones.all) s.Append(z.id).Append(z.color).Append(' ');
            foreach (var f in game.warehouse.trucks) s.Append(f.GetHashCode()).Append(' ');
            foreach (var d in game.warehouse.docks) s.Append(d.Wanted).Append(' ');
            if (shown is Shelf sh) s.Append(sh.least);
            return s.ToString();
        }

        void RefreshDrawer(bool now = false)
        {
            if (!DrawerOpen) return;
            string key = DrawerKey();
            if (!now && (key == drawerKey || Pressing || (Typing && drawer.Contains(Focused)))) return;
            drawerKey = key;
            var at = drawer.Q<ScrollView>()?.scrollOffset ?? default;
            bool same = drawer.userData is int was && was == drawerTab;
            drawer.userData = drawerTab;
            drawer.Clear();
            drawerLive.Clear();
            var w = game.warehouse;
            var machines = game.grid.entities.OfType<Machine>().ToList();
            var lifts = game.grid.entities.OfType<LiftStation>().ToList();
            var pumps = game.grid.entities.OfType<Pump>().ToList();
            var bins = game.grid.entities.OfType<Bin>().ToList();
            var turners = game.grid.entities.OfType<Turner>().ToList();
            var looks = game.grid.entities.OfType<Inspector>().ToList();
            var checkers = game.grid.entities.OfType<Checker>().ToList();
            var racks = game.grid.entities.OfType<BufferRack>().ToList();
            var sorters = game.grid.entities.OfType<Sorter>().ToList();
            var plants = game.grid.entities.OfType<GlassPlant>().ToList();
            var vats = game.grid.entities.OfType<Vat>().ToList();
            var lines = BeltLinesNow();
            var crosses = game.grid.entities.OfType<Crossover>().ToList();
            var ovals = game.grid.entities.OfType<Oval>().ToList();
            int[] counts = { problems.Count, machines.Count + pumps.Count + bins.Count + turners.Count + looks.Count + plants.Count + vats.Count + checkers.Count + racks.Count + sorters.Count, lines.Count + lifts.Count + crosses.Count + ovals.Count + game.lines.all.Count, w.shelves.Count + w.docks.Count + w.trucks.Count, game.zones.all.Count };
            var nav = Ui.Box("row", "drawer-nav");
            for (int i = 0; i < drawerTabs.Length; i++)
            {
                int ii = i;
                var b = Ui.Button("", () => { Let(); chosenLine = null; drawerTab = ii; RefreshDrawer(true); }, "drawer-tab");
                b.name = "drawer-tab-" + i;
                b.tooltip = drawerTabs[i].name;
                b.EnableInClassList("on", drawerTab == i);
                b.Add(new Icon(drawerTabs[i].icon, 26));
                if (i > 0 || counts[i] > 0) b.Add(Ui.Text(counts[i].ToString(), i == 0 ? "drawer-bad" : "drawer-count"));
                nav.Add(b);
            }
            drawer.Add(nav);
            var list = Scroll("drawer-list");
            drawer.Add(list);

            var items = new List<Item>();
            switch (drawerTab)
            {
                case 0: foreach (var p in problems) items.Add(ProblemItem(p)); break;
                case 1: foreach (var m in machines) items.Add(MachineItem(m)); foreach (var r in racks) items.Add(RackItem(r)); foreach (var p in pumps) items.Add(PumpItem(p)); foreach (var v in vats) items.Add(VatItem(v)); foreach (var b in bins) items.Add(BinItem(b)); foreach (var t in turners) items.Add(TurnerItem(t)); foreach (var v in looks) items.Add(InspectorItem(v)); foreach (var k in checkers) items.Add(CheckerItem(k)); foreach (var k in sorters) items.Add(SorterItem(k)); foreach (var g in plants) items.Add(PlantItem(g)); break;
                case 2:
                    foreach (var l in lines) items.Add(LineItem(l));
                    foreach (var l in lifts) items.Add(LiftItem(l));
                    foreach (var x in crosses) items.Add(CrossItem(x));
                    foreach (var o in ovals) items.Add(OvalItem(o));
                    foreach (var l in game.lines.all) items.Add(StoredItem(l));
                    break;
                case 3:
                    foreach (var s in w.shelves) items.Add(ShelfItem(s));
                    foreach (var d in w.docks) items.Add(DockItem(d));
                    foreach (var f in w.trucks) items.Add(TruckItem(f));
                    break;
                default: foreach (var z in game.zones.all) items.Add(ZoneItem(z)); break;
            }
            if (items.Count == 0)
            {
                var none = Ui.Box("drawer-none");
                none.Add(new Icon(drawerTab == 0 ? "check" : drawerTabs[drawerTab].icon, 40));
                none.Add(Ui.Text(drawerTab switch { 0 => "Tudo a trabalhar", 1 => "Ainda sem máquinas", 2 => "Ainda sem tapetes", 3 => "Ainda sem estantes", _ => "Ainda sem zonas" }));
                list.Add(none);
            }
            for (int i = 0; i < items.Count; i += 2)
            {
                var row = Ui.Box("row", "drawer-row");
                Item open = null;
                for (int j = i; j < i + 2; j++)
                {
                    if (j >= items.Count) { row.Add(Ui.Box("drawer-tile", "blank")); continue; }
                    row.Add(DrawerTile(items[j]));
                    if (items[j].on && items[j].sheet != null) open = items[j];
                }
                list.Add(row);
                if (open == null) continue;
                var sheet = Ui.Box("sheet");
                open.sheet(sheet);
                list.Add(sheet);
                if (!same || now) list.schedule.Execute(() => { if (sheet.panel != null) list.ScrollTo(sheet); }).StartingIn(60);
            }
            if (drawerTab == 2)
            {
                // Estão aqui por não terem lugar na folha: guardar por zona e tratar de todos os tapetes de uma vez.
                var foot = Ui.Box("row", "drawer-foot");
                var pick = Ui.IconButton("box", "Guardar zona", () => game.build.SetMode(BuildMode.Store), 16, "small", "grow");
                pick.name = "store-zone";
                pick.tooltip = "Escolhes uma zona e sai tudo de uma vez. Voltar a pôr é grátis.";
                foot.Add(pick);
                var care = Ui.IconButton("gear", "Tratar de todos", () => { game.CareBelts(); RefreshDrawer(true); }, 16, "small", "grow");
                care.name = "belts-care";
                care.tooltip = "Deixa todos os tapetes e elevadores como novos e repara os avariados.";
                void Allow() => care.SetEnabled(game.grid.entities.Exists(e => e is Belt b && (b.wear > 0.005f || b.broken > 0) || e is LiftStation l && (l.wear > 0.005f || l.broken > 0)));
                Allow();
                drawerLive.Add(Allow);
                foot.Add(care);
                list.Add(foot);
            }
            if (same && at != default) list.schedule.Execute(() => list.scrollOffset = at);
        }

        VisualElement DrawerTile(Item i)
        {
            var b = Ui.Button("", i.click, "drawer-tile");
            b.name = i.id;
            b.EnableInClassList("on", i.on);
            if (i.pic != null) { i.pic.AddToClassList("piece-pic"); b.Add(i.pic); }
            else { b.AddToClassList("drawn"); b.Add(new Icon(i.icon, 34)); }
            var name = Ui.Text(i.name, "piece-name");
            b.Add(name);
            if (i.count != null) b.Add(Ui.Text(i.count, "piece-tag"));
            var dot = Ui.Box("dot");
            b.Add(dot);
            VisualElement fill = null;
            if (i.fill != null)
            {
                var bar = Ui.Box("piece-bar");
                bar.Add(fill = Ui.Box("piece-fill"));
                b.Add(bar);
            }
            void Read()
            {
                var s = i.state();
                foreach (var k in new[] { "ok", "hm", "no" }) dot.EnableInClassList(k, s.kind == k);
                b.EnableInClassList("bad", s.kind == "no");
                b.tooltip = i.name + (s.text != "" ? ": " + s.text : "");
                if (i.why) name.text = s.text;
                if (fill != null) fill.style.width = Length.Percent(100 * i.fill());
            }
            Read();
            drawerLive.Add(Read);
            return b;
        }

        // ---------- O que a ficha mostra ----------

        void Cells(VisualElement to, params (string icon, string say, Func<string> value)[] all)
        {
            var row = Ui.Box("row", "sheet-cells");
            foreach (var (icon, say, value) in all)
            {
                var c = Ui.Box("sheet-cell");
                c.tooltip = say;
                c.Add(new Icon(icon, 19));
                c.Add(LiveText(drawerLive, value, "sheet-value"));
                c.Add(Ui.Text(say, "sheet-say"));
                row.Add(c);
            }
            to.Add(row);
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

        static VisualElement Say(string text) => Ui.Text(text, "sheet-text", "wrap");

        Item ProblemItem(Problem p) => new Item
        {
            id = "problem-" + problems.IndexOf(p), name = p.why, pic = p.e switch { Machine m => thumbs.Machine(m.bp), Turner t => thumbs.Turner(t.Turns), Inspector _ => thumbs.Inspector(), GlassPlant g => thumbs.Plant(g.kind), Checker _ => thumbs.Checker(), Sorter _ => thumbs.Sorter(), Oval _ => thumbs.Oval(), Dock { open: true } _ => thumbs.Load(), BufferRack _ => thumbs.Buffer(), Shelf s => thumbs.Rack(s.kind), Dock _ => thumbs.Dock(), LiftStation l => thumbs.Elevator(l.kind), _ => null }, icon = "truck",
            state = () => ("no", "warn", p.why), click = p.go, on = p.e != null && p.e == shown
        };

        Item MachineItem(Machine m) => new Item
        {
            id = "placed-machine-" + game.grid.entities.OfType<Machine>().ToList().IndexOf(m), name = NameOf(m), pic = thumbs.Machine(m.bp), state = () => StateOf(m), click = () => GoTo(m), on = shown == m
        };

        Item PumpItem(Pump p) => new Item
        {
            id = "placed-pump-" + game.grid.entities.OfType<Pump>().ToList().IndexOf(p), name = NameOf(p), pic = thumbs.Pump(), state = () => StateOf(p), click = () => GoTo(p), on = shown == p,
            sheet = to => Cells(to, ("drop", "cor", () => Paints.Name(p.Ink)), ("gauge", "tinta", () => Ui.Litres(p.Litres)), ("route", "células de tubo", () => (game.tubes.At(p.cell) is Tube t ? game.tubes.Net(t).Count : 0).ToString()), ("bolt", "luz por dia", () => LightOf(p)))
        };

        Item VatItem(Vat v) => new Item
        {
            id = "placed-vat-" + game.grid.entities.OfType<Vat>().ToList().IndexOf(v), name = NameOf(v), pic = thumbs.Vat(v.kind), state = () => StateOf(v), click = () => GoTo(v), on = shown == v,
            sheet = to => Cells(to, ("drop", "cor", () => (v.Ink >= 0 ? v.Ink : v.Recipe) is int ink && ink >= 0 ? InkName(ink) : "Nenhuma"), ("route", "dá tinta a", () => v.Feeds.ToString()), ("bolt", "luz por dia", () => LightOf(v)))
        };

        Item TurnerItem(Turner t) => new Item
        {
            id = "placed-turner-" + game.grid.entities.OfType<Turner>().ToList().IndexOf(t), name = NameOf(t), pic = thumbs.Turner(t.Turns), state = () => StateOf(t), click = () => GoTo(t), on = shown == t,
            sheet = to => Cells(to, ("rot", "roda", () => Turner.Names[t.Turns]), ("box", "rodadas", () => t.Made.ToString("N0", Pt)), ("bolt", "luz por dia", () => LightOf(t)))
        };

        Item InspectorItem(Inspector v) => new Item
        {
            id = "placed-inspector-" + game.grid.entities.OfType<Inspector>().ToList().IndexOf(v), name = NameOf(v), pic = thumbs.Inspector(), state = () => StateOf(v), click = () => GoTo(v), on = shown == v
        };

        Item CheckerItem(Checker k) => new Item
        {
            id = "placed-checker-" + game.grid.entities.OfType<Checker>().ToList().IndexOf(k), name = NameOf(k), pic = thumbs.Checker(), state = () => StateOf(k), click = () => GoTo(k), on = shown == k,
            sheet = to => Cells(to, ("coin", "vendidas", () => k.log.Count(true, 0).ToString("N0", Pt)), ("shelf", "no armazém", () => k.log.Count(true, 1).ToString("N0", Pt)), ("trash", "no lixo", () => k.log.Count(true, 2).ToString("N0", Pt)))
        };

        Item SorterItem(Sorter k) => new Item
        {
            id = "placed-sorter-" + game.grid.entities.OfType<Sorter>().ToList().IndexOf(k), name = NameOf(k), pic = thumbs.Sorter(), state = () => StateOf(k), click = () => GoTo(k), on = shown == k,
            sheet = to => Cells(to, ("left", "esquerda", () => k.By[Sorter.Left].ToString("N0", Pt)), ("up", "em frente", () => k.By[Sorter.Front].ToString("N0", Pt)), ("right", "direita", () => k.By[Sorter.Right].ToString("N0", Pt)))
        };

        Item PlantItem(GlassPlant g) => new Item
        {
            id = "placed-plant-" + game.grid.entities.OfType<GlassPlant>().ToList().IndexOf(g), name = NameOf(g), pic = thumbs.Plant(g.kind), state = () => StateOf(g), click = () => GoTo(g), on = shown == g,
            sheet = to => Cells(to, g.Cools ? ("cold", "arrefecidas", () => g.Made.ToString("N0", Pt)) : ("box", "areia na caixa", () => g.Ready ? "Cheia" : $"{g.Ground:0.0} de {GlassPlant.Box}"),
                ("recycle", g.Cools ? "segundos no túnel" : "peças moídas", () => g.Cools ? "4" : g.Made.ToString("N0", Pt)), ("bolt", "luz por dia", () => LightOf(g)))
        };

        Item BinItem(Bin b) => new Item
        {
            id = "placed-bin-" + game.grid.entities.OfType<Bin>().ToList().IndexOf(b), name = NameOf(b), pic = thumbs.Bin(), state = () => StateOf(b), click = () => GoTo(b), on = shown == b,
            sheet = to => Cells(to, ("trash", "peças fora", () => b.Gone.ToString("N0", Pt)), ("bolt", "luz por dia", () => LightOf(b)))
        };

        Item LineItem(BeltLine l)
        {
            int i = beltLines.IndexOf(l);
            return new Item
            {
                id = "belt-line-" + i, name = l.name, count = l.belts.Count.ToString(), pic = thumbs.Belt(l.belts[0].kind), state = () => l.belts.Exists(b => b.removed) ? ("hm", "pause", "") : StateOf(l.belts),
                on = Belts is List<Belt> now && now.Exists(l.belts.Contains),
                click = () =>
                {
                    var b = l.belts[l.belts.Count / 2];
                    GoTo(b);
                },
                sheet = to =>
                {
                    Cells(to, ("belt", "tapetes", () => l.belts.Count.ToString()), ("gauge", "células/s", () => Range(l.belts, b => b.Speed, v => v.ToString("0.0", Pt))), ("bolt", "luz por dia", () => LightOf(l.belts.ToArray())));
                    // Dar nome a uma linha faz dela um grupo.
                    to.Add(NameField("belt-line-name", l.name, Groups.NameLength, t =>
                    {
                        if (l.group != null) game.RenameGroup(l.group, t);
                        else if (t.Trim() != "") game.build.SelectGroup(game.GroupBelts(l.belts, t));
                        RefreshDrawer(true);
                    }));
                    to.Add(LiveText(drawerLive, () => l.belts.Exists(b => b.removed) ? "" : TroubleOf(l.belts), "sheet-bad", "wrap"));
                }
            };
        }

        Item CrossItem(Crossover x) => new Item
        {
            id = "placed-cross-" + game.grid.entities.OfType<Crossover>().ToList().IndexOf(x), name = Crossover.Names[(int)x.kind], pic = thumbs.Cross(x.kind), state = () => StateOf(x), click = () => GoTo(x), on = shown == x,
            sheet = to => Cells(to, ("box", "peças passadas", () => x.Made.ToString("N0", Pt)), ("bolt", "luz por dia", () => LightOf(x)))
        };

        Item OvalItem(Oval o) => new Item
        {
            id = "placed-oval-" + game.grid.entities.OfType<Oval>().ToList().IndexOf(o), name = NameOf(o), pic = thumbs.Oval(), state = () => StateOf(o), click = () => GoTo(o), on = shown == o,
            sheet = to => Cells(to, ("box", "às voltas", () => $"{o.Count}/{o.Capacity}"), ("right", "saídas", () => o.Exits.Count.ToString()), ("play", "já saíram", () => o.Exits.Sum(e => e.Sent).ToString("N0", Pt)))
        };

        Item LiftItem(LiftStation l) => new Item
        {
            id = "placed-lift-" + game.grid.entities.OfType<LiftStation>().ToList().IndexOf(l), name = Lift.Names[(int)l.kind], pic = thumbs.Elevator(l.kind), state = () => StateOf(l), click = () => GoTo(l), on = shown == l,
            sheet = to =>
            {
                Cells(to, ("lift", Lift.OneWay(l.kind) ? l.down ? "só desce" : "só sobe" : "sobe e desce", () => l.Levels + " níveis"), ("box", "leva agora", () => l.Carrying.ToString()), ("bolt", "luz por dia", () => LightOf(l)));
                Cells(to, ("play", "peças por min", () => Mathf.RoundToInt(l.Rate).ToString()), ("gear", "desgaste", () => Mathf.RoundToInt(l.wear * 100) + "%"), ("coin", "devolve", () => Ui.Euro(l.Refund)));
                to.Add(LiveText(drawerLive, () => TroubleOf(l), "sheet-text", "wrap"));
            }
        };

        /// <summary>Uma linha guardada. Não está na fábrica: por isso é a única com botões na ficha.</summary>
        Item StoredItem(StoredLine l)
        {
            int i = game.lines.all.IndexOf(l);
            return new Item
            {
                id = "line-" + i, name = l.name, count = "guardada", pic = Plan(l), state = () => ("hm", "box", "Guardada"), on = chosenLine == l,
                click = () => { var was = chosenLine; if (game.build.Mode != BuildMode.Select) game.build.SetMode(BuildMode.Select); Let(); chosenLine = was == l ? null : l; RefreshDrawer(true); },
                sheet = to =>
                {
                    Cells(to, ("list", "células", () => $"{l.size.x} × {l.size.y}"), ("coin", "valor", () => Ui.Euro(l.Value)));
                    to.Add(NameField("line-name", l.name, 28, t => { game.RenameLine(l, t); RefreshDrawer(true); }));
                    to.Add(Say(l.Contents + "."));
                    var row = Ui.Box("row");
                    var put = Ui.IconButton("move", "Pôr na fábrica", () => game.build.StartLine(l), 16, "small", "primary", "grow");
                    put.name = "line-put-" + i;
                    row.Add(put);
                    var sell = Ui.IconButton("trash", "Vender", () => { game.SellLine(l); chosenLine = null; RefreshDrawer(true); }, 16, "small", "red", "sheet-sell");
                    sell.name = "line-sell-" + i;
                    row.Add(sell);
                    to.Add(row);
                }
            };
        }

        Item ShelfItem(Shelf s) => new Item
        {
            id = "placed-shelf-" + game.warehouse.shelves.IndexOf(s), name = s.endless ? s.kind.substance + ", sem fim" : Capital(RawLoad.Name(s.kind)), pic = thumbs.Rack(s.kind), state = () => StateOf(s), fill = () => s.Count / (float)Shelf.Capacity, click = () => GoTo(s), on = shown == s,
            sheet = to =>
            {
                if (s.endless) { to.Add(Say("Nunca acaba, e dá qualquer forma deste material.")); return; }
                Cells(to, ("shelf", "na estante", () => $"{s.Count}/{Shelf.Capacity}"), ("min", "mínimo", () => game.Restock ? s.least.ToString() : "–"), ("truck", "a caminho", () => game.warehouse.Outside(s.kind).ToString()));
                to.Add(Say(UsedBy(s.kind) is string at ? Capital(at) + "." : "Nenhuma entrada recebe este material."));
                if (!game.Restock) return;
                to.Add(Say("Repor quando houver menos de"));
                var row = Ui.Box("row", "sheet-least");
                LeastButtons(row, s, () => { RefreshDrawer(true); if (strip == Strip.Least) RefreshStrip(); });
                to.Add(row);
            }
        };

        Item DockItem(Dock d) => new Item
        {
            id = "placed-dock-" + game.warehouse.docks.IndexOf(d), name = game.warehouse.NameOf(d), pic = d.open ? thumbs.Load() : thumbs.Dock(), state = () => StateOf(d), click = () => GoTo(d), on = shown == d,
            sheet = to =>
            {
                Cells(to, ("box", "na mesa", () => $"{d.Count}/{Warehouse.LoadSize}"), ("shelf", "nas estantes", () => d.open && d.Count == 0 ? "–" : game.warehouse.Unlimited(d.Wanted) ? "sem fim" : game.warehouse.Stored(d.Wanted).ToString()), ("play", "já passaram", () => d.Sent.ToString()));
                to.Add(LiveText(drawerLive, () => !d.open ? "Recebe " + RawLoad.Name(d.Wanted) + "." : d.Count == 0 ? "Vazia. Aceita qualquer material." : "Tem " + RawLoad.Name(d.Wanted) + ".", "sheet-text", "wrap"));
            }
        };

        Item TruckItem(Forklift f) => new Item
        {
            id = "placed-truck-" + game.warehouse.trucks.IndexOf(f), name = game.warehouse.NameOf(f), pic = thumbs.Truck(f.type), state = () => StateOf(f), on = shownTruck == f,
            click = () =>
            {
                game.ShowLevel(0);
                game.rig.LookAt(f.Position, 17);
                ShowTruck(f);
            },
            sheet = to =>
            {
                Cells(to, ("route", "trajeto", () => f.track.Any ? "sim" : "livre"), ("box", "leva", () => f.Load is RawLoad l ? l.count.ToString() : "0"), ("wrench", "por dia", () => Ui.Euro(Mathf.RoundToInt((float)Balance.ForkliftUpkeep))));
                to.Add(LiveText(drawerLive, () => game.warehouse.About(f), "sheet-text", "wrap"));
                to.Add(LiveText(drawerLive, () => "Cais: " + game.warehouse.yard.Doing, "sheet-text", "wrap"));
            }
        };

        Item ZoneItem(ZoneData z)
        {
            int i = game.zones.all.IndexOf(z);
            var colour = Ui.Box("zone-pic");
            colour.style.backgroundColor = Pal.Get(Zones.Colors[z.color].pal);
            return new Item
            {
                id = "zone-see-" + i, name = z.name, pic = colour, count = $"{z.size.x} × {z.size.y}", state = () => ZoneOff(z) ? ("hm", "pause", "Desligada") : ("ok", "check", ""), on = shownZone == z,
                click = () =>
                {
                    game.ShowLevel(z.level);
                    game.rig.LookAt(new Vector3(z.Rect.center.x - 0.5f, z.level * Lift.LevelHeight, z.Rect.center.y - 0.5f), Mathf.Max(17, Mathf.Max(z.size.x, z.size.y) * 2));
                    ShowZone(z);
                },
                sheet = to =>
                {
                    Cells(to, ("arm", "máquinas", () => game.grid.entities.FindAll(e => e is Machine && z.Has(e.cells[0])).Count.ToString()), ("bolt", "luz por dia", () => Ui.Euro(game.accounts.PowerOf(z.level, z.Rect))), ("floor", "células", () => (z.size.x * z.size.y).ToString()));
                    to.Add(NameField("zone-rename-" + i, z.name, Zones.NameLength, t => { game.RenameZone(z, t); game.zones.Show(z); RefreshDrawer(true); }));
                    static string Day(ZoneDay d) => $"{(d.made == 1 ? "1 peça" : d.made + " peças")}, {Ui.Euro(Mathf.RoundToInt((float)d.light))} de luz{(d.Idle < 0 ? "" : $", {Mathf.RoundToInt((float)d.Idle * 100)}% parada")}";
                    to.Add(LiveText(drawerLive, () => "Hoje: " + Day(z.today), "sheet-text", "wrap"));
                    if (game.accounts.Today.day > 1) to.Add(LiveText(drawerLive, () => "Ontem: " + Day(z.last), "sheet-text", "wrap"));
                }
            };
        }
    }
}
