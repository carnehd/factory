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
        RawKind Raw => material == Substance.Plástico ? RawKind.Grain : material != Substance.Vidro ? new RawKind(form, material) : Sheet_ ? new RawKind(RawForm.Chapa, material) : RawKind.Sand;
        /// <summary>O vidro é a chapa que se compra, e não o de um forno.</summary>
        bool Sheet_ => glassFrom == bought;
        /// <summary>O material desta peça vem de um forno: o vidro que não se compra em chapa, e todo o plástico.</summary>
        bool FromOven => material == Substance.Plástico || material == Substance.Vidro && !Sheet_;
        static readonly MachineBlueprint bought = new MachineBlueprint { id = MachineBlueprint.Bought, name = "Chapa comprada" };
        /// <summary>A máquina da fábrica de onde se abriu o desenho, para se poder mudar só essa.</summary>
        Machine from;
        /// <summary>Passos guardados ao trocar de tipo de máquina, para nada se perder.</summary>
        readonly Dictionary<MachineKind, List<ToolStep>> otherKinds = new Dictionary<MachineKind, List<ToolStep>>();
        /// <summary>O desenho que se estava a fazer antes de se passar à cabine de pintura, que tem identidade própria.</summary>
        (string id, string name, int color) own;
        Booth cabin;
        /// <summary>O jato ou a broca de diamante: os dois braços, com a ponta no sítio do passo escolhido.</summary>
        GlassCell glassCell;
        PlasticCell plasticCell;
        /// <summary>O molde à vista ainda não é o desta peça: faz-se quando os números param de mexer.</summary>
        float moldAt = -1;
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
            material = first.substance == Substance.Areia || Draft.IsFurnace ? Substance.Vidro : Draft.IsPlastic ? Substance.Plástico : first.substance;
            form = first.form;
            glassFrom = game.library.items.Find(b => b.IsFurnace);
            afterFrom = isNew ? null : game.library.After(bp);
            afterOut = afterFrom != null ? bp.afterOut : 0;
            // Num pedido com muitas peças, cada desenho abre com o material da peça que faz, e não com o da primeira.
            if (!isNew && (order.stages != null || afterFrom != null || Draft.IsGlass || bp.rawOf is Substance.Cobre or Substance.Plástico) && Draft.Shapes)
            {
                (form, material) = (bp.rawForm, bp.rawOf);
                if (material == Substance.Vidro && bp.glass == MachineBlueprint.Bought) glassFrom = bought;
                else if (material == Substance.Vidro && game.library.Find(bp.glass) is MachineBlueprint { IsFurnace: true } oven) glassFrom = oven;
                else if (material == Substance.Plástico) glassFrom = game.library.Find(bp.glass) is MachineBlueprint { IsPlastic: true } melt ? melt : game.library.items.Find(b => b.IsPlastic);
            }
            opened = (form, material, glassFrom, afterFrom, afterOut);
            // Depois de opened: ao guardar, o desenho fica com a peça que lá chega, e a forma que ele faz fica certa para as outras máquinas.
            if (!isNew) UseArriving();
            if (part is int p && order.project == null && looking >= 0) (wantOrder, looking) = (order.title, p < 0 ? 0 : p + 1);
            // Uma encomenda de peças juntas começa pela montagem. Quem ainda não tem as peças troca para o braço robô.
            if (isNew && order.join != null && (part == -1 || (part == null && order.stages == null))) Draft.steps.Add(NewJoint());
            // Uma encomenda de vidro começa pelo forno; para a furar ou cortar usa-se o vidro de um forno já feito.
            if (isNew && (order.join == null || part >= 0) && material == Substance.Vidro) Draft.steps.Add(NewMold());
            Selected = Draft.steps.Count > 0 ? 0 : -1;
            pick = 0;
            plain = null;
            (adding, folded, other, openArea) = (false, false, false, null);
            ui.style.display = DisplayStyle.Flex;
            Calm();
            OpenMarks();
            Changed(true);
            StartHere();
        }

        public void Close()
        {
            StopTest();
            StopTurn();
            CloseMarks();
            HideLook();
            HideSketch();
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
            bool glassy = kind is MachineKind.Jato or MachineKind.Diamante;
            Draft.cell = glassy || kind == MachineKind.Plastico ? kind : MachineKind.Braço;
            Draft.steps = otherKinds.TryGetValue(kind, out var kept) ? kept : new List<ToolStep>();
            if (kind == MachineKind.Pintura)
            {
                own = (Draft.id, Draft.name, Draft.color);
                var booth = MachineBlueprint.Booth(Mathf.Max(0, game.orders.Current.paint)).Clone(false);
                (Draft.id, Draft.name, Draft.color) = (booth.id, booth.name, booth.color);
                if (Draft.steps.Count == 0) Draft.steps = booth.steps;
            }
            else if (glassy)
            {
                Draft.sheet = kind == MachineKind.Jato ? Offcut.Saida2 : Offcut.Saida1;
                if (material != Substance.Vidro) (material, afterFrom) = (Substance.Vidro, null);
                // Sem uma peça que caiba na mesa, começa-se com a chapa que se compra.
                if (GlassCell.Refuses(TestPiece()) != null) (glassFrom, afterFrom) = (bought, null);
                if (Draft.steps.Count == 0) InsertGlass();
                game.rig.WorkshopRoom(6.4f);
            }
            else if (kind == MachineKind.Plastico)
            {
                (material, afterFrom) = (Substance.Plástico, null);
                if (Draft.steps.Count == 0) Draft.steps.Add(Plastic.Step());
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

        PartShape TestPiece() => Draft.IsFurnace ? PartShape.Raw(RawKind.Sand) : Draft.IsPlastic ? PartShape.Raw(RawKind.Grain)
            : afterFrom != null && PairPart.Final(afterFrom, game.orders, game.library, 0, afterOut) is PartShape made ? made
            : FromOven ? PairPart.Cast(material, glassFrom)
            : PartShape.Raw(Raw);
        static readonly ToolStep plainMold = NewMold();

        // ---------- Passos ----------

        /// <summary>Mais um corte ou mais um furo, ao lado do último para se ver logo.</summary>
        void InsertGlass()
        {
            var last = Selected >= 0 && Selected < Draft.steps.Count ? Draft.steps[Selected] : null;
            ToolStep s;
            if (Draft.Nests)
            {
                // Vai para o fim: assim nunca tira vidro a um corte que já lá estava.
                Selected = Draft.steps.Count;
                Draft.steps.Add(NextCut(last));
                return;
            }
            if (last != null)
            {
                s = last.Clone();
                s.pos.x = Mathf.Repeat(s.pos.x + 0.25f, 1);
                if (s.pos.x < 0.1f || s.pos.x > 0.9f) s.pos.x = 0.25f;
            }
            else s = new ToolStep { type = ToolType.Broca, ring = true, diameter = 0.06f, offcut = Offcut.Saida2 };
            Selected = Mathf.Clamp(Selected + 1, 0, Draft.steps.Count);
            Draft.steps.Insert(Selected, s);
        }

        /// <summary>Outro corte igual ao último, no primeiro sítio da chapa onde caiba inteiro, encostado aos que já lá estão.</summary>
        ToolStep NextCut(ToolStep last)
        {
            var full = TestPiece();
            var sheet = full;
            for (int i = 0; i < Selected; i++) sheet = Processor.ApplyCached(sheet, Draft.steps[i]).main;
            if (last != null && last.path == MillPath.Reta)
            {
                // Mais um corte a direito divide ao meio o que sobrou.
                var line = last.Clone();
                (line.pos, line.made) = (Vector3.one * 0.5f, default);
                line.span.Clear();
                Measures.Take(line, sheet);
                return line;
            }
            ToolStep s;
            if (last != null && last.path != MillPath.Desenho) Measures.Move(s = last.Clone(), full);
            else
            {
                float side = Mathf.Min(full.size.x, full.size.z) * 0.4f;
                s = new ToolStep { type = ToolType.Fresa, mill = MillMode.Recorte, path = MillPath.Retangulo, diameter = GlassCell.Kerf, depth = 1, keepOut = true, offcut = Offcut.Saida1 };
                Measures.Take(s, full);
                var f = Mill.FrameOf(full, s).half * 2;
                s.size = new Vector3(side / f.x, 1, side / f.y);
            }
            const float gap = 0.03f;
            for (int smaller = 0; smaller < 3; smaller++)
            {
                s.pos = Vector3.one * 0.5f;
                var whole = Processor.Apply(full, s);
                if (whole.missed || whole.offcut == null) break;
                Vector3 piece = whole.offcut.size, room = full.size;
                for (float z = gap + piece.z / 2; z + piece.z / 2 < room.z; z += piece.z + gap)
                    for (float x = gap + piece.x / 2; x + piece.x / 2 < room.x; x += piece.x + gap)
                    {
                        s.pos = new Vector3(x / room.x, 0.5f, z / room.z);
                        var r = Processor.Apply(sheet, s);
                        if (!r.missed && r.offcut != null && r.offcut.volume > whole.offcut.volume * 0.985f) return s;
                    }
                s.size = new Vector3(s.size.x * 0.6f, 1, s.size.z * 0.6f);
            }
            game.hud.Toast("Não achei na chapa um sítio livre para mais uma peça. Muda as medidas ou a posição.", true);
            s.pos = Vector3.one * 0.5f;
            return s;
        }

        /// <summary>A peça com que se compara o pedido: num jato, a que o corte escolhido tira da chapa.</summary>
        PartShape Product(PartShape last)
        {
            if (!Draft.Nests) return last;
            PartShape At(int i) => i >= 0 && i < chain.Count && Draft.steps[i].offcut != Offcut.Lixo ? chain[i].result.offcut : null;
            var made = At(Selected);
            for (int i = 0; i < chain.Count && made == null; i++) made = At(i);
            return made ?? last;
        }

        /// <summary>O fio entra já entre os batentes da peça. A máquina só tem um rolo: o fio é igual em todos os passos, e as sobras saem com a peça.</summary>
        ToolStep Coil()
        {
            var s = Winding.Step(Selected >= 0 && Selected < chain.Count ? chain[Selected].result.main : TestPiece());
            if (Draft.steps.Find(x => x.type == ToolType.Enrolar) is ToolStep other) s.faces = other.faces;
            bool moved = false;
            foreach (var x in Draft.steps) if (x.offcut == Offcut.Saida2) { x.offcut = Offcut.Saida1; moved |= x.HasOffcut; }
            if (moved) game.hud.Toast("O rolo de fio fica no lugar da saída 2: as sobras passam a sair com a peça.", false);
            return s;
        }

        void Insert(ToolType type, bool mark = false)
        {
            var s = type == ToolType.Enrolar ? Coil() : mark ? Engraving.Step() : type == ToolType.Dobrar ? Bending.Step() : new ToolStep { type = type };
            if (type == ToolType.Prensa) s.amount = 0.6f;
            // À espera do primeiro clique numa seta.
            if (type == ToolType.Rotador) s.angle = 0;
            if (type == ToolType.Fresa && !mark) { s.diameter = 0.1f; s.depth = 0.1f; s.size = new Vector3(0.6f, 0.8f, 0.6f); }
            // Entra logo a seguir ao passo escolhido.
            Selected++;
            Draft.steps.Insert(Selected, s);
            markPanel = false;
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
            if (i != Selected) openArea = null;
            Selected = Draft.IsAssembler ? 0 : i;
            (adding, folded) = (false, false);
        }

        /// <summary>Chamado depois de qualquer alteração ao desenho.</summary>
        public void Changed(bool panels)
        {
            panels |= Testing;
            StopTest();
            // No ecrã de desenho só se corta de novo este passo e os seguintes, sem parar o ecrã.
            if (Sketching && Drawn != null) { Recut(); if (panels) BuildSketchOptions(); return; }
            Refresh();
            if (Sketching) { EndSketch(); return; }
            if (panels) BuildPanels(); else (stale, changedAt) = (true, Time.unscaledTime);
        }

        // ---------- Vista 3D ----------

        /// <summary>Como estava cada passo quando se fez o resultado que está em chain.</summary>
        readonly List<string> chainKeys = new List<string>();

        void Refresh()
        {
            // Os passos que não mudaram já estão cortados.
            for (int i = 0; i < chain.Count; i++) baked[(chain[i].input, chainKeys[i])] = chain[i].result;
            chainKeys.Clear();
            var old = new List<PartShape>(temp);
            temp.Clear();
            chain.Clear();
            joint = null;
            if (Draft.steps.Count == 0) { LeaveBooth(); Draft.cell = MachineKind.Braço; }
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
                string key = s.Key();
                if (!baked.TryGetValue((shape, key), out var r)) r = Processor.Apply(shape, s);
                chainKeys.Add(key);
                if (!r.missed) { temp.Add(r.main); if (r.offcut != null) temp.Add(r.offcut); }
                chain.Add((shape, r));
                shape = r.main;
            }
            baked.Clear();
            foreach (var s in old) if (!temp.Contains(s)) s.ReleaseMesh();
            ShowBody();
            ShowStep();
            Judge(Product(shape));
        }

        void ShowBody()
        {
            bool front = Draft.IsFurnace || Draft.IsPlastic;
            if (front != exitView) game.rig.FaceWorkshopExit(exitView = front);
            if (Draft.IsPlastic) game.rig.WorkshopRoom(6.8f);
            if (Draft.IsFurnace) game.rig.WorkshopRoom(8.4f);
            string key = Draft.color + "|" + Draft.UsesSecondOutlet + "|" + Draft.Kind + (Draft.IsThrough ? "|passar" : "") + (Draft.Winds ? "|fio" : "") + (Draft.IsAssembler ? "|" + Draft.steps[0].fixing + Draft.steps[0].claw : Draft.IsBooth ? "|" + Draft.steps[0].color : "") + (Draft.cell == MachineKind.Diamante ? string.Join(",", Draft.steps.ConvertAll(s => s.diameter)) : "");
            if (key == bodyKey && body) return;
            bodyKey = key;
            ClearBody();
            ShowLanes();
            body = MachineModel.Body(Draft, stage);
            arm = RobotArm.For(Draft, body.transform);
            if (Draft.IsBooth) cabin = new Booth(Draft, body.transform, arm);
            if (Draft.IsGlass) glassCell = new GlassCell(Draft, body.transform, this);
            if (Draft.IsPlastic) plasticCell = new PlasticCell(Draft, body.transform, this);
            if (Draft.Winds) wireStand = new WireStand(body.transform);
            if (Draft.IsAssembler)
                joiner = new Assembly(Draft.steps[0], body.transform, arm);
        }

        /// <summary>O rolo de fio, se a máquina enrola.</summary>
        WireStand wireStand;

        void ClearBody()
        {
            wireStand = null;
            joiner?.Destroy();
            joiner = null;
            cabin?.Finish();
            cabin = null;
            glassCell?.Destroy();
            glassCell = null;
            plasticCell?.Destroy();
            plasticCell = null;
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
            if (!Draft.IsAssembler && !Draft.IsFurnace && !Draft.IsGlass && !Draft.IsPlastic)
            {
                var lathe = Draft.steps.Find(x => x.type is ToolType.Torno or ToolType.Enrolar);
                var mill = Draft.steps.Find(x => x.Turns);
                if (lathe != null && showing?.type is not (ToolType.Torno or ToolType.Enrolar)) { held.Add(lathe); key += "torno"; }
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
                var tv = new ToolVisual(s, fixtures.transform, TestPiece().substance);
                tv.Keep(fixtures.transform);
                Kit.DestroyTree(tv.root);
            }
        }

        void ShowStep()
        {
            StopTurn();
            ShowPiece();
            ShowArrows();
            ShowMarks();
        }

        void ShowPiece()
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
            string key = any ? $"{step.type}|{step.diameter}|{step.Cup}|{step.color}|{step.axis}|{step.Direction}|{step.Turns}|{step.form}|{step.through}|{Selected}" : "";
            if (key != toolKey || step != shownStep || (tool == null) == (any && !Draft.IsGlass && !Draft.IsPlastic))
            {
                shownStep = step;
                if (tool != null) Kit.DestroyTree(tool.root);
                tool = any && !Draft.IsGlass && !Draft.IsPlastic ? new ToolVisual(step, stage, TestPiece().substance) : null;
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
                wireStand?.Loose();
                arm?.Reach(arm.restAt, Vector3.up);
                glassCell?.Pose(null, null);
                return;
            }
            var (input, r) = chain[Selected];
            glassCell?.Pose(input, step);
            tool?.Changed();
            if (tool != null) tool.wire = wireStand;
            if (step.type != ToolType.Enrolar) wireStand?.Loose();
            Reach(input);
            tool?.Pose(input, 0, arm, false);
            sawFor = step.type == ToolType.Lamina ? input : null;
            if (step.type == ToolType.Molde)
            {
                main.SetShape(r.main);
                main.t.localPosition = ToolVisual.Center(r.main) + Vector3.forward;
                if (Draft.IsPlastic)
                {
                    // O grão vem de cima, nos sacos: à vista fica só a peça que sai.
                    main.t.gameObject.SetActive(!r.missed);
                    if (offcut != null) offcut.t.gameObject.SetActive(false);
                    moldAt = Time.unscaledTime + 0.3f;
                    return;
                }
                if (offcut == null) offcut = new PartItem(input, stage);
                offcut.t.gameObject.SetActive(true);
                offcut.SetShape(input);
                offcut.t.localPosition = ToolVisual.Center(input) + Vector3.back * (Draft.IsThrough ? 2 : 1);
                return;
            }
            Vector3 c = ToolVisual.Center(input);
            bool cut = step.type == ToolType.Dobrar || !step.Marks && step.type is ToolType.Lamina or ToolType.Broca or ToolType.Torno or ToolType.Fresa;
            main.SetShape(r.main);
            // Cada uma tem a cor da seta por onde sai, a outra mais escura se for a mesma, e é cinzenta transparente se vai para o lixo.
            if (!r.missed && (step.type == ToolType.Lamina || r.offcut != null)) Tint(main, Outlet.Piece(Outlet.Main(Draft), Draft.Nests && SameWay(step)));
            main.t.localPosition = cut ? c + r.mainCenter * S : ToolVisual.Center(r.main);
            bool hasOff = r.offcut != null;
            if (hasOff && offcut == null) offcut = new PartItem(r.offcut, stage);
            if (offcut == null) return;
            offcut.t.gameObject.SetActive(hasOff);
            if (!hasOff) return;
            offcut.SetShape(r.offcut);
            // As duas metades aparecem afastadas, para se ver o corte.
            Vector3 off = c + r.offcutCenter * S + step.Direction * (Together ? 0 : Draft.IsGlass ? 0.09f : 0.14f);
            // Se a sobra é a de baixo, não entra na mesa: fica pousada e é a outra que sobe.
            var lift = Vector3.up * Mathf.Max(0, BeltPath.Top - off.y + r.offcut.size.y * 0.5f * S);
            offcut.t.localPosition = off + lift;
            main.t.localPosition += lift;
            Tint(offcut, Outlet.Piece(step.offcut, !Draft.Nests && SameWay(step)));
        }

        /// <summary>
        /// As duas peças saem pelo mesmo sítio: a que se fez fica com a cor da saída e a outra mais escura.
        /// No jato de água a que se fez é a que o corte tira, e a outra é o resto da chapa.
        /// </summary>
        bool SameWay(ToolStep s) => s.offcut != Offcut.Lixo && s.offcut == Outlet.Main(Draft);

        /// <summary>A altura da mesa, no mundo. Para os ensaios.</summary>
        internal float StageTop => stage.TransformPoint(Vector3.up * BeltPath.Top).y;

        /// <summary>Quanto falta a um braço normal para fazer o passo escolhido, em metros.</summary>
        float farBy;
        /// <summary>Falta-lhe por a peça ser alta?</summary>
        bool farAbove;
        float farTall;

        /// <summary>Vê se o braço chega a este passo. Se não chega, mostra-o já com a extensão que é preciso comprar.</summary>
        void Reach(PartShape input)
        {
            // A meio de um arrasto só se vê se o braço chega quando o rato pára um instante: é preciso experimentar o movimento todo.
            reachAt = 0;
            if (DraggingHandle) { reachAt = Time.unscaledTime; return; }
            Measure(input);
        }

        /// <summary>O que o ecrã diz da peça e o que devia dizer. Para os ensaios.</summary>
        internal (string says, string real) Compared()
        {
            string Now() => match.text + " " + share.text;
            string says = Now();
            Refresh();
            Compare(Product(chain[chain.Count - 1].result.main));
            return (says, Now());
        }

        /// <summary>A peça para a qual ainda faltam tamanhos de serra.</summary>
        PartShape sawFor;
        float sawAt;

        /// <summary>Desde quando falta ver se o braço chega. Zero se está visto.</summary>
        float reachAt;

        void Settle()
        {
            reachAt = 0;
            var input = chain[Selected].input;
            Measure(input);
            tool?.Pose(input, 0, arm, false);
            ShowNotice();
        }

        void Measure(PartShape input)
        {
            farBy = tool != null && arm != null && !chain[Selected].result.missed ? ArmReach.Step(tool, arm, input) : 0;
            (farAbove, farTall) = (arm != null && arm.LackedAbove, input.size.y);
            arm?.Extend(from is { Extended: true } || ArmReach.Lacks(farBy));
            arm?.Mark();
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

        /// <summary>Algum passo deste desenho só se faz com a extensão?</summary>
        internal bool NeedsMore => Draft.IsAssembler ? joint != null && joint.Ok && ArmReach.Lacks(ArmReach.Join(Draft, ArmReach.Key(Draft), first, second)) : Draft.steps.Count > 0 && ArmReach.Lacks(ArmReach.Need(Draft, ArmReach.Key(Draft), TestPiece()));

        void ToggleTest()
        {
            if (Testing) { StopTest(); Refresh(); BuildPanels(); return; }
            StartTest();
        }

        public void StartTest()
        {
            if (Draft.steps.Count == 0) { game.hud.Toast("Junta primeiro uma ferramenta.", true); return; }
            StopTurn();
            arrows?.Show(null);
            if (markRoot) markRoot.gameObject.SetActive(false);
            ClearBody();
            if (tool != null) { Kit.DestroyTree(tool.root); tool = null; }
            Fixtures(null);
            if (guideShape) { Kit.DestroyTree(guideShape); guideShape = null; }
            main.t.gameObject.SetActive(false);
            if (offcut != null) offcut.t.gameObject.SetActive(false);
            handles.style.display = DisplayStyle.None;
            test = new MachineCore(Draft.Clone(false), stage, this) { fine = true };
            test.Extend(from is { Extended: true } || NeedsMore);
            pop = Pop.None;
            asking = false;
            pick = 0;
            adding = false;
            ui.EnableInClassList("testing", true);
            BuildPanels();
        }

        void StopTest()
        {
            if (test == null) return;
            test.Destroy();
            test = null;
            ClearRides();
            ui.EnableInClassList("testing", false);
        }

        bool IMachineHost.TryReserveOut(int slot, PartItem item) => true;
        void IMachineHost.PushOut(int slot, PartItem item) => Leave(slot, item);

        Vector2? pressedAt;

        public void Tick(bool pointerFree)
        {
            if (Sketching) { TickSketch(); return; }
            Follow();
            Weigh();
            if (reachAt > 0 && Time.unscaledTime - reachAt > 0.12f && chainReady && !Draft.IsAssembler) Settle();
            // Com o rato parado, molda os tamanhos de serra que um arrasto pode pedir: um de cada vez, para não se notar.
            if (sawFor != null && tool != null && Time.unscaledTime > sawAt && !(Mouse.current is { } still && (still.leftButton.isPressed || still.delta.ReadValue() != Vector2.zero)))
            {
                sawAt = Time.unscaledTime + 0.05f;
                if (!ToolVisual.Prepare(sawFor)) sawFor = null;
            }
            if (moldAt > 0 && Time.unscaledTime > moldAt && !DraggingHandle && plasticCell != null)
            {
                moldAt = -1;
                plasticCell.Fit(Draft.steps[0].Clone());
            }
            if (Testing)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.05f) * rate;
                test.Tick(dt);
                TickLanes(dt);
            }
            var mouse = Mouse.current;
            TickTurn(mouse, pointerFree);
            bool busy = TickMarks(mouse, pointerFree);
            if (mouse != null && pointerFree && !onArrow && !busy && mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame)
                game.rig.Orbit(mouse.delta.ReadValue());
            if (mouse != null && pointerFree && mouse.leftButton.wasPressedThisFrame && pop != Pop.None) { pop = Pop.None; BuildHead(); }
            // Um clique na vista fecha a escolha das peças; arrastar só a roda.
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) pressedAt = pointerFree && (pick > 0 || adding) ? mouse.position.ReadValue() : (Vector2?)null;
            if (mouse != null && mouse.leftButton.wasReleasedThisFrame && pressedAt is Vector2 was && (mouse.position.ReadValue() - was).magnitude < 5) { if (adding) { adding = false; BuildPanels(); } else Pick(0); }
            TickUi(mouse);
            FrameView();
            PlaceHandles();
            PlaceMarkUi();
            PlaceDims();
            ShowWanted();
        }

        // ---------- Pegas sobre a vista 3D ----------

        bool HasHandles => !Testing && !(markPanel && Marking) && Selected >= 0 && Selected < Draft.steps.Count
                           && chainReady && !Draft.IsBooth && Draft.steps[Selected].type is not (ToolType.Rotador or ToolType.Lixa or ToolType.Polir or ToolType.Tinta);
        bool chainReady => Draft.IsAssembler ? joint != null : Selected < chain.Count && chain[Selected].input != null;

        Vector3 StepPoint()
        {
            if (Draft.IsAssembler) return Stage + joinHandle;
            var input = chain[Selected].input;
            return Stage + ToolVisual.Center(input) + Processor.ToolPoint(input, Draft.steps[Selected]) * S;
        }

        void PlaceHandles()
        {
            bool on = HasHandles;
            PlaceSeals();
            handles.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            PlacePulls();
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
            string was = s.Key();
            var input = chain[Selected].input;
            var ray = PanelRay(panelPos);
            // A fresa anda na face para onde olha. De perfil, essa face não se vê, e anda de frente para quem olha.
            Vector3 look = game.rig.cam.transform.forward;
            bool flat = s.type is ToolType.Fresa or ToolType.Broca && Mathf.Abs(Vector3.Dot(look, s.Direction)) > 0.12f;
            var plane = new Plane(flat ? s.Direction : look, WorkPoint());
            if (!plane.Raycast(ray, out float d)) return;
            Vector3 local = (ray.GetPoint(d) - Stage - ToolVisual.Center(input)) / S;
            for (int a = 0; a < 3; a++)
            {
                if (Idle(s, a)) continue;
                float size = Mathf.Max(0.01f, input.size[a]), at = Mathf.Clamp(local[a] + size * 0.5f, 0, size), step = fine ? 0.01f : 0.05f, to = Mathf.Min(Snap(at, step), size);
                // O meio também conta, mesmo que não seja um número certo.
                if (Mathf.Abs(at - size * 0.5f) < Mathf.Abs(at - to)) to = size * 0.5f;
                s.pos[a] = ToMark(a, at, size, to) / size;
            }
            if (s.Key() != was) Changed(false);
            Say(panelPos, $"{Place(s, 0):0.#} · {Place(s, 1):0.#} · {Place(s, 2):0.#} cm");
        }

        void DragAim(Vector2 panelPos, bool fine)
        {
            var s = Draft.steps[Selected];
            string was = s.Key();
            var ray = PanelRay(panelPos);
            Vector3 c = WorkPoint(), o = ray.origin - c;
            float b = Vector3.Dot(o, ray.direction), q = b * b - o.sqrMagnitude + aimLong * aimLong;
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
            if (s.Key() != was) Changed(false);
            Say(panelPos, $"{s.tilt:0}°");
        }

        static float Cling(float v, float every, float near) => Mathf.Abs(Snap(v, every) - v) < near ? Snap(v, every) : v;

        static float Snap(float v, float s) => Mathf.Round(v / s) * s;

        internal static string Describe(ToolStep s) => GlassCell.Jets(s) ? "Jato: " + JetWay(s) : s.ring ? $"Broca de diamante {s.diameter * 100:0} cm" : s.type switch
        {
            ToolType.Lamina => $"Lâmina {s.tilt:0}°",
            ToolType.Broca => $"{(s.Cup ? "Serra de copo" : "Broca espiral")} {s.diameter * 100:0} cm",
            ToolType.Fresa => (s.Marks ? "Gravar: " : "Fresa: ") + Mill.Name(s),
            ToolType.Torno => "Torno: " + s.profile.ToString().ToLower(),
            ToolType.Prensa => s.made.y > 0 ? "Prensa " + Measures.Cm(s.amount * s.made.y) : "Prensa",
            ToolType.Molde when s.count > 0 => "Molde: " + s.profile.ToString().ToLower(),
            ToolType.Molde => "Forno: " + s.profile.ToString().ToLower(),
            ToolType.Junta => "Juntar: " + s.fixing.ToString().ToLower(),
            ToolType.Rotador => $"Rodar {s.angle:0}° {"XYZ"[s.axis]}",
            ToolType.Dobrar => $"Dobrar {s.angle:0}°",
            ToolType.Rebarbar => "Rebarbar",
            ToolType.Enrolar => $"Enrolar: {Winding.Turns(s)} voltas",
            ToolType.Polir => s.faces switch { 1 => "Polir: topo", 2 => "Polir: lados", _ => "Polir: tudo" },
            ToolType.Lixa => s.faces switch { 1 => "Lixa: topo", 2 => "Lixa: lados", _ => "Lixa: tudo" },
            _ => "Tinta: " + Paints.Name(s.color).ToLower()
        };
    }
}
