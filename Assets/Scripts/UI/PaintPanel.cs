using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Painel da misturadora: escolhem-se as partes de cada cor base, vê-se logo a cor que dá, guarda-se com um nome e
    /// manda-se fazer. Em baixo, a ajuda mostra as combinações, e também ao contrário: a partir da cor, as partes.
    /// </summary>
    public sealed class PaintPanel
    {
        readonly PaintBook book;
        readonly Func<int[], bool> make;
        readonly VisualElement panel, result, help;
        readonly Label name, recipe, status;
        readonly Button go, keep;
        readonly TextField title;
        readonly Label[] counts = new Label[Paints.Bases];
        readonly Button[] less = new Button[Paints.Bases], more = new Button[Paints.Bases], modes = new Button[2];
        readonly int[] parts = new int[Paints.Bases];
        bool reversed;
        int picked = -1;

        /// <summary>Partes escolhidas agora, e a cor que dão, ou -1.</summary>
        public int[] Parts => (int[])parts.Clone();
        public int Colour => Paints.Id(parts);
        public PaintBook Book => book;

        /// <param name="make">Manda a misturadora fazer estas partes. Devolve falso se não puder agora.</param>
        /// <param name="look">No jogo, o estilo escuro.</param>
        public PaintPanel(VisualElement ui, PaintBook book, int[] first, Func<int[], bool> make, string look = null)
        {
            (this.book, this.make) = (book, make);
            panel = Ui.Box("panel", "paint-panel");
            if (look != null) panel.AddToClassList(look);
            panel.name = "paint-panel";
            panel.Add(Ui.Text("Misturar cores", "title"));
            for (int i = 0; i < Paints.Bases; i++)
            {
                int b = i;
                var row = Ui.Box("row", "paint-base");
                row.Add(Spot(Paints.Of(Paints.BaseId(b)), "paint-spot"));
                row.Add(Ui.Text(Paints.BaseNames[b], "grow"));
                row.Add(less[b] = Ui.Button("−", () => Add(b, -1), "small", "paint-step"));
                less[b].name = "paint-less-" + b;
                row.Add(counts[b] = Ui.Text("0", "value", "paint-count"));
                row.Add(more[b] = Ui.Button("+", () => Add(b, 1), "small", "paint-step"));
                more[b].name = "paint-more-" + b;
                panel.Add(row);
            }
            var shown = Ui.Box("row", "inner", "paint-result");
            shown.Add(result = Spot(Color.clear, "paint-big"));
            var words = Ui.Box("grow");
            words.Add(name = Ui.Text("", "value", "wrap"));
            words.Add(recipe = Ui.Text("", "muted", "wrap"));
            shown.Add(words);
            panel.Add(shown);
            panel.Add(go = Ui.Button("Fazer e pintar", () => make(Parts), "primary"));
            go.name = "paint-go";
            panel.Add(status = Ui.Text("", "muted", "wrap", "paint-status"));

            var save = Ui.Box("row");
            title = new TextField { maxLength = 20 };
            title.textEdition.placeholder = "Nome da receita";
            title.name = "paint-title";
            title.AddToClassList("grow");
            title.AddToClassList("paint-name");
            title.RegisterValueChangedCallback(_ => Refresh());
            title.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) Keep(title.value);
                if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape) Leave();
            }, TrickleDown.TrickleDown);
            // W, A, S e D são da câmara. Sem isto o Unity usa-as para saltar para a caixa do nome, e a seguir escreve lá.
            panel.RegisterCallback<AttachToPanelEvent>(e => e.destinationPanel.visualTree.RegisterCallback<NavigationMoveEvent>(Still, TrickleDown.TrickleDown));
            panel.RegisterCallback<DetachFromPanelEvent>(e => e.originPanel.visualTree.UnregisterCallback<NavigationMoveEvent>(Still, TrickleDown.TrickleDown));
            save.Add(title);
            save.Add(keep = Ui.Button("Guardar", () => Keep(title.value), "small"));
            keep.name = "paint-keep";
            panel.Add(save);

            panel.Add(Ui.Text("Ajuda", "section"));
            var tabs = Ui.Box("row", "segment");
            for (int i = 0; i < 2; i++)
            {
                bool other = i == 1;
                tabs.Add(modes[i] = Ui.Button(other ? "Escolher a cor" : "Combinações", () => Help(other), "small"));
            }
            panel.Add(tabs);
            panel.Add(help = Ui.Box("paint-help"));
            ui.Add(panel);
            Use(first);
            Help(false);
        }

        static VisualElement Spot(Color c, string look)
        {
            var e = Ui.Box(look);
            e.style.backgroundColor = c;
            return e;
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Está a escrever o nome: as teclas não mexem a câmara.</summary>
        public bool Typing
        {
            get
            {
                for (var e = panel.panel?.focusController?.focusedElement as VisualElement; e != null; e = e.parent) if (e == title) return true;
                return false;
            }
        }

        void Still(NavigationMoveEvent e)
        {
            e.StopPropagation();
            panel.focusController?.IgnoreEvent(e);
        }

        /// <summary>Deixa de escrever: as teclas voltam a mexer a câmara.</summary>
        public void Leave() { if (Typing) panel.focusController.focusedElement.Blur(); }

        bool Can(int b, int by)
        {
            int n = parts[b] + by, used = 0;
            foreach (int p in parts) if (p > 0) used++;
            return n >= 0 && n <= Paints.MaxParts && (parts[b] > 0 || by < 0 || used < Paints.MaxColours);
        }

        /// <summary>Põe ou tira uma parte de uma cor base.</summary>
        public void Add(int b, int by)
        {
            if (!Can(b, by)) return;
            parts[b] += by;
            Refresh();
        }

        /// <summary>Passa uma receita para a misturadora.</summary>
        public void Use(int[] recipe)
        {
            recipe.CopyTo(parts, 0);
            Refresh();
        }

        public bool Keep(string called)
        {
            if (!book.Keep(called, Colour)) return false;
            title.SetValueWithoutNotify("");
            Leave();
            Refresh();
            Help(reversed);
            return true;
        }

        void Refresh()
        {
            int id = Colour;
            for (int i = 0; i < Paints.Bases; i++)
            {
                counts[i].text = parts[i].ToString();
                less[i].SetEnabled(Can(i, -1));
                more[i].SetEnabled(Can(i, 1));
            }
            result.style.backgroundColor = id < 0 ? new Color(0.85f, 0.89f, 0.93f) : Paints.Of(id);
            name.text = id < 0 ? "Escolhe as partes" : Called(id);
            recipe.text = id < 0 ? "Até 3 cores, até 4 partes de cada." : Paints.Text(Paints.Parts(id));
            keep.SetEnabled(id >= 0 && title.value.Trim().Length > 0);
        }

        /// <summary>O nome que o jogador lhe deu, ou o do jogo.</summary>
        string Called(int id)
        {
            foreach (var e in book.Recipes) if (e.color == id) return e.name;
            return Paints.Name(id);
        }

        /// <summary>Diz em que ponto está a misturadora. brew = -1 quando não está a fazer nada.</summary>
        public void Tick(int now, int next, float brew)
        {
            int id = Colour;
            go.SetEnabled(id >= 0 && brew < 0 && id != now);
            string say = brew < 0 ? "A cabine está a pintar com: " + Called(now).ToLower() + "." : $"A misturar {Called(next).ToLower()}: {Mathf.Min(99, brew * 100):0}%";
            if (status.text != say) status.text = say;
        }

        /// <summary>No jogo fica à esquerda, onde aparecem os Detalhes das máquinas.</summary>
        internal void Place(float left)
        {
            if (panel.style.left.value.value == left) return;
            (panel.style.left, panel.style.right, panel.style.top) = (left, StyleKeyword.Auto, 70);
        }

        /// <summary>No jogo: o que diz por baixo do botão, e se a cor escolhida se pode mandar fazer.</summary>
        internal void Say(string text, bool can, string button)
        {
            go.SetEnabled(can);
            if (go.text != button) go.text = button;
            if (status.text != text) status.text = text;
        }

        // ---------- Ajuda ----------

        /// <summary>Mostra as combinações ou, ao contrário, as cores para escolher.</summary>
        public void Help(bool byColour)
        {
            reversed = byColour;
            for (int i = 0; i < 2; i++) modes[i].EnableInClassList("on", i == 1 == byColour);
            help.Clear();
            if (byColour) Colours(); else Mixes();
        }

        void Mixes()
        {
            var list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("paint-list");
            void Row(string called, int id, Action drop)
            {
                var p = Paints.Parts(id);
                var row = Ui.Box("row", "paint-row");
                row.Add(Spot(Paints.Of(id), "paint-spot"));
                var words = Ui.Box("grow");
                words.Add(Ui.Text(called, "paint-called", "one-line"));
                words.Add(Ui.Text(Paints.Text(p), "paint-mix", "wrap"));
                row.Add(words);
                if (drop != null) row.Add(Ui.Button("×", drop, "small", "paint-drop"));
                row.Add(Ui.Button("Usar", () => Use(p), "small", "paint-use"));
                list.Add(row);
            }
            foreach (var e in book.Recipes)
            {
                var mine = e;
                Row(e.name, e.color, () => { book.Drop(mine); Refresh(); Help(false); });
            }
            foreach (var r in Paints.Known) Row(r.name, r.id, null);
            help.Add(list);
        }

        void Colours()
        {
            var ids = new List<int>();
            foreach (var e in book.Recipes) if (!ids.Contains(e.color)) ids.Add(e.color);
            foreach (var r in Paints.Known) if (!ids.Contains(r.id)) ids.Add(r.id);
            if (!ids.Contains(picked)) picked = ids[0];
            var grid = Ui.Box("row", "swatches");
            foreach (int id in ids)
            {
                int c = id;
                var b = Ui.Button("", () => Pick(c), "swatch");
                b.style.backgroundColor = Paints.Of(id);
                b.tooltip = Called(id);
                b.EnableInClassList("on", id == picked);
                grid.Add(b);
            }
            help.Add(grid);
            help.Add(Ui.Text(Called(picked), "value"));
            help.Add(Ui.Text(Paints.Text(Paints.Parts(picked)), "muted", "wrap"));
            help.Add(Ui.Button("Passar para a misturadora", () => Use(Paints.Parts(picked)), "small", "paint-pass"));
        }

        /// <summary>Escolhe uma cor na ajuda, para ver as partes dela.</summary>
        public void Pick(int id)
        {
            picked = id;
            Help(true);
        }
    }
}
