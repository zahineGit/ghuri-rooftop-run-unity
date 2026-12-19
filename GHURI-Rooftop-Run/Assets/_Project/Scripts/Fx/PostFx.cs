using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ghuri
{
    /// <summary>
    /// The sunset look. One shadow-casting directional sun plus a global volume with bloom for the sun
    /// and glowing kites, a warm saturated grade and a soft vignette. The quality toggle and the
    /// PerfGovernor can turn shadows and post-processing off on weak devices.
    /// </summary>
    public class PostFx
    {
        public readonly Light Sun;
        readonly UniversalAdditionalCameraData _camData;
        readonly Volume _volume;
        bool _shadows = true, _post = true;

        public PostFx(Camera cam, Transform parent, Vector3 lightDir)
        {
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(parent, false);
            Sun = sunGo.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.color = new Color(1f, 0.85f, 0.7f);
            Sun.intensity = 1f;
            Sun.shadows = LightShadows.Soft;
            Sun.shadowStrength = 0.9f;
            Sun.shadowBias = 0.06f;
            Sun.shadowNormalBias = 0.5f;
            sunGo.transform.rotation = Quaternion.LookRotation(-lightDir.normalized, Vector3.up);
            RenderSettings.sun = Sun;

            _camData = cam.GetUniversalAdditionalCameraData();
            _camData.renderPostProcessing = true;
            _camData.renderShadows = true;
            _camData.antialiasing = AntialiasingMode.None;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);   // only the sun, kites and glows bloom, not the whole bright sky
            bloom.intensity.Override(0.65f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(new Color(1f, 0.82f, 0.68f));
            bloom.highQualityFiltering.Override(false);
            bloom.maxIterations.Override(5);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);

            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.12f);
            ca.contrast.Override(28f);
            ca.saturation.Override(24f);
            ca.colorFilter.Override(new Color(1f, 0.96f, 0.95f));

            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.92f, 0.86f, 1.08f, -0.04f));   // purple shadows
            smh.highlights.Override(new Vector4(1.06f, 0.98f, 0.9f, 0.02f));   // warm highlights

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.26f);
            vig.smoothness.Override(0.45f);
            vig.color.Override(new Color(0.18f, 0.05f, 0.16f));

            var go = new GameObject("PostFx");
            go.transform.SetParent(parent, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 1;
            _volume.sharedProfile = profile;
        }

        public void SetShadows(bool on)
        {
            _shadows = on;
            Sun.shadows = on ? LightShadows.Soft : LightShadows.None;
            _camData.renderShadows = on;
        }

        public void SetPost(bool on)
        {
            _post = on;
            _camData.renderPostProcessing = on;
        }

        public bool Shadows => _shadows;
        public bool Post => _post;
    }
}
