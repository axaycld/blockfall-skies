Shader "BlockfallSkies/Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/Atmos.hlsl"
            struct O { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            O V(float4 p : POSITION) { O o; o.cs = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            half4 F(O i) : SV_Target
            {
                float3 d = normalize(i.d);
                float3 c = SkyColor(d, 6);
                float s = dot(d, _AtSunDir);
                c += _AtSunCol * smoothstep(.99990, .99996, s) * 14 * step(0, d.y) * (1 - _AtParams.w);
                if (_AtParams.y > .01 && d.y > 0)
                {
                    float3 a = abs(d); float2 uv = a.y > max(a.x, a.z) ? d.xz / a.y : (a.x > a.z ? d.zy / a.x : d.xy / a.z);
                    float2 g = uv * 130, id = floor(g) + (a.x > a.z ? 300 : 0); float h = Hash21(id);
                    float2 o = frac(g) - .5 - .3 * (float2(Hash21(id + 7), Hash21(id + 13)) - .5);
                    float lum = dot(c, float3(.3, .5, .2));
                    c += step(.965, h) * exp(-dot(o, o) * 90) * (.4 + 1.6 * Hash21(id + 3)) * _AtParams.y * smoothstep(0, .25, d.y) * saturate(1 - lum * 9);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
