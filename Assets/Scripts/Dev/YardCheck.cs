using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Regras do pátio: -ensaio-jogo -parte patio.</summary>
    public sealed partial class GameCheck
    {
        static Shelf Rack(RawKind k) => G.warehouse.FindSpot(out var at, out int rot) ? G.PlaceShelf(k, at, rot) : null;
        static int Loads => G.warehouse.yard.Landings().Count;
        static int OnForks(RawKind k) => G.warehouse.trucks.Count(f => f.Load != null && f.Load.kind == k);
        void Drop(int bay, RawKind k, int paid = 40) => Check(G.warehouse.yard.Land(bay, k, 6, paid), $"põe-se uma carga no lugar {bay}");
        static int BayOf(RawKind k) => G.warehouse.yard.Landings().Find(l => l.load.kind == k).bay;

        IEnumerator YardRules()
        {
            G.simSpeed = 0;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            var w = G.warehouse;
            var a = G.accounts;
            RawKind cube = RawForm.Cubo, iron = new RawKind(RawForm.Cubo, Substance.Ferro), bar = new RawKind(RawForm.Barra, Substance.Ferro);
            while (G.orders.Current == G.orders.simple) G.SkipOrder();

            // Só com estante e com lugar.
            SetMoney(100000);
            Check(G.RefuseRaw(iron, 6) == $"Falta uma estante de {RawLoad.Name(iron)}." && !G.OrderRaw(iron, 6) && G.Money == 100000 && w.Outside(iron) == 0, "sem estante não se encomenda: " + G.RefuseRaw(iron, 6));
            var one = Rack(iron);
            Rack(bar);
            Check(one != null && w.yard.Spare == 8, "com a estante, o pátio tem 8 lugares");
            Check(G.OrderRaw(iron, 36) && w.yard.Spare == 2, "6 cargas a caminho já contam");
            int cash = G.Money;
            Check(!G.OrderRaw(bar, 18) && G.Money == cash && G.RefuseRaw(bar, 18).Contains("mais 2 cargas"), "para 3 não há lugar: " + G.RefuseRaw(bar, 18));
            Check(G.OrderRaw(bar, 12) && w.yard.Spare == 0 && !G.OrderRaw(bar, 6), "cabem 2, e fica cheio: " + G.RefuseRaw(bar, 6));

            // A estante de ferro não chega para tudo: o que sobra fica no pátio e pode devolver-se.
            foreach (var s in w.shelves.Where(s => s.kind == bar).ToList()) G.RemoveEntity(s);
            int most = 0;
            yield return Run(400, () => w.yard.Coming == 0 && !w.yard.Busy && w.trucks.TrueForAll(f => f.Load == null && !f.InYard) && w.Stored(iron) == Shelf.Capacity, () => most = Mathf.Max(most, Loads));
            int left = Mathf.Max(0, 36 - Shelf.Capacity) / 6;
            Debug.Log($"[Jogo] estante leva {Shelf.Capacity}, ficaram {w.Outside(iron)} cubos e {w.Outside(bar)} barras, no máximo {most} cargas no pátio");
            Check(w.Stored(iron) == Mathf.Min(36, Shelf.Capacity) && w.Outside(iron) == left * 6 && w.Outside(bar) == 12 && most <= 8, "arruma-se o que cabe e o resto espera no pátio");
            Check(w.yard.Spare == 8 - left - 2 && w.yard.Free == w.yard.Spare, "os lugares livres batem certo");
            var bars = w.yard.Landings().Where(l => l.load.kind == bar).ToList();
            Check(bars.Sum(l => l.load.paid) == Balance.RawTotal(bar, 12), "cada carga sabe o que custou");
            cash = G.Money;
            int spent = a.Today.material;
            int back = Game.ReturnOf(bars[0].load), was = Loads;
            Check(back == bars[0].load.paid / 2 && back > 0 && G.ReturnRaw(bars[0].bay) && G.Money == cash + back && a.Today.material == spent - back && Loads == was - 1 && w.yard.Open(bars[0].bay), $"devolve-se por metade: {bars[0].load.paid} € → {back} €");
            Check(!G.ReturnRaw(bars[0].bay) && G.Money == cash + back, "e só uma vez");

            // Guardar com cargas pagas no pátio e num camião.
            G.Save(true);
            int worth = bars[1].load.paid;
            string sheet = Sheet();
            yield return Crash();
            w = G.warehouse;
            a = G.accounts;
            Check(Sheet() == sheet && w.yard.LoadAt(BayOf(bar))?.paid == worth, "o que se pagou fica guardado. " + Difference(sheet, Sheet()));
            string text = File.ReadAllText(MainFile);

            // Com a da frente sem estante, a de trás passa: há lugar para a desviar.
            foreach (var (bay, _) in w.yard.Landings()) G.ReturnRaw(bay);
            foreach (var s in w.shelves.ToList()) G.RemoveEntity(s);
            for (int i = 0; i < 3; i++) { Drop(i, iron); Drop(i + 4, bar); }
            yield return Run(30);
            Check(w.Homeless != null && Loads == 6, "sem estantes nada se mexe");
            Rack(iron);
            bool held = false;
            yield return Run(300, () => w.Stored(iron) == 18, () =>
            {
                if (held || !w.trucks.Exists(f => f.InYard) || !w.yard.Held(4) || w.yard.LoadAt(4) == null) return;
                held = true;
                int had = G.Money;
                Check(!G.ReturnRaw(4) && G.Money == had && w.yard.LoadAt(4) != null, "uma carga que a empilhadora já vem buscar não se devolve");
            });
            yield return Run(20);
            Check(held && w.Stored(iron) == 18 && w.Outside(bar) == 18 && OnForks(bar) == 0, $"as de trás passam ({w.Stored(iron)} arrumadas, {w.Outside(bar)} das outras no pátio)");
            Check(w.yard.Landings().TrueForAll(l => l.load.paid == 40) && w.yard.Free == 5 && w.trucks.TrueForAll(f => f.Lost == 0), "as desviadas continuam a valer o mesmo, e nenhum lugar fica preso");

            // Pátio cheio, sem lugar para desviar: avisa, e basta devolver uma.
            foreach (var (bay, _) in w.yard.Landings()) G.ReturnRaw(bay);
            foreach (var s in w.shelves.ToList()) G.RemoveEntity(s);
            for (int i = 0; i < 4; i++) { Drop(i, iron); Drop(i + 4, bar); }
            Rack(iron);
            Rack(iron);
            yield return Run(30);
            Check(w.Jam() == (bar, iron) && w.Stored(iron) == 0 && Loads == 8, "com o pátio cheio fica presa, e o jogo diz porquê: " + G.hud.Jammed());
            G.ReturnRaw(7);
            yield return Run(400, () => w.Stored(iron) == 24);
            yield return Run(20);
            Check(w.Stored(iron) == 24 && w.Outside(bar) == 18 && w.Jam() == null, "devolvida uma, saem as outras todas");

            // Recomeçar a meio de um desvio não perde a carga.
            foreach (var (bay, _) in w.yard.Landings()) G.ReturnRaw(bay);
            foreach (var s in w.shelves.ToList()) G.RemoveEntity(s);
            Drop(0, iron);
            Drop(4, bar);
            Rack(iron);
            yield return Run(100, () => OnForks(bar) == 1);
            bool mid = OnForks(bar) == 1;
            string half = Sheet();
            G.Save(true);
            foreach (var f in w.trucks) f.Restart();
            for (int i = 0; i < Yard.Bays; i++) if (w.yard.Held(i)) w.yard.Hold(i, false);
            yield return Run(150, () => w.Stored(iron) == 6 && w.Outside(bar) == 6);
            Check(mid && w.Stored(iron) == 6 && w.Outside(bar) == 6, "recomeçar com uma carga a ser desviada não a perde");
            yield return Crash();
            w = G.warehouse;
            Check(Sheet() == half || Difference(half, Sheet()) == "", "e guardar a meio também não. " + Difference(half, Sheet()));
            yield return Run(200, () => w.Stored(iron) == 6 && w.Outside(bar) == 6);
            Check(w.Stored(iron) == 6 && w.Outside(bar) == 6 && w.yard.LoadAt(BayOf(bar)).paid == 40, "ao abrir, acaba o que faltava");

            // Uma fábrica antiga, sem o que se pagou, com cargas a mais e sem estantes.
            foreach (var (bay, _) in w.yard.Landings()) G.ReturnRaw(bay);
            foreach (var s in w.shelves.ToList()) G.RemoveEntity(s);
            for (int i = 0; i < 8; i++) Drop(i, i < 4 ? iron : bar);
            w.Order(iron, 24);
            G.Save(true);
            while (G.orders.Current == G.orders.simple) G.SkipOrder();
            string now = File.ReadAllText(MainFile);
            string old = System.Text.RegularExpressions.Regex.Replace(now, "(\"bay\": ?-?\\d+),\\s*\"paid\": ?\\d+", "$1");
            File.WriteAllText(MainFile, old);
            yield return Crash();
            w = G.warehouse;
            Check(old != now && Aside("incompleta") == 0 && Loads == 8 && w.yard.Spare == -4 && G.RefuseRaw(iron, 6) != null, $"uma fábrica antiga abre com as cargas a mais ({Loads} no pátio, {w.yard.Coming} camiões)");
            cash = G.Money;
            Check(G.ReturnRaw(4) && G.Money == cash, "o que veio de antes devolve-se, mas não dá dinheiro");
            foreach (var (bay, _) in w.yard.Landings()) G.ReturnRaw(bay);
            yield return Run(120, () => Loads == 4);
            Check(Loads == 4 && w.yard.Spare == 4, "e o que vinha a caminho chega");

            // Em dívida, com o pátio cheio de cargas sem estante: há sempre saída.
            foreach (var (bay, _) in w.yard.Landings()) G.ReturnRaw(bay);
            for (int i = 0; i < 8; i++) Drop(i, bar);
            SetMoney(1500);
            G.BuildExample();
            foreach (var s in w.shelves.Where(s => s.kind == cube).ToList()) G.RemoveEntity(s);
            SetMoney(-500);
            G.TakeSimpleOrder();
            G.included = 0;
            yield return Run(30);
            Check(Loads == 8 && w.Outside(cube) >= 24 && G.included == 24, "a encomenda simples fica à espera, com o pátio cheio");
            foreach (var (bay, _) in w.yard.Landings()) G.ReturnRaw(bay);
            Check(G.Money == -500 + 8 * 20, "devolver abate à dívida");
            Check(Rack(cube) != null, "a estante põe-se em dívida");
            int got = Got, debt = G.Money, closed = G.accounts.Past.Count;
            yield return Run(260, () => Got >= got + 45);
            Check(Got >= got + 45 && G.Wrong == 0 && G.Money + G.accounts.Past.Skip(closed).Sum(d => d.Bills) > debt, $"e a linha de exemplo volta a trabalhar: {Got - got} peças, {G.Wrong} erradas, de {debt} € para {G.Money} € com {G.accounts.Past.Count - closed} dias de contas pagas");

            // Devolver os cubos que vieram de graça não dá dinheiro nem deixa a encomenda sem material.
            G.RemoveEntity(w.shelves.First(s => s.kind == cube));
            yield return Run(200, () => w.yard.Landings().Exists(l => l.load.kind == cube && !w.yard.Held(l.bay)));
            (cash, was) = (G.Money, G.included);
            int which = BayOf(cube), n = w.yard.LoadAt(which)?.count ?? 0;
            Check(G.ReturnRaw(which) && G.Money == cash && G.included == Mathf.Max(0, was - n), "os cubos de graça devolvem-se sem dinheiro, e podem voltar a vir");
            Check(text.Contains("\"paid\""), "o ficheiro leva o que se pagou");
        }
    }
}
