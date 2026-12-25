// Opening animation: ink drops that flow together into the studio logo, then flood the screen.
Shader "BlockfallSkies/Ink"
{
    Properties { _MainTex("Unused", 2D) = "white" {} _Logo("Distance field", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off ZTest Always Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Logo); SAMPLER(sampler_Logo);
            float4 _Blob[32]; float _Count, _Clock, _Goo, _Morph, _Wobble, _Ripple, _Flood, _Paper, _Alpha, _Aspect;
            struct O { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            O V(float4 p : POSITION, float2 uv : TEXCOORD0) { O o; o.cs = TransformObjectToHClip(p.xyz); o.uv = uv; return o; }
            float Smin(float a, float b, float k) { float h = saturate(.5 + .5 * (b - a) / k); return lerp(b, a, h) - k * h * (1 - h); }
            half4 F(O i) : SV_Target
            {
                // Logo space: 1.6 wide and 1 high, y down, with the lettering in the middle
                float2 p = float2((i.uv.x - .5) * _Aspect, .5 - i.uv.y) * 1.42 + float2(.8, .5);
                float wob = sin(p.x * 21 + _Clock * 5.1) * sin(p.y * 17 - _Clock * 4.3) + .6 * sin(p.x * 9 - p.y * 13 + _Clock * 3.7);
                float2 q = p + _Wobble * .012 * float2(sin(p.y * 19 + _Clock * 7), cos(p.x * 15 - _Clock * 6));
                float s = p.x - _Ripple; q.y += .035 * exp(-s * s * 26) * sin(s * 15);          // a swell that runs through the finished words

                float drops = 9; for (int n = 0; n < (int)_Count; n++) { float2 d = p - _Blob[n].xy; float st = _Blob[n].w; d *= float2(1 + st, 1 / (1 + st)); drops = Smin(drops, length(d) - _Blob[n].z, _Goo); }
                drops += wob * .006 * _Wobble;

                float2 inside = clamp(q, float2(.002, .002), float2(1.598, .998)); float logo = (SAMPLE_TEXTURE2D_LOD(_Logo, sampler_Logo, float2(inside.x / 1.6, inside.y), 0).r - .5) * .8 + length(q - inside);
                float m = saturate(_Morph * 1.9 - p.x * .42 - p.y * .22); m = m * m * (3 - 2 * m);
                float dist = lerp(drops, logo, m) - .016 * sin(m * 3.14159);
                dist -= _Flood * (1 + .16 * sin(p.x * 8 + _Clock * 3) * sin(p.y * 7 - _Clock * 2)); float ink = saturate(.5 - dist / max(fwidth(dist), 1e-5));
                float3 col = lerp(float3(.93, .93, .93) * _Paper, float3(.0015, .0015, .0018), ink); return half4(col, _Alpha);
            }
            ENDHLSL
        }
    }
}
