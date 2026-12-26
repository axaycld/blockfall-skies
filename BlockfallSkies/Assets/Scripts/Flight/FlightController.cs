using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlockfallSkies
{
    public enum InputDeviceType { KeyboardMouse, Gamepad, Touch }

    /// <summary>Arcade flight model in real units (metres, m/s) for the freighter and the fighter, on keyboard, gamepad and touch.</summary>
    [RequireComponent(typeof(Airframe))]
    public class FlightController : MonoBehaviour
    {
        public const float GunRange = 1500f, MissileRange = 4200f, MissileCooldown = 1.8f, FlareCooldown = 6f;
        private struct Envelope { public float Min, Cruise, Max, Accel, Pitch, Roll, BankYaw, Rudder, Rotate, Gear, Span; }
        private static readonly Envelope Cargo = new() { Min = 68f, Cruise = 112f, Max = 158f, Accel = 15f, Pitch = 26f, Roll = 50f, BankYaw = 17f, Rudder = 11f, Rotate = 58f, Gear = 3.1f, Span = 17f };
        private static readonly Envelope Fighter = new() { Min = 85f, Cruise = 175f, Max = 295f, Accel = 48f, Pitch = 50f, Roll = 135f, BankYaw = 22f, Rudder = 20f, Rotate = 65f, Gear = 1.95f, Span = 5.4f };
        private Envelope E { get { if (IsHeavy || Loadout.Fitted.Count == 0) return IsHeavy ? Cargo : Fighter; var e = Fighter; float s = Loadout.Speed, t = Loadout.Turn; e.Cruise *= Mathf.Lerp(1f, s, .5f); e.Max *= s; e.Accel *= Loadout.Accel; e.Pitch *= t; e.Roll *= Mathf.Lerp(1f, t, .7f); e.BankYaw *= t; return e; } }

        private Airframe _plane;
        private float _speed, _gunTimer, _missileTimer, _flareTimer, _smoothPitch, _smoothRoll, _smoothYaw, _collisionCooldown, _throttle;
        private Vector2 _touchStick; private float _touchThrottleDelta; private bool _touchFire, _touchMissile, _touchFlare, _touchTarget, _touchHighG, _cutsceneTakeoff;

        public bool IsHeavy { get; private set; }
        public bool OnGround { get; private set; }
        public EnemyCraft CurrentTarget { get; private set; }
        /// <summary>0..1: how hard the jet is hauling itself round. Far tighter turning, paid for in speed.</summary>
        public float HighG { get; private set; } private float _highGTime;
        /// <summary>True once a high-G turn has been held long enough to throw off a missile.</summary>
        public bool Breaking => _highGTime > .35f;
        public float Speed => _speed;
        public float MaxSpeed => E.Max;
        public float Throttle => _throttle;
        public float Altitude => transform.position.y;
        public float AltitudeAboveGround => transform.position.y - World.Surface(transform.position);
        public Vector3 Velocity { get; private set; }
        public float LoadFactor { get; private set; }
        public float FlareCooldownRemaining => Mathf.Max(0f, _flareTimer);
        public float MissileCooldownRemaining => Mathf.Max(0f, _missileTimer);
        public bool FollowTargetHeld { get; private set; }
        public Vector2 FreeLookAngles { get; private set; }
        public bool IsFreeLooking { get; private set; }
        public bool ControlAllowed { get; private set; } = true;
        public bool WeaponsAllowed { get; private set; } = true;
        /// <summary>Fire control held, even when unarmed: the freighter uses it to release cargo.</summary>
        public bool FireHeld { get; private set; }
        /// <summary>Replaces UNARMED on the HUD while cargo can be dropped.</summary>
        public string CargoText { get; set; }
        public event Action OnFlareDeployed;
        public InputDeviceType ActiveInput { get; private set; } = Application.isMobilePlatform ? InputDeviceType.Touch : InputDeviceType.KeyboardMouse;

        /// <summary>True when a missile fired now would guide on the current target.</summary>
        public bool HasMissileLock => !MissilesJammed && CurrentTarget != null && CurrentTarget.IsAlive && Vector3.Distance(transform.position, CurrentTarget.transform.position) < MissileRange && Vector3.Angle(transform.forward, CurrentTarget.transform.position - transform.position) < 32f;

        /// <summary>Heat or jamming keeps missiles on the rails; guns still work.</summary>
        public bool MissilesJammed { get; set; }
        private float _rockL = -9f, _rockR = -9f;
        /// <summary>True just after the wings have been tipped one way and then the other: the signal for "it is me".</summary>
        public bool RockedWings { get; private set; }

        public string Hint(string key)
        {
            return (ActiveInput, key) switch
            {
                (InputDeviceType.Gamepad, "Takeoff") => $"Hold RT (Throttle) + {(Options.InvertPitch ? "Push Left Stick Forward" : "Pull Left Stick Back")} to Take Off",
                (InputDeviceType.Touch, "Takeoff")   => $"Slide Throttle Up + {(Options.InvertPitch ? "Push Virtual Stick Up" : "Pull Virtual Stick Down")} to Take Off",
                (_, "Takeoff")                       => $"Hold SHIFT (Throttle) + Hold {(Options.InvertPitch ? "W" : "S")} (Pull Up) to Take Off",

                (InputDeviceType.Gamepad, "Flight")  => "Left Stick = Pitch/Roll • LB/RB = Yaw",
                (InputDeviceType.Touch, "Flight")    => "Virtual Stick = Steer • Slider = Speed",
                (_, "Flight")                        => "W/S = Pitch • A/D = Roll • Q/E = Yaw",

                (InputDeviceType.Gamepad, "Boost")   => "Hold RT to Boost / LT to Brake",
                (InputDeviceType.Touch, "Boost")     => "Use Throttle Slider for Speed",
                (_, "Boost")                         => "Hold SHIFT to Boost / CTRL to Brake",

                (InputDeviceType.Gamepad, "Combat")  => "A Guns • B Missile • Y Target • LT+RT High-G Turn",
                (InputDeviceType.Touch, "Combat")    => "Hold GUNS • Tap MISSILE / FLARE / TARGET • Hold HIGH-G to turn hard",
                (_, "Combat")                        => "SPACE Guns • F Missile • TAB Target • Hold C High-G Turn",

                (InputDeviceType.Gamepad, "HighG")   => "LT+RT + pull",
                (InputDeviceType.Touch, "HighG")     => "HIGH-G + pull",
                (_, "HighG")                         => Options.InvertPitch ? "C + W" : "C + S",

                (InputDeviceType.Gamepad, "Flare")   => "X",
                (InputDeviceType.Touch, "Flare")     => "FLARE Btn",
                (_, "Flare")                         => "R",

                _ => key
            };
        }

        /// <summary>The player is bringing a crippled jet down on Highway Nine: it slows by itself, is nudged onto the centreline, and rolls to a stop beside the lamp.</summary>
        public bool Landing { get; set; }
        private const float TouchZ = -560f, StopZ = -1512f; private bool OnFinal { get { Vector3 p = transform.position; return Landing && !OnGround && p.z < 3000f && p.z > World.RunwayZ0 + 500f && Mathf.Abs(p.x) < 200f + Mathf.Max(0f, p.z - TouchZ) * .35f && transform.forward.z < -.35f; } }
        private void Glide(float dt)
        {
            Vector3 p = transform.position; float left = Mathf.Max(0f, p.z - TouchZ), ahead = Mathf.Lerp(220f, 620f, left / 2500f), y = World.RunwayY + Mathf.Max(0f, left - ahead) * .085f, near = Mathf.InverseLerp(3000f, 500f, left); Vector3 to = new Vector3(0f, Mathf.Min(y, p.y + 12f), p.z - ahead) - p; float hdg = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, slope = Mathf.Clamp(-Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg, -4f, 11f); Vector3 a = transform.eulerAngles; float rate = Mathf.Lerp(3f, 15f, near) * dt;
            transform.rotation = Quaternion.Euler(Mathf.MoveTowardsAngle(a.x, slope, rate), Mathf.MoveTowardsAngle(a.y, hdg, rate), Mathf.MoveTowardsAngle(a.z, 0f, rate * 1.6f));
        }

        public void SetCutsceneTakeoff(bool active) => _cutsceneTakeoff = active;
        public void SetCargoHandling(bool cargo) => IsHeavy = cargo;
        public void SetMissionPermissions(bool control, bool weapons) { ControlAllowed = control; WeaponsAllowed = weapons; if (!control) _touchFire = _touchHighG = false; }
        public void SetTouchStick(Vector2 stick) => _touchStick = stick;
        public void SetTouchThrottle(float delta) => _touchThrottleDelta = delta;
        public void SetTouchFire(bool firing) => _touchFire = firing;
        public void SetTouchHighG(bool on) => _touchHighG = on;
        public void TriggerMissile() => _touchMissile = true;
        public void TriggerFlare() => _touchFlare = true;
        public void TriggerTarget() => _touchTarget = true;
        public void ClearTarget() => CurrentTarget = null;

        private void Awake() { _plane = GetComponent<Airframe>(); _speed = Fighter.Cruise; }

        public void ResetFlight(Vector3 pos, Quaternion rot, float speed = -1f)
        { AreaTimer = AreaTime; Landing = false;
            transform.SetPositionAndRotation(pos, rot); _speed = speed >= 0f ? speed : E.Cruise; OnGround = World.OnRunway(pos) && pos.y < World.Surface(pos) + E.Gear + 1f; _throttle = OnGround ? 0f : .5f; Velocity = transform.forward * _speed;
            _gunTimer = _missileTimer = _flareTimer = _smoothPitch = _smoothRoll = _smoothYaw = 0f; HighG = _highGTime = 0f; _cutsceneTakeoff = false; _collisionCooldown = _grace = 1.5f; _into = null; FreeLookAngles = Vector2.zero; Missile.ClearAll(); Guns.Clear();
        }

        /// <summary>Selects the next contact, preferring the one nearest the nose when nothing is selected.</summary>
        public void CycleTarget(List<EnemyCraft> targets)
        {
            var alive = targets.FindAll(t => t != null && t.IsAlive); if (alive.Count == 0) { CurrentTarget = null; return; }
            alive.Sort((a, b) => Score(a).CompareTo(Score(b))); CurrentTarget = CurrentTarget != null && alive.Count > 1 && alive[0] == CurrentTarget ? alive[1] : alive[0];
        }

        private float Score(EnemyCraft t) { Vector3 d = t.transform.position - transform.position; return d.magnitude * (1f + Vector3.Angle(transform.forward, d) / 45f) * (t.IsSide ? 1.5f : 1f); }

        private readonly List<EnemyCraft> _seen = new(); private float _followHold;
        /// <summary>When the player last switched target by hand.</summary>
        public float SwitchedAt { get; private set; } = -9f;
        /// <summary>The target button: steps through every living enemy, best placed first, before any comes round again.</summary>
        public bool NextTarget(List<EnemyCraft> targets)
        {
            var alive = targets.FindAll(t => t != null && t.IsAlive); if (alive.Count == 0 || alive.Count == 1 && alive[0] == CurrentTarget) return false;
            if (Time.time - SwitchedAt > 6f) _seen.Clear(); if (CurrentTarget != null && !_seen.Contains(CurrentTarget)) _seen.Add(CurrentTarget);
            var fresh = alive.FindAll(t => !_seen.Contains(t)); if (fresh.Count == 0) { _seen.Clear(); _seen.Add(CurrentTarget); fresh = alive.FindAll(t => t != CurrentTarget); }
            fresh.Sort((a, b) => Score(a).CompareTo(Score(b))); CurrentTarget = fresh[0]; SwitchedAt = Time.time; return true;
        }

        private void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            var gm = GameLoopManager.Instance; if (_plane.IsDestroyed || gm.State == LoopState.Briefing) { Sfx.Engine(IsHeavy, 0f, 0f); return; }
            _gunTimer -= dt; _missileTimer -= dt; _flareTimer -= dt; _collisionCooldown -= dt;
            ReadFlightInput(out float pitch, out float roll, out float yaw, out float thr, out bool guns, out bool missile, out bool next, out bool flare, out bool follow);
            missile |= _touchMissile; flare |= _touchFlare; next |= _touchTarget; _touchMissile = _touchFlare = _touchTarget = false; UpdateFreeLook();
            bool auto = !ControlAllowed || gm.State != LoopState.Playing;
            if (auto) { guns = missile = next = flare = follow = false; Autopilot(out pitch, out roll, out yaw, out thr, dt); }
            FireHeld = guns; if (!WeaponsAllowed) guns = missile = false;
            _followHold = follow ? _followHold + dt : 0f; FollowTargetHeld = _followHold > .25f; var e = E;      // a tap only switches, a hold turns the camera

            // High-G turn: works while there is speed to spend, then fades until the jet picks up again
            bool haul = !auto && !IsHeavy && !OnGround && HighGHeld() && Mathf.Abs(pitch) > .35f; float was = HighG; HighG = Mathf.MoveTowards(HighG, haul ? Mathf.InverseLerp(e.Min, e.Min + 45f, _speed) : 0f, (haul ? 6f : 4f) * dt); _highGTime = haul && HighG > .3f ? _highGTime + dt : 0f;
            if (haul && was < .05f && HighG >= .05f) Sfx.Ui(Sfx.Clip.Whoosh, .55f, .7f); if (HighG > .2f) { thr = 0f; GameLoopManager.Instance.Shake(.2f * HighG); }

            if (Landing && OnGround && !auto) thr = Mathf.Min(0f, thr); bool final = !auto && OnFinal;
            // Speed: throttle, gravity along the flight path, and a slow return to cruise
            _throttle = Mathf.MoveTowards(_throttle, thr > 0f ? 1f : thr < 0f ? 0f : .5f, 2.5f * dt);
            float max = Mathf.Lerp(e.Cruise, e.Max, _plane.EngineRatio), min = OnGround ? 0f : e.Min;
            if (HighG > .2f) _speed -= 40f * HighG * dt; else if (Mathf.Abs(thr) > .05f) _speed += thr * e.Accel * dt; else if (!OnGround) _speed = Mathf.MoveTowards(_speed, final ? Mathf.Lerp(98f, 150f, Mathf.InverseLerp(TouchZ + 400f, 2600f, transform.position.z)) : e.Cruise, e.Accel * .3f * dt);
            if (Landing && OnGround) { float room = Mathf.Max(20f, transform.position.z - StopZ); _speed = Mathf.MoveTowards(_speed, 0f, Mathf.Clamp(_speed * _speed / (2f * room), 4f, 30f) * dt); }
            if (!OnGround) _speed -= transform.forward.y * 9.8f * .9f * dt; _speed = Mathf.Clamp(_speed, min, max * (transform.forward.y < -.2f ? 1.12f : 1f));

            // Attitude: wing damage weakens control and pulls to the damaged side
            float left = _plane.LeftWingRatio, right = _plane.RightWingRatio, health = Mathf.Clamp((left + right) * .5f, .45f, 1f), agility = Mathf.Lerp(1.05f, .72f, Mathf.InverseLerp(e.Cruise, e.Max, _speed)), k = 1f - Mathf.Exp(-(IsHeavy ? 4f : 9f) * dt);
            _smoothPitch = Mathf.Lerp(_smoothPitch, pitch, k); _smoothRoll = Mathf.Lerp(_smoothRoll, roll, k); _smoothYaw = Mathf.Lerp(_smoothYaw, yaw, k);
            if (OnGround)
            {
                float hdg = transform.eulerAngles.y + (_smoothYaw + _smoothRoll * .5f) * 16f * Mathf.Clamp01(_speed / 15f) * dt, nose = !Landing && _speed > e.Rotate && _smoothPitch < -.1f ? 9f * -_smoothPitch : 0f;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(-nose, hdg, 0f), 2.2f * dt);
            }
            else
            {
                transform.Rotate(_smoothPitch * e.Pitch * health * Mathf.Lerp(agility, 2f, HighG) * dt, _smoothYaw * e.Rudder * dt, (-_smoothRoll * e.Roll * health + (auto ? 0f : (right - left) * (final ? -4f : -20f))) * dt, Space.Self);
                Vector3 a = transform.eulerAngles; float bank = Mathf.DeltaAngle(0f, a.z), pit = Mathf.DeltaAngle(0f, a.x); bool level = transform.up.y > 0f;
                if (IsHeavy) { if (Mathf.Abs(roll) < .05f) bank = Mathf.Lerp(bank, 0f, .7f * dt); transform.rotation = Quaternion.Euler(Mathf.Clamp(pit, -32f, 32f), a.y, bank); }      // even the freighter can roll all the way round; let go and it rights itself
                else if (level && Mathf.Abs(roll) < .05f && Mathf.Abs(pit) < 40f && Mathf.Abs(bank) < 25f) transform.rotation = Quaternion.Euler(a.x, a.y, Mathf.Lerp(bank, 0f, 1.2f * dt));
                transform.Rotate(Vector3.up, -Mathf.Sin(transform.eulerAngles.z * Mathf.Deg2Rad) * e.BankYaw * dt * Mathf.Clamp01(1f - Mathf.Abs(transform.forward.y)), Space.World); if (final) Glide(dt);
            }
            float tip = Mathf.DeltaAngle(0f, transform.eulerAngles.z); if (tip > 17f) _rockL = Time.time; if (tip < -17f) _rockR = Time.time; RockedWings = !auto && !OnGround && _rockL > 0f && _rockR > 0f && Mathf.Abs(_rockL - _rockR) < 3f && Time.time - Mathf.Max(_rockL, _rockR) < .2f;
            LoadFactor = Mathf.Abs(_smoothPitch) * _speed / e.Cruise + HighG; Vector3 before = transform.position; transform.position += transform.forward * (_speed * dt);
            KeepInAirspace(dt, auto); if (auto) _grace = 1f; else if ((_grace -= dt) <= 0f) HitStructures(e, before); if (_plane.IsDestroyed) return; GroundContact(e, dt, auto); Velocity = (transform.position - before) / dt; if (Velocity.magnitude > 600f) Velocity = transform.forward * _speed;
            _plane.Animate(_throttle, LoadFactor, AltitudeAboveGround); Sfx.Engine(IsHeavy, .15f + .85f * Mathf.Max(_throttle * .8f, _speed / e.Max * .6f), _speed / Fighter.Max, IsHeavy || OnGround && _speed < 5f ? 0f : Mathf.InverseLerp(.6f, 1f, _throttle));

            if (guns) FireGuns(); if (missile) FireMissile(); if (flare) DeployFlares(); if (next && NextTarget(gm.Targets)) Sfx.Ui(Sfx.Clip.Click);
            if (CurrentTarget != null && !CurrentTarget.IsAlive) CycleTarget(gm.Targets);
        }

        /// <summary>Flies the aircraft during cutscenes: level, clear of terrain and towers, and inside the bay.</summary>
        private void Autopilot(out float pitch, out float roll, out float yaw, out float thr, float dt)
        {
            yaw = roll = 0f; thr = 0f; pitch = 0f;
            if (_cutsceneTakeoff) { thr = 1f; pitch = _speed > E.Rotate && Mathf.DeltaAngle(0f, transform.eulerAngles.x) > -11f ? -.6f : 0f; if (OnGround) return; }
            else if (OnGround) { _speed = Mathf.MoveTowards(_speed, 0f, 12f * dt); return; }
            Vector3 p = transform.position; float need = 170f; for (int i = 1; i <= 3; i++) { Vector3 q = p + transform.forward * (i * 260f); need = Mathf.Max(need, World.Surface(q) + 130f, Solids.Top(q, 70f) + 60f); }
            Vector3 c = World.Centre - p; c.y = 0f; float wantBank = 0f; if (c.magnitude > 3800f && p.y < 2000f) wantBank = Mathf.Clamp(-Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, Vector3.up), c, Vector3.up), -25f, 25f);
            Vector3 a = transform.eulerAngles; float wantPitch = _cutsceneTakeoff ? -11f : Mathf.Clamp((p.y - need) * .12f, -20f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(wantPitch, a.y, wantBank), 1.3f * dt); pitch = 0f;
        }

        public const float AreaTime = 30f;
        /// <summary>Seconds left to get back into the map, and metres past its edge.</summary>
        public float AreaTimer { get; private set; } = AreaTime; public float OutBy { get; private set; } public bool OutOfArea => AreaTimer < AreaTime;

        private void KeepInAirspace(float dt, bool auto)
        {
            Vector3 p = transform.position, c = p - World.Centre; c.y = 0f; if (p.y > 4500f) { p.y = 4500f; transform.position = p; } OutBy = c.magnitude - World.AirspaceRadius; if (OutBy <= 0f) { AreaTimer = AreaTime; return; }
            if (!auto)
            {
                // Outside the map the player keeps control but has to come back before the clock runs out
                if (AreaTimer >= AreaTime) DialogueSystem.Instance.Say(SpeakerId.Pip, "Kite, you're leaving the map! Turn back to Valmora Bay!", 2.8f); int was = Mathf.CeilToInt(AreaTimer); AreaTimer -= dt; if (Mathf.CeilToInt(AreaTimer) != was) Sfx.Ui(Sfx.Clip.Click, .7f, AreaTimer < 10f ? 1.7f : 1.15f); if (AreaTimer <= 0f) GameLoopManager.Instance.LeftArea(); return;
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Vector3.Slerp(Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized, -c.normalized, .6f)), 1.1f * dt);
        }

        private void GroundContact(Envelope e, float dt, bool auto)
        {
            Vector3 p = transform.position; float floor = World.Surface(p) + e.Gear; bool runway = World.OnRunway(p);
            if (p.y > floor + .05f && !(OnGround && _speed < e.Rotate)) { OnGround = false; return; }
            if (runway && (OnGround || (transform.up.y > .8f && transform.forward.y > -.25f))) { if (!Landing && transform.forward.y > .05f && _speed > e.Rotate) { OnGround = false; p.y = Mathf.Max(p.y, floor + .06f); } else { OnGround = true; p.y = floor; } transform.position = p; return; }
            OnGround = false; if (p.y > floor + 2f) return; p.y = floor + 3f; transform.position = p; Vector3 a = transform.eulerAngles; float dive = Mathf.DeltaAngle(0f, a.x); transform.rotation = Quaternion.Euler(Mathf.Min(dive, -10f), a.y, Mathf.DeltaAngle(0f, a.z) * .5f);
            if (auto || _collisionCooldown > 0f) return; _collisionCooldown = 1.2f; bool sea = World.Height(p.x, p.z) < 0f; if (sea) Fx.Splash(p, 14f); else Fx.Smoke(p, Vector3.up * 8f, 14f, 2f, new Color(.4f, .36f, .3f, .7f));
            _plane.DamageAtWorldPoint(p, dive > 22f ? 12f : 4f); if (!_plane.IsDestroyed) DialogueSystem.Instance.Say(SpeakerId.Pip, sea ? "You just skipped off the water! Pull up!" : "Terrain! Pull up, pull up!", 2.2f);
        }

        private const float Fatal = 42f;      // speed into the surface, in m/s, that no hull survives
        private float _grace; private string _into;
        /// <summary>What ended the flight, when it ended by flying into something.</summary>
        public string CrashedInto => _into;
        /// <summary>The last thing touched without being lost, and how hard, for testing.</summary>
        public string LastTouch { get; private set; }

        /// <summary>Head-on is the end of the flight. A glancing touch scrapes, costs hull and pushes the aircraft back out; it can never pass through.</summary>
        private void HitStructures(Envelope e, Vector3 before)
        {
            if (Ram(before)) return; Vector3 v = transform.forward * _speed; float nose = IsHeavy ? 14f : 8f; bool strip = World.OnRunway(transform.position) && (OnGround || transform.up.y > .8f && transform.forward.y > -.25f);
            if (Obstacles.Hit(before, transform, nose, e.Span, out var s) && !(strip && s.What == "the ground"))
            {
                float into = -Vector3.Dot(v, s.Normal); bool ground = s.What is "the ground" or "the sea" or "a hillside";
                if (!ground && into <= Fatal && Obstacles.Ahead(before, transform.forward, nose + 14f, out var core)) into = Mathf.Max(into, -Vector3.Dot(v, core.Normal));
                if (into > Fatal && Wreck(s.At, s.What)) return; if (ground && into <= Fatal) return;      // a shallow touch is a skid, handled by the ground contact
                Vector3 dir = (Vector3.ProjectOnPlane(transform.forward, s.Normal).normalized + s.Normal * .3f + Vector3.up * .08f).normalized; transform.SetPositionAndRotation(before + s.Normal * 2.5f, Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, transform.up), .8f)); _speed = Mathf.Max(e.Min, _speed * .93f);
                if (_collisionCooldown > 0f) return; _collisionCooldown = .6f; Rumble.Pulse(.8f, .8f, .4f); LastTouch = $"{s.What} {into:0} m/s at {s.At:0}"; Fx.Sparks(s.At, 30, 40f, v * .4f); Sfx.At(Sfx.Clip.Crumble, s.At, .7f, 1.2f); if (s.What == "a building") Destruction.Blast(s.At, 5f, 10f); _plane.DamageAtWorldPoint(s.At, Mathf.Lerp(2.5f, 9f, into / Fatal)); if (!_plane.IsDestroyed) DialogueSystem.Instance.Say(SpeakerId.Pip, "You scraped it! Pull away!", 2.2f); return;
            }
            if (_collisionCooldown <= 0f && (Obstacles.InTrees(transform.position, out var tree) || Obstacles.InTrees(transform.position + transform.forward * nose, out tree))) { _collisionCooldown = .5f; LastTouch = "a tree"; Fx.Blocks(tree, 26, .8f, v * .35f, new Color(.16f, .3f, .12f), 18f); Sfx.At(Sfx.Clip.Crumble, tree, .6f, 1.5f); _plane.DamageAtWorldPoint(transform.position + transform.forward * 5f, 3f); if (!_plane.IsDestroyed) DialogueSystem.Instance.Say(SpeakerId.Pip, "Trees! You're in the trees! Climb!", 2.2f); }
        }

        private bool Wreck(Vector3 at, string what)
        {
            if (!_plane.Crash()) return false; _into = what; if (what == "the sea") Fx.Splash(at, 26f); else { Fx.Explosion(at, 20f); Destruction.Blast(at, 14f, 45f); } _speed = 0f; Velocity = Vector3.zero; return true;
        }

        /// <summary>Meeting another aircraft in the air. A small one is destroyed and the hull suffers; a big one is a wall.</summary>
        private bool Ram(Vector3 before)
        {
            float dt = Time.deltaTime; Vector3 p = transform.position; foreach (var t in GameLoopManager.Instance.Targets)
            {
                if (t == null || !t.IsAlive || !t.gameObject.activeInHierarchy || t.Kind == CraftKind.ShipPart) continue; Vector3 q = t.transform.position, a = before - (q - t.Velocity * dt), d = p - q - a; if ((p - q).sqrMagnitude > 90000f) continue;
                float k = d.sqrMagnitude < .01f ? 0f : Mathf.Clamp01(-Vector3.Dot(a, d) / d.sqrMagnitude), r = t.Kind == CraftKind.Node ? t.Radius * .75f + 2f : t.Radius * .5f + 2.5f; if ((a + d * k).sqrMagnitude > r * r) continue;
                bool big = t.Kind is CraftKind.Bomber or CraftKind.Command or CraftKind.Rebuilder || t.Kind == CraftKind.Node && t.Radius > 40f; float hit = (transform.forward * _speed - t.Velocity).magnitude; Vector3 at = (p + q) * .5f;
                if (big && hit > Fatal && Wreck(at, "an aircraft")) return true; if (_collisionCooldown > 0f) continue; _collisionCooldown = .8f; LastTouch = t.Label; if (t.Kind == CraftKind.Balloon) { t.TakeDamage(999f, true, at); continue; }
                Fx.Explosion(at, 7f, Velocity * .5f); if (t.Hostile || t.Kind == CraftKind.Node) t.TakeDamage(60f, true, at); _plane.DamageAtWorldPoint(at, t.Kind == CraftKind.Node ? 5f : 9f); if (_plane.IsDestroyed) { _into = "another aircraft"; return true; }
                transform.position += (p - q).normalized * 4f; DialogueSystem.Instance.Say(SpeakerId.Pip, "You hit it! With the plane! Don't hit them with the plane!", 2.6f); return false;
            }
            return false;
        }

        private bool HighGHeld()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            return _touchHighG || kb != null && (kb.cKey.isPressed || kb.shiftKey.isPressed && kb.ctrlKey.isPressed) || gp != null && gp.leftTrigger.ReadValue() > .5f && gp.rightTrigger.ReadValue() > .5f;
        }

        private void ReadFlightInput(out float pitch, out float roll, out float yaw, out float throttle,
            out bool fireGuns, out bool fireMissile, out bool switchTarget, out bool flare, out bool followHeld)
        {
            pitch = _touchStick.y;
            roll = _touchStick.x;
            yaw = 0f;
            throttle = _touchThrottleDelta;
            fireGuns = _touchFire;
            fireMissile = false;
            switchTarget = false;
            flare = false;
            followHeld = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.anyKey.isPressed) ActiveInput = InputDeviceType.KeyboardMouse;
                if (kb.wKey.isPressed) pitch += 1f;
                if (kb.sKey.isPressed) pitch -= 1f;
                if (kb.aKey.isPressed) roll -= 1f;
                if (kb.dKey.isPressed) roll += 1f;
                if (kb.qKey.isPressed) yaw -= 1f;
                if (kb.eKey.isPressed) yaw += 1f;
                if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) throttle += 1f;
                if (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) throttle -= 1f;
                if (kb.spaceKey.isPressed) fireGuns = true;
                if (kb.fKey.wasPressedThisFrame) fireMissile = true;
                if (kb.tabKey.wasPressedThisFrame) switchTarget = true;
                if (kb.rKey.wasPressedThisFrame) flare = true;
                if (kb.tabKey.isPressed) followHeld = true;
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 ls = gp.leftStick.ReadValue();
                if (ls.sqrMagnitude > 0.04f || gp.rightTrigger.ReadValue() > 0.1f || gp.leftTrigger.ReadValue() > 0.1f ||
                    gp.buttonSouth.isPressed || gp.buttonEast.isPressed || gp.buttonWest.isPressed || gp.buttonNorth.isPressed ||
                    gp.leftShoulder.isPressed || gp.rightShoulder.isPressed)
                {
                    ActiveInput = InputDeviceType.Gamepad;
                }
                if (ls.sqrMagnitude > 0.02f)
                {
                    roll += ls.x;
                    pitch += ls.y;
                }
                if (gp.leftShoulder.isPressed) yaw -= 1f;
                if (gp.rightShoulder.isPressed) yaw += 1f;
                throttle += gp.rightTrigger.ReadValue() - gp.leftTrigger.ReadValue();
                if (gp.buttonSouth.isPressed) fireGuns = true;
                if (gp.buttonEast.wasPressedThisFrame) fireMissile = true;
                if (gp.buttonNorth.wasPressedThisFrame) switchTarget = true;
                if (gp.buttonWest.wasPressedThisFrame) flare = true;
                if (gp.buttonNorth.isPressed) followHeld = true;
            }

            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed && (Application.isMobilePlatform || Gamepad.current == null))
                ActiveInput = InputDeviceType.Touch;

            pitch = Mathf.Clamp(pitch, -1f, 1f) * (Options.InvertPitch ? -1f : 1f);
            roll = Mathf.Clamp(roll, -1f, 1f);
            yaw = Mathf.Clamp(yaw, -1f, 1f);
            throttle = Mathf.Clamp(throttle, -1f, 1f);
        }

        private void UpdateFreeLook()
        {
            bool looking = false;
            Vector2 angles = FreeLookAngles;

            // Gamepad Right Stick (standard Ace Combat free-look)
            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 rs = gp.rightStick.ReadValue();
                float push = Mathf.InverseLerp(.15f, .95f, rs.magnitude); if (push > 0f)
                {
                    looking = true;
                    ActiveInput = InputDeviceType.Gamepad;
                    rs = rs.normalized * push; angles = Vector2.Lerp(angles, new Vector2(rs.x * 135f, -rs.y * 50f), 1f - Mathf.Exp(-10f * Time.deltaTime));
                }
            }

            // Right Mouse Button + Drag
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                looking = true;
                Vector2 delta = mouse.delta.ReadValue();
                angles.x = Mathf.Clamp(angles.x + delta.x * 0.35f, -150f, 150f);
                angles.y = Mathf.Clamp(angles.y - delta.y * 0.30f, -55f, 55f);
            }

            // Touch right-side drag (outside right-edge buttons)
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.isPressed)
            {
                Vector2 pos = ts.primaryTouch.position.ReadValue();
                if (pos.x > Screen.width * 0.45f && pos.x < Screen.width * 0.78f)
                {
                    looking = true;
                    Vector2 delta = ts.primaryTouch.delta.ReadValue();
                    angles.x = Mathf.Clamp(angles.x + delta.x * 0.35f, -150f, 150f);
                    angles.y = Mathf.Clamp(angles.y - delta.y * 0.30f, -55f, 55f);
                }
            }

            IsFreeLooking = looking;
            FreeLookAngles = looking ? angles : Vector2.Lerp(FreeLookAngles, Vector2.zero, 1f - Mathf.Exp(-5f * Time.deltaTime));
        }

        private void FireGuns()
        {
            bool big = Loadout.Has(Part.Cannon); if (_gunTimer > 0f) return; _gunTimer = big ? .12f : .055f; Vector3 m = big ? transform.TransformPoint(0f, -1.3f, 7.4f) : transform.TransformPoint(.62f, .35f, 6.8f), dir = transform.forward;
            if (CurrentTarget != null && CurrentTarget.IsAlive) { Vector3 lead = (Guns.Lead(m, Velocity, CurrentTarget.transform.position, CurrentTarget.Velocity) - m).normalized; float a = Vector3.Angle(dir, lead); if (a < 3.2f) dir = Vector3.Slerp(dir, lead, .8f); }
            Guns.Fire(m, (dir + UnityEngine.Random.insideUnitSphere * .0035f).normalized * Guns.Muzzle + Velocity, big ? 14f : 4.6f, false); Fx.Glow(m, big ? 5f : 3f, .04f, new Color(1f, .8f, .5f)); Sfx.Ui(Sfx.Clip.Gun, big ? .42f : .3f, UnityEngine.Random.Range(.92f, 1.08f) * (big ? .62f : 1f)); GameLoopManager.Instance.Shake(big ? .09f : .04f); Rumble.Pulse(big ? .3f : .1f, big ? .4f : .28f, big ? .12f : .07f);
        }

        private void FireMissile()
        {
            if (_missileTimer > 0f) return; if (MissilesJammed) { _missileTimer = 1f; Sfx.Ui(Sfx.Clip.Click, .5f, .6f); return; } Rumble.Pulse(.55f, .35f, .28f); if (!HasMissileLock) { _missileTimer = MissileCooldown; Missile.FireDumb(transform.TransformPoint(UnityEngine.Random.value < .5f ? -4.4f : 4.4f, -.8f, 0f), transform.rotation, _speed); return; }
            _missileTimer = MissileCooldown; float side = UnityEngine.Random.value < .5f ? -4.4f : 4.4f; Missile.Fire(transform.TransformPoint(side, -.8f, 0f), transform.rotation, _speed, CurrentTarget); if (Loadout.Has(Part.Rack)) Missile.Fire(transform.TransformPoint(-side, -.8f, 0f), transform.rotation * Quaternion.Euler(0f, side > 0f ? -5f : 5f, 0f), _speed, CurrentTarget);
        }

        private void DeployFlares()
        {
            if (_flareTimer > 0f) return; _flareTimer = FlareCooldown; Sfx.Ui(Sfx.Clip.Flare, .7f); Rumble.Pulse(.12f, .35f, .3f); int n = IsHeavy ? 11 : 6;
            for (int s = -1; s <= 1; s += 2) for (int i = 0; i < n; i++) { float f = i / (n - 1f); Vector3 d = transform.right * (s * Mathf.Lerp(.4f, 1.3f, f)) + transform.up * Mathf.Lerp(.1f, -.6f, f) - transform.forward * .3f; Fx.Flares(transform.position + transform.right * s * 2f - transform.forward * 5f, d.normalized * Mathf.Lerp(28f, 52f, f) + Velocity * .75f); }
            OnFlareDeployed?.Invoke();
        }
    }
}
