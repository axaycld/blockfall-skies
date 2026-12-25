Shader "BlockfallSkies/NightSkyDome"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.015, 0.025, 0.055, 1)
        _HorizonColor ("Horizon Glow", Color) = (0.075, 0.125, 0.215, 1)
        _CityGlowColor ("City Haze Color", Color) = (0.14, 0.17, 0.24, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Front
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _CityGlowColor;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
                    lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x),
                    u.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = normalize(IN.positionOS.xyz);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dir);
                float h = saturate(d.y);

                // Smooth night sky atmospheric gradient (replaces pure dead black void!)
                half3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(h, 0.55));

                // Soft glowing band of nocturnal urban smog/haze sitting right behind the skyline
                float hazeBand = exp(-abs(d.y - 0.04) * 9.0);
                col += _CityGlowColor.rgb * hazeBand * 0.65;

                // Subtle soft drifting high-altitude night clouds backlit by moonlight
                if (d.y > 0.02)
                {
                    float2 cloudUV = d.xz / (d.y + 0.18) * 1.45 + float2(_Time.y * 0.008, _Time.y * 0.004);
                    float c1 = vnoise(cloudUV);
                    float c2 = vnoise(cloudUV * 2.4 + float2(4.2, -1.7));
                    float cloud = smoothstep(0.46, 0.85, c1 * 0.68 + c2 * 0.32);
                    col = lerp(col, half3(0.095, 0.145, 0.235), cloud * 0.42 * smoothstep(0.02, 0.22, d.y));
                }

                // Soft distant moon glow in the upper sky
                float3 moonDir = normalize(float3(-0.52, 0.44, 0.72));
                float moonDot = saturate(dot(d, moonDir));
                col += half3(0.75, 0.84, 1.0) * pow(moonDot, 520.0) * 1.6;
                col += half3(0.16, 0.24, 0.38) * pow(moonDot, 16.0) * 0.55;

                // Subtle delicate starfield (never chunky white cubes!)
                float2 starGrid = floor(d.xz / (abs(d.y) + 0.15) * 140.0);
                float starVal = hash21(starGrid);
                float starMask = step(0.9965, starVal) * smoothstep(0.15, 0.55, d.y);
                col += half3(0.75, 0.82, 0.95) * starMask * 0.65;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
