using System;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -elevadores: uma fábrica à parte com três níveis e os quatro elevadores a trabalhar. Com -muitos n faz n vezes o mesmo,
    /// com cinco níveis, para medir.
    /// </summary>
    static class LiftTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-elevadores") >= 0;
        /// <summary>Com -exemplo abre-se noutra pasta, onde os elevadores vêm montados, sem mexer no que se fez na primeira.</summary>
        public static string Folder => Array.IndexOf(Environment.GetCommandLineArgs(), "-exemplo") >= 0 ? "teste-elevadores-exemplo" : "teste-elevadores";
        static int Many { get { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-muitos"); return i < 0 ? 0 : int.Parse(a[i + 1]); } }
        const int Block = 26, Wide = 30;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            // Só se monta da primeira vez. Depois abre como ficou, mesmo sem elevadores.
            bool made = !g.grid.entities.Exists(e => e is LiftStation || e is Belt || e is Machine);
            if (made) Build(g);
            g.rig.LookAt(new Vector3(13, 2, 15), 30, -25, 38);
            if (made) for (int i = 0; i < 700; i++) g.Simulate(0.05f);
        }

        static void Build(Game g)
        {
            int many = Many, levels = many > 0 ? 5 : 3;
            g.ResizeWarehouse(many > 0 ? 3 * Wide + 6 : 40, Mathf.Max(34, (many + 2) / 3 * Block + 8));
            g.SetLevels(levels);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            for (int i = 0; i < 4; i++) if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(wood, at, rot, g.world); g.warehouse.Store(wood, Warehouse.LoadSize * 2); }
            g.SetRaw(wood);
            while (g.warehouse.trucks.Count < 4) g.warehouse.AddTruck(g.warehouse.trucks.Count % 2);
            for (int n = 0; n < Mathf.Max(1, many); n++) Four(g, wood, n % 3 * Wide, n / 3 * Block, levels - 1);
            g.RefreshBelts();
        }

        static void Four(Game g, RawKind kind, int x0, int z0, int top)
        {
            Vector2Int C(int x, int z, int l = 0) => FactoryGrid.On(l, new Vector2Int(x0 + x, z0 + z));
            foreach (int z in new[] { 5, 10, 16, 22 })
            {
                // A primeira entrada já vem com a fábrica: só muda de sítio.
                if (x0 + z0 == 0 && z == 5) g.Move(g.warehouse.docks[0], C(2, z), 1); else g.PlaceDock(kind, C(2, z), 1);
                InspectorTrial.Line(g, C(3, z), C(8, z));
            }
            // A mesa e os garfos levam ao nível de cima. A mesa é a mais lenta: tem fila, e serve para experimentar o "Acertar".
            var table = g.PlaceLift(LiftKind.Mesa, false, C(9, 5), 1);
            table.SetRoute(0, 1);
            InspectorTrial.Line(g, C(12, 5, 1), C(15, 5, 1));
            g.PlaceBin(C(16, 5, 1), 1);
            var forks = g.PlaceLift(LiftKind.Garfos, false, C(9, 10), 1);
            forks.SetRoute(0, top);
            InspectorTrial.Line(g, C(13, 10, top), C(16, 10, top));
            g.PlaceBin(C(17, 10, top), 1);
            // As rampas e a espiral só andam num sentido: uma a subir e outra a descer, em linha.
            var up = g.PlaceLift(LiftKind.Rampas, false, C(9, 16), 1);
            up.SetRoute(0, 1);
            InspectorTrial.Line(g, C(16, 16, 1), C(18, 16, 1));
            g.PlaceLift(LiftKind.Rampas, true, C(19, 16), 1);
            g.PlaceBin(C(26, 16), 1);
            var coil = g.PlaceLift(LiftKind.Espiral, false, C(9, 22), 1);
            coil.SetRoute(0, top);
            InspectorTrial.Line(g, C(15, 22, top), C(17, 22, top));
            var back = g.PlaceLift(LiftKind.Espiral, true, C(18, 22), 1);
            back.SetRoute(top, 0);
            g.PlaceBin(C(24, 22), 1);
        }
    }
}
