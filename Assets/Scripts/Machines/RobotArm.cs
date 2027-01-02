using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Braço robô de uma máquina, com o modelo da máquina de corte realista (RealSaw). É sempre o mesmo; só muda a ponta que
    /// leva no punho (ToolVisual). As posições são no espaço da máquina.
    /// </summary>
    public sealed class RobotArm
    {
        /// <summary>Normalmente o pé ocupa a célula ao lado do tapete.</summary>
        internal static readonly Vector3 Beside = new Vector3(-1, 0, 0);
        /// <summary>Para juntar peças fica na faixa entre as duas mesas, para chegar às duas.</summary>
        internal static readonly Vector3 Between = new Vector3(-0.5f, 0, 0.3f);
        public readonly Vector3 foot;
        /// <summary>Sítio do punho quando não há nada para fazer: por cima da borda do tapete.</summary>
        public Vector3 restAt { get; private set; }
        /// <summary>De onde o braço chega melhor à peça: de cima, do lado do pé e da entrada.</summary>
        public static readonly Vector3 Side = new Vector3(-0.35f, 1, -0.35f);

        const float Link1 = RealSaw.Link1, Link2 = RealSaw.Link2;
        /// <summary>Do eixo do punho à flange onde se prende a ponta.</summary>
        public const float Flange = 0.128f;

        readonly Transform root, turret, upper, fore, fork, hand;
        readonly Renderer near;
        Vector3 at, dir = Vector3.up, fromAt, fromDir, axis = Vector3.right;
        Vector3 shoulder;

        public static RobotArm For(MachineBlueprint bp, Transform parent) 
        {
            if (bp.IsFurnace || bp.IsGlass || bp.IsPlastic) return null;
            var a = new RobotArm(bp.color, parent, bp.IsAssembler);
            if (bp.IsBooth) a.root.localPosition = Vector3.forward * Booth.Off;
            return a;
        }

        /// <summary>A câmara está a ver o braço de perto.</summary>
        public bool Seen => Crowd.Ready ? sight < Crowd.Near : near.isVisible;
        /// <summary>A que distância está a câmara que o vê, ou infinito.</summary>
        float sight = float.PositiveInfinity;
        readonly int turn;
        static int turns;
        /// <summary>Vale a pena mexer o braço nesta imagem. Fora da vista não, e muito longe já é um bloco parado.</summary>
        /// <summary>Nas contas do jogo o braço não se mexe: mexe-se depois, uma vez por imagem, se alguém o vir.</summary>
        internal bool Later => !Watched || Crowd.Ready && Crowd.Still && CatchUp != null && !now;
        bool now;
        internal Posing Now() { now = true; return new Posing { arm = this }; }
        internal struct Posing : System.IDisposable { internal RobotArm arm; public void Dispose() => arm.now = false; }
        internal bool Watched => !Crowd.Still || sight < (Crowd.Levels ? Crowd.Block * 1.05f : float.MaxValue) && (sight < 25 || (Time.frameCount + turn) % (sight < 60 ? 2 : 4) == 0);
        /// <summary>Põe o braço como devia estar, quando volta a ser visto.</summary>
        internal System.Action CatchUp;
        /// <summary>Raio que apanha a máquina, o braço levantado e a sombra dele.</summary>
        const float Round = 3.6f;
        /// <summary>Até onde se fazem as mangueiras. Mais longe que o pormenor, para não desaparecerem na troca.</summary>
        const float HoseTo = 28;

        // ---------- Com outra ferramenta ----------

        internal Transform Hand => hand;
        internal Transform Turret => turret;
        /// <summary>A ferramenta que o punho roda sobre si, para ela ficar sempre direita com a máquina.</summary>
        internal Transform Tool;
        /// <summary>Para onde vão as mangueiras com outra ferramenta, e se leva também a da areia.</summary>
        readonly RealReach.Lines lines;
        readonly bool sand;

        /// <summary>O mesmo braço, com uma ferramenta própria presa ao punho por <paramref name="dress"/>.</summary>
        internal static RobotArm WithTool(int color, Transform parent, RealReach.Lines lines, bool sand, System.Action<RobotArm, Part.Group> dress) => new RobotArm(color, parent, false, lines, sand, dress);

        /// <summary>Depois de o braço se mexer: volta a pôr a ferramenta direita.</summary>
        internal void Square() => Tool.localRotation = Quaternion.Inverse(hand.localRotation) * Quaternion.Euler(0, 90, 0);

        RobotArm(int color, Transform parent, bool twoTables, RealReach.Lines lines = null, bool sand = false, System.Action<RobotArm, Part.Group> dress = null)
        {
            (this.lines, this.sand) = (lines, sand);
            turn = turns++;
            foot = twoTables ? Between : Beside;
            at = restAt = twoTables ? new Vector3(-0.5f, 1.75f, -0.1f) : new Vector3(-0.5f, 1.7f, 0);
            root = new GameObject("Braço robô").transform;
            root.SetParent(parent, false);
            root.gameObject.layer = parent.gameObject.layer;
            var g = group = new Part.Group();
            paint = color;
            upper = Part.Get("Braço", k => { RealSaw.Upper(k); RealTips.Tubes(k, true); }).Show(root, g, color);
            near = g.First;
            turret = Part.Get("Torre", RealSaw.Turret).Show(root, g, color);
            fore = Part.Get("Antebraço", k => { RealSaw.Forearm(k); RealTips.Tubes(k, false); }).Show(root, g, color);
            fork = Part.Get("Garfo", RealSaw.Fork).Show(root, g, color);
            hand = Part.Get("Punho", RealSaw.Knuckle).Show(root, g, color);
            // Entre as mesas há menos espaço. Tudo lá dentro roda à volta do X, por isso estreitar não deforma nada.
            if (twoTables) turret.localScale = new Vector3(0.94f, 1, 1);
            Reach(at, dir);
            dress?.Invoke(this, g);
            g.Close(root.gameObject);
            root.gameObject.AddComponent<Flow>().arm = this;
        }

        /// <summary>Guarda a posição atual, para a ponta seguinte partir daqui em vez de saltar.</summary>
        public void Mark() { fromAt = at; fromDir = dir; }

        /// <summary>Mistura a posição guardada com a pedida. Com k = 1 é a pedida.</summary>
        public void Blend(Vector3 mount, Vector3 mountDir, float k, ref Vector3 pos, ref Quaternion rot)
        {
            if (k >= 1) return;
            Vector3 to = pos + rot * mount;
            rot = Quaternion.Slerp(Quaternion.FromToRotation(mountDir, fromDir), rot, k);
            // Passa por cima em vez de atravessar a peça.
            Vector3 p = Vector3.Lerp(fromAt, to, k), away = rot * mountDir;
            // Junto a uma peça alta sobe menos: só até onde o braço chega.
            float over = Mathf.Sin(k * Mathf.PI) * 0.25f, most = (Link1 + Link2) * 0.999f + (Extended ? RealReach.Stroke : 0);
            for (int i = 0; i < 5 && Away(p + Vector3.up * over, away) > most; i++) over -= Mathf.Sin(k * Mathf.PI) * 0.05f;
            p += Vector3.up * over;
            pos = p - rot * mount;
        }

        /// <summary>Do ombro ao punho, com a ponta presa aqui.</summary>
        float Away(Vector3 mount, Vector3 outward)
        {
            Vector3 w = mount + outward * Flange, d = w - foot;
            var to = d.x * d.x + d.z * d.z > 0.0025f ? Quaternion.LookRotation(new Vector3(d.x, 0, d.z)) : turret.localRotation;
            d = w - foot - to * RealSaw.Shoulder;
            return new Vector2(Vector3.Dot(d, to * Vector3.forward), d.y).magnitude;
        }

        /// <summary>Onde a mangueira entra na ponta e para que lado sai. Sem isto acaba no punho.</summary>
        Vector3 plug, plugDir;
        bool plugged;

        /// <summary>Leva o punho ao encaixe da ponta. <paramref name="outward"/> aponta da ponta para o braço.</summary>
        public void Reach(Vector3 mount, Vector3 outward) { plugged = false; Bend(mount, outward); }
        public void Reach(Vector3 mount, Vector3 outward, Vector3 plug, Vector3 plugDir)
        {
            this.plug = plug;
            this.plugDir = plugDir;
            // Se a ponta ficou à espera por baixo da mesa, a mangueira não vai atrás dela.
            plugged = mount.y >= BeltPath.Top;
            Bend(mount, outward);
        }

        /// <summary>
        /// As seis juntas de um braço a sério: a torre roda, o ombro e o cotovelo levam o punho ao sítio, e o garfo roda na ponta
        /// do antebraço para a ponta poder ficar virada para qualquer lado.
        /// </summary>
        void Bend(Vector3 mount, Vector3 outward)
        {
            at = mount;
            dir = outward;
            // Por baixo da mesa o braço não chega: fica à espera.
            if (mount.y < BeltPath.Top) { mount = restAt; outward = Vector3.up; }
            Vector3 w = mount + outward * Flange, d = w - foot;
            if (d.x * d.x + d.z * d.z > 0.0025f) turret.localRotation = Quaternion.LookRotation(new Vector3(d.x, 0, d.z));
            turret.localPosition = foot;
            Vector3 fwd = turret.localRotation * Vector3.forward, right = turret.localRotation * Vector3.right, up = Vector3.up;
            shoulder = foot + turret.localRotation * RealSaw.Shoulder;
            d = w - shoulder;
            float x = Vector3.Dot(d, fwd), len = Mathf.Max(0.12f, new Vector2(x, d.y).magnitude);
            // O braço nunca estica. Com a extensão, o tubo sai só o que faltar, quando o cotovelo já está quase direito.
            const float most = (Link1 + Link2) * 0.999f;
            float over = Mathf.Max(0, len - most), slid = Extended ? Mathf.Clamp(len - 0.97f * (Link1 + Link2), 0, RealReach.Stroke) : 0, l1 = Link1, l2 = Link2 + slid;
            // Por cima e sem ir para além do meio da mesa, só pode ser da altura.
            if (over > Lacked) (Lacked, LackedAbove) = (over, outward.y > 0.7f && new Vector2(mount.x - foot.x, mount.z - foot.z).magnitude < new Vector2(foot.x, foot.z).magnitude + 0.1f);
            over = Mathf.Max(0, over - (Extended ? RealReach.Stroke : 0));
            Longest = Mathf.Max(Longest, 1 + over / most);
            if (over > ArmReach.Slack)
            {
                // Não chega: fica todo estendido na direção do trabalho, e a ponta fica por alcançar.
                w = shoulder + (fwd * x + up * d.y).normalized * (l1 + l2) * 0.999f;
                d = w - shoulder;
                (x, len) = (Vector3.Dot(d, fwd), (l1 + l2) * 0.999f);
            }
            len = Mathf.Min(len, (l1 + l2) * 0.999f);
            float rise = Mathf.Atan2(d.y, x) + Mathf.Acos(Mathf.Clamp((l1 * l1 + len * len - l2 * l2) / (2 * l1 * len), -1, 1));
            Vector3 one = fwd * Mathf.Cos(rise) + up * Mathf.Sin(rise), elbow = shoulder + one * l1, two = (w - elbow).normalized;
            Put(upper, shoulder, right, one);
            Put(fore, elbow, right, two);

            // O eixo do punho fica a direito com o antebraço e com a ponta. Dos dois lados possíveis, o mais perto do que estava.
            if (Vector3.Dot(axis, right) < -0.2f) axis = right;
            Vector3 a = Vector3.Cross(outward, two);
            if (Vector3.Dot(a, axis) < 0) a = -a;
            axis = Vector3.ProjectOnPlane(a + axis * 0.06f, outward).normalized;
            Put(fork, w - two * Link2, Vector3.ProjectOnPlane(axis, two).normalized, two);
            Put(hand, w, axis, outward);
            moved = true;
        }

        // ---------- Extensão ----------

        /// <summary>Tem a extensão: um tubo de aço que sai do antebraço até 30 cm.</summary>
        public bool Extended { get; private set; }
        /// <summary>O mais que faltou a um braço normal desde que se pôs a zero, em metros.</summary>
        internal float Lacked;
        /// <summary>Onde mais faltou, trabalhava a peça por cima.</summary>
        internal bool LackedAbove;
        internal GameObject Root => root.gameObject;
        readonly Part.Group group;
        readonly int paint;
        GameObject sleeve, tube;

        /// <summary>Monta ou tira a extensão.</summary>
        public void Extend(bool on)
        {
            if (Extended == on) return;
            Extended = on;
            if (on && !sleeve)
            {
                sleeve = Part.Get("Extensão, camisa", RealReach.Sleeve).Show(fore, group, paint).gameObject;
                tube = Part.Get("Extensão, tubo", RealReach.Tube).Show(fork, group, paint).gameObject;
                group.Close(root.gameObject);
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.gameObject.layer;
            }
            if (sleeve) { sleeve.SetActive(on); tube.SetActive(on); }
            Bend(at, dir);
        }

        // ---------- Manutenção ----------

        /// <summary>Onde fica a ponta com o braço parado para manutenção: estendido para a frente, com as tampas viradas para fora da máquina.</summary>
        Vector3 ServeAt => foot + RealSaw.Shoulder + new Vector3(0, 0.07f - Flange, 0.8f);
        /// <summary>Tem a torre e o garfo abertos no lugar dos dele, e as mangueiras não passam à frente das tampas.</summary>
        bool opened;
        internal Transform Fork => fork;
        internal int Paint => paint;

        /// <summary>Faz uma coisa com o sítio de descanso trocado pelo da manutenção.</summary>
        internal void Serving(System.Action pose)
        {
            var was = restAt;
            restAt = ServeAt;
            try { pose(); } finally { restAt = was; }
        }

        /// <summary>Esconde a torre e o garfo, para se porem no lugar os que se abrem, ou volta a mostrá-los.</summary>
        internal void Open(bool on)
        {
            opened = on;
            moved = true;
            foreach (var t in new[] { turret, fork }) foreach (Transform c in t) if (c.name is "Perto" or "Sombra" or "Meio" or "Longe") c.gameObject.SetActive(!on);
        }

        /// <summary>O mais que faltou a algum braço para chegar ao trabalho. 1 é nada.</summary>
        public static float Longest { get; internal set; } = 1;

        static void Put(Transform t, Vector3 p, Vector3 x, Vector3 y)
        {
            t.localPosition = p;
            t.localRotation = Quaternion.LookRotation(Vector3.Cross(x, y), y);
        }

        // ---------- Mangueiras a mais ----------

        /// <summary>
        /// Uma mangueira ou um cabo que só algumas pontas têm: por onde vai no braço (x), a que distância contorna o punho (wide, ou 0 para
        /// passar por cima), e onde entra na ponta e de que lado, no espaço da flange dela.
        /// </summary>
        internal sealed class Lead { public string mat; public float r, length; public bool ribs; public float x, wide; public Vector3 end, way; }
        Lead[] leads, dressed;
        Vector3 leadAt;
        Quaternion leadRot = Quaternion.identity;
        Transform leadRoot;
        readonly System.Collections.Generic.List<Hose> more = new System.Collections.Generic.List<Hose>();

        /// <summary>As mangueiras da ponta que o braço leva agora, e onde está a flange dela. Null se não tem nenhuma a mais.</summary>
        internal void Carry(Lead[] l, Vector3 at, Quaternion rot) => (leads, leadAt, leadRot) = (l, at, rot);

        void Leads()
        {
            if (leads != dressed || leads != null && !leadRoot)
            {
                if (leadRoot) Kit.DestroyTree(leadRoot.gameObject);
                more.Clear();
                leadRoot = null;
                dressed = leads;
                if (leads != null)
                {
                    leadRoot = new GameObject("Mangueiras da ponta").transform;
                    leadRoot.SetParent(tubes, false);
                    leadRoot.gameObject.layer = tubes.gameObject.layer;
                    foreach (var l in leads) more.Add(new Hose("Mangueira a mais", leadRoot, Mats.Sample(l.mat), l.r, l.length, l.ribs));
                }
            }
            for (int i = 0; i < more.Count; i++)
            {
                var l = leads[i];
                float x = l.x;
                Vector3 At(Transform q, float a, float b, float c) => q.localPosition + q.localRotation * new Vector3(a, b, c);
                Vector3 e = leadAt + leadRot * l.end, w = leadRot * l.way.normalized, along = fore.localRotation * Vector3.up, top = fore.localRotation * Vector3.back;
                var p = new System.Collections.Generic.List<Vector3> { At(turret, x, 0.735f, -0.145f), At(turret, x, 0.8f, -0.15f), At(upper, x, 0.19f, -0.114f), At(upper, x, 0.35f, -0.115f), At(upper, x, 0.5f, -0.114f), At(upper, x, 0.68f, -0.15f), At(fore, x, 0.07f, -0.153f), At(fore, x, 0.2f, -0.118f) };
                if (l.wide > 0)
                {
                    p.Add(At(fore, x, 0.36f, -0.107f));
                    p.Add(At(fore, x, 0.5f, -0.1f));
                    Vector3 flank = leadRot * (Vector3.right * Mathf.Sign(l.end.x));
                    p.Add(hand.localPosition - along * 0.135f + (top + flank * 1.3f).normalized * (l.wide + 0.012f));
                    p.Add(hand.localPosition - along * 0.02f + flank * (l.wide + 0.012f) + top * 0.02f);
                    p.Add(e + w * 0.075f);
                }
                else
                {
                    // Da boca do resguardo, que está para cima, por cima do punho.
                    Vector3 far = e + w * 0.24f, from = At(fore, x, 0.33f, -0.125f);
                    p.Add(from);
                    p.Add(Vector3.Lerp(from, far, 0.5f) + top * 0.035f);
                    p.Add(e + w * 0.13f);
                    p.Add(e + w * 0.05f);
                }
                p.Add(e);
                more[i].Set(p.ToArray());
            }
        }

        // ---------- Mangueiras ----------

        /// <summary>As mangueiras dobram-se com o braço e são milhares de vértices: só existem nos braços que se veem de perto.</summary>
        Hose main, air, cable, feed;
        Transform tubes;
        bool moved;
        float away;
        static int made;

        sealed class Flow : MonoBehaviour
        {
            public RobotArm arm;
            bool placed;
            Vector3 middle;
            void LateUpdate()
            {
                if (Crowd.Ready)
                {
                    // A máquina não sai do sítio: basta ver onde está de vez em quando.
                    if (!placed || (Time.frameCount + arm.turn) % 32 == 0) (placed, middle) = (true, arm.root.position + Vector3.up * 0.9f);
                    arm.sight = Crowd.Sight(middle, Round);
                    if (arm.Watched) arm.CatchUp?.Invoke();
                }
                arm.Tubes();
            }
        }

        void Tubes()
        {
            bool seen = Crowd.Ready ? sight < (Crowd.Levels ? HoseTo : Crowd.Near) : near.isVisible;
            if (tubes && tubes.gameObject.activeSelf != seen) tubes.gameObject.SetActive(seen);
            if (!seen)
            {
                if (!tubes || (away += Time.unscaledDeltaTime) < 10) return;
                foreach (var h in new[] { main, air, cable, feed }) h?.Drop();
                foreach (var h in more) h.Drop();
                Kit.DestroyTree(tubes.gameObject);
                tubes = null;
                return;
            }
            away = 0;
            if (!tubes)
            {
                // Uma por imagem, para não parar o jogo quando aparecem muitas ao mesmo tempo.
                if (made == Time.frameCount) return;
                made = Time.frameCount;
                Dress();
                return;
            }
            if (Crowd.Ready)
            {
                bool dark = !Crowd.Levels || sight < 10;
                main.Dark = air.Dark = cable.Dark = dark;
                if (feed != null) feed.Dark = dark;
                foreach (var h in more) h.Dark = dark;
                // Com folga, para não andar sempre a trocar com a câmara parada na fronteira.
                if (Crowd.Levels && (sight > 11 || sight < 10))
                {
                    bool plain = sight > 11;
                    main.Plain = air.Plain = cable.Plain = plain;
                    if (feed != null) feed.Plain = plain;
                    foreach (var h in more) h.Plain = plain;
                }
            }
            if (!moved || Crowd.Ready && sight >= 12 && (Time.frameCount + turn) % 2 != 0) return;
            Hose.Together = Crowd.Ready;
            Flex();
            Hose.Together = false;
        }

        /// <summary>Para os ensaios: quanto as mangueiras desenhadas falham o braço, em metros, ou -1 se não as tem à vista.</summary>
        internal float HoseGap() => !tubes || !tubes.gameObject.activeSelf || moved ? -1 : Mathf.Max(main.Gap(), Mathf.Max(air.Gap(), cable.Gap()));

        /// <summary>Faz já as mangueiras, para uma fotografia.</summary>
        public void Dress()
        {
            if (tubes) return;
            tubes = new GameObject("Mangueiras").transform;
            tubes.SetParent(root, false);
            tubes.gameObject.layer = root.gameObject.layer;
            main = new Hose("Mangueira", tubes, Mats.Sample(lines?.main ?? "RealHose"), lines?.mainR ?? 0.0215f, 2.15f, lines?.ribs ?? true);
            air = new Hose("Tubo de ar", tubes, Mats.Sample(lines?.air ?? "RealAir"), 0.0055f, 2.2f, false);
            if (sand) feed = new Hose("Mangueira da areia", tubes, Mats.Sample("RealCabinet"), 0.0065f, 2.6f, false);
            cable = new Hose("Cabo", tubes, Mats.Sample("RealHose"), 0.0075f, 1.2f, false);
            Flex();
        }

        /// <summary>Passam pelas abraçadeiras e fazem folga nas juntas.</summary>
        void Flex()
        {
            moved = false;
            Leads();
            Vector3 T(float a, float b, float c) => turret.localPosition + turret.localRotation * new Vector3(a * turret.localScale.x, b, c);
            Vector3 U(float a, float b, float c) => upper.localPosition + upper.localRotation * new Vector3(a, b, c);
            Vector3 F(float a, float b, float c) => fore.localPosition + fore.localRotation * new Vector3(a, b, c);
            // Com a extensão, a mangueira faz um laço de folga, que estica com o tubo.
            float slid = Extended ? (fork.localPosition - fore.localPosition).magnitude : 0;
            Vector3 Loop(float a, float c) => F(a, 0.62f + slid * 0.4f, c - 0.035f - (RealReach.Stroke - slid) * 0.3f);
            Vector3 H(float a, float b, float c) => hand.localPosition + hand.localRotation * new Vector3(a, b, c);
            Vector3 end = plugged ? plug : H(0.045f, -0.085f, -0.03f), way = plugged ? plugDir : (hand.localRotation * new Vector3(1, 0.5f, -0.5f)).normalized;
            if (lines != null) (end, way) = (H(0.077f, -Flange + 0.002f, 0), dir);
            // A caminho da ponta passa ao lado do punho, do lado em que ela tem a ligação.
            Vector3 side = Vector3.ProjectOnPlane(end - hand.localPosition, dir);
            side = side.sqrMagnitude > 1e-4f ? side.normalized : fork.localRotation * Vector3.right;
            if (opened) side = fork.localRotation * Vector3.right;
            Vector3 by = hand.localPosition + side * 0.125f + dir * 0.02f;
            main.Set(T(-0.055f, 0.74f, -0.145f), T(-0.055f, 0.82f, -0.15f), U(-0.055f, 0.19f, -0.125f), U(-0.055f, 0.35f, -0.122f), U(-0.055f, 0.5f, -0.125f), U(-0.055f, 0.69f, -0.155f),
                F(-0.05f, 0.1f, -0.15f), F(-0.045f, 0.31f, -0.12f), F(-0.045f, 0.44f, -0.11f), F(-0.045f, 0.56f, -0.108f), Extended ? Loop(-0.04f, -0.11f) : Vector3.Lerp(F(-0.02f, 0.68f, -0.14f), by, 0.35f), by, end + way * 0.05f, end);
            if (lines != null)
            {
                // No espaço da flange. Com a ferramenta rodada no punho, o tubo acompanha-a aos poucos.
                var spun = Tool ? Tool.localRotation : Quaternion.identity;
                Vector3 E(int i) => hand.localPosition + hand.localRotation * (Quaternion.Slerp(Quaternion.identity, spun, (i + 1f) / lines.airEnd.Length) * lines.airEnd[i] - Vector3.up * Flange);
                air.Set(T(0.005f, 0.74f, -0.145f), T(0.005f, 0.82f, -0.145f), U(-0.018f, 0.19f, -0.115f), U(-0.02f, 0.35f, -0.104f), U(-0.02f, 0.5f, -0.112f), U(-0.018f, 0.7f, -0.13f),
                    F(-0.012f, 0.1f, -0.125f), F(-0.01f, 0.31f, -0.105f), F(-0.014f, 0.44f, -0.088f), F(-0.01f, 0.56f, -0.095f), F(-0.03f, 0.72f, -0.1f), H(-0.06f, 0.03f, 0.075f), E(0), E(1), E(2), E(3));
                if (sand)
                {
                    Vector3 o = RealGlass.SandOut, p = RealGlass.SandIn;
                    Vector3 G(float b, float c) => H(p.x, p.y + b - Flange, p.z + c);
                    feed.Set(T(o.x, o.y, o.z), T(o.x + 0.03f, o.y + 0.12f, o.z - 0.06f), T(-0.13f, 0.78f, -0.17f), U(-0.085f, 0.19f, -0.13f), U(-0.085f, 0.5f, -0.135f), U(-0.08f, 0.69f, -0.16f),
                        F(-0.075f, 0.1f, -0.155f), F(-0.07f, 0.31f, -0.13f), F(-0.07f, 0.56f, -0.12f), G(0.16f, 0.06f), G(0.05f, 0.035f), G(0.015f, 0.009f), G(0, 0));
                }
            }
            else if (opened) air.Set(T(0.005f, 0.74f, -0.145f), T(0.005f, 0.82f, -0.145f), U(-0.018f, 0.19f, -0.115f), U(-0.02f, 0.35f, -0.104f), U(-0.02f, 0.5f, -0.112f), U(-0.018f, 0.7f, -0.13f),
                F(-0.012f, 0.1f, -0.125f), F(-0.01f, 0.31f, -0.105f), F(-0.014f, 0.44f, -0.088f), F(-0.01f, 0.56f, -0.095f), Extended ? Loop(0.05f, -0.09f) : F(0.05f, 0.7f, -0.1f), H(0.107f, 0.03f, 0.05f), H(0.075f, -0.07f, 0.095f), H(0.01f, -0.1f, 0.06f), H(-0.015f, -0.1f, 0.047f));
            else air.Set(T(0.005f, 0.74f, -0.145f), T(0.005f, 0.82f, -0.145f), U(-0.018f, 0.19f, -0.115f), U(-0.02f, 0.35f, -0.104f), U(-0.02f, 0.5f, -0.112f), U(-0.018f, 0.7f, -0.13f),
                F(-0.012f, 0.1f, -0.125f), F(-0.01f, 0.31f, -0.105f), F(-0.014f, 0.44f, -0.088f), F(-0.01f, 0.56f, -0.095f), Extended ? Loop(-0.005f, -0.09f) : F(-0.03f, 0.72f, -0.1f), H(-0.06f, 0.03f, 0.075f), H(-0.035f, -0.06f, 0.075f), H(-0.015f, -0.1f, 0.047f));
            cable.Set(T(0.045f, 0.74f, -0.145f), T(0.045f, 0.82f, -0.145f), U(0.012f, 0.19f, -0.105f), U(0.012f, 0.35f, -0.094f), U(0.012f, 0.5f, -0.1f), U(0.02f, 0.72f, -0.115f),
                F(0.03f, 0.03f, -0.19f), F(0.048f, 0.07f, -0.2f), F(0.048f, 0.07f, -0.18f));
        }
    }
}
