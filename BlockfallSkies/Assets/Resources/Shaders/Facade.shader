Shader "BlockfallSkies/Facade"
{
    Properties
    {
        _WindowGlow("Window brightness", Float) = 2.2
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
        float _WindowGlow;
        CBUFFER_END
        #define BFS_VERT_FN FallVert
        #define BFS_CLIP_FN WallClip
        float4 _Falls[32]; float _FallCount;      // collapsing buildings: seed, metres sunk, lean x, lean z
        #include "Include/LitPasses.hlsl"
        void FallVert(inout Attributes v)
        {
            int n = (int)_FallCount; for (int k = 0; k < n; k++) if (abs(v.uv1.x - _Falls[k].x) < 1e-6) { v.pos.xz += max(0, v.pos.y - 5) * _Falls[k].zw; v.pos.y -= _Falls[k].y; }
        }
        float WallGap(Varyings i) { float3 c = floor(i.os - i.on * .5 + 1e-3) + .5; return HoleDist(c) + (Hash21(c.xz * 1.7 + c.y * 3.1) - .5) * 2.4; }
        void WallClip(Varyings i) { if (_HoleInfo.x > .5) clip(WallGap(i)); }
        // uv = metres along wall / height, uv1 = (seed, style). style: 0 punched windows, 1 curtain wall, 2 ribbon, 3 warehouse, 4 roof, 5 light, 6 plain, 7 billboard
        float Rect(float2 f, float2 lo, float2 hi, float2 aa) { float2 e = smoothstep(lo - aa, lo + aa, f) * (1 - smoothstep(hi - aa, hi + aa, f)); return e.x * e.y; }
        void Wall(Varyings i, inout SurfaceData s, inout float3 N)
        {
            // The seed is snapped so that rounding in the rasteriser cannot give neighbouring pixels of one window different answers
            float style = floor(i.uv.w + .5), seed = (floor(i.uv.z * 4096) + .5) / 4096; float3 tint = i.col.rgb;
            if (dot(N, _WorldSpaceCameraPos - i.ws) < 0)
            {
                // Inside of a broken building: bare concrete, floor slabs and a few rooms still lit
                N = -N; float fl = frac(i.os.y / 3.5), slab = step(fl, .16); float2 rm = floor(float2((i.os.x + i.os.z) / 4, i.os.y / 3.5));
                s.albedo = lerp(.05, .22, slab) * (.8 + .4 * Hash21(floor(i.os.xz + i.os.y))); s.smoothness = .1; s.emission = float3(1, .5, .16) * .5 * (1 - slab) * step(.78, Hash21(rm + seed * 31)); return;
            }
            float2 m = style == 4 ? i.ws.xz : i.uv.xy; float px = style == 4 ? 1 : .5;       // block size in metres
            float2 g = m / px + 1e-3, id = floor(g), ff = frac(g), ga = fwidth(g) + 1e-4; float far = saturate(max(ga.x, ga.y) * 1.4 - .2);
            float r = Hash21(id + seed * 91), big = Hash21(floor(id / float2(8, 3) + float2(.5 * fmod(abs(floor(id.y / 3)), 2), 0)) + seed * 57);
            float edge = min(min(ff.x, 1 - ff.x), min(ff.y, 1 - ff.y)); edge = (1 - smoothstep(.04, .04 + max(ga.x, ga.y), edge)) * (1 - far);
            s.albedo = tint * lerp((.84 + .32 * r) * (.88 + .24 * big), 1, far * .7) * (1 - .14 * edge); s.smoothness = .15; s.metallic = 0;
            float dark = step(frac(seed * 7.77), _Blackout * 1.02);
            float ground = saturate(1 - (i.ws.y - 5) / 14);
            float3 street = float3(1, .62, .3) * ground * .10 * _AtParams.w * (1 - _Blackout);
            if (style == 5) { s.emission = tint * 5 * (.8 + .4 * r) * (1 - dark * .97); s.albedo = tint * .2; return; }
            if (style == 7)
            {
                float2 c = floor(i.uv.xy / .8); float pic = step(.45, Hash21(floor(c / 2) + seed * 31)) * step(.3, Hash21(c + seed * 77));
                float3 ink = .55 + .45 * cos(6.28 * (seed * 5 + float3(.05, .38, .70)));
                s.albedo = .03; s.emission = lerp(tint, ink, pic) * (2.4 + .5 * step(.92, frac(_Time.y * .11 + seed))) * (1 - dark * .97) * lerp(.35, 1, _AtParams.w); return;
            }
            if (style == 4) { s.smoothness = .1; return; }
            if (style == 6) { s.emission = s.albedo * street; return; }
            // Window bays are whole blocks: size and opening in metres
            float2 bay = style == 1 ? float2(2, 4) : style == 2 ? float2(8, 3.5) : style == 3 ? float2(8, 8) : float2(3, 3.5);
            float4 o = style == 1 ? float4(.5, .5, 2, 4) : style == 2 ? float4(.5, 1, 7.5, 3) : style == 3 ? float4(1.5, 5, 6.5, 7) : (frac(seed * 13) < .5 ? float4(.5, 1, 2.5, 3) : float4(1, 1, 2, 3));
            float shop = step(i.uv.y, 4.5) * step(style, 2); if (shop > 0) { bay = float2(6, 4.5); o = float4(.5, .5, 5.5, 3.5); }
            float2 q = i.uv.xy / bay, wid = shop > 0 ? float2(floor(q.x), -1) : floor(q), f = frac(q) * bay, wa = fwidth(i.uv.xy) * .5 + 1e-4;
            float wfar = saturate(max(fwidth(q).x, fwidth(q).y) * 1.3 - .25), area = (o.z - o.x) * (o.w - o.y) / (bay.x * bay.y);
            float win = lerp(Rect(f, o.xy, o.zw, wa), area, wfar);
            float mull = style == 2 || shop > 0 ? step(frac(f.x / 2), .12) * (1 - wfar) : 0;
            float h = Hash21(wid + seed * 517), h2 = Hash21(wid.yx * 1.7 + seed * 131), floorLit = Hash21(float2(wid.y, seed * 77));
            float p = style == 1 || style == 2 ? .10 + .45 * step(.8, floorLit) : style == 3 ? .16 : .26; if (shop > 0) p = .6;
            float lit = lerp(step(h, p), p, wfar) * (1 - dark) * smoothstep(.12, .5, _AtParams.w);
            float3 warm = lerp(float3(1, .66, .18), float3(1, .80, .36), h2); warm = lerp(warm, float3(.45, .85, 1), step(.9, h2)); if (shop > 0) warm = lerp(warm, .55 + .45 * cos(6.28 * (h2 + float3(0, .33, .67))), .4);
            float pane = lerp(.8 + .35 * Hash21(id + 3), 1, far) * (.45 + .75 * h2);
            float3 glass = lerp(float3(.02, .03, .042), tint * .14, .5) * (.8 + .5 * r);
            win *= 1 - mull; s.albedo = lerp(s.albedo, glass, win); s.smoothness = lerp(s.smoothness, .8, win); s.metallic = .2 * win;
            float sill = Rect(f, float2(o.x - .5, o.y - .5), float2(o.z + .5, o.y), wa) * (1 - wfar) * (style == 0 ? 1 : 0); s.albedo *= 1 + sill * .4;
            float top = Rect(f, float2(o.x, o.w - .5), o.zw, wa) * (1 - wfar); s.albedo *= 1 - .5 * top * win;      // shadowed lintel gives the window depth
            s.emission = win * lit * warm * pane * (1 - .35 * top) * _WindowGlow + s.albedo * street * 4;
            s.occlusion = lerp(1, .75, win);
        }
        void Hook(Varyings i, inout SurfaceData s, inout float3 N)
        {
            Wall(i, s, N); if (_HoleInfo.x < .5) return; float rim = saturate(1 - WallGap(i) / 3); s.albedo = lerp(s.albedo, .02, rim * .85); s.smoothness *= 1 - rim;
            s.emission = s.emission * (1 - rim) + float3(1, .3, .06) * 1.6 * rim * step(.82, Hash21(floor(i.os.xz) + floor(i.os.y) * 3.3));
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
