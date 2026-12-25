Shader "BlockfallSkies/Water"
{
    // The sea is a field of square columns that rise and fall in steps. Each column has one colour, one reflection and one glint.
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
            #define CELL 3.0
            struct O { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            O V(float4 p : POSITION) { O o; o.ws = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.ws); return o; }

            // Swell at a column centre, 0 to 1, in four flat steps
            float Swell(float2 p)
            {
                float t = _Time.y; float h = Noise2(p * .011 + t * .06) * .5 + Noise2(p * .045 - t * float2(.16, .10)) * .34 + Noise2(p * .16 + t * float2(.3, .22)) * .22;
                return floor(saturate((h - .28) * 1.9) * 4) / 3;
            }
            float2 ScreenUV(float3 w, out float eye) { float4 c = TransformWorldToHClip(w); eye = c.w; float2 uv = c.xy / c.w * .5 + .5;
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
                #endif
                return uv; }

            half4 F(O i) : SV_Target
            {
                float3 toCam = _WorldSpaceCameraPos - i.ws; float dist = length(toCam); float3 D = -toCam / dist;
                // Bigger blocks further away, so the sea never shimmers. The change of size is broken up by blocks too.
                float lod = max(0, log2(dist / 420) + (Hash21(floor(i.ws.xz / 96) + 7) - .5) * .7); float s = CELL * exp2(min(floor(lod), 6));
                float2 cell = floor(i.ws.xz / s); float3 N = float3(0, 1, 0); float amp = 1.5 * saturate((420 - dist) / 160), rise;

                // Walk the view ray through the columns near the camera, so steps have real side faces
                if (amp > .02 && D.y < -.004)
                {
                    float2 dir = D.xz, st = sign(dir), inv = 1 / max(abs(dir), 1e-5), next = (max(st, 0) - frac(i.ws.xz / s) * st) * s; next = abs(next) * inv; float2 dt = s * inv; float y0 = 0;
                    [loop] for (int k = 0; k < 12; k++)
                    {
                        float top = (Swell((cell + .5) * s) - 1) * amp;
                        if (k > 0 && y0 <= top) break;
                        float y1 = D.y * min(next.x, next.y); if (y1 <= top) { N = float3(0, 1, 0); break; }
                        y0 = y1; if (next.x < next.y) { cell.x += st.x; next.x += dt.x; N = float3(-st.x, 0, 0); } else { cell.y += st.y; next.y += dt.y; N = float3(0, 0, -st.y); }
                    }
                }
                float2 p = (cell + .5) * s; rise = Swell(p); float side = 1 - N.y; float3 c = float3(p.x, 0, p.y); float3 V = normalize(_WorldSpaceCameraPos - c);
                float beat = floor(_Time.y * 5 + Hash21(cell) * 5), r0 = Hash21(cell + 13), r1 = Hash21(cell + beat * 3.7 + 31), r2 = Hash21(cell + beat * 5.3 + 57);

                // Depth of the bed under this column, in metres straight down
                float eye; float2 cuv = ScreenUV(c, eye); float2 suv = GetNormalizedScreenSpaceUV(i.cs); bool on = all(cuv > .002) && all(cuv < .998) && eye > .1;
                float here = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams) - i.cs.w, there = on ? LinearEyeDepth(SampleSceneDepth(cuv), _ZBufferParams) - eye : here;
                float depth = max(0, there > 0 ? there * _WorldSpaceCameraPos.y / max(eye, .1) : here * _WorldSpaceCameraPos.y / i.cs.w);

                // One tilt per column gives one flat patch of reflection
                float calm = saturate(1500 / dist); float3 T = normalize(float3((r0 - .5) * .10 * calm, 1, (Hash21(cell + 91) - .5) * .10 * calm));
                float3 R = reflect(-V, T); R.y = max(abs(R.y), .012); R = normalize(R); float3 refl = SkyColor(normalize(R + float3(0, .02, 0)), 3);
                float stepLen = 26 + dist * .035; float3 q = c;
                [loop] for (int m = 0; m < 14; m++)
                {
                    q += R * stepLen; stepLen *= 1.32; float w; float2 uv = ScreenUV(q, w); if (w <= 0 || any(uv < 0) || any(uv > 1)) break;
                    float z = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    if (z < w && z > w - stepLen * 1.9) { float2 e = saturate(min(uv, 1 - uv) * 9); refl = lerp(refl, SampleSceneColor(uv), e.x * e.y * .8); break; }
                }
                float F0 = .03 + .97 * pow(1 - saturate(dot(T, V)), 5); F0 = min(F0, .5) * (1 - .8 * side);

                float day = saturate(_AtSunDir.y * 3); float3 amb = (_AtZenith + _AtHorizon) * .5, lightC = amb * 2.1 + _AtSunCol * .35 * day + float3(.10, .14, .20) * _AtParams.w;
                float band = floor(saturate(depth / 26) * 5) / 5;                                   // flat rings of colour from beach to deep water
                float3 body = lerp(float3(.075, .27, .25), float3(.012, .062, .095), sqrt(band)) * lightC;
                body *= .72 + .5 * rise + .22 * (r0 - .5); body *= lerp(1, N.x != 0 ? .62 : .78, side);
                float3 col = lerp(body, refl, F0);

                float3 sun = lerp(_AtSunDir, _AtMoonDir, step(.5, _AtParams.w)); float3 G = normalize(float3((r1 - .5) * .34, 1, (r2 - .5) * .34));
                float spark = step(.9965 - .010 * saturate(dist / 1500), dot(G, normalize(V + sun))) * (1 - side);                              // whole blocks flash as they catch the sun
                col += _AtSunCol * spark * (_AtParams.w > .5 ? .35 : 1.5);
                [loop] for (int c2 = 0; c2 < 6; c2++)
                {
                    float3 L = normalize(float3(_CitadelPos[c2].x, 160, _CitadelPos[c2].z) - c);
                    col += _CitadelCol[c2].rgb * step(.993, dot(G, normalize(V + L))) * .35 * _AtParams.w * (1 - side);
                }
                // Foam is white blocks: a broken line that breathes along the beach, and caps on the tallest columns
                float lap = depth + .8 * sin(_Time.y * .9 + Noise2(p * .03) * 9); float foam = step(lap, 1.5) * step(.25, Hash21(cell + floor(_Time.y * 1.5) + 3)) + step(lap, 3.2) * step(.72, r1);
                foam += step(.99, rise) * step(.80, Noise2(p * .09 + _Time.y * .12) * .75 + r0 * .45) * saturate(500 / dist) * .6;
                col = lerp(col, lightC * .62 * (1 - .3 * side), saturate(foam) * .8);
                return half4(AtmosFog(col, i.ws), max(saturate(.55 + depth / 5), saturate(foam)) * step(.0001, here));
            }
            ENDHLSL
        }
    }
}
