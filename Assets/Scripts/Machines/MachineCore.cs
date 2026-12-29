using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    public interface IMachineHost
    {
        /// <summary>Tenta garantir lugar para a peça à saída (0 = frente, 1 = lado).</summary>
        bool TryReserveOut(int slot, PartItem item);
        void PushOut(int slot, PartItem item);
        /// <summary>Só na cabine de pintura: há tinta para pintar a peça que chegou? Fora da fábrica há sempre.</summary>
        bool HasPaint => true;
        /// <summary>Gasta estes litros de tinta.</summary>
        void UsePaint(float litres) { }
        /// <summary>Porque é que o braço não chega para juntar estas duas peças, ou null.</summary>
        string TooFar(PartShape one, PartShape two) => null;
    }

    /// <summary>
    /// A máquina em si: corpo, ferramentas e o ciclo de trabalho.
    /// É a mesma na fábrica e no teste da Oficina.
    /// </summary>
    public sealed class MachineCore
    {
        const float S = PartItem.Scale;
        /// <summary>A mesma velocidade dos tapetes.</summary>
        const float Feed = 1.6f;
        /// <summary>Do meio da célula à borda.</summary>
        const float Edge = 0.5f;

        sealed class Outgoing
        {
            public PartItem item;
            public Vector3 from;
            public float dist, length;
            /// <summary>Onde a peça foi posta da última vez.</summary>
            public Vector3? held;
            public bool reserved;
            /// <summary>Só ao abrir o jogo: já tinha lugar no que vem a seguir.</summary>
            public bool due;
        }

        public MachineBlueprint bp { get; private set; }
        public readonly GameObject root;
        readonly IMachineHost host;
        readonly List<ToolVisual> tools = new List<ToolVisual>();
        readonly Outgoing[] slots = { new Outgoing(), new Outgoing() };
        readonly GameObject[] lamps = new GameObject[3];
        /// <summary>Só na cabine de pintura: a caixa, a pistola e as cortinas.</summary>
        readonly Booth booth;
        /// <summary>Só nas máquinas de vidro: a mesa, os dois braços e as saídas.</summary>
        readonly GlassCell glass;
        /// <summary>Um forno não tem braço.</summary>
        readonly RobotArm arm;
        /// <summary>Segundos que o braço demora a recolher, e há quanto tempo está a fazê-lo.</summary>
        const float RestTime = 0.45f;
        float resting = RestTime;
        int shown;

        /// <summary>Só nas máquinas de juntar: o trabalho com as duas peças.</summary>
        readonly Assembly assembly;
        /// <summary>Peça 2 à espera na mesa do lado, e a que o braço já leva na mão.</summary>
        PartItem second, carried;
        Vector3 secondFrom, secondShift;
        float secondT;
        JointResult joint;

        PartItem main;
        PartShape before;
        StepResult result;
        Vector3 settleFrom, entryShift;
        /// <summary>Saída por onde vai a sobra deste corte, ou -1.</summary>
        int offcutSlot = -1;
        int step;
        float t;
        bool swapped, entering;
        /// <summary>A peça a perder material enquanto a fresa passa.</summary>
        Mill.Live live;
        /// <summary>Com mais momentos do corte, para se poder ver devagar.</summary>
        public bool fine;
        public bool Blocked { get; private set; }
        /// <summary>Só na cabine de pintura: tem uma peça debaixo da pistola à espera de tinta.</summary>
        public bool Dry { get; private set; }
        public int Processed { get; private set; }
        /// <summary>À espera da peça 2.</summary>
        public bool Waiting { get; private set; }
        /// <summary>A peça 2 já chegou, mas falta a 1.</summary>
        public bool WaitingFirst => assembly != null && main == null && second != null && carried == null && slots[0].item == null;
        /// <summary>Porque foi a última peça 2 para a sucata, ou null se tudo encaixa.</summary>
        public string Problem { get; private set; }
        /// <summary>Com que começa Skipped quando a peça foi trabalhada mas ficou estragada.</summary>
        internal const string Cracking = "A chapa racha: ";
        /// <summary>Porque é que a última peça passou sem ser trabalhada, ou null.</summary>
        public string Skipped { get; private set; }
        /// <summary>Só nas de juntar: porque é que o braço não chega às peças que lá estão, ou null.</summary>
        public string Far { get; private set; }
        /// <summary>A parte da velocidade que o braço tem. Gasto, trabalha mais devagar. O tapete da máquina anda sempre igual.</summary>
        internal float Pace = 1;

        // ---------- Manutenção ----------

        internal RobotArm Arm => arm;
        /// <summary>As peças que estão agora na máquina.</summary>
        internal IEnumerable<PartItem> Inside { get { foreach (var p in new[] { main, second, carried, slots[0].item, slots[1].item, sand, stock }) if (p != null) yield return p; } }
        /// <summary>O braço não está a trabalhar nem segura nada.</summary>
        bool Parked => !entering && carried == null && (AloneFirst != null || (main == null || step >= bp.steps.Count) && resting >= RestTime);
        /// <summary>Acaba já a peça que tem nas mãos, para o braço ficar livre.</summary>
        internal void Settle() { for (int i = 0; i < 4000 && !Parked; i++) Tick(0.02f); }
        /// <summary>Leva o braço, aos poucos, para onde se faz a manutenção. Antes chama-se Arm.Mark.</summary>
        internal void Park(float k) => arm.Serving(() => { if (assembly != null) assembly.Rest(k); else if (tools.Count > 0) tools[shown].Serve(arm, k); });
        /// <summary>O braço volta ao sítio dele.</summary>
        internal void Unpark()
        {
            arm.Mark();
            if (AloneFirst != null) assembly.Rest(1); else resting = 0;
        }

        /// <summary>Monta ou tira a extensão do braço.</summary>
        public void Extend(bool on) => arm?.Extend(on);

        // ---------- Forno de passar ----------

        /// <summary>A areia entra por trás enquanto a peça de antes ainda se faz: uma caixa a entrar ou já despejada, além da que está no molde.</summary>
        readonly bool through;
        /// <summary>A caixa que vem no tapete, a que está a entrar, a que já se despejou, e a peça que saiu mas ainda está debaixo da porta.</summary>
        PartItem nearing, sand, stock, left;
        Vector3 sandShift;
        float sandAt, hatch, gate, rolled, leftZ;
        /// <summary>O molde começa logo a fechar: a areia já lá está em cima.</summary>
        internal const float Warm = 0.15f;
        /// <summary>A porta já tem de estar em cima quando a peça sai.</summary>
        const float Opening = 0.78f;

        /// <summary>Uma caixa de areia tem lugar marcado, ou já não vem (null).</summary>
        internal void Expect(PartItem item) { if (through) nearing = item; }

        static float Deep(PartItem p) => p.Shape.size.z * 0.5f * S;

        /// <summary>As abas, a caixa de areia, a porta e a peça que sai. Devolve quanto a peça que já saiu andou no tapete.</summary>
        float TickKiln(float dt)
        {
            var oven = tools[0].oven;
            float open = 0, went = 0;
            // As abas afastam-se à medida que a caixa chega, e fecham-se atrás dela.
            if (nearing != null && nearing.t) hatch = Mathf.Max(hatch, open = Mathf.InverseLerp(0.3f, 0.05f, RealKiln.FlapX - root.transform.InverseTransformPoint(nearing.t.position).z - Deep(nearing)));
            if (sand != null)
            {
                float was = sandAt;
                sandAt = Mathf.Min(RealKiln.SandIn, sandAt + dt * Feed);
                rolled += sandAt - was;
                float far = Mathf.InverseLerp(RealKiln.SandIn, -Edge * 3, sandAt);
                sand.t.localPosition = new Vector3(0, RealKiln.SandHigh(sandAt + Deep(sand)) + sand.HalfHeight, sandAt) + sandShift * Mathf.SmoothStep(0, 1, far);
                sand.t.localRotation = Quaternion.identity;
                if (sandAt < RealKiln.SandIn) open = 1;
                else if (hatch <= 0)
                {
                    (stock, sand) = (sand, null);
                    stock.t.gameObject.SetActive(false);
                    oven.Lift();
                }
            }
            hatch = Mathf.MoveTowards(hatch, open, dt / 0.2f);
            bool still = false;
            if (left != null)
            {
                if (!left.t) left = null;
                else
                {
                    float z = root.transform.InverseTransformPoint(left.t.position).z;
                    went = Mathf.Max(0, z - leftZ);
                    still = went < 1e-5f;
                    leftZ = z;
                    if (z - Deep(left) > 0.48f) left = null;
                }
            }
            if (main == null && stock != null && slots[0].item == null)
            {
                // Enquanto a peça de antes não passar a porta, nem o molde desce nem a porta fecha.
                if (left != null) Blocked |= still;
                else
                {
                    (main, stock) = (stock, null);
                    main.t.localPosition = ToolVisual.Center(main.Shape);
                    BeginStep(0);
                    t = Warm;
                }
            }
            bool wide = main != null && swapped && t >= Opening || main != null && step >= bp.steps.Count || slots[0].item != null || left != null;
            gate = Mathf.MoveTowards(gate, wide ? 1 : 0, dt / 0.45f);
            bool full = main != null && step == 0 && !swapped;
            oven.Sync(hatch, gate, rolled, (stock != null ? 1 : 0) + (full ? 1 : 0), (stock != null ? 1 : 0) + (full ? 1 - Mathf.InverseLerp(0.33f, 0.49f, t) : 0));
            return went;
        }

        /// <summary>Para os ensaios.</summary>
        internal (PartItem nearing, PartItem sand, PartItem[] glass, float hatch, float gate, PartItem stock) KilnState => (nearing, sand, new[] { swapped ? main : null, slots[0].item, left }, hatch, gate, stock);
        internal Oven Oven => tools.Count > 0 ? tools[0].oven : null;

        public MachineCore(MachineBlueprint bp, Transform parent, IMachineHost host)
        {
            this.bp = bp;
            through = bp.IsThrough;
            this.host = host;
            root = MachineModel.Body(bp, parent);
            treads = RealTread.Of(root.transform);
            for (int i = 0; i < 3; i++) lamps[i] = MachineModel.Lamp(bp, root.transform, i);
            arm = RobotArm.For(bp, root.transform);
            if (bp.IsBooth) booth = new Booth(bp, root.transform, arm);
            else if (bp.IsGlass) glass = new GlassCell(bp, root.transform, host);
            else if (bp.IsAssembler) { assembly = new Assembly(bp.steps[0], root.transform, arm); assembly.Rest(1); }
            else foreach (var s in bp.steps) tools.Add(new ToolVisual(s, root.transform, bp.rawOf));
            foreach (var tv in tools) tv.Keep(root.transform, tools);
            ShowTool(0);
            if (tools.Count > 0) tools[0].Rest(arm, 1);
            SetLamp(0);
            if (arm != null && booth == null && assembly == null) arm.CatchUp = CatchUp;
            Crowd.Pack(root.transform);
        }

        /// <summary>Não se mexeu porque ninguém via.</summary>
        bool stale;
        void CatchUp()
        {
            if (!stale) return;
            stale = false;
            // Uma só vez por imagem, por muitos passos que o jogo tenha dado.
            using var _ = arm.Now();
            if (main != null && !entering && step < bp.steps.Count) TickStep(0); else TickRest(0);
        }

        /// <summary>As mangueiras só se fazem quando alguém as vê: para uma fotografia têm de estar já prontas.</summary>
        public void Dress() { arm?.Dress(); glass?.Dress(); }

        public bool HasRoom => glass != null ? glass.HasRoom : through ? sand == null && stock == null : main == null && (slots[0].item == null || slots[0].reserved);
        public bool HasRoomSecond => assembly != null && second == null;
        /// <summary>A peça 1 que espera pela 2, e a 2 que espera pela 1.</summary>
        public PartItem AloneFirst => assembly != null && main != null && carried == null && step == 0 && t0 ? main : null;
        public PartItem AloneSecond => main == null || carried != null || step > 0 ? second : null;
        /// <summary>O braço ainda não pegou em nada: a peça 1 pode ter chegado, mas falta-lhe a outra.</summary>
        bool t0 => entering || t == 0;
        /// <summary>Não há nenhum trabalho a meio, só peças à espera.</summary>
        public bool Idle => glass != null ? glass.Empty : slots[0].item == null && slots[1].item == null && carried == null && sand == null && stock == null && (main == null || AloneFirst != null);

        /// <summary>Passa as peças que estão à espera para a máquina refeita, no mesmo sítio.</summary>
        public void HandOver(MachineCore to)
        {
            if (main != null)
            {
                to.main = main;
                main.t.SetParent(to.root.transform, true);
                main.t.localPosition = ToolVisual.Center(main.Shape);
                main.t.localRotation = Quaternion.identity;
                to.BeginStep(0);
            }
            if (second != null)
            {
                to.second = second;
                second.t.SetParent(to.root.transform, true);
                to.secondT = 1;
                to.PlaceSecond();
            }
            main = second = null;
        }

        public bool Empty => glass != null ? glass.Empty : main == null && second == null && carried == null && slots[0].item == null && slots[1].item == null && sand == null && stock == null;

        int lit = -1;
        void SetLamp(int on)
        {
            if (lit == on) return;
            lit = on;
            for (int i = 0; i < 3; i++) if (lamps[i].activeSelf != (i == on)) lamps[i].SetActive(i == on);
        }

        /// <summary>O braço só leva uma ponta de cada vez: a do passo atual.</summary>
        void ShowTool(int active)
        {
            shown = active;
            for (int i = 0; i < tools.Count; i++) tools[i].root.SetActive(i == active);
        }

        void TickRest(float dt)
        {
            if (resting >= RestTime) return;
            resting += dt;
            assembly?.Rest(resting >= RestTime ? 1 : Mathf.SmoothStep(0, 1, resting / RestTime) * 0.999f);
            if (tools.Count == 0) return;
            if (resting < RestTime && arm != null && arm.Later) { stale = true; return; }
            tools[shown].Rest(arm, Mathf.SmoothStep(0, 1, resting / RestTime));
            if (resting < RestTime || shown == 0) return;
            // Já recolhido, troca para a ponta do primeiro passo.
            ShowTool(0);
            tools[0].Rest(arm, 1);
        }

        /// <summary>A última peça que chegou a cada entrada, e a última que saiu de cada passo: 0 é a que a máquina faz, e n a sobra do passo n.</summary>
        internal readonly PartShape[] came = new PartShape[2];
        internal readonly SortedDictionary<int, PartShape> made = new SortedDictionary<int, PartShape>();

        public void Receive(PartItem item)
        {
            came[0] = item.Shape;
            if (glass != null) { glass.Receive(item); return; }
            if (through)
            {
                (nearing, sand, sandAt, hatch) = (null, item, -Edge * 3, 1);
                item.t.SetParent(root.transform, true);
                item.t.localScale = Vector3.one * S;
                sandShift = root.transform.InverseTransformVector(item.offset);
                item.offset = Vector3.zero;
                return;
            }
            main = item;
            item.t.SetParent(root.transform, true);
            item.t.localScale = Vector3.one * S;
            entryShift = root.transform.InverseTransformVector(item.offset);
            item.offset = Vector3.zero;
            entering = true;
            t = 0;
            step = 0;
        }

        /// <param name="turns">0 se vem de trás, como a peça 1; 1 se vem do lado de fora.</param>
        public void ReceiveSecond(PartItem item, int turns)
        {
            second = item;
            item.t.SetParent(root.transform, true);
            item.t.localScale = Vector3.one * S;
            secondShift = root.transform.InverseTransformVector(item.offset);
            item.offset = Vector3.zero;
            // Vinda do lado, a peça anda noutra direção: no mundo fica igual.
            if (turns != 0) item.SetShape(Processor.QuarterTurn(item.Shape, turns));
            came[1] = item.Shape;
            item.t.localRotation = Quaternion.identity;
            secondFrom = (turns == 0 ? Vector3.back : Vector3.left) * Edge;
            secondT = 0;
            PlaceSecond();
        }

        bool SecondReady => second != null && secondT >= 1;

        void PlaceSecond()
        {
            float far = 1 - secondT;
            second.t.localPosition = ToolVisual.Center(second.Shape) + new Vector3(Assembly.Station.x, 0, 0) + secondFrom * far + secondShift * Mathf.SmoothStep(0, 1, far);
        }

        /// <summary>Juntar: espera pelas duas peças, verifica o encaixe e faz os movimentos do braço.</summary>
        void TickJoin(float dt)
        {
            if (t == 0)
            {
                if (!SecondReady) { Waiting = true; return; }
                joint = Joint.MakeCached(main.Shape, second.Shape, bp.steps[0]);
                Problem = joint.problem;
                // O braço não chega: as duas ficam à espera de uma extensão.
                if ((Far = joint.Ok ? host?.TooFar(main.Shape, second.Shape) : null) != null) { Blocked = true; return; }
                assembly.Begin(main, second, joint);
                t = 1;
            }
            bool done = assembly.Advance(dt);
            if (assembly.Lifted && carried == null) { carried = second; second = null; }
            Blocked |= assembly.Refusing;
            if (!done) return;
            if (assembly.Refusing) carried = null;
            else
            {
                carried.Destroy();
                carried = null;
                main.SetShape(joint.main);
                main.t.localPosition = ToolVisual.Center(joint.main);
                if (bp.steps[0].fixing != Fixing.Encaixe) main.Mark(joint.Marks(bp.steps[0], out var mats), mats);
            }
            assembly.Reset();
            BeginStep(1);
        }

        /// <summary>As telas de lâminas: a da mesa e, numa montagem, a da peça 2. Andam com a peça que têm em cima.</summary>
        readonly RealTread[] treads;
        struct Ride { public PartItem item; public Vector3 at; }
        Ride onMain, onOut, onSecond;

        /// <summary>Quanto esta peça deslizou para a frente desde a última vez, sem o braço a levantar.</summary>
        static float Slid(ref Ride r, PartItem item)
        {
            if (item == null || !item.t) { r.item = null; return 0; }
            var p = item.t.localPosition;
            var d = p - r.at;
            bool same = r.item == item;
            (r.item, r.at) = (item, p);
            return same && Mathf.Abs(d.y) < 1e-4f && Mathf.Abs(d.x) < 1e-4f && d.z > 0 && d.z < 0.3f ? d.z : 0;
        }

        public void Tick(float dt)
        {
            Work(dt);
            if (treads.Length == 0) return;
            treads[0].Advance(Mathf.Max(Slid(ref onMain, main), Slid(ref onOut, slots[0].item)));
            if (treads.Length > 1) treads[1].Advance(Slid(ref onSecond, second));
        }

        void Work(float dt)
        {
            Blocked = Waiting = Dry = false;
            if (booth != null) { TickBooth(dt); return; }
            if (glass != null)
            {
                glass.Tick(dt);
                (Blocked, Processed, Skipped) = (glass.Blocked, glass.Processed, glass.Skipped);
                SetLamp(Blocked ? 2 : glass.Empty ? 0 : 1);
                return;
            }
            if (second != null && secondT < 1)
            {
                secondT = Mathf.Min(1, secondT + dt * Feed / Edge);
                PlaceSecond();
            }
            var leaving = slots[0].item;
            float moved = leaving != null ? -slots[0].dist : 0;
            TickSlot(0, dt);
            TickSlot(1, dt);
            if (leaving != null) moved += Mathf.Min(slots[0].dist, slots[0].length);
            if (through) moved = Mathf.Max(moved, TickKiln(dt));
            if (main != null)
            {
                if (entering)
                {
                    t += dt * Feed;
                    float z = Mathf.Min(0, -Edge + t);
                    main.t.localPosition = ToolVisual.Center(main.Shape) + Vector3.forward * z + entryShift * Mathf.SmoothStep(0, 1, -z / Edge);
                    main.t.localRotation = Quaternion.identity;
                    if (z >= 0) { entering = false; BeginStep(0); }
                }
                else TickStep(dt * Pace);
            }
            if (main == null || entering || step >= bp.steps.Count) TickRest(dt * Pace);
            if (tools.Count > 0 && tools[0].oven != null && bp.IsFurnace)
            {
                bool raw = main != null && main.Shape.substance == Substance.Areia, wrong = main != null && !raw && main.Shape.substance != Substance.Vidro;
                tools[0].oven.Tick(dt, Mathf.Max(moved, entering ? dt * Feed : 0), entering && raw ? Mathf.Clamp01(t / Edge) : 0, wrong ? main.Shape.size.y * S : 0);
            }
            SetLamp(Blocked ? 2 : main != null && !Waiting ? 1 : 0);
        }

        /// <summary>
        /// Cabine de pintura: o transportador leva a peça para debaixo da pistola, espera que o braço a pinte e leva-a para a
        /// saída. O braço recolhe enquanto ela sai, e a seguinte já pode entrar.
        /// </summary>
        /// <summary>A tinta desta peça já saiu da bomba. Vai no ficheiro, para uma pintura a meio não se pagar outra vez ao abrir.</summary>
        bool inked;

        void TickBooth(float dt)
        {
            var o = slots[0];
            var leaving = o.item;
            float moved = o.dist;
            TickSlot(0, dt);
            moved = leaving == null ? 0 : Mathf.Max(0, Mathf.Min(o.dist, o.length) - moved);
            if (leaving != null && o.item == null) booth.Leave(leaving);
            if (main != null && entering)
            {
                float left = Booth.Spot + Edge - t, go = Mathf.Min(left, Mathf.Min(Feed, 0.15f + Mathf.Sqrt(left * 6)) * dt);
                t += go;
                moved = Mathf.Max(moved, go);
                main.t.localPosition = ToolVisual.Center(main.Shape) + Vector3.forward * (t - Edge) + entryShift * Mathf.SmoothStep(0, 1, 1 - t / Edge);
                main.t.localRotation = Quaternion.identity;
                if (go >= left && !booth.Busy)
                {
                    result = Processor.ApplyCached(main.Shape, bp.steps[0]);
                    // Uma caixa de areia não se pinta: passa e segue.
                    swapped = result.missed;
                    Dry = !swapped && !inked && !host.HasPaint;
                    entering = Dry;
                    if (!swapped && !Dry)
                    {
                        if (!inked) host.UsePaint(Balance.PaintFor(Processor.PaintedArea(main.Shape, bp.steps[0])));
                        inked = true;
                        booth.Begin(main);
                    }
                }
            }
            if (main != null && !entering)
            {
                if (!swapped && booth.Done)
                {
                    swapped = true;
                    inked = false;
                    booth.Finish();
                    main.SetShape(result.main);
                }
                if (swapped && o.item == null)
                {
                    made[0] = main.Shape;
                    Send(0, main, main.t.localPosition);
                    main = null;
                    Processed++;
                }
            }
            if (main != null) booth.Pass(main);
            if (o.item != null) booth.Pass(o.item);
            booth.Tick(dt, moved);
            SetLamp(Blocked || Dry ? 2 : main != null || booth.Busy ? 1 : 0);
        }

        /// <summary>Só na cabine de pintura: a peça seguinte já sai com a cor nova.</summary>
        public void Recolour(MachineBlueprint to)
        {
            bp = to;
            booth.Recolour(to);
        }

        /// <summary>Só na cabine de pintura: que entradas de tinta estão por usar.</summary>
        internal void Caps(IReadOnlyList<int> inks) => booth?.Caps(inks);

        void BeginStep(int i)
        {
            step = i;
            t = 0;
            swapped = false;
            offcutSlot = -1;
            live?.Leave();
            live = null;
            before = main.Shape;
            if (i == 0) Skipped = null;
            arm?.Mark();
            if (i >= bp.steps.Count) { resting = 0; return; }
            if (assembly != null) return;
            result = Processor.ApplyCached(before, bp.steps[i]);
            if (result.missed && Measures.Tells(bp.steps[i])) Skipped ??= (bp.steps.Count > 1 ? $"No passo {i + 1}, " : "") + Measures.Why(before, bp.steps[i]);
            if (bp.steps[i].type == ToolType.Dobrar && !result.missed && Bending.Measure(before, bp.steps[i]) is var fold && Bending.Cracks(fold)) Skipped ??= Cracking + Bending.CrackText(fold);
            if (bp.steps[i].type is ToolType.Fresa or ToolType.Broca && !result.missed) live = Mill.Live.Take(before, bp.steps[i], fine);
            ShowTool(i);
            // Encaixa já a ponta no braço: o passo pode ter de esperar pela saída.
            tools[i].Pose(before, 0, arm);
        }

        void TickStep(float dt)
        {
            if (step >= bp.steps.Count)
            {
                if (slots[0].item != null || through && gate < 1) return;
                made[0] = main.Shape;
                Send(0, main, main.t.localPosition);
                main = null;
                Processed++;
                return;
            }

            if (assembly != null) { TickJoin(dt); return; }
            var s = bp.steps[step];
            // Um corte espera que a sobra anterior liberte a saída.
            if (t == 0 && s.HasOffcut && !result.missed && s.offcut != Offcut.Lixo
                && slots[s.offcut == Offcut.Saida1 ? 0 : 1].item != null) return;

            // A peça só assenta depois de a sobra sair da célula.
            if (offcutSlot >= 0 && slots[offcutSlot].item != null) return;

            t += dt / Tools.Duration(s, before.substance);
            float u = Mathf.Min(1, t), swap = ToolVisual.SwapAt(s.type);
            // Longe da vista só contam os momentos em que alguma coisa muda; o trabalho acaba à mesma hora.
            if (arm != null && arm.Later && t < 1 && (swapped || u < swap)) { stale = true; return; }
            tools[step].Pose(before, u, arm);
            // As aparas saem da boca do furo enquanto a broca desce.
            if (s.type == ToolType.Broca && !result.missed && arm.Seen && tools[step].Chip(u))
                Fx.Shavings(root.transform.TransformPoint(tools[step].Mouth), root.transform.TransformDirection(tools[step].Outward), s.diameter * 0.5f * S, Mats.ForTag(FaceTag.Cut, before.substance));
            if (s.type == ToolType.Lixa && !result.missed && arm.Seen && tools[step].Rubs(u))
                Fx.Shavings(root.transform.TransformPoint(tools[step].Mouth), root.transform.TransformDirection(tools[step].Outward), Sanding.Pad * S, Mats.WoodSanded);
            if (!swapped)
            {
                if (s.type == ToolType.Dobrar && !result.missed) main.Show(tools[step].Folding(before, u));
                tools[step].DeformPart(main, before, u, out var p, out var q);
                main.t.localPosition = p;
                main.t.localRotation = q;
                if (u >= swap) Swap(s);
                else if (s.Rubs) { if (!result.missed && arm.Seen && tools[step].Sanded(before, u) is PartShape smooth) main.Show(smooth); }
                else if (live?.At(tools[step].Milled(u)) is PartShape now) main.Show(now);
            }
            if (swapped && s.type == ToolType.Torno)
            {
                // No torno os braços pequenos ainda seguram a peça nova: são eles que a pousam.
                tools[step].DeformPart(main, before, u, out var p, out var q);
                main.t.localPosition = p;
                main.t.localRotation = q;
            }
            else if (swapped)
            {
                float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(swap, 1, u));
                main.t.localPosition = Vector3.Lerp(settleFrom, ToolVisual.Center(main.Shape), k);
            }
            if (s.type == ToolType.Molde && !result.missed)
            {
                main.t.localPosition = tools[step].oven.Place(main.Shape, u, swapped);
                if (swapped) main.Tint(hot);
            }
            if (t < 1) return;
            main.t.localPosition = ToolVisual.Center(main.Shape);
            BeginStep(step + 1);
        }

        /// <summary>Do forno sai vidro ainda laranja, que só arrefece no tapete ou no túnel.</summary>
        static readonly Color hot = new Color(1, 0.42f, 0.1f, 0.96f);

        GameObject dust, curls;
        /// <summary>A serradura que cai debaixo da mesa, a partir do primeiro corte em madeira.</summary>
        void Dust(bool lathe)
        {
            if (lathe && !curls)
            {
                // As aparas enroladas do torno, como na imagem aprovada.
                curls = new GameObject("Aparas");
                curls.transform.SetParent(root.transform, false);
                curls.layer = root.layer;
                var c = new Part.Group();
                Part.Get("Aparas", RealTips.Curls).Show(curls.transform, c);
                c.Close(curls);
            }
            if (dust) return;
            dust = new GameObject("Serradura");
            dust.transform.SetParent(root.transform, false);
            dust.layer = root.layer;
            var g = new Part.Group();
            Part.Get("Serradura", RealTips.Sawdust).Show(dust.transform, g);
            g.Close(dust);
        }

        void Swap(ToolStep s)
        {
            swapped = true;
            if (through) main.t.gameObject.SetActive(true);
            bool cuts = !s.Marks && s.type is ToolType.Lamina or ToolType.Broca or ToolType.Torno or ToolType.Fresa;
            Vector3 c = cuts || s.type == ToolType.Dobrar && !result.missed ? main.t.localPosition : ToolVisual.Center(before);
            main.t.localRotation = Quaternion.identity;
            main.t.localScale = Vector3.one * S;
            main.SetShape(result.main);
            // Nos cortes a peça fica onde estava e depois assenta; nos outros já está pousada.
            settleFrom = cuts || s.type == ToolType.Dobrar ? c + result.mainCenter * S : ToolVisual.Center(result.main);
            main.t.localPosition = settleFrom;
            if (result.missed) return;
            if (cuts && before.substance == Substance.Madeira || s.type == ToolType.Lixa) Dust(s.type == ToolType.Torno);
            if (cuts) Fx.Chips(root.transform.TransformPoint(c + Processor.ToolPoint(before, s) * S), Mats.ForTag(FaceTag.Cut, before.substance));
            if (result.offcut == null) return;
            Vector3 at = c + result.offcutCenter * S;
            var off = new PartItem(result.offcut, root.transform) { share = main.share * result.offcut.volume / Mathf.Max(1e-6f, result.main.volume) };
            off.t.localPosition = at;
            if (s.offcut == Offcut.Lixo) Fx.Scrap(off, root.transform.TransformVector(s.Direction + Vector3.up * 0.4f));
            else { made[step + 1] = off.Shape; Send(offcutSlot = s.offcut == Offcut.Saida1 ? 0 : 1, off, at); }
        }

        /// <summary>Onde a peça deixa a máquina pela frente. A cabine de pintura tem duas células de comprimento.</summary>
        float Out => booth != null ? Booth.Exit : Edge;

        void Send(int slot, PartItem item, Vector3 from)
        {
            var o = slots[slot];
            o.item = item;
            o.from = from;
            o.dist = 0;
            o.held = null;
            o.length = slot == 0 ? Out - from.z : Edge - from.x;
            o.reserved = false;
        }

        void TickSlot(int slot, float dt)
        {
            var o = slots[slot];
            if (o.item == null) return;
            o.dist += dt * Feed;
            float wait = Mathf.Max(0, o.length - 0.45f);
            if (!o.reserved && o.dist >= wait)
            {
                o.reserved = host.TryReserveOut(slot, o.item);
                if (!o.reserved) { o.dist = wait; Blocked = true; }
            }
            // Sai a direito; é o tapete que a leva ao meio e a faz descer.
            Vector3 p = o.from + (slot == 0 ? Vector3.forward : Vector3.right) * Mathf.Min(o.dist, o.length);
            // À espera de lugar não sai do sítio.
            if (!Blocked || o.reserved || o.dist != wait || o.held != p) { o.item.t.localPosition = p; o.held = p; }
            if (o.dist < o.length) return;
            var item = o.item;
            o.item = null;
            o.reserved = false;
            Vector3 lane = slot == 0 ? new Vector3(0, ToolVisual.Center(item.Shape).y, Out) : new Vector3(Edge, ToolVisual.Center(item.Shape).y, 0);
            item.offset = root.transform.TransformVector(p - lane);
            // Na saída lateral a peça muda de direção; a forma roda ao contrário e no mundo fica igual.
            if (slot == 1) item.SetShape(Processor.QuarterTurn(item.Shape, -1));
            host.PushOut(slot, item);
            if (through && item.t) (left, leftZ) = (item, Edge);
        }

        // ---------- Gravar ----------

        /// <summary>
        /// As peças que lá estão. A que está a ser trabalhada volta ao princípio do passo em que ia: os que já acabaram não se repetem.
        /// </summary>
        internal void Pack(List<Moving> to)
        {
            if (glass != null) { glass.Pack(to); return; }
            // O braço já leva a peça 2 e chegou outra: para nenhuma se perder, as primeiras gravam-se já juntas.
            bool rush = carried != null && second != null, joins = rush && !assembly.Refusing && joint.main != null;
            if (main != null)
                to.Add(entering ? new Moving { item = main, a = -1, x = t }
                    : booth != null ? new Moving { item = main, a = swapped ? 1 : 0, b = inked ? 1 : 0, at = main.t.localPosition }
                    : joins ? new Moving { item = main, shape = joint.main, a = 1 }
                    : new Moving { item = main, a = swapped ? step + 1 : step });
            if (second != null) to.Add(new Moving { item = second, spot = 1, x = secondT, at = secondFrom });
            else if (carried != null) to.Add(new Moving { item = carried, spot = 1, x = 1 });
            for (int i = 0; i < 2; i++) if (slots[i].item != null) to.Add(new Moving { item = slots[i].item, spot = 2 + i, b = slots[i].reserved ? 1 : 0, x = slots[i].dist, at = slots[i].from });
            if (sand != null) to.Add(new Moving { item = sand, spot = 4, x = sandAt });
            if (stock != null) to.Add(new Moving { item = stock, spot = 5 });
        }

        internal void Unpack(Moving f)
        {
            if (glass != null) { glass.Unpack(f); return; }
            var item = f.item;
            item.t.SetParent(root.transform, true);
            item.t.localScale = Vector3.one * S;
            item.t.localRotation = Quaternion.identity;
            var middle = ToolVisual.Center(item.Shape);
            switch (f.spot)
            {
                case 0:
                    main = item;
                    entryShift = Vector3.zero;
                    if (f.a < 0 || booth != null && f.a == 0)
                    {
                        // Na cabine, a que estava a ser pintada volta a ficar debaixo da pistola, por pintar.
                        inked = f.a == 0 && f.b == 1;
                        (entering, step, t) = (true, 0, f.a < 0 ? f.x : Booth.Spot + Edge);
                        item.t.localPosition = middle + Vector3.forward * (booth != null ? t - Edge : Mathf.Min(0, t - Edge));
                        return;
                    }
                    entering = false;
                    if (booth != null) { swapped = true; item.t.localPosition = f.at; return; }
                    item.t.localPosition = middle;
                    BeginStep(Mathf.Clamp(f.a, 0, bp.steps.Count));
                    if (bp.IsFurnace && step > 0) item.Tint(hot);
                    if (through && step == 0) { t = Warm; item.t.gameObject.SetActive(false); }
                    return;
                case 1:
                    (second, secondFrom, secondT, secondShift) = (item, f.at, Mathf.Clamp01(f.x), Vector3.zero);
                    PlaceSecond();
                    return;
                case 2:
                case 3:
                    var o = slots[f.spot - 2];
                    Send(f.spot - 2, item, f.at);
                    (o.dist, o.due) = (f.x, f.b == 1);
                    item.t.localPosition = f.at + (f.spot == 2 ? Vector3.forward : Vector3.right) * Mathf.Min(o.dist, o.length);
                    return;
                case 4:
                    (sand, sandAt, sandShift) = (item, f.x, Vector3.zero);
                    item.t.localPosition = new Vector3(0, RealKiln.SandHigh(sandAt + Deep(item)) + item.HalfHeight, sandAt);
                    return;
                default:
                    stock = item;
                    item.t.gameObject.SetActive(false);
                    return;
            }
        }

        /// <param name="hold">Volta a marcar lugar para a peça desta saída. Falso se já não há onde.</param>
        internal void Rejoin(System.Func<int, PartItem, bool> hold)
        {
            if (glass != null) { glass.Rejoin(hold); return; }
            for (int i = 0; i < 2; i++) if (slots[i].due) (slots[i].reserved, slots[i].due) = (hold(i, slots[i].item), false);
        }

        /// <summary>Forno de passar: a peça que já está no tapete da saída ainda pode estar debaixo da porta.</summary>
        internal void Adopt(PartItem item)
        {
            float z = root.transform.InverseTransformPoint(item.t.position).z;
            if (z - Deep(item) <= 0.48f) (left, leftZ, gate) = (item, z, 1);
        }

        public void Destroy()
        {
            live?.Leave();
            live = null;
            booth?.Finish();
            glass?.Destroy();
            main?.Destroy();
            second?.Destroy();
            carried?.Destroy();
            sand?.Destroy();
            stock?.Destroy();
            assembly?.Destroy();
            foreach (var o in slots) o.item?.Destroy();
            if (root) Kit.DestroyTree(root);
        }

        /// <summary>Peça com lugar marcado no tapete seguinte, para o libertar se a máquina for apagada.</summary>
        public PartItem ReservedAt(int slot) => glass != null ? glass.ReservedAt(slot) : slots[slot].reserved ? slots[slot].item : null;
    }

    public static class MachineModel
    {
        static readonly int[] sides = { -1, 1 };

        /// <summary>Pedestal, mesa com tela de lâminas e quadro elétrico. O braço robô é montado à parte.</summary>
        public static GameObject Body(MachineBlueprint bp, Transform parent)
        {
            if (bp.IsBooth) return Booth.Body(bp, parent);
            if (bp.IsGlass)
            {
                var cell = GlassCell.Body(bp, parent);
                var g2 = new Part.Group();
                var holder = new GameObject("Quadro") { layer = cell.layer };
                holder.transform.SetParent(cell.transform, false);
                (holder.transform.localPosition, holder.transform.localRotation) = Panel(bp);
                Part.Get("Quadro", k => RealSaw.Cabinet(k, default)).Show(holder.transform, g2, bp.color);
                g2.Close(holder);
                return cell;
            }
            if (bp.IsFurnace) return Oven.Body(bp, parent);
            var root = new GameObject((bp.IsAssembler ? "Montagem " : "Máquina ") + bp.name);
            root.transform.SetParent(parent, false);
            root.layer = parent.gameObject.layer;
            var g = new Part.Group();
            if (bp.IsAssembler) Part.Get("Mesas da montagem", RealTips.TwoTables).Show(root.transform, g, bp.color);
            else Part.Get(bp.UsesSecondOutlet ? "Corpo com duas saídas" : "Corpo", k => RealTips.Body(k, bp.UsesSecondOutlet)).Show(root.transform, g, bp.color);
            RealTread.Show(root.transform, g, bp.IsAssembler ? 0.258f : 0.424f);
            if (bp.IsAssembler) RealTread.Show(root.transform, g, 0.258f, -1);
            var box = Part.Get("Quadro", k => RealSaw.Cabinet(k, default)).Show(root.transform, g, bp.color);
            (box.localPosition, box.localRotation) = Panel(bp);
            g.Close(root);
            Arrows(bp, root.transform);
            return root;
        }

        /// <summary>Onde está o quadro elétrico. Numa montagem fica entre as mesas, virado para a entrada.</summary>
        static (Vector3 at, Quaternion turn) Panel(MachineBlueprint bp) => bp.IsBooth ? Booth.Panel : bp.IsFurnace ? (Oven.PanelAt, Quaternion.Euler(0, 180, 0)) :
            bp.IsAssembler ? (new Vector3(-0.5f, 0.2f, -0.34f), Quaternion.Euler(0, 180, 0)) : (new Vector3(-1.11f, 0.4f, 0.235f), Quaternion.identity);

        static readonly Mesh[] lampMesh = new Mesh[3];
        static readonly Material[][] lampMats = new Material[3][];
        /// <summary>Uma luz da coluna: 0 verde, 1 amarela, 2 vermelha.</summary>
        public static GameObject Lamp(MachineBlueprint bp, Transform root, int which)
        {
            if (bp.IsThrough) return Oven.Lamp(root, which);
            if (!lampMesh[which])
            {
                int c = which == 0 ? Pal.GlowGreen : which == 1 ? Pal.GlowWarm : Pal.GlowRed;
                lampMesh[which] = new Kit().At(default, Quaternion.Euler(0, 0, 90)).Lathe(20, false, (0, 0.0229f, c), (0.034f, 0.0229f, c)).ToMesh("Luz", out lampMats[which]);
                Kit.Share(lampMesh[which]);
            }
            var go = Kit.Show("Luz", root, lampMesh[which], lampMats[which]);
            var (at, turn) = Panel(bp);
            go.transform.localPosition = at + turn * new Vector3(-0.08f, 0.31f + which * 0.04f, 0.075f);
            return go;
        }

        /// <summary>A mesma luz, para o que não é uma máquina com quadro.</summary>
        internal static GameObject StateLamp(Transform root, int which) => Lamp(plain, root, which);
        static readonly MachineBlueprint plain = new MachineBlueprint();

        static readonly Mesh[] arrowMesh = new Mesh[3];
        static readonly Material[][] arrowMats = new Material[3][];
        /// <summary>Setas pintadas na tampa dos cabos: clara = entrada, verde = saída 1, laranja = saída 2.</summary>
        static void Arrows(MachineBlueprint bp, Transform root)
        {
            int kind = bp.IsAssembler ? 2 : bp.UsesSecondOutlet ? 1 : 0;
            if (!arrowMesh[kind])
            {
                const float y = 0.304f;
                var k = new Kit();
                if (kind == 2) k.Arrow(new Vector3(-0.4f, y, -0.1f), 0, 0.15f, Outlet.In).Arrow(new Vector3(-0.6f, y, -0.1f), 0, 0.15f, Outlet.In).Arrow(new Vector3(-0.4f, y, 0.1f), 0, 0.15f, Outlet.One);
                else k.Arrow(new Vector3(-0.625f, y, -0.22f), 0, 0.2f, Outlet.In).Arrow(new Vector3(-0.625f, y, 0.22f), 0, 0.2f, Outlet.One);
                if (kind == 1) k.Arrow(new Vector3(-0.625f, y, 0), 90, 0.18f, Outlet.Two);
                Kit.Share(arrowMesh[kind] = k.ToMesh("Setas", out arrowMats[kind]));
            }
            Kit.Show("Setas", root, arrowMesh[kind], arrowMats[kind]);
        }
    }
}
