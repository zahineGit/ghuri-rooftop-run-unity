using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Sky dome, the painted Old Dhaka skyline and the runaway kite, all following the player. The skyline is two
    /// half-arcs travelling with the camera, so it reads as infinitely far away: one from the middle of the view
    /// out to the left, one out to the right. Both stream outward as you run (see GhuriBackdrop.shader).
    /// </summary>
    public class Environment
    {
        const float BackdropRadius = 230f;
        const float BackdropSpanDeg = 130f;
        const float BackdropEyeV = 0.5f;   // the painting's v that sits at eye level
        // The skyline is one continuous painting across both halves (see GhuriBackdrop.shader). It slides as the
        // road turns, tied to the metres run: running round a right-hand bend slides the city left, the way a
        // distant city slides past. TurnPan scales the true turning rate down so the far city drifts calmly
        // (at most about 2 degrees a second at start speed). On top of that the city is offset towards where the
        // road is heading (RoadPan of the road's angle), and the sun hangs right over the far end of the road.
        const float HalfWidth = 0.5f;     // painting widths across one half-arc; matches HALF_W in the shader
        const float TurnPan = 0.55f;
        const float RoadPan = 0.5f;
        float _heading, _lastCamZ;        // painting widths slid so far by turning
        public float TestScrollSpeed;     // capture/test hook: painting widths per second with the camera parked
        bool _haveCamZ;

        // Each district has its own skyline painting. When the kid enters a new district, the part of the old
        // skyline on screen is marked; everything outside it is already the new one, so the new city slides in
        // from whichever edge the road turns towards, and the marked part also closes in from both edges over
        // about 250 m so the change always finishes. A district reached during a change waits its turn.
        const float SwapSoft = 0.035f;            // matches SWAP_SOFT in the shader
        const float SwapClosePerMetre = 0.002f;   // painting widths each edge of the old part closes per metre
        static readonly int IdPaintA = Shader.PropertyToID("_GH_BackdropA");
        static readonly int IdPaintB = Shader.PropertyToID("_GH_BackdropB");
        static readonly int IdSwap = Shader.PropertyToID("_GH_BackdropSwap");
        readonly Texture[] _paintings;
        int _shown, _next = -1, _queued = -1;
        float _oldLo, _oldHi, _pan;

        // Curved world: see GhuriBend.hlsl. The road ahead curves off to one side and slowly swings to the
        // other: one full left-right cycle every ~350 m (about 25 s of running), with a small wobble so it never
        // repeats exactly. The road dips only slightly.
        const float BendDown = -0.0004f;   // about 4 m lower at 100 m ahead
        const float BendSide = 0.0021f;    // about 21 m sideways at 100 m ahead at full curve
        const float BendStart = 4f;        // metres ahead of the camera kept dead straight
        static readonly int IdBend = Shader.PropertyToID("_GH_Bend");
        static readonly int IdBendOrigin = Shader.PropertyToID("_GH_BendOrigin");
        static readonly int IdPan = Shader.PropertyToID("_GH_BackdropPan");
        const float RoadEnd = 120f;        // how far ahead the road visibly runs before the fog takes it
        float _bendRun;
        public float BendScale = 1f;       // 0 turns the curve off (tests)
        public float Swing { get; private set; }   // -1..1, which way and how hard the road curves now

        readonly Transform _sky;
        readonly Transform _backdropL, _backdropR;
        readonly float _backdropH;
        readonly Transform _kite;
        readonly LineRenderer _string;
        readonly Vector3[] _stringPts = new Vector3[12];

        public Vector3 KitePosition => _kite.position;

        public Environment(Models m, GameAssets a, Transform parent)
        {
            _sky = PoolFactory.MeshObject("Sky", m.SkyDome, a.sky, parent);
            _sky.localScale = Vector3.one * 400f;

            float aspect = 1493f / 640f;
            var tex = a.backdropMat != null ? a.backdropMat.mainTexture : null;
            _paintings = a.backdrops != null && a.backdrops.Length > 0 ? a.backdrops : new[] { tex };
            if (tex != null) aspect = tex.width / (float)tex.height;
            _backdropH = BackdropRadius * BackdropSpanDeg * Mathf.Deg2Rad / aspect;
            // two halves, the same painting material with the side flipped
            var matL = new Material(a.backdropMat) { name = "BackdropLeft" };
            matL.SetFloat("_Side", -1f);
            var matR = new Material(a.backdropMat) { name = "BackdropRight" };
            matR.SetFloat("_Side", 1f);
            _backdropL = PoolFactory.MeshObject("SkylineLeft", BuildHalfArc(BackdropRadius, BackdropSpanDeg * 0.5f, _backdropH, 16, -1f), matL, parent);
            _backdropR = PoolFactory.MeshObject("SkylineRight", BuildHalfArc(BackdropRadius, BackdropSpanDeg * 0.5f, _backdropH, 16, 1f), matR, parent);

            _kite = PoolFactory.MeshObject("RunawayKite", m.RunawayKite, a.worldEmissive, parent);

            var go = new GameObject("KiteString");
            go.transform.SetParent(parent, false);
            _string = go.AddComponent<LineRenderer>();
            _string.sharedMaterial = a.fxSolid;
            _string.positionCount = _stringPts.Length;
            _string.widthMultiplier = 0.03f;
            _string.startColor = new Color(1f, 1f, 1f, 0.9f);
            _string.endColor = new Color(1f, 1f, 1f, 0.5f);
            _string.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _string.receiveShadows = false;
            _string.numCapVertices = 0;
            _string.alignment = LineAlignment.View;
        }

        /// <summary>One half of the skyline: from straight ahead (u = 0) round to this side's edge (u = 1).</summary>
        static Mesh BuildHalfArc(float r, float spanDeg, float h, int segs, float side)
        {
            var v = new Vector3[(segs + 1) * 2];
            var uv = new Vector2[v.Length];
            var tri = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float ang = side * u * spanDeg * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(ang) * r, 0, Mathf.Cos(ang) * r);
                v[i * 2] = p;
                v[i * 2 + 1] = p + new Vector3(0, h, 0);
                uv[i * 2] = new Vector2(u, 0);
                uv[i * 2 + 1] = new Vector2(u, 1);
                if (i < segs)
                {
                    int k = i * 6, b = i * 2;
                    tri[k] = b; tri[k + 1] = b + 1; tri[k + 2] = b + 3;
                    tri[k + 3] = b; tri[k + 4] = b + 3; tri[k + 5] = b + 2;
                }
            }
            var m = new Mesh { name = side < 0 ? "BackdropLeft" : "BackdropRight", vertices = v, uv = uv, triangles = tri };
            m.bounds = new Bounds(new Vector3(side * r * 0.5f, h * 0.5f, r * 0.5f), new Vector3(r * 2.5f, h * 2f, r * 2.5f));
            return m;
        }
        /// <param name="pull">0 lets the kite fly free ahead, 1 reels it in to the kid's hand (Kite Wind)</param>
        public void Tick(Vector3 cameraPos, Vector3 player, Vector3 hand, float pull, bool title)
        {
            _sky.position = cameraPos;
            // rides with the camera, with a touch of vertical parallax so jumps still read against the skyline
            var bp = new Vector3(cameraPos.x * 0.97f, cameraPos.y - player.y * 0.35f - BackdropEyeV * _backdropH, cameraPos.z);
            _backdropL.position = bp; _backdropR.position = bp;
            // metres run this frame; the snap back on a new run is ignored
            float dz = cameraPos.z - _lastCamZ;
            float run = _haveCamZ && dz > 0f && dz < 5f ? dz : 0f;
            _lastCamZ = cameraPos.z; _haveCamZ = true;
            // swing the curve; on the title screen it drifts slowly with time instead
            _bendRun += run;
            if (title) _bendRun += Time.deltaTime * 4f;
            float s = 0.85f * Mathf.Sin(_bendRun * 0.018f) + 0.15f * Mathf.Sin(_bendRun * 0.047f + 1.7f);
            float swing = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.75f);   // a little flatter than a sine
            Swing = swing;
            float side = BendSide * swing * BendScale;
            Shader.SetGlobalVector(IdBend, new Vector4(side, BendDown * BendScale, BendStart, 0f));
            Shader.SetGlobalVector(IdBendOrigin, cameraPos);
            // Slide the skyline. The road bends by 2 x side radians per metre; one painting width is 130 degrees.
            _heading += 2f * side * run * Mathf.Rad2Deg / 130f * TurnPan;
            _heading += TestScrollSpeed * Time.deltaTime;
            float roadDeg = Mathf.Atan(side * RoadEnd) * Mathf.Rad2Deg;
            _pan = _heading - RoadPan * roadDeg / 130f;
            Shader.SetGlobalVector(IdPan, new Vector4(_pan, roadDeg / 65f, 0f, 0f));

            // district change: close the old part in from both edges, and finish once none of it is on screen
            if (_next >= 0)
            {
                _oldLo += run * SwapClosePerMetre;
                _oldHi -= run * SwapClosePerMetre;
                float lo = 0.5f - HalfWidth + _pan, hi = 0.5f + HalfWidth + _pan;
                if (_oldHi - _oldLo <= 0f || _oldHi < lo - SwapSoft || _oldLo > hi + SwapSoft)
                {
                    _shown = _next; _next = -1;
                    if (_queued >= 0 && _queued != _shown) StartDistrict(_queued);
                    _queued = -1;
                }
            }
            Shader.SetGlobalTexture(IdPaintA, _paintings[_shown]);
            Shader.SetGlobalTexture(IdPaintB, _paintings[_next >= 0 ? _next : _shown]);
            Shader.SetGlobalVector(IdSwap, new Vector4(_oldLo, _oldHi, _next >= 0 ? 1f : 0f, 0f));

            float t = Time.time;
            Vector3 kitePos;
            if (title)
                // title screen: keep the kite in the clear sky between the subtitle bar and TAP TO RUN.
                // On wide screens the title column is narrow, so the kite moves out to its right.
            {
                float wide = Mathf.InverseLerp(0.95f, 1.25f, Screen.width / (float)Mathf.Max(1, Screen.height));
                kitePos = player + new Vector3(Mathf.Lerp(-1.5f, 5.6f, wide) + Mathf.Sin(t * 0.6f) * Mathf.Lerp(1.2f, 0.6f, wide),
                    Mathf.Lerp(5.1f, 6.2f, wide) + Mathf.Sin(t * 0.9f) * 0.45f, 9f);
            }
            else
                kitePos = player + new Vector3(Mathf.Sin(t * 0.45f) * 3.2f, Mathf.Lerp(9.5f, 6.5f, pull) + Mathf.Sin(t * 1.1f) * 0.8f, Mathf.Lerp(30f, 12f, pull));
            _kite.position = Vector3.Lerp(_kite.position, kitePos, title ? 1f : 0.08f);
            _kite.rotation = Quaternion.Euler(-12f + Mathf.Sin(t * 1.7f) * 6f, Mathf.Sin(t * 0.8f) * 10f, Mathf.Sin(t * 1.3f) * 14f);

            // string runs from the kite to the kid's hand, or trails loose when nobody is holding it
            var start = _kite.position + _kite.rotation * new Vector3(0, -0.6f, 0);
            Vector3 end = Vector3.Lerp(start + new Vector3(0.5f, -6f, -4f), hand, Mathf.Max(pull, title ? 1f : 0f));
            for (int i = 0; i < _stringPts.Length; i++)
            {
                float u = i / (float)(_stringPts.Length - 1);
                var p = Vector3.Lerp(start, end, u);
                p.y -= Mathf.Sin(u * Mathf.PI) * (1.2f - pull * 0.8f);
                p.x += Mathf.Sin(u * 6f + t * 3f) * 0.15f * (1f - pull);
                _stringPts[i] = p;
            }
            _string.SetPositions(_stringPts);
        }

        /// <summary>Called with the district under the kid; starts a crossfade when it differs from the one shown.</summary>
        public void SetDistrict(int d)
        {
            if (d < 0 || d >= _paintings.Length || _paintings[d] == null) return;
            if (_next < 0) { if (d != _shown) StartDistrict(d); }
            else if (d != _next) _queued = d;
        }

        void StartDistrict(int d)
        {
            _next = d;
            _oldLo = 0.5f - HalfWidth + _pan; _oldHi = 0.5f + HalfWidth + _pan;
            Debug.Log($"[GHURI] skyline {_shown} -> {d} at pan {_pan:0.000}");
        }

        /// <summary>New run: back to the first district's skyline.</summary>
        public void ResetSkyline()
        {
            _shown = 0; _next = -1; _queued = -1;
        }

        public void Shift(float dz)
        {
            _kite.position -= new Vector3(0, 0, dz);
            _lastCamZ -= dz;
        }

        public void SnapKite(Vector3 player)
        {
            _kite.position = player + new Vector3(-1.5f, 7f, 9f);
        }
    }
}
