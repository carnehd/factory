using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Painel do forno na zona de testes: formas prontas, as que o jogador já guardou na Oficina, e as mesmas escolhas do
    /// passo Molde, para se ver o molde a mudar.
    /// </summary>
    public sealed class FurnacePanel
    {
        static ToolStep Make(TurnProfile p, float x, float y, float z = 0.5f, bool hollow = false, float tip = 0.5f, params float[] radii) =>
            new ToolStep { type = ToolType.Molde, profile = p, size = new Vector3(x, y, z), hollow = hollow, tip = tip, radii = radii.Length > 0 ? radii : null };

        public static readonly (string name, ToolStep step)[] Ready =
        {
            ("Garrafa", RealFurnace.Bottle()),
            ("Jarra", Make(TurnProfile.Desenho, 0.6f, 0.8f, 0.6f, true, 0.5f, 0.6f, 0.85f, 1, 0.9f, 0.65f, 0.45f, 0.4f, 0.5f, 0.65f)),
            ("Copo", Make(TurnProfile.Cilindro, 0.4f, 0.5f, 0.4f, true)),
            ("Taça", Make(TurnProfile.Desenho, 0.9f, 0.4f, 0.9f, true, 0.5f, 0.45f, 0.62f, 0.74f, 0.83f, 0.89f, 0.94f, 0.97f, 0.99f, 1)),
            ("Bola", Make(TurnProfile.Esfera, 0.55f, 0.55f, 0.55f)),
            ("Cone", Make(TurnProfile.Cone, 0.7f, 0.7f, 0.7f, false, 0.3f)),
            ("Bloco", Make(TurnProfile.Bloco, 0.6f, 0.4f, 0.5f)),
            ("Placa", Make(TurnProfile.Bloco, 1, 0.1f, 0.8f)),
            ("Bola grande", Make(TurnProfile.Esfera, 1, 1, 1))
        };
        static readonly TurnProfile[] kinds = { TurnProfile.Bloco, TurnProfile.Cilindro, TurnProfile.Cone, TurnProfile.Esfera, TurnProfile.Desenho };

        readonly VisualElement panel, props;
        readonly Label status, bar, stock;
        readonly VisualElement level;
        readonly Action<ToolStep> changed;
        readonly List<Button> ready = new List<Button>();
        readonly List<Action> sync = new List<Action>();
        /// <summary>Formas que o jogador guardou na Oficina. São só cópias.</summary>
        public readonly List<(string name, ToolStep step)> mine = new List<(string, ToolStep)>();
        ToolStep step;
        public ToolStep Step => step;
        int told = -1, has = -1;

        /// <param name="saved">Ficheiro das máquinas do jogador, só para ler, ou null.</param>
        public FurnacePanel(VisualElement ui, string saved, Action<ToolStep> changed)
        {
            this.changed = changed;
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Forno de vidro", "title"));
            panel.Add(status = Ui.Text("", "muted", "wrap"));
            // Areia que há na cuba, igual ao mostrador do forno.
            var head = Ui.Box("row", "between");
            head.style.marginTop = 8;
            head.Add(Ui.Text("Areia na cuba"));
            head.Add(stock = Ui.Text("", "value"));
            panel.Add(head);
            var rail = Ui.Box();
            rail.style.height = 10;
            rail.style.marginTop = 4;
            rail.style.backgroundColor = new Color(0.9f, 0.93f, 0.96f);
            rail.style.overflow = Overflow.Hidden;
            rail.Add(level = Ui.Box());
            level.style.height = 10;
            foreach (var e in new[] { rail, level }) e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = 5;
            panel.Add(rail);
            panel.Add(Ui.Text("Experimenta uma forma", "section"));
            Mine(saved);
            var row = Grid();
            for (int i = 0; i < Ready.Length; i++) Add(row, Ready[i]);
            if (mine.Count > 0)
            {
                panel.Add(Ui.Text("Guardadas na Oficina", "section"));
                row = Grid();
                foreach (var m in mine) Add(row, m);
            }
            panel.Add(Ui.Text("Molde", "section"));
            panel.Add(props = Ui.Box());
            panel.Add(bar = Ui.Text("", "muted", "wrap"));
            ui.Add(panel);
            Use(0);
        }

        VisualElement Grid()
        {
            var row = Ui.Box("row", "segment", "tight", "two-lines");
            panel.Add(row);
            return row;
        }

        void Add(VisualElement row, (string name, ToolStep step) shape)
        {
            int n = ready.Count;
            var b = Ui.Button(shape.name, () => Use(n), "small");
            b.tooltip = shape.name;
            b.style.overflow = Overflow.Hidden;
            ready.Add(b);
            row.Add(b);
        }

        /// <summary>Lê as máquinas guardadas a partir de uma cópia, para nunca mexer no ficheiro do jogador.</summary>
        void Mine(string path)
        {
            if (path == null || !File.Exists(path)) return;
            try
            {
                string copy = Path.Combine(Application.temporaryCachePath, "maquinas-forno.json");
                File.Copy(path, copy, true);
                foreach (var m in new BlueprintLibrary(copy).items)
                {
                    var s = m.steps.Find(x => x.type == ToolType.Molde);
                    if (s != null && mine.Count < 6) mine.Add((m.name, s.Clone()));
                }
                File.Delete(copy);
            }
            catch (Exception e) { Debug.LogWarning("Não consegui ler as formas guardadas: " + e.Message); }
        }

        /// <summary>Escolhe uma das formas prontas, e depois as do jogador.</summary>
        public void Use(int i)
        {
            step = (i < Ready.Length ? Ready[i].step : mine[i - Ready.Length].step).Clone();
            for (int b = 0; b < ready.Count; b++) ready[b].EnableInClassList("on", b == i);
            Build();
            changed(step);
        }

        /// <summary>O jogador mexeu numa medida: já não é a forma pronta.</summary>
        void Own(bool rebuild)
        {
            foreach (var b in ready) b.RemoveFromClassList("on");
            if (rebuild) Build();
            else Note();
            changed(step);
        }

        void Build()
        {
            props.Clear();
            sync.Clear();
            var s = step;
            bool block = s.profile == TurnProfile.Bloco;
            Choice(Array.ConvertAll(kinds, p => p.ToString()), () => Array.IndexOf(kinds, s.profile), i => s.profile = kinds[i]);
            Slide(block ? "Largura" : "Diâmetro", 5, " cm", () => s.size.x * 100, v => s.size.x = v / 100);
            if (s.profile != TurnProfile.Esfera) Slide("Altura", 5, " cm", () => s.size.y * 100, v => s.size.y = v / 100);
            if (block) Slide("Fundo", 5, " cm", () => s.size.z * 100, v => s.size.z = v / 100);
            if (s.profile == TurnProfile.Cone) Slide("Largura do topo", 0, " cm", () => s.tip * s.size.x * 100, v => s.tip = Mathf.Min(1, v / (s.size.x * 100)));
            if (s.profile == TurnProfile.Desenho)
            {
                var canvas = new ProfileCanvas(s, null, () => Own(false));
                canvas.style.height = 190;
                canvas.style.marginTop = 6;
                props.Add(canvas);
                Choice(new[] { "Curva", "Reta" }, () => s.straight ? 1 : 0, i => s.straight = i == 1);
            }
            if (s.profile != TurnProfile.Esfera) Choice(new[] { "Cheio", "Oco" }, () => s.hollow ? 1 : 0, i => s.hollow = i == 1);
            Note();
        }

        void Note()
        {
            bar.text = step.hollow && !Processor.CanBeHollow(step) ? "Com estas medidas a peça é fina demais para ser oca: sai cheia." : "";
            bar.style.display = bar.text == "" ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void Choice(string[] names, Func<int> get, Action<int> set)
        {
            var row = Ui.Box("row", "segment");
            row.style.marginTop = 6;
            row.EnableInClassList("tight", names.Length > 3);
            row.EnableInClassList("two-lines", names.Length > 4);
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                var b = Ui.Button(names[i], () => { set(k); Own(true); }, "small");
                b.EnableInClassList("on", get() == i);
                row.Add(b);
            }
            props.Add(row);
        }

        void Slide(string label, float min, string unit, Func<float> get, Action<float> set)
        {
            var box = Ui.Box("slide");
            var head = Ui.Box("row", "between");
            head.Add(Ui.Text(label));
            var value = Ui.Text("", "value");
            head.Add(value);
            box.Add(head);
            var slider = new Slider(min, 100) { fill = true };
            void Read()
            {
                slider.SetValueWithoutNotify(get());
                value.text = get().ToString("0") + unit;
            }
            Read();
            sync.Add(Read);
            slider.RegisterValueChangedCallback(e =>
            {
                set(Mathf.Clamp(Mathf.Round(e.newValue), min, 100));
                foreach (var r in sync) r();
                Own(false);
            });
            box.Add(slider);
            props.Add(box);
        }

        /// <param name="left">Peças que a areia da cuba ainda dá.</param>
        public void Tell(RealFurnace.Phase phase, int left, float full)
        {
            level.style.width = Length.Percent(full * 100);
            level.style.backgroundColor = left == 0 ? new Color(0.86f, 0.3f, 0.24f) : left == 1 ? new Color(1, 0.76f, 0.13f) : new Color(0.13f, 0.63f, 0.53f);
            if (told == (int)phase && has == left) return;
            (told, has) = ((int)phase, left);
            status.text = RealFurnace.Says[told] + ".";
            stock.text = left == 0 ? "falta areia" : left == 1 ? "dá para 1 peça" : $"dá para {left} peças";
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
