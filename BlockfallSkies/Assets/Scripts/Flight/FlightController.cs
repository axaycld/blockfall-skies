using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlockfallSkies
{
    /// <summary>
    /// Arcade-sim flight controller supporting Keyboard, Gamepad, and Touch input.
    /// Wing voxel loss on VoxelPlane introduces asymmetric roll drift and reduced turn authority.
    /// </summary>
    [RequireComponent(typeof(VoxelPlane))]
    public class FlightController : MonoBehaviour
    {
        [Header("Flight Tuning")]
        public float minSpeed = 28f;
        public float cruiseSpeed = 52f;
        public float maxSpeed = 95f;
        public float pitchSpeed = 68f;
        public float rollSpeed = 125f;
        public float yawFromRoll = 26f;

        [Header("Weapons")]
        public float gunCooldown = 0.11f;
        public float missileCooldown = 2.2f;
        public float flareCooldown = 6f;

        private VoxelPlane _plane;
        private float _speed;
        private float _gunTimer;
        private float _missileTimer;
        private float _flareTimer;

        // Touch overrides
        private Vector2 _touchStick;
        private float _touchThrottleDelta;
        private bool _touchFire;

        public VoxelTarget CurrentTarget { get; private set; }
        public float Speed => _speed;
        public float Altitude => transform.position.y;
        public bool IsLockedOnByEnemy { get; set; }
        public float FlareCooldownRemaining => Mathf.Max(0f, _flareTimer);
        public float MissileCooldownRemaining => Mathf.Max(0f, _missileTimer);
        public bool FollowTargetHeld { get; private set; }
        public bool ControlAllowed { get; private set; } = true;
        public bool WeaponsAllowed { get; private set; } = true;
        private bool _isHeavyCargo;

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

            ReadFlightInput(out float pitchIn, out float rollIn, out float throttleIn,
                out bool fireGuns, out bool fireMissile, out bool switchTarget, out bool flare, out bool followHeld);

            if (!ControlAllowed)
            {
                pitchIn = rollIn = throttleIn = 0f;
                fireGuns = fireMissile = switchTarget = flare = followHeld = false;
                // Gentle level cruise during cutscenes
                Vector3 eul = transform.eulerAngles;
                float targetPitch = Mathf.DeltaAngle(eul.x, 0f) * 2f * Time.deltaTime;
                float targetRoll = Mathf.DeltaAngle(eul.z, 0f) * 2f * Time.deltaTime;
                transform.Rotate(Vector3.right, targetPitch, Space.Self);
                transform.Rotate(Vector3.forward, targetRoll, Space.Self);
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

            float baseMax = _isHeavyCargo ? 52f : maxSpeed;
            float baseCruise = _isHeavyCargo ? 36f : cruiseSpeed;
            float baseMin = _isHeavyCargo ? 0f : minSpeed;
            float basePitch = _isHeavyCargo ? 28f : pitchSpeed;
            float baseRoll = _isHeavyCargo ? 55f : rollSpeed;
            float baseYaw = _isHeavyCargo ? 20f : yawFromRoll;

            float effectiveMax = Mathf.Lerp(baseCruise, baseMax, _plane.EngineRatio);
            _speed = Mathf.Clamp(_speed + throttleIn * (_isHeavyCargo ? 18f : 36f) * Time.deltaTime, baseMin, effectiveMax);

            // Pitch, Roll, and banked Yaw
            float pitchDelta = pitchIn * basePitch * wingHealth * Time.deltaTime;
            float rollDelta = (-rollIn * baseRoll * wingHealth + asymmetryDrift) * Time.deltaTime;

            transform.Rotate(Vector3.right, pitchDelta, Space.Self);
            transform.Rotate(Vector3.forward, rollDelta, Space.Self);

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

            // Move forward & clamp floor (runway deck at 6.2m when slow, else 12m sea floor)
            transform.position += transform.forward * (_speed * Time.deltaTime);
            float floorY = (_isHeavyCargo && Mathf.Abs(transform.position.x) < 16f && transform.position.z < -40f) ? 6.2f : 12f;
            if (transform.position.y < floorY)
            {
                Vector3 p = transform.position;
                p.y = floorY;
                transform.position = p;
                Vector3 e = transform.eulerAngles;
                float pAng = Mathf.DeltaAngle(0f, e.x);
                if (pAng > 0f) transform.rotation = Quaternion.Euler(0f, e.y, e.z);
            }

            if (fireGuns) TryFireGuns();
            if (fireMissile) TryFireMissile();
            if (flare) TryDeployFlare();
            if (switchTarget && GameLoopManager.Instance != null)
            {
                CycleTarget(GameLoopManager.Instance.Targets);
            }
        }

        private void ReadFlightInput(out float pitch, out float roll, out float throttle,
            out bool fireGuns, out bool fireMissile, out bool switchTarget, out bool flare, out bool followHeld)
        {
            pitch = _touchStick.y;
            roll = _touchStick.x;
            throttle = _touchThrottleDelta;
            fireGuns = _touchFire;
            fireMissile = false;
            switchTarget = false;
            flare = false;
            followHeld = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed) pitch += 1f;
                if (kb.sKey.isPressed) pitch -= 1f;
                if (kb.aKey.isPressed) roll -= 1f;
                if (kb.dKey.isPressed) roll += 1f;
                if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) throttle += 1f;
                if (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) throttle -= 1f;
                if (kb.spaceKey.isPressed) fireGuns = true;
                if (kb.fKey.wasPressedThisFrame) fireMissile = true;
                if (kb.tabKey.wasPressedThisFrame) switchTarget = true;
                if (kb.eKey.wasPressedThisFrame) flare = true;
                if (kb.tabKey.isPressed) followHeld = true;
            }

            var gp = Gamepad.current;
            if (gp != null)
            {
                Vector2 ls = gp.leftStick.ReadValue();
                if (ls.sqrMagnitude > 0.02f)
                {
                    roll += ls.x;
                    pitch += ls.y;
                }
                throttle += gp.rightTrigger.ReadValue() - gp.leftTrigger.ReadValue();
                if (gp.buttonSouth.isPressed) fireGuns = true;
                if (gp.buttonEast.wasPressedThisFrame) fireMissile = true;
                if (gp.buttonNorth.wasPressedThisFrame) switchTarget = true;
                if (gp.buttonWest.wasPressedThisFrame) flare = true;
                if (gp.buttonNorth.isPressed) followHeld = true;
            }

            pitch = Mathf.Clamp(pitch, -1f, 1f);
            roll = Mathf.Clamp(roll, -1f, 1f);
            throttle = Mathf.Clamp(throttle, -1f, 1f);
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
            var missile = GameObject.CreatePrimitive(PrimitiveType.Cube);
            missile.transform.position = transform.position + transform.forward * 3f - transform.up * 0.6f;
            missile.transform.rotation = transform.rotation;
            missile.transform.localScale = new Vector3(0.35f, 0.35f, 1.8f);
            Destroy(missile.GetComponent<Collider>());
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            missile.GetComponent<MeshRenderer>().sharedMaterial = new Material(unlit) { color = Palette.LatticeCore };

            var homing = missile.AddComponent<HomingMissile>();
            homing.Target = CurrentTarget;
        }

        private void TryDeployFlare()
        {
            if (_flareTimer > 0f) return;
            _flareTimer = flareCooldown;
            IsLockedOnByEnemy = false;

            for (int i = -1; i <= 1; i += 2)
            {
                var fl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fl.transform.position = transform.position - transform.forward * 2f;
                fl.transform.localScale = Vector3.one * 0.5f;
                Destroy(fl.GetComponent<Collider>());
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                fl.GetComponent<MeshRenderer>().sharedMaterial = new Material(unlit) { color = Palette.KeyLight };
                var rb = fl.AddComponent<Rigidbody>();
                rb.linearVelocity = transform.right * (i * 18f) - transform.up * 8f;
                Destroy(fl, 2.2f);
            }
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
