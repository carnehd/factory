using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Junta tudo: cria o hangar, corre a simulação e trata do dinheiro e das encomendas.</summary>
    public sealed class Game : MonoBehaviour
    {
        public const int StartMoney = 1500;
        public const int ScrapPrice = 2;

        public static Game I { get; private set; }

        public FactoryGrid grid;
        public BeltSystem belts;
        public BlueprintLibrary library;
        public OrderBook orders;
        public CameraRig rig;
        public BuildController build;
        public Workshop workshop;
        public Hud hud;
        public Dock dock;
        Delivery delivery;
        public Forklift forklift;
        public PartsShelf shelf;
        public Transform world;

        public int Money { get; private set; } = StartMoney;
        public int Delivered { get; private set; }
        public int Wrong { get; private set; }
        public int simSpeed = 1;
        float lastWrongToast = -99;

        /// <summary>Os testes usam outra pasta, para não mexer nas máquinas guardadas do jogador.</summary>
        public static string saveFolder;

        void Awake()
        {
            I = this;
            Fx.Clear();
            world = new GameObject("Fábrica").transform;
            FactoryGrid.SetSize(FactoryGrid.MinWidth, FactoryGrid.MinHeight);
            grid = new FactoryGrid();
            belts = new BeltSystem(grid);
            library = new BlueprintLibrary(Path.Combine(saveFolder ?? Application.persistentDataPath, "maquinas.json"));
            orders = new OrderBook(System.Environment.TickCount);

            Hangar.Build(world);
            dock = new Dock(world);
            grid.Add(dock);
            grid.Add(delivery = new Delivery(world));
            forklift = new Forklift(world, dock);
            shelf = new PartsShelf(world);
            Lighting();

            rig = new CameraRig(Camera.main, Workshop.Stage + Vector3.up * 1.0f);
            build = new BuildController(this);
            var root = GetComponent<UIDocument>().rootVisualElement;
            workshop = new Workshop(this);
            hud = new Hud(this, root);
            workshop.BuildUi(root);
        }

        void OnDestroy() { if (I == this) I = null; }

        static void Lighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.45f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.23f, 0.2f);
            // Reflexo simples para o metal não ficar preto.
            const int n = 32;
            var cube = new Cubemap(n, TextureFormat.RGBA32, true);
            for (int f = 0; f < 6; f++)
            {
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float up = f == 2 ? 1 : f == 3 ? -1 : 1 - 2f * (y + 0.5f) / n;
                        Color c = Color.Lerp(new Color(0.3f, 0.28f, 0.26f), new Color(0.82f, 0.86f, 0.9f), Mathf.SmoothStep(0, 1, up * 0.5f + 0.5f));
                        if (f == 2 && x / 5 % 2 == 0) c = Color.white;
                        px[y * n + x] = c;
                    }
                cube.SetPixels(px, (CubemapFace)f);
            }
            cube.Apply(true);
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
            RenderSettings.reflectionIntensity = 0.8f;
        }

        void Update()
        {
            bool keysFree = !hud.Typing;
            bool pointerFree = !hud.PointerOverUi();
            rig.Tick(pointerFree, keysFree);
            if (workshop.IsOpen) workshop.Tick(pointerFree);
            else build.Tick(pointerFree, keysFree);
            Simulate(Time.deltaTime);
            hud.Tick();
        }

        void Simulate(float dt)
        {
            dt = Mathf.Min(dt, 0.05f);
            for (int n = 0; n < simSpeed; n++)
            {
                forklift.Tick(dt);
                for (int i = 0; i < grid.entities.Count; i++) grid.entities[i].Tick(dt);
                belts.Tick(dt);
            }
            Fx.Tick(dt);
        }

        // ---------- Encomendas ----------

        public bool Deliver(PartShape s)
        {
            var o = orders.Current;
            if (!o.Accepts(s))
            {
                Wrong++;
                Money += ScrapPrice;
                // Uma linha inteira de peças erradas não precisa de um aviso por peça.
                if (workshop.IsOpen || Time.unscaledTime - lastWrongToast < 8) return false;
                lastWrongToast = Time.unscaledTime;
                string why = s.substance == Substance.Areia ? "A areia tem de passar primeiro no forno."
                    : !o.MaterialOk(s) ? $"Material errado: a encomenda é de {o.target.substance.ToString().ToLower()}."
                    : o.join != null && s.bodies.Count < 2 ? "A encomenda é de duas peças já juntas."
                    : o.PaintOk(s) ? "Peça diferente da pedida." : o.paint < 0 ? "As cores não são as pedidas." : $"Falta a cor {FaceTag.PaintNames[o.paint].ToLower()}.";
                hud.Toast($"{why} Vai para a sucata: +{ScrapPrice} €", true);
                return false;
            }
            Money += o.price;
            Delivered++;
            if (o.project != null) shelf.Add(o, s);
            orders.Deliver();
            if (o.project != null && orders.Current != o && orders.ProjectReady)
            {
                hud.Toast($"Estante completa: tens as peças para {OrderBook.RocketCount} foguetões!", false);
                return true;
            }
            if (workshop.IsOpen && orders.Current == o) return true;
            hud.Toast(orders.Current != o ? $"Encomenda \"{o.title}\" completa! +{o.price} €" : $"Peça certa: +{o.price} €", false);
            return true;
        }

        public void SetRaw(RawKind f)
        {
            if (forklift.Wanted == f) return;
            forklift.Wanted = f;
            dock.ClearStock();
            hud.RefreshRaw();
        }

        // ---------- Construção ----------

        public bool CanPlace(Vector2Int c, int rot)
        {
            foreach (var p in Machine.Footprint(c, rot)) if (!grid.Free(p)) return false;
            return true;
        }

        public Machine PlaceMachine(MachineBlueprint bp, Vector2Int c, int rot)
        {
            if (!CanPlace(c, rot)) { hud.Toast("Aqui não cabe. São precisas 2 células livres: a do tapete e a do braço.", true); return null; }
            if (Money < bp.Cost) { hud.Toast($"Faltam {bp.Cost - Money} € para esta máquina.", true); return null; }
            Money -= bp.Cost;
            var m = new Machine(bp, c, rot, world);
            grid.Add(m);
            // Um tapete que já acabava em frente à entrada fica ligado.
            if (grid[m.FeedCell] is Belt b && b.outs == 0) b.outs = 1 << m.rot;
            for (int k = 0; k < 2 && bp.IsAssembler; k++)
                if (grid[m.Second - Dir.Cell(m.rot + k)] is Belt b2 && b2.outs == 0) b2.outs = 1 << ((m.rot + k) & 3);
            RefreshBelts();
            return m;
        }

        /// <summary>
        /// Coloca tapetes ao longo do caminho. Começar em cima de um tapete acrescenta-lhe uma saída (divisor);
        /// acabar num tapete junta as duas linhas.
        /// </summary>
        public void PlaceBelts(IReadOnlyList<Vector2Int> path, bool free = false)
        {
            bool poor = false;
            for (int i = 0; i < path.Count; i++)
            {
                if (grid.Free(path[i]))
                {
                    if (!free)
                    {
                        if (Money < Belt.Price) { poor = true; break; }
                        Money -= Belt.Price;
                    }
                    grid.Add(new Belt(path[i], world) { free = free });
                }
                if (i == 0 || !(grid[path[i - 1]] is Belt from)) continue;
                int d = Dir.From(path[i] - path[i - 1]);
                var to = grid[path[i]];
                if (to is Belt next) next.outs &= ~(1 << Dir.Opposite(d));
                else if (to == null || !to.IsInput(path[i], d)) continue;
                // O primeiro tapete do caminho ganha uma saída; os do meio mudam de direção.
                from.outs = i - 1 == 0 ? from.outs | 1 << d : 1 << d;
            }
            if (path.Count > 1 && grid[path[path.Count - 1]] is Belt last && last.outs == 0)
            {
                int d = Dir.From(path[path.Count - 1] - path[path.Count - 2]);
                var ahead = last.cell + Dir.Cell(d);
                var e = grid[ahead];
                if (e != null && e.IsInput(ahead, d)) last.outs = 1 << d;
            }
            if (poor) hud.Toast("Não há dinheiro para mais tapetes.", true);
            RefreshBelts();
        }

        public void RemoveEntity(Entity e)
        {
            if (!e.Removable) return;
            Money += e.Refund;
            grid.Remove(e);
            foreach (var other in grid.entities)
                if (other is Belt b)
                    for (int d = 0; d < 4; d++)
                        if (b.HasOut(d) && grid[b.cell + Dir.Cell(d)] == null) b.outs &= ~(1 << d);
            RefreshBelts();
        }

        public void RefreshBelts()
        {
            foreach (var e in grid.entities) if (e is Belt b) b.Rebuild(grid);
        }

        public void BuildExample()
        {
            for (int x = Dock.Out.x; x < Delivery.In.x; x++)
                for (int z = 6; z <= 8; z++)
                    if (!grid.Free(new Vector2Int(x, z))) { hud.Toast("Apaga primeiro o que está na fila do meio.", true); return; }
            var half = new MachineBlueprint { name = "Corte ao meio", steps = { new ToolStep { type = ToolType.Lamina, offcut = Offcut.Saida1 } } };
            var bp = library.items.Find(b => b.name == half.name) ?? half;
            if (PlaceMachine(bp, new Vector2Int(9, 7), 1) == null) return;
            Straight(Dock.Out, new Vector2Int(8, 7));
            Straight(new Vector2Int(10, 7), Delivery.In);
            SetRaw(RawForm.Cubo);
        }

        /// <summary>
        /// Muda o tamanho do armazém. A entrada fica no sítio; a entrega acompanha a parede e o tapete que
        /// lá chegava é esticado. Só recusa encolher por cima de máquinas.
        /// </summary>
        public bool ResizeWarehouse(int width, int height)
        {
            int w = Mathf.Clamp(width, FactoryGrid.MinWidth, FactoryGrid.MaxSize), h = Mathf.Clamp(height, FactoryGrid.MinHeight, FactoryGrid.MaxSize);
            bool clamped = w != width || h != height;
            if (clamped) hud.Toast($"A largura vai de {FactoryGrid.MinWidth} a {FactoryGrid.MaxSize} e o comprimento de {FactoryGrid.MinHeight} a {FactoryGrid.MaxSize}.", true);
            if (w == FactoryGrid.Width && h == FactoryGrid.Height) return !clamped;

            int oldIn = Delivery.In.x, newIn = w - 2;
            var inTheWay = new List<Entity>();
            foreach (var e in grid.entities)
                if (e != delivery && e.cells.Exists(c => c.x >= w || c.y >= h || (c.x >= newIn && c.y >= 6 && c.y <= 8))) inTheWay.Add(e);
            if (inTheWay.Exists(e => e is Machine)) { hud.Toast("Há máquinas na zona que ia desaparecer. Apaga-as primeiro.", true); return false; }

            var feeder = new Vector2Int(Mathf.Min(oldIn, newIn) - 1, Delivery.In.y);
            bool linked = grid[feeder] is Belt b && b.HasOut(1);
            foreach (var e in inTheWay) RemoveEntity(e);
            if (newIn != oldIn) grid.Remove(delivery);
            FactoryGrid.SetSize(w, h);
            if (newIn != oldIn)
            {
                grid.Add(delivery = new Delivery(world));
                if (linked) Straight(feeder, Delivery.In, true);
            }
            RefreshBelts();
            Hangar.Resize(world);
            shelf.Place();
            rig.FitFactory();
            if (!clamped) hud.Toast($"Armazém com {w} de largura e {h} de comprimento.", false);
            return !clamped;
        }

        void Straight(Vector2Int a, Vector2Int b, bool free = false)
        {
            var p = new List<Vector2Int>();
            for (int x = a.x; x <= b.x; x++) p.Add(new Vector2Int(x, a.y));
            PlaceBelts(p, free);
        }

        // ---------- Oficina ----------

        public void OpenWorkshop(MachineBlueprint bp)
        {
            build.SetMode(BuildMode.Select);
            workshop.Open(bp);
            rig.Switch(true);
            hud.SetWorkshop(true);
        }

        public void CloseWorkshop(MachineBlueprint saved)
        {
            workshop.Close();
            rig.Switch(false);
            hud.SetWorkshop(false);
            if (saved == null) return;
            library.Save(saved);
            foreach (var e in grid.entities) if (e is Machine m && m.bp.id == saved.id) m.Refit(saved);
            RefreshBelts();
            build.SetMode(BuildMode.Machine, saved);
        }
    }
}
