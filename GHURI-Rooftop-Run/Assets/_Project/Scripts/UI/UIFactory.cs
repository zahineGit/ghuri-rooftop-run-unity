using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ghuri
{
    /// <summary>Small helpers that build uGUI elements from code.</summary>
    public static class UIFactory
    {
        public static Font Font;
        static Sprite _rounded, _circle;

        public static Sprite Rounded
        {
            get
            {
                if (_rounded == null) _rounded = MakeRounded(64, 26);
                return _rounded;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (_circle == null) _circle = MakeRounded(64, 32);
                return _circle;
            }
        }

        // White rounded rect with the radius as its 9-slice border, so sliced Images keep round
        // corners at any size. With radius = size / 2 it comes out as a circle.
        static Sprite MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float a = Mathf.Clamp01(radius - d + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float b = radius;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform r, float l = 0, float b = 0, float rr = 0, float t = 0)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rr, -t);
            return r;
        }

        public static RectTransform Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot ?? anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        public static Image Image(string name, Transform parent, Color c, Sprite sprite = null)
        {
            var r = Rect(name, parent);
            var img = r.gameObject.AddComponent<Image>();
            img.color = c;
            if (sprite != null) { img.sprite = sprite; img.type = UnityEngine.UI.Image.Type.Sliced; }
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(string name, Transform parent, string text, int size, Color c, TextAnchor align = TextAnchor.MiddleCenter, bool shadow = true)
        {
            var r = Rect(name, parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.fontStyle = FontStyle.Bold;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            if (shadow)
            {
                var s = r.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0.12f, 0.05f, 0.2f, 0.55f);
                s.effectDistance = new Vector2(0, -4);
            }
            return t;
        }

        public static Button Button(string name, Transform parent, string label, Vector2 size, Color bg, Color fg, System.Action onClick, System.Action click)
        {
            var img = Image(name, parent, bg, Rounded);
            img.raycastTarget = true;
            var r = img.rectTransform;
            r.sizeDelta = size;
            var b = r.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { click?.Invoke(); onClick?.Invoke(); });
            var t = Label("Label", r, label, Mathf.RoundToInt(size.y * 0.36f), fg, TextAnchor.MiddleCenter, false);
            Stretch(t.rectTransform);
            r.gameObject.AddComponent<ButtonFx>();
            return b;
        }

        public static Text ButtonLabel(Button b) => b.GetComponentInChildren<Text>();
    }

    /// <summary>Squash on press and grow slightly on hover, so every button feels responsive.</summary>
    public class ButtonFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        float _target = 1f, _s = 1f;
        bool _hover;
        public void OnPointerDown(PointerEventData e) => _target = 0.92f;
        public void OnPointerUp(PointerEventData e) => _target = _hover ? 1.05f : 1f;
        public void OnPointerEnter(PointerEventData e) { _hover = true; _target = 1.05f; }
        public void OnPointerExit(PointerEventData e) { _hover = false; _target = 1f; }
        void OnDisable() { _s = _target = 1f; _hover = false; transform.localScale = Vector3.one; }
        void Update()
        {
            _s = Mathf.Lerp(_s, _target, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
            transform.localScale = new Vector3(_s, _s, 1f);
        }
    }

    /// <summary>
    /// On-screen touch button. It fires on finger-down like a game pad, since waiting for release
    /// feels laggy in a runner, and reports while held. Sliding the finger off counts as letting go.
    /// </summary>
    public class TouchPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public System.Action Down;
        public System.Action<bool> Held;
        bool _pressed;
        float _s = 1f, _glow;
        Graphic _bg;
        Color _bgColor;

        void Awake() { _bg = GetComponent<Graphic>(); if (_bg) _bgColor = _bg.color; }
        public void OnPointerDown(PointerEventData e) { _pressed = true; _glow = 1f; Down?.Invoke(); Held?.Invoke(true); }
        public void OnPointerUp(PointerEventData e) => Release();
        public void OnPointerExit(PointerEventData e) => Release();
        void Release() { if (!_pressed) return; _pressed = false; Held?.Invoke(false); }
        void OnDisable() { Release(); _s = 1f; _glow = 0f; transform.localScale = Vector3.one; if (_bg) _bg.color = _bgColor; }
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _s = Mathf.Lerp(_s, _pressed ? 0.88f : 1f, 1f - Mathf.Exp(-25f * dt));
            _glow = Mathf.MoveTowards(_glow, _pressed ? 0.6f : 0f, dt * 4f);
            transform.localScale = new Vector3(_s, _s, 1f);
            if (_bg) _bg.color = Color.Lerp(_bgColor, new Color(1f, 0.82f, 0.25f, 0.9f), _glow);
        }
    }

    /// <summary>Keeps its rect inside the device safe area, clear of notches and the home bar.</summary>
    public class SafeArea : MonoBehaviour
    {
        Rect _last;
        Vector2Int _lastSize;
        void Update()
        {
            var sa = Screen.safeArea;
            if (sa == _last && _lastSize.x == Screen.width && _lastSize.y == Screen.height) return;
            _last = sa; _lastSize = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var r = (RectTransform)transform;
            r.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            r.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }
}
