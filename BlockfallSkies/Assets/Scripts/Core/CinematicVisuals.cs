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

        private struct TrafficCar { public Transform Tf; public Vector3 Dir; public float Speed; public float Limit; }
        private readonly List<TrafficCar> _traffic = new();
        private readonly List<Transform> _rainDrops = new();

        public void Initialize()
        {
            SetupPostProcessing();
            SetupMoonlight();
            BuildStormClouds();
            SetupSkyLightning();
            BuildCityTraffic();
            BuildNightRain();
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

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.82f);
            bloom.intensity.Override(1.30f);
            bloom.scatter.Override(0.76f);
            bloom.clamp.Override(9f);
            bloom.highQualityFiltering.Override(true);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.24f);
            colorAdj.contrast.Override(16f);
            colorAdj.saturation.Override(12f);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.25f);
            vig.smoothness.Override(0.48f);

            vol.profile = profile;
        }

        private void SetupMoonlight()
        {
            Light mainLight = null;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) { mainLight = l; break; }
            }
            if (mainLight == null)
            {
                var lgo = new GameObject("MoonlightDirectional");
                mainLight = lgo.AddComponent<Light>();
                mainLight.type = LightType.Directional;
            }
            mainLight.transform.rotation = Quaternion.Euler(32f, -42f, 0f);
            mainLight.color = Palette.Hex("#8FC2FF");
            mainLight.intensity = 1.45f;
            mainLight.shadows = LightShadows.Soft;
            mainLight.shadowStrength = 0.65f;

            // Warm golden city-glow fill light bouncing up from Valmora streets onto aircraft bellies & skyscrapers
            var cityFillGo = new GameObject("CityUnderbounceLight");
            cityFillGo.transform.SetParent(transform, false);
            var cityFill = cityFillGo.AddComponent<Light>();
            cityFill.type = LightType.Directional;
            cityFill.transform.rotation = Quaternion.Euler(-28f, 145f, 0f);
            cityFill.color = Palette.Hex("#FFB066");
            cityFill.intensity = 0.42f;
            cityFill.shadows = LightShadows.None;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.Hex("#13223D");
            RenderSettings.ambientEquatorColor = Palette.Hex("#111B2E");
            RenderSettings.ambientGroundColor = Palette.Hex("#2E1F12");
        }

        private void BuildStormClouds()
        {
            Shader flat = Shader.Find("BlockfallSkies/VoxelFlatAO") ?? Shader.Find("Universal Render Pipeline/Lit");
            var cloudDark = new Material(flat);
            cloudDark.SetColor("_BaseColor", Palette.Hex("#151F30"));
            var cloudMid = new Material(flat);
            cloudMid.SetColor("_BaseColor", Palette.Hex("#1E2C42"));

            var root = new GameObject("StormCloudDeck");
            root.transform.SetParent(transform, false);

            // Vast high-altitude moody storm cloud deck spanning 3.4km across the sky (real Ace Combat scale!)
            for (int c = 0; c < 64; c++)
            {
                float ang = (c / 64f) * Mathf.PI * 2f + Random.Range(-0.08f, 0.08f);
                float dist = Random.Range(480f, 1950f);
                float y = Random.Range(460f, 720f);
                Vector3 center = new Vector3(Mathf.Cos(ang) * dist, y, Mathf.Sin(ang) * dist);

                int puffs = Random.Range(3, 6);
                for (int p = 0; p < puffs; p++)
                {
                    var puff = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    puff.name = "StormCloud";
                    puff.transform.SetParent(root.transform, false);
                    puff.transform.position = center + new Vector3(
                        Random.Range(-110f, 110f),
                        Random.Range(-24f, 30f),
                        Random.Range(-110f, 110f));
                    puff.transform.localScale = new Vector3(
                        Random.Range(140f, 290f),
                        Random.Range(24f, 52f),
                        Random.Range(140f, 290f));
                    Destroy(puff.GetComponent<Collider>());
                    puff.GetComponent<MeshRenderer>().sharedMaterial = (p % 2 == 0) ? cloudDark : cloudMid;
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
                if (_flashIntensity < 0.35f)
                {
                    if (_skyBolt != null) _skyBolt.enabled = false;
                    if (_skyBranch != null) _skyBranch.enabled = false;
                }
            }

            _lightningTimer -= Time.deltaTime;
            if (_lightningTimer <= 0f)
            {
                _lightningTimer = Random.Range(4.5f, 10.5f);
                TriggerSkyLightning();
            }

            UpdateCityTraffic();
            UpdateNightRain();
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

            int[] lanes = { -490, -350, -210, -70, 70, 210, 350, 490 };
            for (int i = 0; i < 64; i++)
            {
                bool alongZ = i % 2 == 0;
                int lane = lanes[i % lanes.Length];
                float sign = (i % 4 < 2) ? 1f : -1f;
                float posAlong = Random.Range(-650f, 650f);

                var car = GameObject.CreatePrimitive(PrimitiveType.Cube);
                car.name = "TrafficLight";
                car.transform.SetParent(root.transform, false);
                car.transform.position = alongZ
                    ? new Vector3(lane + sign * 3.5f, 1.5f, posAlong)
                    : new Vector3(posAlong, 1.5f, lane + sign * 3.5f);
                car.transform.localScale = alongZ ? new Vector3(0.9f, 0.7f, 2.8f) : new Vector3(2.8f, 0.7f, 0.9f);
                Destroy(car.GetComponent<Collider>());
                car.GetComponent<MeshRenderer>().sharedMaterial = sign > 0f ? headMat : tailMat;

                _traffic.Add(new TrafficCar
                {
                    Tf = car.transform,
                    Dir = alongZ ? new Vector3(0f, 0f, sign) : new Vector3(sign, 0f, 0f),
                    Speed = Random.Range(22f, 38f),
                    Limit = 680f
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
                if (p.z > c.Limit) p.z = -c.Limit;
                else if (p.z < -c.Limit) p.z = c.Limit;
                if (p.x > c.Limit) p.x = -c.Limit;
                else if (p.x < -c.Limit) p.x = c.Limit;
                c.Tf.position = p;
            }
        }

        private void BuildNightRain()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var rainMat = new Material(unlit);
            rainMat.color = new Color(0.55f, 0.72f, 0.92f, 0.45f);

            var root = new GameObject("NightRainStreaks");
            root.transform.SetParent(transform, false);
            for (int i = 0; i < 42; i++)
            {
                var drop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                drop.transform.SetParent(root.transform, false);
                drop.transform.localScale = new Vector3(0.05f, 2.2f, 0.05f);
                drop.transform.rotation = Quaternion.Euler(14f, 0f, 10f);
                Destroy(drop.GetComponent<Collider>());
                drop.GetComponent<MeshRenderer>().sharedMaterial = rainMat;
                drop.transform.position = Random.insideUnitSphere * 45f;
                _rainDrops.Add(drop.transform);
            }
        }

        private void UpdateNightRain()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 center = cam.transform.position + cam.transform.forward * 28f;
            float dt = Time.deltaTime;
            for (int i = 0; i < _rainDrops.Count; i++)
            {
                var d = _rainDrops[i];
                if (d == null) continue;
                d.position += new Vector3(-6f, -68f, -4f) * dt;
                if ((d.position - center).sqrMagnitude > 2400f || d.position.y < center.y - 26f)
                {
                    d.position = center + new Vector3(Random.Range(-32f, 32f), Random.Range(12f, 32f), Random.Range(-28f, 32f));
                }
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
    /// Crackling electric blue-white lightning arcs running down each Lattice Citadel energy beam (Ref Images 1 & 2).
    /// </summary>
    public class LatticeBeamFX : MonoBehaviour
    {
        public float beamHeight = 190f;
        public float beamRadius = 6.5f;

        private readonly List<LineRenderer> _arcs = new();
        private float _reseedTimer;
        private static Material _arcMat;

        private void Start()
        {
            if (_arcMat == null)
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                _arcMat = new Material(unlit);
                _arcMat.color = new Color(0.75f, 0.96f, 1.0f, 1.0f) * 3.8f;
            }

            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject($"BeamLightningArc_{i}");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = _arcMat;
                lr.startWidth = i == 0 ? 1.45f : 0.85f;
                lr.endWidth = i == 0 ? 0.95f : 0.45f;
                lr.useWorldSpace = true;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                _arcs.Add(lr);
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
