Shader "BlockfallSkies/VoxelSeaMist"
{
    Properties
    {
        _TintColor ("Mist Color", Color) = (0.14, 0.22, 0.34, 1.0)
        _Opacity ("Opacity", Range(0.0, 0.6)) = 0.22
        _ScrollSpeed ("Drift Speed", Float) = 0.04
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor;
                float _Opacity;
                float _ScrollSpeed;
            CBUFFER_END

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

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.posWS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Soft radial falloff so mist sheets have ZERO visible quad edges
                float2 centered = IN.uv * 2.0 - 1.0;
                float radial = saturate(1.0 - dot(centered, centered));
                radial = radial * radial;

                // Slowly drifting layered wisps
                float t = _Time.y * _ScrollSpeed;
                float n1 = vnoise(IN.posWS.xz * 0.0045 + float2(t, t * 0.35));
                float n2 = vnoise(IN.posWS.xz * 0.0110 + float2(-t * 1.4, t * 0.55));
                float wisp = smoothstep(0.28, 0.82, n1 * 0.65 + n2 * 0.35);

                // Subtle soft fade very close to camera so flying through fog feels silky
                float camDist = length(IN.posWS - _WorldSpaceCameraPos);
                float nearFade = smoothstep(25.0, 160.0, camDist);

                float alpha = radial * wisp * _Opacity * nearFade;
                half3 col = MixFog(_TintColor.rgb, IN.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
