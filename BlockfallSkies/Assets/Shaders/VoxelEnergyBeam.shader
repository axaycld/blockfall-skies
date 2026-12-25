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

                // Soft Gaussian feathered plasma column matching Ref Image 1 (luminous white-cyan core + wide soft blue halo!)
                float core = pow(facing, 3.2);
                float halo = pow(facing, 1.35);

                // Vertical light shafts + gentle plasma pulse
                float streak = sin(IN.uv.x * 36.0 + sin(IN.uv.y * 10.0 + _Time.y * 1.8)) * 0.5 + 0.5;
                float wave = sin(IN.uv.y * 20.0 - _Time.y * _ScrollSpeed * 3.2) * 0.5 + 0.5;
                float pulse = 0.84 + 0.16 * (wave * 0.60 + streak * 0.40);

                // Bright reactor discharge flare at top & ground contact, soft vertical fade
                float topHot = smoothstep(0.68, 0.98, IN.uv.y) * 0.55;
                float vFade = smoothstep(0.0, 0.10, IN.uv.y) * smoothstep(1.0, 0.94, IN.uv.y);

                half3 col = lerp(_OuterColor.rgb, _CoreColor.rgb, saturate(core + topHot * 0.45)) * (_Intensity + topHot) * pulse;
                float alpha = saturate(halo * 0.78 * vFade);
                return half4(col * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
