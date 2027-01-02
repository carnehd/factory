using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>
    /// A fonte de material (-parte fonte): todos os materiais e formas, os quatro sentidos, as peças por minuto, a peça que não atravessa a porta,
    /// o tapete cheio, tirado ou que não serve, e mudar, guardar e abrir.
    /// </summary>
    public sealed partial class GameCheck
    {
        IEnumerator FeederRules()
        {
            Clean();
            G.ResizeWarehouse(30, 30);
            SetMoney(500000);
            var wood = new RawKind(RawForm.Cubo, Substance.Madeira);
            Feeder Put(RawKind k, int rate, int rot, ConveyorKind belt = default)
            {
                Clean();
                var f = G.PlaceFeeder(k, rate, C(15, 15), rot);
                Vector2Int d = Dir.Cell(rot);
                G.build.Kind = belt;
                G.PlaceBelts(Way(f.cell + d, f.cell + d * 6).ToList(), true);
                G.build.Kind = default;
                G.PlaceBin(f.cell + d * 7, rot);
                G.RefreshBelts();
                return f;
            }
            Bin End(Feeder f) => (Bin)G.grid[f.cell + Dir.Cell(f.rot) * 7];

            int before = G.Money;
            var free = G.PlaceFeeder(wood, 20, C(15, 15), 0);
            Check(free != null && G.Money == before && free.Refund == 0, $"a fonte não custa nem devolve nada: {before - G.Money} €");

            // ---------- O que sai é o que se escolheu, em todos os materiais e formas ----------
            foreach (Substance s in System.Enum.GetValues(typeof(Substance)))
                foreach (var form in Feeder.FormsOf(s))
                {
                    var k = new RawKind(form, s);
                    var f = Put(k, 60, (int)form & 3);
                    PartItem got = null;
                    yield return Run(4, () => (got = f.Sent > 0 ? ((Belt)G.grid[f.OutCell]).on.Select(r => r.item).FirstOrDefault() : null) != null);
                    var want = PartShape.Raw(k);
                    Check(got != null && got.Shape.size == want.size && got.Shape.volume == want.volume && got.Shape.bodies[0].substance == s, $"{k}: larga {(got == null ? "nada" : $"{got.Shape.size * 100}")}. Diz: {G.hud.WalkState(f)}");
                }
            Check(Feeder.Fit(new RawKind(RawForm.Barra, Substance.Vidro)).form == RawForm.Chapa && Feeder.Fit(new RawKind(RawForm.Rolo, Substance.Areia)) == RawKind.Sand, "um material que não existe naquela forma passa para uma que existe");

            // ---------- Peças por minuto, nos quatro sentidos, sem atravessar a porta ----------
            foreach (int rate in Feeder.Rates)
            {
                int rot = System.Array.IndexOf(Feeder.Rates, rate) & 3;
                var f = Put(new RawKind(RawForm.Barra, Substance.Ferro), rate, rot);
                yield return Run(2);
                int had = f.Sent;
                float time = rate < 20 ? 40 : 20, through = 0;
                yield return Run(time, null, () =>
                {
                    float open = f.DoorNow;
                    foreach (var i in ((Belt)G.grid[f.OutCell]).on.Select(r => r.item).Concat(f.Going))
                    {
                        float z = Vector3.Dot(i.t.position - FactoryGrid.World(f.cell), Dir.World(f.rot)) - RealFeeder.Front, half = i.Shape.size.z * PartItem.Scale / 2;
                        if (Mathf.Abs(z) < half) through = Mathf.Max(through, 1 - open);
                    }
                });
                int sent = f.Sent - had, want = Mathf.RoundToInt(time * rate / 60);
                Check(Mathf.Abs(sent - want) <= 1 + (rate == 60 ? want * 0.15f : 0) && through == 0, $"{rate} por minuto, sentido {rot}: em {time} s largou {sent}, deviam ser {want}; porta fechada {through * 100:0} % com a peça a passar");
                Check(End(f).Gone > 0 && jumps == 0, $"chegam ao fim do tapete: {End(f).Gone}, saltos {jumps} {jump}");
            }

            // ---------- Tapete cheio, tirado, e que não serve ----------
            {
                var f = Put(wood, 60, 1);
                G.RemoveEntity(End(f));
                yield return Run(20);
                int full = f.Sent;
                yield return Run(4);
                Check(f.Sent == full && f.Blocked && G.hud.WalkState(f).Contains("lugar"), $"com o tapete cheio espera: largou {full}. Diz: {G.hud.WalkState(f)}");
                G.PlaceBin(f.cell + Dir.Cell(1) * 7, 1);
                G.RefreshBelts();
                yield return Run(6);
                Check(f.Sent > full, $"com saída outra vez, continua: {f.Sent}");
                yield return Run(5, () => f.Going.Any() && f.DoorNow >= 1);
                G.RemoveEntity(G.grid[f.OutCell]);
                yield return Run(3);
                int now = f.Sent;
                Check(!f.Going.Any() && G.hud.WalkState(f).Contains("Falta um tapete"), $"sem tapete, avisa. Diz: {G.hud.WalkState(f)}");
                G.PlaceBelts(Way(f.OutCell, f.OutCell + Dir.Cell(1)).ToList(), true);
                G.RefreshBelts();
                yield return Run(4);
                Check(f.Sent > now, "com o tapete posto outra vez, volta a largar");

                foreach (ConveyorKind kind in System.Enum.GetValues(typeof(ConveyorKind)))
                {
                    var small = Put(new RawKind(RawForm.Varão, Substance.Ferro), 60, 2, kind);
                    yield return Run(5);
                    bool refuses = small.Refused != null;
                    Check(refuses ? small.Sent == 0 && G.hud.WalkState(small).Contains("não serve") : small.Sent > 0, $"tapete {kind}: {(refuses ? "recusa, " + small.Refused : "largou " + small.Sent)}");
                }
            }

            // ---------- Parada ----------
            {
                var f = Put(wood, 60, 3);
                yield return Run(6, () => f.Going.Any() && f.DoorNow >= 1);
                G.SwitchThings(new Entity[] { f }, false);
                yield return Run(4);
                int sent = f.Sent;
                yield return Run(4);
                Check(f.Sent == sent && f.DoorNow == 0 && !f.Going.Any(), $"parada, acaba a peça que ia a sair e fecha a porta. Diz: {G.hud.WalkState(f)}");
                G.SwitchThings(new Entity[] { f }, true);
                yield return Run(4);
                Check(f.Sent > sent, "arrancada, continua");
            }

            // ---------- Mudar o que larga, parar, mudar de sítio, guardar e abrir ----------
            {
                var f = Put(wood, 30, 0);
                yield return Run(5, () => f.Going.Any() && f.DoorNow >= 1);
                var leaving = f.Going.Single();
                f.Choose(new RawKind(RawForm.Chapa, Substance.Vidro));
                f.PerMinute = 12;
                yield return Run(12, () => f.Sent >= 2);
                Check(leaving.Shape.bodies[0].substance == Substance.Madeira && ((Belt)G.grid[f.OutCell]).on.Any(r => r.item.Shape.bodies[0].substance == Substance.Vidro), "a que ia a sair acaba de sair, e a seguinte já é do material novo");
                yield return Run(8, () => f.Going.Any() && f.DoorNow >= 1);
                int sent = f.Sent, pieces = G.grid.entities.OfType<Belt>().Sum(b => b.on.Count);
                G.Save();
                yield return Crash();
                f = G.grid.entities.OfType<Feeder>().Single();
                Check(f.Kind == new RawKind(RawForm.Chapa, Substance.Vidro) && f.PerMinute == 12 && f.Sent == sent && f.Going.Any() && f.rot == 0, $"guarda-se com o material, a forma, as {f.PerMinute} por minuto e a peça que ia a sair");
                yield return Run(12);
                Check(f.Sent > sent + 1, $"e continua a largar: de {sent} para {f.Sent}");
                var line = G.lines.Store(0, new RectInt(14, 14, 3, 10));
                Check(line != null && line.feeders.Count == 1 && line.feeders[0].rate == 12 && line.Contents.Contains("máquina"), $"numa linha guardada vai com ela: {line?.Contents}");
                var other = (Feeder)G.Move(f, C(20, 10), 1);
                Check(other != null && other.Kind == f.Kind && other.PerMinute == 12 && other.Sent == f.Sent && G.grid[C(15, 15)] == null, "mudada de sítio, leva o que se escolheu");
                G.RemoveEntity(other);
                Check(!G.grid.entities.OfType<Feeder>().Any() && G.world.Cast<Transform>().Count(t => t.name == "Peça") == G.grid.entities.OfType<Belt>().Sum(b => b.on.Count), "apagada, não deixa peças soltas");
            }
            Clean();
        }
    }
}

namespace Factory
{
    public sealed partial class AutoTest
    {
        IEnumerator FeederLook()
        {
            var g = Game.I;
            Dev.GameCheck.SetMoney(500000);
            g.rig.LookAt(FactoryGrid.World(C(9, 13)), 8);
            g.PlaceBelts(Enumerable.Range(9, 8).Select(x => C(x, 13)).ToList(), true);
            g.PlaceBin(C(17, 13), 1);
            g.RefreshBelts();
            yield return Wait(0.8f);
            g.build.SetMode(BuildMode.Feeder);
            for (int i = 0; i < 4 && g.build.Rotation != 1; i++) yield return Tap(UnityEngine.InputSystem.Key.R);
            yield return MoveTo(ScreenOf(C(8, 13)));
            yield return Wait(0.5f);
            Shot("na_mao");
            yield return Click(ScreenOf(C(8, 13)));
            yield return Wait(0.8f);
            var f = g.grid[C(8, 13)] as Feeder;
            Check(f != null && !f.off && Root.Q("feeder") != null, "posta com um clique, e o menu abre logo");
            if (f == null) yield break;
            yield return ClickUi("feeder-Ferro");
            yield return Wait(0.3f);
            yield return ClickUi("feeder-Barra");
            yield return Wait(0.3f);
            yield return ClickUi("feeder-rate-30");
            yield return Wait(0.3f);
            Check(f.Kind == new RawKind(RawForm.Barra, Substance.Ferro) && f.PerMinute == 30, $"o menu escolhe o material, a forma e a velocidade: {f.Kind}, {f.PerMinute}");
            yield return Until(() => f.Sent > 1 && f.Going.Any() && f.DoorNow >= 1, 12);
            yield return Wait(0.12f);
            Shot("menu");
            yield return ClickUi("feeder-Vidro");
            yield return Wait(0.4f);
            Shot("vidro");
            Check(f.Kind == new RawKind(RawForm.Chapa, Substance.Vidro), "o vidro só há em chapa");
            yield return ClickUi("feeder-Alumínio");
            yield return ClickUi("feeder-close");
            yield return Wait(0.3f);
            Check(Root.Q("feeder") == null, "o X fecha o menu");
            Shot("losangos");
            yield return ClickUi("card-feed");
            yield return Wait(0.3f);
            Check(Root.Q("feeder") != null, "o losango Material volta a abri-lo");
            // ---------- Duplicar ----------
            yield return ClickUi("feeder-rate-12");
            yield return Wait(0.3f);
            Check(f.PerMinute == 12, "o menu reaberto também muda a velocidade: " + f.PerMinute);
            yield return ClickUi("card-same");
            yield return Wait(0.2f);
            Check(Root.Q("feeder") == null && g.build.Mode == BuildMode.Feeder, "Duplicar fecha o menu e deixa a cópia na mão");
            yield return MoveTo(ScreenOf(C(8, 11)));
            yield return Wait(0.4f);
            Shot("duplicar");
            yield return Click(ScreenOf(C(8, 11)));
            yield return Wait(0.3f);
            Check(g.grid[C(8, 11)] is Feeder one && one.Kind == f.Kind && one.PerMinute == 12 && one.rot == f.rot && !one.off, "a cópia tem o mesmo material, forma, velocidade e direção: " + ((g.grid[C(8, 11)] as Feeder)?.Kind.ToString() ?? "nada"));
            yield return Click(ScreenOf(C(7, 12)));
            yield return Wait(0.3f);
            Check(g.grid[C(7, 12)] is Feeder two && two.Kind == f.Kind && two.PerMinute == 12, "e dá para pôr outra logo a seguir");
            Check(f.Kind.substance == Substance.Alumínio && g.grid[C(8, 13)] == f, "a primeira fica como estava");
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            yield return Wait(0.3f);
            Check(g.build.Mode == BuildMode.Select, "Esc larga a cópia");
            Shot("tres");
            // Sem tapete à frente só avisam: tiram-se para o resto do ensaio.
            foreach (var c in new[] { C(8, 11), C(7, 12) }) if (g.grid[c] is Feeder x) g.RemoveEntity(x);
            // Uma fonte nova, tirada do menu, volta a abrir o menu depois de posta.
            g.build.SetMode(BuildMode.Feeder);
            yield return Click(ScreenOf(C(8, 11)));
            yield return Wait(0.6f);
            Check(g.build.Mode == BuildMode.Select && Root.Q("feeder") != null, "uma nova, tirada das Máquinas, abre o menu como antes");
            if (g.grid[C(8, 11)] is Feeder y) g.RemoveEntity(y);
            f.PerMinute = 30;
            g.hud.ShowCard(null);
            g.rig.LookAt(FactoryGrid.World(C(9, 13)), 4.4f, 318, 30);
            yield return Wait(1);
            g.simSpeed = 1;
            yield return Until(() => f.Going.Any() && f.DoorNow > 0.35f && f.DoorNow < 0.9f, 12);
            Check(f.Going.Any() && f.DoorNow > 0.3f && f.DoorNow < 1, "a porta abre antes de a peça sair");
            Shot("porta_a_abrir");
            yield return Until(() => f.Going.Any() && f.DoorNow >= 1 && f.Along > 0.7f, 12);
            Check(f.Going.Any() && f.Along > 0.7f, "a peça sai pela porta");
            Shot("a_sair");
            yield return Until(() => f.DoorNow == 0, 12);
            Shot("fechada");
            g.rig.LookAt(FactoryGrid.World(C(11, 13)), 12, 0, 45);
            g.simSpeed = 1;
            yield return Wait(5);
            Shot("longe");
            Check(f.Sent > 3 && ((Factory.Bin)g.grid[C(17, 13)]).Gone > 0, $"largou {f.Sent}, e chegam ao fim do tapete");
        }
    }
}
