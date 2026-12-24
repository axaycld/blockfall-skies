using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// High-density micro-voxel mesh builder with TRUE 3-neighbor per-vertex baked Ambient Occlusion
    /// (MagicaVoxel / Cycles style crevice shadows) and AO-aware quad triangulation.
    /// </summary>
    public class VoxelGridBuilder
    {
        private readonly Dictionary<Vector3Int, Color> _voxels = new();
        private readonly float _size;
        private readonly bool _metallicRivets;

        public VoxelGridBuilder(float voxelSize, bool metallicRivets = false)
        {
            _size = voxelSize;
            _metallicRivets = metallicRivets;
        }

        public void Set(int x, int y, int z, Color col, bool emissive = false, float glowLevel = 0.6f)
        {
            col.a = emissive ? Mathf.Clamp(1f - glowLevel, 0.05f, 0.90f) : 1f;
            _voxels[new Vector3Int(x, y, z)] = col;
        }

        public void Clear(int x, int y, int z) => _voxels.Remove(new Vector3Int(x, y, z));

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

        private bool IsSolid(Vector3Int p) => _voxels.TryGetValue(p, out var c) && c.a >= 0.95f;

        private float ComputeVertexAO(Vector3Int neighborPos, Vector3Int tangentA, Vector3Int tangentB)
        {
            bool s1 = IsSolid(neighborPos + tangentA);
            bool s2 = IsSolid(neighborPos + tangentB);
            bool c  = IsSolid(neighborPos + tangentA + tangentB);
            int occ = (s1 && s2) ? 3 : (s1 ? 1 : 0) + (s2 ? 1 : 0) + (c ? 1 : 0);
            return occ switch
            {
                0 => 1.00f,
                1 => 0.78f,
                2 => 0.56f,
                _ => 0.38f
            };
        }

        public Mesh BuildMesh(string name = "MicroVoxelMesh")
        {
            var verts = new List<Vector3>(_voxels.Count * 10);
            var norms = new List<Vector3>(_voxels.Count * 10);
            var cols  = new List<Color>(_voxels.Count * 10);
            var uvs   = new List<Vector2>(_voxels.Count * 10);
            var uv2s  = new List<Vector2>(_voxels.Count * 10);
            var tris  = new List<int>(_voxels.Count * 15);

            Vector3Int[] dirs =
            {
                Vector3Int.right, Vector3Int.left,
                Vector3Int.up, Vector3Int.down,
                new(0, 0, 1), new(0, 0, -1)
            };

            // Tangents (U, V) per face matching faceVerts corner signs: (-U,-V), (-U,+V), (+U,+V), (+U,-V)
            Vector3Int[] tanU =
            {
                new(0, 0, 1), new(0, 0, -1),
                new(1, 0, 0), new(1, 0, 0),
                new(-1, 0, 0), new(1, 0, 0)
            };
            Vector3Int[] tanV =
            {
                new(0, 1, 0), new(0, 1, 0),
                new(0, 0, 1), new(0, 0, -1),
                new(0, 1, 0), new(0, 1, 0)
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

            int[] signU = { -1, -1, 1, 1 };
            int[] signV = { -1,  1, 1, -1 };
            Vector2[] quadUv = { new(0, 0), new(0, 1), new(1, 1), new(1, 0) };
            float rivetFlag = _metallicRivets ? 1f : 0f;

            foreach (var kv in _voxels)
            {
                Vector3Int p = kv.Key;
                Color c = kv.Value;
                bool isEmissive = c.a < 0.95f;
                Vector3 center = new Vector3(p.x * _size, p.y * _size, p.z * _size);

                for (int d = 0; d < 6; d++)
                {
                    Vector3Int nPos = p + dirs[d];
                    if (_voxels.ContainsKey(nPos)) continue;

                    int vStart = verts.Count;
                    Vector3 n = new Vector3(dirs[d].x, dirs[d].y, dirs[d].z);
                    float a0, a1, a2, a3;
                    if (isEmissive)
                    {
                        a0 = a1 = a2 = a3 = 1f;
                    }
                    else
                    {
                        a0 = ComputeVertexAO(nPos, tanU[d] * signU[0], tanV[d] * signV[0]);
                        a1 = ComputeVertexAO(nPos, tanU[d] * signU[1], tanV[d] * signV[1]);
                        a2 = ComputeVertexAO(nPos, tanU[d] * signU[2], tanV[d] * signV[2]);
                        a3 = ComputeVertexAO(nPos, tanU[d] * signU[3], tanV[d] * signV[3]);
                    }
                    float[] aoArr = { a0, a1, a2, a3 };

                    for (int k = 0; k < 4; k++)
                    {
                        verts.Add(center + faceVerts[d][k] * _size);
                        norms.Add(n);
                        cols.Add(c);
                        uvs.Add(quadUv[k]);
                        uv2s.Add(new Vector2(aoArr[k], rivetFlag));
                    }

                    // Flip quad diagonal to eliminate AO interpolation banding
                    if (a0 + a2 > a1 + a3)
                    {
                        tris.Add(vStart); tris.Add(vStart + 1); tris.Add(vStart + 2);
                        tris.Add(vStart); tris.Add(vStart + 2); tris.Add(vStart + 3);
                    }
                    else
                    {
                        tris.Add(vStart + 1); tris.Add(vStart + 2); tris.Add(vStart + 3);
                        tris.Add(vStart + 1); tris.Add(vStart + 3); tris.Add(vStart);
                    }
                }
            }

            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, uv2s);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// High-resolution reference-matched micro-voxel hero & environment models with baked vertex AO:
    /// C-130 Cargo Plane, Patchwork Fighter (riveted armor + wing emblem), Red-Eyed Korrin Drones,
    /// Multi-Spire Lattice Sky Citadels, Korrin Siege Cruiser, and 7 architectural City Building types.
    /// </summary>
    public static class MicroVoxelHeroModels
    {
        private static Material _pbrMat;
        private static Mesh _c130Mesh, _fighterMesh, _droneMesh, _bomberMesh, _heliMesh, _rebuilderMesh, _citadelMesh, _propMesh, _cruiserMesh;
        private static readonly Dictionary<int, (Mesh shell, Mesh lights)> _buildingCache = new();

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

        public static Material CreateInstanceMat()
        {
            Shader s = Shader.Find("BlockfallSkies/VoxelMicroPBR") ?? Shader.Find("Universal Render Pipeline/Lit");
            return new Material(s);
        }

        public static GameObject AttachMesh(Transform parent, string name, Mesh mesh, Material customMat = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = customMat != null ? customMat : PbrMat;
            return go;
        }

        /// <summary>
        /// High-resolution (~2,200 micro-voxel) C-130 Cargo Plane matching Ref Image 2:
        /// rounded twin-deck fuselage, digital olive/sage/khaki camo, wrap-around recessed cockpit,
        /// high shoulder-mounted tapered wings, 4 underslung turboprops, tall sculpted tail fin + red strobe,
        /// underbelly landing gear pods + twin dark wheels, and green/red wingtip lights.
        /// </summary>
        public static Mesh BuildC130CargoMesh()
        {
            if (_c130Mesh != null) return _c130Mesh;
            var g = new VoxelGridBuilder(0.165f, true);
            Color cKhaki  = Palette.Hex("#828B70");
            Color cSage   = Palette.Hex("#5F6D52");
            Color cOlive  = Palette.Hex("#424E3A");
            Color cForest = Palette.Hex("#2B3326");
            Color cGlass  = Palette.Hex("#0C1420");
            Color cSteel  = Palette.Hex("#39424E");
            Color cTire   = Palette.Hex("#14171D");
            Color cRed    = Palette.LatticeCore;
            Color cGreen  = Palette.Hex("#2EE88A");

            Color Camo(int x, int y, int z)
            {
                // Chunky pixel-camo patches (2x2x2 clusters like Ref Image 2!)
                int cx = x >> 1, cy = y >> 1, cz = z >> 1;
                int h = Mathf.Abs(cx * 17 + cy * 31 + cz * 13) % 12;
                if (h < 3) return cKhaki;
                if (h < 6) return cSage;
                if (h < 9) return cOlive;
                return cForest;
            }

            // Rounded muscular cargo fuselage (Z: -23..+19, width 9, height 9)
            for (int z = -22; z <= 18; z++)
            {
                int hw = z > 15 ? 1 : (z > 12 ? 2 : (z > 9 ? 3 : (z < -17 ? 1 : (z < -12 ? 2 : (z < -8 ? 3 : 4)))));
                int hh = z > 16 ? 1 : (z > 13 ? 2 : (z > 10 ? 3 : (z < -18 ? 1 : (z < -12 ? 2 : (z < -7 ? 3 : 4)))));
                int yMin = -hh;
                // Upswept rear cargo loading ramp
                if (z < -6) yMin = Mathf.Min(hh - 1, -hh + (-6 - z) / 3);

                for (int x = -hw; x <= hw; x++)
                for (int y = yMin; y <= hh; y++)
                {
                    if (Mathf.Abs(x) == hw && Mathf.Abs(y) == hh && hw >= 3) continue; // Chamfered tubular corners!
                    if (Mathf.Abs(x) == 4 && Mathf.Abs(y) == 3 && z > 6) continue;
                    g.Set(x, y, z, Camo(x, y, z));
                }
            }

            // Black nose radome tip + recessed multi-pane wrap-around cockpit windshield
            g.Box(-1, -1, 19, 1, 0, 20, cTire);
            g.Set(0, -1, 21, cTire);
            for (int x = -2; x <= 2; x++) g.Set(x, 2, 13, cGlass);
            for (int x = -2; x <= 2; x++) g.Set(x, 1, 14, cGlass);
            g.MirrorX(3, 1, 11, cGlass);
            g.MirrorX(3, 1, 12, cGlass);
            g.MirrorX(3, 2, 11, cGlass);

            // Side crew door + recessed cargo cabin windows
            for (int y = -2; y <= 0; y++) g.MirrorX(4, y, -4, cForest);
            g.MirrorX(4, 0, 2, cGlass);
            g.MirrorX(4, 0, 5, cGlass);
            g.MirrorX(4, 0, 8, cGlass);

            // Tall, thick, sculpted C-130 vertical stabilizer fin (y: 3..18) + glowing red tail strobe!
            for (int y = 3; y <= 18; y++)
            {
                int zBack = -22 + (y - 3) / 5;
                int zFront = -11 - (y - 3) * 2 / 3;
                int halfT = y < 8 ? 1 : 0;
                for (int x = -halfT; x <= halfT; x++)
                for (int z = zBack; z <= zFront; z++)
                    g.Set(x, y, z, Camo(x, y, z));
            }
            g.Set(0, 19, -20, cRed, true, 0.92f);

            // Wide horizontal tail stabilizers
            for (int x = 1; x <= 11; x++)
            {
                int zBack = -22 + x / 4;
                int zFront = -16 - x / 3;
                for (int z = zBack; z <= zFront; z++)
                    g.MirrorX(x, 3, z, Camo(x, 3, z));
            }

            // High shoulder-mounted wide cargo wings (X: 3..27, thick airfoil near root, tapered tips!)
            for (int x = 3; x <= 27; x++)
            {
                int zBack = -5 + (x - 3) / 5;
                int zFront = 7 - (x - 3) / 6;
                for (int z = zBack; z <= zFront; z++)
                {
                    g.Set(-x, 4, z, Camo(-x, 4, z));
                    g.Set(x, 4, z, Camo(x, 4, z));
                    if (x <= 18 && z > zBack && z < zFront)
                    {
                        g.Set(-x, 3, z, Camo(-x, 3, z));
                        g.Set(x, 3, z, Camo(x, 3, z));
                    }
                }
            }
            // Bright green/red wingtip + shoulder navigation lights (visible in Ref Image 2!)
            g.Set(-27, 4, 2, cRed, true, 0.90f);
            g.Set(27, 4, 2, cGreen, true, 0.90f);
            g.Set(10, 4, 7, cGreen, true, 0.85f);

            // 4 Large underslung turboprop engine nacelles + exhaust ports
            int[] engX = { 9, 17 };
            foreach (int ex in engX)
            {
                for (int z = 0; z <= 10; z++)
                {
                    g.MirrorX(ex, 3, z, cSteel);
                    g.MirrorX(ex, 2, z, cOlive);
                    if (z >= 2 && z <= 9)
                    {
                        g.MirrorX(ex - 1, 2, z, cSteel);
                        g.MirrorX(ex + 1, 2, z, cSteel);
                        g.MirrorX(ex, 1, z, cForest);
                    }
                }
                g.MirrorX(ex, 2, 11, cTire);
            }

            // Underbelly landing gear sponsons + twin dark circular-feel tires
            for (int z = -5; z <= 4; z++)
            {
                g.MirrorX(4, -3, z, cForest);
                g.MirrorX(4, -4, z, cOlive);
            }
            for (int dz = -1; dz <= 0; dz++)
            {
                g.MirrorX(4, -5, -2 + dz, cTire);
                g.MirrorX(4, -5, 2 + dz, cTire);
            }

            _c130Mesh = g.BuildMesh("C130_HighRes_AO");
            return _c130Mesh;
        }

        public static void AttachC130Propellers(Transform parent)
        {
            if (_propMesh == null)
            {
                var g = new VoxelGridBuilder(0.13f);
                Color blade = Palette.Hex("#1E2229");
                Color tip = Palette.Hex("#D9A84E");
                g.Set(0, 0, 0, Palette.Hex("#8B95A3"));
                for (int i = 1; i <= 5; i++)
                {
                    Color c = i == 5 ? tip : blade;
                    g.Set(i, 0, 0, c); g.Set(-i, 0, 0, c);
                    g.Set(0, i, 0, c); g.Set(0, -i, 0, c);
                }
                _propMesh = g.BuildMesh("C130_Propeller");
            }

            float s = 0.165f;
            float[] xs = { -17f, -9f, 9f, 17f };
            for (int i = 0; i < xs.Length; i++)
            {
                var p = AttachMesh(parent, $"Prop_{i}", _propMesh);
                p.transform.localPosition = new Vector3(xs[i] * s, 2f * s, 11.6f * s);
                var spin = p.AddComponent<C130PropSpinner>();
                spin.speed = (i % 2 == 0) ? 1150f : -1150f;
            }
        }

        /// <summary>
        /// High-resolution (~2,200 micro-voxel) Patchwork Fighter matching Ref Image 3:
        /// riveted rust-red, dark gunmetal, olive-tan & bare-steel armor plates,
        /// recessed framed cockpit, spine antenna, tall stepped tail fin, and crisp 9x9 wing emblem!
        /// </summary>
        public static Mesh BuildPatchworkFighterMesh()
        {
            if (_fighterMesh != null) return _fighterMesh;
            var g = new VoxelGridBuilder(0.15f, true);
            Color cSteel = Palette.Hex("#6C7584");
            Color cBare  = Palette.Hex("#9EA8B5");
            Color cDark  = Palette.Hex("#343C47");
            Color cRust  = Palette.Hex("#8E3122");
            Color cTan   = Palette.Hex("#84714A");
            Color cOlive = Palette.Hex("#4A513C");
            Color cGlass = Palette.Hex("#121D2E");

            Color PatchCol(int x, int y, int z)
            {
                int px = x / 3, pz = z / 3;
                int h = Mathf.Abs(px * 19 + y * 11 + pz * 7) % 10;
                if (h < 3) return cRust;
                if (h < 5) return cSteel;
                if (h < 7) return cDark;
                if (h < 9) return cTan;
                return cBare;
            }

            // Sculpted fuselage with stepped spine & bolted patchwork plates (Z: -18..+20)
            for (int z = -18; z <= 19; z++)
            {
                int hw = z > 15 ? 1 : (z > 10 ? 2 : 3);
                int hh = z > 14 ? 1 : 2;
                for (int x = -hw; x <= hw; x++)
                for (int y = -hh; y <= hh; y++)
                {
                    if (Mathf.Abs(x) == 3 && Mathf.Abs(y) == 2) continue;
                    g.Set(x, y, z, PatchCol(x, y, z));
                }
            }
            // Stepped dorsal avionics hump + blade antenna + recessed framed canopy
            for (int z = -14; z <= 4; z++) g.Box(-1, 3, z, 1, 3, z, PatchCol(0, 3, z));
            g.Box(0, 4, -2, 0, 6, -1, cSteel);
            g.Box(-1, 3, 5, 1, 4, 11, cGlass);
            g.MirrorX(1, 4, 5, cDark); g.MirrorX(1, 4, 11, cDark);
            g.Set(0, 0, 20, cBare); g.Set(0, 0, 21, cDark);

            // Twin glowing HDR blue-white afterburners
            g.MirrorX(1, 0, -19, Palette.EngineGlow, true, 0.90f);
            g.MirrorX(2, 0, -19, Palette.Hex("#E0F8FF"), true, 0.88f);
            g.MirrorX(1, -1, -19, Palette.EngineGlow, true, 0.85f);

            // Twin tall canted patchwork tail fins (with rust-red & olive armor plates!)
            for (int y = 2; y <= 12; y++)
            for (int z = -18; z <= -10 - y / 2; z++)
                g.MirrorX(3, y, z, y >= 8 ? cRust : (y >= 5 ? cOlive : cDark));

            // Wide swept patchwork delta wings (X: 4..23) + Crisp 9x9 Pixel Emblem on right wing (Ref Image 3!)
            for (int x = 4; x <= 23; x++)
            {
                int zBack = -14 + (x - 4) / 2;
                int zFront = 4 - (x - 4) / 2;
                for (int z = zBack; z <= zFront; z++)
                {
                    Color lCol = (x >= 14 && z < -2) ? cRust : PatchCol(-x, 0, z);
                    Color rCol = (x >= 17) ? cBare : PatchCol(x, 0, z);

                    // 9x9 Octagonal Patchwork Squadron Emblem inlaid flat on right wing (x: 8..16, z: -9..-1)
                    if (x >= 8 && x <= 16 && z >= -9 && z <= -1)
                    {
                        int ex = Mathf.Abs(x - 12);
                        int ez = Mathf.Abs(z + 5);
                        int ring = Mathf.Max(ex, ez);
                        if (ex + ez <= 6)
                        {
                            if (ring == 4 || ex + ez == 6) rCol = cBare;
                            else if (ring == 3) rCol = Palette.Hex("#1E242E");
                            else if (ring == 2) rCol = Palette.PatchMismatched;
                            else if (ring == 1) rCol = cBare;
                            else rCol = Palette.Hex("#1E242E");
                        }
                        else rCol = cDark;
                    }

                    g.Set(-x, 0, z, lCol);
                    g.Set(x, 0, z, rCol);
                    if (x <= 12)
                    {
                        g.Set(-x, -1, z, cDark);
                        g.Set(x, -1, z, cDark);
                    }
                }
            }
            g.Set(-23, 0, -4, Palette.LatticeCore, true, 0.85f);
            g.Set(23, 0, -4, Palette.EngineGlow, true, 0.85f);

            _fighterMesh = g.BuildMesh("PatchworkFighter_HighRes_AO");
            return _fighterMesh;
        }

        /// <summary>Menacing Red-Eyed Korrin Hunter Drone matching Ref Image 3: slanted angry crimson eyes + X-wings!</summary>
        public static Mesh BuildKorrinHunterDroneMesh()
        {
            if (_droneMesh != null) return _droneMesh;
            var g = new VoxelGridBuilder(0.20f, true);
            Color cBody  = Palette.Hex("#212732");
            Color cArmor = Palette.Hex("#475366");
            Color cTrim  = Palette.Hex("#67768C");
            Color cRed   = Palette.LatticeCore;

            // Armored insectoid head & thorax
            g.Box(-3, -2, -4, 3, 2, 4, cBody);
            g.Box(-2, 3, -3, 2, 3, 2, cArmor);
            g.Box(-2, -3, -2, 2, -3, 2, cArmor);
            // Lower curved twin pincer mandibles (Ref Image 3!)
            g.MirrorX(2, -3, 3, cArmor); g.MirrorX(2, -4, 4, cTrim); g.MirrorX(1, -4, 5, cBody);

            // Angry slanted glowing HDR crimson dual-eye visor (`> <`)
            g.Set(-2, 1, 5, cRed, true, 0.94f);
            g.Set(-1, 0, 5, cRed, true, 0.94f);
            g.Set(-2, 0, 5, cRed, true, 0.90f);
            g.Set(2, 1, 5, cRed, true, 0.94f);
            g.Set(1, 0, 5, cRed, true, 0.94f);
            g.Set(2, 0, 5, cRed, true, 0.90f);
            g.Set(0, 0, 5, cBody);

            // Slept dark-metal lower swept wings + upper V-fins + glowing red wingtip dots
            for (int x = 4; x <= 14; x++)
            {
                int zf = 2 - (x - 4) / 2;
                int zb = -1 - (x - 4) / 2;
                for (int z = zb; z <= zf; z++)
                    g.MirrorX(x, -1 - (x - 4) / 5, z, (x % 3 == 0) ? cTrim : cArmor);
                if (x <= 9)
                    g.MirrorX(x, 2 + (x - 3), -2 - (x - 4) / 2, cArmor);
            }
            g.MirrorX(14, -3, -5, cRed, true, 0.90f);
            g.Set(0, 0, -5, Palette.PatchMismatched, true, 0.90f);

            _droneMesh = g.BuildMesh("KorrinDrone_HighRes_AO");
            return _droneMesh;
        }

        public static Mesh BuildHeavyBomberMesh()
        {
            if (_bomberMesh != null) return _bomberMesh;
            var g = new VoxelGridBuilder(0.28f, true);
            Color cHull = Palette.Hex("#282F3B");
            Color cTrim = Palette.Hex("#505B6E");
            g.Box(-2, -1, -9, 2, 1, 9, cHull);
            g.Box(-1, 2, 4, 1, 2, 7, Palette.LatticeCore, true, 0.72f);
            for (int x = 3; x <= 15; x++)
            {
                int zb = -4 - x / 3;
                int zf = 4 - x / 2;
                for (int z = zb; z <= zf; z++) g.MirrorX(x, 0, z, (x % 4 == 0) ? cTrim : cHull);
            }
            g.MirrorX(6, -1, 1, Palette.PatchMismatched, true, 0.82f);
            g.MirrorX(11, -1, -2, Palette.PatchMismatched, true, 0.82f);
            for (int y = 2; y <= 6; y++) g.Set(0, y, -9, cTrim);
            _bomberMesh = g.BuildMesh("HeavyBomber_AO");
            return _bomberMesh;
        }

        public static Mesh BuildAttackHelicopterMesh()
        {
            if (_heliMesh != null) return _heliMesh;
            var g = new VoxelGridBuilder(0.24f, true);
            Color cHull = Palette.Hex("#2B3440");
            Color cTrim = Palette.Hex("#526070");
            g.Box(-1, -1, -2, 1, 1, 6, cHull);
            g.Set(0, 0, 7, Palette.LatticeCore, true, 0.85f);
            g.Box(0, 0, -10, 0, 0, -3, cTrim);
            g.Box(0, 1, -10, 0, 3, -9, cHull);
            for (int x = 2; x <= 5; x++) g.MirrorX(x, 0, 1, cTrim);
            g.MirrorX(4, -1, 2, Palette.PatchMismatched, true, 0.75f);
            _heliMesh = g.BuildMesh("AttackHeli_AO");
            return _heliMesh;
        }

        public static Mesh BuildLatticeRebuilderMesh()
        {
            if (_rebuilderMesh != null) return _rebuilderMesh;
            var g = new VoxelGridBuilder(0.28f, true);
            Color cArmor = Palette.Hex("#303A4A");
            Color cSteel = Palette.Hex("#5B6B80");
            g.Box(-2, -2, -5, 2, 2, 5, cArmor);
            for (int z = -4; z <= 4; z += 2)
            {
                g.MirrorX(3, 1, z, cSteel);
                g.MirrorX(3, -1, z, cSteel);
                g.MirrorX(4, 0, z, Palette.EngineGlow, true, 0.82f);
            }
            g.Set(0, 0, 6, Palette.EngineGlow, true, 0.90f);
            g.Set(0, 0, -6, Palette.LatticeCore, true, 0.88f);
            _rebuilderMesh = g.BuildMesh("LatticeRebuilder_AO");
            return _rebuilderMesh;
        }

        public static Mesh BuildSiegeCruiserMesh()
        {
            if (_cruiserMesh != null) return _cruiserMesh;
            var g = new VoxelGridBuilder(3.0f, true);
            Color cDark  = Palette.Hex("#1A202B");
            Color cHull  = Palette.Hex("#2B3342");
            Color cArmor = Palette.Hex("#434E60");
            Color cRed   = Palette.LatticeCore;
            Color cAmber = Palette.PatchMismatched;

            for (int z = -18; z <= 18; z++)
            {
                int hw = z > 12 ? 3 : (z > 4 ? 5 : (z < -13 ? 6 : 8));
                int hh = z > 10 ? 2 : 3;
                for (int x = -hw; x <= hw; x++)
                for (int y = -hh; y <= hh; y++)
                {
                    if (Mathf.Abs(x) == hw && Mathf.Abs(y) == hh) continue;
                    Color c = (Mathf.Abs(x) >= hw - 1 || y == hh) ? cArmor : ((z % 4 == 0) ? cDark : cHull);
                    g.Set(x, y, z, c);
                }
            }
            g.Box(-3, 4, -12, 3, 7, -4, cHull);
            g.Box(-2, 8, -10, 2, 9, -6, cArmor);
            g.Box(-2, 6, -3, 2, 6, -3, cRed, true, 0.90f);
            g.Set(0, 10, -8, cRed, true, 0.92f);
            for (int z = -10; z <= 12; z += 4)
            {
                g.Set(0, -4, z, cRed, true, 0.92f);
                g.MirrorX(3, -3, z, cAmber, true, 0.80f);
            }
            for (int z = -12; z <= 10; z += 5) g.MirrorX(8, 0, z, cRed, true, 0.85f);
            g.MirrorX(3, 0, -19, cAmber, true, 0.92f);
            g.MirrorX(3, -1, -19, cRed, true, 0.90f);
            g.MirrorX(6, 0, -17, cAmber, true, 0.88f);

            _cruiserMesh = g.BuildMesh("KorrinSiegeCruiser_AO");
            return _cruiserMesh;
        }

        /// <summary>
        /// High-resolution (~3,200 micro-voxel) Ornate Floating Lattice Sky Citadel matching Ref Image 2:
        /// jagged stepped saucer/cross superstructure, overhanging balcony ledges, deep underside mechanical ribs,
        /// 4 thick tapered downward thruster legs, tiny warm golden deck lights, cyan underside lights,
        /// and 7 stepped gothic spires with glowing red aviation tips!
        /// </summary>
        public static Mesh BuildLatticeCitadelMesh()
        {
            if (_citadelMesh != null) return _citadelMesh;
            var g = new VoxelGridBuilder(1.75f, true);
            Color cDark  = Palette.Hex("#202836");
            Color cMid   = Palette.Hex("#3C485C");
            Color cLight = Palette.Hex("#66758C");
            Color cWarm  = Palette.Hex("#FFD984");
            Color cCyan  = Palette.EngineGlow;
            Color cRed   = Palette.LatticeCore;

            // Main jagged multi-tiered floating fortress hull (radius ~22 voxels)
            for (int x = -22; x <= 22; x++)
            for (int z = -22; z <= 22; z++)
            {
                int ax = Mathf.Abs(x), az = Mathf.Abs(z);
                int manh = ax + az;
                int cheb = Mathf.Max(ax, az);
                if (manh > 30) continue;

                // Wide irregular rim deck (y = 0, 1) with cantilevered balconies
                bool onCross = ax <= 5 || az <= 5;
                if (cheb <= 18 || (onCross && cheb <= 22))
                {
                    if ((cheb >= 17) && ((x + z) % 3 == 0)) continue; // Jagged sci-fi hull edge silhouette!
                    g.Set(x, 0, z, (x + z) % 3 == 0 ? cLight : cMid);
                    if (cheb <= 15) g.Set(x, 1, z, cMid);
                    if (cheb <= 13) g.Set(x, -1, z, cDark);
                    if (cheb <= 10) g.Set(x, -2, z, cDark);
                }

                // Underside mechanical rib buttresses (creates rich Cycles shadow cavities & red glow in Alert mode!)
                if (cheb <= 15 && (ax == az || ax == 0 || az == 0) && cheb >= 6)
                {
                    g.Set(x, -2, z, cMid);
                    if (cheb <= 11) g.Set(x, -3, z, cDark);
                }

                // Tiny scattered warm & cyan hull lights (matching Ref Image 2!)
                if (cheb == 16 && (ax % 4 == 0 || az % 4 == 0))
                    g.Set(x, 0, z, (ax + az) % 2 == 0 ? cWarm : cCyan, true, 0.72f);
                if (cheb == 11 && (ax % 3 == 0 && az % 3 == 0))
                    g.Set(x, -2, z, cCyan, true, 0.80f);
                if (onCross && cheb == 22 && (ax == 0 || az == 0))
                    g.Set(x, 0, z, cRed, true, 0.88f);
            }

            // Terraced upper citadel superstructure
            g.Box(-11, 2, -11, 11, 3, 11, cMid);
            g.Box(-8, 4, -8, 8, 5, 8, cLight);
            g.Box(-5, 6, -5, 5, 7, 5, cMid);
            for (int i = -10; i <= 10; i += 4)
            {
                g.Set(i, 2, 11, cWarm, true, 0.68f); g.Set(i, 2, -11, cWarm, true, 0.68f);
                g.Set(11, 2, i, cWarm, true, 0.68f); g.Set(-11, 2, i, cWarm, true, 0.68f);
            }

            // Central underside reactor collar
            for (int x = -6; x <= 6; x++)
            for (int z = -6; z <= 6; z++)
            {
                int d2 = x * x + z * z;
                if (d2 >= 18 && d2 <= 36)
                {
                    g.Set(x, -3, z, cDark);
                    g.Set(x, -4, z, cCyan, true, 0.88f);
                }
            }

            // 4 Thick tapered downward corner thruster legs (Ref Image 2!)
            int[] py = { -13, 13 };
            foreach (int px in py)
            foreach (int pz in py)
            {
                for (int y = -7; y <= -1; y++)
                {
                    int r = y >= -3 ? 1 : 0;
                    for (int dx = -r; dx <= r; dx++)
                    for (int dz = -r; dz <= r; dz++)
                        g.Set(px + dx, y, pz + dz, y == -7 ? cDark : cMid);
                }
                g.Set(px, -8, pz, cCyan, true, 0.90f);
            }

            // 7 Stepped Gothic/Industrial Spires with glowing red aviation tips (Ref Image 2!)
            (int sx, int sz, int baseY, int sh)[] spires =
            {
                (0, 0, 7, 15),
                (-7, -7, 5, 11), (7, -7, 5, 11), (-7, 7, 5, 11), (7, 7, 5, 11),
                (-12, 0, 3, 8), (12, 0, 3, 8)
            };
            foreach (var sp in spires)
            {
                for (int y = sp.baseY; y <= sp.baseY + sp.sh; y++)
                {
                    int r = y < sp.baseY + sp.sh / 2 ? 1 : 0;
                    for (int dx = -r; dx <= r; dx++)
                    for (int dz = -r; dz <= r; dz++)
                        g.Set(sp.sx + dx, y, sp.sz + dz, (y % 2 == 0) ? cLight : cMid);
                }
                g.Set(sp.sx, sp.baseY + sp.sh + 1, sp.sz, cRed, true, 0.94f);
            }

            _citadelMesh = g.BuildMesh("LatticeCitadel_HighRes_AO");
            return _citadelMesh;
        }

        /// <summary>
        /// 7 Authentic Ref Image 2 Micro-Voxel City Building Archetypes (ZERO uniform dotted cartoon boxes!):
        /// 0..4 = Wide, chunky low/mid-rise city blocks with projecting floor cornices, RECESSED wide horizontal
        /// warm-gold window strips, rooftop HVAC/water tanks, and glowing cyan/magenta/gold neon billboards.
        /// 5 = Hero Landmark Art-Deco Stepped Skyscraper (warm rose-gold uplighting + red spire).
        /// 6 = Hero Landmark Modern Cyan-Lit Glass Skyscraper (vertical glowing blue strips).
        /// </summary>
        public static (Mesh shell, Mesh lights) GetCityBuildingArchetype(int variant)
        {
            variant = Mathf.Abs(variant) % 7;
            if (_buildingCache.TryGetValue(variant, out var cached)) return cached;

            var shell = new VoxelGridBuilder(1.35f, false);
            var lights = new VoxelGridBuilder(1.35f, false);

            Color stoneDark  = Palette.Hex("#1A1F29");
            Color stoneMid   = Palette.Hex("#28303E");
            Color stoneLight = Palette.Hex("#394354");
            Color brickWarm  = Palette.Hex("#362C2B");
            Color roofDark   = Palette.Hex("#12161E");
            Color warmGold   = Palette.Hex("#FFCF75");
            Color warmCream  = Palette.Hex("#FFE9B5");
            Color coolOffice = Palette.Hex("#99D9FF");
            Color pinkNeon   = Palette.Hex("#FF5E9C");
            Color cyanNeon   = Palette.EngineGlow;

            if (variant == 5)
            {
                // HERO LANDMARK 1: Stepped Art-Deco Spire Skyscraper (Ref Image 2 center-left!)
                int[] tierW = { 7, 5, 3 };
                int[] tierH = { 16, 26, 34 };
                for (int y = 0; y < 34; y++)
                {
                    int w = y < tierH[0] ? tierW[0] : (y < tierH[1] ? tierW[1] : tierW[2]);
                    bool isLedge = (y == tierH[0] - 1 || y == tierH[1] - 1 || y == 33);
                    for (int x = -w; x <= w; x++)
                    for (int z = -w; z <= w; z++)
                    {
                        bool edge = Mathf.Abs(x) == w || Mathf.Abs(z) == w;
                        if (!edge && !isLedge) continue;
                        bool corner = Mathf.Abs(x) == w && Mathf.Abs(z) == w;
                        bool isWin = !isLedge && !corner && y >= 2 && (y % 3 != 0) && ((Mathf.Abs(x) % 2 == 1) || (Mathf.Abs(z) % 2 == 1));
                        if (isWin && ((x + y * 3 + z) % 4 != 0))
                        {
                            lights.Set(x, y, z, (y > 22) ? warmCream : warmGold, true, 0.72f);
                            shell.Set(x, y, z, roofDark);
                        }
                        else
                        {
                            shell.Set(x, y, z, corner ? stoneLight : brickWarm);
                        }
                    }
                }
                // Tall illuminated spire with red beacon
                for (int y = 34; y <= 45; y++) shell.Set(0, y, 0, stoneLight);
                lights.Set(0, 46, 0, Palette.LatticeCore, true, 0.94f);
            }
            else if (variant == 6)
            {
                // HERO LANDMARK 2: Modern Cyberpunk Blue-Lit Glass Skyscraper (Ref Image 2 center-right!)
                int w = 6, h = 30;
                for (int y = 0; y < h; y++)
                {
                    int cw = y > 24 ? 5 : w;
                    for (int x = -cw; x <= cw; x++)
                    for (int z = -cw; z <= cw; z++)
                    {
                        bool edge = Mathf.Abs(x) == cw || Mathf.Abs(z) == cw;
                        if (!edge && y < h - 1) continue;
                        bool corner = Mathf.Abs(x) == cw && Mathf.Abs(z) == cw;
                        if (corner && y >= 4 && y <= 24)
                        {
                            lights.Set(x, y, z, cyanNeon, true, 0.84f);
                            shell.Set(x, y, z, stoneDark);
                        }
                        else if (!corner && y >= 2 && y < h - 1 && y % 2 == 0 && ((x + y * 5 + z) % 3 != 0))
                        {
                            lights.Set(x, y, z, (y % 4 == 0) ? coolOffice : warmCream, true, 0.65f);
                            shell.Set(x, y, z, roofDark);
                        }
                        else
                        {
                            shell.Set(x, y, z, stoneDark);
                        }
                    }
                }
                shell.Box(-4, h, -4, 4, h, 4, roofDark);
                lights.Set(-4, h + 1, -4, Palette.LatticeCore, true, 0.92f);
                lights.Set(4, h + 1, 4, Palette.LatticeCore, true, 0.92f);
            }
            else
            {
                // VARIANTS 0..4: Wide, Chunky Urban Blocks with Cornices, WIDE Horizontal Windows & Neon Billboards!
                int wx = variant == 0 ? 7 : (variant == 1 ? 8 : (variant == 2 ? 6 : (variant == 3 ? 7 : 6)));
                int wz = variant == 0 ? 6 : (variant == 1 ? 5 : (variant == 2 ? 7 : (variant == 3 ? 6 : 6)));
                int h  = variant == 0 ? 11 : (variant == 1 ? 8 : (variant == 2 ? 14 : (variant == 3 ? 9 : 12)));
                Color wallMain = (variant % 3 == 0) ? stoneMid : ((variant % 3 == 1) ? brickWarm : stoneDark);
                Color wallTrim = stoneLight;

                for (int y = 0; y < h; y++)
                {
                    bool isCornice = (y == h - 1) || (y > 2 && y % 4 == 0);
                    bool isWindowFloor = (y >= 2 && y < h - 1 && (y % 2 == 0) && !isCornice);

                    for (int x = -wx; x <= wx; x++)
                    for (int z = -wz; z <= wz; z++)
                    {
                        bool onXWall = Mathf.Abs(x) == wx;
                        bool onZWall = Mathf.Abs(z) == wz;
                        if (!onXWall && !onZWall && y < h - 1) continue;

                        bool corner = onXWall && onZWall;
                        // Wide horizontal apartment/office window bays (3 voxels wide, separated by concrete pillars!)
                        bool inWideBayX = onZWall && !corner && (Mathf.Abs(x) < wx - 1) && ((x + 12) % 4 != 0);
                        bool inWideBayZ = onXWall && !corner && (Mathf.Abs(z) < wz - 1) && ((z + 12) % 4 != 0);

                        if (isWindowFloor && (inWideBayX || inWideBayZ))
                        {
                            // Group each 3-voxel bay so whole rooms turn on or off realistically!
                            int roomHash = Mathf.Abs((x / 4) * 13 + y * 7 + (z / 4) * 17 + variant * 5) % 10;
                            if (roomHash < 5)
                            {
                                Color wCol = roomHash == 0 ? coolOffice : (roomHash < 3 ? warmGold : warmCream);
                                lights.Set(x, y, z, wCol, true, 0.68f);
                                shell.Set(x, y, z, roofDark);
                            }
                            else
                            {
                                shell.Set(x, y, z, roofDark); // Dark unlit window bay
                            }
                        }
                        else if (y == 1 && !corner && (inWideBayX || inWideBayZ) && (Mathf.Abs(x) <= 3 || Mathf.Abs(z) <= 3))
                        {
                            // Ground-floor warm illuminated lobby / shopfront!
                            lights.Set(x, y, z, warmGold, true, 0.72f);
                            shell.Set(x, y, z, roofDark);
                        }
                        else
                        {
                            shell.Set(x, y, z, (corner || isCornice) ? wallTrim : wallMain);
                        }
                    }

                    // Projecting architectural cornice ledge (casts crisp baked Cycles AO shadow below!)
                    if (y == h - 1)
                    {
                        for (int x = -wx - 1; x <= wx + 1; x++)
                        {
                            shell.Set(x, y, wz + 1, wallTrim);
                            shell.Set(x, y, -wz - 1, wallTrim);
                        }
                        for (int z = -wz - 1; z <= wz + 1; z++)
                        {
                            shell.Set(wx + 1, y, z, wallTrim);
                            shell.Set(-wx - 1, y, z, wallTrim);
                        }
                    }
                }

                // Rooftop details: parapet, dark roof deck, HVAC box, stairwell penthouse & glowing neon billboard!
                shell.Box(-wx + 1, h - 1, -wz + 1, wx - 1, h - 1, wz - 1, roofDark);
                shell.Box(-2, h, -2, 1, h + 2, 1, stoneMid); // Rooftop penthouse
                shell.Box(2, h, -2, 4, h + 1, 0, stoneLight); // HVAC chiller

                // Crisp rectangular rooftop neon billboard (cyan, magenta-pink, or warm white — Ref Image 2!)
                Color signCol = variant == 0 ? cyanNeon : (variant == 1 ? pinkNeon : (variant == 2 ? warmCream : warmGold));
                if (variant <= 3)
                {
                    for (int x = -3; x <= 3; x++)
                    for (int y = h; y <= h + 2; y++)
                        lights.Set(x, y, wz, signCol, true, 0.80f);
                }
                // Vertical street-corner neon sign on variants 1 & 4
                if (variant == 1 || variant == 4)
                {
                    for (int y = 2; y <= Mathf.Min(h - 2, 7); y++)
                        lights.Set(wx + 1, y, wz - 1, variant == 1 ? cyanNeon : pinkNeon, true, 0.82f);
                }
            }

            var pair = (shell.BuildMesh($"CityBldgShell_{variant}"), lights.BuildMesh($"CityBldgLights_{variant}"));
            _buildingCache[variant] = pair;
            return pair;
        }
    }
}
