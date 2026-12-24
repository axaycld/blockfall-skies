Shader "BlockfallSkies/VoxelMicroPBR"
{
    Properties
    {
        _Smoothness ("Smoothness", Range(0, 1)) = 0.58
        _Metallic ("Metallic", Range(0, 1)) = 0.42
        _AlertGlow ("Alert Red Glow", Range(0, 1)) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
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
                float fogFactor : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float _Smoothness;
                float _Metallic;
                float _AlertGlow;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Alpha < 0.95 = warm/neon HDR emissive voxel (controlled bloom, never blown-out white!)
                if (IN.color.a < 0.95)
                {
                    float glowBoost = lerp(1.15, 2.75, saturate((0.95 - IN.color.a) / 0.90));
                    half3 emCol = IN.color.rgb * glowBoost;
                    if (_AlertGlow > 0.01 && IN.color.b > IN.color.r * 1.1)
                    {
                        emCol = lerp(emCol, half3(3.4, 0.36, 0.12), _AlertGlow);
                    }
                    emCol = lerp(unity_FogColor.rgb * 0.35, emCol, saturate(IN.fogFactor * 0.7 + 0.3));
                    return half4(emCol, 1.0);
                }

                Light mainLight = GetMainLight();
                float3 N = normalize(IN.normalWS);
                float3 L = normalize(mainLight.direction);
                float3 V = normalize(_WorldSpaceCameraPos - IN.posWS);
                float3 H = normalize(L + V);

                float ndl = saturate(dot(N, L));
                float ndv = saturate(dot(N, V));
                float specPow = lerp(24.0, 96.0, _Smoothness);
                float spec = pow(saturate(dot(N, H)), specPow) * _Smoothness * (0.35 + _Metallic * 0.65);

                // Deep micro-bevel seam AO on every voxel block (gives authentic MagicaVoxel / Blender Cycles depth!)
                float2 d = min(IN.uv, 1.0 - IN.uv);
                float edge = min(d.x, d.y);
                float bevel = smoothstep(0.0, 0.12, edge);
                float ao = lerp(0.56, 1.0, bevel);

                // Subtle cool moonlight grazing rim (keeps silhouettes readable without washing out dark armor)
                float rim = pow(1.0 - ndv, 3.6) * 0.28;
                half3 rimCol = half3(0.24, 0.46, 0.85) * rim * saturate(N.y * 0.4 + 0.6);

                // Rich warm golden-amber city street glow bouncing up onto lower buildings & aircraft belly (Ref Image 2!)
                float cityHeight = saturate(1.0 - IN.posWS.y / 140.0);
                float cityRadius = saturate(1.0 - length(IN.posWS.xz) / 920.0);
                half3 cityBounce = half3(0.52, 0.31, 0.12) * saturate(-N.y * 0.85 + 0.30) * cityHeight * cityRadius;

                // Deep, dark nocturnal ambient (eliminates flat bright cartoon grey!)
                half3 skyAmbient = lerp(half3(0.025, 0.035, 0.065), half3(0.075, 0.11, 0.19), saturate(N.y * 0.5 + 0.5));
                half3 diffuse = IN.color.rgb * (skyAmbient + cityBounce + mainLight.color * ndl * 0.85);
                half3 specular = mainLight.color * spec * lerp(half3(0.85, 0.90, 1.0), IN.color.rgb, _Metallic);

                half3 finalCol = (diffuse + specular) * ao + rimCol;

                // Seized Citadel angry red-orange underglow (Ref Image 2!)
                if (_AlertGlow > 0.01)
                {
                    float underMask = saturate(-N.y * 0.75 + 0.55);
                    finalCol += half3(2.5, 0.36, 0.10) * (_AlertGlow * underMask * 0.95);
                }

                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
