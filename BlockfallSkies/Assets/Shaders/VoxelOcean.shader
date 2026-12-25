Shader "BlockfallSkies/VoxelOcean"
{
    Properties
    {
        _DeepColor ("Deep Night Water", Color) = (0.012, 0.028, 0.062, 1)
        _ShallowColor ("Wave Crest Color", Color) = (0.024, 0.058, 0.115, 1)
        _SkyReflectColor ("Night Sky Reflection", Color) = (0.070, 0.125, 0.215, 1)
        _FoamColor ("Sea Foam Color", Color) = (0.42, 0.60, 0.76, 1)
        _WaveSpeed ("Wave Speed", Float) = 0.75
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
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

            // Clean, glossy natural wind-driven night ocean waves (ZERO wormy caustics or checkerboards!)
            float WaveHeight(float2 p, float t)
            {
                const float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                float h = vnoise(p * 0.016 + float2(t * 0.28, t * 0.16)) * 0.48;
                h += vnoise(mul(rot, p * 0.048) + float2(-t * 0.52, t * 0.34)) * 0.28;
                h += vnoise(mul(rot, mul(rot, p * 0.140)) + float2(t * 0.95, -t * 0.72)) * 0.15;
                h += vnoise(p * 0.36 + float2(-t * 1.45, t * 1.05)) * 0.09;
                return h;
            }

            float HarborFoam(float2 p, float t, float waveH)
            {
                float foam = 0.0;
                // Subtle airbase shoreline lapping foam
                float2 airD = (p - float2(15.0, -255.0)) / float2(185.0, 245.0);
                float airEdge = abs(length(airD) - 1.0);
                foam = max(foam, (1.0 - smoothstep(0.0, 0.032, airEdge)) * 0.65);

                // Subtle bridge pylon ripple rings
                float dPylon = min(length(p - float2(118.0, 12.0)), length(p - float2(142.0, 118.0)));
                float ringWave = sin(dPylon * 0.55 - t * 2.8) * 0.5 + 0.5;
                foam = max(foam, (1.0 - smoothstep(5.0, 16.0, dPylon)) * ringWave * 0.55);

                // Subtle ship wake foam
                float dShip = min(
                    min(length(p - float2(-190.0, 115.0)), length(p - float2(365.0, 130.0))),
                    min(length(p - float2(485.0, 245.0)), length(p - float2(-340.0, 260.0))));
                foam = max(foam, (1.0 - smoothstep(12.0, 26.0, dShip)) * 0.45);

                return foam * smoothstep(0.38, 0.80, waveH);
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

                float eps = 0.95;
                float hC = WaveHeight(p, t);
                float hX = WaveHeight(p + float2(eps, 0.0), t);
                float hZ = WaveHeight(p + float2(0.0, eps), t);
                float3 N = normalize(float3((hC - hX) * 1.45, 1.0, (hC - hZ) * 1.45));

                float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float ndv = saturate(dot(N, V));

                // Clean, glossy midnight marine base
                half3 waterBody = lerp(_DeepColor.rgb, _ShallowColor.rgb, smoothstep(0.32, 0.78, hC));
                float fresnel = pow(1.0 - ndv, 4.0);
                half3 col = lerp(waterBody, _SkyReflectColor.rgb, fresnel * 0.76);

                // Crisp moonlight specular highlights dancing on ripples
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float moonGlint = pow(saturate(dot(N, H)), 240.0) * 1.35;
                float moonSheen = pow(saturate(dot(N, H)), 42.0) * 0.14;
                col += half3(0.70, 0.84, 1.0) * (moonGlint + moonSheen);

                // REAL URP FORWARD+ LOCAL LIGHT SPECULAR REFLECTIONS (bridge lamps, harbor glow, runway lights!)
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = IN.worldPos;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionHCS);

                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light addLight = GetAdditionalLight(lightIndex, IN.worldPos, half4(1, 1, 1, 1));
                        float3 addH = normalize(addLight.direction + V);
                        float addSpec = pow(saturate(dot(N, addH)), 96.0) * 0.65 + pow(saturate(dot(N, addH)), 18.0) * 0.08;
                        col += addLight.color * (addSpec * addLight.distanceAttenuation);
                    LIGHT_LOOP_END
                #endif

                // Restrained, natural shimmering reflections of the Lattice Citadel beams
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
                        float beamGlint = pow(saturate(dot(N, hCit)), 200.0) * 0.65;
                        float softRefl = pow(saturate(dot(N, hCit)), 38.0) * 0.07;
                        col += _CitadelCol[i].rgb * ((beamGlint + softRefl) * atten * _CitadelCol[i].a);
                    }
                }

                // Warm distant skyline sheen on the harbor water
                float3 R = reflect(-V, N);
                float2 toCity = normalize(float2(0.0, 820.0) - p + float2(0.001, 0.001));
                float cityAlign = pow(saturate(dot(normalize(R.xz), toCity)), 12.0);
                float cityProx = saturate(1.0 - length(p - float2(0.0, 620.0)) / 1600.0);
                col += half3(0.62, 0.40, 0.18) * (cityAlign * cityProx * fresnel * 0.45);

                // Subtle shoreline/pylon/ship foam
                float edgeFoam = HarborFoam(p, t, hC) * 0.45;
                col = lerp(col, _FoamColor.rgb, saturate(edgeFoam));

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
