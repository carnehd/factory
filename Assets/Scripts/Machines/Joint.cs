using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>O que acontece ao encostar duas peças. As posições são relativas ao centro da peça 1.</summary>
    public sealed class JointResult
    {
        /// <summary>As duas peças já juntas, mesmo quando não serve, para se poder mostrar.</summary>
        public PartShape main;
        public Vector3 mainCenter;
        /// <summary>A peça 2 já rodada, e onde fica o seu centro.</summary>
        public PartShape second;
        public Vector3 at;
        /// <summary>Quanto a peça 2 entrou pela peça 1 dentro até parar.</summary>
        public float depth;
        /// <summary>Parou por bater na peça 1, e não por chegar ao fim do movimento.</summary>
        public bool blocked;
        /// <summary>Porque não junta, ou null se junta.</summary>
        public string problem;
        public bool Ok => problem == null;
        /// <summary>Área de contacto, em cm².</summary>
        public float contact;
        /// <summary>Pedaços de superfície onde as peças se tocam.</summary>
        public readonly List<Vector3[]> patches = new List<Vector3[]>();
        /// <summary>Volta à junta, por onde passam a solda, os pregos e a cola.</summary>
        public readonly Vector3[] seam = new Vector3[Joint.SeamPoints];
        public Vector3 middle;
        /// <summary>Por onde passa o fio de cola, antes de a peça 2 lá chegar.</summary>
        public readonly Vector3[] bead = new Vector3[Joint.SeamPoints];
        /// <summary>Num furo, a pistola desce a esta fundura (sunk). Se inclinada não cabe, vai a direito (upright) e fica a esta altura da cola (lift). Em metros a sério.</summary>
        public bool upright;
        public float sunk, lift;
        public Grip grip;
        /// <summary>Onde entram os rebites, se for com eles que se fixa.</summary>
        public Rivets rivets;
        Mesh marks;
        Material[] marksMats;

        /// <summary>O que fica à vista na peça: cordão de solda, cabeças dos pregos ou fio de cola.</summary>
        public Mesh Marks(ToolStep s, out Material[] mats)
        {
            if (!marks) marks = Joint.MarksMesh(this, s, out marksMats);
            mats = marksMats;
            return marks;
        }

        public Vector3 Seam(float u) => Round(seam, u);

        internal static Vector3 Round(Vector3[] ring, float u)
        {
            float x = Mathf.Repeat(u, 1) * ring.Length;
            int i = (int)x % ring.Length;
            return Vector3.Lerp(ring[i], ring[(i + 1) % ring.Length], x - (int)x);
        }
    }

    /// <summary>Como a garra segura a peça 2. Medidas a partir do centro dela, em unidades.</summary>
    public struct Grip
    {
        public const float Finger = 0.52f, Thick = 0.06f, Wide = 0.1f, Pad = 0.2f, PalmHigh = 0.1f, Open = 0.08f;
        /// <summary>Altura da palma e da ponta dos dedos.</summary>
        public float palm, tip;
        /// <summary>Quanto os dedos têm de subir para a peça poder entrar até ao fundo.</summary>
        public float slide;
        /// <summary>Distância de cada dedo ao centro.</summary>
        public float left, right;
        /// <summary>Na pinça macia, que tem quatro dedos: os da frente e os de trás.</summary>
        public float near, ahead;
        /// <summary>Agarra pela frente e por trás, em vez de pelos lados.</summary>
        public bool front;
        /// <summary>De lado, agarra a meio da parte que fica de fora: distância ao centro da peça.</summary>
        public Vector3 from;
    }

    /// <summary>
    /// Junta duas peças quaisquer. A máquina só sabe o movimento: leva a peça 2 ao sítio e avança até ela parar.
    /// Ficam juntas se encaixarem mesmo e se a forma de fixar servir para os materiais que se tocam.
    /// </summary>
    public static class Joint
    {
        public const int SeamPoints = 32;
        /// <summary>Folga até à qual duas superfícies ainda contam como encostadas.</summary>
        const float Gap = 0.02f;
        /// <summary>Contacto mínimo, em unidades ao quadrado: 60 cm².</summary>
        const float MinContact = 0.006f;
        /// <summary>Um pino com a mesma medida do furo entra, mesmo que as faces não sejam iguais.</summary>
        const double Slack = 0.006;
        /// <summary>A partir daqui conta como estar dentro de um furo.</summary>
        const float MinEntry = 0.03f;
        const float GripRoom = 0.2f;

        static readonly Dictionary<(PartShape, PartShape, string), JointResult> cache = new Dictionary<(PartShape, PartShape, string), JointResult>();

        public static JointResult MakeCached(PartShape a, PartShape b, ToolStep s)
        {
            var key = (a, b, s.Key());
            if (!cache.TryGetValue(key, out var r)) cache[key] = r = Make(a, b, s);
            return r;
        }

        /// <summary>Direção em que a peça 1 olha para a peça 2.</summary>
        public static Vector3 Normal(JointFace f) => f switch
        {
            JointFace.Frente => Vector3.back, JointFace.Trás => Vector3.forward, _ => Vector3.up
        };

        /// <summary>Eixos ao longo dos quais a peça 2 pode deslizar.</summary>
        public static void Slides(JointFace f, out int a, out int b)
        {
            a = 0;
            b = f == JointFace.Topo ? 2 : 1;
        }

        static float Along(Vector3 size, Vector3 n) => Mathf.Abs(size.x * n.x) + Mathf.Abs(size.y * n.y) + Mathf.Abs(size.z * n.z);

        /// <summary>Sítio onde a peça 2 chega à face da peça 1, antes de avançar.</summary>
        static Vector3 Place(PartShape a, PartShape turned, ToolStep s)
        {
            Vector3 n = Normal(s.face);
            Slides(s.face, out int i, out int j);
            Vector3 p = n * (Along(a.size, n) * 0.5f + Along(turned.size, n) * 0.5f);
            p[i] += s.shiftA;
            p[j] += s.shiftB;
            // À frente e atrás, a altura conta a partir da mesa.
            if (j == 1) p.y += (turned.size.y - a.size.y) * 0.5f;
            return p;
        }

        /// <param name="turned">A peça 2 já vem rodada: assim a conta pode fazer-se noutra linha de trabalho.</param>
        public static JointResult Make(PartShape a, PartShape b, ToolStep s, bool turned = false)
        {
            var r = new JointResult { second = turned ? b : Processor.Turned(b, s.turn) };
            Vector3 n = Normal(s.face), from = Place(a, r.second, s);
            // Pára na mesa ou, de lado, quando a ponta chega ao outro lado da peça 1.
            float far = Along(a.size, n);
            // De lado, a garra vai agarrada à ponta de fora e precisa de lá caber.
            if (s.face != JointFace.Topo) far = Mathf.Min(far, Mathf.Max(0, Along(r.second.size, n) - GripRoom));
            r.depth = Travel(a, r.second, from, n, s.depth > 0 ? Mathf.Min(s.depth, far) : far, out r.blocked);
            r.at = from - n * r.depth;
            var offset = new V3d(r.at);
            var parts = new List<SolidPart>(a.bodies);
            foreach (var p in r.second.bodies) parts.Add(p.Moved(offset));
            r.main = new PartShape(parts, out r.mainCenter);

            var touch = Contact(a, r, n);
            r.contact = touch.all * 10000;
            if (s.fixing == Fixing.Cola) GlueBed.Lay(r, a, s, n); else FindSeam(r, n, r.patches, false);
            // A garra escolhe por onde agarra: pelos lados, ou pela frente e por trás se aí não couber.
            r.grip = HoldBy(r, s, false);
            bool hits = GripHits(a, r);
            if (hits)
            {
                var other = HoldBy(r, s, true);
                var sides = r.grip;
                r.grip = other;
                hits = GripHits(a, r);
                if (hits) r.grip = sides;
            }
            string cannot = null;
            if (s.claw != Claw.Dedos)
            {
                cannot = Claws.Refuses(r.second, s.claw, out bool front);
                r.grip = Claws.Hold(r.second, s.claw, front);
                hits = false;
                if (cannot == null && Claws.Hits(a, r, s.claw)) cannot = "a garra bate na peça 1, que fica mais alta. Experimenta trocar as entradas.";
            }
            r.problem = Problem(a, r, s, n, touch, hits) ?? cannot;
            if (r.problem == null && s.fixing == Fixing.Rebites)
            {
                r.rivets = Rivets.Find(a, r.second, r.at);
                r.problem = r.rivets.problem;
            }
            return r;
        }

        // ---------- Movimento ----------

        /// <summary>Uma face vista de frente para o movimento: x e y no plano, z ao longo dele.</summary>
        sealed class Flat
        {
            public V3d[] p;
            public double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
            /// <summary>Plano: altura = k - sx * x - sy * y.</summary>
            public double k, sx, sy;
            public double Height(V3d q) => k - sx * q.x - sy * q.y;
        }

        /// <summary>Faces viradas para o movimento (lado 1) ou a favor dele (lado -1). As que lhe são paralelas não travam nada.</summary>
        static List<Flat> Facing(PartShape s, V3d at, V3d n, int side)
        {
            Solid.Basis(n, out var u, out var w);
            var l = new List<Flat>();
            foreach (var f in s.polys)
            {
                double nz = V3d.Dot(f.plane.n, n);
                if (nz * side < 0.02) continue;
                var r = new Flat { p = new V3d[f.v.Length], sx = V3d.Dot(f.plane.n, u) / nz, sy = V3d.Dot(f.plane.n, w) / nz };
                double area = 0;
                for (int i = 0; i < f.v.Length; i++)
                {
                    V3d q = f.v[i] + at;
                    r.p[i] = q = new V3d(V3d.Dot(q, u), V3d.Dot(q, w), V3d.Dot(q, n));
                    r.x0 = System.Math.Min(r.x0, q.x); r.x1 = System.Math.Max(r.x1, q.x);
                    r.y0 = System.Math.Min(r.y0, q.y); r.y1 = System.Math.Max(r.y1, q.y);
                    r.z0 = System.Math.Min(r.z0, q.z); r.z1 = System.Math.Max(r.z1, q.z);
                }
                for (int i = 0; i < r.p.Length; i++) { V3d a = r.p[i], b = r.p[(i + 1) % r.p.Length]; area += a.x * b.y - b.x * a.y; }
                if (area < 0) System.Array.Reverse(r.p);
                r.k = r.p[0].z + r.sx * r.p[0].x + r.sy * r.p[0].y;
                l.Add(r);
            }
            return l;
        }

        /// <summary>
        /// Quanto a peça 2 avança até bater na peça 1. Compara, em cada sítio, a face de uma com a que tem à frente na outra,
        /// por isso serve para qualquer forma: pinos, furos, rasgos, cones ou peças já montadas.
        /// </summary>
        static float Travel(PartShape a, PartShape b, Vector3 from, Vector3 n, float limit, out bool blocked)
        {
            var dir = new V3d(n);
            List<Flat> wall = Facing(a, default, dir, 1), nose = Facing(b, new V3d(from), dir, -1);
            double stop = limit;
            blocked = false;
            foreach (var f in nose)
                foreach (var g in wall)
                {
                    if (f.z0 - g.z1 >= stop) continue;
                    if (System.Math.Min(f.x1, g.x1) - System.Math.Max(f.x0, g.x0) < Slack || System.Math.Min(f.y1, g.y1) - System.Math.Max(f.y0, g.y0) < Slack) continue;
                    var both = Overlay(f.p, g.p);
                    if (both.Count < 3 || Width(both) < Slack) continue;
                    foreach (var q in both)
                    {
                        double gap = f.Height(q) - g.Height(q);
                        if (gap >= stop) continue;
                        stop = System.Math.Max(0, gap);
                        blocked = true;
                    }
                }
            return (float)stop;
        }

        /// <summary>Zona comum de dois polígonos convexos, no plano.</summary>
        static List<V3d> Overlay(V3d[] a, V3d[] b)
        {
            var p = new List<V3d>(a);
            for (int i = 0; i < b.Length && p.Count > 2; i++)
            {
                V3d e = b[i], d = b[(i + 1) % b.Length] - e;
                var kept = new List<V3d>(p.Count + 1);
                for (int k = 0; k < p.Count; k++)
                {
                    V3d u = p[k], w = p[(k + 1) % p.Count];
                    double du = d.x * (u.y - e.y) - d.y * (u.x - e.x), dw = d.x * (w.y - e.y) - d.y * (w.x - e.x);
                    if (du >= 0) kept.Add(u);
                    if (du * dw < 0) kept.Add(u + (w - u) * (du / (du - dw)));
                }
                p = kept;
            }
            return p;
        }

        /// <summary>Largura de um polígono convexo no sítio mais estreito.</summary>
        static double Width(List<V3d> p)
        {
            double best = double.MaxValue;
            for (int i = 0; i < p.Count; i++)
            {
                V3d e = p[i], d = p[(i + 1) % p.Count] - e;
                double len = System.Math.Sqrt(d.x * d.x + d.y * d.y), far = 0;
                if (len < 1e-7) continue;
                foreach (var q in p) far = System.Math.Max(far, System.Math.Abs(d.x * (q.y - e.y) - d.y * (q.x - e.x)) / len);
                best = System.Math.Min(best, far);
            }
            return best < double.MaxValue ? best : 0;
        }

        /// <summary>Uma das peças está dentro de um furo da outra, fechado a toda a volta, mesmo que fique com folga?</summary>
        static bool Enclosed(PartShape a, JointResult r, Vector3 n)
        {
            if (r.depth < MinEntry) return false;
            // A meio da parte que entrou.
            float level = Vector3.Dot(r.at, n) + (Mathf.Min(r.depth, Along(r.second.size, n)) - Along(r.second.size, n)) * 0.5f;
            return Inside(r.second, r.at, a, Vector3.zero, n, level) || Inside(a, Vector3.zero, r.second, r.at, n, level);
        }

        static bool Inside(PartShape pin, Vector3 pinAt, PartShape ring, Vector3 ringAt, Vector3 n, float level)
        {
            const int N = 24, Rays = 16;
            Solid.Basis(new V3d(n), out var bu, out var bw);
            Vector3 u = bu.ToVector3(), w = bw.ToVector3(), middle = pinAt + n * (level - Vector3.Dot(pinAt, n)), c = default;
            float hu = Along(pin.size, u) * 0.5f, hw = Along(pin.size, w) * 0.5f;
            int count = 0;
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    Vector3 p = middle + u * (hu * (2 * (i + 0.5f) / N - 1)) + w * (hw * (2 * (j + 0.5f) / N - 1));
                    if (pin.Locate(new V3d(p - pinAt)) != Solid.Bsp.Inside) continue;
                    c += p;
                    count++;
                }
            if (count == 0) return false;
            c /= count;
            float reach = Along(ring.size, u) + Along(ring.size, w);
            for (int i = 0; i < Rays; i++)
            {
                float ang = 2 * Mathf.PI * (i + 0.37f) / Rays;
                Vector3 dir = u * Mathf.Cos(ang) + w * Mathf.Sin(ang);
                bool hit = false;
                for (float t = 0.01f; t < reach && !hit; t += 0.01f) hit = ring.Locate(new V3d(c + dir * t - ringAt)) == Solid.Bsp.Inside;
                if (!hit) return false;
            }
            return true;
        }

        // ---------- Regras ----------

        static string Problem(PartShape a, JointResult r, ToolStep s, Vector3 n, in Touch t, bool gripHits)
        {
            if (a.Has(Substance.Areia) || r.second.Has(Substance.Areia)) return "a areia não se junta a nada. Passa-a primeiro pelo forno.";
            // Presa de todos os lados: justa, com as paredes a empurrar umas contra as outras, ou com folga mas fechada à volta.
            bool held = t.side >= MinContact && t.push.magnitude <= t.side * 0.5f || Enclosed(a, r, n);
            if (t.all < 0.0005f && !(held && s.fixing == Fixing.Encaixe))
                return held ? "a peça 2 entra no furo sem tocar nas paredes. Usa Encaixe, ou faz o furo mais justo."
                    : r.blocked ? "as peças só se tocam numa ponta, não há onde fixar."
                    : "as peças não se tocam. A peça 2 passa ao lado da peça 1.";
            switch (s.fixing)
            {
                case Fixing.Encaixe:
                    if (!held) return r.depth < MinEntry ? "a peça 2 não entrou. Ou não há furo, ou é mais estreito do que ela."
                        : "a peça 2 entra, mas não fica presa de todos os lados.";
                    break;
                case Fixing.Solda:
                    if (t.iron < MinContact && t.all >= MinContact) return "a solda só junta metais iguais: ferro com ferro, alumínio com alumínio ou cobre com cobre.";
                    break;
                case Fixing.Rebites:
                    if (s.face != JointFace.Topo) return "a rebitadora só trabalha com a peça 2 por cima da peça 1.";
                    if (t.soft < MinContact && t.all >= MinContact) return "os rebites só juntam chapas de alumínio ou de cobre.";
                    break;
                case Fixing.Parafusos:
                    if (t.firm < MinContact && t.all >= MinContact) return "os parafusos não entram no vidro. Usa cola ou encaixe.";
                    break;
                case Fixing.Pregos:
                    if (t.wood < MinContact && t.all >= MinContact) return "os pregos só juntam madeira com madeira.";
                    break;
                default:
                    if (t.glue < MinContact && t.all >= MinContact) return "a cola não segura ferro. Usa solda ou encaixe.";
                    break;
            }
            if (s.fixing != Fixing.Encaixe && t.all < MinContact) return $"as peças só se tocam em {t.all * 10000:0} cm². São precisos {MinContact * 10000:0}.";
            Vector3 size = r.main.size;
            if (Mathf.Max(size.x, size.z) > MaxLength) return $"a peça junta ficava com {Mathf.Max(size.x, size.z) * 100:0} cm de comprido. O tapete leva até {MaxLength * 100:0}.";
            if (gripHits) return "a garra não cabe entre as duas peças. Experimenta trocar as entradas.";
            return null;
        }

        /// <summary>Para lá disto a peça batia nas das células vizinhas.</summary>
        public const float MaxLength = 1.5f;

        // ---------- Garra ----------

        static Grip HoldBy(JointResult r, ToolStep step, bool front)
        {
            var s = r.second;
            float h = s.size.y, gap = Mathf.Max(0.02f, Grip.Finger - h * 0.94f);
            var g = new Grip { palm = h * 0.5f + gap, front = front, from = step.face == JointFace.Topo ? Vector3.zero : Normal(step.face) * (r.depth * 0.5f) };
            g.tip = g.palm - Grip.Finger;
            if (step.face == JointFace.Topo) g.slide = Mathf.Max(0, r.depth + 0.02f - h * 0.5f - g.tip);
            int axis = front ? 2 : 0;
            g.left = Reach(s, axis, -1, g.tip, g.tip + Grip.Pad);
            g.right = Reach(s, axis, 1, g.tip, g.tip + Grip.Pad);
            return g;
        }

        /// <summary>Até onde vai a peça para um lado, só entre estas duas alturas.</summary>
        internal static float Reach(PartShape s, int axis, int side, float y0, float y1)
        {
            float best = -1;
            foreach (var p in s.polys)
                for (int i = 0; i < p.v.Length; i++)
                {
                    Vector3 a = p.v[i].ToVector3(), b = p.v[(i + 1) % p.v.Length].ToVector3();
                    if (Mathf.Max(a.y, b.y) < y0 || Mathf.Min(a.y, b.y) > y1) continue;
                    float dy = b.y - a.y;
                    float t0 = Mathf.Abs(dy) < 1e-6f ? 0 : Mathf.Clamp01((y0 - a.y) / dy), t1 = Mathf.Abs(dy) < 1e-6f ? 1 : Mathf.Clamp01((y1 - a.y) / dy);
                    best = Mathf.Max(best, side * Mathf.Lerp(a[axis], b[axis], t0), side * Mathf.Lerp(a[axis], b[axis], t1));
                }
            return best >= 0 ? best : s.size[axis] * 0.5f;
        }

        /// <summary>A garra, aberta ou fechada, atravessa a peça 1 no sítio onde larga a outra?</summary>
        static bool GripHits(PartShape a, JointResult r)
        {
            var g = r.grip;
            const float m = 0.015f;
            float low = g.tip + g.slide + m;
            bool Hit(float x0, float x1, float y0, float y1, float half)
            {
                for (int i = 0; i <= 4; i++)
                    for (int j = 0; j <= 10; j++)
                        for (int k = -1; k <= 1; k++)
                        {
                            float x = Mathf.Lerp(x0, x1, i / 4f), z = k * (half - m);
                            var p = new Vector3(g.front ? z : x, Mathf.Lerp(y0, y1, j / 10f), g.front ? x : z) + r.at + g.from;
                            if (a.Locate(new V3d(p)) == Solid.Bsp.Inside) return true;
                        }
                return false;
            }
            float t = Grip.Thick + Grip.Open, top = Mathf.Max(g.palm, low) + Grip.PalmHigh;
            return Hit(g.right + m, g.right + t, low, top, Grip.Wide * 0.5f) || Hit(-g.left - t, -g.left - m, low, top, Grip.Wide * 0.5f)
                || Hit(-g.left, g.right, g.palm + m, g.palm + Grip.PalmHigh, Grip.Wide * 0.5f);
        }

        /// <summary>Onde um aperto da mesa toca na peça, vindo de um dos lados em X.</summary>
        public static float ClampAt(PartShape s, float y, float z, int side)
        {
            for (float x = s.size.x * 0.5f; x > -s.size.x * 0.5f; x -= 0.01f)
                if (s.Locate(new V3d(side * x, y, z)) != Solid.Bsp.Outside) return side * x;
            return side * s.size.x * 0.5f;
        }

        // ---------- Percurso da junta ----------

        public static readonly float[] Nails = { 0.12f, 0.45f, 0.8f };

        /// <summary>
        /// Ponto do percurso, de 0 a 1. Por cima dá a volta toda; de lado só vai até onde o braço chega,
        /// porque a parte de baixo está encostada à mesa.
        /// </summary>
        public static Vector3 Along(JointResult r, ToolStep s, float k, out Vector3 outward)
        {
            Vector3 p = r.Seam(Turn(s, k)), n = Normal(s.face), flat = Vector3.ProjectOnPlane(p - r.middle, n);
            outward = ((flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.up) + Vector3.up * 0.9f).normalized;
            return p;
        }

        internal static float Turn(ToolStep s, float k) => s.face == JointFace.Topo ? k : Mathf.Lerp(-0.03f, 0.53f, k);

        /// <summary>Malha das marcas, centrada como a peça já junta.</summary>
        public static Mesh MarksMesh(JointResult r, ToolStep s, out Material[] mats)
        {
            var k = new Kit();
            if (s.fixing == Fixing.Rebites)
            {
                for (int i = 0; r.rivets != null && i < r.rivets.at.Count; i++)
                {
                    Vector3 p = r.rivets.at[i] - r.mainCenter, q = p + Vector3.down * r.rivets.thick[i];
                    k.Rod(p, p + Vector3.up * 0.0065f, 0.026f, 12, Pal.SteelLight);
                    k.Rod(q, q + Vector3.down * 0.005f, 0.026f, 12, Pal.SteelLight);
                }
            }
            else if (s.fixing == Fixing.Parafusos)
                foreach (float u in Nails)
                {
                    Vector3 p = Along(r, s, u, out var d) - r.mainCenter;
                    k.Rod(p, p + d * 0.005f, 0.02f, 10, Pal.SteelDark);
                }
            else if (s.fixing == Fixing.Pregos)
                foreach (float u in Nails)
                {
                    Vector3 p = Along(r, s, u, out var d) - r.mainCenter;
                    k.Rod(p, p + d * 0.02f, 0.028f, 8, Pal.SteelLight);
                }
            else if (s.fixing != Fixing.Encaixe)
            {
                bool weld = s.fixing == Fixing.Solda;
                Vector3 last = Along(r, s, 0, out _) - r.mainCenter;
                for (int i = 1; i <= SeamPoints; i++)
                {
                    Vector3 p = Along(r, s, i / (float)SeamPoints, out _) - r.mainCenter;
                    if ((p - last).sqrMagnitude > 1e-6f) k.Rod(last, p, weld ? (i % 2 == 0 ? 0.024f : 0.02f) : 0.009f, 6, weld ? Pal.SteelDark : Pal.Cream);
                    last = p;
                }
            }
            return k.ToMesh("Marcas da junta", out mats);
        }

        /// <summary>Volume que as duas peças ocupariam ao mesmo tempo, por amostragem. Deve ser sempre quase zero.</summary>
        public static float Overlap(PartShape a, PartShape b, Vector3 at)
        {
            const int N = 22;
            Vector3 lo = Vector3.Max(-a.size * 0.5f, at - b.size * 0.5f), hi = Vector3.Min(a.size * 0.5f, at + b.size * 0.5f), d = hi - lo;
            if (d.x < 1e-4f || d.y < 1e-4f || d.z < 1e-4f) return 0;
            int hits = 0;
            for (int x = 0; x < N; x++)
                for (int y = 0; y < N; y++)
                    for (int z = 0; z < N; z++)
                    {
                        var p = lo + Vector3.Scale(d, new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) / N);
                        if (a.Locate(new V3d(p)) == Solid.Bsp.Inside && b.Locate(new V3d(p - at)) == Solid.Bsp.Inside) hits++;
                    }
            return d.x * d.y * d.z * hits / (N * N * N);
        }

        // ---------- Contacto ----------

        struct Touch
        {
            public float all, iron, wood, glue, side, soft, firm;
            /// <summary>Soma das paredes laterais. Perto de zero quando se opõem, como num furo.</summary>
            public Vector3 push;
        }

        static Touch Contact(PartShape a, JointResult r, Vector3 n)
        {
            var t = new Touch();
            var offset = new V3d(r.at);
            foreach (var pa in a.bodies)
                foreach (var pb in r.second.bodies)
                {
                    float sum = 0;
                    foreach (var fa in pa.polys)
                        foreach (var fb in pb.polys)
                        {
                            // Faces viradas uma para a outra. Num furo redondo nem todas ficam exatamente de frente.
                            if (V3d.Dot(fa.plane.n, fb.plane.n) > -0.93) continue;
                            V3d c = default;
                            foreach (var v in fb.v) c += v;
                            if (System.Math.Abs(fa.plane.Distance(c * (1.0 / fb.v.Length) + offset)) > Gap) continue;
                            var patch = Clip(fa, fb, offset, out float area);
                            if (area < 1e-6f) continue;
                            r.patches.Add(patch);
                            sum += area;
                            Vector3 w = fa.plane.n.ToVector3();
                            if (Mathf.Abs(Vector3.Dot(w, n)) < 0.4f) { t.side += area; t.push += w * area; }
                        }
                    t.all += sum;
                    if (pa.substance == pb.substance && Metal(pa.substance)) t.iron += sum;
                    if (pa.substance == Substance.Madeira && pb.substance == Substance.Madeira) t.wood += sum;
                    if (!Metal(pa.substance) && !Metal(pb.substance)) t.glue += sum;
                    if (Soft(pa.substance) && Soft(pb.substance)) t.soft += sum;
                    if (pa.substance != Substance.Vidro && pb.substance != Substance.Vidro) t.firm += sum;
                }
            return t;
        }

        /// <summary>Os metais macios, que um rebite aperta.</summary>
        static bool Soft(Substance s) => s is Substance.Alumínio or Substance.Cobre;
        static bool Metal(Substance s) => s is Substance.Ferro or Substance.Alumínio or Substance.Cobre;

        /// <summary>Parte da face <paramref name="b"/> que assenta na face <paramref name="a"/>.</summary>
        static Vector3[] Clip(Poly a, Poly b, V3d offset, out float area)
        {
            var p = new List<V3d>(b.v.Length);
            foreach (var v in b.v) { var q = v + offset; p.Add(q - a.plane.n * a.plane.Distance(q)); }
            for (int i = 0; i < a.v.Length && p.Count > 2; i++)
            {
                V3d e = a.v[i], edge = a.v[(i + 1) % a.v.Length] - e, inward = V3d.Cross(a.plane.n, edge);
                var kept = new List<V3d>(p.Count + 1);
                for (int k = 0; k < p.Count; k++)
                {
                    V3d u = p[k], w = p[(k + 1) % p.Count];
                    double du = V3d.Dot(u - e, inward), dw = V3d.Dot(w - e, inward);
                    if (du >= 0) kept.Add(u);
                    if (du * dw < 0) kept.Add(u + (w - u) * (du / (du - dw)));
                }
                p = kept;
            }
            V3d s = default;
            for (int i = 1; i < p.Count - 1; i++) s += V3d.Cross(p[i] - p[0], p[i + 1] - p[0]);
            area = p.Count < 3 ? 0 : (float)(s.Length * 0.5);
            return p.ConvertAll(v => v.ToVector3()).ToArray();
        }

        /// <summary>Contorno da zona de contacto, visto na direção da junta. Com <paramref name="high"/>, numa parede fica o ponto mais alto.</summary>
        internal static void FindSeam(JointResult r, Vector3 n, List<Vector3[]> patches, bool high)
        {
            Vector3 c = default;
            int count = 0;
            foreach (var p in patches) foreach (var v in p) { c += v; count++; }
            r.middle = c = count > 0 ? c / count : r.at;
            Solid.Basis(new V3d(n), out var bu, out var bw);
            Vector3 u = bu.ToVector3(), w = bw.ToVector3();
            for (int i = 0; i < SeamPoints; i++)
            {
                float ang = 2 * Mathf.PI * i / SeamPoints;
                Vector3 dir = u * Mathf.Cos(ang) + w * Mathf.Sin(ang), side = Vector3.Cross(n, dir);
                Vector3 best = c;
                float far = -1;
                foreach (var p in patches)
                    for (int k = 0; k < p.Length; k++)
                    {
                        // Onde o raio que sai do meio cruza cada aresta.
                        Vector3 a = p[k] - c, b = p[(k + 1) % p.Length] - c;
                        float sa = Vector3.Dot(a, side), sb = Vector3.Dot(b, side);
                        if (sa * sb > 0) continue;
                        Vector3 q = Mathf.Abs(sa - sb) < 1e-6f ? a : Vector3.Lerp(a, b, sa / (sa - sb));
                        float d = Vector3.Dot(q, dir);
                        if (high ? d > far + 1e-3f || d > far - 1e-3f && Vector3.Dot(c + q - best, n) > 0 : d > far) { far = d; best = c + q; }
                    }
                r.seam[i] = best;
            }
        }
    }
}
