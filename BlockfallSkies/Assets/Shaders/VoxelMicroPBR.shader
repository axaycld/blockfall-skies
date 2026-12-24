Shader "BlockfallSkies/VoxelMicroPBR"
{
    Properties
    {
        _Smoothness ("Smoothness", Range(0, 1)) = 0.62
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
                // Alpha < 0.95 = HDR emissive glow voxel (drives real URP ACES Bloom!)
                if (IN.color.a < 0.95)
                {
                    float glowBoost = lerp(1.6, 4.4, saturate((0.95 - IN.color.a) / 0.90));
                    half3 emCol = IN.color.rgb * glowBoost;
                    // If alert mode is active on a seized citadel, shift cyan lights to crimson-orange
                    if (_AlertGlow > 0.01 && IN.color.b > IN.color.r * 1.1)
                    {
                        emCol = lerp(emCol, half3(3.8, 0.45, 0.18), _AlertGlow);
                    }
                    emCol = MixFog(emCol, IN.fogFactor);
                    return half4(emCol, 1.0);
                }

                Light mainLight = GetMainLight();
                float3 N = normalize(IN.normalWS);
                float3 L = normalize(mainLight.direction);
                float3 V = normalize(_WorldSpaceCameraPos - IN.posWS);
                float3 H = normalize(L + V);

                float ndl = saturate(dot(N, L));
                float ndv = saturate(dot(N, V));
                float specPow = lerp(16.0, 96.0, _Smoothness);
                float spec = pow(saturate(dot(N, H)), specPow) * _Smoothness * (0.45 + _Metallic * 0.75);

                // Crisp micro-bevel seam AO on each voxel face so every individual block reads clearly
                float2 d = min(IN.uv, 1.0 - IN.uv);
                float edge = min(d.x, d.y);
                float bevel = smoothstep(0.0, 0.11, edge);
                float ao = lerp(0.72, 1.0, bevel);

                // Subtle rim light from cool moonlight/storm sky so dark silhouettes pop cleanly
                float rim = pow(1.0 - ndv, 3.2) * 0.35;
                half3 rimCol = half3(0.32, 0.56, 0.92) * rim;

                // Hemispheric night lighting: warm golden city bounce from below, cool navy moonlight from above
                half3 cityBounce = half3(0.24, 0.18, 0.10) * saturate(-N.y * 0.65 + 0.35);
                half3 skyAmbient = half3(0.10, 0.15, 0.26) * saturate(N.y * 0.55 + 0.45);
                half3 diffuse = IN.color.rgb * (skyAmbient + cityBounce + mainLight.color * ndl * 1.25);
                half3 specular = mainLight.color * spec * lerp(half3(1.0, 1.0, 1.0), IN.color.rgb, _Metallic);

                half3 finalCol = (diffuse + specular) * ao + rimCol;

                // Seized Citadel angry red-orange underglow (Ref Image 2!)
                if (_AlertGlow > 0.01)
                {
                    float underMask = saturate(-N.y * 0.7 + 0.5);
                    finalCol += half3(2.4, 0.38, 0.12) * (_AlertGlow * underMask * 0.85);
                }

                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
