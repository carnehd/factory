using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Factory
{
    public enum LiftKind { Mesa, Garfos, Espiral, Rampas }

    /// <summary>
    /// O que todos os elevadores de peças têm em comum. No seu referencial a peça entra por trás (-z) e sai pela
    /// frente (+z), sempre em x = 0; o lado +x é o de quem vê. Não sabem nada dos tapetes: quem tem uma peça à
    /// espera chama Request, e quando ele responde que sim entrega-a com Enter. À saída chamam Leave.
    /// </summary>
    public abstract class Lift
    {
        /// <summary>Altura de um nível ao seguinte, com folga para as máquinas.</summary>
        public const float LevelHeight = 2.5f;
        public const int MaxLevels = 5;
        protected const float T = BeltPath.Top;
        /// <summary>Velocidade dos tapetes que entregam e recebem as peças.</summary>
        protected const float BeltSpeed = 1.6f;
        /// <summary>Folga entre a peça à espera e a ponta do tapete.</summary>
        public const float StopGap = 0.012f;
        protected static readonly int[] Sides = { -1, 1 };

        public static readonly string[] Names = { "Mesa", "Garfos", "Espiral", "Rampas" };
        public static readonly string[] About =
        {
            "Elevador de plataforma. Uma mesa de rolos sobe e desce e leva uma peça de cada vez. É o mais simples e o mais lento.",
            "Elevador contínuo de garfos. Os garfos andam sempre à roda, presos a correntes: apanham a peça a subir, passam por cima e pousam-na a descer, em qualquer nível.",
            "Transportador em espiral. Um tapete de lâminas às voltas de uma coluna, sem parar. Só anda num sentido: para subir e descer são precisas duas.",
            "Tapete inclinado com travessas, que seguram a peça na subida. É o que leva mais peças, mas cada rampa só liga um nível ao seguinte."
        };

        /// <summary>Só anda num sentido, escolhido quando se monta?</summary>
        public static bool OneWay(LiftKind k) => k == LiftKind.Espiral || k == LiftKind.Rampas;

        /// <summary>Este tipo de elevador leva peças de um nível para o outro?</summary>
        public static bool CanGo(LiftKind k, bool down, int from, int to) => k switch
        {
            LiftKind.Espiral => down ? to < from : to > from,
            LiftKind.Rampas => to == from + (down ? -1 : 1),
            _ => to != from
        };

        public static Lift Make(LiftKind k, int levels, bool down, Transform parent, Vector3 at, int dir) => k switch
        {
            LiftKind.Garfos => new CarrierLift(levels, parent, at, dir),
            LiftKind.Espiral => new SpiralLift(levels, down, parent, at, dir),
            LiftKind.Rampas => new RampLift(levels, down, parent, at, dir),
            _ => new PartLift(levels, parent, at, dir)
        };

        /// <summary>Há lugar no tapete de saída deste nível?</summary>
        public Func<int, bool> ExitFree = _ => true;
        /// <summary>A peça passou a borda do elevador neste nível; o último valor é quanto já andou para lá dela.</summary>
        public Action<int, PartItem, float> Leave;

        public readonly int levels;
        /// <summary>Peças à espera em cada nível. Quem usa o elevador mantém isto em dia.</summary>
        public readonly int[] Waiting;
        public int Delivered { get; private set; }
        /// <summary>Segundos em que esteve parado à espera de uma saída ou por segurança.</summary>
        public float Stopped { get; protected set; }

        /// <summary>Do meio à ponta dos tapetes, ao longo do percurso.</summary>
        public float Edge { get; protected set; } = 0.5f;
        /// <summary>Buraco que precisa em cada piso: meio comprimento, e até onde vai para a frente e para trás.</summary>
        public float HoleHalf { get; protected set; } = 0.5f;
        public float HoleFront { get; protected set; } = 0.5f;
        public float HoleBack { get; protected set; } = -1;
        /// <summary>Até onde deve ir o piso, para a frente e para trás.</summary>
        public float DeckFront { get; protected set; } = 1.25f;
        public float DeckBack { get; protected set; } = -1.7f;

        protected readonly Transform root;
        readonly Transform[] blades;
        readonly GameObject[] go, wait;
        /// <summary>Peça que a vista acompanha: a primeira que entrou depois de a anterior sair.</summary>
        PartItem seen;
        Vector3 seenAt;

        protected Lift(string name, int levels, Transform parent, Vector3 at, int dir)
        {
            this.levels = Mathf.Clamp(levels, 1, MaxLevels);
            Waiting = new int[this.levels];
            blades = new Transform[this.levels];
            go = new GameObject[this.levels];
            wait = new GameObject[this.levels];
            root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = at;
            root.localRotation = Dir.Yaw(dir);
            seenAt = root.TransformPoint(new Vector3(0, T, 0));
        }

        /// <summary>O que está a fazer agora, para o painel.</summary>
        public abstract string Status { get; }
        /// <summary>As peças que estão dentro do elevador.</summary>
        public abstract IEnumerable<PartItem> Items { get; }
        /// <summary>Sítio a acompanhar com a vista, no mundo.</summary>
        public virtual Vector3 Focus => seen != null ? seenAt = seen.t.position : seenAt;

        /// <summary>
        /// A primeira peça do nível está encostada ao batente e quer entrar. Devolve true quando pode avançar já;
        /// a partir daí tem de andar à velocidade dos tapetes e acabar em Enter.
        /// </summary>
        public abstract bool Request(int level, PartItem next);
        /// <summary>O meio da peça chegou à ponta do tapete. Daqui para a frente é o elevador que a leva.</summary>
        public abstract void Enter(PartItem item, int level, int target, float overshoot);
        public abstract void Tick(float dt);

        protected void Watch(PartItem item) => seen ??= item;

        protected void Deliver(int level, PartItem item, float past)
        {
            if (item == seen) { seenAt = seen.t.position; seen = null; }
            Delivered++;
            Leave?.Invoke(level, item, past);
        }

        protected static float Half(PartItem p) => p.Shape.size.z * 0.5f * PartItem.Scale;

        /// <summary>O que falta a uma peça para ir do batente até à ponta do tapete, em segundos.</summary>
        protected static float ToEdge(PartItem p) => (Half(p) + StopGap) / BeltSpeed;

        protected void Put(PartItem p, Vector3 at, Quaternion turn) =>
            p.t.SetPositionAndRotation(root.TransformPoint(at), root.rotation * turn);

        // ---------- Entrada de cada nível: batente, sensor e semáforo ----------

        /// <summary>Batente que sobe à frente da peça, com a chapa e o cilindro que o seguram. z é onde fica a chapa.</summary>
        protected void Gate(Kit k, int l, float z, float post)
        {
            float y = l * LevelHeight;
            k.Box(new Vector3(0, y + T - 0.15f, z + 0.006f), new Vector3(0.9f, 0.09f, 0.012f), Pal.Charcoal, 0.003f);
            k.Cyl(new Vector3(0, y + T - 0.34f, z + 0.01f), 0.012f, 0.012f, 0.16f, 8, Pal.SteelLight);
            // Sensor que vê a peça encostada ao batente, e o refletor do outro lado do tapete.
            k.Box(new Vector3(0.455f, y + T + 0.08f, z - 0.07f), new Vector3(0.026f, 0.1f, 0.026f), Pal.SteelDark);
            k.Box(new Vector3(0.455f, y + T + 0.15f, z - 0.07f), new Vector3(0.045f, 0.05f, 0.05f), Pal.Charcoal, 0.005f);
            k.Box(new Vector3(0.431f, y + T + 0.15f, z - 0.07f), new Vector3(0.004f, 0.014f, 0.014f), Pal.GlowRed);
            k.Box(new Vector3(-0.455f, y + T + 0.1f, z - 0.07f), new Vector3(0.02f, 0.14f, 0.03f), Pal.SteelLight);
            // Semáforo, com as duas luzes apagadas.
            k.Box(new Vector3(0.585f, y + 1.27f, post), new Vector3(0.06f, 0.24f, 0.12f), Pal.Charcoal, 0.01f);
            foreach (int s in Sides) k.Rod(new Vector3(0.612f, y + 1.27f + s * 0.055f, post), new Vector3(0.618f, y + 1.27f + s * 0.055f, post), 0.04f, 12, Pal.SteelDark);

            blades[l] = new Kit().Box(Vector3.zero, new Vector3(0.66f, 0.1f, 0.014f), Pal.Orange, 0.004f)
                .Box(new Vector3(0, 0.03f, -0.009f), new Vector3(0.6f, 0.03f, 0.006f), Pal.Rubber).Build("Batente", root).transform;
            blades[l].localPosition = new Vector3(0, y + T + 0.035f, z + 0.019f);
            go[l] = Lamp("Verde", y + 1.27f - 0.055f, post, Pal.GlowGreen);
            wait[l] = Lamp("Vermelho", y + 1.27f + 0.055f, post, Pal.GlowRed);
            go[l].SetActive(false);
        }

        GameObject Lamp(string name, float y, float z, int color) =>
            new Kit().Rod(new Vector3(0.612f, y, z), new Vector3(0.624f, y, z), 0.036f, 12, color).Build(name, root);

        /// <summary>Poste amarelo com a placa do número do nível, virada para quem vê.</summary>
        protected static void Sign(Kit k, int l, float z)
        {
            float y = l * LevelHeight;
            k.Cyl(new Vector3(0.56f, y, z), 0.018f, 0.018f, 1.9f, 8, Pal.Yellow);
            k.Box(new Vector3(0.56f, y + 0.01f, z), new Vector3(0.1f, 0.02f, 0.1f), Pal.SteelDark);
            k.At(new Vector3(0.585f, y + 1.68f, z), Quaternion.LookRotation(Vector3.left, Vector3.up));
            k.Box(Vector3.zero, new Vector3(0.42f, 0.42f, 0.02f), Pal.Yellow, 0.006f);
            Digit(k, l + 1, new Vector3(0, 0, -0.012f), 0.29f, Pal.Charcoal);
            k.Reset();
        }

        /// <summary>Corrimão com rodapé, entre dois pontos de um piso.</summary>
        protected static void Rail(Kit k, Vector3 a, Vector3 b)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 1.1f));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)n);
                k.Cyl(p, 0.018f, 0.018f, 1.07f, 8, Pal.Yellow);
                k.Box(p + Vector3.up * 0.01f, new Vector3(0.1f, 0.02f, 0.1f), Pal.SteelDark);
            }
            foreach (float h in new[] { 0.56f, 1.07f }) k.Rod(a + Vector3.up * h, b + Vector3.up * h, 0.016f, 8, Pal.Yellow);
            Vector3 d = b - a;
            k.Box((a + b) * 0.5f + Vector3.up * 0.06f, new Vector3(Mathf.Abs(d.x) + 0.01f, 0.1f, Mathf.Abs(d.z) + 0.01f), Pal.Yellow);
        }

        /// <summary>Sobe ou desce o batente de um nível e acende a luz certa.</summary>
        protected void Open(int l, bool open, bool green, float dt)
        {
            if (!blades[l]) return;
            Slide(blades[l], l * LevelHeight + T + (open ? -0.075f : 0.035f), dt);
            if (go[l].activeSelf != green) { go[l].SetActive(green); wait[l].SetActive(!green); }
        }

        /// <summary>Leva um batente até à altura y em cerca de 0,15 s.</summary>
        protected static void Slide(Transform t, float y, float dt)
        {
            var p = t.localPosition;
            p.y = Mathf.MoveTowards(p.y, y, dt * 0.9f);
            t.localPosition = p;
        }

        /// <summary>Algarismo de 1 a 5 feito de barras, virado para -z.</summary>
        static void Digit(Kit k, int n, Vector3 c, float h, int color)
        {
            // Barras: a cima, b direita em cima, c direita em baixo, d baixo, e esquerda em baixo, f esquerda em cima, g meio.
            string on = n switch { 1 => "bc", 2 => "abged", 3 => "abgcd", 4 => "fgbc", _ => "afgcd" };
            float w = h * 0.55f, t = h * 0.17f, u = (h - t) * 0.5f, x = (w - t) * 0.5f;
            void Bar(char id, float bx, float by, float sx, float sy)
            {
                if (on.IndexOf(id) >= 0) k.Box(c + new Vector3(n == 1 ? 0 : bx, by, 0), new Vector3(sx, sy, 0.006f), color);
            }
            Bar('a', 0, u, w, t);
            Bar('g', 0, 0, w, t);
            Bar('d', 0, -u, w, t);
            Bar('b', x, u * 0.5f, t, u + t);
            Bar('c', x, -u * 0.5f, t, u + t);
            Bar('f', -x, u * 0.5f, t, u + t);
            Bar('e', -x, -u * 0.5f, t, u + t);
        }

        // ---------- Formas compridas ----------

        /// <summary>Barra de secção retangular que segue uma fila de secções de 4 cantos, com as pontas tapadas.</summary>
        protected static void Sweep(Kit k, int color, List<Vector3[]> rings)
        {
            for (int i = 0; i < rings.Count; i++)
            {
                var b = rings[i];
                Vector3 mid = (b[0] + b[1] + b[2] + b[3]) * 0.25f;
                if (i == 0) Quad(k, color, rings.Count > 1 ? rings[1][0] - b[0] + mid : mid, b[0], b[1], b[2], b[3]);
                if (i == rings.Count - 1 && i > 0) Quad(k, color, rings[i - 1][0] - b[0] + mid, b[0], b[1], b[2], b[3]);
                if (i == 0) continue;
                var a = rings[i - 1];
                for (int e = 0; e < 4; e++) Quad(k, color, mid, a[e], a[(e + 1) & 3], b[(e + 1) & 3], b[e]);
            }
        }

        /// <summary>Face virada para longe de inside.</summary>
        static void Quad(Kit k, int color, Vector3 inside, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), a - inside) < 0) k.Face(color, d, c, b, a);
            else k.Face(color, a, b, c, d);
        }

        /// <summary>
        /// Faixa de tapete: pares de pontos esquerda-direita seguidos, cada um com o lado para onde está virado e o
        /// caminho andado até ali. A textura dá uma volta por cada unidade de caminho.
        /// </summary>
        protected static Mesh Ribbon(List<(Vector3 left, Vector3 right, Vector3 up, float way)> line)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var c = new List<Color>();
            var tr = new List<int>();
            foreach (var p in line)
            {
                int q = v.Count;
                v.Add(p.left);
                v.Add(p.right);
                for (int i = 0; i < 2; i++) { n.Add(p.up); uv.Add(new Vector2(i, p.way)); c.Add(Color.black); }
                if (q == 0) continue;
                bool ok = Vector3.Dot(Vector3.Cross(v[q] - v[q - 2], v[q - 1] - v[q - 2]), n[q]) > 0;
                tr.AddRange(ok ? new[] { q - 2, q, q - 1, q, q + 1, q - 1 } : new[] { q - 2, q - 1, q, q, q - 1, q + 1 });
            }
            var m = new Mesh { name = "Tela" };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetUVs(1, uv);
            m.SetColors(c);
            m.SetTriangles(tr, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>Percurso no plano (z, y), feito de retas com os cantos arredondados. Pode ser fechado.</summary>
    internal sealed class Track
    {
        /// <summary>Reta, ou arco quando r não é zero: ponto de partida, direção à partida, centro e sentido.</summary>
        struct Seg { public Vector2 a, d, c; public float at, len, r, turn; }

        readonly List<Seg> segs = new List<Seg>();
        readonly bool closed;
        public float Length { get; private set; }

        /// <summary>
        /// r tem um raio por cada canto. Fechado, o caminho começa a seguir ao primeiro canto; aberto, no primeiro
        /// ponto, e os raios das duas pontas não contam.
        /// </summary>
        public Track(bool closed, Vector2[] p, float[] r)
        {
            this.closed = closed;
            int n = p.Length;
            Vector2 from = closed ? Corner(p, r, 0, out _, out _, out _) : p[0];
            for (int i = 1; i <= (closed ? n : n - 1); i++)
            {
                int j = i % n;
                if (!closed && j == n - 1) { Line(from, p[j]); break; }
                Vector2 to = Corner(p, r, j, out var start, out var centre, out float turn);
                Line(from, start);
                if (Mathf.Abs(turn) > 1e-4f)
                {
                    var arc = new Seg { a = start, d = (p[j] - p[(j + n - 1) % n]).normalized, c = centre, r = r[j], turn = Mathf.Sign(turn), len = r[j] * Mathf.Abs(turn), at = Length };
                    segs.Add(arc);
                    Length += arc.len;
                }
                from = to;
            }
        }

        void Line(Vector2 a, Vector2 b)
        {
            float len = (b - a).magnitude;
            if (len < 1e-5f) return;
            segs.Add(new Seg { a = a, d = (b - a) / len, len = len, at = Length });
            Length += len;
        }

        /// <summary>Onde começa, onde acaba (o valor devolvido) e onde está o centro do arco de um canto.</summary>
        static Vector2 Corner(Vector2[] p, float[] r, int i, out Vector2 start, out Vector2 centre, out float turn)
        {
            int n = p.Length;
            Vector2 d0 = (p[i] - p[(i + n - 1) % n]).normalized, d1 = (p[(i + 1) % n] - p[i]).normalized;
            turn = Mathf.Atan2(d0.x * d1.y - d0.y * d1.x, Vector2.Dot(d0, d1));
            float t = r[i] * Mathf.Tan(Mathf.Abs(turn) * 0.5f);
            start = p[i] - d0 * t;
            centre = start + new Vector2(-d0.y, d0.x) * (r[i] * Mathf.Sign(turn));
            return p[i] + d1 * t;
        }

        static Vector2 Turn(Vector2 v, float a)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        /// <summary>Sítio e direção depois de andar s. Num percurso aberto continua a direito para lá das pontas.</summary>
        public void At(float s, out Vector2 p, out Vector2 dir)
        {
            if (closed) s = Mathf.Repeat(s, Length);
            int i = 0;
            while (i < segs.Count - 1 && s >= segs[i].at + segs[i].len) i++;
            var g = segs[i];
            float u = s - g.at;
            if (g.r <= 0 || u < 0) { p = g.a + g.d * u; dir = g.d; return; }
            float a = g.turn * Mathf.Min(u, g.len) / g.r;
            p = g.c + Turn(g.a - g.c, a);
            dir = Turn(g.d, a);
        }

        /// <summary>Caminho em cada ponto que é preciso para desenhar as curvas lisas.</summary>
        public List<float> Stops(float step = 0.2f)
        {
            var r = new List<float> { 0 };
            foreach (var g in segs)
            {
                int n = g.r > 0 ? Mathf.Max(1, Mathf.CeilToInt(g.len / g.r / step)) : 1;
                for (int i = 1; i <= n; i++) r.Add(g.at + g.len * i / n);
            }
            return r;
        }
    }

    /// <summary>Corrente de elos que anda num percurso fechado. A mesma malha pode aparecer em vários sítios.</summary>
    internal sealed class ChainLoop
    {
        const int PerLink = 24;
        readonly Track track;
        readonly Mesh mesh;
        readonly Vector3[] v0, n0, v, n;
        readonly int links;
        readonly float pitch;

        public ChainLoop(Track track, float size, Transform parent, params Vector3[] at)
        {
            this.track = track;
            links = Mathf.RoundToInt(track.Length / size / 2) * 2;
            pitch = track.Length / links;
            var k = new Kit();
            for (int i = 0; i < links; i++) k.Box(Vector3.zero, i % 2 == 0 ? new Vector3(0.014f, 0.034f, pitch) : new Vector3(0.026f, 0.026f, pitch), Pal.SteelDark);
            mesh = k.ToMesh("Corrente", out var mats);
            mesh.MarkDynamic();
            v0 = mesh.vertices;
            n0 = mesh.normals;
            v = new Vector3[v0.Length];
            n = new Vector3[n0.Length];
            Roll(0);
            mesh.RecalculateBounds();
            foreach (var p in at) Kit.Show("Corrente", parent, mesh, mats).transform.localPosition = p;
        }

        public void Roll(float s)
        {
            float off = Mathf.Repeat(s, pitch * 2);
            for (int i = 0; i < links; i++)
            {
                track.At(i * pitch + off, out var p, out var d);
                for (int j = i * PerLink; j < (i + 1) * PerLink; j++)
                {
                    Vector3 a = v0[j], b = n0[j];
                    v[j] = new Vector3(a.x, p.y + a.z * d.y + a.y * d.x, p.x + a.z * d.x - a.y * d.y);
                    n[j] = new Vector3(b.x, b.z * d.y + b.y * d.x, b.z * d.x - b.y * d.y);
                }
            }
            const MeshUpdateFlags quick = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            mesh.SetVertices(v, 0, v.Length, quick);
            mesh.SetNormals(n, 0, n.Length, quick);
        }
    }
}
