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
            Overhead.Stale();
            if (built) Kit.DestroyTree(built);
            built = new GameObject("Pisos");
            built.transform.SetParent(parent, false);
            for (int l = 1; l < FactoryGrid.Levels; l++) Level(l, Holes(grid, l));
        }

        /// <summary>Buracos dos elevadores que chegam a este nível.</summary>
        internal static List<Rect> Holes(FactoryGrid grid, int level)
        {
            var holes = new List<Rect>();
            foreach (var e in grid.entities) if (e is LiftStation s && s.Levels > level) holes.Add(s.Hole); else if (e is BufferRack r && r.Pierces(level)) holes.Add(r.Hole);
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
            float y = l * Lift.LevelHeight;
            var k = new Kit();
            // A face de cima é feita pelo FloorPlan, com o chão de cada célula.
            void Slab(Rect whole)
            {
                foreach (var r in Cut(whole, holes))
                    k.Box(new Vector3(r.center.x, y - Thick / 2 - 0.003f, r.center.y), new Vector3(r.width, Thick - 0.006f, r.height), Pal.Concrete);
            }
            bool Has(Vector2Int c) => FactoryGrid.Inside(FactoryGrid.On(l, c));
            foreach (var r in Outline.Rects(Has, FactoryGrid.Bounds(l))) Slab(new Rect(r.x - 0.5f, r.y - 0.5f, r.width, r.height));
            foreach (var e in Outline.Of(Has, FactoryGrid.Bounds(l)))
            {
                // A laje sai um pouco para fora. Nos cantos, quem fecha é a borda ao longo de x.
                Vector3 a = e.Point(e.along && e.openA ? e.Start(Out) : !e.along && !e.openA ? e.Start(Out) : e.from - 0.5f, 0, 0);
                Vector3 b = e.Point(e.along && e.openB ? e.End(Out) : !e.along && !e.openB ? e.End(Out) : e.to + 0.5f, Out, 0);
                Slab(Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)));

                // Contorno da zona de construção, como no rés do chão.
                Strip(k, e, 0, 0.04f, y + 0.004f, 0.08f, 0.006f, Pal.Yellow);
                // Vigas em I nas bordas, rodapé e guarda.
                const float beam = Out - 0.1f, rail = Out - 0.06f;
                Strip(k, e, beam, 0.06f, y - Thick - 0.008f, 0.12f, 0.016f, Pal.Red);
                Strip(k, e, beam, 0.06f, y - Thick - 0.08f, 0.014f, 0.13f, Pal.Red);
                Strip(k, e, beam, 0.06f, y - Thick - 0.152f, 0.12f, 0.016f, Pal.Red);
                Guard(k, e.Point(e.Start(rail), rail, y), e.Point(e.End(rail), rail, y));
                // Pilares do piso de baixo até esta laje, nos cantos das células para não ficarem no meio de um tapete.
                if (!e.along) continue;
                int bays = Mathf.Max(1, Mathf.RoundToInt(e.Count / 6f));
                for (int i = 0; i <= bays; i++)
                {
                    if ((i == 0 && !e.openA) || (i == bays && !e.openB)) continue;
                    int at = e.from + Mathf.RoundToInt(e.Count * i / (float)bays);
                    // Com fábrica por baixo do lado de fora, o pilar fica em cima da linha.
                    bool built = FactoryGrid.Inside(FactoryGrid.On(l - 1, e.Beyond(Mathf.Min(at, e.to)))) || FactoryGrid.Inside(FactoryGrid.On(l - 1, e.Beyond(Mathf.Max(at - 1, e.from))));
                    Column(k, e.Point(at - 0.5f + (built ? 0 : i == 0 ? -0.12f : i == bays ? 0.12f : 0), built ? 0 : beam, y - Lift.LevelHeight));
                }
            }
            k.Build("Estrutura", root.transform);
        }

        /// <summary>Barra direita ao longo de uma borda, far para fora dela. O meio dela encontra o da vizinha em cada canto.</summary>
        static void Strip(Kit k, Edge e, float far, float extra, float y, float wide, float high, int color)
        {
            float a = e.Start(far) - extra, b = e.End(far) + extra;
            k.Box(e.Point((a + b) / 2, far, y), e.along ? new Vector3(b - a, high, wide) : new Vector3(wide, high, b - a), color);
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
