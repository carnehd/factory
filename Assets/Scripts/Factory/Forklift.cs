using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Empilhadora: leva caixas de matéria-prima das prateleiras para a entrada da linha.</summary>
    public sealed class Forklift
    {
        const float AisleX = -4.2f, RackX = -5.75f, DockX = -2.15f, DockZ = 7;
        const float Speed = 3.4f, TurnSpeed = 210;

        readonly Transform t, forks;
        readonly Dock dock;
        readonly IEnumerator<bool> brain;
        GameObject crate;
        RawKind carrying;
        float dt, yaw;

        /// <summary>O que o jogador quer na linha.</summary>
        public RawKind Wanted;

        public Forklift(Transform parent, Dock dock)
        {
            this.dock = dock;
            t = Model(parent, out forks);
            t.localPosition = new Vector3(AisleX, 0, DockZ);
            yaw = 270;
            brain = Work().GetEnumerator();
        }

        public void Tick(float delta)
        {
            dt = delta;
            brain.MoveNext();
            t.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        IEnumerable<bool> Work()
        {
            while (true)
            {
                while (dock.Count > Dock.CrateSize / 2) yield return true;

                var form = Wanted;
                float rackZ = Hangar.RackZ(form);
                foreach (var _ in DriveAlongAisle(rackZ)) yield return true;
                foreach (var _ in Turn(270)) yield return true;
                foreach (var _ in Lift(0.62f)) yield return true;
                foreach (var _ in Drive(new Vector3(RackX, 0, rackZ))) yield return true;
                crate = Hangar.Crate(form, forks);
                crate.transform.localPosition = new Vector3(0, 0.05f, 1.25f);
                carrying = form;
                foreach (var _ in Lift(0.95f)) yield return true;
                foreach (var _ in Drive(new Vector3(AisleX, 0, rackZ))) yield return true;
                foreach (var _ in Lift(0.18f)) yield return true;

                // Mudaram de ideias a meio: devolve a caixa e vai buscar a certa.
                if (carrying != Wanted) { DropCrate(); continue; }

                foreach (var _ in DriveAlongAisle(DockZ)) yield return true;
                foreach (var _ in Turn(90)) yield return true;
                foreach (var _ in Lift(0.5f)) yield return true;
                foreach (var _ in Drive(new Vector3(DockX, 0, DockZ))) yield return true;
                while (dock.Count > Dock.CrateSize) yield return true;
                if (carrying == Wanted) dock.Unload(carrying);
                DropCrate();
                foreach (var _ in Drive(new Vector3(AisleX, 0, DockZ))) yield return true;
                foreach (var _ in Lift(0.18f)) yield return true;
            }
        }

        void DropCrate()
        {
            if (crate) Object.Destroy(crate);
            crate = null;
        }

        IEnumerable<bool> DriveAlongAisle(float z)
        {
            if (Mathf.Abs(t.localPosition.z - z) < 0.05f) yield break;
            foreach (var _ in Turn(z > t.localPosition.z ? 0 : 180)) yield return true;
            foreach (var _ in Drive(new Vector3(AisleX, 0, z))) yield return true;
        }

        IEnumerable<bool> Drive(Vector3 to)
        {
            float v = 0;
            while (true)
            {
                float left = Vector3.Distance(t.localPosition, to);
                if (left < 0.01f) { t.localPosition = to; yield break; }
                v = Mathf.Min(v + 5 * dt, Speed, 0.4f + left * 3);
                t.localPosition = Vector3.MoveTowards(t.localPosition, to, v * dt);
                yield return true;
            }
        }

        IEnumerable<bool> Turn(float to)
        {
            while (Mathf.Abs(Mathf.DeltaAngle(yaw, to)) > 0.5f)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, to, TurnSpeed * dt);
                yield return true;
            }
            yaw = to;
        }

        IEnumerable<bool> Lift(float y)
        {
            while (Mathf.Abs(forks.localPosition.y - y) > 0.005f)
            {
                forks.localPosition = new Vector3(0, Mathf.MoveTowards(forks.localPosition.y, y, 1.1f * dt), 0);
                yield return true;
            }
        }

        static Transform Model(Transform parent, out Transform forks)
        {
            var k = new Kit();
            k.Box(new Vector3(0, 0.42f, -0.12f), new Vector3(0.92f, 0.42f, 1.25f), Pal.Yellow, 0.07f);
            k.Box(new Vector3(0, 0.52f, -0.78f), new Vector3(0.88f, 0.62f, 0.34f), Pal.Charcoal, 0.09f);
            k.Box(new Vector3(0, 0.66f, 0.32f), new Vector3(0.84f, 0.3f, 0.3f), Pal.Yellow, 0.05f);
            k.Box(new Vector3(0, 0.72f, -0.25f), new Vector3(0.46f, 0.14f, 0.42f), Pal.Rubber, 0.04f);
            k.Box(new Vector3(0, 0.98f, -0.46f), new Vector3(0.46f, 0.46f, 0.1f), Pal.Rubber, 0.04f);
            k.Rod(new Vector3(0, 0.74f, 0.26f), new Vector3(0, 1.06f, 0.1f), 0.025f, 6, Pal.SteelDark);
            k.At(new Vector3(0, 1.06f, 0.1f), Quaternion.Euler(-28, 0, 0)).Cyl(Vector3.zero, 0.14f, 0.14f, 0.03f, 10, Pal.Rubber).Reset();
            foreach (int x in new[] { -1, 1 })
            {
                k.Rod(new Vector3(x * 0.4f, 0.75f, 0.38f), new Vector3(x * 0.36f, 1.78f, 0.22f), 0.03f, 6, Pal.Charcoal);
                k.Rod(new Vector3(x * 0.4f, 0.8f, -0.72f), new Vector3(x * 0.36f, 1.78f, -0.6f), 0.03f, 6, Pal.Charcoal);
                k.Rod(new Vector3(x * 0.48f, 0.22f, 0.38f), new Vector3(x * 0.32f, 0.22f, 0.38f), 0.22f, 12, Pal.Rubber);
                k.Rod(new Vector3(x * 0.49f, 0.22f, 0.38f), new Vector3(x * 0.48f, 0.22f, 0.38f), 0.11f, 8, Pal.SteelLight);
                k.Rod(new Vector3(x * 0.46f, 0.19f, -0.62f), new Vector3(x * 0.32f, 0.19f, -0.62f), 0.19f, 12, Pal.Rubber);
                k.Rod(new Vector3(x * 0.47f, 0.19f, -0.62f), new Vector3(x * 0.46f, 0.19f, -0.62f), 0.09f, 8, Pal.SteelLight);
                k.Box(new Vector3(x * 0.28f, 1.0f, 0.62f), new Vector3(0.08f, 1.9f, 0.1f), Pal.SteelDark, 0.015f);
                k.Box(new Vector3(x * 0.32f, 0.72f, 0.49f), new Vector3(0.12f, 0.1f, 0.04f), Pal.GlowWarm);
                k.Box(new Vector3(x * 0.34f, 0.72f, -0.96f), new Vector3(0.1f, 0.07f, 0.02f), Pal.GlowRed);
            }
            for (int i = 0; i < 5; i++) k.Box(new Vector3(0, 1.79f, -0.56f + i * 0.18f), new Vector3(0.78f, 0.04f, 0.07f), Pal.Charcoal);
            k.Box(new Vector3(0, 1.93f, 0.62f), new Vector3(0.64f, 0.08f, 0.1f), Pal.SteelDark, 0.015f);
            k.Box(new Vector3(0, 0.28f, 0.62f), new Vector3(0.64f, 0.08f, 0.1f), Pal.SteelDark, 0.015f);
            k.Cyl(new Vector3(0.3f, 1.81f, -0.5f), 0.05f, 0.04f, 0.1f, 8, Pal.Orange);
            var body = k.Build("Empilhadora", parent).transform;

            var f = new Kit();
            f.Box(new Vector3(0, 0.2f, 0.72f), new Vector3(0.7f, 0.36f, 0.06f), Pal.Charcoal, 0.015f);
            foreach (int x in new[] { -1, 1 }) f.Box(new Vector3(x * 0.2f, 0.02f, 1.22f), new Vector3(0.11f, 0.04f, 0.98f), Pal.Steel, 0.01f);
            forks = f.Build("Garfos", body).transform;
            forks.localPosition = new Vector3(0, 0.18f, 0);
            return body;
        }
    }
}
