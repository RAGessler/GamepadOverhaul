using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CouchPilot
{
    // The menu where an aircraft is chosen, armed and fuelled, on a gamepad. A frame moves over everything a mouse could
    // click. What is framed counts as pointed at, so the game shows the same details as under a mouse.
    internal static class Hangar
    {
        internal static bool Active;
        internal static RectTransform Lit;
        internal static bool InList { get { return list != null; } }

        private static AircraftSelectionMenu menu;
        private static readonly Hand hand = new Hand();
        private static GameObject lit;
        private static readonly List<GameObject> hovered = new List<GameObject>();
        private static readonly List<RaycastResult> hits = new List<RaycastResult>();
        private static Vector2 where;
        private static TMP_Dropdown list;              // the one that is open
        private static bool wasOpen, hid, fresh;
        private static float lostAt = -1f, openedAt, clickedAt = -9f, flyUntil;
        private static readonly Repeat l = new Repeat(), r = new Repeat(), u = new Repeat(), d = new Repeat(), lb = new Repeat(), rb = new Repeat();
        private static int held;                       // the direction the stick or the D-pad is pushed

        private static readonly FieldInfo flyF = F(typeof(AircraftSelectionMenu), "flyButton"), donateF = F(typeof(AircraftSelectionMenu), "contributePanel"), donateB = F(typeof(AircraftSelectionMenu), "contributeButton"),
            planesF = F(typeof(AircraftSelectionMenu), "aircraftInventoryMenu"), buyF = F(typeof(AircraftInventoryMenu), "buyButton"), askF = F(typeof(AircraftInventoryMenu), "requestButton"),
            typeF = F(typeof(AircraftInventoryMenu), "selectedType"), buttonsF = F(typeof(AircraftInventoryMenu), "listAircraftButtons"),
            cargoF = F(typeof(WeaponSelector), "cargoManagerUI"), cargoB = F(typeof(WeaponSelector), "cargoButton"),
            angleF = F(typeof(CameraSelectionState), "orbitalAngle"), heightF = F(typeof(CameraSelectionState), "cameraHeight"), byHandF = F(typeof(CameraSelectionState), "manualViewMode");
        private static FieldInfo F(System.Type t, string name) { return AccessTools.Field(t, name); }

        [HarmonyPatch(typeof(AircraftSelectionMenu), "OnEnable")]
        private static class OpenPatch { private static void Postfix(AircraftSelectionMenu __instance) { menu = __instance; } }

        internal static void Leave()
        {
            Point(null);
            Active = false; Lit = null; lit = null; list = null; windowBefore = null; flyUntil = 0f;
            if (hid) { hid = false; CursorManager.ForceHidden(false); }
            if (GameManager.eventSystem != null) GameManager.eventSystem.sendNavigationEvents = PlayerSettings.controllerMenuNavigation;
        }

        internal static void Tick()
        {
            bool open = Plugin.HangarOn.Value && Pad.Ready && menu != null && menu.isActiveAndEnabled && !DynamicMap.mapMaximized && !Screens.Busy && EventSystem.current != null;
            if (open && !wasOpen) { hand.Start(!Pad.LastUsed); fresh = true; lostAt = -1f; openedAt = Time.unscaledTime; }
            wasOpen = open;
            if (!open) { if (Active) Leave(); return; }

            int way = Way();
            hand.Tick(way != 0 || Pad.Look.magnitude > 0.4f || Pad.A.Down || Pad.B.Down || Pad.Y.Down || Pad.LB.Down || Pad.RB.Down);
            if (hand.Mouse) { if (Active) Leave(); held = way; return; }
            Active = true;
            if (!hid) { hid = true; CursorManager.ForceHidden(true); }
            // The game's own stepping would move and press at the same time.
            EventSystem.current.sendNavigationEvents = false;
            if (EventSystem.current.currentSelectedGameObject != null) EventSystem.current.SetSelectedGameObject(null);

            Turn();
            WatchList();
            if (!Keep()) return;
            IntoWindow();
            // A bought aircraft can be flown a moment later, so that is where to go.
            GameObject fly = ((Button)flyF.GetValue(menu)).gameObject;
            if (Time.unscaledTime < flyUntil && Usable(fly)) { flyUntil = 0f; Light(fly); }
            where = Middle(Lit);

            float now = Time.unscaledTime;
            bool began = way != held;
            held = way;
            if (l.Fires(began && way == 4, way == 4, now)) Go(-1, 0);
            if (r.Fires(began && way == 2, way == 2, now)) Go(1, 0);
            if (u.Fires(began && way == 1, way == 1, now)) Go(0, 1);
            if (d.Fires(began && way == 3, way == 3, now)) Go(0, -1);
            if (lb.Fires(Pad.LB.Down, Pad.LB.Held && (InList || InRows), now)) Jump(-1);
            if (rb.Fires(Pad.RB.Down, Pad.RB.Held && (InList || InRows), now)) Jump(1);
            if (Pad.Y.Down && !InList) ToFly();
            if (Pad.A.Down) Click();
            else if (Pad.B.Down) Back();
        }

        // 1 up, 2 right, 3 down, 4 left, from the D-pad or the left stick.
        private static int Way()
        {
            if (Pad.Above.Held) return 1;
            if (Pad.Right.Held) return 2;
            if (Pad.Below.Held) return 3;
            if (Pad.Left.Held) return 4;
            Vector2 s = Pad.Move;
            if (s.magnitude < (held == 0 ? 0.6f : 0.45f)) return 0;
            return Mathf.Abs(s.x) > Mathf.Abs(s.y) ? (s.x > 0f ? 2 : 4) : (s.y > 0f ? 1 : 3);
        }

        // ---- what there is to go to ----

        private static Transform Root { get { return menu.GetComponentInParent<Canvas>().rootCanvas.transform; } }
        private static Vector2 Middle(RectTransform t) { return t.TransformPoint(t.rect.center); }
        private static Vector2 Size(RectTransform t) { return Vector2.Scale(t.rect.size, t.lossyScale); }

        private static List<GameObject> Find() { return InList ? Items() : Near().Where(g => Reachable((RectTransform)g.transform)).ToList(); }
        // Everything there is, also what is covered by something. Asking about that takes time, so only ask where it matters.
        private static List<GameObject> Near()
        {
            var found = new HashSet<GameObject>();
            // Unity keeps a list of all buttons, lists and sliders in use. Going through the whole screen instead, with
            // every icon of the map in it, takes a tenth of a second.
            Transform root = Root;
            foreach (Selectable x in Selectable.allSelectablesArray)
                if (x != null && !(x is Scrollbar) && !(x is TMP_InputField) && !(x is InputField) && x.name != "Blocker" && x.transform.IsChildOf(root)) found.Add(x.gameObject);
            foreach (IPointerClickHandler h in menu.GetComponentsInChildren<IPointerClickHandler>(false))
            {
                MonoBehaviour b = h as MonoBehaviour;
                if (b != null && b.enabled && !(b is TMP_InputField) && !(b is InputField) && b.name != "Blocker") found.Add(b.gameObject);
            }
            return found.Where(g => Usable(g) && g.transform is RectTransform && ((RectTransform)g.transform).rect.width > 2f).ToList();
        }
        private static bool Usable(GameObject g)
        {
            if (g == null || !g.activeInHierarchy) return false;
            Selectable s = g.GetComponent<Selectable>();
            return s == null || s.IsInteractable();
        }
        // Where a mouse click would land on it, or would after scrolling to it.
        private static bool Reachable(RectTransform t)
        {
            Vector2 at = Middle(t);
            ScrollRect s = t.GetComponentInParent<ScrollRect>();
            if (s != null)
            {
                RectTransform view = s.viewport != null ? s.viewport : (RectTransform)s.transform;
                if (!RectTransformUtility.RectangleContainsScreenPoint(view, at, null)) return t.IsChildOf(s.content);
            }
            hits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at }, hits);
            return hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(t);
        }
        private static List<GameObject> Items()
        {
            Transform box = list.transform.Find("Dropdown List");
            return box == null ? new List<GameObject>() : box.GetComponentsInChildren<Toggle>(false).Select(t => t.gameObject).ToList();
        }

        // ---- the frame ----

        private static void Light(GameObject g)
        {
            if (g == null) return;
            lit = g;
            Lit = (RectTransform)g.transform;
            ScrollTo(Lit);
            where = Middle(Lit);
            lostAt = -1f;
            Point(g);
        }

        // Tells the game what is pointed at, as a mouse would: the thing itself and everything it sits in.
        private static void Point(GameObject g)
        {
            if (EventSystem.current == null) { hovered.Clear(); return; }
            PointerEventData e = new PointerEventData(EventSystem.current) { position = where };
            foreach (GameObject old in hovered) if (old != null) ExecuteEvents.Execute(old, e, ExecuteEvents.pointerExitHandler);
            hovered.Clear();
            if (g == null) return;
            e.pointerEnter = g;
            for (Transform t = g.transform; t != null; t = t.parent) hovered.Add(t.gameObject);
            foreach (GameObject n in hovered.ToArray()) ExecuteEvents.Execute(n, e, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(g, e, ExecuteEvents.pointerMoveHandler); // places the hint
        }

        private static void ScrollTo(RectTransform t)
        {
            ScrollRect s = t.GetComponentInParent<ScrollRect>();
            if (s == null || s.content == null || !t.IsChildOf(s.content)) return;
            Canvas.ForceUpdateCanvases();
            RectTransform view = s.viewport != null ? s.viewport : (RectTransform)s.transform;
            Vector3 p = view.InverseTransformPoint(Middle(t));
            float half = t.rect.height / 2f, up = p.y + half - view.rect.yMax, down = view.rect.yMin - (p.y - half);
            if (up > 0f) s.content.anchoredPosition -= new Vector2(0f, up);
            else if (down > 0f) s.content.anchoredPosition += new Vector2(0f, down);
        }

        // The first frame, and a new one when what was framed is gone.
        private static bool Keep()
        {
            if (!fresh && Usable(lit)) { lostAt = -1f; return true; }
            // The game makes the aircraft buttons anew just after opening, so start when they are in place, or start over.
            if (Time.unscaledTime - openedAt < 1f) fresh = true;
            if (fresh && Time.unscaledTime - openedAt < 0.2f) return false;
            Button fly = (Button)flyF.GetValue(menu);
            if (fresh)
            {
                List<GameObject> all = Find();
                GameObject plane = Plane(), first = Usable(fly.gameObject) ? fly.gameObject : plane == null ? null : all.FirstOrDefault(g => g.transform.IsChildOf(plane.transform) || plane.transform.IsChildOf(g.transform));
                if (first == null || !all.Contains(first))
                {
                    if (Time.unscaledTime - openedAt < 2f) return false; // still being built
                    first = all.FirstOrDefault();
                    if (first == null) return false;
                }
                fresh = false;
                Light(first);
                return true;
            }
            if (lostAt < 0f) lostAt = Time.unscaledTime;
            if (Usable(fly.gameObject) && Buying) { Light(fly.gameObject); return true; } // not to "sell" next to it
            if (Time.unscaledTime - lostAt < (Buying ? 1.5f : 0.1f)) return false;
            GameObject near = (InList ? Items() : Near()).OrderBy(g => (Middle((RectTransform)g.transform) - where).sqrMagnitude).FirstOrDefault(g => InList || Reachable((RectTransform)g.transform));
            if (near == null) return false;
            Light(near);
            return true;
        }
        private static AircraftInventoryMenu Planes { get { return (AircraftInventoryMenu)planesF.GetValue(menu); } }
        private static bool Buying { get { return lit != null && (lit == ((Button)buyF.GetValue(Planes)).gameObject || lit == ((Button)askF.GetValue(Planes)).gameObject); } }
        private static GameObject Plane()
        {
            object type = typeF.GetValue(Planes);
            AircraftSelectionButton b = ((List<AircraftSelectionButton>)buttonsF.GetValue(Planes)).FirstOrDefault(x => x != null && (object)x.definition == type);
            return b == null ? null : b.gameObject;
        }

        private static void Go(int x, int y)
        {
            if (InList)
            {
                List<GameObject> items = Items();
                int n = items.IndexOf(lit) - y;
                if (y != 0 && n >= 0 && n < items.Count) Light(items[n]);
                return;
            }
            Slider s = lit.GetComponent<Slider>();
            if (s != null && x != 0)
            {
                s.value += x * (s.wholeNumbers ? 1f : (s.maxValue - s.minValue) * 0.05f);
                return;
            }
            Vector2 mine = Size(Lit);
            var costs = new List<KeyValuePair<float, GameObject>>();
            foreach (GameObject g in Near())
            {
                if (g == lit) continue;
                RectTransform t = (RectTransform)g.transform;
                Vector2 way = Middle(t) - where, both = (Size(t) + mine) / 2f;
                float cost = Logic.Step(way.x, way.y, both.x, both.y, x, y, y != 0);
                if (cost >= 0f) costs.Add(new KeyValuePair<float, GameObject>(cost, g));
            }
            foreach (KeyValuePair<float, GameObject> c in costs.OrderBy(c => c.Key))
                if (Reachable((RectTransform)c.Value.transform)) { Light(c.Value); return; }
        }

        // ---- the buttons ----

        private static void Click()
        {
            if (lit.GetComponent<Slider>() != null) return;
            clickedAt = Time.unscaledTime;
            // These two open a window. The frame goes into it.
            windowBefore = lit == ((Button)donateB.GetValue(menu)).gameObject || menu.GetComponentsInChildren<WeaponSelector>(false).Any(w => ((Button)cargoB.GetValue(w)).gameObject == lit) ? new HashSet<GameObject>(Near()) : null;
            if (Buying && !Usable(((Button)flyF.GetValue(menu)).gameObject)) flyUntil = Time.unscaledTime + 3f;
            PointerEventData e = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = where, pressPosition = where, clickCount = 1, pointerEnter = lit, pointerPress = lit };
            ExecuteEvents.Execute(lit, e, ExecuteEvents.pointerDownHandler);
            if (lit != null) ExecuteEvents.Execute(lit, e, ExecuteEvents.pointerUpHandler);
            if (lit != null) ExecuteEvents.Execute(lit, e, ExecuteEvents.pointerClickHandler);
        }

        // A list that opens takes the frame to the entry in force. One that closes gives it back.
        private static void WatchList()
        {
            if (list != null && !list.IsExpanded) { GameObject back = list.gameObject; list = null; if (back.activeInHierarchy) Light(back); }
            if (list != null || Time.unscaledTime > clickedAt + 1f) return;
            list = Selectable.allSelectablesArray.OfType<TMP_Dropdown>().FirstOrDefault(x => x.IsExpanded && x.transform.IsChildOf(Root));
            if (list == null) return;
            List<GameObject> items = Items();
            Light(items.FirstOrDefault(i => i.GetComponent<Toggle>().isOn) ?? items.FirstOrDefault());
        }

        private static HashSet<GameObject> windowBefore;
        private static void IntoWindow()
        {
            if (windowBefore == null || Time.unscaledTime < clickedAt + 0.15f) return;
            List<GameObject> all = Find().Where(g => !windowBefore.Contains(g)).OrderByDescending(g => Middle((RectTransform)g.transform).y).ToList();
            if (all.Count > 0) Light(all.FirstOrDefault(Scrolls) ?? all.FirstOrDefault(g => g.GetComponent<TMP_Dropdown>() != null) ?? all[0]);
            if (all.Count > 0 || Time.unscaledTime > clickedAt + 1f) windowBefore = null;
        }
        private static bool Scrolls(GameObject g) { ScrollRect s = g.GetComponentInParent<ScrollRect>(); return s != null && s.content != null && g.transform.IsChildOf(s.content); }
        internal static bool InRows { get { return Lit != null && !InList && Scrolls(lit); } }
        private static bool CargoOpen { get { return menu.GetComponentsInChildren<WeaponSelector>(false).Any(w => { var c = (CargoManagerUI)cargoF.GetValue(w); return c != null && c.gameObject.activeSelf; }); } }

        private static void Jump(int way)
        {
            if (InRows)
            {
                Transform rows = lit.GetComponentInParent<ScrollRect>().content;
                float x = where.x;
                List<GameObject> column = Near().Where(g => g.transform.IsChildOf(rows) && Mathf.Abs(Middle((RectTransform)g.transform).x - x) < 4f).OrderByDescending(g => Middle((RectTransform)g.transform).y).ToList();
                if (column.Count > 0) Light(column[Mathf.Clamp(column.IndexOf(lit) + way * 8, 0, column.Count - 1)]);
                return;
            }
            if (InList)
            {
                List<GameObject> items = Items();
                if (items.Count > 0) Light(items[Mathf.Clamp(items.IndexOf(lit) + way * 8, 0, items.Count - 1)]);
                return;
            }
            if (CargoOpen) return; // changing the aircraft now would throw the cargo away
            if (way > 0) Planes.NextAircraft(); else Planes.PreviousAircraft();
        }

        private static void ToFly()
        {
            GameObject fly = ((Button)flyF.GetValue(menu)).gameObject, buy = ((Button)buyF.GetValue(Planes)).gameObject, ask = ((Button)askF.GetValue(Planes)).gameObject;
            Light(new[] { fly, ask, buy }.FirstOrDefault(Usable));
        }

        private static void Back()
        {
            if (InList) { list.Hide(); return; }
            foreach (WeaponSelector w in menu.GetComponentsInChildren<WeaponSelector>(false))
            {
                CargoManagerUI cargo = (CargoManagerUI)cargoF.GetValue(w);
                if (cargo == null || !cargo.gameObject.activeSelf) continue;
                w.ManageCargo(); // the button that opened it closes it
                Light(((Button)cargoB.GetValue(w)).gameObject);
                return;
            }
            GameObject donate = (GameObject)donateF.GetValue(menu);
            if (donate.activeInHierarchy) { donate.SetActive(false); Light(((Button)donateB.GetValue(menu)).gameObject); return; }
            menu.ReturnToMap();
        }

        // The mouse turns the aircraft with the free look button held. The stick is too weak for what the game asks of a mouse.
        private static void Turn()
        {
            Vector2 s = Pad.Look;
            if (s.magnitude < 0.2f) return;
            CameraSelectionState c = SceneSingleton<CameraStateManager>.i.selectionState;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            byHandF.SetValue(c, true);
            angleF.SetValue(c, (float)angleF.GetValue(c) + s.x * 140f * dt);
            heightF.SetValue(c, Mathf.Clamp01((float)heightF.GetValue(c) + s.y * 0.8f * dt));
        }
    }
}
