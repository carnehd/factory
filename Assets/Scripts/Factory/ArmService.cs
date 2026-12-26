using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Kind = Factory.RealService.Kind;
using State = Factory.RealService.State;
using Target = Factory.RealService.Target;

namespace Factory
{
    /// <summary>
    /// Manutenção à mão do braço de uma máquina, no sítio dela. A máquina acaba a peça que tem, o braço vai para a posição de manutenção, e
    /// aparece ao lado um carrinho com as peças novas. O botão esquerdo desaperta, puxa e troca; fora das peças roda a vista, como o direito.
    /// O resto da fábrica continua a trabalhar, e o que está à volta fica transparente.
    /// </summary>
    public sealed class ArmService
    {
        public enum View { Braço, Ombro, Motor, Punho, Carrinho }

        readonly Game game;
        public readonly Machine machine;
        public readonly RealService model;
        readonly CameraRig rig;
        readonly GameObject ring, ringNo;
        readonly float near;

        /// <summary>yaw conta a partir da frente da máquina.</summary>
        struct Eye { public Vector3 pivot; public float dist, yaw, pitch; }
        Eye want, now;
        public View Now { get; private set; }
        Target held, over;
        bool turning, leaving;
        /// <summary>O caminho do braço até à posição de manutenção.</summary>
        float going;
        const float GoTime = 0.9f;
        public bool Ready => going >= 1;
        public Target Over => over;

        /// <summary>Só nos ensaios: aquilo em que se está a carregar, e um rato a fingir.</summary>
        internal Target forced;
        internal Mouse fake;
        static readonly bool Deaf = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a.StartsWith("-ensaio") || a == "-autotest");

        /// <summary>Peças trocadas nesta vez, zonas que já se abriram, e o que se pagou.</summary>
        public readonly bool[] done = new bool[RealService.Zones], seen = new bool[RealService.Zones];
        public int Paid { get; private set; }

        float Turned => machine.rot * 90;
        /// <summary>Onde fica o carrinho, a contar do pé do braço.</summary>
        internal Vector3 bench;

        public ArmService(Game game, Machine m)
        {
            (this.game, machine, rig) = (game, m, game.rig);
            m.Serving = true;
            m.Core.Settle();
            m.Core.Arm.Mark();
            model = RealService.Game;
            bench = Beside(out var cell);
            Clear(cell);
            near = rig.cam.nearClipPlane;
            rig.cam.nearClipPlane = 0.03f;
            game.hud.ShowService(this);
            var at = rig.Study(true);
            now = new Eye { pivot = at.pivot, dist = at.dist, yaw = at.yaw - Turned, pitch = at.pitch };
            ring = Ring(Pal.GlowGreen);
            ringNo = Ring(Pal.GlowWarm);
            Look(View.Braço);
        }

        GameObject Ring(int color)
        {
            var k = new Kit().At(Vector3.zero, Quaternion.Euler(0, -90, 0));
            var g = k.Lathe(56, false, (0, 1, color), (0.03f, 1, color), (0.03f, 1.07f, color), (0, 1.07f, color)).Build("Marca", game.world);
            g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.SetActive(false);
            return g;
        }

        // ---------- Espaço à volta ----------

        /// <summary>Escolhe a célula do carrinho: a primeira livre do lado de fora do braço ou, se não há, uma ocupada, que fica transparente.</summary>
        Vector3 Beside(out Vector2Int cell)
        {
            Vector3 foot = machine.Core.Arm.foot;
            Vector2Int side = Dir.Cell(machine.rot + 1 & 3), ahead = Dir.Cell(machine.rot);
            Vector2Int? spare = null;
            Vector3 At(Vector2Int c) => new Vector3(c.x, 0, c.y) - new Vector3(foot.x, 0, foot.z);
            foreach (var c in new[] { new Vector2Int(-2, -1), new Vector2Int(-2, 0), new Vector2Int(-2, 1), new Vector2Int(-1, -1), new Vector2Int(-1, -2) })
            {
                var p = machine.center + side * c.x + ahead * c.y;
                // Nas máquinas de juntar, a célula de fora também é da máquina.
                if (!FactoryGrid.Inside(p) || machine.cells.Contains(p)) continue;
                spare ??= c;
                if (game.grid[p] != null) continue;
                cell = p;
                return At(c);
            }
            var q = spare ?? new Vector2Int(-2, 0);
            cell = machine.center + side * q.x + ahead * q.y;
            return At(q);
        }

        readonly List<(Renderer r, Material[] was)> faded = new List<(Renderer, Material[])>();
        static readonly Color Mist = new Color(0.62f, 0.72f, 0.8f, 0.09f);

        /// <summary>Põe transparente o que tapa a vista ou fica dentro do carrinho.</summary>
        void Clear(Vector2Int cart)
        {
            var arm = machine.cells[machine.cells.Count > 1 ? 1 : 0];
            foreach (var e in game.grid.entities)
            {
                if (e == machine || !e.go) continue;
                bool hide = false;
                foreach (var c in e.cells)
                {
                    if (FactoryGrid.Level(c) != FactoryGrid.Level(arm)) continue;
                    var d = c - arm;
                    hide |= c == cart || !(e is Belt or Turner or Bin) && Mathf.Abs(d.x) <= 2 && Mathf.Abs(d.y) <= 2;
                }
                if (hide) Fade(e.go);
            }
            // A peça que está na mesa desta máquina tapa o motor.
            foreach (var i in machine.Core.Inside) if (i.t) Fade(i.t.gameObject);
        }

        void Fade(GameObject go)
        {
            var mist = Mats.Ghost(Mist);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var was = r.sharedMaterials;
                faded.Add((r, was));
                r.sharedMaterials = System.Array.ConvertAll(was, _ => mist);
            }
        }

        internal int Faded => faded.Count;

        // ---------- Sair ----------

        /// <summary>Monta o que falta e sai.</summary>
        public void Close() => leaving = true;
        public bool Closing => leaving;

        /// <summary>Volta tudo ao que era. Só o jogo o chama.</summary>
        internal void Leave()
        {
            model.Leave();
            // O que entretanto mudou de cor, como a tinta de um tubo, fica com a cor nova.
            var mist = Mats.Ghost(Mist);
            foreach (var (r, was) in faded)
            {
                if (!r) continue;
                var cur = r.sharedMaterials;
                for (int i = 0; i < cur.Length && i < was.Length; i++) if (cur[i] == mist) cur[i] = was[i];
                r.sharedMaterials = cur;
            }
            faded.Clear();
            Kit.DestroyTree(ring);
            Kit.DestroyTree(ringNo);
            rig.cam.nearClipPlane = near;
            rig.Study(false);
            machine.Serving = false;
            if (!machine.removed) machine.Core.Unpark();
            game.hud.ShowService(null);
            if (!machine.removed) game.hud.ShowCard(machine);
        }

        // ---------- Trocar ----------

        string Deny(int z)
        {
            if (done[z]) return z == RealService.Wrist ? "Já foi trocada." : "Já foi trocado.";
            if (Balance.WearState(machine.wear[z]) == 0) return z == RealService.Wrist ? "A que está no braço ainda está boa." : "O que está no braço ainda está bom.";
            return game.Money < Balance.HandPrice[z] ? game.Short(Balance.HandPrice[z]) : null;
        }

        void Changed(int z)
        {
            game.PayParts(Balance.HandPrice[z]);
            Paid += Balance.HandPrice[z];
            machine.wear[z] = 0;
            done[z] = true;
        }

        void Open()
        {
            model.Enter(machine.Core.Arm, machine.Core.root.transform, bench, z => Balance.WearState(machine.wear[z]) > 0);
            (model.deny, model.price, model.changed) = (Deny, z => Ui.Euro(Balance.HandPrice[z]), Changed);
            foreach (var g in new[] { ring, ringNo })
            {
                g.transform.SetParent(model.t, false);
                g.layer = model.t.gameObject.layer;
            }
        }

        // ---------- Ver ----------

        public void Look(View v)
        {
            Now = v;
            // Antes de o modelo entrar, conta-se a partir do pé do braço.
            Vector3 foot = machine.Core.Arm.foot;
            Vector3 P(Vector3 p) => machine.Core.root.transform.TransformPoint(foot + p);
            want = v switch
            {
                View.Ombro => new Eye { pivot = model.Centre(RealService.Shoulder), dist = 0.74f, yaw = 117, pitch = 13 },
                View.Motor => new Eye { pivot = model.Centre(RealService.Motor), dist = 0.86f, yaw = 237, pitch = 14 },
                View.Punho => new Eye { pivot = model.Centre(RealService.Wrist), dist = 0.42f, yaw = 112, pitch = 9 },
                View.Carrinho => new Eye { pivot = P(bench + Vector3.up * (RealService.MatTop + 0.02f)), dist = 1.5f, yaw = 92, pitch = 40 },
                _ => new Eye { pivot = P(new Vector3(bench.x * 0.35f, 0.75f, -0.08f)), dist = 3.9f, yaw = 104, pitch = 17 }
            };
        }

        int undone, tight;
        /// <summary>O motor tapa uma ou duas das porcas dele: acabadas as que se veem, a vista passa para o outro lado.</summary>
        void Round()
        {
            if (model.Undone == undone && model.Done == tight) return;
            bool off = model.Undone != undone;
            (undone, tight) = (model.Undone, model.Done);
            if (Now != View.Motor || model.Auto || model.Where(RealService.Motor) != State.On) return;
            bool left = false;
            for (int i = RealService.Motor * RealService.Studs; i < (RealService.Motor + 1) * RealService.Studs; i++)
            {
                if (off ? model.NutAt(i) != State.On : model.NutAt(i) == State.On && model.Loose(i) <= 0) continue;
                if (model.Seen(i, rig.cam.transform.position)) return;
                left = true;
            }
            if (left) want.yaw = 540 - want.yaw;
        }

        // ---------- A cada instante ----------

        /// <param name="blocked">O rato está por cima de um painel.</param>
        /// <returns>Falso quando acabou, e o jogo volta à vista de cima.</returns>
        public bool Tick(float dt, bool blocked)
        {
            if (machine.removed) return false;
            if (going < 1)
            {
                going = Mathf.Min(1, going + dt / GoTime);
                machine.Core.Park(Mathf.SmoothStep(0, 1, going));
                if (going >= 1) Open();
            }
            else
            {
                if (fake == null && (Deaf || forced.kind != Kind.None)) { Work(dt, forced); Show(forced); }
                else Hands(fake ?? Mouse.current, dt, blocked);
                for (int z = 0; z < seen.Length; z++) seen[z] |= model.Where(z) == State.Away;
                Round();
            }
            if (Keyboard.current != null && !Deaf && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
            float k = 1 - Mathf.Exp(-7 * dt);
            now.pivot = Vector3.Lerp(now.pivot, want.pivot, k);
            now.dist = Mathf.Lerp(now.dist, want.dist, k);
            now.yaw = Mathf.LerpAngle(now.yaw, want.yaw, k);
            now.pitch = Mathf.Lerp(now.pitch, want.pitch, k);
            // O painel está à esquerda: o que se quer ver fica um pouco para a direita.
            float yaw = now.yaw + Turned;
            rig.ShowFrom(now.pivot - Quaternion.Euler(0, yaw, 0) * Vector3.right * (now.dist * 0.09f), now.dist, yaw, now.pitch);
            game.hud.TickService();
            if (!leaving) return true;
            if (!Ready) return false;
            if (model.Closed && !model.Swapping) return false;
            if (!model.Auto) model.Run(false);
            return true;
        }

        void Work(float dt, Target hold) => model.Tick(leaving ? dt * 1.6f : dt, leaving ? default : hold);

        void Hands(Mouse mouse, float dt, bool blocked)
        {
            if (mouse == null) { Work(dt, default); return; }
            Vector2 at = mouse.position.ReadValue();
            over = blocked ? default : model.Pick(rig.cam.ScreenPointToRay(at));
            if (mouse.leftButton.wasPressedThisFrame && !blocked) { held = over; turning = over.kind == Kind.None; }
            if (mouse.rightButton.wasPressedThisFrame && !blocked) turning = true;
            if (!mouse.leftButton.isPressed) held = default;
            if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed) turning = false;
            else if (turning)
            {
                var by = mouse.delta.ReadValue();
                want.yaw += by.x * 0.25f;
                want.pitch = Mathf.Clamp(want.pitch - by.y * 0.2f, -8, 80);
            }
            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 20) wheel /= 120;
            if (!blocked && wheel != 0) want.dist = Mathf.Clamp(want.dist * Mathf.Pow(0.87f, Mathf.Clamp(wheel, -4, 4)), 0.24f, 6);
            Work(dt, held);
            var g = held.kind != Kind.None ? held : over;
            Show(g);
            game.hud.ServiceTag(leaving || blocked && held.kind == Kind.None ? "" : model.Hint(g), at);
        }

        /// <summary>Marca uma coisa com um anel: verde se se pode mexer nela, amarelo se ainda não.</summary>
        void Show(Target g)
        {
            over = g;
            bool any = g.kind != Kind.None && !model.Auto && !leaving, free = any && model.Blocked(g) == null;
            ring.SetActive(any && free);
            ringNo.SetActive(any && !free);
            if (!any) return;
            var (at, turn, r) = model.Mark(g);
            var o = (free ? ring : ringNo).transform;
            o.localPosition = at;
            o.localRotation = turn;
            o.localScale = Vector3.one * r;
        }
    }
}
