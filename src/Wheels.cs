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

        private sealed class Slot { internal Image Icon; internal Outline Bright; internal TextMeshProUGUI Name; internal Vector3 At, Below; internal Vector2 Size; internal Sprite Fitted; internal string Called; internal float Beside; }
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
                float under = flat ? -16f : what == null ? -31f : -27f;
                if (what != null && (s.Fitted != p.sprite || s.Called != name)) Fit(s, a, under);
                s.Name.rectTransform.anchoredPosition = new Vector2(s.Beside, under);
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
            Slot s = new Slot { Icon = p, At = p.rectTransform.localPosition, Below = count.rectTransform.localPosition, Size = p.rectTransform.sizeDelta };
            p.rectTransform.localPosition = s.At + new Vector3(0f, 9f, 0f); // room for the name between picture and number
            count.rectTransform.localPosition = s.Below - new Vector3(0f, 15f, 0f);
            count.rectTransform.localScale = Vector3.one * 0.6f;           // the game has it at half
            // The pictures are thin lines, and lose light when they are drawn this small. Four faint ones right on top of it
            // give it back; beside it, as an outline has them, they only blur it.
            s.Bright = p.gameObject.AddComponent<Outline>();
            s.Bright.effectDistance = Vector2.zero;
            s.Name = Screens.Dial.Word(p.transform, 13f, 68f);            // as wide as the ring
            s.Name.fontSizeMin = 8f;                                      // or GUN 25MM POD does not fit between its lines
            return s;
        }

        // The game's pictures are up to 80 wide and the ring only 68, so at its sides the ends of a long weapon stick out of
        // it, and there is less room still where the picture is higher up. Moved over, and made smaller where that is not
        // enough. The name goes with it, and keeps clear of the middle too.
        private static void Fit(Slot s, RadialMenuAction a, float under)
        {
            s.Fitted = s.Icon.sprite; s.Called = s.Name.text;
            Vector3 at = s.At + new Vector3(0f, 9f, 0f);
            Vector2 full = s.Size;
            if (s.Icon.preserveAspect && s.Fitted != null)
            {
                Vector2 r = s.Fitted.rect.size;
                full = r * Mathf.Min(s.Size.x / r.x, s.Size.y / r.y);
            }
            Vector2 drawn = Vector2.Scale(full, Drawn(s.Fitted));
            float x, size;
            Ring.Fit(at.x, at.y, drawn.x / 2f, drawn.y / 2f, 0.7f, 60f, out x, out size);
            RectTransform count = Count(a).rectTransform;
            s.Icon.rectTransform.sizeDelta = s.Size * size;
            s.Icon.rectTransform.localPosition = new Vector3(x, at.y, at.z);
            count.localPosition = s.Below + new Vector3(count.IsChildOf(s.Icon.transform) ? 0f : x - at.x, -15f, 0f);
            float whole = s.Name.GetPreferredValues(s.Called, 1000f, 60f).x, wide = Mathf.Min(68f, whole), over;
            // Letters do not get smaller than fontSizeMin, so a name that is there already can only move.
            float least = Mathf.Clamp(whole * s.Name.fontSizeMin / s.Name.fontSizeMax / Mathf.Max(1f, wide), 0.75f, 1f);
            Ring.Fit(x, at.y + under, wide / 2f, 5f, least, 30f, out over, out size);
            s.Beside = over - x;
            s.Name.rectTransform.sizeDelta = new Vector2(wide * size + 0.5f, 60f);
        }

        // How much of its picture a weapon fills, across and up, as most leave a margin that differs from one to the next.
        // Measured once for each on a small copy, as the game's own cannot be read.
        private static readonly Dictionary<Sprite, Vector2> filled = new Dictionary<Sprite, Vector2>();
        private static Vector2 Drawn(Sprite s)
        {
            Vector2 part;
            if (s == null || s.packed) return Vector2.one;
            if (filled.TryGetValue(s, out part)) return part;
            const int W = 160, H = 80;
            Texture t = s.texture;
            RenderTexture small = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32), was = RenderTexture.active;
            Graphics.Blit(t, small, new Vector2(s.rect.width / t.width, s.rect.height / t.height), new Vector2(s.rect.x / t.width, s.rect.y / t.height));
            RenderTexture.active = small;
            Texture2D read = new Texture2D(W, H, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0f, 0f, W, H), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(small);
            Color32[] dots = read.GetPixels32();
            Object.Destroy(read);
            float x = 0f, y = 0f;                                         // the farthest from the middle, to either side
            for (int i = 0; i < dots.Length; i++)
            {
                Color32 d = dots[i];
                if (Mathf.Max(d.r, Mathf.Max(d.g, d.b)) * d.a < 0.1f * 255f * 255f) continue;
                x = Mathf.Max(x, Mathf.Abs((i % W + 0.5f) / W * 2f - 1f) + 1f / W);
                y = Mathf.Max(y, Mathf.Abs((i / W + 0.5f) / H * 2f - 1f) + 1f / H);
            }
            return filled[s] = x == 0f ? Vector2.one : new Vector2(x, y);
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
                s.Icon.rectTransform.localPosition = s.At; s.Icon.rectTransform.sizeDelta = s.Size; Count(a).rectTransform.localPosition = s.Below; Count(a).rectTransform.localScale = Vector3.one * 0.5f;
                Object.Destroy(s.Bright); Object.Destroy(s.Name.gameObject);
            }
            slots.Clear();
            foreach (RadialMenuAction a in Aircraft(game).Concat(Weapons(game))) if (Icon(a) != null) { Sprite s; if (Icon(a).sprite != null && blunt.TryGetValue(Icon(a).sprite, out s)) Icon(a).sprite = s; if (Hovered(a)) a.Hover(); else a.UnHover(); }
        }
    }
}
