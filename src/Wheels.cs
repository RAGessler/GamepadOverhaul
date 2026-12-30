using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GamepadOverhaul
{
    // The game's two wheels and the filter wheel, all three made easier to read in the same way: a little larger and less
    // see-through. The weapon wheel also gets the short name of each weapon and shows the one in use in the colour the
    // filter in force has. Ring, pictures, numbers and colours stay the game's, and so does all that the wheels do.
    internal static class Wheels
    {
        private static FieldInfo Main(string n) { return AccessTools.Field(typeof(RadialMenuMain), n); }
        private static FieldInfo Act(string n) { return AccessTools.Field(typeof(RadialMenuAction), n); }
        private static readonly FieldInfo mainF = Main("allowedActionsMain"), weaponsF = Main("allowedActionsWeapons"), menuF = Main("menuObject"),
            iconF = Act("iconImage"), backF = Act("backgroundImage"), dropF = Act("airdropImage"), countF = Act("ammoText"), hoveredF = Act("hovered"), chosenF = Main("selectedActionText"), restF = Act("backgroundColorInactive"), litF = Act("backgroundColorActive");
        private static List<RadialMenuAction> Weapons(RadialMenuMain g) { return (List<RadialMenuAction>)weaponsF.GetValue(g); }
        private static List<RadialMenuAction> Aircraft(RadialMenuMain g) { return (List<RadialMenuAction>)mainF.GetValue(g); }
        private static Image Icon(RadialMenuAction a) { return (Image)iconF.GetValue(a); }
        private static Text Count(RadialMenuAction a) { return (Text)countF.GetValue(a); }
        private static bool Hovered(RadialMenuAction a) { return (bool)hoveredF.GetValue(a); }

        internal const float Of = 280f;                                  // across, as the game has it
        // How large all three are, against the game's.
        internal static float Size { get { return (Plugin.ClearWheels.Value ? Plugin.WheelSize.Value : 1f) * Mathf.Lerp(1f, Plugin.TextSize.Value, 0.6f); } }
        // The game's colours are 0.75 for the disc and 0.5 for a slice, which is grey in front of a cloud.
        internal static Color Disc(Color c) { return Plugin.ClearWheels.Value ? new Color(c.r, c.g, c.b, 0.96f) : c; }
        internal static Color Slice(Color c, bool lit) { return Plugin.ClearWheels.Value ? new Color(c.r, c.g, c.b, lit ? 0.94f : 0.92f) : c; }

        private sealed class Slot { internal Image Icon; internal Outline Bright; internal TextMeshProUGUI Name; internal Vector3 At, Below; }
        private static readonly List<Slot> slots = new List<Slot>();
        private static RadialMenuMain of;
        private static Image under;
        private static Color underWas;
        private static Vector2 middleWas;
        private static int layer;
        private static bool dressed;

        // After the game has drawn its own, every frame, as it colours things again whenever something changes.
        internal static void Draw(Color warn)
        {
            RadialMenuMain game = SceneSingleton<RadialMenuMain>.i;
            if (game != of || game == null) { of = game; dressed = false; slots.Clear(); under = null; }
            if (game == null) return;
            GameObject m = (GameObject)menuF.GetValue(game);
            if (m == null || !m.activeSelf) return;
            if (!Plugin.ClearWheels.Value) { if (dressed) Undress(game, m); return; }
            if (!dressed)
            {
                dressed = true;
                Transform b = m.transform.Find("background");
                under = b == null ? null : b.GetComponent<Image>();
                if (under != null)
                {
                    underWas = under.color; layer = under.transform.GetSiblingIndex();
                    under.transform.SetAsFirstSibling();                  // the game has it on top of the pictures, which it dims
                }
                RectTransform says = ((TMP_Text)chosenF.GetValue(game)).rectTransform;
                middleWas = says.sizeDelta;
                says.sizeDelta = new Vector2(107f, middleWas.y);          // to the ring, or Autocannon breaks before its last letter
            }
            m.transform.localScale = Vector3.one * Mathf.Max(1f, Mathf.Min(Size, Room(m.transform)));
            if (under != null) under.color = Disc(underWas);
            foreach (RadialMenuAction a in Aircraft(game)) Plain(a);
            Arms(game, warn);
        }

        // A slice as the game has it, less see-through, and its grey as light as on the filter wheel.
        private static void Plain(RadialMenuAction a)
        {
            Image p = Icon(a);
            if (p == null) return;                                        // the game takes them away with the aircraft
            bool lit = Hovered(a);
            ((Image)backF.GetValue(a)).color = Slice((Color)(lit ? litF : restF).GetValue(a), lit);
            if (!lit && p.color == Color.gray) p.color = Screens.IconOff;
            if (p.sprite != null && !blunt.ContainsKey(p.sprite)) p.sprite = Sharp(p.sprite); // the game puts another in for each cargo
        }

        // The same picture, taken from its next larger size. The game draws them from one that is smaller than on the screen,
        // which blurs the lines. A copy, so that it stays as it is everywhere else.
        private static readonly Dictionary<Sprite, Sprite> sharp = new Dictionary<Sprite, Sprite>(), blunt = new Dictionary<Sprite, Sprite>();
        internal static Sprite Sharp(Sprite s)
        {
            Sprite made;
            if (s == null || blunt.ContainsKey(s)) return s;
            if (sharp.TryGetValue(s, out made) && made != null) return made;
            Texture2D t = s.texture;
            // With textures turned down in the settings the large sizes are not there to copy.
            if (t == null || s.packed || t.mipmapCount < 2 || QualitySettings.globalTextureMipmapLimit > 0 || SystemInfo.copyTextureSupport == UnityEngine.Rendering.CopyTextureSupport.None) return s;
            Texture2D c = new Texture2D(t.width, t.height, t.format, t.mipmapCount, !UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(t.graphicsFormat));
            Graphics.CopyTexture(t, c);
            c.filterMode = FilterMode.Trilinear; c.wrapMode = TextureWrapMode.Clamp; c.mipMapBias = -1f; c.hideFlags = HideFlags.HideAndDontSave;
            made = Sprite.Create(c, s.rect, new Vector2(0.5f, 0.5f), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            made.name = s.name; made.hideFlags = HideFlags.HideAndDontSave;
            sharp[s] = made; blunt[made] = s;
            return made;
        }

        private static void Arms(RadialMenuMain game, Color warn)
        {
            Aircraft plane = Units.Plane;
            WeaponStation used = plane == null ? null : plane.weaponManager.currentWeaponStation;
            List<RadialMenuAction> all = Weapons(game);
            while (slots.Count > all.Count) slots.RemoveAt(slots.Count - 1);
            for (int i = 0; i < all.Count; i++)
            {
                RadialMenuAction a = all[i];
                Image p = Icon(a);
                if (p == null) return;
                if (i == slots.Count) slots.Add(Make(p, a));
                else if (slots[i].Icon != p) slots[i] = Make(p, a);
                Slot s = slots[i];
                Plain(a);
                WeaponStation w = plane != null && a.weapon_number >= 0 && a.weapon_number < plane.weaponStations.Count ? plane.weaponStations[a.weapon_number] : null;
                WeaponInfo what = w == null ? null : w.WeaponInfo;
                string name = what == null || w.Cargo || string.IsNullOrEmpty(what.shortName) ? a.DisplayName : what.shortName;
                if (s.Name.text != name) s.Name.text = name;
                // Weapons are long and flat, the other pictures fill their height and have no number below.
                bool flat = what != null && !w.Cargo && !what.sling;
                s.Name.rectTransform.anchoredPosition = new Vector2(0f, flat ? -16f : what == null ? -31f : -27f);
                if (what == null) { s.Name.color = p.color; continue; }   // a switch for turrets or guns, not a weapon
                bool lit = Hovered(a), empty = w.Cargo ? w.GetNextCargo() == null : !what.energy && !what.sling && w.GetAmmoLevel() == 0f;
                // The game's: green, grey when empty, red when an empty one is pointed at.
                Color c = lit ? (empty ? Color.red : Screens.IconOn) : w == used ? warn : empty ? Screens.IconOff : Color.green;
                p.color = c; ((Image)dropF.GetValue(a)).color = c; s.Name.color = c;
                Count(a).color = empty && !lit ? Screens.IconOff : c;
                s.Bright.effectColor = new Color(c.r, c.g, c.b, 0.3f);
            }
        }

        private static Slot Make(Image p, RadialMenuAction a)
        {
            Text count = Count(a);
            // Each slice lies on top of the pictures before it, and would cut off the ends of the names.
            ((Image)backF.GetValue(a)).transform.SetAsFirstSibling();
            Slot s = new Slot { Icon = p, At = p.rectTransform.localPosition, Below = count.rectTransform.localPosition };
            p.rectTransform.localPosition = s.At + new Vector3(0f, 9f, 0f); // room for the name between picture and number
            count.rectTransform.localPosition = s.Below - new Vector3(0f, 15f, 0f);
            count.rectTransform.localScale = Vector3.one * 0.6f;           // the game has it at half
            // The pictures are thin lines, and lose light when they are drawn this small. Four faint ones right on top of it
            // give it back; beside it, as an outline has them, they only blur it.
            s.Bright = p.gameObject.AddComponent<Outline>();
            s.Bright.effectDistance = Vector2.zero;
            s.Name = Screens.Dial.Word(p.transform, 13f, 68f);            // as wide as the ring
            return s;
        }

        // How much larger it can get and still be on the screen.
        private static float Room(Transform m)
        {
            Canvas c = m.GetComponentInParent<Canvas>();
            if (c == null) return 1f;
            RectTransform all = (RectTransform)c.rootCanvas.transform;
            Vector2 at = all.InverseTransformPoint(m.position), half = all.rect.size / 2f;
            return Mathf.Min(half.x - Mathf.Abs(at.x), half.y - Mathf.Abs(at.y)) / (Of / 2f);
        }

        // The setting can be switched off in flight.
        private static void Undress(RadialMenuMain game, GameObject m)
        {
            dressed = false;
            m.transform.localScale = Vector3.one;
            if (under != null) { under.color = underWas; under.transform.SetSiblingIndex(layer); }
            ((TMP_Text)chosenF.GetValue(game)).rectTransform.sizeDelta = middleWas;
            foreach (RadialMenuAction a in Weapons(game).Where((x, i) => i < slots.Count && slots[i].Icon != null && slots[i].Icon == Icon(x)))
            {
                Slot s = slots.First(x => x.Icon == Icon(a));
                s.Icon.rectTransform.localPosition = s.At; Count(a).rectTransform.localPosition = s.Below; Count(a).rectTransform.localScale = Vector3.one * 0.5f;
                Object.Destroy(s.Bright); Object.Destroy(s.Name.gameObject);
            }
            slots.Clear();
            foreach (RadialMenuAction a in Aircraft(game).Concat(Weapons(game))) if (Icon(a) != null) { Sprite s; if (Icon(a).sprite != null && blunt.TryGetValue(Icon(a).sprite, out s)) Icon(a).sprite = s; if (Hovered(a)) a.Hover(); else a.UnHover(); }
        }
    }
}
