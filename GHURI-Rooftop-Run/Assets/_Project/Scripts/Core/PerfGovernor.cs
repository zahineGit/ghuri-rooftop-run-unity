using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ghuri
{
    /// <summary>
    /// Keeps the frame rate up on any device: measures real frame time and lowers the URP render scale
    /// when the device can't hold ~58 FPS, raising it again when there is headroom.
    /// The Quality toggle sets the start and the ceiling: High = full resolution, 2x MSAA, shadows, glow;
    /// Low = 80% resolution, no MSAA, shadows or glow; Auto (default) = medium: 85% resolution, no MSAA, glow,
    /// shadows on desktop only, and it climbs to full resolution when the device has headroom.
    /// </summary>
    public class PerfGovernor
    {
        const float MinScale = 0.55f;
        readonly UniversalRenderPipelineAsset _urp;
        float _maxScale = 1f;
        float _scale = 1f;
        float _acc;
        int _frames;
        float _goodTime;
        int _slowFrames;
        int _badWindows;
        public int Fps { get; private set; } = 60;
        public PostFx Fx;

        public PerfGovernor()
        {
            _urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        }

        /// <param name="mode">0 Low, 1 High, 2 Auto</param>
        public void SetQuality(int mode, bool mobile)
        {
            bool high = mode == 1, low = mode == 0;
            _maxScale = low ? 0.8f : 1f;
            _scale = high ? 1f : low ? 0.8f : 0.85f;
            if (_urp != null)
            {
                _urp.msaaSampleCount = high ? 2 : 1;
                _urp.renderScale = _scale;
            }
            Fx?.SetShadows(high || (mode == 2 && !mobile));
            Fx?.SetPost(!low);
        }

        public void Tick(float unscaledDt, bool measuring)
        {
            _acc += unscaledDt;
            _frames++;
            if (unscaledDt > 0.0185f) _slowFrames++;
            if (_acc < 0.5f) return;
            Fps = Mathf.RoundToInt(_frames / _acc);
            float avgMs = _acc / _frames * 1000f;
            // a window only counts as slow when most of its frames were slow: one hitch (loading,
            // a GC, a screenshot) must never cost the player shadows or resolution
            bool slow = _slowFrames > _frames * 0.6f;
            _acc = 0; _frames = 0; _slowFrames = 0;
            if (!measuring || _urp == null) return;
            _badWindows = slow ? _badWindows + 1 : 0;

            if (_badWindows >= 2)
            {
                _badWindows = 0;
                _goodTime = 0;
                // on a struggling device: MSAA goes first, then shadows, then resolution
                if (_urp.msaaSampleCount > 1) _urp.msaaSampleCount = 1;
                else if (Fx != null && Fx.Shadows) Fx.SetShadows(false);
                else if (_scale > MinScale)
                {
                    _scale = Mathf.Max(MinScale, _scale - 0.1f);
                    _urp.renderScale = _scale;
                }
            }
            else if (avgMs < 16.9f)
            {
                _goodTime += 0.5f;
                if (_goodTime >= 4f && _scale < _maxScale)
                {
                    _scale = Mathf.Min(_maxScale, _scale + 0.05f);
                    _urp.renderScale = _scale;
                    _goodTime = 0;
                }
            }
            else _goodTime = 0;
        }
    }
}
