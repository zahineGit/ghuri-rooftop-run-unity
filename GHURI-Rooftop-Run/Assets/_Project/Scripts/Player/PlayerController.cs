using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Runner movement: lanes, jump, slide, glide, parkour, collisions and pickups. There's no physics
    /// engine involved. The track is just lanes and boxes, so plain overlap tests are exact and cheap.
    /// </summary>
    public class PlayerController
    {
        public event System.Action Jumped, Landed, SlideStarted, LaneChanged, Stumbled, KiteWindStarted, Footstep;
        public event System.Action Climbed, WallRunStarted, Rolled, Vaulted;
        public event System.Action<float> HardLanding;           // fall speed
        public event System.Action<Vector3, int> TokenCollected; // position, chain
        public event System.Action<Vector3> NearMiss;
        public event System.Action<string> Crashed;              // cause

        readonly RunnerConfig _cfg;
        readonly TrackGenerator _track;
        readonly InputRouter _input;
        public readonly KidRig Rig;

        public Vector3 Position;
        public float Speed;
        public bool Grounded { get; private set; }
        public bool Sliding => _slideTimer > 0f;
        public bool Gliding { get; private set; }
        public bool Dead { get; private set; }
        public float KiteWindTime { get; private set; }
        public bool KiteWindActive => KiteWindTime > 0f;
        /// <summary>Test switch: start Kite Wind straight away.</summary>
        public void TestKiteWind() { KiteWindTime = _cfg.kiteWindDuration; KiteWindStarted?.Invoke(); }
        public int Lane => _lane;
        public float LateralVelocity { get; private set; }
        public int Tokens { get; private set; }
        public int NearMisses { get; private set; }
        public bool Climbing => _climbing;
        public float ClimbTop => _climbTo;
        public bool WallRunning { get; private set; }
        public int WallSide => _wallSide;

        // parkour tuning
        const float ClimbReach = 1.9f;      // highest ledge (above the feet) the kid can pull up onto from a jump
        const float StepClimb = 0.9f;       // ledges this low are climbed even without jumping
        const float StepUp = 0.6f;          // ledges this low are just stepped onto, no climb animation
        const float StrideTime = 0.24f;     // a gap the kid crosses in this long is strided over without a jump
        const float StrideHop = 3.4f;       // upward speed of that stride
        const float LedgeGrace = 0.14f;     // a jump this late after reaching a ledge still climbs it
        const float WallKick = 4.2f;        // upward kick off the end of a wall run
        const float WallRunHeight = 0.5f;   // feet above the roof the run started from, along the wall
        const float WallRunArc = 0.3f;      // extra rise in the middle of the wall
        const float WallRunTilt = 32f;      // lean of the head away from the wall, on top of the clip's own lean
        const float WallFootGap = 0.04f;    // how far the sole nearest the wall stays off the wall face
        float _wallOffset;                  // sideways shift of the body that keeps the nearest foot on the wall face
        float _wallFromY;
        // Side the wall is on in the Mixamo wall-run clip (-1 left, 1 right). Walls on the other side play it mirrored.
        const int WallRunClipSide = 1;   // seen from behind, the clip's feet lean right
        /// <summary>Test autopilot for -ghcapture screenshots. Dodges, jumps and slides, and never crashes.</summary>
        public bool Autopilot;
        /// <summary>Last-second saves left on the first run (auto vault, slide or sidestep). Only used while AssistActive.</summary>
        public int Assists;
        public bool AssistActive;
        public event System.Action Assisted;

        int _lane = 1, _fromLane = 1;
        float _laneT = 1f, _laneStartX;
        float _vy;
        float _coyote;
        float _climbDur = 0.3f;
        bool _vaulting, _vaultPending;
        Obstacle _vaultWall;
        float _vaultT, _vaultDur, _vaultFrom, _vaultLand, _vaultPeak;
        const float VaultLook = 0.6f;       // a jump this many seconds before a low wall becomes a vault
        const float VaultTakeoff = 0.2f;    // seconds of running between take-off and the wall centre
        float _slideTimer;
        float _lastGround;
        float _stumbleTimer;
        float _lastLaneChangeTime = -10f;
        float _slideStartTime = -10f;
        int _chain;
        float _lastTokenTime = -10f;
        float _stepPhase;
        float _squash;      // spring for squash and stretch
        float _squashVel;
        float _crashTime;
        Vector3 _crashVel;
        bool _climbing;
        float _climbT, _climbFrom, _climbTo;
        int _wallSide;
        float _wallLean;
        float _airPeak;
        float _rollTimer;
        float _brace;       // time spent pressed against a ledge without jumping
        float _prevZ;

        /// <summary>The pull-up is quicker at speed, so a climb never feels like a stop.</summary>
        float ClimbTime => Mathf.Lerp(0.4f, 0.27f, Mathf.Clamp01((Speed - 9f) / 13f));

        public PlayerController(RunnerConfig cfg, TrackGenerator track, InputRouter input, KidRig rig)
        {
            _cfg = cfg; _track = track; _input = input; Rig = rig;
        }

        public void Reset()
        {
            _lane = _fromLane = 1; _laneT = 1f;
            Position = new Vector3(0, 0, 0);
            _vy = 0; _coyote = 0; _slideTimer = 0; _lastGround = 0; _stumbleTimer = 0;
            Grounded = true; Gliding = false; Dead = false;
            KiteWindTime = 0; Tokens = 0; NearMisses = 0; _chain = 0;
            _climbing = false; _vaulting = false; _vaultPending = false; WallRunning = false; _wallLean = 0; _wallOffset = 0; _rollTimer = 0; _airPeak = 0;
            Rig.Body.localPosition = Vector3.zero;
            _squash = 0; _squashVel = 0;
            Rig.ResetPose();
            Rig.SetState(AnimState.Idle);
            Rig.Root.localScale = Vector3.one;
            Apply();
        }

        public void Shift(float dz) => Position.z -= dz;

        // -------------------------------------------------------------- per-frame

        public void Tick(float dt)
        {
            if (Dead) { TickCrash(dt); return; }

            HandleCommands();
            Assist();

            // smoothstep between lanes
            float prevX = Position.x;
            if (_laneT < 1f)
            {
                _laneT = Mathf.Min(1f, _laneT + dt / _cfg.laneChangeTime);
                float e = _laneT * _laneT * (3f - 2f * _laneT);
                Position.x = Mathf.Lerp(_laneStartX, _track.LaneX(_lane), e);
            }
            else Position.x = _track.LaneX(_lane);
            LateralVelocity = dt > 0 ? (Position.x - prevX) / dt : 0;

            // a stumble or a pull-up costs some forward speed
            float prevZ = Position.z;
            _prevZ = prevZ;
            float speed = Speed * (_stumbleTimer > 0 ? 0.8f : 1f) * (_climbing ? 0.6f : 1f);
            Position.z += speed * dt;

            TickVertical(dt);
            if (Dead) return;

            if (_slideTimer > 0f) _slideTimer -= dt;
            if (_stumbleTimer > 0f) _stumbleTimer -= dt;
            if (_rollTimer > 0f) _rollTimer -= dt;
            if (KiteWindTime > 0f)
            {
                KiteWindTime -= dt;
                // don't let the wind run out mid-glide over a gap, that would be a cheap death
                if (KiteWindTime <= 0f && !Grounded && !_track.AnyGroundAt(Position.z + speed * 0.4f))
                    KiteWindTime = 0.05f;
            }

            CheckObstacles(prevZ);
            if (Dead) return;
            CheckTokens();

            if (Grounded && !Sliding)
            {
                _stepPhase += dt * speed * 0.3f;
                if (_stepPhase >= 1f) { _stepPhase -= 1f; Footstep?.Invoke(); }
            }

            UpdateAnimation(dt, speed);
            Apply();
        }

        void HandleCommands()
        {
            if (Autopilot) Drive();
            float buf = _cfg.inputBuffer;
            var cmd = _input.Peek(buf);
            if (cmd == GameCommand.None) return;

            switch (cmd)
            {
                case GameCommand.Left:
                case GameCommand.Right:
                    _input.Pop(buf);
                    ChangeLane(cmd == GameCommand.Left ? -1 : 1);
                    break;
                case GameCommand.Jump:
                    if (Grounded && !_vaulting && FindParapet(Speed * VaultLook, out var wall))
                    {
                        // jumping in front of a low wall turns into a vault. Keep running to the take-off spot, then go over.
                        _input.Pop(buf);
                        _vaultWall = wall;
                        _vaultPending = true;
                    }
                    else if (_vaultPending || _vaulting)
                    {
                        _input.Pop(buf);
                    }
                    else if (Grounded || _coyote > 0f)
                    {
                        _input.Pop(buf);
                        DoJump();
                    }
                    else if (KiteWindActive)
                    {
                        _input.Pop(buf); // with Kite Wind, holding is what glides, so the swipe is just eaten
                    }
                    // anything else stays buffered until we land, or until it expires
                    break;
                case GameCommand.Slide:
                    _input.Pop(buf);
                    if (Grounded) StartSlide();
                    else
                    {
                        // fast-fall, then slide on landing
                        _vy = Mathf.Min(_vy, -_cfg.fastFallSpeed);
                        Gliding = false;
                        _slideTimer = _cfg.slideTime;
                        _slideStartTime = Time.time;
                    }
                    break;
                default:
                    break;
            }
        }

        /// <summary>
        /// Safety net for the very first run. If an obstacle is about to hit and the player hasn't reacted,
        /// make the right move for them (vault, slide under laundry, sidestep), but only a few times.
        /// </summary>
        void Assist()
        {
            if (!AssistActive || Assists <= 0 || Autopilot || !Grounded || _vaulting || _vaultPending || _climbing || _laneT < 1f) return;
            var list = _track.Obstacles;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o.hit || o.passed || (o.lane >= 0 && o.lane != _lane)) continue;
                float d = o.z0 - Position.z - _cfg.bodyHalfDepth;
                if (d < 0f) continue;
                if (o.type == ObstacleType.Parapet && d < Speed * 0.22f) { _vaultWall = o; _vaultPending = true; }
                else if (o.type == ObstacleType.Laundry && d < Speed * 0.2f && !Sliding) StartSlide();
                else if ((o.type == ObstacleType.Tank || o.type == ObstacleType.Dish) && d < Speed * 0.4f)
                {
                    int free = -1;
                    foreach (int l in new[] { _lane - 1, _lane + 1 })
                        if (l >= 0 && l <= 2 && LaneClear(l, Position.z, o.z1 + 2f)) { free = l; break; }
                    if (free >= 0) ChangeLane(free - _lane);
                    else if (o.type == ObstacleType.Dish && d < Speed * 0.2f) DoJump();   // boxed in, but a dish is low enough to jump
                    else continue;
                }
                else continue;
                Assists--;
                Assisted?.Invoke();
                return;
            }
        }

        bool LaneClear(int lane, float z0, float z1)
        {
            var list = _track.Obstacles;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o.hit || o.z1 < z0 || o.z0 > z1) continue;
                if (o.lane < 0 || o.lane == lane) return false;
            }
            return true;
        }

        void ChangeLane(int dir)
        {
            int target = Mathf.Clamp(_lane + dir, 0, 2);
            if (target == _lane) return;
            _fromLane = _lane;
            _lane = target;
            _laneStartX = Position.x;
            _laneT = 0f;
            _lastLaneChangeTime = Time.time;
            LaneChanged?.Invoke();
        }

        void DoJump()
        {
            _vy = _cfg.JumpVelocity;
            Grounded = false;
            _coyote = 0f;
            _slideTimer = 0f;
            _airPeak = Position.y;
            _squashVel += 6f;
            Jumped?.Invoke();
        }

        void StartSlide()
        {
            _slideTimer = _cfg.slideTime;
            _slideStartTime = Time.time;
            SlideStarted?.Invoke();
        }

        /// <summary>Finds the nearest low wall ahead in the current lane, within range.</summary>
        bool FindParapet(float range, out Obstacle wall)
        {
            wall = null;
            float best = float.MaxValue;
            var list = _track.Obstacles;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o.type != ObstacleType.Parapet || o.hit || (o.lane >= 0 && o.lane != _lane)) continue;
                float d = o.z0 - Position.z;
                if (d > -0.1f && d < range && d < best) { best = d; wall = o; }
            }
            return wall != null;
        }

        /// <summary>
        /// Speed vault. A low hop that peaks over the wall, with the clip retimed so the hand plant lands on
        /// the wall top. The kid clears it by a few centimetres rather than a full jump height, which reads far better.
        /// </summary>
        void StartVault(Obstacle o)
        {
            float hd = _cfg.bodyHalfDepth;
            float zc = (o.z0 + o.z1) * 0.5f;
            float half = Mathf.Max(zc - Position.z, (o.z1 - o.z0) * 0.5f + hd + Speed * VaultTakeoff);
            _vaultFrom = Position.y;
            float land = _track.GroundAt(GroundLane(), zc + half);
            _vaultLand = float.IsNegativeInfinity(land) ? Position.y : Mathf.Min(land, Position.y + 0.3f);
            _vaultDur = 2f * half / Mathf.Max(1f, Speed);
            // pick the peak so the feet clear the whole wall top, body depth included
            float e = ((o.z1 - o.z0) * 0.5f + hd) / (2f * half);
            float fe = Mathf.Clamp(0.5f - e, 0.05f, 0.5f);
            float baseAtEdge = Mathf.Lerp(_vaultFrom, _vaultLand, fe);
            _vaultPeak = Mathf.Max(0.25f, (o.top + 0.06f - baseAtEdge) / (4f * fe * (1f - fe)));
            _vaultT = 0f;
            _vaulting = true;
            _vaultPending = false;
            Grounded = false;
            _slideTimer = 0f;
            // stretch the clip's take-off-to-landing section over exactly the vault, then cut straight back to the run
            Rig.VaultSpeed = Mathf.Clamp((KidRig.VaultClipLand - KidRig.VaultClipStart) / _vaultDur, 0.8f, 1.6f);
            Rig.PlayOneShot(AnimState.Vault, _vaultDur);
            _squashVel += 4f;
            Jumped?.Invoke();
            Vaulted?.Invoke();
        }

        bool ParapetAhead(float range)
        {
            var list = _track.Obstacles;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o.type != ObstacleType.Parapet || (o.lane >= 0 && o.lane != _lane)) continue;
                float d = o.z0 - Position.z;
                if (d > -0.2f && d < range) return true;
            }
            return false;
        }

        int GroundLane()
        {
            // whichever lane the body's centre is over, which matters mid lane change
            return Mathf.Clamp(Mathf.RoundToInt(Position.x / _cfg.laneWidth) + 1, 0, 2);
        }

        void StartClimb(float top)
        {
            // a small rise is a quick step up, not a pull-up
            bool step = top - Position.y <= StepUp;
            _climbDur = step ? 0.12f : ClimbTime;
            _climbing = true;
            _climbT = 0f;
            _climbFrom = Position.y;
            _climbTo = top;
            _vy = 0f;
            Grounded = false;
            Gliding = false;
            WallRunning = false;
            _slideTimer = 0f;
            if (step) { _squashVel += 2f; return; }
            Rig.PlayOneShot(AnimState.Climb, ClimbTime);
            _squashVel += 4f;
            Climbed?.Invoke();
        }

        void TickVertical(float dt)
        {
            int lane = GroundLane();
            float ground = _track.GroundAt(lane, Position.z);
            bool hasGround = !float.IsNegativeInfinity(ground);

            if (_vaulting)
            {
                _vaultT = Mathf.Min(1f, _vaultT + dt / _vaultDur);
                float f = _vaultT;
                Position.y = Mathf.Lerp(_vaultFrom, _vaultLand, f) + _vaultPeak * 4f * f * (1f - f);
                if (_vaultT >= 1f)
                {
                    _vaulting = false;
                    Grounded = true;
                    _vy = 0f;
                    _lastGround = hasGround ? ground : _vaultLand;
                    Position.y = hasGround ? Mathf.Max(ground, Position.y) : Position.y;
                    if (!hasGround) Grounded = false;
                    _squashVel -= 3f;
                    Landed?.Invoke();
                }
                return;
            }
            if (_vaultPending)
            {
                var w = _vaultWall;
                bool valid = Grounded && w != null && !w.hit && (w.lane < 0 || w.lane == _lane) && w.z0 > Position.z - 0.1f;
                if (!valid) _vaultPending = false;
                else
                {
                    float hd = _cfg.bodyHalfDepth;
                    float takeoff = (w.z1 - w.z0) * 0.5f + hd + Speed * VaultTakeoff;
                    if ((w.z0 + w.z1) * 0.5f - Position.z <= takeoff + Speed * dt) StartVault(w);
                    if (_vaulting) return;
                }
            }

            // pull-up onto the ledge, ease-out so it rises quickly and settles at the top
            if (_climbing)
            {
                _climbT = Mathf.Min(1f, _climbT + dt / _climbDur);
                float e = 1f - (1f - _climbT) * (1f - _climbT);
                Position.y = Mathf.Lerp(_climbFrom, _climbTo, e);
                if (_climbT >= 1f)
                {
                    _climbing = false;
                    Grounded = true;
                    Position.y = _climbTo;
                    _lastGround = _climbTo;
                    Landed?.Invoke();
                }
                return;
            }

            if (Grounded)
            {
                if (!hasGround || ground < Position.y - 0.6f)
                {
                    // ran off an edge or down a big step; coyote time only applies to real edges
                    Grounded = false;
                    _coyote = hasGround ? 0f : _cfg.coyoteTime;
                    _vy = 0f;
                    _airPeak = Position.y;
                    // narrow gaps onto a roof that's level or lower get strided over without needing a jump
                    if (!hasGround)
                    {
                        float far = _track.GroundAt(lane, Position.z + Speed * StrideTime);
                        if (!float.IsNegativeInfinity(far) && far <= Position.y + 0.2f && far > Position.y - 2f)
                        {
                            _vy = StrideHop;
                            _coyote = 0f;
                            Rig.PlayOneShot(AnimState.Jump, 0.22f);
                        }
                    }
                }
                else if (ground > Position.y + 0.35f)
                {
                    // Knee-high ledges are climbed in stride. Taller ones need a jump, but we forgive a jump
                    // that's a split second late by holding the kid against the wall for LedgeGrace.
                    float rise = ground - Position.y;
                    if (rise <= StepClimb) StartClimb(ground);
                    else if (rise <= ClimbReach)
                    {
                        if (_input.Peek(_cfg.inputBuffer) == GameCommand.Jump) { _input.Pop(_cfg.inputBuffer); _brace = 0f; StartClimb(ground); }
                        else
                        {
                            Position.z = _prevZ;
                            _brace += dt;
                            if (_brace > LedgeGrace) { _brace = 0f; Crash("wall"); }
                        }
                    }
                    else Crash("wall");
                    return;
                }
                else
                {
                    Position.y = Mathf.MoveTowards(Position.y, ground, dt * 12f);
                    _lastGround = ground;
                    _brace = 0f;
                    // a jump pressed slightly early fires the moment we touch down
                    if (_input.Peek(_cfg.inputBuffer) == GameCommand.Jump) { _input.Pop(_cfg.inputBuffer); DoJump(); }
                    return;
                }
            }

            if (_coyote > 0f) _coyote -= dt;

            // over a gap in an outer lane beside a wall, run along the wall instead of falling
            float wallH, wz0, wz1;
            if (!hasGround && _track.WallRunAt(lane, Position.z, out wallH, out wz0, out wz1) && Position.y > wallH - 0.7f && _vy > -6f)
            {
                if (!WallRunning)
                {
                    WallRunning = true;
                    _wallSide = lane == 0 ? -1 : 1;
                    _wallFromY = Position.y;
                    Gliding = false;
                    // retime the wall section of the clip to play once across the whole wall, so no run-up steps or loop pop
                    float wallTime = Mathf.Max(0.25f, (wz1 - Position.z) / Mathf.Max(1f, Speed));
                    Rig.WallRunSpeed = Mathf.Clamp((KidRig.WallRunClipEnd - KidRig.WallRunClipStart) / wallTime, 0.6f, 1.6f);
                    WallRunStarted?.Invoke();
                }
                // Scripted path along the wall. Settle to running height whatever the entry speed was,
                // add a gentle arc over the gap, and kick off at the far end.
                float f = Mathf.Clamp01((Position.z - wz0) / Mathf.Max(1f, wz1 - wz0));
                float settle = Mathf.Clamp01(f * 4f);
                settle = settle * settle * (3f - 2f * settle);
                float target = Mathf.Lerp(_wallFromY, wallH + WallRunHeight, settle) + WallRunArc * Mathf.Sin(f * Mathf.PI);
                float newY = Mathf.MoveTowards(Position.y, target, dt * 9f);
                _vy = (newY - Position.y) / Mathf.Max(dt, 1e-4f);
                Position.y = newY;
                _airPeak = Mathf.Max(_airPeak, Position.y);
                return;
            }
            if (WallRunning)
            {
                // wall ended or the player steered off it, so kick off into a little hop
                WallRunning = false;
                _vy = Mathf.Max(_vy, WallKick);
                _airPeak = Position.y;   // measure the drop from the kick-off so a normal exit doesn't trigger a roll
                _squashVel += 5f;
                Jumped?.Invoke();
            }

            float prevY = Position.y;
            bool wantGlide = KiteWindActive && _input.Holding && _vy <= 2f && _slideTimer <= 0f;
            Gliding = wantGlide;
            if (Gliding)
            {
                float target = _lastGround + _cfg.glideHeight;
                _vy = Mathf.MoveTowards(_vy, Mathf.Clamp((target - Position.y) * 3f, -4f, 6f), dt * 30f);
            }
            else
            {
                _vy -= _cfg.Gravity * dt;
            }
            Position.y += _vy * dt;
            _airPeak = Mathf.Max(_airPeak, Position.y);

            if (hasGround)
            {
                if (Position.y <= ground && prevY >= ground - 0.3f && _vy <= 0f)
                {
                    float impact = -_vy;
                    // dropped well beyond a normal jump height, so tuck and roll out of it
                    if (_airPeak - ground > _cfg.jumpHeight + 0.6f && _slideTimer <= 0f && !Gliding)
                    {
                        Rig.PlayOneShot(AnimState.Roll, 0.55f);
                        _rollTimer = 0.5f;
                        Rolled?.Invoke();
                    }
                    Position.y = ground;
                    _vy = 0f;
                    Grounded = true;
                    Gliding = false;
                    _lastGround = ground;
                    _squashVel -= Mathf.Clamp(impact * 0.6f, 2f, 9f);
                    Landed?.Invoke();
                    if (impact > 12f) HardLanding?.Invoke(impact);
                    if (_slideTimer > 0f) SlideStarted?.Invoke();
                    if (_input.Peek(_cfg.inputBuffer) == GameCommand.Jump) { _input.Pop(_cfg.inputBuffer); DoJump(); }
                }
                else if (Position.y < ground - 0.3f && prevY < ground - 0.3f && !Grounded)
                {
                    // flew into the side of a taller roof; grab the ledge if it's within reach
                    if (ground - Position.y <= ClimbReach) StartClimb(ground);
                    else Crash("wall");
                }
            }
            if (Position.y < _lastGround - 5f) Crash("fall");
        }

        void CheckObstacles(float prevZ)
        {
            float bodyH = Sliding || _rollTimer > 0f ? _cfg.slideHeight : _cfg.standHeight;
            float feet = Position.y;
            float head = feet + bodyH;
            float hw = _cfg.bodyHalfWidth, hd = _cfg.bodyHalfDepth;
            float pz0 = Position.z - hd, pz1 = Position.z + hd;
            float lw = _cfg.laneWidth;

            var list = _track.Obstacles;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o.hit) continue;

                // once an obstacle is behind us, check whether it was a near miss
                if (!o.passed && o.z1 < pz0)
                {
                    o.passed = true;
                    if (IsNearMiss(o, feet)) { NearMisses++; NearMiss?.Invoke(new Vector3(Position.x, feet + 1f, Position.z)); }
                    continue;
                }
                if (o.z1 < pz0 || o.z0 > pz1) continue;

                // lane -1 means it spans the full roof width
                bool overlapX;
                if (o.lane < 0) overlapX = true;
                else
                {
                    float ox = _track.LaneX(o.lane);
                    float ohw = o.type == ObstacleType.Tank ? 0.85f : (o.type == ObstacleType.Dish ? 0.55f : 1.1f);
                    overlapX = Mathf.Abs(Position.x - ox) < ohw + hw;
                }
                if (!overlapX) continue;

                // jumped over it or slid under it
                if (feet >= o.top - 0.02f || head <= o.bottom) continue;

                o.hit = true;
                bool frontal = prevZ + hd <= o.z0 + 0.05f || o.type == ObstacleType.Laundry || o.type == ObstacleType.Parapet;
                if (!frontal && _laneT < 1f)
                {
                    // only clipped the side mid lane change, so be forgiving and bounce back with a stumble
                    Stumble();
                    return;
                }
                Crash(o.type.ToString());
                return;
            }
        }

        bool IsNearMiss(Obstacle o, float feet)
        {
            if (o.hit) return false;
            switch (o.type)
            {
                case ObstacleType.Tank:
                case ObstacleType.Dish:
                    // dodged out of its lane at the last moment, or skimmed just over the top
                    return Mathf.Abs(_fromLane - o.lane) == 0 && Time.time - _lastLaneChangeTime < 0.45f
                        || (feet > o.top && feet - o.top < 0.3f);
                case ObstacleType.Parapet:
                    return feet > o.top && feet - o.top < 0.25f;
                case ObstacleType.Laundry:
                    return Sliding && Time.time - _slideStartTime < 0.3f;
            }
            return false;
        }

        void CheckTokens()
        {
            var list = _track.Tokens;
            float cy = Position.y + (Sliding ? 0.4f : 0.9f);
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var t = list[i];
                if (Mathf.Abs(t.z - Position.z) > 0.9f) continue;
                if (Mathf.Abs(t.x - Position.x) > 0.95f) continue;
                if (Mathf.Abs(t.y - cy) > 1.15f) continue;
                var pos = new Vector3(t.x, t.y, t.z);
                if (t.kiteWind)
                {
                    KiteWindTime = _cfg.kiteWindDuration;
                    KiteWindStarted?.Invoke();
                }
                else
                {
                    Tokens++;
                    _chain = Time.time - _lastTokenTime < 0.7f ? _chain + 1 : 0;
                    _lastTokenTime = Time.time;
                    TokenCollected?.Invoke(pos, _chain);
                }
                _track.ReleaseToken(t);
            }
        }

        void Stumble()
        {
            _stumbleTimer = 0.45f;
            // send the kid back to the lane they came from
            int back = _fromLane;
            _fromLane = _lane;
            _lane = back;
            _laneStartX = Position.x;
            _laneT = 0f;
            Rig.PlayOneShot(AnimState.Stumble, 0.45f);
            Stumbled?.Invoke();
        }

        void Crash(string cause)
        {
            if (Dead) return;
            if (Autopilot)
            {
                var near = new System.Text.StringBuilder();
                foreach (var o in _track.Obstacles)
                    if (o.z1 > Position.z - 4f && o.z0 < Position.z + 6f) near.Append($" [{o.type} lane={o.lane} z={o.z0:0.0}-{o.z1:0.0}]");
                Debug.Log($"[GHURI] autopilot-hit {cause} z={Position.z:0.0} y={Position.y:0.00} lane={_lane} from={_fromLane} laneT={_laneT:0.00} grounded={Grounded} sliding={Sliding} speed={Speed:0.0} near:{near}");
                if (cause == "fall" || cause == "wall") AutopilotRescue();
                return;
            }
            Dead = true;
            Gliding = false;
            _crashTime = 0f;
            _climbing = false;
            WallRunning = false;
            _crashVel = new Vector3(0, cause == "fall" ? 0f : 5.5f, cause == "fall" ? Speed * 0.5f : -3f);
            Rig.SetState(AnimState.Crash);
            Crashed?.Invoke(cause);
        }

        void TickCrash(float dt)
        {
            _crashTime += dt;
            if (_crashTime < 1.6f)
            {
                _crashVel.y -= _cfg.Gravity * 0.6f * dt;
                Position += _crashVel * dt;
                int lane = GroundLane();
                float g = _track.GroundAt(lane, Position.z);
                if (!float.IsNegativeInfinity(g) && Position.y < g && _crashVel.y < 0)
                {
                    Position.y = g;
                    _crashVel *= 0.3f;
                    _crashVel.y = Mathf.Abs(_crashVel.y) * 0.3f;
                }
            }
            Rig.Tick(dt, 0);
            Apply();
        }

        void UpdateAnimation(float dt, float speed)
        {
            AnimState s;
            if (_stumbleTimer > 0f) s = AnimState.Stumble;
            else if (_climbing && _climbDur > 0.2f) s = AnimState.Climb;
            else if (_vaulting) s = AnimState.Vault;
            else if (WallRunning) s = _wallSide == WallRunClipSide ? AnimState.WallRun : AnimState.WallRunMirror;
            else if (Gliding) s = AnimState.Glide;
            else if (Sliding && Grounded) s = AnimState.Slide;
            else if (!Grounded) s = _vy > 0 ? AnimState.Jump : AnimState.Fall;
            else s = AnimState.Run;
            Rig.SetState(s);
            Rig.Tick(dt, speed);

            // damped spring for squash and stretch; jumps and landings just kick its velocity
            _squashVel += (-_squash * 160f - _squashVel * 14f) * dt;
            _squash += _squashVel * dt;
            float sq = Mathf.Clamp(_squash * 0.04f, -0.1f, 0.1f);
            Rig.Root.localScale = new Vector3(1f - sq * 0.5f, 1f + sq, 1f - sq * 0.5f);
            // blend the wall-run lean in and out rather than snapping
            _wallLean = Mathf.MoveTowards(_wallLean, WallRunning ? 1f : 0f, dt * 7f);
            float wl = _wallLean * _wallLean * (3f - 2f * _wallLean);
            // On a wall run, slide the body sideways until the foot nearest the wall touches the wall face.
            // The feet move with the clip, so this is measured on the posed bones every frame rather than
            // using a fixed offset that would only be right for one frame of the animation.
            if (WallRunning && Rig.FootL != null)
            {
                float fl = Kit.RunWallFace - _wallSide * Rig.FootL.position.x;
                float fr = Kit.RunWallFace - _wallSide * Rig.FootR.position.x;
                float err = Mathf.Min(fl, fr) - WallFootGap;
                _wallOffset = Mathf.Clamp(_wallOffset + err * Mathf.Min(1f, dt * 14f), 0f, 2f);
            }
            else _wallOffset = Mathf.MoveTowards(_wallOffset, 0f, dt * 5f);
            Rig.Body.localPosition = new Vector3(_wallSide * _wallOffset, 0, 0);
            // pull-ups tip the body forward over the ledge, then straighten as the feet come up.
            // Yaw and roll lean into lane changes, plus the head tilt away from the wall.
            float climbPitch = _climbing && _climbDur > 0.2f ? 28f * Mathf.Sin(Mathf.PI * _climbT) : 0f;
            Rig.Body.localRotation = Quaternion.Euler(climbPitch, LateralVelocity * 1.2f + _wallSide * 4f * wl, -LateralVelocity * 1.8f + _wallSide * WallRunTilt * wl);
        }

        public void TickIdle(float dt)
        {
            Rig.SetState(AnimState.Idle);
            Rig.Tick(dt, 0);
            Apply();
        }

        // ------------------------------------------------------------ test autopilot

        void Drive()
        {
            if (!Grounded) return;
            float look = Speed * 0.42f;
            int wallSide;
            if (_track.WallRunAhead(Position.z, Speed * 1.3f, out wallSide))
            {
                int want = wallSide < 0 ? 0 : 2;
                if (_lane != want && _laneT >= 1f) { ChangeLane(want > _lane ? 1 : -1); return; }
            }
            float ahead = _track.GroundAt(_lane, Position.z + Speed * 0.14f);
            if (!float.IsNegativeInfinity(ahead) && ahead > Position.y + StepClimb) { DoJump(); return; }
            var list = _track.Obstacles;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                float d = o.z0 - Position.z;
                if (d < 0f || d > look) continue;
                if (o.lane >= 0 && o.lane != _lane) continue;
                if (o.type == ObstacleType.Laundry) { StartSlide(); return; }
                if (o.type == ObstacleType.Parapet) { _input.Press(GameCommand.Jump); return; }
                // tank or dish: step to a free lane
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    int l = _lane + dir;
                    if (l < 0 || l > 2 || LaneBlocked(l, Position.z, Position.z + look + 2f)) continue;
                    ChangeLane(dir);
                    return;
                }
                DoJump();
                return;
            }
            if (!_track.AnyGroundAt(Position.z + Speed * 0.28f) || float.IsNegativeInfinity(_track.GroundAt(_lane, Position.z + Speed * 0.28f))) DoJump();
        }

        bool LaneBlocked(int lane, float z0, float z1)
        {
            var list = _track.Obstacles;
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if ((o.lane == lane || o.lane < 0) && o.z1 > z0 && o.z0 < z1 && o.type != ObstacleType.Laundry) return true;
            }
            return false;
        }

        void AutopilotRescue()
        {
            Debug.Log($"[GHURI] rescue z={Position.z:0} y={Position.y:0.00} lane={_lane} wall={WallRunning} climb={_climbing}");
            // land on whatever roof is here instead of crashing
            for (int l = 0; l < 3; l++)
            {
                float g = _track.GroundAt(l, Position.z);
                if (float.IsNegativeInfinity(g)) continue;
                _lane = _fromLane = l; _laneT = 1f;
                Position.x = _track.LaneX(l);
                Position.y = g; _vy = 0f; Grounded = true; _lastGround = g;
                return;
            }
            _vy = _cfg.JumpVelocity;
        }

        void Apply()
        {
            Rig.Root.position = Position;
        }
    }
}
