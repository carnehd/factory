using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -inspecao: uma fábrica à parte, já com uma linha montada em que passam três peças diferentes pela inspeção e
    /// acabam no lixo. O material nunca acaba.
    /// </summary>
    static class InspectorTrial
    {
        public static bool forced;
        public static bool On => forced || Array.IndexOf(Environment.GetCommandLineArgs(), "-inspecao") >= 0 || Again;
        /// <summary>Factory.exe -centimetros: a mesma linha do ensaio da inspeção, numa cópia dela.</summary>
        public static bool Again => Array.IndexOf(Environment.GetCommandLineArgs(), "-centimetros") >= 0;
        public static bool copied;

        public static void Begin(Game g)
        {
            g.warehouse.Endless = true;
            g.hud.ShowHelp(false);
            // Numa cópia acabada de fazer, o que a inspeção já tinha visto não interessa.
            if (copied) foreach (var e in g.grid.entities) if (e is Inspector i) i.log.entries.Clear();
            if (g.grid.entities.Exists(e => e is Belt || e is Machine)) return;
            // A fábrica nova é pequena demais para as duas linhas.
            g.ResizeWarehouse(24, 14);
            Build(g);
            g.rig.LookAt(new Vector3(9, 0.4f, 8.5f), 15, 0, 50);
        }

        /// <summary>Em cima, cubos de madeira cortados ao meio. Ao lado, cilindros de alumínio cortados em duas peças desiguais.</summary>
        internal static Inspector Build(Game g)
        {
            MachineBlueprint Cut(string name, float high) => new MachineBlueprint
            {
                name = name, steps = { new ToolStep { type = ToolType.Lamina, offcut = Offcut.Saida1, pos = new Vector3(0.5f, high, 0.5f) } }
            };
            RawKind wood = new RawKind(RawForm.Cubo, Substance.Madeira), metal = new RawKind(RawForm.Cilindro, Substance.Alumínio);
            foreach (var k in new[] { wood, metal })
                if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(k, at, rot, g.world); g.warehouse.Store(k, Warehouse.LoadSize); }
            g.SetRaw(wood);
            var second = g.PlaceDock(metal, new Vector2Int(1, 11), 1);
            g.PlaceMachine(Cut("Corte ao meio", 0.5f), new Vector2Int(6, 7), 1);
            g.PlaceMachine(Cut("Corte a um terço", 0.3f), new Vector2Int(6, 11), 1);
            Line(g, Dock.Out, new Vector2Int(5, 7));
            Line(g, new Vector2Int(7, 7), new Vector2Int(11, 7));
            if (second != null) Line(g, new Vector2Int(2, 11), new Vector2Int(5, 11));
            Line(g, new Vector2Int(7, 11), new Vector2Int(9, 11), new Vector2Int(9, 7));
            var look = g.PlaceInspector(new Vector2Int(12, 7), 1);
            Line(g, new Vector2Int(13, 7), new Vector2Int(14, 7));
            g.PlaceBin(new Vector2Int(15, 7), 0);
            g.RefreshBelts();
            return look;
        }

        internal static void Line(Game g, params Vector2Int[] corners)
        {
            var path = new List<Vector2Int> { corners[0] };
            for (int i = 1; i < corners.Length; i++)
                while (path[path.Count - 1] != corners[i])
                {
                    var by = corners[i] - path[path.Count - 1];
                    path.Add(path[path.Count - 1] + new Vector2Int(Math.Sign(by.x), by.x != 0 ? 0 : Math.Sign(by.y)));
                }
            g.PlaceBelts(path);
        }
    }
}
