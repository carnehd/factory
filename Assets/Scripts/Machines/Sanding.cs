using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// A lixa: alisa a madeira à vista sem lhe mexer na forma nem nas medidas. Uma face lixada é uma etiqueta própria, por isso o
    /// que se cortar ou furar depois volta a ficar por lixar.
    /// Polir é o mesmo no vidro e no metal: anda pelas faces da mesma maneira, com outra ponta e outra etiqueta.
    /// </summary>
    public static class Sanding
    {
        /// <summary>O que anda pela peça. O jogador só diz que a quer polida: a ponta escolhe-se pelo material e pela forma.</summary>
        public enum Rub { Lixa, Feltro, Almofada, Pano }

        /// <summary>No vidro, o feltro para faces direitas, e a almofada se alguma for curva. No metal, a roda de pano.</summary>
        public static Rub TipFor(PartShape shape, ToolStep s) => s.type == ToolType.Lixa ? Rub.Lixa : !shape.Has(Substance.Vidro) ? Rub.Pano
            : shape.bodies.Exists(b => b.substance == Substance.Vidro && b.polys.Exists(p => p.smooth && Picks(p, s.faces))) ? Rub.Almofada : Rub.Feltro;
        static bool Works(Rub r, Substance m) => r switch { Rub.Lixa => m == Substance.Madeira, Rub.Pano => m is Substance.Ferro or Substance.Alumínio or Substance.Cobre, _ => m == Substance.Vidro };
        static int TagOf(Rub r) => r == Rub.Lixa ? FaceTag.Sanded : FaceTag.Polished;
        /// <summary>Raio do que encosta, em unidades da peça, e as linhas que faz no máximo em cada face.</summary>
        static float PadOf(Rub r) => r switch { Rub.Lixa => Pad, Rub.Feltro => RealPolish.FeltR / PartItem.Scale, Rub.Almofada => 0.055f, _ => 0.06f };
        static int RowsOf(Rub r) => r is Rub.Lixa or Rub.Feltro ? 3 : 5;

        /// <summary>As faces que se escolhem: 0 = todas, 1 = topo, 2 = lados. É a mesma escolha da tinta.</summary>
        public static bool Picks(Poly p, int faces) => faces == 0 || (faces == 1 ? Top(p) : System.Math.Abs(p.plane.n.y) <= 0.7);
        static bool Top(Poly p) => p.plane.n.y > 0.7;
        /// <summary>Material à vista. Onde há tinta, não se lixa nem se pule.</summary>
        static bool Bare(Poly p) => p.tag is FaceTag.Raw or FaceTag.Cut or FaceTag.Bark or FaceTag.Clean;

        public static StepResult Apply(PartShape shape, ToolStep s)
        {
            bool any = false;
            var rub = TipFor(shape, s);
            int tag = TagOf(rub);
            var parts = shape.bodies.ConvertAll(b => !Works(rub, b.substance) ? b : new SolidPart(b.polys.ConvertAll(p =>
            {
                if (!Bare(p) || !Picks(p, s.faces)) return p;
                any = true;
                return new Poly(p.v, p.plane, tag, p.smooth);
            }), b.substance, b.trunk));
            return any ? new StepResult { main = new PartShape(parts, out var c) { like = shape }, mainCenter = c } : new StepResult { main = shape, missed = true };
        }

        /// <summary>Porque é que não há nada para lixar nesta peça.</summary>
        public static string Why(PartShape p, ToolStep s)
        {
            if (s.type == ToolType.Polir)
            {
                var rub = TipFor(p, s);
                if (!p.bodies.Exists(b => Works(rub, b.substance))) return $"só se pule vidro e metal, e a peça é de {p.substance.ToString().ToLower()}";
                return p.bodies.Exists(b => Works(rub, b.substance) && b.polys.Exists(q => Picks(q, s.faces) && q.tag == FaceTag.Polished)) ? "a peça já está polida" : "a peça está tapada com tinta";
            }
            if (!p.Has(Substance.Madeira)) return $"a lixa só trabalha madeira e a peça é de {p.substance.ToString().ToLower()}";
            bool done = false, painted = false;
            foreach (var b in p.bodies)
                if (b.substance == Substance.Madeira)
                    foreach (var q in b.polys) if (Picks(q, s.faces)) { done |= q.tag == FaceTag.Sanded; painted |= q.tag != FaceTag.Sanded; }
            return done && painted ? "o que não tem tinta já está lixado" : painted ? "a madeira está tapada com tinta" : "a peça já está lixada";
        }

        /// <summary>Quanto da madeira está lixada: 0 nada, 1 uma parte, 2 toda.</summary>
        public static int Of(PartShape s)
        {
            double wood = 0, smooth = 0;
            foreach (var b in s.bodies)
                if (b.substance == Substance.Madeira) foreach (var p in b.polys) { double a = p.Area(); wood += a; if (p.tag == FaceTag.Sanded) smooth += a; }
            return smooth < 1e-6 ? 0 : smooth > wood * 0.995 ? 2 : 1;
        }

        /// <summary>O mesmo para o vidro e o metal polidos.</summary>
        static int Shine(PartShape s)
        {
            double all = 0, done = 0;
            foreach (var b in s.bodies)
                if (Engraving.Works(b.substance)) foreach (var p in b.polys) { if (p.tag == FaceTag.Engraved) continue; double a = p.Area(); all += a; if (p.tag == FaceTag.Polished) done += a; }
            return done < 1e-6 ? 0 : done > all * 0.995 ? 2 : 1;
        }

        /// <summary>O acabamento da peça, com o ícone de cada coisa: lixada, polida, gravada.</summary>
        public static List<(string icon, string text)> Finish(PartShape s)
        {
            var all = new List<(string, string)>();
            if (Say(s) is string wood) all.Add(("sand", wood));
            int shine = Shine(s);
            if (shine > 0) all.Add(("polish", shine == 2 ? "Polida" : "Polida em parte"));
            if (Deburring.Of(s) == 2) all.Add(("deburr", "Sem rebarba"));
            if (Engraving.On(s)) all.Add(("engrave", "Gravada"));
            if (Bending.Cracked(s)) all.Add(("warn", "Rachada"));
            return all;
        }

        public static string Say(PartShape s) => Of(s) switch { 2 => "Lixada", 1 => "Lixada em parte", _ => null };

        // ---------- O caminho da lixadeira ----------

        /// <summary>Raio do prato, em unidades da peça.</summary>
        public const float Pad = 0.1f / PartItem.Scale;
        /// <summary>Lado da mesa onde a lixadeira trabalha os lados: a peça é que roda. É o da saída, porque no da entrada já espera a peça seguinte.</summary>
        public static readonly Vector3 Side = Vector3.forward;
        const int Columns = 3;

        /// <summary>Um momento do caminho: onde a lixa encosta, para onde está virada, e quanto a mesa já levantou e rodou.</summary>
        public struct Key { public float t, angle, lift; public Vector3 at, normal; public bool on; public int stage; }

        /// <summary>O caminho todo para uma peça, e a peça a ficar lisa atrás do prato.</summary>
        public sealed class Path
        {
            public readonly List<Key> keys = new List<Key>();
            readonly PartShape shape;
            readonly List<(SolidPart body, List<(Poly p, int stage)> faces)> pieces;
            readonly Dictionary<int, PartShape> shown = new Dictionary<int, PartShape>();
            readonly int stages;
            long used;

            readonly Rub rub;
            readonly float pad;
            static readonly Dictionary<(PartShape, int, Rub), Path> all = new Dictionary<(PartShape, int, Rub), Path>();
            static long clock;
            const int Most = 16;

            public static Path For(PartShape shape, int faces, Rub rub = Rub.Lixa)
            {
                if (!all.TryGetValue((shape, faces, rub), out var p))
                {
                    if (all.Count >= Most)
                    {
                        (PartShape, int, Rub) oldest = default;
                        long at = long.MaxValue;
                        foreach (var kv in all) if (kv.Value.used < at) (oldest, at) = (kv.Key, kv.Value.used);
                        // Uma peça ainda pode estar a mostrar uma destas malhas: só se apagam as que ninguém pede há muito.
                        if (clock - at > 2000)
                        {
                            foreach (var s in all[oldest].shown.Values) s.ReleaseMesh();
                            all.Remove(oldest);
                        }
                    }
                    all[(shape, faces, rub)] = p = new Path(shape, faces, rub);
                }
                p.used = ++clock;
                return p;
            }

            Path(PartShape shape, int faces, Rub rub)
            {
                (this.shape, this.rub, pad) = (shape, rub, PadOf(rub));
                float Pad = pad;
                int most = RowsOf(rub);
                Vector3 e = shape.size * 0.5f;
                float t = 0, around = new Vector2(e.x, e.z).magnitude + 0.1f;
                int stage = 0;
                void Add(float dt, Vector3 at, Vector3 n, float angle, float lift, bool on) => keys.Add(new Key { t = t += dt, at = at, normal = n, angle = angle, lift = lift, on = on, stage = stage });
                int Rows(float half) => Mathf.Clamp(Mathf.CeilToInt(2 * half / (1.6f * Pad)), 1, most);
                int top = Rows(e.z), side = Rows(e.y);

                // Varre uma face: linhas ao longo de a, umas a seguir às outras ao longo de b.
                void Sweep(Vector3 d, Vector3 a, Vector3 b, float ha, float hb, float over, int rows, float angle, float lift)
                {
                    var turn = Quaternion.Euler(0, angle, 0);
                    float ra = Mathf.Max(0, ha - Pad * 0.55f), rb = Mathf.Max(0, hb - Pad * over);
                    bool first = true;
                    int from = stage;
                    Key last = default;
                    for (int r = 0; r < rows; r++)
                        for (int i = 0; i <= 6; i++)
                        {
                            float k = i / 6f * 2 - 1, y = rows == 1 ? 0 : r / (rows - 1f) * 2 - 1;
                            if (r % 2 == 1) k = -k;
                            stage = from + r * Columns + Mathf.Min(Columns, (int)(i / 6f * Columns + 0.01f));
                            if (!Touch(shape, Pad, d, a, b, k * ra, y * rb, out var at, out var n)) continue;
                            (at, n) = (turn * at, turn * n);
                            if (first) Add(0.5f, at + n * 0.12f, n, angle, lift, false);
                            Add(first ? 0.25f : i == 0 ? 0.35f : 0.2f, at, n, angle, lift, true);
                            first = false;
                            last = keys[keys.Count - 1];
                        }
                    stage = from + rows * Columns;
                    if (!first) Add(0.25f, last.at + last.normal * 0.12f, last.normal, angle, lift, false);
                }

                const float raise = 0.05f / PartItem.Scale;
                if (faces != 2)
                {
                    Add(0, new Vector3(0, e.y + 0.2f, 0), Vector3.up, 0, 0, false);
                    Sweep(Vector3.up, Vector3.right, Vector3.forward, e.x, e.z, 0.55f, top, 0, 0);
                }
                if (faces != 1)
                {
                    var wait = Side * around;
                    Add(faces == 2 ? 0 : 0.9f, wait, Side, 0, 0, false);
                    for (int q = 0; q < 4; q++)
                    {
                        Vector3 d = Quaternion.Euler(0, -90 * q, 0) * Side, a = Vector3.Cross(Vector3.up, d);
                        Add(0.5f, wait, Side, 90 * q, raise, false);
                        Sweep(d, a, Vector3.up, Mathf.Abs(a.x) > 0.5f ? e.x : e.z, e.y, 1, side, 90 * q, raise);
                        Add(0.3f, wait, Side, 90 * q, raise, false);
                    }
                    Add(0.6f, wait, Side, 360, 0, false);
                }
                stages = stage;
                for (int i = 0; i < keys.Count; i++) { var k = keys[i]; k.t /= t; keys[i] = k; }
                pieces = Cut(faces, top, side);
            }

            /// <summary>Divide as faces escolhidas pelos bocados que a lixa alisa de cada vez.</summary>
            List<(SolidPart, List<(Poly, int)>)> Cut(int faces, int top, int side)
            {
                Vector3 e = shape.size * 0.5f;
                int before = faces == 0 ? top * Columns : 0;
                var list = new List<(SolidPart, List<(Poly, int)>)>();
                foreach (var body in shape.bodies)
                {
                    var made = new List<(Poly, int)>();
                    foreach (var p in body.polys)
                    {
                        if (!Works(rub, body.substance) || !Bare(p) || !Picks(p, faces)) { made.Add((p, int.MaxValue)); continue; }
                        // A face de baixo só fica pronta no fim.
                        if (p.plane.n.y < -0.7) { made.Add((p, stages)); continue; }
                        bool up = Top(p);
                        Vector3 a = Vector3.right, b = Vector3.forward, n = p.plane.n.ToVector3();
                        int q = 0;
                        if (!up)
                        {
                            for (int i = 1; i < 4; i++) if (Vector3.Dot(n, Quaternion.Euler(0, -90 * i, 0) * Side) > Vector3.Dot(n, Quaternion.Euler(0, -90 * q, 0) * Side) + 1e-4f) q = i;
                            (a, b) = (Vector3.Cross(Vector3.up, Quaternion.Euler(0, -90 * q, 0) * Side), Vector3.up);
                        }
                        int rows = up ? top : side, from = up ? 0 : before + q * side * Columns;
                        float ha = Mathf.Abs(a.x) > 0.5f ? e.x : e.z, hb = up ? e.z : e.y;
                        foreach (var (strip, r) in Slice(p, b, hb, rows))
                        {
                            // Numa superfície curva os bocados seguem as facetas, para a luz não marcar os cortes.
                            if (p.smooth) made.Add((strip, from + r * Columns + After(r, Mathf.Clamp((int)((Vector3.Dot(Middle(strip), a) / ha + 1) * 0.5f * Columns), 0, Columns - 1))));
                            else foreach (var (cell, c) in Slice(strip, a, ha, Columns)) made.Add((cell, from + r * Columns + After(r, c)));
                        }
                    }
                    list.Add((body, made));
                }
                return list;
            }

            /// <summary>Em que momento da linha r fica pronta a coluna c. As linhas vão e vêm.</summary>
            static int After(int r, int c) => 1 + (r % 2 == 1 ? Columns - 1 - c : c);

            static Vector3 Middle(Poly p)
            {
                Vector3 m = default;
                foreach (var v in p.v) m += v.ToVector3() / p.v.Length;
                return m;
            }

            static IEnumerable<(Poly, int)> Slice(Poly p, Vector3 along, float half, int n)
            {
                var left = p;
                for (int i = 0; i < n - 1 && left != null; i++)
                {
                    Solid.Divide(left, new PlaneD(new V3d(along), new V3d(along * (half * (2f * (i + 1) / n - 1)))), out var more, out var here);
                    if (here != null) yield return (here, i);
                    left = more;
                }
                if (left != null) yield return (left, n - 1);
            }

            /// <summary>Onde está a lixa quando já fez esta parte do caminho, de 0 a 1.</summary>
            public Key At(float x)
            {
                int i = 1;
                while (i < keys.Count - 1 && keys[i].t < x) i++;
                Key a = keys[i - 1], b = keys[i];
                float k = Mathf.Clamp01(Mathf.InverseLerp(a.t, b.t, x));
                // A rodar a peça ou no ar, arranca e pára devagar; encostada anda certa.
                float ease = a.on && b.on ? k : Mathf.SmoothStep(0, 1, k);
                return new Key
                {
                    t = x, angle = Mathf.Lerp(a.angle, b.angle, ease), lift = Mathf.Lerp(a.lift, b.lift, ease), at = Vector3.Lerp(a.at, b.at, ease),
                    normal = Vector3.Slerp(a.normal, b.normal, ease).normalized, on = a.on && b.on, stage = a.stage
                };
            }

            /// <summary>A peça como está neste momento, ou null antes de começar.</summary>
            public PartShape Now(float x)
            {
                int stage = Mathf.Min(At(x).stage, stages);
                if (stage <= 0) return null;
                if (!shown.TryGetValue(stage, out var s))
                    shown[stage] = s = new PartShape(pieces.ConvertAll(b => new SolidPart(b.faces.ConvertAll(f => f.stage <= stage ? new Poly(f.p.v, f.p.plane, TagOf(rub), f.p.smooth) : f.p), b.body.substance, b.body.trunk)));
                return s;
            }

            /// <summary>Onde o prato assenta, vindo da direção d: a média das faces por baixo dele, sem entrar em nenhuma.</summary>
            static bool Touch(PartShape shape, float Pad, Vector3 d, Vector3 a, Vector3 b, float x, float y, out Vector3 at, out Vector3 normal)
            {
                var hits = new List<Vector3>();
                Vector3 sum = default;
                for (int i = 0; i < 9; i++)
                {
                    float ring = i == 0 ? 0 : Pad * 0.8f, w = i * Mathf.PI / 4;
                    Vector3 from = a * (x + Mathf.Cos(w) * ring) + b * (y + Mathf.Sin(w) * ring);
                    if (!Ray(shape, from, d, out float h, out var n)) continue;
                    hits.Add(from + d * h);
                    sum += n;
                }
                at = normal = default;
                if (hits.Count == 0 || sum.sqrMagnitude < 1e-4f) return false;
                normal = sum.normalized;
                Vector3 middle = a * x + b * y;
                float high = float.MinValue, slope = Mathf.Max(0.2f, Vector3.Dot(d, normal));
                foreach (var p in hits) high = Mathf.Max(high, Vector3.Dot(p - middle, normal) / slope);
                at = middle + d * high;
                return true;
            }

            /// <summary>A face mais longe na direção d, a contar de from.</summary>
            internal static bool Ray(PartShape shape, Vector3 from, Vector3 d, out float best, out Vector3 normal)
            {
                best = float.MinValue;
                normal = default;
                V3d o = new V3d(from), dir = new V3d(d);
                foreach (var p in shape.polys)
                {
                    double speed = V3d.Dot(p.plane.n, dir);
                    if (speed < 0.05) continue;
                    double h = -p.plane.Distance(o) / speed;
                    if (h <= best) continue;
                    V3d q = o + dir * h;
                    bool inside = true;
                    for (int i = 0; i < p.v.Length && inside; i++) inside = V3d.Dot(V3d.Cross(p.v[(i + 1) % p.v.Length] - p.v[i], q - p.v[i]), p.plane.n) > -1e-7;
                    if (inside) (best, normal) = ((float)h, p.plane.n.ToVector3());
                }
                return best > float.MinValue;
            }
        }
    }
}
