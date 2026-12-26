using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -desgaste: uma fábrica à parte com quatro linhas e braços já gastos: um só com a correia, outro com o rolamento e o motor,
    /// com a extensão, dois encostados um ao outro, e uma máquina de juntar.
    /// </summary>
    static class CareTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-desgaste") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            Build(g);
            g.rig.LookAt(new Vector3(7.5f, 0.6f, 11), 14, -20, 38);
        }

        internal static List<Machine> Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.ResizeWarehouse(24, 26);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            for (int i = 0; i < 2; i++) if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(wood, at, rot, g.world); g.warehouse.Store(wood, Warehouse.LoadSize * 2); }
            g.SetRaw(wood);
            while (g.warehouse.trucks.Count < 4) g.warehouse.AddTruck(g.warehouse.trucks.Count % 2);
            ToolStep Cut(float y) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, y, 0.5f) };
            var all = new List<Machine>();
            Machine Put(MachineBlueprint b, Vector2Int at, params float[] wear)
            {
                if (g.library.Find(b.id) == null) g.library.Save(b);
                var m = g.PlaceMachine(b, at, 1);
                m.SetWear(wear);
                all.Add(m);
                return m;
            }
            // Só a correia do punho, muito gasta.
            InspectorTrial.Line(g, C(2, 7), C(5, 7));
            Put(ReachTrial.Make("Correia gasta", 0, Cut(0.5f)), C(6, 7), 0.3f, 0.2f, 0.93f);
            InspectorTrial.Line(g, C(7, 7), C(12, 7));
            g.PlaceBin(C(13, 7), 0);
            // Rolamento e motor, num braço com extensão.
            g.PlaceDock(wood, C(1, 11), 1);
            InspectorTrial.Line(g, C(2, 11), C(5, 11));
            g.ExtendArm(Put(ReachTrial.Make("Rolamento e motor", 2, ReachTrial.Slope(0), ReachTrial.Slope(180)), C(6, 11), 0.7f, 0.95f, 0.1f));
            InspectorTrial.Line(g, C(7, 11), C(12, 11));
            g.PlaceBin(C(13, 11), 0);
            // Duas encostadas, na mesma linha.
            g.PlaceDock(wood, C(1, 15), 1);
            InspectorTrial.Line(g, C(2, 15), C(5, 15));
            Put(ReachTrial.Make("Encostada 1", 1, Cut(0.6f)), C(6, 15), 0.5f, 0.4f, 0.7f);
            Put(ReachTrial.Make("Encostada 2", 3, Cut(0.4f)), C(7, 15), 0, 0, 0);
            InspectorTrial.Line(g, C(8, 15), C(12, 15));
            g.PlaceBin(C(13, 15), 0);
            g.RefreshBelts();
            return all;
        }
    }
}
