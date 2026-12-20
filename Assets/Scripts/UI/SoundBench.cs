using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Zona de testes dos sons das máquinas, sem o resto da fábrica (Factory.exe -sons). Escolhe-se a máquina e o
    /// material, e ela trabalha com os tempos do jogo. Também se pode ouvir uma fábrica com muitas, ao perto e ao longe.
    /// </summary>
    public sealed class SoundBench
    {
        public static readonly Vector3 Stage = new Vector3(0, 0, -2400);
        const float S = PartItem.Scale, W = 34, D = 24;
        public static readonly int[] Crowds = { 1, 10, 40 };
        static readonly (string name, float dist)[] Places = { ("Perto", 4.6f), ("Médio", 15), ("Longe", 45) };
        static readonly string[] Paces = { "Peça a peça", "Sem parar" };
        /// <summary>Segundos entre uma peça sair e a seguinte entrar. No primeiro caso a máquina tem tempo de parar.</summary>
        static readonly float[] Gaps = { 3, 0.25f };

        /// <summary>Uma máquina a trabalhar sozinha, com o mesmo ciclo e os mesmos tempos de MachineCore.</summary>
        sealed class Station
        {
            /// <summary>A velocidade dos tapetes, e do meio da célula à borda.</summary>
            const float Feed = 1.6f, Edge = 0.5f, Out = 1.1f;
            enum Phase { Wait, In, Work, Out }

            public readonly Transform t;
            public readonly MachineSound sound;
            readonly SoundBench bench;
            readonly ToolStep step;
            readonly RobotArm arm;
            readonly ToolVisual tool;
            readonly Transform tray;
            readonly List<PartItem> parts = new List<PartItem>();
            PartShape raw;
            StepResult result;
            Phase phase = Phase.Wait;
            float time, wait, rest;
            bool swapped;
            public SoundStuff stuff;
            public bool Working => phase == Phase.Work;
            public int Done { get; private set; }

            public Station(SoundBench bench, ToolType type, SoundStuff stuff, Vector3 at, float wait, int color)
            {
                (this.bench, this.stuff, this.wait) = (bench, stuff, wait);
                t = new GameObject("Máquina").transform;
                t.SetParent(bench.stage, false);
                t.localPosition = at;
                step = new ToolStep { type = type, offcut = Offcut.Saida1 };
                if (type == ToolType.Lamina) (step.tilt, step.yaw) = (90, 90);
                var bp = new MachineBlueprint { name = Tools.Name(type), color = color, steps = { step } };
                MachineModel.Body(bp, t);
                arm = RobotArm.For(bp, t);
                tool = new ToolVisual(step, t);
                tool.Rest(arm, 1);
                tray = new GameObject("Peças").transform;
                tray.SetParent(t, false);
                sound = bench.sounds.Add(t, type, stuff);
            }

            /// <summary>O cobre e o plástico ainda não são peças do jogo: usa-se a forma do alumínio com outra textura.</summary>
            static Substance Like(SoundStuff m) => m == SoundStuff.Madeira ? Substance.Madeira : m == SoundStuff.Ferro ? Substance.Ferro : Substance.Alumínio;

            PartItem Part(PartShape shape, Vector3 at)
            {
                var p = new PartItem(shape, tray);
                p.t.localPosition = at;
                var r = p.t.GetComponent<MeshRenderer>();
                if (stuff >= SoundStuff.Cobre)
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = Mats.Sample(stuff == SoundStuff.Cobre ? "Copper" : "Plastic");
                    r.sharedMaterials = mats;
                }
                parts.Add(p);
                return p;
            }

            void Clear()
            {
                foreach (var p in parts) p.Destroy();
                parts.Clear();
            }

            void Enter()
            {
                stuff = bench.Next(this);
                sound.stuff = stuff;
                raw = PartShape.Raw(new RawKind(step.type == ToolType.Lamina ? RawForm.Barra : RawForm.Cubo, Like(stuff)));
                result = Processor.ApplyCached(raw, step);
                Clear();
                Part(raw, ToolVisual.Center(raw));
                (phase, time, swapped) = (Phase.In, 0, false);
            }

            public void Tick(float dt)
            {
                time += dt;
                sound.load = 0;
                if (phase != Phase.Work && rest < 1)
                {
                    rest = Mathf.Min(1, rest + dt / 0.45f);
                    tool.Rest(arm, Mathf.SmoothStep(0, 1, rest));
                }
                switch (phase)
                {
                    case Phase.Wait:
                        sound.busy = false;
                        if (time < wait) return;
                        Enter();
                        break;
                    case Phase.In:
                        sound.busy = true;
                        tray.localPosition = Vector3.forward * Mathf.Min(0, time * Feed - Edge);
                        if (time * Feed < Edge) return;
                        arm.Mark();
                        (phase, time) = (Phase.Work, 0);
                        break;
                    case Phase.Work:
                    {
                        float u = Mathf.Min(1, time / Tools.Duration(step.type, raw.substance));
                        tool.Pose(raw, u, arm);
                        sound.load = MachineSound.Load(step.type, u);
                        if (!swapped && u >= ToolVisual.SwapAt(step.type) && !result.missed)
                        {
                            swapped = true;
                            Clear();
                            Vector3 c = ToolVisual.Center(raw);
                            Part(result.main, c + result.mainCenter * S);
                            if (result.offcut != null) Part(result.offcut, c + result.offcutCenter * S);
                        }
                        if (u < 1) return;
                        arm.Mark();
                        (phase, time, rest) = (Phase.Out, 0, 0);
                        Done++;
                        break;
                    }
                    case Phase.Out:
                        sound.busy = false;
                        tray.localPosition = Vector3.forward * (time * Feed);
                        if (time * Feed < Out) return;
                        Clear();
                        (phase, time, wait) = (Phase.Wait, 0, Gaps[bench.pace]);
                        break;
                }
            }

            public void Destroy()
            {
                bench.sounds.Remove(sound);
                Clear();
                Kit.DestroyTree(t.gameObject);
            }
        }

        readonly Game game;
        readonly List<Station> stations = new List<Station>();
        Transform stage;
        MachineSounds sounds;
        ToolType tool = ToolType.Lamina;
        SoundStuff stuff = SoundStuff.Madeira;
        int pace, crowd, place;
        /// <summary>Muda de material a cada peça, para os comparar.</summary>
        bool tour, started;

        VisualElement root;
        Label status;
        Slider slider;
        Button mute, tourButton;
        readonly List<Button> toolButtons = new List<Button>(), stuffButtons = new List<Button>(), paceButtons = new List<Button>(), crowdButtons = new List<Button>(), placeButtons = new List<Button>();

        public MachineSounds Sounds => sounds;
        public int Machines => stations.Count;
        /// <summary>A máquina que se está a ouvir, quando é só uma.</summary>
        public MachineSound Alone => stations.Count == 1 ? stations[0].sound : null;
        public int Done => stations.Count == 0 ? 0 : stations[0].Done;

        SoundBench(Game game) { this.game = game; }

        /// <summary>Monta a zona em vez da fábrica.</summary>
        public static SoundBench Start(Game game)
        {
            FactoryGrid.SetSize(FactoryGrid.MinWidth, FactoryGrid.MinHeight);
            game.rig = new CameraRig(Camera.main, Vector3.zero);
            var panel = game.GetComponent<UIDocument>().rootVisualElement;
            panel.pickingMode = PickingMode.Ignore;
            panel.AddToClassList("root");
            var b = new SoundBench(game);
            b.stage = new GameObject("Zona dos sons").transform;
            b.stage.position = Stage;
            var k = new Kit();
            Showroom.Floor(b.stage, (int)W, (int)D, k);
            k.Build("Base", b.stage);
            b.sounds = new MachineSounds(Camera.main.transform);
            // Todos de uma vez, para depois mudar de material sem paragens.
            foreach (var t in MachineVoices.Ready) foreach (SoundStuff m in System.Enum.GetValues(typeof(SoundStuff))) MachineSounds.Prepare(t, m);
            b.BuildUi(panel);
            game.rig.EnterShowroom(Stage, new Vector3(W / 2, 0, D / 2));
            b.Place(0);
            b.Fill();
            return b;
        }

        // ---------- Escolhas ----------

        /// <summary>Monta as máquinas: uma só, ou várias com ferramentas, materiais e ritmos misturados.</summary>
        void Fill()
        {
            foreach (var s in stations) s.Destroy();
            stations.Clear();
            int n = Crowds[crowd];
            if (n == 1) stations.Add(new Station(this, tool, stuff, Vector3.zero, 0.4f, 0));
            else
            {
                int wide = n == 10 ? 5 : 8, deep = n / wide, kinds = MachineVoices.Ready.Length;
                for (int i = 0; i < n; i++)
                {
                    var at = new Vector3((i % wide - (wide - 1) / 2f) * 3.4f, 0, (i / wide - (deep - 1) / 2f) * 3.8f);
                    stations.Add(new Station(this, MachineVoices.Ready[(i + i / wide) % kinds], (SoundStuff)(i * 3 % 5), at, 0.3f + i * 0.37f % 2.9f, i % 6));
                }
            }
            Refresh();
        }

        /// <summary>Material da peça seguinte.</summary>
        SoundStuff Next(Station s)
        {
            if (stations.Count != 1) return s.stuff;
            if (tour && started) stuff = (SoundStuff)(((int)stuff + 1) % 5);
            started = true;
            Refresh();
            return stuff;
        }

        public void Choose(ToolType t) { tool = t; started = false; crowd = 0; Fill(); }
        public void Choose(SoundStuff m) { stuff = m; tour = false; started = false; crowd = 0; Fill(); }
        public void Pace(int p) { pace = p; Refresh(); }
        public void Crowded(int c) { crowd = c; tour = false; Fill(); if (c > 0 && place == 0) Place(1); }
        public void Tour() { tour = !tour; started = false; if (tour) stuff = SoundStuff.Madeira; crowd = 0; Fill(); }

        /// <summary>Distância da câmara, que é onde estão os ouvidos.</summary>
        public void Place(int i)
        {
            place = i;
            game.rig.ShowFrom(Stage + new Vector3(i == 0 ? -0.9f : 0, 0.75f, 0), Places[i].dist, -34, i == 0 ? 20 : 32);
            Refresh();
        }

        public void Tick(float dt)
        {
            foreach (var s in stations) s.Tick(dt);
            sounds.Tick(dt);
            game.rig.Tick(!PointerOverUi(), true);
            string now = stations.Count == 1
                ? $"{Tools.Name(tool)} em {stuff.ToString().ToLower()}: {(sounds.Playing == 0 ? "parada" : stations[0].sound.load > 0 ? "a trabalhar" : stations[0].sound.On ? "ligada" : "a parar")}"
                : $"{stations.Count} máquinas, ouvem-se as {sounds.Playing} mais fortes";
            if (status.text != now) status.text = now;
        }

        // ---------- Interface ----------

        bool PointerOverUi()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (root.panel == null || mouse == null) return false;
            Vector2 m = mouse.position.ReadValue();
            var hit = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(m.x, Screen.height - m.y)));
            return hit != null && hit != root && hit != root.panel.visualTree;
        }

        void BuildUi(VisualElement root)
        {
            this.root = root;
            var ui = Ui.Box("showroom");
            root.Insert(0, ui);
            var left = Ui.Box("panel", "mat-panel");
            left.Add(Ui.Text("Sons das máquinas", "title"));

            VisualElement Row(string title, List<Button> keep, int count, System.Func<int, string> name, System.Action<int> click, string extra = null)
            {
                if (title != null) left.Add(Ui.Text(title, "section"));
                var row = extra == null ? Ui.Box("row", "segment") : Ui.Box("row", "segment", extra);
                for (int i = 0; i < count; i++)
                {
                    int n = i;
                    var b = Ui.Button(name(i), () => click(n), "small");
                    keep.Add(b);
                    row.Add(b);
                }
                left.Add(row);
                return row;
            }

            Row("Máquina", toolButtons, MachineVoices.Ready.Length, i => Tools.Name(MachineVoices.Ready[i]), i => Choose(MachineVoices.Ready[i]));
            var mats = Row("Material", stuffButtons, 5, i => ((SoundStuff)i).ToString(), i => Choose((SoundStuff)i), "mat-two");
            mats.Add(tourButton = Ui.Button("Todos seguidos", Tour, "small"));
            Row("Ritmo", paceButtons, Paces.Length, i => Paces[i], Pace);
            Row("Quantas máquinas", crowdButtons, Crowds.Length, i => Crowds[i].ToString(), Crowded);
            Row("Distância", placeButtons, Places.Length, i => Places[i].name, Place);

            left.Add(Ui.Text("Volume", "section"));
            var box = Ui.Box("slide");
            slider = new Slider(0, 1) { fill = true };
            slider.SetValueWithoutNotify(MachineSounds.Volume);
            slider.RegisterValueChangedCallback(e => { MachineSounds.Volume = e.newValue; if (MachineSounds.Muted) { MachineSounds.Muted = false; Refresh(); } });
            box.Add(slider);
            left.Add(box);
            left.Add(mute = Ui.Button("", () => { MachineSounds.Muted = !MachineSounds.Muted; Refresh(); }, "small"));
            left.Add(Ui.Button("Sair", () => Application.Quit(), "mat-exit"));
            ui.Add(left);

            var info = Ui.Box("panel", "mat-status");
            info.Add(status = Ui.Text("", "value"));
            ui.Add(info);
        }

        /// <summary>Acerta os botões com o que está escolhido.</summary>
        void Refresh()
        {
            bool one = crowd == 0;
            for (int i = 0; i < toolButtons.Count; i++) toolButtons[i].EnableInClassList("on", one && MachineVoices.Ready[i] == tool);
            for (int i = 0; i < stuffButtons.Count; i++) stuffButtons[i].EnableInClassList("on", one && (int)stuff == i);
            for (int i = 0; i < paceButtons.Count; i++) paceButtons[i].EnableInClassList("on", i == pace);
            for (int i = 0; i < crowdButtons.Count; i++) crowdButtons[i].EnableInClassList("on", i == crowd);
            for (int i = 0; i < placeButtons.Count; i++) placeButtons[i].EnableInClassList("on", i == place);
            tourButton.EnableInClassList("on", one && tour);
            mute.EnableInClassList("on", MachineSounds.Muted);
            mute.text = MachineSounds.Muted ? "Voltar a ouvir" : "Silêncio";
        }
    }
}
