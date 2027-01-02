using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Factory
{
    /// <summary>Um tipo de chão: o material, o tamanho da textura e as zonas pintadas.</summary>
    public sealed class FloorFinish
    {
        public readonly string name, text, use;
        readonly string mat;
        /// <summary>Células que a textura cobre. Se turns, cada bloco leva-a virada de outra maneira.</summary>
        readonly int block;
        readonly bool turns;
        /// <summary>0 = sem pintura, 1 = faixas amarelas, 2 = zonas verdes e corredor cinza.</summary>
        readonly int painted;

        FloorFinish(string name, string mat, int block, bool turns, int painted, string text, string use)
        {
            (this.name, this.mat, this.block, this.turns, this.painted, this.text, this.use) = (name, mat, block, turns, painted, text, use);
        }

        public static readonly FloorFinish[] All =
        {
            new FloorFinish("Betão gasto", "FloorWorn", 8, true, 0, "Juntas cortadas e esbeiçadas, fissuras, óleo e marcas de pneus. Quase não brilha.", "O chão com que a fábrica começa."),
            new FloorFinish("Betão polido", "FloorPolished", 8, true, 0, "Liso, com a pedra do betão à vista e um brilho suave.", "Primeira melhoria: claro e limpo."),
            new FloorFinish("Resina cinza", "FloorResin", 4, true, 1, "Sem juntas e acetinada, com faixas amarelas a marcar o corredor e as máquinas.", "Montagem e trabalho de precisão."),
            new FloorFinish("Resina verde", "FloorResin", 4, true, 2, "Verde nas zonas de trabalho e cinza no corredor, com faixas brancas e amarelas.", "Separa pela cor as zonas da fábrica."),
            new FloorFinish("Blocos de madeira", "FloorWood", 4, false, 0, "Blocos ao alto, oleados, com os anéis da madeira à vista. As peças que caem não se estragam.", "Zona de madeira ou de peças pesadas."),
            new FloorFinish("Chão reforçado", "FloorSteel", 4, false, 0, "Chapas aparafusadas com relevo antiderrapante, gastas no topo.", "Níveis de cima, rampas e cais.")
        };

        static readonly Color Grey = new Color(0.60f, 0.62f, 0.635f), Green = new Color(0.36f, 0.49f, 0.39f), Yellow = new Color(0.95f, 0.71f, 0.10f), White = new Color(0.93f, 0.93f, 0.90f);

        public Material Material => Resources.Load<Material>("Mats/" + mat);
        public bool Mirrors => Material.GetFloat("_Mirror") > 0;

        static readonly Dictionary<string, Material> paints = new Dictionary<string, Material>();

        /// <summary>O mesmo material para as faixas. Não entra nas passagens de profundidade, porque tem falhas.</summary>
        Material Paint
        {
            get
            {
                if (paints.TryGetValue(mat, out var p) && p) return p;
                p = new Material(Material);
                p.SetShaderPassEnabled("DepthOnly", false);
                p.SetShaderPassEnabled("DepthNormals", false);
                return paints[mat] = p;
            }
        }

        /// <summary>O corredor fica a meio e atravessa a área toda.</summary>
        public static (float south, float north) Aisle(Rect area)
        {
            float half = Mathf.Min(1.5f, area.height * 0.2f);
            return (area.center.y - half - area.height * 0.06f, area.center.y + half - area.height * 0.06f);
        }

        /// <summary>Faz este chão numa área, com a face de cima em y = 0.</summary>
        public GameObject Lay(Rect area, Transform parent)
        {
            var go = new GameObject("Chão: " + name);
            go.transform.SetParent(parent, false);
            var m = new Builder(block, turns);
            var (s, n) = Aisle(area);
            if (painted == 2)
            {
                m.Fill(Rect.MinMaxRect(area.xMin, area.yMin, area.xMax, s), Green);
                m.Fill(Rect.MinMaxRect(area.xMin, s, area.xMax, n), Grey);
                m.Fill(Rect.MinMaxRect(area.xMin, n, area.xMax, area.yMax), Green);
            }
            else m.Fill(area, painted == 1 ? Grey : Color.white);
            m.Show("Base", go.transform, Material);
            if (painted == 0) return go;

            var l = new Builder(block, turns) { paint = true, y = 0.006f };
            const float w = 0.1f;
            foreach (var (z, up) in new[] { (s, -1f), (n, 1f) })
            {
                l.Fill(Band(area.xMin, area.xMax, z, w), Yellow);
                if (painted == 2) l.Fill(Band(area.xMin, area.xMax, z + up * 0.16f, w), White);
            }
            if (painted == 1)
            {
                // Um lugar marcado para cada máquina, ao fundo.
                float far = area.yMax - 0.5f, near = n + 0.55f;
                int bays = Mathf.Max(1, Mathf.FloorToInt(area.width / 6));
                float wide = area.width / bays;
                for (int i = 0; i < bays; i++)
                {
                    float x0 = area.xMin + wide * i + 0.5f, x1 = area.xMin + wide * (i + 1) - 0.5f;
                    l.Fill(Band(x0, x1, near, w * 0.8f), Yellow);
                    l.Fill(Band(x0, x1, far, w * 0.8f), Yellow);
                    foreach (float x in new[] { x0, x1 }) l.Fill(Rect.MinMaxRect(x - w * 0.4f, near + w * 0.4f, x + w * 0.4f, far - w * 0.4f), Yellow);
                }
            }
            l.Show("Faixas", go.transform, Paint);
            return go;
        }

        /// <summary>No mapa, uma célula onde não há fábrica.</summary>
        internal const int None = -1;

        /// <summary>
        /// Faz as zonas da fábrica que têm este chão. As resinas levam faixas à volta, por dentro da zona, menos junto
        /// às paredes.
        /// </summary>
        /// <param name="map">Chão de cada célula; interessa o que for igual a mine.</param>
        /// <param name="origin">Canto da primeira célula.</param>
        /// <param name="edge">Onde o chão acaba.</param>
        /// <param name="beyond">Quanto o chão sai para fora das células, à volta da fábrica toda.</param>
        internal void LayZones(int[,] map, int mine, Vector2Int origin, Rect edge, List<Rect> holes, Transform parent, float beyond = 0)
        {
            int w = map.GetLength(0), h = map.GetLength(1);
            var m = new Builder(block, turns);
            Color color = painted == 2 ? Green : painted == 1 ? Grey : Color.white;
            bool any = false;
            // Junta as células em retângulos grandes: primeiro ao longo de x, depois de z.
            var done = new bool[w, h];
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    if (done[x, z] || map[x, z] != mine) continue;
                    int x1 = x + 1, z1 = z + 1;
                    while (x1 < w && !done[x1, z] && map[x1, z] == mine) x1++;
                    bool Row(int at) { for (int i = x; i < x1; i++) if (done[i, at] || map[i, at] != mine) return false; return true; }
                    while (z1 < h && Row(z1)) z1++;
                    for (int i = x; i < x1; i++) for (int j = z; j < z1; j++) done[i, j] = true;
                    var r = Rect.MinMaxRect(x == 0 ? edge.xMin : x + origin.x, z == 0 ? edge.yMin : z + origin.y, x1 == w ? edge.xMax : x1 + origin.x, z1 == h ? edge.yMax : z1 + origin.y);
                    foreach (var p in Floors.Cut(r, holes)) m.Fill(p, color);
                    any = true;
                }
            if (!any) return;
            if (beyond > 0)
                foreach (var e in Outline.Of(c => c.x >= 0 && c.y >= 0 && c.x < w && c.y < h && map[c.x, c.y] != None, new RectInt(0, 0, w, h)))
                    for (int u = e.from; u <= e.to; u++)
                    {
                        // Cada bocado da borda tem o chão da célula a que encosta. Nos cantos, quem fecha é a borda ao longo de x.
                        if ((e.along ? map[u, e.line] : map[e.line, u]) != mine) continue;
                        float Corner(bool open) => e.along ? open ? beyond : 0 : open ? 0 : -beyond;
                        float a = u - (u == e.from ? Corner(e.openA) : 0), b = u + 1 + (u == e.to ? Corner(e.openB) : 0);
                        float v0 = e.side > 0 ? e.line + 1 : e.line - beyond, v1 = v0 + beyond;
                        var r = e.along ? Rect.MinMaxRect(a + origin.x, v0 + origin.y, b + origin.x, v1 + origin.y) : Rect.MinMaxRect(v0 + origin.x, a + origin.y, v1 + origin.x, b + origin.y);
                        foreach (var p in Floors.Cut(r, holes)) m.Fill(p, color);
                    }
            m.Show("Base", parent, Material);
            if (painted == 0) return;

            var l = new Builder(block, turns) { paint = true, y = 0.006f };
            // Para lá das paredes conta como igual: aí não há faixa.
            bool Off(int x, int z) => x < 0 || z < 0 || x >= w || z >= h || map[x, z] == None;
            bool Same(int x, int z) => Off(x, z) || map[x, z] == mine;
            void Around(float inset, Color c)
            {
                const float wide = 0.1f;
                foreach (bool along in new[] { true, false })
                    foreach (int side in new[] { -1, 1 })
                    {
                        // u anda ao longo da faixa e v é para onde ela está virada.
                        int us = along ? w : h, vs = along ? h : w;
                        bool At(int u, int v) => along ? Same(u, v) : Same(v, u);
                        bool Wall(int u, int v) => along ? Off(u, v) : Off(v, u);
                        bool Edge(int u, int v) => u >= 0 && u < us && !Wall(u, v) && At(u, v) && !At(u, v + side);
                        for (int v = 0; v < vs; v++)
                            for (int u = 0; u < us; u++)
                            {
                                if (!Edge(u, v) || Edge(u - 1, v)) continue;
                                int end = u;
                                while (Edge(end + 1, v)) end++;
                                // Num canto para fora a faixa encolhe; num canto para dentro estica até à outra.
                                float a = Wall(u - 1, v) ? u : At(u - 1, v) ? u - inset - wide : u + inset, b = Wall(end + 1, v) ? end + 1 : At(end + 1, v) ? end + 1 + inset + wide : end + 1 - inset;
                                float from = side < 0 ? v + inset : v + 1 - inset - wide;
                                var r = along ? Rect.MinMaxRect(a + origin.x, from + origin.y, b + origin.x, from + wide + origin.y)
                                    : Rect.MinMaxRect(from + origin.x, a + origin.y, from + wide + origin.x, b + origin.y);
                                r = Rect.MinMaxRect(Mathf.Max(r.xMin, edge.xMin), Mathf.Max(r.yMin, edge.yMin), Mathf.Min(r.xMax, edge.xMax), Mathf.Min(r.yMax, edge.yMax));
                                foreach (var p in Floors.Cut(r, holes)) l.Fill(p, c);
                            }
                    }
            }
            Around(0.1f, Yellow);
            if (painted == 2) Around(0.26f, White);
            if (!l.Empty) l.Show("Faixas", parent, Paint);
        }

        /// <summary>Um bocado para as miniaturas dos menus: se levar faixas, é o canto de uma zona pousado em betão gasto.</summary>
        public void Sample(Transform parent)
        {
            const int w = 5, h = 3;
            int me = System.Array.IndexOf(All, this);
            var map = new int[w, h];
            for (int x = 0; x < w; x++) for (int z = 0; z < h; z++) map[x, z] = painted > 0 && (x == w - 1 || z == 0) ? 0 : me;
            // O betão gasto mostra-se onde as juntas se cruzam e há fissuras: é o que o distingue do polido.
            var at = me == 0 ? new Vector2Int(2, 2) : Vector2Int.zero;
            var edge = new Rect(at.x + 0.25f, at.y + 0.3f, w - 0.65f, h - 0.3f);
            LayZones(map, me, at, edge, new List<Rect>(), parent);
            if (painted > 0) All[0].LayZones(map, 0, Vector2Int.zero, edge, new List<Rect>(), parent);
        }

        static Rect Band(float x0, float x1, float z, float w) => Rect.MinMaxRect(x0, z - w / 2, x1, z + w / 2);

        /// <summary>Junta retângulos numa malha, cortados pelos blocos da textura.</summary>
        sealed class Builder
        {
            readonly int block;
            readonly bool turns;
            public bool paint;
            public float y;
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> tint = new List<Color>();
            readonly List<int> tr = new List<int>();

            public bool Empty => tr.Count == 0;

            public Builder(int block, bool turns) { this.block = block; this.turns = turns; }

            public void Fill(Rect r, Color color)
            {
                Color c = color.linear;
                c.a = paint ? 0 : 1;
                for (int i = Mathf.FloorToInt(r.xMin / block); i * block < r.xMax - 1e-4f; i++)
                    for (int j = Mathf.FloorToInt(r.yMin / block); j * block < r.yMax - 1e-4f; j++)
                    {
                        int b = v.Count, turn = turns ? (int)(((uint)(i * 73856093) ^ (uint)(j * 19349663)) % 97 % 8) : 0;
                        for (int k = 0; k < 4; k++)
                        {
                            float x = Mathf.Clamp((k < 2 ? i : i + 1) * block, r.xMin, r.xMax), z = Mathf.Clamp((k is 1 or 2 ? j + 1 : j) * block, r.yMin, r.yMax);
                            v.Add(new Vector3(x, y, z));
                            n.Add(Vector3.up);
                            tint.Add(c);
                            uv.Add(Turned(new Vector2(x / block - i, z / block - j), turn));
                        }
                        tr.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                    }
            }

            static Vector2 Turned(Vector2 p, int turn)
            {
                if ((turn & 1) != 0) p.x = 1 - p.x;
                if ((turn & 2) != 0) p.y = 1 - p.y;
                return (turn & 4) != 0 ? new Vector2(p.y, p.x) : p;
            }

            public void Show(string name, Transform parent, Material mat)
            {
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetColors(tint);
                m.SetTriangles(tr, 0);
                Kit.Show(name, parent, m, mat).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }

    /// <summary>
    /// Câmara espelhada por baixo do chão, para os chãos polidos refletirem a fábrica. Corta tudo o que está abaixo do
    /// chão, para as lajes e os níveis de baixo não lhe taparem a vista.
    /// </summary>
    public sealed class FloorMirror
    {
        static readonly int map = Shader.PropertyToID("_FloorMirrorMap"), size = Shader.PropertyToID("_FloorMirrorSize"), pass = Shader.PropertyToID("_MirrorPass");
        /// <summary>Camada das claraboias e vigas, que só se veem nos reflexos dos metais.</summary>
        public const int Ceiling = 30;
        /// <summary>Camada da luz das janelas: só a veem o chão polido e os metais. Quem joga vê o céu pelo vidro.</summary>
        public const int Daylight = 28;

        internal const string Name = "Câmara espelhada";
        readonly Camera main, cam;
        /// <summary>Altura do chão que reflete. Os outros ficam com o reflexo genérico.</summary>
        public float height;
        RenderTexture rt;
        Vector3 seenFrom, seenTo;

        public bool On { get; private set; }

        public FloorMirror(Camera main, float height)
        {
            this.main = main;
            this.height = height;
            cam = new GameObject(Name).AddComponent<Camera>();
            cam.depth = main.depth - 10;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.cullingMask = Near(main.cullingMask);
            cam.allowMSAA = false;
            var data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            // Obrigavam a desenhar as sombras outra vez, e num reflexo desfocado mal se notam.
            data.renderShadows = false;
            data.requiresDepthOption = CameraOverrideOption.Off;
            RenderPipelineManager.beginCameraRendering += (_, c) => { if (c == cam) { Extras(false); Rough(true); Shader.SetGlobalVector(pass, new Vector4(1, this.height)); } };
            RenderPipelineManager.endCameraRendering += (_, c) => { if (c == cam) { Extras(true); Rough(false); Shader.SetGlobalVector(pass, Vector4.zero); } };
            Set(false);
        }

        /// <summary>
        /// O teto e a luz das janelas ficam de fora: estão longe do chão, e um chão a sério só devolve deles uma claridade espalhada, que já
        /// vem da fotografia da sala (RoomLight). Vistos ao espelho eram manchas brancas, e de cima nem há teto que as explique.
        /// </summary>
        static int Near(int mask) => mask & ~(1 << Ceiling | 1 << Daylight | 1 << Overhead.Layer);

        static float bias;
        /// <summary>O reflexo é desfocado: com muitas máquinas chegam-lhe as versões de longe.</summary>
        static void Rough(bool on)
        {
            if (on && bias == 0 && Crowd.Levels) { bias = QualitySettings.lodBias; QualitySettings.lodBias = bias * 0.35f; }
            else if (!on && bias > 0) { QualitySettings.lodBias = bias; bias = 0; }
        }

        /// <summary>
        /// A sombra dos cantos (SSAO) não entra no reflexo: mal se notava, pesava quase tanto como na imagem principal, e
        /// com a vista cortada pelo chão saía errada.
        /// </summary>
        static void Extras(bool on)
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp)) return;
            foreach (var r in rp.rendererDataList)
                if (r) foreach (var f in r.rendererFeatures) if (f) f.SetActive(on);
        }

        /// <summary>Claraboias e vigas por cima de uma área. Não tapam a vista: só existem para o espelho.</summary>
        public static void Roof(Transform parent, Rect area, float y)
        {
            int nx = Mathf.CeilToInt(area.width / 4.8f) + 2, nz = Mathf.CeilToInt(area.height / 6) + 1;
            float X(int i) => area.center.x + (i - (nx - 1) / 2f) * 4.8f;
            float Z(int j) => area.center.y + 2 + (j - (nz - 1) / 2f) * 6;
            Kit sky = new Kit(), beams = new Kit();
            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < nz; j++)
                    for (int p = -1; p <= 1; p++) sky.Box(new Vector3(X(i) + p * 0.62f, y, Z(j)), new Vector3(0.54f, 0.04f, 2.6f), Pal.GlowWarm);
                beams.Box(new Vector3(X(i) + 2.4f, y - 0.4f, area.center.y + 1), new Vector3(0.22f, 0.35f, nz * 6 + 2), Pal.SteelDark);
            }
            for (int j = 0; j < nz; j++) beams.Box(new Vector3(area.center.x, y - 0.1f, Z(j) + 3), new Vector3(nx * 4.8f + 0.4f, 0.2f, 0.16f), Pal.SteelDark);
            if (!skylight)
            {
                skylight = Mats.Copy("Glow");
                skylight.SetTexture("_BaseMap", null);
                skylight.SetTexture("_EmissionMap", null);
                skylight.SetColor("_BaseColor", Color.black);
                skylight.SetColor("_EmissionColor", new Color(0.92f, 0.97f, 1) * 2.4f);
            }
            foreach (var g in new[] { Kit.Show("Claraboias", parent, sky.ToMesh("Claraboias", out _), skylight), beams.Build("Vigas", parent) })
            {
                g.layer = Ceiling;
                g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static Material skylight;

        public void Set(bool on)
        {
            On = on;
            cam.enabled = on;
            if (on) Follow();
            else Shader.SetGlobalVector(size, Vector4.zero);
        }

        /// <summary>Põe-se do outro lado do chão. Chama-se depois de a câmara principal se mexer.</summary>
        public void Follow()
        {
            if (!On) return;
            int w = Mathf.Max(64, Screen.width / 2), h = Mathf.Max(64, Screen.height / 2);
            if (!rt || rt.width != w || rt.height != h)
            {
                cam.targetTexture = null;
                if (rt) rt.Release();
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf) { name = "Reflexo do chão", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                rt.Create();
                cam.targetTexture = rt;
            }
            Shader.SetGlobalTexture(map, rt);
            Shader.SetGlobalVector(size, new Vector4(1f / w, 1f / h, 1, height));
            int mask = Near(main.cullingMask);
            // Os níveis por baixo deste não se podem refletir nele.
            for (int l = Mathf.RoundToInt(height / Lift.LevelHeight) - 1; l > 0; l--) mask &= ~(1 << FactoryGrid.Layer(l));
            cam.cullingMask = mask;
            Vector3 p = main.transform.position, f = main.transform.forward, u = main.transform.up;
            p.y = 2 * height - p.y;
            f.y = -f.y;
            // O de cima fica virado para baixo, para a imagem não sair trocada de lado.
            u = -new Vector3(u.x, -u.y, u.z);
            var q = Quaternion.LookRotation(f, u);
            // Com a câmara parada, basta desenhar o reflexo imagem sim, imagem não: é desfocado e não se nota.
            bool same = Crowd.Ready && Crowd.Levels && (seenFrom - p).sqrMagnitude < 1e-8f && (seenTo - f).sqrMagnitude < 1e-10f && cam.fieldOfView == main.fieldOfView;
            (seenFrom, seenTo) = (p, f);
            cam.enabled = !same || Time.frameCount % 2 == 0;
            cam.transform.SetPositionAndRotation(p, q);
            cam.fieldOfView = main.fieldOfView;
            cam.aspect = main.aspect;
            cam.nearClipPlane = main.nearClipPlane;
            cam.farClipPlane = main.farClipPlane;
            // O plano de corte da frente passa a ser o próprio chão.
            cam.ResetProjectionMatrix();
            var view = cam.worldToCameraMatrix;
            Vector3 on = view.MultiplyPoint(new Vector3(0, height + 0.012f, 0)), up = view.MultiplyVector(Vector3.up).normalized;
            cam.projectionMatrix = cam.CalculateObliqueMatrix(new Vector4(up.x, up.y, up.z, -Vector3.Dot(on, up)));
        }
    }
}
