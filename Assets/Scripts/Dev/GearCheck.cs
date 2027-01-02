using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.Dev
{
    /// <summary>O fim da linha (-parte fim): o contentor de sucata que a empilhadora leva, e a estante de sobras que guarda e devolve.</summary>
    public sealed partial class GameCheck
    {
        /// <summary>A embalagem (-parte embalar): as razões para fechar a caixa e para mandar a palete, mudar de tamanho, e as fábricas antigas.</summary>
        IEnumerator PackRules()
        {
            Clean();
            G.ResizeWarehouse(30, 30);
            SetMoney(500000);
            ToolStep Half(float tilt, float yaw) => new ToolStep { type = ToolType.Lamina, tilt = tilt, yaw = yaw };
            PartShape Do(PartShape s, params ToolStep[] steps) { foreach (var t in steps) s = Processor.Apply(s, t).main; return s; }
            PartShape block = Do(PartShape.Raw(RawForm.Cubo), Half(0, 0), Half(90, 0), Half(90, 90)), flat = Do(block, Half(0, 0));
            void Give(Entity to, Vector2Int c, int dir, PartItem p) { to.Reserve(p, c); to.Enter(p, c, dir, 0); }
            Packing New(BoxSize size) { Clean(); G.RefreshBelts(); var p = (Packing)G.PlaceGear(GearKind.EmbalarGrande, C(15, 15), 0); p.Resize(size); return p; }
            IEnumerator Feed(Packing p, PartShape s, int n) { for (int i = 0; i < n; i++) { yield return Run(30, () => p.HasRoom(null, p.cell, 0)); Give(p, p.cell, 0, new PartItem(s, G.world)); } }
            var mid = new BoxSize(110, 60, 60);
            bool Quiet(Packing p) => p.Count == 1 && !p.Pieces.Any();
            {
                var p = New(mid);
                yield return Feed(p, block, 1);
                yield return Run(15, () => Quiet(p));
                yield return Run(55);
                Check(p.Count == 1 && p.Boxes == 0, "com 1 peça, espera");
                yield return Run(15, () => p.Boxes == 1);
                Check(p.Boxes == 1, "um minuto depois da última, fecha");
                yield return Run(15, () => p.Stacked == 1);
                Check(p.Stacked == 1 && !p.Boxed, "a caixa vai para a palete, e a palete espera por mais");
                yield return Run(125, () => p.Boxed);
                Check(p.Boxed, "dois minutos depois da última caixa, a palete vai como está");
                yield return Run(90, () => p.Earned > 0);
                Check(p.Earned > 0 && p.Packed.ready == 0, $"e rende {p.Earned} €");

                p = New(mid);
                yield return Feed(p, block, 1);
                yield return Run(15, () => Quiet(p));
                p.CloseNow();
                yield return Run(20, () => p.Stacked == 1);
                Check(p.Boxes == 1 && p.Stacked == 1, "«Fechar caixa» fecha");
                p.CallNow();
                yield return Run(2);
                Check(p.Boxed, "«Levar palete» manda-a");
                string sheet = Sheet();
                G.Save();
                yield return Crash();
                p = (Packing)G.grid[C(15, 15)];
                Check(p.Boxed && Difference(sheet, Sheet()) == "igual", $"e ao abrir o jogo continua à espera da empilhadora: {Difference(sheet, Sheet())}");

                p = New(mid);
                yield return Feed(p, block, 1);
                yield return Feed(p, flat, 1);
                yield return Run(40, () => p.Stacked == 1 && Quiet(p));
                Check(p.Boxes == 1 && p.Count == 1, $"outra peça vai para outra caixa: {p.Boxes} fechada, {p.Count} na nova");
                Check(!p.Takes(new PartItem(PartShape.Raw(RawForm.Cubo), G.world)) && p.Takes(new PartItem(block, G.world)), "um cubo inteiro não cabe na de 110 × 60 × 60");
                // Mudar de tamanho a meio.
                p.Resize(BoxSize.Large);
                Check(p.Now == mid && p.Count == 1, "a que já tem peças acaba como está");
                p.CloseNow();
                yield return Run(20, () => p.Stacked == 2);
                Check(p.Stacked == 2 && p.Now == BoxSize.Large, $"e a seguinte vem com o tamanho novo: {p.Now}");
                yield return Feed(p, block, 1);
                yield return Run(20, () => Quiet(p));
                p.CloseNow();
                yield return Run(20, () => p.Boxed);
                Check(p.Boxed && p.Stacked == 2, "caixas de outro tamanho vão noutra palete");
                sheet = Sheet();
                var was = p.Packed;
                G.Save();
                yield return Crash();
                p = (Packing)G.grid[C(15, 15)];
                Check(Difference(sheet, Sheet()) == "igual" && p.Packed.filling == was.filling && p.Packed.ready + p.Packed.away == was.ready + was.away && p.Size == BoxSize.Large, $"guardar e abrir: {Difference(sheet, Sheet())}");
                int before = G.Money;
                G.RemoveEntity(p);
                Check(G.Money - before > 450, $"apagada, paga as peças que tinha: {G.Money - before} €");
            }
            if (G.orders.Current is Order o)
            {
                // Com as que faltam para o pedido, fecha e manda a palete sem esperar.
                var p = New(BoxSize.Large);
                o = G.orders.Current;
                int need = o.quantity - o.delivered, room = Packing.Fit(BoxSize.Large, new PartItem(o.target, G.world), out _);
                Debug.Log($"[Jogo] pedido «{o.title}»: faltam {need}, cabem {room} por caixa");
                if (room > 0 && need <= 12)
                {
                    int given = 0;
                    yield return Run(200, () => p.Earned > 0, () => { if (given < need && p.HasRoom(null, p.cell, 0)) { given++; Give(p, p.cell, 0, new PartItem(o.target, G.world)); } });
                    yield return Run(60, () => G.orders.Current != o);
                    Check(p.Earned > 0 && G.orders.Current != o, $"com {need} peças, {p.Boxes} caixas acabam o pedido sem esperar");
                }
            }
            {
                // Uma fábrica com a pequena de antigamente: se houver lugar passa a esta, e senão devolve-se o dinheiro.
                var p = New(BoxSize.Large);
                G.PlaceBelts(Way(C(20, 20), C(23, 20)).ToList(), true);
                G.Save(true);
                string path = MainFile, text = System.IO.File.ReadAllText(path);
                var old = JsonUtility.FromJson<FactoryData>(text);
                (old.gears[0].kind, old.gears[0].mode, old.gears[0].paid) = ((int)GearKind.Embalar, 0, 200);
                old.gears.Add(new FactoryData.GearData { kind = (int)GearKind.Embalar, cell = C(21, 19), rot = 0, paid = 200 });
                int money = G.Money;
                System.IO.File.WriteAllText(path, JsonUtility.ToJson(old));
                yield return Crash();
                Check(G.grid[C(15, 15)] is Packing { kind: GearKind.EmbalarGrande } n && n.Size == new BoxSize(70, 60, 50) && G.grid.entities.Count(e => e is Packing) == 1 && G.grid.entities.Count(e => e is Belt) == 4 && G.Money == money + 200, $"a antiga passa a esta, e a que não cabe é devolvida: {G.Money - money} €");
            }
        }

        IEnumerator GearRules()
        {
            Clean();
            G.ResizeWarehouse(30, 30);
            SetMoney(500000);
            Feeder Line(RawKind k, int rate, Vector2Int from, int rot, int long_)
            {
                var f = G.PlaceFeeder(k, rate, from, rot);
                G.PlaceBelts(Way(from + Dir.Cell(rot), from + Dir.Cell(rot) * long_).ToList(), true);
                return f;
            }

            // ---------- Contentor de sucata ----------
            for (int rot = 0; rot < 4; rot++)
            {
                Clean();
                var f = Line(SenseIron, 60, C(15, 15), rot, 4);
                int before = G.Money;
                var s = G.PlaceGear(GearKind.Sucata, C(15, 15) + Dir.Cell(rot) * 5, rot) as Skip;
                G.RefreshBelts();
                Check(s != null && before - G.Money == Gear.Price(GearKind.Sucata), $"contentor posto por {before - G.Money} €, virado para {rot}");
                if (s == null) continue;
                yield return Run(60, () => s.Count >= 5);
                Check(s.Count >= 5 && Mathf.Abs(s.Value - s.Count * 2) < 0.01f, $"virado para {rot}, tem {s.Count} peças de ferro que valem {s.Value} €");
            }
            {
                Clean();
                var f = Line(SenseIron, 60, C(15, 12), 0, 4);
                var s = (Skip)G.PlaceGear(GearKind.Sucata, C(15, 17), 0);
                G.RefreshBelts();
                yield return Run(90, () => s.Full);
                Check(s.Count == Skip.Room, $"enche às {s.Count}");
                int before = G.Money, most = 0;
                Check(G.warehouse.Reaches(s), "a empilhadora chega lá");
                bool taken = false;
                yield return Run(150, () => s.Earned > 0, () => { taken |= s.Away; if (s.Away) most = Mathf.Max(most, s.Count); });
                Check(taken && s.Earned == 60, $"a empilhadora levou-o e rendeu {s.Earned} €");
                Check(G.Money - before >= 60, $"o dinheiro subiu {G.Money - before} €");
                Check(s.Away && s.Count == 0, "enquanto volta não recebe nada");
                yield return Run(120, () => !s.Away);
                Check(!s.Away, "voltou ao sítio");
                yield return Run(20, () => s.Count > 2);
                Check(s.Count > 2, "e volta a encher");
                s.Call(true);
                yield return Run(150, () => s.Earned > 60);
                Check(s.Earned > 60, "«Levar já» leva-o antes de cheio");
                // Apagado enquanto anda nos garfos.
                Check(s.Away, "ainda vai nos garfos");
                G.RemoveEntity(s);
                yield return Run(20);
                Check(G.warehouse.trucks.All(t => t.Load == null), "apagado a meio, a empilhadora fica sem nada nos garfos");
            }
            {
                Clean();
                var f = Line(SenseWood, 60, C(15, 12), 0, 4);
                var s = (Skip)G.PlaceGear(GearKind.Sucata, C(15, 17), 0);
                G.PlaceBin(C(15, 18), 0);
                G.RefreshBelts();
                yield return Run(90, () => s.Full);
                yield return Run(5);
                Check(s.Held() == "A empilhadora não chega cá" && !s.Away, $"com uma coisa atrás, diz: {s.Held()}");
                int n = s.Count;
                float v = s.Value;
                string sheet = Sheet();
                G.Save();
                yield return Crash();
                Check(Difference(sheet, Sheet()) == "igual", $"guardar e abrir o contentor: {Difference(sheet, Sheet())}");
                s = (Skip)G.grid[C(15, 17)];
                Check(s.Count == n && Mathf.Abs(s.Value - v) < 0.01f, $"guardado e aberto, tem {s.Count} e vale {s.Value}");
                s = (Skip)G.Move(s, C(20, 20), 1);
                Check(s != null && s.Count == n, "mudado de sítio, leva o que tinha");
                int before = G.Money;
                G.RemoveEntity(s);
                Check(G.Money - before == Gear.Price(GearKind.Sucata) + 30, $"apagado, devolve {G.Money - before} €: o preço e a sucata");
            }

            // ---------- Estante de sobras ----------
            for (int rot = 0; rot < 4; rot++)
            {
                Clean();
                var f = Line(new RawKind(RawForm.Barra, Substance.Madeira), 60, C(15, 15), rot, 4);
                var r = G.PlaceGear(GearKind.Sobras, C(15, 15) + Dir.Cell(rot) * 5, rot) as OffcutRack;
                G.RefreshBelts();
                yield return Run(60, () => r.Count >= 4 || r.Refusing != null);
                var size = PartShape.Raw(f.Kind).size;
                Check(r.Count >= 4, $"virada para {rot}, guardou {r.Count} barras de {size.x * 100:0} × {size.y * 100:0} × {size.z * 100:0} ({r.Refusing})");
            }
            {
                Clean();
                var bar = new RawKind(RawForm.Barra, Substance.Madeira);
                var f = Line(bar, 60, C(15, 12), 0, 4);
                var r = (OffcutRack)G.PlaceGear(GearKind.Sobras, C(15, 17), 0);
                G.RefreshBelts();
                yield return Run(90, () => r.Count == OffcutRack.Room);
                yield return Run(3);
                Check(r.Count == OffcutRack.Room && r.Bins.Distinct().Count() == 12 && r.Of == Substance.Madeira, $"guarda {r.Count}, uma por caixa");
                string sheet = Sheet();
                G.Save();
                yield return Crash();
                Check(Difference(sheet, Sheet()) == "igual", $"guardar e abrir a estante: {Difference(sheet, Sheet())}");
                r = (OffcutRack)G.grid[C(15, 17)];
                Check(r.Count == 12 && r.Bins.Distinct().Count() == 12, $"guardada e aberta, tem {r.Count}");
                G.RemoveEntity(G.grid.entities.First(e => e is Feeder));
                foreach (var e in G.grid.entities.Where(e => e is Belt).ToArray()) G.RemoveEntity(e);
                r.Gives = true;
                yield return Run(4);
                Check(r.Count == 12 && !r.Opens, "sem tapete à frente não devolve");
                G.PlaceBelts(Way(C(15, 18), C(15, 22)).ToList(), true);
                var bin = G.PlaceBin(C(15, 23), 0);
                G.RefreshBelts();
                yield return Run(60, () => bin.Gone == 12);
                Check(r.Count == 0 && bin.Gone == 12, $"devolveu tudo: sobram {r.Count}, chegaram {bin.Gone}");
                // Outro material, depois de vazia; e um diferente enquanto tem alguma coisa.
                r.Gives = false;
                Line(new RawKind(RawForm.Barra, Substance.Ferro), 60, C(15, 12), 0, 4);
                G.RefreshBelts();
                yield return Run(40, () => r.Count > 0);
                Check(r.Of == Substance.Ferro, "vazia, aceita outro material");
                Line(bar, 60, C(16, 12), 0, 4);
                G.RefreshBelts();
                yield return Run(12, () => r.Refusing != null);
                Check(r.Refusing != null && r.Refusing.StartsWith("só tem ferro"), $"com ferro, recusa madeira: {r.Refusing}");
            }
            {
                Clean();
                Line(SenseWood, 60, C(15, 12), 0, 4);
                var r = (OffcutRack)G.PlaceGear(GearKind.Sobras, C(15, 17), 0);
                G.RefreshBelts();
                yield return Run(12, () => r.Refusing != null);
                Check(r.Count == 0 && r.Refusing != null, $"um cubo inteiro não cabe: {r.Refusing}");
                // Copiar e colar.
                var line = new Lines(G).Copy(0, new Entity[] { r });
                Check(line != null && line.gears.Count == 1 && line.gears[0].parts.Count == 0 && line.Value == Gear.Price(GearKind.Sobras), $"a cópia vale {line?.Value} €");
            }
        }
    }

}
