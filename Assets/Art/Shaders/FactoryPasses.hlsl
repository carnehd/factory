// Passagens comuns aos shaders da fábrica. Quem inclui já declarou o seu UnityPerMaterial
// e escolhe a passagem com FACTORY_FORWARD, FACTORY_SHADOW, FACTORY_DEPTH ou FACTORY_DEPTH_NORMALS.
#ifndef FACTORY_PASSES
#define FACTORY_PASSES

#if defined(FACTORY_FORWARD)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct Surface
{
    half3 albedo;
    half metallic, smoothness, occlusion;
};

/// Luz do URP para uma superfície opaca: sol, luzes extra, sombras, oclusão, reflexos e nevoeiro.
half4 Shade(Surface s, float3 n, float3 positionWS, float4 positionCS, half4 fogAndLight)
{
    SurfaceData d = (SurfaceData)0;
    d.albedo = s.albedo;
    d.metallic = s.metallic;
    d.smoothness = saturate(s.smoothness);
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

    half4 c = UniversalFragmentPBR(i, d);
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
struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

Varyings Vert(Attributes v)
{
    Varyings o;
    UNITY_SETUP_INSTANCE_ID(v);
    float3 p = TransformObjectToWorld(v.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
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

half4 Frag(Varyings i) : SV_Target
{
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
