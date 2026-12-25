using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Chapter 3: Candle Run (15-22 min target, Convoy Escort & First Rebuild Reveal).
    /// 4 Fuel Trucks with real HP (>=2 must reach St. Orsa's) -> 6 Flares across 3 hairpins ->
    /// 10 Attack Helicopters + 4 Rooftop AA -> St. Orsa Bridge (10 Drones + 3 Demolition Rebuilders) ->
    /// Ridge Causeway (6 Rebuilders + 6 Interceptors) -> 3-Stage Heavy Gunship Mini-Boss ->
    /// Hospital Lights Up + Gunship Rebuilds + Korrin Carrier Cliffhanger.
    /// </summary>
    public class Mission3CandleRun : MonoBehaviour
    {
        private MissionSequencer _seq;
        private readonly List<GameObject> _trucks = new();
        private readonly List<int> _truckHp = new();
        private readonly List<GameObject> _props = new();
        private readonly List<VoxelTarget> _waveTargets = new();
        private readonly List<PatchworkWingman> _wingmen = new();
        private GameObject _hospital;
        private GameObject _hospitalWindows;
        private GameObject _carrier;
        private bool _active;
        private int _flaresDropped;
        private int _briefingStep;
        private int _bossStage;
        private float _convoyAttackTimer;

        public IReadOnlyList<GameObject> Trucks => _trucks;
        public IReadOnlyList<VoxelTarget> WaveTargets => _waveTargets;

        public void Begin(MissionSequencer seq)
        {
            _seq = seq;
            _active = true;
            _flaresDropped = 0;
            _briefingStep = 0;
            _bossStage = 0;

            CleanupProps();
            BuildConvoyAndHospital();

            var gm = GameLoopManager.Instance;
            gm.SetCutscenePillarFocus(null);
            gm.SetCutsceneDroneFocus(null);
            gm.SetCutsceneVesselFocus(null);
            gm.SetIntroOverviewCamera(false);

            gm.Player.OnFlareDeployed -= HandleFlareDeployed;
            gm.Player.OnFlareDeployed += HandleFlareDeployed;

            gm.PlayerPlane.BuildPatchworkFighter();
            gm.Player.SetCargoHandling(false);
            gm.Player.ResetFlight(new Vector3(0f, 55f, -180f), Quaternion.identity, 44f);
            gm.SetCustomCutsceneCamera(new Vector3(-35f, 24f, -120f), new Vector3(0f, 8f, -60f));

            _seq.StartMission();
            // Story Booklet 10-beat opening: HOOK -> STAKES (20 min clock)
            _seq.SetBeat(0, MissionMode.Cutscene, "CHAPTER 3: CANDLE RUN (ST. ORSA'S HOSPITAL)");
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "St. Orsa's emergency battery hits zero in twenty minutes, so Kite flies ahead of four dark tankers and drops flares behind the turns.", 5.2f);
        }

        public void RestoreCheckpoint(MissionCheckpoint cp)
        {
            _active = true;
            var gm = GameLoopManager.Instance;
            gm.SetCustomCutsceneCamera(null, null);
            gm.SetCutsceneVesselFocus(null);
            gm.Player.SetCargoHandling(false);
            gm.Player.ResetFlight(cp.PlayerPos, cp.PlayerRot, cp.PlayerSpeed);
            gm.MissionTimer = cp.SavedTimer;

            if (cp.BeatIndex <= 2)
            {
                SpawnHelicopters();
                _seq.SetBeat(2, MissionMode.Combat, "Destroy 10 Attack Helicopters & 4 Rooftop AA!");
            }
            else if (cp.BeatIndex == 3)
            {
                SpawnCausewayWave();
                _seq.SetBeat(4, MissionMode.Combat, "Protect Convoy: 6 Lattice Escorts & 6 Night Interceptors!");
            }
            else
            {
                _bossStage = 1;
                SpawnGunshipStage1();
                _seq.SetBeat(5, MissionMode.Combat, "MINI-BOSS Stage 1/3: Destroy 4 Gunship Turret Pods!");
            }
        }

        public void Cleanup()
        {
            _active = false;
            if (GameLoopManager.Instance != null)
            {
                if (GameLoopManager.Instance.Player != null)
                    GameLoopManager.Instance.Player.OnFlareDeployed -= HandleFlareDeployed;
                GameLoopManager.Instance.SetCustomCutsceneCamera(null, null);
                GameLoopManager.Instance.SetCutsceneVesselFocus(null);
            }
            CleanupProps();
        }

        private void HandleFlareDeployed()
        {
            if (_active && _seq != null && _seq.BeatIndex == 1)
                _flaresDropped++;
        }

        private void CleanupProps()
        {
            foreach (var t in _trucks) if (t != null) Destroy(t);
            _trucks.Clear();
            _truckHp.Clear();
            foreach (var p in _props) if (p != null) Destroy(p);
            _props.Clear();
            foreach (var w in _waveTargets) if (w != null) Destroy(w.gameObject);
            _waveTargets.Clear();
            foreach (var wm in _wingmen) if (wm != null) Destroy(wm.gameObject);
            _wingmen.Clear();
            if (_hospital != null) Destroy(_hospital);
            if (_carrier != null) Destroy(_carrier);
        }

        private void BuildConvoyAndHospital()
        {
            for (int i = 0; i < 4; i++)
            {
                var tr = VoxelModels.CreateFuelTruck($"FuelTruck_{i + 1}", new Vector3(0f, 3.2f, -150f + i * 18f));
                _trucks.Add(tr);
                _truckHp.Add(4);
            }

            _props.Add(VoxelModels.CreateBridge(new Vector3(0f, 2.5f, 220f)));
            _hospital = VoxelModels.CreateHospital(new Vector3(0f, 0f, 480f), out _hospitalWindows);
        }

        private int SurvivingTrucksCount()
        {
            int c = 0;
            foreach (var t in _trucks) if (t != null && t.activeSelf) c++;
            return c;
        }

        private void Update()
        {
            if (!_active || _seq == null || !_seq.IsRunning) return;

            var gm = GameLoopManager.Instance;
            var playerTf = gm.Player.transform;

            // Advance surviving trucks along extended 630m coastal route (stalls in Beat 1 until lit by flares)
            bool canRoll = _seq.BeatIndex >= 2 || (_seq.BeatIndex == 1 && _flaresDropped >= 2);
            if (canRoll && _seq.BeatIndex <= 5)
            {
                foreach (var t in _trucks)
                {
                    if (t != null && t.activeSelf && t.transform.position.z < 450f)
                        t.transform.position += Vector3.forward * (3.6f * Time.deltaTime);
                }
            }

            // Periodic enemy attacks against convoy if enemies remain alive
            if (_seq.BeatIndex >= 2 && _seq.BeatIndex <= 4 && CountPrimaryAlive() > 0)
            {
                _convoyAttackTimer -= Time.deltaTime;
                if (_convoyAttackTimer <= 0f)
                {
                    _convoyAttackTimer = 18f;
                    DamageRandomTruck();
                }
            }

            switch (_seq.BeatIndex)
            {
                case 0: // Setup Cutscene
                    if (_briefingStep == 0 && _seq.BeatElapsed >= 5.3f)
                    {
                        _briefingStep = 1;
                        gm.SetCustomCutsceneCamera(new Vector3(28f, 34f, 410f), _hospital.transform.position);
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Child, "Nurse Mara, the heaters stopped clicking. Are the trucks coming up the hill?", 4.2f);
                    }
                    else if (_briefingStep == 1 && _seq.BeatElapsed >= 9.8f)
                    {
                        _briefingStep = 2;
                        gm.SetCustomCutsceneCamera(new Vector3(-28f, 20f, -110f), new Vector3(0f, 6f, -125f));
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Driver, "You are lighting the ditch behind us like a birthday cake while our headlights are dead?", 4.5f);
                    }
                    else if (_seq.BeatElapsed >= 14.5f)
                    {
                        gm.SetCustomCutsceneCamera(null, null);
                        _wingmen.Add(PatchworkWingman.Spawn("Anvil", playerTf.position + new Vector3(-16f, 4f, -12f), new Vector3(-16f, 4f, -12f), Palette.PatchMismatched));
                        SpawnAaSites();
                        _seq.SetBeat(1, MissionMode.Combat, $"Drop 6 flares ({gm.Player.Hint("Flare")}) & clear 3 AAA sites! (0/6)");
                    }
                    break;

                case 1: // Light the road with 6 flares + clear 3 AAA
                    _seq.SetObjective($"Drop flares ({gm.Player.Hint("Flare")}) ({Mathf.Min(_flaresDropped, 6)}/6) | AAA left: {CountPrimaryAlive()}");
                    if (_flaresDropped >= 6 && CountPrimaryAlive() == 0)
                    {
                        _seq.SaveCheckpoint(2, playerTf.position, playerTf.rotation, gm.Player.Speed, SurvivingTrucksCount(), gm.MissionTimer);
                        gm.TriggerCheckpointToast();
                        SpawnHelicopters();
                        _seq.SetBeat(2, MissionMode.Combat, "Destroy 10 Attack Helicopters & 4 Rooftop AA!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Driver, "Wait, the flare glow behind us just lit up ten choppers hiding in the ridge shadows and blinded their optics!", 4.6f);
                        DialogueSystem.Instance.Enqueue(SpeakerId.Drenn, "Recon Two, verify cargo on that road. Command was told those tankers carry jet fuel.", 4.2f);
                    }
                    break;

                case 2: // 10 Attack Helicopters + 4 AA
                    int helis = CountPrimaryAlive();
                    _seq.SetObjective($"Destroy Helicopters & AA ({14 - helis}/14) | Trucks: {SurvivingTrucksCount()}/4");
                    if (helis == 0)
                    {
                        SpawnBridgeWave();
                        _seq.SetBeat(3, MissionMode.Combat, "Clear 10 Bridge Drones & 3 Demolition Rebuilders!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Ten drones and three Lattice rebuilders diving on St. Orsa Bridge! Hold that span!", 4.4f);
                    }
                    break;

                case 3: // 10 Bridge Drones + 3 Demolition Rebuilders
                    int bridgeEnemies = CountPrimaryAlive();
                    _seq.SetObjective($"Bridge Defense ({13 - bridgeEnemies}/13) | Trucks: {SurvivingTrucksCount()}/4");
                    if (bridgeEnemies == 0)
                    {
                        _seq.SaveCheckpoint(3, playerTf.position, playerTf.rotation, gm.Player.Speed, SurvivingTrucksCount(), gm.MissionTimer);
                        gm.TriggerCheckpointToast();
                        SpawnCausewayWave();
                        _seq.SetBeat(4, MissionMode.Combat, "Intercept 6 Lattice Escorts & 6 Night Interceptors!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "Final ridge causeway! Six rebuilders and six fast interceptors coming down!", 4.2f);
                    }
                    break;

                case 4: // 6 Lattice Escorts + 6 Night Interceptors
                    int ridgeEnemies = CountPrimaryAlive();
                    _seq.SetObjective($"Causeway Gauntlet ({12 - ridgeEnemies}/12) | Trucks: {SurvivingTrucksCount()}/4");
                    if (ridgeEnemies == 0)
                    {
                        _seq.SaveCheckpoint(4, playerTf.position, playerTf.rotation, gm.Player.Speed, SurvivingTrucksCount(), gm.MissionTimer);
                        gm.TriggerCheckpointToast();
                        _bossStage = 1;
                        SpawnGunshipStage1();
                        _seq.SetBeat(5, MissionMode.Combat, "MINI-BOSS Stage 1/3: Destroy 4 Gunship Turret Pods!");
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "Heavy Korrin Siege Gunship blocking the hospital plaza! Strip its four turret pods!", 4.4f);
                    }
                    break;

                case 5: // 3-Stage Heavy Gunship Mini-Boss
                    int stageAlive = CountPrimaryAlive();
                    if (_bossStage == 1)
                    {
                        _seq.SetObjective($"MINI-BOSS Stage 1/3: Turret Pods ({4 - stageAlive}/4) | Trucks: {SurvivingTrucksCount()}/4");
                        if (stageAlive == 0)
                        {
                            _bossStage = 2;
                            SpawnGunshipStage2();
                            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Turrets down! Its hull plates are glowing crimson! Knock out its twin armored engines!", 4.2f);
                        }
                    }
                    else if (_bossStage == 2)
                    {
                        _seq.SetObjective($"MINI-BOSS Stage 2/3: Twin Engines ({2 - stageAlive}/2) | Trucks: {SurvivingTrucksCount()}/4");
                        if (stageAlive == 0)
                        {
                            _bossStage = 3;
                            SpawnGunshipStage3();
                            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Engines blown, core exposed! Destroy the Gunship Core before it rebuilds!", 4.4f);
                        }
                    }
                    else if (_bossStage == 3)
                    {
                        _seq.SetObjective($"MINI-BOSS Stage 3/3: Destroy Exposed Gunship Core! | Trucks: {SurvivingTrucksCount()}/4");
                        if (stageAlive == 0)
                        {
                            LightUpHospitalAndSpawnCarrier();
                            _seq.SetBeat(6, MissionMode.Cutscene, "ST. ORSA'S SAVED. WAIT... WHAT IS THAT?!");
                            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Driver, "Trucks are inside the courtyard! Hospital power is back online!", 3.8f);
                            DialogueSystem.Instance.Enqueue(SpeakerId.Child, "The lights came back! Look out the window, someone lit the sky!", 3.6f);
                            DialogueSystem.Instance.Enqueue(SpeakerId.Pip, "Wait... Varga, that gunship's broken blocks are pulling back together mid-air! And something colossal is rising out of the clouds!", 5.2f);
                            DialogueSystem.Instance.Enqueue(SpeakerId.Pip, "I do not have a name for that one.", 3.6f);
                        }
                    }
                    break;

                case 6: // Ending Cliffhanger Cutscene
                    if (_seq.BeatElapsed >= 16.5f)
                    {
                        gm.SetCutsceneVesselFocus(null);
                        _active = false;
                        _seq.StopMission();
                        gm.CompleteCampaignMission(
                            $"CHAPTER 3 COMPLETE: CANDLE RUN\n" +
                            $"Trucks Saved: {SurvivingTrucksCount()}/4.\n" +
                            $"A colossal Korrin Carrier awaits in Chapter 4!");
                    }
                    break;
            }
        }

        private void DamageRandomTruck()
        {
            for (int i = 0; i < _trucks.Count; i++)
            {
                if (_trucks[i] != null && _trucks[i].activeSelf)
                {
                    _truckHp[i]--;
                    if (_truckHp[i] <= 0)
                    {
                        _trucks[i].SetActive(false);
                        DialogueSystem.Instance.ClearAndPlay(SpeakerId.Driver, $"Lost Fuel Truck {i + 1}! ({SurvivingTrucksCount()}/4 left)", 3.2f);
                        if (SurvivingTrucksCount() < 2)
                        {
                            _active = false;
                            _seq.StopMission();
                            GameLoopManager.Instance.FailCampaignMission("CONVOY LOST\nFewer than two fuel trucks survived.");
                        }
                    }
                    break;
                }
            }
        }

        private void LightUpHospitalAndSpawnCarrier()
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var winMat = new Material(flat);
            winMat.SetColor("_BaseColor", Palette.TargetAccent);
            winMat.SetColor("_EmissionColor", Palette.TargetAccent * 2.4f);
            if (_hospitalWindows != null)
            {
                foreach (var mr in _hospitalWindows.GetComponentsInChildren<MeshRenderer>())
                    mr.sharedMaterial = winMat;
            }

            _carrier = new GameObject("KorrinCarrierBoss");
            _carrier.transform.position = new Vector3(0f, 155f, 620f);
            _carrier.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            // Blender 5.3 sculpted split-hull Korrin Sky Carrier .fbx + glowing blue core chasm + orbiting debris (Ref Image 3!)
            Mesh carrierMesh = VoxelAssetLibrary.LoadFbxMesh("Korrin_Carrier", () => null);
            if (carrierMesh != null)
            {
                var hullGo = MicroVoxelHeroModels.AttachMesh(_carrier.transform, "CarrierHull", carrierMesh, VoxelAssetLibrary.MetalPbrMat);
                hullGo.transform.localScale = Vector3.one * 1.45f;
            }
            else
            {
                var hullMat = new Material(flat); hullMat.SetColor("_BaseColor", Palette.PatchKorrin);
                var coreMat = new Material(flat); coreMat.SetColor("_BaseColor", Palette.LatticeCore); coreMat.SetColor("_EmissionColor", Palette.LatticeCore * 2.8f);
                for (int z = -4; z <= 4; z++)
                for (int x = -2; x <= 2; x++)
                {
                    var blk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blk.transform.SetParent(_carrier.transform, false);
                    blk.transform.localPosition = new Vector3(x * 16f, 0f, z * 16f);
                    blk.transform.localScale = Vector3.one * 16f;
                    Destroy(blk.GetComponent<Collider>());
                    blk.GetComponent<MeshRenderer>().sharedMaterial = (x == 0 && z == 0) ? coreMat : hullMat;
                }
            }

            // Blinding cyan core light + crackling arcs bridging the split carrier hull (Ref Image 3!)
            var coreLightGo = new GameObject("CarrierCoreLight");
            coreLightGo.transform.SetParent(_carrier.transform, false);
            var cl = coreLightGo.AddComponent<Light>();
            cl.type = LightType.Point;
            cl.color = Palette.EngineGlow;
            cl.range = 260f;
            cl.intensity = 140f;

            var fx = _carrier.AddComponent<LatticeBeamFX>();
            fx.beamHeight = 52f;
            fx.beamRadius = 18f;

            GameLoopManager.Instance.SetCutsceneVesselFocus(_carrier.transform);
        }

        private int CountPrimaryAlive()
        {
            int c = 0;
            foreach (var t in _waveTargets) if (t != null && t.IsAlive && !t.isSideTarget) c++;
            return c;
        }

        private void ClearTargets()
        {
            foreach (var t in _waveTargets) if (t != null) Destroy(t.gameObject);
            _waveTargets.Clear();
            GameLoopManager.Instance.Targets.Clear();
        }

        private void SpawnAaSites()
        {
            ClearTargets();
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject($"CoastalAAA_{i + 1}");
                go.transform.position = new Vector3((i - 1) * 55f, 14f, -30f + i * 35f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.isBalloon = true;
                vt.maxShellHp = 35f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnHelicopters()
        {
            ClearTargets();
            for (int i = 0; i < 10; i++)
            {
                var go = new GameObject($"AttackHeli_{i + 1}");
                go.transform.position = new Vector3((i % 2 == 0 ? -65f : 65f), 28f + (i % 3) * 8f, -20f + i * 32f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.visualKind = TargetVisualKind.AttackHelicopter;
                vt.maxShellHp = 38f;
                vt.patrolRadius = 40f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            for (int a = 0; a < 4; a++)
            {
                var go = new GameObject($"RooftopAA_{a + 1}");
                go.transform.position = new Vector3((a % 2 == 0 ? -90f : 90f), 32f, 40f + a * 45f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.visualKind = TargetVisualKind.AaTurret;
                vt.isBalloon = true;
                vt.maxShellHp = 30f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnBridgeWave()
        {
            ClearTargets();
            for (int i = 0; i < 10; i++)
            {
                var go = new GameObject($"BridgeDrone_{i + 1}");
                go.transform.position = new Vector3((i - 4.5f) * 32f, 52f + (i % 2) * 16f, 220f + (i % 3) * 28f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.maxShellHp = 34f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            for (int r = 0; r < 3; r++)
            {
                var go = new GameObject($"BridgeRebuilder_{r + 1}");
                go.transform.position = new Vector3((r - 1) * 75f, 75f, 260f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = true;
                vt.maxShellHp = 50f;
                vt.coreHp = 30f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnCausewayWave()
        {
            ClearTargets();
            for (int i = 0; i < 6; i++)
            {
                var go = new GameObject($"LatticeEscort_{i + 1}");
                go.transform.position = new Vector3((i - 2.5f) * 65f, 75f, 340f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = true;
                vt.maxShellHp = 50f;
                vt.coreHp = 30f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            for (int n = 0; n < 6; n++)
            {
                var go = new GameObject($"NightInterceptor_{n + 1}");
                go.transform.position = new Vector3((n - 2.5f) * 55f, 90f, 390f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.patrolSpeed = 24f;
                vt.maxShellHp = 42f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnGunshipStage1()
        {
            ClearTargets();
            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject($"GunshipPod_{i + 1}");
                go.transform.position = new Vector3((i - 1.5f) * 40f, 65f, 430f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.maxShellHp = 45f;
                vt.patrolRadius = 45f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnGunshipStage2()
        {
            ClearTargets();
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject($"GunshipEngine_{i + 1}");
                go.transform.position = new Vector3((i == 0 ? -35f : 35f), 72f, 440f);
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = false;
                vt.maxShellHp = 70f;
                vt.patrolRadius = 40f;
                _waveTargets.Add(vt);
                GameLoopManager.Instance.Targets.Add(vt);
            }
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }

        private void SpawnGunshipStage3()
        {
            ClearTargets();
            var core = new GameObject("GunshipCore_MiniBoss");
            core.transform.position = new Vector3(0f, 75f, 445f);
            var vt = core.AddComponent<VoxelTarget>();
            vt.isLatticeLinked = true;
            vt.maxShellHp = 55f;
            vt.coreHp = 65f;
            vt.rebuildDuration = 7.5f;
            _waveTargets.Add(vt);
            GameLoopManager.Instance.Targets.Add(vt);
            GameLoopManager.Instance.Player.CycleTarget(GameLoopManager.Instance.Targets);
        }
    }
}
