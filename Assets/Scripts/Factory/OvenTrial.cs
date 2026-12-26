using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -forno: uma fábrica à parte com quatro fornos, cada um com o seu molde: um copo, uma garrafa, um bloco e uma peça de
    /// cintura fina, em que as metades têm de subir uma de cada vez. A areia nunca acaba.
    /// </summary>
    static class OvenTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-forno") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            g.ResizeWarehouse(18, 30);
            Build(g);
            g.rig.LookAt(new Vector3(7, 0.8f, 12), 13, 30, 38);
        }

        internal static readonly (string name, ToolStep step)[] Shapes =
        {
            ("Copo", new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro, hollow = true, size = new Vector3(0.5f, 0.6f, 0.5f) }),
            ("Garrafa", RealFurnace.Bottle()),
            ("Bloco", new ToolStep { type = ToolType.Molde, profile = TurnProfile.Bloco, size = new Vector3(0.8f, 0.3f, 0.5f) }),
            ("Ampulheta", new ToolStep { type = ToolType.Molde, profile = TurnProfile.Desenho, size = new Vector3(0.9f, 0.8f, 0.9f), radii = new[] { 1, 0.95f, 0.7f, 0.4f, 0.3f, 0.4f, 0.7f, 0.95f, 1 } })
        };

        internal static MachineBlueprint Make(string name, ToolStep step, int color)
        {
            var b = new MachineBlueprint { name = name, color = color };
            b.steps.Add(step.Clone());
            return b;
        }

        internal static List<Machine> Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            for (int i = 0; i < 2; i++)
                if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(RawKind.Sand, at, rot, g.world); g.warehouse.Store(RawKind.Sand, Warehouse.LoadSize); }
            g.SetRaw(RawKind.Sand);
            while (g.warehouse.trucks.Count < 4) g.warehouse.AddTruck(g.warehouse.trucks.Count % 2);
            var all = new List<Machine>();
            for (int i = 0; i < 4; i++)
            {
                int z = 7 + i * 4;
                if (i > 0) g.PlaceDock(RawKind.Sand, C(1, z), 1);
                var b = Make(Shapes[i].name, Shapes[i].step, i);
                g.library.Save(b);
                InspectorTrial.Line(g, C(2, z), C(5, z));
                all.Add(g.PlaceMachine(b, C(6, z), 1));
                InspectorTrial.Line(g, C(7, z), C(11, z));
                g.PlaceBin(C(12, z), 0);
            }
            g.RefreshBelts();
            return all;
        }
    }
}
