Shader "BlockfallSkies/Cloud"
{
    Properties { _Near ("Clear distance, full distance, piece size, block size", Vector) = (60, 280, 9, 45) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/Atmos.hlsl"
            float _Flash; float4 _Near, _CloudClear; float4x4 _CloudBox[4];
            struct O { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 os : TEXCOORD1; float3 n : TEXCOORD2; };
            O V(float4 p : POSITION, float3 n : NORMAL) { O o; o.os = p.xyz; o.ws = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = n; return o; }
            half4 F(O i) : SV_Target
            {
                float3 v = i.ws - _WorldSpaceCameraPos; float dist = length(v); float3 d = v / dist;
                float3 sub = floor((i.os - i.n * .5) / _Near.z), near = TransformObjectToWorld((sub + .5) * _Near.z);
                clip(smoothstep(_Near.x, _Near.y, distance(near, _WorldSpaceCameraPos)) - Hash21(sub.xz * 1.7 + sub.y * 5.3) * .98 - .01);      // break up block by block instead of slicing through the camera
                float edge = 1.06 + .3 * Hash21(sub.zx * 2.3 + sub.y * 3.1), fade = Hash21(sub.xz * 3.7 + sub.y * 1.9) * .98 + .01;
                [unroll] for (int k = 0; k < 4; k++)      // nothing between the camera and a big ship: a ray through this piece of cloud that goes on to meet the ship's box
                {
                    float3 o0 = mul(_CloudBox[k], float4(_WorldSpaceCameraPos, 1)).xyz, dd = mul((float3x3)_CloudBox[k], near - _WorldSpaceCameraPos); dd += 1e-6;
                    float3 a0 = (-edge - o0) / dd, b0 = (edge - o0) / dd, lo = min(a0, b0), hi = max(a0, b0); float enter = max(lo.x, max(lo.y, lo.z)), leave = min(hi.x, min(hi.y, hi.z));
                    clip(fade - _CloudClear[k] * step(enter, leave) * step(1, leave));
                }
                float night = _AtParams.w, storm = step(1, _AtParams.x); float3 L = night > .5 ? _AtMoonDir : _AtSunDir;
                float3 cell = floor((i.os - i.n * min(1, _Near.w * .1)) / _Near.w); float r = Hash21(cell.xz * 1.7 + cell.y * 5.3);
                float h = saturate(i.os.y * _Near.w / 18900 * (_Near.w < 45 ? 56 : 1) + .25), ndl = saturate(dot(i.n, L) * .65 + .35), s = saturate(dot(d, L));
                float3 shade = _AtZenith * .28 + _AtHorizon * .38, lit = _AtHorizon * .55 + _AtSunCol * .42 + _AtGlow * (.18 + .7 * pow(s, 4));
                float3 c = lerp(shade, lit, saturate(ndl * lerp(.45, 1.15, h))) * (.93 + .14 * r);
                c *= lerp(1, .62, step(i.n.y, -.5)); c *= lerp(1, .55, storm); c += night * float3(.020, .030, .046) * (.35 + .9 * ndl * h + .5 * r) * lerp(1, 1.5, storm); c += _Flash * _Flash * float3(.35, .45, .6) * (.3 + .7 * r) * storm;
                float3 fog = SkyBase(normalize(float3(d.x, max(d.y, 0) * .5, d.z))) * lerp(1, .55, storm);
                return half4(lerp(c, fog, smoothstep(5000, 14500, dist)), 1);
            }
            ENDHLSL
        }
    }
}
