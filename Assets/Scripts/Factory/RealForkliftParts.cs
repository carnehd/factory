using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>Peças que as seis empilhadoras usam: rodas, banco, volante, alavancas, teto, mastro e garfos.</summary>
    public sealed partial class RealForklift
    {
        // ---------- Peças simples ----------

        /// <summary>Caixa com os cantos redondos vistos de cima.</summary>
        static void Box(Link k, string m, Vector3 c, Vector3 s, float r = 0.01f, float bevel = 0.003f, float worn = 0.6f) =>
            k.On(m, c, X, Z, Y).Plate(Mold.Rect(s.x, s.z, Mathf.Min(r, Mathf.Min(s.x, s.z) * 0.49f), r > 0.04f ? 8 : 3), -s.y / 2, s.y / 2, Mathf.Min(bevel, s.y * 0.4f), worn * 0.4f);

        /// <summary>Caixa com os cantos redondos vistos da frente.</summary>
        static void Face(Link k, string m, Vector3 c, Vector3 s, float r = 0.01f, float bevel = 0.003f, float worn = 0.6f) =>
            k.On(m, c, X, Y, Z).Plate(Mold.Rect(s.x, s.y, Mathf.Min(r, Mathf.Min(s.x, s.y) * 0.49f), r > 0.04f ? 8 : 3), -s.z / 2, s.z / 2, Mathf.Min(bevel, s.z * 0.4f), worn);

        /// <summary>Contorno visto de lado (z, altura, raio do canto), levado de x0 a x1.</summary>
        static void Side(Link k, string m, float x0, float x1, float bevel, params (float z, float y, float r)[] p) =>
            k.On(m, default, Z, Y, X).Plate(Mold.Round(6, p), x0, x1, bevel, 0.14f);

        /// <summary>Barra direita entre dois pontos. side é para onde fica a largura w.</summary>
        static void Strut(Link k, string m, Vector3 a, Vector3 b, float w, float h, Vector3 side, float r = 0.008f)
        {
            Vector3 d = (b - a).normalized, n = Vector3.Cross(d, side).normalized;
            k.On(m, a, Vector3.Cross(n, d), n, d).Plate(Mold.Rect(w, h, Mathf.Min(r, Mathf.Min(w, h) * 0.45f)), 0, (b - a).magnitude, 0.002f, 0.8f);
        }

        /// <summary>Chapa dobrada vista de lado, levada de x0 a x1.</summary>
        static void Shell(Link k, string m, float x0, float x1, float r, float thick, params Vector2[] line) =>
            k.On(m, default, X, Y, Z).Sweep(Mold.Thick(Mold.Bend(r, 7, line), thick), new List<(Vector3, Vector3, float)> { (X * x0, Z, 0), (X * x1, Z, x1 - x0) });

        /// <summary>Almofada: uma caixa com as arestas de cima todas redondas.</summary>
        static void Cushion(Link k, string m, Vector3 o, Vector3 x, Vector3 y, Vector3 z, float w, float h, float thick, float corner, float soft)
        {
            soft = Mathf.Min(soft, thick * 0.9f);
            var rings = new List<(float, float, Vector2[])> { (0, 0, Mold.Rect(w - soft * 0.5f, h - soft * 0.5f, corner, 6)), ((thick - soft) * 0.3f, 0, Mold.Rect(w, h, corner, 6)) };
            for (int i = 0; i <= 7; i++)
            {
                float a = i * Mathf.PI / 14, d = soft * (1 - Mathf.Cos(a));
                rings.Add((thick - soft + Mathf.Sin(a) * soft, 0, Mold.Rect(w - d * 2, h - d * 2, Mathf.Max(corner - d, 0.004f), 6)));
            }
            k.On(m, o, x, y, z).Cast(rings.ToArray());
        }

        Link Small(Transform parent)
        {
            var k = new Link("Pormenores", parent);
            tiny.Add(k);
            return k;
        }

        /// <summary>Roda com pneu, jante funda e porcas. Com grip leva os tacos de um pneu maciço.</summary>
        Transform Wheel(Transform parent, Vector3 at, float r, float w, bool grip, string tyre = Rubber)
        {
            var hub = new GameObject("Roda").transform;
            hub.SetParent(parent, false);
            hub.localPosition = at;
            var k = new Link("Pneu", hub);
            float h = w / 2, rim = r * (grip ? 0.6f : 0.72f);
            k.On(tyre, default, Z, Y, X).Turn(grip ? 48 : 36, (-h, rim), (-h, r * 0.9f), (-h + 0.02f * r / 0.3f, r * 0.985f), (h - 0.02f * r / 0.3f, r * 0.985f), (h, r * 0.9f), (h, rim));
            foreach (int s in Sides)
            {
                k.On(Dark, default, Z, Y, X * s).Turn(32, (h - 0.004f, rim + 0.002f), (h - 0.002f, rim * 0.92f), (h * 0.55f, rim * 0.84f), (h * 0.5f, rim * 0.46f), (h * 0.8f, rim * 0.42f), (h * 0.86f, rim * 0.34f), (h * 0.86f, 0));
                if (r > 0.1f) k.On(Bolt, default, Z, Y, X * s).Bolts(grip ? 6 : 4, rim * 0.65f, h * 0.51f, r * 0.075f);
            }
            for (int i = 0; grip && i < 26; i++)
                foreach (int s in Sides)
                {
                    float a = (i + (s > 0 ? 0.5f : 0)) * Mathf.PI * 2 / 26;
                    Vector3 d = new Vector3(0, Mathf.Cos(a), Mathf.Sin(a));
                    k.On(tyre, d * (r * 0.965f) + X * (s * h * 0.5f), X, Vector3.Cross(d, X), d).Plate(Mold.Rect(h * 0.92f, r * 0.15f, 0.006f, 1), 0, r * 0.03f, 0.003f);
                }
            Triangles += k.Show();
            rollers.Add((k.t, r));
            return hub;
        }

        /// <summary>Varredor laser de canto: dois discos e o vidro escuro no meio.</summary>
        static void Eye(Link k, Vector3 at, string color = Yellow)
        {
            k.On(color, at, X, Z, Y).Turn(28, (0, 0), (0, 0.054f), (0.005f, 0.058f), (0.045f, 0.058f), (0.05f, 0.052f), (0.05f, 0));
            k.On(Plastic, at, X, Z, Y).Turn(28, (0.049f, 0.05f), (0.092f, 0.048f), (0.094f, 0));
            k.On(Dark, at, X, Z, Y).Turn(28, (0.09f, 0), (0.09f, 0.056f), (0.112f, 0.056f), (0.118f, 0.05f), (0.118f, 0));
        }

        /// <summary>Cabeça de navegação, em cima de um poste.</summary>
        static void Head(Link k, Vector3 at, float post)
        {
            if (post > 0) k.On(Plastic, at, X, Z, Y).Turn(20, (-post, 0), (-post, 0.04f), (-post + 0.012f, 0.04f), (-post + 0.016f, 0.017f), (0, 0.017f));
            k.On(Plastic, at, X, Z, Y).Turn(32, (0, 0), (0, 0.07f), (0.014f, 0.07f), (0.02f, 0.054f), (0.034f, 0.054f), (0.036f, 0));
            k.On(Lens, at, X, Z, Y).Turn(32, (0.034f, 0.05f), (0.094f, 0.05f));
            k.On(Alu, at, X, Z, Y).Turn(32, (0.092f, 0), (0.092f, 0.054f), (0.116f, 0.054f), (0.122f, 0.048f), (0.122f, 0));
        }

        GameObject Glow(Vector3 c, Vector3 s, int color, Transform parent = null)
        {
            var g = new Kit().Box(c, s, color, 0.002f).Build("Luz", parent ? parent : t);
            g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        static Material amberGlass, dimGlass;

        /// <summary>Pirilampo: base preta e cúpula âmbar, acesa ou apagada.</summary>
        void Beacon(Link k, Vector3 at)
        {
            k.On(Plastic, at, X, Z, Y).Turn(28, (0, 0.06f), (0.018f, 0.06f), (0.022f, 0.054f), (0.022f, 0));
            var dome = new (float, float)[10];
            for (int i = 0; i < 10; i++) dome[i] = i == 0 ? (0.02f, 0.05f) : (0.07f + Mathf.Sin((i - 1) * Mathf.PI / 16) * 0.035f, Mathf.Cos((i - 1) * Mathf.PI / 16) * 0.046f);
            if (!amberGlass)
            {
                amberGlass = RealControl.Glowing(new Color(1, 0.36f, 0.02f) * 2.2f, null);
                dimGlass = RealControl.Glowing(new Color(0.32f, 0.1f, 0.005f), null);
            }
            foreach (bool on in new[] { true, false })
            {
                var g = new Mold().Axes(at, X, Z, Y).Turn(28, dome).Show("Luz", t, on ? amberGlass : dimGlass);
                g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                (on ? ambers : dims).Add(g);
            }
        }

        /// <summary>Farol de trabalho quadrado, virado para a frente.</summary>
        void Headlight(Link k, Vector3 at)
        {
            Face(k, Plastic, at, new Vector3(0.12f, 0.12f, 0.07f), 0.02f, 0.008f);
            Face(k, Roll, at + Z * 0.034f, new Vector3(0.1f, 0.1f, 0.006f), 0.014f);
            beams.Add(Glow(at + Z * 0.039f, new Vector3(0.094f, 0.094f, 0.006f), Pal.GlowWarm));
        }

        // ---------- Posto de condução ----------

        /// <summary>Banco de pele preta com suspensão, abas, apoio de braço e cinto. at é o meio da base.</summary>
        static void Seat(Link k, Link small, Vector3 at)
        {
            Box(k, Dark, at + Y * 0.012f, new Vector3(0.34f, 0.024f, 0.36f), 0.02f);
            for (int i = 0; i < 4; i++) Box(k, Rubber, at + Y * (0.034f + i * 0.02f), new Vector3(0.3f - i % 2 * 0.03f, 0.018f, 0.32f - i % 2 * 0.03f), 0.03f, 0.007f);
            Vector3 top = at + Y * 0.11f, up = new Vector3(0, 0.975f, -0.22f).normalized, front = new Vector3(0, 0.22f, 0.975f).normalized;
            Cushion(k, Vinyl, top, X, Z, Y, 0.47f, 0.47f, 0.09f, 0.07f, 0.04f);
            Cushion(k, Vinyl, top + new Vector3(0, 0.05f, 0.02f), X, Z, Y, 0.29f, 0.38f, 0.065f, 0.06f, 0.03f);
            Vector3 back = top + new Vector3(0, 0.36f, -0.25f);
            Cushion(k, Vinyl, back, X, up, front, 0.46f, 0.54f, 0.1f, 0.11f, 0.045f);
            Cushion(k, Vinyl, back + front * 0.05f - up * 0.02f, X, up, front, 0.28f, 0.42f, 0.07f, 0.07f, 0.03f);
            Cushion(k, Plastic, back + front * 0.01f, X, up, -front, 0.44f, 0.52f, 0.03f, 0.1f, 0.025f);
            foreach (int s in Sides)
            {
                // Abas, que seguram o condutor nas curvas, e a articulação das costas.
                Cushion(k, Vinyl, top + new Vector3(s * 0.195f, 0.035f, 0.01f), X, Z, Y, 0.09f, 0.42f, 0.085f, 0.035f, 0.035f);
                Cushion(k, Vinyl, back + front * 0.03f + X * (s * 0.185f) - up * 0.03f, X, up, front, 0.09f, 0.4f, 0.095f, 0.035f, 0.035f);
                k.On(Plastic, top + new Vector3(s * 0.225f, 0.05f, -0.2f), Z, Y, X * s).Turn(26, (0, 0.06f), (0.022f, 0.056f), (0.026f, 0.045f), (0.026f, 0));
                small.On(Red, top + new Vector3(s * 0.2f, 0.1f, -0.15f), X, up, front).Plate(Mold.Rect(0.026f, 0.05f, 0.005f), 0, 0.02f, 0.003f);
            }
            // Costuras.
            for (int i = -1; i <= 1; i++) small.On(Plastic, back + front * 0.1185f + up * (i * 0.1f - 0.02f), X, up, front).Plate(Mold.Rect(0.2f, 0.004f, 0.0015f, 1), 0, 0.0025f);
            // Apoio do braço esquerdo.
            Cushion(k, Vinyl, top + new Vector3(-0.28f, 0.2f, 0.02f), X, Z, Y, 0.07f, 0.3f, 0.045f, 0.03f, 0.02f);
            Strut(k, Dark, top + new Vector3(-0.27f, 0.05f, -0.16f), top + new Vector3(-0.27f, 0.2f, -0.06f), 0.02f, 0.05f, X);
        }

        /// <summary>Volante, com o eixo inclinado para o condutor, o punho de rodar com uma mão e a coluna até from.</summary>
        void SteeringWheel(Link k, Vector3 at, Vector3 from, float r)
        {
            wheelTilt = (at - from).normalized;
            wheel = new Link("Volante", t);
            wheel.t.localPosition = at;
            var rim = new (float, float)[17];
            const float thick = 0.0155f;
            for (int i = 0; i <= 16; i++) { float a = Mathf.PI + i * Mathf.PI / 8; rim[i] = (Mathf.Cos(a) * thick, r - Mathf.Sin(a) * thick); }
            wheel.On(Plastic, default, X, Y, Z).Turn(64, rim);
            for (int i = 0; i < 3; i++)
            {
                float a = Mathf.PI / 2 + i * Mathf.PI * 2 / 3;
                Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                Strut(wheel, Dark, d * 0.03f - Z * 0.02f, d * (r - 0.008f), 0.028f, 0.007f, Vector3.Cross(d, Z));
            }
            wheel.On(Plastic, default, X, Y, Z).Turn(36, (-0.034f, 0.034f), (-0.026f, 0.048f), (0, 0.05f), (0.008f, 0.044f), (0.011f, 0.034f), (0.012f, 0));
            wheel.On(Yellow, default, X, Y, Z).Turn(30, (0.0119f, 0.024f), (0.0135f, 0.023f), (0.0138f, 0));
            // Punho de rodar com uma mão.
            Vector3 p = new Vector3(-0.74f, -0.67f, 0).normalized * r;
            wheel.On(Steel, p, X, Y, Z).Turn(14, (0, 0), (0, 0.007f), (0.04f, 0.007f));
            wheel.On(Plastic, p, X, Y, Z).Turn(26, (0.022f, 0.014f), (0.028f, 0.021f), (0.05f, 0.023f), (0.062f, 0.019f), (0.067f, 0.01f), (0.068f, 0));
            Vector3 n = Vector3.Cross(wheelTilt, X);
            float far = (at - from).magnitude;
            k.On(Plastic, from, X, n, wheelTilt).Plate(Mold.Rect(0.11f, 0.12f, 0.03f, 5), -0.02f, far * 0.62f, 0.012f);
            k.On(Dark, from, X, n, wheelTilt).Turn(24, (0, 0.026f), (far - 0.03f, 0.024f), (far - 0.03f, 0));
        }

        /// <summary>Alavancas dos garfos, com fole e punho redondo.</summary>
        void Levers(Link k, Vector3 at, int count, float gap = 0.055f)
        {
            Box(k, Plastic, at - Y * 0.02f, new Vector3(gap * count + 0.03f, 0.05f, 0.13f), 0.015f, 0.008f);
            for (int i = 0; i < count; i++)
            {
                var l = new Link("Alavanca", t);
                l.t.localPosition = at + X * ((i - (count - 1) / 2f) * gap);
                for (int j = 0; j < 4; j++) l.On(Rubber, default, X, Z, Y).Turn(20, (j * 0.011f, 0.024f - j * 0.0035f), (j * 0.011f + 0.005f, 0.0265f - j * 0.0035f), (j * 0.011f + 0.011f, 0.0205f - j * 0.0035f));
                l.On(Roll, default, X, Z, Y).Turn(14, (0, 0.0052f), (0.13f, 0.0052f));
                l.On(i == 0 ? Yellow : Plastic, default, X, Z, Y).Turn(24, (0.118f, 0.008f), (0.126f, 0.014f), (0.146f, 0.0195f), (0.162f, 0.0185f), (0.172f, 0.012f), (0.175f, 0));
                levers.Add(l);
            }
        }

        static void Pedals(Link k, Link small, float z, float floor)
        {
            foreach (var (x, w) in new[] { (0.2f, 0.07f), (0.04f, 0.12f) })
            {
                Vector3 n = new Vector3(0, 0.8f, -0.6f), up = new Vector3(0, 0.6f, 0.8f), p = new Vector3(x, floor + 0.07f, z);
                k.On(Rubber, p, X, up, n).Plate(Mold.Rect(w, 0.13f, 0.012f, 4), 0, 0.014f, 0.004f);
                for (int i = -3; i <= 3; i++) small.On(Dark, p + up * (i * 0.016f), X, up, n).Plate(Mold.Rect(w - 0.02f, 0.006f, 0.002f, 1), 0.013f, 0.017f, 0.001f);
                Strut(k, Dark, p - n * 0.01f, p - n * 0.02f + new Vector3(0, 0.02f, 0.09f), 0.02f, 0.012f, X);
            }
        }

        /// <summary>Tapete de borracha com riscas, para os pés.</summary>
        static void Mat(Link k, Link small, float x0, float x1, float z0, float z1, float y)
        {
            Box(k, Rubber, new Vector3((x0 + x1) / 2, y + 0.004f, (z0 + z1) / 2), new Vector3(x1 - x0, 0.008f, z1 - z0), 0.01f, 0.002f);
            for (float x = x0 + 0.025f; x < x1 - 0.015f; x += 0.024f) small.On(Rubber, new Vector3(x, y + 0.008f, (z0 + z1) / 2), X, Z, Y).Plate(Mold.Rect(0.01f, z1 - z0 - 0.03f, 0.004f, 1), 0, 0.003f, 0.001f);
        }

        /// <summary>Teto de proteção com quatro colunas e ripas, para se ver a carga em cima.</summary>
        static void Guard(Link k, Link small, Vector3 front, Vector3 frontTop, Vector3 rear, Vector3 rearTop, int slats)
        {
            Vector3 M(Vector3 p, int s) => new Vector3(p.x * s, p.y, p.z);
            foreach (int s in Sides)
            {
                Strut(k, Dark, M(front, s), M(frontTop, s), 0.05f, 0.07f, X, 0.014f);
                Strut(k, Dark, M(rear, s), M(rearTop, s), 0.05f, 0.08f, X, 0.014f);
                Strut(k, Dark, M(rearTop, s) + new Vector3(0, 0.01f, -0.05f), M(frontTop, s) + new Vector3(0, 0.01f, 0.05f), 0.055f, 0.06f, X, 0.014f);
                foreach (var p in new[] { front, rear }) foreach (float y in new[] { 0.04f, 0.1f }) small.On(Bolt, M(p, s) + new Vector3(s * 0.025f, y, 0), Z, Y, X * s).Bolt(0.018f, y * 30);
                // Pega para subir.
                // Só à esquerda, para não tapar a consola.
                if (s > 0) continue;
                Vector3 On(float u, float back) => Vector3.Lerp(M(front, s), M(frontTop, s), u) - Z * back;
                k.On(Plastic, default, X, Y, Z).Pipe(0.013f, 0.03f, On(0.3f, 0.02f), On(0.32f, 0.09f), On(0.62f, 0.09f), On(0.64f, 0.02f));
            }
            for (int i = 0; i <= slats; i++)
            {
                float u = i / (float)slats;
                bool end = i == 0 || i == slats;
                k.On(Dark, new Vector3(0, Mathf.Lerp(rearTop.y, frontTop.y, u) + 0.012f, Mathf.Lerp(rearTop.z, frontTop.z, u)), Z, Y, X).Plate(Mold.Rect(end ? 0.06f : 0.022f, end ? 0.05f : 0.044f, 0.006f), -rearTop.x + 0.01f, rearTop.x - 0.01f, 0.002f, 0.8f);
            }
            // Espelho largo, por dentro.
            float y0 = frontTop.y + 0.012f;
            Face(k, Plastic, new Vector3(0, y0 - 0.085f, frontTop.z - 0.03f), new Vector3(0.3f, 0.085f, 0.03f), 0.03f, 0.01f);
            Face(k, Roll, new Vector3(0, y0 - 0.085f, frontTop.z - 0.0455f), new Vector3(0.275f, 0.064f, 0.003f), 0.024f, 0.001f);
            Strut(k, Dark, new Vector3(0, y0 - 0.06f, frontTop.z - 0.02f), new Vector3(0, y0, frontTop.z), 0.02f, 0.012f, X);
        }

        // ---------- Mastro e garfos ----------

        const float ChainStep = 0.0245f;

        /// <summary>Perfil em C aberto para dentro.</summary>
        static void Channel(Link k, int s, float x, float z, float low, float top, float deep)
        {
            foreach (int e in Sides) k.On(Dark, new Vector3(s * (x - 0.028f), 0, z + e * (deep / 2 - 0.009f)), X, Z, Y).Plate(Mold.Rect(0.07f, 0.018f, 0.004f), low, top, 0.001f, 1);
            k.On(Dark, new Vector3(s * x, 0, z), X, Z, Y).Plate(Mold.Rect(0.02f, deep, 0.004f), low, top, 0.001f, 1);
        }

        /// <summary>Mastro de dois andares: perfis, cilindros aos lados para não tapar a vista, correntes e mangueiras.</summary>
        void Mast(Link small, float x, float z, float top, float low = 0.06f)
        {
            mastTop = top;
            foreach (int s in Sides)
            {
                Channel(mast, s, x, z, low, top, 0.16f);
                Channel(inner, s, x - 0.062f, z + 0.015f, low + 0.02f, top - 0.01f, 0.12f);
                // Cilindro atrás do perfil, com a haste a subir com o andar de dentro.
                Vector3 c = new Vector3(s * (x - 0.02f), 0, z - 0.125f);
                mast.On(Plastic, c, X, Z, Y).Turn(26, (low + 0.02f, 0), (low + 0.02f, 0.034f), (top * 0.55f, 0.034f), (top * 0.55f + 0.004f, 0.042f), (top * 0.55f + 0.05f, 0.042f), (top * 0.55f + 0.055f, 0.034f), (top * 0.55f + 0.055f, 0));
                inner.On(Roll, c, X, Z, Y).Turn(22, (top * 0.2f, 0), (top * 0.2f, 0.02f), (top - 0.05f, 0.02f), (top - 0.05f, 0));
                Box(inner, Dark, new Vector3(c.x, top - 0.035f, z - 0.075f), new Vector3(0.07f, 0.035f, 0.17f), 0.01f);
                foreach (float y in new[] { 0.3f, 0.95f }) Box(mast, Dark, new Vector3(c.x, y, z - 0.1f), new Vector3(0.085f, 0.05f, 0.09f), 0.02f);
                // Roldana da corrente, no cimo do andar de dentro, e a corrente de cada lado dela.
                inner.On(Steel, new Vector3(s * 0.15f, top - 0.06f, z), Z, Y, X).Turn(30, (-0.016f, 0), (-0.016f, 0.046f), (-0.011f, 0.046f), (-0.009f, 0.036f), (0.009f, 0.036f), (0.011f, 0.046f), (0.016f, 0.046f), (0.016f, 0));
                inner.On(Dark, new Vector3(s * 0.15f, top - 0.03f, z), X, Z, Y).Plate(Mold.Rect(0.06f, 0.05f, 0.008f), -0.045f, 0.02f, 0.003f, 1);
                Chain(carriage.t, new Vector3(s * 0.15f, 0.48f, z + 0.036f), Mathf.CeilToInt(top / ChainStep), false);
                Chain(mast.t, new Vector3(s * 0.15f, top * 0.55f, z - 0.036f), Mathf.CeilToInt(top * 1.6f / ChainStep), true);
                // Mangueira rija ao comprido do mastro.
                mast.On(Plastic, default, X, Y, Z).Pipe(0.011f, 0.03f, new Vector3(s * (x - 0.1f), 0.25f, z - 0.1f), new Vector3(s * (x - 0.1f), top * 0.62f, z - 0.1f), new Vector3(s * (x - 0.04f), top * 0.7f, z - 0.1f));
                foreach (float y in new[] { 0.2f, 0.62f, 1.2f, top - 0.12f }) small.On(Bolt, new Vector3(s * (x + 0.01f), y, z + 0.03f), Z, Y, X * s).Bolt(0.022f, y * 9);
            }
            foreach (var (y, h) in new[] { (top - 0.05f, 0.09f), (top * 0.55f, 0.06f), (low + 0.1f, 0.14f) })
                mast.On(Dark, new Vector3(0, y, z - 0.092f), Z, Y, X).Plate(Mold.Rect(0.026f, h, 0.006f), -x - 0.008f, x + 0.008f, 0.003f, 1);
            foreach (var (y, h) in new[] { (top - 0.045f, 0.05f), (low + 0.06f, 0.08f) })
                inner.On(Dark, new Vector3(0, y, z - 0.058f), Z, Y, X).Plate(Mold.Rect(0.022f, h, 0.005f), -x + 0.05f, x - 0.05f, 0.003f, 1);
            foreach (int s in Sides) small.On(Sign, new Vector3(s * (x + 0.0105f), 1.5f, z), Z * -s, Y, X * s).Label(default, 0.1f, 0.1f, 0, Danger);
        }

        /// <summary>Corrente de que só se mostra o comprimento preciso, elo a elo.</summary>
        void Chain(Transform parent, Vector3 from, int most, bool below)
        {
            var m = new Mold();
            for (int i = 0; i < most; i++)
                m.Axes(from + Y * (i * ChainStep), Z, Y, X).Plate(Mold.Rect(0.014f, 0.027f, 0.0065f, 2), i % 2 == 0 ? -0.0085f : -0.005f, i % 2 == 0 ? 0.0085f : 0.005f, 0.001f);
            var mesh = m.Show("Corrente", parent, Mats.Sample(Steel)).GetComponent<MeshFilter>().sharedMesh;
            chains.Add((mesh, m.Triangles / most * 3, most, below));
            Triangles += m.Triangles;
        }

        /// <summary>Carro com rolamentos dentro do mastro. A altura zero é o cimo dos garfos.</summary>
        void Rolling(float x, float z, float face)
        {
            foreach (int s in Sides)
            {
                Box(carriage, Dark, new Vector3(s * (x - 0.13f), 0.22f, (z + face) / 2 - 0.02f), new Vector3(0.022f, 0.46f, face - z), 0.008f);
                foreach (float y in new[] { 0.05f, 0.38f }) carriage.On(Steel, new Vector3(s * (x - 0.095f), y, z + 0.015f), Z, Y, X).Turn(26, (-0.02f, 0), (-0.02f, 0.044f), (-0.016f, 0.048f), (0.016f, 0.048f), (0.02f, 0.044f), (0.02f, 0));
                Box(carriage, Dark, new Vector3(s * 0.15f, 0.47f, z + 0.036f), new Vector3(0.045f, 0.04f, 0.05f), 0.006f);
            }
            carriage.On(Dark, new Vector3(0, 0.46f, z + 0.03f), Z, Y, X).Plate(Mold.Rect(0.03f, 0.05f, 0.005f), -x + 0.13f, x - 0.13f, 0.002f, 1);
        }

        /// <summary>Barras do porta-garfos, os dois garfos forjados e a grade de encosto.</summary>
        static void Forks(Link k, Link small, float face, bool rack, float half = 0.5f)
        {
            float z = face - 0.065f;
            foreach (float y in new[] { 0, 0.36f }) k.On(Dark, new Vector3(0, y + 0.02f, z), Z, Y, X).Plate(Mold.Rect(0.042f, 0.1f, 0.008f), -half + 0.02f, half - 0.02f, 0.004f, 1);
            foreach (int s in Sides)
            {
                Box(k, Dark, new Vector3(s * (half - 0.06f), 0.2f, z), new Vector3(0.05f, 0.3f, 0.034f), 0.006f);
                Vector3 at = new Vector3(s * 0.27f, 0, 0);
                // Garfo: sobe atrás, dobra forjada, e afina para a ponta.
                k.On(Black, at, Z, Y, X).Fan(Mold.Round(5, (face - 0.042f, -0.045f, 0.02f), (face + 0.5f, -0.045f, 0.1f), (face + Reachable - 0.004f, -0.018f, 0.003f), (face + Reachable - 0.004f, -0.006f, 0.003f), (face + Reachable - 0.12f, 0, 0.05f), (face - 0.042f, 0, 0.003f)), new Vector2(face + 0.3f, -0.015f), -0.055f, 0.055f, 0.003f, 1);
                k.On(Black, at + new Vector3(0, 0.215f, face - 0.0215f), X, Y, Z).Plate(Mold.Rect(0.11f, 0.45f, 0.006f), -0.0205f, 0.0205f, 0.005f, 1);
                Box(k, Dark, at + new Vector3(0, 0.425f, face - 0.06f), new Vector3(0.07f, 0.035f, 0.07f), 0.01f);
                small.On(Bolt, at + new Vector3(0, 0.442f, face - 0.06f), X, Z, Y).Bolt(0.024f, s);
            }
            if (!rack) return;
            // Grade de encosto, com os cantos de cima redondos.
            float w = half + 0.03f, top = 1.03f;
            k.On(Dark, default, X, Y, Z).Pipe(0.016f, 0.08f, new Vector3(-w, 0.02f, z), new Vector3(-w, top, z), new Vector3(w, top, z), new Vector3(w, 0.02f, z));
            k.On(Dark, new Vector3(0, 0.5f, z), Z, Y, X).Plate(Mold.Rect(0.026f, 0.04f, 0.005f), -w, w, 0.002f, 1);
            for (int i = -3; i <= 3; i++) if (i != 0) k.On(Dark, new Vector3(i * w / 4, 0, z), X, Z, Y).Plate(Mold.Rect(0.014f, 0.024f, 0.003f), 0.5f, top, 0.001f, 1);
            foreach (int s in Sides) small.On(Bolt, new Vector3(s * (w - 0.04f), 0.5f, z + 0.013f), X, Y, Z).Bolt(0.02f, s);
        }

        /// <summary>Dois pares de braços curvos que apertam o bidão. Cada lado corre em dois veios.</summary>
        void Clamp(Link small)
        {
            float face = spec.face, centre = spec.load;
            foreach (int s in Sides)
            {
                Box(carriage, White, new Vector3(s * 0.2f, 0.46f, face - 0.03f), new Vector3(0.075f, 0.74f, 0.07f), 0.012f, 0.008f);
                foreach (float y in new[] { 0.12f, 0.8f }) small.On(Bolt, new Vector3(s * 0.2f, y, face + 0.005f), X, Y, Z).Bolt(0.03f, y);
                var arm = new Link("Braço", carriage.t);
                foreach (float y in new[] { 0.28f, 0.64f })
                {
                    // Chapa grossa que sai para o lado e dá a volta ao bidão.
                    var line = Mold.Bend(0.09f, 8, new Vector2(0.17f, face + 0.05f), new Vector2(0.31f, face + 0.07f), new Vector2(0.4f, face + 0.26f), new Vector2(0.325f, centre + 0.1f));
                    for (int i = 0; i < line.Count; i++) line[i] = new Vector2(line[i].x * s, line[i].y);
                    // O percurso sobe, por isso o molde fica deitado: y do contorno é z da empilhadora.
                    arm.On(White, new Vector3(0, y, 0), X, Z, Y).Sweep(Mold.Thick(line, 0.03f), new List<(Vector3, Vector3, float)> { (new Vector3(0, 0, -0.085f), X, 0), (new Vector3(0, 0, 0.085f), X, 0.17f) });
                    foreach (int e in Sides) arm.On(White, new Vector3(0, y + e * 0.055f, 0), X * s, Z, Y).Plate(Mold.Round(3, (0.17f, face + 0.06f, 0.01f), (0.3f, face + 0.08f, 0.02f), (0.385f, face + 0.26f, 0.02f), (0.3f, face + 0.2f, 0.06f), (0.17f, face + 0.12f, 0.01f)), -0.008f, 0.008f, 0.002f, 1);
                    arm.On(White, new Vector3(0, y, face + 0.04f), Z, Y, X * s).Turn(26, (0.11f, 0), (0.11f, 0.04f), (0.22f, 0.04f), (0.22f, 0));
                    arm.On(Roll, new Vector3(0, y, face + 0.04f), Z, Y, X * s).Turn(24, (-0.1f, 0), (-0.1f, 0.024f), (0.34f, 0.024f), (0.345f, 0.02f), (0.345f, 0));
                    // Borracha com riscas, do lado do bidão.
                    Vector3 p = new Vector3(s * 0.302f, y, centre + 0.01f);
                    arm.On(Rubber, p, Z, Y, X * s).Plate(Mold.Rect(0.2f, 0.19f, 0.02f, 4), -0.022f, 0.02f, 0.008f);
                    for (int i = -4; i <= 4; i++) arm.On(Rubber, p + Y * (i * 0.02f) - X * (s * 0.022f), Z, Y, X * s).Plate(Mold.Rect(0.18f, 0.009f, 0.003f, 1), -0.004f, 0.002f, 0.001f);
                    foreach (float z in new[] { -0.07f, 0.07f }) arm.On(Dark, p + new Vector3(0, 0, z), Z, Y, X * s).Turn(12, (0.02f, 0.012f), (0.022f, 0.011f), (0.022f, 0));
                }
                arm.On(Dark, new Vector3(s * 0.2f, 0.46f, face + 0.075f), X, Z, Y).Plate(Mold.Rect(0.05f, 0.05f, 0.01f), -0.26f, 0.26f, 0.003f, 1);
                arms.Add(arm);
            }
            foreach (float y in new[] { 0.1f, 0.46f, 0.82f }) Face(carriage, Dark, new Vector3(0, y, face - 0.075f), new Vector3(0.86f, 0.09f, 0.04f), 0.01f, 0.004f);
            foreach (float y in new[] { 0.28f, 0.64f }) carriage.On(Plastic, new Vector3(0, y, face + 0.04f), Z, Y, X).Turn(24, (-0.16f, 0), (-0.16f, 0.036f), (0.16f, 0.036f), (0.16f, 0));
            (hoseA, hoseB) = (new Hose("Mangueira", mast.t, Mats.Sample(Plastic), 0.013f, 1.2f, false), new Hose("Mangueira", mast.t, Mats.Sample(Plastic), 0.013f, 1.2f, false));
            Triangles += hoseA.Triangles * 2;
        }
    }
}
