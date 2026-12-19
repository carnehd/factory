using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Zona de testes dos chãos, sem o resto da fábrica (Factory.exe -chao). Um pavilhão com máquinas, tapete de rolos
    /// e paletes onde se troca de chão, ou se veem os seis lado a lado.
    /// </summary>
    public sealed class FloorsBench
    {
        public static readonly Vector3 Stage = new Vector3(0, 0, -1600);
        const float W = 24, D = 14;
        /// <summary>Camada das luzes do teto, que só se veem no reflexo.</summary>
        const int Ceiling = 30;
        /// <summary>Em vez de um só chão, os seis lado a lado.</summary>
        public const int Every = -1;

        public enum View { Geral, Rente, Perto }
        static readonly string[] ViewNames = { "Geral", "Rente", "De perto" };

        readonly Game game;
        Transform stage, props;
        GameObject floor;
        FloorMirror mirror;
        View view;

        VisualElement root, tags;
        Label title, text, use;
        readonly List<Button> finishButtons = new List<Button>(), viewButtons = new List<Button>();
        readonly List<Label> finishTags = new List<Label>();

        public int Shown { get; private set; }
        public GameObject Floor => floor;
        public FloorMirror Mirror => mirror;

        FloorsBench(Game game) { this.game = game; }

        /// <summary>Monta a zona em vez da fábrica.</summary>
        public static FloorsBench Start(Game game)
        {
            FactoryGrid.SetSize(FactoryGrid.MinWidth, FactoryGrid.MinHeight);
            game.rig = new CameraRig(Camera.main, Vector3.zero);
            var panel = game.GetComponent<UIDocument>().rootVisualElement;
            panel.pickingMode = PickingMode.Ignore;
            panel.AddToClassList("root");
            var b = new FloorsBench(game);
            b.Build();
            b.BuildUi(panel);
            game.rig.EnterShowroom(Stage, new Vector3(W / 2, 0, D / 2));
            // Começa pelos seis, para as texturas de todos ficarem logo na placa e a troca não engasgar.
            b.Show(Every);
            b.Look(View.Geral);
            return b;
        }

        // ---------- Pavilhão ----------

        void Build()
        {
            stage = new GameObject("Zona dos chãos").transform;
            stage.position = Stage;
            props = new GameObject("Pavilhão").transform;
            props.SetParent(stage, false);
            Walls();
            Roof();
            Machines();
            // Madeira e chapa a sério, tal como chegam nas encomendas.
            Load(new RawKind(RawForm.Tábua, Substance.Madeira), 24, new Vector3(8.6f, 0, 4.6f), 4);
            Load(new RawKind(RawForm.Chapa, Substance.Alumínio), 16, new Vector3(9.2f, 0, -4.9f), -8);
            Load(new RawKind(RawForm.Rolo, Substance.Madeira), 12, new Vector3(-8.8f, 0, -5.1f), 5);

            game.rig.cam.cullingMask &= ~(1 << Ceiling);
            mirror = new FloorMirror(game.rig.cam, Stage.y, 1 << Ceiling);
        }

        void Load(RawKind kind, int count, Vector3 at, float yaw)
        {
            var l = new RawLoad(kind, count, props);
            l.t.localPosition = at;
            l.t.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        /// <summary>Parede do fundo e da esquerda; as outras faltam, para se ver lá para dentro.</summary>
        void Walls()
        {
            var k = new Kit();
            const float h = 5;
            foreach (bool back in new[] { true, false })
            {
                float length = back ? W : D;
                // Ao comprido da parede, a partir do canto, e para dentro do pavilhão.
                Vector3 P(float s, float y, float inward) => back ? new Vector3(-W / 2 + s, y, D / 2 - inward) : new Vector3(-W / 2 + inward, y, D / 2 - s);
                Vector3 S(float l, float y, float d) => back ? new Vector3(l, y, d) : new Vector3(d, y, l);
                k.Box(P(length / 2, h / 2, -0.1f), S(length, h, 0.2f), Pal.WallLight);
                k.Box(P(length / 2, 0.5f, 0.02f), S(length, 1, 0.08f), Pal.WallDark);
                k.Box(P(length / 2, 1.03f, 0.03f), S(length, 0.07f, 0.12f), Pal.Yellow);
                for (float s = 0.2f; s < length; s += 0.4f) k.Box(P(s, (h + 1.05f) / 2, 0.02f), S(0.14f, h - 1.1f, 0.06f), Pal.WallLight);
                int bays = Mathf.RoundToInt(length / 4.8f);
                for (int i = 0; i <= bays; i++) k.Box(P(length * i / bays, h / 2, 0.12f), S(0.28f, h, 0.28f), Pal.SteelDark, 0.03f);
                for (int i = 0; i < bays; i++)
                {
                    float at = length * (i + 0.5f) / bays;
                    k.Box(P(at, 3.3f, 0.06f), S(2.6f, 1.5f, 0.12f), Pal.Charcoal, 0.03f);
                    for (int p = -1; p <= 1; p++)
                        for (int r = 0; r < 2; r++) k.Box(P(at + p * 0.82f, 3.3f + r * 0.68f - 0.34f, 0.11f), S(0.74f, 0.6f, 0.06f), Pal.Window);
                }
            }
            k.Build("Paredes", props);
        }

        /// <summary>Claraboias e candeeiros. Não tapam a vista: só existem para o espelho do chão.</summary>
        void Roof()
        {
            var sky = new Kit();
            for (int i = -3; i <= 3; i++)
                for (int j = -1; j <= 2; j++)
                    for (int p = -1; p <= 1; p++) sky.Box(new Vector3(i * 4.8f + p * 0.62f, 7.6f, j * 6f - 1), new Vector3(0.54f, 0.04f, 2.6f), Pal.GlowWarm);
            var lit = Mats.Copy("Glow");
            lit.SetTexture("_BaseMap", null);
            lit.SetTexture("_EmissionMap", null);
            lit.SetColor("_BaseColor", Color.black);
            lit.SetColor("_EmissionColor", new Color(0.92f, 0.97f, 1) * 2.4f);
            var mesh = sky.ToMesh("Claraboias", out _);
            var go = Kit.Show("Claraboias", props, mesh, lit);
            var beams = new Kit();
            for (int i = -3; i <= 3; i++) beams.Box(new Vector3(i * 4.8f + 2.4f, 7.2f, 1), new Vector3(0.22f, 0.35f, 26), Pal.SteelDark);
            for (int j = -1; j <= 2; j++) beams.Box(new Vector3(0, 7.5f, j * 6f + 2), new Vector3(34, 0.2f, 0.16f), Pal.SteelDark);
            var b = beams.Build("Vigas", props);
            foreach (var g in new[] { go, b })
            {
                g.layer = Ceiling;
                g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        void Machines()
        {
            var k = new Kit();
            Mill(k, new Vector3(-7.4f, 0, 4.9f), Pal.Blue);
            Mill(k, new Vector3(1.2f, 0, 4.9f), Pal.Green);
            Rollers(k, new Vector3(-3.1f, 0, 4.6f), 4.6f);
            Rollers(k, new Vector3(4.7f, 0, 4.6f), 3);
            // Bidões e cones.
            foreach (var (p, c) in new[] { (new Vector3(-11, 0, 0.6f), Pal.Blue), (new Vector3(-11.1f, 0, -0.2f), Pal.Blue), (new Vector3(-10.4f, 0, 0.3f), Pal.Red) })
            {
                k.Cyl(p, 0.3f, 0.3f, 0.86f, 20, c);
                foreach (float y in new[] { 0.02f, 0.28f, 0.56f, 0.82f }) k.Cyl(p + Vector3.up * y, 0.32f, 0.32f, 0.04f, 20, c);
            }
            foreach (var p in new[] { new Vector3(3.2f, 0, -3.6f), new Vector3(-4.6f, 0, -3.9f) })
            {
                k.Box(p + Vector3.up * 0.025f, new Vector3(0.4f, 0.05f, 0.4f), Pal.Orange, 0.01f);
                k.Cyl(p + Vector3.up * 0.05f, 0.14f, 0.09f, 0.2f, 14, Pal.Orange).Cyl(p + Vector3.up * 0.25f, 0.09f, 0.065f, 0.1f, 14, Pal.Cream).Cyl(p + Vector3.up * 0.35f, 0.065f, 0.03f, 0.13f, 14, Pal.Orange);
            }
            k.Build("Máquinas", props);
        }

        /// <summary>Centro de maquinação fechado, com janela, painel de comando e luz de estado.</summary>
        static void Mill(Kit k, Vector3 p, int color)
        {
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) k.Cyl(p + new Vector3(x * 1.15f, 0, z * 0.65f), 0.09f, 0.07f, 0.1f, 12, Pal.SteelDark);
            k.Box(p + new Vector3(0, 0.45f, 0), new Vector3(2.7f, 0.7f, 1.7f), Pal.Charcoal, 0.04f);
            k.Box(p + new Vector3(0, 1.5f, 0.05f), new Vector3(2.6f, 1.45f, 1.55f), Pal.Cream, 0.05f);
            k.Box(p + new Vector3(0, 0.86f, 0), new Vector3(2.66f, 0.12f, 1.66f), color, 0.02f);
            k.Box(p + new Vector3(-0.3f, 1.55f, -0.74f), new Vector3(1.3f, 1, 0.06f), Pal.SteelDark, 0.03f);
            k.Box(p + new Vector3(-0.3f, 1.6f, -0.78f), new Vector3(1, 0.7f, 0.03f), Pal.Window);
            k.Box(p + new Vector3(0.2f, 1.5f, -0.82f), new Vector3(0.05f, 0.5f, 0.05f), Pal.SteelLight, 0.01f);
            k.Box(p + new Vector3(0.9f, 1.6f, -0.86f), new Vector3(0.5f, 0.6f, 0.16f), Pal.Charcoal, 0.03f);
            k.Box(p + new Vector3(0.9f, 1.72f, -0.95f), new Vector3(0.38f, 0.24f, 0.02f), Pal.GlowBlue);
            for (int i = 0; i < 4; i++) k.Cyl(p + new Vector3(0.76f + i * 0.095f, 1.44f, -0.96f), 0.025f, 0.025f, 0.03f, 8, i == 0 ? Pal.Red : Pal.SteelLight);
            k.Cyl(p + new Vector3(1.05f, 2.22f, 0.5f), 0.03f, 0.03f, 0.2f, 8, Pal.Steel).Cyl(p + new Vector3(1.05f, 2.42f, 0.5f), 0.06f, 0.06f, 0.1f, 12, Pal.GlowGreen).Cyl(p + new Vector3(1.05f, 2.52f, 0.5f), 0.06f, 0.06f, 0.1f, 12, Pal.Yellow);
        }

        static void Rollers(Kit k, Vector3 p, float length)
        {
            foreach (int z in new[] { -1, 1 })
            {
                k.Box(p + new Vector3(0, 0.78f, z * 0.45f), new Vector3(length, 0.16f, 0.06f), Pal.SteelDark, 0.01f);
                int legs = Mathf.CeilToInt(length / 1.6f);
                for (int i = 0; i <= legs; i++)
                {
                    float x = -length / 2 + 0.15f + (length - 0.3f) * i / legs;
                    k.Box(p + new Vector3(x, 0.37f, z * 0.45f), new Vector3(0.08f, 0.7f, 0.08f), Pal.SteelDark, 0.01f);
                    k.Box(p + new Vector3(x, 0.015f, z * 0.45f), new Vector3(0.2f, 0.03f, 0.2f), Pal.Steel, 0.005f);
                    if (z < 0) k.Box(p + new Vector3(x, 0.25f, 0), new Vector3(0.05f, 0.05f, 0.9f), Pal.SteelDark);
                }
            }
            for (float x = -length / 2 + 0.12f; x < length / 2 - 0.05f; x += 0.17f) k.Rod(p + new Vector3(x, 0.8f, -0.44f), p + new Vector3(x, 0.8f, 0.44f), 0.055f, 14, Pal.SteelLight);
        }

        // ---------- Chão ----------

        /// <summary>Área de cada chão quando se veem os seis.</summary>
        public static Rect Patch(int i) => new Rect(-W / 2 + i % 3 * (W / 3), i < 3 ? 0 : -D / 2, W / 3, D / 2);

        /// <summary>Troca o chão do pavilhão. Com Every põe os seis lado a lado.</summary>
        public void Show(int which)
        {
            Shown = which;
            if (floor) Kit.DestroyTree(floor);
            floor = new GameObject("Chão");
            floor.transform.SetParent(stage, false);
            bool shiny = false;
            for (int i = 0; i < FloorFinish.All.Length; i++)
            {
                if (which != Every && which != i) continue;
                FloorFinish.All[i].Lay(which == Every ? Patch(i) : new Rect(-W / 2, -D / 2, W, D), floor.transform);
                shiny |= FloorFinish.All[i].Mirrors;
            }
            // Só na borda: por baixo do chão não pode haver nada, senão tapava o espelho.
            var k = new Kit();
            k.Box(new Vector3(0, -0.16f, -D / 2 - 0.06f), new Vector3(W + 0.24f, 0.3f, 0.12f), Pal.SteelDark);
            k.Box(new Vector3(W / 2 + 0.06f, -0.16f, 0), new Vector3(0.12f, 0.3f, D), Pal.SteelDark);
            k.Build("Borda", floor.transform);
            mirror.Set(shiny);

            bool every = which == Every;
            var f = every ? null : FloorFinish.All[which];
            title.text = every ? "Os seis lado a lado" : f.name;
            text.text = every ? "Clica num chão para o ver no pavilhão inteiro." : f.text;
            use.text = every ? "" : f.use;
            for (int i = 0; i < finishButtons.Count; i++) finishButtons[i].EnableInClassList("on", i == which || (every && i == FloorFinish.All.Length));
        }

        // ---------- Vistas ----------

        public void Look(View v)
        {
            view = v;
            // O painel tapa a esquerda do ecrã, por isso aponta-se um pouco para esse lado.
            if (v == View.Geral) game.rig.ShowFrom(Stage + new Vector3(-2.2f, 0.4f, 0), 27, -16, 34);
            else if (v == View.Rente) game.rig.ShowFrom(Stage + new Vector3(-1.6f, 0.7f, 2.2f), 13, -14, 11);
            else game.rig.ShowFrom(Stage + new Vector3(0.6f, 0, -0.9f), 4.6f, -20, 38);
            for (int i = 0; i < viewButtons.Count; i++) viewButtons[i].EnableInClassList("on", i == (int)v);
        }

        public void Tick()
        {
            game.rig.Tick(!PointerOverUi(), true);
            mirror.Follow();
            for (int i = 0; i < finishTags.Count; i++)
            {
                var tag = finishTags[i];
                if (tag.panel == null) continue;
                var r = Patch(i);
                Vector3 at = Stage + new Vector3(r.center.x, 0.1f, r.yMin + 0.8f);
                bool show = Shown == Every && Vector3.Dot(game.rig.cam.transform.forward, at - game.rig.cam.transform.position) > 0;
                tag.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) continue;
                Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(tag.panel, at, game.rig.cam);
                tag.style.left = p.x;
                tag.style.top = p.y;
            }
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
            tags = Ui.Box("layer");
            ui.Add(tags);
            foreach (var f in FloorFinish.All)
            {
                var tag = Ui.Text(f.name, "sr-tag", "mat-tag");
                finishTags.Add(tag);
                tags.Add(tag);
            }

            var left = Ui.Box("panel", "mat-panel");
            left.Add(Ui.Text("Chão da fábrica", "title"));
            var row = Ui.Box("row", "segment", "mat-two");
            for (int i = 0; i < FloorFinish.All.Length; i++)
            {
                int n = i;
                finishButtons.Add(Ui.Button(FloorFinish.All[i].name, () => Show(n), "small"));
                row.Add(finishButtons[i]);
            }
            left.Add(row);
            var all = Ui.Button("Os seis lado a lado", () => { Show(Every); Look(View.Geral); }, "small");
            finishButtons.Add(all);
            left.Add(all);
            left.Add(title = Ui.Text("", "value", "mat-sample"));
            left.Add(text = Ui.Text("", "muted", "wrap", "mat-sample-text"));
            left.Add(Ui.Text("No jogo", "section"));
            left.Add(use = Ui.Text("", "muted", "wrap", "mat-arrives"));
            left.Add(Ui.Text("Vista", "section"));
            row = Ui.Box("row", "segment");
            for (int i = 0; i < ViewNames.Length; i++)
            {
                int n = i;
                viewButtons.Add(Ui.Button(ViewNames[i], () => Look((View)n), "small"));
                row.Add(viewButtons[i]);
            }
            left.Add(row);
            left.Add(Ui.Button("Sair", () => Application.Quit(), "mat-exit"));
            ui.Add(left);
        }
    }
}
