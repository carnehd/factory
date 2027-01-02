using UnityEngine;

namespace Factory
{
    /// <summary>A ponta que guia o fio de cobre. A peça roda ao comprido do tapete, segura pelos braços pequenos do torno.</summary>
    public sealed partial class ToolVisual
    {
        /// <summary>O rolo da máquina, de onde vem o fio. Só para se ver.</summary>
        internal WireStand wire;
        readonly Transform[] wheels = new Transform[2];
        /// <summary>Onde o fio toca na peça, enquanto enrola.</summary>
        Vector3? thread;
        float drawn;

        /// <summary>A parte do passo em que o fio entra, e quantas vezes por segundo a peça se vê rodar.</summary>
        const float WindA = 0.22f, WindB = 0.72f, Spins = 2.5f;
        static float Done(float u) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(WindA, WindB, u)) * 0.3f + Mathf.InverseLerp(WindA, WindB, u) * 0.7f;
        float Rounds => Mathf.Min(step.count, Mathf.Round(Tools.Duration(step, Substance.Madeira) * (WindB - WindA) * Spins));

        /// <summary>A peça já com o fio que entrou até aqui.</summary>
        internal PartShape Wound(PartShape shape, float u) => Winding.Now(shape, step, Done(u));

        void Guide(Part.Group g)
        {
            for (int i = 0; i < 2; i++)
            {
                wheels[i] = Part.Get("Fio, roldana", k => RealWinder.Pulley(k.On)).Show(cutter, g);
                wheels[i].localPosition = i == 0 ? RealWinder.First : RealWinder.Second;
            }
        }

        void Wind(PartShape shape, float u, out Vector3 pos, out Quaternion rot)
        {
            var f = Winding.Measure(shape, step);
            var (hold, _, _) = Held(shape, u);
            float done = Done(u), turns = f.turns * done;
            var (layer, at) = Winding.Place(f, turns);
            float r = (f.radius + layer * f.gauge) * S, over = Mathf.Max(0.1f, f.stop * S - 0.03f);
            float away = 0.22f * (1 - Ease(0.12f, WindA, u) + Ease(WindB, 0.84f, u));
            Vector3 touch = hold + Vector3.forward * (at * S) + Vector3.left * r;
            pos = touch + Vector3.up * (over + away);
            // As roldanas ficam viradas para o rolo, que está do outro lado da mesa.
            rot = Quaternion.Euler(0, 90, 0);
            thread = f.why == null && u > WindA - 0.02f && u < WindB + 0.02f ? touch : (Vector3?)null;
            float length = turns * 2 * Mathf.PI * r, more = length - drawn;
            drawn = length;
            if (more > 0 && f.why == null)
            {
                wire?.Pull(Mathf.Min(more, 0.5f));
                for (int i = 0; i < 2; i++) wheels[i].localRotation *= Quaternion.Euler((i == 0 ? 1 : -1) * more / RealWinder.Wheel * Mathf.Rad2Deg, 0, 0);
            }
            Heads(shape, u);
        }

        void Follow(Vector3 pos, Quaternion rot)
        {
            if (wire == null) return;
            wire.Follow(pos + rot * (cutter.localPosition + RealWinder.Entry), pos + rot * (cutter.localPosition + RealWinder.Exit), thread);
            thread = null;
        }
    }
}
