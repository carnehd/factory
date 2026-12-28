using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O menu de jogo, com Esc ou na roda dentada: o mesmo aspeto do menu inicial, por cima da fábrica parada.</summary>
    public sealed partial class Hud
    {
        enum Side { None, Load, Options, Home, Quit }

        VisualElement menu, menuPanel, menuStatus;
        Side side;
        Button menuKeep;
        bool menuKept;
        int menuFrame;
        string statusSaid;

        static readonly Color Dim = new Color32(0xB4, 0xBA, 0xC2, 255), Bright = new Color32(0xF5, 0xF2, 0xEA, 255), Good = new Color32(0x6E, 0xCF, 0x85, 255), Bad = new Color32(0xFF, 0x84, 0x74, 255), MenuGold = new Color32(0xFF, 0xC3, 0x1F, 255), MenuSlab = new Color32(0x30, 0x35, 0x3C, 255), Red = new Color32(0xE8, 0x49, 0x2B, 255);

        public bool MenuOpen { get; private set; }

        public void ShowMenu(bool on)
        {
            if (on && !MenuOpen) menuFrame = Time.frameCount;
            MenuOpen = on;
            toast.EnableInClassList("by-menu", on);
            menu?.RemoveFromHierarchy();
            menu = menuPanel = null;
            side = Side.None;
            menuKept = false;
            if (Typing) Focused.Blur();
            if (!on) return;
            ShowHelp(false);
            Open(Window.None);
            CloseOrders();
            ShowCard(null);
            CloseStrip();
            game.build.SetMode(BuildMode.Select);
            BuildMenu();
        }

        void BuildMenu()
        {
            menu?.RemoveFromHierarchy();
            menuPanel = null;
            menu = Ui.Narrow(Ui.Box("layer", "start"));
            menu.name = "menu";
            // Apanha o rato todo: por baixo não se constrói nada.
            menu.pickingMode = PickingMode.Position;
            menu.style.backgroundColor = new Color(0.047f, 0.055f, 0.067f, 0.6f);
            root.Insert(root.IndexOf(factoryUi) + 1, menu);
            var dark = Ui.Box("start-shade");
            dark.style.backgroundImage = StartShade();
            menu.Add(dark);
            var left = Ui.Box("start-side");
            left.style.width = 500;
            menu.Add(left);
            var title = Sized(Ui.Text(game.GameName, "start-title"), 76);
            title.name = "menu-title";
            title.style.marginBottom = 4;
            left.Add(title);
            left.Add(menuStatus = Ui.Box("row"));
            menuStatus.name = "menu-status";
            menuStatus.style.height = 34;
            menuStatus.style.marginBottom = 16;
            statusSaid = null;
            TellStatus();

            bool safe = game.SaveTrouble == null;
            Wide(left, "menu-continue", "play", "Continuar", () => ShowMenu(false), side == Side.None);
            menuKeep = Wide(left, "menu-save", "save", safe ? "Guardar" : "Tentar outra vez", Keep, false);
            menuKeep.SetEnabled(game.CanSave);
            if (menuKept && safe) { var said = menuKeep.Q<Label>(className: "start-say"); said.text = "Guardado"; said.style.color = Good; said.style.opacity = 1; }
            if (game.ManyGames) Wide(left, "menu-load", "folder", "Carregar", () => Pick(Side.Load), side == Side.Load);
            Wide(left, "menu-settings", "gear", "Definições", () => Pick(Side.Options), side == Side.Options);
            var a = Pair(left);
            Half(a, "menu-walk", "stroll", "Andar a pé", () => { ShowMenu(false); game.StartWalking(); }, false);
            Half(a, "menu-help", "help", "Ajuda", () => { ShowMenu(false); ShowHelp(true); }, false);
            var b = Pair(left);
            if (game.ManyGames) Half(b, "menu-start", "home", "Menu inicial", () => Pick(Side.Home), side == Side.Home);
            // Nas experiências só há uma fábrica: em vez do menu inicial, começa-se outra vez.
            else Half(b, "menu-new", "reset", "Recomeçar", () => Pick(Side.Home), side == Side.Home);
            Half(b, "menu-quit", "leave", "Sair do jogo", () => Pick(Side.Quit), side == Side.Quit);

            if (side == Side.Load) LoadPanel();
            else if (side == Side.Options) OptionsPanel();
            else if (side != Side.None) AskPanel(side == Side.Quit);
        }

        static Texture2D StartShade()
        {
            if (shade) return shade;
            // Escuro à esquerda, a desaparecer para a direita.
            shade = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int x = 0; x < 64; x++) shade.SetPixel(x, 0, new Color(0.075f, 0.085f, 0.1f, 0.96f * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(26, 63, x)))));
            shade.Apply();
            return shade;
        }

        void Pick(Side s)
        {
            side = side == s ? Side.None : s;
            // O que o painel diz tem de ser verdade: guarda-se antes de perguntar.
            if (side is Side.Load or Side.Home or Side.Quit) game.Save(true);
            BuildMenu();
        }

        void Keep()
        {
            game.Save(true);
            menuKept = true;
            BuildMenu();
        }

        /// <summary>Esc no menu: fecha o painel aberto ou, sem nenhum, volta ao jogo.</summary>
        void TickMenu()
        {
            if (!MenuOpen) return;
            TellStatus();
            // O Esc que abriu o menu não o fecha logo.
            if (Time.frameCount == menuFrame || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            menuFrame = Time.frameCount;
            MenuBack();
        }

        void MenuBack()
        {
            if (side == Side.None) ShowMenu(false);
            else Pick(side);
        }

        void TellStatus()
        {
            string trouble = game.SaveTrouble, say = trouble ?? $"Dia {game.accounts.Today.day}, {game.SaveStatus}";
            if (say == statusSaid) return;
            // O botão muda de nome quando deixa de se conseguir guardar.
            if (statusSaid != null && menuKeep != null) menuKeep.Q<Label>(className: "start-name").text = trouble == null ? "Guardar" : "Tentar outra vez";
            statusSaid = say;
            menuStatus.Clear();
            if (trouble != null) { var warn = new Icon("warn", 26); warn.style.color = Bad; warn.style.marginRight = 10; menuStatus.Add(warn); }
            var text = Sized(Ui.Text(say), 24);
            text.style.color = trouble != null ? Bad : Bright;
            menuStatus.Add(text);
        }

        // ---------- Botões ----------

        static T Sized<T>(T e, float size) where T : VisualElement { e.style.fontSize = size; return e; }

        static Button Slot(VisualElement to, string id, System.Action click, bool on)
        {
            var b = Ui.Button("", click, "start-button");
            b.EnableInClassList("first", on);
            b.name = id;
            to.Add(b);
            return b;
        }

        static Button Wide(VisualElement to, string id, string icon, string name, System.Action click, bool on)
        {
            var b = Slot(to, id, click, on);
            b.style.height = 82;
            b.Add(new Icon(icon, 36));
            b.Add(Sized(Ui.Text(name, "start-name"), 36));
            b.Add(Sized(Ui.Text("", "start-say"), 24));
            return b;
        }

        static VisualElement Pair(VisualElement to)
        {
            var r = Ui.Box("row");
            r.style.justifyContent = Justify.SpaceBetween;
            to.Add(r);
            return r;
        }

        static Button Half(VisualElement to, string id, string icon, string name, System.Action click, bool on)
        {
            var b = Slot(to, id, click, on);
            b.style.height = 82;
            b.style.width = 243.5f;
            b.style.paddingLeft = 20;
            b.style.paddingRight = 8;
            b.Add(new Icon(icon, 32));
            var text = Sized(Ui.Text(name, "start-name"), 28);
            text.style.marginLeft = 16;
            b.Add(text);
            return b;
        }

        /// <summary>Um botão de um painel, com o texto ao meio.</summary>
        static Button Flat(VisualElement to, string id, string name, System.Action click, bool on, float height = 56, float size = 24)
        {
            var b = Slot(to, id, click, on);
            b.style.height = height;
            b.style.justifyContent = Justify.Center;
            b.style.paddingLeft = b.style.paddingRight = 20;
            b.style.marginBottom = 0;
            b.Add(Sized(Ui.Text(name), size));
            return b;
        }

        VisualElement Board(string id, string name, float left, float top, float width, float height)
        {
            var p = menuPanel = Ui.Box("panel", "dk", "start-list");
            p.name = id;
            var s = p.style;
            (s.left, s.top, s.width, s.height, s.maxHeight) = (left, top, width, height, height);
            s.paddingLeft = s.paddingRight = 32;
            s.paddingTop = 24;
            s.paddingBottom = 28;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 3;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = MenuGold;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 13;
            s.backgroundColor = new Color(0.106f, 0.118f, 0.137f, 0.98f);
            menu.Add(p);
            var head = Ui.Box("row", "between");
            head.style.flexShrink = 0;
            head.style.marginBottom = 14;
            head.Add(Sized(Ui.Text(name, "start-head"), 44));
            var x = Slot(head, "menu-panel-x", () => Pick(side), false);
            x.style.width = x.style.height = 56;
            x.style.paddingLeft = x.style.paddingRight = 0;
            x.style.marginBottom = 0;
            x.style.justifyContent = Justify.Center;
            x.Add(new Icon("x", 26));
            p.Add(head);
            return p;
        }

        // ---------- Carregar ----------

        void LoadPanel()
        {
            var p = Board("menu-games", "Jogos guardados", 620, 30, 950, 840);
            var rows = new ScrollView(ScrollViewMode.Vertical);
            rows.style.flexGrow = 1;
            rows.style.flexShrink = 1;
            p.Add(rows);
            SavedGames.Entry chosen = null;
            Button go = null;
            var all = new List<(SavedGames.Entry game, Button row)>();
            void Choose(SavedGames.Entry e)
            {
                chosen = e;
                foreach (var (g, row) in all)
                {
                    bool on = g == e;
                    row.style.borderTopColor = row.style.borderBottomColor = row.style.borderLeftColor = row.style.borderRightColor = on ? new StyleColor(MenuGold) : StyleKeyword.Null;
                    row.style.backgroundColor = on ? new StyleColor(new Color32(0x3A, 0x32, 0x22, 255)) : StyleKeyword.Null;
                }
                go.SetEnabled(true);
                go.AddToClassList("first");
                go.Q<Label>().text = "Abrir " + e.name;
            }
            foreach (var g in SavedGames.All(game.Root))
            {
                bool mine = g.folder == game.Playing;
                var b = Ui.Button("", () => Choose(g), "start-row");
                b.name = "menu-game-" + g.number;
                b.style.height = 96;
                b.style.paddingLeft = b.style.paddingRight = 22;
                var names = Ui.Box("start-names");
                names.Add(Sized(Ui.Text(g.name, "start-game"), 33));
                names.Add(Sized(Ui.Text((g.day > 0 ? $"Dia {g.day}, " : "") + g.when.ToString("dd/MM/yyyy, HH:mm"), "start-when"), 23));
                b.Add(names);
                var end = Sized(Ui.Text(mine ? "Aberta agora" : g.no ?? Ui.Euro(g.money), mine || g.no != null ? "start-no" : "start-money"), mine || g.no != null ? 24 : 31);
                if (mine) end.style.color = Good; else if (g.no == null) end.style.color = Bright;
                b.Add(end);
                b.SetEnabled(!mine && g.no == null);
                if (mine) b.style.opacity = 1;
                rows.Add(b);
                all.Add((g, b));
            }
            string lost = game.SaveTrouble == null ? null : $"{game.GameName} não está guardada. Se abrires outra, perdes {Lost()}.";
            var say = Say(p, lost ?? $"{game.GameName} fica guardada como está.", lost != null);
            say.style.marginTop = 14;
            say.style.marginBottom = 14;
            go = Flat(p, "menu-open-game", "Escolhe uma fábrica", () =>
            {
                // Se só agora deixou de se guardar, volta a perguntar, já com o aviso.
                if (chosen != null && !game.LoadGame(chosen.folder, lost != null)) BuildMenu();
            }, false, 82, 34);
            go.style.flexShrink = 0;
            go.SetEnabled(false);
        }

        /// <summary>O tempo de jogo que ainda não está no disco.</summary>
        string Lost()
        {
            int min = Mathf.CeilToInt(game.SinceSave / 60);
            return min <= 1 ? "o último minuto" : $"os últimos {min} minutos";
        }

        static Label Say(VisualElement to, string text, bool bad)
        {
            var l = Sized(Ui.Text(text, "wrap"), 27);
            l.style.color = bad ? Bad : Bright;
            l.style.flexShrink = 0;
            to.Add(l);
            return l;
        }

        // ---------- Sair e menu inicial ----------

        void AskPanel(bool quit)
        {
            bool again = !quit && !game.ManyGames, safe = game.SaveTrouble == null;
            var p = Board("menu-ask", quit ? "Sair do jogo?" : again ? "Começar outra vez?" : "Voltar ao menu inicial?", 633, 250, 800, 358);
            Say(p, again ? "Ficas sem o que está montado, sem o dinheiro e sem os pedidos feitos. As máquinas que desenhaste continuam na lista."
                : !game.CanSave ? "Neste modo a fábrica não se guarda."
                : safe ? "A fábrica fica guardada como está." : $"{game.SaveTrouble}. Se saíres agora, perdes {Lost()}.", !again && !safe);
            p.Add(Ui.Box("grow"));
            var two = Pair(p);
            two.style.flexShrink = 0;
            Flat(two, "menu-no", "Ficar", () => Pick(side), false, 86, 34).style.width = 357;
            var yes = Flat(two, "menu-yes", again ? "Começar do zero" : !safe ? "Sair sem guardar" : quit ? "Sair" : "Ir para o menu", () =>
            {
                if (again) { game.NewFactory(); return; }
                // Se só agora deixou de se guardar, volta a perguntar, já com o aviso.
                if (safe) game.Save(true);
                if (safe && game.SaveTrouble != null) BuildMenu();
                else if (quit) Game.quit();
                else game.ToStart(!safe);
            }, safe && !again, 86, 34);
            yes.style.width = 357;
            if (!safe || again) yes.style.backgroundColor = Red;
        }

        // ---------- Definições ----------

        static readonly (string keys, string what)[] Commands =
        {
            ("W A S D", "Mover a câmara"), ("Botão direito", "Rodar a câmara"), ("Roda do rato", "Aproximar"), ("Page Up / Down", "Mudar de nível"),
            ("1 a 7", "Cartões de baixo"), ("Esc", "Largar, ou abrir o menu"), ("R", "Rodar o que tens na mão"),
            ("E / Q", "Tapete sobe ou desce"), ("M", "Mover"), ("X", "Apagar"), ("F", "Fábrica"), ("P", "Pedidos"), ("V", "Andar a pé")
        };

        void OptionsPanel()
        {
            var p = Board("menu-options", "Definições", 620, 30, 950, 840);
            void Head(string name) { var h = Sized(Ui.Text(name), 24); h.style.color = Dim; h.style.marginTop = 10; h.style.marginBottom = 8; p.Add(h); }
            void Turn(string id, string name, string why, bool on, System.Action flip)
            {
                var r = Ui.Box("row", "between");
                r.style.height = 66;
                r.style.paddingLeft = 20;
                r.style.paddingRight = 6;
                r.style.marginBottom = 8;
                r.style.flexShrink = 0;
                r.style.backgroundColor = MenuSlab;
                r.style.borderTopLeftRadius = r.style.borderTopRightRadius = r.style.borderBottomLeftRadius = r.style.borderBottomRightRadius = 8;
                var said = Ui.Box("grow");
                said.Add(Sized(Ui.Text(name), 25));
                var small = Sized(Ui.Text(why), 20);
                small.style.color = Dim;
                said.Add(small);
                r.Add(said);
                Flat(r, id, on ? "Ligado" : "Desligado", () => { flip(); BuildMenu(); }, on, 54).style.width = 150;
                p.Add(r);
            }
            Head("Imagem");
            Turn("menu-reflections", "Reflexos no chão", "Desliga-os se o jogo ficar lento", game.Reflections, () => game.Reflections = !game.Reflections);
            if (Crowd.Ready) Turn("menu-shadows", "Sombras automáticas", "Encurtam ao longe quando o jogo não chega às 60 imagens por segundo", game.AutoShadows, () => game.AutoShadows = !game.AutoShadows);
            Head("Paredes da fábrica");
            var walls = Pair(p);
            walls.style.flexShrink = 0;
            for (int i = 0; i < Hangar.Kinds.Length; i++)
            {
                int kind = i;
                var w = Flat(walls, "menu-wall-" + i, Hangar.Kinds[i], () => { game.SetWalls(kind); BuildMenu(); }, i == Hangar.Kind);
                w.style.paddingLeft = w.style.paddingRight = 4;
                w.style.width = 118;
            }
            Head("Comandos");
            var keys = Pair(p);
            keys.style.alignItems = Align.FlexStart;
            VisualElement one = Ui.Box(), two = Ui.Box();
            one.style.width = two.style.width = 432;
            keys.Add(one);
            keys.Add(two);
            for (int i = 0; i < Commands.Length; i++)
            {
                var r = Ui.Box("row");
                r.style.height = 41;
                var k = Sized(Ui.Text(Commands[i].keys), 22);
                k.style.width = 158;
                k.style.height = 34;
                k.style.marginRight = 14;
                k.style.unityTextAlign = TextAnchor.MiddleCenter;
                k.style.backgroundColor = new Color(0.27f, 0.295f, 0.33f);
                k.style.borderTopLeftRadius = k.style.borderTopRightRadius = k.style.borderBottomLeftRadius = k.style.borderBottomRightRadius = 6;
                r.Add(k);
                r.Add(Sized(Ui.Text(Commands[i].what), 23));
                (i < 7 ? one : two).Add(r);
            }
            p.Add(Ui.Box("grow"));
            Flat(p, "menu-belts", "Ver os tipos de tapete", game.OpenShowroom, false).style.flexShrink = 0;
        }
    }
}
