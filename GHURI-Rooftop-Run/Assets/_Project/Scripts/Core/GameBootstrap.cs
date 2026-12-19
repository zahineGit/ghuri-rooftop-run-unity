using UnityEngine;

namespace Ghuri
{
    public enum GameState { Boot, Title, Run, Pause, Crashing, GameOver }

    /// <summary>
    /// The one MonoBehaviour in the scene. It builds every system in Awake, runs the game state machine
    /// (Title, Run, Pause, Crashing, GameOver) and ticks everything from a single Update in a fixed order.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        public GameAssets assets;

        const float OriginShiftDistance = 200f;

        GameState _state = GameState.Boot;
        Models _models;
        TrackGenerator _track;
        PlayerController _player;
        InputRouter _input;
        CameraRig _cam;
        Environment _env;
        SkyBirds _birds;
        DayCycle _day;
        FxService _fx;
        AudioService _audio;
        UIService _ui;
        SaveService _save;
        ScoreService _score;
        PerfGovernor _perf;

        float _titleBlend;
        float _crashClock;
        float _kitePull;
        bool _newBest;
        int _hudBest;
        float _assistUntil;
        bool _tutorialRun;
        float _lastGlideHint;
        bool _isMobile, _testWind, _birdLog;
        readonly Vector2[,] _birdPx = new Vector2[4, 3];
        readonly float[] _birdJerk = new float[4];
        int _birdFrames;
        string _nearMissText, _kiteWindText, _hintWallRun;
        int _climbs, _wallRuns;

        // Test capture. "GHURI.exe -ghcapture <folder>" saves a title shot and a set of run shots, then quits.
        string _captureDir;
        float _captureClock;
        int _captureIndex;
        static readonly float[] CaptureTimes = { 2.5f, 7f, 10f, 13f, 16f, 19f, 22f };

        public GameState State => _state;

        void Awake()
        {
            Application.targetFrameRate = Application.platform == RuntimePlatform.WebGLPlayer ? -1 : 60;
            QualitySettings.vSyncCount = 0;
            _isMobile = Application.isMobilePlatform;

            _save = new SaveService();
            _models = new Models();
            _models.BuildAll();

            var world = new GameObject("World").transform;
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 480f;
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();

            _input = new InputRouter();
            _track = new TrackGenerator(world, _models, assets);
            var rig = new KidRig(assets, world);
            _player = new PlayerController(assets.runner, _track, _input, rig);
            _cam = new CameraRig(cam) { ShakeEnabled = _save.ShakeOn };
            _env = new Environment(_models, assets, world);
            _birds = new SkyBirds(assets, world);
            _day = new DayCycle(assets.difficulty);
            _fx = new FxService(_models, assets, world, cam.transform, rig.Body);
            _audio = new AudioService(transform, _save.Muted);
            _ui = new UIService(assets, transform);
            _score = new ScoreService(assets.runner);
            _perf = new PerfGovernor();
            _perf.Fx = new PostFx(cam, world, DayCycle.LightDir);
            _perf.SetQuality(_save.Quality, _isMobile);
            _ui.ShowFps = Debug.isDebugBuild || (Application.absoluteURL != null && Application.absoluteURL.Contains("fps"));

            _hintWallRun = Strings.Get("hint_wallrun");
            _nearMissText = Strings.Get("near_miss");
            _kiteWindText = Strings.Get("kite_wind");

            WireEvents();
            _ui.SetToggles(_save.Muted, _save.Quality, _save.ShakeOn);
            GoToTitle();

            var args = System.Environment.GetCommandLineArgs();
#if UNITY_EDITOR
            // In the Editor these are the Editor's own args, so only honour test switches when the
            // GhuriEditorTest play-mode tool started us, not on a normal press of Play.
            if (string.IsNullOrEmpty(UnityEditor.SessionState.GetString("ghedtest.dir", ""))) args = new string[0];
#endif
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-ghcapture") _captureDir = args[i + 1];
            for (int i = 0; i < args.Length; i++)
                if (args[i] == "-ghparkour") _track.ParkourTest = true;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-ghtouch") _input.ForceTouch();   // test switch: show the swipe instructions on a desktop
                if (args[i] == "-ghwind") _testWind = true;   // test switch: force Kite Wind at 85 m so the HUD timer shows up in shots
                if (args[i] == "-ghfilm") { _film = true; Time.captureFramerate = 30; }   // test switch: record every frame of each move on a fixed clock
                if (args[i] == "-ghside") _sideCam = true;
                if (args[i] == "-ghback") _backCam = true;
                if (args[i] == "-ghsky") _skyTest = true;
                if (args[i] == "-ghscroll") _scrollTest = true;   // test switch: still title camera, backdrop scrolled at a fixed rate, a frame every 0.5 s
                if (args[i] == "-ghnovice") _novice = true;   // test switch: first run with no input at all, to see how far the safety net carries
                if (args[i] == "-ghskyline") { _scrollTest = true; _skylineTest = true; }   // test switch: still title camera, skyline grows fast and changes district twice
                if (args[i] == "-ghbirds") { _scrollTest = true; _birdFilm = true; Time.captureFramerate = 30; }   // test switch: every frame for 2 s from a still camera
                if (args[i] == "-ghover") _testOver = true;
                if (args[i] == "-ghbirdlog") { _birdLog = true; Time.captureFramerate = 30; }   // test switch: log how evenly the birds move on screen during a run   // test switch: after the run shots, pause, then crash, and capture both screens
            }
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-ghcluster") int.TryParse(args[i + 1], out _track.ForceCluster);
            if (_captureDir != null)
            {
                System.IO.Directory.CreateDirectory(_captureDir);
                _player.Autopilot = !_novice;
                _audio.SetMuted(true);
                _player.Assisted += () => Debug.Log($"[GHURI] assist at {_score.Distance:0} m, {_player.Assists} left");
            }
        }

        void WireEvents()
        {
            _player.Jumped += () => _audio.Play(Sfx.Jump, 0.7f, Random.Range(0.95f, 1.05f));
            _player.Landed += () =>
            {
                _audio.Play(Sfx.Land, 0.6f);
                _fx.Dust(_player.Position, 6, 1.6f);
            };
            _player.HardLanding += v => _cam.Shake(0.12f);
            // parkour counters feed the hints, which stop once a move has been done twice this session
            _player.Climbed += () => { _climbs++; QueueMoveShot("climb", 0.06f, 0.15f, 0.28f); _audio.Play(Sfx.Jump, 0.55f, 0.8f); _fx.Dust(_player.Position + Vector3.up * 1.2f, 5, 1.2f); };
            _player.WallRunStarted += () => { _wallRuns++; QueueMoveShot("wallrun", 0.12f, 0.35f, 0.6f, 0.85f); _audio.Play(Sfx.Slide, 0.5f, 1.3f); _cam.Shake(0.05f); };
            _player.Rolled += () => { QueueMoveShot("roll", 0.05f, 0.18f, 0.32f); _audio.Play(Sfx.Slide, 0.45f, 0.85f); _fx.Dust(_player.Position, 10, 2.2f); };
            _player.Vaulted += () => { QueueMoveShot("vault", 0.05f, 0.14f, 0.24f, 0.36f); Film("vault", 0.8f); };
            _player.Climbed += () => Film("climb", 0.75f);
            _player.WallRunStarted += () => Film("wallrun", 1.4f);
            _player.Rolled += () => Film("roll", 0.9f);
            _player.Jumped += () => Film("jump", 0.75f);
            _player.SlideStarted += () => Film("slide", 1.0f);
            _player.LaneChanged += () => Film("lane", 0.35f);
            _player.Stumbled += () => Film("stumble", 0.9f);
            _player.SlideStarted += () => _audio.Play(Sfx.Slide, 0.7f);
            _player.LaneChanged += () => _audio.Play(Sfx.Lane, 0.35f, Random.Range(0.9f, 1.1f));
            _player.Footstep += () => _audio.Play(Sfx.Step, 0.25f, Random.Range(0.85f, 1.15f));
            _player.TokenCollected += (pos, chain) =>
            {
                _audio.Play(Sfx.Token, 0.55f, 1f + Mathf.Min(chain, 12) * 0.06f);
                _fx.TokenPop(pos, chain);
            };
            _player.KiteWindStarted += () =>
            {
                _audio.Play(Sfx.KiteWind, 0.8f);
                _ui.Popup(_kiteWindText, Palette.Hex("#7FE7FF"));
                _cam.Kick(6f);
                _fx.KiteWindBurst(_player.Position, _player.Speed);
            };
            _player.NearMiss += pos =>
            {
                _audio.Play(Sfx.NearMiss, 0.8f);
                _fx.NearMiss(pos);
                _ui.Popup(_nearMissText, Palette.Hex("#FFD23F"));
                _cam.Kick(5f);
                _cam.Shake(0.15f);
            };
            _player.Stumbled += () =>
            {
                _audio.Play(Sfx.Land, 0.9f, 0.8f);
                _cam.Shake(0.3f);
            };
            _player.Crashed += cause => OnCrash();
            _track.PigeonsTookOff += pos =>
            {
                _audio.Play(Sfx.Pigeons, 0.6f, Random.Range(0.9f, 1.1f));
                _fx.PigeonFeathers(pos);
            };

            _ui.Clicked += () => _audio.Play(Sfx.Click, 0.6f);
            _ui.PauseRequested += () => SetPaused(true);
            _ui.ResumeRequested += () => SetPaused(false);
            _ui.RestartRequested += () => StartRun(true);
            _ui.MenuRequested += GoToTitle;
            _ui.SoundToggled += () =>
            {
                _save.SetMuted(!_save.Muted);
                _audio.SetMuted(_save.Muted);
                _ui.SetToggles(_save.Muted, _save.Quality, _save.ShakeOn);
            };
            _ui.QualityToggled += () =>
            {
                // cycles Auto, High, Low
                _save.SetQuality(_save.Quality == 2 ? 1 : _save.Quality == 1 ? 0 : 2);
                _perf.SetQuality(_save.Quality, _isMobile);
                _ui.SetToggles(_save.Muted, _save.Quality, _save.ShakeOn);
            };
            _ui.ShakeToggled += () =>
            {
                _save.SetShake(!_save.ShakeOn);
                _cam.ShakeEnabled = _save.ShakeOn;
                _ui.SetToggles(_save.Muted, _save.Quality, _save.ShakeOn);
            };
        }

        // ------------------------------------------------------------------ transitions

        void ResetWorld(bool tutorial)
        {
            Time.timeScale = 1f;
            _tutorialRun = tutorial;
            _track.Reset(System.Environment.TickCount, tutorial);
            _player.Reset();
            // quiet safety net for the opening: the whole tutorial on a first run, the first 200 m after that
            _player.Assists = tutorial ? 6 : 2;
            _assistUntil = tutorial ? assets.difficulty.tutorialDistance : 200f;   // forgives a few late reactions
            _score.Reset();
            _fx.ClearAll();
            _input.Clear();
            _day.Apply(0);
            _cam.Snap(_player.Position);
            _env.SnapKite(_player.Position);
            _env.ResetSkyline();
            _kitePull = 0;
        }

        void GoToTitle()
        {
            ResetWorld(!_save.TutorialDone);
            _state = GameState.Title;
            _titleBlend = 1f;
            _cam.TitleBlend = 1f;
            _ui.ShowTitle(_save.Best);
            _audio.SetMix(0.45f, 0.12f);
        }

        void StartRun(bool fromRestart)
        {
            if (fromRestart) ResetWorld(!_save.TutorialDone);
            _state = GameState.Run;
            _ui.ShowRun();
            _ui.SetBest(_save.Best);
            _hudBest = _save.Best;
            _audio.Unlock();
            _audio.SetMix(0.55f, 0.12f);
            if (fromRestart) { _titleBlend = 0f; _cam.TitleBlend = 0f; _cam.Snap(_player.Position); }
        }

        void SetPaused(bool paused)
        {
            if (paused && _state == GameState.Run)
            {
                _state = GameState.Pause;
                Time.timeScale = 0f;
                _ui.ShowPause(true);
                _audio.SetMix(0.18f, 0.05f);
            }
            else if (!paused && _state == GameState.Pause)
            {
                _state = GameState.Run;
                Time.timeScale = 1f;
                _ui.ShowPause(false);
                _input.Clear();
                _audio.SetMix(0.55f, 0.12f);
            }
        }

        void OnCrash()
        {
            _state = GameState.Crashing;
            _crashClock = 0f;
            Time.timeScale = 0f; // 80 ms hit-stop, then slow-mo; see TickCrashing
            _audio.Play(Sfx.Crash, 1f);
            _cam.Shake(0.5f);
            _fx.Crash(_player.Position);
            _audio.SetMix(0.2f, 0.08f);
            if (_captureDir != null) { _newBest = false; return; }   // capture runs must not touch the saved best
            // only celebrate a new best when there was an old one to beat, not on the very first run
            int previousBest = _save.Best;
            _newBest = _save.SubmitScore(_score.Score) && previousBest > 0;
            if (_tutorialRun && _score.Distance > assets.difficulty.tutorialDistance) _save.MarkTutorialDone();
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus && _state == GameState.Run) SetPaused(true);
        }

        void OnApplicationPause(bool pause)
        {
            if (pause && _state == GameState.Run) SetPaused(true);
        }

        // ------------------------------------------------------------------ main loop

        void Update()
        {
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _input.Tick();
            _ui.SetControls(_input.UsingTouch);
            if (_input.AnyInputThisFrame || _input.TappedThisFrame) _audio.Unlock();

            switch (_state)
            {
                case GameState.Title: TickTitle(udt); break;
                case GameState.Run: TickRun(dt); break;
                case GameState.Pause: TickPause(); break;
                case GameState.Crashing: TickCrashing(udt, dt); break;
                case GameState.GameOver: TickGameOver(udt); break;
            }

            if (_captureDir != null) TickCapture();
            _perf.Tick(Time.unscaledDeltaTime, _state == GameState.Run && !_film);   // film mode runs on a fixed clock, so its frame times would wrongly drop quality
            _ui.SetFps(_perf.Fps);
            _ui.Tick(udt);
            _audio.Tick(udt);
        }

        readonly float[] _moveShotAt = { -1f, -1f, -1f, -1f };
        readonly string[] _moveShotName = new string[4];
        int _moveShots;
        readonly System.Collections.Generic.Dictionary<string, int> _moveSeen = new System.Collections.Generic.Dictionary<string, int>();

        /// <summary>Capture mode only. Shoots a short burst of frames of a parkour move, for the first two of each kind.</summary>
        void QueueMoveShot(string name, params float[] delays)
        {
            if (_captureDir == null || _moveShots >= 24) return;
            _moveSeen.TryGetValue(name, out int seen);
            if (seen >= 2) return;
            for (int i = 0; i < _moveShotAt.Length; i++) if (_moveShotAt[i] > 0f) return;
            _moveSeen[name] = seen + 1;
            for (int i = 0; i < delays.Length && i < _moveShotAt.Length; i++) { _moveShotAt[i] = _captureClock + delays[i]; _moveShotName[i] = name + "-" + seen + "-" + i; }
            Debug.Log($"[GHURI] move {name} dist={_score.Distance:0} y={_player.Position.y:0.00} lane={_player.Lane}");
        }

        bool _film, _sideCam, _backCam, _testOver, _skyTest, _scrollTest, _birdFilm, _skylineTest, _novice;
        float _skyNext = 3f; int _skyFrame;
        int _overStep;
        float _overClock;
        string _filmName;
        float _filmLeft;
        int _filmFrame, _filmTotal;
        readonly System.Collections.Generic.Dictionary<string, int> _filmSeen = new System.Collections.Generic.Dictionary<string, int>();

        /// <summary>Film mode only. Records every frame of a move; a parkour move can take over from a jump or lane change that only just started.</summary>
        void Film(string name, float dur)
        {
            if (!_film || _captureDir == null || _filmTotal > 900) return;
            bool low = name == "jump" || name == "lane";
            if (_filmLeft > 0f)
            {
                bool curLow = _filmName.StartsWith("jump") || _filmName.StartsWith("lane");
                if (low || !curLow || _filmFrame > 2) return;
            }
            _filmSeen.TryGetValue(name, out int seen);
            if (seen >= (low ? 2 : 3)) return;
            _filmSeen[name] = seen + 1;
            _filmName = name + seen; _filmLeft = dur; _filmFrame = 0;
            Debug.Log($"[GHURI] film {_filmName} dist={_score.Distance:0} speed={_player.Speed:0.0} y={_player.Position.y:0.00}");
        }

        void TickCapture()
        {
            if (_film && _player.WallRunning && _player.Rig.FootL != null)
            {
                // test log: distance of each foot and the hips from the wall face, negative means inside it
                float face = Kit.RunWallFace;
                float s = _player.WallSide;
                var r = _player.Rig;
                Debug.Log($"[GHURI] wallfeet side={s} L={face - s * r.FootL.position.x:0.00} R={face - s * r.FootR.position.x:0.00} hips={face - s * r.Hips.position.x:0.00} footY={r.FootL.position.y - _player.Position.y:0.00}/{r.FootR.position.y - _player.Position.y:0.00}");
            }
            if (_film && _filmLeft > 0f)
            {
                string ff = System.IO.Path.Combine(_captureDir, $"film_{_filmName}_{_filmFrame++:000}.png");
                ScreenCapture.CaptureScreenshot(ff);
                _filmTotal++;
                _filmLeft -= Time.deltaTime;
            }
            if (_birdLog && _state == GameState.Run)
            {
                // screen-space second difference per frame: steady motion gives small numbers, a jerk gives a spike
                for (int k = 0; k < 4; k++)
                {
                    // the 4th "bird" is a still point in the sky: its numbers are what the camera alone causes
                    // measured against a sky point carried along the same way, so camera sway and shake cancel out
                    var bw = k < 3 ? _birds.DebugBird(k) : _birds.DebugAnchor + new Vector3(12f, 16f, 45f);
                    Vector3 sb = _cam.Cam.WorldToScreenPoint(bw);
                    Vector3 sr = _cam.Cam.WorldToScreenPoint(_birds.DebugAnchor + new Vector3(0f, 14f, 50f));
                    Vector2 p = (Vector2)(sb - sr);
                    bool shown = (k == 3 || _birds.DebugShown(k)) && sb.z > 0f && sb.x > 0 && sb.x < Screen.width && sb.y > 0 && sb.y < Screen.height;
                    if (!shown) { _birdPx[k, 0] = _birdPx[k, 1] = _birdPx[k, 2] = new Vector2(float.NaN, 0); continue; }
                    _birdPx[k, 2] = _birdPx[k, 1]; _birdPx[k, 1] = _birdPx[k, 0]; _birdPx[k, 0] = p;
                    if (_birdFrames > 2 && !float.IsNaN(_birdPx[k, 2].x)) _birdJerk[k] = Mathf.Max(_birdJerk[k], (_birdPx[k, 0] - 2f * _birdPx[k, 1] + _birdPx[k, 2]).magnitude);
                }
                if (++_birdFrames % 30 == 0)
                {
                    Debug.Log($"[GHURI] birdjerk t={_birdFrames / 30} px: {_birdJerk[0]:0.0} {_birdJerk[1]:0.0} {_birdJerk[2]:0.0} still={_birdJerk[3]:0.0} jumping={!_player.Grounded}");
                    _birdJerk[0] = _birdJerk[1] = _birdJerk[2] = _birdJerk[3] = 0f;
                }
            }
            _captureClock += Time.unscaledDeltaTime;
            if (_novice)
            {
                if (_state == GameState.Title && _captureClock > 1.5f) { ResetWorld(true); StartRun(false); }
                if (_state == GameState.Run && _captureClock >= _skyNext && _skyFrame < 30)
                {
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(_captureDir, $"novice_{_skyFrame++:00}.png"));
                    _skyNext += 1f;
                }
                if (_state == GameState.GameOver && _skyFrame != 99)
                {
                    Debug.Log($"[GHURI] novice crashed at {_score.Distance:0} m after {_captureClock - 1.5f:0.0} s");
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(_captureDir, "novice_over.png"));
                    _skyNext = _captureClock + 1f; _skyFrame = 99;
                }
                if (_skyFrame == 99 && _captureClock > _skyNext) Application.Quit();
                if (_captureClock > 45f) { Debug.Log($"[GHURI] novice alive at {_score.Distance:0} m"); Application.Quit(); }
                return;
            }
            if (_scrollTest)
            {
                if (_captureClock > 2f && !_birdFilm) _env.TestScrollSpeed = 0.02f;
                if (_skylineTest)
                {
                    // fast scroll; the next district starts at 3 s and the one after queues behind it
                    if (_captureClock > 2f) _env.TestScrollSpeed = 0.08f;
                    if (_captureClock > 3f) _env.SetDistrict(_captureClock > 6f ? 2 : 1);
                }
                int frames = _birdFilm ? 60 : _skylineTest ? 40 : 9;
                if (_captureClock >= _skyNext && _skyFrame < frames)
                {
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(_captureDir, $"scroll_{_skyFrame++:00}.png"));
                    _skyNext += _birdFilm ? 1f / 30f : 0.5f;
                }
                if (_skyFrame >= frames && _captureClock > _skyNext + 0.5f) Application.Quit();
                return;
            }
            if (_skyTest)
            {
                // long run, a frame every 1.5 s for a minute, to watch the skyline grow and change district
                if (_state == GameState.Title && _captureClock > 2.5f) StartRun(false);
                if (_state == GameState.Run && _captureClock >= _skyNext && _skyFrame < 40)
                {
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(_captureDir, $"sky_{_skyFrame++:00}.png"));
                    Debug.Log($"[GHURI] sky {_skyFrame} fps={_perf.Fps:0} dist={_score.Distance:0} district={_track.DistrictAt(_player.Position.z)}");
                    _skyNext += 1.5f;
                }
                if (_skyFrame >= 40 || _state == GameState.GameOver) Application.Quit();
                return;
            }
            for (int i = 0; i < _moveShotAt.Length; i++)
            {
                if (_moveShotAt[i] <= 0f || _captureClock < _moveShotAt[i]) continue;
                _moveShotAt[i] = -1f;
                string mf = System.IO.Path.Combine(_captureDir, $"move{_moveShots++}_{_moveShotName[i]}_{Screen.width}x{Screen.height}.png");
                ScreenCapture.CaptureScreenshot(mf);
                break;   // CaptureScreenshot only handles one per frame
            }
            if (_state == GameState.Title && _captureIndex == 1) StartRun(false);
            if (_captureIndex >= CaptureTimes.Length && _testOver)
            {
                // shoot the pause screen, then turn the autopilot off so the kid crashes, and shoot game over
                string tag = $"{Screen.width}x{Screen.height}";
                if (_overStep == 0 && _state == GameState.Run) { SetPaused(true); _overClock = _captureClock; _overStep = 1; }
                else if (_overStep == 1 && _captureClock > _overClock + 0.6f) { ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(_captureDir, $"pause_{tag}.png")); _overStep = 2; _overClock = _captureClock; }
                else if (_overStep == 2 && _captureClock > _overClock + 0.3f) { SetPaused(false); _player.Autopilot = false; _overStep = 3; _overClock = _captureClock; }
                else if (_overStep == 3 && _state == GameState.GameOver) { _overStep = 4; _overClock = _captureClock; }
                else if (_overStep == 4 && _captureClock > _overClock + 1.5f) { ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(_captureDir, $"over_{tag}.png")); _overStep = 5; _overClock = _captureClock; }
                else if (_overStep == 5 && _captureClock > _overClock + 0.5f) Application.Quit();
                else if (_overStep == 3 && _captureClock > _overClock + 25f) { Debug.Log("[GHURI] over-test: no crash in 25 s"); Application.Quit(); }
                return;
            }
            if (_captureIndex >= CaptureTimes.Length)
            {
                if (_captureClock > (_track.ParkourTest ? 60f : CaptureTimes[CaptureTimes.Length - 1] + 1f)) Application.Quit();
                return;
            }
            if (_captureClock < CaptureTimes[_captureIndex]) return;
            string file = System.IO.Path.Combine(_captureDir, $"shot{_captureIndex}_{Screen.width}x{Screen.height}.png");
            ScreenCapture.CaptureScreenshot(file);
            var urpA = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Debug.Log($"[GHURI] capture {file} fps={_perf.Fps:0} state={_state} dist={_score.Distance:0} sunShadows={_perf.Fx.Sun.shadows} fxShadows={_perf.Fx.Shadows} urpShadows={(urpA != null ? urpA.supportsMainLightShadows : false)} dist={(urpA != null ? urpA.shadowDistance : -1)} q={QualitySettings.GetQualityLevel()} scale={(urpA != null ? urpA.renderScale : -1)}");
            _captureIndex++;
        }

        void TickTitle(float dt)
        {
            _player.TickIdle(dt);
            _cam.TitleBlend = 1f;
            _cam.CurveLean = _env.Swing;
            _cam.Tick(dt, _player.Position, 0f, 0f, true, assets.difficulty.maxSpeed);
            _env.Tick(_cam.Cam.transform.position, _player.Position, _player.Rig.HandPosition, 1f, true);
            _birds.Tick(_player.Position, _cam.Cam.transform.position, 0f, dt);
            _fx.Tick(_player.Position, _track.GroundAt(1, _player.Position.z), 0f, assets.difficulty.maxSpeed, false, false, dt);
            _cam.Cam.backgroundColor = _day.FogColor;

            var cmd = _input.Pop(0.2f);
            if (_input.TappedThisFrame || cmd == GameCommand.Jump || cmd == GameCommand.Confirm)
            {
                _input.Clear();
                StartRun(false);
            }
        }

        void TickRun(float dt)
        {
            if (_input.Peek(1f) == GameCommand.Pause) { _input.Pop(1f); SetPaused(true); return; }

            var diff = assets.difficulty;
            _player.Speed = diff.SpeedAt(_score.Distance);
            float z0 = _player.Position.z;
            _player.AssistActive = _score.Distance < _assistUntil;
            _player.Tick(dt);
            if (_state != GameState.Run) { AfterMove(dt); return; }
            _score.Distance += Mathf.Max(0f, _player.Position.z - z0);
            _score.Tokens = _player.Tokens;
            _score.NearMisses = _player.NearMisses;

            // floating origin: pull everything back every 200 m so float precision never drifts on long runs
            if (_player.Position.z > OriginShiftDistance)
            {
                float d = OriginShiftDistance;
                _player.Shift(d);
                _track.Shift(d);
                _cam.Shift(d);
                _env.Shift(d);
                _fx.Shift(d);
            }

            _track.Tick(_player.Position.z, _score.Distance, _player.Speed, dt, _player.KiteWindActive, _player.Position);
            AfterMove(dt);

            // once the score passes the saved best, the HUD best climbs with it
            int shownBest = Mathf.Max(_save.Best, _score.Score);
            if (shownBest != _hudBest) { _hudBest = shownBest; _ui.SetBest(shownBest); }

            if (_testWind && _score.Distance > 85f && _score.Distance < 90f && !_player.KiteWindActive) _player.TestKiteWind();
            _ui.UpdateHud(_score.Score, Mathf.FloorToInt(_score.Distance), _player.Tokens,
                _player.KiteWindActive ? _player.KiteWindTime / assets.runner.kiteWindDuration : 0f);

            if (_input.AnyInputThisFrame) _ui.ControlsInput();

            // Basic hints only on the tutorial run. Glide, climb and wall-run hints show on any run until learnt.
            string hint = null;
            string key = _track.HintAhead(_player.Position.z, 20f);
            if (key != null)
            {
                if (_tutorialRun && key == "lane") hint = Hint("hint_lane");
                else if (_tutorialRun && key == "jump") hint = Hint("hint_jump");
                else if (_tutorialRun && key == "slide") hint = Hint("hint_slide");
                else if (key == "glide" && !_save.GlideHintSeen) { hint = Hint("hint_glide"); _lastGlideHint = Time.time; }
                else if (key == "climb" && _climbs < 2) hint = Hint("hint_climb");
                else if (key == "wallrun" && _wallRuns < 2) hint = _hintWallRun;
            }
            if (_player.KiteWindActive && !_save.GlideHintSeen && Time.time - _lastGlideHint < 6f) hint = Hint("hint_glide");
            if (_player.Gliding) _save.MarkGlideHintSeen();
            _ui.SetHint(hint);

            if (_tutorialRun && _score.Distance > diff.tutorialDistance) _save.MarkTutorialDone();

            float night = _day.Night;
            _audio.SetMix(0.55f, 0.1f + night * 0.18f + (_player.KiteWindActive ? 0.3f : 0f));
        }

        /// <summary>A hint in the words for the device in use: swipes on touch, keys otherwise.</summary>
        string Hint(string key) => Strings.Get(_input.UsingTouch ? key : key + "_kb");

        void AfterMove(float dt)
        {
            var diff = assets.difficulty;
            _titleBlend = Mathf.MoveTowards(_titleBlend, 0f, dt * 1.6f);
            _cam.TitleBlend = _titleBlend * _titleBlend * (3f - 2f * _titleBlend);
            float ground = _track.GroundAt(_player.Lane, _player.Position.z);
            _cam.SetParkour(_player.Climbing, _player.ClimbTop, _player.WallRunning, _player.WallSide);
            _cam.CurveLean = _env.Swing;
            _cam.Tick(dt, _player.Position, _player.Speed, _player.LateralVelocity, _player.Grounded || _player.Dead || _player.Climbing, diff.maxSpeed);
            if (_backCam)   // test switch: level camera straight behind the kid, to judge the gap to a wall
            {
                var p = _player.Position;
                var ct = _cam.Cam.transform;
                ct.position = new Vector3(p.x, p.y + 1.0f, p.z - 3.2f);
                ct.rotation = Quaternion.Euler(4f, 0f, 0f);
                _cam.Cam.fieldOfView = 55f;
            }
            else if (_sideCam)   // test switch: side-on camera, to judge jump arcs against walls
            {
                var p = _player.Position;
                float sx = p.x > 0.5f ? -3.3f : 3.3f;
                var ct = _cam.Cam.transform;
                ct.position = new Vector3(p.x + sx, p.y + 1.1f, p.z + 0.4f);
                ct.LookAt(new Vector3(p.x, p.y + 0.8f, p.z + 0.4f));
                _cam.Cam.fieldOfView = 62f;
            }
            _kitePull = Mathf.MoveTowards(_kitePull, _player.KiteWindActive ? 1f : 0f, dt * 2f);
            _env.Tick(_cam.Cam.transform.position, _player.Position, _player.Rig.HandPosition, _kitePull, false);
            _env.SetDistrict(_track.DistrictAt(_player.Position.z));
            _birds.Tick(_player.Position, _cam.Cam.transform.position, _player.Dead ? 0f : _player.Speed, dt);
            _fx.Tick(_player.Position, ground, _player.Speed, diff.maxSpeed, _player.KiteWindActive, _player.Sliding && _player.Grounded, dt);
            _day.Apply(_score.Distance);
            _cam.Cam.backgroundColor = _day.FogColor;
        }

        void TickPause()
        {
            var cmd = _input.Pop(1f);
            if (cmd == GameCommand.Pause || cmd == GameCommand.Confirm) SetPaused(false);
        }

        void TickCrashing(float udt, float dt)
        {
            _crashClock += udt;
            if (_crashClock < 0.08f) Time.timeScale = 0f;
            else if (_crashClock < 0.7f) Time.timeScale = 0.3f;
            else Time.timeScale = 1f;

            _player.Tick(Mathf.Min(Time.deltaTime, 0.05f));
            AfterMove(Mathf.Min(Time.deltaTime, 0.05f));

            if (_crashClock > 0.75f)
            {
                Time.timeScale = 1f;
                _state = GameState.GameOver;
                _ui.ShowGameOver(_score.Score, Mathf.FloorToInt(_score.Distance), _score.Tokens, _save.Best, _newBest);
                if (_newBest && _score.Score > 0) _fx.Confetti(_player.Position + new Vector3(0, 1.5f, 3f));
                _input.Clear();
            }
        }

        void TickGameOver(float udt)
        {
            _player.Tick(udt);
            AfterMove(udt);
            var cmd = _input.Pop(0.3f);
            if (_ui.GameOverReady && (cmd == GameCommand.Confirm || cmd == GameCommand.Jump))
                StartRun(true);
        }
    }
}
