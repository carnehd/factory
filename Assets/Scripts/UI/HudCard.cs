using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Cartão que se abre ao clicar numa coisa da fábrica, com o que ela está a fazer e o que se pode mudar.</summary>
    public sealed partial class Hud
    {
        VisualElement card, bracket;
        Entity shown;
        /// <summary>O que tem o cartão aberto, ou null.</summary>
        public Entity Shown => shown;

        void BuildCard()
        {
            bracket = Ui.Box("bracket");
            bracket.generateVisualContent += DrawBracket;
            factoryUi.Add(bracket);
            card = Ui.Box("panel", "info-card");
            factoryUi.Add(card);
            bracket.style.display = card.style.display = DisplayStyle.None;
        }

        static void DrawBracket(MeshGenerationContext c)
        {
            var g = c.painter2D;
            var r = c.visualElement.contentRect;
            float s = Mathf.Min(34, Mathf.Min(r.width, r.height) * 0.35f), k = s * 0.45f;
            g.lineWidth = 6;
            g.lineCap = LineCap.Round;
            g.strokeColor = new Color(1, 0.765f, 0.122f);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? 3 : r.width - 3, y = i < 2 ? 3 : r.height - 3, dx = i % 2 == 0 ? 1 : -1, dy = i < 2 ? 1 : -1;
                g.BeginPath();
                g.MoveTo(new Vector2(x, y + dy * s));
                g.LineTo(new Vector2(x, y + dy * k));
                g.QuadraticCurveTo(new Vector2(x, y), new Vector2(x + dx * k, y));
                g.LineTo(new Vector2(x + dx * s, y));
                g.Stroke();
            }
        }

        // ---------- Nomes e estado ----------

        /// <summary>Nome da máquina. Havendo várias iguais, levam um número.</summary>
        string NameOf(Machine m)
        {
            int n = 0, at = 0;
            foreach (var e in game.grid.entities) if (e is Machine o && o.bp.id == m.bp.id) { n++; if (o == m) at = n; }
            return n > 1 ? $"{m.bp.name} {at}" : m.bp.name;
        }

        static string NameOf(Shelf s) => "Estante de " + RawLoad.Name(s.kind);

        static (string kind, string icon, string text) StateOf(Machine m) =>
            m.off ? ("hm", "pause", "Desligada")
            : m.Core.Problem != null ? ("no", "warn", "As peças não juntam")
            : m.Core.Blocked ? ("no", "warn", m.Refused != null ? "O tapete não serve" : "Saída tapada")
            : m.Core.Waiting ? ("hm", "pause", "Falta a peça 2")
            : m.Core.Empty ? ("hm", "pause", "À espera de peças")
            : ("ok", "play", "A trabalhar");

        static (string kind, string icon, string text) StateOf(LiftStation l) =>
            l.off ? ("hm", "pause", "Desligado") : l.Blocked >= 0 ? ("no", "warn", $"Falta tapete no nível {l.Blocked + 1}") : l.Carrying > 0 ? ("ok", "play", "A trabalhar") : ("hm", "pause", "À espera de peças");

        (string kind, string icon, string text) StateOf(Dock d)
        {
            var w = game.warehouse;
            return d.off ? ("hm", "pause", "Desligada")
                : d.Stopped ? ("no", "pause", "Parada no botão de stop")
                : !w.Reaches(d) ? ("no", "warn", "A empilhadora não passa")
                : game.grid[d.OutCell] == null ? ("no", "warn", "Falta um tapete à saída")
                : d.Count > 0 ? ("ok", "play", "A trabalhar")
                : !w.HasShelf(d.Wanted) ? ("no", "warn", "Falta uma estante")
                : w.Stored(d.Wanted) == 0 ? ("no", "warn", "Acabou o material")
                : ("hm", "pause", "À espera da empilhadora");
        }

        static VisualElement StateChip(List<Action> live, Func<(string kind, string icon, string text)> state) =>
            LiveBox(live, () => state().text, () => { var (kind, icon, text) = state(); return Ui.Chip(kind, icon, text); }, "row");

        /// <summary>Peças por minuto a trabalhar sem parar, com o material que está na linha.</summary>
        string RateOf(MachineBlueprint bp)
        {
            var m = game.warehouse.Wanted.substance;
            if (bp.IsFurnace) m = Substance.Areia; else if (m == Substance.Areia) m = Substance.Vidro;
            return $"até {Mathf.Max(1, Mathf.FloorToInt(60 / bp.CycleTime(m)))} por minuto";
        }

        static string StepsOf(MachineBlueprint bp) => bp.steps.Count == 0 ? "Sem ferramentas" : string.Join(", ", bp.steps.ConvertAll(Workshop.Describe));

        /// <summary>As entradas que recebem este material, ou null.</summary>
        string UsedBy(RawKind k)
        {
            var docks = game.warehouse.docks;
            var all = docks.FindAll(d => d.Wanted == k);
            return all.Count == 0 ? null : docks.Count == 1 ? "em uso" : (all.Count == 1 ? "entrada " : "entradas ") + string.Join(", ", all.ConvertAll(d => docks.IndexOf(d) + 1));
        }

        void Remove(Entity e)
        {
            int back = e.Refund;
            game.RemoveEntity(e);
            ShowCard(null);
            if (back > 0) Toast($"Apagado. Recebes {Ui.Euro(back)}.", false);
        }

        // ---------- Cartão ----------

        /// <summary>Abre o cartão desta coisa. Null fecha-o.</summary>
        public void ShowCard(Entity e)
        {
            if (e != null && (e.removed || opened != Window.None)) e = null;
            if (e != null) game.build.Drop();
            shown = e;
            cardLive.Clear();
            card.Clear();
            bracket.style.display = card.style.display = e != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (e == null) return;
            if (MenuOpen) ShowMenu(false);
            card.style.visibility = Visibility.Hidden;

            var head = Ui.Box("row", "between", "card-head");
            string title = e switch { Machine m => NameOf(m), Shelf s => NameOf(s), Dock d => game.warehouse.NameOf(d), LiftStation l => l.Title, Belt b => "Tapete: " + Conveyor.Names[(int)b.kind].ToLower(), _ => "" };
            head.Add(Ui.Text(title, "title", "wrap", "grow"));
            var close = Ui.IconButton("x", null, () => ShowCard(null), 15, "square", "plain");
            close.name = "card-close";
            head.Add(close);
            card.Add(head);
            Describe(card, cardLive, e, false);
            card.Add(Actions(e, true));
        }

        /// <summary>O que se sabe de uma coisa: serve para o cartão e para a janela "Na fábrica".</summary>
        void Describe(VisualElement to, List<Action> live, Entity e, bool full)
        {
            switch (e)
            {
                case Machine m:
                    to.Add(StateChip(live, () => StateOf(m)));
                    to.Add(LiveFact(live, "Velocidade", () => RateOf(m.bp)));
                    to.Add(LiveFact(live, "Peças feitas", () => m.Made.ToString()));
                    to.Add(Ui.Fact("Valor", Ui.Euro(m.Refund)));
                    to.Add(Ui.Text(StepsOf(m.bp), "muted", "wrap", "steps-text"));
                    to.Add(LiveText(live, () => m.Core.Problem != null ? "Não juntou: " + m.Core.Problem : m.Core.Blocked ? m.Refused is string no ? $"O tapete da saída não serve: {no}." : "Liga um tapete à saída." : "", "warning", "wrap"));
                    break;
                case Shelf s:
                    to.Add(LiveBox(live, () => s.Count.ToString(), () => Ui.Bar(s.Count / (float)Shelf.Capacity)));
                    to.Add(LiveFact(live, "Guardado", () => $"{s.Count} de {Shelf.Capacity}"));
                    to.Add(LiveFact(live, "A chegar", () => game.warehouse.Outside(s.kind).ToString()));
                    to.Add(LiveFact(live, "Na linha", () => UsedBy(s.kind) ?? "não"));
                    if (game.Restock) Minimum(to, live, s, full);
                    break;
                case Dock d:
                    to.Add(StateChip(live, () => StateOf(d)));
                    to.Add(LiveFact(live, "Recebe", () => RawLoad.Name(d.Wanted)));
                    to.Add(LiveFact(live, "Na mesa", () => d.Count == 1 ? "1 peça" : d.Count + " peças"));
                    to.Add(LiveFact(live, "Nas estantes", () => game.warehouse.Stored(d.Wanted).ToString()));
                    to.Add(Ui.Text("Material", "section", "wrap"));
                    var pick = Ui.Box("row", "entry-kinds");
                    var kinds = new List<RawKind>();
                    foreach (var s in game.warehouse.shelves) if (!kinds.Contains(s.kind)) kinds.Add(s.kind);
                    for (int i = 0; i < kinds.Count; i++)
                    {
                        var k = kinds[i];
                        var b = Ui.Button(Capital(RawLoad.Name(k)), () => { game.SetRaw(k, d); if (full) Rebuild(); else ShowCard(d); }, "small");
                        b.name = "entry-kind-" + i;
                        b.EnableInClassList("on", d.Wanted == k);
                        pick.Add(b);
                    }
                    var more = Ui.Button("Outro...", () => ShowEntry(d), "small");
                    more.name = "entry-other";
                    pick.Add(more);
                    to.Add(pick);
                    break;
                case LiftStation l:
                    to.Add(StateChip(live, () => StateOf(l)));
                    if (full) to.Add(LiveFact(live, "Leva agora", () => l.Carrying == 1 ? "1 peça" : l.Carrying + " peças"));
                    to.Add(Ui.Text("Para onde vai o que entra em cada nível", "section", "wrap"));
                    for (int f = l.Levels - 1; f >= 0; f--)
                    {
                        int ff = f;
                        var choices = l.Choices(f);
                        if (choices.Count == 0) continue;
                        var row = Ui.Box("row", "route");
                        row.Add(Ui.Text("Nível " + (f + 1), "muted", "route-name"));
                        void Add(string text, int target)
                        {
                            var b = Ui.Button(text, () => { game.SetRoute(l, ff, target); if (full) Rebuild(); else ShowCard(l); }, "small");
                            b.name = $"route-{ff}-{target}";
                            b.EnableInClassList("on", l.Route(ff) == target);
                            row.Add(b);
                        }
                        foreach (int o in choices) Add((o + 1).ToString(), o);
                        Add("Fechada", -1);
                        to.Add(row);
                    }
                    break;
                case Belt b:
                    DescribeBelt(to, live, b);
                    break;
            }
        }

        /// <summary>O mínimo de uma estante, para a reposição automática.</summary>
        void Minimum(VisualElement to, List<Action> live, Shelf s, bool full)
        {
            to.Add(Ui.Text("Repor quando houver menos de", "section", "wrap"));
            var row = Ui.Box("row", "route", "least");
            for (int n = 0; n <= Shelf.Capacity; n += Warehouse.LoadSize)
            {
                int nn = n;
                var b = Ui.Button(n == 0 ? "Não" : n.ToString(), () => { game.SetLeast(s, nn); if (full) Rebuild(); else ShowCard(s); }, "small");
                b.name = "least-" + n;
                b.EnableInClassList("on", s.least == n);
                row.Add(b);
            }
            to.Add(row);
            var same = game.warehouse.shelves.FindAll(o => o.kind == s.kind);
            if (same.Count > 1) to.Add(LiveText(live, () => $"As {same.Count} estantes iguais somam {game.warehouse.Least(s.kind)}.", "muted", "wrap"));
        }

        VisualElement Actions(Entity e, bool details)
        {
            var box = Ui.Box("action-grid");
            void Add(string name, string icon, string text, Action click, params string[] classes)
            {
                var b = Ui.IconButton(icon, text, click, 17, classes);
                b.name = "card-" + name;
                box.Add(b);
            }
            if (e is Machine m) Add("edit", "pen", "Editar", () => game.OpenWorkshop(m.bp), "blue");
            if (e is Shelf s)
            {
                Add("order", "truck", "Encomendar", () => { Pick(s.kind); Open(Window.Material); }, "primary");
                // Com várias entradas, escolhe-se qual na janela do material.
                Add("use", "check", "Usar na linha", () => { Pick(s.kind); if (game.warehouse.docks.Count > 1) Open(Window.Material); else game.SetRaw(s.kind); }, "blue");
            }
            if (e is Dock n)
            {
                Add("settings", "gear", "Definições", () => ShowEntry(n), "primary");
                Add("halt", n.Stopped ? "play" : "pause", n.Stopped ? "Arrancar" : "Parar", () => { game.HaltEntry(n, !n.Stopped); if (details) ShowCard(n); else Rebuild(); }, "blue");
            }
            if (e is Belt down && down.broken > 0) Add("repair", "check", "Reparar", () => { game.RepairBelts(new[] { down }); ShowCard(down); }, "primary");
            if (e is Belt piece) Add("setup", "gear", "Definições", () => game.build.SelectPiece(piece), "blue");
            if (e is Belt belt) Add("kind", "pen", "Mudar tipo", () => { game.build.Kind = belt.kind; game.build.Corner = belt.corner; game.build.BeltLevel = belt.level; game.build.SetMode(BuildMode.Belt); }, "blue");
            if (e is Belt whole) Add("line", "box", "Linha toda", () => game.build.SelectLine(whole));
            else Add("move", "move", "Mover", () => game.build.StartMove(e, true));
            if (details && !(e is Belt)) Add("details", "eye", "Detalhes", () => ShowPlaced(e));
            if (!details) Add("see", "eye", "Ver no sítio", () => See(e));
            if (e.Removable) Add("delete", "trash", "Apagar", () => Remove(e), "red");
            return box;
        }

        /// <summary>Leva a câmara até uma coisa e abre o cartão dela.</summary>
        void See(Entity e)
        {
            Open(Window.None);
            if (!(e is LiftStation)) game.ShowLevel(FactoryGrid.Level(e.cells[0]));
            game.rig.LookAt(FactoryGrid.World(e.cells[0]), 17);
            ShowCard(e);
        }

        static float TallOf(Entity e) => e is Machine ? 1.75f : e is Shelf ? 3.3f : e is Dock ? 2 : e is LiftStation l ? (l.Levels - 1) * Lift.LevelHeight + 2 : 0.55f;

        /// <summary>O cartão e a moldura amarela acompanham a câmara.</summary>
        void TickCard()
        {
            if (shown == null) return;
            if (shown.removed) { ShowCard(null); return; }
            if (card.panel == null || float.IsNaN(card.layout.height)) return;
            Vector3 low = Vector3.one * float.MaxValue, high = Vector3.one * float.MinValue;
            foreach (var c in shown.cells) { var w = FactoryGrid.World(c); low = Vector3.Min(low, w); high = Vector3.Max(high, w); }
            low -= new Vector3(0.5f, 0, 0.5f);
            high = new Vector3(high.x + 0.5f, low.y + TallOf(shown), high.z + 0.5f);
            Vector2 a = Vector2.one * float.MaxValue, b = Vector2.one * float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var p = RuntimePanelUtils.CameraTransformWorldToPanel(card.panel, new Vector3((i & 1) == 0 ? low.x : high.x, (i & 2) == 0 ? low.y : high.y, (i & 4) == 0 ? low.z : high.z), game.rig.cam);
                a = Vector2.Min(a, p);
                b = Vector2.Max(b, p);
            }
            a -= Vector2.one * 8;
            b += Vector2.one * 8;
            bracket.style.left = a.x;
            bracket.style.top = a.y;
            bracket.style.width = b.x - a.x;
            bracket.style.height = b.y - a.y;

            // À direita da coisa ou, se não couber antes do cartão do pedido, à esquerda dela.
            var area = factoryUi.layout;
            float wide = card.layout.width, tall = card.layout.height, maxX = area.width - 320 - wide, x = b.x + 18;
            if (x > maxX) x = a.x - 18 - wide;
            card.style.left = Mathf.Clamp(x, 166, Mathf.Max(166, maxX));
            card.style.top = Mathf.Clamp((a.y + b.y - tall) / 2, 113, Mathf.Max(113, area.height - 250 - tall));
            card.style.visibility = Visibility.Visible;
        }
    }
}
