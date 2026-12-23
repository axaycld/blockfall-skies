Shader "BlockfallSkies/VoxelFlatAO"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.78, 0.80, 0.83, 1)
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _EdgeAO ("Edge AO Strength", Range(0, 0.5)) = 0.22
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(half4, _BaseColor)
                UNITY_DEFINE_INSTANCED_PROP(half4, _EmissionColor)
                UNITY_DEFINE_INSTANCED_PROP(float, _EdgeAO)
            UNITY_INSTANCING_BUFFER_END(Props)

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 baseCol = UNITY_ACCESS_INSTANCED_PROP(Props, _BaseColor);
                half4 emisCol = UNITY_ACCESS_INSTANCED_PROP(Props, _EmissionColor);
                float edgeAO = UNITY_ACCESS_INSTANCED_PROP(Props, _EdgeAO);

                Light mainLight = GetMainLight();
                float ndl = saturate(dot(normalize(IN.normalWS), normalize(mainLight.direction)));
                // Crisp flat-shaded 3-step lighting + warm/cool ambient
                float lightBand = lerp(0.52, 1.08, ndl);

                // Subtle edge/crease AO on cube UV borders
                float2 d = min(IN.uv, 1.0 - IN.uv);
                float border = smoothstep(0.0, 0.14, min(d.x, d.y));
                float ao = lerp(1.0 - edgeAO, 1.0, border);

                half3 col = baseCol.rgb * lightBand * ao + emisCol.rgb;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
