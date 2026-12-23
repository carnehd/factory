using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Factory
{
    /// <summary>
    /// Uma peça vista de frente para uma face, sem perspetiva, à escala que se pedir. Dois destes lado a lado têm a mesma luz e as mesmas medidas:
    /// é assim que o ecrã de desenho da fresa põe o pedido ao pé da peça.
    /// </summary>
    public sealed class FaceView
    {
        public readonly VisualElement view = Ui.Box("sk-view");
        readonly string room;
        Camera cam;
        Transform part, rest, under;
        RenderTexture image;
        static int rooms;
        const float Back = 3;

        public FaceView(string name, string room)
        {
            this.room = room;
            view.name = name;
            view.pickingMode = PickingMode.Position;
        }

        public Vector2 Size => view.layout.size;

        public void Piece(PartShape s, Vector3 centre) { Put(part, s, centre, null); Put(under, s, centre, null); centreOf = centre; }
        Vector3 centreOf;

        /// <summary>O que se solta no recorte, quase transparente. Null não mostra nada.</summary>
        public void Rest(PartShape s, Vector3 centre, Color c) => Put(rest, s, centre, c);

        void Put(Transform t, PartShape s, Vector3 centre, Color? ghost)
        {
            t.gameObject.SetActive(s != null);
            if (s == null) return;
            t.localPosition = centre;
            t.GetComponent<MeshFilter>().sharedMesh = s.Mesh;
            var mats = Mats.ForShape(s);
            if (ghost is Color c) { mats = new Material[mats.Length]; for (int i = 0; i < mats.Length; i++) mats[i] = Mats.Ghost(c); }
            t.GetComponent<MeshRenderer>().sharedMaterials = mats;
        }

        /// <summary>Chamado em cada imagem enquanto o ecrã está aberto.</summary>
        /// <param name="turn">Como a peça se vira para quem vê.</param>
        /// <param name="look">O sítio que fica ao meio, em metros.</param>
        /// <param name="scale">Pontos do ecrã por metro.</param>
        public void Show(Quaternion turn, Vector2 look, float scale)
        {
            Studio();
            if (view.panel == null || !(Size.x > 1) || !(Size.y > 1)) return;
            float dense = view.panel.scaledPixelsPerPoint;
            int w = Mathf.Clamp(Mathf.RoundToInt(Size.x * dense), 16, 4096), h = Mathf.Clamp(Mathf.RoundToInt(Size.y * dense), 16, 4096);
            if (image == null || image.width != w || image.height != h)
            {
                cam.targetTexture = null;
                if (image) { image.Release(); Object.Destroy(image); }
                image = new RenderTexture(w, h, 24) { antiAliasing = 8 };
                cam.targetTexture = image;
                view.style.backgroundImage = Background.FromRenderTexture(image);
            }
            cam.enabled = true;
            part.parent.localRotation = turn;
            // Entre dois bocados da mesma face pode ficar uma fresta de um ponto, por onde se via o fundo. A peça repetida um ponto ao lado tapa-a.
            float dot = 1 / (scale * dense);
            under.localPosition = centreOf + Quaternion.Inverse(turn) * new Vector3(0.7f * dot, -0.7f * dot, 0.2f * dot);
            cam.transform.localPosition = new Vector3(look.x, look.y, -Back);
            cam.orthographicSize = Size.y / 2 / scale;
        }

        public void Hide() { if (cam) cam.enabled = false; }

        public void Studio()
        {
            if (cam) return;
            var at = new GameObject(room).transform;
            at.position = new Vector3(-60 - 30 * rooms++, -300, 0);
            var both = new GameObject("Peças").transform;
            both.SetParent(at, false);
            Transform New(string name)
            {
                var t = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                t.SetParent(both, false);
                return t;
            }
            part = New("Peça");
            under = New("Por baixo");
            rest = New("Sobra");
            foreach (var t in new[] { under, rest }) t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rest.gameObject.SetActive(false);
            cam = new GameObject("Câmara").AddComponent<Camera>();
            cam.transform.SetParent(at, false);
            cam.orthographic = true;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = Back * 2;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x2E, 0x38, 0x43, 255);
            cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        }
    }
}
