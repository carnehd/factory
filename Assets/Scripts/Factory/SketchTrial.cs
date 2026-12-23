using System;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Factory.exe -desenho: abre logo no ecrã de desenho da fresa, com a base do lampião feita até à onda e a onda por desenhar.
    /// Numa pasta à parte: a fábrica e os desenhos que se guardam não são tocados.
    /// </summary>
    static class SketchTrial
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-desenho") >= 0;
        public const string Name = "Base do lampião";

        public static void Begin(Game g)
        {
            g.hud.ShowHelp(false);
            Open(g);
        }

        /// <summary>A base com todos os passos certos, menos o desenho, que fica vazio.</summary>
        internal static MachineBlueprint Base()
        {
            var p = Lantern.Pieces()[0];
            var b = new MachineBlueprint { name = Name, rawForm = p.raw.form, rawOf = p.raw.substance };
            foreach (var t in p.steps) b.steps.Add(t.Clone());
            b.steps.Find(IsWave).pts.Clear();
            return b;
        }

        static bool IsWave(ToolStep t) => t.type == ToolType.Fresa && t.path == MillPath.Desenho;

        internal static void Open(Game g)
        {
            var b = g.library.items.Find(x => x.name == Name && x.steps.Exists(IsWave));
            if (b == null) g.library.Save(b = Base());
            g.OpenWorkshop(b);
            g.workshop.Select(Mathf.Max(0, g.workshop.Draft.steps.FindIndex(IsWave)));
            g.workshop.OpenSketch();
        }
    }
}
