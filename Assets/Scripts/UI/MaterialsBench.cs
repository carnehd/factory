using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Zona de testes das matérias-primas, sem o resto da fábrica (Factory.exe -materiais). Encomenda-se um material,
    /// numa forma e numa quantidade; chega um camião, a ponte rolante descarrega e a carga fica à vista num lugar.
    /// Ao lado há um mostruário com uma amostra de cada material.
    /// </summary>
    public sealed class MaterialsBench
    {
        public static readonly Vector3 Stage = new Vector3(0, 0, -1200);
        public const int Bays = Yard.Bays;
        const int OrdersView = -1, SamplesView = -2;

        public static readonly Substance[] Materials = { Substance.Madeira, Substance.Ferro, Substance.Alumínio, Substance.Areia };
        public static readonly RawForm[] Forms = { RawForm.Rolo, RawForm.Tábua, RawForm.Cubo, RawForm.Chapa, RawForm.Cilindro, RawForm.Barra, RawForm.Varão };
        public static readonly int[] Amounts = { 4, 8, 12, 16, 24 };
        static readonly float[] Speeds = { 1, 4 };
        static readonly string[] SpeedNames = { "Normal", "Rápida" };

        readonly Game game;
        readonly Label[] bayTags = new Label[Bays];
        Yard yard;
        readonly MaterialSamples samples = new MaterialSamples();

        // O que está escolhido no painel.
        Substance material = Substance.Madeira;
        RawForm form = RawForm.Rolo;
        int amount = 12, speed, view = OrdersView;

        Transform stage;
        float dt;

        VisualElement root, tags, formRow, orderPart, samplePart;
        Label arrives, status, sampleName, sampleText;
        Button orderButton, clearButton;
        readonly List<(Button b, Substance m)> materialButtons = new List<(Button, Substance)>();
        readonly List<(Button b, RawForm f)> formButtons = new List<(Button, RawForm)>();
        readonly List<(Button b, int n)> amountButtons = new List<(Button, int)>();
        readonly List<Button> speedButtons = new List<Button>(), viewButtons = new List<Button>(), sampleButtons = new List<Button>();
        readonly List<Label> sampleTags = new List<Label>();

        public int Arrived => yard.Arrived;
        public bool Busy => yard.Busy;
        public MaterialSamples Samples => samples;
        public RawLoad LoadAt(int bay) => yard.LoadAt(bay);

        MaterialsBench(Game game) { this.game = game; }

        /// <summary>Monta a zona em vez da fábrica.</summary>
        public static MaterialsBench Start(Game game)
        {
            FactoryGrid.SetSize(FactoryGrid.MinWidth, FactoryGrid.MinHeight);
            game.rig = new CameraRig(Camera.main, Vector3.zero);
            var panel = game.GetComponent<UIDocument>().rootVisualElement;
            panel.pickingMode = PickingMode.Ignore;
            panel.AddToClassList("root");
            var b = new MaterialsBench(game);
            b.Build();
            b.BuildUi(panel);
            game.rig.EnterShowroom(Stage + MaterialSamples.Offset * 0.5f, new Vector3(Mathf.Abs(MaterialSamples.Offset.x) * 0.5f + 9, 0, 6));
            game.rig.ShowFrom(Overview, 23, -16, 33);
            b.Refresh();
            b.Look(OrdersView);
            return b;
        }

        // ---------- Armazém ----------

        void Build()
        {
            stage = new GameObject("Zona de matérias-primas").transform;
            stage.position = Stage;
            var k = new Kit();
            Showroom.Floor(stage, 27, 13, k);
            k.Build("Base", stage);
            yard = new Yard(stage, Vector3.zero, 0) { Landed = Tag };
            samples.Build(stage);
        }

        void Tag(int bay)
        {
            var l = yard.LoadAt(bay);
            tags.Add(bayTags[bay] = Ui.Text(RawLoad.Title(l.kind, l.count), "sr-tag"));
            Refresh();
        }

        // ---------- Encomendas ----------

        public RawKind Chosen => material == Substance.Areia ? RawKind.Sand : new RawKind(form, material);

        bool Room => yard.Free > yard.Coming;

        /// <summary>Faz uma encomenda. Dá falso se já não houver lugar para ela.</summary>
        public bool Order(RawKind kind, int count)
        {
            if (!Room) return false;
            yard.Send(new List<(RawKind, int, int)> { (kind, count, 0) });
            Refresh();
            return true;
        }

        /// <summary>Tira tudo do chão. O que ainda vem a caminho continua a vir.</summary>
        public void Clear()
        {
            for (int i = 0; i < Bays; i++)
            {
                if (yard.LoadAt(i) == null) continue;
                yard.Take(i).Destroy();
                yard.Hold(i, false);
                bayTags[i].RemoveFromHierarchy();
                bayTags[i] = null;
            }
            Refresh();
        }

        // ---------- Vistas ----------

        static Vector3 Overview => Stage + new Vector3(-2.4f, 0.9f, 0.4f);

        Vector3 SamplesFrom => Stage + samples.Middle + new Vector3(-2.1f, -0.2f, 0);
        const float SamplesFar = 17.5f;

        /// <summary>As encomendas, todas as amostras ou só uma.</summary>
        public void Look(int what)
        {
            bool orders = what == OrdersView, jump = orders != (view == OrdersView);
            view = what;
            // As duas zonas ficam longe uma da outra: entre elas a câmara salta em vez de voar.
            if (jump) game.rig.ShowFrom(orders ? Overview : SamplesFrom, orders ? 23 : SamplesFar, orders ? -16 : -4, orders ? 33 : 28);
            if (orders) game.rig.ShowAt(Overview, 23);
            else if (what == SamplesView) game.rig.ShowAt(SamplesFrom, SamplesFar);
            else game.rig.ShowAt(Stage + samples.At(what) + new Vector3(-0.35f, 0.1f, 0), 3.4f);
            orderPart.style.display = orders ? DisplayStyle.Flex : DisplayStyle.None;
            samplePart.style.display = orders ? DisplayStyle.None : DisplayStyle.Flex;
            status.parent.style.display = orderPart.style.display;
            viewButtons[0].EnableInClassList("on", orders);
            viewButtons[1].EnableInClassList("on", !orders);
            for (int i = 0; i < sampleButtons.Count; i++) sampleButtons[i].EnableInClassList("on", i == what);
            sampleName.text = what >= 0 ? MaterialSamples.All[what].name : "Todas as amostras";
            sampleText.text = what >= 0 ? MaterialSamples.All[what].arrives : "Clica num material para o ver de perto e saber como chega à fábrica.";
        }

        public void LookAtOrders() => Look(OrdersView);
        public void LookAtSamples() => Look(SamplesView);

        public void Tick(float time)
        {
            game.rig.Tick(!PointerOverUi(), true);
            dt = time * Speeds[speed];
            yard.Tick(dt);
            for (int i = 0; i < Bays; i++) if (bayTags[i] != null) PutTag(bayTags[i], yard.LoadAt(i).t.position + Vector3.up * (yard.LoadAt(i).Height + 0.3f), view == OrdersView);
            for (int i = 0; i < sampleTags.Count; i++) PutTag(sampleTags[i], Stage + samples.TagAt(i), view == SamplesView);
            int coming = yard.Coming;
            string now = coming == 0 ? yard.Doing : $"{yard.Doing} {(coming == 1 ? "Falta 1 camião" : $"Faltam {coming} camiões")}.";
            if (status.text != now) status.text = now;
        }

        void PutTag(Label tag, Vector3 at, bool show)
        {
            if (tag.panel == null) return;
            show &= Vector3.Dot(game.rig.cam.transform.forward, at - game.rig.cam.transform.position) > 0;
            tag.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(tag.panel, at, game.rig.cam);
            tag.style.left = p.x;
            tag.style.top = p.y;
        }

        // ---------- Interface ----------

        public bool PointerOverUi()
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
            tags = Ui.Box("layer");
            ui.Add(tags);
            foreach (var s in MaterialSamples.All)
            {
                var tag = Ui.Text(s.name, "sr-tag", "mat-tag");
                sampleTags.Add(tag);
                tags.Add(tag);
            }

            var left = Ui.Box("panel", "mat-panel");
            left.Add(Ui.Text("Matérias-primas", "title"));
            var row = Ui.Box("row", "segment");
            viewButtons.Add(Ui.Button("Encomendas", LookAtOrders, "small"));
            viewButtons.Add(Ui.Button("Amostras", LookAtSamples, "small"));
            foreach (var b in viewButtons) row.Add(b);
            left.Add(row);

            orderPart = Ui.Box();
            orderPart.Add(Ui.Text("Material", "section"));
            row = Ui.Box("row", "segment", "mat-two");
            foreach (var m in Materials)
            {
                var b = Ui.Button(m.ToString(), () => { material = m; Refresh(); }, "small");
                materialButtons.Add((b, m));
                row.Add(b);
            }
            orderPart.Add(row);
            orderPart.Add(Ui.Text("Forma", "section"));
            formRow = Ui.Box("row", "segment", "mat-two");
            foreach (var f in Forms)
            {
                var b = Ui.Button("", () => { form = f; Refresh(); }, "small");
                formButtons.Add((b, f));
                formRow.Add(b);
            }
            orderPart.Add(formRow);
            orderPart.Add(Ui.Text("Quantidade", "section"));
            row = Ui.Box("row", "segment");
            foreach (int n in Amounts)
            {
                var b = Ui.Button(n.ToString(), () => { amount = n; Refresh(); }, "small");
                amountButtons.Add((b, n));
                row.Add(b);
            }
            orderPart.Add(row);
            orderPart.Add(arrives = Ui.Text("", "muted", "wrap", "mat-arrives"));
            orderPart.Add(orderButton = Ui.Button("Encomendar", () => Order(Chosen, amount), "primary"));
            orderPart.Add(clearButton = Ui.Button("Esvaziar a zona", Clear));
            orderPart.Add(Ui.Text("Velocidade da entrega", "section"));
            row = Ui.Box("row", "segment");
            for (int i = 0; i < Speeds.Length; i++)
            {
                int n = i;
                var b = Ui.Button(SpeedNames[i], () => { speed = n; Refresh(); }, "small");
                speedButtons.Add(b);
                row.Add(b);
            }
            orderPart.Add(row);
            left.Add(orderPart);

            samplePart = Ui.Box();
            samplePart.Add(sampleName = Ui.Text("", "value", "mat-sample"));
            samplePart.Add(sampleText = Ui.Text("", "muted", "wrap", "mat-sample-text"));
            row = Ui.Box("row", "segment", "mat-two");
            for (int i = 0; i < MaterialSamples.All.Length; i++)
            {
                int n = i;
                var b = Ui.Button(MaterialSamples.All[i].name, () => Look(n), "small");
                sampleButtons.Add(b);
                row.Add(b);
            }
            samplePart.Add(row);
            samplePart.Add(Ui.Button("Ver todas", LookAtSamples));
            left.Add(samplePart);
            left.Add(Ui.Button("Sair", () => Application.Quit(), "mat-exit"));
            ui.Add(left);

            var info = Ui.Box("panel", "mat-status");
            info.Add(status = Ui.Text("", "value"));
            ui.Add(info);
        }

        /// <summary>Acerta os botões com o que está escolhido. A areia só chega de uma maneira.</summary>
        void Refresh()
        {
            bool sand = material == Substance.Areia;
            foreach (var (b, m) in materialButtons) b.EnableInClassList("on", m == material);
            foreach (var (b, f) in formButtons)
            {
                b.text = sand ? "Caixas" : RawLoad.FormName(f, material);
                b.style.display = sand && f != RawForm.Cubo ? DisplayStyle.None : DisplayStyle.Flex;
                b.EnableInClassList("on", sand || f == form);
            }
            foreach (var (b, n) in amountButtons) b.EnableInClassList("on", n == amount);
            for (int i = 0; i < speedButtons.Count; i++) speedButtons[i].EnableInClassList("on", i == speed);
            bool room = Room;
            arrives.text = RawLoad.Arrives(Chosen) + (room ? "" : " Os 8 lugares estão ocupados: esvazia a zona para encomendar mais.");
            orderButton.SetEnabled(room);
            clearButton.SetEnabled(System.Array.Exists(bayTags, b => b != null));
        }
    }
}
