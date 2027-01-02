using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Por onde passa a cola: no fundo, onde a peça 2 assenta. Sem fundo, à volta das paredes do furo.</summary>
    static class GlueBed
    {
        const float S = PartItem.Scale;
        /// <summary>Contorno da pistola: distância ao bico e raio, em metros a sério. O último é o pulso do braço.</summary>
        static readonly (float up, float r)[] gun = { (0.012f, 0.0105f), (0.05f, 0.0135f), (0.066f, 0.023f), (0.078f, 0.048f), (0.18f, 0.049f), (0.3f, 0.049f), (0.36f, 0.07f), (0.44f, 0.07f) };

        public static void Lay(JointResult r, PartShape a, ToolStep s, Vector3 n)
        {
            var bed = new List<Vector3[]>();
            foreach (var p in r.patches) if (p.Length > 2 && Mathf.Abs(Vector3.Dot(Facing(p), n)) > 0.7f) bed.Add(p);
            bool flat = bed.Count > 0;
            Joint.FindSeam(r, n, flat ? bed : r.patches, !flat);
            for (int i = 0; i < r.seam.Length; i++)
            {
                Vector3 edge = r.seam[i];
                r.bead[i] = edge;
                if (!flat)
                {
                    r.bead[i] = edge - Vector3.ProjectOnPlane(edge - r.middle, n).normalized * (0.012f / S) - n * 0.02f;
                    continue;
                }
                // Para dentro da beira, mas só até onde ainda há onde assentar.
                for (float k = 0.8f; k < 0.99f; k += 0.04f)
                    if (Over(bed, Vector3.Lerp(r.middle, edge, k), n, out var on)) { r.bead[i] = on; break; }
            }
            (r.upright, r.sunk, r.lift) = (false, 0, 0);
            if (r.patches.Count == 0) return;
            float rim = Mathf.Abs(Vector3.Dot(a.size, n)) * 0.5f;
            foreach (var p in r.bead) r.sunk = Mathf.Max(r.sunk, (rim - Vector3.Dot(p, n)) * S);
            if (r.sunk < 0.005f) r.sunk = 0;
            if (Clear(r, a, s, n)) return;
            // A direito e, se o corpo da pistola não couber, só até onde couber.
            r.upright = true;
            while (r.lift < r.sunk && !Clear(r, a, s, n)) r.lift = Mathf.Min(r.sunk, r.lift + 0.02f);
        }

        /// <summary>Ponto do fio de cola e para onde aponta a pistola aí.</summary>
        public static Vector3 At(JointResult r, ToolStep s, float k, out Vector3 axis)
        {
            Joint.Along(r, s, k, out var d);
            Vector3 n = Joint.Normal(s.face);
            axis = r.upright ? n : (n * 1.4f + Vector3.up + Vector3.ProjectOnPlane(d, n) * 0.5f).normalized;
            return JointResult.Round(r.bead, Joint.Turn(s, k));
        }

        static bool Clear(JointResult r, PartShape a, ToolStep s, Vector3 n)
        {
            for (int i = 0; i <= 12; i++)
            {
                Vector3 p = At(r, s, i / 12f, out var axis) + n * (r.lift / S);
                Solid.Basis(new V3d(axis), out var bu, out var bw);
                Vector3 u = bu.ToVector3(), w = bw.ToVector3();
                foreach (var (up, wide) in gun)
                    for (int k = 0; k < 8; k++)
                    {
                        float t = k * Mathf.PI / 4;
                        Vector3 q = p + (axis * (up + 0.008f) + (u * Mathf.Cos(t) + w * Mathf.Sin(t)) * wide) / S;
                        if (Mathf.Abs(q.x) > a.size.x * 0.5f || Mathf.Abs(q.y) > a.size.y * 0.5f || Mathf.Abs(q.z) > a.size.z * 0.5f) continue;
                        if (a.Locate(new V3d(q)) == Solid.Bsp.Inside) return false;
                    }
            }
            return true;
        }

        static Vector3 Facing(Vector3[] p)
        {
            Vector3 sum = default;
            for (int i = 1; i < p.Length - 1; i++) sum += Vector3.Cross((p[i] - p[0]) * 100, (p[i + 1] - p[0]) * 100);
            return sum.normalized;
        }

        /// <summary>Se há contacto por baixo deste ponto, e a que altura.</summary>
        static bool Over(List<Vector3[]> bed, Vector3 q, Vector3 n, out Vector3 on)
        {
            foreach (var p in bed)
            {
                bool left = false, right = false;
                for (int i = 0; i < p.Length; i++)
                {
                    float side = Vector3.Dot(Vector3.Cross(p[(i + 1) % p.Length] - p[i], q - p[i]), n);
                    left |= side > 1e-6f;
                    right |= side < -1e-6f;
                }
                if (left && right) continue;
                Vector3 f = Facing(p);
                on = q + n * (Vector3.Dot(p[0] - q, f) / Vector3.Dot(n, f));
                return true;
            }
            on = q;
            return false;
        }
    }
}
