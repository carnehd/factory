// Textura de pormenor das peças de ferro, areia e vidro, projetada pelos três lados do bloco de onde saíram.
// A malha traz em TEXCOORD1 o sítio no bloco e em TEXCOORD2 para onde a face está virada (w = espessura do vidro),
// por isso a textura não escorrega, não tem costuras e continua certa depois de um corte.
#ifndef FACTORY_PIECE
#define FACTORY_PIECE

TEXTURE2D(_Detail); SAMPLER(sampler_Detail);

struct PieceSample
{
    half4 near, far;    // RG = relevo, B = manchas, A = riscos
    float3 slope;       // inclinação da superfície, nos eixos do bloco
};

void AddSide(inout PieceSample s, float w, float2 uv, float2 dx, float2 dy, float3 u, float3 v, half relief, half broad)
{
    UNITY_BRANCH
    if (w > 0.02)
    {
        half4 near = SAMPLE_TEXTURE2D_GRAD(_Detail, sampler_Detail, uv, dx, dy);
        half4 far = SAMPLE_TEXTURE2D_GRAD(_Detail, sampler_Detail, uv * 0.23 + 0.37, dx * 0.23, dy * 0.23);
        s.near += near * w;
        s.far += far * w;
        float2 k = ((near.rg * 2 - 1) * relief + (far.rg * 2 - 1) * broad) * w;
        s.slope += u * k.x + v * k.y;
    }
}

/// Os riscos da ferramenta correm na horizontal, por isso dão a volta às peças torneadas.
PieceSample SamplePiece(float3 place, float3 facing, float scale, half relief, half broad)
{
    PieceSample s = (PieceSample)0;
    // Quase sem mistura, e nunca um empate: dois sentidos de riscos na mesma face pareciam tecido.
    float3 w = pow(abs(facing) * float3(1, 1.08, 0.93) + 1e-3, 32);
    w /= w.x + w.y + w.z;
    w = saturate(w - 0.02) + 1e-5;
    w /= w.x + w.y + w.z;
    float3 p = place * scale, dx = ddx(p), dy = ddy(p);
    AddSide(s, w.x, p.zy, dx.zy, dy.zy, float3(0, 0, 1), float3(0, 1, 0), relief, broad);
    AddSide(s, w.y, p.xz + float2(0.31, 0), dx.xz, dy.xz, float3(1, 0, 0), float3(0, 0, 1), relief, broad);
    AddSide(s, w.z, p.xy + float2(0.67, 0), dx.xy, dy.xy, float3(1, 0, 0), float3(0, 1, 0), relief, broad);
    return s;
}

/// Passa a inclinação dos eixos do bloco para o mundo, com os píxeis vizinhos (Mikkelsen).
float3 Bumped(float3 n, float3 slope, float3 positionWS, float3 place)
{
    float3 wx = ddx(positionWS), wy = ddy(positionWS), px = ddx(place), py = ddy(place);
    float3 r1 = cross(wy, n), r2 = cross(n, wx);
    float det = dot(wx, r1), size = sqrt(dot(wx, wx) / max(dot(px, px), 1e-14));
    float3 push = (r1 * dot(slope, px) + r2 * dot(slope, py)) * size * sign(det) / max(abs(det), 1e-14);
    return normalize(n + push);
}

/// Cada peça mostra outro bocado da textura quando o jogo lhe dá um número.
float3 OtherBlock(float3 place, uint piece)
{
    return place + frac((piece % 1024) * float3(0.618, 0.414, 0.732)) * 4;
}
#endif
