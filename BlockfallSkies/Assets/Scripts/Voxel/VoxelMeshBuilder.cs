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
        private static Mesh _c130Mesh, _fighterMesh, _droneMesh, _bomberMesh, _heliMesh, _rebuilderMesh, _citadelMesh, _propMesh, _cruiserMesh, _hangarMesh, _atcMesh, _islandMesh, _bayBridgeMesh, _cargoShipMesh, _lighthouseMesh, _craneMesh, _stadiumMesh, _constructionMesh;
        private static readonly Dictionary<int, (Mesh shell, Mesh lights)> _buildingCache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            _pbrMat = null;
            _c130Mesh = _fighterMesh = _droneMesh = _bomberMesh = _heliMesh = _rebuilderMesh = _citadelMesh = _propMesh = _cruiserMesh = _hangarMesh = _atcMesh = null;
            _islandMesh = _bayBridgeMesh = _cargoShipMesh = _lighthouseMesh = _craneMesh = _stadiumMesh = _constructionMesh = null;
            _buildingCache.Clear();
        }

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
            var g = new VoxelGridBuilder(0.22f, true);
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
                var g = new VoxelGridBuilder(0.17f);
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

            float s = 0.22f;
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

        /// <summary>Micro-voxel Arched Cargo Hangar for the Coastal Cargo Airbase!</summary>
        public static Mesh BuildCargoHangarMesh()
        {
            if (_hangarMesh != null) return _hangarMesh;
            var g = new VoxelGridBuilder(1.1f, true);
            Color cSteel = Palette.Hex("#3E4756");
            Color cRib   = Palette.Hex("#566378");
            Color cDark  = Palette.Hex("#202630");
            Color cWarm  = Palette.Hex("#FFD685");
            Color cRed   = Palette.LatticeCore;

            // Arched ribbed hangar shell (X: -12..12, Z: -16..16, height 13)
            for (int z = -16; z <= 16; z++)
            {
                bool rib = (z % 4 == 0);
                for (int x = -12; x <= 12; x++)
                {
                    int archH = Mathf.RoundToInt(11.5f - (x * x) * 0.042f);
                    Color wallCol = rib ? cRib : cSteel;
                    // Side walls
                    if (Mathf.Abs(x) == 12)
                    {
                        for (int y = 0; y <= archH; y++) g.Set(x, y, z, wallCol);
                    }
                    // Arched roof
                    g.Set(x, archH, z, wallCol);
                    if (rib) g.Set(x, archH + 1, z, cRib);

                    // Rear solid wall
                    if (z == -16)
                    {
                        for (int y = 0; y < archH; y++) g.Set(x, y, z, cDark);
                    }
                }
                // Warm interior ceiling work lights visible through open front hangar bay!
                if (z % 5 == 0 && z > -14 && z < 14)
                {
                    g.Set(-5, 9, z, cWarm, true, 0.80f);
                    g.Set(0, 10, z, cWarm, true, 0.85f);
                    g.Set(5, 9, z, cWarm, true, 0.80f);
                }
            }
            // Front yellow-amber caution header & roof red aviation beacons
            for (int x = -11; x <= 11; x += 2) g.Set(x, 10, 16, Palette.PatchMismatched);
            g.Set(0, 13, 16, cRed, true, 0.90f);
            g.Set(0, 13, -16, cRed, true, 0.90f);

            _hangarMesh = g.BuildMesh("CargoHangar_AO");
            return _hangarMesh;
        }

        /// <summary>Micro-voxel Air Traffic Control Tower for the Coastal Cargo Airbase!</summary>
        public static Mesh BuildAirportATCMesh()
        {
            if (_atcMesh != null) return _atcMesh;
            var g = new VoxelGridBuilder(0.95f, true);
            Color cConc  = Palette.Hex("#4B5566");
            Color cDark  = Palette.Hex("#262D3A");
            Color cLight = Palette.Hex("#78859A");
            Color cCyan  = Palette.EngineGlow;
            Color cWarm  = Palette.Hex("#FFE4A3");
            Color cRed   = Palette.LatticeCore;

            // Ground operations base
            g.Box(-6, 0, -6, 6, 4, 6, cConc);
            for (int x = -4; x <= 4; x += 2) g.Set(x, 2, 6, cWarm, true, 0.72f);

            // Tapered fluted control tower shaft (y: 5..24)
            for (int y = 5; y <= 24; y++)
            {
                int r = y < 12 ? 4 : 3;
                for (int x = -r; x <= r; x++)
                for (int z = -r; z <= r; z++)
                {
                    if (Mathf.Abs(x) == r && Mathf.Abs(z) == r) continue;
                    g.Set(x, y, z, (x == 0 || z == 0) ? cLight : cConc);
                }
            }

            // Overhanging 360-degree glass control cab (y: 25..30)
            g.Box(-6, 25, -6, 6, 25, 6, cDark);
            for (int x = -5; x <= 5; x++)
            for (int z = -5; z <= 5; z++)
            {
                bool edge = Mathf.Abs(x) == 5 || Mathf.Abs(z) == 5;
                if (!edge) continue;
                bool corner = Mathf.Abs(x) == 5 && Mathf.Abs(z) == 5;
                for (int y = 26; y <= 28; y++)
                {
                    if (corner) g.Set(x, y, z, cDark);
                    else g.Set(x, y, z, y == 27 ? cCyan : cWarm, true, 0.72f);
                }
            }
            g.Box(-6, 29, -6, 6, 30, 6, cLight);

            // Rooftop radar dome + antenna mast + red beacon
            g.Box(-2, 31, -2, 2, 33, 2, cLight);
            for (int y = 31; y <= 39; y++) g.Set(3, y, -3, cDark);
            g.Set(3, 40, -3, cRed, true, 0.94f);

            _atcMesh = g.BuildMesh("AirportATC_AO");
            return _atcMesh;
        }

        /// <summary>
        /// 5 ULTRA-DETAILED, HAND-CRAFTED MICRO-VOXEL ARCHITECTURAL BUILDINGS (voxelSize = 0.85m, ~2,000+ voxels each!):
        /// Deeply recessed multi-pane window bays, projecting stone sills & floor cornices, glowing ground shopfronts,
        /// rooftop water towers, AC chillers, and crisp neon billboards — reused cleanly across Valmora!
        /// 0: Stepped Neo-Urban Apartment & Shopfront Block
        /// 1: Wide L-Shaped Commercial Office Plaza with Vertical Neon Sign
        /// 2: Iconic Stepped Art-Deco Landmark Skyscraper (Ref Image 2 center-left!)
        /// 3: Iconic Modern Cyberpunk Cyan-Lit Glass Skyscraper (Ref Image 2 center-right!)
        /// 4: Coastal Harbor Industrial / Tech Terrace Complex
        /// </summary>
        public static (Mesh shell, Mesh lights) GetCityBuildingArchetype(int variant)
        {
            variant = Mathf.Abs(variant) % 5;
            if (_buildingCache.TryGetValue(variant, out var cached) && cached.shell != null && cached.lights != null)
                return cached;

            var shell = new VoxelGridBuilder(0.88f, false);
            var lights = new VoxelGridBuilder(0.88f, false);

            Color stoneDark  = Palette.Hex("#212733");
            Color stoneMid   = Palette.Hex("#364050");
            Color stoneLight = Palette.Hex("#505D70");
            Color brickWarm  = Palette.Hex("#4B3C3A");
            Color brickLight = Palette.Hex("#68534E");
            Color glassDark  = Palette.Hex("#141B26");
            Color roofDark   = Palette.Hex("#181D27");
            Color warmGold   = Palette.Hex("#FFD178");
            Color warmCream  = Palette.Hex("#FFF0C2");
            Color coolOffice = Palette.Hex("#9BE0FF");
            Color pinkNeon   = Palette.Hex("#FF5E9C");
            Color cyanNeon   = Palette.EngineGlow;

            if (variant == 2)
            {
                // HERO BUILDING 2: Grand 3-Stage Stepped Art-Deco Landmark Skyscraper (Ref Image 2 center-left!)
                int[] tierW = { 10, 7, 4 };
                int[] tierH = { 24, 38, 50 };
                for (int y = 0; y < 50; y++)
                {
                    int w = y < tierH[0] ? tierW[0] : (y < tierH[1] ? tierW[1] : tierW[2]);
                    bool isLedge = (y == 3 || y == tierH[0] - 1 || y == tierH[1] - 1 || y == 49);
                    for (int x = -w; x <= w; x++)
                    for (int z = -w; z <= w; z++)
                    {
                        bool onX = Mathf.Abs(x) == w;
                        bool onZ = Mathf.Abs(z) == w;
                        if (!onX && !onZ && !isLedge) continue;

                        bool corner = onX && onZ;
                        bool pilaster = (Mathf.Abs(x) % 3 == 0 && onZ) || (Mathf.Abs(z) % 3 == 0 && onX);
                        if (isLedge)
                        {
                            shell.Set(x, y, z, brickLight);
                            // Projecting cornice trim
                            if (onX) shell.Set(x + (x > 0 ? 1 : -1), y, z, brickLight);
                            if (onZ) shell.Set(x, y, z + (z > 0 ? 1 : -1), brickLight);
                        }
                        else if (corner || pilaster)
                        {
                            shell.Set(x, y, z, corner ? brickLight : brickWarm);
                        }
                        else if (y >= 4 && y % 3 != 0)
                        {
                            // Deeply recessed architectural window bay (stepped 1 voxel inward!)
                            int rx = onX ? x - (x > 0 ? 1 : -1) : x;
                            int rz = onZ ? z - (z > 0 ? 1 : -1) : z;
                            int h = Mathf.Abs((x / 3) * 17 + (y / 3) * 11 + (z / 3) * 13) % 10;
                            if (h < 6 || y > 38)
                            {
                                lights.Set(rx, y, rz, y > 36 ? warmCream : warmGold, true, 0.72f);
                                shell.Set(rx, y, rz, glassDark);
                            }
                            else shell.Set(rx, y, rz, glassDark);
                        }
                        else
                        {
                            shell.Set(x, y, z, brickWarm);
                        }
                    }
                }
                // Warm illuminated Art-Deco crown + tall stepped spire with red beacon
                shell.Box(-2, 50, -2, 2, 53, 2, brickLight);
                for (int x = -2; x <= 2; x += 2) { lights.Set(x, 52, 2, warmCream, true, 0.80f); lights.Set(x, 52, -2, warmCream, true, 0.80f); }
                for (int y = 54; y <= 68; y++) shell.Set(0, y, 0, stoneLight);
                lights.Set(0, 69, 0, Palette.LatticeCore, true, 0.94f);
            }
            else if (variant == 3)
            {
                // HERO BUILDING 3: Modern Cyberpunk Blue-Lit Glass Skyscraper (Ref Image 2 center-right!)
                int h = 44;
                for (int y = 0; y < h; y++)
                {
                    int w = y < 28 ? 9 : (y < 38 ? 7 : 5);
                    bool isFloorBand = (y % 4 == 0);
                    for (int x = -w; x <= w; x++)
                    for (int z = -w; z <= w; z++)
                    {
                        bool onX = Mathf.Abs(x) == w;
                        bool onZ = Mathf.Abs(z) == w;
                        if (!onX && !onZ && y < h - 1) continue;
                        bool corner = onX && onZ;
                        if (corner)
                        {
                            shell.Set(x, y, z, stoneMid);
                            if (y >= 4 && y <= 36)
                            {
                                lights.Set(x + (x > 0 ? 1 : -1), y, z, cyanNeon, true, 0.85f);
                            }
                        }
                        else if (isFloorBand)
                        {
                            shell.Set(x, y, z, stoneLight);
                        }
                        else if (y >= 2)
                        {
                            // Recessed dark curtain-wall glass with glowing horizontal office bands
                            int rx = onX ? x - (x > 0 ? 1 : -1) : x;
                            int rz = onZ ? z - (z > 0 ? 1 : -1) : z;
                            int roomH = Mathf.Abs((x / 4) * 19 + (y / 4) * 13 + (z / 4) * 7) % 10;
                            if (roomH < 5)
                            {
                                lights.Set(rx, y, rz, roomH < 2 ? coolOffice : warmCream, true, 0.68f);
                                shell.Set(rx, y, rz, glassDark);
                            }
                            else shell.Set(rx, y, rz, glassDark);
                        }
                        else shell.Set(x, y, z, stoneDark);
                    }
                }
                shell.Box(-4, h, -4, 4, h + 1, 4, roofDark);
                lights.Set(-4, h + 2, -4, Palette.LatticeCore, true, 0.92f);
                lights.Set(4, h + 2, 4, Palette.LatticeCore, true, 0.92f);
            }
            else
            {
                // HERO BUILDINGS 0, 1, 4: Ultra-Detailed Mid-Rise Urban Blocks (deeply recessed windows, awnings, water towers & billboards!)
                int wx = variant == 0 ? 11 : (variant == 1 ? 12 : 13);
                int wz = variant == 0 ? 9  : (variant == 1 ? 10 : 9);
                int h  = variant == 0 ? 18 : (variant == 1 ? 22 : 14);
                Color wallMain = variant == 0 ? brickWarm : (variant == 1 ? stoneMid : stoneDark);
                Color wallTrim = variant == 0 ? brickLight : stoneLight;

                for (int y = 0; y < h; y++)
                {
                    bool isGroundShop = (y >= 1 && y <= 3);
                    bool isAwning = (y == 4);
                    bool isCornice = (y == h - 1) || (y > 5 && y % 6 == 0);
                    bool isWinRow = (y >= 6 && y < h - 1 && ((y - 6) % 3 != 2) && !isCornice);

                    for (int x = -wx; x <= wx; x++)
                    for (int z = -wz; z <= wz; z++)
                    {
                        // Variant 1 has a realistic L-shaped architectural notch!
                        if (variant == 1 && x > 4 && z > 3) continue;

                        bool onX = Mathf.Abs(x) == wx || (variant == 1 && x == 4 && z > 3);
                        bool onZ = Mathf.Abs(z) == wz || (variant == 1 && z == 3 && x > 4);
                        if (!onX && !onZ && y < h - 1) continue;

                        bool corner = onX && onZ;
                        bool mullion = (!corner) && ((onZ && (x + 20) % 5 == 0) || (onX && (z + 20) % 5 == 0));

                        if (isAwning && !corner)
                        {
                            shell.Set(x, y, z, wallTrim);
                            // Projecting storefront canopy/awning (casts deep Cycles AO!)
                            if (onZ && Mathf.Abs(x) < wx - 1) shell.Set(x, y, z + (z > 0 ? 1 : -1), stoneDark);
                            if (onX && Mathf.Abs(z) < wz - 1) shell.Set(x + (x > 0 ? 1 : -1), y, z, stoneDark);
                        }
                        else if (isGroundShop && !corner && !mullion)
                        {
                            // Recessed glowing warm shopfronts at street level!
                            int rx = onX ? x - (x > 0 ? 1 : -1) : x;
                            int rz = onZ ? z - (z > 0 ? 1 : -1) : z;
                            lights.Set(rx, y, rz, y == 2 ? warmCream : warmGold, true, 0.74f);
                            shell.Set(rx, y, rz, glassDark);
                        }
                        else if (isWinRow && !corner && !mullion)
                        {
                            // Deeply RECESSED wide 4-voxel apartment/office window bays!
                            int rx = onX ? x - (x > 0 ? 1 : -1) : x;
                            int rz = onZ ? z - (z > 0 ? 1 : -1) : z;
                            int roomH = Mathf.Abs((x / 5) * 13 + (y / 3) * 17 + (z / 5) * 7 + variant * 3) % 10;
                            if (roomH < 5)
                            {
                                Color wCol = roomH == 0 ? coolOffice : (roomH < 3 ? warmGold : warmCream);
                                lights.Set(rx, y, rz, wCol, true, 0.70f);
                                shell.Set(rx, y, rz, glassDark);
                            }
                            else shell.Set(rx, y, rz, glassDark);
                        }
                        else
                        {
                            shell.Set(x, y, z, (corner || isCornice || mullion) ? wallTrim : wallMain);
                            if (isCornice && onZ) shell.Set(x, y, z + (z > 0 ? 1 : -1), wallTrim);
                            if (isCornice && onX) shell.Set(x + (x > 0 ? 1 : -1), y, z, wallTrim);
                        }
                    }
                }

                // Detailed rooftop deck: parapet, dark tar roof, stairwell penthouse, water tower & AC chillers!
                shell.Box(-wx + 1, h - 1, -wz + 1, (variant == 1 ? 3 : wx - 1), h - 1, (variant == 1 ? 2 : wz - 1), roofDark);
                shell.Box(-5, h, -4, -1, h + 3, 0, stoneMid);   // Stairwell penthouse
                shell.Box(2, h, -5, 6, h + 1, -2, stoneLight);  // HVAC chiller bank
                if (variant == 0)
                {
                    // Classic rooftop water tower on stilts!
                    shell.Set(-7, h, 3, stoneDark); shell.Set(-5, h, 3, stoneDark);
                    shell.Set(-7, h, 5, stoneDark); shell.Set(-5, h, 5, stoneDark);
                    shell.Box(-7, h + 1, 3, -5, h + 3, 5, brickWarm);
                    shell.Set(-6, h + 4, 4, stoneDark);
                }
                if (variant == 4)
                {
                    // Industrial communications mast + amber beacons
                    for (int y = h; y <= h + 8; y++) shell.Set(0, y, 0, stoneLight);
                    lights.Set(0, h + 9, 0, Palette.LatticeCore, true, 0.90f);
                }

                // Crisp glowing rooftop neon billboard + street-corner vertical neon sign (Ref Image 2!)
                Color signCol = variant == 0 ? cyanNeon : (variant == 1 ? pinkNeon : warmGold);
                for (int x = -5; x <= 5; x++)
                for (int y = h; y <= h + 3; y++)
                {
                    if (x == -5 || x == 5 || y == h || y == h + 3) shell.Set(x, y, wz, stoneDark);
                    else lights.Set(x, y, wz, signCol, true, 0.80f);
                }
                if (variant == 1)
                {
                    for (int y = 5; y <= 14; y++)
                        lights.Set(-wx - 1, y, wz - 2, cyanNeon, true, 0.84f);
                }
            }

            var pair = (shell.BuildMesh($"HeroBldgShell_{variant}"), lights.BuildMesh($"HeroBldgLights_{variant}"));
            _buildingCache[variant] = pair;
            return pair;
        }

        /// <summary>
        /// Organic Sculpted Valmora Bay Archipelago Island Terrain (ZERO giant rectangle!):
        /// - Natural curving crescent harbor bay, sandy/rocky shoreline cliffs,
        /// - Flat urban coastal plateau (z: 180..1100) with open green Central Park & plazas,
        /// - Dramatic stepped northern highland hills & pine ridges (y up to 165m!),
        /// - South-West Cargo Airbase Peninsula + 3 Outer Archipelago Islands!
        /// </summary>
        public static float SampleIslandElevation(float wx, float wz, out int biome)
        {
            // biome: 0 = ocean, 1 = rocky coast/sand, 2 = urban/airbase concrete, 3 = green park/grass, 4 = highland cliff/mountain
            biome = 0;

            // 1) South Cargo Airbase Peninsula (organic headland around x: -175..195, z: -490..-15)
            float airDx = (wx - 15f) / 185f;
            float airDz = (wz + 255f) / 245f;
            float airShape = airDx * airDx + airDz * airDz + 0.14f * Mathf.Sin(wx * 0.018f) * Mathf.Cos(wz * 0.015f);
            if (airShape < 1.0f)
            {
                biome = (airShape > 0.84f) ? 1 : 2;
                return airShape > 0.90f ? 2.5f : 1.0f;
            }

            // 2) Main Valmora Crescent Island (organic coastline curving around Harbor Bay + Northern Highland Ridge!)
            float noiseCoast = Mathf.Sin(wx * 0.0042f + 0.7f) * 150f + Mathf.Cos(wz * 0.0051f - 0.4f) * 120f + Mathf.Sin((wx + wz) * 0.009f) * 65f;
            float dx = (wx - 40f) / 1280f;
            float dz = (wz - 920f) / 860f;
            float radial = dx * dx + dz * dz + (noiseCoast / 1450f);

            // Carve a natural crescent Valmora Harbor Bay on the south edge (around x: -320..360, z: 50..360)!
            float bayDx = (wx - 10f) / 360f;
            float bayDz = (wz - 110f) / 240f;
            float bayCarve = Mathf.Exp(-(bayDx * bayDx + bayDz * bayDz) * 1.4f);
            radial += bayCarve * 0.42f;

            if (radial < 1.0f)
            {
                // Outer rocky coast rim
                if (radial > 0.88f)
                {
                    biome = 1;
                    return 3.5f + Mathf.PerlinNoise(wx * 0.01f + 3f, wz * 0.01f + 3f) * 5f;
                }

                // Northern Mountainous Highlands & Cliffs (z > 1120 or outer flanks |x| > 820)
                float hillMask = Mathf.Clamp01((wz - 1060f) / 420f) + Mathf.Clamp01((Mathf.Abs(wx) - 820f) / 320f) * 0.65f;
                if (hillMask > 0.08f)
                {
                    float n1 = Mathf.PerlinNoise(wx * 0.0028f + 11f, wz * 0.0028f + 7f);
                    float n2 = Mathf.PerlinNoise(wx * 0.0075f + 23f, wz * 0.0075f + 19f);
                    float elev = 10f + hillMask * (38f + n1 * 125f + n2 * 36f);
                    biome = elev > 62f ? 4 : 3;
                    return elev;
                }

                // Open Green Central Park & Coastal Promenades (breathing space inside the city!)
                float parkDist = new Vector2((wx + 240f) / 185f, (wz - 690f) / 145f).magnitude;
                float eastParkDist = new Vector2((wx - 480f) / 150f, (wz - 520f) / 120f).magnitude;
                if (parkDist < 1.0f || eastParkDist < 1.0f)
                {
                    biome = 3;
                    float hill = Mathf.PerlinNoise(wx * 0.012f, wz * 0.012f) * 8f;
                    return 3.5f + hill;
                }

                // Urban Valmora Mainland Plateau
                biome = 2;
                return 1.2f;
            }

            // 3) Outer Archipelago Islands (West Lighthouse Island, East Defense Atoll, South-East Breakwater Island!)
            (Vector2 c, float rx, float rz, float maxH)[] outerIslands =
            {
                (new Vector2(-620f, -120f), 195f, 155f, 36f),  // West Lighthouse Island
                (new Vector2(680f, -60f),   230f, 175f, 44f),  // East Pine & Radar Atoll
                (new Vector2(-540f, -540f), 165f, 130f, 24f)   // South-West Breakwater Isle
            };
            foreach (var isl in outerIslands)
            {
                float ix = (wx - isl.c.x) / isl.rx;
                float iz = (wz - isl.c.y) / isl.rz;
                float d2 = ix * ix + iz * iz + 0.16f * Mathf.Sin(wx * 0.025f) * Mathf.Cos(wz * 0.022f);
                if (d2 < 1.0f)
                {
                    float h = Mathf.Clamp01(1f - d2) * isl.maxH;
                    biome = h > 22f ? 4 : (h > 5f ? 3 : 1);
                    return 2.5f + h;
                }
            }

            return 0f;
        }

        /// <summary>Builds the organic stepped-voxel Valmora Archipelago terrain mesh (cliffs, beaches, hills & islands!).</summary>
        public static Mesh BuildValmoraArchipelagoMesh()
        {
            if (_islandMesh != null) return _islandMesh;
            float cell = 28f;
            float stepY = 10f;
            var g = new VoxelGridBuilder(cell, false);

            Color cSand  = Palette.Hex("#47443B");
            Color cRock  = Palette.Hex("#2F3642");
            Color cCliff = Palette.Hex("#3F4958");
            Color cGrass = Palette.Hex("#243B2A");
            Color cPark  = Palette.Hex("#2D4A33");
            Color cUrban = Palette.Hex("#1A202B");

            for (int gx = -56; gx <= 56; gx++)
            for (int gz = -26; gz <= 68; gz++)
            {
                float wx = gx * cell;
                float wz = gz * cell;
                float elev = SampleIslandElevation(wx, wz, out int biome);
                if (biome == 0) continue;

                // Keep flat urban/airbase plateau thin (covered by textured VoxelCityGround),
                // and sculpt rich multi-level voxel cliffs, rocky shores, green parks & highland hills!
                int topY = biome == 2 ? 0 : Mathf.Max(0, Mathf.RoundToInt(elev / stepY));
                for (int y = 0; y <= topY; y++)
                {
                    // Skip underground interior voxels below topY - 2 for lean triangle count
                    if (y < topY - 2 && y > 0) continue;
                    Color col;
                    if (biome == 2) col = cUrban;
                    else if (biome == 1) col = (y == 0) ? cSand : cRock;
                    else if (biome == 3) col = (y == topY) ? ((gx + gz) % 2 == 0 ? cPark : cGrass) : cRock;
                    else col = (y == topY && topY < 8) ? cGrass : (y % 2 == 0 ? cCliff : cRock);

                    g.Set(gx, y, gz, col);
                }
            }

            _islandMesh = g.BuildMesh("ValmoraArchipelago_Terrain");
            return _islandMesh;
        }

        /// <summary>Long Illuminated Suspension Bay Bridge connecting the Cargo Airbase to Downtown Valmora!</summary>
        public static Mesh BuildBayBridgeMesh()
        {
            if (_bayBridgeMesh != null) return _bayBridgeMesh;
            var g = new VoxelGridBuilder(2.2f, true);
            Color cDeck  = Palette.Hex("#232A36");
            Color cSteel = Palette.Hex("#4B576B");
            Color cTower = Palette.Hex("#6B7A90");
            Color cLamp  = Palette.Hex("#FFD684");
            Color cRed   = Palette.LatticeCore;

            // Long bridge deck (Z: -55..55 -> 242m span across the harbor!)
            for (int z = -55; z <= 55; z++)
            {
                for (int x = -4; x <= 4; x++)
                {
                    g.Set(x, 4, z, (Mathf.Abs(x) == 4) ? cSteel : cDeck);
                }
                if (z % 8 == 0)
                {
                    g.MirrorX(4, 6, z, cLamp, true, 0.80f);
                    g.MirrorX(4, 5, z, cSteel);
                }
            }
            // Twin towering suspension bridge pylons + red aircraft warning lights + suspension cables
            int[] pylonZ = { -26, 26 };
            foreach (int pz in pylonZ)
            {
                for (int y = 0; y <= 24; y++) g.MirrorX(5, y, pz, y % 3 == 0 ? cTower : cSteel);
                g.Box(-5, 16, pz, 5, 17, pz, cTower);
                g.Box(-5, 23, pz, 5, 24, pz, cTower);
                g.MirrorX(5, 25, pz, cRed, true, 0.92f);
            }
            // Sweeping catenary suspension cables
            for (int z = -52; z <= 52; z++)
            {
                float d1 = Mathf.Abs(z + 26f);
                float d2 = Mathf.Abs(z - 26f);
                float nearest = Mathf.Min(d1, d2);
                int cy = Mathf.Clamp(Mathf.RoundToInt(23f - nearest * nearest * 0.025f), 6, 23);
                g.MirrorX(5, cy, z, cSteel);
            }

            _bayBridgeMesh = g.BuildMesh("ValmoraBayBridge_AO");
            return _bayBridgeMesh;
        }

        /// <summary>Moored Harbor Cargo Ship with stacked containers & bridge lights!</summary>
        public static Mesh BuildCargoShipMesh()
        {
            if (_cargoShipMesh != null) return _cargoShipMesh;
            var g = new VoxelGridBuilder(1.6f, true);
            Color cHull  = Palette.Hex("#252C38");
            Color cRedH  = Palette.Hex("#6B2B25");
            Color cDeck  = Palette.Hex("#3C4656");
            Color cWhite = Palette.Hex("#9EA8B5");
            Color cBlue  = Palette.Hex("#2E5278");
            Color cAmber = Palette.Hex("#B87B35");
            Color cWarm  = Palette.Hex("#FFE094");

            for (int z = -18; z <= 18; z++)
            {
                int hw = z > 13 ? 2 : (z > 9 ? 3 : 4);
                for (int x = -hw; x <= hw; x++)
                {
                    g.Set(x, 0, z, cRedH);
                    g.Set(x, 1, z, cHull);
                    g.Set(x, 2, z, cDeck);
                }
            }
            // Stacked colored shipping containers
            for (int z = -8; z <= 10; z += 4)
            for (int x = -3; x <= 3; x += 2)
            {
                Color c = ((x + z) % 3 == 0) ? cRedH : (((x + z) % 2 == 0) ? cBlue : cAmber);
                g.Box(x, 3, z, x + 1, 5, z + 2, c);
            }
            // Stern bridge superstructure + glowing bridge windows & nav lights
            g.Box(-3, 3, -16, 3, 9, -11, cWhite);
            for (int x = -2; x <= 2; x++) g.Set(x, 8, -10, cWarm, true, 0.80f);
            g.Set(0, 11, -13, Palette.LatticeCore, true, 0.90f);

            _cargoShipMesh = g.BuildMesh("HarborCargoShip_AO");
            return _cargoShipMesh;
        }

        /// <summary>Coastal Island Lighthouse Tower with bright glowing beacon lantern!</summary>
        public static Mesh BuildLighthouseMesh()
        {
            if (_lighthouseMesh != null) return _lighthouseMesh;
            var g = new VoxelGridBuilder(1.2f, false);
            Color cWhite = Palette.Hex("#CBD5E1");
            Color cRed   = Palette.Hex("#9B2C2C");
            Color cDark  = Palette.Hex("#1E242E");
            Color cGlow  = Palette.Hex("#FFF3C4");

            for (int y = 0; y <= 22; y++)
            {
                int r = y < 8 ? 3 : 2;
                Color stripe = ((y / 4) % 2 == 0) ? cWhite : cRed;
                for (int x = -r; x <= r; x++)
                for (int z = -r; z <= r; z++)
                {
                    if (Mathf.Abs(x) == r && Mathf.Abs(z) == r) continue;
                    g.Set(x, y, z, stripe);
                }
            }
            g.Box(-3, 23, -3, 3, 23, 3, cDark);
            g.Box(-2, 24, -2, 2, 26, 2, cGlow, true, 0.94f);
            g.Box(-2, 27, -2, 2, 28, 2, cRed);

            _lighthouseMesh = g.BuildMesh("CoastalLighthouse_AO");
            return _lighthouseMesh;
        }

        /// <summary>Harbor Port Container Gantry Crane (industrial port silhouette!).</summary>
        public static Mesh BuildHarborCraneMesh()
        {
            if (_craneMesh != null) return _craneMesh;
            var g = new VoxelGridBuilder(1.3f, true);
            Color cOrange = Palette.Hex("#B85828");
            Color cDark   = Palette.Hex("#2A313E");
            Color cWarn   = Palette.Hex("#FFD675");

            for (int y = 0; y <= 20; y++)
            {
                g.MirrorX(3, y, -3, cOrange);
                g.MirrorX(3, y,  3, cOrange);
            }
            g.Box(-3, 14, -14, 3, 15, 16, cOrange); // Long horizontal crane boom out over the dock!
            g.Box(-2, 16, -2, 2, 18, 2, cDark);
            g.Set(0, 21, 0, Palette.LatticeCore, true, 0.90f);
            g.Set(0, 14, 16, cWarn, true, 0.85f);

            _craneMesh = g.BuildMesh("HarborCrane_AO");
            return _craneMesh;
        }

        /// <summary>Grand Valmora City Stadium: stepped oval seating bowl, lit green pitch, white field lines & 4 floodlight towers!</summary>
        public static Mesh BuildStadiumMesh()
        {
            if (_stadiumMesh != null) return _stadiumMesh;
            var g = new VoxelGridBuilder(2.2f, false);
            Color cConc   = Palette.Hex("#394352");
            Color cLight  = Palette.Hex("#64748B");
            Color cSeatA  = Palette.Hex("#2C4A70");
            Color cSeatB  = Palette.Hex("#3B5E8C");
            Color cTurfA  = Palette.Hex("#1E6B3A");
            Color cTurfB  = Palette.Hex("#247C44");
            Color cLine   = Palette.Hex("#E2E8F0");
            Color cFlood  = Palette.Hex("#FFF4D4");

            for (int x = -20; x <= 20; x++)
            for (int z = -15; z <= 15; z++)
            {
                float d = (x * x) / (20f * 20f) + (z * z) / (15f * 15f);
                if (d > 1.05f) continue;

                if (d < 0.48f)
                {
                    // Striped green stadium turf with crisp white pitch markings
                    bool onLine = Mathf.Abs(x) == 11 || Mathf.Abs(z) == 8 || x == 0 || (Mathf.Abs(x) <= 2 && Mathf.Abs(z) <= 2);
                    g.Set(x, 0, z, onLine ? cLine : ((x / 2) % 2 == 0 ? cTurfA : cTurfB));
                }
                else if (d < 0.85f)
                {
                    // Stepped tiered seating bowl
                    int tier = Mathf.Clamp(Mathf.RoundToInt((d - 0.48f) * 14f), 1, 5);
                    for (int y = 0; y <= tier; y++)
                        g.Set(x, y, z, y == tier ? ((tier % 2 == 0) ? cSeatA : cSeatB) : cConc);
                }
                else
                {
                    // Outer concrete stadium facade + roof rim
                    for (int y = 0; y <= 7; y++)
                        g.Set(x, y, z, y == 7 ? cLight : cConc);
                }
            }

            // 4 Towering Corner Floodlight Masts illuminating the pitch!
            (int fx, int fz)[] towers = { (-16, -11), (16, -11), (-16, 11), (16, 11) };
            foreach (var tw in towers)
            {
                for (int y = 6; y <= 16; y++) g.Set(tw.fx, y, tw.fz, cLight);
                g.Box(tw.fx - 1, 17, tw.fz - 1, tw.fx + 1, 18, tw.fz + 1, cFlood, true, 0.92f);
            }

            _stadiumMesh = g.BuildMesh("ValmoraStadium_AO");
            return _stadiumMesh;
        }

        /// <summary>Steel-Frame Building Under Construction with open floors, concrete core & yellow tower crane!</summary>
        public static Mesh BuildConstructionSiteMesh()
        {
            if (_constructionMesh != null) return _constructionMesh;
            var g = new VoxelGridBuilder(1.1f, true);
            Color cSteel  = Palette.Hex("#3B4656");
            Color cConc   = Palette.Hex("#4B5563");
            Color cCrane  = Palette.Hex("#D9A12B");
            Color cOrange = Palette.Hex("#FF6B2B");
            Color cWork   = Palette.Hex("#FFE094");

            // Concrete elevator core in center
            g.Box(-2, 0, -2, 2, 20, 2, cConc);
            // Exposed steel girder grid (open see-through floors!)
            for (int y = 0; y <= 18; y += 3)
            {
                for (int x = -8; x <= 8; x++)
                for (int z = -7; z <= 7; z++)
                {
                    if (y < 15 && (Mathf.Abs(x) == 8 || Mathf.Abs(z) == 7 || (x % 4 == 0 && z % 3 == 0)))
                        g.Set(x, y, z, cConc);
                    else if (y == 15 && (Mathf.Abs(x) == 8 || Mathf.Abs(z) == 7))
                        g.Set(x, y, z, cSteel);
                }
                // Corner vertical steel I-beams
                for (int dy = 1; dy <= 2; dy++)
                {
                    for (int sx = -8; sx <= 8; sx += 4)
                    {
                        g.Set(sx, y + dy, -7, cSteel);
                        g.Set(sx, y + dy,  7, cSteel);
                    }
                    g.Set(-8, y + dy, 0, cSteel);
                    g.Set( 8, y + dy, 0, cSteel);
                }
                // Warm work lights on active construction levels
                if (y == 6 || y == 12)
                {
                    g.Set(-6, y + 1, 6, cWork, true, 0.80f);
                    g.Set( 6, y + 1, -6, cWork, true, 0.80f);
                }
            }

            // Tall bright yellow Tower Crane rising above the frame with red safety warning light!
            for (int y = 0; y <= 28; y++) g.Set(5, y, 5, cCrane);
            g.Box(-10, 28, 5, 11, 29, 5, cCrane); // Long crane jib arm
            g.Set(-10, 29, 5, cOrange, true, 0.90f);
            g.Set( 11, 29, 5, cOrange, true, 0.90f);
            g.Set(  5, 30, 5, Palette.LatticeCore, true, 0.94f);
            // Hanging steel cable
            for (int y = 21; y <= 27; y++) g.Set(-5, y, 5, cSteel);

            _constructionMesh = g.BuildMesh("ConstructionSite_AO");
            return _constructionMesh;
        }
    }
}
