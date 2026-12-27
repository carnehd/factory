using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Rolo, Tábua e Chapa ainda só chegam na zona de testes das matérias-primas (Factory.exe -materiais).</summary>
    public enum RawForm { Cubo, Cilindro, Barra, Varão, Rolo, Tábua, Chapa }
    public enum Substance { Madeira, Ferro, Vidro, Areia, Alumínio }

    /// <summary>Matéria-prima: um material numa das formas em que chega à fábrica.</summary>
    public readonly struct RawKind : System.IEquatable<RawKind>
    {
        public readonly RawForm form;
        public readonly Substance substance;
        public RawKind(RawForm form, Substance substance) { this.form = form; this.substance = substance; }

        /// <summary>A areia só chega em caixas, e só o forno a aceita.</summary>
        public static readonly RawKind Sand = new RawKind(RawForm.Cubo, Substance.Areia);
        /// <summary>As formas que a fábrica já encomenda. As outras só entram no jogo depois de aprovadas na zona de testes.</summary>
        public static readonly RawForm[] Classic = { RawForm.Cubo, RawForm.Cilindro, RawForm.Barra, RawForm.Varão };
        public static implicit operator RawKind(RawForm f) => new RawKind(f, Substance.Madeira);
        public bool Equals(RawKind o) => form == o.form && substance == o.substance;
        public override bool Equals(object o) => o is RawKind k && Equals(k);
        public override int GetHashCode() => (int)form * 16 + (int)substance;
        public static bool operator ==(RawKind a, RawKind b) => a.Equals(b);
        public static bool operator !=(RawKind a, RawKind b) => !a.Equals(b);
        public override string ToString() => substance == Substance.Areia ? "Caixa de areia" : form + " de " + substance.ToString().ToLower();
    }

    /// <summary>Um sólido fechado de um só material. Uma peça montada tem vários, encostados uns aos outros.</summary>
    public sealed class SolidPart
    {
        public readonly List<Poly> polys;
        public readonly Substance substance;
        /// <summary>Da peça para o tronco (ou bloco de ferro) de onde saiu: veio em Z, medula em XY = 0. Só conta para o aspeto.</summary>
        public readonly Matrix4x4 trunk;

        public SolidPart(List<Poly> polys, Substance substance) : this(polys, substance, substance == Substance.Madeira ? RawTrunk(polys) : Matrix4x4.identity) { }

        public SolidPart(List<Poly> polys, Substance substance, Matrix4x4 trunk)
        {
            this.polys = polys;
            this.substance = substance;
            this.trunk = trunk;
        }

        /// <summary>A mesma parte noutro sítio, com o veio atrás.</summary>
        public SolidPart Moved(V3d d) => new SolidPart(Solid.Map(polys, v => v + d), substance, trunk * Matrix4x4.Translate(-d.ToVector3()));

        /// <summary>Os redondos têm a medula quase ao centro, de pé; os quadrados são serrados ao lado dela, deitados.</summary>
        static Matrix4x4 RawTrunk(List<Poly> source) =>
            source.Exists(p => p.smooth && p.tag != FaceTag.Cut)
                ? Matrix4x4.TRS(new Vector3(0.13f, 0.06f, 0.62f), Quaternion.Euler(90, 0, 0), Vector3.one)
                : Matrix4x4.Translate(new Vector3(0.74f, 0.2f, 0.9f));

        /// <summary>Se a peça só foi rodada ou prensada, devolve o caminho de volta; senão não mexeu.</summary>
        public static Matrix4x4 Undo(List<Poly> was, List<Poly> now)
        {
            if (was.Count != now.Count) return Matrix4x4.identity;
            var a = new List<Vector3>();
            var b = new List<Vector3>();
            for (int i = 0; i < was.Count; i++)
            {
                if (was[i].v.Length != now[i].v.Length) return Matrix4x4.identity;
                foreach (var q in was[i].v) a.Add(q.ToVector3());
                foreach (var q in now[i].v) b.Add(q.ToVector3());
            }
            // Quatro vértices bem afastados chegam para saber a transformação; os outros confirmam-na.
            int Widest(System.Func<Vector3, float> f)
            {
                int best = 0;
                for (int i = 1; i < b.Count; i++) if (f(b[i] - b[0]) > f(b[best] - b[0])) best = i;
                return best;
            }
            int x = Widest(d => d.sqrMagnitude);
            Vector3 dx = b[x] - b[0];
            int y = Widest(d => Vector3.Cross(dx, d).sqrMagnitude);
            Vector3 n = Vector3.Cross(dx, b[y] - b[0]);
            int z = Widest(d => Mathf.Abs(Vector3.Dot(n, d)));
            Matrix4x4 Frame(List<Vector3> l)
            {
                Vector4 o = l[0];
                o.w = 1;
                return new Matrix4x4(l[x] - l[0], l[y] - l[0], l[z] - l[0], o);
            }
            var r = Frame(a) * Frame(b).inverse;
            for (int i = 0; i < a.Count; i++) if ((r.MultiplyPoint3x4(b[i]) - a[i]).sqrMagnitude > 1e-6f) return Matrix4x4.identity;
            return r;
        }
    }

    /// <summary>De que é feita cada face de uma peça.</summary>
    public static class FaceTag
    {
        public const int Raw = 0;
        public const int Cut = 1;
        public const int FirstPaint = 2;
        /// <summary>Casca de um tronco. Sai com o torno ou com a tinta; um corte deixa-a onde não tocou.</summary>
        public const int Bark = 98;
        /// <summary>Madeira passada pela lixa.</summary>
        public const int Sanded = 97;
        /// <summary>Vidro ou metal polido, e o risco de um desenho gravado.</summary>
        public const int Polished = 96, Engraved = 95;
        /// <summary>Chapa que rachou por ser dobrada com uma curva apertada de mais.</summary>
        public const int Cracked = 94;
        public const int Sand = 99;

        public static readonly string[] PaintNames = { "Vermelho", "Azul", "Amarelo", "Verde", "Branco", "Preto" };
        public static readonly Color[] PaintColors =
        {
            Hex(0xC8402F), Hex(0x2F6FB5), Hex(0xE9B22E), Hex(0x4C9A52), Hex(0xEFEAE0), Hex(0x2B2D33)
        };
        static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
    }

    /// <summary>
    /// Forma imutável de uma peça, centrada na sua caixa envolvente.
    /// Peças iguais partilham a mesma instância, por isso também partilham o modelo 3D.
    /// </summary>
    public sealed class PartShape
    {
        public readonly List<SolidPart> bodies;
        /// <summary>As faces de todas as partes.</summary>
        public readonly List<Poly> polys;
        public readonly Vector3 size;
        public readonly float volume;
        /// <summary>O material mais duro que a peça leva: é o que manda no tempo de trabalho.</summary>
        public readonly Substance substance;

        Mesh mesh;
        int[] submeshTags;
        readonly Dictionary<int, byte[]> occupancy = new Dictionary<int, byte[]>();

        public PartShape(List<Poly> source, out Vector3 center, Substance substance = Substance.Madeira)
            : this(new List<SolidPart> { new SolidPart(source, substance) }, out center) { }

        public PartShape(List<SolidPart> source, out Vector3 center)
        {
            Solid.Bounds(Faces(source), out var min, out var max);
            V3d c = (min + max) * 0.5;
            center = c.ToVector3();
            bodies = c.Length < 1e-9 ? source : source.ConvertAll(b => b.Moved(-c));
            polys = Faces(bodies);
            size = (max - min).ToVector3();
            foreach (var b in bodies) volume += (float)Solid.Volume(b.polys);
            substance = Has(Substance.Ferro) ? Substance.Ferro : bodies[0].substance;
        }

        /// <summary>Uma peça a meio de um trabalho: fica onde está, sem se voltar a centrar. Só serve para mostrar.</summary>
        public PartShape(List<SolidPart> halfDone)
        {
            bodies = halfDone;
            polys = Faces(bodies);
            Solid.Bounds(polys, out var min, out var max);
            size = (max - min).ToVector3();
            substance = Has(Substance.Ferro) ? Substance.Ferro : bodies[0].substance;
        }

        static List<Poly> Faces(List<SolidPart> parts)
        {
            if (parts.Count == 1) return parts[0].polys;
            var all = new List<Poly>();
            foreach (var b in parts) all.AddRange(b.polys);
            return all;
        }

        public bool Has(Substance s) => bodies.Exists(b => b.substance == s);

        /// <summary>Parte do volume que é deste material, de 0 a 1.</summary>
        public float Share(Substance s)
        {
            double v = 0;
            foreach (var b in bodies) if (b.substance == s) v += Solid.Volume(b.polys);
            return (float)(v / volume);
        }

        public static PartShape Raw(RawKind kind)
        {
            if (!raws.TryGetValue(kind, out var s))
            {
                List<Poly> p = kind.substance == Substance.Areia ? SandBox() : kind.form switch
                {
                    RawForm.Cilindro => Solid.Cylinder(new V3d(0, -0.5, 0), new V3d(0, 0.5, 0), 0.5, 32, FaceTag.Raw),
                    RawForm.Varão => Solid.Cylinder(new V3d(0, -0.6, 0), new V3d(0, 0.6, 0), 0.2, 32, FaceTag.Raw),
                    RawForm.Barra => Solid.Box(0.5, 0.5, 1.2, FaceTag.Raw),
                    // Deitado, como chega: um tronco, um tarugo de ferro ou um bilete de alumínio.
                    RawForm.Rolo => Solid.Cylinder(new V3d(0, 0, -0.6), new V3d(0, 0, 0.6), 0.3, 32, FaceTag.Raw),
                    RawForm.Tábua => Solid.Box(0.5, 0.12, 1.2, FaceTag.Raw),
                    RawForm.Chapa => Solid.Box(1, 0.08, 1.2, FaceTag.Raw),
                    _ => Solid.Box(1, 1, 1, FaceTag.Raw)
                };
                raws[kind] = s = kind.form == RawForm.Rolo && kind.substance == Substance.Madeira ? Log(p) : new PartShape(p, out _, kind.substance);
            }
            return s;
        }

        /// <summary>Tronco com casca à volta. O veio vai ao comprido e a medula fica quase ao centro, com anéis mais apertados.</summary>
        static PartShape Log(List<Poly> round)
        {
            var barked = round.ConvertAll(q => q.smooth ? new Poly(q.v, q.plane, FaceTag.Bark, true) : q);
            var trunk = Matrix4x4.TRS(LogAxis, Quaternion.identity, Vector3.one * LogRings);
            return new PartShape(new List<SolidPart> { new SolidPart(barked, Substance.Madeira, trunk) }, out _);
        }
        static readonly Vector3 LogAxis = new Vector3(0.05f, 0.03f, 1.3f);
        const float LogRings = 2.2f;

        /// <summary>
        /// Sítio na casca desenrolada: à volta do tronco em x e ao comprido em z. A volta toda dá duas repetições
        /// certas da textura (o material tem 0.7 por unidade), por isso não se vê costura.
        /// </summary>
        static Vector3 OnBark(Vector3 block, Vector3 normal)
        {
            float face = Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg, at = Mathf.Atan2(block.y - LogAxis.y, block.x - LogAxis.x) * Mathf.Rad2Deg;
            return new Vector3((face + Mathf.DeltaAngle(face, at)) / 180 / 0.7f, 0, block.z / LogRings);
        }

        static readonly Dictionary<RawKind, PartShape> raws = new Dictionary<RawKind, PartShape>();

        /// <summary>Caixote de madeira aberto, cheio de areia quase até cima.</summary>
        static List<Poly> SandBox()
        {
            const double w = 0.95, h = 0.6, t = 0.07;
            var r = new List<Poly>();
            void Add(double x, double y, double z, double sx, double sy, double sz, int tag) =>
                r.AddRange(Solid.Map(Solid.Box(sx, sy, sz, tag), v => v + new V3d(x, y, z)));
            for (int s = -1; s <= 1; s += 2)
            {
                Add(s * (w - t) / 2, 0, 0, t, h, w, FaceTag.Raw);
                Add(0, 0, s * (w - t) / 2, w - 2 * t, h, t, FaceTag.Raw);
            }
            Add(0, -0.04, 0, w - 2 * t, h - 0.08, w - 2 * t, FaceTag.Sand);
            return r;
        }

        // ---------- Modelo 3D ----------

        public Mesh Mesh { get { if (mesh == null) BuildMesh(); return mesh; } }
        /// <summary>Face e material de cada submesh, pela mesma ordem: ver <see cref="SubmeshKey"/>.</summary>
        public int[] SubmeshTags { get { if (mesh == null) BuildMesh(); return submeshTags; } }

        /// <summary>Junta num só número a etiqueta da face e o material da parte.</summary>
        public static int SubmeshKey(int tag, Substance s) => tag + 1000 * (int)s;

        void BuildMesh()
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var places = new List<Vector3>();
            var looks = new List<Color>();
            var facing = new List<Vector4>();
            var tris = new SortedDictionary<int, List<int>>();
            // A casca usa a mesma textura projetada do ferro, por isso também precisa de saber para onde está virada.
            bool allWood = bodies.TrueForAll(b => b.substance == Substance.Madeira && !b.polys.Exists(q => q.tag == FaceTag.Bark));
            foreach (var body in bodies)
            {
                var faces = body.polys;
                var made = body.substance;
                var corners = SmoothCorners(faces);
                Matrix4x4 block = body.trunk, toBlock = block.inverse.transpose;
                float wall = made == Substance.Vidro ? Wall(faces) : 0;
                var depths = new Dictionary<(long, long, long), float>();
                for (int f = 0; f < faces.Count; f++)
                {
                    // No vidro o interior vem no fim da lista e tem de ser desenhado antes do exterior.
                    var p = faces[made == Substance.Vidro ? faces.Count - 1 - f : f];
                    int key = SubmeshKey(p.tag, made);
                    if (!tris.TryGetValue(key, out var t)) tris[key] = t = new List<int>();
                    int first = verts.Count;
                    Vector3 n = p.plane.n.ToVector3();
                    // O caixote da areia é feito de tábuas de seis faces, cada uma com o seu veio.
                    if (made == Substance.Areia && f % 6 == 0)
                    {
                        block = p.tag == FaceTag.Raw ? Board(faces, f) : body.trunk;
                        toBlock = block.inverse.transpose;
                    }
                    float deep = wall;
                    if (made == Substance.Vidro && !p.smooth)
                    {
                        // Uma medida por plano: os bocados da mesma face ficam com o mesmo tom.
                        var plane = Cell(p.plane.n * (p.plane.d + 10));
                        if (!depths.TryGetValue(plane, out deep)) depths[plane] = deep = Depth(faces, p);
                    }
                    foreach (var q in p.v)
                    {
                        Vector3 v = q.ToVector3();
                        verts.Add(v);
                        Vector3 at = p.smooth ? SmoothNormal(corners[Cell(q)], n) : n;
                        normals.Add(at);
                        bool bark = p.tag == FaceTag.Bark;
                        places.Add(bark ? OnBark(block.MultiplyPoint3x4(v), toBlock.MultiplyVector(n)) : block.MultiplyPoint3x4(v));
                        Vector4 side = bark ? Vector3.up : toBlock.MultiplyVector(at).normalized;
                        // Vermelho: quanto a face corta o veio. 1 é um topo, com os anéis à vista.
                        looks.Add(new Color(Mathf.Abs(side.z), 0, 0));
                        // Ferro, vidro e areia: para onde a face está virada no bloco e a espessura do vidro.
                        side.w = deep;
                        if (!allWood) facing.Add(side);
                    }
                    for (int i = 1; i < p.v.Length - 1; i++) { t.Add(first); t.Add(first + i); t.Add(first + i + 1); }
                }
            }
            mesh = new Mesh { name = "Peça" };
            // É a mesma para todas as peças iguais: apagar um modelo onde esteja uma delas não a pode levar.
            Kit.Share(mesh);
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(1, places);
            mesh.SetColors(looks);
            if (facing.Count > 0) mesh.SetUVs(2, facing);
            mesh.subMeshCount = tris.Count;
            submeshTags = new int[tris.Count];
            int k = 0;
            foreach (var kv in tris)
            {
                submeshTags[k] = kv.Key;
                mesh.SetTriangles(kv.Value, k++);
            }
            mesh.RecalculateBounds();
        }

        /// <summary>Veio ao longo do lado maior da tábua que começa nesta face.</summary>
        static Matrix4x4 Board(List<Poly> polys, int first)
        {
            Vector3 along = default, flat = default;
            float widest = 0;
            for (int f = first; f < first + 6 && f < polys.Count; f++)
            {
                Vector3 a = (polys[f].v[1] - polys[f].v[0]).ToVector3(), b = (polys[f].v[2] - polys[f].v[1]).ToVector3();
                float area = Vector3.Cross(a, b).magnitude;
                if (area <= widest * 1.01f) continue;
                widest = area;
                flat = polys[f].plane.n.ToVector3();
                along = a.sqrMagnitude > b.sqrMagnitude ? a : b;
            }
            return Matrix4x4.TRS(new Vector3(0.5f + first * 0.03f, 0.3f - first * 0.04f, first * 1.7f), Quaternion.Inverse(Quaternion.LookRotation(along, flat)), Vector3.one);
        }

        /// <summary>Espessura média do vidro: pouca numa jarra, muita num bloco.</summary>
        static float Wall(List<Poly> polys)
        {
            double area = 0;
            foreach (var p in polys)
                for (int i = 1; i < p.v.Length - 1; i++) area += V3d.Cross(p.v[i] - p.v[0], p.v[i + 1] - p.v[0]).Length * 0.5;
            return (float)(2 * Solid.Volume(polys) / System.Math.Max(area, 1e-6));
        }

        /// <summary>Vidro que há atrás de uma face plana, a direito. No bordo de um copo é a parede toda, por isso é mais verde.</summary>
        float Depth(List<Poly> polys, Poly face)
        {
            V3d o = default, dir = -face.plane.n;
            foreach (var q in face.v) o += q * (1.0 / face.v.Length);
            double best = size.magnitude;
            foreach (var p in polys)
            {
                // Contas por extenso: isto corre milhares de vezes enquanto se desenha o molde.
                V3d n = p.plane.n;
                double speed = n.x * dir.x + n.y * dir.y + n.z * dir.z;
                if (speed < 1e-6) continue;
                double t = (p.plane.d - n.x * o.x - n.y * o.y - n.z * o.z) / speed;
                if (t < 1e-5 || t >= best) continue;
                V3d hit = o + dir * t;
                bool inside = true;
                for (int i = 0; i < p.v.Length && inside; i++)
                    inside = V3d.Dot(V3d.Cross(p.v[(i + 1) % p.v.Length] - p.v[i], hit - p.v[i]), p.plane.n) > -1e-9;
                if (inside) best = t;
            }
            return (float)best;
        }

        static (long, long, long) Cell(V3d p) =>
            ((long)System.Math.Round(p.x * 1e4), (long)System.Math.Round(p.y * 1e4), (long)System.Math.Round(p.z * 1e4));

        /// <summary>Faces curvas que se encontram em cada vértice, com o ângulo que lá ocupam.</summary>
        static Dictionary<(long, long, long), List<(Vector3 n, float angle)>> SmoothCorners(List<Poly> polys)
        {
            var corners = new Dictionary<(long, long, long), List<(Vector3, float)>>();
            foreach (var p in polys)
            {
                if (!p.smooth) continue;
                for (int i = 0; i < p.v.Length; i++)
                {
                    V3d q = p.v[i], a = p.v[(i + p.v.Length - 1) % p.v.Length] - q, b = p.v[(i + 1) % p.v.Length] - q;
                    if (!corners.TryGetValue(Cell(q), out var l)) corners[Cell(q)] = l = new List<(Vector3, float)>();
                    l.Add((p.plane.n.ToVector3(), Vector3.Angle(a.Normalized.ToVector3(), b.Normalized.ToVector3())));
                }
            }
            return corners;
        }

        /// <summary>Média das faces vizinhas. Acima de 40° é uma aresta a sério e fica marcada.</summary>
        static Vector3 SmoothNormal(List<(Vector3 n, float angle)> around, Vector3 n)
        {
            Vector3 sum = n * 0.001f;
            foreach (var c in around) if (Vector3.Dot(c.n, n) > 0.766f) sum += c.n * c.angle;
            return sum.normalized;
        }

        /// <summary>Só para formas temporárias da Oficina; as da fábrica ficam em cache.</summary>
        public void ReleaseMesh()
        {
            if (mesh != null) { Kit.Unshare(mesh); Object.Destroy(mesh); }
            mesh = null;
        }

        // ---------- Comparação ----------

        const int N = 24;

        float LongestSide => Mathf.Max(size.x, Mathf.Max(size.y, size.z));

        List<Solid.Bsp> bsps;
        /// <summary>Uma peça com a mesma forma e no mesmo sítio, de que esta só muda o aspeto: compara-se por ela.</summary>
        internal PartShape like;

        /// <summary>Diz se um ponto está dentro, fora ou em cima da superfície de alguma das partes.</summary>
        public byte Locate(V3d p)
        {
            if (like != null) return like.Locate(p);
            bsps ??= bodies.ConvertAll(b => Solid.Bsp.Build(b.polys));
            byte r = Solid.Bsp.Outside;
            foreach (var b in bsps)
            {
                byte l = b.Locate(p);
                if (l == Solid.Bsp.Inside) return l;
                if (l == Solid.Bsp.Surface) r = l;
            }
            return r;
        }

        /// <summary>Amostra a peça numa grelha que vai de -alcance a +alcance, em meios milésimos.</summary>
        byte[] Occupancy(int key)
        {
            if (occupancy.TryGetValue(key, out var grid)) return grid;
            if (occupancy.Count > 16) occupancy.Clear();
            occupancy[key] = grid = new byte[N * N * N];
            if (polys.Count == 0) return grid;
            float range = key / 2000f, h = 2 * range / N;
            Vector3 e = size * 0.5f;
            for (int x = 0, i = 0; x < N; x++)
                for (int y = 0; y < N; y++)
                    for (int z = 0; z < N; z++, i++)
                    {
                        var p = new Vector3((x + 0.5f) * h - range, (y + 0.5f) * h - range, (z + 0.5f) * h - range);
                        if (Mathf.Abs(p.x) <= e.x && Mathf.Abs(p.y) <= e.y && Mathf.Abs(p.z) <= e.z)
                            grid[i] = Locate(new V3d(p));
                    }
            return grid;
        }

        /// <summary>Semelhança de 0 a 1, na melhor das 24 orientações possíveis da peça.</summary>
        public float Similarity(PartShape other)
        {
            if (ReferenceEquals(this, other)) return 1;
            // A grelha ajusta-se à maior das duas, para as peças pequenas também serem bem comparadas.
            int key = Mathf.CeilToInt(Mathf.Max(LongestSide, other.LongestSide) * 0.51f * 2000);
            byte[] a = Occupancy(key), b = other.Occupancy(key);
            float best = 0;
            foreach (var r in Rotations)
            {
                int inter = 0, union = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    // Um ponto em cima da superfície tanto podia ser dentro como fora: não conta.
                    int both = a[i] | b[r[i]];
                    if (both == 0 || (both & Solid.Bsp.Surface) != 0) continue;
                    union++;
                    if (a[i] == b[r[i]]) inter++;
                }
                if (union > 0) best = Mathf.Max(best, inter / (float)union);
            }
            return best;
        }

        /// <summary>Fração da superfície com esta etiqueta.</summary>
        public float TagShare(int tag)
        {
            double all = 0, t = 0;
            foreach (var p in polys)
            {
                double a = p.Area();
                all += a;
                if (p.tag == tag) t += a;
            }
            return all > 0 ? (float)(t / all) : 0;
        }

        static int[][] rotations;
        static int[][] Rotations
        {
            get
            {
                if (rotations != null) return rotations;
                var list = new List<int[]>();
                int[][] perms = { new[] { 0, 1, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 0, 2, 1 }, new[] { 2, 1, 0 }, new[] { 1, 0, 2 } };
                for (int pi = 0; pi < 6; pi++)
                    for (int s = 0; s < 8; s++)
                    {
                        // Só rotações próprias: uma peça espelhada não é a mesma peça.
                        int det = (pi < 3 ? 1 : -1) * ((s & 1) != 0 ? -1 : 1) * ((s & 2) != 0 ? -1 : 1) * ((s & 4) != 0 ? -1 : 1);
                        if (det < 0) continue;
                        var map = new int[N * N * N];
                        var c = new int[3];
                        for (c[0] = 0; c[0] < N; c[0]++)
                            for (c[1] = 0; c[1] < N; c[1]++)
                                for (c[2] = 0; c[2] < N; c[2]++)
                                {
                                    int x = c[perms[pi][0]], y = c[perms[pi][1]], z = c[perms[pi][2]];
                                    if ((s & 1) != 0) x = N - 1 - x;
                                    if ((s & 2) != 0) y = N - 1 - y;
                                    if ((s & 4) != 0) z = N - 1 - z;
                                    map[(c[0] * N + c[1]) * N + c[2]] = (x * N + y) * N + z;
                                }
                        list.Add(map);
                    }
                return rotations = list.ToArray();
            }
        }
    }
}
