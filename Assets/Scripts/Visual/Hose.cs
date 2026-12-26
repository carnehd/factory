using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Mangueira ou cabo que passa por vários pontos e se dobra com eles. Com anéis fica corrugada.</summary>
    public sealed class Hose
    {
        const int Fine = 160;
        readonly float r, length;
        readonly bool ribs;
        readonly MeshFilter shown;
        /// <summary>A mangueira com os anéis todos, e a lisa, que só se faz se for precisa.</summary>
        Cut whole, light;
        readonly Vector3[] line = new Vector3[Fine + 1];
        readonly float[] far = new float[Fine + 1];

        /// <summary>Uma forma de a desenhar: quantos anéis e quantos lados leva.</summary>
        sealed class Cut
        {
            public readonly int rings, sides;
            public readonly Mesh mesh;
            public readonly Vector3[] v, n;
            public readonly float[] cos, sin;
            public readonly int triangles;

            public Cut(string name, float r, float length, int rings, int sides)
            {
                (this.rings, this.sides) = (rings, sides);
                v = new Vector3[rings * (sides + 1)];
                n = new Vector3[v.Length];
                (cos, sin) = (Circle(Mathf.Cos, sides), Circle(Mathf.Sin, sides));
                // Todas as mangueiras com a mesma medida se ligam da mesma maneira: só se faz uma vez.
                if (!made.TryGetValue((r, length, rings, sides), out var kept)) made[(r, length, rings, sides)] = kept = Wire(r, length, rings, sides);
                var (place, tr) = kept;
                mesh = new Mesh { name = name };
                mesh.MarkDynamic();
                mesh.vertices = v;
                mesh.normals = n;
                mesh.SetUVs(0, place);
                mesh.SetUVs(1, place);
                mesh.colors = new Color[v.Length];
                mesh.SetTriangles(tr, 0);
                triangles = tr.Length / 3;
            }

            static readonly Dictionary<(float, float, int, int), (Vector2[], int[])> made = new Dictionary<(float, float, int, int), (Vector2[], int[])>();
            static (Vector2[], int[]) Wire(float r, float length, int rings, int sides)
            {
                var place = new Vector2[rings * (sides + 1)];
                var tr = new int[(rings - 1) * sides * 6];
                for (int i = 0, k = 0; i < rings; i++)
                    for (int j = 0; j <= sides; j++)
                    {
                        int x = i * (sides + 1) + j;
                        place[x] = new Vector2(j * r * 6.3f / sides, i * length / rings);
                        if (i == 0 || j == 0) continue;
                        int a = x - sides - 2, b = x - sides - 1;
                        (tr[k++], tr[k++], tr[k++], tr[k++], tr[k++], tr[k++]) = (a, b, x, a, x, x - 1);
                    }
                return (place, tr);
            }
        }

        bool plain;
        /// <summary>De longe os anéis são mais finos do que um ponto do ecrã: basta um tubo liso, que se dobra com muito menos contas.</summary>
        internal bool Plain
        {
            set
            {
                if (plain == value) return;
                plain = value;
                if (plain) light ??= new Cut(whole.mesh.name, r, length, Mathf.CeilToInt(length / 0.035f) + 2, 6);
                shown.sharedMesh = (plain ? light : whole).mesh;
                var p = last;
                last = null;
                if (p != null) Set(p);
            }
        }

        /// <summary>Apaga a forma que não está à vista: a outra vai com o objeto.</summary>
        internal void Drop() { if (light != null) Object.Destroy((plain ? whole : light).mesh); }

        /// <summary>Para os ensaios: a que distância está a ponta desenhada do sítio onde devia estar.</summary>
        internal float Gap()
        {
            var use = plain ? light : whole;
            var at = use.mesh.vertices;
            Vector3 end = Vector3.zero;
            for (int j = 0; j < use.sides; j++) end += at[at.Length - 1 - j] / use.sides;
            return Vector3.Distance(end, last[last.Length - 1]);
        }

        public int Triangles => whole.triangles;
        readonly MeshRenderer look;
        /// <summary>De longe a sombra de uma mangueira não se distingue da do braço.</summary>
        internal bool Dark { set { var m = value ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; if (look.shadowCastingMode != m) look.shadowCastingMode = m; } }

        /// <param name="length">Comprimento aproximado, para saber quantos anéis leva.</param>
        public Hose(string name, Transform parent, Material mat, float r, float length, bool ribs)
        {
            this.r = r;
            this.ribs = ribs;
            this.length = length;
            whole = new Cut(name, r, length, ribs ? Mathf.CeilToInt(length / 0.011f) * 4 : Mathf.CeilToInt(length / 0.02f) + 2, 10);
            look = Kit.Show(name, parent, whole.mesh, mat).GetComponent<MeshRenderer>();
            shown = look.GetComponent<MeshFilter>();
        }

        Vector3[] last;
        const UnityEngine.Rendering.MeshUpdateFlags Quick = UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices | UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds;

        static float[] Circle(System.Func<float, float> f, int sides)
        {
            var a = new float[sides + 1];
            for (int j = 0; j <= sides; j++) a[j] = f(j * Mathf.PI * 2 / sides);
            return a;
        }

        /// <summary>
        /// Passa a mangueira por estes pontos, com curvas suaves. São milhares de vértices: se os pontos não mexeram, não
        /// faz nada, e as contas estão escritas por extenso porque assim demoram muito menos.
        /// </summary>
        public void Set(params Vector3[] p)
        {
            bool same = last != null && last.Length == p.Length;
            for (int i = 0; same && i < p.Length; i++) same = (p[i] - last[i]).sqrMagnitude < 1e-9f;
            if (same) return;
            last = p;
            if (!Together) { Work(); Upload(); }
            else if (!waiting)
            {
                if (!hooked) { hooked = true; Application.onBeforeRender += Flush; }
                waiting = true;
                queue.Add(this);
            }
        }

        /// <summary>Com muitos braços as mangueiras fazem-se todas ao mesmo tempo, nos vários núcleos, mesmo antes de se desenhar a imagem.</summary>
        internal static bool Together;
        static readonly List<Hose> queue = new List<Hose>();
        bool waiting;
        Bounds around;

        static bool hooked;
        static void Flush()
        {
            if (queue.Count == 0) return;
            System.Threading.Tasks.Parallel.For(0, queue.Count, i => queue[i].Work());
            foreach (var h in queue) { h.waiting = false; h.Upload(); }
            queue.Clear();
        }

        void Upload()
        {
            var use = plain ? light : whole;
            if (!use.mesh) return;
            use.mesh.SetVertices(use.v, 0, use.v.Length, Quick);
            use.mesh.SetNormals(use.n, 0, use.n.Length, Quick);
            use.mesh.bounds = around;
        }

        /// <summary>Só contas: pode correr em qualquer núcleo.</summary>
        void Work()
        {
            var p = last;
            var use = plain ? light : whole;
            int rings = use.rings, Sides = use.sides, Fine = plain ? 48 : Hose.Fine;
            bool ribs = this.ribs && !plain;
            // Com os anéis, a parte de fora e a de dentro ficam em média a esta distância do meio.
            float r = this.ribs && plain ? this.r * 0.94f : this.r;
            var (v, n, cos, sin) = (use.v, use.n, use.cos, use.sin);
            int spans = p.Length - 1;
            Vector3 low = p[0], high = p[0];
            for (int i = 0; i <= Fine; i++)
            {
                float u = i / (float)Fine * spans;
                int k = Mathf.Min((int)u, spans - 1);
                float t = u - k;
                Vector3 b = p[k], c = p[k + 1], a = k > 0 ? p[k - 1] : b * 2 - c, d = k + 2 <= spans ? p[k + 2] : c * 2 - b;
                line[i] = 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t));
                far[i] = i == 0 ? 0 : far[i - 1] + (line[i] - line[i - 1]).magnitude;
                low = Vector3.Min(low, line[i]);
                high = Vector3.Max(high, line[i]);
            }
            Vector3 start = (line[1] - line[0]).normalized;
            Vector3 side = Vector3.Cross(start, Mathf.Abs(start.y) > 0.8f ? Vector3.right : Vector3.up).normalized;
            for (int i = 0, k = 0, x = 0; i < rings; i++)
            {
                // Quatro cortes por anel: vale, subida, crista e descida.
                float s = far[Fine] * i / (rings - 1);
                while (k < Fine - 1 && far[k + 1] < s) k++;
                Vector3 c = Vector3.Lerp(line[k], line[k + 1], Mathf.InverseLerp(far[k], far[k + 1], s));
                Vector3 fwd = (line[Mathf.Min(k + 2, Fine)] - line[Mathf.Max(k - 1, 0)]).normalized;
                side = (side - fwd * Vector3.Dot(side, fwd)).normalized;
                Vector3 up = Vector3.Cross(fwd, side);
                int part = i & 3;
                float wide = !ribs || part == 1 || part == 2 ? r : r * 0.82f;
                float lean = !ribs ? 0 : part == 0 ? -0.5f : part == 1 ? -0.6f : part == 2 ? 0.6f : 0.5f;
                // O raio e o eixo são perpendiculares, por isso o comprimento da normal sabe-se logo.
                float unit = 1 / Mathf.Sqrt(1 + lean * lean), fx = fwd.x * lean, fy = fwd.y * lean, fz = fwd.z * lean;
                for (int j = 0; j <= Sides; j++, x++)
                {
                    float cj = cos[j], sj = sin[j], dx = side.x * cj + up.x * sj, dy = side.y * cj + up.y * sj, dz = side.z * cj + up.z * sj;
                    ref var q = ref v[x];
                    q.x = c.x + dx * wide;
                    q.y = c.y + dy * wide;
                    q.z = c.z + dz * wide;
                    ref var m = ref n[x];
                    m.x = (dx + fx) * unit;
                    m.y = (dy + fy) * unit;
                    m.z = (dz + fz) * unit;
                }
            }
            around = new Bounds((low + high) / 2, high - low + Vector3.one * (r * 2));
        }
    }
}
