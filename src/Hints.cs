using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GamepadOverhaul
{
    // One thing a button does now: the game's own picture of the button, and a word or two.
    internal sealed class Hint
    {
        internal string Before = "", Text;
        internal readonly List<Sprite> Pictures = new List<Sprite>();
        internal string Names = "";                      // for buttons the game has no picture of
        internal Hint(string text, params Pad.Key[] keys) { Text = text; foreach (Pad.Key k in keys) Take(Pad.Picture(k), Pad.Label(k)); }
        internal Hint(string text, Sprite picture, string name) { Text = text; Take(picture, name); }
        private void Take(Sprite p, string name) { if (p != null) Pictures.Add(p); else Names += (Names == "" ? "" : " / ") + name; }
        internal Hint Held(string word = "Hold") { Before = word; return this; }
        internal string Sign { get { return Before + "|" + Names + "|" + Text + "|" + string.Join(",", Pictures.Select(p => p.GetInstanceID().ToString()).ToArray()); } }
    }

    // A row or a column of them. It is only laid out again when something in it changes.
    internal sealed class HintBar
    {
        private readonly RectTransform root;
        private readonly Image back;
        private readonly bool plate;
        private readonly List<GameObject> parts = new List<GameObject>();
        private string sign = "";
        private const float Size = 34f, Letters = 24f, Pad0 = 14f;

        // With a plate it lies on a dark strip like the game's own panels, without one the letters have a dark edge.
        internal HintBar(string name, Vector2 corner, Vector2 at, bool onPlate)
        {
            root = Screens.Holder(name);
            root.anchorMin = root.anchorMax = root.pivot = corner;
            root.anchoredPosition = at;
            plate = onPlate;
            back = root.gameObject.AddComponent<Image>();
            back.raycastTarget = false;
            back.color = plate ? Screens.Dark : Color.clear;
        }
        internal RectTransform Place { get { return root; } }

        internal void Show(List<Hint> hints, bool column, Color colour)
        {
            bool on = hints != null && hints.Count > 0;
            if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
            if (!on) return;
            string now = column + colour.ToString() + string.Join(";", hints.Select(h => h.Sign).ToArray());
            if (now == sign) return;
            sign = now;
            foreach (GameObject g in parts) Object.Destroy(g);
            parts.Clear();

            float scale = Plugin.TextSize.Value, size = Size * scale, edge = plate ? Pad0 * scale : 0f, row = size + 8f * scale, x = edge, y = -edge, wide = 0f;
            foreach (Hint h in hints)
            {
                if (h.Before != "") x += Word(h.Before, x, y, size, colour * new Color(1f, 1f, 1f, 0.65f)) + 10f * scale;
                foreach (Sprite p in h.Pictures)
                {
                    Image i = Screens.Picture(root, Color.white);
                    i.sprite = p; i.preserveAspect = true;
                    float big = p.name.Contains("shoulder") ? size * 1.35f : size; // these are drawn small in their squares
                    Put(i.rectTransform, x, y + (big - size) / 2f, big, big);
                    x += big + 3f * scale;
                }
                if (h.Names != "") x += Word("[" + h.Names + "]", x, y, size, colour) + 3f * scale;
                x += 6f * scale;
                x += Word(h.Text, x, y, size, colour);
                wide = Mathf.Max(wide, x);
                if (column) { x = edge; y -= row; } else x += 26f * scale;
            }
            root.sizeDelta = new Vector2(wide + edge, (column ? -y - 8f * scale : size + edge) + edge);
        }
        private float Word(string s, float x, float y, float high, Color c)
        {
            TextMeshProUGUI t = Screens.Text(root, Letters, new Vector2(0f, 1f), !plate);
            t.alignment = TextAlignmentOptions.Left;
            t.text = s; t.color = c;
            float wide = t.GetPreferredValues(s).x;
            Put(t.rectTransform, x, y, wide, high);
            return wide;
        }
        private void Put(RectTransform t, float x, float y, float wide, float high)
        {
            parts.Add(t.gameObject);
            t.anchorMin = t.anchorMax = t.pivot = new Vector2(0f, 1f);
            t.anchoredPosition = new Vector2(x, y);
            t.sizeDelta = new Vector2(wide, high);
        }
    }
}
