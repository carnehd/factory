using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Cores partilhadas por todos os modelos. Cada cor é um quadrado da textura Palette.png.</summary>
    public static class Pal
    {
        public const int Charcoal = 0, Steel = 1, SteelDark = 2, SteelLight = 3, Yellow = 4, Orange = 5, Red = 6, Blue = 7,
            Green = 8, Cream = 9, WoodLight = 10, WoodMid = 11, WoodDark = 12, Concrete = 13, ConcreteDark = 14, WallDark = 15,
            WallLight = 16, Rubber = 17, GlowWarm = 18, GlowGreen = 19, GlowRed = 20, GlowBlue = 21, Window = 22, Purple = 23,
            Teal = 24, Cardboard = 25, Navy = 26;

        public const int Grid = 8;

        public static readonly int[] Hex =
        {
            0x2B2F36, 0x8B939C, 0x565D66, 0xC9CED3, 0xF2B233, 0xE2711D, 0xC8402F, 0x2F6FB5,
            0x4C9A52, 0xEDE6D6, 0xC99A5E, 0xA8743F, 0x7A5230, 0xA7A49C, 0x7F7D77, 0x4E6A70,
            0xCFC9BA, 0x1D1F23, 0xFFD890, 0x63E07F, 0xFF5440, 0x5CC8FF, 0xBFD9DE, 0x7A5BA6,
            0x2E9A94, 0xB58A5A, 0x22364F
        };

        /// <summary>Cores que o jogador pode dar às máquinas.</summary>
        public static readonly int[] MachineColors = { Yellow, Blue, Red, Green, Teal, Purple, Cream };

        public static Color Get(int i) =>
            new Color(((Hex[i] >> 16) & 255) / 255f, ((Hex[i] >> 8) & 255) / 255f, (Hex[i] & 255) / 255f);

        /// <summary>0 = mate, 1 = metal, 2 = luminoso.</summary>
        public static int Finish(int i) => i is Steel or SteelDark or SteelLight ? 1 : i >= GlowWarm && i <= GlowBlue ? 2 : 0;
    }

    public static class Mats
    {
        static Material Load(string n) => Resources.Load<Material>("Mats/" + n);
        static Material matte, metal, glow, wood, woodCut, paint, belt, floor, ghost, iron, ironCut, glass, sand;

        public static Material Matte => matte ? matte : matte = Load("Matte");
        public static Material Metal => metal ? metal : metal = Load("Metal");
        public static Material Glow => glow ? glow : glow = Load("Glow");
        public static Material Wood => wood ? wood : wood = Load("Wood");
        public static Material WoodCut => woodCut ? woodCut : woodCut = Load("WoodCut");
        public static Material Iron => iron ? iron : iron = Load("Iron");
        public static Material IronCut => ironCut ? ironCut : ironCut = Load("IronCut");
        public static Material Glass => glass ? glass : glass = Load("Glass");
        public static Material Sand => sand ? sand : sand = Load("Sand");
        public static Material Floor => floor ? floor : floor = Load("Floor");
        /// <summary>Cópia em memória, para o desenho correr sem alterar o ficheiro.</summary>
        public static Material Belt => belt ? belt : belt = new Material(Load("Belt"));
        static Material Paint => paint ? paint : paint = Load("Paint");
        static Material GhostBase => ghost ? ghost : ghost = Load("Ghost");

        static readonly Dictionary<Color, Material> ghosts = new Dictionary<Color, Material>();
        public static Material Ghost(Color c)
        {
            if (!ghosts.TryGetValue(c, out var m) || !m)
            {
                m = new Material(GhostBase);
                m.SetColor("_BaseColor", c);
                ghosts[c] = m;
            }
            return m;
        }

        static readonly Dictionary<int, Material> tags = new Dictionary<int, Material>();
        public static Material ForTag(int tag, Substance m)
        {
            if (tag == FaceTag.Sand) return Sand;
            if (tag == FaceTag.Raw || tag == FaceTag.Cut)
                return m switch
                {
                    Substance.Ferro => tag == FaceTag.Raw ? Iron : IronCut,
                    Substance.Vidro => Glass,
                    _ => tag == FaceTag.Raw ? Wood : WoodCut
                };
            if (!tags.TryGetValue(tag, out var p) || !p)
            {
                p = new Material(Paint);
                p.SetColor("_BaseColor", FaceTag.PaintColors[tag - FaceTag.FirstPaint]);
                tags[tag] = p;
            }
            return p;
        }

        public static Material[] ForShape(PartShape s)
        {
            var r = new Material[s.SubmeshTags.Length];
            for (int i = 0; i < r.Length; i++) r[i] = ForTag(s.SubmeshTags[i], s.substance);
            return r;
        }
    }

    /// <summary>Constrói modelos low poly por código: caixas chanfradas, cilindros e cones numa só malha.</summary>
    public sealed class Kit
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int>[] tris = { new List<int>(), new List<int>(), new List<int>() };
        Matrix4x4 m = Matrix4x4.identity;

        public Kit At(Vector3 pos, Quaternion rot) { m = Matrix4x4.TRS(pos, rot, Vector3.one); return this; }
        public Kit At(Vector3 pos) => At(pos, Quaternion.identity);
        public Kit Reset() { m = Matrix4x4.identity; return this; }

        public Kit Face(int color, params Vector3[] p)
        {
            var normal = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
            normal = m.MultiplyVector(normal).normalized;
            int b = v.Count;
            var t = new Vector2((color % Pal.Grid + 0.5f) / Pal.Grid, (color / Pal.Grid + 0.5f) / Pal.Grid);
            foreach (var q in p) { v.Add(m.MultiplyPoint3x4(q)); n.Add(normal); uv.Add(t); }
            var list = tris[Pal.Finish(color)];
            for (int i = 1; i < p.Length - 1; i++) { list.Add(b); list.Add(b + i); list.Add(b + i + 1); }
            return this;
        }

        /// <summary>Face virada para longe de <paramref name="inside"/>, seja qual for a ordem dos pontos.</summary>
        void Out(int color, Vector3 inside, params Vector3[] p)
        {
            if (Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), p[0] - inside) < 0) System.Array.Reverse(p);
            Face(color, p);
        }

        public Kit Box(Vector3 c, Vector3 s, int color, float bevel = 0)
        {
            Vector3 h = s * 0.5f;
            float b = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
            for (int a = 0; a < 3; a++)
            {
                int a1 = (a + 1) % 3, a2 = (a + 2) % 3;
                for (int s0 = -1; s0 <= 1; s0 += 2)
                {
                    var p = new Vector3[4];
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 q = default;
                        q[a] = s0 * h[a];
                        q[a1] = (i == 0 || i == 3 ? -1 : 1) * (h[a1] - b);
                        q[a2] = (i < 2 ? -1 : 1) * (h[a2] - b);
                        p[i] = c + q;
                    }
                    Out(color, c, p);
                    if (b <= 0) continue;
                    // Aresta entre a face "a" e a face "a1".
                    for (int s1 = -1; s1 <= 1; s1 += 2)
                    {
                        var e = new Vector3[4];
                        for (int i = 0; i < 4; i++)
                        {
                            Vector3 q = default;
                            bool first = i < 2;
                            q[a] = s0 * (first ? h[a] : h[a] - b);
                            q[a1] = s1 * (first ? h[a1] - b : h[a1]);
                            q[a2] = (i == 0 || i == 3 ? -1 : 1) * (h[a2] - b);
                            e[i] = c + q;
                        }
                        Out(color, c, e);
                    }
                }
            }
            if (b > 0)
                for (int i = 0; i < 8; i++)
                {
                    var g = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                    Out(color, c,
                        c + Vector3.Scale(g, new Vector3(h.x, h.y - b, h.z - b)),
                        c + Vector3.Scale(g, new Vector3(h.x - b, h.y, h.z - b)),
                        c + Vector3.Scale(g, new Vector3(h.x - b, h.y - b, h.z)));
                }
            return this;
        }

        /// <summary>Cilindro (ou cone) ao longo de Y, a partir da base.</summary>
        public Kit Cyl(Vector3 basePos, float r0, float r1, float height, int sides, int color)
        {
            Vector3 mid = basePos + Vector3.up * height * 0.5f;
            var a = new Vector3[sides];
            var b = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float t = (i + 0.5f) * Mathf.PI * 2 / sides;
                var d = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
                a[i] = basePos + d * r0;
                b[i] = basePos + d * r1 + Vector3.up * height;
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                if (r1 < 1e-4f) Out(color, mid, a[i], a[j], b[i]);
                else if (r0 < 1e-4f) Out(color, mid, a[i], b[j], b[i]);
                else Out(color, mid, a[i], a[j], b[j], b[i]);
            }
            if (r0 > 1e-4f) Out(color, mid, a);
            if (r1 > 1e-4f) Out(color, mid, b);
            return this;
        }

        /// <summary>Cilindro entre dois pontos.</summary>
        public Kit Rod(Vector3 a, Vector3 b, float r, int sides, int color)
        {
            var keep = m;
            m = keep * Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, b - a), Vector3.one);
            Cyl(Vector3.zero, r, r, (b - a).magnitude, sides, color);
            m = keep;
            return this;
        }

        /// <summary>Seta deitada no chão, a apontar para +Z.</summary>
        public Kit Arrow(Vector3 c, float yaw, float size, int color)
        {
            var keep = m;
            m = keep * Matrix4x4.TRS(c, Quaternion.Euler(0, yaw, 0), Vector3.one * size);
            Face(color, new Vector3(-0.5f, 0, 0), new Vector3(0, 0, 0.5f), new Vector3(0.5f, 0, 0));
            Face(color, new Vector3(-0.2f, 0, -0.5f), new Vector3(-0.2f, 0, 0), new Vector3(0.2f, 0, 0), new Vector3(0.2f, 0, -0.5f));
            m = keep;
            return this;
        }

        public Mesh ToMesh(string name, out Material[] mats)
        {
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            var ms = new List<Material>();
            var used = new List<List<int>>();
            for (int i = 0; i < 3; i++)
            {
                if (tris[i].Count == 0) continue;
                used.Add(tris[i]);
                ms.Add(i == 0 ? Mats.Matte : i == 1 ? Mats.Metal : Mats.Glow);
            }
            mesh.subMeshCount = used.Count;
            for (int i = 0; i < used.Count; i++) mesh.SetTriangles(used[i], i);
            mesh.RecalculateBounds();
            mats = ms.ToArray();
            return mesh;
        }

        public GameObject Build(string name, Transform parent)
        {
            var mesh = ToMesh(name, out var mats);
            return Show(name, parent, mesh, mats);
        }

        /// <summary>Apaga um modelo e as malhas feitas só para ele.</summary>
        public static void DestroyTree(GameObject go)
        {
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh) Object.Destroy(f.sharedMesh);
            Object.Destroy(go);
        }

        public static GameObject Show(string name, Transform parent, Mesh mesh, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }
    }
}
