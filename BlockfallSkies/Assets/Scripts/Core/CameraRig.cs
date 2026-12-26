using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BlockfallSkies
{
    /// <summary>How one shot gives way to the next.</summary>
    public enum Wipe { Dissolve, Black, Glide }

    /// <summary>
    /// The game camera. Exactly one shot is active at a time, so a cutscene can never leave a stale camera behind.
    /// Every cutscene shot moves, and shots join by dissolve, through black, or by gliding; nothing hard-cuts.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        private enum Shot { Chase, Move, Ride, Orbit, Frame, Track }
        public static CameraRig Instance { get; private set; } public Camera Cam { get; private set; }
        private Vector3 _lastVel, _sway; private Shot _shot; private Transform _subject, _look; private Vector3 _p0, _p1, _l0, _l1, _fromPos, _polar, _lastLook; private Quaternion _fromRot, _head = Quaternion.identity, _ease; private float _blend = 1f, _blendTime, _shake, _time, _length, _fov = 62f, _f0, _f1, _lift, _mix, _pullback; private bool _fresh;
        private RenderTexture _still; private RawImage _stillImage; private Image _black; private float _wipe = 1f, _wipeTime = 1f; private bool _throughBlack;

        private void Awake()
        {
            Instance = this; Cam = Camera.main != null ? Camera.main : new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>(); if (Cam.GetComponent<AudioListener>() == null && FindAnyObjectByType<AudioListener>() == null) Cam.gameObject.AddComponent<AudioListener>(); Cam.clearFlags = CameraClearFlags.Skybox; Cam.nearClipPlane = .8f; Cam.farClipPlane = 30000f; Cam.allowHDR = true;
            var canvas = new GameObject("ShotTransition").AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = -10;      // over the world, under the HUD
            T Full<T>(string n) where T : Graphic { var g = new GameObject(n).AddComponent<T>(); g.transform.SetParent(canvas.transform, false); g.raycastTarget = false; g.rectTransform.anchorMin = Vector2.zero; g.rectTransform.anchorMax = Vector2.one; g.rectTransform.offsetMin = g.rectTransform.offsetMax = Vector2.zero; g.enabled = false; return g; }
            _stillImage = Full<RawImage>("LastFrame"); _black = Full<Image>("Black"); _black.color = Color.black;
        }

        private void OnDestroy() { if (_still != null) _still.Release(); }

        // -- Shots ------------------------------------------------------------------------------------
        private void Set(Shot s, Wipe wipe, float seconds)
        {
            if (wipe != Wipe.Glide) Freeze(wipe == Wipe.Black, seconds); _shot = s; _blendTime = seconds; _blend = wipe == Wipe.Glide ? 0f : 1f; _fromPos = Cam.transform.position; _fromRot = Cam.transform.rotation; _time = _lift = _pullback = 0f; _fresh = true; _focusOn = null;
        }

        /// <summary>Gameplay view. Swings around the aircraft when the camera is already close, otherwise dissolves and settles in from further back.</summary>
        public void Chase()
        {
            var p = GameLoopManager.Instance.Player.transform; Vector3 d = Cam.transform.position - p.position; if (_shot == Shot.Chase && d.magnitude < 130f) { _blend = 1f; return; } bool near = d.magnitude < 130f; Set(Shot.Chase, near ? Wipe.Glide : Wipe.Dissolve, near ? 2.2f : .8f); if (!near) _pullback = 1f;
            float yaw = Mathf.DeltaAngle(p.eulerAngles.y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); _polar = new Vector3(yaw < 0f ? yaw + 360f : yaw, new Vector2(d.x, d.z).magnitude, d.y);
        }

        /// <summary>Dolly or crane from one point to another while the aim drifts between two points.</summary>
        public void Move(Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo, float length, float fovFrom = 52f, float fovTo = 46f, Wipe wipe = Wipe.Dissolve, float seconds = .9f) { Set(Shot.Move, wipe, seconds); _p0 = from; _p1 = to; _l0 = lookFrom; _l1 = lookTo; _length = length; _f0 = fovFrom; _f1 = fovTo; Calm(); }

        /// <summary>Flies with a subject while sliding between two offsets (right, up, ahead), aiming part way toward something else.</summary>
        public void Ride(Transform subject, Vector3 from, Vector3 to, Transform look, float length, float mix = .55f, float fovFrom = 54f, float fovTo = 46f, Wipe wipe = Wipe.Dissolve, float seconds = .8f) { Set(Shot.Ride, wipe, seconds); _subject = subject; _p0 = from; _p1 = to; _look = look; _mix = mix; _length = length; _f0 = fovFrom; _f1 = fovTo; Calm(); }

        /// <summary>Circles a subject. Angles are clockwise from its nose; points are (angle, radius, height).</summary>
        public void Orbit(Transform subject, Vector3 from, Vector3 to, float length, float fovFrom = 50f, float fovTo = 44f, Wipe wipe = Wipe.Dissolve, float seconds = .9f) { Set(Shot.Orbit, wipe, seconds); _subject = subject; _p0 = from; _p1 = to; _length = length; _f0 = fovFrom; _f1 = fovTo; Calm(); }

        /// <summary>Fixed position that keeps looking at a moving subject.</summary>
        public void Track(Vector3 pos, Transform subject, float length, float fovFrom = 48f, float fovTo = 30f, Wipe wipe = Wipe.Dissolve) { Set(Shot.Track, wipe, .8f); _p0 = pos; _subject = subject; _length = length; _f0 = fovFrom; _f1 = fovTo; Calm(); }

        /// <summary>From behind the player, framing a large distant subject. Points are (side, up, back).</summary>
        public void Frame(Transform subject, Vector3 from, Vector3 to, float length) { Set(Shot.Frame, Wipe.Dissolve, .9f); _subject = subject; _p0 = from; _p1 = to; _length = length; _f0 = 58f; _f1 = 50f; Calm(); }

        /// <summary>Fastest a cutscene shot may travel, in degrees a second as seen from its subject.</summary>
        private const float Pace = 2.4f;
        /// <summary>Fastest the camera follows a turning subject round, in degrees a second. Beyond it the aircraft banks away in frame instead.</summary>
        private const float Swing = 4f;

        /// <summary>Keeps shots unhurried: one that would cover its path too fast flies only the middle part of it.</summary>
        private void Calm()
        {
            float turn; if (_shot == Shot.Orbit) turn = Mathf.Abs(_p1.x - _p0.x) + new Vector2(_p1.y - _p0.y, _p1.z - _p0.z).magnitude / Mathf.Max(1f, (_p0.y + _p1.y) * .5f) * Mathf.Rad2Deg;
            else if (_shot == Shot.Move) { float far = Mathf.Max(1f, (Vector3.Distance(_p0, _l0) + Vector3.Distance(_p1, _l1)) * .5f); turn = Mathf.Max((_p1 - _p0).magnitude / far * Mathf.Rad2Deg, Vector3.Angle(_l0 - _p0, _l1 - _p1)); }
            else turn = (_p1 - _p0).magnitude / Mathf.Max(1f, (_p0.magnitude + _p1.magnitude) * .5f) * Mathf.Rad2Deg;
            float keep = Mathf.Clamp(Pace * Mathf.Max(_length, .1f) / Mathf.Max(turn, .01f), .08f, 1f), cut = (1f - keep) * .5f, end = cut; if (_shot == Shot.Orbit && Mathf.Abs(Mathf.DeltaAngle(_p1.x, 180f)) < 40f) { cut = 1f - keep; end = 0f; }      // a shot that ends behind the aircraft hands over to the player there
            (_p0, _p1) = (Vector3.Lerp(_p0, _p1, cut), Vector3.Lerp(_p0, _p1, 1f - end)); (_l0, _l1) = (Vector3.Lerp(_l0, _l1, cut), Vector3.Lerp(_l0, _l1, 1f - end)); float zoom = Mathf.Min(1f, 1.1f * _length / Mathf.Max(.01f, Mathf.Abs(_f1 - _f0))), z = (1f - zoom) * .5f; (_f0, _f1) = (Mathf.Lerp(_f0, _f1, z), Mathf.Lerp(_f0, _f1, 1f - z));
        }

        private Func<Vector3> _focusOn; private float _lens = 60f; private bool _focusNew;
        /// <summary>Call after starting a shot: keeps this point sharp and lets the rest go soft, as in a close-up. A longer lens blurs more.</summary>
        public void Focus(Func<Vector3> on, float lens = 60f) { _focusNew = _focusOn == null; _focusOn = on; _lens = lens; }

        public void Shake(float k) { Rumble.Follow(k); _shake = !Options.Shake ? 0f : Mathf.Min(1f, Mathf.Max(_shake, k)); }

        // -- Transitions --------------------------------------------------------------------------------
        /// <summary>Keeps the last image of the outgoing shot on screen and fades it away over the new one.</summary>
        private int _held = -1;
        /// <summary>Takes the last picture of a scene now, before the next one starts moving people, aircraft and the sun about.</summary>
        public void Hold() { if (_wipe < 1f || _held == Time.frameCount) return; Paper(); var req = new UniversalRenderPipeline.SingleCameraRequest { destination = _still }; if (!RenderPipeline.SupportsRenderRequest(Cam, req)) return; RenderPipeline.SubmitRenderRequest(Cam, req); _held = Time.frameCount; }
        private void Paper() { int w = Mathf.Max(16, Screen.width), h = Mathf.Max(16, Screen.height); if (_still != null && _still.width == w && _still.height == h) return; if (_still != null) _still.Release(); _still = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); }

        private void Freeze(bool throughBlack, float seconds)
        {
            Paper(); if (_wipe >= 1f && _held != Time.frameCount) { var req = new UniversalRenderPipeline.SingleCameraRequest { destination = _still }; if (RenderPipeline.SupportsRenderRequest(Cam, req)) RenderPipeline.SubmitRenderRequest(Cam, req); else throughBlack = true; }
            _stillImage.texture = _still; _wipe = 0f; _wipeTime = Mathf.Max(.05f, throughBlack ? seconds * 1.6f : seconds); _throughBlack = throughBlack; Fade(0f);
        }

        private void Fade(float dt)
        {
            if (_wipe >= 1f) return; _wipe = Mathf.Min(1f, _wipe + dt / _wipeTime); float still = _throughBlack ? (_wipe < .4f ? 1f : 0f) : 1f - Mathf.SmoothStep(0f, 1f, _wipe), black = !_throughBlack ? 0f : _wipe < .4f ? Mathf.SmoothStep(0f, 1f, _wipe / .4f) : 1f - Mathf.SmoothStep(0f, 1f, (_wipe - .4f) / .6f);
            _stillImage.enabled = still > .001f; _stillImage.color = new Color(1f, 1f, 1f, still); _stillImage.transform.localScale = Vector3.one * (1f + .03f * _wipe); _black.enabled = black > .001f; _black.color = new Color(0f, 0f, 0f, black);
        }

        private void LateUpdate()
        {
            var gm = GameLoopManager.Instance; if (gm == null || gm.Player == null || Time.deltaTime <= 0f) return; float dt = Time.deltaTime; Fade(Mathf.Min(dt, .05f)); _time += dt; Transform p = gm.Player.transform, c = Cam.transform; Vector3 pos; Quaternion rot; float fov;
            if (gm.State == LoopState.Briefing)
            {
                if (GameMenu.JetShot)
                {
                    float t = Time.time * .09f; Vector3 jet = GameMenu.JetSpot; Quaternion side = Quaternion.Euler(0f, GameMenu.JetYaw - 74f, 0f);      // flies alongside, with the city sliding past behind the jet
                    pos = jet + side * new Vector3(-7f + 5f * Mathf.Sin(t), 4f + 1.5f * Mathf.Sin(t * 1.3f), -25f); rot = Quaternion.LookRotation(jet + side * new Vector3(-8.5f, 1f, 0f) - pos); c.SetPositionAndRotation(pos, rot); Cam.fieldOfView = 52f; _shot = Shot.Move; _p0 = _p1 = c.position; _l0 = _l1 = jet; _f0 = _f1 = 52f; return;
                }
                bool hosp = gm.CurrentMissionNumber == 3; float a = Time.time * .035f + 3.6f; Vector3 focus = hosp ? World.Hospital + Vector3.up * 30f : new Vector3(250f, 190f, 1900f); float r = hosp ? 520f : 1900f; pos = focus + new Vector3(Mathf.Sin(a) * r, hosp ? 130f : 260f, Mathf.Cos(a) * r); pos.y = Mathf.Max(pos.y, World.Surface(pos) + 60f, Solids.Top(pos, 60f) + 40f); c.position = Vector3.Lerp(c.position, pos, (c.position - pos).sqrMagnitude > 4e6f ? 1f : 2f * dt); c.rotation = Quaternion.LookRotation(focus - c.position); Cam.fieldOfView = 55f; _shot = Shot.Move; _p0 = _p1 = c.position; _l0 = _l1 = focus; _f0 = _f1 = 55f; return;
            }
            if (_shot is Shot.Ride or Shot.Orbit or Shot.Frame or Shot.Track && _subject == null) Chase();
            // Shots are already moving when they appear and still drifting when they end, so nothing visibly starts or stops
            float k = _length > 0f ? _time / _length : 1f, e = k < 1f ? .5f * k + .5f * Mathf.SmoothStep(0f, 1f, k) : 1f + .1f * (1f - Mathf.Exp(-5f * (k - 1f))); Vector3 at = Vector3.LerpUnclamped(_p0, _p1, e); fov = Mathf.Lerp(_f0, _f1, e); bool cine = _shot != Shot.Chase;
            if (cine && _subject != null) { Vector3 f = Vector3.ProjectOnPlane(_subject.forward, Vector3.up); if (f.sqrMagnitude > .01f) _head = _fresh ? Quaternion.LookRotation(f) : Quaternion.RotateTowards(_head, Quaternion.Slerp(_head, Quaternion.LookRotation(f), 1f - Mathf.Exp(-2.5f * dt)), Swing * dt); }
            switch (_shot)
            {
                case Shot.Move: pos = at; rot = Quaternion.LookRotation(Vector3.LerpUnclamped(_l0, _l1, e) - pos); break;
                case Shot.Track: pos = _p0; rot = Quaternion.LookRotation(_subject.position - pos); break;
                case Shot.Orbit: pos = _subject.position + _head * Quaternion.Euler(0f, at.x, 0f) * new Vector3(0f, at.z, at.y); rot = Quaternion.LookRotation(_subject.position + Vector3.up * (at.z * .15f) - pos); break;
                case Shot.Ride: { pos = _subject.position + _head * at; if (_look != null) _lastLook = _look.position; Vector3 l = _look == _subject ? _subject.position : Vector3.Lerp(_subject.position + _head * Vector3.forward * 25f, _lastLook, _mix); rot = Quaternion.LookRotation(l - pos); break; }
                case Shot.Frame: { Vector3 to = (_subject.position - p.position).normalized, s = Vector3.Cross(Vector3.up, to).normalized; pos = p.position - to * at.z + s * at.x + Vector3.up * at.y; rot = Quaternion.LookRotation(p.position + to * 110f + Vector3.up * 30f - pos); break; }
                default: ChaseView(gm, p, out pos, out rot, out fov); break;
            }
            if (_shot == Shot.Chase && _pullback > 0f) { _pullback = Mathf.MoveTowards(_pullback, 0f, dt / 2.4f); float s = Mathf.SmoothStep(0f, 1f, _pullback); pos += (pos - p.position) * (.8f * s) + Vector3.up * 7f * s; }
            if (cine)
            {
                // Aim lags slightly, like a camera on a fluid head, with a little hand-held life
                _ease = _fresh ? rot : Quaternion.Slerp(_ease, rot, 1f - Mathf.Exp(-7f * dt)); rot = _ease * Quaternion.Euler((Mathf.PerlinNoise(Time.time * .5f, 3f) - .5f) * .7f, (Mathf.PerlinNoise(5f, Time.time * .43f) - .5f) * .7f, (Mathf.PerlinNoise(Time.time * .3f, 8f) - .5f) * .9f);
            }
            if (_blend < 1f)
            {
                _blend = Mathf.MoveTowards(_blend, 1f, dt / _blendTime); float b = Mathf.SmoothStep(0f, 1f, _blend);
                if (_shot == Shot.Chase)
                {
                    // Swing around the aircraft rather than through it
                    Vector3 d = pos - p.position; float yaw = Mathf.DeltaAngle(p.eulerAngles.y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); if (yaw < 0f) yaw += 360f; float a = (p.eulerAngles.y + Mathf.Lerp(_polar.x, yaw, b)) * Mathf.Deg2Rad, r = Mathf.Lerp(_polar.y, new Vector2(d.x, d.z).magnitude, b); pos = p.position + new Vector3(Mathf.Sin(a) * r, Mathf.Lerp(_polar.z, d.y, b), Mathf.Cos(a) * r); rot = Quaternion.Slerp(Quaternion.Slerp(_fromRot, Quaternion.LookRotation(p.position - pos), Mathf.Clamp01(b * 3f)), rot, b * b);
                }
                else { if (_shot is not (Shot.Move or Shot.Track)) _fromPos += gm.Player.Velocity * dt; pos = Vector3.Lerp(_fromPos, pos, b); rot = Quaternion.Slerp(_fromRot, rot, b); }
            }
            if (_shot is not (Shot.Move or Shot.Track))
            {
                float floor = World.Surface(pos) + 2f; if (cine) floor = Mathf.Max(floor, Solids.Top(pos, 6f) + 5f); float need = Mathf.Max(0f, floor - pos.y); _lift = _fresh || !cine ? need : Mathf.Max(_lift + (need - _lift) * (1f - Mathf.Exp(-5f * dt)), World.Surface(pos) + 2f - pos.y); pos.y += _lift;
            }
            _shake = Mathf.MoveTowards(_shake, 0f, 1.6f * dt); float q = _shake * _shake; if (q > 0f) rot *= Quaternion.Euler((Mathf.PerlinNoise(Time.time * 27f, 0f) - .5f) * 5f * q, (Mathf.PerlinNoise(0f, Time.time * 27f) - .5f) * 5f * q, (Mathf.PerlinNoise(Time.time * 23f, 9f) - .5f) * 6f * q);
            c.SetPositionAndRotation(pos, rot); _fov = _fresh && _blend >= 1f ? fov : Mathf.Lerp(_fov, fov, 1f - Mathf.Exp(-4f * dt)); Cam.fieldOfView = _fov; _fresh = false;
            Atmosphere.Instance.Focus(_focusOn != null && cine ? Mathf.Max(.5f, Vector3.Dot(_focusOn() - pos, c.forward)) : 0f, _lens, _focusNew); _focusNew = false;
        }

        private Quaternion _lag = Quaternion.identity, _toTarget = Quaternion.identity; private float _follow;
        private void ChaseView(GameLoopManager gm, Transform p, out Vector3 pos, out Quaternion rot, out float fov)
        {
            var pl = gm.Player; bool heavy = pl.IsHeavy; if (_fresh) _lag = p.rotation; _lag = Quaternion.Slerp(_lag, p.rotation, 1f - Mathf.Exp(-(heavy ? 3.2f : 5.5f) * Time.deltaTime));
            float fast = Mathf.InverseLerp(.3f, 1f, pl.Speed / pl.MaxSpeed); Vector3 acc = _fresh ? Vector3.zero : (pl.Velocity - _lastVel) / Mathf.Max(Time.deltaTime, .001f); _lastVel = pl.Velocity; _sway = _fresh ? Vector3.zero : Vector3.Lerp(_sway, Vector3.ClampMagnitude(Quaternion.Inverse(p.rotation) * acc, 90f), 1f - Mathf.Exp(-2.6f * Time.deltaTime));
            fov = Mathf.Lerp(56f, 74f, fast) + 9f * pl.HighG; float back = heavy ? 50f : 23f + 4f * fast + 5f * pl.HighG + Mathf.Clamp(_sway.z * .11f, -3f, 5f), up = heavy ? 9.5f : 5f; Quaternion q = _lag;
            // Every way of looking around is eased in and out; switching between two aims in one frame shows as a jolt
            bool follow = pl.FollowTargetHeld && pl.CurrentTarget != null && !pl.IsFreeLooking; if (_fresh) _follow = 0f; if (follow) { Quaternion to = Quaternion.LookRotation(pl.CurrentTarget.transform.position - p.position, Vector3.Slerp(Vector3.up, p.up, .3f)); _toTarget = _follow <= 0f ? to : Quaternion.Slerp(_toTarget, to, 1f - Mathf.Exp(-12f * Time.deltaTime)); }
            _follow = Mathf.MoveTowards(_follow, follow ? 1f : 0f, Time.deltaTime / .4f); float chase = Mathf.SmoothStep(0f, 1f, _follow); if (_follow > 0f) q = Quaternion.Slerp(q, _toTarget, chase);
            Vector2 look = pl.FreeLookAngles; Quaternion fl = Quaternion.Euler(look.y, look.x, 0f); pos = p.position + q * fl * new Vector3(0f, up, -back); if (!heavy) pos -= p.right * Mathf.Clamp(_sway.x * .035f, -2.4f, 2.4f) + p.up * Mathf.Clamp(_sway.y * .022f, -1.6f, 1.6f); Quaternion ahead = Quaternion.LookRotation(p.position + Vector3.Slerp(p.forward, q * Vector3.forward, .6f * pl.HighG) * 220f + q * Vector3.up * (heavy ? 8f : 4f) - pos, q * Vector3.up), around = Quaternion.LookRotation(p.position + q * Vector3.up * (up * .4f) - pos, q * Vector3.up); rot = Quaternion.Slerp(Quaternion.Slerp(ahead, around, Mathf.SmoothStep(0f, 1f, look.magnitude / 40f)), q, chase);
            if (!Options.Shake || pl.OnGround) return; float rough = (.10f + .32f * fast * fast) * (1f + .8f * (1f - Mathf.InverseLerp(20f, 140f, pl.AltitudeAboveGround))) * (Fx.Rain ? 1.7f : 1f), t = Time.time;      // rougher when fast, low or in a storm
            rot *= Quaternion.Euler((Mathf.PerlinNoise(t * 5.3f, 1f) - .5f) * rough * 1.6f, (Mathf.PerlinNoise(2f, t * 4.7f) - .5f) * rough * 1.3f, (Mathf.PerlinNoise(t * 1.4f, 7f) - .5f) * rough * 4f); pos += p.up * ((Mathf.PerlinNoise(t * 2.1f, 11f) - .5f) * rough * 1.6f) + p.right * ((Mathf.PerlinNoise(13f, t * 1.7f) - .5f) * rough * 1.6f);
        }
    }
}
