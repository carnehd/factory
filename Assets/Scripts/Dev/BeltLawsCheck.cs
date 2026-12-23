using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Preços, peças que não servem, cursor, desgaste, avarias, resistência e larguras: -ensaio-jogo -parte regras, desgaste, larguras, curvas e tudolargo. Correm ao mesmo tempo.</summary>
    public sealed partial class GameCheck
    {
        IEnumerator BeltLaws()
        {
            G.simSpeed = 0;
            Clear();
            SetMoney(400000);
            List<Belt> All() => G.grid.entities.OfType<Belt>().ToList();
            Belt On(int x, int z) => G.grid[C(x, z)] as Belt;
            var kinds = (ConveyorKind[])System.Enum.GetValues(typeof(ConveyorKind));

            // ---------- Preços ----------
            string wrong = "";
            foreach (var k in kinds)
            {
                int had = G.Money, price = Balance.BeltPrice(k);
                G.build.Kind = k;
                G.PlaceBelts(Way(C(4, 12), C(8, 12)));
                if (G.Money != had - 5 * price) wrong += $"{k} custou {had - G.Money}; ";
                G.ChangeBelts(All(), ConveyorKind.Laminas, null);
                if (G.Money != had - 5 * 14) wrong += $"{k} para lâminas ficou em {had - G.Money}; ";
                G.ChangeBelts(All(), ConveyorKind.Roldanas, null);
                if (G.Money != had - 5 * 4) wrong += $"e daí para roldanas em {had - G.Money}; ";
                Clear();
                if (G.Money != had) wrong += $"apagar devolveu {G.Money - had} a mais; ";
            }
            Check(wrong == "", "cada tipo tem o seu preço, e mudar de tipo paga ou devolve a diferença. " + wrong);
            G.PlaceBelts(Way(C(4, 12), C(6, 12)), true);
            int rich = G.Money;
            G.ChangeBelts(All(), ConveyorKind.Malha, null);
            Check(G.Money == rich - 27 && All()[0].Refund == 9, "num tapete oferecido só se recebe o que se pagou a mais");
            Clear();
            SetMoney(20);
            G.PlaceBelts(Way(C(4, 12), C(6, 12)));
            Check(!G.ChangeBelts(All(), ConveyorKind.Laminas, null) && All().TrueForAll(b => b.kind == default) && G.Money == 5, "sem dinheiro não se muda");
            Clear();
            SetMoney(400000);

            // ---------- Peças que não servem ----------
            var cube = PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Ferro));
            var rod = PartShape.Raw(new RawKind(RawForm.Varão, Substance.Madeira));
            var log = PartShape.Raw(new RawKind(RawForm.Rolo, Substance.Madeira));
            var wood = PartShape.Raw(RawForm.Cubo);
            Check(BeltRules.Kilos(cube) > 62 && BeltRules.Kilos(cube) < 64 && BeltRules.Kilos(wood) < 6, $"um cubo de ferro pesa {BeltRules.Kilos(cube):0.0} kg e um de madeira {BeltRules.Kilos(wood):0.0}");
            string Served(PartShape s, float heat) => string.Join("", kinds.Select(k => BeltRules.Takes(k, s) ? BeltRules.Wears(k, 0, s, heat) == null ? "s" : "g" : "n"));
            // Simples, Borracha, Rolos, Roldanas, Lâminas, Malha, Modular.
            Check(Served(wood, 20) == "sssssss", "um cubo de madeira vai em todos: " + Served(wood, 20));
            Check(Served(cube, 20) == "gssgsgs", "o ferro passa em todos e gasta os mais fracos: " + Served(cube, 20));
            Check(Served(rod, 20) == "ssnnsss", "uma peça estreita não vai nos rolos nem nas roldanas: " + Served(rod, 20));
            Check(Served(log, 20)[2] == 'n' && Served(log, 20)[1] == 's', "uma peça sem base plana não vai nos rolos: " + Served(log, 20));
            Check(Served(wood, 500) == "ggssssg" && Served(wood, 200) == "ggsssss", $"quente, passa e gasta o simples e a borracha; muito quente, também o modular: {Served(wood, 500)} {Served(wood, 200)}");
            Check(BeltRules.Wears(ConveyorKind.Malha, 0, cube, 20).Contains("63 kg") && BeltRules.Wears(ConveyorKind.Laminas, 0, cube, 20) == null && BeltRules.Refuses(ConveyorKind.Malha, cube) == null, "o motivo diz os pesos");

            // Na linha: a peça pequena para antes do tapete, com aviso, e continua quando ele muda.
            G.Supply(new RawKind(RawForm.Varão, Substance.Madeira));
            var line = Way(Dock.Out, Delivery.In);
            G.PlaceBelts(line, true);
            G.ChangeBelts(All().Where(b => b.cell.x >= 8 && b.cell.x <= 10).ToList(), ConveyorKind.Roldanas, null);
            Check(BeltRules.Warning(On(8, 7))?.Contains("parar antes") == true && BeltRules.Warning(On(7, 7)) == null, "avisa logo ao construir: " + BeltRules.Warning(On(8, 7)));
            int got = Got;
            yield return Run(60);
            Check(On(7, 7).inside != null && On(8, 7).occupant == null && Got == got && On(8, 7).Refusing != null, $"a peça estreita parou antes das roldanas: {On(8, 7).Refusing}");
            Check((On(6, 7).cause & BeltCare.Jammed) != 0, "o simples que ficou com ela está entupido");
            G.ChangeBelts(new[] { On(8, 7), On(9, 7), On(10, 7) }, ConveyorKind.Laminas, null);
            yield return Run(60, () => Got >= got + 3);
            Check(Got >= got + 3 && On(8, 7).Refusing == null, "com lâminas já passa");

            // Pesada de mais: passa em todos, avisa, e gasta mais os que não aguentam o peso.
            Clear();
            G.Supply(new RawKind(RawForm.Cubo, Substance.Ferro));
            G.PlaceBelts(line, true);
            string bad = "";
            foreach (var k in kinds)
            {
                var some = All().Where(b => b.cell.x >= 8 && b.cell.x <= 10).ToList();
                G.ChangeBelts(some, k, null);
                foreach (var b in All()) (b.wear, b.fault, b.cause) = (0, 0, 0);
                got = Got;
                yield return Run(40);
                bool hurts = BeltRules.Wears(k, 0, cube, 20) != null;
                if (Got < got + 5) bad += $"{k} parou ({Got - got}); ";
                if (hurts != ((On(9, 7).cause & BeltCare.WrongPart) != 0) || On(9, 7).Refusing != null) bad += $"{k}: causa {On(9, 7).cause}; ";
                if (hurts && BeltRules.Warning(On(9, 7))?.Contains("passam, mas") != true || !hurts && BeltRules.Warning(On(9, 7)) != null) bad += $"{k}: aviso {BeltRules.Warning(On(9, 7))}; ";
            }
            Check(bad == "", "o ferro passa nos sete tipos e o aviso e o gasto a mais só nos fracos. " + bad);
            // O gasto a mais é o mesmo em todos, e quem tem mais resistência deixa de o ter.
            var ratio = new Dictionary<ConveyorKind, float>();
            foreach (var k in new[] { ConveyorKind.Roldanas, ConveyorKind.Malha, ConveyorKind.Laminas })
            {
                G.ChangeBelts(All(), k, null);
                yield return Run(40);
                foreach (var b in All()) (b.wear, b.fault) = (0, 0);
                yield return Run(60);
                ratio[k] = On(9, 7).wear;
            }
            Check(Mathf.Abs(ratio[ConveyorKind.Roldanas] / ratio[ConveyorKind.Laminas] - Balance.RoughWear) < 0.3f && Mathf.Abs(ratio[ConveyorKind.Malha] / ratio[ConveyorKind.Laminas] - Balance.RoughWear) < 0.3f, $"as roldanas e a malha gastam-se {ratio[ConveyorKind.Roldanas] / ratio[ConveyorKind.Laminas]:0.0} vezes mais do que as lâminas, com ferro");
            // Gasto e com o erro por corrigir, avaria também nos outros tipos.
            G.ChangeBelts(All(), ConveyorKind.Malha, null);
            yield return Run(20);
            foreach (var b in All()) (b.wear, b.fault) = (0.7f, Balance.BreakWorn - 0.001f);
            yield return Run(5);
            Check(On(9, 7).broken > 0, "gasta e com peso a mais durante dias, a malha avaria");

            // Vidro em borracha, do forno até à entrega.
            Clear();
            G.Supply(RawKind.Sand);
            while (G.orders.Current.title != "Vidro de janela") G.SkipOrder();
            var oven = G.PlaceMachine(new MachineBlueprint { name = "Forno de placas", steps = { new ToolStep { type = ToolType.Molde, profile = TurnProfile.Bloco, size = new Vector3(1, 0.1f, 1) } } }, C(9, 7), 1);
            G.PlaceBelts(Way(Dock.Out, C(8, 7)), true);
            G.PlaceBelts(Way(C(10, 7), Delivery.In), true);
            G.ChangeBelts(All().Where(b => b.cell.x >= 10).ToList(), ConveyorKind.Borracha, null);
            int right = G.Delivered, wrongs = G.Wrong;
            PartItem hot = null;
            yield return Run(240, () => G.Delivered >= right + 6, () => hot ??= On(11, 7).inside);
            Check(G.Delivered >= right + 6 && G.Wrong == wrongs && hot != null, $"uma linha de vidro em borracha entrega ({G.Delivered - right} certas, {G.Wrong - wrongs} erradas)");
            Check((On(10, 7).cause & BeltCare.WrongPart) != 0 && On(10, 7).Refusing == null && On(10, 7).wear > 0, $"e a borracha gasta-se mais com o calor. {BeltRules.Warning(On(10, 7))}");

            // ---------- Cursor ----------
            Clear();
            G.Supply(RawForm.Cubo);
            G.PlaceBelts(line, true);
            Check(On(5, 7).Pace == 80 && Mathf.Approximately(On(5, 7).Speed, 1.6f) && Balance.PaceWear(80) == 1 && Balance.PaceWear(81) == 2 && Balance.PaceWear(95) == 2 && Balance.PaceWear(96) == 4, "o normal é 80% do máximo, e as zonas mudam aos 80 e aos 95");
            G.PaceBelts(All(), 100);
            Check(Mathf.Approximately(On(5, 7).Speed, 2), "no máximo anda mais 25%");
            G.PaceBelts(All(), 5);
            Check(On(5, 7).Pace == 30, "o cursor não desce dos 30%");
            G.PaceBelts(All(), 40);
            PartItem seen = null;
            yield return Run(60, () => (seen = On(6, 7).inside) != null);
            float took = 0;
            yield return Run(60, () => On(11, 7).inside == seen, () => took += Step);
            Check(Mathf.Abs(took - 5 / 0.8f) < 0.05f, $"a 40% leva o dobro do tempo ({took:0.00} s)");

        }

        /// <summary>Desgaste, resistência, avarias e manutenção.</summary>
        IEnumerator BeltWear()
        {
            G.simSpeed = 0;
            Clear();
            SetMoney(400000);
            List<Belt> All() => G.grid.entities.OfType<Belt>().ToList();
            Belt On(int x, int z) => G.grid[C(x, z)] as Belt;
            var line = Way(Dock.Out, Delivery.In);
            G.Supply(RawForm.Cubo);
            G.PlaceBelts(line, true);
            string wrong;
            int rich, got;
            var wood = PartShape.Raw(RawForm.Cubo);
            void Wear(float w) { foreach (var b in All()) (b.wear, b.fault, b.broken) = (w, 0, 0); }
            G.PaceBelts(All(), 80);
            wrong = "";
            foreach (var (w, speed) in new[] { (0f, 1.6f), (0.34f, 1.6f), (0.36f, 1.44f), (0.64f, 1.44f), (0.66f, 1.2f), (0.89f, 1.2f), (0.91f, 0.8f), (1, 0.8f) })
            {
                Wear(w);
                if (Mathf.Abs(On(5, 7).Speed - speed) > 0.001f) wrong += $"{w}: {On(5, 7).Speed}; ";
            }
            Check(wrong == "", "novo, usado, gasto e muito gasto tiram velocidade. " + wrong);
            float Gain(System.Action set)
            {
                Wear(0);
                set();
                float from = On(6, 7).wear;
                for (int i = 0; i < 300; i++) { G.simSpeed = 1; G.Simulate(0.05f); }
                G.simSpeed = 0;
                return On(6, 7).wear - from;
            }
            yield return Run(40);
            float normal = Gain(() => { }), yellow = Gain(() => G.PaceBelts(All(), 90)), red = Gain(() => G.PaceBelts(All(), 100));
            Check(Mathf.Abs(normal * Accounts.DaySteps / 1500 * Balance.BeltLife - 1) < 0.1f, $"o desgaste normal leva {1 / (normal * Accounts.DaySteps / 1500):0.0} dias");
            Check(Mathf.Abs(yellow / normal - 2) < 0.1f && Mathf.Abs(red / normal - 4) < 0.1f, $"no amarelo gasta {yellow / normal:0.0} vezes e no vermelho {red / normal:0.0}");
            G.PaceBelts(All(), 80);
            rich = G.Money;
            Check(Game.ToughPrice(All(), 1) == All().Count * 3 && G.ToughenBelts(All(), 1) && G.Money == rich - All().Count * 3 && Game.ToughPrice(All(), 2) == All().Count * 6, "a resistência custa 3 € e depois 6 € por célula");
            float second = Gain(() => { });
            G.ToughenBelts(All(), 2);
            float third = Gain(() => { });
            Check(Mathf.Abs(second / normal - 0.75f) < 0.05f && Mathf.Abs(third / normal - 0.5f) < 0.05f, $"e o desgaste desce para {second / normal:0.00} e {third / normal:0.00}");
            Check(!G.ToughenBelts(All(), 1) && On(5, 7).resist == 2 && Mathf.Approximately(Balance.BeltMaxWeight(ConveyorKind.Malha, 2), 45) && BeltRules.Wears(ConveyorKind.Roldanas, 2, PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Alumínio)), 20) == null && BeltRules.Wears(ConveyorKind.Roldanas, 0, PartShape.Raw(new RawKind(RawForm.Cubo, Substance.Alumínio)), 20) != null, "o peso sem gasto a mais sobe com ela, e nunca baixa");
            Check(On(5, 7).Refund == 9, "e o que se pagou é devolvido ao apagar");

            // ---------- Avarias ----------
            Wear(0.7f);
            foreach (var b in All()) b.fault = Balance.BreakWorn * 2;
            yield return Run(5);
            Check(!All().Exists(b => b.broken > 0) && On(5, 7).fault == 0, "sem erros um tapete gasto nunca avaria");
            G.PaceBelts(All(), 100);
            Wear(0.5f);
            foreach (var b in All()) b.fault = 50;
            yield return Run(5);
            Check(!All().Exists(b => b.broken > 0), "um tapete só usado também não");
            Wear(0.7f);
            foreach (var b in All()) b.fault = Balance.BreakWorn - 0.001f;
            yield return Run(5);
            int n = All().Count(b => b.broken > 0);
            Check(n == All().Count && On(5, 7).Speed == 0 && G.care.Since < 0.1f, $"gasto e no vermelho durante dias, avaria ({n})");
            got = Got;
            yield return Run(60);
            Check(Got == got, "avariado não anda");
            G.PlaceBelts(Way(C(4, 12), C(8, 12)), true);
            foreach (var b in All()) if (b.cell.y == 12) (b.pace, b.wear, b.fault) = (100, 0.95f, 50);
            var lone = new PartItem(wood, G.world);
            On(4, 12).Enter(lone, C(4, 12), 1, 0);
            yield return Run(5);
            Check(On(5, 12).broken == 0, "nunca avariam dois ao mesmo tempo");
            yield return Run(Balance.RepairTime);
            Check(On(5, 7).broken == 0 && On(5, 12).broken == 0 && On(5, 7).fault < 1 && Got > got, "repara-se sozinho, e não avaria outro antes de passarem 3 dias");
            G.RemoveThings(All().Where(b => b.cell.y == 12).ToList<Entity>());
            foreach (var b in All()) b.broken = 100;
            G.RepairBelts(new[] { On(6, 7) });
            Check(All().TrueForAll(b => b.broken == 0) && On(5, 7).wear > 0.6f, "ou com um clique, mas continua gasto");
            G.CareBelts();
            Check(All().TrueForAll(b => b.wear == 0), "a manutenção põe tudo como novo");
            Wear(0.4f);
            rich = G.Money;
            Check(G.BuyCare() && !G.BuyCare() && G.Money == rich - 4000, "a manutenção automática custa 4 000 €, uma só vez");
            yield return Run(2);
            Check(All().TrueForAll(b => b.wear < 0.01f), "e trata do desgaste sozinha");
            Wear(0.2f);
            G.Save(true);
            string sheet = Sheet();
            yield return Crash();
            Check(sheet == Sheet() && G.care.Auto && On(5, 7).Pace == 100 && On(5, 7).resist == 2 && Mathf.Abs(On(5, 7).wear - 0.2f) < 0.001f, "tudo isto vai no ficheiro. " + Difference(sheet, Sheet()));
            // Juntar dois tapetes com desgaste diferente e guardar logo, antes de o tempo andar.
            G.PlaceBelts(Way(C(4, 12), C(6, 12)), true);
            G.PlaceBelts(Way(C(8, 12), C(10, 12)), true);
            foreach (var b in All()) if (b.cell.y == 12) b.wear = b.cell.x < 7 ? 0.1f : 0.5f;
            G.PlaceBelts(Way(C(6, 12), C(8, 12)), true);
            G.Save(true);
            sheet = Sheet();
            yield return Crash();
            Check(sheet == Sheet(), "juntar tapetes com desgaste diferente e guardar logo não muda nada ao abrir. " + Difference(sheet, Sheet()));
            G.RemoveThings(All().Where(b => b.cell.y == 12).ToList<Entity>());
            var kept = G.StoreThings(0, All().ToList<Entity>(), null);
            int worth = kept.Value;
            Check(worth == kept.belts.Count * 9 && G.PutLine(kept, 0, kept.HomeSpot, 0) && Mathf.Abs(On(5, 7).wear - 0.2f) < 0.001f && On(5, 7).resist == 2, $"e nas linhas guardadas ({worth} €)");
        }

        /// <summary>Tapetes de 2 e 3 células: custam o que devem, voltam ao que eram, e nenhuma peça se perde nem salta.</summary>
        IEnumerator Wide()
        {
            G.simSpeed = 0;
            Clear();
            SetMoney(400000);
            List<Belt> All() => G.grid.entities.OfType<Belt>().ToList();
            Belt On(int x, int z) => G.grid[C(x, z)] as Belt;
            var line = Way(Dock.Out, Delivery.In);
            G.Supply(RawForm.Cubo);
            G.PlaceBelts(line, true);
            int narrow = All().Count, money = G.Money;
            var middle = All().Where(b => b.cell.x >= 6 && b.cell.x <= 12).ToList();
            string before = string.Join(" ", All().OrderBy(b => b.cell.x).Select(b => b.cell + ":" + b.outs));

            Check(G.WidenBelts(middle, 2, 1) && All().Count == narrow + 7 && G.Money == money - 35 && middle.TrueForAll(b => b.Wide == 2) && On(8, 6)?.Lane == 1, "alarga 7 células para a direita, a 5 € cada");
            Check(On(6, 7).IsSplitter && On(12, 6).outs == 1 << 0 && On(13, 6) == null && On(9, 6).outs == 1 << 1, "a primeira fila espalha e a última junta");
            G.belts.Show(0);
            yield return null;
            int wide = 0, rollers = 0;
            foreach (Transform t in G.world)
            {
                if (t.name == "Cruzamento de rolos") rollers++;
                if (t.name == "Tapete realista" && t.GetComponentsInChildren<MeshRenderer>().Any(r => r.name == "Tela" && r.bounds.size.z > 1.6f && r.bounds.size.z < 2)) wide++;
            }
            Check(wide == 1 && rollers == 4, $"vê-se um tapete largo entre duas junções de rolos ({wide}, {rollers})");
            int got = Got;
            var lanes = new HashSet<int>();
            yield return Run(60, null, () => { foreach (var b in middle[3].row.cells) if (b.inside != null) lanes.Add(b.Lane); });
            Check(Got > got + 8 && lanes.Count == 2, $"as peças andam nas duas faixas e chegam ({Got - got})");

            money = G.Money;
            Check(G.WidenBelts(middle, 3, -1) && All().Count == narrow + 14 && On(8, 6) == null && On(8, 8)?.Lane == 1 && On(8, 9)?.Lane == 2 && G.Money == money - 35, "passa para 3 e para o outro lado");
            got = Got;
            lanes.Clear();
            yield return Run(60, null, () => { foreach (var b in middle[3].row.cells) if (b.inside != null) lanes.Add(b.Lane); });
            Check(Got > got + 8 && lanes.Count == 3, $"e usa as três ({Got - got})");
            G.Save(true);
            string sheet = Sheet();
            yield return Crash();
            Check(sheet == Sheet() && On(8, 9).Wide == 3 && On(8, 9).row != null, "a largura vai no ficheiro. " + Difference(sheet, Sheet()));

            // Uma célula não vive sem as outras da fila.
            int had = G.Money, refund = On(9, 7).row.cells.Sum(b => b.Refund);
            G.RemoveEntity(On(9, 8));
            Check(On(9, 7) == null && On(9, 9) == null && G.Money == had + refund, "apagar uma faixa apaga a fila toda");
            G.PlaceBelts(Way(C(8, 7), C(10, 7)), true);
            middle = All().Where(b => b.cell.x >= 6 && b.cell.x <= 12 && b.cell.y == 7).ToList();
            Check(G.WidenBelts(middle, 1, 1) && All().Count == narrow && All().TrueForAll(b => b.Wide == 1), $"e volta a 1 célula ({All().Count} de {narrow})");
            Check(before == string.Join(" ", All().OrderBy(b => b.cell.x).Select(b => b.cell + ":" + b.outs)), "igual ao que era");

            // Sem lugar não se alarga, e não muda nada.
            G.PlaceBelts(new[] { C(9, 8) }, true);
            had = G.Money;
            Check(!G.WidenBelts(middle, 2, -1) && G.Money == had && All().TrueForAll(b => b.Wide == 1) && G.WidenBelts(middle, 2, 1), "com uma célula ocupada não alarga para esse lado, mas alarga para o outro");
            Clear();

            // Curvas seguidas demasiado juntas.
            G.PlaceBelts(Way(C(5, 9), C(10, 9), C(10, 7), C(5, 7)), true);
            Check(!G.WidenBelts(All(), 3, 1) && All().TrueForAll(b => b.Wide == 1) && G.WidenBelts(All(), 3, -1), "uma volta apertada alarga por fora, mas não por dentro");
            Clear();

            // Duas linhas a encher um tapete largo, e duas a sair dele.
            G.Supply(RawForm.Cubo);
            G.PlaceBelts(Way(Dock.Out, C(6, 7)), true);
            G.PlaceBelts(Way(C(6, 7), C(12, 7)), true);
            G.PlaceBelts(Way(C(12, 7), Delivery.In), true);
            G.WidenBelts(All().Where(b => b.cell.x >= 7 && b.cell.x <= 11).ToList(), 2, 1);
            G.PlaceBelts(Way(C(11, 6), C(14, 6)), true);
            Check(On(11, 6).outs == 1 << 1 && On(11, 7).outs == 1 << 1, "com saída nas duas faixas, cada uma segue a sua");
            yield return Run(30);
            Check(On(14, 6).occupant != null, "e as peças vão pelas duas");
        }

        IEnumerator WideCurves()
        {
            G.simSpeed = 0;
            Clear();
            SetMoney(400000);
            List<Belt> All() => G.grid.entities.OfType<Belt>().ToList();
            Belt On(int x, int z) => G.grid[C(x, z)] as Belt;
            var line = Way(Dock.Out, Delivery.In);
            int got;
            G.ResizeWarehouse(34, 34);
            // Com curvas, para dentro e para fora, com tudo o que entra a sair.
            var path = Way(Dock.Out, C(6, 7), C(6, 12), C(12, 12), C(12, 3), C(17, 3), C(17, 7), Delivery.In);
            foreach (var (w, side) in new[] { (2, 1), (2, -1), (3, 1), (3, -1) })
            {
                G.Supply(RawForm.Cubo);
                G.PlaceBelts(path, true);
                int count = All().Count;
                bool done = G.WidenBelts(All().Where(b => b.cell.x > 3 && b.cell.x < 17).ToList(), w, side);
                string say = $"{w} células para a {(side > 0 ? "direita" : "esquerda")}";
                Check(done && All().Count(b => b.bend != null) > 0, $"com curvas, {say}: mais {All().Count - count} células");
                G.belts.Show(0);
                got = Got;
                int most = 0;
                yield return Run(120, null, () => most = Mathf.Max(most, G.belts.Count));
                Check(Got > got + 25, $"{say}: chegaram {Got - got}, com {most} a andar");
                foreach (var b in All()) if (b.bend != null && b.inside != null)
                {
                    var p = b.inside.t.position - b.row.mid;
                    if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > w / 2f + 0.01f) { Check(false, $"uma peça saiu do canto {b.cell}: {p}"); break; }
                }
                // Só o bocado largo: o resto faz a linha comprida de mais para rodar.
                List<Entity> Broad() => All().Where(b => b.lanes != 0).ToList<Entity>();
                var kept = G.StoreThings(0, Broad(), null);
                string shape = string.Join("|", kept.belts.Select(b => b.cell + ":" + b.outs + ":" + b.lanes));
                // Dá uma volta inteira, um quarto de cada vez: tem de ficar na mesma.
                for (int i = 0; i < 4 && kept != null; i++)
                {
                    if (!G.PutLine(kept, 0, C(18, 22), 1)) { var at = new List<(Vector2Int cell, bool ok, int way)>(); G.lines.Fits(kept, 0, C(18, 22), 1, at); Check(false, $"não coube rodada ({i}): " + string.Join(" ", at.Where(c => !c.ok).Select(c => c.cell + "=" + G.grid[c.cell]?.GetType().Name).Take(6)) + $" {FactoryGrid.Bounds(0)}"); break; }
                    int still = All().Count(b => b.Wide == w);
                    if (still != kept.belts.Count(b => b.lanes != 0)) { Check(false, $"rodada perdeu largura: {still}"); break; }
                    kept = G.StoreThings(0, Broad(), null);
                }
                int same = kept.belts.Count(b => shape.Contains(b.cell + ":") && shape.Contains(":" + b.lanes));
                Check(kept.belts.Count(b => b.lanes != 0) == shape.Split('|').Count(t => !t.EndsWith(":0")) && same == kept.belts.Count, $"{say}: roda inteiro sem se desfazer");
                G.SellLine(kept);
                Clear();
            }

        }

        IEnumerator WideChance()
        {
            G.simSpeed = 0;
            Clear();
            SetMoney(400000);
            List<Belt> All() => G.grid.entities.OfType<Belt>().ToList();
            Belt On(int x, int z) => G.grid[C(x, z)] as Belt;
            var line = Way(Dock.Out, Delivery.In);
            int had;
            // Ao acaso: alargar, estreitar, apagar, mudar de tipo. Nunca fica nada partido.
            var dice = new System.Random(7);
            string broken = "";
            SetMoney(400000);
            for (int i = 0; i < 500 && broken == ""; i++)
            {
                var some = All();
                int x = dice.Next(2, 20), z = dice.Next(1, 14), x2 = dice.Next(2, 20), z2 = dice.Next(1, 14);
                int what = dice.Next(6);
                if (what < 2 || some.Count < 10) { G.build.Kind = (ConveyorKind)dice.Next(7); G.build.BeltWide = dice.Next(1, 4); G.build.BeltSide = dice.Next(2) * 2 - 1; G.PlaceBelts(Way(C(x, z), C(x2, z), C(x2, z2)), false); }
                else if (what == 2) G.RemoveEntity(some[dice.Next(some.Count)]);
                else if (what == 3) { G.build.SelectLine(some[dice.Next(some.Count)]); G.WidenBelts(G.build.Selected.OfType<Belt>().ToList(), dice.Next(1, 4), dice.Next(2) * 2 - 1); }
                else if (what == 4) G.ChangeBelts(new[] { some[dice.Next(some.Count)] }, (ConveyorKind)dice.Next(7), (CornerKind)dice.Next(3), dice.Next(3));
                else G.PaceBelts(new[] { some[dice.Next(some.Count)] }, dice.Next(30, 101));
                G.belts.Show(0);
                some = All();
                foreach (var b in some)
                {
                    if (b.lanes != 0 && (b.row == null || b.row.cells.Count(c => c.Lane == b.Lane) == 0 || b.row.cells.Exists(c => c.removed || c.Wide != b.Wide))) broken = $"fila partida em {b.cell}";
                    if (b.row != null && b.row.next != null && b.row.next.prev != b.row) broken = $"filas desligadas em {b.cell}";
                }
                if (G.belts.Runs.Pieces.Sum(p => p.Count) != some.Count) broken = $"{G.belts.Runs.Pieces.Sum(p => p.Count)} células em tapetes inteiros, de {some.Count}";
                if (some.Count > 170) Clear();
                if (broken != "") broken += $" na mudança {i} ({what})";
                if (i % 20 == 19) yield return null;
            }
            Check(broken == "", "500 mudanças ao acaso sem nada partido. " + broken);
            had = G.Money + All().Sum(b => b.Refund);
            Clear();
            Check(G.Money == had, "e o dinheiro bate certo no fim");
            (G.build.Kind, G.build.BeltWide, G.build.BeltSide) = (default, 1, 1);
        }
    }
}
