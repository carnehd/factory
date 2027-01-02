using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>As Definições, iguais no menu inicial e no menu de jogo, e a escolha da dificuldade antes de um jogo novo.</summary>
    public sealed partial class Hud
    {
        /// <summary>O separador das Definições. Abre na Imagem, porque ainda não há sons.</summary>
        int optionsTab = 1;
        static readonly (string icon, string name)[] OptionTabs = { ("sound", "Som"), ("screen", "Imagem"), ("keys", "Controlos"), ("sliders", "Jogo") };

        static VisualElement SettingRow(VisualElement to, string name, string why = null)
        {
            var r = Ui.Box("row", "between");
            (r.style.height, r.style.paddingLeft, r.style.paddingRight, r.style.marginBottom, r.style.flexShrink, r.style.backgroundColor) = (76, 22, 14, 8, 0, MenuSlab);
            r.style.borderTopLeftRadius = r.style.borderTopRightRadius = r.style.borderBottomLeftRadius = r.style.borderBottomRightRadius = 8;
            var said = Ui.Box("grow");
            said.Add(Sized(Ui.Text(name), 25));
            if (why != null)
            {
                var small = Sized(Ui.Text(why), 19);
                small.style.color = Dim;
                said.Add(small);
            }
            r.Add(said);
            to.Add(r);
            return r;
        }

        /// <summary>Uma escolha entre poucas, todas à vista.</summary>
        static void OptionPick(VisualElement row, string id, string[] names, int now, Action<int> pick, float wide)
        {
            for (int i = 0; i < names.Length; i++)
            {
                int ii = i;
                var b = Flat(row, id + "-" + i, names[i], () => pick(ii), i == now, 52, 22);
                (b.style.width, b.style.marginLeft, b.style.paddingLeft, b.style.paddingRight, b.style.flexShrink) = (wide, 8, 4, 4, 0);
                Raised(b, i == now);
            }
        }

        /// <summary>Um botão por escolher, mais claro do que a linha onde está.</summary>
        static void Raised(Button b, bool on) { if (!on) b.style.backgroundColor = new Color(0.27f, 0.295f, 0.33f); }

        void OptionTurn(VisualElement to, string id, string name, string why, bool on, Action flip)
        {
            var b = Flat(SettingRow(to, name, why), id, on ? "Ligado" : "Desligado", flip, on, 52, 22);
            b.style.width = 150;
            Raised(b, on);
        }

        /// <summary>Uma barra que se arrasta, de 0 a 1.</summary>
        static void OptionSlide(VisualElement row, string id, float now, Action<float> set, Func<string> say)
        {
            var rail = Ui.Box();
            rail.name = id;
            rail.pickingMode = PickingMode.Position;
            (rail.style.width, rail.style.height, rail.style.flexShrink) = (340, 44, 0);
            rail.generateVisualContent += c =>
            {
                var g = c.painter2D;
                float y = rail.layout.height / 2, wide = rail.layout.width - 28;
                (g.lineWidth, g.lineCap) = (9, LineCap.Round);
                void Piece(float to, Color colour)
                {
                    g.strokeColor = colour;
                    g.BeginPath();
                    g.MoveTo(new Vector2(14, y));
                    g.LineTo(new Vector2(14 + wide * to, y));
                    g.Stroke();
                }
                Piece(1, new Color(0.36f, 0.39f, 0.43f));
                if (now > 0.001f) Piece(now, MenuGold);
                g.fillColor = Bright;
                g.BeginPath();
                g.Arc(new Vector2(14 + wide * now, y), 14, 0, 360);
                g.Fill();
            };
            row.Add(rail);
            var said = Sized(Ui.Text(say()), 24);
            (said.style.width, said.style.unityTextAlign, said.style.flexShrink) = (130, TextAnchor.MiddleRight, 0);
            row.Add(said);
            void To(float x)
            {
                now = Mathf.Clamp01((x - 14) / Mathf.Max(1, rail.layout.width - 28));
                set(now);
                said.text = say();
                rail.MarkDirtyRepaint();
            }
            rail.RegisterCallback<PointerDownEvent>(e => { rail.CapturePointer(e.pointerId); To(e.localPosition.x); e.StopPropagation(); });
            rail.RegisterCallback<PointerMoveEvent>(e => { if (rail.HasPointerCapture(e.pointerId)) To(e.localPosition.x); });
            rail.RegisterCallback<PointerUpEvent>(e => { if (rail.HasPointerCapture(e.pointerId)) rail.ReleasePointer(e.pointerId); });
        }

        /// <param name="p">O painel, já com o título e o X.</param>
        /// <param name="again">Volta a fazer o painel, com a escolha nova.</param>
        /// <param name="playing">No menu de jogo há também o que é desta fábrica.</param>
        void FillOptions(VisualElement p, Action again, bool playing)
        {
            var tabs = Pair(p);
            (tabs.style.flexShrink, tabs.style.marginBottom) = (0, 16);
            for (int i = 0; i < OptionTabs.Length; i++)
            {
                int ii = i;
                var b = Slot(tabs, "options-tab-" + i, () => { optionsTab = ii; again(); }, i == optionsTab);
                (b.style.width, b.style.height, b.style.marginBottom, b.style.justifyContent, b.style.paddingLeft, b.style.paddingRight) = (212, 64, 0, Justify.Center, 6, 6);
                b.Add(new Icon(OptionTabs[i].icon, 26));
                var t = Sized(Ui.Text(OptionTabs[i].name), 26);
                t.style.marginLeft = 12;
                b.Add(t);
            }
            var list = Ui.Box("grow");
            p.Add(list);
            Action reset = null;
            void Do(Action what) { what(); again(); }
            switch (optionsTab)
            {
                case 0:
                    foreach (string name in new[] { "Volume geral", "Música", "Máquinas", "Avisos" })
                    {
                        var r = SettingRow(list, name);
                        r.style.opacity = 0.45f;
                        r.Add(new Icon("lock", 24));
                    }
                    var none = Sized(Ui.Text("O jogo ainda não tem sons. Estas barras abrem quando os houver."), 23);
                    (none.name, none.style.color, none.style.whiteSpace, none.style.marginTop) = ("options-no-sound", Dim, WhiteSpace.Normal, 10);
                    list.Add(none);
                    break;
                case 1:
                    bool full = Screen.fullScreenMode != FullScreenMode.Windowed;
                    var sizes = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Distinct().OrderBy(r => r.x * r.y).ToList();
                    var size = new Vector2Int(Screen.width, Screen.height);
                    if (!sizes.Contains(size)) { sizes.Add(size); sizes = sizes.OrderBy(r => r.x * r.y).ToList(); }
                    int at = sizes.IndexOf(size);
                    var largest = new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
                    void Show(Vector2Int to, bool whole)
                    {
                        Screen.SetResolution(to.x, to.y, whole ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
                        // O tamanho só muda na imagem a seguir.
                        root.schedule.Execute(() => { if (p.panel != null) again(); }).StartingIn(250);
                    }
                    OptionPick(SettingRow(list, "Ecrã"), "options-screen", new[] { "Ecrã inteiro", "Janela" }, full ? 0 : 1, i => Show(i == 0 ? largest : new Vector2Int(Mathf.Min(1600, largest.x), Mathf.Min(900, largest.y)), i == 0), 160);
                    var res = SettingRow(list, "Resolução");
                    Button Step(string id, string icon, int by)
                    {
                        var b = Slot(res, id, () => Show(sizes[at + by], full), false);
                        (b.style.width, b.style.height, b.style.marginBottom, b.style.paddingLeft, b.style.paddingRight, b.style.justifyContent) = (52, 52, 0, 0, 0, Justify.Center);
                        b.Add(new Icon(icon, 20));
                        b.SetEnabled(at + by >= 0 && at + by < sizes.Count);
                        Raised(b, false);
                        return b;
                    }
                    Step("options-size-less", "left", -1);
                    var now = Sized(Ui.Text($"{size.x} × {size.y}"), 25);
                    (now.name, now.style.width, now.style.unityTextAlign) = ("options-size", 210, TextAnchor.MiddleCenter);
                    res.Add(now);
                    Step("options-size-more", "right", 1);
                    OptionTurn(list, "menu-reflections", "Reflexos no chão", "Desliga-os se o jogo ficar lento", game.Reflections, () => Do(() => game.Reflections = !game.Reflections));
                    if (Crowd.Ready) OptionTurn(list, "menu-shadows", "Sombras automáticas", "Encurtam ao longe quando o jogo não chega às 60 imagens por segundo", game.AutoShadows, () => Do(() => game.AutoShadows = !game.AutoShadows));
                    OptionTurn(list, "options-sync", "Sincronização vertical", "Liga-a se a imagem parecer cortada ao mexer a câmara", Setup.Sync, () => Do(() => Setup.Sync = !Setup.Sync));
                    reset = () => { (game.Reflections, game.AutoShadows, Setup.Sync) = (true, true, false); if (!full || size != largest) Show(largest, true); };
                    break;
                case 2:
                    var keys = Pair(list);
                    keys.style.alignItems = Align.FlexStart;
                    VisualElement one = Ui.Box(), two = Ui.Box();
                    one.style.width = two.style.width = 432;
                    keys.Add(one);
                    keys.Add(two);
                    for (int i = 0; i < Commands.Length; i++)
                    {
                        var r = Ui.Box("row");
                        r.style.height = 47;
                        var k = Sized(Ui.Text(Commands[i].keys), 22);
                        (k.style.width, k.style.height, k.style.marginRight, k.style.unityTextAlign, k.style.backgroundColor) = (158, 38, 14, TextAnchor.MiddleCenter, new Color(0.27f, 0.295f, 0.33f));
                        k.style.borderTopLeftRadius = k.style.borderTopRightRadius = k.style.borderBottomLeftRadius = k.style.borderBottomRightRadius = 6;
                        r.Add(k);
                        r.Add(Sized(Ui.Text(Commands[i].what), 23));
                        (i < 8 ? one : two).Add(r);
                    }
                    var gap = Ui.Box();
                    gap.style.height = 14;
                    list.Add(gap);
                    // O meio da barra é a velocidade de sempre.
                    const int slow = Setup.SlowCamera, usual = Setup.UsualCamera, fast = Setup.FastCamera;
                    OptionSlide(SettingRow(list, "Velocidade da câmara"), "options-camera", Setup.Camera <= usual ? Mathf.InverseLerp(slow, usual, Setup.Camera) / 2 : 0.5f + Mathf.InverseLerp(usual, fast, Setup.Camera) / 2,
                        k => Setup.Camera = Mathf.RoundToInt((k < 0.5f ? Mathf.Lerp(slow, usual, k * 2) : Mathf.Lerp(usual, fast, k * 2 - 1)) / 10) * 10,
                        () => Setup.Camera == usual ? "Normal" : (Setup.Camera / 100f).ToString("0.0", Pt) + " vezes");
                    reset = () => Setup.Camera = usual;
                    break;
                default:
                    var language = SettingRow(list, "Língua");
                    language.Add(Sized(Ui.Text("Português"), 25));
                    if (playing) SettingRow(list, "Dificuldade desta fábrica").Add(Sized(Ui.Text(Levels.Now.ToString()), 25));
                    OptionPick(SettingRow(list, "Gravar sozinho"), "options-save", new[] { "30 segundos", "1 minuto", "5 minutos" }, Array.IndexOf(Setup.Saves, Setup.SaveEvery), i => Do(() => Setup.SaveEvery = Setup.Saves[i]), 146);
                    if (playing)
                    {
                        var walls = SettingRow(list, "Paredes da fábrica");
                        walls.style.height = 128;
                        (walls.style.flexDirection, walls.style.alignItems, walls.style.justifyContent) = (FlexDirection.Column, Align.Stretch, Justify.Center);
                        walls[0].style.flexGrow = 0;
                        var line = Pair(walls);
                        line.style.marginTop = 8;
                        for (int i = 0; i < Hangar.Kinds.Length; i++)
                        {
                            int kind = i;
                            var w = Flat(line, "menu-wall-" + i, Hangar.Kinds[i], () => Do(() => game.SetWalls(kind)), i == Hangar.Kind, 52, 22);
                            Raised(w, i == Hangar.Kind);
                            (w.style.paddingLeft, w.style.paddingRight, w.style.flexGrow, w.style.flexBasis, w.style.marginRight) = (4, 4, 1, 0, i < Hangar.Kinds.Length - 1 ? 6 : 0);
                        }
                    }
                    reset = () => { Setup.SaveEvery = Setup.Saves[0]; };
                    break;
            }
            var foot = Pair(p);
            foot.style.flexShrink = 0;
            if (playing && optionsTab == 3) Flat(foot, "menu-belts", "Ver os tipos de tapete", game.OpenShowroom, false); else foot.Add(Ui.Box());
            if (reset == null) return;
            var back = Slot(foot, "options-reset", () => Do(reset), false);
            (back.style.height, back.style.marginBottom, back.style.paddingLeft, back.style.paddingRight) = (56, 0, 24, 26);
            back.Add(new Icon("reset", 24));
            var word = Sized(Ui.Text("Repor"), 24);
            word.style.marginLeft = 12;
            back.Add(word);
        }

        // ---------- No menu inicial ----------

        Hardness startLevel = Hardness.Normal;

        void ShowStartOptions(bool on)
        {
            ShutStart();
            startUi.Q("start-settings").EnableInClassList("on", on);
            if (!on) return;
            startList = Board("start-options", "Definições", 620, 30, 950, 840, startUi, () => ShowStartOptions(false));
            FillOptions(startList, () => ShowStartOptions(true), false);
        }

        void ShowLevels(bool on)
        {
            ShutStart();
            startUi.Q("start-new").EnableInClassList("on", on);
            if (!on) return;
            var p = startList = Board("start-levels", "Escolhe a dificuldade", 620, 30, 950, 840, startUi, () => ShowLevels(false));
            var row = Pair(p);
            (row.style.flexShrink, row.style.marginBottom) = (0, 16);
            var icons = new Dictionary<Hardness, string> { { Hardness.Fácil, "leaf" }, { Hardness.Normal, "factory" }, { Hardness.Difícil, "flame" }, { Hardness.Livre, "endless" } };
            foreach (var l in Levels.All)
            {
                var b = Slot(row, "level-" + (int)l, () => { startLevel = l; ShowLevels(true); }, l == startLevel);
                (b.style.width, b.style.height, b.style.marginBottom, b.style.flexDirection, b.style.justifyContent, b.style.paddingLeft, b.style.paddingRight) = (212, 172, 0, FlexDirection.Column, Justify.Center, 6, 6);
                b.Add(new Icon(icons[l], 62));
                var t = Sized(Ui.Text(l.ToString()), 30);
                t.style.marginTop = 12;
                b.Add(t);
            }
            var says = Sized(Ui.Text(Levels.Says(startLevel)), 24);
            (says.name, says.style.marginBottom, says.style.flexShrink) = ("level-says", 14, 0);
            p.Add(says);
            void Row(string icon, string name, string value)
            {
                var r = SettingRow(p, name);
                var i = new Icon(icon, 28);
                i.style.marginRight = 18;
                r.Insert(0, i);
                var v = Sized(Ui.Text(value), 25);
                v.style.marginRight = 10;
                r.Add(v);
            }
            var at = startLevel;
            string By(float k, string usual, string half, string twice, string nothing) => k == 0 ? nothing : k == 1 ? usual : k == 0.5f ? half : k == 2 ? twice : k > 1 ? $"Mais {Mathf.RoundToInt(k * 100 - 100)}%" : $"Menos {Mathf.RoundToInt(100 - k * 100)}%";
            Row("coin", "Dinheiro para começar", at == Hardness.Livre ? "Sem limite" : game.TrialPurse ? Ui.Euro(Game.TrialMoney) + ", para testares" : Ui.Euro(Levels.Money(at)));
            Row("list", "O que os pedidos pagam", By(Levels.Pays(at), "Normal", "", "", ""));
            Row("time", "Contas de cada dia", By(Levels.Bills(at), "Normais", "Metade", "O dobro", "Não há"));
            Row("wrench", "Desgaste dos tapetes", By(Levels.Wear(at), "Normal", "Metade", "O dobro", "Não há"));
            p.Add(Ui.Box("grow"));
            var go = Slot(p, "start-begin", () => { if (!game.NewGame(startLevel)) { ShowLevels(false); StartSays("Não consegui criar o jogo novo. Não mudei nada."); } }, true);
            (go.style.height, go.style.marginBottom, go.style.justifyContent, go.style.flexShrink) = (82, 0, Justify.Center, 0);
            go.Add(new Icon("play", 30));
            var begin = Sized(Ui.Text("Começar"), 30);
            begin.style.marginLeft = 16;
            go.Add(begin);
        }

        void ShutStart()
        {
            startList?.RemoveFromHierarchy();
            startList = null;
            foreach (string id in new[] { "start-new", "start-load", "start-settings" }) startUi.Q(id)?.EnableInClassList("on", false);
        }
    }
}
