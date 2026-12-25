using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    public enum TargetVisualKind
    {
        HunterDrone,
        AttackHelicopter,
        HeavyBomber,
        LatticeRebuilder,
        Balloon,
        AaTurret
    }

    /// <summary>
    /// High-detail procedural voxel model factory matching the Blockfall Skies reference visual style:
    /// grounded city blocks with individual lit windows, sidewalks, trees, neon billboards,
    /// ornate multi-spire Lattice citadels with layered white-cyan beams, and detailed vehicles.
    /// </summary>
    public static class VoxelModels
    {
        private static Material _flatMat;
        private static readonly Dictionary<Color32, Material> _emissiveCache = new();
        private static MaterialPropertyBlock _mpb;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            _flatMat = null;
            _beamShaderMat = null;
            _emissiveCache.Clear();
        }

        private static Material FlatMat
        {
            get
            {
                if (_flatMat == null)
                {
                    Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
                    _flatMat = new Material(flat);
                }
                return _flatMat;
            }
        }

        private static MaterialPropertyBlock Mpb => _mpb ??= new MaterialPropertyBlock();

        private static Material GetEmissiveMat(Color color, float intensity = 2.4f)
        {
            Color32 key = color;
            if (_emissiveCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var mat = new Material(FlatMat);
            mat.SetColor("_BaseColor", color);
            mat.SetColor("_EmissionColor", color * intensity);
            _emissiveCache[key] = mat;
            return mat;
        }

        public static GameObject Part(Transform parent, string name, Vector3 localPos, Vector3 localScale, Color color, bool emissive = false, bool keepCollider = false, float emissionIntensity = 2.4f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!keepCollider) Object.Destroy(go.GetComponent<Collider>());

            var mr = go.GetComponent<MeshRenderer>();
            if (emissive)
            {
                mr.sharedMaterial = GetEmissiveMat(color, emissionIntensity);
            }
            else
            {
                mr.sharedMaterial = FlatMat;
                Mpb.SetColor("_BaseColor", color);
                Mpb.SetColor("_EmissionColor", Color.black);
                mr.SetPropertyBlock(Mpb);
            }
            return go;
        }

        /// <summary>
        /// Instantiates one of the 5 hand-crafted ultra-detailed micro-voxel hero buildings
        /// (0: Apartment/Shopfront, 1: L-Shaped Commercial Plaza, 2: Art-Deco Spire, 3: Cyan Glass Tower, 4: Harbor Complex).
        /// </summary>
        public static GameObject CreateCityBuilding(Vector3 pos, int floors, float width, bool litWindows, List<GameObject> windowStore = null, int forcedVariant = -1, float customRotY = -999f)
        {
            var root = new GameObject("ValmoraBuilding");
            root.transform.position = pos;
            float rotY = customRotY > -900f ? customRotY : Random.Range(0, 4) * 90f;
            root.transform.rotation = Quaternion.Euler(0f, rotY, 0f);

            int[] blockPool = { 0, 1, 0, 1, 4 };
            int variant = forcedVariant >= 0 ? (forcedVariant % 5) : blockPool[Mathf.Abs((int)pos.x * 3 + (int)pos.z + floors) % blockPool.Length];
            var (shellMesh, lightsMesh) = VoxelAssetLibrary.LoadCityBuildingFbx(variant);

            bool isHeroTower = (variant == 2 || variant == 3);
            // Monumental real-world height proportions so city buildings tower above the C-130 instead of looking like toys!
            float sx = isHeroTower ? Mathf.Clamp(width / 15f, 1.30f, 1.80f) : Mathf.Clamp(width / 18f, 1.05f, 1.52f);
            float sy = isHeroTower ? Mathf.Clamp(floors / 6.2f, 1.75f, 2.70f) : Mathf.Clamp(floors / 3.6f, 1.15f, 2.15f);
            root.transform.localScale = new Vector3(sx, sy, sx);

            var shellGo = MicroVoxelHeroModels.AttachMesh(root.transform, "BuildingShell", shellMesh, VoxelAssetLibrary.ConcretePbrMat);
            var col = shellGo.AddComponent<BoxCollider>();
            // Tight masonry-core collider (allows skimming past awnings, billboards, L-notches & spires without phantom hits!)
            Vector3 bSize = shellMesh.bounds.size;
            Vector3 bCenter = shellMesh.bounds.center;
            if (isHeroTower) { bSize.y *= 0.64f; bCenter.y = bSize.y * 0.5f; }
            col.center = bCenter;
            col.size = new Vector3(bSize.x * 0.62f, bSize.y * 0.84f, bSize.z * 0.62f);

            var winGo = MicroVoxelHeroModels.AttachMesh(root.transform, "WinBand", lightsMesh, VoxelAssetLibrary.ConcretePbrMat);
            winGo.SetActive(litWindows);
            windowStore?.Add(winGo);

            return root;
        }

        public static GameObject CreateCargoHangar(Vector3 pos, float rotY)
        {
            var root = new GameObject("AirbaseCargoHangar");
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            var mesh = MicroVoxelHeroModels.BuildCargoHangarMesh();
            var go = MicroVoxelHeroModels.AttachMesh(root.transform, "HangarHull", mesh);
            var col = go.AddComponent<BoxCollider>();
            col.center = mesh.bounds.center;
            col.size = mesh.bounds.size;
            return root;
        }

        public static GameObject CreateAirportATC(Vector3 pos)
        {
            var root = new GameObject("AirbaseATCTower");
            root.transform.position = pos;
            var mesh = MicroVoxelHeroModels.BuildAirportATCMesh();
            var go = MicroVoxelHeroModels.AttachMesh(root.transform, "ATCHull", mesh);
            var col = go.AddComponent<BoxCollider>();
            col.center = mesh.bounds.center;
            col.size = mesh.bounds.size;
            return root;
        }

        /// <summary>Green voxel sidewalk tree + warm streetlamp cluster for city ground detail.</summary>
        public static GameObject CreateVoxelTree(Vector3 pos)
        {
            var root = new GameObject("VoxelTree");
            root.transform.position = pos;
            Part(root.transform, "Trunk", new Vector3(0f, 1.8f, 0f), new Vector3(1.0f, 3.6f, 1.0f), Palette.Hex("#4A3728"));
            Part(root.transform, "CanopyBase", new Vector3(0f, 4.2f, 0f), new Vector3(3.6f, 2.4f, 3.6f), Palette.Hex("#2F5A38"));
            Part(root.transform, "CanopyTop", new Vector3(0f, 5.8f, 0f), new Vector3(2.2f, 1.4f, 2.2f), Palette.Hex("#3E7348"));
            return root;
        }

        private static Material _beamShaderMat;

        private static Material BeamShaderMat
        {
            get
            {
                if (_beamShaderMat == null)
                {
                    Shader s = Shader.Find("BlockfallSkies/VoxelEnergyBeam") ?? Shader.Find("Universal Render Pipeline/Unlit");
                    _beamShaderMat = new Material(s);
                }
                return _beamShaderMat;
            }
        }

        /// <summary>
        /// Ornate multi-spire micro-voxel Lattice Sky Citadel matching Ref Images 1 & 2:
        /// ~1,300 micro-voxel citadel hull + volumetric Fresnel plasma beam + crackling blue-white lightning arcs.
        /// </summary>
        public static GameObject CreateLatticeCitadel(string name, Vector3 pos)
        {
            var root = new GameObject(name);
            root.transform.position = pos;

            // Blender 5.3 sculpted 9-spire Lattice Sky Citadel .fbx + riveted metal PBR + per-instance red alert material!
            var citadelMat = VoxelAssetLibrary.CreateCitadelInstanceMat();
            Mesh citMesh = VoxelAssetLibrary.LoadFbxMesh("Lattice_Citadel", MicroVoxelHeroModels.BuildLatticeCitadelMesh);
            var hullGo = MicroVoxelHeroModels.AttachMesh(root.transform, "CitadelHull", citMesh, citadelMat);
            hullGo.transform.localScale = Vector3.one * 2.1f;
            var col = hullGo.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 4f, 0f);
            col.size = new Vector3(72f, 22f, 72f);

            // 4 Subtle tapered glowing side thruster plumes aligned to the 4 corner thruster legs (Ref Image 1!)
            float sideOff = 13f * 1.75f * 2.1f;
            Vector3[] sideDirs = { new(-sideOff, -54f, -sideOff), new(sideOff, -54f, -sideOff), new(-sideOff, -54f, sideOff), new(sideOff, -54f, sideOff) };
            for (int i = 0; i < sideDirs.Length; i++)
            {
                var sb = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                sb.name = $"SideBeam_{i}";
                sb.transform.SetParent(root.transform, false);
                sb.transform.localPosition = sideDirs[i];
                sb.transform.localScale = new Vector3(3.6f, 42f, 3.6f);
                Object.Destroy(sb.GetComponent<Collider>());
                sb.GetComponent<MeshRenderer>().sharedMaterial = BeamShaderMat;
            }

            // Wide luminous central plasma pillar (soft feathered outer blue halo + bright white-cyan core, Ref Image 1!)
            var mainBeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            mainBeam.name = "EnergyBeamVolumetric";
            mainBeam.transform.SetParent(root.transform, false);
            mainBeam.transform.localPosition = new Vector3(0f, -pos.y * 0.5f, 0f);
            mainBeam.transform.localScale = new Vector3(38f, pos.y * 0.5f, 38f);
            Object.Destroy(mainBeam.GetComponent<Collider>());
            mainBeam.GetComponent<MeshRenderer>().sharedMaterial = BeamShaderMat;

            var innerBeam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            innerBeam.name = "EnergyBeamCore";
            innerBeam.transform.SetParent(root.transform, false);
            innerBeam.transform.localPosition = new Vector3(0f, -pos.y * 0.5f, 0f);
            innerBeam.transform.localScale = new Vector3(16f, pos.y * 0.5f, 16f);
            Object.Destroy(innerBeam.GetComponent<Collider>());
            innerBeam.GetComponent<MeshRenderer>().sharedMaterial = BeamShaderMat;

            // Real Forward+ cyan plasma pool light at street impact point + under-hull reactor light (illuminates skyscrapers & citadel!)
            var impactLightGo = new GameObject("BeamGroundGlow");
            impactLightGo.transform.SetParent(root.transform, false);
            impactLightGo.transform.localPosition = new Vector3(0f, -pos.y + 45f, 0f);
            var ptLight = impactLightGo.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = Palette.EngineGlow;
            ptLight.range = 240f;
            ptLight.intensity = 95f;

            var underLightGo = new GameObject("CitadelUnderGlow");
            underLightGo.transform.SetParent(root.transform, false);
            underLightGo.transform.localPosition = new Vector3(0f, -24f, 0f);
            var uLight = underLightGo.AddComponent<Light>();
            uLight.type = LightType.Point;
            uLight.color = Palette.EngineGlow;
            uLight.range = 190f;
            uLight.intensity = 85f;

            // Crackling animated electric lightning bolts arcing down the beam into the city!
            var fx = root.AddComponent<LatticeBeamFX>();
            fx.beamHeight = pos.y;
            fx.beamRadius = 13.5f;

            return root;
        }

        public static GameObject CreateFuelTruck(string name, Vector3 pos)
        {
            var root = new GameObject(name);
            root.transform.position = pos;

            Part(root.transform, "Chassis", Vector3.zero, new Vector3(3.4f, 1.0f, 9.2f), Palette.HullSecondary);
            for (int z = -3; z <= 3; z += 3)
            for (int x = -1; x <= 1; x += 2)
                Part(root.transform, "Wheel", new Vector3(x * 1.7f, -0.6f, z * 1.1f), new Vector3(0.8f, 1.4f, 1.4f), Palette.HudPanel);

            Part(root.transform, "Cab", new Vector3(0f, 1.4f, 2.8f), new Vector3(3.2f, 2.2f, 2.8f), Palette.HullPrimary);
            Part(root.transform, "Windshield", new Vector3(0f, 1.8f, 4.25f), new Vector3(2.6f, 0.9f, 0.25f), Palette.EngineGlow, true);
            Part(root.transform, "Tank", new Vector3(0f, 1.6f, -1.6f), new Vector3(3.2f, 2.4f, 5.6f), Palette.PatchMismatched);
            Part(root.transform, "TankTop", new Vector3(0f, 2.9f, -1.6f), new Vector3(2.2f, 0.6f, 5.0f), Palette.HullPrimary);
            Part(root.transform, "HeadlightL", new Vector3(-1.1f, 0.4f, 4.3f), new Vector3(0.6f, 0.5f, 0.3f), Palette.TargetAccent, true);
            Part(root.transform, "HeadlightR", new Vector3(1.1f, 0.4f, 4.3f), new Vector3(0.6f, 0.5f, 0.3f), Palette.TargetAccent, true);
            Part(root.transform, "Taillight", new Vector3(0f, 0.4f, -4.7f), new Vector3(2.6f, 0.4f, 0.3f), Palette.LatticeCore, true);
            return root;
        }

        public static GameObject CreateHospital(Vector3 pos, out GameObject windowGroup)
        {
            var root = new GameObject("StOrsaHospital");
            root.transform.position = pos;

            Part(root.transform, "MainWing", new Vector3(0f, 14f, 0f), new Vector3(44f, 28f, 26f), Palette.HullPrimary, false, true);
            Part(root.transform, "EastWing", new Vector3(26f, 10f, 4f), new Vector3(16f, 20f, 20f), Palette.HullSecondary, false, true);
            Part(root.transform, "WestWing", new Vector3(-26f, 10f, 4f), new Vector3(16f, 20f, 20f), Palette.HullSecondary, false, true);
            Part(root.transform, "CrossV", new Vector3(0f, 22f, -13.4f), new Vector3(3.2f, 10f, 0.8f), Palette.LatticeCore, true);
            Part(root.transform, "CrossH", new Vector3(0f, 22f, -13.4f), new Vector3(10f, 3.2f, 0.8f), Palette.LatticeCore, true);

            windowGroup = new GameObject("HospitalWindows");
            windowGroup.transform.SetParent(root.transform, false);
            for (int y = 6; y <= 16; y += 5)
                Part(windowGroup.transform, "WardWin", new Vector3(0f, y, -13.3f), new Vector3(36f, 2.0f, 0.5f), Palette.HullSecondary, false);
            return root;
        }

        public static GameObject CreateBridge(Vector3 pos)
        {
            var root = new GameObject("StOrsaBridge");
            root.transform.position = pos;

            Part(root.transform, "Deck", Vector3.zero, new Vector3(20f, 2.5f, 72f), Palette.HullSecondary, false, true);
            Part(root.transform, "RailL", new Vector3(-9.5f, 2.0f, 0f), new Vector3(1f, 2f, 72f), Palette.PatchKorrin);
            Part(root.transform, "RailR", new Vector3(9.5f, 2.0f, 0f), new Vector3(1f, 2f, 72f), Palette.PatchKorrin);

            for (int z = -22; z <= 22; z += 44)
            for (int x = -10; x <= 10; x += 20)
            {
                Part(root.transform, "Pylon", new Vector3(x, 11f, z), new Vector3(3.5f, 22f, 3.5f), Palette.PatchKorrin);
                Part(root.transform, "Beacon", new Vector3(x, 23f, z), new Vector3(1.5f, 1.5f, 1.5f), Palette.PatchMismatched, true);
            }
            return root;
        }
    }
}
