using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>The game camera. Exactly one shot is active at a time, so a cutscene can never leave a stale camera behind.</summary>
    public class CameraRig : MonoBehaviour
    {
        private enum Shot { Chase, Intro, Static, Follow, Frame, Track }
        public static CameraRig Instance { get; private set; } public Camera Cam { get; private set; }
        private Shot _shot; private Transform _subject, _look; private Vector3 _pos, _lookPos, _offset, _fromPos; private Quaternion _fromRot; private float _blend, _blendTime, _shake, _time, _fov = 62f;

        private void Awake() { Instance = this; Cam = Camera.main != null ? Camera.main : new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>(); if (Cam.GetComponent<AudioListener>() == null && FindAnyObjectByType<AudioListener>() == null) Cam.gameObject.AddComponent<AudioListener>(); Cam.clearFlags = CameraClearFlags.Skybox; Cam.nearClipPlane = .8f; Cam.farClipPlane = 30000f; Cam.allowHDR = true; }

        private void Set(Shot s, float blend) { _shot = s; _blendTime = blend; _blend = blend > 0f ? 0f : 1f; _fromPos = Cam.transform.position; _fromRot = Cam.transform.rotation; _time = 0f; }
        public void Chase() => Set(Shot.Chase, 0f);
        public void Intro() => Set(Shot.Intro, 0f);
        public void Static(Vector3 pos, Vector3 look, bool cut = false) { _pos = pos; _lookPos = look; Set(Shot.Static, cut ? 0f : 2f); }
        /// <summary>Fixed position that keeps looking at a moving subject.</summary>
        public void Track(Vector3 pos, Transform subject) { _pos = pos; _subject = subject; Set(Shot.Track, 0f); }
        /// <summary>Rides with a subject at a local offset, looking at something else.</summary>
        public void Follow(Transform subject, Vector3 offset, Transform look, bool cut = true) { _subject = subject; _offset = offset; _look = look; Set(Shot.Follow, cut ? 0f : .7f); }
        /// <summary>From behind the player, framing a large distant subject.</summary>
        public void Frame(Transform subject, float back, float side, float up) { _subject = subject; _offset = new Vector3(side, up, back); Set(Shot.Frame, 0f); }
        public void Shake(float k) => _shake = Mathf.Min(1f, Mathf.Max(_shake, k));

        private void LateUpdate()
        {
            var gm = GameLoopManager.Instance; if (gm == null || gm.Player == null || Time.deltaTime <= 0f) return; float dt = Time.deltaTime; _time += dt; Transform p = gm.Player.transform, c = Cam.transform; Vector3 pos; Quaternion rot; float fov = 55f;
            if (gm.State == LoopState.Briefing)
            {
                bool hosp = gm.CurrentMissionNumber == 3; float a = Time.time * .035f + 3.6f; Vector3 focus = hosp ? World.Hospital + Vector3.up * 30f : new Vector3(250f, 190f, 1900f); float r = hosp ? 520f : 1900f; pos = focus + new Vector3(Mathf.Sin(a) * r, hosp ? 130f : 260f, Mathf.Cos(a) * r); pos.y = Mathf.Max(pos.y, World.Surface(pos) + 60f, Solids.Top(pos, 60f) + 40f); c.position = Vector3.Lerp(c.position, pos, (c.position - pos).sqrMagnitude > 4e6f ? 1f : 2f * dt); c.rotation = Quaternion.LookRotation(focus - c.position); Cam.fieldOfView = 55f; return;
            }
            if ((_shot is Shot.Follow or Shot.Frame or Shot.Track && _subject == null) || (_shot == Shot.Follow && _look == null)) _shot = Shot.Chase;
            switch (_shot)
            {
                case Shot.Static: pos = _pos; rot = Quaternion.LookRotation(_lookPos - _pos); pos += rot * new Vector3(Mathf.Sin(_time * .25f) * 2f, 0f, _time * .4f); break;
                case Shot.Track: pos = _pos; rot = Quaternion.LookRotation(_subject.position - _pos); fov = 42f; break;
                case Shot.Follow: { Vector3 f = Vector3.ProjectOnPlane(_subject.forward, Vector3.up).normalized; pos = _subject.position + Quaternion.LookRotation(f) * _offset; Vector3 l = _look == _subject ? _subject.position : Vector3.Lerp(_subject.position + _subject.forward * 25f, _look.position, .55f); rot = Quaternion.LookRotation(l - pos); break; }
                case Shot.Frame: { Vector3 to = (_subject.position - p.position).normalized, s = Vector3.Cross(Vector3.up, to).normalized; pos = p.position - to * _offset.z + s * _offset.x + Vector3.up * _offset.y; rot = Quaternion.LookRotation(p.position + to * 110f + Vector3.up * 30f - pos); break; }
                case Shot.Intro: { float e = Mathf.SmoothStep(0f, 1f, _time / 9f); Vector3 end = p.position + new Vector3(24f, 5f, -44f); pos = Vector3.Lerp(p.position + new Vector3(-210f, 105f, 520f), end, e); rot = Quaternion.Slerp(Quaternion.LookRotation(new Vector3(300f, 260f, 1900f) - pos), Quaternion.LookRotation(p.position + Vector3.forward * 40f + Vector3.up * 4f - pos), Mathf.SmoothStep(0f, 1f, (_time - 3.5f) / 5f)); break; }
                default: ChaseView(gm, p, out pos, out rot, out fov); break;
            }
            if (_blend < 1f) { _blend = Mathf.MoveTowards(_blend, 1f, dt / _blendTime); float e = Mathf.SmoothStep(0f, 1f, _blend); pos = Vector3.Lerp(_fromPos, pos, e); rot = Quaternion.Slerp(_fromRot, rot, e); }
            if (_shot != Shot.Static && _shot != Shot.Track) pos.y = Mathf.Max(pos.y, World.Surface(pos) + 2f); _shake = Mathf.MoveTowards(_shake, 0f, 1.6f * dt); float k = _shake * _shake; if (k > 0f) rot *= Quaternion.Euler((Mathf.PerlinNoise(Time.time * 27f, 0f) - .5f) * 5f * k, (Mathf.PerlinNoise(0f, Time.time * 27f) - .5f) * 5f * k, (Mathf.PerlinNoise(Time.time * 23f, 9f) - .5f) * 6f * k);
            c.SetPositionAndRotation(pos, rot); _fov = Mathf.Lerp(_fov, fov, 3f * dt); Cam.fieldOfView = _shot == Shot.Track ? fov : _fov;
        }

        private Quaternion _lag = Quaternion.identity;
        private void ChaseView(GameLoopManager gm, Transform p, out Vector3 pos, out Quaternion rot, out float fov)
        {
            var pl = gm.Player; bool heavy = pl.IsHeavy; if (_time <= Time.deltaTime * 1.5f) _lag = p.rotation; _lag = Quaternion.Slerp(_lag, p.rotation, 1f - Mathf.Exp(-(heavy ? 3.2f : 5.5f) * Time.deltaTime));
            float fast = Mathf.InverseLerp(.3f, 1f, pl.Speed / pl.MaxSpeed); fov = Mathf.Lerp(58f, 70f, fast); float back = heavy ? 50f : 24f + 3f * fast, up = heavy ? 9.5f : 5f; Quaternion q = _lag;
            if (pl.FollowTargetHeld && pl.CurrentTarget != null && !pl.IsFreeLooking) { Vector3 to = pl.CurrentTarget.transform.position - p.position; q = Quaternion.LookRotation(to, Vector3.Slerp(Vector3.up, p.up, .3f)); pos = p.position + q * new Vector3(0f, up, -back); rot = q; return; }
            Vector2 look = pl.FreeLookAngles; Quaternion fl = Quaternion.Euler(look.y, look.x, 0f); pos = p.position + q * fl * new Vector3(0f, up, -back); rot = look.sqrMagnitude > 4f ? Quaternion.LookRotation(p.position + q * Vector3.up * (up * .4f) - pos, q * Vector3.up) : Quaternion.LookRotation(p.position + p.forward * 220f + q * Vector3.up * (heavy ? 8f : 4f) - pos, q * Vector3.up);
        }
    }
}
