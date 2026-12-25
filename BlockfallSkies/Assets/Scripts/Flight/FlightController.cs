using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlockfallSkies
{
    public enum InputDeviceType { KeyboardMouse, Gamepad, Touch }

    /// <summary>
    /// Arcade-sim flight controller supporting Keyboard, Gamepad, and Touch input.
    /// Wing voxel loss on VoxelPlane introduces asymmetric roll drift and reduced turn authority.
    /// </summary>
    [RequireComponent(typeof(VoxelPlane))]
    public class FlightController : MonoBehaviour
    {
        [Header("Flight Tuning")]
        public float minSpeed = 26f;
        public float cruiseSpeed = 48f;
        public float maxSpeed = 78f;
        public float pitchSpeed = 52f;
        public float rollSpeed = 95f;
        public float yawFromRoll = 26f;
        public float rudderYawSpeed = 28f;

        [Header("Weapons")]
        public float gunCooldown = 0.11f;
        public float missileCooldown = 2.2f;
        public float flareCooldown = 6f;

        private VoxelPlane _plane;
        private float _speed;
        private float _gunTimer;
        private float _missileTimer;
        private float _flareTimer;

        // Touch & smoothing state
        private Vector2 _touchStick;
        private float _touchThrottleDelta;
        private bool _touchFire;
        private float _smoothPitch;
        private float _smoothRoll;
        private float _smoothYaw;

        public VoxelTarget CurrentTarget { get; private set; }
        public float Speed => _speed;
        public float Altitude => transform.position.y;
        public bool IsLockedOnByEnemy { get; set; }
        public float FlareCooldownRemaining => Mathf.Max(0f, _flareTimer);
        public float MissileCooldownRemaining => Mathf.Max(0f, _missileTimer);
        public bool FollowTargetHeld { get; private set; }
        public Vector2 FreeLookAngles { get; private set; }
        public bool IsFreeLooking { get; private set; }
        public event Action OnFlareDeployed;
        public bool ControlAllowed { get; private set; } = true;
        public bool WeaponsAllowed { get; private set; } = true;
        public InputDeviceType ActiveInput { get; private set; } =
            (Application.isMobilePlatform && !Application.isEditor) ? InputDeviceType.Touch : InputDeviceType.KeyboardMouse;
        private float _collisionCooldown;
        private bool _isHeavyCargo;
        private bool _cutsceneTakeoff;

        public string Hint(string key)
        {
            return (ActiveInput, key) switch
            {
                (InputDeviceType.Gamepad, "Takeoff") => "Hold RT (Throttle) + Pull Left Stick Back to Take Off",
                (InputDeviceType.Touch, "Takeoff")   => "Slide Throttle Up + Pull Virtual Stick Down to Take Off",
                (_, "Takeoff")                       => "Hold SHIFT (Throttle) + Hold S (Pull Up) to Take Off",

                (InputDeviceType.Gamepad, "Flight")  => "Left Stick = Pitch/Roll • LB/RB = Yaw",
                (InputDeviceType.Touch, "Flight")    => "Virtual Stick = Steer • Slider = Speed",
                (_, "Flight")                        => "W/S = Pitch • A/D = Roll • Q/E = Yaw",

                (InputDeviceType.Gamepad, "Boost")   => "Hold RT to Boost / LT to Brake",
                (InputDeviceType.Touch, "Boost")     => "Use Throttle Slider for Speed",
                (_, "Boost")                         => "Hold SHIFT to Boost / CTRL to Brake",

                (InputDeviceType.Gamepad, "Combat")  => "A Guns • B Missile • Y Target • LB/RB Yaw",
                (InputDeviceType.Touch, "Combat")    => "Tap GUNS / MISSILE / FLARE Buttons",
                (_, "Combat")                        => "SPACE Guns • F Missile • TAB Target • Q/E Yaw",

                (InputDeviceType.Gamepad, "Flare")   => "X",
                (InputDeviceType.Touch, "Flare")     => "FLARE Btn",
                (_, "Flare")                         => "R",

                _ => key
            };
        }

        public void SetCutsceneTakeoff(bool active) => _cutsceneTakeoff = active;

        public void SetCargoHandling(bool isCargo)
        {
            _isHeavyCargo = isCargo;
            if (isCargo) _speed = 38f;
        }

        public void SetMissionPermissions(bool allowControl, bool allowWeapons)
        {
            ControlAllowed = allowControl;
            WeaponsAllowed = allowWeapons;
        }

        private void Awake()
        {
            _plane = GetComponent<VoxelPlane>();
            _speed = cruiseSpeed;
        }

        public void ResetFlight(Vector3 pos, Quaternion rot, float initialSpeed = -1f)
        {
            transform.SetPositionAndRotation(pos, rot);
            _speed = initialSpeed >= 0f ? initialSpeed : (_isHeavyCargo ? 36f : cruiseSpeed);
            _gunTimer = _missileTimer = _flareTimer = 0f;
            IsLockedOnByEnemy = false;
        }

        public void SetTouchStick(Vector2 stick) => _touchStick = stick;
        public void SetTouchThrottle(float delta) => _touchThrottleDelta = delta;
        public void SetTouchFire(bool firing) => _touchFire = firing;
        public void TriggerMissile() => TryFireMissile();
        public void TriggerFlare() => TryDeployFlare();

        public void CycleTarget(List<VoxelTarget> targets)
        {
            var alive = targets.FindAll(t => t != null && t.IsAlive);
            if (alive.Count == 0) { CurrentTarget = null; return; }
            int idx = CurrentTarget != null ? alive.IndexOf(CurrentTarget) : -1;
            CurrentTarget = alive[(idx + 1) % alive.Count];
        }

        private void Update()
        {
            if (_plane.IsDestroyed) return;

            _gunTimer -= Time.deltaTime;
            _missileTimer -= Time.deltaTime;
            _flareTimer -= Time.deltaTime;
            if (_collisionCooldown > 0f) _collisionCooldown -= Time.deltaTime;

            ReadFlightInput(out float pitchIn, out float rollIn, out float yawIn, out float throttleIn,
                out bool fireGuns, out bool fireMissile, out bool switchTarget, out bool flare, out bool followHeld);

            UpdateFreeLook();

            if (!ControlAllowed)
            {
                if (_cutsceneTakeoff)
                {
                    pitchIn = _speed > 26f ? 0.55f : 0f;
                    rollIn = 0f;
                    yawIn = 0f;
                    throttleIn = 1f;
                }
                else
                {
                    pitchIn = rollIn = yawIn = throttleIn = 0f;
                    // Safe slow autopilot hold during cutscenes: keep wings level, safe altitude, and gently curve back toward Valmora Bay!
                    Vector3 eul = transform.eulerAngles;
                    float targetPitchAng = (transform.position.y > 10f && transform.position.y < 78f) ? -10f : 0f;
                    float pitchCorr = Mathf.DeltaAngle(eul.x, targetPitchAng) * 2.5f * Time.deltaTime;

                    Vector3 bayCenter = new Vector3(0f, transform.position.y, 480f);
                    Vector3 toCenter = bayCenter - transform.position;
                    float desiredRoll = 0f;
                    if (toCenter.magnitude > 650f)
                    {
                        float signedAng = Vector3.SignedAngle(
                            new Vector3(transform.forward.x, 0f, transform.forward.z),
                            new Vector3(toCenter.x, 0f, toCenter.z),
                            Vector3.up);
                        desiredRoll = Mathf.Clamp(-signedAng * 0.65f, -22f, 22f);
                    }
                    float rollCorr = Mathf.DeltaAngle(eul.z, desiredRoll) * 2.5f * Time.deltaTime;
                    transform.Rotate(Vector3.right, pitchCorr, Space.Self);
                    transform.Rotate(Vector3.forward, rollCorr, Space.Self);
                    if (transform.position.y > 10f)
                        _speed = Mathf.Lerp(_speed, 22f, 2.5f * Time.deltaTime);
                }
                fireGuns = fireMissile = switchTarget = flare = followHeld = false;
            }
            if (!WeaponsAllowed)
            {
                fireGuns = false;
                fireMissile = false;
            }

            FollowTargetHeld = followHeld;

            // Wing damage directly affects roll authority and induces asymmetric roll drift
            float left = _plane.LeftWingRatio;
            float right = _plane.RightWingRatio;
            float wingHealth = Mathf.Clamp((left + right) * 0.5f, 0.35f, 1f);
            float asymmetryDrift = (right - left) * 28f;

            float baseMax = _isHeavyCargo ? 68f : maxSpeed;
            float baseCruise = _isHeavyCargo ? 46f : cruiseSpeed;
            float onRunwayNow = (_isHeavyCargo && Mathf.Abs(transform.position.x) < 22f && transform.position.z < -30f && transform.position.z > -480f && transform.position.y < 10f) ? 1f : 0f;
            float baseMin = _isHeavyCargo ? (onRunwayNow > 0.5f ? 0f : 26f) : minSpeed;
            float basePitch = _isHeavyCargo ? 26f : pitchSpeed;
            float baseRoll = _isHeavyCargo ? 48f : rollSpeed;
            float baseYaw = _isHeavyCargo ? 18f : yawFromRoll;
            float baseRudder = _isHeavyCargo ? 14f : rudderYawSpeed;

            float effectiveMax = Mathf.Lerp(baseCruise, baseMax, _plane.EngineRatio);
            _speed = Mathf.Clamp(_speed + throttleIn * (_isHeavyCargo ? 18f : 36f) * Time.deltaTime, baseMin, effectiveMax);

            // Crisp fighter response without twitchiness
            _smoothPitch = Mathf.Lerp(_smoothPitch, pitchIn, 12f * Time.deltaTime);
            _smoothRoll = Mathf.Lerp(_smoothRoll, rollIn, 12f * Time.deltaTime);
            _smoothYaw = Mathf.Lerp(_smoothYaw, yawIn, 12f * Time.deltaTime);

            // Pitch, Roll, Rudder Yaw (Ace Combat Q/E or LB/RB), and banked Yaw
            float pitchDelta = _smoothPitch * basePitch * wingHealth * Time.deltaTime;
            float rollDelta = (-_smoothRoll * baseRoll * wingHealth + asymmetryDrift) * Time.deltaTime;
            float rudderDelta = _smoothYaw * baseRudder * Time.deltaTime;

            transform.Rotate(Vector3.right, pitchDelta, Space.Self);
            transform.Rotate(Vector3.forward, rollDelta, Space.Self);
            transform.Rotate(Vector3.up, rudderDelta, Space.Self);

            if (_isHeavyCargo)
            {
                // Weighty but responsive cargo envelope (+/-60 roll, +/-35 pitch)
                Vector3 eul = transform.eulerAngles;
                float pAng = Mathf.DeltaAngle(0f, eul.x);
                float rAng = Mathf.DeltaAngle(0f, eul.z);
                if (Mathf.Abs(rollIn) < 0.05f) rAng = Mathf.Lerp(rAng, 0f, 0.6f * Time.deltaTime);
                pAng = Mathf.Clamp(pAng, -35f, 35f);
                rAng = Mathf.Clamp(rAng, -60f, 60f);
                transform.rotation = Quaternion.Euler(pAng, eul.y, rAng);
            }

            float bankAmount = -Mathf.Sin(transform.eulerAngles.z * Mathf.Deg2Rad);
            transform.Rotate(Vector3.up, bankAmount * baseYaw * Time.deltaTime, Space.World);

            // Move forward & clamp floor (runway deck at 4.2m for scaled C-130 wheels, else 16m sea floor)
            transform.position += transform.forward * (_speed * Time.deltaTime);
            float floorY = (_isHeavyCargo && Mathf.Abs(transform.position.x) < 22f && transform.position.z < -30f && transform.position.z > -480f) ? 4.2f : 16f;
            if (transform.position.y < floorY)
            {
                Vector3 p = transform.position;
                p.y = floorY;
                transform.position = p;
                Vector3 e = transform.eulerAngles;
                float pAng = Mathf.DeltaAngle(0f, e.x);
                if (pAng > 0f) transform.rotation = Quaternion.Euler(0f, e.y, e.z);
            }

            // Soft AO map boundary: gently turn aircraft back inside Valmora Bay if player drifts past 1.85km
            Vector3 aoCenter = new Vector3(0f, transform.position.y, 480f);
            Vector3 fromCenter = transform.position - aoCenter;
            fromCenter.y = 0f;
            if (fromCenter.magnitude > 1850f)
            {
                Vector3 backDir = (-fromCenter).normalized;
                Quaternion backRot = Quaternion.LookRotation(backDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, backRot, 1.8f * Time.deltaTime);
                if (ControlAllowed && _collisionCooldown <= 0f)
                {
                    _collisionCooldown = 2.0f;
                    DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Edge of airspace! Turning back toward Valmora Bay.", 2.6f);
                }
            }

            // Accurate multi-point aircraft collision check (center fuselage + left/right wingtips!)
            // Matches the actual scaled-up C-130 (22m span) & Fighter (14m span) so wing/nose crashes ALWAYS register!
            if (ControlAllowed && _speed > 18f && _collisionCooldown <= 0f)
            {
                float span = _isHeavyCargo ? 9.5f : 5.2f;
                float hitRad = _isHeavyCargo ? 2.4f : 1.7f;
                Vector3[] checkPts =
                {
                    transform.position,
                    transform.position + transform.forward * (_isHeavyCargo ? 6.5f : 4.0f),
                    transform.position - transform.right * span,
                    transform.position + transform.right * span
                };

                Collider hitCol = null;
                Vector3 hitPoint = transform.position;
                foreach (var pt in checkPts)
                {
                    Collider[] hits = Physics.OverlapSphere(pt, hitRad);
                    foreach (var h in hits)
                    {
                        if (h.GetComponent<VoxelTarget>() != null) continue;
                        if (h.GetComponent<CruiserBomb>() != null) continue;
                        if (h.name.Contains("Terrain") || h.name.Contains("Island")) continue;
                        if (h.transform.position.y < 4.5f && transform.position.y < 10f) continue;

                        Vector3 cp = h.ClosestPoint(pt);
                        // Verify real physical proximity to avoid phantom BoxCollider edge clips
                        if (Vector3.Distance(cp, pt) <= hitRad + 0.35f)
                        {
                            hitCol = h;
                            hitPoint = cp;
                            break;
                        }
                    }
                    if (hitCol != null) break;
                }

                if (hitCol != null)
                {
                    _collisionCooldown = 1.4f;
                    _plane.DamageAtWorldPoint(hitPoint, 3);
                    Vector3 pushOut = (transform.position - hitPoint).normalized;
                    if (pushOut.sqrMagnitude < 0.01f) pushOut = Vector3.up;
                    Vector3 safeDir = (pushOut + Vector3.up * 0.85f).normalized;
                    transform.position += safeDir * 12f;
                    transform.rotation = Quaternion.LookRotation(Vector3.Slerp(transform.forward, safeDir, 0.45f), Vector3.up);
                    DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Hull scrape! Pull up, watch the structures!", 2.5f);
                }
            }

            if (fireGuns) TryFireGuns();
            if (fireMissile) TryFireMissile();
            if (flare) TryDeployFlare();
            if (switchTarget && GameLoopManager.Instance != null)
            {
                CycleTarget(GameLoopManager.Instance.Targets);
            }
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

            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
                ActiveInput = InputDeviceType.Touch;

            pitch = Mathf.Clamp(pitch, -1f, 1f);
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
                if (rs.sqrMagnitude > 0.04f)
                {
                    looking = true;
                    ActiveInput = InputDeviceType.Gamepad;
                    angles = new Vector2(rs.x * 135f, -rs.y * 50f);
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
            FreeLookAngles = looking ? angles : Vector2.Lerp(FreeLookAngles, Vector2.zero, 8f * Time.deltaTime);
        }

        private void TryFireGuns()
        {
            if (_gunTimer > 0f) return;
            _gunTimer = gunCooldown;

            Vector3 muzzle = transform.position + transform.forward * 3.5f;
            if (Physics.SphereCast(muzzle, 2.0f, transform.forward, out RaycastHit hit, 280f))
            {
                var target = hit.collider.GetComponent<VoxelTarget>();
                if (target != null) target.TakeDamage(10f);
            }

            // Tracer visual
            var tracer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tracer.transform.position = muzzle + transform.forward * 6f;
            tracer.transform.rotation = transform.rotation;
            tracer.transform.localScale = new Vector3(0.18f, 0.18f, 8f);
            Destroy(tracer.GetComponent<Collider>());
            var mr = tracer.GetComponent<MeshRenderer>();
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            mr.sharedMaterial = new Material(unlit) { color = Palette.TargetAccent };
            var rb = tracer.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearVelocity = transform.forward * 240f;
            Destroy(tracer, 0.7f);
        }

        private void TryFireMissile()
        {
            if (_missileTimer > 0f) return;
            if (CurrentTarget == null || !CurrentTarget.IsAlive) return;

            _missileTimer = missileCooldown;
            var missile = new GameObject("PlayerMissile");
            missile.transform.position = transform.position + transform.forward * 3.5f - transform.up * 0.8f;
            missile.transform.rotation = transform.rotation;

            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var bodyMat = new Material(flat); bodyMat.SetColor("_BaseColor", Palette.HudText);
            var tipMat = new Material(flat); tipMat.SetColor("_BaseColor", Palette.LatticeCore); tipMat.SetColor("_EmissionColor", Palette.LatticeCore * 2.2f);
            var engMat = new Material(flat); engMat.SetColor("_BaseColor", Palette.TargetAccent); engMat.SetColor("_EmissionColor", Palette.TargetAccent * 3.0f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(missile.transform, false);
            body.transform.localScale = new Vector3(0.55f, 0.55f, 2.8f);
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var warhead = GameObject.CreatePrimitive(PrimitiveType.Cube);
            warhead.transform.SetParent(missile.transform, false);
            warhead.transform.localPosition = new Vector3(0f, 0f, 1.6f);
            warhead.transform.localScale = new Vector3(0.5f, 0.5f, 0.8f);
            Destroy(warhead.GetComponent<Collider>());
            warhead.GetComponent<MeshRenderer>().sharedMaterial = tipMat;

            var thruster = GameObject.CreatePrimitive(PrimitiveType.Cube);
            thruster.transform.SetParent(missile.transform, false);
            thruster.transform.localPosition = new Vector3(0f, 0f, -1.6f);
            thruster.transform.localScale = new Vector3(0.45f, 0.45f, 0.6f);
            Destroy(thruster.GetComponent<Collider>());
            thruster.GetComponent<MeshRenderer>().sharedMaterial = engMat;

            // Bright visible exhaust trail
            var tr = missile.AddComponent<TrailRenderer>();
            tr.time = 0.7f;
            tr.startWidth = 0.55f;
            tr.endWidth = 0.05f;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            tr.sharedMaterial = new Material(unlit) { color = Palette.TargetAccent };
            tr.startColor = new Color(Palette.TargetAccent.r, Palette.TargetAccent.g, Palette.TargetAccent.b, 0.9f);
            tr.endColor = new Color(Palette.PatchMismatched.r, Palette.PatchMismatched.g, Palette.PatchMismatched.b, 0f);

            var homing = missile.AddComponent<HomingMissile>();
            homing.Target = CurrentTarget;
        }

        private void TryDeployFlare()
        {
            if (_flareTimer > 0f) return;
            _flareTimer = flareCooldown;
            IsLockedOnByEnemy = false;
            OnFlareDeployed?.Invoke();

            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Shader trailShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var coreMat = new Material(flat);
            coreMat.SetColor("_BaseColor", Palette.Hex("#FFF9DC"));
            coreMat.SetColor("_EmissionColor", Palette.Hex("#FFD982") * 3.8f);
            var smokeMat = new Material(trailShader);

            if (_isHeavyCargo)
            {
                // Iconic C-130 "Angel Wing" Countermeasure Flare Pattern (matching reference photos!):
                // Sweeping symmetrical left & right glowing arcs + dense vertical belly cascade with thick white smoke!
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = 0; i < 12; i++)
                    {
                        float frac = i / 11f;
                        Vector3 ejectDir = (
                            transform.right * (side * Mathf.Lerp(0.45f, 1.35f, frac)) +
                            transform.up * Mathf.Lerp(0.18f, -0.55f, frac) -
                            transform.forward * Mathf.Lerp(0.35f, 0.95f, frac)
                        ).normalized;
                        Vector3 spawnPos = transform.position + transform.right * (side * 1.4f) - transform.forward * 2.2f - transform.up * 0.4f;
                        SpawnSmokeFlare(spawnPos, ejectDir * Mathf.Lerp(26f, 44f, frac) + transform.forward * (_speed * 0.42f), coreMat, smokeMat, 0.42f, 2.8f, 0.85f);
                    }
                }
                // Central vertical belly cascade forming the Angel's glowing tail column!
                for (int b = 0; b < 10; b++)
                {
                    float spreadX = UnityEngine.Random.Range(-0.18f, 0.18f);
                    Vector3 ejectDir = (transform.right * spreadX - transform.up * 1.0f - transform.forward * UnityEngine.Random.Range(0.25f, 0.55f)).normalized;
                    Vector3 spawnPos = transform.position - transform.forward * 2.4f - transform.up * 1.1f;
                    SpawnSmokeFlare(spawnPos, ejectDir * UnityEngine.Random.Range(22f, 34f) + transform.forward * (_speed * 0.45f), coreMat, smokeMat, 0.46f, 2.6f, 0.95f);
                }
            }
            else
            {
                // Crisp defensive 10-flare fan for Patchwork Fighter
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float frac = i / 4f;
                        Vector3 ejectDir = (transform.right * (side * Mathf.Lerp(0.5f, 1.1f, frac)) - transform.up * 0.45f - transform.forward * 0.6f).normalized;
                        SpawnSmokeFlare(transform.position - transform.forward * 2f, ejectDir * 24f + transform.forward * (_speed * 0.35f), coreMat, smokeMat, 0.36f, 2.1f, 0.65f);
                    }
                }
            }
        }

        private void SpawnSmokeFlare(Vector3 pos, Vector3 velocity, Material coreMat, Material smokeMat, float size, float trailTime, float trailWidth)
        {
            var fl = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fl.name = "AngelWingFlare";
            fl.transform.position = pos;
            fl.transform.localScale = Vector3.one * size;
            Destroy(fl.GetComponent<Collider>());
            fl.GetComponent<MeshRenderer>().sharedMaterial = coreMat;

            var tr = fl.AddComponent<TrailRenderer>();
            tr.time = trailTime;
            tr.startWidth = trailWidth;
            tr.endWidth = trailWidth * 1.85f;
            tr.sharedMaterial = smokeMat;
            tr.startColor = new Color(1.0f, 0.94f, 0.78f, 0.85f);
            tr.endColor = new Color(0.75f, 0.80f, 0.88f, 0.0f);

            var rb = fl.AddComponent<Rigidbody>();
            rb.useGravity = true;
            rb.linearDamping = 1.15f;
            rb.linearVelocity = velocity;
            Destroy(fl, trailTime + 1.2f);
        }
    }

    public class HomingMissile : MonoBehaviour
    {
        public VoxelTarget Target;
        public float Speed = 135f;
        private float _life = 4.5f;

        private void Update()
        {
            _life -= Time.deltaTime;
            if (_life <= 0f) { Destroy(gameObject); return; }

            if (Target != null && Target.IsAlive)
            {
                Vector3 toTarget = (Target.transform.position - transform.position).normalized;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toTarget), 190f * Time.deltaTime);
                if ((Target.transform.position - transform.position).sqrMagnitude < 36f)
                {
                    Target.TakeDamage(45f);
                    Destroy(gameObject);
                    return;
                }
            }
            transform.position += transform.forward * (Speed * Time.deltaTime);
        }
    }
}
