using System.Collections.Generic;
using UnityEngine;
using Link = Factory.RealSaw.Link;

namespace Factory
{
    /// <summary>
    /// Estante de paletes, igual para todos os materiais: ocupa 3 x 2 células e leva quatro cargas em dois andares, como a
    /// do jogo. A frente é +z. O que cada material precisa a mais, como tabuleiros e calços, vem com a carga.
    /// </summary>
    public static class RealShelf
    {
        public const int Slots = 4;
        /// <summary>Alturas dos dois andares, as mesmas do jogo.</summary>
        public static readonly float[] Decks = { 0.16f, 1.8f };
        const float Wide = 1.43f, Deep = 0.55f, Top = 3.14f, SlotX = 0.7f;

        /// <summary>Lugar de uma carga, visto de frente: em baixo à esquerda, em baixo à direita, e depois em cima.</summary>
        public static Vector3 Slot(int i) => new Vector3((i % 2 == 0 ? 1 : -1) * SlotX, Decks[i / 2], 0);

        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        static readonly int[] Sides = { -1, 1 };
        public static int Triangles { get; private set; }
        static Transform mould, moulds;

        /// <summary>Guarda um modelo acabado de fazer, fora de vista, para tirar cópias dele. As malhas ficam de todas as cópias.</summary>
        internal static Transform Keep(Transform made)
        {
            if (!moulds)
            {
                moulds = new GameObject("Moldes").transform;
                moulds.gameObject.SetActive(false);
                if (Application.isPlaying) Object.DontDestroyOnLoad(moulds.gameObject);
            }
            foreach (var f in made.GetComponentsInChildren<MeshFilter>(true)) Kit.Share(f.sharedMesh);
            made.SetParent(moulds, false);
            return made;
        }

        internal static Transform Copy(Transform of, Transform parent)
        {
            var t = Object.Instantiate(of.gameObject, parent, false).transform;
            t.name = of.name;
            // Na camada do nível onde fica, para se esconder com ele.
            if (parent) foreach (var c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = parent.gameObject.layer;
            return t;
        }

        /// <summary>As malhas fazem-se uma vez só: as outras estantes são cópias que as usam.</summary>
        public static Transform Make(Transform parent)
        {
            if (mould) return Copy(mould, parent);
            var t = new GameObject("Estante de paletes").transform;
            var (always, near, far) = (new Link("Sempre", t), new Link("Ao perto", t), new Link("Ao longe", t));
            foreach (int s in Sides)
            {
                foreach (int f in Sides) Upright(near, far, new Vector3(s * Wide, 0, f * Deep), f);
                Bracing(always, near, s);
                Guard(always, near, new Vector3(s * Wide, 0, Deep));
            }
            foreach (float y in Decks)
            {
                foreach (int f in Sides) Beam(always, near, y, f);
                foreach (int s in Sides) Deck(always, y, s * SlotX);
            }
            Triangles = always.Show() + near.Show();
            far.Show();
            foreach (var r in near.t.GetComponentsInChildren<MeshRenderer>()) if (r.name is "Bolt" or "Black") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Detail(t, new[] { always.t, near.t }, new[] { always.t, far.t }, 0.36f);
            return Copy(mould = Keep(t), parent);
        }

        /// <summary>Ao longe troca o que não se distingue por uma versão simples.</summary>
        internal static void Detail(Transform t, Transform[] near, Transform[] far, float until)
        {
            Renderer[] All(Transform[] l)
            {
                var r = new List<Renderer>();
                foreach (var a in l) r.AddRange(a.GetComponentsInChildren<Renderer>());
                return r.ToArray();
            }
            var g = t.gameObject.AddComponent<LODGroup>();
            g.SetLODs(new[] { new LOD(until, All(near)), new LOD(0, All(far)) });
            g.RecalculateBounds();
        }

        /// <summary>Montante de chapa dobrada em C, com duas filas de furos na face de fora e o lado aberto para dentro.</summary>
        static void Upright(Link near, Link far, Vector3 p, int f)
        {
            const float half = 0.05f, reach = 0.045f, skin = 0.003f, low = 0.008f;
            Vector3 F = Z * f;
            var line = Mold.Bend(0.006f, 3, new Vector2(-0.028f, -reach), new Vector2(-half + skin / 2, -reach), new Vector2(-half + skin / 2, reach - skin / 2), new Vector2(half - skin / 2, reach - skin / 2), new Vector2(half - skin / 2, -reach), new Vector2(0.028f, -reach));
            near.On("RealRackBlue", p, X, F, Y).Sweep(Mold.Thick(line, skin), new List<(Vector3, Vector3, float)> { (new Vector3(0, 0, low), X, 0), (new Vector3(0, 0, Top), X, Top) }, 0.08f);
            foreach (int a in Sides)
            {
                var holes = new List<Vector2>();
                for (float y = 0.11f; y < Top - 0.04f; y += 0.1f) holes.Add(new Vector2(y, a * 0.022f));
                near.On("RealRackBlue", p + F * reach, Y, X, F).Punched(low, Top, a < 0 ? -0.0425f : 0, a < 0 ? 0 : 0.0425f, skin, holes, 0.012f, 0.0075f, 14);
                for (float y = 0.16f; y < Top - 0.04f; y += 0.1f) near.On("RealBlack", p + new Vector3(a * half, y, 0), Z, Y, X * a).Plate(Mold.Rect(0.013f, 0.03f, 0.005f, 1), 0, 0.0006f);
            }
            far.On("RealRackBlue", p, X, Z, Y).Plate(Mold.Rect(half * 2, reach * 2, 0.005f, 1), low, Top);
            // Pé aparafusado ao chão.
            foreach (var k in new[] { near, far }) k.On("RealRackBlue", p - F * 0.02f, X, Z, Y).Plate(Mold.Rect(0.138f, 0.2f, 0.008f, 2), 0, 0.009f, 0.002f, 1);
            foreach (int a in Sides) near.On("RealBolt", p + new Vector3(a * 0.045f, 0.009f, 0) - F * 0.085f, X, Z, Y).Nut(0, 0.022f, 0.012f, a).Thread(0.011f, 0.03f, 0.007f, 0.0045f);
        }

        /// <summary>Travessas entre o montante da frente e o de trás.</summary>
        static void Bracing(Link k, Link near, int s)
        {
            float x = s * Wide;
            void Bar(Vector3 a, Vector3 b)
            {
                Vector3 d = (b - a).normalized, n = Vector3.Cross(d, X);
                k.On("RealRackBlue", a, X, n, d).Plate(Mold.Rect(0.026f, 0.042f, 0.004f, 1), 0, (b - a).magnitude, 0.001f, 1);
                foreach (var q in new[] { a + d * 0.02f, b - d * 0.02f }) near.On("RealBolt", q - X * (s * 0.013f), Z, Y, X * -s).Bolt(0.017f, q.y);
            }
            const float z = Deep - 0.03f;
            foreach (float y in new[] { 0.24f, Top - 0.12f }) Bar(new Vector3(x, y, -z), new Vector3(x, y, z));
            for (int i = 0; i < 3; i++)
            {
                float y = 0.31f + i * 0.9f;
                Bar(new Vector3(x, y, i % 2 == 0 ? -z : z), new Vector3(x, y + 0.84f, i % 2 == 0 ? z : -z));
            }
        }

        /// <summary>Proteção amarela no pé da frente, contra as pancadas da empilhadora.</summary>
        static void Guard(Link k, Link near, Vector3 p)
        {
            const float side = 0.0625f, high = 0.46f;
            var line = Mold.Bend(0.014f, 4, new Vector2(-side, 0.032f), new Vector2(-side, 0.066f), new Vector2(side, 0.066f), new Vector2(side, 0.032f));
            k.On("RealYellow", p, X, Z, Y).Sweep(Mold.Thick(line, 0.006f), new List<(Vector3, Vector3, float)> { (new Vector3(0, 0, 0.004f), X, 0), (new Vector3(0, 0, high), X, high) });
            k.On("RealYellow", p + Z * 0.115f, X, Z, Y).Plate(Mold.Rect(0.131f, 0.11f, 0.012f, 2), 0, 0.009f, 0.002f, 1);
            foreach (int a in Sides) near.On("RealBolt", p + new Vector3(a * 0.038f, 0.009f, 0.128f), X, Z, Y).Nut(0, 0.024f, 0.013f, a + 1).Thread(0.012f, 0.032f, 0.0075f, 0.0045f);
        }

        /// <summary>Longarina laranja encaixada nos montantes. Na frente leva dois porta-etiquetas.</summary>
        static void Beam(Link k, Link near, float deck, int f)
        {
            const float tall = 0.1f, thick = 0.046f, end = Wide - 0.052f;
            float y = deck - 0.009f - tall / 2;
            Vector3 F = Z * f;
            // Dois perfis soldados: vê-se o vinco a meio da altura.
            var shape = Mold.Round(2, (-thick / 2, -tall / 2, 0.005f), (thick / 2, -tall / 2, 0.005f), (thick / 2, 0.012f, 0), (thick / 2 - 0.003f, 0.014f, 0), (thick / 2 - 0.003f, 0.018f, 0), (thick / 2, 0.02f, 0), (thick / 2, tall / 2, 0.005f), (-thick / 2, tall / 2, 0.005f));
            k.On("RealRackOrange", new Vector3(0, y, f * Deep), F, Y, X).Plate(shape, -end, end, 0, 0.6f);
            foreach (int s in Sides)
            {
                Vector3 p = new Vector3(s * end, y - 0.004f, f * (Deep + 0.012f));
                k.On("RealRackOrange", p, Z, Y, X).Plate(Mold.Rect(0.07f, 0.18f, 0.004f, 2), -0.002f, 0.002f, 0.0008f, 1);
                // Aba que abraça a face furada, com os ganchos e o pino de segurança.
                Vector3 q = new Vector3(s * (end + 0.0175f), y - 0.004f, f * (Deep + 0.0475f));
                k.On("RealRackOrange", q, X, Y, F).Plate(Mold.Rect(0.039f, 0.18f, 0.004f, 2), -0.002f, 0.002f, 0.0008f, 1);
                foreach (float a in new[] { -0.065f, 0, 0.065f }) near.On("RealBolt", q + new Vector3(s * 0.004f, a, f * 0.002f), X, Y, F).Turn(12, (0, 0.0075f), (0.002f, 0.007f), (0.0032f, 0.004f), (0.0034f, 0));
                near.On("RealBolt", p + new Vector3(-s * 0.002f, 0.03f, 0), Z, Y, X * -s).Bolt(0.016f, s * 0.4f + f);
            }
            if (f < 0) return;
            foreach (int s in Sides)
            {
                Vector3 p = new Vector3(s * SlotX, y, Deep + thick / 2);
                k.On("RealCabinet", p, X, Y, Z).Plate(Mold.Rect(0.2f, 0.072f, 0.005f, 2), 0, 0.003f, 0.0008f, 1);
                k.On("RealInkWhite", p + Z * 0.003f, X, Y, Z).Plate(Mold.Rect(0.184f, 0.056f, 0.002f, 1), 0, 0.0008f);
            }
        }

        /// <summary>Grade de arame pousada nas longarinas, com as pontas dobradas para baixo à frente e atrás.</summary>
        static void Deck(Link k, float y, float x)
        {
            const float wide = 0.67f, deep = Deep + 0.026f, r = 0.0026f;
            for (int i = 0; i <= 26; i++)
            {
                float a = x + Mathf.Lerp(-wide, wide, i / 26f);
                k.On("RealGalva", new Vector3(a, y - r, 0), X, Y, Z).Turn(5, (-deep, 0), (-deep, r), (deep, r), (deep, 0));
                foreach (int f in Sides) k.On("RealGalva", new Vector3(a, y, f * deep), X, Z, Y).Turn(5, (-0.045f, 0), (-0.045f, r), (-r, r));
            }
            for (int i = 0; i <= 10; i++)
                k.On("RealGalva", new Vector3(x, y - r * 3, Mathf.Lerp(-0.5f, 0.5f, i / 10f)), Z, Y, X).Turn(5, (-wide - 0.004f, 0), (-wide - 0.004f, r), (wide + 0.004f, r), (wide + 0.004f, 0));
            foreach (int f in Sides) k.On("RealGalva", new Vector3(x, y - 0.034f, f * (deep + r * 2)), Z, Y, X).Turn(5, (-wide - 0.004f, 0), (-wide - 0.004f, r), (wide + 0.004f, r), (wide + 0.004f, 0));
            // Calhas por baixo, que é o que aguenta o peso.
            for (int i = -1; i <= 1; i++) k.On("RealGalva", new Vector3(x + i * 0.45f, y - 0.03f, 0), X, Y, Z).Plate(Mold.Rect(0.05f, 0.028f, 0.003f, 1), -Deep + 0.026f, Deep - 0.026f, 0, 0.5f);
        }
    }
}
