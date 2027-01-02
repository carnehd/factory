using System;
using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// O que está dentro do mapa da linha (LineMap): uma linha em ziguezague com um troço de cada tipo de tapete, uma máquina
    /// de cada tipo, os quatro cruzamentos e os quatro elevadores, e ao fundo o armazém com uma carga de cada matéria-prima.
    /// São os modelos do jogo, parados; só os tapetes andam e levam peças de um lado ao outro de cada troço.
    /// A linha desenha-se a andar: há uma célula "seguinte" e um sentido, e cada coisa que se põe avança-os.
    /// </summary>
    public sealed class LineShow
    {
        sealed class NoHost : IMachineHost
        {
            public bool TryReserveOut(int slot, PartItem item) => false;
            public void PushOut(int slot, PartItem item) { }
        }

        /// <summary>Um tapete com as peças que leva. As peças dão a volta: chegam ao fim e aparecem no princípio.</summary>
        sealed class Run
        {
            public RealBelt belt;
            public Transform parent;
            public readonly List<(Transform t, float lift)> parts = new List<(Transform, float)>();
            public float s;
        }

        /// <summary>Metros por segundo dos tapetes, e de quantos em quantos metros vai uma peça.</summary>
        const float Speed = 0.7f, Gap = 2.4f;
        /// <summary>Espessura da laje por baixo dos tapetes do andar de cima.</summary>
        const float Slab = 0.18f;

        public readonly Transform t;
        readonly Transform[] floors = new Transform[2];
        readonly List<Run> runs = new List<Run>();
        readonly HashSet<Vector3Int> taken = new HashSet<Vector3Int>();
        readonly List<Vector2Int> high = new List<Vector2Int>();
        readonly NoHost host = new NoHost();
        readonly List<(PartShape shape, Material[] mats)> samples = new List<(PartShape, Material[])>();

        /// <summary>O que não se conseguiu montar, e porquê.</summary>
        public readonly List<string> Wrong = new List<string>();
        /// <summary>Cada coisa que lá está, pelo nome que tem no jogo. Os tapetes vêm com o tipo no nome.</summary>
        public readonly List<(string name, Transform t)> Things = new List<(string, Transform)>();
        /// <summary>Tipos de tapete que a linha tem, pela ordem em que aparecem.</summary>
        public readonly List<ConveyorKind> Kinds = new List<ConveyorKind>();
        /// <summary>O armazém, ao fundo.</summary>
        public Transform Store { get; private set; }
        /// <summary>O chão que isto tudo ocupa, a contar do canto do mapa.</summary>
        public Rect Area { get; private set; }
        /// <summary>De onde se vê tudo ao abrir.</summary>
        public (Vector3 pivot, float dist, float yaw, float pitch) Eye { get; private set; }
        public int Pieces { get; private set; }
        /// <summary>Metros de tapete, somados.</summary>
        public float Metres { get; private set; }

        // ---------- A andar pela linha ----------

        Vector2Int c, last;
        int d = 1, lv;
        ConveyorKind kind = ConveyorKind.Atual;
        readonly List<Vector2Int> run = new List<Vector2Int>();
        bool open;

        Vector2Int Fwd => Dir.Cell(d);
        Vector2Int Right => Dir.Cell(d + 1);
        /// <summary>Uma célula dita a partir de outra: dx para a direita de quem anda, dz para a frente.</summary>
        Vector2Int Loc(Vector2Int o, int dx, int dz) => o + Right * dx + Fwd * dz;
        static Vector3 P(Vector2Int cell) => new Vector3(cell.x, 0, cell.y);

        public LineShow(Transform stage)
        {
            // Desenhada a começar à esquerda e a crescer para a frente; virada, a entrada fica à direita e o armazém ao fundo.
            t = new GameObject("Linha de montagem").transform;
            t.SetParent(stage, false);
            t.localRotation = Quaternion.Euler(0, 180, 0);
            for (int i = 0; i < 2; i++)
            {
                floors[i] = new GameObject(i == 0 ? "Rés do chão" : "Andar de cima").transform;
                floors[i].SetParent(t, false);
                floors[i].localPosition = Vector3.up * (i * Lift.LevelHeight);
            }
            Samples();
            Line();
            Flush();
            Deck();
            var line = Bounds(t);
            Stock(line);
            var all = Bounds(t);
            Vector3 corner = stage.position;
            Area = Rect.MinMaxRect(all.min.x - corner.x, all.min.z - corner.z, all.max.x - corner.x, all.max.z - corner.z);
            Vector3 mid = line.center - corner;
            Eye = (new Vector3(mid.x, 0.6f, mid.z + 1), 30, 32, 38);
        }

        /// <summary>A linha toda, do princípio ao fim. Desenhada primeiro num protótipo que confirma que nada se sobrepõe.</summary>
        void Line()
        {
            // 1. Tapete simples: a entrada, três braços e a ponte.
            Entry();
            Use(ConveyorKind.Atual);
            B(3); Arm("Máquina de cortar", new ToolStep { type = ToolType.Lamina, offcut = Offcut.Saida1, tilt = 90, yaw = 90 }, 0);
            B(2); Arm("Máquina de furar", new ToolStep { type = ToolType.Broca, diameter = 0.06f }, 1);
            B(2); Arm("Torno", new ToolStep { type = ToolType.Torno }, 2);
            B(2); Put("Cruzamento em ponte", 3, 7, 0, h => Crossover.Look(CrossKind.Ponte, h));
            Side(last, -2, 2, false, false);

            // 2. Tela de borracha: três braços, e os elevadores de mesa e de garfos.
            Use(ConveyorKind.Borracha);
            B(3); T(1, 3); T(1, 2);
            Arm("Fresa", new ToolStep { type = ToolType.Fresa, diameter = 0.05f }, 3);
            B(2); Arm("Prensa", new ToolStep { type = ToolType.Prensa }, 4);
            B(2); Arm("Máquina de dobrar", new ToolStep { type = ToolType.Dobrar }, 5);
            B(3); Lifting("Elevador de mesa", LiftKind.Mesa, 1, false);
            B(4); Lifting("Elevador de garfos", LiftKind.Garfos, 2, true);

            // 3. Rolos de aço: três braços, o mini elevador e o cruzamento com vez.
            Use(ConveyorKind.Rolos);
            B(3); T(-1, 4); T(-1, 2);
            Arm("Lixadora", new ToolStep { type = ToolType.Lixa }, 0);
            B(2); Arm("Máquina de polir", new ToolStep { type = ToolType.Polir }, 1);
            B(2); Arm("Máquina de rodar", new ToolStep { type = ToolType.Rotador }, 2);
            B(2); Put("Mini elevador", 1, 3, 0, h => Crossover.Look(CrossKind.Elevador, h));
            Side(last, -2, 2, false, false);
            B(2); Put("Cruzamento com vez", 0, 1, 0, h => Crossover.Look(CrossKind.Vez, h), true);
            Side(last, -2, -1, false, true);
            Side(last, 1, 2, true, false);
            B(2);

            // 4. Roldanas: mesa rotativa, inspeção, pulmão e prato giratório.
            Use(ConveyorKind.Roldanas);
            B(3); T(1, 3); T(1, 2);
            Put("Mesa rotativa", 0, 1, 0, h => RealTurner.Make(h, 1));
            B(2); Put("Inspeção", 0, 1, 0, h => RealInspector.Make(h).stop.SetActive(false));
            B(2); Put("Pulmão", 0, 3, 0, h => BufferRack.Look(RackSize.First, h));
            B(2); Put("Cruzamento de prato", 0, 1, 0, h => Crossover.Look(CrossKind.Prato, h));
            Side(last, -2, -1, false, false);
            Side(last, 1, 2, false, false);
            B(2);

            // 5. Lâminas de aço: os dois fornos e a espiral.
            Use(ConveyorKind.Laminas);
            B(6); T(-1, 4); T(-1, 2);
            Machine("Forno de vidro", 0, 1, 0, Bp("Forno de vidro", 3, new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro }));
            B(2); Machine("Forno de passar", 1, 2, 0, Bp("Forno de passar", 4, new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro, through = true }));
            B(7); Lifting("Elevador em espiral", LiftKind.Espiral, 4, false);

            // 6. Malha de arame, primeiro no andar de cima: a rampa, a máquina de arrefecer e o jato de água.
            Use(ConveyorKind.Malha);
            B(3); T(1, 3); T(1, 2);
            Lifting("Elevador de rampas", LiftKind.Rampas, 5, true);
            B(2); Put("Máquina de arrefecer vidro", 0, 2, 0, h => GlassPlant.Look(PlantKind.Arrefecer, h));
            B(2); Machine("Jato de água", 1, 3, 1, new MachineBlueprint { name = "Jato de água", color = 5, cell = MachineKind.Jato, steps = { new ToolStep { type = ToolType.Fresa, mill = MillMode.Recorte, diameter = 0.01f } } });
            B(2); T(-1, 4); T(-1, 2);
            Machine("Broca de diamante", 1, 3, 1, new MachineBlueprint { name = "Broca de diamante", color = 0, cell = MachineKind.Diamante, steps = { new ToolStep { type = ToolType.Broca, ring = true, diameter = 0.06f } } });

            // 7. Modular azul: pintura, montagem, controlo final e as três saídas dele.
            Use(ConveyorKind.Modular);
            B(2); Machine("Cabine de pintura", 0, 2, 0, MachineBlueprint.Booth(1));
            Vector2Int booth = last;
            B(4); Machine("Máquina de montar", 0, 1, 0, Bp("Máquina de montar", 1, new ToolStep { type = ToolType.Junta, fixing = Fixing.Cola, claw = Claw.Dedos }));
            Belt(new[] { Loc(last, -1, -2), Loc(last, -1, -1) }, 0, false, false, kind);
            B(3); Put("Controlo final", 1, 2, 0, h => Checker.Look(h));
            var (org, on, way) = (last, c, d);
            // Stock, à esquerda: vai dar à máquina de reciclar vidro.
            c = Loc(org, -2, 0); d = (way + 3) & 3;
            B(2); Put("Máquina de reciclar vidro", 0, 2, 0, h => GlassPlant.Look(PlantKind.Reciclar, h));
            // Erradas, à direita: vão para o lixo.
            d = way; c = Loc(org, 2, 0); d = (way + 1) & 3;
            B(2); Put("Lixo", 0, 1, 0, h => RealBin.Make(h));
            // Vender, em frente: a entrega.
            (c, d) = (on, way);
            B(3); Put("Entrega", 0, 2, 0, h =>
            {
                var end = new Delivery(h, Vector2Int.zero, 0);
                end.go.transform.localPosition = Vector3.zero;
                end.go.transform.localRotation = Dir.Yaw(3);
            });

            // As tintas, ao lado da cabine e sem tubos: misturadora, depósito e bomba.
            d = way;
            Alone("Misturadora de tinta", Loc(booth, 2, -1), h => Vat.Look(VatKind.Misturadora, h));
            Alone("Depósito de tinta", Loc(booth, 2, 2), h => Vat.Look(VatKind.Depósito, h));
            Alone("Bomba de tinta", Loc(booth, 2, 4), h => { foreach (var r in RealTube.Pump(h)) r.sharedMaterial = RealInk.Ready(1); });
        }

        /// <summary>Daqui em diante o tapete é deste tipo.</summary>
        void Use(ConveyorKind k)
        {
            Flush();
            kind = k;
            if (!Kinds.Contains(k)) Kinds.Add(k);
        }

        /// <summary>Mais n células de tapete, a direito.</summary>
        void B(int n)
        {
            for (int i = 0; i < n; i++)
            {
                Take(c, lv, "tapete");
                run.Add(c);
                if (lv > 0) high.Add(c);
                c += Fwd;
            }
        }

        /// <summary>Vira na última célula posta, que passa a ser um canto, e põe mais n. turn: 1 para a direita, -1 para a esquerda.</summary>
        void T(int turn, int n)
        {
            c -= Fwd;
            d = (d + turn) & 3;
            c += Fwd;
            B(n);
        }

        /// <summary>Acaba o tapete que se vinha a pôr.</summary>
        void Flush(bool openEnd = false)
        {
            if (run.Count > 0) Belt(run.ToArray(), lv, open, openEnd, kind);
            run.Clear();
            open = false;
        }

        void Take(Vector2Int cell, int level, string what)
        {
            if (!taken.Add(new Vector3Int(cell.x, level, cell.y))) Wrong.Add($"{what} em cima de outra coisa na célula {cell.x}, {cell.y}");
        }

        void Belt(IReadOnlyList<Vector2Int> cells, int level, bool openStart, bool openEnd, ConveyorKind k)
        {
            if (cells.Count < 2) { Wrong.Add($"tapete de uma célula só em {cells[0]}"); return; }
            try
            {
                var r = new Run { belt = new RealBelt(cells, floors[level], openStart, openEnd, k), parent = floors[level] };
                r.belt.t.name = "Tapete " + Conveyor.Names[(int)k];
                Things.Add((r.belt.t.name, r.belt.t));
                Metres += r.belt.Length;
                // Em cada tapete as peças começam noutro sítio, para não andarem todas a par.
                int n = Mathf.Max(1, Mathf.FloorToInt(r.belt.Length / Gap));
                for (int i = 0; i < n; i++)
                {
                    var (shape, mats) = samples[Pieces++ % samples.Count];
                    var p = Kit.Show("Peça", r.parent, shape.Mesh, mats).transform;
                    p.localScale = Vector3.one * PartItem.Scale;
                    r.parts.Add((p, BeltPath.Top + shape.size.y * 0.5f * PartItem.Scale));
                }
                r.s = runs.Count * 0.37f % 1 * Gap;
                Set(r);
                runs.Add(r);
            }
            catch (Exception e) { Wrong.Add($"tapete {k}: {e.Message}"); Debug.LogException(e); }
        }

        /// <summary>Um tapete atravessado: de dx = from a dx = to, a andar para a direita de quem vai na linha.</summary>
        void Side(Vector2Int org, int from, int to, bool openStart, bool openEnd)
        {
            var cells = new List<Vector2Int>();
            for (int x = from; x <= to; x++)
            {
                cells.Add(Loc(org, x, 0));
                // O meio é do cruzamento, que já o tem por sua conta.
                if (x != 0) Take(Loc(org, x, 0), 0, "tapete atravessado");
            }
            Belt(cells, 0, openStart, openEnd, kind);
        }

        /// <summary>Põe uma coisa na linha, virada para onde se anda.</summary>
        /// <param name="o">Células entre a primeira que ela ocupa e a que lhe serve de origem.</param>
        /// <param name="len">Células que ocupa ao comprido.</param>
        /// <param name="shift">Quantas células a saída fica mais para a direita do que a entrada.</param>
        /// <param name="rollers">Os tapetes encostam-lhe sem chumaceiras, como num cruzamento de rolos.</param>
        Transform Put(string name, int o, int len, int shift, Action<Transform> build, bool rollers = false, int level = -1)
        {
            Flush(rollers);
            last = c + Fwd * o;
            for (int i = 0; i < len; i++) Take(c + Fwd * i, level < 0 ? lv : 0, name);
            var h = Hold(name, last, level < 0 ? lv : level);
            try { build(h); }
            catch (Exception e) { Wrong.Add($"{name}: {e.Message}"); Debug.LogException(e); }
            c = Loc(c, shift, len);
            open = rollers;
            return h;
        }

        /// <summary>Uma coisa fora da linha, virada como ela.</summary>
        void Alone(string name, Vector2Int cell, Action<Transform> build)
        {
            Take(cell, 0, name);
            var h = Hold(name, cell, 0);
            try { build(h); }
            catch (Exception e) { Wrong.Add($"{name}: {e.Message}"); Debug.LogException(e); }
        }

        Transform Hold(string name, Vector2Int cell, int level)
        {
            var h = new GameObject(name).transform;
            h.SetParent(floors[level], false);
            h.localPosition = P(cell);
            h.localRotation = Dir.Yaw(d);
            Things.Add((name, h));
            return h;
        }

        /// <summary>Um elevador de dois níveis, que ocupa len células ao comprido. Sobe para o andar de cima, ou desce dele.</summary>
        void Lifting(string name, LiftKind k, int len, bool down)
        {
            Put(name, 0, len, 0, h => Lift.Make(k, 2, down, h, new Vector3(0, 0, (len - 1) * 0.5f), 0), level: 0);
            for (int i = 1; i <= len; i++) Take(c - Fwd * i, 1, name);
            lv = down ? 0 : 1;
        }

        static MachineBlueprint Bp(string name, int color, ToolStep step) => new MachineBlueprint { name = name, color = color, steps = { step } };

        void Arm(string name, ToolStep step, int color) => Machine(name, 0, 1, 0, Bp(name, color, step));

        void Machine(string name, int o, int len, int shift, MachineBlueprint bp) => Put(name, o, len, shift, h =>
        {
            var step = bp.steps[0];
            // A broca e a fresa só ganham a ponta quando trabalham: aqui põe-se à mão, e depois o braço descansa.
            if (!bp.IsGlass && step.type is ToolType.Broca or ToolType.Fresa)
            {
                var body = MachineModel.Body(bp, h);
                var arm = RobotArm.For(bp, h);
                var tool = new ToolVisual(step, h, Substance.Madeira);
                tool.Pose(PartShape.Raw(RawForm.Cubo), 0, arm);
                arm.Mark();
                tool.Rest(arm, 1);
                arm.Dress();
                MachineModel.Lamp(bp, body.transform, 0);
            }
            else new MachineCore(bp, h, host).Dress();
        });

        /// <summary>A estação de entrada, encostada ao princípio do tapete, com uma empilhadora parada à frente.</summary>
        void Entry()
        {
            var h = new GameObject("Estação de entrada").transform;
            h.SetParent(floors[0], false);
            h.localPosition = P(c) - Dir.World(d) * 1.5f;
            h.localRotation = Dir.Yaw(d);
            Things.Add((h.name, h));
            for (int x = -1; x <= 1; x++) for (int z = -2; z <= -1; z++) Take(Loc(c, x, z), 0, h.name);
            try { new RealEntry(h).Show(0); }
            catch (Exception e) { Wrong.Add($"{h.name}: {e.Message}"); Debug.LogException(e); }

            var park = new GameObject("Empilhadora").transform;
            park.SetParent(floors[0], false);
            park.localPosition = P(c) - Dir.World(d) * 5 + Dir.World(d + 1) * 2.5f;
            park.localRotation = Dir.Yaw(d) * Quaternion.Euler(0, 35, 0);
            Things.Add((park.name, park));
            try { new RealTruck(park, true); }
            catch (Exception e) { Wrong.Add($"{park.name}: {e.Message}"); Debug.LogException(e); }
        }

        /// <summary>As peças que andam nos tapetes: uma de cada forma e material que o jogo sabe fazer.</summary>
        void Samples()
        {
            foreach (var (form, of) in new[]
            {
                (RawForm.Cubo, Substance.Madeira), (RawForm.Barra, Substance.Ferro), (RawForm.Cilindro, Substance.Alumínio), (RawForm.Tábua, Substance.Madeira),
                (RawForm.Cubo, Substance.Vidro), (RawForm.Varão, Substance.Ferro), (RawForm.Chapa, Substance.Alumínio), (RawForm.Cilindro, Substance.Madeira),
                (RawForm.Cubo, Substance.Ferro), (RawForm.Barra, Substance.Alumínio), (RawForm.Chapa, Substance.Vidro)
            })
                try
                {
                    var s = PartShape.Raw(new RawKind(form, of));
                    if (s.Mesh) samples.Add((s, Mats.ForShape(s)));
                }
                catch (Exception e) { Wrong.Add($"peça {form} de {of}: {e.Message}"); }
            if (samples.Count == 0) { var s = PartShape.Raw(RawForm.Cubo); samples.Add((s, Mats.ForShape(s))); }
        }

        /// <summary>A laje e os pilares por baixo dos tapetes do andar de cima.</summary>
        void Deck()
        {
            if (high.Count == 0) return;
            var k = new Kit();
            float top = Lift.LevelHeight;
            for (int i = 0; i < high.Count; i++)
            {
                Vector3 p = P(high[i]);
                k.Box(p + Vector3.up * (top - Slab * 0.5f), new Vector3(1, Slab, 1), Pal.Concrete);
                // Um pilar sim, um não, e nunca onde há alguma coisa no chão.
                if (i % 2 == 0 && !taken.Contains(new Vector3Int(high[i].x, 0, high[i].y)))
                    k.Box(p + Vector3.up * (top - Slab) * 0.5f, new Vector3(0.16f, top - Slab, 0.16f), Pal.SteelDark);
            }
            var slab = k.Build("Laje", floors[0]).transform;
            Things.Add(("Laje", slab));
        }

        /// <summary>O armazém, para lá do fim da linha e encostado à parede do fundo: onze estantes com todas as matérias-primas.</summary>
        void Stock(Bounds line)
        {
            Store = new GameObject("Armazém").transform;
            Store.SetParent(t.parent, false);
            // As duas filas ficam ao comprido da parede, com a de trás do lado dela.
            Store.localRotation = Quaternion.Euler(0, -90, 0);
            try { new RealStore(Store); }
            catch (Exception e) { Wrong.Add($"Armazém: {e.Message}"); Debug.LogException(e); return; }
            var b = Bounds(Store);
            Store.position += new Vector3(line.center.x - b.center.x, 0, line.max.z + 3.5f - b.min.z);
            Store.SetParent(t, true);
            Things.Add(("Armazém", Store));
        }

        /// <summary>O espaço que ocupa o que se vê.</summary>
        public static Bounds Bounds(Transform root)
        {
            var b = new Bounds(root.position, Vector3.zero);
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || !(r is MeshRenderer)) continue;
                if (any) b.Encapsulate(r.bounds); else b = r.bounds;
                any = true;
            }
            return b;
        }

        // ---------- A andar ----------

        public void Tick(float dt, Camera cam)
        {
            foreach (var r in runs)
            {
                r.belt.Move(Speed * dt);
                r.s += Speed * dt;
                Set(r);
            }
        }

        void Set(Run r)
        {
            float length = r.belt.Length;
            for (int i = 0; i < r.parts.Count; i++)
            {
                var (p, lift) = r.parts[i];
                r.belt.At(Mathf.Repeat(r.s + i * length / r.parts.Count, length), out var at, out _, out var fwd);
                p.localPosition = at + Vector3.up * lift;
                p.localRotation = Quaternion.LookRotation(fwd, Vector3.up);
            }
        }
    }
}
