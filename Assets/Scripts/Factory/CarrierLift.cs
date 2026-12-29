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
        const float W = RealForks.W, Round = RealForks.Round;
        const float Speed = 1, MinPitch = 1.5f;
        /// <summary>Em quanto tempo o pente sai do poço.</summary>
        const float OutTime = 0.35f;
        const float R = RealForks.R, CombHalf = 0.36f, CombThick = 0.09f, ForkThick = 0.06f;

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

        readonly RealRun chain;
        /// <summary>A volta toda das correntes, e de elo a elo.</summary>
        readonly float length, pitch;
        readonly List<Carrier> carriers = new List<Carrier>();
        readonly Comb[] ins, outs;
        readonly List<Comb> combs = new List<Comb>();
        readonly List<(Transform t, float turn)> wheels = new List<(Transform, float)>();
        readonly float[] served;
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
            int tall = this.levels;
            (length, pitch) = (RealForks.Length(tall), RealForks.Pitch(tall));
            served = new float[this.levels];
            ins = new Comb[this.levels];
            outs = new Comb[this.levels];

            Model("Garfos, estrutura " + tall, k => { RealForks.Body(k.On, tall); for (int l = 0; l < tall; l++) RealForks.Floor(k.On, l, tall); });
            foreach (var (place, turn) in RealForks.Wheels(tall))
            {
                var w = Model("Garfos, roda", k => RealForks.Wheel(k.On));
                w.localPosition = place;
                wheels.Add((w, turn));
            }
            for (int l = 0; l < this.levels; l++)
            {
                ins[l] = MakeComb(l, false);
                outs[l] = MakeComb(l, true);
                Entrance(l, -1.06f);
            }
            chain = new RealRun("Corrente", root, "RealSteel", pitch, RealForks.Links(tall), Vector3.right,
                new System.Action<Mold>[] { m => RealLift.ChainLink(m, pitch, 0.026f, true), m => RealLift.ChainLink(m, pitch, 0.026f, false) },
                new Vector3(RealForks.ChainA, RealForks.PinA.y, RealForks.PinA.x), new Vector3(RealForks.ChainB, RealForks.PinB.y, RealForks.PinB.x));
            OnlyNear(chain.go);
            int n = Mathf.FloorToInt(length / MinPitch);
            for (int i = 0; i < n; i++)
            {
                var c = new Carrier { t = Model("Garfos, garfo", k => RealForks.Fork(k.On)), s = i * length / n };
                c.p = RealForks.Place(c.s, tall);
                carriers.Add(c);
            }
            Show(0);
            Ready();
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
        float Ahead(Carrier c, Comb b) => Mathf.Repeat(b.s - c.s, length);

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

        internal override void Pack(List<Moving> to)
        {
            to.Add(new Moving { spot = 10, x = moved });
            for (int i = 0; i < carriers.Count; i++)
                if (carriers[i] is Carrier c && (c.item != null || c.promised >= 0)) to.Add(new Moving { item = c.item, spot = 11, a = i, b = c.item != null ? c.target : c.promised });
            for (int i = 0; i < combs.Count; i++)
                if (combs[i] is Comb b && (b.item != null || b.next != null || b.ext > 0 || b.clear > 0))
                    to.Add(new Moving { item = b.item, spot = 12, a = i, b = b.target, x = b.z, y = b.ext, at = new Vector3(carriers.IndexOf(b.next), carriers.IndexOf(b.from), b.clear) });
        }

        internal override void Unpack(Moving f)
        {
            if (f.spot == 10)
            {
                moved = f.x;
                foreach (var c in carriers) { c.s = Mathf.Repeat(c.s + moved, length); c.p = RealForks.Place(c.s, levels); }
            }
            else if (f.spot == 11)
            {
                var c = carriers[f.a];
                int l = Mathf.Clamp(f.b, 0, levels - 1);
                if (f.item != null) (c.item, c.target) = (f.item, l); else c.promised = l;
            }
            else
            {
                Carrier At(float i) => i < 0 ? null : carriers[(int)i];
                var b = combs[f.a];
                (b.item, b.target, b.z, b.ext, b.next, b.from, b.clear) = (f.item, Mathf.Clamp(f.b, 0, levels - 1), f.x, f.y, At(f.at.x), At(f.at.y), f.at.z);
            }
            Show(0);
        }

        /// <summary>Dá cada garfo vazio ao nível que está há mais tempo à espera, para os de baixo não os gastarem todos.</summary>
        void Promise()
        {
            int free = 0;
            foreach (var c in carriers) if (c.item == null && c.promised < 0) free++;
            foreach (var c in carriers)
            {
                if (c.item != null || c.promised >= 0) continue;
                int best = -1;
                for (int l = 0; l < levels; l++)
                {
                    float d = Ahead(c, ins[l]);
                    if (d < 1.15f || d > length * 0.5f || (best >= 0 && served[l] >= served[best])) continue;
                    // O último garfo livre só leva o que se pode entregar já. Se andassem todos à roda com peças sem lugar, mais nenhuma saía.
                    if (free <= 1 && Goal[l] >= 0 && !ExitFree(Goal[l])) continue;
                    int want = Waiting[l] + (ins[l].item != null || ins[l].coming != null ? 1 : 0);
                    foreach (var o in carriers) if (o.promised == l) want--;
                    if (want > 0) best = l;
                }
                if (best < 0) continue;
                c.promised = best;
                free--;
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
                var p = RealForks.Place(c.s + look, levels);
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
                var p = RealForks.Place(c.s + step + margin, levels);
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
            moved = Mathf.Repeat(moved + step, length * 100);
            foreach (var c in carriers)
            {
                float s = c.s;
                foreach (var b in combs)
                {
                    if (Mathf.Repeat(b.s - s, length) > step) continue;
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
                c.s = Mathf.Repeat(s + step, length);
                c.p = RealForks.Place(c.s, levels);
            }
        }

        void Place(Comb b)
        {
            if (b.item != null) Put(b.item, new Vector3(0, b.y + b.item.HalfHeight, b.z), Quaternion.identity);
        }

        protected override void Pose(bool near)
        {
            float turned = moved / Round * Mathf.Rad2Deg;
            foreach (var (t, turn) in wheels) t.localRotation = Quaternion.AngleAxis(Mathf.Repeat(turn + turned, 360), Vector3.right);
            foreach (var c in carriers) c.t.localPosition = new Vector3(0, c.p.y, c.p.x);
            foreach (var b in combs)
            {
                b.slide.localPosition = new Vector3((1 - Mathf.SmoothStep(0, 1, b.ext)) * RealForks.Out, b.y, b.side);
                if (!near) continue;
                var q = Quaternion.AngleAxis(b.roll / R * Mathf.Rad2Deg, Vector3.right);
                foreach (var r in b.rollers) r.localRotation = q;
            }
            if (near) chain.Set(moved, Mathf.Repeat(moved, pitch * 2), s => { var p = RealForks.Place(s, levels); return new Vector3(0, p.y, p.x); });
        }

        void Show(float dt)
        {
            foreach (var c in carriers)
            {
                if (c.item != null) Put(c.item, new Vector3(0, c.p.y + c.item.HalfHeight, c.p.x), Quaternion.identity);
            }
            foreach (var b in combs)
            {
                b.roll = Mathf.Repeat(b.roll, R * Mathf.PI * 2);
                Place(b);
                if (b.output) continue;
                bool open = b.coming != null || (b.item != null && b.z - Half(b.item) < -0.96f);
                // Abre com o pente a meio caminho, para já estar em baixo quando a peça arranca.
                Open(b.level, open || b.want && b.item == null && b.ext > 0.5f, open, dt);
            }
            Stir();
        }

        /// <summary>Pente: seis rolos presos só de um lado, numa travessa que corre para fora do poço.</summary>
        Comb MakeComb(int l, bool output)
        {
            float y = l * LevelHeight + T, up = y - RealForks.Low - Round, down = length / 2 + (RealForks.High(levels) - Round - y);
            var b = new Comb { output = output, level = l, y = y, side = output ? W : -W, s = output ? down : up };
            // Ao longe os rolos vão com o pente, parados.
            b.slide = Model(output ? "Garfos, pente de saída" : "Garfos, pente de entrada", k => { RealForks.Comb(k.On, output); if (Mold.Rough) foreach (float z in RealForks.Rollers) RealForks.Roller(Moved(k.On, new Vector3(0, -R, z))); });
            foreach (float z in RealForks.Rollers)
            {
                var t = Model("Garfos, rolo do pente", k => RealForks.Roller(k.On), b.slide, false);
                t.localPosition = new Vector3(0, -R, z);
                b.rollers.Add(t);
            }
            combs.Add(b);
            return b;
        }
    }
}
