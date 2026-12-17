using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>O edifício: chão, paredes, prateleiras e adereços.</summary>
    public static class Hangar
    {
        const float West = -10.5f, South = -3.5f;
        static float East => FactoryGrid.Width + 2.5f;
        static float North => FactoryGrid.Height + 3.5f;
        const float RackCenterX = -8.0f;

        public static float RackZ(RawKind k) => k.substance == Substance.Areia ? -1.6f : k.form switch { RawForm.Cubo => 11.5f, RawForm.Cilindro => 7f, RawForm.Varão => 15.6f, _ => 2.5f };

        static GameObject building;

        public static void Build(Transform parent)
        {
            foreach (RawForm f in System.Enum.GetValues(typeof(RawForm))) Rack(f, parent);
            Rack(RawKind.Sand, parent);
            building = null;
            Resize(parent);
        }

        /// <summary>Refaz chão, paredes e adereços à medida atual. As prateleiras ficam onde estão.</summary>
        public static void Resize(Transform parent)
        {
            if (building) Kit.DestroyTree(building);
            building = new GameObject("Edifício");
            building.transform.SetParent(parent, false);
            Floor(building.transform);
            Walls(building.transform);
            Props(building.transform);
        }

        static void Floor(Transform parent)
        {
            Kit.Show("Chão", parent, Concrete(), Mats.Floor);

            var k = new Kit();
            float x0 = -0.5f, x1 = FactoryGrid.Width - 0.5f, z0 = -0.5f, z1 = FactoryGrid.Height - 0.5f;
            Line(k, x0, z0, x1, z0); Line(k, x1, z0, x1, z1); Line(k, x1, z1, x0, z1); Line(k, x0, z1, x0, z0);
            // Faixa de perigo no corredor da empilhadora.
            for (int i = 0; i <= FactoryGrid.Height; i++)
                k.Face(Pal.Yellow, new Vector3(-1.1f, 0.006f, i - 0.5f), new Vector3(-1.1f, 0.006f, i), new Vector3(-0.8f, 0.006f, i + 0.3f), new Vector3(-0.8f, 0.006f, i - 0.2f));
            k.Box(new Vector3((West + East) / 2, -0.26f, (South + North) / 2), new Vector3(East - West + 0.6f, 0.5f, North - South + 0.6f), Pal.ConcreteDark);
            k.Build("Marcas", parent);
        }

        /// <summary>
        /// A textura cobre 8 x 8 células, com as juntas nas linhas da grelha. Cada bloco leva-a virada
        /// de outra maneira, para as manchas não se repetirem de longe.
        /// </summary>
        static Mesh Concrete()
        {
            const int block = 8;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tan = new List<Vector4>();
            var tr = new List<int>();
            var r = new System.Random(3);
            for (int i = Mathf.FloorToInt((West + 0.5f) / block); i * block - 0.5f < East; i++)
                for (int j = Mathf.FloorToInt((South + 0.5f) / block); j * block - 0.5f < North; j++)
                {
                    float ox = i * block - 0.5f, oz = j * block - 0.5f;
                    int turn = r.Next(8), b = v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float x = Mathf.Clamp(ox + (k < 2 ? 0 : block), West, East), z = Mathf.Clamp(oz + (k is 1 or 2 ? block : 0), South, North);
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

        static void Line(Kit k, float ax, float az, float bx, float bz)
        {
            const float w = 0.06f;
            float x0 = Mathf.Min(ax, bx) - w, x1 = Mathf.Max(ax, bx) + w, z0 = Mathf.Min(az, bz) - w, z1 = Mathf.Max(az, bz) + w;
            k.Face(Pal.Yellow, new Vector3(x0, 0.008f, z0), new Vector3(x0, 0.008f, z1), new Vector3(x1, 0.008f, z1), new Vector3(x1, 0.008f, z0));
        }

        static void Walls(Transform parent)
        {
            const float h = 4.6f;
            var k = new Kit();
            Wall(k, new Vector3(West, 0, North), Vector3.right, East - West, h, Vector3.back);
            Wall(k, new Vector3(West, 0, South), Vector3.forward, North - South, h, Vector3.right);
            k.Build("Paredes", parent);
        }

        static void Wall(Kit k, Vector3 origin, Vector3 along, float length, float h, Vector3 inward)
        {
            Vector3 Size(float l, float y, float d) => new Vector3(Mathf.Abs(along.x) * l + Mathf.Abs(inward.x) * d, y, Mathf.Abs(along.z) * l + Mathf.Abs(inward.z) * d);
            k.Box(origin + along * length / 2 + Vector3.up * h / 2 - inward * 0.1f, Size(length, h, 0.2f), Pal.WallLight);
            k.Box(origin + along * length / 2 + Vector3.up * 0.6f + inward * 0.02f, Size(length, 1.2f, 0.08f), Pal.WallDark);
            k.Box(origin + along * length / 2 + Vector3.up * 1.23f + inward * 0.03f, Size(length, 0.07f, 0.12f), Pal.Yellow);
            k.Box(origin + along * length / 2 + Vector3.up * (h + 0.06f), Size(length + 0.2f, 0.16f, 0.4f), Pal.SteelDark);
            // Chapa ondulada, pilares e janelas.
            for (float s = 0.2f; s < length; s += 0.4f)
                k.Box(origin + along * s + Vector3.up * (h + 1.25f) / 2 + inward * 0.02f, Size(0.14f, h - 1.3f, 0.06f), Pal.WallLight);
            int bays = Mathf.RoundToInt(length / 5.2f);
            for (int i = 0; i <= bays; i++)
                k.Box(origin + along * (length * i / bays) + Vector3.up * h / 2 + inward * 0.12f, Size(0.28f, h, 0.28f), Pal.SteelDark, 0.03f);
            for (int i = 0; i < bays; i++)
            {
                Vector3 c = origin + along * (length * (i + 0.5f) / bays) + Vector3.up * 3.15f + inward * 0.06f;
                k.Box(c, Size(2.6f, 1.3f, 0.12f), Pal.Charcoal, 0.03f);
                for (int p = -1; p <= 1; p++)
                    for (int r = 0; r < 2; r++)
                        k.Box(c + along * (p * 0.82f) + Vector3.up * (r * 0.58f - 0.29f) + inward * 0.05f, Size(0.74f, 0.5f, 0.06f), Pal.Window);
                // Candeeiro por cima de cada janela.
                Vector3 l = origin + along * (length * (i + 0.5f) / bays) + Vector3.up * 4.15f + inward * 0.35f;
                k.Box(l - inward * 0.15f, Size(0.08f, 0.08f, 0.5f), Pal.Charcoal);
                k.Cyl(l + inward * 0.1f + Vector3.down * 0.12f, 0.2f, 0.08f, 0.16f, 10, Pal.Charcoal);
                k.Cyl(l + inward * 0.1f + Vector3.down * 0.15f, 0.14f, 0.14f, 0.03f, 10, Pal.GlowWarm);
            }
        }

        static void Rack(RawKind kind, Transform parent)
        {
            var root = new GameObject("Prateleira " + kind).transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(RackCenterX, 0, RackZ(kind));
            RackFrame(root);
            for (int l = 0; l < 3; l++)
                for (int i = 0; i < 3; i++)
                {
                    // O lugar do meio, em baixo, é onde a empilhadora encosta.
                    if (l == 0 && i == 1) continue;
                    // O ferro fica em cima, na mesma prateleira que a madeira da mesma forma.
                    var c = Crate(l == 2 && kind.substance == Substance.Madeira ? new RawKind(kind.form, Substance.Ferro) : kind, root);
                    c.transform.localPosition = new Vector3(0, 0.64f + l * 1.15f, (i - 1) * 1.14f);
                }
        }

        /// <summary>Estrutura de três prateleiras, sem nada em cima.</summary>
        static void RackFrame(Transform root)
        {
            var k = new Kit();
            foreach (int x in new[] { -1, 1 })
                for (int z = -1; z <= 1; z++)
                    k.Box(new Vector3(x * 0.55f, 1.75f, z * 1.75f), new Vector3(0.1f, 3.5f, 0.1f), Pal.Blue, 0.015f);
            for (int z = -1; z <= 1; z++)
                for (int i = 0; i < 3; i++)
                    k.Rod(new Vector3(-0.55f, 0.2f + i * 1.1f, z * 1.75f), new Vector3(0.55f, 1.2f + i * 1.1f, z * 1.75f), 0.025f, 5, Pal.Blue);
            for (int l = 0; l < 3; l++)
            {
                float y = 0.55f + l * 1.15f;
                foreach (int x in new[] { -1, 1 }) k.Box(new Vector3(x * 0.55f, y, 0), new Vector3(0.08f, 0.13f, 3.5f), Pal.Orange, 0.015f);
                k.Planks(new Vector3(0, y + 0.07f, 0), new Vector3(1.1f, 0.04f, 3.4f), 5, Pal.WoodMid);
            }
            k.Build("Estrutura", root);
        }

        static int planks;
        static (Mesh mesh, Material[] mats) box;

        /// <summary>Caixa aberta em cima de uma palete, com quatro formas raw lá dentro.</summary>
        public static GameObject Crate(RawKind kind, Transform parent)
        {
            var form = kind.form;
            if (!box.mesh)
            {
                var k = new Kit();
                for (int i = -1; i <= 1; i++) k.Box(new Vector3(i * 0.34f, 0.04f, 0), new Vector3(0.1f, 0.08f, 0.86f), Pal.WoodDark);
                k.Planks(new Vector3(0, 0.1f, 0), new Vector3(0.9f, 0.04f, 0.9f), 4, Pal.WoodMid);
                foreach (int s in new[] { -1, 1 })
                    for (int r = 0; r < 2; r++)
                    {
                        k.Box(new Vector3(s * 0.42f, 0.2f + r * 0.16f, 0), new Vector3(0.04f, 0.13f, 0.88f), Pal.WoodLight, 0.01f);
                        k.Box(new Vector3(0, 0.2f + r * 0.16f, s * 0.42f), new Vector3(0.88f, 0.13f, 0.04f), Pal.WoodLight, 0.01f);
                    }
                foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
                    k.Box(new Vector3(x * 0.4f, 0.3f, z * 0.4f), new Vector3(0.07f, 0.4f, 0.07f), Pal.WoodDark, 0.01f);
                box.mesh = k.ToMesh("Caixa", out box.mats);
            }
            var go = Kit.Show("Caixa " + kind, parent, box.mesh, box.mats);
            var shape = PartShape.Raw(kind);
            if (kind.substance == Substance.Areia)
            {
                var p = Kit.Show("Areia", go.transform, shape.Mesh, Mats.ForShape(shape)).transform;
                p.localScale = Vector3.one * 0.82f;
                p.localPosition = new Vector3(0, 0.37f, 0);
                return go;
            }
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    var p = Kit.Show("Raw", go.transform, shape.Mesh, Mats.ForShape(shape)).transform;
                    // Cada peça sai de outro sítio do tronco.
                    p.GetComponent<MeshRenderer>().SetShaderUserValue((uint)(++planks % 1000 + 1));
                    p.localScale = Vector3.one * 0.36f;
                    p.localPosition = new Vector3(x * 0.19f, 0.34f, z * (form == RawForm.Barra ? 0.21f : 0.19f));
                    if (form == RawForm.Barra) { p.localRotation = Quaternion.Euler(90, 0, 0); p.localScale = Vector3.one * 0.34f; }
                }
            return go;
        }

        static void Props(Transform parent)
        {
            var k = new Kit();
            var r = new System.Random(7);
            // Bidões ao fundo.
            for (int i = 0; i < 7; i++)
            {
                var p = new Vector3(2.5f + (i % 4) * 0.72f, 0, North - 1.6f + i / 4 * 0.7f);
                int c = new[] { Pal.Blue, Pal.Blue, Pal.Red, Pal.Teal, Pal.Blue, Pal.Yellow, Pal.Blue }[i];
                k.Cyl(p, 0.3f, 0.3f, 0.86f, 12, c);
                foreach (float y in new[] { 0.02f, 0.28f, 0.56f, 0.82f }) k.Cyl(p + Vector3.up * y, 0.32f, 0.32f, 0.04f, 12, c);
                k.Cyl(p + new Vector3(0.13f, 0.86f, 0), 0.05f, 0.05f, 0.04f, 6, Pal.SteelLight);
            }
            // Paletes e caixas de cartão.
            for (int s = 0; s < 3; s++)
            {
                var p = new Vector3(9 + s * 1.5f, 0, North - 1.3f);
                for (int l = 0; l < 2 + s; l++)
                {
                    for (int i = -1; i <= 1; i++) k.Box(p + new Vector3(i * 0.42f, 0.05f + l * 0.17f, 0), new Vector3(0.12f, 0.09f, 1.1f), Pal.WoodDark);
                    for (int i = 0; i < 5; i++) k.Box(p + new Vector3(0, 0.12f + l * 0.17f, -0.46f + i * 0.23f), new Vector3(1.1f, 0.04f, 0.17f), Pal.WoodMid);
                }
                if (s < 2) k.At(p + new Vector3(0, 0.17f * (2 + s) + 0.27f, 0), Quaternion.Euler(0, r.Next(-14, 14), 0)).Box(Vector3.zero, new Vector3(0.8f, 0.5f, 0.7f), Pal.Cardboard, 0.02f).Box(new Vector3(0, 0.25f, 0), new Vector3(0.12f, 0.012f, 0.71f), Pal.Cream).Reset();
            }
            // Bancada de ferramentas.
            var b = new Vector3(16.5f, 0, North - 1.2f);
            k.Planks(b + new Vector3(0, 0.86f, 0), new Vector3(3, 0.1f, 1), 4, Pal.WoodMid, 0.01f);
            foreach (int x in new[] { -1, 1 }) k.Box(b + new Vector3(x * 1.25f, 0.4f, 0), new Vector3(0.4f, 0.82f, 0.85f), Pal.Red, 0.03f);
            for (int i = 0; i < 4; i++) k.Box(b + new Vector3(-1.25f, 0.16f + i * 0.19f, -0.44f), new Vector3(0.3f, 0.03f, 0.03f), Pal.SteelLight);
            k.Box(b + new Vector3(0, 1.7f, 0.45f), new Vector3(2.8f, 1.2f, 0.06f), Pal.Teal, 0.02f);
            for (int i = 0; i < 8; i++) k.Box(b + new Vector3(-1.2f + i * 0.34f, 1.75f, 0.39f), new Vector3(0.07f, 0.35f + 0.1f * (i % 3), 0.04f), i % 2 == 0 ? Pal.Steel : Pal.Orange, 0.01f);
            k.Box(b + new Vector3(0.5f, 1.0f, 0), new Vector3(0.3f, 0.2f, 0.2f), Pal.SteelDark, 0.03f);
            // Cones nos cantos da zona de construção.
            float coneX = FactoryGrid.Width + 0.4f, coneZ = FactoryGrid.Height + 0.4f;
            foreach (var p in new[] { new Vector3(-0.9f, 0, -1.2f), new Vector3(coneX, 0, -1.2f), new Vector3(coneX, 0, coneZ), new Vector3(-0.9f, 0, coneZ) })
            {
                k.Box(p + Vector3.up * 0.025f, new Vector3(0.4f, 0.05f, 0.4f), Pal.Orange, 0.01f);
                k.Cyl(p + Vector3.up * 0.05f, 0.14f, 0.09f, 0.2f, 8, Pal.Orange).Cyl(p + Vector3.up * 0.25f, 0.09f, 0.065f, 0.1f, 8, Pal.Cream).Cyl(p + Vector3.up * 0.35f, 0.065f, 0.03f, 0.13f, 8, Pal.Orange);
            }
            // Extintor.
            k.Cyl(new Vector3(21.5f, 0.9f, North - 0.3f), 0.1f, 0.1f, 0.42f, 8, Pal.Red).Cyl(new Vector3(21.5f, 1.32f, North - 0.3f), 0.04f, 0.04f, 0.08f, 6, Pal.Charcoal);
            k.Build("Adereços", parent);
        }
    }
}
