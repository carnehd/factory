using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O que segura um tapete fora do chão: pórticos com dois postes, travessa por baixo das calhas, esquadros e chapas aparafusadas ao
    /// chão. Quanto mais alto, mais grossos os postes e mais larga a base: duas alturas ou mais levam escoras para os lados, e travessas em
    /// diagonal entre os pórticos. O que estorvasse outro tapete ou uma máquina não se põe. Os postes ficam sempre nos cantos das células, na folga entre dois tapetes: assim não tocam em nada do que passa por baixo.
    /// Leva também as chapas que unem uma subida ao tapete plano, em cada dobra.
    /// </summary>
    public sealed class RealStand
    {
        const float T = BeltPath.Top, Under = 0.206f, Face = 0.44f;
        static readonly int[] Sides = { -1, 1 };

        /// <summary>Um pórtico: o meio da linha entre duas células, à altura do chão do tapete, a direção em que ele anda e quanto sobe por metro.</summary>
        /// <remarks>across e along: os andares (um bit por altura de tapete) sem nada por baixo, neste pórtico e daqui ao seguinte. left e right: cabe uma escora desse lado.</remarks>
        public struct Gate
        {
            public Vector3 at;
            public int dir, across, along;
            public float slope;
            public bool left, right;
            /// <summary>Já o fez a parte do tapete que encosta aqui.</summary>
            public bool shared;
        }
        /// <summary>Uma dobra: o mesmo sítio, e a inclinação antes e depois.</summary>
        public struct Fold { public Vector3 at; public int dir; public float before, after; }

        public readonly Transform t;
        public int Triangles { get; }

        /// <param name="ground">A altura do chão deste piso. Não se tira da altura do tapete: a terceira já passa a do andar de cima.</param>
        public RealStand(Transform parent, List<Gate> gates, List<Fold> folds, ConveyorKind kind, int wide, float ground)
        {
            var home = gates.Count > 0 ? gates[0].at : folds[0].at;
            home.y = ground;
            var k = new RealSaw.Link("Pernas altas", parent);
            t = k.t;
            t.localPosition = home;
            string metal = RealBelt.Frames(kind);
            for (int i = 0; i < gates.Count; i++)
            {
                if (!gates[i].shared) Post(k, metal, gates[i], gates[i].at - home, wide);
                if (i + 1 < gates.Count && gates[i].along != 0) Brace(k, metal, gates[i], gates[i].at - home, gates[i + 1].at - home, wide);
            }
            foreach (var f in folds) Join(k, metal, f, f.at - home, wide);
            Triangles = k.Show();
            var all = new List<Renderer>();
            var big = new List<Renderer>();
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
            {
                bool small = r.name == "Bolt";
                if (small) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                all.Add(r);
                if (!small) big.Add(r);
            }
            RealBelt.Swap(t.gameObject.AddComponent<LODGroup>(), all.ToArray(), big.ToArray());
        }

        /// <summary>Grossura do poste e tamanho da chapa do pé, conforme a altura do tapete.</summary>
        static float Tube(float high) => Mathf.Lerp(0.046f, 0.066f, Mathf.InverseLerp(1, 2.85f, high));
        /// <summary>Quanto a base alarga para cada lado. Um tapete à primeira altura é mais largo do que alto, e não precisa.</summary>
        public static float Spread(float high) => high < 1.2f ? 0 : Mathf.Lerp(0.28f, 0.46f, Mathf.InverseLerp(1.2f, 2.85f, high));
        static float Beam(float y, float slope) => y + T - Under * Mathf.Sqrt(1 + slope * slope) - Mathf.Abs(slope) * 0.02f;
        /// <summary>A travessa por baixo da altura j; a zero é a de junto ao chão.</summary>
        static float TieAt(int j) => j == 0 ? 0.12f : j * FactoryGrid.DeckHeight + T - Under - 0.03f;

        /// <summary>Uma barra de um ponto ao outro, achatada para o lado n.</summary>
        static void Bar(RealSaw.Link k, string metal, Vector3 a, Vector3 b, Vector3 n, float wide, float thick)
        {
            var d = (b - a).normalized;
            k.On(metal, (a + b) / 2, d, Vector3.Cross(n, d), n).Plate(Mold.Rect((b - a).magnitude, wide, 0.004f, 1), -thick / 2, thick / 2, 0.001f, 1);
        }

        /// <param name="p">A altura conta-se a partir do chão do piso.</param>
        static void Post(RealSaw.Link k, string metal, Gate g, Vector3 p, int wide)
        {
            Vector3 fwd = Dir.World(g.dir), side = Dir.World(g.dir + 1), up = Vector3.up, floor = new Vector3(p.x, 0, p.z);
            float half = wide / 2f, more = (wide - 1) / 2f, tall = p.y + T, low = Beam(p.y, g.slope), beam = 0.05f, tube = Tube(p.y), spread = Spread(p.y);
            // Só com o chão livre por baixo é que a chapa do pé pode crescer para dentro.
            float plate = (g.across & 1) != 0 ? Mathf.Lerp(0.12f, 0.17f, Mathf.InverseLerp(1, 2.85f, p.y)) : 0.108f;
            void Tie(float y, float high) => k.On(metal, floor + up * y, fwd, up, side).Plate(Mold.Rect(0.034f, high, 0.004f, 1), tube / 2 - half, half - tube / 2, 0.001f, 1);
            // A travessa onde assentam as calhas.
            Tie(low - beam / 2, beam);
            foreach (int s in Sides)
            {
                var foot = floor + side * (s * half);
                k.On(metal, foot, side, fwd, up).Plate(Mold.Rect(tube, tube, 0.006f, 2), 0.01f, tall - 0.05f, 0.002f, 1)
                    .Plate(Mold.Rect(plate, plate, 0.008f, 1), 0, 0.01f, 0.0015f, 1);
                foreach (int a in Sides) k.On("RealBolt", foot + (side + fwd * a) * ((plate / 2 - 0.018f) * a) + up * 0.01f, side, fwd, up).Bolt(0.014f, a + s);
                // Calço entre o poste e a calha, com um parafuso que atravessa os dois.
                float gap = half - tube / 2 - (Face + more);
                if (gap > 0.004f) k.On(metal, foot - side * (s * (tube / 2 + gap / 2)) + up * (tall - 0.11f), side, up, fwd).Plate(Mold.Rect(gap, 0.07f, 0.003f), -0.02f, 0.02f, 0.001f, 1);
                k.On("RealBolt", foot + side * (s * tube / 2) + up * (tall - 0.11f), fwd, up, side * s).Bolt(0.018f, s);
                if (low < 0.5f) continue;
                // Esquadro do poste para a travessa.
                Bar(k, metal, foot - side * (s * tube / 2) + up * (low - beam - 0.12f), foot - side * (s * (tube / 2 + 0.12f)) + up * (low - beam), fwd, 0.03f, 0.008f);
                if (spread == 0 || !(s < 0 ? g.left : g.right)) continue;

                // Escora: do poste até um pé mais afastado, com uma barra rente ao chão a prendê-los.
                var far = foot + side * (s * spread);
                Bar(k, metal, foot + side * (s * tube / 2) + up * (low * 0.56f), far + up * 0.014f, fwd, 0.044f, 0.034f);
                Bar(k, metal, foot + side * (s * tube / 2) + up * 0.05f, far - side * (s * 0.012f) + up * 0.05f, fwd, 0.034f, 0.034f);
                k.On(metal, far, side, fwd, up).Plate(Mold.Rect(0.11f, 0.13f, 0.008f, 1), 0, 0.01f, 0.0015f, 1);
                foreach (int a in Sides) k.On("RealBolt", far + (side * s * 0.036f + fwd * a * 0.046f) + up * 0.01f, side, fwd, up).Bolt(0.014f, a);
                k.On(metal, foot + side * (s * (tube / 2 + 0.003f)) + up * (low * 0.56f - 0.02f), fwd, up, side).Plate(Mold.Rect(0.062f, 0.12f, 0.006f, 1), -0.003f, 0.003f, 0.001f, 1);
                foreach (int a in Sides) k.On("RealBolt", foot + side * (s * (tube / 2 + 0.006f)) + up * (low * 0.56f - 0.02f + a * 0.045f), fwd, up, side * s).Bolt(0.012f, a);
            }
            // Travessas entre os postes: junto ao chão e logo por baixo de cada altura de tapete, onde não estorvam quem passa.
            if (low <= 0.5f) return;
            Tie(TieAt(0), 0.034f);
            int top = 0;
            while (TieAt(top + 1) + 0.18f < low) Tie(TieAt(++top), 0.034f);
            if (spread == 0) return;
            // Uma diagonal em cada andar por onde não passa outro tapete ao comprido.
            for (int j = 0; j <= top; j++)
            {
                if ((g.across & 1 << j) == 0) continue;
                float y0 = TieAt(j) + 0.03f, y1 = (j == top ? low - beam : TieAt(j + 1)) - 0.03f;
                int s = j % 2 == 0 ? 1 : -1;
                if (y1 - y0 > 0.4f) Strap(k, metal, floor - side * (s * (half - tube / 2)) + up * y0, floor + side * (s * (half - tube / 2)) + up * y1, fwd);
            }
        }

        /// <summary>Uma travessa em diagonal, com uma chapa e um parafuso em cada ponta.</summary>
        static void Strap(RealSaw.Link k, string metal, Vector3 a, Vector3 b, Vector3 n)
        {
            Bar(k, metal, a, b, n, 0.03f, 0.007f);
            var d = (b - a).normalized;
            foreach (var p in new[] { a + d * 0.025f, b - d * 0.025f })
            {
                k.On(metal, p, Vector3.up, Vector3.Cross(n, Vector3.up), n).Plate(Mold.Rect(0.075f, 0.05f, 0.006f, 1), -0.007f, -0.002f, 0.001f, 1);
                k.On("RealBolt", p + n * 0.0035f, d, Vector3.Cross(n, d), n).Bolt(0.012f, 1);
            }
        }

        /// <summary>Diagonais de um pórtico ao seguinte, dos dois lados: uma na primeira altura, em X daí para cima.</summary>
        static void Brace(RealSaw.Link k, string metal, Gate g, Vector3 p, Vector3 q, int wide)
        {
            Vector3 fwd = Dir.World(g.dir), side = Dir.World(g.dir + 1);
            float high = Mathf.Max(p.y, q.y), low = Mathf.Min(Beam(p.y, g.slope), Beam(q.y, g.slope)), tube = Tube(high);
            for (int j = 0; j < FactoryGrid.Decks; j++)
            {
                bool last = TieAt(j + 1) + 0.18f >= low;
                float y0 = TieAt(j) + 0.02f, y1 = (last ? low - 0.06f : TieAt(j + 1)) - 0.02f;
                if ((g.along & 1 << j) != 0 && y1 - y0 > 0.4f)
                    foreach (int s in Sides)
                    {
                        Vector3 o = side * s, a = new Vector3(p.x, 0, p.z) + o * (wide / 2f + tube / 2 + 0.008f), b = new Vector3(q.x, 0, q.z) + o * (wide / 2f + tube / 2 + 0.008f);
                        if (high > 1.2f || j % 2 == 0) Strap(k, metal, a + Vector3.up * y0, b + Vector3.up * y1, o);
                        if (high > 1.2f) Strap(k, metal, a + Vector3.up * y1 + o * 0.009f, b + Vector3.up * y0 + o * 0.009f, o);
                    }
                if (last) break;
            }
        }

        static void Join(RealSaw.Link k, string metal, Fold f, Vector3 p, int wide)
        {
            Vector3 fwd = Dir.World(f.dir), side = Dir.World(f.dir + 1), up = Vector3.up, c = p + up * T;
            float half = Face + (wide - 1) / 2f, lean = (Mathf.Atan(f.before) + Mathf.Atan(f.after)) / 2;
            Vector3 along = fwd * Mathf.Cos(lean) + up * Mathf.Sin(lean), n = Vector3.Cross(along, side);
            if (n.y < 0) n = -n;
            // Chapa curta por cima da junta, para a peça passar de uma tela para a outra.
            k.On("RealSteel", c - n * 0.0075f, side, along, n).Plate(Mold.Rect(half * 2 - 0.12f, 0.062f, 0.003f, 1), -0.003f, 0.001f, 0.001f);
            foreach (int s in Sides)
            {
                var o = side * s;
                var at = c + o * (half + 0.0015f) - n * 0.1f;
                k.On(metal, at, along, n, o).Plate(Mold.Rect(0.2f, 0.186f, 0.014f, 3), 0, 0.005f, 0.0014f, 1);
                foreach (int x in Sides) foreach (int y in Sides) k.On("RealBolt", at + along * (x * 0.072f) + n * (y * 0.062f) + o * 0.005f, along, n, o).Bolt(0.018f, x * 2 + y);
            }
        }

        public void Destroy() => Kit.DestroyTree(t.gameObject);
    }
}
