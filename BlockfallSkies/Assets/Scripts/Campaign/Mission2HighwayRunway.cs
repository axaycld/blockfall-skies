using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Mission 2: Highway Runway (First patchwork fighter).
    /// Multi-shot setup cutscene (highway strip, team planes, fuel truck, briefing) ->
    /// Takeoff -> 6 Balloons -> Wave 1 (8 Drones) -> Wave 2 (Fuel Truck Ambush: 6 Craft) ->
    /// Wave 3 (5 Bombers attacking the runway) -> Debrief & Mission 3 tease.
    /// </summary>
    public class Mission2HighwayRunway : MonoBehaviour
    {
        private MissionSequencer _seq;
        private readonly List<GameObject> _props = new();
        private readonly List<VoxelTarget> _waveTargets = new();
        private int _runwayHits;
        private bool _active;
        private int _briefingStep;
        private int _waveStep;

        public IReadOnlyList<VoxelTarget> WaveTargets => _waveTargets;
        public int RunwayHpRemaining => Mathf.Max(0, 3 - _runwayHits);

        public void Begin(MissionSequencer seq)
        {
            _seq = seq;
            _active = true;
            _runwayHits = 0;
            _briefingStep = 0;
            _waveStep = 0;

            CleanupProps();
            BuildHighwayBaseProps();

            var gm = GameLoopManager.Instance;
            gm.SetCutscenePillarFocus(null);
            gm.SetCutsceneDroneFocus(null);
            gm.SetCutsceneVesselFocus(null);
            gm.SetIntroOverviewCamera(false);

            gm.PlayerPlane.BuildPatchworkFighter();
            gm.Player.SetCargoHandling(false);
            gm.Player.ResetFlight(new Vector3(0f, 6.2f, -225f), Quaternion.identity, 0f);

            // Shot A: Wide establishing shot of Highway Nine, petrol station, team jets & fuel truck
            gm.SetCustomCutsceneCamera(new Vector3(-55f, 28f, -175f), new Vector3(0f, 7f, -220f));

            _seq.StartMission();
            _seq.SetBeat(0, MissionMode.Cutscene, "CHAPTER 2: HIGHWAY RUNWAY (PATCHWORK SQUADRON)");
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Daybreak on Highway Nine. What's left of Valmora's air force is running out of a petrol station.", 4.6f);
        }

        public void Cleanup()
        {
            _active = false;
            if (GameLoopManager.Instance != null)
                GameLoopManager.Instance.SetCustomCutsceneCamera(null, null);
            CleanupProps();
        }

        private void CleanupProps()
        {
            foreach (var p in _props) if (p != null) Destroy(p);
            _props.Clear();
            foreach (var t in _waveTargets) if (t != null) Destroy(t.gameObject);
            _waveTargets.Clear();
        }

        private void BuildHighwayBaseProps()
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var wallMat = new Material(flat); wallMat.SetColor("_BaseColor", Palette.HullSecondary);
            var roofMat = new Material(flat); roofMat.SetColor("_BaseColor", Palette.PatchMismatched);
            var teamMat = new Material(flat); teamMat.SetColor("_BaseColor", Palette.HullPrimary);
            var glowMat = new Material(flat); glowMat.SetColor("_BaseColor", Palette.EngineGlow); glowMat.SetColor("_EmissionColor", Palette.EngineGlow * 1.6f);

            // Petrol station turned briefing shack
            var shack = new GameObject("PetrolStationBriefing");
            shack.transform.position = new Vector3(-24f, 4f, -218f);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(shack.transform, false);
            body.transform.localScale = new Vector3(12f, 6f, 10f);
            body.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
            var canopy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            canopy.transform.SetParent(shack.transform, false);
            canopy.transform.localPosition = new Vector3(8f, 3f, 0f);
            canopy.transform.localScale = new Vector3(8f, 1.5f, 10f);
            canopy.GetComponent<MeshRenderer>().sharedMaterial = roofMat;
            _props.Add(shack);

            // Anvil's parked fuel truck at north end of strip
            var truck = new GameObject("AnvilFuelTruck");
            truck.transform.position = new Vector3(12f, 6f, -155f);
            var tank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tank.transform.SetParent(truck.transform, false);
            tank.transform.localScale = new Vector3(4f, 3.5f, 10f);
            tank.GetComponent<MeshRenderer>().sharedMaterial = roofMat;
            _props.Add(truck);

            // Two parked Patchwork Squadron wingman jets (Anvil & Varga)
            Vector3[] jetSpots = { new(-11f, 6.2f, -205f), new(11f, 6.2f, -205f) };
            foreach (var pos in jetSpots)
            {
                var jet = new GameObject("SquadronWingmanParked");
                jet.transform.position = pos;
                for (int z = -2; z <= 2; z++)
                {
                    var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    b.transform.SetParent(jet.transform, false);
                    b.transform.localPosition = new Vector3(0f, 0f, z * 1.1f);
                    b.transform.localScale = Vector3.one * 1.1f;
                    b.GetComponent<MeshRenderer>().sharedMaterial = z == -2 ? glowMat : teamMat;
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    w.transform.SetParent(jet.transform, false);
                    w.transform.localPosition = new Vector3(s * 1.4f, 0f, -0.3f);
                    w.transform.localScale = Vector3.one * 1.1f;
                    w.GetComponent<MeshRenderer>().sharedMaterial = teamMat;
                }
                _props.Add(jet);
            }
        }

        private void Update()
        {
            if (!_active || _seq == null || !_seq.IsRunning) return;

            var gm = GameLoopManager.Instance;
            var playerTf = gm.Player.transform;

            switch (_seq.BeatIndex)
            {
                case 0: // Multi-shot Setup Cutscene (Where we are, our team, what we have to do)
                    if (_briefingStep == 0 && _seq.BeatElapsed >= 4.7f)
                    {
                        _briefingStep = 1;
                        // Shot B: Close-in on Kite's patchwork fighter & petrol station
                        gm.SetCustomCutsceneCamera(new Vector3(16f, 11f, -214f), new Vector3(-4f, 6.5f, -224f));
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "A box hauler? In my squadron? Half these wings are bolted onto your freighter cockpit.", 4.4f);
                    }
                    else if (_briefingStep == 1 && _seq.BeatElapsed >= 9.3f)
                    {
                        _briefingStep = 2;
                        // Shot C: Look down the runway past the wingmen & fuel truck
                        gm.SetCustomCutsceneCamera(new Vector3(0f, 14f, -246f), new Vector3(0f, 8f, -160f));
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "My brother Teo stayed on a Lattice platform for a civilian crew and never came back, so don't waste this seat.", 4.8f);
                    }
                    else if (_briefingStep == 2 && _seq.BeatElapsed >= 14.3f)
                    {
                        _briefingStep = 3;
                        // Shot D: Takeoff cutscene — the jet accelerates down Highway Nine and lifts off before handing control!
                        gm.Player.SetCutsceneTakeoff(true);
                        gm.SetCustomCutsceneCamera(new Vector3(22f, 12f, -165f), gm.Player.transform.position);
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Clear the strip, Kite. Test your guns on the balloons, then hold Highway Nine!", 4.2f);
                    }
                    else if (_briefingStep == 3)
                    {
                        gm.SetCustomCutsceneCamera(new Vector3(22f, 14f, -145f), gm.Player.transform.position);
                        if (_seq.BeatElapsed >= 18.8f || playerTf.position.y >= 32f)
                        {
                            gm.Player.SetCutsceneTakeoff(false);
                            gm.SetCustomCutsceneCamera(null, null);
                            SpawnBalloons();
                            _seq.SetBeat(2, MissionMode.Combat, $"Shoot the 6 target balloons! ({gm.Player.Hint("Combat")})");
                        }
                    }
                    break;

                case 2: // 6 Target Balloons
                    int aliveBalloons = CountAliveTargets();
                    _seq.SetObjective($"Shoot the target balloons ({6 - aliveBalloons}/6) | {gm.Player.Hint("Combat")}");
                    if (aliveBalloons == 0)
                    {
                        _waveStep = 0;
                        SpawnWave1Drones();
                        _seq.SetBeat(3, MissionMode.Combat, "Wave 1: Destroy 8 Korrin scouts! (TAB target, F missile)");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Contact! Eight scouts inbound. I'm calling the lead one Gerald.", 3.6f);
                    }
                    break;

                case 3: // Wave 1: 8 Drones
                    if (_waveStep == 0 && _seq.BeatElapsed >= 3.8f)
                    {
                        _waveStep = 1;
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "Stop naming them. Focus on your vector, rookie.", 3.2f);
                    }
                    int aliveDrones = CountAliveTargets();
                    _seq.SetObjective($"Wave 1: Destroy Korrin scouts ({8 - aliveDrones}/8)");
                    if (aliveDrones == 0)
                    {
                        _waveStep = 0;
                        SpawnWave2Ambush();
                        _seq.SetBeat(4, MissionMode.Combat, "Wave 2: Defend Anvil's fuel truck (6 attackers)!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "Watch out, six bogeys diving on my fuel truck! Wait, an unencrypted Korrin channel just leaked: 'Keep the Valmoran tech alive to fix the heaters.'", 5.0f);
                    }
                    break;

                case 4: // Wave 2: Fuel Truck Ambush (6 attackers)
                    int aliveAmbush = CountAliveTargets();
                    _seq.SetObjective($"Wave 2: Protect Anvil's fuel truck ({6 - aliveAmbush}/6)");
                    if (aliveAmbush == 0)
                    {
                        SpawnWave3Bombers();
                        _seq.SetBeat(5, MissionMode.Combat, $"Wave 3: Stop 5 heavy bombers! Runway HP: {RunwayHpRemaining}/3");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Heavy bombers on radar! Five of them. If they hit the highway three times, we're grounded!", 4.8f);
                    }
                    break;

                case 5: // Wave 3: 5 Bombers attacking the runway
                    for (int i = _waveTargets.Count - 1; i >= 0; i--)
                    {
                        var b = _waveTargets[i];
                        if (b == null || !b.IsAlive) continue;
                        if (Vector3.Distance(b.transform.position, new Vector3(0f, 10f, -150f)) < 22f)
                        {
                            _runwayHits++;
                            b.gameObject.SetActive(false);
                            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, $"Runway hit! ({_runwayHits}/3)", 2.8f);
                            if (_runwayHits >= 3)
                            {
                                _active = false;
                                _seq.StopMission();
                                gm.FailCampaignMission("RUNWAY DESTROYED\nThe highway strip took three hits.");
                                return;
                            }
                        }
                    }

                    int aliveBombers = CountAliveTargets();
                    _seq.SetObjective($"Wave 3: Intercept bombers ({5 - aliveBombers}/5) | Runway HP: {RunwayHpRemaining}/3");
                    if (aliveBombers == 0)
                    {
                        _seq.SetBeat(6, MissionMode.Cutscene, "MISSION 2 COMPLETE: HIGHWAY DEFENDED");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "You broke formation twice. And... those turns you pulled weren't cargo flying. Who taught you?", 4.4f);
                        DialogueSystem.Instance.Enqueue(SpeakerId.Anvil, "You also saved my fuel truck. Don't get used to thanks.", 3.6f);
                        DialogueSystem.Instance.Enqueue(SpeakerId.Varga, "St. Orsa's hospital generator is almost empty. Four fuel trucks roll at midnight. You're escorting them.", 4.6f);
                    }
                    break;

                case 6: // Ending Cutscene
                    if (_seq.BeatElapsed >= 12.6f)
                    {
                        _active = false;
                        _seq.StopMission();
                        gm.CompleteCampaignMission("MISSION 2 COMPLETE: HIGHWAY RUNWAY\nRunway & fuel truck saved. Next: Candle Run.");
                    }
                    break;
            }
        }

        private int CountAliveTargets()
        {
            int count = 0;
            foreach (var t in _waveTargets) if (t != null && t.IsAlive) count++;
            return count;
        }

        private void ClearWaveTargets()
        {
            foreach (var t in _waveTargets) if (t != null) Destroy(t.gameObject);
            _waveTargets.Clear();
            GameLoopManager.Instance.Targets.Clear();
        }

        private void SpawnBalloons()
        {
            ClearWaveTargets();
            Vector3[] pos =
            {
                new(-45f, 45f, -50f),
                new(45f, 50f, -30f),
                new(-30f, 58f, 20f),
                new(35f, 52f, 50f),
                new(-55f, 60f, 80f),
                new(20f, 48f, 105f)
            };
            for (int i = 0; i < pos.Length; i++)
            {
                var go = new GameObject($"Balloon_{i + 1}");
                go.transform.position = pos[i];
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.isBalloon = true;
                vt.maxShellHp = 15f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnWave1Drones()
        {
            ClearWaveTargets();
            for (int i = 0; i < 8; i++)
            {
                float ang = (i / 8f) * Mathf.PI * 2f;
                var go = new GameObject(i == 0 ? "Gerald" : $"KorrinScout_{i + 1}");
                go.transform.position = new Vector3(Mathf.Cos(ang) * 120f, 62f + (i % 3) * 12f, 40f + Mathf.Sin(ang) * 100f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.maxShellHp = 32f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnWave2Ambush()
        {
            ClearWaveTargets();
            for (int i = 0; i < 6; i++)
            {
                float x = (i - 2.5f) * 38f;
                var go = new GameObject(i < 2 ? $"KorrinGunship_{i + 1}" : $"AmbushDrone_{i - 1}");
                go.transform.position = new Vector3(x, 60f + (i % 2) * 16f, 140f + (i % 3) * 30f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.maxShellHp = i < 2 ? 50f : 32f;
                vt.patrolRadius = 55f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnWave3Bombers()
        {
            ClearWaveTargets();
            for (int i = 0; i < 5; i++)
            {
                var go = new GameObject($"KorrinBomber_{i + 1}");
                go.transform.position = new Vector3((i - 2) * 75f, 55f + (i % 2) * 12f, 260f + i * 40f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.maxShellHp = 65f;
                vt.patrolSpeed = 11f;
                vt.BomberDestination = new Vector3(0f, 10f, -150f);
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }
    }
}
