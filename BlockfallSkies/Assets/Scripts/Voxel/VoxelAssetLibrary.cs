using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Loads our Blender 5.3.1 sculpted micro-voxel .fbx hero & building models and 512x512 PBR Normal/Mask
    /// textures from Assets/Resources/Models & Textures, with automatic clean fallback to procedural meshes.
    /// </summary>
    public static class VoxelAssetLibrary
    {
        private static Material _metalMat;
        private static Material _concreteMat;
        private static Material _wetAsphaltMat;
        private static readonly Dictionary<string, Mesh> _meshCache = new();
        private static readonly Dictionary<int, (Mesh shell, Mesh lights)> _bldgFbxCache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCaches()
        {
            _metalMat = null;
            _concreteMat = null;
            _wetAsphaltMat = null;
            _meshCache.Clear();
            _bldgFbxCache.Clear();
        }

        public static Material MetalPbrMat
        {
            get
            {
                if (_metalMat == null)
                {
                    Shader s = Shader.Find("BlockfallSkies/VoxelMicroPBR") ?? Shader.Find("Universal Render Pipeline/Lit");
                    _metalMat = new Material(s);
                    var nrm = Resources.Load<Texture2D>("Textures/VoxelMetal_Normal");
                    var msk = Resources.Load<Texture2D>("Textures/VoxelMetal_Mask");
                    if (nrm != null) _metalMat.SetTexture("_NormalMap", nrm);
                    if (msk != null) _metalMat.SetTexture("_MaskMap", msk);
                    _metalMat.SetFloat("_NormalStrength", 1.15f);
                    _metalMat.SetFloat("_Smoothness", 0.64f);
                    _metalMat.SetFloat("_Metallic", 0.48f);
                }
                return _metalMat;
            }
        }

        public static Material ConcretePbrMat
        {
            get
            {
                if (_concreteMat == null)
                {
                    Shader s = Shader.Find("BlockfallSkies/VoxelMicroPBR") ?? Shader.Find("Universal Render Pipeline/Lit");
                    _concreteMat = new Material(s);
                    var nrm = Resources.Load<Texture2D>("Textures/VoxelConcrete_Normal");
                    var msk = Resources.Load<Texture2D>("Textures/VoxelConcrete_Mask");
                    if (nrm != null) _concreteMat.SetTexture("_NormalMap", nrm);
                    if (msk != null) _concreteMat.SetTexture("_MaskMap", msk);
                    _concreteMat.SetFloat("_NormalStrength", 0.95f);
                    _concreteMat.SetFloat("_Smoothness", 0.34f);
                    _concreteMat.SetFloat("_Metallic", 0.14f);
                }
                return _concreteMat;
            }
        }

        public static Material CreateCitadelInstanceMat() => new Material(MetalPbrMat);

        public static Material WetAsphaltMat
        {
            get
            {
                if (_wetAsphaltMat == null)
                {
                    Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("BlockfallSkies/VoxelFlatAO");
                    _wetAsphaltMat = new Material(lit);
                    var alb = Resources.Load<Texture2D>("Textures/WetAsphalt_Albedo");
                    var nrm = Resources.Load<Texture2D>("Textures/WetAsphalt_Normal");
                    var msk = Resources.Load<Texture2D>("Textures/WetAsphalt_Mask");
                    _wetAsphaltMat.SetColor("_BaseColor", Color.white);
                    if (alb != null)
                    {
                        _wetAsphaltMat.SetTexture("_BaseMap", alb);
                        _wetAsphaltMat.SetTextureScale("_BaseMap", new Vector2(8f, 48f));
                    }
                    if (nrm != null)
                    {
                        _wetAsphaltMat.EnableKeyword("_NORMALMAP");
                        _wetAsphaltMat.SetTexture("_BumpMap", nrm);
                        _wetAsphaltMat.SetFloat("_BumpScale", 0.85f);
                    }
                    if (msk != null)
                    {
                        _wetAsphaltMat.EnableKeyword("_METALLICSPECGLOSSMAP");
                        _wetAsphaltMat.SetTexture("_MetallicGlossMap", msk);
                        _wetAsphaltMat.SetFloat("_Smoothness", 0.78f);
                    }
                    else
                    {
                        _wetAsphaltMat.SetColor("_BaseColor", Palette.Hex("#262D3B"));
                        _wetAsphaltMat.SetFloat("_Smoothness", 0.52f);
                    }
                }
                return _wetAsphaltMat;
            }
        }

        public static Mesh LoadFbxMesh(string resourceName, System.Func<Mesh> fallback)
        {
            if (_meshCache.TryGetValue(resourceName, out var cached) && cached != null)
                return cached;

            var prefab = Resources.Load<GameObject>($"Models/{resourceName}");
            if (prefab != null)
            {
                var mf = prefab.GetComponentInChildren<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    _meshCache[resourceName] = mf.sharedMesh;
                    return mf.sharedMesh;
                }
            }

            Mesh fb = fallback();
            _meshCache[resourceName] = fb;
            return fb;
        }

        public static (Mesh shell, Mesh lights) LoadCityBuildingFbx(int variant)
        {
            variant = Mathf.Abs(variant) % 5;
            if (_bldgFbxCache.TryGetValue(variant, out var cached) && cached.shell != null && cached.lights != null)
                return cached;

            var prefab = Resources.Load<GameObject>($"Models/CityBldg_{variant}");
            if (prefab != null)
            {
                Mesh shell = null, lights = null;
                foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.gameObject.name.Contains("WinBand") || mf.sharedMesh.name.Contains("WinBand"))
                        lights = mf.sharedMesh;
                    else
                        shell = mf.sharedMesh;
                }
                if (shell != null && lights != null)
                {
                    _bldgFbxCache[variant] = (shell, lights);
                    return (shell, lights);
                }
            }

            var pair = MicroVoxelHeroModels.GetCityBuildingArchetype(variant);
            _bldgFbxCache[variant] = pair;
            return pair;
        }

        /// <summary>Builds a smooth luminous torus ring mesh matching Ref Image 1's iconic glowing `O O O` flight corridor!</summary>
        public static Mesh BuildLuminousTorusMesh(float majorR = 22f, float minorR = 1.65f, int segs = 48, int tubeSegs = 12)
        {
            string key = $"Torus_{majorR}_{minorR}";
            if (_meshCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var verts = new List<Vector3>(segs * tubeSegs);
            var norms = new List<Vector3>(segs * tubeSegs);
            var tris = new List<int>(segs * tubeSegs * 6);

            for (int i = 0; i < segs; i++)
            {
                float u = (i / (float)segs) * Mathf.PI * 2f;
                Vector3 center = new Vector3(Mathf.Cos(u) * majorR, Mathf.Sin(u) * majorR, 0f);
                Vector3 radial = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f);

                for (int j = 0; j < tubeSegs; j++)
                {
                    float v = (j / (float)tubeSegs) * Mathf.PI * 2f;
                    Vector3 n = radial * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                    verts.Add(center + n * minorR);
                    norms.Add(n);
                }
            }

            for (int i = 0; i < segs; i++)
            {
                int ni = (i + 1) % segs;
                for (int j = 0; j < tubeSegs; j++)
                {
                    int nj = (j + 1) % tubeSegs;
                    int a = i * tubeSegs + j;
                    int b = ni * tubeSegs + j;
                    int c = ni * tubeSegs + nj;
                    int d = i * tubeSegs + nj;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            }

            var mesh = new Mesh { name = "LuminousTorusRing" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            _meshCache[key] = mesh;
            return mesh;
        }
    }
}
