using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>A inspeção mostra a peça mal entra, separa-a em elementos e mede distâncias, com o rato (-parte elementos).</summary>
    public sealed partial class AutoTest
    {
        /// <summary>O botão de cada elemento leva à máquina que lhe deu a forma.</summary>
        IEnumerator Makers(Game g, Inspector v)
        {
            MachineBlueprint Cut(string name, RawForm f, float high) => new MachineBlueprint { name = name, rawForm = f, steps = { new ToolStep { type = ToolType.Lamina, offcut = Offcut.Saida1, pos = new Vector3(0.5f, high, 0.5f) } } };
            var half = g.PlaceMachine(Cut("Meio cubo", RawForm.Cubo, 0.5f), C(6, 7), 1);
            var third = g.PlaceMachine(Cut("Um terço", RawForm.Cubo, 0.3f), C(6, 11), 1);
            PartShape a = PairPart.Final(half.bp, g.orders, g.library), b = PairPart.Final(third.bp, g.orders, g.library), left = PairPart.Final(third.bp, g.orders, g.library, 0, 1), raw = PartShape.Raw(RawForm.Varão);
            // Empilhadas: meio cubo, o terço rodado a 30 graus, um varão comprado, a sobra do terço de pé, e uma que ninguém faz.
            var odd = Processor.ApplyCached(raw, new ToolStep { type = ToolType.Lamina, offcut = Offcut.Saida1, pos = new Vector3(0.5f, 0.77f, 0.5f) }).main;
            var parts = new System.Collections.Generic.List<SolidPart>();
            float top = 0;
            foreach (var s in new[] { a, Processor.Turned(b, 30), raw, PairPart.Turned(left, 1), odd })
            {
                foreach (var body in s.bodies) parts.Add(body.Moved(new V3d(0, top + s.size.y / 2, 0)));
                top += s.size.y;
            }
            var made = new PartShape(parts, out _);
            v.Enter(new PartItem(made, g.world), v.cell, 1, 0);
            yield return Wait(0.3f);
            yield return ClickUi("inspect-parts");
            yield return Wait(1);
            string Tip(int i) => Root.Q("large-maker-" + i).tooltip;
            for (int i = 0; i < 5; i++) log.Add($"      {i + 1}: {Tip(i)}");
            Check(Tip(0).Contains("Meio cubo") && Tip(1).Contains("Um terço") && Tip(3).Contains("Um terço"), "cada elemento sabe a máquina que o fez, também rodado e quando é a sobra");
            Check(Tip(2).StartsWith("Comprado") && Tip(4).StartsWith("Nenhuma"), "o comprado e o que ninguém faz dizem-no");
            Check(Root.Q("large-maker-0").worldBound.xMax <= Root.Q("large-bit-0").worldBound.xMax && Root.Q("large-bit-0").Query<Label>().ToList().TrueForAll(l => l.worldBound.xMax <= Root.Q("large-maker-0").worldBound.xMin + 1), "o botão cabe na linha sem tapar as medidas");
            Shot("maquinas");
            yield return Wait(0.3f);
            yield return ClickUi("large-maker-2");
            yield return Wait(0.3f);
            Check(g.hud.LargeOpen, "sem máquina, o botão não leva a lado nenhum");
            yield return ClickUi("large-maker-1");
            yield return Wait(0.8f);
            var to = At(FactoryGrid.World(third.cells[0]));
            Check(!g.hud.LargeOpen && g.hud.Shown == third && to.x > 0 && to.x < Screen.width && to.y > 0 && to.y < Screen.height, "um clique fecha a janela e mostra essa máquina escolhida");
            Shot("na_maquina");
            yield return Wait(0.3f);

            // Uma peça de um só elemento tem o botão em cima.
            v.OnRemoved();
            g.hud.ShowCard(v);
            v.Enter(new PartItem(a, g.world), v.cell, 1, 0);
            yield return Wait(0.4f);
            yield return ClickUi("inspect-parts");
            yield return Wait(0.5f);
            Check(Seen(Root.Q("large-maker-0")) && Root.Q("large-maker-0").tooltip.Contains("Meio cubo"), "numa peça simples, o botão Ver máquina fica em cima");
            Shot("maquina_simples");
            yield return Wait(0.3f);
            yield return ClickUi("large-maker-0");
            yield return Wait(0.6f);
            Check(g.hud.Shown == half, "e leva à máquina");
            v.OnRemoved();
            g.hud.ShowCard(v);
            yield return Wait(0.3f);
        }

        /// <summary>Numa fábrica guardada: quem fez cada elemento da peça de cada máquina, e quanto pesa a procura (-parte fabricantes).</summary>
        IEnumerator FullMakers()
        {
            var g = Game.I;
            g.SetSpeed(1);
            yield return Wait(4);
            var seen = new System.Collections.Generic.HashSet<PartShape>();
            int asked = 0, known = 0, bought = 0, own = 0, single = 0;
            float longest = 0, slowest = 0, cut = 0;
            foreach (var m in g.grid.entities.OfType<Machine>().ToList())
            {
                if (m.bp.IsBooth || !(PairPart.Final(m.bp, g.orders, g.library, 0, PairPart.Main(m.bp)) is PartShape s) || !seen.Add(s)) continue;
                float at = Time.realtimeSinceStartup;
                var bits = PieceBits.Of(s);
                cut = Mathf.Max(cut, Time.realtimeSinceStartup - at);
                var who = new ShapeMakers(g, bits);
                float from = Time.realtimeSinceStartup;
                while (!who.Done)
                {
                    at = Time.realtimeSinceStartup;
                    who.Step(3);
                    longest = Mathf.Max(longest, Time.realtimeSinceStartup - at);
                    yield return null;
                }
                slowest = Mathf.Max(slowest, Time.realtimeSinceStartup - from);
                asked += who.of.Length;
                known += who.of.Count(f => f.machine != null);
                bought += who.of.Count(f => f.bought);
                if (s.bodies.Count == 1) { single++; if (who.of[0].machine?.bp == m.bp) own++; }
                log.Add($"      {m.bp.name}: " + string.Join(", ", who.of.Select(f => f.bought ? "comprado" : f.machine?.bp.name ?? "ninguém")));
            }
            Check(asked > 0 && known + bought == asked, $"{g.grid.entities.OfType<Machine>().Count()} máquinas, {seen.Count} peças, {asked} elementos: {known} com máquina, {bought} comprados");
            log.Add($"      peças simples que apontam para a própria máquina: {own} de {single}; separar: {cut * 1000:0} ms; o bocado mais demorado: {longest * 1000:0} ms; a procura mais demorada: {slowest * 1000:0} ms");
        }

        IEnumerator ElementClicks()
        {
            var g = Game.I;
            foreach (var e in g.grid.entities.Where(e => e.Removable && !(e is Dock)).ToArray()) g.RemoveEntity(e);
            typeof(Game).GetProperty(nameof(Game.Money)).SetValue(g, 50000);
            g.simSpeed = 0;
            g.warehouse.Endless = true;
            var v = InspectorTrial.Build(g);
            foreach (var e in g.grid.entities.Where(e => e is Machine).ToArray()) g.RemoveEntity(e);
            g.rig.LookAt(new Vector3(12, 0.4f, 7f), 8, 0, 48);
            var tower = g.orders.Current.target;
            int n = tower.bodies.Count;
            g.hud.ShowHelp(false);
            g.hud.ShowCard(v);
            yield return Wait(0.8f);
            string Text(string of) => string.Join(" | ", Root.Q(of).Query<Label>().ToList().Where(Seen).Select(l => l.text));
            Check(!Seen(Root.Q("inspect-piece")), "sem nenhuma peça, não mostra nada");

            // Mal entra, e a deixar seguir.
            v.Enter(new PartItem(tower, g.world), v.cell, 1, 0);
            yield return Wait(0.3f);
            Check(!v.Stopping && v.Current == null && Seen(Root.Q("inspect-piece")) && Text("inspect-piece").StartsWith("Na máquina") && Text("inspect-piece").Contains(" cm"), "mal entra, a peça aparece com as medidas: " + Text("inspect-piece"));
            Shot("a_entrar");
            yield return Wait(0.3f);
            g.simSpeed = 1;
            yield return Until(() => !v.Here, 10);
            g.simSpeed = 0;
            yield return Wait(0.3f);
            Check(Seen(Root.Q("inspect-piece")) && Text("inspect-piece").StartsWith("Última que passou"), "depois de sair fica a última à vista");
            var panel = Root.Q("inspect").worldBound;
            Check(panel.yMax < Root.worldBound.height - 60, $"o painel cabe (até {panel.yMax:0} de {Root.worldBound.height:0})");

            // Separada.
            Check(Text("inspect-parts") == $"Elementos ({n})", "o botão diz quantos elementos tem: " + Text("inspect-parts"));
            float from = Time.realtimeSinceStartup;
            yield return ClickUi("inspect-parts");
            Check(g.hud.LargeOpen, $"abre a peça em grande ({(Time.realtimeSinceStartup - from) * 1000:0} ms com o clique)");
            yield return Wait(1);
            var look = g.hud.LargeView;
            var box = Root.Q("large-box").worldBound;
            Check(look.Apart && look.Bits.Count == n && Root.Query<VisualElement>().Where(x => x.name != null && x.name.StartsWith("large-bit-")).ToList().Count == n, $"separada, com os {n} elementos na lista");
            Check(box.xMin >= 0 && box.yMin >= 0 && box.xMax <= Root.worldBound.width && box.yMax <= Root.worldBound.height, $"a janela cabe ({box.width:0} × {box.height:0} em {Root.worldBound.width:0} × {Root.worldBound.height:0})");
            int over = 0;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < i; j++)
                {
                    PieceBit a = look.Bits[i], b = look.Bits[j];
                    Bounds A = new Bounds(), B = new Bounds();
                    A.SetMinMax(a.min + a.apart, a.max + a.apart);
                    B.SetMinMax(b.min + b.apart, b.max + b.apart);
                    if (A.Intersects(B)) over++;
                }
            Check(over == 0, $"nenhum elemento fica metido noutro ({over})");
            for (int i = 0; i < n; i++) log.Add($"      {i + 1}: {look.Bits[i].size * 100} cm, sai {look.Bits[i].apart * 100}, {look.Bits[i].corners.Count} cantos, {look.Bits[i].middles.Count} centros, {look.Bits[i].shape.substance}");
            Shot("separada");
            yield return Wait(0.3f);

            // Um sozinho, pela lista e pela peça.
            yield return MoveTo(ScreenOf(Root.Q("large-bit-1")));
            yield return Wait(0.3f);
            Check(look.Over == 1 && Text("large-view").Contains(" cm"), "o rato numa linha mostra as medidas desse elemento: " + Text("large-view"));
            Shot("por_cima");
            yield return Wait(0.3f);
            yield return ClickUi("large-bit-1");
            yield return MoveTo(new Vector2(30, 30));
            yield return Wait(0.4f);
            Check(look.Only == 1 && Seen(Root.Q("large-all")), "um clique mostra-o sozinho");
            Shot("sozinho");
            yield return Wait(0.3f);
            yield return ClickUi("large-all");
            yield return Wait(0.3f);
            Check(look.Only < 0, "Ver todos volta à peça");
            yield return ClickUi("large-split");
            yield return Wait(0.7f);
            yield return MoveTo(new Vector2(30, 30));
            yield return Wait(0.3f);
            Check(!look.Apart && Text("large-view").Split('|').Length == 3, "Separar outra vez junta-a, com as medidas da peça toda: " + Text("large-view"));
            Shot("junta");
            yield return Wait(0.3f);
            yield return Click(ScreenOf(look.view));
            yield return Wait(0.3f);
            Check(look.Only >= 0, $"um clique na própria peça mostra sozinho o elemento que lá está ({look.Only + 1})");
            yield return Click(ScreenOf(look.view));
            yield return Wait(0.3f);
            Check(look.Only < 0, "e outro clique volta a mostrá-los todos");

            // Medir: dois cantos da base que se veem.
            yield return ClickUi("large-measure");
            yield return Wait(0.3f);
            Check(Text("large-view").Contains("Clica no primeiro ponto"), "Medir pede o primeiro ponto");
            var cam = GameObject.Find("Peça do pedido em grande").GetComponentInChildren<Camera>();
            var part = cam.transform.parent.Find("Peça");
            Vector2 At(Vector3 p)
            {
                var q = cam.WorldToViewportPoint(part.TransformPoint(p));
                var r = look.view.worldBound;
                var all = Root.panel.visualTree.layout.size;
                return new Vector2((r.x + q.x * r.width) / all.x * Screen.width, (1 - (r.y + (1 - q.y) * r.height) / all.y) * Screen.height);
            }
            var lowest = look.Bits[0];
            Vector3 one = lowest.corners.OrderBy(c => (At(c) - new Vector2(0, 0)).magnitude).First();
            Vector3 two = lowest.corners.Where(c => Mathf.Abs(c.y - one.y) < 0.001f).OrderByDescending(c => At(c).x).First();
            yield return Click(At(one) + new Vector2(4, 3));
            yield return Wait(0.2f);
            Check(look.Picks == 1, "o primeiro ponto fica marcado");
            yield return Click(At(two) + new Vector2(-4, 3));
            yield return Wait(0.3f);
            Check(look.Picks == 2 && Mathf.Abs(look.Between.magnitude - (one - two).magnitude) < 0.0005f, $"cola-se aos cantos: {look.Between.magnitude * 100:0.0} cm, e são {(one - two).magnitude * 100:0.0}: " + Text("large-view"));
            Shot("medida");
            yield return Wait(0.3f);
            float had = look.Between.magnitude;
            yield return ClickUi("large-split");
            yield return Wait(0.7f);
            Check(look.Picks == 2 && look.Between.magnitude == had && Text("large-view").Contains("com a peça junta"), "separar não muda a distância");
            Shot("medida_separada");
            yield return Wait(0.3f);
            g.hud.Back();
            yield return Wait(0.3f);
            Check(!g.hud.LargeOpen && Seen(Root.Q("inspect")), "Esc fecha só a janela");
            yield return ClickUi("inspect-measure");
            yield return Wait(0.5f);
            Check(g.hud.LargeOpen && look.Measuring && !look.Apart && look.Picks == 0, "o botão Medir abre-a já com a régua");
            g.hud.Back();

            yield return Makers(g, v);

            // Uma barra colada a 45 graus continua a medir o que mede.
            var bar = Processor.Turned(PartShape.Raw(new RawKind(RawForm.Barra, Substance.Madeira)), 45);
            var raw = PartShape.Raw(new RawKind(RawForm.Barra, Substance.Madeira)).size;
            var bit = PieceBits.Of(bar).all[0].size;
            float[] x = { raw.x, raw.y, raw.z }, y = { bit.x, bit.y, bit.z };
            System.Array.Sort(x); System.Array.Sort(y);
            Check(Enumerable.Range(0, 3).All(i => Mathf.Abs(x[i] - y[i]) < 0.002f), $"uma barra rodada a 45° mede o mesmo: {raw * 100} e {bit * 100}");

            // Uma peça de um só material e um só elemento.
            v.Enter(new PartItem(PartShape.Raw(new RawKind(RawForm.Cilindro, Substance.Alumínio)), g.world), v.cell, 1, 0);
            yield return Wait(0.4f);
            Check(Text("inspect-parts") == "Ver em grande", "numa peça simples o botão diz Ver em grande");
            yield return ClickUi("inspect-parts");
            yield return Wait(0.5f);
            Check(g.hud.LargeOpen && Root.Q("large-split") == null && !Seen(Root.Q("large-list")) && look.Bits[0].middles.Count == 2, "e abre sem lista nem Separar, com os dois centros para medir");
            Shot("simples");
            yield return Wait(0.3f);
            // Do centro da face redonda à beira dela: meio diâmetro.
            yield return ClickUi("large-measure");
            var centre = look.Bits[0].middles.OrderByDescending(m => m.y).First();
            var edge = look.Bits[0].corners.Where(c => Mathf.Abs(c.y - centre.y) < 0.001f).OrderBy(c => At(c).y).First();
            yield return Click(At(centre) + new Vector2(6, 4));
            yield return Click(At(edge) + new Vector2(0, 3));
            yield return Wait(0.3f);
            Check(Mathf.Abs(look.Between.magnitude - 0.5f) < 0.002f, $"cola-se ao centro: {look.Between.magnitude * 100:0.0} cm até à beira de um cilindro de 100: " + Text("large-view"));
            Shot("centro");
            yield return Wait(0.3f);
            g.hud.Back();
        }
    }
}
