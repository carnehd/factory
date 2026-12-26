using System;
using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Abrir e montar o braço: cada porca e cada peça sabe onde está e para onde vai. Quem manda diz só em que coisa se está
    /// a carregar (Target); se largar a meio, a porca fica a meio e a peça volta para trás.
    /// </summary>
    public sealed partial class RealService
    {
        public enum Kind { None, Nut, Part, Belt, Ring, Motor }

        /// <summary>Uma coisa em que se carrega. Uma porca é a mesma no braço, no prato ou no perno vazio.</summary>
        public struct Target : IEquatable<Target>
        {
            public Kind kind;
            public int i;
            public Target(Kind kind, int i) { this.kind = kind; this.i = i; }
            public bool Equals(Target o) => kind == o.kind && i == o.i;
        }

        public enum State { On, Flying, Away }

        /// <summary>Uma porca: loose vai de 0 (apertada) a 1 (fora do perno).</summary>
        sealed class Nut
        {
            public Transform t;
            public Vector3 seat, axis, dish;
            public Quaternion on, laid;
            public State state;
            public float loose, fly, turn;
            public bool leaving, tightening;
        }

        /// <summary>Uma peça: pulled vai de 0 (no sítio) a 1 (puxada para fora).</summary>
        sealed class Piece
        {
            public Transform t;
            public Vector3 seat, axis, bench;
            public Quaternion on, laid;
            public State state;
            public float pulled, fly;
            public bool leaving;
        }

        /// <summary>Segundos para a máquina chegar, para uma porca sair, para puxar uma peça, e para voar até à bancada.</summary>
        const float Come = 0.28f, Spin = 0.95f, Pull = 0.55f, Fly = 0.6f, Swap = 1.3f;
        /// <summary>Quanto se puxa uma peça antes de ela ir para a bancada.</summary>
        const float Slide = 0.085f;

        readonly Nut[] nuts = new Nut[Zones * Studs];
        readonly Piece[] pieces = new Piece[Zones];
        /// <summary>
        /// O que se troca com a peça aberta: a correia do punho e o rolamento do ombro. A 0 é a nova, que espera ao lado, e a 1 a que vinha no braço.
        /// swapping vai de 0 a 1 durante a troca, ou é -1.
        /// </summary>
        sealed class Spare
        {
            public readonly Transform[] t = new Transform[2];
            public Vector3 seat, axis, rest;
            public Quaternion on;
            public int now = 1;
            public float swapping = -1;
        }
        readonly Spare belt = new Spare(), ring = new Spare();
        Spare Of(Kind k) => k == Kind.Belt ? belt : k == Kind.Ring ? ring : null;
        /// <summary>O motor novo, à espera no carrinho.</summary>
        Transform spareMotor;
        Vector3 spareAt;
        Quaternion spareLaid;
        /// <summary>Só no jogo: porque é que a peça desta zona não se troca, ou null; o preço da nova; e o que fazer quando se troca.</summary>
        internal Func<int, string> deny, price;
        internal Action<int> changed;
        readonly Transform[] sockets = new Transform[Zones];
        Transform gun, barrel;
        /// <summary>Qual das correias está no braço: 0 = nova, 1 = gasta.</summary>
        public int BeltOn => belt.now;

        /// <summary>Onde a máquina de apertar está encostada, ou -1 se está pousada, e o caminho até lá.</summary>
        int at = -1;
        float near = 1, idle;
        (Vector3 p, Quaternion r) from;
        bool spent;
        /// <summary>Abrir ou montar tudo sozinho: 1, -1, ou 0 se não.</summary>
        int goal;
        Target auto;

        /// <summary>Porcas tiradas e postas, e peças que mudaram de sítio, para os ensaios.</summary>
        public int Undone { get; private set; }
        public int Done { get; private set; }
        public int Moved { get; private set; }

        public State Where(int zone) => pieces[zone].state;
        public State NutAt(int i) => nuts[i].state;
        public float Loose(int i) => nuts[i].loose;
        public float Pulled(int zone) => pieces[zone].pulled;
        public bool Swapping => belt.swapping >= 0 || ring.swapping >= 0;
        public bool Auto => goal != 0;
        /// <summary>A máquina está a rodar uma porca.</summary>
        public bool Turning { get; private set; }
        public Transform Tool => gun;

        /// <summary>Porcas que ainda prendem uma peça.</summary>
        public int Holding(int zone)
        {
            int n = 0;
            for (int i = 0; i < Studs; i++) if (nuts[zone * Studs + i].state == State.On) n++;
            return n;
        }

        public bool Closed
        {
            get
            {
                foreach (var p in pieces) if (p.state != State.On || p.pulled > 0) return false;
                foreach (var n in nuts) if (n.state != State.On || n.loose > 0) return false;
                return true;
            }
        }
        public bool Bare { get { foreach (var p in pieces) if (p.state != State.Away) return false; return true; } }
        bool Busy { get { foreach (var p in pieces) if (p.state == State.Flying || p.state == State.On && p.pulled > 0) return true; return false; } }

        // ---------- Montar as peças ----------

        void Parts()
        {
            var make = new Action<Link>[] { ShoulderCap, MotorBody, WristCap };
            for (int z = 0; z < Zones; z++)
            {
                var k = new Link(Names[z], t);
                make[z](k);
                Triangles += k.Show();
                pieces[z] = new Piece { t = k.t };
                for (int i = 0; i < Studs; i++)
                {
                    var one = new Link("Porca", t);
                    Hexnut(one, z);
                    Triangles += one.Show();
                    nuts[z * Studs + i] = new Nut { t = one.t, turn = i * 23 + z * 9 };
                }
            }

            // Correias: a gasta vem posta, a nova espera na bancada.
            for (int i = 0; i < 2; i++)
            {
                var k = new Link(i == 0 ? "Correia nova" : "Correia gasta", t);
                Belt(k, i == 1);
                Triangles += k.Show();
                belt.t[i] = k.t;
            }
            var grey = new Material(Mats.Sample(Rubber)) { name = "Borracha gasta" };
            grey.SetColor("_BaseColor", new Color(0.3f, 0.29f, 0.275f));
            grey.SetFloat("_Dirt", 0.75f);
            grey.SetFloat("_Relief", 1.4f);
            grey.SetFloat("_Smoothness", 0.12f);
            foreach (var r in belt.t[1].GetComponentsInChildren<MeshRenderer>()) if (r.name == "Rubber") r.sharedMaterial = grey;
            Seats();

            gun = new GameObject("Máquina de apertar").transform;
            gun.SetParent(t, false);
            var body = new Link("Corpo", gun);
            Gun(body);
            Triangles += body.Show();
            barrel = body.t;
            for (int z = 0; z < Zones; z++)
            {
                var k = new Link("Ponteira", gun);
                Socket(k, z);
                Triangles += k.Show();
                sockets[z] = k.t;
            }
            Fit(Shoulder);
            Reset();
        }

        /// <summary>Onde cada coisa assenta no braço e ao lado dele, com o braço como está agora.</summary>
        void Seats()
        {
            Transform root = t;
            (Vector3, Vector3) Local(Transform home, Vector3 p, Vector3 axis) => (root.InverseTransformPoint(home.TransformPoint(p)), root.InverseTransformDirection(home.TransformDirection(axis)));
            var homes = new[] { (turret, RealSaw.Shoulder - X * Cheek, -X), (turret, RealSaw.Shoulder + X * Cheek, X), (fore, Y * RealSaw.Link2 - X * ForkFace, -X) };
            // Na bancada: a tampa grande e a do punho pousadas de costas, o motor deitado, com o acoplamento virado para quem vê.
            const float lean = 4.6f;
            var rest = new[]
            {
                (benchAt + new Vector3(-0.13f, MatTop + 0.0096f, 0.135f), Quaternion.LookRotation(Y, X)),
                (benchAt + new Vector3(-0.03f, MatTop + 0.0668f, -0.08f), Quaternion.Euler(0, 62, 0) * Quaternion.Euler(lean, 0, 0)),
                (benchAt + new Vector3(0.1f, MatTop + 0.0004f, 0.2f), Quaternion.LookRotation(Y, X))
            };
            for (int z = 0; z < Zones; z++)
            {
                var (home, spot, axis) = homes[z];
                var p = pieces[z];
                (p.bench, p.laid) = rest[z];
                (p.seat, p.axis) = Local(home, spot, axis);
                p.on = Quaternion.LookRotation(p.axis, root.InverseTransformDirection(home.TransformDirection(Y)));
                for (int i = 0; i < Studs; i++)
                {
                    // No prato: as oito grandes à volta e as quatro do punho ao meio.
                    float a = z == Wrist ? 0.4f + i * Mathf.PI / 2 : (i * 2 + z) * Mathf.PI / 4 + 0.15f, r = z == Wrist ? 0.026f : 0.0615f;
                    Vector2 q = Spot(z, i);
                    var n = nuts[z * Studs + i];
                    (n.axis, n.on) = (p.axis, p.on);
                    n.seat = p.seat + p.on * new Vector3(q.x, q.y, Sizes[z].seat);
                    n.dish = benchAt + DishAt - BenchAt + new Vector3(Mathf.Cos(a) * r, 0.002f, Mathf.Sin(a) * r);
                    n.laid = Quaternion.LookRotation(Y, X) * Quaternion.Euler(0, 0, i * 71 + z * 40);
                }
            }
            (belt.seat, belt.axis) = Local(fore, Y * RealSaw.Link2 - X * BeltAt, -X);
            (belt.on, belt.rest) = (pieces[Wrist].on, benchAt + BeltRest - BenchAt);
            (ring.seat, ring.axis) = Local(turret, RealSaw.Shoulder - X * 0.1f, -X);
            (ring.on, ring.rest) = (pieces[Shoulder].on, benchAt + new Vector3(0.175f, MatTop + 0.0105f, 0.045f));
            (spareAt, spareLaid) = (benchAt + new Vector3(0.17f, MatTop + 0.0668f, -0.25f), rest[Motor].Item2);
        }

        /// <summary>Tudo montado e apertado, sem movimento.</summary>
        public void Reset()
        {
            foreach (var n in nuts) { n.state = State.On; n.loose = 0; n.leaving = n.tightening = false; }
            foreach (var p in pieces) { p.state = State.On; p.pulled = 0; }
            (goal, at, near, spent, idle) = (0, -1, 1, false, 9);
            belt.swapping = ring.swapping = -1;
            var rest = Rest();
            from = rest;
            gun.localPosition = rest.p;
            gun.localRotation = rest.r;
            Fit(Shoulder);
            Place();
        }

        void Fit(int zone)
        {
            for (int z = 0; z < Zones; z++) sockets[z].gameObject.SetActive(z == zone);
            barrel.localPosition = Z * -Long[zone];
        }

        // ---------- O que se pode fazer ----------

        /// <summary>Porque não se pode, ou null se se pode.</summary>
        public string Blocked(Target g)
        {
            if (g.kind == Kind.Nut)
            {
                int z = g.i / Studs;
                if (nuts[g.i].state == State.Away && (pieces[z].state != State.On || pieces[z].pulled > 0)) return z == Motor ? "Põe primeiro o motor no sítio." : "Põe primeiro a tampa no sítio.";
            }
            else if (g.kind == Kind.Part && pieces[g.i].state == State.On)
            {
                int n = Holding(g.i);
                if (n > 0) return n == 1 ? "Ainda tem uma porca." : $"Ainda tem {n} porcas.";
            }
            else if (g.kind == Kind.Part && pieces[g.i].state == State.Away && (g.i == Wrist && belt.swapping >= 0 || g.i == Shoulder && ring.swapping >= 0)) return "A peça nova ainda está a entrar.";
            else if (g.kind == Kind.Belt) return pieces[Wrist].state != State.Away ? "Tira primeiro a tampa do punho." : deny?.Invoke(Wrist);
            else if (g.kind == Kind.Ring) return pieces[Shoulder].state != State.Away ? "Tira primeiro a tampa do ombro." : deny?.Invoke(Shoulder);
            else if (g.kind == Kind.Motor) return pieces[Motor].state != State.Away ? "Tira primeiro o motor gasto." : deny?.Invoke(Motor);
            return null;
        }

        /// <summary>O que acontece se se carregar.</summary>
        public string Hint(Target g)
        {
            if (g.kind == Kind.None) return "";
            string no = Blocked(g);
            if (no != null) return no;
            if (g.kind == Kind.Nut) return nuts[g.i].state == State.Away || nuts[g.i].tightening ? "Segura para apertar" : "Segura para desapertar";
            if (g.kind == Kind.Part) return pieces[g.i].state == State.Away ? "Carrega para pôr no sítio" : "Segura para puxar";
            if (price != null) return g.kind == Kind.Belt ? $"Carrega para pôr a correia nova: {price(Wrist)}" : g.kind == Kind.Ring ? $"Carrega para pôr o rolamento novo: {price(Shoulder)}" : $"Carrega para pôr o motor novo: {price(Motor)}";
            return BeltOn == 1 ? "Carrega para pôr a correia nova" : "Carrega para pôr a correia gasta";
        }

        /// <summary>Abre ou monta tudo, uma coisa de cada vez.</summary>
        public void Run(bool open) { goal = open ? 1 : -1; auto = default; spent = false; }
        public void Stop() { goal = 0; auto = default; }

        Target Next()
        {
            for (int z = 0; z < Zones; z++)
            {
                var p = pieces[z];
                if (goal > 0)
                {
                    for (int i = 0; i < Studs; i++) if (nuts[z * Studs + i].state == State.On) return new Target(Kind.Nut, z * Studs + i);
                    if (Holding(z) == 0 && p.state == State.On && !Any(z)) return new Target(Kind.Part, z);
                }
                else
                {
                    if (p.state == State.Away) return new Target(Kind.Part, z);
                    // Em cruz, como se apertam as porcas a sério.
                    if (p.state == State.On && p.pulled <= 0) foreach (int i in new[] { 0, 2, 1, 3 }) { var n = nuts[z * Studs + i]; if (n.state == State.Away || n.state == State.On && n.loose > 0) return new Target(Kind.Nut, z * Studs + i); }
                }
            }
            return default;
        }

        bool Any(int zone) { for (int i = 0; i < Studs; i++) if (nuts[zone * Studs + i].state == State.Flying) return true; return false; }

        // ---------- A cada instante ----------

        Target asked;
        /// <summary>Um toque só, como o de um botão do painel.</summary>
        public void Press(Target g) => asked = g;

        /// <param name="hold">Aquilo em que se está a carregar, ou nada.</param>
        public void Tick(float dt, Target hold)
        {
            if (hold.kind == Kind.None) hold = asked;
            asked = default;
            if (hold.kind != Kind.None) Stop();
            else if (goal == 0) spent = false;
            if (goal != 0)
            {
                dt *= 1.7f;
                if (spent || auto.kind == Kind.None)
                {
                    spent = false;
                    auto = Next();
                    if (auto.kind == Kind.None && !Busy && (goal > 0 ? Bare : Closed)) goal = 0;
                }
                hold = auto;
            }
            Turning = false;
            bool allowed = hold.kind != Kind.None && !spent && Blocked(hold) == null;
            int want = allowed && hold.kind == Kind.Nut ? hold.i : -1;

            if (want >= 0)
            {
                var n = nuts[want];
                // Uma porca a meio continua para onde ia, a não ser que se esteja a abrir ou a montar tudo.
                if (n.state == State.Away) { n.state = State.Flying; n.leaving = false; n.fly = 0; n.loose = 1; n.tightening = true; }
                else if (n.state == State.On && goal != 0) n.tightening = goal < 0 && n.loose > 0;
                if (at != want) { from = (gun.localPosition, gun.localRotation); (at, near) = (want, 0); Fit(want / Studs); }
                near = Mathf.Min(1, near + dt / Come);
                idle = 0;
                if (n.state == State.On && near >= 1)
                {
                    Turning = true;
                    n.loose = Mathf.Clamp01(n.loose + (n.tightening ? -dt : dt) / Spin);
                    if (n.tightening && n.loose <= 0) { n.tightening = false; Done++; spent = true; }
                    else if (!n.tightening && n.loose >= 1) { n.state = State.Flying; n.leaving = true; n.fly = 0; Undone++; spent = true; }
                }
            }
            else
            {
                idle += dt;
                // Para puxar uma peça, a máquina sai logo da frente.
                if (allowed) idle = 9;
                if (at >= 0 && idle > 1.1f) { from = (gun.localPosition, gun.localRotation); (at, near) = (-1, 0); }
                near = Mathf.Min(1, near + dt / (Come * (at < 0 ? 1.9f : 1)));
            }

            foreach (var n in nuts)
            {
                if (n.state != State.Flying) continue;
                n.fly += dt / Fly;
                if (n.fly >= 1) n.state = n.leaving ? State.Away : State.On;
            }

            for (int z = 0; z < Zones; z++)
            {
                var p = pieces[z];
                bool mine = allowed && hold.kind == Kind.Part && hold.i == z;
                if (p.state == State.On)
                {
                    // Largar a meio devolve a peça ao sítio.
                    bool pull = mine && Holding(z) == 0 && !Any(z);
                    p.pulled = Mathf.Clamp01(p.pulled + (pull ? dt : -dt) / Pull);
                    if (pull && p.pulled >= 1) { p.state = State.Flying; p.leaving = true; p.fly = 0; spent = true; Moved++; }
                }
                else if (p.state == State.Away && mine) { p.state = State.Flying; p.leaving = false; p.fly = 0; spent = true; Moved++; }
                else if (p.state == State.Flying)
                {
                    p.fly += dt / (Fly * 1.4f);
                    if (p.fly >= 1) { p.state = p.leaving ? State.Away : State.On; p.pulled = p.leaving ? 0 : 1; }
                }
            }

            if (allowed && Of(hold.kind) is Spare one && one.swapping < 0) { one.swapping = 0; spent = true; changed?.Invoke(hold.kind == Kind.Belt ? Wrist : Shoulder); }
            foreach (var s in new[] { belt, ring })
            {
                if (s.swapping < 0) continue;
                s.swapping += dt / Swap;
                if (s.swapping >= 1) (s.swapping, s.now) = (-1, 1 - s.now);
            }
            if (allowed && hold.kind == Kind.Motor)
            {
                // O novo entra do sítio onde estava, e o gasto fica no carrinho.
                var p = pieces[Motor];
                (p.t, spareMotor) = (spareMotor, p.t);
                (p.bench, spareAt) = (spareAt, p.bench);
                (p.laid, spareLaid) = (spareLaid, p.laid);
                (p.state, p.leaving, p.fly) = (State.Flying, false, 0);
                spent = true;
                Moved++;
                changed?.Invoke(Motor);
            }
            Place();
        }

        // ---------- Pôr no sítio ----------

        static float Ease(float u) => Mathf.SmoothStep(0, 1, u);

        /// <summary>De um sítio ao outro, com uma curva para fora do braço e para cima.</summary>
        static Vector3 Arc(Vector3 a, Vector3 b, Vector3 axis, float u)
        {
            float far = (b - a).magnitude, k = Mathf.Sin(u * Mathf.PI);
            return Vector3.Lerp(a, b, u) + (axis * Mathf.Min(0.24f, far * 0.3f) + Y * Mathf.Min(0.1f, far * 0.2f)) * k;
        }

        /// <summary>Quanto uma porca anda no perno até sair.</summary>
        static float Travel(int zone) => Washer + Sizes[zone].high + Sizes[zone].stud * 0.9f;

        (Vector3 p, Quaternion r) Rest() => (benchAt + new Vector3(-0.12f, MatTop + 0.034f, -0.21f), Quaternion.LookRotation(new Vector3(-0.35f, 0, 1).normalized, X * 1f + Z * 0.35f));

        void Place()
        {
            for (int i = 0; i < nuts.Length; i++)
            {
                var n = nuts[i];
                int z = i / Studs;
                Vector3 off = n.seat + n.axis * (n.loose * Travel(z));
                // Desaperta para a esquerda, visto de fora.
                Quaternion spun = n.on * Quaternion.Euler(0, 0, n.turn + n.loose * 1080);
                if (n.state == State.On) { n.t.localPosition = off; n.t.localRotation = spun; }
                else if (n.state == State.Away) { n.t.localPosition = n.dish; n.t.localRotation = n.laid; }
                else
                {
                    float u = Ease(n.leaving ? n.fly : 1 - n.fly);
                    n.t.localPosition = Arc(off, n.dish, n.axis, u);
                    n.t.localRotation = Quaternion.Slerp(spun, n.laid, u);
                }
            }
            for (int z = 0; z < Zones; z++)
            {
                var p = pieces[z];
                Vector3 off = p.seat + p.axis * (Ease(p.state == State.On ? p.pulled : 1) * Slide);
                if (p.state == State.On) { p.t.localPosition = off; p.t.localRotation = p.on; }
                else if (p.state == State.Away) { p.t.localPosition = p.bench; p.t.localRotation = p.laid; }
                else
                {
                    float u = Ease(p.leaving ? p.fly : 1 - p.fly);
                    p.t.localPosition = Arc(off, p.bench, p.axis, u);
                    p.t.localRotation = Quaternion.Slerp(p.on, p.laid, u);
                }
            }
            foreach (var s in new[] { belt, ring })
                for (int i = 0; i < 2 && s.t[0]; i++)
                {
                    // A que sai vai à frente; a que entra espera um bocadinho.
                    float out01 = i == s.now ? 0 : 1;
                    if (s.swapping >= 0) out01 = i == s.now ? Mathf.Clamp01(s.swapping / 0.62f) : 1 - Mathf.Clamp01((s.swapping - 0.38f) / 0.62f);
                    float pull = Ease(Mathf.Clamp01(out01 / 0.28f)), go = Ease(Mathf.Clamp01((out01 - 0.28f) / 0.72f));
                    s.t[i].localPosition = Arc(s.seat + s.axis * (pull * 0.05f), s.rest, s.axis, go);
                    s.t[i].localRotation = Quaternion.Slerp(s.on, Quaternion.LookRotation(Y, X), go);
                }
            if (spareMotor) { spareMotor.localPosition = spareAt; spareMotor.localRotation = spareLaid; }

            var end = Rest();
            if (at >= 0)
            {
                var n = nuts[at];
                int z = at / Studs;
                Vector3 tip = n.seat + n.axis * ((n.state == State.On ? n.loose : 1) * Travel(z) + Washer + Sizes[z].high * 0.42f);
                end = (tip, Quaternion.LookRotation(-n.axis, Y));
            }
            float e = Ease(near);
            Vector3 lift = at >= 0 ? nuts[at].axis : -X;
            float wide = (end.p - from.p).magnitude;
            gun.localPosition = Vector3.Lerp(from.p, end.p, e) + (lift * Mathf.Min(0.2f, wide * 0.35f) + Y * Mathf.Min(0.08f, wide * 0.15f)) * Mathf.Sin(e * Mathf.PI);
            gun.localRotation = Quaternion.Slerp(from.r, end.r, e);
            if (at >= 0) sockets[at / Studs].localRotation = Quaternion.Euler(0, 0, -(nuts[at].turn + nuts[at].loose * 1080));
        }

        // ---------- Escolher com o rato ----------

        static bool Hits(Ray r, Vector3 c, float size, out float far)
        {
            far = Vector3.Dot(c - r.origin, r.direction);
            return far > 0 && (r.origin + r.direction * far - c).sqrMagnitude < size * size;
        }

        /// <summary>Meio de uma porca, ou do perno dela se está vazio, e para onde está virada, no mundo.</summary>
        public (Vector3 at, Vector3 axis) Stud(int i)
        {
            var n = nuts[i];
            int z = i / Studs;
            return (t.TransformPoint(n.seat + n.axis * (Washer + Sizes[z].high * 0.5f)), t.TransformDirection(n.axis));
        }

        /// <summary>Uma porca, ou o perno dela, vê-se deste sítio: só o motor é que as pode tapar.</summary>
        public bool Seen(int i, Vector3 eye)
        {
            Vector3 c = t.InverseTransformPoint(Stud(i).at), from = t.InverseTransformPoint(eye);
            return Vector3.Dot(c - from, nuts[i].axis) < 0 && (i / Studs != Motor || !Behind(new Ray(from, (c - from).normalized), c));
        }

        public Vector3 Centre(int zone) => t.TransformPoint(pieces[zone].seat + pieces[zone].axis * 0.02f);
        public Transform Nuts(int i) => nuts[i].t;
        public Transform Pieces(int zone) => pieces[zone].t;
        public Transform Belts(int i) => belt.t[i];

        /// <summary>O corpo do motor está à frente deste sítio.</summary>
        bool Behind(Ray ray, Vector3 c)
        {
            var p = pieces[Motor];
            if (p.state != State.On) return false;
            float far = Vector3.Dot(c - ray.origin, ray.direction);
            for (float d = 0.01f; d < 0.3f; d += 0.006f)
            {
                Vector3 q = ray.origin + ray.direction * (far - d) - p.t.localPosition;
                float z = Vector3.Dot(q, p.axis);
                if (z > 0.012f && z < 0.123f && (q - p.axis * z).sqrMagnitude < 0.053f * 0.053f) return true;
            }
            return false;
        }

        /// <summary>O que está debaixo do rato. O raio é no mundo.</summary>
        public Target Pick(Ray world)
        {
            var ray = new Ray(t.InverseTransformPoint(world.origin), t.InverseTransformDirection(world.direction));
            Target best = default;
            float least = 99;
            void Try(Target g, Vector3 c, float size, float more = 0) { if (Hits(ray, c, size, out float far) && far + more < least) { least = far + more; best = g; } }
            for (int i = 0; i < nuts.Length; i++)
            {
                var n = nuts[i];
                int z = i / Studs;
                float size = Sizes[z].across * (z == Wrist ? 0.85f : 0.75f);
                if (n.state == State.Away) Try(new Target(Kind.Nut, i), n.dish + Y * 0.006f, size);
                // No braço só conta se está virada para quem vê. Uma porca ganha à peça que segura.
                if (n.state != State.Flying && Vector3.Dot(ray.direction, n.axis) < -0.15f && (n.state == State.On || pieces[z].state == State.On))
                {
                    Vector3 mid = n.seat + n.axis * (n.loose * Travel(z) + Sizes[z].high * 0.5f);
                    if (z != Motor || !Behind(ray, mid)) Try(new Target(Kind.Nut, i), mid, size, -0.15f);
                }
            }
            for (int z = 0; z < Zones; z++)
            {
                var p = pieces[z];
                float size = z == Wrist ? 0.045f : z == Motor ? 0.067f : 0.08f;
                Vector3 mid = Z * (z == Motor ? 0.06f : 0.012f);
                if (p.state == State.Away)
                {
                    Try(new Target(Kind.Part, z), p.bench + p.laid * mid, size);
                    // O buraco no braço também serve para a pôr de volta. No punho, o meio é da correia.
                    if (Vector3.Dot(ray.direction, p.axis) < -0.15f) Try(new Target(Kind.Part, z), p.seat, size, 0.01f);
                }
                else if (p.state == State.On && (z == Motor || Vector3.Dot(ray.direction, p.axis) < -0.15f)) Try(new Target(Kind.Part, z), p.seat + p.on * mid, size);
            }
            foreach (var (s, kind, zone, laid, set) in new[] { (belt, Kind.Belt, Wrist, 0.036f, 0.03f), (ring, Kind.Ring, Shoulder, 0.055f, 0.05f) })
                for (int i = 0; i < 2 && s.swapping < 0 && s.t[0]; i++)
                    if (i != s.now) Try(new Target(kind, i), s.t[i].localPosition, laid);
                    else if (pieces[zone].state == State.Away && Vector3.Dot(ray.direction, s.axis) < -0.15f) Try(new Target(kind, i), s.seat, set, -0.03f);
            if (spareMotor) Try(new Target(Kind.Motor, 0), spareAt + spareLaid * (Z * 0.06f), 0.067f);
            return best;
        }

        /// <summary>Onde desenhar o anel que marca uma coisa: no espaço do braço, com o raio.</summary>
        public (Vector3 at, Quaternion turn, float r) Mark(Target g)
        {
            if (g.kind == Kind.Nut)
            {
                var n = nuts[g.i];
                int z = g.i / Studs;
                float r = Sizes[z].across * 0.78f;
                return n.state == State.Away ? (n.dish + Y * (Washer + Sizes[z].high), Quaternion.LookRotation(Y, X), r) : (n.t.localPosition + n.axis * 0.001f, n.on, r);
            }
            if (Of(g.kind) is Spare s) return (s.t[g.i].localPosition + s.t[g.i].localRotation * Z * (s == ring ? 0.011f : g.i == s.now ? 0.013f : BeltHalf), s.t[g.i].localRotation, s == ring ? 0.056f : 0.0385f);
            if (g.kind == Kind.Motor) return (spareAt + spareLaid * (Z * 0.006f), spareLaid, 0.0985f);
            var p = pieces[g.i];
            float wide = g.i == Wrist ? 0.0475f : g.i == Motor ? 0.0985f : 0.0865f;
            return p.state == State.Away && g.i == Motor ? (p.bench + p.laid * (Z * 0.006f), p.laid, wide) : (p.t.localPosition + p.t.localRotation * (Z * 0.001f), p.t.localRotation, wide);
        }
    }
}
