using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>Factory.exe -mil: uma fábrica à parte com 1000 máquinas em 20 linhas, com o desenho para muitas máquinas (Crowd).</summary>
    static class ThousandTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-mil") >= 0;

        /// <summary>O mapa vem ao lado do jogo, na pasta mapa.</summary>
        internal static void Copy(string to)
        {
            string from = Path.Combine(Path.GetDirectoryName(Application.dataPath), "mapa");
            foreach (string f in new[] { "fabrica.json", "maquinas.json" })
                if (File.Exists(Path.Combine(from, f))) File.Copy(Path.Combine(from, f), Path.Combine(to, f));
        }

        public static void Begin(Game g)
        {
            g.hud.ShowHelp(false);
            Crowd.Set(true, true, true, g.AutoShadows);
            // As linhas começam já com peças, para os robôs estarem todos a trabalhar.
            foreach (var row in g.grid.entities.OfType<Belt>().Where(b => b.cell.y > 24 && b.cell.y < 1000).GroupBy(b => b.cell.y).ToList())
            {
                var dock = g.warehouse.docks.OrderBy(d => Mathf.Abs(d.cell.y - row.Key)).First();
                var kind = dock.Wanted;
                var raw = PartShape.Raw(kind);
                foreach (var b in row.ToList()) if (b.HasRoom(null, b.cell, 1)) b.Enter(new PartItem(raw, g.world), b.cell, 1, 0);
            }
            for (int i = 0; i < 60; i++) g.Simulate(0.05f);
            g.rig.LookAt(FactoryGrid.World(new Vector2Int(45, 45)), 40, 20, 45);
        }
    }
}
