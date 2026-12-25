using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlockfallSkies
{
    /// <summary>
    /// Configures URP ACES Tonemapping + HDR Bloom + Vignette, dramatic night moonlight,
    /// layered storm cloud clusters, and periodic branching sky lightning bolts matching the references.
    /// </summary>
    public class CinematicVisuals : MonoBehaviour
    {
        private Light _lightningFlashLight;
        private float _lightningTimer = 4.5f;
        private float _flashIntensity;
        private LineRenderer _skyBolt;
        private LineRenderer _skyBranch;
        private Material _boltMat;
        private Material _stormCloudMat;
        private Material _stormCloudBrightMat;

        private struct TrafficCar { public Transform Tf; public Vector3 Dir; public float Speed; public float Limit; }
        private readonly List<TrafficCar> _traffic = new();
        private readonly List<Transform> _mistBanks = new();

        private static readonly Vector4[] _citadelPos = new Vector4[6];
        private static readonly Vector4[] _citadelCol = new Vector4[6];

        public static void RegisterCitadel(int index, Vector3 pos, float radius = 340f)
        {
            if (index < 0 || index >= 6) return;
            _citadelPos[index] = new Vector4(pos.x, pos.y, pos.z, radius);
            _citadelCol[index] = new Vector4(0.18f, 0.68f, 1.0f, 1.35f);
            PushCitadelUniforms();
        }

        public static void SetCitadelAlert(int index, float alertT)
        {
            if (index < 0 || index >= 6) return;
            Vector4 normal = new Vector4(0.18f, 0.68f, 1.0f, 1.35f);
            Vector4 redAlert = new Vector4(1.0f, 0.28f, 0.08f, 2.35f);
            _citadelCol[index] = Vector4.Lerp(normal, redAlert, Mathf.Clamp01(alertT));
            PushCitadelUniforms();
        }

        private static void PushCitadelUniforms()
        {
            Shader.SetGlobalVectorArray("_CitadelPos", _citadelPos);
            Shader.SetGlobalVectorArray("_CitadelCol", _citadelCol);
        }

        public void Initialize()
        {
            SetupPostProcessing();
            SetupMoonlight();
            BuildForwardPlusCityLights();
            BuildStormClouds();
            BuildSeaMist();
            SetupSkyLightning();
            BuildCityTraffic();
            PushCitadelUniforms();
        }

        private void SetupPostProcessing()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                cam.allowHDR = true;
                var urpData = cam.GetComponent<UniversalAdditionalCameraData>()
                    ?? cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                urpData.renderPostProcessing = true;
                urpData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }

            var volGo = new GameObject("GlobalPostProcessVolume");
            volGo.transform.SetParent(transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            // HDR ACES Filmic Pipeline + Split Toning (cool navy shadows, warm golden-amber city highlights — Ref Image 2!)
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.12f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.76f);
            bloom.clamp.Override(7.5f);
            bloom.highQualityFiltering.Override(true);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.14f);
            colorAdj.contrast.Override(16f);
            colorAdj.saturation.Override(10f);

            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(Palette.Hex("#203354"));
            split.highlights.Override(Palette.Hex("#FFE2B5"));
            split.balance.Override(-12f);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.24f);
            vig.smoothness.Override(0.50f);

            vol.profile = profile;
        }

        private void SetupMoonlight()
        {
            Light mainLight = null;
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l.type == LightType.Directional) { mainLight = l; break; }
            }
            if (mainLight == null)
            {
                var lgo = new GameObject("MoonlightDirectional");
                mainLight = lgo.AddComponent<Light>();
                mainLight.type = LightType.Directional;
            }
            // Realistic physical night moonlight: single crisp directional key light + deep night shadow sides!
            mainLight.transform.rotation = Quaternion.Euler(32f, -42f, 0f);
            mainLight.color = Palette.Hex("#B6D0FA");
            mainLight.intensity = 1.18f;
            mainLight.shadows = LightShadows.Soft;
            mainLight.shadowStrength = 0.85f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.Hex("#0E182B");
            RenderSettings.ambientEquatorColor = Palette.Hex("#080E1A");
            RenderSettings.ambientGroundColor = Palette.Hex("#0C0A09");
        }

        /// <summary>
        /// Spawns 38 real Unity 6 URP Forward+ local PointLights across Valmora's street canyons,
        /// neon plazas, Bay Bridge, Airbase Hangars & Runway so surrounding walls, roads, water & C-130
        /// catch authentic multi-color nocturnal bounce light (Ref Image 2!).
        /// </summary>
        private void BuildForwardPlusCityLights()
        {
            var root = new GameObject("ForwardPlusCityLights");
            root.transform.SetParent(transform, false);

            void AddLight(string name, Vector3 pos, Color col, float range, float intensity)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.position = pos;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = col;
                l.range = range;
                l.intensity = intensity;
                l.shadows = LightShadows.None;
            }

            Color warmGold  = Palette.Hex("#FFA94D");
            Color warmPeach = Palette.Hex("#FFBE78");
            Color cyanNeon  = Palette.Hex("#38BDF8");
            Color pinkNeon  = Palette.Hex("#FF5E9C");
            Color hangarLit = Palette.Hex("#FFD17A");

            // Airbase Runway, Hangar Bays & ATC Tower real Forward+ pools (illuminates wet asphalt & C-130!)
            AddLight("HangarLight_0", new Vector3(68f, 14f, -340f), hangarLit, 95f, 38f);
            AddLight("HangarLight_1", new Vector3(68f, 14f, -260f), hangarLit, 95f, 38f);
            AddLight("HangarLight_2", new Vector3(68f, 14f, -180f), hangarLit, 95f, 38f);
            AddLight("ATCLight",      new Vector3(48f, 28f, -110f), cyanNeon,  90f, 32f);
            AddLight("RunwayLightS",  new Vector3(0f,  16f, -360f), warmPeach, 110f, 24f);
            AddLight("RunwayLightN",  new Vector3(0f,  16f,  -85f), warmPeach, 110f, 24f);

            // Bay Bridge warm deck lamps reflecting on the harbor water below!
            AddLight("BridgeLightA",  new Vector3(122f, 18f,   10f), warmGold, 105f, 34f);
            AddLight("BridgeLightB",  new Vector3(138f, 18f,  115f), warmGold, 105f, 34f);

            // Downtown, Old Town, Dockyards & Midtown rich warm amber street-canyon & neon GI pools (Ref Image 1!)
            (Vector3 pos, Color col, float range, float intensity)[] cityPools =
            {
                (new Vector3( 110f, 32f, 470f), warmGold,  210f, 118f),
                (new Vector3( 285f, 40f, 540f), cyanNeon,  185f,  84f),
                (new Vector3(  20f, 30f, 620f), warmPeach, 210f, 112f),
                (new Vector3( 185f, 34f, 690f), pinkNeon,  175f,  78f),
                (new Vector3(-165f, 34f, 490f), warmGold,  195f,  98f),
                (new Vector3(-310f, 28f, 420f), warmGold,  195f,  95f),
                (new Vector3(-240f, 28f, 560f), warmPeach, 195f,  92f),
                (new Vector3( 430f, 30f, 450f), warmGold,  195f,  92f),
                (new Vector3( 520f, 28f, 560f), cyanNeon,  180f,  74f),
                (new Vector3( 130f, 42f, 770f), warmGold,  210f, 108f),
                (new Vector3( -40f, 38f, 890f), warmGold,  210f, 105f),
                (new Vector3( 340f, 44f, 910f), warmPeach, 225f, 115f), // Stadium floodlight glow!
                (new Vector3( 520f, 36f, 820f), pinkNeon,  180f,  76f),
                (new Vector3(-520f, 34f, 760f), warmGold,  195f,  86f),
                (new Vector3( 240f, 38f, 990f), cyanNeon,  190f,  82f),
                (new Vector3(-160f, 30f, 780f), warmGold,  195f,  88f),
                (new Vector3( 660f, 30f, 880f), warmPeach, 190f,  76f),
                (new Vector3(-620f, 30f, 820f), warmGold,  190f,  76f),
                (new Vector3(  80f, 30f, 310f), warmGold,  195f,  98f),
                (new Vector3( 260f, 30f, 340f), pinkNeon,  175f,  72f),
                (new Vector3(-120f, 28f, 320f), warmPeach, 195f,  94f),
                (new Vector3(-620f, 54f,-120f), warmPeach, 145f,  55f)  // West Island Lighthouse glow!
            };
            for (int i = 0; i < cityPools.Length; i++)
                AddLight($"CityPool_{i}", cityPools[i].pos, cityPools[i].col, cityPools[i].range, cityPools[i].intensity);
        }

        private void BuildStormClouds()
        {
            Shader cloudShader = Shader.Find("BlockfallSkies/StormCloudBillboard") ?? Shader.Find("Universal Render Pipeline/Unlit");
            Texture2D cloudTex = Resources.Load<Texture2D>("Textures/StormCloud_Alpha");

            _stormCloudMat = new Material(cloudShader);
            if (cloudTex != null) _stormCloudMat.SetTexture("_MainTex", cloudTex);
            _stormCloudMat.SetColor("_Tint", new Color(0.16f, 0.25f, 0.42f, 0.40f));
            _stormCloudMat.SetFloat("_LightningBoost", 0f);

            _stormCloudBrightMat = new Material(cloudShader);
            if (cloudTex != null) _stormCloudBrightMat.SetTexture("_MainTex", cloudTex);
            _stormCloudBrightMat.SetColor("_Tint", new Color(0.24f, 0.36f, 0.56f, 0.34f));
            _stormCloudBrightMat.SetFloat("_LightningBoost", 0f);

            var root = new GameObject("StormCloudDeck");
            root.transform.SetParent(transform, false);

            // Dramatic high-altitude backlit volumetric storm cloud banks (never dark cutouts behind Citadels!)
            for (int c = 0; c < 64; c++)
            {
                float ang = (c / 64f) * Mathf.PI * 2f + Random.Range(-0.07f, 0.07f);
                float dist = Random.Range(950f, 2750f);
                float y = Random.Range(460f, 920f);
                Vector3 center = new Vector3(Mathf.Cos(ang) * dist, y, Mathf.Sin(ang) * dist + 250f);
                Vector3 toCenter = (new Vector3(0f, y * 0.6f, 350f) - center).normalized;
                Quaternion faceIn = Quaternion.LookRotation(-toCenter, Vector3.up);

                int layers = Random.Range(2, 4);
                for (int p = 0; p < layers; p++)
                {
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quad.name = $"VolumetricCloud_{c}_{p}";
                    quad.transform.SetParent(root.transform, false);
                    quad.transform.position = center + new Vector3(
                        Random.Range(-180f, 180f),
                        Random.Range(-45f, 55f),
                        Random.Range(-180f, 180f));
                    quad.transform.rotation = faceIn * Quaternion.Euler(Random.Range(-18f, 24f), Random.Range(-22f, 22f), Random.Range(-14f, 14f));
                    float w = Random.Range(420f, 880f);
                    float h = Random.Range(210f, 430f);
                    quad.transform.localScale = new Vector3(w, h, 1f);
                    Destroy(quad.GetComponent<Collider>());
                    var mr = quad.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = (p == 0) ? _stormCloudMat : _stormCloudBrightMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
        }

        private void SetupSkyLightning()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _boltMat = new Material(unlit);
            _boltMat.color = new Color(0.78f, 0.94f, 1f, 1f) * 3.5f;

            _skyBolt = CreateBoltRenderer("SkyLightningMain", 2.4f);
            _skyBranch = CreateBoltRenderer("SkyLightningBranch", 1.3f);

            var flashGo = new GameObject("LightningFlashLight");
            flashGo.transform.SetParent(transform, false);
            _lightningFlashLight = flashGo.AddComponent<Light>();
            _lightningFlashLight.type = LightType.Directional;
            _lightningFlashLight.color = Palette.Hex("#B8E4FF");
            _lightningFlashLight.intensity = 0f;
        }

        private LineRenderer CreateBoltRenderer(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = _boltMat;
            lr.startWidth = width;
            lr.endWidth = width * 0.25f;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        private void Update()
        {
            if (_lightningFlashLight == null) return;

            if (_flashIntensity > 0f)
            {
                _flashIntensity = Mathf.MoveTowards(_flashIntensity, 0f, Time.deltaTime * 6.5f);
                _lightningFlashLight.intensity = _flashIntensity;
                if (_stormCloudMat != null) _stormCloudMat.SetFloat("_LightningBoost", _flashIntensity * 1.15f);
                if (_stormCloudBrightMat != null) _stormCloudBrightMat.SetFloat("_LightningBoost", _flashIntensity * 1.65f);
                if (_flashIntensity < 0.35f)
                {
                    if (_skyBolt != null) _skyBolt.enabled = false;
                    if (_skyBranch != null) _skyBranch.enabled = false;
                }
            }
            else if (_stormCloudMat != null)
            {
                _stormCloudMat.SetFloat("_LightningBoost", 0f);
                if (_stormCloudBrightMat != null) _stormCloudBrightMat.SetFloat("_LightningBoost", 0f);
            }

            _lightningTimer -= Time.deltaTime;
            if (_lightningTimer <= 0f)
            {
                _lightningTimer = Random.Range(4.5f, 10.5f);
                TriggerSkyLightning();
            }

            UpdateCityTraffic();
            UpdateSeaMist();
        }

        private void BuildSeaMist()
        {
            Shader mistShader = Shader.Find("BlockfallSkies/VoxelSeaMist");
            if (mistShader == null) return;
            var mistMat = new Material(mistShader);
            mistMat.SetColor("_TintColor", Palette.Hex("#1E314D"));
            mistMat.SetFloat("_Opacity", 0.24f);
            mistMat.SetFloat("_ScrollSpeed", 0.045f);

            var root = new GameObject("AtmosphericSeaMist");
            root.transform.SetParent(transform, false);

            // Drifting low-lying atmospheric mist blankets over the Harbor Channel, outer sea & bay horizon
            Vector3[] centers =
            {
                new(-180f, 12f, 90f),
                new( 140f, 14f, 110f),
                new( 420f, 16f, 160f),
                new(-440f, 16f, 180f),
                new(-620f, 22f, -140f),
                new( 680f, 24f, -80f),
                new(   0f, 28f, 650f),
                new(-560f, 34f, 880f),
                new( 560f, 34f, 880f),
                new(   0f, 45f, 1380f),
                new(-920f, 38f, 320f),
                new( 920f, 38f, 320f),
                new(   0f, 22f, -680f),
                new(-480f, 24f, -520f),
                new( 480f, 24f, -520f)
            };

            for (int i = 0; i < centers.Length; i++)
            {
                var sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
                sheet.name = $"SeaMist_{i}";
                sheet.transform.SetParent(root.transform, false);
                sheet.transform.position = centers[i];
                sheet.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
                float sz = Random.Range(420f, 780f);
                sheet.transform.localScale = new Vector3(sz, sz, 1f);
                Destroy(sheet.GetComponent<Collider>());
                var mr = sheet.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mistMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _mistBanks.Add(sheet.transform);
            }
        }

        private void UpdateSeaMist()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _mistBanks.Count; i++)
            {
                var m = _mistBanks[i];
                if (m == null) continue;
                m.position += new Vector3(6.5f, 0f, 2.2f) * dt;
                if (m.position.x > 1650f)
                    m.position = new Vector3(-1650f, m.position.y, m.position.z);
            }
        }

        private void BuildCityTraffic()
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var headMat = new Material(flat);
            headMat.SetColor("_BaseColor", Palette.Hex("#FFF7D6"));
            headMat.SetColor("_EmissionColor", Palette.Hex("#FFF7D6") * 2.8f);
            var tailMat = new Material(flat);
            tailMat.SetColor("_BaseColor", Palette.LatticeCore);
            tailMat.SetColor("_EmissionColor", Palette.LatticeCore * 2.8f);

            var root = new GameObject("CityStreetTraffic");
            root.transform.SetParent(transform, false);

            int[] lanes = { -768, -576, -384, -192, 0, 192, 384, 576, 768 };
            for (int i = 0; i < 84; i++)
            {
                bool alongZ = i % 2 == 0;
                int lane = lanes[i % lanes.Length];
                float sign = (i % 4 < 2) ? 1f : -1f;
                float posAlong = alongZ ? Random.Range(140f, 1450f) : Random.Range(-950f, 950f);

                var car = GameObject.CreatePrimitive(PrimitiveType.Cube);
                car.name = "TrafficLight";
                car.transform.SetParent(root.transform, false);
                car.transform.position = alongZ
                    ? new Vector3(lane + sign * 3.5f, 1.5f, posAlong)
                    : new Vector3(posAlong, 1.5f, Mathf.Abs(lane) + 220f + sign * 3.5f);
                car.transform.localScale = alongZ ? new Vector3(0.9f, 0.7f, 2.8f) : new Vector3(2.8f, 0.7f, 0.9f);
                Destroy(car.GetComponent<Collider>());
                car.GetComponent<MeshRenderer>().sharedMaterial = sign > 0f ? headMat : tailMat;

                _traffic.Add(new TrafficCar
                {
                    Tf = car.transform,
                    Dir = alongZ ? new Vector3(0f, 0f, sign) : new Vector3(sign, 0f, 0f),
                    Speed = Random.Range(22f, 38f),
                    Limit = 1480f
                });
            }
        }

        private void UpdateCityTraffic()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _traffic.Count; i++)
            {
                var c = _traffic[i];
                if (c.Tf == null) continue;
                Vector3 p = c.Tf.position + c.Dir * (c.Speed * dt);
                if (p.z > 1480f) p.z = 140f;
                else if (p.z < 140f) p.z = 1480f;
                if (p.x > 1050f) p.x = -1050f;
                else if (p.x < -1050f) p.x = 1050f;
                c.Tf.position = p;
            }
        }

        private void TriggerSkyLightning()
        {
            Vector3 anchor = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            Vector3 top = anchor + new Vector3(Mathf.Cos(ang) * Random.Range(420f, 760f), 340f, Mathf.Sin(ang) * Random.Range(420f, 760f));
            Vector3 bot = top + new Vector3(Random.Range(-70f, 70f), -220f, Random.Range(-70f, 70f));

            FillJaggedLine(_skyBolt, top, bot, 9, 26f);
            Vector3 mid = Vector3.Lerp(top, bot, 0.42f);
            Vector3 branchEnd = mid + new Vector3(Random.Range(-90f, 90f), -95f, Random.Range(-90f, 90f));
            FillJaggedLine(_skyBranch, mid, branchEnd, 6, 18f);

            _skyBolt.enabled = true;
            _skyBranch.enabled = true;
            _lightningFlashLight.transform.rotation = Quaternion.LookRotation((anchor - top).normalized);
            _flashIntensity = 1.6f;
        }

        public static void FillJaggedLine(LineRenderer lr, Vector3 a, Vector3 b, int segments, float jitter)
        {
            if (lr == null) return;
            lr.positionCount = segments + 1;
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector3 p = Vector3.Lerp(a, b, t);
                if (i > 0 && i < segments)
                {
                    p += new Vector3(
                        Random.Range(-jitter, jitter),
                        Random.Range(-jitter * 0.25f, jitter * 0.25f),
                        Random.Range(-jitter, jitter));
                }
                lr.SetPosition(i, p);
            }
        }
    }

    /// <summary>
    /// Crackling electric blue-white lightning arcs + floating plasma motes running inside each
    /// Lattice Citadel energy beam (Ref Images 1 & 2).
    /// </summary>
    public class LatticeBeamFX : MonoBehaviour
    {
        public float beamHeight = 190f;
        public float beamRadius = 6.5f;

        private readonly List<LineRenderer> _arcs = new();
        private readonly List<Transform> _motes = new();
        private readonly List<float> _moteSpeeds = new();
        private float _reseedTimer;
        private static Material _arcMat;
        private static Material _moteMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetArcMat()
        {
            _arcMat = null;
            _moteMat = null;
        }

        private void Start()
        {
            if (_arcMat == null)
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                _arcMat = new Material(unlit);
                _arcMat.color = new Color(0.75f, 0.96f, 1.0f, 1.0f) * 3.0f;
            }
            if (_moteMat == null)
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                _moteMat = new Material(unlit);
                _moteMat.color = new Color(0.84f, 0.97f, 1.0f, 1.0f) * 3.6f;
            }

            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject($"BeamLightningArc_{i}");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = _arcMat;
                lr.startWidth = i == 0 ? 1.25f : 0.65f;
                lr.endWidth = i == 0 ? 0.85f : 0.35f;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                _arcs.Add(lr);
            }

            // 16 sparkling luminous energy motes rising/drifting inside the plasma column (Ref Image 1!)
            for (int m = 0; m < 16; m++)
            {
                var mote = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mote.name = $"BeamMote_{m}";
                mote.transform.SetParent(transform, false);
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float rad = Random.Range(2.5f, beamRadius * 1.18f);
                mote.transform.localPosition = new Vector3(Mathf.Cos(ang) * rad, -Random.Range(8f, beamHeight - 8f), Mathf.Sin(ang) * rad);
                float sz = Random.Range(0.75f, 1.85f);
                mote.transform.localScale = new Vector3(sz, sz * Random.Range(1.2f, 2.6f), sz);
                Destroy(mote.GetComponent<Collider>());
                var mr = mote.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _moteMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _motes.Add(mote.transform);
                _moteSpeeds.Add(Random.Range(14f, 34f) * (m % 3 == 0 ? -1f : 1f));
            }
            ReseedArcs();
        }

        private void Update()
        {
            _reseedTimer -= Time.deltaTime;
            if (_reseedTimer <= 0f)
            {
                _reseedTimer = Random.Range(0.06f, 0.14f);
                ReseedArcs();
            }

            float dt = Time.deltaTime;
            for (int i = 0; i < _motes.Count; i++)
            {
                var mt = _motes[i];
                if (mt == null) continue;
                Vector3 lp = mt.localPosition;
                lp.y += _moteSpeeds[i] * dt;
                if (lp.y > -6f) lp.y = -beamHeight + 6f;
                else if (lp.y < -beamHeight + 6f) lp.y = -6f;
                mt.localPosition = lp;
            }
        }

        private void ReseedArcs()
        {
            Vector3 top = transform.position - Vector3.up * 4f;
            Vector3 bot = new Vector3(transform.position.x, 1f, transform.position.z);
            for (int i = 0; i < _arcs.Count; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector3 offTop = new Vector3(Mathf.Cos(ang) * beamRadius * 0.5f, 0f, Mathf.Sin(ang) * beamRadius * 0.5f);
                Vector3 offBot = new Vector3(Mathf.Cos(ang + 1.2f) * beamRadius, 0f, Mathf.Sin(ang + 1.2f) * beamRadius);
                CinematicVisuals.FillJaggedLine(_arcs[i], top + offTop, bot + offBot, 10, beamRadius * 0.85f);
            }
        }
    }

    /// <summary>Spins C-130 turboprop propeller blades smoothly.</summary>
    public class C130PropSpinner : MonoBehaviour
    {
        public float speed = 1080f;
        private void Update() => transform.Rotate(0f, 0f, speed * Time.deltaTime, Space.Self);
    }
}
