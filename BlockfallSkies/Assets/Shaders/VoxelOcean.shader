Shader "BlockfallSkies/VoxelOcean"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.04, 0.08, 0.16, 1)
        _ShallowColor ("Crest Color", Color) = (0.11, 0.22, 0.36, 1)
        _HorizonColor ("Horizon Color", Color) = (0.14, 0.21, 0.33, 1)
        _GridScale ("Voxel Grid Scale", Float) = 0.08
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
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
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Quantized voxel-like ocean wave cells
                float2 cell = floor(IN.worldPos.xz * _GridScale);
                float t = _Time.y * _WaveSpeed;
                float wave = sin(cell.x * 0.45 + t) * cos(cell.y * 0.35 - t * 0.7);
                float crest = smoothstep(0.25, 0.95, wave);

                half3 col = lerp(_DeepColor.rgb, _ShallowColor.rgb, crest);

                // Subtle distance horizon blend
                float dist = length(IN.worldPos.xz - _WorldSpaceCameraPos.xz);
                float fog = saturate((dist - 250.0) / 1100.0);
                col = lerp(col, _HorizonColor.rgb, fog);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
