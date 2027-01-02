using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O que está escolhido na fábrica: o contorno amarelo, os botões à volta e a etiqueta com o nome e o estado.</summary>
    public sealed partial class Hud
    {
        static readonly Color Yellow = new Color(1, 0.765f, 0.122f);

        VisualElement ring, contour, marks;
        Entity shown;
        Forklift shownTruck;
        ZoneData shownZone;
        /// <summary>A placa de pé escolhida.</summary>
        MarkData shownSign;
        /// <summary>O tapete em que se clicou: é aí que ficam os botões da linha.</summary>
        Belt beltAt;
        bool onlyOne;
        /// <summary>O que está escolhido sem ser um tapete, ou null.</summary>
        public Entity Shown => shown;
        public Forklift ShownTruck => shownTruck;
        public ZoneData ShownZone => shownZone;

        void BuildCard()
        {
            contour = Ui.Box("layer");
            contour.generateVisualContent += DrawContour;
            factoryUi.Add(contour);
            BuildSortDrag();
            factoryUi.Add(marks = Ui.Box("layer"));
            factoryUi.Add(ring = Ui.Box("dk", "ring"));
            // O clique que põe ou escolhe uma coisa abre o círculo debaixo do rato: não pode carregar logo num dos botões.
            ring.RegisterCallback<PointerDownEvent>(e => { if (Time.unscaledTime - ringAt < 0.1f || Time.frameCount - ringFrame < 3) e.StopImmediatePropagation(); }, TrickleDown.TrickleDown);
            ring.name = "ring";
            BuildAbout();
            BuildBulk();
        }

        // ---------- Nomes e estado ----------

        /// <summary>Nome da máquina. Havendo várias iguais, levam um número.</summary>
        string NameOf(Machine m)
        {
            int n = 0, at = 0;
            foreach (var e in game.grid.entities) if (e is Machine o && (o.bp.id == m.bp.id || o.bp.IsBooth && m.bp.IsBooth)) { n++; if (o == m) at = n; }
            return n > 1 ? $"{m.bp.name} {at}" : m.bp.name;
        }

        static string NameOf(Shelf s) => s.endless ? $"Estante de {s.kind.substance.ToString().ToLower()}, sem fim" : "Estante de " + RawLoad.Name(s.kind);

        public string NameOf(Entity e) => e switch
        {
            Machine m => NameOf(m), Shelf s => NameOf(s), Dock d => game.warehouse.NameOf(d), LiftStation l => "Elevador: " + Lift.Names[(int)l.kind].ToLower(),
            Pump p => NameOf(p), Bin t => NameOf(t), Turner u => NameOf(u), Inspector v => NameOf(v), Feeder f => NameOf(f), SenseBox x => x.sense.Name, GlassPlant g => NameOf(g), Gear g => NameOf(g), Checker k => NameOf(k), Sorter o => NameOf(o), Oval o => NameOf(o), BufferRack r => NameOf(r), Vat a => NameOf(a), Crossover x => Crossover.Names[(int)x.kind], Belt b => game.groups.Of(b)?.name ?? "Tapete: " + Conveyor.Names[(int)b.kind].ToLower(), Delivery _ => "Entrega", _ => ""
        };

        static (string kind, string icon, string text) StateOf(Machine m) =>
            m.Serving ? ("hm", "wrench", "Em manutenção")
            : m.held && !m.shut ? Waiting(m)
            : m.off ? m.eyeStopped ? ("no", "warn", "Parada: peça errada") : ("hm", "pause", "Desligada")
            : m.Core.Plastic?.Skipped is string bad ? ("no", "warn", "Este molde não faz a peça")
            : m.Starved ? m.grain.Trouble is string none ? ("no", "warn", none) : ("hm", "truck", m.bp.Winds ? "À espera de fio" : "À espera de grão")
            : m.Thirsty ? m.Chosen < 0 || m.DryPump != null ? ("no", "warn", m.Thirst) : ("hm", "pause", m.Thirst)
            : m.Refusing is string far && far.StartsWith("o braço") || m.Core.Far != null ? ("no", "warn", (m.Core.Far ?? m.Refusing).Contains("ao cimo") ? "Peça alta demais para o braço" : "O braço não chega")
            : m.Refusing != null ? ("no", "warn", m.bp.IsBooth ? "A peça não cabe" : m.bp.IsGlass || m.Refusing.Contains("ventosas") || m.Refusing.Contains("íman") ? "A peça não serve" : "Material errado")
            : m.Drying > 0 && m.Core.Empty ? ("hm", "drop", $"A tinta ainda está molhada: {Mathf.CeilToInt(m.Drying)} s")
            : m.Cooling > 0 && m.Core.Empty ? ("hm", "cold", $"O vidro ainda está quente: {Mathf.CeilToInt(m.Cooling)} s")
            : m.Core.Problem != null ? ("no", "warn", "As peças não juntam")
            : m.Core.Blocked && ColdAhead(m) ? ("hm", "cold", "À espera que o vidro arrefeça")
            : m.Core.Blocked ? ("no", "warn", m.Refused != null ? "O tapete não serve" : "Saída tapada")
            : m.Core.Skipped != null ? ("no", "warn", "A peça não serve")
            : m.Core.Waiting ? ("hm", "pause", "Falta a peça 2")
            : m.Core.WaitingFirst ? ("hm", "pause", "Falta a peça 1")
            : m.aside && !m.Beside && m.Core.Empty ? ("no", "warn", "Falta o tapete ao lado")
            : m.aside && m.Standing && m.Core.Empty ? ("no", "warn", "O tapete ao lado está parado")
            : m.Core.Empty && m.aside && m.Passing ? ("hm", "pause", "Estas peças não lhe servem")
            : m.Core.Empty ? ("hm", "pause", "À espera de peças")
            : ("ok", "play", "A trabalhar");

        string NameOf(Turner t)
        {
            var all = game.grid.entities.FindAll(e => e is Turner);
            return all.Count > 1 ? "Mesa giratória " + (all.IndexOf(t) + 1) : "Mesa giratória";
        }

        static (string kind, string icon, string text) StateOf(Turner t) => t.off ? ("hm", "pause", "Desligada") : t.Blocked ? ("no", "warn", t.Refused != null ? "O tapete não serve" : "Saída tapada") : t.Busy ? ("ok", "play", "A trabalhar") : ("hm", "pause", "À espera de peças");

        /// <summary>O tapete deste forno acaba numa máquina que está à espera que o vidro arrefeça.</summary>
        static bool ColdAhead(Machine m)
        {
            var c = m.OutCell(0);
            for (int i = 0; i < 60 && m.bp.IsFurnace; i++)
            {
                if (!(Game.I.grid[c] is Belt b)) return Game.I.grid[c] is Machine next && next.Cooling > 0;
                int d = 0;
                while (d < 4 && !b.HasOut(d)) d++;
                if (d == 4) return false;
                c += Dir.Cell(d);
            }
            return false;
        }

        string NameOf(GlassPlant g)
        {
            var all = game.grid.entities.FindAll(e => e is GlassPlant o && o.kind == g.kind);
            return GlassPlant.Names[(int)g.kind] + (all.Count > 1 ? " " + (all.IndexOf(g) + 1) : "");
        }

        static (string kind, string icon, string text) StateOf(GlassPlant g) =>
            g.off ? ("hm", "pause", "Desligada")
            : g.Refusing != null ? ("no", "warn", "A peça não serve")
            : g.Patient ? ("hm", "pause", "À espera de lugar à frente")
            : g.Blocked ? ("no", "warn", g.Refused != null ? "O tapete não serve" : "Saída tapada")
            : g.Held() is string held ? ("no", "warn", held)
            : g.Full ? ("hm", "truck", "Cheia: vem aí a empilhadora")
            : g.Busy ? ("ok", "play", g.Dries ? "A secar" : "A trabalhar") : ("hm", "pause", g.Dries ? "À espera de peças" : "À espera de vidro");

        static (string kind, string icon, string text) StateOf(Crossover x) =>
            x.off ? ("hm", "pause", "Desligado")
            : x.Refusing != null ? ("no", "warn", "A peça não cabe")
            : x.Refused != null ? ("no", "warn", "O tapete não serve")
            : x.Blocked ? ("no", "warn", "Saída tapada")
            : x.Busy ? ("ok", "play", "A trabalhar") : ("hm", "pause", "À espera de peças");

        string NameOf(Vat v)
        {
            var all = game.grid.entities.FindAll(e => e is Vat o && o.kind == v.kind);
            return Vat.Names[(int)v.kind] + (all.Count > 1 ? " " + (all.IndexOf(v) + 1) : "");
        }

        /// <summary>O nome que o jogador deu a esta cor, ou o do jogo.</summary>
        public string InkName(int ink)
        {
            foreach (var e in game.recipes.Recipes) if (e.color == ink) return e.name;
            return Paints.Name(ink);
        }

        (string kind, string icon, string text) StateOf(Vat v) =>
            v.Mixes ? v.Recipe < 0 ? ("no", "warn", "Escolhe a cor")
                : v.Has == 0 && !v.Odd ? ("hm", "pause", "Faltam os tubos das cores")
                : v.Lacks is string no ? ("no", "warn", $"Falta {no}")
                : v.Feeds == 0 ? ("hm", "pause", game.tubes.At(v.Out) == null ? "Falta o tubo de saída" : "O tubo não chega a uma cabine")
                : ("ok", "play", "A fazer " + InkName(v.Ink).ToLower())
            : v.Ink < 0 ? ("hm", "pause", "Vazio: escolhe a cor")
            : v.Litres <= 0 ? ("no", "warn", $"Acabou a tinta: {InkName(v.Ink).ToLower()}")
            : v.Closed ? ("ok", "check", $"Fechado. {InkName(v.Ink)}, {Litres(v)}")
            : v.from == null && v.Litres < Balance.TankLitres * 0.1f ? ("hm", "warn", $"Quase vazio. {InkName(v.Ink)}, {Litres(v)}")
            : ("ok", v.Feeds > 0 ? "play" : "check", $"{InkName(v.Ink)}, {Litres(v)}");

        static string Litres(Vat v) => LitresOf(v) == 1 ? "1 litro" : LitresOf(v) + " litros";

        string NameOf(Bin b)
        {
            var all = game.grid.entities.FindAll(e => e is Bin);
            return all.Count > 1 ? "Lixo " + (all.IndexOf(b) + 1) : "Lixo";
        }

        static (string kind, string icon, string text) StateOf(Bin b) => b.off ? ("hm", "pause", "Desligado") : b.Busy ? ("ok", "play", "A trabalhar") : ("hm", "pause", "À espera de peças");

        string NameOf(Pump p)
        {
            var all = game.grid.entities.FindAll(e => e is Pump);
            return all.Count > 1 ? "Bomba de tinta " + (all.IndexOf(p) + 1) : "Bomba de tinta";
        }

        (string kind, string icon, string text) StateOf(Pump p)
        {
            if (!(game.tubes.At(p.cell) is Tube t)) return ("hm", "pause", "Falta o tubo");
            return p.Litres <= 0 ? ("no", "warn", "Acabou a tinta: " + Paints.Name(p.Ink).ToLower()) : p.Feeds == 0 ? ("hm", "pause", "O tubo não chega a uma cabine") : ("ok", "play", $"{Paints.Name(p.Ink)}, {Ui.Litres(p.Litres)} de {Ui.Litres(Balance.DrumLitres)}");
        }

        static (string kind, string icon, string text) StateOf(LiftStation l) =>
            l.off ? ("hm", "pause", "Desligado") : l.broken > 0 ? ("no", "warn", "Avariado") : l.Blocked >= 0 ? ("no", "warn", $"Falta tapete no nível {l.Blocked + 1}") : l.Slow && !l.Matched ? ("no", "warn", "Mais lento do que o tapete")
            : l.Carrying == 0 ? ("hm", "pause", "À espera de peças") : Balance.WearState(l.wear) is int w && w > 1 ? ("hm", "warn", Balance.WearNames[w]) : ("ok", "play", "A trabalhar");

        (string kind, string icon, string text) StateOf(Dock d)
        {
            var w = game.warehouse;
            if (d.open) return StateOfLoad(d);
            return d.off ? ("hm", "pause", "Desligada")
                : d.Stopped ? ("hm", "pause", "Parada")
                : d.Follow > 0 && !game.senses.HasReader ? ("no", "warn", "Falta um leitor de pedidos")
                : d.Enough && d.Count > 0 ? ("hm", "check", "O pedido não precisa de mais")
                : !w.Reaches(d) ? ("no", "warn", "A empilhadora não passa")
                : game.grid[d.OutCell] == null ? ("no", "warn", "Falta um tapete à saída")
                : d.Count > 0 ? ("ok", "play", "A trabalhar")
                : !w.HasShelf(d.Wanted) ? ("no", "warn", "Falta uma estante")
                : w.Stored(d.Wanted) > 0 ? ("hm", "truck", "À espera da empilhadora")
                : w.Outside(d.Wanted) > 0 ? ("hm", "truck", "O material vem a caminho")
                : ("no", "warn", "Acabou o material");
        }

        /// <summary>Uma estante que uma entrada usa e que já não chega para encher a mesa.</summary>
        (string kind, string icon, string text) StateOf(Shelf s)
        {
            var w = game.warehouse;
            if (s.endless) return ("ok", "check", "Nunca acaba");
            int has = w.Stored(s.kind);
            if (UsedBy(s.kind) == null || has >= Mathf.Max(Warehouse.LoadSize, w.Least(s.kind))) return ("ok", "check", $"{s.Count} de {Shelf.Capacity}");
            return w.Outside(s.kind) > 0 ? ("hm", "truck", $"{w.Outside(s.kind)} a caminho") : ("no", "warn", $"Só há {has} de {w.shelves.Count(o => o.kind == s.kind) * Shelf.Capacity}");
        }

        static (string kind, string icon, string text) StateOf(Forklift f) => f.State is "À espera" or "Parada" ? ("hm", "pause", f.State) : ("ok", "play", f.State);

        bool ZoneOff(ZoneData z) => game.power.Changes(z.level, z.Rect, false) == 0;

        (string kind, string icon, string text) StateOf(Entity e) => e switch
        {
            { held: true, shut: false } => Waiting(e), SenseBox x => StateOf(x.sense),
            Machine m => StateOf(m), Pump p => StateOf(p), Bin t => StateOf(t), Turner u => StateOf(u), Inspector v => StateOf(v), Feeder f => StateOf(f), GlassPlant g => StateOf(g), Gear g => StateOf(g), Checker k => StateOf(k), Sorter o => StateOf(o), Oval o => StateOf(o), BufferRack r => StateOf(r), Vat a => StateOf(a), Crossover x => StateOf(x), LiftStation l => StateOf(l), Dock d => StateOf(d), Shelf s => StateOf(s), Belt b => StateOf(new List<Belt> { b }), _ => ("ok", "check", "")
        };

        static VisualElement StateChip(List<Action> live, Func<(string kind, string icon, string text)> state) =>
            LiveBox(live, () => state().text, () => { var (kind, icon, text) = state(); return Ui.Chip(kind, icon, text); }, "row");

        static string StepsOf(MachineBlueprint bp) => bp.steps.Count == 0 ? "Sem ferramentas" : string.Join(", ", bp.steps.ConvertAll(Workshop.Describe));

        /// <summary>As entradas que recebem este material, ou null.</summary>
        string UsedBy(RawKind k)
        {
            var docks = game.warehouse.docks;
            var all = docks.FindAll(d => !d.open && d.Wanted == k);
            return all.Count == 0 ? null : docks.Count == 1 ? "em uso" : (all.Count == 1 ? "entrada " : "entradas ") + string.Join(", ", all.ConvertAll(d => docks.IndexOf(d) + 1));
        }

        void Remove(Entity e)
        {
            int back = e.Refund;
            game.RemoveEntity(e);
            ShowCard(null);
            if (back > 0) Toast($"Venda feita. Recebes {Ui.Euro(back)}.", false);
        }

        // ---------- Escolher ----------

        /// <summary>Os tapetes escolhidos, se não há mais nada com eles.</summary>
        List<Belt> Belts => game.build.Selected.Count > 0 && game.build.Selected.TrueForAll(e => e is Belt) ? game.build.Selected.ConvertAll(e => (Belt)e) : null;

        /// <summary>Um clique num tapete escolhe a linha toda, ou o grupo dele.</summary>
        public void PickBelt(Belt b)
        {
            (beltAt, onlyOne) = (b, false);
            SenseReset();
            if (game.groups.Of(b) is BeltGroup g) game.build.SelectGroup(g); else game.build.SelectLine(b);
        }

        /// <summary>Escolhe esta coisa. Null larga-a.</summary>
        /// <param name="page">Num controlo, abre logo a página dele.</param>
        public void ShowCard(Entity e, bool page = true)
        {
            pageShut = !page;
            if (e is Belt b && !b.removed && opened == Window.None) PickBelt(b); else Show(e, null, null);
        }

        public void ShowTruck(Forklift f) => Show(null, f, null);
        public void ShowZone(ZoneData z) => Show(null, null, z);
        public void ShowSign(MarkData m) => Show(null, null, null, m);

        void Show(Entity e, Forklift f, ZoneData z, MarkData sign = null)
        {
            if ((e != null && e.removed) || opened != Window.None) (e, f, z, sign) = (null, null, null, null);
            bool any = e != null || f != null || z != null || sign != null;
            if (any)
            {
                game.build.Drop();
                if (MenuOpen) ShowMenu(false);
            }
            (shown, shownTruck, shownZone, shownSign, ovalExit) = (e, f, z, sign, null);
            SenseReset();
            if (e is Delivery) OpenStrip(Strip.Exit, true);
            else if (any || !IsGroup(strip)) CloseStrip();
            if (any && sign == null) FollowInDrawer(e is Machine or Pump or Bin or Turner or Inspector or Feeder or SenseBox or GlassPlant or Gear or Checker or Sorter or Vat or BufferRack ? 1 : e is LiftStation ? 2 : z != null ? 4 : 3);
            RefreshRing(true);
        }

        /// <summary>A tecla X com uma coisa escolhida apaga-a. Falso se não há nada escolhido.</summary>
        public bool RemoveShown()
        {
            if (shownSign != null) { game.RemoveMark(shownSign); ShowSign(null); return true; }
            if (shownZone != null) { game.RemoveZone(shownZone); ShowZone(null); return true; }
            if (shownTruck != null) { if (game.RemoveForklift(shownTruck)) ShowTruck(null); return true; }
            if (shown == null) return false;
            if (shown.Removable) Remove(shown); else Toast("A primeira entrada não se apaga.", true);
            return true;
        }

        /// <summary>O mostrador muda de coisa, ou de estado: os botões refazem-se.</summary>
        string ringKey;
        /// <summary>Quando é que o círculo abriu, e para quê.</summary>
        float ringAt;
        int ringFrame;
        Entity ringOf;

        void RefreshRing(bool now = false)
        {
            string key = RingKey();
            if (!now && (key == ringKey || Pressing)) return;
            if (ringKey == null || ringOf != shown) (ringAt, ringFrame, ringOf) = (Time.unscaledTime, Time.frameCount, shown);
            ringKey = key;
            RefreshAbout();
            RefreshPaint();
            RefreshChecker();
            RefreshSorter();
            RefreshOval();
            RefreshFeeder();
            RefreshSense();
            contourKey = null;
            ring.Clear();
            // Com várias coisas escolhidas, os botões estão no painel.
            ring.style.display = key != null && !Bulk && ovalExit == null ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshBulk(true);
            if (key == null || Bulk) return;
            var all = new List<Button>();
            // Tudo o que se escolhe tem os botões em losangos, como as máquinas.
            void Add(string name, string icon, string text, Action click, bool on = false) => all.Add(new Gem(icon, text, click, on) { name = "card-" + name });
            void Power(bool off, Action click) => Add("power", off ? "play" : "pause", off ? "Arrancar" : "Parar", click);
            void Sell(int back, string text, Action click, bool on = false) { Add("delete", "coin", text, click, on); all[all.Count - 1].tooltip = $"Recebes {Ui.Euro(back)}"; }
            (string kind, string icon, string text) state;
            string name;
            if (Belts is List<Belt> belts)
            {
                var build = game.build;
                bool off = belts.TrueForAll(b => b.shut);
                Add("kind", "belt", "Tipo", OpenKinds, strip == Strip.Change);
                if (belts.Exists(b => b.broken > 0)) Add("repair", "check", "Reparar", () => { game.RepairBelts(belts); RefreshRing(true); });
                // Num cruzamento, uma ponte separa as duas linhas.
                if (beltAt is { Crossing: true, row: null, removed: false } knot && belts.Contains(knot)) Add("bridge", "bridge", "Ponte", () => { if (game.BridgeOver(knot.cell) is Crossover x) ShowCard(x); });
                if (beltAt is { Crossing: true, row: null, removed: false } tied && belts.Contains(tied)) Add("hop", "lift", "Elevador", () => { if (game.HopOver(tied.cell) is Crossover x) ShowCard(x); });
                if (beltAt != null && belts.Contains(beltAt)) Add("one", "minus", "Só este", OnlyThis, onlyOne);
                if (BeltShown is Belt here)
                {
                    if (here.Sense is Sense seen) Add("sense", senseIcons[(int)seen.kind], Sense.Names[(int)seen.kind], ToggleSense, !senseShut);
                    Add("auto", "gear", "Automático", () => ToggleAuto(here), AutoShown == here);
                    all[all.Count - 1].tooltip = "Quando é que esta célula do tapete anda";
                }
                Power(off, () => { game.SwitchThings(belts, off); RefreshRing(true); });
                Add("store", "line", "Guardar", () => build.StoreSelected(false));
                Sell(belts.Sum(b => b.Refund), build.Armed ? $"Vender {belts.Count}?" : "Vender", build.RemoveSelected, build.Armed);
                state = StateOf(belts);
                name = onlyOne ? "Um tapete" : $"{build.SelectedGroup?.name ?? LineName(belts)} · {belts.Count}";
                if (state.kind == "ok") state.text = "";
            }
            else if (shownSign != null)
            {
                Add("edit", "pen", "Editar", () =>
                {
                    OpenStrip(strip == Strip.Sign ? Strip.None : Strip.Sign, true);
                    // Fica pronta a escrever, com o texto de antes já marcado.
                    if (stripBox.Q<TextField>("sign-text") is TextField t && strip == Strip.Sign) t.schedule.Execute(() => { t.Focus(); t.SelectAll(); });
                });
                Add("delete", "trash", "Apagar", () => RemoveShown());
                (name, state) = ("Placa", ("ok", "check", ""));
            }
            else if (shownZone != null)
            {
                var z = shownZone;
                bool off = ZoneOff(z);
                Power(off, () => { game.SwitchPower(z.level, z.Rect, off); RefreshRing(true); });
                Add("move", "move", "Mover", () => game.build.MoveZone(z));
                Add("delete", "trash", "Apagar", () => RemoveShown());
                (name, state) = (z.name, off ? ("hm", "pause", "Desligada") : ("ok", "check", $"{z.size.x} × {z.size.y}"));
            }
            else if (shownTruck != null)
            {
                var f = shownTruck;
                if (f.Drivable) Add("drive", "wheel", "Conduzir", () => { ShowTruck(null); game.DriveForklift(f); });
                Add("route", "route", "Trajeto", () => game.build.StartRoute(game.warehouse.trucks.IndexOf(f), false));
                Add("delete", "coin", "Vender", () => RemoveShown());
                (name, state) = (game.warehouse.NameOf(f), StateOf(f));
            }
            else
            {
                var e = shown;
                void Order(RawKind k) => Add("order", "truck", "Encomendar", () => { Pick(k); Open(Window.Material); });
                void Switch() => Power(e.shut, () => { game.SwitchThings(new[] { e }, e.shut); RefreshRing(true); });
                void Move() => Add("move", "move", "Mover", () => game.build.StartMove(e, true));
                if (e is Machine m)
                {
                    if (m.bp.IsBooth) Add("colour", "drop", "Cor", () => OpenStrip(strip == Strip.Booth ? Strip.None : Strip.Booth, true));
                    else Add("edit", "pen", "Editar", () => game.OpenWorkshop(m.bp, m));
                    Move();
                    Switch();
                    Add("same", "copy", "Duplicar", () => { game.build.SetMode(BuildMode.Machine, m.bp); game.build.SetAside(m.aside); });
                    if (Factory.Machine.CanAside(m.bp))
                    {
                        Add("aside", "swap", m.aside ? "Na linha" : "Ao lado", () => { if (game.Move(m, m.center, m.rot, !m.aside) is Entity x) ShowCard(x, false); });
                        all[all.Count - 1].tooltip = m.aside ? "Volta a ficar no tapete, com as peças a entrar por trás" : "O braço tira as peças do tapete que passa atrás e põe-nas no da frente. O tapete nunca fica bloqueado";
                    }
                    void Opens(string name, string icon, string text, Sheet s) => Add(name, icon, text, () => { sheet = sheet == s ? Sheet.None : s; RefreshRing(true); }, sheet == s);
                    if (m.HasArm) { Opens("repair", "wrench", "Reparar", Sheet.Repair); Add("improve", "up", "Melhorar", () => OpenMachine(m, Window.Improve)); }
                    Add("details", "info", "Detalhes", () => OpenMachine(m, Window.Machine));
                }
                else if (e is Shelf { endless: true }) Move();
                else if (e is Shelf s)
                {
                    Order(s.kind);
                    Move();
                }
                else if (e is Dock d)
                {
                    if (!d.open) Order(d.Wanted);
                    Add("halt", d.Stopped ? "play" : "pause", d.Stopped ? "Arrancar" : "Parar", () => { game.HaltEntry(d, !d.Stopped); RefreshRing(true); }, d.Stopped);
                    if (d.Stopped && d.Count > 0) Add("empty", "back", "Esvaziar", () => { game.EmptyEntry(d); RefreshRing(true); });
                    Move();
                }
                else if (e is Delivery) Move();
                else if (e is Pump pump)
                {
                    Add("fill", "coin", "Encher", () => { game.FillPump(pump); RefreshRing(true); });
                    Add("colour", "drop", "Cor", () => OpenStrip(strip == Strip.Pump ? Strip.None : Strip.Pump, true));
                    Add("tube", "route", "Puxar tubo", () => game.build.StartTube(TubeTool.Pôr, game.build.TubeKind));
                    Move();
                }
                else if (e is Vat v)
                {
                    if (v.Mixes) Add("colour", "drop", "Cores", () => { mixing = !mixing; RefreshRing(true); }, mixing);
                    else Add("colour", "drop", "Encher", () => OpenStrip(strip == Strip.Pump ? Strip.None : Strip.Pump, true));
                    if (!v.Mixes && v.Ink >= 0) Add("shut", v.Closed ? "play" : "pause", v.Closed ? "Abrir" : "Fechar", () => { game.CloseTank(v, !v.Closed); RefreshRing(true); });
                    Add("tube", "route", "Puxar tubo", () => game.build.StartTube(TubeTool.Pôr, game.build.TubeKind));
                    Move();
                }
                else if (e is Oval oval)
                {
                    Add("exits", "list", "Saídas", () => ShowExit(oval, oval.Exits.Count > 0 ? oval.Unchosen ?? oval.Exits[0] : null));
                    Add("load", "box", "Pôr carga", () => game.build.SetMode(BuildMode.Load));
                    all[all.Count - 1].tooltip = "Pôr outra área de carga encostada ao oval";
                    Move();
                    Switch();
                }
                else if (e is Sorter)
                {
                    Add("edit", "list", "Regras", () => ShowCard(e));
                    Move();
                    Switch();
                }
                else if (e is SenseBox box)
                {
                    if (box.sense.kind == SenseKind.Botão) Add("press", box.sense.On ? "pause" : "play", box.sense.On ? "Desligar" : "Ligar", () => { box.sense.Press(); RefreshRing(true); });
                    Add("sense", "list", "Opções", ToggleSense, !senseShut);
                    Move();
                }
                else if (e is Gear)
                {
                    Add("sense", "list", "Opções", ToggleSense, !senseShut);
                    Move();
                    Switch();
                }
                else if (e is Feeder source)
                {
                    Add("feed", "box", "Material", () => { feedShut = !feedShut; if (!feedShut) autoFor = null; RefreshRing(true); }, !feedShut);
                    Move();
                    Switch();
                    Add("same", "copy", "Duplicar", () => game.build.CopyFeeder(source));
                    all[all.Count - 1].tooltip = "Outra igual, com o mesmo material, forma e velocidade";
                }
                else if (e is Turner)
                {
                    Add("turn", "rot", "Rodar", () => OpenStrip(strip == Strip.Turn ? Strip.None : Strip.Turn, true));
                    Move();
                    Switch();
                }
                else if (e is LiftStation l)
                {
                    if (l.broken > 0) Add("repair", "check", "Reparar", () => { game.RepairLift(l); RefreshRing(true); });
                    else if (l.Slow && !l.Matched) Add("match", "check", "Acertar", () => { game.MatchLift(l); RefreshRing(true); });
                    Move();
                    Switch();
                }
                else if (e is Crossover { Hops: true } hop)
                {
                    Add("height", "up", "Altura " + hop.decks, () =>
                    {
                        int to = game.NextHop(hop);
                        if (to == hop.decks) Toast("Aqui o mini elevador não pode ir a outra altura.", true);
                        else if (game.SetHop(hop, to) is Crossover x) ShowCard(x);
                    });
                    all[all.Count - 1].tooltip = "Passa para a altura seguinte";
                    Move();
                    Switch();
                }
                else { Move(); Switch(); }
                if (CanWait(e))
                {
                    Add("auto", "gear", "Automático", () => ToggleAuto(e), AutoShown == e);
                    all[all.Count - 1].tooltip = e is Feeder or Dock { open: false } ? "Por que sinais espera, e se segue o pedido" : "Por que sinais espera para trabalhar";
                }
                if (e.Removable) Sell(e.Refund, "Vender", () => Remove(e));
                (name, state) = (NameOf(e), StateOf(e));
            }
            // Em círculo, com o mais usado em cima e os outros sempre pela mesma ordem, no sentido do relógio.
            bool main = all.Exists(b => Rank(b.name) == 0);
            all = all.OrderBy(b => !main && b.name == "card-move" ? 0 : Rank(b.name)).ToList();
            // Com nove, o círculo abre um pouco para não se tocarem.
            float far = all.Count > 9 ? GemRing * 1.25f : all.Count > 8 ? GemRing * 1.12f : GemRing;
            for (int i = 0; i < all.Count; i++)
            {
                float a = (i * 360f / all.Count - 90) * Mathf.Deg2Rad;
                all[i].style.left = Mathf.Cos(a) * far - Gem.Wide / 2;
                all[i].style.top = Mathf.Sin(a) * far - Gem.Wide / 2;
                ring.Add(all[i]);
            }
            var who = Ui.Box("panel", "dk", "who");
            who.pickingMode = PickingMode.Ignore;
            who.style.top = far + Gem.Wide / 2 + 6;
            who.Add(Ui.Box("dot", state.kind));
            who.Add(Ui.Text(name));
            if (!string.IsNullOrEmpty(state.text)) who.Add(Ui.Text(state.text, "who-why", state.kind));
            ring.Add(who);
            PlaceRing();
        }

        const float GemRing = 130;
        static int Rank(string name) => name switch
        {
            "card-edit" or "card-colour" or "card-height" or "card-turn" or "card-shut" or "card-kind" or "card-exits" or "card-order" or "card-drive" or "card-press" => 0,
            "card-same" or "card-load" or "card-tube" or "card-bridge" or "card-hop" or "card-least" or "card-route" or "card-sense" => 1, "card-delete" => 2, "card-repair" or "card-match" or "card-empty" => 3, "card-improve" or "card-one" => 4,
            "card-power" or "card-halt" => 5, "card-move" or "card-store" => 6, _ => 7
        };

        /// <summary>Só esta célula, de um grupo que já estava escolhido.</summary>
        internal void PickOne(Belt b) { (beltAt, onlyOne) = (b, false); OnlyThis(); }

        void OnlyThis()
        {
            var b = beltAt;
            if (onlyOne) PickBelt(b);
            else { game.build.Select(new[] { b }); (beltAt, onlyOne) = (b, true); RefreshRing(true); }
        }

        string RingKey()
        {
            if (opened != Window.None || game.build.Mode != BuildMode.Select) return null;
            if (Belts is List<Belt> l) return $"b{l.Count}{l[0].cell}{beltAt?.cell}{onlyOne}{game.build.Armed}{l.TrueForAll(b => b.off)}{StateOf(l).text}{game.build.SelectedGroup?.name}";
            if (shownSign != null) return "p" + shownSign.id;
            if (shownZone != null) return $"z{shownZone.id}{shownZone.name}{ZoneOff(shownZone)}";
            if (shownTruck != null) return $"f{game.warehouse.trucks.IndexOf(shownTruck)}{shownTruck.State}";
            return shown == null ? null : $"e{shown.GetHashCode()}{shown.off}{StateOf(shown).text}{NameOf(shown)}{(shown is Dock d ? $"{d.Stopped}{d.Count > 0}{(d.open ? "" : d.Wanted)}" : "")}";
        }

        // ---------- Onde fica no ecrã ----------

        static float TallOf(Entity e) => e is Machine m ? m.bp.IsBooth ? 2.2f : 1.75f : e is Pump or Vat ? 1.9f : e is Crossover c ? c.Spans ? 0.65f + c.decks * FactoryGrid.DeckHeight : 0.6f : e is Bin or Turner ? 0.5f : e is Feeder ? 1.4f : e is SenseBox ? 1.6f : e is Gear n ? n.kind == GearKind.Sobras ? 2.1f : n.kind == GearKind.Sucata ? 1.3f : 2.5f : e is Inspector or GlassPlant or Checker or Sorter ? 1.7f : e is BufferRack r ? Mathf.Min(2.3f, r.size.height / 100f) : e is Shelf ? 3.3f : e is Oval ? 0.95f : e is Dock t ? t.open ? 0.5f : 2 : e is LiftStation ? 2.3f : 0.55f;

        Vector2 OnScreen(Vector3 p) => RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, p, game.rig.cam);
        bool InFront(Vector3 p) => game.rig.cam.WorldToViewportPoint(p).z > 0.1f;

        internal static (Vector3 low, Vector3 high) BoxOf(Entity e)
        {
            Vector3 low = Vector3.one * float.MaxValue, high = Vector3.one * float.MinValue;
            foreach (var c in e.cells) { var w = FactoryGrid.World(c); low = Vector3.Min(low, w); high = Vector3.Max(high, w); }
            // De um elevador só se vê, e só se marca, a parte do andar em que se está.
            if (e is LiftStation s) low.y = Mathf.Min(Game.I.ViewLevel, s.Levels - 1) * Lift.LevelHeight;
            return (low - new Vector3(0.5f, 0, 0.5f), new Vector3(high.x + 0.5f, low.y + TallOf(e), high.z + 0.5f));
        }

        Vector3 MiddleOf()
        {
            if (Belts is List<Belt> l)
            {
                if (beltAt != null && l.Contains(beltAt)) return FactoryGrid.World(beltAt.cell) + Vector3.up * BeltPath.Top;
                var sum = Vector3.zero;
                foreach (var b in l) sum += FactoryGrid.World(b.cell);
                return sum / l.Count + Vector3.up * BeltPath.Top;
            }
            if (shownSign != null) { var post = Zones.PostBox(shownSign); return post.foot + Vector3.up * (post.low.y + post.high.y) / 2; }
            if (shownZone != null) return new Vector3(shownZone.Rect.center.x - 0.5f, shownZone.level * Lift.LevelHeight, shownZone.Rect.center.y - 0.5f);
            if (shownTruck != null) return shownTruck.Position + Vector3.up;
            var (low, high) = BoxOf(shown);
            return (low + high) / 2;
        }

        /// <summary>Os botões acompanham a câmara, sem nunca saírem do ecrã.</summary>
        void PlaceRing()
        {
            if (ringKey == null || root.panel == null) return;
            var area = factoryUi.layout;
            if (float.IsNaN(area.width) || area.width < 10) return;
            var middle = MiddleOf();
            var p = InFront(middle) ? OnScreen(middle) : area.size / 2;
            // Os detalhes da máquina e a gaveta nunca ficam tapados pelos botões.
            float left = AboutOpen || BulkOpen ? 494 : DrawerOpen ? DrawerWide + 190 : 170, foot = Filed ? 420 : strip != Strip.None || DrawerOpen ? 320 : 228, high = 225;
            // Os losangos ocupam mais, e o nome fica por baixo deles.
            const float Half = GemRing + Gem.Wide / 2;
            (left, foot, high) = (left + 36, foot + 112, high + 36);
            // À altura do quadro do pedido, param antes dele.
            bool beside = BoardOn && Mathf.Max(p.y, high) < board.layout.yMax + Half + 8;
            float right = beside ? BoardRight + BoardWide + Half + 8 : Half + 20;
            ring.style.left = Mathf.Clamp(p.x, left, Mathf.Max(left, area.width - right));
            ring.style.top = Mathf.Clamp(p.y, high, Mathf.Max(high, area.height - foot));
        }

        // ---------- Contorno ----------

        readonly List<(Vector2[] points, bool closed, Color color)> outline = new List<(Vector2[], bool, Color)>();
        string contourKey;

        void DrawContour(MeshGenerationContext c)
        {
            var g = c.painter2D;
            g.lineWidth = 3;
            g.lineJoin = LineJoin.Round;
            g.lineCap = LineCap.Round;
            foreach (var (points, closed, color) in outline)
            {
                g.strokeColor = color;
                g.BeginPath();
                g.MoveTo(points[0]);
                for (int i = 1; i < points.Length; i++) g.LineTo(points[i]);
                if (closed) g.ClosePath();
                g.Stroke();
            }
        }

        void Around(Vector3[] corners, Color color)
        {
            var flat = new List<Vector2>();
            foreach (var p in corners) { if (!InFront(p)) return; flat.Add(OnScreen(p)); }
            // O contorno de fora dos pontos todos.
            flat.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var hull = new List<Vector2>();
            for (int way = 0; way < 2; way++)
            {
                int from = hull.Count;
                foreach (var p in flat)
                {
                    while (hull.Count >= from + 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0) hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count - 1);
                flat.Reverse();
            }
            if (hull.Count > 2) outline.Add((hull.ToArray(), true, color));
        }

        static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

        static Vector3[] Corners(Vector3 low, Vector3 high)
        {
            var all = new Vector3[8];
            for (int i = 0; i < 8; i++) all[i] = new Vector3((i & 1) == 0 ? low.x : high.x, (i & 2) == 0 ? low.y : high.y, (i & 4) == 0 ? low.z : high.z);
            return all;
        }

        /// <summary>Só as bordas de fora de um conjunto de células.</summary>
        void Edges(HashSet<Vector2Int> cells, float up, Color color)
        {
            foreach (var c in cells)
            {
                var w = FactoryGrid.World(c) + Vector3.up * up;
                // Numa subida o contorno inclina-se com ela. Ela ocupa duas alturas, mas só se desenha uma vez.
                var ramp = game.grid[c] is Belt { climb: not 0 } b ? b : null;
                if (ramp != null && ramp.cell != c) continue;
                Vector3 fwd = ramp != null ? Dir.World(ramp.ramp.dir) : Vector3.zero;
                Vector3 Lie(Vector3 p) => w + p + (ramp != null ? Vector3.up * ramp.ramp.At(Vector3.Dot(p, fwd) + 0.5f) : Vector3.zero);
                foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    if (cells.Contains(ramp == null ? c + d : Dir.From(d) == ramp.ramp.dir ? ramp.Ahead(ramp.ramp.dir) : Dir.From(d) == Dir.Opposite(ramp.ramp.dir) ? ramp.Behind(ramp.ramp.dir) : c + d)) continue;
                    Vector3 to = new Vector3(d.x, 0, d.y) * 0.5f, side = new Vector3(d.y, 0, d.x) * 0.5f, p0 = Lie(to - side), p1 = Lie(to + side);
                    if (InFront(p0) && InFront(p1)) outline.Add((new[] { OnScreen(p0), OnScreen(p1) }, false, color));
                }
            }
        }

        /// <summary>A linha à volta da chapa de uma placa.</summary>
        void TraceSign(MarkData m, Color color)
        {
            var (foot, turn, low, high) = Zones.PostBox(m);
            var all = Corners(low, high);
            for (int i = 0; i < 8; i++) all[i] = foot + turn * all[i];
            Around(all, color);
        }

        void Trace(Entity e, Color color)
        {
            if (e is Belt) Edges(new HashSet<Vector2Int> { ((Belt)e).cell }, BeltPath.Top, color);
            else { var (low, high) = BoxOf(e); Around(Corners(low, high), color); }
        }

        void TickCard()
        {
            if ((shown != null && shown.removed) || (shownTruck != null && !game.warehouse.trucks.Contains(shownTruck)) || (shownZone != null && !game.zones.all.Contains(shownZone)) || (shownSign != null && !game.zones.marks.Contains(shownSign))) ShowCard(null);
            PlaceRing();
            if (root.panel == null) return;
            var t = game.rig.cam.transform;
            var over = opened == Window.None && !PointerOverUi() ? game.build.Hovered : null;
            if (over != null && (over == shown || over.removed || game.build.Selected.Contains(over))) over = null;
            var sign = opened == Window.None && !PointerOverUi() && game.build.HoveredSign != shownSign ? game.build.HoveredSign : null;
            string key = $"{ringKey}{ovalExit?.GetHashCode()}{game.build.HoveredExit.exit?.GetHashCode()}{sign?.id}{over?.GetHashCode()}{t.position}{t.rotation}{factoryUi.layout.size}{game.grid.Version}{shownTruck?.Position}{shownTruck?.Body.u}";
            var many = Bulk && game.build.Selected.Count > 0 ? game.build.Selected : null;
            bool pieces = Bulk && game.build.ByPieces;
            // As peças andam: o contorno vai com elas.
            if (pieces) key += $"p{game.build.Loose.Count},{game.build.Stock.Count},{(game.simSpeed > 0 ? Time.frameCount : 0)}";
            if (many != null) key += $"m{many.Count}{many[0].GetHashCode()}{many[many.Count - 1].GetHashCode()}{game.ViewLevel}";
            if (key == contourKey) return;
            contourKey = key;
            outline.Clear();
            if (game.build.HoveredExit.exit != null && over != null) TraceExit(game.build.HoveredExit.exit, Color.white);
            else if (over != null) Trace(over, Color.white);
            if (sign != null) TraceSign(sign, Color.white);
            if (ringKey != null)
            {
                if (Belts is List<Belt> l) Edges(new HashSet<Vector2Int>(l.Select(b => b.cell)), BeltPath.Top, Yellow);
                else if (shownSign != null) TraceSign(shownSign, Yellow);
                else if (shownZone != null)
                {
                    var cells = new HashSet<Vector2Int>();
                    foreach (var p in shownZone.Rect.allPositionsWithin) cells.Add(FactoryGrid.On(shownZone.level, p));
                    Edges(cells, 0.04f, Yellow);
                }
                else if (shownTruck != null)
                {
                    var b = shownTruck.Body;
                    var u = new Vector3(b.u.x, 0, b.u.y);
                    var side = new Vector3(b.u.y, 0, -b.u.x);
                    var all = Corners(new Vector3(-b.h.x, b.y0, -b.h.y), new Vector3(b.h.x, b.y1, b.h.y));
                    for (int i = 0; i < 8; i++) all[i] = new Vector3(b.c.x, all[i].y, b.c.y) + side * all[i].x + u * all[i].z;
                    Around(all, Yellow);
                }
                else if (ovalExit?.body != null) TraceExit(ovalExit, Yellow);
                else Trace(shown, Yellow);
            }
            // Várias coisas escolhidas: cada uma que não é tapete fica com o contorno de quando se escolhe sozinha. Com centenas, chega a cor no chão.
            else if (many != null)
            {
                var solid = many.FindAll(e => e is not Belt && !e.removed && e.cells.Exists(c => FactoryGrid.Level(c) == game.ViewLevel));
                if (solid.Count <= MostTraced) foreach (var e in solid) Trace(e, Yellow);
            }
            else if (pieces) TracePieces();
            contour.MarkDirtyRepaint();
        }

        /// <summary>Um contorno em cada peça escolhida que se vê no ecrã.</summary>
        void TracePieces()
        {
            int level = game.ViewLevel, left = MostTraced * 2;
            bool Here(Vector3 p)
            {
                var v = game.rig.cam.WorldToViewportPoint(p);
                return v.z > 0.1f && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f && p.y < (level + 1) * Lift.LevelHeight;
            }
            foreach (var i in game.build.Loose)
            {
                if (!i.t || !i.t.gameObject.activeInHierarchy || !Here(i.t.position)) continue;
                if (left-- == 0) return;
                var box = i.Shape.Mesh.bounds;
                var all = Corners(box.min, box.max);
                for (int k = 0; k < 8; k++) all[k] = i.t.TransformPoint(all[k]);
                Around(all, Yellow);
            }
            foreach (var (load, seen) in game.build.Stock)
            {
                if (!load.t || seen.Length == 0 || !seen[0] || !Here(load.t.position)) continue;
                var box = seen[0].bounds;
                foreach (var r in seen) if (r) box.Encapsulate(r.bounds);
                Around(Corners(box.min, box.max), Yellow);
            }
        }

        const int MostTraced = 150;
        internal int Traced => outline.Count;

        /// <summary>Um triângulo vermelho por cima do que tem um problema.</summary>
        void TickMarks()
        {
            int n = 0;
            if (opened == Window.None && root.panel != null && game.build.Mode == BuildMode.Select)
                foreach (var p in problems)
                {
                    if (p.e == null || p.e.removed || p.e == shown || n >= 60 || FactoryGrid.Level(p.e.cells[0]) != game.ViewLevel || (p.e is Shelf && !game.storeRoom.Open)) continue;
                    var (low, high) = BoxOf(p.e);
                    var at = new Vector3((low.x + high.x) / 2, high.y + 0.35f, (low.z + high.z) / 2);
                    if (!InFront(at)) continue;
                    if (n >= marks.childCount)
                    {
                        var m = Ui.Box("mark");
                        m.Add(new Icon("warn", 30));
                        marks.Add(m);
                    }
                    var s = OnScreen(at);
                    (marks[n].style.left, marks[n].style.top, marks[n].style.display) = (s.x - 15, s.y - 15, DisplayStyle.Flex);
                    n++;
                }
            for (; n < marks.childCount; n++) marks[n].style.display = DisplayStyle.None;
        }

        // ---------- Etiqueta ao pé do rato ----------

        VisualElement tip;
        string tipKey;
        VisualElement overTip;
        float overTipSince;

        /// <summary>A explicação do botão em que o rato parou, ou null.</summary>
        string SayOfButton()
        {
            var e = Under();
            while (e != null && string.IsNullOrEmpty(e.tooltip)) e = e.parent;
            if (e != overTip) (overTip, overTipSince) = (e, Time.unscaledTime);
            return e != null && !Pressing && Time.unscaledTime - overTipSince > 0.35f ? e.tooltip : null;
        }

        /// <summary>As duas maneiras de pôr uma máquina de braço.</summary>
        string AsideTip => game.build.Aside ? "Ao lado do tapete: tira de um e põe no outro. E põe na linha" : "E põe ao lado do tapete";

        /// <summary>O preço e as teclas do que se tem na mão, ou o nome do que está debaixo do rato.</summary>
        (string price, string text, bool turn, bool esc, string bad) TipNow()
        {
            var b = game.build;
            string no = b.HoverText != "" ? b.HoverText : null, cost = b.Price > 0 ? Ui.Euro(b.Price) : null;
            string short_ = b.Price > 0 ? game.Tight(b.Price) : null;
            if (short_ != null) no ??= "Se comprares, pode faltar dinheiro. " + short_;
            switch (b.Mode)
            {
                case BuildMode.Belt: return (cost ?? Ui.Euro(Balance.BeltPrice(b.Kind)), (b.TubeLength > 1 ? $"{b.TubeLength * b.BeltWide} tapetes. " : b.Dragging ? "" : "Arrasta. ") + (b.Deck > 0 ? $"Altura {b.Deck}. " : "") + (b.Deck == 0 ? "E sobe" : b.Deck == FactoryGrid.Decks ? "Q desce" : "E sobe, Q desce"), false, true, no);
                case BuildMode.Machine: return (cost, b.Placing.IsAssembler ? "A peça 1 entra pela frente, a 2 pelo lado do braço" : b.Placing.IsBooth ? "Leva até 12 tubos de tinta, 3 de cada lado" : b.Placing.Winds ? "A empilhadora troca o rolo de fio por trás" : b.Placing.IsPlastic ? "A empilhadora enche o depósito por trás" : b.Placing.IsThrough ? "A areia entra por trás e a peça sai pela frente" : b.Placing.IsGlass ? b.Placing.UsesSecondOutlet ? "As peças saem ao lado, os restos em frente" : "As peças saem ao lado da mesa" : AsideTip, true, true, no);
                case BuildMode.Pump: return (cost, "Tinta " + Paints.Name(b.PumpInk).ToLower(), true, true, no);
                case BuildMode.Tube when b.Tubing == TubeTool.Apagar: return (null, no ?? "Clica numa célula do tubo. Com Shift apagas o percurso todo", false, true, null);
                case BuildMode.Tube when b.Tubing == TubeTool.Válvula: return (cost, "Clica num tubo. Num ramal troca a cor ou o destino", false, true, no);
                case BuildMode.Tube when b.Tubing == TubeTool.Mudar && b.TubeMoving == null: return (null, no ?? "Clica no tubo que queres mudar", false, true, null);
                case BuildMode.Tube:
                    return (cost ?? (b.TubeMoving != null || b.TubeLength > 1 ? "Grátis" : Ui.Euro(Tubes.Price(b.TubeKind))),
                        b.TubeLength > 1 ? $"{b.TubeLength} de {Balance.TubeReach[(int)b.TubeKind]} células" : "Arrasta da bomba até à cabine", false, true, no);
                case BuildMode.Turner: return (cost, "Roda a peça " + Turner.Names[b.TurnBy], true, true, no);
                case BuildMode.Inspector: return (cost, "No meio de uma linha", true, true, no);
                case BuildMode.Feeder: return ("Grátis", b.FeedCopy ? $"Cópia: {b.Feed.ToString().ToLower()}, {b.FeedRate} por minuto" : "Larga peças para o tapete à frente", true, true, no);
                case BuildMode.Cross: return (cost, b.CrossInHand == CrossKind.Elevador ? $"Altura {b.HopNow}. {(b.HopNow == 1 ? "E sobe" : b.HopNow == FactoryGrid.Decks ? "Q desce" : "E sobe, Q desce")}. O rato fica no tapete de baixo" : b.CrossInHand == CrossKind.Ponte ? "O rato fica no tapete de baixo" : "Põe-no onde os dois tapetes se cruzam", true, true, no);
                case BuildMode.Vat: return (cost, b.VatInHand == VatKind.Misturadora ? "As cores entram num lado, e a mistura sai no outro" : "Depois de o pores, escolhes a cor e ele enche-se", true, true, no);
                case BuildMode.Rack: return (cost, "O tapete dele fica no meio da tua linha. A caixa fica à esquerda", true, true, no);
                case BuildMode.Sorter: return (cost, "Entra por trás e sai pela esquerda, em frente ou pela direita", true, true, no);
                case BuildMode.Oval: return (cost, $"{b.OvalLong} células. {(b.OvalLong == Oval.Shortest ? "E aumenta" : b.OvalLong == Oval.Longest ? "Q encurta" : "E aumenta, Q encurta")}", true, true, no);
                case BuildMode.Load: return (cost, "Encosta-a ao tapete oval", true, true, no);
                case BuildMode.Sense: return (cost, Sense.OnBelt(b.SenseInHand) ? "Clica na célula do tapete onde o queres" : b.SenseInHand == SenseKind.Leitor ? "Basta um para a fábrica toda" : "Fica em qualquer sítio", true, true, no);
                case BuildMode.Gauge: return b.GaugeOff ? ("+" + Ui.Euro(Balance.GaugePrice), "Clica para tirar o ecrã", false, true, null) : (cost, "Clica na célula do tapete onde o queres", true, true, no);
                case BuildMode.Checker: return (cost, "Em frente vende, à esquerda vai para stock, à direita saem as erradas", true, true, no);
                case BuildMode.Plant: return (cost, b.PlantInHand == PlantKind.Secar ? "As peças saem pela outra ponta" : b.PlantInHand == PlantKind.Arrefecer ? "O vidro sai pela outra ponta" : "A empilhadora vem buscar a areia à frente", true, true, no);
                case BuildMode.Bin: return (cost, "As peças que entram desaparecem", true, true, no);
                case BuildMode.Gear: return (cost, b.GearInHand == GearKind.Sucata ? "O tapete acaba nele. A empilhadora vem por trás" : b.GearInHand is GearKind.Embalar or GearKind.EmbalarGrande ? "As peças entram por trás. A empilhadora vem buscar a palete pela direita" : "As sobras entram por trás e saem pela frente", true, true, no);
                case BuildMode.Lift: return (cost, "", true, true, no);
                case BuildMode.Shelf: return ("Grátis", "", true, true, no);
                case BuildMode.Dock: return (cost, "", true, true, no);
                case BuildMode.Move when b.Moving != null: return ("Grátis", b.AsideFits ? AsideTip : "", true, true, no);
                case BuildMode.Move: return (null, "Clica no que queres mover", false, true, null);
                case BuildMode.Delete: return (null, no ?? "Clica, ou arrasta por cima do que queres apagar", false, true, null);
                // As teclas estão à esquerda, em baixo.
                case BuildMode.Put: return (b.Line.copy && b.Price > 0 ? "Cópia " + cost : "Grátis", "", false, false, no);
                case BuildMode.Route: return (null, b.RouteErase ? "Arrasta por cima do que queres apagar" : "Arrasta por onde ela deve andar", false, true, no);
                case BuildMode.Power: return (null, b.ZoneReady ? "" : "Arrasta por cima do que queres ligar ou desligar", false, true, no);
                case BuildMode.Store: return (null, b.ZoneReady ? "" : "Arrasta por cima da linha que queres guardar", false, true, no);
                case BuildMode.Floor:
                {
                    int each = Balance.Floors[b.Laying].price;
                    if (b.Zone is not RectInt r) return (each > 0 ? Ui.Euro(each) : "Grátis", each > 0 ? "por célula. Arrasta no chão" : "Arrasta no chão", false, true, no);
                    int n = game.floors.Changes(game.ViewLevel, r, b.Laying);
                    return (n > 0 ? each > 0 ? Ui.Euro(n * each) : "Grátis" : null, n > 0 ? CellsText(n) : "Já tem este chão", false, false, no);
                }
                case BuildMode.Space:
                    if (b.Offer is not Land.Offer o || o.cells.Count == 0) return (null, b.ZoneReady ? "" : b.SpaceBack ? "Arrasta por cima do que queres tirar" : "Arrasta a área nova, encostada", false, true, no ?? b.Offer?.no);
                    return (b.SpaceBack ? null : Ui.Euro(o.price), CellsText(o.cells.Count), false, false, no ?? o.no);
                case BuildMode.Mark:
                    if (b.Marking == MarkTool.Apagar) return (null, no == null ? "Clica na marcação que queres apagar" : "Apagar", false, true, null);
                    if (b.Marking == MarkTool.Zona) return (Ui.Euro(Balance.ZonePrice), b.Zone is RectInt r ? $"{r.width} × {r.height}" : "Arrasta no chão", false, true, no);
                    if (b.Marking == MarkTool.Faixa) return (cost ?? Ui.Euro(Balance.StripePrice), b.Dragging ? "" : "Arrasta a direito", false, true, no);
                    return (cost, "", true, true, no);
            }
            if (no != null) return (null, no, false, false, null);
            if (b.HoveredSign != null && b.HoveredSign != shownSign) return ("Placa", "Clica para mudar o texto", false, false, null);
            if (b.Hovered == null || b.Hovered == shown && b.HoveredExit.exit == null || b.Selected.Contains(b.Hovered)) return default;
            if (b.HoveredExit.exit is Oval.Exit way) return (b.HoveredExit.oval.NameOf(way), way.Chosen ? "Clica para mudar o que sai por aqui" : "Clica para escolher o material", false, false, null);
            var state = StateOf(b.Hovered);
            string why = b.Hovered.off ? "Desligado" : state.kind == "ok" ? b.Hovered is Shelf ? state.text : "" : state.text;
            return (NameOf(b.Hovered), why, false, false, null);
        }

        void TickTip()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            string button = mouse == null || root.panel == null ? null : SayOfButton();
            var now = button != null ? (null, button, false, false, null) : game.workshop.IsOpen || opened != Window.None || MenuOpen || mouse == null || root.panel == null || PointerOverUi() ? default : TipNow();
            // Em cima de um tapete, a máquina fica no lugar dele.
            if (button == null && now.Item5 == null && game.build.Replaces > 0) now.Item2 = game.build.Replaces == 1 ? "Substitui o tapete" : $"Substitui {game.build.Replaces} tapetes";
            string key = now == default ? null : $"{now}{InHand}";
            if (key != tipKey)
            {
                tipKey = key;
                tip.Clear();
                tip.style.display = key != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (key == null) return;
                void Key(string k, string say)
                {
                    tip.Add(Ui.Text(k, "kbd"));
                    if (say == null) return;
                    var l = Ui.Text(say, "tip-text");
                    l.style.flexShrink = 0;
                    tip.Add(l);
                }
                if (button == null && InHand is string hand)
                {
                    var l = Ui.Text(hand, "tip-text", "tip-name");
                    l.style.unityFontStyleAndWeight = FontStyle.Bold;
                    l.style.flexShrink = 0;
                    tip.Add(l);
                }
                if (!string.IsNullOrEmpty(now.price)) tip.Add(Ui.Text(now.price, "tip-price"));
                // O porquê de não caber conta mais do que a explicação: as duas juntas não cabem numa linha.
                if (!string.IsNullOrEmpty(now.text) && (now.bad == null || InHand == null)) tip.Add(Ui.Text(now.text, "tip-text"));
                if (now.bad != null) tip.Add(Ui.Text(now.bad, "tip-bad"));
                if (now.turn) Key("R", "roda");
                if (now.esc) Key("Esc", null);
            }
            if (key == null) return;
            var m = mouse.position.ReadValue();
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(m.x, Screen.height - m.y));
            var area = root.layout;
            float wide = float.IsNaN(tip.layout.width) ? 200 : tip.layout.width, tall = float.IsNaN(tip.layout.height) ? 30 : tip.layout.height;
            tip.style.left = Mathf.Max(12, Mathf.Min(p.x + 20, area.width - wide - 12));
            // Nos botões de baixo fica por cima do rato, para não os tapar.
            tip.style.top = button != null && p.y > area.height / 2 ? p.y - tall - 14 : Mathf.Min(p.y + 24, area.height - 60);
        }
    }

    /// <summary>Um botão em losango: o ícone na metade de cima e o nome na de baixo. O que está debaixo do rato fica a amarelo.</summary>
    internal sealed class Gem : Button
    {
        /// <summary>De ponta a ponta.</summary>
        public const float Wide = 112;
        static readonly Color Top = new Color32(0x31, 0x35, 0x3B, 0xE0), Low = new Color32(0x1B, 0x1E, 0x23, 0xF5), Rim = new Color32(0x6A, 0x70, 0x78, 0xFF);
        readonly Label say;
        readonly bool on;
        bool hover;

        public Gem(string icon, string text, Action click, bool on) : base(click)
        {
            this.on = on;
            (this.text, focusable) = ("", false);
            style.position = Position.Absolute;
            style.width = style.height = Wide;
            style.backgroundColor = Color.clear;
            Hud.Border(this, 0, Color.clear);
            style.marginLeft = style.marginRight = style.marginTop = style.marginBottom = 0;
            style.paddingLeft = style.paddingRight = style.paddingTop = style.paddingBottom = 0;
            var pic = new Icon(icon, 26) { over = new Color(Top.r, Top.g, Top.b) };
            (pic.style.position, pic.style.left, pic.style.top) = (Position.Absolute, Wide / 2 - 13, Wide * 0.235f);
            pic.style.color = Hud.Words;
            Add(pic);
            say = Ui.Text(text);
            say.pickingMode = PickingMode.Ignore;
            (say.style.position, say.style.left, say.style.right, say.style.top) = (Position.Absolute, 0, 0, Wide * 0.51f);
            (say.style.fontSize, say.style.unityTextAlign, say.style.unityFontStyleAndWeight) = (17, TextAnchor.UpperCenter, FontStyle.Bold);
            Add(say);
            generateVisualContent += Draw;
            RegisterCallback<PointerEnterEvent>(_ => { hover = true; Paint(); });
            RegisterCallback<PointerLeaveEvent>(_ => { hover = false; Paint(); });
            Paint();
        }

        bool Lit => hover || on;

        void Paint()
        {
            say.style.color = Lit ? Hud.Panel : Hud.Words;
            MarkDirtyRepaint();
        }

        /// <summary>Os cantos vazios à volta do losango deixam passar o clique para o vizinho.</summary>
        public override bool ContainsPoint(Vector2 p) => Mathf.Abs(p.x - Wide / 2) + Mathf.Abs(p.y - Wide / 2) <= Wide / 2;

        static readonly Vector2[] shape = Shape();
        static Vector2[] Shape()
        {
            // Os bicos são redondos: um quarto de círculo em cada um.
            const float R = 11, C = Wide / 2, Far = C - 2 - R * 1.41421f;
            var all = new List<Vector2>();
            for (int k = 0; k < 4; k++)
                for (int i = 0; i <= 8; i++)
                {
                    float mid = (k * 90 - 90) * Mathf.Deg2Rad, a = mid + (i / 8f - 0.5f) * Mathf.PI / 2;
                    all.Add(new Vector2(C + Mathf.Cos(mid) * Far + Mathf.Cos(a) * R, C + Mathf.Sin(mid) * Far + Mathf.Sin(a) * R));
                }
            return all.ToArray();
        }

        void Draw(MeshGenerationContext c)
        {
            var g = c.painter2D;
            const float Split = Wide * 0.49f;
            void Half(bool top, Color ink)
            {
                g.fillColor = ink;
                g.BeginPath();
                bool begun = false;
                void To(Vector2 p) { if (begun) g.LineTo(p); else g.MoveTo(p); begun = true; }
                for (int i = 0; i < shape.Length; i++)
                {
                    Vector2 a = shape[i], b = shape[(i + 1) % shape.Length];
                    if (a.y < Split == top) To(a);
                    if (a.y < Split != b.y < Split) To(Vector2.Lerp(a, b, (Split - a.y) / (b.y - a.y)));
                }
                g.ClosePath();
                g.Fill();
            }
            Half(true, Top);
            Half(false, Lit ? Hud.Gold : Low);
            g.strokeColor = Lit ? Hud.Gold : Rim;
            g.lineWidth = Lit ? 3 : 1.5f;
            g.lineJoin = LineJoin.Round;
            g.BeginPath();
            g.MoveTo(shape[0]);
            for (int i = 1; i < shape.Length; i++) g.LineTo(shape[i]);
            g.ClosePath();
            g.Stroke();
        }
    }
}
