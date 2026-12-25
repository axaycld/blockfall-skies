using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Mission 1: Night Freight. Unarmed freighter: takeoff, ten-gate corridor, the citadel falls, evade the
    /// siege cruiser under the radar ceiling, survive a three-stage drone chase, rescue.
    /// </summary>
    public class Mission1NightFreight : MissionBase
    {
        private static readonly Vector3[] RingSpots = { new(0, 62, 60), new(125, 98, 260), new(260, 128, 480), new(180, 132, 760), new(-60, 118, 980), new(-340, 116, 880), new(-440, 122, 600), new(-250, 102, 320), new(40, 100, 260), new(160, 115, 520) };
        private readonly List<GameObject> _rings = new(), _pods = new(), _drones = new(), _jets = new(); private GameObject _cruiser; private int _redIndex, _cleared, _stage, _kills; private float _gateSide, _bomb, _stealth, _chase, _fire, _lock; private bool _a, _b, _c, _clip;

        protected override void OnCleanup()
        {
            foreach (var l in new[] { _rings, _pods, _drones, _jets }) { foreach (var g in l) if (g != null) Destroy(g); l.Clear(); } if (_cruiser != null) Destroy(_cruiser); _cruiser = null; foreach (var b in FindObjectsByType<CruiserBomb>()) Destroy(b.gameObject);
        }

        protected override void OnBegin()
        {
            Atmosphere.Instance.Set(TimeOfDay.Dusk); foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetAlert(0f); _cleared = _stage = 0; _stealth = _chase = 0f; _clip = false;
            Pl.SetCargoHandling(true); Gm.PlayerPlane.BuildFreighter(); Pl.ResetFlight(new Vector3(0f, World.RunwayY + 3.1f, World.RunwayZ0 + 150f), Quaternion.identity, 0f); Cam.Intro();
            Seq.SetBeat(0, MissionMode.Cutscene, "VALMORA: THE LATTICE POWERS EVERY HOME BELOW");
            Radio.ClearAndPlay(SpeakerId.Tower, "Freight Two-Six, cleared for night hop to District Four. Valmora tripled grid tariffs, so keep those backup batteries dry.", 5f);
            Radio.Enqueue(SpeakerId.Pip, "Two-Six, your flat is in Block Nine, right? Wait. Why are Korrin gunships massing north of the border?", 4.6f);
        }

        protected override void OnRestore(MissionCheckpoint cp)
        {
            OnCleanup(); Pl.SetCargoHandling(true); Atmosphere.Instance.SetBlackout(1f, true); WorldBuilder.Citadels[_redIndex].GetComponent<Citadel>().SetAlert(1f);
            if (cp.BeatIndex <= 5) { Atmosphere.Instance.SetStorm(false); StartStealth(); SpawnCruiser(); } else { Atmosphere.Instance.SetStorm(true); StartChase(); }
        }

        protected override void Tick()
        {
            float t = Seq.BeatElapsed;
            switch (Seq.BeatIndex)
            {
                case 0:
                    if (t < 9.6f) break; Cam.Chase(); Seq.SetBeat(1, MissionMode.Play, "");
                    Radio.ClearAndPlay(SpeakerId.Tower, "Disregard border noise, Two-Six. Climb away from the strip and enter the ten-gate freight corridor.", 4.2f); break;
                case 1:
                    Seq.SetObjective(Pl.Hint("Takeoff")); if (Pl.AltitudeAboveGround < 45f) break; SpawnRings(); Seq.SetBeat(2, MissionMode.Play, ""); break;
                case 2: Rings(); break;
                case 3: CitadelFalls(t); break;
                case 4:
                    MoveCruiser(); Bombs(.7f); if (t < 5.2f) break; Cam.Chase(); Gm.PlayerPlane.Repair(6f); Checkpoint(5); StartStealth();
                    Radio.ClearAndPlay(SpeakerId.Drenn, "Cruiser Lead, hold fire on housing blocks. We came for the grid, not a slaughter.", 4.2f); break;
                case 5: Stealth(); break;
                case 6:
                    Swarm(130f, false); if (Step == 0 && t >= 3.4f) { Step = 1; Cam.Follow(Ptf, new Vector3(16f, 7f, 48f), _drones[0].transform); Radio.ClearAndPlay(SpeakerId.Pip, "They are locking onto our freighter! Drop low between the towers and use flares to break lock!", 4.2f); }
                    if (t >= 7f) { Gm.PlayerPlane.Repair(8f); Checkpoint(7); StartChase(); } break;
                case 7: Chase(); break;
                case 8: Rescue(t); break;
                case 9:
                    if (t >= 10.6f) Complete("MISSION 1 COMPLETE: NIGHT FREIGHT\nLost: Valmora's grid and 41 alert fighters.\nMystery: a drone core in the wing, pulsing 04-17."); break;
            }
        }

        private void SpawnRings()
        {
            for (int i = 0; i < RingSpots.Length; i++) { var g = new GameObject($"Gate_{i}"); g.transform.position = RingSpots[i] * World.Scale; g.transform.rotation = Quaternion.LookRotation(i == 0 ? RingSpots[1] - RingSpots[0] : i + 1 < RingSpots.Length ? RingSpots[i + 1] - RingSpots[i - 1] : RingSpots[i] - RingSpots[i - 1]); Models.AddMesh(g.transform, "Ring", Models.Ring(58f, 1.3f), Models.Mat("EmRing"), Vector3.zero, Vector3.one); Models.AddMesh(g.transform, "Frame", Models.Ring(62f, .7f), Models.Mat("Metal"), Vector3.zero, Vector3.one); _rings.Add(g); }
        }

        private void Rings()
        {
            string hint = _cleared == 0 ? Pl.Hint("Flight") : _cleared == 1 ? Pl.Hint("Boost") : "Follow the marked gate"; Seq.SetObjective($"{hint}   |   FREIGHT CORRIDOR {_cleared}/10");
            // A gate counts inside 110 m, or when flown past within 240 m, so a near miss never means a long go-around
            Vector3 gate = _rings.Count > 0 ? _rings[0].transform.InverseTransformPoint(Ptf.position) : Vector3.zero; bool past = _gateSide != 0f && Mathf.Sign(gate.z) != _gateSide && gate.magnitude < 240f; _gateSide = Mathf.Sign(gate.z);
            if (_rings.Count > 0 && (gate.magnitude < 110f || past))
            {
                Fx.Glow(_rings[0].transform.position, 150f, .4f, new Color(.4f, .85f, 1f, .5f)); _gateSide = 0f; Destroy(_rings[0]); _rings.RemoveAt(0); _cleared++; Sfx.Ui(Sfx.Clip.Kill, .5f);
                if (_cleared == 1) Radio.ClearAndPlay(SpeakerId.Pip, "Tower, north apron is empty! Who moved Valkyrie Wing? All 41 alert fighters were sent south two hours ago!", 4.5f);
                else if (_cleared == 3) Radio.ClearAndPlay(SpeakerId.Tower, "Dispatch logs carry Commander Varga's seal... and southern scramble bands are completely dead!", 4.4f);
                else if (_cleared == 5) Radio.ClearAndPlay(SpeakerId.Pip, "Two-Six, Korrin's northern towns rationed heat for two winters after our price hike. They are calling this a rescue.", 4.8f);
                else if (_cleared == 7) Radio.ClearAndPlay(SpeakerId.Tower, "Regardless of politics, if those Lattice platforms go offline, three million people in Valmora freeze tonight!", 4.8f);
                else if (_cleared == 9) Radio.ClearAndPlay(SpeakerId.Pip, "Warning! Unidentified strike pods diving straight toward the nearest citadel!", 4f);
            }
            if (_rings.Count > 0) return;
            float best = float.MaxValue; for (int i = 0; i < 6; i++) { float d = Vector3.Distance(Ptf.position, WorldBuilder.Citadels[i].transform.position); if (d < best) { best = d; _redIndex = i; } }
            Vector3 c = WorldBuilder.Citadels[_redIndex].transform.position; for (int i = 0; i < 4; i++) { var p = Models.Spawn("Boarding_Pod", null, Livery.Korrin); p.transform.position = c + new Vector3((i - 1.5f) * 70f, 620f + i * 60f, 60f - i * 45f); p.transform.rotation = Quaternion.LookRotation(c + Vector3.up * 20f - p.transform.position); Models.AddTrail(p.transform, new Vector3(0f, 0f, -11f), 2f, 3f, 8f, new Color(1f, .6f, .4f, .6f), new Color(.4f, .4f, .4f, 0f)); _pods.Add(p); }
            Vector3 away = Vector3.ProjectOnPlane(Ptf.position - c, Vector3.up).normalized; if (away.sqrMagnitude < .1f) away = Vector3.back; Cam.Static(c + away * 620f + Vector3.Cross(Vector3.up, away) * 260f + Vector3.up * 40f, c + Vector3.up * 60f, true); Step = 0; Seq.SetBeat(3, MissionMode.Cutscene, "KORRIN BOARDING PODS ARE SEIZING THE CITADEL");
            Radio.ClearAndPlay(SpeakerId.Drenn, "Korrin Strike Lead to boarding pods: latch the override transponders. Two winters in the dark end tonight.", 4.2f);
        }

        private void CitadelFalls(float t)
        {
            var c = WorldBuilder.Citadels[_redIndex].GetComponent<Citadel>(); foreach (var p in _pods) if (p != null) { p.transform.position += p.transform.forward * (230f * Time.deltaTime); if (p.transform.position.y < c.transform.position.y + 35f) { Fx.Explosion(p.transform.position, 14f); Fx.Burning(p.transform.position, 12f, 30f); Destroy(p); } }
            c.SetAlert(Mathf.Clamp01((t - 2.6f) / 2.5f));
            if (Step == 0 && t >= 4.3f) { Step = 1; Atmosphere.Instance.SetBlackout(1f); Radio.ClearAndPlay(SpeakerId.Tower, "Boarding pods on the citadel! They are hijacking the repair relays! We lost the grid, District Four is dark!", 5f); }
            if (Step == 1 && t >= 5.2f) { Step = 2; Vector3 k = c.transform.position; Cam.Static(new Vector3(k.x - 900f, 420f, k.z - 1500f), new Vector3(k.x, 260f, k.z), true); }
            if (t < 9.5f) return; Step = 0; SpawnCruiser(); Cam.Frame(_cruiser.transform, 105f, 48f, -8f); _bomb = .1f; Seq.SetBeat(4, MissionMode.Cutscene, "KORRIN SIEGE CRUISER OVERHEAD"); Radio.ClearAndPlay(SpeakerId.Varga, "Unidentified Valmoran freighter, get out of that bomb corridor! Korrin siege cruiser overhead!", 4.5f);
        }

        private void SpawnCruiser() { if (_cruiser != null) Destroy(_cruiser); _cruiser = Models.Spawn("Siege_Cruiser", null, Livery.Korrin); _cruiser.name = "KorrinSiegeCruiser"; _cruiser.transform.position = Ptf.position + Ptf.forward * 620f + Vector3.up * 420f; _cruiser.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Ptf.forward, Vector3.up)); _bomb = 2f; }

        private void MoveCruiser()
        {
            if (_cruiser == null) return; float dt = Time.deltaTime; Vector3 want = Ptf.position + Vector3.ProjectOnPlane(Ptf.forward, Vector3.up).normalized * 260f; want.y = Mathf.Max(520f, Ptf.position.y + 330f);
            _cruiser.transform.position = Vector3.MoveTowards(_cruiser.transform.position, want, Mathf.Clamp(Vector3.Distance(_cruiser.transform.position, want) * .35f, 60f, 210f) * dt); _cruiser.transform.rotation = Quaternion.RotateTowards(_cruiser.transform.rotation, Quaternion.LookRotation(Vector3.ProjectOnPlane(Ptf.forward, Vector3.up)), 9f * dt);
        }

        private void Bombs(float every)
        {
            _bomb -= Time.deltaTime; if (_bomb > 0f || _cruiser == null) return; _bomb = every * Random.Range(.7f, 1.3f); Vector3 from = _cruiser.transform.TransformPoint(Random.Range(-14f, 14f), -20f, Random.Range(-90f, 90f)); float fall = Mathf.Sqrt(2f * Mathf.Max(60f, from.y - Ptf.position.y) / 20f);
            Vector3 at = Ptf.position + Pl.Velocity * fall + new Vector3(Random.Range(-130f, 130f), 0f, Random.Range(-130f, 130f)); var v = (at - from) / fall; v.y = 0f; var b = Models.Spawn("Missile", null, Livery.Korrin); b.transform.localScale *= 2.4f; b.transform.position = from; b.AddComponent<CruiserBomb>().Velocity = v;
        }

        private void StartStealth() { _stealth = 0f; _a = _b = false; Seq.SetBeat(5, MissionMode.Play, ""); }

        private void Stealth()
        {
            MoveCruiser(); Bombs(.55f); _stealth += Time.deltaTime; Seq.SetObjective($"Evade the siege cruiser   |   STAY BELOW {World.RadarCeiling:0} m");
            if (!_a && _stealth >= 45f) { _a = true; Radio.ClearAndPlay(SpeakerId.Pip, "Tell that to Ninth Street! Thermal fires are spreading across District Four, keep weaving, Two-Six!", 4.4f); }
            if (!_b && _stealth >= 95f) { _b = true; Radio.ClearAndPlay(SpeakerId.Varga, "Hold out a little longer, freighter. I am scrambling every flyable wreck we have left!", 4.4f); }
            bool high = Pl.Altitude > World.RadarCeiling && _stealth > 16f; Gm.RadarDetectionPct = Mathf.Clamp(Gm.RadarDetectionPct + (high ? 18f : -30f) * Time.deltaTime, 0f, 100f);
            if (Gm.RadarDetectionPct >= 100f) { Gm.RadarDetectionPct = 0f; Vector3 p = Ptf.position + Ptf.right * (Random.value < .5f ? -12f : 12f); Fx.Explosion(p, 9f); Gm.PlayerPlane.DamageAtWorldPoint(p, 2.5f); Radio.ClearAndPlay(SpeakerId.Pip, $"Radar lock! Flak on your wing! Stay under {World.RadarCeiling:0} meters!", 3.6f); }
            if (_stealth < 140f) return; Gm.RadarDetectionPct = 0f; if (_cruiser != null) Destroy(_cruiser); AddDrones(4); Step = 0; Atmosphere.Instance.SetStorm(true); Cam.Follow(_drones[0].transform, new Vector3(16f, 6f, -26f), Ptf); Seq.SetBeat(6, MissionMode.Cutscene, "KORRIN HUNTER SWARM INBOUND"); Radio.ClearAndPlay(SpeakerId.Varga, "Four Korrin hunter drones dropping in on your six! Watch their red visors!", 4.4f);
        }

        private void AddDrones(int n) { for (int i = 0; i < n; i++) { var d = Models.Spawn("Korrin_Drone", null, Livery.Korrin); d.transform.position = Ptf.position - Ptf.forward * (300f + i * 30f) + Ptf.right * (i - n / 2f) * 45f + Vector3.up * 90f; d.transform.rotation = Ptf.rotation; Models.AddFlame(d.transform, new Vector3(0f, 0f, -2f), .4f, 5f, new Color(1f, .4f, .2f)); Models.AddTrail(d.transform, new Vector3(0f, 0f, -4f), .8f, .7f, 2f, new Color(1f, 1f, 1f, .2f), new Color(1f, 1f, 1f, 0f)); _drones.Add(d); } }

        private void StartChase() { if (_drones.Count == 0) AddDrones(4); Cam.Chase(); _chase = 0f; _stage = 1; _clip = _c = false; _fire = 3f; _lock = 17f; Seq.SetBeat(7, MissionMode.Play, ""); }

        private void Chase()
        {
            float dt = Time.deltaTime; _chase += dt; Seq.SetObjective($"Survive until help arrives   |   {Pl.Hint("Flare")} = FLARES");
            if (_stage == 1 && _chase >= 52f) { _stage = 2; Gm.PlayerPlane.Repair(3f); AddDrones(2); Radio.ClearAndPlay(SpeakerId.Pip, "Two more hunters dropping in! Wait, look at that bank angle between the towers. Who taught this pilot?", 4.4f); }
            if (!_clip && _chase >= 86f) { _clip = true; Gm.PlayerPlane.DamageAtWorldPoint(Ptf.position + Ptf.right * 14f, 2f); Radio.ClearAndPlay(SpeakerId.Anvil, "Right wing clipped! Whoever is flying that box, hold together, interceptors are launching from Highway Nine!", 4.4f); }
            if (_stage == 2 && _chase >= 112f) { _stage = 3; Gm.PlayerPlane.Repair(3f); AddDrones(2); Radio.ClearAndPlay(SpeakerId.Varga, "Eight drones closing to knife range! Stay below the rooftops, Patchwork Lead is pushing full afterburner!", 4.4f); }
            if (!_c && _chase >= 135f) { _c = true; Radio.ClearAndPlay(SpeakerId.Anvil, "We see your smoke trail over District Four! Hang on, thirty seconds out!", 4f); }
            Swarm(_stage == 3 ? Mathf.Lerp(150f, 95f, (_chase - 112f) / 53f) : 190f, _stage >= 2); _fire -= dt; _lock -= dt;
            if (_fire <= 0f && _drones.Count > 0) { _fire = _stage == 3 ? 1.1f : 1.7f; var d = _drones[Random.Range(0, _drones.Count)].transform; Vector3 aim = Guns.Lead(d.position, Vector3.zero, Ptf.position, Pl.Velocity) - d.position; for (int i = 0; i < 5; i++) Guns.Fire(d.position + d.forward * (6f + i * 9f), (aim.normalized + Random.insideUnitSphere * .05f).normalized * Guns.Muzzle, .09f, true); Sfx.At(Sfx.Clip.Gun, d.position, .6f, .8f); }
            if (_lock <= 0f && _drones.Count > 0) { _lock = Random.Range(17f, 24f); var d = _drones[Random.Range(0, _drones.Count)].transform; Missile.FireAtPlayer(d.position - d.up * 2f, d.forward, Pl.Speed); Radio.Say(SpeakerId.Pip, $"Missile on your tail! Flares ({Pl.Hint("Flare")}) or break hard!", 3f); }
            if (_chase < 165f) return; _kills = 0; Step = 0; Missile.ClearAll(); Cam.Follow(Ptf, new Vector3(13f, 7f, 40f), _drones[0].transform); Seq.SetBeat(8, MissionMode.Cutscene, "DANGER CLOSE: FATAL VOLLEY CHARGING"); Radio.ClearAndPlay(SpeakerId.Pip, "Kite! Eight drones locked onto your tailcone, they are charging a fatal volley!", 4.5f);
        }

        private void Swarm(float back, bool weave)
        {
            float dt = Time.deltaTime; for (int i = 0; i < _drones.Count; i++)
            {
                var d = _drones[i]; if (d == null || !d.activeSelf) continue; float t = Time.time * (weave ? 1.5f : 1f) + i * 1.7f; Vector3 fwd = Vector3.ProjectOnPlane(Ptf.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, fwd);
                Vector3 goal = Ptf.position - fwd * (back + Mathf.Sin(t * .6f) * 26f + i % 3 * 24f) + right * (Mathf.Sin(t) * (weave ? 45f : 28f) + (i - (_drones.Count - 1) * .5f) * 24f) + Vector3.up * (Mathf.Cos(t * .8f) * 14f + 18f); goal.y = Mathf.Max(goal.y, Solids.Top(goal, 14f) + 22f);
                Vector3 old = d.transform.position, p = Vector3.Lerp(old, goal, 1f - Mathf.Exp(-2.2f * dt)) + Pl.Velocity * (dt * .1f); d.transform.position = p; Vector3 v = (p - old) / Mathf.Max(dt, .001f); if (v.sqrMagnitude > 25f) { float lat = Vector3.Dot(v, right); d.transform.rotation = Quaternion.Slerp(d.transform.rotation, Quaternion.LookRotation(Vector3.Slerp(v.normalized, fwd, .5f)) * Quaternion.Euler(0f, 0f, Mathf.Clamp(-lat * 1.1f, -65f, 65f)), 5f * dt); }
            }
        }

        private void Rescue(float t)
        {
            Swarm(85f, true); float dt = Time.deltaTime; foreach (var d in _drones) if (d != null && d.activeSelf && Random.value < 9f * dt) Fx.Glow(d.transform.position + d.transform.forward * 5f, Mathf.Lerp(3f, 9f, t / 5f), .12f, new Color(1f, .2f, .1f));
            if (Step == 0 && t >= 5f)
            {
                Step = 1; for (int i = 0; i < 2; i++) { var j = new GameObject($"PatchworkJet_{i}"); j.transform.position = Ptf.position - Ptf.forward * 1500f + Vector3.up * 420f + Ptf.right * (i == 0 ? -70f : 70f); j.transform.rotation = Ptf.rotation; Wingman.Dress(j.transform); _jets.Add(j); }
                Cam.Follow(_jets[0].transform, new Vector3(16f, 6f, -30f), _drones[0].transform); Radio.ClearAndPlay(SpeakerId.Varga, "Hold your line, Freight Two-Six! Patchwork Lead, cleared hot, burners to the wall!", 4.6f);
            }
            if (Step == 1 && t >= 10.2f) { Step = 2; Radio.ClearAndPlay(SpeakerId.Anvil, "They are breaking and returning fire! Weapons free, splash those hunters!", 4f); }
            var prey = _kills < _drones.Count ? _drones[_kills] : null; for (int i = 0; i < _jets.Count; i++)
            {
                var j = _jets[i].transform; Vector3 goal = prey != null ? prey.transform.position - prey.transform.forward * 130f + prey.transform.right * (i == 0 ? -40f : 40f) + Vector3.up * 22f : Ptf.TransformPoint(i == 0 ? -55f : 55f, 8f, -30f), old = j.position; float d = Vector3.Distance(old, goal); j.position = Vector3.MoveTowards(old, goal, (Pl.Speed + Mathf.Clamp(d * .9f, 0f, 420f)) * dt); Vector3 look = prey != null ? prey.transform.position - j.position : Ptf.forward; j.rotation = Quaternion.Slerp(j.rotation, Quaternion.LookRotation(look), 5f * dt);
                if (prey != null && t > 8.4f && Random.value < 14f * dt) { Guns.Fire(j.position + j.forward * 9f, (look.normalized + Random.insideUnitSphere * .02f) * Guns.Muzzle + Pl.Velocity, 0f, false, true, .5f); if (Random.value < .3f) Sfx.At(Sfx.Clip.Gun, j.position, .5f); }
            }
            int due = Mathf.FloorToInt((t - 9.8f) / 1.25f); while (_kills < due && _kills < _drones.Count) { var d = _drones[_kills++]; Fx.Explosion(d.transform.position, 11f, Pl.Velocity); d.SetActive(false); if (_kills < _drones.Count) Cam.Follow(_jets[_kills % 2].transform, new Vector3(_kills % 2 == 0 ? 15f : -15f, 7f, -30f), _drones[_kills].transform, false); else Cam.Follow(Ptf, new Vector3(34f, 11f, 52f), Ptf); }
            if (t < 21f) return; Seq.SetBeat(9, MissionMode.Cutscene, "DEBRIEF: WHAT WE LOST, AND WHAT COMES NEXT"); Radio.ClearAndPlay(SpeakerId.Varga, "Korrin seized the Lattice overnight. Valmora's grid is dark, and 41 of our alert pilots never made it off the ground.", 5f); Radio.Enqueue(SpeakerId.Varga, "Wait, the drone core lodged in your wing is humming a 04-17 pulse. We are bolting fighter wings onto your cockpit tonight. Tomorrow, you fly.", 5.4f);
        }

        public override void CollectMarkers(List<Marker> m)
        {
            for (int i = 0; i < _rings.Count; i++) m.Add(new Marker(_rings[i].transform.position, Palette.EngineGlow, i == 0 ? "GATE" : "", i == 0)); if (_cruiser != null) m.Add(new Marker(_cruiser.transform.position, Palette.LatticeCore, "SIEGE CRUISER")); foreach (var d in _drones) if (d != null && d.activeSelf) m.Add(new Marker(d.transform.position, Palette.LatticeCore));
        }
    }

    /// <summary>Free-fall bomb from the siege cruiser. Bursts near the player, on buildings, on land or in the sea.</summary>
    public class CruiserBomb : MonoBehaviour
    {
        public Vector3 Velocity;
        private void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return; Velocity += Vector3.down * 20f * dt; transform.position += Velocity * dt; transform.rotation = Quaternion.LookRotation(Velocity); Vector3 p = transform.position; Fx.Glow(p, 6f, .06f, new Color(1f, .3f, .15f)); var gm = GameLoopManager.Instance;
            if (gm.State == LoopState.Playing && gm.Player.ControlAllowed && Vector3.Distance(p, gm.Player.transform.position) < 26f) { gm.PlayerPlane.DamageAtWorldPoint(p, 1.8f); DialogueSystem.Instance.Say(SpeakerId.Pip, "Close blast! Hull took shrapnel from the cruiser bomb!", 2.4f); Fx.Explosion(p, 13f); Destroy(gameObject); }
            else if (Solids.Hit(p, 3f, out var at)) { Fx.Explosion(at, 17f); Fx.Burning(at, 9f, 25f); Destroy(gameObject); }
            else if (p.y <= World.Surface(p) + 1f) { if (World.Height(p.x, p.z) < 0f) Fx.Splash(p, 20f); else { Fx.Explosion(p, 17f); Fx.Burning(p, 8f, 20f); } Destroy(gameObject); }
        }
    }
}
