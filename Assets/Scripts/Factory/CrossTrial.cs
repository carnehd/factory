using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -cruzamentos: uma fábrica à parte com as três maneiras de cruzar dois tapetes, cada uma com madeira numa linha e ferro na
    /// outra. O material nunca acaba.
    /// </summary>
    static class CrossTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-cruzamentos") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (!g.grid.entities.Exists(e => e is Belt || e is Machine)) Build(g);
            g.rig.LookAt(new Vector3(6.5f, 0.6f, 8), 12, -28, 34);
        }

        internal static List<Crossover> Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.ResizeWarehouse(24, 30);
            RawKind wood = new RawKind(RawForm.Cubo, Substance.Madeira), iron = new RawKind(RawForm.Cubo, Substance.Ferro);
            foreach (var k in new[] { wood, iron })
                if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(k, at, rot, g.world); g.warehouse.Store(k, Warehouse.LoadSize * 2); }
            g.SetRaw(wood);
            while (g.warehouse.trucks.Count < 4) g.warehouse.AddTruck(g.warehouse.trucks.Count % 2);
            var all = new List<Crossover>();
            foreach (var (kind, x, low, high, end) in new[] { (CrossKind.Ponte, 6, 3, 7, 11), (CrossKind.Vez, 6, 14, 18, 19), (CrossKind.Prato, 8, 22, 26, 27) })
            {
                if (high != 7) g.PlaceDock(wood, C(1, high), 1);
                g.PlaceDock(iron, C(1, low), 1);
                InspectorTrial.Line(g, C(2, high), C(12, high));
                g.PlaceBin(C(13, high), 0);
                if (kind == CrossKind.Ponte) InspectorTrial.Line(g, C(2, low), C(x, low)); else InspectorTrial.Line(g, C(2, low), C(x, low), C(x, high - 1));
                all.Add(g.PlaceCross(kind, C(x, high), 0));
                InspectorTrial.Line(g, C(x, end), C(x, end + 1));
                g.PlaceBin(C(x, end + 2), 0);
            }
            g.RefreshBelts();
            return all;
        }
    }
}
