using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Os pisos de cima: lajes com os buracos dos elevadores, pilares, vigas e guardas a toda a volta.</summary>
    public static class Floors
    {
        const float Thick = 0.14f;
        /// <summary>Quanto a laje sai para fora das células.</summary>
        internal const float Out = 0.24f;
        static GameObject built;

        public static void Clear() => built = null;

        /// <summary>Refaz tudo à medida atual da fábrica.</summary>
        public static void Build(Transform parent, FactoryGrid grid)
        {
            if (built) Kit.DestroyTree(built);
            built = new GameObject("Pisos");
            built.transform.SetParent(parent, false);
            var holes = Holes(grid);
            for (int l = 1; l < FactoryGrid.Levels; l++) Level(l, holes);
        }

        /// <summary>Buracos dos elevadores, iguais em todas as lajes.</summary>
        internal static List<Rect> Holes(FactoryGrid grid)
        {
            var holes = new List<Rect>();
            foreach (var e in grid.entities) if (e is LiftStation s) holes.Add(s.Hole);
            return holes;
        }

        /// <summary>Corta os buracos da laje: cada um parte os retângulos em que toca em até quatro.</summary>
        internal static List<Rect> Cut(Rect whole, List<Rect> holes)
        {
            var now = new List<Rect> { whole };
            foreach (var h in holes)
            {
                var next = new List<Rect>();
                foreach (var r in now)
                {
                    if (!r.Overlaps(h)) { next.Add(r); continue; }
                    void Add(float x0, float z0, float x1, float z1) { if (x1 - x0 > 1e-3f && z1 - z0 > 1e-3f) next.Add(Rect.MinMaxRect(x0, z0, x1, z1)); }
                    float a = Mathf.Max(r.yMin, h.yMin), b = Mathf.Min(r.yMax, h.yMax);
                    Add(r.xMin, r.yMin, r.xMax, a);
                    Add(r.xMin, b, r.xMax, r.yMax);
                    Add(r.xMin, a, Mathf.Max(r.xMin, h.xMin), b);
                    Add(Mathf.Min(r.xMax, h.xMax), a, r.xMax, b);
                }
                now = next;
            }
            return now;
        }

        static void Level(int l, List<Rect> holes)
        {
            var root = new GameObject("Piso " + (l + 1));
            root.transform.SetParent(built.transform, false);
            root.layer = FactoryGrid.Layer(l);
            float y = l * Lift.LevelHeight, x0 = -0.5f - Out, x1 = FactoryGrid.Width - 0.5f + Out, z0 = -0.5f - Out, z1 = FactoryGrid.Height - 0.5f + Out;
            var k = new Kit();
            // A face de cima é feita pelo FloorPlan, com o chão de cada célula.
            foreach (var r in Cut(Rect.MinMaxRect(x0, z0, x1, z1), holes))
                k.Box(new Vector3(r.center.x, y - Thick / 2 - 0.003f, r.center.y), new Vector3(r.width, Thick - 0.006f, r.height), Pal.Concrete);

            // Contorno da zona de construção, como no rés do chão.
            Vector3 mid = new Vector3((x0 + x1) / 2, y, (z0 + z1) / 2);
            float w = x1 - x0, d = z1 - z0;
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(mid + new Vector3(0, 0.004f, s * (d / 2 - Out)), new Vector3(w - 2 * Out, 0.006f, 0.08f), Pal.Yellow);
                k.Box(mid + new Vector3(s * (w / 2 - Out), 0.004f, 0), new Vector3(0.08f, 0.006f, d - 2 * Out), Pal.Yellow);
                // Vigas em I nas bordas, rodapé e guarda.
                Beam(k, mid + new Vector3(0, -Thick, s * (d / 2 - 0.1f)), new Vector3(w, 0, 0));
                Beam(k, mid + new Vector3(s * (w / 2 - 0.1f), -Thick, 0), new Vector3(0, 0, d));
                Guard(k, mid + new Vector3(-w / 2 + 0.06f, 0, s * (d / 2 - 0.06f)), mid + new Vector3(w / 2 - 0.06f, 0, s * (d / 2 - 0.06f)));
                Guard(k, mid + new Vector3(s * (w / 2 - 0.06f), 0, -d / 2 + 0.06f), mid + new Vector3(s * (w / 2 - 0.06f), 0, d / 2 - 0.06f));
                // Pilares do piso de baixo até esta laje.
                int bays = Mathf.Max(1, Mathf.RoundToInt(w / 6));
                for (int i = 0; i <= bays; i++) Column(k, new Vector3(Mathf.Lerp(x0 + 0.12f, x1 - 0.12f, i / (float)bays), y - Lift.LevelHeight, s < 0 ? z0 + 0.1f : z1 - 0.1f));
            }
            k.Build("Estrutura", root.transform);
        }

        static void Beam(Kit k, Vector3 c, Vector3 along)
        {
            Vector3 Size(float wide, float high) => along.x != 0 ? new Vector3(along.x, high, wide) : new Vector3(wide, high, along.z);
            k.Box(c + Vector3.down * 0.008f, Size(0.12f, 0.016f), Pal.Red);
            k.Box(c + Vector3.down * 0.08f, Size(0.014f, 0.13f), Pal.Red);
            k.Box(c + Vector3.down * 0.152f, Size(0.12f, 0.016f), Pal.Red);
        }

        static void Column(Kit k, Vector3 foot)
        {
            float h = Lift.LevelHeight - Thick - 0.16f;
            foreach (int f in new[] { -1, 1 }) k.Box(foot + new Vector3(f * 0.06f, h / 2, 0), new Vector3(0.016f, h, 0.12f), Pal.Red);
            k.Box(foot + new Vector3(0, h / 2, 0), new Vector3(0.11f, h, 0.014f), Pal.Red);
            k.Box(foot + Vector3.up * 0.015f, new Vector3(0.2f, 0.03f, 0.18f), Pal.SteelDark, 0.006f);
        }

        static void Guard(Kit k, Vector3 a, Vector3 b)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 1.5f));
            for (int i = 0; i <= n; i++) k.Cyl(Vector3.Lerp(a, b, i / (float)n), 0.016f, 0.016f, 1.05f, 6, Pal.Yellow);
            foreach (float h in new[] { 0.55f, 1.05f }) k.Rod(a + Vector3.up * h, b + Vector3.up * h, 0.015f, 6, Pal.Yellow);
            Vector3 d = b - a;
            k.Box((a + b) / 2 + Vector3.up * 0.05f, new Vector3(Mathf.Abs(d.x) + 0.01f, 0.1f, Mathf.Abs(d.z) + 0.01f), Pal.Yellow);
        }
    }
}
