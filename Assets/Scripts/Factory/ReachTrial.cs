using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -extensao: uma fábrica à parte com três máquinas que fazem o mesmo corte, na borda mais longe do braço: uma com a extensão,
    /// outra sem ela, parada, para se comprar nos Detalhes, e outra que roda a peça antes e não precisa.
    /// </summary>
    static class ReachTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-extensao") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            Build(g);
            g.rig.LookAt(new Vector3(7, 0.8f, 11), 12, -20, 34);
        }

        internal static ToolStep Slope(float yaw) => new ToolStep { type = ToolType.Lamina, tilt = 45, yaw = yaw, pos = new Vector3(yaw > 90 ? 0.25f : 0.75f, 0.75f, 0.5f) };
        internal static MachineBlueprint Make(string name, int color, params ToolStep[] steps)
        {
            var b = new MachineBlueprint { name = name, color = color };
            b.steps.AddRange(steps);
            return b;
        }
        internal static ToolStep Half() => new ToolStep { type = ToolType.Rotador, axis = 1, angle = 180 };

        internal static List<Machine> Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.ResizeWarehouse(24, 24);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            for (int i = 0; i < 2; i++) if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(wood, at, rot, g.world); g.warehouse.Store(wood, Warehouse.LoadSize * 2); }
            g.SetRaw(wood);
            while (g.warehouse.trucks.Count < 4) g.warehouse.AddTruck(g.warehouse.trucks.Count % 2);
            var all = new List<Machine>();
            var designs = new[] { Make("Com extensão", 0, Slope(0), Slope(180)), Make("Sem extensão", 2, Slope(0), Slope(180)), Make("Roda antes", 1, Slope(0), Half(), Slope(0)) };
            for (int i = 0; i < 3; i++)
            {
                int z = 7 + i * 4;
                if (i > 0) g.PlaceDock(wood, C(1, z), 1);
                g.library.Save(designs[i]);
                InspectorTrial.Line(g, C(2, z), C(5, z));
                all.Add(g.PlaceMachine(designs[i], C(6, z), 1));
                InspectorTrial.Line(g, C(7, z), C(10, z));
                g.PlaceBin(C(11, z), 0);
            }
            g.ExtendArm(all[0]);
            g.RefreshBelts();
            return all;
        }
    }
}
