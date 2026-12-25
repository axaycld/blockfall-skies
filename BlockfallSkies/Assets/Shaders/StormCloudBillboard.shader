Shader "BlockfallSkies/StormCloudBillboard"
{
    Properties
    {
        _MainTex ("Cloud Alpha Texture", 2D) = "white" {}
        _Tint ("Cloud Tint", Color) = (0.75, 0.85, 1.0, 0.82)
        _LightningBoost ("Lightning Flash Boost", Range(0, 4)) = 0.0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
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

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; float fogFactor : TEXCOORD1; };

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _LightningBoost;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                // Smooth volumetric billowing storm clouds (zero hollow edge rings!)
                float softAlpha = pow(saturate(tex.a), 1.45) * _Tint.a;
                float topLit = saturate(tex.r * 0.72 + IN.uv.y * 0.36);
                half3 darkUnder = half3(0.035, 0.055, 0.095);
                half3 litTop    = _Tint.rgb * 1.45;
                half3 col = lerp(darkUnder, litTop, topLit) * (1.0 + _LightningBoost * 1.65);
                // Electric blue-white inner cloud glow during sky lightning flashes (Ref Image 2!)
                col += half3(0.45, 0.72, 1.0) * (tex.r * _LightningBoost * 0.85);
                col = MixFog(col, IN.fogFactor);
                return half4(col, softAlpha);
            }
            ENDHLSL
        }
    }
}
