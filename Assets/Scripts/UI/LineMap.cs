using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// O mapa de testes (Factory.exe -tapete-real, ou -mapa-luz), feito para afinar a luz: um pavilhão só com uma linha de montagem em ziguezague, que passa por
    /// todos os tipos de tapete e tem uma máquina de cada tipo, e o armazém com uma carga de cada matéria-prima. No ecrã
    /// fica só a caixa de configurar a luz. Nada trabalha: os tapetes andam e o resto está parado, para se ver a luz.
    /// O mapa de testes antigo (RealBeltBench) continua a existir: abre com -mapa-antigo, com as zonas e com os ensaios dele.
    /// </summary>
    public sealed class LineMap
    {
        public static readonly Vector3 Stage = RealBeltBench.Stage;
        /// <summary>Altura do teto, e folga entre o que lá está e as paredes.</summary>
        const float High = 6.6f, Margin = 3;
        /// <summary>Camada das paredes que tapavam a câmara quando ela está de fora.</summary>
        const int Unseen = 29;

        readonly Game game;
        Transform stage, props, near;
        MeshRenderer[] nearParts;
        bool nearSeen = true;
        GameObject ground;
        FloorMirror mirror;
        ReflectionProbe probe;
        HallOutside outside;
        VisualElement root;
        int shot = -1;

        public LineShow Show { get; private set; }
        public LightBench Light { get; private set; }
        /// <summary>O chão do pavilhão, com o canto em Stage.</summary>
        public Rect Room { get; private set; }
        public bool Reflected { get; private set; }
        public Transform Root => stage;

        /// <summary>Nos ensaios o rato e o teclado de quem está ao computador não contam, e a luz não fica em disco.</summary>
        static readonly bool Deaf = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.StartsWith("-ensaio"));

        /// <summary>Opções que abrem logo uma zona do mapa antigo. Uma zona nova lá tem de entrar aqui também.</summary>
        static readonly string[] OldZones = { "-manutencao", "-brocas", "-alcance", "-cruzar", "-garagem", "-preprocessamento", "-inspecao-nova", "-vidro", "-rodar" };

        /// <summary>
        /// Se é o mapa antigo que se quer: pedido pelo nome, ou -tapete-real com uma zona dele ou com um ensaio dele.
        /// Sem mais nada, -tapete-real abre o mapa novo.
        /// </summary>
        public static bool Old(string[] args, bool test)
        {
            if (System.Array.IndexOf(args, "-mapa-antigo") >= 0) return true;
            if (!test || System.Array.IndexOf(args, "-mapa-luz") >= 0) return false;
            return System.Array.Exists(args, a => System.Array.IndexOf(OldZones, a) >= 0 || (a.StartsWith("-ensaio") && a != "-ensaio-linha"));
        }

        LineMap(Game game) { this.game = game; }

        /// <summary>Monta o mapa em vez da fábrica.</summary>
        public static LineMap Start(Game game)
        {
            FactoryGrid.SetSize(FactoryGrid.MinWidth, FactoryGrid.MinHeight);
            game.rig = new CameraRig(Camera.main, Vector3.zero);
            game.rig.cam.cullingMask &= ~(1 << Unseen);
            var panel = game.GetComponent<UIDocument>().rootVisualElement;
            panel.pickingMode = PickingMode.Ignore;
            panel.AddToClassList("root");
            var m = new LineMap(game);
            m.Build();
            m.BuildUi(panel);
            game.rig.EnterShowroom(Stage + new Vector3(m.Room.center.x, 0, m.Room.center.y), new Vector3(m.Room.width / 2, 0, m.Room.height / 2));
            m.Look();
            return m;
        }

        void Build()
        {
            // Antes de se fazer seja o que for: os tapetes copiam o material ao nascer.
            PhotoSkins.Use(true);
            stage = new GameObject("Mapa da linha").transform;
            stage.position = Stage;
            Show = new LineShow(stage);

            // O pavilhão faz-se à medida do que lá está.
            var area = Show.Area;
            Room = Rect.MinMaxRect(Mathf.Floor(area.xMin - Margin), Mathf.Floor(area.yMin - Margin), Mathf.Ceil(area.xMax + Margin), Mathf.Ceil(area.yMax + Margin));
            float W = Room.width, D = Room.height;
            var mid = new Vector3(Room.center.x, 0, Room.center.y);

            props = new GameObject("Pavilhão").transform;
            props.SetParent(stage, false);
            // As paredes ficam ao fundo e à direita, que é para onde se olha.
            var hall = new GameObject("Paredes").transform;
            hall.SetParent(props, false);
            hall.localRotation = Quaternion.Euler(0, 90, 0);
            hall.localPosition = mid;
            var wall = RealWall.Make(hall, 0, D, W).gameObject;
            // As outras duas só se mostram com a câmara cá dentro, para não a taparem.
            near = new GameObject("Paredes da frente").transform;
            near.SetParent(props, false);
            near.localRotation = Quaternion.Euler(0, 270, 0);
            near.localPosition = mid;
            Object.Instantiate(wall, near, false);
            nearParts = near.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in nearParts) r.shadowCastingMode = ShadowCastingMode.Off;
            FloorMirror.Roof(props, Room, High);
            outside = new HallOutside(stage, Room);
            ground = System.Array.Find(FloorFinish.All, f => f.name == "Betão polido").Lay(Room, props);
            // A conta certa do reflexo do chão, que no jogo ainda não está: sem ela o chão fica preto por baixo dos tapetes.
            Shader.SetGlobalFloat("_FloorFair", 1);
            mirror = new FloorMirror(game.rig.cam, Stage.y);
            mirror.Set(true);

            // Fotografia do pavilhão, para o metal o refletir. Desligado na qualidade do jogo; aqui é só de vez em quando.
            QualitySettings.realtimeReflectionProbes = true;
            probe = new GameObject("Reflexos").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(stage, false);
            probe.transform.localPosition = mid + Vector3.up * 1.7f;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.cullingMask = ~0;
            probe.resolution = 512;
            probe.hdr = true;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.5f, 0.53f, 0.56f);
            probe.nearClipPlane = 0.05f;
            probe.farClipPlane = 80;
            probe.size = Vector3.one * 0.01f;
            probe.importance = 0;
            Picture();

            // A mesma luz, e as mesmas afinações guardadas, do mapa de testes.
            Light = new LightBench(props, Room, ground, Deaf ? null : System.IO.Path.Combine(Application.persistentDataPath, "luz-teste.json"), Picture, () => Light.Visible(true));
            Light.Overhead();
            LightBench.Casters(stage, 1);
            Lamps();
        }

        /// <summary>Altura das lâmpadas do teto. Com a câmara abaixo delas vê-se o teto; de cima não, para não tapar a fábrica.</summary>
        const float LampHigh = 5.5f;
        bool roofSeen;

        /// <summary>Filas de lâmpadas compridas, penduradas do teto e acesas. São elas que se veem espelhadas no chão.</summary>
        void Lamps()
        {
            const float length = 2.4f;
            Kit body = new Kit(), glow = new Kit();
            int nx = Mathf.FloorToInt(Room.width / 4), nz = Mathf.FloorToInt(Room.height / 3.6f);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var c = new Vector3(Room.xMin + Room.width * (i + 0.5f) / nx, LampHigh, Room.yMin + Room.height * (j + 0.5f) / nz);
                    body.Box(c + Vector3.up * 0.04f, new Vector3(0.3f, 0.07f, length), Pal.SteelLight);
                    glow.Box(c - Vector3.up * 0.002f, new Vector3(0.24f, 0.014f, length - 0.08f), Pal.GlowWarm);
                    foreach (int s in new[] { -1, 1 }) body.Box(c + new Vector3(0, (High - LampHigh) / 2 + 0.07f, s * length * 0.35f), new Vector3(0.008f, High - LampHigh, 0.008f), Pal.Steel);
                }
            var lit = Mats.Copy("Glow");
            lit.SetTexture("_BaseMap", null);
            lit.SetTexture("_EmissionMap", null);
            lit.SetColor("_BaseColor", Color.black);
            lit.SetColor("_EmissionColor", new Color(0.95f, 0.98f, 1) * 3);
            foreach (var g in new[] { Kit.Show("Lâmpadas", props, glow.ToMesh("Lâmpadas", out _), lit), body.Build("Armaduras das lâmpadas", props) })
            {
                g.layer = FloorMirror.Ceiling;
                g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Volta a fotografar a sala, para os metais refletirem o que lá está agora.</summary>
        void Picture()
        {
            shot = probe.RenderProbe();
            Reflected = false;
        }

        /// <summary>A vista do princípio: a linha toda, vista do canto da frente.</summary>
        public void Look() => game.rig.ShowFrom(Stage + Show.Eye.pivot, Show.Eye.dist, Show.Eye.yaw, Show.Eye.pitch);

        /// <summary>Olha para um sítio do mapa.</summary>
        public void Look(Vector3 pivot, float dist, float yaw, float pitch) => game.rig.ShowFrom(Stage + pivot, dist, yaw, pitch);

        public void Tick(float dt)
        {
            if (shot >= 0 && !Reflected && probe.IsFinishedRendering(shot) && probe.realtimeTexture)
            {
                RenderSettings.customReflectionTexture = probe.realtimeTexture;
                RenderSettings.reflectionIntensity = 1;
                Shader.SetGlobalVector("_RoomMin", Stage + new Vector3(Room.xMin, 0, Room.yMin));
                Shader.SetGlobalVector("_RoomMax", Stage + new Vector3(Room.xMax, High, Room.yMax));
                Vector4 from = probe.transform.position;
                from.w = 1;
                Shader.SetGlobalVector("_RoomProbe", from);
                Reflected = true;
            }
            Show.Tick(dt, game.rig.cam);
            Light.Tick(Time.unscaledDeltaTime);

            bool over = Deaf || PointerOverUi();
            outside.Before(game.rig);
            game.rig.Roam(!over, !Deaf, Stage.y + BeltPath.Top);
            outside.After(game.rig, true, !over && !Deaf);
            Vector3 eye = game.rig.cam.transform.position - Stage;
            // De fora não se desenham, mas continuam lá para a fotografia dos reflexos.
            bool inside = eye.x > 0.4f + Room.xMin && eye.z > 0.4f + Room.yMin;
            bool under = eye.y < LampHigh - 0.3f;
            if (under != roofSeen)
            {
                roofSeen = under;
                if (under) game.rig.cam.cullingMask |= 1 << FloorMirror.Ceiling;
                else game.rig.cam.cullingMask &= ~(1 << FloorMirror.Ceiling);
            }
            if (inside != nearSeen)
            {
                nearSeen = inside;
                foreach (var r in nearParts) r.gameObject.layer = inside ? 0 : Unseen;
            }
            mirror.Follow();
        }

        bool PointerOverUi()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (root.panel == null || mouse == null) return false;
            Vector2 m = mouse.position.ReadValue();
            var hit = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(m.x, Screen.height - m.y)));
            return hit != null && hit != root && hit != root.panel.visualTree;
        }

        /// <summary>Uma caixa só: a de configurar a luz, sempre aberta.</summary>
        void BuildUi(VisualElement root)
        {
            this.root = root;
            var ui = Ui.Box("showroom");
            root.Insert(0, ui);
            // Os botões de trocar de luz fazem-se, porque a caixa conta com eles, mas não se mostram.
            Light.Switch();
            Light.BuildUi(ui);
            // Sem mais nada no ecrã, fechar a caixa deixava o mapa sem ela.
            var shut = new List<Button>();
            ui.Query<Button>().ForEach(b => { if (b.text == "Fechar") shut.Add(b); });
            foreach (var b in shut) b.style.display = DisplayStyle.None;
            // No lugar dele, ligar e desligar as fotografias dos materiais, para comparar.
            if (shut.Count > 0 && PhotoSkins.Count > 0)
            {
                Button skins = null;
                skins = Ui.Button("Fotografias: sim", () =>
                {
                    PhotoSkins.Use(!PhotoSkins.On, stage);
                    skins.text = PhotoSkins.On ? "Fotografias: sim" : "Fotografias: não";
                }, "small");
                shut[0].parent.Add(skins);
            }
            Light.Show(true);
        }

        /// <summary>As caixas que estão no ecrã.</summary>
        public List<VisualElement> Boxes()
        {
            var all = new List<VisualElement>();
            root.Query<VisualElement>(className: "panel").ForEach(p => { if (p.resolvedStyle.display != DisplayStyle.None) all.Add(p); });
            return all;
        }
    }
}
