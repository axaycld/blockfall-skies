using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlockfallSkies
{
    /// <summary>Low, medium and high picture quality. Works on a copy of the pipeline settings, so the project asset is never changed.</summary>
    public static class GraphicsLevel
    {
        public static readonly string[] Names = { "LOW", "MEDIUM", "HIGH" };
        private static int _level = -1; private static UniversalRenderPipelineAsset _copy; private static RenderPipelineAsset _original;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Clear() { _level = -1; _copy = null; _original = null; }

        /// <summary>0 low, 1 medium, 2 high. The first launch picks one that suits the graphics card.</summary>
        public static int Level
        {
            get { if (_level < 0) _level = Mathf.Clamp(Story.Number("graphics", Suggested()), 0, 2); return _level; }
            set { _level = (value + 3) % 3; Story.SetNumber("graphics", _level); Apply(); }
        }

        private static int Suggested()
        {
            string card = SystemInfo.graphicsDeviceName; int mb = SystemInfo.graphicsMemorySize; bool shared = card.Contains("Intel") && !card.Contains("Arc") || card.Contains("Vega") && card.Contains("Graphics") || card.EndsWith("Radeon(TM) Graphics") || card.EndsWith("Radeon Graphics");
            return shared || mb < 2600 ? 0 : mb < 3600 ? 1 : 2;
        }

        public static void Apply()
        {
            if (_copy == null)
            {
                if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset now) return; _original = QualitySettings.renderPipeline; _copy = Object.Instantiate(now); _copy.name = "Pipeline (runtime)"; QualitySettings.renderPipeline = _copy; Application.quitting += Restore;
            }
            int k = Level; _copy.renderScale = k == 0 ? .75f : 1f; _copy.shadowDistance = k switch { 0 => 350f, 1 => 700f, _ => 1200f }; _copy.shadowCascadeCount = k switch { 0 => 1, 1 => 2, _ => 4 }; _copy.mainLightShadowmapResolution = k == 0 ? 1024 : 2048;
            if (CameraRig.Instance != null) CameraRig.Instance.Cam.GetUniversalAdditionalCameraData().SetRenderer(k == 2 ? 0 : 1);      // the second renderer has no ambient occlusion
            WorldBuilder.MoreTrees(k > 0);
        }

        private static void Restore() { Application.quitting -= Restore; QualitySettings.renderPipeline = _original; }
    }
}
