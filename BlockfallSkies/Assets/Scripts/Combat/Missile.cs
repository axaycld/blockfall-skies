using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>Guided missile. Enemy missiles can be decoyed by flares or out-turned.</summary>
    public class Missile : MonoBehaviour
    {
        public static readonly List<Missile> Inbound = new();
        private EnemyCraft _target; private bool _atPlayer; private float _speed, _top, _turn, _life, _damage; private Vector3 _lastPuff; private Vector3? _decoy; private bool _decoyRolled, _lost; private bool _dumb;

        public static Missile Fire(Vector3 pos, Quaternion rot, float speed, EnemyCraft target, float damage = 45f)
        {
            var go = Models.Spawn("Missile"); go.transform.SetPositionAndRotation(pos, rot); var m = go.AddComponent<Missile>();
            m._target = target; m._atPlayer = target == null; m._speed = speed + 40f; m._top = m._atPlayer ? 340f : 620f; m._turn = m._atPlayer ? 34f : 95f; m._life = m._atPlayer ? 11f : 8f; m._damage = damage; m._lastPuff = pos;
            if (m._atPlayer) Inbound.Add(m); Sfx.At(Sfx.Clip.Missile, pos, .8f, m._atPlayer ? .8f : 1f); return m;
        }

        /// <summary>Unguided shot straight ahead, for hitting whatever is in front.</summary>
        public static Missile FireDumb(Vector3 pos, Quaternion rot, float speed) { var m = Fire(pos, rot, speed, null); Inbound.Remove(m); m._atPlayer = false; m._dumb = true; m._top = 620f; m._life = 6f; return m; }

        /// <summary>Unguided-until-turned missile at the player.</summary>
        public static Missile FireAtPlayer(Vector3 pos, Vector3 dir, float speed) => Fire(pos, Quaternion.LookRotation(dir), speed, null, 3f);

        private void OnDestroy() => Inbound.Remove(this);

        public static void ClearAll() { foreach (var m in FindObjectsByType<Missile>()) Destroy(m.gameObject); Inbound.Clear(); }

        private void Update()
        {
            var gm = GameLoopManager.Instance; float dt = Time.deltaTime; _life -= dt; _speed = Mathf.MoveTowards(_speed, _top, 260f * dt);
            Vector3? aim = null; float fuse = 12f;
            if (_atPlayer && !_lost)
            {
                if (!gm.Player.ControlAllowed || gm.State != LoopState.Playing) _lost = true;
                Vector3 p = gm.Player.transform.position; aim = p + gm.Player.Velocity * Mathf.Min(2f, Vector3.Distance(p, transform.position) / _speed);
                if (!_decoyRolled && Fx.NearestFlare(transform.position, 1600f, out var f)) { _decoyRolled = true; if (Random.value < .9f) _decoy = f; }
                if (Vector3.Distance(p, transform.position) < 15f) { gm.PlayerPlane.DamageAtWorldPoint(transform.position, _damage, -transform.forward); Burst(); return; }
                if (_decoy.HasValue || gm.Player.Breaking && Vector3.Distance(p, transform.position) < 520f || Vector3.Angle(transform.forward, p - transform.position) > 75f) { _lost = true; Inbound.Remove(this); }
            }
            else if (!_atPlayer && _target != null && _target.IsAlive)
            {
                Vector3 p = _target.transform.position; aim = p + _target.Velocity * Mathf.Min(2f, Vector3.Distance(p, transform.position) / _speed); fuse = _target.Radius + 5f;
                if (Vector3.Distance(p, transform.position) < fuse + _speed * dt) { _target.TakeDamage(_damage, true, transform.position); Burst(); return; }
            }
            if (_lost && _decoy.HasValue) { aim = _decoy; if (Vector3.Distance(_decoy.Value, transform.position) < 20f) { Burst(); return; } }
            if (aim.HasValue) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(aim.Value - transform.position), _turn * dt);
            transform.position += transform.forward * (_speed * dt);
            while ((transform.position - _lastPuff).sqrMagnitude > 36f) { _lastPuff = Vector3.MoveTowards(_lastPuff, transform.position, 6f); Fx.Smoke(_lastPuff, Random.insideUnitSphere, 2.6f, 3f, new Color(.85f, .85f, .85f, .7f)); }
            Fx.Glow(transform.position - transform.forward * 2f, 5f, .05f, new Color(1f, .7f, .35f));
            if (_dumb) foreach (var t in gm.Targets) if (t != null && t.IsAlive && Vector3.Distance(t.transform.position, transform.position) < t.Radius + 8f) { t.TakeDamage(_damage, true, transform.position); Burst(); return; }
            if (_life <= 0f || transform.position.y < World.Surface(transform.position) || Solids.Hit(transform.position, 1f, out _)) Burst();
        }

        private void Burst() { Fx.Explosion(transform.position, 8f); Destruction.Blast(transform.position, 12f, 42f); Destroy(gameObject); }
    }

    /// <summary>Simulated gunfire for both sides.</summary>
    public class Guns : MonoBehaviour
    {
        private struct Round { public Vector3 P, V; public float Life, Dmg; public bool Hostile; }
        public const float Muzzle = 1050f;
        private static readonly List<Round> Rounds = new();
        public static void Clear() => Rounds.Clear();

        public static void Fire(Vector3 p, Vector3 v, float dmg, bool hostile, bool tracer = true, float life = 1.5f)
        {
            Rounds.Add(new Round { P = p, V = v, Life = life, Dmg = dmg, Hostile = hostile });
            if (tracer) Fx.Tracer(p + v * .012f, v, life, hostile ? new Color(1f, .32f, .16f) : new Color(1f, .82f, .45f), hostile ? .3f : .24f);
        }

        /// <summary>Where to aim so a round meets a moving target.</summary>
        public static Vector3 Lead(Vector3 from, Vector3 shooterVel, Vector3 target, Vector3 targetVel)
        { float t = Vector3.Distance(from, target) / Muzzle; for (int i = 0; i < 2; i++) t = Vector3.Distance(from, target + (targetVel - shooterVel) * t) / Muzzle; return target + (targetVel - shooterVel) * t; }

        private static bool Near(Vector3 a, Vector3 b, Vector3 c, float r, out Vector3 at) { Vector3 d = b - a; float t = Mathf.Clamp01(Vector3.Dot(c - a, d) / Mathf.Max(d.sqrMagnitude, .01f)); at = a + d * t; return (at - c).sqrMagnitude < r * r; }

        private void Update()
        {
            var gm = GameLoopManager.Instance; float dt = Time.deltaTime; if (gm.Player == null) return;
            for (int i = Rounds.Count - 1; i >= 0; i--)
            {
                var r = Rounds[i]; Vector3 a = r.P, b = a + r.V * dt; r.P = b; r.Life -= dt; bool gone = r.Life <= 0f;
                if (r.Hostile) { if (Near(a, b, gm.Player.transform.position, gm.Player.IsHeavy ? 9f : 6f, out var at)) { gm.PlayerPlane.DamageAtWorldPoint(at, r.Dmg, a - b); gone = true; } }
                else foreach (var t in gm.Targets) if (t != null && t.IsAlive && Near(a, b, t.transform.position, t.Radius * 1.15f, out var on)) { t.TakeDamage(r.Dmg, r.Dmg > 2f, on); Fx.Sparks(t.transform.position + Random.insideUnitSphere * t.Radius * .5f, 3, 25f, t.Velocity * .5f); gone = true; break; }
                if (!gone && b.y < 300f)
                {
                    // Rounds move many metres a frame, so walk the segment rather than testing its end
                    int n = Mathf.Clamp(Mathf.CeilToInt((b - a).magnitude / 7f), 1, 14); for (int k = 1; k <= n && !gone; k++) { Vector3 q = Vector3.Lerp(a, b, (float)k / n); bool wall = Solids.Hit(q, .5f, out var w); if (!wall && q.y >= World.Surface(q)) continue; Fx.Impact(wall ? w : q, wall); if (wall) Destruction.Blast(w, r.Dmg > 2f ? 2.4f : 1.5f, r.Dmg > 2f ? 1.6f : .4f); gone = true; }
                }
                if (gone) Rounds.RemoveAt(i); else Rounds[i] = r;
            }
        }
    }
}
