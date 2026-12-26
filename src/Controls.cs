using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Rewired;
using Rewired.Data;
using Rewired.Data.Mapping;
using Rewired.UI.ControlMapper;

namespace GamepadOverhaul
{
    // This mod's buttons in the game's own controls screen, under a heading of their own, set and saved like all others.
    // Without the mod the game does not know these entries and passes over them.
    internal static class Controls
    {
        internal const string Wheel = "Radial Menu";
        private const string Mark = "GamepadOverhaul ";
        // Far above the game's own numbers, and never to change: they are what is saved with the player's controls.
        private const int First = 7310, Heading = 731;

        internal sealed class Entry
        {
            internal int Id;
            internal string Name, Label, Button, Like;   // Like: starts on the button this has in the game
            internal Pole Way;
        }
        internal static readonly List<Entry> Entries = new List<Entry>();
        internal static bool Ready;                      // they are in the game's list

        // The order is the order on the screen. New ones only at the end, so that the numbers stay.
        internal static Entry Add(string name, string label, string button, string like, Pole way = Pole.Positive)
        {
            Entry e = new Entry { Id = First + Entries.Count, Name = Mark + name, Label = label, Button = button, Like = like, Way = way };
            Entries.Add(e);
            return e;
        }
        internal static bool Ours(int action) { return action >= First && action < First + Entries.Count; }
        internal static bool Ours(string action) { return action.StartsWith(Mark); }

        private static T Get<T>(object from, string name) { return (T)AccessTools.Field(from.GetType(), name).GetValue(from); }
        private static void Set(object on, string name, object value) { AccessTools.Field(on.GetType(), name).SetValue(on, value); }

        // Just before the controls are set up, in the copy the game is about to use.
        [HarmonyPatch(typeof(InputManager_Base), "Awake")]
        private static class StartPatch
        {
            private static void Prefix(InputManager_Base __instance)
            {
                try { if (Pad.Known) Install(__instance); }
                catch (Exception ex) { Plugin.Log.LogError("No entries in the controls screen, the usual buttons are used: " + ex); }
            }
        }

        private static void Install(InputManager_Base manager)
        {
            UserData data = manager.userData;
            if (data.GetActionCategory(Mark.Trim()) != null) { Ready = true; return; }
            int next = Get<int>(data, "actionCategoryIdCounter");
            Set(data, "actionCategoryIdCounter", Heading);
            data.AddActionCategory();
            Set(data, "actionCategoryIdCounter", next);
            InputCategory heading = data.GetActionCategoryById(Heading);
            Set(heading, "_name", Mark.Trim()); Set(heading, "_descriptiveName", "Gamepad Overhaul"); Set(heading, "_userAssignable", true);

            next = Get<int>(data, "actionIdCounter");
            foreach (Entry e in Entries)
            {
                Set(data, "actionIdCounter", e.Id);
                data.AddAction(Heading);
                InputAction a = data.GetActionById(e.Id);
                Set(a, "_name", e.Name); Set(a, "_descriptiveName", e.Label);
            }
            Set(data, "actionIdCounter", next);

            int wheel = data.GetActionId(Wheel), up = data.GetActionId("Next Countermeasure");
            foreach (ControllerMap_Editor map in Get<List<ControllerMap_Editor>>(data, "joystickMaps"))
            {
                List<ActionElementMap> all = map.actionElementMaps;
                ActionElementMap high = all.FirstOrDefault(m => m.actionId == up), left = all.FirstOrDefault(m => m.actionId == wheel);
                foreach (Entry e in Entries)
                {
                    int like = data.GetActionId(e.Like);
                    ActionElementMap from = all.FirstOrDefault(m => m.actionId == like && m.axisContribution == e.Way && !(m.elementType == ControllerElementType.Axis && m.axisRange == AxisRange.Full));
                    // The game leaves D-pad down alone on gamepads. A D-pad counts up, right, down, left.
                    bool down = from == null && e.Button == "D-Pad Down" && high != null && left != null && left.elementIdentifierId == high.elementIdentifierId + 3;
                    if (from == null && !down) continue;
                    ActionElementMap to = new ActionElementMap(down ? high : from);
                    if (down) Set(to, "_elementIdentifierId", high.elementIdentifierId + 2);
                    Set(to, "_actionCategoryId", Heading); Set(to, "_actionId", e.Id); Set(to, "_axisContribution", Pole.Positive);
                    all.Add(to);
                }
            }

            ControlMapper screen = manager.transform.root.GetComponentInChildren<ControlMapper>(true);
            if (screen != null) foreach (object set in Get<IEnumerable>(screen, "_mappingSets"))
            {
                if (Get<int>(set, "_mapCategoryId") != 0) continue;
                // At the top: the list is long, and a gamepad goes through it row by row.
                Set(set, "_actionCategoryIds", new[] { Heading }.Concat(Get<int[]>(set, "_actionCategoryIds") ?? new int[0]).ToArray());
                Set(set, "_actionIds", Entries.Select(e => e.Id).Concat(Get<int[]>(set, "_actionIds") ?? new int[0]).ToArray());
                Set(set, "_actionCategoryIdsReadOnly", null); Set(set, "_actionIdsReadOnly", null);
                break;
            }
            Ready = true;
        }

        // Controls saved without this mod. The game gives new entries their usual button, but not if that button has
        // something already, as all of these have. Nothing is saved here: that happens when the player changes something.
        [HarmonyPatch(typeof(UserDataStore_PlayerPrefs), "AddDefaultMappingsForNewActions")]
        private static class OldPatch
        {
            private static void Postfix(ControllerIdentifier __0, ControllerMap __1, List<int> __2)
            {
                if (!Ready || __1 == null || __1.controllerType != ControllerType.Joystick || __1.categoryId != 0) return;
                try { Fill(ReInput.mapping.GetControllerMapInstance(__0, __1.categoryId, __1.layoutId), __1, __2); }
                catch (Exception ex) { Plugin.Log.LogError(ex); }
            }
        }
        private static void Fill(ControllerMap usual, ControllerMap map, List<int> known)
        {
            if (usual == null) return;
            int wheel = ReInput.mapping.GetActionId(Wheel), one = Pad.Filter.Entry.Id, two = Pad.MapFilter.Entry.Id;
            // Saved with a version up to 0.9.1: one entry was the filter wheel in flight and on the map, usually on D-pad
            // left, with the game's wheel moved to D-pad up. Whoever has them there gets the new places, all others keep theirs.
            if (map.ContainsAction(one) && !map.ContainsAction(two) && (known == null || !known.Contains(two)))
            {
                ActionElementMap up = usual.GetElementMapsWithAction(one).FirstOrDefault(), left = usual.GetElementMapsWithAction(wheel).FirstOrDefault();
                ActionElementMap filter = map.GetElementMapsWithAction(one).FirstOrDefault(), game = map.GetElementMapsWithAction(wheel).FirstOrDefault();
                if (up != null && left != null && filter != null && game != null && filter.elementIdentifierId == left.elementIdentifierId && game.elementIdentifierId == up.elementIdentifierId)
                {
                    Move(map, filter, up.elementIdentifierId);
                    Move(map, game, left.elementIdentifierId);
                    Plugin.Log.LogInfo("The filter wheel is now on " + up.elementIdentifierName + ", the game's wheel menu back on " + left.elementIdentifierName);
                }
                // On the map it is wherever it is in flight, as it was.
                foreach (ActionElementMap m in map.GetElementMapsWithAction(one)) map.CreateElementMap(new ElementAssignment(ControllerType.Joystick, m.elementType, m.elementIdentifierId, m.axisRange, UnityEngine.KeyCode.None, ModifierKeyFlags.None, two, m.axisContribution, m.invert));
            }
            foreach (Entry e in Entries)
                if ((known == null || !known.Contains(e.Id)) && !map.ContainsAction(e.Id))
                    foreach (ActionElementMap m in usual.GetElementMapsWithAction(e.Id)) map.CreateElementMap(Copy(m, m.elementIdentifierId));
            Pad.Stale = true;
        }
        private static void Move(ControllerMap map, ActionElementMap m, int element)
        {
            ElementAssignment to = Copy(m, element);
            map.DeleteElementMap(m.id);
            map.CreateElementMap(to);
        }
        private static ElementAssignment Copy(ActionElementMap m, int element)
        {
            return new ElementAssignment(ControllerType.Joystick, m.elementType, element, m.axisRange, UnityEngine.KeyCode.None, ModifierKeyFlags.None, m.actionId, m.axisContribution, m.invert);
        }

        // ---- the controls screen ----

        private static readonly FieldInfo asking = AccessTools.Field(typeof(ControlMapper), "isPollingForInput");
        internal static bool ScreenOpen { get { return GameManager.controlMapper != null && GameManager.controlMapper.isOpen; } }
        // It waits for a button to be pressed, which must do nothing else.
        internal static bool Asking { get { return ScreenOpen && (bool)asking.GetValue(GameManager.controlMapper); } }

        // A place for a controller's button in the list there.
        internal static bool IsCell(UnityEngine.GameObject g) { InputFieldInfo i = g.GetComponent<InputFieldInfo>(); return i != null && i.controllerType == ControllerType.Joystick; }
        // The one that was pressed last. The list is written anew after each change.
        private static int cellAction = -1, cellNumber;
        private static AxisRange cellRange;
        private static ControllerType cellType;
        internal static void Remember(UnityEngine.GameObject g, List<UnityEngine.GameObject> all)
        {
            InputFieldInfo i = g.GetComponent<InputFieldInfo>();
            if (i == null) return;
            cellAction = i.actionId; cellRange = i.axisRange; cellType = i.controllerType;
            cellNumber = Row(all).IndexOf(g);
        }
        private static List<UnityEngine.GameObject> Row(List<UnityEngine.GameObject> all)
        {
            return all.Where(g => { InputFieldInfo i = g.GetComponent<InputFieldInfo>(); return i != null && i.actionId == cellAction && i.axisRange == cellRange && i.controllerType == cellType; }).OrderBy(g => g.transform.position.x).ToList();
        }
        internal static UnityEngine.GameObject Remembered(List<UnityEngine.GameObject> all) { List<UnityEngine.GameObject> row = Row(all); return row.Count == 0 ? null : row[UnityEngine.Mathf.Clamp(cellNumber, 0, row.Count - 1)]; }

        // It opens on the first controller of all, which may be something else that Windows takes for one, such as a
        // keyboard's receiver. Opened with a gamepad, it is that gamepad the player means.
        [HarmonyPatch(typeof(ControlMapper), "Open", new[] { typeof(bool) })]
        private static class ScreenPatch
        {
            private static void Postfix(ControlMapper __instance)
            {
                cellAction = -1;
                if (Pad.LastUsed && __instance.isOpen && Get<int>(__instance, "currentJoystickId") != Pad.Stick.id)
                    AccessTools.Method(typeof(ControlMapper), "OnControllerSelected").Invoke(__instance, new object[] { Pad.Stick.id });
            }
        }

        // These buttons share with the game's on purpose, as they count on the map and in menus. So no question whether to
        // replace what is there, which would take the button from the game.
        [HarmonyPatch(typeof(ControlMapper), "HasElementAssignmentConflicts")]
        private static class SharePatch
        {
            private static void Postfix(object __1, ElementAssignment __2, ref bool __result)
            {
                if (!__result || !Ready) return;
                if (Ours(__2.actionId)) { __result = false; return; }
                if ((ControllerType)AccessTools.Property(__1.GetType(), "controllerType").GetValue(__1, null) != ControllerType.Joystick) return;
                int stick = (int)AccessTools.Property(__1.GetType(), "controllerId").GetValue(__1, null);
                __result = ReInput.players.GetPlayer(0).controllers.maps.GetAllMaps(ControllerType.Joystick).Where(m => m.controllerId == stick).SelectMany(m => m.AllMaps)
                    .Any(m => m.elementIdentifierId == __2.elementIdentifierId && m.id != __2.elementMapId && !Ours(m.actionId));
            }
        }
        // And if the player does replace one of the game's, these stay.
        [HarmonyPatch(typeof(ControlMapper), "OnElementAssignmentConflictReplaceConfirmed")]
        private static class ReplacePatch
        {
            private static void Prefix(out List<KeyValuePair<ControllerMap, ElementAssignment>> __state)
            {
                __state = new List<KeyValuePair<ControllerMap, ElementAssignment>>();
                foreach (ControllerMap map in ReInput.players.GetPlayer(0).controllers.maps.GetAllMaps(ControllerType.Joystick))
                    foreach (ActionElementMap m in map.AllMaps)
                        if (Ours(m.actionId)) __state.Add(new KeyValuePair<ControllerMap, ElementAssignment>(map, Copy(m, m.elementIdentifierId)));
            }
            private static void Postfix(List<KeyValuePair<ControllerMap, ElementAssignment>> __state)
            {
                foreach (KeyValuePair<ControllerMap, ElementAssignment> s in __state)
                    if (!s.Key.GetElementMapsWithAction(s.Value.actionId).Any(m => m.elementIdentifierId == s.Value.elementIdentifierId)) s.Key.CreateElementMap(s.Value);
            }
        }
    }
}
