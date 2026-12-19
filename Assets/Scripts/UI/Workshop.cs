using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Oficina: o jogador desenha uma máquina à volta de uma peça de teste.
    /// Cada passo é uma ferramenta que se arrasta e inclina livremente em 3D.
    /// </summary>
    public sealed class Workshop : IMachineHost
    {
        public static readonly Vector3 Stage = new Vector3(400, 0, 0);
        const float S = PartItem.Scale;

        readonly Game game;
        readonly Transform stage;
        public bool IsOpen { get; private set; }
        public MachineBlueprint Draft { get; private set; }
        public int Selected { get; private set; } = -1;
        public bool Testing => test != null;
        RawKind raw;
        /// <summary>Forno de onde vem a peça de teste, quando é de vidro.</summary>
        MachineBlueprint glassFrom;
        /// <summary>Passos guardados ao trocar de tipo de máquina, para nada se perder.</summary>
        readonly Dictionary<MachineKind, List<ToolStep>> otherKinds = new Dictionary<MachineKind, List<ToolStep>>();
        JointResult joint;
        /// <summary>Peças de exemplo, só para se ver o movimento de uma montagem.</summary>
        PartShape first, second;
        Assembly joiner;
        Vector3 joinHandle;
        const float Apart = 0.22f;
        bool isNew;

        // Vista 3D
        GameObject body;
        string bodyKey, toolKey;
        bool exitView;
        ToolVisual tool;
        ToolStep shownStep;
        RobotArm arm;
        PartItem main, offcut;
        readonly Transform guide;
        GameObject guideShape;
        readonly List<PartShape> temp = new List<PartShape>();
        readonly List<(PartShape input, StepResult result)> chain = new List<(PartShape, StepResult)>();
        MachineCore test;
        float testDelay, secondDelay;

        // Interface
        VisualElement ui, stepList, props, handles, moveHandle, aimHandle, swatches, rawRow;
        VisualElement drawing, joinPanel, matRow, placedChip;
        TextField nameField;
        Label price, rate, count, stats, match, warning, orderName;
        Button testButton, deleteButton, saveButton;
        readonly Dictionary<ToolType, Button> toolButtons = new Dictionary<ToolType, Button>();

        public Workshop(Game game)
        {
            this.game = game;
            stage = new GameObject("Oficina").transform;
            stage.position = Stage;
            BuildStage();
            guide = new GameObject("Guia").transform;
            guide.SetParent(stage, false);
            stage.gameObject.SetActive(false);
        }

        void BuildStage()
        {
            var k = new Kit();
            k.Cyl(new Vector3(0, -0.3f, 0), 7.2f, 7f, 0.28f, 48, Pal.Navy);
            for (int i = -6; i <= 6; i++)
            {
                float half = Mathf.Sqrt(49 - i * i) * 0.97f, w = i % 3 == 0 ? 0.022f : 0.009f;
                k.Box(new Vector3(i, -0.012f, 0), new Vector3(w, 0.008f, half * 2), Pal.Blue);
                k.Box(new Vector3(0, -0.012f, i), new Vector3(half * 2, 0.008f, w), Pal.Blue);
            }
            k.Arrow(new Vector3(0, 0.0f, -1), 0, 0.6f, Pal.Green);
            k.Arrow(new Vector3(0, 0.0f, 1), 0, 0.6f, Pal.Orange);
            // Quase limpo: com manchas, o chão azul parecia nublado por trás das máquinas.
            var clean = new Material(Mats.Matte);
            clean.SetFloat("_Dirt", 0.04f);
            clean.SetFloat("_Uneven", 0.05f);
            k.Build("Base", stage).GetComponent<MeshRenderer>().sharedMaterial = clean;
        }

        // ---------- Abrir e fechar ----------

        public void Open(MachineBlueprint bp)
        {
            isNew = bp == null;
            Draft = isNew ? new MachineBlueprint { color = game.library.items.Count % Pal.MachineColors.Length } : bp.Clone(false);
            IsOpen = true;
            stage.gameObject.SetActive(true);
            raw = game.orders.Current.raw;
            glassFrom = null;
            otherKinds.Clear();
            var order = game.orders.Current;
            // Uma encomenda de peças juntas começa pela montagem. Quem ainda não tem as peças troca para o braço robô.
            if (isNew && order.join != null) Draft.steps.Add(NewJoint());
            // Uma encomenda de vidro começa pelo forno; para a furar ou cortar usa-se o vidro de um forno já feito.
            if (isNew && raw == RawKind.Sand) Draft.steps.Add(NewMold());
            if (Draft.Kind == MachineKind.Braço && raw == RawKind.Sand) { raw = RawForm.Cubo; glassFrom = game.library.items.Find(b => b.IsFurnace); }
            Selected = Draft.steps.Count > 0 ? 0 : -1;
            ui.style.display = DisplayStyle.Flex;
            nameField.SetValueWithoutNotify(Draft.name);
            deleteButton.SetEnabled(!isNew);
            orderName.text = "Pedido: " + order.title;
            ShowPlaced();
            RebuildPanels();
            Refresh();
        }

        public void Close()
        {
            StopTest();
            IsOpen = false;
            bodyKey = null;
            ui.style.display = DisplayStyle.None;
            stage.gameObject.SetActive(false);
        }

        void Save(bool copy)
        {
            if (Draft.steps.Count == 0) { game.hud.Toast("Junta pelo menos uma ferramenta.", true); return; }
            var b = Draft.Clone(copy);
            if (string.IsNullOrWhiteSpace(b.name)) b.name = "Máquina sem nome";
            if (copy) b.name += " (cópia)";
            game.CloseWorkshop(b);
        }

        // ---------- Braço robô ou forno ----------

        static ToolStep NewMold() => new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro };

        ToolStep NewJoint()
        {
            var parts = game.orders.Current.parts;
            return new ToolStep { type = ToolType.Junta, fixing = parts != null && parts[0].Has(Substance.Ferro) && parts[1].Has(Substance.Ferro) ? Fixing.Solda : Fixing.Cola };
        }

        void SetKind(MachineKind kind)
        {
            if (Draft.Kind == kind) return;
            otherKinds[Draft.Kind] = Draft.steps;
            Draft.steps = otherKinds.TryGetValue(kind, out var kept) ? kept : new List<ToolStep>();
            if (Draft.steps.Count == 0 && kind != MachineKind.Braço) Draft.steps.Add(kind == MachineKind.Forno ? NewMold() : NewJoint());
            Selected = Draft.steps.Count - 1;
            if (kind != MachineKind.Forno && raw == RawKind.Sand) raw = RawForm.Cubo;
            Changed(true);
        }

        // ---------- Peças de exemplo da montagem ----------

        // A máquina só sabe o movimento. Estas peças mudam com ele, para se ver sempre o que o braço faz.
        static readonly Dictionary<(JointFace, Fixing), PartShape> seconds = new Dictionary<(JointFace, Fixing), PartShape>();
        const float PinWide = 0.16f, PinLong = 0.25f;

        static Substance SampleOf(ToolStep s) => s.fixing == Fixing.Solda ? Substance.Ferro : Substance.Madeira;

        static PartShape SampleFirst(ToolStep s)
        {
            const int paint = FaceTag.FirstPaint + 4;
            bool top = s.face == JointFace.Topo;
            float Room(float shift) => Mathf.Clamp(2 * Mathf.Abs(shift) + 0.4f, 0.6f, 1.45f);
            float x = Room(s.shiftA), y = top ? 0.4f : Mathf.Max(0.6f, s.shiftB + 0.4f), z = top ? Room(s.shiftB) : 0.4f;
            var polys = Solid.Box(x, y, z, paint);
            if (s.fixing == Fixing.Encaixe)
            {
                Vector3 n = Joint.Normal(s.face), at = top ? new Vector3(s.shiftA, 0, s.shiftB) : new Vector3(s.shiftA, s.shiftB + 0.15f - y * 0.5f, 0);
                polys = Solid.SubtractConvex(polys, Solid.Cylinder(new V3d(at - n * 0.5f), new V3d(at + n * 0.5f), PinWide * 0.5f + 0.01f, 16, paint), paint);
            }
            return new PartShape(polys, out _, SampleOf(s));
        }

        static PartShape SampleSecond(ToolStep s)
        {
            if (!seconds.TryGetValue((s.face, s.fixing), out var shape))
            {
                const int paint = FaceTag.FirstPaint + 1;
                bool top = s.face == JointFace.Topo;
                var m = SampleOf(s);
                var parts = new List<SolidPart> { new SolidPart(top ? Solid.Box(0.3, 0.3, 0.45, paint) : Solid.Box(0.4, 0.3, 0.25, paint), m) };
                if (s.fixing == Fixing.Encaixe)
                {
                    Vector3 n = Joint.Normal(s.face) * -1;
                    float half = top ? 0.15f : 0.125f;
                    parts.Add(new SolidPart(Solid.Cylinder(new V3d(n * half), new V3d(n * (half + PinLong)), PinWide * 0.5f, 24, paint), m));
                }
                seconds[(s.face, s.fixing)] = shape = new PartShape(parts, out _);
            }
            // De lado, o pino só aponta para o furo depois de a peça rodar.
            return s.fixing == Fixing.Encaixe && s.face != JointFace.Topo ? Processor.Turned(shape, -s.turn) : shape;
        }

        /// <summary>O que entra na máquina durante o desenho e o teste.</summary>
        PartShape TestPiece() => Draft.IsFurnace ? PartShape.Raw(RawKind.Sand)
            : glassFrom != null ? Processor.ApplyCached(PartShape.Raw(RawKind.Sand), glassFrom.steps[0]).main
            : PartShape.Raw(raw);

        // ---------- Passos ----------

        public void AddTool(ToolType type)
        {
            if (Draft.steps.Count >= MachineBlueprint.MaxSteps) { game.hud.Toast($"Uma máquina leva até {MachineBlueprint.MaxSteps} ferramentas.", true); return; }
            var s = new ToolStep { type = type };
            if (type == ToolType.Prensa) s.amount = 0.6f;
            // Entra logo a seguir ao passo escolhido.
            Selected = Selected < 0 ? 0 : Selected + 1;
            Draft.steps.Insert(Selected, s);
            Changed(true);
        }

        void MoveStep(int i, int by)
        {
            int j = i + by;
            if (j < 0 || j >= Draft.steps.Count) return;
            (Draft.steps[i], Draft.steps[j]) = (Draft.steps[j], Draft.steps[i]);
            Selected = j;
            Changed(true);
        }

        void RemoveStep(int i)
        {
            Draft.steps.RemoveAt(i);
            Selected = Mathf.Min(Selected, Draft.steps.Count - 1);
            Changed(true);
        }

        public void Select(int i)
        {
            Selected = i;
            Changed(true);
        }

        /// <summary>Chamado depois de qualquer alteração ao desenho.</summary>
        public void Changed(bool panels)
        {
            StopTest();
            if (panels) RebuildPanels();
            Refresh();
        }

        // ---------- Vista 3D ----------

        void Refresh()
        {
            foreach (var s in temp) s.ReleaseMesh();
            temp.Clear();
            chain.Clear();
            joint = null;
            if (Draft.IsAssembler)
            {
                first = SampleFirst(Draft.steps[0]);
                second = SampleSecond(Draft.steps[0]);
                joint = Joint.Make(first, second, Draft.steps[0]);
                temp.Add(first);
                temp.Add(joint.main);
            }
            var shape = Draft.IsAssembler ? joint.main : TestPiece();
            foreach (var s in Draft.steps)
            {
                if (joint != null) break;
                var r = Processor.Apply(shape, s);
                if (!r.missed) { temp.Add(r.main); if (r.offcut != null) temp.Add(r.offcut); }
                chain.Add((shape, r));
                shape = r.main;
            }
            ShowBody();
            ShowStep();
            ShowStats(shape);
        }

        void ShowBody()
        {
            if (Draft.IsFurnace != exitView) game.rig.FaceWorkshopExit(exitView = Draft.IsFurnace);
            string key = Draft.color + "|" + Draft.UsesSecondOutlet + "|" + Draft.Kind + (Draft.IsAssembler ? "|" + Draft.steps[0].fixing : "");
            if (key == bodyKey && body) return;
            bodyKey = key;
            ClearBody();
            body = MachineModel.Body(Draft, stage);
            arm = RobotArm.For(Draft, body.transform);
            if (Draft.IsAssembler)
            {
                joiner = new Assembly(Draft.steps[0], body.transform, arm);
                new Kit().Arrow(new Vector3(-1, 0, -1), 0, 0.6f, Pal.Green).Arrow(new Vector3(-2, 0, 0), 90, 0.6f, Pal.Green).Build("Entradas", body.transform);
            }
            if (!Draft.IsFurnace) return;
            // Mesas para mostrar a areia que entra e o vidro que sai.
            var k = new Kit();
            foreach (int z in new[] { -1, 1 })
            {
                k.Box(new Vector3(0, BeltPath.Top - 0.03f, z * 1.05f), new Vector3(0.8f, 0.06f, 0.8f), Pal.Steel, 0.02f);
                k.Cyl(new Vector3(0, 0, z * 1.05f), 0.16f, 0.07f, BeltPath.Top - 0.05f, 10, Pal.SteelDark);
            }
            k.Build("Mesas", body.transform);
        }

        void ClearBody()
        {
            joiner?.Destroy();
            joiner = null;
            if (body) Kit.DestroyTree(body);
            body = null;
        }

        /// <summary>As duas peças a juntar, afastadas, com a mancha de contacto a verde ou a vermelho.</summary>
        void ShowJoint()
        {
            if (tool != null) { Kit.DestroyTree(tool.root); tool = null; }
            ShowGuide(null);
            var step = Draft.steps[0];
            if (main == null) main = new PartItem(first, stage);
            if (offcut == null) offcut = new PartItem(second, stage);
            main.t.gameObject.SetActive(true);
            offcut.t.gameObject.SetActive(true);
            main.SetShape(first);
            offcut.SetShape(joint.second);
            main.t.localPosition = ToolVisual.Center(main.Shape);
            main.t.localRotation = Quaternion.identity;
            joiner.Preview(main, offcut, joint, Apart);
            joinHandle = offcut.t.localPosition;
            if (joint.patches.Count == 0) return;
            var k = new Kit();
            foreach (var p in joint.patches)
            {
                // Vê-se dos dois lados, um pouco acima da superfície.
                Vector3 n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized * 0.006f;
                k.Face(Pal.Green, Array.ConvertAll(p, v => v + n));
                var back = Array.ConvertAll(p, v => v - n);
                Array.Reverse(back);
                k.Face(Pal.Green, back);
            }
            guideShape = Kit.Show("Contacto", guide, k.ToMesh("Contacto", out _), Mats.Ghost(joint.Ok ? new Color(0.3f, 0.95f, 0.45f, 0.75f) : new Color(1, 0.25f, 0.2f, 0.75f)));
            guideShape.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            guideShape.transform.localPosition = joiner.BaseAt;
            guideShape.transform.localScale = Vector3.one * S;
        }

        void ShowStep()
        {
            if (Draft.IsAssembler) { ShowJoint(); return; }
            bool any = Selected >= 0 && Selected < Draft.steps.Count;
            var step = any ? Draft.steps[Selected] : null;
            string key = any ? $"{step.type}|{step.diameter}|{step.color}|{Selected}" : "";
            if (key != toolKey || step != shownStep || (tool == null) == any)
            {
                shownStep = step;
                if (tool != null) Kit.DestroyTree(tool.root);
                tool = any ? new ToolVisual(step, stage) : null;
                toolKey = key;
            }
            if (main == null) main = new PartItem(TestPiece(), stage);
            main.t.gameObject.SetActive(true);
            main.t.localRotation = Quaternion.identity;
            if (offcut != null) offcut.t.localRotation = Quaternion.identity;
            ShowGuide(step);
            if (!any)
            {
                main.SetShape(TestPiece());
                main.t.localPosition = ToolVisual.Center(main.Shape);
                if (offcut != null) offcut.t.gameObject.SetActive(false);
                arm.Reach(arm.restAt, Vector3.up);
                return;
            }
            var (input, r) = chain[Selected];
            tool.Pose(input, 0, arm, false);
            if (step.type == ToolType.Molde)
            {
                main.SetShape(r.main);
                main.t.localPosition = ToolVisual.Center(r.main) + Vector3.forward * 1.05f;
                if (offcut == null) offcut = new PartItem(input, stage);
                offcut.t.gameObject.SetActive(true);
                offcut.SetShape(input);
                offcut.t.localPosition = ToolVisual.Center(input) + Vector3.back * 1.05f;
                return;
            }
            Vector3 c = ToolVisual.Center(input);
            bool cut = step.type == ToolType.Lamina || step.type == ToolType.Broca || step.type == ToolType.Torno;
            main.SetShape(r.main);
            main.t.localPosition = cut ? c + r.mainCenter * S : ToolVisual.Center(r.main);
            bool hasOff = r.offcut != null;
            if (hasOff && offcut == null) offcut = new PartItem(r.offcut, stage);
            if (offcut == null) return;
            offcut.t.gameObject.SetActive(hasOff);
            if (!hasOff) return;
            offcut.SetShape(r.offcut);
            // As duas metades aparecem afastadas, para se ver o corte.
            offcut.t.localPosition = c + r.offcutCenter * S + step.Direction * 0.14f;
            if (step.offcut != Offcut.Lixo) return;
            var mats = new Material[r.offcut.SubmeshTags.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = Mats.Ghost(new Color(1, 0.35f, 0.25f, 0.38f));
            offcut.t.GetComponent<MeshRenderer>().sharedMaterials = mats;
        }

        /// <summary>Plano do corte ou eixo do furo, em transparente.</summary>
        void ShowGuide(ToolStep s)
        {
            if (guideShape) Kit.DestroyTree(guideShape);
            guideShape = null;
            if (s == null || (s.type != ToolType.Lamina && s.type != ToolType.Broca)) return;
            var k = new Kit();
            if (s.type == ToolType.Lamina)
            {
                k.Box(Vector3.zero, new Vector3(1.15f, 0.002f, 1.15f), Pal.Yellow);
                guideShape = Kit.Show("Plano", guide, k.ToMesh("Plano", out _), Mats.Ghost(new Color(1, 0.72f, 0.2f, 0.28f)));
            }
            else
            {
                k.Rod(Vector3.down * 0.7f, Vector3.up * 0.7f, 0.008f, 6, Pal.Yellow);
                guideShape = Kit.Show("Eixo", guide, k.ToMesh("Eixo", out _), Mats.Ghost(new Color(1, 0.72f, 0.2f, 0.8f)));
            }
            guideShape.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var input = chain[Selected].input;
            guideShape.transform.localScale = Vector3.one;
            guideShape.transform.localPosition = ToolVisual.Center(input) + Processor.ToolPoint(input, s) * S;
            guideShape.transform.localRotation = Quaternion.FromToRotation(Vector3.up, s.Direction);
        }

        void ShowStats(PartShape final)
        {
            price.text = Ui.Euro(Draft.Cost);
            rate.text = Draft.steps.Count == 0 ? "–" : Mathf.Max(1, Mathf.FloorToInt(60 / Draft.CycleTime(Draft.IsAssembler ? Substance.Madeira : TestPiece().substance))) + " por minuto";
            count.text = $"{Draft.steps.Count} de {(Draft.Kind == MachineKind.Braço ? MachineBlueprint.MaxSteps : 1)}";
            Say(stats, "");
            var o = game.orders.Current;
            if (joint != null) { ShowJointStats(o); return; }
            if (ShowPartStats(o, final)) { ShowMissed(); return; }
            // Outro material nunca serve, por mais parecida que a forma seja.
            bool material = o.MaterialOk(final);
            float best = Draft.steps.Count == 0 || !material ? 0 : final.Similarity(o.target);
            bool ok = Draft.steps.Count > 0 && o.Accepts(final);
            bool colour = o.PaintOk(final);
            for (int i = 0; i < chain.Count && material; i++)
            {
                if (chain[i].result.offcut == null || Draft.steps[i].offcut == Offcut.Lixo) continue;
                float q = chain[i].result.offcut.Similarity(o.target);
                if (q <= best) continue;
                best = q;
                colour = o.PaintOk(chain[i].result.offcut);
                ok = o.Accepts(chain[i].result.offcut);
            }
            match.text = Draft.steps.Count == 0 ? "Escolhe uma ferramenta" : !material ? $"A encomenda é de {o.target.substance.ToString().ToLower()}" : (ok ? "Serve: " : "") + $"{Mathf.FloorToInt(best * 100)}% igual" + (!ok && best >= Order.MinSimilarity && !colour ? ", falta a cor" : "");
            match.EnableInClassList("good", ok);
            ShowMissed();
        }

        /// <summary>O movimento serve para qualquer par. Se a encomenda for de peças juntas, diz-se também se dá para ela.</summary>
        void ShowJointStats(Order o)
        {
            Say(warning, joint.Ok ? "" : "Com as peças de exemplo, " + joint.problem);
            match.text = joint.Ok ? "Pronta para qualquer par que encaixe" : "Assim as peças de exemplo não se juntam";
            match.EnableInClassList("good", joint.Ok);
            if (o.parts == null) return;
            var r = Joint.Make(o.parts[0], o.parts[1], Draft.steps[0]);
            if (r.Ok && o.Accepts(r.main))
            {
                match.text = "Serve para a encomenda";
                match.EnableInClassList("good", true);
                Say(warning, "");
            }
            else Say(stats, r.Ok ? "O pedido atual quer as peças noutra posição." : "Para o pedido atual não serve: " + r.problem);
        }

        /// <summary>Numa encomenda para montar, o braço robô faz uma das peças: compara com a mais parecida.</summary>
        bool ShowPartStats(Order o, PartShape final)
        {
            if (o.parts == null) return false;
            int near = final.Similarity(o.parts[0]) >= final.Similarity(o.parts[1]) ? 0 : 1;
            bool ok = Draft.steps.Count > 0 && o.PartOk(near, final);
            match.text = $"Igual a {o.partNames[near].ToLower()}: {Mathf.FloorToInt(final.Similarity(o.parts[near]) * 100)}%" + (ok ? " (serve para juntar)" : "");
            match.EnableInClassList("good", ok);
            return true;
        }

        void ShowMissed()
        {
            var missed = new List<string>();
            for (int i = 0; i < chain.Count; i++) if (chain[i].result.missed) missed.Add((i + 1).ToString());
            string text = missed.Count == 0 ? "" : (missed.Count == 1 ? "O passo " : "Os passos ") + string.Join(", ", missed) + (missed.Count == 1 ? " não altera a peça." : " não alteram a peça.");
            if (TestPiece().substance == Substance.Vidro && Draft.steps.Exists(s => s.type == ToolType.Prensa)) text += " O vidro não se pode prensar: partia-se.";
            if (Draft.IsFurnace && Draft.steps[0].hollow && !Processor.CanBeHollow(Draft.steps[0])) text = "Para ficar oco, o vidro precisa de uma boca larga em cima.";
            Say(warning, text.Trim());
        }

        /// <summary>Um texto vazio não ocupa lugar.</summary>
        static void Say(Label l, string text)
        {
            l.text = text;
            l.style.display = text != "" ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ---------- Teste ----------

        void ToggleTest()
        {
            if (Testing) { StopTest(); Refresh(); return; }
            StartTest();
        }

        public void StartTest()
        {
            if (Draft.steps.Count == 0) { game.hud.Toast("Junta primeiro uma ferramenta.", true); return; }
            ClearBody();
            if (tool != null) { Kit.DestroyTree(tool.root); tool = null; }
            if (guideShape) { Kit.DestroyTree(guideShape); guideShape = null; }
            main.t.gameObject.SetActive(false);
            if (offcut != null) offcut.t.gameObject.SetActive(false);
            handles.style.display = DisplayStyle.None;
            test = new MachineCore(Draft.Clone(false), stage, this);
            testDelay = secondDelay = 0;
            TestText("Parar");
        }

        void StopTest()
        {
            if (test == null) return;
            test.Destroy();
            test = null;
            TestText("Testar");
        }

        void TestText(string text) => testButton.Q<Label>(className: "icon-name").text = text;

        bool IMachineHost.TryReserveOut(int slot, PartItem item) => true;
        void IMachineHost.PushOut(int slot, PartItem item) => Fx.Scrap(item, slot == 0 ? Vector3.forward : Vector3.right);

        public void Tick(bool pointerFree)
        {
            if (Testing)
            {
                test.Tick(Mathf.Min(Time.deltaTime, 0.05f));
                testDelay -= Time.deltaTime;
                if (test.HasRoom && testDelay <= 0)
                {
                    test.Receive(new PartItem(Draft.IsAssembler ? first : TestPiece(), stage));
                    testDelay = 0.5f;
                }
                secondDelay -= Time.deltaTime;
                if (test.HasRoomSecond && secondDelay <= 0)
                {
                    test.ReceiveSecond(new PartItem(second, stage), 0);
                    secondDelay = 0.5f;
                }
            }
            var mouse = Mouse.current;
            if (mouse != null && pointerFree && mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame)
                game.rig.Orbit(mouse.delta.ReadValue());
            PlaceHandles();
        }

        // ---------- Pegas sobre a vista 3D ----------

        bool HasHandles => !Testing && Selected >= 0 && Selected < Draft.steps.Count
                           && (Draft.steps[Selected].type == ToolType.Lamina || Draft.steps[Selected].type == ToolType.Broca || Draft.steps[Selected].type == ToolType.Junta);

        Vector3 StepPoint()
        {
            if (Draft.IsAssembler) return Stage + joinHandle;
            var input = chain[Selected].input;
            return Stage + ToolVisual.Center(input) + Processor.ToolPoint(input, Draft.steps[Selected]) * S;
        }

        const float AimLength = 0.85f;

        void PlaceHandles()
        {
            bool on = HasHandles;
            handles.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            Vector3 p = StepPoint();
            PutAt(moveHandle, p);
            aimHandle.style.display = Draft.IsAssembler ? DisplayStyle.None : DisplayStyle.Flex;
            if (Draft.IsAssembler) return;
            PutAt(aimHandle, p + Draft.steps[Selected].Direction * AimLength);
        }

        void PutAt(VisualElement e, Vector3 w)
        {
            if (e.panel == null) return;
            Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(e.panel, w, game.rig.cam);
            e.style.left = p.x;
            e.style.top = p.y;
        }

        Ray PanelRay(Vector2 panelPos)
        {
            var size = ui.panel.visualTree.layout.size;
            return game.rig.cam.ViewportPointToRay(new Vector3(panelPos.x / size.x, 1 - panelPos.y / size.y, 0));
        }

        /// <summary>Desliza a peça 2 ao longo da face onde vai encostar.</summary>
        void DragJoint(Vector2 panelPos, bool fine)
        {
            var s = Draft.steps[0];
            var ray = PanelRay(panelPos);
            if (!new Plane(Joint.Normal(s.face), StepPoint()).Raycast(ray, out float d)) return;
            Vector3 p = (ray.GetPoint(d) - Stage - joiner.BaseAt) / S;
            float step = fine ? 0.01f : 0.05f;
            s.shiftA = Snap(Mathf.Clamp(p.x, -MaxShift, MaxShift), step);
            s.shiftB = s.face == JointFace.Topo ? Snap(Mathf.Clamp(p.z, -MaxShift, MaxShift), step)
                : Snap(Mathf.Clamp(p.y + (first.size.y - joint.second.size.y) * 0.5f, 0, 1), step);
            Changed(false);
            SyncProps();
        }

        const float MaxShift = 0.6f;

        void DragMove(Vector2 panelPos, bool fine)
        {
            if (Draft.IsAssembler) { DragJoint(panelPos, fine); return; }
            var s = Draft.steps[Selected];
            var input = chain[Selected].input;
            var ray = PanelRay(panelPos);
            var plane = new Plane(game.rig.cam.transform.forward, StepPoint());
            if (!plane.Raycast(ray, out float d)) return;
            Vector3 local = (ray.GetPoint(d) - Stage - ToolVisual.Center(input)) / S;
            for (int a = 0; a < 3; a++)
                s.pos[a] = Snap(Mathf.Clamp01(local[a] / Mathf.Max(0.01f, input.size[a]) + 0.5f), fine ? 0.01f : 0.05f);
            Changed(false);
            SyncProps();
        }

        void DragAim(Vector2 panelPos, bool fine)
        {
            var s = Draft.steps[Selected];
            var ray = PanelRay(panelPos);
            Vector3 c = StepPoint(), o = ray.origin - c;
            float b = Vector3.Dot(o, ray.direction), q = b * b - o.sqrMagnitude + AimLength * AimLength;
            // Fora da esfera usa o ponto mais próximo, para a pega nunca saltar.
            Vector3 hit = ray.origin + ray.direction * (q > 0 ? -b - Mathf.Sqrt(q) : -b);
            Vector3 dir = (hit - c).normalized;
            float step = fine ? 1 : 5;
            s.tilt = Snap(Vector3.Angle(Vector3.up, dir), step);
            if (s.tilt > 0.5f && s.tilt < 179.5f) s.yaw = Mathf.Repeat(Snap(Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg, step), 360);
            Changed(false);
            SyncProps();
        }

        static float Snap(float v, float s) => Mathf.Round(v / s) * s;

        // ---------- Interface ----------

        public void BuildUi(VisualElement root)
        {
            ui = Ui.Box("workshop");
            ui.pickingMode = PickingMode.Ignore;
            ui.style.display = DisplayStyle.None;
            root.Insert(0, ui);

            handles = Ui.Box("handles");
            handles.pickingMode = PickingMode.Ignore;
            moveHandle = Handle("move", "mover", DragMove);
            aimHandle = Handle("aim", "inclinar", DragAim);
            handles.Add(moveHandle);
            handles.Add(aimHandle);
            ui.Add(handles);

            // ---------- Em cima ----------
            var head = Ui.Box("panel", "pill", "ws-name");
            var exit = Ui.IconButton("x", null, () => game.CloseWorkshop(null), 19, "square");
            exit.name = "ws-exit";
            head.Add(exit);
            nameField = new TextField { maxLength = 28 };
            nameField.AddToClassList("name");
            nameField.RegisterValueChangedCallback(e => Draft.name = e.newValue);
            head.Add(nameField);
            var pen = new Icon("pen", 20);
            pen.AddToClassList("soft");
            head.Add(pen);
            head.Add(placedChip = Ui.Box());
            ui.Add(head);

            var facts = Ui.Box("panel", "pill", "ws-facts");
            Label Fact(string name)
            {
                var box = Ui.Box("count");
                box.Add(Ui.Text(name, "muted"));
                var v = Ui.Text("", "count-value");
                box.Add(v);
                facts.Add(box);
                return v;
            }
            price = Fact("Preço");
            rate = Fact("Velocidade");
            count = Fact("Ferramentas");
            ui.Add(facts);

            // ---------- À esquerda ----------
            var left = Ui.Box("panel", "ws-left");
            left.Add(Ui.Text("Passos, por ordem", "title"));
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("steps");
            stepList = scroll.contentContainer;
            left.Add(scroll);
            joinPanel = Ui.Box("join-panel");
            left.Add(joinPanel);
            left.Add(Ui.Text("Cor da máquina", "section"));
            swatches = Ui.Box("row", "swatches");
            left.Add(swatches);
            ui.Add(left);

            // ---------- À direita ----------
            drawing = Ui.Box("panel", "ws-drawing");
            ui.Add(drawing);
            var scrollProps = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scrollProps.AddToClassList("panel");
            scrollProps.AddToClassList("ws-props");
            props = scrollProps;
            ui.Add(props);

            // ---------- Pedido e peça de teste ----------
            var strip = Ui.Box("panel", "ws-strip");
            var picture = Ui.Box("ws-order");
            picture.style.backgroundImage = Background.FromRenderTexture(game.hud.OrderImage);
            strip.Add(picture);
            var says = Ui.Box("ws-says");
            says.Add(orderName = Ui.Text("", "muted"));
            says.Add(match = Ui.Text("", "match", "wrap"));
            says.Add(stats = Ui.Text("", "muted", "wrap"));
            says.Add(warning = Ui.Text("", "warning", "wrap"));
            strip.Add(says);
            var pieces = Ui.Box("ws-pieces");
            pieces.Add(rawRow = Ui.Box("row", "ws-choices"));
            pieces.Add(matRow = Ui.Box("row", "ws-choices"));
            strip.Add(pieces);
            ui.Add(strip);

            // ---------- Em baixo ----------
            var bottom = Ui.Box("panel", "dock", "ws-dock");
            foreach (var t in new[] { ToolType.Lamina, ToolType.Broca, ToolType.Prensa, ToolType.Rotador, ToolType.Tinta, ToolType.Torno, ToolType.Molde, ToolType.Junta })
            {
                var tt = t;
                var b = Ui.IconButton(Hud.ToolIcon(t), t == ToolType.Molde ? "Molde" : t == ToolType.Junta ? "Junta" : Tools.Name(t), () => PickTool(tt), 42, "big", "tool");
                b.name = t == ToolType.Molde ? "kind-furnace" : t == ToolType.Junta ? "kind-join" : "tool-" + t;
                b.Add(Ui.Text(Ui.Euro(Tools.Cost(t)), "tool-cost"));
                toolButtons[t] = b;
                bottom.Add(b);
            }
            bottom.Add(Ui.Box("line"));
            testButton = Ui.IconButton("play", "Testar", ToggleTest, 32, "big", "blue", "ws-test");
            testButton.name = "ws-test";
            bottom.Add(testButton);
            var more = Ui.Box("ws-more");
            more.Add(Ui.IconButton("copy", "Guardar cópia", () => Save(true), 17));
            deleteButton = Ui.IconButton("trash", "Apagar", () => { game.library.Remove(Draft); game.CloseWorkshop(null); }, 17, "danger");
            more.Add(deleteButton);
            bottom.Add(more);
            saveButton = Ui.Button("", () => Save(false), "primary", "ws-save");
            saveButton.name = "ws-save";
            saveButton.Add(Ui.Text("", "save-name"));
            saveButton.Add(Ui.Text("", "save-hint"));
            bottom.Add(saveButton);
            ui.Add(bottom);
        }

        /// <summary>Diz se a máquina já está na fábrica, porque aí guardar muda-a logo.</summary>
        void ShowPlaced()
        {
            int n = isNew ? 0 : game.grid.entities.FindAll(e => e is Machine m && m.bp.id == Draft.id).Count;
            placedChip.Clear();
            placedChip.Add(n > 0 ? Ui.Chip("ok", "check", n == 1 ? "Na fábrica" : n + " na fábrica") : Ui.Chip("hm", isNew ? "plus" : "pen", isNew ? "Nova" : "Por colocar"));
            saveButton.Q<Label>(className: "save-name").text = n > 0 ? "Guardar alterações" : "Guardar e colocar";
            saveButton.Q<Label>(className: "save-hint").text = n == 0 ? "Fica na mão, pronta a pôr no chão" : n == 1 ? "Muda a máquina na fábrica" : $"Muda as {n} máquinas na fábrica";
        }

        /// <summary>O molde e a junta são máquinas à parte; as outras ferramentas vão para o braço.</summary>
        void PickTool(ToolType t)
        {
            if (t == ToolType.Molde) { SetKind(MachineKind.Forno); return; }
            if (t == ToolType.Junta) { SetKind(MachineKind.Montagem); return; }
            SetKind(MachineKind.Braço);
            AddTool(t);
        }

        VisualElement Handle(string cls, string label, Action<Vector2, bool> drag)
        {
            var h = Ui.Box("handle", cls);
            h.name = "handle-" + cls;
            h.Add(Ui.Text(label, "handle-label"));
            h.RegisterCallback<PointerDownEvent>(e => { h.CapturePointer(e.pointerId); e.StopPropagation(); });
            h.RegisterCallback<PointerMoveEvent>(e => { if (h.HasPointerCapture(e.pointerId)) drag(e.position, e.shiftKey); });
            h.RegisterCallback<PointerUpEvent>(e => { if (h.HasPointerCapture(e.pointerId)) h.ReleasePointer(e.pointerId); });
            return h;
        }

        /// <summary>Uma pega está a ser arrastada.</summary>
        public bool DraggingHandle => moveHandle.HasPointerCapture(PointerId.mousePointerId) || aimHandle.HasPointerCapture(PointerId.mousePointerId);

        void RebuildPanels()
        {
            swatches.Clear();
            for (int i = 0; i < Pal.MachineColors.Length; i++)
            {
                int c = i;
                var b = Ui.Button("", () => { Draft.color = c; Changed(true); }, "swatch");
                b.style.backgroundColor = Pal.Get(Pal.MachineColors[i]);
                b.EnableInClassList("on", Draft.color == i);
                swatches.Add(b);
            }

            var now = Selected >= 0 && Selected < Draft.steps.Count ? Draft.steps[Selected] : null;
            foreach (var t in toolButtons) t.Value.EnableInClassList("on", now != null && now.type == t.Key);
            joinPanel.style.display = Draft.IsAssembler ? DisplayStyle.Flex : DisplayStyle.None;
            joinPanel.Clear();
            if (Draft.IsAssembler) BuildJoin();

            rawRow.Clear();
            matRow.Clear();
            rawRow.parent.style.display = Draft.Kind == MachineKind.Braço ? DisplayStyle.Flex : DisplayStyle.None;
            if (Draft.Kind == MachineKind.Braço) BuildTestPieces();

            stepList.Clear();
            if (Draft.steps.Count == 0) stepList.Add(Ui.Text("Ainda sem ferramentas. Escolhe uma em baixo: a Lâmina é um bom começo.", "muted", "wrap"));
            for (int i = 0; i < Draft.steps.Count; i++)
            {
                int n = i;
                var s = Draft.steps[i];
                var row = Ui.Box("step", "row");
                row.EnableInClassList("on", i == Selected);
                row.RegisterCallback<ClickEvent>(_ => Select(n));
                row.Add(Ui.Text($"{i + 1}", "step-n"));
                var icon = Ui.Box("step-icon");
                icon.Add(new Icon(Hud.ToolIcon(s.type), 22));
                row.Add(icon);
                var names = Ui.Box("grow");
                names.Add(Ui.Text(Tools.Name(s.type), "step-name"));
                names.Add(Ui.Text(Detail(s), "step-text"));
                row.Add(names);
                if (Draft.Kind == MachineKind.Braço)
                {
                    var order = Ui.Box("step-order");
                    var up = Mini("up", () => MoveStep(n, -1));
                    up.SetEnabled(i > 0);
                    order.Add(up);
                    var down = Mini("up", () => MoveStep(n, 1));
                    down.AddToClassList("flip");
                    down.SetEnabled(i < Draft.steps.Count - 1);
                    order.Add(down);
                    row.Add(order);
                    row.Add(Mini("x", () => RemoveStep(n)));
                }
                stepList.Add(row);
                if (n == Selected) row.schedule.Execute(() => { if (row.panel != null) row.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(row); }).StartingIn(30);
            }
            BuildProps();
        }

        void BuildJoin()
        {
            var s = Draft.steps[0];
            joinPanel.Add(Ui.Text("Fixar com", "section"));
            var fix = Choice(Enum.GetNames(typeof(Fixing)), () => (int)s.fixing, i => s.fixing = (Fixing)i);
            fix.RemoveFromClassList("tight");
            fix.AddToClassList("pairs");
            joinPanel.Add(fix);
            joinPanel.Add(Ui.Text(s.fixing switch
            {
                Fixing.Cola => "Serve para madeira e vidro. É a que demora mais.",
                Fixing.Pregos => "Só madeira com madeira. É rápida.",
                Fixing.Solda => "Ferro com ferro ou alumínio com alumínio, com as faces encostadas.",
                _ => "Para qualquer material: uma peça entra num furo da outra."
            }, "muted", "wrap"));
            joinPanel.Add(Ui.Text("Serve para qualquer peça", "section"));
            joinPanel.Add(Ui.Text("As peças da imagem são só um exemplo. A branca fica na mesa do tapete, a azul entra pelo lado do braço. Se não encaixarem, o jogo diz porquê.", "muted", "wrap"));
        }

        /// <summary>Forma e material da peça de teste. O vidro vem dos fornos que o jogador já desenhou.</summary>
        void BuildTestPieces()
        {
            rawRow.Add(Ui.Text("Testar com", "muted"));
            foreach (RawForm f in Warehouse.Forms)
            {
                var ff = f;
                var b = Ui.Button(f.ToString(), () => { raw = new RawKind(ff, raw.substance); glassFrom = null; Changed(true); }, "small");
                b.EnableInClassList("on", glassFrom == null && raw.form == f);
                rawRow.Add(b);
            }
            matRow.Add(Ui.Text("Material", "muted"));
            foreach (var m in new[] { Substance.Madeira, Substance.Ferro, Substance.Alumínio })
            {
                var mm = m;
                var b = Ui.Button(m.ToString(), () => { raw = new RawKind(raw.form, mm); glassFrom = null; Changed(true); }, "small");
                b.name = "test-" + m;
                b.EnableInClassList("on", glassFrom == null && raw.substance == m);
                matRow.Add(b);
            }
            foreach (var bp in game.library.items)
            {
                if (!bp.IsFurnace) continue;
                var from = bp;
                var b = Ui.Button("Vidro: " + bp.name, () => { glassFrom = from; Changed(true); }, "small");
                b.EnableInClassList("on", glassFrom == bp);
                matRow.Add(b);
            }
        }

        static Button Mini(string icon, Action a)
        {
            var b = Ui.IconButton(icon, null, a, 12, "mini");
            b.RegisterCallback<ClickEvent>(e => e.StopPropagation());
            return b;
        }

        /// <summary>O que o passo faz, para a lista da esquerda.</summary>
        static string Detail(ToolStep s) => s.type switch
        {
            ToolType.Lamina => $"Corta a {s.tilt:0}°",
            ToolType.Broca => $"Fura com {s.diameter * 100:0} cm",
            ToolType.Torno or ToolType.Molde => s.profile == TurnProfile.Desenho ? "Forma desenhada" : s.profile.ToString(),
            ToolType.Prensa => $"Baixa até {s.amount * 100:0}%",
            ToolType.Junta => "Com " + s.fixing.ToString().ToLower(),
            ToolType.Rotador => $"Roda {s.angle:0}° em {"XYZ"[s.axis]}",
            _ => "Pinta de " + FaceTag.PaintNames[s.color].ToLower()
        };

        internal static string Describe(ToolStep s) => s.type switch
        {
            ToolType.Lamina => $"Lâmina {s.tilt:0}°",
            ToolType.Broca => $"Broca {s.diameter * 100:0} cm",
            ToolType.Torno => "Torno: " + s.profile.ToString().ToLower(),
            ToolType.Prensa => $"Prensa {s.amount * 100:0}%",
            ToolType.Molde => "Forno: " + s.profile.ToString().ToLower(),
            ToolType.Junta => "Juntar: " + s.fixing.ToString().ToLower(),
            ToolType.Rotador => $"Rodar {s.angle:0}° {"XYZ"[s.axis]}",
            _ => "Tinta: " + FaceTag.PaintNames[s.color].ToLower()
        };

        // Cada linha sabe ler o valor atual, para acompanhar o que se arrasta em 3D.
        readonly List<Action> sync = new List<Action>();
        void SyncProps() { foreach (var a in sync) a(); }

        void BuildProps()
        {
            props.Clear();
            drawing.Clear();
            drawing.style.display = DisplayStyle.None;
            sync.Clear();
            bool any = Selected >= 0 && Selected < Draft.steps.Count;
            props.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            if (!any) return;
            var s = Draft.steps[Selected];
            props.Add(Ui.Text(s.type == ToolType.Molde ? "Forma do vidro" : s.type == ToolType.Junta ? "Movimento da peça 2" : $"{Selected + 1}. {Tools.Name(s.type)}", "title"));
            if (s.type == ToolType.Molde) props.Add(Ui.Text("Entra areia, sai uma peça de vidro.", "muted", "wrap"));

            switch (s.type)
            {
                case ToolType.Lamina:
                    Presets(s, ("Horizontal", 0, 0), ("Vertical", 90, 0), ("Diagonal", 45, 0));
                    Slide("Inclinação", 0, 180, 1, "°", () => s.tilt, v => s.tilt = v);
                    Slide("Direção", 0, 360, 1, "°", () => s.yaw, v => s.yaw = v);
                    Position(s);
                    props.Add(Ui.Text("A parte cortada vai para", "section"));
                    Choice(new[] { "Lixo", "Saída 1", "Saída 2" }, () => (int)s.offcut, i => s.offcut = (Offcut)i);
                    var flip = Ui.Button("Trocar os lados", () =>
                    {
                        s.tilt = 180 - s.tilt;
                        s.yaw = Mathf.Repeat(s.yaw + 180, 360);
                        Changed(true);
                    }, "apart");
                    props.Add(flip);
                    break;
                case ToolType.Broca:
                    Presets(s, ("De cima", 0, 0), ("Do lado", 90, 0), ("De frente", 90, 90));
                    Slide("Diâmetro", 10, 90, 1, " cm", () => s.diameter * 100, v => s.diameter = v / 100);
                    Slide("Profundidade", 5, 100, 1, "%", () => s.amount * 100, v => s.amount = v / 100);
                    Slide("Inclinação", 0, 180, 1, "°", () => s.tilt, v => s.tilt = v);
                    Slide("Direção", 0, 360, 1, "°", () => s.yaw, v => s.yaw = v);
                    Position(s);
                    break;
                case ToolType.Junta:
                    props.Add(Ui.Text("Chega", "section"));
                    Choice(new[] { "Por cima", "À frente", "Atrás" }, () => (int)s.face, i =>
                    {
                        if ((JointFace)i == s.face) return;
                        s.face = (JointFace)i;
                        s.shiftA = s.shiftB = s.depth = 0;
                    });
                    Slide("Para o lado", -60, 60, 1, " cm", () => s.shiftA * 100, v => s.shiftA = v / 100);
                    if (s.face == JointFace.Topo) Slide("Para o fundo", -60, 60, 1, " cm", () => s.shiftB * 100, v => s.shiftB = v / 100);
                    else Slide("Altura", 0, 100, 1, " cm", () => s.shiftB * 100, v => s.shiftB = v / 100);
                    Slide("Rodar", -180, 180, 5, "°", () => s.turn, v => s.turn = v);
                    Slide("Avança", 0, 100, 1, " cm", () => s.depth * 100, v => s.depth = v / 100, () => s.depth > 0 ? $"até {s.depth * 100:0} cm" : "até parar");
                    break;
                case ToolType.Molde:
                    TurnProfile[] molds = { TurnProfile.Bloco, TurnProfile.Cilindro, TurnProfile.Cone, TurnProfile.Esfera, TurnProfile.Desenho };
                    Choice(Array.ConvertAll(molds, p => p.ToString()), () => Array.IndexOf(molds, s.profile), i => s.profile = molds[i]);
                    bool block = s.profile == TurnProfile.Bloco;
                    Slide(block ? "Largura" : "Diâmetro", 5, 100, 1, " cm", () => s.size.x * 100, v => s.size.x = v / 100);
                    if (s.profile != TurnProfile.Esfera) Slide("Altura", 5, 100, 1, " cm", () => s.size.y * 100, v => s.size.y = v / 100);
                    if (block) Slide("Fundo", 5, 100, 1, " cm", () => s.size.z * 100, v => s.size.z = v / 100);
                    if (s.profile == TurnProfile.Cone) Slide("Largura do topo", 0, 100, 1, "%", () => s.tip * 100, v => s.tip = v / 100);
                    if (s.profile == TurnProfile.Desenho) BuildDrawing(s);
                    if (s.profile != TurnProfile.Esfera) Choice(new[] { "Cheio", "Oco" }, () => s.hollow ? 1 : 0, i => s.hollow = i == 1);
                    break;
                case ToolType.Torno:
                    props.Add(Ui.Text("Forma", "section"));
                    Choice(new[] { "Cone", "Esfera", "Cilindro", "Desenho" }, () => (int)s.profile, i => s.profile = (TurnProfile)i);
                    if (s.profile == TurnProfile.Desenho) BuildDrawing(s);
                    else Slide("Grossura", 10, 100, 1, "%", () => s.amount * 100, v => s.amount = v / 100, () => $"{s.amount * 100:0}% ({TurnedWidth(s):0} cm)");
                    if (s.profile == TurnProfile.Cone) Slide("Largura do topo", 0, 100, 1, "%", () => s.tip * 100, v => s.tip = v / 100);
                    props.Add(Ui.Text("Eixo", "section"));
                    Choice(new[] { "X", "Y", "Z" }, () => s.axis, i => s.axis = i);
                    props.Add(Ui.Text("A peça roda à volta do eixo e o cinzel gasta o que fica de fora. Y é de pé, X e Z são deitados.", "muted", "wrap"));
                    break;
                case ToolType.Prensa:
                    Slide("Altura final", 40, 100, 1, "%", () => s.amount * 100, v => s.amount = v / 100);
                    props.Add(Ui.Text("O que a peça perde em altura ganha em largura.", "muted", "wrap"));
                    break;
                case ToolType.Rotador:
                    props.Add(Ui.Text("Eixo", "section"));
                    Choice(new[] { "X", "Y", "Z" }, () => s.axis, i => s.axis = i);
                    Slide("Ângulo", -180, 180, 5, "°", () => s.angle, v => s.angle = v);
                    props.Add(Ui.Text("X tomba para a frente, Y roda como um prato, Z tomba para o lado.", "muted", "wrap"));
                    break;
                default:
                    props.Add(Ui.Text("Cor", "section"));
                    var row = Ui.Box("row", "swatches");
                    for (int i = 0; i < FaceTag.PaintColors.Length; i++)
                    {
                        int c = i;
                        var b = Ui.Button("", () => { s.color = c; Changed(true); }, "swatch");
                        b.style.backgroundColor = FaceTag.PaintColors[i];
                        b.tooltip = FaceTag.PaintNames[i];
                        b.EnableInClassList("on", s.color == i);
                        row.Add(b);
                    }
                    props.Add(row);
                    props.Add(Ui.Text("Faces", "section"));
                    Choice(new[] { "Todas", "Topo", "Lados" }, () => s.faces, i => s.faces = i);
                    break;
            }
            if (s.type == ToolType.Lamina || s.type == ToolType.Broca || s.type == ToolType.Junta)
                props.Add(Ui.Text("Também podes arrastar os pontos na vista 3D. Shift dá passos mais finos.", "muted", "wrap"));
        }

        /// <summary>Painel à parte, para o quadro poder ser grande.</summary>
        void BuildDrawing(ToolStep s)
        {
            var guide = game.orders.Current.parts == null ? ProfileCanvas.Outline(game.orders.Current.target) : null;
            drawing.style.display = DisplayStyle.Flex;
            drawing.Add(Ui.Text("Perfil", "title"));
            drawing.Add(new ProfileCanvas(s, guide, () => Changed(false)));
            drawing.Add(Ui.Text((guide != null ? "O tracejado é a encomenda. " : "") + "Traça de uma ponta à outra, ou puxa um ponto para o lado. Shift dá passos mais finos.", "muted", "wrap"));
            drawing.Add(Choice(new[] { "Curva", "Reta" }, () => s.straight ? 1 : 0, i => s.straight = i == 1));
        }

        void Position(ToolStep s)
        {
            string[] names = { "Posição lado", "Posição altura", "Posição fundo" };
            for (int a = 0; a < 3; a++)
            {
                int k = a;
                Slide(names[a], 0, 100, 1, "%", () => s.pos[k] * 100, v => s.pos[k] = v / 100);
            }
        }

        void Presets(ToolStep s, params (string name, float tilt, float yaw)[] list)
        {
            var row = Ui.Box("row", "segment");
            foreach (var p in list)
            {
                var b = Ui.Button(p.name, () => { s.tilt = p.tilt; s.yaw = p.yaw; Changed(true); }, "small");
                void Mark() => b.EnableInClassList("on", Mathf.Abs(s.tilt - p.tilt) < 0.5f && (p.tilt == 0 || Mathf.Abs(Mathf.DeltaAngle(s.yaw, p.yaw)) < 0.5f));
                Mark();
                sync.Add(Mark);
                row.Add(b);
            }
            props.Add(row);
        }

        VisualElement Choice(string[] names, Func<int> get, Action<int> set)
        {
            var row = Ui.Box("row", "segment");
            row.EnableInClassList("tight", names.Length > 3);
            row.EnableInClassList("two-lines", names.Length > 4);
            for (int i = 0; i < names.Length; i++)
            {
                int k = i;
                var b = Ui.Button(names[i], () => { set(k); Changed(true); }, "small");
                b.EnableInClassList("on", get() == i);
                row.Add(b);
            }
            props.Add(row);
            return row;
        }

        /// <summary>Diâmetro com que a peça de teste fica, para se acertar com um furo.</summary>
        float TurnedWidth(ToolStep s)
        {
            int i = Draft.steps.IndexOf(s);
            if (i < 0 || i >= chain.Count) return 0;
            return 200 * Processor.TurnRadius(chain[i].input, s, s.profile == TurnProfile.Esfera ? 0 : -1, out _);
        }

        /// <param name="say">Texto do valor, quando não é só o número com a unidade.</param>
        void Slide(string label, float min, float max, float step, string unit, Func<float> get, Action<float> set, Func<string> say = null)
        {
            var box = Ui.Box("slide");
            var head = Ui.Box("row", "between");
            head.Add(Ui.Text(label));
            var value = Ui.Text("", "value");
            head.Add(value);
            box.Add(head);
            var slider = new Slider(min, max) { fill = true };
            void Read()
            {
                slider.SetValueWithoutNotify(get());
                value.text = say != null ? say() : get().ToString("0") + unit;
            }
            Read();
            sync.Add(Read);
            slider.RegisterValueChangedCallback(e =>
            {
                set(Mathf.Clamp(Snap(e.newValue, step), min, max));
                SyncProps();
                Changed(false);
            });
            // Ao largar, a lista de passos mostra os valores novos.
            slider.RegisterCallback<PointerCaptureOutEvent>(_ => slider.schedule.Execute(UpdateStepText));
            box.Add(slider);
            props.Add(box);
        }

        void UpdateStepText()
        {
            for (int i = 0; i < Draft.steps.Count && i < stepList.childCount; i++)
                if (stepList[i].Q<Label>(className: "step-text") is Label l) l.text = Detail(Draft.steps[i]);
        }
    }
}
