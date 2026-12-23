using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Chapter 3: Candle Run (Escort).
    /// Setup Cutscene (St. Orsa's hospital generator empty, 4 trucks on dark mountain road) ->
    /// Fly low & drop flares (R/X) to light the road -> Defend convoy from helicopters & bridge drones ->
    /// Mini-Boss Gunship -> Ending Cutscene: Hospital lights up, then a rebuilding Korrin Carrier rises!
    /// </summary>
    public class Mission3CandleRun : MonoBehaviour
    {
        private MissionSequencer _seq;
        private readonly List<GameObject> _trucks = new();
        private readonly List<GameObject> _props = new();
        private readonly List<VoxelTarget> _waveTargets = new();
        private GameObject _hospital;
        private GameObject _carrier;
        private bool _active;
        private int _flaresDropped;
        private int _briefingStep;

        public IReadOnlyList<GameObject> Trucks => _trucks;
        public IReadOnlyList<VoxelTarget> WaveTargets => _waveTargets;

        public void Begin(MissionSequencer seq)
        {
            _seq = seq;
            _active = true;
            _flaresDropped = 0;
            _briefingStep = 0;

            CleanupProps();
            BuildConvoyAndHospital();

            var gm = GameLoopManager.Instance;
            gm.SetCutscenePillarFocus(null);
            gm.SetCutsceneDroneFocus(null);
            gm.SetCutsceneVesselFocus(null);
            gm.SetIntroOverviewCamera(false);

            gm.PlayerPlane.BuildPatchworkFighter();
            gm.Player.SetCargoHandling(false);
            gm.Player.ResetFlight(new Vector3(0f, 55f, -180f), Quaternion.identity, 44f);
            gm.SetCustomCutsceneCamera(new Vector3(-35f, 24f, -120f), new Vector3(0f, 8f, -60f));

            _seq.StartMission();
            _seq.SetBeat(0, MissionMode.Cutscene, "CHAPTER 3: CANDLE RUN (ST. ORSA'S HOSPITAL)");
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "St. Orsa's emergency generator is almost dry. Four fuel trucks: they reach the hospital by dawn or the wards go dark.", 5.2f);
        }

        public void Cleanup()
        {
            _active = false;
            if (GameLoopManager.Instance != null)
            {
                GameLoopManager.Instance.SetCustomCutsceneCamera(null, null);
                GameLoopManager.Instance.SetCutsceneVesselFocus(null);
            }
            CleanupProps();
        }

        private void CleanupProps()
        {
            foreach (var t in _trucks) if (t != null) Destroy(t);
            _trucks.Clear();
            foreach (var p in _props) if (p != null) Destroy(p);
            _props.Clear();
            foreach (var w in _waveTargets) if (w != null) Destroy(w.gameObject);
            _waveTargets.Clear();
            if (_hospital != null) Destroy(_hospital);
            if (_carrier != null) Destroy(_carrier);
        }

        private void BuildConvoyAndHospital()
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var truckMat = new Material(flat); truckMat.SetColor("_BaseColor", Palette.PatchMismatched);
            var hospMat = new Material(flat); hospMat.SetColor("_BaseColor", Palette.HullPrimary);
            var bridgeMat = new Material(flat); bridgeMat.SetColor("_BaseColor", Palette.HullSecondary);

            // 4 Convoy Fuel Trucks
            for (int i = 0; i < 4; i++)
            {
                var tr = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tr.name = $"FuelTruck_{i + 1}";
                tr.transform.position = new Vector3(0f, 5f, -120f + i * 16f);
                tr.transform.localScale = new Vector3(4f, 3.5f, 9f);
                tr.GetComponent<MeshRenderer>().sharedMaterial = truckMat;
                _trucks.Add(tr);
            }

            // Bridge at Z = 60
            var bridge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bridge.name = "StOrsaBridge";
            bridge.transform.position = new Vector3(0f, 3f, 60f);
            bridge.transform.localScale = new Vector3(20f, 4f, 48f);
            bridge.GetComponent<MeshRenderer>().sharedMaterial = bridgeMat;
            _props.Add(bridge);

            // St. Orsa Hospital at Z = 190
            _hospital = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _hospital.name = "StOrsaHospital";
            _hospital.transform.position = new Vector3(0f, 16f, 190f);
            _hospital.transform.localScale = new Vector3(36f, 28f, 26f);
            _hospital.GetComponent<MeshRenderer>().sharedMaterial = hospMat;
        }

        private void Update()
        {
            if (!_active || _seq == null || !_seq.IsRunning) return;

            var gm = GameLoopManager.Instance;
            var playerTf = gm.Player.transform;

            // Advance surviving trucks along Z toward Hospital (Z = 165) during active beats
            if (_seq.BeatIndex >= 1 && _seq.BeatIndex <= 4)
            {
                foreach (var t in _trucks)
                {
                    if (t != null && t.activeSelf && t.transform.position.z < 165f)
                        t.transform.position += Vector3.forward * (6.5f * Time.deltaTime);
                }
            }

            switch (_seq.BeatIndex)
            {
                case 0: // Setup Cutscene
                    if (_briefingStep == 0 && _seq.BeatElapsed >= 5.3f)
                    {
                        _briefingStep = 1;
                        gm.SetCustomCutsceneCamera(new Vector3(24f, 30f, 130f), _hospital.transform.position);
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Driver, "The mountain road is pitch black! Fly low and drop flares (R / X) so we can see the turns!", 4.6f);
                    }
                    else if (_seq.BeatElapsed >= 10.2f)
                    {
                        gm.SetCustomCutsceneCamera(null, null);
                        _seq.SetBeat(1, MissionMode.Play, $"Drop 2 flares ({gm.Player.Hint("Flare")}) over the convoy road! (0/2)");
                    }
                    break;

                case 1: // Light the road with flares
                    if (gm.Player.FlareCooldownRemaining > 5.5f && _seq.BeatElapsed > 0.5f)
                    {
                        _flaresDropped++;
                    }
                    _seq.SetObjective($"Drop 2 flares ({gm.Player.Hint("Flare")}) over the convoy road! ({Mathf.Min(_flaresDropped, 2)}/2)");
                    if (_flaresDropped >= 2 || _seq.BeatElapsed >= 16f)
                    {
                        SpawnHelicopters();
                        _seq.SetBeat(2, MissionMode.Combat, "Destroy 4 Korrin attack helicopters!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Driver, "I see the turn! Wait, attack helicopters hiding between the buildings!", 4.0f);
                    }
                    break;

                case 2: // 4 Attack Helicopters
                    int helis = CountAliveTargets();
                    _seq.SetObjective($"Destroy Korrin attack helicopters ({4 - helis}/4)");
                    if (helis == 0)
                    {
                        SpawnBridgeDrones();
                        _seq.SetBeat(3, MissionMode.Combat, "Clear the 5 drones hitting the bridge!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Drones are targeting the bridge! Clear them so the trucks can cross!", 4.2f);
                    }
                    break;

                case 3: // 5 Bridge Drones
                    int drones = CountAliveTargets();
                    _seq.SetObjective($"Clear bridge drones ({5 - drones}/5)");
                    if (drones == 0)
                    {
                        SpawnGunshipMiniBoss();
                        _seq.SetBeat(4, MissionMode.Combat, "MINI-BOSS: Destroy the Heavy Korrin Gunship!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "Heavy gunship blocking the hospital approach! Knock out its engines!", 4.4f);
                    }
                    break;

                case 4: // Mini-Boss Gunship
                    int boss = CountAliveTargets();
                    if (boss == 0)
                    {
                        LightUpHospitalAndSpawnCarrier();
                        _seq.SetBeat(5, MissionMode.Cutscene, "ST. ORSA'S SAVED. WAIT... WHAT IS THAT?!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Hospital windows are lighting up! Wait... Varga, that gunship's wreckage is pulling itself back together!", 4.8f);
                        DialogueSystem.Instance.Enqueue(SpeakerId.Pip, "And something massive is rising through the clouds. I don't have a name for that one.", 4.2f);
                    }
                    break;

                case 5: // Ending Cliffhanger Cutscene
                    if (_seq.BeatElapsed >= 9.0f)
                    {
                        gm.SetCutsceneVesselFocus(null);
                        _active = false;
                        _seq.StopMission();
                        gm.CompleteCampaignMission("CHAPTER 3 COMPLETE: CANDLE RUN\nHospital saved. A rebuilding Korrin Carrier awaits in Chapter 4!");
                    }
                    break;
            }
        }

        private void LightUpHospitalAndSpawnCarrier()
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var winMat = new Material(flat);
            winMat.SetColor("_BaseColor", Palette.TargetAccent);
            winMat.SetColor("_EmissionColor", Palette.TargetAccent * 2.0f);
            _hospital.GetComponent<MeshRenderer>().sharedMaterial = winMat;

            var hullMat = new Material(flat); hullMat.SetColor("_BaseColor", Palette.PatchKorrin);
            var coreMat = new Material(flat); coreMat.SetColor("_BaseColor", Palette.LatticeCore); coreMat.SetColor("_EmissionColor", Palette.LatticeCore * 2.8f);

            _carrier = new GameObject("KorrinCarrierBoss");
            _carrier.transform.position = new Vector3(0f, 110f, 290f);
            for (int z = -4; z <= 4; z++)
            for (int x = -2; x <= 2; x++)
            {
                var blk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blk.transform.SetParent(_carrier.transform, false);
                blk.transform.localPosition = new Vector3(x * 14f, 0f, z * 14f);
                blk.transform.localScale = Vector3.one * 14f;
                Destroy(blk.GetComponent<Collider>());
                blk.GetComponent<MeshRenderer>().sharedMaterial = (x == 0 && z == 0) ? coreMat : hullMat;
            }
            GameLoopManager.Instance.SetCutsceneVesselFocus(_carrier.transform);
        }

        private int CountAliveTargets()
        {
            int c = 0;
            foreach (var t in _waveTargets) if (t != null && t.IsAlive) c++;
            return c;
        }

        private void ClearTargets()
        {
            foreach (var t in _waveTargets) if (t != null) Destroy(t.gameObject);
            _waveTargets.Clear();
            GameLoopManager.Instance.Targets.Clear();
        }

        private void SpawnHelicopters()
        {
            ClearTargets();
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject($"AttackHeli_{i + 1}");
                go.transform.position = new Vector3((i % 2 == 0 ? -45f : 45f), 28f, -20f + i * 28f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.maxShellHp = 35f;
                vt.patrolRadius = 30f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnBridgeDrones()
        {
            ClearTargets();
            for (int i = 0; i < 5; i++)
            {
                var go = new GameObject($"BridgeDrone_{i + 1}");
                go.transform.position = new Vector3((i - 2) * 35f, 45f, 65f + (i % 2) * 20f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.maxShellHp = 30f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnGunshipMiniBoss()
        {
            ClearTargets();
            var go = new GameObject("HeavyGunship_MiniBoss");
            go.transform.position = new Vector3(0f, 55f, 140f);
            var vt = go.AddComponent<VoxelTarget>();
            vt.isLatticeLinked = false;
            vt.maxShellHp = 110f;
            vt.patrolRadius = 45f;
            _waveTargets.Add(vt);
            GameLoopManager.Instance.Targets.Add(vt);
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }
    }
}
