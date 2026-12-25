using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Mission 1: Night Freight (12-15 min target, Cargo plane, unarmed).
    /// World setup -> Takeoff -> 6-ring Freight Corridor -> Visible Korrin Boarding Pod Capture ->
    /// Siege Cruiser & Radar Stealth -> 3-stage Drone Pursuit (4->6->8) ->
    /// Near-death tailcone squeeze & 650m distant-ally supersonic rescue -> 04-17 Debrief.
    /// </summary>
    public class Mission1NightFreight : MonoBehaviour
    {
        private MissionSequencer _seq;
        private readonly List<GameObject> _rings = new();
        private readonly List<GameObject> _cityLights = new();
        private readonly List<GameObject> _boardingPods = new();
        private readonly List<GameObject> _droneSwarm = new();
        private readonly List<GameObject> _chargeOrbs = new();
        private readonly List<GameObject> _friendlyJets = new();
        private readonly List<Material> _pillarMats = new();

        private GameObject _redPlatform;
        private int _redPlatformIndex;
        private GameObject _enemyVessel;
        private int _ringsCleared;
        private float _blockSpawnTimer;
        private float _stealthTimer;
        private float _chaseTimer;
        private float _droneFireTimer;
        private int _chaseStage;
        private bool _wingClipTriggered;
        private bool _lineA, _lineB, _lineC;
        private int _rescueShot;
        private int _droneIntroShot;
        private int _dronesDestroyedInCutscene;
        private bool _blackoutLinePlayed;
        private bool _active;

        public IReadOnlyList<GameObject> ActiveRings => _rings;
        public IReadOnlyList<GameObject> DroneSwarm => _droneSwarm;
        public GameObject EnemyVessel => _enemyVessel;
        public GameObject RedPlatform => _redPlatform;

        public void Begin(MissionSequencer seq)
        {
            _seq = seq;
            _active = true;
            _ringsCleared = 0;
            _stealthTimer = 0f;
            _chaseTimer = 0f;
            _chaseStage = 0;
            _wingClipTriggered = false;

            CleanupProps();
            BuildGlowingCityWindows();

            var gm = GameLoopManager.Instance;
            gm.SetCutscenePillarFocus(null);
            gm.SetCutsceneDroneFocus(null);
            gm.SetCutsceneVesselFocus(null);
            gm.SetCutsceneFollowTarget(null, Vector3.zero, null);
            gm.SetCustomCutsceneCamera(null, null);
            gm.RadarDetectionPct = 0f;

            gm.PlayerPlane.BuildCargoFreighter();
            gm.Player.SetCargoHandling(true);
            gm.Player.ResetFlight(new Vector3(0f, 4.2f, -340f), Quaternion.identity, 0f);
            gm.SetIntroOverviewCamera(true);

            _seq.StartMission();
            _seq.SetBeat(0, MissionMode.Cutscene, "VALMORA: THE LATTICE POWERS EVERY HOME BELOW");
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Tower, "Freight Two-Six, cleared for night hop to District Four. Valmora tripled grid tariffs, so keep those backup batteries dry.", 5.0f);
            DialogueSystem.Instance.Enqueue(SpeakerId.Pip, "Two-Six, your flat is in Block Nine, right? Wait. Why are Korrin gunships massing north of the border?", 4.6f);
        }

        public void RestoreCheckpoint(MissionCheckpoint cp)
        {
            _active = true;
            var gm = GameLoopManager.Instance;
            gm.SetCutscenePillarFocus(null);
            gm.SetCutsceneDroneFocus(null);
            gm.SetCutsceneVesselFocus(null);
            gm.SetCutsceneFollowTarget(null, Vector3.zero, null);
            gm.SetCustomCutsceneCamera(null, null);
            gm.SetIntroOverviewCamera(false);
            gm.RadarDetectionPct = 0f;
            gm.MissionTimer = cp.SavedTimer;

            gm.Player.SetCargoHandling(true);
            gm.Player.ResetFlight(cp.PlayerPos, cp.PlayerRot, cp.PlayerSpeed);

            if (cp.BeatIndex <= 4)
            {
                _stealthTimer = 0f;
                SpawnEnemyVessel(cp.PlayerPos + Vector3.forward * 120f + Vector3.up * 110f);
                _seq.SetBeat(4, MissionMode.Play, "Stay below 45m radar ceiling & dodge Siege Cruiser bombs! (0/75s)");
            }
            else
            {
                _chaseTimer = 0f;
                _chaseStage = 0;
                _wingClipTriggered = false;
                if (_enemyVessel != null) Destroy(_enemyVessel);
                SpawnDroneSwarm(cp.PlayerPos - Vector3.forward * 55f + Vector3.up * 14f, 4);
                _seq.SetBeat(6, MissionMode.Play, "Evade Korrin Hunter Swarm below 42m! Stage 1/3");
            }
        }

        public void Cleanup()
        {
            _active = false;
            if (GameLoopManager.Instance != null)
            {
                GameLoopManager.Instance.SetCutscenePillarFocus(null);
                GameLoopManager.Instance.SetCutsceneDroneFocus(null);
                GameLoopManager.Instance.SetCutsceneVesselFocus(null);
                GameLoopManager.Instance.SetCutsceneFollowTarget(null, Vector3.zero, null);
                GameLoopManager.Instance.SetCustomCutsceneCamera(null, null);
                GameLoopManager.Instance.SetIntroOverviewCamera(false);
                GameLoopManager.Instance.RadarDetectionPct = 0f;
            }
            CleanupProps();
        }

        private void CleanupProps()
        {
            foreach (var r in _rings) if (r != null) Destroy(r);
            _rings.Clear();
            foreach (var l in _cityLights) if (l != null) Destroy(l);
            _cityLights.Clear();
            foreach (var p in _boardingPods) if (p != null) Destroy(p);
            _boardingPods.Clear();
            foreach (var d in _droneSwarm) if (d != null) Destroy(d);
            _droneSwarm.Clear();
            foreach (var o in _chargeOrbs) if (o != null) Destroy(o);
            _chargeOrbs.Clear();
            foreach (var f in _friendlyJets) if (f != null) Destroy(f);
            _friendlyJets.Clear();
            if (_enemyVessel != null) Destroy(_enemyVessel);
            for (int i = 0; i < 6; i++) CinematicVisuals.SetCitadelAlert(i, 0f);
        }

        private void BuildGlowingCityWindows()
        {
            // Collect all existing building window strips in the city so the blackout turns them off district-by-district
            foreach (var go in FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (go.name == "WinBand" || go.name == "ShopSign")
                    _cityLights.Add(go);
            }
        }

        private void SpawnLightRings()
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var ringMat = new Material(flat);
            ringMat.SetColor("_BaseColor", Palette.Hex("#E0FBFF"));
            ringMat.SetColor("_EmissionColor", Palette.EngineGlow * 3.6f);

            // Sweeping 10-ring freight corridor cleanly ABOVE rooftops across Harbor Channel & Valmora Skyline!
            Vector3[] ringCenters =
            {
                new(0f, 68f, 60f),
                new(125f, 98f, 260f),
                new(260f, 128f, 480f),
                new(180f, 132f, 760f),
                new(-60f, 118f, 980f),
                new(-340f, 116f, 880f),
                new(-440f, 122f, 600f),
                new(-250f, 102f, 320f),
                new(40f, 92f, 260f),
                new(160f, 115f, 520f)
            };

            for (int r = 0; r < ringCenters.Length; r++)
            {
                var ring = new GameObject($"LightRing_{r}");
                ring.transform.position = ringCenters[r];
                if (r + 1 < ringCenters.Length)
                    ring.transform.LookAt(ringCenters[r + 1]);

                for (int i = 0; i < 40; i++)
                {
                    float a = (i / 40f) * Mathf.PI * 2f;
                    var blk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blk.transform.SetParent(ring.transform, false);
                    blk.transform.localPosition = new Vector3(Mathf.Cos(a) * 20f, Mathf.Sin(a) * 20f, 0f);
                    blk.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                    blk.transform.localScale = new Vector3(2.4f, 3.6f, 2.0f);
                    Destroy(blk.GetComponent<Collider>());
                    blk.GetComponent<MeshRenderer>().sharedMaterial = ringMat;
                }
                _rings.Add(ring);
            }
        }

        private void Update()
        {
            if (!_active || _seq == null || !_seq.IsRunning) return;

            var gm = GameLoopManager.Instance;
            var playerTf = gm.Player.transform;

            switch (_seq.BeatIndex)
            {
                case 0: // World Setup Cutscene -> Beat 1: Takeoff
                    if (_seq.BeatElapsed >= 9.6f)
                    {
                        gm.SetIntroOverviewCamera(false);
                        _seq.SetBeat(1, MissionMode.Play, $"FTUE: {gm.Player.Hint("Takeoff")}");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Tower, "Disregard border noise, Two-Six. Climb above 28 meters and enter the six-ring freight corridor.", 4.2f);
                    }
                    break;

                case 1: // Takeoff -> Beat 2: 6-Ring Freight Corridor
                    _seq.SetObjective($"FTUE: {gm.Player.Hint("Takeoff")}");
                    if (playerTf.position.y >= 28f)
                    {
                        SpawnLightRings();
                        _seq.SetBeat(2, MissionMode.Play, $"FTUE: {gm.Player.Hint("Flight")} | Corridor Ring (0/6)");
                    }
                    break;

                case 2: // 10 Light Rings + Deep World/Valkyrie Wing Dialogue
                    string liveFtue = _ringsCleared == 0 ? gm.Player.Hint("Flight") :
                                      (_ringsCleared == 1 ? gm.Player.Hint("Boost") : "Follow the next beacon ring");
                    _seq.SetObjective($"FTUE: {liveFtue} | Corridor Ring ({_ringsCleared}/10)");

                    for (int i = _rings.Count - 1; i >= 0; i--)
                    {
                        if (_rings[i] == null) continue;
                        if (Vector3.Distance(playerTf.position, _rings[i].transform.position) < 24f)
                        {
                            Destroy(_rings[i]);
                            _rings.RemoveAt(i);
                            _ringsCleared++;

                            if (_ringsCleared == 1)
                                DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Tower, north apron is empty! Who moved Valkyrie Wing? All 41 alert fighters were sent south two hours ago!", 4.5f);
                            else if (_ringsCleared == 3)
                                DialogueSystem.Instance.ClearAndPlay(SpeakerId.Tower, "Dispatch logs carry Commander Varga's seal... and southern scramble bands are completely dead!", 4.4f);
                            else if (_ringsCleared == 5)
                                DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Two-Six, Korrin's northern towns rationed heat for two winters after our price hike. They are calling this a rescue.", 4.8f);
                            else if (_ringsCleared == 7)
                                DialogueSystem.Instance.ClearAndPlay(SpeakerId.Tower, "Regardless of politics, if those Lattice platforms go offline, three million people in Valmora freeze tonight!", 4.8f);
                            else if (_ringsCleared == 9)
                                DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Warning! Unidentified strike pods diving straight toward Citadel Three!", 4.0f);
                        }
                    }

                    if (_ringsCleared >= 10)
                    {
                        TriggerBlackoutCutscene();
                    }
                    break;

                case 3: // Visible Korrin Boarding Pod Capture -> Blackout
                    // Animate boarding pods diving into the citadel
                    if (_redPlatform != null)
                    {
                        foreach (var pod in _boardingPods)
                        {
                            if (pod != null)
                                pod.transform.position = Vector3.MoveTowards(pod.transform.position, _redPlatform.transform.position + Vector3.up * 16f, 55f * Time.deltaTime);
                        }
                    }

                    float redT = Mathf.Clamp01((_seq.BeatElapsed - 1.2f) / 3.0f);
                    CinematicVisuals.SetCitadelAlert(_redPlatformIndex, redT);
                    Color pillarCol = Color.Lerp(Palette.EngineGlow, Palette.LatticeCore, redT);
                    foreach (var m in _pillarMats)
                    {
                        if (m.HasProperty("_AlertGlow")) m.SetFloat("_AlertGlow", redT);
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", pillarCol);
                        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", pillarCol * 2.4f);
                    }
                    if (_redPlatform != null)
                    {
                        foreach (var l in _redPlatform.GetComponentsInChildren<Light>())
                        {
                            l.color = Color.Lerp(Palette.EngineGlow, Palette.Hex("#FF4A1A"), redT);
                            l.intensity = Mathf.Lerp(90f, 185f, redT);
                        }
                    }

                    if (!_blackoutLinePlayed && _seq.BeatElapsed >= 2.2f)
                    {
                        _blackoutLinePlayed = true;
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Tower, "Boarding pods on Citadel Three! They are hijacking the repair relays! We lost the grid, District Four is dark!", 5.0f);
                    }

                    int darkIdx = Mathf.FloorToInt(Mathf.Clamp01((_seq.BeatElapsed - 2.0f) / 4.2f) * _cityLights.Count);
                    for (int i = 0; i < Mathf.Min(darkIdx, _cityLights.Count); i++)
                    {
                        if (_cityLights[i] != null && _cityLights[i].activeSelf)
                            _cityLights[i].SetActive(false);
                    }

                    if (_seq.BeatElapsed >= 7.5f)
                    {
                        gm.SetCutscenePillarFocus(null);
                        SpawnEnemyVessel(playerTf.position + playerTf.forward * 140f + Vector3.up * 115f);
                        gm.SetCutsceneVesselFocus(_enemyVessel.transform);
                        _blockSpawnTimer = 0.1f;
                        _seq.SetBeat(4, MissionMode.Cutscene, "KORRIN SIEGE CRUISER OVERHEAD!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Unidentified Valmoran freighter, climb out of the bomb corridor! Korrin Siege Cruiser overhead!", 4.5f);
                    }
                    break;

                case 4: // Siege Cruiser Arrival Cutscene -> Checkpoint 1 + Radar Stealth & Bomb Dodge
                    UpdateVesselPursuit(playerTf);
                    _blockSpawnTimer -= Time.deltaTime;
                    if (_blockSpawnTimer <= 0f)
                    {
                        _blockSpawnTimer = 0.35f;
                        SpawnFireFromVessel();
                    }
                    if (_seq.BeatElapsed >= 4.6f)
                    {
                        gm.SetCutsceneVesselFocus(null);
                        _stealthTimer = 0f;
                        _lineA = _lineB = false;
                        _seq.SaveCheckpoint(5, playerTf.position, playerTf.rotation, gm.Player.Speed, 0, gm.MissionTimer);
                        gm.TriggerCheckpointToast();
                        _seq.SetBeat(5, MissionMode.Play, "Evade Siege Cruiser bombs and stay below 45m radar ceiling!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Drenn, "Cruiser Lead, hold fire on housing blocks. We came for the grid, not a slaughter.", 4.2f);
                    }
                    break;

                case 5: // 140s Siege Cruiser Evasion + Radar Ceiling Stealth (NO timer shown!)
                    UpdateVesselPursuit(playerTf);
                    _stealthTimer += Time.deltaTime;
                    _blockSpawnTimer -= Time.deltaTime;
                    if (_blockSpawnTimer <= 0f)
                    {
                        _blockSpawnTimer = 0.42f;
                        SpawnFireFromVessel();
                    }

                    if (!_lineA && _stealthTimer >= 45f)
                    {
                        _lineA = true;
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Tell that to Ninth Street! Thermal fires are spreading across District Four, keep weaving, Two-Six!", 4.4f);
                    }
                    if (!_lineB && _stealthTimer >= 95f)
                    {
                        _lineB = true;
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Hold out a little longer, freighter. I am scrambling every flyable wreck we have left!", 4.4f);
                    }

                    if (playerTf.position.y > 65f)
                        gm.RadarDetectionPct = Mathf.Min(100f, gm.RadarDetectionPct + 22f * Time.deltaTime);
                    else
                        gm.RadarDetectionPct = Mathf.Max(0f, gm.RadarDetectionPct - 30f * Time.deltaTime);

                    if (gm.RadarDetectionPct >= 100f)
                    {
                        gm.RadarDetectionPct = 0f;
                        gm.PlayerPlane.DamageAtWorldPoint(playerTf.position + playerTf.right * 2f, 2);
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Radar lock! Flak hit on your wing! Stay under 65 meters!", 3.6f);
                    }

                    _seq.SetObjective("Evade the Siege Cruiser and stay below 65m radar ceiling");
                    if (_stealthTimer >= 140f)
                    {
                        gm.RadarDetectionPct = 0f;
                        if (_enemyVessel != null) Destroy(_enemyVessel);
                        SpawnDroneSwarm(playerTf.position - playerTf.forward * 75f + Vector3.up * 20f, 4);
                        _droneIntroShot = 0;
                        // Shot A: Dramatic side-tracking shot locked on the 4 Korrin Hunter Drones banking down behind Kite!
                        gm.SetCutsceneFollowTarget(_droneSwarm[0].transform, new Vector3(14f, 6f, -18f), playerTf);
                        _seq.SetBeat(6, MissionMode.Cutscene, "KORRIN HUNTER SWARM INBOUND!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Four Korrin hunter drones dropping in on your six! Watch their red visors!", 4.4f);
                    }
                    break;

                case 6: // 2-Shot Cinematic Drone Swarm Arrival Cutscene -> Checkpoint 2 + 3-Stage Pursuit
                    UpdateSwarmPositions(playerTf, 24f, 36f);
                    if (_droneIntroShot == 0 && _seq.BeatElapsed >= 3.4f)
                    {
                        _droneIntroShot = 1;
                        // Shot B: Reverse camera ahead of Kite's nose looking back at the full swarm locking onto your tailcone!
                        gm.SetCutsceneFollowTarget(null, Vector3.zero, null);
                        gm.SetCutsceneDroneFocus(_droneSwarm[0].transform);
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "They are locking onto our freighter! Drop low between the towers and use flares to break lock!", 4.2f);
                    }
                    if (_seq.BeatElapsed >= 7.0f)
                    {
                        gm.SetCutsceneFollowTarget(null, Vector3.zero, null);
                        gm.SetCutsceneDroneFocus(null);
                        _chaseTimer = 0f;
                        _chaseStage = 1;
                        _lineA = _lineB = _lineC = false;
                        _droneFireTimer = 2.6f;
                        _seq.SaveCheckpoint(7, playerTf.position, playerTf.rotation, gm.Player.Speed, 0, gm.MissionTimer);
                        gm.TriggerCheckpointToast();
                        _seq.SetBeat(7, MissionMode.Play, "Stay in control and stay alive below 62m until help arrives!");
                    }
                    break;

                case 7: // 3-Stage Escalating Drone Pursuit (165s / 2m 45s total, NO countdown timer shown!)
                    _chaseTimer += Time.deltaTime;
                    if (_chaseStage == 1 && _chaseTimer >= 52f)
                    {
                        _chaseStage = 2;
                        AddDronesToSwarm(playerTf, 2);
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Two more hunters dropping in! Wait, look at that bank angle between the towers. Who taught this pilot?", 4.4f);
                    }
                    if (!_wingClipTriggered && _chaseTimer >= 86f)
                    {
                        _wingClipTriggered = true;
                        gm.PlayerPlane.DamageAtWorldPoint(playerTf.position + playerTf.right * 3f, 4);
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "Right wing clipped! Whoever is flying that box, hold together, interceptors are launching from Highway Nine!", 4.4f);
                    }
                    if (_chaseStage == 2 && _chaseTimer >= 112f)
                    {
                        _chaseStage = 3;
                        AddDronesToSwarm(playerTf, 2);
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Eight drones closing to knife range! Stay below the rooftops, Patchwork Lead is pushing full afterburner!", 4.4f);
                    }
                    if (!_lineC && _chaseTimer >= 135f)
                    {
                        _lineC = true;
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "We see your smoke trail over District Four! Hang on, thirty seconds out!", 4.0f);
                    }

                    float dist = _chaseStage == 3 ? Mathf.Lerp(26f, 14f, (_chaseTimer - 112f) / 53f) : 34f;
                    UpdateSwarmPursuitAI(playerTf, dist, _chaseStage >= 2);

                    // Periodic missile lock warning from the chasing drones (flares R/X break lock!)
                    if (!gm.Player.IsLockedOnByEnemy && Mathf.FloorToInt(_chaseTimer) % 28 == 26)
                    {
                        gm.Player.IsLockedOnByEnemy = true;
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, $"Missile lock on freighter! Pop flares ({gm.Player.Hint("Flare")}) or bank hard!", 3.4f);
                    }

                    _droneFireTimer -= Time.deltaTime;
                    if (_droneFireTimer <= 0f && _droneSwarm.Count > 0)
                    {
                        _droneFireTimer = _chaseStage == 3 ? 2.4f : 3.2f;
                        var shooter = _droneSwarm[Random.Range(0, _droneSwarm.Count)];
                        if (shooter != null)
                            FireDroneAttack(shooter.transform.position, playerTf.position + playerTf.forward * 10f + Random.insideUnitSphere * 6.5f);
                    }

                    _seq.SetObjective($"Stay in control and stay alive below 62m until help arrives! ({gm.Player.Hint("Flare")} Flare)");
                    if (_chaseTimer >= 165f)
                    {
                        StartNearDeathRescueCutscene(playerTf);
                    }
                    break;

                case 8: // Dynamic Tracking Rescue Cutscene:
                        // 0-5s: Drones weave behind Kite, firing & charging small red nose emitters ->
                        // 5-10s: Cut to FOLLOW CAMERA on the 2 friendly jets screaming in ->
                        // 10-20s: Real dogfight! Drones evade and shoot back at allies while allies fire missiles & guns!
                    UpdateSwarmPursuitAI(playerTf, 13f, true);

                    float orbScale = Mathf.Lerp(0.18f, 0.42f, Mathf.Clamp01(_seq.BeatElapsed / 5.0f));
                    foreach (var orb in _chargeOrbs)
                    {
                        if (orb != null && orb.activeInHierarchy)
                            orb.transform.localScale = Vector3.one * orbScale;
                    }

                    if (_rescueShot == 0 && _seq.BeatElapsed >= 5.0f)
                    {
                        _rescueShot = 1;
                        SpawnFriendlyRescueJets(playerTf);
                        gm.SetCutsceneDroneFocus(null);
                        gm.SetCutsceneFollowTarget(_friendlyJets[0].transform, new Vector3(10f, 5f, -22f), _droneSwarm[0].transform);
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Hold your line, Freight Two-Six! Patchwork Lead, cleared hot, burners to the wall!", 4.6f);
                    }
                    else if (_rescueShot == 1 && _seq.BeatElapsed >= 10.2f)
                    {
                        _rescueShot = 2;
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "They are breaking and returning fire! Weapons free, splash those hunters!", 4.0f);
                    }

                    for (int i = 0; i < _friendlyJets.Count; i++)
                    {
                        var jet = _friendlyJets[i];
                        if (jet == null) continue;
                        var targetDrone = _dronesDestroyedInCutscene < _droneSwarm.Count ? _droneSwarm[_dronesDestroyedInCutscene] : null;
                        Vector3 desiredPos = targetDrone != null && targetDrone.activeSelf
                            ? targetDrone.transform.position - targetDrone.transform.forward * 24f + Vector3.right * (i == 0 ? -12f : 12f) + Vector3.up * 6f
                            : playerTf.position - playerTf.forward * 14f + playerTf.right * (i == 0 ? -13f : 13f) + Vector3.up * 4f;

                        float spd = _seq.BeatElapsed < 13.0f ? 140f : 65f;
                        jet.transform.position = Vector3.MoveTowards(jet.transform.position, desiredPos, spd * Time.deltaTime);

                        if (targetDrone != null && targetDrone.activeSelf)
                        {
                            jet.transform.LookAt(targetDrone.transform.position);
                            // Allies fire cyan tracers & drones fire red bolts BACK at the allies!
                            if (Mathf.FloorToInt(_seq.BeatElapsed * 6f) != Mathf.FloorToInt((_seq.BeatElapsed - Time.deltaTime) * 6f))
                            {
                                FireFriendlyTracer(jet.transform.position, targetDrone.transform.position);
                                if (_seq.BeatElapsed > 9.5f)
                                    FireDroneAttack(targetDrone.transform.position, jet.transform.position);
                            }
                        }
                        else
                        {
                            jet.transform.rotation = Quaternion.Slerp(jet.transform.rotation, playerTf.rotation, 4f * Time.deltaTime);
                        }
                    }

                    int targetKills = Mathf.FloorToInt((_seq.BeatElapsed - 9.8f) / 1.25f);
                    while (_dronesDestroyedInCutscene < targetKills && _dronesDestroyedInCutscene < _droneSwarm.Count)
                    {
                        var d = _droneSwarm[_dronesDestroyedInCutscene];
                        if (d != null)
                        {
                            SpawnDroneExplosion(d.transform.position);
                            d.SetActive(false);
                        }
                        _dronesDestroyedInCutscene++;
                        if (_dronesDestroyedInCutscene < _droneSwarm.Count && _droneSwarm[_dronesDestroyedInCutscene] != null && _friendlyJets.Count > 0)
                            gm.SetCutsceneFollowTarget(_friendlyJets[0].transform, new Vector3(12f, 6f, -24f), _droneSwarm[_dronesDestroyedInCutscene].transform);
                    }

                    if (_seq.BeatElapsed >= 21.0f)
                    {
                        gm.SetCutsceneFollowTarget(null, Vector3.zero, null);
                        gm.SetCutsceneDroneFocus(null);
                        gm.PlayerPlane.AttachEmbeddedDrone();
                        _seq.SetBeat(9, MissionMode.Cutscene, "DEBRIEF: WHAT WE LOST, AND WHAT COMES NEXT");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Korrin seized the Lattice overnight. Valmora's grid is dark, and 41 of our alert pilots never made it off the ground.", 5.0f);
                        DialogueSystem.Instance.Enqueue(SpeakerId.Varga, "Wait, the drone lodged in your wing is humming a 04-17 pulse. We are bolting fighter wings onto your cockpit tonight. Tomorrow, you fly.", 5.4f);
                    }
                    break;

                case 9: // Debrief Complete
                    if (_seq.BeatElapsed >= 10.6f)
                    {
                        _active = false;
                        _seq.StopMission();
                        gm.CompleteCampaignMission(
                            "MISSION 1 COMPLETE: NIGHT FREIGHT\n" +
                            "Lost: Valmora's grid & 41 alert fighters.\n" +
                            "Mystery: Drone core in wing pulsing 04-17.");
                    }
                    break;
            }
        }

        private void StartNearDeathRescueCutscene(Transform playerTf)
        {
            _rescueShot = 0;
            _dronesDestroyedInCutscene = 0;
            foreach (var o in _chargeOrbs) if (o != null) Destroy(o);
            _chargeOrbs.Clear();

            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var orbMat = new Material(flat);
            orbMat.SetColor("_BaseColor", Palette.LatticeCore);
            orbMat.SetColor("_EmissionColor", Palette.LatticeCore * 3.5f);

            foreach (var d in _droneSwarm)
            {
                if (d == null || !d.activeSelf) continue;
                var orb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                orb.transform.SetParent(d.transform, false);
                orb.transform.localPosition = new Vector3(0f, 0f, 1.8f);
                orb.transform.localScale = Vector3.one * 0.8f;
                Destroy(orb.GetComponent<Collider>());
                orb.GetComponent<MeshRenderer>().sharedMaterial = orbMat;
                _chargeOrbs.Add(orb);
            }

            // Dynamic camera riding ahead of Kite's nose looking straight back at the charging drones!
            GameLoopManager.Instance.SetCutsceneFollowTarget(
                playerTf,
                new Vector3(7f, 4f, 18f),
                _droneSwarm.Count > 0 ? _droneSwarm[0].transform : playerTf);

            _seq.SetBeat(8, MissionMode.Cutscene, "DANGER CLOSE: DRONES CHARGING FATAL VOLLEY!");
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Kite! Eight drones locked onto your tailcone, they are charging a fatal volley!", 4.5f);
        }

        private void TriggerBlackoutCutscene()
        {
            _blackoutLinePlayed = false;
            _pillarMats.Clear();
            _boardingPods.Clear();
            _seq.SetBeat(3, MissionMode.Cutscene, "KORRIN BOARDING PODS SEIZING CITADEL THREE!");
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Drenn, "Korrin Strike Lead to boarding pods: latch the override transponders. Two winters in the dark end tonight.", 4.2f);

            var playerTf = GameLoopManager.Instance.Player.transform;
            float bestDist = float.MaxValue;
            _redPlatform = null;
            for (int i = 0; i < 6; i++)
            {
                var p = GameObject.Find($"LatticePlatform_{i}");
                if (p == null) continue;
                float d = Vector3.Distance(playerTf.position, p.transform.position);
                if (d < bestDist) { bestDist = d; _redPlatform = p; _redPlatformIndex = i; }
            }

            if (_redPlatform != null)
            {
                GameLoopManager.Instance.SetCutscenePillarFocus(_redPlatform.transform);
                foreach (var mr in _redPlatform.GetComponentsInChildren<MeshRenderer>())
                    _pillarMats.Add(mr.material);

                // Spawn 3 physical Korrin Boarding Pods diving into the platform
                Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Unlit");
                var podMat = new Material(flat);
                podMat.SetColor("_BaseColor", Palette.LatticeCore);
                podMat.SetColor("_EmissionColor", Palette.LatticeCore * 2.6f);
                for (int i = 0; i < 3; i++)
                {
                    var pod = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    pod.name = $"KorrinBoardingPod_{i}";
                    pod.transform.position = _redPlatform.transform.position + new Vector3((i - 1) * 16f, 95f, (i - 1) * 12f);
                    pod.transform.localScale = new Vector3(4f, 9f, 4f);
                    Destroy(pod.GetComponent<Collider>());
                    pod.GetComponent<MeshRenderer>().sharedMaterial = podMat;
                    _boardingPods.Add(pod);
                }
            }
        }

        private void SpawnEnemyVessel(Vector3 pos)
        {
            if (_enemyVessel != null) Destroy(_enemyVessel);
            _enemyVessel = new GameObject("KorrinSiegeCruiser");
            _enemyVessel.transform.position = pos;
            var cruiser = MicroVoxelHeroModels.AttachMesh(_enemyVessel.transform, "SiegeCruiserHull", MicroVoxelHeroModels.BuildSiegeCruiserMesh());
            cruiser.transform.localScale = Vector3.one * 1.45f;
        }

        private void UpdateVesselPursuit(Transform playerTf)
        {
            if (_enemyVessel == null) return;
            Vector3 overhead = playerTf.position + playerTf.forward * 55f + Vector3.up * 105f;
            _enemyVessel.transform.position = Vector3.MoveTowards(_enemyVessel.transform.position, overhead, 42f * Time.deltaTime);
            _enemyVessel.transform.rotation = Quaternion.Slerp(_enemyVessel.transform.rotation,
                Quaternion.LookRotation(playerTf.forward, Vector3.up), 2f * Time.deltaTime);
        }

        private void SpawnFireFromVessel()
        {
            Vector3 dropOrigin = _enemyVessel != null
                ? _enemyVessel.transform.position + new Vector3(Random.Range(-36f, 36f), -14f, Random.Range(-36f, 36f))
                : GameLoopManager.Instance.Player.transform.position + Vector3.up * 80f;

            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var blk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blk.transform.position = dropOrigin;
            blk.transform.localScale = Vector3.one * Random.Range(4.5f, 7.5f);
            var mat = new Material(flat);
            mat.SetColor("_BaseColor", Palette.LatticeCore);
            mat.SetColor("_EmissionColor", Palette.LatticeCore * 2.2f);
            blk.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var rb = blk.AddComponent<Rigidbody>();
            rb.mass = 10f;
            blk.AddComponent<CruiserBomb>();
            Destroy(blk, 7f);
        }

        private void SpawnDroneSwarm(Vector3 center, int count)
        {
            foreach (var d in _droneSwarm) if (d != null) Destroy(d);
            _droneSwarm.Clear();
            AddDronesToSwarmAt(center, count);
        }

        private void AddDronesToSwarm(Transform playerTf, int count)
        {
            AddDronesToSwarmAt(playerTf.position - playerTf.forward * 55f + Vector3.up * 18f, count);
        }

        private void AddDronesToSwarmAt(Vector3 center, int count)
        {
            Mesh droneMesh = MicroVoxelHeroModels.BuildKorrinHunterDroneMesh();
            for (int i = 0; i < count; i++)
            {
                var d = new GameObject($"KorrinDrone_{_droneSwarm.Count}");
                d.transform.position = center + new Vector3((i - 1.5f) * 10f, (i % 2) * 4f, -Mathf.Abs(i - 1.5f) * 6f);
                MicroVoxelHeroModels.AttachMesh(d.transform, "DroneMesh", droneMesh);
                _droneSwarm.Add(d);
            }
        }

        private void UpdateSwarmPursuitAI(Transform playerTf, float baseDist, bool aggressiveWeave)
        {
            for (int i = 0; i < _droneSwarm.Count; i++)
            {
                var d = _droneSwarm[i];
                if (d == null || !d.activeSelf) continue;
                float t = Time.time * (aggressiveWeave ? 2.4f : 1.5f) + i * 1.7f;
                float lateral = Mathf.Sin(t) * (aggressiveWeave ? 16f : 10f) + (i - (_droneSwarm.Count - 1) * 0.5f) * 4.5f;
                float vertical = Mathf.Cos(t * 0.8f) * 5.5f + 3.5f;
                float surge = Mathf.Sin(t * 0.6f) * 8f;

                Vector3 interceptPoint = playerTf.position - playerTf.forward * (baseDist + surge) + playerTf.right * lateral + Vector3.up * vertical;
                Vector3 toTarget = interceptPoint - d.transform.position;
                float pursueSpeed = Mathf.Clamp(toTarget.magnitude * 2.2f, 34f, 68f);

                if (toTarget.sqrMagnitude > 0.1f)
                {
                    Quaternion desiredRot = Quaternion.LookRotation(toTarget.normalized);
                    d.transform.rotation = Quaternion.Slerp(d.transform.rotation, desiredRot, 5f * Time.deltaTime);
                }
                d.transform.position += d.transform.forward * (pursueSpeed * Time.deltaTime);
            }
        }

        private void UpdateSwarmPositions(Transform playerTf, float backDist, float speed) =>
            UpdateSwarmPursuitAI(playerTf, backDist, false);

        private void FireFriendlyTracer(Vector3 from, Vector3 to)
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var bolt = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bolt.transform.position = from;
            Vector3 dir = (to - from).normalized;
            bolt.transform.rotation = Quaternion.LookRotation(dir);
            bolt.transform.localScale = new Vector3(0.55f, 0.55f, 7f);
            Destroy(bolt.GetComponent<Collider>());
            var mat = new Material(flat);
            mat.SetColor("_BaseColor", Palette.EngineGlow);
            mat.SetColor("_EmissionColor", Palette.EngineGlow * 3.0f);
            bolt.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var rb = bolt.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearVelocity = dir * 210f;
            Destroy(bolt, 0.7f);
        }

        private void SpawnFriendlyRescueJets(Transform playerTf)
        {
            foreach (var f in _friendlyJets) if (f != null) Destroy(f);
            _friendlyJets.Clear();

            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var hullMat = new Material(flat); hullMat.SetColor("_BaseColor", Palette.HullPrimary);
            var glowMat = new Material(flat); glowMat.SetColor("_BaseColor", Palette.EngineGlow); glowMat.SetColor("_EmissionColor", Palette.EngineGlow * 3.0f);
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

            for (int i = 0; i < 2; i++)
            {
                var jet = new GameObject($"PatchworkJet_{i}");
                // Spawn 650m away at high altitude so player watches them streak in at supersonic speed!
                jet.transform.position = playerTf.position + playerTf.forward * 650f + Vector3.up * 220f + playerTf.right * (i == 0 ? -75f : 75f);
                for (int z = -2; z <= 2; z++)
                {
                    var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    b.transform.SetParent(jet.transform, false);
                    b.transform.localPosition = new Vector3(0f, 0f, z * 1.6f);
                    b.transform.localScale = Vector3.one * 1.6f;
                    Destroy(b.GetComponent<Collider>());
                    b.GetComponent<MeshRenderer>().sharedMaterial = z == -2 ? glowMat : hullMat;
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    w.transform.SetParent(jet.transform, false);
                    w.transform.localPosition = new Vector3(side * 1.8f, 0f, -0.4f);
                    w.transform.localScale = Vector3.one * 1.6f;
                    Destroy(w.GetComponent<Collider>());
                    w.GetComponent<MeshRenderer>().sharedMaterial = hullMat;
                }
                var tr = jet.AddComponent<TrailRenderer>();
                tr.time = 1.4f;
                tr.startWidth = 0.8f;
                tr.endWidth = 0.05f;
                tr.sharedMaterial = new Material(unlit) { color = Palette.EngineGlow };
                _friendlyJets.Add(jet);
            }
        }

        private void SpawnDroneExplosion(Vector3 pos)
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(flat);
            mat.SetColor("_BaseColor", Palette.LatticeCore);
            mat.SetColor("_EmissionColor", Palette.LatticeCore * 2.4f);

            for (int i = 0; i < 8; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.transform.position = pos;
                p.transform.localScale = Vector3.one * 1.4f;
                Destroy(p.GetComponent<Collider>());
                p.GetComponent<MeshRenderer>().sharedMaterial = mat;
                var rb = p.AddComponent<Rigidbody>();
                rb.AddForce(Random.onUnitSphere * 22f, ForceMode.VelocityChange);
                Destroy(p, 2.2f);
            }
        }

        private void FireDroneAttack(Vector3 origin, Vector3 aimPoint)
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Shader trailShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Vector3 dir = (aimPoint - origin).normalized;

            var missile = new GameObject("EnemyDroneMissile");
            missile.transform.position = origin;
            missile.transform.rotation = Quaternion.LookRotation(dir);

            var bodyMat = new Material(flat); bodyMat.SetColor("_BaseColor", Palette.HullPrimary);
            var tipMat = new Material(flat); tipMat.SetColor("_BaseColor", Palette.LatticeCore); tipMat.SetColor("_EmissionColor", Palette.LatticeCore * 2.8f);
            var flameMat = new Material(flat); flameMat.SetColor("_BaseColor", Palette.TargetAccent); flameMat.SetColor("_EmissionColor", Palette.TargetAccent * 3.5f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(missile.transform, false);
            body.transform.localScale = new Vector3(0.42f, 0.42f, 2.8f);
            Destroy(body.GetComponent<Collider>());
            body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;

            var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            head.transform.SetParent(missile.transform, false);
            head.transform.localPosition = new Vector3(0f, 0f, 1.6f);
            head.transform.localScale = new Vector3(0.36f, 0.36f, 0.85f);
            Destroy(head.GetComponent<Collider>());
            head.GetComponent<MeshRenderer>().sharedMaterial = tipMat;

            var flame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flame.transform.SetParent(missile.transform, false);
            flame.transform.localPosition = new Vector3(0f, 0f, -1.65f);
            flame.transform.localScale = new Vector3(0.38f, 0.38f, 0.9f);
            Destroy(flame.GetComponent<Collider>());
            flame.GetComponent<MeshRenderer>().sharedMaterial = flameMat;

            // Thick unmistakable smoke & orange rocket exhaust trail so player sees incoming attacks clearly!
            var tr = missile.AddComponent<TrailRenderer>();
            tr.time = 1.15f;
            tr.startWidth = 0.68f;
            tr.endWidth = 1.25f;
            tr.sharedMaterial = new Material(trailShader);
            tr.startColor = new Color(1.0f, 0.45f, 0.16f, 0.92f);
            tr.endColor = new Color(0.75f, 0.25f, 0.22f, 0.0f);

            var proj = missile.AddComponent<DroneBolt>();
            proj.Velocity = dir * 88f;
        }
    }

    public class DroneBolt : MonoBehaviour
    {
        public Vector3 Velocity;
        private float _life = 2.8f;

        private void Update()
        {
            _life -= Time.deltaTime;
            if (_life <= 0f) { Destroy(gameObject); return; }
            transform.position += Velocity * Time.deltaTime;

            var gm = GameLoopManager.Instance;
            if (gm != null && gm.PlayerPlane != null && !gm.PlayerPlane.IsDestroyed)
            {
                if (Vector3.Distance(transform.position, gm.Player.transform.position) < 3.4f)
                {
                    // 50% further reduced chase damage: armored C-130 absorbs ~78% of grazing hits; only ~22% chip 1 cell
                    if (Random.value < 0.22f)
                        gm.PlayerPlane.DamageAtWorldPoint(transform.position, 1);
                    Destroy(gameObject);
                }
            }
        }
    }

    /// <summary>
    /// Siege Cruiser incendiary bomb: splashes water on ocean impact, shatters city buildings/towers,
    /// and damages Kite on direct/near hit.
    /// </summary>
    public class CruiserBomb : MonoBehaviour
    {
        private bool _detonated;

        private void Update()
        {
            if (_detonated) return;

            var gm = GameLoopManager.Instance;
            if (gm != null && gm.PlayerPlane != null && !gm.PlayerPlane.IsDestroyed && gm.Player.ControlAllowed)
            {
                if (Vector3.Distance(transform.position, gm.Player.transform.position) < 10.5f)
                {
                    _detonated = true;
                    gm.PlayerPlane.DamageAtWorldPoint(transform.position, 2);
                    SpawnImpactBurst(transform.position, Palette.LatticeCore, 12, 24f);
                    SpawnImpactBurst(transform.position, Palette.PatchMismatched, 8, 16f);
                    DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Close blast! Hull took shrapnel from the cruiser bomb!", 2.4f);
                    Destroy(gameObject);
                    return;
                }
            }

            // Ocean splash
            if (transform.position.y <= 2.5f)
            {
                _detonated = true;
                SpawnImpactBurst(new Vector3(transform.position.x, 2.5f, transform.position.z), Palette.EngineGlow, 12, 24f, true);
                Destroy(gameObject);
                return;
            }

            // Building / surrounding structure visible fire & blackout damage!
            Collider[] hits = Physics.OverlapSphere(transform.position, 7.5f);
            foreach (var h in hits)
            {
                if (h.gameObject == gameObject) continue;
                if (h.GetComponent<VoxelTarget>() != null) continue;
                if (h.GetComponent<CruiserBomb>() != null) continue;
                _detonated = true;

                // Visibly knock out lights on any ValmoraBuilding hit by the Siege Cruiser!
                var parentBldg = h.transform.parent;
                if (h.gameObject.name == "BuildingShell" && parentBldg != null)
                {
                    var winBand = parentBldg.Find("WinBand");
                    if (winBand != null) winBand.gameObject.SetActive(false);
                    SpawnImpactBurst(transform.position, Palette.HullSecondary, 10, 26f, true);
                    SpawnImpactBurst(transform.position, Palette.LatticeCore, 8, 20f);
                }
                else
                {
                    SpawnImpactBurst(transform.position, Palette.PatchMismatched, 10, 22f);
                }
                Destroy(gameObject);
                return;
            }
        }

        private void SpawnImpactBurst(Vector3 pos, Color col, int count, float force, bool upwardSplash = false)
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(flat);
            mat.SetColor("_BaseColor", col);
            if (!upwardSplash) mat.SetColor("_EmissionColor", col * 1.8f);

            for (int i = 0; i < count; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.transform.position = pos + Random.insideUnitSphere * 1.5f;
                p.transform.localScale = Vector3.one * Random.Range(1.4f, 2.6f);
                Destroy(p.GetComponent<Collider>());
                p.GetComponent<MeshRenderer>().sharedMaterial = mat;
                var rb = p.AddComponent<Rigidbody>();
                Vector3 vel = upwardSplash
                    ? new Vector3(Random.Range(-10f, 10f), Random.Range(14f, force), Random.Range(-10f, 10f))
                    : Random.onUnitSphere * force;
                rb.AddForce(vel, ForceMode.VelocityChange);
                Destroy(p, 1.8f);
            }
        }
    }
}
