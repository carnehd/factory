using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>Rebarbadora, óleo de corte e câmara no braço (-parte acessorios).</summary>
    public sealed partial class GameCheck
    {
        internal static MachineBlueprint Cutter(string name, Substance of, params ToolStep[] steps)
        {
            var b = new MachineBlueprint { name = name, color = 3, rawOf = of, rawForm = RawForm.Cubo };
            b.steps.AddRange(steps);
            return b;
        }
        internal static ToolStep Half() => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.5f, 0.5f), offcut = Offcut.Lixo };
        internal static ToolStep Hole() => new ToolStep { type = ToolType.Broca, diameter = 0.14f, pos = new Vector3(0.5f, 0.5f, 0.5f) };
        internal static ToolStep Deburr() => new ToolStep { type = ToolType.Rebarbar };

        IEnumerator ExtraRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(18, 30);
            double Area(PartShape s, int tag) => s.polys.Where(p => p.tag == tag).Sum(p => p.Area());
            foreach (var of in new[] { Substance.Ferro, Substance.Alumínio })
            {
                var raw = Raw(RawForm.Cubo, of);
                Check(Processor.Apply(raw, Deburr()).missed && Deburring.Why(raw).Contains("não tem nenhum corte"), of + ": sem cortes não há rebarba");
                foreach (var (what, step) in new[] { ("corte", Half()), ("furo", Hole()) })
                {
                    var cut = Processor.Apply(raw, step).main;
                    var r = Processor.Apply(cut, Deburr());
                    Check(!r.missed && Area(r.main, FaceTag.Cut) < 1e-9 && System.Math.Abs(Area(r.main, FaceTag.Clean) - Area(cut, FaceTag.Cut)) < 1e-6 && Mathf.Abs(r.main.volume - cut.volume) < 1e-6f, $"{of}, {what}: fica limpo e com a mesma forma");
                    Check(Sanding.Finish(r.main).Exists(f => f.text == "Sem rebarba") && Processor.Apply(r.main, Deburr()).missed && Deburring.Why(r.main).Contains("já está"), "não se rebarba duas vezes");
                    var path = Deburring.Path.For(cut);
                    Check(path.Edges > 3 && path.Now(1) is PartShape end && Deburring.Of(end) == 2, $"a lima passa por {path.Edges} beiras e no fim está tudo limpo");
                    Check(ShapeText.Of(ShapeText.Read(ShapeText.Of(r.main))) == ShapeText.Of(r.main), "guarda-se com a peça");
                    Check(Deburring.Of(Processor.Apply(r.main, new ToolStep { type = ToolType.Lamina, tilt = 90, pos = new Vector3(0.5f, 0.5f, 0.5f) }).main) == 1, "cortada outra vez, volta a ter rebarba");
                }
            }
            Check(Processor.Apply(Raw(RawForm.Cubo, Substance.Madeira), Deburr()).missed && Deburring.Why(Raw(RawForm.Cubo, Substance.Madeira)).Contains("ferro e alumínio"), "a madeira não se rebarba");
            Check((int)ToolType.Dobrar == 11 && (int)ToolType.Rebarbar == 12, "os desenhos de antes ficam com o que tinham");

            var b = Cutter("Com acessórios", Substance.Ferro, Half(), Hole(), Deburr());
            string wrong = "";
            for (int rot = 0; rot < 4; rot++)
            {
                Clean();
                RobotArm.Longest = 1;
                var m = G.PlaceMachine(b, C(8, 8), rot);
                float bare = m.Strain;
                int money = G.Money;
                if (!G.FitExtra(m, true) || !G.FitExtra(m, false) || G.FitExtra(m, true) || money - G.Money != Balance.OilPrice + Balance.EyePrice) wrong += rot + ": não se montaram; ";
                Give(m, m.center, rot, new PartItem(Raw(RawForm.Cubo, Substance.Ferro), G.world));
                yield return Run(40, () => m.Made > 0);
                if (m.Made == 0) wrong += rot + ": não acabou; ";
                if (Mathf.Abs(m.oil - (Balance.OilTank - 2 * Balance.OilPerCut)) > 1e-4f) wrong += $"{rot}: gastou {Balance.OilTank - m.oil} L; ";
                if (Mathf.Abs(m.Strain - bare * Balance.OilCare) > 1e-4f) wrong += rot + ": não poupou o braço; ";
                if (m.Core.Extras.Said != true || m.caught != 0) wrong += rot + ": a câmara não a deu por certa; ";
                if (RobotArm.Longest > 1.001f) wrong += $"{rot}: o braço esticou {RobotArm.Longest}; ";
            }
            Check(wrong == "", "ferro cortado, furado e rebarbado, com óleo e câmara, nos quatro sentidos: " + wrong);

            // A câmara: uma peça mais baixa, e as três respostas.
            PartShape low = Simple(RawForm.Cubo, Substance.Ferro, 1, 0.6f, 1);
            foreach (EyeMode mode in System.Enum.GetValues(typeof(EyeMode)))
            {
                Clean();
                var m = G.PlaceMachine(Cutter("Só fura", Substance.Ferro, Hole()), C(8, 8), 0);
                G.FitExtra(m, false);
                m.eye = (int)mode;
                Give(m, m.center, 0, new PartItem(low, G.world));
                yield return Run(20, () => m.caught > 0 && (m.off || m.Made > 0), null);
                Check(m.caught == 1 && m.off == (mode == EyeMode.Para) && m.eyeStopped == m.off, $"peça errada, {mode}: apanhada {m.caught}, parada {m.off}");
                if (mode == EyeMode.Para)
                {
                    int had = m.Made;
                    m.off = false;
                    yield return Run(5, () => m.Made > had, null);
                    Check(m.Made == had + 1 && !m.eyeStopped && m.caught == 1, "ligada outra vez, deixa-a passar");
                }
                if (mode == EyeMode.Deita) { yield return Run(1, null, null); Check(m.Core.Empty, "a peça errada não sai da máquina"); }
            }

            // Guardar, mudar de sítio, encher, e uma fábrica de antes.
            Clean();
            var kept = G.PlaceMachine(b, C(8, 8), 1);
            G.FitExtra(kept, true); G.FitExtra(kept, false);
            (kept.oil, kept.eye, kept.caught) = (4.5f, 2, 3);
            Check(Game.OilCost(kept) == 11, $"encher 5,5 L custa {Game.OilCost(kept)} €");
            int paid = kept.Paid;
            kept = G.Move(kept, C(10, 8), 2) as Machine;
            Check(kept.oil == 4.5f && kept.eye == 2 && kept.caught == 3 && kept.Paid == paid && paid == b.Cost + Balance.OilPrice + Balance.EyePrice, "mudar de sítio não perde nada");
            G.Save();
            Crash();
            kept = G.grid.entities.OfType<Machine>().First();
            Check(Mathf.Abs(kept.oil - 4.5f) < 1e-4f && kept.eye == 2 && kept.caught == 3 && kept.Core.Extras != null, $"guarda-se com a fábrica: {kept.oil} L, câmara {kept.eye}");
            Check(G.FillOil(kept) && kept.oil == Balance.OilTank && !G.FillOil(kept), "encher enche");
            var old = JsonUtility.FromJson<FactoryData.MachineData>("{\"rot\":1,\"arm\":1}");
            Check(old.oil - 1 < 0 && old.eye - 1 == -1, "uma máquina de antes não tem óleo nem câmara");
            var wood = G.PlaceMachine(Cutter("Junta", Substance.Madeira, With(Fixing.Cola)), C(4, 4), 0);
            Check(!Machine.CanOil(wood.bp) && wood.CanSee, "a máquina de juntar leva câmara mas não óleo");
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A rebarbadora na Oficina, e comprar e ver o óleo e a câmara (-parte acessorios).</summary>
        IEnumerator ExtraClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(18, 30);
            var b = Dev.GameCheck.Cutter("Suporte de ferro", Substance.Ferro, Dev.GameCheck.Half(), Dev.GameCheck.Hole(), Dev.GameCheck.Deburr());
            g.library.Save(b);
            var at = new Vector2Int(8, 8);
            var m = g.PlaceMachine(b, at, 0);
            g.rig.LookAt(new Vector3(7.7f, 0.7f, 8f), 2.4f, 300, 20);
            g.simSpeed = 1;
            g.FitExtra(m, true); g.FitExtra(m, false);
            yield return Wait(0.5f);
            Shot("parada");
            g.PlaceBin(m.OutCell(0), 0);
            void In(PartShape s) { var p = new PartItem(s, g.world); m.Reserve(p, at); m.Enter(p, at, 0, 0); }
            In(PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Ferro)));
            bool wet = false;
            StartCoroutine(Wets());
            IEnumerator Wets() { while (m.Made == 0) { wet |= m.Core.Extras.Wet; yield return null; } }
            for (int i = 0; i < 24; i++) { if (i == 12) g.rig.LookAt(new Vector3(7.5f, 0.6f, 7.8f), 2.7f, 340, 26); yield return Wait(0.4f); Shot("trabalha_" + i); }
            yield return Until(() => m.Made > 0, 15);
            Check(m.Made > 0, "a máquina acaba a peça");
            Check(m.Core.Extras.Said == true && m.oil < Balance.OilTank, $"a câmara diz que está certa, e gastou-se óleo: {m.oil}");

            Check(wet, "o jato de óleo corre enquanto corta");
            g.rig.LookAt(new Vector3(6.75f, 0.35f, 7.8f), 1.5f, 60, 28);
            yield return Wait(0.4f);
            Shot("deposito");
            yield return Wait(0.2f);
            g.rig.LookAt(new Vector3(8, 0, 7), 9, 200, 50);
            yield return Wait(0.5f);
            yield return Click(ScreenOf(at, 0));
            yield return Wait(0.5f);
            yield return ClickUi("card-details");
            yield return Wait(0.5f);
            yield return ClickUi("page-improve");
            yield return Wait(0.6f);
            Shot("melhorar");
            Check(Seen(Root.Q("oil-fill")) && Seen(Root.Q("eye-mode")), "as duas linhas com o que se pode fazer");
            m.oil = 3;
            yield return Wait(0.3f);
            yield return ClickUi("oil-fill");
            yield return Wait(0.3f);
            Check(m.oil == Balance.OilTank, $"o botão enche: {m.oil}");
            yield return ClickUi("eye-mode");
            yield return Wait(0.3f);
            Check(m.eye == 1, $"o botão muda o que a câmara faz: {m.eye}");
            yield return ClickUi("window-close");
            yield return Wait(0.5f);
            Shot("fechada");
            yield return Wait(0.2f);
            g.rig.LookAt(new Vector3(7.5f, 0.45f, 7.8f), 2.7f, 20, 30);
            In(Dev.GameCheck.Simple(RawForm.Cubo, Substance.Ferro, 0.6f, 1, 1));
            yield return Until(() => m.off, 25);
            Check(m.off, "a câmara pára a máquina com uma peça errada");
            yield return Wait(0.3f);
            Shot("errada");
            yield return Wait(0.3f);

            g.OpenWorkshop(b);
            yield return Wait(1);
            Shot("oficina");
            Check(Seen(Root.Q("tool-Rebarbar")) || g.workshop != null, "a rebarbadora abre na Oficina");
        }
    }
}
