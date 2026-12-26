using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Níveis, preços, cursor, desgaste e aviso dos elevadores (-parte elevadores), e o ritmo de cada tipo (-parte ritmoMesa, ritmoGarfos…).</summary>
    public sealed partial class GameCheck
    {
        /// <summary>Peças por minuto com a entrada sempre cheia, de um nível para o seguinte.</summary>
        IEnumerator Fed(LiftStation s, int from, float seconds, Action<float> done)
        {
            var cube = Raw(RawForm.Cubo, Substance.Madeira);
            var cell = FactoryGrid.On(from, s.origin);
            void Feed() { if (s.CanEnter(cell, s.rot)) { var p = new PartItem(cube, G.world); s.Reserve(p, cell); s.Enter(p, cell, s.rot, 0); } }
            yield return Run(25, null, Feed);
            int before = s.Core.Delivered;
            jumps = 0;
            last.Clear();
            yield return Run(seconds, null, Feed);
            done((s.Core.Delivered - before) * 60 / seconds);
        }

        IEnumerator LiftPace(string name)
        {
            var kind = (LiftKind)Enum.Parse(typeof(LiftKind), name);
            foreach (bool down in new[] { false, true })
            {
                Clear();
                SetMoney(5000000);
                G.ResizeWarehouse(30, 30);
                G.SetLevels(2);
                var data = new FactoryData.LiftData { cell = C(8, 12), rot = 1, kind = (int)kind, down = down, routes = new[] { down ? -1 : 1, down ? 0 : -1 } };
                var was = LiftStation.From(data, data.cell, 1, G.world);
                G.grid.Add(was);
                int start = down ? 1 : 0;
                Check(G.PlaceBin(was.OutCell(1 - start), 1) != null, "pôs-se o lixo à saída");
                float r = 0;
                yield return Fed(was, start, 120, x => r = x);
                Check(was.paid == 0 && was.Refund == 0 && jumps == 0, $"{kind}, um de antes, {(down ? "a descer" : "a subir")}: {r:0.0} peças por minuto, conta com {was.Rate:0}; {jumps} saltos {jump}");
                G.RemoveEntity(was);
                var s = G.PlaceLift(kind, down, C(8, 12), 1);
                if (s == null) { Check(false, "não coube o elevador"); yield break; }
                s.SetRoute(start, 1 - start);
                s.SetRoute(1 - start, -1);
                foreach (var (level, pace, wear) in new[] { (0, 80, 0f), (1, 80, 0f), (2, 80, 0f), (2, 100, 0f), (0, 30, 0f), (0, 80, 0.95f) })
                {
                    (s.level, s.pace, s.wear) = (level, pace, wear);
                    yield return Fed(s, start, s.Rate < 12 ? 240 : 90, x => r = x);
                    Check(Mathf.Abs(r - s.Rate) <= Mathf.Max(1.1f, s.Rate * 0.07f) && jumps == 0, $"{kind} {(down ? "a descer" : "a subir")}, nível {level + 1}, cursor {pace}%, {Balance.WearNames[Balance.WearState(wear)].ToLower()}: {r:0.0} por minuto, devia ser {s.Rate:0.0}; {jumps} saltos {jump}");
                }
            }
        }

        IEnumerator LiftRules()
        {
            Clear();
            SetMoney(100000);
            G.ResizeWarehouse(30, 30);
            G.SetLevels(3);
            // Preços.
            int money = G.Money;
            var forks = G.PlaceLift(LiftKind.Garfos, false, C(8, 12), 1);
            Check(forks != null && money - G.Money == 980 && forks.Refund == 980, $"garfos com três níveis custam {money - G.Money} €: 700 e mais 40% pelo terceiro nível");
            Check(LiftStation.Footprint(LiftKind.Garfos, C(8, 12), 1).Contains(C(9, 11)) && G.grid[C(9, 11)] == forks && G.grid[C(9, 13)] == forks, "os garfos novos ocupam 3 células de largo");
            money = G.Money;
            Check(G.RaiseLift(forks, 2) && money - G.Money == 1500 && forks.Refund == 2480 && Mathf.Approximately(forks.Rate, 30), $"subir ao nível 3 custa {money - G.Money} € e leva {forks.Rate:0} por minuto");
            Check(!G.RaiseLift(forks, 1), "não se baixa de nível");
            G.PaceLift(forks, 64);
            forks.wear = 0.4f;
            money = G.Money;
            forks.SetRoute(0, 2);
            var moved = G.Move(forks, C(8, 18), 1) as LiftStation;
            Check(moved != null && G.Money == money && moved.level == 2 && moved.pace == 64 && moved.wear == 0.4f && moved.paid == 2480 && moved.Route(0) == 2, "mudar de sítio é grátis e leva tudo");
            var line = G.StoreThings(0, new Entity[] { moved }, "Um");
            Check(line != null && line.Value == 2480 && G.PutLine(line, 0, line.HomeSpot, 0), "guardar a linha e voltar a pôr");
            moved = G.grid.entities.OfType<LiftStation>().Single();
            Check(moved.level == 2 && moved.wear == 0.4f && moved.paid == 2480 && !moved.old, "e volta igual");
            var saved = moved.Data(moved.origin);
            string text = JsonUtility.ToJson(saved);
            var back = LiftStation.From(JsonUtility.FromJson<FactoryData.LiftData>(text), C(18, 12), 1, G.world);
            Check(JsonUtility.ToJson(back.Data(moved.origin)) == text, "o que se guarda é o que se lê");
            back.OnRemoved();
            money = G.Money;
            G.RemoveEntity(moved);
            Check(G.Money - money == 2480, $"apagar devolve {G.Money - money} €");
            SetMoney(300);
            Check(G.PlaceLift(LiftKind.Mesa, false, C(8, 12), 1) == null && G.Money == 300, "sem dinheiro não se compra");
            SetMoney(100000);

            // Um jogo de antes: sem preço, com 2 células de largo, e com uma coisa na célula que os novos usam.
            var before = JsonUtility.FromJson<FactoryData.LiftData>("{\"cell\":{\"x\":8,\"y\":12},\"rot\":1,\"kind\":1,\"down\":false,\"routes\":[2,0,0],\"id\":0}");
            var old = LiftStation.From(before, before.cell, 1, G.world);
            G.grid.Add(old);
            Check(old.old && old.level == 0 && old.wear == 0 && old.Refund == 0 && old.Rate == 40 && old.Route(0) == 2, $"um elevador de antes fica no nível 1, sem desgaste, leva {old.Rate:0} por minuto e não vale nada");
            Check(G.grid[C(9, 11)] == null && G.grid[C(9, 13)] == old && G.PlaceBin(C(9, 11), 1) != null, "a célula ao lado dele continua livre");
            Check(old.RateAt(2) == 40, "nenhum nível o faz andar mais devagar");
            G.RemoveEntity(old);
            foreach (var b in G.grid.entities.OfType<Bin>().ToList()) G.RemoveEntity(b);

            // Mais lento do que o tapete, e o botão que acerta os dois.
            G.SetLevels(2);
            var table = G.PlaceLift(LiftKind.Mesa, false, C(12, 12), 1);
            G.PlaceBin(table.OutCell(1), 1);
            G.PlaceBelts(Way(C(5, 12), C(11, 12)), true);
            var feed = (Belt)G.grid[C(11, 12)];
            Check(table.Feeders.Contains(feed), "sabe que tapete o alimenta");
            var cube = Raw(RawForm.Cubo, Substance.Madeira);
            var first = (Belt)G.grid[C(5, 12)];
            void Feed() { if (first.CanEnter(first.cell, 1)) { var p = new PartItem(cube, G.world); first.Reserve(p, first.cell); first.Enter(p, first.cell, 1, 0); } }
            G.PaceLift(table, 50);
            yield return Run(60, () => table.Slow, Feed);
            Check(table.Slow && !table.Matched, "com o tapete cheio, avisa que é ele que atrasa");
            G.MatchLift(table);
            yield return Run(5, null, Feed);
            Check(table.Matched && table.Pace == 80 && ((Belt)G.grid[C(11, 12)]).Pace == 30, $"acertar: elevador a {table.Pace}%, tapete a {((Belt)G.grid[C(11, 12)]).Pace}%");
            G.RaiseLift(table, 2);
            Check(table.PaceFor(feed) == 30, "um tapete não desce do mínimo do cursor");
            yield return Run(90);
            Check(!table.Slow, "sem peças à espera, o aviso passa");

            // Saída cheia: não conta como lento, gasta mais, e depois volta a andar.
            foreach (var b in G.grid.entities.OfType<Bin>().ToList()) G.RemoveEntity(b);
            table.wear = 0;
            yield return Run(60, () => table.jam >= 40, Feed);
            G.care.Step();
            Check(table.jam >= 40 && !table.Slow && (table.cause & BeltCare.Jammed) != 0, "com a saída tapada diz que a linha está entupida, e não que é lento");
            G.PlaceBin(table.OutCell(1), 1);
            int sent = table.Core.Delivered;
            yield return Run(40, null, Feed);
            Check(table.Core.Delivered > sent + 5 && table.jam == 0, $"tirando a tampa volta a andar: {table.Core.Delivered - sent} peças em 40 s");

            // Desgaste e avaria.
            foreach (var e in G.grid.entities.OfType<Belt>()) e.wear = 0;
            G.PaceLift(table, 80);
            float w0 = table.wear;
            int steps = 0;
            for (; steps < 1200; steps++) G.care.Step();
            float days = steps * BeltCare.Every / (float)Accounts.DaySteps;
            Check(Mathf.Abs(table.wear - w0 - days / Balance.BeltLife) < 0.002f, $"{days:0.0} dia a trabalhar gasta {(table.wear - w0) * 100:0.0}%");
            G.PaceLift(table, 100);
            w0 = table.wear;
            for (int i = 0; i < 1200; i++) G.care.Step();
            Check(Mathf.Abs(table.wear - w0 - 4 * days / Balance.BeltLife) < 0.003f, "no vermelho gasta-se 4 vezes mais");
            table.wear = 0.95f;
            G.care.Since = 99;
            for (steps = 0; steps < 20000 && table.broken <= 0; steps++) G.care.Step();
            Check(table.broken > 0 && Mathf.Abs(steps * days / 1200 - Balance.BreakVeryWorn) < 0.05f && table.Rate == 0, $"muito gasto e com o cursor no vermelho avaria ao fim de {steps * days / 1200:0.0} dias");
            sent = table.Core.Delivered;
            yield return Run(10, null, Feed);
            Check(table.Core.Delivered == sent, "avariado não anda");
            G.RepairLift(table);
            yield return Run(40, null, Feed);
            Check(table.Core.Delivered > sent && table.broken == 0, "reparado, continua com as peças que tinha");
            G.CareLift(table);
            Check(table.wear == 0 && Mathf.Approximately(table.Rate, 25), "a manutenção põe-no como novo");
            table.wear = 0.95f;
            G.PaceLift(table, 80);
            for (int i = 0; i < 20000; i++) G.care.Step();
            Check(table.broken == 0, "sem erros nunca avaria, mesmo muito gasto");
        }
    }
}
