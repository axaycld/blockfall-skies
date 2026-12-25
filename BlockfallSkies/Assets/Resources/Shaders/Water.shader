Shader "BlockfallSkies/Water"
{
    SubShader
    {
        Tags { "Queue"="Transparent-100" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite On
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Include/Atmos.hlsl"
            struct O { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            O V(float4 p : POSITION) { O o; o.ws = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.ws); return o; }
            float2 Slope(float2 p, float e) { float h = Noise2(p); return float2(Noise2(p + float2(e, 0)) - h, Noise2(p + float2(0, e)) - h) / e; }
            half4 F(O i) : SV_Target
            {
                float3 V = _WorldSpaceCameraPos - i.ws; float dist = length(V); V /= dist;
                float t = _Time.y; float2 p = i.ws.xz;
                float2 g = Slope(p * .012 + t * .05, .1) * .16 * saturate(3000 / dist)
                         + Slope(p * .055 - t * float2(.12, .07), .1) * .20 * saturate(900 / dist)
                         + Slope(p * .23 + t * float2(.25, .31), .1) * .17 * saturate(260 / dist)
                         + Slope(p * 1.1 - t * .6, .1) * .10 * saturate(50 / dist);
                float gust = .55 + .7 * Fbm2(p * .0016 + t * .004, 3);
                float3 N = normalize(float3(-g.x * gust, 1, -g.y * gust));
                float3 R = reflect(-V, N); R.y = abs(R.y);
                float3 refl = SkyColor(normalize(R + float3(0, .02, 0)), 3);
                // short screen-space march so the skyline and its lights show in the bay
                float3 Rf = normalize(float3(R.x, max(R.y, .012), R.z)); float stepLen = 26 + dist * .035; float3 q = i.ws;
                [loop] for (int k = 0; k < 14; k++)
                {
                    q += Rf * stepLen; stepLen *= 1.32;
                    float4 c = TransformWorldToHClip(q); if (c.w <= 0) break;
                    float2 uv = c.xy / c.w * .5 + .5;
                    #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1 - uv.y;
                    #endif
                    if (any(uv < 0) || any(uv > 1)) break;
                    float z = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    if (z < c.w && z > c.w - stepLen * 1.9) { float2 e = saturate(min(uv, 1 - uv) * 9); refl = lerp(refl, SampleSceneColor(uv), e.x * e.y * .85); break; }
                }
                float F0 = .02 + .98 * pow(1 - saturate(dot(N, V)), 5); F0 = lerp(F0, min(F0, .55), saturate(dist / 4000));
                float3 sun = lerp(_AtSunDir, _AtMoonDir, step(.5, _AtParams.w));
                float3 H = normalize(V + sun); float gl = saturate(200 / dist);
                float spec = pow(saturate(dot(N, H)), lerp(180, 900, gl)) * lerp(2.5, 9, gl);
                float3 amb = (_AtZenith + _AtHorizon) * .5;
                float3 deep = float3(.012, .045, .06) * (amb * 2.2 + _AtSunCol * .25 * saturate(_AtSunDir.y * 3));
                float2 suv = GetNormalizedScreenSpaceUV(i.cs);
                float depth = max(0, LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams) - i.cs.w);
                float3 shallow = float3(.05, .17, .16) * (amb * 2 + _AtSunCol * .4 * saturate(_AtSunDir.y * 2));
                float3 body = lerp(shallow, deep, saturate(depth / 45));
                float3 col = lerp(body, refl, F0) + _AtSunCol * spec * (_AtParams.w > .5 ? .12 : 1);
                [loop] for (int c2 = 0; c2 < 6; c2++)
                {
                    float3 L = normalize(float3(_CitadelPos[c2].x, 160, _CitadelPos[c2].z) - i.ws); float3 h2 = normalize(V + L);
                    col += _CitadelCol[c2].rgb * pow(saturate(dot(N, h2)), 220) * .8 * _AtParams.w;
                }
                float foam = smoothstep(5, 0, depth) * smoothstep(.35, .7, Fbm2(p * .22 + t * .12, 3) + .18 * sin(depth * 2.2 - t * 1.4));
                foam += smoothstep(.80, .9, Noise2(p * .05 + t * .05) * (.55 + .6 * Noise2(p * .4 - t * .1))) * .35 * saturate(600 / dist);
                col = lerp(col, (amb + _AtSunCol * .5 * saturate(_AtSunDir.y * 2)) * .8, saturate(foam) * .7);
                return half4(AtmosFog(col, i.ws), saturate(depth / 5 + .35 * F0 + foam));
            }
            ENDHLSL
        }
    }
}
