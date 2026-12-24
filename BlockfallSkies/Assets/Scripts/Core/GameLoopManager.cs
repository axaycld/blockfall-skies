using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    public enum LoopState { Briefing, Playing, Won, Lost }

    /// <summary>
    /// Stage 1 playable loop with stylized voxel ocean, floating Lattice sky platforms + energy beams,
    /// and volumetric-style voxel cloud clusters for speed/altitude sensation.
    /// </summary>
    public class GameLoopManager : MonoBehaviour
    {
        public static GameLoopManager Instance { get; private set; }

        public FlightController Player { get; private set; }
        public VoxelPlane PlayerPlane { get; private set; }
        public List<VoxelTarget> Targets { get; } = new();
        public LoopState State { get; private set; } = LoopState.Playing;
        public int SalvageBlocks { get; private set; }
        public int TargetsRemaining { get; private set; }
        public string RadioLine { get; private set; } = "Varga: Clear the five contacts. Watch the rebuilders.";
        public string EndSummaryText { get; private set; } = "";
        public string BriefingTitle { get; private set; } = "";
        public string BriefingBody { get; private set; } = "";
        public float CheckpointToastTimer { get; private set; }
        public float RadarDetectionPct { get; set; }
        public bool IsCampaignMode { get; private set; } = true;
        public int CurrentMissionNumber { get; private set; } = 1;
        public MissionSequencer Sequencer { get; private set; }
        public float MissionTimer { get; set; }

        private Mission1NightFreight _mission1;
        private Mission2HighwayRunway _mission2;
        private Mission3CandleRun _mission3;
        private float _lockCountdown = 14f;
        private float _lockImpactTimer = 0f;
        private Transform _camTf;
        private Transform _cutscenePillarFocus;
        private Transform _cutsceneDroneFocus;
        private Transform _cutsceneVesselFocus;
        private Transform _cutFollowTarget;
        private Transform _cutLookTarget;
        private Vector3 _cutFollowOffset;
        private Vector3? _customCutPos;
        private Vector3? _customCutLook;
        private Vector3 _cutStartPos;
        private Quaternion _cutStartRot;
        private float _cutsceneBlend;
        private bool _introOverviewCamera;

        public void SetCutsceneFollowTarget(Transform followTarget, Vector3 localOffset, Transform lookTarget = null)
        {
            _cutFollowTarget = followTarget;
            _cutFollowOffset = localOffset;
            _cutLookTarget = lookTarget;
        }

        public void SetCustomCutsceneCamera(Vector3? pos, Vector3? look)
        {
            if (pos.HasValue && (!_customCutPos.HasValue || Vector3.Distance(_customCutPos.Value, pos.Value) > 0.1f))
            {
                if (_camTf != null) { _cutStartPos = _camTf.position; _cutStartRot = _camTf.rotation; }
                _cutsceneBlend = 0f;
            }
            _customCutPos = pos;
            _customCutLook = look;
        }

        public void SetCutscenePillarFocus(Transform pillar)
        {
            if (pillar != null && _camTf != null) { _cutStartPos = _camTf.position; _cutStartRot = _camTf.rotation; }
            _cutscenePillarFocus = pillar;
            _cutsceneBlend = 0f;
        }

        public void SetCutsceneDroneFocus(Transform drone)
        {
            if (drone != null && _camTf != null) { _cutStartPos = _camTf.position; _cutStartRot = _camTf.rotation; }
            _cutsceneDroneFocus = drone;
            _cutsceneBlend = 0f;
        }

        public void SetCutsceneVesselFocus(Transform vessel)
        {
            if (vessel != null && _camTf != null) { _cutStartPos = _camTf.position; _cutStartRot = _camTf.rotation; }
            _cutsceneVesselFocus = vessel;
            _cutsceneBlend = 0f;
        }

        public void SetIntroOverviewCamera(bool active) => _introOverviewCamera = active;
        public Mission1NightFreight Mission1 => _mission1;
        public Mission2HighwayRunway Mission2 => _mission2;
        public Mission3CandleRun Mission3 => _mission3;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;
            var gmGo = GameObject.Find("GameManager") ?? new GameObject("GameManager");
            if (gmGo.GetComponent<GameLoopManager>() == null) gmGo.AddComponent<GameLoopManager>();
            if (gmGo.GetComponent<GameHUD>() == null) gmGo.AddComponent<GameHUD>();
        }

        private void Awake()
        {
            Instance = this;
            VoxelTarget.OnTargetDestroyed += HandleTargetDestroyed;
            if (GetComponent<DialogueSystem>() == null) gameObject.AddComponent<DialogueSystem>();
            Sequencer = GetComponent<MissionSequencer>() ?? gameObject.AddComponent<MissionSequencer>();
            _mission1 = GetComponent<Mission1NightFreight>() ?? gameObject.AddComponent<Mission1NightFreight>();
            _mission2 = GetComponent<Mission2HighwayRunway>() ?? gameObject.AddComponent<Mission2HighwayRunway>();
            _mission3 = GetComponent<Mission3CandleRun>() ?? gameObject.AddComponent<Mission3CandleRun>();
            if (GetComponent<WarAtmosphere>() == null) gameObject.AddComponent<WarAtmosphere>();
        }

        private void OnDestroy()
        {
            VoxelTarget.OnTargetDestroyed -= HandleTargetDestroyed;
        }

        private void Start()
        {
            SetupEnvironment();
            var visuals = GetComponent<CinematicVisuals>() ?? gameObject.AddComponent<CinematicVisuals>();
            visuals.Initialize();
            SpawnPlayer();
            ShowBriefing(1);
        }

        public void ShowBriefing(int missionNum)
        {
            IsCampaignMode = missionNum > 0;
            CurrentMissionNumber = missionNum;
            RadioLine = "";
            _mission1.Cleanup();
            _mission2.Cleanup();
            _mission3.Cleanup();
            _cutFollowTarget = null;
            Sequencer.StopMission();
            DialogueSystem.Instance.ClearAll();
            RadarDetectionPct = 0f;
            State = LoopState.Briefing;
            Player.SetMissionPermissions(false, false);

            switch (missionNum)
            {
                case 1:
                    BriefingTitle = "CHAPTER 1: NIGHT FREIGHT";
                    BriefingBody =
                        "THE WORLD: Valmora floats its power grid on the Lattice. Twelve years ago Dr. Vale built it to stop another Great Freeze. After Valmora tripled export prices, the neighbouring Korrin Directorate amassed ships on the northern border.\n\n" +
                        "YOUR JOB: You are Kite, a civilian cargo pilot hauling thermal batteries to District Four. Follow the six-ring approach corridor and stay clear of border noise.\n\n" +
                        "AIRCRAFT: C-130 Freighter (Unarmed, Flares Only).";
                    break;
                case 2:
                    BriefingTitle = "CHAPTER 2: HIGHWAY RUNWAY";
                    BriefingBody =
                        "SITUATION: Korrin seized the Lattice overnight. All 41 alert fighters of Valkyrie Wing vanished south before the strike. Only Patchwork Squadron remains, flying rebuilt wrecks off Highway Nine.\n\n" +
                        "YOUR JOB: Mechanics bolted salvaged fighter wings onto your cargo nose, leaving the humming 04-17 drone core sealed inside. Hold Highway Nine and protect Anvil's fuel truck across four waves.\n\n" +
                        "FAILURE CONDITION: Highway Runway destroyed (5 Hits).";
                    break;
                case 3:
                    BriefingTitle = "CHAPTER 3: CANDLE RUN";
                    BriefingBody =
                        "SITUATION: St. Orsa's Hospital on the northern ridge has twenty minutes of reserve battery left. Four fuel trucks are rolling up the blacked-out coastal road.\n\n" +
                        "YOUR JOB: Light the dark mountain hairpins with flares, clear Korrin ambushers and bridge drones, and break the Heavy Gunship blockade.\n\n" +
                        "FAILURE CONDITION: Fewer than 2 of 4 fuel trucks reach St. Orsa's.";
                    break;
                default:
                    BriefingTitle = "FREE SKIRMISH";
                    BriefingBody = "Clear 3 conventional drones and 2 Lattice Rebuilder frigates. Destroy exposed cores before reconstruction completes.";
                    break;
            }
        }

        public void LaunchFromBriefing()
        {
            if (CurrentMissionNumber == 1) StartMission1();
            else if (CurrentMissionNumber == 2) StartMission2();
            else if (CurrentMissionNumber == 3) StartMission3();
            else StartSkirmish();
        }

        public void TriggerCheckpointToast() => CheckpointToastTimer = 2.6f;

        public void RetryFromCheckpoint()
        {
            if (!Sequencer.Checkpoint.Valid)
            {
                RestartMission();
                return;
            }
            State = LoopState.Playing;
            Sequencer.Retries++;
            RadarDetectionPct = 0f;
            if (PlayerPlane.IntegrityRatio < 0.6f) PlayerPlane.RepairMissingWithSalvage(Palette.PatchMismatched, 14);
            if (CurrentMissionNumber == 1) _mission1.RestoreCheckpoint(Sequencer.Checkpoint);
            else if (CurrentMissionNumber == 2) _mission2.RestoreCheckpoint(Sequencer.Checkpoint);
            else if (CurrentMissionNumber == 3) _mission3.RestoreCheckpoint(Sequencer.Checkpoint);
        }

        public string ComputeMissionRank()
        {
            int r = Sequencer != null ? Sequencer.Retries : 0;
            float hull = PlayerPlane != null ? PlayerPlane.IntegrityRatio : 1f;
            if (r == 0 && hull >= 0.75f) return "S";
            if (r <= 1 && hull >= 0.50f) return "A";
            if (r <= 2) return "B";
            return "C";
        }

        public void StartMission1()
        {
            IsCampaignMode = true;
            CurrentMissionNumber = 1;
            State = LoopState.Playing;
            MissionTimer = 0f;
            EndSummaryText = "";
            _mission2.Cleanup();
            _mission3.Cleanup();
            foreach (var t in Targets) if (t != null) Destroy(t.gameObject);
            Targets.Clear();
            TargetsRemaining = 0;
            _mission1.Begin(Sequencer);
        }

        public void StartMission2()
        {
            IsCampaignMode = true;
            CurrentMissionNumber = 2;
            State = LoopState.Playing;
            MissionTimer = 0f;
            EndSummaryText = "";
            _mission1.Cleanup();
            _mission3.Cleanup();
            foreach (var t in Targets) if (t != null) Destroy(t.gameObject);
            Targets.Clear();
            TargetsRemaining = 0;
            _mission2.Begin(Sequencer);
        }

        public void StartMission3()
        {
            IsCampaignMode = true;
            CurrentMissionNumber = 3;
            State = LoopState.Playing;
            MissionTimer = 0f;
            EndSummaryText = "";
            _mission1.Cleanup();
            _mission2.Cleanup();
            foreach (var t in Targets) if (t != null) Destroy(t.gameObject);
            Targets.Clear();
            TargetsRemaining = 0;
            _mission3.Begin(Sequencer);
        }

        public void StartSkirmish()
        {
            IsCampaignMode = false;
            CurrentMissionNumber = 0;
            _mission1.Cleanup();
            _mission2.Cleanup();
            _mission3.Cleanup();
            Sequencer.StopMission();
            State = LoopState.Playing;
            MissionTimer = 0f;
            EndSummaryText = "";
            _lockCountdown = 14f;
            Player.SetCargoHandling(false);
            Player.SetMissionPermissions(true, true);
            PlayerPlane.BuildPatchworkFighter();
            Player.ResetFlight(new Vector3(0f, 75f, -140f), Quaternion.identity);
            SpawnTargets();
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Clear the five contacts. Watch the rebuilders.", 4.5f);
        }

        public void CompleteCampaignMission(string summary)
        {
            State = LoopState.Won;
            EndSummaryText = summary;
        }

        public void FailCampaignMission(string summary)
        {
            State = LoopState.Lost;
            EndSummaryText = summary;
        }

        private void SetupEnvironment()
        {
            // Crisp nocturnal sky & subtle far-horizon aerial perspective (ZERO muddy near fog!)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Palette.Hex("#081020");
            RenderSettings.fogDensity = 0.00022f;

            // Vast Continental Night Ocean (16km x 16km!)
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "VoxelOcean";
            sea.transform.position = Vector3.zero;
            sea.transform.localScale = new Vector3(1600f, 1f, 1600f);
            Destroy(sea.GetComponent<Collider>());
            Shader oceanShader = Shader.Find("BlockfallSkies/VoxelOcean");
            if (oceanShader != null)
            {
                sea.GetComponent<MeshRenderer>().sharedMaterial = new Material(oceanShader);
            }
            else
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                sea.GetComponent<MeshRenderer>().sharedMaterial = new Material(lit) { color = Palette.SeaBase };
            }

            Shader flatShader = Shader.Find("BlockfallSkies/VoxelFlatAO")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            var platformMat = new Material(flatShader);
            platformMat.SetColor("_BaseColor", Palette.HullSecondary);
            var beamMat = new Material(flatShader);
            beamMat.SetColor("_BaseColor", Palette.EngineGlow);
            beamMat.SetColor("_EmissionColor", Palette.EngineGlow * 2.4f);
            var beaconMat = new Material(flatShader);
            beaconMat.SetColor("_BaseColor", Palette.LatticeCore);
            beaconMat.SetColor("_EmissionColor", Palette.LatticeCore * 2.5f);
            var starMat = new Material(flatShader);
            starMat.SetColor("_BaseColor", Palette.HudText);
            starMat.SetColor("_EmissionColor", Palette.HudText * 1.5f);
            var runwayMat = new Material(flatShader);
            runwayMat.SetColor("_BaseColor", Palette.HudPanel);
            var lampMat = new Material(flatShader);
            lampMat.SetColor("_BaseColor", Palette.TargetAccent);
            lampMat.SetColor("_EmissionColor", Palette.TargetAccent * 1.5f);
            var cityMat = new Material(flatShader);
            cityMat.SetColor("_BaseColor", Palette.HullSecondary);

            // Vast starry night sky dome (320 twinkling stars at 4.8km)
            for (int s = 0; s < 320; s++)
            {
                Vector3 sp = Random.onUnitSphere * 4800f;
                if (sp.y < 420f) sp.y = Mathf.Abs(sp.y) + 460f;
                var star = GameObject.CreatePrimitive(PrimitiveType.Cube);
                star.transform.position = sp;
                star.transform.localScale = Vector3.one * Random.Range(4.0f, 8.5f);
                Destroy(star.GetComponent<Collider>());
                star.GetComponent<MeshRenderer>().sharedMaterial = starMat;
            }

            // 6 Colossal Floating Lattice Sky Citadels towering over the Valmora coastal metropolis (Ref Image 2 staggered skyline!)
            Vector3[] citadelPositions =
            {
                new(220f, 345f, 680f),    // Hero Center-Right Citadel (Citadel Three!)
                new(-360f, 385f, 820f),   // Mid-Left Citadel
                new(-40f, 320f, 1180f),   // Distant Center Citadel
                new(690f, 355f, 860f),    // Far-Right Harbor Citadel
                new(580f, 360f, 1420f),   // North-East Industrial Citadel
                new(-640f, 370f, 1340f)   // North-West Citadel
            };
            for (int i = 0; i < citadelPositions.Length; i++)
            {
                VoxelModels.CreateLatticeCitadel($"LatticePlatform_{i}", citadelPositions[i]);
                CinematicVisuals.RegisterCitadel(i, citadelPositions[i], 520f);
            }

            // =========================================================================
            // ZONE 1 (SOUTH PENINSULA): VALMORA COASTAL CARGO AIRBASE (REAL WORLD LOGIC!)
            // Cleanly separated from downtown across the shimmering Harbor Channel!
            // =========================================================================
            var airbasePad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            airbasePad.name = "ValmoraCargoAirbasePad";
            airbasePad.transform.position = new Vector3(24f, 0.5f, -265f);
            airbasePad.transform.localScale = new Vector3(310f, 1.4f, 480f);
            Destroy(airbasePad.GetComponent<Collider>());
            var apronMat = new Material(flatShader);
            apronMat.SetColor("_BaseColor", Palette.Hex("#1B212C"));
            airbasePad.GetComponent<MeshRenderer>().sharedMaterial = apronMat;

            var dashMat = new Material(flatShader);
            dashMat.SetColor("_BaseColor", Palette.Hex("#FFF9E6"));
            dashMat.SetColor("_EmissionColor", Palette.Hex("#FFF9E6") * 2.1f);
            var greenMat = new Material(flatShader);
            greenMat.SetColor("_BaseColor", Palette.Hex("#34D399"));
            greenMat.SetColor("_EmissionColor", Palette.Hex("#34D399") * 2.4f);
            var taxiBlueMat = new Material(flatShader);
            taxiBlueMat.SetColor("_BaseColor", Palette.EngineGlow);
            taxiBlueMat.SetColor("_EmissionColor", Palette.EngineGlow * 1.8f);

            // Wide Paved Cargo Runway 01 (34m wide x 440m long, z: -470..-35, clearly open toward Harbor & City!)
            var runwayStrip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            runwayStrip.name = "CargoRunway01";
            runwayStrip.transform.position = new Vector3(0f, 1.35f, -252f);
            runwayStrip.transform.localScale = new Vector3(34f, 0.5f, 436f);
            Destroy(runwayStrip.GetComponent<Collider>());
            runwayStrip.GetComponent<MeshRenderer>().sharedMaterial = runwayMat;

            // Threshold piano-key stripes + glowing centerline dashes + amber edge lights + green/red end beacons
            for (int x = -12; x <= 12; x += 4)
            {
                var keyS = GameObject.CreatePrimitive(PrimitiveType.Cube);
                keyS.transform.position = new Vector3(x, 1.65f, -456f);
                keyS.transform.localScale = new Vector3(1.8f, 0.12f, 12f);
                Destroy(keyS.GetComponent<Collider>());
                keyS.GetComponent<MeshRenderer>().sharedMaterial = dashMat;

                var keyN = GameObject.CreatePrimitive(PrimitiveType.Cube);
                keyN.transform.position = new Vector3(x, 1.65f, -48f);
                keyN.transform.localScale = new Vector3(1.8f, 0.12f, 12f);
                Destroy(keyN.GetComponent<Collider>());
                keyN.GetComponent<MeshRenderer>().sharedMaterial = dashMat;
            }
            for (int z = -435; z <= -65; z += 18)
            {
                var dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dash.transform.position = new Vector3(0f, 1.65f, z);
                dash.transform.localScale = new Vector3(1.1f, 0.12f, 8f);
                Destroy(dash.GetComponent<Collider>());
                dash.GetComponent<MeshRenderer>().sharedMaterial = dashMat;

                if (z % 36 == 0)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        lamp.transform.position = new Vector3(side * 19f, 2.3f, z);
                        lamp.transform.localScale = new Vector3(1.2f, 1.2f, 1.2f);
                        Destroy(lamp.GetComponent<Collider>());
                        lamp.GetComponent<MeshRenderer>().sharedMaterial = (z > -80) ? beaconMat : ((z < -410) ? greenMat : lampMat);
                    }
                    // Blue taxiway lights leading toward East Cargo Hangars
                    var tLamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tLamp.transform.position = new Vector3(36f, 2.1f, z);
                    tLamp.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
                    Destroy(tLamp.GetComponent<Collider>());
                    tLamp.GetComponent<MeshRenderer>().sharedMaterial = taxiBlueMat;
                }
            }

            // 3 Micro-Voxel Arched Cargo Hangars + Micro-Voxel ATC Control Tower on East Airfield Apron!
            VoxelModels.CreateCargoHangar(new Vector3(92f, 1.2f, -340f), -90f);
            VoxelModels.CreateCargoHangar(new Vector3(92f, 1.2f, -260f), -90f);
            VoxelModels.CreateCargoHangar(new Vector3(92f, 1.2f, -180f), -90f);
            VoxelModels.CreateAirportATC(new Vector3(58f, 1.2f, -110f));

            // Airport Freight Containers & Fuel Silos on West Side of Runway
            for (int c = 0; c < 6; c++)
            {
                var silo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                silo.name = "AirbaseFuelTank";
                silo.transform.position = new Vector3(-68f - (c % 2) * 20f, 7f, -310f + (c / 2) * 28f);
                silo.transform.localScale = new Vector3(13f, 6f, 13f);
                silo.GetComponent<MeshRenderer>().sharedMaterial = platformMat;
            }

            // =========================================================================
            // ZONE 2 (NORTH MAINLAND, z: +130..+1,780): MASSIVE 2.4km VALMORA METROPOLIS!
            // Separated from the Cargo Airport by a 160m Shimmering Harbor Channel!
            // =========================================================================
            var cityGround = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cityGround.name = "ValmoraCityGround";
            cityGround.transform.position = new Vector3(0f, 0.3f, 955f);
            cityGround.transform.localScale = new Vector3(2400f, 1.2f, 1650f);
            Destroy(cityGround.GetComponent<Collider>());
            Shader groundShader = Shader.Find("BlockfallSkies/VoxelCityGround") ?? flatShader;
            cityGround.GetComponent<MeshRenderer>().sharedMaterial = new Material(groundShader);

            // Sidewalk Voxel Trees along urban avenues
            for (int rx = -960; rx <= 960; rx += 192)
            {
                for (int tz = 192; tz <= 1600; tz += 192)
                    VoxelModels.CreateVoxelTree(new Vector3(rx + 12f, 0.9f, tz + 16f));
            }

            // Wall-to-Wall Dense Valmora Metropolis built cleanly from our 5 Ultra-Detailed Hero Buildings!
            for (int bx = -1056; bx <= 1056; bx += 96)
            {
                for (int bz = 192; bz <= 1632; bz += 96)
                {
                    float[] qOff = { -23f, 23f };
                    foreach (float ox in qOff)
                    foreach (float oz in qOff)
                    {
                        float x = bx + ox + Random.Range(-3f, 3f);
                        float z = bz + oz + Random.Range(-3f, 3f);
                        if (Mathf.Abs(x) > 1130f || z < 165f || z > 1720f) continue;

                        // Coastal waterfront edge uses Harbor Complex (variant 4); inner city mixes Apartment (0) & Office Plaza (1)
                        int forcedVar = (z < 245f) ? 4 : -1;
                        int floors = (z < 245f) ? Random.Range(3, 6) : Random.Range(4, 9);
                        float width = Random.Range(22f, 28f);
                        VoxelModels.CreateCityBuilding(new Vector3(x, 0.9f, z), floors, width, true, null, forcedVar);
                    }
                }
            }

            // 10 Iconic Hero Landmark Skyscrapers (Art-Deco Spire #2 & Cyberpunk Cyan Glass #3) rising across the skyline!
            (Vector3 pos, int variant, int floors)[] heroTowers =
            {
                (new Vector3(72f, 0.9f, 440f), 2, 13),    // Center-left Art-Deco Spire (Ref Image 2!)
                (new Vector3(310f, 0.9f, 520f), 3, 13),   // Center-right Cyberpunk Cyan Glass Tower (Ref Image 2!)
                (new Vector3(-185f, 0.9f, 500f), 3, 12),
                (new Vector3(-310f, 0.9f, 360f), 2, 11),
                (new Vector3(440f, 0.9f, 390f), 2, 12),
                (new Vector3(110f, 0.9f, 760f), 3, 14),
                (new Vector3(-90f, 0.9f, 920f), 2, 14),
                (new Vector3(520f, 0.9f, 840f), 3, 13),
                (new Vector3(-520f, 0.9f, 780f), 2, 12),
                (new Vector3(240f, 0.9f, 1180f), 3, 14)
            };
            foreach (var ht in heroTowers)
            {
                VoxelModels.CreateCityBuilding(ht.pos, ht.floors, 26f, true, null, ht.variant);
            }
        }

        private void SpawnPlayer()
        {
            var go = new GameObject("Kite_PatchworkFighter");
            go.transform.position = new Vector3(0f, 75f, -140f);
            PlayerPlane = go.AddComponent<VoxelPlane>();
            Player = go.AddComponent<FlightController>();

            var cam = Camera.main;
            if (cam != null)
            {
                _camTf = cam.transform;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Palette.SkyZenith;
                cam.fieldOfView = 60f;
                cam.farClipPlane = 8000f;
            }
        }

        private void SpawnTargets()
        {
            foreach (var t in Targets)
            {
                if (t != null) Destroy(t.gameObject);
            }
            Targets.Clear();

            Vector3[] positions =
            {
                new(-60f, 75f, 40f),
                new(60f, 85f, 60f),
                new(0f, 95f, 110f),
                new(-90f, 85f, 140f),
                new(90f, 90f, 150f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                var go = new GameObject(i < 3 ? $"Drone_{i + 1}" : $"Rebuilder_{i - 2}");
                go.transform.position = positions[i];
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = i >= 3;
                Targets.Add(vt);
            }

            TargetsRemaining = Targets.Count;
            Player.CycleTarget(Targets);
        }

        private void HandleTargetDestroyed(VoxelTarget target, int salvage)
        {
            SalvageBlocks += salvage;
            TargetsRemaining = Targets.FindAll(t => t != null && t.IsAlive).Count;
            if (!IsCampaignMode)
            {
                DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip,
                    target.isLatticeLinked ? "Core hit! Rebuilder is down for good." : "Splash one! Keep moving, Kite.", 3.5f);

                if (TargetsRemaining <= 0)
                {
                    State = LoopState.Won;
                    EndSummaryText = "SKIRMISH CLEAR";
                    DialogueSystem.Instance.Enqueue(SpeakerId.Varga, "Sky's clear. Bring that patchwork bird home.", 4f);
                }
            }
            if (Player.CurrentTarget == target)
            {
                Player.CycleTarget(Targets);
            }
        }

        private void Update()
        {
            UpdateCamera();
            if (CheckpointToastTimer > 0f) CheckpointToastTimer -= Time.deltaTime;
            if (State != LoopState.Playing || PlayerPlane == null || Player == null) return;

            MissionTimer += Time.deltaTime;
            bool combatActive = !IsCampaignMode || (Sequencer != null && Sequencer.CurrentMode == MissionMode.Combat);
            if (combatActive) UpdateIncomingMissilePressure();

            if (PlayerPlane.IsDestroyed)
            {
                State = LoopState.Lost;
                EndSummaryText = "AIRCRAFT LOST";
                DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Kite's down! Rescue boats, move!", 4f);
            }
        }

        private void UpdateIncomingMissilePressure()
        {
            if (!Player.IsLockedOnByEnemy)
            {
                _lockCountdown -= Time.deltaTime;
                if (_lockCountdown <= 0f)
                {
                    Player.IsLockedOnByEnemy = true;
                    _lockImpactTimer = 4.5f;
                    _lockCountdown = 15f;
                    RadioLine = "Anvil: Missile lock on your six! Pop flares (R / X)!";
                }
            }
            else
            {
                _lockImpactTimer -= Time.deltaTime;
                if (_lockImpactTimer <= 0f)
                {
                    Player.IsLockedOnByEnemy = false;
                    Vector3 side = Random.value > 0.5f ? Player.transform.right : -Player.transform.right;
                    PlayerPlane.DamageAtWorldPoint(Player.transform.position + side * 2f, 4);
                    RadioLine = "Pip: Wing hit! Compensate roll!";
                }
            }
        }

        private void UpdateCamera()
        {
            if (_camTf == null || Player == null) return;

            if (State == LoopState.Briefing)
            {
                // Ace Combat-style live 3D camera flyover during Pre-Sortie Briefing
                float t = Time.time * 0.14f;
                Vector3 focus = CurrentMissionNumber == 3 ? new Vector3(0f, 35f, 220f) : new Vector3(0f, 75f, 20f);
                Vector3 orbitPos = focus + new Vector3(Mathf.Cos(t) * 210f, 95f + Mathf.Sin(t * 1.5f) * 20f, Mathf.Sin(t) * 210f);
                _camTf.position = Vector3.Lerp(_camTf.position, orbitPos, 2.5f * Time.deltaTime);
                _camTf.rotation = Quaternion.Slerp(_camTf.rotation, Quaternion.LookRotation(focus - _camTf.position, Vector3.up), 3f * Time.deltaTime);
                return;
            }

            if (_cutFollowTarget != null)
            {
                Vector3 desired = _cutFollowTarget.TransformPoint(_cutFollowOffset);
                _camTf.position = Vector3.Lerp(_camTf.position, desired, 9f * Time.deltaTime);
                Vector3 lookAt = _cutLookTarget != null ? _cutLookTarget.position : _cutFollowTarget.position;
                _camTf.rotation = Quaternion.Slerp(_camTf.rotation, Quaternion.LookRotation(lookAt - _camTf.position, Vector3.up), 10f * Time.deltaTime);
                return;
            }

            if (_customCutPos.HasValue && _customCutLook.HasValue)
            {
                _cutsceneBlend = Mathf.MoveTowards(_cutsceneBlend, 1f, Time.deltaTime / 2.2f);
                float ease = Mathf.SmoothStep(0f, 1f, _cutsceneBlend);
                _camTf.position = Vector3.Lerp(_cutStartPos, _customCutPos.Value, ease);
                Quaternion targetRot = Quaternion.LookRotation(_customCutLook.Value - _customCutPos.Value, Vector3.up);
                _camTf.rotation = Quaternion.Slerp(_cutStartRot, targetRot, ease);
                return;
            }

            if (_introOverviewCamera)
            {
                float t = Mathf.Clamp01(Sequencer != null ? Sequencer.BeatElapsed / 6.2f : 1f);
                float ease = Mathf.SmoothStep(0f, 1f, t);
                Vector3 startPos = new Vector3(-65f, 115f, -40f);
                Vector3 endPos = Player.transform.position - Player.transform.forward * 19f + Player.transform.up * 6f + Player.transform.right * 8f;
                _camTf.position = Vector3.Lerp(startPos, endPos, ease);
                Vector3 lookTarget = Vector3.Lerp(new Vector3(0f, 55f, 60f), Player.transform.position + Vector3.up * 2f, ease);
                _camTf.rotation = Quaternion.LookRotation(lookTarget - _camTf.position, Vector3.up);
                return;
            }

            Quaternion lookRot = Quaternion.Euler(Player.FreeLookAngles.y, Player.FreeLookAngles.x, 0f);
            Vector3 orbitOffset = Player.transform.rotation * lookRot * new Vector3(0f, 5.0f, -16.5f);
            Vector3 chasePos = Player.transform.position + orbitOffset;
            Vector3 chaseLook = (Player.FollowTargetHeld && Player.CurrentTarget != null && Player.CurrentTarget.IsAlive && !Player.IsFreeLooking)
                ? Player.CurrentTarget.transform.position
                : (Player.FreeLookAngles.sqrMagnitude > 4f
                    ? Player.transform.position + Vector3.up * 1.5f
                    : Player.transform.position + Player.transform.forward * 30f);
            Quaternion chaseRot = Quaternion.LookRotation(chaseLook - chasePos, Player.transform.up);

            if (_cutsceneVesselFocus != null)
            {
                _cutsceneBlend = Mathf.MoveTowards(_cutsceneBlend, 1f, Time.deltaTime / 2.0f);
                float ease = Mathf.SmoothStep(0f, 1f, _cutsceneBlend);

                Vector3 toVessel = (_cutsceneVesselFocus.position - Player.transform.position).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, toVessel).normalized;
                Vector3 cutPos = Player.transform.position - toVessel * 48f + side * 22f - Vector3.up * 6f;
                Vector3 cutLook = Player.transform.position + toVessel * 26f + Vector3.up * 18f;
                Quaternion cutRot = Quaternion.LookRotation(cutLook - cutPos, Vector3.up);

                _camTf.position = Vector3.Lerp(_cutStartPos, cutPos, ease);
                _camTf.rotation = Quaternion.Slerp(_cutStartRot, cutRot, ease);
                return;
            }

            if (_cutsceneDroneFocus != null)
            {
                _cutsceneBlend = Mathf.MoveTowards(_cutsceneBlend, 1f, Time.deltaTime / 1.8f);
                float ease = Mathf.SmoothStep(0f, 1f, _cutsceneBlend);

                Vector3 cutPos = Player.transform.position + Player.transform.forward * 22f + Player.transform.right * 12f + Vector3.up * 5f;
                Vector3 cutLook = Vector3.Lerp(Player.transform.position, _cutsceneDroneFocus.position, 0.45f);
                Quaternion cutRot = Quaternion.LookRotation(cutLook - cutPos, Vector3.up);

                _camTf.position = Vector3.Lerp(_cutStartPos, cutPos, ease);
                _camTf.rotation = Quaternion.Slerp(_cutStartRot, cutRot, ease);
                return;
            }

            if (_cutscenePillarFocus != null)
            {
                _cutsceneBlend = Mathf.MoveTowards(_cutsceneBlend, 1f, Time.deltaTime / 2.0f);
                float ease = Mathf.SmoothStep(0f, 1f, _cutsceneBlend);

                Vector3 toPillar = (_cutscenePillarFocus.position - Player.transform.position).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, toPillar).normalized;
                Vector3 cutPos = Player.transform.position - toPillar * 38f + side * 14f + Vector3.up * 5f;
                Vector3 cutLook = Player.transform.position + toPillar * 12f + Vector3.up * 6f;
                Quaternion cutRot = Quaternion.LookRotation(cutLook - cutPos, Vector3.up);

                _camTf.position = Vector3.Lerp(_cutStartPos, cutPos, ease);
                _camTf.rotation = Quaternion.Slerp(_cutStartRot, cutRot, ease);
                return;
            }

            _camTf.position = Vector3.Lerp(_camTf.position, chasePos, 10f * Time.deltaTime);
            _camTf.rotation = Quaternion.Slerp(_camTf.rotation, chaseRot, 12f * Time.deltaTime);
        }

        public void RepairPlayerWithSalvage()
        {
            if (SalvageBlocks < 5) return;
            int fixedCount = PlayerPlane.RepairMissingWithSalvage(Palette.PatchMismatched, 5);
            if (fixedCount > 0) SalvageBlocks -= 5;
        }

        public void ResetCampaignFromBeginning()
        {
            SalvageBlocks = 0;
            _mission1.Cleanup();
            _mission2.Cleanup();
            _mission3.Cleanup();
            DialogueSystem.Instance.ClearAll();
            StartMission1();
        }

        public void RestartMission()
        {
            if (IsCampaignMode && CurrentMissionNumber == 3) StartMission3();
            else if (IsCampaignMode && CurrentMissionNumber == 2) StartMission2();
            else if (IsCampaignMode) StartMission1();
            else StartSkirmish();
        }
    }
}
