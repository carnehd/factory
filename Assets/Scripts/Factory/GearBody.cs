using System;
using UnityEngine;

namespace Factory
{
    /// <summary>O contentor de sucata: a caixa, que a empilhadora leva, e o poste das luzes, que fica.</summary>
    sealed class SkipBody
    {
        readonly Transform home, box;
        readonly Transform[] layers = new Transform[3], lamps = new Transform[3];
        int count = -1, lamp = -1;

        internal SkipBody(Transform root)
        {
            home = root;
            box = new GameObject("Contentor").transform;
            box.SetParent(root, false);
            Part.Group g = new Part.Group(), stays = new Part.Group();
            Part.Get("Sucata, contentor", k => RealPack.Skip(k.On)).Show(box, g);
            for (int i = 0; i < 3; i++) { int n = i; layers[i] = Part.Get("Sucata, sobras " + n, k => RealPack.Scrap(k.On, n)).Show(box, g); }
            g.Close(box.gameObject);
            var post = new GameObject("Poste").transform;
            post.SetParent(root, false);
            Part.Get("Sucata, poste", k => RealPack.SkipPost(k.On)).Show(post, stays);
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                lamps[i] = Part.Get("Sucata, luz " + n, k => RealLine.Glow(k.On, n)).Show(post, stays);
                lamps[i].localPosition = RealPack.SkipLamp;
            }
            stays.Close(post.gameObject);
            Show(0, 0);
        }

        internal Transform Box => box;

        internal void Show(int pieces, int light)
        {
            if (pieces != count)
            {
                count = pieces;
                for (int i = 0; i < 3; i++)
                {
                    float f = Mathf.Clamp01((pieces - i * 10) / 10f), y0 = RealPack.SkipFloor + 0.03f + i * 0.15f, k = Mathf.Max(0.05f, f);
                    if (layers[i].gameObject.activeSelf != f > 0.01f) layers[i].gameObject.SetActive(f > 0.01f);
                    layers[i].localScale = new Vector3(1, k, 1);
                    layers[i].localPosition = Vector3.up * (y0 * (1 - k));
                }
            }
            if (light == lamp) return;
            lamp = light;
            for (int i = 0; i < 3; i++) lamps[i].gameObject.SetActive(i == light);
        }

        /// <summary>A caixa volta para a célula dela.</summary>
        internal void Home()
        {
            box.SetParent(home, false);
            (box.localPosition, box.localRotation, box.localScale) = (Vector3.zero, Quaternion.identity, Vector3.one);
        }
    }

    /// <summary>A estante de sobras. O modelo está virado para +X, e aqui a frente fica no sentido em que os tapetes andam.</summary>
    sealed class OffcutBody
    {
        static readonly Quaternion turn = Quaternion.Euler(0, -90, 0);
        static readonly Vector3 mid = new Vector3(0.5f, 0, 0);

        internal OffcutBody(Transform root)
        {
            var g = new Part.Group();
            var t = Part.Get("Sobras, estante", k => RealPack.Rack(k.On)).Show(root, g);
            (t.localPosition, t.localRotation) = (mid, turn);
            g.Close(root.gameObject);
        }

        /// <summary>O meio do fundo da caixa i, no espaço da máquina.</summary>
        internal static Vector3 Bin(int i) => mid + turn * RealPack.BinAt(i);
    }
}
