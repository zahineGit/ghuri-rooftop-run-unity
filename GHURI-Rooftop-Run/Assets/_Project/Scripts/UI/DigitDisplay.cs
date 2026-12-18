using UnityEngine;
using UnityEngine.UI;

namespace Ghuri
{
    /// <summary>
    /// A number shown as one Text per digit, fed from cached "0".."9" strings, so updating the HUD
    /// every frame allocates nothing (the design doc asks for 0 B of garbage per frame during a run).
    /// </summary>
    public class DigitDisplay
    {
        static readonly string[] Digits = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        readonly Text[] _cells;
        int _value = -1;
        public readonly RectTransform Root;

        public DigitDisplay(Transform parent, int maxDigits, int fontSize, Color color, TextAnchor align, string suffix = null)
        {
            Root = UIFactory.Rect("Digits", parent);
            float cw = fontSize * 0.6f;
            Root.sizeDelta = new Vector2(cw * maxDigits, fontSize * 1.2f);
            _suffix = suffix;
            _cells = new Text[maxDigits + (suffix != null ? 1 : 0)];
            bool left = align == TextAnchor.MiddleLeft || align == TextAnchor.UpperLeft || align == TextAnchor.LowerLeft;
            for (int i = 0; i < _cells.Length; i++)
            {
                var t = UIFactory.Label("D" + i, Root, "", fontSize, color);
                var r = t.rectTransform;
                // cell 0 is the most significant digit
                r.anchorMin = r.anchorMax = new Vector2(0, 0.5f);
                r.pivot = new Vector2(0, 0.5f);
                r.sizeDelta = new Vector2(cw, fontSize * 1.2f);
                r.anchoredPosition = new Vector2(i * cw, 0);
                _cells[i] = t;
            }
            _leftAligned = left;
        }

        readonly bool _leftAligned;
        readonly string _suffix;

        public void Set(int v)
        {
            if (v == _value) return;
            _value = v;
            if (v < 0) v = 0;
            int n = _cells.Length - (_suffix != null ? 1 : 0);
            int len = 1;
            for (int x = v; x >= 10; x /= 10) len++;
            if (len > n) { len = n; v = (int)Mathf.Pow(10, n) - 1; }
            // left aligned: digits occupy cells [0, len); right aligned: [n-len, n)
            int start = _leftAligned ? 0 : n - len;
            for (int i = 0; i < _cells.Length; i++) _cells[i].text = "";
            int val = v;
            for (int k = len - 1; k >= 0; k--)
            {
                _cells[start + k].text = Digits[val % 10];
                val /= 10;
            }
            if (_suffix != null) _cells[start + len].text = _suffix;
        }

        public void SetColor(Color c)
        {
            for (int i = 0; i < _cells.Length; i++) _cells[i].color = c;
        }
    }
}
