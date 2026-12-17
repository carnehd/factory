using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>Resultado de um passo. As posições são relativas ao centro da peça que entrou.</summary>
    public struct StepResult
    {
        public PartShape main;
        public Vector3 mainCenter;
        public PartShape offcut;
        public Vector3 offcutCenter;
        /// <summary>A ferramenta não tocou na peça.</summary>
        public bool missed;
    }

    /// <summary>Aplica ferramentas a formas. Não conhece a fábrica nem a Oficina.</summary>
    public static class Processor
    {
        const float MinVolume = 0.0005f;
        static readonly Dictionary<(PartShape, string), StepResult> cache = new Dictionary<(PartShape, string), StepResult>();

        public static StepResult ApplyCached(PartShape shape, ToolStep step)
        {
            var key = (shape, step.Key());
            if (!cache.TryGetValue(key, out var r)) cache[key] = r = Apply(shape, step);
            return r;
        }

        public static Vector3 ToolPoint(PartShape shape, ToolStep s) => Vector3.Scale(s.pos - Vector3.one * 0.5f, shape.size);

        public static StepResult Apply(PartShape shape, ToolStep s)
        {
            if (s.type == ToolType.Molde) return Cast(shape, s);
            // Juntar precisa de duas peças: quem trata disso é a classe Joint.
            if (s.type == ToolType.Junta) return Missed(shape);
            // Uma caixa de areia só pode rodar como um prato, e o vidro partia-se na prensa.
            if (shape.Has(Substance.Areia) && !(s.type == ToolType.Rotador && s.axis == 1)) return Missed(shape);
            if (shape.Has(Substance.Vidro) && s.type == ToolType.Prensa) return Missed(shape);
            switch (s.type)
            {
                case ToolType.Lamina: return Cut(shape, s);
                case ToolType.Broca: return Drill(shape, s);
                case ToolType.Torno: return Turn(shape, s);
                case ToolType.Prensa:
                {
                    // O material não desaparece: o que perde em altura ganha em largura.
                    double k = Mathf.Clamp(s.amount, 0.4f, 1f), w = 1 / System.Math.Sqrt(k);
                    if (s.amount > 0.999f) return Missed(shape);
                    return Each(shape, b => Solid.Map(b, v => new V3d(v.x * w, v.y * k, v.z * w)), moves: true);
                }
                case ToolType.Rotador: return Mathf.Approximately(s.angle, 0) ? Missed(shape) : Each(shape, b => Rotate(b, s.axis, s.angle), moves: true);
                default:
                    return Each(shape, b => b.ConvertAll(p =>
                        s.faces == 0 || (s.faces == 1 ? p.plane.n.y > 0.7 : System.Math.Abs(p.plane.n.y) <= 0.7)
                            ? new Poly(p.v, p.plane, FaceTag.FirstPaint + s.color, p.smooth) : p));
            }
        }

        static StepResult Missed(PartShape shape) => new StepResult { main = shape, missed = true };

        /// <summary>
        /// Faz o mesmo a cada parte da peça. Se ela não perder pelo menos <paramref name="minLoss"/> de volume,
        /// a ferramenta passou ao lado. Com <paramref name="moves"/>, o veio roda ou aperta com a peça.
        /// </summary>
        static StepResult Each(PartShape shape, System.Func<List<Poly>, List<Poly>> work, float minLoss = float.NegativeInfinity, bool moves = false)
        {
            var parts = new List<SolidPart>();
            double v = 0;
            foreach (var b in shape.bodies) v += Keep(parts, work(b.polys), b, moves);
            if (v < MinVolume || shape.volume - v < minLoss) return Missed(shape);
            var main = new PartShape(parts, out var c);
            return new StepResult { main = main, mainCenter = c };
        }

        /// <summary>Guarda um pedaço, se não for só pó. Devolve o volume.</summary>
        static double Keep(List<SolidPart> parts, List<Poly> polys, SolidPart from, bool moved = false)
        {
            double v = polys.Count == 0 ? 0 : Solid.Volume(polys);
            if (v < 1e-6) return 0;
            parts.Add(new SolidPart(polys, from.substance, moved ? from.trunk * SolidPart.Undo(from.polys, polys) : from.trunk));
            return v;
        }

        static StepResult Cut(PartShape shape, ToolStep s)
        {
            var plane = new PlaneD(new V3d(s.Direction), new V3d(ToolPoint(shape, s)));
            List<SolidPart> front = new List<SolidPart>(), back = new List<SolidPart>();
            double vf = 0, vb = 0;
            foreach (var b in shape.bodies)
            {
                Solid.Split(b.polys, plane, FaceTag.Cut, out var pf, out var pb);
                vf += Keep(front, pf, b);
                vb += Keep(back, pb, b);
            }
            if (vf < MinVolume || vb < MinVolume) return Missed(shape);
            var r = new StepResult();
            r.main = new PartShape(back, out r.mainCenter);
            r.offcut = new PartShape(front, out r.offcutCenter);
            return r;
        }

        /// <summary>Entrada e fim da broca, já com folga para fora da peça.</summary>
        public static void DrillSegment(PartShape shape, ToolStep s, out Vector3 start, out Vector3 end)
        {
            Vector3 dir = s.Direction, p = ToolPoint(shape, s), e = shape.size * 0.5f;
            float reach = Mathf.Abs(dir.x) * e.x + Mathf.Abs(dir.y) * e.y + Mathf.Abs(dir.z) * e.z;
            float along = Vector3.Dot(p, dir);
            start = p + dir * (reach - along + 0.1f);
            float bottom = s.amount > 0.995f ? -reach - 0.1f : reach - 2 * reach * s.amount;
            end = p + dir * (bottom - along);
        }

        static StepResult Drill(PartShape shape, ToolStep s)
        {
            DrillSegment(shape, s, out var a, out var b);
            // As 12 faces ficam à medida pedida: um pino com o mesmo diâmetro entra.
            var tool = Solid.Cylinder(new V3d(a), new V3d(b), s.diameter * 0.5 / System.Math.Cos(System.Math.PI / 12), 12, FaceTag.Cut);
            return Each(shape, p => Solid.SubtractConvex(p, tool, FaceTag.Cut), MinVolume * 0.2f);
        }

        /// <summary>Raio que o torno deixa a uma altura do eixo, de -1 (base) a 1 (topo).</summary>
        public static float TurnRadius(PartShape shape, ToolStep s, float k, out float along)
        {
            Vector3 e = shape.size * 0.5f;
            float h = e[s.axis], r = Mathf.Min(e[(s.axis + 1) % 3], e[(s.axis + 2) % 3]), size = s.profile == TurnProfile.Desenho ? 1 : Mathf.Clamp(s.amount, 0.1f, 1);
            if (s.profile == TurnProfile.Esfera)
            {
                r = Mathf.Min(r, h) * size;
                along = r * k;
                return r * Mathf.Sqrt(Mathf.Max(0, 1 - k * k));
            }
            along = h * k;
            float u = (k + 1) / 2;
            return r * size * (s.profile == TurnProfile.Cone ? Mathf.Lerp(1, s.tip, u) : s.profile == TurnProfile.Desenho ? s.RadiusAt(u) : 1);
        }

        static StepResult Turn(PartShape shape, ToolStep s)
        {
            // 32 lados; os vértices ficam um pouco para fora, para as faces tocarem mesmo na medida pedida.
            const int sides = 32;
            double grow = 1 / System.Math.Cos(System.Math.PI / sides);
            int n = s.profile switch { TurnProfile.Esfera => 16, TurnProfile.Desenho => (ToolStep.ProfilePoints - 1) * (s.straight ? 1 : 4), _ => 1 };
            var rings = new (double r, double h)[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float u = (float)i / n, k = s.profile == TurnProfile.Esfera && i > 0 && i < n ? Mathf.Sin(Mathf.PI * (u - 0.5f)) : 2 * u - 1;
                float r = TurnRadius(shape, s, k, out float along);
                rings[i] = (r * grow, along);
            }
            var axis = new V3d(s.axis == 0 ? 1 : 0, s.axis == 1 ? 1 : 0, s.axis == 2 ? 1 : 0);
            var slices = new List<List<Poly>>();
            for (int i = 0; i < n; i++) slices.Add(Solid.Revolve(axis, new[] { rings[i], rings[i + 1] }, sides, FaceTag.Cut));
            var walls = Solid.Revolve(axis, rings, sides, FaceTag.Cut);
            return Each(shape, p => Solid.IntersectStack(p, slices, walls), MinVolume * 0.2f);
        }

        // ---------- Forno ----------

        /// <summary>Espessura das paredes do vidro oco.</summary>
        public const float GlassWall = 0.06f;

        /// <summary>O oco precisa de uma boca por cima. Uma esfera ou um bico ficam cheios.</summary>
        public static bool CanBeHollow(ToolStep s)
        {
            if (s.profile == TurnProfile.Esfera || s.size.y < GlassWall * 2) return false;
            if (s.profile == TurnProfile.Bloco) return Mathf.Min(s.size.x, s.size.z) > GlassWall * 2.5f;
            return MoldRadius(s, 1) > GlassWall * 1.25f;
        }

        static float MoldRadius(ToolStep s, float u) => s.size.x * 0.5f *
            (s.profile == TurnProfile.Cone ? Mathf.Lerp(1, s.tip, u) : s.profile == TurnProfile.Desenho ? s.RadiusAt(u) : 1);

        /// <summary>A caixa de areia derrete e enche o molde desenhado pelo jogador.</summary>
        static StepResult Cast(PartShape shape, ToolStep s)
        {
            if (shape.substance != Substance.Areia) return Missed(shape);
            var main = new PartShape(Mold(s), out _, Substance.Vidro);
            return new StepResult { main = main, mainCenter = Vector3.up * (main.size.y - shape.size.y) * 0.5f };
        }

        static List<Poly> Mold(ToolStep s)
        {
            const int sides = 32;
            double grow = 1 / System.Math.Cos(System.Math.PI / sides);
            bool hollow = s.hollow && CanBeHollow(s);
            float h = s.size.y;
            if (s.profile == TurnProfile.Bloco)
            {
                var box = Solid.Box(s.size.x, h, s.size.z, FaceTag.Raw);
                if (!hollow) return box;
                var inside = Solid.Map(Solid.Box(s.size.x - 2 * GlassWall, h, s.size.z - 2 * GlassWall, FaceTag.Raw), v => v + new V3d(0, GlassWall, 0));
                return Solid.SubtractConvex(box, inside, FaceTag.Raw);
            }
            int n = s.profile switch { TurnProfile.Esfera => 16, TurnProfile.Desenho => (ToolStep.ProfilePoints - 1) * (s.straight && !hollow ? 1 : 4), _ => 1 };
            (double, double)[] Rings(float from, float wall)
            {
                var rings = new (double, double)[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    float u = Mathf.Lerp(from, 1, i / (float)n), r = MoldRadius(s, u);
                    if (s.profile == TurnProfile.Esfera)
                    {
                        float a = Mathf.PI * (u - 0.5f);
                        rings[i] = (i == 0 || i == n ? 0 : r * Mathf.Cos(a) * grow, r * Mathf.Sin(a));
                    }
                    else rings[i] = ((wall > 0 ? Mathf.Max(r - wall, r * 0.4f) : r) * grow, (u - 0.5f) * h);
                }
                return rings;
            }
            var outer = Rings(0, 0);
            return hollow ? Solid.Cup(outer, Rings(GlassWall / h, GlassWall), sides, FaceTag.Raw) : Solid.Revolve(new V3d(0, 1, 0), outer, sides, FaceTag.Raw);
        }

        static List<Poly> Rotate(List<Poly> polys, int axis, float degrees)
        {
            double r = degrees * System.Math.PI / 180, c = System.Math.Cos(r), n = System.Math.Sin(r);
            // Ângulos retos exatos, para a peça não ficar com faces tortas por arredondamento.
            if (Mathf.Abs(Mathf.Repeat(degrees + 45, 90) - 45) < 0.01f) { c = System.Math.Round(c); n = System.Math.Round(n); }
            return Solid.Map(polys, v => axis switch
            {
                0 => new V3d(v.x, v.y * c - v.z * n, v.y * n + v.z * c),
                1 => new V3d(v.x * c + v.z * n, v.y, -v.x * n + v.z * c),
                _ => new V3d(v.x * c - v.y * n, v.x * n + v.y * c, v.z)
            });
        }

        /// <summary>A peça rodada como um prato.</summary>
        public static PartShape Turned(PartShape shape, float degrees) => Mathf.Abs(degrees) < 0.01f ? shape
            : ApplyCached(shape, new ToolStep { type = ToolType.Rotador, axis = 1, angle = degrees }).main;

        static readonly ToolStep[] quarter =
        {
            null,
            new ToolStep { type = ToolType.Rotador, axis = 1, angle = 90 },
            new ToolStep { type = ToolType.Rotador, axis = 1, angle = 180 },
            new ToolStep { type = ToolType.Rotador, axis = 1, angle = -90 },
        };

        /// <summary>Roda a peça em quartos de volta, quando muda de direção à saída de uma máquina.</summary>
        public static PartShape QuarterTurn(PartShape shape, int turns)
        {
            turns = ((turns % 4) + 4) % 4;
            return turns == 0 ? shape : ApplyCached(shape, quarter[turns]).main;
        }
    }
}
