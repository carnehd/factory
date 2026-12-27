using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Tapete de tela lisa com o pormenor de um a sério (ver Conceitos/tapete-1-simples.jpg): calhas de chapa galvanizada
    /// dobrada e furada, rolo com chumaceira e esticador em cada ponta, e pés reguláveis. É feito de uma ponta à outra,
    /// com a tela fechada em volta dos rolos. No jogo é o tapete simples: ver BeltRuns. Os outros tipos usam o mesmo percurso e os
    /// mesmos cruzamentos, com as peças de RealRubberBelt, RealRollerBelt e RealChainBelt.
    /// </summary>
    public sealed partial class RealBelt
    {
        const float T = BeltPath.Top, Half = 0.37f;
        /// <summary>Topo da tela, espessura dela e raio por fora na volta dos rolos.</summary>
        const float Skin = T - 0.002f, Thick = 0.007f, Wrap = 0.1f;
        /// <summary>Calha: face de fora, topo, fundo e espessura da chapa.</summary>
        internal const float Top = T + 0.008f;
        const float Face = 0.44f, Low = T - 0.206f, Sheet = 0.004f;
        const float Axis = Skin - Wrap;
        /// <summary>Numa ponta encostada a um cruzamento: raio da volta da tela e quanto ela entra na célula dele.</summary>
        const float Nip = 0.034f;
        public const float Reach = 0.108f;
        /// <summary>Unidades de tela que a textura cobre.</summary>
        const float Cover = 4;
        static readonly int[] Sides = { -1, 1 };

        struct Seg { public Vector3 at; public Conveyor.Path path; public float from, length; public int wide; }

        /// <summary>Largura em células, e o que cada lado se afasta do meio em relação a um tapete de uma.</summary>
        readonly int wide;
        readonly float more;

        readonly List<Seg> segs = new List<Seg>();
        readonly List<(Transform t, float r)> drums = new List<(Transform, float)>();
        readonly bool openStart, openEnd;
        readonly Held held;
        /// <summary>Quanto a ponta entra na célula do cruzamento ou, na dobra de uma subida, quanto fica para trás dela.</summary>
        readonly float reachStart, reachEnd;
        readonly Material skin;
        /// <summary>O que se vê a qualquer distância: calhas, mesa, chumaceiras e batente.</summary>
        readonly Mold galva = new Mold(), dark = new Mold(), cast = new Mold(), red = new Mold(), motor = new Mold(), white = new Mold();
        readonly ConveyorKind kind;
        readonly bool rubber;
        /// <summary>Anda sobre rolos ou rodinhas, sem tela.</summary>
        bool Rolls => kind == ConveyorKind.Rolos || kind == ConveyorKind.Roldanas;
        /// <summary>A tela é feita de peças presas umas às outras.</summary>
        bool Chain => kind >= ConveyorKind.Laminas;
        /// <summary>Pernas com chapa aparafusada ao chão, mesmo por baixo das pontas.</summary>
        bool Heavy => rubber || kind == ConveyorKind.Laminas;
        /// <summary>A estrutura é pintada: a tinta salta nas arestas.</summary>
        bool Painted => Heavy || kind == ConveyorKind.Rolos;
        bool driven;
        /// <summary>Material das calhas e das chapas.</summary>
        string Metal => Frames(kind);
        internal static string Frames(ConveyorKind k) => k switch
        {
            ConveyorKind.Borracha => "RealChip",
            ConveyorKind.Rolos => "RealPaintBlue",
            ConveyorKind.Laminas => "RealFrame",
            ConveyorKind.Malha or ConveyorKind.Modular => "RealInox",
            _ => "RealGalva"
        };
        static string Surface(ConveyorKind k) => k switch
        {
            ConveyorKind.Borracha => "RealBeltRubber",
            ConveyorKind.Rolos => "RealTube",
            ConveyorKind.Roldanas => "RealWheel",
            ConveyorKind.Laminas => "RealSlat",
            ConveyorKind.Malha => "RealMesh",
            ConveyorKind.Modular => "RealLink",
            _ => "RealBelt"
        };
        /// <summary>Os tipos de tapete que têm modelo realista: agora são todos.</summary>
        public static bool Has(ConveyorKind k) => k >= ConveyorKind.Atual && k <= ConveyorKind.Modular;

        /// <summary>O pormenor de um bocado do tapete, que só se mostra de perto, e a chapa lisa que o substitui ao longe.</summary>
        sealed class Set
        {
            public readonly Mold galva = new Mold(), bolts = new Mold(), steel = new Mold(), rubber = new Mold(), cast = new Mold(), far = new Mold();
            /// <summary>O que roda, com a textura a andar à volta: de perto e ao longe.</summary>
            public readonly Mold spin = new Mold(), spinFar = new Mold();
            /// <summary>Os rolos deste bocado: onde estão, em que faixa (-1 em todas) e quanto já rodaram.</summary>
            public readonly List<(float s, int lane)> rolls = new List<(float, int)>();
            public float[] turned;
            public Material skin;
            /// <summary>O número deste rolo. Os que ficam quase no mesmo sítio rodam juntos.</summary>
            public int Roll(float s, int lane)
            {
                int i = rolls.FindIndex(r => r.lane == lane && Mathf.Abs(r.s - s) < 0.01f);
                if (i >= 0) return i;
                if (rolls.Count == Slots) return Slots - 1;
                rolls.Add((s, lane));
                return rolls.Count - 1;
            }
        }
        /// <summary>Quantos rolos de um bocado podem rodar cada um por si: dez vetores de quatro no shader.</summary>
        const int Slots = 40;
        static readonly int[] TurnIds = System.Array.ConvertAll(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }, i => Shader.PropertyToID("_Turn" + i));
        static readonly int RollsId = Shader.PropertyToID("_Rolls");
        /// <summary>Uma peça em cima dos rolos: onde está, meio comprimento, faixa contada da esquerda, e se está parada.</summary>
        public struct Load { public float s, half; public int lane; public bool still; }
        const float Chunk = 4;
        /// <summary>Até que distância da câmara se vê o pormenor. Mais longe um parafuso tem menos de dois pontos no ecrã.</summary>
        internal const float Detail = 18;
        internal static void Swap(LODGroup g, Renderer[] near, Renderer[] far)
        {
            if (Crowd.Ready) { Crowd.Register(g, near, far); return; }
            g.SetLODs(new[] { new LOD(0.5f, near), new LOD(0, far) });
            g.RecalculateBounds();
            float until = g.size * QualitySettings.lodBias / (2 * Detail * Mathf.Tan(17 * Mathf.Deg2Rad));
            g.SetLODs(new[] { new LOD(Mathf.Min(until, 0.98f), near), new LOD(0, far) });
        }
        static readonly Held plain = new Held();
        readonly SortedDictionary<int, Set> sets = new SortedDictionary<int, Set>();
        Set Near(float s)
        {
            // Num tapete largo de rolos cada faixa tem os seus: os bocados são mais curtos, para caberem no shader.
            int k = Mathf.FloorToInt(Mathf.Clamp(s, 0, Length - 0.01f) / (Rolls ? Chunk / wide : Chunk));
            if (!sets.TryGetValue(k, out var l)) sets[k] = l = new Set();
            return l;
        }

        /// <summary>Peças que se repetem, moldadas uma vez em X, Y e Z e copiadas para cada sítio.</summary>
        static readonly Dictionary<string, Set> pieces = new Dictionary<string, Set>();
        static Set Plain(string name, System.Action<Set> make)
        {
            if (!pieces.TryGetValue(name, out var p)) { pieces[name] = p = new Set(); make(p); }
            return p;
        }
        /// <summary>O mesmo, para o que vai de um lado ao outro ou fica na borda: num tapete largo alarga com ele.</summary>
        Set Piece(string name, System.Action<Set> make) => wide == 1 ? Plain(name, make) : Plain(name + " x" + wide, k =>
        {
            make(k);
            foreach (var m in new[] { k.galva, k.bolts, k.steel, k.rubber, k.cast, k.far, k.spin, k.spinFar }) m.Widen(more);
        });
        static void Stamp(Set to, Set piece, Vector3 at, Vector3 x, Vector3 y, Vector3 z)
        {
            to.galva.Stamp(piece.galva, at, x, y, z);
            to.bolts.Stamp(piece.bolts, at, x, y, z);
            to.steel.Stamp(piece.steel, at, x, y, z);
            to.rubber.Stamp(piece.rubber, at, x, y, z);
            to.far.Stamp(piece.far, at, x, y, z);
        }
        static readonly Dictionary<(string, int), Mesh> drumMeshes = new Dictionary<(string, int), Mesh>();
        /// <summary>A malha de um rolo, feita uma vez para cada largura.</summary>
        Mesh Drum(string name, System.Func<Mold> make)
        {
            if (drumMeshes.TryGetValue((name, wide), out var mesh) && mesh) return mesh;
            mesh = (wide == 1 ? make() : make().Widen(more)).Mesh("Rolo");
            Kit.Share(mesh);
            return drumMeshes[(name, wide)] = mesh;
        }
        float loop, repeats, moved;
        int any;

        public readonly Transform t;
        public float Length { get; private set; }
        public int Triangles { get; private set; }

        /// <summary>O que muda num tapete que sobe, que encosta a uma subida ou que está fora do chão.</summary>
        public sealed class Held
        {
            /// <summary>A ponta encosta a uma dobra.</summary>
            public bool foldStart, foldEnd;
            /// <summary>As pernas são de RealStand.</summary>
            public bool high;
            /// <summary>Uma subida: onde fica o princípio dela, no cimo da tela, e quanto é mais comprida do que as células.</summary>
            public Pose? lie;
            public float longer = 1;
            /// <summary>As células, a contar do princípio, com outro tapete por baixo: aí não cabe o motor.</summary>
            public int busy;
        }
        /// <summary>A folga de uma dobra.</summary>
        const float Fold = -0.014f;

        /// <param name="cells">Células seguidas, pela ordem em que as peças andam.</param>
        /// <param name="openStart">O princípio encosta a um cruzamento: rolo fino entre as calhas, sem chumaceiras.</param>
        /// <param name="openEnd">O mesmo no fim.</param>
        public RealBelt(IReadOnlyList<Vector2Int> cells, Transform parent, bool openStart = false, bool openEnd = false, ConveyorKind kind = ConveyorKind.Atual) : this(Steps(cells), parent, openStart, openEnd, false, kind) { }

        /// <param name="steps">Cada célula: o meio dela no chão, por onde a peça entra e por onde sai.</param>
        /// <param name="stop">Põe um batente no fim.</param>
        /// <param name="wide">Largura em células. Cada passo é então uma fila, ou um canto inteiro com o meio no meio do quadrado dele.</param>
        public RealBelt(IReadOnlyList<(Vector3 at, int a, int b)> steps, Transform parent, bool openStart, bool openEnd, bool stop, ConveyorKind kind = ConveyorKind.Atual, int wide = 1, Held held = null)
        {
            this.held = held ??= plain;
            if (held.foldStart && kind != ConveyorKind.Rolos && kind != ConveyorKind.Roldanas) openStart = true;
            if (held.foldEnd && kind != ConveyorKind.Rolos && kind != ConveyorKind.Roldanas) openEnd = true;
            (reachStart, reachEnd) = (held.foldStart ? Fold : Reach, held.foldEnd ? Fold : Reach);
            (this.wide, more) = (wide, (wide - 1) / 2f);
            (this.openStart, this.openEnd, this.kind, rubber) = (openStart, openEnd, kind, kind == ConveyorKind.Borracha);
            t = new GameObject("Tapete realista").transform;
            t.SetParent(parent, false);
            if (held.lie is Pose lie)
            {
                // O princípio dela, no cimo da tela, é que fica no sítio.
                t.localRotation = lie.rotation;
                t.localPosition = lie.position - lie.rotation * new Vector3(0, T, -0.5f);
            }
            else if (Crowd.Ready)
            {
                // Medidos a partir da primeira célula deles, dois tapetes iguais têm malhas iguais.
                var home = t.localPosition = steps[0].at;
                var moved = new List<(Vector3, int, int)>();
                foreach (var (at, a, b) in steps) moved.Add((at - home, a, b));
                steps = moved;
            }
            skin = Mats.Copy(Surface(kind));
            Lay(steps);
            brief = Crowd.Ready && Length <= Short;
            for (int i = 0; i < segs.Count; i++) Frame(i);
            if (!Rolls) Bed();
            if (openStart) Nose(0); else End(0);
            if (openEnd) Nose(1); else End(1);
            if (stop) Stop();
            if (Rolls) Rolling(); else if (Chain) Chained(); else Skinned();
            foreach (var (name, mold) in new[] { ("RealRed", red), ("RealPaintWhite", white), (Metal, galva), ("RealBed", dark), (rubber ? "RealBearing" : "RealCast", cast), ("RealCast", motor) })
            {
                if (mold.Triangles == 0) continue;
                mold.Show(name.Substring(4), t, Mats.Sample(name));
                Triangles += mold.Triangles;
            }
            foreach (var s in sets.Values) Split(s);
            foreach (var m in new[] { red, white, galva, dark, cast, motor }) m.Free();
            foreach (var s in sets.Values) foreach (var m in new[] { s.galva, s.bolts, s.steel, s.rubber, s.cast, s.far, s.spin, s.spinFar }) m.Free();
            if (Crowd.Ready) Crowd.Alike(t);
            if (brief) Crowd.Belt(t, briefNear, briefFar);
        }

        /// <summary>Um tapete até este comprimento, em células, muda todo ao mesmo tempo quando a câmara se afasta (só com o Crowd).</summary>
        const float Short = 6;
        readonly bool brief;
        readonly List<Renderer> briefNear = new List<Renderer>(), briefFar = new List<Renderer>();
        void Apart(GameObject on, Renderer[] near, Renderer[] far)
        {
            if (!brief) { Swap(on.AddComponent<LODGroup>(), near, far); return; }
            briefNear.AddRange(near);
            briefFar.AddRange(far);
        }

        float owed;
        readonly int order = orders++;
        static int orders;
        Vector3? middle;
        /// <summary>Ninguém vê este tapete a andar: guarda o que falta andar para quando alguém olhar.</summary>
        internal bool Wait(ref float distance)
        {
            if (!Crowd.Ready || !Crowd.Still) return false;
            float away = Crowd.Sight(middle ??= t.position + Vector3.up * 0.4f, Length + 1);
            // A meia distância chega mexê-lo imagem sim, imagem não.
            if (away > (Crowd.Levels && brief ? Crowd.Middle : float.MaxValue) || away > 16 && (Time.frameCount + order) % 2 == 0) { owed += distance; return true; }
            distance += owed;
            owed = 0;
            return false;
        }

        void Split(Set s)
        {
            if (Rolls)
            {
                s.skin = Mats.Copy(Surface(kind));
                s.skin.SetFloat(RollsId, 1);
                s.turned = new float[Slots];
            }
            var root = new GameObject("Pormenor").transform;
            root.SetParent(t, false);
            Renderer Put(string name, Mold mold, string mat, bool shadow)
            {
                var r = mold.Show(name, root, mat == null ? s.skin ? s.skin : skin : Mats.Sample(mat)).GetComponent<Renderer>();
                if (!shadow) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Triangles += mold.Triangles;
                return r;
            }
            var near = new List<Renderer>();
            if (s.galva.Triangles > 0) near.Add(Put("Chapa", s.galva, Metal, false));
            if (s.bolts.Triangles > 0) near.Add(Put("Parafusos", s.bolts, "RealBolt", false));
            if (s.steel.Triangles > 0) near.Add(Put("Roletes", s.steel, "RealSteel", false));
            if (s.rubber.Triangles > 0) near.Add(Put("Borrachas", s.rubber, "RealRubber", false));
            var far = new List<Renderer>();
            if (s.far.Triangles > 0) far.Add(Put("Ao longe", s.far, Metal, true));
            if (s.spin.Triangles > 0)
            {
                // A sombra é sempre a do modelo simples: com a do outro gastava-se três vezes mais.
                near.Add(Put("Tela", s.spin, null, false));
                var shade = Put("Sombra", s.spinFar, null, true);
                shade.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                near.Add(shade);
                far.Add(Put("Tela ao longe", s.spinFar, null, false));
            }
            Apart(root.gameObject, near.ToArray(), far.ToArray());
        }

        // ---------- Percurso ----------

        static int Way(Vector2Int d)
        {
            for (int i = 0; i < 4; i++) if (Dir.Cell(i) == d) return i;
            throw new System.ArgumentException("As células do tapete têm de ser vizinhas.");
        }

        static List<(Vector3, int, int)> Steps(IReadOnlyList<Vector2Int> cells)
        {
            var l = new List<(Vector3, int, int)>();
            for (int i = 0; i < cells.Count; i++)
            {
                int b = i + 1 < cells.Count ? Way(cells[i + 1] - cells[i]) : Way(cells[i] - cells[i - 1]);
                l.Add((new Vector3(cells[i].x, 0, cells[i].y), i > 0 ? Way(cells[i] - cells[i - 1]) : b, b));
            }
            return l;
        }

        /// <summary>Junta as células a direito num só troço; cada canto é um troço curvo.</summary>
        void Lay(IReadOnlyList<(Vector3 at, int a, int b)> steps)
        {
            // Num canto encostado a um cruzamento, a ponta que entra nele é um troço a direito.
            if (openStart && !held.foldStart && steps[0].a != steps[0].b) Nib(steps[0].at - Dir.World(steps[0].a) * more, steps[0].a, -1);
            for (int i = 0; i < steps.Count; i++)
            {
                var (at, a, b) = steps[i];
                var p = new Conveyor.Path(a, b);
                if (!p.curve && segs.Count > 0 && !segs[segs.Count - 1].path.curve)
                {
                    var last = segs[segs.Count - 1];
                    last.length++;
                    segs[segs.Count - 1] = last;
                }
                else segs.Add(new Seg { at = at, path = p, from = Length, length = p.curve ? p.Length * wide : 1, wide = wide });
                Length += p.curve ? p.Length * wide : 1;
            }
            if (held.longer != 1)
            {
                var f = segs[0];
                Length = f.length *= held.longer;
                segs[0] = f;
            }
            if (openStart && steps[0].a == steps[0].b)
            {
                var f = segs[0];
                At(f, 0, out _, out _, out var fwd);
                f.at -= fwd * reachStart;
                f.length += reachStart;
                segs[0] = f;
                for (int i = 1; i < segs.Count; i++) { var g = segs[i]; g.from += reachStart; segs[i] = g; }
                Length += reachStart;
            }
            var end = steps[steps.Count - 1];
            if (openEnd && end.a != end.b) { if (!held.foldEnd) Nib(end.at + Dir.World(end.b) * more, end.b, 1); }
            else if (openEnd)
            {
                var l = segs[segs.Count - 1];
                l.length += reachEnd;
                segs[segs.Count - 1] = l;
                Length += reachEnd;
            }
        }

        void Nib(Vector3 cell, int d, int way)
        {
            segs.Add(new Seg { at = cell + Dir.World(d) * (way < 0 ? -Reach : 1), path = new Conveyor.Path(d, d), from = Length, length = Reach, wide = wide });
            Length += Reach;
        }

        /// <summary>Um troço a direito com comprimento para levar pés.</summary>
        bool Stands(int i) => i >= 0 && i < segs.Count && !segs[i].path.curve && segs[i].length > 0.3f;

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
            // Um canto largo é o mesmo quarto de volta, com o raio maior.
            if (g.path.curve) p *= g.wide;
            p += g.at;
        }

        /// <summary>Percurso às fatias, só com pontos a mais nas curvas.</summary>
        static List<(Vector3, Vector3, float)> Cuts(Seg g, float from, float to)
        {
            var l = new List<(Vector3, Vector3, float)>();
            int n = g.path.curve ? 8 + 6 * g.wide : 1;
            for (int i = 0; i <= n; i++)
            {
                float s = Mathf.Lerp(from, to, i / (float)n);
                At(g, s, out var p, out var side, out _);
                l.Add((p, side, s));
            }
            return l;
        }

        // ---------- Estrutura ----------

        /// <summary>Chapa dobrada em C, com a aba de cima encostada à tela. Sem tela a aba é mais curta e deixa ver as pontas dos rolos.</summary>
        Vector2[] Rail(int side, bool lip)
        {
            float x = Face - Sheet / 2, t = Top - Sheet / 2, b = Low + Sheet / 2;
            var line = !lip ? Mold.Bend(0.009f, 4, new Vector2(0.397f, t), new Vector2(x, t), new Vector2(x, b), new Vector2(0.4f, b), new Vector2(0.4f, b + 0.014f)) : Mold.Bend(0.009f, 4, new Vector2(0.379f, t - 0.012f), new Vector2(0.379f, t), new Vector2(x, t), new Vector2(x, b), new Vector2(0.4f, b), new Vector2(0.4f, b + 0.014f));
            var o = Mold.Thick(line, Sheet);
            for (int i = 0; i < o.Length; i++) o[i].x = (o[i].x + more) * side;
            return o;
        }

        void Frame(int index)
        {
            var g = segs[index];
            bool first = index == 0, last = index == segs.Count - 1;
            // Nas pontas a calha acaba antes do rolo; entre troços fica a junta à vista.
            // Num cruzamento a calha vai até ao poste do canto.
            float shut = Rolls ? 0.008f : 0.2f, from = g.from + (first ? openStart ? held.foldStart ? 0.02f : 0.054f : shut : 0.0012f), to = g.from + g.length - (last ? openEnd ? held.foldEnd ? 0.02f : 0.054f : shut : 0.0012f);
            foreach (int s in Sides) galva.Sweep(Rail(s, !Rolls && kind != ConveyorKind.Laminas), Cuts(g, from, to), g.path.curve ? 99 : 0.1f, Painted ? 1 : 0);
            float o0 = first && !openStart ? g.from + 0.03f : from, o1 = last && !openEnd ? g.from + g.length - 0.03f : to;
            if (kind == ConveyorKind.Modular) Guides(g, o0, o1);
            if (g.path.curve)
            {
                for (int i = 1; i < 4; i++) foreach (int s in Sides) if (s != g.path.inner || i == 2) BoltAt(g, g.from + g.length * i / 4, s, T - 0.12f, Face);
                // Entre dois troços com pés um canto não precisa deles.
                if (!held.high && !Stands(index - 1) && !Stands(index + 1)) Legs(g, g.from + g.length / 2);
                return;
            }

            var legs = new List<float>();
            float a = g.from + (first ? openStart ? 0.62f : 0.42f : 0.3f), b = g.from + g.length - (last ? openEnd ? 0.62f : 0.42f : 0.3f);
            // As pernas pesadas ficam mesmo por baixo das pontas.
            if (Heavy && first && !openStart) a = g.from + 0.17f;
            if (Heavy && last && !openEnd) b = g.from + g.length - 0.17f;
            int spans = Mathf.Max(1, Mathf.CeilToInt((b - a) / 2.3f));
            if (!Stands(index)) { }
            else if (b - a < 0.4f) legs.Add((a + b) / 2);
            else for (int i = 0; i <= spans; i++) legs.Add(Mathf.Lerp(a, b, i / (float)spans));
            if (!held.high) foreach (float s in legs) Legs(g, s);
            if (kind == ConveyorKind.Rolos && to - from > 0.7f) Guard(g, from + (first && !openStart ? 0.02f : 0.07f), to - 0.13f);
            // Nas rodinhas as peças são empurradas, e a tela simples tem o motor dentro do rolo.
            if (kind != ConveyorKind.Atual && kind != ConveyorKind.Roldanas && !driven && legs.Count > 1 && legs[1] - legs[0] > 0.62f && (held.busy >> Mathf.FloorToInt((legs[0] + legs[1]) / 2 / held.longer) & 1) == 0) { driven = true; Motor(g, (legs[0] + legs[1]) / 2 - 0.09f); legs.Add((legs[0] + legs[1]) / 2 - 0.09f); }

            bool Free(float s, float room)
            {
                foreach (float l in legs) if (Mathf.Abs(s - l) < 0.06f + room) return false;
                return s > from + (first ? 0.06f : 0.1f) + room && s < to - (last ? 0.06f : 0.1f) - room;
            }
            // Furos compridos em cima e parafusos a meio da chapa, desencontrados.
            var holes = new List<float>();
            if (kind <= ConveyorKind.Borracha) for (float s = g.from + 0.17f; s < g.from + g.length; s += 0.34f) if (Free(s, 0.04f)) holes.Add(s);
            float bend = 0.009f + Sheet;
            foreach (int s in Sides)
            {
                At(g, from, out var p, out var side, out var fwd);
                galva.Axes(p + side * (s * (Face + more)), fwd, Vector3.up, side * s);
                galva.Reset();
                // A chapa é feita às fatias, cada uma no seu bocado: um furo já feito ou um pedaço liso.
                const float y0 = Low + Sheet / 2 + 0.009f, y1 = Top - Sheet / 2 - 0.009f;
                // Furos compridos na chapa galvanizada, redondos na pintada.
                float half = rubber ? 0 : 0.017f, r = rubber ? 0.0085f : 0.0075f, wide = half + r * 1.8f;
                var hole = Plain(rubber ? "furo redondo" : "furo", k => k.galva.Punched(-wide, wide, y0, y1, Sheet, new List<Vector2> { new Vector2(0, T - 0.052f) }, half, r, 14)).galva;
                Vector3 wall = p + side * (s * (Face + more)), face = side * s;
                void Flat(Mold m, float a, float b) => m.Axes(wall, fwd, Vector3.up, face).Punched(a, b, y0, y1, Sheet, none, half, r).Reset();
                float done = 0;
                foreach (float h in holes)
                {
                    var l = Near(h);
                    Flat(l.galva, done, h - from - wide);
                    l.galva.Stamp(hole, wall + fwd * (h - from), fwd, Vector3.up, face, new Vector2(h - from, 0));
                    Flat(l.far, done, done = h - from + wide);
                }
                var last1 = Near(holes.Count > 0 ? holes[holes.Count - 1] : from);
                Flat(last1.galva, done, to - from);
                Flat(last1.far, done, to - from);
                if (kind == ConveyorKind.Malha) for (float q = g.from + 0.25f; q < g.from + g.length; q += 0.5f) { if (Free(q, 0.02f)) foreach (float y in new[] { T - 0.05f, T - 0.14f }) BoltAt(g, q, s, y, Face); }
                else if (kind != ConveyorKind.Roldanas && (kind != ConveyorKind.Rolos || s < 0)) for (float q = g.from + 0.34f; q < g.from + g.length; q += 0.34f) if (Free(q, 0.02f)) BoltAt(g, q, s, T - 0.122f, Face);
                if (!first) Splice(g, g.from, s);
                if (!last) Splice(g, g.from + g.length, s);
            }
        }

        static readonly List<Vector2> none = new List<Vector2>();

        /// <summary>Um parafuso já feito, numa de cinco posições.</summary>
        Mold Screw(float size)
        {
            int turn = any++ % 5;
            return Plain("parafuso " + size + " " + turn, k =>
                k.bolts.Turn(12, (0.0022f, size * 0.78f), (0.003f, size * 0.72f), (0.003f, 0)).Plate(Mold.Hex(size, turn * 1.7f), 0.003f, 0.003f + size * 0.5f, size * 0.07f, 1)).bolts;
        }

        void BoltAt(Seg g, float s, int side, float y, float x, float size = 0.021f)
        {
            At(g, s, out var p, out var right, out var fwd);
            Near(s).bolts.Stamp(Screw(size), p + right * (side * (x + more)) + Vector3.up * y, fwd, Vector3.up, right * side);
        }

        /// <summary>Chapa que une dois troços, com quatro parafusos.</summary>
        void Splice(Seg g, float s, int side)
        {
            At(g, s, out var p, out var right, out var fwd);
            // Só do lado deste troço: do outro a calha já vai em curva.
            float way = s > g.from ? -1 : 1;
            Near(s + way * 0.01f).galva.Axes(p + right * (side * (Face + more)) + fwd * (way * 0.05f) + Vector3.up * (T - 0.1f), fwd, Vector3.up, right * side)
                .Plate(Mold.Rect(0.09f, 0.13f, 0.008f), 0, 0.005f, 0.0012f).Reset();
            foreach (float y in new[] { -0.14f, -0.06f }) BoltAt(g, s + way * 0.05f, side, T + y, Face + 0.005f, 0.018f);
        }

        /// <summary>Par de pés: chapa aparafusada à calha, tubo, sapata de borracha em varão roscado e travessa.</summary>
        void Legs(Seg g, float s)
        {
            if (Heavy) { Posts(g, s); return; }
            At(g, s, out var p, out var right, out var fwd);
            var near = Near(s);
            if (kind == ConveyorKind.Rolos || Chain)
            {
                bool blue = kind == ConveyorKind.Rolos;
                foreach (int e in Sides) Stamp(near, blue ? Piece("perna azul", k => Tubular(k, 0.074f)) : Piece("perna inox", k => Tubular(k, 0.054f)), p, fwd, Vector3.up, right * e);
                Stamp(near, blue ? Piece("travessa azul", k => Tie(k, Low - 0.04f, 0.05f)) : Piece("travessa inox", k => Tie(k, 0.14f, 0.04f)), p, fwd, Vector3.up, right);
                return;
            }
            if (kind == ConveyorKind.Roldanas) foreach (int e in Sides) Stamp(near, Piece("escora", Strut), p, fwd, Vector3.up, right * e);
            var leg = Piece("pé", Leg);
            foreach (int e in Sides)
            {
                Stamp(near, leg, p, fwd, Vector3.up, right * e);
                foreach (float y in new[] { 0.155f, 0.205f }) BoltAt(g, s, e, y, Face + 0.005f);
                foreach (float x in Sides) BoltAt(g, s + x * 0.03f, e, T - 0.115f, Face + 0.005f, 0.018f);
            }
            Stamp(near, Piece("travessa", Brace), p, fwd, Vector3.up, right);
        }

        /// <summary>Um pé, para o lado Z do tapete, que anda em X.</summary>
        static void Leg(Set k)
        {
            Vector3 fwd = Vector3.right, side = Vector3.forward, at = side * (Face - 0.028f);
            k.galva.Axes(at, side, fwd, Vector3.up).Plate(Mold.Rect(0.056f, 0.074f, 0.009f, 2), 0.105f, Low, 0.001f).Plate(Mold.Rect(0.044f, 0.06f, 0.006f, 1), 0.078f, 0.12f, 0.001f);
            k.galva.Axes(side * Face, fwd, Vector3.up, side)
                    .Plate(Mold.Round(3, (-0.052f, 0.125f, 0.012f), (0.052f, 0.125f, 0.012f), (0.052f, T - 0.085f, 0.012f), (-0.052f, T - 0.085f, 0.012f)), 0, 0.005f, 0.0012f).Reset();
            k.bolts.Axes(at, side, fwd, Vector3.up).Thread(0.026f, 0.09f, 0.0105f, 0.007f).Nut(0.034f, 0.03f, 0.013f, 1.7f).Nut(0.062f, 0.03f, 0.014f, 3.4f)
                    .Turn(18, (0.02f, 0.034f), (0.026f, 0.034f), (0.034f, 0.02f), (0.034f, 0)).Reset();
            k.rubber.Axes(at, side, fwd, Vector3.up)
                    .Turn(20, (0, 0.047f), (0.003f, 0.05f), (0.013f, 0.05f), (0.02f, 0.046f), (0.023f, 0.037f), (0.023f, 0)).Reset();
            k.far.Axes(at, side, fwd, Vector3.up).Plate(Mold.Rect(0.056f, 0.074f, 0.009f, 1), 0, Low);
        }

        /// <summary>Travessa em U de um pé ao outro.</summary>
        static void Brace(Set k)
        {
            Vector3 fwd = Vector3.right, right = Vector3.forward;
            var u = Mold.Thick(Mold.Bend(0.006f, 3, new Vector2(-0.018f, 0.148f), new Vector2(-0.018f, 0.192f), new Vector2(0.018f, 0.192f), new Vector2(0.018f, 0.148f)), 0.0035f);
            float reach = Face - 0.057f;
            k.galva.Sweep(u, new List<(Vector3, Vector3, float)> { (-right * reach, -fwd, 0), (right * reach, -fwd, reach * 2) });
            k.far.Sweep(u, new List<(Vector3, Vector3, float)> { (-right * reach, -fwd, 0), (right * reach, -fwd, reach * 2) });
        }

        /// <summary>Mesa de chapa onde a tela desliza, e um rolo por baixo, de vez em quando, para a volta.</summary>
        void Bed()
        {
            var bed = new[] { new Vector2(-0.376f - more, T - 0.016f), new Vector2(0.376f + more, T - 0.016f), new Vector2(0.376f + more, T - 0.012f), new Vector2(-0.376f - more, T - 0.012f) };
            for (int i = 0; i < segs.Count; i++)
            {
                var g = segs[i];
                float from = g.from + (i == 0 ? (openStart ? Nip : Wrap) * 1.1f : 0), to = g.from + g.length - (i == segs.Count - 1 ? (openEnd ? Nip : Wrap) * 1.1f : 0);
                if (kind == ConveyorKind.Malha) Rails(g, from, to);
                else dark.Sweep(bed, Cuts(g, from, to));
                if (g.path.curve) continue;
                for (float s = g.from + 0.9f; s < g.from + g.length - 0.5f; s += 1.4f)
                {
                    At(g, s, out var p, out var right, out var fwd);
                    Near(s).steel.Stamp(Piece("rolete", k => k.steel.Turn(14, (-0.43f, 0), (-0.43f, 0.007f), (-0.385f, 0.007f), (-0.385f, 0.018f), (-0.383f, 0.02f), (0.383f, 0.02f), (0.385f, 0.018f), (0.385f, 0.007f), (0.43f, 0.007f), (0.43f, 0))).steel, p + Vector3.up * (Skin - Wrap * 2 - 0.02f), fwd, Vector3.up, right);
                }
            }
        }

        // ---------- Pontas ----------

        /// <summary>Ponta encostada a um cruzamento: um rolo fino que acaba nos postes dos cantos, e outro que segura a volta em baixo.</summary>
        void Nose(int which)
        {
            if (Rolls || Chain) return;
            float r = Nip - Thick;
            At(which == 0 ? Nip : Length - Nip, out var p, out var right, out _);
            var noseMesh = Drum("fino", () => new Mold().Turn(28, (-0.392f, 0), (-0.392f, 0.009f), (-0.3755f, 0.009f), (-0.3755f, r - 0.002f), (-0.3735f, r), (0.3735f, r), (0.3755f, r - 0.002f), (0.3755f, 0.009f), (0.392f, 0.009f), (0.392f, 0)));
            var drum = Kit.Show("Rolo", t, noseMesh, Mats.Sample("RealSteel")).transform;
            drum.localPosition = p + Vector3.up * (Skin - Nip);
            drum.localRotation = Quaternion.LookRotation(right, Vector3.up);
            drums.Add((drum, r));
            Triangles += (int)noseMesh.GetIndexCount(0) / 3;
            float s = which == 0 ? Snub : Length - Snub;
            At(s, out p, out right, out var fwd);
            Near(s).steel.Stamp(Piece("rolete fino", k => k.steel.Turn(14, (-0.43f, 0), (-0.43f, 0.006f), (-0.385f, 0.006f), (-0.385f, 0.014f), (0.385f, 0.014f), (0.385f, 0.006f), (0.43f, 0.006f), (0.43f, 0))).steel, p + Vector3.up * (Skin - Wrap * 2 + Thick + 0.014f), fwd, Vector3.up, right);
        }

        /// <summary>Onde a tela de baixo começa a subir para o rolo fino.</summary>
        const float Snub = 0.34f;

        /// <summary>Rolo da ponta, chapas que o seguram, chumaceiras e esticadores. which = 0 no princípio, 1 no fim.</summary>
        void End(int which)
        {
            float s = which == 0 ? Wrap : Length - Wrap;
            At(s, out var p, out var right, out var fwd);
            Vector3 outward = which == 0 ? -fwd : fwd, c = p + Vector3.up * Axis;
            if (Rolls)
            {
                foreach (int e in Sides) Stamp(Near(s), Piece("ponta fechada", ClosedEnd), p, outward, Vector3.up, right * e);
                Stamp(Near(s), Piece("travessa da ponta", k => Tie(k, Low + 0.034f, 0.056f)), p + outward * 0.07f, outward, Vector3.up, right);
                return;
            }

            float r = Chain ? Wrap : Wrap - Thick;
            var mesh = Chain ? Drum("veio " + kind, () => Axle(kind)) : Drum("grosso", () => Roll(Wrap - Thick));
            var drum = Kit.Show("Rolo", t, mesh, Mats.Sample(kind == ConveyorKind.Laminas ? "RealBlack" : "RealSteel")).transform;
            drum.localPosition = c;
            drum.localRotation = Quaternion.LookRotation(right, Vector3.up);
            drums.Add((drum, r));
            Triangles += (int)mesh.GetIndexCount(0) / 3;

            var near = Near(s);
            var piece = Heavy ? Piece("ponta amarela", RubberEndSide) : kind == ConveyorKind.Malha ? Piece("ponta da malha", k => InoxEnd(k, false)) : kind == ConveyorKind.Modular ? Piece("ponta dos elos", k => InoxEnd(k, true)) : Piece("ponta", EndSide);
            if (Heavy) Stamp(near, Piece("rolo de apoio", Support), p, outward, Vector3.up, right);
            foreach (int e in Sides)
            {
                Stamp(near, piece, p, outward, Vector3.up, right * e);
                cast.Stamp(piece.cast, p, outward, Vector3.up, right * e);
            }
        }

        static Mold Roll(float r)
        {
            var roll = new Mold();
            // Tampas metidas para dentro, com o cubo soldado ao veio. O meio é um pouco mais grosso, para centrar a tela.
            roll.Turn(40, (-0.499f, 0), (-0.499f, 0.0165f), (-0.497f, 0.0185f), (-0.394f, 0.0185f), (-0.394f, 0.034f), (-0.386f, 0.036f), (-0.386f, r - 0.012f), (-0.4f, r - 0.011f), (-0.4f, r - 0.003f), (-0.398f, r - 0.001f),
                (-0.1f, r), (0.1f, r), (0.398f, r - 0.001f), (0.4f, r - 0.003f), (0.4f, r - 0.011f), (0.386f, r - 0.012f), (0.386f, 0.036f), (0.394f, 0.034f), (0.394f, 0.0185f), (0.497f, 0.0185f), (0.499f, 0.0165f), (0.499f, 0));
            // Chaveta na ponta do veio: por ela vê-se o rolo rodar.
            roll.Axes(new Vector3(0, 0.0165f, -0.4925f), Vector3.right, Vector3.forward, Vector3.up).Plate(Mold.Rect(0.007f, 0.011f, 0.003f), 0, 0.005f, 0.0008f);
            roll.Axes(new Vector3(0, 0.0165f, 0.4925f), Vector3.right, Vector3.forward, Vector3.up).Plate(Mold.Rect(0.007f, 0.011f, 0.003f), 0, 0.005f, 0.0008f).Reset();
            return roll;
        }

        /// <summary>O lado Z de uma ponta virada para X.</summary>
        static void EndSide(Set k)
        {
            Vector3 p = Vector3.zero, outward = Vector3.right, side = Vector3.forward;
            Mold galva = k.galva, bolts = k.bolts, cast = k.cast, rubber = k.rubber, steel = k.steel;
            int any = 0;
            float Turned() => any++ * 1.7f;
            {
                k.far.Axes(p + side * (Face - 0.002f), outward, Vector3.up, side)
                    .Plate(Mold.Round(4, (-0.135f, Low, 0.006f), (0.078f, Low, 0.02f), (0.078f, Top, 0.075f), (-0.135f, Top, 0.006f)), 0, 0.006f);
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
                bolts.Axes(pull, side, Vector3.up, -outward).Thread(-0.004f, 0.11f, 0.0065f, 0.005f).Nut(0.058f, 0.02f, 0.01f, Turned()).Nut(0.076f, 0.02f, 0.01f, Turned());
                galva.Axes(pull - outward * 0.0685f, side, Vector3.up, -outward).Plate(Mold.Round(3, (-0.02f, -0.02f, 0.003f), (0.018f, -0.02f, 0.01f), (0.018f, 0.02f, 0.01f), (-0.02f, 0.02f, 0.003f)), 0, 0.0065f, 0.001f);
                foreach (var m in new[] { galva, bolts, cast, rubber, steel }) m.Reset();
            }
        }

        /// <summary>Fim de linha: uma chapa vermelha de um lado ao outro, presa às calhas.</summary>
        void Stop()
        {
            At(Length - 0.05f, out var p, out var right, out var fwd);
            red.Axes(p + Vector3.up * (T + 0.07f), right, Vector3.up, fwd).Plate(Mold.Rect(0.94f + more * 2, 0.12f, 0.012f), 0, 0.008f, 0.002f, 1).Reset();
            foreach (int e in Sides)
            {
                galva.Axes(p + right * (e * (0.452f + more)) + Vector3.up * (T - 0.005f), fwd, Vector3.up, right * e).Plate(Mold.Rect(0.05f, 0.22f, 0.006f), 0, 0.006f, 0.0012f).Reset();
                Near(Length).bolts.Stamp(Screw(0.018f), p + right * (e * (0.35f + more)) + Vector3.up * (T + 0.07f), right, Vector3.up, -fwd);
            }
        }

        // ---------- Tela ----------

        /// <summary>Tela fechada: por cima, à volta do rolo do fim, por baixo até ao princípio e outra vez para cima.</summary>
        void Skinned()
        {
            var cuts = new List<(Vector3 p, Vector3 side, Vector3 n)>();
            void Run(bool back)
            {
                bool first = true;
                for (int i = 0; i < segs.Count; i++)
                {
                    var g = segs[back ? segs.Count - 1 - i : i];
                    float a = Mathf.Max(g.from, openStart ? back ? Snub : Nip : Wrap), b = Mathf.Min(g.from + g.length, Length - (openEnd ? back ? Snub : Nip : Wrap));
                    // Um troço curto de mais, já todo na volta da tela.
                    if (b - a < 1e-3f) continue;
                    var l = Cuts(g, back ? b : a, back ? a : b);
                    for (int k = first ? 0 : 1; k < l.Count; k++) cuts.Add((l[k].Item1 + Vector3.up * (back ? Skin - Wrap * 2 : Skin), l[k].Item2, back ? Vector3.down : Vector3.up));
                    first = false;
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
                Vector3 l = p - side * (Half + more), r = p + side * (Half + more), d = -n * Thick;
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
            if (Wait(ref distance)) return;
            if (Rolls)
            {
                Turn(distance, true, null);
                return;
            }
            foreach (var (d, r) in drums) d.localRotation *= Quaternion.Euler(0, 0, distance / r * Mathf.Rad2Deg);
            if (Chain) { Advance(distance); return; }
            moved = Mathf.Repeat(moved + distance, loop);
            skin.SetTextureOffset("_BaseMap", new Vector2(0, -moved / loop * repeats));
        }

        /// <summary>
        /// Roda os rolos, cada um por si. Com motor andam todos menos os que têm uma peça parada em cima; sem motor, só os que têm uma a passar.
        /// </summary>
        public void Turn(float distance, bool driven, List<Load> loads)
        {
            float step = distance / (Mathf.PI * 2 * Barrel);
            foreach (var s in sets.Values)
            {
                if (s.rolls.Count == 0) continue;
                bool any = false;
                for (int i = 0; i < s.rolls.Count; i++)
                {
                    bool passing = false, stuck = false;
                    if (loads != null)
                        foreach (var l in loads)
                            if (Mathf.Abs(l.s - s.rolls[i].s) < l.half && (s.rolls[i].lane < 0 || s.rolls[i].lane == l.lane)) { if (l.still) stuck = true; else passing = true; }
                    if (stuck || !driven && !passing) continue;
                    s.turned[i] = Mathf.Repeat(s.turned[i] + step, 1);
                    any = true;
                }
                if (!any) continue;
                for (int i = 0; i < s.rolls.Count; i += 4) s.skin.SetVector(TurnIds[i / 4], new Vector4(s.turned[i], s.turned[i + 1], s.turned[i + 2], s.turned[i + 3]));
            }
        }

        public void Destroy()
        {
            Object.Destroy(skin);
            foreach (var s in sets.Values) if (s.skin) Object.Destroy(s.skin);
            Kit.DestroyTree(t.gameObject);
        }
    }
}
