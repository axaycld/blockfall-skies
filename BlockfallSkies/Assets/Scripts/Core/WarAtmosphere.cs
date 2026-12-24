using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Populates the sky and horizon with active warzone atmosphere:
    /// mountain ridge silhouettes, sweeping AA searchlights, distant flak bursts,
    /// and ambient background tracer dogfights.
    /// </summary>
    public class WarAtmosphere : MonoBehaviour
    {
        private readonly List<Transform> _searchlights = new();
        private readonly List<float> _lightPhases = new();
        private Material _flakMat;
        private Material _tracerRedMat;
        private Material _tracerCyanMat;
        private Material _emberMat;
        private float _flakTimer;
        private float _tracerTimer;
        private float _emberTimer;

        private void Start()
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Unlit");

            _flakMat = new Material(flat);
            _flakMat.SetColor("_BaseColor", Palette.PatchMismatched);
            _flakMat.SetColor("_EmissionColor", Palette.PatchMismatched * 2.4f);

            _tracerRedMat = new Material(flat);
            _tracerRedMat.SetColor("_BaseColor", Palette.LatticeCore);
            _tracerRedMat.SetColor("_EmissionColor", Palette.LatticeCore * 2.6f);

            _tracerCyanMat = new Material(flat);
            _tracerCyanMat.SetColor("_BaseColor", Palette.EngineGlow);
            _tracerCyanMat.SetColor("_EmissionColor", Palette.EngineGlow * 2.6f);

            _emberMat = new Material(flat);
            _emberMat.SetColor("_BaseColor", Palette.HullSecondary);

            BuildHorizonMountains(flat);
            // Yellow vertical searchlight poles removed to match reference nocturnal skyline cleanly
        }

        private void BuildHorizonMountains(Shader flat)
        {
            var mtnMat = new Material(flat);
            mtnMat.SetColor("_BaseColor", Palette.Hex("#0F1A2E"));

            // Continental-scale sweeping alpine horizon mountain ring at 3.1km-4.2km distance!
            for (int i = 0; i < 56; i++)
            {
                float ang = (i / 56f) * Mathf.PI * 2f + Random.Range(-0.04f, 0.04f);
                float r = Random.Range(3100f, 4200f);
                int tiers = Random.Range(6, 11);
                float baseW = Random.Range(380f, 620f);
                Vector3 basePos = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r + 500f);
                for (int y = 0; y < tiers; y++)
                {
                    float w = Mathf.Max(85f, baseW - y * (baseW / (tiers + 1.2f)));
                    var blk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blk.name = "HorizonPeak";
                    blk.transform.position = basePos + new Vector3(0f, y * 68f, 0f);
                    blk.transform.localScale = new Vector3(w, 70f, w * Random.Range(0.75f, 1.35f));
                    blk.transform.rotation = Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f);
                    blk.GetComponent<MeshRenderer>().sharedMaterial = mtnMat;
                }
            }
        }

        private void BuildSearchlights(Shader flat)
        {
            var beamMat = new Material(flat);
            beamMat.SetColor("_BaseColor", Palette.TargetAccent);
            beamMat.SetColor("_EmissionColor", Palette.TargetAccent * 0.85f);

            Vector3[] bases =
            {
                new(-340f, 4f, -320f),
                new(360f, 4f, -240f),
                new(-310f, 4f, 180f),
                new(330f, 4f, 220f),
                new(-220f, 4f, 520f),
                new(260f, 4f, 490f)
            };

            for (int i = 0; i < bases.Length; i++)
            {
                var pivot = new GameObject($"AASearchlight_{i}");
                pivot.transform.position = bases[i];

                var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.transform.SetParent(pivot.transform, false);
                beam.transform.localPosition = new Vector3(0f, 220f, 0f);
                beam.transform.localScale = new Vector3(2.8f, 440f, 2.8f);
                Destroy(beam.GetComponent<Collider>());
                beam.GetComponent<MeshRenderer>().sharedMaterial = beamMat;

                _searchlights.Add(pivot.transform);
                _lightPhases.Add(i * 1.1f);
            }
        }

        private void Update()
        {
            // Sweep searchlights across the sky
            for (int i = 0; i < _searchlights.Count; i++)
            {
                if (_searchlights[i] == null) continue;
                float t = Time.time * 0.55f + _lightPhases[i];
                _searchlights[i].localRotation = Quaternion.Euler(Mathf.Sin(t) * 28f, t * 22f, Mathf.Cos(t * 0.8f) * 22f);
            }

            // Distant AA flak bursts
            _flakTimer -= Time.deltaTime;
            if (_flakTimer <= 0f)
            {
                _flakTimer = Random.Range(0.55f, 1.25f);
                SpawnDistantFlak();
            }

            // Distant tracer dogfight streaks
            _tracerTimer -= Time.deltaTime;
            if (_tracerTimer <= 0f)
            {
                _tracerTimer = Random.Range(0.4f, 0.95f);
                SpawnDistantTracer();
            }

            // Rising city smoke embers
            _emberTimer -= Time.deltaTime;
            if (_emberTimer <= 0f)
            {
                _emberTimer = 0.7f;
                SpawnCitySmoke();
            }
        }

        private void SpawnDistantFlak()
        {
            var p = GameLoopManager.Instance != null && GameLoopManager.Instance.Player != null
                ? GameLoopManager.Instance.Player.transform.position
                : Vector3.zero;
            Vector3 pos = new Vector3(
                p.x + Random.Range(-260f, 260f),
                Random.Range(45f, 165f),
                p.z + Random.Range(-180f, 280f));
            if (Vector3.Distance(pos, p) < 55f) return;

            var flak = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flak.transform.position = pos;
            flak.transform.localScale = Vector3.one * Random.Range(3.5f, 6.5f);
            Destroy(flak.GetComponent<Collider>());
            flak.GetComponent<MeshRenderer>().sharedMaterial = _flakMat;
            Destroy(flak, 0.35f);
        }

        private void SpawnDistantTracer()
        {
            Vector3 origin = new Vector3(Random.Range(-240f, 240f), Random.Range(55f, 150f), Random.Range(-220f, 220f));
            Vector3 dir = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.25f, 0.35f), Random.Range(-1f, 1f)).normalized;

            var bolt = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bolt.transform.position = origin;
            bolt.transform.rotation = Quaternion.LookRotation(dir);
            bolt.transform.localScale = new Vector3(0.5f, 0.5f, 7f);
            Destroy(bolt.GetComponent<Collider>());
            bolt.GetComponent<MeshRenderer>().sharedMaterial = Random.value > 0.5f ? _tracerRedMat : _tracerCyanMat;
            var rb = bolt.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearVelocity = dir * 130f;
            Destroy(bolt, 1.4f);
        }

        private void SpawnCitySmoke()
        {
            var smoke = GameObject.CreatePrimitive(PrimitiveType.Cube);
            smoke.transform.position = new Vector3(Random.Range(-170f, 170f), 25f, Random.Range(-190f, 140f));
            smoke.transform.localScale = Vector3.one * Random.Range(3f, 5.5f);
            Destroy(smoke.GetComponent<Collider>());
            smoke.GetComponent<MeshRenderer>().sharedMaterial = _emberMat;
            var rb = smoke.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearVelocity = Vector3.up * 10f;
            Destroy(smoke, 3.2f);
        }
    }
}
