Shader "BlockfallSkies/VoxelOcean"
{
    Properties
    {
        _DeepColor ("Deep Night Water", Color) = (0.014, 0.036, 0.078, 1)
        _ShallowColor ("Swell Crest Color", Color) = (0.032, 0.088, 0.168, 1)
        _SkyReflectColor ("Night Sky Sheen", Color) = (0.082, 0.145, 0.245, 1)
        _FoamColor ("Sea Foam Color", Color) = (0.48, 0.68, 0.82, 1)
        _WaveSpeed ("Wave Speed", Float) = 0.85
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _SkyReflectColor;
                half4 _FoamColor;
                float _WaveSpeed;
            CBUFFER_END

            float4 _CitadelPos[6];
            float4 _CitadelCol[6];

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
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float WaveHeight(float2 p, float t)
            {
                const float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                // Broad drifting ocean swells
                float h = vnoise(p * 0.018 + float2(t * 0.34, t * 0.20)) * 0.45;
                // Crossing medium liquid chop
                h += vnoise(mul(rot, p * 0.058) + float2(-t * 0.68, t * 0.42)) * 0.30;
                // Fine wind-driven surface ripples (makes the water unmistakably alive!)
                h += vnoise(mul(rot, mul(rot, p * 0.165)) + float2(t * 1.15, -t * 0.85)) * 0.16;
                h += vnoise(p * 0.42 + float2(-t * 1.85, t * 1.35)) * 0.09;
                return h;
            }

            // Soft shimmering caustic / moonlight ripple web on the surface
            float WaterCaustics(float2 p, float t)
            {
                float c1 = abs(vnoise(p * 0.09 + float2(t * 0.55, -t * 0.35)) - 0.5);
                float c2 = abs(vnoise(p * 0.13 + float2(-t * 0.42, t * 0.62)) - 0.5);
                float web = 1.0 - smoothstep(0.0, 0.11, min(c1, c2));
                return web;
            }

            // Animated sea foam lapping gently along shorelines, bridge pylons & harbor cargo ships
            float HarborFoam(float2 p, float t, float waveH)
            {
                float foam = 0.0;

                // Airbase peninsula elliptical shoreline foam
                float2 airD = (p - float2(15.0, -255.0)) / float2(185.0, 245.0);
                float airEdge = abs(length(airD) - 1.0);
                foam = max(foam, 1.0 - smoothstep(0.0, 0.055, airEdge));

                // Bay Bridge twin pylon splash rings
                float dPylon1 = length(p - float2(118.0, 12.0));
                float dPylon2 = length(p - float2(142.0, 118.0));
                float pylonRing = min(dPylon1, dPylon2);
                float ringWave = sin(pylonRing * 0.55 - t * 3.2) * 0.5 + 0.5;
                foam = max(foam, (1.0 - smoothstep(6.0, 22.0, pylonRing)) * (0.45 + 0.55 * ringWave));

                // Harbor Cargo Ship hull foam & drifting wake trails
                float2 ship0 = float2(-190.0, 115.0);
                float2 ship1 = float2( 365.0, 130.0);
                float2 ship2 = float2( 485.0, 245.0);
                float2 ship3 = float2(-340.0, 260.0);
                float dShip = min(min(length(p - ship0), length(p - ship1)), min(length(p - ship2), length(p - ship3)));
                float wakePulse = sin(dShip * 0.45 - t * 2.4) * 0.5 + 0.5;
                foam = max(foam, (1.0 - smoothstep(14.0, 34.0, dShip)) * (0.35 + 0.65 * wakePulse));

                // Subtle breakup using animated wave noise so foam looks lacy & organic
                float breakup = smoothstep(0.32, 0.78, waveH + vnoise(p * 0.22 + t * 0.8) * 0.35);
                return foam * breakup;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.worldPos = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.worldPos);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.worldPos.xz;
                float t = _Time.y * _WaveSpeed;

                // Dual-scale finite-difference liquid wave normals (smooth ocean swells + fine moving ripples)
                float eps = 0.85;
                float hC = WaveHeight(p, t);
                float hX = WaveHeight(p + float2(eps, 0.0), t);
                float hZ = WaveHeight(p + float2(0.0, eps), t);
                float3 N = normalize(float3((hC - hX) * 2.25, 1.0, (hC - hZ) * 2.25));

                float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float ndv = saturate(dot(N, V));

                // Deep nocturnal marine color shifting subtly between wave troughs & crests
                half3 waterBody = lerp(_DeepColor.rgb, _ShallowColor.rgb, smoothstep(0.30, 0.78, hC));

                // Delicate shimmering liquid caustic / moonlight surface web
                float caust = WaterCaustics(p, t);
                waterBody += half3(0.032, 0.075, 0.125) * caust * saturate(1.0 - length(p - _WorldSpaceCameraPos.xz) / 950.0);

                // Liquid Fresnel reflection of the foggy night sky
                float fresnel = pow(1.0 - ndv, 3.8);
                half3 col = lerp(waterBody, _SkyReflectColor.rgb, fresnel * 0.72);

                // Crisp dancing moonlight sparkles across the moving ripples
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float moonGlint = pow(saturate(dot(N, H)), 190.0) * 1.15;
                float moonSheen = pow(saturate(dot(N, H)), 32.0) * 0.14;
                col += half3(0.65, 0.82, 1.0) * (moonGlint + moonSheen);

                // Subtle, tight shimmer reflections of the Lattice Citadel beams (NO giant cyan glare blobs!)
                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float4 cPos = _CitadelPos[i];
                    if (cPos.w > 0.01)
                    {
                        float3 toCit = normalize(float3(cPos.x - p.x, cPos.y * 0.45, cPos.z - p.y));
                        float3 hCit = normalize(toCit + V);
                        float dHoriz = length(p - cPos.xz);
                        float atten = saturate(1.0 - dHoriz / 1350.0);
                        atten = atten * atten;
                        float beamGlint = pow(saturate(dot(N, hCit)), 180.0) * 0.55;
                        float softRefl = pow(saturate(dot(N, hCit)), 36.0) * 0.06;
                        col += _CitadelCol[i].rgb * ((beamGlint + softRefl) * atten * _CitadelCol[i].a);
                    }
                }

                // Soft warm harbor city reflections dancing on the water ripples
                float3 R = reflect(-V, N);
                float2 toCity = normalize(float2(0.0, 820.0) - p + float2(0.001, 0.001));
                float cityAlign = pow(saturate(dot(normalize(R.xz), toCity)), 14.0);
                float cityProx = saturate(1.0 - length(p - float2(0.0, 620.0)) / 1500.0);
                col += half3(0.58, 0.38, 0.18) * (cityAlign * cityProx * fresnel * 0.38);

                // Subtle lacy whitecap foam on highest wave peaks + shoreline/bridge/ship foam rings!
                float whitecaps = smoothstep(0.72, 0.88, hC) * 0.22;
                float edgeFoam = HarborFoam(p, t, hC) * 0.55;
                col = lerp(col, _FoamColor.rgb, saturate(whitecaps + edgeFoam));

                // Smoothly blend into atmospheric night horizon fog
                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
