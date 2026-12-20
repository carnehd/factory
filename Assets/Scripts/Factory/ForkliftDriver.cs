using System.Collections.Generic;
using UnityEngine;
using Key = Factory.ForkliftConsole.Key;

namespace Factory
{
    /// <summary>
    /// Quem mexe uma empilhadora: sozinha, a levar a sua carga de um sítio para outro, ou com os comandos de quem a conduz.
    /// As rodas de trás é que viram, as cargas têm de ser mesmo apanhadas pelos garfos, e não atravessa nada.
    /// </summary>
    public sealed class ForkliftDriver
    {
        /// <summary>Sítio de uma carga e o lado para onde a empilhadora está virada ao pousá-la. side: de lado num corredor.</summary>
        public struct Spot { public Vector3 at; public float yaw; public int side; }

        /// <summary>Comandos do condutor, de -1 a 1.</summary>
        public struct Controls { public float go, turn, lift, extra; public bool brake; }

        /// <summary>Do cimo dos garfos à base da palete que eles levantam.</summary>
        const float Under = 0.096f;
        /// <summary>Distância a que se para antes de meter os garfos.</summary>
        const float Gap = 1.35f;
        static readonly float[] Gears = { 0.35f, 0.65f, 1 };

        public readonly RealForklift model;
        public readonly ForkliftYard yard;
        readonly RealForklift.Spec spec;
        readonly ForkliftYard.Load mine;
        readonly Spot[] spots;
        readonly Vector3 home;

        public Vector3 at;
        public float yaw;
        public float Speed { get; private set; }
        public float Wheel { get; private set; }
        public float Lift { get; private set; }
        public float Extra { get; private set; }
        public ForkliftYard.Load Carried { get; private set; }
        public bool Auto { get; private set; } = true;
        public bool Stopped { get; private set; }
        public bool Lights { get; private set; }
        public int Gear { get; private set; } = 1;
        /// <summary>Viagens feitas sozinha, pancadas, e o que está a fazer.</summary>
        public int Trips { get; private set; }
        public int Bumps { get; private set; }
        public string Doing { get; private set; } = "";
        public bool Waiting { get; private set; }
        /// <summary>O que ocupa agora.</summary>
        public readonly List<ForkliftYard.Slab> Now = new List<ForkliftYard.Slab>();

        public Controls hands;
        /// <summary>Vai alguém a conduzir, com a vista de dentro ou de fora, e está a apitar.</summary>
        public bool seated, outside, horn;

        readonly List<RealForklift.Block> blocks = new List<RealForklift.Block>();
        readonly List<(ForkliftYard.Slab s, bool fork)> mineNow = new List<(ForkliftYard.Slab, bool)>();
        /// <summary>O que está perto, para não comparar com o pavilhão inteiro a cada instante.</summary>
        readonly List<ForkliftYard.Slab> close = new List<ForkliftYard.Slab>();
        Vector3 closeAt = Vector3.one * 999;
        int closeOf;
        float told;
        IEnumerator<int> brain;
        Vector3 hook;
        float hookYaw, dt, leverLift, leverExtra, stuck, turned;
        bool blocked;

        public ForkliftDriver(ForkliftYard yard, RealForklift model, ForkliftYard.Load mine, Spot a, Spot b, Vector3 home, float yaw)
        {
            (this.yard, this.model, this.mine, spots, this.home, at, this.yaw) = (yard, model, mine, new[] { a, b }, home, home, yaw);
            spec = model.spec;
            (Lift, Extra) = (spec.low, spec.rest);
            brain = Work().GetEnumerator();
        }

        /// <summary>No jogo: só conduz à mão. Sozinha, quem a leva é a fábrica.</summary>
        public ForkliftDriver(ForkliftYard yard, RealForklift model)
        {
            (this.yard, this.model) = (yard, model);
            spec = model.spec;
            guest = true;
        }

        readonly bool guest;
        /// <summary>No jogo: passou a automático, ou a manual.</summary>
        public System.Action<bool> Switched;

        /// <summary>O jogador pega no volante, com a empilhadora como está.</summary>
        public void Begin(Vector3 at, float yaw, float lift, float extra, ForkliftYard.Load load)
        {
            (this.at, this.yaw, Lift, Extra, Speed, Wheel, Carried) = (at, yaw, Mathf.Clamp(lift, spec.low, spec.high), extra, 0, 0, null);
            if (load != null) Grab(load);
            Place();
        }

        /// <summary>Vai sozinha com o jogador dentro: mostra no ecrã o que ela faz.</summary>
        public void Ride(Vector3 at, float yaw, float lift, float extra, float speed, string doing, string load, float time)
        {
            (this.at, this.yaw, Lift, Extra, Speed, Doing) = (at, yaw, lift, extra, speed, Stopped ? "Parada no botão de emergência" : doing);
            if ((told -= time) > 0) return;
            told = 0.15f;
            model.Console.Show(true, Stopped, Gear, Lights, horn, outside, Lift, spec.high, Mathf.Abs(Speed), load != null ? "Carga: " + load : "Garfos vazios", Doing);
        }

        // ---------- Botões ----------

        public void Press(Key key)
        {
            switch (key)
            {
                case Key.Modo: SetAuto(!Auto); break;
                case Key.Auto: SetAuto(true); break;
                case Key.Manual: SetAuto(false); break;
                case Key.Velocidade: Gear = (Gear + 1) % 3; break;
                case Key.Lenta: Gear = 0; break;
                case Key.Média: Gear = 1; break;
                case Key.Rápida: Gear = 2; break;
                case Key.Luzes: model.Lights(Lights = !Lights); break;
                case Key.Fora: outside = !outside; break;
                case Key.Emergência: Stopped = !Stopped; Speed = 0; break;
            }
        }

        public void SetAuto(bool on)
        {
            if (Auto == on) return;
            Auto = on;
            hands = default;
            stuck = 0;
            if (guest)
            {
                Speed = 0;
                if (on && Carried != null) (Carried.by, Carried) = (null, null);
                Switched?.Invoke(on);
                return;
            }
            brain = on ? Work().GetEnumerator() : null;
            Waiting = false;
            if (!on) Doing = "";
        }

        // ---------- Onde está e em que bate ----------

        static Vector3 Turn(float yaw, Vector3 v) => Quaternion.Euler(0, yaw, 0) * v;

        void Shape(Vector3 p, float turn, float lift, float extra, List<(ForkliftYard.Slab, bool)> into)
        {
            into.Clear();
            model.Blocks(lift, extra, blocks);
            foreach (var b in blocks)
            {
                Vector3 c = (b.min + b.max) / 2, h = (b.max - b.min) / 2;
                Vector3 local = Turn(b.yaw, new Vector3(c.x, 0, c.z)) + new Vector3(b.pivot.x, 0, b.pivot.y), w = p + Turn(turn, local);
                into.Add((new ForkliftYard.Slab(new Vector2(w.x, w.z), new Vector2(h.x, h.z), turn + b.yaw, b.min.y, b.max.y), b.fork));
            }
            if (Carried == null) return;
            var (q, y) = Held(p, turn, lift, extra);
            into.Add((new ForkliftYard.Slab(new Vector2(q.x, q.z), Carried.half - Vector2.one * 0.02f, y, q.y + 0.012f, q.y + Carried.high), false));
        }

        /// <summary>Sítio da carga que vai nos garfos.</summary>
        (Vector3 at, float yaw) Held(Vector3 p, float turn, float lift, float extra)
        {
            var (o, a) = model.Hold(lift, extra);
            return (p + Turn(turn, o + Turn(a, hook)), turn + a + hookYaw);
        }

        /// <summary>A carga à frente dos garfos, vista deles, se lá couberem. O ângulo é o que falta para ficarem direitos.</summary>
        (Vector3 off, float skew) Facing(ForkliftYard.Load l, Vector3 p, float turn, float lift, float extra)
        {
            var (o, a) = model.Hold(lift, extra);
            Vector3 to = p + Turn(turn, o);
            float way = turn + a, skew = l.drum ? 0 : Mathf.Repeat(l.yaw - way + 90, 180) - 90;
            return (Quaternion.Euler(0, -way, 0) * (l.at - to), skew);
        }

        bool Pocket(ForkliftYard.Load l, Vector3 p, float turn, float lift, float extra)
        {
            if (l.drum || lift > l.at.y + Under + 0.006f || lift - 0.05f < l.at.y - 0.02f) return false;
            var (off, skew) = Facing(l, p, turn, lift, extra);
            return Mathf.Abs(off.x) < 0.17f && Mathf.Abs(skew) < 9;
        }

        bool Hits(Vector3 p, float turn, float lift, float extra)
        {
            if ((p - closeAt).sqrMagnitude > 1 || closeOf != yard.walls.Count + yard.version * 100000)
            {
                (closeAt, closeOf) = (p, yard.walls.Count + yard.version * 100000);
                close.Clear();
                foreach (var w in yard.walls) if ((w.c - new Vector2(p.x, p.z)).magnitude < 4.6f + w.h.magnitude) close.Add(w);
            }
            Shape(p, turn, lift, extra, mineNow);
            foreach (var (s, fork) in mineNow)
            {
                if (yard.person != null && s.Hits(yard.Body)) return true;
                float ex = Mathf.Abs(s.u.x) * s.h.x + Mathf.Abs(s.u.y) * s.h.y, ez = Mathf.Abs(s.u.y) * s.h.x + Mathf.Abs(s.u.x) * s.h.y;
                if (s.c.x - ex < yard.room.xMin + 0.3f || s.c.x + ex > yard.room.xMax - 0.3f || s.c.y - ez < yard.room.yMin + 0.3f || s.c.y + ez > yard.room.yMax - 0.3f) return true;
                foreach (var w in close) if (s.Hits(w)) return true;
                foreach (var m in yard.moving) if (s.Hits(m)) return true;
                foreach (var l in yard.loads)
                {
                    if (l == Carried || (l.at - p).sqrMagnitude > 16) continue;
                    // Um bidão é redondo: conta como uma caixa virada para quem lhe bate.
                    if (!s.Hits(l.Slab(0.01f, l.drum ? turn : (float?)null))) continue;
                    if (fork && Pocket(l, p, turn, lift, extra)) continue;
                    return true;
                }
                foreach (var d in yard.trucks)
                {
                    if (d == this || (d.at - p).sqrMagnitude > 49) continue;
                    foreach (var o in d.Now) if (s.Hits(o)) return true;
                }
            }
            return false;
        }

        /// <summary>Vai para lá se não bater. Se já estava encostada a alguma coisa deixa-a sair.</summary>
        bool Try(Vector3 p, float turn, float lift, float extra)
        {
            if (Hits(p, turn, lift, extra) && !Hits(at, yaw, Lift, Extra)) return false;
            (at, yaw, Lift, Extra) = (p, turn, lift, extra);
            return true;
        }

        /// <summary>Põe tudo no sítio: modelo, carga e o que ocupa.</summary>
        public void Place()
        {
            model.t.SetLocalPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            model.Set(Lift, Extra);
            if (Carried != null)
            {
                (Carried.at, Carried.yaw) = Held(at, yaw, Lift, Extra);
                Carried.Put();
            }
            Shape(at, yaw, Lift, Extra, mineNow);
            Now.Clear();
            foreach (var (s, _) in mineNow) Now.Add(s);
        }

        // ---------- Garfos e braços ----------

        void Grab(ForkliftYard.Load l)
        {
            var (off, skew) = Facing(l, at, yaw, Lift, Extra);
            var (_, a) = model.Hold(Lift, Extra);
            Carried = l;
            l.by = this;
            hook = new Vector3(off.x, l.drum ? l.at.y - Lift : -Under, off.z);
            hookYaw = l.yaw - yaw - a;
        }

        void Release()
        {
            Carried.at.y = yard.Support(Carried.at);
            Carried.Put();
            Carried.by = null;
            var l = Carried;
            Carried = null;
            yard.Dropped?.Invoke(l);
        }

        /// <summary>Sobe ou desce. Devolve se conseguiu mexer.</summary>
        bool Raise(float by)
        {
            float to = Mathf.Clamp(Lift + by, spec.low, spec.high);
            if (Mathf.Abs(to - Lift) < 1e-5f) return false;
            if (Carried != null && by < 0)
            {
                // Já pousou? A palete fica; um bidão só se larga abrindo os braços.
                float bottom = Carried.at.y, floor = yard.Support(Carried.at);
                if (bottom + by <= floor)
                {
                    // Aqui não pode ficar: fica nos garfos, mesmo a tocar.
                    if (yard.Refuse?.Invoke(Carried) != null) return false;
                    if (Carried.drum) { to = Mathf.Max(to, Lift - (bottom - floor)); if (Lift - to < 1e-5f) return false; }
                    else { Lift -= bottom - floor; Release(); }
                }
            }
            else if (Carried == null && by > 0 && model.kind != ForkliftKind.Bidões)
            {
                foreach (var l in yard.loads)
                {
                    if (l.by != null || l.drum || Lift > l.at.y + Under + 0.006f || to < l.at.y + Under) continue;
                    var (off, _) = Facing(l, at, yaw, Lift, Extra);
                    if (!Pocket(l, at, yaw, Lift, Extra) || Mathf.Abs(off.z) > 0.34f) continue;
                    Lift = l.at.y + Under;
                    Grab(l);
                    yard.Taken?.Invoke(l);
                    break;
                }
            }
            return Try(at, yaw, to, Extra);
        }

        /// <summary>O outro movimento: avançar, rodar, desviar ou apertar.</summary>
        bool Move(float by)
        {
            if (spec.extra == null) return false;
            float to = Mathf.Clamp(Extra + by, spec.least, spec.most);
            if (Mathf.Abs(to - Extra) < 1e-5f) return false;
            if (model.kind == ForkliftKind.Bidões)
            {
                if (Carried != null && by < 0)
                {
                    // Não larga um bidão no ar.
                    if (Carried.at.y - yard.Support(Carried.at) > 0.03f) return false;
                    Release();
                }
                else if (Carried == null && to > 0.97f)
                    foreach (var l in yard.loads)
                    {
                        if (!l.drum || l.by != null) continue;
                        var (off, _) = Facing(l, at, yaw, Lift, Extra);
                        if (new Vector2(off.x, off.z).magnitude > 0.13f || Mathf.Abs(off.y) > 0.22f) continue;
                        Extra = 1;
                        Grab(l);
                        return true;
                    }
                if (Carried != null) return false;
            }
            return Try(at, yaw, Lift, to);
        }

        // ---------- A cada instante ----------

        public void Tick(float time, bool running)
        {
            if (guest && Auto) return;
            dt = time;
            Vector3 was = at;
            float wasYaw = yaw, go = 0;
            (leverLift, leverExtra) = (0, 0);
            if (Stopped) { Speed = 0; Waiting = true; Doing = "Parada no botão de emergência"; }
            else if (Auto) { if (running) { Waiting = false; brain.MoveNext(); } else Speed = 0; }
            else Manual();
            go = Vector3.Dot(at - was, Turn(yaw, Vector3.forward));
            if (Mathf.Abs(go) < 1e-5f) go = -Mathf.DeltaAngle(wasYaw, yaw) * Mathf.Deg2Rad * 0.4f;
            turned = go;
            Place();
            model.Steer(Wheel, go, leverLift, leverExtra);
            model.Status(Auto, Waiting);
            told -= time;
            if (!seated && told > 0) return;
            told = 0.4f;
            model.Console.Show(Auto, Stopped, Gear, Lights, horn, outside, Lift, spec.high, Mathf.Abs(Speed), Carried != null ? "Carga: " + Carried.name : model.kind == ForkliftKind.Bidões ? "Sem bidão" : "Garfos vazios", Auto || Stopped ? Doing : Hint());
        }

        /// <summary>O que o ecrã diz a quem conduz.</summary>
        string Hint()
        {
            if (stuck > 0) return "Encostada: recua";
            if (Carried != null)
            {
                float over = Carried.at.y - yard.Support(Carried.at);
                if (over < 0.08f && yard.Refuse?.Invoke(Carried) is string no) return no;
                return over > 0.03f ? $"{over:0.00} m acima do que tem por baixo".Replace('.', ',') : model.kind == ForkliftKind.Bidões ? "Pousado. Abre os braços para o largar" : "Pousada. Desce os garfos e recua";
            }
            var l = Ahead(out var off);
            if (l == null) return "";
            if (model.kind == ForkliftKind.Bidões) return Mathf.Abs(off.y) > 0.22f ? off.y < 0 ? "Desce os braços" : "Sobe os braços" : Mathf.Abs(off.z) < 0.1f ? "Aperta os braços" : $"Bidão a {Mathf.Max(0, off.z):0.0} m".Replace('.', ',');
            if (!Pocket(l, at, yaw, Lift, Extra)) return Lift > l.at.y + Under ? "Garfos altos demais para a palete" : "Garfos baixos demais para a palete";
            return Mathf.Abs(off.z) < 0.3f ? "Sobe os garfos" : $"Palete a {Mathf.Max(0, off.z):0.0} m".Replace('.', ',');
        }

        /// <summary>A carga para onde os garfos apontam, até 2 metros.</summary>
        ForkliftYard.Load Ahead(out Vector3 off)
        {
            ForkliftYard.Load best = null;
            off = default;
            float far = 2.2f;
            foreach (var l in yard.loads)
            {
                if (l.by != null || l.drum != (model.kind == ForkliftKind.Bidões) || (l.at - at).sqrMagnitude > 25) continue;
                var (o, skew) = Facing(l, at, yaw, Lift, Extra);
                if (Mathf.Abs(o.x) > 0.35f || Mathf.Abs(skew) > 16 || o.z < -0.35f || o.z > far || Mathf.Abs(l.at.y + (l.drum ? 0 : Under / 2) - Lift) > 0.6f) continue;
                (best, off, far) = (l, o, o.z);
            }
            return best;
        }

        void Manual()
        {
            float top = spec.speed * Gears[Gear] * (Lift > 1 ? 0.5f : 1), want = hands.brake ? 0 : hands.go * top * (hands.go < 0 ? 0.8f : 1);
            float rate = hands.brake ? 5 : want == 0 || want * Speed < 0 ? 3.2f : 1.7f;
            Speed = Mathf.MoveTowards(Speed, want, rate * dt);
            Wheel = Mathf.MoveTowards(Wheel, hands.turn * 72, (hands.turn == 0 ? 130 : 95) * dt);
            leverLift = hands.lift;
            leverExtra = hands.extra;
            if (hands.lift != 0) Raise(hands.lift * 0.42f * dt * (Gear == 0 ? 0.4f : 1));
            if (hands.extra != 0) Move(hands.extra * (model.kind == ForkliftKind.Corredor ? 0.32f : model.kind == ForkliftKind.Bidões ? 0.9f : 0.6f) * dt);
            stuck = Mathf.Max(0, stuck - dt);
            if (Mathf.Abs(Speed) < 1e-4f) return;
            float a = Wheel * Mathf.Deg2Rad, ahead = Speed * Mathf.Cos(a) * dt, spin = Speed * Mathf.Sin(a) / spec.axle * Mathf.Rad2Deg * dt;
            Vector3 side = default;
            // Ajuda a entrar direito na palete: endireita um pouco enquanto se avança devagar.
            if (ahead > 0 && Carried == null && Mathf.Abs(Speed) < 1.8f && Ahead(out var off) is { } l && off.z > 0)
            {
                float k = ahead / Mathf.Max(0.3f, off.z) * 1.3f;
                side = Turn(yaw, Vector3.right) * (off.x * Mathf.Min(1, k));
                spin += Facing(l, at, yaw, Lift, Extra).skew * Mathf.Min(1, k);
            }
            float turn = yaw + spin;
            Vector3 to = at + Turn(yaw + spin / 2, Vector3.forward) * ahead + side;
            if (Try(to, turn, Lift, Extra)) return;
            if (Mathf.Abs(Speed) > 0.25f) Bumps++;
            Speed = 0;
            stuck = 0.8f;
        }

        // ---------- Sozinha ----------

        IEnumerable<int> Work()
        {
            Speed = 0;
            // Se ficou metida numa palete ou numa estante, sai primeiro a direito.
            if (Inside()) foreach (var _ in Drive(-Gap, 0.6f)) yield return 0;
            blocked = false;
            if (spec.extra != null && !(Carried != null && model.kind == ForkliftKind.Bidões)) foreach (var _ in Other(spec.rest)) yield return 0;
            if (Carried != null) foreach (var _ in Height(spec.carry)) yield return 0;
            while (true)
            {
                if (blocked)
                {
                    // Alguma coisa a impediu: afasta-se um pouco e volta a tentar do princípio.
                    foreach (var _ in Drive(Inside() ? -Gap : -0.4f, 0.5f)) yield return 0;
                    for (float w = 0; w < 0.7f; w += dt) { Waiting = true; yield return 0; }
                    blocked = false;
                }
                if (Carried != null)
                {
                    bool own = Carried == mine;
                    int to = Free(own ? Last == 0 ? 1 : 0 : 1);
                    if (to < 0) { Wait("À espera de um sítio livre"); yield return 0; continue; }
                    Doing = "A levar a carga";
                    foreach (var _ in Drop(spots[to])) yield return 0;
                    if (Carried == null) { Trips++; Last = to; }
                }
                else if (mine.by != null) { Wait("Outra empilhadora tem a minha carga"); yield return 0; }
                else if (mine.at.y > spec.high - 0.15f) { Wait("Não chego à carga"); yield return 0; }
                else
                {
                    Doing = "A ir buscar a carga";
                    for (int i = 0; i < 2; i++) if ((spots[i].at - mine.at).magnitude < 0.1f) Last = i;
                    foreach (var _ in Pick(mine)) yield return 0;
                }
                yield return 0;
            }
        }

        /// <summary>Sítio onde a carga está ou de onde veio.</summary>
        int Last;

        void Wait(string why) { Doing = why; Waiting = true; Speed = 0; }

        int Free(int first)
        {
            foreach (int i in new[] { first, 1 - first })
            {
                bool taken = false;
                foreach (var l in yard.loads) if (l != Carried && l.by == null && (l.at - spots[i].at).magnitude < 0.9f) taken = true;
                if (!taken) return i;
            }
            return -1;
        }

        bool Inside()
        {
            foreach (var l in yard.loads) if (l != Carried && (l.at - at).sqrMagnitude < 9) { var (o, _) = Facing(l, at, yaw, Lift, Extra); if (Mathf.Abs(o.x) < 0.8f && o.z < 1.1f && o.z > -0.9f) return true; }
            foreach (var (s, _) in mineNow) foreach (var d in yard.decks) if (new ForkliftYard.Slab(s.c, s.h, Mathf.Atan2(-s.u.y, s.u.x) * Mathf.Rad2Deg, 0, 9).Hits(new ForkliftYard.Slab(d.c, d.h, Mathf.Atan2(-d.u.y, d.u.x) * Mathf.Rad2Deg, 0, 9))) return true;
            return false;
        }

        /// <summary>
        /// Distância do eixo da empilhadora ao meio da carga quando ela para à frente: chega para meter os garfos a direito, e
        /// para rodar sem bater na carga nem na estante.
        /// </summary>
        float Stand(ForkliftYard.Load l, float hold)
        {
            float front = Mathf.Max(model.Hold(Lift, spec.rest).at.z + l.half.y, -spec.rear), wide = Mathf.Max(l.half.x, spec.half);
            return Mathf.Max(hold + Gap, 0.72f + Mathf.Sqrt(front * front + wide * wide));
        }

        /// <summary>Uma carga que sai da palete não chega ao encosto dos garfos: fica um pouco mais à frente.</summary>
        float Out(ForkliftYard.Load l) => l.drum ? 0 : Mathf.Max(0, spec.face + l.half.y + 0.025f - spec.load);

        /// <summary>Quanto a retrátil avança o mastro ao pegar e ao pousar.</summary>
        float Reach => model.kind == ForkliftKind.Retrátil ? 1 : spec.rest;

        IEnumerable<int> Pick(ForkliftYard.Load l)
        {
            foreach (var s in spots)
                if (s.side != 0 && (s.at - l.at).magnitude < 0.1f)
                {
                    foreach (var _ in Beside(s, true)) yield return 0;
                    yield break;
                }
            // De que lado se chega lá.
            float hold = model.Hold(Lift, Reach).at.z + Out(l), far = Stand(l, hold), best = float.MaxValue, way = 0;
            Vector3 stand = default;
            for (int i = 0; i < (l.drum ? 4 : 2); i++)
            {
                float a = (l.drum ? 0 : l.yaw) + i * (l.drum ? 90 : 180);
                Vector3 p = l.at - Turn(a, Vector3.forward) * far;
                p.y = 0;
                if (Hits(p, a, spec.carry, spec.rest)) continue;
                float cost = (p - at).magnitude + (yard.Path(at, p, this, false) == null ? 100 : 0);
                if (cost < best) (best, way, stand) = (cost, a, p);
            }
            if (best > 99) { for (float w = 0; w < 1; w += dt) { Wait("Não há caminho até à carga"); yield return 0; } yield break; }
            foreach (var _ in Go(stand)) yield return 0;
            if (blocked) yield break;
            foreach (var _ in Face(way)) yield return 0;
            if (blocked) yield break;
            foreach (var _ in Other(Reach)) yield return 0;
            foreach (var _ in Height(Mathf.Max(spec.low, l.at.y + (l.drum ? 0 : 0.072f)))) yield return 0;
            if (l.by != null) yield break;
            Doing = l.drum ? "A agarrar o bidão" : "A meter os garfos";
            foreach (var _ in Drive(far - hold, 0.6f)) yield return 0;
            if (blocked) yield break;
            if (l.drum) foreach (var _ in Other(1)) yield return 0;
            foreach (var _ in Height(Mathf.Max(Lift + 0.14f, model.kind == ForkliftKind.Retrátil ? spec.carry : 0))) yield return 0;
            if (model.kind == ForkliftKind.Retrátil && l.at.y < 0.6f) foreach (var _ in Other(0)) yield return 0;
            foreach (var _ in Drive(hold - far, 0.7f)) yield return 0;
            if (!l.drum) foreach (var _ in Other(spec.rest)) yield return 0;
            foreach (var _ in Height(spec.carry)) yield return 0;
        }

        IEnumerable<int> Drop(Spot s)
        {
            if (s.side != 0)
            {
                foreach (var _ in Beside(s, false)) yield return 0;
                yield break;
            }
            var l = Carried;
            float hold = model.Hold(Lift, Reach).at.z + (l.drum ? 0 : hook.z), far = Stand(l, hold);
            Vector3 stand = s.at - Turn(s.yaw, Vector3.forward) * far;
            stand.y = 0;
            foreach (var _ in Go(stand)) yield return 0;
            if (blocked) yield break;
            foreach (var _ in Face(s.yaw)) yield return 0;
            if (blocked) yield break;
            if (!l.drum) foreach (var _ in Other(Reach)) yield return 0;
            foreach (var _ in Height(Mathf.Min(spec.high, s.at.y + (l.drum ? 0.12f : Under + 0.1f)))) yield return 0;
            Doing = "A pousar a carga";
            foreach (var _ in Drive(far - hold, 0.5f)) yield return 0;
            if (blocked) yield break;
            foreach (var _ in Down()) yield return 0;
            foreach (var _ in Drive(hold - far, 0.8f)) yield return 0;
            foreach (var _ in Other(spec.rest)) yield return 0;
            foreach (var _ in Height(spec.low)) yield return 0;
        }

        /// <summary>Desce até a carga pousar, e solta-a.</summary>
        IEnumerable<int> Down()
        {
            var l = Carried;
            for (float w = 0; Carried != null && w < 12; w += dt)
            {
                leverLift = -1;
                bool moved = Raise(-0.2f * dt);
                if (l.drum && !moved) break;
                yield return 0;
            }
            if (l.drum) foreach (var _ in Other(0)) yield return 0;
            else foreach (var _ in Height(Mathf.Max(spec.low, l.at.y + 0.072f))) yield return 0;
        }

        /// <summary>Pega ou pousa de lado, num corredor estreito: entra já com os garfos virados para a estante.</summary>
        IEnumerable<int> Beside(Spot s, bool pick)
        {
            float lane = home.x, turnAt = s.at.z - 3.6f, stopAt = s.at.z - 0.64f;
            foreach (var _ in Go(new Vector3(lane, 0, turnAt))) yield return 0;
            if (blocked) yield break;
            foreach (var _ in Face(0)) yield return 0;
            if (blocked) yield break;
            foreach (var _ in Other(s.side * 0.5f)) yield return 0;
            foreach (var _ in Height(Mathf.Max(spec.carry, s.at.y + (pick ? 0.072f : Under + 0.1f)))) yield return 0;
            Doing = "A entrar no corredor";
            foreach (var _ in Drive(stopAt - at.z, 0.9f)) yield return 0;
            if (blocked) yield break;
            Doing = pick ? "A tirar da estante" : "A pôr na estante";
            foreach (var _ in Other(s.side)) yield return 0;
            if (pick) foreach (var _ in Height(Lift + 0.14f)) yield return 0;
            else foreach (var _ in Down()) yield return 0;
            foreach (var _ in Other(s.side * 0.5f)) yield return 0;
            foreach (var _ in Drive(turnAt - at.z, 0.9f)) yield return 0;
            foreach (var _ in Height(spec.carry)) yield return 0;
            foreach (var _ in Other(0)) yield return 0;
        }

        IEnumerable<int> Height(float to)
        {
            to = Mathf.Clamp(to, spec.low, spec.high);
            for (float w = 0; Mathf.Abs(Lift - to) > 1e-4f && w < 1.5f;)
            {
                float by = Mathf.Clamp(to - Lift, -0.5f * dt, 0.5f * dt);
                leverLift = Mathf.Sign(by);
                if (!Raise(by)) w += dt;
                yield return 0;
            }
        }

        IEnumerable<int> Other(float to)
        {
            float pace = model.kind == ForkliftKind.Corredor ? 0.34f : 0.7f;
            for (float w = 0; spec.extra != null && Mathf.Abs(Extra - to) > 1e-4f && w < 1.5f;)
            {
                float by = Mathf.Clamp(to - Extra, -pace * dt, pace * dt);
                leverExtra = Mathf.Sign(by);
                if (!Move(by)) { w += dt; if (model.kind == ForkliftKind.Bidões && Carried != null && to > 0) yield break; }
                yield return 0;
            }
        }

        /// <summary>Dá para rodar ali, de como está até ficar para lá, por um dos lados?</summary>
        bool Spins(Vector3 p, float to)
        {
            float left = Mathf.DeltaAngle(yaw, to);
            foreach (float all in new[] { left, left - 360 * Mathf.Sign(left) })
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(all) / 12));
                bool ok = true;
                for (int i = 1; i <= n && ok; i++) ok = !Hits(p, yaw + all * i / n, Lift, Extra);
                if (ok) return true;
            }
            return false;
        }

        /// <summary>Se a traseira bate ao rodar, anda a direito o preciso para ter espaço. Devolve quanto; 0 se não é preciso ou não há.</summary>
        float Space(float to)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, to)) < 1 || Spins(at, to)) return 0;
            Vector3 way = Turn(yaw, Vector3.forward);
            bool back = true, front = true;
            for (float d = 0.2f; d < 3.5f; d += 0.2f)
            {
                if (back && (back = !Hits(at - way * d, yaw, Lift, Extra)) && Spins(at - way * d, to)) return -d;
                if (front && (front = !Hits(at + way * d, yaw, Lift, Extra)) && Spins(at + way * d, to)) return d;
            }
            return 0;
        }

        /// <summary>Roda no sítio, em volta das rodas da carga.</summary>
        IEnumerable<int> Face(float to)
        {
            float spin = 0, w = 0, left = Mathf.DeltaAngle(yaw, to);
            for (int tries = 0; Mathf.Abs(left) > 0.01f;)
            {
                float side = Mathf.Sign(left);
                if (w > 1.5f)
                {
                    if (++tries > 3) { blocked = true; yield break; }
                    // Se não consegue por um lado, dá a volta pelo outro.
                    w = 0;
                    left -= 360 * side;
                    continue;
                }
                Wheel = Mathf.MoveTowards(Wheel, side * 88, 160 * dt);
                if (Mathf.Abs(Wheel - side * 88) > 25) { yield return 0; continue; }
                spin = Mathf.Min(Mathf.Min(spin + 70 * dt, 58), Mathf.Sqrt(2 * 70 * Mathf.Abs(left)) + 2);
                float step = Mathf.Min(Mathf.Abs(left), spin * dt) * side;
                if (Try(at, yaw + step, Lift, Extra)) { w = 0; left -= step; }
                else { spin = 0; w += dt; Waiting = true; }
                yield return 0;
            }
            yaw = Mathf.Repeat(yaw, 360);
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, to)) < 0.02f) yaw = Mathf.Repeat(to, 360);
        }

        /// <summary>Anda a direito. Espera se tiver outra empilhadora à frente, como faria com os lasers.</summary>
        IEnumerable<int> Drive(float far, float top)
        {
            float side = Mathf.Sign(far), left = Mathf.Abs(far);
            Vector3 way = Turn(yaw, Vector3.forward) * side;
            for (float w = 0; left > 1e-4f;)
            {
                Wheel = Mathf.MoveTowards(Wheel, 0, 160 * dt);
                if (Mathf.Abs(Wheel) > 12) { yield return 0; continue; }
                bool stop = Seen(side);
                float v = stop ? 0 : Mathf.Min(top, Mathf.Sqrt(2 * 1.1f * left) + 0.03f);
                Speed = side * Mathf.MoveTowards(Mathf.Abs(Speed), v, (v < Mathf.Abs(Speed) ? 3 : 1.1f) * dt);
                float step = Mathf.Min(left, Mathf.Abs(Speed) * dt);
                if (stop && step <= 0) { Waiting = true; w += dt; if (w > 4) { blocked = true; break; } }
                else if (step > 0)
                {
                    if (Try(at + way * step, yaw, Lift, Extra)) { left -= step; w = 0; }
                    else { if (w == 0) Bumps++; Speed = 0; w += dt; Waiting = true; if (w > 2) { blocked = true; break; } }
                }
                yield return 0;
            }
            Speed = 0;
        }

        /// <summary>O laser vê outra empilhadora no caminho?</summary>
        bool Seen(float side)
        {
            float lo = 99, hi = -99;
            model.Blocks(Lift, Extra, blocks);
            foreach (var b in blocks) { lo = Mathf.Min(lo, b.min.z); hi = Mathf.Max(hi, b.max.z); }
            if (Carried != null) hi = Mathf.Max(hi, model.Hold(Lift, Extra).at.z + Carried.half.y);
            float from = side > 0 ? hi : lo, far = 0.35f + Mathf.Abs(Speed) * 0.7f;
            Vector3 c = at + Turn(yaw, new Vector3(0, 0, from + side * far / 2));
            var eye = new ForkliftYard.Slab(new Vector2(c.x, c.z), new Vector2(Mathf.Max(spec.half, Carried != null ? Carried.half.x : 0) + 0.08f, far / 2), yaw, 0, 2.2f);
            if (yard.person != null && eye.Hits(yard.Body)) return true;
            foreach (var d in yard.trucks) if (d != this && (d.at - at).sqrMagnitude < 64) foreach (var s in d.Now) if (eye.Hits(s)) return true;
            return false;
        }

        IEnumerable<int> Go(Vector3 to)
        {
            to.y = 0;
            blocked = false;
            for (int tries = 0; (to - at).magnitude > 0.002f; tries++)
            {
                if (tries > 8) { blocked = true; yield break; }
                if (blocked) { blocked = false; foreach (var _ in Drive(-0.3f, 0.4f)) yield return 0; blocked = false; }
                var path = yard.Path(at, to, this, tries > 0) ?? yard.Path(at, to, this, false);
                if (path == null) { for (float w = 0; w < 1; w += dt) { Wait("Não há caminho"); yield return 0; } continue; }
                for (int i = 1; i < path.Count; i++)
                {
                    Vector3 d = path[i] - at;
                    if (d.magnitude < 0.002f) continue;
                    float way = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, side = 1;
                    // Perto e para trás, recua em vez de dar a volta.
                    if (Mathf.Abs(Mathf.DeltaAngle(yaw, way)) > 100 && d.magnitude < 2.2f) (way, side) = (way + 180, -1);
                    float room = Space(way);
                    if (room != 0)
                    {
                        foreach (var _ in Drive(room, 0.6f)) yield return 0;
                        break;
                    }
                    foreach (var _ in Face(way)) yield return 0;
                    if (blocked) break;
                    foreach (var _ in Drive(side * d.magnitude, spec.speed * 0.6f)) { if (blocked) break; yield return 0; }
                    if (blocked) break;
                }
                yield return 0;
            }
            at = new Vector3(to.x, 0, to.z);
        }
    }
}
