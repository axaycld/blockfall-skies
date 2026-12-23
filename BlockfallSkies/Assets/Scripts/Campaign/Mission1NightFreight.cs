using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Mission 1: Night Freight (Cargo plane, no weapons).
    /// Beats: 0 Cruise Cutscene -> 1 Three Light Rings -> 2 Blackout Cutscene ->
    /// 3 Dodge Falling Blocks -> 4 Drone Rooftop Chase -> 5 Wing Clip & Highway Landing.
    /// </summary>
    public class Mission1NightFreight : MonoBehaviour
    {
        private MissionSequencer _seq;
        private readonly List<GameObject> _rings = new();
        private readonly List<GameObject> _cityLights = new();
        private GameObject _redPlatform;
        private GameObject _enemyVessel;
        private readonly List<GameObject> _droneSwarm = new();
        private readonly List<GameObject> _friendlyJets = new();
        private readonly List<Material> _pillarMats = new();
        private bool _blackoutLinePlayed;
        private int _dronesDestroyedInCutscene;
        private int _ringsCleared;
        private float _blockSpawnTimer;
        private float _rooftopStayTimer;
        private float _droneFireTimer;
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
            _rooftopStayTimer = 0f;

            CleanupProps();
            BuildGlowingCityWindows();

            var gm = GameLoopManager.Instance;
            gm.SetCutscenePillarFocus(null);
            gm.PlayerPlane.BuildCargoFreighter();
            gm.Player.SetCargoHandling(true);
            // Start parked on the Highway Runway (speed = 0)
            gm.Player.ResetFlight(new Vector3(0f, 6.2f, -225f), Quaternion.identity, 0f);
            gm.SetIntroOverviewCamera(true);

            _seq.StartMission();
            // Beat 0: World & Runway intro cutscene with personal stakes
            _seq.SetBeat(0, MissionMode.Cutscene, "VALMORA: TAKE THE CARGO PLANE AND ESCAPE");
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Tower, "Freight Two-Six, Korrin ships are closing on the Lattice. Take the cargo plane and get airborne!", 5.2f);
            DialogueSystem.Instance.Enqueue(SpeakerId.Pip, "Wait, where is Valkyrie Wing? All 41 alert fighters are missing from the north apron!", 4.5f);
        }

        public void Cleanup()
        {
            _active = false;
            if (GameLoopManager.Instance != null)
            {
                GameLoopManager.Instance.SetCutscenePillarFocus(null);
                GameLoopManager.Instance.SetCutsceneDroneFocus(null);
                GameLoopManager.Instance.SetCutsceneVesselFocus(null);
                GameLoopManager.Instance.SetIntroOverviewCamera(false);
            }
            CleanupProps();
        }

        private void CleanupProps()
        {
            foreach (var r in _rings) if (r != null) Destroy(r);
            _rings.Clear();
            foreach (var l in _cityLights) if (l != null) Destroy(l);
            _cityLights.Clear();
            foreach (var d in _droneSwarm) if (d != null) Destroy(d);
            _droneSwarm.Clear();
            foreach (var f in _friendlyJets) if (f != null) Destroy(f);
            _friendlyJets.Clear();
            if (_enemyVessel != null) Destroy(_enemyVessel);
        }

        private void BuildGlowingCityWindows()
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var litWindowMat = new Material(flat);
            litWindowMat.SetColor("_BaseColor", Palette.TargetAccent);
            litWindowMat.SetColor("_EmissionColor", Palette.TargetAccent * 1.4f);

            for (int i = 0; i < 64; i++)
            {
                float x = Random.Range(-210f, 210f);
                if (Mathf.Abs(x) < 22f) x += (x >= 0 ? 28f : -28f);
                float z = Random.Range(-230f, 180f);
                float y = Random.Range(8f, 44f);
                var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
                w.name = "CityWindowLight";
                w.transform.position = new Vector3(x, y, z);
                w.transform.localScale = Vector3.one * 3.2f;
                Destroy(w.GetComponent<Collider>());
                w.GetComponent<MeshRenderer>().sharedMaterial = litWindowMat;
                _cityLights.Add(w);
            }
        }

        private void SpawnLightRings()
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var ringMat = new Material(flat);
            ringMat.SetColor("_BaseColor", Palette.EngineGlow);
            ringMat.SetColor("_EmissionColor", Palette.EngineGlow * 1.6f);

            Vector3[] ringCenters =
            {
                new(0f, 82f, -90f),
                new(35f, 70f, 0f),
                new(-25f, 62f, 95f)
            };

            foreach (var c in ringCenters)
            {
                var ring = new GameObject("LightRing");
                ring.transform.position = c;
                for (int i = 0; i < 16; i++)
                {
                    float a = (i / 16f) * Mathf.PI * 2f;
                    var blk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blk.transform.SetParent(ring.transform, false);
                    blk.transform.localPosition = new Vector3(Mathf.Cos(a) * 15f, Mathf.Sin(a) * 15f, 0f);
                    blk.transform.localScale = Vector3.one * 2.4f;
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
                case 0: // World & Runway Cutscene -> Beat 1: FTUE Takeoff from Runway
                    if (_seq.BeatElapsed >= 6.4f)
                    {
                        gm.SetIntroOverviewCamera(false);
                        _seq.SetBeat(1, MissionMode.Play, $"FTUE: {gm.Player.Hint("Takeoff")}");
                    }
                    break;

                case 1: // Runway Takeoff -> Beat 2: 3 Light Rings with FTUE control prompts
                    _seq.SetObjective($"FTUE: {gm.Player.Hint("Takeoff")}");
                    if (playerTf.position.y >= 28f)
                    {
                        SpawnLightRings();
                        _seq.SetBeat(2, MissionMode.Play, $"FTUE: {gm.Player.Hint("Flight")} | Ring (0/3)");
                    }
                    break;

                case 2: // Light Rings
                    string liveFtue = _ringsCleared == 0 ? gm.Player.Hint("Flight") :
                                      (_ringsCleared == 1 ? gm.Player.Hint("Boost") : "Great! Fly through the final ring");
                    _seq.SetObjective($"FTUE: {liveFtue} | Ring ({_ringsCleared}/3)");
                    for (int i = _rings.Count - 1; i >= 0; i--)
                    {
                        if (_rings[i] == null) continue;
                        if (Vector3.Distance(playerTf.position, _rings[i].transform.position) < 18f)
                        {
                            Destroy(_rings[i]);
                            _rings.RemoveAt(i);
                            _ringsCleared++;
                        }
                    }
                    if (_ringsCleared >= 3)
                    {
                        TriggerBlackoutCutscene();
                    }
                    break;

                case 3: // Blackout Cutscene: frame plane + pillar, slowly turn pillar red, then Tower "we've lost" dialogue
                    float redT = Mathf.Clamp01(_seq.BeatElapsed / 3.2f);
                    Color pillarCol = Color.Lerp(Palette.EngineGlow, Palette.LatticeCore, redT);
                    foreach (var m in _pillarMats)
                    {
                        m.SetColor("_BaseColor", pillarCol);
                        m.SetColor("_EmissionColor", pillarCol * 2.4f);
                    }

                    if (!_blackoutLinePlayed && _seq.BeatElapsed >= 2.2f)
                    {
                        _blackoutLinePlayed = true;
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Tower, "All aircraft, we've lost the grid. District Four is dark. Stand by!", 4.5f);
                    }

                    int darkIdx = Mathf.FloorToInt(Mathf.Clamp01((_seq.BeatElapsed - 1.5f) / 4.0f) * _cityLights.Count);
                    for (int i = 0; i < Mathf.Min(darkIdx, _cityLights.Count); i++)
                    {
                        if (_cityLights[i] != null && _cityLights[i].activeSelf)
                            _cityLights[i].SetActive(false);
                    }
                    if (_seq.BeatElapsed >= 6.8f)
                    {
                        gm.SetCutscenePillarFocus(null);
                        SpawnEnemyVessel(playerTf.position + playerTf.forward * 130f + Vector3.up * 115f);
                        gm.SetCutsceneVesselFocus(_enemyVessel.transform);
                        _blockSpawnTimer = 0.1f;
                        _seq.SetBeat(4, MissionMode.Cutscene, "KORRIN SIEGE CRUISER DROPPING INCENDIARY BOMBS!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Look up, a Korrin Siege Cruiser! It's raining incendiary bombs over District Four!", 4.5f);
                    }
                    break;

                case 4: // Enemy Vessel Cutscene: Massive cruiser tracks player & drops fire over the city
                    UpdateVesselPursuit(playerTf);
                    _blockSpawnTimer -= Time.deltaTime;
                    if (_blockSpawnTimer <= 0f)
                    {
                        _blockSpawnTimer = 0.30f;
                        SpawnFireFromVessel();
                    }
                    if (_seq.BeatElapsed >= 4.8f)
                    {
                        gm.SetCutsceneVesselFocus(null);
                        _seq.SetBeat(5, MissionMode.Play, "Dodge the Siege Cruiser's falling incendiary bombs!");
                    }
                    break;

                case 5: // Dodge falling fire from the big vessel following overhead
                    UpdateVesselPursuit(playerTf);
                    _blockSpawnTimer -= Time.deltaTime;
                    if (_blockSpawnTimer <= 0f)
                    {
                        _blockSpawnTimer = 0.35f;
                        SpawnFireFromVessel();
                    }
                    if (_seq.BeatElapsed >= 9.5f)
                    {
                        SpawnDroneSwarm(playerTf.position - playerTf.forward * 48f + Vector3.up * 12f);
                        gm.SetCutsceneDroneFocus(_droneSwarm[0].transform);
                        _seq.SetBeat(6, MissionMode.Cutscene, "KORRIN DRONE SWARM INBOUND!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Drone swarm on your six! Drop to the rooftops. Do it now!", 4.2f);
                    }
                    break;

                case 6: // Drone Swarm Arrival Cutscene -> Beat 7: 30s Rooftop Chase
                    UpdateSwarmPositions(playerTf, 24f, 36f);
                    if (_seq.BeatElapsed >= 3.6f)
                    {
                        gm.SetCutsceneDroneFocus(null);
                        _droneFireTimer = 1.6f;
                        _seq.SetBeat(7, MissionMode.Play, "Drop below rooftops (<38m) & dodge the swarm! (0.0/30.0s)");
                    }
                    break;

                case 7: // Drone Swarm Chase -> All 4 drones pursue & fire; survive low between towers for 30s
                    UpdateSwarmPositions(playerTf, 28f, 44f);
                    _droneFireTimer -= Time.deltaTime;
                    if (_droneFireTimer <= 0f && _droneSwarm.Count > 0)
                    {
                        _droneFireTimer = 1.8f;
                        var shooter = _droneSwarm[Random.Range(0, _droneSwarm.Count)];
                        if (shooter != null)
                            FireDroneAttack(shooter.transform.position, playerTf.position + playerTf.forward * 8f);
                    }

                    if (playerTf.position.y < 38f)
                    {
                        _rooftopStayTimer += Time.deltaTime;
                    }
                    _seq.SetObjective($"Drop below rooftops (<38m) & dodge swarm! ({_rooftopStayTimer:0.0}/30.0s)");

                    if (_rooftopStayTimer >= 30.0f)
                    {
                        _dronesDestroyedInCutscene = 0;
                        SpawnFriendlyRescueJets(playerTf);
                        if (_droneSwarm.Count > 0 && _droneSwarm[0] != null)
                            gm.SetCutsceneDroneFocus(_droneSwarm[0].transform);
                        _seq.SetBeat(8, MissionMode.Cutscene, "FRIENDLY FIGHTERS INTERCEPTING THE SWARM!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Good. Who taught you that? Patchwork Squadron's got your six—clearing the drones!", 5.0f);
                    }
                    break;

                case 8: // Friendly fighter jets swoop in, fire visible cyan bursts, and destroy the 4 drones one by one
                    for (int i = 0; i < _friendlyJets.Count; i++)
                    {
                        var jet = _friendlyJets[i];
                        if (jet == null) continue;
                        Vector3 passTarget = playerTf.position - playerTf.forward * 14f + playerTf.right * (i == 0 ? -12f : 12f) + Vector3.up * 7f;
                        jet.transform.position = Vector3.MoveTowards(jet.transform.position, passTarget, 42f * Time.deltaTime);

                        var targetDrone = _dronesDestroyedInCutscene < _droneSwarm.Count ? _droneSwarm[_dronesDestroyedInCutscene] : null;
                        if (targetDrone != null)
                        {
                            jet.transform.LookAt(targetDrone.transform.position);
                            if (Mathf.FloorToInt(_seq.BeatElapsed * 5f) != Mathf.FloorToInt((_seq.BeatElapsed - Time.deltaTime) * 5f))
                                FireFriendlyTracer(jet.transform.position, targetDrone.transform.position);
                        }
                    }

                    int targetKills = Mathf.FloorToInt((_seq.BeatElapsed - 1.2f) / 1.15f);
                    while (_dronesDestroyedInCutscene < targetKills && _dronesDestroyedInCutscene < _droneSwarm.Count)
                    {
                        var d = _droneSwarm[_dronesDestroyedInCutscene];
                        if (d != null)
                        {
                            SpawnDroneExplosion(d.transform.position);
                            d.SetActive(false);
                        }
                        _dronesDestroyedInCutscene++;
                        if (_dronesDestroyedInCutscene < _droneSwarm.Count && _droneSwarm[_dronesDestroyedInCutscene] != null)
                            gm.SetCutsceneDroneFocus(_droneSwarm[_dronesDestroyedInCutscene].transform);
                    }

                    if (_seq.BeatElapsed >= 6.2f)
                    {
                        gm.SetCutsceneDroneFocus(null);
                        gm.PlayerPlane.AttachEmbeddedDrone();
                        _seq.SetBeat(9, MissionMode.Cutscene, "DEBRIEF: WHAT WE LOST, AND WHAT COMES NEXT");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Korrin seized the Lattice overnight. Valmora's grid is dark, and 41 of our alert pilots never made it off the ground.", 5.0f);
                        DialogueSystem.Instance.Enqueue(SpeakerId.Varga, "Wait, the drone lodged in your wing is humming a 04-17 pulse. We're flying patchwork wrecks off a highway strip now. Tomorrow, you fly.", 5.4f);
                    }
                    break;

                case 9: // Debrief Cutscene -> Mission 1 Complete
                    if (_seq.BeatElapsed >= 9.8f)
                    {
                        _active = false;
                        _seq.StopMission();
                        gm.CompleteCampaignMission(
                            "MISSION 1 COMPLETE: NIGHT FREIGHT\n" +
                            "Lost: Valmora's grid & air force.\n" +
                            "Next: Fly for Patchwork Squadron.");
                    }
                    break;
            }
        }

        private void TriggerBlackoutCutscene()
        {
            _blackoutLinePlayed = false;
            _pillarMats.Clear();
            _seq.SetBeat(3, MissionMode.Cutscene, "KORRIN DIRECTORATE SEIZES THE LATTICE: VALMORA GOES DARK");
            DialogueSystem.Instance.ClearAll();

            // Pick the closest Lattice platform in front of the player so both plane & pillar are in shot
            var playerTf = GameLoopManager.Instance.Player.transform;
            float bestDist = float.MaxValue;
            _redPlatform = null;
            for (int i = 0; i < 6; i++)
            {
                var p = GameObject.Find($"LatticePlatform_{i}");
                if (p == null) continue;
                float d = Vector3.Distance(playerTf.position, p.transform.position);
                if (d < bestDist) { bestDist = d; _redPlatform = p; }
            }

            if (_redPlatform != null)
            {
                GameLoopManager.Instance.SetCutscenePillarFocus(_redPlatform.transform);
                foreach (var mr in _redPlatform.GetComponentsInChildren<MeshRenderer>())
                {
                    var mat = mr.material;
                    _pillarMats.Add(mat);
                }
            }
        }

        private void SpawnEnemyVessel(Vector3 pos)
        {
            if (_enemyVessel != null) Destroy(_enemyVessel);
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var hullMat = new Material(flat);
            hullMat.SetColor("_BaseColor", Palette.PatchKorrin);
            var darkMat = new Material(flat);
            darkMat.SetColor("_BaseColor", Palette.HullSecondary);
            var fireMat = new Material(flat);
            fireMat.SetColor("_BaseColor", Palette.LatticeCore);
            fireMat.SetColor("_EmissionColor", Palette.LatticeCore * 2.5f);

            _enemyVessel = new GameObject("KorrinSiegeCruiser");
            _enemyVessel.transform.position = pos;

            // Massive 6x scaled Siege Cruiser (18m cubes: 7 long x 3 wide x 2 tall)
            for (int z = -3; z <= 3; z++)
            for (int x = -1; x <= 1; x++)
            for (int y = 0; y <= 1; y++)
            {
                if (y == 1 && (Mathf.Abs(z) == 3 || Mathf.Abs(x) == 1)) continue;
                var blk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blk.transform.SetParent(_enemyVessel.transform, false);
                blk.transform.localPosition = new Vector3(x * 18f, y * 18f, z * 18f);
                blk.transform.localScale = Vector3.one * 18f;
                Destroy(blk.GetComponent<Collider>());
                blk.GetComponent<MeshRenderer>().sharedMaterial = (y == 0 && x == 0 && z % 2 == 0) ? fireMat : (y == 1 ? darkMat : hullMat);
            }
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
            Destroy(blk, 6f);
        }

        private void SpawnDroneSwarm(Vector3 center)
        {
            foreach (var d in _droneSwarm) if (d != null) Destroy(d);
            _droneSwarm.Clear();

            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(flat);
            mat.SetColor("_BaseColor", Palette.LatticeCore);
            mat.SetColor("_EmissionColor", Palette.LatticeCore * 1.9f);

            for (int i = 0; i < 4; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
                d.name = $"KorrinDrone_{i}";
                d.transform.position = center + new Vector3((i - 1.5f) * 10f, (i % 2) * 4f, -Mathf.Abs(i - 1.5f) * 6f);
                d.transform.localScale = Vector3.one * 2.8f;
                Destroy(d.GetComponent<Collider>());
                d.GetComponent<MeshRenderer>().sharedMaterial = mat;
                _droneSwarm.Add(d);
            }
        }

        private void UpdateSwarmPositions(Transform playerTf, float backDist, float speed)
        {
            for (int i = 0; i < _droneSwarm.Count; i++)
            {
                var d = _droneSwarm[i];
                if (d == null) continue;
                float sideOffset = (i - 1.5f) * 9f;
                float upOffset = 3f + (i % 2) * 3.5f;
                Vector3 slot = playerTf.position - playerTf.forward * backDist + playerTf.right * sideOffset + Vector3.up * upOffset;
                d.transform.position = Vector3.MoveTowards(d.transform.position, slot, speed * Time.deltaTime);
                d.transform.LookAt(playerTf.position + playerTf.forward * 4f);
            }
        }

        private void FireFriendlyTracer(Vector3 from, Vector3 to)
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var bolt = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bolt.transform.position = from;
            Vector3 dir = (to - from).normalized;
            bolt.transform.rotation = Quaternion.LookRotation(dir);
            bolt.transform.localScale = new Vector3(0.45f, 0.45f, 5.5f);
            Destroy(bolt.GetComponent<Collider>());
            var mat = new Material(flat);
            mat.SetColor("_BaseColor", Palette.EngineGlow);
            mat.SetColor("_EmissionColor", Palette.EngineGlow * 3.0f);
            bolt.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var rb = bolt.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearVelocity = dir * 160f;
            Destroy(bolt, 0.6f);
        }

        private void SpawnFriendlyRescueJets(Transform playerTf)
        {
            foreach (var f in _friendlyJets) if (f != null) Destroy(f);
            _friendlyJets.Clear();

            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var hullMat = new Material(flat);
            hullMat.SetColor("_BaseColor", Palette.HullPrimary);
            var glowMat = new Material(flat);
            glowMat.SetColor("_BaseColor", Palette.EngineGlow);
            glowMat.SetColor("_EmissionColor", Palette.EngineGlow * 2.2f);

            for (int i = 0; i < 2; i++)
            {
                var jet = new GameObject($"PatchworkJet_{i}");
                jet.transform.position = playerTf.position + playerTf.up * 22f + playerTf.right * (i == 0 ? -34f : 34f) - playerTf.forward * 58f;
                for (int z = -2; z <= 2; z++)
                {
                    var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    b.transform.SetParent(jet.transform, false);
                    b.transform.localPosition = new Vector3(0f, 0f, z * 1.4f);
                    b.transform.localScale = Vector3.one * 1.4f;
                    Destroy(b.GetComponent<Collider>());
                    b.GetComponent<MeshRenderer>().sharedMaterial = z == -2 ? glowMat : hullMat;
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    w.transform.SetParent(jet.transform, false);
                    w.transform.localPosition = new Vector3(side * 1.6f, 0f, -0.4f);
                    w.transform.localScale = Vector3.one * 1.4f;
                    Destroy(w.GetComponent<Collider>());
                    w.GetComponent<MeshRenderer>().sharedMaterial = hullMat;
                }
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
            var shot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shot.transform.position = origin;
            shot.transform.localScale = new Vector3(0.7f, 0.7f, 3.5f);
            Vector3 dir = (aimPoint - origin).normalized;
            shot.transform.rotation = Quaternion.LookRotation(dir);
            Destroy(shot.GetComponent<Collider>());
            var mat = new Material(flat);
            mat.SetColor("_BaseColor", Palette.LatticeCore);
            mat.SetColor("_EmissionColor", Palette.LatticeCore * 2.5f);
            shot.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var proj = shot.AddComponent<DroneBolt>();
            proj.Velocity = dir * 95f;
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
                if (Vector3.Distance(transform.position, gm.Player.transform.position) < 4.5f)
                {
                    gm.PlayerPlane.DamageAtWorldPoint(transform.position, 2);
                    Destroy(gameObject);
                }
            }
        }
    }
}
