using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>O alcance do braço (-parte alcance): nunca estica, fica parado e diz porquê, e a extensão resolve.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator ReachRules()
        {
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(26, 26);
            PartShape cube = Raw(RawForm.Cubo, Substance.Madeira), iron = Raw(RawForm.Cubo, Substance.Ferro);
            ToolStep near = ReachTrial.Slope(0), far = ReachTrial.Slope(180), half = ReachTrial.Half(), blue = new ToolStep { type = ToolType.Tinta, color = 1 };
            PartShape Do(PartShape s, params ToolStep[] steps) { foreach (var t in steps) s = Processor.Apply(s, t).main; return s; }
            float Need(params ToolStep[] steps) { var b = ReachTrial.Make("x", 0, steps); return ArmReach.Need(b, ArmReach.Key(b), cube); }

            // O Telhado azul: sem extensão, com um passo Rodar.
            var roof = G.orders.Upcoming.Concat(new[] { G.orders.Current }).FirstOrDefault(o => o.title == "Telhado azul");
            var turned = Do(cube, near, half, near, blue);
            float straight = Need(near, far), round = Need(near, half, near);
            Check(ArmReach.Lacks(straight) && !ArmReach.Beyond(straight) && !ArmReach.Lacks(round), $"Telhado azul: a segunda lâmina fica a {straight * 100:0.0} cm; a rodar a peça antes, a {round * 100:0.0} cm");
            Check(roof != null && roof.Accepts(turned), $"e a peça feita a rodar é aceite pela encomenda (parecida {(roof != null ? turned.Similarity(roof.target) : 0):0.000})");

            // Tudo o que o jogo pede ou traz feito se faz com o braço normal, ou com a extensão.
            string lacking = "";
            foreach (var b in G.library.items) if (ArmReach.Key(b) is string k && !b.IsAssembler && ArmReach.Need(b, k, PartShape.Raw(new RawKind(b.rawForm, b.rawOf))) is float n && ArmReach.Lacks(n)) lacking += $"{b.name}: {n * 100:0} cm; ";
            Debug.Log("[Jogo] certo: desenhos que vêm com o jogo e precisam de extensão: " + (lacking == "" ? "nenhum" : lacking));

            // Um varão de 120 cm em pé: o braço normal chega ao cimo, seja qual for a peça que mediu antes, e fura dois seguidos sem esticar.
            {
                var rod = Do(Raw(RawForm.Varão, Substance.Alumínio), new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = 0.854f });
                var step = new ToolStep { type = ToolType.Broca, pos = Vector3.one * 0.5f, diameter = 0.24f, cup = true, amount = 1 };
                var drill = ReachTrial.Make("Furar em pé", 0, step);
                PartShape At(float cm) => Do(rod, new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, cm / 120, 0.5f) });
                string odd = "";
                foreach (float cm in new[] { 119f, 5, 118, 117, 60, 116 }) if (ArmReach.Need(drill, ArmReach.Key(drill), At(cm)) is float n && ArmReach.Lacks(n)) odd += $"{cm} cm: faltam {n * 100:0.0}; ";
                Check(odd == "" && !ArmReach.Lacks(ArmReach.Need(drill, ArmReach.Key(drill), rod)), "a medida não depende da peça de antes. " + odd);
                var m = G.PlaceMachine(drill, C(13, 13), 1);
                var bin = G.PlaceBin(m.OutCell(0), 0);
                RobotArm.Longest = 1;
                PartShape last = null;
                for (int i = 0; i < 2; i++)
                {
                    var item = new PartItem(rod, G.world);
                    if (!m.Takes(item, m.center)) { item.Destroy(); break; }
                    Give(m, m.center, 1, item);
                    int made = i + 1;
                    yield return Run(20, () => m.Core.Processed == made && m.Core.Empty, () => { if (m.LastOut(m.OutCell(0)) is PartShape s) last = s; });
                }
                Check(m.Core.Processed == 2 && last != null && last.volume < rod.volume * 0.7f && RobotArm.Longest < 1.0001f, $"o varão de alumínio de 120 cm fura-se em pé com o braço normal, sem esticar ({m.Core.Processed} feitos, {RobotArm.Longest:0.0000})");
                G.RemoveThings(new Entity[] { bin, m });
                // As frases, uma de cada.
                var (tall, cut) = ArmReach.Say(new ArmReach.Gap(0.12f, step, 0, true, 1.4f), false, 1.25f);
                Check(tall == "o braço não chega ao cimo da peça para a furar. A peça tem 140 cm de altura e ao braço faltam 12 cm" && cut == "Corta-a antes para 125 cm ou menos, ou compra a extensão do braço (150 €), que chega mais 30 cm.", tall + ". " + cut);
                var (never, turn) = ArmReach.Say(new ArmReach.Gap(0.5f, step, 3, false, 1), true);
                Check(never == "o braço não chega, nem com a extensão, ao sítio que ia furar no passo 3. Ao braço faltam 50 cm" && turn == "Roda a peça antes desta máquina, ou muda o desenho.", never + ". " + turn);
            }

            // Sem extensão fica à porta. Com ela, trabalha e nunca estica. Nos quatro sentidos.
            string bad = "";
            for (int rot = 0; rot < 4; rot++)
            {
                var b = ReachTrial.Make("Longe", 0, near, far);
                int money = G.Money;
                var m = G.PlaceMachine(b, C(13, 13), rot);
                G.PlaceBin(m.OutCell(0), 0);
                int paid = money - G.Money;
                var item = new PartItem(cube, G.world);
                if (m.Arm != 1 || m.Takes(item, m.center)) bad += $"{rot}: uma máquina nova aceitou; ";
                m.Refuse(item, m.center);
                if (G.hud.WalkState(m) != "O braço não chega" || !m.Refusing.Contains("faltam 8 cm")) bad += $"{rot}: {G.hud.WalkState(m)} {m.Refusing}; ";
                money = G.Money;
                if (!G.ExtendArm(m) || money - G.Money != Balance.ExtendPrice || G.ExtendArm(m) || !m.Takes(item, m.center)) bad += $"{rot}: a extensão não ficou; ";
                RobotArm.Longest = 1;
                Give(m, m.center, rot, item);
                PartShape last = null;
                yield return Run(12, () => m.Core.Processed == 1);
                yield return Run(1.5f, null, () => { if (m.LastOut(m.OutCell(0)) is PartShape s) last = s; });
                if (last == null || Mathf.Abs(last.volume - Do(cube, near, far).volume) > 1e-4f) bad += $"{rot}: não fez a peça; ";
                if (RobotArm.Longest > 1.0001f) bad += $"{rot}: faltaram {(RobotArm.Longest - 1) * 150:0.0} cm; ";
                // Mudar de sítio leva-a, e apagar devolve o que custou.
                var moved = G.Move(m, C(19, 13), rot + 1 & 3) as Machine;
                if (moved == null || !moved.Extended || moved.Refund != b.Cost + Balance.ExtendPrice) bad += $"{rot}: ao mudar perdeu a extensão; ";
                G.RemoveThings(new[] { G.grid[C(13, 13) + Dir.Cell(rot)], (Entity)moved });
            }
            Check(bad == "", $"um corte a 8 cm: sem extensão a peça fica à porta; com ela ({Balance.ExtendPrice} €) faz-se, sem esticar, nos quatro sentidos. " + bad);

            // Uma máquina de antes recebe-a grátis quando lhe faz falta, e não antes.
            {
                var data = JsonUtility.FromJson<FactoryData.MachineData>("{\"cell\":{\"x\":1,\"y\":2},\"rot\":1,\"design\":0,\"paid\":100,\"made\":5,\"id\":7,\"test\":0}");
                var b = ReachTrial.Make("De antes", 0, near, far);
                var m = new Machine(b, C(13, 13), 1, G.world, 100);
                m.SetArm(data.arm);
                G.grid.Add(m);
                Check(data.arm == 0 && m.Arm == 0 && !m.Extended, "num ficheiro de antes, a máquina abre como estava");
                int money = G.Money;
                Check(m.Takes(new PartItem(cube, G.world), m.center) && m.Extended && G.Money == money && m.Refund == 100, "e quando chega uma peça longe recebe a extensão, sem pagar e sem contar para o que se devolve");
                G.RemoveEntity(m);
            }

            // Medir o alcance de uma junção dá o mesmo que vê-la numa máquina a sério.
            foreach (JointFace face in System.Enum.GetValues(typeof(JointFace)))
            {
                var j = new MachineBlueprint { name = "Junta", color = 1 };
                j.steps.Add(new ToolStep { type = ToolType.Junta, fixing = Fixing.Cola, face = face });
                var made = Joint.MakeCached(cube, cube, j.steps[0]);
                float need = ArmReach.Join(j, ArmReach.Key(j), cube, cube);
                var m = G.PlaceMachine(j, C(13, 13), 1);
                m.SetArm(2);
                RobotArm.Longest = 1;
                var arm = (RobotArm)typeof(MachineCore).GetField("arm", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(m.Core);
                arm.Lacked = 0;
                Give(m, m.center, 1, new PartItem(cube, G.world));
                Give(m, m.Second, 1, new PartItem(cube, G.world));
                yield return Run(14, () => m.Core.Processed == 1);
                Check(!made.Ok || Mathf.Abs(arm.Lacked - need) < 0.012f, $"juntar cubos, {face}: medido {need * 100:0.0} cm, na máquina {arm.Lacked * 100:0.0} cm (cabe {made.Ok}, {made.problem}, feitas {m.Core.Processed})");
                G.RemoveEntity(m);
            }

            // Juntar: das junções que cabem num tapete, alguma fica longe?
            {
                string longest = "";
                float most = 0;
                int n = 0;
                MachineBlueprint worstJoin = null;
                PartShape one = null, two = null;
                var small = Do(cube, new ToolStep { type = ToolType.Lamina, pos = Vector3.one * 0.5f });
                foreach (JointFace face in System.Enum.GetValues(typeof(JointFace)))
                    foreach (var fix in new[] { Fixing.Cola, Fixing.Encaixe })
                        foreach (var (a, b, say) in new[] { (cube, cube, "cubo e cubo"), (cube, small, "cubo e meio cubo"), (small, small, "meios cubos"), (Raw(RawForm.Tábua, Substance.Madeira), cube, "tábua e cubo"), (Raw(RawForm.Barra, Substance.Madeira), Raw(RawForm.Barra, Substance.Madeira), "barras"), (Raw(RawForm.Barra, Substance.Madeira), cube, "barra e cubo") })
                            foreach (float shift in new[] { 0f, 0.3f, -0.3f })
                            {
                                var j = new MachineBlueprint { name = "Junta", color = 1 };
                                j.steps.Add(new ToolStep { type = ToolType.Junta, fixing = fix, face = face, shiftA = shift });
                                if (!Joint.MakeCached(a, b, j.steps[0]).Ok) continue;
                                n++;
                                float need = ArmReach.Join(j, ArmReach.Key(j), a, b);
                                if (need > most) (most, longest, worstJoin, one, two) = (need, $"{say}, {face}, {fix}, {shift}", j, a, b);
                            }
                Check(!ArmReach.Beyond(most), $"{n} junções que cabem num tapete: a pior fica a {most * 100:0.0} cm ({longest})");
                if (ArmReach.Lacks(most))
                {
                    var m = G.PlaceMachine(worstJoin, C(13, 13), 1);
                    G.PlaceBin(m.OutCell(0), 0);
                    Give(m, m.center, 1, new PartItem(one, G.world));
                    Give(m, m.Second, 1, new PartItem(two, G.world));
                    yield return Run(12);
                    Check(m.Core.Processed == 0 && m.Core.Far != null && G.hud.WalkState(m) == "O braço não chega", $"essa máquina espera com as peças ({m.Core.Far})");
                    G.ExtendArm(m);
                    RobotArm.Longest = 1;
                    yield return Run(14, () => m.Core.Processed == 1);
                    Check(m.Core.Processed == 1 && RobotArm.Longest < 1.0001f, $"comprada a extensão, junta-as sem esticar ({RobotArm.Longest:0.0000})");
                    G.RemoveThings(new[] { G.grid[m.OutCell(0)], (Entity)m });
                }
            }

            // Uma grelha de cortes, furos e fresas: a extensão chega sempre, e o punho fica mesmo na ponta.
            float worst = 0;
            int cases = 0, lack = 0;
            string beyond = "";
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (RawForm form in new[] { RawForm.Cubo, RawForm.Cilindro, RawForm.Varão, RawForm.Tábua })
                foreach (float tilt in new[] { 0f, 30, 60, 90 })
                    foreach (float yaw in new[] { 0f, 90, 180, 270 })
                        foreach (float x in new[] { 0.1f, 0.9f })
                            foreach (var type in new[] { ToolType.Lamina, ToolType.Broca, ToolType.Fresa })
                            {
                                var step = new ToolStep { type = type, tilt = tilt, yaw = yaw, diameter = 0.1f, pos = new Vector3(x, type == ToolType.Lamina ? 0.2f : 0.5f, 0.5f), depth = 0.1f, size = Vector3.one * 0.8f };
                                var b = ReachTrial.Make("grelha", 0, step);
                                float n = ArmReach.Need(b, ArmReach.Key(b), Raw(form, Substance.Madeira));
                                cases++;
                                if (ArmReach.Lacks(n)) lack++;
                                if (ArmReach.Beyond(n)) beyond += $"{type} {form} {tilt} {yaw} {x}: {n * 100:0.0}; ";
                                worst = Mathf.Max(worst, n);
                            }
            Check(beyond == "", $"{cases} trabalhos: {lack} precisam da extensão, o pior a {worst * 100:0.0} cm. {clock.ElapsedMilliseconds / (float)cases:0.0} ms cada um. {beyond}");

            // Guardar e abrir.
            G.warehouse.Endless = true;
            Clean();
            G.ResizeWarehouse(26, 26);
            var trial = ReachTrial.Build(G);
            G.Save();
            yield return Crash();
            var all = G.grid.entities.OfType<Machine>().ToList();
            Check(all.Count == 3 && all[0].Extended && all[0].Refund == all[0].bp.Cost + Balance.ExtendPrice && all[1].Arm == 1, "a extensão guarda-se com a máquina: " + string.Join(" ", all.Select(m => m.Arm)));
            G.warehouse.Endless = true;
            yield return Run(150, () => all[0].Made > 3 && all[2].Made > 3);
            Check(all[0].Made > 3 && all[1].Made == 0 && all[2].Made > 3, "na fábrica de ensaio trabalham a que tem extensão e a que roda antes: " + string.Join(" ", all.Select(m => m.Made)));
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A extensão nos Detalhes e na Oficina (-parte alcance).</summary>
        IEnumerator ReachClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.warehouse.Endless = true;
            var all = ReachTrial.Build(g);
            g.simSpeed = 0;
            g.OpenWorkshop(all[1].bp, all[1]);
            yield return Wait(0.6f);
            yield return ClickUi("ws-frame-1");
            yield return Wait(0.6f);
            Shot("alcance_oficina");
            Check(Root.Query<Label>().ToList().Any(l => l.text.Contains("O braço não chega") && Seen(l)), "a Oficina avisa quanto falta");
            // O rato não fica parado por cima da barra do jogo.
            yield return MoveTo(new Vector2(Screen.width * 0.5f, Screen.height * 0.6f));
            g.CloseWorkshop(null);
            yield return Wait(0.4f);
            g.simSpeed = 1;
            yield return Until(() => all[1].Refusing != null, 90);
            g.rig.LookAt(new Vector3(6, 0.9f, 11.5f), 7, -30, 28);
            g.hud.ShowCard(all[1]);
            g.hud.Details = true;
            yield return Wait(0.8f);
            Shot("alcance_detalhes");
            yield return Wait(0.2f);
            Check(Seen(Root.Q("about-extend")) && g.hud.WalkState(all[1]) == "O braço não chega", "os Detalhes dizem porque está parada, e vendem a extensão");
            int money = g.Money;
            yield return ClickUi("about-extend");
            yield return Wait(0.5f);
            Check(all[1].Extended && !Seen(Root.Q("about-extend")), "um clique compra-a");
            g.hud.Open(Hud.Window.None);
            yield return Until(() => all[1].Made > 1, 60);
            Check(all[1].Made > 1, "e a máquina arranca");
            g.hud.ShowCard(null);
            g.rig.LookAt(new Vector3(6, 1.1f, 11.5f), 4.2f, 150, 18);
            for (int i = 0; i < 7; i++) { yield return Wait(0.27f); Shot("alcance_perto_" + i); }
            yield return Wait(0.2f);
        }
    }
}
