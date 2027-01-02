using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Zonas desligadas. As máquinas, os tapetes e os elevadores que lá estão param e deixam de gastar luz e água, e as
    /// células ficam sem iluminação. A manutenção e a renda continuam. Uma coisa que esteja só em parte na zona para também.
    /// </summary>
    public sealed class Power
    {
        static readonly Color dark = new Color(0.04f, 0.06f, 0.1f, 0.62f);
        readonly Game game;
        readonly HashSet<Vector2Int> off = new HashSet<Vector2Int>();
        readonly List<GameObject> marks = new List<GameObject>();
        bool redraw;

        public Power(Game game) => this.game = game;

        public bool Any => off.Count > 0;
        public IEnumerable<Vector2Int> Cells => off;
        public bool IsOff(Vector2Int c) => off.Contains(c);

        static IEnumerable<Vector2Int> In(int level, RectInt r)
        {
            foreach (var p in r.allPositionsWithin)
            {
                var c = FactoryGrid.On(level, p);
                if (FactoryGrid.Inside(c)) yield return c;
            }
        }

        /// <summary>Quantas células deste retângulo mudam.</summary>
        public int Changes(int level, RectInt r, bool on) => In(level, r).Count(c => off.Contains(c) == on);

        public void Switch(int level, RectInt r, bool on)
        {
            foreach (var c in In(level, r)) redraw |= on ? off.Remove(c) : off.Add(c);
            Fit();
        }

        /// <summary>O mesmo para células soltas.</summary>
        public void Switch(IEnumerable<Vector2Int> cells, bool on)
        {
            foreach (var c in cells.Select(FactoryGrid.Ground)) redraw |= on ? off.Remove(c) : off.Add(c);
            Fit();
        }

        public void Restore(List<FactoryData.FloorData> runs)
        {
            off.Clear();
            foreach (var r in runs) for (int i = 0; i < r.length && i < 1000; i++) off.Add(r.cell + new Vector2Int(i, 0));
            redraw = true;
            Fit();
        }

        /// <summary>As coisas que este retângulo apanha, nem que seja em parte.</summary>
        public HashSet<Entity> Touched(int level, RectInt r)
        {
            var all = new HashSet<Entity>();
            foreach (var at in In(level, r)) for (int k = 0; k <= (game.grid.Raised > 0 ? FactoryGrid.Decks : 0); k++) if (game.grid[FactoryGrid.Up(at, k)] is Entity e && (e is Machine || e is Belt || e is LiftStation || e is Bin || e is Turner || e is Inspector || e is Feeder || e is GlassPlant || e is Gear || e is Crossover || e is Checker || e is Sorter || e is Oval || e is BufferRack || e is SenseBox)) all.Add(e);
            return all;
        }

        /// <summary>Acerta o que está parado. Chama-se sempre que a fábrica muda.</summary>
        public void Fit()
        {
            if (off.RemoveWhere(c => !FactoryGrid.Inside(c)) > 0) redraw = true;
            foreach (var e in game.grid.entities)
            {
                if (!(e is Machine || e is Belt || e is LiftStation || e is Bin || e is Turner || e is Inspector || e is Feeder || e is GlassPlant || e is Gear || e is Crossover || e is Checker || e is Sorter || e is Oval || e is BufferRack || e is SenseBox)) continue;
                e.off = off.Count > 0 && e.cells.Exists(c => off.Contains(FactoryGrid.Ground(c)));
                if (e is Belt b) b.Still(e.off);
            }
            if (game.belts != null) game.belts.Runs.Dirty = true;
            if (!redraw) return;
            redraw = false;
            foreach (var m in marks) Kit.DestroyTree(m);
            marks.Clear();
            for (int l = 0; l < FactoryGrid.Levels; l++)
            {
                int ll = l;
                var rects = Outline.Rects(c => off.Contains(FactoryGrid.On(ll, c)), FactoryGrid.Bounds(l));
                if (rects.Count == 0) continue;
                var k = new Kit();
                foreach (var r in rects)
                    k.Box(new Vector3(r.center.x - 0.5f, l * Lift.LevelHeight + 0.018f, r.center.y - 0.5f), new Vector3(r.width, 0.01f, r.height), Pal.Charcoal);
                var go = Kit.Show("Zona desligada", game.world, k.ToMesh("Desligado", out _), Mats.Ghost(dark));
                FactoryGrid.Paint(go, l);
                go.layer = FactoryGrid.Layer(l);
                marks.Add(go);
            }
        }
    }
}
