// Passagens comuns aos shaders da fábrica. Quem inclui já declarou o seu UnityPerMaterial
// e escolhe a passagem com FACTORY_FORWARD, FACTORY_SHADOW, FACTORY_DEPTH ou FACTORY_DEPTH_NORMALS.
#ifndef FACTORY_PASSES
#define FACTORY_PASSES

#if defined(DOTS_INSTANCING_ON) && defined(FACTORY_FORWARD)
// Desenhadas de uma vez, o Unity não dá às máquinas a fotografia da sala: vem de RoomLight.
TEXTURECUBE(_RoomCube); SAMPLER(sampler_RoomCube);
#define unity_SpecCube0 _RoomCube
#define samplerunity_SpecCube0 sampler_RoomCube
#undef unity_SpecCube0_HDR
#define unity_SpecCube0_HDR float4(1, 1, 0, 0)
#endif
#if defined(LOD_FADE_CROSSFADE)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

#if defined(FACTORY_FORWARD)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct Surface
{
    half3 albedo;
    half metallic, smoothness, occlusion;
};

// Sala fechada, fotografada por RoomLight no jogo e por RealBeltBench na zona de testes. Com _RoomProbe.w a zero não conta.
float4 _RoomProbe, _RoomMin, _RoomMax;

// Afinações do mapa de testes (LightBench); a zero, que é como o jogo as tem, nada muda.
// _SunMatte: parte do clarão direto da luz principal que se tira. Uma luz a pique faz de cada face de cima um espelho
// dela para quem olha de cima; lâmpadas compridas não fazem isso, e o reflexo delas já vem da fotografia da sala.
// _GlossMetal e _GlossPaint: quanto mais (ou menos) brilho levam os metais e o resto.
half _SunMatte, _GlossMetal, _GlossPaint;

// A partir desta altura uma luz é um foco do teto (RoomLight). A zero, não há focos.
float _LampsFrom;
// Na câmara espelhada por baixo do chão (FloorMirror): x a 1, e em y a altura do chão que reflete.
float4 _MirrorPass;
/// Quanto se perde do que a câmara espelhada vê, por cada metro acima do chão. Vai no alfa, e é por ele que o chão sabe a que altura está o que reflete.
static const float MirrorFade = 0.5;

// Afinações da fábrica, que RoomLight dá: x, quanto se vê do clarão dos focos do teto; y e z, quanto se espalha o brilho das coisas pequenas.
float4 _MetalLook;
/// Numa coisa pequena ou curva vista de longe, cada ponto do ecrã apanha muitas inclinações ao mesmo tempo. O brilho espalha-se por
/// todas, em vez de acender um ponto branco que aparece e desaparece.
half Calm(half smoothness, float3 n) { return GeometricNormalFiltering(smoothness, n, _MetalLook.y, _MetalLook.z); }

// As do chão: x, o mínimo que se desfoca o reflexo da sala; y, a abertura do cone de luz que cada ponto devolve; z, a força do reflexo do
// que está perto; w, a pressa com que ele se desfaz com a altura. Quem não as der fica com estas.
float4 _FloorLook;
float4 FloorLook() { return _FloorLook.y > 0 ? _FloorLook : float4(0.42, 1.3, 1.4, 4); }

/// O reflexo do URP trata a sala como se estivesse infinitamente longe, e cada face plana ficava de uma só cor. Aqui
/// procura-se o sítio da parede para onde o reflexo aponta.
float3 RoomReflection(float3 r, float3 positionWS)
{
    float3 far = (lerp(_RoomMin.xyz, _RoomMax.xyz, step(0, r)) - positionWS) / (abs(r) < 1e-4 ? 1e-4 : r);
    return positionWS + r * max(0, min(far.x, min(far.y, far.z))) - _RoomProbe.xyz;
}

/// Uma luz numa superfície. shine: quanto se vê do clarão dela.
half3 Direct(BRDFData brdf, Light light, half3 n, half3 view, half shine)
{
    half3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation * saturate(dot(n, light.direction)));
    return (brdf.diffuse + brdf.specular * (shine * DirectBRDFSpecular(brdf, n, light.direction, view))) * radiance;
}

/// Os focos do teto fazem as vezes de filas de lâmpadas compridas. Com o clarão inteiro, cada um era uma mancha branca no chão e um risco
/// em cada rolo; o reflexo das lâmpadas já vem da fotografia da sala.
half Shine(uint light)
{
    #if !USE_CLUSTER_LIGHT_LOOP
    light = GetPerObjectLightIndex(light);
    #endif
    if (_LampsFrom <= 0 || _AdditionalLightsPosition[light].y <= _LampsFrom) return 1;
    #ifdef FACTORY_OWN_GLOSS
    return 1 - _SunMatte;
    #else
    return lerp(1, _MetalLook.x, _SunMatte);
    #endif
}

/// Luz do URP para uma superfície opaca: sol, luzes extra, sombras, oclusão, reflexos e nevoeiro. As contas são as do UniversalFragmentPBR.
/// seen: o reflexo verdadeiro, se o houver, e no alfa quanto dele entra em vez do da sala.
half4 Shade(Surface s, float3 n, float3 positionWS, float4 positionCS, half4 fogAndLight, half4 seen)
{
    SurfaceData d = (SurfaceData)0;
    d.albedo = s.albedo;
    d.metallic = s.metallic;
#ifdef FACTORY_OWN_GLOSS
    d.smoothness = saturate(s.smoothness);
#else
    d.smoothness = Calm(saturate(s.smoothness * (1 + lerp(_GlossPaint, _GlossMetal, saturate(s.metallic)))), n);
#endif
    d.occlusion = s.occlusion;
    d.alpha = 1;

    // O nome é o que as macros das luzes do URP procuram.
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.positionCS = positionCS;
    inputData.normalWS = n;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
    inputData.fogCoord = InitializeInputDataFog(float4(positionWS, 1), fogAndLight.x);
    inputData.vertexLighting = fogAndLight.yzw;
    inputData.bakedGI = SampleSH(n);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    inputData.shadowMask = half4(1, 1, 1, 1);
    half3 view = inputData.viewDirectionWS;

    // As miniaturas e a Oficina são fotografadas longe da sala: lá, o reflexo fica como estava.
    bool room = _RoomProbe.w > 0 && all(positionWS > _RoomMin.xyz - 1) && all(positionWS < _RoomMax.xyz + 1);
    // Perto do chão chega menos luz aos lados e às faces viradas para baixo.
    if (room) d.occlusion *= 1 - 0.45 * saturate(1 - (positionWS.y - _RoomMin.y) * 0.9) * saturate(1 - n.y);

    BRDFData brdf;
    half alpha = 1;
    InitializeBRDFData(d.albedo, d.metallic, half3(0, 0, 0), d.smoothness, alpha, brdf);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, d);

    float3 r = reflect(-view, n);
    half blur = brdf.perceptualRoughness;
#ifdef FACTORY_OWN_GLOSS
    // As lâmpadas do teto ficam sempre desfeitas numa claridade: meio nítidas, pareciam fumo nos sítios mais lisos do chão.
    blur = max(blur, FloorLook().x);
#endif
    half3 around = GlossyEnvironmentReflection(room ? half3(normalize(RoomReflection(r, positionWS))) : half3(r), blur, 1);
    around = max(0, lerp(around, seen.rgb, seen.a));
    half3 c = EnvironmentBRDF(brdf, inputData.bakedGI, around, Pow4(1 - saturate(dot(n, view)))) * ao.indirectAmbientOcclusion;
    c += Direct(brdf, GetMainLight(inputData, inputData.shadowMask, ao), n, view, 1 - _SunMatte);
#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        c += Direct(brdf, GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, ao), n, view, 1);
    }
    #endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        c += Direct(brdf, GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, ao), n, view, Shine(lightIndex));
    LIGHT_LOOP_END
#endif
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    c += inputData.vertexLighting * brdf.diffuse;
#endif
    // Um só píxel inválido, ou com o sol em cheio num metal, fazia um clarão no brilho e no reflexo do chão.
    // max tem de vir primeiro: é ele que troca o inválido por preto. 12 já é branco no ecrã.
    c = min(max(0, MixFog(c, inputData.fogCoord)), 12);
    half known = _MirrorPass.x > 0 ? exp2(-MirrorFade * max(0, positionWS.y - _MirrorPass.y)) : 1;
    return half4(c * known, known);
}

half4 Shade(Surface s, float3 n, float3 positionWS, float4 positionCS, half4 fogAndLight)
{
    return Shade(s, n, positionWS, positionCS, fogAndLight, half4(0, 0, 0, 0));
}

half4 FogAndLight(float3 positionWS, float4 positionCS, float3 normalWS)
{
    return half4(ComputeFogFactor(positionCS.z), VertexLighting(positionWS, normalWS));
}

#else

#if defined(FACTORY_SHADOW)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection;
float3 _LightPosition;
#endif

struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
    #if defined(FACTORY_STOREY)
    float under : SV_ClipDistance0;
    #endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

Varyings Vert(Attributes v)
{
    Varyings o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    float3 p = TransformObjectToWorld(v.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    #if defined(FACTORY_STOREY)
    o.under = UnderCeiling(p.y);
    #endif
    #if defined(FACTORY_SHADOW)
        #if _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 l = normalize(_LightPosition - p);
        #else
        float3 l = _LightDirection;
        #endif
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, o.normalWS, l)));
    #else
    o.positionCS = TransformWorldToHClip(p);
    #endif
    return o;
}

half4 Frag(Varyings i
    #if defined(FACTORY_STOREY) && !defined(FACTORY_SHADOW)
    , bool front : SV_IsFrontFace
    #endif
    ) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    #if defined(FACTORY_STOREY) && !defined(FACTORY_SHADOW)
    if (!front) clip(0.35 - i.under);
    #endif
    #ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(i.positionCS);
    #endif
    #if defined(FACTORY_DEPTH_NORMALS)
    float3 n = SafeNormalize(i.normalWS);
        #if defined(_GBUFFER_NORMALS_OCT)
        return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5)), 0);
        #else
        return half4(n, 0);
        #endif
    #elif defined(FACTORY_DEPTH)
    return i.positionCS.z;
    #else
        #if defined(FACTORY_HALF_SHADOW)
        clip(frac(dot(floor(i.positionCS.xy), 0.5)) - 0.25);
        #endif
    return 0;
    #endif
}
#endif
#endif
