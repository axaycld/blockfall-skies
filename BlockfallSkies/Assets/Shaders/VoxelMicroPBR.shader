Shader "BlockfallSkies/VoxelMicroPBR"
{
    Properties
    {
        _Smoothness ("Smoothness", Range(0, 1)) = 0.55
        _Metallic ("Metallic", Range(0, 1)) = 0.35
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 posWS : TEXCOORD1;
                float4 color : COLOR;
                float2 uv : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float _Smoothness;
                float _Metallic;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Alpha > 0.99 = normal metallic/matte voxel; Alpha < 0.95 = emissive glow voxel (HDR Bloom!)
                if (IN.color.a < 0.95)
                {
                    float glowBoost = lerp(1.5, 4.5, 1.0 - IN.color.a);
                    return half4(IN.color.rgb * glowBoost, 1.0);
                }

                Light mainLight = GetMainLight();
                float3 N = normalize(IN.normalWS);
                float3 L = normalize(mainLight.direction);
                float3 V = normalize(_WorldSpaceCameraPos - IN.posWS);
                float3 H = normalize(L + V);

                float ndl = saturate(dot(N, L));
                float spec = pow(saturate(dot(N, H)), lerp(12.0, 64.0, _Smoothness)) * _Smoothness * (0.4 + _Metallic * 0.6);

                // Subtle micro-bevel seam AO on each voxel face
                float2 d = min(IN.uv, 1.0 - IN.uv);
                float bevel = smoothstep(0.0, 0.10, min(d.x, d.y));
                float ao = lerp(0.76, 1.0, bevel);

                // Cool night sky bounce + warm key light
                half3 ambient = lerp(half3(0.08, 0.11, 0.18), half3(0.22, 0.30, 0.45), saturate(N.y * 0.5 + 0.5));
                half3 diffuse = IN.color.rgb * (ambient + mainLight.color * ndl * 1.15);
                half3 specular = mainLight.color * spec * lerp(half3(1,1,1), IN.color.rgb, _Metallic);

                return half4((diffuse + specular) * ao, 1.0);
            }
            ENDHLSL
        }
    }
}
