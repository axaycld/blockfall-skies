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
        private readonly List<GameObject> _rings = new(), _pods = new(), _drones = new(), _jets = new(); private GameObject _cruiser; private int _redIndex, _cleared, _stage, _kills, _crates, _splash; private float _gateSide, _bomb, _stealth, _chase, _fire, _lock, _drop, _gap; private Camera _ramp; private GameObject _noor; private bool _a, _b, _c, _core, _asked, _rocked;

        protected override void OnCleanup()
        {
            foreach (var l in new[] { _rings, _pods, _drones, _jets }) { foreach (var g in l) if (g != null) Destroy(g); l.Clear(); } if (_cruiser != null) Destroy(_cruiser); _cruiser = null; foreach (var b in FindObjectsByType<CruiserBomb>()) Destroy(b.gameObject); foreach (var b in FindObjectsByType<BatteryCrate>()) Destroy(b.gameObject); if (Gm != null && Pl != null) Pl.CargoText = null; RampCam(false);
        }

        protected override void OnBegin()
        {
            Atmosphere.Instance.Set(TimeOfDay.Dusk); foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetAlert(0f); _cleared = _stage = 0; _stealth = _chase = 0f;
            Pl.SetCargoHandling(true); Gm.PlayerPlane.BuildFreighter(); Pl.ResetFlight(new Vector3(0f, World.RunwayY + 3.1f, World.RunwayZ0 + 150f), Quaternion.identity, 0f); Cam.Move(new Vector3(-1500f, 90f, 250f), new Vector3(-950f, 330f, 420f), new Vector3(100f, 120f, 1900f), new Vector3(300f, 330f, 2300f), 4.6f, 58f, 48f, Wipe.Black, 1.1f);
            Seq.SetBeat(0, MissionMode.Cutscene, "VALMORA: THE LATTICE POWERS EVERY HOME BELOW"); Score.Play(Mood.Home); _asked = _rocked = false;
            Radio.ClearAndPlay(SpeakerId.Tower, "Freight Two-Six, ten heater batteries for District Four. Cleared for takeoff.", 3.4f);
            Radio.Enqueue(SpeakerId.Pip, "Kite, that kid is on the roof of your building again. She waits up for you every night, you know.", 3.3f); Radio.Enqueue(SpeakerId.Noor, "Kite! It's Noor! I can see your lights! Grandma's hands are cold. Is our heater on your plane?", 3.8f);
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
                    if (Step == 0 && t >= 3.6f && Radio.Talking(SpeakerId.Pip)) { Step = 1; NoorOnRoof(new Vector3(9f, 2.2f, 10f), new Vector3(3.6f, 1.9f, 7f), 7f, .9f); }
                    if (Step == 1 && Radio.Talking(SpeakerId.Noor) && Radio.LineTime > 1.6f) { Step = 2; Cam.Orbit(Ptf, new Vector3(35f, 44f, 3f), new Vector3(172f, 52f, 9f), 4.4f, 46f, 56f); }
                    if (t < 11f || (Radio.HasActiveLine && t < 20f)) break; Step = 0; Cam.Chase(); Seq.SetBeat(1, MissionMode.Play, "");
                    Radio.ClearAndPlay(SpeakerId.Tower, "Two-Six, climb out and follow the five marked gates. Ignore the noise from the border.", 4.2f); break;
                case 1:
                    Seq.SetObjective(Pl.Hint("Takeoff")); if (Pl.AltitudeAboveGround < 45f) break; SpawnRings(); Seq.SetBeat(2, MissionMode.Play, ""); break;
                case 2: Rings(); break;
                case 3: CitadelFalls(t); break;
                case 4:
                    MoveCruiser(); Bombs(.7f); if (t < 6.4f) break; Cam.Chase(); Gm.PlayerPlane.Repair(6f); Checkpoint(5); StartStealth();
                    Radio.ClearAndPlay(SpeakerId.Drenn, "Cruiser Lead, hold fire on housing blocks. We came for the grid, not a slaughter.", 4.2f); break;
                case 5: Stealth(); break;
                case 6:
                    Swarm(130f, false); if (Step == 0 && t >= 3.4f) { Step = 1; Cam.Ride(Ptf, new Vector3(26f, 4f, 62f), new Vector3(12f, 7f, 44f), _drones[0].transform, 4f); Radio.ClearAndPlay(SpeakerId.Pip, "Heater batteries! They burn at two thousand degrees! Kite, open the ramp and kick them out!", 4.2f); }
                    if (t >= 7f) { Gm.PlayerPlane.Repair(8f); Checkpoint(7); StartChase(); } break;
                case 7: Chase(); break;
                case 8: Rescue(t); break;
                case 9:
                    if (Step == 0 && t >= 4.8f && Radio.Talking(SpeakerId.Noor)) { Step = 1; NoorOnRoof(new Vector3(-3.5f, 1.8f, 5.5f), new Vector3(-7f, 4.5f, 12f), 4.6f, 1.4f); }
                    if (Step == 1 && !Radio.Talking(SpeakerId.Noor)) { Step = 2; Cam.Orbit(Ptf, new Vector3(60f, 40f, 7f), new Vector3(118f, 30f, 5f), 7f, 46f, 36f, Wipe.Dissolve, 1.2f); }
                    if (t >= 13.4f && (!Radio.HasActiveLine || t > 28f)) Complete($"MISSION 1 COMPLETE: NIGHT FREIGHT\nBatteries delivered: {CrateLoad - Gm.CratesLost}/{CrateLoad}.   Buildings lost: {Destruction.Collapsed}.\nMystery: a drone core in the wing, pulsing 04-17."); break;
            }
        }

        /// <summary>Noor on the roof of Block Nine with her handheld and torch, seen over the shoulder. Offsets are (right, up, behind).</summary>
        private void NoorOnRoof(Vector3 from, Vector3 to, float length, float wipe)
        {
            if (_noor == null)
            {
                Vector3 roof = Roof(); _noor = new GameObject("Noor"); _noor.transform.SetPositionAndRotation(roof, Quaternion.Euler(0f, 180f, 0f)); Props.Add(_noor); var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                void Part(string hex, Vector3 p, Vector3 s) { var m = new Material(Models.Mat("Concrete")); m.SetColor("_BaseColor", Palette.Hex(hex)); m.SetFloat("_Panel", 0f); m.SetFloat("_Wear", 0f); Models.AddMesh(_noor.transform, "Part", cube, m, p, s, true); }
                Part("#2C3A55", new(-.11f, .3f, 0f), new(.16f, .6f, .18f)); Part("#2C3A55", new(.11f, .3f, 0f), new(.16f, .6f, .18f)); Part("#D9A32B", new(0f, .84f, 0f), new(.46f, .52f, .28f)); Part("#D9A32B", new(-.3f, .86f, .04f), new(.13f, .46f, .16f)); Part("#D9A32B", new(.29f, 1.0f, .16f), new(.13f, .16f, .44f)); Part("#8A5A3C", new(0f, 1.27f, 0f), new(.34f, .34f, .32f)); Part("#1C1614", new(0f, 1.38f, -.05f), new(.38f, .2f, .36f)); Part("#1C1614", new(0f, 1.18f, -.17f), new(.36f, .34f, .08f)); Part("#20262A", new(-.24f, 1.2f, .12f), new(.09f, .2f, .07f)); Part("#B0413A", new(0f, 1.08f, 0f), new(.38f, .1f, .34f));
                var l = new GameObject("Torch").AddComponent<Light>(); l.transform.SetParent(_noor.transform, false); l.transform.localPosition = new Vector3(.29f, 1.05f, .45f); l.transform.localRotation = Quaternion.Euler(-6f, 0f, 0f); l.type = LightType.Spot; l.spotAngle = 40f; l.range = 60f; l.intensity = 900f; l.color = new Color(1f, .9f, .7f); var fill = new GameObject("RoofLamp").AddComponent<Light>(); fill.transform.SetParent(_noor.transform, false); fill.transform.localPosition = new Vector3(2.4f, 3.2f, -2.2f); fill.type = LightType.Point; fill.range = 14f; fill.intensity = 40f; fill.color = new Color(1f, .75f, .45f);
            }
            var n = _noor.transform; Vector3 At(Vector3 o) => n.TransformPoint(o.x, o.y, -o.z); Vector3 aim = n.TransformPoint(0f, 1.15f, 0f), far = n.TransformPoint(0f, 3f, 60f); Cam.Move(At(from), At(to), Vector3.Lerp(aim, far, .06f), Vector3.Lerp(aim, far, .12f), length, 50f, 42f, Wipe.Dissolve, wipe);
        }

        /// <summary>The flat roof of Block Nine, where Noor listens in.</summary>
        public static Vector3 Roof()
        {
            // The highest flat roof near the waterfront, so nothing blocks the view across the bay
            Vector3 roof = new(260f, 40f, 1000f); float best = 0f; for (int x = -500; x <= 700; x += 8) for (int z = 760; z <= 1200; z += 8) { float h = Solids.Top(new Vector3(x, 0f, z), .5f); if (h < 24f || h > 70f) continue; bool wide = true; foreach (var o in new[] { new Vector3(7f, 0f, 0f), new Vector3(-7f, 0f, 0f), new Vector3(0f, 0f, 13f), new Vector3(0f, 0f, 3f) }) wide &= Mathf.Abs(Solids.Top(new Vector3(x, 0f, z) + o, .3f) - h) < .1f; float score = h - (z - 760f) * .06f; if (wide && Solids.Top(new Vector3(x, 0f, z - 90f), 55f) < h - 4f && score > best) { best = score; roof = new Vector3(x, h, z); } }
            return roof;
        }

        private void SpawnRings()
        {
            for (int i = 0; i < RingSpots.Length; i++) { var g = new GameObject($"Gate_{i}"); g.transform.position = RingSpots[i] * World.Scale; g.transform.rotation = Quaternion.LookRotation(i == 0 ? RingSpots[1] - RingSpots[0] : i + 1 < RingSpots.Length ? RingSpots[i + 1] - RingSpots[i - 1] : RingSpots[i] - RingSpots[i - 1]); Models.AddMesh(g.transform, "Ring", Models.Ring(58f, 1.3f), Models.Mat("EmRing"), Vector3.zero, Vector3.one); Models.AddMesh(g.transform, "Frame", Models.Ring(62f, .7f), Models.Mat("Metal"), Vector3.zero, Vector3.one); _rings.Add(g); }
        }

        private void Rings()
        {
            Score.Play(Mood.Home); if (!_asked && _cleared == 2) { _asked = true; Radio.ClearAndPlay(SpeakerId.Noor, "Kite, you never say anything on the radio. So rock your wings if you can hear me!", 4.6f); } if (_asked && !_rocked && Pl.RockedWings) { _rocked = true; Fx.Glow(Ptf.position, 60f, .5f, new Color(1f, .8f, .45f, .5f)); Sfx.Ui(Sfx.Clip.Kill, .5f); Radio.ClearAndPlay(SpeakerId.Noor, "I SAW IT! You did it! That's our signal now, okay? That's how I'll always know it's you.", 4.8f); }
            string hint = _asked && !_rocked ? $"ROCK YOUR WINGS for Noor ({(Pl.ActiveInput == InputDeviceType.Gamepad ? "stick left, then right" : "A, then D")})" : _cleared == 0 ? Pl.Hint("Flight") : _cleared == 1 ? Pl.Hint("Boost") : "Follow the marked gate"; Seq.SetObjective($"{hint}   |   FREIGHT CORRIDOR {_cleared}/{RingSpots.Length}");
            // A gate counts inside 110 m, or when flown past within 240 m, so a near miss never means a long go-around
            Vector3 gate = _rings.Count > 0 ? _rings[0].transform.InverseTransformPoint(Ptf.position) : Vector3.zero; bool past = _gateSide != 0f && Mathf.Sign(gate.z) != _gateSide && gate.magnitude < 240f; _gateSide = Mathf.Sign(gate.z);
            if (_rings.Count > 0 && (gate.magnitude < 110f || past))
            {
                Fx.Glow(_rings[0].transform.position, 150f, .4f, new Color(.4f, .85f, 1f, .5f)); _gateSide = 0f; Destroy(_rings[0]); _rings.RemoveAt(0); _cleared++; Sfx.Ui(Sfx.Clip.Kill, .5f);
                if (_cleared == 1) Radio.ClearAndPlay(SpeakerId.Pip, "Tower, north apron is empty! Who moved Valkyrie Wing? All 41 alert fighters were sent south two hours ago!", 4.5f);
                else if (_cleared == 2 && _asked) Radio.ClearAndPlay(SpeakerId.Tower, "The order carries Commander Varga's seal. And now the southern bands are dead. Something is very wrong.", 4.2f);
                else if (_cleared == 3) Radio.ClearAndPlay(SpeakerId.Pip, "Korrin's northern towns sat in the cold for two winters after our price hike. They are calling this a rescue. Tower? ...Tower, is that ours?", 4.4f);
                else if (_cleared == 4) Radio.ClearAndPlay(SpeakerId.Pip, "Contacts, straight up! Strike pods diving on the nearest citadel!", 3.6f);
            }
            if (_rings.Count > 0) return;
            float best = float.MaxValue; for (int i = 0; i < 6; i++) { float d = Vector3.Distance(Ptf.position, WorldBuilder.Citadels[i].transform.position); if (d < best) { best = d; _redIndex = i; } }
            Vector3 c = WorldBuilder.Citadels[_redIndex].transform.position; for (int i = 0; i < 4; i++) { var p = Models.Spawn("Boarding_Pod", null, Livery.Korrin); p.transform.position = c + new Vector3((i - 1.5f) * 70f, 620f + i * 60f, 60f - i * 45f); p.transform.rotation = Quaternion.LookRotation(c + Vector3.up * 20f - p.transform.position); Models.AddTrail(p.transform, new Vector3(0f, 0f, -11f), 2f, 3f, 8f, new Color(1f, .6f, .4f, .6f), new Color(.4f, .4f, .4f, 0f)); _pods.Add(p); }
            Vector3 away = Vector3.ProjectOnPlane(Ptf.position - c, Vector3.up).normalized; if (away.sqrMagnitude < .1f) away = Vector3.back; Vector3 side = Vector3.Cross(Vector3.up, away); Cam.Move(c + away * 800f + side * 380f - Vector3.up * 20f, c + away * 560f + side * 190f + Vector3.up * 90f, c + Vector3.up * 330f, c + Vector3.up * 40f, 5.6f, 58f, 46f, Wipe.Black); Step = 0; Seq.SetBeat(3, MissionMode.Cutscene, "KORRIN BOARDING PODS ARE SEIZING THE CITADEL");
            Radio.ClearAndPlay(SpeakerId.Drenn, "Korrin Strike Lead to boarding pods: latch the override transponders. Two winters in the dark end tonight.", 4.2f);
        }

        private void CitadelFalls(float t)
        {
            var c = WorldBuilder.Citadels[_redIndex].GetComponent<Citadel>(); foreach (var p in _pods) if (p != null) { p.transform.position += p.transform.forward * (230f * Time.deltaTime); if (p.transform.position.y < c.transform.position.y + 35f) { Fx.Explosion(p.transform.position, 14f); Fx.Burning(p.transform.position, 12f, 30f); Destroy(p); } }
            c.SetAlert(Mathf.Clamp01((t - 2.6f) / 2.5f));
            if (Step == 0 && t >= 4.3f) { Step = 1; Atmosphere.Instance.SetBlackout(1f); Radio.ClearAndPlay(SpeakerId.Tower, "Boarding pods on the citadel! They are hijacking the repair relays! We lost the grid, District Four is dark!", 5f); }
            if (Step == 1 && t >= 5.2f) { Step = 2; Vector3 k = c.transform.position; Cam.Move(new Vector3(k.x - 1050f, 330f, k.z - 1350f), new Vector3(k.x - 560f, 430f, k.z - 1500f), new Vector3(k.x - 100f, 220f, k.z), new Vector3(k.x, 280f, k.z), 6.4f, 50f, 56f); }
            if (t < 9.5f || (Radio.HasActiveLine && t < 14f)) return; Step = 0; SpawnCruiser(); Cam.Frame(_cruiser.transform, new Vector3(70f, -6f, 140f), new Vector3(38f, -9f, 96f), 6.6f); _bomb = .1f; Seq.SetBeat(4, MissionMode.Cutscene, "KORRIN SIEGE CRUISER OVERHEAD"); Radio.ClearAndPlay(SpeakerId.Varga, "Unidentified Valmoran freighter, get out of that bomb corridor! Korrin siege cruiser overhead!", 4.5f);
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
            if (!_b && _stealth >= 27f) { _b = true; Destruction.Topple(Ptf.position + Ptf.forward * 560f - Ptf.right * 120f, 420f); Radio.ClearAndPlay(SpeakerId.Pip, "Another one coming down! There were lights on in that one. There were lights ON!", 3.8f); }
            if (!_c && _stealth >= 42f) { _c = true; Radio.ClearAndPlay(SpeakerId.Varga, "Freighter, this is Varga. That order has my name on it, and I will answer for it. Tonight, stay alive. I am launching every wreck that flies.", 5f); }
            bool high = Pl.Altitude > World.RadarCeiling && _stealth > 16f; Gm.RadarDetectionPct = Mathf.Clamp(Gm.RadarDetectionPct + (high ? 18f : -30f) * Time.deltaTime, 0f, 100f);
            if (Gm.RadarDetectionPct >= 100f) { Gm.RadarDetectionPct = 0f; Vector3 p = Ptf.position + Ptf.right * (Random.value < .5f ? -12f : 12f); Fx.Explosion(p, 9f); Gm.PlayerPlane.DamageAtWorldPoint(p, 2.5f); Radio.ClearAndPlay(SpeakerId.Pip, $"Radar lock! Flak on your wing! Stay under {World.RadarCeiling:0} meters!", 3.6f); }
            if (_stealth < 60f) return; Gm.RadarDetectionPct = 0f; if (_cruiser != null) Destroy(_cruiser); AddDrones(3); Step = 0; Atmosphere.Instance.SetStorm(true); Cam.Ride(_drones[0].transform, new Vector3(30f, 12f, -48f), new Vector3(9f, 4f, -20f), Ptf, 3.8f); Seq.SetBeat(6, MissionMode.Cutscene, "KORRIN HUNTER SWARM INBOUND"); Radio.ClearAndPlay(SpeakerId.Varga, "Hunter drones dropping in behind you! Freighter, what are you carrying?", 3.6f);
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
            Gm.CratesLost = CrateLoad - _crates; Pl.CargoText = null; AddDrones(Mathf.Max(0, 4 - _drones.Count)); _kills = 0; Step = 0; Missile.ClearAll(); Cam.Ride(Ptf, new Vector3(30f, 11f, 66f), new Vector3(11f, 6f, 40f), _drones[0].transform, 5.4f); Seq.SetBeat(8, MissionMode.Cutscene, "DANGER CLOSE: A SECOND SWARM"); Radio.ClearAndPlay(SpeakerId.Pip, "No, no, no. A whole second swarm, right on your tail! Kite, get out of there!", 4.5f);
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

        // Path of the lead rescue jet around the freighter: time, then right, up and ahead of it. The second jet flies it mirrored, a moment later.
        private static readonly (float t, Vector3 p)[] Route =
        {
            (4f, new(-230f, 150f, -3000f)), (5f, new(-200f, 130f, -2640f)), (6.5f, new(-150f, 105f, -2050f)), (8.2f, new(-110f, 80f, -1330f)), (9.8f, new(-85f, 58f, -740f)), (11.2f, new(-56f, 34f, -330f)), (12.3f, new(-35f, 21f, -75f)),
            (13.1f, new(-31f, 19f, 125f)), (14.1f, new(-78f, 62f, 290f)), (15.2f, new(-128f, 88f, 270f)), (16.3f, new(-104f, 58f, 150f)), (17.4f, new(-70f, 22f, 50f)), (18.5f, new(-60f, 11f, 8f)), (20f, new(-58f, 9f, 0f)), (22f, new(-58f, 9f, 0f)), (30f, new(-58f, 9f, 0f))
        };
        private readonly float[] _liftBy = new float[2], _bank = new float[2]; private readonly Vector3[] _vel = new Vector3[2]; private Vector3 _axis; private float _tracer;

        private static Vector3 Along(float t, float side)
        {
            int k = 1; while (k < Route.Length - 3 && t > Route[k + 1].t) k++; var (a, b, c, d) = (Route[k - 1], Route[k], Route[k + 1], Route[k + 2]); float h = c.t - b.t, u = Mathf.Clamp01((t - b.t) / h), u2 = u * u, u3 = u2 * u;
            Vector3 m0 = (c.p - a.p) / (c.t - a.t) * h, m1 = (d.p - b.p) / (d.t - b.t) * h, p = (2f * u3 - 3f * u2 + 1f) * b.p + (u3 - 2f * u2 + u) * m0 + (3f * u2 - 2f * u3) * c.p + (u3 - u2) * m1; p.x *= side; return p;
        }

        /// <summary>Flies both jets along the route. Nose and bank come from how they really move, so every turn looks flown.</summary>
        private void FlyJets(float t)
        {
            float dt = Mathf.Max(Time.deltaTime, .001f); Vector3 head = Vector3.ProjectOnPlane(Ptf.forward, Vector3.up).normalized; _axis = _axis == Vector3.zero ? head : Vector3.Slerp(_axis, head, 1.5f * dt); Quaternion frame = Quaternion.LookRotation(_axis);
            for (int i = 0; i < _jets.Count; i++)
            {
                var j = _jets[i].transform; float side = i == 0 ? 1f : -1f, at = t - i * .45f; Vector3 p = Ptf.position + frame * (Along(at, side) + new Vector3(0f, i * 7f, i * -8f * Mathf.InverseLerp(16f, 18.5f, t)));
                float need = Mathf.Max(0f, Mathf.Max(Solids.Top(p, 30f), World.Surface(p)) + 35f - p.y); _liftBy[i] = Mathf.Lerp(_liftBy[i], need, (need > _liftBy[i] ? 5f : 1.2f) * dt); p.y += _liftBy[i]; bool first = _vel[i] == Vector3.zero; Vector3 v = first ? frame * new Vector3(0f, 0f, 400f) : (p - j.position) / dt, was = _vel[i]; _vel[i] = first ? v : Vector3.Lerp(was, v, 1f - Mathf.Exp(-9f * dt));
                Vector3 turn = first ? Vector3.zero : (_vel[i] - was) / dt; float bank = Mathf.Clamp(-Mathf.Atan2(Vector3.Dot(turn, Vector3.Cross(Vector3.up, _vel[i].normalized)), 14f) * Mathf.Rad2Deg, -78f, 78f); _bank[i] = Mathf.Lerp(_bank[i], bank, 1f - Mathf.Exp(-3.2f * dt)); float rock = t > 19.8f && t < 21.6f ? 26f * Mathf.Sin((t - 19.8f) * Mathf.PI * 2f / .9f) : 0f;
                j.SetPositionAndRotation(p, Quaternion.LookRotation(_vel[i]) * Quaternion.Euler(0f, 0f, _bank[i] + rock)); j.GetComponentInChildren<Burner>().Set(t < 9.3f ? .5f : t < 14.6f ? 1.25f : Mathf.Lerp(1.25f, .7f, (t - 14.6f) / 3f));
            }
        }

        private void Rescue(float t)
        {
            Swarm(85f, true); float dt = Time.deltaTime; foreach (var d in _drones) if (d != null && d.activeSelf && Random.value < 9f * dt) Fx.Glow(d.transform.position + d.transform.forward * 5f, Mathf.Lerp(3f, 9f, t / 5f), .12f, new Color(1f, .2f, .1f));
            if (Step == 0 && t >= 5f)
            {
                // The music drops out: past the drones, two lights in the storm
                Step = 1; _axis = Vector3.zero; for (int i = 0; i < 2; i++) { _vel[i] = Vector3.zero; _liftBy[i] = _bank[i] = 0f; var j = new GameObject($"PatchworkJet_{i}"); Wingman.Dress(j.transform); _jets.Add(j); var l = new GameObject("KeyLight").AddComponent<Light>(); l.transform.SetParent(j.transform, false); l.transform.localPosition = new Vector3(i == 0 ? 8f : -8f, 13f, 12f); l.type = LightType.Point; l.range = 60f; l.intensity = 900f; l.color = new Color(.75f, .86f, 1f); }
                FlyJets(t); Score.Play(Mood.Silence); Cam.Ride(Ptf, new Vector3(24f, 17f, 74f), new Vector3(17f, 14f, 58f), _jets[0].transform, 3.4f, 1f, 50f, 24f, Wipe.Dissolve, .7f); Radio.ClearAndPlay(SpeakerId.Pip, "Kite... there are two lights behind them. What is THAT?", 3f);
            }
            if (Step == 0) return; FlyJets(t);
            if (t < 9f) foreach (var j in _jets) { float far = Vector3.Distance(Cam.Cam.transform.position, j.transform.position); if (far > 90f) Fx.Glow(j.transform.position + j.transform.forward * 9f, far * .021f, .05f, new Color(.85f, .93f, 1f)); }
            if (Step == 1 && t >= 8.2f) { Step = 2; Cam.Ride(_jets[0].transform, new Vector3(-13f, 1.5f, 25f), new Vector3(-19f, 4f, 3f), _jets[0].transform, 3f, 1f, 44f, 56f, Wipe.Dissolve, .5f); Radio.ClearAndPlay(SpeakerId.Varga, "Freight Two-Six, Patchwork Lead. Hold her steady and keep your head down.", 3.2f); }
            if (Step == 2 && t >= 9.3f) { Step = 3; Score.Play(Mood.Finale); Gm.Shake(.8f); Sfx.Ui(Sfx.Clip.Explosion, .4f, 1.5f); Sfx.Ui(Sfx.Clip.Whoosh, .8f, .8f); foreach (var j in _jets) Fx.Glow(j.transform.position - j.transform.forward * 9f, 26f, .3f, new Color(1f, .6f, .25f)); }
            if (Step == 3 && t >= 11.3f) { Step = 4; Cam.Ride(Ptf, new Vector3(12f, 19f, 92f), new Vector3(5f, 15f, 78f), Ptf, 2.8f, 1f, 60f, 68f, Wipe.Dissolve, .4f); Radio.ClearAndPlay(SpeakerId.Anvil, "Weapons free! Get off my freighter!", 2.6f); }
            // Both jets open fire on the run in, and the swarm bursts one by one as they tear through it
            _tracer -= dt; var prey = _kills < _drones.Count ? _drones[_kills] : null; if (prey != null && t > 10.4f && _tracer <= 0f) { _tracer = .07f; foreach (var j in _jets) { Vector3 to = prey.transform.position - j.transform.position; if (Vector3.Dot(to.normalized, j.transform.forward) < .5f) continue; Guns.Fire(j.transform.position + j.transform.forward * 9f, (to.normalized + Random.insideUnitSphere * .02f) * Guns.Muzzle + Pl.Velocity, 0f, false, true, .5f); if (Random.value < .3f) Sfx.At(Sfx.Clip.Gun, j.transform.position, .5f); } }
            float gap = 1.7f / Mathf.Max(1, _drones.Count - 1); while (_kills < _drones.Count && t >= 11.7f + _kills * gap) { var d = _drones[_kills++]; Fx.Explosion(d.transform.position, 11f, Pl.Velocity); Fx.Blocks(d.transform.position, 40, 1f, Pl.Velocity * .8f, new Color(.2f, .21f, .24f), 34f); Gm.Shake(.35f); d.SetActive(false); }
            if (Step == 4 && t >= 12.75f) { Step = 5; Gm.Shake(1f); Sfx.Ui(Sfx.Clip.Whoosh, 1f, .75f); }
            if (Step == 5 && t >= 13.5f) { Step = 6; Cam.Ride(_jets[0].transform, new Vector3(9f, 5f, -34f), new Vector3(17f, 7f, -25f), _jets[0].transform, 2.8f, 1f, 58f, 50f, Wipe.Dissolve, .4f); }
            if (Step == 6 && t >= 15.9f) { Step = 7; Cam.Orbit(Ptf, new Vector3(26f, 132f, 26f), new Vector3(60f, 100f, 17f), 6f, 56f, 46f, Wipe.Dissolve, .8f); Radio.ClearAndPlay(SpeakerId.Varga, "Swarm is down. You are not flying home alone tonight, Two-Six.", 3.5f); }
            if (Step == 7 && t >= 19.5f) { Step = 8; Radio.ClearAndPlay(SpeakerId.Pip, "Look at that... they're rocking their wings at us!", 3f); }
            if (t < 22.3f) return; Step = 0; Seq.SetBeat(9, MissionMode.Cutscene, "DEBRIEF: WHAT WE LOST, AND WHAT COMES NEXT"); Cam.Orbit(Ptf, new Vector3(60f, 100f, 17f), new Vector3(96f, 74f, 12f), 8f, 46f, 40f, Wipe.Dissolve, 1.2f); Score.Play(Mood.Grief); Radio.ClearAndPlay(SpeakerId.Varga, "Korrin seized the Lattice overnight. Valmora's grid is dark, and 41 of our alert pilots never made it off the ground.", 5f); Radio.Enqueue(SpeakerId.Noor, Gm.CratesLost > 0 ? Gm.CratesLost == 1 ? "Kite? One flat is cold, so they came to ours. Everybody's alive. Come home, okay?" : $"Kite? {Gm.CratesLost} flats are cold. So we opened our door. Everybody's alive. Come home, okay?" : "Kite? All ten heaters came! Grandma's hands are warm! Come home, okay?", 5f); Radio.Enqueue(SpeakerId.Varga, "That core in your wing is humming 04-17. We bolt fighter wings on tonight. Tomorrow, you shoot back.", 4.4f);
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
