using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O braço de uma máquina ao lado do tapete: vai buscar a peça ao tapete que passa atrás, sem o parar, e pousa-a na mesa. A garra desce a
    /// acompanhar a peça, aperta-a em andamento, levanta-a, roda à volta do pé e larga-a virada como se tivesse vindo de um tapete.
    /// As posições são no espaço da máquina, com a mesa em x = 0 e o tapete em z = -1.
    /// </summary>
    sealed class Picker
    {
        const float S = PartItem.Scale;
        const float SwingTime = 0.42f, LowerTime = 0.2f, OpenTime = 0.12f;
        /// <summary>Enquanto sai do tapete, a peça continua a andar com ele, para a de trás não lhe bater. Isto é quanto demora a travar no fim, e o mais que anda.</summary>
        const float Brake = 0.14f, Most = 0.62f;
        /// <summary>Onde a peça já está fora do tapete e se pode virar, e o mais perto que passa do pé do braço.</summary>
        const float Out = -0.37f, Near = 0.57f;
        /// <summary>O mais que a garra demora a descer, e o mais que o tapete pode andar entretanto.</summary>
        const float DownTime = 0.36f, Chase = 1.1f;
        /// <summary>Dos dedos: comprimento, e a que distância da ponta fica o meio da borracha.</summary>
        const float Finger = 0.31f, Pad = 0.058f;
        /// <summary>Da trave ao encaixe do braço.</summary>
        const float Hub = 0.06f + 0.056f;
        /// <summary>Quanto a peça sobe antes de rodar, e quanto a garra abre a mais.</summary>
        const float Clear = 0.13f, Spread = 0.05f;
        static readonly Vector3 Foot = new Vector3(-1, 0, 0);
        /// <summary>Onde a ponta dos dedos espera, por cima da maior peça que pode passar.</summary>
        static readonly Vector3 Hover = new Vector3(-0.38f, BeltPath.Top + S + 0.05f, -0.92f);

        enum Stage { Espera, Desce, Leva }
        struct Hold { public float palm, left, right; }

        readonly RobotArm arm;
        readonly GameObject claw;
        readonly Transform beam, neck;
        readonly Transform[] fingers = new Transform[2];
        Stage stage;
        PartItem item;
        Hold hold = new Hold { palm = 0.25f, left = 0.16f, right = 0.16f }, had;
        float clock, down;
        /// <summary>A peça no tapete: onde está agora, para onde está virada e com que velocidade anda.</summary>
        Vector3 at, going, from, up;
        float yaw;
        /// <summary>Onde a garra estava quando começou a descer: a ponta dos dedos.</summary>
        Vector3 tipFrom, tip;
        float yawFrom, tipYaw;

        public Picker(Transform root, RobotArm arm)
        {
            this.arm = arm;
            claw = new GameObject("Garra do tapete") { layer = root.gameObject.layer };
            claw.transform.SetParent(root, false);
            var g = new Part.Group();
            beam = new GameObject("Trave").transform;
            beam.SetParent(claw.transform, false);
            Part.Get("Trave da garra", RealTips.Beam).Show(beam, g);
            for (int i = 0; i < 2; i++)
            {
                fingers[i] = new GameObject("Dedo").transform;
                fingers[i].SetParent(beam, false);
                var f = Part.Get("Dedo da garra", RealTips.Claw).Show(fingers[i], g);
                if (i == 0) f.localRotation = Quaternion.Euler(0, 180, 0);
            }
            neck = new GameObject("Encaixe").transform;
            neck.SetParent(claw.transform, false);
            Part.Get("Encaixe", RealTips.Neck).Show(neck, g);
            g.Close(claw);
            foreach (var t in claw.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = claw.layer;
        }

        public void Show(bool on) { if (claw.activeSelf != on) claw.SetActive(on); }
        /// <summary>Tem uma peça na mão, ou vai a caminho dela.</summary>
        public bool Busy => stage != Stage.Espera;
        public bool Reaching => stage == Stage.Desce;
        internal PartItem Item => item;
        /// <summary>A tirar uma peça que estava parada: enquanto não estiver fora do tapete, as de trás não podem avançar para o lugar dela.</summary>
        public bool Clearing => stage == Stage.Leva && going == Vector3.zero && clock < Pull(going) * 0.85f;
        /// <summary>Para os ensaios: 0 à espera, 1 a descer, 2 com a peça, e há quanto tempo.</summary>
        internal (int stage, float clock) Now => ((int)stage, clock);
        /// <summary>A que altura da peça a garra a aperta, a contar do tapete. Para os ensaios.</summary>
        internal (float left, float right, float palm) Grip => (hold.left, hold.right, hold.palm);

        /// <summary>Por onde se pega nesta peça: o sítio mais largo a que os dedos chegam, o mais em baixo possível.</summary>
        static Hold For(PartShape s)
        {
            if (known.TryGetValue(s, out var h)) return h;
            if (known.Count > 2000) known.Clear();
            float half = s.size.y * 0.5f * S, best = -1;
            // O meio da borracha: a ponta não toca no tapete, e a trave não toca no cimo da peça.
            float low = Mathf.Max(-half + Pad + 0.006f, half + 0.045f - Finger + Pad), high = Mathf.Max(low, half - 0.02f);
            for (int i = 0; i <= 8; i++)
            {
                float y = Mathf.Lerp(low, high, i / 8f), on = Mathf.Clamp(y, -half * 0.96f, half * 0.96f) / S;
                float l = -Joint.ClampAt(s, on, 0, -1) * S, r = Joint.ClampAt(s, on, 0, 1) * S;
                if (l + r <= best + 0.004f) continue;
                best = l + r;
                h = new Hold { palm = y - Pad + Finger, left = l + 0.004f, right = r + 0.004f };
                if (high == low) break;
            }
            return known[s] = h;
        }
        static readonly System.Collections.Generic.Dictionary<PartShape, Hold> known = new System.Collections.Generic.Dictionary<PartShape, Hold>();

        /// <summary>A que distância do pé o braço ainda pega numa coisa cujo encaixe fica a esta altura.</summary>
        static float Span(float mount, bool extended)
        {
            float l = (RealSaw.Link1 + RealSaw.Link2) * 0.999f + (extended ? RealReach.Stroke : 0), y = mount + RobotArm.Flange - RealSaw.Shoulder.y;
            return y >= l ? 0 : Mathf.Sqrt(l * l - y * y) + RealSaw.Shoulder.z;
        }

        /// <summary>Até que x, no meio do tapete de trás, o braço chega para levantar esta peça.</summary>
        static float Far(PartShape s, bool extended)
        {
            float d = Span(BeltPath.Top + s.size.y * 0.5f * S + For(s).palm + Hub + 0.05f, extended);
            return Mathf.Min(0.42f, Foot.x + Mathf.Sqrt(Mathf.Max(0, d * d - 1)));
        }

        /// <summary>Quanto demora a peça a sair do tapete: num tapete rápido, menos.</summary>
        static float Pull(Vector3 v) => Mathf.Lerp(0.32f, 0.22f, Mathf.InverseLerp(1.6f, 4, v.magnitude));
        static float Along(Vector3 v) => Pull(v) - Brake / 2;
        static Vector3 Slide(Vector3 v) => v * Mathf.Min(Along(v), Most / Mathf.Max(0.01f, v.magnitude));

        static float Down(float speed) => Mathf.Min(DownTime, Chase / Mathf.Max(0.01f, speed));

        /// <summary>É agora que a garra tem de começar a descer para apanhar esta peça? As posições são no espaço da máquina.</summary>
        /// <param name="v">Metros por segundo.</param>
        /// <param name="any">O tapete está parado há um bocado: serve qualquer uma a que o braço chegue.</param>
        public bool Ready(PartShape s, Vector3 at, Vector3 v, float pace, bool any)
        {
            float t = Down(v.magnitude) / Mathf.Max(0.2f, pace), far = Far(s, arm.Extended);
            // Depois de apertada ainda anda um bocado com o tapete, enquanto sai dele.
            Vector3 meet = at + v * t, end = meet + Slide(v);
            if (Mathf.Abs(meet.z + 1) > 0.3f || meet.x > far || end.x > 0.25f || Mathf.Min(meet.x, end.x) < -1.48f) return false;
            // As que já vão atrás do pé do braço ficam para outra máquina: para as trazer passava por cima das seguintes.
            return any || Mathf.Min(meet.x, end.x) > Mathf.Min(-0.5f, far - 0.1f + Mathf.Min(0, end.x - meet.x));
        }

        /// <summary>Vai buscar esta peça.</summary>
        public void Begin(PartItem p, Vector3 v)
        {
            (item, stage, clock, down) = (p, Stage.Desce, 0, Down(v.magnitude));
            (tipFrom, yawFrom, had, hold) = (tip, tipYaw, hold, For(p.Shape));
        }

        /// <summary>A peça já não está ali: foi apagada, ou seguiu caminho.</summary>
        public void Drop() { stage = Stage.Espera; item = null; }

        /// <summary>Onde a peça vai no tapete, enquanto a garra desce.</summary>
        public void Follow(Vector3 at, float yaw, Vector3 v) => (this.at, this.yaw, going) = (at, yaw, v);

        /// <summary>A garra já chegou à peça: é agora que ela sai do tapete.</summary>
        public bool Touching => stage == Stage.Desce && clock >= down;

        /// <summary>A peça já saiu do tapete e é filha da máquina.</summary>
        public void Take()
        {
            (stage, clock, from) = (Stage.Leva, 0, at);
            float reach = new Vector2(from.x - Foot.x, from.z).magnitude, most = 0;
            for (int i = 1; i <= 13; i++) if (Span(from.y + hold.palm + Hub + i * 0.01f, arm.Extended) >= reach) most = i * 0.01f;
            up = Vector3.up * Mathf.Clamp(most, 0.03f, Clear);
        }

        /// <summary>Um passo. Verdadeiro quando a peça ficou pousada na mesa e a garra já a largou.</summary>
        public bool Tick(float dt)
        {
            clock += dt;
            if (stage != Stage.Leva || clock < Pull(going) + SwingTime + LowerTime + OpenTime) return false;
            // Fica com a garra aberta: o braço parte daqui para o primeiro passo.
            Pose();
            Drop();
            return true;
        }

        static float Ease(float u) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(u));

        /// <summary>Põe a garra, a peça e o braço como devem estar agora.</summary>
        public void Pose()
        {
            if (stage == Stage.Desce)
            {
                // Primeiro alinha por cima da peça, e depois desce a direito com ela.
                float u = Mathf.Clamp01(clock / down), k = Ease(u / 0.7f), low = u * u * (3 - 2 * u);
                float turn = Turn(yaw);
                var g = new Hold { palm = hold.palm, left = Mathf.Lerp(had.left, hold.left, k), right = Mathf.Lerp(had.right, hold.right, k) };
                Vector3 to = at + Vector3.up * (hold.palm - Finger), p = Vector3.Lerp(tipFrom, to, k);
                p.y = Mathf.Lerp(tipFrom.y, to.y, low);
                Set(p, Mathf.LerpAngle(yawFrom, turn, k), g, 1 - Ease((u - 0.75f) / 0.25f));
                return;
            }
            if (stage != Stage.Leva || item == null) return;
            float t = clock;
            Vector3 table = ToolVisual.Center(item.Shape), a = from + Slide(going) + up, b = table + Vector3.up * Mathf.Max(up.y, 0.1f), c;
            float face = yaw, loose = 0;
            // Para fora do tapete, sem se encostar ao pé do braço.
            float side = Mathf.Abs(a.x - Foot.x);
            a.z = Mathf.Max(a.z, Mathf.Min(Out, side < Near ? -Mathf.Sqrt(Near * Near - side * side) : Out));
            float pull = Pull(going);
            if (t < pull)
            {
                // Sobe já, puxa logo a seguir, e só trava ao comprido no fim.
                float brake = Mathf.Max(0, t - pull + Brake);
                c = from + Slide(going) * ((t - brake * brake / (2 * Brake)) / Along(going)) + up * Ease(t / 0.14f);
                c.z = Mathf.Lerp(c.z, a.z, Ease((t - 0.03f) / (pull - 0.03f)));
            }
            else if ((t -= pull) < SwingTime)
            {
                float u = Ease(t / SwingTime);
                Vector3 p = a - Foot, q = b - Foot;
                float w = Mathf.LerpAngle(Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, Mathf.Atan2(q.x, q.z) * Mathf.Rad2Deg, u) * Mathf.Deg2Rad, r = Mathf.Lerp(new Vector2(p.x, p.z).magnitude, new Vector2(q.x, q.z).magnitude, u);
                c = Foot + new Vector3(Mathf.Sin(w) * r, Mathf.Lerp(p.y, q.y, u), Mathf.Cos(w) * r);
                face = Mathf.LerpAngle(yaw, 0, Ease((t / SwingTime - 0.3f) / 0.7f));
            }
            else
            {
                t -= SwingTime;
                c = Vector3.Lerp(b, table, Ease(t / LowerTime));
                face = 0;
                loose = Ease((t - LowerTime) / OpenTime);
            }
            item.t.localPosition = c;
            item.t.localRotation = Quaternion.Euler(0, face, 0);
            // A garra pode ter pegado na peça pelo outro lado: entre as duas voltas, a mais curta para o punho.
            Set(c + Vector3.up * (hold.palm - Finger), face + Flip, hold, loose);
        }

        /// <summary>Os dois dedos são iguais: a garra roda para o lado que ficar mais perto do que já estava.</summary>
        float Turn(float want) { Flip = Mathf.Abs(Mathf.DeltaAngle(yawFrom, want)) > 90 ? 180 : 0; return want + Flip; }
        float Flip;

        /// <param name="p">A ponta dos dedos.</param>
        void Set(Vector3 p, float turn, Hold g, float open, float k = 1)
        {
            (tip, tipYaw) = (p, turn);
            Show(true);
            Vector3 pos = p + Vector3.up * Finger, mount = Vector3.up * Hub;
            var rot = Quaternion.Euler(0, turn, 0);
            arm.Blend(mount, Vector3.up, k, ref pos, ref rot);
            claw.transform.localPosition = pos;
            claw.transform.localRotation = rot;
            bool turned = Flip != 0;
            fingers[0].localPosition = Vector3.left * ((turned ? g.right : g.left) + open * Spread);
            fingers[1].localPosition = Vector3.right * ((turned ? g.left : g.right) + open * Spread);
            neck.localPosition = mount;
            arm.Reach(pos + rot * mount, rot * Vector3.up);
            arm.Carry(null, default, Quaternion.identity);
        }

        /// <summary>À espera da próxima peça, por cima do tapete.</summary>
        public void Rest(float k)
        {
            Flip = 0;
            Set(Hover, 90, hold, 1, k);
        }
    }
}
