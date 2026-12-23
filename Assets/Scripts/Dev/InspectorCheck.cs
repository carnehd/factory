using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Factory.Dev
{
    /// <summary>A inspeção (-parte inspecao).</summary>
    public sealed partial class GameCheck
    {
        IEnumerator InspectorRules()
        {
            // As peças de todos os pedidos, em texto e de volta.
            var all = new List<PartShape>();
            foreach (var o in G.orders.Upcoming.Append(G.orders.Current)) { all.Add(o.target); if (o.parts != null) all.AddRange(o.parts); }
            all.Add(slope);
            int same = 0, longest = 0, total = 0, cutSame = 0;
            var blade = new ToolStep { type = ToolType.Lamina, tilt = 90, yaw = 20, pos = new Vector3(0.45f, 0.5f, 0.5f) };
            foreach (var s in all)
            {
                string text = ShapeText.Of(s);
                var back = ShapeText.Read(text);
                (longest, total) = (Mathf.Max(longest, text.Length), total + text.Length);
                if (back.size == s.size && back.volume == s.volume && back.substance == s.substance && back.polys.Count == s.polys.Count && back.Similarity(s) > 0.999f && new PartShape(back.bodies, out _) is var again && ShapeText.Of(again) == text) same++;
                PartShape a = Processor.Apply(s, blade).main, b = Processor.Apply(back, blade).main;
                if (Mathf.Abs(a.volume - b.volume) < 1e-6f && a.polys.Count == b.polys.Count) cutSame++;
            }
            Check(same == all.Count && cutSame == all.Count, $"uma peça gravada volta igual, e corta-se igual ({same} e {cutSame} de {all.Count}); em média {total / all.Count / 1000f:0.0} KB, a maior {longest / 1000f:0.0} KB");
            yield return null;

            // Para os quatro lados, a deixar seguir.
            int fine = 0;
            for (int d = 0; d < 4; d++)
            {
                Clean();
                SetMoney(5000);
                var at = C(10, 6);
                Vector2Int f = Dir.Cell(d);
                G.PlaceBelts(Way(at - f * 3, at - f));
                int money = G.Money;
                var one = G.PlaceInspector(at, d);
                if (one == null || money - G.Money != Balance.InspectorPrice || one.Stopping || !((Belt)G.grid[at - f]).HasOut(d)) break;
                G.PlaceBelts(Way(at + f, at + f * 3));
                var item = Load(slope, at - f * 2, d);
                var lean = Lean(item);
                yield return Run(12, () => one.log.entries.Count == 1 && !one.Busy);
                if (item.t && (Lean(item) - lean).magnitude < 0.004f && G.grid.entities.OfType<Belt>().Any(b => b.inside == item) && !one.log.entries[0].held) fine++;
            }
            Check(fine == 4, $"custa o preço, deixa seguir, regista, e a peça sai para os quatro lados como entrou ({fine} de 4)");

            // A deixar seguir: três peças diferentes, duas vezes cada.
            var half = Processor.Apply(PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Madeira)), new ToolStep { type = ToolType.Lamina, pos = Vector3.one * 0.5f }).main;
            var rod = PartShape.Raw(new RawKind(RawForm.Cilindro, Substance.Ferro));
            var red = Processor.Apply(half, new ToolStep { type = ToolType.Tinta, color = 0 }).main;
            Clean();
            SetMoney(5000);
            G.PlaceBelts(Way(C(4, 6), C(7, 6)));
            var v = G.PlaceInspector(C(8, 6), 1);
            G.PlaceBelts(Way(C(9, 6), C(12, 6)));
            var bin = G.PlaceBin(C(13, 6), 0);
            Check(G.PlaceInspector(C(8, 6), 1) == null && !v.IsInput(C(8, 6), 0) && v.IsInput(C(8, 6), 1), "não fica por cima de outra coisa, e só recebe por trás");
            IEnumerator Send(params PartShape[] list)
            {
                foreach (var s in list)
                {
                    yield return Run(20, () => G.grid[C(4, 6)].CanEnter(C(4, 6), 1));
                    Load(s, C(4, 6), 1);
                }
            }
            yield return Send(half, rod, red, half, rod, red);
            yield return Run(40, () => bin.Gone == 6);
            var log = v.log;
            Check(bin.Gone == 6 && log.entries.Count == 6 && log.kinds.Count == 3 && log.entries.All(e => !e.held) && string.Join("", log.entries.Select(e => e.kind)) == "012012", $"a deixar seguir, passam as seis e ficam as seis no histórico, pela ordem ({log.entries.Count})");
            Check(log.entries.Zip(log.entries.Skip(1), (a, b) => b.at >= a.at).All(x => x) && log.kinds[0].name != null && log.kinds[1].name == null, $"com a hora, e o pedido a que cada uma é igual: {log.kinds[0].name}, {log.kinds[1].name ?? "nenhum"}, {log.kinds[2].name ?? "nenhum"}");

            // A parar: uma de cada vez, e a linha espera.
            v.Set(true);
            yield return Send(half, rod, red);
            yield return Run(20, () => v.Holding);
            yield return Run(20);
            Check(v.Holding && !v.Busy && !v.Blocked && v.Current.shape == half && log.entries.Count == 6 && bin.Gone == 6, "a parar, a peça fica, a linha atrás espera, e nada sai");
            Check(Accounts.Of(v, Accounts.Working(v)).light == Balance.InspectorIdle, "parada, gasta só a luz de estar ligada");
            v.Release();
            yield return Run(20, () => bin.Gone == 7);
            yield return Run(10);
            Check(bin.Gone == 7 && v.Holding && v.Current.shape == rod && log.entries.Count == 7 && log.entries[6].held, "solta, segue; e a seguinte para também");
            v.Set(false);
            yield return Run(20, () => bin.Gone == 9);
            Check(bin.Gone == 9 && log.entries.Count == 9 && log.entries[7].held && !log.entries[8].held, "passar a deixar seguir solta a que lá estava, e a linha retoma");

            // Sem tapete à frente, e desligada.
            G.RemoveEntity(G.grid[C(9, 6)]);
            yield return Send(half);
            yield return Run(20, () => v.Blocked);
            Check(v.Blocked && log.entries.Count == 9, "sem tapete à saída, avisa e não perde a peça");
            G.SwitchThings(new Entity[] { v }, false);
            G.PlaceBelts(Way(C(9, 6), C(9, 6)));
            ((Belt)G.grid[C(9, 6)]).outs = 1 << 1;
            G.RefreshBelts();
            yield return Run(5);
            Check(v.off && log.entries.Count == 9, "desligada, não deixa sair");
            G.SwitchThings(new Entity[] { v }, true);
            yield return Run(20, () => bin.Gone == 10);
            Check(bin.Gone == 10 && log.entries.Count == 10, "ligada outra vez, segue");

            // Mudar de sítio e guardar a linha, com uma peça parada.
            v.Set(true);
            yield return Send(red);
            yield return Run(20, () => v.Holding);
            int cash = G.Money;
            v = G.Move(v, C(8, 9), 0) as Inspector;
            Check(v != null && v.Holding && v.Current.shape.TagShare(FaceTag.FirstPaint) > 0.9f && v.log.entries.Count == 10 && v.rot == 0 && G.Money == cash && Pieces(v) == 1, "mudada de sítio, leva o histórico e a peça parada, de graça");
            v = G.Move(v, C(8, 6), 1) as Inspector;
            var line = G.StoreThings(0, G.grid.entities.Where(e => Lines.Keeps(e) && !(e is Delivery)).ToList(), null);
            var kept = JsonUtility.FromJson<StoredLine>(JsonUtility.ToJson(line));
            Check(kept.Sound && kept.inspectors.Count == 1 && kept.inspectors[0].at == 3 && G.PutLine(line, 0, line.HomeSpot, 0), "guardada com a linha e posta outra vez");
            v = G.grid.entities.OfType<Inspector>().Single();
            bin = G.grid.entities.OfType<Bin>().Single();
            Check(v.Holding && v.log.entries.Count == 10 && v.Stopping && Pieces(v) == 1, "volta com a peça e o histórico");

            // Gravar, fechar e abrir.
            string sheet = JsonUtility.ToJson(FactoryData.From(G).inspectors[0]);
            Vector3 lay = Lean(v.go.transform.parent.GetComponentsInChildren<MeshFilter>().Where(m => m.name == "Peça").Select(m => m.transform).Single(t => Vector3.Distance(t.position, FactoryGrid.World(v.cell)) < 0.9f), v.Current.shape);
            G.Save(true);
            yield return Crash();
            v = G.grid.entities.OfType<Inspector>().Single();
            bin = G.grid.entities.OfType<Bin>().Single();
            Check(JsonUtility.ToJson(FactoryData.From(G).inspectors[0]) == sheet && v.Holding && v.log.entries.Count == 10, "gravar e abrir com uma peça parada dá a mesma máquina, com a mesma peça e o mesmo histórico");
            Vector3 now = Lean(G.world.GetComponentsInChildren<MeshFilter>().Where(m => m.name == "Peça").Select(m => m.transform).Single(t => Vector3.Distance(t.position, FactoryGrid.World(v.cell)) < 0.9f), v.Current.shape);
            Check((lay - now).magnitude < 0.001f, "no mesmo sítio e virada para o mesmo lado");
            yield return Run(5);
            Check(v.Holding, "continua parada até a soltarem");
            int gone = bin.Gone;
            v.Release();
            yield return Run(20, () => bin.Gone == gone + 1);
            Check(bin.Gone == gone + 1 && v.log.entries.Count == 11 && v.log.entries[10].held && v.log.entries[10].kind == 2, "solta depois de abrir, segue e entra no histórico");
            yield return Send(red);
            yield return Run(20, () => v.Holding);
            Check(v.Holding && v.log.kinds.Count == 3, "uma peça igual às de antes de fechar conta como a mesma");

            // Um ficheiro estragado não impede de abrir o resto.
            var broken = JsonUtility.FromJson<FactoryData.InspectorData>(sheet);
            broken.pieces[0].shape = "AQID";
            bool threw = false;
            try { new Inspector(broken, C(20, 6), 0, G.world); } catch (System.Exception) { threw = true; }
            Check(threw, "uma peça estragada no ficheiro dá erro, que quem abre apanha");
            foreach (var t in G.world.GetComponentsInChildren<Transform>().Where(t => t.name == "Inspeção" && t.position == FactoryGrid.World(C(20, 6))).ToList()) Object.Destroy(t.gameObject);

            // Quanto pesa guardar tudo.
            v.Set(false);
            for (int i = 0; i < 20000; i++) v.log.Add(i % 3, i % 7 == 0);
            var clock = Stopwatch.StartNew();
            var big = v.Data(v.cell);
            double pack = clock.Elapsed.TotalMilliseconds;
            string json = JsonUtility.ToJson(big);
            clock.Restart();
            var many = new InspectionLog();
            many.Unpack(big.pieces, big.log);
            Check(many.entries.Count == v.log.entries.Count && many.entries.Zip(v.log.entries, (a, b) => a.kind == b.kind && a.held == b.held && a.at == b.at).All(x => x) && pack < 20,
                $"vinte mil peças: {json.Length / 1000} KB no ficheiro, {pack:0.0} ms a juntar, {clock.Elapsed.TotalMilliseconds:0.0} ms a abrir");
            cash = G.Money;
            G.RemoveEntity(v);
            Check(G.Money == cash + Balance.InspectorPrice, "apagada, devolve o que custou");

            // A linha que vem já montada na versão de experiência.
            Clean();
            SetMoney(50000);
            v = InspectorTrial.Build(G);
            G.warehouse.Endless = true;
            yield return Run(240, () => v.log.entries.Count >= 40);
            string Look(InspectionLog.Kind k) => $"{k.shape.substance} {k.shape.size.y * 100:0} cm";
            var seen = v.log.entries.GroupBy(e => Look(v.log.kinds[e.kind])).ToDictionary(x => x.Key, x => x.Count());
            Check(seen.Count == 3 && seen.Values.All(n => n >= 8), "na linha de experiência passam três peças diferentes, misturadas: " + string.Join(", ", seen.Select(x => $"{x.Key} {x.Value}×")) + "; por ordem " + string.Join("", v.log.entries.Select(e => e.kind)));
            Check(v.log.kinds.All(k => k.shape.volume > 0), $"são: {string.Join("; ", v.log.kinds.Select(k => $"{k.shape.substance} {k.shape.size.y * 100:0} cm, {k.name ?? "sem pedido"}"))}");
        }

        /// <summary>Quantas peças estão em cima desta máquina.</summary>
        static int Pieces(Inspector v) => G.world.GetComponentsInChildren<MeshFilter>().Count(m => m.name == "Peça" && m.transform.parent == G.world && Vector3.Distance(m.transform.position, FactoryGrid.World(v.cell)) < 0.9f);

        static Vector3 Lean(Transform t, PartShape s)
        {
            var sum = Vector3.zero;
            foreach (var p in s.Mesh.vertices) sum += t.TransformPoint(p);
            return sum / s.Mesh.vertexCount;
        }
    }
}
