using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Factory
{
    /// <summary>Câmara em órbita, com uma vista para a fábrica e outra para a Oficina.</summary>
    public sealed class CameraRig
    {
        struct View { public Vector3 pivot; public float yaw, pitch, dist; }

        public readonly Camera cam;
        View factory = new View { yaw = -10, pitch = 47 };
        float maxDist;
        View workshop;
        View now;
        bool inWorkshop;

        public CameraRig(Camera cam, Vector3 workshopPivot)
        {
            this.cam = cam;
            cam.fieldOfView = 34;
            cam.nearClipPlane = 0.1f;
            workshop = new View { pivot = workshopPivot, yaw = -34, pitch = 20, dist = 5.8f };
            FitFactory();
            now = factory;
            Apply();
        }

        /// <summary>Afasta a vista da fábrica até caber o armazém todo, sem mexer no ângulo.</summary>
        public void FitFactory()
        {
            int w = FactoryGrid.Width, h = FactoryGrid.Height;
            float k = Mathf.Max((w + 11) / (FactoryGrid.MinWidth + 11f), (h + 7) / (FactoryGrid.MinHeight + 7f));
            factory.pivot = new Vector3(9.4f + (w - FactoryGrid.MinWidth) * 0.5f, 0, 5.8f + (h - FactoryGrid.MinHeight) * 0.45f);
            factory.dist = 37 * k;
            maxDist = 45 * k;
            cam.farClipPlane = 120 * k;
            // As sombras têm de chegar ao chão visto de mais longe.
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp) rp.shadowDistance = 60 * k;
        }

        /// <summary>Aproxima a vista da fábrica de um sítio.</summary>
        public void LookAt(Vector3 point, float dist)
        {
            factory.pivot = point;
            factory.dist = dist;
        }

        public void Switch(bool toWorkshop)
        {
            inWorkshop = toWorkshop;
            now = toWorkshop ? workshop : factory;
            Apply();
        }

        /// <summary>O braço vê-se do lado da entrada; o forno do lado da saída, onde aparece o vidro.</summary>
        public void FaceWorkshopExit(bool exit) => workshop.yaw = exit ? 214 : -34;

        public void Orbit(Vector2 pixels)
        {
            ref var v = ref (inWorkshop ? ref workshop : ref factory);
            v.yaw += pixels.x * 0.25f;
            v.pitch = Mathf.Clamp(v.pitch - pixels.y * 0.2f, inWorkshop ? -5 : 18, 85);
        }

        public void Tick(bool pointerFree, bool keysFree)
        {
            ref var v = ref (inWorkshop ? ref workshop : ref factory);
            var mouse = Mouse.current;
            if (mouse != null && pointerFree)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f)
                    v.dist = Mathf.Clamp(v.dist * Mathf.Pow(0.88f, Mathf.Sign(wheel)), inWorkshop ? 3 : 7, inWorkshop ? 12 : maxDist);
                if (mouse.rightButton.isPressed && !mouse.rightButton.wasPressedThisFrame) Orbit(mouse.delta.ReadValue());
            }
            var kb = Keyboard.current;
            if (!inWorkshop && kb != null && keysFree)
            {
                Vector3 m = default;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) m.z++;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) m.z--;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) m.x++;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) m.x--;
                v.pivot += Quaternion.Euler(0, v.yaw, 0) * m * (v.dist * 0.7f * Time.unscaledDeltaTime);
                v.pivot.x = Mathf.Clamp(v.pivot.x, -8, FactoryGrid.Width + 2);
                v.pivot.z = Mathf.Clamp(v.pivot.z, -2, FactoryGrid.Height + 2);
            }
            float k = 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, v.pivot, k);
            now.yaw = Mathf.Lerp(now.yaw, v.yaw, k);
            now.pitch = Mathf.Lerp(now.pitch, v.pitch, k);
            now.dist = Mathf.Lerp(now.dist, v.dist, k);
            Apply();
        }

        void Apply()
        {
            var q = Quaternion.Euler(now.pitch, now.yaw, 0);
            cam.transform.SetPositionAndRotation(now.pivot - q * Vector3.forward * now.dist, q);
        }
    }
}
