using UnityEngine;

namespace Ghuri
{
    public enum AnimState { Idle, Run, Jump, Fall, Slide, Glide, Stumble, Crash, Roll, Vault, Climb, WallRun, WallRunMirror }

    /// <summary>
    /// The kid: the Tripo model rigged in Mixamo, driven by an Animator with one state per move
    /// (Idle, Run, Jump, Fall, Slide, Stumble, Crash, Roll, Vault). The game logic never waits on animation:
    /// the controller decides the state and this class cross-fades to it. One-shot moves (vault, roll, stumble)
    /// hold for their length unless something more important (a crash) interrupts.
    /// </summary>
    public class KidRig
    {
        public const float Height = 1.5f;

        public readonly Transform Root;      // at the feet; the controller moves this
        public readonly Transform Body;      // child of root, leans and tilts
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
        // where each clip starts (seconds): the Mixamo jump and vault open with a run-up (skipped, so the kid
        // leaves the ground the moment the move starts), the roll with a fall. The climb is the jump clip from its
        // tuck: the box-climb clip lost its rise on import and reads as a lunge.
        static readonly float[] Starts = { 0f, 0f, JumpClipStart, 0f, 0f, 0f, 0f, 0f, RollClipStart, VaultClipStart, 0.45f, WallRunClipStart, WallRunClipStart };
        /// <summary>The wall-run clip opens with a ground run-up: the wall part runs from here to its end.</summary>
        public const float WallRunClipStart = 0.3f, WallRunClipEnd = 0.9f;
        /// <summary>The roll clip opens with a fall: start at the dive so the tuck meets the landing.</summary>
        public const float RollClipStart = 0.35f;
        public const float JumpClipStart = 0.3f;
        /// <summary>Where the vault clip starts (take-off) and lands, and its playback speed (set per vault).</summary>
        public const float VaultClipStart = 0.3f, VaultClipLand = 0.75f;
        public float VaultSpeed = 1f;
        /// <summary>Playback speed of the wall-run clip (set by the controller to match the run speed).</summary>
        public float WallRunSpeed = 1f;
        /// <summary>Foot and hip bones (wall-run placement and tests).</summary>
        public Transform FootL, FootR, Hips;

        public AnimState State => _state;

        public KidRig(GameAssets a, Transform parent)
        {
            Root = new GameObject("Kid").transform;
            Root.SetParent(parent, false);
            Body = new GameObject("Body").transform;
            Body.SetParent(Root, false);

            if (a.kidModel == null) { Debug.LogError("[GHURI] kidModel missing: run GHURI > Setup Project"); return; }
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
                    smr.updateWhenOffscreen = true; // one character: exact bounds, never culled mid-tumble
                    smr.quality = SkinQuality.Bone2;
                }
            }

            // scale to the kid's height (Mixamo characters stand on their pivot, facing +z)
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

        /// <summary>Change the looping state (ignored while a one-shot move is still holding).</summary>
        public void SetState(AnimState s)
        {
            if (Time.time < _holdUntil && s != AnimState.Crash) return;
            Go(s);
        }

        /// <summary>Play a one-shot move (vault, roll, stumble) and hold it for seconds.</summary>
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
            // the sprint cycle keeps pace with the run speed; everything else plays at its authored speed
            // the climb clip is a slow box climb: played fast it becomes a quick parkour pull-up
            _anim.speed = _state == AnimState.Run ? Mathf.Clamp(speed / 13f, 0.85f, 1.35f)
                        : _state == AnimState.Glide ? 0.6f
                        : _state == AnimState.Jump ? 1.15f
                        : _state == AnimState.Climb ? 1.5f
                        : _state == AnimState.Roll ? 1.5f
                        : _state == AnimState.Vault ? VaultSpeed
                        : _state == AnimState.WallRun || _state == AnimState.WallRunMirror ? WallRunSpeed : 1f;
        }

        /// <summary>World position of the right hand (for the kite string).</summary>
        public Vector3 HandPosition => _hand != null ? _hand.position : Root.position + new Vector3(0.3f, 1.3f, 0);
    }
}
