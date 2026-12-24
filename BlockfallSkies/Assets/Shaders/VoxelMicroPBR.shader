Shader "BlockfallSkies/VoxelMicroPBR"
{
    Properties
    {
        _Smoothness ("Smoothness", Range(0, 1)) = 0.65
        _Metallic ("Metallic", Range(0, 1)) = 0.45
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
                    float glowBoost = lerp(1.7, 4.6, saturate((0.95 - IN.color.a) / 0.90));
                    half3 emCol = IN.color.rgb * glowBoost;
                    if (_AlertGlow > 0.01 && IN.color.b > IN.color.r * 1.1)
                    {
                        emCol = lerp(emCol, half3(4.2, 0.45, 0.16), _AlertGlow);
                    }
                    // Emissive lights pierce through night fog more strongly than dark surfaces (massive scale cue!)
                    emCol = lerp(unity_FogColor.rgb * 0.45, emCol, saturate(IN.fogFactor * 0.65 + 0.35));
                    return half4(emCol, 1.0);
                }

                Light mainLight = GetMainLight();
                float3 N = normalize(IN.normalWS);
                float3 L = normalize(mainLight.direction);
                float3 V = normalize(_WorldSpaceCameraPos - IN.posWS);
                float3 H = normalize(L + V);

                float ndl = saturate(dot(N, L));
                float ndv = saturate(dot(N, V));
                float specPow = lerp(20.0, 110.0, _Smoothness);
                float spec = pow(saturate(dot(N, H)), specPow) * _Smoothness * (0.45 + _Metallic * 0.85);

                // Crisp micro-bevel seam AO on each voxel face
                float2 d = min(IN.uv, 1.0 - IN.uv);
                float edge = min(d.x, d.y);
                float bevel = smoothstep(0.0, 0.11, edge);
                float ao = lerp(0.70, 1.0, bevel);

                // Cool moonlit rim light so dark metal silhouettes pop cleanly against the night sky
                float rim = pow(1.0 - ndv, 3.0) * 0.42;
                half3 rimCol = half3(0.30, 0.58, 0.98) * rim * saturate(N.y * 0.5 + 0.7);

                // Height-attenuated warm golden city under-bounce (strong near city streets, fades high in sky)
                float cityHeightFactor = saturate(1.0 - IN.posWS.y / 220.0);
                float cityDistFactor = saturate(1.0 - length(IN.posWS.xz) / 950.0);
                half3 cityBounce = half3(0.42, 0.28, 0.13) * saturate(-N.y * 0.75 + 0.35) * cityHeightFactor * cityDistFactor;

                // Deep nocturnal ambient with strong top/bottom contrast (avoids flat toy-plastic look)
                half3 skyAmbient = lerp(half3(0.04, 0.06, 0.11), half3(0.14, 0.21, 0.36), saturate(N.y * 0.5 + 0.5));
                half3 diffuse = IN.color.rgb * (skyAmbient + cityBounce + mainLight.color * ndl * 1.35);
                half3 specular = mainLight.color * spec * lerp(half3(1.0, 1.0, 1.0), IN.color.rgb, _Metallic);

                // Subtle cyan sky-bounce from the overhead Lattice beams
                half3 latticeBounce = half3(0.06, 0.18, 0.28) * saturate(N.y) * cityDistFactor;

                half3 finalCol = (diffuse + specular + latticeBounce) * ao + rimCol;

                // Seized Citadel angry red-orange underglow
                if (_AlertGlow > 0.01)
                {
                    float underMask = saturate(-N.y * 0.7 + 0.55);
                    finalCol += half3(2.8, 0.42, 0.12) * (_AlertGlow * underMask * 0.95);
                }

                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
