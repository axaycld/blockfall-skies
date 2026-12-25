using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlockfallSkies
{
    public enum TimeOfDay { Day, Dawn, Dusk, Night }

    /// <summary>Sun, sky, haze, ambient light, reflections and post-processing for each time of day.</summary>
    public class Atmosphere : MonoBehaviour
    {
        public static Atmosphere Instance { get; private set; }
        private static readonly Vector4[] CitPos = new Vector4[6], CitCol = new Vector4[6];
        private Light _sun; private ReflectionProbe _probe; private ColorAdjustments _grade; private Bloom _bloom;
        private float _blackout, _blackoutTarget;
        private static Color Lin(string hex, float k = 1f) => Palette.Hex(hex).linear * k;

        private void Awake()
        {
            Instance = this;
            foreach (var l in FindObjectsByType<Light>()) if (l.type == LightType.Directional) _sun = l;
            if (_sun == null) { _sun = new GameObject("Sun").AddComponent<Light>(); _sun.type = LightType.Directional; }
            _sun.shadows = LightShadows.Soft;
            RenderSettings.skybox = new Material(Shader.Find("BlockfallSkies/Sky"));
            RenderSettings.fog = false;
            RenderSettings.sun = _sun;

            _probe = new GameObject("SkyReflection").AddComponent<ReflectionProbe>();
            _probe.mode = ReflectionProbeMode.Realtime; _probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting; _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            _probe.size = Vector3.one * 60000f; _probe.cullingMask = 0; _probe.resolution = 128; _probe.hdr = true; _probe.clearFlags = ReflectionProbeClearFlags.Skybox;

            var vol = new GameObject("PostProcessing").AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 100f;
            var p = vol.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = p.Add<Tonemapping>(true); tm.mode.value = TonemappingMode.ACES;
            _bloom = p.Add<Bloom>(true); _bloom.threshold.value = 1.15f; _bloom.scatter.value = .62f; _bloom.highQualityFiltering.value = false;
            _grade = p.Add<ColorAdjustments>(true);
            var vg = p.Add<Vignette>(true); vg.intensity.value = .2f; vg.smoothness.value = .5f;
        }

        public void Set(TimeOfDay t)
        {
            Vector3 sun, moon = new Vector3(-.35f, .42f, .84f).normalized;
            Color sunCol, zen, hor, glow; float cloud, stars, fog, night, exposure, intensity; Color sunLight;
            switch (t)
            {
                case TimeOfDay.Dawn:
                    sun = new Vector3(.80f, .17f, .52f).normalized; sunCol = Lin("#FFB878", 1.6f); sunLight = Palette.Hex("#FFC592"); intensity = 2.3f;
                    zen = Lin("#4A72AE", .72f); hor = Lin("#E6B084", .78f); glow = Lin("#FFA040", 1.05f); cloud = .52f; stars = 0f; fog = .000105f; night = .22f; exposure = .4f; break;
                case TimeOfDay.Dusk:
                    sun = new Vector3(-.86f, .035f, .50f).normalized; sunCol = Lin("#6E86B8", .22f); sunLight = Palette.Hex("#A9C2F0"); intensity = .85f;
                    zen = Lin("#0E1A34", .30f); hor = Lin("#2C4266", .26f); glow = Lin("#C06A48", .16f); cloud = .55f; stars = .35f; fog = .000085f; night = .9f; exposure = .75f; break;
                case TimeOfDay.Night:
                    sun = new Vector3(-.86f, -.25f, .50f).normalized; sunCol = Lin("#7F9CD0", .10f); sunLight = Palette.Hex("#9DB9F0"); intensity = 1.04f;
                    zen = Lin("#101C38", .28f); hor = Lin("#3A4C70", .20f); glow = Lin("#4A5C88", .1f); cloud = .45f; stars = 1f; fog = .00008f; night = 1f; exposure = 1.25f; break;
                default:
                    sun = new Vector3(.45f, .68f, -.58f).normalized; sunCol = Lin("#FFF3DE", 1.8f); sunLight = Palette.Hex("#FFF4E2"); intensity = 2.6f;
                    zen = Lin("#2F68B4", .85f); hor = Lin("#B4CCE0", .85f); glow = Lin("#FFF0D0", .35f); cloud = .58f; stars = 0f; fog = .00009f; night = 0f; exposure = .1f; break;
            }
            bool moonlit = t is TimeOfDay.Night or TimeOfDay.Dusk;
            _sun.transform.rotation = Quaternion.LookRotation(-(moonlit ? moon : sun));
            _sun.color = sunLight; _sun.intensity = intensity;
            Shader.SetGlobalVector("_AtSunDir", sun); Shader.SetGlobalVector("_AtMoonDir", moon);
            Shader.SetGlobalVector("_AtSunCol", sunCol); Shader.SetGlobalVector("_AtZenith", zen); Shader.SetGlobalVector("_AtHorizon", hor); Shader.SetGlobalVector("_AtGlow", glow);
            _params = new Vector4(cloud, stars, fog, night); _exposure = exposure; SetStorm(false);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            float amb = Mathf.Lerp(1f, 3.2f, night); RenderSettings.ambientSkyColor = ((zen * 1.1f + hor * .35f) * amb).gamma; RenderSettings.ambientEquatorColor = ((hor * .7f + zen * .25f) * amb).gamma; RenderSettings.ambientGroundColor = (hor * (.22f * amb)).gamma;
            _grade.postExposure.value = exposure; _grade.contrast.value = 8f; _grade.saturation.value = 4f;
            _bloom.intensity.value = night > .5f ? .55f : .22f;
            _probe.RenderProbe();
            for (int i = 0; i < 6; i++) SetCitadelAlert(i, 0f);
            SetBlackout(0f, true);
        }

        private bool _storm; private float _flash, _nextBolt; private Vector4 _params; private LineRenderer _bolt;

        /// <summary>Heavy cloud, rain and lightning.</summary>
        public void SetStorm(bool on)
        {
            _storm = on; Fx.Rain = on; _nextBolt = 2f; Shader.SetGlobalVector("_AtParams", on ? new Vector4(1.15f, 0f, _params.z * 1.5f, _params.w) : _params);
        }

        private void Lightning()
        {
            _flash = Mathf.MoveTowards(_flash, 0f, 3.2f * Time.deltaTime); _grade.postExposure.value = _exposure + _flash * _flash * 1.1f; if (_bolt != null && _flash < .45f) _bolt.enabled = false; if (!_storm || (_nextBolt -= Time.deltaTime) > 0f) return;
            _nextBolt = Random.Range(3f, 9f); _flash = 1f; if (_bolt == null) { _bolt = new GameObject("Lightning").AddComponent<LineRenderer>(); _bolt.sharedMaterial = Models.FxMat(2, true, new Color(.7f, .85f, 1f) * 9f); _bolt.startWidth = 16f; _bolt.endWidth = 6f; }
            Transform c = CameraRig.Instance.Cam.transform; Vector3 f = Vector3.ProjectOnPlane(c.forward, Vector3.up).normalized, p = c.position + Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * f * Random.Range(2500f, 4000f); p.y = 1700f; _bolt.positionCount = 18; for (int i = 0; i < 18; i++) { _bolt.SetPosition(i, p); p += new Vector3(Random.Range(-70f, 70f), -88f, Random.Range(-70f, 70f)); } _bolt.enabled = true;
            Sfx.At(Sfx.Clip.Explosion, c.position + f * 300f, .5f, .45f);
        }

        /// <summary>0 by day, 1 at night.</summary>
        public float Night => _params.w;
        private float _exposure;
        public void SetBlackout(float v, bool instant = false) { _blackoutTarget = v; if (instant) { _blackout = v; Shader.SetGlobalFloat("_Blackout", v); } }

        private void Update()
        {
            Lightning();
            if (Mathf.Approximately(_blackout, _blackoutTarget)) return;
            _blackout = Mathf.MoveTowards(_blackout, _blackoutTarget, Time.deltaTime / 4.5f);
            Shader.SetGlobalFloat("_Blackout", _blackout);
        }

        public static void RegisterCitadel(int i, Vector3 pos) => CitPos[i] = new Vector4(pos.x, pos.y, pos.z, 260f);

        public static void SetCitadelAlert(int i, float alert)
        {
            CitCol[i] = Color.Lerp(new Color(.30f, .72f, 1f), new Color(1f, .14f, .06f), alert) * 1.6f;
            Shader.SetGlobalVectorArray("_CitadelPos", CitPos); Shader.SetGlobalVectorArray("_CitadelCol", CitCol);
        }
    }
}
