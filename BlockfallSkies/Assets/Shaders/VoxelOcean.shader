Shader "BlockfallSkies/VoxelOcean"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.02, 0.05, 0.11, 1)
        _ShallowColor ("Crest Color", Color) = (0.07, 0.16, 0.29, 1)
        _HorizonColor ("Horizon Color", Color) = (0.035, 0.07, 0.14, 1)
        _GridScale ("Voxel Grid Scale", Float) = 0.24
        _WaveSpeed ("Wave Speed", Float) = 1.1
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
                half4 _HorizonColor;
                float _GridScale;
                float _WaveSpeed;
            CBUFFER_END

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
                // Multi-octave fine voxel wave ripples (eliminates giant checkerboard toy look!)
                float2 cell1 = floor(IN.worldPos.xz * _GridScale);
                float2 cell2 = floor(IN.worldPos.xz * (_GridScale * 0.45));
                float t = _Time.y * _WaveSpeed;

                float w1 = sin(cell1.x * 0.35 + t) * cos(cell1.y * 0.28 - t * 0.8);
                float w2 = sin((cell2.x + cell2.y) * 0.22 - t * 0.55);
                float crest = smoothstep(0.15, 0.95, w1 * 0.65 + w2 * 0.35);

                half3 col = lerp(_DeepColor.rgb, _ShallowColor.rgb, crest);

                // Perturbed wave normal for sparkling moonlight & city-light reflections
                float3 N = normalize(float3(w1 * 0.14, 1.0, w2 * 0.14));
                float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                // Crisp moonlight glints on wave crests
                float glint = pow(saturate(dot(N, H)), 96.0) * 1.45;
                col += half3(0.55, 0.80, 1.0) * glint;

                // Shimmering warm golden city & cyan Lattice reflections near Valmora's shoreline
                float cityDist = length(IN.worldPos.xz - float2(0.0, 20.0));
                float shoreGlow = saturate(1.0 - (cityDist - 720.0) / 520.0);
                float shimmer = smoothstep(0.42, 0.92, sin(cell1.x * 0.7 + t * 2.1) * cos(cell1.y * 0.6 - t * 1.6) * 0.5 + 0.5);
                col += half3(0.45, 0.32, 0.14) * shoreGlow * shimmer * 0.42;
                col += half3(0.10, 0.45, 0.68) * shoreGlow * (1.0 - shimmer) * 0.22;

                // Fresnel dark-sky mirror sheen at grazing angles
                float fresnel = pow(1.0 - saturate(dot(N, V)), 4.0);
                col = lerp(col, _HorizonColor.rgb * 1.35, fresnel * 0.55);

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
