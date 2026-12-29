using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    public enum LiftKind { Mesa, Garfos, Espiral, Rampas }

    /// <summary>
    /// O que todos os elevadores de peças têm em comum. No seu referencial a peça entra por trás (-z) e sai pela
    /// frente (+z), sempre em x = 0; o lado +x é o de quem vê. Não sabem nada dos tapetes: quem tem uma peça à
    /// espera chama Request, e quando ele responde que sim entrega-a com Enter. À saída chamam Leave.
    /// </summary>
    public abstract class Lift
    {
        /// <summary>Altura de um nível ao seguinte, com folga para as máquinas.</summary>
        public const float LevelHeight = 2.5f;
        public const int MaxLevels = 5;
        protected const float T = BeltPath.Top;
        /// <summary>Velocidade dos tapetes que entregam e recebem as peças.</summary>
        protected const float BeltSpeed = 1.6f;
        /// <summary>Folga entre a peça à espera e a ponta do tapete.</summary>
        public const float StopGap = 0.012f;
        protected static readonly int[] Sides = { -1, 1 };

        public static readonly string[] Names = { "Mesa", "Garfos", "Espiral", "Rampas" };
        public static readonly string[] About =
        {
            "Elevador de plataforma. Uma mesa de rolos sobe e desce e leva uma peça de cada vez. É o mais simples e o mais lento.",
            "Elevador contínuo de garfos. Os garfos andam sempre à roda, presos a correntes: apanham a peça a subir, passam por cima e pousam-na a descer, em qualquer nível.",
            "Transportador em espiral. Um tapete de lâminas às voltas de uma coluna, sem parar. Só anda num sentido: para subir e descer são precisas duas.",
            "Tapete inclinado com travessas, que seguram a peça na subida. É o que leva mais peças, mas cada rampa só liga um nível ao seguinte."
        };

        /// <summary>Só anda num sentido, escolhido quando se monta?</summary>
        public static bool OneWay(LiftKind k) => k == LiftKind.Espiral || k == LiftKind.Rampas;

        /// <summary>Este tipo de elevador leva peças de um nível para o outro?</summary>
        public static bool CanGo(LiftKind k, bool down, int from, int to) => k switch
        {
            LiftKind.Espiral => down ? to < from : to > from,
            LiftKind.Rampas => to == from + (down ? -1 : 1),
            _ => to != from
        };

        public static Lift Make(LiftKind k, int levels, bool down, Transform parent, Vector3 at, int dir) => k switch
        {
            LiftKind.Garfos => new CarrierLift(levels, parent, at, dir),
            LiftKind.Espiral => new SpiralLift(levels, down, parent, at, dir),
            LiftKind.Rampas => new RampLift(levels, down, parent, at, dir),
            _ => new PartLift(levels, parent, at, dir)
        };

        /// <summary>Há lugar no tapete de saída deste nível?</summary>
        public Func<int, bool> ExitFree = _ => true;
        /// <summary>A peça passou a borda do elevador neste nível; o último valor é quanto já andou para lá dela.</summary>
        public Action<int, PartItem, float> Leave;

        public readonly int levels;
        /// <summary>Peças à espera em cada nível. Quem usa o elevador mantém isto em dia.</summary>
        public readonly int[] Waiting;
        /// <summary>A primeira de cada nível, ou null: o batente desce um nada antes de ela arrancar.</summary>
        public readonly PartItem[] First;
        /// <summary>Para onde vai o que entra em cada nível, ou -1 quando não se sabe.</summary>
        public readonly int[] Goal;
        public int Delivered { get; private set; }
        /// <summary>Segundos em que esteve parado à espera de uma saída ou por segurança.</summary>
        public float Stopped { get; protected set; }

        /// <summary>Do meio à ponta dos tapetes, ao longo do percurso.</summary>
        public float Edge { get; protected set; } = 0.5f;
        /// <summary>Buraco que precisa em cada piso: meio comprimento, e até onde vai para a frente e para trás.</summary>
        public float HoleHalf { get; protected set; } = 0.5f;
        public float HoleFront { get; protected set; } = 0.5f;
        public float HoleBack { get; protected set; } = -1;
        /// <summary>Até onde deve ir o piso, para a frente e para trás.</summary>
        public float DeckFront { get; protected set; } = 1.25f;
        public float DeckBack { get; protected set; } = -1.7f;

        protected readonly Transform root;
        readonly Transform[] blades;
        readonly GameObject[] go, wait;
        /// <summary>Peça que a vista acompanha: a primeira que entrou depois de a anterior sair.</summary>
        PartItem seen;
        Vector3 seenAt;

        protected Lift(string name, int levels, Transform parent, Vector3 at, int dir)
        {
            this.levels = Mathf.Clamp(levels, 1, MaxLevels);
            Waiting = new int[this.levels];
            First = new PartItem[this.levels];
            Goal = new int[this.levels];
            for (int l = 0; l < this.levels; l++) Goal[l] = -1;
            blades = new Transform[this.levels];
            go = new GameObject[this.levels];
            wait = new GameObject[this.levels];
            root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = at;
            root.localRotation = Dir.Yaw(dir);
            seenAt = root.TransformPoint(new Vector3(0, T, 0));
        }

        /// <summary>O que está a fazer agora, para o painel.</summary>
        public abstract string Status { get; }
        /// <summary>As peças que estão dentro do elevador.</summary>
        public abstract IEnumerable<PartItem> Items { get; }
        /// <summary>Sítio a acompanhar com a vista, no mundo.</summary>
        public virtual Vector3 Focus => seen != null ? seenAt = seen.t.position : seenAt;

        /// <summary>
        /// A primeira peça do nível está encostada ao batente e quer entrar. Devolve true quando pode avançar já;
        /// a partir daí tem de andar à velocidade dos tapetes e acabar em Enter.
        /// </summary>
        public abstract bool Request(int level, PartItem next);
        /// <summary>
        /// Onde espera o meio desta peça, medido do meio do elevador: encostada ao batente, ou atrás da anterior, se o elevador parou com
        /// ela ainda a passar por cima do batente.
        /// </summary>
        public float StopAt(int level, PartItem p) => Mathf.Min(-Edge, Tail(level) - 0.02f) - Half(p) - StopGap;
        /// <summary>A ponta de trás da peça que está a entrar neste nível.</summary>
        protected virtual float Tail(int level) => 0;
        /// <summary>O meio da peça chegou à ponta do tapete. Daqui para a frente é o elevador que a leva.</summary>
        public abstract void Enter(PartItem item, int level, int target, float overshoot);
        public abstract void Tick(float dt);

        /// <summary>As peças que leva e onde vai o mecanismo, para gravar, e voltar a pôr tudo como estava.</summary>
        internal abstract void Pack(List<Moving> to);
        internal abstract void Unpack(Moving f);

        protected void Watch(PartItem item) => seen ??= item;

        protected void Deliver(int level, PartItem item, float past)
        {
            if (item == seen) { seenAt = seen.t.position; seen = null; }
            Delivered++;
            Leave?.Invoke(level, item, past);
        }

        protected static float Half(PartItem p) => p.Shape.size.z * 0.5f * PartItem.Scale;

        /// <summary>O que falta a uma peça para ir do batente até à ponta do tapete, em segundos.</summary>
        protected static float ToEdge(PartItem p) => (Half(p) + StopGap) / BeltSpeed;

        protected void Put(PartItem p, Vector3 at, Quaternion turn) =>
            p.t.SetPositionAndRotation(root.TransformPoint(at), root.rotation * turn);

        // ---------- Modelo ----------

        readonly Part.Group parts = new Part.Group();
        bool stale = true;

        /// <summary>Uma parte do modelo realista. As que se repetem usam todas a mesma malha.</summary>
        /// <param name="far">Falso nas que ao longe já vão desenhadas noutra parte.</param>
        internal Transform Model(string name, Action<RealSaw.Link> make, Transform under = null, bool far = true) => Part.Get(name, make).Show(under ? under : root, parts, 0, far);

        /// <summary>Corrente ou tapete que se mexe elo a elo: só se vê de perto. Ao longe fica o que a estrutura já traz desenhado.</summary>
        protected void OnlyNear(GameObject g) { foreach (var r in g.GetComponentsInChildren<Renderer>()) { parts.Near(r); Crowd.Alone(r); } }

        /// <summary>O mesmo desenho, noutro sítio.</summary>
        internal static RealGrab.On Moved(RealGrab.On k, Vector3 by) => (m, o, x, y, z) => k(m, o + by, x, y, z);

        /// <summary>O batente da entrada de um nível e as duas luzes do semáforo dela.</summary>
        protected void Entrance(int l, float post)
        {
            float y = l * LevelHeight;
            blades[l] = Model("Elevador, batente", k => RealLift.Blade(k.On));
            blades[l].localPosition = new Vector3(0, y + T + RealLift.BladeUp, -Edge + RealLift.BladeZ);
            go[l] = Model("Elevador, luz verde", k => RealLift.Lamp(k.On, true)).gameObject;
            wait[l] = Model("Elevador, luz vermelha", k => RealLift.Lamp(k.On, false)).gameObject;
            go[l].transform.localPosition = wait[l].transform.localPosition = new Vector3(0, y, post);
            go[l].SetActive(false);
        }

        /// <summary>O modelo está completo: põe tudo no sítio e separa o que se vê de perto do que se vê ao longe.</summary>
        protected void Ready()
        {
            Pose(true);
            // As luzes brilham com um material próprio: essas mudam de andar inteiras (ver Lights).
            var lights = new HashSet<Transform>();
            foreach (var g in go) if (g) lights.Add(g.transform);
            foreach (var g in wait) if (g) lights.Add(g.transform);
            parts.Dress(Storey.Of, lights);
            parts.Close(root.gameObject);
            var all = new Bounds(root.position, Vector3.zero);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) all.Encapsulate(r.bounds);
            middle = root.InverseTransformPoint(all.center);
            round = all.extents.magnitude + 0.5f;
            root.gameObject.AddComponent<LiftLook>().lift = this;
        }

        /// <summary>Põe as partes que se mexem no sítio. As peças não: essas andam sempre.</summary>
        /// <param name="near">Vê-se de perto: também se mexem as correntes, elo a elo.</param>
        protected abstract void Pose(bool near);

        /// <summary>As luzes de cada entrada só se veem quando se vê o andar delas.</summary>
        internal void Lights()
        {
            for (int l = 0; l < levels; l++) foreach (var g in new[] { go[l], wait[l] }) if (g) FactoryGrid.Paint(g, l);
        }

        /// <summary>Andou alguma coisa desde a última imagem.</summary>
        protected void Stir() => stale = true;

        /// <summary>A bola onde cabe o elevador todo, para saber se a câmara o vê e a que distância.</summary>
        Vector3 middle;
        float round;

        /// <summary>Uma vez por imagem, e só se a câmara o vir.</summary>
        internal void Look()
        {
            if (!stale) return;
            // Não se pergunta aos desenhos se estão à vista: quando se desenham todos de uma vez, dizem sempre que sim.
            float away = Crowd.Sight(root.TransformPoint(middle), round);
            if (away == float.PositiveInfinity) return;
            stale = false;
            Pose(away < Crowd.Near + 1);
        }

        /// <summary>Sobe ou desce o batente de um nível e acende a luz certa.</summary>
        protected void Open(int l, bool open, bool green, float dt)
        {
            if (!blades[l]) return;
            Slide(blades[l], l * LevelHeight + T + (open ? RealLift.BladeDown : RealLift.BladeUp), dt);
            if (go[l].activeSelf != green) { go[l].SetActive(green); wait[l].SetActive(!green); }
        }

        /// <summary>Leva um batente até à altura y em cerca de 0,15 s.</summary>
        protected static void Slide(Transform t, float y, float dt)
        {
            var p = t.localPosition;
            p.y = Mathf.MoveTowards(p.y, y, dt * 0.9f);
            t.localPosition = p;
        }

    }

    /// <summary>Mexe o modelo do elevador uma vez por imagem, depois de as peças andarem.</summary>
    public sealed class LiftLook : MonoBehaviour
    {
        internal Lift lift;
        void LateUpdate() => lift?.Look();
    }
}
