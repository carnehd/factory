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

/// O reflexo do URP trata a sala como se estivesse infinitamente longe, e cada face plana ficava de uma só cor. Aqui
/// procura-se o sítio da parede para onde o reflexo aponta.
float3 RoomReflection(float3 r, float3 positionWS)
{
    float3 far = (lerp(_RoomMin.xyz, _RoomMax.xyz, step(0, r)) - positionWS) / (abs(r) < 1e-4 ? 1e-4 : r);
    return positionWS + r * max(0, min(far.x, min(far.y, far.z))) - _RoomProbe.xyz;
}

/// Luz do URP para uma superfície opaca: sol, luzes extra, sombras, oclusão, reflexos e nevoeiro.
half4 Shade(Surface s, float3 n, float3 positionWS, float4 positionCS, half4 fogAndLight)
{
    SurfaceData d = (SurfaceData)0;
    d.albedo = s.albedo;
    d.metallic = s.metallic;
#ifdef FACTORY_OWN_GLOSS
    d.smoothness = saturate(s.smoothness);
#else
    d.smoothness = saturate(s.smoothness * (1 + lerp(_GlossPaint, _GlossMetal, saturate(s.metallic))));
#endif
    d.occlusion = s.occlusion;
    d.alpha = 1;

    InputData i = (InputData)0;
    i.positionWS = positionWS;
    i.positionCS = positionCS;
    i.normalWS = n;
    i.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    i.shadowCoord = TransformWorldToShadowCoord(positionWS);
    i.fogCoord = InitializeInputDataFog(float4(positionWS, 1), fogAndLight.x);
    i.vertexLighting = fogAndLight.yzw;
    i.bakedGI = SampleSH(n);
    i.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    i.shadowMask = half4(1, 1, 1, 1);

    // As miniaturas e a Oficina são fotografadas longe da sala: lá, o reflexo fica como estava.
    bool room = _RoomProbe.w > 0 && all(positionWS > _RoomMin.xyz - 1) && all(positionWS < _RoomMax.xyz + 1);
    // Perto do chão chega menos luz aos lados e às faces viradas para baixo.
    if (room) d.occlusion *= 1 - 0.45 * saturate(1 - (positionWS.y - _RoomMin.y) * 0.9) * saturate(1 - n.y);

    half4 c = UniversalFragmentPBR(i, d);
    if (_SunMatte > 0)
    {
        BRDFData lit;
        half whole = 1;
        InitializeBRDFData(d.albedo, d.metallic, half3(0, 0, 0), d.smoothness, whole, lit);
        Light sun = GetMainLight(i, i.shadowMask, CreateAmbientOcclusionFactor(i, d));
        half3 radiance = sun.color * (sun.distanceAttenuation * sun.shadowAttenuation * saturate(dot(n, sun.direction)));
        c.rgb = max(0, c.rgb - _SunMatte * lit.specular * DirectBRDFSpecular(lit, n, sun.direction, i.viewDirectionWS) * radiance);
    }
    if (room)
    {
        BRDFData brdf;
        half alpha = 1;
        InitializeBRDFData(d.albedo, d.metallic, half3(0, 0, 0), d.smoothness, alpha, brdf);
        float3 r = reflect(-i.viewDirectionWS, n);
        half grazing = Pow4(1 - saturate(dot(n, i.viewDirectionWS)));
        half3 change = GlossyEnvironmentReflection(half3(normalize(RoomReflection(r, positionWS))), brdf.perceptualRoughness, 1) - GlossyEnvironmentReflection(half3(r), brdf.perceptualRoughness, 1);
        c.rgb += change * EnvironmentBRDFSpecular(brdf, grazing) * CreateAmbientOcclusionFactor(i, d).indirectAmbientOcclusion;
    }
    // Um só píxel inválido, ou com o sol em cheio num metal, fazia um clarão no brilho e no reflexo do chão.
    // max tem de vir primeiro: é ele que troca o inválido por preto. 12 já é branco no ecrã.
    return half4(min(max(0, MixFog(c.rgb, i.fogCoord)), 12), 1);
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
