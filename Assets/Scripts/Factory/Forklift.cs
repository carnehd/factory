using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Empilhadora. Há duas iguais, e qualquer uma faz tudo, primeiro o mais urgente: uma entrada quase vazia, depois as
    /// cargas que chegaram ao pátio, e por fim encher as entradas que ainda têm material. Nunca vão as duas à mesma coisa.
    /// Cada movimento é um passo de um guião que corre ao ritmo do jogo.
    /// </summary>
    public sealed class Forklift
    {
        const float Speed = 3.4f, TurnSpeed = 210, LiftSpeed = 1.3f;
        /// <summary>Altura dos garfos acima do chão onde a carga está, a entrar debaixo dela.</summary>
        const float Low = 0.045f;
        /// <summary>Do cimo dos garfos do modelo à altura dos garfos do jogo.</summary>
        const float Blade = 0.052f;
        /// <summary>Altura dos garfos já com a carga levantada, e a andar.</summary>
        readonly float Up = 0.14f, Travel = 0.18f;
        /// <summary>Do ponto em volta do qual roda à chapa dos garfos, onde a carga encosta, e o que o modelo está à frente desse ponto.</summary>
        readonly float plate = 0.77f, front = 0.27f, speed = Speed, turnSpeed = TurnSpeed;
        /// <summary>Altura dos garfos à frente da mesa da entrada.</summary>
        const float TableUp = 0.5f;
        static readonly Vector3 Home = new Vector3(-8, 0, -2);

        /// <summary>Os tipos que há: as duas pequenas do princípio e as seis com lugar para condutor.</summary>
        public const int Types = 8, Small = 2;
        /// <summary>Todas se juntam de graça.</summary>
        public const int Price = 0;
        static readonly float[] Plates = { 0.7f, 0.2f, 0.3f, 1, 0.2f, 0.7f };
        static readonly string[] Texts =
        {
            "Anda sempre sozinha e leva tudo a todo o lado.", "Anda sempre sozinha e leva tudo a todo o lado.",
            "A clássica, com banco e volante. Leva tudo a todo o lado.", "Alta e curta, boa em sítios apertados. Conduz-se de pé.",
            "O mastro avança para pôr a carga na estante e recolhe para andar.", "Quando a conduzes, os garfos rodam para os dois lados.",
            "Só levanta 20 cm: traz as cargas do pátio para os lugares de baixo das estantes.",
            "Só pega em bidões, que ainda não há no jogo. Por agora, só a conduzes tu."
        };
        public static string NameOf(int type) => type == 0 ? "Empilhadora amarela" : type == 1 ? "Empilhadora laranja" : RealForklift.Specs[type - Small].name;
        public static string TextOf(int type) => Texts[type];
        static readonly int[] Colours = { Pal.Yellow, Pal.Orange, Pal.Blue, Pal.Green, Pal.Red, Pal.Purple, Pal.Teal, Pal.Cream };

        public readonly int type;
        /// <summary>A cor do trajeto dela no chão e da marca nos menus. Cada uma tem a sua.</summary>
        public readonly int color;
        public Color Colour => Pal.Get(Colours[color]);
        /// <summary>Só chega aos lugares de baixo, e só leva coisas para as estantes.</summary>
        public bool Short => type == Small + (int)ForkliftKind.Rasteira;
        /// <summary>Pega em alguma coisa do que hoje há na fábrica, e consegue abastecer uma entrada?</summary>
        public bool Works => type != Small + (int)ForkliftKind.Bidões;
        public bool Feeds => Works && !Short;

        readonly Transform t, forks;
        readonly RealTruck small;
        readonly RealForklift model;
        readonly Warehouse store;
        /// <summary>Por onde o jogador quer que ela ande. Vazio, anda por onde quiser.</summary>
        public readonly TruckPath track;
        IEnumerator<bool> brain;
        RawLoad load;
        /// <summary>Lugar da estante de onde veio a carga. Fica guardado até a entregar, para poder voltar a pô-la lá.</summary>
        Shelf home;
        int homeSlot;
        float dt, yaw, waited, rude;
        /// <summary>Parada porque outra está no caminho, e qual.</summary>
        bool blocked;
        Forklift before;
        int dodges;
        readonly List<Vector2Int> route = new List<Vector2Int>();

        /// <summary>Material à espera lá fora sem estante onde caiba.</summary>
        public RawKind? Homeless { get; private set; }
        public RawLoad Load => load;
        public Vector3 Position => t.localPosition;
        /// <summary>Vezes em que não conseguiu chegar onde queria. Serve para o ensaio.</summary>
        public int Lost { get; private set; }
        /// <summary>Cargas que arrumou nas estantes e que levou às entradas.</summary>
        public int Stowed { get; private set; }
        public int Fed { get; private set; }

        public Forklift(Transform parent, Warehouse store, int type, int color, Vector3 at, float yaw)
        {
            (this.store, this.type, this.color, this.yaw) = (store, type, color, yaw);
            track = new TruckPath(store, parent, Colours[color], (color % 2 == 0 ? 1 : -1) * (0.09f + color / 2 * 0.1f));
            t = new GameObject(NameOf(type)).transform;
            t.SetParent(parent, false);
            if (type < Small) small = new RealTruck(t, true, type == 0 ? "RealYellow" : "RealRackOrange");
            else
            {
                model = new RealForklift(t, (ForkliftKind)(type - Small), Game.I.GetComponent<UnityEngine.UIElements.UIDocument>().panelSettings);
                var s = model.spec;
                (plate, speed, turnSpeed, Travel) = (Plates[type - Small], s.speed * 1.13f, 150, s.carry - Blade);
                front = plate - s.face;
                if (Short) Up = 0.09f;
            }
            // Mais à frente, para o encosto dos garfos ficar onde a carga encosta.
            Shape.localPosition = Vector3.forward * front;
            forks = new GameObject("Garfos").transform;
            forks.SetParent(t, false);
            forks.localPosition = Vector3.up * Travel;
            Sit(at);
            brain = Work().GetEnumerator();
            Show(0);
        }

        /// <summary>Dentro do armazém fechado não se desenha. Continua a trabalhar na mesma.</summary>
        internal void Hide(bool on) { if (t.gameObject.activeSelf == on) t.gameObject.SetActive(!on); }
        internal bool Hidden => !t.gameObject.activeSelf;

        Transform Shape => small != null ? small.t : model.t;

        internal void Sit(Vector3 at)
        {
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        /// <summary>Tira-a da fábrica. O que levava volta para as estantes, ou vem outra vez de camião.</summary>
        public void Remove()
        {
            Drop();
            Release();
            if (load != null)
            {
                int over = store.Store(load.kind, load.count);
                if (over > 0) store.Order(load.kind, over, load.paid);
                load.Destroy();
                load = null;
            }
            track.Clear();
            model?.Console.Dispose();
            if (model != null) Kit.DestroyTree(model.t.gameObject);
            Kit.DestroyTree(t.gameObject);
        }

        /// <summary>Outra empilhadora saiu da fábrica.</summary>
        public void Forget(Forklift f)
        {
            over.Remove(f);
            settled.Remove(f);
            if (before == f) before = null;
        }

        /// <summary>Larga tudo o que tinha guardado para si: lugares nas estantes, a carga do pátio e a entrada.</summary>
        void Drop()
        {
            aim?.Hold(aimSlot, false);
            aim = null;
            if (bayHeld >= 0) store.yard.Hold(bayHeld, false);
            if (sideHeld >= 0) store.yard.Hold(sideHeld, false);
            bayHeld = sideHeld = -1;
            route.Clear();
            wants.Clear();
            blocked = stuck = cut = working = idle = fetching = returned = entered = returning = dodging = passing = false;
            Beside = null;
            before = null;
            rude = waited = 0;
            Serving = null;
            Using = null;
            LetGo();
        }
        Shelf aim;
        int aimSlot, bayHeld = -1;
        /// <summary>O lugar do pátio para onde vai desviar uma carga.</summary>
        int sideHeld = -1;

        void HoldBay(int bay, bool on)
        {
            store.yard.Hold(bay, on);
            bayHeld = on ? bay : -1;
        }

        /// <summary>O caminho que fazia deixou de existir: volta a pensar no que fazer. Se estava lá fora, entra.</summary>
        public void Restart()
        {
            // O pátio já largou a carga que lhe estava guardada.
            bayHeld = sideHeld = -1;
            Drop();
            if (Manual) return;
            if (t.localPosition.z < FactoryGrid.StoreSouth - 0.5f) t.localPosition = Home;
            if (load != null) load.t.SetParent(forks, true);
            brain = Work().GetEnumerator();
        }

        public void Tick(float delta)
        {
            dt = delta;
            if (Still) { blocked = false; return; }
            rude -= dt;
            Vector3 was = t.localPosition;
            float wasYaw = yaw, wasUp = forks.localPosition.y;
            brain.MoveNext();
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            if (model == null) return;
            float go = Vector3.Dot(t.localPosition - was, Quaternion.Euler(0, yaw, 0) * Vector3.forward), spin = Mathf.DeltaAngle(wasYaw, yaw), rise = forks.localPosition.y - wasUp;
            gone += Mathf.Abs(spin) > 0.01f ? Mathf.Abs(spin) * Mathf.Deg2Rad * 0.8f : go;
            pace = go / dt;
            wheel = Mathf.MoveTowards(wheel, Mathf.Abs(spin) > 0.01f ? Mathf.Sign(spin) * 70 : 0, 240 * dt);
            lever = Mathf.MoveTowards(lever, Mathf.Abs(rise) < 1e-5f ? 0 : Mathf.Sign(rise), 6 * dt);
        }

        /// <summary>O que andou desde a última imagem, a rapidez, o volante e a alavanca, só para se ver.</summary>
        float gone, pace, wheel, lever, told;
        /// <summary>Quanto o mastro da retrátil está avançado, de 0 a 1.</summary>
        float arm;
        const float Arm = 0.64f;
        float Extra => model.kind == ForkliftKind.Retrátil ? arm : model.spec.rest;
        float High => forks.localPosition.y + Blade;

        /// <summary>Põe o modelo como ela está. Uma vez por imagem.</summary>
        public void Show(float time)
        {
            if (small != null) { small.Pose(High, 0); return; }
            if (Manual) return;
            model.Set(High, Extra);
            model.Steer(wheel, gone, lever, 0);
            gone = 0;
            model.Status(true, blocked || Still);
            string what = load != null ? RawLoad.Title(load.kind, load.count) : null;
            if (Driver != null) { Driver.Ride(Seat, yaw, High, Extra, Still ? 0 : pace, Doing, what, time); return; }
            if ((told -= time) > 0) return;
            told = 0.5f;
            model.Console.Show(true, false, 1, false, false, false, High, model.spec.high, Mathf.Abs(pace), what != null ? "Carga: " + what : "Garfos vazios", Doing);
        }

        // ---------- Conduzida pelo jogador ----------

        /// <summary>Quem a conduz, enquanto o jogador lá está. Null nas outras.</summary>
        public ForkliftDriver Driver { get; private set; }
        public bool Drivable => model != null;
        /// <summary>É o jogador que a leva.</summary>
        public bool Manual => Driver != null && !Driver.Auto;
        /// <summary>Não anda sozinha: vai o jogador a conduzi-la, ou carregou no botão de emergência.</summary>
        public bool Still => Driver != null && (!Driver.Auto || Driver.Stopped);
        /// <summary>Sítio do modelo, que é onde o condutor conta que ela está.</summary>
        Vector3 Seat => t.localPosition + Quaternion.Euler(0, yaw, 0) * Vector3.forward * front;
        /// <summary>O que ocupa, para quem conduz outra: meio, meias medidas e altura.</summary>
        public ForkliftYard.Slab Body
        {
            get
            {
                float to = plate + (load != null ? 1.3f : 1), rear = small != null ? 1.2f : -(model.spec.rear + front);
                Vector3 c = t.localPosition + Quaternion.Euler(0, yaw, 0) * Vector3.forward * ((to - rear) / 2);
                return new ForkliftYard.Slab(new Vector2(c.x, c.z), new Vector2(load != null ? 0.66f : small != null ? 0.46f : model.spec.half, (to + rear) / 2), yaw, 0, 2.2f);
            }
        }

        public ForkliftDriver Board(ForkliftFloor floor)
        {
            Driver = new ForkliftDriver(floor.yard, model) { Switched = on => { if (on) Resume(); else TakeOver(floor); } };
            Driver.Ride(Seat, yaw, High, Extra, 0, Doing, null, 0);
            return Driver;
        }

        /// <summary>O jogador saiu: fica outra vez por conta dela.</summary>
        public void Leave()
        {
            if (Driver == null) return;
            if (Driver.Stopped) Driver.Press(ForkliftConsole.Key.Emergência);
            Driver.SetAuto(true);
            Driver = null;
        }

        void TakeOver(ForkliftFloor floor)
        {
            Drop();
            Release();
            brain = null;
            model.t.SetParent(t.parent, true);
            Driver.Begin(Seat, yaw, High, Extra, load != null ? floor.Hold(load) : null);
        }

        /// <summary>Uma carga que o jogador apanhou, ou null quando a pousou.</summary>
        internal void Carry(RawLoad l)
        {
            load = l;
            if (l != null) l.t.SetParent(t.parent, true);
        }

        /// <summary>Acompanha o modelo enquanto é o jogador a conduzir.</summary>
        internal void Follow()
        {
            yaw = Driver.yaw;
            Sit(Driver.at - Quaternion.Euler(0, yaw, 0) * Vector3.forward * front);
            arm = model.kind == ForkliftKind.Retrátil ? Driver.Extra : 0;
            forks.localPosition = new Vector3(0, Driver.Lift - Blade, arm * Arm);
        }

        void Resume()
        {
            Follow();
            model.t.SetParent(t, false);
            model.t.localPosition = Vector3.forward * front;
            model.t.localRotation = Quaternion.identity;
            if (load != null)
            {
                load.t.SetParent(forks, false);
                load.t.localPosition = new Vector3(0, -Low, plate + load.Width / 2);
                load.t.localRotation = Quaternion.identity;
            }
            brain = Work(true).GetEnumerator();
        }

        /// <summary>Volta do sítio onde o jogador a deixou para chão por onde saiba andar.</summary>
        IEnumerable<bool> ComeBack()
        {
            var here = Cell(t.localPosition);
            if (!store.Free(here))
            {
                var best = Cell(Home);
                for (int x = -6; x <= 6; x++)
                    for (int z = -6; z <= 6; z++)
                        if (here + new Vector2Int(x, z) is var c && store.Free(c) && (c - here).sqrMagnitude < (best - here).sqrMagnitude) best = c;
                foreach (var _ in Drive(new Vector3(best.x, 0, best.y))) yield return true;
            }
            foreach (var _ in Lift(Travel)) yield return true;
        }

        static Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
        /// <summary>Está nesta célula, ou ainda vai passar por ela?</summary>
        public bool Uses(Vector2Int c) => route.Contains(c) || (Mathf.Abs(t.localPosition.x - c.x) < 1.1f && Mathf.Abs(t.localPosition.z - c.y) < 1.1f);

        // ---------- Tarefas ----------

        /// <summary>A entrada que está a abastecer.</summary>
        public Dock Serving { get; private set; }
        /// <summary>Foi ao pátio buscar uma carga, e até quando a tem arrumada.</summary>
        bool fetching;
        /// <summary>Está lá fora ou no portão, onde só cabe uma.</summary>
        public bool InYard => returning || (entered && Fetches);
        /// <summary>Foi buscar uma carga e ainda não saiu do portão com ela.</summary>
        bool Fetches => fetching && (load == null || t.localPosition.z < FactoryGrid.StoreSouth + 2);
        /// <summary>É a vez dela no pátio, para buscar ou para devolver uma carga.</summary>
        bool entered, returning;
        /// <summary>A estante onde vai mexer. A outra prefere outra igual, se houver.</summary>
        public Shelf Using { get; private set; }
        /// <summary>Parada à espera de trabalho, pronta para começar.</summary>
        bool idle;
        /// <summary>Segundos desde que acabou a última tarefa.</summary>
        float rested;
        /// <summary>O que está a fazer, para quem joga.</summary>
        public string Doing => Serving != null ? (load != null ? "Abastece a " : "Busca material para a ") + store.NameOf(Serving).ToLower() : pouring != null ? pouring.Single ? load == null ? "Vai buscar um rolo de fio" : "Leva fio à enroladora" : load == null ? "Vai buscar grão de plástico" : "Leva grão ao forno de plástico" : clearing != null ? "Vai buscar areia reciclada" : hauling != null ? (load == null ? "Vai buscar " : "Leva ") + (hauling is Packing ? "uma palete de caixas" : "a sucata") : fetching && load == null ? "Vai ao pátio" : load != null ? "Arruma " + RawLoad.Title(load.kind, load.count).ToLower() : "À espera";
        /// <summary>O mesmo, a contar com o jogador.</summary>
        public string State => Manual ? "Conduzes tu" : Still ? "Parada" : Doing;

        /// <summary>Para os ensaios: em que é que se lhe vai o tempo.</summary>
        public string Mood => blocked ? "parada" : dodging ? "desvia" : passing ? "deixa passar" : working ? "mexe" : idle ? "livre" : Serving != null ? load != null ? "leva" : "busca" : fetching ? load != null ? "arruma" : entered ? "pátio" : "fila" : "anda";
        bool dodging, passing;
        /// <summary>Para onde se está a desviar, ou onde está encostada a deixar passar.</summary>
        public Vector2Int? Beside { get; private set; }
        /// <summary>Para os ensaios.</summary>
        public string Trace => $"{t.localPosition.x,5:0.0} {t.localPosition.z,4:0.0} {Doing}{(blocked ? " PARADA" : "")}{(working ? " mexe" : "")}{(idle ? " livre" : "")} cede {dodges}";

        /// <summary>O trajeto dela chega a esta célula?</summary>
        public bool Serves(Vector2Int c) => !track.Any || track.Serves(c);
        public bool Serves(Shelf s) => Serves(Shelf.Stand(s.origin, s.rot));

        /// <summary>Distância a uma tarefa. A última entrada que abasteceu conta como estando mais perto, para continuar nela.</summary>
        float Far(Vector3 from, Dock to = null) => (t.localPosition - from).sqrMagnitude * (to != null && last == to ? 0.16f : 1);
        Dock last;

        /// <summary>Alguma outra está parada, mais perto, e pode fazer isto? Então a tarefa é dela.</summary>
        bool Hers(Vector3 from, System.Func<Forklift, bool> can, Dock to = null)
        {
            foreach (var o in store.trucks) if (o != this && o.idle && !o.Still && o.Far(from, to) < Far(from, to) && can(o)) return true;
            return false;
        }

        /// <summary>Está alguma outra no pátio, onde só cabe uma?</summary>
        bool YardBusy { get { foreach (var o in store.trucks) if (o != this && o.InYard) return true; return false; } }
        /// <summary>Já vão as que bastam buscar cargas? Com muitas empilhadoras, as seguintes esperam a vez ao pé do portão.</summary>
        bool YardFull { get { int n = 0; foreach (var o in store.trucks) if (o != this && o.Fetches) n++; return n >= Mathf.Max(1, (store.trucks.Count + 1) / 3); } }

        /// <summary>Espera junto ao portão que a que está no pátio saia.</summary>
        IEnumerable<bool> Queue()
        {
            while (YardBusy)
            {
                var spot = store.Queue(this);
                if ((t.localPosition - spot).sqrMagnitude > 2) foreach (var _ in Go(spot, () => !YardBusy)) yield return true;
                for (float w = 0; w < 1 && YardBusy; w += dt)
                {
                    if (InTheWay) foreach (var _ in Dodge()) yield return true;
                    yield return true;
                }
            }
            entered = true;
        }

        IEnumerable<bool> Work(bool back = false)
        {
            if (back)
            {
                foreach (var _ in ComeBack()) yield return true;
                foreach (var _ in Reaching(0)) yield return true;
            }
            // O que tinha nos garfos, do jogador ou de antes de recomeçar, não se deita fora: sem estante, vai para o pátio.
            fetching = load != null;
            foreach (var _ in PutAway()) yield return true;
            fetching = entered = false;
            while (true)
            {
                var (dock, from, bay, sand, haul, pour) = Choose();
                idle = dock == null && bay < 0 && sand == null && haul == null && pour == null;
                if (dock != null) foreach (var _ in Feed(dock, from)) yield return true;
                else if (bay >= 0) foreach (var _ in Receive(bay)) yield return true;
                else if (sand != null) foreach (var _ in Clear(sand)) yield return true;
                else if (haul != null) foreach (var _ in Haul(haul)) yield return true;
                else if (pour != null) foreach (var _ in Fill(pour)) yield return true;
                else foreach (var _ in Rest()) yield return true;
                idle = false;
                Serving = null;
                Using = null;
                fetching = entered = false;
                if (dock != null || bay >= 0 || sand != null || haul != null || pour != null) (rested, claimed) = (0, null);
                else { idle = Works && (t.localPosition - Place).sqrMagnitude < 9; yield return true; }
            }
        }

        public bool Busy => Serving != null || clearing != null || hauling != null || pouring != null || fetching || load != null || Still;
        /// <summary>Já andam tantas quantas o armazém aguenta sem se estorvarem? As outras esperam estacionadas.</summary>
        bool Enough { get { if (store.trucks.Count < 3) return false; int n = 0; foreach (var o in store.trucks) if (o != this && o.Busy) n++; return n >= store.Useful; } }

        (Dock dock, Shelf from, int bay, GlassPlant sand, Gear haul, Supply pour) Choose()
        {
            if (!Works || Enough) return (null, null, -1, null, null, null);
            // Com a mesa quase vazia a linha vai parar: é o primeiro de tudo.
            if (Dock(Warehouse.LoadSize / 2, out var dock, out var from)) return (dock, from, -1, null, null, null);
            if (Dry(2) is Supply empty) return (null, null, -1, null, null, empty);
            int bay = store.NextBay(out var homeless, this);
            Homeless = homeless;
            if (bay >= 0 && !YardFull && store.yard.LoadAt(bay).kind is var k && !Hers(store.yard.BayWorld(bay), o => o.Works && store.Links(o, k))) return (null, null, bay, null, null, null);
            // Uma caixa de areia por levar pára a máquina de reciclar.
            if (store.NextBox(this) is GlassPlant p && !Hers(p.StandWorld, o => o.Works && store.NextBox(o) == p)) return (null, null, -1, p, null, null);
            // Um contentor cheio pára as sobras, e com elas a linha.
            if (store.NextHaul(this) is Gear g && !Hers(g.StandWorld, o => o.Works && store.NextHaul(o) == g)) return (null, null, -1, null, g, null);
            if (Dock(Warehouse.LoadSize, out dock, out from)) return (dock, from, -1, null, null, null);
            return (null, null, -1, null, null, Dry(Warehouse.LoadSize * 2));
        }

        /// <summary>Um depósito de grão com este número de sacos ou menos, que nenhuma outra possa encher mais depressa.</summary>
        Supply Dry(int low) => store.NextSupply(this, low) is Supply s && !Hers(s.StandWorld, o => o.Works && store.NextSupply(o, low) == s) ? s : null;

        /// <summary>O depósito que está a encher.</summary>
        Supply pouring;

        /// <summary>De uma estante para o depósito de uma máquina: levanta os sacos acima da boca e despeja-os.</summary>
        IEnumerable<bool> Fill(Supply to)
        {
            pouring = to;
            to.fetcher = this;
            var from = store.StockOf(to.kind, t.localPosition, this);
            int slot = from.Ready(to.kind);
            Using = from;
            Keep(from, slot);
            Vector3 at = from.SlotWorld(slot);
            foreach (var _ in Go(Before(from, slot))) yield return true;
            if (!from.removed) foreach (var _ in PickUp(at, from.Facing, () => from.removed ? null : to.Single ? from.TakeOne(slot) : from.Take(slot))) yield return true;
            Using = null;
            bool Right() => load != null && !to.Gone && !to.owner.shut && to.Takes(1) && store.Reaches(to);
            if (Right()) foreach (var _ in Go(to.StandWorld, () => !Right())) yield return true;
            if (Right())
            {
                Vector3 stand = t.localPosition;
                working = true;
                foreach (var _ in Turn(to.Facing)) yield return true;
                foreach (var _ in Reaching(1)) yield return true;
                foreach (var _ in Lift(to.Over)) yield return true;
                if (Right()) foreach (var _ in Drive(to.Edge - Dir.World(Mathf.RoundToInt(to.Facing / 90)) * (plate + Arm * arm + load.Width))) yield return true;
                if (Right())
                {
                    for (float w = 0; w < 0.8f; w += dt) yield return true;
                    if (Right())
                    {
                        int over = to.Pour(load.count);
                        if (over > 0) store.Store(load.kind, over);
                        load.Destroy();
                        load = null;
                        Release();
                        Fed++;
                    }
                }
                foreach (var _ in Drive(stand)) yield return true;
                foreach (var _ in Lift(Travel)) yield return true;
                foreach (var _ in Reaching(0)) yield return true;
                working = false;
            }
            if (load == null) Release();
            LetGo();
            foreach (var _ in PutAway()) yield return true;
        }

        bool Dock(int low, out Dock dock, out Shelf from)
        {
            dock = Feeds ? store.NextDock(t.localPosition, this, low) : null;
            from = dock != null ? store.StockOf(dock.Wanted, t.localPosition, this) : null;
            if (from == null) return false;
            var (d, s) = (dock, from);
            return !Hers(s.go.transform.localPosition, o => o.Feeds && o.Serves(d.Stand) && o.Serves(s), d);
        }

        /// <summary>Do pátio para a estante.</summary>
        IEnumerable<bool> Receive(int bay)
        {
            fetching = true;
            var yard = store.yard;
            // Presa atrás de outra que não tem estante: guarda já o lugar para onde a desvia.
            if (bay < 4 && yard.LoadAt(bay + 4) != null)
            {
                sideHeld = store.Aside(bay);
                yard.Hold(sideHeld, true);
            }
            HoldBay(bay, true);
            // O lugar na estante fica logo guardado, para as outras não o ocuparem.
            var room = store.RoomFor(yard.LoadAt(bay).kind, t.localPosition, this);
            Keep(room, room.Empty(Short));
            Vector3 at = yard.BayWorld(bay), stand = new Vector3(at.x, 0, Warehouse.LaneSouth);
            foreach (var _ in Queue()) yield return true;
            foreach (var _ in Go(stand)) yield return true;
            if (sideHeld >= 0)
            {
                foreach (var _ in PickUp(yard.BayWorld(bay + 4), 180, () => yard.Take(bay + 4))) yield return true;
                // Quem conduz pode tê-la levado entretanto.
                if (load != null) foreach (var _ in SetDown(sideHeld)) yield return true;
                yard.Hold(sideHeld, false);
                sideHeld = -1;
                foreach (var _ in Go(stand)) yield return true;
            }
            foreach (var _ in PickUp(at, 180, () => yard.Take(bay))) yield return true;
            HoldBay(bay, false);
            foreach (var _ in PutAway()) yield return true;
            if (!returned) Stowed++;
            returned = false;
        }

        /// <summary>A máquina de reciclar a que vai buscar uma caixa de areia.</summary>
        GlassPlant clearing;
        void LetGo()
        {
            if (clearing != null && clearing.fetcher == this) clearing.fetcher = null;
            clearing = null;
            if (pouring != null && pouring.fetcher == this) pouring.fetcher = null;
            pouring = null;
            if (hauling is Gear g) Abandon(g);
        }

        /// <summary>A máquina de onde vai buscar uma coisa para levar para fora.</summary>
        Gear hauling;
        /// <summary>Deixa de tratar desta máquina. O que ia nos garfos volta para o sítio.</summary>
        internal void Abandon(Gear g)
        {
            if (hauling != g) return;
            hauling = null;
            if (g.fetcher == this) g.fetcher = null;
            if (load is not { thing: not null }) return;
            load = null;
            if (!g.removed) g.Back();
        }

        /// <summary>Leva para fora o que esta máquina tem pronto, e traz de volta o que for para voltar.</summary>
        IEnumerable<bool> Haul(Gear g)
        {
            hauling = g;
            g.fetcher = this;
            bool Gone() => hauling != g || !g.Waiting;
            bool Lost() => hauling != g || load == null;
            foreach (var _ in Go(g.StandWorld, Gone)) yield return true;
            if (!Gone()) foreach (var _ in PickUp(g.LoadWorld, g.Facing, () => Gone() ? null : g.TakeAway())) yield return true;
            if (!Lost())
            {
                fetching = true;
                foreach (var _ in Queue()) yield return true;
                if (!Lost()) foreach (var _ in Go(new Vector3(store.yard.BayWorld(0).x, 0, Warehouse.LaneSouth), Lost)) yield return true;
                if (!Lost())
                {
                    g.Sold();
                    if (!g.Returns) { load = null; LetGo(); }
                }
                for (float w = 0; w < 1.2f; w += dt) yield return true;
                foreach (var _ in Go(store.Queue(this))) yield return true;
                fetching = entered = false;
            }
            if (!Lost()) foreach (var _ in Go(g.StandWorld, Lost)) yield return true;
            if (!Lost())
            {
                Vector3 stand = t.localPosition, at = g.LoadWorld;
                working = true;
                foreach (var _ in Turn(g.Facing)) yield return true;
                foreach (var _ in Reaching(1)) yield return true;
                foreach (var _ in Lift(at.y + Up)) yield return true;
                if (!Lost()) foreach (var _ in Drive(Reach(at, load))) yield return true;
                foreach (var _ in Lift(at.y + Low)) yield return true;
                if (!Lost()) { load = null; g.Back(); }
                foreach (var _ in Drive(stand)) yield return true;
                foreach (var _ in Lift(Travel)) yield return true;
                foreach (var _ in Reaching(0)) yield return true;
                working = false;
            }
            LetGo();
        }

        /// <summary>Da máquina de reciclar vidro para uma estante de areia.</summary>
        IEnumerable<bool> Clear(GlassPlant p)
        {
            clearing = p;
            p.fetcher = this;
            var room = store.RoomFor(RawKind.Sand, p.StandWorld, this);
            Keep(room, room.Empty(Short));
            bool Gone() => p.removed || !p.Ready;
            foreach (var _ in Go(p.StandWorld, Gone)) yield return true;
            if (!Gone()) foreach (var _ in PickUp(p.BoxWorld, p.Facing, () => Gone() ? null : p.TakeBox())) yield return true;
            LetGo();
            // Daqui em diante é uma carga como as do pátio: sem estante não se perde.
            fetching = load != null;
            foreach (var _ in PutAway()) yield return true;
            if (fetching && !returned) Stowed++;
            returned = false;
        }

        /// <summary>De uma estante para uma entrada.</summary>
        IEnumerable<bool> Feed(Dock dock, Shelf from)
        {
            Serving = last = dock;
            Using = from;
            int slot = from.Ready(dock.Wanted);
            Keep(from, slot);
            Vector3 at = from.SlotWorld(slot);
            foreach (var _ in Go(Before(from, slot))) yield return true;
            // A estante pode ter sido apagada pelo caminho.
            if (from.removed) { Release(); yield break; }
            foreach (var _ in PickUp(at, from.Facing, () => from.removed ? null : from.Take(slot))) yield return true;
            Using = null;
            if (load == null) { Release(); yield break; }

            // Mudaram de ideias a meio: arruma a carga e vai buscar a certa.
            int moves = dock.Moves;
            bool Right() => !dock.removed && !dock.off && !dock.Stopped && dock.Moves == moves && dock.Wanted == load.kind && store.Reaches(dock);
            // Com esta linha parada, as outras não ficam à espera.
            bool Other() => store.NextDock(t.localPosition, this) is Dock n && n != dock && n.Count < dock.Count && !from.removed;
            // A mais comprida fica uma célula mais atrás, para poder rodar.
            Vector3 stand = dock.StandWorld - Dir.World(dock.rot) * (plate > 0.9f ? 1 : 0);
            if (Right()) foreach (var _ in Go(stand, () => !Right())) yield return true;
            if (Right())
            {
                working = true;
                foreach (var _ in Turn(dock.Facing)) yield return true;
                foreach (var _ in Reaching(1)) yield return true;
                foreach (var _ in Lift(TableUp)) yield return true;
                float held = 0;
                while (Right() && !dock.Room(load.kind, load.count) && !Other())
                {
                    // Com a mesa cheia a espera pode ser longa: não tapa o corredor à outra, sai e volta.
                    working = false;
                    held = Awaited ? held + dt : 0;
                    if (held > 1)
                    {
                        held = 0;
                        foreach (var _ in Lift(Travel)) yield return true;
                        foreach (var _ in Reaching(0)) yield return true;
                        foreach (var _ in Dodge()) yield return true;
                        foreach (var _ in LetPass(Cell(stand))) yield return true;
                        foreach (var _ in Go(stand, () => !Right())) yield return true;
                        if (!Right()) break;
                        working = true;
                        foreach (var _ in Turn(dock.Facing)) yield return true;
                        foreach (var _ in Reaching(1)) yield return true;
                        foreach (var _ in Lift(TableUp)) yield return true;
                    }
                    yield return true;
                }
                working = true;
                if (Right() && dock.Room(load.kind, load.count))
                {
                    foreach (var _ in Drive(dock.Edge - Dir.World(dock.rot) * (plate + Arm * arm + load.Width))) yield return true;
                    // Escolheram outro material mesmo na hora de despejar.
                    if (Right())
                    {
                        int over = dock.Unload(load.kind, load.count);
                        if (over > 0) store.Store(load.kind, over);
                        load.Destroy();
                        load = null;
                        Release();
                        Fed++;
                        Serving = null;
                    }
                    foreach (var _ in Drive(stand)) yield return true;
                }
                foreach (var _ in Lift(Travel)) yield return true;
                foreach (var _ in Reaching(0)) yield return true;
                working = false;
            }
            Serving = null;
            foreach (var _ in PutAway()) yield return true;
        }

        /// <summary>A última carga voltou para o pátio.</summary>
        bool returned;

        /// <summary>
        /// Apagaram a estante a meio da viagem: leva a carga de volta ao pátio, senão ficava parada com ela e as entradas sem ninguém.
        /// </summary>
        IEnumerable<bool> TakeBack(int bay)
        {
            HoldBay(bay, true);
            returning = true;
            foreach (var _ in SetDown(bay)) yield return true;
            returned = true;
            returning = false;
            HoldBay(bay, false);
        }

        /// <summary>Pousa a carga que leva num lugar do pátio.</summary>
        IEnumerable<bool> SetDown(int bay)
        {
            var yard = store.yard;
            Vector3 at = yard.BayWorld(bay), stand = new Vector3(at.x, 0, Warehouse.LaneSouth);
            foreach (var _ in Go(stand)) yield return true;
            working = true;
            foreach (var _ in Turn(180)) yield return true;
            foreach (var _ in Reaching(1)) yield return true;
            foreach (var _ in Lift(at.y + Up)) yield return true;
            foreach (var _ in Drive(Reach(at, load))) yield return true;
            foreach (var _ in Lift(at.y + Low)) yield return true;
            yard.Put(bay, load);
            load = null;
            foreach (var _ in Drive(stand)) yield return true;
            foreach (var _ in Lift(Travel)) yield return true;
            foreach (var _ in Reaching(0)) yield return true;
            working = false;
        }

        /// <summary>Guarda a carga que leva nos garfos. Sem estante para ela, devolve-a ao pátio, ou espera onde está.</summary>
        IEnumerable<bool> PutAway()
        {
            Release();
            while (load != null)
            {
                // Se o trajeto mudou a meio, acaba esta por onde der.
                var to = store.RoomFor(load.kind, t.localPosition, this) ?? store.RoomFor(load.kind, t.localPosition, this, true);
                // Uma carga que já esteve arrumada e perdeu a estante não vale uma empilhadora parada.
                if (to == null && !fetching) { load.Destroy(); load = null; yield break; }
                if (to == null)
                {
                    Homeless = store.RoomFor(load.kind, t.localPosition) == null ? load.kind : (RawKind?)null;
                    if (!YardBusy && store.Spot() is var bay && bay >= 0)
                    {
                        foreach (var _ in TakeBack(bay)) yield return true;
                        continue;
                    }
                    if (InTheWay) foreach (var _ in Dodge()) yield return true;
                    yield return true;
                    continue;
                }
                Homeless = null;
                Using = to;
                int slot = to.Empty(Short);
                to.Hold(slot, true);
                (aim, aimSlot) = (to, slot);
                Vector3 stand = Before(to, slot), at = to.SlotWorld(slot);
                foreach (var _ in Go(stand)) yield return true;
                if (to.removed) { aim = null; continue; }
                working = true;
                foreach (var _ in Turn(to.Facing)) yield return true;
                foreach (var _ in Reaching(1)) yield return true;
                foreach (var _ in Lift(at.y + Up)) yield return true;
                foreach (var _ in Drive(Reach(at, load))) yield return true;
                foreach (var _ in Lift(at.y + Low)) yield return true;
                if (!to.removed) { to.Put(slot, load); load = null; }
                aim = null;
                foreach (var _ in Drive(stand)) yield return true;
                foreach (var _ in Lift(Travel)) yield return true;
                foreach (var _ in Reaching(0)) yield return true;
                working = false;
                Using = null;
            }
        }

        /// <summary>Vira-se para a carga, mete os garfos por baixo, levanta-a e recua.</summary>
        IEnumerable<bool> PickUp(Vector3 at, float facing, System.Func<RawLoad> take)
        {
            Vector3 stand = t.localPosition;
            working = true;
            foreach (var _ in Turn(facing)) yield return true;
            foreach (var _ in Reaching(1)) yield return true;
            foreach (var _ in Lift(at.y + Low)) yield return true;
            // Pára com a chapa dos garfos encostada à carga, que pode ser mais ou menos funda.
            foreach (var _ in Drive(Reach(at, null))) yield return true;
            load = take();
            if (load != null)
            {
                // Já é da empilhadora. Se a estante for apagada agora, a carga não pode ir com ela.
                load.t.SetParent(t.parent, true);
                foreach (var _ in Drive(Reach(at, load))) yield return true;
                load?.t.SetParent(forks, true);
            }
            foreach (var _ in Lift(at.y + Up)) yield return true;
            foreach (var _ in Drive(stand)) yield return true;
            foreach (var _ in Lift(Travel)) yield return true;
            foreach (var _ in Reaching(0)) yield return true;
            working = false;
        }

        /// <summary>Onde a empilhadora pára para a carga ficar no sítio at.</summary>
        Vector3 Reach(Vector3 at, RawLoad l)
        {
            var p = at - Quaternion.Euler(0, yaw, 0) * Vector3.forward * (plate + Arm * arm + (l != null ? l.Width / 2 : 0.66f));
            p.y = 0;
            return p;
        }

        /// <summary>Onde pára em frente a um lugar da estante. A mais comprida fica mais atrás, se houver chão, para poder rodar.</summary>
        Vector3 Before(Shelf s, int slot)
        {
            Vector3 p = s.StandWorld(slot), back = Dir.World(s.rot);
            return plate > 0.9f && store.Free(Cell(p + back * 1.5f)) ? p + back * 0.5f : p;
        }

        /// <summary>A retrátil avança ou recolhe o mastro. Nas outras não há nada para fazer.</summary>
        IEnumerable<bool> Reaching(float to)
        {
            if (model == null || model.kind != ForkliftKind.Retrátil) yield break;
            while (arm != to)
            {
                arm = Mathf.MoveTowards(arm, to, 1.6f * dt);
                forks.localPosition = new Vector3(0, forks.localPosition.y, arm * Arm);
                yield return true;
            }
        }

        void Release()
        {
            home?.Hold(homeSlot, false);
            home = null;
        }

        void Keep(Shelf s, int slot)
        {
            (home, homeSlot) = (s, slot);
            s.Hold(slot, true);
        }

        // ---------- Várias no mesmo corredor ----------

        /// <summary>Por onde quer passar, até lá chegar. Fica mesmo quando pára ou se desvia, para a outra saber que não pode estar ali.</summary>
        readonly List<Vector2Int> wants = new List<Vector2Int>();
        /// <summary>Quando se encontra com uma destas passa primeiro, e a outra dá-lhe lugar. Em cada par só uma passa à frente.</summary>
        readonly HashSet<Forklift> over = new HashSet<Forklift>();
        /// <summary>Com estas a prioridade já foi decidida neste encontro, e fica assim até se afastarem.</summary>
        readonly HashSet<Forklift> settled = new HashSet<Forklift>();
        /// <summary>A mexer numa carga, sem sair do sítio. Acaba sozinha: basta esperar.</summary>
        bool working;

        /// <summary>O que ainda falta do caminho que quer fazer, a começar onde está.</summary>
        public List<Vector2Int> Ahead()
        {
            int at = 0;
            var here = Cell(t.localPosition);
            for (int i = 1; i < wants.Count; i++) if ((wants[i] - here).sqrMagnitude <= (wants[at] - here).sqrMagnitude) at = i;
            return wants.GetRange(at, wants.Count - at);
        }

        /// <summary>O que vai andar já a seguir. Com muitas, contar com os caminhos inteiros era pararem todas umas pelas outras.</summary>
        List<Vector2Int> Soon()
        {
            var all = Ahead();
            int most = store.trucks.Count > 2 ? Near : 99;
            if (all.Count > most) all.RemoveRange(most, all.Count - most);
            return all;
        }
        /// <summary>Com mais de duas: quantas células conta do caminho das outras, a folga para as deixar passar e a que distância pára. Medido com 4 e 8.</summary>
        const int Near = 4;
        const float LetGap = 1.6f, SeeFar = 2.6f;

        bool Crosses(List<Vector2Int> path, Vector3 p, float near) => path.Exists(c => new Vector2(c.x - p.x, c.y - p.z).sqrMagnitude < near * near);
        /// <summary>Esta está parada à espera que eu saia, ou vai precisar de passar por aqui.</summary>
        bool Needs(Forklift o) => o != this && !o.Still && ((o.blocked && o.before == this) || (o.wants.Count > 0 && Crosses(o.Soon(), t.localPosition, 1.7f)));
        bool InTheWay { get { foreach (var o in store.trucks) if (Needs(o)) return true; return false; } }
        /// <summary>Alguma está parada à espera que esta saia.</summary>
        bool Awaited { get { foreach (var o in store.trucks) if (o.blocked && o.before == this) return true; return false; } }

        /// <summary>Passa à frente desta outra.</summary>
        public void Beat(Forklift o)
        {
            over.Add(o);
            o.over.Remove(this);
        }

        void GoFirst(Forklift o)
        {
            Beat(o);
            settled.Add(o);
            o.settled.Add(this);
        }

        /// <summary>Passa primeiro quem leva material a uma linha, depois quem o vai buscar.</summary>
        int Rank => Serving == null ? 0 : load != null ? 2 : 1;

        /// <summary>Onde espera por trabalho.</summary>
        Vector3 Place => store.PlaceOf(this);
        /// <summary>O lugar de espera que escolheu, se ainda servir.</summary>
        public Vector3? claimed;

        /// <summary>Sem nada para fazer: sai da frente da outra, se ela precisar, e só depois volta ao seu lugar.</summary>
        IEnumerable<bool> Rest()
        {
            if (InTheWay) { foreach (var _ in Dodge()) yield return true; yield break; }
            // A seguir a uma tarefa costuma vir outra: não vai já embora.
            if ((rested += dt) < 3) yield break;
            var place = Place;
            if ((t.localPosition - place).sqrMagnitude < 0.1f) yield break;
            foreach (var o in store.trucks)
                if (o != this && ((o.t.localPosition - place).magnitude < (store.trucks.Count > 2 ? 2 : 3.5f) || Crosses(o.Ahead(), place, 2.5f))) yield break;
            foreach (var _ in Go(place, () => Choose() is var c && (c.dock != null || c.bay >= 0 || c.sand != null || c.haul != null || c.pour != null))) yield return true;
        }

        /// <summary>Encosta num sítio fora do caminho da outra.</summary>
        IEnumerable<bool> Dodge()
        {
            dodging = true;
            foreach (var _ in Away()) yield return true;
            dodging = false;
        }

        IEnumerable<bool> Away()
        {
            var ahead = new List<Vector2Int>();
            var who = new List<Forklift>();
            foreach (var o in store.trucks) if (Needs(o) || o == before) who.Add(o);
            foreach (var o in who) ahead.AddRange(o.Ahead() is var a && a.Count > 0 ? a : o.route);
            var path = store.Aside(this, ahead, who);
            if (path == null || path.Count < 2)
            {
                // Não há para onde fugir, ou já está de lado: passa ela a ter prioridade, e são as outras que se desviam.
                if (path == null) foreach (var o in who) GoFirst(o);
                for (float w = 0; w < 0.5f; w += dt) yield return true;
                yield break;
            }
            route.Clear();
            route.AddRange(path);
            Beside = path[path.Count - 1];
            foreach (var s in Stops(path, new Vector3(path[path.Count - 1].x, 0, path[path.Count - 1].y)))
            {
                foreach (var _ in Face(s)) yield return true;
                foreach (var _ in Drive(s, false, () => Bumping(s))) yield return true;
                if (!Bumping(s)) continue;
                // Alguém chegou lá primeiro: fica por aqui e volta a ver.
                for (float w = 0; w < 0.4f; w += dt) yield return true;
                break;
            }
            route.Clear();
        }

        /// <summary>Com muitas: está outra mesmo em cima do sítio para onde se vai chegar?</summary>
        bool Touching(Vector3 to)
        {
            if (store.trucks.Count < 3) return false;
            Vector3 way = (to - t.localPosition).normalized;
            foreach (var o in store.trucks)
                if (o != this && o.t.localPosition - t.localPosition is var gap && gap.sqrMagnitude < 1.5f && Vector3.Dot(gap, way) > 0.1f) return true;
            return false;
        }
        float pressed;
        const float Patience = 8;

        bool Bumping(Vector3 to)
        {
            if (store.trucks.Count < 3) return false;
            Vector3 way = (to - t.localPosition).normalized;
            foreach (var o in store.trucks)
                if (o != this && o.t.localPosition - t.localPosition is var gap && gap.sqrMagnitude < 3.6f && Vector3.Dot(gap.normalized, way) > 0.5f) return true;
            return false;
        }

        /// <summary>Espera, já fora do caminho, até a outra deixar de estar entre ela e o sítio para onde vai.</summary>
        IEnumerable<bool> LetPass(Vector2Int goal)
        {
            passing = true;
            foreach (var _ in Waits(goal)) yield return true;
            passing = false;
        }

        IEnumerable<bool> Waits(Vector2Int goal)
        {
            for (float w = 0, look = 0; w < 8; w += dt, look -= dt)
            {
                if (look <= 0)
                {
                    look = 0.25f;
                    var mine = store.Route(Cell(t.localPosition), goal, this);
                    if (mine == null) yield break;
                    if (mine.Count > 5) mine.RemoveRange(5, mine.Count - 5);
                    bool free = true;
                    foreach (var o in store.trucks)
                        if (o != this && free) free = !Crosses(mine, o.t.localPosition, o.Still ? 1.2f : store.trucks.Count > 2 ? LetGap : 2.2f) && o.Soon() is var ahead && !mine.Exists(c => Crosses(ahead, new Vector3(c.x, 0, c.y), 1.7f));
                    if (free) yield break;
                }
                yield return true;
            }
        }

        // ---------- Movimentos ----------

        /// <summary>
        /// Vai até um sítio pelo caminho livre. Se não houver caminho, espera que haja, ou até drop dizer que já não é preciso.
        /// </summary>
        IEnumerable<bool> Go(Vector3 p, System.Func<bool> drop = null)
        {
            Beside = null;
            List<Vector2Int> path;
            while ((path = store.Route(Cell(t.localPosition), Cell(p), this)) == null)
            {
                if (drop != null && drop()) yield break;
                Lost++;
                for (float w = 0; w < 1; w += dt) yield return true;
                // Fecharam-na dentro da fábrica: sai por cima de tudo, para a linha não ficar sem ninguém.
                if (store.Trapped(Cell(t.localPosition))) t.localPosition = Home;
            }
            route.Clear();
            store.Broken(route, ref seen);
            route.AddRange(path);
            wants.Clear();
            wants.AddRange(path);
            foreach (var s in Stops(path, p))
            {
                foreach (var _ in Face(s)) yield return true;
                stuck = cut = false;
                if (drop != null && drop()) { route.Clear(); wants.Clear(); yield break; }
                foreach (var _ in Drive(s, true, drop)) yield return true;
                if (drop != null && drop()) { route.Clear(); wants.Clear(); yield break; }
                if (stuck)
                {
                    // A outra não sai da frente: desvia-se e procura outra vez o caminho.
                    stuck = false;
                    route.Clear();
                    // Se foi uma obra nova no caminho, basta procurar outro.
                    if (cut) cut = false;
                    else if (++dodges % 4 == 0) rude = 3;
                    else
                    {
                        foreach (var _ in Dodge()) yield return true;
                        foreach (var _ in LetPass(Cell(p))) yield return true;
                    }
                    foreach (var _ in Go(p, drop)) yield return true;
                    yield break;
                }
                // O que já ficou para trás deixa de contar.
                int gone = route.IndexOf(Cell(s));
                if (gone > 0) route.RemoveRange(0, gone);
            }
            route.Clear();
            wants.Clear();
            dodges = 0;
            before = null;
        }

        bool stuck, cut;
        int seen = -1;

        /// <summary>Só pára nas curvas, e acaba exatamente em p.</summary>
        static List<Vector3> Stops(List<Vector2Int> path, Vector3 p)
        {
            var stops = new List<Vector3>();
            for (int i = 1; i < path.Count - 1; i++)
                if (path[i + 1] - path[i] != path[i] - path[i - 1]) stops.Add(new Vector3(path[i].x, 0, path[i].y));
            stops.Add(p);
            return stops;
        }

        IEnumerable<bool> Face(Vector3 s)
        {
            var d = s - t.localPosition;
            // Um acerto de menos de uma célula faz-se sem rodar a empilhadora toda.
            if (d.magnitude > 0.6f) foreach (var _ in Turn(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg)) yield return true;
        }

        /// <summary>
        /// Está outra empilhadora mesmo à frente? Se está a mexer numa carga, espera que acabe. Senão, a que não tem
        /// prioridade sai do caminho, e a que tem espera por ela.
        /// </summary>
        bool Wait(Vector3 to)
        {
            if (rude > 0) return false;
            Vector3 way = (to - t.localPosition).normalized;
            Forklift met = null;
            float near = store.trucks.Count > 2 ? SeeFar : 3.2f;
            foreach (var o in store.trucks)
            {
                if (o == this) continue;
                Vector3 gap = o.t.localPosition - t.localPosition;
                float far = gap.magnitude;
                if (far > 5) settled.Remove(o);
                // Já desviada para o lado, não estorva: pararem as duas aí era esperarem uma pela outra para sempre.
                if (far > near || (gap - way * Vector3.Dot(gap, way)).magnitude > 1.6f || Vector3.Dot(gap.normalized, way) < 0.4f) continue;
                (met, near) = (o, far);
            }
            if (met == null) { waited = 0; return false; }
            before = met;
            if (!settled.Contains(met) && Rank != met.Rank) { if (Rank > met.Rank) Beat(met); else met.Beat(this); }
            waited += dt;
            if (met.Still) { if (waited > 1.5f) { waited = 0; stuck = true; } }
            else if (met.working) { if (waited > 20) { waited = 0; stuck = true; } }
            else if (!over.Contains(met)) { if (waited > 4 || (waited > 0.1f && InTheWay)) { waited = 0; stuck = true; } }
            else if (waited > 4) { waited = 0; met.GoFirst(this); }
            return true;
        }

        /// <summary>O chão debaixo dela conta: num melhor arranca, anda, curva e trava mais depressa.</summary>
        float Grip => Game.I.floors.Drive(t.localPosition);

        IEnumerable<bool> Drive(Vector3 to, bool careful = false, System.Func<bool> drop = null)
        {
            float v = 0, look = 0;
            while (true)
            {
                float left = Vector3.Distance(t.localPosition, to);
                if (left < 0.01f) { t.localPosition = to; yield break; }
                if (drop != null && (look -= dt) <= 0)
                {
                    look = 0.2f;
                    if (drop()) { blocked = false; yield break; }
                }
                blocked = careful && left > 0.3f && Wait(to);
                if (careful && store.Broken(route, ref seen)) stuck = cut = true;
                if (stuck) { blocked = false; yield break; }
                if (blocked) { v = 0; yield return true; continue; }
                // Com muitas, nunca entra por outra adentro: pára encostada. Só passa se ninguém conseguir sair dali.
                if (Touching(to)) { if ((pressed += dt) < Patience) { v = 0; yield return true; continue; } }
                else pressed = 0;
                float k = Grip;
                v = Mathf.Min(v + 5 * k * k * dt, speed * k, (0.4f + left * 3) * k);
                t.localPosition = Vector3.MoveTowards(t.localPosition, to, v * dt);
                yield return true;
            }
        }

        IEnumerable<bool> Turn(float to)
        {
            while (Mathf.Abs(Mathf.DeltaAngle(yaw, to)) > 0.5f)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, to, turnSpeed * Grip * dt);
                yield return true;
            }
            yaw = to;
        }

        IEnumerable<bool> Lift(float y)
        {
            while (Mathf.Abs(forks.localPosition.y - y) > 0.005f)
            {
                forks.localPosition = new Vector3(0, Mathf.MoveTowards(forks.localPosition.y, y, LiftSpeed * dt), arm * Arm);
                yield return true;
            }
        }
    }
}
