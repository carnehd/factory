using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Uma fábrica com um tapete oval, áreas de carga e saídas, para os ensaios.</summary>
    static class OvalTrial
    {
        internal static readonly RawKind Wood = new RawKind(RawForm.Cubo, Substance.Madeira), Iron = new RawKind(RawForm.Cubo, Substance.Ferro), Alu = new RawKind(RawForm.Barra, Substance.Alumínio), Glass = new RawKind(RawForm.Chapa, Substance.Vidro);

        internal static void Shelves(Game g, params RawKind[] kinds)
        {
            g.warehouse.Endless = true;
            foreach (var k in kinds) if (g.warehouse.FindSpot(out var at, out int rot)) { g.warehouse.Add(k, at, rot, g.world); g.warehouse.Store(k, Warehouse.LoadSize * 2); }
        }

        /// <summary>A célula a i colunas do meio e j filas para o fundo.</summary>
        internal static Vector2Int At(Oval o, int i, int j) => o.cell + Dir.Cell(o.rot + 1) * i + Dir.Cell(o.rot) * j;

        /// <summary>Uma saída ao fundo (side 0), na ponta da direita (1), à frente (2) ou na outra ponta (3), com um caixote ao fim.</summary>
        internal static Oval.Exit Way(Game g, Oval o, int side, int i, bool bin = true, int cells = 3)
        {
            int dir = o.rot + side & 3, mid = (o.length - 1) / 2;
            var from = side == 0 ? At(o, i, 2) : side == 2 ? At(o, i, -2) : side == 1 ? At(o, o.length - mid, 0) : At(o, -mid - 1, 0);
            g.PlaceBelts(Enumerable.Range(0, cells).Select(n => from + Dir.Cell(dir) * n).ToList(), true);
            if (bin) g.PlaceBin(from + Dir.Cell(dir) * cells, 0);
            g.RefreshBelts();
            o.Sync(true);
            return o.Exits.Find(e => e.at == from);
        }

        internal static Oval Build(Game g)
        {
            g.ResizeWarehouse(30, 24);
            Shelves(g, Wood, Iron, Alu, Glass);
            var o = g.PlaceOval(16, new Vector2Int(14, 12), 0);
            foreach (int i in new[] { -4, -1, 2, 5 }) g.PlaceLoad(At(o, i, -2), 0);
            var kinds = new[] { Wood, Iron, Alu, Glass };
            for (int n = 0; n < 4; n++) if (Way(g, o, 0, -4 + n * 3, true, 4) is Oval.Exit e) o.Choose(e, kinds[n], true);
            return o;
        }
    }
}

namespace Factory.Dev
{
    /// <summary>O tapete oval (-parte oval): cargas, voltas, saídas nos quatro sentidos, o que não tem saída, uma saída cheia, mudar, apagar, guardar e abrir.</summary>
    public sealed partial class GameCheck
    {
        System.Collections.IEnumerator OvalRules()
        {
            var (wood, iron, alu, glass) = (OvalTrial.Wood, OvalTrial.Iron, OvalTrial.Alu, OvalTrial.Glass);
            Clean();
            SetMoney(500000);
            G.ResizeWarehouse(30, 30);
            var w = G.warehouse;

            // ---------- Onde pode ficar, e quanto custa ----------
            {
                int before = G.Money;
                var o = G.PlaceOval(12, C(14, 14), 0);
                Check(o != null && before - G.Money == Oval.Price(12) && o.cells.Count == 36, $"o oval de 12 células ocupa {o?.cells.Count} e custa {before - G.Money} €");
                Check(G.RefuseOval(12, C(14, 15), 0) != null && G.RefuseOval(12, C(2, 20), 0) != null, "não fica por cima de outro nem fora do chão");
                Check(w.RefuseDock(C(14, 20), 0, null, true) != null && w.RefuseDock(C(9, 12), 0, null, true) != null, "a área de carga só encosta a um lado direito do oval");
                Check(w.RefuseDock(C(14, 12), 0, null, true) == null && w.RefuseDock(C(14, 16), 2, null, true) == null, "e encosta dos dois lados: " + w.RefuseDock(C(14, 12), 0, null, true));
                Check(G.hud.WalkState(o).Contains("saída"), "sem saídas avisa: " + G.hud.WalkState(o));
                // Um tapete que passa ao lado não é uma saída; um que anda para fora é.
                G.PlaceBelts(Way(C(10, 16), C(18, 16)).ToList(), true);
                G.RefreshBelts();
                o.Sync(true);
                Check(o.Exits.Count == 0, "um tapete que passa ao lado não é uma saída");
                G.PlaceBelts(Way(C(20, 14), C(23, 14)).ToList(), true);
                G.RefreshBelts();
                o.Sync(true);
                Check(o.Exits.Count == 1 && o.Unchosen != null, "um tapete na ponta, para fora, é uma saída: " + G.hud.WalkState(o));
            }

            // ---------- A trabalhar, nos quatro sentidos ----------
            string bad = "";
            float pace = 0;
            for (int rot = 0; rot < 4; rot++)
            {
                Clean();
                SetMoney(500000);
                foreach (var s in w.shelves.ToArray()) G.RemoveEntity(s);
                OvalTrial.Shelves(G, wood, iron, alu, glass);
                int length = rot % 2 == 0 ? 14 : 13;
                yield return Run(30, () => G.RefuseOval(length, C(15, 15), rot) == null);
                var o = G.PlaceOval(length, C(15, 15), rot);
                if (o == null) { bad += $"{rot}: não coube, {G.RefuseOval(length, C(15, 15), rot)}; "; continue; }
                for (int n = 0; n < 2; n++) if (G.PlaceLoad(OvalTrial.At(o, -3 + n * 3, -2), rot) == null) bad += $"{rot}: a área {n} não coube; ";
                if (G.PlaceLoad(OvalTrial.At(o, 0, 2), rot + 2 & 3) == null) bad += rot + ": a área do fundo não coube; ";
                var exits = new[] { OvalTrial.Way(G, o, 1, 0), OvalTrial.Way(G, o, 0, 3), OvalTrial.Way(G, o, 3, 0), OvalTrial.Way(G, o, 2, 4) };
                if (exits.Contains(null)) { bad += rot + ": falta uma saída; "; continue; }
                var due = new[] { wood, iron, alu, glass };
                for (int n = 0; n < 4; n++) o.Choose(exits[n], due[n], true);
                var got = new[] { new List<PartItem>(), new List<PartItem>(), new List<PartItem>(), new List<PartItem>() };
                var was = new Dictionary<Transform, Vector3>();
                float leap = 0, near = 9;
                int most = 0;
                string mixed = "";
                void Look()
                {
                    for (int n = 0; n < 4; n++) foreach (var r in ((Belt)G.grid[exits[n].at]).on) if (!got[n].Contains(r.item)) { got[n].Add(r.item); if (r.item.Shape != PartShape.Raw(due[n])) mixed = $"{rot}: na saída {n + 1} saiu {r.item.Shape.size}; "; }
                    var on = o.Riding.ToList();
                    most = Mathf.Max(most, on.Count);
                    var now = on.Select(r => r.t).Concat(exits.SelectMany(e => ((Belt)G.grid[e.at]).on.Select(r => r.item.t))).Distinct().ToDictionary(t => t, t => t.position);
                    foreach (var kv in now) if (was.TryGetValue(kv.Key, out var p)) leap = Mathf.Max(leap, (kv.Value - p).magnitude);
                    was = now;
                    for (int i = 0; i < on.Count; i++) for (int j = i + 1; j < on.Count; j++)
                    {
                        if (on[i].phase == 2 || on[j].phase == 2) continue;
                        float far = Mathf.Abs(on[i].s - on[j].s);
                        far = Mathf.Min(far, o.Track - far) - on[i].half - on[j].half;
                        if (on[i].phase == 1 && on[j].phase == 1) near = Mathf.Min(near, far);
                    }
                    foreach (var d in o.Tables) if (d.Stock().Count > 1) mixed = $"{rot}: uma área com dois materiais; ";
                }
                yield return Run(240, null, Look);
                if (mixed != "") bad += mixed;
                if (got.Any(g => g.Count < 12)) bad += $"{rot}: saíram {string.Join(" ", got.Select(g => g.Count))}; ";
                if (leap > 0.08f) bad += $"{rot}: uma peça saltou {leap * 100:0} cm; ";
                if (near < 0.3f) bad += $"{rot}: duas peças a {near * 100:0} cm; ";
                if (o.Lost != null || o.Unchosen != null || o.Lamp == 2) bad += $"{rot}: queixa-se: {G.hud.WalkState(o)}; ";
                pace = got.Sum(g => g.Count) / 4f;
                Debug.Log($"[Jogo] certo: sentido {rot}: saíram {string.Join(" ", got.Select(g => g.Count))} em 4 minutos, no máximo {most} de {o.Capacity} às voltas");
            }
            Check(bad == "", $"nos quatro sentidos, cada material sai só pela saída dele, sem saltos nem toques. {pace:0} por minuto com três áreas. " + bad);

            // ---------- Sem saída, resto, saída cheia ----------
            {
                Clean();
                SetMoney(500000);
                foreach (var s in w.shelves.ToArray()) G.RemoveEntity(s);
                OvalTrial.Shelves(G, wood, iron);
                yield return Run(30, () => G.RefuseOval(14, C(15, 15), 0) == null);
                var o = G.PlaceOval(14, C(15, 15), 0);
                G.PlaceLoad(OvalTrial.At(o, -2, -2), 0);
                G.PlaceLoad(OvalTrial.At(o, 1, -2), 0);
                var a = OvalTrial.Way(G, o, 0, -3);
                var b = OvalTrial.Way(G, o, 0, 3);
                o.Choose(a, wood, true);
                yield return Run(90);
                Check(a.Sent > 10 && b.Sent == 0 && o.CountOf(iron) == 0, $"a empilhadora só traz material com saída escolhida ({a.Sent}, {b.Sent}, ferro {o.CountOf(iron)})");
                Check(o.NameOf(b) == "Saída 2" && G.hud.WalkState(o).Contains("Saída 2"), "a saída por escolher é avisada: " + G.hud.WalkState(o));
                o.ChooseRest(b, true);
                yield return Run(150, () => b.Sent > 10);
                Check(b.Sent > 10, $"«Tudo o resto» leva o que nenhuma outra leva: {b.Sent} de ferro");
                // O material fica sem saída com peças às voltas.
                yield return Run(40, () => o.CountOf(iron) > 2);
                o.ChooseRest(b, false);
                o.Choose(b, wood, true);
                int irons = o.CountOf(iron);
                yield return Run(20);
                Check(o.Lost is RawKind lost && lost == iron && G.hud.WalkState(o).Contains("Ferro") && o.CountOf(iron) >= irons && o.Lamp == 2, $"sem saída, {o.CountOf(iron)} peças andam à volta e avisa: {G.hud.WalkState(o)}");
                o.Choose(b, wood, false);
                o.Choose(b, iron, true);
                yield return Run(25);
                Check(o.Lost == null, "dada a saída, saem");
                // Uma saída tapada: o oval continua e a outra também.
                G.RemoveEntity(G.grid[b.at + Dir.Cell(0) * 3]);
                G.RefreshBelts();
                yield return Run(60);
                int sent = a.Sent;
                yield return Run(60);
                Check(a.Sent > sent + 8 && o.Full == b && G.hud.WalkState(o).Contains("cheia") && o.Count < o.Capacity, $"com a saída 2 cheia, a 1 continua ({a.Sent - sent} num minuto) e o ferro dá voltas ({o.CountOf(iron)}): {G.hud.WalkState(o)}");

                // Apagar e refazer o tapete: a saída lembra-se do que levava. E as peças apanhadas a meio não se perdem.
                var cell = b.at;
                foreach (var e in Enumerable.Range(0, 3).Select(n => G.grid[cell + Dir.Cell(0) * n]).Distinct().ToArray()) G.RemoveEntity(e);
                G.RefreshBelts();
                yield return Run(3);
                Check(o.Exits.Count == 1 && o.Lost != null, "apagado o tapete, a saída desaparece");
                G.PlaceBelts(Way(cell, cell + Dir.Cell(0) * 2).ToList(), true);
                G.PlaceBin(cell + Dir.Cell(0) * 3, 0);
                G.RefreshBelts();
                yield return Run(20);
                Check(o.Exits.Count == 2 && o.HasExit(iron) && o.Lost == null, "feito outra vez, lembra-se do material");

                // ---------- Guardar e abrir ----------
                yield return Run(60, () => o.Riding.Any(r => r.phase == 2) && o.Riding.Any(r => r.phase == 0) && o.Riding.Count(r => r.phase == 1) > 2);
                G.Save();
                string old = JsonUtility.ToJson(o.Data());
                var pieces = o.Riding.Select(r => (r.s, r.d, r.phase, r.kind)).ToList();
                string phases = string.Join(" ", pieces.Select(p => p.phase));
                yield return Crash();
                w = G.warehouse;
                o = G.grid.entities.OfType<Oval>().Single();
                Check(JsonUtility.ToJson(o.Data()) == old, "guarda-se com as saídas, os materiais e as contas");
                var again = o.Riding.Select(r => (r.s, r.d, r.phase, r.kind)).ToList();
                Check(again.Count == pieces.Count && again.Zip(pieces, (x, y) => Mathf.Abs(x.s - y.s) + Mathf.Abs(x.d - y.d) < 0.1f && x.phase == y.phase && x.kind == y.kind).All(x => x), $"e com as {pieces.Count} peças onde estavam ({phases})");
                Check(o.Tables.Count() == 2 && o.Tables.All(d => d.open) && w.NameOf(o.Tables.First()) == "Área de carga 1", "as áreas de carga voltam: " + string.Join(", ", o.Tables.Select(w.NameOf)));
                w.Endless = true;
                int sum = o.Exits.Sum(e => e.Sent);
                yield return Run(90);
                Check(o.Exits.Sum(e => e.Sent) > sum + 15 && o.Lost == null, $"depois de abrir continua: mais {o.Exits.Sum(e => e.Sent) - sum}");

                // ---------- Mudar de sítio e apagar ----------
                yield return Run(60, () => o.Count > 4);
                w.Endless = false;
                int riding = o.Count, shelved = w.shelves.Sum(s => s.Count);
                var moved = G.Move(o, C(15, 22), 0) as Oval;
                Check(moved != null && moved.length == 14 && moved.Count == 0 && G.grid.entities.OfType<Oval>().Count() == 1, "muda-se de sítio inteiro");
                Check(w.shelves.Sum(s => s.Count) >= shelved + riding - 1, $"e as {riding} peças voltam às estantes ({shelved} para {w.shelves.Sum(s => s.Count)})");
                Check(w.docks.Where(d => d.open).All(d => d.Around == null) && G.hud.WalkState(w.docks.Find(d => d.open)).Contains("oval"), "a área de carga que ficou sozinha avisa: " + G.hud.WalkState(w.docks.Find(d => d.open)));
                int money = G.Money;
                G.RemoveEntity(moved);
                yield return Run(2);
                Check(!G.grid.entities.OfType<Oval>().Any() && G.Money >= money, "e apaga-se");
            }
            foreach (var (name, near, far) in Part.Made()) if (name.Contains("val")) Debug.Log($"[Jogo] certo: {name}: {near} triângulos ao perto e {far} ao longe");
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>O tapete oval com o rato (-parte oval): pôr, encostar as áreas de carga, fazer uma saída com um tapete e escolher-lhe o material.</summary>
        System.Collections.IEnumerator OvalClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 200000);
            g.ResizeWarehouse(30, 24);
            OvalTrial.Shelves(g, OvalTrial.Wood, OvalTrial.Iron, new RawKind(RawForm.Barra, Substance.Ferro), OvalTrial.Alu, OvalTrial.Glass);
            Vector2Int C(int x, int z) => new Vector2Int(x, z);
            g.simSpeed = 1;
            string Says(string id) => string.Join(" ", Root.Q(id)?.Query<Label>().ToList().Select(l => l.text) ?? new string[0]);
            bool On(string id) => Root.Q(id)?.ClassListContains("on") == true;

            // Pôr no chão, a partir do menu dos tapetes.
            g.rig.LookAt(FactoryGrid.World(C(14, 12)), 20);
            yield return Wait(0.6f);
            yield return ClickUi("bar-belts");
            yield return Wait(0.3f);
            yield return ClickUi("belt-tab-4");
            yield return Wait(0.8f);
            Check(Seen(Root.Q("oval-belt")) && Seen(Root.Q("oval-load")), "o oval e a área de carga estão no menu dos tapetes");
            Shot("menu");
            yield return ClickUi("oval-long-16");
            yield return Wait(0.3f);
            if (g.build.Mode != BuildMode.Oval) yield return ClickUi("oval-belt");
            Check(g.build.OvalLong == 16 && g.build.Mode == BuildMode.Oval, "o comprimento escolhe-se");
            yield return MoveTo(ScreenOf(C(14, 13)));
            yield return Wait(0.4f);
            Shot("na_mao");
            yield return Click(ScreenOf(C(14, 13)));
            yield return Wait(0.4f);
            var o = g.grid.entities.OfType<Oval>().FirstOrDefault();
            Check(o != null && o.length == 16, "um clique põe-no no chão");
            if (o == null) yield break;
            Check(g.build.Mode == BuildMode.Load, "a seguir fica na mão a área de carga");
            foreach (int i in new[] { -4, -1, 2 })
            {
                yield return MoveTo(ScreenOf(OvalTrial.At(o, i, -2)));
                yield return Wait(0.25f);
                if (i == -1) Shot("area_na_mao");
                yield return Click(ScreenOf(OvalTrial.At(o, i, -2)));
                yield return Wait(0.25f);
            }
            Check(o.Tables.Count() == 3, $"três cliques, três áreas de carga ({o.Tables.Count()})");

            // Uma saída faz-se com um tapete a começar no oval.
            g.build.SetMode(BuildMode.Belt);
            yield return Wait(0.3f);
            var at = OvalTrial.At(o, -3, 2);
            g.rig.LookAt(FactoryGrid.World(at + Dir.Cell(o.rot) * 2), 16);
            yield return Wait(0.6f);
            yield return DragCells(at, at + Dir.Cell(o.rot) * 5);
            yield return Wait(0.5f);
            g.build.SetMode(BuildMode.Select);
            foreach (int i in new[] { 0, 3, 6 }) OvalTrial.Way(g, o, 0, i, true, 5);
            g.PlaceBin(at + Dir.Cell(o.rot) * 6, 0);
            yield return Wait(0.5f);
            Check(o.Exits.Count == 4, $"os tapetes encostados fazem {o.Exits.Count} saídas");
            var kinds = new[] { OvalTrial.Wood, OvalTrial.Iron, OvalTrial.Alu, OvalTrial.Glass };
            for (int n = 1; n < 4; n++) if (n < o.Exits.Count) o.Choose(o.Exits[n], kinds[n], true);
            g.rig.LookAt(FactoryGrid.World(C(14, 13)), 13, 0, 45);
            yield return Wait(0.6f);
            Shot("saidas");

            // Clicar na placa abre o menu dela.
            var first = o.Exits[0];
            Vector2 sign = g.rig.cam.WorldToScreenPoint(o.SignWorld(first));
            yield return MoveTo(sign);
            yield return Wait(0.3f);
            Shot("placa");
            yield return Click(sign);
            yield return Wait(0.5f);
            Check(Seen(Root.Q("oval-exit")) && Says("oval-title") == "" || Root.Q<Label>("oval-title")?.text == "Saída 1", "um clique na placa abre o menu da saída: " + Root.Q<Label>("oval-title")?.text);
            Check(!first.Chosen && !On("oval-Madeira"), "começa sem nada escolhido");
            yield return ClickUi("oval-Madeira");
            yield return Wait(0.3f);
            Check(first.kinds.Contains(OvalTrial.Wood) && On("oval-Madeira"), "um clique no cartão escolhe o material");
            Shot("menu_saida");
            yield return ClickUi("oval-tab-2");
            yield return Wait(0.3f);
            Check(Root.Q<Label>("oval-title")?.text == "Saída 2" && On("oval-Ferro") && Seen(Root.Q("oval-Ferro-Barra")), "o número muda de saída, e o ferro mostra as formas que há");
            yield return ClickUi("oval-Ferro-Barra");
            yield return Wait(0.3f);
            Check(o.Exits[1].kinds.Count == 2, "e pode sair mais de uma forma");
            Shot("menu_formas");
            yield return ClickUi("oval-Ferro-Barra");
            yield return ClickUi("oval-rest");
            yield return Wait(0.3f);
            Check(o.Exits[1].rest && On("oval-rest"), "«Tudo o resto» liga");
            yield return ClickUi("oval-rest");
            yield return Wait(0.2f);
            yield return ClickUi("oval-close");
            yield return Wait(0.4f);
            Check(Root.Q("oval-exit") == null && Seen(Root.Q("card-exits")), "fechado, ficam os losangos do oval");
            Shot("losangos");

            // A trabalhar.
            g.hud.ShowCard(null);
            g.simSpeed = 3;
            yield return Until(() => o.Exits.All(e => e.Sent > 2), 35);
            Check(o.Exits.All(e => e.Sent > 0), $"sai material pelas quatro: {string.Join(" ", o.Exits.Select(e => e.Sent))}");
            g.simSpeed = 1;
            g.rig.LookAt(FactoryGrid.World(C(14, 13)), 13, 0, 45);
            yield return Wait(0.6f);
            Shot("a_trabalhar");
            yield return Wait(0.2f);
            g.rig.LookAt(FactoryGrid.World(C(12, 13)), 6, 20, 35);
            yield return Wait(0.6f);
            Shot("de_perto");
            yield return Wait(0.3f);
            foreach (int yaw in new[] { 180, 90, -25 })
            {
                g.rig.LookAt(FactoryGrid.World(C(12, 14)), 9, yaw, 32);
                yield return Wait(0.6f);
                Shot("volta_" + (yaw + 360) % 360);
                yield return Wait(0.2f);
            }
        }
    }
}
