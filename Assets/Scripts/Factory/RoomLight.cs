using UnityEngine;
using UnityEngine.Rendering;

namespace Factory
{
    /// <summary>
    /// Luz de dia dentro da fábrica e os reflexos dos metais: fotografa a própria fábrica, uma vez só, e os metais refletem
    /// essa fotografia. Tira-se outra quando a fábrica cresce ou as paredes mudam.
    /// </summary>
    public sealed class RoomLight
    {
        static readonly int Probe = Shader.PropertyToID("_RoomProbe"), Min = Shader.PropertyToID("_RoomMin"), Max = Shader.PropertyToID("_RoomMax");

        /// <summary>A mesma fotografia, para as máquinas desenhadas de uma vez (Crowd): o Unity não lha dá.</summary>
        static readonly int Cube = Shader.PropertyToID("_RoomCube");

        readonly ReflectionProbe probe;
        int shot = -1, wait;
        /// <summary>Os metais já refletem a fábrica como ela está.</summary>
        public bool Ready { get; private set; }

        public RoomLight(Transform world)
        {
            Shader.SetGlobalTexture(Cube, ReflectionProbe.defaultTexture);
            // Uma fábrica aberta antes pode ter deixado estes valores.
            Shader.SetGlobalVector(Probe, Vector4.zero);
            RenderSettings.ambientSkyColor = new Color(1, 1.02f, 1.05f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.59f, 0.6f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.25f, 0.24f);
            var sun = RenderSettings.sun;
            if (sun) { sun.color = new Color(1, 0.975f, 0.94f); sun.intensity = 1.3f; sun.shadowStrength = 0.75f; }
            var v = new GameObject("Cor da imagem").AddComponent<Volume>();
            v.transform.SetParent(world, false);
            v.isGlobal = true;
            v.priority = 10;
            var tone = v.profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            tone.postExposure.value = 0.05f;
            tone.contrast.value = 12;
            tone.saturation.value = -3;

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            // Desligado na qualidade do jogo, porque refaz os reflexos a toda a hora; aqui é só quando se pede.
            QualitySettings.realtimeReflectionProbes = true;
            probe = new GameObject("Reflexos").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(world, false);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.cullingMask = ~0;
            probe.resolution = 512;
            probe.hdr = true;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.5f, 0.53f, 0.56f);
            probe.nearClipPlane = 0.05f;
            probe.farClipPlane = 120;
            probe.size = Vector3.one * 0.01f;
            probe.importance = 0;
            Retake();
        }

        /// <summary>As paredes velhas só desaparecem no fim desta imagem, por isso a fotografia espera um bocado.</summary>
        public void Retake() => wait = 3;

        public void Tick()
        {
            if (!probe) return;
            if (wait > 0 && --wait == 0)
            {
                var b = FactoryGrid.IndoorBounds;
                // Dentro do armazém fechado só se via o escuro.
                if (!Game.I.storeRoom.Open && StoreRoom.Covers(new Vector2Int(Mathf.FloorToInt(b.center.x), Mathf.FloorToInt(b.center.y)))) b = FactoryGrid.Bounds(0);
                // A dois metros e meio, por cima das máquinas, para nenhuma tapar a sala.
                probe.transform.localPosition = new Vector3(b.center.x - 0.5f, 2.6f, b.center.y - 0.5f);
                shot = probe.RenderProbe();
                Ready = false;
            }
            if (Ready || shot < 0 || !probe.IsFinishedRendering(shot) || !probe.realtimeTexture) return;
            var r = FactoryGrid.IndoorBounds;
            RenderSettings.customReflectionTexture = probe.realtimeTexture;
            RenderSettings.reflectionIntensity = 1;
            Shader.SetGlobalTexture(Cube, probe.realtimeTexture);
            Shader.SetGlobalVector(Min, new Vector3(r.xMin - 0.5f, 0, r.yMin - 0.5f));
            Shader.SetGlobalVector(Max, new Vector3(r.xMax - 0.5f, Hangar.Roof, r.yMax - 0.5f));
            Vector4 from = probe.transform.position;
            from.w = 1;
            Shader.SetGlobalVector(Probe, from);
            Ready = true;
        }
    }
}
