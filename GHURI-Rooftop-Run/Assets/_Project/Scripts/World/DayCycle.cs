using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Golden dusk to pink sunset to indigo night, driven by distance run. It only blends shader globals
    /// (sky, fog, light, window glow), so the cycle costs no real-time lighting.
    /// </summary>
    public class DayCycle
    {
        struct Key
        {
            public Color skyTop, skyHorizon, fog, light, ambSky, ambGround, sun, silhouette, backdrop;
            public float fogStart, fogEnd, night;
        }

        static readonly int IdLightDir = Shader.PropertyToID("_GH_LightDir");
        static readonly int IdLightColor = Shader.PropertyToID("_GH_LightColor");
        static readonly int IdAmbSky = Shader.PropertyToID("_GH_AmbSky");
        static readonly int IdAmbGround = Shader.PropertyToID("_GH_AmbGround");
        static readonly int IdFogColor = Shader.PropertyToID("_GH_FogColor");
        static readonly int IdFogParams = Shader.PropertyToID("_GH_FogParams");
        static readonly int IdWindow = Shader.PropertyToID("_GH_WindowColor");
        static readonly int IdNight = Shader.PropertyToID("_GH_Night");
        static readonly int IdSkyTop = Shader.PropertyToID("_GH_SkyTop");
        static readonly int IdSkyHorizon = Shader.PropertyToID("_GH_SkyHorizon");
        static readonly int IdSunDir = Shader.PropertyToID("_GH_SunDir");
        static readonly int IdSunColor = Shader.PropertyToID("_GH_SunColor");
        static readonly int IdSil = Shader.PropertyToID("_GH_SilColor");
        static readonly int IdBackdrop = Shader.PropertyToID("_GH_BackdropTint");

        /// <summary>Points at the sun: low, ahead and to the left, matching where it sits in the painted skyline.</summary>
        public static readonly Vector3 LightDir = new Vector3(-0.62f, 0.5f, 0.6f).normalized;

        readonly Key _dusk, _sunset, _night;
        readonly DifficultyProfile _diff;
        // The fog colours are taken from the painted skyline's horizon, so distant roofs melt into the
        // amber city behind them. Post-processing adds contrast, so a pale fog here ends up near white on screen.
        public Color FogColor { get; private set; }
        public float Night { get; private set; }

        public DayCycle(DifficultyProfile diff)
        {
            _diff = diff;
            _dusk = new Key
            {
                skyTop = Palette.Hex("#C9A2B2"), skyHorizon = Palette.Hex("#F3C59B"), fog = Palette.Hex("#C98654"),
                light = Palette.Hex("#FFE2B8"), ambSky = Palette.Hex("#C7B3CC"), ambGround = Palette.Hex("#8A6A5E"),
                sun = Palette.Hex("#FFC98A"), silhouette = Palette.Hex("#9A6A78"), backdrop = Color.white,
                fogStart = 52f, fogEnd = 165f, night = 0f
            };
            _sunset = new Key
            {
                skyTop = Palette.Hex("#4E3C86"), skyHorizon = Palette.Hex("#F0707F"), fog = Palette.Hex("#B05A62"),
                light = Palette.Hex("#FFB59E"), ambSky = Palette.Hex("#A27BB0"), ambGround = Palette.Hex("#5E3E58"),
                sun = Palette.Hex("#FF8A7A"), silhouette = Palette.Hex("#6E3D6E"), backdrop = Palette.Hex("#E7B8C4"),
                fogStart = 44f, fogEnd = 150f, night = 0.25f
            };
            _night = new Key
            {
                skyTop = Palette.Hex("#0C0B26"), skyHorizon = Palette.Hex("#3C2F70"), fog = Palette.Hex("#2B2658"),
                light = Palette.Hex("#8E9BE0"), ambSky = Palette.Hex("#5A5AA0"), ambGround = Palette.Hex("#2A2448"),
                sun = Palette.Hex("#3A3A80"), silhouette = Palette.Hex("#1C1838"), backdrop = Palette.Hex("#3B3870"),
                fogStart = 36f, fogEnd = 140f, night = 1f
            };
            Shader.SetGlobalVector(IdLightDir, LightDir);
            Shader.SetGlobalVector(IdSunDir, new Vector3(-0.25f, 0.12f, 1f).normalized);
            Shader.SetGlobalColor(IdWindow, Palette.WindowLight);
        }

        public void Apply(float distance)
        {
            Key a, b; float t;
            if (distance < _diff.sunsetDistance) { a = _dusk; b = _sunset; t = distance / _diff.sunsetDistance; }
            else { a = _sunset; b = _night; t = (distance - _diff.sunsetDistance) / Mathf.Max(1f, _diff.nightDistance - _diff.sunsetDistance); }
            t = Mathf.Clamp01(t);
            t = t * t * (3f - 2f * t);   // smoothstep, so each phase eases in and out

            FogColor = Color.Lerp(a.fog, b.fog, t);
            Night = Mathf.Lerp(a.night, b.night, t);
            Shader.SetGlobalColor(IdSkyTop, Color.Lerp(a.skyTop, b.skyTop, t));
            Shader.SetGlobalColor(IdSkyHorizon, Color.Lerp(a.skyHorizon, b.skyHorizon, t));
            Shader.SetGlobalColor(IdFogColor, FogColor);
            Shader.SetGlobalColor(IdLightColor, Color.Lerp(a.light, b.light, t) * Mathf.Lerp(1f, 0.55f, Night));
            Shader.SetGlobalColor(IdAmbSky, Color.Lerp(a.ambSky, b.ambSky, t) * Mathf.Lerp(0.75f, 0.6f, Night));
            Shader.SetGlobalColor(IdAmbGround, Color.Lerp(a.ambGround, b.ambGround, t) * 0.7f);
            Shader.SetGlobalColor(IdSunColor, Color.Lerp(a.sun, b.sun, t));
            Shader.SetGlobalColor(IdSil, Color.Lerp(a.silhouette, b.silhouette, t));
            Shader.SetGlobalColor(IdBackdrop, Color.Lerp(a.backdrop, b.backdrop, t));
            Shader.SetGlobalVector(IdFogParams, new Vector4(Mathf.Lerp(a.fogStart, b.fogStart, t), Mathf.Lerp(a.fogEnd, b.fogEnd, t), 0, 0));
            Shader.SetGlobalFloat(IdNight, Night);
        }
    }
}
