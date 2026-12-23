using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Tapetes sem tela: rolos de aço entre calhas azuis e rodinhas cor de laranja em eixos finos (ver Conceitos/tapete-3 e 4).
    /// Os rolos de cada bocado são uma só malha. O que roda é a textura à volta deles, no shader, e cada um pode estar parado ou a andar.
    /// </summary>
    public sealed partial class RealBelt
    {
        /// <summary>Raio dos rolos e das rodinhas, e meio comprimento de um rolo.</summary>
        const float Barrel = 0.052f, Tube = 0.392f;

        void Rolling()
        {
            foreach (var g in segs)
                if (kind == ConveyorKind.Roldanas) Wheels(g);
                else if (g.path.curve) Cones(g);
                else Tubes(g);
        }

        /// <param name="name">Cada largura tem os seus: já vêm feitos com o comprimento certo.</param>
        /// <param name="s">Onde está, para se saber que peças tem em cima.</param>
        /// <param name="lane">A faixa, contada da esquerda, ou -1 se vai de um lado ao outro.</param>
        void Roller(Set to, string name, System.Action<Mold, bool> make, Vector3 at, Vector3 x, Vector3 y, Vector3 z, float s, int lane)
        {
            // O número do rolo vai na textura, em voltas inteiras: não a muda, e o shader lê-o de lá.
            var slot = new Vector2(2 * to.Roll(s, lane), 0);
            var k = Plain(name + " " + wide, s => { make(s.spin, true); make(s.spinFar, false); });
            to.spin.Stamp(k.spin, at, x, y, z, slot);
            to.spinFar.Stamp(k.spinFar, at, x, y, z, slot);
        }

        /// <summary>Um rolo à volta de Z, com um raio em cada ponta.</summary>
        static void Cylinder(Mold m, bool near, float half, float left, float right)
        {
            if (!near) { m.Spun(8, (-half, left, 0.04f), (half, right, 0.96f)); return; }
            m.Spun(16, (-half + 0.005f, 0.008f, 0), (-half + 0.005f, left - 0.008f, 0.02f), (-half, left - 0.003f, 0.034f), (-half + 0.003f, left, 0.038f),
                (half - 0.003f, right, 0.962f), (half, right - 0.003f, 0.966f), (half - 0.005f, right - 0.008f, 0.98f), (half - 0.005f, 0.008f, 1));
        }

        /// <summary>Ponta do veio, do rolo à calha, com a porca por dentro.</summary>
        static void Stub(Set k)
        {
            k.steel.Turn(8, (0.38f, 0.0085f), (Face - 0.004f, 0.0085f));
            k.bolts.Plate(Mold.Hex(0.026f, 0.3f), Tube + 0.0035f, Tube + 0.0115f);
        }

        void Tubes(Seg g)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(g.length * 7));
            for (int i = 0; i < n; i++)
            {
                float s = g.from + g.length * (i + 0.5f) / n;
                At(g, s, out var p, out var right, out var fwd);
                var near = Near(s);
                Vector3 c = p + Vector3.up * (T - Barrel);
                // Num tapete largo cada faixa tem o seu rolo no mesmo veio: uma pode estar parada e a do lado a andar.
                for (int k = 0; k < wide; k++)
                {
                    float a = k == 0 ? -Tube - more : k - wide / 2f + 0.006f, b = k == wide - 1 ? Tube + more : k + 1 - wide / 2f - 0.006f, half = (b - a) / 2;
                    Roller(near, "rolo " + half.ToString("0.000"), (m, d) => Cylinder(m, d, half, Barrel, Barrel), c + right * ((a + b) / 2), fwd, Vector3.up, right, s, k);
                }
                foreach (int e in Sides) Stamp(near, Piece("veio", Stub), c, fwd, Vector3.up, right * e);
            }
        }

        /// <summary>Curva: rolos cónicos de lado a lado e, entre eles, rolos curtos só na metade de fora.</summary>
        void Cones(Seg g)
        {
            const float thin = 0.014f, thick = 0.054f, shortIn = 0.0315f, shortFrom = 0.025f;
            const int full = 5;
            float reach = Tube + more;
            // O raio cresce com a distância ao centro da curva.
            float Fat(float x) => Mathf.Lerp(thin, thick, (x + reach) / (2 * reach));
            int o = -g.path.inner;
            void One(float s, float from, float to, float a, float b, float with)
            {
                At(g, s, out var p, out var right, out var fwd);
                var near = Near(s);
                // O eixo inclina-se para o cimo ficar plano: de from (dentro, raio a) a to (fora, raio b).
                Vector3 q0 = p + right * (o * from) + Vector3.up * (T - a), q1 = p + right * (o * to) + Vector3.up * (T - b), z = (q1 - q0).normalized;
                float half = (q1 - q0).magnitude / 2;
                Roller(near, from <= -reach ? "rolo cónico" : "rolo curto " + from.ToString("0.00"), (m, d) => Cylinder(m, d, half, a, b), (q0 + q1) / 2, fwd, Vector3.Cross(fwd, z) * o, z, with, -1);
                foreach (int e in Sides)
                {
                    if (from > -reach && e != o) continue;
                    float r = e == o ? b : a;
                    Stamp(near, Piece("veio", Stub), p + Vector3.up * (T - r), fwd, Vector3.up, right * e);
                    BoltAt(g, s, e, T - Mathf.Max(r, 0.026f), Face, 0.017f);
                }
            }
            // Os rolos curtos rodam com o comprido que está antes deles.
            float Full(int i) => g.from + g.length * (i + 0.5f) / full;
            for (int i = 0; i < full; i++) One(Full(i), -reach, reach, thin, thick, Full(i));
            if (wide == 1) for (int i = 1; i < full; i++) One(g.from + g.length * i / full, shortFrom, reach, shortIn, thick, Full(i - 1));
            else
            {
                // Numa curva larga há mais filas de rolos curtos, cada uma a começar mais para fora.
                float first = 0.56f - 0.5f * wide, second = 1.06f - 0.5f * wide;
                for (int i = 1; i < full; i++) One(g.from + g.length * i / full, first, reach, Fat(first), thick, Full(i - 1));
                for (int i = 0; i < full * 2; i++) One(g.from + g.length * (i + 0.5f) / (full * 2), second, reach, Fat(second), thick, Full(i / 2));
                galva.Sweep(Offset(Mold.Rect(0.014f, 0.07f, 0.002f, 1), o * (second - 0.017f), T - 0.112f), Cuts(g, g.from, g.from + g.length), 99, 1);
            }
            // Barra a meio, que segura os rolos curtos.
            galva.Sweep(Offset(Mold.Rect(0.014f, 0.07f, 0.002f, 1), o * (wide == 1 ? 0.008f : 0.543f - 0.5f * wide), T - 0.112f), Cuts(g, g.from, g.from + g.length), 99, 1);
        }

        /// <summary>Eixos com quatro rodinhas, desencontradas de um para o outro.</summary>
        void Wheels(Seg g)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(g.length * 6));
            if (g.path.curve) n = 6 * wide;
            var at = WheelsAt(wide);
            for (int i = 0; i < n; i++)
            {
                float s = g.from + g.length * (i + 0.5f) / n;
                At(g, s, out var p, out var right, out var fwd);
                var near = Near(s);
                Vector3 c = p + Vector3.up * (T - Barrel);
                int way = i % 2 == 0 ? 1 : -1;
                for (int k = 0; k < wide; k++)
                {
                    var mine = System.Array.FindAll(at, x => Mathf.Clamp(Mathf.FloorToInt(x * way + wide / 2f), 0, wide - 1) == k);
                    Roller(near, "rodinhas " + k + way, (m, d) => Four(m, d, mine), c, fwd, Vector3.up, right * way, s, k);
                }
                Stamp(near, Plain("eixo " + wide, k => Spindle(k, at, Face + more)), c, fwd, Vector3.up, right * way);
                // Porcas lisas: são doze por célula.
                foreach (int e in Sides) Near(s).bolts.Stamp(Plain("porca do eixo", k => k.bolts.Turn(10, (0.002f, 0.0155f), (0.0025f, 0.0105f)).Plate(Mold.Hex(0.02f, 0.5f), 0.002f, 0.011f).Turn(6, (0.011f, 0.0055f), (0.016f, 0.0055f), (0.016f, 0))).bolts, c + right * (e * (Face + more)), fwd, Vector3.up, right * e);
            }
        }

        /// <summary>Onde ficam as rodinhas de um eixo: quatro por célula de largura, e mais as que cabem entre duas células.</summary>
        static float[] WheelsAt(int wide)
        {
            float half = 0.3f + (wide - 1) / 2f;
            var at = new float[Mathf.FloorToInt((2 * half - 0.045f) / 0.185f + 0.01f) + 1];
            for (int i = 0; i < at.Length; i++) at[i] = i * 0.185f - half;
            return at;
        }

        static void Four(Mold m, bool near, float[] at)
        {
            const float w = 0.0235f, r = Barrel;
            foreach (float x in at)
                if (near) m.Spun(14, (x - w, 0.0085f, 0), (x - w, r - 0.007f, 0.28f), (x - w + 0.007f, r, 0.32f), (x + w - 0.007f, r, 0.68f), (x + w, r - 0.007f, 0.72f), (x + w, 0.0085f, 1));
                else m.Spun(7, (x - w, 0.011f, 0.1f), (x - w, r, 0.3f), (x + w, r, 0.7f), (x + w, 0.011f, 0.9f));
        }

        /// <summary>Eixo fino com casquilhos entre as rodas.</summary>
        static void Spindle(Set k, float[] at, float face)
        {
            var line = new List<(float, float)> { (-face, 0.0085f) };
            foreach (float x in at) line.AddRange(new[] { (x - 0.043f, 0.0085f), (x - 0.043f, 0.0155f), (x + 0.043f, 0.0155f), (x + 0.043f, 0.0085f) });
            line.Add((face, 0.0085f));
            k.steel.Turn(8, line.ToArray());
            foreach (int s in Sides) k.bolts.Axes(default, Vector3.right, Vector3.up, Vector3.forward * s).Plate(Mold.Hex(0.026f, 0.4f), face - 0.02f, face - 0.006f).Reset();
            k.far.Turn(3, (-face, 0.01f), (face, 0.01f));
        }

        // ---------- Estrutura ----------

        /// <summary>Perna de tubo quadrado por baixo da calha, com sapata redonda em varão roscado.</summary>
        static void Tubular(Set k, float wide)
        {
            Vector3 x = Vector3.right, up = Vector3.up, z = Vector3.forward, at = z * (Face - wide / 2 - 0.002f);
            k.galva.Axes(at, z, x, up).Plate(Mold.Rect(wide, wide, 0.008f, 2), 0.1f, Low + 0.002f, 0.001f, 1)
                .Plate(Mold.Rect(wide + 0.016f, wide + 0.05f, 0.006f, 1), Low - 0.007f, Low + 0.001f, 0.001f, 1);
            k.bolts.Axes(at, z, x, up).Thread(0.026f, 0.102f, 0.0125f, 0.0085f).Nut(0.088f, 0.036f, 0.012f, 1.7f).Nut(0.036f, 0.036f, 0.014f, 3.4f);
            k.rubber.Axes(at, z, x, up).Turn(22, (0, 0.05f), (0.003f, 0.054f), (0.014f, 0.054f), (0.022f, 0.048f), (0.026f, 0.03f), (0.037f, 0.026f), (0.037f, 0));
            k.far.Axes(at, z, x, up).Plate(Mold.Rect(wide, wide, 0.008f, 1), 0, Low);
            foreach (var m in new[] { k.galva, k.bolts, k.rubber, k.far }) m.Reset();
        }

        /// <summary>Travessa de tubo de uma perna à outra.</summary>
        static void Tie(Set k, float y, float tall)
        {
            foreach (var m in new[] { k.galva, k.far }) m.Axes(Vector3.up * y, Vector3.right, Vector3.up, Vector3.forward).Plate(Mold.Rect(0.034f, tall, 0.005f, 1), 0.05f - Face, Face - 0.05f, 0.0008f, 1).Reset();
        }

        /// <summary>Travessa inclinada da perna à calha, só nas roldanas.</summary>
        static void Strut(Set k)
        {
            Vector3 a = new Vector3(0.012f, 0.14f, Face - 0.03f), b = new Vector3(0.115f, Low + 0.012f, Face - 0.03f), d = (b - a).normalized;
            foreach (var m in new[] { k.galva, k.far }) m.Axes(a, Vector3.Cross(d, Vector3.forward), Vector3.forward, d).Plate(Mold.Rect(0.02f, 0.006f, 0.001f, 1), 0, (b - a).magnitude, 0.0006f, 1).Reset();
        }

        /// <summary>O lado Z de uma ponta sem rolo grande: a calha acaba numa chapa, com dois parafusos grossos.</summary>
        static void ClosedEnd(Set k)
        {
            Vector3 x = Vector3.right, up = Vector3.up, z = Vector3.forward;
            foreach (var m in new[] { k.galva, k.far })
                m.Axes(x * (Wrap - 0.006f), z, up, x).Plate(Mold.Round(1, (0.392f, Low, 0.003f), (Face + 0.004f, Low, 0.003f), (Face + 0.004f, Top + 0.001f, 0.003f), (0.392f, Top + 0.001f, 0.003f)), -0.004f, 0.004f, 0.001f, 1).Reset();
            foreach (float y in new[] { Top - 0.045f, Low + 0.05f })
            {
                Vector3 c = z * Face + up * y + x * 0.045f;
                k.steel.Axes(c, x, up, z).Turn(18, (0, 0.023f), (0.003f, 0.023f), (0.0035f, 0.022f), (0.0035f, 0));
                k.bolts.Axes(c + z * 0.0035f, x, up, z).Plate(Mold.Hex(0.027f, y * 9), 0, 0.014f, 0.0018f, 1).Turn(12, (0.013f, 0.0075f), (0.02f, 0.0075f), (0.021f, 0.0065f), (0.021f, 0));
            }
            foreach (float y in new[] { Top - 0.07f, Low + 0.03f }) k.bolts.Axes(z * 0.416f + up * y + x * (Wrap - 0.002f), z, up, x).Bolt(0.017f, y * 5);
            k.steel.Reset();
            k.bolts.Reset();
        }

        /// <summary>Proteção da corrente que faz andar os rolos: uma caixa azul ao comprido da calha, com uma ponta redonda.</summary>
        void Guard(Seg g, float from, float to)
        {
            float mid = (from + to) / 2, half = (to - from) / 2;
            At(g, mid, out var p, out var right, out var fwd);
            float y0 = T - 0.135f, y1 = T - 0.028f;
            galva.Axes(p + right * (Face + more), fwd, Vector3.up, right)
                .Plate(Mold.Round(6, (-half, y0, 0.006f), (half, y0, 0.04f), (half, y1, 0.05f), (-half, y1, 0.006f)), 0.001f, 0.026f, 0.0035f, 1)
                .Plate(Mold.Round(2, (-half + 0.02f, y0 + 0.02f, 0.004f), (half - 0.15f, y0 + 0.02f, 0.004f), (half - 0.15f, y1 - 0.02f, 0.004f), (-half + 0.02f, y1 - 0.02f, 0.004f)), 0.025f, 0.028f, 0.0015f, 1).Reset();
            int n = Mathf.Max(2, Mathf.RoundToInt((to - from - 0.2f) / 0.45f) + 1);
            for (int i = 0; i < n; i++)
            {
                float s = Mathf.Lerp(from + 0.03f, to - 0.12f, i / (n - 1f));
                foreach (float y in new[] { y0 + 0.011f, y1 - 0.011f }) BoltAt(g, s, 1, y, Face + 0.026f, 0.013f);
            }
        }
    }
}
