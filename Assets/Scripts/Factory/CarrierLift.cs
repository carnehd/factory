using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Elevador contínuo de garfos. Uma fila de garfos anda sempre à roda, presa a duas correntes iguais mas
    /// desviadas uma da outra, o que os mantém sempre na horizontal. Sobem do lado da entrada, passam por cima e
    /// descem do lado da saída. Em cada nível há um pente de rolos de cada lado, que entra no poço quando é
    /// preciso: os garfos passam pelo meio dos rolos, levantam a peça ao subir e pousam-na ao descer.
    /// </summary>
    public sealed class CarrierLift : Lift
    {
        /// <summary>Meia distância entre a subida e a descida, e raio das voltas das correntes.</summary>
        const float W = 0.5f, Round = 0.18f;
        const float Speed = 1, MinPitch = 1.5f;
        /// <summary>Quanto o pente anda para sair do poço, e em quanto tempo.</summary>
        const float Out = 0.72f, OutTime = 0.35f;
        const float R = 0.03f, CombHalf = 0.36f, CombThick = 0.09f, ForkThick = 0.06f;
        /// <summary>Planos das duas correntes, e onde cada garfo se prende a elas, a contar do meio do garfo.</summary>
        const float ChainA = -0.5f, ChainB = -0.57f;
        static readonly Vector2 PinA = new Vector2(0, -0.03f), PinB = new Vector2(0.13f, 0.3f);
        static readonly float[] RollerAt = { -0.325f, -0.195f, -0.065f, 0.065f, 0.195f, 0.325f };

        sealed class Carrier
        {
            public Transform t;
            public float s;
            public Vector2 p;
            public PartItem item;
            /// <summary>Nível para onde vai a peça, e nível a que este garfo vazio está prometido, ou -1.</summary>
            public int target = -1, promised = -1;
        }

        sealed class Comb
        {
            public bool output;
            public int level;
            /// <summary>Altura do topo dos rolos, lado do poço e sítio no percurso dos garfos.</summary>
            public float y, side, s;
            /// <summary>0 = fora do poço, 1 = dentro.</summary>
            public float ext;
            public bool want;
            public Transform slide;
            public readonly List<Transform> rollers = new List<Transform>();
            public PartItem item, coming;
            public int target;
            public float z, roll, left, clear;
            /// <summary>Garfo que vem cá pousar a peça, e o que acabou de a pousar.</summary>
            public Carrier next, from;
        }

        readonly Track path;
        readonly ChainLoop chain;
        readonly List<Carrier> carriers = new List<Carrier>();
        readonly Comb[] ins, outs;
        readonly List<Comb> combs = new List<Comb>();
        readonly List<Transform> wheels = new List<Transform>();
        readonly float[] served;
        readonly float low, high;
        float clock, speed, moved;
        bool held;

        public CarrierLift(int levels, Transform parent, Vector3 at, int dir) : base("Elevador de garfos", levels, parent, at, dir)
        {
            Edge = 1;
            HoleHalf = 1;
            HoleFront = 0.5f;
            HoleBack = -1.2f;
            DeckFront = 1.75f;
            DeckBack = -1.9f;
            low = 0.14f;
            high = (this.levels - 1) * LevelHeight + T + 0.95f;
            path = new Track(true, new[] { new Vector2(-W, low), new Vector2(-W, high), new Vector2(W, high), new Vector2(W, low) }, new[] { Round, Round, Round, Round });
            served = new float[this.levels];
            ins = new Comb[this.levels];
            outs = new Comb[this.levels];

            BuildMast();
            for (int l = 0; l < this.levels; l++)
            {
                BuildLevel(l);
                ins[l] = MakeComb(l, false);
                outs[l] = MakeComb(l, true);
            }
            chain = new ChainLoop(path, 0.08f, root, new Vector3(ChainA, PinA.y, PinA.x), new Vector3(ChainB, PinB.y, PinB.x));
            int n = Mathf.FloorToInt(path.Length / MinPitch);
            var model = ForkModel(out var mats);
            for (int i = 0; i < n; i++)
            {
                var c = new Carrier { t = Kit.Show("Garfo", root, model, mats).transform, s = i * path.Length / n };
                path.At(c.s, out c.p, out _);
                carriers.Add(c);
            }
            Show(0);
        }

        public override string Status
        {
            get
            {
                int full = 0;
                foreach (var c in carriers) if (c.item != null) full++;
                return held ? "Parado: espera que uma saída fique livre." : $"Sempre a andar, com {full} de {carriers.Count} garfos cheios.";
            }
        }

        public override IEnumerable<PartItem> Items
        {
            get
            {
                foreach (var c in carriers) if (c.item != null) yield return c.item;
                foreach (var b in combs) if (b.item != null) yield return b.item;
            }
        }

        // ---------- Andamento ----------

        static float Tall(PartItem p) => p.HalfHeight * 2;

        /// <summary>O que falta ao garfo para chegar ao pente.</summary>
        float Ahead(Carrier c, Comb b) => Mathf.Repeat(b.s - c.s, path.Length);

        /// <summary>O garfo que chega primeiro ao pente.</summary>
        Carrier Next(Comb b)
        {
            Carrier best = null;
            float least = float.MaxValue;
            foreach (var c in carriers)
            {
                float d = Ahead(c, b);
                if (d < least) { least = d; best = c; }
            }
            return best;
        }

        /// <summary>O que a peça demora do batente ao meio do pente.</summary>
        static float ToComb(PartItem p) => (Edge1 - W + Half(p) + StopGap) / BeltSpeed;
        const float Edge1 = 1;

        public override bool Request(int level, PartItem next)
        {
            var b = ins[level];
            if (b.ext < 1 || b.item != null || b.coming != null) return false;
            var c = Next(b);
            if (c.item != null || c.promised != level || Ahead(c, b) < ToComb(next) * Speed + 0.06f) return false;
            // O garfo que passou antes já tem de ir acima da peça que vai entrar.
            float half = Half(next), top = b.y + Tall(next) + 0.03f;
            foreach (var o in carriers)
                if (o != c && Touch(o, o.p, -Edge1 - 0.2f, -W + half, b.y, top)) return false;
            b.coming = next;
            b.z = -Edge1 - half - StopGap;
            b.left = 2;
            return true;
        }

        public override void Enter(PartItem item, int level, int target, float overshoot)
        {
            var b = ins[level];
            b.item = item;
            b.coming = null;
            b.target = Mathf.Clamp(target, 0, levels - 1);
            b.z = -Edge1 + Mathf.Min(overshoot, 0.2f);
            Watch(item);
            Place(b);
        }

        public override void Tick(float dt)
        {
            if (dt <= 0) return;
            clock += dt;
            Promise();
            foreach (var b in combs) Work(b, dt);

            speed = Mathf.MoveTowards(speed, Speed, Speed * 4 * dt);
            float step = speed * dt;
            held = Blocked(step);
            if (held) { speed = 0; Stopped += dt; }
            else Advance(step);
            Show(dt);
        }

        /// <summary>Dá cada garfo vazio ao nível que está há mais tempo à espera, para os de baixo não os gastarem todos.</summary>
        void Promise()
        {
            foreach (var c in carriers)
            {
                if (c.item != null || c.promised >= 0) continue;
                int best = -1;
                for (int l = 0; l < levels; l++)
                {
                    float d = Ahead(c, ins[l]);
                    if (d < 1.15f || d > path.Length * 0.5f || (best >= 0 && served[l] >= served[best])) continue;
                    int want = Waiting[l] + (ins[l].item != null || ins[l].coming != null ? 1 : 0);
                    foreach (var o in carriers) if (o.promised == l) want--;
                    if (want > 0) best = l;
                }
                if (best < 0) continue;
                c.promised = best;
                served[best] = clock;
            }
        }

        void Work(Comb b, float dt)
        {
            b.clear -= dt;
            b.left -= dt;
            float step = BeltSpeed * dt;
            if (b.output)
            {
                var c = Next(b);
                float d = Ahead(c, b);
                if (b.next == null && b.item == null && b.clear <= 0 && c.item != null && c.target == b.level && d > 0.38f && d < 0.62f
                    && ExitFree(b.level) && !Threat(b, c, 0.05f)) b.next = c;
                b.want = b.next != null || b.item != null || b.clear > 0;
                if (b.item != null && b.from != null && b.from.p.y < b.y - 0.02f && ExitFree(b.level)) b.from = null;
                if (b.item != null && b.from == null)
                {
                    b.z += step;
                    b.roll += step;
                    if (b.z >= Edge1)
                    {
                        // O pente só sai quando a ponta de trás da peça tiver passado o último rolo.
                        b.clear = Mathf.Max(0.02f, (W + CombHalf + 0.02f + Half(b.item) - b.z) / BeltSpeed);
                        var gone = b.item;
                        b.item = null;
                        Deliver(b.level, gone, b.z - Edge1);
                    }
                }
                else if (b.clear > 0) b.roll += step;
            }
            else
            {
                // A peça que ia entrar foi-se embora.
                if (b.coming != null && b.left <= 0) b.coming = null;
                var c = Next(b);
                bool mine = c.item == null && c.promised == b.level;
                b.want = b.item != null || b.coming != null || (mine && !Threat(b, c, 0));
                if (b.coming != null) { b.z = Mathf.Min(b.z + step, -Edge1 + 0.1f); b.roll += step; }
                else if (b.item != null && b.z < -W) { b.z = Mathf.Min(-W, b.z + step); b.roll += step; }
            }
            b.ext = Mathf.MoveTowards(b.ext, b.want ? 1 : 0, dt / OutTime);
        }

        /// <summary>Os garfos, ou a peça que levam, apanham esta zona (de z0 a z1 e de y0 a y1)?</summary>
        static bool Touch(Carrier c, Vector2 p, float z0, float z1, float y0, float y1)
        {
            const float tines = 0.28f;
            if (p.y - ForkThick < y1 && p.y > y0 && p.x - tines < z1 && p.x + tines > z0) return true;
            if (c.item == null) return false;
            float h = Half(c.item);
            return p.y < y1 && p.y + Tall(c.item) > y0 && p.x - h < z1 && p.x + h > z0;
        }

        /// <summary>A peça de um garfo bate nos rolos do pente? Os garfos não contam, porque passam pelo meio.</summary>
        static bool Hits(Carrier c, Vector2 p, Comb b)
        {
            if (c.item == null) return false;
            float h = Half(c.item);
            return p.y < b.y - 0.001f && p.y + Tall(c.item) > b.y - CombThick - 0.02f && p.x - h < b.side + CombHalf && p.x + h > b.side - CombHalf;
        }

        /// <summary>Vem aí uma peça, sem ser a deste garfo, que precisa do pente recolhido?</summary>
        bool Threat(Comb b, Carrier except, float look)
        {
            foreach (var c in carriers)
            {
                if (c == except || c.item == null) continue;
                if (Hits(c, c.p, b)) return true;
                if (look <= 0) continue;
                path.At(c.s + look, out var p, out _);
                if (Hits(c, p, b)) return true;
            }
            return false;
        }

        /// <summary>Segurança: as correntes não andam se alguma peça fosse bater num pente ou noutra peça.</summary>
        bool Blocked(float step)
        {
            const float margin = 0.02f;
            foreach (var c in carriers)
            {
                path.At(c.s + step + margin, out var p, out _);
                foreach (var b in combs)
                {
                    if (Mathf.Abs(p.y - b.y) > 2) continue;
                    if (b.next == c)
                    {
                        if (b.ext < 1 && p.y < b.y) return true;
                    }
                    else if (b.ext > 0.05f && Hits(c, p, b)) return true;

                    var on = b.item ?? b.coming;
                    if (on == null || b.from == c) continue;
                    bool lifts = !b.output && c.item == null && c.promised == b.level;
                    if (lifts && b.item != null && b.z >= -W) continue;
                    float h = Half(on);
                    if (Touch(c, p, b.z - h, b.z + h, b.y, b.y + Tall(on))) return true;
                }
            }
            return false;
        }

        void Advance(float step)
        {
            moved = Mathf.Repeat(moved + step, path.Length * 100);
            foreach (var c in carriers)
            {
                float s = c.s;
                foreach (var b in combs)
                {
                    if (Mathf.Repeat(b.s - s, path.Length) > step) continue;
                    if (b.output)
                    {
                        if (b.next != c) continue;
                        b.next = null;
                        b.item = c.item;
                        b.from = c;
                        b.z = W;
                        c.item = null;
                        c.target = -1;
                    }
                    else if (c.promised == b.level)
                    {
                        // Ao subir, o garfo levanta a peça do pente. Se não houver nenhuma, fica livre para outro nível.
                        c.promised = -1;
                        if (b.item == null || b.z < -W) continue;
                        c.item = b.item;
                        c.target = b.target;
                        b.item = null;
                    }
                }
                c.s = Mathf.Repeat(s + step, path.Length);
                path.At(c.s, out c.p, out _);
            }
        }

        void Place(Comb b)
        {
            if (b.item != null) Put(b.item, new Vector3(0, b.y + b.item.HalfHeight, b.z), Quaternion.identity);
        }

        void Show(float dt)
        {
            chain.Roll(moved);
            var turn = Quaternion.AngleAxis(Mathf.Repeat(moved / Round * Mathf.Rad2Deg, 360), Vector3.right);
            foreach (var w in wheels) w.localRotation = turn;
            foreach (var c in carriers)
            {
                c.t.localPosition = new Vector3(0, c.p.y, c.p.x);
                if (c.item != null) Put(c.item, new Vector3(0, c.p.y + c.item.HalfHeight, c.p.x), Quaternion.identity);
            }
            foreach (var b in combs)
            {
                b.slide.localPosition = new Vector3((1 - Mathf.SmoothStep(0, 1, b.ext)) * Out, b.y, b.side);
                b.roll = Mathf.Repeat(b.roll, R * Mathf.PI * 2);
                var q = Quaternion.AngleAxis(b.roll / R * Mathf.Rad2Deg, Vector3.right);
                foreach (var r in b.rollers) r.localRotation = q;
                Place(b);
                if (b.output) continue;
                bool open = b.coming != null || (b.item != null && b.z - Half(b.item) < -0.96f);
                Open(b.level, open, open, dt);
            }
        }

        // ---------- Modelo ----------

        /// <summary>Cinco garfos em consola, com a chapa que os prende às duas correntes. A origem é o topo dos garfos, ao meio.</summary>
        static Mesh ForkModel(out Material[] mats)
        {
            var k = new Kit();
            for (int i = -2; i <= 2; i++)
            {
                k.Box(new Vector3(-0.05f, -0.031f, i * 0.13f), new Vector3(0.82f, 0.05f, 0.028f), Pal.Yellow, 0.005f);
                k.Box(new Vector3(0, -0.004f, i * 0.13f), new Vector3(0.6f, 0.008f, 0.02f), Pal.Rubber);
            }
            k.Box(new Vector3(-0.45f, -0.03f, 0), new Vector3(0.03f, 0.06f, 0.6f), Pal.Yellow, 0.005f);
            // Encosto da peça e chapa de suspensão.
            foreach (int s in Sides) k.Box(new Vector3(-0.44f, 0.14f, s * 0.22f), new Vector3(0.014f, 0.3f, 0.03f), Pal.SteelDark);
            k.Box(new Vector3(-0.44f, 0.28f, 0), new Vector3(0.016f, 0.03f, 0.47f), Pal.SteelDark);
            k.Box(new Vector3(-0.457f, 0.13f, 0.065f), new Vector3(0.016f, 0.42f, 0.2f), Pal.Yellow, 0.004f);
            foreach (var (pin, x) in new[] { (PinA, ChainA), (PinB, ChainB) })
            {
                k.Rod(new Vector3(-0.46f, pin.y, pin.x), new Vector3(x - 0.015f, pin.y, pin.x), 0.013f, 8, Pal.SteelLight);
                k.Rod(new Vector3(-0.447f, pin.y, pin.x), new Vector3(-0.468f, pin.y, pin.x), 0.028f, 8, Pal.SteelDark);
            }
            return k.ToMesh("Garfo", out mats);
        }

        /// <summary>Estrutura atrás das correntes: pilares, travessas, guias, rodas dentadas e o motor em cima.</summary>
        void BuildMast()
        {
            const float back = -0.74f, post = 0.7f;
            var k = new Kit();
            float top = high + 0.5f;
            foreach (int s in Sides)
            {
                k.Box(new Vector3(back, top / 2, s * post), new Vector3(0.1f, top, 0.1f), Pal.Blue, 0.008f);
                k.Box(new Vector3(back, 0.012f, s * post), new Vector3(0.26f, 0.024f, 0.26f), Pal.SteelDark, 0.006f);
                foreach (int x in Sides) foreach (int z in Sides) k.Cyl(new Vector3(back + x * 0.09f, 0.024f, s * post + z * 0.09f), 0.014f, 0.014f, 0.016f, 6, Pal.SteelLight);
            }
            int bays = Mathf.Max(2, Mathf.RoundToInt(top / (LevelHeight * 0.5f)));
            float bay = (top - 0.2f) / bays;
            for (int i = 0; i <= bays; i++)
            {
                float y = 0.1f + i * bay;
                k.Box(new Vector3(back - 0.02f, y, 0), new Vector3(0.05f, 0.07f, post * 2), Pal.Blue, 0.005f);
                if (i < bays)
                {
                    int d = i % 2 == 0 ? 1 : -1;
                    k.Rod(new Vector3(back - 0.04f, y + 0.04f, -d * 0.66f), new Vector3(back - 0.04f, y + bay - 0.04f, d * 0.66f), 0.012f, 6, Pal.SteelLight);
                }
                if (i == 0 || i == bays) continue;
                // Esquadros que seguram as guias das correntes.
                foreach (float z in new[] { -0.455f, 0.455f }) k.Box(new Vector3(-0.61f, y, z), new Vector3(0.24f, 0.03f, 0.02f), Pal.SteelDark);
                foreach (float z in new[] { -0.325f, 0.585f }) k.Box(new Vector3(-0.645f, y, z), new Vector3(0.17f, 0.03f, 0.02f), Pal.SteelDark);
            }
            // Guias por dentro das retas, para as correntes não abanarem.
            float y0 = low + Round, y1 = high - Round;
            foreach (int s in Sides)
            {
                k.Box(new Vector3(ChainA, (y0 + y1) / 2 + PinA.y, s * (W - 0.03f) + PinA.x), new Vector3(0.016f, y1 - y0 - 0.1f, 0.02f), Pal.Cream);
                k.Box(new Vector3(ChainB, (y0 + y1) / 2 + PinB.y, s * (W - 0.03f) + PinB.x), new Vector3(0.016f, y1 - y0 - 0.1f, 0.02f), Pal.Cream);
            }

            var wheel = WheelModel(out var mats);
            foreach (float y in new[] { y0, y1 })
                foreach (var (pin, x) in new[] { (PinA, ChainA), (PinB, ChainB) })
                {
                    k.Box(new Vector3(back + 0.02f, y + pin.y, 0), new Vector3(0.06f, 0.08f, post * 2), Pal.Blue, 0.006f);
                    foreach (int s in Sides)
                    {
                        var c = new Vector3(x, y + pin.y, s * (W - Round) + pin.x);
                        k.Rod(new Vector3(x - 0.01f, c.y, c.z), new Vector3(back, c.y, c.z), 0.02f, 10, Pal.SteelLight);
                        k.Rod(new Vector3(back + 0.1f, c.y, c.z), new Vector3(back + 0.04f, c.y, c.z), 0.05f, 12, Pal.SteelDark);
                        var t = Kit.Show("Roda dentada", root, wheel, mats).transform;
                        t.localPosition = c;
                        wheels.Add(t);
                    }
                }

            // Motor com redutor, ligado à roda de cima da corrente de trás.
            var m = new Vector3(back - 0.04f, y1 + PinB.y, W - Round + PinB.x);
            k.Box(m + new Vector3(-0.1f, 0, 0), new Vector3(0.18f, 0.2f, 0.2f), Pal.Teal, 0.02f);
            k.Rod(m + new Vector3(-0.19f, 0, 0), m + new Vector3(-0.4f, 0, 0), 0.078f, 16, Pal.Teal);
            for (int i = 0; i < 4; i++) k.Rod(m + new Vector3(-0.21f - i * 0.045f, 0, 0), m + new Vector3(-0.222f - i * 0.045f, 0, 0), 0.088f, 16, Pal.Teal);
            k.Rod(m + new Vector3(-0.4f, 0, 0), m + new Vector3(-0.46f, 0, 0), 0.08f, 16, Pal.Charcoal);
            // Quadro elétrico e o cabo até ao motor.
            k.Box(new Vector3(back, 1.35f, 0.83f), new Vector3(0.3f, 0.46f, 0.14f), Pal.Cream, 0.01f);
            k.Box(new Vector3(back + 0.155f, 1.35f, 0.83f), new Vector3(0.012f, 0.4f, 0.11f), Pal.SteelLight, 0.004f);
            k.Box(new Vector3(back + 0.163f, 1.47f, 0.83f), new Vector3(0.006f, 0.02f, 0.02f), Pal.GlowGreen);
            k.Cyl(new Vector3(back - 0.03f, 1.58f, 0.78f), 0.01f, 0.01f, m.y - 1.58f, 6, Pal.Rubber);
            k.Build("Estrutura", root);
        }

        static Mesh WheelModel(out Material[] mats)
        {
            var k = new Kit();
            const float r = Round - 0.02f;
            k.Lathe(24, false, (-0.008f, 0.02f, Pal.Steel), (-0.008f, r, Pal.SteelDark), (0.008f, r, Pal.Steel), (0.008f, 0.02f, Pal.Steel));
            k.Rod(new Vector3(-0.016f, 0, 0), new Vector3(0.016f, 0, 0), 0.045f, 12, Pal.SteelDark);
            for (int i = 0; i < 14; i++)
            {
                var q = Quaternion.AngleAxis(i * 360f / 14, Vector3.right);
                k.At(q * new Vector3(0, Round - 0.012f, 0), q).Box(Vector3.zero, new Vector3(0.012f, 0.03f, 0.026f), Pal.SteelDark);
            }
            // Furos de alívio: é por eles que se vê a roda a rodar.
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.AngleAxis(i * 90, Vector3.right);
                k.At(q * new Vector3(0, 0.1f, 0), q).Rod(new Vector3(-0.0095f, 0, 0), new Vector3(0.0095f, 0, 0), 0.028f, 10, Pal.Charcoal);
            }
            k.Reset();
            return k.ToMesh("Roda dentada", out mats);
        }

        /// <summary>O que é fixo em cada nível: batente, rolos de passagem, guias dos pentes, placa e guardas.</summary>
        void BuildLevel(int l)
        {
            float y = l * LevelHeight;
            var k = new Kit();
            Sign(k, l, -1.06f);
            Gate(k, l, -1, -1.06f);
            foreach (int s in Sides)
            {
                // Rolo fixo entre a ponta do tapete e o pente.
                var roller = Conveyor.Roller(0.405f, R, R);
                Kit.Show("Rolo", root, roller.mesh, roller.mats).transform.localPosition = new Vector3(0, y + T - R, s * 0.93f);
                foreach (int x in Sides) k.Box(new Vector3(x * 0.428f, y + T - 0.06f, s * 0.955f), new Vector3(0.016f, 0.11f, 0.09f), Pal.Blue, 0.003f);

                // Duas calhas por onde o pente corre, com o cilindro sem haste ao meio.
                foreach (int e in Sides)
                {
                    float z = s * W + e * 0.3f;
                    k.Box(new Vector3(0.93f, y + T - 0.205f, z), new Vector3(0.86f, 0.05f, 0.035f), Pal.Blue, 0.004f);
                    k.Rod(new Vector3(0.51f, y + T - 0.168f, z), new Vector3(1.35f, y + T - 0.168f, z), 0.014f, 8, Pal.SteelLight);
                    foreach (float x in new[] { 0.64f, 1.3f })
                    {
                        k.Box(new Vector3(x, y + (T - 0.23f) / 2, z), new Vector3(0.05f, T - 0.23f, 0.05f), Pal.Blue, 0.005f);
                        k.Box(new Vector3(x, y + 0.01f, z), new Vector3(0.11f, 0.02f, 0.11f), Pal.SteelDark, 0.004f);
                    }
                }
                k.Box(new Vector3(0.93f, y + T - 0.2f, s * W), new Vector3(0.86f, 0.05f, 0.06f), Pal.Steel, 0.006f);
                foreach (float x in new[] { 0.64f, 1.3f }) k.Box(new Vector3(x, y + T - 0.22f, s * W), new Vector3(0.04f, 0.03f, 0.6f), Pal.Blue, 0.004f);
                if (l > 0) k.Box(new Vector3(-0.74f, y - 0.1f, s * 0.85f), new Vector3(0.08f, 0.08f, 0.22f), Pal.SteelDark, 0.006f);
                Rail(k, new Vector3(0.7f, y, s * 1.06f), new Vector3(1.5f, y, s * 1.06f));
            }
            Rail(k, new Vector3(1.5f, y, -1.06f), new Vector3(1.5f, y, 1.06f));
            k.Build("Nível " + (l + 1), root);
        }

        /// <summary>Pente: seis rolos presos só de um lado, numa travessa que corre para fora do poço.</summary>
        Comb MakeComb(int l, bool output)
        {
            float y = l * LevelHeight + T;
            float up = y - low - Round, down = path.Length / 2 + (high - Round - y);
            var b = new Comb { output = output, level = l, y = y, side = output ? W : -W, s = output ? down : up };
            b.slide = new GameObject(output ? "Pente de saída" : "Pente de entrada").transform;
            b.slide.SetParent(root, false);
            var k = new Kit();
            k.Box(new Vector3(0.47f, -0.04f, 0), new Vector3(0.05f, 0.08f, 0.75f), output ? Pal.Green : Pal.Orange, 0.006f);
            k.Box(new Vector3(0.51f, -0.04f, 0), new Vector3(0.03f, 0.065f, 0.7f), Pal.Charcoal, 0.008f);
            k.Rod(new Vector3(0.53f, -0.04f, 0.1f), new Vector3(0.66f, -0.04f, 0.1f), 0.032f, 12, Pal.Teal);
            foreach (int e in Sides)
            {
                k.Box(new Vector3(0.48f, -0.1f, e * 0.3f), new Vector3(0.03f, 0.07f, 0.06f), Pal.SteelDark, 0.004f);
                k.Box(new Vector3(0.52f, -0.16f, e * 0.3f), new Vector3(0.12f, 0.05f, 0.06f), Pal.SteelDark, 0.006f);
            }
            k.Box(new Vector3(0.52f, -0.155f, 0), new Vector3(0.1f, 0.04f, 0.08f), Pal.SteelDark, 0.006f);
            k.Box(new Vector3(0.48f, -0.11f, 0), new Vector3(0.03f, 0.07f, 0.06f), Pal.SteelDark);
            foreach (float z in RollerAt) k.Rod(new Vector3(0.42f, -R, z), new Vector3(0.447f, -R, z), 0.022f, 8, Pal.SteelLight);
            k.Build("Travessa", b.slide);
            var roller = Conveyor.Roller(0.385f, R, R);
            foreach (float z in RollerAt)
            {
                var t = Kit.Show("Rolo", b.slide, roller.mesh, roller.mats).transform;
                t.localPosition = new Vector3(0.03f, -R, z);
                b.rollers.Add(t);
            }
            combs.Add(b);
            return b;
        }
    }
}
