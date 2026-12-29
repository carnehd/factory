using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Máquina colocada na fábrica: ocupa 2 células. Na do tapete passa a peça; na outra, à esquerda, está o braço.</summary>
    public sealed class Machine : Entity, IMachineHost, IEmitter
    {
        public MachineBlueprint bp;
        public readonly Vector2Int center;
        public readonly int rot;
        int paid;
        PartItem reservedBy, reservedSecond;
        MachineCore core;
        string told;

        /// <summary>O que custou. Se for apagada, desconta-se a manutenção que lhe falta.</summary>
        public int Paid => paid;
        public override int Refund => Mathf.Max(0, paid - ArmCare.Owed(wear));
        public MachineCore Core => core;
        internal override IEnumerable<PartItem> Pieces => core.Inside;
        /// <summary>Peças feitas antes de a máquina ser refeita ou mudada de sítio.</summary>
        int before;
        public int Made => before + core.Processed;
        int counted;
        /// <summary>Peças feitas desde a última vez que se perguntou.</summary>
        internal int TakeMade()
        {
            int n = Made - counted;
            counted += n;
            return n;
        }
        public override bool Leaving => core.ReservedAt(0) != null || core.ReservedAt(1) != null;

        /// <param name="cost">O que custou, quando muda de sítio ou vem de uma fábrica guardada.</param>
        /// <param name="made">Peças que já tinha feito.</param>
        public Machine(MachineBlueprint bp, Vector2Int center, int rot, Transform parent, int? cost = null, int made = 0)
        {
            // Um desenho antigo que já não está na lista do jogador também passa a centímetros.
            Measures.Fix(bp, Game.I ? Game.I.orders : null, Game.I ? Game.I.library : null);
            this.bp = bp;
            this.center = center;
            this.rot = rot & 3;
            paid = cost ?? bp.Cost;
            before = counted = made;
            cells.AddRange(Footprint(center, rot, bp));
            go = new GameObject("Máquina");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(center);
            go.transform.localRotation = Dir.Yaw(rot);
            core = new MachineCore(bp, go.transform, this);
            reach = ArmReach.Key(bp);
        }

        // ---------- Alcance ----------

        /// <summary>
        /// O braço: 1 é o normal e 2 tem a extensão. 0 é o de uma máquina de antes de haver alcance: se algum trabalho lhe ficar longe, recebe
        /// a extensão grátis nessa altura, para não parar.
        /// </summary>
        public int Arm { get; private set; }
        string reach;
        public bool HasArm => reach != null;
        public bool Extended => Arm == 2;
        internal void SetArm(int arm) { Arm = Mathf.Clamp(arm, 0, 2); core.Extend(Arm == 2); }
        /// <summary>Monta a extensão que se comprou.</summary>
        internal void Extend(int price) { paid += price; said = false; SetArm(2); }

        // ---------- Desgaste do braço ----------

        /// <summary>Desgaste do rolamento do ombro, do motor e da correia do punho, de 0 a 1, pela ordem de RealService.</summary>
        internal readonly float[] wear = new float[RealService.Zones];
        internal void SetWear(float[] w) { for (int i = 0; i < wear.Length; i++) wear[i] = w != null && i < w.Length ? Mathf.Clamp01(w[i]) : 0; }
        public float Wear => Mathf.Max(wear[0], Mathf.Max(wear[1], wear[2]));
        /// <summary>Está em manutenção à mão: não trabalha nem recebe peças.</summary>
        public bool Serving { get; internal set; }

        /// <summary>O que fazer quando o braço não chega, ou null.</summary>
        public string ArmFix { get; private set; }
        string Far(float need, PartShape one, PartShape two)
        {
            if (!ArmReach.Lacks(need)) return null;
            if (Arm == 0 && !ArmReach.Beyond(need))
            {
                SetArm(2);
                Game.I.hud.Toast($"«{bp.name}» recebeu uma extensão do braço, grátis: sem ela já não chegava.", false);
            }
            string why;
            (why, ArmFix) = ArmReach.Words(bp, reach, one, two, Extended);
            return why;
        }
        public string TooFar(PartShape one, PartShape two) => Far(ArmReach.Join(bp, reach, one, two), one, two);

        /// <summary>A célula da peça e a do braço. A cabine de pintura ocupa mais duas, à frente dessas; as máquinas de vidro, as nove à volta da mesa.</summary>
        public static Vector2Int[] Footprint(Vector2Int c, int rot, MachineBlueprint bp = null)
        {
            Vector2Int side = Dir.Cell(rot + 3), ahead = Dir.Cell(rot);
            if (bp != null && bp.IsGlass)
            {
                var all = new List<Vector2Int> { c };
                for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (i != 0 || j != 0) all.Add(c + ahead * i - side * j);
                return all.ToArray();
            }
            // No forno de passar a areia fica atrás do molde.
            if (bp != null && bp.IsThrough) return new[] { c, c - ahead };
            return bp != null && bp.IsBooth ? new[] { c, c + side, c + ahead, c + side + ahead } : new[] { c, c + side };
        }

        /// <summary>Muda a cor com que uma cabine pinta. A peça que está lá dentro fica com a cor que já tinha.</summary>
        public void Recolour(int color, int faces)
        {
            if (!bp.IsBooth) return;
            bp = MachineBlueprint.Booth(color, faces);
            core.Recolour(bp);
        }

        // ---------- Tinta da cabine ----------

        /// <summary>Uma entrada sem tubo. Com tubo mas ainda sem tinta é -1.</summary>
        public const int NoTube = -2;
        readonly int[] inks = { NoTube, NoTube, NoTube };
        /// <summary>A cor que chega a cada uma das três entradas, ou NoTube, ou -1 se o tubo vem vazio.</summary>
        public IReadOnlyList<int> Inks => inks;
        /// <summary>A entrada com que a cabine pinta, ou -1 enquanto não se escolhe.</summary>
        public int Chosen { get; internal set; } = -1;
        /// <summary>Quantos tubos tem ligados.</summary>
        public int Piped { get { int n = 0; foreach (int i in inks) if (i != NoTube) n++; return n; } }
        /// <summary>Só nos ensaios: a cor com que pinta sem tubos nenhuns.</summary>
        internal int free = -1;

        /// <summary>De onde vem a tinta de cada entrada, ou null.</summary>
        readonly List<Tap>[] taps = new List<Tap>[RealBooth.Inlets];
        List<Tap> Source => bp.IsBooth && Chosen >= 0 && inks[Chosen] >= 0 ? taps[Chosen] : null;
        /// <summary>A bomba que ficou sem tinta e que faz esta cabine parar, ou null. Com várias da mesma cor, só para quando acabam todas; numa
        /// mistura, basta faltar uma das cores.</summary>
        public Pump DryPump
        {
            get
            {
                if (Source is List<Tap> all) foreach (var t in all) if (t.Dry) return t.pumps[0];
                return null;
            }
        }
        /// <summary>Está parada por falta de tinta ou de tubo, sem nenhuma peça a ser pintada.</summary>
        public bool Thirsty => Thirst != null && (core.Empty || core.Dry);

        bool IMachineHost.HasPaint => Thirst == null;
        /// <summary>Tira a tinta das bombas deste tubo. A última peça acaba-se, mesmo que o fundo do tambor não chegasse para ela toda.</summary>
        void IMachineHost.UsePaint(float litres)
        {
            if (!(Source is List<Tap> all)) return;
            foreach (var t in all)
            {
                float rest = litres * t.share;
                foreach (var p in t.pumps) if ((rest -= p.Draw(rest)) <= 0) break;
            }
        }

        /// <summary>Porque é que a cabine não pode pintar, ou null.</summary>
        public string Thirst => !bp.IsBooth ? null : Piped == 0 ? "Falta o tubo de tinta" : Chosen < 0 ? "Escolhe a cor" : inks[Chosen] < 0 ? "À espera da tinta" : DryPump != null ? "Acabou a tinta" : null;

        /// <param name="at">A cor que chega a cada entrada.</param>
        /// <param name="from">As bombas de onde vem, ou null.</param>
        internal void Feed(System.Func<int, int> at, System.Func<int, List<Tap>> from)
        {
            for (int i = 0; i < taps.Length; i++) taps[i] = from(i);
            int only = -1;
            for (int i = 0; i < inks.Length; i++) if ((inks[i] = at(i)) != NoTube) only = i;
            if (only < 0 && free >= 0) inks[only = 0] = free;
            // Só com um tubo não há nada a escolher. Se o escolhido saiu e ficaram vários, pergunta outra vez.
            if (Piped == 1) Chosen = only;
            else if (Chosen >= 0 && inks[Chosen] == NoTube) Chosen = -1;
            Dip();
        }

        /// <summary>Escolhe o tubo com que esta cabine pinta.</summary>
        public void Choose(int inlet)
        {
            Chosen = inlet;
            Dip();
        }

        void Dip()
        {
            core.Caps(inks);
            if (Chosen >= 0 && inks[Chosen] is int ink && ink >= 0 && ink != bp.steps[0].color) Recolour(ink, bp.steps[0].faces);
        }

        /// <summary>O desenho foi alterado na Oficina: a máquina é refeita no mesmo sítio.</summary>
        public void Refit(MachineBlueprint updated)
        {
            Measures.Fix(updated, Game.I ? Game.I.orders : null, Game.I ? Game.I.library : null);
            bool other = bp.IsAssembler && updated.IsAssembler && !bp.SamePair(updated);
            if (other) said = false;
            // Mudaram os materiais: acaba primeiro a peça que tem na mão. Entretanto não entra mais nenhuma.
            if (changing |= other)
            {
                bp = updated;
                if (core.Idle) Change();
                return;
            }
            ReleaseOutputs();
            last[0] = last[1] = null;
            before = Made;
            core.Destroy();
            bp = updated;
            var had = core.came;
            core = new MachineCore(bp, go.transform, this);
            // O que cá chega não depende do desenho; o que sai, sim.
            had.CopyTo(core.came, 0);
            reach = ArmReach.Key(bp);
            said = false;
            core.Extend(Extended);
            if (bp.IsBooth) Dip();
        }

        bool changing;

        /// <summary>Refaz a máquina de juntar com o par novo, sem perder as peças que lá estavam à espera.</summary>
        void Change()
        {
            changing = false;
            last[0] = last[1] = null;
            before = Made;
            var fresh = new MachineCore(bp, go.transform, this);
            core.HandOver(fresh);
            core.came.CopyTo(fresh.came, 0);
            core.Destroy();
            core = fresh;
            reach = ArmReach.Key(bp);
            core.Extend(Extended);
            FactoryGrid.Paint(go, FactoryGrid.Level(center));
        }

        /// <summary>Célula do braço. Numa montagem é também a mesa da peça 2.</summary>
        public Vector2Int Second => center + Dir.Cell(rot + 3);
        /// <summary>A peça 2 entra por trás, ao lado da peça 1, ou pelo lado de fora.</summary>
        bool IsSecondInput(Vector2Int cell, int dir) => bp.IsAssembler && cell == Second && (dir == rot || dir == ((rot + 1) & 3));

        /// <summary>Célula antes da entrada, onde o tapete deve acabar.</summary>
        public Vector2Int FeedCell => InCell - Dir.Cell(rot);
        /// <summary>A célula por onde a peça entra. Nas máquinas de vidro é a que está antes da mesa.</summary>
        Vector2Int InCell => bp.IsGlass || bp.IsThrough ? center - Dir.Cell(rot) : center;
        int OutDir(int slot) => bp.IsGlass ? rot : (rot + slot) & 3;
        /// <summary>Nas de vidro saem as duas para a frente: a 0 (A) ao lado da mesa, do lado das ventosas, e a 1 (B) a direito.</summary>
        public Vector2Int OutCell(int slot) => bp.IsGlass ? center + Dir.Cell(rot) * 2 + (slot == 0 ? Dir.Cell(rot + 1) : Vector2Int.zero) : center + Dir.Cell(OutDir(slot)) * (bp.IsBooth ? 2 : 1);
        public bool EmitsTo(Vector2Int cell, int dir) =>
            (dir == OutDir(0) && cell == OutCell(0)) || (bp.UsesSecondOutlet && dir == OutDir(1) && cell == OutCell(1));

        public override bool IsInput(Vector2Int cell, int dir) => (dir == rot && cell == InCell) || IsSecondInput(cell, dir);
        /// <summary>Porque é que esta peça não pode entrar por aqui, ou null.</summary>
        string WhyNot(PartItem item, Vector2Int cell)
        {
            if (bp.IsBooth) return Booth.Refuses(item.Shape);
            if (bp.IsGlass) return GlassCell.Refuses(item.Shape);
            if (bp.IsThrough) return item.Shape.substance == Substance.Areia ? null : "só aceita areia";
            if (!bp.IsAssembler) return HasArm ? Far(ArmReach.Need(bp, reach, item.Shape), item.Shape, null) : null;
            if (cell != center && Claws.Refuses(item.Shape, bp.steps[0].claw) is string claw) return claw;
            // A peça com que se vai juntar pode já lá estar, ou vir a caminho.
            var other = cell == center ? core.AloneSecond ?? reservedSecond : core.AloneFirst ?? reservedBy;
            return bp.Refuses(item.Shape.substance, other?.Shape.substance);
        }
        public override bool Takes(PartItem item, Vector2Int cell) => WhyNot(item, cell) == null && !(bp.NeedsCold && item.Hot);
        PartItem cooling;
        long coolingAt = -1000;
        /// <summary>Segundos que faltam para arrefecer o vidro que está à porta, ou 0.</summary>
        public float Cooling => cooling != null && Game.I.Steps - coolingAt < 100 ? cooling.ColdIn : 0;
        long refusedAt = -1000;
        string refused;
        bool said;
        /// <summary>Porque é que não aceita a peça que tem à porta, ou null.</summary>
        public string Refusing => Game.I.Steps - refusedAt < 100 ? refused : null;
        public override void Refuse(PartItem item, Vector2Int cell)
        {
            string no = WhyNot(item, cell);
            // Só está quente: espera à entrada, e entra assim que arrefecer.
            if (no == null) { (cooling, coolingAt) = (item, Game.I.Steps); return; }
            (refused, refusedAt) = (no, Game.I.Steps);
            // À espera da outra peça do par é normal. Só avisa se o material não serve mesmo.
            if (said || !no.StartsWith("o braço") && !bp.IsBooth && !bp.IsGlass && !bp.IsThrough && bp.Refuses(item.Shape.substance, null) == null && (cell == center || Claws.Refuses(item.Shape, bp.steps[0].claw) == null)) return;
            said = true;
            Game.I.hud.Toast(bp.IsBooth ? $"Uma peça parou antes da cabine de pintura: {refused}." : $"Uma peça de {item.Shape.substance.ToString().ToLower()} parou antes de «{bp.name}»: {refused}.{(no.StartsWith("o braço") ? " " + ArmFix : "")}", true);
        }

        public override bool CanEnter(Vector2Int cell, int dir) => IsInput(cell, dir)
            && Thirst == null && !changing
            && !Serving && (cell == InCell ? reservedBy == null && core.HasRoom : reservedSecond == null && core.HasRoomSecond);
        public override void Reserve(PartItem item, Vector2Int cell) { if (cell == InCell) { reservedBy = item; core.Expect(item); } else reservedSecond = item; }
        public override void Unreserve(PartItem item)
        {
            if (reservedBy == item) { reservedBy = null; core.Expect(null); }
            if (reservedSecond == item) reservedSecond = null;
        }
        public override void Enter(PartItem item, Vector2Int cell, int dir, float overshoot)
        {
            if (cell != InCell)
            {
                reservedSecond = null;
                // O desenho pode ter mudado para outra máquina enquanto a peça vinha a caminho.
                if (IsSecondInput(cell, dir)) core.ReceiveSecond(item, dir == rot ? 0 : 1); else item.Destroy();
                return;
            }
            reservedBy = null;
            core.Receive(item);
        }

        internal override void Pack(List<Moving> to) => core.Pack(to);
        internal override void Unpack(Moving f) => core.Unpack(f);
        internal override void Rejoin()
        {
            core.Rejoin((slot, item) => Hold(item, OutCell(slot), OutDir(slot)) != null);
            if (bp.IsThrough && Game.I.grid[OutCell(0)] is Belt b) foreach (var p in b.Pieces) core.Adopt(p);
        }

        public override void Tick(float dt)
        {
            if (Serving) return;
            core.Pace = HasArm ? Balance.WearSpeed(Balance.WearState(Wear)) : 1;
            core.Tick(dt);
            if (changing && core.Idle) Change();
            // Diz a razão uma vez. Depois fica no texto de quem aponta para a máquina.
            if (core.Problem == told) return;
            told = core.Problem;
            if (told != null) Game.I.hud.Toast("Não juntou: " + told, true);
        }

        readonly PartShape[] last = new PartShape[2];
        /// <summary>O motivo por que o tapete da saída não aceita a peça, ou null.</summary>
        public string Refused { get { for (int s = 0; s < 2; s++) if (EmitsTo(OutCell(s), OutDir(s)) && Game.I.grid[OutCell(s)] is Belt b && b.Refusing is string no) return no; return null; } }
        /// <summary>A última peça que esta máquina fez para esta célula, ou null se ainda não fez nenhuma.</summary>
        public PartShape LastOut(Vector2Int cell) => last[cell == OutCell(0) ? 0 : 1];

        public bool TryReserveOut(int slot, PartItem item)
        {
            var c = OutCell(slot);
            var e = Game.I.grid[c];
            if (bp.IsFurnace) item.Fire();
            last[slot] = item.Shape;
            if (off || e == null || e.off || !e.HasRoom(item, c, OutDir(slot))) return false;
            if (!e.Takes(item, c)) { e.Refuse(item, c); return false; }
            e.Reserve(item, c);
            return true;
        }

        public void PushOut(int slot, PartItem item)
        {
            var c = OutCell(slot);
            var e = Game.I.grid[c];
            // O tapete pode ter sido apagado ou virado enquanto a peça saía.
            if (e == null || !e.IsInput(c, OutDir(slot))) { e?.Unreserve(item); item.Destroy(); return; }
            item.t.SetParent(Game.I.world, true);
            e.Enter(item, c, OutDir(slot), 0);
        }

        void ReleaseOutputs()
        {
            for (int s = 0; s < 2; s++)
            {
                var item = core.ReservedAt(s);
                if (item != null) Game.I.grid[OutCell(s)]?.Unreserve(item);
            }
        }

        public override void OnRemoved()
        {
            ReleaseOutputs();
            core.Destroy();
        }
    }

    /// <summary>Fim da linha: compara cada peça com a encomenda e paga.</summary>
    public sealed class Delivery : Entity
    {
        /// <summary>Célula onde as peças entram, e para onde vão a andar. Não muda quando a fábrica cresce: só o jogador a muda.</summary>
        public static Vector2Int In { get; private set; }
        public static int Way { get; private set; }
        public readonly Vector2Int cell;
        public readonly int rot;
        readonly List<(PartItem item, float t)> arriving = new List<(PartItem, float)>();
        readonly GameObject ok, bad;
        float flash;

        public override bool Removable => false;

        /// <summary>Onde fica numa fábrica acabada de começar: encostada à parede da direita.</summary>
        public static Vector2Int Home => new Vector2Int(FactoryGrid.Width - 2, 7);

        /// <summary>Células que ocupa, com a da entrada em primeiro.</summary>
        public static List<Vector2Int> Footprint(Vector2Int cell, int rot)
        {
            var l = new List<Vector2Int> { cell };
            for (int i = 0; i <= 1; i++)
                for (int j = -1; j <= 1; j++) if (i != 0 || j != 0) l.Add(cell + Dir.Cell(rot) * i + Dir.Cell(rot + 1) * j);
            return l;
        }

        public Delivery(Transform parent, Vector2Int cell, int rot)
        {
            In = this.cell = cell;
            Way = this.rot = rot & 3;
            cells.AddRange(Footprint(cell, rot));
            // Feita a apontar para +X, com a célula da entrada no meio.
            const float cx = 0.5f;
            var k = new Kit();
            k.Box(new Vector3(cx, 0.12f, 0), new Vector3(1.9f, 0.24f, 2.9f), Pal.Charcoal, 0.05f);
            k.Box(new Vector3(cx - 0.5f, 0.34f, 0), new Vector3(0.96f, 0.2f, 0.9f), Pal.SteelDark, 0.02f);
            for (int i = 0; i < 4; i++)
                k.Rod(new Vector3(cx - 0.85f + i * 0.2f, BeltPath.Top - 0.045f, -0.38f), new Vector3(cx - 0.85f + i * 0.2f, BeltPath.Top - 0.045f, 0.38f), 0.045f, 6, Pal.Steel);
            // Portal com abertura para o tapete.
            foreach (int s in new[] { -1, 1 })
            {
                k.Box(new Vector3(cx + 0.2f, 0.95f, s * 0.95f), new Vector3(1.4f, 1.5f, 0.9f), Pal.Orange, 0.06f);
                k.Arrow(new Vector3(cx - 0.7f, 0.25f, s * 0.95f), 90, 0.4f, Pal.Green);
            }
            k.Box(new Vector3(cx + 0.2f, 1.75f, 0), new Vector3(1.5f, 0.5f, 2.9f), Pal.Orange, 0.06f);
            k.Box(new Vector3(cx + 0.85f, 0.95f, 0), new Vector3(0.1f, 1.5f, 1.1f), Pal.Charcoal);
            for (int i = 0; i < 5; i++) k.Box(new Vector3(cx - 0.48f, 1.36f, -0.42f + i * 0.21f), new Vector3(0.03f, 0.36f, 0.17f), Pal.Rubber);
            k.Box(new Vector3(cx - 0.56f, 1.76f, 0), new Vector3(0.04f, 0.3f, 1.8f), Pal.Charcoal);
            go = k.Build("Entrega", parent);
            ok = new Kit().Box(new Vector3(cx - 0.59f, 1.76f, 0), new Vector3(0.03f, 0.2f, 1.6f), Pal.GlowGreen).Build("Certo", go.transform);
            bad = new Kit().Box(new Vector3(cx - 0.59f, 1.76f, 0), new Vector3(0.03f, 0.2f, 1.6f), Pal.GlowRed).Build("Errado", go.transform);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot - 1);
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            ok.SetActive(false);
            bad.SetActive(false);
        }

        public override void OnRemoved()
        {
            foreach (var a in arriving) a.item.Destroy();
            arriving.Clear();
        }

        public override bool IsInput(Vector2Int c, int d) => d == rot && c == cell;
        public override bool CanEnter(Vector2Int c, int d) => IsInput(c, d);
        public override void Reserve(PartItem i, Vector2Int cell) { }
        public override void Unreserve(PartItem i) { }

        public override void Enter(PartItem item, Vector2Int c, int d, float o)
        {
            int before = Game.I.Money;
            bool good = Game.I.Deliver(item.Shape);
            Checker.End(item, good ? Checker.Sell : Checker.Wrong, Game.I.Money - before, "A saída dos camiões não a quis, e foi para a sucata");
            ok.SetActive(good);
            bad.SetActive(!good);
            flash = 0.6f;
            arriving.Add((item, 0));
        }

        public override void Tick(float dt)
        {
            if (flash > 0 && (flash -= dt) <= 0) { ok.SetActive(false); bad.SetActive(false); }
            for (int i = arriving.Count - 1; i >= 0; i--)
            {
                var (item, t) = arriving[i];
                t += dt * 1.6f;
                item.t.position = FactoryGrid.World(cell) + Dir.World(rot) * (t - 0.5f) + Vector3.up * (BeltPath.Top + item.HalfHeight);
                if (t >= 1.1f) { item.Destroy(); arriving.RemoveAt(i); }
                else arriving[i] = (item, t);
            }
        }
    }
}
