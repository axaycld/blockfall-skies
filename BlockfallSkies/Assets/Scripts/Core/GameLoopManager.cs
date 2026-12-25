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
            // Atmospheric nocturnal blue-slate horizon fog (layers distant skyline & mountains for huge real-world depth!)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Palette.Hex("#0E1A2E");
            RenderSettings.fogDensity = 0.00058f;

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
            // Real 512x512 Wet-Asphalt PBR material (Albedo + Normal + Puddle Smoothness!) for Runway 01 & avenues
            var runwayMat = VoxelAssetLibrary.WetAsphaltMat;
            var lampMat = new Material(flatShader);
            lampMat.SetColor("_BaseColor", Palette.TargetAccent);
            lampMat.SetColor("_EmissionColor", Palette.TargetAccent * 1.5f);
            var cityMat = new Material(flatShader);
            cityMat.SetColor("_BaseColor", Palette.HullSecondary);

            // Rich atmospheric Night Sky Dome (gradient + backlit clouds + moon + subtle stars — ZERO pitch black void!)
            Shader skyShader = Shader.Find("BlockfallSkies/NightSkyDome");
            if (skyShader != null)
            {
                var skyDome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyDome.name = "AtmosphericNightSkyDome";
                skyDome.transform.position = new Vector3(0f, 0f, 400f);
                skyDome.transform.localScale = Vector3.one * 7200f;
                Destroy(skyDome.GetComponent<Collider>());
                skyDome.GetComponent<MeshRenderer>().sharedMaterial = new Material(skyShader);
                skyDome.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 6 Colossal Floating Lattice Sky Citadels framed right above the skyline (matching Reference!)
            Vector3[] citadelPositions =
            {
                new(220f, 235f, 680f),    // Hero Center-Right Citadel (Citadel Three!)
                new(-360f, 265f, 820f),   // Mid-Left Citadel
                new(-40f, 225f, 1180f),   // Distant Center Citadel
                new(690f, 250f, 860f),    // Far-Right Harbor Citadel
                new(580f, 255f, 1420f),   // North-East Industrial Citadel
                new(-640f, 260f, 1340f)   // North-West Citadel
            };
            for (int i = 0; i < citadelPositions.Length; i++)
            {
                VoxelModels.CreateLatticeCitadel($"LatticePlatform_{i}", citadelPositions[i]);
                CinematicVisuals.RegisterCitadel(i, citadelPositions[i], 520f);
            }

            // =========================================================================
            // ORGANIC SCULPTED VALMORA BAY ARCHIPELAGO ISLAND TERRAIN (ZERO RECTANGLE!)
            // Jagged bays, rocky cliffs, green parks, highland ridges & 3 outer islands!
            // =========================================================================
            // Clean seamless terrain material (_BevelStrength = 0 kills giant Lego grid lines across grass & ground!)
            var terrainMat = MicroVoxelHeroModels.CreateInstanceMat();
            terrainMat.SetFloat("_BevelStrength", 0f);
            terrainMat.SetFloat("_Smoothness", 0.15f);
            var archipelagoGo = MicroVoxelHeroModels.AttachMesh(null, "ValmoraArchipelagoTerrain", MicroVoxelHeroModels.BuildValmoraArchipelagoMesh(), terrainMat);
            archipelagoGo.transform.position = new Vector3(0f, -2.5f, 0f);
            archipelagoGo.transform.localScale = new Vector3(1f, 0.28f, 1f);

            // Illuminated Bay Suspension Bridge spanning the harbor from the Airbase Peninsula to Downtown!
            var bridgeMesh = MicroVoxelHeroModels.BuildBayBridgeMesh();
            var bridgeGo = MicroVoxelHeroModels.AttachMesh(null, "ValmoraBayBridge", bridgeMesh);
            bridgeGo.transform.position = new Vector3(130f, -2f, 65f);
            bridgeGo.transform.rotation = Quaternion.Euler(0f, 12f, 0f);
            var brCol = bridgeGo.AddComponent<BoxCollider>();
            brCol.center = new Vector3(0f, 10f, 0f);
            brCol.size = new Vector3(18f, 6f, bridgeMesh.bounds.size.z * 0.96f);

            // West Lighthouse Island Beacon + Harbor Container Ships + Industrial Port Gantry Cranes!
            var lhMesh = MicroVoxelHeroModels.BuildLighthouseMesh();
            var lhGo = MicroVoxelHeroModels.AttachMesh(null, "WestIslandLighthouse", lhMesh);
            lhGo.transform.position = new Vector3(-620f, 22f, -120f);
            var lhCol = lhGo.AddComponent<BoxCollider>();
            lhCol.center = lhMesh.bounds.center;
            lhCol.size = lhMesh.bounds.size * 0.85f;

            var shipMesh = MicroVoxelHeroModels.BuildCargoShipMesh();
            (Vector3 pos, float rot)[] ships =
            {
                (new Vector3(-190f, 0.2f, 115f), 28f),
                (new Vector3(365f, 0.2f, 130f), -42f),
                (new Vector3(485f, 0.2f, 245f), 14f),
                (new Vector3(-340f, 0.2f, 260f), 72f)
            };
            foreach (var sh in ships)
            {
                var sGo = MicroVoxelHeroModels.AttachMesh(null, "HarborCargoShip", shipMesh);
                sGo.transform.position = sh.pos;
                sGo.transform.rotation = Quaternion.Euler(0f, sh.rot, 0f);
                var sCol = sGo.AddComponent<BoxCollider>();
                sCol.center = shipMesh.bounds.center;
                sCol.size = shipMesh.bounds.size * 0.9f;
            }

            var craneMesh = MicroVoxelHeroModels.BuildHarborCraneMesh();
            Vector3[] craneSpots = { new(430f, 1f, 320f), new(510f, 1f, 345f), new(590f, 1f, 380f) };
            foreach (var cp in craneSpots)
            {
                var crGo = MicroVoxelHeroModels.AttachMesh(null, "HarborGantryCrane", craneMesh);
                crGo.transform.position = cp;
                crGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                var crCol = crGo.AddComponent<BoxCollider>();
                crCol.center = craneMesh.bounds.center;
                crCol.size = craneMesh.bounds.size * 0.7f;
            }

            // =========================================================================
            // ZONE 1 (SOUTH PENINSULA): VALMORA COASTAL CARGO AIRBASE
            // =========================================================================
            var dashMat = new Material(flatShader);
            dashMat.SetColor("_BaseColor", Palette.Hex("#FFF9E6"));
            dashMat.SetColor("_EmissionColor", Palette.Hex("#FFF9E6") * 2.1f);
            var greenMat = new Material(flatShader);
            greenMat.SetColor("_BaseColor", Palette.Hex("#34D399"));
            greenMat.SetColor("_EmissionColor", Palette.Hex("#34D399") * 2.4f);
            var taxiBlueMat = new Material(flatShader);
            taxiBlueMat.SetColor("_BaseColor", Palette.EngineGlow);
            taxiBlueMat.SetColor("_EmissionColor", Palette.EngineGlow * 1.8f);

            // Wide Paved Cargo Runway 01 sitting cleanly on the sculpted South Peninsula
            var runwayStrip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            runwayStrip.name = "CargoRunway01";
            runwayStrip.transform.position = new Vector3(0f, 1.35f, -252f);
            runwayStrip.transform.localScale = new Vector3(34f, 0.6f, 436f);
            Destroy(runwayStrip.GetComponent<Collider>());
            runwayStrip.GetComponent<MeshRenderer>().sharedMaterial = runwayMat;

            for (int x = -12; x <= 12; x += 4)
            {
                var keyS = GameObject.CreatePrimitive(PrimitiveType.Cube);
                keyS.transform.position = new Vector3(x, 1.72f, -456f);
                keyS.transform.localScale = new Vector3(1.8f, 0.12f, 12f);
                Destroy(keyS.GetComponent<Collider>());
                keyS.GetComponent<MeshRenderer>().sharedMaterial = dashMat;

                var keyN = GameObject.CreatePrimitive(PrimitiveType.Cube);
                keyN.transform.position = new Vector3(x, 1.72f, -48f);
                keyN.transform.localScale = new Vector3(1.8f, 0.12f, 12f);
                Destroy(keyN.GetComponent<Collider>());
                keyN.GetComponent<MeshRenderer>().sharedMaterial = dashMat;
            }
            for (int z = -435; z <= -65; z += 18)
            {
                var dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dash.transform.position = new Vector3(0f, 1.72f, z);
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
                    var tLamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tLamp.transform.position = new Vector3(36f, 2.1f, z);
                    tLamp.transform.localScale = new Vector3(0.9f, 0.9f, 0.9f);
                    Destroy(tLamp.GetComponent<Collider>());
                    tLamp.GetComponent<MeshRenderer>().sharedMaterial = taxiBlueMat;
                }
            }

            // 3 Micro-Voxel Arched Cargo Hangars + Micro-Voxel ATC Control Tower on East Airfield Apron
            VoxelModels.CreateCargoHangar(new Vector3(88f, 1.5f, -340f), -90f);
            VoxelModels.CreateCargoHangar(new Vector3(88f, 1.5f, -260f), -90f);
            VoxelModels.CreateCargoHangar(new Vector3(88f, 1.5f, -180f), -90f);
            VoxelModels.CreateAirportATC(new Vector3(56f, 1.5f, -110f));

            // Airport Fuel Silos on West Side of Runway
            for (int c = 0; c < 6; c++)
            {
                var silo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                silo.name = "AirbaseFuelTank";
                silo.transform.position = new Vector3(-66f - (c % 2) * 20f, 7f, -310f + (c / 2) * 28f);
                silo.transform.localScale = new Vector3(13f, 6f, 13f);
                silo.GetComponent<MeshRenderer>().sharedMaterial = platformMat;
            }

            // =========================================================================
            // ZONE 2: ORGANIC REAL-WORLD VALMORA CITY DISTRICTS (ZERO RIGID GRID!)
            // Connecting illuminated avenues, Stadium, Construction Sites,
            // strictly urban footprints (ZERO overlap with green parks or water!).
            // =========================================================================
            var placedSpots = new List<Vector2>(280);
            bool CanPlaceBuilding(float x, float z, float minGap, float footprintPad = 28f)
            {
                // Verify center AND all 4 corners are strictly on urban biome (2) so ZERO buildings touch green parks!
                Vector2[] testPts =
                {
                    new(x, z),
                    new(x - footprintPad, z - footprintPad),
                    new(x + footprintPad, z - footprintPad),
                    new(x - footprintPad, z + footprintPad),
                    new(x + footprintPad, z + footprintPad)
                };
                foreach (var tp in testPts)
                {
                    if (MicroVoxelHeroModels.SampleIslandElevation(tp.x, tp.y, out int b) == 0f || b != 2)
                        return false;
                }

                float g2 = minGap * minGap;
                for (int i = 0; i < placedSpots.Count; i++)
                {
                    float dx = placedSpots[i].x - x;
                    float dz = placedSpots[i].y - z;
                    if (dx * dx + dz * dz < g2) return false;
                }
                return true;
            }

            // Illuminated Connecting Road Network linking Bridge -> Downtown -> Old Town -> Dockyards -> Stadium -> Midtown!
            void BuildConnectingRoad(Vector3 a, Vector3 b, float width)
            {
                Vector3 diff = b - a;
                float len = diff.magnitude;
                if (len < 1f) return;
                Vector3 mid = (a + b) * 0.5f;
                mid.y = 1.75f;
                var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
                road.name = "CityAvenue";
                road.transform.position = mid;
                road.transform.rotation = Quaternion.LookRotation(new Vector3(diff.x, 0f, diff.z).normalized);
                road.transform.localScale = new Vector3(width, 0.35f, len);
                Destroy(road.GetComponent<Collider>());
                road.GetComponent<MeshRenderer>().sharedMaterial = runwayMat;

                int dashes = Mathf.FloorToInt(len / 28f);
                Vector3 dir = new Vector3(diff.x, 0f, diff.z).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, dir);
                for (int i = 1; i < dashes; i++)
                {
                    Vector3 dp = a + dir * (i * 28f);
                    dp.y = 2.0f;
                    var dash = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    dash.transform.position = dp;
                    dash.transform.rotation = road.transform.rotation;
                    dash.transform.localScale = new Vector3(0.9f, 0.12f, 9f);
                    Destroy(dash.GetComponent<Collider>());
                    dash.GetComponent<MeshRenderer>().sharedMaterial = dashMat;

                    if (i % 2 == 0)
                    {
                        for (int s = -1; s <= 1; s += 2)
                        {
                            var sl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            sl.transform.position = dp + right * (s * (width * 0.52f)) + Vector3.up * 3.8f;
                            sl.transform.localScale = Vector3.one * 1.15f;
                            Destroy(sl.GetComponent<Collider>());
                            sl.GetComponent<MeshRenderer>().sharedMaterial = lampMat;
                        }
                    }
                }
            }

            Vector3 nBridge = new(152f, 1.7f, 185f);
            Vector3 nDowntown = new(110f, 1.7f, 620f);
            Vector3 nOldTown = new(-280f, 1.7f, 480f);
            Vector3 nDockyards = new(520f, 1.7f, 540f);
            Vector3 nMidtown = new(-60f, 1.7f, 980f);
            Vector3 nStadium = new(340f, 1.7f, 910f);
            Vector3 nEastEst = new(680f, 1.7f, 880f);
            Vector3 nWestInd = new(-640f, 1.7f, 820f);

            BuildConnectingRoad(nBridge, nDowntown, 16f);
            BuildConnectingRoad(nDowntown, nOldTown, 14f);
            BuildConnectingRoad(nDowntown, nDockyards, 14f);
            BuildConnectingRoad(nDowntown, nMidtown, 16f);
            BuildConnectingRoad(nDowntown, nStadium, 14f);
            BuildConnectingRoad(nStadium, nEastEst, 12f);
            BuildConnectingRoad(nOldTown, nWestInd, 12f);
            BuildConnectingRoad(nMidtown, nStadium, 12f);

            // Grand Valmora City Stadium (lit green pitch, tiered seats & 4 floodlight towers!)
            var stadiumMesh = MicroVoxelHeroModels.BuildStadiumMesh();
            var stadiumGo = MicroVoxelHeroModels.AttachMesh(null, "ValmoraCityStadium", stadiumMesh);
            stadiumGo.transform.position = new Vector3(nStadium.x, 1.6f, nStadium.z);
            stadiumGo.transform.rotation = Quaternion.Euler(0f, -15f, 0f);
            var stCol = stadiumGo.AddComponent<BoxCollider>();
            stCol.center = new Vector3(0f, 6f, 0f);
            stCol.size = new Vector3(84f, 14f, 64f);
            placedSpots.Add(new Vector2(nStadium.x, nStadium.z));

            // 4 Active Steel-Frame Construction Sites with Yellow Tower Cranes!
            var consMesh = MicroVoxelHeroModels.BuildConstructionSiteMesh();
            (Vector3 pos, float rot)[] consSites =
            {
                (new Vector3(215f, 1.6f, 675f),  12f),
                (new Vector3(-125f, 1.6f, 415f), 28f),
                (new Vector3(445f, 1.6f, 635f), -14f),
                (new Vector3(-390f, 1.6f, 575f), 18f)
            };
            foreach (var cs in consSites)
            {
                var cGo = MicroVoxelHeroModels.AttachMesh(null, "ConstructionSite", consMesh);
                cGo.transform.position = cs.pos;
                cGo.transform.rotation = Quaternion.Euler(0f, cs.rot, 0f);
                var cCol = cGo.AddComponent<BoxCollider>();
                cCol.center = new Vector3(0f, 10f, 0f);
                cCol.size = new Vector3(19f, 22f, 17f);
                placedSpots.Add(new Vector2(cs.pos.x, cs.pos.z));
            }

            // 1) Iconic Hero Landmark Skyscrapers anchoring the natural curving skyline (100m - 175m tall!)
            (Vector3 pos, int variant, int floors, float width, float rotY)[] heroTowers =
            {
                (new Vector3(95f, 1.6f, 470f),   2, 16, 29f,  12f),  // Center-left Art-Deco Spire
                (new Vector3(310f, 1.6f, 540f),  3, 15, 28f, -18f),  // Center-right Cyberpunk Cyan Glass Tower
                (new Vector3(-165f, 1.6f, 490f), 3, 14, 27f,  24f),
                (new Vector3(-340f, 1.6f, 390f), 2, 12, 26f,  16f),
                (new Vector3(440f, 1.6f, 440f),  2, 13, 27f, -22f),
                (new Vector3(130f, 1.6f, 760f),  3, 17, 30f,   5f),
                (new Vector3(-40f, 1.6f, 890f),  2, 16, 29f, -10f),
                (new Vector3(520f, 1.6f, 820f),  3, 14, 27f,  14f),
                (new Vector3(-520f, 1.6f, 760f), 2, 13, 26f, -16f),
                (new Vector3(240f, 1.6f, 990f),  3, 14, 27f,  28f)
            };
            foreach (var ht in heroTowers)
            {
                VoxelModels.CreateCityBuilding(ht.pos, ht.floors, ht.width, true, null, ht.variant, ht.rotY);
                placedSpots.Add(new Vector2(ht.pos.x, ht.pos.z));
            }

            // 2) Dense Bustling Organic Neighborhood Clusters (matching Ref Image 1's rich urban skyline!)
            (Vector2 center, float radius, int attempts, float baseAngle, float minGap, int minF, int maxF, int forcedVar)[] districts =
            {
                (new Vector2(110f, 620f),  360f, 380,   4f, 34f, 5, 11, -1), // Dense Downtown Core
                (new Vector2(-280f, 480f), 300f, 240,  18f, 38f, 3,  7,  0), // West Old Town (angled 18 deg!)
                (new Vector2(520f, 540f),  320f, 220, -14f, 40f, 3,  6,  4), // East Harbor Dockyards (angled -14 deg!)
                (new Vector2(-60f, 980f),  360f, 200, -8f,  46f, 2,  5,  1), // North Midtown & Foothill Edge
                (new Vector2(680f, 880f),  280f, 120,  26f, 52f, 2,  5,  0), // Outer East Estates
                (new Vector2(-640f, 820f), 290f, 125, -22f, 52f, 2,  5,  4)  // Outer West Industrial Pocket
            };

            foreach (var d in districts)
            {
                for (int a = 0; a < d.attempts; a++)
                {
                    // Natural Gaussian-like radial spread so clusters feel dense in the middle and loose at edges!
                    float r = d.radius * Mathf.Sqrt(Random.value) * (0.45f + 0.55f * Random.value);
                    float ang = Random.Range(0f, Mathf.PI * 2f);
                    float x = d.center.x + Mathf.Cos(ang) * r;
                    float z = d.center.y + Mathf.Sin(ang) * r;

                    if (!CanPlaceBuilding(x, z, d.minGap)) continue;

                    // Leave organic breathing room / small squares inside each neighborhood
                    float openNoise = Mathf.PerlinNoise(x * 0.006f + 12f, z * 0.006f + 3f);
                    if (openNoise > 0.72f)
                    {
                        if (Random.value < 0.65f)
                        {
                            var tree = VoxelModels.CreateVoxelTree(new Vector3(x, 1.5f, z));
                            tree.transform.localScale = Vector3.one * Random.Range(1.2f, 2.0f);
                        }
                        continue;
                    }

                    // Natural district angle + subtle organic variation per lot (never robotic 0/90 grid!)
                    float rotY = d.baseAngle + Random.Range(0, 4) * 90f + Random.Range(-11f, 11f);
                    float distNorm = Mathf.Clamp01(r / d.radius);
                    int floors = Mathf.RoundToInt(Mathf.Lerp(d.maxF, d.minF, distNorm)) + Random.Range(-1, 2);
                    floors = Mathf.Clamp(floors, 2, 12);
                    float width = Random.Range(19f, 29f);

                    bool nearWater = MicroVoxelHeroModels.SampleIslandElevation(x, z - 85f, out int sb) == 0f || sb == 1;
                    int variant = nearWater ? 4 : d.forcedVar;

                    VoxelModels.CreateCityBuilding(new Vector3(x, 1.6f, z), floors, width, true, null, variant, rotY);
                    placedSpots.Add(new Vector2(x, z));

                    // Warm amber glowing streetlamp + sidewalk foliage beside downtown blocks (Ref Image 1 street warmth!)
                    if (Random.value < 0.55f)
                    {
                        var streetLamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        streetLamp.name = "CityStreetLamp";
                        streetLamp.transform.position = new Vector3(x + Random.Range(-18f, 18f), 4.6f, z + Random.Range(-18f, 18f));
                        streetLamp.transform.localScale = new Vector3(1.25f, 1.25f, 1.25f);
                        Destroy(streetLamp.GetComponent<Collider>());
                        streetLamp.GetComponent<MeshRenderer>().sharedMaterial = lampMat;
                    }
                }
            }

            // 3) Lush Tree Groves across Parks, Rolling Hills & Coastal Cliffs
            for (int t = 0; t < 180; t++)
            {
                float x = Random.Range(-1150f, 1150f);
                float z = Random.Range(150f, 1650f);
                float elev = MicroVoxelHeroModels.SampleIslandElevation(x, z, out int biome);
                if (biome == 3)
                {
                    var tree = VoxelModels.CreateVoxelTree(new Vector3(x, Mathf.Max(2f, elev - 4f), z));
                    tree.transform.localScale = Vector3.one * Random.Range(1.4f, 2.8f);
                }
            }

            // Extra Pine Tree Clusters on the 3 Outer Archipelago Islands!
            Vector2[] treeIsles = { new(-620f, -120f), new(680f, -60f), new(-540f, -540f) };
            foreach (var ic in treeIsles)
            {
                for (int t = 0; t < 18; t++)
                {
                    Vector2 p = ic + Random.insideUnitCircle * 120f;
                    float el = MicroVoxelHeroModels.SampleIslandElevation(p.x, p.y, out int b);
                    if (b == 3 || b == 4)
                    {
                        var tr = VoxelModels.CreateVoxelTree(new Vector3(p.x, Mathf.Max(4f, el - 4f), p.y));
                        tr.transform.localScale = Vector3.one * Random.Range(1.6f, 2.9f);
                    }
                }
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
                    PlayerPlane.DamageAtWorldPoint(Player.transform.position + side * 2f, 2);
                    RadioLine = "Pip: Wing hit! Compensate roll!";
                }
            }
        }

        private void UpdateCamera()
        {
            if (_camTf == null || Player == null) return;

            if (State == LoopState.Briefing)
            {
                // Ace Combat-style heroic low-angle flyover across the glowing Bay Skyline & 4 Citadels (Ref Image 2!)
                float t = Time.time * 0.12f;
                Vector3 focus = CurrentMissionNumber == 3 ? new Vector3(0f, 45f, 320f) : new Vector3(110f, 115f, 640f);
                Vector3 orbitPos = new Vector3(Mathf.Sin(t) * 280f - 80f, 72f + Mathf.Sin(t * 1.4f) * 14f, 160f + Mathf.Cos(t) * 120f);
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
                // Heroic low-angle skyline establishing sweep -> smoothly settles behind C-130 on Runway 01!
                // Frames Valmora's glowing skyline & all 4 colossal Lattice Citadels in the upper sky (Ref Image 2!)
                float t = Mathf.Clamp01(Sequencer != null ? Sequencer.BeatElapsed / 7.5f : 1f);
                float ease = Mathf.SmoothStep(0f, 1f, t);
                Vector3 startPos = new Vector3(-115f, 52f, -150f);
                Vector3 endPos = Player.transform.position - Player.transform.forward * 28f + Player.transform.up * 5.2f + Player.transform.right * 10f;
                _camTf.position = Vector3.Lerp(startPos, endPos, ease);
                Vector3 lookTarget = Vector3.Lerp(new Vector3(110f, 135f, 680f), Player.transform.position + Player.transform.forward * 65f + Vector3.up * 12f, ease);
                _camTf.rotation = Quaternion.LookRotation(lookTarget - _camTf.position, Vector3.up);
                return;
            }

            // Low horizontal cinematic chase camera + wide FOV (eliminates tilt-shift miniature diorama look!)
            Quaternion lookRot = Quaternion.Euler(Player.FreeLookAngles.y, Player.FreeLookAngles.x, 0f);
            bool isCargo = CurrentMissionNumber == 1;
            Vector3 chaseBaseOffset = isCargo ? new Vector3(0f, 3.2f, -27.5f) : new Vector3(0f, 2.8f, -20.5f);
            Vector3 orbitOffset = Player.transform.rotation * lookRot * chaseBaseOffset;
            Vector3 chasePos = Player.transform.position + orbitOffset;
            // Slightly upward cinematic look target so Citadels & skyline tower heroically above the plane!
            Vector3 chaseLook = (Player.FollowTargetHeld && Player.CurrentTarget != null && Player.CurrentTarget.IsAlive && !Player.IsFreeLooking)
                ? Player.CurrentTarget.transform.position
                : (Player.FreeLookAngles.sqrMagnitude > 4f
                    ? Player.transform.position + Vector3.up * 1.5f
                    : Player.transform.position + Player.transform.forward * 65f + Vector3.up * 6.5f);
            Quaternion chaseRot = Quaternion.LookRotation(chaseLook - chasePos, Player.transform.up);

            // Wide cinematic FOV with speed kick (makes skyscrapers tower above you like Ace Combat!)
            var camComp = _camTf.GetComponent<Camera>();
            if (camComp != null)
            {
                float targetFov = Mathf.Lerp(68f, 76f, Mathf.InverseLerp(26f, 78f, Player.Speed));
                camComp.fieldOfView = Mathf.Lerp(camComp.fieldOfView, targetFov, 4f * Time.deltaTime);
            }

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
