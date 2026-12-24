using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// AI Wingman jet (Anvil / Varga) that flies formation beside Kite and fires
    /// cyan tracer bursts at active Mission targets.
    /// </summary>
    public class PatchworkWingman : MonoBehaviour
    {
        public Vector3 FormationOffset = new(16f, 4f, -12f);
        public float FireInterval = 2.6f;

        private float _fireTimer;
        private Material _tracerMat;

        public static PatchworkWingman Spawn(string callsign, Vector3 worldPos, Vector3 offset, Color accentColor)
        {
            var go = new GameObject($"Wingman_{callsign}");
            go.transform.position = worldPos;

            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var hullMat = new Material(flat); hullMat.SetColor("_BaseColor", Palette.HullPrimary);
            var accMat = new Material(flat); accMat.SetColor("_BaseColor", accentColor);
            var glowMat = new Material(flat); glowMat.SetColor("_BaseColor", Palette.EngineGlow); glowMat.SetColor("_EmissionColor", Palette.EngineGlow * 2.4f);

            for (int z = -2; z <= 3; z++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.transform.SetParent(go.transform, false);
                b.transform.localPosition = new Vector3(0f, 0f, z * 0.7f);
                b.transform.localScale = Vector3.one * 0.7f;
                Destroy(b.GetComponent<Collider>());
                b.GetComponent<MeshRenderer>().sharedMaterial = z == -2 ? glowMat : (z == 1 ? accMat : hullMat);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
                w.transform.SetParent(go.transform, false);
                w.transform.localPosition = new Vector3(s * 0.9f, 0f, -0.2f);
                w.transform.localScale = Vector3.one * 0.7f;
                Destroy(w.GetComponent<Collider>());
                w.GetComponent<MeshRenderer>().sharedMaterial = hullMat;
            }

            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.6f;
            tr.startWidth = 0.16f;
            tr.endWidth = 0.01f;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            tr.sharedMaterial = new Material(unlit) { color = Palette.EngineGlow };

            var wm = go.AddComponent<PatchworkWingman>();
            wm.FormationOffset = offset;
            wm._tracerMat = glowMat;
            wm._fireTimer = Random.Range(0.8f, 2.2f);
            return wm;
        }

        private void Update()
        {
            var gm = GameLoopManager.Instance;
            if (gm == null || gm.Player == null || gm.State != LoopState.Playing) return;

            Transform pTf = gm.Player.transform;
            Vector3 desired = pTf.TransformPoint(FormationOffset);
            transform.position = Vector3.Lerp(transform.position, desired, 3.5f * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, pTf.rotation, 4.5f * Time.deltaTime);

            if (gm.Sequencer != null && gm.Sequencer.CurrentMode != MissionMode.Combat) return;

            _fireTimer -= Time.deltaTime;
            if (_fireTimer <= 0f)
            {
                _fireTimer = FireInterval;
                VoxelTarget target = FindNearestTarget();
                if (target != null && Vector3.Distance(transform.position, target.transform.position) < 280f)
                {
                    FireTracer(target);
                }
            }
        }

        private VoxelTarget FindNearestTarget()
        {
            var targets = GameLoopManager.Instance.Targets;
            VoxelTarget best = null;
            float bestDist = float.MaxValue;
            foreach (var t in targets)
            {
                if (t == null || !t.IsAlive) continue;
                float d = (t.transform.position - transform.position).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = t; }
            }
            return best;
        }

        private void FireTracer(VoxelTarget target)
        {
            var bolt = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bolt.transform.position = transform.position + transform.forward * 2.5f;
            Vector3 dir = (target.transform.position - bolt.transform.position).normalized;
            bolt.transform.rotation = Quaternion.LookRotation(dir);
            bolt.transform.localScale = new Vector3(0.28f, 0.28f, 4.5f);
            Destroy(bolt.GetComponent<Collider>());
            bolt.GetComponent<MeshRenderer>().sharedMaterial = _tracerMat;
            var rb = bolt.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearVelocity = dir * 180f;
            Destroy(bolt, 0.8f);

            // Wingmen chip targets lightly so player still lands the decisive kills
            target.TakeDamage(6f);
        }
    }
}
