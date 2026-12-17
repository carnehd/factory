using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    public interface IMachineHost
    {
        /// <summary>Tenta garantir lugar para a peça à saída (0 = frente, 1 = lado).</summary>
        bool TryReserveOut(int slot, PartItem item);
        void PushOut(int slot, PartItem item);
    }

    /// <summary>
    /// A máquina em si: corpo, ferramentas e o ciclo de trabalho.
    /// É a mesma na fábrica e no teste da Oficina.
    /// </summary>
    public sealed class MachineCore
    {
        const float S = PartItem.Scale;
        /// <summary>A mesma velocidade dos tapetes.</summary>
        const float Feed = 1.6f;
        /// <summary>Do meio da célula à borda.</summary>
        const float Edge = 0.5f;

        sealed class Outgoing
        {
            public PartItem item;
            public Vector3 from;
            public float dist, length;
            public bool reserved;
        }

        public readonly MachineBlueprint bp;
        public readonly GameObject root;
        readonly IMachineHost host;
        readonly List<ToolVisual> tools = new List<ToolVisual>();
        readonly Outgoing[] slots = { new Outgoing(), new Outgoing() };
        readonly GameObject[] lamps = new GameObject[3];
        /// <summary>Um forno não tem braço.</summary>
        readonly RobotArm arm;
        /// <summary>Segundos que o braço demora a recolher, e há quanto tempo está a fazê-lo.</summary>
        const float RestTime = 0.45f;
        float resting = RestTime;
        int shown;

        PartItem main;
        PartShape before;
        StepResult result;
        Vector3 settleFrom, entryShift;
        /// <summary>Saída por onde vai a sobra deste corte, ou -1.</summary>
        int offcutSlot = -1;
        int step;
        float t;
        bool swapped, entering;
        public bool Blocked { get; private set; }
        public int Processed { get; private set; }

        public MachineCore(MachineBlueprint bp, Transform parent, IMachineHost host)
        {
            this.bp = bp;
            this.host = host;
            root = MachineModel.Body(bp, parent);
            int[] lampColors = { Pal.GlowGreen, Pal.GlowWarm, Pal.GlowRed };
            for (int i = 0; i < 3; i++)
                lamps[i] = new Kit().Cyl(new Vector3(-1.38f, 0.8f, -0.36f), 0.06f, 0.045f, 0.1f, 8, lampColors[i]).Build("Luz", root.transform);
            if (!bp.IsFurnace) arm = new RobotArm(bp.color, root.transform);
            foreach (var s in bp.steps) tools.Add(new ToolVisual(s, root.transform));
            ShowTool(0);
            if (tools.Count > 0) tools[0].Rest(arm, 1);
            SetLamp(0);
        }

        public bool HasRoom => main == null && (slots[0].item == null || slots[0].reserved);
        public bool Empty => main == null && slots[0].item == null && slots[1].item == null;

        void SetLamp(int on)
        {
            for (int i = 0; i < 3; i++) if (lamps[i].activeSelf != (i == on)) lamps[i].SetActive(i == on);
        }

        /// <summary>O braço só leva uma ponta de cada vez: a do passo atual.</summary>
        void ShowTool(int active)
        {
            shown = active;
            for (int i = 0; i < tools.Count; i++) tools[i].root.SetActive(i == active);
        }

        void TickRest(float dt)
        {
            if (resting >= RestTime || tools.Count == 0) return;
            resting += dt;
            tools[shown].Rest(arm, Mathf.SmoothStep(0, 1, resting / RestTime));
            if (resting < RestTime || shown == 0) return;
            // Já recolhido, troca para a ponta do primeiro passo.
            ShowTool(0);
            tools[0].Rest(arm, 1);
        }

        public void Receive(PartItem item)
        {
            main = item;
            item.t.SetParent(root.transform, true);
            item.t.localScale = Vector3.one * S;
            entryShift = root.transform.InverseTransformVector(item.offset);
            item.offset = Vector3.zero;
            entering = true;
            t = 0;
            step = 0;
        }

        public void Tick(float dt)
        {
            Blocked = false;
            TickSlot(0, dt);
            TickSlot(1, dt);
            if (main != null)
            {
                if (entering)
                {
                    t += dt * Feed;
                    float z = Mathf.Min(0, -Edge + t);
                    main.t.localPosition = ToolVisual.Center(main.Shape) + Vector3.forward * z + entryShift * Mathf.SmoothStep(0, 1, -z / Edge);
                    main.t.localRotation = Quaternion.identity;
                    if (z >= 0) { entering = false; BeginStep(0); }
                }
                else TickStep(dt);
            }
            if (main == null || entering || step >= bp.steps.Count) TickRest(dt);
            SetLamp(Blocked ? 2 : main != null ? 1 : 0);
        }

        void BeginStep(int i)
        {
            step = i;
            t = 0;
            swapped = false;
            offcutSlot = -1;
            before = main.Shape;
            arm?.Mark();
            if (i >= bp.steps.Count) { resting = 0; return; }
            result = Processor.ApplyCached(before, bp.steps[i]);
            ShowTool(i);
            // Encaixa já a ponta no braço: o passo pode ter de esperar pela saída.
            tools[i].Pose(before, 0, arm);
        }

        void TickStep(float dt)
        {
            if (step >= bp.steps.Count)
            {
                if (slots[0].item != null) return;
                Send(0, main, main.t.localPosition);
                main = null;
                Processed++;
                return;
            }

            var s = bp.steps[step];
            // Um corte espera que a sobra anterior liberte a saída.
            if (t == 0 && s.type == ToolType.Lamina && !result.missed && s.offcut != Offcut.Lixo
                && slots[s.offcut == Offcut.Saida1 ? 0 : 1].item != null) return;

            // A peça só assenta depois de a sobra sair da célula.
            if (offcutSlot >= 0 && slots[offcutSlot].item != null) return;

            t += dt / Tools.Duration(s.type, before.substance);
            float u = Mathf.Min(1, t), swap = ToolVisual.SwapAt(s.type);
            tools[step].Pose(before, u, arm);
            if (!swapped)
            {
                tools[step].DeformPart(main, before, u, out var p, out var q);
                main.t.localPosition = p;
                main.t.localRotation = q;
                if (u >= swap) Swap(s);
            }
            else
            {
                float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(swap, 1, u));
                main.t.localPosition = Vector3.Lerp(settleFrom, ToolVisual.Center(main.Shape), k);
            }
            if (s.type == ToolType.Molde && !result.missed) main.Tint(Heat(u));
            if (t < 1) return;
            main.t.localPosition = ToolVisual.Center(main.Shape);
            BeginStep(step + 1);
        }

        static readonly Color hot = new Color(1, 0.42f, 0.1f, 0.96f);

        /// <summary>A areia fica em brasa, sai vidro ainda laranja e arrefece até ficar transparente.</summary>
        Color? Heat(float u)
        {
            if (u >= 1) return null;
            return swapped ? Color.Lerp(hot, Mats.Glass.GetColor("_BaseColor"), Mathf.InverseLerp(0.62f, 1, u)) : Color.Lerp(Color.white, hot, Mathf.InverseLerp(0.1f, 0.45f, u));
        }

        void Swap(ToolStep s)
        {
            swapped = true;
            bool cuts = s.type == ToolType.Lamina || s.type == ToolType.Broca || s.type == ToolType.Torno;
            Vector3 c = cuts ? main.t.localPosition : ToolVisual.Center(before);
            main.t.localRotation = Quaternion.identity;
            main.t.localScale = Vector3.one * S;
            main.SetShape(result.main);
            // Nos cortes a peça fica onde estava e depois assenta; nos outros já está pousada.
            settleFrom = cuts ? c + result.mainCenter * S : ToolVisual.Center(result.main);
            main.t.localPosition = settleFrom;
            if (result.missed) return;
            if (cuts) Fx.Chips(root.transform.TransformPoint(c + Processor.ToolPoint(before, s) * S), Mats.ForTag(FaceTag.Cut, before.substance));
            if (result.offcut == null) return;
            Vector3 at = c + result.offcutCenter * S;
            var off = new PartItem(result.offcut, root.transform);
            off.t.localPosition = at;
            if (s.offcut == Offcut.Lixo) Fx.Scrap(off, root.transform.TransformVector(s.Direction + Vector3.up * 0.4f));
            else Send(offcutSlot = s.offcut == Offcut.Saida1 ? 0 : 1, off, at);
        }

        void Send(int slot, PartItem item, Vector3 from)
        {
            var o = slots[slot];
            o.item = item;
            o.from = from;
            o.dist = 0;
            o.length = Edge - (slot == 0 ? from.z : from.x);
            o.reserved = false;
        }

        void TickSlot(int slot, float dt)
        {
            var o = slots[slot];
            if (o.item == null) return;
            o.dist += dt * Feed;
            float wait = Mathf.Max(0, o.length - 0.45f);
            if (!o.reserved && o.dist >= wait)
            {
                o.reserved = host.TryReserveOut(slot, o.item);
                if (!o.reserved) { o.dist = wait; Blocked = true; }
            }
            // Sai a direito; é o tapete que a leva ao meio e a faz descer.
            Vector3 p = o.from + (slot == 0 ? Vector3.forward : Vector3.right) * Mathf.Min(o.dist, o.length);
            o.item.t.localPosition = p;
            if (o.dist < o.length) return;
            var item = o.item;
            o.item = null;
            o.reserved = false;
            Vector3 lane = slot == 0 ? new Vector3(0, ToolVisual.Center(item.Shape).y, Edge) : new Vector3(Edge, ToolVisual.Center(item.Shape).y, 0);
            item.offset = root.transform.TransformVector(p - lane);
            // Na saída lateral a peça muda de direção; a forma roda ao contrário e no mundo fica igual.
            if (slot == 1) item.SetShape(Processor.QuarterTurn(item.Shape, -1));
            host.PushOut(slot, item);
        }

        public void Destroy()
        {
            main?.Destroy();
            foreach (var o in slots) o.item?.Destroy();
            if (root) Kit.DestroyTree(root);
        }

        /// <summary>Peça com lugar marcado no tapete seguinte, para o libertar se a máquina for apagada.</summary>
        public PartItem ReservedAt(int slot) => slots[slot].reserved ? slots[slot].item : null;
    }

    public static class MachineModel
    {
        static readonly int[] sides = { -1, 1 };

        /// <summary>Base com a mesa de rolos. O braço robô é montado à parte.</summary>
        public static GameObject Body(MachineBlueprint bp, Transform parent)
        {
            int c = Pal.MachineColors[Mathf.Clamp(bp.color, 0, Pal.MachineColors.Length - 1)];
            const float top = BeltPath.Top;
            if (bp.IsFurnace) return Furnace(bp, c, parent);
            var k = new Kit();

            // Base das duas células: à direita passa a peça, à esquerda fica o pé do braço.
            k.Box(new Vector3(-0.5f, 0.1f, 0), new Vector3(1.94f, 0.2f, 0.96f), Pal.Charcoal, 0.04f);
            k.Box(new Vector3(-1, 0.24f, 0), new Vector3(0.86f, 0.08f, 0.86f), c, 0.03f);
            k.Box(new Vector3(0, 0.27f, 0), new Vector3(0.82f, 0.18f, 0.96f), Pal.SteelDark, 0.02f);
            k.Box(new Vector3(0, top - 0.04f, 0), new Vector3(0.8f, 0.08f, 0.6f), Pal.Steel, 0.02f);
            foreach (int s in sides)
                for (int i = 0; i < 2; i++) k.Rod(new Vector3(-0.38f, top - 0.045f, s * (0.36f + i * 0.09f)), new Vector3(0.38f, top - 0.045f, s * (0.36f + i * 0.09f)), 0.04f, 6, Pal.Steel);
            k.Box(new Vector3(-0.45f, top - 0.08f, 0), new Vector3(0.07f, 0.28f, 0.96f), c, 0.02f);
            if (!bp.UsesSecondOutlet) k.Box(new Vector3(0.45f, top - 0.08f, 0), new Vector3(0.07f, 0.28f, 0.96f), c, 0.02f);
            else
            {
                foreach (int s in sides) k.Box(new Vector3(0.45f, top - 0.08f, s * 0.44f), new Vector3(0.07f, 0.28f, 0.08f), c, 0.02f);
                k.Box(new Vector3(0.45f, top - 0.14f, 0), new Vector3(0.07f, 0.12f, 0.8f), Pal.SteelDark);
                k.Rod(new Vector3(0.45f, top - 0.045f, -0.38f), new Vector3(0.45f, top - 0.045f, 0.38f), 0.04f, 6, Pal.Steel);
                k.Arrow(new Vector3(0.28f, top + 0.004f, 0), 90, 0.2f, Pal.Orange);
            }

            // Comando com ecrã e poste da luz, nos cantos da célula do braço.
            k.Box(new Vector3(-1.36f, 0.48f, 0.33f), new Vector3(0.16f, 0.42f, 0.22f), Pal.Charcoal, 0.025f);
            k.Box(new Vector3(-1.445f, 0.57f, 0.33f), new Vector3(0.02f, 0.14f, 0.16f), Pal.GlowBlue);
            k.Cyl(new Vector3(-1.38f, 0.28f, -0.36f), 0.02f, 0.02f, 0.52f, 6, Pal.SteelDark);

            // Setas: verde = entrada, laranja = saída.
            k.Arrow(new Vector3(-0.66f, 0.285f, -0.32f), 0, 0.2f, Pal.Green);
            k.Arrow(new Vector3(-0.66f, 0.285f, 0.32f), 0, 0.2f, Pal.Orange);

            return k.Build("Máquina " + bp.name, parent);
        }

        /// <summary>Forno: um túnel de tijolo por cima do tapete e, na célula ao lado, o queimador.</summary>
        static GameObject Furnace(MachineBlueprint bp, int c, Transform parent)
        {
            const float top = BeltPath.Top;
            var k = new Kit();
            k.Box(new Vector3(-0.5f, 0.1f, 0), new Vector3(1.94f, 0.2f, 0.96f), Pal.Charcoal, 0.04f);
            k.Box(new Vector3(-1, 0.24f, 0), new Vector3(0.86f, 0.08f, 0.86f), c, 0.03f);
            k.Box(new Vector3(0, 0.27f, 0), new Vector3(0.82f, 0.18f, 0.96f), Pal.SteelDark, 0.02f);
            k.Box(new Vector3(0, top - 0.04f, 0), new Vector3(0.74f, 0.08f, 0.78f), Pal.SteelDark, 0.02f);
            foreach (int s in sides)
            {
                k.Rod(new Vector3(-0.38f, top - 0.045f, s * 0.44f), new Vector3(0.38f, top - 0.045f, s * 0.44f), 0.04f, 6, Pal.Steel);
                // Paredes com tijolo refratário por dentro e cintas de aço por fora.
                k.Box(new Vector3(s * 0.435f, top + 0.3f, 0), new Vector3(0.1f, 0.82f, 0.82f), c, 0.02f);
                for (int r = 0; r < 4; r++)
                    for (int i = 0; i < 4; i++)
                        k.Box(new Vector3(s * 0.38f, top + 0.09f + r * 0.16f, -0.29f + i * 0.195f), new Vector3(0.02f, 0.145f, 0.18f), (r + i) % 2 == 0 ? Pal.Orange : Pal.Red);
                foreach (int z in sides) k.Box(new Vector3(s * 0.45f, top + 0.3f, z * 0.3f), new Vector3(0.1f, 0.84f, 0.06f), Pal.Charcoal, 0.01f);
                k.Box(new Vector3(0, top + 0.7f, s * 0.4f), new Vector3(0.96f, 0.12f, 0.08f), Pal.Charcoal, 0.015f);
            }
            k.Box(new Vector3(0, top + 0.69f, 0), new Vector3(0.78f, 0.02f, 0.72f), Pal.GlowWarm);
            k.Box(new Vector3(0, top + 0.76f, 0), new Vector3(0.96f, 0.12f, 0.82f), c, 0.03f);
            k.Box(new Vector3(0, top + 0.86f, 0), new Vector3(0.6f, 0.1f, 0.54f), Pal.Charcoal, 0.03f);
            k.Cyl(new Vector3(0, top + 0.9f, 0), 0.15f, 0.12f, 0.34f, 12, Pal.SteelDark).Cyl(new Vector3(0, top + 1.24f, 0), 0.16f, 0.16f, 0.05f, 12, Pal.Steel);

            // Botija de gás, ventoinha e tubo para a câmara.
            k.Cyl(new Vector3(-1.12f, 0.28f, -0.08f), 0.17f, 0.17f, 0.52f, 14, Pal.Blue).Cyl(new Vector3(-1.12f, 0.8f, -0.08f), 0.17f, 0.06f, 0.1f, 14, Pal.Blue)
                .Cyl(new Vector3(-1.12f, 0.9f, -0.08f), 0.035f, 0.035f, 0.08f, 8, Pal.SteelLight);
            k.Rod(new Vector3(-1.12f, 0.94f, -0.08f), new Vector3(-0.72f, 0.94f, -0.08f), 0.025f, 6, Pal.Steel).Rod(new Vector3(-0.72f, 0.95f, -0.08f), new Vector3(-0.72f, 0.6f, -0.08f), 0.025f, 6, Pal.Steel);
            k.Box(new Vector3(-0.72f, 0.48f, 0.04f), new Vector3(0.26f, 0.38f, 0.42f), Pal.SteelDark, 0.03f).Rod(new Vector3(-0.62f, 0.52f, 0.04f), new Vector3(-0.47f, 0.52f, 0.04f), 0.09f, 10, Pal.Steel);

            k.Box(new Vector3(-1.36f, 0.48f, 0.33f), new Vector3(0.16f, 0.42f, 0.22f), Pal.Charcoal, 0.025f);
            k.Box(new Vector3(-1.445f, 0.57f, 0.33f), new Vector3(0.02f, 0.14f, 0.16f), Pal.GlowBlue);
            k.Cyl(new Vector3(-1.38f, 0.28f, -0.36f), 0.02f, 0.02f, 0.52f, 6, Pal.SteelDark);
            k.Arrow(new Vector3(-0.66f, 0.285f, -0.32f), 0, 0.2f, Pal.Green);
            k.Arrow(new Vector3(-0.66f, 0.285f, 0.34f), 0, 0.2f, Pal.Orange);
            return k.Build("Forno " + bp.name, parent);
        }
    }
}
