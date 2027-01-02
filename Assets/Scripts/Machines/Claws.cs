using UnityEngine;

namespace Factory
{
    /// <summary>Com que é que o braço de juntar pega na peça 2. Vai em número para o ficheiro: os novos entram no fim.</summary>
    public enum Claw { Dedos, Ventosas, Íman, Macia }

    /// <summary>
    /// As garras que pegam por cima: ventosas para faces planas e lisas, íman para ferro, e a pinça macia para vidro de qualquer forma. Escolhem-se ao criar a máquina de juntar e ficam
    /// com ela. São mais rápidas do que os dedos, mas só pegam no que conseguem segurar.
    /// </summary>
    public static class Claws
    {
        const float S = PartItem.Scale;
        /// <summary>Sítio de cada ventosa a contar do meio, raio dela, e raio do íman, em unidades da peça.</summary>
        const float CupX = RealGrab.CupX / S, CupZ = RealGrab.CupZ / S, CupR = 0.09f, MagR = RealGrab.MagR / S;
        /// <summary>Altura livre de que a garra precisa por cima da peça.</summary>
        const float High = 0.45f;

        public static float Length(Claw c) => c == Claw.Macia ? RealEnds.SoftLen : c == Claw.Ventosas ? RealGrab.CupLen : RealGrab.MagLen;
        /// <summary>Quanto demoram os movimentos do braço, a contar com os dedos.</summary>
        public static float Pace(Claw c) => c switch { Claw.Ventosas => 0.8f, Claw.Íman => 0.6f, Claw.Macia => 0.7f, _ => 1 };
        public static int Cost(Claw c) => c switch { Claw.Ventosas => 60, Claw.Íman => 80, Claw.Macia => 70, _ => 0 };
        /// <summary>A face de que as ventosas precisam, para se dizer.</summary>
        public static string CupFace => $"{Mathf.Round(200 * (CupX + CupR)):0} por {Mathf.Round(200 * (CupZ + CupR)):0} cm";
        public static string Name(Claw c) => c switch { Claw.Ventosas => "Ventosas", Claw.Íman => "Íman", Claw.Macia => "Pinça macia", _ => "Dedos" };

        // ---------- Pinça macia ----------

        /// <summary>A largura que os dedos de borracha ainda abraçam, em unidades da peça.</summary>
        public const float SoftWide = 0.26f;
        /// <summary>Distância do eixo à face de dentro da ponta de um dedo aberto estes graus, em metros.</summary>
        static float Inner(float a) => RealEnds.FingerOut - 0.04f * Mathf.Cos(a * Mathf.Deg2Rad) + 0.18f * Mathf.Sin(a * Mathf.Deg2Rad) - 0.016f;
        /// <summary>Quantos graus abre um dedo para tocar a esta distância do eixo, em unidades da peça.</summary>
        internal static float SoftAngle(float half)
        {
            float a = 0, b = RealEnds.FingerOpen;
            for (int i = 0; i < 12; i++) { float m = (a + b) * 0.5f; if (Inner(m) < half * S) a = m; else b = m; }
            return a;
        }

        static string Soft(PartShape p)
        {
            foreach (var b in p.bodies) if (b.substance != Substance.Vidro) return $"a pinça macia só pega em vidro, e a peça é de {b.substance.ToString().ToLower()}";
            float wide = Mathf.Max(p.size.x, p.size.z);
            return wide > SoftWide + 0.002f ? $"a pinça macia abre até {SoftWide * 100:0} cm, e a peça tem {wide * 100:0} cm de largura" : null;
        }

        /// <summary>A que altura ficam as pontas dos dedos: a meio da peça ou, nas altas, até onde a palma deixa.</summary>
        static Grip SoftHold(PartShape s)
        {
            float h = s.size.y, tip = Mathf.Max(h * 0.5f - 0.25f, h * -0.1f), a = tip - 0.01f, b = tip + 0.05f;
            return new Grip { palm = tip, tip = tip, left = Joint.Reach(s, 0, -1, a, b), right = Joint.Reach(s, 0, 1, a, b), near = Joint.Reach(s, 2, -1, a, b), ahead = Joint.Reach(s, 2, 1, a, b) };
        }

        /// <summary>Porque é que esta garra não pega nesta peça, ou null. front diz que ela trabalha rodada um quarto de volta.</summary>
        public static string Refuses(PartShape p, Claw c, out bool front)
        {
            front = false;
            if (c == Claw.Dedos) return null;
            return c == Claw.Macia ? Soft(p) : c == Claw.Íman ? Magnet(p) : Cups(p, out front);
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
        internal static Grip Hold(PartShape second, Claw c, bool front) => c == Claw.Macia ? SoftHold(second) : new Grip { palm = second.size.y * 0.5f, tip = second.size.y * 0.5f, front = front };

        /// <summary>A garra bate na peça 1 ao pousar a 2?</summary>
        internal static bool Hits(PartShape first, JointResult r, Claw c)
        {
            if (c == Claw.Macia)
            {
                // Os quatro dedos, com a folga de abrir, e a palma por cima.
                var g = r.grip;
                foreach (var (d, half) in new[] { (Vector3.left, g.left), (Vector3.right, g.right), (Vector3.back, g.near), (Vector3.forward, g.ahead) })
                    for (int i = 0; i <= 3; i++)
                        for (int k = -1; k <= 1; k++)
                            for (int y = 0; y <= 5; y++)
                                if (first.Locate(new V3d(r.at + d * (half + 0.01f + 0.11f * i / 3) + new Vector3(d.z, 0, d.x) * (k * 0.03f) + Vector3.up * (g.tip + 0.012f + 0.3f * y / 5))) == Solid.Bsp.Inside) return true;
                for (int x = -2; x <= 2; x++)
                    for (int z = -2; z <= 2; z++)
                        for (int y = 0; y <= 4; y++)
                            if (first.Locate(new V3d(r.at + new Vector3(x * 0.07f, g.tip + 0.31f + 0.4f * y / 4, z * 0.07f))) == Solid.Bsp.Inside) return true;
                return false;
            }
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
