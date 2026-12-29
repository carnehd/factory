using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Transportador em espiral: um tapete de lâminas sobe (ou desce) às voltas de uma coluna, sempre a andar, com
    /// entradas e saídas em todos os níveis. A peça entra e sai a direito, encostada à volta, por rolos que tapam o
    /// espaço entre o tapete e a espiral. À saída, um braço desvia só as peças daquele nível. Ocupa 4 por 4 células.
    /// </summary>
    public sealed class SpiralLift : Lift
    {
        /// <summary>Raio ao meio do tapete.</summary>
        const float R = RealCoil.R;
        const float Speed = 2, Pitch = 2;
        /// <summary>Caminho de um nível ao seguinte: duas voltas.</summary>
        const float PerLevel = 4 * Mathf.PI * R;
        /// <summary>Da ponta do tapete ao sítio onde a entrada encosta à volta.</summary>
        const float Line = RealCoil.Line;
        const float ArmLength = RealCoil.ArmLength, ArmRest = RealCoil.ArmRest, ArmTime = 0.2f;

        /// <summary>Lugar para uma peça, que anda com o tapete.</summary>
        sealed class Slot
        {
            public float s;
            public PartItem item;
            /// <summary>Ordem do nível onde a peça entra, onde sai e a que está prometido, ou -1.</summary>
            public int from, to, promised = -1;
            /// <summary>Quanto a peça vai à frente do lugar. Desaparece à entrada.</summary>
            public float lag;
        }

        sealed class Arm
        {
            public Transform t;
            public float angle;
        }

        readonly List<Slot> slots = new List<Slot>();
        /// <summary>Peças já a sair: ordem do nível e sítio em relação ao ponto de encosto.</summary>
        readonly List<(PartItem item, int k, float z)> leaving = new List<(PartItem, int, float)>();
        readonly Arm[] arms;
        readonly PartItem[] entering;
        readonly float[] enterLeft;
        readonly List<(Transform t, float turn)> rollers = new List<(Transform, float)>();
        readonly RealSlats belt;
        readonly bool down;
        readonly float[] served;
        float clock, moved;
        bool held;

        public SpiralLift(int levels, bool down, Transform parent, Vector3 at, int dir) : base("Espiral", levels, parent, at, dir)
        {
            this.down = down;
            Edge = Line;
            HoleHalf = 2;
            HoleFront = 0.5f;
            HoleBack = -3.55f;
            DeckFront = 1.25f;
            DeckBack = -4.3f;
            served = new float[this.levels];
            entering = new PartItem[this.levels];
            enterLeft = new float[this.levels];
            arms = new Arm[this.levels];
            int tall = this.levels;
            var bridge = RealCoil.Bridge();
            Vector3 Lying(int i, int side) => new Vector3((bridge[i].left + bridge[i].right) / 2, T - RealCoil.RollerR, side * bridge[i].d);
            bool Joins(int l, int side) => side < 0 ? Order(l) < tall - 1 : Order(l) > 0;
            Model($"Espiral {tall}{(down ? ", a descer" : "")}", k =>
            {
                RealCoil.Body(k.On, tall, down);
                for (int l = 0; l < tall; l++)
                {
                    RealCoil.Floor(k.On, l, tall, down);
                    // Ao longe os rolos vão com a torre, parados.
                    if (Mold.Rough) foreach (int side in Sides) if (Joins(l, side)) for (int i = 0; i < bridge.Count; i++) RealCoil.Roller(Moved(k.On, Lying(i, side) + Vector3.up * (l * LevelHeight)), bridge[i].right - bridge[i].left);
                }
            });
            belt = new RealSlats(root, tall, down);
            OnlyNear(belt.go);
            for (int l = 0; l < tall; l++)
            {
                foreach (int side in Sides)
                {
                    if (!Joins(l, side)) continue;
                    for (int i = 0; i < bridge.Count; i++)
                    {
                        float wide = bridge[i].right - bridge[i].left;
                        var r = Model("Espiral, rolo " + i, k => RealCoil.Roller(k.On, wide), null, false);
                        r.localPosition = Lying(i, side) + Vector3.up * (l * LevelHeight);
                        rollers.Add((r, i * 47));
                    }
                }
                if (Order(l) < tall - 1) Entrance(l, -Line - 0.06f);
                if (Order(l) == 0) continue;
                var hinge = Model("Espiral, eixo do braço", k => RealCoil.Hinge(k.On));
                hinge.localPosition = new Vector3(RealCoil.HingeX, l * LevelHeight + T, 0);
                arms[Order(l)] = new Arm { t = Model("Espiral, braço", k => RealCoil.Paddle(k.On), hinge), angle = ArmRest };
            }
            for (float s = -Line - 2.6f; s > -Line - 2.6f - Pitch; s -= Pitch) slots.Add(new Slot { s = s });
            Show(0);
            Ready();
        }

        /// <summary>Ordem por que a espiral passa num nível: a subir começa no primeiro, a descer no último.</summary>
        int Order(int level) => down ? levels - 1 - level : level;
        float JoinAt(int k) => k * PerLevel;

        public override string Status
        {
            get
            {
                int n = leaving.Count;
                foreach (var s in slots) if (s.item != null) n++;
                return held ? "Parada: espera que uma saída fique livre." : $"Sempre a {(down ? "descer" : "subir")}, com {n} peças em cima.";
            }
        }

        public override IEnumerable<PartItem> Items
        {
            get
            {
                foreach (var s in slots) if (s.item != null) yield return s.item;
                foreach (var p in leaving) yield return p.item;
            }
        }

        // ---------- Andamento ----------

        /// <summary>Caminho da espiral entre o momento em que a peça sai do batente e aquele em que encosta à volta.</summary>
        static float Needs(PartItem p) => Speed * ToEdge(p) + Line;

        public override bool Request(int level, PartItem next)
        {
            int k = Order(level);
            if (entering[k] != null) return false;
            foreach (var s in slots)
            {
                if (s.promised != k || s.item != null) continue;
                float late = s.s - (JoinAt(k) - Needs(next));
                if (late < 0 || late > 0.25f) continue;
                entering[k] = next;
                enterLeft[k] = 2;
                return true;
            }
            return false;
        }

        public override void Enter(PartItem item, int level, int target, float overshoot)
        {
            int k = Order(level);
            entering[k] = null;
            Slot best = null;
            float off = float.MaxValue, at = JoinAt(k) - Line + Mathf.Min(overshoot, 0.2f);
            foreach (var s in slots)
                if (s.promised == k && s.item == null && Mathf.Abs(s.s - at) < Mathf.Abs(off)) { best = s; off = s.s - at; }
            if (best == null)
            {
                best = new Slot { s = at };
                off = 0;
                int i = 0;
                while (i < slots.Count && slots[i].s > at) i++;
                slots.Insert(i, best);
            }
            best.item = item;
            best.from = k;
            best.to = Order(Mathf.Clamp(target, 0, levels - 1));
            best.promised = -1;
            best.lag = -off;
            Watch(item);
            Place(best);
        }

        public override void Tick(float dt)
        {
            if (dt <= 0) return;
            clock += dt;
            float step = Speed * dt;
            held = false;
            foreach (var p in leaving) if (p.z + step >= Line && !ExitFree(Order(p.k))) held = true;
            if (held) Stopped += dt;
            else Advance(step, dt);
            for (int k = 0; k < levels; k++) { enterLeft[k] -= dt; if (enterLeft[k] <= 0) entering[k] = null; }
            Show(dt);
        }

        internal override void Pack(List<Moving> to)
        {
            to.Add(new Moving { spot = 10, x = moved });
            foreach (var s in slots) to.Add(new Moving { item = s.item, spot = 11, a = s.from | s.to << 4, b = s.promised, x = s.s, y = s.lag });
            foreach (var p in leaving) to.Add(new Moving { item = p.item, spot = 12, a = p.k, x = p.z });
        }

        internal override void Unpack(Moving f)
        {
            int Floor(int n) => Mathf.Clamp(n & 15, 0, levels - 1);
            // Os lugares são os que se gravaram, e não os com que nasceu.
            if (f.spot == 10) { moved = f.x; slots.Clear(); }
            else if (f.spot == 11) slots.Add(new Slot { item = f.item, from = Floor(f.a), to = Floor(f.a >> 4), promised = Mathf.Clamp(f.b, -1, levels - 1), s = f.x, lag = f.y });
            else leaving.Add((f.item, Floor(f.a), f.x));
            Show(0);
        }

        void Advance(float step, float dt)
        {
            moved += step;
            for (int i = 0; i < leaving.Count; i++)
            {
                var p = leaving[i];
                p.z += step;
                leaving[i] = p;
            }
            for (int i = leaving.Count - 1; i >= 0; i--)
            {
                var p = leaving[i];
                if (p.z < Line) continue;
                leaving.RemoveAt(i);
                Deliver(Order(p.k), p.item, p.z - Line);
            }
            float end = JoinAt(levels - 1);
            for (int i = slots.Count - 1; i >= 0; i--)
            {
                var s = slots[i];
                s.s += step;
                s.lag = Mathf.MoveTowards(s.lag, 0, step * 0.2f);
                if (s.item != null && s.s + s.lag >= JoinAt(s.to))
                {
                    leaving.Add((s.item, s.to, s.s + s.lag - JoinAt(s.to)));
                    s.item = null;
                }
                // O nível a que estava prometido não tinha a peça pronta a tempo: fica livre para outro.
                if (s.promised >= 0 && s.item == null && s.s > JoinAt(s.promised) - Line + 0.4f) s.promised = -1;
                if (s.item == null && s.s > end) slots.RemoveAt(i);
            }
            if (slots.Count == 0 || slots[slots.Count - 1].s >= -Line - 2.6f) slots.Add(new Slot { s = (slots.Count > 0 ? slots[slots.Count - 1].s : -Line - 2.6f) - Pitch });
            Promise();
        }

        /// <summary>Dá cada lugar vazio ao nível que está há mais tempo à espera, para o primeiro não os gastar todos.</summary>
        void Promise()
        {
            Slot ahead = null;
            foreach (var s in slots)
            {
                var before = ahead;
                ahead = s;
                if (s.item != null || s.promised >= 0) continue;
                int best = -1;
                for (int k = 0; k < levels - 1; k++)
                {
                    if (JoinAt(k) - s.s < Line + 0.8f || (best >= 0 && served[k] >= served[best])) continue;
                    int want = Waiting[Order(k)];
                    foreach (var o in slots) if (o.promised == k) want--;
                    if (want > 0 && Leaves(s, before, k)) best = k;
                }
                if (best < 0) continue;
                s.promised = best;
                served[best] = clock;
            }
        }

        /// <summary>
        /// Dado este lugar à ordem k, ainda passa um lugar livre em cada nível do caminho que tenha peças à espera? Dois lugares seguidos não
        /// podem passar os dois ocupados. Sem isto, a espiral enchia-se de peças para um nível cujo tapete já não tinha onde as pôr, e que só
        /// esvazia por aqui: parava tudo de vez.
        /// </summary>
        bool Leaves(Slot s, Slot before, int k)
        {
            int goal = Goal[Order(k)] < 0 ? k : Order(Goal[Order(k)]);
            if (before == null) return true;
            for (int m = 0; m <= goal && m < levels - 1; m++)
                if (m != k && JoinAt(m) - s.s >= Line + 0.8f && Waiting[Order(m)] > 0 && Shut(before, m)) return false;
            return true;
        }

        /// <summary>Este lugar já não serve às peças que esperam na ordem m?</summary>
        bool Shut(Slot s, int m)
        {
            if (s.item != null) return s.to >= m;
            if (s.promised < 0 || s.promised == m) return false;
            int goal = Goal[Order(s.promised)];
            return s.promised > m || goal >= 0 && Order(goal) >= m;
        }

        // ---------- Percurso ----------

        /// <summary>Entra e sai a direito e deitada.</summary>
        void PutOnLine(PartItem p, int k, float z) => Put(p, new Vector3(0, Order(k) * LevelHeight + T + p.HalfHeight, z), Quaternion.identity);

        void Place(Slot s)
        {
            float at = s.s + s.lag, z = at - JoinAt(s.from);
            if (z < 0) { PutOnLine(s.item, s.from, z); return; }
            var size = new Vector3(s.item.Shape.size.x * PartItem.Scale, s.item.HalfHeight * 2, s.item.Shape.size.z * PartItem.Scale);
            Vector3 seat = RealCoil.Seat(at / R, size, levels, down, out var turn);
            Put(s.item, seat + turn * Vector3.up * s.item.HalfHeight, turn);
        }

        protected override void Pose(bool near)
        {
            foreach (var a in arms) if (a != null) a.t.localRotation = Quaternion.Euler(0, -a.angle, 0);
            if (!near) return;
            belt.Set(moved);
            float roll = Mathf.Repeat(moved / RealCoil.RollerR * Mathf.Rad2Deg, 360);
            foreach (var (t, turn) in rollers) t.localRotation = Quaternion.AngleAxis(roll + turn, Vector3.right);
        }

        void Show(float dt)
        {
            foreach (var s in slots) if (s.item != null) Place(s);
            foreach (var p in leaving) PutOnLine(p.item, p.k, p.z);
            for (int k = 0; k < levels; k++)
            {
                if (k < levels - 1) Open(Order(k), entering[k] != null || Entering(k) || Soon(k), entering[k] != null, dt);
                var arm = arms[k];
                if (arm == null) continue;
                bool on = false;
                foreach (var p in leaving) on |= p.k == k && p.z < ArmLength + Half(p.item);
                foreach (var s in slots) on |= s.item != null && s.to == k && s.s + s.lag > JoinAt(k) - Speed * ArmTime;
                arm.angle = Mathf.MoveTowards(arm.angle, on ? 0 : ArmRest, dt * ArmRest / ArmTime);
            }
            Stir();
        }

        /// <summary>O lugar da peça que está à espera está mesmo a chegar: o batente já pode ir descendo.</summary>
        bool Soon(int k)
        {
            if (!(First[Order(k)] is PartItem p)) return false;
            foreach (var s in slots)
                if (s.promised == k && s.item == null && s.s - (JoinAt(k) - Needs(p)) is > -0.35f and < 0.25f) return true;
            return false;
        }

        protected override float Tail(int level)
        {
            int k = Order(level);
            float back = 0;
            foreach (var s in slots) if (s.item != null && s.from == k) back = Mathf.Min(back, s.s + s.lag - JoinAt(k) - Half(s.item));
            return back;
        }

        /// <summary>Ainda há uma peça a passar por cima do batente?</summary>
        bool Entering(int k)
        {
            foreach (var s in slots)
                if (s.item != null && s.from == k && s.s + s.lag - JoinAt(k) < -Line + 0.02f + Half(s.item)) return true;
            return false;
        }
    }
}
