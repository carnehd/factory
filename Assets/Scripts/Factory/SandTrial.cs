using System;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -lixa: uma fábrica à parte, em que andam lado a lado as duas metades do mesmo cubo, uma por lixar e outra lixada,
    /// cada uma com a sua inspeção. Outra linha dá alumínio à lixa, que o deixa passar e diz porquê. O material nunca acaba.
    /// </summary>
    static class SandTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-lixa") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            g.ResizeWarehouse(24, 14);
            Build(g);
            g.rig.LookAt(new Vector3(10, 0.4f, 6.8f), 11, 0, 50);
        }

        /// <summary>Atrás passam as metades lixadas e à frente as outras, encostadas, até à inspeção.</summary>
        internal static (Inspector plain, Inspector sanded, Machine wood, Machine metal) Build(Game g)
        {
            MachineBlueprint Make(string name, Substance of, params ToolStep[] steps) => new MachineBlueprint { name = name, rawOf = of }.With(steps);
            RawKind wood = new RawKind(RawForm.Cubo, Substance.Madeira), metal = new RawKind(RawForm.Cubo, Substance.Alumínio);
            foreach (var k in new[] { wood, metal })
                if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(k, at, rot, g.world); g.warehouse.Store(k, Warehouse.LoadSize); }
            g.SetRaw(wood);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            void Way(params Vector2Int[] corners) => InspectorTrial.Line(g, corners);

            // Cada cubo dá duas metades: a de baixo vai à lixa, a de cima segue como saiu do corte.
            g.PlaceMachine(Make("Corte ao meio", Substance.Madeira, new ToolStep { type = ToolType.Lamina, offcut = Offcut.Saida2 }), C(6, 8), 1);
            Way(Dock.Out, C(4, 7), C(4, 8), C(5, 8));
            Way(C(6, 7), C(13, 7));
            var plain = g.PlaceInspector(C(14, 7), 1);
            Way(C(15, 7), C(16, 7));
            g.PlaceBin(C(17, 7), 0);

            Way(C(7, 8), C(7, 8));
            var smooth = g.PlaceMachine(Make("Lixa", Substance.Madeira, new ToolStep { type = ToolType.Lixa }), C(8, 8), 1);
            Way(C(9, 8), C(13, 8));
            var sanded = g.PlaceInspector(C(14, 8), 1);
            Way(C(15, 8), C(16, 8));
            g.PlaceBin(C(17, 8), 0);

            g.PlaceDock(metal, C(1, 3), 1);
            var wrong = g.PlaceMachine(Make("Só lixa", Substance.Madeira, new ToolStep { type = ToolType.Lixa }), C(6, 3), 1);
            Way(C(2, 3), C(5, 3));
            Way(C(7, 3), C(8, 3));
            g.PlaceBin(C(9, 3), 0);
            g.RefreshBelts();
            return (plain, sanded, smooth, wrong);
        }

        static MachineBlueprint With(this MachineBlueprint b, ToolStep[] steps) { b.steps.AddRange(steps); return b; }
    }
}
