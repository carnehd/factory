using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Rampas com travessas: um tapete modular que começa deitado, sobe (ou desce) inclinado e acaba deitado no
    /// nível ao lado. As travessas empurram a peça e não a deixam escorregar. Há uma rampa por cada par de níveis,
    /// todas umas por cima das outras, por isso o conjunto ocupa 5 células em linha.
    /// </summary>
    public sealed class RampLift : Lift
    {
        const float Speed = BeltSpeed, MinPitch = 1.1f;
        /// <summary>Meio comprimento da tela, sítio onde começa a inclinar, raio dos tambores e das dobras.</summary>
        const float End = 2.4f, Bend = 1.9f, Drum = 0.07f, Fold = 0.6f;
        const float Wide = 0.36f, CleatTall = 0.07f;
        /// <summary>Folga entre a travessa e a peça.</summary>
        const float Gap = 0.03f;

        sealed class Cleat
        {
            public Transform t;
            public float s;
            public PartItem item;
            /// <summary>Quanto a peça vai à frente da travessa, para lá da folga normal.</summary>
            public float lag;
        }

        sealed class Ramp
        {
            public int from, to;
            public Transform t;
            public Track loop, top;
            public Material belt;
            public float moved;
            /// <summary>Quantas vezes a textura cabe na volta toda, por cada unidade de caminho.</summary>
            public float grain;
            public readonly List<Cleat> cleats = new List<Cleat>();
            public PartItem entering;
            public float left;
        }

        readonly List<Ramp> ramps = new List<Ramp>();
        readonly bool down;
        bool held;

        public RampLift(int levels, bool down, Transform parent, Vector3 at, int dir) : base("Rampas", levels, parent, at, dir)
        {
            this.down = down;
            Edge = 2.5f;
            HoleHalf = 2;
            HoleFront = 0.55f;
            HoleBack = -0.55f;
            for (int j = 0; j < this.levels - 1; j++) ramps.Add(down ? Make(j + 1, j) : Make(j, j + 1));
            for (int l = 0; l < this.levels; l++) BuildLevel(l);
            Show(0);
        }

        public override string Status
        {
            get
            {
                int n = 0;
                foreach (var _ in Items) n++;
                return held ? "Uma rampa está parada: espera que a saída fique livre." : $"Sempre a {(down ? "descer" : "subir")}, com {n} peças em cima.";
            }
        }

        public override IEnumerable<PartItem> Items
        {
            get { foreach (var r in ramps) foreach (var c in r.cleats) if (c.item != null) yield return c.item; }
        }

        Ramp From(int level)
        {
            foreach (var r in ramps) if (r.from == level) return r;
            return null;
        }

        // ---------- Andamento ----------

        /// <summary>Da ponta do tapete que entrega até ao princípio da parte de cima da tela.</summary>
        float Lead => Edge - (End - Drum);
        /// <summary>Do meio da peça à travessa que a empurra.</summary>
        static float Behind(PartItem p) => Half(p) + Gap;

        public override bool Request(int level, PartItem next)
        {
            var r = From(level);
            if (r == null || r.entering != null) return false;
            // A peça sai do batente um pouco antes do sítio certo, para a travessa nunca lhe aparecer por baixo.
            float aim = -Lead - Behind(next) - Half(next) - StopGap;
            foreach (var c in r.cleats)
            {
                if (c.item != null || Mathf.Repeat(aim - c.s, r.loop.Length) > 0.12f) continue;
                r.entering = next;
                r.left = 2;
                return true;
            }
            return false;
        }

        public override void Enter(PartItem item, int level, int target, float overshoot)
        {
            var r = From(level);
            r.entering = null;
            float at = -Lead + Mathf.Min(overshoot, 0.2f) - Behind(item);
            Cleat best = null;
            float off = float.MaxValue;
            foreach (var c in r.cleats)
            {
                if (c.item != null) continue;
                float d = Mathf.Repeat(at - c.s + r.loop.Length / 2, r.loop.Length) - r.loop.Length / 2;
                if (Mathf.Abs(d) < Mathf.Abs(off)) { off = d; best = c; }
            }
            best.item = item;
            best.lag = off;
            Watch(item);
            Place(r, best);
        }

        public override void Tick(float dt)
        {
            if (dt <= 0) return;
            float step = Speed * dt;
            held = false;
            foreach (var r in ramps)
            {
                r.left -= dt;
                if (r.left <= 0) r.entering = null;
                float end = r.top.Length + Lead;
                bool stop = false;
                foreach (var c in r.cleats) stop |= c.item != null && Along(r, c) + step >= end && !ExitFree(r.to);
                if (stop) { held = true; Stopped += dt; continue; }

                r.moved = Mathf.Repeat(r.moved + step, r.loop.Length);
                foreach (var c in r.cleats)
                {
                    c.s = Mathf.Repeat(c.s + step, r.loop.Length);
                    if (c.item == null) continue;
                    c.lag = Mathf.MoveTowards(c.lag, 0, step * 0.15f);
                    float at = Along(r, c);
                    if (at < end) continue;
                    var gone = c.item;
                    c.item = null;
                    Deliver(r.to, gone, at - end);
                }
            }
            Show(dt);
        }

        /// <summary>Caminho do meio da peça na parte de cima da tela. Negativo antes de lá chegar.</summary>
        static float Along(Ramp r, Cleat c)
        {
            // Uma travessa que ainda vem a dar a volta ao tambor de trás conta como negativa.
            float s = c.s > r.top.Length + 0.6f ? c.s - r.loop.Length : c.s;
            return s + Behind(c.item) + c.lag;
        }

        void Place(Ramp r, Cleat c)
        {
            float at = Along(r, c), h = Half(c.item) * 0.8f;
            r.top.At(at - h, out var a, out _);
            r.top.At(at + h, out var b, out _);
            r.top.At(at, out var m, out _);
            Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x), p = (a + b) / 2;
            // Numa dobra para baixo a peça assenta ao meio; numa dobra para cima, nas pontas.
            p += n * (Mathf.Max(0, Vector2.Dot(m - p, n)) + c.item.HalfHeight);
            Put(c.item, new Vector3(0, p.y, p.x), Quaternion.LookRotation(new Vector3(0, d.y, d.x), new Vector3(0, n.y, n.x)));
        }

        void Show(float dt)
        {
            foreach (var r in ramps)
            {
                r.belt.SetTextureOffset("_BaseMap", new Vector2(0, -Mathf.Repeat(r.moved * r.grain, 1)));
                bool passing = false;
                foreach (var c in r.cleats)
                {
                    r.loop.At(c.s, out var p, out var d);
                    c.t.localPosition = new Vector3(0, p.y, p.x);
                    c.t.localRotation = Quaternion.LookRotation(new Vector3(0, d.y, d.x), new Vector3(0, d.x, -d.y));
                    if (c.item == null) continue;
                    Place(r, c);
                    passing |= Along(r, c) < -Lead + Half(c.item) + 0.03f;
                }
                Open(r.from, r.entering != null || passing, r.entering != null, dt);
            }
        }

        // ---------- Modelo ----------

        Ramp Make(int from, int to)
        {
            float a = from * LevelHeight + T, b = to * LevelHeight + T, turn = to > from ? 1 : -1;
            var r = new Ramp { from = from, to = to, belt = Mats.Copy("BeltModular") };
            r.t = new GameObject($"Rampa {from + 1}-{to + 1}").transform;
            r.t.SetParent(root, false);

            // Os pontos de baixo ficam à distância de dois raios, medida a direito com a inclinação.
            const float thick = Drum * 2;
            float angle = Mathf.Atan2(b - a, Bend * 2), shift = thick * Mathf.Tan(angle / 2);
            float start = End - Drum;
            r.top = new Track(false, new[] { new Vector2(-start, a), new Vector2(-Bend, a), new Vector2(Bend, b), new Vector2(start, b) }, new[] { 0, Fold, Fold, 0f });
            r.loop = new Track(true, new[]
            {
                new Vector2(-End, a), new Vector2(-Bend, a), new Vector2(Bend, b), new Vector2(End, b),
                new Vector2(End, b - thick), new Vector2(Bend + shift, b - thick), new Vector2(-Bend + shift, a - thick), new Vector2(-End, a - thick)
            }, new[] { Drum, Fold, Fold, Drum, Drum, Fold - turn * thick, Fold + turn * thick, Drum });
            r.grain = Mathf.Round(r.loop.Length) / r.loop.Length;

            var line = new List<(Vector3, Vector3, Vector3, float)>();
            foreach (float s in r.loop.Stops())
            {
                r.loop.At(s, out var p, out var d);
                // No fim da volta o percurso recomeça; o ponto é o mesmo do princípio.
                line.Add((new Vector3(-Wide, p.y, p.x), new Vector3(Wide, p.y, p.x), new Vector3(0, d.x, -d.y), s * r.grain));
            }
            Conveyor.Show("Tela", r.t, Ribbon(line), r.belt, true);

            int n = Mathf.FloorToInt(r.loop.Length / MinPitch);
            var model = CleatModel(out var mats);
            for (int i = 0; i < n; i++) r.cleats.Add(new Cleat { t = Kit.Show("Travessa", r.t, model, mats).transform, s = i * r.loop.Length / n });

            BuildFrame(r, a, b);
            return r;
        }

        /// <summary>Travessa de plástico com três reforços atrás. A origem é a superfície da tela.</summary>
        static Mesh CleatModel(out Material[] mats)
        {
            var k = new Kit();
            k.Box(new Vector3(0, 0.005f, -0.004f), new Vector3(0.68f, 0.01f, 0.05f), Pal.Navy, 0.002f);
            k.Box(new Vector3(0, CleatTall / 2 + 0.004f, 0), new Vector3(0.66f, CleatTall, 0.014f), Pal.Navy, 0.004f);
            foreach (float x in new[] { -0.24f, 0, 0.24f })
            {
                k.Face(Pal.Navy, new Vector3(x + 0.006f, 0.006f, -0.03f), new Vector3(x + 0.006f, 0.056f, -0.007f), new Vector3(x + 0.006f, 0.006f, -0.007f));
                k.Face(Pal.Navy, new Vector3(x - 0.006f, 0.006f, -0.007f), new Vector3(x - 0.006f, 0.056f, -0.007f), new Vector3(x - 0.006f, 0.006f, -0.03f));
                k.Face(Pal.Navy, new Vector3(x - 0.006f, 0.056f, -0.007f), new Vector3(x + 0.006f, 0.056f, -0.007f), new Vector3(x + 0.006f, 0.006f, -0.03f), new Vector3(x - 0.006f, 0.006f, -0.03f));
            }
            return k.ToMesh("Travessa", out mats);
        }

        /// <summary>Barra ao longo da rampa, entre as alturas y0 e y1 medidas a direito com a tela.</summary>
        static void Bar(Kit k, Track t, float s0, float s1, float x, float half, float y0, float y1, int color)
        {
            var rings = new List<Vector3[]>();
            void Add(float s)
            {
                t.At(s, out var p, out var d);
                var n = new Vector2(-d.y, d.x);
                Vector2 lo = p + n * y0, hi = p + n * y1;
                rings.Add(new[] { new Vector3(x - half, lo.y, lo.x), new Vector3(x + half, lo.y, lo.x), new Vector3(x + half, hi.y, hi.x), new Vector3(x - half, hi.y, hi.x) });
            }
            Add(s0);
            foreach (float s in t.Stops(0.12f)) if (s > s0 + 0.01f && s < s1 - 0.01f) Add(s);
            Add(s1);
            Sweep(k, color, rings);
        }

        void BuildFrame(Ramp r, float a, float b)
        {
            var k = new Kit();
            float len = r.top.Length, from = -0.06f, to = len + 0.06f;
            // Mesa onde a tela desliza.
            Bar(k, r.top, 0.05f, len - 0.05f, 0, Wide - 0.02f, -0.03f, -0.008f, Pal.SteelDark);
            foreach (int s in Sides)
            {
                Bar(k, r.top, from, to, s * 0.405f, 0.012f, -0.17f, 0.04f, Pal.Green);
                foreach (float y in new[] { -0.163f, 0.033f }) Bar(k, r.top, from, to, s * 0.428f, 0.013f, y - 0.007f, y + 0.007f, Pal.Green);
                // Guarda: varão em postes curtos.
                Bar(k, r.top, 0.02f, len - 0.02f, s * 0.43f, 0.009f, 0.2f, 0.22f, Pal.SteelLight);
                for (int i = 0; i <= 8; i++)
                {
                    r.top.At(Mathf.Lerp(0.04f, len - 0.04f, i / 8f), out var p, out var d);
                    k.At(new Vector3(s * 0.43f, p.y, p.x), Quaternion.LookRotation(new Vector3(0, d.y, d.x), new Vector3(0, d.x, -d.y)))
                        .Box(new Vector3(0, 0.11f, 0), new Vector3(0.014f, 0.2f, 0.026f), Pal.SteelLight).Reset();
                }
                // Treliça por baixo da parte inclinada, para ela não vergar ao meio.
                float s0 = End - Bend + 0.35f, s1 = len - s0;
                Bar(k, r.top, s0, s1, s * 0.405f, 0.016f, -0.4f, -0.365f, Pal.Green);
                const int bays = 6;
                for (int i = 0; i <= bays; i++)
                {
                    Vector3 hi = Below(r.top, Mathf.Lerp(s0, s1, i / (float)bays), s * 0.405f, -0.17f), lo = Below(r.top, Mathf.Lerp(s0, s1, i / (float)bays), s * 0.405f, -0.38f);
                    k.Rod(lo, hi, 0.011f, 6, Pal.SteelLight);
                    if (i < bays) k.Rod(lo, Below(r.top, Mathf.Lerp(s0, s1, (i + 1f) / bays), s * 0.405f, -0.17f), 0.009f, 6, Pal.SteelLight);
                }
                // Pernas nas duas pontas, cada uma no piso do seu nível.
                foreach (var (z, y) in new[] { (-2.2f, a), (2.2f, b) })
                {
                    k.Box(new Vector3(s * 0.4f, y - T + (T - 0.16f) / 2, z), new Vector3(0.05f, T - 0.16f, 0.05f), Pal.Charcoal, 0.006f);
                    k.Box(new Vector3(s * 0.4f, y - T + 0.012f, z), new Vector3(0.12f, 0.024f, 0.12f), Pal.SteelDark, 0.006f);
                }
            }
            foreach (float s in new[] { 0.3f, len * 0.35f, len * 0.65f, len - 0.3f })
            {
                r.top.At(s, out _, out var d);
                k.At(Below(r.top, s, 0, -0.185f), Quaternion.LookRotation(new Vector3(0, d.y, d.x), new Vector3(0, d.x, -d.y)))
                    .Box(Vector3.zero, new Vector3(0.84f, 0.03f, 0.05f), Pal.SteelDark, 0.005f).Reset();
            }
            // Veios dos tambores e o motor na ponta de cima.
            foreach (var (z, y) in new[] { (-End + Drum, a - Drum), (End - Drum, b - Drum) })
            {
                k.Rod(new Vector3(-Wide, y, z), new Vector3(Wide, y, z), Drum - 0.006f, 16, Pal.Rubber);
                k.Rod(new Vector3(-0.45f, y, z), new Vector3(0.45f, y, z), 0.018f, 10, Pal.SteelLight);
            }
            float mz = b > a ? End - Drum : Drum - End, my = Mathf.Max(a, b) - Drum;
            k.Box(new Vector3(0.5f, my, mz), new Vector3(0.1f, 0.15f, 0.15f), Pal.Teal, 0.012f);
            k.Rod(new Vector3(0.55f, my, mz), new Vector3(0.76f, my, mz), 0.06f, 16, Pal.Teal);
            for (int i = 0; i < 4; i++) k.Rod(new Vector3(0.57f + i * 0.045f, my, mz), new Vector3(0.58f + i * 0.045f, my, mz), 0.068f, 16, Pal.Teal);
            k.Rod(new Vector3(0.76f, my, mz), new Vector3(0.8f, my, mz), 0.056f, 16, Pal.Charcoal);
            k.Build("Estrutura", r.t);
        }

        static Vector3 Below(Track t, float s, float x, float y)
        {
            t.At(s, out var p, out var d);
            return new Vector3(x, p.y + d.x * y, p.x - d.y * y);
        }

        /// <summary>Batente à entrada, placa e guardas à volta do buraco de cada piso.</summary>
        void BuildLevel(int l)
        {
            float y = l * LevelHeight;
            var k = new Kit();
            Sign(k, l, -Edge - 0.06f);
            if (From(l) != null) Gate(k, l, -Edge, -Edge - 0.06f);
            if (l > 0) foreach (int s in Sides) Rail(k, new Vector3(s * 0.66f, y, -2), new Vector3(s * 0.66f, y, 2));
            k.Build("Nível " + (l + 1), root);
        }
    }
}
