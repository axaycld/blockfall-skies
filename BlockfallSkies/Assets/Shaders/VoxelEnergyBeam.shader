Shader "BlockfallSkies/VoxelEnergyBeam"
{
    Properties
    {
        _CoreColor ("Core Color", Color) = (0.88, 0.98, 1.0, 1.0)
        _OuterColor ("Outer Glow Color", Color) = (0.18, 0.72, 1.0, 1.0)
        _Intensity ("HDR Intensity", Range(0.5, 6.0)) = 2.6
        _ScrollSpeed ("Pulse Speed", Range(0.0, 5.0)) = 1.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 posWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _OuterColor;
                float _Intensity;
                float _ScrollSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos - IN.posWS);
                float facing = abs(dot(N, V));

                // Soft cylindrical volumetric falloff: bright white-hot center, soft cyan halo at edges
                float core = pow(facing, 3.2);
                float halo = pow(facing, 1.25);

                // Vertical energy wave pulses scrolling down the column
                float wave1 = sin(IN.uv.y * 28.0 + _Time.y * _ScrollSpeed * 4.5) * 0.5 + 0.5;
                float wave2 = sin(IN.uv.y * 62.0 - _Time.y * _ScrollSpeed * 2.2) * 0.5 + 0.5;
                float pulse = 0.78 + 0.22 * (wave1 * 0.65 + wave2 * 0.35);

                // Soft vertical fade at very top/bottom caps
                float vFade = smoothstep(0.0, 0.06, IN.uv.y) * smoothstep(1.0, 0.94, IN.uv.y);

                half3 col = lerp(_OuterColor.rgb, _CoreColor.rgb, core) * _Intensity * pulse;
                float alpha = saturate(halo * 0.85 * vFade);
                return half4(col * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
