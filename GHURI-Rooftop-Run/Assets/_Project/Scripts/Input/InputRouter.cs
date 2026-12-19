using UnityEngine;
using UnityEngine.EventSystems;

namespace Ghuri
{
    public enum GameCommand { None, Left, Right, Jump, Slide, Pause, Confirm }

    /// <summary>
    /// Turns swipes, mouse drags and keys into one set of game commands. A swipe fires the frame the finger
    /// has moved far enough rather than on release, which makes it feel much snappier. Commands sit in a
    /// short buffer so a press slightly too early still counts.
    /// </summary>
    public class InputRouter
    {
        struct Buffered { public GameCommand cmd; public float time; }

        readonly Buffered[] _queue = new Buffered[8];
        int _count;

        Vector2 _start;
        bool _tracking, _fired;
        int _fingerId = -1;
        float _downTime;

        public bool Holding { get; private set; }
        public bool TappedThisFrame { get; private set; }
        public bool AnyInputThisFrame { get; private set; }

        /// <summary>
        /// Whether the player is on a touch screen, so the instructions can say "swipe" or name keys.
        /// Starts from the platform guess, then follows whatever the player last used. An iPad reports
        /// itself as a desktop, but its first tap on the title screen flips this before the run starts.
        /// </summary>
        public bool UsingTouch { get; private set; }

        /// <summary>Test switch: show the touch instructions on a desktop.</summary>
        public void ForceTouch() => UsingTouch = true;

        /// <summary>Queues a command from code. The test autopilot drives the kid through this.</summary>
        public void Press(GameCommand c) => Push(c);

        // scales with screen size, with a floor so tiny screens don't fire on a wobble

        float SwipeThreshold => Mathf.Max(24f, Mathf.Min(Screen.width, Screen.height) * 0.045f);

        public InputRouter()
        {
            Input.simulateMouseWithTouches = false;
            Input.multiTouchEnabled = true;
            UsingTouch = Application.isMobilePlatform;
        }

        public void Tick()
        {
            TappedThisFrame = false;
            AnyInputThisFrame = false;
            ReadKeyboard();
            if (Input.touchCount > 0) ReadTouch();
            else ReadMouse();
        }

        void Push(GameCommand c)
        {
            AnyInputThisFrame = true;
            if (_count == _queue.Length)
            {
                // full, so drop the oldest; mashing shouldn't lose the newest press
                for (int i = 1; i < _count; i++) _queue[i - 1] = _queue[i];
                _count--;
            }
            _queue[_count++] = new Buffered { cmd = c, time = Time.unscaledTime };
        }

        /// <summary>Removes and returns the oldest command younger than maxAge, discarding stale ones on the way.</summary>
        public GameCommand Pop(float maxAge)
        {
            float now = Time.unscaledTime;
            while (_count > 0)
            {
                var b = _queue[0];
                for (int i = 1; i < _count; i++) _queue[i - 1] = _queue[i];
                _count--;
                if (now - b.time <= maxAge) return b.cmd;
            }
            return GameCommand.None;
        }

        /// <summary>Returns the oldest command younger than maxAge without consuming it. Stale ones are dropped.</summary>
        public GameCommand Peek(float maxAge)
        {
            float now = Time.unscaledTime;
            while (_count > 0 && now - _queue[0].time > maxAge)
            {
                for (int i = 1; i < _count; i++) _queue[i - 1] = _queue[i];
                _count--;
            }
            return _count > 0 ? _queue[0].cmd : GameCommand.None;
        }

        public void Clear() => _count = 0;

        void ReadKeyboard()
        {
            int before = _count;
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Push(GameCommand.Left);
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Push(GameCommand.Right);
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.Space)) Push(GameCommand.Jump);
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Push(GameCommand.Slide);
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) Push(GameCommand.Pause);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Push(GameCommand.Confirm);
            if (_count != before) UsingTouch = false;
            bool keyHold = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W);
            if (Input.touchCount == 0 && !Input.GetMouseButton(0)) Holding = keyHold;
        }

        static bool OverUI(int pointerId)
        {
            var es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject(pointerId);
        }

        void ReadTouch()
        {
            UsingTouch = true;
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began && !_tracking)
                {
                    if (OverUI(t.fingerId)) continue;
                    Begin(t.position, t.fingerId);
                }
                else if (_tracking && t.fingerId == _fingerId)
                {
                    if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary) Move(t.position);
                    else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) End(t.position);
                }
            }
            Holding = _tracking;
        }

        void ReadMouse()
        {
            if (Input.GetMouseButtonDown(0) && !_tracking)
            {
                if (!OverUI(-1)) Begin(Input.mousePosition, -1);
            }
            else if (_tracking && _fingerId == -1)
            {
                if (Input.GetMouseButton(0)) Move(Input.mousePosition);
                else End(Input.mousePosition);
            }
            if (_tracking && _fingerId == -1) Holding = true;
        }

        void Begin(Vector2 p, int id)
        {
            _tracking = true; _fired = false; _start = p; _fingerId = id; _downTime = Time.unscaledTime;
            AnyInputThisFrame = true;
        }

        void Move(Vector2 p)
        {
            if (_fired) return;
            var d = p - _start;
            if (d.magnitude < SwipeThreshold) return;
            _fired = true;
            if (Mathf.Abs(d.x) > Mathf.Abs(d.y)) Push(d.x > 0 ? GameCommand.Right : GameCommand.Left);
            else Push(d.y > 0 ? GameCommand.Jump : GameCommand.Slide);
        }

        void End(Vector2 p)
        {
            Move(p);
            // a short press that never became a swipe is a tap (starts the run from the title)
            if (!_fired && Time.unscaledTime - _downTime < 0.35f) TappedThisFrame = true;
            _tracking = false;
            _fingerId = -1;
            Holding = false;
        }
    }
}
