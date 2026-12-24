Shader "BlockfallSkies/VoxelMicroPBR"
{
    Properties
    {
        _Smoothness ("Smoothness", Range(0, 1)) = 0.52
        _Metallic ("Metallic", Range(0, 1)) = 0.38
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
                float2 uv2 : TEXCOORD1; // x = baked 3-neighbor corner AO (0.35..1.0), y = surface metal/wear hint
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
            CBUFFER_END

            // Global dynamic Citadel light sources driven by CinematicVisuals (lights up city roofs & planes!)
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
                // Alpha < 0.95 = warm/neon HDR emissive voxel (cozy golden windows, billboards, red beacons, eyes)
                if (IN.color.a < 0.95)
                {
                    float glowBoost = lerp(1.15, 2.85, saturate((0.95 - IN.color.a) / 0.90));
                    // Subtle interior curtain/blinds texture variation inside lit windows so they never look like flat white squares!
                    float winShade = lerp(0.72, 1.08, saturate(IN.uv.y * 0.7 + 0.3));
                    float2 we = min(IN.uv, 1.0 - IN.uv);
                    float winFrame = smoothstep(0.0, 0.08, min(we.x, we.y));
                    half3 emCol = IN.color.rgb * glowBoost * winShade * lerp(0.55, 1.0, winFrame);

                    if (_AlertGlow > 0.01 && IN.color.b > IN.color.r * 1.1)
                    {
                        emCol = lerp(emCol, half3(3.6, 0.42, 0.14), _AlertGlow);
                    }
                    emCol = lerp(unity_FogColor.rgb * 0.25, emCol, saturate(IN.fogFactor * 0.75 + 0.25));
                    return half4(emCol, 1.0);
                }

                Light mainLight = GetMainLight();
                float3 N = normalize(IN.normalWS);
                float3 L = normalize(mainLight.direction);
                float3 V = normalize(_WorldSpaceCameraPos - IN.posWS);
                float3 H = normalize(L + V);

                // Micro-grain surface roughness & weathering noise (eliminates smooth plastic cartoon look!)
                float3 cellSample = floor(IN.posWS * 4.5);
                float grain = hash31(cellSample);
                float fineGrain = hash31(floor(IN.posWS * 16.0));
                float wear = lerp(0.86, 1.12, grain * 0.65 + fineGrain * 0.35);

                // Micro-bevel seam + corner rivet darkening on each voxel face
                float2 d = min(IN.uv, 1.0 - IN.uv);
                float edge = min(d.x, d.y);
                float bevel = smoothstep(0.0, 0.10, edge);
                float edgeHighlight = (smoothstep(0.06, 0.12, edge) - smoothstep(0.12, 0.19, edge)) * 0.18;

                // Subtle 4-corner bolt/rivet dots on metallic aircraft panels
                float2 cornerDist = min(IN.uv, 1.0 - IN.uv);
                float rivet = 1.0 - smoothstep(0.10, 0.16, length(cornerDist - float2(0.14, 0.14))) * 0.28 * IN.aoMeta.y;

                // Combine baked 3-neighbor Cycles-style corner AO + face bevel seam AO!
                float totalAO = IN.aoMeta.x * lerp(0.52, 1.0, bevel) * rivet;

                float ndl = saturate(dot(N, L));
                float ndv = saturate(dot(N, V));
                float smoothVal = saturate(_Smoothness * lerp(0.7, 1.25, grain));
                float specPow = lerp(24.0, 110.0, smoothVal);
                float spec = pow(saturate(dot(N, H)), specPow) * smoothVal * (0.40 + _Metallic * 0.75);

                // Cool moonlight rim catch-light along grazed edges
                float rim = pow(1.0 - ndv, 3.8) * 0.26;
                half3 rimCol = half3(0.24, 0.44, 0.80) * rim * saturate(N.y * 0.4 + 0.6);

                // Warm golden-amber city street illumination bouncing UP onto building lower walls & C-130 belly
                float cityHeight = saturate(1.0 - IN.posWS.y / 115.0);
                float cityRadius = saturate(1.0 - length(IN.posWS.xz) / 860.0);
                float streetLightPool = 0.65 + 0.35 * sin(IN.posWS.x * 0.08) * cos(IN.posWS.z * 0.08);
                half3 cityBounce = half3(0.68, 0.40, 0.16) * saturate(-N.y * 0.75 + 0.42) * cityHeight * cityRadius * streetLightPool;

                // Real-time analytical illumination from the Lattice Citadels (blue plasma beams & red seized citadel!)
                half3 citadelLight = half3(0.0, 0.0, 0.0);
                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float4 cPos = _CitadelPos[i];
                    if (cPos.w > 0.01)
                    {
                        // Horizontal distance to the vertical plasma beam column
                        float3 beamClosest = float3(cPos.x, clamp(IN.posWS.y, 0.0, cPos.y), cPos.z);
                        float3 toBeam = beamClosest - IN.posWS;
                        float dist = length(toBeam) + 1.0;
                        float atten = saturate(1.0 - dist / cPos.w);
                        atten = atten * atten;
                        float beamNdl = saturate(dot(N, toBeam / dist) * 0.75 + 0.25);
                        citadelLight += _CitadelCol[i].rgb * (atten * beamNdl * _CitadelCol[i].a);
                    }
                }

                // Deep, moody nocturnal base ambient (preserves dark charcoal roofs & military camo!)
                half3 skyAmbient = lerp(half3(0.02, 0.028, 0.052), half3(0.065, 0.095, 0.16), saturate(N.y * 0.5 + 0.5));
                half3 albedo = IN.color.rgb * wear;
                half3 diffuse = albedo * (skyAmbient + cityBounce + citadelLight + mainLight.color * ndl * 0.72);
                half3 specular = (mainLight.color * spec + citadelLight * (spec * 0.6)) * lerp(half3(0.85, 0.90, 1.0), albedo, _Metallic);

                half3 finalCol = (diffuse + specular) * totalAO + rimCol + albedo * edgeHighlight * totalAO;

                // Seized Citadel angry glowing red-orange underside & mechanical ribs (Ref Image 2!)
                if (_AlertGlow > 0.01)
                {
                    float underMask = saturate(-N.y * 0.75 + 0.55);
                    float cavityBoost = lerp(1.35, 0.75, IN.aoMeta.x);
                    finalCol += half3(2.8, 0.36, 0.09) * (_AlertGlow * underMask * cavityBoost * 0.95);
                }

                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
