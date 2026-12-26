using System;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -andar: uma fábrica à parte, já com linhas a trabalhar e um nível de cima, que abre a andar a pé. Tem uma máquina
    /// parada de propósito, sem tapete à saída, para se ver o motivo.
    /// </summary>
    static class StrollTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-andar") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (!g.grid.entities.Exists(e => e is Belt || e is Machine)) Build(g);
            g.rig.LookAt(new Vector3(8, 0, 5), 12, 0, 40);
            g.StartWalking();
        }

        internal static Machine Build(Game g)
        {
            g.ResizeWarehouse(18, 30);
            g.SetLevels(2);
            OvenTrial.Build(g);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            // Parada: o cubo é cortado e não tem por onde sair.
            var b = new MachineBlueprint { name = "Sem saída", color = 2 };
            b.steps.Add(new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.5f, 0.5f) });
            g.library.Save(b);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(wood, at, rot, g.world); g.warehouse.Store(wood, Warehouse.LoadSize); }
            g.PlaceDock(wood, C(1, 23), 1);
            InspectorTrial.Line(g, C(2, 23), C(5, 23));
            var stopped = g.PlaceMachine(b, C(6, 23), 1);
            // Em cima, um troço de tapete para se ver que há outro nível.
            InspectorTrial.Line(g, FactoryGrid.On(1, C(4, 10)), FactoryGrid.On(1, C(10, 10)));
            g.RefreshBelts();
            return stopped;
        }
    }
}
