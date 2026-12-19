using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ghuri
{
    /// <summary>Title, HUD, pause and game-over screens, built in code with uGUI.</summary>
    public class UIService
    {
        public event System.Action PauseRequested, ResumeRequested, RestartRequested, MenuRequested,
            SoundToggled, QualityToggled, ShakeToggled, Clicked;

        static readonly Color Gold = Palette.Hex("#FFD23F");
        static readonly Color Cream = Palette.Hex("#FFF4E0");
        static readonly Color PlumC = Palette.Hex("#3B1B4A");
        static readonly Color Pink = Palette.Hex("#FF5C7A");
        static readonly Color Cyan = Palette.Hex("#7FE7FF");

        readonly RectTransform _safe;
        readonly CanvasGroup _title, _hud, _pause, _over;
        readonly Text _tapToRun, _titleBest, _hint, _fps;
        readonly Image _tapButton;
        readonly GameObject _bestBack;
        readonly DigitDisplay _score, _distance, _tokens, _fpsDigits;
        readonly RectTransform _windRoot, _scorePanel, _kitePanel;
        readonly Image _windRing, _kiteIcon;
        readonly DigitDisplay _best;
        int _lastTokens = -1;
        float _kitePulse;

        // the "how to play" card shown at the start of a run
        readonly CanvasGroup _controls;
        readonly Text[] _controlRows = new Text[3];
        float _controlsT = -1f;
        int _controlsInputs;
        bool? _controlsTouch;
        readonly Text[] _popups = new Text[4];
        readonly float[] _popupT = new float[4];
        int _popupNext;
        readonly RectTransform _overCard, _titleTop, _titleBottom, _pauseCol;
        readonly Text _overScore, _overDistance, _overTokens, _overBest, _overNewBest;
        readonly Button[] _soundButtons = new Button[2], _qualityButtons = new Button[2];
        Button _shakeButton;
        float _overT;
        float _hintAlpha;
        string _hintText;
        public bool ShowFps;

        public UIService(GameAssets assets, Transform parent)
        {
            UIFactory.Font = assets.font != null ? assets.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // the buttons need an EventSystem in the scene
            var es = new GameObject("EventSystem");
            es.transform.SetParent(parent, false);
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();

            var cgo = new GameObject("Canvas", typeof(RectTransform));
            cgo.transform.SetParent(parent, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();

            _safe = UIFactory.Stretch(UIFactory.Rect("SafeArea", cgo.transform));
            _safe.gameObject.AddComponent<SafeArea>();

            // ---------------- title
            _title = MakeScreen("Title");
            _titleTop = UIFactory.Place(UIFactory.Rect("Top", _title.transform), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1080, 600), new Vector2(0.5f, 1f));
            _titleBottom = UIFactory.Place(UIFactory.Rect("Bottom", _title.transform), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1080, 560), new Vector2(0.5f, 0f));
            var logo = UIFactory.Image("Logo", _titleTop, Color.white);
            logo.preserveAspect = true;
            if (assets.logo != null) { logo.sprite = assets.logo; logo.type = Image.Type.Simple; }
            else logo.color = Color.clear;
            UIFactory.Place(logo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(860, 430));
            if (assets.logo == null)
            {
                var t = UIFactory.Label("LogoText", _titleTop, "GHURI", 190, Gold);
                UIFactory.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -200), new Vector2(900, 220));
            }
            // the tagline and its plum panel share one centre point, so the text always sits inside the panel
            var subCentre = new Vector2(0, -548);
            var sub = UIFactory.Label("Subtitle", _titleTop, Strings.Get("chase"), 40, Cream);
            UIFactory.Place(sub.rectTransform, new Vector2(0.5f, 1f), subCentre, new Vector2(860, 70), new Vector2(0.5f, 0.5f));

            Outline(sub);
            // plum panels behind the title text, otherwise it gets lost against the sunset sky and pale roofs
            var subBack = Panel("SubtitleBack", _titleTop, new Vector2(0.5f, 1f), subCentre, new Vector2(900, 84), new Color(0.16f, 0.07f, 0.22f, 0.93f), new Vector2(0.5f, 0.5f));
            subBack.SetSiblingIndex(sub.transform.GetSiblingIndex());
            foreach (var img in subBack.GetComponentsInChildren<Image>()) img.raycastTarget = false;
            // Styled like RUN AGAIN but purely visual; a tap anywhere on the title starts the run.
            _tapButton = UIFactory.Image("TapToRunButton", _titleBottom, Gold, UIFactory.Rounded);
            _tapButton.raycastTarget = false;
            UIFactory.Place(_tapButton.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 470), new Vector2(760, 150), new Vector2(0.5f, 0.5f));
            _tapToRun = UIFactory.Label("TapToRun", _tapButton.rectTransform, Strings.Get("tap_to_run"), 64, PlumC, TextAnchor.MiddleCenter, false);
            UIFactory.Stretch(_tapToRun.rectTransform);
            _tapToRun.raycastTarget = false;
            var bestBack = Panel("BestBack", _titleBottom, new Vector2(0.5f, 0f), new Vector2(0, 340), new Vector2(440, 70), new Color(0.16f, 0.07f, 0.22f, 0.85f), new Vector2(0.5f, 0.5f));
            foreach (var img in bestBack.GetComponentsInChildren<Image>()) img.raycastTarget = false;
            _bestBack = bestBack.gameObject;
            _titleBest = UIFactory.Label("Best", _titleBottom, "", 40, Gold);
            UIFactory.Place(_titleBest.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 340), new Vector2(900, 60), new Vector2(0.5f, 0.5f));
            _titleBest.raycastTarget = false;

            var row = UIFactory.Rect("Buttons", _titleBottom);
            UIFactory.Place(row, new Vector2(0.5f, 0f), new Vector2(0, 150), new Vector2(900, 120), new Vector2(0.5f, 0.5f));
            _soundButtons[0] = UIFactory.Button("Sound", row, "", new Vector2(400, 110), new Color(0.16f, 0.07f, 0.22f, 0.93f), Cream, () => SoundToggled?.Invoke(), () => Clicked?.Invoke());
            UIFactory.Place((RectTransform)_soundButtons[0].transform, new Vector2(0.5f, 0.5f), new Vector2(-215, 0), new Vector2(400, 110), new Vector2(0.5f, 0.5f));
            _qualityButtons[0] = UIFactory.Button("Quality", row, "", new Vector2(400, 110), new Color(0.16f, 0.07f, 0.22f, 0.93f), Cream, () => QualityToggled?.Invoke(), () => Clicked?.Invoke());
            UIFactory.Place((RectTransform)_qualityButtons[0].transform, new Vector2(0.5f, 0.5f), new Vector2(215, 0), new Vector2(400, 110), new Vector2(0.5f, 0.5f));

            // ---------------- HUD
            _hud = MakeScreen("HUD");
            var panelBg = new Color(0.13f, 0.05f, 0.18f, 0.84f);   // dark enough to stay plum over a bright sunset sky

            // score panel, top left: trophy, score, best
            _scorePanel = Panel("ScorePanel", _hud.transform, new Vector2(0, 1), new Vector2(30, -30), new Vector2(500, 176), panelBg, new Vector2(0, 1));
            var trophy = UIFactory.Image("Trophy", _scorePanel, Color.white, null);
            trophy.sprite = HudArt.Trophy; trophy.type = Image.Type.Simple;
            UIFactory.Place(trophy.rectTransform, new Vector2(0, 1), new Vector2(26, -22), new Vector2(84, 84), new Vector2(0, 1));
            _score = new DigitDisplay(_scorePanel, 7, 84, Cream, TextAnchor.MiddleLeft);
            UIFactory.Place(_score.Root, new Vector2(0, 1), new Vector2(122, -14), _score.Root.sizeDelta, new Vector2(0, 1));
            var bestLabel = UIFactory.Label("BestLabel", _scorePanel, Strings.Get("best"), 30, new Color(1f, 0.96f, 0.88f, 0.7f), TextAnchor.MiddleLeft, false);
            UIFactory.Place(bestLabel.rectTransform, new Vector2(0, 1), new Vector2(30, -128), new Vector2(110, 40), new Vector2(0, 0.5f));
            _best = new DigitDisplay(_scorePanel, 7, 34, Gold, TextAnchor.MiddleLeft);
            UIFactory.Place(_best.Root, new Vector2(0, 1), new Vector2(124, -128), _best.Root.sizeDelta, new Vector2(0, 0.5f));

            // distance chip under it
            var distPanel = Panel("DistancePanel", _hud.transform, new Vector2(0, 1), new Vector2(30, -222), new Vector2(250, 76), panelBg, new Vector2(0, 1));
            _distance = new DigitDisplay(distPanel, 6, 46, Gold, TextAnchor.MiddleLeft, "m");
            UIFactory.Place(_distance.Root, new Vector2(0, 0.5f), new Vector2(28, 0), _distance.Root.sizeDelta, new Vector2(0, 0.5f));

            // kite counter, top right next to pause
            _kitePanel = Panel("KitePanel", _hud.transform, new Vector2(1, 1), new Vector2(-176, -36), new Vector2(250, 110), panelBg, new Vector2(1, 1));
            _kiteIcon = UIFactory.Image("KiteIcon", _kitePanel, Color.white, null);
            _kiteIcon.sprite = HudArt.Kite; _kiteIcon.type = Image.Type.Simple;
            UIFactory.Place(_kiteIcon.rectTransform, new Vector2(0, 0.5f), new Vector2(16, 2), new Vector2(86, 86), new Vector2(0, 0.5f));
            _tokens = new DigitDisplay(_kitePanel, 4, 58, Cream, TextAnchor.MiddleLeft);
            UIFactory.Place(_tokens.Root, new Vector2(0, 0.5f), new Vector2(110, 0), _tokens.Root.sizeDelta, new Vector2(0, 0.5f));

            var pause = UIFactory.Button("Pause", _hud.transform, "II", new Vector2(124, 124), panelBg, Cream, () => PauseRequested?.Invoke(), () => Clicked?.Invoke());
            pause.GetComponent<Image>().sprite = UIFactory.Circle;
            UIFactory.Place((RectTransform)pause.transform, new Vector2(1, 1), new Vector2(-30, -30), new Vector2(124, 124), new Vector2(1, 1));

            // Kite Wind meter, top centre. The ring drains as the power-up runs out.
            _windRoot = UIFactory.Rect("KiteWind", _hud.transform);
            UIFactory.Place(_windRoot, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(170, 170), new Vector2(0.5f, 1));
            var wbg = UIFactory.Image("Back", _windRoot, panelBg, null);
            wbg.sprite = UIFactory.Circle; wbg.type = Image.Type.Simple;
            UIFactory.Stretch(wbg.rectTransform);
            var wtrack = UIFactory.Image("Track", _windRoot, new Color(1f, 1f, 1f, 0.18f), null);
            wtrack.sprite = HudArt.Ring; wtrack.type = Image.Type.Simple;
            UIFactory.Stretch(wtrack.rectTransform, 6, 6, 6, 6);
            _windRing = UIFactory.Image("Ring", _windRoot, Cyan, null);
            _windRing.sprite = HudArt.Ring; _windRing.type = Image.Type.Filled;
            _windRing.fillMethod = Image.FillMethod.Radial360; _windRing.fillOrigin = (int)Image.Origin360.Top; _windRing.fillClockwise = false;
            UIFactory.Stretch(_windRing.rectTransform, 6, 6, 6, 6);
            var wk = UIFactory.Image("Kite", _windRoot, Color.white, null);
            wk.sprite = HudArt.Kite; wk.type = Image.Type.Simple;
            UIFactory.Stretch(wk.rectTransform, 34, 34, 34, 34);
            var wl = UIFactory.Label("Label", _windRoot, Strings.Get("kite_wind"), 38, Cyan);
            UIFactory.Place(wl.rectTransform, new Vector2(0.5f, 0), new Vector2(0, -34), new Vector2(460, 50), new Vector2(0.5f, 0.5f));
            Outline(wl);
            _windRoot.gameObject.SetActive(false);

            // "How to play" card, upper middle so it stays clear of the kid and the road ahead.
            // Swipes on a touch screen, keys on a computer; the rows switch if the player changes device.
            var howTo = Panel("Controls", _hud.transform, new Vector2(0.5f, 0.66f), Vector2.zero, new Vector2(780, 340), new Color(0.16f, 0.07f, 0.22f, 0.86f), new Vector2(0.5f, 0.5f));
            foreach (var img in howTo.GetComponentsInChildren<Image>()) img.raycastTarget = false;
            _controls = howTo.gameObject.AddComponent<CanvasGroup>();
            _controls.blocksRaycasts = false; _controls.interactable = false;
            var head = UIFactory.Label("Title", howTo, Strings.Get("how_to_play"), 44, Gold);
            UIFactory.Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -48), new Vector2(740, 60), new Vector2(0.5f, 0.5f));
            float[] rowY = { -124f, -196f, -268f };
            for (int r = 0; r < 3; r++)
            {
                if (r == 0) { ControlIcon(howTo, -36f, rowY[r], 90f); ControlIcon(howTo, 22f, rowY[r], -90f); }
                else ControlIcon(howTo, -7f, rowY[r], r == 1 ? 0f : 180f);
                _controlRows[r] = UIFactory.Label("Row" + r, howTo, "", 40, Cream, TextAnchor.MiddleLeft, false);
                UIFactory.Place(_controlRows[r].rectTransform, new Vector2(0f, 1f), new Vector2(150, rowY[r]), new Vector2(600, 60), new Vector2(0f, 0.5f));
            }
            howTo.gameObject.SetActive(false);
            _hint = UIFactory.Label("Hint", _hud.transform, "", 60, Cream);
            UIFactory.Place(_hint.rectTransform, new Vector2(0.5f, 0.3f), Vector2.zero, new Vector2(1000, 90), new Vector2(0.5f, 0.5f));

            for (int i = 0; i < _popups.Length; i++)
            {
                _popups[i] = UIFactory.Label("Popup", _hud.transform, "", 56, Gold);
                UIFactory.Place(_popups[i].rectTransform, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(900, 80), new Vector2(0.5f, 0.5f));
                _popups[i].gameObject.SetActive(false);
            }

            // ---------------- pause
            _pause = MakeScreen("Pause");
            var dim = UIFactory.Image("Dim", _pause.transform, new Color(0.06f, 0.03f, 0.12f, 0.78f));
            UIFactory.Stretch(dim.rectTransform, -400, -400, -400, -400);
            dim.raycastTarget = true;
            _pauseCol = UIFactory.Place(UIFactory.Rect("Column", _pause.transform), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 1100), new Vector2(0.5f, 0.5f));
            var pt = UIFactory.Label("Title", _pauseCol, Strings.Get("paused"), 110, Cream);
            UIFactory.Place(pt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(900, 140), new Vector2(0.5f, 0.5f));
            float y = 330f;
            AddMenuButton(_pauseCol, Strings.Get("resume"), ref y, Gold, PlumC, () => ResumeRequested?.Invoke());
            AddMenuButton(_pauseCol, Strings.Get("restart"), ref y, Cream, PlumC, () => RestartRequested?.Invoke());
            _soundButtons[1] = AddMenuButton(_pauseCol, "", ref y, new Color(0.3f, 0.15f, 0.38f, 0.92f), Cream, () => SoundToggled?.Invoke());
            _qualityButtons[1] = AddMenuButton(_pauseCol, "", ref y, new Color(0.3f, 0.15f, 0.38f, 0.92f), Cream, () => QualityToggled?.Invoke());
            _shakeButton = AddMenuButton(_pauseCol, "", ref y, new Color(0.3f, 0.15f, 0.38f, 0.92f), Cream, () => ShakeToggled?.Invoke());
            AddMenuButton(_pauseCol, Strings.Get("menu"), ref y, new Color(0.3f, 0.15f, 0.38f, 0.92f), Cream, () => MenuRequested?.Invoke());

            // ---------------- game over
            _over = MakeScreen("GameOver");
            var odim = UIFactory.Image("Dim", _over.transform, new Color(0.06f, 0.03f, 0.12f, 0.45f));
            UIFactory.Stretch(odim.rectTransform, -400, -400, -400, -400);
            var card = UIFactory.Image("Card", _over.transform, new Color(0.17f, 0.08f, 0.24f, 0.94f), UIFactory.Rounded);
            _overCard = card.rectTransform;
            UIFactory.Place(_overCard, new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(940, 1040), new Vector2(0.5f, 0f));
            _overNewBest = UIFactory.Label("NewBest", _overCard, Strings.Get("new_best"), 64, Gold);
            UIFactory.Place(_overNewBest.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(900, 80), new Vector2(0.5f, 1));
            var sl = UIFactory.Label("ScoreLabel", _overCard, Strings.Get("score"), 40, new Color(1, 1, 1, 0.6f));
            UIFactory.Place(sl.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(900, 50), new Vector2(0.5f, 1));
            _overScore = UIFactory.Label("Score", _overCard, "0", 150, Cream);
            UIFactory.Place(_overScore.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -200), new Vector2(900, 170), new Vector2(0.5f, 1));
            _overDistance = StatRow(_overCard, Strings.Get("distance"), -400);
            _overTokens = StatRow(_overCard, Strings.Get("kites"), -470);
            _overBest = StatRow(_overCard, Strings.Get("best"), -540);
            var again = UIFactory.Button("RunAgain", _overCard, Strings.Get("run_again"), new Vector2(760, 150), Gold, PlumC, () => RestartRequested?.Invoke(), () => Clicked?.Invoke());
            UIFactory.Place((RectTransform)again.transform, new Vector2(0.5f, 0), new Vector2(0, 220), new Vector2(760, 150), new Vector2(0.5f, 0.5f));
            var menu = UIFactory.Button("Menu", _overCard, Strings.Get("menu"), new Vector2(360, 100), new Color(1, 1, 1, 0.15f), Cream, () => MenuRequested?.Invoke(), () => Clicked?.Invoke());
            UIFactory.Place((RectTransform)menu.transform, new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(360, 100), new Vector2(0.5f, 0.5f));

            // ---------------- debug FPS
            _fps = UIFactory.Label("FPS", _safe, "FPS", 30, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleRight);
            UIFactory.Place(_fps.rectTransform, new Vector2(0.5f, 1), new Vector2(-10, -12), new Vector2(80, 40), new Vector2(1f, 1f));
            _fpsDigits = new DigitDisplay(_safe, 3, 30, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleLeft);
            UIFactory.Place(_fpsDigits.Root, new Vector2(0.5f, 1), new Vector2(0, -12), _fpsDigits.Root.sizeDelta, new Vector2(0, 1));
            _fps.gameObject.SetActive(false);
            _fpsDigits.Root.gameObject.SetActive(false);

            Show(_title, false); Show(_hud, false); Show(_pause, false); Show(_over, false);
        }

        CanvasGroup MakeScreen(string name)
        {
            var r = UIFactory.Stretch(UIFactory.Rect(name, _safe));
            return r.gameObject.AddComponent<CanvasGroup>();
        }

        RectTransform Panel(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, Vector2 pivot)
        {
            // a rounded plum panel with a thin gold rim
            var rim = UIFactory.Image(name, parent, new Color(1f, 0.82f, 0.25f, 0.55f), UIFactory.Rounded);
            UIFactory.Place(rim.rectTransform, anchor, pos, size, pivot);
            // the rim is a whole rounded shape under the fill, so a see-through fill would show gold through it
            // and turn olive; keep the fill nearly opaque
            bg.a = Mathf.Max(bg.a, 0.93f);
            var fill = UIFactory.Image("Fill", rim.rectTransform, bg, UIFactory.Rounded);
            UIFactory.Stretch(fill.rectTransform, 3, 3, 3, 3);
            return rim.rectTransform;
        }

        void ControlIcon(RectTransform parent, float x, float y, float rot)
        {
            var bg = UIFactory.Image("Icon", parent, Gold, null);
            bg.sprite = UIFactory.Circle; bg.type = Image.Type.Simple; bg.raycastTarget = false;
            UIFactory.Place(bg.rectTransform, new Vector2(0f, 1f), new Vector2(90 + x, y), new Vector2(54, 54), new Vector2(0.5f, 0.5f));
            var icon = UIFactory.Image("Arrow", bg.rectTransform, PlumC, null);
            icon.sprite = HudArt.Chevron; icon.type = Image.Type.Simple; icon.raycastTarget = false;
            UIFactory.Stretch(icon.rectTransform, 12, 12, 12, 12);
            icon.rectTransform.localRotation = Quaternion.Euler(0, 0, rot);
        }

        Button AddMenuButton(Transform parent, string label, ref float y, Color bg, Color fg, System.Action action)
        {
            var b = UIFactory.Button(label, parent, label, new Vector2(620, 120), bg, fg, action, () => Clicked?.Invoke());
            UIFactory.Place((RectTransform)b.transform, new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(620, 120), new Vector2(0.5f, 0.5f));
            y -= 140f;
            return b;
        }

        Text StatRow(RectTransform parent, string label, float y)
        {
            var l = UIFactory.Label(label, parent, label, 42, new Color(1, 1, 1, 0.65f), TextAnchor.MiddleLeft, false);
            UIFactory.Place(l.rectTransform, new Vector2(0.5f, 1), new Vector2(-380, y), new Vector2(400, 60), new Vector2(0, 0.5f));
            var v = UIFactory.Label(label + "Value", parent, "0", 48, Cream, TextAnchor.MiddleRight, false);
            UIFactory.Place(v.rectTransform, new Vector2(0.5f, 1), new Vector2(380, y), new Vector2(400, 60), new Vector2(1, 0.5f));
            return v;
        }

        static void Show(CanvasGroup g, bool on)
        {
            g.gameObject.SetActive(on);
            g.alpha = on ? 1f : 0f;
            g.interactable = on;
            g.blocksRaycasts = on;
        }

        // ------------------------------------------------------------------ public API

        public void ShowTitle(int best)
        {
            Show(_title, true); Show(_hud, false); Show(_pause, false); Show(_over, false);
            _titleBest.text = best > 0 ? Strings.Get("best") + "  " + best : "";
            _bestBack.SetActive(best > 0);
            _title.alpha = 0f;
        }

        public void ShowRun()
        {
            Show(_title, false); Show(_hud, true); Show(_pause, false); Show(_over, false);
            _hintAlpha = 0; _hint.text = ""; _hintText = null;
            _lastTokens = -1; _kitePulse = 0f;
            _controlsT = 0f; _controlsInputs = 0;
            _controls.alpha = 0f;
            _controls.gameObject.SetActive(true);
            for (int i = 0; i < _popups.Length; i++) _popups[i].gameObject.SetActive(false);
        }

        public void ShowPause(bool on) => Show(_pause, on);

        public void ShowGameOver(int score, int distance, int tokens, int best, bool newBest)
        {
            Show(_over, true);
            _controlsT = -1f; _controls.gameObject.SetActive(false);
            _hintAlpha = 0; _hint.text = ""; _hintText = null;   // don't let a tutorial hint bleed through the card
            _overScore.text = score.ToString();
            _overDistance.text = distance + " m";
            _overTokens.text = tokens.ToString();
            _overBest.text = best.ToString();
            _overNewBest.gameObject.SetActive(newBest);
            _overT = 0f;
            _over.alpha = 0f;
        }

        public void UpdateHud(int score, int distance, int tokens, float windFraction)
        {
            _score.Set(score);
            _distance.Set(distance);
            _tokens.Set(tokens);
            if (tokens > _lastTokens && _lastTokens >= 0) _kitePulse = 1f;
            _lastTokens = tokens;
            bool wind = windFraction > 0f;
            if (_windRoot.gameObject.activeSelf != wind) _windRoot.gameObject.SetActive(wind);
            if (wind) _windRing.fillAmount = Mathf.Clamp01(windFraction);
        }

        public void SetBest(int best) => _best.Set(best);

        /// <summary>Fills the how-to-play rows for swipes or keys. Cheap to call every frame.</summary>
        public void SetControls(bool touch)
        {
            if (_controlsTouch == touch) return;
            _controlsTouch = touch;
            _controlRows[0].text = Strings.Get(touch ? "hint_lane" : "hint_lane_kb");
            _controlRows[1].text = Strings.Get(touch ? "hint_jump" : "hint_jump_kb");
            _controlRows[2].text = Strings.Get(touch ? "hint_slide" : "hint_slide_kb");
        }

        /// <summary>Counts a move while the card is up; after a few the player clearly has it, so it goes early.</summary>
        public void ControlsInput()
        {
            if (_controlsT > 1.2f) _controlsInputs++;
        }

        public void SetHint(string text)
        {
            if (text != null) _hintText = text;
            _hintAlpha = Mathf.MoveTowards(_hintAlpha, text != null ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        }

        public void Popup(string text, Color c)
        {
            var p = _popups[_popupNext];
            _popupT[_popupNext] = 0f;
            p.text = text;
            p.color = c;
            p.gameObject.SetActive(true);
            _popupNext = (_popupNext + 1) % _popups.Length;
        }

        public void SetToggles(bool muted, int quality, bool shake)
        {
            string s = Strings.Get(muted ? "sound_off" : "sound_on");
            string q = Strings.Get(quality == 1 ? "quality_high" : quality == 0 ? "quality_low" : "quality_auto");
            for (int i = 0; i < 2; i++)
            {
                UIFactory.ButtonLabel(_soundButtons[i]).text = s;
                UIFactory.ButtonLabel(_qualityButtons[i]).text = q;
            }
            UIFactory.ButtonLabel(_shakeButton).text = Strings.Get(shake ? "shake_on" : "shake_off");
        }

        public void SetFps(int fps)
        {
            bool on = ShowFps;
            if (_fps.gameObject.activeSelf != on) { _fps.gameObject.SetActive(on); _fpsDigits.Root.gameObject.SetActive(on); }
            if (on) _fpsDigits.Set(fps);
        }

        static void Outline(Text t)
        {
            var o = t.gameObject.AddComponent<UnityEngine.UI.Outline>();
            o.effectColor = new Color(0.12f, 0.05f, 0.2f, 0.6f);
            o.effectDistance = new Vector2(3, -3);
        }

        public void Tick(float dt)
        {
            // scale the menus down on short screens, e.g. a phone held in landscape
            float k = Mathf.Clamp(_safe.rect.height / 1750f, 0.5f, 1f);
            var ks = new Vector3(k, k, 1f);
            _titleTop.localScale = ks; _titleBottom.localScale = ks; _pauseCol.localScale = ks; _overCard.localScale = ks;
            if (_title.gameObject.activeSelf)
            {
                _title.alpha = Mathf.MoveTowards(_title.alpha, 1f, dt * 2.5f);
                float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
                _tapButton.rectTransform.localScale = Vector3.one * (1f + p * 0.04f);
            }
            if (_hud.gameObject.activeSelf)
            {
                var c = _hint.color; c.a = _hintAlpha; _hint.color = c;
                if (_controlsT >= 0f)
                {
                    // fade in, hold about 5 s (less once the player has made three moves), fade out
                    _controlsT += dt;
                    if (_controlsInputs >= 3 && _controlsT < 4.6f) _controlsT = 4.6f;
                    _controls.alpha = Mathf.Clamp01(_controlsT * 4f) * Mathf.Clamp01((5f - _controlsT) * 2.5f);
                    _controls.transform.localScale = new Vector3(k, k, 1f);
                    if (_controlsT >= 5f) { _controlsT = -1f; _controls.gameObject.SetActive(false); }
                }
                // pop the kite counter on each pickup, and keep the Kite Wind icon bobbing
                _kitePulse = Mathf.MoveTowards(_kitePulse, 0f, dt * 5f);
                float kp = 1f + 0.18f * _kitePulse * _kitePulse;
                _kiteIcon.rectTransform.localScale = new Vector3(kp, kp, 1f);
                _kiteIcon.rectTransform.localRotation = Quaternion.Euler(0, 0, 12f * _kitePulse * Mathf.Sin(Time.unscaledTime * 30f));
                if (_windRoot.gameObject.activeSelf)
                    _windRoot.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(Time.unscaledTime * 7f));
                if (_hintAlpha > 0f && _hintText != null && !ReferenceEquals(_hint.text, _hintText)) _hint.text = _hintText;
                for (int i = 0; i < _popups.Length; i++)
                {
                    var p = _popups[i];
                    if (!p.gameObject.activeSelf) continue;
                    _popupT[i] += dt;
                    float t = _popupT[i];
                    p.rectTransform.anchoredPosition = new Vector2(0, t * 140f);
                    float s = t < 0.12f ? Mathf.Lerp(0.6f, 1.15f, t / 0.12f) : Mathf.Lerp(1.15f, 1f, (t - 0.12f) * 5f);
                    p.rectTransform.localScale = Vector3.one * s;
                    var pc = p.color; pc.a = Mathf.Clamp01(1.6f - t * 1.6f); p.color = pc;
                    if (t > 1f) p.gameObject.SetActive(false);
                }
            }
            if (_over.gameObject.activeSelf)
            {
                _overT += dt;
                float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(_overT / 0.45f), 3f);
                _over.alpha = Mathf.Clamp01(_overT * 4f);
                _overCard.anchoredPosition = new Vector2(0, Mathf.Lerp(-1100f, 40f * k, e));
                if (_overNewBest.gameObject.activeSelf)
                    _overNewBest.rectTransform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f));
            }
        }

        public bool GameOverReady => _overT > 0.5f;
    }
}
