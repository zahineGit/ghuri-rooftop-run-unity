using UnityEngine;

namespace Ghuri
{
    public enum Sfx { Jump, Land, Step, Slide, Token, NearMiss, Crash, Click, KiteWind, Pigeons, Lane }

    /// <summary>
    /// A small pool of SFX voices, a music loop and a wind and city ambience bed. Browsers block audio until
    /// the first user gesture, so nothing plays until Unlock() is called on the first input. Unity's Web
    /// build has no audio filters, which is why pause and game over just duck the music volume.
    /// </summary>
    public class AudioService
    {
        readonly AudioSource[] _voices = new AudioSource[10];
        int _next;
        readonly AudioSource _music, _wind;
        readonly AudioClip[] _clips;
        bool _unlocked;
        bool _muted;
        float _musicTarget = 0.55f, _windTarget = 0.15f;

        public bool Muted => _muted;

        public AudioService(Transform parent, bool muted)
        {
            var go = new GameObject("Audio");
            go.transform.SetParent(parent, false);
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i] = go.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
                _voices[i].spatialBlend = 0f;
            }
            _music = go.AddComponent<AudioSource>();
            _music.loop = true; _music.playOnAwake = false; _music.volume = 0f;
            _wind = go.AddComponent<AudioSource>();
            _wind.loop = true; _wind.playOnAwake = false; _wind.volume = 0f;

            _clips = new AudioClip[11];
            _clips[(int)Sfx.Jump] = SynthClips.Jump();
            _clips[(int)Sfx.Land] = SynthClips.Land();
            _clips[(int)Sfx.Step] = SynthClips.Step();
            _clips[(int)Sfx.Slide] = SynthClips.Swish(0.35f, 0.5f, 0.1f, "slide");
            _clips[(int)Sfx.Token] = SynthClips.Token();
            _clips[(int)Sfx.NearMiss] = SynthClips.Swish(0.4f, 0.05f, 0.6f, "whoosh");
            _clips[(int)Sfx.Crash] = SynthClips.Crash();
            _clips[(int)Sfx.Click] = SynthClips.Click();
            _clips[(int)Sfx.KiteWind] = SynthClips.KiteWind();
            _clips[(int)Sfx.Pigeons] = SynthClips.Flutter();
            _clips[(int)Sfx.Lane] = SynthClips.Swish(0.12f, 0.4f, 0.2f, "lane");
            _music.clip = SynthClips.Music();
            _wind.clip = SynthClips.WindLoop();
            _muted = muted;
            AudioListener.volume = muted ? 0f : 1f;
        }

        public void Unlock()
        {
            if (_unlocked) return;
            _unlocked = true;
            _music.Play();
            _wind.Play();
        }

        public void SetMuted(bool m)
        {
            _muted = m;
            AudioListener.volume = m ? 0f : 1f;
        }

        public void Play(Sfx s, float volume = 1f, float pitch = 1f)
        {
            if (!_unlocked || _muted) return;
            // round-robin voices; a reused voice repitches whatever it's still playing, but the SFX are short enough not to matter
            var v = _voices[_next];
            _next = (_next + 1) % _voices.Length;
            v.pitch = pitch;
            v.PlayOneShot(_clips[(int)s], volume);
        }

        /// <summary>Sets the levels the music and ambience fade towards.</summary>
        /// <param name="musicLevel">Music level, 0 to 1. Ducked on pause and game over.</param>
        /// <param name="windLevel">Ambience level. Rises at night and during Kite Wind.</param>
        public void SetMix(float musicLevel, float windLevel)
        {
            _musicTarget = musicLevel;
            _windTarget = windLevel;
        }

        public void Tick(float dt)
        {
            _music.volume = Mathf.MoveTowards(_music.volume, _musicTarget, dt * 0.8f);
            _wind.volume = Mathf.MoveTowards(_wind.volume, _windTarget, dt * 0.8f);
        }
    }
}
