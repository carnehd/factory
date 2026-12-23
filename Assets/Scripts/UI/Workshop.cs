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
    public sealed partial class Workshop : IMachineHost
    {
        public static readonly Vector3 Stage = new Vector3(400, 0, 0);
        const float S = PartItem.Scale;

        readonly Game game;
        readonly Transform stage;
        public bool IsOpen { get; private set; }
        public MachineBlueprint Draft { get; private set; }
        public int Selected { get; private set; } = -1;
        public bool Testing => test != null;
        /// <summary>Material e forma da peça de teste. O vidro vem de um forno já desenhado ou, sem nenhum, de um molde simples.</summary>
        Substance material;
        RawForm form;
        MachineBlueprint glassFrom;
        /// <summary>A máquina de onde vem a peça que entra. Null: vem da estante.</summary>
        MachineBlueprint afterFrom;
        /// <summary>Qual das peças que saem dela, como em PairPart.Outs.</summary>
        int afterOut;
        RawKind Raw => material == Substance.Vidro ? RawKind.Sand : new RawKind(form, material);
        /// <summary>A máquina da fábrica de onde se abriu o desenho, para se poder mudar só essa.</summary>
        Machine from;
        /// <summary>Passos guardados ao trocar de tipo de máquina, para nada se perder.</summary>
        readonly Dictionary<MachineKind, List<ToolStep>> otherKinds = new Dictionary<MachineKind, List<ToolStep>>();
        /// <summary>O desenho que se estava a fazer antes de se passar à cabine de pintura, que tem identidade própria.</summary>
        (string id, string name, int color) own;
        Booth cabin;
        JointResult joint;
        /// <summary>As duas peças escolhidas para uma montagem.</summary>
        PartShape first, second;
        Assembly joiner;
        Vector3 joinHandle;
        const float Apart = 0.22f;
        bool IsNew => !game.library.items.Exists(b => b.id == Draft.id);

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
        /// <summary>Velocidade a que se vê o teste. Só aqui: na fábrica a máquina trabalha sempre à dela.</summary>
        float rate = 1;
        static readonly float[] Rates = { 1, 0.5f, 0.25f, 0.1f };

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
            // Quase limpo: com manchas, o chão azul parecia nublado por trás das máquinas.
            var clean = new Material(Mats.Matte);
            clean.SetFloat("_Dirt", 0.04f);
            clean.SetFloat("_Uneven", 0.05f);
            k.Build("Base", stage).GetComponent<MeshRenderer>().sharedMaterial = clean;
        }

        // ---------- Abrir e fechar ----------

        public void Open(MachineBlueprint bp, Machine only = null, int? part = null)
        {
            bool isNew = bp == null;
            from = only;
            Draft = isNew ? new MachineBlueprint { color = game.library.items.Count % Pal.MachineColors.Length } : bp.Clone(false);
            IsOpen = true;
            stage.gameObject.SetActive(true);
            otherKinds.Clear();
            undo.Clear();
            redo.Clear();
            var order = game.orders.Current;
            var first = order.partRaws != null ? order.partRaws[Mathf.Max(0, part ?? 0)] : order.raw;
            material = first.substance == Substance.Areia || Draft.IsFurnace ? Substance.Vidro : first.substance;
            form = first.form;
            glassFrom = game.library.items.Find(b => b.IsFurnace);
            afterFrom = isNew ? null : game.library.After(bp);
            afterOut = afterFrom != null ? bp.afterOut : 0;
            // Num pedido com muitas peças, cada desenho abre com o material da peça que faz, e não com o da primeira.
            if (!isNew && (order.stages != null || afterFrom != null) && Draft.Kind == MachineKind.Braço)
            {
                (form, material) = (bp.rawForm, bp.rawOf);
                if (material == Substance.Vidro && game.library.Find(bp.glass) is MachineBlueprint { IsFurnace: true } oven) glassFrom = oven;
            }
            opened = (form, material, glassFrom, afterFrom, afterOut);
            if (part is int p && order.project == null && looking >= 0) (wantOrder, looking) = (order.title, p < 0 ? 0 : p + 1);
            // Uma encomenda de peças juntas começa pela montagem. Quem ainda não tem as peças troca para o braço robô.
            if (isNew && order.join != null && (part == -1 || (part == null && order.stages == null))) Draft.steps.Add(NewJoint());
            // Uma encomenda de vidro começa pelo forno; para a furar ou cortar usa-se o vidro de um forno já feito.
            if (isNew && (order.join == null || part >= 0) && material == Substance.Vidro) Draft.steps.Add(NewMold());
            Selected = Draft.steps.Count > 0 ? 0 : -1;
            pick = 0;
            plain = null;
            ui.style.display = DisplayStyle.Flex;
            Calm();
            Changed(true);
        }

        public void Close()
        {
            StopTest();
            HideLook();
            IsOpen = false;
            bodyKey = null;
            ui.style.display = DisplayStyle.None;
            stage.gameObject.SetActive(false);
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
            if (Draft.steps.Count > 0) otherKinds[Draft.Kind] = Draft.steps;
            LeaveBooth();
            Draft.steps = otherKinds.TryGetValue(kind, out var kept) ? kept : new List<ToolStep>();
            if (kind == MachineKind.Pintura)
            {
                own = (Draft.id, Draft.name, Draft.color);
                var booth = MachineBlueprint.Booth(Mathf.Max(0, game.orders.Current.paint)).Clone(false);
                (Draft.id, Draft.name, Draft.color) = (booth.id, booth.name, booth.color);
                if (Draft.steps.Count == 0) Draft.steps = booth.steps;
            }
            else if (Draft.steps.Count == 0 && kind != MachineKind.Braço) Draft.steps.Add(kind == MachineKind.Forno ? NewMold() : NewJoint());
            Selected = Draft.steps.Count - 1;
            pick = 0;
            plain = null;
            if (kind == MachineKind.Forno) (material, afterFrom) = (Substance.Vidro, null);
        }

        /// <summary>Uma cabine só pinta: ao tirar a pintura, volta a ser o desenho que era.</summary>
        void LeaveBooth()
        {
            if (Draft.IsBooth) (Draft.id, Draft.name, Draft.color) = own;
        }

        /// <summary>O que entra na máquina durante o desenho e o teste.</summary>
        /// <summary>Com que peça se estava a desenhar quando se abriu. Uma máquina já guardada só muda a dela se o jogador escolher outra.</summary>
        (RawForm form, Substance of, MachineBlueprint glass, MachineBlueprint after, int which) opened;

        PartShape TestPiece() => Draft.IsFurnace ? PartShape.Raw(RawKind.Sand)
            : afterFrom != null && PairPart.Final(afterFrom, game.orders, game.library, 0, afterOut) is PartShape made ? made
            : material == Substance.Vidro ? Processor.ApplyCached(PartShape.Raw(RawKind.Sand), glassFrom != null ? glassFrom.steps[0] : plainMold).main
            : PartShape.Raw(Raw);
        static readonly ToolStep plainMold = NewMold();

        // ---------- Passos ----------

        void Insert(ToolType type)
        {
            var s = new ToolStep { type = type };
            if (type == ToolType.Prensa) s.amount = 0.6f;
            if (type == ToolType.Fresa) { s.diameter = 0.1f; s.depth = 0.1f; s.size = new Vector3(0.6f, 0.8f, 0.6f); }
            // Entra logo a seguir ao passo escolhido.
            Selected++;
            Draft.steps.Insert(Selected, s);
        }

        public void Select(int i)
        {
            Go(i);
            Changed(true);
        }

        /// <summary>Numa montagem, a peça que entra são duas: escolhem-se na caixa delas.</summary>
        void Go(int i)
        {
            if (Draft.IsAssembler) pick = i < 0 ? 1 : 0;
            Selected = Draft.IsAssembler ? 0 : i;
        }

        /// <summary>Chamado depois de qualquer alteração ao desenho.</summary>
        public void Changed(bool panels)
        {
            StopTest();
            Refresh();
            if (panels) BuildPanels(); else (stale, changedAt) = (true, Time.unscaledTime);
        }

        // ---------- Vista 3D ----------

        void Refresh()
        {
            foreach (var s in temp) s.ReleaseMesh();
            temp.Clear();
            chain.Clear();
            joint = null;
            if (Draft.steps.Count == 0) LeaveBooth();
            if (Draft.IsAssembler)
            {
                first = PairShape(0);
                second = PairShape(1);
                joint = Joint.Make(first, second, Draft.steps[0]);
                temp.Add(joint.main);
            }
            var shape = Draft.IsAssembler ? joint.main : TestPiece();
            foreach (var s in Draft.steps)
            {
                if (joint != null) break;
                // Os números do passo escolhido andam pela peça que lhe chega. Os outros ficam como foram medidos.
                if (Selected >= 0 && Selected < Draft.steps.Count && s == Draft.steps[Selected]) Measures.Move(s, shape); else if (Measures.Missing(s)) Measures.Take(s, shape);
                var r = Processor.Apply(shape, s);
                if (!r.missed) { temp.Add(r.main); if (r.offcut != null) temp.Add(r.offcut); }
                chain.Add((shape, r));
                shape = r.main;
            }
            ShowBody();
            ShowStep();
            Judge(shape);
        }

        void ShowBody()
        {
            if (Draft.IsFurnace != exitView) game.rig.FaceWorkshopExit(exitView = Draft.IsFurnace);
            string key = Draft.color + "|" + Draft.UsesSecondOutlet + "|" + Draft.Kind + (Draft.IsAssembler ? "|" + Draft.steps[0].fixing : Draft.IsBooth ? "|" + Draft.steps[0].color : "");
            if (key == bodyKey && body) return;
            bodyKey = key;
            ClearBody();
            ShowLanes();
            body = MachineModel.Body(Draft, stage);
            arm = RobotArm.For(Draft, body.transform);
            if (Draft.IsBooth) cabin = new Booth(Draft, body.transform, arm);
            if (Draft.IsAssembler)
                joiner = new Assembly(Draft.steps[0], body.transform, arm);
        }

        void ClearBody()
        {
            joiner?.Destroy();
            joiner = null;
            cabin?.Finish();
            cabin = null;
            if (body) Kit.DestroyTree(body);
            body = null;
        }

        /// <summary>As duas peças a juntar, afastadas, com a mancha de contacto a verde ou a vermelho.</summary>
        void ShowJoint()
        {
            if (tool != null) { Kit.DestroyTree(tool.root); tool = null; }
            Fixtures(null);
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

        GameObject fixtures;
        string fixturesKey;

        /// <summary>Os acessórios presos à máquina ficam à vista enquanto se escolhe outro passo: os braços pequenos do torno e a mesa rotativa da fresa.</summary>
        void Fixtures(ToolStep showing)
        {
            var held = new List<ToolStep>();
            string key = "";
            if (!Draft.IsAssembler && !Draft.IsFurnace)
            {
                var lathe = Draft.steps.Find(x => x.type == ToolType.Torno);
                var mill = Draft.steps.Find(x => x.Turns);
                if (lathe != null && showing?.type != ToolType.Torno) { held.Add(lathe); key += "torno"; }
                if (mill != null && !(showing != null && showing.Turns)) { held.Add(mill); key += "mesa"; }
            }
            if (key == fixturesKey && (key == "") == (fixtures == null)) return;
            fixturesKey = key;
            if (fixtures) Kit.DestroyTree(fixtures);
            fixtures = null;
            if (key == "") return;
            fixtures = new GameObject("Acessórios") { layer = stage.gameObject.layer };
            fixtures.transform.SetParent(stage, false);
            foreach (var s in held)
            {
                var tv = new ToolVisual(s, fixtures.transform);
                tv.Keep(fixtures.transform);
                Kit.DestroyTree(tv.root);
            }
        }

        void ShowStep()
        {
            if (Draft.IsAssembler) { ShowJoint(); return; }
            bool any = Selected >= 0 && Selected < Draft.steps.Count;
            var step = any ? Draft.steps[Selected] : null;
            Fixtures(step);
            if (Draft.IsBooth)
            {
                // A cabine já tem a pistola dela. A peça fica debaixo, como sai.
                if (tool != null) { Kit.DestroyTree(tool.root); tool = null; }
                ShowGuide(null);
                if (main == null) main = new PartItem(TestPiece(), stage);
                main.t.gameObject.SetActive(true);
                main.SetShape(any ? chain[Selected].result.main : TestPiece());
                main.t.localPosition = ToolVisual.Center(main.Shape) + Vector3.forward * Booth.Spot;
                main.t.localRotation = Quaternion.identity;
                if (offcut != null) offcut.t.gameObject.SetActive(false);
                return;
            }
            string key = any ? $"{step.type}|{step.diameter}|{step.Cup}|{step.color}|{step.axis}|{step.Direction}|{step.Turns}|{step.form}|{Selected}" : "";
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
                arm?.Reach(arm.restAt, Vector3.up);
                return;
            }
            var (input, r) = chain[Selected];
            tool.Changed();
            tool.Pose(input, 0, arm, false);
            if (step.type == ToolType.Molde)
            {
                main.SetShape(r.main);
                main.t.localPosition = ToolVisual.Center(r.main) + Vector3.forward;
                if (offcut == null) offcut = new PartItem(input, stage);
                offcut.t.gameObject.SetActive(true);
                offcut.SetShape(input);
                offcut.t.localPosition = ToolVisual.Center(input) + Vector3.back;
                return;
            }
            Vector3 c = ToolVisual.Center(input);
            bool cut = step.type is ToolType.Lamina or ToolType.Broca or ToolType.Torno or ToolType.Fresa;
            main.SetShape(r.main);
            // A peça que fica é verde. A outra é laranja se também se aproveita, e cinzenta transparente se vai para o lixo.
            if (!r.missed && (step.type == ToolType.Lamina || r.offcut != null)) Tint(main, Chosen);
            main.t.localPosition = cut ? c + r.mainCenter * S : ToolVisual.Center(r.main);
            bool hasOff = r.offcut != null;
            if (hasOff && offcut == null) offcut = new PartItem(r.offcut, stage);
            if (offcut == null) return;
            offcut.t.gameObject.SetActive(hasOff);
            if (!hasOff) return;
            offcut.SetShape(r.offcut);
            // As duas metades aparecem afastadas, para se ver o corte.
            offcut.t.localPosition = c + r.offcutCenter * S + step.Direction * 0.14f;
            Tint(offcut, step.offcut == Offcut.Lixo ? Waste : Spare);
        }

        static void Tint(PartItem p, Color c)
        {
            var mats = new Material[p.Shape.SubmeshTags.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = Mats.Ghost(c);
            p.t.GetComponent<MeshRenderer>().sharedMaterials = mats;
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
            Fixtures(null);
            if (guideShape) { Kit.DestroyTree(guideShape); guideShape = null; }
            main.t.gameObject.SetActive(false);
            if (offcut != null) offcut.t.gameObject.SetActive(false);
            handles.style.display = DisplayStyle.None;
            test = new MachineCore(Draft.Clone(false), stage, this) { fine = true };
            pop = Pop.None;
            asking = false;
            pick = 0;
            picker.style.display = DisplayStyle.None;
            ui.EnableInClassList("picking", false);
            ui.EnableInClassList("testing", true);
            BuildBar();
        }

        void StopTest()
        {
            if (test == null) return;
            test.Destroy();
            test = null;
            ClearRides();
            ui.EnableInClassList("testing", false);
            BuildBar();
        }

        bool IMachineHost.TryReserveOut(int slot, PartItem item) => true;
        void IMachineHost.PushOut(int slot, PartItem item) => Leave(slot, item);

        Vector2? pressedAt;

        public void Tick(bool pointerFree)
        {
            if (Testing)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.05f) * rate;
                test.Tick(dt);
                TickLanes(dt);
            }
            var mouse = Mouse.current;
            bool drawing = TickDraw(mouse, pointerFree);
            if (mouse != null && pointerFree && !drawing && mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame)
                game.rig.Orbit(mouse.delta.ReadValue());
            if (mouse != null && pointerFree && mouse.leftButton.wasPressedThisFrame && pop != Pop.None) { pop = Pop.None; BuildHead(); }
            // Um clique na vista fecha a escolha das peças; arrastar só a roda.
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) pressedAt = pointerFree && pick > 0 ? mouse.position.ReadValue() : (Vector2?)null;
            if (mouse != null && mouse.leftButton.wasReleasedThisFrame && pressedAt is Vector2 was && (mouse.position.ReadValue() - was).magnitude < 5) Pick(0);
            TickUi(mouse);
            PlaceHandles();
            PlaceDims();
            ShowWanted();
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
            PlaceSeals();
            PlaceDots();
            handles.style.display = on || Drawn != null ? DisplayStyle.Flex : DisplayStyle.None;
            moveHandle.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) aimHandle.style.display = DisplayStyle.None;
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
            Say(panelPos, $"{s.shiftA * 100:0} · {s.shiftB * 100:0} cm");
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
            {
                float size = Mathf.Max(0.01f, input.size[a]), at = Mathf.Clamp(local[a] + size * 0.5f, 0, size), step = fine ? 0.01f : 0.05f, to = Mathf.Min(Snap(at, step), size);
                // O meio também conta, mesmo que não seja um número certo.
                if (Mathf.Abs(at - size * 0.5f) < Mathf.Abs(at - to)) to = size * 0.5f;
                s.pos[a] = to / size;
            }
            Changed(false);
            Say(panelPos, $"{Place(s, 0):0.#} · {Place(s, 1):0.#} · {Place(s, 2):0.#} cm");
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
            // Encosta aos ângulos que mais se usam.
            if (!fine) s.tilt = Cling(s.tilt, 45, 6);
            if (s.tilt > 0.5f && s.tilt < 179.5f)
            {
                s.yaw = Mathf.Repeat(Snap(Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg, step), 360);
                if (!fine) s.yaw = Mathf.Repeat(Cling(s.yaw, 90, 8), 360);
            }
            Changed(false);
            Say(panelPos, $"{s.tilt:0}°");
        }

        static float Cling(float v, float every, float near) => Mathf.Abs(Snap(v, every) - v) < near ? Snap(v, every) : v;

        static float Snap(float v, float s) => Mathf.Round(v / s) * s;

        internal static string Describe(ToolStep s) => s.type switch
        {
            ToolType.Lamina => $"Lâmina {s.tilt:0}°",
            ToolType.Broca => $"{(s.Cup ? "Serra de copo" : "Broca espiral")} {s.diameter * 100:0} cm",
            ToolType.Fresa => "Fresa: " + Mill.Name(s),
            ToolType.Torno => "Torno: " + s.profile.ToString().ToLower(),
            ToolType.Prensa => s.made.y > 0 ? "Prensa " + Measures.Cm(s.amount * s.made.y) : "Prensa",
            ToolType.Molde => "Forno: " + s.profile.ToString().ToLower(),
            ToolType.Junta => "Juntar: " + s.fixing.ToString().ToLower(),
            ToolType.Rotador => $"Rodar {s.angle:0}° {"XYZ"[s.axis]}",
            _ => "Tinta: " + Paints.Name(s.color).ToLower()
        };
    }
}
