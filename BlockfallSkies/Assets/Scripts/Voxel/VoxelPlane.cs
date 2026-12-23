using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    public enum VoxelRole
    {
        Fuselage,
        LeftWing,
        RightWing,
        Engine,
        Cockpit
    }

    /// <summary>
    /// Uniform-cube-grid voxel fighter with flat-AO shading, clean silhouette,
    /// subtle cube exhaust puffs, and mismatched salvage scars.
    /// </summary>
    public class VoxelPlane : MonoBehaviour
    {
        [SerializeField] private float voxelSize = 0.56f;

        private class VoxelCell
        {
            public Vector3Int GridPos;
            public VoxelRole Role;
            public Color BaseColor;
            public GameObject BlockObj;
            public bool Intact;
            public bool IsSpar;
        }

        private readonly List<VoxelCell> _cells = new();
        private Material _flatMat;
        private Material _glowMat;
        private MaterialPropertyBlock _mpb;
        private TrailRenderer _leftTrail;
        private TrailRenderer _rightTrail;

        private int _leftWingMax, _leftWingNow;
        private int _rightWingMax, _rightWingNow;
        private int _engineMax, _engineNow;
        private int _destructibleMax, _destructibleNow;

        public float LeftWingRatio => _leftWingMax > 0 ? (float)_leftWingNow / _leftWingMax : 1f;
        public float RightWingRatio => _rightWingMax > 0 ? (float)_rightWingNow / _rightWingMax : 1f;
        public float EngineRatio => _engineMax > 0 ? (float)_engineNow / _engineMax : 1f;
        public float IntegrityRatio => _destructibleMax > 0 ? (float)_destructibleNow / _destructibleMax : 1f;
        public bool IsDestroyed => _destructibleNow <= 0;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            Shader flatShader = Shader.Find("BlockfallSkies/VoxelFlatAO")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            _flatMat = new Material(flatShader);
            _glowMat = new Material(flatShader);
            _glowMat.SetColor("_BaseColor", Palette.EngineGlow);
            _glowMat.SetColor("_EmissionColor", Palette.EngineGlow * 1.4f);

            BuildPatchworkFighter();
        }

        public void BuildPatchworkFighter()
        {
            foreach (var cell in _cells)
            {
                if (cell.BlockObj != null) Destroy(cell.BlockObj);
            }
            _cells.Clear();
            _leftWingMax = _rightWingMax = _engineMax = _destructibleMax = 0;

            // Uniform 1:1:1 cube grid fuselage spine (Z: -5 to +6)
            for (int z = -5; z <= 6; z++)
            {
                bool isCockpit = (z >= 1 && z <= 3);
                Color col = z >= 5 ? Palette.HullSecondary : Palette.HullPrimary;
                AddVoxel(0, 0, z, isCockpit ? VoxelRole.Cockpit : VoxelRole.Fuselage, col, false);

                if (isCockpit)
                    AddVoxel(0, 1, z, VoxelRole.Cockpit, Palette.EngineGlow, true);

                if (z >= -4 && z <= 2)
                {
                    AddVoxel(-1, 0, z, VoxelRole.Fuselage, Palette.HullSecondary);
                    AddVoxel(1, 0, z, VoxelRole.Fuselage, Palette.HullSecondary);
                }
            }

            // Twin glowing engine nozzles
            AddVoxel(-1, 0, -5, VoxelRole.Engine, Palette.EngineGlow, true);
            AddVoxel(1, 0, -5, VoxelRole.Engine, Palette.EngineGlow, true);

            // Twin vertical tail fins (Patchwork amber tip)
            for (int y = 1; y <= 2; y++)
            {
                AddVoxel(-1, y, -4, VoxelRole.Fuselage, y == 2 ? Palette.PatchMismatched : Palette.HullSecondary);
                AddVoxel(1, y, -4, VoxelRole.Fuselage, y == 2 ? Palette.PatchMismatched : Palette.HullSecondary);
            }

            // Fuselage & Wings: inner wing roots (|x| <= 4) marked as structural spars so plane never turns into a wingless brick
            for (int x = 2; x <= 6; x++)
            {
                int zStart = -4 + (x - 2) / 2;
                int chord = Mathf.Max(1, 4 - (x - 2) / 2);
                for (int c = 0; c < chord; c++)
                {
                    int z = zStart + c;
                    bool spar = (x <= 3 && c == 1);
                    AddVoxel(-x, 0, z, VoxelRole.LeftWing, Palette.HullPrimary, false, spar);
                    Color rCol = (x >= 5) ? Palette.PatchKorrin : Palette.HullPrimary;
                    AddVoxel(x, 0, z, VoxelRole.RightWing, rCol, false, spar);
                }
            }

            SetupWingtipTrails();
            RecountStats();
        }

        public void BuildCargoFreighter()
        {
            foreach (var cell in _cells)
            {
                if (cell.BlockObj != null) Destroy(cell.BlockObj);
            }
            _cells.Clear();
            _leftWingMax = _rightWingMax = _engineMax = _destructibleMax = 0;

            // C-130 style voxel cargo plane (mottled olive/sage camo, tall stepped tail, 4 engines)
            for (int z = -6; z <= 6; z++)
            {
                int maxY = (z <= 3) ? 2 : 1;
                for (int y = 0; y <= maxY; y++)
                {
                    bool cockpit = (z >= 4 && y == 1);
                    Color c = cockpit ? Palette.EngineGlow : (((xSum(0, y, z)) % 2 == 0) ? Palette.CargoCamoLight : Palette.CargoCamoDark);
                    AddVoxel(0, y, z, cockpit ? VoxelRole.Cockpit : VoxelRole.Fuselage, c, cockpit);

                    if (z >= -4 && z <= 4 && y <= 1)
                    {
                        AddVoxel(-1, y, z, VoxelRole.Fuselage, ((y + z) % 2 == 0) ? Palette.CargoCamoDark : Palette.CargoCamoLight);
                        AddVoxel(1, y, z, VoxelRole.Fuselage, ((y + z) % 2 != 0) ? Palette.CargoCamoDark : Palette.CargoCamoLight);
                    }
                }
            }

            // Tall stepped vertical tail fin
            for (int y = 3; y <= 6; y++)
            {
                AddVoxel(0, y, -5, VoxelRole.Fuselage, y % 2 == 0 ? Palette.CargoCamoLight : Palette.CargoCamoDark);
                if (y <= 5) AddVoxel(0, y, -6, VoxelRole.Fuselage, Palette.CargoCamoDark);
            }
            // Horizontal stabilizers
            for (int x = 1; x <= 3; x++)
            {
                AddVoxel(-x, 2, -5, VoxelRole.Fuselage, Palette.CargoCamoDark);
                AddVoxel(x, 2, -5, VoxelRole.Fuselage, Palette.CargoCamoDark);
            }

            // Broad high-mounted cargo wings (X: 2..8) with green/red wingtip nav lights
            for (int x = 2; x <= 8; x++)
            {
                int zMin = -1;
                int zMax = x <= 5 ? 2 : 1;
                for (int z = zMin; z <= zMax; z++)
                {
                    bool tip = (x == 8 && z == 1);
                    bool spar = (x <= 5 && z == 0);
                    Color lCol = tip ? Palette.LatticeCore : (((x + z) % 2 == 0) ? Palette.CargoCamoLight : Palette.CargoCamoDark);
                    Color rCol = tip ? Palette.EngineGlow : (((x + z) % 2 != 0) ? Palette.CargoCamoLight : Palette.CargoCamoDark);
                    AddVoxel(-x, 2, z, VoxelRole.LeftWing, lCol, tip, spar);
                    AddVoxel(x, 2, z, VoxelRole.RightWing, rCol, tip, spar);
                }
            }

            // 4 wing-mounted turboprop engines
            int[] engX = { -5, -3, 3, 5 };
            foreach (int ex in engX)
            {
                AddVoxel(ex, 1, 2, VoxelRole.Engine, Palette.HullSecondary, false);
                AddVoxel(ex, 1, 3, VoxelRole.Engine, Palette.TargetAccent, true);
            }

            SetupWingtipTrails();
            RecountStats();
        }

        private static int xSum(int x, int y, int z) => Mathf.Abs(x + y * 3 + z * 7);

        public void AttachEmbeddedDrone()
        {
            AddVoxel(5, 1, 0, VoxelRole.RightWing, Palette.LatticeCore, true);
            AddVoxel(5, 2, 0, VoxelRole.RightWing, Palette.PatchKorrin, false);
            RecountStats();
        }

        private void SetupWingtipTrails()
        {
            if (_leftTrail == null) _leftTrail = CreateTrail("LeftWingTrail", new Vector3(-6f * voxelSize, 0f, -2f * voxelSize));
            if (_rightTrail == null) _rightTrail = CreateTrail("RightWingTrail", new Vector3(6f * voxelSize, 0f, -2f * voxelSize));
        }

        private TrailRenderer CreateTrail(string trailName, Vector3 localPos)
        {
            var go = new GameObject(trailName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.65f;
            tr.startWidth = 0.16f;
            tr.endWidth = 0.01f;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            tr.sharedMaterial = new Material(unlit) { color = Palette.EngineGlow };
            tr.startColor = new Color(Palette.EngineGlow.r, Palette.EngineGlow.g, Palette.EngineGlow.b, 0.55f);
            tr.endColor = new Color(Palette.EngineGlow.r, Palette.EngineGlow.g, Palette.EngineGlow.b, 0f);
            return tr;
        }

        private void AddVoxel(int x, int y, int z, VoxelRole role, Color color, bool emissive = false, bool isSpar = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(x * voxelSize, y * voxelSize, z * voxelSize);
            go.transform.localScale = Vector3.one * voxelSize;
            Destroy(go.GetComponent<Collider>());

            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = emissive ? _glowMat : _flatMat;
            if (!emissive)
            {
                _mpb.SetColor("_BaseColor", color);
                mr.SetPropertyBlock(_mpb);
            }

            _cells.Add(new VoxelCell
            {
                GridPos = new Vector3Int(x, y, z),
                Role = role,
                BaseColor = color,
                BlockObj = go,
                Intact = true,
                IsSpar = isSpar
            });
        }

        public void DamageAtWorldPoint(Vector3 worldHit, int count = 3)
        {
            Vector3 localHit = transform.InverseTransformPoint(worldHit);
            var intactList = _cells.FindAll(c => c.Intact && c.Role != VoxelRole.Cockpit);

            // Destroy outer skin first; structural wing spars (IsSpar) char & shrink instead of vanishing
            // so the plane always keeps a battered, scarred wing silhouette instead of turning into a brick!
            intactList.Sort((a, b) =>
            {
                int aPri = (a.IsSpar ? -100 : 0) + Mathf.Abs(a.GridPos.x) * 10 + Mathf.Max(0, a.GridPos.y - 1) * 5;
                int bPri = (b.IsSpar ? -100 : 0) + Mathf.Abs(b.GridPos.x) * 10 + Mathf.Max(0, b.GridPos.y - 1) * 5;
                if (aPri != bPri) return bPri.CompareTo(aPri);

                float da = (a.BlockObj.transform.localPosition - localHit).sqrMagnitude;
                float db = (b.BlockObj.transform.localPosition - localHit).sqrMagnitude;
                return da.CompareTo(db);
            });

            int removed = 0;
            foreach (var cell in intactList)
            {
                if (removed >= count) break;
                cell.Intact = false;
                if (cell.IsSpar)
                {
                    // Keep charred, jagged wing spar visible (0.6x scale, dark scarred tint)
                    cell.BlockObj.transform.localScale = Vector3.one * (voxelSize * 0.62f);
                    var mr = cell.BlockObj.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = _flatMat;
                    _mpb.SetColor("_BaseColor", Palette.HullSecondary);
                    mr.SetPropertyBlock(_mpb);
                }
                else
                {
                    cell.BlockObj.SetActive(false);
                }
                SpawnDebris(cell.BlockObj.transform.position, cell.BaseColor);
                removed++;
            }

            PruneFloatingBlocks();
            RecountStats();
        }

        private void PruneFloatingBlocks()
        {
            var lookup = new Dictionary<Vector3Int, VoxelCell>();
            var visited = new HashSet<Vector3Int>();
            var queue = new Queue<Vector3Int>();

            foreach (var c in _cells)
            {
                if (!c.Intact) continue;
                lookup[c.GridPos] = c;
                if (c.Role == VoxelRole.Cockpit || (c.GridPos.x == 0 && c.GridPos.y == 0))
                {
                    if (visited.Add(c.GridPos)) queue.Enqueue(c.GridPos);
                }
            }

            Vector3Int[] dirs =
            {
                Vector3Int.right, Vector3Int.left,
                Vector3Int.up, Vector3Int.down,
                new(0, 0, 1), new(0, 0, -1)
            };

            while (queue.Count > 0)
            {
                Vector3Int cur = queue.Dequeue();
                foreach (var d in dirs)
                {
                    Vector3Int next = cur + d;
                    if (lookup.ContainsKey(next) && visited.Add(next))
                        queue.Enqueue(next);
                }
            }

            foreach (var c in _cells)
            {
                if (c.Intact && !visited.Contains(c.GridPos))
                {
                    c.Intact = false;
                    if (c.IsSpar)
                    {
                        c.BlockObj.transform.localScale = Vector3.one * (voxelSize * 0.62f);
                        var mr = c.BlockObj.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = _flatMat;
                        _mpb.SetColor("_BaseColor", Palette.HullSecondary);
                        mr.SetPropertyBlock(_mpb);
                    }
                    else
                    {
                        c.BlockObj.SetActive(false);
                    }
                    SpawnDebris(c.BlockObj.transform.position, c.BaseColor);
                }
            }
        }

        public int RepairMissingWithSalvage(Color scarColor, int maxBlocks = 6)
        {
            int repaired = 0;
            foreach (var cell in _cells)
            {
                if (repaired >= maxBlocks) break;
                if (cell.Intact) continue;

                cell.Intact = true;
                cell.BaseColor = scarColor;
                cell.BlockObj.SetActive(true);
                var mr = cell.BlockObj.GetComponent<MeshRenderer>();
                _mpb.SetColor("_BaseColor", scarColor);
                mr.SetPropertyBlock(_mpb);
                repaired++;
            }
            RecountStats();
            return repaired;
        }

        private void RecountStats()
        {
            _leftWingMax = _leftWingNow = 0;
            _rightWingMax = _rightWingNow = 0;
            _engineMax = _engineNow = 0;
            _destructibleMax = _destructibleNow = 0;

            foreach (var c in _cells)
            {
                if (c.Role != VoxelRole.Cockpit)
                {
                    _destructibleMax++;
                    if (c.Intact) _destructibleNow++;
                }
                switch (c.Role)
                {
                    case VoxelRole.LeftWing:
                        _leftWingMax++;
                        if (c.Intact) _leftWingNow++;
                        break;
                    case VoxelRole.RightWing:
                        _rightWingMax++;
                        if (c.Intact) _rightWingNow++;
                        break;
                    case VoxelRole.Engine:
                        _engineMax++;
                        if (c.Intact) _engineNow++;
                        break;
                }
            }
        }

        private void SpawnDebris(Vector3 pos, Color col)
        {
            var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
            d.transform.position = pos;
            d.transform.localScale = Vector3.one * voxelSize;
            Destroy(d.GetComponent<Collider>());
            var mr = d.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _flatMat;
            _mpb.SetColor("_BaseColor", col);
            mr.SetPropertyBlock(_mpb);
            var rb = d.AddComponent<Rigidbody>();
            rb.AddForce(Random.onUnitSphere * 12f, ForceMode.VelocityChange);
            Destroy(d, 2.2f);
        }
    }
}
