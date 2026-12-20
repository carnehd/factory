using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O que se pode fazer ao que está selecionado: agrupar e mudar tapetes, ligar, mover, guardar e apagar.</summary>
    public sealed partial class Hud
    {
        static string Count(int n, string one, string many) => n == 0 ? null : n == 1 ? "1 " + one : n + " " + many;

        static string ContentsOf(List<Entity> l) => string.Join(", ", new[]
        {
            Count(l.Count(e => e is Belt), "tapete", "tapetes"), Count(l.Count(e => e is Machine), "máquina", "máquinas"), Count(l.Count(e => e is LiftStation), "elevador", "elevadores"),
            Count(l.Count(e => e is Shelf), "estante", "estantes"), Count(l.Count(e => e is Dock), "entrada", "entradas")
        }.Where(t => t != null));

        static string Pace(float speed) => speed.ToString("0.0", Pt) + " células/s";
        static readonly System.Globalization.CultureInfo Pt = new System.Globalization.CultureInfo("pt-PT");

        /// <summary>Os níveis de um tapete com a velocidade de cada um. Com tipos misturados não há uma só velocidade para mostrar.</summary>
        static string[] LevelNames(ConveyorKind? kind)
        {
            var all = new string[Balance.BeltLevels];
            for (int i = 0; i < all.Length; i++) all[i] = $"Nível {i + 1}" + (kind is ConveyorKind k ? ": " + Pace(Balance.BeltSpeed(k, i)) : "");
            return all;
        }

        /// <summary>Os tipos, com o preço de cada célula.</summary>
        static string[] KindNames()
        {
            var all = new string[Conveyor.Names.Length];
            for (int i = 0; i < all.Length; i++) all[i] = $"{Conveyor.Names[i]} {Ui.Euro(Balance.BeltPrice((ConveyorKind)i))}";
            return all;
        }

        void SelectionOptions()
        {
            var build = game.build;
            var things = build.Selected;
            var belts = things.OfType<Belt>().ToList();
            var group = build.SelectedGroup;

            var top = Ui.Box("row", "floor-line");
            var about = Ui.Box("grow", "floor-about");
            about.Add(Ui.Text(group != null ? "Grupo de tapetes" : "Selecionado", "value"));
            about.Add(Ui.Text(ContentsOf(things), "muted", "wrap"));
            top.Add(about);
            var last = top;
            if (belts.Count > 0)
            {
                // Se parte destes tapetes já tem grupo, o nome dele é a primeira sugestão.
                var old = belts.Select(b => game.groups.Of(b)).Where(g => g != null).Distinct().ToList();
                top.Add(Ui.Text("Nome", "option-name"));
                var name = new TextField { maxLength = Groups.NameLength, value = group?.name ?? (old.Count == 1 ? old[0].name : game.groups.NewName()) };
                name.name = "group-name";
                name.AddToClassList("mark-field");
                top.Add(name);
                if (group == null)
                {
                    void Make()
                    {
                        var made = game.GroupBelts(belts, name.value);
                        Toast($"{made.name}: {Count(game.groups.Members(made).Count, "tapete", "tapetes")}. Clica num deles para escolher o grupo todo.", false);
                        build.SelectGroup(made);
                    }
                    name.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) Make(); }, TrickleDown.TrickleDown);
                    var make = Ui.Button("Agrupar", Make, "primary", "floor-pay");
                    make.name = "group-make";
                    top.Add(make);
                }
                else
                {
                    name.RegisterCallback<FocusOutEvent>(_ => { game.RenameGroup(group, name.value); name.SetValueWithoutNotify(group.name); });
                    name.RegisterCallback<DetachFromPanelEvent>(_ => game.RenameGroup(group, name.value));
                    var split = Ui.Button("Desfazer grupo", () => { game.BreakGroup(group); RefreshOptions(); }, "white");
                    split.name = "group-break";
                    top.Add(split);
                }
            }
            options.Add(top);
            if (belts.Count > 0) BeltDetails(options, optionLive, belts);
            if (build.Armed) about.Add(Ui.Text("Carrega outra vez para apagar. O dinheiro é devolvido.", "muted", "wrap"));
            else if (things.Exists(e => !Lines.Keeps(e))) about.Add(Ui.Text("As estantes e as entradas movem-se uma a uma.", "muted", "wrap"));

            if (belts.Count > 0)
            {
                void Choices(string label, string id, IReadOnlyList<string> texts, Func<Belt, int> now, Action<int> pick)
                {
                    var row = Ui.Box("row", "option-row");
                    row.Add(Ui.Text(label, "option-name"));
                    for (int i = 0; i < texts.Count; i++)
                    {
                        int ii = i;
                        var b = Ui.Button(texts[i], () => { pick(ii); RefreshOptions(); }, "small");
                        b.name = id + i;
                        // Misturados, não fica nenhum marcado.
                        b.EnableInClassList("on", belts.TrueForAll(t => now(t) == ii));
                        row.Add(b);
                    }
                    options.Add(row);
                    last = row;
                }
                Choices("Tipo", "group-kind-", KindNames(), b => (int)b.kind, i => game.ChangeBelts(belts, (ConveyorKind)i, null));
                Choices("Nível", "group-level-", LevelNames(belts.TrueForAll(b => b.kind == belts[0].kind) ? belts[0].kind : (ConveyorKind?)null), b => b.level, i => game.ChangeBelts(belts, null, null, i));
                PaceRow(last, optionLive, belts);
                options.Add(ToughRow(belts));
                var corners = new List<string> { "Curva" };
                corners.AddRange(Factory.Corner.Names);
                Choices("Cantos", "group-corner-", corners, b => (int)b.corner, i => game.ChangeBelts(belts, null, (CornerKind)i));
            }

            // Tudo na última linha, para a barra tapar pouco da fábrica.
            if (belts.Count > 0) last.Add(Ui.Box("grow"));
            void Act(string id, string icon, string text, Action click, string colour)
            {
                var b = Ui.IconButton(icon, text, click, 15, colour);
                if (belts.Count > 0) b.AddToClassList("small");
                b.name = "select-" + id;
                last.Add(b);
            }
            if (belts.Exists(b => b.broken > 0)) Act("repair", "check", "Reparar", () => { game.RepairBelts(belts); RefreshOptions(); }, "primary");
            else if (belts.Exists(b => b.wear > 0.005f)) Act("care", "gear", "Manutenção", () => { game.CareBelts(belts); RefreshOptions(); }, "white");
            var powered = things.FindAll(Lines.Keeps);
            if (powered.Count > 0)
            {
                bool on = powered.TrueForAll(e => e.off);
                Act("power", on ? "play" : "pause", on ? "Ligar" : "Desligar", () => { game.SwitchThings(powered, on); RefreshOptions(); }, "white");
                Act("store", "box", "Guardar", () => build.StoreSelected(false), "white");
                Act("move", "move", "Mover", () => build.StoreSelected(true), "blue");
            }
            int gone = things.Count(e => e.Removable);
            if (gone > 0) Act("delete", "trash", build.Armed ? $"Apagar {gone}?" : "Apagar", build.RemoveSelected, "red");
            var drop = Ui.IconButton("x", null, build.Drop, 15, "white");
            drop.name = "select-drop";
            drop.tooltip = "Largar";
            top.Add(drop);
        }

        /// <summary>Os grupos, na lista dos tapetes da janela "Na fábrica".</summary>
        void GroupRows(ScrollView list)
        {
            for (int i = 0; i < game.groups.all.Count; i++)
            {
                var g = game.groups.all[i];
                var belts = game.groups.Members(g);
                // Um grupo todo numa linha guardada não está na fábrica.
                if (belts.Count == 0) continue;
                bool same = belts.TrueForAll(b => b.kind == belts[0].kind), level = belts.TrueForAll(b => b.level == belts[0].level);
                var r = Row(Pic(thumbs.Belt(belts[0].kind), null, "small-pic"), false, null);
                r.Add(Names(g.name, $"{Count(belts.Count, "célula", "células")}, {(same ? Conveyor.Names[(int)belts[0].kind].ToLower() : "vários tipos")}, {(level ? $"nível {belts[0].level + 1}" : "vários níveis")}{(same && level ? ", " + Pace(belts[0].Speed) : "")}"));
                r.Add(Ui.Box("grow"));
                var pick = Ui.IconButton("gear", "Definições", () => { Open(Window.None); game.build.SeeGroup(g); }, 18, "blue");
                pick.name = "group-see-" + i;
                r.Add(Inner(pick));
                list.Add(r);
            }
        }
    }
}
