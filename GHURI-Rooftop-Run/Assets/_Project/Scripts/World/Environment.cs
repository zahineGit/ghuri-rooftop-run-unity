using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Sky dome, the painted Old Dhaka skyline and the runaway kite, all following the player. The skyline is a
    /// cylinder arc that travels with the camera, so it reads as infinitely far away.
    /// </summary>
    public class Environment
    {
        const float BackdropRadius = 230f;
        const float BackdropSpanDeg = 130f;
        const float BackdropEyeV = 0.5f;   // the painting's v that sits at eye level
        // How far the side strips slide per metre run, in painting widths. Works out to about 1.8 deg/s at
        // start speed and 4.5 at top speed, roughly the parallax of a city 200 m away.
        const float BackdropScrollPerMetre = 0.0015f;
        static readonly int IdScroll = Shader.PropertyToID("_GH_BackdropScroll");
        float _scroll, _lastCamZ;
        public float TestScrollSpeed;   // capture/test hook: painting widths per second with the camera parked
        bool _haveCamZ;

        // Each district has its own skyline painting. The landmark in its centre slowly grows as you run towards
        // it, and on a district change the next painting fades in through the haze at normal size.
        const float GrowPerMetre = 0.0009f;   // roughly +25% over a 280 m district
        const float MaxGrow = 1.4f;
        const float SwapSeconds = 2.4f;
        static readonly int IdPaintA = Shader.PropertyToID("_GH_BackdropA");
        static readonly int IdPaintB = Shader.PropertyToID("_GH_BackdropB");
        static readonly int IdSwap = Shader.PropertyToID("_GH_BackdropSwap");
        readonly Texture[] _paintings;
        int _shown, _next = -1;
        float _swap, _growA = 1f, _growB = 1f;
        public float TestGrowSpeed;     // capture/test hook: growth per second with the camera parked

        readonly Transform _sky;
        readonly Transform _backdrop;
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
            _backdrop = PoolFactory.MeshObject("SkylineBackdrop", BuildArc(BackdropRadius, BackdropSpanDeg, _backdropH, 32), a.backdropMat, parent);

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

        static Mesh BuildArc(float r, float spanDeg, float h, int segs)
        {
            var v = new Vector3[(segs + 1) * 2];
            var uv = new Vector2[v.Length];
            var tri = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float ang = (u - 0.5f) * spanDeg * Mathf.Deg2Rad;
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
            var m = new Mesh { name = "BackdropArc", vertices = v, uv = uv, triangles = tri };
            m.bounds = new Bounds(new Vector3(0, h * 0.5f, r * 0.5f), new Vector3(r * 2.5f, h * 2f, r * 2.5f));
            return m;
        }

        /// <param name="pull">0 lets the kite fly free ahead, 1 reels it in to the kid's hand (Kite Wind)</param>
        public void Tick(Vector3 cameraPos, Vector3 player, Vector3 hand, float pull, bool title)
        {
            _sky.position = cameraPos;
            // rides with the camera, with a touch of vertical parallax so jumps still read against the skyline
            _backdrop.position = new Vector3(cameraPos.x * 0.97f, cameraPos.y - player.y * 0.35f - BackdropEyeV * _backdropH, cameraPos.z);
            // side strips slide outward with forward camera travel; the snap back on a new run is ignored
            float dz = cameraPos.z - _lastCamZ;
            if (_haveCamZ && dz > 0f && dz < 5f) _scroll += dz * BackdropScrollPerMetre;
            _scroll += TestScrollSpeed * Time.deltaTime;
            float run = _haveCamZ && dz > 0f && dz < 5f ? dz : 0f;
            _lastCamZ = cameraPos.z; _haveCamZ = true;
            Shader.SetGlobalFloat(IdScroll, _scroll);

            // grow the landmark ahead and advance any crossfade to the next district's skyline
            float grow = run * GrowPerMetre + TestGrowSpeed * Time.deltaTime;
            _growA = Mathf.Min(MaxGrow, _growA + grow);
            if (_next >= 0)
            {
                _growB = Mathf.Min(MaxGrow, _growB + grow);
                _swap += Time.deltaTime / SwapSeconds;
                if (_swap >= 1f) { _shown = _next; _growA = _growB; _next = -1; _swap = 0f; }
            }
            Shader.SetGlobalTexture(IdPaintA, _paintings[_shown]);
            Shader.SetGlobalTexture(IdPaintB, _paintings[_next >= 0 ? _next : _shown]);
            float f = Mathf.SmoothStep(0f, 1f, _swap);
            Shader.SetGlobalVector(IdSwap, new Vector4(_next >= 0 ? f : 0f, _growA, _growB, 0f));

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
            if (_next < 0 && d != _shown) { _next = d; _swap = 0f; _growB = 1f; Debug.Log($"[GHURI] skyline {_shown} -> {d} (grown {_growA:0.00})"); }
        }

        /// <summary>New run: snap back to the first district's skyline at normal size, without a fade.</summary>
        public void ResetSkyline()
        {
            _shown = 0; _next = -1; _swap = 0f; _growA = _growB = 1f;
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
