Shader "BlockfallSkies/VoxelMicroPBR"
{
    Properties
    {
        _Smoothness ("Smoothness", Range(0, 1)) = 0.48
        _Metallic ("Metallic", Range(0, 1)) = 0.30
        _AlertGlow ("Alert Red Glow", Range(0, 1)) = 0.0
        _BevelStrength ("Bevel Seam Strength", Range(0, 1)) = 1.0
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
                // Alpha < 0.95 = ONLY true emissive light sources (windows, neon signs, beacons, drone eyes)
                if (IN.color.a < 0.95)
                {
                    float glowBoost = lerp(1.25, 2.85, saturate((0.95 - IN.color.a) / 0.90));
                    float winShade = lerp(0.75, 1.05, saturate(IN.uv.y * 0.65 + 0.35));
                    float2 we = min(IN.uv, 1.0 - IN.uv);
                    float winFrame = smoothstep(0.0, 0.08, min(we.x, we.y));
                    half3 emCol = IN.color.rgb * glowBoost * winShade * lerp(0.55, 1.0, winFrame);

                    if (_AlertGlow > 0.01 && IN.color.b > IN.color.r * 1.1)
                    {
                        emCol = lerp(emCol, half3(3.6, 0.40, 0.14), _AlertGlow);
                    }
                    emCol = lerp(unity_FogColor.rgb * 0.25, emCol, saturate(IN.fogFactor * 0.8 + 0.2));
                    return half4(emCol, 1.0);
                }

                // Physical nocturnal lighting: crisp directional moonlight + dark shadow sides (ZERO fake self-emission!)
                Light mainLight = GetMainLight();
                float3 N = normalize(IN.normalWS);
                float3 L = normalize(mainLight.direction);
                float3 V = normalize(_WorldSpaceCameraPos - IN.posWS);
                float3 H = normalize(L + V);

                // Subtle concrete/metal weathering grain
                float grain = hash31(floor(IN.posWS * 3.5));
                float fineGrain = hash31(floor(IN.posWS * 12.0));
                float wear = lerp(0.88, 1.10, grain * 0.65 + fineGrain * 0.35);

                // Micro-bevel seam AO + baked 3-neighbor corner AO (terrain sets _BevelStrength = 0 to remove giant grid lines!)
                float2 d = min(IN.uv, 1.0 - IN.uv);
                float bevel = smoothstep(0.0, 0.09, min(d.x, d.y));
                float2 cornerDist = min(IN.uv, 1.0 - IN.uv);
                float rivet = 1.0 - smoothstep(0.10, 0.16, length(cornerDist - float2(0.14, 0.14))) * 0.24 * IN.aoMeta.y;
                float bevelAO = lerp(1.0, lerp(0.68, 1.0, bevel), _BevelStrength);
                float totalAO = lerp(0.55, 1.0, IN.aoMeta.x) * bevelAO * rivet;

                // Strictly directional moonlight (shadow sides stay authentically dark!)
                float ndl = saturate(dot(N, L));
                float ndv = saturate(dot(N, V));
                float smoothVal = saturate(_Smoothness * lerp(0.75, 1.15, grain));
                float specPow = lerp(24.0, 96.0, smoothVal);
                float spec = pow(saturate(dot(N, H)), specPow) * smoothVal * (0.35 + _Metallic * 0.65) * step(0.01, ndl);

                // Very subtle moonlight grazing rim ONLY on moon-facing edges
                float rim = pow(1.0 - ndv, 4.0) * 0.14 * saturate(dot(N, L) + 0.25);
                half3 rimCol = mainLight.color * rim;

                // Realistic subtle warm streetlamp bounce STRICTLY on low undersides (< 55m) inside downtown
                float lowStreetMask = saturate(1.0 - IN.posWS.y / 55.0);
                float inDowntown = saturate(1.0 - length(IN.posWS.xz - float2(0.0, 700.0)) / 950.0);
                half3 streetBounce = half3(0.32, 0.20, 0.09) * saturate(-N.y * 0.8 + 0.15) * lowStreetMask * inDowntown;

                // Directional illumination from the 6 Lattice Citadel beams (NO fake wrap on back-facing walls!)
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
                        citadelLight += _CitadelCol[i].rgb * (atten * beamNdl * _CitadelCol[i].a * 0.95);
                    }
                }

                // Subtle neutral-warm sky ambient so olive-khaki camo & brick tones keep true colors (not cyan-tinted!)
                half3 skyAmbient = lerp(half3(0.055, 0.055, 0.068), half3(0.135, 0.150, 0.195), saturate(N.y * 0.5 + 0.5));
                half3 albedo = IN.color.rgb * wear;
                half3 diffuse = albedo * (skyAmbient + streetBounce + citadelLight * 0.55 + mainLight.color * ndl * 1.25);
                half3 specular = (mainLight.color * spec + citadelLight * (spec * 0.5)) * lerp(half3(0.90, 0.94, 1.0), albedo, _Metallic);

                half3 finalCol = (diffuse + specular) * totalAO + rimCol * totalAO;

                // Seized Citadel angry red-orange underglow (ONLY active when Citadel Three is hijacked!)
                if (_AlertGlow > 0.01)
                {
                    float underMask = saturate(-N.y * 0.75 + 0.50);
                    float cavityBoost = lerp(1.30, 0.75, IN.aoMeta.x);
                    finalCol += half3(2.8, 0.36, 0.09) * (_AlertGlow * underMask * cavityBoost * 0.95);
                }

                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
