using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>Aumentar a zona das estantes: -ensaio-jogo -parte armazem.</summary>
    public sealed partial class GameCheck
    {
        static string StoreShape() => string.Join(" ", FactoryGrid.Annex.OrderBy(c => c.y).ThenBy(c => c.x));

        /// <summary>O que está montado, sem contar a zona das estantes.</summary>
        static string Built0() { var d = FactoryData.From(G); d.store.Clear(); d.money = 0; d.accounts = null; return JsonUtility.ToJson(d, true); }

        /// <summary>O primeiro sítio deste retângulo onde cabe uma estante, inteira e com a frente lá dentro.</summary>
        static Shelf ShelfIn(RectInt r, RawKind kind)
        {
            foreach (var c in r.allPositionsWithin)
                for (int rot = 0; rot < 4; rot++)
                    if (Shelf.Footprint(c, rot).TrueForAll(r.Contains) && Shelf.Aisle(c, rot).TrueForAll(r.Contains) && G.warehouse.Refuse(c, rot) == null) return G.PlaceShelf(kind, c, rot);
            return null;
        }

        IEnumerator StoreSpace()
        {
            var w = G.warehouse;
            RawKind cube = RawForm.Cubo, iron = new RawKind(RawForm.Barra, Substance.Ferro);
            G.BuildExample();
            yield return Run(60);
            int north = FactoryGrid.StoreNorth;
            RectInt west = R(-24, -3, 10, 16), back = R(-14, north + 1, 13, 8);

            // Onde se pode.
            Check(Land.BuyStore(R(-12, 0, 4, 4)).no != null && Land.BuyStore(R(-30, 0, 6, 6)).no != null && Land.BuyStore(R(-15, 0, 1, 2)).no != null, "só conta o que é novo e encosta às estantes em 3 células");
            Check(Land.BuyStore(R(-16, -8, 8, 5)).no != null && Land.BuyStore(R(-4, 8, 10, 10)).no != null && Land.BuyStore(R(-4, north + 1, 8, 4)).no != null, "não vai para cima do pátio nem da fábrica");
            Check(Land.Buy(0, R(-5, 2, 8, 4)).no.Contains("Estantes"), "com a ferramenta virada para a fábrica, diz como se aumentam as estantes");
            var o = Land.BuyStore(west);
            int due = Balance.Space(0, FactoryGrid.Count(0), 160);
            Check(o.no == null && o.cells.Count == 160 && o.price == due, $"para a esquerda, 160 células custam o mesmo que na fábrica ({o.price} €)");
            SetMoney(100);
            Check(!G.BuyStore(west) && G.Money == 100 && FactoryGrid.Annex.Count == 0, "sem dinheiro não aumenta");

            SetMoney(900000);
            double rent = G.accounts.Now().rent;
            string was = Built0();
            int things = G.grid.entities.Count;
            Check(G.BuyStore(west) && G.Money == 900000 - due && FactoryGrid.InStore(C(-24, -3)) && FactoryGrid.Indoor(C(-25, 0)) && !FactoryGrid.Indoor(C(-26, 0)), "paga-se uma vez e a zona cresce para a esquerda");
            Check(G.grid.entities.Count == things && Built0() == was, "nada do que está montado sai do sítio. " + Difference(was, Built0()));
            Check(Mathf.Approximately((float)(G.accounts.Now().rent - rent), 160 * (float)Balance.CellRent), "e conta para a renda");
            Check(Land.Buy(0, R(FactoryGrid.Width, 0, 1, 3)).price == Balance.Space(0, FactoryGrid.Count(0) + 160, 3), "a célula seguinte da fábrica também fica mais cara");
            Covers("estantes para a esquerda");
            Check(G.BuyStore(back) && FactoryGrid.Indoor(C(-8, north + 9)) && !FactoryGrid.Indoor(C(-8, north + 10)), "e para o fundo");
            Covers("estantes para o fundo");
            Check(Land.Buy(0, R(0, 10, 16, 12)).no == null && Land.Buy(0, R(-1, 10, 16, 12)).no != null && Land.Buy(0, R(-30, 4, 6, 6)).no != null, "a fábrica continua a crescer ao lado, sem entrar pelas estantes");
            yield return null;
            Check(G.world.GetComponentsInChildren<Renderer>().Any(r => r.name.StartsWith("Parede") && r.bounds.min.x < -24) || G.world.GetComponentsInChildren<Renderer>().Any(r => r.bounds.size.y > 3 && r.bounds.min.x < -25 && r.bounds.min.x > -26.5f), "a parede da esquerda vai para o sítio novo");

            // Estantes na parte nova, e o material a ir e a vir.
            foreach (var s in w.shelves.ToArray()) { while (s.Full() >= 0) s.Take(s.Full()).Destroy(); G.RemoveEntity(s); }
            var one = ShelfIn(west, cube);
            var two = ShelfIn(back, iron);
            Check(one != null && two != null, "cabem estantes nas duas partes novas");
            if (one == null || two == null) yield break;
            w.Order(cube, 24);
            w.Order(iron, 12);
            int fed = w.Fed, got = Got;
            yield return Run(500, () => one.Count + (w.Fed - fed) * 6 >= 24 && two.Count >= 12);
            Check(one.Count + (w.Fed - fed) * 6 >= 24 && two.Count >= 12, $"as empilhadoras arrumam lá o que vem do pátio ({one.Count} cubos, {two.Count} barras, {w.Fed - fed} abastecidas)");
            yield return Run(200, () => w.Fed >= fed + 2 && Got >= got + 6);
            Check(w.Fed >= fed + 2 && Got >= got + 6, $"e levam de lá para a linha ({w.Fed - fed} cargas, {Got - got} peças)");

            // Um trajeto que passa pela parte nova.
            var stand = Shelf.Stand(one.origin, one.rot);
            G.PaintTrack(0, Way(G.dock.Stand, C(stand.x, G.dock.Stand.y), stand).ToList(), false);
            Check(w.trucks[0].track.Has(stand) && w.trucks[0].track.Any, "o trajeto desenha-se na parte nova");
            w.Endless = true;
            one.Add(18);
            fed = w.trucks[0].Fed;
            yield return Run(200, () => w.trucks[0].Fed >= fed + 2);
            Check(w.trucks[0].Fed >= fed + 2, $"e a empilhadora trabalha por ele ({w.trucks[0].Fed - fed})");
            w.Endless = false;
            G.ClearTrack(0);

            // Com muitas.
            for (int type = Forklift.Small; w.trucks.Count < 8; type++) G.AddForklift(type);
            w.Order(cube, 12);
            float close = 0;
            yield return Run(150, null, () => { for (int i = 0; i < 8; i++) for (int j = 0; j < i; j++) if ((w.trucks[i].Position - w.trucks[j].Position).sqrMagnitude < 1.2f) close += Step; });
            Check(close < 10 && w.trucks.TrueForAll(f => f.Lost == 0), $"oito andam lá sem se perderem ({close:0.0} s em cima umas das outras)");

            // Conduzir à mão até lá.
            var truck = w.trucks.Find(f => f.Drivable);
            G.DriveForklift(truck);
            yield return null;
            var yard = G.SeatFloor.yard;
            Check(yard.room.Contains(new Vector2(-24, 5)) && yard.room.Contains(new Vector2(-8, north + 8)), "a conduzir pode-se ir às duas partes novas");
            bool Wall(float x, float z) => yard.walls.Exists(s => Mathf.Abs(s.c.x - x) < 0.2f && Mathf.Abs(s.c.y - z) < 0.2f);
            Check(!Wall(-14.5f, 5) && !Wall(-8, north + 0.5f) && Wall(-24.58f, 5) && Wall(-8, north + 8.58f), "sem parede pelo meio, e com ela no fim");
            G.LeaveForklift();

            // Tirar.
            var cut = R(one.origin.x - 1, one.origin.y - 1, 3, 3);
            Check(!G.GiveStore(cut), "não se tira espaço com uma estante em cima");
            Check(Land.GiveStoreBack(w, R(-14, 0, 5, 5)).no != null, "nem o armazém com que se começa");
            yield return Run(60);

            // Guardar e abrir.
            string shape = StoreShape(), before = Sheet();
            int cash = G.Money;
            G.Save(true);
            yield return Crash();
            w = G.warehouse;
            Check(StoreShape() == shape && FactoryGrid.Annex.Count == 160 + 104, "a zona das estantes fica guardada");
            Check(before == Sheet() && G.Money == cash && w.shelves.Count == 2, "com as estantes e o material onde estavam. " + Difference(before, Sheet()));
            Covers("depois de abrir");

            // Depois de vazia, devolve-se.
            foreach (var s in w.shelves.ToArray()) { while (s.Full() >= 0) s.Take(s.Full()).Destroy(); G.RemoveEntity(s); }
            for (int i = w.yard.Landings().Count; i > 0; i--) yield return Run(1);
            bool gone = false;
            yield return Run(120, () => gone = Land.GiveStoreBack(w, west).no == null);
            Check(gone && G.GiveStore(west) && FactoryGrid.Annex.Count == 104 && G.Money == cash, "vazia, tira-se, sem devolver dinheiro");
            Check(w.trucks.TrueForAll(f => f.Position.x > -15.5f || f.Position.z < -3), "e nenhuma empilhadora fica do lado de fora da parede");
            Covers("depois de tirar");

            // Formas ao acaso.
            var rnd = new System.Random(9);
            int bought = 0, given = 0;
            for (int i = 0; i < 160; i++)
            {
                SetMoney(5000000);
                var a = R(rnd.Next(-34, 0), rnd.Next(-5, 32), rnd.Next(1, 10), rnd.Next(1, 10));
                if (i % 4 == 3) { if (Land.GiveStoreBack(w, a).no == null && G.GiveStore(a)) given++; }
                else if (i % 4 == 2) { var f = R(rnd.Next(-34, 20), rnd.Next(0, 30), rnd.Next(1, 10), rnd.Next(1, 10)); if (Land.Buy(0, f).no == null) G.BuySpace(0, f); }
                else if (Land.BuyStore(a).no == null && G.BuyStore(a)) bought++;
                Covers("estantes ao acaso, " + i);
                if (FactoryGrid.Annex.Any(FactoryGrid.ByLand)) { Check(false, "as estantes encostam à fábrica em " + i); break; }
                if (i % 10 == 9) yield return Run(1);
            }
            Check(bought > 12 && given > 4, $"{bought} compras e {given} devoluções ao acaso, e o chão tapa sempre tudo");

            // Uma fábrica de antes.
            G.Save(true);
            var old = JsonUtility.FromJson<FactoryData>(File.ReadAllText(MainFile));
            string text = File.ReadAllText(MainFile);
            int from = text.IndexOf("\"store\":[", StringComparison.Ordinal), to = text.IndexOf(']', from);
            File.WriteAllText(MainFile, text.Substring(0, from) + text.Substring(to + 2));
            yield return Crash();
            Check(old.store.Count > 0 && FactoryGrid.Annex.Count == 0 && FactoryGrid.StoreBounds == R(-14, -3, 13, FactoryGrid.StoreNorth + 4) && Aside("incompleta") == 0, "uma fábrica antiga abre com o armazém de sempre");
            Check(FactoryGrid.Count(0) == old.land.Where(l => FactoryGrid.Level(l.cell) == 0).Sum(l => l.length), "e com a fábrica do tamanho que tinha");
        }
    }
}
