Shader "BlockfallSkies/VoxelOcean"
{
    Properties
    {
        _DeepColor ("Deep Night Water", Color) = (0.018, 0.042, 0.088, 1)
        _ShallowColor ("Swell Crest Color", Color) = (0.036, 0.082, 0.155, 1)
        _SkyReflectColor ("Night Sky Sheen", Color) = (0.065, 0.115, 0.205, 1)
        _VoxelSize ("Water Voxel Size", Float) = 2.4
        _WaveSpeed ("Wave Speed", Float) = 0.75
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _SkyReflectColor;
                float _VoxelSize;
                float _WaveSpeed;
            CBUFFER_END

            float4 _CitadelPos[6];
            float4 _CitadelCol[6];

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float SwellHeight(float2 p, float t)
            {
                const float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                float h = vnoise(p * 0.020 + float2(t * 0.35, t * 0.22)) * 0.55;
                h += vnoise(mul(rot, p * 0.052) + float2(-t * 0.58, t * 0.34)) * 0.30;
                h += vnoise(mul(rot, mul(rot, p * 0.125)) + float2(t * 0.90, -t * 0.65)) * 0.15;
                return h;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.worldPos = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.worldPos);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;

                // Quantize world XZ into crisp micro-voxel water cells matching our VoxelMicroPBR art style!
                float2 cellId = floor(IN.worldPos.xz / _VoxelSize);
                float2 cellUV = frac(IN.worldPos.xz / _VoxelSize);
                float2 cellCenter = (cellId + 0.5) * _VoxelSize;

                // Subtle micro-bevel seam on each water voxel (fades out cleanly in distance to avoid aliasing!)
                float camDist = length(IN.worldPos.xz - _WorldSpaceCameraPos.xz);
                float nearMask = saturate(1.0 - (camDist - 120.0) / 380.0);
                float2 edgeD = min(cellUV, 1.0 - cellUV);
                float bevel = lerp(1.0, lerp(0.84, 1.0, smoothstep(0.0, 0.12, min(edgeD.x, edgeD.y))), nearMask);

                // Stepped per-voxel wave height + faceted flat normal per voxel tile!
                float hC = SwellHeight(cellCenter, t);
                float hX = SwellHeight(cellCenter + float2(_VoxelSize, 0.0), t);
                float hZ = SwellHeight(cellCenter + float2(0.0, _VoxelSize), t);
                float3 N = normalize(float3((hC - hX) * 1.15, 1.0, (hC - hZ) * 1.15));

                float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float ndv = saturate(dot(N, V));

                // Deep dark nocturnal navy water matching the harbor & bridges (stepped voxel tone!)
                float steppedH = floor(hC * 6.0) / 6.0;
                half3 waterBody = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate((steppedH - 0.25) * 1.7));

                // Restrained Fresnel sky sheen at grazing angles
                float fresnel = pow(1.0 - ndv, 4.2);
                half3 col = lerp(waterBody, _SkyReflectColor.rgb, fresnel * 0.55);

                // Crisp, subtle per-voxel moonlight glints (NO giant blurry neon smears!)
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float moonSpec = pow(saturate(dot(N, H)), 180.0) * 0.85;
                col += half3(0.60, 0.78, 1.0) * moonSpec;

                // Delicate voxel-glint reflections of the Lattice Citadel beams (restrained, tight & crisp!)
                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float4 cPos = _CitadelPos[i];
                    if (cPos.w > 0.01)
                    {
                        float3 toCit = normalize(float3(cPos.x - cellCenter.x, cPos.y * 0.45, cPos.z - cellCenter.y));
                        float3 hCit = normalize(toCit + V);
                        float dHoriz = length(cellCenter - cPos.xz);
                        float atten = saturate(1.0 - dHoriz / 1200.0);
                        atten = atten * atten;
                        float beamSpec = pow(saturate(dot(N, hCit)), 240.0) * 0.55;
                        float subtlePool = pow(saturate(dot(N, hCit)), 32.0) * 0.08;
                        col += _CitadelCol[i].rgb * ((beamSpec + subtlePool) * atten * _CitadelCol[i].a);
                    }
                }

                // Subtle warm pinpoint city reflections on the harbor bay (strictly low intensity!)
                float3 R = reflect(-V, N);
                float2 toCity = normalize(float2(0.0, 820.0) - cellCenter + float2(0.001, 0.001));
                float cityAlign = pow(saturate(dot(normalize(R.xz), toCity)), 18.0);
                float cityProx = saturate(1.0 - length(cellCenter - float2(0.0, 620.0)) / 1400.0);
                col += half3(0.55, 0.36, 0.16) * (cityAlign * cityProx * fresnel * 0.28);

                // Crisp voxel bevel seam darkening + subtle pale crest sparkle
                col *= bevel;
                float crest = smoothstep(0.76, 0.90, hC) * 0.08;
                col += half3(0.32, 0.48, 0.65) * crest;

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
