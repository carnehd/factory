using System.Collections.Generic;
using UnityEngine;

namespace Factory
{
    /// <summary>
    /// Armazém da zona de testes: um corredor com uma fila de estantes de cada lado, todas iguais, e em cada lugar uma carga
    /// de outro tipo. No jogo cada estante guarda uma só forma; aqui misturam-se para se verem todas.
    /// </summary>
    public sealed class RealStore
    {
        /// <summary>Meio das duas filas, em x: a de trás encosta à parede e a da frente fica de costas para a linha.</summary>
        public const float Back = 18.4f, Front = 10.1f;

        /// <summary>O que há em cada estante, por ordem de lugar: em baixo à esquerda, à direita, e em cima.</summary>
        static readonly (string substance, bool back, float z, string[] forms)[] Plan =
        {
            ("Madeira", true, 5, new[] { RealLoad.Barras, RealLoad.Varões, RealLoad.Cubos, RealLoad.Cilindros }),
            ("Madeira", true, 2, new[] { RealLoad.Rolos, null, RealLoad.Tábuas, RealLoad.Chapas }),
            ("Ferro", true, -1, new[] { RealLoad.Barras, RealLoad.Varões, RealLoad.Cubos, RealLoad.Cilindros }),
            ("Ferro", true, -4, new[] { RealLoad.Rolos, RealLoad.Tubos, RealLoad.Tábuas, RealLoad.Chapas }),
            ("Alumínio", true, -7, new[] { RealLoad.Barras, RealLoad.Varões, RealLoad.Cubos, RealLoad.Cilindros }),
            ("Alumínio", true, -10, new[] { RealLoad.Rolos, RealLoad.Tubos, RealLoad.Tábuas, RealLoad.Chapas }),
            ("Areia", false, -10, new[] { RealLoad.Caixas, RealLoad.Caixas, RealLoad.Caixas, null }),
            ("Cobre", false, -7, new[] { RealLoad.Varões, RealLoad.Tubos, RealLoad.Chapas, RealLoad.Fio }),
            ("Plástico", false, -4, new[] { RealLoad.Sacos, null, RealLoad.Sacos, RealLoad.Sacos }),
            ("Tinta", false, -1, new[] { RealLoad.Bidões + " pretos", null, RealLoad.Bidões + " vermelhos", RealLoad.Bidões + " amarelos" }),
            ("Tinta", false, 2, new[] { null, null, RealLoad.Bidões + " azuis", RealLoad.Bidões + " brancos" })
        };

        public readonly Transform t;
        public readonly List<Transform> racks = new List<Transform>(), loads = new List<Transform>();
        public int Triangles { get; }

        public RealStore(Transform parent)
        {
            t = new GameObject("Armazém realista").transform;
            t.SetParent(parent, false);
            foreach (var (substance, back, z, forms) in Plan)
            {
                var rack = RealShelf.Make(t);
                Put(rack, back, z);
                racks.Add(rack);
                Triangles += RealShelf.Triangles;
                for (int i = 0; i < RealShelf.Slots; i++)
                {
                    if (forms[i] == null) continue;
                    // A carga fica ao lado da estante e não dentro dela, porque a estante é o molde das outras.
                    var load = RealLoad.Make(substance, forms[i], t);
                    load.localPosition = rack.localPosition + rack.localRotation * RealShelf.Slot(i);
                    load.localRotation = rack.localRotation;
                    loads.Add(load);
                }
            }
            Lines();
        }

        static void Put(Transform rack, bool back, float z)
        {
            rack.localPosition = new Vector3(back ? Back : Front, 0, z);
            rack.localRotation = Quaternion.Euler(0, back ? -90 : 90, 0);
        }

        /// <summary>Riscas amarelas no chão, à frente de cada fila.</summary>
        void Lines()
        {
            var m = new Mold();
            foreach (var (x, z0, z1) in new[] { (Back - 1.05f, -11.6f, 6.6f), (Front + 1.05f, -11.6f, 3.6f) })
                m.Axes(new Vector3(x, 0, (z0 + z1) / 2), Vector3.right, Vector3.forward, Vector3.up).Plate(Mold.Rect(0.08f, z1 - z0, 0), 0, 0.0016f);
            m.Show("Yellow", t, Mats.Sample("RealYellow")).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static RawKind? Kind(Substance s, string form)
        {
            if (form == null) return null;
            if (s == Substance.Areia) return RawKind.Sand;
            return form switch
            {
                RealLoad.Cubos => new RawKind(RawForm.Cubo, s), RealLoad.Cilindros => new RawKind(RawForm.Cilindro, s), RealLoad.Barras => new RawKind(RawForm.Barra, s), RealLoad.Varões => new RawKind(RawForm.Varão, s),
                RealLoad.Rolos => new RawKind(RawForm.Rolo, s), RealLoad.Tábuas => new RawKind(RawForm.Tábua, s), RealLoad.Chapas => new RawKind(RawForm.Chapa, s), _ => (RawKind?)null
            };
        }

        /// <summary>As estantes que o jogo tem agora, nos mesmos sítios. Só há as dos materiais que já se encomendam.</summary>
        public static void Old(Transform parent)
        {
            foreach (var (substance, back, z, forms) in Plan)
            {
                if (!System.Enum.TryParse(substance, out Substance s) || s == Substance.Vidro || System.Array.IndexOf(Warehouse.Materials, s) < 0) continue;
                var rack = new GameObject("Estante atual").transform;
                rack.SetParent(parent, false);
                Put(rack, back, z);
                var kinds = System.Array.ConvertAll(forms, f => Kind(s, f));
                Shelf.OldFrame(rack, kinds[0].Value);
                for (int i = 0; i < kinds.Length; i++)
                    if (kinds[i] is RawKind kind) new RawLoad(kind, Warehouse.LoadSize, rack, true).t.localPosition = Shelf.SlotAt(i ^ 1);
            }
        }
    }
}
