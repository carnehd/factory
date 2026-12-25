using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Factory.Tests
{
    public class GeometryTests
    {
        static PartShape Cube => PartShape.Raw(RawForm.Cubo);
        static ToolStep Blade(float tilt, float yaw, float x, float y, float z) =>
            new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw, pos = new Vector3(x, y, z) };
        static ToolStep Hole(float tilt, float yaw, float d, float depth = 1) =>
            new ToolStep { type = ToolType.Broca, tilt = tilt, yaw = yaw, diameter = d, amount = depth };

        /// <summary>Área do polígono de 12 lados que a broca deixa.</summary>
        static float HoleArea(float d) => 12 * d * d / 4 * Mathf.Tan(Mathf.PI / 12);

        /// <summary>Num sólido fechado a soma das áreas orientadas é zero.</summary>
        static void AssertClosed(PartShape s, string what = "")
        {
            V3d sum = default;
            foreach (var p in s.polys) sum += p.plane.n * p.Area();
            Assert.Less(sum.Length, 1e-4, "A peça tem faces em falta. " + what);
        }

        [Test]
        public void CutAt40PercentSplitsTheVolume()
        {
            var r = Processor.Apply(Cube, Blade(0, 0, 0.5f, 0.4f, 0.5f));
            Assert.AreEqual(0.4f, r.main.volume, 1e-4);
            Assert.AreEqual(0.6f, r.offcut.volume, 1e-4);
            Assert.AreEqual(0.4f, r.main.size.y, 1e-4);
            AssertClosed(r.main);
            AssertClosed(r.offcut);
        }

        [Test]
        public void DiagonalCutGivesTwoEqualWedges()
        {
            var r = Processor.Apply(Cube, Blade(45, 0, 0.5f, 0.5f, 0.5f));
            Assert.AreEqual(0.5f, r.main.volume, 1e-4);
            Assert.AreEqual(1f, r.main.Similarity(r.offcut), 0.03f);
            AssertClosed(r.main);
        }

        [Test]
        public void DrillRemovesTheHole()
        {
            var r = Processor.Apply(Cube, Hole(0, 0, 0.4f));
            Assert.AreEqual(1 - HoleArea(0.4f), r.main.volume, 1e-4);
            AssertClosed(r.main);
            var half = Processor.Apply(Cube, Hole(0, 0, 0.4f, 0.5f));
            Assert.AreEqual(1 - HoleArea(0.4f) / 2, half.main.volume, 1e-4);
            AssertClosed(half.main);
        }

        [Test]
        public void CutThroughAHoleKeepsItOpen()
        {
            var holed = Processor.Apply(Cube, Hole(90, 0, 0.4f)).main;
            var r = Processor.Apply(holed, Blade(90, 0, 0.5f, 0.5f, 0.5f));
            Assert.AreEqual(holed.volume / 2, r.main.volume, 1e-4);
            AssertClosed(r.main);
            AssertClosed(r.offcut);
        }

        static ToolStep Mills(MillMode mode, MillPath path, float wide, float deep, float a, float b) =>
            new ToolStep { type = ToolType.Fresa, mill = mode, path = path, diameter = wide, depth = deep, size = new Vector3(a, 1, b) };

        [Test]
        public void MillCutsTheRightVolume()
        {
            // Rasgo reto de 0,6 com pontas redondas (12 lados) e 0,1 de fundo.
            float slot = Processor.Apply(Cube, Mills(MillMode.Rasgo, MillPath.Reta, 0.1f, 0.1f, 0.6f, 0)).main.volume;
            Assert.AreEqual(1 - (0.6f * 0.1f + 0.05f * 0.05f * 3) * 0.1f, slot, 1e-4);
            // Caixa de 0,8 × 0,6: só faltam os cantos, que ficam redondos.
            float box = 1 - Processor.Apply(Cube, Mills(MillMode.Caixa, MillPath.Retangulo, 0.1f, 0.2f, 0.8f, 0.6f)).main.volume;
            Assert.Less(box, 0.8f * 0.6f * 0.2f);
            Assert.Greater(box, (0.8f * 0.6f - 0.1f * 0.1f) * 0.2f);
            // Uma ponta larga come mais dos cantos.
            Assert.Less(1 - Processor.Apply(Cube, Mills(MillMode.Caixa, MillPath.Retangulo, 0.2f, 0.2f, 0.8f, 0.6f)).main.volume, box);
            // Recorte: o meio sai com a medida do caminho menos meia ponta de cada lado, e trocar dá a outra peça.
            var cut = Mills(MillMode.Recorte, MillPath.Retangulo, 0.1f, 0, 0.8f, 0.6f);
            var r = Processor.Apply(Cube, cut);
            Assert.AreEqual(0.7f * 0.5f, r.main.volume, 1e-4);
            cut.keepOut = true;
            var o = Processor.Apply(Cube, cut);
            Assert.AreEqual(r.offcut.volume, o.main.volume, 1e-5);
            // Seis dentes longe uns dos outros tiram seis vezes o mesmo.
            var tooth = Mills(MillMode.Rasgo, MillPath.Reta, 0.05f, 0.1f, 0.5f, 0);
            tooth.tilt = 90;
            tooth.turn = 90;
            var wheel = PartShape.Raw(RawForm.Cilindro);
            float one = wheel.volume - Processor.Apply(wheel, tooth).main.volume;
            tooth.repeat = 6;
            Assert.AreEqual(6 * one, wheel.volume - Processor.Apply(wheel, tooth).main.volume, one * 0.1f);
            // Fora da peça não toca.
            Assert.IsTrue(Processor.Apply(Cube, new ToolStep { type = ToolType.Fresa, mill = MillMode.Recorte, path = MillPath.Circulo, diameter = 0.2f, size = Vector3.one * 0.1f }).missed);
        }

        [Test]
        public void MillContourShapesTheEdges()
        {
            ToolStep Edge(MillTip form, float wide, int repeat = 1)
            {
                var t = Mills(MillMode.Rasgo, MillPath.Contorno, wide, wide / 2, 1, 1);
                (t.form, t.repeat) = (form, repeat);
                return t;
            }
            float Lost(PartShape s, ToolStep t) { var r = Processor.Apply(s, t); Assert.IsFalse(r.missed); AssertClosed(r.main); return s.volume - r.main.volume; }
            // As quatro arestas de cima de um cubo, cada uma com a sua secção (os cantos contam só uma vez).
            const float R = 0.1f;
            Assert.AreEqual(1 - 0.8f * 0.8f, Lost(Cube, Edge(MillTip.Direita, 0.2f)) / R, 2e-3);
            Assert.AreEqual(4 * R * R / 2 - 4 * R * R * R / 3, Lost(Cube, Edge(MillTip.Bico, 0.2f)), 4e-4);
            Assert.AreEqual(4 * R * R * (1 - Mathf.PI / 4), Lost(Cube, Edge(MillTip.Curva, 0.2f)), 1.2e-3);
            Assert.AreEqual(4 * R * R * Mathf.PI / 4, Lost(Cube, Edge(MillTip.Bola, 0.2f)), 4e-3);
            // Num cilindro, a volta toda.
            var wheel = PartShape.Raw(RawForm.Cilindro);
            Assert.AreEqual(Mathf.PI * R * R * (1 - Mathf.PI / 4), Lost(wheel, Edge(MillTip.Curva, 0.2f)), 1.2e-3);
            // A aresta de um furo também conta.
            var holed = Processor.Apply(Cube, Hole(0, 0, 0.4f)).main;
            Assert.Greater(Lost(holed, Edge(MillTip.Curva, 0.1f)), Lost(Cube, Edge(MillTip.Curva, 0.1f)) * 1.2f);
            // De lado e quatro vezes, faz as doze arestas, mesmo numa barra com lados diferentes.
            var bar = PartShape.Raw(RawForm.Barra);
            var all = Edge(MillTip.Curva, 0.05f, 4);
            (all.tilt, all.yaw) = (90, 180);
            float edges = 4 * (0.5f + 0.5f + 1.2f);
            Assert.AreEqual(edges * 0.025f * 0.025f * (1 - Mathf.PI / 4), Lost(bar, all), 3e-4);
            // Uma bola não tem arestas.
            Assert.IsTrue(Processor.Apply(Processor.Apply(Cube, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Esfera }).main, Edge(MillTip.Curva, 0.05f)).missed);
        }

        static ToolStep Draws(MillMode mode, MillTip form, float wide, float deep, params float[] xy)
        {
            var t = Mills(mode, MillPath.Desenho, wide, deep, 1, 1);
            t.form = form;
            for (int i = 0; i < xy.Length; i += 2) t.pts.Add(new Vector3(xy[i], xy[i + 1], i == 0 ? 1 : 0));
            return t;
        }

        [Test]
        public void MillFollowsADrawnPath()
        {
            float Lost(PartShape s, ToolStep t) { var r = Processor.Apply(s, t); Assert.IsFalse(r.missed); AssertClosed(r.main); return s.volume - r.main.volume; }
            // Uma reta desenhada dá o mesmo que a Reta.
            Assert.AreEqual(Lost(Cube, Mills(MillMode.Rasgo, MillPath.Reta, 0.1f, 0.1f, 0.6f, 0)), Lost(Cube, Draws(MillMode.Rasgo, MillTip.Direita, 0.1f, 0.1f, -0.6f, 0, 0.6f, 0)), 1e-5);
            // Só as arestas de pé: uma linha numa aresta, repetida nos quatro lados. As de cima e de baixo ficam vivas.
            const float R = 0.1f;
            foreach (var raw in new[] { RawForm.Cubo, RawForm.Barra })
            {
                var piece = PartShape.Raw(raw);
                foreach (float x in new[] { -1f, 1f })
                {
                    var edge = Draws(MillMode.Rasgo, MillTip.Curva, 2 * R, R);
                    (edge.tilt, edge.yaw, edge.repeat) = (90, 90, 4);
                    bool wUp = Mathf.Abs(Mill.FrameOf(piece, edge).w.y) > 0.9f;
                    edge.pts.Add(wUp ? new Vector3(x, -1, 1) : new Vector3(-1, x, 1));
                    edge.pts.Add(wUp ? new Vector3(x, 1, 0) : new Vector3(1, x, 0));
                    Assert.AreEqual(4 * piece.size.y * R * R * (1 - Mathf.PI / 4), Lost(piece, edge), 1.5e-3, raw + " " + x);
                }
            }
            // Caixa em L: a área de dentro mais meia ponta à volta, com os cantos de fora redondos (12 lados).
            float[] shape = { -0.6f, -0.6f, 0.6f, -0.6f, 0.6f, 0, 0, 0, 0, 0.6f, -0.6f, 0.6f };
            float area = 0.6f * 0.6f - 0.3f * 0.3f, around = 2.4f, r1 = 0.05f, corners = 5 * 3 * r1 * r1 / 4 - r1 * r1;
            Assert.AreEqual((area + around * r1 + corners) * 0.2f, Lost(Cube, Draws(MillMode.Caixa, MillTip.Direita, 0.1f, 0.2f, shape)), 2e-4);
            // Recorte em L: o de dentro perde meia ponta à volta, o de fora também, e trocar dá a outra peça.
            var cut = Draws(MillMode.Recorte, MillTip.Direita, 0.1f, 0, shape);
            var a = Processor.Apply(Cube, cut);
            AssertClosed(a.main);
            AssertClosed(a.offcut);
            Assert.AreEqual(1 - (area + around * r1 + corners), a.offcut.volume, 1e-3);
            Assert.AreEqual(area - around * r1 + 5 * r1 * r1 - 3 * r1 * r1 / 4, a.main.volume, 1e-3);
            cut.keepOut = true;
            Assert.AreEqual(a.offcut.volume, Processor.Apply(Cube, cut).main.volume, 1e-5);
            // Uma linha fechada dentro de outra deixa uma ilha.
            var ring = Draws(MillMode.Caixa, MillTip.Direita, 0.05f, 0.1f, -0.8f, -0.8f, 0.8f, -0.8f, 0.8f, 0.8f, -0.8f, 0.8f);
            float solid = Lost(Cube, ring);
            foreach (var (x, y, z) in new[] { (-0.4f, -0.4f, 1), (0.4f, -0.4f, 0), (0.4f, 0.4f, 0), (-0.4f, 0.4f, 0) }) ring.pts.Add(new Vector3(x, y, z));
            Assert.AreEqual(solid - 0.35f * 0.35f * 0.1f, Lost(Cube, ring), 1e-4);
            // Sem pontos não faz nada, e a cópia de um passo não partilha o desenho.
            Assert.IsTrue(Processor.Apply(Cube, Draws(MillMode.Rasgo, MillTip.Direita, 0.1f, 0.1f)).missed);
            var copy = ring.Clone();
            copy.pts.Clear();
            Assert.AreEqual(8, ring.pts.Count);
            Assert.AreNotEqual(copy.Key(), ring.Key());
            Assert.AreEqual(ring.Key(), JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(ring)).Key());
        }

        /// <summary>Cada uma das doze arestas, sozinha: fica redonda essa e as outras onze ficam vivas.</summary>
        [Test]
        public void EachEdgeRoundsOnItsOwn([Values(RawForm.Cubo, RawForm.Barra)] RawForm raw, [Values(0.05f, 0.1f, 0.2f)] float wide)
        {
            var piece = PartShape.Raw(raw);
            Vector3 h = piece.size * 0.5f;
            float r = wide / 2;
            // Uma aresta está viva quando um ponto dela ainda está na superfície da peça.
            bool Sharp(PartShape s, Vector3 p)
            {
                foreach (var q in s.polys)
                {
                    if (System.Math.Abs(q.plane.Distance(new V3d(p))) > 1e-4) continue;
                    bool inside = true;
                    for (int i = 0; i < q.v.Length && inside; i++) inside = V3d.Dot(V3d.Cross(q.v[(i + 1) % q.v.Length] - q.v[i], new V3d(p) - q.v[i]), q.plane.n) > -1e-5;
                    if (inside) return true;
                }
                return false;
            }
            var edges = new System.Collections.Generic.List<(Vector3 mid, int axis)>();
            for (int axis = 0; axis < 3; axis++)
                foreach (int a in new[] { -1, 1 })
                    foreach (int b in new[] { -1, 1 })
                    {
                        var m = Vector3.zero;
                        (m[(axis + 1) % 3], m[(axis + 2) % 3]) = (a * h[(axis + 1) % 3], b * h[(axis + 2) % 3]);
                        edges.Add((m, axis));
                    }
            // Um sítio qualquer da aresta, para não calhar numa costura entre dois polígonos.
            Vector3 On((Vector3 mid, int axis) e) { var p = e.mid; p[e.axis] = 0.137f * h[e.axis]; return p; }
            foreach (var e in edges) Assert.IsTrue(Sharp(piece, On(e)));
            var done = new System.Collections.Generic.HashSet<int>();
            foreach (var (tilt, yaw) in new[] { (0f, 0f), (90f, 180f), (90f, 90f), (90f, 0f), (90f, 270f) })
                for (int k = 0; k < edges.Count; k++)
                {
                    var t = Draws(MillMode.Rasgo, MillTip.Curva, wide, r);
                    (t.tilt, t.yaw) = (tilt, yaw);
                    var f = Mill.FrameOf(piece, t);
                    var e = edges[k];
                    // Só as arestas desta face.
                    if (Vector3.Dot(e.mid, f.n) < f.top - 1e-3f) continue;
                    foreach (int end in new[] { -1, 1 })
                    {
                        var p = e.mid;
                        p[e.axis] = end * h[e.axis];
                        t.pts.Add(new Vector3(Vector3.Dot(p, f.u) / f.eu, Vector3.Dot(p, f.w) / f.ew, end < 0 ? 1 : 0));
                    }
                    var cut = Processor.Apply(piece, t);
                    string what = $"{raw}, ponta {wide}, lado {tilt}/{yaw}, aresta {k}";
                    Assert.IsFalse(cut.missed, what);
                    AssertClosed(cut.main, what);
                    Assert.AreEqual(piece.size[e.axis] * r * r * (1 - Mathf.PI / 4), piece.volume - cut.main.volume, r * r * 0.02f, what);
                    // A caixa à volta da peça não muda, por isso o meio dela também não.
                    Assert.Less(cut.mainCenter.magnitude, 1e-4f, what);
                    for (int i = 0; i < edges.Count; i++) Assert.AreEqual(i != k, Sharp(cut.main, On(edges[i])), $"{what}: a aresta {i}");
                    done.Add(k);
                }
            Assert.AreEqual(12, done.Count, "chega às doze arestas");
        }

        [Test]
        public void DrawnPathsKeepPartsClosed([Values(11, 12, 13, 14)] int seed)
        {
            var rng = new System.Random(seed);
            float F() => (float)rng.NextDouble();
            var slow = (ms: 0L, what: "");
            for (int n = 0; n < 30; n++)
            {
                var s = PartShape.Raw((RawForm)(n % 3));
                for (int i = 0; i < 2; i++)
                {
                    var t = Draws((MillMode)rng.Next(3), (MillTip)rng.Next(4), new[] { 0.05f, 0.1f, 0.2f }[rng.Next(3)], 0.03f + F() * 0.4f);
                    int count = rng.Next(1, 13);
                    bool grid = rng.Next(2) == 0;
                    for (int k = 0; k < count; k++)
                    {
                        float x = (F() * 2 - 1) * 1.2f, y = (F() * 2 - 1) * 1.2f;
                        if (grid) (x, y) = (Mathf.Round(x * 5) / 5, Mathf.Round(y * 5) / 5);
                        t.pts.Add(new Vector3(x, y, k == 0 || rng.Next(6) == 0 ? 1 : 0));
                    }
                    t.curved = rng.Next(3) == 0;
                    (t.tilt, t.yaw) = new[] { (0f, 0f), (90f, 180f), (90f, 90f) }[rng.Next(3)];
                    (t.repeat, t.keepOut) = (rng.Next(3) == 0 ? rng.Next(2, 5) : 1, rng.Next(2) == 0);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var r = Processor.Apply(s, t);
                    string what = $"desenho {seed}/{n}.{i}: {t.mill} {t.form} d{t.diameter} x{t.repeat} {(t.curved ? "curvo" : "reto")} {count} pontos";
                    if (watch.ElapsedMilliseconds > slow.ms) slow = (watch.ElapsedMilliseconds, what);
                    Assert.LessOrEqual(r.main.volume + (r.offcut?.volume ?? 0), s.volume + 1e-3, what);
                    AssertClosed(r.main, what);
                    if (r.offcut != null) AssertClosed(r.offcut, what);
                    s = r.main;
                }
            }
            Debug.Log($"desenho mais lento: {slow.ms} ms, {slow.what}");
        }

        [Test]
        public void MillKeepsPartsClosed()
        {
            var rng = new System.Random(5);
            float F() => (float)rng.NextDouble();
            for (int n = 0; n < 20; n++)
            {
                var s = PartShape.Raw((RawForm)(n % 3));
                for (int i = 0; i < 3; i++)
                {
                    var t = Mills((MillMode)rng.Next(3), (MillPath)rng.Next(3), new[] { 0.05f, 0.1f, 0.2f }[rng.Next(3)], 0.05f + F() * 0.6f, 0.2f + F() * 0.8f, 0.2f + F() * 0.8f);
                    t.form = (MillTip)rng.Next(4);
                    if (rng.Next(4) == 0) (t.path, t.mill) = (MillPath.Contorno, MillMode.Rasgo);
                    (t.tilt, t.yaw) = new[] { (0f, 0f), (90f, 180f), (90f, 90f) }[rng.Next(3)];
                    (t.turn, t.repeat, t.keepOut) = (rng.Next(37) * 5, rng.Next(1, 7), rng.Next(2) == 0);
                    t.pos = new Vector3(0.3f + F() * 0.4f, 0.3f + F() * 0.4f, 0.3f + F() * 0.4f);
                    float before = s.volume;
                    var r = Processor.Apply(s, t);
                    Assert.LessOrEqual(r.main.volume + (r.offcut?.volume ?? 0), before + 1e-3, $"peça {n}, passo {i}");
                    AssertClosed(r.main);
                    if (r.offcut != null) AssertClosed(r.offcut);
                    s = r.main;
                }
            }
        }

        /// <summary>A peça a meio do corte: perde material sempre, e no fim fica igual à que o passo dá.</summary>
        [Test]
        public void MillingShowsTheCutAsItGoes()
        {
            var made = new List<(string what, ToolStep s)>();
            foreach (var path in new[] { MillPath.Reta, MillPath.Retangulo, MillPath.Circulo, MillPath.Contorno })
                foreach (MillTip form in System.Enum.GetValues(typeof(MillTip)))
                    foreach (var mode in path == MillPath.Contorno ? new[] { MillMode.Rasgo } : new[] { MillMode.Rasgo, MillMode.Caixa })
                    {
                        var t = Mills(mode, path, 0.1f, path == MillPath.Contorno ? 0.05f : 0.25f, 0.8f, 0.6f);
                        t.form = form;
                        made.Add(($"{mode} {path} {form}", t));
                    }
            var side = Mills(MillMode.Rasgo, MillPath.Reta, 0.1f, 0.1f, 0.6f, 0);
            (side.tilt, side.yaw, side.repeat) = (90, 180, 4);
            made.Add(("rasgo nos quatro lados", side));
            float[] shape = { -0.6f, -0.6f, 0.6f, -0.6f, 0, 0.6f, -0.6f, -0.6f };
            made.Add(("caixa desenhada", Draws(MillMode.Caixa, MillTip.Direita, 0.1f, 0.25f, shape)));
            made.Add(("rasgo desenhado", Draws(MillMode.Rasgo, MillTip.Bola, 0.1f, 0.25f, shape)));
            var slow = (ms: 0L, what: "");
            foreach (var (what, s) in made)
            {
                var live = new Mill.Live(Cube, s, true);
                float last = 1, end = Processor.Apply(Cube, s).main.volume;
                int n = live.Moments;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 1; i <= n; i += i + 7 > n && i < n ? n - i : 7)
                {
                    float left = (float)Solid.Volume(live.Make(i).polys);
                    Assert.LessOrEqual(left, last + 1e-3f, $"{what}: momento {i} de {n}");
                    last = left;
                }
                long each = watch.ElapsedMilliseconds * 7 / n;
                if (each > slow.ms) slow = (each, what);
                Assert.AreEqual(end, last, 4e-3f, $"{what}: no fim");
                // A meio já se vê uma boa parte do corte.
                float half = 1 - (float)Solid.Volume(live.Make(n / 2).polys);
                Assert.That(half / (1 - end), Is.InRange(0.2f, 0.85f), $"{what}: a meio");
            }
            Debug.Log($"momento mais lento: {slow.ms} ms, {slow.what}");
        }

        [Test]
        public void ManyRandomStepsKeepPartsClosed()
        {
            var rng = new System.Random(3);
            float F() => (float)rng.NextDouble();
            for (int n = 0; n < 60; n++)
            {
                var s = PartShape.Raw((RawForm)(n % 3));
                for (int i = 0; i < 6; i++)
                {
                    float before = s.volume;
                    ToolStep t;
                    switch (rng.Next(5))
                    {
                        case 0: t = Blade(F() * 180, F() * 360, 0.3f + F() * 0.4f, 0.3f + F() * 0.4f, 0.3f + F() * 0.4f); break;
                        case 1: t = new ToolStep { type = ToolType.Broca, tilt = F() * 180, yaw = F() * 360, diameter = 0.1f + F() * 0.4f, amount = 0.2f + F() * 0.8f, pos = new Vector3(F(), F(), F()) }; break;
                        case 2: t = new ToolStep { type = ToolType.Rotador, axis = rng.Next(3), angle = rng.Next(-36, 36) * 5 }; break;
                        case 3: t = new ToolStep { type = ToolType.Torno, profile = (TurnProfile)rng.Next(4), straight = rng.Next(2) == 0, radii = System.Array.ConvertAll(new float[9], _ => F()), axis = rng.Next(3), amount = 0.7f + F() * 0.3f, tip = F() }; break;
                        default: t = new ToolStep { type = ToolType.Prensa, amount = 0.5f + F() * 0.5f }; break;
                    }
                    var r = Processor.Apply(s, t);
                    float total = r.main.volume + (r.offcut?.volume ?? 0);
                    if (t.type == ToolType.Broca || t.type == ToolType.Torno) Assert.LessOrEqual(total, before + 1e-3, $"peça {n}, passo {i}");
                    else Assert.AreEqual(before, total, 2e-3, $"peça {n}, passo {i}: {t.type}");
                    AssertClosed(r.main);
                    s = r.main;
                }
            }
        }

        [Test]
        public void SameShapeInAnotherOrientationIsAccepted()
        {
            var wedge = Processor.Apply(Cube, Blade(45, 0, 0.5f, 0.5f, 0.5f)).main;
            var turned = Processor.Apply(wedge, new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 }).main;
            turned = Processor.Apply(turned, new ToolStep { type = ToolType.Rotador, axis = 1, angle = 90 }).main;
            Assert.Greater(turned.Similarity(wedge), 0.97f);
        }

        [Test]
        public void WrongShapesAreRejected()
        {
            var half = Processor.Apply(Cube, Blade(0, 0, 0.5f, 0.5f, 0.5f)).main;
            var wedge = Processor.Apply(Cube, Blade(45, 0, 0.5f, 0.5f, 0.5f)).main;
            var holed = Processor.Apply(Cube, Hole(0, 0, 0.4f)).main;
            Assert.Less(half.Similarity(wedge), Order.MinSimilarity);
            Assert.Less(holed.Similarity(Cube), Order.MinSimilarity);
            Assert.Less(half.Similarity(Cube), Order.MinSimilarity);
        }

        [Test]
        public void RocketPartsAreNotMistakenForEachOther()
        {
            var parts = new OrderBook(1).projectParts;
            Assert.AreEqual(4, parts.Count);
            foreach (var a in parts)
            {
                AssertClosed(a.target);
                foreach (var b in parts) Assert.AreEqual(a == b, a.target.Similarity(b.target) >= Order.MinSimilarity, a.part + " / " + b.part);
            }
        }

        [Test]
        public void LatheMakesRoundClosedShapes()
        {
            ToolStep Turn(TurnProfile p, int axis = 1) => new ToolStep { type = ToolType.Torno, profile = p, axis = axis };
            foreach (RawForm raw in RawKind.Classic)
                for (int axis = 0; axis < 3; axis++)
                    foreach (TurnProfile p in System.Enum.GetValues(typeof(TurnProfile)))
                    {
                        var r = Processor.Apply(PartShape.Raw(raw), Turn(p, axis));
                        AssertClosed(r.main);
                        // Se a forma cabia toda na peça, voltar a torneá-la não tira mais nada.
                        if (raw == RawForm.Cubo || raw == RawForm.Barra || axis == 1) Assert.IsTrue(Processor.Apply(r.main, Turn(p, axis)).missed, $"{raw} {p} {axis}");
                        AssertClosed(Processor.Apply(r.main, Blade(30, 20, 0.5f, 0.5f, 0.5f)).main);
                    }
            var ball = Processor.Apply(Cube, Turn(TurnProfile.Esfera)).main;
            Assert.AreEqual(Mathf.PI / 6, ball.volume, 0.01f);
            Assert.AreEqual(1, ball.size.y, 1e-4);
            var cone = Processor.Apply(Cube, Turn(TurnProfile.Cone)).main;
            Assert.AreEqual(Mathf.PI / 12, cone.volume, 0.01f);
            // Superfície lisa: a luz nunca salta mais de 1° entre faces vizinhas.
            var m = ball.Mesh;
            for (int i = 0; i < m.vertexCount; i++) Assert.Less(Vector3.Angle(m.normals[i], m.vertices[i]), 1f);
        }

        static PartShape Sand => PartShape.Raw(RawKind.Sand);

        static ToolStep Join(Fixing f, float depth = 0, float turn = 0, float shift = 0) =>
            new ToolStep { type = ToolType.Junta, fixing = f, depth = depth, turn = turn, shiftA = shift };

        static Order OrderNamed(string title)
        {
            var book = new OrderBook(1);
            for (int i = 0; i < 40 && book.Current.title != title; i++) book.Skip();
            Assert.AreEqual(title, book.Current.title);
            return book.Current;
        }

        [Test]
        public void RocketBodyAndNoseOnlyJoinWhenTheyReallyFit()
        {
            var o = OrderNamed("Foguetão: corpo e nariz");
            PartShape body = o.parts[0], nose = o.parts[1];
            foreach (var f in new[] { Fixing.Cola, Fixing.Pregos })
            {
                var r = Joint.Make(body, nose, Join(f));
                Assert.IsNull(r.problem, f.ToString());
                Assert.AreEqual(1250, r.contact, 20);
                Assert.AreEqual(body.volume + nose.volume, r.main.volume, 1e-4);
                Assert.AreEqual(body.size.y + nose.size.y, r.main.size.y, 1e-4);
                AssertClosed(r.main);
                Assert.IsTrue(o.Accepts(r.main));
            }
            Assert.IsNotNull(Joint.Make(body, nose, Join(Fixing.Solda)).problem, "madeira não se solda");
            Assert.IsNotNull(Joint.Make(body, nose, Join(Fixing.Encaixe)).problem, "não há furo onde entrar");
            // O movimento pede para avançar, mas a peça pára ao bater.
            Assert.AreEqual(0, Joint.Make(body, nose, Join(Fixing.Cola, 0.1f)).depth, 1e-4);
            StringAssert.Contains("cm²", Joint.Make(body, nose, Join(Fixing.Cola, 0, 0, 0.38f)).problem);
            StringAssert.Contains("não se tocam", Joint.Make(body, nose, Join(Fixing.Cola, 0, 0, 0.6f)).problem);
            // Ao contrário, o corpo ficava apoiado no bico.
            Assert.IsNotNull(Joint.Make(nose, body, Join(Fixing.Cola)).problem);
            Assert.IsFalse(o.Accepts(body));
        }

        [Test]
        public void IronIsWeldedAndPegsNeedTheRightHole()
        {
            var bar = PartShape.Raw(new RawKind(RawForm.Barra, Substance.Ferro));
            var cross = Joint.Make(bar, bar, Join(Fixing.Solda, 0, 90));
            Assert.IsNull(cross.problem);
            Assert.AreEqual(2500, cross.contact, 5);
            Assert.IsNotNull(Joint.Make(bar, bar, Join(Fixing.Cola, 0, 90)).problem, "a cola não segura ferro");
            Assert.IsNotNull(Joint.Make(bar, PartShape.Raw(RawForm.Barra), Join(Fixing.Solda, 0, 90)).problem, "ferro com madeira não solda");

            var o = OrderNamed("Roda com eixo");
            PartShape wheel = o.parts[0], axle = o.parts[1];
            // Sem dizer quanto, desce até à mesa.
            var r = Joint.Make(wheel, axle, Join(Fixing.Encaixe));
            Assert.IsNull(r.problem);
            Assert.AreEqual(0.2f, r.depth, 1e-3);
            Assert.IsTrue(o.Accepts(r.main));
            Assert.AreEqual(0.1f, Joint.Make(wheel, axle, Join(Fixing.Encaixe, 0.1f)).depth, 1e-4, "ou só até onde se pede");
            PartShape Pin(float d) => Processor.Apply(PartShape.Raw(RawForm.Cilindro), new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = d }).main;
            foreach (float d in new[] { 0.1f, 0.22f, 0.32f, 0.39f, 0.4f }) Assert.IsNull(Joint.Make(wheel, Pin(d), Join(Fixing.Encaixe)).problem, d.ToString());
            StringAssert.Contains("mais estreito", Joint.Make(wheel, Pin(0.44f), Join(Fixing.Encaixe)).problem);
            StringAssert.Contains("sem tocar", Joint.Make(wheel, Pin(0.3f), Join(Fixing.Cola)).problem);
        }

        static PartShape Worked(PartShape s, params ToolStep[] steps)
        {
            foreach (var t in steps) s = Processor.Apply(s, t).main;
            return s;
        }

        static ToolStep Round(float thick) => new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = thick };

        [Test]
        public void TheSameMovementJoinsAnyPairThatFits()
        {
            var join = Join(Fixing.Encaixe);
            // O par que o jogador montou: dois cubos torneados, um com um furo de 40 e outro reduzido a 22.
            var tube = Worked(Cube, Round(1), Hole(0, 0, 0.4f));
            var r = Joint.Make(tube, Worked(Cube, Round(0.22f)), join);
            Assert.IsNull(r.problem);
            Assert.AreEqual(1, r.depth, 1e-3);
            Assert.AreEqual(1, r.main.size.y, 1e-3);
            // A mesma máquina, sem mudar nada, com outras formas.
            Assert.IsNull(Joint.Make(Worked(Cube, Hole(0, 0, 0.4f)), PartShape.Raw(RawForm.Varão), join).problem, "varão num bloco furado");
            Assert.IsNull(Joint.Make(Worked(Cube, Hole(0, 0, 0.6f)), Worked(Cube, Round(0.6f)), join).problem, "pino com a medida do furo");
            var blind = Joint.Make(Worked(Cube, Hole(0, 0, 0.5f, 0.3f)), PartShape.Raw(RawForm.Varão), join);
            Assert.IsNull(blind.problem, "furo que não atravessa");
            Assert.AreEqual(0.3f, blind.depth, 1e-3);
            var square = Worked(Cube, Blade(90, 0, 0.5f, 0.65f, 0.5f), Blade(90, 180, 0.5f, 0.35f, 0.5f), Blade(90, 90, 0.5f, 0.5f, 0.35f), Blade(90, 270, 0.5f, 0.5f, 0.65f));
            Assert.IsNull(Joint.Make(Worked(Cube, Hole(0, 0, 0.5f)), square, join).problem, "pino quadrado num furo redondo");
            var jar = Processor.Apply(Sand, new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro, size = new Vector3(0.6f, 0.7f, 0.6f), hollow = true }).main;
            Assert.IsNull(Joint.Make(jar, PartShape.Raw(RawForm.Varão), join).problem, "varão num copo");
            // E o que não encaixa continua a não juntar.
            StringAssert.Contains("não entrou", Joint.Make(Cube, PartShape.Raw(RawForm.Varão), join).problem);
            StringAssert.Contains("não entrou", Joint.Make(tube, Worked(Cube, Round(0.5f)), join).problem);
            StringAssert.Contains("garra", Joint.Make(Worked(Cube, Round(0.3f)), Worked(Cube, Blade(0, 0, 0.5f, 0.5f, 0.2f), Hole(0, 0, 0.4f)), join).problem);
        }

        [Test]
        public void PartsAlsoMeetFromTheFront()
        {
            var block = Worked(Cube, Hole(90, 90, 0.3f));
            var rod = Worked(Cube, Round(0.3f), new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 });
            // A meia altura: o centro do varão fica a 50 cm da mesa.
            foreach (var face in new[] { JointFace.Frente, JointFace.Trás })
            {
                var s = new ToolStep { type = ToolType.Junta, fixing = Fixing.Encaixe, face = face, shiftB = 0.35f, depth = 0.6f };
                var r = Joint.Make(block, rod, s);
                Assert.IsNull(r.problem, face.ToString());
                Assert.AreEqual(0.6f, r.depth, 1e-3);
                s.depth = 0;
                r = Joint.Make(block, rod, s);
                Assert.IsNull(r.problem, "avança até a garra deixar de caber");
                Assert.AreEqual(0.8f, r.depth, 1e-3);
                s.shiftB = 0;
                Assert.AreEqual(0, Joint.Make(block, rod, s).depth, 1e-3, "sem acertar no furo não entra");
            }
            var plate = Processor.Apply(Cube, Blade(90, 90, 0.5f, 0.5f, 0.7f)).main;
            var nail = new ToolStep { type = ToolType.Junta, fixing = Fixing.Pregos, face = JointFace.Frente };
            Assert.IsNull(Joint.Make(Cube, plate, nail).problem);
            StringAssert.Contains("comprido", Joint.Make(Cube, Cube, nail).problem);
        }

        [Test]
        public void NoPairEverEndsUpInsideEachOther()
        {
            var rng = new System.Random(11);
            float F() => (float)rng.NextDouble();
            PartShape Any()
            {
                var s = PartShape.Raw((RawForm)rng.Next(4));
                for (int i = rng.Next(4); i > 0; i--)
                {
                    var t = rng.Next(5) switch
                    {
                        0 => Blade(F() * 180, F() * 360, 0.3f + 0.4f * F(), 0.3f + 0.4f * F(), 0.3f + 0.4f * F()),
                        1 => Hole(rng.Next(2) * 90, rng.Next(4) * 90, 0.15f + 0.45f * F(), 0.3f + 0.7f * F()),
                        2 => new ToolStep { type = ToolType.Torno, profile = (TurnProfile)rng.Next(4), amount = 0.3f + 0.7f * F(), tip = F() },
                        3 => new ToolStep { type = ToolType.Rotador, axis = rng.Next(3), angle = F() * 180 },
                        _ => new ToolStep { type = ToolType.Prensa, amount = 0.5f + 0.4f * F() }
                    };
                    s = Processor.Apply(s, t).main;
                }
                return s;
            }
            int joined = 0;
            for (int n = 0; n < 250; n++)
            {
                PartShape a = Any(), b = Any();
                var s = new ToolStep { type = ToolType.Junta, fixing = (Fixing)rng.Next(4), face = (JointFace)rng.Next(3), turn = rng.Next(8) * 45, depth = rng.Next(2) * F() };
                if (rng.Next(2) == 0) { s.shiftA = F() * 0.6f - 0.3f; s.shiftB = F() * 0.3f; }
                var r = Joint.Make(a, b, s);
                string who = $"par {n}: {s.Key()}";
                Assert.LessOrEqual(Joint.Overlap(a, r.second, r.at), 0.004f, who);
                Assert.GreaterOrEqual(r.at.y - r.second.size.y * 0.5f, -a.size.y * 0.5f - 1e-3f, who);
                Assert.AreEqual(a.volume + b.volume, r.main.volume, 1e-3, who);
                if (r.Ok) joined++;
            }
            Assert.Greater(joined, 20);
            Debug.Log($"[Factory] Pares ao acaso juntos: {joined} de 250");
        }

        [Test]
        public void JoinedPartsCanStillBeWorkedOn()
        {
            var o = OrderNamed("Foguetão: corpo e nariz");
            foreach (var step in new[]
            {
                Blade(30, 20, 0.5f, 0.7f, 0.5f), Hole(90, 0, 0.2f), new ToolStep { type = ToolType.Rotador, axis = 0, angle = 90 },
                new ToolStep { type = ToolType.Prensa, amount = 0.7f }, new ToolStep { type = ToolType.Tinta, color = 1 },
                new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = 0.6f }
            })
            {
                var r = Processor.Apply(o.target, step);
                Assert.IsFalse(r.missed, step.type.ToString());
                Assert.AreEqual(2, r.main.bodies.Count, step.type.ToString());
                AssertClosed(r.main);
                if (r.offcut != null) Assert.AreEqual(o.target.volume, r.main.volume + r.offcut.volume, 1e-4);
            }
            // Cortar pela junta volta a separar as duas peças.
            var apart = Processor.Apply(o.target, Blade(0, 0, 0.5f, o.parts[0].size.y / o.target.size.y, 0.5f));
            Assert.AreEqual(1, apart.main.bodies.Count);
            Assert.AreEqual(1, apart.offcut.bodies.Count);
        }

        [Test]
        public void FurnaceCastsSandIntoAnyGlassShape()
        {
            foreach (TurnProfile p in System.Enum.GetValues(typeof(TurnProfile)))
            {
                var step = new ToolStep { type = ToolType.Molde, profile = p, size = new Vector3(0.8f, 0.9f, 0.6f), tip = 0.5f };
                var full = Processor.Apply(Sand, step).main;
                AssertClosed(full);
                Assert.AreEqual(Substance.Vidro, full.substance, p.ToString());
                Assert.AreEqual(0.8f, full.size.x, 1e-3, p.ToString());
                Assert.AreEqual(p == TurnProfile.Esfera ? 0.8f : 0.9f, full.size.y, 1e-3, p.ToString());
                step.hollow = true;
                var hollow = Processor.Apply(Sand, step).main;
                AssertClosed(hollow);
                Assert.AreEqual(full.size.y, hollow.size.y, 1e-3, p.ToString());
                if (p == TurnProfile.Esfera) { Assert.AreEqual(full.volume, hollow.volume, 1e-4); continue; }
                Assert.Less(hollow.volume, full.volume * 0.75f, p.ToString());
                Assert.Less(hollow.Similarity(full), Order.MinSimilarity, p.ToString());
                // O vidro oco ainda pode ser cortado e furado.
                AssertClosed(Processor.Apply(hollow, Blade(30, 20, 0.5f, 0.5f, 0.5f)).main);
                var drilled = Processor.Apply(hollow, Hole(90, 0, 0.2f));
                AssertClosed(drilled.main);
                Assert.IsFalse(drilled.missed, p.ToString());
                Assert.AreEqual(Substance.Vidro, drilled.main.substance);
            }
        }

        [Test]
        public void EachMaterialFollowsItsRules()
        {
            var blade = Blade(0, 0, 0.5f, 0.5f, 0.5f);
            var mold = new ToolStep { type = ToolType.Molde, profile = TurnProfile.Bloco };
            Assert.IsTrue(Processor.Apply(Sand, blade).missed, "a areia não se corta");
            Assert.IsTrue(Processor.Apply(Cube, mold).missed, "o forno só aceita areia");
            var glass = Processor.Apply(Sand, mold).main;
            Assert.IsTrue(Processor.Apply(glass, new ToolStep { type = ToolType.Prensa, amount = 0.5f }).missed, "o vidro não se prensa");

            var iron = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Ferro));
            var cut = Processor.Apply(iron, blade);
            Assert.AreEqual(Substance.Ferro, cut.main.substance);
            Assert.AreEqual(Substance.Ferro, cut.offcut.substance);
            Assert.Greater(Tools.Duration(ToolType.Lamina, Substance.Ferro), Tools.Duration(ToolType.Lamina, Substance.Madeira));

            // A mesma forma noutro material não serve para a encomenda.
            var order = new OrderBook(1).Current;
            Assert.IsTrue(order.Accepts(Processor.Apply(Cube, blade).main));
            Assert.IsFalse(order.Accepts(cut.main));
        }

        /// <summary>As covas do prato, rentes ao chanfro, deixam lascas que partiam o sólido para sempre e fechavam o jogo.</summary>
        [Test]
        public void PocketsNextToAChamferDoNotSplitForever()
        {
            var plate = Lantern.Pieces().Find(p => p.name == "Prato").Make();
            Assert.AreEqual(0.12f, plate.size.y, 0.001f);
            Assert.Greater(plate.volume, 0.02f);
            Assert.AreEqual(1, plate.Similarity(Lantern.Pieces().Find(p => p.name == "Prato").Make()), 0.001f);
        }

        [Test]
        public void OldSavedMachinesStillOpenAndGainAFurnace()
        {
            string path = System.IO.Path.Combine(Application.temporaryCachePath, "maquinas-antigas.json");
            System.IO.File.WriteAllText(path, "{\"items\":[{\"id\":\"a\",\"name\":\"Minha\",\"color\":1,\"steps\":[{\"type\":0,\"tilt\":45.0}]}]}");
            var lib = new BlueprintLibrary(path);
            Assert.AreEqual(3, lib.items.Count);
            Assert.AreEqual("Minha", lib.items[0].name);
            Assert.IsTrue(lib.items[1].IsFurnace);
            Assert.IsTrue(lib.items[2].IsAssembler);
            // Depois de guardar, o forno apagado não volta a aparecer.
            lib.Remove(lib.items[1]);
            Assert.AreEqual(2, new BlueprintLibrary(path).items.Count);
            System.IO.File.Delete(path);
        }

        [Test]
        public void DrawnProfileIsTurnedAndSaved()
        {
            var step = new ToolStep { type = ToolType.Torno, profile = TurnProfile.Desenho, radii = new[] { 1, 0.5f, 0.5f, 0.5f, 0.1f, 0.5f, 0.5f, 1, 0 }, straight = true };
            var s = Processor.Apply(Cube, step).main;
            double v = 0;
            for (int i = 0; i < 8; i++)
            {
                double a = step.radii[i] / 2, b = step.radii[i + 1] / 2;
                v += System.Math.PI / 3 / 8 * (a * a + a * b + b * b);
            }
            Assert.AreEqual(v, s.volume, 0.01 * v);
            AssertClosed(s);
            // Um corte ao alto por uma forma com cinturas continua a fechar, e as metades somam o todo.
            var r = Processor.Apply(s, Blade(90, 0, 0.5f, 0.5f, 0.5f));
            AssertClosed(r.main);
            Assert.AreEqual(s.volume, r.main.volume + r.offcut.volume, 1e-3);
            Assert.AreEqual(1, r.main.volume / r.offcut.volume, 0.01f);

            var copy = step.Clone();
            copy.radii[0] = 0.3f;
            Assert.AreEqual(1, step.radii[0], "a cópia partilha o desenho");
            Assert.AreNotEqual(step.Key(), copy.Key());
            Assert.AreEqual(step.Key(), JsonUtility.FromJson<ToolStep>(JsonUtility.ToJson(step)).Key());
        }

        [Test]
        public void PaintSpentFollowsThePaintedArea()
        {
            float Litres(PartShape s, int faces) => Balance.PaintFor(Processor.PaintedArea(s, new ToolStep { type = ToolType.Tinta, faces = faces }));
            Assert.AreEqual(6 / 7f, Litres(Cube, 0), 1e-4);
            Assert.AreEqual(1 / 7f, Litres(Cube, 1), 1e-4);
            Assert.AreEqual(4 / 7f, Litres(Cube, 2), 1e-4);
            // Um furo de lado a lado tira dois círculos e junta a parede dele.
            Assert.AreEqual((6 - 2 * Mathf.PI * 0.04f + Mathf.PI * 0.4f) / 7, Litres(Processor.Apply(Cube, Hole(0, 0, 0.4f)).main, 0), 0.01f);
        }

        [Test]
        public void PressKeepsTheVolume()
        {
            var r = Processor.Apply(Cube, new ToolStep { type = ToolType.Prensa, amount = 0.5f });
            Assert.AreEqual(1f, r.main.volume, 1e-4);
            Assert.AreEqual(0.5f, r.main.size.y, 1e-4);
        }

        [Test]
        public void EveryOrderCanBeMadeAndDiffersFromRawMaterial()
        {
            var book = new OrderBook(1);
            var titles = new List<string>();
            for (int i = 0; i < 30; i++)
            {
                var o = book.Current;
                titles.Add(o.title);
                Assert.IsTrue(o.Accepts(o.target), o.title);
                Assert.IsFalse(o.Accepts(PartShape.Raw(o.raw)), o.title + " aceita a peça raw");
                while (book.Current == o) book.Deliver();
            }
            CollectionAssert.AllItemsAreUnique(titles);
        }
    }
}
