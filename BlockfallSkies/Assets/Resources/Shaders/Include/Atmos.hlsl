#ifndef BFS_ATMOS
#define BFS_ATMOS
// Sky, aerial perspective and helper noise shared by every world shader. Set by Atmosphere.cs.
float3 _AtSunDir, _AtSunCol, _AtZenith, _AtHorizon, _AtGlow, _AtMoonDir;
float4 _AtParams;                 // x cloud cover, y stars, z fog density, w night amount
float4 _CitadelPos[6], _CitadelCol[6];
float _Blackout;

float Hash21(float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 7.31); }
float Noise2(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + 1), f.x), f.y);
}
float Fbm2(float2 p, int oct)
{
    float a = .5, s = 0;
    for (int k = 0; k < oct; k++) { s += a * Noise2(p); p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p) + 17.1; a *= .5; }
    return s;
}
float3 SkyBase(float3 d)
{
    float h = saturate(d.y);
    float3 c = lerp(_AtHorizon, _AtZenith, pow(h, .42));
    float s = saturate(dot(d, _AtSunDir));
    c += _AtGlow * (pow(s, 5) * .55 + pow(s, 40) * .8) * (1 - .75 * h);
    return c;
}
float3 SkyColor(float3 d, int oct)
{
    float3 c = SkyBase(d);
    float s = saturate(dot(d, _AtSunDir));
    if (d.y > .015)
    {
        float2 p = d.xz / (d.y + .12); p = (floor(p * 11) + .5) / 11;      // blocky, to match the voxel clouds overhead
        float n = Fbm2(p * 1.35 + _Time.y * .004, oct) + .28 * Fbm2(p * 5.1 - _Time.y * .006, max(oct - 2, 1));
        float cover = smoothstep(1.02 - _AtParams.x * .62, 1.18 - _AtParams.x * .38, n + .18);
        float lit = saturate(1.25 - n);
        float3 cc = lerp(_AtHorizon * .6 + _AtZenith * .35, _AtHorizon * 1.05 + _AtSunCol * (.1 + .3 * s * s) + _AtGlow * .5 * pow(s, 3), lit);
        c = lerp(c, cc, cover * smoothstep(.015, .16, d.y) * .9);
        float m = saturate(dot(d, _AtMoonDir));
        c += (1 - cover * .85) * _AtParams.w * (pow(m, 260) * .10 + pow(m, 24) * .02);
    }
    return c;
}
float3 AtmosFog(float3 col, float3 ws)
{
    float3 v = ws - _WorldSpaceCameraPos;
    float dist = length(v);
    float low = exp(-max(0, (_WorldSpaceCameraPos.y + ws.y) * .5) / 1400.0);
    float f = 1 - exp(-pow(dist * _AtParams.z * (.35 + .65 * low), 1.35));
    float3 d = v / max(dist, .01);
    d.y = max(d.y, 0) * .3;
    return lerp(col, SkyBase(normalize(d)), saturate(f));
}
float3 CitadelGlow(float3 ws, float3 n)
{
    float3 s = 0;
    for (int k = 0; k < 6; k++)
    {
        float3 v = float3(_CitadelPos[k].x, clamp(ws.y, 0, _CitadelPos[k].y), _CitadelPos[k].z) - ws;
        float d2 = dot(v, v), r = max(_CitadelPos[k].w, 1);
        s += _CitadelCol[k].rgb * saturate(dot(n, v / sqrt(d2 + 1)) * .6 + .4) * exp(-sqrt(d2) / r);
    }
    return s * _AtParams.w;
}
#endif
