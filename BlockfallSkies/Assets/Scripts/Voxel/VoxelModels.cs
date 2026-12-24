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
    /// Procedural multi-part voxel model factory so every building, bridge, hospital,
    /// fuel truck, helicopter, bomber, and Lattice citadel reads as a distinct, detailed object.
    /// </summary>
    public static class VoxelModels
    {
        private static Material _flatMat;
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

        public static GameObject Part(Transform parent, string name, Vector3 localPos, Vector3 localScale, Color color, bool emissive = false, bool keepCollider = false)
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
                var mat = new Material(FlatMat);
                mat.SetColor("_BaseColor", color);
                mat.SetColor("_EmissionColor", color * 2.4f);
                mr.sharedMaterial = mat;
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

        /// <summary>Detailed multi-story voxel city building with facade window strips, roof rim, and street neon.</summary>
        public static GameObject CreateCityBuilding(Vector3 pos, int floors, float width, bool litWindows, System.Collections.Generic.List<GameObject> windowStore = null)
        {
            var root = new GameObject("ValmoraBuilding");
            root.transform.position = pos;

            float totalH = floors * 6f;
            // Solid building core (keeps 1 collider for fast aircraft collision!)
            Part(root.transform, "Core", new Vector3(0f, totalH * 0.5f, 0f), new Vector3(width, totalH, width), Palette.HullSecondary, false, true);

            // Roof parapet + rooftop HVAC box
            Part(root.transform, "RoofRim", new Vector3(0f, totalH + 0.6f, 0f), new Vector3(width + 0.8f, 1.2f, width + 0.8f), Palette.SkyHorizon);
            Part(root.transform, "RoofUnit", new Vector3(width * 0.2f, totalH + 1.8f, -width * 0.2f), new Vector3(2.4f, 1.6f, 2.4f), Palette.PatchKorrin);

            // Glowing window bands per floor (added to windowStore so Mission 1 blackout turns them off!)
            for (int f = 1; f < floors; f++)
            {
                float y = f * 6f;
                var win = Part(root.transform, "WinBand", new Vector3(0f, y, 0f), new Vector3(width + 0.45f, 1.8f, width + 0.45f), Palette.TargetAccent, litWindows);
                windowStore?.Add(win);
            }

            // Ground-level neon shop sign on random buildings
            if (floors >= 3)
            {
                Color signCol = (floors % 2 == 0) ? Palette.EngineGlow : Palette.PatchMismatched;
                var sign = Part(root.transform, "ShopSign", new Vector3(0f, 3.2f, width * 0.52f), new Vector3(width * 0.55f, 1.4f, 0.5f), signCol, litWindows);
                windowStore?.Add(sign);
            }

            return root;
        }

        /// <summary>Multi-tiered Lattice Sky Citadel with overhanging trusses, glowing underside core, spires & beacons.</summary>
        public static GameObject CreateLatticeCitadel(string name, Vector3 pos)
        {
            var root = new GameObject(name);
            root.transform.position = pos;

            // Main stepped hull tiers (keep colliders on main decks)
            Part(root.transform, "LowerDeck", Vector3.zero, new Vector3(54f, 8f, 54f), Palette.HullSecondary, false, true);
            Part(root.transform, "MidDeck", new Vector3(0f, 9f, 0f), new Vector3(36f, 10f, 36f), Palette.PatchKorrin, false, true);
            Part(root.transform, "UpperCitadel", new Vector3(0f, 19f, 0f), new Vector3(20f, 10f, 20f), Palette.HullSecondary, false, true);

            // 4 overhanging radial wing trusses + glowing cyan underside emitter rings
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Part(root.transform, $"Arm_{i}", dir * 32f + Vector3.up * 2f, new Vector3(16f, 5f, 12f), Palette.PatchKorrin);
                Part(root.transform, $"SubLight_{i}", dir * 24f - Vector3.up * 4.5f, new Vector3(6f, 2f, 6f), Palette.EngineGlow, true);
            }

            // Corner spires with red aviation beacons
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Part(root.transform, "Spire", new Vector3(sx * 14f, 22f, sz * 14f), new Vector3(3f, 14f, 3f), Palette.HullSecondary);
                Part(root.transform, "Beacon", new Vector3(sx * 14f, 30f, sz * 14f), new Vector3(2f, 2f, 2f), Palette.LatticeCore, true);
            }

            // Central reactor ring & luminous energy beam pouring into the city
            Part(root.transform, "ReactorRing", new Vector3(0f, -5f, 0f), new Vector3(22f, 3f, 22f), Palette.EngineGlow, true);
            Part(root.transform, "EnergyBeam", new Vector3(0f, -pos.y * 0.5f, 0f), new Vector3(11f, pos.y, 11f), Palette.EngineGlow, true);

            return root;
        }

        /// <summary>Detailed Voxel Tanker Truck with cab, windshield, 4 wheels, fuel tank, and headlights.</summary>
        public static GameObject CreateFuelTruck(string name, Vector3 pos)
        {
            var root = new GameObject(name);
            root.transform.position = pos;

            // Chassis & wheels
            Part(root.transform, "Chassis", new Vector3(0f, 0f, 0f), new Vector3(3.4f, 1.0f, 9.2f), Palette.HullSecondary);
            for (int z = -3; z <= 3; z += 3)
            for (int x = -1; x <= 1; x += 2)
                Part(root.transform, "Wheel", new Vector3(x * 1.7f, -0.6f, z * 1.1f), new Vector3(0.8f, 1.4f, 1.4f), Palette.HudPanel);

            // Cab & glowing windshield
            Part(root.transform, "Cab", new Vector3(0f, 1.4f, 2.8f), new Vector3(3.2f, 2.2f, 2.8f), Palette.HullPrimary);
            Part(root.transform, "Windshield", new Vector3(0f, 1.8f, 4.25f), new Vector3(2.6f, 0.9f, 0.25f), Palette.EngineGlow, true);

            // Cylindrical-style stepped orange fuel tank + rear taillights
            Part(root.transform, "Tank", new Vector3(0f, 1.6f, -1.6f), new Vector3(3.2f, 2.4f, 5.6f), Palette.PatchMismatched);
            Part(root.transform, "TankTop", new Vector3(0f, 2.9f, -1.6f), new Vector3(2.2f, 0.6f, 5.0f), Palette.HullPrimary);
            Part(root.transform, "HeadlightL", new Vector3(-1.1f, 0.4f, 4.3f), new Vector3(0.6f, 0.5f, 0.3f), Palette.TargetAccent, true);
            Part(root.transform, "HeadlightR", new Vector3(1.1f, 0.4f, 4.3f), new Vector3(0.6f, 0.5f, 0.3f), Palette.TargetAccent, true);
            Part(root.transform, "Taillight", new Vector3(0f, 0.4f, -4.7f), new Vector3(2.6f, 0.4f, 0.3f), Palette.LatticeCore, true);

            return root;
        }

        /// <summary>St. Orsa's Hospital with stepped wings, helipad, and glowing red medical cross.</summary>
        public static GameObject CreateHospital(Vector3 pos, out GameObject windowGroup)
        {
            var root = new GameObject("StOrsaHospital");
            root.transform.position = pos;

            Part(root.transform, "MainWing", new Vector3(0f, 14f, 0f), new Vector3(44f, 28f, 26f), Palette.HullPrimary, false, true);
            Part(root.transform, "EastWing", new Vector3(26f, 10f, 4f), new Vector3(16f, 20f, 20f), Palette.HullSecondary, false, true);
            Part(root.transform, "WestWing", new Vector3(-26f, 10f, 4f), new Vector3(16f, 20f, 20f), Palette.HullSecondary, false, true);

            // Red Medical Cross on front facade
            Part(root.transform, "CrossV", new Vector3(0f, 22f, -13.4f), new Vector3(3.2f, 10f, 0.8f), Palette.LatticeCore, true);
            Part(root.transform, "CrossH", new Vector3(0f, 22f, -13.4f), new Vector3(10f, 3.2f, 0.8f), Palette.LatticeCore, true);

            // Hospital Window Grid (starts dark, lights up gold when convoy arrives!)
            windowGroup = new GameObject("HospitalWindows");
            windowGroup.transform.SetParent(root.transform, false);
            for (int y = 6; y <= 16; y += 5)
                Part(windowGroup.transform, "WardWin", new Vector3(0f, y, -13.3f), new Vector3(36f, 2.0f, 0.5f), Palette.HullSecondary, false);

            return root;
        }

        /// <summary>Suspension/Truss Bridge with twin stone towers, road deck, and side railings.</summary>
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
