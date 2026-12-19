using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Game-feel effects such as dust, kite pickups, confetti, crash debris, speed lines, the Kite Wind
    /// ribbons and the blob shadow. A few shared particle systems are fed through Emit() by hand, so
    /// nothing gets allocated during a run.
    /// </summary>
    public class FxService
    {
        readonly ParticleSystem _dust, _sparkle, _confetti, _debris, _speed;
        readonly ParticleSystem _wisps;
        readonly TrailRenderer[] _trails = new TrailRenderer[3];
        readonly ParticleSystem _aura;
        readonly Transform _kidBody;
        float _windT, _windOn;
        readonly Transform _blob;
        readonly Transform _cam;
        ParticleSystem.EmitParams _ep;

        public FxService(Models m, GameAssets a, Transform parent, Transform cam, Transform kidBody)
        {
            _cam = cam;
            _dust = MakeSystem("Dust", parent, a.fxSoft, 64, 0.6f);
            _sparkle = MakeSystem("Sparkle", parent, a.fxGlow != null ? a.fxGlow : a.fxSoft, 96, 0.45f);
            // pickup sparks are short bright streaks, not soft blobs
            var spr = _sparkle.GetComponent<ParticleSystemRenderer>();
            spr.renderMode = ParticleSystemRenderMode.Stretch;
            spr.velocityScale = 0.045f;
            spr.lengthScale = 1f;
            _debris = MakeSystem("Debris", parent, a.fxSolid, 48, 1.2f, 1.6f);
            _speed = MakeSystem("SpeedLines", parent, a.fxSolid, 96, 0.35f);
            var sr = _speed.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Stretch;
            sr.velocityScale = 0.06f;
            sr.lengthScale = 2f;

            _confetti = MakeSystem("KiteConfetti", parent, a.worldEmissive, 80, 2.2f, 0.35f);
            var cr = _confetti.GetComponent<ParticleSystemRenderer>();
            cr.renderMode = ParticleSystemRenderMode.Mesh;
            cr.mesh = m.Tokens[0];
            var main = _confetti.main;
            main.startRotation3D = true;
            var rot = _confetti.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rot.y = new ParticleSystem.MinMaxCurve(-8f, 8f);
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

            _blob = PoolFactory.MeshObject("BlobShadow", m.Blob, a.fxSoft, parent);

            // Kite Wind look: glowing ribbons spiralling round the kid, wind wisps and kite-coloured sparks
            var glow = a.fxGlow != null ? a.fxGlow : a.fxSoft;
            var ribbon = a.fxRibbon != null ? a.fxRibbon : a.fxSolid;
            _wisps = MakeSystem("KiteWindWisps", parent, glow, 160, 0.5f);
            var wr = _wisps.GetComponent<ParticleSystemRenderer>();
            wr.renderMode = ParticleSystemRenderMode.Stretch;
            wr.velocityScale = 0.035f;
            wr.lengthScale = 1.2f;
            _kidBody = kidBody;
            _aura = MakeSystem("KiteWindAura", parent, glow, 24, 0.2f);
            for (int i = 0; i < _trails.Length; i++)
            {
                var tgo = new GameObject("KiteWindRibbon" + i);
                tgo.transform.SetParent(kidBody, false);
                var t = tgo.AddComponent<TrailRenderer>();
                t.sharedMaterial = ribbon;
                t.time = 0.26f;
                t.minVertexDistance = 0.12f;
                t.textureMode = LineTextureMode.Stretch;
                t.alignment = LineAlignment.View;
                t.widthCurve = new AnimationCurve(new Keyframe(0, 0.08f), new Keyframe(0.15f, 0.3f), new Keyframe(1, 0f));
                var g = new Gradient();
                var head = i == 0 ? new Color(0.45f, 0.95f, 1f) : i == 1 ? new Color(1f, 0.45f, 0.8f) : new Color(1f, 0.85f, 0.3f);
                g.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(head, 0.25f), new GradientColorKey(new Color(1f, 0.8f, 0.4f), 1) },
                    new[] { new GradientAlphaKey(0.4f, 0), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1) });
                t.colorGradient = g;
                t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                t.receiveShadows = false;
                t.emitting = false;
                _trails[i] = t;
            }
        }
        static ParticleSystem MakeSystem(string name, Transform parent, Material mat, int max, float life, float gravity = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = max;
            main.startLifetime = life;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1f, 0), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1) });
            col.color = grad;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1, 0.8f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = 0;
            ps.Play();
            return ps;
        }

        void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, Color c, float size, float life)
        {
            _ep.position = pos;
            _ep.velocity = vel;
            _ep.startColor = c;
            _ep.startSize = size;
            _ep.startLifetime = life;
            _ep.applyShapeToPosition = false;
            ps.Emit(_ep, 1);
        }

        public void Dust(Vector3 feet, int count, float spread)
        {
            // low, thin puffs kicked back along the ground; big bright ones read as blurry blobs on screen
            var c = new Color(0.86f, 0.74f, 0.64f, 0.28f);
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                var v = new Vector3(Mathf.Cos(a) * spread, 0.25f + Random.value * 0.35f, Mathf.Sin(a) * spread - 1.5f);
                Emit(_dust, feet + new Vector3(0, 0.06f, 0), v, c, 0.18f + Random.value * 0.18f, 0.35f + Random.value * 0.2f);
            }
        }

        public void TokenPop(Vector3 pos, int chain)
        {
            var c = Palette.Kites[chain % Palette.Kites.Length];
            // a quick small flash, then a burst of kite-coloured streaks thrown outward and up
            Emit(_sparkle, pos, Vector3.zero, new Color(1f, 0.97f, 0.9f, 0.8f), 0.45f, 0.1f);
            for (int i = 0; i < 9; i++)
            {
                var v = Random.onUnitSphere * 5.5f + Vector3.up * 1.5f;
                Emit(_sparkle, pos, v, i % 3 == 0 ? new Color(1f, 0.95f, 0.75f, 1f) : c, 0.07f, 0.28f + Random.value * 0.12f);
            }
        }

        public void NearMiss(Vector3 pos)
        {
            var c = new Color(1f, 1f, 1f, 0.8f);
            for (int i = 0; i < 6; i++)
                Emit(_speed, pos + Random.insideUnitSphere * 0.6f, new Vector3(0, 0, -25f), c, 0.06f, 0.22f);
        }

        public void Crash(Vector3 pos)
        {
            for (int i = 0; i < 14; i++)
            {
                var v = new Vector3(Random.Range(-3f, 3f), Random.Range(2f, 6f), Random.Range(-4f, 1f));
                var c = Color.Lerp(Palette.Brick, Palette.Concrete, Random.value);
                Emit(_debris, pos + Vector3.up * 0.8f, v, c, 0.12f + Random.value * 0.1f, 1.0f);
            }
            Dust(pos, 10, 2.2f);
        }

        public void Confetti(Vector3 pos)
        {
            for (int i = 0; i < 40; i++)
            {
                var v = new Vector3(Random.Range(-4f, 4f), Random.Range(5f, 9f), Random.Range(-1f, 3f));
                _ep.rotation3D = new Vector3(Random.value * 360f, Random.value * 360f, Random.value * 360f);
                Emit(_confetti, pos + Random.insideUnitSphere, v, Color.white, 0.6f, 2.2f);
            }
            _ep.rotation3D = Vector3.zero;
        }

        public void PigeonFeathers(Vector3 pos)
        {
            var c = new Color(0.85f, 0.85f, 0.9f, 0.9f);
            for (int i = 0; i < 5; i++)
                Emit(_dust, pos + Random.insideUnitSphere * 0.4f, new Vector3(Random.Range(-1f, 1f), Random.Range(0.5f, 1.5f), Random.Range(-1f, 1f)), c, 0.12f, 0.9f);
        }

        /// <summary>Per-frame effects that follow the player: blob shadow, speed lines and Kite Wind.</summary>
        public void Tick(Vector3 player, float groundY, float speed, float maxSpeed, bool kiteWind, bool sliding, float dt)
        {
            bool hasGround = !float.IsNegativeInfinity(groundY);
            _blob.gameObject.SetActive(hasGround);
            if (hasGround)
            {
                float h = Mathf.Max(0f, player.y - groundY);
                float s = Mathf.Lerp(1.0f, 0.45f, h / 4f);
                _blob.position = new Vector3(player.x, groundY + 0.02f, player.z);
                _blob.localScale = new Vector3(s, 1f, s * 1.2f);
            }

            float sf = Mathf.Clamp01((speed - 15f) / Mathf.Max(1f, maxSpeed - 15f));
            if (kiteWind) sf = Mathf.Max(sf, 0.6f);
            int n = Mathf.FloorToInt(sf * 60f * dt + Random.value);
            var c = new Color(1f, 1f, 1f, 0.35f + 0.3f * sf);
            for (int i = 0; i < n; i++)
            {
                var ring = Random.insideUnitCircle.normalized * Random.Range(2.5f, 5f);
                var p = _cam.position + _cam.forward * Random.Range(10f, 22f) + _cam.right * ring.x + _cam.up * ring.y;
                Emit(_speed, p, new Vector3(0, 0, -40f), c, 0.05f, 0.35f);
            }

            KiteWindFx(player, speed, kiteWind, dt);
            if (sliding && Random.value < 0.5f) Dust(new Vector3(player.x, player.y, player.z - 0.3f), 1, 0.6f);
        }

        void KiteWindFx(Vector3 player, float speed, bool on, float dt)
        {
            _windOn = Mathf.MoveTowards(_windOn, on ? 1f : 0f, dt * (on ? 6f : 3f));
            for (int i = 0; i < _trails.Length; i++) _trails[i].emitting = on;
            if (_windOn <= 0f) return;
            _windT += dt;
            // ribbon heads orbit the body, evenly spaced, so it looks like wind wrapping round the kid
            for (int i = 0; i < _trails.Length; i++)
            {
                float a = _windT * 7.5f + i * (Mathf.PI * 2f / _trails.Length);
                float r = 0.5f + 0.06f * Mathf.Sin(_windT * 3f + i);
                _trails[i].transform.localPosition = new Vector3(Mathf.Cos(a) * r, 0.95f + Mathf.Sin(a) * 0.55f, -0.05f + Mathf.Sin(a) * 0.15f);
            }
            // Glow sits just in front of the kid (+z, away from the camera). The body covers its
            // centre, so what's left reads as a halo around the kid.
            float pulse = 0.8f + 0.2f * Mathf.Sin(_windT * 9f);
            Emit(_aura, player + new Vector3(0, 1.0f, 0.6f), new Vector3(0, 0, speed), new Color(0.45f, 0.9f, 1f, 0.4f * _windOn * pulse), 2.6f, 0.06f);
            Emit(_aura, player + new Vector3(0, 0.15f, 0.4f), new Vector3(0, 0, speed), new Color(1f, 0.75f, 0.35f, 0.25f * _windOn), 1.5f, 0.06f);
            int n = Mathf.FloorToInt(_windOn * 150f * dt + Random.value);
            for (int k = 0; k < n; k++)
            {
                float a = Random.value * Mathf.PI * 2f;
                float r = Random.Range(0.45f, 1.1f);
                var p = player + new Vector3(Mathf.Cos(a) * r, 1f + Mathf.Sin(a) * r * 0.9f, Random.Range(-0.2f, 1.6f));
                // slightly slower than the kid, so they slip back past it without flying into the camera
                var v = new Vector3(-Mathf.Sin(a) * 2.5f, Mathf.Cos(a) * 2.5f, speed - 9f);
                Emit(_wisps, p, v, new Color(0.8f, 0.98f, 1f, 0.85f), Random.Range(0.06f, 0.11f), Random.Range(0.25f, 0.4f));
            }
            int sparks = Mathf.FloorToInt(_windOn * 45f * dt + Random.value);
            for (int k = 0; k < sparks; k++)
            {
                var c = Palette.Kites[Random.Range(0, Palette.Kites.Length)]; c.a = 0.9f;
                var p = player + new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.4f, 1.7f), Random.Range(-0.4f, 0.3f));
                Emit(_wisps, p, new Vector3(Random.Range(-1f, 1f), Random.Range(0.3f, 1.4f), speed - 3.5f), c, Random.Range(0.05f, 0.09f), 0.45f);
            }
        }

        /// <summary>Ring of wind and kite-coloured sparks that bursts out when Kite Wind kicks in.</summary>
        public void KiteWindBurst(Vector3 player, float speed)
        {
            var center = player + Vector3.up * 1f;
            for (int i = 0; i < 36; i++)
            {
                float a = i / 36f * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var c = i % 2 == 0 ? new Color(0.8f, 0.98f, 1f, 1f) : Palette.Kites[i / 2 % Palette.Kites.Length];
                Emit(_wisps, center + dir * 0.3f, dir * 7f + new Vector3(0, 0, speed), c, 0.12f, 0.45f);
            }
            Emit(_aura, center, new Vector3(0, 0, speed), new Color(0.6f, 0.95f, 1f, 0.6f), 4.5f, 0.25f);
        }

        // trails would draw a streak across the old origin, so drop them on a world shift
        public void Shift(float dz)
        {
            for (int i = 0; i < _trails.Length; i++) _trails[i].Clear();
        }

        public void ClearAll()
        {
            _dust.Clear(); _sparkle.Clear(); _confetti.Clear(); _debris.Clear(); _speed.Clear();
            _wisps.Clear(); _aura.Clear();
            for (int i = 0; i < _trails.Length; i++) { _trails[i].Clear(); _trails[i].emitting = false; }
            _windOn = 0f;
        }
    }
}
