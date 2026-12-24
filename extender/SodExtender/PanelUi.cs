using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SodExtender
{
    /// <summary>Building blocks of the mods window. The neon frame, the colours, the title font, the sounds and the gamepad support
    /// are the game's. Inside the frame everything is flat and plain, so that long texts stay readable.
    /// Sizes are in canvas units: the game's canvas is 1920 wide.</summary>
    internal static class PanelUi
    {
        internal static readonly Color Window = Hex(0x0C0A17), Row = Hex(0x19162E), Tile = Hex(0x2F2963), Off = Hex(0x453F6E), On = Hex(0xC9243F),
            Title = Hex(0xFFA4B7), Rule = Hex(0xDB5062), White = Hex(0xF6F3FC), Dim = Hex(0xC4BFD8), Red = Hex(0xFF3B4E), Amber = Hex(0xF0B050),
            Clear = new(0, 0, 0, 0);

        private static Color Hex(int rgb) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        private static GameObject _button, _scroll;
        private static TMP_Text _font, _titleFont;

        /// <summary>The game's objects to copy, from its Mods screen.</summary>
        internal static void Use(Transform modsScreen)
        {
            _button = modsScreen.Find("ButtonArea/Back").gameObject;
            _scroll = modsScreen.Find("Components/Scroll View").gameObject;
            _font = modsScreen.Find("Header/ModsInfoText").GetComponent<TMP_Text>();
            _titleFont = modsScreen.Find("Header/PanelTitle").GetComponent<TMP_Text>();
        }

        /// <summary>Text in the game's title font. Only for our own words: the font has no dash and no brackets.</summary>
        internal static TextMeshProUGUI TitleText(Transform parent, string text)
        {
            var title = Text(parent, text, 34f, Title, TextAlignmentOptions.Left, false);
            title.font = _titleFont.font;
            title.fontSharedMaterial = _titleFont.fontSharedMaterial;
            title.fontStyle = _titleFont.fontStyle;
            title.characterSpacing = _titleFont.characterSpacing;
            return title;
        }

        internal static RectTransform Box(Transform parent, string name, Color? colour = null)
        {
            var go = new GameObject(name);
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            if (colour != null)
            {
                var image = go.AddComponent<Image>();
                image.color = colour.Value;
                image.raycastTarget = false;
            }
            return rect;
        }

        /// <summary>Anchors to the parent's corners: distances from the left, top, right and bottom edges.</summary>
        internal static RectTransform Fill(this RectTransform r, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(left, bottom);
            r.offsetMax = new Vector2(-right, -top);
            return r;
        }

        /// <summary>A fixed size at a point of the parent: x and y are 0..1, the offset goes from there.</summary>
        internal static RectTransform At(this RectTransform r, float x, float y, float dx, float dy, float width, float height)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(x, y);
            r.anchoredPosition = new Vector2(dx, dy);
            r.sizeDelta = new Vector2(width, height);
            return r;
        }

        internal static TextMeshProUGUI Text(Transform parent, string text, float size, Color colour, TextAlignmentOptions align = TextAlignmentOptions.TopLeft, bool wrap = true)
        {
            var rect = Box(parent, "Text");
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = _font.font;
            tmp.fontSharedMaterial = _font.fontSharedMaterial;
            tmp.fontSize = size;
            tmp.color = colour;
            tmp.alignment = align;
            tmp.enableWordWrapping = wrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            tmp.richText = true;
            tmp.lineSpacing = 12f;
            tmp.text = text;
            return tmp;
        }

        /// <summary>A copy of a game button with our click. label null: no text.</summary>
        internal static ButtonController Button(Transform parent, string name, string label, Action onClick)
        {
            var go = UnityEngine.Object.Instantiate(_button, parent);
            go.name = name;
            Rewire(go, label ?? "", onClick);
            var bc = go.GetComponent<ButtonController>();
            bc.SetupReferences();
            var image = go.GetComponent<Image>();
            image.sprite = null; // no stripes under the text
            image.type = Image.Type.Simple;
            var border = go.transform.Find("Border");
            if (border != null) UnityEngine.Object.DestroyImmediate(border.gameObject);
            Paint(bc, Tile);
            bc.glowOnHighlight = false; // on a flat button the glow is white under white text; the corner marks show the hover
            bc.text.fontStyle = FontStyles.Normal;
            bc.nudgeOnClick = false; // the same as the buttons in the game's lists
            bc.buttonType = ButtonController.ButtonAudioType.forward;
            bc.selectableSearchParentHierarchyThreshold = 8;
            bc.allowLeftNavigation = bc.allowRightNavigation = bc.allowUpNavigation = bc.allowDownNavigation = true;
            return bc;
        }

        internal static void Paint(ButtonController button, Color colour)
        {
            button.SetButtonBaseColour(colour);
            button.background.color = colour;
        }

        /// <summary>A picture in the middle of a button; the text when a game update removed the picture.</summary>
        internal static void Icon(ButtonController button, string sprite, string text, float width, float height, float turn = 0f)
        {
            var picture = GameSprite(sprite);
            if (picture == null)
            {
                button.text.text = text;
                return;
            }
            var icon = Box(button.transform, "Icon", White).At(0.5f, 0.5f, 0f, 0f, width, height);
            icon.GetComponent<Image>().sprite = picture;
            icon.GetComponent<Image>().preserveAspect = true;
            icon.localRotation = Quaternion.Euler(0f, 0f, turn);
        }

        /// <summary>Turns a copied game button into ours: no inherited actions, our label, our click.</summary>
        internal static void Rewire(GameObject go, string label, Action onClick)
        {
            var bc = go.GetComponent<ButtonController>();
            var button = go.GetComponent<Button>();
            // A new event, not SetPersistentListenerState(Off): in this game a click still ran the copied "Back" action
            // and threw the player out to the main menu.
            button.onClick = new Button.ButtonClickedEvent();
            // The copied hover highlight lost its image, and every hover threw. Without it the button makes its own.
            var highlight = bc.additionalHighlightRect;
            bc.additionalHighlightRect = null;
            if (highlight != null && highlight.IsChildOf(go.transform)) UnityEngine.Object.DestroyImmediate(highlight.gameObject);
            bc.useAutomaticText = false;
            bc.text.text = label;
            // Unity's Button and the game's ButtonController both call onClick for the same mouse click, in the same frame.
            // Without this a switch turned off and on again at once (0.5.0).
            var lastFrame = -1;
            button.onClick.AddListener((UnityAction)(() =>
            {
                if (Time.frameCount == lastFrame) return;
                lastFrame = Time.frameCount;
                try { onClick(); }
                catch (Exception ex) { Extender.LogError("Status panel click failed: " + ex); }
            }));
        }

        /// <summary>A copy of the game's list without its rows. Rows go into its content.</summary>
        internal static ScrollRect List(Transform parent, string name, float left, float width, bool bar = true)
        {
            var go = UnityEngine.Object.Instantiate(_scroll, parent);
            go.name = name;
            go.GetComponent<RectTransform>().Fill(left, ContentTop, ScreenWidth - left - width, ContentBottom);
            var scroll = go.GetComponent<ScrollRect>();
            var content = scroll.content;
            for (var i = content.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(content.GetChild(i).gameObject);

            content.GetComponent<Image>().color = Clear;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = bar ? 6f : 0f;
            layout.padding = new RectOffset(0, 0, 0, 0);
            var fitter = content.GetComponent<ContentSizeFitter>();
            if (fitter == null) fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var track = scroll.verticalScrollbar.GetComponent<RectTransform>();
            track.anchorMin = new Vector2(1f, 0f);
            track.anchorMax = track.pivot = Vector2.one;
            track.anchoredPosition = Vector2.zero;
            track.sizeDelta = new Vector2(8f, 0f);
            Flat(track, Row);
            var handle = scroll.verticalScrollbar.handleRect;
            Flat(handle, On);
            handle.parent.GetComponent<RectTransform>().Fill();
            handle.sizeDelta = handle.anchoredPosition = Vector2.zero;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            scroll.viewport.Fill(0f, 0f, bar ? BarWidth : 0f, 0f);
            if (!bar)
            {
                scroll.verticalScrollbar = null;
                track.gameObject.SetActive(false);
            }
            return scroll;
        }

        private static void Flat(RectTransform r, Color colour)
        {
            var image = r.GetComponent<Image>();
            image.sprite = null;
            image.material = null;
            image.color = colour;
        }

        /// <summary>The room inside the game's frame, from the edges of its 1340x800 screen.</summary>
        internal const float ScreenWidth = 1340f, Side = 64f, Inner = ScreenWidth - 2 * Side, ContentTop = 164f, ContentBottom = 110f, BarWidth = 22f;

        /// <summary>A row of a list. The layout of the list gives it the full width.</summary>
        internal static RectTransform ListRow(ScrollRect list, string name, float height, Color colour)
        {
            var row = Box(list.content, name, colour);
            row.GetComponent<Image>().raycastTarget = true; // the wheel works over the whole row
            var size = row.gameObject.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = height;
            return row;
        }

        private static readonly System.Collections.Generic.Dictionary<string, Sprite> _sprites = new();

        /// <summary>A picture of the game by name; null when a game update removed it.</summary>
        private static Sprite GameSprite(string name)
        {
            if (_sprites.TryGetValue(name, out var known) && known != null) return known;
            foreach (var s in Resources.FindObjectsOfTypeAll<Sprite>())
                if (s.name is "Cog" or "TinyArrow") _sprites[s.name] = s;
            return _sprites.TryGetValue(name, out var found) ? found : null;
        }
    }
}
