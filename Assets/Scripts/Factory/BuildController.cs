using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Factory
{
    public enum BuildMode { Select, Belt, Machine, Delete }

    /// <summary>Construir na fábrica com o rato: desenhar tapetes, colocar máquinas e apagar.</summary>
    public sealed class BuildController
    {
        readonly Game game;
        readonly FactoryGrid grid;
        readonly List<Vector2Int> path = new List<Vector2Int>();
        readonly List<GameObject> marks = new List<GameObject>();
        readonly Transform ghostRoot;
        GameObject machineGhost;
        MeshRenderer footprint;
        Mesh cellMesh, arrowMesh;
        bool dragging;

        static readonly Color good = new Color(0.39f, 0.88f, 0.5f, 0.45f), bad = new Color(1, 0.33f, 0.25f, 0.45f), path1 = new Color(0.95f, 0.7f, 0.2f, 0.5f);

        public BuildMode Mode { get; private set; }
        public MachineBlueprint Placing { get; private set; }
        public int Rotation { get; private set; } = 1;
        public string HoverText { get; private set; } = "";
        public event System.Action ModeChanged;

        public BuildController(Game game)
        {
            this.game = game;
            grid = game.grid;
            ghostRoot = new GameObject("Marcas de construção").transform;
            cellMesh = new Kit().Box(new Vector3(0, 0.03f, 0), new Vector3(0.94f, 0.04f, 0.94f), Pal.Cream).ToMesh("Célula", out _);
            arrowMesh = new Kit().Arrow(new Vector3(0, 0.08f, 0), 0, 0.6f, Pal.Cream).ToMesh("Seta", out _);
        }

        public void SetMode(BuildMode m, MachineBlueprint bp = null)
        {
            Mode = m;
            Placing = m == BuildMode.Machine ? bp : null;
            dragging = false;
            path.Clear();
            ShowPath();
            if (machineGhost) Kit.DestroyTree(machineGhost);
            machineGhost = null;
            if (Placing != null)
            {
                machineGhost = MachineModel.Body(Placing, ghostRoot);
                RobotArm.For(Placing, machineGhost.transform);
                footprint = Kit.Show("Base", machineGhost.transform, new Kit().Box(new Vector3(-0.5f, 0.02f, 0), new Vector3(2, 0.04f, 1), Pal.Cream).ToMesh("Base", out _), Mats.Ghost(good)).GetComponent<MeshRenderer>();
                // Setas nas células vizinhas: onde o tapete chega e de onde sai.
                var arrows = new Kit().Arrow(new Vector3(0, BeltPath.Top + 0.06f, -1), 0, 0.6f, Pal.Green).Arrow(new Vector3(0, BeltPath.Top + 0.06f, 1), 0, 0.6f, Pal.Orange);
                if (Placing.UsesSecondOutlet) arrows.Arrow(new Vector3(1, BeltPath.Top + 0.06f, 0), 90, 0.6f, Pal.Orange);
                if (Placing.IsAssembler) arrows.Arrow(new Vector3(-1, BeltPath.Top + 0.06f, -1), 0, 0.6f, Pal.Green).Arrow(new Vector3(-2, BeltPath.Top + 0.06f, 0), 90, 0.6f, Pal.Green);
                arrows.Build("Setas", machineGhost.transform);
                machineGhost.SetActive(false);
            }
            ModeChanged?.Invoke();
        }

        public bool MouseCell(out Vector2Int cell)
        {
            cell = default;
            if (Mouse.current == null) return false;
            var ray = game.rig.cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            float y = Mode == BuildMode.Select || Mode == BuildMode.Delete ? BeltPath.Top : 0;
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float d = (y - ray.origin.y) / ray.direction.y;
            if (d < 0) return false;
            Vector3 p = ray.GetPoint(d);
            cell = new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z));
            return FactoryGrid.Inside(cell);
        }

        public void Tick(bool pointerFree, bool keysFree)
        {
            HoverText = "";
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (kb != null && keysFree)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    // Primeiro larga o que se está a fazer; sem nada na mão, abre ou fecha o menu.
                    if (Mode != BuildMode.Select) SetMode(BuildMode.Select); else game.hud.ShowMenu(!game.hud.MenuOpen);
                }
                if (kb.rKey.wasPressedThisFrame) Rotation = (Rotation + 1) & 3;
                if (kb.digit1Key.wasPressedThisFrame) SetMode(BuildMode.Belt);
                if (kb.xKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) SetMode(BuildMode.Delete);
            }
            if (mouse == null) return;
            bool on = MouseCell(out var cell) && (pointerFree || dragging);
            bool press = mouse.leftButton.wasPressedThisFrame && pointerFree && on;
            switch (Mode)
            {
                case BuildMode.Belt: TickBelt(mouse, on, press, cell); break;
                case BuildMode.Machine: TickMachine(on, press, cell); break;
                case BuildMode.Delete:
                {
                    path.Clear();
                    var e = on ? grid[cell] : null;
                    if (e != null && e.Removable)
                    {
                        path.AddRange(e.cells);
                        if (mouse.leftButton.isPressed && pointerFree && (press || e is Belt)) { Remove(e); path.Clear(); }
                    }
                    ShowPath(true);
                    break;
                }
                default:
                    if (on && grid[cell] is Machine m)
                    {
                        HoverText = m.Core.Blocked
                            ? $"{m.bp.name}: saída bloqueada. Liga um tapete à seta laranja."
                            : m.Core.Problem != null ? $"{m.bp.name} não juntou: {m.Core.Problem}"
                            : m.Core.Waiting ? $"{m.bp.name}: à espera da peça 2, que entra pela célula do braço."
                            : $"{m.bp.name}: {(m.Core.Processed == 1 ? "1 peça feita" : m.Core.Processed + " peças feitas")}. Clica para editar o desenho.";
                        if (press) game.OpenWorkshop(m.bp);
                    }
                    break;
            }
        }

        // ---------- Tapetes ----------

        void TickBelt(Mouse mouse, bool on, bool press, Vector2Int cell)
        {
            if (press)
            {
                dragging = true;
                path.Clear();
                path.Add(cell);
            }
            else if (dragging && on) Extend(cell);
            if (!dragging)
            {
                path.Clear();
                if (on) path.Add(cell);
            }
            ShowPath();
            if (!dragging || mouse.leftButton.isPressed) return;
            dragging = false;
            game.PlaceBelts(path);
            path.Clear();
            ShowPath();
        }

        /// <summary>Segue o rato célula a célula. Voltar atrás encurta o caminho.</summary>
        void Extend(Vector2Int to)
        {
            int at = path.IndexOf(to);
            if (at >= 0) { path.RemoveRange(at + 1, path.Count - at - 1); return; }
            while (path[path.Count - 1] != to)
            {
                var last = path[path.Count - 1];
                var d = to - last;
                var next = last + (Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? new Vector2Int(System.Math.Sign(d.x), 0) : new Vector2Int(0, System.Math.Sign(d.y)));
                at = path.IndexOf(next);
                if (at >= 0) path.RemoveRange(at + 1, path.Count - at - 1); else path.Add(next);
                if (path.Count > 400) break;
            }
        }

        void ShowPath(bool deleting = false)
        {
            while (marks.Count < path.Count)
            {
                var go = Kit.Show("Marca", ghostRoot, cellMesh, Mats.Ghost(path1));
                Kit.Show("Seta", go.transform, arrowMesh, Mats.Matte);
                marks.Add(go);
            }
            for (int i = 0; i < marks.Count; i++)
            {
                bool on = i < path.Count;
                if (marks[i].activeSelf != on) marks[i].SetActive(on);
                if (!on) continue;
                var e = grid[path[i]];
                bool ok = e == null || e is Belt || i == 0 || i == path.Count - 1;
                marks[i].transform.position = FactoryGrid.World(path[i]) + Vector3.up * (e is Belt ? BeltPath.Top + 0.02f : 0);
                marks[i].GetComponent<MeshRenderer>().sharedMaterial = Mats.Ghost(deleting || !ok ? bad : path1);
                var arrow = marks[i].transform.GetChild(0).gameObject;
                bool showArrow = !deleting && path.Count > 1;
                if (arrow.activeSelf != showArrow) arrow.SetActive(showArrow);
                if (showArrow) arrow.transform.localRotation = Dir.Yaw(Dir.From(i + 1 < path.Count ? path[i + 1] - path[i] : path[i] - path[i - 1]));
            }
        }

        // ---------- Máquinas ----------

        void TickMachine(bool on, bool press, Vector2Int cell)
        {
            machineGhost.SetActive(on);
            if (!on) return;
            bool ok = game.CanPlace(cell, Rotation);
            machineGhost.transform.SetPositionAndRotation(FactoryGrid.World(cell), Dir.Yaw(Rotation));
            footprint.sharedMaterial = Mats.Ghost(ok && game.Money >= Placing.Cost ? good : bad);
            if (press) game.PlaceMachine(Placing, cell, Rotation);
        }

        void Remove(Entity e) => game.RemoveEntity(e);
    }
}
