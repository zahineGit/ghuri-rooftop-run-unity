using UnityEngine;

namespace Ghuri
{
    /// <summary>How the run ramps up with distance. Tuned on Assets/_Project/Config/DifficultyProfile.asset.</summary>
    [CreateAssetMenu(menuName = "GHURI/Difficulty Profile", fileName = "DifficultyProfile")]
    public class DifficultyProfile : ScriptableObject
    {
        [Header("Speed (m/s) by distance (m)")]
        public float startSpeed = 9f;
        public float maxSpeed = 22f;
        [Tooltip("Distance at which ~63% of the extra speed is reached")] public float speedRampDistance = 1500f;

        [Header("Tiers by distance (m)")]
        [Tooltip("The first ~30 s are a fixed gentle tutorial sequence")] public float tutorialDistance = 280f;
        public float tier2Distance = 750f;
        public float tier3Distance = 1700f;

        [Header("Gaps, as a fraction of the current jump distance")]
        [Range(0.1f, 0.7f)] public float gapFractionStart = 0.32f;
        [Range(0.1f, 0.7f)] public float gapFractionEnd = 0.6f;
        public float gapRampDistance = 2500f;
        public float minGap = 1.6f;

        [Header("Connections between rooftops (probability)")]
        [Range(0, 1)] public float gapChanceStart = 0.25f;
        [Range(0, 1)] public float gapChanceEnd = 0.55f;
        [Range(0, 1)] public float plankChance = 0.18f;

        [Header("Breather chunks (no obstacles)")]
        [Range(0, 1)] public float breatherChanceStart = 0.3f;
        [Range(0, 1)] public float breatherChanceEnd = 0.08f;

        [Header("Kite Wind")]
        public float kiteWindFirstDistance = 380f;
        [Range(0, 1)] public float kiteWindChance = 0.12f;

        [Header("Day cycle distances (m)")]
        public float sunsetDistance = 900f;
        public float nightDistance = 2000f;

        // exponential approach: fast early gains that flatten out towards maxSpeed, never quite reaching it
        public float SpeedAt(float d) => startSpeed + (maxSpeed - startSpeed) * (1f - Mathf.Exp(-d / speedRampDistance));
        public float Ramp(float d, float over) => Mathf.Clamp01(d / over);
        public float GapFraction(float d) => Mathf.Lerp(gapFractionStart, gapFractionEnd, Ramp(d, gapRampDistance));
        public float GapChance(float d) => Mathf.Lerp(gapChanceStart, gapChanceEnd, Ramp(d, gapRampDistance));
        public float BreatherChance(float d) => Mathf.Lerp(breatherChanceStart, breatherChanceEnd, Ramp(d, tier3Distance));

        public int TierAt(float d)
        {
            if (d < tutorialDistance) return 0;
            if (d < tier2Distance) return 1;
            if (d < tier3Distance) return 2;
            return 3;
        }
    }
}
