Shader "BlockfallSkies/VoxelMicroPBR"
{
    Properties
    {
        _Smoothness ("Smoothness", Range(0, 1)) = 0.56
        _Metallic ("Metallic", Range(0, 1)) = 0.35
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
                float2 uv2 : TEXCOORD1; // x = baked 3-neighbor corner AO, y = metallic rivet flag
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
                // Alpha < 0.95 = HDR warm windows, billboards, red beacons, eyes (exact Ref Image 2 glow!)
                if (IN.color.a < 0.95)
                {
                    float glowBoost = lerp(1.35, 3.15, saturate((0.95 - IN.color.a) / 0.90));
                    float winShade = lerp(0.78, 1.08, saturate(IN.uv.y * 0.65 + 0.35));
                    float2 we = min(IN.uv, 1.0 - IN.uv);
                    float winFrame = smoothstep(0.0, 0.07, min(we.x, we.y));
                    half3 emCol = IN.color.rgb * glowBoost * winShade * lerp(0.65, 1.0, winFrame);

                    if (_AlertGlow > 0.01 && IN.color.b > IN.color.r * 1.1)
                    {
                        emCol = lerp(emCol, half3(3.8, 0.45, 0.16), _AlertGlow);
                    }
                    emCol = lerp(unity_FogColor.rgb * 0.30, emCol, saturate(IN.fogFactor * 0.8 + 0.2));
                    return half4(emCol, 1.0);
                }

                Light mainLight = GetMainLight();
                float3 N = normalize(IN.normalWS);
                float3 L = normalize(mainLight.direction);
                float3 V = normalize(_WorldSpaceCameraPos - IN.posWS);
                float3 H = normalize(L + V);

                // Subtle concrete/metal surface grain & weathering (avoids smooth cartoon plastic)
                float grain = hash31(floor(IN.posWS * 3.5));
                float fineGrain = hash31(floor(IN.posWS * 12.0));
                float wear = lerp(0.88, 1.12, grain * 0.65 + fineGrain * 0.35);

                // Micro-bevel seam AO + subtle chamfer edge catch-light
                float2 d = min(IN.uv, 1.0 - IN.uv);
                float edge = min(d.x, d.y);
                float bevel = smoothstep(0.0, 0.09, edge);
                float edgeCatch = (smoothstep(0.05, 0.11, edge) - smoothstep(0.11, 0.18, edge)) * 0.22;

                // Subtle corner rivets on metallic aircraft & citadels
                float2 cornerDist = min(IN.uv, 1.0 - IN.uv);
                float rivet = 1.0 - smoothstep(0.10, 0.16, length(cornerDist - float2(0.14, 0.14))) * 0.26 * IN.aoMeta.y;

                // Crisp Cycles-style corner AO + bevel AO (not crushed black!)
                float cornerAO = lerp(0.50, 1.0, IN.aoMeta.x);
                float totalAO = cornerAO * lerp(0.68, 1.0, bevel) * rivet;

                float ndl = saturate(dot(N, L));
                float ndv = saturate(dot(N, V));
                float smoothVal = saturate(_Smoothness * lerp(0.75, 1.2, grain));
                float specPow = lerp(22.0, 92.0, smoothVal);
                float spec = pow(saturate(dot(N, H)), specPow) * smoothVal * (0.42 + _Metallic * 0.72);

                // Crisp moonlight rim light so aircraft & skyscrapers read sharply against the night sky
                float rim = pow(1.0 - ndv, 3.2) * 0.38;
                half3 rimCol = half3(0.42, 0.66, 1.0) * rim * saturate(N.y * 0.4 + 0.7);

                // Reference Image 2 signature warm golden-amber city street illumination radiating up onto buildings & C-130!
                float cityHeight = saturate(1.0 - IN.posWS.y / 185.0);
                float inCity = saturate(1.0 - length(IN.posWS.xz - float2(0.0, 600.0)) / 1550.0);
                float warmSideMask = saturate(-N.y * 0.65 + 0.55); // Hits undersides AND vertical walls!
                half3 cityBounce = half3(0.88, 0.58, 0.28) * warmSideMask * cityHeight * inCity * 0.72;

                // Real-time analytical lighting from the 6 Lattice Citadels (casts crisp blue plasma or red alert onto buildings!)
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
                        float atten = saturate(1.0 - dist / cPos.w);
                        atten = atten * atten;
                        float beamNdl = saturate(dot(N, toBeam / dist) * 0.72 + 0.28);
                        citadelLight += _CitadelCol[i].rgb * (atten * beamNdl * _CitadelCol[i].a * 1.25);
                    }
                }

                // Balanced nocturnal sky ambient (clearly readable like Ref Image 2, NEVER pitch-black!)
                half3 skyAmbient = lerp(half3(0.08, 0.11, 0.17), half3(0.20, 0.27, 0.40), saturate(N.y * 0.5 + 0.5));
                half3 albedo = IN.color.rgb * wear;
                half3 diffuse = albedo * (skyAmbient + cityBounce + citadelLight + mainLight.color * ndl * 1.15);
                half3 specular = (mainLight.color * spec + citadelLight * (spec * 0.55)) * lerp(half3(0.92, 0.95, 1.0), albedo, _Metallic);

                half3 finalCol = (diffuse + specular) * totalAO + rimCol + albedo * edgeCatch * totalAO;

                // Seized Citadel angry glowing red-orange underside & mechanical ribs (Ref Image 2!)
                if (_AlertGlow > 0.01)
                {
                    float underMask = saturate(-N.y * 0.75 + 0.55);
                    float cavityBoost = lerp(1.35, 0.80, IN.aoMeta.x);
                    finalCol += half3(3.0, 0.40, 0.10) * (_AlertGlow * underMask * cavityBoost * 0.95);
                }

                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
