using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -garras: uma fábrica à parte com três máquinas de juntar, cada uma com a sua garra: ventosas a pousar uma chapa de vidro
    /// numa tábua, o íman a pousar uma chapa de ferro num cubo, e os dedos a fazer o mesmo, para comparar. O material nunca acaba.
    /// </summary>
    static class ClawTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-garras") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            g.ResizeWarehouse(18, 30);
            Build(g);
            g.rig.LookAt(new Vector3(8, 0.4f, 9.5f), 14, 0, 52);
        }

        internal static MachineBlueprint Make(string name, Claw claw, Fixing fixing, int color)
        {
            var b = new MachineBlueprint { name = name, color = color };
            b.steps.Add(new ToolStep { type = ToolType.Junta, fixing = fixing, face = JointFace.Topo, claw = claw });
            return b;
        }

        internal static List<Machine> Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            RawKind glass = new RawKind(RawForm.Chapa, Substance.Vidro), wood = new RawKind(RawForm.Cubo, Substance.Madeira), iron = new RawKind(RawForm.Chapa, Substance.Ferro), cube = new RawKind(RawForm.Cubo, Substance.Ferro);
            foreach (var k in new[] { glass, wood, iron, cube })
                if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(k, at, rot, g.world); g.warehouse.Store(k, Warehouse.LoadSize); }
            g.SetRaw(wood);
            // Seis entradas para encher: com duas empilhadoras, a última linha demorava a arrancar.
            while (g.warehouse.trucks.Count < 4) g.warehouse.AddTruck(g.warehouse.trucks.Count % 2);
            var all = new List<Machine>();
            // A peça 1 vem a direito; a 2, da entrada de cima, para a mesa do lado do braço.
            void Row(int z, RawKind one, RawKind two, MachineBlueprint b)
            {
                if (z != 7) g.PlaceDock(one, C(1, z), 1);
                g.PlaceDock(two, C(1, z + 4), 1);
                g.library.Save(b);
                InspectorTrial.Line(g, C(2, z), C(5, z));
                InspectorTrial.Line(g, C(2, z + 4), C(4, z + 4), C(4, z + 1), C(5, z + 1));
                all.Add(g.PlaceMachine(b, C(6, z), 1));
                InspectorTrial.Line(g, C(7, z), C(9, z));
                g.PlaceBin(C(10, z), 0);
            }
            Row(7, wood, glass, Make("Vidro com ventosas", Claw.Ventosas, Fixing.Cola, 0));
            Row(15, cube, iron, Make("Ferro com íman", Claw.Íman, Fixing.Solda, 1));
            Row(23, cube, iron, Make("Ferro com dedos", Claw.Dedos, Fixing.Solda, 2));
            g.RefreshBelts();
            return all;
        }
    }
}
