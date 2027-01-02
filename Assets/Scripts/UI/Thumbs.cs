using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Miniaturas dos menus: cada modelo é montado num estúdio longe da fábrica, fotografado uma vez e apagado.
    /// Uma por imagem do jogo, para não o prender.
    /// </summary>
    public sealed class Thumbs
    {
        /// <summary>Azul claro por trás dos objetos, igual ao do cartão do pedido.</summary>
        public static readonly Color Sky = new Color(0.835f, 0.91f, 0.973f);
        public const int W = 360, H = 250;

        sealed class Shot { public string id, hash; public bool keep; public string Key => id + "|" + hash; public RenderTexture image; public Action<Transform> build; public float yaw, pitch, zoom, flat; public Vector3? aim; public bool near; public string Twin => near ? id.Substring(0, id.Length - 1) : id + "~"; }

        readonly Dictionary<string, Shot> shots = new Dictionary<string, Shot>();
        /// <summary>As que são iguais em todas as fábricas: ao abrir outra, já estão tiradas.</summary>
        static readonly Dictionary<string, Shot> kept = new Dictionary<string, Shot>();
        /// <summary>Onde todas se fotografam, com as arestas suaves. Cada uma guarda só a imagem acabada, que pesa muito menos.</summary>
        readonly RenderTexture stage;
        Shot posing;
        readonly List<Shot> waiting = new List<Shot>();
        /// <summary>A que se segue no mesmo modelo: de longe e de perto, monta-se uma vez só.</summary>
        Shot twin;
        bool near;
        readonly Transform studio;
        readonly Camera cam;
        readonly bool off = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
        GameObject model;
        /// <summary>As que ainda não foram fotografadas.</summary>
        public int Left => waiting.Count + (posing != null ? 1 : 0) + (twin != null ? 1 : 0);
        public bool Off => off;
        internal int Count => shots.Count;

        public Thumbs()
        {
            studio = new GameObject("Estúdio das miniaturas").transform;
            studio.position = new Vector3(60, -300, 0);
            cam = new GameObject("Câmara").AddComponent<Camera>();
            cam.transform.SetParent(studio, false);
            cam.fieldOfView = 24;
            cam.farClipPlane = 60;
            cam.clearFlags = CameraClearFlags.SolidColor;
            // Sem fundo: a cor por trás é a do menu onde a imagem aparece.
            cam.backgroundColor = Color.clear;
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cam.enabled = false;
            stage = new RenderTexture(W, H, 24) { antiAliasing = 4, name = "Fotografia" };
        }

        /// <summary>A mesma coisa vista de perto, para os cartões de adicionar: enche o cartão e mostra o que a distingue.</summary>
        public VisualElement Near(Func<VisualElement> picture)
        {
            near = true;
            try { return picture(); }
            finally { near = false; }
        }

        /// <summary>O enquadramento de perto, só o preciso para se perceber o que é: quanto se aproxima, para onde se desvia (em partes da imagem com o modelo inteiro) e, se for outro, o ângulo.</summary>
        static (float zoom, float x, float y, float? yaw, float? pitch) Close(string id) => id switch
        {
            "bomba" => (1.8f, 0.1f, -0.42f, null, null),
            "tintaMisturadora" => (1.4f, 0.13f, -0.05f, null, null),
            "tintaDepósito" => (1.15f, 0, 0, null, null),
            "tubo0" or "tubo1" => (1.35f, 0.13f, -0.05f, null, null),
            "vidroArrefecer" => (1.2f, 0, -0.08f, null, null),
            "inspecao" => (1.22f, 0.03f, -0.05f, null, null),
            "controlo" => (1.45f, 0.06f, -0.22f, null, null),
            "separador" => (1.4f, -0.07f, -0.2f, null, null),
            "pulmao" => (1.15f, 0, -0.08f, null, null),
            // Dos elevadores, a parte que leva a peça: inteiros são só grades.
            "eMesa" => (2.3f, 0.05f, -0.6f, null, null),
            "eGarfos" => (2.1f, -0.06f, -0.55f, null, null),
            "eEspiral" => (1.9f, 0.08f, -0.28f, null, null),
            "eRampas" => (1.9f, 0.12f, 0.02f, null, null),
            "cruzarElevador" => (1.35f, 0.08f, -0.05f, null, null),
            "cruzarPonte" => (1.3f, 0, 0, 38, 22),
            "cruzarVez" => (1.65f, 0.08f, -0.3f, null, null),
            "cruzarPrato" => (1.75f, 0.07f, -0.22f, null, null),
            "emp0" or "emp1" => (1.5f, 0.03f, -0.13f, null, null),
            "emp6" => (1.4f, 0.08f, -0.12f, null, null),
            "entrada" => (1.28f, 0.02f, -0.13f, null, null),
            "oval" => (1.2f, 0, 0, 35, 58),
            "carga" => (1.5f, 0, 0, null, null),
            "ecra" => (1.7f, -0.1f, 0.3f, null, null),
            "autoLaser" => (3.2f, 0, 0.05f, null, null),
            "autoContador" => (3f, 0.05f, 0.33f, null, null),
            "autoCâmara" => (2.3f, 0.03f, 0.36f, null, null),
            "autoLeitor" => (1.8f, 0, 0.3f, null, null),
            "autoSemáforo" => (2f, 0, 0.5f, null, null),
            "autoBotão" => (2.2f, 0, 0.45f, null, null),
            "fimSucata" => (1.3f, 0, -0.1f, null, null),
            "fimEmbalar" or "fimEmbalarGrande" => (1.15f, 0, 0, null, null),
            "fimSobras" => (1.15f, 0, 0, null, null),
            "space" => (1.2f, 0, 0, null, null),
            // O chão, com o canto das linhas pintadas nos que as têm.
            "f2" or "f3" => (2.3f, 0.27f, -0.04f, null, null),
            "f0" => (2.1f, -0.1f, 0, null, null),
            "f1" => (5, -0.2f, -0.04f, null, null),
            "f4" or "f5" => (2.8f, -0.2f, -0.04f, null, null),
            _ when id.StartsWith("canto") => (1.75f, 0.42f, 0.27f, null, null),
            _ when id.StartsWith("emp") => (1.32f, 0, -0.08f, null, null),
            // Um andar da estante, com duas cargas: é o material que as distingue.
            _ when id.StartsWith("s") && id != "separador" => (1.8f, 0, -0.3f, null, null),
            _ => (1.12f, 0, 0, null, null)
        };

        /// <param name="id">O que se vê. Pedir outra vez o mesmo devolve a mesma imagem.</param>
        /// <param name="hash">Muda quando o modelo muda: a imagem é tirada outra vez.</param>
        /// <param name="aim">De perto, em vez do modelo inteiro: este ponto ao meio, e o que se vê para cada lado é o zoom.</param>
        /// <param name="flat">Sem perspetiva, com esta altura para cada lado do meio: para desenhos com medidas.</param>
        public VisualElement Picture(string id, string hash, Action<Transform> build, float yaw = 148, float pitch = 24, float zoom = 1, float flat = 0, bool keep = true, Vector3? aim = null)
        {
            if (near) id += "~";
            shots.TryGetValue(id, out var s);
            if (keep && s?.hash != hash && kept.TryGetValue(id + "|" + hash, out var old) && old.image) shots[id] = s = old;
            if (s?.hash != hash)
            {
                // Uma que se guarda não muda: a seguinte é outra.
                if (s == null || s.keep) shots[id] = s = new Shot { id = id, image = Blank(id), keep = keep };
                s.hash = hash;
                s.build = build;
                s.yaw = yaw;
                s.pitch = pitch;
                s.zoom = zoom;
                s.flat = flat;
                s.aim = aim;
                s.near = near;
                if (!off && !waiting.Contains(s)) waiting.Add(s);
            }
            var e = Ui.Box("thumb");
            e.style.backgroundImage = Background.FromRenderTexture(s.image);
            return e;
        }

        RenderTexture Blank(string id)
        {
            var rt = new RenderTexture(W, H, 0) { name = id };
            if (off) return rt;
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, Color.clear);
            RenderTexture.active = before;
            return rt;
        }

        public void Tick()
        {
            if (model)
            {
                // A fotografia ficou tirada na imagem anterior.
                cam.enabled = false;
                if (posing != null)
                {
                    Graphics.Blit(stage, posing.image);
                    if (posing.keep) { kept[posing.Key] = posing; ThumbStore.Save(posing.Key, posing.image); }
                    posing = null;
                }
                if (twin != null) { Pose(twin); twin = null; return; }
                model.SetActive(false);
                Kit.DestroyTree(model);
                model = null;
            }
            // As que já estão em disco leem-se três de cada vez.
            for (int i = 0; i < 3 && waiting.Count > 0 && waiting[0] is { keep: true } ready && ThumbStore.Load(ready.Key, ready.image); i++) { kept[ready.Key] = ready; waiting.RemoveAt(0); }
            if (waiting.Count == 0) return;
            var s = waiting[0];
            waiting.RemoveAt(0);
            twin = waiting.Find(o => o.id == s.Twin && o.hash == s.hash);
            if (twin != null) waiting.Remove(twin);
            model = new GameObject("Modelo");
            model.transform.SetParent(studio, false);
            s.build(model.transform);
            Pose(s);
        }

        /// <summary>Aponta a câmara ao modelo e tira a fotografia nesta imagem do jogo.</summary>
        void Pose(Shot s)
        {
            var box = new Bounds(studio.position, Vector3.zero);
            bool any = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                // As correntes do mastro sobem muito para lá do que se vê.
                if (r.name == "Corrente") continue;
                if (any) box.Encapsulate(r.bounds); else box = r.bounds;
                any = true;
            }
            var (zoom, x, y, yaw, pitch) = s.near ? Close(s.id.Substring(0, s.id.Length - 1)) : (1f, 0f, 0f, null, null);
            var look = Quaternion.Euler(pitch ?? s.pitch, yaw ?? s.yaw, 0);
            // Distância a que os oito cantos cabem no enquadramento.
            float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), dist = 0.5f;
            // De perto, só conta o meio da imagem: os cartões são quase quadrados e cortam os lados.
            float wide = s.near ? 1.04f : (float)W / H;
            for (int i = 0; i < 8; i++)
            {
                var c = Quaternion.Inverse(look) * Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                dist = Mathf.Max(dist, Mathf.Abs(c.y) / tan - c.z, Mathf.Abs(c.x) / (tan * wide) - c.z);
            }
            Vector3 middle = box.center;
            float away = dist * 1.06f / s.zoom;
            if (s.near)
            {
                away = dist / zoom;
                middle += look * new Vector3(x, y, 0) * (tan * dist);
            }
            if (s.aim is Vector3 at) { middle = studio.position + at; away = s.zoom / (tan * W / H); }
            cam.transform.SetPositionAndRotation(middle - look * Vector3.forward * away, look);
            cam.nearClipPlane = 0.05f;
            cam.orthographic = s.flat > 0;
            if (s.flat > 0) cam.orthographicSize = s.flat;
            cam.targetTexture = stage;
            cam.enabled = true;
            posing = s;
        }

        // ---------- O que se fotografa ----------

        sealed class NoHost : IMachineHost
        {
            public bool TryReserveOut(int slot, PartItem item) => false;
            public void PushOut(int slot, PartItem item) { }
        }

        /// <param name="keep">Quando é sempre a mesma, como o braço do cartão.</param>
        public VisualElement Machine(MachineBlueprint bp, bool keep = false)
        {
            var copy = bp.Clone(false);
            return Picture("m" + bp.id, bp.color + string.Join("|", bp.steps.ConvertAll(s => s.Key())), t => new MachineCore(copy, t, new NoHost()).Dress(), 152, 26, 1.08f, 0, keep || bp.IsBooth);
        }

        /// <summary>Uma peça solta: o alvo de um pedido ou uma forma de matéria-prima.</summary>
        public VisualElement Part(string id, PartShape s, bool keep = false) => Picture("p" + id, "", t =>
        {
            Kit.Share(s.Mesh);
            Kit.Show("Peça", t, s.Mesh, Mats.ForShape(s));
        }, -32, 26, 0.86f, 0, keep);

        /// <summary>A mesma peça a encher a imagem, para o quadro do pedido.</summary>
        public VisualElement Piece(string id, PartShape s) => Picture("cheia" + id, "", t =>
        {
            Kit.Share(s.Mesh);
            Kit.Show("Peça", t, s.Mesh, Mats.ForShape(s));
        }, -32, 26, 1.06f, 0, false);

        /// <summary>A peça que uma máquina faz. Muda quando a máquina muda.</summary>
        public VisualElement Made(string id, string hash, PartShape s) => Picture("f" + id, hash, t =>
        {
            Kit.Share(s.Mesh);
            Kit.Show("Peça", t, s.Mesh, Mats.ForShape(s));
        }, -32, 26, 0.86f, 0, false);

        /// <summary>A peça de frente, de lado e de cima, com as medidas em centímetros.</summary>
        public List<VisualElement> Views(string id, string hash, PartShape s)
        {
            var all = new List<VisualElement>();
            Vector3 h = s.size;
            float reach = Mathf.Max(h.x, h.y, h.z) * 0.62f;
            foreach (var (name, yaw, pitch, wide, tall) in new[] { ("De frente", 0f, 0f, h.x, h.y), ("De lado", 90f, 0f, h.z, h.y), ("De cima", 0f, 90f, h.x, h.z) })
            {
                var view = Ui.Box("ws-view");
                view.Add(Ui.Text(name, "ws-view-name"));
                var pic = Picture(id + name, hash, t => Kit.Show("Peça", t, UnityEngine.Object.Instantiate(s.Mesh), Mats.ForShape(s)), yaw, pitch, 1, reach, false);
                pic.AddToClassList("ws-view-pic");
                view.Add(pic);
                float w = wide, v = tall;
                pic.generateVisualContent += c =>
                {
                    var g = c.painter2D;
                    var r = pic.contentRect;
                    float k = Mathf.Min(r.height, r.width * Thumbs.H / Thumbs.W) / (2 * reach), x = w * k / 2, y = v * k / 2, low = y + 8, left = -x - 8;
                    g.strokeColor = new Color(0.75f, 0.88f, 1);
                    g.lineWidth = 1.2f;
                    void Line(float ax, float ay, float bx, float by) { g.BeginPath(); g.MoveTo(r.center + new Vector2(ax, ay)); g.LineTo(r.center + new Vector2(bx, by)); g.Stroke(); }
                    Line(-x, low, x, low);
                    Line(-x, low - 4, -x, low + 4);
                    Line(x, low - 4, x, low + 4);
                    Line(left, -y, left, y);
                    Line(left - 4, -y, left + 4, -y);
                    Line(left - 4, y, left + 4, y);
                };
                view.Add(Ui.Text($"{w * 100:0} × {v * 100:0} cm", "ws-view-size"));
                all.Add(view);
            }
            return all;
        }

        public VisualElement Raw(RawKind k) => Part("raw" + k, PartShape.Raw(k), true);

        /// <summary>Uma carga como chega no camião.</summary>
        public VisualElement Load(RawKind k) => Picture("c" + k, "", t => Pile(k, t), 35, 26, 1);

        static Transform Pile(RawKind k, Transform parent)
        {
            var l = new RawLoad(k, Warehouse.LoadSize, parent);
            // As malhas das peças são as do jogo: só a da embalagem se apaga com a miniatura.
            foreach (var f in l.t.GetComponentsInChildren<MeshFilter>()) if (f.name != "Embalagem") Kit.Share(f.sharedMesh);
            return l.t;
        }

        public VisualElement Belt(ConveyorKind kind) => Picture("t" + kind, "", t => Strip(kind, t), -28, 34, 1.25f);

        /// <summary>De perto: o que está em cima do tapete, com a ponta da armação, para se distinguir cada tipo.</summary>
        public VisualElement Surface(ConveyorKind kind) => Picture("perto" + kind, "", t => { Strip(kind, t); Lit(t); }, -28, 34, 0.26f, 0, true,
            // Na malha, ao lado das rodas que a puxam, que tapam o desenho.
            new Vector3(kind == ConveyorKind.Malha ? 0.32f : 0, BeltPath.Top, -0.2f));

        /// <summary>Preta e mate como é na fábrica, num cartão pequeno a borracha ficava um quadrado preto. Só aqui leva mais luz, para se ver o desenho dela.</summary>
        static void Lit(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, m =>
                {
                    if (!m || !Mats.Dull.ContainsKey(m.name)) return m;
                    var c = new Material(m) { name = m.name };
                    Mats.Flat(c, (0.22f, 0, 1.15f));
                    return c;
                });
        }

        static void Strip(ConveyorKind kind, Transform t)
        {
            if (RealBelt.Has(kind)) { new RealBelt(new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0) }, t, kind: kind); return; }
            for (int i = -1; i <= 1; i++)
            {
                var cell = new GameObject("Tapete").transform;
                cell.SetParent(t, false);
                cell.localPosition = new Vector3(i, 0, 0);
                Conveyor.Build(kind, 1, 1, cell, BeltSystem.Surface(kind), new List<Spinner>());
            }
        }

        /// <summary>Um canto: dois tapetes à entrada, a mudança de direção, e um à saída.</summary>
        public VisualElement Corner(CornerKind kind) => Picture("canto" + kind, "", t =>
        {
            var into = new[] { new Vector2Int(-2, 0), new Vector2Int(-1, 0) };
            var knee = new Vector2Int(0, 0);
            var from = new[] { new Vector2Int(0, -1), new Vector2Int(0, -2) };
            if (kind == CornerKind.Curva) { new RealBelt(new[] { into[0], into[1], knee, from[0], from[1] }, t, kind: ConveyorKind.Borracha); return; }
            var belt = Factory.Corner.Belt[(int)kind - 1];
            new RealBelt(into, t, kind: belt);
            new RealBelt(from, t, kind: belt);
            var cell = new GameObject("Canto").transform;
            cell.SetParent(t, false);
            CornerDevice.Make(kind, 1, 2, cell, BeltSystem.Surface(belt, 0, true));
        }, -28, 42, 1.2f);

        public VisualElement Floor(int finish) => Picture("f" + finish, "", t => FloorFinish.All[finish].Sample(t), 0, 70, 1.3f);

        /// <summary>Um bocado de fábrica em L, com a parte nova a verde.</summary>
        public VisualElement Space() => Picture("space", "", t =>
        {
            var k = new Kit();
            k.Box(new Vector3(-0.5f, -0.1f, 0), new Vector3(3, 0.2f, 3), Pal.Concrete).Box(new Vector3(2, -0.1f, -0.75f), new Vector3(2, 0.2f, 1.5f), Pal.Green);
            k.Box(new Vector3(-0.5f, 0.5f, 1.56f), new Vector3(3.2f, 1, 0.12f), Pal.WallLight).Box(new Vector3(-2.06f, 0.5f, 0), new Vector3(0.12f, 1, 3.2f), Pal.WallLight);
            k.Box(new Vector3(2, 0.02f, -0.75f), new Vector3(0.9f, 0.05f, 0.24f), Pal.Cream).Box(new Vector3(2, 0.021f, -0.75f), new Vector3(0.24f, 0.05f, 0.9f), Pal.Cream);
            k.Build("Espaço", t);
        }, -25, 40, 1.15f);

        public VisualElement Elevator(LiftKind kind) => Picture("e" + kind, "", t => Lift.Make(kind, 2, false, t, Vector3.zero, 1), -35, 18, 1);

        public VisualElement Dock() => Picture("entrada", "", t => new RealEntry(t), 35, 28, 1);

        public VisualElement Pump() => Picture("bomba", "", t => { foreach (var r in RealTube.Pump(t)) r.sharedMaterial = RealInk.Ready(1); }, 205, 18, 1);

        public VisualElement Turner(int turns) => Picture("mesa" + turns, "", t => RealTurner.Make(t, turns), 0, 58, 1);

        public VisualElement Feeder() => Picture("fonte", "", t => RealFeeder.Make(t), 35, 24, 1);
        public VisualElement Inspector() => Picture("inspecao", "", t => RealInspector.Make(t).stop.SetActive(false), 205, 20, 1);

        public VisualElement Cross(CrossKind kind) => Picture("cruzar" + kind, "", t => Crossover.Look(kind, t), kind == CrossKind.Ponte ? 62 : kind == CrossKind.Elevador ? 52 : 30, Crossover.Over(kind) ? 16 : 34, 1);
        public VisualElement Vat(VatKind kind) => Picture("tinta" + kind, "", t => Factory.Vat.Look(kind, t), kind == VatKind.Misturadora ? 205 : 198, 14, 1);
        public VisualElement Checker() => Picture("controlo", "", t => Factory.Checker.Look(t), 205, 24, 1);
        public VisualElement Oval() => Picture("oval", "", t => Factory.Oval.Look(t, 8), 28, 30, 1.1f);
        public VisualElement Load() => Picture("carga", "", t => RealOval.Load(t), 205, 30, 1.1f);
        /// <summary>O ecrã preso a um bocado de tapete.</summary>
        public VisualElement Gauge() => Picture("ecra", "", t =>
        {
            new RealBelt(new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0) }, t, kind: ConveyorKind.Borracha);
            var stand = new GameObject("Ecrã").transform;
            stand.SetParent(t, false);
            RealGauge.Make(stand).Fix(1.2f, 24);
        }, 20, 18, 1.05f);
        /// <summary>As de tapete, presas a um bocado dele. As outras, sozinhas.</summary>
        public VisualElement Sense(SenseKind kind) => Picture("auto" + kind, "", t =>
        {
            bool hangs = Factory.Sense.OnBelt(kind);
            if (hangs) new RealBelt(new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0) }, t, kind: ConveyorKind.Borracha);
            var stand = new GameObject("Sinal").transform;
            stand.SetParent(t, false);
            stand.localRotation = hangs ? Factory.Sense.Facing(0) : Quaternion.identity;
            SenseBody.Look(kind, stand);
        }, kind is SenseKind.Laser or SenseKind.Contador ? 200 : Factory.Sense.OnBelt(kind) ? 20 : kind == SenseKind.Leitor ? 235 : 250, 20, 1.05f);
        public VisualElement Sorter() => Picture("separador", "", t => Factory.Sorter.Look(t), 140, 24, 1);
        public VisualElement Buffer() => Picture("pulmao", "", t => BufferRack.Look(RackSize.First, t), -52, 22, 1);
        public VisualElement Gear(GearKind kind) => Picture("fim" + kind, "", t => Factory.Gear.Look(kind, t), kind == GearKind.Sucata ? 215 : 35, 24, 1);
        public VisualElement Valve() => Picture("valvula", "", t => { var b = new ValveBody(t, TubeKind.Plástico, 0); b.root.localPosition = Vector3.down * (RealDry.High - 0.4f); }, 215, 10, 1);
        public VisualElement Plant(PlantKind kind) => Picture("vidro" + kind, "", t => GlassPlant.Look(kind, t), 115, 22, 1);

        public VisualElement Bin() => Picture("lixo", "", t => RealBin.Make(t), 205, 32, 1);

        public VisualElement Tube(TubeKind kind) => Picture("tubo" + (int)kind, "", t => RealTube.Sample(kind, t), 200, 30, 1.2f);

        public VisualElement Truck(int type) => Picture("emp" + type, "", t =>
        {
            if (type < Forklift.Small) new RealTruck(t, true, type == 0 ? "RealYellow" : "RealRackOrange");
            else new RealForklift(t, (ForkliftKind)(type - Forklift.Small), null);
        }, 215, 18, 1);

        public VisualElement Rack(RawKind kind) => Picture("s" + kind, "", t =>
        {
            Shelf.Frame(t, kind);
            for (int i = 0; i < Shelf.Slots; i++) Pile(kind, t).localPosition = Shelf.SlotAt(i);
        }, 205, 16, 1);
    }
}
