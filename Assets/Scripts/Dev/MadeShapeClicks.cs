using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    public sealed partial class AutoTest
    {
        /// <summary>A peça final de cada máquina na lista de formas, e o aviso quando a máquina de origem muda (-parte formasdasmaquinas).</summary>
        IEnumerator MadeShapeClicks()
        {
            var g = Game.I;
            g.simSpeed = 0;
            var w = g.workshop;
            string file = Path.Combine(Game.saveFolder, "formas.json");
            Dev.GameCheck.SetMoney(100000000);
            foreach (var e in g.grid.entities.Where(e => e is Machine || e is Belt).ToArray()) g.RemoveEntity(e);
            ToolStep Cut(float at) => new ToolStep { type = ToolType.Lamina, tilt = 0, pos = new Vector3(0.5f, at, 0.5f), offcut = Offcut.Saida2 };
            ToolStep Hole(float x) => new ToolStep { type = ToolType.Broca, tilt = 0, diameter = 0.2f, pos = new Vector3(x, 0.5f, 0.5f) };
            MachineBlueprint Put(string name, int x, int z, params ToolStep[] steps)
            {
                var b = ReachTrial.Make(name, 2, steps);
                g.library.Save(b);
                Check(g.PlaceMachine(b, new Vector2Int(x, z), 1) != null, name + " está na fábrica");
                return b;
            }
            void Change(MachineBlueprint b, float at)
            {
                var c = g.library.Find(b.id).Clone(false);
                c.steps[0].pos.y = at;
                g.Keep(c, null, false);
            }
            PartShape Makes(MachineBlueprint b) => PairPart.Final(g.library.Find(b.id), g.orders, g.library);
            VisualElement Moved() => Root.Q("ws-moved");
            VisualElement[] Cards(string kind = "ws-after-") => Root.Q("ws-seek-grid").Query<Button>().ToList().Where(b => b.name.StartsWith(kind)).ToArray();
            string Says(VisualElement e) => string.Join(" / ", e.Query<Label>().ToList().Select(l => l.text));

            var a = Put("Corte A", 4, 4, Cut(0.3f));
            var twin = Put("Corte B", 8, 4, Cut(0.3f));
            var left = Put("Furo da esquerda", 4, 8, Hole(0.3f));
            var right = Put("Furo da direita", 8, 8, Hole(0.7f));
            var drawn = ReachTrial.Make("Só no papel", 2, Cut(0.8f));
            g.library.Save(drawn);
            Check(RealPiece.Alike(Makes(left), Makes(right)) && !RealPiece.Same(Makes(left), Makes(right)) && RealPiece.Same(Makes(a), Makes(twin)), "um furo noutro sítio é outra peça, e dois cortes iguais são a mesma");

            g.OpenWorkshop(null);
            yield return Wait(0.5f);
            yield return ClickUi("ws-material");
            float from = Time.realtimeSinceStartup;
            yield return ClickUi("ws-other");
            yield return Wait(0.4f);
            Check(Seen(Root.Q("ws-seek-made")) && Root.Q("ws-seek-made").ClassListContains("on") && Cards().Length == 3, $"abre em Das máquinas, com um cartão por peça diferente: {string.Join(" | ", Cards().Select(Says))}");
            Check(Cards().Any(c => Says(c).Contains("e mais 1")) && Cards().All(c => c.Query<Button>().ToList().Count(b => b.name.StartsWith("ws-drop-")) == 0), "as duas máquinas iguais dão um só cartão, e estes não se apagam à mão");
            Check(!File.Exists(file) && g.shapes.List().Count == 0, "nada se guardou em ficheiro");
            Shot("das_maquinas");
            yield return Wait(0.3f);
            var seek = Root.Q<TextField>("ws-seek");
            seek.value = "corte a";
            yield return Wait(0.3f);
            bool one = Cards().Length == 1;
            seek.value = "corte b";
            yield return Wait(0.3f);
            Check(one && Cards().Length == 1, "procura-se pelo nome de qualquer uma das duas");
            KeepShape(drawn, 0, "Guardada à mão");
            seek.value = "guardada";
            yield return ClickUi("ws-seek-back");
            yield return ClickUi("ws-other");
            yield return Wait(0.3f);
            Check(Cards().Length == 0 && Seen(Root.Q("ws-seek-else")), "o que não está nesta parte diz-se que está na outra");
            Shot("na_outra");
            yield return Wait(0.3f);
            yield return ClickUi("ws-seek-else");
            yield return Wait(0.3f);
            Check(Root.Q("ws-seek-kept").ClassListContains("on") && Cards().Length == 1 && Cards()[0].Q("ws-drop-Guardada à mão") != null, "um clique mostra-a em Guardadas por mim");
            Root.Q<TextField>("ws-seek").value = "";
            yield return Wait(0.2f);
            Shot("guardadas");
            yield return Wait(0.3f);

            // Escolhe-se a de uma máquina, e a máquina nova vai para a fábrica.
            yield return ClickUi("ws-seek-made");
            yield return Wait(0.3f);
            string card = Cards().First(c => Says(c).Contains("Corte")).name;
            yield return ClickUi(card);
            yield return Wait(0.5f);
            var old = Makes(a);
            Check(RealPiece.Same(w.Entering(0), old) && Root.Q(card).ClassListContains("on") && !Seen(Moved()), "clicar põe a peça da máquina a entrar, sem aviso nenhum");
            w.Draft.name = "Continua";
            w.Draft.steps.Add(Hole(0.5f));
            w.Changed(true);
            yield return Wait(0.4f);
            w.Save(null);
            yield return Wait(0.3f);
            var next = g.library.items.Find(b => b.name == "Continua");
            g.build.SetMode(BuildMode.Select);
            Check(next != null && RealPiece.Source(RealPiece.Find(next.after)) is string s0 && (s0 == a.id || s0 == twin.id) && g.PlaceMachine(next, new Vector2Int(12, 4), 1) != null, "guardada, sabe de que máquina veio a peça");
            var source = RealPiece.Source(RealPiece.Find(next.after)) == a.id ? a : twin;

            // A de origem muda.
            var was = Makes(next);
            Change(source, 0.6f);
            Check(RealPiece.Same(Makes(next), was), "mudar a de origem não muda a que já a usa");
            var read = JsonUtility.FromJson<MachineBlueprint>(JsonUtility.ToJson(g.library.Find(next.id)));
            Check(read.after == next.after, "e o ficheiro das máquinas guarda isso");
            g.OpenWorkshop(g.library.Find(next.id));
            yield return Wait(0.6f);
            Check(Seen(Moved()) && Says(Moved()).Contains(source.name) && RealPiece.Same(w.Entering(0), old), "ao abri-la, o aviso diz que mudou, e a peça ainda é a de antes: " + Says(Moved()));
            var box = Moved().worldBound;
            Check(!box.Overlaps(Root.Q("ws-head").worldBound) && box.xMax < Root.panel.visualTree.worldBound.width * 0.86f, "o aviso não tapa nada");
            Shot("aviso");
            yield return Wait(0.3f);
            yield return ClickUi("ws-moved-no");
            yield return Wait(0.3f);
            Check(!Seen(Moved()) && RealPiece.Same(w.Entering(0), old), "Manter fecha-o e não muda nada");
            g.CloseWorkshop(null);
            g.OpenWorkshop(g.library.Find(next.id));
            yield return Wait(0.5f);
            Check(!Seen(Moved()), "e não volta a perguntar pela mesma mudança");
            g.CloseWorkshop(null);
            Change(source, 0.5f);
            g.OpenWorkshop(g.library.Find(next.id));
            yield return Wait(0.5f);
            Check(Seen(Moved()), "se mudar outra vez, volta");
            yield return ClickUi("ws-moved-yes");
            yield return Wait(0.5f);
            Check(!Seen(Moved()) && RealPiece.Same(w.Entering(0), Makes(source)) && !RealPiece.Same(w.Entering(0), old), "Atualizar põe a peça nova a entrar");
            Shot("atualizada");
            yield return Wait(0.3f);
            yield return ClickUi("ws-undo");
            yield return Wait(0.4f);
            Check(RealPiece.Same(w.Entering(0), old) && Seen(Moved()), "e pode-se desfazer");
            yield return ClickUi("ws-redo");
            yield return Wait(0.4f);
            w.Save(null);
            yield return Wait(0.3f);
            g.OpenWorkshop(g.library.Find(next.id));
            yield return Wait(0.5f);
            Check(!Seen(Moved()) && RealPiece.Same(w.Entering(0), Makes(source)), "guardada, abre com a nova e sem aviso");
            yield return ClickUi("ws-material");
            yield return Wait(0.4f);
            Check(Cards().Length == 4 && Cards().Count(c => c.ClassListContains("on")) == 1 && !Cards().Any(c => Says(c).Contains("Continua")), $"a mudança mudou o cartão da máquina, e a que está aberta não se mostra a si própria: {string.Join(" | ", Cards().Select(Says))}");
            g.CloseWorkshop(null);

            // Tirar a máquina da fábrica tira o cartão.
            g.RemoveEntity(g.grid.entities.First(e => e is Machine m && m.bp.id == source.id));
            g.OpenWorkshop(g.library.Find(next.id));
            yield return Wait(0.5f);
            Check(!Seen(Moved()) && RealPiece.Same(w.Entering(0), Makes(source)), "sem a máquina de origem, a peça fica e não há aviso");
            yield return ClickUi("ws-material");
            yield return ClickUi("ws-other");
            yield return ClickUi("ws-seek-made");
            yield return Wait(0.3f);
            Check(Cards().Length == 3 && !Cards().Any(c => c.name.EndsWith(source.id)), "e o cartão dela saiu da lista");
            g.CloseWorkshop(null);

            // Na de juntar é igual, e a posição da peça mantém-se.
            g.OpenWorkshop(null);
            yield return Wait(0.4f);
            yield return ClickUi("kind-join");
            yield return Wait(0.4f);
            yield return ClickUi("ws-pair-2");
            yield return ClickUi("ws-pick-machines");
            yield return Wait(0.3f);
            var rest = source == a ? twin : a;
            yield return ClickUi(Cards("ws-from-").First(c => Says(c).Contains(rest.name)).name);
            yield return Wait(0.4f);
            Check(RealPiece.Same(w.Entering(1), Makes(rest)), "na de juntar escolhe-se da mesma lista");
            Shot("juntar");
            yield return Wait(0.3f);
            w.Draft.pair[1].turn = 1;
            w.Draft.name = "Junta";
            w.Changed(true);
            w.Save(null);
            yield return Wait(0.3f);
            var join = g.library.items.Find(b => b.name == "Junta");
            g.build.SetMode(BuildMode.Select);
            Change(rest, 0.45f);
            g.OpenWorkshop(join);
            yield return Wait(0.6f);
            Check(Seen(Moved()), "e o aviso também aparece: " + (Moved() != null ? Says(Moved()) : ""));
            yield return ClickUi("ws-moved-yes");
            yield return Wait(0.5f);
            Check(!Seen(Moved()) && w.Draft.pair[1].turn == 1 && RealPiece.Same(w.Entering(1), PairPart.Turned(Makes(rest), 1)), "Atualizar troca a peça 2 e deixa-a virada como estava");
            Shot("juntar_atualizada");
            yield return Wait(0.3f);
            g.CloseWorkshop(null);
            Check(g.shapes.List().Count == 1, "as guardadas à mão ficaram como estavam");

            // Com todas as máquinas da pasta na fábrica: quanto demora a abrir a lista.
            foreach (var e in g.grid.entities.Where(e => e is Machine).ToArray()) g.RemoveEntity(e);
            g.ResizeWarehouse(4, 4);
            // Cópias dos ficheiros do jogador, se alguém as lá pôs: o ensaio nunca lê os verdadeiros.
            string his = Path.Combine(Game.saveFolder, "copia-maquinas.json"), forms = Path.Combine(Game.saveFolder, "copia-formas.json");
            if (File.Exists(his)) { g.library.items.Clear(); g.library.items.AddRange(new BlueprintLibrary(his).items); }
            if (File.Exists(forms))
            {
                g.shapes = new SavedShapes(forms);
                Check(g.shapes.List().Count > 0, $"as {g.shapes.List().Count} formas do jogador leem-se todas");
            }
            int put = 0;
            var spots = from z in Enumerable.Range(0, FactoryGrid.Height / 4) from x in Enumerable.Range(0, FactoryGrid.Width / 4) select new Vector2Int(x * 4 + 2, z * 4 + 2);
            var free = new System.Collections.Generic.Queue<Vector2Int>(spots);
            foreach (var b in g.library.items.ToArray()) while (free.Count > 0) if (g.PlaceMachine(b, free.Dequeue(), 1) != null) { put++; break; }
            yield return Wait(0.5f);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var all = MadeShapes.List(g, "");
            double first = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            MadeShapes.List(g, "");
            log.Add($"      {put} máquinas diferentes na fábrica dão {all.Count} peças: {first:0} ms da primeira vez, {clock.Elapsed.TotalMilliseconds:0.0} ms depois");
            g.OpenWorkshop(null);
            yield return Wait(0.5f);
            yield return ClickUi("ws-material");
            float slow = 0;
            yield return ClickUi("ws-other");
            for (float until = Time.unscaledTime + 1; Time.unscaledTime < until;) { slow = Mathf.Max(slow, Time.unscaledDeltaTime); yield return null; }
            log.Add($"      a imagem mais demorada ao abrir a lista: {slow * 1000:0} ms");
            Shot("muitas");
            yield return Wait(0.3f);
            if (File.Exists(forms))
            {
                yield return ClickUi("ws-seek-kept");
                yield return Wait(0.8f);
                Check(Says(Root.Q("ws-seek-kept")).Contains(g.shapes.List().Count.ToString()), "e estão todas em Guardadas por mim: " + Says(Root.Q("ws-seek-kept")));
                Shot("as_dele");
                yield return Wait(0.3f);
            }
            g.CloseWorkshop(null);
        }
    }
}
