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
        const int W = 360, H = 250;

        sealed class Shot { public string hash; public RenderTexture image; public Action<Transform> build; public float yaw, pitch, zoom; }

        readonly Dictionary<string, Shot> shots = new Dictionary<string, Shot>();
        readonly Queue<Shot> waiting = new Queue<Shot>();
        readonly Transform studio;
        readonly Camera cam;
        readonly bool off = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
        GameObject model;

        public Thumbs()
        {
            studio = new GameObject("Estúdio das miniaturas").transform;
            studio.position = new Vector3(60, -300, 0);
            cam = new GameObject("Câmara").AddComponent<Camera>();
            cam.transform.SetParent(studio, false);
            cam.fieldOfView = 24;
            cam.farClipPlane = 60;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Sky;
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            cam.enabled = false;
        }

        /// <param name="id">O que se vê. Pedir outra vez o mesmo devolve a mesma imagem.</param>
        /// <param name="hash">Muda quando o modelo muda: a imagem é tirada outra vez.</param>
        public VisualElement Picture(string id, string hash, Action<Transform> build, float yaw = 148, float pitch = 24, float zoom = 1)
        {
            if (!shots.TryGetValue(id, out var s)) shots[id] = s = new Shot { image = Blank(id) };
            if (s.hash != hash)
            {
                s.hash = hash;
                s.build = build;
                s.yaw = yaw;
                s.pitch = pitch;
                s.zoom = zoom;
                if (!off && !waiting.Contains(s)) waiting.Enqueue(s);
            }
            var e = Ui.Box("thumb");
            e.style.backgroundImage = Background.FromRenderTexture(s.image);
            return e;
        }

        RenderTexture Blank(string id)
        {
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4, name = id };
            if (off) return rt;
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, Sky);
            RenderTexture.active = before;
            return rt;
        }

        public void Tick()
        {
            if (model)
            {
                // A fotografia ficou tirada na imagem anterior.
                cam.enabled = false;
                model.SetActive(false);
                Kit.DestroyTree(model);
                model = null;
            }
            if (waiting.Count == 0) return;
            var s = waiting.Dequeue();
            model = new GameObject("Modelo");
            model.transform.SetParent(studio, false);
            s.build(model.transform);
            var box = new Bounds(studio.position, Vector3.zero);
            bool any = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                // As correntes do mastro sobem muito para lá do que se vê.
                if (r.name == "Corrente") continue;
                if (any) box.Encapsulate(r.bounds); else box = r.bounds;
                any = true;
            }
            var look = Quaternion.Euler(s.pitch, s.yaw, 0);
            // Distância a que os oito cantos cabem no enquadramento.
            float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), dist = 0.5f;
            for (int i = 0; i < 8; i++)
            {
                var c = Quaternion.Inverse(look) * Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                dist = Mathf.Max(dist, Mathf.Abs(c.y) / tan - c.z, Mathf.Abs(c.x) / (tan * W / H) - c.z);
            }
            cam.transform.SetPositionAndRotation(box.center - look * Vector3.forward * (dist * 1.06f / s.zoom), look);
            cam.nearClipPlane = 0.05f;
            cam.targetTexture = s.image;
            cam.enabled = true;
        }

        // ---------- O que se fotografa ----------

        sealed class NoHost : IMachineHost
        {
            public bool TryReserveOut(int slot, PartItem item) => false;
            public void PushOut(int slot, PartItem item) { }
        }

        public VisualElement Machine(MachineBlueprint bp)
        {
            var copy = bp.Clone(false);
            return Picture("m" + bp.id, bp.color + string.Join("|", bp.steps.ConvertAll(s => s.Key())), t => new MachineCore(copy, t, new NoHost()), 152, 26, 1.08f);
        }

        /// <summary>Uma peça solta: o alvo de um pedido ou uma forma de matéria-prima.</summary>
        public VisualElement Part(string id, PartShape s) => Picture("p" + id, "", t =>
        {
            Kit.Share(s.Mesh);
            Kit.Show("Peça", t, s.Mesh, Mats.ForShape(s));
        }, -32, 26, 0.86f);

        public VisualElement Raw(RawKind k) => Part("raw" + k, PartShape.Raw(k));

        /// <summary>Uma carga como chega no camião.</summary>
        public VisualElement Load(RawKind k) => Picture("c" + k, "", t => Pile(k, t), 35, 26, 1);

        static Transform Pile(RawKind k, Transform parent)
        {
            var l = new RawLoad(k, Warehouse.LoadSize, parent);
            // As malhas das peças são as do jogo: só a da embalagem se apaga com a miniatura.
            foreach (var f in l.t.GetComponentsInChildren<MeshFilter>()) if (f.name != "Embalagem") Kit.Share(f.sharedMesh);
            return l.t;
        }

        public VisualElement Belt(ConveyorKind kind) => Picture("t" + kind, "", t =>
        {
            if (RealBelt.Has(kind)) { new RealBelt(new[] { new Vector2Int(-1, 0), new Vector2Int(0, 0), new Vector2Int(1, 0) }, t, kind: kind); return; }
            for (int i = -1; i <= 1; i++)
            {
                var cell = new GameObject("Tapete").transform;
                cell.SetParent(t, false);
                cell.localPosition = new Vector3(i, 0, 0);
                Conveyor.Build(kind, 1, 1, cell, BeltSystem.Surface(kind), new List<Spinner>());
            }
        }, -28, 34, 1.25f);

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
