using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>A válvula dos tubos de tinta (-parte valvula).</summary>
    public sealed partial class GameCheck
    {
        IEnumerator ValveRules()
        {
            const TubeKind soft = TubeKind.Plástico;
            var tubes = G.tubes;
            Clean();
            G.ResizeWarehouse(30, 30);
            SetMoney(50000);
            G.PlacePump(1, C(5, 9), 0);
            var booth = G.PlaceMachine(MachineBlueprint.Booth(0), C(14, 9), 1);
            G.PlaceTube(Way(C(5, 9), C(14, 9)), soft);
            yield return Run(4);
            Check(booth.Thirst == null && booth.bp.steps[0].color == 1, "sem válvula, a cabine pinta de azul");

            // Num tubo a direito: abre e fecha.
            var t = tubes.At(C(9, 9));
            int money = G.Money;
            Check(G.PlaceValve(t) && money - G.Money == Balance.ValvePrice && t.valve.open == t.links, $"posta por {money - G.Money} €, vem aberta: {G.hud.StateOf(t)}");
            Check(!G.PlaceValve(t) && !G.PlaceValve(tubes.At(C(5, 9))) && !G.PlaceValve(tubes.At(C(14, 9))), "não cabe outra, nem na bomba, nem na cabine");
            yield return Run(3);
            Check(booth.Thirst == null, "aberta, a tinta passa");
            G.TurnValve(t, 0);
            yield return Run(3);
            Check(booth.Thirst != null && tubes.At(C(12, 9)).ink < 0 && tubes.At(C(7, 9)).ink == 1, "fechada, a cabine fica sem tinta e o tubo da bomba continua cheio: " + booth.Thirst);
            G.TurnValve(t, 10);
            yield return Run(3);
            Check(booth.Thirst == null, "aberta outra vez, volta a pintar");

            // Outro tubo, com outra cor, chega à válvula.
            G.PlacePump(0, C(9, 4), 0);
            Check((tubes.Refuse(Way(C(9, 4), C(8, 4), C(8, 9)), soft) ?? tubes.Beside(Way(C(9, 4), C(8, 4), C(8, 9)), soft)) != null, "sem válvula, duas cores continuam a não se poder juntar");
            Check(G.PlaceTube(Way(C(9, 4), C(9, 9)), soft), "à válvula já chega um tubo com outra cor: " + tubes.Refuse(Way(C(9, 4), C(9, 9)), soft));
            yield return Run(3);
            var ways = tubes.Turns(t);
            Check(t.Ways == 3 && ways.Count == 2 && booth.bp.steps[0].color == 1, "o ramal novo vem fechado, e há duas escolhas: " + string.Join(" / ", ways.Select(w => G.hud.StateOf(t) + " " + w.open)));
            var red = ways.First(w => w.a.ink == 0);
            money = G.Money;
            int cost = G.TurnCost(t, red.open);
            Check(cost > 0 && G.TurnValve(t, red.open) && money - G.Money == cost, $"passar a vermelho custa {cost} € da tinta que lá estava");
            yield return Run(3);
            Check(booth.Thirst == null && booth.bp.steps[0].color == 0 && tubes.At(C(7, 9)).ink == 1 && G.hud.StateOf(t).StartsWith("Vermelho"), "a cabine passa a pintar de vermelho, e o azul espera do outro lado: " + G.hud.StateOf(t));
            Check(!G.TurnValve(t, t.links) && !G.TakeValve(t), "as duas cores ao mesmo tempo não, nem tirar a válvula com as duas ligadas");
            G.TurnValve(t, 0);
            Check(G.TurnCost(t, red.open) == 0 && G.TurnCost(t, ways.First(w => w.a.ink == 1).open) > 0, "fechar e voltar à mesma cor não custa; trocar custa na mesma");
            Check(!G.PlaceTube(Way(C(7, 12), C(9, 12), C(9, 9)), soft), "um quarto tubo não");
            Check(tubes.Refuse(Way(C(8, 12), C(8, 10), C(9, 10), C(9, 8), C(12, 8)), soft) != null, "e por cima dela não passa outro");
            var arm = G.library.items.Find(b => b.Kind == MachineKind.Braço);
            Check(G.PlaceMachine(arm, C(9, 9), 1) == null && G.PlaceMachine(arm, C(7, 9), 1) != null, "por baixo não cabe um braço, ao lado cabe");

            // Guardar e abrir.
            G.TurnValve(t, red.open);
            yield return Run(2);
            string sheet = Sheet();
            G.Save();
            yield return Crash();
            tubes = G.tubes;
            t = tubes.At(C(9, 9));
            booth = (Machine)G.grid[C(14, 9)];
            yield return Run(2);
            Check(t.valve != null && t.valve.open == red.open && tubes.At(C(7, 9)).ink == 1 && booth.bp.steps[0].color == 0, "guardar e abrir mantém a válvula virada para o mesmo lado");
            Check(G.tubes.Save().Count(d => d.valve > 0) == 1 && JsonUtility.FromJson<FactoryData.TubeData>("{\"cell\":{\"x\":1,\"y\":2},\"kind\":1,\"links\":5}").valve == 0, "um jogo de antes abre sem válvulas");

            // Apagar um dos três: fica com dois. Apagar outro: a válvula sai e devolve metade.
            G.CutTubes(new[] { tubes.At(C(9, 8)) });
            Check(t.valve != null && t.Ways == 2 && t.valve.open == 0, "sem o ramal por onde passava, fecha-se");
            money = G.Money;
            G.CutTubes(new[] { tubes.At(C(10, 9)) });
            Check(t.valve == null && G.Money - money == (Tubes.Price(soft) + Balance.ValvePrice) * Balance.TubeBack / 100, $"na ponta de um tubo já não serve: sai, e recebem-se {G.Money - money} €");

            // Uma bomba para duas cabines: escolhe-se para qual vai, em todas as direções.
            for (int side = 0; side < 4; side++)
            {
                Clean();
                Vector2Int d = Dir.Cell(side), r = Dir.Cell(side + 1), m = C(15, 15);
                G.PlacePump(2, m - d * 4, 0);
                G.PlaceTube(Way(m - d * 4, m + d * 4), soft);
                G.PlaceTube(Way(m, m + r * 4), soft);
                var a = G.PlaceMachine(MachineBlueprint.Booth(0), m + d * 5, side);
                var b = G.PlaceMachine(MachineBlueprint.Booth(0), m + r * 5, side + 1 & 3);
                G.PlaceTube(Way(m + d * 4, m + d * 5), soft);
                G.PlaceTube(Way(m + r * 4, m + r * 5), soft);
                yield return Run(3);
                bool both = a.Thirst == null && b.Thirst == null;
                var v = tubes.At(m);
                G.PlaceValve(v);
                var two = tubes.Turns(v);
                bool good = both && two.Count == 2;
                string said = "";
                foreach (var w in two)
                {
                    G.TurnValve(v, w.open);
                    yield return Run(3);
                    said += G.hud.StateOf(v) + ". ";
                    var to = w.b.thing;
                    good &= (to == a || to == b) && a.Thirst == null == (to == a) && b.Thirst == null == (to == b);
                    // O modelo mostra o mesmo: a direito a seta não roda, para o ramal roda um quarto de volta.
                    good &= Mathf.Abs(TubeValve.Angle(v.links, w.open)) == (to == a ? 0 : 90) && TubeValve.Turn(v.links) == ((side & 1) == 0 ? side == 0 ? 0 : 2 : side == 1 ? 1 : 3);
                }
                Check(good, $"virada para {side}, a bomba dá tinta só à cabine escolhida: {said}");
                G.TakeValve(v);
                yield return Run(3);
                Check(v.valve == null && a.Thirst == null && b.Thirst == null, "sem a válvula, volta a dar às duas");
            }

            // Mudar um troço que chega à válvula.
            Clean();
            G.PlacePump(1, C(5, 9), 0);
            G.PlaceTube(Way(C(5, 9), C(12, 9)), soft);
            t = tubes.At(C(9, 9));
            G.PlaceValve(t);
            var run = tubes.Run(tubes.At(C(11, 9)));
            Check(run.Count == 3 && !run.Contains(t) && tubes.Run(t).Count == 0, "um troço acaba na válvula");
            Check(G.PlaceTube(Way(C(9, 9), C(9, 13)), soft, run) && t.valve != null && t.Ways == 2, "muda-se o troço, e a válvula fica");
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A válvula com o rato: pô-la num ramal pela lista, e trocar de cor no painel.</summary>
        IEnumerator ValveClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            Dev.GameCheck.SetMoney(500000);
            g.ResizeWarehouse(26, 24);
            Vector2Int P(int x, int z) => new Vector2Int(x, z);
            System.Collections.Generic.List<Vector2Int> Row(Vector2Int a, Vector2Int b)
            {
                var all = new System.Collections.Generic.List<Vector2Int> { a };
                while (a != b) { a += new Vector2Int(System.Math.Sign(b.x - a.x), a.x == b.x ? System.Math.Sign(b.y - a.y) : 0); all.Add(a); }
                return all;
            }
            g.PlacePump(1, P(5, 9), 0);
            g.PlaceMachine(MachineBlueprint.Booth(0), P(14, 9), 1);
            g.PlaceTube(Row(P(5, 9), P(14, 9)), TubeKind.Plástico);
            g.PlacePump(0, P(10, 5), 0);
            g.rig.LookAt(new Vector3(10, 1.6f, 9), 7, 20, 40);
            yield return Wait(1);
            g.hud.Reach("machine-valve");
            yield return Wait(0.6f);
            Shot("lista");
            yield return Wait(0.2f);
            yield return ClickUi("machine-valve");
            yield return Wait(0.3f);
            Vector2 Top(int x, int z) => ScreenOf(P(x, z), RealDry.High);
            yield return MoveTo(Top(10, 9));
            yield return Wait(0.5f);
            Shot("na_mao");
            yield return Wait(0.2f);
            yield return Click(Top(10, 9));
            yield return Wait(0.8f);
            var t = g.tubes.At(P(10, 9));
            Check(t.valve != null && Seen(Root.Q("valve")), "um clique no tubo põe a válvula e abre o painel dela");
            if (t.valve == null) yield break;
            Shot("a_direito");
            yield return Wait(0.2f);
            g.PlaceTube(Row(P(10, 5), P(10, 9)), TubeKind.Plástico);
            yield return Wait(2);
            Shot("com_ramal");
            yield return Wait(0.2f);
            int other = t.valve.open;
            yield return ClickUi("valve-0");
            yield return Wait(3);
            Check(t.valve.open != other && t.valve.open != 0, "a outra linha do painel troca a cor: " + g.hud.StateOf(t));
            Shot("vermelho");
            yield return Wait(0.2f);
            yield return ClickUi("valve-shut");
            yield return Wait(2);
            Check(t.valve.open == 0, "e fecha-se");
            Shot("fechada");
            yield return Wait(0.2f);
            yield return ClickUi("valve-close");
            yield return Wait(0.3f);
            Check(!Seen(Root.Q("valve")), "o X fecha o painel");
            yield return Click(ScreenOf(P(10, 9), RealDry.High - 0.12f));
            yield return Wait(0.5f);
            Check(Seen(Root.Q("valve")), "um clique na válvula abre-o outra vez");
            g.rig.LookAt(new Vector3(10, 2.1f, 9), 2.2f, 30, 30);
            yield return Wait(1);
            Shot("perto");
            yield return Wait(0.2f);
            yield return ClickUi("valve-remove");
            yield return Wait(0.5f);
            Check(t.valve != null, "com as duas cores ligadas não se tira");
        }
    }
}
