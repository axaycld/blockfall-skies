Shader "BlockfallSkies/VoxelOcean"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.012, 0.024, 0.052, 1)
        _ShallowColor ("Crest Color", Color) = (0.032, 0.068, 0.13, 1)
        _HorizonColor ("Horizon Color", Color) = (0.025, 0.045, 0.09, 1)
        _WaveSpeed ("Wave Speed", Float) = 0.75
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
                // Smooth continuous dark midnight ocean (ZERO grid/checkerboard artifacts!)
                float2 p = IN.worldPos.xz;
                float t = _Time.y * _WaveSpeed;

                float w1 = sin(p.x * 0.035 + p.y * 0.022 + t * 1.1);
                float w2 = sin(p.x * -0.028 + p.y * 0.048 - t * 0.85);
                float w3 = sin(p.x * 0.082 + p.y * -0.064 + t * 1.5);
                float swell = (w1 * 0.5 + w2 * 0.35 + w3 * 0.15) * 0.5 + 0.5;

                half3 col = lerp(_DeepColor.rgb, _ShallowColor.rgb, swell * 0.7);

                float3 N = normalize(float3((w1 + w3 * 0.5) * 0.09, 1.0, (w2 - w3 * 0.5) * 0.09));
                float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);

                // Subtle nocturnal moonlight shimmer
                float glint = pow(saturate(dot(N, H)), 140.0) * 0.65;
                col += half3(0.45, 0.72, 1.0) * glint;

                // Soft dark-indigo Fresnel mirror reflection toward horizon
                float fresnel = pow(1.0 - saturate(dot(N, V)), 4.5);
                col = lerp(col, _HorizonColor.rgb, fresnel * 0.65);

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
