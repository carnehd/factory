using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// O Espaço: a fila para aumentar a fábrica, mudar o chão, fazer zonas e pintar marcas, o que aparece em baixo enquanto se escolhe a área, e o painel de uma zona.
    /// O aspeto e os nomes são os do desenho "Espaço" do documento "Factory: páginas e funcionalidades".
    /// </summary>
    public sealed partial class Hud
    {
        static readonly string[] SpaceTabs = { "Aumentar", "Chão", "Zonas", "Marcas" }, SpaceIcons = { "plus", "floor", "flag", "pen" };
        /// <summary>0 é aumentar, 1 o chão, 2 as zonas e 3 as marcas.</summary>
        int spaceTab;
        /// <summary>0 é a fábrica, 1 as estantes, e a partir de 2 o nível.</summary>
        int spacePick;
        ZoneData zonePick;

        int SpaceTabInHand => game.build.Mode switch { BuildMode.Space => 0, BuildMode.Floor => 1, BuildMode.Mark when game.build.Marking == MarkTool.Zona => 2, BuildMode.Mark => 3, _ => spaceTab };

        /// <summary>O desenho das placas de um nível: a de cima a amarelo.</summary>
        static VisualElement Decks(int level, bool shut)
        {
            var e = Ui.Box();
            (e.style.position, e.style.left, e.style.right, e.style.top, e.style.bottom) = (Position.Absolute, 0, 0, 0, 0);
            e.generateVisualContent += c =>
            {
                var g = c.painter2D;
                float w = e.contentRect.width, x = w / 2, h = 13, far = w * 0.36f, step = 9, low = e.contentRect.height - 20;
                for (int i = 0; i < level; i++)
                {
                    float y = low - i * step;
                    bool top = i == level - 1;
                    void Face(Color ink, float dy)
                    {
                        g.fillColor = ink;
                        g.BeginPath();
                        g.MoveTo(new Vector2(x, y - h + dy));
                        g.LineTo(new Vector2(x + far, y + dy));
                        g.LineTo(new Vector2(x, y + h + dy));
                        g.LineTo(new Vector2(x - far, y + dy));
                        g.ClosePath();
                        g.Fill();
                    }
                    Face(top ? new Color32(0xB8, 0x89, 0x0E, 255) : new Color32(0x5E, 0x63, 0x6A, 255), 4);
                    Face(top ? shut ? new Color32(0xC9, 0xA0, 0x34, 255) : Gold : new Color32(0x9A, 0x9F, 0xA6, 255), 0);
                }
            };
            return e;
        }

        /// <summary>Um losango com a cor da zona.</summary>
        static VisualElement ZoneMark(Color ink)
        {
            var e = Ui.Box();
            (e.style.position, e.style.left, e.style.right, e.style.top, e.style.bottom) = (Position.Absolute, 0, 0, 0, 0);
            e.generateVisualContent += c =>
            {
                var g = c.painter2D;
                float x = e.contentRect.width / 2, y = e.contentRect.height / 2 + 2, far = x * 0.8f, h = far * 0.5f;
                g.BeginPath();
                g.MoveTo(new Vector2(x, y - h));
                g.LineTo(new Vector2(x + far, y));
                g.LineTo(new Vector2(x, y + h));
                g.LineTo(new Vector2(x - far, y));
                g.ClosePath();
                g.fillColor = new Color(ink.r, ink.g, ink.b, 0.4f);
                g.Fill();
                (g.strokeColor, g.lineWidth) = (ink, 2.5f);
                g.Stroke();
            };
            return e;
        }

        static string CellsText(int n) => n == 1 ? "1 célula" : n + " células";

        void SpaceFile()
        {
            var build = game.build;
            float wide = FileWide;
            if (!(wide > 100)) wide = 1560;
            stripBox.style.width = wide;
            var slip = new Slip("space-about", wide);
            stripBox.Add(slip.box);
            void Tabs() => FileTabs("space-tab-", SpaceTabs, SpaceIcons, spaceTab, GripSpace);

            if (spaceTab == 0)
            {
                int levels = FactoryGrid.Levels, most = Factory.Lift.MaxLevels;
                spacePick = Mathf.Clamp(spacePick, 0, Mathf.Min(levels, most - 1) + 1);
                int level = Mathf.Max(0, spacePick - 1);
                bool store = spacePick == 1, made = level < levels;
                int next = Balance.NextCell(level, FactoryGrid.Paid(level)), cells = made ? FactoryGrid.Paid(level) : 0;
                slip.Tell(store ? "Zona das estantes" : level == 0 ? "Fábrica" : "Nível " + (level + 1));
                slip.Tell(store ? "O armazém, do lado de lá da parede. A área nova tem de encostar." : level == 0 ? $"O chão da fábrica tem {CellsText(cells)}. A área nova tem de encostar." : made ? "Precisa de fábrica por baixo. A área nova tem de encostar." : "Precisa de fábrica por baixo. Começa com 3 × 3 células ou mais.");
                slip.Tell(level == 0 ? $"A próxima célula custa {Ui.Euro(next)}. Quanto maior a fábrica, mais cara." : $"Cada célula custa {Ui.Euro(next)}. O preço é fixo.");
                if (level > 0 && made) slip.Do("space-drop-level", "trash", "Remover andar", () => Take(() => build.StartDrop(level)), false);
                if (made) slip.Do("space-less", "minus", "Diminuir", () => Take(() => build.StartSpace(level, true, store)), false, true, "Só onde não há nada em cima. O dinheiro não volta");
                slip.Do("space-more", "plus", "Aumentar", () => Take(() => build.StartSpace(level, false, store)));
                Tabs();
                var row = FileRow("space-cards");
                // Num nível que ainda não se pode comprar, o que falta fica à vista.
                void Card(int at, string id, string name, string under, VisualElement pic, bool shut = false) =>
                    FileCard(row, id, name, shut ? under : null, pic, spacePick == at, () => { if (shut) { Toast(under + ".", true); return; } spacePick = at; RefreshStrip(); }, shut ? null : Costs(name, under), null, false, shut);
                Card(0, "space-factory", "Fábrica", Ui.Euro(Balance.NextCell(0, FactoryGrid.Paid(0))) + " por célula", thumbs.Near(thumbs.Space));
                Card(1, "space-store", "Estantes", Ui.Euro(Balance.NextCell(0, FactoryGrid.Paid(0))) + " por célula", thumbs.Near(() => thumbs.Rack(new RawKind(RawForm.Rolo, Substance.Madeira))));
                for (int l = 1; l < most; l++) Card(l + 1, "space-level-" + l, "Nível " + (l + 1), l > levels ? "Falta o nível " + l : Ui.Euro(Balance.NextCell(l, FactoryGrid.Paid(l))) + " por célula", Decks(l + 1, l > levels), l > levels);
            }
            else if (spaceTab == 1)
            {
                var rule = Balance.Floors[build.Laying];
                slip.Tell($"{FloorFinish.All[build.Laying].name}, {(rule.price == 0 ? "grátis" : Ui.Euro(rule.price) + " por célula")}");
                slip.Tell(rule.Now != null ? rule.Now + "." : rule.later == null ? "Sem vantagens." : "Por agora só muda o aspeto.");
                slip.Tell(rule.later != null ? "Mais à frente no jogo: " + char.ToLower(rule.later[0]) + rule.later.Substring(1) + "." : "Pinta-se por baixo das máquinas, sem as tirar.");
                slip.Do("floor-put", "pen", "Pintar uma área", () => { if (build.Mode != BuildMode.Floor) build.SetMode(BuildMode.Floor); CloseStrip(); });
                Tabs();
                var row = FileRow("space-cards");
                for (int i = 0; i < FloorFinish.All.Length; i++)
                {
                    int ii = i;
                    bool on = build.Laying == i;
                    var pic = thumbs.Near(() => thumbs.Floor(ii));
                    pic.AddToClassList("full");
                    FileCard(row, "floor-" + i, ShortFloors[i], null, pic, on, () =>
                    {
                        if (on && build.Mode == BuildMode.Floor) { CloseStrip(); return; }
                        Hold(Strip.Space, () =>
                        {
                            build.Laying = ii;
                            // Com um retângulo já desenhado, muda-se de chão sem o perder.
                            if (build.Mode == BuildMode.Floor) RefreshOptions(); else build.SetMode(BuildMode.Floor);
                        });
                    }, Costs(FloorFinish.All[i].name, Balance.Floors[i].price == 0 ? "grátis" : Ui.Euro(Balance.Floors[i].price) + " por célula"));
                }
            }
            else if (spaceTab == 2)
            {
                var all = game.zones.all;
                if (zonePick != null && (!all.Contains(zonePick) || build.Mode == BuildMode.Mark)) zonePick = null;
                if (zonePick is ZoneData z)
                {
                    int machines = game.grid.entities.Count(e => e is Machine && z.Has(e.cells[0]));
                    slip.Tell(z.name);
                    slip.Tell($"Hoje: {(z.today.made == 1 ? "1 peça" : z.today.made + " peças")} e {Ui.Euro((int)Math.Round(z.today.light))} de luz");
                    slip.Tell(machines == 0 ? "Sem máquinas" : machines == 1 ? "1 máquina" : machines + " máquinas");
                    slip.Do("zone-go", "flag", "Ver zona", () => { var to = zonePick; CloseStrip(); GoTo(to); });
                }
                else
                {
                    slip.Tell("Uma zona junta tudo o que está nela");
                    slip.Tell("Tem nome, cor e contas só dela. Desliga-se e muda-se de sítio de uma vez.");
                    slip.Tell("Arrasta-se no chão, por cima das máquinas.");
                    slip.Do("zone-put", "plus", "Nova zona", () => { if (build.Mode != BuildMode.Mark || build.Marking != MarkTool.Zona) build.StartMark(MarkTool.Zona); CloseStrip(); });
                }
                Tabs();
                var row = FileRow("space-cards");
                for (int i = 0; i < Mathf.Min(all.Count, CardsIn(wide) - 1); i++)
                {
                    var o = all[i];
                    FileCard(row, "zone-card-" + i, o.name, $"{o.size.x} × {o.size.y}", ZoneMark(Pal.Get(Zones.Colors[o.color].pal)), zonePick == o, () =>
                    {
                        if (build.Mode != BuildMode.Select) build.SetMode(BuildMode.Select);
                        zonePick = o;
                        RefreshStrip();
                    }, o.name);
                }
                var plus = new Icon("plus", 40);
                plus.style.color = Gold;
                FileCard(row, "mark-zona", "Nova zona", null, plus, zonePick == null, () =>
                {
                    if (build.Mode == BuildMode.Mark && build.Marking == MarkTool.Zona) CloseStrip(); else Hold(Strip.Space, () => { zonePick = null; build.StartMark(MarkTool.Zona); });
                }, Costs("Nova zona", Ui.Euro(Balance.ZonePrice)));
            }
            else
            {
                var tool = build.Marking == MarkTool.Zona ? MarkTool.Faixa : build.Marking;
                bool number = build.MarkSymbol < 10;
                if (tool == MarkTool.Apagar)
                {
                    slip.Tell("Apagar marcas");
                    slip.Tell("Um clique em cada uma. Não devolve o dinheiro.");
                }
                else
                {
                    slip.Tell(tool switch { MarkTool.Faixa => "Faixa", MarkTool.Seta => "Seta", MarkTool.Placa => "Placa de pé", _ => number ? "Número" : "Símbolo" });
                    slip.Tell(tool switch { MarkTool.Faixa => "Pinta-se a arrastar, a direito.", MarkTool.Placa => "Fica no canto de uma célula, com o texto dos dois lados.", _ => "Um clique pinta, R roda." });
                    var colours = slip.Choices("Cor");
                    slip.Colours(colours, "mark-color-", build.MarkColor, c => Hold(Strip.Space, () => { build.MarkColor = c; if (build.Mode != BuildMode.Mark) build.StartMark(tool); }));
                    if (tool == MarkTool.Faixa)
                    {
                        var styles = slip.Choices("Estilo");
                        for (int i = 0; i < Zones.Styles.Length; i++)
                        {
                            int s = i;
                            slip.Pick(styles, "mark-style-" + i, Zones.Styles[i], build.MarkStyle == i, () => Hold(Strip.Space, () => { build.MarkStyle = s; if (build.Mode != BuildMode.Mark) build.StartMark(tool); }));
                        }
                    }
                    else if (tool == MarkTool.Simbolo)
                    {
                        var which = slip.Choices(number ? "Qual número" : "Qual símbolo");
                        for (int i = number ? 0 : 10; i < (number ? 10 : Zones.Symbols.Length); i++)
                        {
                            int s = i;
                            slip.Pick(which, "mark-symbol-" + i, number ? Zones.Symbols[i] : null, build.MarkSymbol == i, () => Hold(Strip.Space, () => { build.MarkSymbol = s; if (build.Mode != BuildMode.Mark) build.StartMark(tool); }), 30, Zones.SymbolName(i), number ? null : Zones.Symbols[i]);
                        }
                    }
                    else if (tool == MarkTool.Placa)
                    {
                        var words = slip.Choices("Texto");
                        var text = new TextField { name = "mark-text", maxLength = Zones.NameLength, value = build.MarkText };
                        text.AddToClassList("mark-field");
                        text.style.height = 30;
                        text.RegisterValueChangedCallback(e => build.MarkText = e.newValue);
                        text.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) { text.Blur(); CloseStrip(); } }, TrickleDown.TrickleDown);
                        words.Add(text);
                    }
                }
                slip.Do("mark-put", tool == MarkTool.Apagar ? "trash" : tool == MarkTool.Placa ? "plus" : "pen", tool == MarkTool.Apagar ? "Escolher no chão" : tool == MarkTool.Placa ? "Pôr no chão" : "Pintar no chão", () => { if (build.Mode != BuildMode.Mark) build.StartMark(tool); CloseStrip(); });
                Tabs();
                var row = FileRow("space-cards");
                void Card(string id, MarkTool t, string name, string under, string icon, bool on, Action before = null)
                {
                    var pic = new Icon(icon, 50);
                    pic.style.color = t == MarkTool.Apagar ? Wrong : Pal.Get(Zones.Colors[build.MarkColor].pal);
                    FileCard(row, id, name, null, pic, on, () =>
                    {
                        if (on && build.Mode == BuildMode.Mark) { CloseStrip(); return; }
                        Hold(Strip.Space, () => { before?.Invoke(); build.StartMark(t); });
                    }, Costs(name, under));
                }
                Card("mark-faixa", MarkTool.Faixa, "Faixa", Ui.Euro(Balance.StripePrice) + " por célula", "stripes", tool == MarkTool.Faixa);
                Card("mark-seta", MarkTool.Seta, "Seta", Ui.Euro(Balance.StencilPrice), "right", tool == MarkTool.Seta);
                Card("mark-numero", MarkTool.Simbolo, "Número", Ui.Euro(Balance.StencilPrice), "three", tool == MarkTool.Simbolo && number, () => { if (build.MarkSymbol >= 10) build.MarkSymbol = 1; });
                Card("mark-simbolo", MarkTool.Simbolo, "Símbolo", Ui.Euro(Balance.StencilPrice), "warn", tool == MarkTool.Simbolo && !number, () => { if (build.MarkSymbol < 10) build.MarkSymbol = 19; });
                Card("mark-placa", MarkTool.Placa, "Placa de pé", Ui.Euro(Balance.PostPrice), "post", tool == MarkTool.Placa);
                Card("mark-apagar", MarkTool.Apagar, "Apagar", "Não devolve", "trash", tool == MarkTool.Apagar);
            }
        }

        static readonly string[] ShortFloors = { "Betão gasto", "Betão polido", "Resina cinza", "Resina verde", "Madeira", "Reforçado" };

        void GripSpace(int tab)
        {
            var build = game.build;
            spaceTab = tab;
            Hold(Strip.Space, () =>
            {
                if (tab == 1 && build.Mode != BuildMode.Floor) build.SetMode(BuildMode.Floor);
                else if (tab == 3 && (build.Mode != BuildMode.Mark || build.Marking == MarkTool.Zona)) build.StartMark(build.Marking == MarkTool.Zona ? MarkTool.Faixa : build.Marking);
                else if (tab is 0 or 2 && build.Mode != BuildMode.Select) build.SetMode(BuildMode.Select);
            });
            if (tab is 0 or 2) pinned = true;
        }

        void GoTo(ZoneData z)
        {
            if (game.build.Mode != BuildMode.Select) game.build.SetMode(BuildMode.Select);
            game.ShowLevel(z.level);
            game.rig.LookAt(FactoryGrid.World(FactoryGrid.On(z.level, z.at + z.size / 2)), 17);
            ShowZone(z);
        }

        // ---------- Em baixo, enquanto se escolhe a área ----------

        /// <summary>A conta do que se está a arrastar: o texto à esquerda e os dois botões, que só aparecem com a área escolhida.</summary>
        (Label say, VisualElement pay, Label payText, VisualElement drop) AreaBar(string id, string icon, Color back)
        {
            var line = Line();
            var say = Say("", 16);
            say.AddToClassList(id + "-count");
            (say.name, say.style.whiteSpace, say.style.marginRight, say.style.maxWidth) = (id + "-count", WhiteSpace.Normal, 14, 460);
            var pay = Tap(id + "-pay", game.build.ConfirmZone, back, back == Gold ? GoldOver : back, 6);
            (pay.style.height, pay.style.paddingLeft, pay.style.paddingRight, pay.style.color) = (36, 12, 14, back == Gold ? Panel : Words);
            pay.Add(Mark(icon, 15, 8));
            var text = Say("", 17);
            text.style.unityFontStyleAndWeight = FontStyle.Bold;
            pay.Add(text);
            var drop = Tap(id + "-cancel", game.build.DropZone, Slab, SlabOver, 6);
            (drop.style.height, drop.style.paddingLeft, drop.style.paddingRight, drop.style.marginLeft) = (36, 12, 12, 6);
            drop.Add(Say(game.build.Mode == BuildMode.Space && game.build.SpaceBack && game.build.ZoneReady ? "Cancelar" : "Escolher outra", 16));
            line.Add(say);
            line.Add(pay);
            line.Add(drop);
            options.Add(line);
            return (say, pay, text, drop);
        }

        /// <summary>A caixa do que se tem na mão passa a ser a do desenho: encostada à esquerda, por cima da barra.</summary>
        void DressOptions()
        {
            Border(options, 0, Color.clear);
            Round(options, 8);
            (options.style.backgroundColor, options.style.color, options.style.alignSelf) = (Glassy, Words, Align.FlexStart);
            (options.style.paddingLeft, options.style.paddingRight, options.style.paddingTop, options.style.paddingBottom) = (12, 12, 9, 9);
        }

        // ---------- O painel de uma zona ----------

        bool zoneNaming;

        void ZonePanel(ZoneData z)
        {
            // O nome muda-se no lápis.
            var top = Line();
            top.style.height = 30;
            if (zoneNaming)
            {
                var field = new TextField { name = "zone-name-field", maxLength = Zones.NameLength, value = z.name };
                field.AddToClassList("mark-field");
                (field.style.flexGrow, field.style.flexShrink) = (1, 1);
                void Done() { if (!zoneNaming) return; zoneNaming = false; if (field.value.Trim() != "") game.RenameZone(z, field.value); RefreshRing(true); }
                field.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape) { e.StopPropagation(); Done(); } }, TrickleDown.TrickleDown);
                field.RegisterCallback<FocusOutEvent>(_ => Done());
                top.Add(field);
                field.schedule.Execute(() => { field.Focus(); field.SelectAll(); });
            }
            else
            {
                var title = Cut(Say(z.name, 21));
                (title.name, title.style.unityFontStyleAndWeight, title.style.flexShrink) = ("bulk-title", FontStyle.Bold, 1);
                top.Add(title);
                top.Add(Small("zone-rename", "pen", "Mudar o nome", () => { zoneNaming = true; RefreshBulk(true); }));
                var gap = new VisualElement();
                gap.style.flexGrow = 1;
                top.Add(gap);
            }
            top.Add(Small("bulk-drop", "x", "Largar", () => ShowCard(null)));
            bulk.Add(top);
            bool off = ZoneOff(z);
            var chip = Line();
            (chip.style.color, chip.style.height, chip.style.marginTop) = (off ? Gold : Fine, 24, 2);
            chip.Add(Mark(off ? "pause" : "check", 14, 7));
            chip.Add(Say(off ? "Desligada" : "Ligada", 16));
            bulk.Add(chip);
            var tiles = Tiles();
            Stat(tiles, "made", "Peças hoje", () => z.today.made.ToString("N0", Pt));
            Stat(tiles, "light", "Luz hoje", () => Ui.Euro((int)Math.Round(z.today.light)));
            Stat(tiles, "idle", "Tempo parada", () => z.today.Idle < 0 ? "–" : IdleText(z.today.stopped));
            Stat(tiles, "day", "Luz por dia", () => Ui.Euro(game.accounts.PowerOf(z.level, z.Rect)));
            bulk.Add(tiles);
            int machines = game.grid.entities.Count(e => e is Machine && z.Has(e.cells[0]));
            PanelSay(() => $"{(machines == 0 ? "Sem máquinas" : machines == 1 ? "1 máquina" : machines + " máquinas")}, {z.size.x} × {z.size.y} células", Faint, 2);
            var word = Say("Cor", 16, Faint);
            (word.style.marginTop, word.style.marginBottom) = (8, 4);
            bulk.Add(word);
            var row = Line();
            Swatches(row, "zone-color-", z.color, c => { game.PaintZone(z, c); RefreshBulk(true); }, (BulkWide - 24 - 28) / 8);
            bulk.Add(row);
            PanelDoing(("zone-power", off ? "play" : "pause", off ? "Ligar" : "Desligar", null, () => { game.SwitchPower(z.level, z.Rect, off); RefreshRing(true); }), ("zone-move", "move", "Mover", null, () => game.build.MoveZone(z)), ("zone-delete", "trash", "Apagar", Stop, () => RemoveShown()));
        }

        /// <summary>Quanto tempo esteve parada, em minutos e segundos do jogo.</summary>
        static string IdleText(double seconds) => seconds < 60 ? $"{seconds:0} s" : $"{(int)seconds / 60} min {(int)seconds % 60:00} s";
    }
}
