using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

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
        const float R = 0.05f, Wheel = 0.1f, ColumnX = -0.62f, WeightX = -0.82f, Mid = (ColumnX + WeightX) * 0.5f;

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
        readonly Chain front, back;
        readonly float shaftY, travel;
        /// <summary>Quando é que cada nível pediu o elevador, ou -1.</summary>
        readonly float[] calls;

        Step step;
        int goal, from, to;
        float clock, left, speed, z, roll;
        bool promised;

        public PartLift(int levels, Transform parent, Vector3 at, int dir) : base("Elevador", levels, parent, at, dir)
        {
            travel = (this.levels - 1) * LevelHeight;
            shaftY = travel + T + 1.25f;
            calls = new float[this.levels];

            BuildMast();
            for (int l = 0; l < this.levels; l++) { calls[l] = -1; BuildLevel(l); }
            wheels = BuildWheels();
            weight = BuildWeight();
            table = BuildTable(out stopIn, out stopOut);
            front = new Chain(root, ColumnX, shaftY, shaftY);
            back = new Chain(root, WeightX, shaftY, shaftY);
            Show(0);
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
                    // Atende por ordem de chegada, para nenhum nível ficar esquecido.
                    int first = -1;
                    for (int l = 0; l < levels; l++) if (calls[l] >= 0 && (first < 0 || calls[l] < calls[first])) first = l;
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
            if (rolling) roll = Mathf.Repeat(roll + dt * RollSpeed * Mathf.Rad2Deg / R, 360);
            Show(dt);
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

        /// <summary>Põe todas as partes no sítio.</summary>
        void Show(float dt)
        {
            table.localPosition = new Vector3(0, Height + T, 0);
            weight.localPosition = new Vector3(WeightX, travel - Height + 0.5f, 0);
            wheels.localRotation = Quaternion.AngleAxis(Height / Wheel * Mathf.Rad2Deg, Vector3.forward);
            front.Reach(Height + T + 0.66f);
            back.Reach(travel - Height + 0.78f);
            foreach (var r in rollers) r.localRotation = Quaternion.AngleAxis(roll, Vector3.right);

            // Os batentes só abrem com a mesa parada, e fecham mal a ponta de trás da peça passa.
            bool inOpen = step == Step.OpenIn || step == Step.Receive || (step == Step.Load && z - Half(Item) < -0.42f);
            bool outOpen = step == Step.OpenOut || step == Step.Unload || step == Step.Clear;
            Slide(stopIn, inOpen ? -0.1f : 0.03f, dt);
            Slide(stopOut, outOpen ? -0.1f : 0.03f, dt);
            for (int l = 0; l < levels; l++)
            {
                bool open = inOpen && l == goal;
                Open(l, open, open && step != Step.OpenIn, dt);
            }
            Place();
        }

        // ---------- Modelo ----------

        /// <summary>Coluna com duas calhas, travessas, base com amortecedores e o motor no topo.</summary>
        void BuildMast()
        {
            var k = new Kit();
            float top = shaftY - 0.14f;
            foreach (int s in Sides)
            {
                // Calha em U, aberta para dentro: é nela que correm as rodas da mesa.
                k.Box(new Vector3(ColumnX, top * 0.5f, s * 0.37f), new Vector3(0.112f, top, 0.012f), Pal.Blue);
                foreach (int f in Sides) k.Box(new Vector3(ColumnX + f * 0.05f, top * 0.5f, s * 0.344f), new Vector3(0.012f, top, 0.04f), Pal.Blue);
                k.Box(new Vector3(ColumnX, 0.012f, s * 0.37f), new Vector3(0.24f, 0.024f, 0.2f), Pal.SteelDark, 0.006f);
                foreach (int x in Sides) foreach (int b in Sides) k.Cyl(new Vector3(ColumnX + x * 0.09f, 0.024f, s * 0.37f + b * 0.07f), 0.014f, 0.014f, 0.016f, 6, Pal.SteelLight);
                // Guias do contrapeso.
                k.Cyl(new Vector3(WeightX, 0.02f, s * 0.24f), 0.012f, 0.012f, top - 0.02f, 8, Pal.SteelLight);
                k.Box(new Vector3(WeightX, 0.01f, s * 0.24f), new Vector3(0.1f, 0.02f, 0.1f), Pal.SteelDark);
                // Amortecedores onde a mesa encosta se descer de mais.
                k.Box(new Vector3(0.28f, 0.01f, s * 0.3f), new Vector3(0.14f, 0.02f, 0.14f), Pal.SteelDark);
                k.Cyl(new Vector3(0.28f, 0.02f, s * 0.3f), 0.028f, 0.028f, 0.12f, 10, Pal.SteelLight);
                k.Cyl(new Vector3(0.28f, 0.14f, s * 0.3f), 0.045f, 0.04f, 0.07f, 10, Pal.Rubber);
            }
            // Travessas e diagonais atrás das calhas.
            int bays = Mathf.Max(2, Mathf.RoundToInt(top / (LevelHeight * 0.5f)));
            float bay = (top - 0.2f) / bays;
            for (int i = 0; i <= bays; i++) k.Box(new Vector3(ColumnX - 0.068f, 0.1f + i * bay, 0), new Vector3(0.024f, 0.06f, 0.76f), Pal.Blue, 0.004f);
            for (int i = 0; i < bays; i++)
            {
                int d = i % 2 == 0 ? 1 : -1;
                k.Rod(new Vector3(ColumnX - 0.068f, 0.12f + i * bay, -d * 0.36f), new Vector3(ColumnX - 0.068f, 0.08f + (i + 1) * bay, d * 0.36f), 0.011f, 6, Pal.SteelLight);
            }

            // Cabeça: duas vigas sobre as calhas com os apoios do veio. Ao meio fica aberto, para as correntes passarem.
            foreach (int s in Sides)
            {
                k.Box(new Vector3(Mid, top + 0.03f, s * 0.34f), new Vector3(0.46f, 0.06f, 0.1f), Pal.Blue, 0.006f);
                k.Box(new Vector3(Mid, top + 0.095f, s * 0.34f), new Vector3(0.13f, 0.09f, 0.06f), Pal.SteelDark, 0.008f);
                k.Rod(new Vector3(Mid, shaftY, s * 0.3f), new Vector3(Mid, shaftY, s * 0.385f), 0.05f, 12, Pal.SteelDark);
            }
            // Travessa por baixo, que segura o redutor e o motor com travão.
            k.Box(new Vector3(Mid, top - 0.03f, 0), new Vector3(0.09f, 0.06f, 0.6f), Pal.Blue, 0.006f);
            k.Box(new Vector3(Mid, top + 0.022f, 0), new Vector3(0.15f, 0.046f, 0.15f), Pal.SteelDark);
            k.Box(new Vector3(Mid, shaftY, 0), new Vector3(0.2f, 0.19f, 0.2f), Pal.Teal, 0.02f);
            k.Cyl(new Vector3(Mid, shaftY + 0.095f, 0), 0.095f, 0.095f, 0.02f, 16, Pal.SteelLight);
            k.Cyl(new Vector3(Mid, shaftY + 0.115f, 0), 0.078f, 0.078f, 0.24f, 16, Pal.Teal);
            for (int i = 0; i < 5; i++) k.Cyl(new Vector3(Mid, shaftY + 0.135f + i * 0.042f, 0), 0.088f, 0.088f, 0.012f, 16, Pal.Teal);
            k.Cyl(new Vector3(Mid, shaftY + 0.355f, 0), 0.084f, 0.07f, 0.07f, 16, Pal.Charcoal);
            k.Box(new Vector3(Mid + 0.1f, shaftY + 0.23f, 0), new Vector3(0.05f, 0.09f, 0.08f), Pal.Charcoal, 0.008f);

            // Quadro elétrico preso à coluna, e o cabo que sobe até ao motor.
            k.Box(new Vector3(ColumnX - 0.06f, 1.35f, 0.45f), new Vector3(0.3f, 0.46f, 0.12f), Pal.Cream, 0.01f);
            k.Box(new Vector3(ColumnX + 0.095f, 1.35f, 0.45f), new Vector3(0.012f, 0.4f, 0.09f), Pal.SteelLight, 0.004f);
            k.Box(new Vector3(ColumnX + 0.103f, 1.47f, 0.45f), new Vector3(0.006f, 0.02f, 0.02f), Pal.GlowGreen);
            k.Cyl(new Vector3(ColumnX - 0.06f, 1.58f, 0.4f), 0.01f, 0.01f, top - 1.58f, 6, Pal.Rubber);
            k.Build("Coluna", root);
        }

        /// <summary>O que cada nível tem: batente à entrada, sensor, semáforo, número, guardas e fixação da coluna ao piso.</summary>
        void BuildLevel(int l)
        {
            float y = l * LevelHeight;
            var k = new Kit();
            foreach (int s in Sides)
            {
                if (l > 0) k.Box(new Vector3(ColumnX, y - 0.1f, s * 0.44f), new Vector3(0.07f, 0.07f, 0.13f), Pal.SteelDark, 0.006f);
                // Guarda do lado de fora do poço. O poste da entrada é o da placa.
                if (s < 0) continue;
                k.Cyl(new Vector3(0.56f, y, s * 0.5f), 0.018f, 0.018f, 1.07f, 8, Pal.Yellow);
                k.Box(new Vector3(0.56f, y + 0.01f, s * 0.5f), new Vector3(0.1f, 0.02f, 0.1f), Pal.SteelDark);
            }
            foreach (float h in new[] { 0.2f, 1.05f }) k.Rod(new Vector3(0.56f, y + h, -0.5f), new Vector3(0.56f, y + h, 0.5f), 0.016f, 8, Pal.Yellow);
            k.Box(new Vector3(0.56f, y + 0.06f, 0), new Vector3(0.01f, 0.1f, 0.98f), Pal.Yellow);
            Sign(k, l, -0.5f);
            Gate(k, l, -0.5f, -0.5f);
            k.Build("Nível " + (l + 1), root);
        }

        /// <summary>Veio com duas rodas dentadas, por onde passam as correntes.</summary>
        Transform BuildWheels()
        {
            const int links = 14;
            var k = new Kit();
            k.Rod(new Vector3(0, 0, -0.38f), new Vector3(0, 0, 0.38f), 0.022f, 10, Pal.SteelLight);
            foreach (int s in Sides)
            {
                k.Rod(new Vector3(0, 0, s * 0.2f - 0.01f), new Vector3(0, 0, s * 0.2f + 0.01f), Wheel - 0.012f, 20, Pal.Steel);
                k.Rod(new Vector3(0, 0, s * 0.2f - 0.022f), new Vector3(0, 0, s * 0.2f + 0.022f), 0.045f, 12, Pal.SteelDark);
                for (int i = 0; i < links; i++)
                {
                    var q = Quaternion.Euler(0, 0, i * 360f / links);
                    k.At(new Vector3(0, 0, s * 0.2f) + q * new Vector3(Wheel, 0, 0), q)
                        .Box(Vector3.zero, i % 2 == 0 ? new Vector3(0.012f, 0.04f, 0.028f) : new Vector3(0.02f, 0.04f, 0.014f), Pal.SteelDark).Reset();
                }
            }
            var t = k.Build("Veio", root).transform;
            t.localPosition = new Vector3(Mid, shaftY, 0);
            return t;
        }

        /// <summary>Contrapeso: pesa o mesmo que a mesa, por isso o motor só puxa a peça.</summary>
        Transform BuildWeight()
        {
            var k = new Kit();
            foreach (int s in Sides)
            {
                k.Box(new Vector3(0, 0, s * 0.205f), new Vector3(0.1f, 0.56f, 0.02f), Pal.Yellow, 0.004f);
                foreach (int u in Sides) k.Box(new Vector3(0, u * 0.24f, s * 0.232f), new Vector3(0.05f, 0.05f, 0.045f), Pal.Charcoal, 0.005f);
            }
            for (int i = 0; i < 6; i++) k.Box(new Vector3(0, -0.225f + i * 0.082f, 0), new Vector3(0.11f, 0.076f, 0.38f), Pal.SteelDark, 0.006f);
            k.Box(new Vector3(0, 0.27f, 0), new Vector3(0.1f, 0.024f, 0.43f), Pal.Yellow, 0.004f);
            return k.Build("Contrapeso", root).transform;
        }

        /// <summary>Mesa de rolos em consola, com a armação que corre na coluna. A origem fica ao nível do topo dos rolos.</summary>
        Transform BuildTable(out Transform near, out Transform far)
        {
            var t = new GameObject("Mesa").transform;
            t.SetParent(root, false);
            var k = new Kit();
            foreach (int s in Sides)
            {
                // Armação de trás, rodas-guia dentro das calhas e olhais das correntes.
                k.Box(new Vector3(-0.53f, 0.13f, s * 0.25f), new Vector3(0.05f, 1.08f, 0.06f), Pal.Yellow, 0.008f);
                foreach (float y in new[] { -0.3f, 0.6f })
                {
                    k.Box(new Vector3(-0.575f, y, s * 0.292f), new Vector3(0.13f, 0.12f, 0.024f), Pal.Yellow, 0.005f);
                    k.Rod(new Vector3(ColumnX, y, s * 0.3f), new Vector3(ColumnX, y, s * 0.36f), 0.041f, 14, Pal.SteelLight);
                }
                k.Box(new Vector3(-0.585f, 0.63f, s * 0.2f), new Vector3(0.1f, 0.05f, 0.045f), Pal.SteelDark, 0.006f);
                // Braços por baixo dos rolos e escoras.
                k.Box(new Vector3(-0.07f, -0.15f, s * 0.3f), new Vector3(0.95f, 0.078f, 0.045f), Pal.Yellow, 0.008f);
                k.Rod(new Vector3(-0.53f, -0.37f, s * 0.3f), new Vector3(0.14f, -0.18f, s * 0.3f), 0.015f, 8, Pal.SteelLight);
                // Calhas dos rolos, guias da peça e as corrediças dos batentes nas pontas.
                k.Box(new Vector3(s * 0.432f, -0.055f, 0), new Vector3(0.024f, 0.11f, 0.9f), Pal.Yellow, 0.004f);
                k.Rod(new Vector3(s * 0.445f, 0.1f, -0.44f), new Vector3(s * 0.445f, 0.1f, 0.44f), 0.011f, 8, Pal.SteelLight);
                foreach (int e in Sides)
                {
                    k.Box(new Vector3(s * 0.445f, 0.045f, e * 0.36f), new Vector3(0.014f, 0.11f, 0.02f), Pal.SteelLight);
                    k.Box(new Vector3(s * 0.385f, -0.06f, e * 0.458f), new Vector3(0.1f, 0.1f, 0.024f), Pal.Yellow, 0.004f);
                }
            }
            foreach (float y in new[] { -0.37f, 0.12f, 0.64f }) k.Box(new Vector3(-0.53f, y, 0), new Vector3(0.044f, 0.055f, 0.5f), Pal.Yellow, 0.006f);
            foreach (int s in Sides) k.Rod(new Vector3(-0.53f, 0.14f, -s * 0.22f), new Vector3(-0.53f, 0.62f, s * 0.22f), 0.009f, 6, Pal.SteelLight);
            // Motor dos rolos e resguardo da corrente que os liga.
            k.Box(new Vector3(0.458f, -0.05f, 0), new Vector3(0.028f, 0.07f, 0.82f), Pal.Charcoal, 0.008f);
            k.Rod(new Vector3(-0.12f, -0.175f, 0), new Vector3(0.14f, -0.175f, 0), 0.05f, 12, Pal.Teal);
            k.Box(new Vector3(0.2f, -0.17f, 0), new Vector3(0.12f, 0.11f, 0.12f), Pal.Teal, 0.01f);
            foreach (int s in Sides) k.Box(new Vector3(0.02f, -0.125f, s * 0.14f), new Vector3(0.05f, 0.02f, 0.3f), Pal.SteelDark);
            k.Build("Armação", t);

            var roller = Conveyor.Roller(0.405f, R, R);
            foreach (float at in new[] { -0.39f, -0.195f, 0, 0.195f, 0.39f })
            {
                var r = Kit.Show("Rolo", t, roller.mesh, roller.mats).transform;
                r.localPosition = new Vector3(0, -R, at);
                rollers.Add(r);
            }

            near = Stop(t, -1);
            far = Stop(t, 1);
            return t;
        }

        /// <summary>Batente da mesa: em cima não deixa a peça rolar para fora enquanto o elevador anda.</summary>
        static Transform Stop(Transform table, int s)
        {
            var t = new Kit().Box(Vector3.zero, new Vector3(0.66f, 0.1f, 0.012f), Pal.Red, 0.003f).Build("Batente da mesa", table).transform;
            t.localPosition = new Vector3(0, 0.03f, s * 0.458f);
            return t;
        }

        /// <summary>
        /// Par de correntes que desce do veio até um ponto que sobe e desce. Os elos estão todos feitos e só se
        /// desenham os que cabem; andam agarrados ao ponto de baixo, por isso vê-se a corrente a passar.
        /// </summary>
        sealed class Chain
        {
            const float Pitch = 0.045f;
            /// <summary>Índices de um elo: duas caixas, uma de cada lado.</summary>
            const int PerLink = 72;
            readonly Mesh mesh;
            readonly Transform t;
            readonly float x, top;
            readonly int links;
            int shown = -1;

            public Chain(Transform parent, float x, float top, float longest)
            {
                this.x = x;
                this.top = top;
                links = Mathf.CeilToInt(longest / Pitch) + 3;
                var k = new Kit();
                for (int i = 0; i < links; i++)
                    foreach (int s in Sides)
                        k.Box(new Vector3(0, -(i + 0.5f) * Pitch, s * 0.2f), i % 2 == 0 ? new Vector3(0.012f, Pitch, 0.028f) : new Vector3(0.02f, Pitch, 0.014f), Pal.SteelDark);
                mesh = k.ToMesh("Corrente", out var mats);
                t = Kit.Show("Corrente", parent, mesh, mats).transform;
            }

            public void Reach(float bottom)
            {
                // Um número inteiro de pares de elos, para o desenho não saltar.
                int n = Mathf.Clamp(Mathf.RoundToInt((top - bottom) / (2 * Pitch)) * 2, 2, links);
                t.localPosition = new Vector3(x, bottom + n * Pitch, 0);
                if (n == shown) return;
                shown = n;
                mesh.SetSubMesh(0, new SubMeshDescriptor(0, n * PerLink) { bounds = mesh.bounds, firstVertex = 0, vertexCount = mesh.vertexCount },
                    MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            }
        }
    }
}
