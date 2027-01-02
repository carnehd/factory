using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Kind = Factory.RealService.Kind;
using State = Factory.RealService.State;
using Target = Factory.RealService.Target;

namespace Factory
{
    /// <summary>O que os dois ensaios da manutenção fazem à mão, sem esperar pelo relógio.</summary>
    static class CareHands
    {
        /// <summary>Segura numa coisa até acontecer o que se quer. Falso se não aconteceu.</summary>
        public static bool Hold(ArmService s, Target g, System.Func<bool> done, float seconds = 12)
        {
            s.forced = g;
            for (float t = 0; t < seconds && !done(); t += 0.05f) s.Tick(0.05f, false);
            s.forced = default;
            for (int i = 0; i < 3; i++) s.Tick(0.05f, false);
            return done();
        }

        public static bool Open(ArmService s, int z)
        {
            var m = s.model;
            for (int i = z * RealService.Studs; i < (z + 1) * RealService.Studs; i++) { int n = i; if (!Hold(s, new Target(Kind.Nut, n), () => m.NutAt(n) == State.Away)) return false; }
            return Hold(s, new Target(Kind.Part, z), () => m.Where(z) == State.Away);
        }

        public static Target New(int z) => new Target(z == RealService.Wrist ? Kind.Belt : z == RealService.Shoulder ? Kind.Ring : Kind.Motor, 0);

        public static bool Swap(ArmService s, int z)
        {
            var m = s.model;
            return Hold(s, New(z), () => s.done[z] && !m.Swapping && (z != RealService.Motor || m.Where(z) == State.On));
        }

        public static bool Shut(ArmService s, int z)
        {
            var m = s.model;
            if (z != RealService.Motor && !Hold(s, new Target(Kind.Part, z), () => m.Where(z) == State.On && m.Pulled(z) <= 0)) return false;
            for (int i = z * RealService.Studs; i < (z + 1) * RealService.Studs; i++) { int n = i; if (!Hold(s, new Target(Kind.Nut, n), () => m.NutAt(n) == State.On && m.Loose(n) <= 0)) return false; }
            return true;
        }
    }
}

namespace Factory.Dev
{
    /// <summary>O desgaste dos braços e as duas manutenções (-parte desgaste).</summary>
    public sealed partial class GameCheck
    {
        IEnumerator CareRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(26, 26);
            PartShape cube = Raw(RawForm.Cubo, Substance.Madeira);
            ToolStep Cut(float y) => new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, y, 0.5f) };
            var plain = ReachTrial.Make("Corte", 0, Cut(0.5f));
            G.library.Save(plain);

            // Quanto custa por dia, e de quanto em quanto tempo.
            double auto = Balance.ArmDay, hand = 0;
            for (int z = 0; z < 3; z++) hand += Balance.HandPrice[z] / (Balance.ArmLife[z] * 0.65);
            Check(System.Math.Abs(auto - Balance.MachineUpkeep) < 1 && hand < auto * 0.56, $"sempre a trabalhar, um braço custa {auto:0.0} € por dia na automática e {hand:0.0} € à mão; antes pagava {Balance.MachineUpkeep} €. Trocar a cada: "
                + string.Join(", ", Enumerable.Range(0, 3).Select(z => $"{Balance.ArmParts[z].ToLower()} {Balance.ArmLife[z] * 0.65f:0.0} dias")));

            // Só se gasta a trabalhar, cada peça ao seu ritmo.
            var m = G.PlaceMachine(plain, C(13, 13), 1);
            G.PlaceBin(m.OutCell(0), 0);
            int calls = 0;
            for (int i = 0; i < 200; i++) ArmCare.Step(G);
            Check(m.Wear == 0, "parada não se gasta");
            Give(m, m.center, 1, new PartItem(cube, G.world));
            yield return Run(0.5f);
            var was = (float[])m.wear.Clone();
            for (; calls < 600; calls++) ArmCare.Step(G);
            float days = calls * BeltCare.Every / (float)Accounts.DaySteps;
            Check(Accounts.Working(m) && Enumerable.Range(0, 3).All(z => Mathf.Abs(m.wear[z] - was[z] - days / Balance.ArmLife[z]) < 0.002f), $"meio dia a trabalhar gasta {string.Join(", ", m.wear.Select(w => $"{w * 100:0}%"))}");
            G.LayFloor(0, new RectInt(13, 13, 1, 1), 2);
            was = (float[])m.wear.Clone();
            for (int i = 0; i < 120; i++) ArmCare.Step(G);
            Check(Mathf.Abs((m.wear[1] - was[1]) * Balance.ArmLife[1] / 0.1f - 0.8f) < 0.02f, "por cima de resina cinza gasta-se 20% mais devagar");
            G.LayFloor(0, new RectInt(13, 13, 1, 1), 0);
            yield return Run(12, () => m.Core.Processed == 1);

            // Gasto trabalha mais devagar, e nunca para.
            var times = new List<float>();
            string named = "";
            foreach (float w in new[] { 0f, 0.4f, 0.7f, 1f })
            {
                yield return Run(3);
                m.SetWear(new[] { 0, 0, w });
                int before = m.Core.Processed;
                float t = 0;
                Give(m, m.center, 1, new PartItem(cube, G.world));
                yield return Run(40, () => m.Core.Processed > before, () => t += Step);
                times.Add(t);
                named += $"{Balance.WearNames[Balance.WearState(m.Wear)]} {t:0.0} s, ";
            }
            Check(times[0] < times[1] && times[1] < times[2] && times[2] < times[3] && times[3] < times[0] * 2.05f && times[3] > times[0] * 1.5f, "a mesma peça: " + named);

            // Guardar, mudar de sítio, guardar como linha, vender e apagar.
            m.SetWear(new[] { 0.5f, 0.7f, 0.2f });
            int owed = ArmCare.Owed(m.wear), cost = m.Paid;
            Check(owed == 30 && m.Refund == cost - owed, $"apagar desconta a manutenção que falta: {cost} € − {owed} €");
            m = G.Move(m, C(19, 13), 2) as Machine;
            Check(m != null && Mathf.Approximately(m.wear[1], 0.7f) && m.Paid == cost && m.Refund == cost - owed, "mudar de sítio leva o desgaste e não custa nada");
            int cash = G.Money;
            var line = G.StoreThings(0, new Entity[] { m }, "Uma");
            Check(line != null && line.Value == cost - owed, $"guardada como linha vale {line?.Value} €");
            bool put = G.PutLine(line, 0, line.HomeSpot, 0);
            m = G.grid.entities.OfType<Machine>().FirstOrDefault();
            Check(put && m != null && Mathf.Approximately(m.wear[0], 0.5f) && G.Money == cash, "e volta com o mesmo desgaste, sem dinheiro a mudar");
            G.RemoveEntity(m);
            Check(G.Money == cash + cost - owed, "apagada, devolve o que custou menos a manutenção");

            // A automática.
            Clean();
            m = G.PlaceMachine(plain, C(13, 13), 1);
            int daily = G.accounts.Today.parts, built = G.accounts.Today.built;
            cash = G.Money;
            Check(!G.CareArm(m) && G.Money == cash, "nova, não há nada para trocar");
            m.SetWear(new[] { 0.7f, 0.5f, 0.95f });
            Check(G.CareArm(m) && cash - G.Money == 25 && m.wear[0] == 0 && m.wear[1] == 0.5f && m.wear[2] == 0, "a automática troca só as gastas: rolamento e correia, 25 €");
            Check(G.CareArm(m) && cash - G.Money == 55 && m.Wear == 0, "e sem gastas, a que já abranda o braço");
            var today = G.accounts.Today;
            Check(today.parts - daily == 55 && today.built == built && today.Care >= 55 && today.Profit == today.Income - today.Bills - today.material - today.parts, "conta como manutenção no lucro do dia, e não como obra");
            SetMoney(5);
            m.SetWear(new[] { 0, 1f, 0 });
            Check(!G.CareArm(m) && G.Money == 5 && m.wear[1] == 1, "sem dinheiro não se troca nada");
            SetMoney(500000);
            Check(G.accounts.Now().upkeep < 0.01 + Balance.ForkliftUpkeep * 2 + G.grid.entities.Where(e => !(e is Machine)).Count() * 15, "a máquina já não paga manutenção por dia");
            G.RemoveEntity(m);

            // À mão, na própria máquina, nos quatro sentidos.
            string bad = "";
            for (int rot = 0; rot < 5; rot++)
            {
                Clean();
                // A quinta volta é com a extensão, apertada entre outras.
                m = G.PlaceMachine(plain, C(13, 13), rot & 3);
                if (rot == 4) G.ExtendArm(m);
                var near = G.PlaceMachine(plain, C(13, 13) + Dir.Cell(m.rot + 1 & 3) * 2, m.rot);
                var close = G.PlaceMachine(plain, C(13, 13) - Dir.Cell(m.rot + 1 & 3) * 2, m.rot);
                G.PlaceBin(m.OutCell(0), 0);
                foreach (var x in new[] { near, close }) if (x == null) bad += $"{rot}: não coube a vizinha; ";
                if (m == null || near == null || close == null) { Check(false, $"volta {rot}: {m != null} {near != null} {close != null}, dinheiro {G.Money}"); yield break; }
                Give(m, m.center, m.rot, new PartItem(cube, G.world));
                yield return Run(0.4f);
                Renderer[] Looks(GameObject go) => go.GetComponentsInChildren<MeshRenderer>(true);
                var mats = Looks(near.go).Select(r => r.sharedMaterial).ToList();
                var arm = m.Core.Arm;
                int turret = arm.Turret.childCount, fork = arm.Fork.childCount, shown = Looks(m.Core.root).Count(r => r.gameObject.activeInHierarchy);
                m.SetWear(new[] { 0.95f, 0.7f, 0.95f });
                cash = G.Money;
                RobotArm.Longest = 1;
                G.StartServing(m);
                var s = G.Service;
                if (s == null) { Check(false, $"volta {rot}: não abriu. {G.Walking} {G.Driving} {G.workshop.IsOpen} {m.HasArm} {m.removed}"); yield break; }
                if (!G.Serving || m.Core.Processed != 1 || m.CanEnter(m.center, m.rot)) bad += $"{rot}: não acabou a peça que tinha, ou aceita outra; ";
                for (int i = 0; i < 400 && !s.Ready; i++) s.Tick(0.05f, false);
                if (!Looks(near.go).All(r => r.sharedMaterial != mats[0]) || s.Faded == 0) bad += $"{rot}: a vizinha não ficou transparente; ";
                if (Vector3.Distance(arm.Turret.position, m.Core.root.transform.TransformPoint(arm.foot)) > 0.01f) bad += $"{rot}: a torre saiu do sítio; ";
                // A tampa do ombro aberta fica virada para o carrinho.
                Vector3 cap = s.model.Centre(RealService.Shoulder), tray = s.model.t.TransformPoint(s.bench + Vector3.up * RealService.MatTop);
                float to = Vector3.Distance(cap, tray);
                if (to > 1.9f) bad += $"{rot}: o carrinho ficou a {to:0.00}; ";
                if (s.model.Blocked(CareHands.New(0)) == null) bad += $"{rot}: deixa trocar com a tampa posta; ";
                foreach (int z in new[] { 0, 1, 2 })
                {
                    if (!CareHands.Open(s, z)) bad += $"{rot}: não abriu {z}; ";
                    int was2 = G.Money;
                    if (!CareHands.Swap(s, z) || was2 - G.Money != Balance.HandPrice[z] || m.wear[z] != 0) bad += $"{rot}: não trocou {z} ({was2 - G.Money} €); ";
                    if (z != 1 && s.model.Blocked(CareHands.New(z)) is not ("Já foi trocada." or "Já foi trocado.")) bad += $"{rot}: deixa trocar {z} duas vezes ({s.model.Blocked(CareHands.New(z))}); ";
                    // A última fica por fechar: sair monta-a.
                    if (z != 2 && !CareHands.Shut(s, z)) bad += $"{rot}: não fechou {z}; ";
                }
                if (cash - G.Money != 28 || s.Paid != 28) bad += $"{rot}: pagou {cash - G.Money} €; ";
                s.Close();
                for (int i = 0; i < 2000 && G.Serving; i++) if (!s.Tick(0.05f, false)) G.StopServing();
                if (G.Serving || m.Serving) bad += $"{rot}: não saiu; ";
                if (RobotArm.Longest > 1.0001f) bad += $"{rot}: o braço esticou; ";
                if (!Looks(near.go).Select(r => r.sharedMaterial).SequenceEqual(mats)) bad += $"{rot}: a vizinha não voltou ao que era; ";
                if (arm.Turret.childCount != turret || arm.Fork.childCount != fork || Looks(m.Core.root).Count(r => r.gameObject.activeInHierarchy) != shown) bad += $"{rot}: o braço não voltou ao que era ({arm.Turret.childCount}/{turret}, {Looks(m.Core.root).Count(r => r.gameObject.activeInHierarchy)}/{shown}); ";
                Give(m, m.center, m.rot, new PartItem(cube, G.world));
                yield return Run(12, () => m.Core.Processed == 2);
                if (m.Core.Processed != 2) bad += $"{rot}: depois não trabalha; ";
            }
            Check(bad == "", "à mão troca-se o rolamento, o motor e a correia por 28 €, nos quatro sentidos, com máquinas dos dois lados e com a extensão, e fica tudo como estava. " + bad);

            // Uma peça boa não se troca, e a meio a máquina pode desaparecer.
            m = G.grid.entities.OfType<Machine>().First();
            m.SetWear(new[] { 0.1f, 0.1f, 0.5f });
            G.StartServing(m);
            var one = G.Service;
            for (int i = 0; i < 400 && !one.Ready; i++) one.Tick(0.05f, false);
            CareHands.Open(one, 0);
            Check(one.model.Blocked(CareHands.New(0)) == "O que está no braço ainda está bom.", $"um rolamento bom não se troca: {one.model.Blocked(CareHands.New(0))}");
            one.Close();
            for (int i = 0; i < 2000 && G.Serving; i++) if (!one.Tick(0.05f, false)) G.StopServing();
            Check(!G.Serving && one.Paid == 0 && m.wear[2] == 0.5f, "e sair sem trocar não custa nada");

            // Uma de juntar.
            Clean();
            var join = new MachineBlueprint { name = "Junta", color = 1 };
            join.steps.Add(new ToolStep { type = ToolType.Junta, fixing = Fixing.Cola });
            G.library.Save(join);
            m = G.PlaceMachine(join, C(13, 13), 1);
            m.SetWear(new[] { 0.95f, 0, 0 });
            Give(m, m.Second, 1, new PartItem(cube, G.world));
            yield return Run(2);
            G.StartServing(m);
            one = G.Service;
            for (int i = 0; i < 400 && !one.Ready; i++) one.Tick(0.05f, false);
            bool did = CareHands.Open(one, 0) && CareHands.Swap(one, 0);
            one.Close();
            for (int i = 0; i < 2000 && G.Serving; i++) if (!one.Tick(0.05f, false)) G.StopServing();
            Check(did && !G.Serving && m.Wear == 0, "numa máquina de juntar também, com uma peça já à espera");
            G.PlaceBin(m.OutCell(0), 0);
            Give(m, m.center, 1, new PartItem(cube, G.world));
            yield return Run(16, () => m.Core.Processed == 1);
            Check(m.Core.Processed == 1, "e depois junta-as");

            // O forno não tem este braço.
            Check(!new[] { "Forno" }.Any(n => G.library.items.Any(b => b.name == n && ArmReach.Key(b) != null)), "o forno fica como estava");

            // Guardar e abrir a meio do desgaste, e um ficheiro de antes.
            G.warehouse.Endless = true;
            Clean();
            G.ResizeWarehouse(26, 26);
            var trial = CareTrial.Build(G);
            var kept = trial.Select(x => string.Join(" ", x.wear.Select(w => w.ToString("0.000")))).ToList();
            G.Save();
            yield return Crash();
            var all = G.grid.entities.OfType<Machine>().ToList();
            Check(all.Select(x => string.Join(" ", x.wear.Select(w => w.ToString("0.000")))).SequenceEqual(kept), "o desgaste guarda-se com a fábrica");
            var data = JsonUtility.FromJson<FactoryData.MachineData>("{\"cell\":{\"x\":1,\"y\":2},\"rot\":1,\"design\":0,\"paid\":100,\"made\":5,\"id\":7,\"test\":0}");
            all[0].SetWear(data.wear);
            Check(all[0].Wear == 0, "uma máquina de um ficheiro de antes abre com o braço novo");
            G.warehouse.Endless = true;
            yield return Run(120, () => all.All(x => x.Made > 3));
            Check(all.All(x => x.Made > 3 && x.Wear > 0), "na fábrica de ensaio trabalham todas: " + string.Join(" ", all.Select(x => x.Made)));
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A manutenção nos Detalhes e à mão, com o rato (-parte desgaste).</summary>
        IEnumerator CareClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.warehouse.Endless = true;
            var all = CareTrial.Build(g);
            g.simSpeed = 1;
            yield return Wait(4);
            g.rig.LookAt(new Vector3(6, 0.9f, 11.5f), 7, -30, 28);
            g.hud.ShowCard(all[1]);
            g.hud.Details = true;
            yield return Wait(0.8f);
            Shot("desgaste_detalhes");
            yield return Wait(0.2f);
            Check(Seen(Root.Q("about-care-auto")) && Seen(Root.Q("about-care-hand")), "os Detalhes mostram o desgaste e as duas manutenções");
            g.hud.Open(Hud.Window.None);
            g.hud.ShowCard(all[2]);
            g.hud.Details = true;
            yield return Wait(0.5f);
            int money = g.Money;
            yield return ClickUi("about-care-auto");
            yield return Wait(0.4f);
            Check(all[2].wear[2] < 0.1f && g.accounts.Today.parts == 10, $"a automática troca a correia num clique ({g.accounts.Today.parts} €)");

            // À mão, com o rato a sério numa porca, e o resto pelo mesmo caminho.
            foreach (int which in new[] { 1, 0, 3 })
            {
                var m = all[which];
                if (which == 3) m.SetWear(new[] { 0.95f, 0.95f, 0.95f });
                g.hud.Open(Hud.Window.None);
                g.hud.ShowCard(m);
                g.hud.Details = true;
                yield return Wait(0.5f);
                yield return ClickUi("about-care-hand");
                yield return Until(() => g.Serving && g.Service.Ready, 10);
                var s = g.Service;
                yield return Wait(1.2f);
                Shot($"desgaste_{which}_braco");
                yield return Wait(0.2f);
                Check(g.Serving && Seen(Root.Q("service-panel")) && !Seen(Root.Q("ring")), $"{m.bp.name}: abre a manutenção, e os botões de construir desaparecem");
                foreach (var (z, view) in new[] { (0, "service-part-0"), (1, "service-part-1"), (2, "service-part-2") })
                {
                    yield return ClickUi(view);
                    yield return Wait(1.2f);
                    Shot($"desgaste_{which}_zona{z}");
                    yield return Wait(0.2f);
                    int seen = 0;
                    for (int i = z * 4; i < z * 4 + 4; i++)
                    {
                        s.fake = mouse;
                        yield return MoveTo(g.rig.cam.WorldToScreenPoint(s.model.Stud(i).at));
                        if (s.Over.kind == Kind.Nut && s.Over.i == i) seen++;
                    }
                    Check(seen >= (z == 1 ? 2 : 4), $"{m.bp.name}, zona {z}: {seen} porcas apanham-se com o rato");
                    if (which == 1 && z == 0)
                    {
                        Vector2 at = g.rig.cam.WorldToScreenPoint(s.model.Stud(1).at);
                        yield return MoveTo(at);
                        Shot("desgaste_dica");
                        InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
                        yield return Until(() => s.model.NutAt(1) == State.Away, 6);
                        InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
                        yield return Wait(0.3f);
                        Check(s.model.NutAt(1) == State.Away, "segurar o botão numa porca tira-a");
                    }
                    s.fake = null;
                    CareHands.Open(s, z);
                    yield return Wait(0.6f);
                    Shot($"desgaste_{which}_aberto{z}");
                    yield return Wait(0.2f);
                    if (Balance.WearState(m.wear[z]) > 0)
                    {
                        s.fake = mouse;
                        yield return ClickUi("service-view-Carrinho");
                        yield return Wait(1.2f);
                        if (z == 0) { Shot($"desgaste_{which}_carrinho"); yield return Wait(0.2f); }
                        s.fake = null;
                        Check(CareHands.Swap(s, z) && m.wear[z] < 0.05f, $"{m.bp.name}: troca a peça da zona {z}");
                    }
                    if (z == 1) CareHands.Shut(s, z);
                }
                yield return ClickUi("service-view-Braço");
                yield return Wait(1);
                Shot($"desgaste_{which}_tudo");
                yield return Wait(0.2f);
                yield return ClickUi("service-leave");
                yield return Until(() => !g.Serving, 40);
                yield return Wait(1);
                Check(!g.Serving && g.hud.Details, $"{m.bp.name}: sair monta tudo e volta aos Detalhes");
                int made = m.Made;
                yield return Until(() => m.Made > made, 60);
                Check(m.Made > made, "e a máquina volta a trabalhar");
            }
            Shot("desgaste_fim");
            yield return Wait(0.2f);
        }
    }
}
