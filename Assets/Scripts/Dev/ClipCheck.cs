using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    public sealed partial class GameCheck
    {
        /// <summary>
        /// Copiar e colar (-parte colar): cada tipo de coisa sai igual nos quatro sentidos, com as definições e sem o que tinha dentro, paga-se
        /// ao pousar, o original não muda, e cada cópia é independente das outras.
        /// </summary>
        IEnumerator ClipRules()
        {
            Clean();
            SetMoney(900000);
            var wood = OvalTrial.Wood;
            Vector2Int Flat(Vector2Int c) => new Vector2Int(FactoryGrid.Ground(c).x, FactoryGrid.Z(c));

            // Uma coisa de cada, com definições que não são as de fábrica.
            var oval = OvalTrial.Build(G);
            G.ResizeWarehouse(40, 40);
            var first = oval.Exits.First(e => e.live);
            var load = G.grid.entities.OfType<Dock>().First(d => d.open);
            var shelf = G.warehouse.shelves.First(s => !s.endless && s.Count > 0);
            shelf.least = Warehouse.LoadSize;
            var entry = G.warehouse.docks[0];
            var pump = G.PlacePump(2, C(28, 4), 1);
            var tank = G.PlaceVat(VatKind.Depósito, C(30, 4), 0);
            G.InkTank(tank, 3);
            var mixer = G.PlaceVat(VatKind.Misturadora, C(28, 7), 0);
            var feeder = G.PlaceFeeder(wood, 30, C(31, 7), 0);
            var sorter = G.PlaceSorter(C(29, 12), 0);
            yield return Run(1);
            Check(pump != null && tank != null && mixer != null && feeder != null && sorter != null && tank.Litres > 0, "está tudo montado");

            string Same(Entity a, Entity b) => (a, b) switch
            {
                (Pump p, Pump q) => p.Ink == q.Ink ? null : "outra cor",
                (Vat p, Vat q) => p.kind == q.kind && p.Ink == q.Ink && p.Recipe == q.Recipe && p.Closed == q.Closed && q.Litres == 0 ? null : $"tinta {p.Ink}/{q.Ink}, {q.Litres} litros",
                (Shelf p, Shelf q) => p.kind == q.kind && p.least == q.least && p.endless == q.endless && (q.Count == 0 || q.endless) ? null : "estante diferente",
                (Dock p, Dock q) => p.open == q.open && p.Wanted == q.Wanted && q.Count == 0 && q.Removable ? null : "entrada diferente",
                (Oval p, Oval q) => p.length == q.length ? null : "outro tamanho",
                (Feeder p, Feeder q) => p.Kind == q.Kind ? null : "outro material",
                _ => a.GetType() == b.GetType() ? null : "outro tipo"
            };

            // Procura um sítio onde caiba, põe, compara célula a célula e volta a apagar.
            var bad = new List<string>();
            int done = 0;
            List<Entity> Paste(StoredLine line, int turn, out Vector2Int spot)
            {
                spot = default;
                bool shed = line.shelves.Count > 0;
                var area = shed ? FactoryGrid.StoreBounds : FactoryGrid.Bounds(0);
                foreach (var c in area.allPositionsWithin)
                {
                    if (!G.lines.Fits(line, 0, c, turn)) continue;
                    var old = new HashSet<Entity>(G.grid.entities);
                    spot = c;
                    return G.PutLine(line, 0, c, turn) ? G.grid.entities.Where(e => !old.Contains(e)).ToList() : null;
                }
                return null;
            }
            foreach (var thing in new Entity[] { pump, tank, mixer, shelf, entry, oval, feeder, sorter })
                for (int turn = 0; turn < 4; turn++)
                {
                    string name = $"{thing.GetType().Name} {turn}";
                    var line = G.lines.Copy(0, new[] { thing });
                    int had = G.Money, count = G.grid.entities.Count, cost = line.Value;
                    var made = Paste(line, turn, out var spot);
                    if (made == null || made.Count != 1) { bad.Add($"{name}: não se pôs"); continue; }
                    var want = new HashSet<Vector2Int>(thing.cells.Select(c => line.At(Flat(c) - line.home, spot, turn)));
                    if (!want.SetEquals(made[0].cells.Select(Flat))) bad.Add(name + ": noutras células");
                    if (Same(thing, made[0]) is string no) bad.Add($"{name}: {no}");
                    if (G.Money != had - cost || cost <= 0 && thing is not (Shelf or Feeder)) bad.Add($"{name}: custou {had - G.Money}, e não {cost}");
                    if (made[0].id == thing.id || thing.removed) bad.Add(name + ": o mesmo número");
                    G.RemoveThings(made);
                    if (G.Money != had || G.grid.entities.Count != count) bad.Add($"{name}: apagar não devolve tudo ({had - G.Money} €)");
                    done++;
                }
            Check(bad.Count == 0 && done == 32, $"8 coisas coladas nos 4 sentidos ficam iguais e custam o preço de compra ({done}) {string.Join("; ", bad)}");
            yield return Run(0.5f);

            // Um oval com as cargas, as saídas e os caixotes: a cópia trabalha sozinha.
            var set = G.grid.entities.Where(e => e == oval || e is Dock { open: true } || e is Belt || e is Bin).ToList();
            var all = G.lines.Copy(0, set);
            Check(all.entries.Count == 4 && all.ovals.Count == 1 && all.belts.Count == set.Count(e => e is Belt), $"o oval copia-se com as cargas e as saídas: {all.Contents}");
            var twin = Paste(all, 2, out _);
            var ring = twin?.OfType<Oval>().Single();
            var ways = ring?.Exits.Where(e => e.live).ToList();
            Check(ring != null && twin.Count == set.Count && ways.Count == 4 && ways.All(e => e.Chosen) && twin.OfType<Dock>().All(d => ring.Tables.Contains(d)), $"virado ao contrário, fica com {ways?.Count} saídas escolhidas e as cargas encostadas");
            if (ring != null)
            {
                Check(ways.Select(e => string.Join(",", e.kinds.Select(k => k.ToString()))).OrderBy(s => s).SequenceEqual(oval.Exits.Where(e => e.live).Select(e => string.Join(",", e.kinds.Select(k => k.ToString()))).OrderBy(s => s)), "cada saída com o material que tinha");
                // As empilhadoras servem primeiro a carga vazia mais perto: param-se as antigas, para irem às novas.
                foreach (var d in G.warehouse.docks) if (!twin.Contains(d)) d.Halt(true);
                yield return Run(150, () => ways.Any(e => e.Sent > 3));
                foreach (var d in G.warehouse.docks) d.Halt(false);
                Check(ways.Any(e => e.Sent > 3), $"e as peças saem ({string.Join(", ", ways.Select(e => e.Sent))})");
            }

            // Duas cópias do mesmo: o que se muda numa não muda na outra nem no que está copiado.
            G.build.SetMode(BuildMode.Select);
            G.build.Select(new Entity[] { sorter, feeder }, true);
            G.build.CopyToClip();
            Check(G.build.Clip != null && G.build.Selected.Count == 2 && G.build.Mode == BuildMode.Select, "copiar deixa tudo como estava");
            G.build.Paste();
            var one = Paste(G.build.Line, 0, out _);
            G.build.SetMode(BuildMode.Select);
            G.build.Paste();
            var two = Paste(G.build.Line, 1, out _);
            G.build.SetMode(BuildMode.Select);
            Sorter s1 = one?.OfType<Sorter>().Single(), s2 = two?.OfType<Sorter>().Single();
            Check(s1 != null && s2 != null && s1.rules != s2.rules && s1.rules != sorter.rules && s1.id != s2.id, "duas cópias do mesmo separador têm regras à parte");

            // Guardar e abrir.
            int things = G.grid.entities.Count;
            G.Save(true);
            yield return Crash();
            Check(G.grid.entities.Count == things, $"com o jogo fechado pelo meio, está lá tudo ({G.grid.entities.Count} de {things})");

            // As que não cabem.
            var racks = G.lines.Copy(0, G.warehouse.shelves.Cast<Entity>());
            Check(racks.shelves.Count == G.warehouse.shelves.Count && !G.lines.Fits(racks, 0, racks.HomeSpot, 0) && G.lines.Refusal(racks, 0, racks.HomeSpot, 0).Contains("estante"), "por cima das que lá estão não cabe, e diz porquê");
            G.SetLevels(2);
            Check(!G.lines.Fits(racks, 1, racks.HomeSpot, 0) && G.lines.Refusal(racks, 1, racks.HomeSpot, 0).Contains("rés do chão"), "nem num andar de cima");

            // Noutro andar, e um elevador.
            G.build.SetMode(BuildMode.Select);
            Vector2Int Free(StoredLine line, int level, int turn)
            {
                foreach (var c in FactoryGrid.Bounds(0).allPositionsWithin) if (G.lines.Fits(line, level, c, turn)) return c;
                return Vector2Int.one * -999;
            }
            var below = new Entity[] { G.grid.entities.OfType<Sorter>().First(), G.grid.entities.OfType<Feeder>().First(), G.grid.entities.OfType<Vat>().First() };
            var up = G.lines.Copy(0, below);
            int had2 = G.grid.entities.Count;
            bool put = G.PutLine(up, 1, Free(up, 1, 1), 1);
            Check(put && G.grid.entities.Count == had2 + 3 && G.grid.entities.Skip(had2).All(e => e.cells.All(c => FactoryGrid.Level(c) == 1)), "o que se copia no rés do chão cola-se no andar de cima");
            LiftStation lift = null;
            foreach (var c in FactoryGrid.Bounds(0).allPositionsWithin) if (lift == null && G.CanPlaceLift(LiftKind.Espiral, c, 1)) lift = G.PlaceLift(LiftKind.Espiral, false, c, 1);
            Check(lift != null, "há um elevador");
            string off = "";
            for (int turn = 0; turn < 4 && lift != null; turn++)
            {
                var line = G.lines.Copy(0, new Entity[] { lift });
                int money = G.Money, count = G.grid.entities.Count;
                if (!G.PutLine(line, 0, Free(line, 0, turn), turn)) { off += $" {turn}: não se pôs"; continue; }
                var made = G.grid.entities.OfType<LiftStation>().Last();
                if (made == lift || made.kind != lift.kind || made.Levels != lift.Levels || made.rot != (lift.rot + turn & 3) || made.cells.Count != lift.cells.Count) off += $" {turn}: diferente";
                if (G.Money != money - line.Value || line.Value <= 0) off += $" {turn}: custou {money - G.Money}";
                for (int n = 0; n < lift.Levels; n++) if (!Equals(made.Route(n), lift.Route(n))) off += $" {turn}: outro trajeto no {n}";
                G.RemoveThings(new Entity[] { made });
                if (G.grid.entities.Count != count) off += $" {turn}: não saiu";
            }
            Check(off == "", "um elevador cola-se nos 4 sentidos, com os andares e as definições" + off);
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        void Chord(params Key[] down) => InputSystem.QueueStateEvent(keys ??= InputSystem.AddDevice<Keyboard>("Teclado de teste"), new UnityEngine.InputSystem.LowLevel.KeyboardState(down));

        /// <summary>Com o rato e o teclado (-parte colar): Ctrl+C, Ctrl+V, os botões do painel e Shift para colar várias vezes.</summary>
        IEnumerator ClipClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            g.hud.ShowHelp(false);
            Dev.GameCheck.SetMoney(200000);
            g.ResizeWarehouse(30, 24);
            g.rig.LookAt(FactoryGrid.World(C(10, 9)), 30);
            yield return Wait(1);
            IEnumerator Ctrl(Key k)
            {
                Chord(Key.LeftCtrl);
                yield return null;
                Chord(Key.LeftCtrl, k);
                yield return null;
                yield return null;
                Chord();
                yield return Wait(0.2f);
            }
            int Count() => g.grid.entities.Count;
            string Said() => Root.Q<Label>("toast")?.text ?? "";

            // Sem nada copiado.
            yield return Ctrl(Key.V);
            Check(g.build.Mode == BuildMode.Select && !g.Walking, "sem nada copiado, Ctrl+V não faz nada nem começa a andar a pé");

            yield return DragCells(C(13, 4), C(5, 9));
            yield return Wait(0.4f);
            int some = g.build.Selected.Count, all = Count(), had = g.Money;
            Check(some > 3 && Seen(Root.Q("select-clip")) && Seen(Root.Q("select-paste")) && Seen(Root.Q("select-copy")) && Seen(Root.Q("select-delete")), $"o painel tem Copiar e Colar ({some} coisas)");
            Shot("painel");
            yield return Wait(0.3f);
            yield return Ctrl(Key.C);
            Check(g.build.Clip != null && g.build.Selected.Count == some && Count() == all && g.Money == had, "Ctrl+C copia e deixa tudo como estava");
            Shot("copiado");
            yield return Wait(0.3f);
            yield return Ctrl(Key.V);
            Check(g.build.Mode == BuildMode.Put && Seen(Root.Q("copy-keys")) && !Seen(Root.Q("bulk-keys")), "Ctrl+V põe a cópia na mão, com as teclas à vista");
            int cost = g.build.Price;
            yield return MoveTo(ScreenOf(C(10, 13)));
            yield return Wait(0.4f);
            Shot("na_mao");
            yield return Wait(0.3f);

            // Com Shift fica outra na mão, virada para o mesmo lado.
            Chord(Key.LeftShift);
            yield return null;
            yield return Click(ScreenOf(C(10, 13)));
            yield return Wait(0.3f);
            Check(Count() == all + some && g.Money == had - cost && g.build.Mode == BuildMode.Put, $"Shift e clique põe uma, paga-a ({had - g.Money} €) e fica outra na mão");
            yield return MoveTo(ScreenOf(C(10, 18)));
            Chord();
            yield return null;
            yield return Click(ScreenOf(C(10, 18)));
            yield return Wait(0.3f);
            Check(Count() == all + some * 2 && g.Money == had - cost * 2 && g.build.Mode == BuildMode.Select, "sem Shift, põe a última e acaba");
            g.rig.LookAt(FactoryGrid.World(C(10, 11)), 34);
            yield return Wait(0.6f);
            Shot("coladas");
            yield return Wait(0.3f);

            // Uma coisa só, escolhida com um clique.
            var arm = g.grid.entities.OfType<Machine>().First();
            yield return Click(ScreenOf(arm.cells[0]));
            yield return Wait(0.3f);
            yield return Ctrl(Key.C);
            Check(g.build.Clip.machines.Count == 1 && g.build.Clip.belts.Count == 0 && !arm.removed, "com um clique numa máquina, copia só essa");
            yield return Ctrl(Key.X);
            Check(!arm.removed && g.build.Mode == BuildMode.Select, "Ctrl+X não apaga nada");
            g.hud.ShowCard(null);

            // Uma linha de tapetes tem os botões no painel dela.
            var belt = g.grid.entities.OfType<Belt>().First(b => b.cell.x < 6);
            yield return Click(ScreenOf(belt.cell));
            yield return Wait(0.4f);
            Shot("linha");
            yield return Wait(0.3f);
            yield return ClickUi("belt-clip");
            yield return Wait(0.3f);
            Check(g.build.Clip.belts.Count == g.build.Selected.Count && g.build.Clip.machines.Count == 0, $"o botão Copiar da linha copia-a ({g.build.Clip.belts.Count} tapetes)");
            yield return ClickUi("belt-paste");
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Put && g.build.Line.belts.Count == g.build.Clip.belts.Count, "e o Colar põe-na na mão");
            yield return Tap(Key.Escape);
            yield return Wait(0.2f);
            Check(g.build.Mode == BuildMode.Select && g.build.Clip != null, "Esc larga-a, e continua copiada");

            // As estantes.
            var racks = g.warehouse.shelves.Take(2).Cast<Entity>().ToList();
            g.build.Select(racks, true);
            yield return Wait(0.2f);
            yield return Ctrl(Key.C);
            yield return Ctrl(Key.V);
            Check(g.build.Mode == BuildMode.Put && g.build.Line.shelves.Count == racks.Count, $"as estantes também se colam ({racks.Count})");
            g.rig.LookAt(g.warehouse.shelves[0].go.transform.position, 24);
            yield return Wait(0.6f);
            // O sítio mais perto onde cabe.
            var free = Vector2Int.one * 999;
            foreach (var c in FactoryGrid.StoreBounds.allPositionsWithin) if ((c - racks[0].cells[0]).sqrMagnitude < (free - racks[0].cells[0]).sqrMagnitude && g.lines.Fits(g.build.Line, 0, c, 0)) free = c;
            yield return MoveTo(ScreenOf(free));
            yield return Wait(0.4f);
            Shot("estantes");
            yield return Wait(0.3f);
            int shelves = g.warehouse.shelves.Count;
            Check(g.build.HoverText == "", "e cabem ao lado das outras: " + g.build.HoverText);
            yield return Click(ScreenOf(free));
            yield return Wait(0.4f);
            Check(g.warehouse.shelves.Count == shelves + racks.Count, $"um clique põe-nas ({g.warehouse.shelves.Count} de {shelves + racks.Count})");
            Shot("estantes_postas");
            yield return Wait(0.3f);
            g.build.SetMode(BuildMode.Select);
        }
    }
}
