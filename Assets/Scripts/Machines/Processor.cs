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

        /// <summary>
        /// Sítio da ponta, a contar do meio da peça que chegou. A lâmina conta de baixo, da frente e do lado do braço, porque a
        /// peça assenta aí; as outras contam do meio, e um furo ao centro fica ao centro em qualquer peça.
        /// </summary>
        public static Vector3 ToolPoint(PartShape shape, ToolStep s)
        {
            var made = Measures.Base(shape, s);
            var p = Vector3.Scale(s.pos - Vector3.one * 0.5f, made);
            if (s.type != ToolType.Lamina) return p;
            // Ao longo da própria lâmina não há medida: aí fica como as outras, para não sair do lado da peça.
            Vector3 d = s.Direction, off = (made - shape.size) * 0.5f;
            for (int a = 0; a < 3; a++) if (Mathf.Abs(d[a]) > 1e-3f) p[a] += off[a];
            return p;
        }

        /// <summary>A que parte da altura a prensa deixa a peça, ou 1 se não lhe toca. Mais de 60% de uma vez não consegue.</summary>
        public static float Squash(PartShape shape, ToolStep s)
        {
            float k = s.amount * (Measures.Base(shape, s).y / shape.size.y);
            return k > 0.999f || k < 0.3999f ? 1 : k;
        }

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
                case ToolType.Fresa: return s.Marks ? Engraving.Apply(shape, s) : MillCut(shape, s);
                case ToolType.Prensa:
                {
                    // O material não desaparece: o que perde em altura ganha em largura.
                    double k = Squash(shape, s), w = 1 / System.Math.Sqrt(k);
                    if (k > 0.999) return Missed(shape);
                    return Each(shape, b => Solid.Map(b, v => new V3d(v.x * w, v.y * k, v.z * w)), moves: true);
                }
                case ToolType.Dobrar: return Bending.Apply(shape, s);
                case ToolType.Enrolar: return Winding.Apply(shape, s);
                case ToolType.Rebarbar: return Deburring.Apply(shape, s);
                case ToolType.Lixa:
                case ToolType.Polir: return Sanding.Apply(shape, s);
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

        /// <summary>Meia espessura da peça na direção do furo.</summary>
        static float DrillReach(Vector3 size, Vector3 dir) => Vector3.Dot(new Vector3(Mathf.Abs(dir.x), Mathf.Abs(dir.y), Mathf.Abs(dir.z)), size * 0.5f);
        /// <summary>A espessura toda, na direção do furo.</summary>
        public static float Thick(PartShape shape, ToolStep s) => 2 * DrillReach(shape.size, s.Direction);
        /// <summary>Pediu-se um furo de lado a lado, tenha a peça a espessura que tiver.</summary>
        public static bool All(ToolStep s) => s.amount > 0.995f && s.amount < 1.005f;

        /// <summary>O fundo do furo que se pediu, em unidades, chegue ou não a broca lá.</summary>
        public static float DrillWanted(PartShape shape, ToolStep s) => All(s) ? Thick(shape, s) : 2 * DrillReach(Measures.Base(shape, s), s.Direction) * s.amount;

        /// <summary>Comprimento da broca ou do copo. Se o jogador não o escolheu, dá para o furo e nunca é mais curto do que os verdadeiros.</summary>
        public static float DrillLength(PartShape shape, ToolStep s) => s.length > 0 ? s.length
            : Mathf.Max(Mathf.Ceil(DrillWanted(shape, s) * 20 - 0.01f) / 20, s.Cup ? ToolStep.DrillShort / 100f : RealBits.Length(s.diameter));

        /// <summary>O furo sai do outro lado.</summary>
        public static bool DrillThrough(PartShape shape, ToolStep s) => (All(s) || DrillWanted(shape, s) > Thick(shape, s) - 1e-5f) && DrillLength(shape, s) > Thick(shape, s) - 0.001f;

        /// <summary>Folga da broca antes de tocar na peça, e depois de a atravessar.</summary>
        public const float DrillGap = 0.1f;

        /// <summary>Entrada e fim da broca, já com folga para fora da peça.</summary>
        public static void DrillSegment(PartShape shape, ToolStep s, out Vector3 start, out Vector3 end)
        {
            Vector3 dir = s.Direction, p = ToolPoint(shape, s);
            float reach = DrillReach(shape.size, dir), along = Vector3.Dot(p, dir);
            start = p + dir * (reach - along + DrillGap);
            float bottom = DrillThrough(shape, s) ? -reach - DrillGap : reach - Mathf.Min(DrillWanted(shape, s), DrillLength(shape, s));
            end = p + dir * (bottom - along);
        }

        /// <summary>O mesmo, pela ordem em que o braço o faz: um furo de lado a lado começa pelo lado que lhe der mais jeito.</summary>
        public static Vector3 DrillPath(PartShape shape, ToolStep s, out Vector3 from, out Vector3 to)
        {
            DrillSegment(shape, s, out from, out to);
            var outward = s.Direction;
            if (!DrillThrough(shape, s) || Vector3.Dot(outward, RobotArm.Side) >= 0) return outward;
            (from, to) = (to, from);
            return -outward;
        }

        /// <summary>O que a broca tira entre dois pontos. As 12 faces ficam à medida pedida: um pino com o mesmo diâmetro entra.</summary>
        internal static List<Poly> DrillTool(ToolStep s, Vector3 a, Vector3 b) => Solid.Cylinder(new V3d(a), new V3d(b), s.diameter * 0.5 / System.Math.Cos(System.Math.PI / 12), 12, FaceTag.Cut);

        static StepResult Drill(PartShape shape, ToolStep s)
        {
            DrillSegment(shape, s, out var a, out var b);
            if (s.ring) return Core(shape, s, a, b);
            var tool = DrillTool(s, a, b);
            // A espiral mais fina, num furo pouco fundo, tira muito pouco.
            return Each(shape, p => Solid.SubtractConvex(p, tool, FaceTag.Cut), 1e-6f);
        }

        /// <summary>Paredes da coroa da broca de diamante, em unidades.</summary>
        const float CrownWall = 0.004f;
        const int CrownSides = 32;

        /// <summary>A coroa corta só a volta: fica o furo na peça, e o miolo sai inteiro.</summary>
        static StepResult Core(PartShape shape, ToolStep s, Vector3 a, Vector3 b)
        {
            double grow = 1 / System.Math.Cos(System.Math.PI / CrownSides), r = s.diameter * 0.5;
            var hole = Solid.Cylinder(new V3d(a), new V3d(b), r * grow, CrownSides, FaceTag.Cut);
            var cut = Each(shape, p => Solid.SubtractConvex(p, hole, FaceTag.Cut), 1e-6f);
            if (cut.missed) return cut;
            var parts = new List<SolidPart>();
            foreach (var body in shape.bodies)
            {
                var kept = body.polys;
                foreach (var p in Solid.Cylinder(new V3d(a), new V3d(b), (r - CrownWall) * grow, CrownSides, FaceTag.Cut))
                {
                    if (kept.Count == 0) break;
                    Solid.Split(kept, p.plane, FaceTag.Cut, out _, out kept);
                }
                Keep(parts, kept, body);
            }
            if (parts.Count > 0) cut.offcut = new PartShape(parts, out cut.offcutCenter);
            return cut;
        }

        static StepResult MillCut(PartShape shape, ToolStep s)
        {
            var f = Mill.FrameOf(shape, s);
            if (s.mill != MillMode.Recorte)
            {
                var tools = Mill.Cutters(shape, s);
                if (tools.Count == 0) return Missed(shape);
                return Each(shape, b => Solid.SubtractMany(b, tools, FaceTag.Cut), 1e-5f);
            }
            List<SolidPart> a = new List<SolidPart>(), o = new List<SolidPart>();
            double va = 0, vo = 0;
            if (s.path == MillPath.Desenho)
            {
                if (!Mill.Halves(shape, f, s, out var forInner, out var forOuter)) return Missed(shape);
                foreach (var b in shape.bodies)
                {
                    va += Keep(a, Solid.SubtractMany(b.polys, forInner, FaceTag.Cut), b);
                    vo += Keep(o, Solid.SubtractMany(b.polys, forOuter, FaceTag.Cut), b);
                }
            }
            else if (s.path == MillPath.Reta)
            {
                // De lado a lado: a peça fica em dois pedaços e o rasto da ponta vira aparas.
                var w = new V3d(f.w);
                float r = s.diameter * 0.5f;
                foreach (var b in shape.bodies)
                {
                    Solid.Split(b.polys, new PlaneD(w, new V3d(f.c + f.w * r)), FaceTag.Cut, out var beyond, out _);
                    Solid.Split(b.polys, new PlaneD(-w, new V3d(f.c - f.w * r)), FaceTag.Cut, out var before, out _);
                    vo += Keep(o, beyond, b);
                    va += Keep(a, before, b);
                }
            }
            else
            {
                if (!Mill.Ring(f, s, out var inner, out var outer)) return Missed(shape);
                foreach (var b in shape.bodies)
                {
                    var kept = b.polys;
                    foreach (var p in inner)
                    {
                        if (kept.Count == 0) break;
                        Solid.Split(kept, p.plane, FaceTag.Cut, out _, out kept);
                    }
                    va += Keep(a, kept, b);
                    vo += Keep(o, Solid.SubtractConvex(b.polys, outer, FaceTag.Cut), b);
                }
            }
            if (va < MinVolume || vo < MinVolume) return Missed(shape);
            var cut = new StepResult();
            cut.main = new PartShape(s.keepOut ? o : a, out cut.mainCenter);
            cut.offcut = new PartShape(s.keepOut ? a : o, out cut.offcutCenter);
            return cut;
        }

        /// <summary>O raio mais largo que se pode tornear numa peça com este tamanho.</summary>
        public static float TurnWide(Vector3 size, ToolStep s)
        {
            float r = Mathf.Min(size[(s.axis + 1) % 3], size[(s.axis + 2) % 3]) * 0.5f;
            return s.profile == TurnProfile.Esfera ? Mathf.Min(r, size[s.axis] * 0.5f) : r;
        }

        /// <summary>
        /// Raio que o torno deixa a uma altura do eixo, de -1 (base) a 1 (topo) da peça em que o perfil foi medido. O desenho conta-se da
        /// base; a esfera, do meio; o cone vai de uma ponta à outra.
        /// </summary>
        public static float TurnRadius(PartShape shape, ToolStep s, float k, out float along)
        {
            var made = Measures.Base(shape, s);
            float h = made[s.axis] * 0.5f, r = TurnWide(made, s), size = s.profile == TurnProfile.Desenho ? 1 : Mathf.Max(s.amount, s.made.x > 0 ? 0.01f : 0.1f);
            if (s.profile == TurnProfile.Esfera)
            {
                r *= size;
                along = r * k;
                return r * Mathf.Sqrt(Mathf.Max(0, 1 - k * k));
            }
            // O cone tem a largura da base e a do topo, e vai de uma ponta à outra da peça que chegar.
            if (s.profile == TurnProfile.Cone) h = shape.size[s.axis] * 0.5f;
            along = h * k + (h - shape.size[s.axis] * 0.5f);
            float u = (k + 1) / 2;
            return r * size * (s.profile == TurnProfile.Cone ? Mathf.Lerp(1, s.tip, u) : s.profile == TurnProfile.Desenho ? s.RadiusAt(u) : 1);
        }

        static StepResult Turn(PartShape shape, ToolStep s)
        {
            // 32 lados; os vértices ficam um pouco para fora, para as faces tocarem mesmo na medida pedida.
            const int sides = 32;
            double grow = 1 / System.Math.Cos(System.Math.PI / sides);
            int n = s.profile switch { TurnProfile.Esfera => 16, TurnProfile.Desenho => (ToolStep.ProfilePoints - 1) * (s.straight ? 1 : 4), _ => 1 };
            // Uma bola que não cabe na peça saía cortada.
            if (s.profile == TurnProfile.Esfera && TurnRadius(shape, s, 0, out _) > TurnWide(shape.size, s) + 1e-4f) return Missed(shape);
            // Uma peça mais comprida do que o perfil segue até à ponta com a última largura.
            float end = shape.size[s.axis] * 0.5f, last = TurnRadius(shape, s, 1, out float top);
            bool longer = s.profile != TurnProfile.Esfera && end > top + 1e-4f && last > 1e-3f;
            var rings = new (double r, double h)[n + (longer ? 2 : 1)];
            for (int i = 0; i <= n; i++)
            {
                float u = (float)i / n, k = s.profile == TurnProfile.Esfera && i > 0 && i < n ? Mathf.Sin(Mathf.PI * (u - 0.5f)) : 2 * u - 1;
                float r = TurnRadius(shape, s, k, out float along);
                rings[i] = (r * grow, along);
            }
            if (longer) rings[++n] = (last * grow, end);
            var axis = new V3d(s.axis == 0 ? 1 : 0, s.axis == 1 ? 1 : 0, s.axis == 2 ? 1 : 0);
            var slices = new List<List<Poly>>();
            for (int i = 0; i < n; i++) slices.Add(Solid.Revolve(axis, new[] { rings[i], rings[i + 1] }, sides, FaceTag.Cut));
            var walls = Solid.Revolve(axis, rings, sides, FaceTag.Cut);
            return Each(shape, p => Solid.IntersectStack(p, slices, walls), MinVolume * 0.2f);
        }

        // ---------- Forno ----------

        /// <summary>Espessura das paredes do vidro oco.</summary>
        public const float GlassWall = 0.06f;
        static float WallOf(ToolStep s) => s.wall > 0 ? s.wall : GlassWall;

        /// <summary>O oco precisa de uma boca por cima. Uma esfera ou um bico ficam cheios.</summary>
        public static bool CanBeHollow(ToolStep s)
        {
            if (s.profile == TurnProfile.Esfera || s.size.y < WallOf(s) * (s.wall > 0 ? 1.2f : 2)) return false;
            if (s.profile == TurnProfile.Bloco) return Mathf.Min(s.size.x, s.size.z) > WallOf(s) * 2.5f;
            return MoldRadius(s, 1) > WallOf(s) * 1.25f;
        }

        internal static float MoldRadius(ToolStep s, float u) => s.size.x * 0.5f *
            (s.profile == TurnProfile.Cone ? Mathf.Lerp(1, s.tip, u) : s.profile == TurnProfile.Desenho ? s.RadiusAt(u) : 1);

        /// <summary>A caixa de areia derrete e enche o molde desenhado pelo jogador.</summary>
        static StepResult Cast(PartShape shape, ToolStep s)
        {
            if (shape.substance == Substance.Plástico)
            {
                if (Plastic.Why(s) != null) return Missed(shape);
                var made = new PartShape(Mold(s), out _, Substance.Plástico);
                return new StepResult { main = made, mainCenter = Vector3.up * (made.size.y - shape.size.y) * 0.5f };
            }
            if (shape.substance != Substance.Areia) return Missed(shape);
            var main = new PartShape(Mold(s), out _, Substance.Vidro);
            return new StepResult { main = main, mainCenter = Vector3.up * (main.size.y - shape.size.y) * 0.5f };
        }

        static List<Poly> Mold(ToolStep s)
        {
            const int sides = 32;
            double grow = 1 / System.Math.Cos(System.Math.PI / sides);
            bool hollow = s.hollow && CanBeHollow(s);
            float h = s.size.y, thick = WallOf(s);
            if (s.profile == TurnProfile.Bloco)
            {
                List<Poly> Side(float x, float z, float round) => s.soft ? Slab(x, h, z, round) : Solid.Box(x, h, z, FaceTag.Raw);
                float bend = Mathf.Min(s.size.x, s.size.z) * 0.2f;
                var box = Side(s.size.x, s.size.z, bend);
                if (!hollow) return box;
                var inside = Solid.Map(Side(s.size.x - 2 * thick, s.size.z - 2 * thick, Mathf.Max(bend - thick, 0.01f)), v => v + new V3d(0, thick, 0));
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
            return hollow ? Solid.Cup(outer, Rings(thick / h, thick), sides, FaceTag.Raw) : Solid.Revolve(new V3d(0, 1, 0), outer, sides, FaceTag.Raw);
        }

        /// <summary>Um bloco com os quatro cantos de pé redondos.</summary>
        static List<Poly> Slab(float x, float h, float z, float r)
        {
            const int bend = 6;
            var ring = new List<(double x, double z)>();
            for (int q = 0; q < 4; q++)
                for (int i = 0; i <= bend; i++)
                {
                    double a = (q + i / (double)bend) * System.Math.PI / 2;
                    ring.Add(((q is 0 or 3 ? 1 : -1) * (x / 2 - r) + System.Math.Cos(a) * r, (q < 2 ? 1 : -1) * (z / 2 - r) + System.Math.Sin(a) * r));
                }
            int n = ring.Count;
            V3d At(int i, double y) => new V3d(ring[i % n].x, y, ring[i % n].z);
            var all = new List<Poly>();
            // Vista de cima, a volta anda de X para Z: o topo lê-se ao contrário, para ficar virado para fora.
            for (int i = 0; i < n; i++) all.Add(new Poly(new[] { At(i, -h / 2), At(i, h / 2), At(i + 1, h / 2), At(i + 1, -h / 2) }, FaceTag.Raw, i % (bend + 1) != bend));
            var top = new V3d[n];
            var low = new V3d[n];
            for (int i = 0; i < n; i++) (top[i], low[i]) = (At(n - 1 - i, h / 2), At(i, -h / 2));
            all.Add(new Poly(top, FaceTag.Raw));
            all.Add(new Poly(low, FaceTag.Raw));
            return all;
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
