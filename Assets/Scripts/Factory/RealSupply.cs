using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Traz madeira para a linha realista: a empilhadora tira 6 barrotes da estante, leva-os à mesa da estação de entrada, e
    /// a estação manda-os um a um para o meio, à espera de entrarem no tapete.
    /// </summary>
    /// <typeparam name="P">A peça, como a linha a conhece.</typeparam>
    public sealed class RealSupply<P> where P : class
    {
        /// <summary>Barrotes em cada viagem.</summary>
        public const int Load = 6;
        /// <summary>Segundos que as correntes levam a trazer um barrote para o meio.</summary>
        const float CarrySeconds = 1.5f;
        enum Job { Esperar, Empurrar, Recolher, Sair, Virar, Chegar, Alcançar, Puxar, Recuar, Voltar, Encostar }
        static readonly float[] Seconds = { 0, 1.5f, 1.1f, 0.9f, 2.1f, 1.4f, 0.9f, 1.3f, 1.4f, 2.1f, 0.9f };

        public readonly RealEntry entry;
        public readonly RealTruck truck;
        public readonly RealRack rack;
        readonly Func<P> make;
        readonly Func<P, Transform> body;
        readonly Func<P, float> half;
        /// <summary>O que está na mesa de cada lado do meio, a começar pelo mais perto, e o lado a que está do meio.</summary>
        readonly List<(P p, float x)>[] lanes = { new List<(P, float)>(), new List<(P, float)>() };
        readonly P[] load = new P[Load];
        readonly List<P[]> shelves = new List<P[]>();
        readonly Vector3 docked, turning, loading;
        readonly float dockYaw;
        Job job;
        float done, carry = -1, carried, guide;
        int side;
        bool shown = true;

        /// <summary>Barrote que está no meio, pronto a entrar na linha.</summary>
        public P Next { get; private set; }
        public int Trips { get; private set; }
        /// <summary>Quantos há na mesa, com o do meio.</summary>
        public int OnTable => lanes[0].Count + lanes[1].Count + (Next != null ? 1 : 0);
        public bool Pushing => job == Job.Empurrar && done > 0.35f && done < 0.6f;
        public bool Pulling => job == Job.Puxar && done > 0.4f && done < 0.7f;

        /// <param name="at">Meio da estação.</param>
        /// <param name="yaw">Para onde as peças saem.</param>
        /// <param name="make">Faz um barrote novo.</param>
        public RealSupply(Transform parent, Vector3 at, float yaw, Func<P> make, Func<P, Transform> body, Func<P, float> half)
        {
            (this.make, this.body, this.half, dockYaw) = (make, body, half, yaw);
            entry = new RealEntry(parent);
            entry.t.localPosition = at;
            entry.t.localRotation = Quaternion.Euler(0, yaw, 0);
            Vector3 ahead = entry.t.localRotation * Vector3.forward, left = entry.t.localRotation * Vector3.left;
            // Encosta com a ponta da chapa a 1 cm da mesa; para virar recua até os garfos não lhe tocarem.
            docked = at - ahead * (1.01f + RealTruck.Tip);
            turning = docked - ahead * 0.31f;
            rack = new RealRack(parent);
            rack.t.localPosition = turning + left * 2.2f;
            rack.t.localRotation = Quaternion.Euler(0, yaw - 90, 0);
            loading = rack.t.localPosition - left * (RealTruck.Tip + 0.02f);
            truck = new RealTruck(parent);

            for (int i = 0; i < Load; i++) Put(make(), RealEntry.Lane * (i / 2 + 0.5f) * (i % 2 == 0 ? 1 : -1));
            for (int i = 0; i < Load; i++) load[i] = make();
            Fill();
            Place();
        }

        void Fill()
        {
            for (int l = 0; l < RealRack.Levels; l++)
            {
                var shelf = new P[Load];
                for (int i = 0; i < Load; i++)
                {
                    shelf[i] = make();
                    var t = body(shelf[i]);
                    t.localPosition = rack.t.localPosition + rack.t.localRotation * new Vector3(Across(i), RealRack.High(l), RealRack.Rest + half(shelf[i]));
                    t.localRotation = rack.t.localRotation;
                    t.gameObject.SetActive(shown);
                }
                shelves.Add(shelf);
            }
        }

        static float Across(int i) => RealEntry.Lane * (i - (Load - 1) / 2f);

        void Put(P p, float x) => lanes[x > 0 ? 1 : 0].Add((p, x));

        /// <summary>Entrega à linha o barrote do meio.</summary>
        public P Take()
        {
            var p = Next;
            Next = null;
            return p;
        }

        /// <param name="rolled">Quanto andou o tapete, que anda com os rolos.</param>
        /// <param name="tail">Onde vai a ponta de trás do último barrote que saiu, em z da estação.</param>
        public void Tick(float dt, float rolled, float tail)
        {
            bool free = tail > 0.2f, stocked = OnTable > 0;
            entry.Ready(stocked);
            guide = Mathf.MoveTowards(guide, Next != null || tail < RealEntry.Past ? 1 : 0, dt * 3);
            entry.Align(guide);

            // A seguir vai o que estiver mais perto do meio, de um lado ou do outro à vez.
            if (carry < 0 && Next == null && free && job != Job.Empurrar && lanes[0].Count + lanes[1].Count > 0)
            {
                float a = lanes[0].Count > 0 ? -lanes[0][0].x : 99, b = lanes[1].Count > 0 ? lanes[1][0].x : 99;
                (side, carry, carried) = (a < b - 1e-4f ? 0 : 1, 0, 0);
            }
            float raised = 0, moved = 0;
            if (carry >= 0)
            {
                var l = lanes[side];
                carry = Mathf.Min(1, carry + dt / CarrySeconds);
                float all = Mathf.Abs(l[0].x) + carried, now = all * Mathf.SmoothStep(0, 1, (carry - 0.16f) / 0.68f);
                moved = now - carried;
                for (int i = 0; i < l.Count; i++) l[i] = (l[i].p, l[i].x - Mathf.Sign(l[i].x) * Mathf.Min(moved, Mathf.Abs(l[i].x)));
                carried = now;
                raised = Mathf.SmoothStep(0, 1, carry / 0.14f) - Mathf.SmoothStep(0, 1, (carry - 0.86f) / 0.14f);
                if (carry >= 1)
                {
                    Next = l[0].p;
                    l.RemoveAt(0);
                    carry = -1;
                }
            }
            entry.Carry(side == 0 ? -1 : 1, moved, raised);

            float before = Reach();
            Drive(dt, free && !stocked);
            entry.Roll(job == Job.Empurrar ? Reach() - before : rolled);
            Place(raised);
        }

        // ---------- Empilhadora ----------

        /// <summary>Do sítio das ventosas recolhidas ao sítio dos barrotes na mesa, e na estante.</summary>
        const float ToTable = 1.01f + RealTruck.Tip - RealTruck.Cup + RealEntry.Rest, ToRack = RealTruck.Tip + 0.02f + RealRack.Rest - RealTruck.Cup;

        float Reach()
        {
            float k = Mathf.SmoothStep(0, 1, done);
            return job switch { Job.Empurrar => ToTable * k, Job.Recolher => ToTable * (1 - k), Job.Alcançar => ToRack * k, Job.Puxar => ToRack * (1 - k), _ => 0 };
        }

        void Drive(float dt, bool wanted)
        {
            if (job == Job.Esperar)
            {
                if (wanted) (job, done) = (Job.Empurrar, 0);
                else return;
            }
            done = Mathf.Min(1, done + dt / Seconds[(int)job]);
            if (done < 1) return;
            if (job == Job.Empurrar)
            {
                // Os barrotes ficam na mesa, pela ordem em que vão sair.
                foreach (int i in new[] { 3, 2, 4, 1, 5, 0 }) { Put(load[i], Across(i)); body(load[i]).gameObject.SetActive(true); load[i] = null; }
                Trips++;
            }
            else if (job == Job.Alcançar)
            {
                shelves[shelves.Count - 1].CopyTo(load, 0);
                shelves.RemoveAt(shelves.Count - 1);
            }
            // A estante enche-se quando a empilhadora está de costas para ela.
            else if (job == Job.Encostar && shelves.Count == 0) Fill();
            (job, done) = (job == Job.Encostar ? Job.Esperar : job + 1, 0);
        }

        void Place(float raised = 0)
        {
            float k = Mathf.SmoothStep(0, 1, done), turn = job switch { Job.Virar => k, Job.Chegar or Job.Alcançar or Job.Puxar or Job.Recuar => 1, Job.Voltar => 1 - k, _ => 0 };
            Vector3 at = job switch
            {
                Job.Sair => Vector3.Lerp(docked, turning, k), Job.Virar or Job.Voltar => turning, Job.Chegar => Vector3.Lerp(turning, loading, k), Job.Alcançar or Job.Puxar => loading,
                Job.Recuar => Vector3.Lerp(loading, turning, k), Job.Encostar => Vector3.Lerp(turning, docked, k), _ => docked
            };
            // Sobe ou desce para a prateleira enquanto vira.
            int top = job <= Job.Alcançar ? shelves.Count - 1 : shelves.Count;
            float lift = job switch { Job.Virar => k, Job.Chegar or Job.Alcançar or Job.Puxar or Job.Recuar => 1, Job.Voltar => 1 - Mathf.SmoothStep(0, 1, done * 1.25f), _ => 0 };
            float high = Mathf.Lerp(BeltPath.Top, RealRack.High(Mathf.Clamp(top, 0, RealRack.Levels - 1)), lift);
            truck.t.localPosition = at;
            truck.t.localRotation = Quaternion.Euler(0, dockYaw - 90 * turn, 0);
            float reach = Reach();
            truck.Pose(high, reach);
            for (int i = 0; i < Load; i++)
                if (load[i] != null) Set(body(load[i]), truck.t, new Vector3(Across(i), high, RealTruck.Cup + reach + half(load[i])));
            for (int s = 0; s < 2; s++)
                foreach (var (p, x) in lanes[s]) Set(body(p), entry.t, new Vector3(x, BeltPath.Top - 0.001f + (s == side ? raised * RealEntry.Rise : 0), RealEntry.Rest + half(p)));
            if (Next != null) Set(body(Next), entry.t, new Vector3(0, BeltPath.Top - 0.001f, RealEntry.Rest + half(Next)));
        }

        static void Set(Transform p, Transform on, Vector3 at)
        {
            p.localPosition = on.localPosition + on.localRotation * at;
            p.localRotation = on.localRotation;
        }

        /// <summary>Mostra ou esconde tudo menos os barrotes que já estão na mesa.</summary>
        public void Show(bool on)
        {
            shown = on;
            foreach (var t in new[] { entry.t, truck.t, rack.t }) t.gameObject.SetActive(on);
            foreach (var p in load) if (p != null) body(p).gameObject.SetActive(on);
            foreach (var shelf in shelves) foreach (var p in shelf) body(p).gameObject.SetActive(on);
        }
    }
}
