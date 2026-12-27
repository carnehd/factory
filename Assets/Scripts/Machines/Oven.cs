using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using Phase = Factory.RealFurnace.Phase;
using K = Factory.RealKiln;

namespace Factory
{
    /// <summary>
    /// O forno de vidro na fábrica e na Oficina: as partes do <see cref="RealFurnace"/> aprovado, a trabalhar ao ritmo do jogo. A caixa de
    /// areia para no meio do tapete, dois braços puxam-na para dentro da caixa do elevador, o molde desce e fecha, o vidro cai e, nas peças
    /// ocas, o ar abre-as por dentro. O molde tem a forma do passo Molde. As regras e os tempos são os de sempre.
    /// </summary>
    sealed class Oven
    {
        const float T = BeltPath.Top, S = PartItem.Scale, Floor = T + 0.0095f, Tip = T + 0.745f, Blow = T + 0.72f, Pulled = 0.86f;
        /// <summary>Quanto a boca é mais alta e a cuba mais baixa do que no modelo inteiro.</summary>
        const float Taller = 0.135f, Lower = 0.14f, Hinge = T + 0.335f + Taller - 0.045f;
        /// <summary>Quanto a caixa sobe para o prato lhe passar por baixo.</summary>
        const float Raised = 0.011f;
        /// <summary>Onde está o quadro elétrico, com a luz de estado.</summary>
        internal static readonly Vector3 PanelAt = new Vector3(-0.95f, 1.36f, -0.3f);
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

        // ---------- Partes, iguais em todos os fornos ----------

        /// <summary>O modelo inteiro, montado uma vez e escondido: um com o pormenor todo e outro leve, para ao longe.</summary>
        static RealFurnace near, far;
        static Transform store;

        static void Prepare()
        {
            if (store) return;
            store = new GameObject("Partes do forno").transform;
            store.gameObject.SetActive(false);
            (RealFurnace.Taller, RealFurnace.Lower) = (Taller, Lower);
            try
            {
                near = new RealFurnace(store);
                Mold.Rough = true;
                far = new RealFurnace(store);
            }
            finally { (RealFurnace.Taller, RealFurnace.Lower, Mold.Rough) = (0, 0, false); }
            // O modelo acaba de se montar já numa pose: as partes tiram-se de lá com tudo a direito.
            foreach (var f in new[] { near, far })
            {
                foreach (string n in new[] { "Prato", "Garfo", "Braço do sopro", "Braço do sopro/Bocal" }) f.t.Find(n).localPosition = Vector3.zero;
                foreach (string n in new[] { "Garfo/Gancho 0", "Garfo/Gancho 1", "Rolo 0", "Fuso 0" }) f.t.Find(n).localRotation = Quaternion.identity;
                for (int i = 0; i < 9; i++) f.t.Find("Tira " + i).localRotation = Quaternion.identity;
                f.t.Find("Braço do sopro/Haste").localScale = f.t.Find("Areia do mostrador").localScale = Vector3.one;
                for (int i = 0; i < 5; i++) f.t.Find("Balde " + i).localPosition = new Vector3(-1.35f, 1.2f + i * 0.13f, -0.095f);
            }
        }

        /// <summary>As partes com estes nomes, vistas a partir de um ponto do forno.</summary>
        static Part Take(string name, Vector3 from, params string[] names)
        {
            Prepare();
            return Part.From("Forno, " + name, from, f => (f ? far : near).t, names);
        }

        // ---------- Forno de passar ----------

        /// <summary>O modelo do forno de passar tem a frente em +X; na fábrica as peças andam para +Z.</summary>
        internal static readonly Quaternion Ahead = Quaternion.Euler(0, -90, 0);

        static Part Own(string name, Action<RealSaw.Link> make) => Part.Get("Forno de passar, " + name, make);

        /// <summary>Uma das luzes da coluna: 0 verde, 1 amarela, 2 vermelha.</summary>
        internal static GameObject Lamp(Transform root, int which)
        {
            var g = new Part.Group();
            var t = Own("luz " + which, k => RealLine.Glow(k.On, which)).Show(root, g, 0, false);
            (t.localPosition, t.localRotation) = (Ahead * K.LampAt, Ahead);
            return t.gameObject;
        }

        static GameObject Through(MachineBlueprint bp, GameObject root)
        {
            var g = new Part.Group();
            var body = Own("corpo", k => { K.Body(k.On); K.GuardPane(k.On); }).Show(root.transform, g, bp.color);
            body.localRotation = Ahead;
            g.Close(root);
            if (!passing)
            {
                const float y = K.Roof + 0.009f;
                Kit.Share(passing = new Kit().Arrow(new Vector3(0.1f, y, -1.06f), 0, 0.2f, Outlet.In).Arrow(new Vector3(0.1f, y, -0.68f), 0, 0.2f, Outlet.One).ToMesh("Setas", out passingMats));
            }
            Kit.Show("Setas", root.transform, passing, passingMats);
            return root;
        }
        static Mesh passing;
        static Material[] passingMats;

        /// <summary>O que não se mexe.</summary>
        public static GameObject Body(MachineBlueprint bp, Transform parent)
        {
            var root = new GameObject("Forno " + bp.name) { layer = parent.gameObject.layer };
            root.transform.SetParent(parent, false);
            if (bp.IsThrough) return Through(bp, root);
            var g = new Part.Group();
            Take("corpo", default, "Estrutura", "Quadro", "Guia do sopro", "Mostrador", "Tira 0", "Tira 8").Show(root.transform, g, bp.color);
            g.Close(root);
            if (!arrows)
            {
                const float y = T + 0.335f + Taller + 0.009f;
                Kit.Share(arrows = new Kit().Arrow(new Vector3(-0.68f, y, -0.18f), 0, 0.2f, Outlet.In).Arrow(new Vector3(-0.56f, y, 0.2f), 0, 0.2f, Outlet.One).ToMesh("Setas", out arrowMats));
            }
            Kit.Show("Setas", root.transform, arrows, arrowMats);
            return root;
        }
        static Mesh arrows;
        static Material[] arrowMats;

        // ---------- Moldes ----------

        /// <summary>As duas metades de um molde. Os fornos com o mesmo desenho partilham-nas, e apagam-se quando já ninguém as usa.</summary>
        sealed class Mould
        {
            static readonly Dictionary<string, Mould> all = new Dictionary<string, Mould>();
            static readonly List<Mould> idle = new List<Mould>();
            readonly string key;
            int users;
            public readonly MoldForm form;
            public readonly Part[] car = new Part[2], block = new Part[2], ring = new Part[2];
            public readonly int rings;
            /// <summary>Comprimento de cada anel do cilindro, e onde ele começa.</summary>
            public readonly float stage, from;

            public static string Key(ToolStep s) => s.Key();

            public static Mould Get(ToolStep s)
            {
                string k = Key(s);
                if (!all.TryGetValue(k, out var m)) all[k] = m = new Mould(k, s);
                idle.Remove(m);
                m.users++;
                return m;
            }

            public void Leave()
            {
                if (--users > 0) return;
                idle.Add(this);
                if (idle.Count <= 4) return;
                var old = idle[0];
                idle.RemoveAt(0);
                all.Remove(old.key);
                foreach (var p in old.car.Concat(old.block).Concat(old.ring)) p?.Free();
            }

            Mould(string k, ToolStep s)
            {
                Prepare();
                key = k;
                near.Set(s);
                Mold.Rough = true;
                try { far.Set(s); } finally { Mold.Rough = false; }
                form = near.Form;
                for (int i = 0; i < 2; i++)
                {
                    int n = i;
                    Part Of(string name) => Part.Once("Molde, " + name, near.Carrier(n).Find(name), far.Carrier(n).Find(name));
                    (car[i], block[i]) = (Of("Carro"), Of("Bloco"));
                    if (near.Carrier(i).Find("Anel")) ring[i] = Of("Anel");
                }
                (rings, stage, from) = near.Rings;
            }
        }

        /// <summary>Diz quando o forno desaparece, para largar o molde, e faz o molde novo quando se arrasta uma medida.</summary>
        sealed class Keeper : MonoBehaviour
        {
            public Oven oven;
            void Update() { if (oven.wanted && Time.unscaledTime - oven.since > 0.1f) oven.Refit(); }
            void OnDestroy() => oven.mould?.Leave();
        }

        // ---------- Um forno ----------

        readonly ToolStep step;
        readonly Transform root;
        readonly Transform dish, fork, blow, stem, nozzle, curtain, sides, buckets, column, stream, pool, poolBox;
        readonly Transform[] hooks = new Transform[2], screws = new Transform[4], rollers = new Transform[2];
        readonly GameObject[] numbers = new GameObject[2];
        // Só no forno de passar: a porta da frente, as abas de trás, os rolinhos da entrada e os algarismos do mostrador.
        readonly bool through;
        readonly Transform door;
        readonly Transform[] flaps = new Transform[2], rolls = new Transform[K.Rolls];
        readonly GameObject[] digits = new GameObject[3];
        float hatch, gate, rolled, shown;
        int stock;
        float left;
        readonly Renderer eye;
        readonly Renderer[] nets;
        readonly Light lamp;
        static Material glow;
        static Mesh streamMesh, poolMesh, boxMesh, mouthMesh;
        static readonly Mesh[] numberMesh = new Mesh[2];
        static MaterialPropertyBlock props;

        // O molde montado.
        Mould mould;
        string fitted;
        bool wanted;
        float since;
        GameObject halves;
        readonly Transform[] cars = new Transform[2], blocks = new Transform[2];
        readonly Transform[][] stages = new Transform[2][];
        readonly Hose[][] hoses = new Hose[2][];

        /// <summary>Instante do passo, quanto os braços já esticaram para a caixa que vem a entrar, e se está a trabalhar.</summary>
        float at = 1, reach, clock, lifting, scroll, tall, was;
        bool dirty = true, works;

        public Oven(ToolStep step, Transform parent)
        {
            this.step = step;
            through = step.through;
            Prepare();
            root = new GameObject("Forno a trabalhar").transform;
            root.SetParent(parent, false);
            root.gameObject.layer = parent.gameObject.layer;
            if (through) root.localRotation = Ahead;
            root.gameObject.AddComponent<Keeper>().oven = this;
            var g = new Part.Group();
            Transform Show(string n, Vector3 from, bool both, params string[] names)
            {
                var t = Take(n, from, names).Show(root, g, 0, both);
                t.localPosition = from;
                return t;
            }
            Transform Make(string n, Action<RealSaw.Link> make, Vector3 from = default, bool both = true, Transform on = null)
            {
                var t = Own(n, make).Show(on ? on : root, g, 0, both);
                t.localPosition = from;
                return t;
            }
            var net = through ? Make("rede", k => K.Net(k.On)) : Show("rede", default, true, "Rede");
            nets = net.GetComponentsInChildren<Renderer>().Where(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly).ToArray();
            eye = nets[0];
            if (through)
            {
                for (int i = 0; i < 2; i++) rollers[i] = Make("rolo", k => K.Roller(k.On), new Vector3((i * 2 - 1) * K.RollerX, K.RollerY, 0), false);
                for (int i = 0; i < K.Rolls; i++) rolls[i] = Make("rolinho", k => K.Roll(k.On), K.RollAt(i), false);
                for (int i = 0; i < 4; i++) screws[i] = Make("fuso", k => K.Screw(k.On), new Vector3(i < 2 ? K.Guide : -K.Guide, 0, i % 2 == 0 ? -K.Rail : K.Rail), false);
                for (int i = 0; i < 2; i++) { int s = i * 2 - 1; flaps[i] = Make("aba " + i, k => K.Flap(k.On, s), K.FlapAt(s)); }
                buckets = Make("baldes", k => { for (int i = 0; i < K.Buckets; i++) { var at = K.BucketAt(i, 0); K.Bucket((m, o, x, y, z) => k.On(m, o + at, x, y, z)); } }, default, false);
                column = Make("areia do mostrador", k => K.GaugeSand(k.On), K.SandAt, false);
                dish = Make("prato", k => K.Dish(k.On));
                door = Make("porta", k => { K.Door(k.On); K.DoorPane(k.On); });
                blow = Make("braço do sopro", k => K.Arm(k.On));
                stem = Make("haste", k => K.Stem(k.On), new Vector3(0, Blow - 0.018f, 0), false, blow);
                nozzle = Make("bocal", k => K.Nozzle(k.On), default, false, blow);
                for (int i = 0; i < digits.Length; i++) { int n = i; digits[i] = Make("algarismo " + i, k => K.Digit(k.On, n), K.DigitAt, false).gameObject; }
            }
            else
            {
            for (int i = 0; i < 2; i++) (rollers[i] = Show("rolo", new Vector3(0, T - 0.047f, -0.45f), false, "Rolo 0")).localPosition = new Vector3(0, T - 0.047f, (i * 2 - 1) * 0.45f);
            for (int i = 0; i < 4; i++) (screws[i] = Show("fuso", new Vector3(0.393f, 0, -0.465f), false, "Fuso 0")).localPosition = new Vector3(i < 2 ? 0.393f : -0.393f, 0, i % 2 == 0 ? -0.465f : 0.465f);
            buckets = Show("baldes", default, false, "Balde 0", "Balde 1", "Balde 2", "Balde 3", "Balde 4");
            column = Show("areia do mostrador", near.t.Find("Areia do mostrador").localPosition, false, "Areia do mostrador");
            dish = Show("prato", default, true, "Prato");
            fork = Show("garfo", default, true, "Garfo");
            for (int i = 0; i < 2; i++)
            {
                hooks[i] = Take("gancho", near.t.Find("Garfo/Gancho 0").localPosition, "Garfo/Gancho 0").Show(fork, g, 0, false);
                hooks[i].localPosition = near.t.Find("Garfo/Gancho " + i).localPosition;
            }
            blow = Show("braço do sopro", default, true, "Braço do sopro");
            stem = Take("haste", new Vector3(0, Blow - 0.018f, 0), "Braço do sopro/Haste").Show(blow, g, 0, false);
            stem.localPosition = new Vector3(0, Blow - 0.018f, 0);
            nozzle = Take("bocal", default, "Braço do sopro/Bocal").Show(blow, g, 0, false);
            curtain = Show("cortina", new Vector3(-0.53f, Hinge, 0), true, "Tira 2", "Tira 3", "Tira 4", "Tira 5", "Tira 6");
            sides = Show("cortina dos lados", new Vector3(-0.53f, Hinge, 0), true, "Tira 1", "Tira 7");
            }

            if (!glow) glow = RealControl.Glowing(new Color(5.2f, 1.75f, 0.28f), null);
            if (!streamMesh)
            {
                Mesh Own(string n, Mold m) { var x = m.Mesh(n); Kit.Share(x); return x; }
                streamMesh = Own("Vidro a cair", new Mold().Axes(default, X, Z, -Y).Turn(20, (0, 0.034f), (0.04f, 0.026f), (0.14f, 0.015f), (0.4f, 0.0095f), (0.8f, 0.0085f), (1, 0.012f), (1, 0)));
                poolMesh = Own("Vidro no molde", new Mold().Axes(default, X, Z, Y).Turn(32, (0, 1), (0.0001f, 0)));
                boxMesh = Own("Vidro no molde", new Mold().Axes(default, X, Z, Y).Plate(Mold.Rect(2, 2, 0), -0.001f, 0));
                mouthMesh = Own("Boca", new Mold().Axes(new Vector3(0, Tip - 0.001f, 0), X, Z, -Y).Turn(24, (0, 0.04f), (0.0005f, 0)).Axes(new Vector3(0.394f, near.Port, 0), Z, Y, X).Turn(32, (0, 0.046f), (0.0015f, 0.04f), (0.002f, 0)));
                for (int i = 0; i < 2; i++) { var m = new Mold(); near.Digit(m, 1, i); numberMesh[i] = Own("Algarismo", m); }
            }
            Transform Lit(Mesh m)
            {
                var go = Kit.Show(m.name, root, m, glow);
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return go.transform;
            }
            (stream, pool, poolBox) = (Lit(streamMesh), Lit(poolMesh), Lit(boxMesh));
            Lit(mouthMesh);
            for (int i = 0; i < 2 && !through; i++)
            {
                numbers[i] = Kit.Show("Algarismo", root, numberMesh[i], near.Digits[i == 0 ? 0 : 1]);
                var r = numbers[i].GetComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                g.Near(r);
            }
            lamp = new GameObject("Claridade").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            (lamp.type, lamp.range, lamp.color, lamp.shadows) = (LightType.Point, 1.5f, new Color(1, 0.48f, 0.16f), LightShadows.None);
            g.Close(root.gameObject);
            Fit();
            Apply();
        }

        /// <summary>Monta as metades com a forma do passo.</summary>
        void Fit()
        {
            wanted = false;
            fitted = Mould.Key(step);
            var old = mould;
            mould = Mould.Get(step);
            old?.Leave();
            if (halves) { halves.SetActive(false); Kit.DestroyTree(halves); }
            halves = new GameObject("Molde") { layer = root.gameObject.layer };
            halves.transform.SetParent(root, false);
            var g = new Part.Group();
            for (int i = 0; i < 2; i++)
            {
                cars[i] = new GameObject(i == 0 ? "Metade da entrada" : "Metade da saída") { layer = halves.layer }.transform;
                cars[i].SetParent(halves.transform, false);
                mould.car[i].Show(cars[i], g);
                blocks[i] = mould.block[i].Show(cars[i], g);
                stages[i] = new Transform[mould.ring[i] != null ? mould.rings : 0];
                for (int j = 0; j < stages[i].Length; j++)
                {
                    stages[i][j] = mould.ring[i].Show(cars[i], g, 0, false);
                    // Cada anel entra no anterior: são o mesmo, um pouco mais finos.
                    float thin = (0.047f - j * 0.0065f) / 0.047f;
                    stages[i][j].localScale = new Vector3(thin, thin, 1);
                }
                hoses[i] = new Hose[2];
                for (int j = 0; j < 2; j++)
                {
                    hoses[i][j] = new Hose("Mangueira", cars[i], Mats.Sample("RealHose"), 0.0085f, 1.1f, false);
                    g.Near(cars[i].GetChild(cars[i].childCount - 1).GetComponent<Renderer>());
                }
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.gameObject.layer;
            Apply();
            g.Close(halves);
        }

        void Refit() { Fit(); Apply(); }

        /// <summary>O desenho mudou na Oficina. Enquanto se arrasta uma medida, o molde só muda de vez em quando.</summary>
        public void Changed()
        {
            if (wanted || Mould.Key(step) == fitted) return;
            (wanted, since) = (true, Time.unscaledTime);
        }

        // ---------- Movimento ----------

        static float Ease(float a, float b, float u) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, u));
        /// <summary>Quando o molde começa a abrir, e quando começa e acaba de puxar a caixa.</summary>
        const float Opens = 0.71f, PullFrom = 0.04f, PullTo = 0.19f;

        static float Pull(float u) => Ease(PullFrom, PullTo, u);

        /// <summary>Quanto a peça já desceu do molde para o tapete, e onde está ao comprido do tapete.</summary>
        (float drop, float z) Piece(float u)
        {
            float v = Mathf.InverseLerp(Opens, 1, u);
            var f = mould.form;
            if (!f.turns) return (Ease(0.32f, 0.42f, v), 0);
            return (Ease(0.45f, 0.5f, v), v < 0.86f ? Mathf.Lerp(f.open * Ease(0, 0.14f, v), -f.open, Ease(0.4f, 0.54f, v)) : -f.open * (1 - Ease(0.86f, 1, v)));
        }

        /// <summary>Onde está o que vai na máquina: a caixa enquanto é puxada, e depois a peça, dentro do molde e pousada no tapete.</summary>
        public Vector3 Place(PartShape shape, float u, bool made)
        {
            float half = shape.size.y * 0.5f * S;
            if (through)
            {
                var (fall, side) = Piece(u);
                return new Vector3(-side, Mathf.Lerp(Floor, T, made ? fall : 0) + half, 0);
            }
            if (!made) return new Vector3(-Pulled * Pull(u), T + Raised * Ease(PullFrom, PullFrom + 0.015f, u) + half, 0);
            var (drop, z) = Piece(u);
            return new Vector3(0, Mathf.Lerp(Floor, T, drop) + half, z);
        }

        /// <param name="u">Instante do passo.</param>
        /// <param name="works">Falso se a peça passa sem ser trabalhada, ou se é só para se ver.</param>
        public void Pose(float u, bool works)
        {
            (at, this.works, dirty) = (works ? u : 1, works, true);
            if (!works) { reach = 0; Apply(); }
        }

        /// <summary>Forno de passar: a caixa despejou-se, e os baldes levam a areia para cima.</summary>
        public void Lift() => lifting = 7;

        /// <summary>Forno de passar: abertura das abas e da porta de 0 a 1, o que os rolinhos já andaram, as caixas de areia que lá estão e quanta areia sobra delas.</summary>
        public void Sync(float hatch, float gate, float rolled, int stock, float left)
        {
            dirty |= hatch != this.hatch || gate != this.gate || rolled != this.rolled || stock != this.stock || left != this.left || shown != left;
            (this.hatch, this.gate, this.rolled, this.stock, this.left) = (hatch, gate, rolled, stock, left);
        }

        /// <summary>A cada passo do relógio, esteja ou não a trabalhar.</summary>
        /// <param name="moved">Quanto o tapete andou.</param>
        /// <param name="comes">Quanto já entrou a caixa de areia, de 0 a 1.</param>
        /// <param name="wrong">Altura de uma peça que não é areia e que vai passar por baixo do molde.</param>
        public void Tick(float dt, float moved, float comes, float wrong)
        {
            float before = reach, high = tall;
            if (through) { shown = Mathf.MoveTowards(shown, left, dt * 0.9f); works &= at < 1; }
            else if (works && at < 1) { reach = 1; if (at > PullTo && at < 0.5f) lifting = 7; moved += Mathf.Abs(Piece(at).z - was); was = Piece(at).z; }
            else { (reach, was) = (comes, 0); works = false; }
            tall = Mathf.MoveTowards(tall, wrong > 0 ? wrong + 0.03f : 0, dt * 4);
            if (lifting > 0) { lifting -= dt; clock += dt; }
            scroll = Mathf.Repeat(scroll + moved / 2.083f * 2, 1);
            if (!eye.isVisible) { dirty |= before != reach || high != tall; if (lamp.enabled) lamp.enabled = false; return; }
            if (dirty || before != reach || high != tall) Apply();
            buckets.localPosition = Y * Mathf.Repeat(clock * 0.16f, 0.13f);
            glow.SetColor("_EmissionColor", new Color(5.2f, 1.75f, 0.28f) * (0.94f + 0.06f * Mathf.PerlinNoise(Time.time * 7, 0.3f)));
            if (moved == 0) return;
            props ??= new MaterialPropertyBlock();
            props.SetVector("_BaseMap_ST", new Vector4(near.NetScale.x, near.NetScale.y, 0, scroll));
            foreach (var r in nets) r.SetPropertyBlock(props);
            foreach (var r in rollers) r.localRotation *= through ? Quaternion.Euler(0, 0, -moved / K.RollerR * Mathf.Rad2Deg) : Quaternion.Euler(moved / 0.045f * Mathf.Rad2Deg, 0, 0);
        }

        /// <summary>Põe tudo no sítio deste instante. O que está longe não se mexe.</summary>
        void Apply()
        {
            dirty = false;
            var f = mould.form;
            float u = at, pull = works && u < 1 ? Pull(u) : 0, arms = works && u < 1 ? 1 - pull : Ease(0, 1, reach), v = Mathf.InverseLerp(Opens, 1, u);
            float hook = works ? Ease(0, PullFrom, u) - Ease(0.2f, 0.23f, u) : 0, plate = Ease(0.17f, 0.27f, u) - Ease(0.64f, Opens, u);
            float up = Mathf.Max(f.lift, tall);
            for (int i = 0; i < 2; i++)
            {
                float rise = 1 - Ease(0.18f, 0.27f, u), open = 1 - Ease(0.255f, 0.31f, u);
                if (u > Opens)
                {
                    if (!f.turns) (open, rise) = (Ease(0, 0.42f, v), Ease(0.42f, 1, v));
                    // Uma recua com a peça presa na outra, e sobe; a peça volta para esse lado, e sobe a outra.
                    else (open, rise) = (Ease(0, 0.14f, v), i == 0 ? Ease(0.14f, 0.38f, v) : Ease(0.56f, 0.86f, v));
                }
                (rise, open) = (rise * up, open * f.open);
                int s = i * 2 - 1;
                cars[i].localPosition = Y * rise;
                blocks[i].localPosition = Z * (s * open);
                float gap = mould.from - f.depth - 0.022f - open;
                for (int j = 0; j < stages[i].Length; j++) stages[i][j].localPosition = Z * (s * (mould.from - (gap - mould.stage) * j / Mathf.Max(1, stages[i].Length - 1f)));
                for (int j = 0; j < 2; j++)
                {
                    float z = f.depth * 0.5f + (j * 2 - 1) * 0.045f;
                    Vector3 a = new Vector3(-f.hx - 0.026f, Floor + f.top / 2, s * (z + open)), b = new Vector3(-0.475f, 1.36f - rise, s * (0.3f + j * 0.05f));
                    hoses[i][j].Set(a, a + new Vector3(-0.06f, -0.02f, 0), Vector3.Lerp(a, b, 0.5f) + new Vector3(-0.07f, -0.05f, 0), b + new Vector3(-0.02f, -0.12f, 0), b);
                }
                var turn = Quaternion.Euler(0, rise / 0.02f * 360, 0);
                screws[i].localRotation = screws[i + 2].localRotation = turn;
                if (!through) hooks[i].localRotation = Quaternion.Euler(-90 * s * (1 - hook), 0, 0);
            }
            dish.localPosition = X * (-(through ? K.DishBack : 0.88f) * (1 - plate));
            if (through)
            {
                door.localPosition = Y * (K.DoorUp * Mathf.SmoothStep(0, 1, gate));
                for (int i = 0; i < 2; i++) flaps[i].localRotation = K.FlapTurn(i * 2 - 1, Mathf.SmoothStep(0, 1, hatch));
                foreach (var r in rolls) r.localRotation = Quaternion.Euler(0, 0, -rolled / K.RollR * Mathf.Rad2Deg % 360);
            }
            else fork.localPosition = X * (-Pulled * (1 - arms));

            // O sopro só existe nas peças ocas.
            bool hollow = step.hollow && Processor.CanBeHollow(step);
            float air = hollow ? Ease(0.5f, 0.54f, u) - Ease(0.6f, 0.64f, u) : 0, down = hollow ? Ease(0.54f, 0.565f, u) - Ease(0.58f, 0.6f, u) : 0;
            blow.localPosition = X * (-0.42f * (1 - air));
            float drop = Mathf.Max(0.01f, Mathf.Lerp(0.05f, Blow - 0.018f - Floor - f.top - 0.03f, down));
            stem.localScale = new Vector3(1, drop, 1);
            nozzle.localPosition = new Vector3(0, Blow - 0.048f - drop, 0);

            if (!through)
            {
            // As tiras desviam-se da caixa, e as de lado também dos braços.
            float gone = pull * Pulled, lean = -82 * Mathf.Clamp01(Mathf.Min((gone - 0.2f) / 0.05f, (0.84f - gone) / 0.05f)), aside = -86 * Mathf.Clamp01((arms - 0.02f) / 0.06f);
            curtain.localRotation = Quaternion.Euler(0, 0, lean);
            sides.localRotation = Quaternion.Euler(0, 0, Mathf.Min(lean, aside));
            }

            float level = Mathf.InverseLerp(0.33f, 0.49f, u) * f.h, pour = Ease(0.31f, 0.33f, u) * (1 - Ease(0.485f, 0.5f, u)), surface = Floor + level;
            bool falls = works && pour > 0.01f, full = works && u > 0.33f && u < 0.5f;
            stream.gameObject.SetActive(falls);
            if (falls)
            {
                stream.localPosition = new Vector3(0, Tip, 0);
                stream.localScale = new Vector3(pour, Mathf.Max(0.01f, Tip - Mathf.Lerp(Tip, surface, Mathf.InverseLerp(0.31f, 0.33f, u))), pour);
            }
            pool.gameObject.SetActive(full && !f.box);
            poolBox.gameObject.SetActive(full && f.box);
            if (full)
            {
                float r = f.box ? 0 : f.Cavity(level) * 0.985f;
                var p = f.box ? poolBox : pool;
                p.localPosition = new Vector3(0, surface + 0.001f, 0);
                p.localScale = f.box ? new Vector3(f.bx, 1, f.bz) : new Vector3(r, 1, r);
            }
            // A areia de uma caixa dá para uma peça: sobe quando ela entra e desce enquanto o vidro cai.
            if (through)
            {
                column.localScale = new Vector3(1, Mathf.Clamp(shown / (digits.Length - 1), 0.02f, 1), 1);
                for (int i = 0; i < digits.Length; i++) digits[i].SetActive(i == Mathf.Min(stock, digits.Length - 1));
            }
            else
            {
            float sand = works ? Ease(PullTo, 0.31f, u) - Ease(0.33f, 0.49f, u) : 0;
            column.localScale = new Vector3(1, Mathf.Lerp(0.08f, 1, sand), 1);
            numbers[0].SetActive(sand < 0.5f);
            numbers[1].SetActive(sand >= 0.5f);
            }

            bool made = works && u >= 0.5f && u < 1;
            lamp.enabled = (falls || made) && eye.isVisible;
            lamp.intensity = falls ? 1.5f : 0.75f;
            lamp.transform.localPosition = new Vector3(0.17f, falls ? Mathf.Lerp(Tip, Floor + f.top, 0.4f) : Floor + f.h + 0.1f, 0);
        }

        // ---------- Para os ensaios ----------

        internal MoldForm Form => mould.form;
        internal Transform Car(int i) => cars[i];
        internal Transform Block(int i) => blocks[i];
        internal Transform Fork => fork;
        internal Transform Dish => dish;
        internal Transform Door => door;
        internal Transform Flap(int i) => flaps[i];
        internal string Fitted => fitted;
        internal static (int near, int far, int moulds) Weight()
        {
            int a = 0, b = 0;
            foreach (var p in Part.Made()) if (p.name.StartsWith("Forno, ")) { a += p.near; b += p.far; }
            return (a, b, near == null ? 0 : near.Triangles);
        }
    }
}
