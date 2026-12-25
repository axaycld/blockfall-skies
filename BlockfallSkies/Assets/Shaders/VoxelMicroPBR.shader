Shader "BlockfallSkies/VoxelMicroPBR"
{
    Properties
    {
        _Smoothness ("Smoothness", Range(0, 1)) = 0.50
        _Metallic ("Metallic", Range(0, 1)) = 0.28
        _AlertGlow ("Alert Red Glow", Range(0, 1)) = 0.0
        _BevelStrength ("Bevel Seam Strength", Range(0, 1)) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        // =====================================================================
        // PASS 1: FULL URP FORWARD+ PBR LIT + REAL SHADOWS + REAL URP SSAO
        // =====================================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 posWS : TEXCOORD1;
                float4 color : COLOR;
                float2 uv : TEXCOORD2;
                float2 aoMeta : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            CBUFFER_START(UnityPerMaterial)
                float _Smoothness;
                float _Metallic;
                float _AlertGlow;
                float _BevelStrength;
            CBUFFER_END

            float4 _CitadelPos[6];
            float4 _CitadelCol[6];

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                OUT.aoMeta = float2(IN.uv2.x > 0.01 ? IN.uv2.x : 1.0, IN.uv2.y);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Emissive voxels (alpha < 0.95): glowing warm windows, neon signs, beacons, engine flares
                if (IN.color.a < 0.95)
                {
                    float glowBoost = lerp(1.35, 3.20, saturate((0.95 - IN.color.a) / 0.90));
                    float winShade = lerp(0.76, 1.08, saturate(IN.uv.y * 0.65 + 0.35));
                    float2 we = min(IN.uv, 1.0 - IN.uv);
                    float winFrame = smoothstep(0.0, 0.08, min(we.x, we.y));
                    half3 emCol = IN.color.rgb * glowBoost * winShade * lerp(0.55, 1.0, winFrame);

                    if (_AlertGlow > 0.01 && IN.color.b > IN.color.r * 1.1)
                    {
                        emCol = lerp(emCol, half3(4.0, 0.42, 0.14), _AlertGlow);
                    }
                    emCol = lerp(unity_FogColor.rgb * 0.25, emCol, saturate(IN.fogFactor * 0.82 + 0.18));
                    return half4(emCol, 1.0);
                }

                float3 N = normalize(IN.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos - IN.posWS);
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionHCS);

                // Real Unity 6 URP Screen-Space Ambient Occlusion (SSAO) combined with baked 3-neighbor voxel AO!
                AmbientOcclusionFactor ssao = GetScreenSpaceAmbientOcclusion(screenUV);

                // Subtle concrete/metal surface grain
                float grain = hash31(floor(IN.posWS * 3.5));
                float fineGrain = hash31(floor(IN.posWS * 12.0));
                float wear = lerp(0.88, 1.10, grain * 0.65 + fineGrain * 0.35);

                // Micro-bevel seam AO + metallic corner rivets (terrain sets _BevelStrength = 0)
                float2 d = min(IN.uv, 1.0 - IN.uv);
                float bevel = smoothstep(0.0, 0.09, min(d.x, d.y));
                float rivet = 1.0 - smoothstep(0.10, 0.16, length(d - float2(0.14, 0.14))) * 0.24 * IN.aoMeta.y;
                float bevelAO = lerp(1.0, lerp(0.70, 1.0, bevel), _BevelStrength);
                float bakedAO = lerp(0.52, 1.0, IN.aoMeta.x) * bevelAO * rivet;
                float indirectAO = bakedAO * ssao.indirectAmbientOcclusion;
                float directAO   = lerp(0.72, 1.0, bakedAO) * ssao.directAmbientOcclusion;

                float smoothVal = saturate(_Smoothness * lerp(0.75, 1.18, grain));
                float specPow = lerp(24.0, 96.0, smoothVal);
                half3 albedo = IN.color.rgb * wear;
                half3 specTint = lerp(half3(0.92, 0.95, 1.0), albedo, _Metallic);

                // 1) Main Directional Moonlight WITH REAL-TIME CASCADED SHADOWS!
                float4 shadowCoord = TransformWorldToShadowCoord(IN.posWS);
                Light mainLight = GetMainLight(shadowCoord);
                float ndl = saturate(dot(N, mainLight.direction));
                float3 H = normalize(mainLight.direction + V);
                float spec = pow(saturate(dot(N, H)), specPow) * smoothVal * (0.38 + _Metallic * 0.65) * step(0.01, ndl);
                float mainAtten = mainLight.distanceAttenuation * mainLight.shadowAttenuation;

                half3 directDiffuse = albedo * mainLight.color * (ndl * mainAtten * 1.15);
                half3 directSpec    = mainLight.color * (spec * mainAtten) * specTint;

                // 2) FULL UNITY 6 URP FORWARD+ ADDITIONAL REAL-TIME POINT/SPOT LIGHTS!
                // Renders warm street-canyon pools, neon cyan/pink signs, hangar lamps & Citadel lights!
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = IN.posWS;
                    inputData.normalizedScreenSpaceUV = screenUV;

                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light addLight = GetAdditionalLight(lightIndex, IN.posWS, half4(1, 1, 1, 1));
                        float addNdl = saturate(dot(N, addLight.direction));
                        float addAtten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                        float3 addH = normalize(addLight.direction + V);
                        float addSpec = pow(saturate(dot(N, addH)), specPow * 0.75) * smoothVal * 0.45 * step(0.01, addNdl);

                        directDiffuse += albedo * addLight.color * (addNdl * addAtten);
                        directSpec    += addLight.color * (addSpec * addAtten) * specTint;
                    LIGHT_LOOP_END
                #endif

                // 3) Analytical Long-Range Lattice Citadel Plasma Beam Radiance (visible across the entire skyline!)
                half3 citadelLight = half3(0.0, 0.0, 0.0);
                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float4 cPos = _CitadelPos[i];
                    if (cPos.w > 0.01)
                    {
                        float3 beamClosest = float3(cPos.x, clamp(IN.posWS.y, 0.0, cPos.y), cPos.z);
                        float3 toBeam = beamClosest - IN.posWS;
                        float dist = length(toBeam) + 1.0;
                        float atten = saturate(1.0 - dist / (cPos.w * 0.85));
                        atten = atten * atten;
                        float beamNdl = saturate(dot(N, toBeam / dist));
                        citadelLight += _CitadelCol[i].rgb * (atten * beamNdl * _CitadelCol[i].a * 0.65);
                    }
                }
                directDiffuse += albedo * citadelLight;

                // 4) Moody nocturnal sky ambient + subtle street-level bounce + moonlit grazing rim
                float ndv = saturate(dot(N, V));
                float rim = pow(1.0 - ndv, 3.8) * 0.16 * saturate(dot(N, mainLight.direction) + 0.3);
                half3 skyAmbient = lerp(half3(0.045, 0.048, 0.062), half3(0.115, 0.135, 0.185), saturate(N.y * 0.5 + 0.5));
                float lowStreet = saturate(1.0 - IN.posWS.y / 65.0) * saturate(1.0 - length(IN.posWS.xz - float2(0.0, 720.0)) / 980.0);
                half3 streetBounce = half3(0.42, 0.25, 0.11) * saturate(-N.y * 0.75 + 0.25) * lowStreet;

                half3 indirectCol = albedo * (skyAmbient + streetBounce) * indirectAO;
                half3 finalCol = indirectCol + (directDiffuse + directSpec) * directAO + mainLight.color * (rim * indirectAO);

                // Seized Citadel angry glowing HDR red-orange underside (Ref Image 2!)
                if (_AlertGlow > 0.01)
                {
                    float underMask = saturate(-N.y * 0.75 + 0.52);
                    float cavityBoost = lerp(1.35, 0.78, IN.aoMeta.x);
                    finalCol += half3(3.2, 0.42, 0.10) * (_AlertGlow * underMask * cavityBoost * 0.95);
                }

                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 2: REAL SHADOW CASTER (enables crisp moonlight shadows!)
        // =====================================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct ShadowAttr
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct ShadowVary
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVary ShadowVert(ShadowAttr IN)
            {
                ShadowVary OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowFrag(ShadowVary IN) : SV_Target { return 0; }
            ENDHLSL
        }

        // =====================================================================
        // PASS 3: DEPTH ONLY (required for URP Depth Texture)
        // =====================================================================
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DepthAttr { float4 positionOS : POSITION; };
            struct DepthVary { float4 positionCS : SV_POSITION; };

            DepthVary DepthVert(DepthAttr IN)
            {
                DepthVary OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half DepthFrag(DepthVary IN) : SV_Target { return IN.positionCS.z; }
            ENDHLSL
        }

        // =====================================================================
        // PASS 4: DEPTH NORMALS (required for REAL URP SSAO on every voxel!)
        // =====================================================================
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormVert
            #pragma fragment DepthNormFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DNAttr
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct DNVary
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            DNVary DepthNormVert(DNAttr IN)
            {
                DNVary OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            half4 DepthNormFrag(DNVary IN) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(IN.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
