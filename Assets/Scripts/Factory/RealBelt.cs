using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Tapete de tela lisa com o pormenor de um a sério (ver Conceitos/tapete-1-simples.jpg): calhas de chapa galvanizada
    /// dobrada e furada, rolo com chumaceira e esticador em cada ponta, e pés reguláveis. É feito de uma ponta à outra,
    /// com a tela fechada em volta dos rolos. Por agora só existe na zona de testes (Factory.exe -tapete-real).
    /// </summary>
    public sealed class RealBelt
    {
        const float T = BeltPath.Top, Half = 0.37f;
        /// <summary>Topo da tela, espessura dela e raio por fora na volta dos rolos.</summary>
        const float Skin = T - 0.002f, Thick = 0.007f, Wrap = 0.1f;
        /// <summary>Calha: face de fora, topo, fundo e espessura da chapa.</summary>
        const float Face = 0.44f, Top = T + 0.008f, Low = T - 0.206f, Sheet = 0.004f;
        const float Axis = Skin - Wrap;
        /// <summary>Numa ponta encostada a um cruzamento: raio da volta da tela e quanto ela entra na célula dele.</summary>
        const float Nip = 0.034f;
        public const float Reach = 0.108f;
        /// <summary>Unidades de tela que a textura cobre.</summary>
        const float Cover = 4;
        static readonly int[] Sides = { -1, 1 };

        struct Seg { public Vector3 at; public Conveyor.Path path; public float from, length; }

        readonly List<Seg> segs = new List<Seg>();
        readonly List<(Transform t, float r)> drums = new List<(Transform, float)>();
        readonly bool openStart, openEnd;
        readonly Material skin;
        readonly Mold galva = new Mold(), bolts = new Mold(), dark = new Mold(), cast = new Mold(), steel = new Mold(), rubber = new Mold();
        float loop, repeats, moved;
        int any;

        public readonly Transform t;
        public float Length { get; private set; }
        public int Triangles { get; private set; }

        /// <param name="cells">Células seguidas, pela ordem em que as peças andam.</param>
        /// <param name="openStart">O princípio encosta a um cruzamento: rolo fino entre as calhas, sem chumaceiras.</param>
        /// <param name="openEnd">O mesmo no fim.</param>
        public RealBelt(IReadOnlyList<Vector2Int> cells, Transform parent, bool openStart = false, bool openEnd = false)
        {
            (this.openStart, this.openEnd) = (openStart, openEnd);
            t = new GameObject("Tapete realista").transform;
            t.SetParent(parent, false);
            skin = Mats.Copy("RealBelt");
            Lay(cells);
            for (int i = 0; i < segs.Count; i++) Frame(i);
            Bed();
            if (openStart) Nose(0); else End(0);
            if (openEnd) Nose(1); else End(1);
            Skinned();
            foreach (var (name, mold) in new[] { ("RealGalva", galva), ("RealBolt", bolts), ("RealBed", dark), ("RealCast", cast), ("RealSteel", steel), ("RealRubber", rubber) })
            {
                mold.Show(name.Substring(4), t, Mats.Sample(name));
                Triangles += mold.Triangles;
            }
        }

        // ---------- Percurso ----------

        static int Way(Vector2Int d)
        {
            for (int i = 0; i < 4; i++) if (Dir.Cell(i) == d) return i;
            throw new System.ArgumentException("As células do tapete têm de ser vizinhas.");
        }

        /// <summary>Junta as células a direito num só troço; cada canto é um troço curvo.</summary>
        void Lay(IReadOnlyList<Vector2Int> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                int b = i + 1 < cells.Count ? Way(cells[i + 1] - cells[i]) : Way(cells[i] - cells[i - 1]);
                int a = i > 0 ? Way(cells[i] - cells[i - 1]) : b;
                var p = new Conveyor.Path(a, b);
                if (!p.curve && segs.Count > 0 && !segs[segs.Count - 1].path.curve)
                {
                    var last = segs[segs.Count - 1];
                    last.length++;
                    segs[segs.Count - 1] = last;
                }
                else segs.Add(new Seg { at = new Vector3(cells[i].x, 0, cells[i].y), path = p, from = Length, length = p.Length });
                Length += p.Length;
            }
            if (openStart)
            {
                var f = segs[0];
                At(f, 0, out _, out _, out var fwd);
                f.at -= fwd * Reach;
                f.length += Reach;
                segs[0] = f;
                for (int i = 1; i < segs.Count; i++) { var g = segs[i]; g.from += Reach; segs[i] = g; }
                Length += Reach;
            }
            if (openEnd)
            {
                var l = segs[segs.Count - 1];
                l.length += Reach;
                segs[segs.Count - 1] = l;
                Length += Reach;
            }
        }

        /// <summary>Sítio no chão por baixo da tela, a uma distância do princípio.</summary>
        public void At(float s, out Vector3 p, out Vector3 side, out Vector3 fwd)
        {
            int i = segs.Count - 1;
            while (i > 0 && s < segs[i].from) i--;
            At(segs[i], s, out p, out side, out fwd);
        }

        static void At(Seg g, float s, out Vector3 p, out Vector3 side, out Vector3 fwd)
        {
            g.path.At(g.path.curve ? (s - g.from) / g.length : s - g.from, out p, out side, out fwd);
            p += g.at;
        }

        /// <summary>Percurso às fatias, só com pontos a mais nas curvas.</summary>
        static List<(Vector3, Vector3, float)> Cuts(Seg g, float from, float to)
        {
            var l = new List<(Vector3, Vector3, float)>();
            int n = g.path.curve ? 14 : 1;
            for (int i = 0; i <= n; i++)
            {
                float s = Mathf.Lerp(from, to, i / (float)n);
                At(g, s, out var p, out var side, out _);
                l.Add((p, side, s));
            }
            return l;
        }

        float Turned() => any++ * 1.7f;

        // ---------- Estrutura ----------

        /// <summary>Chapa dobrada em C, com a aba de cima encostada à tela.</summary>
        static Vector2[] Rail(int side)
        {
            float x = Face - Sheet / 2, t = Top - Sheet / 2, b = Low + Sheet / 2;
            var line = Mold.Bend(0.009f, 4, new Vector2(0.379f, t - 0.012f), new Vector2(0.379f, t), new Vector2(x, t), new Vector2(x, b), new Vector2(0.4f, b), new Vector2(0.4f, b + 0.014f));
            var o = Mold.Thick(line, Sheet);
            for (int i = 0; i < o.Length; i++) o[i].x *= side;
            return o;
        }

        void Frame(int index)
        {
            var g = segs[index];
            bool first = index == 0, last = index == segs.Count - 1;
            // Nas pontas a calha acaba antes do rolo; entre troços fica a junta à vista.
            // Num cruzamento a calha vai até ao poste do canto.
            float from = g.from + (first ? openStart ? 0.054f : 0.2f : 0.0012f), to = g.from + g.length - (last ? openEnd ? 0.054f : 0.2f : 0.0012f);
            foreach (int s in Sides) galva.Sweep(Rail(s), Cuts(g, from, to), g.path.curve ? 99 : 0.1f);
            if (g.path.curve)
            {
                for (int i = 1; i < 4; i++) foreach (int s in Sides) if (s != g.path.inner || i == 2) BoltAt(g, g.from + g.length * i / 4, s, T - 0.12f, Face);
                return;
            }

            var legs = new List<float>();
            float a = g.from + (first ? openStart ? 0.62f : 0.42f : 0.3f), b = g.from + g.length - (last ? openEnd ? 0.62f : 0.42f : 0.3f);
            int spans = Mathf.Max(1, Mathf.CeilToInt((b - a) / 2.3f));
            if (b - a < 0.4f) legs.Add((a + b) / 2);
            else for (int i = 0; i <= spans; i++) legs.Add(Mathf.Lerp(a, b, i / (float)spans));
            foreach (float s in legs) Legs(g, s);

            bool Free(float s, float room)
            {
                foreach (float l in legs) if (Mathf.Abs(s - l) < 0.06f + room) return false;
                return s > from + (first ? 0.06f : 0.1f) + room && s < to - (last ? 0.06f : 0.1f) - room;
            }
            // Furos compridos em cima e parafusos a meio da chapa, desencontrados.
            var holes = new List<float>();
            for (float s = g.from + 0.17f; s < g.from + g.length; s += 0.34f) if (Free(s, 0.04f)) holes.Add(s);
            float bend = 0.009f + Sheet;
            foreach (int s in Sides)
            {
                At(g, from, out var p, out var side, out var fwd);
                galva.Axes(p + side * (s * Face), fwd, Vector3.up, side * s);
                var at = new List<Vector2>();
                foreach (float h in holes) at.Add(new Vector2(h - from, T - 0.052f));
                galva.Punched(0, to - from, Low + Sheet / 2 + 0.009f, Top - Sheet / 2 - 0.009f, Sheet, at, 0.017f, 0.0075f).Reset();
                for (float q = g.from + 0.34f; q < g.from + g.length; q += 0.34f) if (Free(q, 0.02f)) BoltAt(g, q, s, T - 0.122f, Face);
                if (!first) Splice(g, g.from, s);
                if (!last) Splice(g, g.from + g.length, s);
            }
        }

        void BoltAt(Seg g, float s, int side, float y, float x, float size = 0.021f)
        {
            At(g, s, out var p, out var right, out var fwd);
            bolts.Axes(p + right * (side * x) + Vector3.up * y, fwd, Vector3.up, right * side).Bolt(size, Turned()).Reset();
        }

        /// <summary>Chapa que une dois troços, com quatro parafusos.</summary>
        void Splice(Seg g, float s, int side)
        {
            At(g, s, out var p, out var right, out var fwd);
            // Só do lado deste troço: do outro a calha já vai em curva.
            float way = s > g.from ? -1 : 1;
            galva.Axes(p + right * (side * Face) + fwd * (way * 0.05f) + Vector3.up * (T - 0.1f), fwd, Vector3.up, right * side)
                .Plate(Mold.Rect(0.09f, 0.13f, 0.008f), 0, 0.005f, 0.0012f).Reset();
            foreach (float y in new[] { -0.14f, -0.06f }) BoltAt(g, s + way * 0.05f, side, T + y, Face + 0.005f, 0.018f);
        }

        /// <summary>Par de pés: chapa aparafusada à calha, tubo, sapata de borracha em varão roscado e travessa.</summary>
        void Legs(Seg g, float s)
        {
            At(g, s, out var p, out var right, out var fwd);
            var post = Mold.Rect(0.056f, 0.074f, 0.009f, 4);
            foreach (int e in Sides)
            {
                Vector3 side = right * e, at = p + side * (Face - 0.028f);
                galva.Axes(at, side, fwd, Vector3.up).Plate(post, 0.105f, Low, 0.001f).Plate(Mold.Rect(0.044f, 0.06f, 0.006f, 3), 0.078f, 0.12f, 0.001f);
                galva.Axes(p + side * Face, fwd, Vector3.up, side)
                    .Plate(Mold.Round(3, (-0.052f, 0.125f, 0.012f), (0.052f, 0.125f, 0.012f), (0.052f, T - 0.085f, 0.012f), (-0.052f, T - 0.085f, 0.012f)), 0, 0.005f, 0.0012f).Reset();
                foreach (float y in new[] { 0.155f, 0.205f }) BoltAt(g, s, e, y, Face + 0.005f);
                foreach (float x in Sides) BoltAt(g, s + x * 0.03f, e, T - 0.115f, Face + 0.005f, 0.018f);
                bolts.Axes(at, side, fwd, Vector3.up).Thread(0.026f, 0.09f, 0.0105f).Nut(0.034f, 0.03f, 0.013f, Turned()).Nut(0.062f, 0.03f, 0.014f, Turned())
                    .Turn(24, (0.02f, 0.034f), (0.026f, 0.034f), (0.034f, 0.02f), (0.034f, 0)).Reset();
                rubber.Axes(at, side, fwd, Vector3.up)
                    .Turn(28, (0, 0), (0, 0.047f), (0.003f, 0.05f), (0.013f, 0.05f), (0.02f, 0.046f), (0.023f, 0.037f), (0.023f, 0)).Reset();
            }
            // Travessa em U, com uma chapa em cada ponta.
            var u = Mold.Thick(Mold.Bend(0.006f, 3, new Vector2(-0.018f, 0.148f), new Vector2(-0.018f, 0.192f), new Vector2(0.018f, 0.192f), new Vector2(0.018f, 0.148f)), 0.0035f);
            float reach = Face - 0.057f;
            galva.Sweep(u, new List<(Vector3, Vector3, float)> { (p - right * reach, -fwd, 0), (p + right * reach, -fwd, reach * 2) });
        }

        /// <summary>Mesa de chapa onde a tela desliza, e um rolo por baixo, de vez em quando, para a volta.</summary>
        void Bed()
        {
            var bed = new[] { new Vector2(-0.376f, T - 0.016f), new Vector2(0.376f, T - 0.016f), new Vector2(0.376f, T - 0.012f), new Vector2(-0.376f, T - 0.012f) };
            for (int i = 0; i < segs.Count; i++)
            {
                var g = segs[i];
                dark.Sweep(bed, Cuts(g, g.from + (i == 0 ? (openStart ? Nip : Wrap) * 1.1f : 0), g.from + g.length - (i == segs.Count - 1 ? (openEnd ? Nip : Wrap) * 1.1f : 0)));
                if (g.path.curve) continue;
                for (float s = g.from + 0.9f; s < g.from + g.length - 0.5f; s += 1.4f)
                {
                    At(g, s, out var p, out var right, out var fwd);
                    steel.Axes(p + Vector3.up * (Skin - Wrap * 2 - 0.02f), fwd, Vector3.up, right)
                        .Turn(14, (-0.43f, 0), (-0.43f, 0.007f), (-0.385f, 0.007f), (-0.385f, 0.018f), (-0.383f, 0.02f), (0.383f, 0.02f), (0.385f, 0.018f), (0.385f, 0.007f), (0.43f, 0.007f), (0.43f, 0)).Reset();
                }
            }
        }

        // ---------- Pontas ----------

        /// <summary>Ponta encostada a um cruzamento: um rolo fino que acaba nos postes dos cantos, e outro que segura a volta em baixo.</summary>
        void Nose(int which)
        {
            float r = Nip - Thick;
            At(which == 0 ? Nip : Length - Nip, out var p, out var right, out _);
            var roll = new Mold();
            roll.Turn(28, (-0.392f, 0), (-0.392f, 0.009f), (-0.3755f, 0.009f), (-0.3755f, r - 0.002f), (-0.3735f, r), (0.3735f, r), (0.3755f, r - 0.002f), (0.3755f, 0.009f), (0.392f, 0.009f), (0.392f, 0));
            var drum = roll.Show("Rolo", t, Mats.Sample("RealSteel")).transform;
            drum.localPosition = p + Vector3.up * (Skin - Nip);
            drum.localRotation = Quaternion.LookRotation(right, Vector3.up);
            drums.Add((drum, r));
            Triangles += roll.Triangles;
            At(which == 0 ? Snub : Length - Snub, out p, out right, out var fwd);
            steel.Axes(p + Vector3.up * (Skin - Wrap * 2 + Thick + 0.014f), fwd, Vector3.up, right)
                .Turn(14, (-0.43f, 0), (-0.43f, 0.006f), (-0.385f, 0.006f), (-0.385f, 0.014f), (0.385f, 0.014f), (0.385f, 0.006f), (0.43f, 0.006f), (0.43f, 0)).Reset();
        }

        /// <summary>Onde a tela de baixo começa a subir para o rolo fino.</summary>
        const float Snub = 0.34f;

        /// <summary>Rolo da ponta, chapas que o seguram, chumaceiras e esticadores. which = 0 no princípio, 1 no fim.</summary>
        void End(int which)
        {
            float s = which == 0 ? Wrap : Length - Wrap;
            At(s, out var p, out var right, out var fwd);
            Vector3 outward = which == 0 ? -fwd : fwd, c = p + Vector3.up * Axis;

            var roll = new Mold();
            float r = Wrap - Thick;
            // Tampas metidas para dentro, com o cubo soldado ao veio. O meio é um pouco mais grosso, para centrar a tela.
            roll.Turn(40, (-0.499f, 0), (-0.499f, 0.0165f), (-0.497f, 0.0185f), (-0.394f, 0.0185f), (-0.394f, 0.034f), (-0.386f, 0.036f), (-0.386f, r - 0.012f), (-0.4f, r - 0.011f), (-0.4f, r - 0.003f), (-0.398f, r - 0.001f),
                (-0.1f, r), (0.1f, r), (0.398f, r - 0.001f), (0.4f, r - 0.003f), (0.4f, r - 0.011f), (0.386f, r - 0.012f), (0.386f, 0.036f), (0.394f, 0.034f), (0.394f, 0.0185f), (0.497f, 0.0185f), (0.499f, 0.0165f), (0.499f, 0));
            // Chaveta na ponta do veio: por ela vê-se o rolo rodar.
            roll.Axes(new Vector3(0, 0.0165f, -0.4925f), Vector3.right, Vector3.forward, Vector3.up).Plate(Mold.Rect(0.007f, 0.011f, 0.003f), 0, 0.005f, 0.0008f);
            roll.Axes(new Vector3(0, 0.0165f, 0.4925f), Vector3.right, Vector3.forward, Vector3.up).Plate(Mold.Rect(0.007f, 0.011f, 0.003f), 0, 0.005f, 0.0008f).Reset();
            var drum = roll.Show("Rolo", t, Mats.Sample("RealSteel")).transform;
            drum.localPosition = c;
            drum.localRotation = Quaternion.LookRotation(right, Vector3.up);
            drums.Add((drum, r));
            Triangles += roll.Triangles;

            foreach (int e in Sides)
            {
                Vector3 side = right * e;
                // Chapa da ponta, mais grossa, com a frente redonda.
                galva.Axes(p + side * (Face - 0.002f), outward, Vector3.up, side)
                    .Plate(Mold.Round(8, (-0.135f, Low, 0.006f), (0.078f, Low, 0.02f), (0.078f, Top, 0.075f), (-0.135f, Top, 0.006f)), 0, 0.006f, 0.0014f);
                Vector3 wall = p + side * (Face + 0.004f);
                foreach (var (x, y) in new[] { (-0.112f, Top - 0.03f), (-0.112f, Low + 0.03f), (-0.112f, Axis + 0.025f), (0.03f, Top - 0.024f) })
                    bolts.Axes(wall + outward * x + Vector3.up * y, outward, Vector3.up, side).Bolt(0.018f, Turned());

                // Chumaceira de ferro fundido, pousada numa cantoneira.
                const float foot = 0.058f, wide = 0.036f;
                Vector3 b = wall + Vector3.up * Axis;
                cast.Axes(b, outward, Vector3.up, side)
                    .Plate(Mold.Round(3, (-0.08f, -foot, 0.003f), (0.08f, -foot, 0.003f), (0.08f, -foot + 0.02f, 0.008f), (-0.08f, -foot + 0.02f, 0.008f)), 0, wide - 0.001f, 0.003f, 1)
                    .Plate(Mold.Round(8, (-0.052f, -foot + 0.012f, 0), (0.052f, -foot + 0.012f, 0), (0.044f, 0.044f, 0.04f), (-0.044f, 0.044f, 0.04f)), 0, wide, 0.004f, 1)
                    .Turn(32, (wide - 0.001f, 0.037f), (wide + 0.003f, 0.036f), (wide + 0.003f, 0.029f), (wide - 0.003f, 0.029f));
                rubber.Axes(b, outward, Vector3.up, side).Turn(32, (wide - 0.002f, 0.029f), (wide + 0.0005f, 0.029f), (wide + 0.0005f, 0.0235f));
                steel.Axes(b, outward, Vector3.up, side).Turn(32, (wide - 0.002f, 0.0238f), (wide + 0.006f, 0.0238f), (wide + 0.0072f, 0.0226f), (wide + 0.0072f, 0.018f));
                bolts.Axes(b + new Vector3(0, 0.044f, 0) + side * 0.02f, outward, side, Vector3.up).Turn(10, (-0.002f, 0.0045f), (0.005f, 0.0045f), (0.006f, 0.003f), (0.011f, 0.0036f), (0.013f, 0.002f), (0.013f, 0));
                foreach (int x in Sides)
                    bolts.Axes(b + outward * (x * 0.064f) + Vector3.up * (0.02f - foot) + side * 0.019f, outward, side, Vector3.up).Bolt(0.02f, Turned()).Thread(0.012f, 0.021f, 0.0055f);
                var corner = Mold.Thick(Mold.Bend(0.005f, 3, new Vector2(0.002f, -foot - 0.04f), new Vector2(0.002f, -foot - 0.003f), new Vector2(0.042f, -foot - 0.003f)), 0.006f);
                galva.Reset().Sweep(corner, new List<(Vector3, Vector3, float)> { (b - outward * 0.094f, side, 0), (b + outward * 0.094f, side, 0.188f) });

                // Esticador: varão roscado que empurra a chumaceira, preso a um batente na calha.
                Vector3 pull = b - outward * 0.078f + Vector3.up * (0.01f - foot) + side * 0.02f;
                bolts.Axes(pull, side, Vector3.up, -outward).Thread(-0.004f, 0.11f, 0.0065f).Nut(0.058f, 0.02f, 0.01f, Turned()).Nut(0.076f, 0.02f, 0.01f, Turned());
                galva.Axes(pull - outward * 0.0685f, side, Vector3.up, -outward).Plate(Mold.Round(3, (-0.02f, -0.02f, 0.003f), (0.018f, -0.02f, 0.01f), (0.018f, 0.02f, 0.01f), (-0.02f, 0.02f, 0.003f)), 0, 0.0065f, 0.001f);
                foreach (var m in new[] { galva, bolts, cast, rubber, steel }) m.Reset();
            }
        }

        // ---------- Tela ----------

        /// <summary>Tela fechada: por cima, à volta do rolo do fim, por baixo até ao princípio e outra vez para cima.</summary>
        void Skinned()
        {
            var cuts = new List<(Vector3 p, Vector3 side, Vector3 n)>();
            void Run(bool back)
            {
                for (int i = 0; i < segs.Count; i++)
                {
                    var g = segs[back ? segs.Count - 1 - i : i];
                    float a = Mathf.Max(g.from, openStart ? back ? Snub : Nip : Wrap), b = Mathf.Min(g.from + g.length, Length - (openEnd ? back ? Snub : Nip : Wrap));
                    var l = Cuts(g, back ? b : a, back ? a : b);
                    for (int k = i == 0 ? 0 : 1; k < l.Count; k++) cuts.Add((l[k].Item1 + Vector3.up * (back ? Skin - Wrap * 2 : Skin), l[k].Item2, back ? Vector3.down : Vector3.up));
                }
            }
            void Around(bool start, bool open)
            {
                float r = open ? Nip : Wrap, up = start ? -1 : 1;
                At(start ? r : Length - r, out var p, out var side, out var fwd);
                int steps = open ? 14 : 24;
                for (int i = start && open ? 0 : 1; i <= steps; i++)
                {
                    float a = Mathf.PI * i / steps;
                    Vector3 d = (Vector3.up * Mathf.Cos(a) + fwd * Mathf.Sin(a)) * up;
                    if (i < steps || start || open) cuts.Add((p + Vector3.up * (Skin - r) + d * r, side, d));
                }
            }
            Run(false);
            Around(false, openEnd);
            Run(true);
            Around(true, openStart);

            for (int i = 1; i < cuts.Count; i++) loop += (cuts[i].p - cuts[i - 1].p).magnitude;
            repeats = Mathf.Max(1, Mathf.Round(loop / Cover));
            var m = new Mold();
            float s0 = 0;
            for (int i = 0; i < cuts.Count; i++)
            {
                var (p, side, n) = cuts[i];
                if (i > 0) s0 += (p - cuts[i - 1].p).magnitude;
                float v = s0 / loop * repeats;
                Vector3 l = p - side * Half, r = p + side * Half, d = -n * Thick;
                int x = m.Put(l, n, new Vector2(0, v));
                m.Put(r, n, new Vector2(1, v));
                m.Put(l, -side, new Vector2(0, v));
                m.Put(l + d, -side, new Vector2(0.01f, v));
                m.Put(r, side, new Vector2(1, v));
                m.Put(r + d, side, new Vector2(0.99f, v));
                if (i == 0) continue;
                for (int k = 0; k < 6; k += 2) m.Quad(x - 6 + k, x + k, x + k + 1, x - 5 + k);
            }
            m.Show("Tela", t, skin);
            Triangles += m.Triangles;
        }

        /// <summary>Faz andar a tela e os rolos.</summary>
        public void Move(float distance)
        {
            moved = Mathf.Repeat(moved + distance, loop);
            skin.SetTextureOffset("_BaseMap", new Vector2(0, -moved / loop * repeats));
            foreach (var (d, r) in drums) d.localRotation *= Quaternion.Euler(0, 0, distance / r * Mathf.Rad2Deg);
        }

        public void Destroy()
        {
            Object.Destroy(skin);
            Kit.DestroyTree(t.gameObject);
        }
    }
}
