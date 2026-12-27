using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Plan = Factory.RealBuffer.Plan;

namespace Factory
{
    /// <summary>O que o pulmão faz às peças. Vai em número para o ficheiro: os novos entram no fim.</summary>
    public enum RackMode { Automatico, Guardar, Devolver }

    /// <summary>As medidas de fora da estante, em centímetros do chão da fábrica: uma célula são 100.</summary>
    public readonly struct RackSize
    {
        public readonly int length, width, height;
        public RackSize(int length, int width, int height) =>
            (this.length, this.width, this.height) = (Mathf.Clamp(length, 100, 300), Mathf.Clamp(width, 100, 300), Mathf.Clamp(height, 150, 500));
        public static readonly int[] Sides = { 100, 150, 200, 250, 300 }, Heights = { 150, 200, 230, 300, 350, 400, 450, 500 };
        public static readonly RackSize First = new RackSize(200, 200, 230);
        /// <summary>Células que ocupa, com o tapete ao lado e o elevador à entrada: ao comprido e de lado.</summary>
        public int CellsLong => 1 + Mathf.CeilToInt(length / 100f - 0.001f);
        public int CellsWide => 1 + Mathf.CeilToInt(width / 100f - 0.001f);
        /// <summary>Andares por onde passa: o de cima só conta quando chega à laje dele.</summary>
        public int Floors { get { float up = height / 100f - (Lift.LevelHeight - 0.14f); return up <= 0.001f ? 1 : 1 + Mathf.CeilToInt(up / Lift.LevelHeight); } }
        internal Plan For(Vector3 piece) => new Plan(length / 100f, width / 100f, height / 100f, piece);
    }

    /// <summary>
    /// O pulmão: uma estante de rolos à medida, ao lado de um tapete. Guarda peças quando a linha à frente está parada e devolve-as
    /// quando volta a haver lugar. O elevador leva uma peça por fila em cada viagem, todas para a mesma prateleira; em cada fila sai primeiro
    /// a última que entrou. Enquanto sobe, a peça seguinte já entra na mesa.
    /// As prateleiras acertam-se sozinhas, com ele vazio, à maior das últimas peças que chegaram. O desenho é o RealBuffer.
    /// </summary>
    public sealed class BufferRack : Entity, IEmitter
    {
        /// <summary>O máximo de peças, por mais pequenas que sejam.</summary>
        public const int Most = 300;
        const float Speed = 1, Apart = 0.06f, Mid = RealBuffer.LiftZ, Lane = RealBuffer.Lane, Clear = 0.02f;
        /// <summary>Segundos com o tapete dele parado até começar a guardar.</summary>
        const float Patience = 0.7f;
        /// <summary>Velocidades em m/s e arranques em m/s2: rolos e tiras, elevador, e as tiras a subir. E quanto espera por mais uma peça antes de subir.</summary>
        const float Quick = 2, Push = 6, LiftTop = 2.2f, LiftPush = 3, Pop = 0.3f, Linger = 0.8f;
        public static readonly string[] Modes = { "Automático", "Só guardar", "Devolver tudo" };

        /// <summary>Uma peça: o meio dela em baixo, nas medidas do modelo, com a altura a contar dos rolos.</summary>
        sealed class Go
        {
            public PartItem item;
            public Vector3 at;
            public float half, wide;
            public int shelf, lane = -1;
            public float to, v;
            public St st;
            public bool moving;
        }
        /// <summary>Por onde anda: na linha ou guardada, a entrar na mesa, à espera nela, a ir para a fila dela, a assentar, na plataforma, a entrar na prateleira, a sair dela, a voltar para a mesa e a pousar nela.</summary>
        enum St { Quieta, Entra, Pronta, Vai, Assenta, Leva, Mete, Tira, Volta, Pousa }
        /// <summary>O elevador: a carregar (ou a descer para isso, ou sem nada), a subir, a meter, a ir buscar, a tirar, a trazer e a descarregar.</summary>
        enum Do { Carrega, Sobe, Mete, Busca, Tira, Traz, Descarrega }

        public readonly Vector2Int cell;
        public readonly int rot;
        public readonly RackSize size;
        readonly int paid;
        public RackMode Mode { get; private set; }

        /// <summary>A peça maior para que as prateleiras estão acertadas, em metros.</summary>
        Vector3 fit;
        Plan plan;
        RackBody body;
        /// <summary>As guardadas, pela ordem em que entraram, e cada fila com as suas.</summary>
        readonly List<Go> kept = new List<Go>();
        List<Go>[,] rows;
        /// <summary>As que vão no tapete dele, com a da frente primeiro.</summary>
        readonly List<Go> line = new List<Go>();
        PartItem reserved;
        /// <summary>A que acabou de sair: a seguinte não lhe toca enquanto ela estiver perto.</summary>
        PartItem gone;
        /// <summary>O tamanho das últimas peças que chegaram.</summary>
        readonly List<Vector3> sizes = new List<Vector3>();
        bool keeping;
        /// <summary>As que estão na mesa, no elevador ou a entrar e a sair das prateleiras.</summary>
        readonly List<Go> work = new List<Go>();
        Do act;
        /// <summary>A viagem: a prateleira, e a última fila já ocupada na plataforma (enchem-se da mais longe para a mais perto).</summary>
        int trip = -1, taken;
        /// <summary>A viagem já não leva mais; e as tiras da mesa estão em cima.</summary>
        bool leave, raised;
        Entity next;
        float still, speed, idle;
        long asked = -1000;

        public Vector2Int OutCell => cell + Dir.Cell(rot) * size.CellsLong;
        public Vector2Int FeedCell => cell - Dir.Cell(rot);
        public override int Refund => paid;
        public override bool Leaving => next != null;
        /// <summary>Quantas tem, quantas cabem iguais à de medida, e o que leva no tapete.</summary>
        public int Kept => kept.Count;
        public int Room => Mathf.Max(kept.Count, Mathf.Min(Most, plan.Count));
        public int Riding => line.Count + work.FindAll(g => g.st != St.Tira).Count;
        public bool Busy => act != Do.Carrega || work.Count > 0 || line.Count > 0 && still <= 0;
        /// <summary>O tapete dele está parado por não haver lugar à saída.</summary>
        public bool Blocked => still > Patience;
        /// <summary>Parado e já sem lugar para mais nenhuma.</summary>
        public bool Full => Blocked && work.Count == 0 && (Mode == RackMode.Devolver || kept.Count >= Most || line.Count > 0 && Slot(Box(line[line.Count - 1].item)) == null);
        public bool Storing => work.Count > 0 && !Giving;
        public bool Giving => act >= Do.Busca || Any(St.Volta, St.Pousa);
        bool Any(St a, St b) => work.Exists(g => g.st == a || g.st == b);
        /// <summary>Tamanho da peça maior que agora cabe nas prateleiras, nas medidas das peças.</summary>
        public Vector3 Fit => fit / PartItem.Scale;

        // ---------- Sítio ----------

        /// <summary>As células no andar dele. A primeira é por onde as peças entram; o tapete segue a direito e a estante fica à esquerda.</summary>
        public static List<Vector2Int> Footprint(Vector2Int cell, int rot, RackSize s)
        {
            var l = new List<Vector2Int>();
            for (int j = 0; j < s.CellsWide; j++) for (int i = 0; i < s.CellsLong; i++) l.Add(cell + Dir.Cell(rot) * i + Dir.Cell(rot + 3) * j);
            return l;
        }
        /// <summary>As dos andares de cima por onde passa: só a estante. Onde não há piso não conta.</summary>
        public static List<Vector2Int> Above(Vector2Int cell, int rot, RackSize s)
        {
            var l = new List<Vector2Int>();
            for (int n = 1; n < s.Floors; n++)
                for (int j = 1; j < s.CellsWide; j++) for (int i = 0; i < s.CellsLong; i++)
                {
                    var c = FactoryGrid.On(n, cell + Dir.Cell(rot) * i + Dir.Cell(rot + 3) * j);
                    if (FactoryGrid.Inside(c)) l.Add(c);
                }
            return l;
        }
        /// <summary>As células mudam quando se compra ou se devolve um piso por cima.</summary>
        internal void Sit()
        {
            cells.Clear();
            cells.AddRange(Footprint(cell, rot, size));
            cells.AddRange(Above(cell, rot, size));
        }
        /// <summary>Passa por este andar, que não é o dele.</summary>
        public bool Pierces(int level) => cells.Exists(c => FactoryGrid.Level(c) == level) && FactoryGrid.Level(cell) != level;
        /// <summary>A estante toca nos tubos do teto?</summary>
        public static bool HighAt(Vector2Int at, Vector2Int cell, int rot, RackSize s) => s.height > 210 && Footprint(cell, rot, s).IndexOf(at) >= s.CellsLong;

        /// <summary>Buraco que precisa nos pisos de cima, em x e z do mundo.</summary>
        public Rect Hole
        {
            get
            {
                Vector3 a = World(new Vector3(0.02f, 0, -1.02f)), b = World(new Vector3(-size.width / 100f - 0.02f, 0, size.length / 100f + 0.02f));
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
            }
        }

        /// <summary>Das medidas do modelo para o mundo.</summary>
        Vector3 World(Vector3 p) => FactoryGrid.World(cell) + Dir.World(rot) * (p.z + 0.5f) + Dir.World(rot + 1) * (p.x - 0.5f) + Vector3.up * p.y;

        // ---------- Montar ----------

        static readonly Vector3 Cube = Vector3.one * PartItem.Scale;

        public BufferRack(Vector2Int cell, int rot, RackSize size, Transform parent, int? cost = null, Vector3? made = null)
        {
            (this.cell, this.rot, this.size, paid) = (cell, rot & 3, size, cost ?? Price(size));
            Sit();
            go = new GameObject("Pulmão");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = FactoryGrid.World(cell);
            go.transform.localRotation = Dir.Yaw(rot);
            Shelve(made ?? Cube);
        }

        public static int Price(RackSize s) => Balance.RackPrice(s.length / 100f * s.width / 100f * s.height / 100f);

        /// <summary>Acerta as prateleiras a peças deste tamanho. Só com a estante vazia.</summary>
        void Shelve(Vector3 piece)
        {
            string had = body == null ? null : plan.Key;
            (fit, plan) = (piece, size.For(piece));
            rows = new List<Go>[plan.Shelves, plan.Lanes];
            for (int i = 0; i < plan.Shelves; i++) for (int j = 0; j < plan.Lanes; j++) rows[i, j] = new List<Go>();
            if (had == plan.Key) return;
            taken = plan.Lanes;
            var old = body;
            body = new RackBody(go.transform, plan, size.Floors > 1);
            if (old != null) { body.From(old); old.Dispose(); }
            FactoryGrid.Paint(go, FactoryGrid.Level(cell));
        }

        /// <summary>Só o aspeto, para as fotografias e para o que se tem na mão.</summary>
        public static void Look(RackSize s, Transform root) => new RackBody(root, s.For(Cube), false).Look(true);

        /// <summary>Quantas destas peças cabem numa estante com estas medidas.</summary>
        public static int CountOf(RackSize s, PartShape p) => Mathf.Min(Most, s.For(p.size * PartItem.Scale).Count);

        public void Set(RackMode m) => Mode = m;

        // ---------- Gravar ----------

        internal BufferRack(FactoryData.RackData d, Vector2Int cell, int rot, Transform parent)
            : this(cell, rot, new RackSize(d.length, d.width, d.height), parent, Mathf.Max(0, d.paid), Sound(d.fit) ? d.fit : Cube)
        {
            id = d.id;
            Mode = (RackMode)Mathf.Clamp(d.mode, 0, Modes.Length - 1);
            var read = new PartShape[d.shapes?.Count ?? 0];
            foreach (var p in d.parts ?? new List<FactoryData.RackPart>())
            {
                if (p.s < 0 || p.s >= read.Length) continue;
                var g = Make(new PartItem(read[p.s] ??= ShapeText.Read(d.shapes[p.s]), parent) { twist = p.twist });
                (g.item.Heat, g.item.share) = (p.heat, p.share);
                if (p.lane >= 0 && p.lane < plan.Lanes && p.shelf >= 0 && p.shelf < plan.Shelves && kept.Count < Most && Behind(rows[p.shelf, p.lane], g) is float to) { (g.shelf, g.lane, g.to) = (p.shelf, p.lane, to); Keep(g); }
                else if (p.lane < 0) { g.at = new Vector3(Lane, 0, p.z); line.Add(g); Put(g); }
                else g.item.Destroy();
            }
            Uncover();
        }
        static bool Sound(Vector3 v) => v.x > 0.001f && v.y > 0.001f && v.z > 0.001f && v.x < 3 && v.y < 3 && v.z < 3;

        /// <summary>O que se guarda dele. A que o elevador leva conta como já arrumada, e a que ia a sair volta um pouco atrás.</summary>
        internal FactoryData.RackData Data(Vector2Int at)
        {
            var d = new FactoryData.RackData { cell = at, rot = rot, length = size.length, width = size.width, height = size.height, mode = (int)Mode, paid = paid, id = id, fit = fit };
            var seen = new Dictionary<PartShape, int>();
            var texts = new Dictionary<string, int>();
            void Add(Go g, int shelf, int lane, float z)
            {
                if (!seen.TryGetValue(g.item.Shape, out int s))
                {
                    string t = ShapeText.Of(g.item.Shape);
                    if (!texts.TryGetValue(t, out s)) { texts[t] = s = d.shapes.Count; d.shapes.Add(t); }
                    seen[g.item.Shape] = s;
                }
                d.parts.Add(new FactoryData.RackPart { s = s, shelf = shelf, lane = lane, z = z, heat = g.item.Heat, share = g.item.share, twist = g.item.twist });
            }
            foreach (var g in kept) Add(g, g.shelf, g.lane, 0);
            foreach (var g in work)
                if (g.st == St.Tira) continue;
                else if (g.lane >= 0) Add(g, g.shelf, g.lane, 0);
                else if (Open(Box(g.item)) is var (shelf, lane, _)) Add(g, shelf, lane, 0);
            float front = Last + 9;
            foreach (var g in line) Add(g, 0, -1, Mathf.Min(g.at.z, Rest(g.half, ref front)));
            return d;
        }

        // ---------- Onde cabe ----------

        static Go Make(PartItem i)
        {
            i.offset = Vector3.zero;
            i.Halves(out float along, out float across);
            return new Go { item = i, half = along, wide = across };
        }
        static Vector3 Box(PartItem i) { i.Halves(out float along, out float across); return new Vector3(across, i.HalfHeight, along) * 2; }

        /// <summary>Até onde vai o meio de uma peça que entre agora nesta fila, ou null se já não cabe.</summary>
        float? Behind(List<Go> row, Go g) => Behind(row, g.half);
        float? Behind(List<Go> row, float half)
        {
            float back = row.Count == 0 ? plan.Back : row[row.Count - 1].to - row[row.Count - 1].half - Plan.Gap;
            return back - half * 2 < Plan.First - 0.0005f ? null : back - half;
        }
        bool Holds(Vector3 box) => box.x <= fit.x + 0.001f && box.y <= fit.y + 0.001f;

        /// <summary>O lugar para esta peça: na prateleira mais baixa, na fila mais perto. Null se não há.</summary>
        (int shelf, int lane, float to)? Slot(Vector3 box)
        {
            return kept.Count + work.Count >= Most || !Holds(box) ? null : Open(box);
        }
        (int shelf, int lane, float to)? Open(Vector3 box)
        {
            for (int i = 0; i < plan.Shelves; i++) for (int j = 0; j < plan.Lanes; j++) if (Behind(rows[i, j], box.z / 2) is float to) return (i, j, to);
            return null;
        }
        /// <summary>Com a estante vazia, as prateleiras mudam para o tamanho desta peça se assim couber, ou se couberem bem mais.</summary>
        bool Better(Vector3 box) => Better(box, out _);
        bool Better(Vector3 box, out Vector3 to)
        {
            to = box;
            if (kept.Count > 0 || work.Count > 0) return false;
            // Numa linha com tamanhos misturados, contam todos.
            foreach (var s in sizes) to = Vector3.Max(to, s);
            var p = size.For(to);
            if (p.Count == 0) p = size.For(to = box);
            return p.Count > 0 && (!Holds(box) || !Holds(to) || p.Count > plan.Count * 1.2f && plan.Count < Most);
        }
        bool Storable(Vector3 box) => Better(box) || Slot(box) != null;

        // ---------- Entrar e sair ----------

        float Last => size.CellsLong - 1;
        /// <summary>Onde para uma peça com a fila toda parada à frente dela.</summary>
        float Rest(float half, ref float front) { float z = Mathf.Min(Last - Clear - half, front - half); front = z - half - Apart; return z; }
        /// <summary>Até onde pode ir a frente da primeira peça: a que acabou de sair pode ter ficado parada à porta.</summary>
        float Outside()
        {
            if (gone == null) return Last + 9;
            Vector3 far = gone.t ? gone.t.position - World(Vector3.zero) : Vector3.one * 99;
            float on = Vector3.Dot(far, Dir.World(rot)), side = Mathf.Abs(Vector3.Dot(far, Dir.World(rot + 1)) - Lane);
            gone.Halves(out float along, out float across);
            if (on > Last + 2 || on < Last - 0.5f || side > across + 0.35f || Mathf.Abs(far.y) > 1.2f) { gone = null; return Last + 9; }
            return on - along - Apart;
        }
        /// <summary>No tapete dele ainda cabe mais uma, sem ficar em cima da mesa do elevador?</summary>
        bool Fits(float half)
        {
            float front = Outside();
            // A que já tem lugar lá fora pode parar logo à saída: um tapete com a fila cheia não anda.
            if (next != null && line.Count > 0) front = Last - line[0].half - Apart;
            for (int i = next != null ? 1 : 0; i < line.Count; i++) Rest(line[i].half, ref front);
            return Rest(half, ref front) - half >= Clear;
        }
        /// <summary>A mesa está livre: nem peças em cima, nem o elevador a usá-la.</summary>
        bool Free => reserved == null && (line.Count == 0 || line[line.Count - 1].at.z - line[line.Count - 1].half >= Clear);
        bool Table => raised || act == Do.Descarrega || work.Exists(g => g.st is St.Entra or St.Pronta or St.Volta or St.Pousa || g.st == St.Vai && g.at.x + g.wide > 0.05f);

        enum Way { Espera, Passa, Guarda }
        Way Decide(float half, Vector3 box)
        {
            if (off || reserved != null || Table) return Way.Espera;
            bool store = Mode == RackMode.Guardar && Storable(box);
            if (!store && Fits(half))
                return line.Count == 0 || line[line.Count - 1].at.z - line[line.Count - 1].half - Apart > -1 + half ? Way.Passa : Way.Espera;
            if (!store) store = Mode == RackMode.Automatico && Blocked && Storable(box);
            return store && act < Do.Busca && Free ? Way.Guarda : Way.Espera;
        }

        public bool EmitsTo(Vector2Int c, int dir) => dir == rot && c == OutCell;
        public override bool IsInput(Vector2Int c, int dir) => c == cell && dir == rot;
        public override bool CanEnter(Vector2Int c, int dir) => IsInput(c, dir) && Decide(fit.z / 2, fit) != Way.Espera;
        public override bool HasRoom(PartItem i, Vector2Int c, int dir)
        {
            if (!IsInput(c, dir)) return false;
            asked = Game.I.Steps;
            var box = Box(i);
            return Decide(box.z / 2, box) != Way.Espera;
        }
        /// <summary>Há uma peça à porta.</summary>
        bool Waiting => Game.I.Steps - asked < 25;

        public override void Reserve(PartItem i, Vector2Int c)
        {
            var box = Box(i);
            keeping = Decide(box.z / 2, box) == Way.Guarda;
            if (keeping && Better(box, out var to)) Shelve(to);
            reserved = i;
        }
        public override void Unreserve(PartItem i) { if (reserved == i) reserved = null; }

        public override void Enter(PartItem i, Vector2Int c, int dir, float overshoot)
        {
            reserved = null;
            var g = Make(i);
            sizes.Add(Box(i));
            if (sizes.Count > 12) sizes.RemoveAt(0);
            g.at = new Vector3(Lane, 0, -1 + overshoot);
            if (keeping && Slot(Box(i)) != null) { (g.st, g.v) = (St.Entra, Speed); work.Add(g); }
            else line.Add(g);
            keeping = false;
            Put(g);
        }

        public override void OnRemoved()
        {
            if (next != null && !next.removed && line.Count > 0) next.Unreserve(line[0].item);
            next = null;
            foreach (var g in line) g.item.Destroy();
            foreach (var g in kept) g.item.Destroy();
            foreach (var g in work) if (g.st != St.Tira) g.item.Destroy();
            line.Clear();
            kept.Clear();
            work.Clear();
            body.Dispose();
        }

        // ---------- Andamento ----------

        void Keep(Go g)
        {
            g.at = new Vector3(plan.LaneX(g.lane), plan.Level(g.shelf), g.to);
            g.st = St.Quieta;
            kept.Add(g);
            // As que vieram no elevador já tinham o lugar marcado.
            if (!rows[g.shelf, g.lane].Contains(g)) rows[g.shelf, g.lane].Add(g);
            Put(g);
            FactoryGrid.Paint(g.item.t.gameObject, Storey.Of(g.item.t.position.y));
        }
        void Take(Go g) { kept.Remove(g); rows[g.shelf, g.lane].Remove(g); }

        /// <summary>Com muitas peças, as que ficam tapadas pelas outras não se desenham.</summary>
        void Uncover()
        {
            int top = 0;
            foreach (var g in kept) top = Mathf.Max(top, g.shelf);
            float ground = FactoryGrid.World(cell).y;
            for (int i = 0; i < plan.Shelves; i++)
            {
                // À vista de um andar, a estante aparece cortada pelo teto dele: a prateleira que fica logo abaixo também se vê de cima.
                bool open = i >= top - 1 || Storey.Of(ground + BeltPath.Top + plan.Level(i)) != Storey.Of(ground + BeltPath.Top + plan.Level(i + 1));
                for (int j = 0; j < plan.Lanes; j++)
                {
                    var row = rows[i, j];
                    for (int n = 0; n < row.Count; n++)
                    {
                        bool see = kept.Count <= 60 || open || n >= row.Count - 2;
                        if (row[n].item.t.gameObject.activeSelf != see) row[n].item.t.gameObject.SetActive(see);
                    }
                }
            }
        }

        void Put(Go g) => g.item.t.SetPositionAndRotation(World(new Vector3(g.at.x, BeltPath.Top + g.at.y + g.item.HalfHeight, g.at.z)), Dir.Yaw(rot) * Quaternion.Euler(0, g.item.twist, 0));

        /// <summary>O elevador arranca e trava devagar.</summary>
        bool Rise(float to, float dt)
        {
            float far = Mathf.Abs(to - body.height);
            speed = Mathf.Min(Mathf.MoveTowards(speed, LiftTop, dt * LiftPush), Mathf.Sqrt(2 * LiftPush * far) + 0.01f);
            body.height = Mathf.MoveTowards(body.height, to, speed * dt);
            if (Mathf.Abs(to - body.height) > 1e-4f) return false;
            (body.height, speed) = (to, 0);
            return true;
        }
        /// <summary>Leva a peça até lá, a arrancar e a travar. Devolve o que andou.</summary>
        static float Run(Go g, ref float at, float to, float dt)
        {
            float far = Mathf.Abs(to - at), was = at;
            g.v = Mathf.Min(Mathf.MoveTowards(g.v, Quick, dt * Push), Mathf.Sqrt(2 * Push * far) + 0.02f);
            at = Mathf.MoveTowards(at, to, g.v * dt);
            if (Mathf.Abs(to - at) < 1e-4f) (at, g.v) = (to, 0);
            return at - was;
        }

        public override void Tick(float dt)
        {
            if (!off || next != null) Ride(dt);
            else still = 0;
            if (!off) Lifting(dt);
            body.Lamp(off ? -1 : Full ? 2 : Blocked ? 1 : 0);
        }

        /// <summary>O tapete ao lado da estante: as peças seguem, encostam e saem.</summary>
        void Ride(float dt)
        {
            float move = Speed * dt, front = Last + 9;
            if (next != null && next.removed) next = null;
            bool any = false, table = false;
            front = Outside();
            for (int i = 0; i < line.Count; i++)
            {
                var g = line[i];
                float z = Mathf.Max(g.at.z, Mathf.Min(g.at.z + move, front - g.half)), rest = Last - Clear - g.half;
                if (i == 0)
                {
                    if (next == null && z > rest && !Ahead(g.item)) z = Mathf.Max(g.at.z, rest);
                    still = z - g.at.z < 1e-5f ? still + dt : 0;
                }
                float went = z - g.at.z;
                front = z - g.half - Apart;
                if (went > 0)
                {
                    any = true;
                    table |= g.at.z - g.half < 0;
                    int seg = Mathf.FloorToInt(g.at.z);
                    if (seg >= 0 && seg < body.belt.Length) body.Belt(seg, went);
                    if (g.at.z + g.half > seg + 1 && seg + 1 >= 0 && seg + 1 < body.belt.Length) body.Belt(seg + 1, went);
                }
                g.at.z = z;
                Put(g);
            }
            if (line.Count == 0) still = 0;
            if (table) body.roll += move;
            if (any) body.Stir();
            if (line.Count == 0 || line[0].at.z < Last || next == null) return;
            var first = line[0];
            line.RemoveAt(0);
            var to = next;
            next = null;
            // O tapete pode ter sido virado enquanto a peça saía.
            if (!to.IsInput(OutCell, rot)) { to.Unreserve(first.item); first.item.Destroy(); }
            else { to.Enter(first.item, OutCell, rot, first.at.z - Last); gone = first.item; }
        }

        /// <summary>Guarda lugar para a peça no que está à saída. Falso se não há.</summary>
        bool Ahead(PartItem item)
        {
            var e = Game.I.grid[OutCell];
            if (off || e == null || e.off || !e.HasRoom(item, OutCell, rot)) return false;
            if (!e.Takes(item, OutCell)) { e.Refuse(item, OutCell); return false; }
            e.Reserve(item, OutCell);
            next = e;
            return true;
        }

        /// <summary>Dá-lhe lugar nesta viagem. A primeira escolhe a prateleira com mais filas livres; as outras vão para a mesma, cada uma numa fila mais perto.</summary>
        bool Seat(Go g)
        {
            if (trip < 0)
            {
                int most = 0;
                for (int i = 0; i < plan.Shelves; i++)
                {
                    int n = 0;
                    for (int j = 0; j < plan.Lanes; j++) if (Behind(rows[i, j], g) != null) n++;
                    if (n > most) (most, trip) = (n, i);
                }
                if (trip < 0) return false;
            }
            for (int j = taken - 1; j >= 0; j--)
            {
                if (Behind(rows[trip, j], g) is not float to) continue;
                (g.shelf, g.lane, g.to, taken) = (trip, j, to, j);
                rows[trip, j].Add(g);
                return true;
            }
            return false;
        }
        /// <summary>Nesta viagem ainda cabe outra?</summary>
        bool More() { for (int j = taken - 1; j >= 0; j--) if (Behind(rows[trip, j], fit.z / 2) != null) return true; return false; }
        void Fresh() => (trip, taken, leave, idle) = (-1, plan.Lanes, false, 0);

        /// <summary>É altura de ir buscar peças à estante?</summary>
        bool Wanted => kept.Count > 0 && reserved == null && Mode != RackMode.Guardar && Fits(kept[kept.Count - 1].half) && (Mode == RackMode.Devolver || !Waiting && still <= 0);
        /// <summary>Vai buscar a da frente de cada fila, na prateleira da última que entrou.</summary>
        void Fetch()
        {
            (act, speed, trip) = (Do.Busca, 0, kept[kept.Count - 1].shelf);
            for (int j = 0; j < plan.Lanes; j++)
            {
                var row = rows[trip, j];
                if (row.Count == 0) continue;
                var g = row[row.Count - 1];
                (g.st, g.moving, g.v) = (St.Tira, false, 0);
                g.item.t.gameObject.SetActive(true);
                work.Add(g);
            }
        }

        void Lifting(float dt)
        {
            const float up = RealSorter.Up - 1e-4f, down = RealSorter.Down + 1e-4f;
            int n = plan.Bays;
            var lifts = body.lifts;
            // As tiras de uma fila, a contar do tapete. A fila j é o troço n - 1 - j.
            bool Raised(int to) { if (body.lift < up) return false; for (int j = 0; j <= to; j++) if (lifts[n - 1 - j] < up) return false; return true; }
            bool Flat() { foreach (float a in lifts) if (a > down) return false; return true; }
            if (act != Do.Carrega || work.Count > 0 || body.height > 0 || body.lift > RealSorter.Down || !Flat()) body.Stir();

            switch (act)
            {
                case Do.Carrega:
                    Rise(0, dt);
                    bool some = false, coming = false, table = false;
                    foreach (var g in work)
                    {
                        some |= g.st == St.Leva;
                        coming |= g.st is St.Vai or St.Assenta || g.st == St.Pronta && g.lane >= 0;
                        table |= g.st is St.Entra or St.Pronta;
                    }
                    idle = some && !coming && !table && reserved == null ? idle + dt : 0;
                    if (some && !coming && Flat() && (leave || idle > Linger || !More())) (act, speed) = (Do.Sobe, 0);
                    else if (!work.Exists(g => g.st < St.Volta) && Wanted) Fetch();
                    break;
                case Do.Sobe:
                    if (!Rise(plan.Level(trip), dt)) break;
                    foreach (var g in work) if (g.st == St.Leva) (g.st, g.v) = (St.Mete, 0);
                    act = Do.Mete;
                    break;
                case Do.Mete:
                    // Desce assim que as peças largam a plataforma: os rolos da estante levam-nas até ao fundo.
                    if (work.Exists(g => g.st == St.Mete && g.at.z - g.half < 0.01f)) break;
                    (act, speed) = (Do.Carrega, 0);
                    Fresh();
                    break;
                case Do.Busca:
                    if (!Rise(plan.Level(trip), dt)) break;
                    foreach (var g in work) if (g.st == St.Tira) g.moving = true;
                    act = Do.Tira;
                    break;
                case Do.Tira:
                    if (work.Exists(g => g.st == St.Tira)) break;
                    Uncover();
                    (act, speed) = (Do.Traz, 0);
                    break;
                case Do.Traz: if (Rise(0, dt)) act = Do.Descarrega; break;
                case Do.Descarrega:
                    Go near = null;
                    foreach (var g in work) if (g.st == St.Leva && (near == null || g.lane < near.lane)) near = g;
                    if (near == null)
                    {
                        if (work.Exists(g => g.st == St.Volta && g.at.x - g.wide < 0.03f) || !Flat()) break;
                        act = Do.Carrega;
                        Fresh();
                    }
                    else if (Any(St.Volta, St.Pousa)) break;
                    // Já não fazem falta à frente: voltam para o lugar delas, para o elevador ficar livre.
                    else if (Mode == RackMode.Guardar || Mode == RackMode.Automatico && Waiting && still > Patience * 2)
                    {
                        if (!Flat()) break;
                        foreach (var g in work) if (g.st == St.Leva) rows[g.shelf, g.lane].Add(g);
                        (act, speed) = (Do.Sobe, 0);
                    }
                    else if (Free && Fits(near.half)) (near.st, near.moving, near.v) = (St.Volta, false, 0);
                    break;
            }

            bool lifted = false;
            var need = body.need;
            System.Array.Clear(need, 0, n);
            for (int i = work.Count - 1; i >= 0; i--)
            {
                var g = work[i];
                int bay = n - 1 - g.lane;
                switch (g.st)
                {
                    case St.Entra:
                        body.roll += Run(g, ref g.at.z, Mid, dt);
                        if (g.at.z == Mid) g.st = St.Pronta;
                        break;
                    case St.Pronta:
                        if (g.lane < 0 && act == Do.Carrega && body.height == 0 && !leave && !Seat(g)) leave = true;
                        if (g.lane < 0) break;
                        lifted = true;
                        for (int j = 0; j <= g.lane; j++) need[n - 1 - j] = true;
                        if (Raised(g.lane)) (g.st, g.v) = (St.Vai, 0);
                        break;
                    case St.Vai:
                    case St.Volta:
                        bool into = g.st == St.Vai;
                        if (!into && !g.moving && Raised(g.lane)) g.moving = true;
                        float end = into ? plan.LaneX(g.lane) : Lane, went = into || g.moving ? Run(g, ref g.at.x, end, dt) : 0;
                        if (!into || g.at.x + g.wide > 0.05f) { lifted = true; body.slide += went; }
                        for (int j = 0; j <= g.lane; j++)
                        {
                            float edge = plan.LaneX(j) + plan.LaneWide / 2;
                            if (into ? g.at.x + g.wide < edge - plan.LaneWide : g.at.x - g.wide > edge) continue;
                            need[n - 1 - j] = true;
                            body.slides[n - 1 - j] += went;
                        }
                        if (g.at.x == end) g.st = into ? St.Assenta : St.Pousa;
                        break;
                    case St.Assenta: if (lifts[bay] < down) g.st = St.Leva; break;
                    case St.Pousa:
                        if (body.lift >= down) break;
                        work.RemoveAt(i);
                        (g.st, g.lane, g.at.y) = (St.Quieta, -1, 0);
                        line.Add(g);
                        Put(g);
                        continue;
                    case St.Mete:
                        float on = Run(g, ref g.at.z, g.to, dt);
                        if (act == Do.Mete) body.carry[bay] += on;
                        if (g.at.z != g.to) break;
                        work.RemoveAt(i);
                        Keep(g);
                        Uncover();
                        continue;
                    case St.Tira:
                        if (!g.moving) break;
                        body.carry[bay] += Run(g, ref g.at.z, Mid, dt);
                        if (g.at.z != Mid) break;
                        Take(g);
                        g.st = St.Leva;
                        break;
                }
            }
            raised = lifted;
            body.lift = Mathf.MoveTowards(body.lift, lifted ? RealSorter.Up : RealSorter.Down, dt * Pop);
            for (int i = 0; i < n; i++) lifts[i] = Mathf.MoveTowards(lifts[i], need[i] ? RealSorter.Up : RealSorter.Down, dt * Pop);
            foreach (var g in work)
            {
                g.at.y = g.st switch
                {
                    St.Mete or St.Tira => plan.Level(g.shelf),
                    St.Leva => body.height,
                    St.Vai => RealSorter.Up,
                    St.Volta when g.moving => RealSorter.Up,
                    St.Assenta or St.Volta => Mathf.Max(0, lifts[n - 1 - g.lane]),
                    _ => Mathf.Max(0, body.lift),
                };
                Put(g);
                int layer = Storey.Of(g.item.t.position.y);
                if (g.item.t.gameObject.layer != FactoryGrid.Layer(layer)) FactoryGrid.Paint(g.item.t.gameObject, layer);
            }
        }

        // ---------- Para os ensaios ----------

        internal IEnumerable<(PartItem item, Bounds box)> Everything()
        {
            Bounds Of(Go g) { var b = Box(g.item); return new Bounds(g.at + Vector3.up * b.y / 2, b); }
            foreach (var g in kept) yield return (g.item, Of(g));
            foreach (var g in line) yield return (g.item, Of(g));
            foreach (var g in work) if (g.st != St.Tira) yield return (g.item, Of(g));
        }
        internal string Doing => act.ToString();
        internal string State => $"{act} [{string.Join(" ", work.ConvertAll(g => g.st + ":" + g.lane))}] parado {still:0.0} a sair {next != null} reservada {reserved != null} fora {Outside():0.00} fila {string.Join(" ", line.ConvertAll(g => g.at.z.ToString("0.00")))} livre {Free} cabe {Fits(fit.z / 2)}";
        internal Plan Now => plan;
    }

    /// <summary>O desenho de um pulmão e o que nele se mexe. Só se acerta quando alguém o vê.</summary>
    sealed class RackBody
    {
        readonly Transform t;
        readonly Part.Group g = new Part.Group();
        readonly Plan plan;
        readonly Transform car, stripA, spliceA;
        readonly Transform[] rolls = new Transform[RealSorter.Rolls], load, stripB, spliceB, joints, lamps = new Transform[3];
        readonly RealRun chain;
        readonly Vector3 middle;
        readonly float round;
        int lamp = -2;
        bool stale = true;

        internal readonly float[] belt;
        /// <summary>Os rolos e as tiras de cada troço da plataforma, e quais têm de estar em cima.</summary>
        internal readonly float[] carry, slides, lifts;
        internal readonly bool[] need;
        internal float roll, slide, lift = RealSorter.Down, height;

        /// <param name="tall">Passa para o andar de cima: cada andar só mostra a parte dele.</param>
        internal RackBody(Transform root, Plan p, bool tall)
        {
            plan = p;
            string key = " " + p.Key;
            t = new GameObject("Modelo").transform;
            t.SetParent(root, false);
            // A origem do modelo é o canto entre o tapete, a mesa e a estante; a do pulmão é o meio da mesa.
            t.localPosition = new Vector3(-RealBuffer.Lane, 0, -RealBuffer.LiftZ);
            t.gameObject.layer = root.gameObject.layer;
            Show("corpo" + key, k => RealBuffer.Body(k.On, p));
            car = Show("plataforma" + key, k => RealBuffer.Carriage(k.On, p));
            for (int i = 0; i < rolls.Length; i++) rolls[i] = Show("rolo", k => RealSorter.Roller(k.On));
            load = new Transform[RealBuffer.Rolls * p.Bays];
            for (int i = 0; i < load.Length; i++)
            {
                load[i] = Show($"rolo {p.RollHalf:0.000}", k => RealSorter.Roller(k.On, p.RollHalf), car);
                load[i].localPosition = new Vector3(p.BayX(i / RealBuffer.Rolls), -RealSorter.RollR, (i % RealBuffer.Rolls - (RealBuffer.Rolls - 1) / 2) * RealSorter.RollPitch);
            }
            for (int i = 0; i < rolls.Length; i++) rolls[i].localPosition = new Vector3(RealBuffer.Lane, BeltPath.Top - RealSorter.RollR, RealBuffer.LiftZ + (i - (rolls.Length - 1) / 2) * RealSorter.RollPitch);
            stripA = Show("tiras", k => RealSorter.Strips(k.On));
            spliceA = Show("emendas", k => RealSorter.Splice(k.On), stripA);
            (carry, slides, lifts, need) = (new float[p.Bays], new float[p.Bays], new float[p.Bays], new bool[p.Bays]);
            for (int i = 0; i < p.Bays; i++) lifts[i] = RealSorter.Down;
            (stripB, spliceB) = (new Transform[p.Bays], new Transform[p.Bays]);
            for (int i = 0; i < p.Bays; i++)
            {
                stripB[i] = Show($"tiras {p.Reach:0.000}", k => RealSorter.Strips(k.On, p.Reach), car);
                spliceB[i] = Show("emendas", k => RealSorter.Splice(k.On), stripB[i]);
            }
            belt = new float[p.CellsZ - 1];
            joints = new Transform[belt.Length];
            for (int i = 0; i < joints.Length; i++) joints[i] = Show("grampos", k => RealLine.Joint(k.On));
            var (links, pitch) = RealBuffer.Links(p);
            chain = new RealRun("Corrente", t, "RealSteel", pitch, links, Vector3.right, new System.Action<Mold>[] { m => RealLift.ChainLink(m, pitch, 0.02f, true), m => RealLift.ChainLink(m, pitch, 0.02f, false) }, p.Chains);
            foreach (var r in chain.go.GetComponentsInChildren<Renderer>()) { g.Near(r); Crowd.Alone(r); }
            for (int i = 0; i < 3; i++) { int w = i; lamps[i] = Show("luz " + i, k => RealLine.Glow(k.On, w)); lamps[i].localPosition = RealBuffer.Lamp; }
            Pose(true);
            if (tall) g.Dress(Storey.Of, new HashSet<Transform>(lamps));
            g.Close(t.gameObject);
            var all = new Bounds(t.position, Vector3.zero);
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) all.Encapsulate(r.bounds);
            (middle, round) = (t.InverseTransformPoint(all.center), all.extents.magnitude + 0.5f);
            Lamp(-1);
            t.gameObject.AddComponent<RackLook>().body = this;
        }

        Transform Show(string n, System.Action<RealSaw.Link> make, Transform under = null) => Part.Get("Pulmão, " + n, make).Show(under ? under : t, g);

        /// <summary>As prateleiras mudaram, mas o que mexe continua onde estava.</summary>
        internal void From(RackBody o)
        {
            o.belt.CopyTo(belt, 0);
            (roll, slide, lift, height) = (o.roll, o.slide, o.lift, o.height);
        }

        internal void Dispose()
        {
            Object.Destroy(chain.Mesh);
            Object.Destroy(t.gameObject);
        }

        internal void Stir() => stale = true;
        internal void Belt(int cell, float went) => belt[cell] += went;

        /// <summary>0 verde: anda. 1 amarelo: a saída parou e ele está a guardar. 2 vermelho: já não cabe mais nada. -1 apagada.</summary>
        internal void Lamp(int which)
        {
            if (which == lamp) return;
            lamp = which;
            for (int i = 0; i < 3; i++) lamps[i].gameObject.SetActive(i == which);
        }

        internal void Look(bool now = false)
        {
            if (!stale && !now) return;
            float away = now ? 0 : Crowd.Sight(t.TransformPoint(middle), round);
            if (away == float.PositiveInfinity) return;
            stale = false;
            Pose(away < Crowd.Near + 1);
        }

        void Pose(bool near)
        {
            Quaternion a = Quaternion.Euler(roll / RealSorter.RollR * Mathf.Rad2Deg, 0, 0);
            if (near)
            {
                foreach (var r in rolls) r.localRotation = a;
                for (int i = 0; i < load.Length; i++) load[i].localRotation = Quaternion.Euler(carry[i / RealBuffer.Rolls] / RealSorter.RollR * Mathf.Rad2Deg, 0, 0);
                spliceA.localPosition = RealSorter.SpliceAt(slide, out var q);
                spliceA.localRotation = q;
                for (int i = 0; i < spliceB.Length; i++) { spliceB[i].localPosition = RealSorter.SpliceAt(slides[i], out q, plan.Reach); spliceB[i].localRotation = q; }
                for (int i = 0; i < joints.Length; i++)
                {
                    joints[i].localPosition = RealLine.JointAt(belt[i], i + 0.002f, i + 1, out q) + Vector3.right * RealBuffer.Lane;
                    joints[i].localRotation = q;
                }
                chain.Set(height, height, s => RealBuffer.ChainAt(s, plan));
            }
            car.localPosition = new Vector3(plan.Mid, BeltPath.Top + height, RealBuffer.CarZ);
            stripA.localPosition = new Vector3(RealBuffer.Lane, BeltPath.Top + lift, RealBuffer.LiftZ);
            for (int i = 0; i < stripB.Length; i++) stripB[i].localPosition = new Vector3(plan.BayX(i), lifts[i], 0);
        }
    }

    /// <summary>Acerta o desenho do pulmão uma vez por imagem.</summary>
    public sealed class RackLook : MonoBehaviour
    {
        internal RackBody body;
        void LateUpdate() => body?.Look();
    }
}
