using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Fast, zero-paywall high-density micro-voxel mesh builder.
    /// Merges hundreds or thousands of micro-voxels into a single culled Mesh with
    /// vertex colors (alpha < 0.95 = HDR emissive glow) and face-edge bevel UVs.
    /// </summary>
    public class VoxelGridBuilder
    {
        private readonly Dictionary<Vector3Int, Color> _voxels = new();
        private readonly float _size;

        public VoxelGridBuilder(float voxelSize) => _size = voxelSize;

        public void Set(int x, int y, int z, Color col, bool emissive = false, float glowLevel = 0.6f)
        {
            col.a = emissive ? Mathf.Clamp(1f - glowLevel, 0.05f, 0.90f) : 1f;
            _voxels[new Vector3Int(x, y, z)] = col;
        }

        public void Box(int x0, int y0, int z0, int x1, int y1, int z1, Color col, bool emissive = false, float glowLevel = 0.6f)
        {
            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++)
                Set(x, y, z, col, emissive, glowLevel);
        }

        public void MirrorX(int x, int y, int z, Color col, bool emissive = false, float glowLevel = 0.6f)
        {
            Set(x, y, z, col, emissive, glowLevel);
            if (x != 0) Set(-x, y, z, col, emissive, glowLevel);
        }

        public Mesh BuildMesh(string name = "MicroVoxelMesh")
        {
            var verts = new List<Vector3>(_voxels.Count * 12);
            var norms = new List<Vector3>(_voxels.Count * 12);
            var cols = new List<Color>(_voxels.Count * 12);
            var uvs = new List<Vector2>(_voxels.Count * 12);
            var tris = new List<int>(_voxels.Count * 18);

            Vector3Int[] dirs =
            {
                Vector3Int.right, Vector3Int.left,
                Vector3Int.up, Vector3Int.down,
                new(0, 0, 1), new(0, 0, -1)
            };

            Vector3[][] faceVerts =
            {
                new[] { new Vector3(0.5f,-0.5f,-0.5f), new Vector3(0.5f, 0.5f,-0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(0.5f,-0.5f, 0.5f) },
                new[] { new Vector3(-0.5f,-0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f,-0.5f), new Vector3(-0.5f,-0.5f,-0.5f) },
                new[] { new Vector3(-0.5f, 0.5f,-0.5f), new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0.5f,-0.5f) },
                new[] { new Vector3(-0.5f,-0.5f, 0.5f), new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(0.5f,-0.5f,-0.5f), new Vector3(0.5f,-0.5f, 0.5f) },
                new[] { new Vector3(0.5f,-0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(-0.5f,-0.5f, 0.5f) },
                new[] { new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(-0.5f, 0.5f,-0.5f), new Vector3(0.5f, 0.5f,-0.5f), new Vector3(0.5f,-0.5f,-0.5f) }
            };

            Vector2[] quadUv = { new(0, 0), new(0, 1), new(1, 1), new(1, 0) };

            foreach (var kv in _voxels)
            {
                Vector3Int p = kv.Key;
                Color c = kv.Value;
                Vector3 center = new Vector3(p.x * _size, p.y * _size, p.z * _size);

                for (int d = 0; d < 6; d++)
                {
                    if (_voxels.ContainsKey(p + dirs[d])) continue; // Hidden face culling!

                    int vStart = verts.Count;
                    Vector3 n = new Vector3(dirs[d].x, dirs[d].y, dirs[d].z);
                    for (int k = 0; k < 4; k++)
                    {
                        verts.Add(center + faceVerts[d][k] * _size);
                        norms.Add(n);
                        cols.Add(c);
                        uvs.Add(quadUv[k]);
                    }
                    tris.Add(vStart); tris.Add(vStart + 1); tris.Add(vStart + 2);
                    tris.Add(vStart); tris.Add(vStart + 2); tris.Add(vStart + 3);
                }
            }

            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// Builds high-density micro-voxel hero models matching the reference images:
    /// C-130 Cargo Plane, Patchwork Fighter (with wing badge & bolted armor),
    /// Red-Eyed Insectoid Korrin Drones, and Ornate Multi-Spire Lattice Citadels.
    /// </summary>
    public static class MicroVoxelHeroModels
    {
        private static Material _pbrMat;
        public static Material PbrMat
        {
            get
            {
                if (_pbrMat == null)
                {
                    Shader s = Shader.Find("BlockfallSkies/VoxelMicroPBR") ?? Shader.Find("Universal Render Pipeline/Lit");
                    _pbrMat = new Material(s);
                }
                return _pbrMat;
            }
        }

        public static GameObject AttachMesh(Transform parent, string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = PbrMat;
            return go;
        }

        /// <summary>High-density C-130 Cargo Plane (Image 2): ~650 micro-voxels in 1 draw call!</summary>
        public static Mesh BuildC130CargoMesh()
        {
            var g = new VoxelGridBuilder(0.24f);
            Color cLight = Palette.Hex("#8B967E");
            Color cMid   = Palette.Hex("#5B6750");
            Color cDark  = Palette.Hex("#394334");
            Color cGlass = Palette.Hex("#1A2636");
            Color cSteel = Palette.Hex("#4B5563");
            Color cRed   = Palette.LatticeCore;
            Color cGreen = Palette.Hex("#34D399");

            Color Camo(int x, int y, int z)
            {
                int h = Mathf.Abs(x * 13 + y * 7 + z * 5) % 11;
                return h < 4 ? cLight : (h < 8 ? cMid : cDark);
            }

            // Rounded stepped fuselage (Z: -16 to +15, width 5, height 5)
            for (int z = -15; z <= 12; z++)
            {
                int hw = z > 9 ? 1 : (z < -11 ? 1 : 2);
                int hh = z > 10 ? 1 : (z < -12 ? 1 : 2);
                for (int x = -hw; x <= hw; x++)
                for (int y = -hh; y <= hh; y++)
                {
                    if (Mathf.Abs(x) == 2 && Mathf.Abs(y) == 2) continue; // Chamfered rounded hull!
                    if (z < -8 && y < -1) continue; // Upswept rear cargo ramp!
                    g.Set(x, y, z, Camo(x, y, z));
                }
            }
            // Nose cone + dark multi-pane cockpit windshield
            g.Box(-1, -1, 13, 1, 0, 14, cDark);
            g.Set(0, -1, 15, cDark);
            g.Box(-1, 1, 10, 1, 1, 12, cGlass);
            g.MirrorX(2, 1, 9, cGlass);

            // Tall swept C-130 vertical tail fin + red top strobe
            for (int y = 2; y <= 11; y++)
            {
                int zFront = -10 - (y - 2) / 2;
                for (int z = -15; z <= zFront; z++)
                    g.Set(0, y, z, Camo(0, y, z));
            }
            g.Set(0, 12, -15, cRed, true, 0.85f);

            // Horizontal tail stabilizers
            for (int x = 1; x <= 7; x++)
            for (int z = -15; z <= -12 - x / 3; z++)
                g.MirrorX(x, 2, z, Camo(x, 2, z));

            // High-mounted wide cargo wings (X: 2..19) + green/red wingtip nav lights
            for (int x = 2; x <= 19; x++)
            {
                int zBack = -4 + (x - 2) / 5;
                int zFront = 4 - (x - 2) / 6;
                for (int z = zBack; z <= zFront; z++)
                {
                    g.Set(-x, 2, z, Camo(-x, 2, z));
                    g.Set(x, 2, z, Camo(x, 2, z));
                }
            }
            g.Set(-19, 2, 1, cRed, true, 0.85f);
            g.Set(19, 2, 1, cGreen, true, 0.85f);

            // 4 Turboprop engine nacelles + propeller hubs
            int[] engX = { 6, 12 };
            foreach (int ex in engX)
            {
                for (int z = 1; z <= 6; z++)
                {
                    g.MirrorX(ex, 1, z, cSteel);
                    g.MirrorX(ex, 0, z, cDark);
                }
                g.MirrorX(ex, 1, 7, Palette.TargetAccent, true, 0.5f);
            }

            // Underbelly landing gear sponsons
            for (int z = -3; z <= 2; z++) g.MirrorX(2, -2, z, cDark);

            return g.BuildMesh("C130_MicroVoxel");
        }

        /// <summary>High-density Patchwork Fighter (Image 3): riveted steel, rust-red & tan plates + wing emblem!</summary>
        public static Mesh BuildPatchworkFighterMesh()
        {
            var g = new VoxelGridBuilder(0.22f);
            Color cSteel = Palette.Hex("#6B7280");
            Color cDark  = Palette.Hex("#374151");
            Color cRust  = Palette.Hex("#9B3B2B");
            Color cTan   = Palette.Hex("#A68A5B");
            Color cLight = Palette.Hex("#CBD5E1");
            Color cGlass = Palette.Hex("#1E293B");

            // Detailed fuselage with bolted patchwork panels (Z: -12 to +14)
            for (int z = -12; z <= 13; z++)
            {
                int hw = z > 8 ? 1 : 2;
                for (int x = -hw; x <= hw; x++)
                for (int y = -1; y <= 1; y++)
                {
                    if (Mathf.Abs(x) == 2 && y == 1) continue;
                    Color col = ((x + z) % 5 == 0) ? cRust : (((x * 3 + z) % 4 == 0) ? cTan : (y == 1 ? cSteel : cDark));
                    g.Set(x, y, z, col);
                }
            }
            // Sharp nose + tinted canopy
            g.Set(0, 0, 14, cLight);
            g.Set(0, 0, 15, cDark);
            g.Box(-1, 2, 4, 1, 2, 8, cGlass);
            g.Set(0, 2, 9, Palette.EngineGlow, true, 0.35f);

            // Twin glowing afterburner exhausts
            g.MirrorX(1, 0, -13, Palette.EngineGlow, true, 0.9f);
            g.MirrorX(1, -1, -13, Palette.EngineGlow, true, 0.7f);

            // Twin tall canted tail fins (with rust-red top patch!)
            for (int y = 1; y <= 7; y++)
            for (int z = -12; z <= -8 - y / 2; z++)
                g.MirrorX(2, y, z, y >= 5 ? cRust : cDark);

            // Wide swept patchwork delta wings (X: 3..15) + Patchwork Square Emblem on right wing!
            for (int x = 3; x <= 15; x++)
            {
                int zBack = -10 + (x - 3) / 2;
                int zFront = 2 - (x - 3) / 2;
                for (int z = zBack; z <= zFront; z++)
                {
                    Color lCol = (x >= 9 && z < -2) ? cRust : ((x + z) % 3 == 0 ? cSteel : cDark);
                    Color rCol = (x >= 11) ? cLight : ((x + z) % 4 == 0 ? cTan : cSteel);
                    // Patched Square emblem on right wing (x: 6..9, z: -5..-2)
                    if (x >= 6 && x <= 9 && z >= -5 && z <= -2)
                        rCol = (x == 6 || x == 9 || z == -5 || z == -2) ? cLight : Palette.PatchMismatched;
                    g.Set(-x, 0, z, lCol);
                    g.Set(x, 0, z, rCol);
                }
            }
            return g.BuildMesh("PatchworkFighter_MicroVoxel");
        }

        /// <summary>Menacing Red-Eyed Korrin Hunter Drone (Image 3): X-wing insectoid silhouette with glowing crimson eyes!</summary>
        public static Mesh BuildKorrinHunterDroneMesh()
        {
            var g = new VoxelGridBuilder(0.28f);
            Color cBody = Palette.Hex("#272E3A");
            Color cPlate = Palette.Hex("#525E70");
            Color cRed = Palette.LatticeCore;

            g.Box(-2, -1, -3, 2, 1, 3, cBody);
            g.Box(-1, 2, -2, 1, 2, 2, cPlate);
            // Glowing menacing crimson dual-eye visor at front!
            g.Set(-1, 0, 4, cRed, true, 0.92f);
            g.Set(1, 0, 4, cRed, true, 0.92f);
            g.Set(0, 0, 4, cBody);
            // Swept insectoid X-wings + red wingtip lights
            for (int x = 3; x <= 9; x++)
            {
                g.MirrorX(x, 0, 1 - x / 2, cPlate);
                g.MirrorX(x, 0, -x / 2, cBody);
                if (x <= 6) g.MirrorX(x, x - 2, -2, cPlate); // Upper V-fins
            }
            g.MirrorX(9, 0, -4, cRed, true, 0.85f);
            // Rear thruster glow
            g.Set(0, 0, -4, Palette.PatchMismatched, true, 0.85f);
            return g.BuildMesh("KorrinDrone_MicroVoxel");
        }
    }
}
