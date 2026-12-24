Shader "BlockfallSkies/VoxelOcean"
{
    Properties
    {
        _DeepColor ("Deep Ocean Color", Color) = (0.015, 0.038, 0.078, 1)
        _ShallowColor ("Wave Trough Color", Color) = (0.04, 0.10, 0.19, 1)
        _SkyReflectColor ("Night Sky Reflection", Color) = (0.09, 0.16, 0.28, 1)
        _WaveSpeed ("Wave Speed", Float) = 1.0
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

            // Analytical multi-wave ocean height & slope derivative for realistic dark moving water normals!
            void SampleWave(float2 p, float2 dir, float freq, float amp, float speed, float t, inout float h, inout float2 grad)
            {
                float phase = dot(p, dir) * freq + t * speed;
                float s = sin(phase);
                float c = cos(phase);
                h += s * amp;
                grad += dir * (c * freq * amp);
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

                // 6 overlapping natural ocean wave directions (long swells + medium chop + crisp wind ripples!)
                float h = 0.0;
                float2 grad = float2(0.0, 0.0);
                SampleWave(p, normalize(float2( 0.85,  0.52)), 0.032, 0.42, 1.05, t, h, grad);
                SampleWave(p, normalize(float2(-0.62,  0.78)), 0.055, 0.28, 1.35, t, h, grad);
                SampleWave(p, normalize(float2( 0.28, -0.96)), 0.095, 0.16, 1.80, t, h, grad);
                SampleWave(p, normalize(float2(-0.92, -0.39)), 0.160, 0.09, 2.35, t, h, grad);
                SampleWave(p, normalize(float2( 0.54,  0.84)), 0.280, 0.045, 3.10, t, h, grad);
                SampleWave(p, normalize(float2(-0.35,  0.93)), 0.480, 0.022, 3.90, t, h, grad);

                // True perturbed ocean surface normal
                float3 N = normalize(float3(-grad.x * 1.6, 1.0, -grad.y * 1.6));
                float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float ndv = saturate(dot(N, V));

                // Deep water color modulated by wave height & subsurface scattering
                float waveCrest = saturate(h * 0.65 + 0.5);
                half3 waterBody = lerp(_DeepColor.rgb, _ShallowColor.rgb, waveCrest);

                // Realistic Fresnel sky reflection (grazing angles reflect the night sky like liquid glass!)
                float fresnel = pow(1.0 - ndv, 4.2);
                half3 col = lerp(waterBody, _SkyReflectColor.rgb, fresnel * 0.82);

                // Dancing moonlight specular sparkle path across moving ripples
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float specBroad = pow(saturate(dot(N, H)), 38.0) * 0.35;
                float specSharp = pow(saturate(dot(N, H)), 240.0) * 2.2;
                col += mainLight.color * (specBroad + specSharp);

                // Warm golden city skyline reflections shimmering across the harbor water!
                float distToCity = length(p - float2(0.0, 620.0));
                float harborMask = saturate(1.0 - (distToCity - 1050.0) / 780.0);
                float3 R = reflect(-V, N);
                float rippleShimmer = pow(saturate(dot(normalize(float3(R.x, 0.18, R.z)), normalize(float3(-p.x, 0.0, 620.0 - p.y)))), 6.0);
                float sparkle = smoothstep(0.25, 0.85, sin(p.x * 0.35 + h * 6.0 + t * 2.0) * cos(p.y * 0.28 - t * 1.5) * 0.5 + 0.5);
                col += half3(0.85, 0.56, 0.22) * harborMask * (0.18 + rippleShimmer * 0.55) * (0.45 + sparkle * 0.55);

                // Shimmering blue/red reflections of the Lattice Citadel beams on the water!
                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float4 cPos = _CitadelPos[i];
                    if (cPos.w > 0.01)
                    {
                        float3 toCit = normalize(float3(cPos.x - p.x, cPos.y * 0.4, cPos.z - p.y));
                        float3 hCit = normalize(toCit + V);
                        float dHoriz = length(p - cPos.xz);
                        float atten = saturate(1.0 - dHoriz / 1500.0);
                        float beamSpec = pow(saturate(dot(N, hCit)), 42.0) * 1.65;
                        col += _CitadelCol[i].rgb * (beamSpec * atten * _CitadelCol[i].a);
                    }
                }

                // Subtle white foam froth on sharpest wave peaks
                float foam = smoothstep(0.68, 0.96, h) * 0.12;
                col += half3(0.45, 0.62, 0.78) * foam;

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
