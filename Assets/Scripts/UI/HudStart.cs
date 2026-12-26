using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O menu inicial, por cima da fábrica do último jogo, parada.</summary>
    public sealed partial class Hud
    {
        VisualElement startUi, startList;
        static Texture2D shade;

        public void ShowStart(bool on)
        {
            factoryUi.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            startUi?.RemoveFromHierarchy();
            startUi = startList = null;
            if (!on) return;
            toast.style.display = DisplayStyle.None;
            root.Add(startUi = Ui.Narrow(Ui.Box("layer", "start")));
            startUi.name = "start";
            // Escuro à esquerda, a desaparecer para a direita.
            if (!shade)
            {
                shade = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int x = 0; x < 64; x++) shade.SetPixel(x, 0, new Color(0.075f, 0.085f, 0.1f, 0.96f * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(26, 63, x)))));
                shade.Apply();
            }
            var dark = Ui.Box("start-shade");
            dark.style.backgroundImage = shade;
            startUi.Add(dark);
            var side = Ui.Box("start-side");
            startUi.Add(side);
            side.Add(Ui.Text("Factory", "start-title"));
            var last = game.LastGame;
            Button Add(string id, string icon, string name, string say, System.Action click, params string[] more)
            {
                var b = Ui.Button("", click, "start-button");
                foreach (string c in more) b.AddToClassList(c);
                b.name = id;
                b.Add(new Icon(icon, 34));
                b.Add(Ui.Text(name, "start-name"));
                b.Add(Ui.Text(say ?? "", "start-say"));
                side.Add(b);
                return b;
            }
            var go = Add("start-continue", "play", "Continuar", last == null ? null : last.name, game.Continue, "first");
            go.SetEnabled(last != null);
            Add("start-new", "plus", "Novo jogo", null, () => { if (!game.NewGame()) StartSays("Não consegui criar o jogo novo. Não mudei nada."); });
            var load = Add("start-load", "folder", "Carregar", null, () => ShowSaved(startList == null));
            load.SetEnabled(SavedGames.All(game.Root).Count > 0);
            foreach (var (id, icon, name) in new[] { ("start-many", "people", "Multijogador"), ("start-settings", "gear", "Definições") })
            {
                Button b = null;
                b = Add(id, icon, name, null, () =>
                {
                    var say = b.Q<Label>(className: "start-say");
                    say.text = "Em breve";
                    say.schedule.Execute(() => say.text = "").StartingIn(2000);
                });
            }
            startUi.Add(startNote = Ui.Text("", "start-note"));
            StartSays(game.StartTrouble);
        }

        Label startNote;
        void StartSays(string text)
        {
            startNote.text = text ?? "";
            startNote.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>A lista dos jogos guardados, do mais recente para o mais antigo.</summary>
        void ShowSaved(bool on)
        {
            startList?.RemoveFromHierarchy();
            startList = null;
            startUi.Q("start-load").EnableInClassList("on", on);
            if (!on) return;
            startUi.Add(startList = Ui.Box("panel", "dk", "start-list"));
            startList.name = "start-list";
            startList.Add(Ui.Text("Jogos guardados", "start-head"));
            var rows = new ScrollView(ScrollViewMode.Vertical);
            startList.Add(rows);
            foreach (var g in SavedGames.All(game.Root))
            {
                // O jogo que se vê por trás está aberto por esta janela.
                bool mine = game.LastGame != null && g.folder == game.LastGame.folder;
                string no = mine ? null : g.no;
                var b = Ui.Button("", () => { if (mine) game.Continue(); else if (!game.LoadGame(g.folder)) StartSays("Não consegui abrir esse jogo."); }, "start-row");
                b.name = "start-game-" + g.number;
                var names = Ui.Box("start-names");
                names.Add(Ui.Text(g.name, "start-game"));
                names.Add(Ui.Text((g.day > 0 ? $"Dia {g.day} · " : "") + g.when.ToString("dd/MM/yyyy, HH:mm"), "start-when"));
                b.Add(names);
                b.Add(Ui.Text(no ?? Ui.Euro(g.money), no != null ? "start-no" : "start-money"));
                b.SetEnabled(no == null);
                rows.Add(b);
            }
        }

        public void TickStart()
        {
            if (startList != null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ShowSaved(false);
        }
    }
}
