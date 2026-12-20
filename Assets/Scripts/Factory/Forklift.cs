using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Empilhadora. Há duas: a que recebe traz as cargas do pátio para a estante certa; a que abastece leva-as da
    /// estante para a entrada da linha. Cada movimento é um passo de um guião que corre ao ritmo do jogo.
    /// </summary>
    public sealed class Forklift
    {
        const float Speed = 3.4f, TurnSpeed = 210, LiftSpeed = 1.3f;
        /// <summary>Altura dos garfos acima do chão onde a carga está: a entrar debaixo dela, e já com ela levantada.</summary>
        const float Low = 0.045f, Up = 0.14f, Travel = 0.18f;
        /// <summary>Do meio da empilhadora à chapa dos garfos, onde a carga encosta.</summary>
        const float Plate = 0.77f;
        static readonly Vector3 DockStand = new Vector3(-3, 0, 7), Home = new Vector3(-8, 0, -2);
        const float DockEdge = -0.55f;

        readonly Transform t, forks;
        readonly Warehouse store;
        readonly Dock dock;
        readonly bool receives;
        IEnumerator<bool> brain;
        public Forklift other;
        RawLoad load;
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
        public int Trips { get; private set; }

        public Forklift(Transform parent, Warehouse store, Dock dock, bool receives)
        {
            this.store = store;
            this.dock = dock;
            this.receives = receives;
            t = Model(parent, receives ? Pal.Orange : Pal.Yellow, out forks);
            t.localPosition = receives ? Home : DockStand;
            yaw = receives ? 180 : 270;
            brain = (receives ? Receive() : Feed()).GetEnumerator();
        }

        /// <summary>O caminho que fazia deixou de existir: volta a pensar no que fazer. Se estava lá fora, entra.</summary>
        public void Restart()
        {
            if (t.localPosition.z < FactoryGrid.StoreSouth - 0.5f) t.localPosition = Home;
            if (load != null) load.t.SetParent(forks, true);
            route.Clear();
            blocked = stuck = false;
            rude = waited = 0;
            brain = (receives ? Receive() : Feed()).GetEnumerator();
        }

        public void Tick(float delta)
        {
            dt = delta;
            rude -= dt;
            brain.MoveNext();
            t.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        static Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
        /// <summary>Está nesta célula, ou ainda vai passar por ela?</summary>
        public bool Uses(Vector2Int c) => route.Contains(c) || (Mathf.Abs(t.localPosition.x - c.x) < 1.1f && Mathf.Abs(t.localPosition.z - c.y) < 1.1f);

        // ---------- Guiões ----------

        /// <summary>Do pátio para as estantes.</summary>
        IEnumerable<bool> Receive()
        {
            foreach (var _ in PutAway()) yield return true;
            while (true)
            {
                int bay = store.NextBay(out var homeless);
                Homeless = homeless;
                if (bay < 0)
                {
                    foreach (var _ in Rest(Home)) yield return true;
                    yield return true;
                    continue;
                }
                var yard = store.yard;
                yard.Hold(bay, true);
                Vector3 at = yard.BayWorld(bay), stand = new Vector3(at.x, 0, Warehouse.LaneSouth);
                foreach (var _ in Go(stand)) yield return true;
                foreach (var _ in PickUp(at, 180, () => yard.Take(bay))) yield return true;
                yard.Hold(bay, false);
                foreach (var _ in PutAway()) yield return true;
                Trips++;
            }
        }

        /// <summary>Das estantes para a entrada da linha.</summary>
        IEnumerable<bool> Feed()
        {
            foreach (var _ in PutAway()) yield return true;
            while (true)
            {
                var from = dock.Count <= Warehouse.LoadSize / 2 ? store.StockOf(store.Wanted, t.localPosition) : null;
                if (from == null)
                {
                    foreach (var _ in Rest(DockStand)) yield return true;
                    yield return true;
                    continue;
                }
                int slot = from.Full();
                from.Hold(slot, true);
                Vector3 at = from.SlotWorld(slot);
                foreach (var _ in Go(from.StandWorld(slot))) yield return true;
                // A estante pode ter sido apagada pelo caminho.
                if (from.removed) continue;
                foreach (var _ in PickUp(at, from.Facing, () => from.removed ? null : from.Take(slot))) yield return true;
                from.Hold(slot, false);
                if (load == null) continue;

                // Mudaram de ideias a meio: arruma a carga e vai buscar a certa.
                if (load.kind != store.Wanted) { foreach (var _ in PutAway()) yield return true; continue; }
                foreach (var _ in Go(DockStand)) yield return true;
                foreach (var _ in Turn(90)) yield return true;
                while (dock.Count > Warehouse.LoadSize && load.kind == store.Wanted) yield return true;
                if (load.kind != store.Wanted) { foreach (var _ in PutAway()) yield return true; continue; }
                foreach (var _ in Lift(0.5f)) yield return true;
                foreach (var _ in Drive(new Vector3(DockEdge - Plate - load.Width, 0, DockStand.z))) yield return true;
                // Escolheram outro material mesmo na hora de despejar.
                if (load.kind == store.Wanted)
                {
                    dock.Unload(load.kind, load.count);
                    load.Destroy();
                    load = null;
                    Trips++;
                }
                foreach (var _ in Drive(DockStand)) yield return true;
                foreach (var _ in Lift(Travel)) yield return true;
                foreach (var _ in PutAway()) yield return true;
            }
        }

        /// <summary>Guarda a carga que leva nos garfos. Sem lugar para ela, espera onde está.</summary>
        IEnumerable<bool> PutAway()
        {
            while (load != null)
            {
                var to = store.RoomFor(load.kind, t.localPosition);
                // Quem abastece não pode ficar à espera com uma carga que já ninguém quer.
                if (to == null && !receives) { load.Destroy(); load = null; yield break; }
                if (to == null)
                {
                    Homeless = load.kind;
                    if (other.blocked) foreach (var _ in Dodge()) yield return true;
                    yield return true;
                    continue;
                }
                Homeless = null;
                int slot = to.Empty();
                to.Hold(slot, true);
                Vector3 stand = to.StandWorld(slot), at = to.SlotWorld(slot);
                foreach (var _ in Go(stand)) yield return true;
                if (to.removed) continue;
                foreach (var _ in Turn(to.Facing)) yield return true;
                foreach (var _ in Lift(at.y + Up)) yield return true;
                foreach (var _ in Drive(Reach(at, load))) yield return true;
                foreach (var _ in Lift(at.y + Low)) yield return true;
                if (!to.removed) { to.Put(slot, load); load = null; }
                foreach (var _ in Drive(stand)) yield return true;
                foreach (var _ in Lift(Travel)) yield return true;
            }
        }

        /// <summary>Vira-se para a carga, mete os garfos por baixo, levanta-a e recua.</summary>
        IEnumerable<bool> PickUp(Vector3 at, float facing, System.Func<RawLoad> take)
        {
            Vector3 stand = t.localPosition;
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
        }

        /// <summary>Onde a empilhadora pára para a carga ficar no sítio at.</summary>
        Vector3 Reach(Vector3 at, RawLoad l)
        {
            var p = at - Quaternion.Euler(0, yaw, 0) * Vector3.forward * (Plate + (l != null ? l.Width / 2 : 0.66f));
            p.y = 0;
            return p;
        }

        // ---------- As duas no mesmo corredor ----------

        /// <summary>Sem nada para fazer: sai da frente da outra, se ela precisar, e só depois volta ao seu lugar.</summary>
        IEnumerable<bool> Rest(Vector3 home)
        {
            if (other.blocked) { foreach (var _ in Dodge()) yield return true; yield break; }
            if ((t.localPosition - home).sqrMagnitude < 0.1f) yield break;
            if ((other.t.localPosition - home).magnitude < 3.5f || other.route.Exists(c => (new Vector3(c.x, 0, c.y) - home).magnitude < 2.5f)) yield break;
            foreach (var _ in Go(home)) yield return true;
        }

        /// <summary>Encosta num sítio fora do caminho da outra e espera que ela passe.</summary>
        IEnumerable<bool> Dodge()
        {
            var path = store.Aside(Cell(t.localPosition), other.route, other.t.localPosition);
            if (path == null)
            {
                // Não há para onde fugir. Uma delas tem de seguir.
                for (float w = 0; w < 1; w += dt) yield return true;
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
            for (float w = 0; w < 8 && (other.t.localPosition - t.localPosition).magnitude < 5 && (w < 1.5f || other.route.Count > 0); w += dt) yield return true;
        }

        // ---------- Movimentos ----------

        /// <summary>Vai até um sítio pelo caminho livre. Se não houver caminho, espera que haja.</summary>
        IEnumerable<bool> Go(Vector3 p)
        {
            List<Vector2Int> path;
            while ((path = store.Route(Cell(t.localPosition), Cell(p))) == null)
            {
                Lost++;
                for (float w = 0; w < 1; w += dt) yield return true;
            }
            route.Clear();
            route.AddRange(path);
            foreach (var s in Stops(path, p))
            {
                foreach (var _ in Face(s)) yield return true;
                stuck = false;
                foreach (var _ in Drive(s, true)) yield return true;
                if (stuck)
                {
                    // A outra não sai da frente: desvia-se e procura outra vez o caminho.
                    stuck = false;
                    route.Clear();
                    if (++dodges % 4 == 0) rude = 3;
                    else foreach (var _ in Dodge()) yield return true;
                    foreach (var _ in Go(p)) yield return true;
                    yield break;
                }
                // O que já ficou para trás deixa de contar.
                int gone = route.IndexOf(Cell(s));
                if (gone > 0) route.RemoveRange(0, gone);
            }
            route.Clear();
            dodges = 0;
        }

        bool stuck;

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
        /// A outra empilhadora está mesmo à frente? Espera um pouco por ela; a que recebe espera mais, para não se
        /// desviarem as duas ao mesmo tempo.
        /// </summary>
        bool Wait(Vector3 to)
        {
            if (rude > 0) return false;
            Vector3 gap = other.t.localPosition - t.localPosition, way = (to - t.localPosition).normalized;
            if (gap.magnitude > 3.2f || Vector3.Dot(gap.normalized, way) < 0.4f) { waited = 0; return false; }
            waited += dt;
            if (waited > (receives ? 6 : 1.5f)) { waited = 0; stuck = true; }
            return true;
        }

        /// <summary>O chão debaixo dela conta: num melhor arranca, anda, curva e trava mais depressa.</summary>
        float Grip => Game.I.floors.Drive(t.localPosition);

        IEnumerable<bool> Drive(Vector3 to, bool careful = false)
        {
            float v = 0;
            while (true)
            {
                float left = Vector3.Distance(t.localPosition, to);
                if (left < 0.01f) { t.localPosition = to; yield break; }
                blocked = careful && left > 0.3f && Wait(to);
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

        static Transform Model(Transform parent, int color, out Transform forks)
        {
            var k = new Kit();
            k.Box(new Vector3(0, 0.42f, -0.12f), new Vector3(0.92f, 0.42f, 1.25f), color, 0.07f);
            k.Box(new Vector3(0, 0.52f, -0.78f), new Vector3(0.88f, 0.62f, 0.34f), Pal.Charcoal, 0.09f);
            k.Box(new Vector3(0, 0.66f, 0.32f), new Vector3(0.84f, 0.3f, 0.3f), color, 0.05f);
            k.Box(new Vector3(0, 0.72f, -0.25f), new Vector3(0.46f, 0.14f, 0.42f), Pal.Rubber, 0.04f);
            k.Box(new Vector3(0, 0.98f, -0.46f), new Vector3(0.46f, 0.46f, 0.1f), Pal.Rubber, 0.04f);
            k.Rod(new Vector3(0, 0.74f, 0.26f), new Vector3(0, 1.06f, 0.1f), 0.025f, 6, Pal.SteelDark);
            k.At(new Vector3(0, 1.06f, 0.1f), Quaternion.Euler(-28, 0, 0)).Cyl(Vector3.zero, 0.14f, 0.14f, 0.03f, 10, Pal.Rubber).Reset();
            foreach (int x in new[] { -1, 1 })
            {
                k.Rod(new Vector3(x * 0.4f, 0.75f, 0.38f), new Vector3(x * 0.36f, 1.78f, 0.22f), 0.03f, 6, Pal.Charcoal);
                k.Rod(new Vector3(x * 0.4f, 0.8f, -0.72f), new Vector3(x * 0.36f, 1.78f, -0.6f), 0.03f, 6, Pal.Charcoal);
                k.Rod(new Vector3(x * 0.48f, 0.22f, 0.38f), new Vector3(x * 0.32f, 0.22f, 0.38f), 0.22f, 12, Pal.Rubber);
                k.Rod(new Vector3(x * 0.49f, 0.22f, 0.38f), new Vector3(x * 0.48f, 0.22f, 0.38f), 0.11f, 8, Pal.SteelLight);
                k.Rod(new Vector3(x * 0.46f, 0.19f, -0.62f), new Vector3(x * 0.32f, 0.19f, -0.62f), 0.19f, 12, Pal.Rubber);
                k.Rod(new Vector3(x * 0.47f, 0.19f, -0.62f), new Vector3(x * 0.46f, 0.19f, -0.62f), 0.09f, 8, Pal.SteelLight);
                k.Box(new Vector3(x * 0.28f, 1.0f, 0.62f), new Vector3(0.08f, 1.9f, 0.1f), Pal.SteelDark, 0.015f);
                k.Box(new Vector3(x * 0.32f, 0.72f, 0.49f), new Vector3(0.12f, 0.1f, 0.04f), Pal.GlowWarm);
                k.Box(new Vector3(x * 0.34f, 0.72f, -0.96f), new Vector3(0.1f, 0.07f, 0.02f), Pal.GlowRed);
            }
            for (int i = 0; i < 5; i++) k.Box(new Vector3(0, 1.79f, -0.56f + i * 0.18f), new Vector3(0.78f, 0.04f, 0.07f), Pal.Charcoal);
            k.Box(new Vector3(0, 1.93f, 0.62f), new Vector3(0.64f, 0.08f, 0.1f), Pal.SteelDark, 0.015f);
            k.Box(new Vector3(0, 0.28f, 0.62f), new Vector3(0.64f, 0.08f, 0.1f), Pal.SteelDark, 0.015f);
            k.Cyl(new Vector3(0.3f, 1.81f, -0.5f), 0.05f, 0.04f, 0.1f, 8, Pal.Orange);
            var body = k.Build("Empilhadora", parent).transform;

            var f = new Kit();
            f.Box(new Vector3(0, 0.2f, 0.72f), new Vector3(0.7f, 0.36f, 0.06f), Pal.Charcoal, 0.015f);
            foreach (int x in new[] { -1, 1 }) f.Box(new Vector3(x * 0.2f, 0.02f, 1.22f), new Vector3(0.11f, 0.04f, 0.98f), Pal.Steel, 0.01f);
            forks = f.Build("Garfos", body).transform;
            forks.localPosition = new Vector3(0, 0.18f, 0);
            return body;
        }
    }
}
