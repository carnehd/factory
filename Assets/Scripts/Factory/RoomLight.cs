using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Factory
{
    /// <summary>
    /// Luz da fábrica e os reflexos dos metais. A luz é a do mapa de testes (LineMap), com os números que lá ficaram escolhidos:
    /// lâmpadas compridas no teto, sombras a pique e cantos escuros. A Oficina, o mostruário e as imagens dos menus ficam com a luz
    /// de antes, porque lá não há teto nem lâmpadas. Os reflexos: fotografa a própria fábrica, uma vez só, e os metais refletem
    /// essa fotografia. Tira-se outra quando a fábrica cresce ou as paredes mudam.
    /// </summary>
    public sealed class RoomLight
    {
        static readonly int Probe = Shader.PropertyToID("_RoomProbe"), Min = Shader.PropertyToID("_RoomMin"), Max = Shader.PropertyToID("_RoomMax");

        /// <summary>A mesma fotografia, para as máquinas desenhadas de uma vez (Crowd): o Unity não lha dá.</summary>
        static readonly int Cube = Shader.PropertyToID("_RoomCube");

        readonly ReflectionProbe probe;
        int shot = -1, wait;
        /// <summary>Os metais já refletem a fábrica como ela está.</summary>
        public bool Ready { get; private set; }

        /// <summary>As duas afinações do mapa de testes, com os números que tinham em 2026-12-29: a de "Repor" e a de "Como a fotografia".</summary>
        static readonly LightBench.Look Plain = new LightBench.Look { ambient = 42, sun = 95, lamps = 55, shadow = 95, corner = 130, reach = 70, floor = 22, exposure = 64, contrast = 16, colour = 111, warm = 2 },
            Photo = new LightBench.Look { ambient = 65, sun = 45, lamps = 75, shadow = 80, corner = 125, reach = 45, floor = 60, exposure = 55, contrast = 8, colour = 105, warm = -5, pale = 70 };
        static readonly LightBench.Look Hall = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-luz-repor") >= 0 ? Plain : Photo;

        /// <summary>
        /// A força e o tamanho do escuro dos cantos na fábrica. Os do mapa de testes, 1,25 e 0,45, cortavam as peças com uma faixa preta em baixo
        /// e faziam manchas no tapete, diferentes de cada ângulo. A sombra à volta das peças é a de PieceShade.
        /// </summary>
        internal static float Dark = 0.4f, Wide = 0.25f;
        internal void Again() => hall = null;

        /// <summary>
        /// Quanto se tira ao brilho dos metais e das tintas dentro da fábrica. É pouco: com menos brilho os metais pareciam plástico, e o que
        /// neles estava a mais era o clarão dos focos.
        /// </summary>
        internal static float Metal = -0.03f, Paint = -0.08f;
        /// <summary>O clarão dos focos do teto nos metais (x) e quanto se espalha o brilho das coisas pequenas vistas de longe (y e z). Ver _MetalLook.</summary>
        internal static Vector4 Metals = new Vector4(0.25f, 0.02f, 0.1f);
        /// <summary>
        /// O reflexo do chão: o mínimo que se desfoca o da sala, a abertura do cone, a força do que está perto e a pressa com que se desfaz com
        /// a altura. Ver _FloorLook.
        /// </summary>
        internal static Vector4 Ground = new Vector4(0.34f, 1.3f, 1.5f, 4);
        /// <summary>O brilho de cada chão, quanto se vê nele o que lhe está perto e quanto ficam as nódoas: betão afagado, resina acetinada, chapa gasta.</summary>
        internal static readonly Dictionary<string, (float gloss, float mirror, float stains)> Grounds = new Dictionary<string, (float, float, float)>
        {
            ["FloorWorn"] = (0.42f, 0, 1), ["FloorPolished"] = (0.72f, 1, 1), ["FloorResin"] = (0.84f, 1, 1), ["FloorWood"] = (0.45f, 0.6f, 1), ["FloorSteel"] = (0.55f, 0.7f, 0.55f)
        };

        /// <summary>Altura dos focos a contar do chão que se vê, e a área que cada um ilumina no mapa de testes.</summary>
        const float High = 6.3f, Each = 20 * 16;
        readonly Transform fixtures;
        readonly List<Light> spots = new List<Light>();
        readonly ColorAdjustments tone;
        static RoomLight now;
        static bool listening;
        static Quaternion slant;
        bool? hall;
        float lampHigh, power, hung;
        Rect inside;

        /// <summary>Quem vê a fábrica: a câmara do jogo fora da Oficina, o espelho do chão e a fotografia dos reflexos.</summary>
        static bool Sees(Camera c)
        {
            var g = Game.I;
            if (!g) return false;
            if (c.cameraType == CameraType.Reflection || c.name == FloorMirror.Name) return true;
            return g.rig != null && c == g.rig.cam && !(g.workshop != null && g.workshop.IsOpen) && !(g.showroom != null && g.showroom.IsOpen);
        }

        /// <summary>A luz da fábrica, ou a de antes.</summary>
        void Use(bool on)
        {
            if (hall == on) return;
            hall = on;
            var l = on ? Hall : LightBench.Now;
            float a = l.ambient / 100, w = l.warm / 100;
            var tint = new Color(1 + w * 0.3f, 1, 1 - w * 0.6f);
            RenderSettings.ambientSkyColor = new Color(1, 1.02f, 1.05f) * a;
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.59f, 0.6f) * a;
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.25f, 0.24f) * a;
            var sun = RenderSettings.sun;
            if (sun)
            {
                (sun.color, sun.intensity, sun.shadowStrength) = (new Color(1, 0.975f, 0.94f) * tint, 1.3f * l.sun / 100, l.shadow / 100);
                // Quase a pique, como a luz de um teto cheio de lâmpadas.
                sun.transform.rotation = on ? Quaternion.Euler(86, 20, 0) : slant;
                sun.GetUniversalAdditionalLightData().softShadowQuality = on ? SoftShadowQuality.High : SoftShadowQuality.UsePipelineSettings;
            }
            // Uma luz a pique branqueava cada face de cima a quem olha de cima. O reflexo das lâmpadas continua, que vem da fotografia da sala.
            Shader.SetGlobalFloat("_SunMatte", on ? LightBench.Matte : 0);
            Shader.SetGlobalFloat("_GlossMetal", on ? Metal : 0);
            Shader.SetGlobalFloat("_GlossPaint", on ? Paint : 0);
            Shader.SetGlobalVector("_MetalLook", on ? Metals : Vector4.zero);
            Shader.SetGlobalVector("_FloorLook", Ground);
            // Sempre com o ruído parado, também na luz de antes: a imagem do pedido é desenhada a toda a hora com ela, e o ruído
            // que muda a cada imagem passava para a fábrica. As sombras dos cantos piscavam.
            LightBench.Corners(on ? Dark : l.corner / 100, on ? Wide : l.reach / 100, true);
            tone.postExposure.value = (l.exposure - 50) / 50 + 0.05f;
            tone.contrast.value = l.contrast;
            tone.saturation.value = l.colour - 100;
        }

        /// <summary>Põe os focos e as lâmpadas à medida da fábrica. Os focos não fazem sombra: só dão luz à volta.</summary>
        void Fit()
        {
            var b = FactoryGrid.IndoorBounds;
            inside = new Rect(b.x - 0.5f, b.y - 0.5f, b.width, b.height);
            int nx = Mathf.Max(1, Mathf.RoundToInt(inside.width / 18)), nz = Mathf.Max(1, Mathf.RoundToInt(inside.height / 15));
            var tint = new Color(1 + Hall.warm * 0.003f, 1, 1 - Hall.warm * 0.006f);
            while (spots.Count < nx * nz)
            {
                var l = new GameObject("Foco do teto").AddComponent<Light>();
                l.transform.SetParent(fixtures, false);
                l.transform.localRotation = Quaternion.Euler(90, 0, 0);
                (l.type, l.range, l.spotAngle, l.innerSpotAngle, l.shadows) = (LightType.Spot, 12, 116, 58, LightShadows.None);
                l.color = new Color(1, 0.96f, 0.9f) * tint;
                spots.Add(l);
            }
            for (int i = 0; i < spots.Count; i++)
            {
                spots[i].enabled = i < nx * nz;
                if (i >= nx * nz) continue;
                spots[i].transform.localPosition = new Vector3(inside.xMin + inside.width * (i % nx + 0.5f) / nx, High, inside.yMin + inside.height * (i / nx + 0.5f) / nz);
                spots[i].intensity = power = 60 * Hall.lamps / 100 * Mathf.Min(1, inside.width / nx * inside.height / nz / Each);
            }

            // As armaduras: veem-se no espelho do chão e por quem estiver debaixo delas.
            for (int i = fixtures.childCount - 1; i >= 0; i--) if (!fixtures.GetChild(i).GetComponent<Light>()) Kit.DestroyTree(fixtures.GetChild(i).gameObject);
            const float length = 2.4f, drop = 1.1f;
            lampHigh = Hangar.Roof - drop;
            Kit body = new Kit(), glow = new Kit();
            int mx = Mathf.Max(1, Mathf.FloorToInt(inside.width / 4)), mz = Mathf.Max(1, Mathf.FloorToInt(inside.height / 3.6f));
            for (int i = 0; i < mx; i++)
                for (int j = 0; j < mz; j++)
                {
                    var c = new Vector3(inside.xMin + inside.width * (i + 0.5f) / mx, lampHigh, inside.yMin + inside.height * (j + 0.5f) / mz);
                    if (!FactoryGrid.Indoor(new Vector2Int(Mathf.RoundToInt(c.x), Mathf.RoundToInt(c.z)))) continue;
                    body.Box(c + Vector3.up * 0.04f, new Vector3(0.3f, 0.07f, length), Pal.SteelLight);
                    glow.Box(c - Vector3.up * 0.002f, new Vector3(0.24f, 0.014f, length - 0.08f), Pal.GlowWarm);
                    foreach (int s in new[] { -1, 1 }) body.Box(c + new Vector3(0, drop / 2 + 0.07f, s * length * 0.35f), new Vector3(0.008f, drop, 0.008f), Pal.Steel);
                }
            if (!lit)
            {
                lit = Mats.Copy("Glow");
                lit.SetTexture("_BaseMap", null);
                lit.SetTexture("_EmissionMap", null);
                lit.SetColor("_BaseColor", Color.black);
                lit.SetColor("_EmissionColor", new Color(0.95f, 0.98f, 1) * 3);
            }
            foreach (var g in new[] { Kit.Show("Lâmpadas", fixtures, glow.ToMesh("Lâmpadas", out _), lit), body.Build("Armaduras das lâmpadas", fixtures) })
            {
                g.layer = FloorMirror.Ceiling;
                g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        static Material lit;

        /// <summary>Segue o nível que se vê, e mostra o teto a quem tem a câmara cá dentro, abaixo das condutas.</summary>
        void Follow()
        {
            var g = Game.I;
            Use(Sees(g.rig.cam));
            fixtures.localPosition = Vector3.zero;
            overhead ??= new Overhead(fixtures.parent);
            overhead.Tick();
            // A pé, quem manda no que se vê é o passeio.
            var p = g.rig.cam.transform.position;
            if (g.Walking) overhead.Show(true);
            // A olhar de cima para um andar com outro por cima, o teto desse andar tapava-o.
            else if (hall == true) overhead.Show(p.y < (g.ViewLevel < FactoryGrid.Levels - 1 ? (g.ViewLevel + 1) * Lift.LevelHeight - 0.3f : Hangar.Roof + RealRoof.DuctLow - 0.15f) && inside.Contains(new Vector2(p.x, p.z)));
            Hang(g.ViewLevel * Lift.LevelHeight);
        }

        /// <summary>
        /// Os focos ficavam no meio das condutas, e deixavam nelas manchas brancas. Para quem anda a pé descem para baixo delas, com menos força e
        /// mais abertos: no chão a luz é a mesma.
        /// </summary>
        void Hang(float floor)
        {
            float h = Game.I.Walking ? Mathf.Clamp(Hangar.Roof - 3 - floor, 2, High) : High, y = floor + h;
            if (hung == h && spots.Count > 0 && spots[0].transform.localPosition.y == y) return;
            hung = h;
            // O clarão dos focos não se vê: o que brilha no chão e nos metais é o reflexo das lâmpadas.
            Shader.SetGlobalFloat("_LampsFrom", y - 0.1f);
            foreach (var l in spots)
            {
                l.transform.localPosition = new Vector3(l.transform.localPosition.x, y, l.transform.localPosition.z);
                l.intensity = power * (h / High) * (h / High);
                (l.spotAngle, l.innerSpotAngle) = (Wider(116), Wider(58));
            }
            float Wider(float a) => h == High ? a : 2 * Mathf.Atan(Mathf.Tan(a / 2 * Mathf.Deg2Rad) * High / h) * Mathf.Rad2Deg;
        }

        /// <summary>O teto a sério, para quem está cá dentro. Os reflexos dos metais continuam a ver o das claraboias.</summary>
        Overhead overhead;
        internal Overhead Above => overhead;

        static bool dimmed;
        /// <summary>O brilho do chão, uma vez só: os materiais são os mesmos em todos os jogos abertos.</summary>
        static void Dim()
        {
            if (dimmed || Application.isEditor) return;
            dimmed = true;
            foreach (var m in new HashSet<Material>(System.Array.ConvertAll(FloorFinish.All, f => f.Material)))
            {
                if (Grounds.TryGetValue(m.name, out var ground))
                {
                    m.SetFloat("_Smoothness", ground.gloss);
                    m.SetFloat("_Mirror", ground.mirror);
                    foreach (string n in new[] { "_Tyres", "_Stains", "_Vary" }) m.SetFloat(n, m.GetFloat(n) * ground.stains);
                }
                // A madeira e as chapas têm a cor delas. O betão e a resina ficam mais claros e mais limpos, e a resina guarda a tinta.
                if (Hall.pale <= 0 || m.name is "FloorWood" or "FloorSteel" || !m.HasProperty("_Plain")) continue;
                float p = Hall.pale / 100, keep = 1 - 0.7f * p;
                var plain = m.GetColor("_Plain");
                plain.a = 0.85f * p;
                m.SetColor("_Plain", plain);
                foreach (string n in new[] { "_Relief", "_Tyres", "_Stains", "_Vary" }) m.SetFloat(n, m.GetFloat(n) * keep);
            }
        }

        public RoomLight(Transform world)
        {
            now = this;
            Dim();
            fixtures = new GameObject("Luzes do teto").transform;
            fixtures.SetParent(world, false);
            Shader.SetGlobalTexture(Cube, ReflectionProbe.defaultTexture);
            // Uma fábrica aberta antes pode ter deixado estes valores.
            Shader.SetGlobalVector(Probe, Vector4.zero);
            var v = new GameObject("Cor da imagem").AddComponent<Volume>();
            v.transform.SetParent(world, false);
            v.isGlobal = true;
            v.priority = 10;
            tone = v.profile.Add<ColorAdjustments>(true);
            if (!listening)
            {
                listening = true;
                if (RenderSettings.sun) slant = RenderSettings.sun.transform.rotation;
                RenderPipelineManager.beginCameraRendering += (_, c) => { if (Game.I && Game.I.room == now) now?.Use(Sees(c)); };
            }
            Use(true);

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            // Desligado na qualidade do jogo, porque refaz os reflexos a toda a hora; aqui é só quando se pede.
            QualitySettings.realtimeReflectionProbes = true;
            probe = new GameObject("Reflexos").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(world, false);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.cullingMask = ~(1 << Overhead.Layer);
            probe.resolution = 512;
            probe.hdr = true;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.5f, 0.53f, 0.56f);
            probe.nearClipPlane = 0.05f;
            probe.farClipPlane = 120;
            probe.size = Vector3.one * 0.01f;
            probe.importance = 0;
            Retake();
        }

        /// <summary>As paredes velhas só desaparecem no fim desta imagem, por isso a fotografia espera um bocado.</summary>
        public void Retake() => wait = 3;

        public void Tick()
        {
            Follow();
            if (!probe) return;
            if (wait > 0 && --wait == 0)
            {
                Fit();
                var b = FactoryGrid.IndoorBounds;
                // Dentro do armazém fechado só se via o escuro.
                if (!Game.I.storeRoom.Open && StoreRoom.Covers(new Vector2Int(Mathf.FloorToInt(b.center.x), Mathf.FloorToInt(b.center.y)))) b = FactoryGrid.Bounds(0);
                // A dois metros e meio, por cima das máquinas, para nenhuma tapar a sala.
                probe.transform.localPosition = new Vector3(b.center.x - 0.5f, 2.6f, b.center.y - 0.5f);
                shot = probe.RenderProbe();
                Ready = false;
            }
            if (Ready || shot < 0 || !probe.IsFinishedRendering(shot) || !probe.realtimeTexture) return;
            var r = FactoryGrid.IndoorBounds;
            RenderSettings.customReflectionTexture = probe.realtimeTexture;
            RenderSettings.reflectionIntensity = 1;
            Shader.SetGlobalTexture(Cube, probe.realtimeTexture);
            Shader.SetGlobalVector(Min, new Vector3(r.xMin - 0.5f, 0, r.yMin - 0.5f));
            Shader.SetGlobalVector(Max, new Vector3(r.xMax - 0.5f, Hangar.Roof, r.yMax - 0.5f));
            Vector4 from = probe.transform.position;
            from.w = 1;
            Shader.SetGlobalVector(Probe, from);
            Ready = true;
        }
    }
}
