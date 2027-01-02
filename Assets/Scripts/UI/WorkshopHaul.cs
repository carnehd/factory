using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Arrastar a peça de cima numa montagem. A peça desenhada segue o rato ao milímetro e à altura a que vai na garra; onde encosta
    /// calcula-se noutra linha de trabalho, e só ao largar é que ela desce para lá.
    /// </summary>
    public sealed partial class Workshop
    {
        /// <summary>Uma conta de encosto, para estas duas peças e estes números.</summary>
        sealed class Solve { public PartShape a, b; public string key; public JointResult made; public Task work; }

        /// <summary>A conta que está a ser feita, e a última que se fez.</summary>
        Solve solving, solved;
        /// <summary>A peça 2 está na mão, ou ainda a descer para o sítio.</summary>
        bool gliding;
        /// <summary>Para onde se puxa, sem acertar pelo passo. Nulo antes de o rato mexer.</summary>
        Vector2? loose;
        /// <summary>Do rato ao meio da peça, no ecrã, quando se lhe pegou.</summary>
        Vector2 heldBy;
        (Vector2 at, bool fine)? pulledTo;
        /// <summary>A altura da peça para lá do meio da peça 1, a maior de que já precisou neste arrasto, e as velocidades.</summary>
        float high, highest, rise;
        Vector3 drift;
        /// <summary>A garra não troca de lado a meio do arrasto.</summary>
        Factory.Grip? claw;
        float judgeAt = -1;

        bool Hauling => Draft.IsAssembler && DraggingHandle;
        Vector3 Away => Joint.Normal(Draft.steps[0].face);

        /// <summary>O sítio da peça 2 na vista, com estes desvios e a esta altura.</summary>
        Vector3 Hung(Vector2 shift, float up)
        {
            Joint.Slides(Draft.steps[0].face, out int i, out int j);
            Vector3 p = joiner.BaseAt + Away * up;
            p[i] += shift.x * S;
            p[j] += (shift.y + Above(j)) * S;
            return p;
        }

        /// <summary>De lado, a altura conta a partir da mesa.</summary>
        float Above(int axis) => axis == 1 ? (joint.second.size.y - first.size.y) * 0.5f : 0;

        /// <summary>Pegou-se na peça 2.</summary>
        void Grab(Vector2 panel)
        {
            if (!Draft.IsAssembler || joint == null) return;
            heldBy = ToPanel(Stage + joinHandle) - panel;
            (loose, pulledTo, gliding, rise, drift) = (null, null, true, 0, Vector3.zero);
            high = highest = Vector3.Dot(joinHandle - joiner.BaseAt, Away);
            claw = joint.grip;
        }

        /// <summary>Desliza a peça 2 ao longo da face onde vai encostar: o meio dela fica onde estava em relação ao rato.</summary>
        void DragJoint(Vector2 panel, bool fine)
        {
            pulledTo = (panel, fine);
            var s = Draft.steps[0];
            var ray = PanelRay(panel + heldBy);
            if (new Plane(Away, Stage + joiner.BaseAt + Away * high).Raycast(ray, out float d))
            {
                Joint.Slides(s.face, out int i, out int j);
                Vector3 p = (ray.GetPoint(d) - Stage - joiner.BaseAt) / S;
                float step = fine ? 0.01f : 0.05f;
                var to = new Vector2(Mathf.Clamp(p[i], -MaxShift, MaxShift), j == 1 ? Mathf.Clamp(p.y - Above(1), 0, 1) : Mathf.Clamp(p[j], -MaxShift, MaxShift));
                loose = to;
                (float a, float b) = (Snap(to.x, step), Snap(to.y, step));
                if (a != s.shiftA || b != s.shiftB)
                {
                    (s.shiftA, s.shiftB) = (a, b);
                    Changed(false);
                }
            }
            Say(panel, $"{s.shiftA * 100:0} · {s.shiftB * 100:0} cm");
        }

        /// <summary>Uma seta: só anda um dos desvios.</summary>
        void DragAlong(int axis, float value)
        {
            var s = Draft.steps[0];
            var to = loose ?? new Vector2(s.shiftA, s.shiftB);
            if (axis == 0) to.x = value; else to.y = value;
            loose = to;
        }

        /// <summary>Pede a conta para os números de agora. Se há uma a meio, esta fica para a seguir.</summary>
        void Ask()
        {
            judgeAt = Time.unscaledTime + 0.12f;
            if (solving != null) return;
            var s = Draft.steps[0].Clone();
            var v = solving = new Solve { a = first, b = second, key = s.Key() };
            // Rodar a peça usa contas guardadas, que são só desta linha.
            var turned = Processor.Turned(second, s.turn);
            v.work = Task.Run(() => v.made = Joint.Make(v.a, turned, s, true));
        }

        /// <summary>A conta já feita para isto, ou uma nova.</summary>
        JointResult JoinNow()
        {
            var s = Draft.steps[0];
            return solved != null && solved.a == first && solved.b == second && solved.key == s.Key() ? solved.made : Joint.Make(first, second, s);
        }

        /// <summary>Chegou uma conta: mostra a mancha e diz logo se não junta. O resto espera que o rato pare.</summary>
        void Arrive()
        {
            if (solving == null || !solving.work.IsCompleted) return;
            var v = solving;
            solving = null;
            if (v.work.IsFaulted) { Debug.LogException(v.work.Exception); return; }
            if (!Hauling || v.a != first || v.b != second) return;
            solved = v;
            if (v.key != Draft.steps[0].Key()) { float keep = judgeAt; Ask(); judgeAt = keep; }
            if (joint == v.made) return;
            foreach (var t in temp) t.ReleaseMesh();
            temp.Clear();
            joint = v.made;
            temp.Add(joint.main);
            ShowJoint();
            string bad = joint.Ok ? null : char.ToUpper(joint.problem[0]) + joint.problem.Substring(1).TrimEnd('.');
            if (wrong.Count == 0 || wrong[0] == bad) return;
            wrong[0] = bad;
            if (bad != null) ShowNotice(); else notice.style.display = DisplayStyle.None;
        }

        /// <summary>Chamado sempre, com a Oficina aberta: leva a peça 2 para onde está a mão, ou para o sítio dela depois de largada.</summary>
        void Haul()
        {
            Arrive();
            if (!Draft.IsAssembler || joint == null || joiner == null || Testing) { gliding = false; return; }
            if (!gliding) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.03f);
            Vector3 rest = joiner.RestAt(Apart), at;
            float low = Vector3.Dot(rest - joiner.BaseAt, Away);
            if (Hauling)
            {
                // Sobe se for preciso passar por cima de alguma coisa, e não torna a descer enquanto vai na mão.
                highest = Mathf.Max(highest, low);
                high = Mathf.SmoothDamp(high, highest, ref rise, 0.16f, float.PositiveInfinity, dt);
                if (pulledTo is var (to, fine)) DragJoint(to, fine);
                var s = Draft.steps[0];
                at = Hung(loose ?? new Vector2(s.shiftA, s.shiftB), high);
                if (judgeAt > 0 && Time.unscaledTime > judgeAt && solving == null) { judgeAt = -1; Judge(Product(joint.main)); }
            }
            else
            {
                claw = null;
                at = Vector3.SmoothDamp(joinHandle, rest, ref drift, 0.07f, float.PositiveInfinity, dt);
                if ((at - rest).sqrMagnitude < 1e-7f) (at, gliding) = (rest, false);
            }
            joinHandle = at;
            joiner.Hold(offcut, claw ?? joint.grip, at);
        }
    }
}
