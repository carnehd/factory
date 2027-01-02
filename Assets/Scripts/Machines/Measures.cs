using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Todas as máquinas trabalham em centímetros. Os números de um passo guardam-se em partes da peça em que ele foi medido
    /// (<see cref="ToolStep.made"/>), que nunca muda: noutra peça qualquer dão os mesmos centímetros. Um passo que ainda não foi
    /// medido, como os das receitas dos pedidos, vale para a peça que lhe derem.
    /// </summary>
    public static class Measures
    {
        /// <summary>Só estas pontas têm medidas na peça. As outras rodam, pintam, ou já guardam tudo em centímetros.</summary>
        public static bool Needs(ToolStep s) => s.type is ToolType.Lamina or ToolType.Broca or ToolType.Fresa or ToolType.Torno or ToolType.Prensa or ToolType.Enrolar;
        /// <summary>Estas pontas, quando não servem para a peça, dizem porquê no cartão da máquina.</summary>
        public static bool Tells(ToolStep s) => Needs(s) || s.Rubs || s.type is ToolType.Dobrar or ToolType.Rebarbar;
        public static bool Missing(ToolStep s) => Needs(s) && s.made.x <= 0;

        /// <summary>A peça em que os números deste passo valem.</summary>
        public static Vector3 Base(PartShape shape, ToolStep s) => s.made.x > 0 ? s.made : shape.size;

        /// <summary>Os números do passo passam a valer para esta peça, tal como estão.</summary>
        public static void Take(ToolStep s, PartShape input)
        {
            if (!Needs(s)) return;
            s.made = input.size;
            s.span.Clear();
            if (s.type == ToolType.Fresa)
                for (int i = 0; i < Mill.Copies(s); i++) { var f = Mill.FrameOf(input, s, i); s.span.Add(new Vector2(f.eu, f.ew)); }
        }

        /// <summary>
        /// Volta a medir o passo noutra peça, sem mudar um centímetro: é o que se faz na Oficina ao passo escolhido, para as
        /// pegas e os números andarem pela peça que lá está. Um perfil desenhado no torno só se mede outra vez quando se volta a traçar
        /// (<paramref name="redraw"/>), porque os pontos ficam noutras alturas e perdia-se o que está acima da peça.
        /// </summary>
        public static void Move(ToolStep s, PartShape input, bool redraw = false)
        {
            if (!Needs(s)) return;
            if (Missing(s)) { Take(s, input); return; }
            if (!redraw && s.type == ToolType.Torno && s.profile == TurnProfile.Desenho) return;
            var now = s.Clone();
            Take(now, input);
            bool size = Far(now.made, s.made), span = now.span.Count != s.span.Count;
            for (int i = 0; !span && i < s.span.Count; i++) span = Far(now.span[i], s.span[i]);
            if (!size && !span) return;
            if (size)
            {
                var p = Processor.ToolPoint(input, s);
                for (int a = 0; a < 3; a++) now.pos[a] = p[a] / Mathf.Max(0.001f, input.size[a]) + 0.5f;
                if (s.type == ToolType.Broca && !Processor.All(s)) now.amount = Processor.DrillWanted(input, s) / Processor.Thick(input, s);
                if (s.type == ToolType.Prensa) now.amount = s.amount * s.made.y / input.size.y;
                if (s.type == ToolType.Torno)
                {
                    float wide = Processor.TurnWide(s.made, s) / Processor.TurnWide(input.size, s);
                    now.amount = s.amount * wide;
                    if (s.profile == TurnProfile.Desenho)
                    {
                        float tall = input.size[s.axis] / s.made[s.axis];
                        var radii = new float[ToolStep.ProfilePoints];
                        for (int i = 0; i < radii.Length; i++) radii[i] = Mathf.Clamp01(s.RadiusAt(i / (radii.Length - 1f) * tall) * wide);
                        // A mesma lista, porque o quadro pode estar a traçar nela.
                        if (s.radii != null && s.radii.Length == radii.Length) radii.CopyTo(s.radii, 0); else s.radii = radii;
                    }
                }
            }
            if (s.type == ToolType.Fresa && s.span.Count > 0)
            {
                Vector2 a = s.span[0], b = now.span[0], by = new Vector2(a.x / Mathf.Max(0.001f, b.x), a.y / Mathf.Max(0.001f, b.y));
                bool round = s.path == MillPath.Circulo;
                now.size.x = s.size.x * (round ? Mathf.Min(a.x, a.y) / Mathf.Max(0.001f, Mathf.Min(b.x, b.y)) : by.x);
                now.size.z = s.size.z * by.y;
                for (int i = 0; i < now.pts.Count; i++) now.pts[i] = new Vector3(s.pts[i].x * by.x, s.pts[i].y * by.y, s.pts[i].z);
            }
            (s.made, s.pos, s.amount, s.size) = (now.made, now.pos, now.amount, now.size);
            s.span = now.span;
            // A mesma lista, porque a Oficina pode estar a desenhar nela.
            for (int i = 0; i < s.pts.Count; i++) s.pts[i] = now.pts[i];
        }

        static bool Far(Vector3 a, Vector3 b) => (a - b).sqrMagnitude > 1e-10f;

        /// <summary>
        /// Um desenho de quando as medidas eram percentagens: cada passo fica medido na peça com que foi desenhado, por isso nela
        /// o resultado é o mesmo. Devolve se mudou alguma coisa.
        /// </summary>
        public static bool Fix(MachineBlueprint b, OrderBook orders, BlueprintLibrary library)
        {
            if (!b.Shapes || !b.steps.Exists(Missing)) return false;
            var shape = PairPart.Input(b, orders, library);
            foreach (var s in b.steps)
            {
                if (Missing(s)) Take(s, shape);
                shape = Processor.ApplyCached(shape, s).main;
            }
            return true;
        }

        // ---------- Para dizer ao jogador ----------

        public static string Cm(float units) => (units * 100).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-PT")) + " cm";

        /// <summary>Porque é que esta ponta não fez nada a esta peça.</summary>
        public static string Why(PartShape p, ToolStep s)
        {
            if (s.Rubs) return Sanding.Why(p, s);
            if (s.type == ToolType.Dobrar) return Bending.Why(p, s);
            if (s.type == ToolType.Rebarbar) return Deburring.Why(p);
            if (s.type == ToolType.Enrolar) return Winding.Why(p, s);
            if (s.Marks) return Engraving.Why(p);
            if (s.type == ToolType.Molde && p.substance == Substance.Plástico) return Plastic.Why(s) ?? "o molde não faz esta peça";
            if (GlassCell.Jets(s) || s.ring) return GlassCell.Why(s);
            if (p.Has(Substance.Areia)) return "a areia solta não se trabalha";
            float tall = p.size.y;
            if (s.type == ToolType.Prensa)
            {
                if (p.Has(Substance.Vidro)) return "o vidro não se prensa: partia-se";
                float want = s.amount * Base(p, s).y;
                return want < tall ? $"a peça tem {Cm(tall)} de altura, de mais para ficar com {Cm(want)}" : $"a peça tem {Cm(tall)} de altura e a prensa só desce até aos {Cm(want)}";
            }
            if (s.type == ToolType.Lamina && Mathf.Abs(s.Direction.y) > 0.999f)
                return $"a lâmina corta aos {Cm(Processor.ToolPoint(p, s).y + tall * 0.5f)} e a peça tem {Cm(tall)} de altura";
            return s.type is ToolType.Lamina or ToolType.Broca or ToolType.Torno or ToolType.Fresa ? $"{(s.type == ToolType.Lamina ? "a lâmina" : s.type == ToolType.Torno ? "o torno" : s.type == ToolType.Fresa ? "a fresa" : "a broca")} não toca na peça" : "não muda a peça";
        }
    }
}
