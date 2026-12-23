using System;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -fila: a mesma linha três vezes, lado a lado e todas com a ponta presa. Na tela para tudo quando a primeira peça lá
    /// chega; nos rolos de aço e nas roldanas as peças avançam até encostarem. O material nunca acaba.
    /// </summary>
    static class QueueTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-fila") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            g.ResizeWarehouse(24, 14);
            Build(g);
            g.rig.LookAt(new Vector3(9, 0.4f, 7), 11, 0, 50);
        }

        internal static void Build(Game g)
        {
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(wood, at, rot, g.world); g.warehouse.Store(wood, Warehouse.LoadSize); }
            g.SetRaw(wood);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            void Line(ConveyorKind kind, params Vector2Int[] corners)
            {
                g.build.Kind = kind;
                InspectorTrial.Line(g, corners);
                g.build.Kind = default;
            }
            Line(ConveyorKind.Atual, Dock.Out, C(14, 7));
            g.PlaceDock(wood, C(1, 3), 1);
            Line(ConveyorKind.Rolos, C(2, 3), C(4, 3), C(4, 5), C(14, 5));
            g.PlaceDock(wood, C(1, 11), 1);
            Line(ConveyorKind.Roldanas, C(2, 11), C(4, 11), C(4, 9), C(14, 9));
            g.RefreshBelts();
        }
    }
}
