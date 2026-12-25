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
        private GameObject _heroMeshObj;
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
            if (_heroMeshObj != null) Destroy(_heroMeshObj);
            _leftWingMax = _rightWingMax = _engineMax = _destructibleMax = 0;

            // Blender 5.3 sculpted Patchwork Fighter .fbx + 512x512 riveted steel PBR normal/mask material!
            Mesh fMesh = VoxelAssetLibrary.LoadFbxMesh("Patchwork_Fighter", MicroVoxelHeroModels.BuildPatchworkFighterMesh);
            _heroMeshObj = MicroVoxelHeroModels.AttachMesh(transform, "HeroPatchworkMesh", fMesh, VoxelAssetLibrary.MetalPbrMat);
            _heroMeshObj.transform.localScale = Vector3.one;

            // Invisible structural damage tracker cells (outer wingtips & scars spawn debris on hit!)
            for (int z = -4; z <= 4; z++)
                AddTrackerCell(0, 0, z, z == 2 ? VoxelRole.Cockpit : VoxelRole.Fuselage, Palette.HullPrimary);
            AddTrackerCell(-1, 0, -5, VoxelRole.Engine, Palette.EngineGlow);
            AddTrackerCell(1, 0, -5, VoxelRole.Engine, Palette.EngineGlow);
            for (int x = 2; x <= 6; x++)
            {
                AddTrackerCell(-x, 0, 0, VoxelRole.LeftWing, Palette.HullPrimary, x <= 3);
                AddTrackerCell(x, 0, 0, VoxelRole.RightWing, Palette.PatchKorrin, x <= 3);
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
            if (_heroMeshObj != null) Destroy(_heroMeshObj);
            _leftWingMax = _rightWingMax = _engineMax = _destructibleMax = 0;

            // Blender 5.3 sculpted C-130 Cargo Plane .fbx + 4 spinning propellers + 512x512 riveted metal PBR!
            Mesh cMesh = VoxelAssetLibrary.LoadFbxMesh("C130_Cargo", MicroVoxelHeroModels.BuildC130CargoMesh);
            _heroMeshObj = MicroVoxelHeroModels.AttachMesh(transform, "HeroC130Mesh", cMesh, VoxelAssetLibrary.MetalPbrMat);
            Mesh pMesh = VoxelAssetLibrary.LoadFbxMesh("C130_Propeller", () => null);
            if (pMesh != null)
            {
                float s = 0.22f;
                float[] xs = { -27f, -14f, 14f, 27f };
                for (int i = 0; i < xs.Length; i++)
                {
                    var prop = MicroVoxelHeroModels.AttachMesh(_heroMeshObj.transform, $"Prop_{i}", pMesh, VoxelAssetLibrary.MetalPbrMat);
                    prop.transform.localPosition = new Vector3(xs[i] * s, 4f * s, 16.8f * s);
                    var spin = prop.AddComponent<C130PropSpinner>();
                    spin.speed = (i % 2 == 0) ? 1150f : -1150f;
                }
            }
            else
            {
                MicroVoxelHeroModels.AttachC130Propellers(_heroMeshObj.transform);
            }
            _heroMeshObj.transform.localScale = Vector3.one;

            for (int z = -5; z <= 5; z++)
                AddTrackerCell(0, 0, z, z >= 3 ? VoxelRole.Cockpit : VoxelRole.Fuselage, Palette.CargoCamoLight);
            for (int x = 2; x <= 8; x++)
            {
                AddTrackerCell(-x, 2, 0, VoxelRole.LeftWing, Palette.CargoCamoDark, x <= 4);
                AddTrackerCell(x, 2, 0, VoxelRole.RightWing, Palette.CargoCamoLight, x <= 4);
            }
            AddTrackerCell(-3, 1, 2, VoxelRole.Engine, Palette.HullSecondary);
            AddTrackerCell(3, 1, 2, VoxelRole.Engine, Palette.HullSecondary);

            SetupWingtipTrails(true);
            RecountStats();
        }

        private void AddTrackerCell(int x, int y, int z, VoxelRole role, Color color, bool isSpar = false)
        {
            var go = new GameObject($"Cell_{x}_{y}_{z}");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(x * voxelSize, y * voxelSize, z * voxelSize);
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

        private static int xSum(int x, int y, int z) => Mathf.Abs(x + y * 3 + z * 7);

        public void AttachEmbeddedDrone()
        {
            AddVoxel(5, 1, 0, VoxelRole.RightWing, Palette.LatticeCore, true);
            AddVoxel(5, 2, 0, VoxelRole.RightWing, Palette.PatchKorrin, false);
            RecountStats();
        }

        private void SetupWingtipTrails(bool isCargo = false)
        {
            Vector3 leftPos  = isCargo ? new Vector3(-9.7f, 1.55f, 0.4f) : new Vector3(-5.1f, 0.0f, -0.8f);
            Vector3 rightPos = isCargo ? new Vector3( 9.7f, 1.55f, 0.4f) : new Vector3( 5.1f, 0.0f, -0.8f);
            if (_leftTrail == null) _leftTrail = CreateTrail("LeftWingTrail", leftPos);
            else _leftTrail.transform.localPosition = leftPos;
            if (_rightTrail == null) _rightTrail = CreateTrail("RightWingTrail", rightPos);
            else _rightTrail.transform.localPosition = rightPos;
        }

        private TrailRenderer CreateTrail(string trailName, Vector3 localPos)
        {
            var go = new GameObject(trailName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.42f;
            tr.startWidth = 0.08f;
            tr.endWidth = 0.01f;
            Shader unlit = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            tr.sharedMaterial = new Material(unlit);
            tr.startColor = new Color(0.75f, 0.88f, 0.98f, 0.24f);
            tr.endColor = new Color(0.75f, 0.88f, 0.98f, 0f);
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
            // Global safety: never damage or kill the player during cutscenes, briefings, or win/loss screens!
            var gm = GameLoopManager.Instance;
            if (gm != null && (gm.State != LoopState.Playing ||
                (gm.Player != null && !gm.Player.ControlAllowed) ||
                (gm.Sequencer != null && gm.Sequencer.CurrentMode == MissionMode.Cutscene)))
            {
                return;
            }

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
                    var mr = cell.BlockObj.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        cell.BlockObj.transform.localScale = Vector3.one * (voxelSize * 0.62f);
                        mr.sharedMaterial = _flatMat;
                        _mpb.SetColor("_BaseColor", Palette.HullSecondary);
                        mr.SetPropertyBlock(_mpb);
                    }
                }
                else
                {
                    cell.BlockObj.SetActive(false);
                }
                SpawnDebris(cell.BlockObj.transform.position, cell.BaseColor);
                removed++;
            }

            // Do NOT run BFS PruneFloatingBlocks on invisible tracker cells —
            // previously that wiped out disconnected wing/tail groups in one hit (causing sudden 21% -> AIRCRAFT LOST!).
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
                        var mr = c.BlockObj.GetComponent<MeshRenderer>();
                        if (mr != null)
                        {
                            c.BlockObj.transform.localScale = Vector3.one * (voxelSize * 0.62f);
                            mr.sharedMaterial = _flatMat;
                            _mpb.SetColor("_BaseColor", Palette.HullSecondary);
                            mr.SetPropertyBlock(_mpb);
                        }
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
                if (mr != null)
                {
                    _mpb.SetColor("_BaseColor", scarColor);
                    mr.SetPropertyBlock(_mpb);
                }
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
            d.transform.localScale = Vector3.one * (voxelSize * 1.4f);
            Destroy(d.GetComponent<Collider>());
            var mr = d.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _flatMat;
            _mpb.SetColor("_BaseColor", col);
            mr.SetPropertyBlock(_mpb);
            var rb = d.AddComponent<Rigidbody>();
            rb.AddForce(Random.onUnitSphere * 16f, ForceMode.VelocityChange);
            Destroy(d, 2.4f);

            // Bright fiery hit spark so every drone/bomb impact on the aircraft is immediately visible!
            var spark = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spark.transform.position = pos + Random.insideUnitSphere * 1.2f;
            spark.transform.localScale = Vector3.one * 1.25f;
            Destroy(spark.GetComponent<Collider>());
            spark.GetComponent<MeshRenderer>().sharedMaterial = _glowMat;
            var srb = spark.AddComponent<Rigidbody>();
            srb.useGravity = false;
            srb.AddForce(Random.onUnitSphere * 20f, ForceMode.VelocityChange);
            Destroy(spark, 0.35f);
        }
    }
}
