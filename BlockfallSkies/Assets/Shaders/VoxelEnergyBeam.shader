Shader "BlockfallSkies/VoxelEnergyBeam"
{
    Properties
    {
        _CoreColor ("Core Color", Color) = (0.78, 0.96, 1.0, 1.0)
        _OuterColor ("Outer Glow Color", Color) = (0.10, 0.50, 1.0, 1.0)
        _Intensity ("HDR Intensity", Range(0.2, 4.0)) = 1.18
        _ScrollSpeed ("Pulse Speed", Range(0.0, 5.0)) = 1.15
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

                // Soft hazy blue plasma column with luminous core (Ref Image 2!)
                float core = pow(facing, 5.2);
                float halo = pow(facing, 2.0);

                // Delicate floating energy motes / vertical streaks inside the beam
                float streak = sin(IN.uv.x * 48.0 + sin(IN.uv.y * 12.0 + _Time.y * 2.0)) * 0.5 + 0.5;
                float wave = sin(IN.uv.y * 26.0 + _Time.y * _ScrollSpeed * 4.0) * 0.5 + 0.5;
                float pulse = 0.78 + 0.22 * (wave * 0.65 + streak * 0.35);

                float vFade = smoothstep(0.0, 0.16, IN.uv.y) * smoothstep(1.0, 0.90, IN.uv.y);

                half3 col = lerp(_OuterColor.rgb, _CoreColor.rgb, core) * _Intensity * pulse;
                float alpha = saturate(halo * 0.68 * vFade);
                return half4(col * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
