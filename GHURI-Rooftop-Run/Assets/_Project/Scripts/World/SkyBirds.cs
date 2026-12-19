using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Birds over the rooftops: one pigeon flock wheeling in wide loops, like the pigeon keepers' flocks over
    /// Old Dhaka at sunset, and smaller groups crossing the sky. Each bird flaps, glides and banks into turns.
    /// Every bird lives in one dynamic mesh rebuilt on the CPU each frame, so the lot costs one draw call.
    /// Flocks move with the run but slower than the kid, so they drift past over 10 to 25 seconds.
    /// </summary>
    public class SkyBirds
    {
        // ---------------------------------------------------------------- bird shape (metres, +z forward)
        // body vertices of one bird; the wings are rebuilt every frame from the root, elbow and tip values below
        static readonly Vector3 Nose = new Vector3(0, 0.01f, 0.2f), BodyL = new Vector3(-0.05f, 0, 0.02f),
            BodyR = new Vector3(0.05f, 0, 0.02f), Rump = new Vector3(0, 0, -0.1f), Keel = new Vector3(0, -0.045f, 0.03f),
            TailL = new Vector3(-0.065f, 0.01f, -0.23f), TailR = new Vector3(0.065f, 0.01f, -0.23f);
        // wing, right side (mirrored for the left): root front/back, elbow front/back, tip, tip back
        const float RootX = 0.03f, ElbowX = 0.2f, TipX = 0.4f;
        const float RootF = 0.075f, RootB = -0.06f, ElbowF = 0.07f, ElbowB = -0.08f, TipZ = -0.05f, TipBackX = 0.34f, TipBackZ = -0.12f;
        const int VertsPerBird = 7 + 2 * 6;
        const int TrisPerBird = 4 + 2 * 4;

        class Bird
        {
            public float phase, flapHz, glideUntil, flapUntil, shade, scale;
            public float seed;            // fixed per bird, varies its path. Don't use phase for that, it runs at the flap rate.
            public Vector3 offset;        // slot in the formation
            public Vector3 pos, prevPos;   // relative to the anchor (see Tick)
            public Vector3 fwd;            // smoothed heading
            public float bank;
            public float flapMix;          // 1 flapping, 0 gliding; eased so the wings never snap between poses
        }

        class Flock
        {
            public bool circling;
            public Vector3 centre;       // loop centre (circling) or current lead position (crossing), relative to the player
            public Vector3 vel;          // crossing velocity relative to the player
            public float radius, angSpeed, angle, height, life, age, drift;
            public bool leaving;         // set near the end of a pass: the flock climbs away and fades instead of vanishing
            public Bird[] birds;
        }

        readonly Flock[] _flocks;
        readonly Mesh _mesh;
        readonly Vector3[] _v;
        readonly Color[] _c;
        readonly System.Random _rng = new System.Random(7);
        static readonly int IdTint = Shader.PropertyToID("_GH_BackdropTint");
        static readonly Color Body = new Color(0.2f, 0.16f, 0.21f, 1f);

        // The flocks hang off a steady anchor, not the kid: it follows the run forward but ignores lane changes,
        // and only eases after the roof height, so jumps and side-steps don't jerk the sky around.
        Vector3 _anchor;
        bool _anchored;
        float _clock;     // own clock fed by the same dt as the motion, so a long frame can't make the birds skip

        public SkyBirds(GameAssets a, Transform parent)
        {
            _flocks = new[] { NewFlock(true, 10), NewFlock(false, 6), NewFlock(false, 5) };
            int birds = 0;
            foreach (var f in _flocks) birds += f.birds.Length;
            _v = new Vector3[birds * VertsPerBird];
            _c = new Color[_v.Length];
            var tri = new int[birds * TrisPerBird * 3];
            int t = 0;
            for (int b = 0; b < birds; b++)
            {
                int o = b * VertsPerBird;
                // body: nose-right-rump-left diamond, keel, tail
                Tri(tri, ref t, o + 0, o + 2, o + 3); Tri(tri, ref t, o + 0, o + 3, o + 1);
                Tri(tri, ref t, o + 0, o + 4, o + 3);
                Tri(tri, ref t, o + 3, o + 6, o + 5);
                for (int s = 0; s < 2; s++)
                {
                    int w = o + 7 + s * 6;   // rootF, rootB, elbowF, elbowB, tip, tipBack
                    Tri(tri, ref t, w + 0, w + 2, w + 3); Tri(tri, ref t, w + 0, w + 3, w + 1);
                    Tri(tri, ref t, w + 2, w + 4, w + 5); Tri(tri, ref t, w + 2, w + 5, w + 3);
                }
            }
            _mesh = new Mesh { name = "SkyBirds" };
            _mesh.MarkDynamic();
            _mesh.vertices = _v;
            _mesh.colors = _c;
            _mesh.triangles = tri;
            var go = new GameObject("SkyBirds");
            go.transform.SetParent(parent, false);
            // identity transform, because Tick writes the vertices straight in world space
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = a.fxSolid;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            // start the flocks part-way through their passes so the sky isn't empty and they don't arrive together
            for (int i = 0; i < _flocks.Length; i++) Respawn(_flocks[i], i == 0 ? 0.35f : i * 0.5f);
        }

        /// <summary>Test log only: world position of one bird in each flock.</summary>
        public Vector3 DebugBird(int flock) => _anchor + _flocks[flock].birds[0].pos;
        public Vector3 DebugAnchor => _anchor;
        public bool DebugShown(int flock) => Presence(_flocks[flock]) > 0.99f;

        static void Tri(int[] t, ref int i, int a, int b, int c) { t[i++] = a; t[i++] = b; t[i++] = c; }

        float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        Flock NewFlock(bool circling, int n)
        {
            var f = new Flock { circling = circling, birds = new Bird[n] };
            for (int i = 0; i < n; i++) f.birds[i] = new Bird();
            return f;
        }

        /// <param name="progress">0 starts the flock just entering view; higher values start it part-way through its pass</param>
        void Respawn(Flock f, float progress)
        {
            f.age = 0f;
            f.leaving = false;
            if (f.circling)
            {
                // a wide loop ahead and to one side, wheeling above the roofs
                float side = _rng.NextDouble() < 0.5 ? -1f : 1f;
                f.centre = new Vector3(side * Rand(4f, 14f), 0f, Rand(50f, 62f) - progress * 18f);
                f.radius = Rand(16f, 22f);
                f.angSpeed = Rand(0.27f, 0.36f) * (_rng.NextDouble() < 0.5 ? -1f : 1f);   // about 6 m/s along the loop
                f.angle = Rand(0f, Mathf.PI * 2f);
                f.height = Rand(11f, 17f);
                f.drift = Rand(1.2f, 1.8f);     // how fast the loop closes in on the runner, m/s
                f.life = 26f;
            }
            else
            {
                // a straight pass across the sky, from one side to the other, slightly climbing or sinking
                float side = _rng.NextDouble() < 0.5 ? -1f : 1f;
                float z = Rand(34f, 52f);
                f.centre = new Vector3(-side * Rand(38f, 46f), Rand(11f, 20f), z);
                f.vel = new Vector3(side * Rand(5.5f, 7.5f), Rand(-0.4f, 0.6f), -Rand(0.5f, 1.5f));
                f.centre += f.vel * (progress * 9f);
                f.life = 15f;
            }
            for (int i = 0; i < f.birds.Length; i++)
            {
                var b = f.birds[i];
                b.phase = Rand(0f, 10f);
                b.seed = Rand(0f, 6.28f);
                b.flapHz = Rand(4.6f, 6.2f);
                b.flapUntil = Rand(0.5f, 2.5f);
                b.glideUntil = 0f;
                b.shade = Rand(0.8f, 1.15f);
                b.scale = Rand(3.0f, 3.7f);     // drawn well over life size so they still read at this distance
                b.bank = 0f;
                b.flapMix = 1f;
                if (f.circling)
                    b.offset = new Vector3(Rand(-1.2f, 1.2f), Rand(-0.8f, 0.8f), -i * 0.085f - Rand(0f, 0.03f));   // x: across the loop, y: height, z: trailing angle (rad)
                else
                {
                    // loose V behind the leader
                    int k = (i + 1) / 2;
                    float s = (i % 2 == 0) ? 1f : -1f;
                    b.offset = new Vector3(s * k * 1.5f + Rand(-0.4f, 0.4f), Rand(-0.6f, 0.6f) - k * 0.3f, -k * 1.8f + Rand(-0.5f, 0.5f));
                }
                b.pos = b.prevPos = FlockPos(f, b, _clock);
                b.fwd = InitialHeading(f, b);
            }
        }

        Vector3 InitialHeading(Flock f, Bird b)
        {
            if (!f.circling) return new Vector3(f.vel.x, 0, f.vel.z).normalized;
            // tangent of the loop at this bird
            float a = f.angle + b.offset.z, dir = Mathf.Sign(f.angSpeed);
            return new Vector3(-Mathf.Sin(a) * dir, 0f, Mathf.Cos(a) * 0.75f * dir).normalized;
        }

        /// <summary>0 to 1: grows in over the first second of a pass and out over the last 1.5 s, so a flock never pops.</summary>
        static float Presence(Flock f) => Mathf.Clamp01(f.age) * Mathf.Clamp01((f.life - f.age) / 1.5f);

        Vector3 FlockPos(Flock f, Bird b, float time)
        {
            if (f.circling)
            {
                // the whole stream shares one loop; each bird wanders a little within it on a 6-10 s cycle
                float a = f.angle + b.offset.z;
                float r = f.radius + b.offset.x + Mathf.Sin(time * 0.7f + b.seed) * 0.5f;
                float y = f.height + b.offset.y + Mathf.Sin(a * 2f) * 1.5f + Mathf.Sin(time * 0.9f + b.seed) * 0.3f;
                return f.centre + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r * 0.75f);
            }
            var dir = new Vector3(f.vel.x, 0, f.vel.z).normalized;
            var right = new Vector3(dir.z, 0, -dir.x);
            return f.centre + right * b.offset.x + Vector3.up * (b.offset.y + Mathf.Sin(time * 1.1f + b.seed) * 0.3f) + dir * b.offset.z;
        }

        /// <param name="player">the kid's position (world)</param>
        /// <param name="runSpeed">current forward speed, m/s (0 on the title screen)</param>
        public void Tick(Vector3 player, Vector3 camera, float runSpeed, float dt)
        {
            _clock += dt;
            float time = _clock;
            // steady anchor: z with the run (also follows the track's origin shifts), x fixed, y eased after the roofs
            if (!_anchored || Mathf.Abs(player.z - _anchor.z) > 30f || Mathf.Abs(player.y - _anchor.y) > 20f)
            {
                _anchor = new Vector3(0f, player.y, player.z);
                _anchored = true;
            }
            _anchor.z = player.z;
            _anchor.y = Mathf.Lerp(_anchor.y, player.y, 1f - Mathf.Exp(-0.4f * dt));
            int vi = 0;
            Color tint = Shader.GetGlobalColor(IdTint);
            if (tint.maxColorComponent < 0.01f) tint = Color.white;
            var baseCol = Color.Lerp(Body, Body * tint, 0.6f);

            foreach (var f in _flocks)
            {
                f.age += dt;
                if (f.circling)
                {
                    f.angle += f.angSpeed * dt;
                    // the loop moves with the run but a bit slower than the kid, so it slowly comes closer
                    f.centre.z -= f.drift * dt * (runSpeed > 0.1f ? 1f : 0.25f);
                    // too close: wind the pass down (climb away and fade) rather than vanish
                    if (f.centre.z < 34f && f.life - f.age > 1.5f) f.life = f.age + 1.5f;
                    if (f.age >= f.life) Respawn(f, 0f);
                    else if (f.life - f.age < 1.5f) f.height += 4f * dt;
                }
                else
                {
                    f.centre += f.vel * dt;
                    if (Mathf.Abs(f.centre.x) > 46f && f.life - f.age > 1.5f && Mathf.Sign(f.centre.x) == Mathf.Sign(f.vel.x)) f.life = f.age + 1.5f;
                    if (f.age >= f.life) Respawn(f, 0f);
                }
                float presence = Presence(f);

                for (int i = 0; i < f.birds.Length; i++)
                {
                    var b = f.birds[i];
                    b.prevPos = b.pos;
                    b.pos = FlockPos(f, b, time);
                    // heading follows its motion against the skyline, plus a little of the run's forward speed,
                    // eased so frame-time noise and the gentle wander don't make it twitch
                    Vector3 v = (b.pos - b.prevPos) / Mathf.Max(dt, 1e-4f) + Vector3.forward * runSpeed * 0.15f;
                    if (v.sqrMagnitude > 0.01f && dt > 0f)
                        b.fwd = Vector3.Slerp(b.fwd, v.normalized, 1f - Mathf.Exp(-5f * dt));
                    if (b.fwd.sqrMagnitude < 0.5f) b.fwd = Vector3.forward;
                    var fwd = b.fwd.normalized;
                    // circling birds bank a steady 22 degrees into the loop; crossing birds fly level
                    float turn = f.circling ? Mathf.Sign(f.angSpeed) * 22f : 0f;   // positive rolls the right wing up, i.e. a left turn
                    b.bank = Mathf.Lerp(b.bank, turn, 1f - Mathf.Exp(-3f * dt));

                    // bursts of flapping between short glides with the wings held slightly up; the two poses
                    // cross-fade over about a quarter of a second
                    b.phase += b.flapHz * Mathf.PI * 2f * dt;
                    bool gliding = time < b.glideUntil;
                    if (!gliding && time > b.flapUntil)
                    {
                        b.glideUntil = time + Rand(0.6f, 1.4f);
                        b.flapUntil = b.glideUntil + Rand(1.0f, 2.6f);
                    }
                    b.flapMix = Mathf.MoveTowards(b.flapMix, gliding ? 0f : 1f, dt * 4f);
                    float m = b.flapMix * b.flapMix * (3f - 2f * b.flapMix);
                    float flap = Mathf.Lerp(0.16f, 0.1f + Mathf.Sin(b.phase) * 0.8f, m);
                    float tipFlap = Mathf.Lerp(-0.08f, Mathf.Sin(b.phase - 0.75f) * 0.5f, m);
                    var rot = Quaternion.AngleAxis(b.bank, fwd) * Quaternion.LookRotation(fwd, Vector3.up);
                    Vector3 wp = _anchor + b.pos;
                    float s = b.scale * presence;
                    float haze = Mathf.Clamp01((Vector3.Distance(wp, camera) - 60f) / 140f) * 0.25f;
                    var col = baseCol * b.shade; col.a = 1f - haze;

                    int o = vi;
                    _v[vi++] = wp + rot * (Nose * s);
                    _v[vi++] = wp + rot * (BodyL * s);
                    _v[vi++] = wp + rot * (BodyR * s);
                    _v[vi++] = wp + rot * (Rump * s);
                    _v[vi++] = wp + rot * (Keel * s);
                    _v[vi++] = wp + rot * (TailL * s);
                    _v[vi++] = wp + rot * (TailR * s);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // two-joint wing: the inner half lifts by flap at the root, the outer half by flap + tipFlap
                        float c1 = Mathf.Cos(flap), s1 = Mathf.Sin(flap);
                        float c2 = Mathf.Cos(flap + tipFlap), s2 = Mathf.Sin(flap + tipFlap);
                        float ex = RootX + (ElbowX - RootX) * c1, ey = (ElbowX - RootX) * s1;
                        Vector3 W(float x, float y, float z) => wp + rot * (new Vector3(side * x, y, z) * s);
                        _v[vi++] = W(RootX, 0, RootF);
                        _v[vi++] = W(RootX, 0, RootB);
                        _v[vi++] = W(ex, ey, ElbowF);
                        _v[vi++] = W(ex, ey, ElbowB);
                        _v[vi++] = W(ex + (TipX - ElbowX) * c2, ey + (TipX - ElbowX) * s2, TipZ);
                        _v[vi++] = W(ex + (TipBackX - ElbowX) * c2, ey + (TipBackX - ElbowX) * s2, TipBackZ);
                    }
                    for (int k = o; k < vi; k++) _c[k] = col;
                    // wings a shade lighter and warmer than the body, as if catching the low sun
                    for (int k = o + 7; k < vi; k++) _c[k] = new Color(col.r * 1.12f, col.g * 1.08f, col.b * 1.05f, col.a);
                }
            }
            _mesh.vertices = _v;
            _mesh.colors = _c;
            _mesh.bounds = new Bounds(camera, Vector3.one * 600f);
        }
    }
}
