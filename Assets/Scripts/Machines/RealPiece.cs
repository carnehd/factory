using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Uma peça que passou mesmo por uma máquina da fábrica, para se desenhar com ela na Oficina. Para o resto do jogo é como se saísse
    /// de uma máquina só com isso: a identidade dela é a própria peça em texto, por isso guarda-se com o desenho e não muda sozinha.
    /// </summary>
    public static class RealPiece
    {
        const string Mark = "peça|";
        static readonly Dictionary<string, (MachineBlueprint bp, PartShape shape)> all = new Dictionary<string, (MachineBlueprint, PartShape)>();

        public static bool Is(MachineBlueprint b) => b?.id != null && b.id.StartsWith(Mark, StringComparison.Ordinal);

        /// <param name="source">O desenho da máquina que a faz, se foi escolhida por ela: a peça não muda com ele, mas sabe-se quando deixou de ser a mesma.</param>
        public static MachineBlueprint Of(PartShape s, string name, string source = null)
        {
            string id = Mark + name.Replace('|', ' ') + "|" + ShapeText.Of(s) + (source != null ? "|" + source : "");
            if (!all.TryGetValue(id, out var p)) all[id] = p = (Make(id, name, s), s);
            return p.bp;
        }

        /// <summary>A peça com esta identidade, ou null se não é de uma destas ou se o texto está estragado.</summary>
        public static MachineBlueprint Find(string id)
        {
            if (id == null || !id.StartsWith(Mark, StringComparison.Ordinal)) return null;
            if (all.TryGetValue(id, out var p)) return p.bp;
            var part = id.Split('|');
            try
            {
                var s = ShapeText.Read(part[2]);
                all[id] = p = (Make(id, part[1], s), s);
            }
            catch (Exception e) { Debug.LogWarning("[Peça] não se lê: " + e.Message); all[id] = p = default; }
            return p.bp;
        }

        /// <summary>A identidade da máquina de onde se escolheu, ou null.</summary>
        public static string Source(MachineBlueprint b)
        {
            if (!Is(b)) return null;
            var part = b.id.Split('|');
            return part.Length > 3 ? part[3] : null;
        }

        public static PartShape Shape(MachineBlueprint b) => Find(b.id) != null ? all[b.id].shape : null;

        static MachineBlueprint Make(string id, string name, PartShape s) => new MachineBlueprint { id = id, name = name, rawOf = s.substance };

        /// <summary>Para quem olha são a mesma peça: as mesmas medidas ao centímetro, o mesmo volume, o mesmo material e a mesma cor.</summary>
        public static bool Alike(PartShape a, PartShape b)
        {
            if (a == b) return true;
            if (a == null || b == null || a.substance != b.substance || (a.size - b.size).magnitude > 0.008f || Mathf.Abs(a.volume - b.volume) > 0.01f * Mathf.Max(a.volume, b.volume)) return false;
            return Look(a) == Look(b);
        }

        /// <summary>A mesma peça também no sítio de cada furo, corte e tinta. Alike não chega: dois furos iguais em sítios diferentes têm a mesma área.</summary>
        public static bool Same(PartShape a, PartShape b)
        {
            if (a == b) return true;
            if (!Alike(a, b) || a.bodies.Count != b.bodies.Count) return false;
            for (int i = 0; i < a.bodies.Count; i++) if (a.bodies[i].substance != b.bodies[i].substance) return false;
            double[] x = Places(a), y = Places(b);
            for (int i = 0; i < x.Length; i++) if (x.Length != y.Length || System.Math.Abs(x[i] - y[i]) > 1e-5) return false;
            return true;
        }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PartShape, double[]> places = new System.Runtime.CompilerServices.ConditionalWeakTable<PartShape, double[]>();
        /// <summary>Onde está a área de cada cor e de cada lado: a soma das distâncias e a dos quadrados delas. Não depende de como as faces estão partidas.</summary>
        static double[] Places(PartShape s) => places.GetValue(s, x =>
        {
            var sum = new SortedDictionary<int, double[]>();
            foreach (var p in x.polys)
            {
                int ink = p.tag >= FaceTag.FirstPaint ? p.tag : 0;
                if (!sum.TryGetValue(ink, out var m)) sum[ink] = m = new double[18];
                double[] n = { System.Math.Abs(p.plane.n.x), System.Math.Abs(p.plane.n.y), System.Math.Abs(p.plane.n.z) };
                for (int i = 2; i < p.v.Length; i++)
                {
                    V3d a = p.v[0], b = p.v[i - 1], c = p.v[i];
                    double ux = b.x - a.x, uy = b.y - a.y, uz = b.z - a.z, vx = c.x - a.x, vy = c.y - a.y, vz = c.z - a.z;
                    double cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx, area = System.Math.Sqrt(cx * cx + cy * cy + cz * cz) / 2;
                    for (int j = 0; j < 3; j++)
                    {
                        double q = j == 0 ? a.x : j == 1 ? a.y : a.z, r = j == 0 ? b.x : j == 1 ? b.y : b.z, t = j == 0 ? c.x : j == 1 ? c.y : c.z;
                        double once = area * (q + r + t) / 3, twice = area * (q * q + r * r + t * t + q * r + r * t + t * q) / 6;
                        for (int k = 0; k < 3; k++) { m[k * 6 + j] += n[k] * once; m[k * 6 + 3 + j] += n[k] * twice; }
                    }
                }
            }
            var all = new List<double>();
            foreach (var kv in sum) all.AddRange(kv.Value);
            return all.ToArray();
        });

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PartShape, string> looks = new System.Runtime.CompilerServices.ConditionalWeakTable<PartShape, string>();
        /// <summary>Quanto há de cada cor e de cada lado, para não confundir uma peça furada ou pintada de um lado só com outra do mesmo tamanho.</summary>
        static string Look(PartShape s) => looks.GetValue(s, x =>
        {
            var sum = new SortedDictionary<int, Vector3>();
            foreach (var p in x.polys)
            {
                float area = 0;
                for (int i = 2; i < p.v.Length; i++) area += Vector3.Cross((p.v[i - 1] - p.v[0]).ToVector3(), (p.v[i] - p.v[0]).ToVector3()).magnitude * 0.5f;
                int ink = p.tag >= FaceTag.FirstPaint ? p.tag : 0;
                sum.TryGetValue(ink, out var had);
                var n = p.plane.n.ToVector3();
                sum[ink] = had + new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z)) * area;
            }
            string k = "";
            foreach (var kv in sum) k += FormattableString.Invariant($"{kv.Key}:{kv.Value.x:F1},{kv.Value.y:F1},{kv.Value.z:F1};");
            return k;
        });
    }
}
