Shader "BlockfallSkies/Ground"
{
    Properties
    {
        _Dummy("unused", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Back
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "Include/Atmos.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Dummy;
        CBUFFER_END
        #include "Include/LitPasses.hlsl"
        // Vertex colour: r city, g airfield paving. The road grid matches CityBuilder (130 x 100 m, avenue every 4th).
        float2 RoadDist(float2 p, out float2 id, out float2 hw)
        {
            float2 pitch = float2(130, 100); float2 q = p / pitch; id = floor(q + .5);
            hw = float2(fmod(abs(id.x), 4) < .5 ? 13 : 7.5, fmod(abs(id.y), 4) < .5 ? 13 : 7.5);
            return abs(q - id) * pitch;
        }
        float3 Traffic(float along, float across, float hw, float id, float aa)
        {
            float side = sign(across), lane = abs(abs(across) - hw * .45);
            float v = 13 + 5 * Hash21(float2(id, side)); float x = along * side - _Time.y * v;
            float cell = floor(x / 46); float r = Hash21(float2(cell, id * 3 + side));
            float dx = abs(frac(x / 46) * 46 - 8 - 28 * r); float w = max(.9, aa * .8);
            float k = step(r, .62) * exp(-dx * dx / (w * w * 3)) * exp(-lane * lane / (w * w)) * min(1, 1.6 / w);
            float beam = step(r, .62) * exp(-lane * lane / 6) * saturate(1 - abs(dx - 9) / 9) * .05;
            return (side > 0 ? float3(1, .93, .78) : float3(1, .07, .03)) * k * 4 + float3(1, .9, .7) * beam;
        }
        void Hook(Varyings i, inout SurfaceData s, inout float3 N)
        {
            float2 p = i.ws.xz; float dist = distance(i.ws, _WorldSpaceCameraPos), wall = step(N.y, .5);
            float2 fp = wall > 0 ? float2(abs(N.x) > .5 ? p.y : p.x, i.ws.y) : p; float px = i.col.r > .5 ? 1 : 2;
            float2 bg = fp / px + 1e-3, bp = (floor(bg) + .5) * px, bf = frac(bg), ba = fwidth(bg) + 1e-4; float bfar = saturate(max(ba.x, ba.y) * 1.4 - .2), br = lerp(Hash21(floor(bg) + 7), .5, bfar);
            float bedge = min(min(bf.x, 1 - bf.x), min(bf.y, 1 - bf.y)); bedge = (1 - smoothstep(.03, .03 + max(ba.x, ba.y), bedge)) * (1 - bfar);
            float n1 = Fbm2(bp * .012, 4), n2 = saturate(Fbm2(bp * .11, 3) + (br - .5) * .55), n3 = br;
            float slope = max(i.col.b, wall * .22);
            float3 grass = lerp(float3(.075, .10, .035), float3(.14, .135, .06), n1) * (.65 + .6 * n2);
            float forest = smoothstep(.45, .62, n1) * smoothstep(14, 40, i.ws.y) * (1 - wall); grass = lerp(grass, float3(.028, .05, .02) * (.6 + .9 * n2), forest);
            float3 rock = lerp(float3(.15, .14, .135), float3(.29, .275, .26), Fbm2(float2(bp.x * .3, floor(i.ws.y / 4) * 4) * .08, 3)) * (.8 + .4 * br);
            float3 sand = lerp(float3(.38, .32, .22), float3(.48, .42, .31), n2);
            float3 c = lerp(grass, rock, smoothstep(.16, .34, slope + (n2 - .5) * .16));
            c = lerp(c, float3(.72, .75, .8), smoothstep(620, 780, i.ws.y + 160 * n1) * smoothstep(.5, .25, slope));
            c = lerp(sand, c, smoothstep(2.2, 4.6, i.ws.y + n2 * 1.5)); c *= lerp(.45, 1, smoothstep(-.4, 1.2, i.ws.y));
            float sm = .08 + .3 * (1 - smoothstep(-.4, 1.2, i.ws.y));
            float air = smoothstep(.4, .6, i.col.g);
            float2 sl = abs(frac(p / 7.5) - .5); float seam = smoothstep(.485, .5, max(sl.x, sl.y)) * saturate(1 - dist / 500);
            c = lerp(c, float3(.24, .24, .23) * (.75 + .5 * n2) * (1 - .4 * seam), air); sm = lerp(sm, .25, air);
            float urban = smoothstep(.35, .65, i.col.r + (n2 - .5) * .1);
            if (urban > .001)
            {
                float2 id, hw; float2 d = RoadDist(p, id, hw); float aa = max(fwidth(p.x), fwidth(p.y)) + .01;
                float2 on = 1 - smoothstep(hw - aa, hw + aa, d); float road = max(on.x, on.y), cross = on.x * on.y;
                float walk = max(1 - smoothstep(hw.x + 4 - aa, hw.x + 4 + aa, d.x), 1 - smoothstep(hw.y + 4 - aa, hw.y + 4 + aa, d.y));
                float2 blk = floor(p / float2(130, 100)); float bh = Hash21(blk + 9);
                float3 yard = lerp(float3(.19, .185, .175), grass * 1.1, step(bh, .35)) * (.7 + .6 * n2);
                float3 u = lerp(yard, float3(.27, .265, .255) * (.85 + .3 * n3), walk);
                float3 asphalt = float3(.045, .046, .05) * (.75 + .5 * n2 + .15 * n3);
                u = lerp(u, asphalt, road);
                float fadeMarks = saturate(1.2 - aa * 2.2) * (1 - cross);
                float mark = on.x * (step(d.x, .16) + step(abs(d.x - hw.x * .5), .11) * step(frac(p.y / 9), .4)) + on.y * (step(d.y, .16) + step(abs(d.y - hw.y * .5), .11) * step(frac(p.x / 9), .4));
                float zebra = saturate(on.x * step(abs(d.y - hw.y - 2.4), 1.5) * step(frac(p.x / 1.2), .5) + on.y * step(abs(d.x - hw.x - 2.4), 1.5) * step(frac(p.y / 1.2), .5));
                u = lerp(u, .55, saturate(mark + zebra) * fadeMarks * .8);
                c = lerp(c, u, urban); sm = lerp(sm, lerp(.18, .42 + .35 * smoothstep(.5, .7, n1), road), urban);
                float night = _AtParams.w * (1 - _Blackout) * urban;
                float2 lp = float2(frac(p.x / 32.5) - .5, frac(p.y / 33.33) - .5) * float2(32.5, 33.33);
                float2 q1 = float2(d.x - hw.x - .5, lp.y), q2 = float2(d.y - hw.y - .5, lp.x);
                float lamp = max(exp(-dot(q1, q1) / 60), exp(-dot(q2, q2) / 60)); lamp = lerp(lamp, .13, saturate(aa * .06));
                float head = max(exp(-dot(q1, q1) / max(.2, aa * aa * .4)), exp(-dot(q2, q2) / max(.2, aa * aa * .4))) * min(1, 2.4 / aa);
                s.emission += c * float3(1, .60, .27) * lamp * 5.5 * night + float3(1, .66, .32) * head * 2.6 * night;
                float2 sg = p - id * float2(130, 100);
                float3 car = on.x * (1 - on.y) * Traffic(p.y, sg.x, hw.x, id.x, aa) + on.y * (1 - on.x) * Traffic(p.x, sg.y, hw.y, id.y + 500, aa);
                s.emission += car * urban * smoothstep(.05, .5, _AtParams.w) * lerp(1, .15, _Blackout);
            }
            c *= 1 - .14 * bedge * (1 - air) * (1 - wall * .4); s.albedo = c; s.smoothness = sm; s.metallic = 0; s.occlusion = .85 + .15 * n2;
        }
        ENDHLSL
        Pass
        {
            Name "Forward" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragNull
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragNull
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragNormals
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
