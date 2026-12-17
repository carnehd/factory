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
            // Uma caixa de areia só pode rodar como um prato, e o vidro partia-se na prensa.
            if (shape.substance == Substance.Areia && !(s.type == ToolType.Rotador && s.axis == 1)) return Whole(shape, null, true);
            if (shape.substance == Substance.Vidro && s.type == ToolType.Prensa) return Whole(shape, null, true);
            switch (s.type)
            {
                case ToolType.Lamina: return Cut(shape, s);
                case ToolType.Broca: return Drill(shape, s);
                case ToolType.Torno: return Turn(shape, s);
                case ToolType.Prensa:
                {
                    // O material não desaparece: o que perde em altura ganha em largura.
                    double k = Mathf.Clamp(s.amount, 0.4f, 1f), w = 1 / System.Math.Sqrt(k);
                    return Whole(shape, Solid.Map(shape.polys, v => new V3d(v.x * w, v.y * k, v.z * w)), s.amount > 0.999f);
                }
                case ToolType.Rotador: return Whole(shape, Rotate(shape, s.axis, s.angle), Mathf.Approximately(s.angle, 0));
                default:
                {
                    var r = new List<Poly>(shape.polys.Count);
                    foreach (var p in shape.polys)
                    {
                        bool hit = s.faces == 0 || (s.faces == 1 ? p.plane.n.y > 0.7 : System.Math.Abs(p.plane.n.y) <= 0.7);
                        r.Add(hit ? new Poly(p.v, p.plane, FaceTag.FirstPaint + s.color, p.smooth) : p);
                    }
                    return Whole(shape, r, false);
                }
            }
        }

        static StepResult Whole(PartShape shape, List<Poly> polys, bool missed)
        {
            if (missed) return new StepResult { main = shape, missed = true };
            var main = new PartShape(polys, out var c, shape.substance);
            return new StepResult { main = main, mainCenter = c };
        }

        static StepResult Cut(PartShape shape, ToolStep s)
        {
            Solid.Split(shape.polys, new PlaneD(new V3d(s.Direction), new V3d(ToolPoint(shape, s))), FaceTag.Cut, out var front, out var back);
            if (front.Count == 0 || back.Count == 0 || Solid.Volume(front) < MinVolume || Solid.Volume(back) < MinVolume)
                return new StepResult { main = shape, missed = true };
            var r = new StepResult();
            r.main = new PartShape(back, out r.mainCenter, shape.substance);
            r.offcut = new PartShape(front, out r.offcutCenter, shape.substance);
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
            var tool = Solid.Cylinder(new V3d(a), new V3d(b), s.diameter * 0.5f, 12, FaceTag.Cut);
            var polys = Solid.SubtractConvex(shape.polys, tool, FaceTag.Cut);
            double v = Solid.Volume(polys);
            if (polys.Count == 0 || v < MinVolume || shape.volume - v < MinVolume * 0.2f)
                return new StepResult { main = shape, missed = true };
            return Whole(shape, polys, false);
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
            var polys = Solid.IntersectStack(shape.polys, slices, Solid.Revolve(axis, rings, sides, FaceTag.Cut));
            double v = polys.Count == 0 ? 0 : Solid.Volume(polys);
            if (v < MinVolume || shape.volume - v < MinVolume * 0.2f) return new StepResult { main = shape, missed = true };
            return Whole(shape, polys, false);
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
            if (shape.substance != Substance.Areia) return Whole(shape, null, true);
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

        static List<Poly> Rotate(PartShape shape, int axis, float degrees)
        {
            double r = degrees * System.Math.PI / 180, c = System.Math.Cos(r), n = System.Math.Sin(r);
            // Ângulos retos exatos, para a peça não ficar com faces tortas por arredondamento.
            if (Mathf.Abs(Mathf.Repeat(degrees + 45, 90) - 45) < 0.01f) { c = System.Math.Round(c); n = System.Math.Round(n); }
            return Solid.Map(shape.polys, v => axis switch
            {
                0 => new V3d(v.x, v.y * c - v.z * n, v.y * n + v.z * c),
                1 => new V3d(v.x * c + v.z * n, v.y, -v.x * n + v.z * c),
                _ => new V3d(v.x * c - v.y * n, v.x * n + v.y * c, v.z)
            });
        }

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
