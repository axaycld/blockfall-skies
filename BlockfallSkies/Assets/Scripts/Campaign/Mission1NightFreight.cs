using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Mission 1: Night Freight. Unarmed freighter: takeoff, five-gate corridor, the citadel falls, evade the
    /// siege cruiser while it levels the district, then fight off a drone swarm by dropping the cargo on it, rescue.
    /// </summary>
    public class Mission1NightFreight : MissionBase
    {
        private static readonly Vector3[] RingSpots = { new(0, 62, 60), new(125, 98, 260), new(260, 128, 480), new(180, 132, 760), new(-60, 118, 980) };
        private const int CrateLoad = 10, SwarmSize = 7;
        private readonly List<GameObject> _rings = new(), _pods = new(), _drones = new(), _jets = new(); private GameObject _cruiser; private int _redIndex, _cleared, _stage, _kills, _crates, _splash; private float _gateSide, _bomb, _stealth, _chase, _fire, _lock, _drop, _gap; private Camera _ramp; private bool _a, _b, _c, _core;

        protected override void OnCleanup()
        {
            foreach (var l in new[] { _rings, _pods, _drones, _jets }) { foreach (var g in l) if (g != null) Destroy(g); l.Clear(); } if (_cruiser != null) Destroy(_cruiser); _cruiser = null; foreach (var b in FindObjectsByType<CruiserBomb>()) Destroy(b.gameObject); foreach (var b in FindObjectsByType<BatteryCrate>()) Destroy(b.gameObject); if (Gm != null && Pl != null) Pl.CargoText = null; RampCam(false);
        }

        protected override void OnBegin()
        {
            Atmosphere.Instance.Set(TimeOfDay.Dusk); foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetAlert(0f); _cleared = _stage = 0; _stealth = _chase = 0f;
            Pl.SetCargoHandling(true); Gm.PlayerPlane.BuildFreighter(); Pl.ResetFlight(new Vector3(0f, World.RunwayY + 3.1f, World.RunwayZ0 + 150f), Quaternion.identity, 0f); Cam.Intro();
            Seq.SetBeat(0, MissionMode.Cutscene, "VALMORA: THE LATTICE POWERS EVERY HOME BELOW");
            Radio.ClearAndPlay(SpeakerId.Tower, "Freight Two-Six, ten heater batteries for District Four. Cleared for takeoff.", 3.4f);
            Radio.Enqueue(SpeakerId.Pip, "Kite, there is a kid on the roof of your building with a handheld again.", 3.3f); Radio.Enqueue(SpeakerId.Noor, "Kite! It's Noor! I can see your lights! Is our heater on your plane?", 3.8f);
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
                    if (t < 10.5f) break; Cam.Chase(); Seq.SetBeat(1, MissionMode.Play, "");
                    Radio.ClearAndPlay(SpeakerId.Tower, "Two-Six, climb out and follow the five marked gates. Ignore the noise from the border.", 4.2f); break;
                case 1:
                    Seq.SetObjective(Pl.Hint("Takeoff")); if (Pl.AltitudeAboveGround < 45f) break; SpawnRings(); Seq.SetBeat(2, MissionMode.Play, ""); break;
                case 2: Rings(); break;
                case 3: CitadelFalls(t); break;
                case 4:
                    MoveCruiser(); Bombs(.7f); if (t < 5.2f) break; Cam.Chase(); Gm.PlayerPlane.Repair(6f); Checkpoint(5); StartStealth();
                    Radio.ClearAndPlay(SpeakerId.Drenn, "Cruiser Lead, hold fire on housing blocks. We came for the grid, not a slaughter.", 4.2f); break;
                case 5: Stealth(); break;
                case 6:
                    Swarm(130f, false); if (Step == 0 && t >= 3.4f) { Step = 1; Cam.Follow(Ptf, new Vector3(16f, 7f, 48f), _drones[0].transform); Radio.ClearAndPlay(SpeakerId.Pip, "Heater batteries! They burn at two thousand degrees! Kite, open the ramp and kick them out!", 4.2f); }
                    if (t >= 7f) { Gm.PlayerPlane.Repair(8f); Checkpoint(7); StartChase(); } break;
                case 7: Chase(); break;
                case 8: Rescue(t); break;
                case 9:
                    if (t >= 13.4f) Complete($"MISSION 1 COMPLETE: NIGHT FREIGHT\nBatteries delivered: {CrateLoad - Gm.CratesLost}/{CrateLoad}.   Buildings lost: {Destruction.Collapsed}.\nMystery: a drone core in the wing, pulsing 04-17."); break;
            }
        }

        private void SpawnRings()
        {
            for (int i = 0; i < RingSpots.Length; i++) { var g = new GameObject($"Gate_{i}"); g.transform.position = RingSpots[i] * World.Scale; g.transform.rotation = Quaternion.LookRotation(i == 0 ? RingSpots[1] - RingSpots[0] : i + 1 < RingSpots.Length ? RingSpots[i + 1] - RingSpots[i - 1] : RingSpots[i] - RingSpots[i - 1]); Models.AddMesh(g.transform, "Ring", Models.Ring(58f, 1.3f), Models.Mat("EmRing"), Vector3.zero, Vector3.one); Models.AddMesh(g.transform, "Frame", Models.Ring(62f, .7f), Models.Mat("Metal"), Vector3.zero, Vector3.one); _rings.Add(g); }
        }

        private void Rings()
        {
            string hint = _cleared == 0 ? Pl.Hint("Flight") : _cleared == 1 ? Pl.Hint("Boost") : "Follow the marked gate"; Seq.SetObjective($"{hint}   |   FREIGHT CORRIDOR {_cleared}/{RingSpots.Length}");
            // A gate counts inside 110 m, or when flown past within 240 m, so a near miss never means a long go-around
            Vector3 gate = _rings.Count > 0 ? _rings[0].transform.InverseTransformPoint(Ptf.position) : Vector3.zero; bool past = _gateSide != 0f && Mathf.Sign(gate.z) != _gateSide && gate.magnitude < 240f; _gateSide = Mathf.Sign(gate.z);
            if (_rings.Count > 0 && (gate.magnitude < 110f || past))
            {
                Fx.Glow(_rings[0].transform.position, 150f, .4f, new Color(.4f, .85f, 1f, .5f)); _gateSide = 0f; Destroy(_rings[0]); _rings.RemoveAt(0); _cleared++; Sfx.Ui(Sfx.Clip.Kill, .5f);
                if (_cleared == 1) Radio.ClearAndPlay(SpeakerId.Pip, "Tower, north apron is empty! Who moved Valkyrie Wing? All 41 alert fighters were sent south two hours ago!", 4.5f);
                else if (_cleared == 2) Radio.ClearAndPlay(SpeakerId.Tower, "The order carries Commander Varga's seal. And now the southern bands are dead. Something is very wrong.", 4.2f);
                else if (_cleared == 3) Radio.ClearAndPlay(SpeakerId.Pip, "Korrin's northern towns sat in the cold for two winters after our price hike. They are calling this a rescue.", 4.4f);
                else if (_cleared == 4) Radio.ClearAndPlay(SpeakerId.Pip, "Contacts, straight up! Strike pods diving on the nearest citadel!", 3.6f);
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

        private void StartStealth() { _stealth = 0f; _a = _b = _c = false; Seq.SetBeat(5, MissionMode.Play, ""); }

        private void Stealth()
        {
            MoveCruiser(); Bombs(.55f); _stealth += Time.deltaTime; Seq.SetObjective($"Evade the siege cruiser   |   STAY BELOW {World.RadarCeiling:0} m");
            if (!_a && _stealth >= 9f) { _a = true; Destruction.Topple(Ptf.position + Ptf.forward * 620f, 420f); Radio.ClearAndPlay(SpeakerId.Noor, "Kite? The big tower on Ninth just fell down. The whole thing.", 4.2f); Radio.Enqueue(SpeakerId.Pip, "Drenn said no housing blocks! Tell that to Ninth Street!", 3.4f); }
            if (!_b && _stealth >= 27f) { _b = true; Destruction.Topple(Ptf.position + Ptf.forward * 560f - Ptf.right * 120f, 420f); Radio.ClearAndPlay(SpeakerId.Pip, "Another one coming down ahead of you! Go around the dust!", 3.6f); }
            if (!_c && _stealth >= 42f) { _c = true; Radio.ClearAndPlay(SpeakerId.Varga, "Freighter, this is Varga. That order has my name on it, and I will answer for it. Tonight, stay alive. I am launching every wreck that flies.", 5f); }
            bool high = Pl.Altitude > World.RadarCeiling && _stealth > 16f; Gm.RadarDetectionPct = Mathf.Clamp(Gm.RadarDetectionPct + (high ? 18f : -30f) * Time.deltaTime, 0f, 100f);
            if (Gm.RadarDetectionPct >= 100f) { Gm.RadarDetectionPct = 0f; Vector3 p = Ptf.position + Ptf.right * (Random.value < .5f ? -12f : 12f); Fx.Explosion(p, 9f); Gm.PlayerPlane.DamageAtWorldPoint(p, 2.5f); Radio.ClearAndPlay(SpeakerId.Pip, $"Radar lock! Flak on your wing! Stay under {World.RadarCeiling:0} meters!", 3.6f); }
            if (_stealth < 60f) return; Gm.RadarDetectionPct = 0f; if (_cruiser != null) Destroy(_cruiser); AddDrones(3); Step = 0; Atmosphere.Instance.SetStorm(true); Cam.Follow(_drones[0].transform, new Vector3(16f, 6f, -26f), Ptf); Seq.SetBeat(6, MissionMode.Cutscene, "KORRIN HUNTER SWARM INBOUND"); Radio.ClearAndPlay(SpeakerId.Varga, "Hunter drones dropping in behind you! Freighter, what are you carrying?", 3.6f);
        }

        private void AddDrones(int n) { for (int i = 0; i < n; i++) { var d = Models.Spawn("Korrin_Drone", null, Livery.Korrin); d.transform.position = Ptf.position - Ptf.forward * (300f + i * 30f) + Ptf.right * (i - n / 2f) * 45f + Vector3.up * 90f; d.transform.rotation = Ptf.rotation; Models.AddFlame(d.transform, new Vector3(0f, 0f, -2f), .4f, 5f, new Color(1f, .4f, .2f)); Models.AddTrail(d.transform, new Vector3(0f, 0f, -4f), .8f, .7f, 2f, new Color(1f, 1f, 1f, .2f), new Color(1f, 1f, 1f, 0f)); _drones.Add(d); } }

        private void StartChase() { if (_drones.Count == 0) AddDrones(3); Cam.Chase(); _chase = _drop = _gap = 0f; RampCam(true); _stage = 1; _splash = 0; _crates = CrateLoad; _a = _b = _core = false; _fire = 5f; _lock = 24f; Seq.SetBeat(7, MissionMode.Play, ""); }

        /// <summary>The freighter's only weapon is its cargo: batteries kicked off the ramp burst among the drones.</summary>
        private void Chase()
        {
            float dt = Time.deltaTime; _chase += dt; _drop -= dt; string key = Pl.ActiveInput switch { InputDeviceType.Gamepad => "A", InputDeviceType.Touch => "GUNS", _ => "SPACE" };
            Pl.CargoText = _crates > 0 ? $"BATTERIES  {_crates}" : "HOLD EMPTY"; Seq.SetObjective(_crates > 0 ? $"{key} = DROP A BATTERY ON THE DRONES   |   {_splash}/{SwarmSize} DOWN" : "Hold empty! Use flares and stay alive until help arrives");
            if (Pl.FireHeld && _drop <= 0f && _crates > 0 && _drones.Exists(d => d != null && Vector3.Distance(d.transform.position, Ptf.position) < 280f)) { _drop = 1.4f; _crates--; BatteryCrate.Drop(Ptf, Pl.Velocity, _drones, OnSplash); Sfx.Ui(Sfx.Clip.Click, .8f, .6f); if (!_a) { _a = true; Radio.ClearAndPlay(SpeakerId.Pip, "Battery away! That is one flat with no heat tonight. Make it count.", 3.6f); } }
            _drones.RemoveAll(d => d == null);
            if (_drones.Count == 0) _gap += dt; if (_stage < 3 && (_gap > 5f || _chase >= _stage * 28f)) { _stage++; _gap = 0f; AddDrones(2); Gm.PlayerPlane.Repair(3f); Radio.ClearAndPlay(SpeakerId.Pip, _stage == 2 ? "Two more hunters! They are learning, they are spreading out!" : "Last two! Finish them, Kite!", 3.2f); }
            if (!_b && _crates <= 5) { _b = true; Radio.Enqueue(SpeakerId.Noor, "Kite, there are lights falling from your plane. Are those ours?", 4f); }
            // Flares blind the swarm for a few seconds: it scatters and holds fire
            bool blind = Pl.FlareCooldownRemaining > 2.5f; Swarm(_stage == 3 ? 130f : 160f, _stage >= 2, blind ? 3f : 1f); if (!blind) { _fire -= dt; _lock -= dt; }
            if (_fire <= 0f && _drones.Count > 0) { _fire = 2.2f; var d = _drones[Random.Range(0, _drones.Count)].transform; Vector3 aim = Guns.Lead(d.position, Vector3.zero, Ptf.position, Pl.Velocity) - d.position; for (int i = 0; i < 4; i++) Guns.Fire(d.position + d.forward * (6f + i * 9f), (aim.normalized + Random.insideUnitSphere * .06f).normalized * Guns.Muzzle, .13f, true); Sfx.At(Sfx.Clip.Gun, d.position, .6f, .8f); }
            if (_lock <= 0f && _drones.Count > 0) { _lock = Random.Range(24f, 30f); var d = _drones[Random.Range(0, _drones.Count)].transform; Missile.FireAtPlayer(d.position - d.up * 2f, d.forward, Pl.Speed); Radio.Say(SpeakerId.Pip, $"Missile on your tail! Flares ({Pl.Hint("Flare")}) or break hard!", 3f); }
            if (_chase < 85f && (_splash < SwarmSize || _gap < 4f)) return; RampCam(false);
            Gm.CratesLost = CrateLoad - _crates; Pl.CargoText = null; AddDrones(Mathf.Max(0, 4 - _drones.Count)); _kills = 0; Step = 0; Missile.ClearAll(); Cam.Follow(Ptf, new Vector3(13f, 7f, 40f), _drones[0].transform); Seq.SetBeat(8, MissionMode.Cutscene, "DANGER CLOSE: A SECOND SWARM"); Radio.ClearAndPlay(SpeakerId.Pip, "No, no, no. A whole second swarm, right on your tail! Kite, get out of there!", 4.5f);
        }

        /// <summary>Small rear view from the cargo ramp, so the player can see the drones and where each battery lands.</summary>
        private void RampCam(bool on)
        {
            if (!on) { if (_ramp != null) Destroy(_ramp.gameObject); _ramp = null; return; } if (_ramp != null) return;
            _ramp = new GameObject("RampCam").AddComponent<Camera>(); _ramp.transform.SetParent(Ptf, false); _ramp.transform.localPosition = new Vector3(0f, 1f, -19f); _ramp.transform.localRotation = Quaternion.Euler(-3f, 180f, 0f);
            _ramp.rect = new Rect(.705f, .64f, .275f, .275f); _ramp.fieldOfView = 42f; _ramp.nearClipPlane = 1f; _ramp.farClipPlane = 1800f; _ramp.depth = Cam.Cam.depth + 1f; _ramp.allowMSAA = false; UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(_ramp).renderShadows = false;
        }

        private void OnSplash()
        {
            _splash++; Gm.NotifyHit(true); if (_core || _splash < 3) return;
            _core = true; Vector3 p = Ptf.TransformPoint(14f, 0f, 0f); Fx.Sparks(p, 20, 24f, Pl.Velocity); Gm.PlayerPlane.DamageAtWorldPoint(p, 1f); Radio.ClearAndPlay(SpeakerId.Pip, "A piece of that drone is stuck in your wing! And Kite... it is still blinking. Zero four, one seven. Over and over.", 5f);
        }

        private void Swarm(float back, bool weave, float spread = 1f)
        {
            float dt = Time.deltaTime; for (int i = 0; i < _drones.Count; i++)
            {
                var d = _drones[i]; if (d == null || !d.activeSelf) continue; float t = Time.time * (weave ? 1.5f : 1f) + i * 1.7f; Vector3 fwd = Vector3.ProjectOnPlane(Ptf.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, fwd);
                Vector3 goal = Ptf.position - fwd * (back + Mathf.Sin(t * .6f) * 26f + i % 3 * 24f) + right * ((Mathf.Sin(t) * (weave ? 45f : 28f) + (i - (_drones.Count - 1) * .5f) * 24f) * spread) + Vector3.up * (Mathf.Cos(t * .8f) * 14f + 18f); goal.y = Mathf.Max(goal.y, Solids.Top(goal, 14f) + 22f);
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
            if (t < 17.5f) return; Seq.SetBeat(9, MissionMode.Cutscene, "DEBRIEF: WHAT WE LOST, AND WHAT COMES NEXT"); Radio.ClearAndPlay(SpeakerId.Varga, "Korrin seized the Lattice overnight. Valmora's grid is dark, and 41 of our alert pilots never made it off the ground.", 5f); Radio.Enqueue(SpeakerId.Noor, Gm.CratesLost > 0 ? $"Kite? {Gm.CratesLost} flats are cold. But everybody is alive. Come home, okay?" : "Kite? All ten heaters came! Everybody is warm! Come home, okay?", 4f); Radio.Enqueue(SpeakerId.Varga, "That core in your wing is humming 04-17. We bolt fighter wings on tonight. Tomorrow, you shoot back.", 4.4f);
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
            else if (Solids.Hit(p, 3f, out var at)) { Fx.Explosion(at, 17f); Destruction.Blast(at, 24f, 60f); Destroy(gameObject); }
            else if (p.y <= World.Surface(p) + 1f) { if (World.Height(p.x, p.z) < 0f) Fx.Splash(p, 20f); else { Fx.Explosion(p, 17f); Fx.Burning(p, 8f, 20f); } Destroy(gameObject); }
        }
    }

    /// <summary>A heater battery kicked off the freighter's ramp. It drifts toward the nearest drone and bursts beside it.</summary>
    public class BatteryCrate : MonoBehaviour
    {
        private const float Reach = 50f; private Vector3 _v; private float _life = 3.4f; private List<GameObject> _prey; private System.Action _onKill;

        public static void Drop(Transform from, Vector3 velocity, List<GameObject> prey, System.Action onKill)
        {
            var g = new GameObject("BatteryCrate"); g.transform.SetPositionAndRotation(from.TransformPoint(0f, -2f, -16f), from.rotation); Models.AddMesh(g.transform, "Case", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), Models.Mat("Metal"), Vector3.zero, new Vector3(2.6f, 2.2f, 3.2f)); Models.AddMesh(g.transform, "Cell", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), Models.Mat("EmRing"), Vector3.zero, new Vector3(2.8f, .8f, 3.4f));
            var c = g.AddComponent<BatteryCrate>(); c._v = velocity - from.forward * 75f; c._prey = prey; c._onKill = onKill;
        }

        private void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return; _life -= dt; Vector3 p = transform.position; GameObject near = null; float best = 600f; foreach (var d in _prey) if (d != null) { float k = Vector3.Distance(d.transform.position, p); if (k < best) { best = k; near = d; } }
            if (near != null) p = Vector3.MoveTowards(p, near.transform.position, 60f * dt); else _v += Vector3.down * 12f * dt; p += _v * dt; transform.position = p; transform.Rotate(220f * dt, 90f * dt, 0f); Fx.Glow(p, 9f, .08f, new Color(1f, .55f, .15f));
            if (best > 18f && _life > 0f && p.y > World.Surface(p) && !Solids.Hit(p, 2f, out _)) return;
            Vector3 v = GameLoopManager.Instance.Player.Velocity; Fx.Explosion(p, 15f, v * .6f); Fx.Blocks(p, 26, 1.2f, v * .6f, new Color(1f, .5f, .15f), 45f); Destruction.Blast(p, 14f, 30f);
            if (near != null && best < Reach) { var d = near; _prey.Remove(d); Fx.Explosion(d.transform.position, 9f, v); Fx.Blocks(d.transform.position, 34, 1f, v * .8f, new Color(.2f, .21f, .24f), 30f); Destroy(d); _onKill(); }
            Destroy(gameObject);
        }
    }
}
