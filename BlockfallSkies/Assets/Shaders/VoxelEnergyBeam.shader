Shader "BlockfallSkies/VoxelEnergyBeam"
{
    Properties
    {
        _CoreColor ("Core Color", Color) = (0.72, 0.94, 1.0, 1.0)
        _OuterColor ("Outer Glow Color", Color) = (0.07, 0.42, 0.95, 1.0)
        _Intensity ("HDR Intensity", Range(0.2, 4.0)) = 1.35
        _ScrollSpeed ("Pulse Speed", Range(0.0, 5.0)) = 1.2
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

                // Soft translucent volumetric mist column (matching Ref Image 2: rich blue outer halo, soft white-cyan core)
                float core = pow(facing, 4.8);
                float halo = pow(facing, 1.85);

                float wave1 = sin(IN.uv.y * 22.0 + _Time.y * _ScrollSpeed * 3.8) * 0.5 + 0.5;
                float wave2 = sin(IN.uv.y * 54.0 - _Time.y * _ScrollSpeed * 2.0) * 0.5 + 0.5;
                float pulse = 0.80 + 0.20 * (wave1 * 0.65 + wave2 * 0.35);

                // Smooth fade out toward the bottom & top so it blends organically into city & citadel
                float vFade = smoothstep(0.0, 0.14, IN.uv.y) * smoothstep(1.0, 0.92, IN.uv.y);

                half3 col = lerp(_OuterColor.rgb, _CoreColor.rgb, core) * _Intensity * pulse;
                float alpha = saturate(halo * 0.72 * vFade);
                return half4(col * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
