using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Mission 2: Highway Runway (15-20 min target, First patchwork fighter).
    /// Setup & Takeoff Cutscene -> 8 Balloons (+2 Sensor Buoys) -> Wave 1 (12 Scouts + 2 Jammer Drones) ->
    /// Wave 2 (10 Fuel Truck Ambushers + Teo leak) -> Wave 3 (8 Heavy Bombers + 6 Escorts, Runway 5/5) ->
    /// Wave 4 Mission Update (4 Lattice-Linked Rebuilders + 4 Strike Fighters + Command Craft) -> Debrief.
    /// </summary>
    public class Mission2HighwayRunway : MonoBehaviour
    {
        private MissionSequencer _seq;
        private readonly List<GameObject> _props = new();
        private readonly List<VoxelTarget> _waveTargets = new();
        private readonly List<PatchworkWingman> _wingmen = new();
        private int _runwayHits;
        private bool _active;
        private int _briefingStep;
        private int _waveStep;

        public IReadOnlyList<VoxelTarget> WaveTargets => _waveTargets;
        public int RunwayHpRemaining => Mathf.Max(0, 5 - _runwayHits);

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
            gm.SetCustomCutsceneCamera(new Vector3(-55f, 28f, -175f), new Vector3(0f, 7f, -220f));

            _seq.StartMission();
            // Story Booklet 10-beat opening: HOOK (odd act) -> STAKES -> DOUBT (joke)
            _seq.SetBeat(0, MissionMode.Cutscene, "CHAPTER 2: HIGHWAY RUNWAY (THE DEAD WASP)");
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Daybreak on Highway Nine. Mechanics welded a live 04-17 enemy drone core straight into Kite's wing instead of pulling it.", 5.0f);
        }

        public void RestoreCheckpoint(MissionCheckpoint cp)
        {
            _active = true;
            _runwayHits = Mathf.Max(0, 5 - cp.ObjectiveHp);
            var gm = GameLoopManager.Instance;
            gm.SetCustomCutsceneCamera(null, null);
            gm.Player.SetCargoHandling(false);
            gm.Player.ResetFlight(cp.PlayerPos, cp.PlayerRot, cp.PlayerSpeed);
            gm.MissionTimer = cp.SavedTimer;

            if (cp.BeatIndex <= 2)
            {
                SpawnWave1Drones();
                _seq.SetBeat(3, MissionMode.Combat, "Wave 1: Destroy 12 Scouts & 2 Jammer Drones!");
            }
            else if (cp.BeatIndex == 4)
            {
                SpawnWave3Bombers();
                _seq.SetBeat(5, MissionMode.Combat, $"Wave 3: Stop 8 Bombers & 6 Escorts! Runway HP: {RunwayHpRemaining}/5");
            }
            else
            {
                SpawnWave4Rebuilders();
                _seq.SetBeat(6, MissionMode.Combat, "MISSION UPDATE: Destroy 4 Lattice Rebuilders & Command Craft!");
            }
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
            foreach (var w in _wingmen) if (w != null) Destroy(w.gameObject);
            _wingmen.Clear();
        }

        private void BuildHighwayBaseProps()
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var wallMat = new Material(flat); wallMat.SetColor("_BaseColor", Palette.HullSecondary);
            var roofMat = new Material(flat); roofMat.SetColor("_BaseColor", Palette.PatchMismatched);
            var teamMat = new Material(flat); teamMat.SetColor("_BaseColor", Palette.HullPrimary);
            var glowMat = new Material(flat); glowMat.SetColor("_BaseColor", Palette.EngineGlow); glowMat.SetColor("_EmissionColor", Palette.EngineGlow * 1.6f);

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

            var truck = new GameObject("AnvilFuelTruck");
            truck.transform.position = new Vector3(12f, 6f, -155f);
            var tank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tank.transform.SetParent(truck.transform, false);
            tank.transform.localScale = new Vector3(4f, 3.5f, 10f);
            tank.GetComponent<MeshRenderer>().sharedMaterial = roofMat;
            _props.Add(truck);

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
                case 0: // 10-Beat Setup Cutscene: Hook -> Stakes -> Doubter's Joke -> Takeoff
                    if (_briefingStep == 0 && _seq.BeatElapsed >= 5.1f)
                    {
                        _briefingStep = 1;
                        gm.SetCustomCutsceneCamera(new Vector3(16f, 11f, -214f), new Vector3(-4f, 6.5f, -224f));
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "You bolted a dead wasp onto a delivery truck and called it a fighter? My brother Teo died on Platform Two for civilians like that.", 5.0f);
                    }
                    else if (_briefingStep == 1 && _seq.BeatElapsed >= 10.3f)
                    {
                        _briefingStep = 2;
                        gm.SetCustomCutsceneCamera(new Vector3(0f, 14f, -246f), new Vector3(0f, 8f, -160f));
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Five hits craters Highway Nine, our last strip. So keep it clean, test your guns, and watch Anvil's fuel truck.", 4.8f);
                    }
                    else if (_briefingStep == 2 && _seq.BeatElapsed >= 15.2f)
                    {
                        _briefingStep = 3;
                        gm.Player.SetCutsceneTakeoff(true);
                        gm.SetCustomCutsceneCamera(new Vector3(22f, 12f, -165f), gm.Player.transform.position);
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Patchwork Squadron, wheels up!", 3.2f);
                    }
                    else if (_briefingStep == 3)
                    {
                        gm.SetCustomCutsceneCamera(new Vector3(22f, 14f, -145f), gm.Player.transform.position);
                        if (_seq.BeatElapsed >= 19.2f || playerTf.position.y >= 32f)
                        {
                            gm.Player.SetCutsceneTakeoff(false);
                            gm.SetCustomCutsceneCamera(null, null);
                            SpawnWingmen(playerTf);
                            SpawnBalloons();
                            _seq.SetBeat(2, MissionMode.Combat, $"Shoot 8 Target Balloons ({gm.Player.Hint("Combat")})");
                        }
                    }
                    break;

                case 2: // 8 Balloons + 2 Side Sensor Buoys
                    int aliveBalloons = CountPrimaryAlive();
                    _seq.SetObjective($"Shoot calibration balloons ({8 - aliveBalloons}/8) | {gm.Player.Hint("Combat")}");
                    if (aliveBalloons == 0)
                    {
                        _waveStep = 0;
                        _seq.SaveCheckpoint(2, playerTf.position, playerTf.rotation, gm.Player.Speed, RunwayHpRemaining, gm.MissionTimer);
                        gm.TriggerCheckpointToast();
                        SpawnWave1Drones();
                        _seq.SetBeat(3, MissionMode.Combat, "Wave 1: Destroy 12 Korrin Scouts (+2 Jammer Drones scrambling radar)!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Twelve Korrin scouts inbound off the ridge! Two jammer drones are scrambling our radar! I am naming the lead Gerald.", 4.2f);
                    }
                    break;

                case 3: // Wave 1: Seems to Fail (Radar Jammed) -> Re-Hook
                    if (_waveStep == 0 && _seq.BeatElapsed >= 4.4f)
                    {
                        _waveStep = 1;
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "Radar is snow! Now your delivery truck is blind too, rookie!", 3.8f);
                    }
                    int aliveW1 = CountPrimaryAlive();
                    _seq.SetObjective($"Wave 1: Destroy Korrin scouts ({12 - aliveW1}/12)");
                    if (aliveW1 == 0)
                    {
                        _waveStep = 0;
                        SpawnWave2Ambush();
                        _seq.SetBeat(4, MissionMode.Combat, "Wave 2: Defend Anvil's fuel truck (10 attackers)!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "Ten bogeys diving on my fuel truck! Wait, how did you spot them through the jammer snow?!", 4.4f);
                    }
                    break;

                case 4: // Wave 2: Escalate 1 -> Teo Platform Two Leak
                    if (_waveStep == 0 && _seq.BeatElapsed >= 6.0f)
                    {
                        _waveStep = 1;
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Drenn, "Northern Garrison to Platform Two escort: keep the Valmoran tech alive. Nobody else can fix the town heaters.", 4.8f);
                        DialogueSystem.Instance.Enqueue(SpeakerId.Anvil, "Wait... Platform Two?! Pip, replay that burst! Did they say a Valmoran tech?!", 4.2f);
                    }
                    int aliveAmbush = CountPrimaryAlive();
                    _seq.SetObjective($"Wave 2: Protect Anvil's fuel truck ({10 - aliveAmbush}/10)");
                    if (aliveAmbush == 0)
                    {
                        _seq.SaveCheckpoint(4, playerTf.position, playerTf.rotation, gm.Player.Speed, RunwayHpRemaining, gm.MissionTimer);
                        gm.TriggerCheckpointToast();
                        gm.PlayerPlane.RepairMissingWithSalvage(Palette.PatchMismatched, 4);
                        SpawnWave3Bombers();
                        _seq.SetBeat(5, MissionMode.Combat, $"Wave 3: Stop 8 Bombers & 6 Escorts! Runway HP: {RunwayHpRemaining}/5");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Eight heavy bombers lining up from North and East! Five hits craters the strip. Intercept now!", 4.8f);
                    }
                    break;

                case 5: // Wave 3: 8 Bombers + 6 Escorts
                    for (int i = _waveTargets.Count - 1; i >= 0; i--)
                    {
                        var b = _waveTargets[i];
                        if (b == null || !b.IsAlive || !b.BomberDestination.HasValue) continue;
                        if (Vector3.Distance(b.transform.position, new Vector3(0f, 10f, -150f)) < 24f)
                        {
                            _runwayHits++;
                            b.gameObject.SetActive(false);
                            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, $"Asphalt hit! Runway integrity {RunwayHpRemaining}/5!", 2.8f);
                            if (_runwayHits >= 5)
                            {
                                _active = false;
                                _seq.StopMission();
                                gm.FailCampaignMission("RUNWAY DESTROYED\nThe highway strip took five hits.");
                                return;
                            }
                        }
                    }

                    int aliveW3 = CountPrimaryAlive();
                    _seq.SetObjective($"Wave 3: Stop bombers & escorts ({14 - aliveW3}/14) | Runway HP: {RunwayHpRemaining}/5");
                    if (aliveW3 == 0)
                    {
                        _seq.SaveCheckpoint(6, playerTf.position, playerTf.rotation, gm.Player.Speed, RunwayHpRemaining, gm.MissionTimer);
                        gm.TriggerCheckpointToast();
                        SpawnWave4Rebuilders();
                        _seq.SetBeat(6, MissionMode.Combat, "REVEAL: Destroy 4 Lattice Rebuilders & Command Craft!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Wait, the 04-17 core in your wing is pulsing in sync with those rebuilders! Use it to spot their exposed cores!", 5.0f);
                    }
                    break;

                case 6: // Wave 4: Reveal Mechanism + Payoff (Doubter's joke turned round!)
                    int aliveW4 = CountPrimaryAlive();
                    _seq.SetObjective($"REVEAL: Destroy Rebuilders & Command Craft ({9 - aliveW4}/9)");
                    if (aliveW4 == 0)
                    {
                        _seq.SetBeat(7, MissionMode.Cutscene, "MISSION 2 COMPLETE: THE DELIVERY TRUCK SAVED THE STRIP");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "That dead wasp in your wing tracked every rebuilder before our radar could. And that delivery truck just saved my tanker.", 5.0f);
                        DialogueSystem.Instance.Enqueue(SpeakerId.Varga, "Now we have a bigger problem. St. Orsa's hospital battery dies in twenty minutes, and four fuel trucks roll into total blackout.", 5.0f);
                    }
                    break;

                case 7: // Debrief Cutscene
                    if (_seq.BeatElapsed >= 10.2f)
                    {
                        _active = false;
                        _seq.StopMission();
                        gm.CompleteCampaignMission("MISSION 2 COMPLETE: HIGHWAY RUNWAY\nRunway defended. Teo's Platform Two leak uncovered.");
                    }
                    break;
            }
        }

        private int CountPrimaryAlive()
        {
            int count = 0;
            foreach (var t in _waveTargets) if (t != null && t.IsAlive && !t.isSideTarget) count++;
            return count;
        }

        private void SpawnWingmen(Transform playerTf)
        {
            foreach (var w in _wingmen) if (w != null) Destroy(w.gameObject);
            _wingmen.Clear();
            _wingmen.Add(PatchworkWingman.Spawn("Anvil", playerTf.position + new Vector3(-16f, 4f, -12f), new Vector3(-16f, 4f, -12f), Palette.PatchMismatched));
            _wingmen.Add(PatchworkWingman.Spawn("Varga", playerTf.position + new Vector3(16f, 4f, -12f), new Vector3(16f, 4f, -12f), Palette.EngineGlow));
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
            for (int i = 0; i < 8; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * (40f + i * 18f);
                var go = new GameObject($"Balloon_{i + 1}");
                go.transform.position = new Vector3(x, 48f + (i % 3) * 14f, -40f + i * 48f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.isBalloon = true;
                vt.maxShellHp = 18f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            for (int s = 0; s < 2; s++)
            {
                var buoy = new GameObject($"SensorBuoy_Side_{s + 1}");
                buoy.transform.position = new Vector3(s == 0 ? -160f : 160f, 155f, 140f);
                var vt = buoy.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.isBalloon = true;
                vt.isSideTarget = true;
                vt.maxShellHp = 22f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnWave1Drones()
        {
            ClearWaveTargets();
            for (int i = 0; i < 12; i++)
            {
                float ang = (i / 12f) * Mathf.PI * 2f;
                var go = new GameObject(i == 0 ? "Gerald" : $"KorrinScout_{i + 1}");
                go.transform.position = new Vector3(Mathf.Cos(ang) * 240f, 65f + (i % 3) * 16f, 160f + Mathf.Sin(ang) * 180f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.maxShellHp = 34f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            for (int j = 0; j < 2; j++)
            {
                var jam = new GameObject($"JammerDrone_{j + 1}");
                jam.transform.position = new Vector3(j == 0 ? -210f : 210f, 135f, 220f);
                var vt = jam.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.isSideTarget = true;
                vt.showRadarJam = true;
                vt.maxShellHp = 45f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnWave2Ambush()
        {
            ClearWaveTargets();
            for (int i = 0; i < 10; i++)
            {
                var go = new GameObject(i < 4 ? $"KorrinGunship_{i + 1}" : $"AmbushDrone_{i - 3}");
                go.transform.position = new Vector3((i - 4.5f) * 48f, 60f + (i % 2) * 18f, 240f + (i % 3) * 45f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.visualKind = i < 4 ? TargetVisualKind.AttackHelicopter : TargetVisualKind.HunterDrone;
                vt.maxShellHp = i < 4 ? 55f : 34f;
                vt.patrolRadius = 70f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnWave3Bombers()
        {
            ClearWaveTargets();
            for (int i = 0; i < 8; i++)
            {
                bool eastAxis = i >= 4;
                Vector3 spawnPos = eastAxis
                    ? new Vector3(440f + (i - 4) * 55f, 65f, -40f + (i - 4) * 55f)
                    : new Vector3((i - 1.5f) * 85f, 65f, 440f + i * 45f);
                var go = new GameObject($"KorrinBomber_{i + 1}");
                go.transform.position = spawnPos;
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.visualKind = TargetVisualKind.HeavyBomber;
                vt.maxShellHp = 75f;
                vt.patrolSpeed = 12f;
                vt.BomberDestination = new Vector3(0f, 10f, -150f);
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            for (int e = 0; e < 6; e++)
            {
                var go = new GameObject($"BomberEscort_{e + 1}");
                go.transform.position = new Vector3((e - 2.5f) * 65f, 80f, 360f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.maxShellHp = 36f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnWave4Rebuilders()
        {
            ClearWaveTargets();
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject($"LatticeRebuilder_{i + 1}");
                go.transform.position = new Vector3((i - 1.5f) * 110f, 85f, 220f + (i % 2) * 80f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = true;
                vt.maxShellHp = 55f;
                vt.coreHp = 35f;
                vt.rebuildDuration = 5.5f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            for (int f = 0; f < 4; f++)
            {
                var go = new GameObject($"StrikeFighter_{f + 1}");
                go.transform.position = new Vector3((f - 1.5f) * 75f, 75f, 170f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.maxShellHp = 45f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            var cmd = new GameObject("KorrinCommandCraft");
            cmd.transform.position = new Vector3(0f, 115f, 320f);
            var cmdVt = cmd.AddComponent<VoxelTarget>();
            cmdVt.isLatticeLinked = false;
            cmdVt.maxShellHp = 130f;
            _waveTargets.Add(cmdVt);
            GameLoopManager.Instance.Targets.Add(cmdVt);
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }
    }
}
