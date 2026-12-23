using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -polir: uma fábrica à parte com quatro linhas a polir e a gravar: chapa de vidro (feltro e diamante), copo de vidro
    /// (almofada), cubo de ferro e tarugo de alumínio (roda de pano e laser). Cada uma acaba numa inspeção. O material nunca acaba.
    /// </summary>
    static class ShineTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-polir") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            g.ResizeWarehouse(24, 16);
            Build(g);
            g.rig.LookAt(new Vector3(8, 0.4f, 7.5f), 14, 0, 52);
        }

        /// <summary>Uma flor de cinco pétalas com o pé, em parte da face.</summary>
        internal static ToolStep Flower(float size = 0.75f)
        {
            var s = Engraving.Step();
            (s.path, s.curved, s.shut) = (MillPath.Desenho, true, true);
            void Line(int n, Func<float, Vector2> f) { for (int i = 0; i <= n; i++) { var p = f(i / (float)n) * size; s.pts.Add(new Vector3(p.x, p.y, i == 0 ? 1 : 0)); } }
            Line(40, t => new Vector2(0, 0.25f) + new Vector2(Mathf.Cos(t * 2 * Mathf.PI), Mathf.Sin(t * 2 * Mathf.PI)) * (0.22f + 0.42f * Mathf.Abs(Mathf.Sin(t * 2.5f * 2 * Mathf.PI))));
            Line(10, t => new Vector2(0, 0.25f) + new Vector2(Mathf.Cos(t * 2 * Mathf.PI), Mathf.Sin(t * 2 * Mathf.PI)) * 0.13f);
            Line(6, t => new Vector2(0.14f * Mathf.Sin(t * 2), 0.02f - t * 0.92f));
            return s;
        }

        internal static MachineBlueprint Make(string name, Substance of, RawForm form, int color, params ToolStep[] steps)
        {
            var b = new MachineBlueprint { name = name, rawOf = of, rawForm = form, color = color, glass = of == Substance.Vidro ? MachineBlueprint.Bought : null };
            b.steps.AddRange(steps);
            return b;
        }

        internal static ToolStep Shine(int faces = 0) => new ToolStep { type = ToolType.Polir, faces = faces };

        internal static List<Machine> Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            RawKind sheet = new RawKind(RawForm.Chapa, Substance.Vidro), iron = new RawKind(RawForm.Cubo, Substance.Ferro), alu = new RawKind(RawForm.Rolo, Substance.Alumínio);
            foreach (var k in new[] { sheet, RawKind.Sand, iron, alu })
                if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(k, at, rot, g.world); g.warehouse.Store(k, Warehouse.LoadSize); }
            g.SetRaw(sheet);
            var all = new List<Machine>();
            void Row(int z, RawKind raw, int from, params MachineBlueprint[] made)
            {
                if (z != 7) g.PlaceDock(raw, C(1, z), 1);
                int x = 2;
                foreach (var b in made)
                {
                    g.library.Save(b);
                    InspectorTrial.Line(g, C(x, z), C(from, z));
                    all.Add(g.PlaceMachine(b, C(from + 1, z), 1));
                    x = from + 2;
                    from += 4;
                }
                InspectorTrial.Line(g, C(x, z), C(x + 1, z));
                g.PlaceInspector(C(x + 2, z), 1);
                InspectorTrial.Line(g, C(x + 3, z), C(x + 3, z));
                g.PlaceBin(C(x + 4, z), 0);
            }
            Row(7, sheet, 4, Make("Vidro polido", Substance.Vidro, RawForm.Chapa, 0, Shine(1)), Make("Flor no vidro", Substance.Vidro, RawForm.Chapa, 0, Flower()));
            Row(11, iron, 4, Make("Ferro polido", Substance.Ferro, RawForm.Cubo, 1, Shine()), Make("Flor no ferro", Substance.Ferro, RawForm.Cubo, 1, Flower(0.6f)));
            Row(3, alu, 4, Make("Alumínio polido", Substance.Alumínio, RawForm.Rolo, 2, Shine()), Make("Flor no alumínio", Substance.Alumínio, RawForm.Rolo, 2, Flower(0.6f)));
            g.RefreshBelts();
            return all;
        }
    }
}
