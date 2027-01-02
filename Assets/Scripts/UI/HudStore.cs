using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// O Armazém: a fila com o que há, as estantes, as entradas e as empilhadoras, e o painel à esquerda de uma estante, de uma empilhadora ou de um pulmão.
    /// O aspeto e os nomes são os do desenho "Armazém" do documento "Factory: páginas e funcionalidades".
    /// </summary>
    public sealed partial class Hud
    {
        static readonly string[] StoreTabs = { "O que há", "Estantes", "Entradas", "Empilhadoras" }, StoreIcons = { "list", "shelf", "box", "fork" };
        /// <summary>0 é o que há, 1 as estantes, 2 as entradas e 3 as empilhadoras.</summary>
        int storeTab;
        /// <summary>0 mostra tudo, 1 só o material e 2 só as peças.</summary>
        int storeSees, storePage, truckPick = Forklift.Small;
        string storePick;
        Dock dockPick;

        /// <summary>Com o Armazém aberto, as estantes ficam à vista.</summary>
        public bool StoreShows => strip == Strip.Store;

        int StoreTabInHand => game.build.Mode switch { BuildMode.Shelf or BuildMode.Rack => 1, BuildMode.Dock => 2, BuildMode.Route => 3, _ => storeTab };

        /// <summary>O que se escolhe na fila fica logo na mão, e a fila continua aberta até o rato sair dela.</summary>
        void Hold(Strip on, Action pick)
        {
            pick();
            if (strip != on) OpenStrip(on, false);
            else RefreshStrip();
        }

        /// <summary>Uma coisa guardada: um material nas estantes, ou peças num pulmão ou na estante da montagem.</summary>
        sealed class Kept
        {
            public string id, name, title, where;
            public Func<VisualElement> pic;
            public int has, room, coming;
            public RawKind? raw;
            public Entity at;
            public bool endless, low;
        }

        List<Kept> AllKept()
        {
            var w = game.warehouse;
            var all = new List<Kept>();
            foreach (var g in w.shelves.Where(s => !s.endless).GroupBy(s => s.kind))
            {
                var k = g.Key;
                int has = g.Sum(s => s.Count);
                string used = w.docks.FindAll(d => !d.open && d.Wanted == k) is { Count: > 0 } d ? "Vai para a " + string.Join(" e a ", d.Select(o => w.NameOf(o))) : "Nenhuma entrada usa este material";
                all.Add(new Kept { id = "kept-" + k, name = KeptName(k), title = Capital(RawLoad.Name(k)), pic = () => thumbs.Raw(k), has = has, room = g.Count() * Shelf.Capacity, coming = w.Outside(k), raw = k, at = g.OrderBy(s => s.Count).First(), low = has < Warehouse.LoadSize, where = used });
            }
            // O que vem a caminho ou espera no pátio, sem estante para onde ir.
            foreach (var k in w.yard.OnTheWay().Select(o => o.kind).Distinct())
                if (!w.HasShelf(k)) all.Add(new Kept { id = "kept-" + k, name = KeptName(k), title = Capital(RawLoad.Name(k)), pic = () => thumbs.Raw(k), coming = w.Outside(k), raw = k, low = true, where = "Falta uma estante para este material" });
            foreach (var s in w.shelves.Where(s => s.endless).GroupBy(s => s.kind.substance).Select(g => g.First()))
                all.Add(new Kept { id = "kept-endless-" + s.kind.substance, name = s.kind.substance.ToString(), title = NameOf(s), pic = () => thumbs.Load(s.kind), raw = s.kind, at = s, endless = true, where = "Dá qualquer forma deste material" });
            var racks = game.grid.entities.OfType<BufferRack>().ToList();
            for (int i = 0; i < racks.Count; i++)
            {
                var r = racks[i];
                foreach (var (name, count, pic) in PiecesIn(new List<Entity> { r }).Take(4))
                    all.Add(new Kept { id = $"kept-rack-{i}-{all.Count}", name = name, title = name, pic = pic, has = Mathf.Min(count, r.Kept), room = r.Room, at = r, where = "No " + NameOf(r).ToLower() });
            }
            foreach (var (part, count, shape) in game.shelf.All())
                all.Add(new Kept { id = "kept-part-" + part, name = part, title = part, pic = () => thumbs.Made("guardada" + ShapeText.Of(shape).GetHashCode(), "", shape), has = count, room = count, where = "Na estante da montagem, à espera das outras" });
            return all.Where(k => storeSees == 0 || k.raw != null == (storeSees == 1)).OrderBy(k => k.low ? 0 : k.endless ? 2 : 1).ToList();
        }

        /// <summary>O nome que cabe num cartão: o material e a forma.</summary>
        static string KeptName(RawKind k) => k.substance == Substance.Areia ? "Areia" : $"{k.substance}, {RawLoad.FormName(k.form, k.substance).ToLower()}";

        void StoreFile()
        {
            var build = game.build;
            var w = game.warehouse;
            float wide = FileWide;
            if (!(wide > 100)) wide = 1560;
            stripBox.style.width = wide;
            int fits = CardsIn(wide);
            var slip = new Slip("store-about", wide);
            stripBox.Add(slip.box);

            // Ver o armazém por dentro também com a fila fechada.
            var see = Choice("store-view", game.StoreOpen, () => { ToggleStore(); RefreshStrip(); }, Glassy, Inset, D(84), D(28), D(12));
            see.tooltip = game.StoreOpen ? "As estantes ficam sempre à vista. Clica para só as veres com o Armazém aberto" : "Deixa as estantes sempre à vista";
            see.Add(new Icon("eye", D(44)));
            void Tabs(int count)
            {
                int last = Mathf.Max(0, Mathf.CeilToInt(count / (float)fits) - 1);
                storePage = Mathf.Clamp(storePage, 0, last);
                FileTabs("store-tab-", StoreTabs, StoreIcons, storeTab, GripStore, (storePage, last, to => { storePage = to; RefreshStrip(); }), see);
            }

            if (storeTab == 0)
            {
                var all = AllKept();
                var now = all.Find(k => k.id == storePick) ?? (all.Count > 0 ? all[0] : null);
                if (now == null)
                {
                    slip.Tell(storeSees == 2 ? "Não há peças guardadas" : "Ainda não há nada nas estantes");
                    slip.Tell(storeSees == 2 ? "As peças guardam-se num pulmão, a meio da linha." : "Põe uma estante e encomenda o material para ela.", Words);
                }
                else
                {
                    slip.Tell(now.title);
                    string has = now.endless ? "Nunca acaba" : now.has == 1 ? "1 guardada" : $"{now.has} guardadas";
                    var l = slip.Tell(now.coming > 0 && !now.endless ? $"{has}, <color=#6FB1FF>mais {now.coming} a caminho</color>" : has);
                    l.name = "kept-has";
                    slip.Tell(now.where);
                }
                var sees = slip.Choices("Mostrar");
                foreach (var (i, text) in new[] { (0, "Tudo"), (1, "Material"), (2, "Peças") })
                    slip.Pick(sees, "store-sees-" + i, text, storeSees == i, () => { (storeSees, storePage, storePick) = (i, 0, null); RefreshStrip(); });
                if (now?.at != null) slip.Do("store-go", now.at is BufferRack ? "full" : "shelf", now.at is BufferRack ? "Ver pulmão" : "Ver estante", () => { var e = now.at; CloseStrip(); GoTo(e); }, false);
                if (now == null || now.raw != null && !now.endless) slip.Do("rail-material", "truck", "Encomendar", () => { if (now?.raw is RawKind k) Pick(k); Open(Window.Material); });
                Tabs(all.Count);
                var row = FileRow("store-cards");
                foreach (var k in all.Skip(storePage * fits).Take(fits))
                {
                    var c = FileCard(row, k.id, k.name, k.endless ? "Sem fim" : k.room == 0 ? $"{k.coming} lá fora" : $"{k.has} de {k.room}", k.pic(), k == now, () => { storePick = k.id; RefreshStrip(); }, k.title, k.low ? Wrong : (Color?)null, k.low);
                    if (!k.endless) CardBar(c, k.room == 0 ? 0 : k.has / (float)k.room, k.room == 0 ? 0 : k.coming / (float)k.room, k.low);
                }
                if (all.Count == 0) FileCard(row, "kept-none", "Pôr estante", null, new Icon("plus", 44), false, () => GripStore(1), Costs("Pôr estante", "Grátis"));
            }
            else if (storeTab == 1)
            {
                bool rack = build.Mode == BuildMode.Rack, held = rack || build.Mode == BuildMode.Shelf;
                if (rack)
                {
                    var s = build.RackInHand;
                    slip.Tell($"Pulmão, {Ui.Euro(BufferRack.Price(s))}");
                    slip.Tell("Guarda peças a meio da linha.");
                    slip.Tell($"Leva {BufferRack.CountOf(s, PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira)))} cubos. {Takes(s.CellsLong, s.CellsWide)}");
                    void Sizes(string title, string id, int[] of, int at, Func<int, RackSize> with, int more = 0)
                    {
                        var to = slip.Choices(title);
                        for (int i = 0; i < of.Length; i++)
                        {
                            int n = of[i];
                            slip.Pick(to, id + i, (n + more).ToString(), n == at, () => Hold(Strip.Store, () => build.StartRack(with(n))), 30);
                        }
                    }
                    Sizes("Comprimento, em cm", "rack-length-", RackSize.Lengths, s.length, n => new RackSize(n, s.width, s.height), 100);
                    Sizes("Largura", "rack-width-", RackSize.Widths, s.width, n => new RackSize(s.length, n, s.height));
                    Sizes("Altura", "rack-height-", RackSize.Heights, s.height, n => new RackSize(s.length, s.width, n));
                }
                else
                {
                    var m = Picked.substance;
                    slip.Tell("Estante de " + m.ToString().ToLower());
                    slip.Tell(m == Substance.Areia ? $"Leva {Shelf.Capacity} caixas de areia." : m == Substance.Vidro ? $"Leva {Shelf.Capacity} chapas de vidro." : m == Substance.Plástico ? $"Leva {Shelf.Capacity} sacos de grão, para o forno de plástico." : $"Leva {Shelf.Capacity} peças de uma só forma.");
                    slip.Tell("Precisa de um corredor à frente, para a empilhadora.");
                    if (!Warehouse.Single(m))
                    {
                        var forms = slip.Choices("Forma");
                        foreach (var (f, i) in Warehouse.FormsOf(m).Select((f, i) => (f, i)))
                            slip.Pick(forms, "shelf-form-" + i, RawLoad.FormName(f, m), Picked.form == f, () => Hold(Strip.Store, () => { Pick(new RawKind(f, m)); if (build.Mode != BuildMode.Shelf) build.SetMode(BuildMode.Shelf); }));
                    }
                }
                slip.Do("store-put", "plus", "Pôr no chão", () => { if (!held) build.SetMode(BuildMode.Shelf); CloseStrip(); });
                Tabs(0);
                var row = FileRow("store-cards");
                foreach (var (m, i) in Warehouse.Materials.Select((m, i) => (m, i)))
                {
                    bool on = !rack && Picked.substance == m;
                    FileCard(row, "shelf-material-" + i, m.ToString(), null, thumbs.Near(() => thumbs.Rack(Warehouse.Kind(lastForm, m))), on, () =>
                    {
                        if (on && build.Mode == BuildMode.Shelf) CloseStrip();
                        else Hold(Strip.Store, () => { PickMaterial(m); if (build.Mode != BuildMode.Shelf) build.SetMode(BuildMode.Shelf); });
                    }, Costs("Estante de " + m.ToString().ToLower(), "Grátis"));
                }
                FileCard(row, "store-rack", "Pulmão", null, thumbs.Near(thumbs.Buffer), rack, () =>
                {
                    if (rack) CloseStrip(); else Hold(Strip.Store, () => build.StartRack(build.RackInHand));
                }, Costs("Pulmão", "desde " + Ui.Euro(BufferRack.Price(new RackSize(RackSize.Lengths[0], RackSize.Widths[0], RackSize.Heights[0])))) + ". Guarda peças a meio da linha");
            }
            else if (storeTab == 2)
            {
                var docks = w.docks.FindAll(d => !d.open);
                if (dockPick != null && (dockPick.removed || build.Mode == BuildMode.Dock)) dockPick = null;
                if (dockPick is Dock d)
                {
                    var state = StateOf(d);
                    slip.Tell(w.NameOf(d));
                    slip.Tell("Recebe " + RawLoad.Name(d.Wanted) + ".");
                    slip.Tell(state.text, state.kind == "ok" ? Fine : state.kind == "no" ? Wrong : Gold);
                    slip.Do("entry-go", "eye", "Ver no chão", () => { var e = dockPick; CloseStrip(); GoTo(e); }, false);
                    slip.Do("entry-open", "box", "Abrir", () => ShowEntry(dockPick));
                }
                else
                {
                    slip.Tell("É por aqui que o material passa para a linha");
                    slip.Tell("A empilhadora traz as cargas da estante até à mesa.");
                    slip.Tell("Precisa de um corredor atrás e de um tapete à saída.");
                    slip.Do("store-put", "plus", "Pôr no chão", () => { if (build.Mode != BuildMode.Dock) build.SetMode(BuildMode.Dock); CloseStrip(); });
                }
                Tabs(docks.Count + 1);
                var row = FileRow("store-cards");
                for (int i = storePage * fits; i < Mathf.Min(docks.Count + 1, (storePage + 1) * fits); i++)
                {
                    if (i == docks.Count)
                    {
                        FileCard(row, "mode-dock", "Nova entrada", null, thumbs.Near(thumbs.Dock), dockPick == null, () =>
                        {
                            if (build.Mode == BuildMode.Dock) CloseStrip(); else Hold(Strip.Store, () => { dockPick = null; build.SetMode(BuildMode.Dock); });
                        }, Costs("Nova entrada", Ui.Euro(Dock.Price)));
                        continue;
                    }
                    var e = docks[i];
                    bool bad = StateOf(e).kind == "no";
                    FileCard(row, "entry-card-" + i, w.NameOf(e), KeptName(e.Wanted), thumbs.Raw(e.Wanted), dockPick == e, () =>
                    {
                        if (build.Mode != BuildMode.Select) build.SetMode(BuildMode.Select);
                        dockPick = e;
                        RefreshStrip();
                    }, StateOf(e).text, bad ? Wrong : (Color?)null, bad);
                }
            }
            else
            {
                int have = w.trucks.Count;
                truckPick = Mathf.Clamp(truckPick, 0, Forklift.Types - 1);
                int same = w.trucks.Count(f => f.type == truckPick);
                slip.Tell(Capital(Forklift.NameOf(truckPick).Replace("Empilhadora ", "")));
                slip.Tell(Forklift.TextOf(truckPick));
                slip.Tell($"Tens {have} de {Warehouse.MaxTrucks} empilhadoras, {same} deste tipo");
                slip.Do("floor-routes", "route", "Trajeto", () => Take(() => build.StartRoute(0, false)), false, true, "Desenha no chão por onde cada empilhadora anda");
                slip.Do("forklift-add-" + truckPick, "plus", "Juntar à fábrica", () => { game.AddForklift(truckPick); RefreshStrip(); }, true, have < Warehouse.MaxTrucks, have < Warehouse.MaxTrucks ? null : $"Já tens as {Warehouse.MaxTrucks} empilhadoras");
                Tabs(0);
                var row = FileRow("store-cards");
                for (int i = 0; i < Forklift.Types; i++)
                {
                    int type = (i + Forklift.Small) % Forklift.Types;
                    FileCard(row, "truck-type-" + type, Capital(Forklift.NameOf(type).Replace("Empilhadora ", "")), null, thumbs.Near(() => thumbs.Truck(type)), truckPick == type, () => { truckPick = type; RefreshStrip(); }, Costs(Forklift.NameOf(type), Free(Forklift.Price)));
                }
            }
        }

        void GripStore(int tab)
        {
            var build = game.build;
            (storeTab, storePage) = (tab, 0);
            Hold(Strip.Store, () =>
            {
                if (tab == 1 && build.Mode is not (BuildMode.Shelf or BuildMode.Rack)) build.SetMode(BuildMode.Shelf);
                else if (tab == 2 && build.Mode != BuildMode.Dock) { dockPick = null; build.SetMode(BuildMode.Dock); }
                else if (tab is 0 or 3 && build.Mode != BuildMode.Select) build.SetMode(BuildMode.Select);
            });
            if (tab is 0 or 3) pinned = true;
        }

        /// <summary>O que obriga a refazer a fila com ela aberta: chegou material, uma entrada mudou de estado, há outra empilhadora.</summary>
        string StoreKey()
        {
            var w = game.warehouse;
            if (storeTab == 0) return string.Join(" ", AllKept().Select(k => $"{k.id}{k.has}/{k.room}+{k.coming}"));
            if (storeTab == 2) return string.Join(" ", w.docks.Where(d => !d.open).Select(d => $"{d.Wanted}{StateOf(d).text}"));
            return w.trucks.Count.ToString();
        }

        // ---------- Os painéis ----------

        void ShelfPanel(Shelf s)
        {
            var w = game.warehouse;
            string used() => s.endless ? "Dá qualquer forma deste material." : w.docks.FindAll(d => !d.open && d.Wanted == s.kind) is { Count: > 0 } d ? $"Vai para a {string.Join(" e a ", d.Select(o => w.NameOf(o)))}." : "Nenhuma entrada usa este material.";
            Head(s.endless ? NameOf(s) : Capital(RawLoad.Name(s.kind)), () => StateOf(s) is var st && st.kind == "ok" && !s.endless ? ("ok", "check", s.Count == 0 ? "Vazia" : "Tem material") : st, "");
            if (!s.endless)
            {
                Amount(thumbs.Raw(s.kind), () => s.Count, () => Shelf.Capacity);
                PanelSay(() => used() + (w.Outside(s.kind) is int n && n > 0 ? $" Vêm {n} a caminho." : ""));
                var all = new List<(string, string, bool, Action)>();
                for (int n = 0; n <= Shelf.Capacity; n += Warehouse.LoadSize)
                {
                    int nn = n;
                    all.Add(("least-" + n, n == 0 ? "Não" : n.ToString(), game.Restock ? s.least == n : n == 0, () =>
                    {
                        if (!game.Restock) { Toast("Precisa da Reposição automática, que se compra em Mais, Melhorias.", true); return; }
                        game.SetLeast(s, nn);
                        RefreshBulk(true);
                    }));
                }
                PanelChoices("Encomenda sozinha quando houver menos de", all.ToArray());
                if (!game.Restock) PanelSay(() => "Precisa da Reposição automática, das Melhorias.", Faint, 5);
                PanelDoing(("shelf-order", "truck", "Encomendar", null, () => { Pick(s.kind); Open(Window.Material); }), ("shelf-move", "move", "Mover", null, () => game.build.StartMove(s, true)), ("shelf-delete", "trash", "Apagar", Stop, () => Remove(s)));
            }
            else
            {
                PanelSay(used);
                PanelDoing(("shelf-move", "move", "Mover", null, () => game.build.StartMove(s, true)));
            }
        }

        void TruckPanel(Forklift f)
        {
            var w = game.warehouse;
            Head(w.NameOf(f), () => StateOf(f).kind == "ok" ? ("ok", "check", "A trabalhar") : StateOf(f), "");
            PanelSay(() => f.State + ".", Words);
            PanelSay(() => f.track.Any ? "Anda pelo trajeto que desenhaste." : "Anda livre, pelo caminho mais curto.", Faint, 4);
            int at = w.trucks.IndexOf(f);
            var route = ("truck-route", "route", "Trajeto", (Color?)null, (Action)(() => game.build.StartRoute(at, false)));
            var drop = ("truck-delete", "trash", "Tirar", (Color?)Stop, (Action)(() => RemoveShown()));
            if (f.Drivable) PanelDoing(("truck-drive", "wheel", "Conduzir", Gold, () => { ShowTruck(null); game.DriveForklift(f); }), route, drop);
            else PanelDoing(route, drop);
        }

        void RackPanel(BufferRack r)
        {
            Head(NameOf(r), () => StateOf(r), "");
            Amount(null, () => r.Kept, () => r.Room);
            PanelChoices("O que faz às peças", BufferRack.Modes.Select((name, i) => ("rack-mode-" + i, name, (int)r.Mode == i, (Action)(() => { r.Set((RackMode)i); RefreshBulk(true); }))).ToArray());
            PanelSay(() => r.Mode switch
            {
                RackMode.Guardar => "Guarda as peças do tipo da primeira, até encher. As outras seguem em frente.",
                RackMode.Devolver => "Devolve o que tem, uma a uma. O que chega segue em frente.",
                _ => "Guarda quando a linha à frente está parada e devolve quando há lugar. Só um tipo de peça de cada vez."
            });
            PanelDoing(("rack-power", r.shut ? "play" : "pause", r.shut ? "Ligar" : "Desligar", null, () => { game.SwitchThings(new[] { r }, r.shut); RefreshRing(true); }), ("rack-move", "move", "Mover", null, () => game.build.StartMove(r, true)), ("rack-delete", "trash", "Apagar", Stop, () => Remove(r)));
        }
    }
}
