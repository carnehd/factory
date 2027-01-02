using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Andar a pé pela fábrica, com os olhos à altura de uma pessoa: W A S D e rato. A fábrica continua a trabalhar. Não se atravessam
    /// tapetes, máquinas, estantes nem paredes, e uma empilhadora que chegue empurra quem lá está. Olhar para uma máquina diz o nome, o
    /// estado e o motivo de paragem, e E abre os Detalhes dela. Construir só se faz na vista de cima. O corpo é o da zona de testes.
    /// </summary>
    public sealed class Stroll
    {
        public const float Radius = 0.25f, Tall = 1.75f;
        const float Eye = 1.66f, Low = 0.95f, Fov = 62, Near = 0.04f, Step = 0.25f, Sight = 5;

        public struct Controls { public Vector2 go; public bool run, crouch; }

        readonly Game game;
        readonly WalkBody body;
        readonly float fov, near;
        readonly List<ForkliftYard.Slab> walls = new List<ForkliftYard.Slab>();
        int built = -1;
        readonly GameObject rest;

        /// <summary>Onde está, no chão do nível, e para onde olha.</summary>
        public Vector3 At { get; private set; }
        public int Level { get; private set; }
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        /// <summary>O que tem à frente dos olhos, ou null.</summary>
        public Entity Ahead { get; private set; }
        public Forklift AheadTruck { get; private set; }
        /// <summary>Está a ler os Detalhes de uma máquina: o rato fica livre e não se anda.</summary>
        public bool Reading { get; private set; }
        /// <summary>Comandos postos por um ensaio, em vez do teclado e do rato.</summary>
        public Controls? forced;

        float high = Eye, stride;
        Vector2 speed;
        int settle, waited;

        /// <summary>Nos ensaios o rato não se prende.</summary>
        static readonly bool Deaf = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.StartsWith("-ensaio") || a == "-autotest");

        /// <param name="look">Para onde se estava a olhar de cima.</param>
        public Stroll(Game game, Vector3 look, float yaw)
        {
            (this.game, Yaw) = (game, yaw);
            (fov, near) = (game.rig.cam.fieldOfView, game.rig.cam.nearClipPlane);
            body = new WalkBody(game.world);
            Level = game.ViewLevel;
            rest = Hangar.Rest(game.world);
            Around();
            At = Free(look);
            Start();
        }

        void Start()
        {
            (speed, Pitch, high, settle, Reading) = (default, 8, Eye, 3, false);
            game.hud.SetWalking(true, false);
            Hold(true);
            body.Show(true);
            Look(0);
        }

        /// <summary>Volta à vista de cima, por cima de onde se estava.</summary>
        public void Leave()
        {
            Hold(false);
            (game.rig.cam.fieldOfView, game.rig.cam.nearClipPlane) = (fov, near);
            game.hud.SetWalking(false, false);
            Kit.DestroyTree(body.t.gameObject);
            Kit.DestroyTree(rest);
            game.ShowLevel(Level);
            game.rig.LookAt(At, 16, Yaw, 40);
            game.rig.Switch(false);
        }

        static void Hold(bool on)
        {
            if (Deaf) return;
            UnityEngine.Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            UnityEngine.Cursor.visible = !on;
        }

        // ---------- A cada instante ----------

        /// <summary>Falso quando se quer voltar à vista de cima.</summary>
        public bool Tick(float dt)
        {
            dt = Mathf.Min(dt, 0.1f);
            if (Reading)
            {
                // Fecharam-se os Detalhes, com o X ou com o Esc: volta-se a andar.
                var kb = Keyboard.current;
                if (!Deaf && !game.hud.PageOpen && kb != null && (kb.escapeKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)) game.hud.ShowCard(null);
                if (++waited > 2 && !game.hud.AboutOpen) Start();
            }
            else if (!Deaf && !Listen(dt)) return false;
            else if (Deaf) Move(forced ?? default, dt);
            else if (Reading) return true;
            // Com a página do controlo aberta, a câmara é dela.
            if (game.hud.PageOpen) return true;
            Look(dt);
            See();
            return true;
        }

        bool Listen(float dt)
        {
            var (kb, mouse) = (Keyboard.current, Mouse.current);
            var c = new Controls();
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.vKey.wasPressedThisFrame) return false;
                if (kb.eKey.wasPressedThisFrame && Read()) return true;
                if (kb.pageUpKey.wasPressedThisFrame) Climb(1);
                if (kb.pageDownKey.wasPressedThisFrame) Climb(-1);
                c.go.y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1 : 0) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1 : 0);
                c.go.x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1 : 0) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1 : 0);
                c.run = kb.shiftKey.isPressed;
                c.crouch = kb.ctrlKey.isPressed;
            }
            if (Application.isFocused && UnityEngine.Cursor.lockState != CursorLockMode.Locked) { Hold(true); settle = 3; }
            // Os primeiros movimentos depois de prender o rato são o salto dele para o meio do ecrã.
            if (settle > 0) settle--;
            else if (mouse != null && Application.isFocused) Turn(mouse.delta.ReadValue() * 0.1f);
            Move(c, dt);
            return true;
        }

        public void Turn(Vector2 by)
        {
            Yaw = Mathf.Repeat(Yaw + by.x, 360);
            Pitch = Mathf.Clamp(Pitch - by.y, -80, 80);
        }

        /// <summary>Abre os Detalhes do que está à frente. Falso se não os tem.</summary>
        public bool Read()
        {
            // O botão carrega-se logo.
            if (Ahead is SenseBox { sense: { kind: SenseKind.Botão } } button) { button.sense.Press(); return true; }
            if (Ahead is not (Machine or Inspector or Checker or Sorter)) return false;
            Reading = true;
            waited = 0;
            speed = default;
            Hold(false);
            game.hud.SetWalking(true, true);
            game.hud.ShowCard(Ahead);
            return true;
        }

        /// <summary>Muda de nível. Não há escadas: aparece-se no sítio livre mais perto.</summary>
        public bool Climb(int by)
        {
            int to = Level + by;
            if (to < 0 || to >= FactoryGrid.Levels) { game.hud.Toast(by > 0 ? "Não há mais nenhum nível por cima." : "Já estás no rés do chão.", true); return false; }
            Level = to;
            speed = default;
            game.ShowLevel(to);
            At = Free(At);
            game.hud.Toast(to == 0 ? "Rés do chão." : $"Nível {to + 1}.", false);
            return true;
        }

        /// <summary>Para os ensaios.</summary>
        internal void Put(Vector3 p, float yaw, float pitch = 8) { At = new Vector3(p.x, Level * Lift.LevelHeight, p.z); (Yaw, Pitch, speed) = (yaw, pitch, default); }

        // ---------- Andar ----------

        public void Move(Controls c, float dt)
        {
            Around();
            Vector2 want = Vector2.ClampMagnitude(c.go, 1) * (c.crouch ? 1.1f : c.run ? 4.6f : 2.2f);
            speed = Vector2.MoveTowards(speed, want, (want == default ? 16 : 11) * dt);
            high = Mathf.MoveTowards(high, c.crouch ? Low : Eye, 3 * dt);
            Vector3 by = Quaternion.Euler(0, Yaw, 0) * new Vector3(speed.x, 0, speed.y) * dt, was = At;
            int n = Mathf.Max(1, Mathf.CeilToInt(by.magnitude / 0.08f));
            for (int i = 0; i < n; i++) Slide(by / n);
            stride += (At - was).magnitude;
            Pushed();
        }

        /// <summary>Anda; se houver alguma coisa à frente, escorrega ao longo dela. Quem já estava metido numa coisa pode sair.</summary>
        void Slide(Vector3 by)
        {
            if (by == default) return;
            bool stuck = Blocked(At);
            foreach (var d in new[] { by, new Vector3(by.x, 0, 0), new Vector3(0, 0, by.z) })
                if (d != default && (stuck ? Ground(At + d) : !Blocked(At + d))) { At += d; return; }
        }

        /// <summary>Uma empilhadora que chega a quem está a pé empurra-o para o lado.</summary>
        void Pushed()
        {
            if (Level > 0) return;
            foreach (var f in game.warehouse.trucks)
            {
                var s = f.Body;
                Vector2 d = new Vector2(At.x, At.z) - s.c, v = new Vector2(-s.u.y, s.u.x);
                float x = Vector2.Dot(d, s.u), z = Vector2.Dot(d, v), ox = s.h.x + Radius - Mathf.Abs(x), oz = s.h.y + Radius - Mathf.Abs(z);
                if (ox <= 0 || oz <= 0) continue;
                Vector2 a = s.u * ((x < 0 ? -1 : 1) * ox), b = v * ((z < 0 ? -1 : 1) * oz);
                if (ox > oz) (a, b) = (b, a);
                foreach (var o in new[] { a, b, -b.normalized * (b.magnitude + 0.5f) })
                {
                    Vector3 p = At + new Vector3(o.x, 0, o.y) * 1.001f;
                    if (Fixed(p)) continue;
                    At = p;
                    break;
                }
            }
        }

        void Look(float dt)
        {
            var cam = game.rig.cam;
            // De dentro vê-se tudo, incluindo o teto e os níveis de cima.
            cam.cullingMask = Overhead.Seen(~(1 << FloorMirror.Daylight));
            Storey.Show(-1);
            float bob = Mathf.Sin(stride * Mathf.PI * 2 / 0.75f) * 0.012f * Mathf.Clamp01(speed.magnitude / 2);
            cam.transform.SetPositionAndRotation(At + Vector3.up * (high + bob), Quaternion.Euler(Pitch, Yaw, 0));
            (cam.fieldOfView, cam.nearClipPlane) = (Fov, Near);
            body.Tick(At, Yaw, speed, high, Pitch, dt);
        }

        // ---------- O que se tem à frente ----------

        static float High(Entity e) => e is Belt or Bin or Turner or Crossover { Spans: false } ? 0.85f : e is Feeder ? 1.4f : e is SenseBox ? 1.5f : e is Skip ? 1.2f : e is Crossover x ? 0.65f + x.decks * FactoryGrid.DeckHeight : 2.3f;

        /// <summary>Segue o olhar até à primeira coisa em que ele bate.</summary>
        void See()
        {
            Vector3 eye = At + Vector3.up * high, way = Quaternion.Euler(Pitch, Yaw, 0) * Vector3.forward;
            Entity found = null;
            Forklift truck = null;
            for (float d = 0.1f; d < Sight && found == null && truck == null; d += 0.05f)
            {
                Vector3 p = eye + way * d;
                float y = p.y - At.y;
                if (y < 0 || y > 2.4f) break;
                if (game.grid[CellAt(p)] is Entity e && !e.removed && y < High(e)) found = e;
                else if (Level == 0) foreach (var f in game.warehouse.trucks) if (f.Body.Has(new Vector2(p.x, p.z)) && y < 2.1f) { truck = f; break; }
            }
            (Ahead, AheadTruck) = (found, truck);
            game.hud.LookingAt(found, truck);
        }

        Vector2Int CellAt(Vector3 p) => FactoryGrid.On(Level, new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.z)));

        // ---------- Em que se bate ----------

        /// <summary>O pátio, até onde se pode andar cá fora.</summary>
        static bool Outside(Vector2Int c) => c.y < FactoryGrid.StoreSouth && c.y >= -11 && c.x >= Yard.X - 7 && c.x <= Yard.X + 9;

        /// <summary>Paredes do rés do chão, feitas outra vez quando a fábrica muda.</summary>
        void Around()
        {
            if (built == game.grid.Version) return;
            built = game.grid.Version;
            walls.Clear();
            var b = FactoryGrid.Bounds(0);
            var s = FactoryGrid.StoreBounds;
            ForkliftFloor.Walls(game.warehouse, Rect.MinMaxRect(s.xMin - 3, -12.4f, Mathf.Max(b.xMax, s.xMax) + 3, Mathf.Max(b.yMax, s.yMax) + 3), walls);
        }

        /// <summary>Há chão aqui?</summary>
        bool Ground(Vector3 p)
        {
            var c = CellAt(p);
            return Level > 0 ? FactoryGrid.Inside(c) : game.warehouse.Floor(c) || Outside(c);
        }

        static bool Touches(Vector3 p, Vector2 c, float half)
        {
            float x = Mathf.Max(0, Mathf.Abs(p.x - c.x) - half), z = Mathf.Max(0, Mathf.Abs(p.z - c.y) - half);
            return x * x + z * z < Radius * Radius;
        }

        /// <summary>Paredes, máquinas, tapetes e estantes, e o fim do chão.</summary>
        bool Fixed(Vector3 p)
        {
            var at = CellAt(p);
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    var c = at + new Vector2Int(x, z);
                    var flat = new Vector2(c.x, FactoryGrid.Z(c));
                    if ((game.grid[c] is Entity e && !e.removed || game.grid.Over(c) != null || game.grid.Covered(c) && game.grid[FactoryGrid.Up(c, 1)] != null) && Touches(p, flat, 0.47f)) return true;
                    if (!Ground(new Vector3(flat.x, 0, flat.y)) && Touches(p, flat, 0.5f)) return true;
                }
            if (Level > 0) return false;
            var q = new Vector2(p.x, p.z);
            foreach (var w in walls) if (w.Has(q, Radius)) return true;
            return false;
        }

        public bool Blocked(Vector3 p)
        {
            if (Fixed(p)) return true;
            if (Level > 0) return false;
            var q = new Vector2(p.x, p.z);
            foreach (var f in game.warehouse.trucks) if (f.Body.Has(q, Radius)) return true;
            var yard = game.warehouse.yard;
            for (int i = 0; i < Yard.Bays && p.z < FactoryGrid.StoreSouth; i++)
                if (yard.LoadAt(i) is RawLoad l && Mathf.Abs(yard.BayWorld(i).x - p.x) < l.Length / 2 + Radius && Mathf.Abs(yard.BayWorld(i).z - p.z) < l.Width / 2 + Radius) return true;
            return false;
        }

        /// <summary>O sítio livre mais perto, neste nível.</summary>
        public Vector3 Free(Vector3 p)
        {
            var b = FactoryGrid.Bounds(Level);
            (p.x, p.y, p.z) = (Mathf.Clamp(p.x, Mathf.Min(b.xMin, Level == 0 ? FactoryGrid.StoreBounds.xMin : 99), b.xMax - 1), Level * Lift.LevelHeight, Mathf.Clamp(p.z, b.yMin, b.yMax - 1));
            for (float far = 0; far < 60; far += 0.25f)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(far * 2 * Mathf.PI / 0.4f));
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2 / n;
                    Vector3 q = p + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * far;
                    if (Ground(q) && !Outside(CellAt(q)) && !Blocked(q)) return q;
                }
            }
            return p;
        }

        internal float Missed => body.Missed;
    }
}
