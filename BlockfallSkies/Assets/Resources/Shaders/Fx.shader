Shader "BlockfallSkies/Fx"
{
    // _Shape: 0 puff, 1 soft round glow, 2 streak or trail, 3 energy column, 4 exhaust flame, 5 fading side beam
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
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float3 n : NORMAL; };
            struct O { float4 cs : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; };
            O V(A v) { O o; o.ws = TransformObjectToWorld(v.p.xyz); o.cs = TransformWorldToHClip(o.ws); o.c = v.c; o.uv = v.uv; o.n = TransformObjectToWorldNormal(v.n); return o; }
            half4 F(O i) : SV_Target
            {
                float4 c = i.c * _Color; float2 q = i.uv * 2 - 1; float r = length(q), a;
                float soft = saturate((LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.cs)), _ZBufferParams) - i.cs.w) / 6);
                if (_Shape < .5) { float n = Fbm2(i.uv * 3.1 + floor(i.c.a * 0) + 3, 4); a = saturate((1 - r) * 1.9 - (1 - n) * .95); a = smoothstep(0, .55, a); c.rgb *= .62 + .6 * saturate(n + q.y * .25); }
                else if (_Shape < 1.5) { a = saturate(1 - r); a = a * a * a + .6 * pow(a, 9); }
                else if (_Shape < 2.5) { a = saturate(1 - abs(q.y)); a *= a; }
                else
                {
                    float3 v = normalize(_WorldSpaceCameraPos - i.ws); float e = abs(dot(normalize(i.n), v));
                    if (_Shape < 3.5) { float n = Fbm2(float2(i.uv.x * 9, i.uv.y * 14 - _Time.y * 1.6), 3); a = pow(e, 2.6) * (.45 + .9 * n) * smoothstep(0, .05, i.uv.y) * smoothstep(1, .95, i.uv.y);
                        float2 sc = float2(i.uv.x * 14, i.uv.y * 70 + _Time.y * (1.5 + .2)); float2 si = floor(sc), sf = abs(frac(sc) - .5); float sp = step(.90, Hash21(si + 3)) * step(max(sf.x, sf.y), .10 + .16 * Hash21(si + 9)); a += sp * e * 1.2; c.rgb *= 1 + 2.5 * sp; }
                    else if (_Shape > 4.5) a = pow(e, 2) * pow(saturate(i.uv.y), 1.6) * .9;
                    else { float sh = .75 + .35 * sin(i.uv.y * 34 - _Time.y * 50); a = pow(e, 1.4) * pow(1 - i.uv.y, 1.6) * sh; soft = 1; }
                }
                if (_Lit > .5) c.rgb *= _AtHorizon * .9 + _AtZenith * .5 + _AtSunCol * .55 * saturate(_AtSunDir.y * 4 + .25) + .015;
                float fogKeep = exp(-pow(distance(i.ws, _WorldSpaceCameraPos) * _AtParams.z * .8, 1.35));
                if (_Dst > 5) c.rgb = AtmosFog(c.rgb, i.ws); else c.rgb *= fogKeep;
                return half4(c.rgb, saturate(a * c.a * soft));
            }
            ENDHLSL
        }
    }
}
