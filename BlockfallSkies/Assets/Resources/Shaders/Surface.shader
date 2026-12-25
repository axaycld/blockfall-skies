Shader "BlockfallSkies/Surface"
{
    Properties
    {
        _BaseColor("Colour", Color) = (.5,.5,.5,1)
        _Color2("Camouflage colour", Color) = (.4,.4,.4,1)
        _Emission("Emission", Color) = (0,0,0,0)
        _Metallic("Metallic", Range(0,1)) = 0
        _Smoothness("Smoothness", Range(0,1)) = .4
        _Camo("Camouflage amount", Range(0,1)) = 0
        _Panel("Panel size (m), 0 = none", Float) = 0
        _Wear("Dirt and wear", Range(0,1)) = .3
        _Leafy("Foliage cut-out", Range(0,1)) = 0
        _Patch("Patchwork plates", Range(0,1)) = 0
        _VCol("Use vertex colour", Range(0,1)) = 0
        _Damage("Scorching", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
        #include "Include/Atmos.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _Color2, _Emission;
        float _Metallic, _Smoothness, _Camo, _Panel, _Wear, _Damage, _Leafy, _Patch, _VCol;
        CBUFFER_END
        #define BFS_CLIP_FN VoxelClip
        #include "Include/LitPasses.hlsl"
        // id is a whole number per block: hashing the block centre in metres gave every pixel its own value
        float VoxelGap(Varyings i, out float3 c, out float3 id, out float vx)
        {
            vx = i.uv.x > 5 ? round((i.uv.x - 10) * 1000) / 1000 : .5; id = floor(i.os / vx - i.on * .5 + 1e-3); c = (id + .5) * vx;
            return HoleDist(c) + (Hash21(id.xz * 3.7 + id.y * 9.1) - .5) * vx * 1.6;
        }
        void VoxelClip(Varyings i)
        {
            if (_HoleInfo.w < .5) return; float3 c, id; float vx; float gap = VoxelGap(i, c, id, vx); float j = (Hash21(id.yz * 5.3) - .5) * vx * 3;
            bool wing = (c.x + j < _HoleInfo.y || c.x + j > _HoleInfo.z) && c.z > _HoleInfo2.x;
            clip(gap < 0 || (_HoleInfo.w > 1.5 ? !wing : wing) ? -1 : 1);
        }
        // Models carry 10 + voxel size in uv.x. Everything is coloured per block so the pixels line up with the geometry.
        void Hook(Varyings i, inout SurfaceData s, inout float3 N)
        {
            if (_VCol > 0) { s.albedo = i.col.rgb; s.smoothness = .15; return; }
            float vx = i.uv.x > 5 ? i.uv.x - 10 : .5;
            float3 g = i.os / vx, cell = floor(g - i.on * .5), a = abs(i.on);
            float2 q = a.y > max(a.x, a.z) ? g.xz : (a.x > a.z ? g.zy : g.xy), id = floor(q + 1e-3), f = frac(q + 1e-3);
            float2 aa = fwidth(q) + 1e-4; float far = saturate(max(aa.x, aa.y) * 1.6 - .2);
            float side = a.y > max(a.x, a.z) ? 0 : (a.x > a.z ? 17 : 31), r = Hash21(id + side + cell.x * .37 + cell.y * 1.3 + cell.z * .71);
            float3 c = _BaseColor.rgb; float ao = i.col.r, sm = _Smoothness, me = _Metallic, line1 = 0, rivet = 0;
            if (_Camo > 0)
            {
                float2 w = (id + .5) * vx; float k = Fbm2(w * _Color2.a + side, 3) + .10 * (r - .5);
                c = k > .56 ? c * 1.75 + .03 : (k > .42 ? c : _Color2.rgb);
            }
            if (_Panel > 0)
            {
                float2 sz = float2(9, 6); float2 pq = q / sz; pq.x += .5 * floor(pq.y); float2 pid = floor(pq), pf = frac(pq) * sz, e = min(pf, sz - pf); float ph = Hash21(pid + side * 3.1 + 5);
                if (_Patch > 0)
                    c = ph < .30 ? float3(.30, .32, .34) : ph < .48 ? float3(.62, .63, .62) : ph < .68 ? float3(.36, .035, .03) : ph < .88 ? float3(.13, .125, .06) : float3(.42, .27, .07);
                else c *= .84 + .32 * ph;
                line1 = (1 - smoothstep(.10, .10 + max(aa.x, aa.y), min(e.x, e.y))) * (1 - far);
                float2 rv = abs(e - .75); float rd = max(rv.x, rv.y); rivet = (1 - smoothstep(.17, .17 + max(aa.x, aa.y), rd)) * (1 - far);
                me = lerp(me, .55, _Patch * step(.30, ph) * step(ph, .48)); sm += .12 * (ph - .5);
            }
            float edge = min(min(f.x, 1 - f.x), min(f.y, 1 - f.y)); edge = (1 - smoothstep(.03, .03 + max(aa.x, aa.y), edge)) * (1 - far);
            c *= lerp(.80 + .40 * r, 1, far * .6) * (1 - .16 * edge) * (1 - .55 * line1);
            c = lerp(c, c * 1.8 + .06, rivet * step(f.y, .5)); c *= 1 - .5 * rivet * step(.5, f.y);
            float dirt = Noise2((id + .5) * vx * .9 + side); c *= 1 - _Wear * .45 * smoothstep(.5, .95, dirt + (1 - ao) * .4);
            if (_Leafy > 0) { c *= .7 + .75 * r; c = lerp(c, c * float3(1.4, 1.1, .6), Noise2(i.ws.xz * .02)); }
            float burn = _Damage * step(.95 - .62 * _Damage, Noise2((id + .5) * vx * .8 + 40) * .7 + r * .3);
            c = lerp(c, float3(.012, .011, .01), burn); sm = lerp(sm, .1, burn); me *= 1 - burn;
            s.albedo = c; s.metallic = me; s.smoothness = sm; s.occlusion = ao; s.emission = _Emission.rgb * (.75 + .5 * r) * (1 - .3 * edge);
            s.albedo *= lerp(.75, 1, ao);
            if (_HoleInfo.w > .5)
            {
                // Charred, glowing rim around each hole and a dark interior seen through it
                float3 hc, hi; float hv; float gap = VoxelGap(i, hc, hi, hv), rim = saturate(1 - gap / (hv * 2.2)); s.albedo = lerp(s.albedo, .015, rim * .85); s.metallic *= 1 - rim;
                s.emission += float3(1, .28, .05) * 1.8 * rim * step(.80, Hash21(hi.xy * 7 + hi.z * 3.1));
                if (dot(N, _WorldSpaceCameraPos - i.ws) < 0) { N = -N; s.albedo *= .22; s.emission *= .4; }
            }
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
            #pragma fragment FragDepth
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
