// Vidro das peças. A cor e a transparência vêm de _BaseColor, que o jogo anima quando a peça sai do forno em brasa.
#ifndef FACTORY_GLASS
#define FACTORY_GLASS

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float3 place : TEXCOORD1;
    float4 facing : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float3 place : TEXCOORD2;
    float4 facing : TEXCOORD3;
    half4 fogAndLight : TEXCOORD4;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

Varyings Vert(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.place = OtherBlock(v.place, unity_RendererUserValue);
    o.facing = v.facing;
    o.fogAndLight = FogAndLight(o.positionWS, o.positionCS, o.normalWS);
    return o;
}

/// Janelas (só há nas paredes do fundo e da esquerda) e luzes do pavilhão refletidas no vidro.
half Windows(float3 r)
{
    float side = atan2(r.x, r.z) * 1.1141;
    float2 pane = abs(float2(frac(side) - 0.5, r.y - 0.4));
    half w = smoothstep(0.32, 0.28, pane.x) * smoothstep(0.26, 0.22, pane.y) * smoothstep(0.012, 0.03, min(pane.x, pane.y)) * step(r.x, r.z);
    half lamp = smoothstep(0.1, 0.04, abs(frac(r.x / max(r.y, 0.2) * 1.5) - 0.5)) * smoothstep(0.75, 0.9, r.y);
    return w + lamp;
}

half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    i.normalWS *= front ? 1 : -1;
    float3 n = SafeNormalize(i.normalWS);
    PieceSample d = SamplePiece(i.place, i.facing.xyz, _Scale, _Relief, _Relief);
    n = Bumped(n, d.slope, i.positionWS, i.place);
    float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
    half facing = saturate(dot(n, view));
    half rim = pow(1 - facing, 4);

    // Quanto mais vidro a luz atravessa, mais verde e menos transparente.
    half deep = 1 - exp(-i.facing.w * _Density / max(facing, 0.3));
    half heat = saturate((_BaseColor.r - _BaseColor.b) * 1.2);
    // Em brasa é quase opaco e o lado de trás não se pode ver por cima.
    clip(front ? 1 : 0.5 - heat);
    half alpha = saturate(_BaseColor.a * lerp(0.42, 1.9, deep) + rim * 0.65 + d.near.b * 0.1 + d.near.a * 0.08);
    alpha = lerp(alpha, _BaseColor.a, heat);
    half3 tint = lerp(_BaseColor.rgb * lerp(0.75, 1, heat), _EdgeColor.rgb, saturate(max(deep * 1.5, rim)) * (1 - heat));

    Surface s;
    s.albedo = tint * alpha;
    s.metallic = 0;
    s.smoothness = _Smoothness;
    s.occlusion = 1;
    half4 c = Shade(s, n, i.positionWS, i.positionCS, i.fogAndLight);
    half shine = Windows(reflect(-view, normalize(i.normalWS + (n - i.normalWS) * 0.5))) * (0.1 + 0.9 * rim) * _Shine * (1 - heat);
    // Numa face plana cabia só um bocado de janela e ficava toda branca: só se veem bem nas curvas.
    shine *= front * saturate(0.12 + 0.35 * length(fwidth(i.normalWS)) / max(length(fwidth(i.positionWS)), 1e-6));
    c.rgb += shine;
    alpha = saturate(alpha + shine * 0.5);
    c.rgb += _BaseColor.rgb * _BaseColor.rgb * heat * (0.5 + 0.7 * facing);
    return half4(c.rgb, alpha);
}
#endif
