using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>Mission 2: Highway Runway. Calibration balloons, scouts, a truck ambush, a bomber raid on the strip, then the first rebuilders.</summary>
    public class Mission2HighwayRunway : MissionBase
    {
        private static readonly Vector3 Strip = new(0f, 0f, -1500f), Truck = new(30f, 6.05f, -1720f); private int _hits, _truckHp; private float _truckFire;
        public int RunwayHp => Mathf.Max(0, 5 - _hits);

        protected override void OnBegin()
        {
            Atmosphere.Instance.Set(TimeOfDay.Dawn); Atmosphere.Instance.SetBlackout(1f, true); foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetAlert(1f); _hits = 0; _truckHp = 6; BaseProps(); Pl.SetCargoHandling(false); Gm.PlayerPlane.BuildFighter(); Pl.ResetFlight(new Vector3(0f, World.RunwayY + 1.95f, -2050f), Quaternion.identity, 0f); Cam.Move(new Vector3(-62f, 26f, -1960f), new Vector3(-30f, 10f, -2022f), new Vector3(-20f, 14f, -2060f), new Vector3(0f, 8f, -2050f), 5.6f, 58f, 44f, Wipe.Black, 1.1f);
            Seq.SetBeat(0, MissionMode.Cutscene, "CHAPTER 2: HIGHWAY RUNWAY (THE DEAD WASP)"); Radio.ClearAndPlay(SpeakerId.Pip, "Daybreak on Highway Nine. The mechanics could not get that drone core out of Kite's wing. It hums. Zero four, one seven. All night.", 5f);
        }

        private void BaseProps()
        {
            void Prop(string model, Vector3 p, float yaw, Livery l = Livery.Civil) { var g = new GameObject(model); g.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f)); Models.Spawn(model, g.transform, l); LandingGear.Dress(g, model, l); Props.Add(g); }
            Prop("Fuel_Station", new Vector3(-75f, 6f, -2040f), 90f); Prop("Fuel_Truck", Truck, 0f); foreach (float x in new[] { -17f, 17f }) Prop("Squadron_Fighter", new Vector3(x, 7.6f, -2005f), 0f, Livery.Valmora);
        }

        protected override void OnRestore(MissionCheckpoint cp)
        {
            Atmosphere.Instance.SetBlackout(1f, true); _hits = 5 - Mathf.Max(2, cp.ObjectiveHp); _truckHp = 6; if (Wingmen.Count == 0) Wing(); Pl.SetCargoHandling(false); Seq.SetBeat(cp.BeatIndex, MissionMode.Combat, ""); if (cp.BeatIndex == 3) Wave1(); else if (cp.BeatIndex == 4) { _truckFire = 32f; Wave2(); } else if (cp.BeatIndex == 5) Wave3(); else Wave4();
        }

        private void Wing() => AddWingmen(("Anvil", new Vector3(-48f, 6f, -40f)), ("Varga", new Vector3(48f, 6f, -40f)));

        protected override void Tick()
        {
            float t = Seq.BeatElapsed; int left = Alive();
            switch (Seq.BeatIndex)
            {
                case 0: Opening(t); break;
                case 2:
                    Seq.SetObjective($"Shoot calibration balloons {8 - left}/8   |   {Pl.Hint("Combat")}"); if (left > 0) break; Checkpoint(3, RunwayHp); Wave1(); Seq.SetBeat(3, MissionMode.Combat, "");
                    Radio.ClearAndPlay(SpeakerId.Pip, "Eight Korrin scouts inbound off the ridge! Two jammer drones are scrambling our radar! I am naming the lead Gerald.", 4.2f); break;
                case 3:
                    if (Step == 0 && t >= 5f) { Step = 1; Radio.ClearAndPlay(SpeakerId.Anvil, "Radar is snow! Now your delivery truck is blind too, rookie!", 3.8f); } Seq.SetObjective($"Wave 1: destroy Korrin scouts {8 - left}/8"); if (left > 0) break;
                    Step = 0; Gm.PlayerPlane.Repair(10f); Checkpoint(4, RunwayHp); _truckFire = 32f; Wave2(); Seq.SetBeat(4, MissionMode.Combat, ""); Radio.ClearAndPlay(SpeakerId.Anvil, "Gunships on my fuel truck! Drop them first! Wait, how did you spot them through the jammer snow?!", 4.4f); break;
                case 4:
                    if (Step == 0 && t >= 6f) { Step = 1; Radio.ClearAndPlay(SpeakerId.Drenn, "Northern Garrison to Platform Two escort: keep the Valmoran tech alive. Nobody else can fix the town heaters.", 4.8f); Radio.Enqueue(SpeakerId.Anvil, "Wait... Platform Two?! Pip, replay that burst! Did they say a Valmoran tech?!", 4.2f); }
                    TruckUnderFire(); if (!Active) break; Seq.SetObjective($"Wave 2: {(Gunships() > 0 ? $"shoot the {Gunships()} gunships off the fuel truck" : "truck is safe, clear the rest")} {8 - left}/8   |   TRUCK {_truckHp}/6"); if (left > 0) break;
                    Gm.PlayerPlane.Repair(10f); Checkpoint(5, RunwayHp); Wave3(); Seq.SetBeat(5, MissionMode.Combat, ""); Radio.ClearAndPlay(SpeakerId.Varga, "Eight bombers, north first, then east! One missile each! Five hits craters the strip. Intercept now!", 4.8f); break;
                case 5:
                    BombersOnTarget(); if (!Active) break; Seq.SetObjective($"Wave 3: stop bombers and escorts {11 - left}/11   |   RUNWAY {RunwayHp}/5"); if (Alive() > 0) break; Gm.PlayerPlane.Repair(10f); Checkpoint(6, RunwayHp); Wave4(); Seq.SetBeat(6, MissionMode.Combat, "");
                    Radio.ClearAndPlay(SpeakerId.Pip, "Wait, the 04-17 core in your wing is pulsing in sync with those rebuilders! Break their armour, then hit the exposed core!", 5f); break;
                case 6:
                    Seq.SetObjective($"Destroy rebuilders and command craft {6 - left}/6"); if (left > 0) break; Step = 0; Cam.Orbit(Ptf, new Vector3(28f, 44f, 5f), new Vector3(120f, 32f, 9f), 5.6f); Seq.SetBeat(7, MissionMode.Cutscene, "THE DELIVERY TRUCK SAVED THE STRIP"); Missile.ClearAll();
                    Radio.ClearAndPlay(SpeakerId.Anvil, "You saved my truck. Don't get used to thanks. ...I leave a lamp on by the strip at night. It's for Teo. But you can use it.", 5f); Radio.Enqueue(SpeakerId.Varga, "Now we have a bigger problem. St. Orsa's hospital battery dies in twenty minutes, and four fuel trucks roll into total blackout.", 5f); break;
                case 7: if (Step == 0 && t >= 5f) { Step = 1; Cam.Move(new Vector3(-150f, 34f, -2280f), new Vector3(-90f, 120f, -2340f), new Vector3(0f, 14f, -1700f), new Vector3(-900f, 260f, 600f), 6f, 50f, 56f, Wipe.Dissolve, 1.3f); }
                    if (t >= 10.8f) Complete("MISSION 2 COMPLETE: HIGHWAY RUNWAY\nRunway defended. Someone on Platform Two is still alive.\nAnvil leaves a lamp burning, every night."); break;
            }
        }

        private void Opening(float t)
        {
            if (Step == 0 && t >= 5.1f) { Step = 1; Cam.Orbit(Ptf, new Vector3(38f, 24f, 2.4f), new Vector3(96f, 19f, 3.6f), 5.6f, 42f, 36f); Radio.ClearAndPlay(SpeakerId.Anvil, "You bolted a dead wasp onto a delivery truck and called it a fighter? My brother stayed on Platform Two so civilians could get out. I am not losing a wing to one.", 5f); }
            else if (Step == 1 && t >= 10.3f) { Step = 2; Cam.Move(new Vector3(-8f, 8.6f, -2076f), new Vector3(-3f, 21f, -2092f), new Vector3(3f, 9f, -1960f), new Vector3(3f, 14f, -1850f), 5.2f, 46f, 54f); Radio.ClearAndPlay(SpeakerId.Varga, "Five hits craters Highway Nine, our last strip. So keep it clean, test your guns, and watch Anvil's fuel truck. I don't make promises about who comes home. I never have.", 4.8f); }
            else if (Step == 2 && t >= 15.2f) { Step = 3; Pl.SetCutsceneTakeoff(true); Cam.Track(new Vector3(24f, 8.4f, -1955f), Ptf, 7f, 44f, 34f); Radio.ClearAndPlay(SpeakerId.Varga, "Patchwork Squadron, wheels up!", 2.4f); if (Gm.CratesLost >= 0) Radio.Enqueue(SpeakerId.Noor, Gm.CratesLost == 0 ? "Kite, it's Noor! Your batteries kept the whole block warm!" : $"Kite, it's Noor. We put everybody in the {10 - Gm.CratesLost} warm flats. It's crowded. It's nice.", 4.4f); }
            else if (Step == 3 && (t >= 24f || Pl.AltitudeAboveGround > 60f)) { Step = 0; Pl.SetCutsceneTakeoff(false); Cam.Chase(); Wing(); Balloons(); Seq.SetBeat(2, MissionMode.Combat, ""); }
        }

        private int Gunships() { int n = 0; foreach (var t in Gm.Targets) if (t != null && t.IsAlive && t.Kind == CraftKind.Helicopter) n++; return n; }

        /// <summary>Only gunships hurt the truck, and fewer of them hit it less often.</summary>
        private void TruckUnderFire()
        {
            int ships = Gunships(); if (ships == 0) return; _truckFire -= Time.deltaTime * (.4f + .15f * ships); if (_truckFire > 0f) return; _truckFire = 18f; _truckHp--; Fx.Explosion(Truck + new Vector3(Random.Range(-22f, 22f), 0f, Random.Range(12f, 30f)), 8f); Radio.Say(SpeakerId.Anvil, $"They are hitting my truck! It can take {_truckHp} more!", 2.6f); if (_truckHp <= 0) { Fx.Explosion(Truck, 22f); Fail("FUEL TRUCK LOST\nPatchwork Squadron cannot fly without it."); }
        }

        private void BombersOnTarget()
        {
            foreach (var b in Gm.Targets)
            {
                if (b == null || !b.IsAlive || !b.Destination.HasValue || Vector3.Distance(b.transform.position, b.Destination.Value) > 160f) continue; _hits++; b.Withdraw();
                for (int i = 0; i < 6; i++) { var p = Strip + new Vector3(Random.Range(-18f, 18f), World.RunwayY, (i - 2.5f) * 45f + _hits * 60f - 180f); Fx.Explosion(p, 18f, default, i == 0); Fx.Burning(p, 7f, 25f); } Gm.Shake(.5f); Radio.ClearAndPlay(SpeakerId.Varga, $"Asphalt hit! Runway integrity {RunwayHp}/5!", 2.8f); if (_hits >= 5) { Fail("RUNWAY DESTROYED\nThe highway strip took five hits."); return; }
            }
        }

        private void Balloons()
        {
            ClearTargets(); for (int i = 0; i < 8; i++) Add(CraftKind.Balloon, $"BALLOON {i + 1}", new Vector3((i % 2 == 0 ? -1f : 1f) * (110f + i * 45f), 230f + i % 3 * 45f, 500f + i * 190f), 14f);
            for (int s = 0; s < 2; s++) Add(CraftKind.Balloon, $"SENSOR BUOY {s + 1}", new Vector3(s == 0 ? -700f : 700f, 520f, 700f), 22f, true); TargetsReady();
        }

        private void Wave1()
        {
            ClearTargets(); for (int i = 0; i < 8; i++) { float a = i / 8f * Mathf.PI * 2f; Add(CraftKind.Drone, i == 0 ? "GERALD" : $"SCOUT {i + 1}", new Vector3(Mathf.Cos(a) * 1300f, 330f + i % 3 * 70f, 1700f + Mathf.Sin(a) * 900f), 30f).Roam = 900f; }
            for (int j = 0; j < 2; j++) { var e = Add(CraftKind.Drone, $"JAMMER {j + 1}", new Vector3(j == 0 ? -1100f : 1100f, 620f, 1500f), 45f, true); e.JamsRadar = true; e.Roam = 500f; } TargetsReady();
        }

        private void Wave2()
        {
            ClearTargets(); for (int i = 0; i < 8; i++) { bool heli = i < 4; var e = Add(heli ? CraftKind.Helicopter : CraftKind.Drone, heli ? $"GUNSHIP {i + 1}" : $"AMBUSHER {i - 3}", heli ? Truck + new Vector3((i - 1.5f) * 260f, 110f, 420f + i % 2 * 160f) : new Vector3((i - 6.5f) * 300f, 380f + i % 2 * 80f, 700f + i % 3 * 200f), heli ? 50f : 30f); e.Home = Truck + new Vector3(0f, heli ? 110f : 300f, heli ? 250f : 500f); e.Roam = heli ? 330f : 800f; } TargetsReady();
        }

        private void Wave3()
        {
            ClearTargets(); for (int i = 0; i < 8; i++) { bool east = i >= 4; int k = i % 4; var p = east ? new Vector3(8200f + k * 650f, 560f, -900f + k * 260f) : new Vector3((k - 1.5f) * 420f, 560f, 4300f + k * 650f); var e = Add(CraftKind.Bomber, $"BOMBER {i + 1}", p, 44f); e.Destination = Strip + Vector3.up * 420f; e.transform.rotation = Quaternion.LookRotation(Strip - new Vector3(p.x, 0f, p.z)); }
            for (int e = 0; e < 3; e++) { var d = Add(CraftKind.Drone, $"ESCORT {e + 1}", new Vector3((e - 1f) * 420f, 640f, 3300f), 32f); d.Home = new Vector3(0f, 520f, 1200f); d.Roam = 1300f; } TargetsReady();
        }

        private void Wave4()
        {
            ClearTargets(); for (int i = 0; i < 3; i++) { var r = Add(CraftKind.Rebuilder, $"REBUILDER {i + 1}", new Vector3((i - 1f) * 700f, 430f, 1500f + i % 2 * 420f), 45f); r.CoreHp = 26f; r.RebuildTime = 8f; } for (int f = 0; f < 2; f++) Add(CraftKind.Drone, $"STRIKER {f + 1}", new Vector3((f - .5f) * 840f, 380f, 1200f), 42f); Add(CraftKind.Command, "COMMAND CRAFT", new Vector3(0f, 640f, 2300f), 110f); TargetsReady();
        }

        public override void CollectMarkers(System.Collections.Generic.List<Marker> m) { if (Seq.BeatIndex == 4) m.Add(new Marker(Truck + Vector3.up * 5f, Palette.EngineGlow, "FUEL TRUCK")); else if (Seq.BeatIndex == 5) m.Add(new Marker(Strip + Vector3.up * 8f, Palette.EngineGlow, "RUNWAY")); }
    }
}
