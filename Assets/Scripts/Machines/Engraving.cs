using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Gravar: risca um desenho à superfície do vidro ou do metal. Não tira volume nem muda medidas: as faces partem-se pelas linhas, e
    /// o que fica dentro delas tem uma etiqueta própria. Assim o desenho roda, corta-se e guarda-se com a peça.
    /// É um passo de fresa em modo Marca: o caminho, o lado e o ecrã de desenho são os mesmos.
    /// </summary>
    public static class Engraving
    {
        /// <summary>Largura da linha, e até que fundura abaixo do cimo o risco ainda apanha uma face curva. Em unidades.</summary>
        public const float Wide = 0.012f, Deep = 0.12f;

        /// <summary>Passo novo: um retângulo ao meio, de cima.</summary>
        public static ToolStep Step() => new ToolStep { type = ToolType.Fresa, mill = MillMode.Marca, path = MillPath.Retangulo, form = MillTip.Direita, diameter = Wide, depth = Deep, size = new Vector3(0.5f, 0.8f, 0.5f) };

        public static bool Works(Substance m) => m is Substance.Vidro or Substance.Ferro or Substance.Alumínio or Substance.Cobre;

        public static StepResult Apply(PartShape shape, ToolStep s)
        {
            var parts = shape.bodies;
            bool any = false;
            for (int k = 0; k < Mill.Copies(s); k++) parts = Mark(parts, Mill.CuttersOf(shape, s, k), Mill.FrameOf(shape, s, k).n, ref any);
            return any ? new StepResult { main = new PartShape(parts, out var c) { like = shape }, mainCenter = c } : new StepResult { main = shape, missed = true };
        }

        /// <summary>Marca nas faces viradas para n o que fica dentro destas ferramentas.</summary>
        internal static List<SolidPart> Mark(List<SolidPart> bodies, List<List<Poly>> tools, Vector3 n, ref bool any)
        {
            var made = new List<SolidPart>();
            var way = new V3d(n);
            var boxes = tools.ConvertAll(t => Box(t));
            foreach (var b in bodies)
            {
                if (!Works(b.substance)) { made.Add(b); continue; }
                List<Poly> now = b.polys, next = null;
                for (int i = 0; i < tools.Count; i++)
                {
                    next = new List<Poly>(now.Count + 8);
                    foreach (var p in now)
                        if (p.tag == FaceTag.Engraved || V3d.Dot(p.plane.n, way) < 0.2 || !Near(p, boxes[i])) next.Add(p); else any |= Cut(p, tools[i], next);
                    now = next;
                }
                made.Add(now == b.polys ? b : new SolidPart(now, b.substance, b.trunk));
            }
            return made;
        }

        /// <summary>Parte a face pelos lados da ferramenta. Se nada fica dentro, a face não se parte.</summary>
        static bool Cut(Poly p, List<Poly> tool, List<Poly> to)
        {
            int from = to.Count;
            var left = p;
            foreach (var t in tool)
            {
                Solid.Divide(left, t.plane, out var front, out left);
                if (front != null) to.Add(front);
                if (left == null) break;
            }
            if (left != null && left.Area() > 1e-9) { to.Add(new Poly(left.v, left.plane, FaceTag.Engraved, left.smooth)); return true; }
            to.RemoveRange(from, to.Count - from);
            to.Add(p);
            return false;
        }

        static (V3d a, V3d b) Box(List<Poly> tool) { Solid.Bounds(tool, out var a, out var b); return (a, b); }

        static bool Near(Poly p, (V3d a, V3d b) box)
        {
            double x0 = 1e9, y0 = 1e9, z0 = 1e9, x1 = -1e9, y1 = -1e9, z1 = -1e9;
            foreach (var v in p.v)
            {
                (x0, y0, z0) = (System.Math.Min(x0, v.x), System.Math.Min(y0, v.y), System.Math.Min(z0, v.z));
                (x1, y1, z1) = (System.Math.Max(x1, v.x), System.Math.Max(y1, v.y), System.Math.Max(z1, v.z));
            }
            return x0 <= box.b.x && x1 >= box.a.x && y0 <= box.b.y && y1 >= box.a.y && z0 <= box.b.z && z1 >= box.a.z;
        }

        public static bool On(PartShape s) => s.polys.Exists(p => p.tag == FaceTag.Engraved);

        /// <summary>Porque é que nada ficou gravado.</summary>
        public static string Why(PartShape p) => p.bodies.Exists(b => Works(b.substance)) ? On(p) ? "o desenho não toca na peça, ou já lá está gravado" : "o desenho não toca na peça" : $"só se grava vidro, ferro e alumínio, e a peça é de {p.substance.ToString().ToLower()}";
    }
}
