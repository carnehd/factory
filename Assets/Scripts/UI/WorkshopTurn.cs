using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Rodar com setas. Cada clique numa seta é um quarto de volta: junta-se ao passo escolhido se for no mesmo eixo, e senão faz
    /// um passo novo a seguir. A garra mostra a volta logo ali, e as setas voltam quando ela pousa a peça.
    /// </summary>
    public sealed partial class Workshop
    {
        const float TurnSeconds = 1.1f, TurnRest = 0.4f;
        internal TurnArrows arrows;
        Label arrowSays;
        ToolVisual spinner;
        PartShape turned;
        /// <summary>Esta forma foi feita aqui, e o modelo dela pode ir fora.</summary>
        bool turnedOurs;
        float turnAt, restAt;
        /// <summary>O botão do rato foi carregado numa seta: até o largar não roda a vista.</summary>
        bool onArrow;

        ToolStep Turning => Draft != null && !Draft.IsBooth && !Draft.IsGlass && Selected >= 0 && Selected < Draft.steps.Count && Draft.steps[Selected] is { type: ToolType.Rotador } s ? s : null;
        /// <summary>A garra está a mostrar a volta do último clique.</summary>
        internal bool Spinning => spinner != null && turnAt < 1;
        internal static bool Still(ToolStep s) => s.type == ToolType.Rotador && Mathf.Abs(s.angle) < 0.01f;

        /// <summary>O passo Rodar parado: a peça como sai dele, as setas à volta e o braço afastado.</summary>
        void ShowArrows()
        {
            bool on = Turning != null && !Testing && !Spinning && main != null;
            if (!on) { arrows?.Show(null); return; }
            arrows ??= new TurnArrows(stage);
            arrows.Show(chain[Selected].result.main);
            arm?.Mark();
            tool?.Rest(arm, 1);
        }

        /// <summary>Um clique numa seta.</summary>
        internal void TurnTo(int axis, int sign)
        {
            var s = Turning;
            if (s == null || Spinning || Testing) return;
            bool same = Still(s) || s.axis == axis;
            if (!same && Draft.steps.Count >= MachineBlueprint.MaxSteps) { game.hud.Toast($"Uma máquina leva até {MachineBlueprint.MaxSteps} passos.", true); return; }
            var before = chain[Selected].result.main;
            bool ours = temp.Contains(before);
            Do(() =>
            {
                if (!same)
                {
                    Draft.steps.Insert(++Selected, new ToolStep { type = ToolType.Rotador, axis = axis, angle = sign * TurnArrows.Quarter });
                    return;
                }
                s.axis = axis;
                s.angle = Wrapped(s.angle + sign * TurnArrows.Quarter);
                // Um clique para cada lado anula-se. O passo sai se o de antes também roda, e fica à espera se for o único.
                if (Still(s) && Selected > 0 && Draft.steps[Selected - 1].type == ToolType.Rotador) Draft.steps.RemoveAt(Selected--);
            });
            if (tool == null || arm == null) return;
            tool.root.SetActive(false);
            spinner = new ToolVisual(new ToolStep { type = ToolType.Rotador, axis = axis, angle = sign * TurnArrows.Quarter }, stage, before.substance);
            (turned, turnedOurs, turnAt, restAt) = (before, ours, 0, 0);
            main.SetShape(before);
            arrows?.Show(null);
            arm.Mark();
            MoveTurn();
        }

        /// <summary>Para os ensaios: a peça à vista, o ponto mais baixo dela e em que parte da volta vai.</summary>
        internal PartShape Shown => main.Shape;
        internal float TurnedSoFar => turnAt;
        internal float Lowest()
        {
            float low = float.MaxValue;
            foreach (var p in main.Shape.polys) foreach (var v in p.v) low = Mathf.Min(low, main.t.TransformPoint(v.ToVector3()).y);
            return low;
        }

        static float Wrapped(float a) => a > 180.01f ? a - 360 : a < -179.99f ? a + 360 : a;

        void MoveTurn()
        {
            spinner.Pose(turned, turnAt, arm);
            spinner.DeformPart(main, turned, turnAt, out var p, out var q);
            main.t.localPosition = p;
            main.t.localRotation = q;
        }

        /// <summary>Acaba já a volta que se estava a mostrar. A peça fica por pôr como o desenho manda.</summary>
        void StopTurn()
        {
            if (spinner == null) return;
            Kit.DestroyTree(spinner.root);
            spinner = null;
            if (tool != null) tool.root.SetActive(true);
            if (turnedOurs && !temp.Contains(turned)) turned.ReleaseMesh();
            turned = null;
        }

        void TickTurn(Mouse mouse, bool pointerFree)
        {
            if (Spinning)
            {
                turnAt = Mathf.Min(1, turnAt + Time.deltaTime / TurnSeconds);
                MoveTurn();
                if (turnAt >= 1)
                {
                    var made = chain[Selected].result.main;
                    main.SetShape(made);
                    main.t.localPosition = ToolVisual.Center(made);
                    main.t.localRotation = Quaternion.identity;
                    arrows?.Show(made);
                    // A garra larga a peça e afasta-se.
                    arm.Mark();
                }
            }
            else if (spinner != null)
            {
                restAt += Time.deltaTime;
                spinner.Rest(arm, Mathf.SmoothStep(0, 1, restAt / TurnRest));
                if (restAt >= TurnRest) ShowStep();
            }
            if (mouse != null && !mouse.leftButton.isPressed) onArrow = false;
            arrows?.Suit(game.rig.cam);
            var hit = mouse == null || !pointerFree || mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame || mouse.rightButton.isPressed ? null : arrows?.Pick(game.rig.cam, mouse.position.ReadValue());
            arrows?.Light(hit);
            if (arrowSays == null) { ui.Add(arrowSays = Ui.Text("", "ws-says")); arrowSays.pickingMode = PickingMode.Ignore; }
            arrowSays.style.display = hit != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (hit == null) return;
            arrowSays.text = hit.Says;
            var at = mouse.position.ReadValue();
            var on = RuntimePanelUtils.ScreenToPanel(ui.panel, new Vector2(at.x, Screen.height - at.y));
            (arrowSays.style.left, arrowSays.style.top) = (on.x + 26, on.y - 44);
            if (!mouse.leftButton.wasPressedThisFrame) return;
            onArrow = true;
            arrowSays.style.display = DisplayStyle.None;
            TurnTo(hit.axis, hit.sign);
        }
    }
}
