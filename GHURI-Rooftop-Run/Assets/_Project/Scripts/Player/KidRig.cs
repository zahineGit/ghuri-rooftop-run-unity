using UnityEngine;

namespace Ghuri
{
    public enum AnimState { Idle, Run, Jump, Fall, Slide, Glide, Stumble, Crash, Roll, Vault, Climb, WallRun, WallRunMirror }

    /// <summary>
    /// The kid character, a Tripo model rigged in Mixamo and driven by an Animator with one state per move.
    /// Gameplay never waits on animation. PlayerController picks the state and this class just cross-fades to it.
    /// One-shot moves like vault, roll and stumble hold for their length unless a crash interrupts them.
    /// </summary>
    public class KidRig
    {
        public const float Height = 1.5f;

        public readonly Transform Root;      // pivot at the feet, moved by the controller
        public readonly Transform Body;      // child of Root, used for lean and tilt on top of the animation
        readonly Animator _anim;
        readonly Transform _hand;
        readonly Transform _model;

        AnimState _state = AnimState.Idle;
        float _holdUntil;
        float _stateTime;

        static readonly int[] Hashes =
        {
            Animator.StringToHash("Idle"), Animator.StringToHash("Run"), Animator.StringToHash("Jump"),
            Animator.StringToHash("Fall"), Animator.StringToHash("Slide"), Animator.StringToHash("Fall"),
            Animator.StringToHash("Stumble"), Animator.StringToHash("Crash"), Animator.StringToHash("Roll"),
            Animator.StringToHash("Vault"), Animator.StringToHash("Jump"), Animator.StringToHash("WallRun"),
            Animator.StringToHash("WallRunM"),
        };
        static readonly float[] Fades = { 0.25f, 0.12f, 0.08f, 0.2f, 0.08f, 0.25f, 0.06f, 0.06f, 0.08f, 0.06f, 0.05f, 0.1f, 0.1f };
        // Start offset into each clip, in seconds. The Mixamo jump and vault open with a run-up we skip so the kid
        // leaves the ground the instant the move starts, and the roll opens with a fall. Climb reuses the jump clip
        // from its tuck, because the box-climb clip lost its rise on import and read as a lunge.
        static readonly float[] Starts = { 0f, 0f, JumpClipStart, 0f, 0f, 0f, 0f, 0f, RollClipStart, VaultClipStart, 0.45f, WallRunClipStart, WallRunClipStart };
        /// <summary>The wall-run clip opens with a run-up on the ground. The actual wall section is this range.</summary>
        public const float WallRunClipStart = 0.3f, WallRunClipEnd = 0.9f;
        /// <summary>Skip the roll clip's opening fall and start at the dive, so the tuck lines up with the landing.</summary>
        public const float RollClipStart = 0.35f;
        public const float JumpClipStart = 0.3f;
        /// <summary>Take-off and landing times in the vault clip. The controller retimes VaultSpeed per vault to fit them.</summary>
        public const float VaultClipStart = 0.3f, VaultClipLand = 0.75f;
        public float VaultSpeed = 1f;
        /// <summary>Set by the controller so the wall section plays once over the length of the wall.</summary>
        public float WallRunSpeed = 1f;
        /// <summary>Foot and hip bones, used to place the feet on the wall during a wall run.</summary>
        public Transform FootL, FootR, Hips;

        public AnimState State => _state;

        public KidRig(GameAssets a, Transform parent)
        {
            Root = new GameObject("Kid").transform;
            Root.SetParent(parent, false);
            Body = new GameObject("Body").transform;
            Body.SetParent(Root, false);

            if (a.kidModel == null) { Debug.LogError("[GHURI] kidModel missing: add the Mixamo kid (docs/MIXAMO_SETUP.md), then run GHURI > Setup Project"); return; }
            var go = Object.Instantiate(a.kidModel, Body, false);
            go.name = "KidModel";
            _model = go.transform;

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = a.kidMaterial;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true; // only one character, so exact bounds are cheap and it never culls mid-tumble
                    smr.quality = SkinQuality.Bone2;
                }
            }

            // Mixamo exports stand on their pivot facing +z, so only the height needs normalising
            float h = 0f;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                h = Mathf.Max(h, r.bounds.size.y);
            if (h > 0.01f) _model.localScale *= Height / h;

            _anim = go.GetComponent<Animator>();
            if (_anim == null) _anim = go.AddComponent<Animator>();
            _anim.runtimeAnimatorController = a.kidController;
            _anim.applyRootMotion = false;
            _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _anim.updateMode = AnimatorUpdateMode.Normal;
            if (_anim.isHuman)
            {
                _hand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
                FootL = _anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                FootR = _anim.GetBoneTransform(HumanBodyBones.RightFoot);
                Hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
            }
        }

        /// <summary>Switches the looping state. Ignored while a one-shot is holding, unless it's a crash.</summary>
        public void SetState(AnimState s)
        {
            if (Time.time < _holdUntil && s != AnimState.Crash) return;
            Go(s);
        }

        /// <summary>Plays a one-shot move and locks out SetState for the given number of seconds.</summary>
        public void PlayOneShot(AnimState s, float seconds)
        {
            if (_state == AnimState.Crash) return;
            _holdUntil = Time.time + seconds;
            Go(s, true);
        }

        void Go(AnimState s, bool restart = false)
        {
            if (s == _state && !restart) return;
            _state = s;
            _stateTime = 0f;
            if (_anim != null && _anim.runtimeAnimatorController != null)
                _anim.CrossFadeInFixedTime(Hashes[(int)s], Fades[(int)s], 0, Starts[(int)s]);
        }

        public void ResetPose()
        {
            _holdUntil = 0f;
            Body.localRotation = Quaternion.identity;
            Body.localPosition = Vector3.zero;
            _state = AnimState.Idle;
            if (_anim != null && _anim.runtimeAnimatorController != null) _anim.Play(Hashes[0], 0, 0f);
        }

        public void Tick(float dt, float speed)
        {
            _stateTime += dt;
            if (_anim == null) return;
            // The run cycle keeps pace with forward speed so the feet don't skate. Climb borrows the jump
            // clip and plays it fast to read as a quick pull-up; the rest are hand-tuned rates.
            _anim.speed = _state == AnimState.Run ? Mathf.Clamp(speed / 13f, 0.85f, 1.35f)
                        : _state == AnimState.Glide ? 0.6f
                        : _state == AnimState.Jump ? 1.15f
                        : _state == AnimState.Climb ? 1.5f
                        : _state == AnimState.Roll ? 1.5f
                        : _state == AnimState.Vault ? VaultSpeed
                        : _state == AnimState.WallRun || _state == AnimState.WallRunMirror ? WallRunSpeed : 1f;
        }

        /// <summary>Right hand in world space, where the kite string attaches.</summary>
        public Vector3 HandPosition => _hand != null ? _hand.position : Root.position + new Vector3(0.3f, 1.3f, 0);
    }
}
