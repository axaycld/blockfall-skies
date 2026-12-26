Shader "BlockfallSkies/Rain"
{
    // Thousands of drops in a box that wraps around the camera. Each is drawn as the short blur it leaves on the picture,
    // along its speed as seen from the camera: it falls when the camera is still and rushes past in flight.
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Include/Atmos.hlsl"
            float3 _Fallen, _FallSpeed, _CamSpeed; float4 _Drop; float _Box, _Amount, _Shutter, _Flash, _Near;      // _Drop: width in metres, opacity, narrowest width in pixels, stretch
            struct A { float3 p : POSITION; float4 uv : TEXCOORD0; };
            struct O { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float4 c : TEXCOORD1; };
            O V(A v)
            {
                O o; float3 cam = _WorldSpaceCameraPos, rel = frac(v.p + (_Fallen - cam) / _Box) - .5, ws = cam + rel * _Box;
                // Drops of different sizes fall at different speeds
                float3 run = (_FallSpeed * (.8 + .4 * v.uv.z) - _CamSpeed) * _Shutter * _Drop.w; float full = max(length(run), .01), len = full / (1 + full * .55 / _Drop.w); float3 along = run / full, to = cam - ws; float dist = max(length(to), .01); to /= dist;
                float3 side = cross(along, to); float across = length(side); side /= max(across, .001);
                float pixel = dist * 2 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y), want = _Drop.x * (.6 + .8 * v.uv.w), wide = max(want, pixel * _Drop.z);
                // Rain comes in gusts: thick here, thin there, drifting with the wind
                float gust = smoothstep(.22, .62, Fbm2((ws.xz - _Fallen.xz) * .011 + ws.y * .004, 2));
                float a = _Drop.y * _Amount * sqrt(saturate(want / wide)) * (.35 + .65 * gust) * (.45 + .55 * v.uv.w) * smoothstep(.5, .36, length(rel)) * smoothstep(_Near, _Near * 3, dist) * saturate(.15 + across * 1.6);
                ws += along * len * (v.uv.y - .5) + side * wide * v.uv.x; o.cs = TransformWorldToHClip(ws); o.uv = v.uv.xy;
                // A drop is a tiny lens: it shows the sky, and catches a warm or cold glint now and then
                float3 sky = _AtHorizon * 1.5 + _AtZenith * .8 + _AtSunCol * .25 * saturate(_AtSunDir.y * 3) + float3(.21, .26, .34) * _AtParams.w; o.c = float4(sky * (.75 + .6 * v.uv.z) + _Flash * float3(.5, .6, .75), a); return o;
            }
            half4 F(O i) : SV_Target { float body = saturate(1 - abs(i.uv.x)), ends = smoothstep(0, .3, i.uv.y) * smoothstep(1, .55, i.uv.y); return half4(i.c.rgb, saturate(i.c.a * body * ends * 1.5)); }
            ENDHLSL
        }
    }
}
