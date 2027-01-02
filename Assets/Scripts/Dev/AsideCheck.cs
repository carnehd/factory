using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Uma máquina ao lado do tapete, entre dois tapetes paralelos, para os ensaios.</summary>
    static class AsideTrial
    {
        internal static MachineBlueprint Cut(string name = "Corte ao lado", int color = 1) => new MachineBlueprint
        {
            name = name, color = color, steps = { new ToolStep { type = ToolType.Lamina, pos = Vector3.one * 0.5f, offcut = Offcut.Saida1 } }
        };

        internal static void Put(Game g, PartShape s, Vector2Int cell, int dir)
        {
            var item = new PartItem(s, g.world);
            var b = (Belt)g.grid[cell];
            b.Reserve(item, b.cell);
            b.Enter(item, b.cell, dir, 0);
        }

        /// <summary>O tapete de trás e o da frente, a andar para o mesmo lado, com um caixote ao fim de cada um, e a máquina no meio.</summary>
        /// <param name="rot">Para onde a máquina entrega.</param>
        /// <param name="flow">Para onde andam os tapetes.</param>
        internal static Machine Build(Game g, Vector2Int at, int rot, int flow, MachineBlueprint bp, ConveyorKind kind = default, int level = 0)
        {
            foreach (int side in new[] { rot + 2, rot })
            {
                var mid = at + Dir.Cell(side & 3);
                g.build.Kind = kind;
                g.PlaceBelts(Enumerable.Range(-5, 11).Select(i => mid + Dir.Cell(flow) * i).ToList(), true);
                g.PlaceBin(mid + Dir.Cell(flow) * 6, flow);
            }
            g.build.Kind = default;
            foreach (var e in g.grid.entities) if (e is Belt b && b.kind == kind) b.level = level;
            var m = g.PlaceMachine(bp, at, rot, true);
            g.RefreshBelts();
            return m;
        }
    }

    public sealed partial class AutoTest
    {
        IEnumerator AsideLook()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(900000);
            g.ResizeWarehouse(27, 27);
            yield return Wait(0.3f);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.LayFloor(0, new RectInt(0, 0, 20, 20), FloorPlan.Steel);
            var m = AsideTrial.Build(g, C(8, 8), 2, 1, AsideTrial.Cut());
            Check(m != null && m.aside, "a máquina fica entre os dois tapetes");
            yield return MoveTo(new Vector2(4, Screen.height / 2f));
            var (eye, look) = (Vector3.up * 5, Quaternion.identity);
            void Hold(UnityEngine.Rendering.ScriptableRenderContext _, List<Camera> all) => g.rig.cam.transform.SetPositionAndRotation(eye, look);
            void View(float turn, float tilt, float far)
            {
                var q = Quaternion.Euler(tilt, turn, 0);
                (eye, look) = (FactoryGrid.World(C(8, 8)) + new Vector3(0.4f, 0.6f, 0.3f) - q * Vector3.forward * far, q);
                g.rig.LookAt(FactoryGrid.World(C(8, 8)), far);
            }
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += Hold;
            View(25, 38, 4.6f);
            var wood = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira));
            IEnumerator Feed() { for (int i = 0; i < 40; i++) { if (g.grid[C(3, 9)] is Belt b && b.CanEnter(b.cell, 1)) AsideTrial.Put(g, wood, C(3, 9), 1); yield return Wait(0.75f); } }
            var feed = g.StartCoroutine(Feed());
            var pick = m.Core.Picker;
            // Cada momento, com o jogo parado para a fotografia.
            var moments = new (string name, System.Func<bool> when)[]
            {
                ("espera", () => !pick.Busy), ("desce", () => pick.Now.stage == 1 && pick.Now.clock > 0.22f), ("aperta", () => pick.Now.stage == 2), ("levanta", () => pick.Now.stage == 2 && pick.Now.clock > 0.14f),
                ("puxa", () => pick.Now.stage == 2 && pick.Now.clock > 0.27f), ("roda", () => pick.Now.stage == 2 && pick.Now.clock > 0.5f), ("pousa", () => pick.Now.stage == 2 && pick.Now.clock > 0.85f), ("corta", () => !pick.Busy && m.Core.Arm != null && m.Made == 0 && !m.Core.Empty)
            };
            foreach (var (name, when) in moments)
            {
                for (float t = 0; t < 8 && !when(); t += Time.deltaTime) yield return null;
                if (name == "corta") yield return Wait(0.6f);
                g.SetSpeed(0);
                yield return Wait(0.12f);
                Shot(name);
                yield return Wait(0.08f);
                if (name is "aperta" or "roda") { View(115, 25, 3.4f); yield return Wait(0.12f); Shot(name + "_lado"); yield return Wait(0.08f); View(25, 38, 4.6f); }
                g.SetSpeed(1);
            }
            yield return Wait(9);
            View(300, 40, 6f);
            yield return Wait(0.2f);
            Shot("longe");
            yield return Wait(0.1f);
            Check(m.Made >= 3, $"fez {m.Made} peças");
            int back = 0, front = 0;
            foreach (var e in g.grid.entities) if (e is Factory.Bin b) { if (b.cell.y == 9) back = b.Gone; else front = b.Gone; }
            Check(back > 0, $"o tapete de trás continuou: {back} peças seguiram");
            Check(front > 0, $"o da frente levou {front} peças feitas");
            g.StopCoroutine(feed);
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= Hold;

            // ---------- Pôr com o rato, e mudar uma que já lá está ----------
            g.rig.LookAt(FactoryGrid.World(C(8, 8)), 8);
            yield return Wait(1.2f);
            g.hud.ShowCard(m, false);
            yield return Wait(0.6f);
            Shot("losangos");
            Check(Root.Q("card-aside") != null, "a máquina posta tem o botão Na linha");
            yield return ClickUi("card-aside");
            yield return Wait(0.6f);
            var now = g.grid[C(8, 8)] as Machine;
            Check(now != null && now != m && !now.aside, "clicado, volta para a linha");
            yield return ClickUi("card-aside");
            yield return Wait(0.6f);
            now = g.grid[C(8, 8)] as Machine;
            Check(now != null && now.aside, "e outra vez para o lado");
            g.RemoveEntity(now);
            g.build.SetMode(BuildMode.Machine, m.bp);

            for (int i = 0; i < 4 && g.build.Rotation != 2; i++) yield return Tap(UnityEngine.InputSystem.Key.R);
            yield return MoveTo(ScreenOf(C(8, 8)));
            yield return Wait(0.5f);
            Shot("mao_na_linha");
            Check(!g.build.Aside, "na mão começa na linha");
            yield return Tap(UnityEngine.InputSystem.Key.E);
            yield return Wait(0.5f);
            Shot("mao_ao_lado");
            Check(g.build.Aside, "a tecla E passa-a para o lado");
            yield return Click(ScreenOf(C(8, 8)));
            yield return Wait(0.5f);
            Check(g.grid[C(8, 8)] is Machine { aside: true }, "e fica posta ao lado");
            g.build.SetMode(BuildMode.Select);
        }
    }
}

namespace Factory.Dev
{
    /// <summary>
    /// A máquina ao lado do tapete (-parte aolado): nos quatro sentidos e com os tapetes para os dois lados, em tapetes lentos, rápidos e que juntam
    /// peças; o tapete de trás nunca para, a peça na garra não atravessa as outras nem salta, e o braço chega sempre. As peças que não lhe
    /// servem passam, uma saída cheia não prende o tapete, e tudo se guarda e abre.
    /// </summary>
    public sealed partial class GameCheck
    {
        /// <summary>Quanto duas peças se metem uma na outra, vistas de cima e de lado. Zero ou menos é não se tocarem.</summary>
        static float Into(PartItem a, PartItem b)
        {
            Vector3 d = b.t.position - a.t.position, ha = a.Shape.size * (PartItem.Scale / 2), hb = b.Shape.size * (PartItem.Scale / 2);
            float least = ha.y + hb.y - Mathf.Abs(d.y);
            foreach (var axis in new[] { a.t.right, a.t.forward, b.t.right, b.t.forward })
            {
                float R(PartItem p, Vector3 h) => Mathf.Abs(Vector3.Dot(p.t.right, axis)) * h.x + Mathf.Abs(Vector3.Dot(p.t.forward, axis)) * h.z;
                least = Mathf.Min(least, R(a, ha) + R(b, hb) - Mathf.Abs(Vector3.Dot(d, axis)));
            }
            return least;
        }

        System.Collections.IEnumerator AsideRules()
        {
            SetMoney(900000);
            G.ResizeWarehouse(30, 30);
            var cube = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira));
            var was = new Dictionary<PartItem, Vector3>();

            // Um ensaio: enche o tapete de trás o mais que ele leva, e vê tudo a cada passo.
            int fed = 0, stops = 0;
            float into = 0, leap = 0, lack = 0;
            string where = "", first = "";
            Machine m = null;
            void Reset() { was.Clear(); (fed, stops, into, leap, lack, where, first) = (0, 0, 0, 0, 0, "", ""); }
            Belt Back(int i, int rot, int flow) => (Belt)G.grid[C(15, 15) - Dir.Cell(rot) + Dir.Cell(flow) * i];
            Bin End(int side, int flow) => (Bin)G.grid[C(15, 15) + Dir.Cell(side & 3) + Dir.Cell(flow) * 6];
            void Each(int rot, int flow, PartShape[] shapes)
            {
                var b = Back(-5, rot, flow);
                if (b.CanEnter(b.cell, flow)) AsideTrial.Put(G, shapes[fed++ % shapes.Length], b.cell, flow);
                var line = Enumerable.Range(-5, 11).SelectMany(i => Back(i, rot, flow).on).ToList();
                if (!b.Queues) foreach (var r in line) if (r.still && r.belt != b) { if (stops++ == 0) first = $" (a primeira em {r.belt.cell - C(15, 15)}, com {fed} peças)"; }
                var pick = m.Core.Picker;
                // Sem janela o braço não se mexe sozinho.
                if (pick.Busy) pick.Pose();
                if (pick.Now.stage == 2)
                {
                    foreach (var r in line) if (Into(pick.Item, r.item) is float x && x > into) (into, where) = (x, $" aos {pick.Now.clock:0.00} s, {m.Core.root.transform.InverseTransformPoint(pick.Item.t.position)} com {m.Core.root.transform.InverseTransformPoint(r.item.t.position)}");
                    lack = Mathf.Max(lack, m.Core.Arm.Lacked);
                }
                m.Core.Arm.Lacked = 0;
                foreach (var p in line.Select(r => r.item).Concat(pick.Now.stage == 2 ? new[] { pick.Item } : new PartItem[0]))
                {
                    if (was.TryGetValue(p, out var q)) leap = Mathf.Max(leap, (p.t.position - q).magnitude);
                    was[p] = p.t.position;
                }
            }

            // ---------- Os quatro sentidos, com os tapetes para os dois lados ----------
            for (int rot = 0; rot < 4; rot++)
                foreach (int side in new[] { 1, 3 })
                {
                    Clean();
                    Reset();
                    int flow = rot + side & 3;
                    m = AsideTrial.Build(G, C(15, 15), rot, flow, AsideTrial.Cut());
                    yield return Run(14, null, () => Each(rot, flow, new[] { cube }));
                    int passed = End(rot + 2, flow).Gone, done = End(rot, flow).Gone;
                    Check(m.aside && m.Made >= 3 && done > 0 && passed > 3 && stops == 0 && into < 0.012f && leap < 0.09f && lack <= ArmReach.Slack,
                        $"sentido {rot}, tapetes para {flow}: fez {m.Made}, {done} no da frente, {passed} seguiram, {stops} paragens{first}, peças metidas {into * 100:0.0} cm{where}, maior passo {leap * 100:0.0} cm, faltou ao braço {lack * 100:0.0} cm");
                }

            // ---------- Outros tapetes e outras peças ----------
            foreach (var (kind, level) in new[] { (default(ConveyorKind), 2), (ConveyorKind.Rolos, 2), (ConveyorKind.Roldanas, 0), (ConveyorKind.Laminas, 0), (ConveyorKind.Modular, 1) })
                foreach (int flow in new[] { 1, 3 })
                {
                    Clean();
                    Reset();
                    m = AsideTrial.Build(G, C(15, 15), 0, flow, AsideTrial.Cut(), kind, level);
                    var some = kind == ConveyorKind.Rolos ? new[] { cube, PartShape.Raw(new RawKind(RawForm.Barra, Substance.Ferro)) } : new[] { cube, PartShape.Raw(new RawKind(RawForm.Cilindro, Substance.Alumínio)) };
                    var b0 = Back(0, 0, flow);
                    yield return Run(12, null, () => Each(0, flow, some));
                    Check(m.Made >= (level == 0 ? 1 : 2) && stops == 0 && into < (b0.Queues ? 0.07f : 0.02f) && leap < 0.15f && lack <= ArmReach.Slack,
                        $"{kind} a {Back(0, 0, flow).Speed} m/s, para {flow}: fez {m.Made}, {fed} entraram, {stops} paragens{first}, peças metidas {into * 100:0.0} cm{where}, maior passo {leap * 100:0.0} cm, faltou {lack * 100:0.0} cm");
                }
            foreach (RawForm form in System.Enum.GetValues(typeof(RawForm)))
            {
                PartShape s;
                try { s = PartShape.Raw(new RawKind(form, Substance.Ferro)); } catch { continue; }
                Clean();
                Reset();
                var bp = AsideTrial.Cut();
                (bp.rawForm, bp.rawOf, bp.steps[0].made, bp.steps[0].pos.y) = (form, Substance.Ferro, s.size, 0.5f);
                m = AsideTrial.Build(G, C(15, 15), 2, 1, bp);
                yield return Run(9, null, () => Each(2, 1, new[] { s }));
                Check(m.Made >= 1 && lack <= ArmReach.Slack && into < 0.02f, $"{form}, {s.size.x * 100:0} × {s.size.y * 100:0} × {s.size.z * 100:0} cm: fez {m.Made}, pega entre {-m.Core.Picker.Grip.left * 100:0} e {m.Core.Picker.Grip.right * 100:0} cm, metidas {into * 100:0.0} cm{where}, faltou {lack * 100:0.0} cm. Diz: {G.hud.WalkState(m)}");
            }

            // ---------- As outras ferramentas, que têm torno, mesa rotativa e apoios ----------
            foreach (var (name, form, step) in new[]
            {
                ("torno", RawForm.Cilindro, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cone }),
                ("torno, cilindro fino", RawForm.Cilindro, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cilindro, amount = 0.6f }),
                ("broca", RawForm.Cubo, new ToolStep { type = ToolType.Broca }),
                ("fresa", RawForm.Cubo, new ToolStep { type = ToolType.Fresa, mill = MillMode.Caixa, path = MillPath.Retangulo, diameter = 0.1f, depth = 0.2f, size = new Vector3(0.7f, 1, 0.6f) }),
                ("prensa", RawForm.Cubo, new ToolStep { type = ToolType.Prensa, amount = 0.5f }),
                ("rotador", RawForm.Cubo, new ToolStep { type = ToolType.Rotador }),
                ("lixa", RawForm.Cubo, new ToolStep { type = ToolType.Lixa }),
                ("polir", RawForm.Cubo, new ToolStep { type = ToolType.Polir }),
            })
                foreach (int flow in new[] { 1, 3 })
                {
                    Clean();
                    Reset();
                    var of = step.type == ToolType.Lixa ? Substance.Madeira : Substance.Alumínio;
                    var raw = PartShape.Raw(new RawKind(form, of));
                    var bp = new MachineBlueprint { name = name, rawForm = form, rawOf = of, steps = { step } };
                    if (!Machine.CanAside(bp)) { Debug.Log($"[Jogo] certo: {name} não se põe ao lado"); continue; }
                    m = AsideTrial.Build(G, C(15, 15), 0, flow, bp);
                    yield return Run(24, () => m.Made > 0 && End(0, flow).Gone > 0 && !m.Core.Empty, () => Each(0, flow, new[] { raw }));
                    Check(m.Made >= 1 && End(0, flow).Gone > 0 && stops == 0 && into < 0.02f && lack <= ArmReach.Slack,
                        $"{name}, para {flow}: fez {m.Made}, {End(0, flow).Gone} no da frente, {stops} paragens, metidas {into * 100:0.0} cm{where}, faltou {lack * 100:0.0} cm. Diz: {G.hud.WalkState(m)}");
                }

            // ---------- As que não servem passam ----------
            {
                Clean();
                Reset();
                var high = new MachineBlueprint { name = "Só altas", steps = { new ToolStep { type = ToolType.Lamina, made = Vector3.one, pos = new Vector3(0.5f, 0.9f, 0.5f), offcut = Offcut.Lixo } } };
                var low = Processor.Apply(cube, new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.4f, 0.5f) }).main;
                m = AsideTrial.Build(G, C(15, 15), 2, 1, high);
                yield return Run(14, null, () => Each(2, 1, new[] { low }));
                Check(m.Made == 0 && m.Core.Empty && stops == 0 && End(0, 1).Gone > 5, $"as baixas de mais passam todas: {End(0, 1).Gone}, fez {m.Made}. Diz: {G.hud.WalkState(m)}");
                yield return Run(10, null, () => Each(2, 1, new[] { low, low, cube }));
                Check(m.Made > 1 && stops == 0, $"no meio delas, tira só as altas: fez {m.Made}");
            }

            // ---------- Saída cheia, tapete parado, e tapete que acaba na máquina ----------
            {
                Clean();
                Reset();
                m = AsideTrial.Build(G, C(15, 15), 2, 1, AsideTrial.Cut());
                G.RemoveEntity(End(2, 1));
                yield return Run(30, null, () => Each(2, 1, new[] { cube }));
                int made = m.Made, passed = End(0, 1).Gone;
                yield return Run(6, null, () => Each(2, 1, new[] { cube }));
                Check(m.Made == made && m.Core.Blocked && stops == 0 && End(0, 1).Gone > passed + 3, $"com o tapete da frente cheio para nas {made}, e o de trás continua: mais {End(0, 1).Gone - passed}");

                Clean();
                Reset();
                m = AsideTrial.Build(G, C(15, 15), 2, 1, AsideTrial.Cut());
                G.RemoveEntity(End(0, 1));
                yield return Run(25, null, () => Each(2, 1, new[] { cube }));
                Check(m.Made >= 1 && G.hud.WalkState(m).Contains("parado"), $"sem saída ao fim, o tapete de trás para todo e ela avisa: fez {m.Made}. Diz: {G.hud.WalkState(m)}");

                Clean();
                Reset();
                m = AsideTrial.Build(G, C(15, 15), 2, 1, AsideTrial.Cut(), ConveyorKind.Rolos);
                G.RemoveEntity(End(0, 1));
                yield return Run(30, null, () => Each(2, 1, new[] { cube }));
                Check(m.Made >= 6 && into < 0.07f, $"num tapete que junta peças, também sem saída, tira-as uma a uma: fez {m.Made}, metidas {into * 100:0.0} cm{where}. Diz: {G.hud.WalkState(m)}");

                Clean();
                Reset();
                m = G.PlaceMachine(AsideTrial.Cut(), C(15, 15), 0, true);
                G.PlaceBelts(Way(C(15, 9), C(15, 14)).ToList(), true);
                G.PlaceBelts(Way(C(11, 16), C(18, 16)).ToList(), true);
                G.PlaceBin(C(19, 16), 1);
                G.RefreshBelts();
                yield return Run(14, null, () => { if (G.grid[C(15, 9)] is Belt b && b.CanEnter(b.cell, 0)) AsideTrial.Put(G, cube, b.cell, 0); });
                Check(m.Made >= 3, $"também tira da ponta de um tapete que acaba nela: fez {m.Made}");
            }

            // ---------- Guardar e abrir, mudar, copiar ----------
            {
                Clean();
                Reset();
                AsideTrial.Build(G, C(15, 15), 2, 1, AsideTrial.Cut());
                Machine Now() => G.grid.entities.OfType<Machine>().First();
                int Count() => G.grid.entities.Sum(e => e is Belt b ? b.on.Count : e is Machine x ? x.Core.Inside.Count() : 0);
                foreach (int stage in new[] { 1, 2 })
                {
                    m = Now();
                    yield return Run(10, () => m.Core.Picker.Now.stage == stage && m.Core.Picker.Now.clock > 0.1f, () => Each(2, 1, new[] { cube }));
                    int before = Count(), had = m.Made;
                    G.Save();
                    yield return Crash();
                    m = Now();
                    was.Clear();
                    Check(m.aside && Count() == before && (stage == 1) == m.Core.Empty, $"guardada com a garra {(stage == 1 ? "a descer" : "a levar a peça")}, abre igual: {before} peças e {Count()}, na máquina {m.Core.Inside.Count()}");
                    yield return Run(6, null, () => Each(2, 1, new[] { cube }));
                    Check(m.Made > had && stops == 0, $"e continua: de {had} para {m.Made}");
                }
                var line = G.lines.Store(0, new RectInt(8, 13, 16, 5));
                Check(line != null && line.machines.Count == 1 && line.machines[0].aside, "numa linha guardada continua ao lado");
                var flat = (Machine)G.Move(m, m.center, m.rot, false);
                Check(flat != null && !flat.aside && flat.IsInput(flat.center, flat.rot) && flat.Core.Picker == null, "volta a ficar na linha, no mesmo sítio");
                var back = (Machine)G.Move(flat, flat.center, flat.rot, true);
                Check(back.aside && !back.IsInput(back.center, back.rot), "e outra vez ao lado");
                Check(G.Move(back, C(15, 20), 1) is Machine far && far.aside, "mudada de sítio, continua ao lado");
                var glue = G.library.items.Find(x => !Machine.CanAside(x)) ?? new MachineBlueprint { steps = { new ToolStep { type = ToolType.Molde } } };
                Check(!Machine.CanAside(glue) && Machine.CanAside(AsideTrial.Cut()), "só as de um braço com ferramentas");
            }
            Clean();
        }
    }
}
