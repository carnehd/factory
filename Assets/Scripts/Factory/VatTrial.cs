using System;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -tinta: uma fábrica à parte com três bombas, uma misturadora, um depósito e uma cabine com dois tubos: um direto da
    /// misturadora, outro que passa pelo depósito. Fechar o depósito guarda a cor dele, e a misturadora pode ir fazer outra.
    /// </summary>
    static class VatTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-tinta") >= 0;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            if (!g.grid.entities.Exists(e => e is Belt || e is Machine)) Build(g);
            g.rig.LookAt(new Vector3(11, 0.6f, 9.5f), 13, -12, 38);
        }

        internal static (Vat mixer, Vat tank, Machine booth) Build(Game g)
        {
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            void Pipe(params Vector2Int[] corners)
            {
                var way = new System.Collections.Generic.List<Vector2Int> { corners[0] };
                for (int i = 1; i < corners.Length; i++) while (way[way.Count - 1] != corners[i]) { var at = way[way.Count - 1]; way.Add(at + new Vector2Int(Math.Sign(corners[i].x - at.x), Math.Sign(corners[i].y - at.y))); }
                g.PlaceTube(way, TubeKind.Plástico);
            }
            g.ResizeWarehouse(24, 24);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            if (g.warehouse.FindSpot(out var at1, out int rot1)) { g.warehouse.Add(wood, at1, rot1, g.world); g.warehouse.Store(wood, Warehouse.LoadSize); }
            g.SetRaw(wood);
            InspectorTrial.Line(g, C(2, 7), C(13, 7));
            var booth = g.PlaceMachine(MachineBlueprint.Booth(0), C(14, 7), 1);
            InspectorTrial.Line(g, C(16, 7), C(18, 7));
            g.PlaceBin(C(19, 7), 0);
            g.PlacePump(2, C(5, 13), 0);
            g.PlacePump(0, C(5, 11), 0);
            g.PlacePump(1, C(5, 9), 0);
            var mixer = g.PlaceVat(VatKind.Misturadora, C(8, 11), 0);
            var tank = g.PlaceVat(VatKind.Depósito, C(12, 11), 0);
            Pipe(C(5, 13), C(8, 13), C(8, 11));
            Pipe(C(5, 11), C(8, 11));
            Pipe(C(5, 9), C(8, 9), C(8, 11));
            Pipe(C(9, 11), C(12, 11));
            Pipe(C(12, 11), C(15, 11), C(15, 8));
            Pipe(C(10, 11), C(10, 8), C(10, 7), C(14, 7));
            g.SetRecipe(mixer, Paints.Known[0].id);
            g.tubes.Refresh(true);
            booth.Choose(1);
            g.RefreshBelts();
            return (mixer, tank, booth);
        }
    }
}
