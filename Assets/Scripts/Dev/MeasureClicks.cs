using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>Os números da Oficina em centímetros (-parte cm).</summary>
    public sealed partial class AutoTest
    {
        IEnumerator MeasureClicks()
        {
            var g = Game.I;
            var w = g.workshop;
            g.simSpeed = 0;
            ToolStep S() => w.Draft.steps[w.Selected];
            VisualElement N(string what) => Root.Q("ws-number-" + what);
            string Value(string what) => N(what).Query<Label>().ToList().Last().text;
            IEnumerator Write(string what, string v)
            {
                yield return ClickUi("ws-number-" + what);
                yield return Wait(0.2f);
                var f = N(what).Q<TextField>();
                if (f != null) { f.value = v; f.Blur(); }
                yield return Wait(0.3f);
            }
            bool Warns(string says) => Root.Query<Label>().ToList().Any(l => Seen(l) && l.text != null && l.text.Contains(says));
            bool open = false;
            string Percent() => string.Join(", ", Root.Query<VisualElement>().ToList().Where(b => b.name != null && b.name.StartsWith("ws-number-") && Seen(b)).SelectMany(b => b.Query<Label>().ToList()).Where(l => l.text.Contains("%")).Select(l => l.text));
            IEnumerator Open(MachineBlueprint b)
            {
                if (open) g.CloseWorkshop(null);
                yield return Wait(0.2f);
                open = true;
                g.OpenWorkshop(b);
                yield return Wait(0.3f);
                w.Select(0);
                yield return Wait(0.5f);
            }
            MachineBlueprint One(RawForm f, params ToolStep[] s) => new MachineBlueprint { name = "Medidas", rawForm = f, steps = s.ToList() };

            g.orders.Bring("Meio bloco");
            yield return Open(One(RawForm.Cubo, new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.3f, 0.5f) }, new ToolStep { type = ToolType.Lamina, pos = new Vector3(0.5f, 0.5f, 0.5f) }));
            Check(Value("Altura") == "30 cm" && Percent() == "", "a lâmina diz a altura em centímetros: " + Value("Altura") + " " + Percent());
            Check(N("Altura").tooltip.StartsWith("30% da altura. A contar de baixo"), "a percentagem só aparece na dica: " + N("Altura").tooltip);
            Shot("medidas_lamina");
            yield return Wait(0.3f);
            yield return Write("Altura", "20");
            Check(Mathf.Abs(Processor.Apply(PartShape.Raw(RawForm.Cubo), S()).main.size.y - 0.2f) < 1e-4f && Value("Altura") == "20 cm", "escrever 20 corta a 20 cm");
            w.Select(1);
            yield return Wait(0.4f);
            Check(Value("Altura") == "15 cm" && Warns("A lâmina corta aos 15 cm e a peça tem 15 cm") == false, "o segundo corte ficou aos 15 cm, como estava: " + Value("Altura"));
            w.Select(0);
            yield return Wait(0.3f);
            yield return Write("Altura", "10");
            w.Select(1);
            yield return Wait(0.4f);
            Check(Value("Altura") == "15 cm" && Warns("lâmina corta aos 15 cm e a peça tem 10 cm de altura"), "com uma peça de 10 cm continua a marcar 15, e avisa porquê");
            Shot("medidas_aviso");
            yield return Wait(0.3f);

            // A Oficina abre com a peça do pedido.
            g.orders.Bring("Foguetão: escotilha");
            yield return Open(One(RawForm.Barra, new ToolStep { type = ToolType.Broca, diameter = 0.1f, amount = 0.5f, pos = new Vector3(0.7f, 0.5f, 0.5f) }));
            Check(Value("Lado") == "10 cm" && Value("Altura") == "0 cm" && Value("Fura até") == "25 cm" && Percent() == "", $"a broca conta do meio: {Value("Lado")}, {Value("Altura")}, e o fundo é de {Value("Fura até")} {Percent()}");
            yield return Write("Lado", "-5");
            Check(Mathf.Abs(Processor.ToolPoint(PartShape.Raw(RawForm.Barra), S()).x + 0.05f) < 1e-4f && Value("Lado") == "-5 cm", "e aceita números para o outro lado do meio");
            yield return Write("Fura até", "50");
            Check(Processor.All(S()) && Value("Fura até") == "toda", "à espessura toda diz que atravessa: " + Value("Fura até"));
            Shot("medidas_broca");
            yield return Wait(0.3f);

            g.orders.Bring("Meio bloco");
            yield return Open(One(RawForm.Cubo, new ToolStep { type = ToolType.Prensa, amount = 0.6f }));
            Check(Value("Altura final") == "60 cm" && Root.Query<VisualElement>().ToList().Any(e => e.tooltip != null && e.tooltip.Contains("Prensa 60 cm")) && Percent() == "", "a prensa diz a altura final: " + Value("Altura final"));
            yield return Write("Altura final", "45");
            Check(Mathf.Abs(Processor.Apply(PartShape.Raw(RawForm.Cubo), S()).main.size.y - 0.45f) < 1e-4f, "e deixa-a com 45 cm");
            Shot("medidas_prensa");
            yield return Wait(0.3f);

            g.orders.Bring("Foguetão: nariz");
            yield return Open(One(RawForm.Varão, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Cone, tip = 0.5f }));
            Check(Value("Diâmetro").StartsWith("39,8") || Value("Diâmetro") == "40 cm", "o torno diz o diâmetro: " + Value("Diâmetro"));
            string top = Value("Bico");
            yield return Write("Diâmetro", "30");
            Check(Value("Diâmetro") == "30 cm" && Value("Bico") == top && Percent() == "", $"mudar a base não mexe no bico: {top} e {Value("Bico")}");
            Shot("medidas_torno");
            yield return Wait(0.3f);

            g.orders.Bring("Meio bloco");
            yield return Open(One(RawForm.Cubo, new ToolStep { type = ToolType.Fresa, mill = MillMode.Caixa, path = MillPath.Retangulo, diameter = 0.1f, depth = 0.1f, size = new Vector3(0.6f, 0.8f, 0.4f) }));
            Check(Value("Comprido") == "60 cm" && Value("Largo") == "40 cm" && Percent() == "", $"a fresa diz {Value("Comprido")} por {Value("Largo")} {Percent()}");
            yield return Write("Comprido", "35");
            var dug = Processor.Apply(PartShape.Raw(RawForm.Cubo), S()).main;
            Check(Mathf.Abs(1 - dug.volume - 0.35f * 0.4f * 0.1f) < 0.0005f, $"e escava 35 por 40 por 10 ({(1 - dug.volume) * 1e6f:0} cm³)");
            Shot("medidas_fresa");
            yield return Wait(0.3f);

            yield return Open(One(RawForm.Varão, new ToolStep { type = ToolType.Torno, profile = TurnProfile.Desenho, radii = new[] { 1, 0.9f, 0.5f, 0.4f, 0.35f, 0.35f, 0.75f, 0.7f, 0 } }));
            string drawn = JsonUtility.ToJson(S());
            w.Select(-1);
            yield return Wait(0.2f);
            w.Select(0);
            yield return Wait(0.3f);
            Check(JsonUtility.ToJson(S()) == drawn, "um perfil desenhado não muda só por se abrir");
            Shot("medidas_perfil");
            yield return Wait(0.3f);
        }
    }
}
