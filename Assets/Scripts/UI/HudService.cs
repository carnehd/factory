using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O painel da manutenção à mão de um braço: as três peças, o que se viu de cada uma, para onde olhar, e sair.</summary>
    public sealed partial class Hud
    {
        VisualElement serviceUi, serviceTag;
        Label serviceSay;
        ArmService serving;
        readonly List<Action> serviceLive = new List<Action>();

        /// <param name="s">A manutenção que abriu, ou null quando acaba.</param>
        internal void ShowService(ArmService s)
        {
            serving = s;
            SetWorkshop(s != null);
            serviceUi?.RemoveFromHierarchy();
            serviceUi = null;
            serviceLive.Clear();
            if (s == null) return;
            serviceUi = Ui.Box("layer");
            serviceUi.name = "service";
            serviceUi.pickingMode = PickingMode.Ignore;
            root.Insert(root.IndexOf(factoryUi) + 1, serviceUi);
            FillService(s);
            serviceTag = Ui.Box("panel", "dk");
            serviceTag.pickingMode = PickingMode.Ignore;
            serviceTag.style.position = Position.Absolute;
            (serviceTag.style.paddingLeft, serviceTag.style.paddingRight, serviceTag.style.paddingTop, serviceTag.style.paddingBottom) = (12, 12, 5, 7);
            serviceTag.style.display = DisplayStyle.None;
            serviceTag.Add(serviceSay = Ui.Text(""));
            serviceSay.pickingMode = PickingMode.Ignore;
            serviceUi.Add(serviceTag);
        }

        void FillService(ArmService s)
        {
            var m = s.machine;
            var panel = Ui.Box("panel", "dk", "about");
            panel.name = "service-panel";
            var top = Ui.Box("about-top");
            var pic = thumbs.Machine(m.bp);
            pic.AddToClassList("about-pic");
            top.Add(pic);
            var names = Ui.Box("about-names");
            names.Add(Ui.Text("Manutenção à mão", "about-name"));
            names.Add(Ui.Text(NameOf(m), "about-material"));
            top.Add(names);
            var close = Ui.IconButton("x", null, s.Close, 14, "about-close");
            close.name = "service-close";
            close.tooltip = "Montar o que falta e sair (Esc)";
            top.Add(close);
            panel.Add(top);
            var body = Ui.Box("about-body");
            panel.Add(body);

            // As peças: um clique leva lá a vista.
            for (int i = 0; i < RealService.Zones; i++)
            {
                int z = i;
                var view = z == RealService.Shoulder ? ArmService.View.Ombro : z == RealService.Motor ? ArmService.View.Motor : ArmService.View.Punho;
                var row = Ui.Button("", () => s.Look(view), "inspect-row");
                row.name = "service-part-" + z;
                row.tooltip = "Ver de perto";
                var words = Ui.Box("inspect-words");
                words.style.marginLeft = 7;
                words.Add(Ui.Text(Balance.ArmParts[z], "inspect-size"));
                words.Add(LiveText(serviceLive, () => s.done[z] ? Said(z, "Novo") : !s.seen[z] ? "Abre para ver" : $"{Said(z, Balance.WearNames[Balance.WearState(m.wear[z])])}, {Mathf.RoundToInt(m.wear[z] * 100)}%", "inspect-stuff"));
                row.Add(words);
                row.Add(LiveText(serviceLive, () => s.done[z] ? Said(z, "Trocado") : Ui.Euro(Balance.HandPrice[z]), "inspect-time"));
                serviceLive.Add(() => row.EnableInClassList("on", s.Now == view));
                body.Add(row);
            }

            var modes = Ui.Box("inspect-modes");
            foreach (var v in new[] { ArmService.View.Braço, ArmService.View.Carrinho })
            {
                var b = Ui.Button(v.ToString(), () => s.Look(v), "inspect-mode");
                b.name = "service-view-" + v;
                serviceLive.Add(() => b.EnableInClassList("on", s.Now == v));
                modes.Add(b);
            }
            body.Add(modes);

            var end = Ui.Box("row", "about-state");
            end.style.backgroundColor = new Color(0.14f, 0.19f, 0.25f);
            var paid = Ui.Box("about-words");
            paid.style.marginLeft = 0;
            paid.Add(LiveText(serviceLive, () => s.Closing ? "A montar tudo" : $"Pago: {Ui.Euro(s.Paid)}", "about-what"));
            end.Add(paid);
            var leave = Ui.Button("Sair", s.Close, "about-fix");
            leave.name = "service-leave";
            serviceLive.Add(() => { string say = s.Ready && !s.model.Closed ? "Montar e sair" : "Sair"; if (leave.text != say) leave.text = say; leave.SetEnabled(!s.Closing); });
            end.Add(leave);
            body.Add(end);
            serviceUi.Add(panel);
            foreach (var a in serviceLive) a();
        }

        /// <summary>A palavra a concordar com a peça: a correia é a única no feminino.</summary>
        static string Said(int zone, string word) => zone == RealService.Wrist ? word.Substring(0, word.Length - 1) + "a" : word;

        internal void TickService() { foreach (var a in serviceLive) a(); }

        /// <summary>A frase ao lado do rato. at é em pontos do ecrã, a contar de baixo.</summary>
        internal void ServiceTag(string s, Vector2 at)
        {
            if (serviceTag == null) return;
            serviceTag.style.display = s == "" ? DisplayStyle.None : DisplayStyle.Flex;
            if (s == "" || serviceTag.panel == null) return;
            serviceSay.text = s;
            Vector2 p = RuntimePanelUtils.ScreenToPanel(serviceTag.panel, new Vector2(at.x, Screen.height - at.y));
            (serviceTag.style.left, serviceTag.style.top) = (p.x + 20, p.y + 16);
        }

        internal string ServiceSays => serviceTag != null && serviceTag.style.display != DisplayStyle.None ? serviceSay.text : "";
    }
}
