using System;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -vidro-frio: uma fábrica à parte com vidro a sair do forno. Atrás, passa pelo túnel e chega frio ao jato; o que
    /// sobra da placa vai para a máquina de reciclar, e a areia volta à estante. À frente, a placa vai direta ao jato e espera à
    /// entrada até arrefecer ao ar.
    /// </summary>
    static class ColdTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-vidro-frio") >= 0;

        public static void Begin(Game g)
        {
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            g.ResizeWarehouse(26, 14);
            Build(g);
            g.warehouse.Store(RawKind.Sand, Shelf.Capacity - 3 * Warehouse.LoadSize);
            g.rig.LookAt(new Vector3(10.5f, 0.4f, 6), 13, 0, 52);
        }

        internal static (GlassPlant cooler, GlassPlant crusher, Machine cold, Machine air) Build(Game g)
        {
            if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(RawKind.Sand, at, rot, g.world); g.warehouse.Store(RawKind.Sand, Warehouse.LoadSize); }
            g.SetRaw(RawKind.Sand);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            void Way(params Vector2Int[] corners)
            {
                InspectorTrial.Line(g, corners);
                // Rede de aço: a única que aguenta o vidro acabado de sair do forno.
                for (int i = 1; i < corners.Length; i++)
                    for (var c = corners[i - 1]; ; c += Vector2Int.RoundToInt(((Vector2)(corners[i] - corners[i - 1])).normalized)) { if (g.grid[c] is Belt b) b.kind = ConveyorKind.Malha; if (c == corners[i]) break; }
            }
            var plate = g.library.items.Find(b => b.IsFurnace);
            var discs = GlassTrial.Make("Dois discos", MachineKind.Jato, plate.id, 1, GlassTrial.Jet(MillPath.Circulo, 0.45f, 0.45f, 0.27f, 0.5f), GlassTrial.Jet(MillPath.Circulo, 0.45f, 0.45f, 0.73f, 0.5f));
            g.library.Save(discs);

            // Pelo túnel.
            g.PlaceMachine(plate, C(4, 7), 1);
            Way(Dock.Out, C(3, 7));
            Way(C(5, 7), C(6, 7));
            var cooler = g.PlacePlant(PlantKind.Arrefecer, C(7, 7), 1);
            Way(C(9, 7), C(9, 7));
            var cold = g.PlaceMachine(discs, C(11, 7), 1);
            Way(C(13, 6), C(14, 6));
            g.PlaceBin(C(15, 6), 0);
            Way(C(13, 7), C(13, 9), C(15, 9));
            var crusher = g.PlacePlant(PlantKind.Reciclar, C(16, 9), 1);

            // Direto do forno, a arrefecer ao ar.
            g.PlaceDock(RawKind.Sand, C(1, 2), 1);
            g.PlaceMachine(plate, C(4, 2), 1);
            Way(C(2, 2), C(3, 2));
            Way(C(5, 2), C(6, 2));
            var air = g.PlaceMachine(discs, C(8, 2), 1);
            Way(C(10, 1), C(12, 1));
            g.PlaceBin(C(13, 1), 0);
            Way(C(10, 2), C(12, 2));
            g.PlaceBin(C(13, 2), 0);
            g.RefreshBelts();
            return (cooler, crusher, cold, air);
        }
    }
}
