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
            // Half-width of a square centred on a direction, measured in tangent units
            float Square(float3 d, float3 a) { float3 t = normalize(cross(float3(0, 1, 0), a)), b = cross(a, t); return dot(d, a) > 0 ? max(abs(dot(d, t)), abs(dot(d, b))) : 9; }
            half4 F(O i) : SV_Target
            {
                // The sky is a shell of large flat blocks, each with one colour, seen from inside
                float3 d = normalize(i.d), a = abs(d); float m = max(a.x, max(a.y, a.z)); float3 q = d / m, k = (floor(q * 30) + .5) / 30;
                float3 id = floor(q * 30); if (a.x == m) { k.x = q.x; id.x = 77 * sign(d.x); } else if (a.y == m) { k.y = q.y; id.y = 99 * sign(d.y); } else { k.z = q.z; id.z = 55 * sign(d.z); }
                float r = Hash21(id.xz * 1.3 + id.y * 7.7), storm = step(1, _AtParams.x); float3 b = normalize(k);
                float3 c = SkyBase(d.y > .02 ? b : lerp(d, b, .3)) * (.955 + .09 * r) * lerp(1, .55, storm);
                float day = 1 - step(.5, _AtParams.w), up = step(0, d.y) * (1 - storm);
                float s = Square(d, _AtSunDir); c += _AtSunCol * day * up * (step(s, .030) * 12 + step(s, .046) * .7 + step(s, .068) * .3);
                float n = Square(d, _AtMoonDir); float3 mc = float3(2.2, 2.4, 2.8); c += (1 - day) * up * (step(n, .021) * mc * (.8 + .2 * step(.4, Hash21(floor(d.xy * 140)))) + step(n, .034) * .05 + step(n, .055) * .025);
                if (_AtParams.y > .01 && d.y > 0)
                {
                    float2 uv = a.y == m ? d.xz / a.y : (a.x == m ? d.zy / a.x : d.xy / a.z); float2 g = uv * 130, sid = floor(g) + (a.x > a.z ? 300 : 0); float2 o = abs(frac(g) - .5 - .3 * (float2(Hash21(sid + 7), Hash21(sid + 13)) - .5));
                    c += step(.965, Hash21(sid)) * step(max(o.x, o.y), .075) * (.3 + 1.3 * Hash21(sid + 3)) * _AtParams.y * smoothstep(0, .25, d.y) * saturate(1 - dot(c, float3(.3, .5, .2)) * 9);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
