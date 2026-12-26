using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>O painel da misturadora: as partes de cada cor, a cor que dá, e as receitas com nome.</summary>
    public sealed partial class Hud
    {
        PaintPanel paint;
        /// <summary>A misturadora que o painel mostra, e se o jogador o quer aberto.</summary>
        Vat paintOf;
        bool mixing = true;

        internal PaintPanel PaintPanel => paintOf != null ? paint : null;

        /// <summary>A cor que o painel mostrava da última vez.</summary>
        int paintSeen;
        /// <summary>Mal se mudam as partes, o botão e o texto mudam também.</summary>
        void TickPaint() { if (paintOf != null && paint.Colour != paintSeen) RefreshPaint(); }

        void RefreshPaint()
        {
            var v = ringKey != null && mixing ? shown as Vat : null;
            if (v != null && !v.Mixes) v = null;
            if (v != paintOf)
            {
                paintOf = v;
                paint?.Leave();
                paint?.Visible(v != null);
                if (v == null) return;
                // Abre com a cor que ela está a fazer, ou com uma conhecida.
                var first = Paints.Parts(v.Recipe >= 0 ? v.Recipe : Paints.Known[0].id);
                if (paint == null) paint = new PaintPanel(factoryUi, game.recipes, first, parts => paintOf != null && game.SetRecipe(paintOf, Paints.Id(parts)), "dk");
                else { paint.Use(first); paint.Help(false); }
            }
            if (v == null) return;
            paint.Place(DrawerOpen ? 328 : 16);
            int id = paintSeen = paint.Colour, cost = id >= 0 ? game.FlushCost(v, id) : 0;
            bool mix = id >= 0 && !Paints.IsBase(id);
            string say = id >= 0 && !mix ? "Escolhe pelo menos duas cores."
                : v.Recipe < 0 ? "Ainda não faz nenhuma cor."
                : v.Lacks is string no ? $"Para {InkName(v.Recipe).ToLower()}, falta um tubo com {no}." + (v.Odd ? " Uma cor já misturada não serve." : "")
                : $"Está a fazer {InkName(v.Recipe).ToLower()}.";
            paint.Say(say, mix && id != v.Recipe, cost > 0 && id != v.Recipe ? $"Fazer esta cor · {Ui.Euro(cost)}" : "Fazer esta cor");
        }
    }
}
