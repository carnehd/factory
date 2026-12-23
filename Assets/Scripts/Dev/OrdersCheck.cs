using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Os cinco primeiros pedidos e a saída que aceita peças de pedidos anteriores: -ensaio-jogo -parte pedidos.</summary>
    public sealed partial class GameCheck
    {
        static readonly string[] First = { "Meio bloco", "Rampa", "Disco", "Bloco furado", "Bola" };

        IEnumerator Orders()
        {
            G.simSpeed = 0;
            var book = G.orders;
            var five = new List<Order> { book.Current };
            five.AddRange(book.Upcoming.Take(5));
            Check(First.SequenceEqual(five.Take(5).Select(o => o.title)) && five[5].title == "Vidro de janela", "os cinco primeiros são estes, e depois segue a ordem antiga: " + string.Join(", ", five.Select(o => o.title)));
            Check(five.Take(5).All(o => o.raw.substance == Substance.Madeira && o.target.substance == Substance.Madeira && o.paint < 0 && o.join == null), "todos de madeira e sem pintura");

            Check(book.Find(Lantern.Title) == null, "o lampião não existe num jogo normal");

            // Uma fábrica nova, com o dinheiro com que se começa e o material pago, faz os cinco.
            Check(G.Money == Game.StartMoney, $"começa com {G.Money} €");
            int low = G.Money;
            var steps = new Dictionary<string, ToolStep>
            {
                ["Rampa"] = new ToolStep { type = ToolType.Lamina, tilt = 45 }, ["Disco"] = new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.2f, 0.5f) },
                ["Bloco furado"] = new ToolStep { type = ToolType.Broca, diameter = 0.4f }, ["Bola"] = new ToolStep { type = ToolType.Torno, profile = TurnProfile.Esfera }
            };
            G.BuildExample();
            string story = "";
            int wrong = G.Wrong;
            foreach (var title in First)
            {
                var o = book.Current;
                if (o.title != title) { story += $"esperava {title} e veio {o.title}; "; break; }
                if (steps.TryGetValue(title, out var step))
                {
                    if (G.grid[C(9, 7)] is Machine m) G.RemoveEntity(m);
                    var made = G.PlaceMachine(new MachineBlueprint { name = title, steps = { step } }, C(9, 7), 1);
                    if (made == null || made.bp.steps.Count != 1) { story += title + ": a máquina não ficou; "; break; }
                    if (!G.warehouse.HasShelf(o.raw)) { G.warehouse.FindSpot(out var at, out int rot); G.PlaceShelf(o.raw, at, rot); }
                    G.SetRaw(o.raw);
                }
                yield return Run(400, () => book.Current != o, () =>
                {
                    low = Mathf.Min(low, G.Money);
                    if (G.warehouse.Have(o.raw) < 6) G.OrderRaw(o.raw, 6);
                });
                if (book.Current == o) { story += $"{title}: só {o.delivered} de {o.quantity}; "; break; }
                story += $"{title} {G.Money} €, ";
            }
            Debug.Log($"[Jogo] cinco pedidos: {story}mínimo {low} €, {G.Wrong - wrong} erradas");
            Check(book.done.Count == 5 && low > 0 && book.Current.title == "Vidro de janela", $"uma fábrica nova paga e faz os cinco, cada um com uma operação (nunca desceu de {low} €)");

            // Peças de pedidos anteriores.
            wrong = G.Wrong;
            var last = five[4];
            var glass = book.Current;
            int money = G.Money, right = G.Delivered, sold = G.accounts.Today.right;
            G.Deliver(five[1].target);
            Check(G.Money == money + 31 && five[1].PastPrice == 31 && G.Wrong == wrong && G.Delivered == right + 1 && glass.delivered == 0 && book.Current == glass && G.accounts.Today.right == sold + 1, $"uma rampa já entregue vende-se a 70% ({G.Money - money} €) e não conta para o pedido atual nem como errada");
            Check(five.Take(5).All(o => book.PastFor(o.target) == o), "cada peça é reconhecida pelo pedido dela");
            money = G.Money;
            G.Deliver(glass.target);
            Check(G.Money == money + glass.price && glass.delivered == 1, "a peça do pedido atual paga o preço inteiro");
            money = G.Money;
            foreach (var p in new[] { PartShape.Raw(RawForm.Cubo), book.Find("Copo").target, book.Find("Cunha de ferro").target }) G.Deliver(p);
            Check(G.Wrong == wrong + 3 && G.Money == money + 3 * Game.ScrapPrice, "um cubo por fazer, um pedido que ainda não veio e outro material vão para a sucata");
            // Quando uma peça serve aos dois, conta para o atual.
            book.Bring("Bola vermelha");
            var red = book.Current;
            G.Deliver(red.target);
            Check(red.delivered == 1, "a bola vermelha conta para o pedido dela");
            money = G.Money;
            G.Deliver(last.target);
            Check(red.delivered == 1 && G.Money == money + last.PastPrice, "e uma bola por pintar vende-se como a do pedido anterior");

            // A encomenda simples é igual ao meio bloco: o material que traz não pode render mais.
            var half = five[0];
            while (book.Current == book.simple) G.SkipOrder();
            G.freeHalves = G.included = 0;
            G.TakeSimpleOrder();
            G.Simulate(Step);
            yield return Run(1);
            int gift = G.included;
            Check(gift > 0 && G.freeHalves == 2 * gift, $"a encomenda simples traz {gift} cubos, que dão {G.freeHalves} metades");
            G.SkipOrder();
            money = G.Money;
            int n = G.freeHalves;
            for (int i = 0; i < n; i++) G.Deliver(half.target);
            Check(G.Money == money + n * Balance.SimplePrice && G.freeHalves == 0 && G.included == 0, $"largá-la não ajuda: as {n} metades desse material vendem-se a {Balance.SimplePrice} €");
            money = G.Money;
            G.Deliver(half.target);
            Check(G.Money == money + 21, "e as seguintes, de material pago, a 21 €");
            G.TakeSimpleOrder();
            money = G.Money;
            G.Deliver(half.target);
            Check(G.Money == money + Balance.SimplePrice, "enquanto se faz a encomenda simples, é o preço dela que conta");
            G.SkipOrder();

            // Muitas peças especiais: só valem as últimas 20, antes e depois de guardar.
            while (book.Current.special == 0) { var o = book.Current; while (book.Current == o) G.Deliver(o.target); }
            while (book.done.Count(o => o.special > 0) < 30) G.Deliver(book.Current.target);
            var all = book.Past();
            Check(all.Count(o => o.special > 0) == 20 && all.Count(o => o.special == 0) == book.done.Count(o => o.special == 0), $"aceita todos os pedidos fixos e as 20 últimas especiais ({all.Count})");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var odd = Processor.Apply(PartShape.Raw(RawForm.Cubo), new ToolStep { type = ToolType.Lamina, tilt = 20, pos = new Vector3(0.5f, 0.6f, 0.5f) }).main;
            watch.Restart();
            book.PastFor(odd);
            double once = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            for (int i = 0; i < 100; i++) book.PastFor(odd);
            Debug.Log($"[Jogo] comparar com {all.Count} pedidos: {once:0.00} ms a primeira peça, {watch.Elapsed.TotalMilliseconds / 100:0.0000} ms as iguais");
            Check(once < 60, "e a comparação não faz o jogo parar");
            string names = string.Join("|", all.Select(o => o.title));
            G.Save(true);
            string sheet = Sheet();
            yield return Crash();
            book = G.orders;
            Check(sheet == Sheet() && names == string.Join("|", book.Past().Select(o => o.title)), "a lista é a mesma depois de guardar e abrir. " + Difference(sheet, Sheet()));

            // Um jogo já começado, de antes destes pedidos.
            var old = G;
            G.NewFactory();
            yield return Opened(old);
            G.simSpeed = 0;
            book = G.orders;
            foreach (var t in new[] { "Meio bloco", "Vidro de janela" }) { book.Bring(t); var o = book.Current; while (book.Current == o) G.Deliver(o.target); }
            book.Bring("Cunha de ferro");
            G.Deliver(book.Current.target);
            G.Deliver(book.Current.target);
            G.Save(true);
            var d = JsonUtility.FromJson<FactoryData>(File.ReadAllText(MainFile));
            var fresh = new[] { "Disco", "Bola" };
            d.known.RemoveAll(fresh.Contains);
            d.orders.RemoveAll(o => fresh.Contains(o.title));
            string queue = string.Join("|", d.orders.Select(o => o.title));
            File.WriteAllText(MainFile, JsonUtility.ToJson(d));
            yield return Crash();
            book = G.orders;
            Check(book.Current.title == "Cunha de ferro" && book.Current.delivered == 2 && string.Join("|", book.done.Select(o => o.title)) == "Meio bloco|Vidro de janela", "um jogo já começado mantém o pedido atual e os cumpridos");
            Check(string.Join("|", book.Upcoming.Select(o => o.title)) == queue + "|Disco|Bola", "mantém a fila, e os dois novos ficam no fim");
        }
    }
}
