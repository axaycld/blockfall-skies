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
            _bloom = p.Add<Bloom>(true); _bloom.threshold.value = 1f; _bloom.scatter.value = .66f; _bloom.highQualityFiltering.value = false;
            _grade = p.Add<ColorAdjustments>(true);
            _lens = p.Add<DepthOfField>(true); _lens.mode.value = DepthOfFieldMode.Off; _lens.aperture.value = 2.4f;
            var vg = p.Add<Vignette>(true); vg.intensity.value = .3f; vg.smoothness.value = .5f;
            var split = p.Add<SplitToning>(true); split.shadows.value = new Color(.45f, .50f, .56f); split.highlights.value = new Color(.55f, .51f, .45f); split.balance.value = 0f;      // cool shade, warm light
        }

        public void Set(TimeOfDay t)
        {
            Vector3 sun, moon = new Vector3(-.35f, .42f, .84f).normalized;
            Color sunCol, zen, hor, glow; float cloud, stars, fog, night, exposure, intensity; Color sunLight;
            switch (t)
            {
                case TimeOfDay.Dawn:
                    sun = new Vector3(.76f, .13f, .64f).normalized; sunCol = Lin("#FFA860", 1.7f); sunLight = Palette.Hex("#FFAE70"); intensity = 3f;
                    zen = Lin("#3A5A92", .62f); hor = Lin("#DDA27C", .62f); glow = Lin("#FF8A30", 1.3f); cloud = .52f; stars = 0f; fog = .000085f; night = .22f; exposure = .35f; break;
                case TimeOfDay.Dusk:
                    sun = new Vector3(-.86f, .035f, .50f).normalized; sunCol = Lin("#6E86B8", .16f); sunLight = Palette.Hex("#9DBBF2"); intensity = .8f;
                    zen = Lin("#10182A", .22f); hor = Lin("#26384E", .24f); glow = Lin("#B8603C", .14f); cloud = .55f; stars = .6f; fog = .000085f; night = .95f; exposure = .85f; break;
                case TimeOfDay.Night:
                    sun = new Vector3(-.86f, -.25f, .50f).normalized; sunCol = Lin("#7F9CD0", .08f); sunLight = Palette.Hex("#94B4F2"); intensity = 1f;
                    zen = Lin("#10182A", .22f); hor = Lin("#283A54", .20f); glow = Lin("#3C5488", .08f); cloud = .45f; stars = 1f; fog = .00008f; night = 1f; exposure = 1.2f; break;
                default:      // Late golden afternoon: low sun, long shadows, blue shade
                    sun = new Vector3(-.78f, .30f, .55f).normalized; sunCol = Lin("#FFC88C", 1.7f); sunLight = Palette.Hex("#FFC890"); intensity = 3.4f;
                    zen = Lin("#2B66A8", .80f); hor = Lin("#B9C0C8", .66f); glow = Lin("#FFA04A", 1.05f); cloud = .58f; stars = 0f; fog = .00007f; night = 0f; exposure = .38f; break;
            }
            bool moonlit = t is TimeOfDay.Night or TimeOfDay.Dusk;
            _sun.transform.rotation = Quaternion.LookRotation(-(moonlit ? moon : sun));
            _sun.color = sunLight; _sun.intensity = intensity;
            Shader.SetGlobalVector("_AtSunDir", sun); Shader.SetGlobalVector("_AtMoonDir", moon);
            Shader.SetGlobalVector("_AtSunCol", sunCol); Shader.SetGlobalVector("_AtZenith", zen); Shader.SetGlobalVector("_AtHorizon", hor); Shader.SetGlobalVector("_AtGlow", glow);
            _params = new Vector4(cloud, stars, fog, night); _exposure = exposure; SetStorm(false);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            float amb = Mathf.Lerp(1.3f, 3f, night); RenderSettings.ambientSkyColor = ((zen * 1.1f + hor * .35f) * amb).gamma; RenderSettings.ambientEquatorColor = ((hor * .7f + zen * .25f) * amb).gamma; RenderSettings.ambientGroundColor = (hor * (.22f * amb)).gamma;
            _grade.postExposure.value = exposure; _grade.contrast.value = 20f; _grade.saturation.value = 6f;
            _glow = night > .5f ? .42f : .28f;
            _probe.RenderProbe();
            for (int i = 0; i < 6; i++) SetCitadelAlert(i, 0f);
            SetBlackout(0f, true);
        }

        private bool _storm; private float _flash, _nextBolt; private Vector4 _params; private LineRenderer _bolt;

        /// <summary>Heavy cloud, rain and lightning.</summary>
        public void SetStorm(bool on)
        {
            _storm = on; Fx.Rain = on; Clouds.SetStorm(on); _nextBolt = 2f; Shader.SetGlobalVector("_AtParams", on ? new Vector4(1.15f, 0f, _params.z * 1.5f, _params.w) : _params);
        }

        private DepthOfField _lens; private float _focus;
        /// <summary>Close-up lens: sharp at this distance and soft beyond it. Zero keeps everything sharp.</summary>
        public void Focus(float metres, float lens, bool cut) { if (metres <= 0f) { _lens.mode.value = DepthOfFieldMode.Off; return; } _focus = cut ? metres : Mathf.Lerp(_focus, metres, 1f - Mathf.Exp(-3f * Time.deltaTime)); _lens.mode.value = DepthOfFieldMode.Bokeh; _lens.focusDistance.value = _focus; _lens.focalLength.value = lens; }

        private float _glow = .3f;
        private void Lightning()
        {
            _bloom.intensity.value = _glow * (Options.Calm ? .4f : 1f);
            _flash = Mathf.MoveTowards(_flash, 0f, 1.6f * Time.deltaTime); Shader.SetGlobalFloat("_Flash", _flash * (Options.Calm ? .12f : .5f)); _grade.postExposure.value = _exposure + (Options.Calm ? 0f : _flash * .4f); if (_bolt != null && _flash < .45f) _bolt.enabled = false; if (!_storm || (_nextBolt -= Time.deltaTime) > 0f) return;
            _nextBolt = Random.Range(6f, 13f); _flash = 1f; if (_bolt == null) { _bolt = new GameObject("Lightning").AddComponent<LineRenderer>(); _bolt.sharedMaterial = Models.FxMat(2, true, new Color(.7f, .85f, 1f) * 3f); _bolt.startWidth = 16f; _bolt.endWidth = 6f; }
            Transform c = CameraRig.Instance.Cam.transform; Vector3 f = Vector3.ProjectOnPlane(c.forward, Vector3.up).normalized, p = c.position + Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * f * Random.Range(2500f, 4000f); p.y = 1700f; _bolt.positionCount = 18; for (int i = 0; i < 18; i++) { _bolt.SetPosition(i, p); p += new Vector3(Random.Range(-70f, 70f), -88f, Random.Range(-70f, 70f)); } _bolt.enabled = !Options.Calm;
            Sfx.At(Sfx.Clip.Thunder, c.position + f * 480f, 1f);
        }

        /// <summary>0 by day, 1 at night.</summary>
        public float Night => _params.w;
        private float _exposure;
        /// <summary>Cuts the grid. Some blocks stay lit on generators, so the city never goes fully black.</summary>
        public void SetBlackout(float v, bool instant = false) { v *= .62f; _blackoutTarget = v; if (instant) { _blackout = v; Shader.SetGlobalFloat("_Blackout", v); } }

        private void Update()
        {
            Lightning();
            if (Mathf.Approximately(_blackout, _blackoutTarget)) return;
            _blackout = Mathf.MoveTowards(_blackout, _blackoutTarget, Time.deltaTime / 4.5f);
            Shader.SetGlobalFloat("_Blackout", _blackout);
        }

        public static void RegisterCitadel(int i, Vector3 pos) => CitPos[i] = new Vector4(pos.x, pos.y, pos.z, 260f);

        public static void SetCitadelAlert(int i, float alert, float power = 1f)
        {
            CitCol[i] = Color.Lerp(new Color(.30f, .72f, 1f), new Color(1f, .14f, .06f), alert) * (1.6f * power);
            Shader.SetGlobalVectorArray("_CitadelPos", CitPos); Shader.SetGlobalVectorArray("_CitadelCol", CitCol);
        }
    }
}
