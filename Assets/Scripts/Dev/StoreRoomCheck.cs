using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Factory.Dev
{
    /// <summary>O armazém como sala fechada: -ensaio-jogo -parte sala.</summary>
    public sealed partial class GameCheck
    {
        static int Drawn(GameObject go) => go.GetComponentsInChildren<Renderer>(true).Count(r => r.gameObject.activeInHierarchy);

        IEnumerator ClosedStore()
        {
            G.simSpeed = 0;
            foreach (var e in G.grid.entities.Where(e => e.Removable).ToList()) G.RemoveEntity(e);
            while (G.orders.Current == G.orders.simple) G.SkipOrder();
            var w = G.warehouse;
            var room = G.storeRoom;
            RawKind cube = RawForm.Cubo, bar = new RawKind(RawForm.Barra, Substance.Ferro);
            SetMoney(200000);
            var one = Rack(cube);
            var two = Rack(bar);
            w.Store(cube, 12);
            w.yard.Land(0, bar, 6);
            G.StoreOpen = true;
            room.Tick();
            Check(room.Open && Drawn(one.go) > 0 && Drawn(w.yard.stage.gameObject) > 0 && Hangar.Outside.activeSelf && w.trucks.TrueForAll(f => !f.Hidden) && (!room.Shell || !room.Shell.activeSelf), "aberto, vê-se tudo e não há teto");

            G.StoreOpen = false;
            room.Tick();
            bool Dark() => w.shelves.TrueForAll(s => Drawn(s.go) == 0) && Drawn(w.yard.stage.gameObject) == 0 && !Hangar.Outside.activeInHierarchy && room.Shell.activeSelf;
            Check(!room.Open && Dark() && w.trucks.Exists(f => f.Hidden), "fechado, as estantes, as cargas, o pátio e as empilhadoras não se desenham");
            Check(Drawn(room.Shell) is > 0 and < 12, $"e a sala são só {Drawn(room.Shell)} desenhos");
            Check(Drawn(G.dock.go) > 0 && room.Doors > 0, "a entrada continua à vista, com uma porta atrás");
            foreach (var c in FactoryGrid.StoreBounds.allPositionsWithin) if (FactoryGrid.InStore(c) && !StoreRoom.Covers(c)) Check(false, $"falta teto em {c}");
            Check(!FactoryGrid.Cells(0).Any(StoreRoom.Covers), "o teto não tapa a fábrica");

            // O que aparece de novo também fica escondido.
            var three = Rack(RawKind.Sand);
            w.Store(RawKind.Sand, 6);
            room.Tick();
            Check(Dark() && three.Count == 6, "uma estante nova e o que lá se arruma ficam escondidos");

            // Trabalha como antes. Uma entrada lá para dentro faz a empilhadora andar pela fábrica.
            var deep = G.PlaceDock(bar, C(9, 11), 1);
            G.SetRaw(cube, G.dock);
            for (int i = 0; i < 4; i++) { w.Order(cube, 12); w.Order(bar, 12); }
            int fed = w.Fed, stowed = w.Stowed, seen = 0, sneaked = 0, walls = 0, shown = 0;
            string where = "";
            var was = w.trucks.ToDictionary(f => f, f => f.Position);
            yield return Run(200, () => false, () =>
            {
                room.Tick();
                foreach (var f in w.trucks)
                {
                    var c = new Vector2Int(Mathf.RoundToInt(f.Position.x), Mathf.RoundToInt(f.Position.z));
                    var b = new Vector2Int(Mathf.RoundToInt(was[f].x), Mathf.RoundToInt(was[f].z));
                    bool inside = StoreRoom.Covers(c) || Warehouse.Outdoors(c);
                    if (!inside) { seen++; if (f.Hidden) sneaked++; }
                    if (Warehouse.Outdoors(c) && !f.Hidden) { shown++; where = "" + f.Position; }
                    // Ao passar de dentro para a fábrica tem de ser por uma porta.
                    if (b != c && StoreRoom.Covers(b) != StoreRoom.Covers(c) && !Warehouse.Outdoors(b) && !Warehouse.Outdoors(c) && !room.DoorAt(StoreRoom.Covers(b) ? b : c, StoreRoom.Covers(b) ? c : b)) { walls++; where = $"de {b} para {c}"; }
                    was[f] = f.Position;
                }
                if (!Dark()) shown++;
            });
            Check(w.Stowed > stowed && w.Fed > fed && deep.Count > 0, $"com a sala fechada arrumam ({w.Stowed - stowed}) e abastecem ({w.Fed - fed}) na mesma");
            Check(seen > 100 && sneaked == 0, $"na fábrica veem-se sempre ({seen} vezes, {sneaked} escondidas)");
            Check(shown == 0, $"no pátio e no armazém nunca ({shown}) {where}");
            Check(walls == 0, $"e só passam pelas portas ({walls}) {where}");

            // Abre-se sozinha quando faz falta, e volta a fechar.
            void Tool(BuildMode m, bool opens) { G.build.SetMode(m); Check(room.Open == opens, $"com {m} na mão fica {(opens ? "aberta" : "fechada")}"); }
            Tool(BuildMode.Shelf, true);
            room.Tick();
            Check(Drawn(one.go) > 0 && !room.Shell.activeSelf && w.trucks.TrueForAll(f => !f.Hidden), "para pôr uma estante vê-se o armazém");
            Tool(BuildMode.Dock, true);
            Tool(BuildMode.Belt, false);
            Tool(BuildMode.Delete, false);
            G.build.SetMode(BuildMode.Move, null, one);
            Check(room.Open, "e para mudar uma de sítio");
            G.build.SetMode(BuildMode.Select);
            G.build.StartSpace(0, false, true);
            Check(room.Open, "e para aumentar a zona das estantes");
            G.build.StartSpace(0, false);
            Check(!room.Open, "mas não para aumentar a fábrica");
            G.build.SetMode(BuildMode.Select);
            G.hud.ShowCard(one);
            Check(room.Open, "o cartão de uma estante abre-a");
            G.hud.ShowCard(null);
            room.Tick();
            Check(!room.Open && Dark(), "e fecha-se outra vez");

            // A fábrica e o armazém crescem com a sala fechada.
            G.BuyStore(new RectInt(FactoryGrid.StoreWest - 3, 2, 3, 6));
            room.Tick();
            Check(Dark() && StoreRoom.Covers(C(FactoryGrid.StoreWest - 2, 4)), "o teto cresce com a zona das estantes");
            G.BuySpace(0, new RectInt(0, -6, 6, 6));
            room.Tick();
            Check(Dark() && !FactoryGrid.Cells(0).Any(StoreRoom.Covers), "e o pátio que se refaz continua escondido");

            G.StoreOpen = true;
            room.Tick();
            Check(Drawn(one.go) > 0 && Hangar.Outside.activeInHierarchy && !room.Shell.activeSelf && w.trucks.TrueForAll(f => !f.Hidden), "e ao abrir volta tudo a ver-se");
        }
    }
}
