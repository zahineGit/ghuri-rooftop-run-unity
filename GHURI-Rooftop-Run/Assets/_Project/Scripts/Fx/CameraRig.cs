using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Chase camera for the run. It leans into lane changes, widens the FOV with speed, pulls back in
    /// portrait so all three lanes fit, and shakes on impacts (capped, and the player can turn it off).
    /// </summary>
    public class CameraRig
    {
        public readonly Camera Cam;
        readonly Transform _t;

        Vector3 _pos;
        float _y;
        float _roll;
        public float CurveLean;   // -1..1 from the curved world; the camera banks gently into the bend
        float _curveRoll;
        float _fovKick;
        float _shake;
        float _shakeSeed;
        public bool ShakeEnabled = true;
        public float TitleBlend; // 1 = title framing, 0 = run framing

        // parkour framing, fed in by the game every frame before Tick
        float _climbTo = float.NaN;
        int _wallSide;
        float _wall;      // 0..1 blend into wall-run framing

        /// <summary>While climbing the camera rises to the ledge ahead of the kid; on a wall run it swings out from the wall and leans with it.</summary>
        public void SetParkour(bool climbing, float climbTo, bool wallRunning, int wallSide)
        {
            _climbTo = climbing ? climbTo : float.NaN;
            if (wallRunning) _wallSide = wallSide;
            _wallTarget = wallRunning ? 1f : 0f;
        }
        float _wallTarget;
        float _pitchFix;  // extra downward tilt that keeps the kid's feet inside the frame

        public CameraRig(Camera cam)
        {
            Cam = cam;
            _t = cam.transform;
            _shakeSeed = Random.value * 100f;
        }

        public void Snap(Vector3 player)
        {
            _y = player.y;
            _pos = Target(player, 0);
            _t.position = _pos;
        }

        // world was recentred; move with it so the smoothing doesn't see a jump
        public void Shift(float dz)
        {
            _pos.z -= dz;
            _t.position -= new Vector3(0, 0, dz);
        }

        public void Shake(float amount) { if (ShakeEnabled) _shake = Mathf.Min(0.6f, Mathf.Max(_shake, amount)); }
        public void Kick(float fov) { _fovKick = Mathf.Max(_fovKick, fov); }

        // 0 at aspect 1.25 or wider, 1 at 9:16 portrait
        float Portrait => Mathf.Clamp01((1.25f - Cam.aspect) / 0.75f);

        Vector3 Target(Vector3 p, float speedFactor)
        {
            float pb = Portrait;
            // low over-the-shoulder chase cam, kid in the lower third and skyline above
            var offRun = Vector3.Lerp(new Vector3(0, 2.05f, -3.5f), new Vector3(0, 2.6f, -4.6f), pb);
            offRun.z -= speedFactor * 0.6f;
            var offTitle = Vector3.Lerp(new Vector3(2.4f, 1.3f, -5.2f), new Vector3(2.2f, 1.4f, -6.2f), pb);
            var off = Vector3.Lerp(offRun, offTitle, TitleBlend);
            return new Vector3(p.x * Mathf.Lerp(0.85f, 0.7f, pb) + off.x, _y + off.y, p.z + off.z);
        }

        public void Tick(float dt, Vector3 player, float speed, float lateralVel, bool grounded, float maxSpeed)
        {
            float sf = Mathf.Clamp01((speed - 9f) / Mathf.Max(1f, maxSpeed - 9f));
            // Vertical follow is lazy on the way up so jumps feel like jumps, and quicker once the kid
            // drops below the framing line (big drops, wall-run exits) so landings stay on screen.
            float yRate = grounded ? (player.y < _y - 0.2f ? 14f : 6f) : (player.y < _y - 0.3f ? 4.5f : 1.6f);
            float yGoal = player.y;
            // when climbing, get up over the ledge quickly or the wall fills the whole screen
            if (!float.IsNaN(_climbTo)) { yGoal = _climbTo; yRate = 11f; }
            _y = Mathf.Lerp(_y, yGoal, 1f - Mathf.Exp(-yRate * dt));
            _wall = Mathf.MoveTowards(_wall, _wallTarget, dt * 3.5f);
            float wb = _wall * _wall * (3f - 2f * _wall);
            if (player.y < _y - 0.6f) _y = player.y + 0.6f; // keep falls and landing rolls in frame

            var target = Target(player, sf);
            // on a wall run, step away from the wall and up a little so the kid is framed against it
            target.x -= _wallSide * 0.9f * wb;
            target.y += 0.25f * wb;
            _pos.x = Mathf.Lerp(_pos.x, target.x, 1f - Mathf.Exp(-8f * dt));
            _pos.y = Mathf.Lerp(_pos.y, target.y, 1f - Mathf.Exp(-10f * dt));
            _pos.z = target.z; // no smoothing on z, otherwise the camera falls behind at high speed

            _roll = Mathf.Lerp(_roll, -lateralVel * 0.55f, 1f - Mathf.Exp(-10f * dt));
            _fovKick = Mathf.MoveTowards(_fovKick, 0f, dt * 18f);
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.8f);

            var shakeOff = Vector3.zero;
            if (_shake > 0f)
            {
                float t = Time.unscaledTime * 32f;
                shakeOff = new Vector3(Mathf.PerlinNoise(_shakeSeed, t) - 0.5f, Mathf.PerlinNoise(t, _shakeSeed) - 0.5f, 0) * (_shake * 0.6f);
            }
            _t.position = _pos + shakeOff;

            // aim lower when the kid has dropped below the follow height, so a big drop never lands off-screen
            float lookY = Mathf.Min(_y, player.y + 0.35f) + 1.55f;
            var lookAt = Vector3.Lerp(new Vector3(player.x * 0.9f, lookY, player.z + 9f), player + new Vector3(-0.4f, 2.3f, 6f), TitleBlend);
            var rot = Quaternion.LookRotation(lookAt - _t.position, Vector3.up);

            float pb = Portrait;
            float baseFov = Mathf.Lerp(58f, 70f, pb);
            float fov = baseFov + sf * 8f + _fovKick + 5f * wb;
            fov = Mathf.Lerp(fov, Mathf.Lerp(52f, 68f, pb), TitleBlend);
            Cam.fieldOfView = fov;

            // Last-resort framing fix. If the kid's feet end up below the bottom edge (big drop, landing
            // roll, falling off a wall run), pitch down by just enough to bring them back in. It snaps
            // down immediately and eases back up.
            float need = 0f;
            if (TitleBlend < 0.5f)
            {
                Vector3 local = Quaternion.Inverse(rot) * (player + Vector3.up * 0.05f - _t.position);
                float below = Mathf.Atan2(-local.y, Mathf.Max(0.1f, local.z)) * Mathf.Rad2Deg;
                need = Mathf.Max(0f, below - (fov * 0.5f - 3f));
            }
            _pitchFix = need > _pitchFix ? need : Mathf.Lerp(_pitchFix, need, 1f - Mathf.Exp(-4f * dt));
            _curveRoll = Mathf.Lerp(_curveRoll, -CurveLean * 2.2f, 1f - Mathf.Exp(-2f * Time.deltaTime));
            _t.rotation = rot * Quaternion.Euler(_pitchFix, 0, _roll + _curveRoll - _wallSide * 6f * wb);

            // The curved world (GhuriBend.hlsl) draws far roofs off to the side and lower than where they
            // really are, so cull with a wider view than the one drawn, or bent roofs at the screen edge
            // would vanish while still on screen.
            Cam.cullingMatrix = Matrix4x4.Perspective(Mathf.Min(fov + 18f, 120f), Cam.aspect, Cam.nearClipPlane, Cam.farClipPlane)
                                * Cam.worldToCameraMatrix;
        }
    }
}
