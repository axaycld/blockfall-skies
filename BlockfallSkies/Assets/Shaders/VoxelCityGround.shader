Shader "BlockfallSkies/VoxelCityGround"
{
    Properties
    {
        _AsphaltColor ("Asphalt Color", Color) = (0.045, 0.052, 0.070, 1)
        _SidewalkColor ("Sidewalk Color", Color) = (0.075, 0.082, 0.100, 1)
        _RoadSpacing ("Avenue Spacing", Float) = 96.0
        _RoadWidth ("Road Width", Float) = 16.0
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

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _AsphaltColor;
                half4 _SidewalkColor;
                float _RoadSpacing;
                float _RoadWidth;
            CBUFFER_END

            float4 _CitadelPos[6];
            float4 _CitadelCol[6];

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.posWS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.posWS.xz;

                // Repeating street grid with sidewalks, dark wet asphalt, and crisp lane dashes
                float2 grid = abs(frac((p + _RoadSpacing * 0.5) / _RoadSpacing) - 0.5) * _RoadSpacing;
                float minRoad = min(grid.x, grid.y);
                bool isAsphalt = minRoad < (_RoadWidth * 0.5);
                bool isSidewalk = !isAsphalt && minRoad < (_RoadWidth * 0.5 + 3.5);

                float grain = lerp(0.85, 1.15, hash21(floor(p * 1.5)));
                half3 col = isAsphalt ? _AsphaltColor.rgb * grain : (isSidewalk ? _SidewalkColor.rgb * grain : _AsphaltColor.rgb * 0.72);

                // Warm amber dashed lane markings down the center of every street
                float dashX = step(0.45, frac(p.x * 0.08));
                float dashZ = step(0.45, frac(p.y * 0.08));
                if (grid.x < 0.35 && dashZ > 0.5 && grid.y > _RoadWidth * 0.55)
                    col += half3(0.42, 0.30, 0.10);
                if (grid.y < 0.35 && dashX > 0.5 && grid.x > _RoadWidth * 0.55)
                    col += half3(0.42, 0.30, 0.10);

                // Warm golden pools of streetlamp light illuminating the avenues & sidewalks (Ref Image 2!)
                float lampSpacing = 28.0;
                float2 lampCell = abs(frac(p / lampSpacing) - 0.5) * lampSpacing;
                float lampDistX = length(float2(grid.x - _RoadWidth * 0.45, lampCell.y));
                float lampDistZ = length(float2(lampCell.x, grid.y - _RoadWidth * 0.45));
                float lampPool = exp(-min(lampDistX, lampDistZ) * 0.14);
                col += half3(0.58, 0.38, 0.14) * lampPool * 0.65;

                // Subtle glowing shopfront spill along sidewalks
                if (isSidewalk)
                {
                    float blockHash = hash21(floor(p / 32.0));
                    half3 spill = blockHash > 0.72 ? half3(0.08, 0.25, 0.38) : (blockHash > 0.48 ? half3(0.32, 0.12, 0.22) : half3(0.34, 0.24, 0.10));
                    col += spill * 0.35;
                }

                // Real-time blue/red plasma glow pools on the streets beneath each Lattice Citadel!
                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float4 cPos = _CitadelPos[i];
                    if (cPos.w > 0.01)
                    {
                        float d = length(p - cPos.xz);
                        float pool = saturate(1.0 - d / (cPos.w * 0.85));
                        pool = pool * pool;
                        col += _CitadelCol[i].rgb * (pool * _CitadelCol[i].a * 0.95);
                    }
                }

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
