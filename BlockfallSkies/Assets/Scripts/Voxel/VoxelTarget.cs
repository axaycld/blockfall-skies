using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Uniform-cube-grid voxel enemy craft with flat-AO shading and clean silhouettes.
    /// </summary>
    public class VoxelTarget : MonoBehaviour
    {
        public bool isLatticeLinked = true;
        public bool isBalloon = false;
        public TargetVisualKind visualKind = TargetVisualKind.HunterDrone;
        public bool isSideTarget = false;
        public bool showRadarJam = false;
        public float maxShellHp = 40f;
        public float coreHp = 25f;
        public float rebuildDuration = 5f;
        public float patrolSpeed = 14f;
        public float patrolRadius = 80f;
        [System.NonSerialized] public Vector3? BomberDestination;

        private enum State { Intact, ShatteredRebuilding, Destroyed }
        private State _state = State.Intact;

        private class ShellBlock
        {
            public Transform Tf;
            public Vector3 HomeLocalPos;
            public Vector3 ScatterOffset;
        }

        private readonly List<ShellBlock> _shell = new();
        private GameObject _coreObj;
        private Transform _rotorTf;
        private float _shellHp;
        private float _coreHp;
        private float _rebuildTimer;
        private Vector3 _origin;
        private float _orbitAngle;

        public bool IsCoreExposed => _state == State.ShatteredRebuilding;
        public bool IsAlive => _state != State.Destroyed;

        public static event Action<VoxelTarget, int> OnTargetDestroyed;

        private void Start()
        {
            _origin = transform.position;
            _orbitAngle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            _shellHp = maxShellHp;
            _coreHp = coreHp;
            BuildVoxelCluster();
        }

        private void BuildVoxelCluster()
        {
            Shader flatShader = Shader.Find("BlockfallSkies/VoxelFlatAO")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            var hullMat = new Material(flatShader);
            hullMat.SetColor("_BaseColor", isLatticeLinked ? Palette.PatchKorrin : Palette.HullSecondary);

            var accentMat = new Material(flatShader);
            Color acc = isLatticeLinked ? Palette.EngineGlow : Palette.PatchMismatched;
            accentMat.SetColor("_BaseColor", acc);
            accentMat.SetColor("_EmissionColor", acc * 0.8f);

            var coreMat = new Material(flatShader);
            coreMat.SetColor("_BaseColor", Palette.LatticeCore);
            coreMat.SetColor("_EmissionColor", Palette.LatticeCore * 1.8f);

            _coreObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _coreObj.transform.SetParent(transform, false);
            _coreObj.transform.localScale = Vector3.one * 2.4f;
            _coreObj.GetComponent<MeshRenderer>().sharedMaterial = coreMat;
            _coreObj.SetActive(!isLatticeLinked);

            if (isBalloon || visualKind == TargetVisualKind.Balloon)
            {
                float s = 1.4f;
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    if (Mathf.Abs(x) + Mathf.Abs(y) + Mathf.Abs(z) > 2) continue;
                    AddShellBlock(x, y, z, s, (y == 0) ? accentMat : hullMat);
                }
            }
            else if (visualKind == TargetVisualKind.AttackHelicopter)
            {
                // Real voxel gunship helicopter with cockpit, stub wings, tail boom, and spinning rotor
                float s = 1.15f;
                for (int z = -3; z <= 2; z++) AddShellBlock(0, 0, z, s, hullMat);
                AddShellBlock(0, 0, 3, s, accentMat); // Nose sensor/cockpit
                AddShellBlock(-1, 0, 0, s, accentMat); // Left missile pod
                AddShellBlock(1, 0, 0, s, accentMat);  // Right missile pod
                AddShellBlock(0, 1, -3, s, hullMat);   // Tail fin

                var rotor = new GameObject("MainRotor");
                rotor.transform.SetParent(transform, false);
                rotor.transform.localPosition = new Vector3(0f, s * 1.1f, 0f);
                for (int r = -3; r <= 3; r++)
                {
                    if (r == 0) continue;
                    var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    b.transform.SetParent(rotor.transform, false);
                    b.transform.localPosition = new Vector3(r * 1.0f, 0f, 0f);
                    b.transform.localScale = new Vector3(1.0f, 0.18f, 0.45f);
                    b.GetComponent<MeshRenderer>().sharedMaterial = hullMat;
                    Destroy(b.GetComponent<Collider>());
                }
                _rotorTf = rotor.transform;
            }
            else if (visualKind == TargetVisualKind.HeavyBomber)
            {
                // Wide twin-engine swept-wing heavy bomber
                float s = 1.35f;
                for (int z = -3; z <= 4; z++) AddShellBlock(0, 0, z, s, hullMat);
                AddShellBlock(0, 1, -3, s, accentMat);
                for (int x = 1; x <= 4; x++)
                {
                    AddShellBlock(-x, 0, 1 - x / 2, s, x == 2 ? accentMat : hullMat);
                    AddShellBlock(x, 0, 1 - x / 2, s, x == 2 ? accentMat : hullMat);
                }
            }
            else if (visualKind == TargetVisualKind.AaTurret)
            {
                float s = 1.3f;
                for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    AddShellBlock(x, 0, z, s, hullMat);
                AddShellBlock(0, 1, 0, s, accentMat);
                AddShellBlock(0, 2, 1, s, accentMat);
            }
            else if (isLatticeLinked || visualKind == TargetVisualKind.LatticeRebuilder)
            {
                float s = 1.25f;
                for (int z = -3; z <= 3; z++)
                {
                    AddShellBlock(0, 0, z, s, hullMat);
                    if (Mathf.Abs(z) <= 2)
                    {
                        AddShellBlock(-1, 0, z, s, hullMat);
                        AddShellBlock(1, 0, z, s, hullMat);
                    }
                }
                for (int i = -1; i <= 1; i += 2)
                {
                    AddShellBlock(i * 2, 1, 0, s, accentMat);
                    AddShellBlock(i * 2, -1, 0, s, accentMat);
                    AddShellBlock(i * 3, 0, -1, s, hullMat);
                    AddShellBlock(i * 3, 0, 1, s, hullMat);
                }
            }
            else
            {
                float s = 1.1f;
                for (int z = -2; z <= 2; z++) AddShellBlock(0, 0, z, s, hullMat);
                AddShellBlock(-1, 0, 0, s, hullMat);
                AddShellBlock(1, 0, 0, s, hullMat);
                AddShellBlock(-2, 0, -1, s, accentMat);
                AddShellBlock(2, 0, -1, s, accentMat);
                AddShellBlock(0, 1, -2, s, accentMat);
            }

            var col = gameObject.AddComponent<SphereCollider>();
            col.radius = 5.0f;
        }

        private void AddShellBlock(int x, int y, int z, float step, Material mat)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.transform.SetParent(transform, false);
            Vector3 local = new Vector3(x * step, y * step, z * step);
            b.transform.localPosition = local;
            b.transform.localScale = Vector3.one * step;
            b.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Destroy(b.GetComponent<Collider>());
            _shell.Add(new ShellBlock { Tf = b.transform, HomeLocalPos = local });
        }

        private void Update()
        {
            if (_state == State.Destroyed) return;
            if (_rotorTf != null) _rotorTf.Rotate(0f, 720f * Time.deltaTime, 0f, Space.Self);

            if (BomberDestination.HasValue)
            {
                Vector3 dir = BomberDestination.Value - transform.position;
                if (dir.sqrMagnitude > 0.1f)
                {
                    transform.rotation = Quaternion.LookRotation(dir.normalized);
                    transform.position += dir.normalized * (patrolSpeed * Time.deltaTime);
                }
            }
            else if (!isBalloon)
            {
                _orbitAngle += (patrolSpeed / Mathf.Max(10f, patrolRadius)) * Time.deltaTime;
                Vector3 nextPos = _origin + new Vector3(
                    Mathf.Cos(_orbitAngle) * patrolRadius,
                    Mathf.Sin(_orbitAngle * 2f) * 8f,
                    Mathf.Sin(_orbitAngle) * patrolRadius);
                Vector3 dir = nextPos - transform.position;
                if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir.normalized);
                transform.position = nextPos;
            }

            if (_state == State.ShatteredRebuilding)
            {
                _coreObj.transform.Rotate(Vector3.up, 160f * Time.deltaTime);
                _rebuildTimer += Time.deltaTime;
                float t = Mathf.Clamp01(_rebuildTimer / rebuildDuration);
                float scatterWeight = t < 0.25f ? Mathf.Sin((t / 0.25f) * Mathf.PI * 0.5f) : 1f - ((t - 0.25f) / 0.75f);
                foreach (var b in _shell)
                {
                    b.Tf.localPosition = b.HomeLocalPos + b.ScatterOffset * scatterWeight;
                    b.Tf.localRotation = Quaternion.Euler(scatterWeight * 180f, scatterWeight * 90f, 0f);
                }

                if (_rebuildTimer >= rebuildDuration)
                {
                    _state = State.Intact;
                    _shellHp = maxShellHp;
                    _coreObj.SetActive(false);
                }
            }
        }

        public void TakeDamage(float dmg)
        {
            if (_state == State.Destroyed) return;

            if (_state == State.Intact)
            {
                _shellHp -= dmg;
                if (_shellHp <= 0f)
                {
                    if (!isLatticeLinked)
                    {
                        KillPermanently();
                    }
                    else
                    {
                        _state = State.ShatteredRebuilding;
                        _rebuildTimer = 0f;
                        _coreObj.SetActive(true);
                        foreach (var b in _shell)
                        {
                            b.ScatterOffset = UnityEngine.Random.onUnitSphere * 8.5f;
                        }
                    }
                }
            }
            else if (_state == State.ShatteredRebuilding)
            {
                _coreHp -= dmg;
                if (_coreHp <= 0f)
                {
                    KillPermanently();
                }
            }
        }

        private void KillPermanently()
        {
            _state = State.Destroyed;
            int reward = isLatticeLinked ? 12 : (isSideTarget ? 10 : 5);
            OnTargetDestroyed?.Invoke(this, reward);
            gameObject.SetActive(false);
        }
    }
}
