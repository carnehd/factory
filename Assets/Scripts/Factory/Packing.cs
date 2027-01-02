using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory
{
    /// <summary>O tamanho de uma caixa, por fora, em centímetros do jogo: ao comprido dos rolos, atravessada e em altura.</summary>
    public readonly struct BoxSize
    {
        public const int Least = 30, Most = 110, Step = 10;
        public readonly int wide, deep, high;
        public BoxSize(int wide, int deep, int high)
        {
            static int Near(int v) => Mathf.Clamp(Mathf.RoundToInt(v / (float)Step) * Step, Least, Most);
            (this.wide, this.deep, this.high) = (Near(wide), Near(deep), Near(high));
        }
        public static readonly BoxSize Small = new BoxSize(40, 40, 30), Middle = new BoxSize(60, 60, 60), Large = new BoxSize(Most, Most, Most);

        const float Drawn = PartItem.Scale / 100;
        internal float W => wide * Drawn;
        internal float D => deep * Drawn;
        internal float H => high * Drawn;
        /// <summary>O que cabe lá dentro, já com folga.</summary>
        internal float InW => W - 0.02f;
        internal float InD => D - 0.02f;
        internal float InH => H - 0.01f;

        /// <summary>Num só número, para o ficheiro. O zero é a maior, que é como a máquina vem.</summary>
        internal int Code => (Most - wide) / Step + (Most - deep) / Step * 12 + (Most - high) / Step * 144;
        internal static BoxSize Of(int code) => new BoxSize(Most - code % 12 * Step, Most - code / 12 % 12 * Step, Most - code / 144 % 12 * Step);
        public override string ToString() => $"{wide} × {deep} × {high} cm";
        public static bool operator ==(BoxSize a, BoxSize b) => a.Code == b.Code;
        public static bool operator !=(BoxSize a, BoxSize b) => a.Code != b.Code;
        public override bool Equals(object o) => o is BoxSize b && b == this;
        public override int GetHashCode() => Code;

        /// <summary>Quantas ficam lado a lado na palete, e quantas ao todo.</summary>
        internal (int x, int z) Spread => (Mathf.Max(1, Mathf.FloorToInt(0.725f / W)), Mathf.Max(1, Mathf.FloorToInt(0.725f / D)));
        public int OnPallet { get { var (x, z) = Spread; return Mathf.Max(1, Mathf.Min(Mathf.FloorToInt(1.33f / H), 24 / (x * z))) * x * z; } }
        /// <summary>O meio do fundo da caixa n, a contar do meio do chão da palete.</summary>
        internal Vector3 OnPalletAt(int n)
        {
            var (x, z) = Spread;
            int k = n % (x * z);
            return new Vector3((k % x - (x - 1) / 2f) * (W + 0.003f), RealCrate.PalletHigh + n / (x * z) * (H + 0.0085f), (k / x - (z - 1) / 2f) * (D + 0.003f));
        }
    }

    /// <summary>
    /// A embalagem: um braço de ventosas arruma as peças que chegam no tapete dentro de uma caixa, todas iguais. A caixa fica parada e é o
    /// braço que anda. Fecha quando enche, quando já tem as que faltam para o pedido, quando chega outra peça diferente ou um minuto depois
    /// da última. Passa pela fita-cola, e um segundo braço empilha-a na palete ao lado. A empilhadora leva a palete para fora com as caixas
    /// todas, e as peças pagam-se nessa altura.
    /// </summary>
    public sealed class Packing : Gear
    {
        sealed class Ride { public PartItem item; public float z; }
        /// <summary>Uma caixa fechada.</summary>
        sealed class Carton { public List<PartItem> items; public BoxSize size; public Transform t; }
        enum Step { Entra, Enche, Fecha, Espera, Sai }

        /// <summary>Metros por segundo do tapete de dentro, e folga entre duas peças.</summary>
        const float Speed = 0.5f, Gap = 0.04f;
        /// <summary>Segundos sem chegarem peças até fechar uma caixa que não está cheia, e sem chegarem caixas até a palete ir como está.</summary>
        public const float Patience = 60, PalletPatience = 120;
        /// <summary>Peças que se arrumam no máximo numa caixa, por pequenas que sejam.</summary>
        const int Most = 40;
        /// <summary>Segundos: a caixa nova chega ao sítio (Rolled) e abre (Coming), as abas fecham, e a fechada vai para o fim dos rolos.</summary>
        const float Rolled = 1.3f, Coming = 1.9f, Shutting = 1, Going = 1.4f;
        /// <summary>A volta de um braço, em segundos: desce, agarra, sobe, vai, baixa, larga, sobe e volta.</summary>
        const float Down = 0.6f, Grip = 0.68f, Up = 1.4f, Over = 1.3f, Lower = 2.15f, Drop = 2.9f, Away = 3.45f, Round = 4.1f;

        readonly PackBody body;
        readonly List<Ride> line = new List<Ride>();
        PartItem reserved, held;
        /// <summary>As peças da caixa que se está a encher.</summary>
        List<PartItem> inside = new List<PartItem>();
        Transform box;
        /// <summary>A caixa fechada no fim dos rolos, ou já no segundo braço; as da palete; e as que a empilhadora leva.</summary>
        Carton shut;
        List<Carton> stacked = new List<Carton>(), away;
        Transform pallet, awayPallet;
        Step step = Step.Entra;
        float t, arm = -1, pace = 1, from = RealCrate.High, quiet, moved, lift = -1, slide = 1, idle;
        bool early, call, leaving, tell, still;

        /// <summary>O tamanho das caixas que aí vêm, e o da que se está a encher.</summary>
        public BoxSize Size { get; private set; }
        BoxSize now;
        /// <summary>Quantas caixas leva cada palete, à escolha. Zero é até encher.</summary>
        int per;
        public int Per => per > 0 ? Mathf.Min(per, Size.OnPallet) : Size.OnPallet;

        public int Count => inside.Count + (held != null ? 1 : 0);
        public int Room { get; private set; }
        public PartShape Of => inside.Count > 0 ? inside[0].Shape : held?.Shape;
        public int Boxes { get; private set; }
        public int Earned { get; private set; }
        /// <summary>Caixas na palete.</summary>
        public int Stacked => stacked.Count;
        /// <summary>A palete está pronta para a empilhadora.</summary>
        public bool Boxed => leaving;
        public bool Busy => line.Count > 0 || held != null || step is not Step.Enche || lift >= 0 || slide < 1;
        /// <summary>Há uma caixa pronta a sair e a palete ainda não foi levada.</summary>
        public bool Stuck => step == Step.Espera && leaving;
        internal override IEnumerable<PartItem> Pieces { get { foreach (var r in line) yield return r.item; if (held != null) yield return held; } }

        internal Packing(FactoryData.GearData d, Vector2Int cell, int rot, Transform parent) : base(d, cell, rot, parent)
        {
            body = new PackBody(go.transform);
            (Boxes, Earned) = (Mathf.Max(0, d.count), Mathf.Max(0, d.earned));
            Size = now = BoxSize.Of(d.mode % 1728);
            per = d.mode / 1728;
            away = new List<Carton>();
            foreach (var p in d.parts ?? new List<FactoryData.HotData>())
            {
                var item = new PartItem(ShapeText.Read(p.shape), parent) { share = p.share };
                item.Heat = p.heat;
                if (p.x < 100) { line.Add(new Ride { item = item, z = Mathf.Clamp(p.x, -1, RealCrate.PickZ) }); continue; }
                // As fábricas de 1 de janeiro tinham só 100, 200 e 300, e as caixas eram todas do mesmo tamanho.
                int x = Mathf.RoundToInt(p.x), what = x < 1000 ? x / 100 == 1 ? 1 : 3 : x / Group, n = x < 1000 ? x / 100 - 2 : x % Group / 10000;
                var size = x < 1000 ? Size : BoxSize.Of(x % 10000);
                if (what == 1) { now = size; inside.Add(item); continue; }
                if (what == 2) { (shut ??= new Carton { items = new List<PartItem>(), size = size }).items.Add(item); continue; }
                var on = what == 3 ? stacked : away;
                while (on.Count <= n) on.Add(new Carton { items = new List<PartItem>(), size = size });
                on[n].size = size;
                on[n].items.Add(item);
            }
            stacked.RemoveAll(c => c.items.Count == 0);
            away.RemoveAll(c => c.items.Count == 0);
            line.Sort((a, b) => b.z.CompareTo(a.z));
            leaving = d.value > 0 && stacked.Count > 0;
            if (stacked.Count == 0 && away.Count > 0) (stacked, away, leaving) = (away, stacked, true);
            if (away.Count == 0) away = null;
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
            foreach (var r in line) Put(r);
            pallet = body.Pallet();
            pallet.localPosition = PackBody.PalletAt(1);
            for (int n = 0; n < stacked.Count; n++)
            {
                Close(stacked[n], pallet);
                stacked[n].t.localPosition = stacked[n].size.OnPalletAt(n);
            }
            if (shut != null) { Close(shut, go.transform); shut.t.localPosition = PackBody.At(RealCrate.BoxOut); }
            if (inside.Count > 0)
            {
                Room = Fit(now, inside[0], out _);
                box = body.Box(now);
                for (int n = 0; n < inside.Count; n++) { inside[n].t.SetParent(box, false); Lay(inside[n], n); }
                step = Step.Enche;
            }
            else now = Size;
            body.Fit(now);
            Game.I.warehouse.gears.Add(this);
            Pose();
        }

        const int Group = 1000000;

        internal override FactoryData.GearData Data(Vector2Int at)
        {
            var d = base.Data(at);
            (d.count, d.earned, d.mode, d.value) = (Boxes, Earned, Size.Code + per * 1728, leaving || call && stacked.Count > 0 ? 1 : 0);
            void Add(PartItem i, float x) => d.parts.Add(new FactoryData.HotData { shape = ShapeText.Of(i.Shape), heat = i.Heat, share = i.share, x = x });
            void All(Carton c, int what, int n) { foreach (var i in c.items) Add(i, what * Group + n * 10000 + c.size.Code); }
            foreach (var r in line) Add(r.item, r.z);
            foreach (var i in inside) Add(i, Group + now.Code);
            // A que vai no braço fica já arrumada.
            if (held != null) Add(held, Group + now.Code);
            if (shut != null) All(shut, 2, 0);
            for (int n = 0; n < stacked.Count; n++) All(stacked[n], 3, n);
            for (int n = 0; n < (away?.Count ?? 0); n++) All(away[n], 4, n);
            return d;
        }

        /// <summary>A mesma, com as medidas e o sítio da que existia dantes, a pequena de 2 x 2, que deixou de haver.</summary>
        internal static FactoryData.GearData Modern(FactoryData.GearData d)
        {
            if (d.kind != (int)GearKind.Embalar) return d;
            (d.kind, d.mode) = ((int)GearKind.EmbalarGrande, new BoxSize(70, 60, 50).Code);
            return d;
        }

        // ---------- O tamanho da caixa ----------

        /// <summary>Muda o tamanho das caixas. A que já tem peças acaba como está, e a seguinte vem com o tamanho novo.</summary>
        public void Resize(BoxSize to)
        {
            Size = to;
            if (per >= Size.OnPallet) per = 0;
            still = false;
            if (inside.Count > 0 || held != null || step is not (Step.Entra or Step.Enche) || now == Size) return;
            if (box) Object.Destroy(box.gameObject);
            (box, step, t) = (null, Step.Entra, 0);
        }

        public void SetPer(int n) { per = n >= Size.OnPallet ? 0 : Mathf.Max(1, n); still = false; }

        /// <summary>Quantas peças destas cabem numa caixa, e se têm de se virar um quarto de volta. Zero se não cabe nenhuma.</summary>
        internal static int Fit(BoxSize s, PartItem i, out bool turned)
        {
            i.Halves(out float along, out float across);
            float a = across * 2, b = along * 2, h = i.HalfHeight * 2;
            int Lay(float x, float z) => Mathf.FloorToInt(s.InW / x + 0.001f) * Mathf.FloorToInt(s.InD / z + 0.001f);
            int one = Lay(a, b), two = Lay(b, a);
            turned = two > one;
            return Mathf.Min(Most, Mathf.Max(one, two) * Mathf.FloorToInt(s.InH / h + 0.001f));
        }

        /// <summary>O meio da peça n dentro da caixa, a contar do meio do fundo dela.</summary>
        static Vector3 Nest(BoxSize s, PartItem i, int n)
        {
            Fit(s, i, out bool turned);
            i.Halves(out float along, out float across);
            float x = (turned ? along : across) * 2, z = (turned ? across : along) * 2, h = i.HalfHeight * 2;
            int nx = Mathf.Max(1, Mathf.FloorToInt(s.InW / x + 0.001f)), nz = Mathf.Max(1, Mathf.FloorToInt(s.InD / z + 0.001f)), k = n % (nx * nz);
            // As de cada camada ficam afastadas por igual.
            float px = s.InW / nx, pz = s.InD / nz;
            return new Vector3((k % nx + 0.5f) * px - s.InW / 2, 0.006f + n / (nx * nz) * h + h / 2, s.InD / 2 - (k / nx + 0.5f) * pz);
        }

        string Refuses(PartItem i) => Fit(Size, i, out _) > 0 ? null : $"a caixa leva peças até {Whole(Size.InW)} × {Whole(Size.InD)} × {Whole(Size.InH)} cm";
        static int Whole(float drawn) => Mathf.FloorToInt(drawn / PartItem.Scale * 100 + 0.01f);
        /// <summary>A maior peça que cabe, em centímetros.</summary>
        public string Largest => $"{Whole(Size.InW)} × {Whole(Size.InD)} × {Whole(Size.InH)} cm";
        public override bool Takes(PartItem i) => Refuses(i) == null && !i.Wet;
        long refusedAt = -1000;
        string refused;
        public string Refusing => Game.I.Steps - refusedAt < 100 ? refused : null;
        public override void Refuse(PartItem i) => (refused, refusedAt) = (Refuses(i), Game.I.Steps);

        static float Half(PartItem i) { i.Halves(out float along, out _); return along; }
        public override bool IsInput(Vector2Int c, int dir) => c == cell && dir == rot;
        public override bool CanEnter(Vector2Int c, int dir) => IsInput(c, dir) && reserved == null && (line.Count == 0 || line[line.Count - 1].z - Half(line[line.Count - 1].item) > -0.8f);
        /// <summary>A que entra tem de ficar toda atrás da última, mesmo que essa não ande mais.</summary>
        public override bool HasRoom(PartItem i, Vector2Int c, int dir) => CanEnter(c, dir) && (i == null || Tail - Half(i) - Gap >= -1);
        /// <summary>A que o braço acabou de agarrar ainda está no tapete.</summary>
        bool Low => held != null && arm < Up;
        /// <summary>Onde acaba a última que está no tapete.</summary>
        float Tail => line.Count > 0 ? line[line.Count - 1].z - Half(line[line.Count - 1].item) : Low ? RealCrate.PickZ - Half(held) : 1;
        public override void Reserve(PartItem i, Vector2Int c) => reserved = i;
        public override void Unreserve(PartItem i) { if (reserved == i) reserved = null; }

        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot)
        {
            reserved = null;
            i.offset = Vector3.zero;
            var r = new Ride { item = i, z = -1 + overshoot };
            line.Add(r);
            (quiet, still) = (0, false);
            Put(r);
        }

        // ---------- Trabalhar ----------

        void Put(Ride r) => r.item.t.SetPositionAndRotation(go.transform.TransformPoint(PackBody.Point(0, BeltPath.Top + r.item.HalfHeight, r.z)), Dir.Yaw(rot) * Quaternion.Euler(0, r.item.twist, 0));

        /// <summary>As caixas que já saíram de se encher e ainda não foram pagas.</summary>
        IEnumerable<Carton> Closed { get { if (shut != null) yield return shut; foreach (var c in stacked) yield return c; if (away != null) foreach (var c in away) yield return c; } }

        /// <summary>Quantas peças o pedido atual ainda quer, a contar com as que estão nas caixas fechadas daqui.</summary>
        static int Wanted(Order o, IEnumerable<Carton> packed) => o.quantity - o.delivered - packed.Where(c => o.Accepts(c.items[0].Shape)).Sum(c => c.items.Count);

        int goal = int.MaxValue, goalAt, goalBoxes;
        PartShape goalOf;
        Order goalFor;

        bool Done()
        {
            if (inside.Count == 0) return false;
            var o = Game.I.orders.Current;
            if (goalOf != inside[0].Shape || goalFor != o || goalAt != o?.delivered || goalBoxes != Boxes)
            {
                (goalOf, goalFor, goalAt, goalBoxes, goal) = (inside[0].Shape, o, o?.delivered ?? 0, Boxes, int.MaxValue);
                // Se as que já estão em caixas chegam para o pedido, estas ficam para encher.
                if (o != null && o.Accepts(goalOf) && Wanted(o, Closed) is int w && w > 0) goal = w;
            }
            return early || inside.Count >= Room || quiet >= Patience || inside.Count >= goal || line.Count > 0 && line[0].z >= RealCrate.PickZ - 0.001f && !BufferRack.Same(inside[0].Shape, line[0].item.Shape);
        }

        public void CloseNow() { early = inside.Count > 0 || held != null; still = false; }
        /// <summary>Manda a palete já, com as caixas que tem.</summary>
        public void CallNow() { call = stacked.Count > 0; still = false; }

        int servedAt = -1, servedBoxes = -1;
        Order servedFor;
        bool served;
        /// <summary>As caixas da palete acabam o pedido: não vale a pena esperar por mais.</summary>
        bool Serves()
        {
            var o = Game.I.orders.Current;
            if (o == null) return false;
            if (servedFor == o && servedAt == o.delivered && servedBoxes == stacked.Count) return served;
            (servedFor, servedAt, servedBoxes) = (o, o.delivered, stacked.Count);
            return served = stacked.Exists(c => o.Accepts(c.items[0].Shape)) && Wanted(o, away == null ? stacked : stacked.Concat(away)) <= 0;
        }

        /// <summary>A altura a que as ventosas passam com uma carga, para ela não tocar na caixa nem nas abas.</summary>
        static float Clear(float bottom, float tall) => Mathf.Min(RealCrate.High, bottom + tall + 0.06f);
        /// <summary>Os braços têm sempre a mesma velocidade: quanto menos sobem, mais depressa acabam.</summary>
        static float Pace(float high) => 1 / Mathf.Lerp(0.45f, 1, (high - BeltPath.Top) / (RealCrate.High - BeltPath.Top));

        public override void Tick(float dt)
        {
            if (tell) { tell = false; if (away != null) Pay(ref away); }
            if (line.Count == 0 && held == null) quiet += dt;
            // O tapete leva a da frente até ao sítio onde o braço a apanha, e as outras encostam atrás.
            float go_ = 0;
            for (int i = 0; i < line.Count; i++)
            {
                var r = line[i];
                float stop = i == 0 ? Low ? RealCrate.PickZ - Half(held) - Half(r.item) - Gap : RealCrate.PickZ : line[i - 1].z - Half(line[i - 1].item) - Half(r.item) - Gap, to = Mathf.Min(r.z + Speed * dt, Mathf.Max(r.z, stop));
                if (to <= r.z) continue;
                go_ = Mathf.Max(go_, to - r.z);
                r.z = to;
                Put(r);
            }
            moved += go_;
            bool was = step == Step.Enche && arm < 0 && lift < 0 && slide >= 1 && go_ == 0;

            t += dt;
            switch (step)
            {
                case Step.Entra:
                    if (box == null) { now = Size; box = body.Box(now); body.Fit(now); }
                    if (t >= Coming) (step, t) = (Step.Enche, 0);
                    break;
                case Step.Enche:
                    if (arm >= 0) break;
                    if (Done()) { (step, t, early) = (Step.Fecha, 0, false); break; }
                    if (line.Count == 0 || line[0].z < RealCrate.PickZ - 0.001f) break;
                    // O tamanho pode ter mudado com a peça já no tapete.
                    if (inside.Count == 0 && Fit(now, line[0].item, out _) == 0) { if (refusedAt < Game.I.Steps - 50) Refuse(line[0].item); break; }
                    held = line[0].item;
                    line.RemoveAt(0);
                    if (inside.Count == 0) Room = Fit(now, held, out _);
                    (arm, quiet, from) = (0, 0, body.Hand.y);
                    top = Clear(BeltPath.Top + now.H, held.HalfHeight * 2);
                    pace = Pace(top);
                    break;
                case Step.Fecha:
                    if (t < Shutting) break;
                    foreach (var i in inside) i.t.gameObject.SetActive(false);
                    (step, t) = (Step.Espera, 0);
                    break;
                case Step.Espera:
                    if (shut == null || lift > Up) (step, t) = (Step.Sai, 0);
                    break;
                case Step.Sai:
                    if (t < Going || shut != null) break;
                    shut = new Carton { items = inside, size = now };
                    Object.Destroy(box.gameObject);
                    Close(shut, go.transform);
                    shut.t.localPosition = PackBody.At(RealCrate.BoxOut);
                    (inside, box) = (new List<PartItem>(), null);
                    Boxes++;
                    idle = 0;
                    (step, t) = (Step.Entra, 0);
                    break;
            }
            if (arm >= 0)
            {
                arm += dt * pace;
                if (held != null && arm >= Drop)
                {
                    held.t.SetParent(box, true);
                    Lay(held, inside.Count);
                    inside.Add(held);
                    Made++;
                    held = null;
                }
                if (arm >= Round) arm = -1;
            }
            Stack(dt);
            if (was && step == Step.Enche && arm < 0 && lift < 0 && slide >= 1) { if (!still) Pose(); still = true; return; }
            still = false;
            Pose();
        }

        float top = RealCrate.High, restY = RealCrate.High, liftTop = RealCrate.High, liftFrom = RealCrate.High, liftPace = 1;

        /// <summary>O segundo braço, e a palete: empilha a caixa fechada, diz quando a palete vai, e traz outra vazia.</summary>
        void Stack(float dt)
        {
            if (lift >= 0)
            {
                lift += dt * liftPace;
                if (shut != null && lift >= Drop)
                {
                    shut.t.SetParent(pallet, false);
                    (shut.t.localPosition, shut.t.localRotation, shut.t.localScale) = (shut.size.OnPalletAt(stacked.Count), Quaternion.identity, Vector3.one);
                    stacked.Add(shut);
                    shut = null;
                    idle = 0;
                }
                if (lift >= Round) (lift, restY) = (-1, liftTop);
                return;
            }
            if (pallet == null)
            {
                // A nova só avança depois de a empilhadora recuar com a outra.
                if (awayPallet && (awayPallet.position - LoadWorld).sqrMagnitude < 1.7f) return;
                pallet = body.Pallet();
                slide = 0;
            }
            if (slide < 1) { slide = Mathf.Min(1, slide + dt / 2.2f); return; }
            if (stacked.Count > 0 && !leaving)
            {
                idle += dt;
                leaving = call || stacked.Count >= Mathf.Min(Per, stacked[0].size.OnPallet) || shut != null && shut.size != stacked[0].size || idle >= PalletPatience || Serves();
            }
            call = false;
            if (leaving || shut == null) return;
            (lift, liftFrom) = (0, body.Lift.y);
            body.FitStack(shut.size);
            // Passa por cima das que já lá estão, também das da mesma camada.
            float stand = Mathf.Max(BeltPath.Top, RealCrate.PalletFloor + (stacked.Count == 0 ? 0 : stacked.Max(c => c.t.localPosition.y + c.size.H)));
            liftTop = Mathf.Min(RealCrate.High + 0.03f, stand + shut.size.H + 0.04f);
            liftPace = Pace(liftTop);
        }

        static float Ease(float a, float b, float u) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, u));

        void Lay(PartItem i, int n)
        {
            Fit(now, i, out bool turned);
            (i.t.localPosition, i.t.localRotation, i.t.localScale) = (Nest(now, i, n), Quaternion.Euler(0, i.twist + (turned ? 90 : 0), 0), Vector3.one * PartItem.Scale);
        }

        /// <summary>Faz a caixa fechada e guarda as peças lá dentro, escondidas.</summary>
        void Close(Carton c, Transform into)
        {
            c.t = body.Shut(c.size, into);
            foreach (var i in c.items) { i.t.SetParent(c.t, false); i.t.localPosition = Vector3.up * 0.1f; i.t.gameObject.SetActive(false); }
        }

        void Pose()
        {
            if (box != null)
            {
                float along = step switch
                {
                    Step.Entra => Mathf.Lerp(RealCrate.BoxIn, RealCrate.BoxFill, Ease(0, Rolled, t)),
                    Step.Sai => Mathf.Lerp(RealCrate.BoxFill, RealCrate.BoxOut, Ease(0, Going, t)),
                    _ => RealCrate.BoxFill
                };
                box.localPosition = PackBody.At(along);
                body.Shut(box, step == Step.Fecha ? t / Shutting : step is Step.Espera or Step.Sai ? 1 : 0, step == Step.Sai && t > Going * 0.5f, step == Step.Entra ? Ease(Rolled, Coming, t) : 1);
            }
            bool big = PackBody.Big(now);
            Vector3 home = new Vector3(0, top, RealCrate.PickZ), hand = home;
            float yaw = 0;
            if (arm >= 0)
            {
                var i = held ?? inside[inside.Count - 1];
                int n = held != null ? inside.Count : inside.Count - 1;
                Fit(now, i, out bool turned);
                i.Halves(out float along, out float across);
                Vector3 nest = Nest(now, i, n), pick = new Vector3(0, BeltPath.Top + i.HalfHeight, RealCrate.PickZ), put = new Vector3(RealCrate.BoxFill, BeltPath.Top, RealCrate.Track) + nest;
                // As ventosas agarram a peça onde lhes dá jeito para depois não tocarem nas paredes da caixa.
                var off = new Vector3(nest.x - Hook(nest.x, turned ? along : across, now.InW / 2, big), 0, nest.z - Hook(nest.z, turned ? across : along, now.InD / 2, big));
                float over = Ease(Over, Lower, arm), end = turned ? 90 : 0, spin = end * over;
                var piece = Vector3.Lerp(pick, put, over);
                float low = held != null ? Mathf.Lerp(Mathf.Lerp(from, pick.y + i.HalfHeight, Ease(0, Down, arm)), top, Ease(Grip, Up, arm)) : top;
                float y = Mathf.Lerp(low, put.y + i.HalfHeight, Ease(Lower, Drop, arm));
                if (held == null) y = Mathf.Lerp(put.y + i.HalfHeight, top, Ease(Drop, Away, arm));
                var on = piece - Quaternion.Euler(0, spin - end, 0) * off;
                hand = held != null ? Vector3.Lerp(home, on, Ease(0, Down, arm)) : Vector3.Lerp(put - off, home, Ease(Away, Round, arm));
                hand.y = y;
                yaw = held != null ? spin : end * (1 - Ease(Away, Round, arm));
                if (held != null) held.t.SetPositionAndRotation(go.transform.TransformPoint(PackBody.Point(piece.x, arm < (Down + Grip) / 2 ? pick.y : y - i.HalfHeight, piece.z)), Dir.Yaw(rot) * Quaternion.Euler(0, held.twist + spin, 0));
            }
            // O segundo braço.
            restY = Mathf.MoveTowards(restY, Mathf.Max(liftTop, BeltPath.Top + now.H + 0.1f), 0.01f);
            Vector3 rest = new Vector3(RealCrate.BoxOut, restY, RealCrate.Track), grab = rest;
            if (lift >= 0)
            {
                var c = shut ?? stacked[stacked.Count - 1];
                var put = new Vector3(RealCrate.PalletX, RealCrate.PalletFloor + c.size.H, RealCrate.PalletZ) + c.size.OnPalletAt(shut != null ? stacked.Count : stacked.Count - 1);
                float on = BeltPath.Top + c.size.H;
                rest.y = liftTop;
                grab = shut != null ? Vector3.Lerp(rest, put, Ease(Over, Lower, lift)) : Vector3.Lerp(put, rest, Ease(Away, Round, lift));
                grab.y = shut == null ? Mathf.Lerp(put.y, liftTop, Ease(Drop, Away, lift)) : Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(liftFrom, on, Ease(0, Down, lift)), liftTop, Ease(Grip, Up, lift)), put.y, Ease(Lower, Drop, lift));
                if (shut != null && lift > Grip) shut.t.localPosition = PackBody.Point(grab.x, grab.y - c.size.H, grab.z);
            }
            if (pallet && slide < 1) pallet.localPosition = PackBody.PalletAt(Ease(0, 1, slide));
            else if (pallet) pallet.localPosition = PackBody.PalletAt(1);
            body.Move(hand, yaw, grab, moved, step == Step.Sai ? t / Going : 0, Stuck ? 2 : leaving ? 1 : 0);
        }

        /// <summary>
        /// Onde fica o meio da garra, num dos eixos da caixa, para largar uma peça com o meio em n: ao meio dela se couber, e
        /// senão com as ventosas de um lado.
        /// </summary>
        static float Hook(float n, float half, float room, bool big)
        {
            float cup = big ? RealCrate.Wide : RealCrate.Near, free = Mathf.Max(0, room - cup - (big ? RealCrate.WideEdge : 0.032f)), h = Mathf.Clamp(n, -free, free);
            if (Mathf.Abs(n - h) < half - (big ? 0.03f : 0.02f) && (big || half > 0.05f)) return h;
            return Mathf.Clamp(n - (n < 0 ? -cup : cup), -free, free);
        }
        /// <summary>Para os ensaios: onde estão as ventosas dos dois braços, no mundo, a caixa que se enche e a que se empilha.</summary>
        internal Vector3 Cups => go.transform.TransformPoint(PackBody.Point(body.Hand.x, body.Hand.y, body.Hand.z));
        internal Vector3 Stacker => go.transform.TransformPoint(PackBody.Point(body.Lift.x, body.Lift.y, body.Lift.z));
        internal Vector3? Filling => box && step == Step.Enche ? box.position : (Vector3?)null;
        internal BoxSize Now => now;
        internal IEnumerable<Transform> OnPallet => stacked.Select(c => c.t);
        internal Transform Lifted => lift > Grip ? shut?.t : null;

        // ---------- A empilhadora ----------

        internal override bool Waiting => leaving && lift < 0 && pallet;
        Vector2Int Side => Dir.Cell(rot + 1);
        internal override Vector2Int Before => cell + Side * 2;
        internal override Vector2Int Stand => cell + Side * 3;
        internal override float Facing => (rot + 3 & 3) * 90;
        internal override Vector3 LoadWorld => go.transform.TransformPoint(PackBody.PalletAt(1));

        internal override RawLoad TakeAway()
        {
            // A que lá ia já devia ter sido paga.
            if (away != null) Pay(ref away);
            if (awayPallet) Object.Destroy(awayPallet.gameObject);
            (away, awayPallet, stacked, pallet, leaving, idle, still) = (stacked, pallet, new List<Carton>(), null, false, 0, false);
            float high = away.Max(c => c.t.localPosition.y + c.size.H);
            return new RawLoad(awayPallet, RealCrate.PalletSide, RealCrate.PalletSide, high, "Palete");
        }

        internal override void Sold()
        {
            if (away != null) Pay(ref away);
            if (awayPallet) Object.Destroy(awayPallet.gameObject);
            awayPallet = null;
        }

        internal override void Back()
        {
            if (away == null) return;
            // Se entretanto já há caixas na palete nova, esta fica paga.
            if (stacked.Count > 0 || lift >= 0) { Sold(); return; }
            if (pallet) Object.Destroy(pallet.gameObject);
            (stacked, pallet, away, awayPallet, leaving, slide, still) = (away, awayPallet, null, null, true, 1, false);
            pallet.SetParent(go.transform, false);
            (pallet.localPosition, pallet.localRotation, pallet.localScale) = (PackBody.PalletAt(1), Quaternion.identity, Vector3.one);
        }

        void Pay(ref List<Carton> of)
        {
            var all = of;
            of = null;
            var items = all.SelectMany(c => c.items).ToList();
            Earned += Game.I.DeliverBox(items, all.Count);
            foreach (var i in items) i.Destroy();
        }

        internal override void Settle()
        {
            if (held != null) { inside.Add(held); held = null; }
            var all = Closed.ToList();
            if (inside.Count > 0) all.Add(new Carton { items = inside, size = now });
            (inside, shut, stacked, away) = (new List<PartItem>(), null, new List<Carton>(), null);
            if (all.Count > 0) Pay(ref all);
            if (awayPallet) { Object.Destroy(awayPallet.gameObject); awayPallet = null; }
        }

        public override void OnRemoved()
        {
            foreach (var i in Pieces.Concat(inside).Concat(Closed.SelectMany(c => c.items)).ToList()) i.Destroy();
            if (awayPallet) Object.Destroy(awayPallet.gameObject);
            line.Clear();
            inside.Clear();
            stacked.Clear();
            (held, shut, away, arm, lift, leaving) = (null, null, null, -1, -1, false);
            base.OnRemoved();
        }

        /// <summary>Para os ensaios: peças na caixa que se enche, nas fechadas que estão cá e nas que a empilhadora leva.</summary>
        internal (int filling, int ready, int away) Packed => (Count, stacked.Sum(c => c.items.Count) + (shut?.items.Count ?? 0), away?.Sum(c => c.items.Count) ?? 0);
    }

    /// <summary>O modelo da embalagem, as caixas e as paletes dela. Entra-se pela célula do meio, de trás.</summary>
    sealed class PackBody
    {
        static readonly float[] yaws = { 0, 180, 90, -90 };
        /// <summary>O meio do modelo, a contar da célula por onde se entra.</summary>
        static readonly Vector3 Mid = new Vector3(0, 0, 0.5f);
        readonly Transform root, bridge, slide, sleeve, bridge2, slide2, sleeve2, taper, tape, joint;
        /// <summary>A garra grande e a pequena de cada braço.</summary>
        readonly Transform[] heads = new Transform[2], heads2 = new Transform[2];
        readonly Transform[] lamps = new Transform[3], pullers = new Transform[2], struts = new Transform[2];
        int lamp = -1;

        internal PackBody(Transform parent)
        {
            root = parent;
            var g = new Part.Group();
            var t = new GameObject("Embalagem").transform;
            t.SetParent(parent, false);
            t.localPosition = Mid;
            Transform Show(string n, System.Action<RealSaw.Link> make) => Part.Get("Embalagem, " + n, make).Show(t, g);
            Show("corpo", k => RealCrate.Packer(k.On));
            joint = Show("emenda", k => RealLine.Joint(k.On));
            bridge = Show("ponte", k => RealCrate.Bridge(k.On, RealCrate.FillHalf));
            bridge2 = Show("ponte das caixas", k => RealCrate.Bridge(k.On, RealCrate.StackHalf));
            (slide, slide2) = (Show("corrediça", k => RealCrate.Slide(k.On)), Show("corrediça", k => RealCrate.Slide(k.On)));
            (sleeve, sleeve2) = (Show("tubo", k => RealCrate.Sleeve(k.On)), Show("tubo", k => RealCrate.Sleeve(k.On)));
            foreach (var h in new[] { heads, heads2 }) (h[0], h[1]) = (Show("garra pequena", k => RealCrate.Head(k.On, false)), Show("garra grande", k => RealCrate.Head(k.On, true)));
            taper = Show("cabeça da fita", k => RealCrate.Taper(k.On));
            tape = Show("fita", k => RealPack.Tape(k.On));
            for (int i = 0; i < 2; i++) (pullers[i], struts[i]) = (Show("correia", k => RealCrate.Puller(k.On)), Show("veio", k => RealCrate.Strut(k.On)));
            for (int i = 0; i < 3; i++) { int n = i; (lamps[i] = Show("luz " + n, k => RealLine.Glow(k.On, n))).localPosition = RealCrate.Lamp; }
            g.Close(t.gameObject);
            Fit(BoxSize.Large);
            FitStack(BoxSize.Large);
            Move(new Vector3(0, RealCrate.High, RealCrate.PickZ), 0, new Vector3(RealCrate.BoxOut, RealCrate.High, RealCrate.Track), 0, 0, 0);
        }

        /// <summary>As ventosas dos dois braços, a contar do meio do modelo.</summary>
        internal Vector3 Hand { get; private set; }
        internal Vector3 Lift { get; private set; }
        internal static Vector3 Point(float x, float y, float z) => Mid + new Vector3(x, y, z);
        /// <summary>O fundo de uma caixa, nos rolos.</summary>
        internal static Vector3 At(float x) => Point(x, BeltPath.Top, RealCrate.Track);
        /// <summary>O fundo da palete, de baixo dos rolos (0) até ao sítio dela (1).</summary>
        internal static Vector3 PalletAt(float u) => Point(RealCrate.PalletX, RealCrate.PalletFloor, Mathf.Lerp(RealCrate.Track, RealCrate.PalletZ, u));
        /// <summary>As ventosas grandes cabem nesta caixa?</summary>
        internal static bool Big(BoxSize s) => Mathf.Min(s.InW, s.InD) >= 0.42f;

        /// <summary>Acerta a fita-cola, as correias e as garras por esta caixa.</summary>
        internal void Fit(BoxSize s)
        {
            taper.localPosition = new Vector3(RealCrate.TapeX, BeltPath.Top + s.H + 0.24f, RealCrate.Track);
            tape.localPosition = taper.localPosition;
            for (int i = 0; i < 2; i++)
            {
                int e = i == 0 ? 1 : -1;
                float at = s.D / 2 + 0.022f;
                pullers[i].localPosition = new Vector3(RealCrate.TapeX, BeltPath.Top + 0.1f, RealCrate.Track + e * at);
                struts[i].localPosition = pullers[i].localPosition + Vector3.forward * (e * 0.015f);
                struts[i].localScale = new Vector3(1, 1, e * (0.43f - at - 0.015f));
            }
            bool big = Big(s);
            for (int i = 0; i < 2; i++) heads[i].gameObject.SetActive(big == (i == 1));
        }

        internal void FitStack(BoxSize s) { for (int i = 0; i < 2; i++) heads2[i].gameObject.SetActive(Big(s) == (i == 1)); }

        internal Transform Pallet()
        {
            var b = New("Palete", root);
            var g = new Part.Group();
            Part.Get("Embalagem, palete", k => RealCrate.Pallet(k.On, default)).Show(b, g);
            g.Close(b.gameObject);
            return b;
        }

        static Transform New(string name, Transform into)
        {
            var b = new GameObject(name).transform;
            b.SetParent(into, false);
            b.gameObject.layer = into.gameObject.layer;
            return b;
        }

        /// <summary>Uma caixa já fechada.</summary>
        internal Transform Shut(BoxSize s, Transform into)
        {
            var b = New("Caixa fechada", into);
            var g = new Part.Group();
            Part.Get("Caixa fechada " + s, k => RealCrate.Shut(k.On, s.W, s.D, s.H)).Show(b, g);
            g.Close(b.gameObject);
            return b;
        }

        /// <summary>Uma caixa por encher, com as abas soltas.</summary>
        internal Transform Box(BoxSize s)
        {
            var b = New("Caixa", root);
            var g = new Part.Group();
            Part.Get("Caixa " + s, k => RealCrate.Carton(k.On, s.W, s.D, s.H)).Show(b, g);
            for (int i = 0; i < 4; i++)
            {
                bool over = i < 2;
                var f = Part.Get((over ? "Aba de cima " : "Aba de baixo ") + s, k => RealCrate.Lid(k.On, s.W, s.D, over)).Show(b, g);
                f.name = "Aba " + i;
                f.localPosition = over ? new Vector3(0, s.H, (i == 0 ? 1 : -1) * s.D / 2) : new Vector3((i == 2 ? 1 : -1) * s.W / 2, s.H, 0);
            }
            Part.Get("Fita da caixa " + s, k => RealCrate.Seal(k.On, s.W, s.D, s.H)).Show(b, g).name = "Fita";
            g.Close(b.gameObject);
            Shut(b, 0, false, 1);
            return b;
        }

        /// <summary>Fecha as abas: primeiro as de baixo e depois as de cima.</summary>
        /// <param name="spread">Sai do armário com as abas quase de pé, e cá fora abre-as. A do lado do tapete deita-se.</param>
        internal void Shut(Transform box, float u, bool sealed_, float spread)
        {
            for (int i = 0; i < 4; i++)
            {
                float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(i < 2 ? u * 2 - 1 : u * 2)), open = Mathf.Lerp(RealCrate.FlapIn, i == 1 ? RealCrate.FlapLow : RealCrate.FlapUp, spread);
                box.Find("Aba " + i).localRotation = Quaternion.Euler(0, yaws[i], 0) * Quaternion.Euler(Mathf.Lerp(open, -90, k), 0, 0);
            }
            var seal = box.Find("Fita").gameObject;
            if (seal.activeSelf != sealed_) seal.SetActive(sealed_);
        }

        /// <summary>O tubo de fora fica entre o mastro e a ponte: assim os três apanham-se sempre, em cima e em baixo.</summary>
        static float Tube(float y) => Mathf.Lerp(1.4f, 2, Mathf.InverseLerp(0.35f, RealCrate.High, y));

        internal void Move(Vector3 hand, float yaw, Vector3 lift, float moved, float taping, int light)
        {
            (Hand, Lift) = (hand, lift);
            bridge.localPosition = new Vector3(0, RealCrate.BeamY, hand.z);
            slide.localPosition = new Vector3(hand.x, RealCrate.BeamY, hand.z);
            sleeve.localPosition = new Vector3(hand.x, Tube(hand.y), hand.z);
            foreach (var h in heads) (h.localPosition, h.localRotation) = (hand, Quaternion.Euler(0, yaw, 0));
            bridge2.localPosition = new Vector3(RealCrate.StackMid, RealCrate.BeamY, lift.z);
            slide2.localPosition = new Vector3(lift.x, RealCrate.BeamY, lift.z);
            sleeve2.localPosition = new Vector3(lift.x, Tube(lift.y), lift.z);
            foreach (var h in heads2) h.localPosition = lift;
            if (taping > 0) tape.localRotation = Quaternion.Euler(0, 0, -taping * 540);
            joint.localPosition = RealLine.JointAt(moved, -1, RealCrate.BeltEnd, out var q);
            joint.localRotation = q;
            if (light == lamp) return;
            lamp = light;
            for (int i = 0; i < 3; i++) lamps[i].gameObject.SetActive(i == light);
        }

        /// <summary>Para a fotografia: a trabalhar, com uma caixa aberta e outra na palete.</summary>
        internal void Example()
        {
            var box = Box(BoxSize.Large);
            box.localPosition = At(RealCrate.BoxFill);
            var on = Pallet();
            on.localPosition = PalletAt(1);
            Shut(BoxSize.Large, on).localPosition = BoxSize.Large.OnPalletAt(0);
        }
    }
}
