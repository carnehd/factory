using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -dobrar: uma fábrica à parte com três linhas de chapa: uma calha de alumínio com duas dobras, um degrau de ferro, e uma
    /// chapa que a prensa afina antes de levar uma dobra apertada. Cada uma acaba numa inspeção. O material nunca acaba.
    /// </summary>
    static class BendTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-dobrar") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            g.ResizeWarehouse(20, 16);
            Build(g);
            g.rig.LookAt(new Vector3(6.5f, 0.4f, 7.5f), 13, 0, 52);
        }

        internal static ToolStep Fold(float yaw, float flap, float angle, float curve = Bending.Wide) => new ToolStep { type = ToolType.Dobrar, yaw = yaw, depth = flap, angle = angle, tip = curve };

        internal static List<Machine> Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            RawKind alu = new RawKind(RawForm.Chapa, Substance.Alumínio), iron = new RawKind(RawForm.Chapa, Substance.Ferro);
            foreach (var k in new[] { alu, iron })
                if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(k, at, rot, g.world); g.warehouse.Store(k, Warehouse.LoadSize); }
            g.SetRaw(alu);
            var all = new List<Machine>();
            void Row(int z, RawKind raw, MachineBlueprint b)
            {
                if (z != 7) g.PlaceDock(raw, C(1, z), 1);
                g.library.Save(b);
                InspectorTrial.Line(g, C(2, z), C(4, z));
                all.Add(g.PlaceMachine(b, C(5, z), 1));
                InspectorTrial.Line(g, C(6, z), C(8, z));
                g.PlaceInspector(C(9, z), 1);
                InspectorTrial.Line(g, C(10, z), C(11, z));
                g.PlaceBin(C(12, z), 0);
            }
            Row(7, alu, ShineTrial.Make("Calha", Substance.Alumínio, RawForm.Chapa, 2, Fold(0, 0.35f, 85), Fold(180, 0.35f, 85)));
            Row(11, iron, ShineTrial.Make("Degrau", Substance.Ferro, RawForm.Chapa, 1, Fold(270, 0.4f, 45)));
            Row(3, alu, ShineTrial.Make("Dobra apertada", Substance.Alumínio, RawForm.Chapa, 0, new ToolStep { type = ToolType.Prensa, amount = 0.45f }, Fold(0, 0.4f, 85, Bending.Tight)));
            g.RefreshBelts();
            return all;
        }
    }
}
