using System;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -vidro-jogo: uma fábrica à parte com as duas máquinas de vidro a trabalhar. Atrás, a chapa comprada é cortada pelo
    /// jato e furada pela broca de diamante; à frente, a placa sai do forno e o jato corta-lhe quatro discos. O material nunca acaba.
    /// </summary>
    static class GlassTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-vidro-jogo") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            g.ResizeWarehouse(24, 14);
            Build(g);
            g.rig.LookAt(new Vector3(9, 0.4f, 5.6f), 13, 0, 52);
        }

        internal static ToolStep Jet(MillPath path, float x, float z, float px = 0.5f, float pz = 0.5f) => new ToolStep
        {
            pos = new Vector3(px, 0.5f, pz), keepOut = true, type = ToolType.Fresa, mill = MillMode.Recorte, path = path, diameter = GlassCell.Kerf, depth = 1, size = new Vector3(x, 1, z), offcut = Offcut.Saida1
        };
        internal static ToolStep Hole(float x, float z, int cm, Offcut rest = Offcut.Saida2) => new ToolStep
        {
            type = ToolType.Broca, ring = true, diameter = cm / 100f, pos = new Vector3(x, 0.5f, z), offcut = rest
        };
        internal static MachineBlueprint Make(string name, MachineKind kind, string glass, int color, params ToolStep[] steps)
        {
            var b = new MachineBlueprint { name = name, cell = kind, rawForm = RawForm.Chapa, rawOf = Substance.Vidro, glass = glass, color = color, sheet = kind == MachineKind.Jato ? Offcut.Saida2 : Offcut.Saida1 };
            b.steps.AddRange(steps);
            return b;
        }

        internal static (Machine jet, Machine drill, Machine oven, Machine disc) Build(Game g)
        {
            var sheet = new RawKind(RawForm.Chapa, Substance.Vidro);
            foreach (var k in new[] { sheet, RawKind.Sand })
                if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(k, at, rot, g.world); g.warehouse.Store(k, Warehouse.LoadSize); }
            g.SetRaw(sheet);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            void Way(params Vector2Int[] corners) => InspectorTrial.Line(g, corners);

            var cut = Make("Corte da chapa", MachineKind.Jato, MachineBlueprint.Bought, 0, Jet(MillPath.Retangulo, 0.8f, 0.8f));
            var holes = Make("Quatro furos", MachineKind.Diamante, MachineBlueprint.Bought, 0, Hole(0.25f, 0.25f, 2), Hole(0.75f, 0.25f, 6), Hole(0.75f, 0.75f, 10), Hole(0.25f, 0.75f, 10));
            g.library.Save(cut);
            (holes.after, holes.afterOut) = (cut.id, 1);
            g.library.Save(holes);
            var jet = g.PlaceMachine(cut, C(7, 8), 1);
            Way(Dock.Out, C(4, 7), C(4, 8), C(5, 8));
            Way(C(9, 8), C(10, 8), C(10, 10), C(12, 10));
            g.PlaceBin(C(13, 10), 0);
            var drill = g.PlaceMachine(holes, C(12, 7), 1);
            Way(C(9, 7), C(10, 7));
            Way(C(14, 6), C(16, 6));
            g.PlaceBin(C(17, 6), 0);
            Way(C(14, 7), C(16, 7));
            g.PlaceBin(C(17, 7), 0);

            g.PlaceDock(RawKind.Sand, C(1, 3), 1);
            var plate = g.library.items.Find(b => b.IsFurnace);
            var oven = g.PlaceMachine(plate, C(4, 3), 1);
            Way(C(2, 3), C(3, 3));
            Way(C(5, 3), C(6, 3));
            var round = Make("Quatro discos", MachineKind.Jato, plate.id, 1, Jet(MillPath.Circulo, 0.42f, 0.42f, 0.26f, 0.26f), Jet(MillPath.Circulo, 0.42f, 0.42f, 0.74f, 0.26f), Jet(MillPath.Circulo, 0.42f, 0.42f, 0.26f, 0.74f), Jet(MillPath.Circulo, 0.42f, 0.42f, 0.74f, 0.74f));
            g.library.Save(round);
            var disc = g.PlaceMachine(round, C(8, 3), 1);
            Way(C(10, 2), C(13, 2));
            g.PlaceBin(C(14, 2), 0);
            Way(C(10, 3), C(13, 3));
            g.PlaceBin(C(14, 3), 0);
            g.RefreshBelts();
            return (jet, drill, oven, disc);
        }
    }
}
