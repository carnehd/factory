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
        /// <summary>O meio da máquina na Oficina. As teclas não levam a vista para mais longe do que isto.</summary>
        Vector3 home;
        const float Around = 1.8f;
        View showroom = new View { yaw = -24, pitch = 36, dist = 30 };
        Vector3 showCentre, showReach;
        View now;
        /// <summary>0 = fábrica, 1 = Oficina, 2 = mostruário.</summary>
        int place;
        bool inWorkshop => place == 1;

        ref View Current
        {
            get
            {
                if (place == 1) return ref workshop;
                if (place == 2) return ref showroom;
                return ref factory;
            }
        }

        public CameraRig(Camera cam, Vector3 workshopPivot)
        {
            this.cam = cam;
            cam.fieldOfView = 34;
            cam.nearClipPlane = 0.1f;
            cam.cullingMask = ~(1 << FloorMirror.Ceiling | 1 << FloorMirror.Daylight);
            home = workshopPivot;
            workshop = new View { pivot = workshopPivot, yaw = -34, pitch = 20, dist = 7 };
            FitFactory();
            now = factory;
            Apply();
        }

        /// <summary>Céu à volta da fábrica. Na Oficina e no mostruário fica o fundo escuro de sempre.</summary>
        public void ShowSky(bool on)
        {
            if (on && !RenderSettings.skybox) RenderSettings.skybox = Mats.Sample("Sky");
            cam.clearFlags = on ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        }

        /// <summary>Afasta a vista da fábrica até caber o armazém todo, sem mexer no ângulo.</summary>
        public void FitFactory()
        {
            float k = Limit();
            var b = FactoryGrid.Bounds(0);
            // Deixa a entrada e a entrega fora dos painéis dos lados.
            var s = FactoryGrid.StoreBounds;
            factory.pivot = new Vector3(7.5f + (b.xMin + b.xMax - 24 + s.xMin - FactoryGrid.StoreWest) * 0.5f, factory.pivot.y, 2.4f + (b.yMin + Mathf.Max(b.yMax, s.yMax - 3) - 14) * 0.45f);
            factory.dist = 50 * k;
        }

        /// <summary>Até onde a câmara pode ir com a fábrica deste tamanho. Não mexe na vista.</summary>
        public float Limit()
        {
            var b = FactoryGrid.Bounds(0);
            // O que se juntou às estantes também tem de caber.
            var s = FactoryGrid.StoreBounds;
            float k = Mathf.Max((b.width + 20 + FactoryGrid.StoreWest - s.xMin) / 44f, (b.height + 19 + Mathf.Max(0, s.yMax - Mathf.Max(b.yMax, FactoryGrid.StoreNorth + 1))) / 33f);
            maxDist = 62 * Mathf.Max(1, k);
            cam.farClipPlane = 150 * Mathf.Max(1, k);
            // As sombras têm de chegar ao chão visto de mais longe.
            Crowd.Shadows(78 * Mathf.Max(1, k));
            return k;
        }

        /// <summary>Células que a câmara pode andar para lá da fábrica. Com a ferramenta do espaço vai mais longe.</summary>
        public float beyond;

        /// <summary>Sobe ou desce até um nível e esconde os que ficam por cima dele.</summary>
        public void ShowLevel(int level)
        {
            factory.pivot.y = level * Lift.LevelHeight;
            int mask = ~(1 << FloorMirror.Ceiling | 1 << FloorMirror.Daylight);
            for (int l = level + 1; l < Lift.MaxLevels; l++) mask &= ~(1 << FactoryGrid.Layer(l));
            cam.cullingMask = mask;
            Storey.Show(level);
        }

        /// <summary>Aproxima a vista da fábrica de um sítio.</summary>
        /// <summary>A vista de cima, tal como está.</summary>
        public (Vector3 pivot, float dist, float yaw, float pitch) Factory => (factory.pivot, factory.dist, factory.yaw, factory.pitch);

        public void LookAt(Vector3 point, float dist, float yaw, float pitch)
        {
            (factory.yaw, factory.pitch) = (yaw, pitch);
            LookAt(point, dist);
        }

        public void LookAt(Vector3 point, float dist)
        {
            factory.pivot = point;
            factory.dist = dist;
        }

        View kept;
        /// <summary>Vê de perto uma coisa da fábrica, com ShowFrom, a partir da vista em que se está. Falso volta à de cima.</summary>
        internal (Vector3 pivot, float dist, float yaw, float pitch) Study(bool on)
        {
            var at = now;
            if (place == 0) at.pivot.y += Rise(at.dist);
            if (on) { kept = showroom; showroom = at; } else showroom = kept;
            Go(on ? 2 : 0);
            return (at.pivot, at.dist, at.yaw, at.pitch);
        }

        /// <summary>Para onde se olha na vista de cima da fábrica.</summary>
        public (Vector3 pivot, float yaw) Aim => (factory.pivot, factory.yaw);

        public void Switch(bool toWorkshop) => Go(toWorkshop ? 1 : 0);

        void Go(int where)
        {
            place = where;
            if (where == 1) workshop.pivot = home;
            now = Current;
            Apply();
        }

        /// <summary>Entra no mostruário, que ocupa reach para cada lado de centre.</summary>
        public void EnterShowroom(Vector3 centre, Vector3 reach)
        {
            showCentre = centre;
            showReach = reach;
            Go(2);
        }

        /// <summary>No mostruário, vai devagar até um sítio.</summary>
        public void ShowAt(Vector3 point, float dist)
        {
            showroom.pivot = point;
            showroom.dist = dist;
        }

        /// <summary>No mostruário, acompanha um sítio que se mexe, sem mudar a distância.</summary>
        public void Follow(Vector3 point) => showroom.pivot = point;

        /// <summary>O mesmo, já com o ângulo, sem esperar pelo movimento.</summary>
        public void ShowFrom(Vector3 point, float dist, float yaw, float pitch)
        {
            showroom = new View { pivot = point, dist = dist, yaw = yaw, pitch = pitch };
            now = showroom;
            Apply();
        }

        /// <summary>O braço vê-se do lado da entrada; o forno do lado da saída, onde aparece o vidro.</summary>
        public void FaceWorkshopExit(bool exit) => workshop.yaw = exit ? 214 : -34;

        /// <summary>Na Oficina, afasta-se pelo menos até esta distância, para uma máquina grande caber.</summary>
        public void WorkshopRoom(float dist) => workshop.dist = Mathf.Max(workshop.dist, dist);

        /// <summary>Na Oficina, sobe devagar para se ver por cima, se ainda se estiver mais em baixo.</summary>
        public void WorkshopFrom(float pitch) { if (workshop.pitch < pitch) FaceWorkshop(workshop.yaw, pitch); }

        /// <summary>Na Oficina, roda devagar até este ângulo.</summary>
        public void FaceWorkshop(float yaw, float pitch)
        {
            // Pelo caminho mais curto, mesmo depois de dar várias voltas.
            workshop.yaw += Mathf.DeltaAngle(workshop.yaw, yaw);
            workshop.pitch = pitch;
            workshop.pivot = home;
            workshop.dist = Mathf.Min(workshop.dist, 5.2f);
        }

        public void Orbit(Vector2 pixels)
        {
            ref var v = ref Current;
            v.yaw += pixels.x * 0.25f;
            v.pitch = Mathf.Clamp(v.pitch - pixels.y * 0.2f, place == 1 ? -5 : place == 2 ? 4 : 18, 85);
        }

        public void Tick(bool pointerFree, bool keysFree)
        {
            ref var v = ref Current;
            var mouse = Mouse.current;
            if (mouse != null && pointerFree)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f)
                {
                    float to = Mathf.Clamp(v.dist * Mathf.Pow(0.88f, Mathf.Sign(wheel)), place == 1 ? 1.4f : place == 2 ? 1.6f : Closest, place == 1 ? 12 : place == 2 ? 60 : maxDist);
                    if (place == 0 && to < Near) Dive(mouse.position.ReadValue(), to); else v.dist = to;
                }
                if (mouse.rightButton.isPressed && !mouse.rightButton.wasPressedThisFrame) Orbit(mouse.delta.ReadValue());
            }
            var kb = Keyboard.current;
            // Ctrl+S e Ctrl+D são guardar e duplicar.
            if (kb != null && keysFree && !kb.ctrlKey.isPressed)
            {
                Vector3 m = default;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) m.z++;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) m.z--;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) m.x++;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) m.x--;
                v.pivot += Quaternion.Euler(0, v.yaw, 0) * m * (v.dist * 0.7f * Setup.CameraPace * Time.unscaledDeltaTime);
                if (place == 1)
                {
                    v.pivot.x = Mathf.Clamp(v.pivot.x, home.x - Around, home.x + Around);
                    v.pivot.z = Mathf.Clamp(v.pivot.z, home.z - Around, home.z + Around);
                }
                else if (place == 2)
                {
                    v.pivot.x = Mathf.Clamp(v.pivot.x, showCentre.x - showReach.x, showCentre.x + showReach.x);
                    v.pivot.z = Mathf.Clamp(v.pivot.z, showCentre.z - showReach.z, showCentre.z + showReach.z);
                }
                else Fence();
            }
            float k = 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, v.pivot, k);
            now.yaw = Mathf.Lerp(now.yaw, v.yaw, k);
            now.pitch = Mathf.Lerp(now.pitch, v.pitch, k);
            now.dist = Mathf.Lerp(now.dist, v.dist, k);
            Apply();
        }

        /// <summary>Na fábrica: a distância mais curta, e a partir de qual se aproxima do sítio onde o rato está.</summary>
        internal const float Closest = 1.8f, Near = 7;

        /// <summary>De perto olha-se para a altura das máquinas e dos tapetes, e não para o chão por baixo deles.</summary>
        static float Rise(float dist) => 0.7f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Near, 2.5f, dist));

        void Fence()
        {
            var b = FactoryGrid.Bounds(0);
            factory.pivot.x = Mathf.Clamp(factory.pivot.x, Mathf.Min(0, b.xMin, FactoryGrid.StoreBounds.xMin + 14) - 16 - beyond, b.xMax + 2 + beyond);
            factory.pivot.z = Mathf.Clamp(factory.pivot.z, Mathf.Min(0, b.yMin) - 13 - beyond, Mathf.Max(b.yMax, FactoryGrid.StoreBounds.yMax - 3) + 2 + beyond);
        }

        /// <summary>Muda a distância na fábrica, e o que está debaixo do rato não sai do lugar.</summary>
        void Dive(Vector2 at, float to)
        {
            var q = Quaternion.Euler(factory.pitch, factory.yaw, 0);
            float tall = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), top = factory.pivot.y + BeltPath.Top;
            Vector3 ray = q * new Vector3((at.x / Screen.width * 2 - 1) * tall * cam.aspect, (at.y / Screen.height * 2 - 1) * tall, 1);
            Vector3 Eye(float d) => factory.pivot + Vector3.up * Rise(d) - q * Vector3.forward * d;
            // Perto do horizonte o rato não aponta para nada: aproxima-se do meio.
            if (ray.y < -0.1f)
            {
                Vector3 was = Eye(factory.dist), will = Eye(to), move = was + ray * ((top - was.y) / ray.y) - (will + ray * ((top - will.y) / ray.y));
                factory.pivot += new Vector3(move.x, 0, move.z);
            }
            factory.dist = to;
            Fence();
        }

        // ---------- Mostruário com o rato todo ----------

        const float Nearest = 0.9f, Farthest = 34;
        /// <summary>Botão que começou fora dos painéis: 0 = nenhum, 1 = arrasta o chão, 2 = roda a vista.</summary>
        int held;

        /// <summary>
        /// No mostruário: a roda aproxima o sítio onde o rato está, o botão esquerdo ou o do meio arrasta, o direito roda,
        /// W A S D andam e Q e E descem e sobem. ground é a altura das coisas que se querem ver.
        /// </summary>
        public void Roam(bool pointerFree, bool keysFree, float ground)
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                bool turn = mouse.rightButton.isPressed, pull = mouse.leftButton.isPressed || mouse.middleButton.isPressed;
                bool began = mouse.rightButton.wasPressedThisFrame || mouse.leftButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame;
                if (began) held = !pointerFree ? 0 : turn ? 2 : 1;
                else if (held == 2 && turn) Orbit(mouse.delta.ReadValue());
                else if (held == 1 && pull) Drag(mouse.delta.ReadValue());
                else if (!turn && !pull) held = 0;
                float wheel = mouse.scroll.ReadValue().y;
                // Um clique da roda vale 1 ou 120, conforme o rato.
                if (Mathf.Abs(wheel) > 20) wheel /= 120;
                if (pointerFree && wheel != 0) Zoom(mouse.position.ReadValue(), Mathf.Clamp(wheel, -4, 4), ground);
            }
            var kb = Keyboard.current;
            if (kb != null && keysFree)
            {
                Vector3 m = default;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) m.z++;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) m.z--;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) m.x++;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) m.x--;
                if (kb.eKey.isPressed) m.y++;
                if (kb.qKey.isPressed) m.y--;
                // De perto não fica lenta demais.
                showroom.pivot += Quaternion.Euler(0, showroom.yaw, 0) * m * (Mathf.Max(2.5f, showroom.dist * 0.7f) * (kb.shiftKey.isPressed ? 2 : 1) * Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            }
            Hold(ground);
            Smooth(20);
        }

        /// <summary>Arrasta o chão com o rato: o que está debaixo dele acompanha-o.</summary>
        public void Drag(Vector2 pixels)
        {
            float unit = 2 * showroom.dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            var q = Quaternion.Euler(0, showroom.yaw, 0);
            showroom.pivot -= q * new Vector3(pixels.x * unit, 0, pixels.y * unit / Mathf.Max(0.35f, Mathf.Sin(showroom.pitch * Mathf.Deg2Rad)));
        }

        /// <summary>Aproxima ou afasta, e o sítio por baixo do rato não sai do lugar.</summary>
        public void Zoom(Vector2 at, float clicks, float ground)
        {
            ref var v = ref showroom;
            float to = Mathf.Clamp(v.dist * Mathf.Pow(0.86f, clicks), Nearest, Farthest), k = to / v.dist;
            var q = Quaternion.Euler(v.pitch, v.yaw, 0);
            Vector3 eye = v.pivot - q * Vector3.forward * v.dist;
            float tall = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 ray = q * new Vector3((at.x / Screen.width * 2 - 1) * tall * cam.aspect, (at.y / Screen.height * 2 - 1) * tall, 1);
            // Acima do horizonte, ou longe demais, conta a distância a que já se estava a olhar.
            float far = ray.y < -0.01f ? (ground - eye.y) / ray.y : v.dist;
            if (far <= 0 || far > v.dist * 2.5f) far = v.dist;
            Vector3 p = eye + ray * far;
            v.pivot = p + (v.pivot - p) * k;
            v.dist = to;
        }

        /// <summary>Não deixa sair do mostruário, nem ir para baixo do chão.</summary>
        void Hold(float ground)
        {
            showroom.pivot.x = Mathf.Clamp(showroom.pivot.x, showCentre.x - showReach.x, showCentre.x + showReach.x);
            showroom.pivot.z = Mathf.Clamp(showroom.pivot.z, showCentre.z - showReach.z, showCentre.z + showReach.z);
            showroom.pivot.y = Mathf.Clamp(showroom.pivot.y, ground - 0.4f, ground + 2.4f);
        }

        /// <summary>O sítio para onde se olha e a distância, para os ensaios.</summary>
        public (Vector3 pivot, float dist) Seen => (showroom.pivot, showroom.dist);

        void Smooth(float speed)
        {
            ref var v = ref Current;
            float k = 1 - Mathf.Exp(-speed * Time.unscaledDeltaTime);
            now.pivot = Vector3.Lerp(now.pivot, v.pivot, k);
            now.yaw = Mathf.Lerp(now.yaw, v.yaw, k);
            now.pitch = Mathf.Lerp(now.pitch, v.pitch, k);
            now.dist = Mathf.Lerp(now.dist, v.dist, k);
            Apply();
        }

        Vector2 shift = new Vector2(0.12f, 1), shiftTo = new Vector2(0.12f, 1);
        /// <summary>Quanto a vista da Oficina sobe, em partes da altura do ecrã, e quantas vezes mais longe fica.</summary>
        public void WorkshopShift(float up, float far) => shiftTo = new Vector2(up, far);

        void Apply()
        {
            var q = Quaternion.Euler(now.pitch, now.yaw, 0);
            float far = now.dist;
            var side = Vector3.zero;
            if (place == 1)
            {
                // Os painéis da Oficina tapam a parte de baixo: a máquina sobe para o meio do que sobra.
                float k = 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime);
                shift = Vector2.Lerp(shift, shiftTo, k);
                far *= shift.y;
                side = q * Vector3.up * (shift.x * 2 * far * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            }
            cam.transform.SetPositionAndRotation(now.pivot + Vector3.up * (place == 0 ? Rise(now.dist) : 0) - q * Vector3.forward * far - side, q);
        }
    }
}
