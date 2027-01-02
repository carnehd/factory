using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Kind = Factory.RealService.Kind;
using State = Factory.RealService.State;
using Target = Factory.RealService.Target;

namespace Factory
{
    /// <summary>
    /// Manutenção do braço na zona de testes: a câmara de perto, o rato que desaperta e puxa, e o painel. Enquanto está
    /// aberta, o botão esquerdo é da ferramenta, e fora das peças roda a vista, como o direito.
    /// </summary>
    public sealed class ServiceBench
    {
        /// <summary>Sítio do braço no pavilhão: chão livre entre a misturadora e as estantes.</summary>
        static readonly Vector3 Spot = new Vector3(6.3f, 0, -8.6f);

        public enum View { Braço, Ombro, Motor, Punho, Bancada }

        public readonly RealService arm;
        readonly CameraRig rig;
        readonly Action shown;
        readonly GameObject ring, ringNo;
        readonly List<Button> buttons = new List<Button>();
        readonly Label[] states = new Label[RealService.Zones];
        VisualElement panel, tag;
        Label tagText;
        Button all, belt;

        const float Glow = 0.85f;
        struct Eye { public Vector3 pivot; public float dist, yaw, pitch; }
        Eye want, now;
        float near;
        /// <summary>Luz de trabalho, que anda com a vista: ilumina o que está dentro e o lado da sombra.</summary>
        readonly Light lamp;
        /// <summary>O que se agarrou com o botão esquerdo, e se o arrasto roda a vista.</summary>
        Target held, over;
        bool turning;

        public bool On { get; private set; }
        public View Now { get; private set; }
        public Target Over => over;
        /// <summary>Nos ensaios, aquilo em que se está a carregar.</summary>
        public Target forced;
        /// <summary>Nos ensaios, um rato a fingir.</summary>
        public Mouse fake;

        public ServiceBench(Transform stage, CameraRig rig, Action shown)
        {
            (this.rig, this.shown) = (rig, shown);
            arm = new RealService(stage);
            arm.t.localPosition = Spot;
            // Virado para a esquerda de quem olha para o fundo do pavilhão, com a bancada à direita.
            arm.t.localRotation = Quaternion.Euler(0, -90, 0);
            lamp = new GameObject("Luz de trabalho").AddComponent<Light>();
            lamp.transform.SetParent(rig.cam.transform, false);
            (lamp.type, lamp.spotAngle, lamp.innerSpotAngle, lamp.range, lamp.shadows) = (LightType.Spot, 62, 20, 9, LightShadows.None);
            lamp.color = new Color(1, 0.97f, 0.92f);
            lamp.enabled = false;
            ring = Ring(Pal.GlowGreen);
            ringNo = Ring(Pal.GlowWarm);
        }

        GameObject Ring(int color)
        {
            var k = new Kit().At(Vector3.zero, Quaternion.Euler(0, -90, 0));
            var g = k.Lathe(56, false, (0, 1, color), (0.03f, 1, color), (0.03f, 1.07f, color), (0, 1.07f, color)).Build("Marca", arm.t);
            g.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.SetActive(false);
            return g;
        }

        // ---------- Entrar, sair e ver ----------

        public void Enter()
        {
            if (!On)
            {
                near = rig.cam.nearClipPlane;
                rig.cam.nearClipPlane = 0.03f;
            }
            On = lamp.enabled = true;
            Look(View.Braço, true);
            shown();
        }

        public void Leave()
        {
            if (!On) return;
            On = lamp.enabled = false;
            rig.cam.nearClipPlane = near;
            held = over = default;
            arm.Stop();
            ring.SetActive(false);
            ringNo.SetActive(false);
            tag.style.display = DisplayStyle.None;
            shown();
        }

        public void Look(View v, bool cut = false)
        {
            Now = v;
            want = v switch
            {
                View.Ombro => new Eye { pivot = arm.Centre(RealService.Shoulder), dist = 0.74f, yaw = 27, pitch = 13 },
                View.Motor => new Eye { pivot = arm.Centre(RealService.Motor), dist = 0.86f, yaw = 147, pitch = 10 },
                View.Punho => new Eye { pivot = arm.Centre(RealService.Wrist), dist = 0.42f, yaw = 22, pitch = 9 },
                View.Bancada => new Eye { pivot = arm.t.TransformPoint(RealService.BenchAt + Vector3.up * (RealService.MatTop + 0.02f)), dist = 1.6f, yaw = 2, pitch = 38 },
                _ => new Eye { pivot = arm.t.TransformPoint(new Vector3(0, 0.82f, -0.36f)), dist = 3.5f, yaw = 14, pitch = 11 }
            };
            if (cut) now = want;
            for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("on", i == (int)v);
            Aim();
        }

        void Aim()
        {
            // O painel tapa a direita do ecrã: o que se quer ver fica um pouco para a esquerda.
            Vector3 aside = Quaternion.Euler(0, now.yaw, 0) * Vector3.right * (now.dist * 0.1f);
            // Mais perto precisa de menos força, para iluminar sempre o mesmo.
            lamp.intensity = Glow * now.dist * now.dist;
            lamp.transform.localPosition = new Vector3(-0.35f, 0.3f, 0) * now.dist;
            lamp.transform.localRotation = Quaternion.LookRotation(new Vector3(0.35f, -0.3f, 1));
            rig.ShowFrom(now.pivot + aside, now.dist, now.yaw, now.pitch);
        }

        int undone, done;
        /// <summary>O motor tapa uma ou duas das porcas dele: acabadas as que se veem, a vista passa para o outro lado.</summary>
        void Round()
        {
            if (arm.Undone == undone && arm.Done == done) return;
            bool off = arm.Undone != undone;
            (undone, done) = (arm.Undone, arm.Done);
            if (!On || Now != View.Motor || arm.Auto || arm.Where(RealService.Motor) != State.On) return;
            bool left = false;
            for (int i = RealService.Motor * RealService.Studs; i < (RealService.Motor + 1) * RealService.Studs; i++)
            {
                if (off ? arm.NutAt(i) != State.On : arm.NutAt(i) == State.On && arm.Loose(i) <= 0) continue;
                if (arm.Seen(i, rig.cam.transform.position)) return;
                left = true;
            }
            if (left) want.yaw = 360 - want.yaw;
        }

        void Turn(Vector2 pixels)
        {
            want.yaw += pixels.x * 0.25f;
            want.pitch = Mathf.Clamp(want.pitch - pixels.y * 0.2f, -12, 80);
        }

        // ---------- A cada instante ----------

        /// <param name="blocked">O rato está por cima de um painel.</param>
        /// <param name="deaf">Num ensaio o rato de quem está ao computador não conta.</param>
        public void Tick(float dt, bool blocked, bool deaf)
        {
            var mouse = fake ?? (deaf ? null : Mouse.current);
            if (!On || mouse == null) { arm.Tick(dt, forced); if (On) Show(forced); }
            else
            {
                Vector2 at = mouse.position.ReadValue();
                over = blocked ? default : arm.Pick(rig.cam.ScreenPointToRay(at));
                if (mouse.leftButton.wasPressedThisFrame && !blocked) { held = over; turning = over.kind == Kind.None; }
                if (mouse.rightButton.wasPressedThisFrame && !blocked) turning = true;
                if (!mouse.leftButton.isPressed) held = default;
                if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed) turning = false;
                else if (turning) Turn(mouse.delta.ReadValue());
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 20) wheel /= 120;
                if (!blocked && wheel != 0) want.dist = Mathf.Clamp(want.dist * Mathf.Pow(0.87f, Mathf.Clamp(wheel, -4, 4)), 0.24f, 6);
                arm.Tick(dt, held);
                Show(held.kind != Kind.None ? held : over);
                Tag(held.kind != Kind.None ? held : over, at, blocked && held.kind == Kind.None);
            }
            Round();
            if (!On) return;
            float k = 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, want.pivot, k);
            now.dist = Mathf.Lerp(now.dist, want.dist, k);
            now.yaw = Mathf.LerpAngle(now.yaw, want.yaw, k);
            now.pitch = Mathf.Lerp(now.pitch, want.pitch, k);
            Aim();
            Write();
        }

        /// <summary>Marca uma coisa com um anel: verde se se pode mexer nela, amarelo se ainda não.</summary>
        public void Show(Target g)
        {
            over = g;
            bool any = g.kind != Kind.None && !arm.Auto, free = any && arm.Blocked(g) == null;
            ring.SetActive(any && free);
            ringNo.SetActive(any && !free);
            if (!any) return;
            var (at, turn, r) = arm.Mark(g);
            var o = (free ? ring : ringNo).transform;
            o.localPosition = at;
            o.localRotation = turn;
            o.localScale = Vector3.one * r;
        }

        /// <summary>A frase ao lado do rato. at é em pontos do ecrã, a contar de baixo.</summary>
        public void Tag(Target g, Vector2 at, bool hide = false)
        {
            string s = hide || arm.Auto ? "" : arm.Hint(g);
            tag.style.display = s == "" ? DisplayStyle.None : DisplayStyle.Flex;
            if (s == "" || tag.panel == null) return;
            tagText.text = s;
            Vector2 p = RuntimePanelUtils.ScreenToPanel(tag.panel, new Vector2(at.x, Screen.height - at.y));
            (tag.style.left, tag.style.top) = (p.x + 20, p.y + 16);
        }

        void Write()
        {
            for (int z = 0; z < RealService.Zones; z++)
            {
                int n = arm.Holding(z);
                states[z].text = arm.Where(z) != State.On ? "na bancada" : n == 0 ? "solta" : n == 4 ? "4 porcas" : n == 1 ? "falta 1 porca" : $"faltam {n} porcas";
            }
            all.text = arm.Auto ? "Parar" : arm.Closed ? "Abrir tudo" : "Montar tudo";
            belt.text = arm.BeltOn == 1 ? "Pôr a correia nova" : "Pôr a correia gasta";
            belt.SetEnabled(arm.Where(RealService.Wrist) == State.Away && !arm.Swapping && !arm.Auto);
        }

        // ---------- Interface ----------

        public void BuildUi(VisualElement ui, Action leave)
        {
            panel = Ui.Box("panel", "paint-panel");
            panel.Add(Ui.Text("Manutenção do braço", "title"));
            panel.Add(Ui.Text("Carrega numa porca e segura até ela sair. Sem porcas, segura na peça para a puxar.", "muted", "wrap"));
            panel.Add(Ui.Text("Ver", "section"));
            VisualElement row = null;
            foreach (View v in Enum.GetValues(typeof(View)))
            {
                if ((int)v % 3 == 0) panel.Add(row = Ui.Box("row", "segment", "tight"));
                var b = Ui.Button(v.ToString(), () => Look(v), "small");
                buttons.Add(b);
                row.Add(b);
            }
            panel.Add(Ui.Text("Peças", "section"));
            for (int z = 0; z < RealService.Zones; z++)
            {
                panel.Add(row = Ui.Box("row", "between"));
                row.style.minHeight = 26;
                row.Add(Ui.Text(RealService.Names[z]));
                row.Add(states[z] = Ui.Text("", "muted"));
            }
            panel.Add(all = Ui.Button("Abrir tudo", () => { if (arm.Auto) arm.Stop(); else arm.Run(arm.Closed); }, "small", "primary"));
            panel.Add(belt = Ui.Button("", () => { Look(View.Punho); arm.Press(new Target(Kind.Belt, arm.BeltOn)); }, "small"));
            var help = Ui.Text("O rato fora das peças roda a vista. A roda aproxima.", "muted", "wrap");
            help.style.marginTop = 8;
            panel.Add(help);
            var back = Ui.Button("Voltar ao mapa", leave, "small");
            back.style.marginTop = 8;
            panel.Add(back);
            ui.Add(panel);

            tag = Ui.Box("panel");
            tag.pickingMode = PickingMode.Ignore;
            tag.style.position = Position.Absolute;
            (tag.style.paddingLeft, tag.style.paddingRight, tag.style.paddingTop, tag.style.paddingBottom) = (12, 12, 5, 7);
            tag.style.display = DisplayStyle.None;
            tag.Add(tagText = Ui.Text(""));
            ui.Add(tag);
        }

        public void Visible(bool on) => panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
