using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>The player's aircraft: model, propellers or afterburners, and sectional damage that shows and affects handling.</summary>
    public class Airframe : MonoBehaviour
    {
        private const float Total = 20f;
        private float _body, _left, _right, _engine, _bodyMax, _wingMax, _engineMax, _smoke; private GameObject _model; private readonly List<Transform> _props = new(), _flames = new(); private readonly List<Material> _mats = new(); private BlockTrail _tl, _tr; private GameObject _gear; private Light _fill; private bool _cargo, _dead, _lostL, _lostR; private VoxelBody _vox;
        public float LeftWingRatio => _left / _wingMax; public float RightWingRatio => _right / _wingMax; public float BodyRatio => Mathf.Clamp01(_body / _bodyMax); public float EngineRatio => _engine / _engineMax; public float IntegrityRatio => Mathf.Clamp01((_body + _left + _right + _engine) / (_bodyMax + 2f * _wingMax + _engineMax));
        /// <summary>Story scenes where the aircraft may be battered but not lost.</summary>
        public bool Guarded { get; set; }
        public bool IsDestroyed => _dead; public float LastHitTime { get; private set; } = -99f; public Vector3 LastHitDir { get; private set; }

        public float MaxHull => _bodyMax + 2f * _wingMax + _engineMax;
        private readonly List<(Transform t, float x)> _bolted = new();

        private void Awake() => Build(false);
        public void BuildFighter() => Build(false);
        public void BuildFreighter() => Build(true);

        private void Build(bool cargo)
        {
            if (_model != null) { _model.SetActive(false); Destroy(_model); } _props.Clear(); _flames.Clear(); _bolted.Clear(); foreach (var m in _mats) Destroy(m); _mats.Clear(); if (_tl != null) { Destroy(_tl.gameObject); Destroy(_tr.gameObject); } if (_gear != null) Destroy(_gear); _gear = null; _cargo = cargo; _dead = _lostL = _lostR = false;
            _model = Models.Spawn(cargo ? "Freighter" : "Patchwork_Fighter", transform, cargo ? Livery.Freighter : Livery.Patchwork);
            Obstacles.Clear(_model); _vox = new VoxelBody(_model, _model.name);
            foreach (var r in _model.GetComponentsInChildren<MeshRenderer>()) { var ms = r.materials; _mats.AddRange(ms); }        // own copies, so scorching only marks this aircraft
            if (cargo) foreach (float x in new[] { -10.2f, -5f, 5f, 10.2f }) { var p = Models.Spawn("Freighter_Prop", transform, Livery.Freighter).transform; p.SetParent(_model.transform, true); p.localPosition = new Vector3(x, 2.1f + (Mathf.Abs(x) - 5f) * .02f, 7.75f); _props.Add(p); }
            else { foreach (float x in new[] { -.74f, .74f }) _flames.Add(Models.AddFlame(_model.transform, new Vector3(x, 0f, -8.4f), .5f, 4f, new Color(1f, .42f, .1f))); }
            float tip = cargo ? 20.2f : 6.1f, ty = cargo ? 2.85f : 0f, tz = cargo ? 1.5f : -2.6f; _tl = Models.AddTrail(transform, new(-tip, ty, tz), .8f, .12f, .5f, new Color(1f, 1f, 1f, .5f), new Color(1f, 1f, 1f, 0f)); _tr = Models.AddTrail(transform, new(tip, ty, tz), .8f, .12f, .5f, new Color(1f, 1f, 1f, .5f), new Color(1f, 1f, 1f, 0f)); foreach (var wing in new[] { _tl, _tr }) wing.transform.SetParent(_model.transform, true); _gear = LandingGear.Fit(transform, _model.transform, cargo, cargo ? Livery.Freighter : Livery.Patchwork, true).gameObject;
            float bonus = 1f + (GameLoopManager.Instance != null ? GameLoopManager.Instance.HullBonus : 0f), k = (cargo ? 1.25f : 1f) * bonus * (cargo ? 1f : Loadout.Hull) * Total; _bodyMax = _body = k * .4f; _wingMax = _left = _right = k * .23f; _engineMax = _engine = k * .14f; LastHitTime = -99f; if (!cargo) foreach (var p in Loadout.Fitted) Fit(p, false);
        }

        /// <summary>Bolts salvaged blocks onto the jet. New ones fly in from around the aircraft and lock into place.</summary>
        public void Fit(Part part, bool fresh)
        {
            if (fresh) { float k = Loadout.HullOf(part); _bodyMax *= k; _wingMax *= k; _engineMax *= k; _body *= k; _left *= k; _right *= k; _engine *= k; }
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var root = _model.transform;
            void Keep(Transform t, Vector3 p) { _bolted.Add((t, p.x)); if (fresh) t.gameObject.AddComponent<BoltOn>().Begin(p); t.gameObject.SetActive(!(_lostL && p.x < -3f) && !(_lostR && p.x > 3f)); }
            void Box(string mat, float x, float y, float z, float sx, float sy, float sz) { var p = new Vector3(x, y, z); Keep(Models.AddMesh(root, "Bolted", cube, Models.Mat(mat, Livery.Korrin), p, new Vector3(sx, sy, sz), true).transform, p); }
            switch (part)
            {
                case Part.Engine: foreach (float s in new[] { -1f, 1f }) { Box("Paint", s * 2.3f, .95f, -4.4f, 1.1f, 1.1f, 4.2f); Box("Paint2", s * 2.3f, 1.6f, -4.2f, .5f, .3f, 2.8f); Box("Dark", s * 2.3f, .95f, -2.2f, .8f, .8f, .4f); Box("Metal", s * 2.3f, .95f, -6.7f, .85f, .85f, .5f); var f = Models.AddFlame(root, new Vector3(s * 2.3f, .95f, -7f), .42f, 4f, new Color(1f, .35f, .15f)); _flames.Add(f); } break;
                case Part.Cannon: Box("Paint", 0f, -1.25f, 1.2f, .9f, .75f, 3.6f); Box("Paint2", 0f, -1.7f, .8f, .55f, .3f, 1.8f); Box("Metal", 0f, -1.3f, 4.6f, .4f, .4f, 3.6f); Box("Dark", 0f, -1.3f, 6.7f, .62f, .62f, .8f); break;
                case Part.Armour: foreach (float s in new[] { -1f, 1f }) { Box("Paint2", s * 1.35f, .3f, 2.9f, .3f, 1f, 2.2f); Box("Paint", s * 1.55f, .35f, .5f, .3f, 1.15f, 2.4f); Box("Paint2", s * 2.6f, .42f, -1.6f, 1.6f, .3f, 1.9f); Box("Paint", s * 4.1f, .36f, -2.6f, 1.3f, .28f, 1.6f); } break;
                case Part.Rack: foreach (float s in new[] { -1f, 1f }) { Box("Paint", s * 3.5f, -.75f, -1.8f, 1.5f, .9f, 2.8f); Box("Paint2", s * 3.5f, -.75f, -3.3f, 1.3f, .7f, .3f); foreach (float x in new[] { -.36f, .36f }) foreach (float y in new[] { -.2f, .2f }) Box("White", s * 3.5f + x, -.75f + y, -.2f, .3f, .3f, .7f); } break;
                case Part.Core: Box("Metal", 0f, 1.35f, -1.9f, 1.5f, .3f, 1.7f); Box("EmCyan", 0f, 1.95f, -1.9f, .9f, .9f, .9f); foreach (float x in new[] { -.6f, .6f }) foreach (float z in new[] { -2.5f, -1.3f }) Box("Paint2", x, 1.95f, z, .22f, 1.2f, .22f); break;
                case Part.Fins: foreach (float s in new[] { -1f, 1f }) { Box("Paint2", s * 2f, .25f, 3.5f, 1.8f, .2f, 1.1f); Box("White", s * 3f, .25f, 3.3f, .4f, .22f, .7f); Box("Paint2", s * 5.6f, .8f, -3f, .25f, 1.5f, 1.4f); Box("White", s * 5.6f, 1.65f, -3.2f, .27f, .35f, .9f); } break;
            }
        }

        private Vector3 _restPos; private Quaternion _restRot; private GameObject _rested;
        /// <summary>Small bumps and rolls of the body in rough air. Only the look moves, never the flight path.</summary>
        private void Buffet(float throttle, float agl)
        {
            if (_rested != _model) { _rested = _model; _restPos = _model.transform.localPosition; _restRot = _model.transform.localRotation; } float t = Time.time, k = agl < 6f ? 0f : (_cargo ? .8f : 1f) * (.6f + .6f * throttle) * (Fx.Rain ? 1.6f : 1f); float N(float s, float o) => (Mathf.PerlinNoise(t * s, o) - .5f) * 2f * k;
            _model.transform.localPosition = _restPos + new Vector3(N(.8f, 3f) * .18f, N(1.1f, 9f) * .28f, 0f); _model.transform.localRotation = Quaternion.Euler(N(.9f, 21f) * .9f, N(.7f, 33f) * .6f, N(.6f, 47f) * 2.6f) * _restRot;
        }

        private float _calm, _mend;
        /// <summary>Out of trouble for a while, the crew patches the jet back up to about half. Torn-off wings stay off.</summary>
        private void Mend()
        {
            var gm = GameLoopManager.Instance; if (_dead || gm == null || gm.State != LoopState.Playing || gm.IsRun || Guarded || Options.Difficulty == 2 || _left <= 0f || _right <= 0f) return; _calm += Time.deltaTime; if (_calm < 7f || IntegrityRatio >= .6f || (_mend -= Time.deltaTime) > 0f) return; _mend = 1f; Repair(MaxHull * .02f);
        }
        private void Update() => Mend();

        /// <summary>amount is in hull points; an undamaged aircraft has about 20.</summary>
        public void DamageAtWorldPoint(Vector3 at, float amount, Vector3? from = null)
        {
            var gm = GameLoopManager.Instance; if (_dead || gm == null || gm.State != LoopState.Playing || !gm.Player.ControlAllowed) return; amount *= gm.Assist; if (Guarded && (IntegrityRatio < .3f || _body < _bodyMax * .4f)) amount = 0f;
            Vector3 l = transform.InverseTransformPoint(at); float w = _cargo ? 5f : 2f; ref float part = ref _body; if (l.x < -w) part = ref _left; else if (l.x > w) part = ref _right; else if (_cargo ? l.z > 2f && l.y > 1f : l.z < -4f) part = ref _engine;
            // Half goes to the part that was hit and half is shared, so the hull reading tells the truth about how close the end is
            float half = amount * .5f, sum = Mathf.Max(.01f, _body + _left + _right + _engine), keep = Mathf.Max(0f, 1f - half / sum); _body *= keep; _left *= keep; _right *= keep; _engine *= keep; float spill = Mathf.Max(0f, half - part); part = Mathf.Max(0f, part - half); _body = Mathf.Max(0f, _body - spill * .5f); _calm = 0f; LastHitTime = Time.time; LastHitDir = (from ?? at - transform.position).normalized;
            foreach (var m in _mats) m.SetFloat("_Damage", (1f - IntegrityRatio) * .8f); at = _vox.Punch(at, Mathf.Clamp((_cargo ? .55f : .3f) + .38f * Mathf.Sqrt(amount), .3f, 2.6f)); Fx.Blocks(at, 4 + (int)(amount * 6f), _cargo ? .45f : .28f, gm.Player.Velocity * .85f, Skin(), 13f); LoseWings(); Fx.Sparks(at, 10, 22f, gm.Player.Velocity * .7f); Sfx.Ui(Sfx.Clip.Hit, Mathf.Clamp(.25f + amount * .25f, .3f, .9f), Random.Range(.85f, 1.1f)); gm.Shake(Mathf.Clamp01(.2f + amount * .25f)); if (_body <= 0f || IntegrityRatio < .08f) Explode();
        }

        /// <summary>Tears a wing off outright, for a story moment.</summary>
        public void Shear(bool right) { if (right) _right = 0f; else _left = 0f; foreach (var m in _mats) m.SetFloat("_Damage", .6f); LoseWings(); GameLoopManager.Instance.Shake(1f); Sfx.Ui(Sfx.Clip.Explosion, .8f); }

        private Color Skin() => _cargo ? new Color(.36f, .39f, .3f) : Random.Range(0, 4) switch { 0 => new Color(.6f, .17f, .15f), 1 => new Color(.8f, .8f, .78f), 2 => new Color(.7f, .55f, .28f), _ => new Color(.5f, .52f, .55f) };

        /// <summary>A wing section with nothing left breaks off and falls away. It comes back when repaired.</summary>
        private void LoseWings()
        {
            bool l = _left <= 0f, r = _right <= 0f; if (l == _lostL && r == _lostR) return; float w = _cargo ? 9f : 3f, z = _cargo ? -5f : -4.6f; Vector3 v = GameLoopManager.Instance.Player.Velocity;
            if (l && !_lostL) { _vox.Shed(-w, 999f, z, v); Fx.Explosion(transform.TransformPoint(-w, 0f, 0f), 5f, v); DialogueSystem.Instance.Say(SpeakerId.Pip, "Your left wing just came off! How are you still flying?!", 3f); } if (r && !_lostR) { _vox.Shed(-999f, w, z, v); Fx.Explosion(transform.TransformPoint(w, 0f, 0f), 5f, v); DialogueSystem.Instance.Say(SpeakerId.Pip, "Right wing is gone! Hold it level, Kite!", 3f); }
            _lostL = l; _lostR = r; Wings();
        }

        private void Wings()
        {
            float w = _cargo ? 9f : 3f; _vox.Cut(_lostL ? -w : -999f, _lostR ? w : 999f, _cargo ? -5f : -4.6f); foreach (var p in _props) p.gameObject.SetActive(!(p.localPosition.x < -w && _lostL) && !(p.localPosition.x > w && _lostR)); foreach (var (t, x) in _bolted) t.gameObject.SetActive(!(x < -w && _lostL) && !(x > w && _lostR)); _tl.gameObject.SetActive(!_lostL); _tr.gameObject.SetActive(!_lostR);
        }

        /// <summary>Flew straight into something: nothing is left to repair.</summary>
        public bool Crash() { var gm = GameLoopManager.Instance; if (_dead || Guarded || gm == null || gm.State != LoopState.Playing || !gm.Player.ControlAllowed) return false; _body = _left = _right = _engine = 0f; LastHitTime = Time.time; LastHitDir = transform.forward; gm.Shake(1f); Explode(); return true; }

        private void Explode() { _dead = true; Vector3 v = GameLoopManager.Instance.Player.Velocity; float half = _cargo ? 4f : 1.6f; _vox.Shed(-half, 999f, -999f, v); _vox.Shed(-999f, half, -999f, v); for (int i = 0; i < 4; i++) Fx.Blocks(transform.position, 22, _cargo ? .9f : .5f, v * .7f, Skin(), 30f); Fx.Explosion(transform.position, 16f, transform.forward * 60f); _model.SetActive(false); if (_gear != null) _gear.SetActive(false); _tl.emitting = _tr.emitting = false; }

        /// <summary>Restores up to `points` of damage, worst section first. Returns points actually repaired.</summary>
        public float Repair(float points)
        {
            float before = 1f - IntegrityRatio, left = points; void Fix(ref float v, float max) { float d = Mathf.Min(left, max - v); v += d; left -= d; } Fix(ref _body, _bodyMax); Fix(ref _engine, _engineMax); Fix(ref _left, _wingMax); Fix(ref _right, _wingMax);
            foreach (var m in _mats) m.SetFloat("_Damage", (1f - IntegrityRatio) * .8f); float hurt = 1f - IntegrityRatio; if (before > .001f) { _vox.Heal(1f - hurt / before); _lostL = _left <= 0f; _lostR = _right <= 0f; Wings(); } return points - left;
        }

        /// <summary>Soft moonlit fill so the player's aircraft reads against a night sky.</summary>
        private void NightFill()
        {
            if (_fill == null) { _fill = new GameObject("NightFill").AddComponent<Light>(); _fill.transform.SetParent(transform, false); _fill.type = LightType.Point; _fill.color = new Color(.68f, .82f, 1f); _fill.shadows = LightShadows.None; }
            float r = _cargo ? 34f : 17f, n = Atmosphere.Instance.Night; _fill.enabled = n > .5f; _fill.range = r * 3f; _fill.intensity = r * r * 1.5f * n; _fill.transform.localPosition = new Vector3(-r * .35f, r * .55f, -r * .85f);
        }

        private readonly List<(Transform t, float x, float phase)> _puffs = new();
        /// <summary>Small white blocks streaming back over the wings while the jet pulls hard.</summary>
        private void Vapour(float pull)
        {
            if (_puffs.Count == 0) { if (pull < .05f) return; var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); for (int i = 0; i < 44; i++) _puffs.Add((Models.AddMesh(transform, "Vapour", cube, Models.Mat("White"), Vector3.zero, Vector3.zero).transform, (i % 2 == 0 ? 1f : -1f) * Random.Range(1.7f, 5.4f), Random.value)); }
            foreach (var (t, x, phase) in _puffs)
            {
                bool gone = x < 0f ? _lostL : _lostR; float k = Mathf.Repeat(phase + Time.time * 2.6f, 1f), size = gone ? 0f : .62f * pull * Mathf.Sin(k * Mathf.PI) * (.5f + phase); bool on = size > .04f; if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); if (!on) continue;
                t.localPosition = new Vector3(x, .55f + .5f * phase + .5f * k, -.4f - Mathf.Abs(x) * .35f - 6.5f * k); t.localScale = new Vector3(size, size * .7f, size * 1.7f);
            }
        }

        public void Animate(float throttle, float g, float agl)
        {
            if (_dead) return; float dt = Time.deltaTime; NightFill(); for (int i = 0; i < _props.Count; i++) _props[i].Rotate(0f, 0f, (i % 2 == 0 ? 1f : -1f) * 1900f * dt, Space.Self);
            var fly = GameLoopManager.Instance.Player; bool idle = fly.Speed < 1f && transform.position.y - World.Surface(transform.position) < 3.6f;      // engines wind down once it has stopped
            foreach (var f in _flames) { var s = f.localScale; f.gameObject.SetActive(!idle || s.z > .08f); s.z = Mathf.Lerp(s.z, idle ? 0f : .8f + throttle * throttle * 7f, (idle ? 1.6f : 8f) * dt) * (1f + .5f * dt * (Mathf.PerlinNoise(Time.time * 6f, 3f) - .5f) * 12f); f.localScale = s; } bool vapour = g > .55f; _tl.emitting = _tr.emitting = vapour || !_cargo && throttle > .93f && agl > 30f; Buffet(throttle, agl); float pull = GameLoopManager.Instance.Player.HighG; _tl.widthMultiplier = _tr.widthMultiplier = 1f + 2.5f * pull;
            Vapour(_cargo ? 0f : pull);
            float hurt = Mathf.Min(LeftWingRatio, Mathf.Min(RightWingRatio, Mathf.Min(EngineRatio, _body / _bodyMax))); if (hurt < .55f && agl > 4f && (_smoke -= dt) <= 0f)
            {
                _smoke = .03f; Vector3 p = LeftWingRatio == hurt ? new(_cargo ? -7f : -3f, _cargo ? 2f : 0f, 0f) : RightWingRatio == hurt ? new(_cargo ? 7f : 3f, _cargo ? 2f : 0f, 0f) : new(0f, 0f, _cargo ? -8f : -6f); p = transform.TransformPoint(p);
                Fx.Smoke(p, transform.forward * 20f, _cargo ? 3.4f : 2.2f, 1.9f, new Color(.13f, .13f, .13f, .5f)); if (hurt < .25f) Fx.Fire(p, transform.forward * 60f, 1.8f, .25f);
            }
        }
    }

    /// <summary>Carries one salvaged block from open air to its place on the hull.</summary>
    public class BoltOn : MonoBehaviour
    {
        private Vector3 _home, _from; private float _t; private Quaternion _spin;
        public void Begin(Vector3 home) { _home = home; _from = home + Random.onUnitSphere * Random.Range(9f, 16f); _spin = Random.rotation; _t = -Random.Range(0f, .7f); transform.localPosition = _from; }
        private void Update()
        {
            _t += Time.deltaTime; float k = Mathf.Clamp01(_t / 1.1f); k *= k; transform.localPosition = Vector3.Lerp(_from, _home, k); transform.localRotation = Quaternion.Slerp(_spin, Quaternion.identity, k); if (k < 1f) return;
            Fx.Sparks(transform.position, 4, 12f, GameLoopManager.Instance.Player.Velocity); Sfx.Ui(Sfx.Clip.Hit, .16f, Random.Range(1.1f, 1.5f)); Destroy(this);
        }
    }
}
