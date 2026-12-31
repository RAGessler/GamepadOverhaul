using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NuclearOption.MissionEditorScripts.Buttons;
using NuclearOption.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GamepadOverhaul
{
    // The game's menus on a gamepad. A frame moves over everything a mouse could click. What is framed counts as pointed
    // at, so it looks as it does under a mouse and the game shows the same details. The game's own way, "selected", has
    // no colour of its own on most buttons: it glares on some, cannot be seen on others, and skips a few.
    // The menu where an aircraft is chosen and armed has some buttons more.
    internal static class Menus
    {
        internal static bool Active;
        internal static bool Showing;                  // a menu is up, whoever has it
        internal static bool Hangar { get { return Active && hangar; } }
        private static bool hangar;                   // the aircraft menu is up
        internal static RectTransform Lit;
        internal static bool InList { get { return list != null; } }

        private static AircraftSelectionMenu menu;
        private static readonly Hand hand = new Hand();
        private static GameObject lit;
        private static readonly List<GameObject> hovered = new List<GameObject>();
        private static readonly List<RaycastResult> hits = new List<RaycastResult>();
        private static Vector2 where;
        private static TMP_Dropdown list;              // the one that is open
        private static bool wasOpen, fresh;
        private static float lostAt = -1f, openedAt, clickedAt = -9f, boughtUntil;
        private static readonly Repeat l = new Repeat(), r = new Repeat(), u = new Repeat(), d = new Repeat(), lb = new Repeat(), rb = new Repeat();
        private static int held;                       // the direction the stick or the D-pad is pushed

        private static readonly FieldInfo flyF = F(typeof(AircraftSelectionMenu), "flyButton"), donateF = F(typeof(AircraftSelectionMenu), "contributePanel"), donateB = F(typeof(AircraftSelectionMenu), "contributeButton"),
            planesF = F(typeof(AircraftSelectionMenu), "aircraftInventoryMenu"), buyF = F(typeof(AircraftInventoryMenu), "buyButton"), askF = F(typeof(AircraftInventoryMenu), "requestButton"),
            typeF = F(typeof(AircraftInventoryMenu), "selectedType"), hangarsF = F(typeof(AircraftSelectionMenu), "noHangarsPanel"), buttonsF = F(typeof(AircraftInventoryMenu), "listAircraftButtons"),
            cargoF = F(typeof(WeaponSelector), "cargoManagerUI"), cargoB = F(typeof(WeaponSelector), "cargoButton"),
            angleF = F(typeof(CameraSelectionState), "orbitalAngle"), heightF = F(typeof(CameraSelectionState), "cameraHeight"), byHandF = F(typeof(CameraSelectionState), "manualViewMode");
        private static FieldInfo F(System.Type t, string name) { return AccessTools.Field(t, name); }

        [HarmonyPatch(typeof(AircraftSelectionMenu), "OnEnable")]
        private static class OpenPatch { private static void Postfix(AircraftSelectionMenu __instance) { menu = __instance; } }

        internal static void Leave()
        {
            LetGo(false);
            slider = null;
            Point(null);
            Active = false; Lit = null; lit = null; list = null; before = null; pressed = null; options = null; boughtUntil = 0f;
            if (GameManager.eventSystem != null) GameManager.eventSystem.sendNavigationEvents = PlayerSettings.controllerMenuNavigation;
        }

        internal static void Tick()
        {
            bool plane = menu != null && menu.isActiveAndEnabled;
            // Whenever the game wants a cursor, but for the map, which has its own controls, and the mission editor.
            bool open = ((Plugin.MenusOn.Value && PlayerSettings.controllerMenuNavigation) || (Active && Page.Open)) && Pad.Ready && EventSystem.current != null && (int)CursorManager.GetFlags() != 0 && !DynamicMap.mapMaximized
                && GameManager.gameState != GameState.Editor && !NuclearOption.MissionEditorScripts.InputFieldChecker.InsideInputField;
            if (open && (!wasOpen || plane != hangar)) { if (!wasOpen) hand.Start(!Pad.LastUsed); fresh = true; lostAt = -1f; openedAt = Time.unscaledTime; before = null; list = null; path.Clear(); last.Clear(); Rows.Clear(); telling = false; untilTold = null; if (!wasOpen) wish = null; }
            hangar = plane;
            bool was = wasOpen;
            Showing = open;
            wasOpen = open;
            if (!open) { if (Active) Leave(); return; }
            // The controls may be changing under our feet. The button the game is waiting for there must not press anything here.
            if (Controls.ScreenOpen && Time.unscaledTime > look) { look = Time.unscaledTime + 0.3f; Pad.Stale = true; }
            if (Controls.Asking) { asked = true; held = Way(); return; }
            if (asked) { if (Pad.Stick.GetAnyButton() || Way() != 0) { held = Way(); return; } asked = false; Pad.Stale = true; }
            if (!was) Pad.Stale = true;

            int way = Way();
            hand.Tick(way != 0 || Pad.Look.magnitude > 0.4f || Pad.Accept.Down || Pad.Second.Down || Pad.Back.Down || Pad.Y.Down || Pad.LB.Down || Pad.RB.Down);
            if (hand.Mouse) { if (Active) Leave(); held = way; return; }
            Active = true;
            // The game's own stepping would move and press at the same time.
            EventSystem.current.sendNavigationEvents = false;
            GameObject chosen = EventSystem.current.currentSelectedGameObject;
            if (chosen != null) { if (fresh) wish = chosen; EventSystem.current.SetSelectedGameObject(null); }

            if (Placer.On) { held = way; Placer.ByPad(); return; }
            if (hangar) Turn();
            WatchList();
            WatchOptions();
            ToCargo();
            Follow();
            if (hangar && !fresh) Tell();
            if (!Keep()) return;
            // A bought aircraft is there a moment later. Then on to arming it, unless the player has gone elsewhere since.
            if (hangar && Time.unscaledTime < boughtUntil && Owned) { boughtUntil = 0f; if (Buying) Light(Arms()); }
            where = Middle(Lit);

            float now = Time.unscaledTime;
            bool began = way != held;
            held = way;
            if (Slide(began, way, now)) return;
            if (Carry(began && way != 0, now)) return;
            if (l.Fires(began && way == 4, way == 4, now)) Go(-1, 0);
            if (r.Fires(began && way == 2, way == 2, now)) Go(1, 0);
            if (u.Fires(began && way == 1, way == 1, now)) Go(0, 1);
            if (d.Fires(began && way == 3, way == 3, now)) Go(0, -1);
            if (lb.Fires(Pad.LB.Down, Pad.LB.Held && (InList || InRows), now)) Jump(-1);
            if (rb.Fires(Pad.RB.Down, Pad.RB.Held && (InList || InRows), now)) Jump(1);
            if (hangar && Pad.Y.Down && !InList && telling) { }
            else if (hangar && Pad.Y.Down && !InList) { if (!Donating) FlyNow(); else if (Give()) return; }
            else if (Donating && GiveOn(way != 0 || Pad.Accept.Down || Pad.Back.Down, now)) return;
            if (OnPlane && Pad.Details.Down) { details = !details; Point(lit); }
            if (!hangar && !InList)
            {
                if (Begin(way != 0 || Pad.Accept.Down || Pad.Back.Down || Pad.Details.Down, now)) return;
                Customize(way != 0 || Pad.Accept.Down || Pad.Back.Down || Pad.Y.Down, now);
            }
            if (Pad.Accept.Down) Click();
            else if (Pad.Back.Down) Back();
        }

        // Starts the mission the frame is on, or the one picked if it is elsewhere, in one press. Not picked yet, it is picked
        // first, or the game would start the one picked before. True once it is pressed.
        private static float beginUntil;
        private static GameObject beginning;           // the mission that is being picked for it
        private static GameObject Starting() { return Near().FirstOrDefault(g => Starts(g) && Usable(g) && Reachable((RectTransform)g.transform)); }
        private static bool Begin(bool other, float now)
        {
            if (Pad.Y.Down)
            {
                beginUntil = 0f;
                if (IsMission(lit) && !Picked(lit))
                {
                    if (Object.FindFirstObjectByType<CustomizeMissionMenu>() == null) return false;
                    Click();
                    beginning = lit; beginUntil = now + 2f;
                    return false;
                }
                return Press(Starting());
            }
            if (other) beginUntil = 0f;
            if (now > beginUntil || before != null || lit != beginning || !Picked(lit)) return false;
            GameObject start = Starting();
            if (start == null) return false;
            beginUntil = 0f;
            return Press(start);
        }
        private static bool Press(GameObject g)
        {
            if (g == null) return false;
            Light(g);
            Click();
            return true;
        }

        // The page to change a mission before starting it, straight from the list. Not picked yet, the mission is picked first,
        // as the game's button is about the one picked. Closing the page leads back to the mission.
        private static float customUntil;
        private static bool IsMission(GameObject g) { return g != null && Kind(g) == "MissionSelectItem"; }
        private static GameObject Customizing() { return Near().FirstOrDefault(g => Words(g).Contains("customize mission") && Usable(g) && Reachable((RectTransform)g.transform)); }
        private static void Customize(bool other, float now)
        {
            if (Pad.Details.Down)
            {
                if (IsMission(lit) && !Picked(lit)) { if (Object.FindFirstObjectByType<CustomizeMissionMenu>() != null) { Click(); customUntil = now + 2f; } return; }
                customUntil = now;
            }
            else if (other) customUntil = 0f;
            // The mission just picked has to be there first.
            if (now > customUntil || before != null || !(Pad.Details.Down || (IsMission(lit) && Picked(lit)))) return;
            GameObject open = Customizing(), from = lit;
            if (open == null) return;
            customUntil = 0f;
            Light(open);
            Click();
            opener = from;
        }

        private static float look;
        private static bool asked;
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

        // The window to donate is up. Nothing beside it counts then.
        internal static bool Donating { get { return Hangar && menu != null && ((GameObject)donateF.GetValue(menu)).activeInHierarchy; } }
        // The game says that all hangars are in use. Nothing beside that counts until it is put away, which X and B both do.
        internal static bool Told { get { return Hangar && Okay != null; } }
        private static GameObject Okay
        {
            get
            {
                GameObject box = menu == null ? null : (GameObject)hangarsF.GetValue(menu);
                Button b = box == null || !box.activeInHierarchy ? null : box.GetComponentInChildren<Button>(false);
                return b != null && b.IsInteractable() ? b.gameObject : null;
            }
        }
        private static bool telling;
        private static GameObject untilTold;           // where the frame was before, to go back to
        private static void Tell()
        {
            GameObject ok = Okay;
            if (ok != null && !telling) { telling = true; untilTold = lit; if (InList) list.Hide(); slider = null; Light(ok); }
            else if (ok == null && telling) { telling = false; if (untilTold != null && Usable(untilTold)) Light(untilTold); untilTold = null; }
        }
        private static readonly FieldInfo[] confirms = { F(typeof(ContributeToFaction), "contributeConfirm"), F(typeof(ContributeToFaction), "giveVehicleConfirm"), F(typeof(ContributeToFaction), "giveAirframesConfirm") };
        private static GameObject Fly { get { return ((Button)flyF.GetValue(menu)).gameObject; } }
        private static Vector2 Middle(RectTransform t) { return OnScreen(t, Seen(t).center); }
        // The part of it that can be seen. With custom cargo chosen, the game puts the button to manage it on top of the
        // list of weapons, all but the arrow. The arrow is where a mouse opens the list then.
        internal static Rect Seen(RectTransform t)
        {
            Rect all = t.rect;
            Button over = Over(t);
            if (over == null) return all;
            RectTransform b = (RectTransform)over.transform;
            float right = t.InverseTransformPoint(b.TransformPoint(b.rect.max)).x;
            if (right > all.xMin && right < all.xMax - 4f) all.xMin = right;
            return all;
        }
        private static Button Over(RectTransform t)
        {
            WeaponSelector w = !hangar || t.GetComponent<TMP_Dropdown>() == null ? null : t.GetComponentInParent<WeaponSelector>();
            Button b = w == null ? null : (Button)cargoB.GetValue(w);
            return b != null && b.isActiveAndEnabled && b.transform != t ? b : null;
        }
        internal static Vector2 OnScreen(RectTransform t, Vector2 p)
        {
            Canvas c = t.GetComponentInParent<Canvas>();
            c = c == null ? null : c.rootCanvas;
            return RectTransformUtility.WorldToScreenPoint(c == null || c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera, t.TransformPoint(p));
        }
        private static Vector2 Size(RectTransform t) { Rect r = Seen(t); Vector2 s = OnScreen(t, r.max) - OnScreen(t, r.min); return new Vector2(Mathf.Abs(s.x), Mathf.Abs(s.y)); }

        private static List<GameObject> Find() { return InList ? Items() : Near().Where(g => Reachable((RectTransform)g.transform)).ToList(); }
        // Everything there is, also what is covered by something. Asking about that takes time, so only ask where it matters.
        private static List<GameObject> Near()
        {
            // Unity keeps a list of all buttons, lists and sliders in use. Things that are clicked without being one of
            // those are looked for in the menus, but not on the map, which has thousands.
            var found = new HashSet<GameObject>();
            Transform root = Options != null ? Options.transform : hangar ? Told ? ((GameObject)hangarsF.GetValue(menu)).transform : Donating ? ((GameObject)donateF.GetValue(menu)).transform : menu.GetComponentInParent<Canvas>().rootCanvas.transform : null;
            foreach (Selectable x in Selectable.allSelectablesArray)
                if (x != null && Counts(x) && (root == null || x.transform.IsChildOf(root))) found.Add(x.gameObject);
            if (Options != null) Clickable(root, found);
            else if (hangar) Clickable(Donating || Told ? root : menu.transform, found);
            else foreach (GraphicRaycaster r in Object.FindObjectsByType<GraphicRaycaster>(FindObjectsSortMode.None))
            {
                Canvas c = r.GetComponent<Canvas>();
                if (!r.isActiveAndEnabled || c == null || !c.enabled || !c.isRootCanvas) continue;
                if (c.GetComponentInChildren<DynamicMap>(true) == null) Clickable(c.transform, found);
                else foreach (Transform t in c.transform) if (t.gameObject.activeInHierarchy && t.GetComponentInChildren<DynamicMap>(true) == null) Clickable(t, found);
            }
            return found.Where(g => (Usable(g) || Picked(g)) && g.transform is RectTransform && ((RectTransform)g.transform).rect.width > 2f).ToList();
        }
        private static void Clickable(Transform under, HashSet<GameObject> found)
        {
            foreach (IPointerClickHandler h in under.GetComponentsInChildren<IPointerClickHandler>(false))
            {
                MonoBehaviour b = h as MonoBehaviour;
                if (b != null && b.enabled && Counts(b) && !(b is MapIcon)) found.Add(b.gameObject);
            }
        }
        // Text boxes need a keyboard, and the sheets behind a list or a window only close it, which B does.
        private static bool Counts(MonoBehaviour b) { return !(b is Scrollbar) && !(b is TMP_InputField) && !(b is InputField) && b.GetType().Name != "ModalBackground" && b.name != "Blocker"; }
        private static bool Usable(GameObject g)
        {
            if (g == null || !g.activeInHierarchy) return false;
            Selectable s = g.GetComponent<Selectable>();
            return s == null || (s.enabled && s.IsInteractable());
        }
        // The one in force of a set of tabs or a list: the game switches it off, because pressing it again does nothing.
        // The frame may still stand on it, or it would skip a place each time it passes.
        private static bool Picked(GameObject g)
        {
            if (hangar || g == null || !g.activeInHierarchy || g.transform.parent == null) return false;
            Selectable s = g.GetComponent<Selectable>();
            if (s == null || !s.enabled || s.interactable) return false;
            int on = 0;
            foreach (Transform t in g.transform.parent)
            {
                if (t == g.transform || !t.gameObject.activeInHierarchy || Kind(t.gameObject) != Kind(g)) continue;
                if (!Usable(t.gameObject)) return false; // more than one is off, so off means something else
                on++;
            }
            return on > 0;
        }
        private static string Kind(GameObject g) { return g.name.Split('(')[0].Trim(); }
        private static bool SameSet(GameObject a, GameObject b) { return a.transform.parent == b.transform.parent && Kind(a) == Kind(b); }
        // Where a mouse click would land on it, or would after scrolling to it.
        private static bool Reachable(RectTransform t)
        {
            Vector2 at = Middle(t);
            ScrollRect s = t.GetComponentInParent<ScrollRect>();
            if (s != null)
            {
                RectTransform view = s.viewport != null ? s.viewport : (RectTransform)s.transform;
                if (!view.rect.Contains(view.InverseTransformPoint(t.TransformPoint(t.rect.center)))) return t.IsChildOf(s.content);
            }
            hits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at }, hits);
            // The box with a hint goes wherever the pointer goes, so what it covers now can be reached all the same.
            for (int i = 0; i < hits.Count; i++) if (hits[i].gameObject.GetComponentInParent<HoverText>() == null) return hits[i].gameObject.transform.IsChildOf(t);
            return false;
        }
        // The game draws an open list far above everything else.
        internal static int ListLayer { get { Transform box = list == null ? null : list.transform.Find("Dropdown List"); Canvas c = box == null ? null : box.GetComponent<Canvas>(); return c == null ? 0 : c.sortingOrder; } }
        private static List<GameObject> Items()
        {
            Transform box = list.transform.Find("Dropdown List");
            return box == null ? new List<GameObject>() : box.GetComponentsInChildren<Toggle>(false).Select(t => t.gameObject).ToList();
        }

        // ---- the frame ----

        // For a page that puts something new in the place of what was pressed. Gone without a word, that looks like a window closing.
        internal static void Onto(GameObject g) { if (Active && Usable(g)) { Light(g); put = g; } }
        private static GameObject put;           // where a page has put the frame itself
        private static void Light(GameObject g)
        {
            if (g == null) return;
            lit = g;
            Lit = (RectTransform)g.transform;
            onPlane = OnPlane; onSlot = hangar && !InList && !CargoOpen && g.GetComponentInParent<WeaponSelector>() != null;
            spot = Middle(Lit);
            if (g.transform.parent != null) last[g.transform.parent] = g;
            ScrollTo(Lit);
            where = Middle(Lit);
            lostAt = -1f;
            if (hangar && !InList && !Donating && !telling) Rows.Visit(g, where);
            Point(g);
        }

        // ---- what the buttons do now, for the hints ----

        internal static float PressedAt { get { return clickedAt; } }
        private static bool canLeave, canStart, canCustomize;        // looked up now and then: going through all buttons takes time
        private static float lookAt;
        private static GameObject lookedFor;
        internal static List<Hint> Hints()
        {
            var h = new List<Hint>();
            if (Controls.Asking) return h;
            if (Placer.On) return Placer.Hints();
            if (Told) { h.Add(new Hint("Close", Pad.Accept, Pad.Back)); return h; }
            if (Sliding) { h.Add(new Hint("Fine", Pad.Left, Pad.Right)); h.Add(new Hint("Coarse", Pad.LB, Pad.RB)); h.Add(new Hint("Done", Pad.Accept)); h.Add(new Hint("Undo", Pad.Back)); return h; }
            if (InList) { h.Add(new Hint("Choose", Pad.Accept)); h.Add(new Hint("Close", Pad.Back)); if (Items().Count > 8) h.Add(new Hint("Jump", Pad.LB, Pad.RB)); return h; }
            if (Carrying) { h.Add(new Hint("Move", Pad.CrossPicture, "D-PAD")); h.Add(new Hint("Drop", Pad.Accept).Held("Let go")); h.Add(new Hint("Cancel", Pad.Back)); return h; }
            if (Movable) { h.Add(new Hint("Remove", Pad.Accept)); h.Add(new Hint("Move", Pad.Accept).Held()); h.Add(new Hint("Back", Pad.Back)); return h; }
            if (Options != null) { h.Add(new Hint("Select", Pad.Accept)); h.Add(new Hint("Close", Pad.Back)); return h; }
            h.Add(new Hint(OnSlider ? "Adjust" : lit != null && lit.GetComponent<RightClickDropdownMenuTrigger>() != null ? "Options" : "Select", Pad.Accept));
            if (Hangar)
            {
                h.Add(new Hint("Back", Pad.Back));
                if (Donating) { if (Unpicked != null || Usable(Confirm)) h.Add(new Hint("Donate", Pad.Y)); return h; }
                h.Add(new Hint(InRows ? "Jump" : "Aircraft", Pad.LB, Pad.RB));
                h.Add(new Hint("Turn", Pad.StickPicture, "R-STICK"));
                if (OnPlane) h.Add(new Hint("Details", Pad.Details));
                int f = Flight;
                if (f != 0) h.Add(new Hint(f == 1 ? "Fly now" : "Get this aircraft", Pad.Y));
                return h;
            }
            if (lookedFor != lit || Time.unscaledTime > lookAt)
            {
                lookedFor = lit; lookAt = Time.unscaledTime + 0.5f;
                List<GameObject> all = Near();
                canLeave = path.Count > 0 || Controls.ScreenOpen || all.Any(g => WayOut(g, all) > 0 && !SameKinds(g, all) && Reachable((RectTransform)g.transform));
                bool toPick = IsMission(lit) && !Picked(lit), pickable = toPick && Object.FindFirstObjectByType<CustomizeMissionMenu>() != null;
                canStart = toPick ? pickable : Starting() != null;
                canCustomize = toPick ? pickable : Customizing() != null;
            }
            if (canLeave) h.Add(new Hint("Back", Pad.Back));
            else if (GameplayUI.GameIsPaused && NuclearOption.UI.LeaderboardMenu.IsOpen()) h.Add(new Hint("Resume", Pad.Back));
            if (canStart) h.Add(new Hint("Start mission", Pad.Y));
            if (canCustomize) h.Add(new Hint("Customize", Pad.Details));
            if (InRows) h.Add(new Hint("Jump", Pad.LB, Pad.RB));
            return h;
        }

        // Where the frame was last in each column, to come back to.
        private static readonly Dictionary<Transform, GameObject> last = new Dictionary<Transform, GameObject>();
        private static bool details;
        private static readonly FieldInfo hintF = F(typeof(ShowHoverText), "hover");
        internal static bool OnPlane { get { return hangar && lit != null && !InList && lit.GetComponentInParent<AircraftSelectionButton>() != null; } }

        // Tells the game what is pointed at, as a mouse would: the thing itself and everything it sits in.
        private static void Point(GameObject g)
        {
            if (EventSystem.current == null) { hovered.Clear(); return; }
            PointerEventData e = new PointerEventData(EventSystem.current) { position = where };
            // The hint about a column of vehicles goes beside the list, not over the next ones.
            if (g != null && Donating) e.position = OnScreen((RectTransform)g.transform, new Vector2(((RectTransform)g.transform).rect.xMax, ((RectTransform)g.transform).rect.center.y));
            foreach (GameObject old in hovered) if (old != null) ExecuteEvents.Execute(old, e, ExecuteEvents.pointerExitHandler);
            hovered.Clear();
            if (g == null) return;
            e.pointerEnter = g;
            for (Transform t = g.transform; t != null; t = t.parent) hovered.Add(t.gameObject);
            foreach (GameObject n in hovered.ToArray()) ExecuteEvents.Execute(n, e, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(g, e, ExecuteEvents.pointerMoveHandler); // places the hint
            // A mouse passes over an aircraft or moves aside, but the frame always stays on one, and the hint would hide its neighbours.
            if (OnPlane && !details) foreach (ShowHoverText t in g.GetComponentsInParent<ShowHoverText>())
            {
                HoverText hint = hintF.GetValue(t) as HoverText;
                if (hint != null) hint.Hide(t);
            }
            Tone(g);
        }

        // On some buttons the game's own highlight is as white as the word on it, under a mouse too. Those get a little
        // brighter instead, so that they can still be read.
        private static void Tone(GameObject g)
        {
            Selectable s = g.GetComponent<Selectable>();
            Graphic picture = s == null || s.transition != Selectable.Transition.ColorTint ? null : s.targetGraphic;
            Graphic word = (Graphic)g.GetComponentInChildren<TMP_Text>() ?? g.GetComponentInChildren<Text>();
            if (picture == null || word == null || picture == word) return;
            Color lit = s.colors.highlightedColor * s.colors.colorMultiplier, calm = s.colors.normalColor * s.colors.colorMultiplier;
            if (Logic.Legible(Bright(word.color), Bright(lit * picture.color))) return;
            Color mild = Color.Lerp(calm, lit, 0.25f);
            if (!Logic.Legible(Bright(word.color), Bright(mild * picture.color))) mild = calm;
            picture.CrossFadeColor(mild, 0.05f, true, true);
        }
        // As seen in front of the dark the menus have behind them.
        private static float Bright(Color c) { Color l = c.linear; return (0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b) * c.a + 0.02f * (1f - c.a); }

        private static void ScrollTo(RectTransform t)
        {
            ScrollRect s = t.GetComponentInParent<ScrollRect>();
            if (s == null || s.content == null || !t.IsChildOf(s.content)) return;
            Canvas.ForceUpdateCanvases();
            RectTransform view = s.viewport != null ? s.viewport : (RectTransform)s.transform;
            Vector3 p = view.InverseTransformPoint(t.TransformPoint(t.rect.center));
            float half = t.rect.height / 2f, up = p.y + half - view.rect.yMax, down = view.rect.yMin - (p.y - half);
            if (up > 0f) s.content.anchoredPosition -= new Vector2(0f, up);
            else if (down > 0f) s.content.anchoredPosition += new Vector2(0f, down);
        }

        // The first frame, and a new one when what was framed is gone.
        private static bool Keep()
        {
            if (!fresh && (Usable(lit) || Picked(lit))) { lostAt = -1f; return true; }
            // The game makes the aircraft buttons anew just after opening, so start when they are in place, or start over.
            if (hangar && Time.unscaledTime - openedAt < 1f) fresh = true;
            if (fresh && Time.unscaledTime - openedAt < (hangar ? 0.2f : 0.05f)) return false;
            if (fresh)
            {
                List<GameObject> all = Find();
                GameObject first = null;
                if (hangar)
                {
                    GameObject plane = Plane();
                    first = plane == null ? null : all.FirstOrDefault(g => g.transform.IsChildOf(plane.transform) || plane.transform.IsChildOf(g.transform));
                    if ((first == null || !all.Contains(first)) && Time.unscaledTime - openedAt < 2f) return false; // still being built
                }
                if (!hangar && wish != null && all.Contains(wish)) first = wish; // where the game itself starts
                if (first == null || !all.Contains(first)) first = Choose(all);
                wish = null;
                if (first == null) return false;
                fresh = false;
                Light(first);
                return true;
            }
            if (lostAt < 0f) lostAt = Time.unscaledTime;
            if (before != null && Time.unscaledTime < clickedAt + 1f) return false; // something is opening
            if (hangar && !Donating && Buying && Owned) { GameObject arms = Arms(); if (arms != null) { Light(arms); return true; } } // not to "sell" next to it
            // Another aircraft has other places for weapons, made anew. The frame waits for them instead of going elsewhere.
            if (hangar && !Donating && !InList && !CargoOpen && (onPlane || onSlot) && Time.unscaledTime - lostAt < 1f)
            {
                GameObject same = Near().Where(g => onPlane ? IsPlane(g) : IsSlot(g)).OrderBy(g => (Middle((RectTransform)g.transform) - spot).sqrMagnitude).FirstOrDefault(g => Reachable((RectTransform)g.transform));
                if (same == null || Time.unscaledTime - lostAt < 0.1f) return false;
                Vector2 place = spot;
                Light(same);
                spot = place; // so that going through several aircraft does not wander off
                return true;
            }
            if (Time.unscaledTime - lostAt < (hangar && Buying ? 1.5f : 0.1f)) return false;
            if (!InList && !hangar && clickedName != null && Time.unscaledTime < clickedAt + 2f && (clicked == null || (clicked == lit && lit.activeInHierarchy)))
            {
                // Made anew when pressed: the one with the same name.
                GameObject again = Twin();
                clickedName = null; clicked = null;
                if (again != null) { Light(again); return true; }
            }
            if (Donating && !InList)
            {
                // Its pages take each other's place, so on to the first thing on the new one.
                GameObject on = Choose(Find());
                if (on == null) return false;
                before = null;
                Light(on);
                return true;
            }
            if (Controls.ScreenOpen)
            {
                List<GameObject> all = Near();
                GameObject cell = Controls.Remembered(all);
                if (cell != null && Reachable((RectTransform)cell.transform)) { Light(cell); return true; }
                cell = Choose(all.Where(g => Reachable((RectTransform)g.transform)));
                if (cell == null) return false;
                Light(cell);
                return true;
            }
            if (home != null && Time.unscaledTime < homeUntil && (Usable(home) || Picked(home)) && Reachable((RectTransform)home.transform)) { GameObject g = home; home = null; Light(g); return true; }
            home = null;
            while (!InList && path.Count > 0) // a window has closed: back to what opened it
            {
                Window w = path[path.Count - 1];
                // The main menu is made anew after the settings. Then it is the button with the same name.
                GameObject from = w.Opener != null ? w.Opener : Near().FirstOrDefault(g => Words(g) == w.Name);
                if ((from == null || !(Usable(from) || Picked(from)) || !Reachable((RectTransform)from.transform)) && Time.unscaledTime - lostAt < 1.5f) return false; // still closing
                Plugin.Log.LogDebug("window closed, back to " + (from == null ? "nothing" : from.name) + " for " + w.Name);
                path.RemoveAt(path.Count - 1);
                if ((Usable(from) || Picked(from)) && Reachable((RectTransform)from.transform)) { Light(from); return true; }
            }
            GameObject near = (InList ? Items() : Near()).OrderBy(g => (Middle((RectTransform)g.transform) - where).sqrMagnitude).FirstOrDefault(g => InList || Reachable((RectTransform)g.transform));
            if (near == null) return false;
            Light(near);
            return true;
        }

        // Where to start in a menu or pop-up: furthest up, then furthest left, but not on something that cannot be undone. With a mission picked, on starting it.
        private static GameObject Choose(IEnumerable<GameObject> from)
        {
            return from.OrderBy(g => Controls.IsCell(g) ? 0 : 1).ThenBy(g => Starts(g) ? 0 : Final(g) ? 2 : 1).ThenByDescending(g => Mathf.Round(Middle((RectTransform)g.transform).y / 20f)).ThenBy(g => Middle((RectTransform)g.transform).x).FirstOrDefault();
        }
        private static readonly string[] final = { "leave", "end game", "sell", "quit", "exit", "restart", "confirm", "kick", "delete", "remove", "reset", "clear", "yes" };
        private static bool Final(GameObject g) { string w = Words(g); return final.Any(w.Contains); }
        // Not "restart mission", which would throw away the one under way.
        private static bool Starts(GameObject g) { string w = Words(g); return w.Contains("start mission") && !w.Contains("restart"); }
        private static string Words(GameObject g)
        {
            TMP_Text t = g.GetComponentInChildren<TMP_Text>();
            Text o = t == null ? g.GetComponentInChildren<Text>() : null;
            return ((t != null ? t.text : o != null ? o.text : "") + " " + g.name).ToLowerInvariant();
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
            if (hangar && !Donating && !CargoOpen && Rows.Go(x, y)) return;
            Vector2 mine = Size(Lit);
            bool rows = !hangar && y != 0 && Scrolls(lit);
            // With a mission picked, what is to the right of it is starting it, and the way back leads to it.
            GameObject go = hangar || x == 0 ? null : x > 0 && Kind(lit) == "MissionSelectItem" ? Near().FirstOrDefault(g => Starts(g))
                : x < 0 && Words(lit).Contains("customize mission") ? Near().FirstOrDefault(g => Kind(g) == "MissionSelectItem" && Picked(g)) : null;
            if (go != null && Reachable((RectTransform)go.transform)) { Light(go); return; }
            var costs = new List<KeyValuePair<float, GameObject>>();
            List<GameObject> near = Near();
            // In a column of the same kind, such as the types of missions or the missions themselves.
            bool column = !hangar && near.Any(g => g != lit && SameSet(g, lit) && Mathf.Abs(Middle((RectTransform)g.transform).x - where.x) < 4f);
            foreach (GameObject g in near)
            {
                if (g == lit) continue;
                RectTransform t = (RectTransform)g.transform;
                Vector2 way = Middle(t) - where, both = (Size(t) + mine) / 2f;
                float cost = Logic.Step(way.x, way.y, both.x, both.y, x, y, y != 0);
                if (column && y != 0 && cost >= 0f)
                {
                    if (Mathf.Abs(way.x) < both.x) cost *= SameSet(g, lit) ? 0.0001f : 0.01f; // up and down stay in the column
                    else if (rows) continue;                                                  // and a list ends where it ends
                }
                // Left and right go to the next column, at whatever height it is.
                else if (column && x != 0) { float gap = way.x * x - both.x; cost = gap < 0f ? -1f : Mathf.Round(gap / 6f) * 10000f + Mathf.Abs(way.y); }
                if (cost >= 0f) costs.Add(new KeyValuePair<float, GameObject>(cost, g));
            }
            foreach (KeyValuePair<float, GameObject> c in costs.OrderBy(c => c.Key))
            {
                GameObject to = c.Value, there = null;
                if (!Reachable((RectTransform)to.transform)) continue;
                // Back in a column, at the place left before.
                if (!hangar && x != 0 && to.transform.parent != null && !last.TryGetValue(to.transform.parent, out there)) there = Near().FirstOrDefault(g => SameSet(g, to) && Picked(g));
                if (to.transform.parent != lit.transform.parent && there != null && there != to && (Usable(there) || Picked(there))
                    && Mathf.Abs(Middle((RectTransform)there.transform).x - Middle((RectTransform)to.transform).x) < 4f && Reachable((RectTransform)there.transform)) to = there;
                Light(to);
                return;
            }
        }

        // ---- the aircraft menu ----

        private static bool onPlane, onSlot;           // what the frame was on, also when that is gone
        private static Vector2 spot;                   // and where the player had put it
        private static bool IsPlane(GameObject g) { return g.GetComponentInParent<AircraftSelectionButton>() != null; }
        // The list of weapons for one place. The hold of a cargo aircraft hangs below it, but is a window of its own.
        private static bool IsSlot(GameObject g) { return g.GetComponent<TMP_Dropdown>() != null && g.GetComponentInParent<WeaponSelector>() != null; }

        // It is laid out in rows: airfields, getting the aircraft, the aircraft themselves, weapons and fuel, BACK and FLY.
        // Left and right stay in a row and stop at its end. Up and down go to the next one, to the place left there
        // before, and the opposite push always leads back.
        private static class Rows
        {
            private static GameObject from, to;        // the last step up or down
            private static int way;
            private static readonly List<Vector2> spots = new List<Vector2>(); // the place left in each row
            private static Vector2? plane;                                     // and among the aircraft, which count as one
            private static float Same { get { return Screen.height * 0.02f; } }
            private static Vector2 At(GameObject g) { return Middle((RectTransform)g.transform); }

            internal static void Clear() { from = to = null; spots.Clear(); plane = null; }
            internal static void Visit(GameObject g, Vector2 at)
            {
                if (IsPlane(g)) { plane = at; return; }
                spots.RemoveAll(s => Mathf.Abs(s.y - at.y) < Same);
                spots.Add(at);
            }
            private static List<List<GameObject>> All()
            {
                var rows = new List<List<GameObject>>();
                float y = 0f;
                foreach (GameObject g in Find().OrderByDescending(g => At(g).y))
                {
                    if (rows.Count == 0 || y - At(g).y > Same) { rows.Add(new List<GameObject>()); y = At(g).y; }
                    rows[rows.Count - 1].Add(g);
                }
                return rows;
            }
            internal static bool Go(int x, int y)
            {
                List<List<GameObject>> rows = All();
                int at = rows.FindIndex(r => r.Contains(lit));
                if (at < 0) return false;
                if (x != 0)
                {
                    List<GameObject> row = rows[at].OrderBy(g => At(g).x).ToList();
                    int n = row.IndexOf(lit) + x;
                    if (n >= 0 && n < row.Count) Light(row[n]);
                    return true;
                }
                if (at - y < 0 || at - y >= rows.Count) return true;
                List<GameObject> next = rows[at - y];
                GameObject go = lit == to && y == -way && from != null && rows.Any(r => r.Contains(from)) ? from : null;
                if (go == null && next.Any(IsPlane)) go = IsPlane(lit) ? Closest(next, where.x) : Left(rows.SelectMany(r => r).Where(IsPlane), plane) ?? Plane() ?? Closest(next, where.x);
                if (go == null && next.Contains(Fly)) go = Fly;
                if (go == null && next.Contains(Getting())) go = Getting();
                if (go == null && WayOut(lit, rows[at]) == 1) go = Closest(next, where.x); // up from BACK
                if (go == null)
                {
                    int i = spots.FindIndex(s => Mathf.Abs(s.y - At(next[0]).y) < Same);
                    go = i < 0 ? null : Left(next, spots[i]);
                    if (go != null && Final(go)) go = null;
                }
                if (go == null) go = Closest(next.Any(g => !Final(g)) ? next.Where(g => !Final(g)) : next, where.x);
                // With FLY out of use, only BACK is left down there. No hop across the whole screen to that.
                if (y < 0 && !next.Contains(Fly) && next.Count == 1 && WayOut(go, next) == 1 && Mathf.Abs(At(go).x - where.x) > (Size((RectTransform)go.transform).x + Size(Lit).x) / 2f) return true;
                GameObject was = lit;
                Light(go);
                from = was; to = go; way = y;
                return true;
            }
            private static GameObject Closest(IEnumerable<GameObject> among, float x) { return among.OrderBy(g => Mathf.Abs(At(g).x - x)).FirstOrDefault(); }
            private static GameObject Left(IEnumerable<GameObject> among, Vector2? place) { return place == null ? null : among.OrderBy(g => (At(g) - place.Value).sqrMagnitude).FirstOrDefault(); }
        }

        // ---- sliders: only once pressed, so that going past one changes nothing ----

        private static Slider slider;
        private static float slidFrom, slidSince;
        internal static bool OnSlider { get { return lit != null && lit.GetComponent<Slider>() != null; } }
        internal static bool Sliding { get { return slider != null; } }
        private static bool Slide(bool began, int way, float now)
        {
            if (slider == null) return false;
            if (lit != slider.gameObject) { slider = null; return false; }
            if (Pad.Back.Down) { slider.value = slidFrom; slider = null; return true; } // as it was
            if (Pad.Accept.Down) { slider = null; return true; }
            if (began) slidSince = now;
            int by = (r.Fires(began && way == 2, way == 2, now) ? 1 : 0) - (l.Fires(began && way == 4, way == 4, now) ? 1 : 0);
            int far = (rb.Fires(Pad.RB.Down, Pad.RB.Held, now) ? 1 : 0) - (lb.Fires(Pad.LB.Down, Pad.LB.Held, now) ? 1 : 0);
            if (by != 0) Set(by, 1f, now - slidSince > 1.2f ? 3 : 1); // faster when held on
            if (far != 0) Set(far, 10f, 1);
            return true;
        }
        private static void Set(int way, float times, int again)
        {
            float range = slider.maxValue - slider.minValue, step = Logic.Round(range / 100f) * times;
            if (slider.wholeNumbers) step = Mathf.Max(1f, Mathf.Round(step));
            for (; again > 0; again--)
            {
                float old = slider.value, to = old;
                // Some settings round to marks of their own, so go on until it has moved.
                for (int n = 0; n < 20 && Mathf.Abs(slider.value - old) < range * 0.0005f; n++)
                {
                    to = Mathf.Clamp(Logic.Notch(to, step, way), slider.minValue, slider.maxValue);
                    slider.value = to;
                    if (to == slider.minValue || to == slider.maxValue) break;
                }
            }
        }

        // ---- things a mouse can drag, such as the boxes in the hold of Cargo Manager Plus ----

        private static readonly Press grip = new Press();
        private static PointerEventData carried;       // the drag under way, told to the thing as a mouse would tell it
        private static GameObject load;
        internal static bool Carrying { get { return carried != null; } }
        internal static bool Movable { get { return lit != null && !InList && lit.GetComponent<IBeginDragHandler>() != null && lit.GetComponent<IDragHandler>() != null && lit.GetComponent<Slider>() == null; } }

        // A short press is a click. Held, or pushed while held, it is picked up. True while the button belongs to this.
        private static bool Carry(bool pushed, float now)
        {
            if (carried == null)
            {
                if (!Movable) { grip.Tick(Pad.Accept.Held, now, 0.3f); grip.Drop(); return false; }
                grip.Tick(Pad.Accept.Held, now, 0.3f);
                if (grip.Tapped) { Click(); return true; }
                if (!grip.HoldBegan && !(pushed && Pad.Accept.Held && !Pad.Accept.Down)) return Pad.Accept.Held;
                grip.Drop();
                load = lit;
                carried = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = where, pressPosition = where, pointerEnter = lit, pointerPress = lit, pointerDrag = lit, dragging = true, eligibleForClick = true };
                ExecuteEvents.Execute(load, carried, ExecuteEvents.beginDragHandler);
            }
            if (load == null || !load.activeInHierarchy) { carried = null; load = null; return true; }
            if (Pad.Back.Down) { LetGo(false); return true; }
            if (!Pad.Accept.Held) { LetGo(true); return true; }

            // The D-pad moves it by half its size, the stick as far as it is pushed.
            Vector2 step = Vector2.zero, half = Size((RectTransform)load.transform) / 2f, s = Pad.Move;
            if (l.Fires(Pad.Left.Down, Pad.Left.Held, now)) step.x -= half.x;
            if (r.Fires(Pad.Right.Down, Pad.Right.Held, now)) step.x += half.x;
            if (u.Fires(Pad.Above.Down, Pad.Above.Held, now)) step.y += half.y;
            if (d.Fires(Pad.Below.Down, Pad.Below.Held, now)) step.y -= half.y;
            float x = s.x, y = s.y;
            Logic.Curve(ref x, ref y, 0.2f);
            step += new Vector2(x, y) * (Screen.height * 0.6f * Mathf.Min(Time.unscaledDeltaTime, 0.05f));
            if (step != Vector2.zero)
            {
                Vector2 to = carried.position + step;
                carried.delta = step;
                carried.position = new Vector2(Mathf.Clamp(to.x, 0f, Screen.width), Mathf.Clamp(to.y, 0f, Screen.height));
                ExecuteEvents.Execute(load, carried, ExecuteEvents.dragHandler);
            }
            return true;
        }

        private static void LetGo(bool there)
        {
            if (carried == null) return;
            PointerEventData e = carried;
            GameObject g = load;
            carried = null; load = null;
            if (g == null) return;
            if (!there)
            {
                e.position = e.pressPosition; // back where it was, so nothing changes
                ExecuteEvents.Execute(g, e, ExecuteEvents.dragHandler);
            }
            ExecuteEvents.Execute(g, e, ExecuteEvents.endDragHandler);
        }

        // ---- the buttons ----

        private static void Click()
        {
            Slider bar = lit.GetComponent<Slider>();
            if (bar != null) { slider = bar; slidFrom = bar.value; return; }
            clickedAt = Time.unscaledTime;
            opener = null;
            RightClickDropdownMenuTrigger more = lit.GetComponent<RightClickDropdownMenuTrigger>();
            if (more != null && more.Target != null) { OpenOptions(more); return; }
            inControls = Controls.ScreenOpen;
            if (inControls && lit.GetComponent<Rewired.UI.ControlMapper.InputFieldInfo>() != null) Controls.Remember(lit, Near());
            // If this opens something, the frame goes into it. In the aircraft menu only these two do.
            bool opens = !hangar || lit == ((Button)donateB.GetValue(menu)).gameObject || menu.GetComponentsInChildren<WeaponSelector>(false).Any(w => ((Button)cargoB.GetValue(w)).gameObject == lit);
            before = opens && !InList ? new HashSet<GameObject>(Near()) : null;
            pressed = before != null && !hangar && WayOut(lit, before.ToList()) == 0 ? before : null;
            clicked = lit; clickedName = Words(lit); clickedAtSpot = where; clickedAmong = lit.transform.parent; count = -1;
            if (hangar && Buying) boughtUntil = Time.unscaledTime + 3f;
            PointerEventData e = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = where, pressPosition = where, clickCount = 1, pointerEnter = lit, pointerPress = lit };
            ExecuteEvents.Execute(lit, e, ExecuteEvents.pointerDownHandler);
            if (lit != null) ExecuteEvents.Execute(lit, e, ExecuteEvents.pointerUpHandler);
            if (lit != null) ExecuteEvents.Execute(lit, e, ExecuteEvents.pointerClickHandler);
            if (lit != null) Tone(lit);
        }

        // A list that opens takes the frame to the entry in force. One that closes gives it back.
        private static void WatchList()
        {
            if (list != null && !list.IsExpanded) { GameObject back = list.gameObject; picked = list; pickedAt = Time.unscaledTime; list = null; if (back.activeInHierarchy) Light(back); }
            if (list != null || Time.unscaledTime > clickedAt + 1f) return;
            list = Selectable.allSelectablesArray.OfType<TMP_Dropdown>().FirstOrDefault(x => x.IsExpanded);
            if (list == null) return;
            List<GameObject> items = Items();
            Light(items.FirstOrDefault(i => i.GetComponent<Toggle>().isOn) ?? items.FirstOrDefault());
        }

        // What a right click on a player in the list opens: profile, mute, block and, for whoever may, kick and ban. As long
        // as it is open the frame stays in it.
        private static RightClickDropdownMenuBase options;
        private static GameObject optionsOf;
        private static bool inOptions;
        private static readonly FieldInfo panelF = F(typeof(DropdownMenuBase), "dropdownPanel"), whichF = F(typeof(RightClickDropdownMenuTrigger), "inputButton");
        private static readonly MethodInfo hideM = AccessTools.Method(typeof(DropdownMenuBase), "HideMenu");
        private static GameObject Options { get { GameObject p = options == null ? null : (GameObject)panelF.GetValue(options); return p != null && p.activeInHierarchy ? p : null; } }
        private static void OpenOptions(RightClickDropdownMenuTrigger more)
        {
            options = more.Target; optionsOf = lit; inOptions = false;
            before = null; pressed = null; clicked = null; clickedName = null;
            more.OnPointerClick(new PointerEventData(EventSystem.current) { button = (PointerEventData.InputButton)whichF.GetValue(more), position = where, pressPosition = where, clickCount = 1, pointerEnter = lit, pointerPress = lit });
        }
        private static void WatchOptions()
        {
            if (options == null) return;
            GameObject panel = Options;
            if (panel == null)
            {
                if (!inOptions && Time.unscaledTime < clickedAt + 0.5f) return; // about to open
                options = null;
                if (inOptions && optionsOf != null && (Usable(optionsOf) || Picked(optionsOf))) Light(optionsOf);
                return;
            }
            if (inOptions && lit != null && lit.transform.IsChildOf(panel.transform) && Usable(lit)) return;
            GameObject first = Choose(Near().Where(g => Reachable((RectTransform)g.transform)));
            if (first == null) return;
            inOptions = true;
            Light(first);
        }

        // Custom cargo just taken from the list: on to the button that opens the hold, which has appeared over it.
        private static TMP_Dropdown picked;
        private static float pickedAt;
        private static void ToCargo()
        {
            if (picked == null || InList) return;
            if (lit != picked.gameObject || Time.unscaledTime > pickedAt + 1.5f) { picked = null; return; }
            Button b = Over((RectTransform)picked.transform);
            if (b == null || Way() != 0) return;
            picked = null;
            Light(b.gameObject);
        }

        private static GameObject Twin()
        {
            return Near().Where(g => Words(g) == clickedName).OrderBy(g => (Middle((RectTransform)g.transform) - clickedAtSpot).sqrMagnitude).FirstOrDefault(g => Reachable((RectTransform)g.transform));
        }
        // What was pressed can still be seen, and what is new asks nothing: a page beside it, not a window in front of it.
        // The frame stays where it is then. Going over to the page is up to the player.
        private static bool SameKinds(GameObject g, List<GameObject> all) { return all.Any(b => b != g && SameSet(b, g)); }
        private static readonly string[] asks = { "cancel", "close", "confirm", "okay" };
        private static bool Beside(List<GameObject> now)
        {
            if (hangar || now.Any(g => !Starts(g) && asks.Any(Words(g).Contains))) return false;
            return clicked != null && (Usable(clicked) || Picked(clicked)) ? Reachable((RectTransform)clicked.transform) : Twin() != null;
        }

        private static GameObject home;          // where to go once a small window has closed
        private static float homeUntil;
        private static GameObject wish;
        private static bool inControls;          // pressed on the controls screen
        private static HashSet<GameObject> before;
        private static HashSet<GameObject> pressed; // the same, kept for a page that takes long to load
        private static GameObject clicked;       // what may be opening something
        private static GameObject opener;        // where to go back to, if that is not what was pressed
        private static string clickedName;
        private static Vector2 clickedAtSpot;
        private static Transform clickedAmong;
        private static int count;                // of new things, to see when a page has settled
        private static float countAt;
        private static bool Chosen()
        {
            if (clicked != null) return clicked.activeInHierarchy && !Usable(clicked);
            if (clickedAmong == null) return false;
            foreach (Transform t in clickedAmong) if (t.gameObject.activeInHierarchy && !Usable(t.gameObject) && Words(t.gameObject) == clickedName) return true; // made anew
            return false;
        }

        // The windows gone into, the last one on top.
        private sealed class Window { internal GameObject Opener; internal string Name; internal Vector2 At; internal Transform Among; internal HashSet<GameObject> Inside; internal bool Beside; }
        private static readonly List<Window> path = new List<Window>();
        // Pages that another page has replaced since are not on the way back.
        // On the page itself, or in a list on it that has been written anew.
        private static bool Among(Window w, GameObject g) { return w.Inside.Contains(g) || w.Inside.Any(i => i != null && i != w.Opener && SameSet(i, g)); }
        private static void Forget() { path.RemoveAll(w => !w.Inside.Any(Usable)); }
        private static void Follow()
        {
            // The encyclopedia is a scene of its own. The old menu stays until that is loaded, and then all of it goes at once.
            if (before == null && pressed != null && clickedName != null && !InList && !pressed.Any(g => g != null)) { before = pressed; pressed = null; clickedAt = Time.unscaledTime; count = -1; }
            if (before == null || InList || Time.unscaledTime < clickedAt + 0.15f) return;
            List<GameObject> now = Near().Where(g => !before.Contains(g) && !g.name.StartsWith("Tag ")).ToList(); // nor are labels to filter a list by
            if (now.Count != count) { count = now.Count; countAt = Time.unscaledTime; }
            if (Time.unscaledTime < countAt + 0.1f && Time.unscaledTime < clickedAt + 1f) return; // still filling up
            if (now.Count > 1) now = now.Where(g => Reachable((RectTransform)g.transform)).ToList();
            // One new button is something that showed up next to the old ones, two or more are a window.
            if (now.Count > 1 && inControls && Controls.ScreenOpen)
            {
                // Its questions come and go in front of the list, and the frame returns to the place in question.
                GameObject cell = Controls.Remembered(Near());
                Light(cell != null && Reachable((RectTransform)cell.transform) ? cell : Choose(now));
                before = null;
            }
            else if (now.Count > 1)
            {
                pressed = null;
                Forget();
                int same = path.FindIndex(w => w.Among != null && w.Among == clickedAmong); // another page of the same set takes the place of the last
                if (same >= 0) path.RemoveRange(same, path.Count - same);
                Plugin.Log.LogDebug("into a window of " + now.Count + " from " + clickedName + ", " + path.Count + " above it");
                bool beside = Beside(now);
                path.Add(new Window { Beside = beside, Opener = opener ?? clicked, Name = opener != null ? Words(opener) : clickedName, At = clickedAtSpot, Among = clickedAmong, Inside = new HashSet<GameObject>(now) });
                before = null;
                foreach (GameObject g in now) last.Remove(g.transform.parent); // a new list starts afresh
                if (beside || (put != null && put == lit && now.Contains(put))) return;
                // Into the list, if there is one.
                var rows = now.Where(Scrolls).GroupBy(g => g.GetComponentInParent<ScrollRect>()).OrderByDescending(g => g.Count()).FirstOrDefault();
                Light(rows != null ? Choose(rows) : (hangar ? now.FirstOrDefault(g => g.GetComponent<TMP_Dropdown>() != null) : null) ?? Choose(now));
                before = null;
            }
            // Nothing more is coming if most of what was there still is, or if what was pressed now shows as chosen.
            else if (Time.unscaledTime > clickedAt + 1f || (Time.unscaledTime > clickedAt + 0.25f && (before.Count(Usable) * 2 > before.Count || Chosen()))) before = null;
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
            if (!hangar || CargoOpen || Donating || telling) return; // changing the aircraft now would throw the cargo away
            if (way > 0) Planes.NextAircraft(); else Planes.PreviousAircraft();
            if (OnPlane && Usable(Plane())) Light(Plane()); // the frame goes along
        }

        private static readonly FieldInfo playerF = F(typeof(AircraftSelectionMenu), "localPlayer");
        private static bool Owned
        {
            get
            {
                NuclearOption.Networking.Player me = playerF.GetValue(menu) as NuclearOption.Networking.Player;
                AircraftDefinition type = typeF.GetValue(Planes) as AircraftDefinition;
                return me != null && type != null && me.OwnsAirframe(type, true);
            }
        }
        // The first place for weapons, or FLY if there is none.
        private static GameObject Arms() { return Near().Where(IsSlot).OrderBy(g => Middle((RectTransform)g.transform).x).FirstOrDefault(g => Reachable((RectTransform)g.transform)) ?? (Usable(Fly) ? Fly : null); }
        // What Y does now: 1 fly, 2 go to getting the aircraft first, 0 nothing, because the game does not let it go like this.
        internal static int Flight { get { return menu == null || !menu.isActiveAndEnabled || (Button)flyF.GetValue(menu) == null ? 0 : Usable(Fly) ? 1 : !Owned && Getting() != null ? 2 : 0; } }
        private static GameObject Getting() { return new[] { ((Button)askF.GetValue(Planes)).gameObject, ((Button)buyF.GetValue(Planes)).gameObject }.FirstOrDefault(Usable); }
        // Takes off with what is chosen, as a click on FLY does. It never pays for an aircraft: that takes a press of its own.
        private static void FlyNow()
        {
            int now = Flight;
            GameObject to = now == 1 ? Fly : now == 2 ? Getting() : null;
            if (to == null || !Reachable((RectTransform)to.transform)) return;
            Light(to);
            if (now == 1) Click();
        }

        // Donates what is set, in one press. With the frame on ground forces that are not the ones chosen, those are chosen
        // first, or the money would go to others than the ones looked at.
        private static readonly FieldInfo convoyF = F(typeof(ContributeToFaction), "selectedConvoy"), groupF = F(typeof(ConvoyPurchaseOption), "convoyGroup");
        private static float giveUntil;
        private static GameObject giving;              // the forces that are being chosen for it
        private static ContributeToFaction Donate { get { return ((GameObject)donateF.GetValue(menu)).GetComponentInChildren<ContributeToFaction>(true); } }
        private static GameObject Confirm { get { ContributeToFaction give = Donate; return give == null ? null : confirms.Select(f => (Button)f.GetValue(give)).Where(b => b != null).Select(b => b.gameObject).FirstOrDefault(Usable); } }
        private static ConvoyPurchaseOption Unpicked
        {
            get
            {
                ConvoyPurchaseOption on = lit == null ? null : lit.GetComponentInParent<ConvoyPurchaseOption>();
                return on == null || Donate == null || Equals(groupF.GetValue(on), convoyF.GetValue(Donate)) ? null : on;
            }
        }
        private static bool Give()
        {
            giveUntil = 0f;
            if (Unpicked == null) return Press(Confirm);
            Click();
            giving = lit; giveUntil = Time.unscaledTime + 1f;
            return false;
        }
        private static bool GiveOn(bool other, float now)
        {
            if (other || lit != giving) giveUntil = 0f;
            if (now > giveUntil || Unpicked != null || Confirm == null) return false;
            giveUntil = 0f;
            return Press(Confirm);
        }

        // How sure it is that this button leads out: 1 says so, 2 is only named so, 3 is the last way there is. 0 does not.
        // One of several of a kind is a choice, such as servers that are "Close", and never a way out.
        private static int WayOut(GameObject g, List<GameObject> all)
        {
            if (g.GetComponent<Button>() == null || g.GetComponentInParent<Toggle>() != null || g.name.ToLowerInvariant().Contains("background") || Page.Names(g)) return 0;
            TMP_Text t = g.GetComponentInChildren<TMP_Text>();
            Text o = t == null ? g.GetComponentInChildren<Text>() : null;
            int n = Logic.LeadsOut(t != null ? t.text : o != null ? o.text : "", g.name, GameManager.gameState == GameState.Menu);
            if (n == 0 && all.Count(b => b.GetComponent<Button>() != null) == 1) n = 3; // a message with one button to put it away
            return n;
        }
        private static void Back()
        {
            if (InList) { list.Hide(); return; }
            if (Options != null) { hideM.Invoke(options, null); return; }
            if (Controls.ScreenOpen)
            {
                List<GameObject> outs = Find();
                GameObject to = outs.FirstOrDefault(g => Words(g).Contains("cancel")) ?? outs.FirstOrDefault(g => Words(g).StartsWith("done"));
                if (to != null) { Light(to); Click(); before = null; clicked = null; clickedName = null; }
                return;
            }
            if (!hangar)
            {
                Forget();
                // A page beside what opened it is left by leaving it. The frame need not be on it.
                while (path.Count > 0 && path[path.Count - 1].Beside && !Among(path[path.Count - 1], lit)) path.RemoveAt(path.Count - 1);
                Window w = path.Count > 0 ? path[path.Count - 1] : null;
                List<GameObject> all = Find();
                List<GameObject> outs = all.Where(g => WayOut(g, all) > 0 && (!SameKinds(g, all))).OrderBy(g => WayOut(g, all)).ThenBy(g => (Middle((RectTransform)g.transform) - where).sqrMagnitude).ToList();
                Plugin.Log.LogDebug("back: " + path.Count + " windows, the last from " + (w == null || w.Opener == null ? "nothing" : w.Opener.name + (Usable(w.Opener) ? "" : " (off)")) + ", ways out " + string.Join(", ", outs.Select(g => g.name).ToArray()));
                GameObject back = w == null ? outs.FirstOrDefault() : outs.FirstOrDefault(w.Inside.Contains);
                if (w != null && back == null)
                {
                    // Nothing to close, it only stands beside the rest. Lists make their rows anew: then the one in that place.
                    GameObject opener = w.Beside && w.Among != null && last.ContainsKey(w.Among) && last[w.Among] != null ? last[w.Among] : w.Opener;
                    GameObject from = (Usable(opener) || Picked(opener)) && Reachable((RectTransform)opener.transform) ? opener
                        : Near().Where(g => !w.Inside.Contains(g) && (Middle((RectTransform)g.transform) - w.At).magnitude < Screen.height * 0.05f).OrderBy(g => (Middle((RectTransform)g.transform) - w.At).sqrMagnitude).FirstOrDefault(g => Reachable((RectTransform)g.transform));
                    if (from != null) { path.RemoveAt(path.Count - 1); Light(from); return; }
                }
                if (back == null) back = outs.FirstOrDefault();
                if (back != null)
                {
                    // A small window that the frame never went into: it stays where it was.
                    if (back != lit && (w == null || !w.Inside.Contains(back))) { home = lit; homeUntil = Time.unscaledTime + 1.5f; }
                    Light(back); Click(); before = null; clicked = null; clickedName = null;
                }
                else if (GameplayUI.GameIsPaused && NuclearOption.UI.LeaderboardMenu.IsOpen()) SceneSingleton<NuclearOption.UI.LeaderboardMenu>.i.Close(); // as Escape does
                return;
            }
            GameObject ok = Okay;
            if (ok != null) { Light(ok); Click(); return; }
            foreach (WeaponSelector w in menu.GetComponentsInChildren<WeaponSelector>(false))
            {
                CargoManagerUI cargo = (CargoManagerUI)cargoF.GetValue(w);
                if (cargo == null || !cargo.gameObject.activeSelf) continue;
                w.ManageCargo(); // the button that opened it closes it
                Light(((Button)cargoB.GetValue(w)).gameObject);
                return;
            }
            GameObject donate = (GameObject)donateF.GetValue(menu);
            if (donate.activeInHierarchy)
            {
                // Its own way back: a page first, then out. Just switched off, it would open on the old page, empty.
                GameObject cancel = Find().FirstOrDefault(g => Words(g).Contains("cancel"));
                if (cancel != null) { Light(cancel); Click(); before = null; clicked = null; clickedName = null; return; }
                donate.SetActive(false);
                Light(((Button)donateB.GetValue(menu)).gameObject);
                return;
            }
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
