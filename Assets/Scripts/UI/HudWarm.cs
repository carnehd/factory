using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// As imagens dos menus ficam prontas antes de se abrirem, uma de cada vez e com folga entre elas.
    /// Começa no menu inicial. O que um menu aberto pedir passa à frente.
    /// </summary>
    public sealed partial class Hud
    {
        internal static bool noWarm;
        IEnumerator<VisualElement> warm;
        float warmAt, warmCost;
        internal bool Warmed { get; private set; }

        /// <summary>No menu inicial o resto dos menus está parado: só se fazem as imagens.</summary>
        internal void TickWarm()
        {
            double from = Time.realtimeSinceStartupAsDouble;
            thumbs.Tick();
            warmCost = Mathf.Max(warmCost * 0.8f, (float)(Time.realtimeSinceStartupAsDouble - from));
            Warm();
        }

        void Warm()
        {
            if (Warmed || noWarm || thumbs.Off || thumbs.Left > 0 || Pressing || game.workshop.IsOpen || Time.unscaledTime < warmAt) return;
            warm ??= Pictures();
            // As que já existem não custam nada: passa-se logo à seguinte.
            for (int i = 0; i < 40 && thumbs.Left == 0; i++)
            {
                bool more;
                try { more = warm.MoveNext(); }
                catch (Exception e) { Debug.LogException(e); more = false; }
                if (!more) { Warmed = true; warm = null; return; }
                // Contas para uma peça, sem imagem: já chega por agora.
                if (warm.Current == null) break;
            }
            // A jogar, quanto mais custou a última, mais se espera pela seguinte.
            warmAt = Time.unscaledTime + (Game.AtMenu ? 0 : Mathf.Clamp(warmCost * 8, 0.02f, 0.4f));
        }

        static IEnumerable<T> Each<T>() where T : Enum => (T[])Enum.GetValues(typeof(T));

        /// <summary>O que se pode pôr na fábrica e também aparece noutros menus: de perto nos cartões, inteiro nos outros.</summary>
        IEnumerable<Func<VisualElement>> ToPut()
        {
            foreach (var m in AllMachines(false)) if (m.bp == null) yield return m.pic;
            foreach (var k in Each<LiftKind>()) yield return () => thumbs.Elevator(k);
            foreach (var (_, cross, _) in Crosses) yield return () => thumbs.Cross(cross);
            for (int i = 0; i < Forklift.Types; i++) { int type = i; yield return () => thumbs.Truck(type); }
            yield return thumbs.Dock;
            yield return thumbs.Oval;
            yield return thumbs.Load;
            foreach (var m in Warehouse.Materials) yield return () => thumbs.Rack(Warehouse.Kind(lastForm, m));
            yield return () => thumbs.Rack(new RawKind(RawForm.Rolo, Substance.Madeira));
        }

        /// <summary>O que só aparece nos cartões.</summary>
        IEnumerable<Func<VisualElement>> OnCards()
        {
            foreach (var k in Each<CornerKind>()) yield return () => thumbs.Corner(k);
            yield return thumbs.Gauge;
            foreach (var k in Each<SenseKind>()) yield return () => thumbs.Sense(k);
            yield return thumbs.Space;
            for (int i = 0; i < FloorFinish.All.Length; i++) { int floor = i; yield return () => thumbs.Floor(floor); }
        }

        /// <summary>De longe e de perto, com o modelo montado uma vez só.</summary>
        VisualElement Both(Func<VisualElement> pic) { thumbs.Near(pic); return pic(); }

        /// <summary>Pela ordem em que é mais provável abrirem-se.</summary>
        IEnumerator<VisualElement> Pictures()
        {
            yield return thumbs.Belt(ConveyorKind.Borracha);
            // Primeiro os modelos grandes, que são os que prendem o jogo: enquanto se está no menu inicial, não se nota.
            foreach (var pic in ToPut()) yield return Both(pic);
            // As peças do pedido de agora, para o quadro do canto.
            var o1 = game.orders.Current;
            for (int i = 0; i < (o1.parts?.Length ?? 0); i++) { yield return thumbs.Piece(PartKey(o1, i), o1.parts[i]); yield return thumbs.Part(PartKey(o1, i), o1.parts[i]); }
            // As máquinas guardadas mostram a peça que fazem, e calculá-la também demora.
            for (int i = 0; i < game.library.items.Count; i++)
            {
                var bp = game.library.items[i];
                var made = PairPart.Final(bp, game.orders, game.library);
                yield return null;
                yield return Both(() => MadeBy(bp, made));
            }
            foreach (var k in Each<ConveyorKind>()) yield return thumbs.Surface(k);
            foreach (var k in Each<ConveyorKind>()) yield return thumbs.Belt(k);
            foreach (var pic in OnCards()) yield return thumbs.Near(pic);

            // Armazém.
            foreach (var k in AllKept()) yield return k.pic();

            // Pedidos e Material.
            foreach (var g in Goals()) yield return thumbs.Part(g.id == g.order.title ? g.id : "projeto" + g.id, g.picture);
            foreach (var o in game.orders.done.ToList()) yield return thumbs.Part(o.title, o.target);
            foreach (var m in Warehouse.Materials)
                if (Warehouse.Single(m)) yield return thumbs.Load(Warehouse.Kind(RawForm.Cubo, m));
                else foreach (var f in Warehouse.FormsOf(m)) yield return new RawKind(f, m) is { Bulk: true } k ? thumbs.Load(k) : thumbs.Raw(new RawKind(f, m));
            foreach (var s in game.warehouse.shelves.ToList())
            {
                yield return thumbs.Raw(s.kind);
                if (s.endless) yield return thumbs.Load(s.kind);
            }

            // Peças, com os componentes.
            foreach (var a in Catalog())
            {
                yield return thumbs.Part("area" + ShapeText.Of(a.pic), a.pic);
                foreach (var p in a.all)
                {
                    yield return thumbs.Part("peca" + p.name, p.shape);
                    if (p.bits.Count > 1) foreach (var b in p.bits) yield return thumbs.Part("peca" + p.name + b.name, b.shape);
                    foreach (var b in p.bits) if (b.raw.substance != Substance.Areia) yield return thumbs.Part("area" + ShapeText.Of(PartShape.Raw(b.raw)), PartShape.Raw(b.raw));
                }
            }
        }

        VisualElement MadeBy(MachineBlueprint bp, PartShape made) => made != null ? thumbs.Made(bp.id, PairPart.FinalKey(bp, game.library), made) : thumbs.Machine(bp);
    }
}
