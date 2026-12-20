using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    public enum ConveyorKind { Atual, Borracha, Rolos, Roldanas, Laminas, Malha, Modular }

    /// <summary>Coisa que roda com o andamento do tapete: um rolo ou um eixo de roldanas.</summary>
    public sealed class Spinner
    {
        public Transform t;
        public Quaternion rest;
        /// <summary>Graus por cada célula que o tapete anda.</summary>
        public float degrees;
        public float angle;
    }

    /// <summary>Variantes de tapete. Cada uma faz o modelo de uma célula, a direito ou em curva.</summary>
    public static class Conveyor
    {
        public static readonly string[] Names =
            { "Simples", "Tela de borracha", "Rolos de aço", "Roldanas", "Lâminas de aço", "Malha de arame", "Modular azul" };

        public static readonly string[] About =
        {
            "Tela lisa entre calhas de chapa galvanizada, com um rolo em cada ponta. É o tapete com que o jogo começa.",
            "Tela preta com nervuras em V entre calhas amarelas, com chumaceiras verdes, pernas quadradas e motor por baixo.",
            "Rolos de aço que rodam entre duas calhas azuis. Nas curvas os rolos são cónicos, com rolos curtos do lado de fora.",
            "Filas de rodinhas cor de laranja em eixos finos. Leve e aberto: vê-se o chão por baixo.",
            "Placas de aço presas a uma corrente de cada lado. Para peças pesadas, como o ferro.",
            "Rede de arame que deixa passar o ar e o calor. Boa para o vidro acabado de sair do forno.",
            "Elos de plástico azul encaixados, sobre calhas claras e com guias dos lados."
        };

        /// <summary>Material da superfície que anda, ou null se a variante não tem tela.</summary>
        public static string SurfaceMaterial(ConveyorKind k) => k switch
        {
            ConveyorKind.Atual or ConveyorKind.Borracha => "Belt",
            ConveyorKind.Laminas => "BeltSlat",
            ConveyorKind.Malha => "BeltMesh",
            ConveyorKind.Modular => "BeltModular",
            _ => null
        };

        const float T = BeltPath.Top;
        /// <summary>Meia largura da zona que leva as peças.</summary>
        const float Wide = 0.37f;
        static readonly int[] Sides = { -1, 1 };

        /// <summary>Percurso de uma célula. Dá o sítio, o lado direito e a frente em cada ponto.</summary>
        internal readonly struct Path
        {
            public readonly int a, b;
            public readonly bool curve;
            /// <summary>1 se o lado de dentro da curva fica à direita, -1 se fica à esquerda.</summary>
            public readonly int inner;

            public Path(int a, int b)
            {
                this.a = a;
                this.b = b;
                curve = a != b;
                Vector3 right = Dir.World(a + 1);
                inner = curve ? (Vector3.Dot(Dir.World(b), right) > 0 ? 1 : -1) : 0;
            }

            public void At(float t, out Vector3 p, out Vector3 side, out Vector3 fwd)
            {
                BeltPath.Eval(a, b, t, false, out p, out _);
                fwd = curve ? Vector3.Slerp(Dir.World(a), Dir.World(b), t).normalized : Dir.World(a);
                side = new Vector3(fwd.z, 0, -fwd.x);
            }

            public Quaternion Facing(float t, out Vector3 p)
            {
                At(t, out p, out _, out var fwd);
                return Quaternion.LookRotation(fwd, Vector3.up);
            }

            /// <summary>Caminho andado ao meio do tapete, em células, de uma ponta à outra.</summary>
            public float Length => curve ? Mathf.PI * 0.25f : 1;
        }

        public static void Build(ConveyorKind kind, int a, int b, Transform parent, Material surface, List<Spinner> spin)
        {
            if (kind == ConveyorKind.Atual)
            {
                BeltModel.Create(1 << a, 1 << b, parent);
                var old = parent.Find("Tela");
                if (old) old.GetComponent<MeshRenderer>().sharedMaterial = surface;
                return;
            }
            var p = new Path(a, b);
            var k = new Kit();
            bool sheet = true, shadow = true;
            switch (kind)
            {
                case ConveyorKind.Borracha:
                    Channels(k, p, Pal.Yellow, T - 0.2f, T + 0.04f);
                    // Saia que tapa a borda da tela, mesa onde ela desliza e a volta por baixo.
                    foreach (int s in Sides) Bar(k, p, s * 0.394f, 0.023f, T - 0.03f, T + 0.012f, Pal.Charcoal);
                    Bar(k, p, 0, 0.372f, T - 0.05f, T - 0.014f, Pal.SteelDark);
                    Bar(k, p, 0, 0.36f, T - 0.155f, T - 0.14f, Pal.Rubber);
                    Idlers(k, p, T - 0.178f, 0.022f);
                    Bolts(k, p, T - 0.08f, 4);
                    Legs(k, p, Pal.Charcoal, T - 0.2f, 0.05f);
                    break;

                case ConveyorKind.Rolos:
                    Channels(k, p, Pal.Blue, T - 0.17f, T + 0.03f);
                    Tie(k, p, 0.5f, T - 0.15f);
                    Legs(k, p, Pal.Charcoal, T - 0.17f, 0.05f);
                    Rollers(k, p, parent, spin);
                    sheet = false;
                    break;

                case ConveyorKind.Roldanas:
                    Channels(k, p, Pal.Steel, T - 0.15f, T + 0.012f);
                    Tie(k, p, 0.5f, T - 0.135f);
                    Legs(k, p, Pal.SteelDark, T - 0.15f, 0.045f);
                    Wheels(k, p, parent, spin);
                    sheet = false;
                    break;

                case ConveyorKind.Laminas:
                    Channels(k, p, Pal.Red, T - 0.21f, T + 0.03f);
                    // Resguardo da corrente, apoio das lâminas e a volta por baixo.
                    foreach (int s in Sides) Bar(k, p, s * 0.394f, 0.023f, T - 0.03f, T + 0.02f, Pal.Charcoal);
                    Bar(k, p, 0, 0.372f, T - 0.06f, T - 0.016f, Pal.SteelDark);
                    Bar(k, p, 0, 0.36f, T - 0.172f, T - 0.152f, Pal.Steel);
                    Idlers(k, p, T - 0.19f, 0.02f);
                    Bolts(k, p, T - 0.07f, 5);
                    Bolts(k, p, T - 0.16f, 5);
                    Legs(k, p, Pal.Charcoal, T - 0.21f, 0.065f);
                    break;

                case ConveyorKind.Malha:
                    Channels(k, p, Pal.SteelLight, T - 0.16f, T + 0.03f);
                    // A rede assenta em três varões e vê-se através dela.
                    foreach (float off in new[] { -0.24f, 0, 0.24f }) Bar(k, p, off, 0.008f, T - 0.032f, T - 0.009f, Pal.Steel);
                    Tie(k, p, 0.25f, T - 0.048f, 0.03f);
                    Tie(k, p, 0.75f, T - 0.048f, 0.03f);
                    Idlers(k, p, T - 0.145f, 0.018f);
                    Legs(k, p, Pal.Steel, T - 0.16f, 0.045f);
                    Show("Retorno", parent, Sheet(p, T - 0.122f, 0.36f, true), surface, false);
                    shadow = false;
                    break;

                case ConveyorKind.Modular:
                    Channels(k, p, Pal.Cream, T - 0.19f, T + 0.016f);
                    foreach (int s in Sides)
                    {
                        // Calha de desgaste junto aos elos e guia redonda em cima de postes.
                        Bar(k, p, s * 0.394f, 0.023f, T - 0.03f, T + 0.008f, Pal.SteelLight);
                        Bar(k, p, s * 0.455f, 0.011f, T + 0.105f, T + 0.127f, Pal.SteelLight);
                    }
                    foreach (float t in new[] { 0.25f, 0.75f })
                    {
                        var q = p.Facing(t, out var c);
                        k.At(c, q);
                        foreach (int s in Sides) k.Box(new Vector3(s * 0.455f, T + 0.06f, 0), new Vector3(0.016f, 0.09f, 0.016f), Pal.SteelLight);
                        k.Reset();
                    }
                    Bar(k, p, 0, 0.372f, T - 0.05f, T - 0.014f, Pal.Cream);
                    Bar(k, p, 0, 0.36f, T - 0.155f, T - 0.14f, Pal.Blue);
                    Idlers(k, p, T - 0.178f, 0.022f);
                    Legs(k, p, Pal.SteelLight, T - 0.19f, 0.045f);
                    break;
            }
            k.Build("Estrutura", parent);
            if (sheet) Show("Tela", parent, Sheet(p, T - 0.006f, Wide, false), surface, shadow);
        }

        static Vector3 Up(float y) => Vector3.up * y;

        internal static void Show(string name, Transform parent, Mesh mesh, Material mat, bool shadow)
        {
            var r = Kit.Show(name, parent, mesh, mat).GetComponent<MeshRenderer>();
            if (!shadow) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- Estrutura ----------

        /// <summary>Barra de secção retangular ao longo do percurso. off = desvio para a direita do meio.</summary>
        internal static void Bar(Kit k, Path p, float off, float half, float y0, float y1, int color)
        {
            int n = p.curve ? 8 : 1;
            Vector3 pl = default, pr = default, d = Up(y0), u = Up(y1);
            for (int s = 0; s <= n; s++)
            {
                p.At(s / (float)n, out var c, out var side, out _);
                Vector3 l = c + side * (off - half), r = c + side * (off + half);
                if (s == 0) k.Face(color, r + d, l + d, l + u, r + u);
                else
                {
                    k.Face(color, pl + u, l + u, r + u, pr + u);
                    k.Face(color, pr + d, r + d, l + d, pl + d);
                    k.Face(color, pl + d, l + d, l + u, pl + u);
                    k.Face(color, r + d, pr + d, pr + u, r + u);
                }
                if (s == n) k.Face(color, l + d, r + d, r + u, l + u);
                pl = l;
                pr = r;
            }
        }

        /// <summary>Duas calhas em C, viradas para fora, onde tudo o resto se prende.</summary>
        static void Channels(Kit k, Path p, int color, float y0, float y1)
        {
            foreach (int s in Sides)
            {
                Bar(k, p, s * 0.428f, 0.011f, y0, y1, color);
                Bar(k, p, s * 0.452f, 0.014f, y1 - 0.014f, y1, color);
                Bar(k, p, s * 0.452f, 0.014f, y0, y0 + 0.014f, color);
            }
        }

        /// <summary>Cabeças de parafuso por fora das calhas.</summary>
        static void Bolts(Kit k, Path p, float y, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var q = p.Facing((i + 0.5f) / count, out var c);
                k.At(c, q);
                foreach (int s in Sides) k.Rod(new Vector3(s * 0.438f, y, 0), new Vector3(s * 0.45f, y, 0), 0.015f, 6, Pal.SteelLight);
            }
            k.Reset();
        }

        /// <summary>Travessa de uma calha à outra.</summary>
        static void Tie(Kit k, Path p, float t, float y, float thick = 0.04f)
        {
            var q = p.Facing(t, out var c);
            k.At(c, q).Box(new Vector3(0, y, 0), new Vector3(0.84f, 0.03f, thick), Pal.SteelDark, 0.005f).Reset();
        }

        /// <summary>Rolos de apoio por baixo, que não se veem rodar.</summary>
        static void Idlers(Kit k, Path p, float y, float r)
        {
            foreach (float t in new[] { 0.25f, 0.75f })
            {
                var q = p.Facing(t, out var c);
                k.At(c, q).Rod(new Vector3(-0.416f, y, 0), new Vector3(0.416f, y, 0), r, 8, Pal.Steel);
            }
            k.Reset();
        }

        /// <summary>Cavalete: duas pernas com sapata regulável e uma travessa.</summary>
        internal static void Legs(Kit k, Path p, int color, float top, float thick)
        {
            var q = p.Facing(0.5f, out var c);
            k.At(c, q);
            foreach (int s in Sides)
            {
                float x = s * 0.4f;
                k.Box(new Vector3(x, (top + 0.05f) * 0.5f, 0), new Vector3(thick, top - 0.05f, thick), color, 0.007f);
                k.Cyl(new Vector3(x, 0.02f, 0), 0.016f, 0.016f, 0.035f, 6, Pal.SteelLight);
                k.Box(new Vector3(x, 0.012f, 0), new Vector3(0.12f, 0.024f, 0.12f), Pal.SteelDark, 0.006f);
                // Esquadro que prende a perna à calha.
                k.Box(new Vector3(x, top - 0.03f, 0), new Vector3(thick + 0.03f, 0.06f, thick + 0.05f), color, 0.006f);
            }
            k.Box(new Vector3(0, 0.14f, 0), new Vector3(0.8f - thick, 0.034f, 0.034f), color, 0.006f);
            k.Reset();
        }

        // ---------- Superfície que anda ----------

        /// <summary>Faixa plana ao longo do percurso. A textura corre de 0 a 1 em cada célula.</summary>
        internal static Mesh Sheet(Path p, float y, float half, bool back)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var c = new List<Color>();
            var tr = new List<int>();
            int seg = p.curve ? 8 : 1;
            for (int s = 0; s <= seg; s++)
            {
                float t = s / (float)seg;
                p.At(t, out var at, out var side, out _);
                at.y = y;
                if (s > 0) { int q = v.Count; tr.AddRange(new[] { q - 2, q, q - 1, q, q + 1, q - 1 }); }
                v.Add(at - side * half);
                v.Add(at + side * half);
                for (int i = 0; i < 2; i++)
                {
                    n.Add(Vector3.up);
                    uv.Add(new Vector2(i, back ? 1 - t : t));
                    c.Add(Color.black);
                }
            }
            var m = new Mesh { name = "Tela" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetUVs(1, uv);
            m.SetColors(c);
            m.SetTriangles(tr, 0);
            m.RecalculateBounds();
            return m;
        }

        // ---------- Rolos ----------

        static readonly Dictionary<string, (Mesh mesh, Material[] mats)> turned = new Dictionary<string, (Mesh, Material[])>();

        /// <summary>Rolo deitado ao longo de X, com um raio em cada ponta.</summary>
        internal static (Mesh mesh, Material[] mats) Roller(float half, float left, float right)
        {
            string key = System.FormattableString.Invariant($"r{half:F3}|{left:F3}|{right:F3}");
            if (turned.TryGetValue(key, out var e) && e.mesh) return e;
            const float c = 0.006f, axle = 0.011f, seam = 0.0015f, w = 0.006f;
            var k = new Kit();
            k.Lathe(14, true,
                (-half - 0.014f, axle, Pal.SteelDark), (-half, axle, Pal.SteelDark), (-half, left - c, Pal.Steel), (-half + c, left, Pal.SteelLight),
                (half - c, right, Pal.Steel), (half, right - c, Pal.SteelDark), (half, axle, Pal.SteelDark), (half + 0.014f, axle, Pal.SteelDark));
            // Costura de soldadura do tubo: é por ela que se vê o rolo rodar.
            k.Face(Pal.Steel, new Vector3(-half + c, left + seam, -w), new Vector3(-half + c, left + seam, w),
                new Vector3(half - c, right + seam, w), new Vector3(half - c, right + seam, -w));
            e.mesh = k.ToMesh("Rolo", out e.mats);
            Kit.Share(e.mesh);
            return turned[key] = e;
        }

        static void Spin(Transform parent, List<Spinner> spin, (Mesh mesh, Material[] mats) model, Vector3 at, Vector3 fwd, Vector3 axis, float degrees)
        {
            var go = Kit.Show("Rolo", parent, model.mesh, model.mats);
            var rest = Quaternion.LookRotation(fwd, Vector3.Cross(fwd, axis));
            go.transform.localPosition = at;
            go.transform.localRotation = rest;
            spin.Add(new Spinner { t = go.transform, rest = rest, degrees = degrees });
        }

        static void Nut(Kit k, Vector3 c, Quaternion q, int side, float y, float r = 0.02f)
        {
            k.At(c, q).Rod(new Vector3(side * 0.438f, y, 0), new Vector3(side * 0.452f, y, 0), r, 6, Pal.SteelLight).Reset();
        }

        static void Rollers(Kit k, Path p, Transform parent, List<Spinner> spin)
        {
            const float half = 0.405f;
            if (!p.curve)
            {
                const float r = 0.05f;
                for (int i = 0; i < 6; i++)
                {
                    p.At((i + 0.5f) / 6, out var c, out var side, out var fwd);
                    Spin(parent, spin, Roller(half, r, r), c + Up(T - r), fwd, side, Mathf.Rad2Deg / r);
                    foreach (int s in Sides) Nut(k, c, Quaternion.LookRotation(fwd), s, T - r);
                }
                return;
            }

            // Curva: rolos cónicos de lado a lado e, entre eles, rolos curtos só na metade de fora.
            const float thin = 0.014f, thick = 0.055f, shortIn = 0.03f, shortFrom = 0.02f;
            for (int i = 0; i < 4; i++)
            {
                p.At((i + 0.5f) / 4, out var c, out var side, out var fwd);
                float left = p.inner > 0 ? thick : thin, right = p.inner > 0 ? thin : thick, mid = (thin + thick) * 0.5f;
                Vector3 axis = (side * (2 * half) + Up(left - right)).normalized;
                Spin(parent, spin, Roller(half, left, right), c + Up(T - mid), fwd, axis, p.Length * Mathf.Rad2Deg / mid);
                var q = Quaternion.LookRotation(fwd);
                Nut(k, c, q, -1, T - left, 0.017f);
                Nut(k, c, q, 1, T - right, 0.017f);
            }
            Bar(k, p, -p.inner * 0.004f, 0.01f, T - 0.16f, T - 0.082f, Pal.SteelDark);
            for (int i = 1; i < 4; i++)
            {
                p.At(i / 4f, out var c, out var side, out var fwd);
                float h = (half - shortFrom) * 0.5f, centre = (half + shortFrom) * 0.5f, mid = (shortIn + thick) * 0.5f;
                // Para fora é o lado contrário ao de dentro.
                int o = -p.inner;
                float left = o > 0 ? shortIn : thick, right = o > 0 ? thick : shortIn;
                Vector3 axis = (side * (2 * h) + Up(left - right)).normalized;
                float travel = (0.5f + centre) * Mathf.PI * 0.5f;
                Spin(parent, spin, Roller(h, left, right), c + side * (o * centre) + Up(T - mid), fwd, axis, travel * Mathf.Rad2Deg / mid);
                var q = Quaternion.LookRotation(fwd);
                Nut(k, c, q, o, T - thick, 0.017f);
                k.At(c, q).Box(new Vector3(o * 0.006f, T - 0.052f, 0), new Vector3(0.014f, 0.07f, 0.04f), Pal.SteelDark, 0.003f).Reset();
            }
        }

        // ---------- Roldanas ----------

        const float WheelRadius = 0.052f;

        /// <summary>Um eixo com as suas rodinhas. Os eixos pares e ímpares levam-nas desencontradas.</summary>
        static (Mesh mesh, Material[] mats) Axle(bool odd)
        {
            string key = odd ? "axle1" : "axle0";
            if (turned.TryGetValue(key, out var e) && e.mesh) return e;
            const float r = WheelRadius, w = 0.044f, c = 0.007f, rod = 0.011f, hub = 0.024f;
            float[] at = odd ? new[] { -0.21f, -0.07f, 0.07f, 0.21f } : new[] { -0.28f, -0.14f, 0, 0.14f, 0.28f };
            var pts = new List<(float, float, int)> { (-0.418f, rod, Pal.SteelDark) };
            foreach (float x in at)
            {
                pts.Add((x - w / 2, rod, Pal.Cream));
                pts.Add((x - w / 2, hub, Pal.Orange));
                pts.Add((x - w / 2, r - c, Pal.Orange));
                pts.Add((x - w / 2 + c, r, Pal.Orange));
                pts.Add((x + w / 2 - c, r, Pal.Orange));
                pts.Add((x + w / 2, r - c, Pal.Orange));
                pts.Add((x + w / 2, hub, Pal.Cream));
                pts.Add((x + w / 2, rod, Pal.SteelDark));
            }
            pts.Add((0.418f, rod, Pal.SteelDark));
            var k = new Kit();
            k.Lathe(12, false, pts.ToArray());
            // Duas marcas de molde em cada face, para se ver a roda a rodar.
            foreach (float x in at)
                foreach (int s in Sides)
                    foreach (int up in Sides)
                        k.Box(new Vector3(x + s * (w / 2 + 0.0012f), up * 0.039f, 0), new Vector3(0.003f, 0.012f, 0.024f), Pal.Cream);
            e.mesh = k.ToMesh("Roldanas", out e.mats);
            Kit.Share(e.mesh);
            return turned[key] = e;
        }

        static void Wheels(Kit k, Path p, Transform parent, List<Spinner> spin)
        {
            const int count = 6;
            for (int i = 0; i < count; i++)
            {
                p.At((i + 0.5f) / count, out var c, out var side, out var fwd);
                Spin(parent, spin, Axle(i % 2 == 1), c + Up(T - WheelRadius), fwd, side, p.Length * Mathf.Rad2Deg / WheelRadius);
                foreach (int s in Sides) Nut(k, c, Quaternion.LookRotation(fwd), s, T - WheelRadius, 0.014f);
            }
        }
    }
}
