using UnityEngine;

namespace Factory
{
    /// <summary>Com que é que o braço de juntar pega na peça 2. Vai em número para o ficheiro: os novos entram no fim.</summary>
    public enum Claw { Dedos, Ventosas, Íman }

    /// <summary>
    /// As garras que pegam por cima: ventosas para faces planas e lisas, e íman para ferro. Escolhem-se ao criar a máquina de juntar e ficam
    /// com ela. São mais rápidas do que os dedos, mas só pegam no que conseguem segurar.
    /// </summary>
    public static class Claws
    {
        const float S = PartItem.Scale;
        /// <summary>Sítio de cada ventosa a contar do meio, raio dela, e raio do íman, em unidades da peça.</summary>
        const float CupX = RealGrab.CupX / S, CupZ = RealGrab.CupZ / S, CupR = 0.09f, MagR = RealGrab.MagR / S;
        /// <summary>Altura livre de que a garra precisa por cima da peça.</summary>
        const float High = 0.45f;

        public static float Length(Claw c) => c == Claw.Ventosas ? RealGrab.CupLen : RealGrab.MagLen;
        /// <summary>Quanto demoram os movimentos do braço, a contar com os dedos.</summary>
        public static float Pace(Claw c) => c switch { Claw.Ventosas => 0.8f, Claw.Íman => 0.6f, _ => 1 };
        public static int Cost(Claw c) => c switch { Claw.Ventosas => 60, Claw.Íman => 80, _ => 0 };
        /// <summary>A face de que as ventosas precisam, para se dizer.</summary>
        public static string CupFace => $"{Mathf.Round(200 * (CupX + CupR)):0} por {Mathf.Round(200 * (CupZ + CupR)):0} cm";
        public static string Name(Claw c) => c switch { Claw.Ventosas => "Ventosas", Claw.Íman => "Íman", _ => "Dedos" };

        /// <summary>Porque é que esta garra não pega nesta peça, ou null. front diz que ela trabalha rodada um quarto de volta.</summary>
        public static string Refuses(PartShape p, Claw c, out bool front)
        {
            front = false;
            if (c == Claw.Dedos) return null;
            return c == Claw.Íman ? Magnet(p) : Cups(p, out front);
        }
        public static string Refuses(PartShape p, Claw c) => Refuses(p, c, out _);

        /// <summary>A face de cima neste sítio: se fica mesmo no cimo, e de que é feita.</summary>
        static bool Top(PartShape p, float x, float z, out Substance of, out int tag)
        {
            (of, tag) = (default, 0);
            var q = new V3d(x, 0, z);
            double top = p.size.y / 2 - 2e-3;
            foreach (var b in p.bodies)
                foreach (var f in b.polys)
                {
                    if (f.plane.n.y < 0.999 || f.v[0].y < top) continue;
                    bool inside = true;
                    for (int i = 0; i < f.v.Length && inside; i++)
                    {
                        V3d a = f.v[i], e = f.v[(i + 1) % f.v.Length] - a, d = new V3d(q.x - a.x, 0, q.z - a.z);
                        inside = V3d.Dot(V3d.Cross(e, d), f.plane.n) > -1e-7;
                    }
                    if (inside) { (of, tag) = (b.substance, f.tag); return true; }
                }
            return false;
        }

        static string Magnet(PartShape p)
        {
            if (!p.Has(Substance.Ferro)) return $"o íman só pega em ferro, e a peça é de {p.substance.ToString().ToLower()}";
            int all = 0, on = 0;
            for (int x = -4; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                {
                    var at = new Vector2(x, z) * (MagR / 4);
                    if (at.magnitude > MagR + 1e-4f) continue;
                    all++;
                    if (Top(p, at.x, at.y, out var of, out _) && of == Substance.Ferro) on++;
                }
            return on >= all * 0.2f ? null : "o íman precisa de ferro direito por cima, ao meio da peça";
        }

        static string Cups(PartShape p, out bool front)
        {
            front = false;
            string first = null;
            foreach (bool turned in new[] { false, true })
            {
                front = turned;
                string no = Seal(p, turned);
                if (no == null) return null;
                first ??= no;
            }
            front = false;
            return first;
        }

        static string Seal(PartShape p, bool front)
        {
            // Cada ventosa tem de assentar por inteiro numa face lisa.
            float hx = (front ? CupZ : CupX) + CupR, hz = (front ? CupX : CupZ) + CupR;
            if (p.size.x < 2 * hx - 0.02f || p.size.z < 2 * hz - 0.02f) return $"as ventosas precisam de uma face com {CupFace}, e a peça tem {p.size.x * 100:0} por {p.size.z * 100:0} cm";
            bool rough = false;
            foreach (int a in new[] { -1, 1 })
                foreach (int b in new[] { -1, 1 })
                {
                    var c = front ? new Vector2(b * CupZ, a * CupX) : new Vector2(a * CupX, b * CupZ);
                    for (int i = 0; i <= 12; i++)
                    {
                        float w = i * Mathf.PI / 6, r = i == 12 ? 0 : CupR * 0.95f;
                        if (!Top(p, c.x + Mathf.Cos(w) * r, c.y + Mathf.Sin(w) * r, out var of, out int tag)) return "as ventosas precisam de uma face direita e sem furos por baixo delas";
                        rough |= of == Substance.Madeira && tag is FaceTag.Raw or FaceTag.Cut or FaceTag.Bark;
                    }
                }
            return rough ? "as ventosas não agarram madeira em bruto: lixa-a ou pinta-a primeiro" : null;
        }

        /// <summary>Por onde a garra pega: por cima, ao meio da peça.</summary>
        internal static Grip Hold(PartShape second, bool front) => new Grip { palm = second.size.y * 0.5f, tip = second.size.y * 0.5f, front = front };

        /// <summary>A garra bate na peça 1 ao pousar a 2?</summary>
        internal static bool Hits(PartShape first, JointResult r, Claw c)
        {
            float hx = c == Claw.Íman ? MagR : CupX + CupR, hz = c == Claw.Íman ? MagR : CupZ + CupR, low = r.at.y + r.second.size.y * 0.5f + 0.015f;
            if (r.grip.front) (hx, hz) = (hz, hx);
            for (int x = -4; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                    for (int y = 0; y <= 6; y++)
                        if (first.Locate(new V3d(r.at.x + hx * x / 4, low + High * y / 6, r.at.z + hz * z / 4)) == Solid.Bsp.Inside) return true;
            return false;
        }
    }
}
