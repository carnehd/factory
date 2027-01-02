using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O que se vê no ecrã a andar a pé: a mira, as teclas, e a etiqueta do que se tem à frente.</summary>
    public sealed partial class Hud
    {
        VisualElement walkUi, walkCard;
        Label walkName, walkWhy, walkKey;
        VisualElement walkChip;
        string walkShown;

        void BuildWalk()
        {
            walkUi = Ui.Box("layer");
            walkUi.name = "walk";
            walkUi.pickingMode = PickingMode.Ignore;
            VisualElement Panel(params string[] more)
            {
                var p = Ui.Box("panel", "dk");
                foreach (string s in more) p.AddToClassList(s);
                p.style.position = Position.Absolute;
                (p.style.paddingLeft, p.style.paddingRight, p.style.paddingTop, p.style.paddingBottom) = (16, 16, 10, 12);
                walkUi.Add(p);
                return p;
            }
            var keys = Panel();
            (keys.style.left, keys.style.top) = (18, 18);
            keys.name = "walk-keys";
            keys.Add(Ui.Text("W A S D  andar\nRato  olhar\nShift  correr\nCtrl  baixar\nPage Up / Page Down  mudar de nível\nEsc ou V  vista de cima", "muted"));
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.style.position = Position.Absolute;
            (dot.style.left, dot.style.top, dot.style.width, dot.style.height) = (Length.Percent(50), Length.Percent(50), 6, 6);
            dot.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            dot.style.backgroundColor = new Color(1, 1, 1, 0.75f);
            (dot.style.borderTopLeftRadius, dot.style.borderTopRightRadius, dot.style.borderBottomLeftRadius, dot.style.borderBottomRightRadius) = (3, 3, 3, 3);
            walkUi.Add(dot);

            walkCard = Panel();
            walkCard.name = "walk-card";
            (walkCard.style.left, walkCard.style.top, walkCard.style.maxWidth) = (Length.Percent(50), Length.Percent(60), 460);
            walkCard.style.translate = new Translate(Length.Percent(-50), 0);
            walkCard.style.alignItems = Align.Center;
            walkCard.Add(walkName = Ui.Text("", "value"));
            walkCard.Add(walkChip = Ui.Box("row"));
            walkCard.Add(walkWhy = Ui.Text("", "muted", "wrap"));
            walkCard.Add(walkKey = Ui.Text("E  abrir os Detalhes", "muted"));
            (walkChip.style.marginTop, walkWhy.style.marginTop, walkKey.style.marginTop) = (6, 6, 8);
            walkWhy.style.unityTextAlign = TextAnchor.MiddleCenter;
            foreach (var e in walkUi.Query().ToList()) e.pickingMode = PickingMode.Ignore;
            root.Add(walkUi);
            walkUi.style.display = DisplayStyle.None;
        }

        /// <param name="on">Anda-se a pé: não se vê nada do que serve para construir.</param>
        /// <param name="reading">Está aberto o painel de Detalhes: só esse aparece.</param>
        public void SetWalking(bool on, bool reading)
        {
            if (walkUi == null) BuildWalk();
            if (on && !reading) SetWorkshop(true);
            else factoryUi.style.display = DisplayStyle.Flex;
            // O que fica escondido não perde o seu próprio estado, para voltar tal e qual.
            foreach (var e in factoryUi.Children()) e.style.visibility = on && e != about && e != inspect ? Visibility.Hidden : StyleKeyword.Null;
            walkUi.style.display = on && !reading ? DisplayStyle.Flex : DisplayStyle.None;
            walkShown = null;
        }

        /// <summary>A etiqueta do que está à frente de quem anda.</summary>
        public void LookingAt(Entity e, Forklift f)
        {
            string name = f != null ? game.warehouse.NameOf(f) : e != null ? NameOf(e) : "";
            if (name == "") { if (walkShown != "") walkCard.style.display = DisplayStyle.None; walkShown = ""; return; }
            var (kind, icon, text) = f != null ? StateOf(f) : StateOf(e);
            string why = e switch { Machine m => WhyOf(m), Inspector v => WhyOf(v), Checker k => WhyOf(k), Sorter o => WhyOf(o), _ => "" };
            string all = name + "|" + kind + icon + text + "|" + why;
            if (all == walkShown) return;
            walkShown = all;
            walkCard.style.display = DisplayStyle.Flex;
            walkName.text = name;
            walkChip.Clear();
            if (!string.IsNullOrEmpty(text)) walkChip.Add(Ui.Chip(kind, icon, text));
            walkWhy.text = why;
            walkWhy.style.display = why == "" ? DisplayStyle.None : DisplayStyle.Flex;
            walkKey.style.display = e is Machine or Inspector or Checker or Sorter or SenseBox { sense: { kind: SenseKind.Botão } } ? DisplayStyle.Flex : DisplayStyle.None;
        }

        internal string WalkSays => walkShown;
    }
}
