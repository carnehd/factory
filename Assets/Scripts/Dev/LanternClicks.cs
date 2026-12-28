using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O pedido do lampião nos menus, e o que a Oficina diz de cada peça (-parte lampiao).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator LanternClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            var o = g.orders.Current;
            g.simSpeed = 0;
            Check(o.title == Lantern.Title, "o lampião é o pedido atual: " + o.title);
            g.hud.OpenOrders(0);
            yield return Wait(1.2f);
            Check(Seen(Root.Q("order-part-0")) && Root.Q("order-part-11") != null && Root.Q("order-part-last") != null, "a coluna Pedidos mostra as 7 peças e os 6 passos da montagem");
            Shot("lampiao_pedidos");
            yield return Wait(0.4f);
            for (int i = 0; i < o.parts.Length + o.stages.Length; i++)
            {
                yield return ClickUi("order-part-" + i);
                yield return Wait(0.3f);
                string how = Root.Q<Label>("orders-how")?.text ?? "", want = i < o.parts.Length ? o.partHints[i] : o.stageHints[i - o.parts.Length];
                Check(how.Contains(want), $"receita à vista: {Root.Q("orders-hero").Q<Label>(className: "orders-name").text}");
                if (i == 0 || i == 9) { Shot("lampiao_coluna_" + i); yield return Wait(0.4f); }
            }
            yield return ClickUi("order-part-4");
            Check(Root.Q("orders-hero").Q<Label>(className: "orders-name").text == "Copo", "o clique mostra logo o copo");
            yield return ClickUi("order-draw");
            yield return Wait(0.5f);
            Check(w.IsOpen && w.Draft.IsFurnace, "Desenhar copo abre no forno");
            yield return ClickUi("ws-order");
            yield return Wait(1);
            Check(Seen(Root.Q("ws-want-12")), "o pedido abre a lista: o lampião, as 7 peças e os passos");
            var list = Root.Q("ws-want").worldBound;
            Check(list.yMax < Root.Q("ws-bar").worldBound.yMin && Root.Q("ws-want-12").worldBound.yMax <= list.yMax, $"a lista cabe toda ({list.width:0} × {list.height:0}, até {list.yMax:0} de {Root.worldBound.height:0})");
            var cut = Root.Q("ws-want").Query<Label>().ToList().Where(l => l.resolvedStyle.whiteSpace == WhiteSpace.Normal ? l.MeasureTextSize(l.text, l.worldBound.width + 1, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y > l.parent.worldBound.height + 1 : l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x > l.worldBound.width + 1).Select(l => l.text).ToList();
            Check(cut.Count <= 3, "os nomes leem-se na lista; cortados: " + string.Join(", ", cut));
            yield return ClickUi("ws-want-1");
            yield return Wait(0.8f);
            Shot("lampiao_base");
            yield return Wait(0.4f);
            yield return ClickUi("ws-want-0");
            yield return Wait(0.8f);
            Shot("lampiao_fixo");
            yield return Wait(0.4f);
            yield return ClickUi("ws-look-close");
            yield return ClickUi("ws-want-close");
            g.CloseWorkshop(null);
            g.hud.OpenOrders(0);
            yield return Wait(0.4f);
            yield return ClickUi("order-part-9");
            yield return Wait(0.3f);
            yield return ClickUi("order-draw");
            yield return Wait(0.5f);
            Check(w.IsOpen && w.Draft.IsAssembler, "Desenhar montagem abre na máquina de juntar");
            g.CloseWorkshop(null);

            string Says() => Root.Q(className: "workshop").Query<Label>().ToList().Where(Seen).Select(l => l.text).FirstOrDefault(t => t != null && (t == wantedName || t == "Falta pintar" || t == "Serve")) ?? "?";
            var mine = new Dictionary<string, MachineBlueprint>();
            float slow = 0;
            IEnumerator Show(MachineBlueprint bp, string name, bool good, string says)
            {
                wantedName = says;
                g.library.Save(bp);
                mine[name] = bp;
                float t = Time.realtimeSinceStartup;
                g.OpenWorkshop(bp);
                slow = Mathf.Max(slow, Time.realtimeSinceStartup - t);
                yield return Wait(0.4f);
                Check(w.Serves == good && Says() == says, $"{name}: a Oficina diz {Says()} ({(w.Serves ? "certa" : "ainda não")})");
                Shot("lampiao_" + mine.Count + "_" + name.Replace(' ', '_'));
                yield return Wait(0.35f);
                g.CloseWorkshop(null);
                yield return Wait(0.1f);
            }
            foreach (var p in Lantern.Pieces())
            {
                var bp = new MachineBlueprint { name = p.name, rawForm = p.raw.form, rawOf = p.raw.substance == Substance.Areia ? Substance.Vidro : p.raw.substance };
                bp.steps.AddRange(p.steps);
                yield return Show(bp, p.name, true, p.name);
            }
            IEnumerator Join(string name, string a, string b, Fixing f, bool good, string says)
            {
                var bp = new MachineBlueprint { name = name, steps = { Lantern.Fix(f) } };
                foreach (string n in new[] { a, b })
                {
                    var s = PairPart.Final(mine[n], g.orders, g.library);
                    if (s == null) { Check(false, $"{name}: a peça de {n} não aparece na Oficina"); yield break; }
                    bp.pair.Add(PairPart.From(mine[n], s));
                }
                yield return Show(bp, name, good, says);
            }
            yield return Join("Base com anel", "Base", "Anel", Fixing.Encaixe, true, "Base com anel");
            yield return Join("Pé", "Base com anel", "Haste", Fixing.Encaixe, true, "Pé");
            yield return Join("Tampa com puxador", "Tampa", "Puxador", Fixing.Pregos, true, "Tampa com puxador");
            yield return Join("Prato com copo", "Prato", "Copo", Fixing.Encaixe, true, "Prato com copo");
            yield return Join("Cabeça", "Prato com copo", "Tampa com puxador", Fixing.Cola, true, "Cabeça");
            yield return Join("Montado", "Pé", "Cabeça", Fixing.Solda, false, "Falta pintar");
            Check(slow < 3, $"abrir a Oficina com a peça mais pesada leva {slow:0.0} s");
            var bad = new MachineBlueprint { name = "Errada", steps = { new ToolStep { type = ToolType.Lamina } } };
            yield return Show(bad, "Errada", false, "Base");
            g.OpenWorkshop(null);
            yield return Wait(0.4f);
            Check(!w.Draft.IsAssembler, "uma máquina nova abre no braço, para se fazer uma peça");
            g.CloseWorkshop(null);
        }
        string wantedName;
    }
}
