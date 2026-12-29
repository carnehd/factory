using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Fresa: leva uma ponta com uma certa forma ao longo de um caminho, abre caixas, ou recorta e solta o pedaço.
    /// Tudo em unidades da peça (1 = 100 cm), a partir do meio dela.
    /// </summary>
    public static partial class Mill
    {
        /// <summary>Folga por cima e por baixo da peça, para a ferramenta entrar e sair limpa.</summary>
        const float Overshoot = 0.1f;
        /// <summary>Raio do bico: a zero as faces da ferramenta ficavam sem área.</summary>
        const float Point = 0.0005f;
        /// <summary>Raio do pino liso por baixo da ponta curva, que anda encostado à aresta.</summary>
        public const float Pilot = 0.01f;

        /// <summary>A face onde a fresa trabalha: n aponta para fora (de onde vem a ponta), u e w estão na face.</summary>
        public struct Frame
        {
            public Vector3 n, u, w, c;
            /// <summary>Distância do meio da peça ao sítio mais alto dela e ao mais fundo, vistos do lado da ponta.</summary>
            public float top, under;
            /// <summary>Meia largura da peça ao longo de u e de w.</summary>
            public float eu, ew;
            /// <summary>O mesmo na peça em que o passo foi medido: é por aqui que se conta o tamanho do caminho.</summary>
            public Vector2 half;
            public Vector3 At(Vector2 q, float h) => c + u * q.x + w * q.y + n * h;
            /// <summary>O mesmo com toda a precisão: duas ferramentas encostadas têm de ficar mesmo no mesmo plano.</summary>
            public V3d Exact(Vector2 q, float h) => new V3d(c) + new V3d(u) * q.x + new V3d(w) * q.y + new V3d(n) * h;
            /// <summary>A face depois de a mesa rodar a peça.</summary>
            public Frame Turned(float angle)
            {
                var r = Quaternion.Euler(0, angle, 0);
                var f = this;
                (f.n, f.u, f.w, f.c) = (r * n, r * u, r * w, r * c);
                return f;
            }
        }

        /// <summary>A face vista pela ponta. Repetido à volta, cada corte tem a sua, porque a peça pode não ter os lados iguais.</summary>
        public static Frame FrameOf(PartShape shape, ToolStep s, int copy = 0)
        {
            Vector3 n = s.Direction, e = shape.size * 0.5f, p = Processor.ToolPoint(shape, s);
            Solid.Basis(new V3d(n), out var a, out var b);
            // O contorno e o desenho valem para a face toda: não têm posição nem rotação.
            bool contour = s.path is MillPath.Contorno or MillPath.Desenho;
            var turn = contour ? Quaternion.identity : Quaternion.AngleAxis(s.turn, n);
            Vector3 u = turn * a.ToVector3(), w = turn * b.ToVector3();
            var round = Quaternion.AngleAxis(360f * copy / Copies(s), Vector3.up);
            var f = new Frame { n = round * n, u = round * u, w = round * w, eu = Extent(u, e), ew = Extent(w, e) };
            if (!contour) f.c = round * (p - n * Vector3.Dot(p, n));
            double top = double.MinValue, low = double.MaxValue;
            var d = new V3d(f.n);
            // Repetido de lado, o desenho mede-se em cada face da peça em que foi feito; de cima, roda tal como está.
            bool drawn = s.path == MillPath.Desenho, side = Mathf.Abs(n.y) < 0.7f;
            V3d du = new V3d(side ? f.u : u), dw = new V3d(side ? f.w : w);
            double eu = 0, ew = 0;
            foreach (var q in shape.polys) foreach (var v in q.v)
                {
                    if (drawn) (eu, ew) = (Math.Max(eu, Math.Abs(V3d.Dot(v, du))), Math.Max(ew, Math.Abs(V3d.Dot(v, dw))));
                    double h = V3d.Dot(v, d);
                    if (h > top) top = h;
                    if (h < low) low = h;
                }
            if (drawn) (f.eu, f.ew) = ((float)eu, (float)ew);
            f.half = s.made.x > 0 && s.span.Count > 0 ? s.span[Mathf.Min(copy, s.span.Count - 1)] : new Vector2(f.eu, f.ew);
            f.top = (float)top;
            f.under = -(float)low;
            return f;
        }

        static float Extent(Vector3 d, Vector3 h) => Mathf.Abs(d.x) * h.x + Mathf.Abs(d.y) * h.y + Mathf.Abs(d.z) * h.z;

        public static int Copies(ToolStep s) => s.Turns && !s.Stands ? Mathf.Clamp(s.repeat, 1, 24) : 1;

        public static string Name(ToolStep s) => s.Marks ? s.path.ToString().ToLower().Replace("retangulo", "retângulo").Replace("circulo", "círculo") : s.path == MillPath.Contorno ? "contorno" : s.path == MillPath.Desenho ? "desenho" : s.mill switch { MillMode.Caixa => "caixa", MillMode.Recorte => "recorte", MillMode.Saliencia => "saliência", _ => "rasgo" };

        // ---------- A ponta ----------

        /// <summary>
        /// Silhueta da ponta, de baixo para cima: (altura, raio). Para cima do último ponto segue a direito.
        /// O recorte faz-se sempre com a ponta direita.
        /// </summary>
        public static List<(float z, float r)> Profile(MillTip tip, float r, float point = Point, float pilot = Pilot)
        {
            var l = new List<(float, float)>();
            switch (tip)
            {
                case MillTip.Bola:
                    for (int i = 0; i <= 6; i++) { float a = i * 15 * Mathf.Deg2Rad; l.Add((r * (1 - Mathf.Cos(a)), Mathf.Max(point, r * Mathf.Sin(a)))); }
                    break;
                case MillTip.Bico:
                    l.Add((0, point));
                    l.Add((r, r));
                    break;
                case MillTip.Curva:
                    // O contrário da bola: deixa na peça um quarto de círculo.
                    for (int i = 0; i <= 5; i++) { float a = i * 18 * Mathf.Deg2Rad; l.Add((r * Mathf.Sin(a), pilot + r * (1 - Mathf.Cos(a)))); }
                    break;
                default:
                    l.Add((0, r));
                    break;
            }
            return l;
        }

        static List<(float z, float r)> Profile(ToolStep s) => Profile(s.Square ? MillTip.Direita : s.form, s.diameter * 0.5f);

        /// <summary>Raio da silhueta a uma altura da ponta.</summary>
        public static float RadiusAt(List<(float z, float r)> l, float z)
        {
            for (int i = 1; i < l.Count; i++) if (z < l[i].z) return Mathf.Lerp(l[i - 1].r, l[i].r, Mathf.InverseLerp(l[i - 1].z, l[i].z, z));
            return l[l.Count - 1].r;
        }

        /// <summary>Raio que a ponta corta à superfície, com a profundidade pedida: é o que dá a largura do corte.</summary>
        static float Wide(ToolStep s) => RadiusAt(Profile(s), s.mill == MillMode.Recorte ? 1 : s.depth);

        /// <summary>No contorno, a profundidade que faz a forma inteira da ponta.</summary>
        public static float FullDepth(ToolStep s) => s.diameter * 0.5f;

        // ---------- O caminho ----------

        /// <summary>Metade do comprimento e da largura do caminho. No círculo, os dois são o raio.</summary>
        static Vector2 Half(Frame f, ToolStep s) => s.path == MillPath.Circulo
            ? Vector2.one * s.size.x * Mathf.Min(f.half.x, f.half.y)
            : new Vector2(s.size.x * f.half.x, s.size.z * f.half.y);

        static bool Through(Frame f, ToolStep s) => s.mill == MillMode.Recorte || s.depth >= f.top + f.under - 1e-3f;

        /// <summary>Até onde a ponta desce, contado do meio da peça. O recorte passa sempre de lado a lado.</summary>
        static float Bottom(Frame f, ToolStep s)
        {
            if (!Through(f, s)) return f.top - s.depth;
            var l = Profile(s);
            return -f.under - Overshoot - l[l.Count - 1].z;
        }

        /// <summary>O mesmo, para mostrar: a atravessar a peça, a ponta para mesmo por baixo dela, por cima dos rolos.</summary>
        public static float Reach(Frame f, ToolStep s) => Mathf.Max(Bottom(f, s), -f.under - 0.005f);

        /// <summary>Cada passagem desce no máximo a largura da ponta. Mais fundo pede mais passagens.</summary>
        public static int Passes(float depth, float width) => Mathf.Clamp(Mathf.CeilToInt(depth / Mathf.Max(0.01f, width) - 0.01f), 1, 6);

        /// <summary>Passagens de um passo, sem saber a peça: o recorte conta como meio metro.</summary>
        public static int Passes(ToolStep s) => s.Marks ? 1 : Passes(s.mill == MillMode.Recorte ? 0.5f : s.depth, s.diameter);

        /// <summary>
        /// Arestas à volta da face mais alta, incluindo as dos furos, em voltas seguidas. O material fica à esquerda.
        /// Sem uma face direita desse lado (uma bola, um bico), não há nenhuma.
        /// </summary>
        public static List<(Vector2 a, Vector2 b)> Edges(PartShape shape, Frame f)
        {
            var raw = new List<(Vector2 a, Vector2 b)>();
            V3d n = new V3d(f.n), u = new V3d(f.u), w = new V3d(f.w);
            foreach (var p in shape.polys)
            {
                if (V3d.Dot(p.plane.n, n) < 0.9999 || V3d.Dot(p.v[0], n) < f.top - 1e-3) continue;
                for (int i = 0; i < p.v.Length; i++)
                {
                    V3d a = p.v[i], b = p.v[(i + 1) % p.v.Length];
                    raw.Add((new Vector2((float)V3d.Dot(a, u), (float)V3d.Dot(a, w)), new Vector2((float)V3d.Dot(b, u), (float)V3d.Dot(b, w))));
                }
            }
            // A face pode estar feita de vários polígonos: onde dois se tocam não há aresta.
            var open = new List<(Vector2 a, Vector2 b)>();
            var bits = new List<(float from, float to)>();
            foreach (var (a, b) in raw)
            {
                float len = Vector2.Distance(a, b);
                if (len < 1e-5f) continue;
                Vector2 d = (b - a) / len;
                bits.Clear();
                bits.Add((0, len));
                foreach (var (c, e) in raw)
                {
                    float back = Vector2.Dot(e - c, d);
                    if (back >= 0 || Off(c - a, d) > 2e-4f || Off(e - a, d) > 2e-4f) continue;
                    float x0 = Vector2.Dot(e - a, d), x1 = Vector2.Dot(c - a, d);
                    for (int i = bits.Count - 1; i >= 0; i--)
                    {
                        var (from, to) = bits[i];
                        if (x1 <= from || x0 >= to) continue;
                        bits.RemoveAt(i);
                        if (x0 > from) bits.Add((from, x0));
                        if (x1 < to) bits.Add((x1, to));
                    }
                }
                foreach (var (from, to) in bits) if (to - from > 1e-3f) open.Add((a + d * from, a + d * to));
            }
            // Segue as arestas umas às outras e junta as que continuam a direito.
            var chain = new List<(Vector2 a, Vector2 b)>();
            while (open.Count > 0)
            {
                int next = chain.Count == 0 ? 0 : open.FindIndex(o => Vector2.Distance(o.a, chain[chain.Count - 1].b) < 2e-3f);
                var o1 = open[Mathf.Max(0, next)];
                open.RemoveAt(Mathf.Max(0, next));
                if (next >= 0 && chain.Count > 0)
                {
                    var last = chain[chain.Count - 1];
                    if (Vector2.Dot((last.b - last.a).normalized, (o1.b - o1.a).normalized) > 0.99999f) { chain[chain.Count - 1] = (last.a, o1.b); continue; }
                }
                chain.Add(o1);
            }
            return chain;
        }

        static float Off(Vector2 p, Vector2 d) => Mathf.Abs(p.x * d.y - p.y * d.x);

        /// <summary>
        /// Um troço reto do caminho. Numa curva suave a ponta corta até à meia-esquadria com o troço seguinte (fromJoin, toJoin),
        /// para não se sobreporem; nas outras pontas o rasto acaba redondo.
        /// </summary>
        sealed class Leg
        {
            public Vector2 a, b, right, fromJoin, toJoin;
            /// <summary>Num desenho, o troço que vem a seguir.</summary>
            public Leg next;
            /// <summary>Quanto o centro da ponta anda para a direita da linha.</summary>
            public float off;
            public Vector2 Start => a + (fromJoin == default ? right : fromJoin) * off;
            public Vector2 End => b + (toJoin == default ? right : toJoin) * off;

            /// <summary>Contorno do rasto com este raio de ponta.</summary>
            public List<Vector2> Outline(float r)
            {
                var pts = new List<Vector2>();
                Tail(pts, b, toJoin, r, -90);
                Tail(pts, a, fromJoin, r, 90);
                return pts;
            }

            void Tail(List<Vector2> pts, Vector2 p, Vector2 join, float r, float from)
            {
                float side = from < 0 ? 1 : -1;
                if (join != default) { pts.Add(p + join * (off + side * r)); pts.Add(p + join * (off - side * r)); return; }
                var d = new Vector2(-right.y, right.x);
                for (int i = 0; i <= 6; i++)
                {
                    float t = (from + i * 30) * Mathf.Deg2Rad;
                    pts.Add(p + right * off + (d * Mathf.Cos(t) - right * Mathf.Sin(t)) * r);
                }
            }

            /// <summary>Lados do contorno que encostam ao troço vizinho.</summary>
            public int[] Joins => toJoin != default ? fromJoin != default ? new[] { 0, 2 } : new[] { 0 } : fromJoin != default ? new[] { 7 } : None;

            /// <summary>Com esta largura, os dois lados do rasto ainda andam para a frente?</summary>
            public bool Fits(float r)
            {
                Vector2 d = (b - a).normalized, from = fromJoin == default ? right : fromJoin, to = toJoin == default ? right : toJoin;
                return Vector2.Dot(b + to * (off + r) - a - from * (off + r), d) > 2e-3f && Vector2.Dot(b + to * (off - r) - a - from * (off - r), d) > 2e-3f;
            }
        }

        static readonly int[] None = new int[0];

        /// <summary>Troços por onde passa o centro da ponta, no plano da face.</summary>
        static List<Leg> Line(PartShape shape, Frame f, ToolStep s)
        {
            var l = new List<Leg>();
            float off = 0;
            void Add(Vector2 a, Vector2 b) { var d = (b - a).normalized; l.Add(new Leg { a = a, b = b, right = new Vector2(d.y, -d.x), off = off }); }
            var h = Half(f, s);
            if (s.path == MillPath.Reta) Add(new Vector2(-h.x, 0), new Vector2(h.x, 0));
            else if (s.path == MillPath.Desenho)
            {
                var rim = s.form == MillTip.Curva && !s.Square ? Edges(shape, f) : null;
                foreach (var stroke in MillDrawing.Strokes(s, f.half))
                {
                    var p = stroke.pts;
                    int from = l.Count;
                    // Um ponto sozinho é um furo com a forma da ponta.
                    if (p.Count == 1) { off = 0; Add(p[0] - Vector2.right * 2e-3f, p[0] + Vector2.right * 2e-3f); continue; }
                    for (int i = 0; i < (stroke.closed ? p.Count : p.Count - 1); i++)
                    {
                        Vector2 a = p[i], b = p[(i + 1) % p.Count];
                        off = rim == null ? 0 : Along(rim, a, b);
                        Add(a, b);
                        if (l.Count - from > 1) l[l.Count - 2].next = l[l.Count - 1];
                    }
                    if (stroke.closed) l[l.Count - 1].next = l[from];
                }
            }
            else if (s.path == MillPath.Contorno)
            {
                // A ponta curva anda por fora, com o pino encostado à aresta. As outras andam com o centro em cima dela.
                if (s.form == MillTip.Curva) off = Pilot;
                foreach (var (a, b) in Edges(shape, f)) Add(a, b);
            }
            else
            {
                var pts = s.path == MillPath.Retangulo ? new List<Vector2> { new Vector2(-h.x, -h.y), new Vector2(h.x, -h.y), new Vector2(h.x, h.y), new Vector2(-h.x, h.y) } : Circle(h.x, 24);
                for (int i = 0; i < pts.Count; i++) Add(pts[i], pts[(i + 1) % pts.Count]);
            }
            var tip = Profile(s);
            Join(l, tip[tip.Count - 1].r, s.path == MillPath.Desenho);
            return l;
        }

        /// <summary>Junta os troços que se seguem uns aos outros numa curva suave.</summary>
        /// <param name="linked">Só os que sabem qual vem a seguir.</param>
        static void Join(List<Leg> l, float wide, bool linked)
        {
            foreach (var p in l)
                foreach (var q in l)
                {
                    if (p == q || p.off != q.off || linked && p.next != q || Vector2.Distance(p.b, q.a) > 2e-3f || Vector2.Dot(p.right, q.right) < 0.85f) continue;
                    var join = (p.right + q.right) / (1 + Vector2.Dot(p.right, q.right));
                    // As duas pontas têm de acabar no mesmo sítio, senão ficava uma fresta entre os troços.
                    q.a = p.b;
                    (p.toJoin, q.fromJoin) = (join, join);
                    break;
                }
            // Uma ponta larga de mais para a curva: esses troços ficam com as pontas redondas, por cima dos vizinhos.
            foreach (var p in l.FindAll(p => !p.Fits(wide))) p.fromJoin = p.toJoin = default;
        }

        /// <summary>
        /// Uma linha desenhada em cima de uma aresta: a ponta curva desvia-se para fora, para o pino não comer a peça.
        /// Noutro sítio qualquer anda com o centro na linha.
        /// </summary>
        static float Along(List<(Vector2 a, Vector2 b)> rim, Vector2 a, Vector2 b)
        {
            float len = Vector2.Distance(a, b);
            var d = (b - a) / len;
            foreach (var (c, e) in rim)
            {
                if (Off(c - a, d) > 3e-3f || Off(e - a, d) > 3e-3f) continue;
                float x0 = Vector2.Dot(c - a, d), x1 = Vector2.Dot(e - a, d);
                if (Mathf.Min(len, Mathf.Max(x0, x1)) - Mathf.Max(0, Mathf.Min(x0, x1)) > 0.01f) return x1 > x0 ? Pilot : -Pilot;
            }
            return 0;
        }

        /// <summary>O que o centro da ponta percorre em cada passagem. Entre uma volta e a seguinte vai pelo ar.</summary>
        public sealed class Route
        {
            readonly List<Vector2> pts = new List<Vector2>();
            readonly HashSet<int> air = new HashSet<int>();
            float total;
            public bool Empty => pts.Count == 0;
            public float Length => total;

            /// <summary>Numa caixa, um só contorno para o que já está varrido ao passar por um ponto do caminho (e o ponto de onde falta seguir).</summary>
            readonly List<(int at, int from, Func<float, List<Vector2>> outline)> ahead = new List<(int, int, Func<float, List<Vector2>>)>(), behind = new List<(int, int, Func<float, List<Vector2>>)>();
            /// <summary>Troços da borda, no fim do caminho de uma caixa retangular.</summary>
            const int Rim = 5;
            public void Swept(int at, int from, Func<float, List<Vector2>> outline, bool reverse = false) => (reverse ? behind : ahead).Add((at, from, outline));

            /// <summary>Os troços a cortar já percorridos: "on" diz que o troço continua o anterior.</summary>
            public List<(Vector2 a, Vector2 b, bool on)> Walked(float part, bool reverse, out Func<float, List<Vector2>> whole)
            {
                var l = new List<(Vector2, Vector2, bool)>();
                whole = null;
                float goal = Mathf.Clamp01(part) * total, was = 0;
                int n = pts.Count, from = 0, last = 0, best = 0;
                Vector2 At(int i) => pts[reverse ? n - 1 - i : i];
                // Até onde já chegou, em pontos.
                for (float d = 0; last + 1 < n; last++) { d += Vector2.Distance(At(last), At(last + 1)); if (d > goal + 1e-6f) break; }
                foreach (var (at, start, outline) in reverse ? behind : ahead) if (at <= last && at > best) (best, from, whole) = (at, start, outline);
                // De volta começa pela borda, que só fica dentro do contorno quando a caixa está toda varrida.
                int rim = reverse && whole != null && from < int.MaxValue ? Rim : 0;
                bool on = false;
                for (int i = 1; i < n && was < goal; i++)
                {
                    Vector2 a = At(i - 1), b = At(i);
                    float d = Vector2.Distance(a, b);
                    if (d < 1e-6f) continue;
                    bool flying = air.Contains(reverse ? n - i : i);
                    bool cuts = (i > from || i <= rim) && !flying;
                    if (cuts) l.Add((a, Vector2.Lerp(a, b, (goal - was) / d), on));
                    on = cuts;
                    was += d;
                }
                return l;
            }

            public void To(Vector2 p, bool flying = false)
            {
                if (pts.Count > 0) total += Vector2.Distance(pts[pts.Count - 1], p);
                if (flying && pts.Count > 0) air.Add(pts.Count);
                pts.Add(p);
            }

            /// <summary>Ponto ao longo do caminho, de 0 a 1, a velocidade constante. <paramref name="lift"/> é quanto vai levantada.</summary>
            public Vector2 At(float t, out float lift)
            {
                lift = 0;
                if (Empty) { lift = 1; return Vector2.zero; }
                float goal = Mathf.Clamp01(t) * total;
                for (int i = 1; i < pts.Count; i++)
                {
                    float d = Vector2.Distance(pts[i - 1], pts[i]);
                    if (goal <= d && d > 1e-6f)
                    {
                        float k = goal / d;
                        if (air.Contains(i)) lift = Mathf.SmoothStep(0, 1, Mathf.Min(k, 1 - k) * 6);
                        return Vector2.Lerp(pts[i - 1], pts[i], k);
                    }
                    goal -= d;
                }
                return pts[pts.Count - 1];
            }
        }

        public static Route RouteOf(PartShape shape, Frame f, ToolStep s)
        {
            var r = new Route();
            if (s.mill == MillMode.Recorte && s.path == MillPath.Reta)
            {
                // Atravessa a peça toda: é o que a deixa em dois pedaços.
                float far = f.eu + s.diameter * 0.5f + 0.02f, mid = Vector3.Dot(f.c, f.u);
                r.To(new Vector2(-far - mid, 0));
                r.To(new Vector2(far - mid, 0));
                return r;
            }
            if (s.Stands) { Clear(r, shape, f, s); return r; }
            if (!IsPocket(s))
            {
                if (s.path == MillPath.Desenho && s.mill == MillMode.Caixa) Fill(r, f, s);
                foreach (var leg in Line(shape, f, s))
                {
                    Vector2 a = leg.Start, b = leg.End;
                    if (r.Empty) r.To(a); else if (Vector2.Distance(r.At(1, out _), a) > 0.03f) r.To(a, true);
                    r.To(b);
                }
                return r;
            }
            // A caixa varre o meio e acaba pela borda.
            var h = Half(f, s);
            float wide = Wide(s), step = Mathf.Max(0.01f, wide * 1.6f);
            if (s.path == MillPath.Retangulo)
            {
                float x = Mathf.Max(0, h.x - wide), y = Mathf.Max(0, h.y - wide);
                int rows = Mathf.Max(1, Mathf.CeilToInt(2 * y / step));
                for (int i = 0; i <= rows; i++)
                {
                    float yy = -y + 2 * y * i / rows, from = i % 2 == 0 ? -x : x;
                    r.To(new Vector2(from, yy));
                    r.To(new Vector2(-from, yy));
                    // Varrido até esta linha, visto de um lado e do outro.
                    Vector2 low = new Vector2(0, (yy - y) / 2), high = new Vector2(0, (yy + y) / 2);
                    float wx = Mathf.Max(0.002f, x), a = Mathf.Max(0.002f, (yy + y) / 2), b = Mathf.Max(0.002f, (y - yy) / 2);
                    r.Swept(2 * i + 1, i == rows ? int.MaxValue : 2 * i + 1, q => RoundRect(wx, a, q).ConvertAll(p => p + low));
                    r.Swept(2 * (rows - i) + 6, i == 0 ? int.MaxValue : 2 * (rows - i) + 6, q => RoundRect(wx, b, q).ConvertAll(p => p + high), true);
                }
                r.To(new Vector2(-x, y));
                r.To(new Vector2(-x, -y));
                r.To(new Vector2(x, -y));
                r.To(new Vector2(x, y));
                r.To(new Vector2(-x, y));
                return r;
            }
            float R = Mathf.Max(0, h.x - wide);
            int turns = Mathf.Max(1, Mathf.CeilToInt(R / step)), n = turns * 16;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, a = t * turns * Mathf.PI * 2;
                r.To(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * R * t);
            }
            // Uma volta depois, o que a volta anterior abriu já é um círculo cheio.
            for (int i = 1; i < turns; i++) { float at = R * i / turns; r.Swept((i + 1) * 16, i * 16, q => Circle(at + q, 24)); }
            foreach (var p in Circle(R, 24)) r.To(p);
            r.To(new Vector2(R, 0));
            return r;
        }

        /// <summary>Varre por dentro as linhas desenhadas, antes de acabar pela borda.</summary>
        static void Fill(Route r, Frame f, ToolStep s)
        {
            var strokes = MillDrawing.Strokes(s, f.half);
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var l in strokes) foreach (var p in l.pts) (lo, hi) = (Mathf.Min(lo, p.y), Mathf.Max(hi, p.y));
            if (hi <= lo) return;
            int rows = Mathf.Clamp(Mathf.CeilToInt((hi - lo) / Mathf.Max(0.02f, s.diameter * 0.8f)), 1, 40);
            var xs = new List<float>();
            var last = Vector2.positiveInfinity;
            for (int i = 0; i < rows; i++)
            {
                float y = Mathf.Lerp(lo, hi, (i + 0.5f) / rows);
                xs.Clear();
                foreach (var l in strokes)
                    for (int k = 0; k < l.pts.Count; k++)
                    {
                        Vector2 a = l.pts[k], b = l.pts[(k + 1) % l.pts.Count];
                        if (a.y > y != b.y > y) xs.Add(Mathf.Lerp(a.x, b.x, (y - a.y) / (b.y - a.y)));
                    }
                xs.Sort();
                if (i % 2 == 1) xs.Reverse();
                for (int k = 0; k + 1 < xs.Count; k += 2)
                {
                    var from = new Vector2(xs[k], y);
                    r.To(from, !r.Empty && Vector2.Distance(last, from) > s.diameter * 1.5f);
                    r.To(last = new Vector2(xs[k + 1], y));
                }
            }
        }

        static bool IsPocket(ToolStep s) => s.mill == MillMode.Caixa && (s.path == MillPath.Retangulo || s.path == MillPath.Circulo);

        // ---------- O que a ponta tira ----------

        /// <summary>Os sólidos convexos que a fresa tira à peça, já repetidos à volta dela.</summary>
        public static List<List<Poly>> Cutters(PartShape shape, ToolStep s)
        {
            var list = new List<List<Poly>>();
            for (int k = 0; k < Copies(s); k++) Add(list, shape, s, k, null);
            return list;
        }

        /// <summary>Só os de uma das voltas.</summary>
        internal static List<List<Poly>> CuttersOf(PartShape shape, ToolStep s, int k) { var list = new List<List<Poly>>(); Add(list, shape, s, k, null); return list; }

        /// <param name="level">Altura a que a ponta anda. Null é o fundo do corte.</param>
        static void Add(List<List<Poly>> list, PartShape shape, ToolStep s, int k, float? level)
        {
                var f = FrameOf(shape, s, k);
                float bottom = level ?? Bottom(f, s);
                if (s.Stands) { AddBoss(list, shape, f, s, bottom); return; }
                var paths = new List<(Func<float, List<Vector2>> outline, int[] joins)>();
                if (IsPocket(s))
                {
                    // Os cantos de dentro ficam redondos, com a largura da ponta.
                    var h = Half(f, s);
                    float wide = Wide(s), x = Mathf.Max(0.002f, h.x - wide), y = Mathf.Max(0.002f, h.y - wide);
                    if (h.x < 0.005f || h.y < 0.005f) return;
                    if (s.path == MillPath.Retangulo) paths.Add((r => RoundRect(x, y, r), None)); else paths.Add((r => Circle(x + r, 24), None));
                }
                else foreach (var leg in Line(shape, f, s)) paths.Add((leg.Outline, leg.Joins));
                Sweep(list, paths, f, Profile(s), bottom, s.form is MillTip.Bola or MillTip.Curva);
                if (s.path == MillPath.Desenho && s.mill == MillMode.Caixa && paths.Count > 0)
                {
                    // O meio da caixa desenhada; a borda já a fez a ponta, a seguir a linha.
                    var inside = new List<List<Vector2>>();
                    MillDrawing.Areas(MillDrawing.Strokes(s, f.half), Far, inside, null);
                    Prisms(list, inside, f, bottom);
                }
        }

        const float Far = 4;

        static void Prisms(List<List<Poly>> list, List<List<Vector2>> areas, Frame f, float bottom)
        {
            foreach (var a in areas) Sweep(list, new List<(Func<float, List<Vector2>>, int[])> { (_ => a, None) }, f, new List<(float z, float r)> { (0, 0) }, bottom, false);
        }

        /// <summary>Recorte desenhado: o que se tira à peça para ficar só o de dentro das linhas, e só o de fora.</summary>
        public static bool Halves(PartShape shape, Frame f, ToolStep s, out List<List<Poly>> forInner, out List<List<Poly>> forOuter)
        {
            forInner = new List<List<Poly>>();
            forOuter = new List<List<Poly>>();
            var strokes = MillDrawing.Strokes(s, f.half);
            if (strokes.Count == 0) return false;
            var paths = new List<(Func<float, List<Vector2>> outline, int[] joins)>();
            foreach (var leg in Line(shape, f, s)) paths.Add((leg.Outline, leg.Joins));
            float bottom = Bottom(f, s);
            Sweep(forInner, paths, f, Profile(s), bottom, false);
            forOuter.AddRange(forInner);
            List<List<Vector2>> inside = new List<List<Vector2>>(), outside = new List<List<Vector2>>();
            MillDrawing.Areas(strokes, Far, inside, outside);
            Prisms(forInner, outside, f, bottom);
            Prisms(forOuter, inside, f, bottom);
            return true;
        }

        /// <summary>
        /// Leva a silhueta da ponta por cada caminho. Onde ela abre cada vez mais depressa (a ponta curva) não é convexa:
        /// parte-se em camadas, cada uma com tudo o que fica por cima dela, para não haver faces encostadas entre camadas.
        /// </summary>
        static void Sweep(List<List<Poly>> list, List<(Func<float, List<Vector2>> outline, int[] joins)> paths, Frame f, List<(float z, float r)> tip, float bottom, bool smooth)
        {
            float hi = Mathf.Max(f.top + Overshoot, bottom + tip[tip.Count - 1].z + 0.01f);
            var layers = new List<List<(float z, float r)>>();
            for (int i = 0; i < tip.Count;)
            {
                var layer = new List<(float z, float r)> { (bottom + tip[i].z, tip[i].r) };
                int j = i + 1;
                float slope = float.MaxValue;
                for (; j < tip.Count; j++)
                {
                    float next = (tip[j].r - tip[j - 1].r) / Mathf.Max(1e-6f, tip[j].z - tip[j - 1].z);
                    if (next > slope + 1e-4f) break;
                    slope = next;
                    layer.Add((bottom + tip[j].z, tip[j].r));
                }
                layer.Add((hi, tip[j - 1].r));
                layers.Add(layer);
                if (j >= tip.Count) break;
                i = j - 1;
            }
            // De cima para baixo, como as passagens. Uma camada toda acima da peça não corta nada.
            for (int i = layers.Count - 1; i >= 0; i--)
                if (layers[i][0].z < f.top) foreach (var (outline, joins) in paths) list.Add(Loft(outline, joins, f, layers[i], smooth));
        }

        /// <summary>No recorte fechado: o que fica dentro do corte e o que a ponta tira ao lado de fora, de lado a lado.</summary>
        public static bool Ring(Frame f, ToolStep s, out List<Poly> inner, out List<Poly> outer)
        {
            var h = Half(f, s);
            float far = f.top + f.under + 1, r = s.diameter * 0.5f;
            inner = outer = null;
            if (h.x - r < 0.005f || h.y - r < 0.005f) return false;
            bool box = s.path == MillPath.Retangulo;
            List<Poly> Wall(Func<float, List<Vector2>> o) => Loft(o, None, f, new List<(float, float)> { (-far, r), (far, r) }, false);
            inner = Wall(_ => box ? Corners(h.x - r, h.y - r) : Circle(h.x - r, 24));
            outer = Wall(_ => box ? RoundRect(h.x, h.y, r) : Circle(h.x + r, 24));
            return true;
        }

        static List<Vector2> Circle(float r, int sides)
        {
            var pts = new List<Vector2>(sides);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            return pts;
        }

        static List<Vector2> Corners(float x, float y) => new List<Vector2> { new Vector2(x, -y), new Vector2(x, y), new Vector2(-x, y), new Vector2(-x, -y) };

        /// <summary>O retângulo de meios lados x e y, alargado r para fora, com os cantos redondos.</summary>
        static List<Vector2> RoundRect(float x, float y, float r)
        {
            var pts = new List<Vector2>();
            var centres = Corners(x, y);
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= 4; i++)
                {
                    float a = (c * 90 - 90 + i * 22.5f) * Mathf.Deg2Rad;
                    pts.Add(centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
            return pts;
        }

        /// <summary>Sólido convexo com um contorno a cada altura. Os contornos são paralelos, por isso as faces ficam planas.
        /// Os lados que encostam ao vizinho são uma face só, de cima a baixo: em tiras pequenas o plano de cada uma saía torto.</summary>
        static List<Poly> Loft(Func<float, List<Vector2>> outline, int[] joins, Frame f, List<(float z, float r)> rings, bool smooth)
        {
            var rows = rings.ConvertAll(k => outline(k.r).ConvertAll(q => f.Exact(q, k.z)).ToArray());
            V3d mid = default;
            foreach (var row in rows) foreach (var v in row) mid += v;
            mid *= 1.0 / (rows.Count * rows[0].Length);
            var list = new List<Poly> { Out(rows[0], mid, false), Out(rows[rows.Count - 1], mid, false) };
            foreach (int i in joins)
            {
                var side = new List<V3d>();
                foreach (var row in rows) side.Add(row[i]);
                for (int k = rows.Count - 1; k >= 0; k--) side.Add(rows[k][(i + 1) % rows[k].Length]);
                list.Add(Out(side.ToArray(), mid, false));
            }
            for (int k = 1; k < rows.Count; k++)
                for (int i = 0; i < rows[k].Length; i++)
                {
                    if (Array.IndexOf(joins, i) >= 0) continue;
                    int j = (i + 1) % rows[k].Length;
                    list.Add(Out(new[] { rows[k - 1][i], rows[k - 1][j], rows[k][j], rows[k][i] }, mid, smooth));
                }
            return list;
        }

        static Poly Out(V3d[] v, V3d mid, bool smooth)
        {
            var p = new Poly(v, FaceTag.Cut, smooth);
            return p.plane.Distance(mid) > 0 ? p.Flipped() : p;
        }
    }
}
