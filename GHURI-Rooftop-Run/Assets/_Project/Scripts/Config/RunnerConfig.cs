using UnityEngine;

namespace Ghuri
{
    /// <summary>Movement feel values. Tune them in the inspector on Assets/_Project/Config/RunnerConfig.asset.</summary>
    [CreateAssetMenu(menuName = "GHURI/Runner Config", fileName = "RunnerConfig")]
    public class RunnerConfig : ScriptableObject
    {
        [Header("Lanes")]
        public float laneWidth = 2.2f;
        [Tooltip("Seconds for an eased lane change")] public float laneChangeTime = 0.18f;

        [Header("Jump")]
        public float jumpHeight = 1.4f;
        [Tooltip("Total airtime of a jump on flat ground")] public float jumpTime = 0.6f;
        public float coyoteTime = 0.1f;
        public float inputBuffer = 0.15f;
        public float fastFallSpeed = 20f;

        [Header("Slide")]
        public float slideTime = 0.7f;

        [Header("Kite Wind")]
        public float kiteWindDuration = 6f;
        [Tooltip("Glide height above the last rooftop")] public float glideHeight = 3.2f;

        [Header("Body")]
        public float standHeight = 1.55f;
        public float slideHeight = 0.75f;
        public float bodyHalfWidth = 0.32f;
        public float bodyHalfDepth = 0.25f;

        [Header("Scoring")]
        public int tokenValue = 10;
        public int nearMissBonus = 50;

        // Gravity and take-off speed are derived from height and airtime, so designers tune the jump
        // in terms they can feel instead of fiddling with physics constants.
        public float Gravity => 8f * jumpHeight / (jumpTime * jumpTime);
        public float JumpVelocity => 4f * jumpHeight / jumpTime;
    }
}
