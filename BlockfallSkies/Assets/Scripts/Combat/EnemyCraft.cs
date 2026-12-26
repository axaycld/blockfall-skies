using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BlockfallSkies
{
    public enum CraftKind { Drone, Helicopter, Bomber, Rebuilder, Balloon, AaTurret, Command, ShipPart, Ace, Mimic, Contact, Node, Lifeboat }

    /// <summary>One enemy: movement, gunnery, damage and, for Lattice craft, scatter-and-rebuild.</summary>
    public class EnemyCraft : MonoBehaviour
    {
        public CraftKind Kind; public string Label; public bool IsSide, JamsRadar, Hostile = true, Armoured, Weaves; public float Cruise = 1f; public bool Hurt => Hp < _maxHp; public float Hp, CoreHp = 30f, RebuildTime = 5.5f, Roam = 700f; public Vector3? Destination; public Vector3 Home;
        public float Radius { get; private set; } = 8f; public Vector3 Velocity { get; private set; } public bool IsAlive { get; private set; } = true; public bool CoreExposed { get; private set; }
        public bool Rebuilds => Kind == CraftKind.Rebuilder; public bool CanLaunch => IsAlive && Hostile && !CoreExposed && Kind is CraftKind.Drone or CraftKind.Helicopter or CraftKind.Command or CraftKind.Rebuilder or CraftKind.Ace or CraftKind.Mimic;
        public static event Action<EnemyCraft, int> OnDestroyed;
        private static int _attackers;
        private class Plate { public Transform T; public Vector3 P, Out; public Quaternion Spin; }
        private readonly List<Plate> _plates = new(); private Transform _rotor, _body; private Quaternion _bodyBase; private float _maxHp, _maxCore, _speed, _turn, _rebuild, _roll, _phase, _burst, _shot, _hurtSmoke; private bool _attacking; private VoxelBody _vox; private string _model; private Vector3 _way, _breakDir; private int _mode;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Reset() { OnDestroyed = null; _attackers = 0; }

        public static EnemyCraft Spawn(CraftKind kind, string label, Vector3 pos, float hp, Transform parent = null)
        {
            var go = new GameObject(label); if (parent != null) go.transform.SetParent(parent, false); if (parent != null) go.transform.localPosition = pos; else go.transform.position = pos;
            var e = go.AddComponent<EnemyCraft>(); e.Kind = kind; e.Label = label; e.Hp = e._maxHp = hp; e.Home = go.transform.position; e.Build(); return e;
        }

        private void Build()
        {
            string model; var livery = Livery.Korrin; float flame = 0f; Vector3[] nozzles = null;
            switch (Kind)
            {
                case CraftKind.Helicopter: model = "Korrin_Helicopter"; Radius = 9f; _speed = 58f; _turn = 45f; break;
                case CraftKind.Bomber: model = "Korrin_Bomber"; Radius = 21f; _speed = 95f; _turn = 12f; break;
                case CraftKind.Rebuilder: model = "Rebuilder"; Radius = 14f; _speed = 125f; _turn = 26f; break;
                case CraftKind.Balloon: model = "Target_Balloon"; Radius = 9f; Hostile = false; break;
                case CraftKind.AaTurret: model = "AA_Turret"; Radius = 8f; break;
                case CraftKind.Command: model = "Korrin_Bomber"; Radius = 21f; _speed = 130f; _turn = 22f; break;
                case CraftKind.ShipPart: model = "AA_Turret"; Radius = 13f; break;
                case CraftKind.Ace: model = "Squadron_Fighter"; Radius = 9f; _speed = 205f; _turn = 60f; flame = .5f; nozzles = new[] { new Vector3(-.74f, 0f, -8.4f), new Vector3(.74f, 0f, -8.4f) }; break;
                case CraftKind.Mimic: case CraftKind.Contact: model = "Squadron_Fighter"; livery = Livery.Valmora; Radius = 9f; _speed = Kind == CraftKind.Contact ? 125f : 175f; _turn = 46f; flame = .42f; nozzles = new[] { new Vector3(-.74f, 0f, -8.4f), new Vector3(.74f, 0f, -8.4f) }; Hostile = Kind == CraftKind.Mimic; break;
                case CraftKind.Lifeboat: model = "Boarding_Pod"; Radius = 9f; _speed = 62f; Hostile = false; break;
                case CraftKind.Node: BuildNode(); return;
                default: model = "Korrin_Drone"; Radius = 8f; _speed = 165f; _turn = 42f; flame = .28f; nozzles = new[] { new Vector3(-.7f, 0f, -2f), new Vector3(.7f, 0f, -2f) }; break;
            }
            _model = model; _body = Models.Spawn(model, transform, livery).transform; _bodyBase = _body.localRotation;
            if (Kind == CraftKind.ShipPart) _body.localScale *= 1.7f;
            if (Kind == CraftKind.Helicopter) { _rotor = Models.Spawn("Korrin_Rotor", _body, Livery.Korrin).transform; _rotor.localPosition = new Vector3(0f, 2.4f, 0f); }
            if (Rebuilds) foreach (Transform t in _body) if (t.name.StartsWith("Plate")) _plates.Add(new Plate { T = t, P = t.localPosition });
            if (nozzles != null) foreach (var n in nozzles) Models.AddFlame(_body, n, flame, 5f, new Color(1f, .4f, .2f));
            if (Kind is CraftKind.Drone or CraftKind.Rebuilder or CraftKind.Command or CraftKind.Mimic or CraftKind.Contact) { float back = Kind is CraftKind.Mimic or CraftKind.Contact ? -9f : Kind == CraftKind.Drone ? -4f : -Radius * .8f; Models.AddTrail(transform, new Vector3(0f, 0f, back), .9f, .7f, 1.5f, new Color(1f, 1f, 1f, .3f), new Color(1f, 1f, 1f, 0f)).transform.SetParent(_body, true); }
            if (Kind == CraftKind.Ace) foreach (float s in new[] { -1f, 1f }) Models.AddTrail(transform, new Vector3(s * 6.2f, 0f, -2.6f), 1.8f, .5f, .9f, new Color(.6f, .95f, 1f, .7f), new Color(.6f, .95f, 1f, 0f), true).transform.SetParent(_body, true);
            _way = Home; _phase = Random.Range(0f, 6f); if (_speed > 0f) transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        }

        /// <summary>A glowing Lattice block in a metal cage. Its size is set by whoever places it.</summary>
        private void BuildNode()
        {
            _model = "Node"; _body = new GameObject("Node").transform; _body.SetParent(transform, false); var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); _glass = Models.AddMesh(_body, "Core", cube, Models.Mat("EmCyan"), Vector3.zero, Vector3.one * 1.15f);
            foreach (float x in new[] { -.7f, .7f }) foreach (float y in new[] { -.7f, .7f }) { Models.AddMesh(_body, "Bar", cube, Models.Mat("Metal", Livery.Korrin), new(x, y, 0f), new(.28f, .28f, 1.7f), true); Models.AddMesh(_body, "Bar", cube, Models.Mat("Paint", Livery.Korrin), new(x, 0f, y), new(.28f, 1.7f, .28f), true); Models.AddMesh(_body, "Bar", cube, Models.Mat("Paint2", Livery.Korrin), new(0f, x, y), new(1.7f, .28f, .28f), true); }
            Hostile = false; Resize(14f);
        }
        private MeshRenderer _glass; public void Resize(float radius) { Radius = radius; _body.localScale = Vector3.one * radius; }

        private void OnDisable() => SetAttacking(false);
        private void SetAttacking(bool on) { if (on == _attacking) return; _attacking = on; _attackers += on ? 1 : -1; }

        private void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return; var gm = GameLoopManager.Instance; if (_rotor != null) _rotor.Rotate(0f, 1500f * dt, 0f);
            if (!IsAlive) { Wreck(dt); return; }
            Transform pt = gm.Player.transform; Vector3 to = pt.position - transform.position; float dist = to.magnitude; bool fight = Hostile && gm.State == LoopState.Playing && gm.Player.ControlAllowed; _phase -= dt; _shot -= dt;
            Vector3 before = transform.position;
            switch (Kind)
            {
                case CraftKind.Node: _body.Rotate(0f, 22f * dt, 0f, Space.Self); _glass.sharedMaterial = Models.Mat(Armoured ? "EmRed" : !Options.Calm && Mathf.Repeat(Time.time, 1.2f) < .5f ? "EmWhite" : "EmCyan"); break;
                case CraftKind.Lifeboat: case CraftKind.Contact:
                    if (Destination.HasValue) { Vector3 d = Destination.Value - transform.position; if (d.sqrMagnitude > 400f) transform.rotation = Quaternion.LookRotation(d); transform.position += transform.forward * (_speed * Cruise * dt); }
                    if (Weaves && dist < 7000f) _body.localRotation = Quaternion.Euler(0f, 0f, 58f * Mathf.Sin(Time.time * 2.5f + Home.x)) * _bodyBase; break;
                case CraftKind.Balloon: transform.position = Home + new Vector3(Mathf.Sin(Time.time * .3f + Home.x) * 6f, Mathf.Sin(Time.time * .45f + Home.z) * 4f, 0f); break;
                case CraftKind.AaTurret: case CraftKind.ShipPart:
                    if (dist < 2600f) { var flat = Vector3.ProjectOnPlane(to, transform.parent != null ? transform.parent.up : Vector3.up); if (flat.sqrMagnitude > 1f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 60f * dt); }
                    if (fight && dist < 1900f) Burst(transform.position + Vector3.up * 5f, 12f, 1.8f, .055f); break;
                case CraftKind.Helicopter: Hover(to, dist, dt); if (fight && dist < 1000f) Burst(transform.position + transform.forward * 8f - Vector3.up, 8f, 2.6f, .042f); break;
                case CraftKind.Bomber:
                    if (Destination.HasValue) { Vector3 d = Destination.Value - transform.position; if (d.sqrMagnitude > 100f) Steer(d, dt); }
                    if (fight && dist < 1100f) Burst(transform.position - transform.forward * 12f + Vector3.up * 4f, 8f, 2.4f, .04f); break;
                default: if (CoreExposed) Steer(transform.forward, dt, .45f); else Dogfight(pt, to, dist, fight, dt); break;
            }
            Velocity = (transform.position - before) / dt;
            if (CoreExposed) Rebuild(dt);
            else if (Hp < _maxHp * .5f && _speed > 0f && (_hurtSmoke -= dt) <= 0f) { _hurtSmoke = .05f; Fx.Smoke(transform.position, Velocity * .2f, 3f, 1.6f, new Color(.16f, .16f, .16f, .6f)); }
        }

        // -- Movement -------------------------------------------------------------------------------
        private void Steer(Vector3 want, float dt, float throttle = 1f)
        {
            Vector3 p = transform.position, ahead = p + transform.forward * 300f; float floor = Mathf.Max(World.Surface(p), World.Surface(ahead)) + 45f; if (p.y < 420f) floor = Mathf.Max(floor, Solids.Top(ahead, 60f) + 40f);
            want.Normalize(); if (p.y > Ceiling) want = (want + Vector3.down * Mathf.Clamp01((p.y - Ceiling) / 300f) * 1.2f).normalized;   // keep the fight near the city
            if (p.y < floor + 60f) want = (want + Vector3.up * Mathf.Clamp01((floor + 60f - p.y) / 70f) * 1.5f).normalized;
            Quaternion q = Quaternion.LookRotation(want); float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, Vector3.up), Vector3.ProjectOnPlane(want, Vector3.up), Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, q, _turn * dt); _roll = Mathf.Lerp(_roll, Mathf.Clamp(-yaw * 2.2f, -72f, 72f) * Mathf.Clamp01(_turn / 40f), 3f * dt); _body.localRotation = Quaternion.Euler(0f, 0f, _roll) * _bodyBase;
            p += transform.forward * (_speed * throttle * dt); p.y = Mathf.Max(p.y, World.Surface(p) + 14f); transform.position = p;
        }

        private void Dogfight(Transform pt, Vector3 to, float dist, bool fight, float dt)
        {
            if (_mode == 1 && (!fight || dist < 230f || _phase <= 0f)) { SetAttacking(false); _mode = 2; _phase = Random.Range(3.5f, 6.5f); _breakDir = (transform.right * (Random.value < .5f ? -1f : 1f) + Vector3.up * Random.Range(-.15f, .45f) + transform.forward * .5f).normalized; }
            else if (_mode == 2 && _phase <= 0f) _mode = 0;
            else if (_mode == 0 && fight && dist < 3600f && _attackers < Options.Attackers && _phase <= 0f) { SetAttacking(true); _mode = 1; _phase = Random.Range(8f, 14f); }
            var pl = GameLoopManager.Instance.Player;
            if (_mode == 1)
            {
                Vector3 aim = Guns.Lead(transform.position, Velocity, pt.position, pl.Velocity) - transform.position; Steer(aim, dt, dist > 1400f ? 1.45f : dist < 450f ? .8f : 1.05f);
                if (dist < 1100f && Vector3.Angle(transform.forward, aim) < 5f) Burst(transform.position + transform.forward * 5f, 12f, 1.5f, .016f);
            }
            else if (_mode == 2) Steer(_breakDir, dt, 1.15f);
            else { if ((_way - transform.position).sqrMagnitude < 90000f) { var c = Random.insideUnitCircle * Roam; _way = Home + new Vector3(c.x, Random.Range(-60f, 110f), c.y); } Steer(_way - transform.position, dt, .85f); if (_phase < -9f) _phase = Random.Range(0f, 5f); }
        }

        private void Hover(Vector3 to, float dist, float dt)
        {
            if ((_way - transform.position).sqrMagnitude < 1600f || _phase <= -14f) { _phase = Random.Range(0f, 4f); var c = Random.insideUnitCircle * Roam; _way = Home + new Vector3(c.x, Random.Range(-15f, 30f), c.y); }
            Vector3 mv = Vector3.ClampMagnitude(_way - transform.position, _speed), p = transform.position + Vector3.Lerp(Velocity, mv, 1.2f * dt) * dt; p.y = Mathf.Max(p.y, World.Surface(p) + 35f); transform.position = p;
            Vector3 face = Vector3.ProjectOnPlane(dist < 1700f ? to : mv, Vector3.up); if (face.sqrMagnitude > 1f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), _turn * dt);
            Vector3 lv = transform.InverseTransformDirection(Velocity); _body.localRotation = Quaternion.Slerp(_body.localRotation, Quaternion.Euler(lv.z * .32f, 0f, -lv.x * .32f) * _bodyBase, 3f * dt);
        }

        public static float Ceiling = 1100f; private static float _nextVolley;

        /// <summary>Fires short bursts at the player with a given cone of error. Gunners that are not dogfighting take turns, so a cluster never opens up all at once.</summary>
        private void Burst(Vector3 muzzle, float rate, float pause, float spread)
        {
            if (_shot > 0f) return; if (_burst <= 0f) { if (Kind is CraftKind.AaTurret or CraftKind.ShipPart or CraftKind.Helicopter or CraftKind.Bomber) { if (Time.time < _nextVolley && _nextVolley - Time.time < 2f) return; _nextVolley = Time.time + 1.3f; } _burst = Random.Range(6, 12); _shot = pause * Random.Range(.6f, 1.4f); return; }
            _burst--; _shot = 1f / rate; var pl = GameLoopManager.Instance.Player; Vector3 d = (Guns.Lead(muzzle, Vector3.zero, pl.transform.position, pl.Velocity) - muzzle).normalized;
            Guns.Fire(muzzle, (d + Random.insideUnitSphere * (spread * Options.EnemySpread)).normalized * Guns.Muzzle, .4f, true, true, 2f); if (_burst % 3 == 0) Sfx.At(Sfx.Clip.Gun, muzzle, .4f, .8f);
        }

        // -- Damage ---------------------------------------------------------------------------------
        public void TakeDamage(float dmg, bool byPlayer = false, Vector3? at = null)
        {
            if (!IsAlive) return; if (Armoured) { Fx.Sparks(at ?? transform.position, 6, 30f); if (byPlayer) Sfx.Ui(Sfx.Clip.Hit, .15f, 1.8f); return; }
            if (Kind == CraftKind.Ace && dmg > 30f && Random.value < .5f) { for (int i = 0; i < 6; i++) Fx.Flares(transform.position, Velocity * .6f + Random.onUnitSphere * 40f); return; }
            if (Kind == CraftKind.Contact && !Weaves) Reveal();      // a copy drops the act once it is hit
            Chip(at ?? transform.position, dmg); if (byPlayer) GameLoopManager.Instance.NotifyHit(false);
            if (CoreExposed) { CoreHp -= dmg; if (CoreHp <= 0f) Kill(byPlayer); return; }
            Hp -= dmg; if (Hp > 0f) return; if (!Rebuilds) { Kill(byPlayer); return; }
            CoreExposed = true; _rebuild = 0f; if (_maxCore <= 0f) _maxCore = CoreHp; CoreHp = _maxCore; SetAttacking(false); _mode = 0; _phase = 4f; Fx.Explosion(transform.position, 9f, Velocity);
            foreach (var p in _plates) { p.Out = Random.onUnitSphere * Random.Range(16f, 34f); p.Spin = Random.rotation; }
        }

        /// <summary>Knocks voxels off where the hit landed.</summary>
        private void Chip(Vector3 at, float dmg)
        {
            if (Kind == CraftKind.Balloon) return; if (Kind == CraftKind.Node) { Fx.Blocks(at, 5, Mathf.Clamp(Radius * .05f, .6f, 3f), Vector3.zero, new Color(.35f, .75f, 1f), 24f); return; } _vox ??= new VoxelBody(_body.gameObject, _model); float r = Mathf.Clamp(Radius * .055f * Mathf.Sqrt(dmg), .5f, 4.5f); Vector3 p = _vox.Punch(at, r); Fx.Blocks(p, dmg > 20f ? 22 : 5, Mathf.Clamp(r * .5f, .3f, 1.4f), Velocity * .75f, Random.value < .3f ? new Color(.45f, .1f, .08f) : new Color(.2f, .21f, .24f), 16f);
        }

        private void Rebuild(float dt)
        {
            _rebuild += dt; float t = Mathf.Clamp01(_rebuild / RebuildTime), w = t < .18f ? Mathf.Sin(t / .18f * Mathf.PI * .5f) : 1f - Mathf.SmoothStep(0f, 1f, (t - .18f) / .82f);
            foreach (var p in _plates) { p.T.localPosition = p.P + p.Out * w; p.T.localRotation = Quaternion.Slerp(Quaternion.identity, p.Spin, w); }
            if (Random.value < 12f * dt) Fx.Glow(transform.position + Random.insideUnitSphere * 3f, 14f, .15f, new Color(1f, .3f, .2f));
            if (t >= 1f) { CoreExposed = false; Hp = _maxHp; _vox?.Heal(1f); Fx.Glow(transform.position, 70f, .4f, new Color(.4f, .8f, 1f)); }
        }

        /// <summary>A copy stops pretending and starts to fight from wherever it is. The delay lets a formation peel apart one by one.</summary>
        public void Reveal(float delay = 0f) { Kind = CraftKind.Mimic; Hostile = true; IsSide = false; _speed = 175f; _mode = 0; _phase = delay; _way = transform.position + transform.forward * 900f + Random.insideUnitSphere * 500f; }

        /// <summary>Leaves the fight without being shot down (a bomber that reached its target).</summary>
        public void Withdraw() { if (!IsAlive) return; IsAlive = false; SetAttacking(false); gameObject.SetActive(false); }

        private float _fall;
        private void Kill(bool byPlayer)
        {
            IsAlive = false; SetAttacking(false); Fx.Explosion(transform.position, Radius * 1.1f, Velocity); if (Rebuilds || Kind is CraftKind.Node or CraftKind.Mimic) Fx.Energy(transform.position, Radius * 1.2f, Velocity); if (byPlayer) GameLoopManager.Instance.NotifyHit(true);
            Fx.Blocks(transform.position, 40, Mathf.Clamp(Radius * .11f, .5f, 2f), Velocity * .6f, new Color(.2f, .21f, .24f), 34f);
            if (_speed > 0f && !Rebuilds) { _vox ??= new VoxelBody(_body.gameObject, _model); float w = Radius * (Kind == CraftKind.Helicopter ? .16f : .2f); _vox.Shed(-w, 999f, -999f, Velocity); _vox.Shed(-999f, w, -999f, Velocity); _vox.Cut(-w, w, -999f); }
            _fall = _speed > 0f && !Rebuilds ? 3.2f : 0f; OnDestroyed?.Invoke(this, Rebuilds ? 12 : !Hostile && Kind != CraftKind.Node && Kind != CraftKind.Balloon ? 0 : IsSide ? 10 : Kind == CraftKind.Balloon ? 2 : 5); if (_fall <= 0f) gameObject.SetActive(false);
        }

        private void Wreck(float dt)
        {
            _fall -= dt; Velocity += Vector3.down * 16f * dt; transform.position += Velocity * dt; transform.Rotate(20f * dt, 10f * dt, 170f * dt); if (Kind == CraftKind.Balloon) { gameObject.SetActive(false); return; }
            Fx.Smoke(transform.position, Velocity * .15f, Radius * .8f, 2.6f, new Color(.08f, .08f, .08f, .8f)); if (Random.value < 30f * dt) Fx.Fire(transform.position, Velocity * .5f, Radius * .6f, .4f);
            bool ground = transform.position.y < World.Surface(transform.position) + 3f; if (!ground && _fall > 0f && !Solids.Hit(transform.position, 4f, out _)) return;
            if (ground && World.Height(transform.position.x, transform.position.z) < 0f) Fx.Splash(transform.position, 16f); else { Fx.Explosion(transform.position, Radius * 1.3f); Destruction.Blast(transform.position, Radius * 1.3f, Kind == CraftKind.Bomber ? 80f : 30f); if (ground) Fx.Burning(transform.position, 6f, 14f); } gameObject.SetActive(false);
        }
    }
}
