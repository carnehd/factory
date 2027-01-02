using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// A rebarbadora: no ferro e no alumínio, cada corte ou furo deixa uma rebarba na beira. A lima percorre essas beiras, e as faces
    /// cortadas ficam limpas. Não muda a forma nem as medidas. Um corte feito depois volta a deixar rebarba.
    /// </summary>
    public static class Deburring
    {
        static bool Works(Substance m) => m is Substance.Ferro or Substance.Alumínio or Substance.Cobre;
        static bool Rough(SolidPart b, Poly p) => Works(b.substance) && p.tag == FaceTag.Cut;

        public static StepResult Apply(PartShape shape, ToolStep s)
        {
            if (Of(shape) != 1) return new StepResult { main = shape, missed = true };
            return new StepResult { main = new PartShape(Clean(shape, null, 0), out var c) { like = shape }, mainCenter = c };
        }

        static List<SolidPart> Clean(PartShape shape, Dictionary<Poly, int> when, int stage) =>
            shape.bodies.ConvertAll(b => new SolidPart(b.polys.ConvertAll(p => Rough(b, p) && (when == null || when.TryGetValue(p, out int at) && at <= stage) ? new Poly(p.v, p.plane, FaceTag.Clean, p.smooth) : p), b.substance, b.trunk));

        /// <summary>0 não tem cortes em metal, 1 tem rebarba, 2 já foi rebarbada.</summary>
        public static int Of(PartShape s)
        {
            int at = 0;
            foreach (var b in s.bodies) foreach (var p in b.polys) if (Rough(b, p)) return 1; else if (p.tag == FaceTag.Clean) at = 2;
            return at;
        }

        public static string Why(PartShape p) => !p.bodies.Exists(b => Works(b.substance)) ? $"só se rebarba ferro e alumínio, e a peça é de {p.substance.ToString().ToLower()}"
            : Of(p) == 2 ? "a peça já está sem rebarba" : "a peça não tem nenhum corte: põe a rebarbadora depois de cortar ou furar";

        /// <summary>O caminho da lima por uma peça, e a peça a ficar limpa atrás dela.</summary>
        public sealed class Path
        {
            struct Edge { public Vector3 a, b, way; public Poly of; }
            readonly List<Sanding.Key> keys = new List<Sanding.Key>();
            readonly Dictionary<Poly, int> when = new Dictionary<Poly, int>();
            readonly Dictionary<int, PartShape> shown = new Dictionary<int, PartShape>();
            readonly PartShape shape;
            const int Stages = 10, MostEdges = 120;
            public int Edges { get; }

            static readonly Dictionary<PartShape, Path> all = new Dictionary<PartShape, Path>();
            static readonly Queue<PartShape> order = new Queue<PartShape>();
            public static Path For(PartShape shape)
            {
                if (all.TryGetValue(shape, out var p)) return p;
                // As malhas a meio do caminho são poucas e pequenas: deixa-se largar as das peças mais antigas.
                if (order.Count >= 48) all.Remove(order.Dequeue());
                order.Enqueue(shape);
                return all[shape] = new Path(shape);
            }

            Path(PartShape shape)
            {
                this.shape = shape;
                var left = Find(shape);
                // Muitos furos: passa por uma beira em cada tantas, para a lima não correr de mais.
                if (left.Count > MostEdges) { int skip = Mathf.CeilToInt(left.Count / (float)MostEdges); left = left.FindAll(e => left.IndexOf(e) % skip == 0); }
                Edges = left.Count;
                float t = 0, top = shape.size.y * 0.5f;
                int stage = 0, done = 0;
                void Add(float dt, Vector3 at, Vector3 n, bool on) => keys.Add(new Sanding.Key { t = t += dt, at = at, normal = n, on = on, stage = stage });
                const float away = 0.14f;
                Vector3 now = new Vector3(0, top + 0.25f, 0), way = Vector3.up;
                Add(0, now, way, false);
                bool down = false;
                while (left.Count > 0)
                {
                    // A beira mais perto de onde a lima está, por qualquer das pontas.
                    int best = 0;
                    bool turn = false;
                    float least = float.MaxValue;
                    for (int i = 0; i < left.Count; i++)
                        foreach (bool back in new[] { false, true })
                        {
                            float d = ((back ? left[i].b : left[i].a) - now).magnitude + (Vector3.Angle(left[i].way, way) > 60 ? 0.05f : 0);
                            if (d < least - 1e-5f) (least, best, turn) = (d, i, back);
                        }
                    var e = left[best];
                    left.RemoveAt(best);
                    if (turn) (e.a, e.b) = (e.b, e.a);
                    bool next = down && (e.a - now).magnitude < 0.02f && Vector3.Angle(e.way, way) < 50;
                    if (!next)
                    {
                        if (down) Add(0.06f, now + way * away, way, false);
                        var over = e.a + e.way * away;
                        Add(0.1f + (over - now).magnitude * 0.35f, over, e.way, false);
                        Add(0.07f, e.a, e.way, true);
                    }
                    stage = Mathf.Max(stage, Mathf.CeilToInt(++done * Stages / (float)Edges));
                    when[e.of] = stage;
                    Add(0.02f + (e.b - e.a).magnitude, e.b, e.way, true);
                    (now, way, down) = (e.b, e.way, true);
                }
                if (down) Add(0.08f, now + way * away, way, false);
                Add(0.2f, new Vector3(0, top + 0.25f, 0), Vector3.up, false);
                // As faces sem beiras à vista, como as de baixo, ficam limpas no fim.
                foreach (var b in shape.bodies) foreach (var p in b.polys) if (Rough(b, p) && !when.ContainsKey(p)) when[p] = Stages;
                for (int i = 0; i < keys.Count; i++) { var k = keys[i]; k.t /= t; keys[i] = k; }
            }

            /// <summary>As beiras dos cortes onde a lima chega: as de cima, e as verticais dos lados.</summary>
            static List<Edge> Find(PartShape shape)
            {
                var all = new List<Edge>();
                var seen = new HashSet<Vector3Int>();
                float low = -shape.size.y * 0.5f + 0.08f;
                foreach (var b in shape.bodies)
                    foreach (var p in b.polys)
                    {
                        if (!Rough(b, p)) continue;
                        for (int i = 0; i < p.v.Length; i++)
                        {
                            V3d from = p.v[i], to = p.v[(i + 1) % p.v.Length], mid = (from + to) * 0.5;
                            if ((to - from).ToVector3().magnitude < 0.004f || !Across(b, p, from, to, mid, out var other)) continue;
                            if (!seen.Add(Vector3Int.RoundToInt(mid.ToVector3() * 2000))) continue;
                            Vector3 way = (p.plane.n + other).ToVector3().normalized, flat = new Vector3(way.x, 0, way.z), a = from.ToVector3(), z = to.ToVector3(), along = (z - a).normalized;
                            if (way.y < -0.15f) continue;
                            bool upright = Mathf.Abs(along.y) > 0.7f;
                            if (upright)
                            {
                                // A lima deita-se e desce encostada; em baixo pára antes da mesa.
                                if (a.y < z.y) (a, z) = (z, a);
                                if (z.y < low) { if (a.y <= low + 0.02f) continue; z = Vector3.Lerp(a, z, (a.y - low) / (a.y - z.y)); }
                            }
                            else if (way.y < 0.15f) continue;
                            way = flat.sqrMagnitude < 0.01f ? Vector3.up : (Vector3.up + flat.normalized * (upright ? 0.9f : 0.5f)).normalized;
                            if (Blocked(shape, (a + z) * 0.5f, way)) continue;
                            all.Add(new Edge { a = a, b = z, way = way, of = p });
                        }
                    }
                return all;
            }

            /// <summary>A face do outro lado desta beira, se a beira for viva e virada para fora.</summary>
            static bool Across(SolidPart b, Poly p, V3d from, V3d to, V3d mid, out V3d normal)
            {
                normal = default;
                foreach (var q in b.polys)
                {
                    if (q == p || V3d.Dot(q.plane.n, p.plane.n) > 0.9) continue;
                    if (System.Math.Abs(q.plane.Distance(from)) > 1e-5 || System.Math.Abs(q.plane.Distance(to)) > 1e-5) continue;
                    bool inside = true;
                    V3d centre = default;
                    for (int i = 0; i < q.v.Length; i++)
                    {
                        inside &= V3d.Dot(V3d.Cross(q.v[(i + 1) % q.v.Length] - q.v[i], mid - q.v[i]), q.plane.n) > -1e-6;
                        centre += q.v[i] * (1.0 / q.v.Length);
                    }
                    if (!inside || p.plane.Distance(centre) > -1e-6) continue;
                    normal = q.plane.n;
                    return true;
                }
                return false;
            }

            /// <summary>Há material no caminho da lima, a contar da beira para fora?</summary>
            static bool Blocked(PartShape shape, Vector3 at, Vector3 way)
            {
                V3d o = new V3d(at + way * 0.02f), d = new V3d(way);
                foreach (var p in shape.polys)
                {
                    double speed = V3d.Dot(p.plane.n, d);
                    if (speed > -1e-6) continue;
                    double h = -p.plane.Distance(o) / speed;
                    if (h < 0) continue;
                    V3d q = o + d * h;
                    bool inside = true;
                    for (int i = 0; i < p.v.Length && inside; i++) inside = V3d.Dot(V3d.Cross(p.v[(i + 1) % p.v.Length] - p.v[i], q - p.v[i]), p.plane.n) > 0;
                    if (inside) return true;
                }
                return false;
            }

            public Sanding.Key At(float x)
            {
                int i = 1;
                while (i < keys.Count - 1 && keys[i].t < x) i++;
                Sanding.Key a = keys[i - 1], b = keys[i];
                float k = Mathf.Clamp01(Mathf.InverseLerp(a.t, b.t, x)), ease = a.on && b.on ? k : Mathf.SmoothStep(0, 1, k);
                return new Sanding.Key { t = x, at = Vector3.Lerp(a.at, b.at, ease), normal = Vector3.Slerp(a.normal, b.normal, ease).normalized, on = a.on && b.on, stage = a.stage };
            }

            /// <summary>A peça como está neste momento, ou null antes de a primeira beira estar pronta.</summary>
            public PartShape Now(float x)
            {
                int stage = At(x).stage;
                if (stage <= 0) return null;
                if (!shown.TryGetValue(stage, out var s)) shown[stage] = s = new PartShape(Clean(shape, when, stage), out _) { like = shape };
                return s;
            }
        }
    }
}
