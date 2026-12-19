#ifndef FACTORY_WOOD_GRAIN
#define FACTORY_WOOD_GRAIN

float Hash(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

/// Ruído suave de 0 a 1. São oito Hash, um por canto, com as contas comuns feitas só uma vez.
float Noise(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    float2 x = frac(float2(i.x, i.x + 1) * 0.1031), y = frac(float2(i.y, i.y + 1) * 0.1031), z = frac(float2(i.z, i.z + 1) * 0.1031);
    float4 xs = x.xyxy, zs = z.xxyy, both = 2 * xs * zs + 31.32 * (xs + zs);
    float4 low = both + y.x * (y.x + 31.32), high = both + y.y * (y.y + 31.32);
    float4 v = lerp(frac((xs + y.x + 2 * low) * (zs + low)), frac((xs + y.y + 2 * high) * (zs + high)), f.y);
    v.xy = lerp(v.xy, v.zw, f.z);
    return lerp(v.x, v.y, f.x);
}

float Noise(float x, float row)
{
    float i = floor(x), f = frac(x);
    return lerp(Hash(float3(i, row, 7)), Hash(float3(i + 1, row, 7)), f * f * (3 - 2 * f));
}

/// Outro sítio do tronco para cada número. O zero fica onde está.
float3 OtherPlank(float3 p, uint id)
{
    float s = id % 1024;
    float3 o = float3(Hash(float3(s, 1, 3)) - 0.3, Hash(float3(s, 5, 2)) - 0.5, floor(Hash(float3(s, 8, 4)) * 40) * 1.4 + 0.5);
    // De 1024 para cima é um tronco inteiro: muda de sítio ao comprido, mas a medula continua ao centro.
    return p + (s > 0 ? o * (id < 1024 ? float3(0.5, 0.9, 1) : float3(0, 0, 1)) : 0);
}

half3 PlankTone(uint id)
{
    float s = id % 1024;
    half a = Hash(float3(s, 11, 6)) - 0.5, b = Hash(float3(s, 14, 9)) - 0.5;
    return s > 0 ? 1 + 0.2 * a + half3(0.03, 0, -0.07) * b : 1;
}

struct WoodSample
{
    half3 color;
    half late, fibre, pore, blotch;
    half height;
};

/// p: posição no tronco, com cerca de 10 anéis por unidade. end: 0 = face ao longo do veio, 1 = topo.
WoodSample SampleWood(float3 p, half end, half rough, half3 earlyColor, half3 lateColor)
{
    WoodSample o;
    float3 px = fwidth(p);

    // O tronco não é direito nem redondo.
    float2 q = p.xy + (float2(Noise(p.z * 0.6, 1), Noise(p.z * 0.6, 2)) - 0.5) * 0.3;
    float big = Noise(float3(p.xy * 1.6, p.z * 0.5)) - 0.5;
    float mid = Noise(float3(p.xy * 5, p.z * 1.1) + 17) - 0.5;
    float r = length(q) + big * 0.2 + mid * 0.035;

    // Nó: um ramo que nasce na medula e obriga os anéis a desviarem-se.
    const float every = 1.4;
    float cell = floor(p.z / every);
    float angle = (Hash(float3(cell, 3, 8)) - 0.5) * 2.2, size = Hash(float3(cell, 9, 1));
    float2 dir = float2(cos(angle), sin(angle));
    float along = dot(q, dir);
    float2 off = float2(dot(q, float2(-dir.y, dir.x)), p.z - (cell + 0.3 + 0.4 * Hash(float3(cell, 6, 5))) * every - along * 0.06);
    off.y *= 0.8;
    float radius = 0.03 + 0.05 * size;
    float k = length(off) / radius + (mid - 0.2) * 0.6;
    bool branch = along > 0 && size > 0.25;
    k = branch ? max(k, 0) : 50;
    r += radius * 1.25 * exp(-k * k * 0.16) * saturate(along * 4);

    // Anéis: claros na primavera, a escurecer até uma aresta nítida no outono.
    float t = r * 9 + (Noise(r * 3.1, 4) - 0.5) * 3;
    float w = fwidth(t), id = floor(t), f = t - id;
    float late = smoothstep(0.25, 0.9, f) * (1 - smoothstep(1 - clamp(w, 0.07, 0.5), 1, f));
    late *= 0.45 + 0.55 * Hash(float3(id, 2, 2));
    late = lerp(0.27, late, saturate(1.5 - 1.4 * w));

    // Manchas largas ao longo do veio: é o que se vê de longe.
    float streak = Noise(float3(p.xy * 7, p.z * 0.45) + 31);
    float band = Noise(r * 2.3, 6);

    // Fibras e poros, só enquanto houver píxeis para eles: com a câmara longe nem se calculam.
    float wide = max(px.x, px.y);
    half seeFine = saturate(1.6 - wide * 80), seePore = saturate(1.6 - wide * 124), seeFiner = saturate(1.6 - wide * 195);
    half fibre = 0.5, pore = 0;
    UNITY_BRANCH if (seeFine > 0) fibre += (Noise(float3(p.xy * 62, p.z * 2.2)) - 0.5) * 0.6 * seeFine;
    UNITY_BRANCH if (seePore > 0) pore = smoothstep(0.7, 0.84, Noise(float3(p.xy * 95, p.z * 4.5) + 71)) * seePore * (0.35 + 0.65 * late);
    UNITY_BRANCH if (seeFiner > 0) fibre += (Noise(float3(p.xy * 150, p.z * 5) + 5) - 0.5) * 0.4 * seeFiner;

    // Topo: raios finos a partir da medula e, na madeira em bruto, algumas fendas de secagem.
    half rays = 0, crack = 0;
    UNITY_BRANCH if (end > 0.02 && wide < 0.027)
    {
        float far = length(q);
        float2 ray = q / max(far, 1e-3);
        rays = (Noise(float3(ray * 55, r * 2)) - 0.5) * saturate(1.5 - wide * 55);
        half seeCrack = end * end * rough * saturate(1.3 - wide * 60) * smoothstep(0.06, 0.2, far);
        if (seeCrack > 0)
        {
            float at = abs(Noise(float3(ray * 4.5, 3)) - 0.5) * far * 0.16;
            crack = (1 - smoothstep(0.3, 1, at / max(0.0035, wide))) * smoothstep(0.5, 0.75, Noise(float3(ray * 3, r * 2.2) + 9)) * seeCrack;
        }
    }

    half3 c = lerp(earlyColor, lateColor, late * 0.85);
    c *= 1 + (streak - 0.5) * 0.42 + (band - 0.5) * 0.34;
    c = lerp(c, c * half3(1.06, 0.93, 0.78), saturate(band * 1.4 - 0.5));
    c *= 1 + (fibre - 0.5) * 0.5;
    c *= 1 - 0.42 * pore;
    c = lerp(c, c * half3(0.8, 0.73, 0.64) * (1 + rays * 0.32), end);

    // Cor do nó: miolo avermelhado com anéis próprios e casca escura à volta.
    half inKnot = 1 - smoothstep(0.85, 1.1, k);
    half bark = (1 - smoothstep(0.0, 0.32, abs(k - 1)));
    half3 knot = lateColor * lerp(0.95, 0.55, smoothstep(0.2, 0.8, frac(k * 2.6)) * saturate(1.4 - fwidth(k) * 2.6));
    c = lerp(c, knot, inKnot * 0.85);
    c *= 1 - 0.5 * bark;

    // Marcas da serra, atravessadas ao veio.
    float saw = p.z * 26 + dot(p.xy, p.xy) * 3 + big * 2;
    half marks = rough * (1 - end) * saturate(1.4 - fwidth(saw) * 2.2);
    UNITY_BRANCH if (marks > 0) marks *= (sin(saw * TWO_PI) * 0.5 + 0.5) * smoothstep(0.35, 0.8, Noise(float3(p.xy * 3, p.z * 2) + 50));
    c *= 1 - 0.06 * marks;
    c *= 1 - 0.7 * crack;

    o.color = c;
    o.late = late;
    o.fibre = fibre;
    o.pore = saturate(pore + crack);
    o.blotch = streak;
    // No topo as fibras estão de ponta e a superfície fica quase lisa.
    o.height = late * 0.35 + ((fibre - 0.5) * 0.5 - pore * 0.2) * (1 - 0.8 * end) - crack * 0.5 - bark * 0.35;
    return o;
}

#endif
