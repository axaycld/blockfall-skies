using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>Engine flames of an allied jet: they flicker, and stretch with the throttle like the player's.</summary>
    public class Burner : MonoBehaviour
    {
        /// <summary>0 idle, 1 full afterburner.</summary>
        public float Throttle = .72f; private readonly System.Collections.Generic.List<Transform> _flames = new(); private Vector3 _last; private bool _seen, _set; private float _hold, _seed; private void Awake() => _seed = Random.value * 90f;
        public void Light(Color c) { foreach (float x in new[] { -.74f, .74f }) _flames.Add(Models.AddFlame(transform, new Vector3(x, 0f, -8.4f), .5f, 4f, c)); }
        /// <summary>Fixes the throttle instead of reading it from the jet's speed.</summary>
        public void Set(float k) { _set = true; Throttle = k; }
        private void LateUpdate()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return; if (!_set) { float v = _seen ? (transform.position - _last).magnitude / dt : 170f; _last = transform.position; _seen = true; Throttle = Mathf.Lerp(Throttle, Mathf.Lerp(.55f, 1f, Mathf.InverseLerp(110f, 260f, v)), 2f * dt); }
            _hold = Mathf.Lerp(_hold, .8f + Throttle * Throttle * 7f, 6f * dt); foreach (var f in _flames) { var s = f.localScale; s.z = _hold * Mathf.Lerp(.9f, 1.08f, Mathf.PerlinNoise(Time.time * 6f, _seed)); f.localScale = s; }
        }
    }

    /// <summary>Friendly fighter: holds formation, and breaks off to attack nearby contacts in combat.</summary>
    public class Wingman : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<Wingman> All = new(); private void OnEnable() => All.Add(this); private void OnDisable() => All.Remove(this);
        private Vector3 _slot; private float _fire, _task; private EnemyCraft _prey; private Transform _body; private float _speed = 175f, _roll;
        public Vector3 Velocity => transform.forward * _speed;

        public static Wingman Spawn(string callsign, Vector3 slot)
        {
            var p = GameLoopManager.Instance.Player.transform; var go = new GameObject("Wingman_" + callsign); go.transform.SetPositionAndRotation(p.TransformPoint(slot), p.rotation); var w = go.AddComponent<Wingman>(); w._slot = slot; w._body = Dress(go.transform, callsign == "Drenn" ? Livery.Korrin : Livery.Valmora).transform; w._task = Random.Range(4f, 9f); return w;
        }

        public static GameObject Dress(Transform parent, Livery livery = Livery.Valmora)
        {
            var b = Models.Spawn("Squadron_Fighter", parent, livery); b.AddComponent<Burner>().Light(new Color(1f, .42f, .1f)); LandingGear.Fit(parent, b.transform, false, livery); return b;
        }

        private void Update()
        {
            var gm = GameLoopManager.Instance; float dt = Time.deltaTime; if (gm.State != LoopState.Playing || dt <= 0f) return; var pl = gm.Player; _task -= dt; bool combat = gm.CombatActive;
            if (_prey != null && (!_prey.IsAlive || _task <= 0f || !combat)) { _prey = null; _task = Random.Range(5f, 9f); }
            if (_prey == null && combat && _task <= 0f) { float best = 2600f; foreach (var t in gm.Targets) if (t != null && t.IsAlive && t != pl.CurrentTarget && t.Kind is not (CraftKind.Balloon or CraftKind.Contact or CraftKind.Lifeboat) && !t.Armoured && t.Hostile) { float d = Vector3.Distance(t.transform.position, transform.position); if (d < best) { best = d; _prey = t; } } _task = _prey != null ? Random.Range(9f, 14f) : 3f; }
            Vector3 goal = _prey != null ? Guns.Lead(transform.position, Velocity, _prey.transform.position, _prey.Velocity) : pl.transform.TransformPoint(_slot) + pl.Velocity * .8f; Vector3 to = goal - transform.position; float dist = to.magnitude;
            Vector3 want = _prey == null && dist < 260f ? Vector3.Slerp(pl.transform.forward, to.normalized, dist / 520f) : to.normalized; if (transform.position.y < World.Surface(transform.position + transform.forward * 250f) + 90f) want += Vector3.up * .8f;
            float yaw = Vector3.SignedAngle(transform.forward, want, Vector3.up); transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(want), 62f * dt); _roll = Mathf.Lerp(_roll, _prey == null && dist < 200f ? Mathf.DeltaAngle(0f, pl.transform.eulerAngles.z) : Mathf.Clamp(-yaw * 2f, -75f, 75f), 3f * dt); _body.localRotation = Quaternion.Euler(0f, 0f, _roll);
            float along = Vector3.Dot(pl.transform.TransformPoint(_slot) - transform.position, pl.transform.forward); _speed = Mathf.Lerp(_speed, _prey != null ? (dist < 500f ? 150f : 250f) : Mathf.Clamp(pl.Speed + along * .6f, 60f, 380f), 2f * dt); transform.position += transform.forward * (_speed * dt);
            _fire -= dt; if (_prey != null && dist < 1000f && Vector3.Angle(transform.forward, to) < 4f && _fire <= 0f) { _fire = Random.value < .12f ? 1.6f : .09f; Guns.Fire(transform.position + transform.forward * 9f, (transform.forward + Random.insideUnitSphere * .012f).normalized * Guns.Muzzle + Velocity, 1.2f, false); }
        }
    }
}
