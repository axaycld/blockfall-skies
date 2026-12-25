Shader "BlockfallSkies/Fx"
{
    // _Shape: 0 puff, 1 soft round glow, 2 streak or trail, 3 energy column, 4 exhaust flame, 5 fading side beam, 6 fire, 7 shock ring, 8 solid block
    // Particles pass their age and a random number in uv.zw, so every puff is different and burns away over its life
    Properties
    {
        [HDR] _Color("Colour", Color) = (1,1,1,1)
        _Shape("Shape", Float) = 0
        _Lit("Lit by sky", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst("Dst blend", Float) = 10
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha [_Dst] ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Include/Atmos.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color; float _Shape, _Lit, _Dst;
            CBUFFER_END
            struct A { float4 p : POSITION; float4 c : COLOR; float4 uv : TEXCOORD0; float3 n : NORMAL; };
            struct O { float4 cs : SV_POSITION; float4 c : COLOR; float4 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; };
            O V(A v) { O o;
                // Every exhaust flame licks and pulses by itself, whoever flies the aircraft: longer and shorter, with swells running back
                if (_Shape > 3.5 && _Shape < 4.5) { float t = _Time.y; v.p.z *= .92 + .10 * sin(t * 17) + .07 * sin(t * 29.3 + 1.7); v.p.xy *= 1 + .13 * sin(t * 24 - v.uv.y * 9); }
                o.ws = TransformObjectToWorld(v.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.c = v.c; o.uv = v.uv; o.n = TransformObjectToWorldNormal(v.n); return o; }
            half4 F(O i) : SV_Target
            {
                float4 c = i.c * _Color; float2 q = i.uv * 2 - 1; float r = length(q), a;
                float soft = saturate((LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.cs)), _ZBufferParams) - i.cs.w) / 6);
                if (_Shape < .5 || (_Shape > 5.5 && _Shape < 6.5))
                {
                    // Cloud of blocks: noise and shape are sampled on a coarse grid, then eaten away with age
                    float grid = 15; float2 g = (floor(i.uv.xy * grid) + .5) / grid, b = g * 2 - 1; float age = i.uv.z, rnd = i.uv.w * 61; float rr = length(b);
                    float n = Fbm2(g * 3.3 + rnd + float2(0, -age * 1.1), 3) * 1.15, mask = saturate((1 - rr) * 1.9 - (1 - n) * 1.25);
                    if (_Shape < .5)
                    {
                        a = smoothstep(age * .5, age * .5 + .2, mask);
                        float3 nv = float3(b, sqrt(saturate(1 - rr * rr))) + (Hash21(floor(i.uv.xy * grid) + rnd) - .5) * .5; float3 L = _AtParams.w > .5 ? _AtMoonDir : _AtSunDir;
                        float l = dot(normalize(nv), mul((float3x3)UNITY_MATRIX_V, L)) * .5 + .5; c.rgb *= .45 + 1.5 * l * l * (.5 + .8 * n);
                    }
                    else
                    {
                        float heat = floor(saturate(mask * 1.9 * (1.08 - age)) * 6 + .3) / 6; a = step(.12, heat);
                        c.rgb = _Color.rgb * (heat > .8 ? float3(1, .86, .52) * 1.7 : heat > .6 ? float3(1, .56, .14) * 1.25 : heat > .4 ? float3(1, .28, .04) * .85 : float3(.55, .08, .015) * .5) * (.85 + .3 * Hash21(floor(i.uv.xy * grid) + rnd));
                    }
                }
                else if (_Shape < 1.5) { float2 b = (floor(i.uv.xy * 24) + .5) / 12 - 1; a = saturate(1 - length(b)); a = a * a * a + .6 * pow(a, 9); }
                else if (_Shape < 2.5) { a = saturate(1 - abs(q.y)); a *= a; }
                else if (_Shape > 7.5) a = 1;
                else if (_Shape > 6.5) { float2 b = (floor(i.uv.xy * 44) + .5) / 22 - 1; float br = length(b); a = smoothstep(.84, .95, br) * step(br, .97) * .6; }
                else
                {
                    float3 v = normalize(_WorldSpaceCameraPos - i.ws); float e = abs(dot(normalize(i.n), v));
                    if (_Shape < 3.5) { float n = Fbm2(float2(i.uv.x * 9, i.uv.y * 14 - _Time.y * 1.6), 3); a = pow(e, 2.6) * (.45 + .9 * n) * smoothstep(0, .05, i.uv.y) * smoothstep(1, .95, i.uv.y);
                        float2 sc = float2(i.uv.x * 14, i.uv.y * 70 + _Time.y * (1.5 + .2)); float2 si = floor(sc), sf = abs(frac(sc) - .5); float sp = step(.90, Hash21(si + 3)) * step(max(sf.x, sf.y), .10 + .16 * Hash21(si + 9)); a += sp * e * 1.2; c.rgb *= 1 + 2.5 * sp; }
                    else if (_Shape > 4.5) a = pow(e, 2) * pow(saturate(i.uv.y), 1.6) * .9;
                    else { float k = floor(i.uv.y * 6), fl = Hash21(float2(k * 7.3 + 1, floor(_Time.y * 7))); c.rgb = lerp(c.rgb, max(c.r, max(c.g, c.b)) * float3(1, .82, .5), saturate(.6 - k * .3)) * (.8 + .18 * fl) * (1 - k * .1); a = .62 - k * .07; soft = 1; }
                }
                if (_Lit > .5) c.rgb *= _AtHorizon * .9 + _AtZenith * .5 + _AtSunCol * .55 * saturate(_AtSunDir.y * 4 + .25) + .015 + (_Shape < .5 ? float3(.20, .24, .33) * _AtParams.w : 0);
                float fogKeep = exp(-pow(distance(i.ws, _WorldSpaceCameraPos) * _AtParams.z * .8, 1.35));
                if (_Dst > 5) c.rgb = AtmosFog(c.rgb, i.ws); else c.rgb *= fogKeep;
                return half4(c.rgb, saturate(a * c.a * soft));
            }
            ENDHLSL
        }
    }
}
