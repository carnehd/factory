using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Elevador de peças, como os das fábricas: uma mesa de rolos presa a uma coluna sobe e desce na vertical,
    /// puxada por correntes com contrapeso e um motor no topo. Leva uma peça de cada vez, de um nível para outro.
    /// Ocupa 2 células: a da mesa, em linha com os tapetes, e à esquerda a da coluna.
    /// </summary>
    public sealed class PartLift : Lift
    {
        /// <summary>Velocidade dos rolos da mesa, igual à dos tapetes, e velocidade e arranque da subida.</summary>
        const float RollSpeed = BeltSpeed, MaxSpeed = 2.4f, Accel = 2.4f;
        /// <summary>Tempo para os batentes abrirem ou fecharem.</summary>
        const float GateTime = 0.18f;

        enum Step { Idle, Fetch, OpenIn, Receive, Load, Close, Carry, OpenOut, Unload, Clear }

        /// <summary>Altura da mesa acima da sua posição no primeiro nível.</summary>
        public float Height { get; private set; }
        public PartItem Item { get; private set; }
        public override Vector3 Focus => root.TransformPoint(new Vector3(0, Height + T, 0));
        public override IEnumerable<PartItem> Items { get { if (Item != null) yield return Item; } }

        /// <summary>O que está a fazer agora, para o painel.</summary>
        public override string Status => step switch
        {
            Step.Idle => "À espera de peças.",
            Step.Fetch => $"Vai buscar uma peça ao nível {goal + 1}.",
            Step.OpenIn or Step.Receive or Step.Load => $"A receber uma peça no nível {goal + 1}.",
            Step.Close or Step.Carry => $"A levar uma peça do nível {from + 1} para o nível {to + 1}.",
            _ => $"A entregar a peça no nível {to + 1}."
        };

        readonly Transform table, weight, wheels;
        readonly List<Transform> rollers = new List<Transform>();
        readonly Transform stopIn, stopOut;
        readonly RealRun chain, cable;
        /// <summary>Quando é que cada nível pediu o elevador, ou -1.</summary>
        readonly float[] calls;

        Step step;
        int goal, from, to;
        float clock, left, speed, z, roll;
        bool promised;

        public PartLift(int levels, Transform parent, Vector3 at, int dir) : base("Elevador", levels, parent, at, dir)
        {
            int n = this.levels;
            calls = new float[n];
            Model("Mesa, coluna " + n, k => { RealDeck.Body(k.On, n); for (int l = 0; l < n; l++) RealDeck.Floor(k.On, l); });
            wheels = Model("Mesa, veio", k => RealDeck.Wheels(k.On));
            wheels.localPosition = new Vector3(RealDeck.Mid, RealDeck.Shaft(n), 0);
            weight = Model("Mesa, contrapeso", k => RealDeck.Weight(k.On));
            // Ao longe os rolos vão com a mesa, parados.
            table = Model("Mesa, tabuleiro", k => { RealDeck.Table(k.On); if (Mold.Rough) foreach (float z in RealDeck.Rollers) RealDeck.Roller(Moved(k.On, new Vector3(0, -RealDeck.R, z))); });
            foreach (float z in RealDeck.Rollers)
            {
                var r = Model("Mesa, rolo", k => RealDeck.Roller(k.On), table, false);
                r.localPosition = new Vector3(0, -RealDeck.R, z);
                rollers.Add(r);
            }
            stopIn = Model("Mesa, batente de entrada", k => RealDeck.Stop(k.On, -1), table);
            stopOut = Model("Mesa, batente de saída", k => RealDeck.Stop(k.On, 1), table);
            stopIn.localPosition = new Vector3(0, RealDeck.StopUp, -RealDeck.StopZ);
            stopOut.localPosition = new Vector3(0, RealDeck.StopUp, RealDeck.StopZ);
            chain = new RealRun("Corrente", root, "RealSteel", RealDeck.Pitch, RealDeck.Links(n), Vector3.forward,
                new System.Action<Mold>[] { m => RealLift.ChainLink(m, RealDeck.Pitch, 0.026f, true), m => RealLift.ChainLink(m, RealDeck.Pitch, 0.026f, false) }, new Vector3(0, 0, -RealDeck.ChainZ), new Vector3(0, 0, RealDeck.ChainZ));
            cable = new RealRun("Calha dos cabos", root, "RealBlack", RealDeck.CablePitch, RealDeck.CableLinks(n), Vector3.forward,
                new System.Action<Mold>[] { m => RealLift.CableLink(m, RealDeck.CablePitch, 0.052f, 0.028f) }, new Vector3(0, 0, RealDeck.CableZ));
            OnlyNear(chain.go);
            OnlyNear(cable.go);
            for (int l = 0; l < n; l++) { calls[l] = -1; Entrance(l, -Edge); }
            Show(0);
            Ready();
        }

        // ---------- Andamento ----------

        /// <summary>
        /// O nível tem uma peça encostada ao batente e quer entregá-la. Devolve true quando a mesa está lá,
        /// parada e com o batente aberto; a partir daí a peça pode avançar e tem de acabar em Enter.
        /// </summary>
        public override bool Request(int level, PartItem next)
        {
            if (step == Step.Receive && level == goal && !promised)
            {
                promised = true;
                left = 2;
                return true;
            }
            if (calls[level] < 0 && !(level == goal && (step == Step.Receive || step == Step.Load))) calls[level] = clock;
            return false;
        }

        /// <summary>O meio da peça chegou à borda da mesa. Daqui para a frente é o elevador que a leva.</summary>
        public override void Enter(PartItem item, int level, int target, float overshoot)
        {
            Item = item;
            Watch(item);
            from = level;
            to = Mathf.Clamp(target, 0, levels - 1);
            calls[level] = -1;
            promised = false;
            z = Mathf.Min(overshoot, 0.2f) - 0.5f;
            step = Step.Load;
            Place();
        }

        public override void Tick(float dt)
        {
            clock += dt;
            left -= dt;
            bool rolling = false;
            switch (step)
            {
                case Step.Idle:
                    // Atende por ordem de chegada, para nenhum nível ficar esquecido. Não vai buscar uma peça que não possa entregar: ficava com
                    // ela parada à porta de um tapete que só esvazia se a mesa lá for.
                    int first = -1;
                    for (int l = 0; l < levels; l++) if (calls[l] >= 0 && (Goal[l] < 0 || ExitFree(Goal[l])) && (first < 0 || calls[l] < calls[first])) first = l;
                    if (first >= 0) { goal = first; step = Step.Fetch; }
                    break;
                case Step.Fetch:
                    if (Travel(goal, dt)) Wait(Step.OpenIn, GateTime);
                    break;
                case Step.OpenIn:
                    if (left <= 0) Wait(Step.Receive, 1);
                    break;
                case Step.Receive:
                    rolling = promised;
                    // Ninguém entregou nada: a peça foi-se embora. Segue para o pedido seguinte.
                    if (left <= 0) { calls[goal] = -1; promised = false; step = Step.Idle; }
                    break;
                case Step.Load:
                    rolling = true;
                    z = Mathf.Min(0, z + RollSpeed * dt);
                    if (z >= 0) Wait(Step.Close, GateTime);
                    break;
                case Step.Close:
                    if (left <= 0) { goal = to; step = Step.Carry; }
                    break;
                case Step.Carry:
                    if (Travel(goal, dt)) Wait(Step.OpenOut, GateTime);
                    break;
                case Step.OpenOut:
                    if (left <= 0 && ExitFree(to)) step = Step.Unload;
                    break;
                case Step.Unload:
                    rolling = true;
                    z += RollSpeed * dt;
                    if (z < 0.5f) break;
                    // O tapete fica com a peça, mas a mesa só pode sair dali quando a ponta de trás passar.
                    Wait(Step.Clear, (Half(Item) + 0.05f) / RollSpeed);
                    var gone = Item;
                    Item = null;
                    Deliver(to, gone, z - 0.5f);
                    break;
                case Step.Clear:
                    rolling = true;
                    if (left <= 0) step = Step.Idle;
                    break;
            }
            if (rolling) roll = Mathf.Repeat(roll + dt * RollSpeed * Mathf.Rad2Deg / RealDeck.R, 360);
            Show(dt);
        }

        internal override void Pack(List<Moving> all) =>
            all.Add(new Moving { item = Item, spot = 10, a = (int)step, b = goal | from << 4 | to << 8, x = Height, y = z, at = new Vector3(left, speed, roll) });

        internal override void Unpack(Moving f)
        {
            var s = (Step)Mathf.Clamp(f.a, 0, (int)Step.Clear);
            // Sem peça não há nada a levar.
            if (f.item == null && s is Step.Load or Step.Close or Step.Carry or Step.OpenOut or Step.Unload) s = Step.Idle;
            int Floor(int n) => Mathf.Clamp(n & 15, 0, levels - 1);
            (Item, step, goal, from, to, Height, z, left, speed, roll) = (f.item, s, Floor(f.b), Floor(f.b >> 4), Floor(f.b >> 8), Mathf.Clamp(f.x, 0, (levels - 1) * LevelHeight), f.y, f.at.x, f.at.y, f.at.z);
            Show(0);
        }

        void Wait(Step next, float time) { step = next; left = time; }

        /// <summary>Sobe ou desce até ao nível: arranca devagar e trava a tempo. Devolve true quando lá está.</summary>
        bool Travel(int level, float dt)
        {
            float target = level * LevelHeight, gap = target - Height;
            if (Mathf.Abs(gap) < 1e-4f) { Height = target; speed = 0; return true; }
            float most = Mathf.Min(MaxSpeed, Mathf.Sqrt(2 * Accel * Mathf.Abs(gap)) + 0.02f);
            speed = Mathf.Clamp(Mathf.MoveTowards(speed, Mathf.Sign(gap) * most, Accel * dt), -most, most);
            float next = Height + speed * dt;
            if ((target - next) * gap <= 0) { Height = target; speed = 0; return true; }
            Height = next;
            return false;
        }

        void Place()
        {
            if (Item == null) return;
            Put(Item, new Vector3(0, Height + T + Item.HalfHeight, z), Quaternion.identity);
        }

        protected override void Pose(bool near)
        {
            table.localPosition = new Vector3(0, Height + T, 0);
            weight.localPosition = new Vector3(RealDeck.WeightX, RealDeck.Travel(levels) - Height + RealDeck.WeightLow, 0);
            wheels.localRotation = Quaternion.AngleAxis(RealDeck.WheelTurn(Height, levels), Vector3.forward);
            if (!near) return;
            var turn = Quaternion.AngleAxis(roll, Vector3.right);
            foreach (var r in rollers) r.localRotation = turn;
            chain.Set(Height, 0, s => RealDeck.ChainAt(s, Height, levels));
            cable.Set(Height, 0, s => RealDeck.CableAt(s, Height, levels));
        }

        /// <summary>A peça e os batentes.</summary>
        void Show(float dt)
        {
            // Os batentes só abrem com a mesa parada, e fecham mal a ponta de trás da peça passa.
            bool inOpen = step == Step.OpenIn || step == Step.Receive || (step == Step.Load && z - Half(Item) < -0.42f);
            bool outOpen = step == Step.OpenOut || step == Step.Unload || step == Step.Clear;
            Slide(stopIn, inOpen ? RealDeck.StopDown : RealDeck.StopUp, dt);
            Slide(stopOut, outOpen ? RealDeck.StopDown : RealDeck.StopUp, dt);
            for (int l = 0; l < levels; l++)
            {
                bool open = inOpen && l == goal;
                Open(l, open, open && step != Step.OpenIn, dt);
            }
            Place();
            Stir();
        }
    }
}
