using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Andar a pé pela zona de testes, com os olhos à altura de uma pessoa: W A S D e rato, sem atravessar máquinas, estantes
    /// nem empilhadoras. Ao pé de uma empilhadora, E entra nela; ao sair volta-se a estar a pé ao lado dela.
    /// </summary>
    public sealed class WalkBench
    {
        public const float Radius = 0.25f, Tall = 1.75f;
        const float Eye = 1.66f, Low = 0.95f, Fov = 62, Near = 0.04f, Cell = 0.1f, Step = 0.25f, Arm = 1.1f;

        public struct Controls { public Vector2 go; public bool run, crouch; }

        readonly Game game;
        readonly Transform stage;
        readonly DriveBench drive;
        readonly ForkliftYard yard;
        readonly List<Transform> still;
        readonly Transform other;
        readonly System.Action<bool> quiet;
        readonly int first, last;
        readonly float fov, near;

        /// <summary>Anda-se a pé, ou numa empilhadora em que se entrou a pé.</summary>
        public bool On { get; private set; }
        public bool Riding { get; private set; }
        public Vector3 At { get; private set; }
        public float Yaw { get; private set; }
        /// <summary>Empilhadora onde se pode entrar dali, ou -1.</summary>
        public int Beside { get; private set; } = -1;
        /// <summary>Comandos postos por um ensaio, em vez do teclado.</summary>
        public Controls? forced;

        /// <summary>Braços e pernas de quem anda.</summary>
        public readonly WalkBody body;
        float pitch, high = Eye, stride;
        Vector2 speed;
        int settle;
        bool[] taken;
        int nx, nz;
        VisualElement help, dot;
        Label prompt;

        /// <param name="still">Máquinas paradas. Conta a forma delas, e não a caixa à volta, para se poder passar entre elas.</param>
        /// <param name="other">A empilhadora da estação de entrada, que anda por sua conta.</param>
        /// <param name="first">Das paredes do pátio, as que contam aqui: as primeiras são as caixas das máquinas.</param>
        public WalkBench(Game game, Transform stage, DriveBench drive, List<Transform> still, Transform other, int first, int last, System.Action<bool> quiet)
        {
            (this.game, this.stage, this.drive, this.still, this.other, this.first, this.last, this.quiet) = (game, stage, drive, still, other, first, last, quiet);
            yard = drive.yard;
            (fov, near) = (game.rig.cam.fieldOfView, game.rig.cam.nearClipPlane);
            body = new WalkBody(stage);
        }

        // ---------- Interface ----------

        public void BuildUi(VisualElement ui)
        {
            help = Ui.Box("panel");
            help.style.position = Position.Absolute;
            (help.style.left, help.style.top, help.style.width) = (18, 18, 250);
            (help.style.paddingLeft, help.style.paddingRight, help.style.paddingTop, help.style.paddingBottom) = (15, 15, 10, 12);
            help.Add(Ui.Text("W A S D: andar\nRato: olhar\nShift: correr\nCtrl: baixar\nE: entrar na empilhadora\nEsc: voltar aos menus", "muted", "wrap"));
            help.pickingMode = PickingMode.Ignore;
            ui.Add(help);
            dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.style.position = Position.Absolute;
            (dot.style.left, dot.style.top, dot.style.width, dot.style.height) = (Length.Percent(50), Length.Percent(50), 6, 6);
            dot.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            dot.style.backgroundColor = new Color(1, 1, 1, 0.75f);
            (dot.style.borderTopLeftRadius, dot.style.borderTopRightRadius, dot.style.borderBottomLeftRadius, dot.style.borderBottomRightRadius) = (3, 3, 3, 3);
            ui.Add(dot);
            prompt = Ui.Text("", "sr-tag");
            prompt.pickingMode = PickingMode.Ignore;
            (prompt.style.left, prompt.style.top) = (Length.Percent(50), Length.Percent(58));
            prompt.style.translate = new Translate(Length.Percent(-50), 0);
            ui.Add(prompt);
            Hud(false);
        }

        void Hud(bool on)
        {
            help.style.display = dot.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) prompt.style.display = DisplayStyle.None;
        }

        static readonly bool Deaf = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.StartsWith("-ensaio"));

        static void Grip(bool on)
        {
            if (Deaf) return;
            UnityEngine.Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            UnityEngine.Cursor.visible = !on;
        }

        // ---------- Começar e acabar ----------

        /// <summary>Começa a pé no sítio livre mais perto de onde se estava a olhar.</summary>
        public void Enter()
        {
            if (On) return;
            if (drive.Seated) drive.Leave();
            taken ??= Solid();
            Yaw = game.rig.cam.transform.eulerAngles.y;
            At = Free(game.rig.Seen.pivot - stage.position);
            On = true;
            Riding = false;
            Stand();
        }

        void Stand()
        {
            (speed, pitch, high, settle) = (default, 6, Eye, 3);
            quiet(true);
            drive.Bar(false);
            // De dentro vê-se o teto, que de cima taparia tudo.
            game.rig.cam.cullingMask |= 1 << FloorMirror.Ceiling;
            Hud(true);
            Grip(true);
            body.Show(true);
            Look(0);
        }

        public void Leave()
        {
            if (!On) return;
            On = false;
            body.Show(false);
            if (Riding && drive.Seated) drive.Leave();
            Riding = false;
            Beside = -1;
            yard.person = null;
            game.rig.cam.cullingMask &= ~(1 << FloorMirror.Ceiling);
            (game.rig.cam.fieldOfView, game.rig.cam.nearClipPlane) = (fov, near);
            Hud(false);
            Grip(false);
            drive.Forget();
            drive.Bar(true);
            quiet(false);
            game.rig.ShowFrom(stage.position + At + Vector3.up * 1.1f, 6.5f, Yaw, 20);
        }

        /// <summary>Passa a conduzir a empilhadora que está ao lado.</summary>
        public void Ride()
        {
            if (!On || Riding || Beside < 0) return;
            Riding = true;
            body.Show(false);
            yard.person = null;
            Hud(false);
            Grip(false);
            game.rig.cam.fieldOfView = fov;
            drive.Enter(Beside);
        }

        void Down()
        {
            var d = drive.Truck;
            Riding = false;
            Yaw = d.yaw;
            Vector3 best = default;
            float least = float.MaxValue, half = d.model.spec.half + Radius + 0.2f, seat = d.model.spec.eye.z;
            // Sai pela esquerda, se houver espaço; senão pelo outro lado ou por trás.
            foreach (var side in new[] { new Vector3(-half, 0, seat), new Vector3(half, 0, seat), new Vector3(0, 0, d.model.spec.rear - Radius - 0.2f) })
            {
                Vector3 want = d.at + Quaternion.Euler(0, d.yaw, 0) * side, p = Free(want);
                float far = (p - want).magnitude;
                if (far < least - 0.05f) (least, best) = (far, p);
            }
            At = best;
            Stand();
        }

        // ---------- A cada instante ----------

        /// <summary>Corre depois das empilhadoras. Devolve se a câmara é desta vista.</summary>
        public void Tick(float dt)
        {
            if (!On) return;
            if (Riding)
            {
                if (drive.Seated) return;
                // Saiu da empilhadora: o Esc que a deixou não conta também para os menus.
                Down();
            }
            else if (!Deaf && !Listen()) return;
            if (Deaf) Move(forced ?? default, dt);
            yard.person = At;
            Look(Deaf ? dt : Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            Near1();
        }

        bool Listen()
        {
            var (kb, mouse) = (Keyboard.current, Mouse.current);
            var c = new Controls();
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame) { Leave(); return false; }
                if (kb.eKey.wasPressedThisFrame && Beside >= 0) { Ride(); return false; }
                c.go.y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1 : 0) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1 : 0);
                c.go.x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1 : 0) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1 : 0);
                c.run = kb.shiftKey.isPressed;
                c.crouch = kb.ctrlKey.isPressed;
            }
            if (Application.isFocused && UnityEngine.Cursor.lockState != CursorLockMode.Locked) { Grip(true); settle = 3; }
            // Os primeiros movimentos depois de prender o rato são o salto dele para o meio do ecrã.
            if (settle > 0) settle--;
            else if (mouse != null && Application.isFocused) Turn(mouse.delta.ReadValue() * 0.1f);
            Move(c, Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            return true;
        }

        /// <summary>Para os ensaios.</summary>
        public void Put(Vector3 p) => At = p;

        public void Turn(Vector2 by)
        {
            Yaw = Mathf.Repeat(Yaw + by.x, 360);
            pitch = Mathf.Clamp(pitch - by.y, -80, 80);
        }

        public void Move(Controls c, float dt)
        {
            float top = c.crouch ? 1.1f : c.run ? 4.6f : 2.2f;
            Vector2 want = Vector2.ClampMagnitude(c.go, 1) * top;
            speed = Vector2.MoveTowards(speed, want, (want == default ? 16 : 11) * dt);
            high = Mathf.MoveTowards(high, c.crouch ? Low : Eye, 3 * dt);
            Vector3 by = Quaternion.Euler(0, Yaw, 0) * new Vector3(speed.x, 0, speed.y) * dt;
            int n = Mathf.Max(1, Mathf.CeilToInt(by.magnitude / 0.08f));
            Vector3 was = At;
            for (int i = 0; i < n; i++) Slide(by / n);
            stride += (At - was).magnitude;
            Pushed();
        }

        /// <summary>Anda; se houver alguma coisa à frente, escorrega ao longo dela.</summary>
        void Slide(Vector3 by)
        {
            if (by == default) return;
            bool stuck = Blocked(At);
            foreach (var d in new[] { by, new Vector3(by.x, 0, 0), new Vector3(0, 0, by.z) })
                if (d != default && (stuck && Inside(At + d) || !Blocked(At + d))) { At += d; return; }
        }

        /// <summary>O que anda e chega a quem está a pé empurra-o para o lado.</summary>
        void Pushed()
        {
            foreach (var s in Moving())
            {
                if (s.y0 > Tall || s.y1 < Step) continue;
                Vector2 d = new Vector2(At.x, At.z) - s.c, v = new Vector2(-s.u.y, s.u.x);
                float x = Vector2.Dot(d, s.u), z = Vector2.Dot(d, v), ox = s.h.x + Radius - Mathf.Abs(x), oz = s.h.y + Radius - Mathf.Abs(z);
                if (ox <= 0 || oz <= 0) continue;
                Vector2 a = s.u * (Mathf.Sign(x) * ox), b = v * (Mathf.Sign(z) * oz);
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
            // Um balanço muito pequeno, para se sentir que se anda.
            float bob = Mathf.Sin(stride * Mathf.PI * 2 / 0.75f) * 0.012f * Mathf.Clamp01(speed.magnitude / 2);
            cam.transform.SetPositionAndRotation(stage.position + At + Vector3.up * (high + bob), Quaternion.Euler(pitch, Yaw, 0));
            (cam.fieldOfView, cam.nearClipPlane) = (Fov, Near);
            body.Tick(At, Yaw, speed, high, pitch, dt);
        }

        /// <summary>Procura uma empilhadora ao alcance e à frente.</summary>
        void Near1()
        {
            Beside = -1;
            float least = Arm;
            Vector3 way = Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
            for (int i = 0; i < yard.trucks.Count; i++)
            {
                var d = yard.trucks[i];
                // O meio dela fica entre o eixo da frente e a traseira.
                Vector3 to = d.at + Quaternion.Euler(0, d.yaw, 0) * new Vector3(0, 0, d.model.spec.rear / 2) - At;
                if (Vector3.Dot(to.normalized, way) < 0.35f) continue;
                foreach (var s in d.Now)
                {
                    float far = Far(s, At);
                    if (s.y0 < Tall && far < least) (least, Beside) = (far, i);
                }
            }
            prompt.style.display = Beside < 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (Beside < 0) return;
            string say = $"E: conduzir a {yard.trucks[Beside].model.spec.name}";
            if (prompt.text != say) prompt.text = say;
        }

        static float Far(in ForkliftYard.Slab s, Vector3 p)
        {
            Vector2 d = new Vector2(p.x, p.z) - s.c;
            float x = Mathf.Max(0, Mathf.Abs(Vector2.Dot(d, s.u)) - s.h.x), z = Mathf.Max(0, Mathf.Abs(Vector2.Dot(d, new Vector2(-s.u.y, s.u.x))) - s.h.y);
            return Mathf.Sqrt(x * x + z * z);
        }

        // ---------- Em que se bate ----------

        static bool Stops(in ForkliftYard.Slab s, Vector3 p) => s.y0 < Tall && s.y1 > Step && Far(s, p) < Radius;

        bool Inside(Vector3 p)
        {
            var r = yard.room;
            const float e = Radius + 0.32f;
            return p.x > r.xMin + e && p.x < r.xMax - e && p.z > r.yMin + e && p.z < r.yMax - e;
        }

        /// <summary>Paredes, máquinas e estantes.</summary>
        bool Fixed(Vector3 p)
        {
            if (!Inside(p)) return true;
            int x0 = (int)((p.x - Radius - yard.room.xMin) / Cell), x1 = (int)((p.x + Radius - yard.room.xMin) / Cell);
            int z0 = (int)((p.z - Radius - yard.room.yMin) / Cell), z1 = (int)((p.z + Radius - yard.room.yMin) / Cell);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    if (!taken[z * nx + x]) continue;
                    float dx = yard.room.xMin + (x + 0.5f) * Cell - p.x, dz = yard.room.yMin + (z + 0.5f) * Cell - p.z;
                    if (dx * dx + dz * dz < Radius * Radius) return true;
                }
            for (int i = first; i < last; i++) if (Stops(yard.walls[i], p)) return true;
            return false;
        }

        /// <summary>As empilhadoras.</summary>
        IEnumerable<ForkliftYard.Slab> Moving()
        {
            foreach (var d in yard.trucks) foreach (var s in d.Now) yield return s;
            if (!other.gameObject.activeInHierarchy) yield break;
            Vector3 p = other.localPosition;
            float yaw = other.localEulerAngles.y;
            yield return new ForkliftYard.Slab(new Vector2(p.x, p.z), new Vector2(0.45f, 0.75f), yaw, 0, 2);
        }

        public bool Blocked(Vector3 p)
        {
            if (Fixed(p)) return true;
            foreach (var l in yard.loads) if (l.by == null && (l.at - p).sqrMagnitude < 9 && Stops(l.Slab(), p)) return true;
            foreach (var s in Moving()) if (Stops(s, p)) return true;
            return false;
        }

        /// <summary>O sítio livre mais perto.</summary>
        public Vector3 Free(Vector3 p)
        {
            p.y = 0;
            var r = yard.room;
            (p.x, p.z) = (Mathf.Clamp(p.x, r.xMin + 0.7f, r.xMax - 0.7f), Mathf.Clamp(p.z, r.yMin + 0.7f, r.yMax - 0.7f));
            for (float far = 0; far < 20; far += 0.2f)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(far * 2 * Mathf.PI / 0.3f));
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2 / n;
                    Vector3 q = p + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * far;
                    if (!Blocked(q)) return q;
                }
            }
            return p;
        }

        /// <summary>Quadrados do chão com máquina por cima, à altura de uma pessoa, vistos triângulo a triângulo.</summary>
        bool[] Solid()
        {
            var room = yard.room;
            (nx, nz) = (Mathf.CeilToInt(room.width / Cell), Mathf.CeilToInt(room.height / Cell));
            var all = new bool[nx * nz];
            void Mark(Vector3 p)
            {
                if (p.y < Step || p.y > Tall) return;
                int x = (int)((p.x - room.xMin) / Cell), z = (int)((p.z - room.yMin) / Cell);
                if (x >= 0 && z >= 0 && x < nx && z < nz) all[z * nx + x] = true;
            }
            foreach (var s in still)
                foreach (var f in s.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh = f.sharedMesh;
                    if (!mesh || !mesh.isReadable) continue;
                    var m = stage.worldToLocalMatrix * f.transform.localToWorldMatrix;
                    var v = mesh.vertices;
                    for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
                    var t = mesh.triangles;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = v[t[i]], b = v[t[i + 1]] - a, c = v[t[i + 2]] - a;
                        int nb = Mathf.CeilToInt(b.magnitude / (Cell * 0.8f)), nc = Mathf.CeilToInt(c.magnitude / (Cell * 0.8f)), n = Mathf.Clamp(Mathf.Max(nb, nc), 1, 200);
                        for (int p = 0; p <= n; p++) for (int q = 0; q <= n - p; q++) Mark(a + b * ((float)p / n) + c * ((float)q / n));
                    }
                }
            return all;
        }
    }
}
