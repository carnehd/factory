using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Zonas com nome, marcações, números próprios e a regra do forno (-parte zonas).</summary>
    public sealed partial class GameCheck
    {
        static MarkData Stripe(int x, int z, int x2, int z2, int style = 0, int level = 0) => new MarkData { level = level, at = C(x, z), to = C(x2, z2), style = style };
        static MarkData At(MarkKind kind, int x, int z, int rot = 0, int style = 0, string text = null, int level = 0) =>
            new MarkData { kind = (int)kind, level = level, at = C(x, z), to = C(x, z), rot = rot, style = style, text = text };

        static bool Unique()
        {
            var ids = G.grid.entities.Select(e => e.id).Concat(G.zones.all.Select(z => z.id)).Concat(G.zones.marks.Select(m => m.id)).ToList();
            return ids.All(i => i > 0 && i <= G.grid.LastId) && ids.Distinct().Count() == ids.Count;
        }

        static string Marked() => string.Join("\n", G.zones.all.Select(z => JsonUtility.ToJson(z)).Concat(G.zones.marks.Select(m => JsonUtility.ToJson(m))).OrderBy(t => t, System.StringComparer.Ordinal));
        static int Drawn() => G.world.Cast<Transform>().Count(t => t.name.StartsWith("Zona: ") || System.Enum.TryParse<MarkKind>(t.name, out _));

        IEnumerator Named()
        {
            G.simSpeed = 0;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            SetMoney(3000);
            G.BuildExample();
            G.warehouse.Endless = true;
            int money = G.Money, things = G.grid.entities.Count;

            // Criar.
            var cut = G.AddZone(0, new RectInt(7, 5, 5, 5), "Corte", 3);
            Check(cut != null && G.Money == money - Balance.ZonePrice && G.grid.entities.Count == things && G.grid.Free(C(7, 5)), "uma zona custa o preço dela e não ocupa células");
            Check(G.AddZone(0, new RectInt(10, 8, 4, 4), "Outra", 1) == null && G.zones.all.Count == 1 && G.Money == money - Balance.ZonePrice, "duas zonas não se tapam, e a recusada não se paga");
            Check(G.AddZone(0, new RectInt(FactoryGrid.Width, 0, 12, 3), "Fora", 1) == null, "uma zona fica dentro da fábrica");
            var paint = G.AddZone(0, new RectInt(12, 5, 3, 3), "  ", 2);
            Check(paint?.name == "Zona 1", "sem nome escrito, a zona recebe um");
            G.zones.Remove(paint);

            money = G.Money;
            Check(G.AddMark(Stripe(3, 3, 9, 3, 2)) && G.Money == money - 6 * Balance.StripePrice, "a faixa paga-se por célula");
            Check(!G.AddMark(Stripe(3, 3, 3, 3)) && !G.AddMark(Stripe(3, 3, 5, 4)) && !G.AddMark(Stripe(3, 3, 3, -40)) && G.zones.marks.Count == 1, "só há faixas a direito e dentro da fábrica");
            G.AddMark(At(MarkKind.Seta, 8, 9, 1));
            G.AddMark(At(MarkKind.Simbolo, 9, 9, 0, 10));
            G.AddMark(At(MarkKind.Simbolo, 9, 9, 0, 4));
            G.AddMark(At(MarkKind.Placa, 8, 10, 0, 0, "Cuidado com as empilhadoras"));
            G.AddMark(Stripe(7, 8, 12, 8, 1));
            Check(G.zones.marks.Count == 5 && G.zones.marks.Count(m => m.Kind == MarkKind.Simbolo && m.style == 4) == 1, "um símbolo no mesmo sítio troca o que lá estava");
            Check(Drawn() >= 6 && G.zones.Near(0, new Vector2(9.1f, 9.1f))?.Kind == MarkKind.Simbolo && G.zones.Near(0, new Vector2(5, 2.6f))?.Length == 6 && G.zones.Near(0, new Vector2(2, 12)) == null, "cada marcação encontra-se com o rato no sítio dela");
            Check(Unique(), "tudo tem um número próprio");

            // As contas da zona.
            yield return Pass(120);
            var m0 = G.grid.entities.OfType<Machine>().First();
            G.zones.CountMade();
            Check(cut.today.made == m0.Made && m0.Made > 20, $"a zona conta as peças da máquina: {cut.today.made} de {m0.Made}");
            Check(cut.today.light > 0 && cut.today.light < G.accounts.Today.light, $"e a parte dela da luz: {cut.today.light:0.00} € de {G.accounts.Today.light:0.00} €");
            Check(cut.today.watched > 115 && cut.today.Idle >= 0 && cut.today.Idle < 0.9, $"e o tempo parado: {cut.today.Idle:P0}");
            G.AddZone(0, new RectInt(FactoryGrid.Width - 4, FactoryGrid.Height - 3, 3, 2), "Vazia", 0);
            double was0 = cut.today.stopped, seen = cut.today.watched;
            G.SwitchPower(0, new RectInt(7, 5, 5, 5), false);
            yield return Pass(20);
            Check(Near(cut.today.stopped - was0, cut.today.watched - seen) && Near(G.zones.LightOf(cut), 0), "desligada, está sempre parada e não gasta luz");
            G.SwitchPower(0, new RectInt(7, 5, 5, 5), true);
            Check(G.zones.all[1].today.Idle < 0 && G.zones.all[1].today.made == 0, "uma zona sem máquinas não tem tempo parado");
            int day = G.accounts.Today.day, madeBefore = cut.today.made;
            yield return Pass(G.accounts.SecondsLeft + 1);
            Check(G.accounts.Today.day == day + 1 && cut.last.made > madeBefore && cut.today.made < cut.last.made && cut.last.watched > cut.today.watched, "no fim do dia as contas da zona passam para ontem");

            // Mudar a zona inteira de sítio.
            SetMoney(900000);
            G.ResizeWarehouse(50, 50);
            G.SetLevels(3);
            G.PlaceMachine(G.library.items[0], C(9, 9), 2);
            string marked = Marked(), built = Built();
            int last = cut.last.made, inside = G.zones.Within(0, cut.Rect).Count;
            Check(inside == 4, $"quatro marcações ficam dentro da zona: {inside}");
            money = G.Money;
            G.build.MoveZone(cut);
            Check(G.build.Mode == BuildMode.Put && G.zones.all.Count == 1 && G.zones.marks.Count == 1 && G.grid[C(9, 7)] == null, "pegar na zona leva as marcações e o que lá está montado");
            G.build.SetMode(BuildMode.Select);
            Check(Marked() == marked && Built() == built && G.lines.all.Count == 0, "largá-la deixa tudo como estava. " + Difference(marked, Marked()) + " " + Difference(built, Built()));
            bool round = true;
            var line = G.lines.Store(cut);
            var home = line.HomeSpot;
            // O meio pode cair noutra célula ao rodar, por isso compara-se com a zona posta a direito.
            foreach (int turn in new[] { 1, 2, 3 })
            {
                round &= G.PutLine(line, 0, C(30, 30), turn);
                var zone = G.zones.all.Last();
                var cells = G.grid.entities.OfType<Machine>().Where(x => x.center.x > 20).ToList();
                round &= cells.Count == 2 && cells.All(x => zone.Has(x.center)) && G.zones.Within(0, zone.Rect).Count == inside && zone.last.made == last;
                line = G.lines.Store(zone);
            }
            Check(round, "rodada para os quatro lados, as máquinas e as marcações continuam dentro da zona");
            Check(G.PutLine(line, 0, C(30, 30), 1) && Unique(), "e os números não se repetem");
            var moved = G.zones.all.Last();
            G.zones.Remove(G.zones.all.Find(z => z.name == "Vazia"));
            var blocker = G.AddZone(0, new RectInt(38, 30, 4, 4), "Parede", 1);
            line = G.lines.Store(moved);
            Check(!G.PutLine(line, 0, C(38, 31), 0) && G.lines.Refusal(line, 0, C(38, 31), 0).Contains("Parede") && G.lines.all.Count == 1, "não cabe por cima de outra zona");
            Check(G.PutLine(line, 2, C(20, 20), 0) && moved.level == 2 && G.zones.Within(2, moved.Rect).Count == inside, "e muda-se para outro andar, com as marcações");
            Check(G.Money == money - Balance.ZonePrice, "mudar de sítio é grátis");
            var lone = G.lines.Store(blocker);
            Check(lone.Contents == "1 zona" && G.PutLine(lone, 1, C(10, 10), 0), "uma zona vazia também se muda");

            // O forno nos níveis de cima.
            var oven = new MachineBlueprint { name = "Forno do ensaio", steps = { new ToolStep { type = ToolType.Molde, profile = TurnProfile.Cilindro } } };
            Check(oven.IsFurnace && G.PlaceMachine(oven, C(5, 14), 1) != null, "no rés do chão o forno fica em qualquer chão");
            Check(G.PlaceMachine(oven, C(5, 14, 1), 1) == null, "num nível de cima, sem chão reforçado, não fica");
            G.LayFloor(1, new RectInt(5, 14, 1, 1), FloorPlan.Steel);
            Check(G.PlaceMachine(oven, C(5, 14, 1), 1) == null, "nem com chapa só em metade");
            G.LayFloor(1, new RectInt(4, 13, 4, 4), FloorPlan.Steel);
            var up = G.PlaceMachine(oven, C(5, 14, 1), 1);
            Check(up != null && !G.LayFloor(1, new RectInt(3, 12, 4, 4), 1) && G.floors[C(5, 14, 1)] == FloorPlan.Steel, "com chapa fica, e depois não se tira a chapa debaixo dele");
            Check(G.Move(up, C(14, 14, 1), 1) == null && G.Move(up, C(6, 14, 1), 1) is Machine, "e só se muda para cima de outra chapa");
            var heavy = G.StoreLine(1, new RectInt(6, 14, 1, 1));
            Check(!G.PutLine(heavy, 1, C(20, 5), 0) && G.PutLine(heavy, 0, C(20, 5), 0), "guardado, o forno segue a mesma regra");
            // Um desenho que passa a forno na Oficina.
            var plain = G.library.items[0].Clone(true);
            G.library.Save(plain);
            G.PlaceMachine(plain, C(30, 10, 1), 1);
            var turned = oven.Clone(false);
            turned.id = plain.id;
            G.workshop.Open(plain);
            G.CloseWorkshop(turned);
            Check(!(G.grid[C(30, 10, 1)] as Machine).bp.IsFurnace && G.library.items.Last().IsFurnace && G.library.items.Last().id != plain.id, "uma máquina já montada em cima não passa a forno sem chão reforçado");
            G.build.SetMode(BuildMode.Select);

            // Guardar e abrir.
            G.Save(true);
            string sheet = Sheet();
            marked = Marked();
            int top = G.grid.LastId;
            yield return Crash();
            Check(sheet == Sheet() && marked == Marked() && G.grid.LastId == top && Unique(), "as zonas, as marcações e os números vão no ficheiro. " + Difference(sheet, Sheet()));

            // Uma fábrica de antes de haver números.
            string file = File.ReadAllText(MainFile);
            string old = Regex.Replace(Regex.Replace(file, "\"id\":\\s*\\d+", "\"id\":0"), "\"lastId\":\\s*\\d+", "\"lastId\":0");
            File.WriteAllText(MainFile, old);
            int count = G.grid.entities.Count;
            yield return Crash();
            Check(old != file && G.grid.entities.Count == count && Unique() && G.zones.all.Count > 1, "uma fábrica sem números ganha-os ao abrir");

            // Encolher o espaço corta a zona e leva as marcações.
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            foreach (var z in G.zones.all.ToList()) G.zones.Remove(z);
            var edge = G.AddZone(2, new RectInt(40, 40, 10, 10), "Canto", 4);
            G.AddMark(At(MarkKind.Seta, 49, 45, level: 2));
            G.AddMark(Stripe(44, 42, 44, 50, level: 2));
            int kept = G.zones.marks.Count;
            Check(G.GiveSpace(2, new RectInt(47, 0, 3, 50)) && edge.Rect.Equals(new RectInt(40, 40, 7, 10)) && G.zones.marks.Count == kept - 1, $"ao tirar espaço a zona encolhe: {edge.Rect}");
            G.SetLevels(2);
            Check(G.zones.all.Count == 0 && G.zones.marks.All(x => x.level < 2), "e sem o andar desaparece");
        }
    }
}
