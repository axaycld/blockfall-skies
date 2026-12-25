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

                // Velvet deep nocturnal sky gradient matching Ref Image 1 (deep midnight indigo -> subtle slate horizon)
                half3 col = lerp(half3(0.032, 0.056, 0.105), half3(0.008, 0.014, 0.030), pow(h, 0.50));

                // Soft atmospheric city-horizon haze hugging the skyline
                float hazeBand = exp(-abs(d.y - 0.025) * 11.5);
                col += half3(0.065, 0.095, 0.150) * hazeBand * 0.72;

                // Soft subtle moonlit storm cloud wisps high in the sky
                if (d.y > 0.02)
                {
                    float2 cloudUV = d.xz / (d.y + 0.24) * 1.35 + float2(_Time.y * 0.006, _Time.y * 0.003);
                    float c1 = vnoise(cloudUV);
                    float c2 = vnoise(cloudUV * 2.3 + float2(4.2, -1.7));
                    float cloud = smoothstep(0.48, 0.86, c1 * 0.68 + c2 * 0.32);
                    col = lerp(col, half3(0.060, 0.095, 0.165), cloud * 0.45 * smoothstep(0.02, 0.24, d.y));
                }

                // Subtle restrained distant moonlight glow (no washed-out white blob!)
                float3 moonDir = normalize(float3(-0.52, 0.46, 0.72));
                float moonDot = saturate(dot(d, moonDir));
                col += half3(0.65, 0.78, 1.0) * pow(moonDot, 1600.0) * 0.75;
                col += half3(0.08, 0.13, 0.22) * pow(moonDot, 22.0) * 0.28;

                // Razor-sharp tiny pinpoint stars (radial sub-pixel falloff inside high-res spherical cells!)
                float phi = atan2(d.z, d.x);
                float theta = asin(clamp(d.y, -1.0, 1.0));
                float2 starUV = float2(phi * 115.0, theta * 115.0);
                float2 starId = floor(starUV);
                float2 starLocal = frac(starUV) - 0.5;
                float sRand = hash21(starId);
                float2 starJitter = float2(hash21(starId + 17.3), hash21(starId + 41.7)) - 0.5;
                float distToStar = length(starLocal - starJitter * 0.55);
                float pinpoint = smoothstep(0.11, 0.015, distToStar) * step(0.986, sRand);
                float twinkle = 0.65 + 0.35 * sin(_Time.y * 2.2 + sRand * 90.0);
                col += half3(0.72, 0.82, 0.98) * pinpoint * twinkle * 0.58 * smoothstep(0.10, 0.38, d.y);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
