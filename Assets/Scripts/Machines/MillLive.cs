using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Factory
{
    public static partial class Mill
    {
        /// <summary>
        /// O que a ponta já tirou quando vai numa parte do caminho. Com <paramref name="reverse"/>, a passagem começou pelo fim dele.
        /// </summary>
        static void Trail(List<List<Poly>> list, Route route, Frame f, ToolStep s, float walked, bool reverse, float level)
        {
            var legs = new List<Leg>();
            var paths = new List<(Func<float, List<Vector2>> outline, int[] joins)>();
            Func<float, List<Vector2>> whole;
            foreach (var (a, b, on) in route.Walked(walked, reverse, out whole))
            {
                var d = b - a;
                if (d.magnitude < 1e-4f) continue;
                d.Normalize();
                var leg = new Leg { a = a, b = b, right = new Vector2(d.y, -d.x) };
                if (on && legs.Count > 0) legs[legs.Count - 1].next = leg;
                legs.Add(leg);
            }
            var tip = Profile(s);
            if (whole != null) paths.Add((whole, None));
            else if (legs.Count == 0)
            {
                Vector2 p = route.At(reverse ? 1 : 0, out _), x = Vector2.right * 2e-3f;
                legs.Add(new Leg { a = p - x, b = p + x, right = Vector2.down });
            }
            Join(legs, tip[tip.Count - 1].r, true);
            foreach (var leg in legs) paths.Add((leg.Outline, leg.Joins));
            Sweep(list, paths, f, tip, level, !s.Square && s.form is MillTip.Bola or MillTip.Curva);
        }

        /// <summary>
        /// A peça a perder material à medida que a fresa passa, ou que a broca desce. Cada momento faz-se fora do ciclo do jogo e fica guardado:
        /// a máquina mostra sempre o último que já está pronto, e a peça seguinte igual encontra-os feitos.
        /// </summary>
        public sealed class Live
        {
            static readonly Dictionary<(PartShape, string, bool), Live> all = new Dictionary<(PartShape, string, bool), Live>();
            /// <summary>Momentos guardados de cada passo: na Oficina pode-se ver devagar, por isso são mais.</summary>
            const int Few = 90, Many = 420, Idle = 12;

            readonly PartShape shape;
            readonly ToolStep step;
            /// <summary>Broca: de onde começa até ao fundo.</summary>
            readonly Vector3 drillFrom, drillTo;
            readonly Frame[] frames;
            readonly Route[] routes;
            readonly int passes, each;
            readonly Dictionary<int, PartShape> done = new Dictionary<int, PartShape>();
            /// <summary>A peça já com os lados anteriores acabados, quando se repete à volta.</summary>
            (int side, List<SolidPart> bodies) start;
            int users, wanted;
            bool busy, broken;
            long used;
            static long clock;

            /// <summary>Quando não acaba onde começa, a ponta vai e volta; num caminho fechado dá sempre a volta no mesmo sentido.</summary>
            public static bool Returns(ToolStep s) => s.path is MillPath.Reta or MillPath.Contorno or MillPath.Desenho || s.mill is MillMode.Caixa or MillMode.Saliencia;

            public static Live Take(PartShape shape, ToolStep s, bool fine)
            {
                var key = (shape, s.Key(), fine);
                if (!all.TryGetValue(key, out var l))
                {
                    if (all.Count >= Idle) Forget();
                    all[key] = l = new Live(shape, s, fine);
                }
                l.users++;
                l.used = ++clock;
                return l;
            }

            public void Leave() => users--;

            /// <summary>Apaga o passo que ninguém usa há mais tempo.</summary>
            static void Forget()
            {
                (PartShape, string, bool)? oldest = null;
                long at = long.MaxValue;
                foreach (var kv in all) if (kv.Value.users <= 0 && kv.Value.used < at) (oldest, at) = (kv.Key, kv.Value.used);
                if (oldest == null) return;
                var l = all[oldest.Value];
                all.Remove(oldest.Value);
                lock (l.done)
                {
                    l.broken = true;
                    foreach (var p in l.done.Values) p.ReleaseMesh();
                    l.done.Clear();
                }
            }

            public Live(PartShape shape, ToolStep s, bool fine)
            {
                (this.shape, step) = (shape, s.Clone());
                if (s.type == ToolType.Broca)
                {
                    Processor.DrillPath(shape, step, out drillFrom, out drillTo);
                    (passes, each, frames) = (1, fine ? 160 : 40, new Frame[1]);
                    return;
                }
                int n = Copies(s);
                (frames, routes) = (new Frame[n], new Route[n]);
                for (int i = 0; i < n; i++) routes[i] = RouteOf(shape, frames[i] = FrameOf(shape, s, i), s);
                passes = Passes(s);
                // De um momento ao outro a ponta anda menos do que o seu raio: o que falta tirar fica escondido dentro dela.
                each = Mathf.Clamp(Mathf.CeilToInt(routes[0].Length / Mathf.Max(0.02f, Wide(s) * 0.6f)), 4, Mathf.Max(4, (fine ? Many : Few) / (n * passes)));
            }

            /// <param name="at">Passagens já feitas, contando todos os lados, com a parte da que vai a meio.</param>
            /// <returns>Null enquanto não há nada para mostrar.</returns>
            public PartShape At(float at)
            {
                int i = Mathf.FloorToInt(at * each + 1e-3f);
                if (i <= 0) return null;
                PartShape best = null;
                lock (done)
                {
                    wanted = i;
                    if (!busy && !broken && !done.ContainsKey(i)) { busy = true; Task.Run(Work); }
                    for (; i > 0 && best == null; i--) done.TryGetValue(i, out best);
                }
                return best;
            }

            void Work()
            {
                while (true)
                {
                    int i;
                    lock (done)
                    {
                        i = wanted;
                        if (broken || done.ContainsKey(i)) { busy = false; return; }
                    }
                    PartShape made = null;
                    try { made = Make(i); }
                    catch (Exception e) { Debug.LogWarning("Corte em tempo real: " + e.Message); }
                    lock (done)
                    {
                        if (made == null) broken = true;
                        else if (!broken) done[i] = made;
                    }
                }
            }

            public int Moments => each * passes * frames.Length;

            /// <summary>A peça num dos momentos, sem mudar de sítio.</summary>
            public PartShape Make(int i)
            {
                if (step.type == ToolType.Broca)
                {
                    var hole = Cut(shape.bodies, new List<List<Poly>> { Processor.DrillTool(step, drillFrom, Vector3.Lerp(drillFrom, drillTo, i / (float)each)) });
                    return hole.Count == 0 ? null : new PartShape(hole);
                }
                int side = i / (each * passes);
                float x = (i - side * each * passes) / (float)each;
                if (side >= frames.Length) (side, x) = (frames.Length - 1, passes);
                if (start.bodies == null || start.side > side) start = (0, shape.bodies);
                // Os lados fazem-se pela ordem em que a mesa os vai virando para a ponta.
                for (; start.side < side; start.side++) start.bodies = Work(start.bodies, start.side, passes);
                var left = Work(start.bodies, side, x);
                return left.Count == 0 ? null : new PartShape(left);
            }

            List<SolidPart> Work(List<SolidPart> bodies, int side, float x)
            {
                if (!step.Marks) return Cut(bodies, Tools(side, x));
                bool any = false;
                return Engraving.Mark(bodies, Tools(side, x), frames[(frames.Length - side) % frames.Length].n, ref any);
            }

            List<List<Poly>> Tools(int side, float x)
            {
                var list = new List<List<Poly>>();
                int k = (frames.Length - side) % frames.Length, full = Mathf.Min(passes, (int)(x + 1e-4f));
                var f = frames[k];
                if (routes[k].Empty) return list;
                float part = x - full;
                if (full > 0)
                {
                    if (step.mill is MillMode.Caixa or MillMode.Saliencia) Add(list, shape, step, k, Level(f, full - 1)); else Trail(list, routes[k], f, step, 1, false, Level(f, full - 1));
                }
                if (full < passes && part > 1e-4f) Trail(list, routes[k], f, step, part, Returns(step) && full % 2 == 1, Level(f, full));
                return list;
            }

            /// <summary>Altura a que anda uma passagem. A última vai ao fundo do corte.</summary>
            float Level(Frame f, int pass) => pass == passes - 1 ? Bottom(f, step) : Mathf.Lerp(f.top, Reach(f, step), (pass + 1f) / passes);

            static List<SolidPart> Cut(List<SolidPart> bodies, List<List<Poly>> tools)
            {
                var left = new List<SolidPart>();
                foreach (var b in bodies)
                {
                    var p = Solid.SubtractMany(b.polys, tools, FaceTag.Cut);
                    if (p.Count > 3) left.Add(new SolidPart(p, b.substance, b.trunk));
                }
                return left;
            }
        }
    }
}
