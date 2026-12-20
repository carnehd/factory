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
        /// <summary>Altura dos garfos acima do chão onde a carga está: a entrar debaixo dela, e já com ela levantada.</summary>
        const float Low = 0.045f, Up = 0.14f, Travel = 0.18f;
        /// <summary>Do meio da empilhadora à chapa dos garfos, onde a carga encosta.</summary>
        const float Plate = 0.77f;
        /// <summary>Quanto o modelo está à frente do ponto em volta do qual roda, e do cimo dos garfos dele à altura dos garfos do jogo.</summary>
        const float Front = 0.27f, Blade = 0.052f;
        /// <summary>Altura dos garfos à frente da mesa da entrada.</summary>
        const float TableUp = 0.5f;
        static readonly Vector3 Home = new Vector3(-8, 0, -2);

        readonly Transform t, forks;
        readonly RealTruck model;
        readonly Warehouse store;
        /// <summary>A que espera junto da entrada. No resto são iguais.</summary>
        readonly bool byTable;
        /// <summary>Por onde o jogador quer que ela ande. Vazio, anda por onde quiser.</summary>
        public readonly TruckPath track;
        IEnumerator<bool> brain;
        public Forklift other;
        RawLoad load;
        /// <summary>Lugar da estante de onde veio a carga. Fica guardado até a entregar, para poder voltar a pô-la lá.</summary>
        Shelf home;
        int homeSlot;
        float dt, yaw, waited, rude;
        /// <summary>Parada porque a outra está no caminho.</summary>
        bool blocked;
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

        public Forklift(Transform parent, Warehouse store, bool byTable)
        {
            this.store = store;
            this.byTable = first = byTable;
            track = new TruckPath(store, parent, byTable ? Pal.Yellow : Pal.Orange, byTable ? 0.09f : -0.09f);
            t = new GameObject("Empilhadora").transform;
            t.SetParent(parent, false);
            // Mais à frente, para o encosto dos garfos ficar onde a carga encosta.
            model = new RealTruck(t, true, byTable ? "RealYellow" : "RealRackOrange");
            model.t.localPosition = Vector3.forward * Front;
            forks = new GameObject("Garfos").transform;
            forks.SetParent(t, false);
            forks.localPosition = Vector3.up * Travel;
            model.Pose(Travel + Blade, 0);
            t.localPosition = byTable ? store.docks[0].StandWorld : Home;
            yaw = byTable ? 270 : 180;
            brain = Work().GetEnumerator();
        }

        /// <summary>O caminho que fazia deixou de existir: volta a pensar no que fazer. Se estava lá fora, entra.</summary>
        public void Restart()
        {
            if (t.localPosition.z < FactoryGrid.StoreSouth - 0.5f) t.localPosition = Home;
            if (load != null) load.t.SetParent(forks, true);
            route.Clear();
            wants.Clear();
            blocked = stuck = working = idle = false;
            rude = waited = 0;
            Serving = null;
            Using = null;
            brain = Work().GetEnumerator();
        }

        public void Tick(float delta)
        {
            dt = delta;
            rude -= dt;
            brain.MoveNext();
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            model.Pose(forks.localPosition.y + Blade, 0);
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
        public bool InYard => fetching && (load == null || t.localPosition.z < FactoryGrid.StoreSouth + 2);
        /// <summary>A estante onde vai mexer. A outra prefere outra igual, se houver.</summary>
        public Shelf Using { get; private set; }
        /// <summary>Parada à espera de trabalho, pronta para começar.</summary>
        bool idle;
        /// <summary>Segundos desde que acabou a última tarefa.</summary>
        float rested;
        /// <summary>O que está a fazer, para quem joga.</summary>
        public string Doing => Serving != null ? (load != null ? "Abastece a " : "Busca material para a ") + store.NameOf(Serving).ToLower() : fetching && load == null ? "Vai ao pátio" : load != null ? "Arruma " + RawLoad.Title(load.kind, load.count).ToLower() : "À espera";

        /// <summary>Para os ensaios.</summary>
        public string Trace => $"{t.localPosition.x,5:0.0} {t.localPosition.z,4:0.0} {Doing}{(first ? " 1.ª" : "")}{(blocked ? " PARADA" : "")}{(working ? " mexe" : "")}{(idle ? " livre" : "")} cede {dodges}";

        /// <summary>O trajeto dela chega a esta célula?</summary>
        public bool Serves(Vector2Int c) => !track.Any || track.Serves(c);
        public bool Serves(Shelf s) => Serves(Shelf.Stand(s.origin, s.rot));

        /// <summary>A outra está parada e mais perto? Então a tarefa é dela.</summary>
        bool Hers(Vector3 from, float mine = 1) => other.idle && mine * (other.t.localPosition - from).sqrMagnitude < (t.localPosition - from).sqrMagnitude;
        /// <summary>A última entrada que abasteceu. Continua nela, a não ser que a outra esteja muito mais perto.</summary>
        Dock last;

        IEnumerable<bool> Work()
        {
            foreach (var _ in PutAway()) yield return true;
            fetching = false;
            while (true)
            {
                var (dock, from, bay) = Choose();
                idle = dock == null && bay < 0;
                if (dock != null) foreach (var _ in Feed(dock, from)) yield return true;
                else if (bay >= 0) foreach (var _ in Receive(bay)) yield return true;
                else foreach (var _ in Rest()) yield return true;
                idle = false;
                Serving = null;
                Using = null;
                fetching = false;
                if (dock != null || bay >= 0) rested = 0;
                else { idle = (t.localPosition - Place).sqrMagnitude < 9; yield return true; }
            }
        }

        (Dock dock, Shelf from, int bay) Choose()
        {
            // Com a mesa quase vazia a linha vai parar: é o primeiro de tudo.
            if (Dock(Warehouse.LoadSize / 2, out var dock, out var from)) return (dock, from, -1);
            int bay = store.NextBay(out var homeless, this);
            Homeless = homeless;
            if (bay >= 0 && !other.InYard && !(store.Links(other, store.yard.LoadAt(bay).kind) && Hers(store.yard.BayWorld(bay)))) return (null, null, bay);
            if (Dock(Warehouse.LoadSize, out dock, out from)) return (dock, from, -1);
            return (null, null, -1);
        }

        bool Dock(int low, out Dock dock, out Shelf from)
        {
            dock = store.NextDock(t.localPosition, this, low);
            from = dock != null ? store.StockOf(dock.Wanted, t.localPosition, this) : null;
            return from != null && !(other.Serves(dock.Stand) && other.Serves(from) && Hers(from.go.transform.localPosition, last == dock ? 6 : other.last == dock ? 0.16f : 1));
        }

        /// <summary>Do pátio para a estante.</summary>
        IEnumerable<bool> Receive(int bay)
        {
            fetching = true;
            var yard = store.yard;
            yard.Hold(bay, true);
            // O lugar na estante fica logo guardado, para a outra não o ocupar.
            var room = store.RoomFor(yard.LoadAt(bay).kind, t.localPosition, this);
            Keep(room, room.Empty());
            Vector3 at = yard.BayWorld(bay), stand = new Vector3(at.x, 0, Warehouse.LaneSouth);
            foreach (var _ in Go(stand)) yield return true;
            foreach (var _ in PickUp(at, 180, () => yard.Take(bay))) yield return true;
            yard.Hold(bay, false);
            foreach (var _ in PutAway()) yield return true;
            if (!returned) Stowed++;
            returned = false;
        }

        /// <summary>De uma estante para uma entrada.</summary>
        IEnumerable<bool> Feed(Dock dock, Shelf from)
        {
            Serving = last = dock;
            Using = from;
            int slot = from.Full();
            Keep(from, slot);
            Vector3 at = from.SlotWorld(slot);
            foreach (var _ in Go(from.StandWorld(slot))) yield return true;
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
            Vector3 stand = dock.StandWorld;
            if (Right()) foreach (var _ in Go(stand, () => !Right())) yield return true;
            if (Right())
            {
                working = true;
                foreach (var _ in Turn(dock.Facing)) yield return true;
                foreach (var _ in Lift(TableUp)) yield return true;
                float held = 0;
                while (Right() && !dock.Room(load.kind, load.count) && !Other())
                {
                    // Com a mesa cheia a espera pode ser longa: não tapa o corredor à outra, sai e volta.
                    working = false;
                    held = other.blocked ? held + dt : 0;
                    if (held > 1)
                    {
                        held = 0;
                        foreach (var _ in Lift(Travel)) yield return true;
                        foreach (var _ in Dodge()) yield return true;
                        foreach (var _ in LetPass(Cell(stand))) yield return true;
                        foreach (var _ in Go(stand, () => !Right())) yield return true;
                        if (!Right()) break;
                        working = true;
                        foreach (var _ in Turn(dock.Facing)) yield return true;
                        foreach (var _ in Lift(TableUp)) yield return true;
                    }
                    yield return true;
                }
                working = true;
                if (Right() && dock.Room(load.kind, load.count))
                {
                    foreach (var _ in Drive(dock.Edge - Dir.World(dock.rot) * (Plate + load.Width))) yield return true;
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
            var yard = store.yard;
            yard.Hold(bay, true);
            Vector3 at = yard.BayWorld(bay), stand = new Vector3(at.x, 0, Warehouse.LaneSouth);
            foreach (var _ in Go(stand)) yield return true;
            working = true;
            foreach (var _ in Turn(180)) yield return true;
            foreach (var _ in Lift(at.y + Up)) yield return true;
            foreach (var _ in Drive(Reach(at, load))) yield return true;
            foreach (var _ in Lift(at.y + Low)) yield return true;
            yard.Put(bay, load);
            load = null;
            returned = true;
            foreach (var _ in Drive(stand)) yield return true;
            foreach (var _ in Lift(Travel)) yield return true;
            working = false;
            yard.Hold(bay, false);
        }

        /// <summary>Guarda a carga que leva nos garfos. Sem estante para ela, devolve-a ao pátio, ou espera onde está.</summary>
        IEnumerable<bool> PutAway()
        {
            Release();
            while (load != null)
            {
                // Se o trajeto mudou a meio, acaba esta por onde der.
                var to = store.RoomFor(load.kind, t.localPosition, this) ?? store.RoomFor(load.kind, t.localPosition);
                // Uma carga que já esteve arrumada e perdeu a estante não vale uma empilhadora parada.
                if (to == null && !fetching) { load.Destroy(); load = null; yield break; }
                if (to == null)
                {
                    Homeless = load.kind;
                    if (!other.InYard && store.yard.Spot() is var bay && bay >= 0)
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
                int slot = to.Empty();
                to.Hold(slot, true);
                Vector3 stand = to.StandWorld(slot), at = to.SlotWorld(slot);
                foreach (var _ in Go(stand)) yield return true;
                if (to.removed) continue;
                working = true;
                foreach (var _ in Turn(to.Facing)) yield return true;
                foreach (var _ in Lift(at.y + Up)) yield return true;
                foreach (var _ in Drive(Reach(at, load))) yield return true;
                foreach (var _ in Lift(at.y + Low)) yield return true;
                if (!to.removed) { to.Put(slot, load); load = null; }
                foreach (var _ in Drive(stand)) yield return true;
                foreach (var _ in Lift(Travel)) yield return true;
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
            foreach (var _ in Lift(at.y + Low)) yield return true;
            // Pára com a chapa dos garfos encostada à carga, que pode ser mais ou menos funda.
            foreach (var _ in Drive(Reach(at, null))) yield return true;
            load = take();
            if (load != null)
            {
                // Já é da empilhadora. Se a estante for apagada agora, a carga não pode ir com ela.
                load.t.SetParent(t.parent, true);
                foreach (var _ in Drive(Reach(at, load))) yield return true;
                load.t.SetParent(forks, true);
            }
            foreach (var _ in Lift(at.y + Up)) yield return true;
            foreach (var _ in Drive(stand)) yield return true;
            foreach (var _ in Lift(Travel)) yield return true;
            working = false;
        }

        /// <summary>Onde a empilhadora pára para a carga ficar no sítio at.</summary>
        Vector3 Reach(Vector3 at, RawLoad l)
        {
            var p = at - Quaternion.Euler(0, yaw, 0) * Vector3.forward * (Plate + (l != null ? l.Width / 2 : 0.66f));
            p.y = 0;
            return p;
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

        // ---------- As duas no mesmo corredor ----------

        /// <summary>Por onde quer passar, até lá chegar. Fica mesmo quando pára ou se desvia, para a outra saber que não pode estar ali.</summary>
        readonly List<Vector2Int> wants = new List<Vector2Int>();
        /// <summary>Quando se encontram, esta passa e a outra dá-lhe lugar. Só uma das duas a tem.</summary>
        bool first;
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

        bool Crosses(List<Vector2Int> path, Vector3 p, float near) => path.Exists(c => new Vector2(c.x - p.x, c.y - p.z).sqrMagnitude < near * near);
        /// <summary>A outra vai precisar de passar por aqui.</summary>
        bool InTheWay => other.blocked || Crosses(other.Ahead(), t.localPosition, 1.7f);

        void GoFirst()
        {
            (first, other.first) = (true, false);
            swapped = other.swapped = true;
        }

        /// <summary>A prioridade já foi decidida neste encontro, e fica assim até se afastarem.</summary>
        bool swapped;
        /// <summary>Passa primeiro quem leva material a uma linha, depois quem o vai buscar.</summary>
        int Rank => Serving == null ? 0 : load != null ? 2 : 1;

        /// <summary>Onde espera por trabalho: uma perto da primeira entrada, a outra perto do portão.</summary>
        Vector3 Place => store.PlaceOf(byTable ? 0 : 1);

        /// <summary>Sem nada para fazer: sai da frente da outra, se ela precisar, e só depois volta ao seu lugar.</summary>
        IEnumerable<bool> Rest()
        {
            if (InTheWay) { foreach (var _ in Dodge()) yield return true; yield break; }
            // A seguir a uma tarefa costuma vir outra: não vai já embora.
            if ((rested += dt) < 3) yield break;
            var place = Place;
            if ((t.localPosition - place).sqrMagnitude < 0.1f) yield break;
            if ((other.t.localPosition - place).magnitude < 3.5f || Crosses(other.Ahead(), place, 2.5f)) yield break;
            foreach (var _ in Go(place, () => Choose() is var c && (c.dock != null || c.bay >= 0))) yield return true;
        }

        /// <summary>Encosta num sítio fora do caminho da outra.</summary>
        IEnumerable<bool> Dodge()
        {
            var ahead = other.Ahead();
            var path = store.Aside(Cell(t.localPosition), ahead.Count > 0 ? ahead : other.route, other.t.localPosition, track);
            if (path == null || path.Count < 2)
            {
                // Não há para onde fugir, ou já está de lado: passa ela a ter prioridade, e é a outra que se desvia.
                if (path == null) GoFirst();
                for (float w = 0; w < 0.5f; w += dt) yield return true;
                yield break;
            }
            route.Clear();
            route.AddRange(path);
            foreach (var s in Stops(path, new Vector3(path[path.Count - 1].x, 0, path[path.Count - 1].y)))
            {
                foreach (var _ in Face(s)) yield return true;
                foreach (var _ in Drive(s)) yield return true;
            }
            route.Clear();
        }

        /// <summary>Espera, já fora do caminho, até a outra deixar de estar entre ela e o sítio para onde vai.</summary>
        IEnumerable<bool> LetPass(Vector2Int goal)
        {
            for (float w = 0, look = 0; w < 8; w += dt, look -= dt)
            {
                if (look <= 0)
                {
                    look = 0.25f;
                    var ahead = other.Ahead();
                    var mine = store.Route(Cell(t.localPosition), goal, this);
                    if (mine == null) yield break;
                    if (mine.Count > 5) mine.RemoveRange(5, mine.Count - 5);
                    if (!Crosses(mine, other.t.localPosition, 2.2f) && !mine.Exists(c => Crosses(ahead, new Vector3(c.x, 0, c.y), 1.7f))) yield break;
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
        /// A outra empilhadora está mesmo à frente? Se está a mexer numa carga, espera que acabe. Senão, a que não tem
        /// prioridade sai do caminho, e a que tem espera por ela.
        /// </summary>
        bool Wait(Vector3 to)
        {
            if (rude > 0) return false;
            Vector3 gap = other.t.localPosition - t.localPosition, way = (to - t.localPosition).normalized;
            // Já desviada para o lado, não estorva: pararem as duas aí era esperarem uma pela outra para sempre.
            float side = (gap - way * Vector3.Dot(gap, way)).magnitude;
            if (gap.magnitude > 5) swapped = false;
            if (gap.magnitude > 3.2f || side > 1.6f || Vector3.Dot(gap.normalized, way) < 0.4f) { waited = 0; return false; }
            if (!swapped && Rank != other.Rank) (first, other.first) = (Rank > other.Rank, Rank < other.Rank);
            waited += dt;
            if (other.working) { if (waited > 20) { waited = 0; stuck = true; } }
            else if (!first) { if (waited > 4 || (waited > 0.1f && InTheWay)) { waited = 0; stuck = true; } }
            else if (waited > 4) { waited = 0; other.GoFirst(); }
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
                float k = Grip;
                v = Mathf.Min(v + 5 * k * k * dt, Speed * k, (0.4f + left * 3) * k);
                t.localPosition = Vector3.MoveTowards(t.localPosition, to, v * dt);
                yield return true;
            }
        }

        IEnumerable<bool> Turn(float to)
        {
            while (Mathf.Abs(Mathf.DeltaAngle(yaw, to)) > 0.5f)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, to, TurnSpeed * Grip * dt);
                yield return true;
            }
            yaw = to;
        }

        IEnumerable<bool> Lift(float y)
        {
            while (Mathf.Abs(forks.localPosition.y - y) > 0.005f)
            {
                forks.localPosition = new Vector3(0, Mathf.MoveTowards(forks.localPosition.y, y, LiftSpeed * dt), 0);
                yield return true;
            }
        }
    }
}
