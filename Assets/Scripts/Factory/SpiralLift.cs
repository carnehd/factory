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
        /// <summary>Raio ao meio do tapete, meia largura dele e quanto sobe em cada volta.</summary>
        const float R = 1.5f, Wide = 0.4f, Lead = LevelHeight / 2;
        const float Speed = 2, Pitch = 2;
        /// <summary>Caminho de um nível ao seguinte (duas voltas) e por cada radiano.</summary>
        const float PerLevel = 4 * Mathf.PI * R, RisePerWay = Lead / (2 * Mathf.PI * R);
        /// <summary>Da ponta do tapete ao sítio onde a entrada encosta à volta.</summary>
        const float Line = 2;
        /// <summary>A espiral começa antes do primeiro nível e acaba depois do último, em graus.</summary>
        const float Extra = 58;
        const float ArmLength = 0.8f, ArmRest = 20.6f, ArmTime = 0.2f, RollerR = 0.03f;
        const float Centre = -R;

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
        readonly Material belt;
        readonly bool down;
        readonly float way;
        readonly float[] served;
        float clock, moved;
        bool held;

        public SpiralLift(int levels, bool down, Transform parent, Vector3 at, int dir) : base("Espiral", levels, parent, at, dir)
        {
            this.down = down;
            way = down ? -1 : 1;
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
            belt = Mats.Copy("BeltSlat");

            BuildTower();
            for (int l = 0; l < this.levels; l++) BuildLevel(l);
            for (float s = -Line - 2.6f; s > -Line - 2.6f - Pitch; s -= Pitch) slots.Add(new Slot { s = s });
            Show(0);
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
            foreach (var s in slots)
            {
                if (s.item != null || s.promised >= 0) continue;
                int best = -1;
                for (int k = 0; k < levels - 1; k++)
                {
                    if (JoinAt(k) - s.s < Line + 0.8f || (best >= 0 && served[k] >= served[best])) continue;
                    int want = Waiting[Order(k)];
                    foreach (var o in slots) if (o.promised == k) want--;
                    if (want > 0) best = k;
                }
                if (best < 0) continue;
                s.promised = best;
                served[best] = clock;
            }
        }

        // ---------- Percurso ----------

        /// <summary>Altura do tapete da espiral no caminho s.</summary>
        float Height(float s) => Order(0) * LevelHeight + T + way * RisePerWay * s;

        /// <summary>Altura, em relação ao nível, da superfície por onde a peça entra (z negativo) e sai (z positivo).</summary>
        float Bed(float z)
        {
            float blend = Mathf.SmoothStep(0, 1, (Line - Mathf.Abs(z)) / 0.9f);
            return way * Lead * Mathf.Atan(z / R) / (2 * Mathf.PI) * blend;
        }

        void PutOnLine(PartItem p, int k, float z)
        {
            float y = Order(k) * LevelHeight + T;
            float slope = (Bed(z + 0.1f) - Bed(z - 0.1f)) / 0.2f;
            var turn = Quaternion.Euler(-Mathf.Atan(slope) * Mathf.Rad2Deg, 0, 0);
            Put(p, new Vector3(0, y + Bed(z), z) + turn * Vector3.up * p.HalfHeight, turn);
        }

        void Place(Slot s)
        {
            float at = s.s + s.lag, z = at - JoinAt(s.from);
            if (z < 0) { PutOnLine(s.item, s.from, z); return; }
            float a = at / R;
            var turn = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0) * Quaternion.Euler(-Mathf.Atan(way * RisePerWay) * Mathf.Rad2Deg, 0, 0);
            Put(s.item, new Vector3(Centre + R * Mathf.Cos(a), Height(at), R * Mathf.Sin(a)) + turn * Vector3.up * s.item.HalfHeight, turn);
        }

        void Show(float dt)
        {
            belt.SetTextureOffset("_BaseMap", new Vector2(0, -Mathf.Repeat(moved, 1)));
            foreach (var s in slots) if (s.item != null) Place(s);
            foreach (var p in leaving) PutOnLine(p.item, p.k, p.z);
            float roll = Mathf.Repeat(moved, RollerR * Mathf.PI * 2) / RollerR * Mathf.Rad2Deg;
            foreach (var (t, turn) in rollers) t.localRotation = Quaternion.AngleAxis(roll + turn, Vector3.right);

            for (int k = 0; k < levels; k++)
            {
                if (k < levels - 1) Open(Order(k), entering[k] != null || Entering(k), entering[k] != null, dt);
                var arm = arms[k];
                if (arm == null) continue;
                bool on = false;
                foreach (var p in leaving) on |= p.k == k && p.z < ArmLength + Half(p.item);
                foreach (var s in slots) on |= s.item != null && s.to == k && s.s + s.lag > JoinAt(k) - Speed * ArmTime;
                arm.angle = Mathf.MoveTowards(arm.angle, on ? 0 : ArmRest, dt * ArmRest / ArmTime);
                arm.t.localRotation = Quaternion.Euler(0, -arm.angle, 0);
            }
        }

        /// <summary>Ainda há uma peça a passar por cima do batente?</summary>
        bool Entering(int k)
        {
            foreach (var s in slots)
                if (s.item != null && s.from == k && s.s + s.lag - JoinAt(k) < -Line + 0.02f + Half(s.item)) return true;
            return false;
        }

        // ---------- Modelo ----------

        /// <summary>Ponto da espiral: ângulo em radianos, raio e altura acima do tapete.</summary>
        Vector3 On(float a, float r, float up) => new Vector3(Centre + r * Mathf.Cos(a), Height(a * R) + up, r * Mathf.Sin(a));

        /// <summary>Barra que segue a espiral entre dois ângulos.</summary>
        void Bar(Kit k, float a0, float a1, float r, float half, float y0, float y1, int color)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / (9 * Mathf.Deg2Rad)));
            var rings = new List<Vector3[]>();
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)n);
                rings.Add(new[] { On(a, r - half, y0), On(a, r + half, y0), On(a, r + half, y1), On(a, r - half, y1) });
            }
            Sweep(k, color, rings);
        }

        /// <summary>Coluna, braços, calhas, guardas e o tapete de lâminas, em cima e na volta por baixo.</summary>
        void BuildTower()
        {
            const float deg = Mathf.Deg2Rad;
            float a0 = -Extra * deg, a1 = (720 * (levels - 1) + Extra) * deg;
            float top = (levels - 1) * LevelHeight + T;
            var k = new Kit();

            // Coluna ao meio, com base nervurada.
            var c = new Vector3(Centre, 0, 0);
            k.Cyl(c, 0.2f, 0.2f, top + 0.55f, 20, Pal.Blue);
            k.Cyl(c + Vector3.up * (top + 0.55f), 0.23f, 0.23f, 0.03f, 20, Pal.SteelDark);
            k.Cyl(c, 0.62f, 0.62f, 0.03f, 24, Pal.SteelDark);
            for (int i = 0; i < 8; i++)
            {
                var q = Quaternion.Euler(0, i * 45, 0);
                k.At(c, q).Box(new Vector3(0.36f, 0.14f, 0), new Vector3(0.34f, 0.22f, 0.016f), Pal.Blue).Reset();
                k.Cyl(c + q * new Vector3(0.54f, 0.03f, 0.08f), 0.018f, 0.018f, 0.02f, 6, Pal.SteelLight);
            }

            // Calhas dos dois lados, mesa onde as lâminas deslizam e apoio da volta.
            Bar(k, a0, a1, R - Wide - 0.015f, 0.012f, -0.15f, 0.03f, Pal.Teal);
            Bar(k, a0, a1, R, Wide - 0.01f, -0.05f, -0.02f, Pal.SteelDark);
            // Por fora e nas guardas há intervalos: as entradas e saídas de um lado, os braços do outro.
            const float gap = 52 * deg;
            for (int n = 0; n < levels; n++)
            {
                float m = n * 4 * Mathf.PI;
                bool enters = n < levels - 1, exits = n > 0;
                float from = enters ? m - gap : m, to = exits ? m + gap : m;
                Bar(k, Mathf.Max(a0, from), Mathf.Min(a1, to), R + Wide + 0.015f, 0.012f, -0.15f, -0.012f, Pal.Teal);
                // O que falta até ao nível seguinte, ou até às pontas.
                if (n == 0 && from > a0) Outer(k, a0, from);
                float next = n == levels - 1 ? a1 : (n + 1) * 4 * Mathf.PI - (n + 1 < levels - 1 ? gap : 0);
                if (next > to + 0.01f) Outer(k, to, next);
                float i0 = n == 0 ? a0 : m + 45 * deg, i1 = n == levels - 1 ? a1 : (n + 1) * 4 * Mathf.PI - 0.05f;
                if (i1 > i0) Guard(k, i0, i1, R - Wide - 0.035f);
            }

            // Braços que saem da coluna e seguram as calhas.
            for (float a = a0 + 8 * deg; a < a1; a += 45 * deg)
            {
                var at = On(a, 0, -0.18f);
                var q = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                k.At(new Vector3(Centre, at.y, 0), q);
                k.Box(new Vector3(1.06f, 0, 0), new Vector3(1.76f, 0.05f, 0.05f), Pal.Blue, 0.006f);
                k.Box(new Vector3(0.23f, -0.05f, 0), new Vector3(0.08f, 0.16f, 0.09f), Pal.Blue, 0.006f);
                k.Reset();
            }

            // Tambores nas duas pontas e o motor na de cima.
            foreach (float a in new[] { a0, a1 })
                k.Rod(On(a, R - Wide, -0.062f), On(a, R + Wide, -0.062f), 0.055f, 14, Pal.Rubber);
            float high = down ? a0 : a1;
            var axis = Quaternion.Euler(0, -high * Mathf.Rad2Deg, 0);
            k.At(On(high, R - Wide - 0.12f, -0.07f), axis);
            k.Box(Vector3.zero, new Vector3(0.16f, 0.18f, 0.18f), Pal.Orange, 0.02f);
            k.Rod(new Vector3(-0.08f, 0, 0), new Vector3(-0.32f, 0, 0), 0.07f, 16, Pal.Orange);
            for (int i = 0; i < 4; i++) k.Rod(new Vector3(-0.1f - i * 0.045f, 0, 0), new Vector3(-0.112f - i * 0.045f, 0, 0), 0.08f, 16, Pal.Orange);
            k.Rod(new Vector3(-0.32f, 0, 0), new Vector3(-0.37f, 0, 0), 0.072f, 16, Pal.Charcoal);
            k.Reset();
            k.Build("Torre", root);

            var upper = new List<(Vector3, Vector3, Vector3, float)>();
            var lower = new List<(Vector3, Vector3, Vector3, float)>();
            int steps = Mathf.CeilToInt((a1 - a0) / (7.5f * deg));
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)steps);
                upper.Add((On(a, R - Wide, -0.004f), On(a, R + Wide, -0.004f), Vector3.up, a * R));
                lower.Add((On(a, R - Wide + 0.02f, -0.125f), On(a, R + Wide - 0.02f, -0.125f), Vector3.down, -a * R));
            }
            Conveyor.Show("Lâminas", root, Ribbon(upper), belt, true);
            Conveyor.Show("Volta das lâminas", root, Ribbon(lower), belt, false);
        }

        /// <summary>Calha de fora com a guarda por cima.</summary>
        void Outer(Kit k, float a0, float a1)
        {
            Bar(k, a0, a1, R + Wide + 0.015f, 0.012f, -0.15f, 0.03f, Pal.Teal);
            Guard(k, a0, a1, R + Wide + 0.035f);
        }

        /// <summary>Varão a todo o comprimento, em postes curtos, para as peças não saírem da espiral.</summary>
        void Guard(Kit k, float a0, float a1, float r)
        {
            if (a1 - a0 < 0.05f) return;
            Bar(k, a0, a1, r, 0.009f, 0.1f, 0.125f, Pal.SteelLight);
            int n = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / 0.5f));
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(a0 + 0.01f, a1 - 0.01f, i / (float)n);
                k.At(On(a, r, 0.01f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0)).Box(Vector3.zero, new Vector3(0.012f, 0.2f, 0.024f), Pal.SteelLight).Reset();
            }
        }

        /// <summary>Entrada e saída de um nível: rolos até à volta, braço que desvia, placa e guardas.</summary>
        void BuildLevel(int l)
        {
            int order = Order(l);
            float y = l * LevelHeight;
            var k = new Kit();
            Sign(k, l, -Line - 0.06f);
            if (order < levels - 1)
            {
                Gate(k, l, -Line, -Line - 0.06f);
                Bridge(k, l, -1);
            }
            if (order > 0)
            {
                Bridge(k, l, 1);
                arms[order] = MakeArm(y + T);
            }
            Rail(k, new Vector3(0.56f, y, -Line + 0.1f), new Vector3(0.56f, y, Line + 0.06f));
            k.Build("Nível " + (l + 1), root);
        }

        /// <summary>
        /// Rolos entre a ponta do tapete e a volta, cada vez mais curtos porque a espiral vem ao encontro deles.
        /// side = -1 à entrada, 1 à saída.
        /// </summary>
        void Bridge(Kit k, int l, int side)
        {
            const float right = 0.42f, clear = R + Wide + 0.06f;
            float y = l * LevelHeight + T;
            int n = 0;
            for (float d = 1.93f; d > 0.6f; d -= 0.1f, n++)
            {
                float left = Mathf.Max(-right, Centre + Mathf.Sqrt(Mathf.Max(0, clear * clear - d * d)));
                if (right - left < 0.07f) break;
                var model = Conveyor.Roller((right - left) / 2 - 0.016f, RollerR, RollerR);
                var t = Kit.Show("Rolo", root, model.mesh, model.mats).transform;
                t.localPosition = new Vector3((left + right) / 2, y + Bed(side * d) - RollerR, side * d);
                rollers.Add((t, n * 47));
            }
            void Frame(float x, float from, float to, int color, float y0, float y1)
            {
                var rings = new List<Vector3[]>();
                for (int i = 0; i <= 8; i++)
                {
                    float d = Mathf.Lerp(from, to, i / 8f), b = y + Bed(side * d);
                    rings.Add(new[] { new Vector3(x - 0.01f, b + y0, side * d), new Vector3(x + 0.01f, b + y0, side * d), new Vector3(x + 0.01f, b + y1, side * d), new Vector3(x - 0.01f, b + y1, side * d) });
                }
                Sweep(k, color, rings);
            }
            Frame(0.45f, 1.985f, 0.3f, Pal.Teal, -0.15f, 0.03f);
            Frame(-0.45f, 1.985f, 1.68f, Pal.Teal, -0.15f, 0.03f);
            // Guia de fora, que acompanha a peça até ela encostar à volta.
            Frame(0.45f, 1.95f, 0.35f, Pal.SteelLight, 0.1f, 0.125f);
            foreach (float d in new[] { 1.9f, 1.4f, 0.9f, 0.4f })
                k.Box(new Vector3(0.462f, y + Bed(side * d) + 0.02f, side * d), new Vector3(0.012f, 0.2f, 0.024f), Pal.SteelLight);
            // Cavalete junto ao piso.
            foreach (int x in Sides)
            {
                k.Box(new Vector3(x * 0.43f, y - T + (T - 0.14f) / 2, side * 1.96f), new Vector3(0.04f, T - 0.14f, 0.04f), Pal.Teal, 0.005f);
                if (l == 0) k.Box(new Vector3(x * 0.43f, 0.01f, side * 1.96f), new Vector3(0.1f, 0.02f, 0.1f), Pal.SteelDark);
            }
            // No ar, por cima do poço, o cavalete prende-se à borda do piso.
            if (l > 0) k.Box(new Vector3(0, y - T - 0.03f, side * 1.97f), new Vector3(0.96f, 0.06f, 0.06f), Pal.SteelDark, 0.005f);
        }

        /// <summary>Braço que desvia as peças: em descanso encosta à guarda de dentro, a trabalhar fica a direito.</summary>
        Arm MakeArm(float y)
        {
            var hinge = new GameObject("Braço").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(Centre + R - Wide - 0.04f, y, 0);
            hinge.localRotation = Quaternion.Euler(-Mathf.Atan(Bed(ArmLength) / ArmLength) * Mathf.Rad2Deg, 0, 0);
            new Kit().Cyl(new Vector3(0, -0.16f, 0), 0.03f, 0.03f, 0.34f, 12, Pal.SteelDark).Cyl(new Vector3(0, 0.18f, 0), 0.05f, 0.05f, 0.06f, 12, Pal.Teal)
                .Build("Eixo", hinge);
            var t = new Kit().Box(new Vector3(0.008f, 0.085f, ArmLength / 2), new Vector3(0.024f, 0.1f, ArmLength), Pal.Yellow, 0.006f)
                .Box(new Vector3(0.022f, 0.085f, ArmLength / 2), new Vector3(0.006f, 0.07f, ArmLength - 0.04f), Pal.Rubber)
                .Build("Pá", hinge).transform;
            t.localRotation = Quaternion.Euler(0, -ArmRest, 0);
            return new Arm { t = t, angle = ArmRest };
        }
    }
}
