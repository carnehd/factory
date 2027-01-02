using System;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -separador: um mapa pronto para experimentar as regras do separador a arrastar. Quatro fontes de material misturam-se num
    /// tapete, que passa por um separador ainda sem regras; cada saída acaba num lixo. Guarda-se à parte, nunca na fábrica de quem joga.
    /// </summary>
    static class SorterMap
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-separador") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (!g.grid.entities.Exists(e => e is Sorter))
            {
                g.ResizeWarehouse(26, 20);
                Build(g);
            }
            g.rig.LookAt(new Vector3(14, 0.4f, 9), 13, 20, 52);
        }

        internal static Sorter Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            // Os cubos de metal pesam muito: num tapete simples, gastavam-no num instante.
            g.build.Kind = ConveyorKind.Laminas;
            void Source(RawForm f, Substance m, Vector2Int at, int rot, params Vector2Int[] belt)
            {
                g.PlaceFeeder(Feeder.Fit(new RawKind(f, m)), 12, at, rot);
                InspectorTrial.Line(g, belt);
            }
            Source(RawForm.Cubo, Substance.Madeira, C(3, 9), 1, C(4, 9), C(13, 9));
            Source(RawForm.Cubo, Substance.Ferro, C(5, 6), 0, C(5, 7), C(5, 9));
            Source(RawForm.Chapa, Substance.Vidro, C(7, 12), 2, C(7, 11), C(7, 9));
            Source(RawForm.Cilindro, Substance.Alumínio, C(9, 6), 0, C(9, 7), C(9, 9));
            var k = g.PlaceSorter(C(15, 9), 1);
            InspectorTrial.Line(g, C(16, 9), C(20, 9));
            g.PlaceBin(C(21, 9), 0);
            InspectorTrial.Line(g, C(15, 10), C(15, 14));
            g.PlaceBin(C(15, 15), 0);
            InspectorTrial.Line(g, C(15, 8), C(15, 4));
            g.PlaceBin(C(15, 3), 0);
            g.build.Kind = default;
            g.RefreshBelts();
            return k;
        }
    }
}
