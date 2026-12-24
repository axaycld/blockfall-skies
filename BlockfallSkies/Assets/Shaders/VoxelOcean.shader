Shader "BlockfallSkies/VoxelOcean"
{
    Properties
    {
        _DeepColor ("Deep Water Color", Color) = (0.025, 0.075, 0.155, 1)
        _ShallowColor ("Wave Crest Color", Color) = (0.065, 0.165, 0.285, 1)
        _SkyReflectColor ("Night Sky Reflection", Color) = (0.12, 0.22, 0.38, 1)
        _WaveSpeed ("Wave Speed", Float) = 0.65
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
                float _WaveSpeed;
            CBUFFER_END

            float4 _CitadelPos[6];
            float4 _CitadelCol[6];

            // Smooth 2D value noise + rotated FBM (ZERO axis-aligned grid or checkerboard artifacts!)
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

            float OceanHeight(float2 p, float t)
            {
                // Rotated non-orthogonal matrix destroys any grid repetition completely!
                const float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                float h = 0.0;
                float2 q1 = p * 0.022 + float2(t * 0.45, t * 0.28);
                h += vnoise(q1) * 0.50;

                float2 q2 = mul(rot, p * 0.055) + float2(-t * 0.72, t * 0.41);
                h += vnoise(q2) * 0.28;

                float2 q3 = mul(rot, mul(rot, p * 0.14)) + float2(t * 1.15, -t * 0.88);
                h += vnoise(q3) * 0.14;

                float2 q4 = p * 0.34 + float2(-t * 1.75, -t * 1.25);
                h += vnoise(q4) * 0.08;
                return h;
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

                // True finite-difference surface normal from smooth FBM ocean waves
                float eps = 0.65;
                float hC = OceanHeight(p, t);
                float hX = OceanHeight(p + float2(eps, 0.0), t);
                float hZ = OceanHeight(p + float2(0.0, eps), t);
                float3 N = normalize(float3((hC - hX) * 1.35, 1.0, (hC - hZ) * 1.35));

                float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float ndv = saturate(dot(N, V));

                // Rich deep blue-teal night water with smooth swell tonal variation
                half3 waterBody = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate((hC - 0.32) * 1.9));

                // Liquid Fresnel reflection of the nocturnal sky (looks unmistakably like dark water!)
                float fresnel = pow(1.0 - ndv, 3.8);
                half3 col = lerp(waterBody, _SkyReflectColor.rgb, fresnel * 0.85);

                // Crisp moonlight specular highlights dancing across organic ripples
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float specBroad = pow(saturate(dot(N, H)), 28.0) * 0.30;
                float specSharp = pow(saturate(dot(N, H)), 220.0) * 1.95;
                col += half3(0.75, 0.88, 1.0) * (specBroad + specSharp);

                // Smooth organic reflected glow of the Valmora skyline on the harbor water (ZERO grid!)
                float3 R = reflect(-V, N);
                float2 toCity = normalize(float2(0.0, 820.0) - p + float2(0.001, 0.001));
                float cityAlign = pow(saturate(dot(normalize(R.xz), toCity)), 8.0);
                float cityProx = saturate(1.0 - length(p - float2(0.0, 620.0)) / 1850.0);
                col += half3(0.65, 0.44, 0.22) * (cityAlign * cityProx * fresnel * 0.85);

                // Smooth shimmering blue/red Lattice Citadel beam reflections on the water
                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float4 cPos = _CitadelPos[i];
                    if (cPos.w > 0.01)
                    {
                        float3 toCit = normalize(float3(cPos.x - p.x, cPos.y * 0.35, cPos.z - p.y));
                        float3 hCit = normalize(toCit + V);
                        float dHoriz = length(p - cPos.xz);
                        float atten = saturate(1.0 - dHoriz / 1900.0);
                        float beamSpec = pow(saturate(dot(N, hCit)), 64.0) * 1.85;
                        col += _CitadelCol[i].rgb * (beamSpec * atten * _CitadelCol[i].a);
                    }
                }

                // Subtle cool sea-foam sheen on sharpest wave crests
                float crest = smoothstep(0.70, 0.88, hC) * 0.14;
                col += half3(0.35, 0.55, 0.72) * crest;

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
