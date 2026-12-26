using System.Collections;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Linhas guardadas (-parte linhas).</summary>
    public sealed partial class GameCheck
    {
        /// <summary>O que está montado, sem contar com a ordem por que foi posto.</summary>
        // A vez de cada saída de um divisor muda com cada peça que passa, por isso não conta.
        static string Built()
        {
            var d = FactoryData.From(G);
            return string.Join("\n", d.belts.Select(b => "tapete " + System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(b), "\"next\":\\d+,", ""))
                .Concat(d.machines.Select(m => $"máquina {m.cell} {m.rot} {d.designs[m.design].id} {m.paid} {m.made}"))
                .Concat(d.lifts.Select(l => "elevador " + JsonUtility.ToJson(l))).OrderBy(t => t, System.StringComparer.Ordinal));
        }

        IEnumerator Stored()
        {
            G.simSpeed = 0;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            SetMoney(3000);
            G.BuildExample();
            G.warehouse.Endless = true;
            // Um ramo que sai da linha e volta a entrar, para haver um divisor de fora a entregar à zona.
            G.PlaceBelts(Way(C(6, 7), C(6, 4), C(11, 4), C(11, 7)), true);
            yield return Pass(60);
            var m = G.grid.entities.OfType<Machine>().First();
            int money = G.Money, built = G.accounts.Today.built, made = m.Made, things = G.grid.entities.Count;
            string was = Built();
            var before = G.accounts.Now();

            // Guardar.
            Check(G.StoreLine(0, new RectInt(14, 10, 2, 2)) == null && G.lines.all.Count == 0, "numa zona vazia não há nada para guardar");
            var line = G.StoreLine(0, new RectInt(7, 3, 4, 5));
            Check(line != null && line.machines.Count == 1 && line.belts.Count > 5 && line.machines[0].made == made, $"guarda a zona de uma vez: {line.Contents}");
            Check(G.Money == money && G.accounts.Today.built == built, "sem mexer no dinheiro nem nas obras do dia");
            Check(G.grid.entities.Count == things - 1 - line.belts.Count && !G.grid.entities.OfType<Machine>().Any(), "e tira tudo da fábrica");
            var after = G.accounts.Now();
            Check(Near(before.upkeep - after.upkeep, line.belts.Count * 0.4) && after.light < before.light && Near(after.rent, before.rent), "guardada, não gasta luz nem manutenção");
            int got = G.Delivered + G.Wrong;
            yield return Pass(10);
            // As peças que já iam no tapete ainda se venderam.
            money = G.Money;
            got = G.Delivered + G.Wrong;
            yield return Pass(60);
            Check(G.Delivered + G.Wrong == got, "nem produz");

            // Não cabe.
            string gap = Built();
            Check(!G.PutLine(line, 0, new Vector2Int(0, 0), 0) && !G.PutLine(line, 0, new Vector2Int(5, 7), 0) && G.lines.all.Count == 1 && Built() == gap, "onde não cabe não muda nada");

            // Voltar ao mesmo sítio.
            Check(G.PutLine(line, 0, line.HomeSpot, 0) && G.lines.all.Count == 0, "volta ao mesmo sítio");
            // O que ficou a trabalhar gastou-se um bocadinho entretanto.
            string Unworn(string t) => System.Text.RegularExpressions.Regex.Replace(t, "\"wear\":[^,]*", "");
            Check(Unworn(Built()) == Unworn(was), "e fica tudo igual, com as ligações de fora. " + Difference(was, Built()));
            Check(G.Money == money && G.accounts.Today.built == built, $"sem custos ({G.Money} de {money}; obras {G.accounts.Today.built} de {built}; entregues {G.Delivered + G.Wrong - got})");
            yield return Pass(20);
            got = G.Delivered + G.Wrong;
            yield return Pass(60);
            Check(G.Delivered + G.Wrong > got + 10, "e trabalha como antes");

            // Na mão, para mudar de sítio.
            was = Built();
            line = G.StoreLine(0, new RectInt(7, 3, 4, 5));
            G.build.StartLine(line, true);
            G.build.SetMode(BuildMode.Belt);
            Check(G.lines.all.Count == 0 && Built().Split('\n').Length == was.Split('\n').Length && G.build.Line == null, "largar uma linha que se ia mudar deixa-a onde estava");
            line = G.StoreLine(0, new RectInt(7, 3, 4, 5));
            G.build.StartLine(line);
            G.build.SetMode(BuildMode.Select);
            Check(G.lines.all.Count == 1 && G.build.Rotation == 1, "largar uma guardada deixa-a guardada");

            // Vender dá o mesmo que apagar.
            int worth = line.Value;
            Check(worth == line.belts.Sum(b => Belt.Worth((ConveyorKind)b.kind, b.resist, b.free)) + line.machines[0].paid - ArmCare.Owed(line.machines[0].wear) && worth > 0, $"vale o que custou, menos {ArmCare.Owed(line.machines[0].wear)} € de desgaste: {worth} €");
            SetMoney(-50);
            G.SellLine(line);
            Check(G.Money == worth - 50 && G.lines.all.Count == 0, "vende-se mesmo em dívida, e só uma vez");
            G.SellLine(line);
            Check(G.Money == worth - 50 && !G.PutLine(line, 0, line.HomeSpot, 0), "depois de vendida já não dá nada");

            // Uma linha completa, com elevador, rodada para todos os lados.
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            SetMoney(900000);
            G.ResizeWarehouse(60, 60);
            G.SetLevels(3);
            G.build.Kind = ConveyorKind.Rolos;
            var bp = G.library.items;
            G.PlaceMachine(bp[0], C(14, 24), 1);
            G.PlaceMachine(bp[1 % bp.Count], C(19, 28), 2);
            G.PlaceBelts(Way(C(8, 24), C(13, 24)));
            G.PlaceBelts(Way(C(15, 24), C(19, 24), C(19, 27)));
            G.PlaceBelts(Way(C(17, 24), C(17, 20), C(23, 20)));
            G.build.Corner = (CornerKind)1;
            G.PlaceBelts(Way(C(10, 24), C(10, 30), C(16, 30)));
            G.build.Corner = default;
            G.build.Kind = default;
            foreach (var kind in new[] { LiftKind.Garfos, LiftKind.Espiral })
            {
                var lift = G.PlaceLift(kind, true, C(24, kind == LiftKind.Garfos ? 20 : 27), 1);
                Check(lift != null, "o elevador do ensaio cabe");
                lift.SetRoute(0, -1);
            }
            // Com o nível fechado, só um dos lados da ligação: o tapete, ou o elevador.
            was = Built();
            foreach (var part in new[] { new RectInt(21, 20, 3, 1), new RectInt(24, 20, 2, 1) })
            {
                line = G.StoreLine(0, part);
                Check(G.PutLine(line, 0, line.HomeSpot, 0) && Built() == was, $"o tapete continua ligado a um elevador fechado ao guardar só {line.Contents}. " + Difference(was, Built()));
            }
            var all = new RectInt(7, 18, 26, 14);
            bool round = true, kept = true;
            string tries = "";
            for (int turn = 0; turn < 4; turn++)
            {
                line = G.StoreLine(0, all);
                var home = line.HomeSpot;
                kept &= G.PutLine(line, 0, new Vector2Int(40, 42), turn);
                if (!kept) break;
                int levels = G.grid.entities.OfType<LiftStation>().Count(l => l.Levels == 3);
                kept &= levels == 2 && G.grid.entities.OfType<Belt>().All(b => b.go.layer == 0);
                var again = G.StoreLine(0, new RectInt(26, 26, 34, 34));
                // Rodar o que falta para dar a volta inteira tem de dar a linha do princípio. O meio da linha muda com a forma, por isso procura-se.
                bool back = false;
                int rest = 4 - turn;
                for (int x = -2; x <= 2 && !back; x++)
                    for (int z = -2; z <= 2 && !back; z++)
                    {
                        var spot = home + new Vector2Int(x, z);
                        if (!G.lines.Put(again, 0, spot, rest)) continue;
                        back = Built() == was;
                        if (back) continue;
                        tries += $" volta {turn}, desvio {x} {z}, falta {rest}: {Difference(was, Built())};";
                        // Já ficou virada para o lado certo: falta só acertar o sítio.
                        again = G.StoreLine(0, new RectInt(3, 10, 40, 40));
                        rest = 0;
                    }
                round &= back;
                if (back) tries = ""; else tries += $" guardadas {G.lines.all.Count}";
                if (!back) break;
            }
            Check(kept, "uma linha com dois elevadores roda para os quatro lados e cabe noutro sítio");
            Check(round, "e rodada até dar a volta fica igual, com tipos, cantos e divisores." + tries);

            // Outro nível, sem elevadores.
            line = G.StoreLine(0, new RectInt(7, 23, 8, 2));
            Check(line.lifts.Count == 0 && G.PutLine(line, 2, new Vector2Int(40, 42), 1) && G.grid.entities.OfType<Machine>().Any(x => FactoryGrid.Level(x.center) == 2 && x.go.layer == FactoryGrid.Layer(2)), "e muda-se para outro andar");

            // Guardar no ficheiro e abrir.
            line = G.StoreLine(0, new RectInt(16, 18, 18, 14));
            line.name = "Linha do meio";
            G.Save(true);
            string sheet = Sheet();
            string left = JsonUtility.ToJson(line);
            yield return Crash();
            Check(sheet == Sheet() && G.lines.all.Count == 1 && JsonUtility.ToJson(G.lines.all[0]) == left, "a linha guardada vai no ficheiro. " + Difference(sheet, Sheet()));
            line = G.lines.all[0];
            Check(line.name == "Linha do meio" && G.PutLine(line, 0, line.HomeSpot, 0), "e depois de abrir ainda se põe na fábrica");
            yield return Pass(30);
            Check(G.grid.entities.OfType<Machine>().Count() == 2, "com as duas máquinas do princípio");
        }
    }
}
