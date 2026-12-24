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
        /// Detailed voxel city building matching the reference: concrete walls, roof parapet,
        /// individual glowing cream-gold window panes on all 4 faces, and neon rooftop billboards.
        /// </summary>
        public static GameObject CreateCityBuilding(Vector3 pos, int floors, float width, bool litWindows, List<GameObject> windowStore = null)
        {
            var root = new GameObject("ValmoraBuilding");
            root.transform.position = pos;

            float floorH = 5.2f;
            float totalH = floors * floorH;
            Color wallCol = (floors % 2 == 0) ? Palette.HullSecondary : Palette.Hex("#2C3340");

            // Main building body (1 collider)
            Part(root.transform, "Core", new Vector3(0f, totalH * 0.5f, 0f), new Vector3(width, totalH, width), wallCol, false, true);

            // Stepped roof parapet + rooftop structures
            Part(root.transform, "RoofSlab", new Vector3(0f, totalH + 0.6f, 0f), new Vector3(width + 0.9f, 1.2f, width + 0.9f), Palette.SkyHorizon);
            Part(root.transform, "RoofHVAC", new Vector3(width * 0.22f, totalH + 1.8f, -width * 0.18f), new Vector3(2.6f, 1.6f, 2.6f), Palette.PatchKorrin);
            if (floors >= 5)
                Part(root.transform, "Spire", new Vector3(0f, totalH + 4.5f, 0f), new Vector3(1.1f, 7f, 1.1f), Palette.PatchKorrin);

            // Individual square glowing windows on front/back/left/right facades
            Color warmWin = Palette.Hex("#FFF1B8");
            int cols = width >= 13f ? 3 : 2;
            float spacing = width / (cols + 0.6f);
            float halfW = width * 0.5f + 0.18f;

            for (int f = 1; f < floors; f++)
            {
                float y = f * floorH - 1.2f;
                for (int c = 0; c < cols; c++)
                {
                    // Skip a few windows randomly for realistic lived-in city pattern
                    if ((f * 7 + c * 3 + (int)pos.x) % 5 == 0) continue;
                    float offset = (c - (cols - 1) * 0.5f) * spacing;
                    var wf = Part(root.transform, "WinBand", new Vector3(offset, y, halfW), new Vector3(1.9f, 1.9f, 0.35f), warmWin, litWindows, false, 1.8f);
                    var wb = Part(root.transform, "WinBand", new Vector3(offset, y, -halfW), new Vector3(1.9f, 1.9f, 0.35f), warmWin, litWindows, false, 1.8f);
                    var wl = Part(root.transform, "WinBand", new Vector3(-halfW, y, offset), new Vector3(0.35f, 1.9f, 1.9f), warmWin, litWindows, false, 1.8f);
                    var wr = Part(root.transform, "WinBand", new Vector3(halfW, y, offset), new Vector3(0.35f, 1.9f, 1.9f), warmWin, litWindows, false, 1.8f);
                    if (windowStore != null)
                    {
                        windowStore.Add(wf);
                        windowStore.Add(wb);
                        windowStore.Add(wl);
                        windowStore.Add(wr);
                    }
                }
            }

            // Bright neon billboard / storefront sign
            if (floors >= 3)
            {
                Color signCol = (floors % 3 == 0) ? Palette.EngineGlow : (floors % 3 == 1 ? Palette.Hex("#FF6B9D") : Palette.TargetAccent);
                var sign = Part(root.transform, "ShopSign", new Vector3(0f, 3.0f, halfW + 0.15f), new Vector3(width * 0.5f, 1.6f, 0.4f), signCol, litWindows, false, 2.2f);
                windowStore?.Add(sign);
            }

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

        /// <summary>
        /// Ornate multi-spire Lattice Sky Citadel matching the reference: stepped wide hull,
        /// 4 side thruster beams, warm top-deck lights, red spire beacons, and dual-core white-cyan beam.
        /// </summary>
        public static GameObject CreateLatticeCitadel(string name, Vector3 pos)
        {
            var root = new GameObject(name);
            root.transform.position = pos;

            // Wide stepped octagonal-feel floating citadel
            Part(root.transform, "LowerDeck", Vector3.zero, new Vector3(68f, 6f, 68f), Palette.HullSecondary, false, true);
            Part(root.transform, "CrossDeckA", new Vector3(0f, 1f, 0f), new Vector3(88f, 4f, 28f), Palette.PatchKorrin, false, true);
            Part(root.transform, "CrossDeckB", new Vector3(0f, 1f, 0f), new Vector3(28f, 4f, 88f), Palette.PatchKorrin, false, true);
            Part(root.transform, "MidTier", new Vector3(0f, 8f, 0f), new Vector3(44f, 8f, 44f), Palette.PatchKorrin, false, true);
            Part(root.transform, "UpperTier", new Vector3(0f, 16f, 0f), new Vector3(24f, 8f, 24f), Palette.HullSecondary, false, true);

            // Multiple spires with tiny glowing red aviation tips + warm golden deck lights
            Vector3[] spireOffsets =
            {
                new(0f, 24f, 0f),
                new(-18f, 16f, -18f), new(18f, 16f, -18f),
                new(-18f, 16f, 18f), new(18f, 16f, 18f)
            };
            for (int i = 0; i < spireOffsets.Length; i++)
            {
                float h = i == 0 ? 22f : 14f;
                Part(root.transform, $"Spire_{i}", spireOffsets[i] + Vector3.up * (h * 0.5f), new Vector3(3.2f, h, 3.2f), Palette.PatchKorrin);
                Part(root.transform, $"Beacon_{i}", spireOffsets[i] + Vector3.up * (h + 1.2f), new Vector3(1.8f, 1.8f, 1.8f), Palette.LatticeCore, true, false, 3.0f);
            }

            // 4 side cyan thruster emitter beams + underside cyan glow
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Part(root.transform, $"SideEmitter_{i}", dir * 28f - Vector3.up * 4f, new Vector3(6f, 3f, 6f), Palette.EngineGlow, true, false, 2.2f);
                Part(root.transform, $"SideBeam_{i}", dir * 28f - Vector3.up * 26f, new Vector3(2.2f, 44f, 2.2f), Palette.EngineGlow, true, false, 1.8f);
            }

            // Dual-layer luminous central energy beam (white-hot inner core + wide cyan outer glow)
            Part(root.transform, "ReactorRing", new Vector3(0f, -5f, 0f), new Vector3(24f, 4f, 24f), Palette.EngineGlow, true, false, 2.6f);
            Part(root.transform, "EnergyBeamCore", new Vector3(0f, -pos.y * 0.5f, 0f), new Vector3(8.5f, pos.y, 8.5f), Palette.Hex("#E8FAFF"), true, false, 3.2f);
            Part(root.transform, "EnergyBeamHalo", new Vector3(0f, -pos.y * 0.5f, 0f), new Vector3(14f, pos.y, 14f), Palette.EngineGlow, true, false, 2.0f);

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
