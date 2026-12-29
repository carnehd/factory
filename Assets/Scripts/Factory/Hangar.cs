using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>O edifício: pátio, paredes, portão e adereços. O chão de dentro é do FloorPlan.</summary>
    public static class Hangar
    {
        const float South = FactoryGrid.StoreSouth - 0.5f;
        static GameObject building;

        /// <summary>Os tipos de parede à escolha: os realistas e, no fim, a de sempre.</summary>
        public static readonly string[] Kinds = { "Antracite", "Chapa", "Tijolo", "Betão", "Blocos", "Preta", "Simples" };
        public static int Kind { get; set; }
        /// <summary>Altura do teto: as claraboias dos reflexos, e a cobertura que se vê de dentro (Overhead).</summary>
        public static float Roof { get; private set; }
        /// <summary>Até onde sobem as paredes.</summary>
        public static float WallTop { get; private set; }

        /// <summary>O chão do pátio, que só se vê com o armazém aberto.</summary>
        public static GameObject Outside { get; private set; }

        public static void Build(Transform parent)
        {
            building = null;
            Resize(parent);
        }

        /// <summary>Refaz chão, paredes e adereços à medida atual. As estantes ficam onde estão.</summary>
        public static void Resize(Transform parent)
        {
            Overhead.Stale();
            if (building) Kit.DestroyTree(building);
            building = new GameObject("Edifício");
            building.transform.SetParent(parent, false);
            Floor(building.transform);
            Walls(building.transform);
            Props(building.transform);
        }

        static void Floor(Transform parent)
        {
            // Lá fora, o chão do pátio de descarga.
            float yardWest = Yard.X - 14, yardEast = Yard.X + 14;
            const float yardSouth = -15.6f;
            Outside = new GameObject("Lá fora");
            Outside.transform.SetParent(parent, false);
            Kit.Show("Chão do pátio", Outside.transform, Concrete(yardWest, yardEast, yardSouth, South - 0.3f), Mats.Floor);

            var k = new Kit();
            foreach (var e in Outline.Of(FactoryGrid.Inside, FactoryGrid.Bounds(0)))
            {
                Vector3 a = e.Point(e.from - 0.5f, 0, 0), b = e.Point(e.to + 0.5f, 0, 0);
                Line(k, a.x, a.z, b.x, b.z);
            }
            // Zona das estantes, a azul.
            foreach (var e in Outline.Of(FactoryGrid.InStore, FactoryGrid.StoreBounds))
            {
                // À frente fica um pouco para dentro, para a parede não a tapar.
                Vector3 In(Vector3 p) => new Vector3(p.x, 0, Mathf.Max(p.z, FactoryGrid.StoreSouth - 0.4f));
                Vector3 a = In(e.Point(e.from - 0.5f, 0, 0)), b = In(e.Point(e.to + 0.5f, 0, 0));
                Line(k, a.x, a.z, b.x, b.z, Pal.Blue);
            }
            // Faixa de perigo no corredor da empilhadora.
            for (int i = 0; i <= FactoryGrid.StoreNorth - 2; i++)
                k.Face(Pal.Yellow, new Vector3(-1.1f, 0.006f, i - 0.5f), new Vector3(-1.1f, 0.006f, i), new Vector3(-0.8f, 0.006f, i + 0.3f), new Vector3(-0.8f, 0.006f, i - 0.2f));
            foreach (var r in Outline.Rects(FactoryGrid.Indoor, FactoryGrid.IndoorBounds))
                k.Box(new Vector3(r.center.x - 0.5f, -0.26f, r.center.y - 0.5f), new Vector3(r.width + 0.6f, 0.5f, r.height + 0.6f), Pal.ConcreteDark);
            k.Build("Marcas", parent);
            k = new Kit();
            k.Box(new Vector3((yardWest + yardEast) / 2, -0.26f, (yardSouth + South - 0.3f) / 2), new Vector3(yardEast - yardWest, 0.5f, South - 0.3f - yardSouth), Pal.ConcreteDark);
            k.Build("Por baixo do pátio", Outside.transform);
        }

        /// <summary>
        /// A textura cobre 8 x 8 células, com as juntas nas linhas da grelha. Cada bloco leva-a virada
        /// de outra maneira, para as manchas não se repetirem de longe.
        /// </summary>
        static Mesh Concrete(float west, float east, float south, float north)
        {
            const int block = 8;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tan = new List<Vector4>();
            var tr = new List<int>();
            var r = new System.Random(3);
            for (int i = Mathf.FloorToInt((west + 0.5f) / block); i * block - 0.5f < east; i++)
                for (int j = Mathf.FloorToInt((south + 0.5f) / block); j * block - 0.5f < north; j++)
                {
                    float ox = i * block - 0.5f, oz = j * block - 0.5f;
                    int turn = r.Next(8), b = v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float x = Mathf.Clamp(ox + (k < 2 ? 0 : block), west, east), z = Mathf.Clamp(oz + (k is 1 or 2 ? block : 0), south, north);
                        v.Add(new Vector3(x, 0, z));
                        n.Add(Vector3.up);
                        uv.Add(Turned(new Vector2((x - ox) / block, (z - oz) / block), turn));
                        Vector2 du = Turned(Vector2.right, turn) - Turned(Vector2.zero, turn), dv = Turned(Vector2.up, turn) - Turned(Vector2.zero, turn);
                        // Direção no chão em que a textura avança em U; o sinal diz para que lado fica V.
                        tan.Add(new Vector4(du.x, 0, dv.x, dv.x * du.y - du.x * dv.y));
                    }
                    tr.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                }
            var mesh = new Mesh { name = "Chão" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTangents(tan);
            mesh.SetTriangles(tr, 0);
            return mesh;
        }

        static Vector2 Turned(Vector2 p, int turn)
        {
            if ((turn & 1) != 0) p.x = 1 - p.x;
            if ((turn & 2) != 0) p.y = 1 - p.y;
            return (turn & 4) != 0 ? new Vector2(p.y, p.x) : p;
        }

        static void Line(Kit k, float ax, float az, float bx, float bz, int color = Pal.Yellow)
        {
            const float w = 0.06f;
            float x0 = Mathf.Min(ax, bx) - w, x1 = Mathf.Max(ax, bx) + w, z0 = Mathf.Min(az, bz) - w, z1 = Mathf.Max(az, bz) + w;
            k.Face(color, new Vector3(x0, 0.008f, z0), new Vector3(x0, 0.008f, z1), new Vector3(x1, 0.008f, z1), new Vector3(x1, 0.008f, z0));
        }

        static void Walls(Transform parent)
        {
            int old = parent.childCount;
            float h = 4.6f + (FactoryGrid.Levels - 1) * Lift.LevelHeight;
            var k = new Kit();
            var light = new Kit();
            var glass = new RealSaw.Link("Vidros", parent);
            bool real = Kind < RealWall.Names.Length;
            var full = new List<Edge>();
            // Paredes inteiras ao fundo e à esquerda; à frente só uma baixinha, para se ver lá para dentro; à direita nenhuma.
            foreach (var e in Outline.Of(FactoryGrid.Indoor, FactoryGrid.IndoorBounds))
            {
                if (e.along && e.side < 0) Front(k, e);
                else if (!e.along && e.side > 0) continue;
                else if (real) full.Add(e);
                else Wall(k, glass, light, e.Point(e.from - 0.5f, 0, 0), e.Way, e.Count, h, -e.Out);
            }
            glass.Show();
            RealWall.Reflected(light.Build("Luz de fora", parent).transform);
            if (real) RealWall.Around(parent, Kind, full, h, out h);
            k.Build("Paredes", parent);
            // A luz cai a pique e roça nas paredes: cada pilar e cada nervura riscava-as de alto a baixo com triângulos de sombra.
            for (int i = old; i < parent.childCount; i++) Shadeless(parent.GetChild(i));
            var b = FactoryGrid.IndoorBounds;
            WallTop = h;
            FloorMirror.Roof(parent, new Rect(b.x - 0.5f, b.y - 0.5f, b.width, b.height), Roof = h + 2.6f);
        }

        /// <summary>
        /// As paredes que de cima não se põem, para se ver lá para dentro: a da direita e a da frente, com o portão aberto. Só fazem falta a
        /// quem anda a pé, e não fazem sombra, para a luz ficar como sempre.
        /// </summary>
        public static GameObject Rest(Transform parent)
        {
            var root = new GameObject("Paredes de quem anda a pé");
            root.transform.SetParent(parent, false);
            float h = 4.6f + (FactoryGrid.Levels - 1) * Lift.LevelHeight;
            var k = new Kit();
            var full = new List<Edge>();
            foreach (var e in Outline.Of(FactoryGrid.Indoor, FactoryGrid.IndoorBounds))
            {
                if (!(e.along ? e.side < 0 : e.side > 0)) continue;
                bool gate = e.along && e.line == FactoryGrid.StoreSouth && e.from <= Warehouse.GateWest && e.to >= Warehouse.GateEast;
                if (!gate) { full.Add(e); continue; }
                if (e.from < Warehouse.GateWest) full.Add(new Edge(true, e.side, e.line, e.from, Warehouse.GateWest - 1, e.openA, false));
                if (e.to > Warehouse.GateEast) full.Add(new Edge(true, e.side, e.line, Warehouse.GateEast + 1, e.to, false, e.openB));
            }
            if (Kind < RealWall.Names.Length) RealWall.Around(root.transform, Kind, full, h, out _);
            else
            {
                var light = new Kit();
                var glass = new RealSaw.Link("Vidros", root.transform);
                foreach (var e in full) Wall(k, glass, light, e.Point(e.from - 0.5f, 0, 0), e.Way, e.Count, h, -e.Out);
                glass.Show();
                RealWall.Reflected(light.Build("Luz de fora", root.transform).transform);
            }
            k.Build("Paredes", root.transform);
            Shadeless(root.transform);
            return root;
        }

        /// <summary>Tira a sombra. As cópias que só servem para a fazer desligam-se: sem isso passavam a ver-se, aos triângulos, por cima das paredes.</summary>
        static void Shadeless(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>())
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) r.forceRenderingOff = true;
                else r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Parede da frente cortada baixinha, para se ver lá para dentro, com o portão das empilhadoras.</summary>
        static void Front(Kit k, Edge e)
        {
            float g0 = Warehouse.GateWest - 0.5f, g1 = Warehouse.GateEast + 0.5f, z = e.At - 0.1f, x0 = e.from - 0.5f, x1 = e.to + 0.5f;
            bool gate = e.line == FactoryGrid.StoreSouth && x0 <= g0 && x1 >= g1;
            foreach (var (a, b) in gate ? new[] { (x0, g0), (g1, x1) } : new[] { (x0, x1) })
            {
                k.Box(new Vector3((a + b) / 2, 0.22f, z), new Vector3(b - a, 0.44f, 0.2f), Pal.WallDark);
                k.Box(new Vector3((a + b) / 2, 0.47f, z), new Vector3(b - a, 0.06f, 0.26f), Pal.Yellow);
            }
            if (!gate) return;
            foreach (float x in new[] { g0, g1 })
            {
                k.Box(new Vector3(x, 1.5f, z), new Vector3(0.2f, 3, 0.26f), Pal.Charcoal, 0.02f);
                for (int i = 0; i < 4; i++) k.Box(new Vector3(x, 0.2f + i * 0.34f, z), new Vector3(0.21f, 0.16f, 0.27f), Pal.Yellow);
            }
            k.Box(new Vector3((g0 + g1) / 2, 3.1f, z), new Vector3(g1 - g0 + 0.3f, 0.3f, 0.3f), Pal.Charcoal, 0.02f);
            k.Box(new Vector3((g0 + g1) / 2, 3.1f, z - 0.16f), new Vector3(1.2f, 0.1f, 0.03f), Pal.GlowGreen, 0.01f);
        }

        /// <param name="light">A luz das janelas, que só se vê nos reflexos.</param>
        static void Wall(Kit k, RealSaw.Link glass, Kit light, Vector3 origin, Vector3 along, float length, float h, Vector3 inward)
        {
            Vector3 Size(float l, float y, float d) => new Vector3(Mathf.Abs(along.x) * l + Mathf.Abs(inward.x) * d, y, Mathf.Abs(along.z) * l + Mathf.Abs(inward.z) * d);
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / 5.2f));
            // Num troço curto não cabe uma janela. Uma fila por cada nível.
            const float half = 1.22f, tall = 0.57f;
            int rows = length / bays > 3.2f ? FactoryGrid.Levels : 0;
            float Low(int row) => 3.15f + row * Lift.LevelHeight - tall;
            void Solid(float s0, float s1, float y0, float y1) => k.Box(origin + along * (s0 + s1) / 2 + Vector3.up * (y0 + y1) / 2 - inward * 0.1f, Size(s1 - s0, y1 - y0, 0.2f), Pal.WallLight);
            for (int r = 0; r <= rows; r++) Solid(0, length, r == 0 ? 0 : Low(r - 1) + tall * 2, r == rows ? h : Low(r));
            for (int r = 0; r < rows; r++)
                for (int i = 0; i <= bays; i++)
                    Solid(i == 0 ? 0 : length * (i - 0.5f) / bays + half, i == bays ? length : length * (i + 0.5f) / bays - half, Low(r), Low(r) + tall * 2);
            k.Box(origin + along * length / 2 + Vector3.up * 0.6f + inward * 0.02f, Size(length, 1.2f, 0.08f), Pal.WallDark);
            k.Box(origin + along * length / 2 + Vector3.up * 1.23f + inward * 0.03f, Size(length, 0.07f, 0.12f), Pal.Yellow);
            k.Box(origin + along * length / 2 + Vector3.up * (h + 0.06f), Size(length + 0.2f, 0.16f, 0.4f), Pal.SteelDark);
            // Chapa ondulada, pilares e janelas.
            for (float s = 0.2f; s < length; s += 0.4f)
            {
                float from = 1.275f, to = h - 0.025f;
                void Rib(float y0, float y1) => k.Box(origin + along * s + Vector3.up * (y0 + y1) / 2 + inward * 0.02f, Size(0.14f, y1 - y0, 0.06f), Pal.WallLight);
                if (Mathf.Abs(Mathf.Repeat(s, length / bays) - length / bays / 2) < half + 0.07f) for (int r = 0; r < rows; from = Low(r) + tall * 2, r++) Rib(from, Low(r));
                Rib(from, to);
            }
            for (int i = 0; i <= bays; i++)
                k.Box(origin + along * (length * i / bays) + Vector3.up * h / 2 + inward * 0.12f, Size(0.28f, h, 0.28f), Pal.SteelDark, 0.03f);
            for (int i = 0; i < bays * rows; i++)
            {
                float up = i / bays * Lift.LevelHeight, at = length * (i % bays + 0.5f) / bays;
                Vector3 c = origin + along * at + Vector3.up * (3.15f + up) + inward * 0.06f;
                foreach (int d in new[] { -1, 1 })
                {
                    k.Box(c + Vector3.up * (d * 0.6f), Size(2.6f, 0.1f, 0.12f), Pal.Charcoal, 0.03f);
                    k.Box(c + along * (d * 1.245f), Size(0.11f, 1.1f, 0.12f), Pal.Charcoal, 0.03f);
                    k.Box(c + along * (d * 0.41f), Size(0.08f, 1.1f, 0.1f), Pal.Charcoal, 0.02f);
                }
                k.Box(c, Size(2.4f, 0.08f, 0.1f), Pal.Charcoal, 0.02f);
                glass.On(RealWall.Pane, c - inward * 0.06f, along, Vector3.up, inward).Plate(Mold.Rect(half * 2, tall * 2, 0), -0.005f, 0.005f);
                light.Box(c - inward * 0.1f, Size(half * 2, tall * 2, 0.02f), Pal.Window);
                // Candeeiro por cima das janelas do último nível.
                if (i < bays * (FactoryGrid.Levels - 1)) continue;
                Vector3 l = origin + along * at + Vector3.up * (4.15f + up) + inward * 0.35f;
                k.Box(l - inward * 0.15f, Size(0.08f, 0.08f, 0.5f), Pal.Charcoal);
                k.Cyl(l + inward * 0.1f + Vector3.down * 0.12f, 0.2f, 0.08f, 0.16f, 10, Pal.Charcoal);
                k.Cyl(l + inward * 0.1f + Vector3.down * 0.15f, 0.14f, 0.14f, 0.03f, 10, Pal.GlowWarm);
            }
        }

        /// <summary>A parede do fundo, se for direita entre estas duas posições. Os adereços encostam-se a ela.</summary>
        static bool Back(float x0, float x1, out float north)
        {
            north = 0;
            int top = int.MinValue;
            for (int x = Mathf.RoundToInt(x0); x <= Mathf.RoundToInt(x1); x++)
            {
                int z = FactoryGrid.IndoorBounds.yMax - 1;
                while (z > 0 && !FactoryGrid.Indoor(new Vector2Int(x, z))) z--;
                if (top != int.MinValue && z != top) return false;
                top = z;
                for (int i = 0; i < 4; i++) if (!FactoryGrid.Indoor(new Vector2Int(x, z - i)) || FactoryGrid.Inside(new Vector2Int(x, z - i))) return false;
            }
            north = top + 0.5f;
            return true;
        }

        static void Props(Transform parent)
        {
            var k = new Kit();
            var r = new System.Random(7);
            // Bidões ao fundo.
            if (Back(2, 5, out float north)) for (int i = 0; i < 7; i++)
            {
                var p = new Vector3(2.5f + (i % 4) * 0.72f, 0, north - 1.6f + i / 4 * 0.7f);
                int c = new[] { Pal.Blue, Pal.Blue, Pal.Red, Pal.Teal, Pal.Blue, Pal.Yellow, Pal.Blue }[i];
                k.Cyl(p, 0.3f, 0.3f, 0.86f, 12, c);
                foreach (float y in new[] { 0.02f, 0.28f, 0.56f, 0.82f }) k.Cyl(p + Vector3.up * y, 0.32f, 0.32f, 0.04f, 12, c);
                k.Cyl(p + new Vector3(0.13f, 0.86f, 0), 0.05f, 0.05f, 0.04f, 6, Pal.SteelLight);
            }
            // Paletes e caixas de cartão.
            if (Back(8, 13, out north)) for (int s = 0; s < 3; s++)
            {
                var p = new Vector3(9 + s * 1.5f, 0, north - 1.3f);
                for (int l = 0; l < 2 + s; l++)
                {
                    for (int i = -1; i <= 1; i++) k.Box(p + new Vector3(i * 0.42f, 0.05f + l * 0.17f, 0), new Vector3(0.12f, 0.09f, 1.1f), Pal.WoodDark);
                    for (int i = 0; i < 5; i++) k.Box(p + new Vector3(0, 0.12f + l * 0.17f, -0.46f + i * 0.23f), new Vector3(1.1f, 0.04f, 0.17f), Pal.WoodMid);
                }
                if (s < 2) k.At(p + new Vector3(0, 0.17f * (2 + s) + 0.27f, 0), Quaternion.Euler(0, r.Next(-14, 14), 0)).Box(Vector3.zero, new Vector3(0.8f, 0.5f, 0.7f), Pal.Cardboard, 0.02f).Box(new Vector3(0, 0.25f, 0), new Vector3(0.12f, 0.012f, 0.71f), Pal.Cream).Reset();
            }
            if (Back(15, 18, out north)) Bench(k, new Vector3(16.5f, 0, north - 1.2f));
            // Cones nos cantos da zona de construção que viram para fora.
            foreach (var e in Outline.Of(FactoryGrid.Inside, FactoryGrid.Bounds(0)))
                if (e.along)
                    foreach (int end in new[] { -1, 1 })
                    {
                        if (end < 0 ? !e.openA : !e.openB) continue;
                        float x = end < 0 ? e.from - 0.5f : e.to + 0.5f;
                        // Junto às estantes o corredor é estreito.
                        Cone(k, e.Point(x + end * (end < 0 && Mathf.Approximately(x, -0.5f) ? 0.4f : 0.9f), e.side < 0 ? 0.7f : 0.9f, 0));
                    }
            // Extintor.
            if (Back(21, 22, out north)) k.Cyl(new Vector3(21.5f, 0.9f, north - 0.14f), 0.1f, 0.1f, 0.42f, 8, Pal.Red).Cyl(new Vector3(21.5f, 1.32f, north - 0.14f), 0.04f, 0.04f, 0.08f, 6, Pal.Charcoal);
            k.Build("Adereços", parent);
        }

        /// <summary>Bancada de ferramentas.</summary>
        static void Bench(Kit k, Vector3 b)
        {
            k.Planks(b + new Vector3(0, 0.86f, 0), new Vector3(3, 0.1f, 1), 4, Pal.WoodMid, 0.01f);
            foreach (int x in new[] { -1, 1 }) k.Box(b + new Vector3(x * 1.25f, 0.4f, 0), new Vector3(0.4f, 0.82f, 0.85f), Pal.Red, 0.03f);
            for (int i = 0; i < 4; i++) k.Box(b + new Vector3(-1.25f, 0.16f + i * 0.19f, -0.44f), new Vector3(0.3f, 0.03f, 0.03f), Pal.SteelLight);
            k.Box(b + new Vector3(0, 1.7f, 0.45f), new Vector3(2.8f, 1.2f, 0.06f), Pal.Teal, 0.02f);
            for (int i = 0; i < 8; i++) k.Box(b + new Vector3(-1.2f + i * 0.34f, 1.75f, 0.39f), new Vector3(0.07f, 0.35f + 0.1f * (i % 3), 0.04f), i % 2 == 0 ? Pal.Steel : Pal.Orange, 0.01f);
            k.Box(b + new Vector3(0.5f, 1.0f, 0), new Vector3(0.3f, 0.2f, 0.2f), Pal.SteelDark, 0.03f);
        }

        static void Cone(Kit k, Vector3 p)
        {
            k.Box(p + Vector3.up * 0.025f, new Vector3(0.4f, 0.05f, 0.4f), Pal.Orange, 0.01f);
            k.Cyl(p + Vector3.up * 0.05f, 0.14f, 0.09f, 0.2f, 8, Pal.Orange).Cyl(p + Vector3.up * 0.25f, 0.09f, 0.065f, 0.1f, 8, Pal.Cream).Cyl(p + Vector3.up * 0.35f, 0.065f, 0.03f, 0.13f, 8, Pal.Orange);
        }
    }
}
