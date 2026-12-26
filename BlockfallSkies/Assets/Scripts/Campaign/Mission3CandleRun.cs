using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>Mission 3: Candle Run. Escort four fuel trucks up the blacked-out coast road, over the gorge bridge, to St. Orsa's hospital.</summary>
    public class Mission3CandleRun : MissionBase
    {
        private class Tanker { public GameObject Go; public float Dist; public int Hp = 4; public bool Ok => Hp > 0; }
        private readonly List<Tanker> _trucks = new(); private GameObject _ship, _carrier; private Vector3 _out; private float _fall, _boom, _hit; private int _flares, _boss; private float _attack; private int[] _savedHp; private float[] _savedDist;
        private int Saved { get { int n = 0; foreach (var t in _trucks) if (t.Ok) n++; return n; } }
        private static Vector3 Up(float dist, float side, float up) { Vector3 p = World.RoadAt(dist, out var f) + Vector3.Cross(Vector3.up, f) * side; p.y = Mathf.Max(p.y, World.Surface(p)) + up; return p; }
        private static Vector3 Ground(float dist, float side) => Up(dist, side, -.3f);

        protected override void OnCleanup() { foreach (var t in _trucks) if (t.Go != null) Destroy(t.Go); _trucks.Clear(); if (_ship != null) Destroy(_ship); if (_carrier != null) Destroy(_carrier); if (Gm != null && Pl != null) Pl.OnFlareDeployed -= Flare; }

        protected override void OnBegin()
        {
            Atmosphere.Instance.Set(TimeOfDay.Night); Atmosphere.Instance.SetBlackout(1f, true); foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetAlert(1f); _flares = _boss = 0; Convoy(new[] { 4, 4, 4, 4 }, new[] { 130f, 95f, 60f, 25f }); Pl.OnFlareDeployed += Flare;
            Pl.SetCargoHandling(false); Gm.PlayerPlane.BuildFighter(); Pl.ResetFlight(new Vector3(-2500f, 330f, -300f), Quaternion.Euler(0f, -28f, 0f)); Vector3 a = World.RoadAt(130f, out var f); Vector3 s = Vector3.Cross(Vector3.up, f); Cam.Move(a + f * 62f + Vector3.up * 16f - s * 26f, a + f * 24f + Vector3.up * 4.5f - s * 11f, a + Vector3.up * 2f, a - f * 14f + Vector3.up * 2f, 6f, 54f, 42f, Wipe.Black, 1.1f);
            Seq.SetBeat(0, MissionMode.Cutscene, "CHAPTER 3: CANDLE RUN (ST. ORSA'S HOSPITAL)"); Radio.ClearAndPlay(SpeakerId.Varga, "St. Orsa's emergency battery hits zero in twenty minutes. Kite, fly ahead of four dark tankers and light the road with flares.", 5.2f);
        }

        private void Convoy(int[] hp, float[] dist)
        {
            foreach (var t in _trucks) if (t.Go != null) Destroy(t.Go); _trucks.Clear(); for (int i = 0; i < 4; i++) { var g = Models.Spawn("Fuel_Truck"); g.name = $"FuelTruck_{i + 1}"; var l = new GameObject("Headlights").AddComponent<Light>(); l.transform.SetParent(g.transform, false); l.transform.localPosition = new Vector3(0f, 1.3f, 5.6f); l.transform.localRotation = Quaternion.Euler(17f, 0f, 0f); l.type = LightType.Spot; l.spotAngle = 74f; l.innerSpotAngle = 8f; l.range = 24f; l.intensity = 70f; l.color = new Color(1f, .74f, .44f);      // headlights taped down to slits: just enough road to follow
                var t = new Tanker { Go = g, Hp = hp[i], Dist = dist[i] }; g.SetActive(t.Ok); _trucks.Add(t); } Drive(0f, 0f);
        }

        private void Flare() { if (Active && Seq.BeatIndex == 1 && _flares < 6) { _flares++; } }
        private void Save(int beat) { _savedHp = new int[4]; _savedDist = new float[4]; for (int i = 0; i < 4; i++) { _savedHp[i] = _trucks[i].Hp; _savedDist[i] = _trucks[i].Dist; } Checkpoint(beat, Saved); }

        protected override void OnRestore(MissionCheckpoint cp)
        {
            if (_ship != null) Destroy(_ship); if (_carrier != null) Destroy(_carrier); Atmosphere.Instance.SetBlackout(1f, true); int ok = 0; foreach (int h in _savedHp) if (h > 0) ok++; for (int i = 0; i < 4; i++) if (_savedHp[i] > 0) _savedHp[i] = Mathf.Max(3, _savedHp[i]); else if (ok < 3) { _savedHp[i] = 3; ok++; }
            Convoy(_savedHp, _savedDist); Pl.SetCargoHandling(false); if (Wingmen.Count == 0) Wing(); _attack = 20f; Seq.SetBeat(cp.BeatIndex, MissionMode.Combat, ""); if (cp.BeatIndex == 2) Helicopters(); else if (cp.BeatIndex == 3) Bridge(); else if (cp.BeatIndex == 4) Causeway(); else Boss(1);
        }

        private void Wing() => AddWingmen(("Anvil", new Vector3(-48f, 6f, -40f)));

        /// <summary>Moves the convoy, holding each phase short of ground that has not been cleared.</summary>
        private void Drive(float speed, float limit)
        {
            for (int i = 0; i < _trucks.Count; i++) { var t = _trucks[i]; if (!t.Ok) continue; if (t.Dist < limit - i * 32f) t.Dist += speed * Time.deltaTime; Vector3 p = World.RoadAt(t.Dist, out var f); t.Go.transform.SetPositionAndRotation(p + Vector3.up * .4f + Vector3.Cross(Vector3.up, f) * 2.6f, Quaternion.LookRotation(f)); }
        }

        protected override void Tick()
        {
            float t = Seq.BeatElapsed, len = World.RoadLength, bridge = World.BridgeStart; int b = Seq.BeatIndex, left = Alive();
            if (b is >= 1 and <= 7) Drive(b == 1 ? (_flares >= 2 ? 9f : 0f) : 17f, b == 1 ? 520f : b == 2 ? bridge - 60f : b == 3 ? bridge - 25f : b == 4 ? len - 420f : b == 5 ? len - 160f : b == 7 ? len - 160f : len - 20f);
            if (b is >= 2 and <= 5 && left > 0 && (_attack -= Time.deltaTime) <= 0f) { _attack = 21f; HitTruck(); if (!Active) return; }
            switch (b)
            {
                case 0:
                    if (Step == 0 && t >= 5.3f) { Step = 1; Cam.Move(World.Hospital + new Vector3(-215f, 34f, -250f), World.Hospital + new Vector3(-120f, 50f, -190f), World.Hospital + new Vector3(0f, 8f, 20f), World.Hospital + new Vector3(0f, 16f, 20f), 5f, 50f, 40f); Radio.ClearAndPlay(SpeakerId.Child, "Nurse Mara, the clicking stopped. You said if it stops clicking I should hold my brother's hand. So I am.", 4.2f); }
                    else if (Step == 1 && t >= 9.8f) { Step = 2; Vector3 p = World.RoadAt(60f, out var f); Cam.Move(p - f * 58f + Vector3.up * 7f, p - f * 92f + Vector3.up * 26f, p - f * 10f, p + f * 25f, 5.2f, 48f, 52f); Radio.ClearAndPlay(SpeakerId.Driver, "You want us to follow flares up a cliff road like birthday candles, with our own headlights taped down? My daughter is in that hospital. Lead on.", 4.5f); }
                    else if (t >= 14.5f) { Cam.Chase(); Wing(); for (int i = 0; i < 3; i++) Add(CraftKind.AaTurret, $"COASTAL AAA {i + 1}", Ground(450f + i * 330f, i % 2 == 0 ? 75f : -80f), 35f); TargetsReady(); Seq.SetBeat(1, MissionMode.Combat, ""); } break;
                case 1:
                    Seq.SetObjective($"Light the road: flares ({Pl.Hint("Flare")}) {_flares}/6   |   AAA sites left {left}"); if (_flares < 6 || left > 0) break; Save(2); Helicopters(); _attack = 24f; Seq.SetBeat(2, MissionMode.Combat, "");
                    Radio.ClearAndPlay(SpeakerId.Driver, "Wait, the flare glow just lit up ten choppers hiding in the ridge shadows and blinded their optics!", 4.6f); Radio.Enqueue(SpeakerId.Drenn, "Recon Two, verify cargo on that road. Command was told those tankers carry jet fuel.", 4.2f); break;
                case 2:
                    Seq.SetObjective($"Destroy helicopters and AA {14 - left}/14   |   TRUCKS {Saved}/4"); if (left > 0) break; Gm.PlayerPlane.Repair(5f); Save(3); Bridge(); _attack = 24f; Seq.SetBeat(3, MissionMode.Combat, ""); Radio.ClearAndPlay(SpeakerId.Varga, "Ten drones and three Lattice rebuilders diving on St. Orsa Bridge! Hold that span!", 4.4f); break;
                case 3:
                    Seq.SetObjective($"Defend the gorge bridge {13 - left}/13   |   TRUCKS {Saved}/4"); if (left > 0) break; Gm.PlayerPlane.Repair(5f); Save(4); Causeway(); _attack = 24f; Seq.SetBeat(4, MissionMode.Combat, ""); Radio.ClearAndPlay(SpeakerId.Anvil, "Final ridge road! Six rebuilders and six fast interceptors coming down!", 4.2f); break;
                case 4:
                    Seq.SetObjective($"Clear the ridge road {12 - left}/12   |   TRUCKS {Saved}/4"); if (left > 0) break; Gm.PlayerPlane.Repair(5f); Save(5); Boss(1); _attack = 30f; Seq.SetBeat(5, MissionMode.Combat, ""); Radio.ClearAndPlay(SpeakerId.Anvil, "Heavy Korrin siege gunship blocking the hospital! Strip its four turrets!", 4.4f); break;
                case 5: BossFight(left); break;
                case 6:
                    if (Step == 0 && t >= 9.4f) { Step = 1; Carrier(); }
                    if (Step == 1 && t >= 17.2f) { Step = 2; Vector3 h = World.Hospital; Cam.Move(h + new Vector3(-215f, 78f, 205f), h + new Vector3(-190f, 66f, 180f), h + new Vector3(90f, 400f, 560f), h + new Vector3(60f, 350f, 520f), 6.4f, 62f, 56f, Wipe.Dissolve, 1.2f); }
                    if (Step == 2 && t >= 19f) { Step = 3; Atmosphere.Instance.SetBlackout(1f); Radio.ClearAndPlay(SpeakerId.Child, "Nurse Mara... the clicking stopped again.", 3.4f); }
                    if (Step == 3 && t >= 23.4f) { Step = 4; Vector3 h = World.Hospital; Cam.Move(h + new Vector3(-215f, 66f, -600f), h + new Vector3(-190f, 58f, -560f), h + new Vector3(20f, 130f, 100f), h + new Vector3(20f, 150f, 100f), 8f, 38f, 35f, Wipe.Dissolve, 1.3f); }
                    if (Step == 4 && t >= 25.6f) { Step = 5; Radio.ClearAndPlay(SpeakerId.Pip, "I do not have a name for that one.", 3.6f); }
                    if (t >= 31f) Complete($"CHAPTER 3 COMPLETE: CANDLE RUN\nTrucks saved: {Saved}/4\nA colossal Korrin carrier awaits in Chapter 4."); break;
                case 7: GunshipFalls(t); break;
            }
        }

        private void HitTruck()
        {
            var ok = _trucks.FindAll(x => x.Ok); if (ok.Count == 0) return; var t = ok[Random.Range(0, ok.Count)]; t.Hp--; Vector3 p = t.Go.transform.position; int n = _trucks.IndexOf(t) + 1;
            if (t.Ok) { Fx.Explosion(p + new Vector3(Random.Range(-9f, 9f), 0f, Random.Range(-9f, 9f)), 7f); Radio.Say(SpeakerId.Driver, $"Truck {n} is taking fire! Get them off us!", 2.6f); return; }
            Fx.Explosion(p, 20f); Fx.Burning(p, 7f, 40f); t.Go.SetActive(false); Radio.ClearAndPlay(SpeakerId.Driver, $"Lost fuel truck {n}! {Saved} of 4 left!", 3.2f); if (Saved < 2) Fail("CONVOY LOST\nFewer than two fuel trucks survived.");
        }

        private void Helicopters()
        {
            ClearTargets(); for (int i = 0; i < 10; i++) { var h = Add(CraftKind.Helicopter, $"ATTACK HELI {i + 1}", Up(350f + i * 120f, i % 2 == 0 ? -190f : 190f, 90f + i % 3 * 28f), 36f); h.Roam = 170f; } for (int a = 0; a < 4; a++) Add(CraftKind.AaTurret, $"RIDGE AA {a + 1}", Ground(500f + a * 250f, a % 2 == 0 ? -110f : 110f), 30f); TargetsReady();
        }

        private void Bridge()
        {
            ClearTargets(); for (int i = 0; i < 10; i++) { var d = Add(CraftKind.Drone, $"BRIDGE DRONE {i + 1}", World.Gorge + new Vector3((i - 4.5f) * 190f, 330f + i % 2 * 60f, 350f + i % 3 * 120f), 30f); d.Home = World.Gorge + Vector3.up * 300f; } for (int r = 0; r < 3; r++) { var e = Add(CraftKind.Rebuilder, $"DEMOLISHER {r + 1}", World.Gorge + new Vector3((r - 1) * 420f, 420f, 700f), 50f); e.Home = World.Gorge + Vector3.up * 340f; } TargetsReady();
        }

        private void Causeway()
        {
            ClearTargets(); for (int i = 0; i < 6; i++) { var e = Add(CraftKind.Rebuilder, $"ESCORT {i + 1}", World.Hospital + new Vector3((i - 2.5f) * 330f, 480f, 500f), 48f); e.Home = World.Hospital + new Vector3(0f, 380f, -600f); } for (int n = 0; n < 6; n++) { var d = Add(CraftKind.Drone, $"INTERCEPTOR {n + 1}", World.Hospital + new Vector3((n - 2.5f) * 260f, 620f, 900f), 38f); d.Home = World.Hospital + new Vector3(0f, 420f, -700f); } TargetsReady();
        }

        // -- Siege gunship: turrets, then engines, then the exposed core ----------------------------
        private void Boss(int stage)
        {
            ClearTargets(); _boss = stage; if (stage == 1) { if (_ship != null) Destroy(_ship); _ship = new GameObject("SiegeGunship"); _ship.transform.SetPositionAndRotation(World.Hospital + new Vector3(260f, 330f, -260f), Quaternion.Euler(0f, 60f, 0f)); Models.Spawn("Siege_Cruiser", _ship.transform, Livery.Korrin).transform.localScale *= .62f; }
            if (stage == 1) foreach (var (x, z, i) in new[] { (-10f, 60f, 1), (10f, 60f, 2), (-10f, -53f, 3), (10f, -53f, 4) }) Add(CraftKind.ShipPart, $"TURRET {i}", new Vector3(x, 12f, z), 60f, false, _ship.transform); else if (stage == 2) foreach (float s in new[] { -1f, 1f }) Add(CraftKind.ShipPart, s < 0 ? "PORT ENGINE" : "STARBOARD ENGINE", new Vector3(s * 24f, -8f, -25f), 100f, false, _ship.transform); else Add(CraftKind.ShipPart, "GUNSHIP CORE", new Vector3(0f, 21f, -34f), 170f, false, _ship.transform); TargetsReady();
        }

        private void BossFight(int left)
        {
            float w = Time.time * .09f; _ship.transform.position = World.Hospital + new Vector3(Mathf.Cos(w) * 300f, 320f + Mathf.Sin(w * 3f) * 12f, Mathf.Sin(w) * 300f - 60f); _ship.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(w), 0f, Mathf.Cos(w))); int total = _boss == 1 ? 4 : _boss == 2 ? 2 : 1; string what = _boss == 1 ? "turrets" : _boss == 2 ? "lift engines" : "exposed core"; Seq.SetObjective($"Siege gunship {_boss}/3: destroy the {what} {total - left}/{total}   |   TRUCKS {Saved}/4"); if (left > 0) return;
            if (_boss < 3) { Boss(_boss + 1); Radio.ClearAndPlay(SpeakerId.Pip, _boss == 2 ? "Turrets down! It is hanging on its lift engines. Knock them out!" : "Engines blown, core exposed! Destroy the gunship core before it rebuilds!", 4.2f); return; }
            // The core is gone: stay with her all the way down
            Missile.ClearAll(); Step = 0; _fall = _boom = 0f; _hit = -1f; _out = Vector3.ProjectOnPlane(_ship.transform.position - World.Hospital, Vector3.up).normalized; Seq.SetBeat(7, MissionMode.Cutscene, ""); Score.Play(Mood.Silence); Gm.Shake(1f);
            Vector3 c = _ship.transform.TransformPoint(0f, 13f, -21f); Fx.Energy(c, 70f); Fx.Explosion(c, 60f); for (int i = 0; i < 5; i++) Fx.Burning(_ship.transform.TransformPoint(Random.Range(-12f, 12f), 10f, (i - 2) * 38f), 15f, 60f, _ship.transform);
            Cam.Orbit(_ship.transform, new Vector3(74f, 300f, -40f), new Vector3(52f, 250f, -10f), 6f, 50f, 44f); Radio.ClearAndPlay(SpeakerId.Pip, "Core is gone! She's breaking up! Kite, you broke her!", 3.6f); Radio.Enqueue(SpeakerId.Anvil, "Not on the hospital. Not on the hospital, you big ugly thing. Go left. Go LEFT!", 4.4f);
        }

        private void GunshipFalls(float t)
        {
            float dt = Time.deltaTime; Transform s = _ship.transform;
            if (_hit < 0f)
            {
                if ((_boom -= dt) <= 0f) { _boom = Random.Range(.14f, .38f); Vector3 p = s.TransformPoint(Random.Range(-20f, 20f), Random.Range(-14f, 34f), Random.Range(-95f, 95f)); Fx.Explosion(p, Random.Range(16f, 38f), Vector3.down * _fall * .6f); Fx.Blocks(p, 16, 3.4f, Vector3.down * _fall * .7f, Random.value < .3f ? new Color(.45f, .1f, .08f) : new Color(.2f, .21f, .24f), 46f); Gm.Shake(.25f); }
                if (Random.value < 24f * dt) Fx.Smoke(s.TransformPoint(Random.Range(-14f, 14f), 20f, Random.Range(-80f, 80f)), Vector3.up * 14f, 30f, 4.5f, new Color(.07f, .07f, .08f, .8f));
                if (t > 1.8f) _fall = Mathf.Min(95f, _fall + 17f * dt); s.position += (_out * Mathf.Min(64f, 10f + t * 13f) + Vector3.down * _fall) * dt; s.rotation = Quaternion.RotateTowards(s.rotation, Quaternion.Euler(24f, s.eulerAngles.y, 34f), Mathf.Min(7f, t * 1.4f) * dt);
                if (Step == 0 && t >= 5.2f) { Step = 1; Cam.Ride(s, new Vector3(285f, 30f, 120f), new Vector3(330f, 95f, 70f), s, 9f, 1f, 56f, 50f, Wipe.Dissolve, 1f); }
                if (s.position.y - 34f > World.Surface(s.position) && t < 14f) return;
                _hit = t; Vector3 g = s.position; g.y = World.Surface(g); s.position = g + Vector3.down * 6f; Sfx.Ui(Sfx.Clip.Explosion, 1f, .5f); Sfx.Ui(Sfx.Clip.Crumble, 1f, .6f); Gm.Shake(1f); Fx.Energy(g + Vector3.up * 20f, 110f); Fx.Explosion(g + Vector3.up * 24f, 125f); for (int i = 0; i < 9; i++) { Vector3 p = s.TransformPoint(0f, 0f, (i - 4) * 26f); Fx.Explosion(p, Random.Range(45f, 80f), default, i % 3 == 0); Fx.Burning(p, 26f, 60f); Fx.Blocks(p, 40, 6f, Vector3.up * 40f, new Color(.2f, .21f, .24f), 85f); }
                Radio.ClearAndPlay(SpeakerId.Anvil, "...Good girl. Right in the ditch.", 3f); return;
            }
            if (Random.value < 5f * dt) Fx.Explosion(s.TransformPoint(Random.Range(-20f, 20f), 10f, Random.Range(-90f, 90f)), Random.Range(14f, 34f)); if (t < _hit + 3.8f) return;
            Step = 0; for (int i = 0; i < 4; i++) _trucks[i].Dist = Mathf.Max(_trucks[i].Dist, World.RoadLength - 170f - i * 32f); foreach (var (x, z, yaw, coat, lamp) in new[] { (-22f, -52f, 10f, "#D8D8D2", true), (-20.6f, -52.4f, 350f, "#8FB0C8", false), (-14f, -49f, 20f, "#D8D8D2", false), (-6f, -44f, 340f, "#D8D8D2", true), (-31f, -47f, 30f, "#6A4B2C", false) }) { var p = Figure.Spawn(World.Hospital + new Vector3(x, .1f, z), yaw, coat, "#2A1C14", "#C49A7C", lamp); if (coat == "#8FB0C8") p.transform.localScale *= .66f; Props.Add(p); }
            Atmosphere.Instance.SetBlackout(.27f); Cam.Move(World.Hospital + new Vector3(-190f, 66f, -240f), World.Hospital + new Vector3(-120f, 34f, -170f), World.Hospital + new Vector3(0f, 10f, 0f), World.Hospital + new Vector3(0f, 18f, 10f), 9f, 54f, 44f, Wipe.Black); Seq.SetBeat(6, MissionMode.Cutscene, "ST. ORSA'S SAVED"); Score.Play(Mood.Home); Radio.ClearAndPlay(SpeakerId.Driver, "Trucks are inside the courtyard! Hospital power is back online!", 3.8f); Radio.Enqueue(SpeakerId.Child, "The clicking came back! Nurse Mara, why are you crying? It's GOOD!", 3.9f);
        }

        /// <summary>Something comes down through the cloud over the ridge, slowly, and keeps coming.</summary>
        private void Carrier()
        {
            Vector3 h = World.Hospital; Atmosphere.Instance.SetStorm(true); Fx.Rain = false; Clouds.Deck(h.y + 540f); Score.Play(Mood.Silence); _carrier = Models.Spawn("Korrin_Carrier", null, Livery.Korrin); _carrier.transform.SetPositionAndRotation(h + new Vector3(250f, 680f, 780f), Quaternion.Euler(4f, 215f, 0f)); Dread.On(_carrier, h.y + 540f, new Vector3(-6f, -20f, -13f));
            Cam.Move(h + new Vector3(-27f, 2.2f, -66f), h + new Vector3(-25f, 1.8f, -61f), h + new Vector3(10f, 60f, 60f), h + new Vector3(25f, 92f, 90f), 8f, 60f, 56f, Wipe.Black, 1.6f); Radio.ClearAndPlay(SpeakerId.Pip, "Commander, the cloud over the ridge is glowing. That is not weather.", 4.2f); Radio.Enqueue(SpeakerId.Varga, "...Everyone get inside.", 2.8f);
        }

        public override void CollectMarkers(List<Marker> m) { for (int i = 0; i < _trucks.Count; i++) if (_trucks[i].Ok) m.Add(new Marker(_trucks[i].Go.transform.position + Vector3.up * 4f, Palette.EngineGlow, i == 0 ? "CONVOY" : "")); if (Seq.BeatIndex >= 1) m.Add(new Marker(World.Hospital + Vector3.up * 40f, new Color(.6f, 1f, .7f), "ST. ORSA'S")); }
    }
}
