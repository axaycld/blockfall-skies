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
                    if (_voxels.ContainsKey(p + dirs[d])) continue;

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
    /// Builds and caches high-density micro-voxel hero & environment models matching the reference images:
    /// C-130 Cargo Plane (with spinning props), Patchwork Fighter (with wing badge & bolted armor),
    /// Red-Eyed Insectoid Korrin Drones, Heavy Bombers, Attack Helicopters, Lattice Rebuilders,
    /// Ornate Multi-Spire Lattice Citadels, and 4 detailed Night City Building archetypes.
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

        /// <summary>High-density C-130 Cargo Plane (Ref Image 1): ~750 micro-voxels + 4 spinning propellers!</summary>
        public static Mesh BuildC130CargoMesh()
        {
            if (_c130Mesh != null) return _c130Mesh;
            var g = new VoxelGridBuilder(0.24f);
            Color cLight = Palette.Hex("#6B775C");
            Color cMid   = Palette.Hex("#47523D");
            Color cDark  = Palette.Hex("#2C3426");
            Color cGlass = Palette.Hex("#0E1726");
            Color cSteel = Palette.Hex("#363E4A");
            Color cWheel = Palette.Hex("#14171D");
            Color cRed   = Palette.LatticeCore;
            Color cGreen = Palette.Hex("#34D399");

            Color Camo(int x, int y, int z)
            {
                int h = Mathf.Abs(x * 13 + y * 7 + z * 5) % 11;
                return h < 4 ? cLight : (h < 8 ? cMid : cDark);
            }

            // Muscular, chunky rounded twin-deck C-130 fuselage (width 7, height 7 -> looks heavy from behind!)
            for (int z = -16; z <= 13; z++)
            {
                int hw = z > 10 ? 1 : (z > 7 ? 2 : (z < -12 ? 1 : (z < -9 ? 2 : 3)));
                int hh = z > 11 ? 1 : (z > 8 ? 2 : (z < -13 ? 1 : (z < -9 ? 2 : 3)));
                for (int x = -hw; x <= hw; x++)
                for (int y = -hh; y <= hh; y++)
                {
                    if (Mathf.Abs(x) == 3 && Mathf.Abs(y) == 3) continue;
                    if (Mathf.Abs(x) == 3 && Mathf.Abs(y) == 2 && z < -6) continue;
                    if (z < -7 && y < -1) continue; // Upswept rear cargo ramp!
                    g.Set(x, y, z, Camo(x, y, z));
                }
            }
            // Side cargo door + small cabin portholes
            g.MirrorX(3, -1, -4, cDark);
            g.MirrorX(3, 0, -4, cDark);
            g.MirrorX(3, 0, 2, cGlass);
            g.MirrorX(3, 0, 5, cGlass);

            // Nose cone + dark multi-pane cockpit windshield
            g.Box(-1, -1, 14, 1, 0, 15, cDark);
            g.Set(0, -1, 16, cWheel);
            g.Box(-1, 1, 10, 1, 2, 12, cGlass);
            g.MirrorX(2, 1, 9, cGlass);

            // Tall, thick swept C-130 vertical tail fin + glowing red top strobe
            for (int y = 2; y <= 13; y++)
            {
                int zFront = -9 - (y - 2) / 2;
                int halfThick = y < 6 ? 1 : 0;
                for (int x = -halfThick; x <= halfThick; x++)
                for (int z = -16; z <= zFront; z++)
                    g.Set(x, y, z, Camo(x, y, z));
            }
            g.Set(0, 14, -16, cRed, true, 0.90f);

            // Horizontal tail stabilizers
            for (int x = 1; x <= 8; x++)
            for (int z = -16; z <= -12 - x / 3; z++)
                g.MirrorX(x, 2, z, Camo(x, 2, z));

            // High-mounted wide thick cargo wings (X: 3..20, 2 voxels thick near root!) + nav lights
            for (int x = 3; x <= 20; x++)
            {
                int zBack = -4 + (x - 3) / 5;
                int zFront = 5 - (x - 3) / 5;
                for (int z = zBack; z <= zFront; z++)
                {
                    g.Set(-x, 3, z, Camo(-x, 3, z));
                    g.Set(x, 3, z, Camo(x, 3, z));
                    if (x <= 12)
                    {
                        g.Set(-x, 2, z, Camo(-x, 2, z));
                        g.Set(x, 2, z, Camo(x, 2, z));
                    }
                }
            }
            g.Set(-20, 3, 1, cRed, true, 0.88f);
            g.Set(20, 3, 1, cGreen, true, 0.88f);

            // 4 Turboprop engine nacelles + exhaust ports
            int[] engX = { 7, 13 };
            foreach (int ex in engX)
            {
                for (int z = 0; z <= 7; z++)
                {
                    g.MirrorX(ex, 2, z, cSteel);
                    g.MirrorX(ex, 1, z, cDark);
                }
                g.MirrorX(ex, 2, 8, cWheel);
            }

            // Underbelly landing gear sponsons + twin dark wheels
            for (int z = -4; z <= 3; z++) g.MirrorX(3, -3, z, cDark);
            g.MirrorX(3, -4, -2, cWheel);
            g.MirrorX(3, -4, 1, cWheel);

            _c130Mesh = g.BuildMesh("C130_MicroVoxel");
            return _c130Mesh;
        }

        public static void AttachC130Propellers(Transform parent)
        {
            if (_propMesh == null)
            {
                var g = new VoxelGridBuilder(0.18f);
                Color blade = Palette.Hex("#262B33");
                Color tip = Palette.TargetAccent;
                g.Set(0, 0, 0, Palette.Hex("#9CA3AF"));
                for (int i = 1; i <= 4; i++)
                {
                    Color c = i == 4 ? tip : blade;
                    g.Set(i, 0, 0, c); g.Set(-i, 0, 0, c);
                    g.Set(0, i, 0, c); g.Set(0, -i, 0, c);
                }
                _propMesh = g.BuildMesh("C130_Propeller");
            }

            float s = 0.24f;
            float[] xs = { -13f, -7f, 7f, 13f };
            for (int i = 0; i < xs.Length; i++)
            {
                var p = AttachMesh(parent, $"Prop_{i}", _propMesh);
                p.transform.localPosition = new Vector3(xs[i] * s, 2f * s, 8.6f * s);
                var spin = p.AddComponent<C130PropSpinner>();
                spin.speed = (i % 2 == 0) ? 1150f : -1150f;
            }
        }

        /// <summary>High-density Patchwork Fighter (Ref Image 2): riveted steel, rust-red & tan plates + wing emblem!</summary>
        public static Mesh BuildPatchworkFighterMesh()
        {
            if (_fighterMesh != null) return _fighterMesh;
            var g = new VoxelGridBuilder(0.22f);
            Color cSteel = Palette.Hex("#7B8594");
            Color cDark  = Palette.Hex("#374151");
            Color cRust  = Palette.Hex("#9E3828");
            Color cTan   = Palette.Hex("#A88B59");
            Color cLight = Palette.Hex("#CBD5E1");
            Color cGlass = Palette.Hex("#182538");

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
            // Spine antenna + sharp nose + tinted recessed canopy
            g.Set(0, 2, -2, cSteel);
            g.Set(0, 3, -2, cLight);
            g.Set(0, 0, 14, cLight);
            g.Set(0, 0, 15, cDark);
            g.Box(-1, 2, 4, 1, 2, 8, cGlass);
            g.Set(0, 2, 9, Palette.EngineGlow, true, 0.40f);

            // Twin glowing HDR cyan-white afterburner exhausts
            g.MirrorX(1, 0, -13, Palette.EngineGlow, true, 0.92f);
            g.MirrorX(1, -1, -13, Palette.Hex("#E0F8FF"), true, 0.85f);

            // Twin tall canted tail fins (with rust-red armor patch!)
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
                    if (x >= 6 && x <= 10 && z >= -6 && z <= -2)
                    {
                        bool border = (x == 6 || x == 10 || z == -6 || z == -2);
                        bool innerRing = (x == 7 || x == 9 || z == -5 || z == -3);
                        rCol = border ? cLight : (innerRing ? Palette.PatchMismatched : cDark);
                    }
                    g.Set(-x, 0, z, lCol);
                    g.Set(x, 0, z, rCol);
                }
            }
            // Wingtip nav lights
            g.Set(-15, 0, -4, Palette.LatticeCore, true, 0.85f);
            g.Set(15, 0, -4, Palette.EngineGlow, true, 0.85f);

            _fighterMesh = g.BuildMesh("PatchworkFighter_MicroVoxel");
            return _fighterMesh;
        }

        /// <summary>Menacing Red-Eyed Korrin Hunter Drone (Ref Image 2): X-wing insectoid with HDR crimson eyes!</summary>
        public static Mesh BuildKorrinHunterDroneMesh()
        {
            if (_droneMesh != null) return _droneMesh;
            var g = new VoxelGridBuilder(0.28f);
            Color cBody = Palette.Hex("#252C38");
            Color cPlate = Palette.Hex("#556275");
            Color cRed = Palette.LatticeCore;

            g.Box(-2, -1, -3, 2, 1, 3, cBody);
            g.Box(-1, 2, -2, 1, 2, 2, cPlate);
            // Lower insectoid mandibles
            g.MirrorX(1, -2, 2, cPlate);
            g.MirrorX(1, -2, 3, cBody);
            // Glowing menacing crimson dual-eye visor at front!
            g.Set(-1, 0, 4, cRed, true, 0.94f);
            g.Set(1, 0, 4, cRed, true, 0.94f);
            g.Set(0, 0, 4, cBody);
            // Swept insectoid X-wings + red wingtip lights
            for (int x = 3; x <= 9; x++)
            {
                g.MirrorX(x, 0, 1 - x / 2, cPlate);
                g.MirrorX(x, 0, -x / 2, cBody);
                if (x <= 6) g.MirrorX(x, x - 2, -2, cPlate);
            }
            g.MirrorX(9, 0, -4, cRed, true, 0.88f);
            g.Set(0, 0, -4, Palette.PatchMismatched, true, 0.88f);
            _droneMesh = g.BuildMesh("KorrinDrone_MicroVoxel");
            return _droneMesh;
        }

        public static Mesh BuildHeavyBomberMesh()
        {
            if (_bomberMesh != null) return _bomberMesh;
            var g = new VoxelGridBuilder(0.32f);
            Color cHull = Palette.Hex("#2E3542");
            Color cTrim = Palette.Hex("#586375");
            g.Box(-2, -1, -8, 2, 1, 8, cHull);
            g.Box(-1, 2, 3, 1, 2, 6, Palette.LatticeCore, true, 0.72f);
            for (int x = 3; x <= 14; x++)
            {
                int zb = -4 - x / 3;
                int zf = 4 - x / 2;
                for (int z = zb; z <= zf; z++) g.MirrorX(x, 0, z, (x % 4 == 0) ? cTrim : cHull);
            }
            g.MirrorX(6, -1, 1, Palette.PatchMismatched, true, 0.82f);
            g.MirrorX(11, -1, -2, Palette.PatchMismatched, true, 0.82f);
            for (int y = 2; y <= 6; y++) g.Set(0, y, -8, cTrim);
            _bomberMesh = g.BuildMesh("HeavyBomber_MicroVoxel");
            return _bomberMesh;
        }

        public static Mesh BuildAttackHelicopterMesh()
        {
            if (_heliMesh != null) return _heliMesh;
            var g = new VoxelGridBuilder(0.28f);
            Color cHull = Palette.Hex("#313B47");
            Color cTrim = Palette.Hex("#5A6878");
            g.Box(-1, -1, -2, 1, 1, 5, cHull);
            g.Set(0, 0, 6, Palette.LatticeCore, true, 0.85f); // Nose optics
            g.Box(0, 0, -9, 0, 0, -3, cTrim); // Tail boom
            g.Box(0, 1, -9, 0, 3, -8, cHull); // Tail fin
            for (int x = 2; x <= 5; x++) g.MirrorX(x, 0, 1, cTrim); // Stub weapon wings
            g.MirrorX(4, -1, 2, Palette.PatchMismatched, true, 0.75f); // Rocket pods
            _heliMesh = g.BuildMesh("AttackHeli_MicroVoxel");
            return _heliMesh;
        }

        public static Mesh BuildLatticeRebuilderMesh()
        {
            if (_rebuilderMesh != null) return _rebuilderMesh;
            var g = new VoxelGridBuilder(0.32f);
            Color cArmor = Palette.Hex("#364152");
            Color cSteel = Palette.Hex("#64748B");
            g.Box(-2, -2, -5, 2, 2, 5, cArmor);
            for (int z = -4; z <= 4; z += 2)
            {
                g.MirrorX(3, 1, z, cSteel);
                g.MirrorX(3, -1, z, cSteel);
                g.MirrorX(4, 0, z, Palette.EngineGlow, true, 0.82f);
            }
            g.Set(0, 0, 6, Palette.EngineGlow, true, 0.90f);
            g.Set(0, 0, -6, Palette.LatticeCore, true, 0.88f);
            _rebuilderMesh = g.BuildMesh("LatticeRebuilder_MicroVoxel");
            return _rebuilderMesh;
        }

        /// <summary>Colossal micro-voxel Korrin Siege Cruiser warship (M1 raining fire dreadnought!).</summary>
        public static Mesh BuildSiegeCruiserMesh()
        {
            if (_cruiserMesh != null) return _cruiserMesh;
            var g = new VoxelGridBuilder(3.2f);
            Color cDark  = Palette.Hex("#1E2430");
            Color cHull  = Palette.Hex("#323B4B");
            Color cArmor = Palette.Hex("#4B5568");
            Color cRed   = Palette.LatticeCore;
            Color cAmber = Palette.PatchMismatched;

            // Massive armored wedge hull (Z: -18..18, X: -8..8)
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
            // Armored command tower + red bridge slit
            g.Box(-3, 4, -12, 3, 7, -4, cHull);
            g.Box(-2, 8, -10, 2, 9, -6, cArmor);
            g.Box(-2, 6, -3, 2, 6, -3, cRed, true, 0.90f);
            g.Set(0, 10, -8, cRed, true, 0.92f);

            // Glowing crimson ventral bomb-bay trenches (dropping fire!)
            for (int z = -10; z <= 12; z += 4)
            {
                g.Set(0, -4, z, cRed, true, 0.92f);
                g.MirrorX(3, -3, z, cAmber, true, 0.80f);
            }
            // Side broadside red warning lights
            for (int z = -12; z <= 10; z += 5)
                g.MirrorX(8, 0, z, cRed, true, 0.85f);

            // 4 Huge glowing crimson-orange stern thrusters
            g.MirrorX(3, 0, -19, cAmber, true, 0.92f);
            g.MirrorX(3, -1, -19, cRed, true, 0.90f);
            g.MirrorX(6, 0, -17, cAmber, true, 0.88f);

            _cruiserMesh = g.BuildMesh("KorrinSiegeCruiser_MicroVoxel");
            return _cruiserMesh;
        }

        /// <summary>
        /// Ornate Multi-Spire Floating Lattice Sky Citadel (Ref Images 1 & 2):
        /// ~1,300 micro-voxels in 1 culled mesh with stepped decks, underside thruster ribs,
        /// dozens of warm/cyan hull lights, and 5 tall spires topped with glowing red beacons.
        /// </summary>
        public static Mesh BuildLatticeCitadelMesh()
        {
            if (_citadelMesh != null) return _citadelMesh;
            var g = new VoxelGridBuilder(2.2f);
            Color cDark  = Palette.Hex("#252E3D");
            Color cMid   = Palette.Hex("#475569");
            Color cLight = Palette.Hex("#7C8BA1");
            Color cWarm  = Palette.Hex("#FFE6A3");
            Color cCyan  = Palette.EngineGlow;
            Color cRed   = Palette.LatticeCore;

            // Main octagonal stepped armored platform (radius ~18 voxels = ~80m wide!)
            for (int x = -18; x <= 18; x++)
            for (int z = -18; z <= 18; z++)
            {
                int manh = Mathf.Abs(x) + Mathf.Abs(z);
                int cheb = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                if (manh > 25) continue;

                // Lower hull deck (y: -1..1)
                if (cheb <= 16)
                {
                    g.Set(x, 0, z, (x + z) % 3 == 0 ? cMid : cDark);
                    if (cheb <= 13) g.Set(x, 1, z, cMid);
                    if (cheb <= 11) g.Set(x, -1, z, cDark);
                }

                // Protruding cross docking arms
                if ((Mathf.Abs(x) <= 4 || Mathf.Abs(z) <= 4) && cheb <= 18)
                {
                    g.Set(x, 0, z, cLight);
                    if (cheb == 18 && (x == 0 || z == 0))
                        g.Set(x, 0, z, cRed, true, 0.85f);
                }

                // Glowing underside ring lights + rim warm lights
                if (cheb == 12 && (x % 3 == 0 || z % 3 == 0))
                    g.Set(x, -1, z, cCyan, true, 0.78f);
                if (cheb == 14 && (x % 4 == 0 && z % 4 == 0))
                    g.Set(x, 1, z, cWarm, true, 0.70f);
            }

            // Mid & upper terraced citadel tiers
            g.Box(-9, 2, -9, 9, 3, 9, cMid);
            g.Box(-6, 4, -6, 6, 5, 6, cLight);
            for (int x = -9; x <= 9; x += 3)
            {
                g.Set(x, 2, 9, cWarm, true, 0.72f);
                g.Set(x, 2, -9, cWarm, true, 0.72f);
                g.Set(9, 2, x, cWarm, true, 0.72f);
                g.Set(-9, 2, x, cWarm, true, 0.72f);
            }

            // Central underside reactor ring (glowing cyan)
            for (int x = -5; x <= 5; x++)
            for (int z = -5; z <= 5; z++)
            {
                int d2 = x * x + z * z;
                if (d2 >= 14 && d2 <= 26)
                {
                    g.Set(x, -2, z, cDark);
                    g.Set(x, -3, z, cCyan, true, 0.90f);
                }
            }

            // 4 Hanging underside thruster pylons
            int[] py = { -11, 11 };
            foreach (int px in py)
            foreach (int pz in py)
            {
                for (int y = -5; y <= -1; y++) g.Set(px, y, pz, cMid);
                g.Set(px, -6, pz, cCyan, true, 0.88f);
            }

            // 5 Stepped voxel spires with glowing HDR red aviation tips
            (int sx, int sz, int sh)[] spires =
            {
                (0, 0, 14),
                (-7, -7, 9), (7, -7, 9), (-7, 7, 9), (7, 7, 9)
            };
            foreach (var sp in spires)
            {
                for (int y = 4; y <= 4 + sp.sh; y++)
                {
                    int r = y < 4 + sp.sh / 2 ? 1 : 0;
                    for (int dx = -r; dx <= r; dx++)
                    for (int dz = -r; dz <= r; dz++)
                        g.Set(sp.sx + dx, y, sp.sz + dz, (y % 2 == 0) ? cLight : cMid);
                }
                g.Set(sp.sx, 5 + sp.sh, sp.sz, cRed, true, 0.94f);
            }

            _citadelMesh = g.BuildMesh("LatticeCitadel_MicroVoxel");
            return _citadelMesh;
        }

        /// <summary>
        /// Cached high-detail micro-voxel city building archetypes (shell + separate lit windows mesh
        /// so M1's city blackout can toggle building windows off cleanly!).
        /// </summary>
        public static (Mesh shell, Mesh lights) GetCityBuildingArchetype(int variant)
        {
            variant = Mathf.Abs(variant) % 4;
            if (_buildingCache.TryGetValue(variant, out var cached)) return cached;

            var shell = new VoxelGridBuilder(1.6f);
            var lights = new VoxelGridBuilder(1.6f);

            Color wallA = variant % 2 == 0 ? Palette.Hex("#202633") : Palette.Hex("#1A1F2B");
            Color wallB = Palette.Hex("#2B3342");
            Color roof  = Palette.Hex("#141923");
            Color warm  = Palette.Hex("#FFD98A");
            Color cool  = Palette.Hex("#88D4FF");
            Color neon  = variant == 0 ? Palette.EngineGlow : (variant == 1 ? Palette.Hex("#FF5E9C") : (variant == 2 ? Palette.TargetAccent : Palette.Hex("#60A5FA")));

            int w = variant == 1 ? 5 : 4;
            int h = variant == 0 ? 22 : (variant == 1 ? 12 : (variant == 2 ? 17 : 9));

            // Main tower body with subtle architectural setbacks
            for (int y = 0; y < h; y++)
            {
                int curW = (variant == 0 && y > h - 6) ? w - 1 : w;
                for (int x = -curW; x <= curW; x++)
                for (int z = -curW; z <= curW; z++)
                {
                    bool edge = Mathf.Abs(x) == curW || Mathf.Abs(z) == curW;
                    if (!edge && y < h - 1) continue; // Hollow interior = faster mesh build!

                    bool corner = Mathf.Abs(x) == curW && Mathf.Abs(z) == curW;
                    bool isWindowRow = y >= 2 && y < h - 1 && (y % 2 == 0);
                    bool isWindowCol = ((Mathf.Abs(x) % 2 == 1) || (Mathf.Abs(z) % 2 == 1)) && !corner;

                    if (isWindowRow && isWindowCol && ((x * 7 + y * 5 + z * 3 + variant) % 4 != 0))
                    {
                        Color winCol = ((y + variant) % 5 == 0) ? cool : warm;
                        lights.Set(x, y, z, winCol, true, 0.72f);
                        shell.Set(x, y, z, roof); // Dark unlit window backing during blackout
                    }
                    else
                    {
                        shell.Set(x, y, z, corner ? wallB : wallA);
                    }
                }
            }

            // Rooftop details: parapet, HVAC, and tall spire with red beacon on skyscrapers
            int topW = variant == 0 ? w - 1 : w;
            shell.Box(-topW, h, -topW, topW, h, topW, roof);
            shell.Box(-1, h + 1, -1, 1, h + 2, 1, wallB);
            if (variant == 0 || variant == 2)
            {
                for (int y = h + 1; y <= h + 7; y++) shell.Set(0, y, 0, wallB);
                lights.Set(0, h + 8, 0, Palette.LatticeCore, true, 0.92f);
            }

            // Glowing neon storefront sign + vertical cyberpunk neon strip
            for (int x = -2; x <= 2; x++)
                lights.Set(x, 1, w + 1, neon, true, 0.82f);
            if (variant == 2)
            {
                for (int y = 3; y < h - 2; y++)
                    lights.Set(w + 1, y, 0, neon, true, 0.80f);
            }

            var pair = (shell.BuildMesh($"CityBldgShell_{variant}"), lights.BuildMesh($"CityBldgLights_{variant}"));
            _buildingCache[variant] = pair;
            return pair;
        }
    }
}
