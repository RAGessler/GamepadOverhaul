using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GamepadOverhaul
{
    // The buttons beside the map and whatever is on the open pages, the game's or another mod's, one step at a time.
    internal static class Panels
    {
        internal static RectTransform Lit;
        private static GameObject lit;
        private static Vector2 where;
        private static VirtualMFD mfd;
        private static readonly Press press = new Press();
        private static readonly Repeat l = new Repeat(), r = new Repeat(), u = new Repeat(), d = new Repeat();

        internal static bool Open()
        {
            if (mfd == null) mfd = Object.FindFirstObjectByType<VirtualMFD>(FindObjectsInactive.Include);
            List<GameObject> all = Find();
            if (all.Count == 0) return false;
            press.Drop();
            GameObject first = all.Contains(lit) ? lit : all.FirstOrDefault(g => Words(g) == "TGT") ?? all[0];
            Light(first);
            return true;
        }
        internal static void Close() { Lit = null; }

        private static string Words(GameObject g) { TMP_Text t = g.GetComponentInChildren<TMP_Text>(); return t == null ? "" : t.text; }

        private static void Light(GameObject g)
        {
            lit = g;
            Lit = (RectTransform)g.transform;
            Reveal(Lit);
            where = Middle(Lit);
        }
        internal static Vector2 Middle(RectTransform t) { return t.TransformPoint(t.rect.center); }

        // The button with its name, which hangs out below it on the filters for vehicles.
        internal static Rect Whole(RectTransform t)
        {
            Rect all = t.rect;
            foreach (TMP_Text name in t.GetComponentsInChildren<TMP_Text>(false))
            {
                if (string.IsNullOrEmpty(name.text) || !name.enabled) continue;
                Bounds b = name.textBounds;
                if (b.size.x <= 0f || b.size.x > 5000f) continue; // not written yet
                Vector2 a = t.InverseTransformPoint(name.transform.TransformPoint(b.min)), z = t.InverseTransformPoint(name.transform.TransformPoint(b.max));
                all = Rect.MinMaxRect(Mathf.Min(all.xMin, a.x), Mathf.Min(all.yMin, a.y), Mathf.Max(all.xMax, z.x), Mathf.Max(all.yMax, z.y));
            }
            return all;
        }

        // Everything that answers to a click and can be seen, apart from the map itself.
        private static List<GameObject> Find()
        {
            var found = new List<GameObject>();
            if (mfd == null) return found;
            Canvas c = mfd.GetComponentInParent<Canvas>();
            Transform root = c != null ? c.rootCanvas.transform : mfd.transform;
            Transform map = SceneSingleton<DynamicMap>.i.mapBackground.transform;
            foreach (MonoBehaviour b in root.GetComponentsInChildren<MonoBehaviour>(false))
            {
                if (!(b is IPointerClickHandler) || !b.enabled || b is TMP_InputField || b is InputField || b is MapIcon || found.Contains(b.gameObject)) continue;
                Selectable s = b as Selectable;
                if (s != null && !s.IsInteractable()) continue;
                RectTransform t = b.transform as RectTransform;
                if (t == null || t.IsChildOf(map) || t.rect.width < 2f || !Shown(t)) continue;
                found.Add(b.gameObject);
            }
            return found;
        }
        private static bool Shown(RectTransform t)
        {
            foreach (CanvasGroup g in t.GetComponentsInParent<CanvasGroup>()) if (g.alpha < 0.05f || !g.interactable) return false;
            Vector2 at = Middle(t);
            if (t.GetComponentInParent<ScrollRect>() != null) return true; // scrolled to when it is its turn
            return at.x > 0f && at.y > 0f && at.x < Screen.width && at.y < Screen.height;
        }
        private static void Reveal(RectTransform t)
        {
            ScrollRect s = t.GetComponentInParent<ScrollRect>();
            if (s == null || s.content == null) return;
            RectTransform view = s.viewport != null ? s.viewport : (RectTransform)s.transform;
            Vector3 p = view.InverseTransformPoint(Middle(t));
            float half = t.rect.height / 2f, up = p.y + half - view.rect.yMax, down = view.rect.yMin - (p.y - half);
            if (s.vertical && up > 0f) s.content.anchoredPosition -= new Vector2(0f, up);
            else if (s.vertical && down > 0f) s.content.anchoredPosition += new Vector2(0f, down);
        }

        // False when there is nothing left to be on.
        internal static bool Tick()
        {
            float now = Time.unscaledTime;
            if (lit == null || !lit.activeInHierarchy)
            {
                List<GameObject> all = Find();
                if (all.Count == 0) return false;
                Light(all.OrderBy(g => (Middle((RectTransform)g.transform) - where).sqrMagnitude).First());
            }
            where = Middle(Lit);
            if (l.Fires(Pad.Left.Down, Pad.Left.Held, now)) Go(-1, 0);
            if (r.Fires(Pad.Right.Down, Pad.Right.Held, now)) Go(1, 0);
            if (u.Fires(Pad.Above.Down, Pad.Above.Held, now)) Go(0, 1);
            if (d.Fires(Pad.Below.Down, Pad.Below.Held, now)) Go(0, -1);
            press.Tick(Pad.Accept.Held, now, 0.4f);
            if (press.Tapped) Click(PointerEventData.InputButton.Left);
            if (press.HoldBegan) Click(PointerEventData.InputButton.Right); // a right click; on most target filters: only this one, see Filters.CanBeOnly
            return true;
        }

        private static void Go(int x, int y)
        {
            GameObject best = null;
            float least = float.MaxValue;
            MFDScreen page = lit.GetComponentInParent<MFDScreen>();
            Vector2 mine = Size(Lit);
            foreach (GameObject g in Find())
            {
                // Up and down stay on the page. Its side is the way out.
                if (g == lit || (y != 0 && g.GetComponentInParent<MFDScreen>() != page)) continue;
                RectTransform t = (RectTransform)g.transform;
                Vector2 way = Middle(t) - where, both = (Size(t) + mine) / 2f;
                float cost = Logic.Step(way.x, way.y, both.x, both.y, x, y);
                if (cost >= 0f && g.GetComponentInParent<MFDScreen>() != page) cost += Screen.height * 0.3f; // the rest of the row first
                if (cost >= 0f && cost < least) { least = cost; best = g; }
            }
            if (best != null) Light(best);
        }
        private static Vector2 Size(RectTransform t) { return Vector2.Scale(t.rect.size, t.lossyScale); }

        private static void Click(PointerEventData.InputButton button)
        {
            if (lit == null || EventSystem.current == null) return;
            PointerEventData e = new PointerEventData(EventSystem.current) { button = button, position = where, pressPosition = where, clickCount = 1 };
            GameObject g = lit;
            ExecuteEvents.Execute(g, e, ExecuteEvents.pointerEnterHandler); // the game's filter buttons only listen once pointed at
            ExecuteEvents.Execute(g, e, ExecuteEvents.pointerClickHandler);
            if (g != null) ExecuteEvents.Execute(g, e, ExecuteEvents.pointerExitHandler);
        }
    }
}
