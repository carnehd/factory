using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Factory.exe -linha: uma fábrica à parte só com uma linha de robôs, para comparar no mesmo sítio o desenho de antes com o
    /// que aguenta muitas máquinas (Crowd).
    /// </summary>
    static class CrowdTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-linha") >= 0;
        const int Robots = 30, Row = 12;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            bool made = !g.grid.entities.Exists(e => e is Belt || e is Machine);
            if (made) Build(g);
            Crowd.Set(true, true, true, true);
            Panel(g);
            Look(g, 0);
            if (!made) return;
            // Começa já com peças em toda a linha, para os robôs estarem a trabalhar.
            var cube = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira));
            foreach (var e in g.grid.entities.ToArray()) if (e is Belt b && b.cell.x > 5 && b.HasRoom(null, b.cell, 1)) b.Enter(new PartItem(cube, g.world), b.cell, 1, 0);
            for (int i = 0; i < 400; i++) g.Simulate(0.05f);
        }

        static ToolStep Hole(int i) => new ToolStep { type = ToolType.Broca, diameter = 0.05f, amount = 0.35f, pos = new Vector3(0.2f + 0.15f * (i % 5), 0.5f, 0.2f + 0.15f * (i / 5)) };

        static void Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.ResizeWarehouse(Robots * 2 + 10, 24);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            for (int i = 0; i < 2; i++) if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(wood, at, rot, g.world); g.warehouse.Store(wood, Warehouse.LoadSize * 2); }
            g.SetRaw(wood);
            while (g.warehouse.trucks.Count < 4) g.warehouse.AddTruck(g.warehouse.trucks.Count % 2);
            g.PlaceDock(wood, C(1, Row), 1);
            InspectorTrial.Line(g, C(2, Row), C(4, Row));
            for (int i = 0; i < Robots; i++)
            {
                var b = (i % 6) switch
                {
                    0 => ReachTrial.Make("Furo " + (i / 6 + 1), 1, Hole(i / 6)),
                    1 => ReachTrial.Make("Rodar um quarto", 3, new ToolStep { type = ToolType.Rotador, axis = 1, angle = 90 }),
                    2 => ReachTrial.Make("Cortar a aresta " + (i / 6 + 1), 0, new ToolStep { type = ToolType.Lamina, tilt = 45, yaw = i / 6 % 2 * 180, pos = new Vector3(i / 6 % 2 == 0 ? 0.92f : 0.08f, 0.92f, 0.5f) }),
                    3 => ReachTrial.Make("Lixar o topo", 2, new ToolStep { type = ToolType.Lixa, faces = 1 }),
                    4 => ReachTrial.Make("Rasgo " + (i / 6 + 1), 4, new ToolStep { type = ToolType.Fresa, path = MillPath.Circulo, diameter = 0.05f, depth = 0.05f, size = new Vector3(0.7f - i / 6 * 0.1f, 1, 0.7f - i / 6 * 0.1f) }),
                    _ => ReachTrial.Make("Lixar os lados", 5, new ToolStep { type = ToolType.Lixa, faces = 2 }),
                };
                g.library.Save(b);
                g.PlaceMachine(b, C(5 + i * 2, Row), 1);
                InspectorTrial.Line(g, C(6 + i * 2, Row), C(6 + i * 2, Row));
            }
            g.PlaceBin(C(5 + Robots * 2, Row), 0);
            g.RefreshBelts();
        }

        /// <summary>As vistas dos botões. A última apanha o bloco.</summary>
        internal static readonly (string name, float dist, float yaw, float pitch)[] Views = { ("Perto", 5, -20, 28), ("16 m", 16, -20, 30), ("30 m", 30, -20, 32), ("60 m", 60, -20, 35), ("120 m", 120, -20, 40) };
        internal static void Look(Game g, int i) => g.rig.LookAt(FactoryGrid.World(new Vector2Int(i == 0 ? 9 : Mathf.Min(5 + Robots, 9 + i * 8), Row)) + Vector3.up * 0.7f, Views[i].dist, Views[i].yaw, Views[i].pitch);

        internal static VisualElement panel;

        static void Panel(Game g)
        {
            var p = panel = Ui.Box("panel", "dk");
            (p.style.left, p.style.top, p.style.width) = (16, 16, 292);
            p.Add(Ui.Text("Comparar", "title"));
            var on = new[] { true, true, true, true };
            var names = new[] { "Robôs desenhados de uma vez", "Versões de longe", "Parar o que não se vê", "Sombras automáticas" };
            var rows = new Button[4];
            var both = Ui.Box("row");
            Button before = null, after = null;
            void Apply()
            {
                Crowd.Set(on[0], on[1], on[2], on[3]);
                for (int i = 0; i < 4; i++) { Lit(rows[i], on[i]); rows[i].text = names[i] + (on[i] ? ": sim" : ": não"); }
                Lit(before, !Array.Exists(on, x => x));
                Lit(after, Array.TrueForAll(on, x => x));
            }
            void Lit(Button b, bool yes)
            {
                b.style.backgroundColor = yes ? new Color(1, 0.76f, 0.17f) : new StyleColor(StyleKeyword.Null);
                b.style.color = yes ? new Color(0.13f, 0.1f, 0.02f) : new StyleColor(StyleKeyword.Null);
            }
            void All(bool v) { Array.Fill(on, v); Apply(); }
            both.Add(before = Ui.Button("Antes", () => All(false), "white", "small"));
            both.Add(after = Ui.Button("Depois", () => All(true), "white", "small"));
            foreach (var b in new[] { before, after }) { b.style.flexGrow = 1; b.style.height = 36; }
            p.Add(both);
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                rows[i] = Ui.Button("", () => { on[k] = !on[k]; Apply(); }, "white", "small");
                rows[i].style.marginTop = 6;
                p.Add(rows[i]);
            }
            Button weak = null;
            weak = Ui.Button("Fingir computador fraco: não", () => { Crowd.Weak = !Crowd.Weak; Lit(weak, Crowd.Weak); weak.text = "Fingir computador fraco: " + (Crowd.Weak ? "sim" : "não"); }, "white", "small");
            weak.tooltip = "Encurta as sombras até ao mínimo, para veres como fica.";
            weak.style.marginTop = 6;
            p.Add(weak);
            var where = Ui.Text("Distância", "muted");
            where.style.marginTop = 10;
            p.Add(where);
            var views = Ui.Box("row");
            views.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < Views.Length; i++)
            {
                int k = i;
                var b = Ui.Button(Views[i].name, () => Look(g, k), "white", "small");
                b.style.marginRight = 4;
                b.style.marginTop = 4;
                views.Add(b);
            }
            p.Add(views);
            var now = Ui.Text("", "muted");
            now.style.marginTop = 10;
            p.Add(now);
            float sum = 0; int n = 0;
            p.schedule.Execute(() =>
            {
                now.text = $"{(sum > 0 ? n / sum : 0):0} FPS · câmara {g.rig.Factory.dist:0} m · sombras {Crowd.Share * 100:0}%";
                (sum, n) = (0, 0);
            }).Every(500);
            p.schedule.Execute(() => { sum += Time.unscaledDeltaTime; n++; }).Every(0);
            // Os menus e os avisos tapavam os robôs.
            var screen = g.GetComponent<UIDocument>().rootVisualElement;
            var others = new List<VisualElement>(screen.Children());
            bool menus = true;
            Button show = null;
            void Menus() { menus = !menus; foreach (var o in others) o.style.visibility = menus ? Visibility.Visible : Visibility.Hidden; Hide(menus); show.text = menus ? "Esconder os menus" : "Mostrar os menus"; }
            void Hide(bool yes) { foreach (var o in others) o.style.opacity = yes ? 1 : 0; }
            show = Ui.Button("", Menus, "white", "small");
            show.style.marginTop = 10;
            p.Add(show);
            Menus();
            screen.Add(p);
            Apply();
        }
    }
}
