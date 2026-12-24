using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CouchPilot
{
    // The game's menus move from button to button on a gamepad, but only from one that is selected. When a pop-up opens
    // or the selected button goes away there is none, and only the mouse is left. This selects one then.
    internal static class MenuPad
    {
        private static readonly HashSet<Selectable> known = new HashSet<Selectable>();
        private static readonly List<RaycastResult> hits = new List<RaycastResult>();
        private static float next;

        internal static void Tick()
        {
            EventSystem e = EventSystem.current;
            if (Hangar.Active || !Plugin.Menus.Value || e == null || !e.sendNavigationEvents || !Pad.Ready || !CursorManager.Visible || DynamicMap.mapMaximized) { known.Clear(); return; }
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.05f;

            List<Selectable> now = Selectable.allSelectablesArray.Where(Usable).ToList();
            bool first = known.Count == 0;
            List<Selectable> fresh = now.Where(s => !known.Contains(s)).ToList();
            known.Clear();
            foreach (Selectable s in now) known.Add(s);
            if (!Pad.LastUsed || now.Count == 0) return;

            GameObject on = e.currentSelectedGameObject;
            Selectable had = on == null ? null : on.GetComponent<Selectable>();
            if (on != null && NuclearOption.MissionEditorScripts.InputFieldChecker.InsideInputField) return;
            // Something opened because of the last press: go there. Otherwise only help when there is nothing to move from.
            bool opened = !first && fresh.Count > 0 && fresh.Count < now.Count && Time.unscaledTime - Pad.LastPress < 0.6f;
            if (!opened && had != null && Usable(had) && OnTop(had)) return;
            Selectable to = Choose((opened ? fresh : now).Where(OnTop).ToList()) ?? (opened ? null : Choose(now));
            if (to != null && to != had) e.SetSelectedGameObject(to.gameObject);
        }

        private static bool Usable(Selectable s)
        {
            if (s == null || !s.isActiveAndEnabled || !s.IsInteractable() || s.navigation.mode == Navigation.Mode.None || s is Scrollbar) return false;
            RectTransform t = s.transform as RectTransform;
            return t != null && t.rect.width > 1f && t.GetComponentInParent<Canvas>() != null;
        }

        private static Vector2 Spot(Selectable s)
        {
            RectTransform t = (RectTransform)s.transform;
            Canvas c = t.GetComponentInParent<Canvas>().rootCanvas;
            return RectTransformUtility.WorldToScreenPoint(c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera, t.TransformPoint(t.rect.center));
        }

        // Would a mouse click there reach it, or is something in front?
        private static bool OnTop(Selectable s)
        {
            hits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = Spot(s) }, hits);
            return hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(s.transform);
        }

        // In the aircraft menu "Fly" once that is possible, before that an aircraft. Elsewhere the one furthest up, then furthest left, but never straight on to something that cannot be undone if there is another.
        private static Selectable Choose(List<Selectable> from)
        {
            return from.OrderBy(s => s.name == "FlyButton" ? 0 : s.name.StartsWith("AircraftButton") ? 1 : 2).ThenBy(Final).ThenByDescending(s => Mathf.Round(Spot(s).y / 20f)).ThenBy(s => Spot(s).x).FirstOrDefault();
        }
        private static int Final(Selectable s)
        {
            TMPro.TMP_Text t = s.GetComponentInChildren<TMPro.TMP_Text>();
            string w = ((t == null ? "" : t.text) + " " + s.name).ToLowerInvariant();
            return w.Contains("leave") || w.Contains("end game") || w.Contains("sell") || w.Contains("quit") || w.Contains("exit") || w.Contains("restart") || w.Contains("confirm") || w.Contains("kick") || w.Contains("delete") ? 1 : 0;
        }
    }
}
