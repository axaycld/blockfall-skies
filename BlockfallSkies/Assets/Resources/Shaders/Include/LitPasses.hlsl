#ifndef BFS_LIT
#define BFS_LIT
struct Attributes { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float3 os : TEXCOORD2; float3 on : TEXCOORD3; float4 uv : TEXCOORD4; float4 col : COLOR; };

// Shot-away voxels: spheres in object space, set per renderer by VoxelBody and Destruction
float4 _Holes[32]; float4 _HoleInfo, _HoleInfo2;
float HoleDist(float3 c) { float m = 1e3; int n = (int)_HoleInfo.x; for (int k = 0; k < n; k++) m = min(m, distance(c, _Holes[k].xyz) - _Holes[k].w); return m; }
#ifdef BFS_VERT_FN
void BFS_VERT_FN(inout Attributes v);
#define BFS_VERT(v) BFS_VERT_FN(v)
#else
#define BFS_VERT(v)
#endif
#ifdef BFS_CLIP_FN
void BFS_CLIP_FN(Varyings i);
#define BFS_CLIP(i) BFS_CLIP_FN(i)
#else
#define BFS_CLIP(i)
#endif
void Hook(Varyings i, inout SurfaceData s, inout float3 N);   // implemented by each shader

Varyings Vert(Attributes v)
{
    Varyings o; UNITY_SETUP_INSTANCE_ID(v);
    float3 rest = v.pos.xyz; BFS_VERT(v);
    o.ws = TransformObjectToWorld(v.pos.xyz); o.cs = TransformWorldToHClip(o.ws);
    o.n = TransformObjectToWorldNormal(v.n); o.os = rest; o.on = v.n; o.uv = float4(v.uv, v.uv1); o.col = v.col;
    return o;
}
half4 Frag(Varyings i) : SV_Target
{
    SurfaceData s = (SurfaceData)0; s.occlusion = 1; s.alpha = 1;
    BFS_CLIP(i);
    float3 N = normalize(i.n);
    Hook(i, s, N);
    InputData d = (InputData)0;
    d.positionWS = i.ws; d.positionCS = i.cs; d.normalWS = N;
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
    d.shadowCoord = TransformWorldToShadowCoord(i.ws);
    d.bakedGI = SampleSH(N); d.shadowMask = 1;
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
    s.emission += s.albedo * CitadelGlow(i.ws, N);
    half4 c = UniversalFragmentPBR(d, s);
    return half4(AtmosFog(c.rgb, i.ws), 1);
}
float3 _LightDirection;
float4 VertShadow(Attributes v) : SV_POSITION
{
    UNITY_SETUP_INSTANCE_ID(v); BFS_VERT(v);
    float4 cs = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.pos.xyz), TransformObjectToWorldNormal(v.n), _LightDirection));
    #if UNITY_REVERSED_Z
    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
    #else
    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
    #endif
    return cs;
}
half4 FragNull() : SV_Target { return 0; }
half4 FragDepth(Varyings i) : SV_Target { BFS_CLIP(i); return 0; }
half4 FragNormals(Varyings i) : SV_Target { BFS_CLIP(i); return half4(normalize(i.n), 0); }
#endif
