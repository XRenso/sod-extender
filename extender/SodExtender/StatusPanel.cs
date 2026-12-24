using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace SodExtender
{
    /// <summary>The "SOD Extender" button on the game's Mods screen and the window it opens (ModsWindow).
    /// The button is a clone of the game's Back button. Every entry point catches and logs: a failure here must never
    /// break the game's own Mods screen.</summary>
    public static class StatusPanel
    {
        public const string ButtonName = "SodExtenderButton";
        public const string PanelName = "SodExtenderPanel";
        private const float CheckSeconds = 1f;

        private static readonly List<GameObject> _hidden = new();
        private static readonly string[] Frame = { "Background", "TopEmbelishment", "TopBar", "BottomBar" };
        private static GameObject _backdrop;
        private static ModsWindow _window;
        private static float _nextCheck;
        private static bool _broken;
        private static bool _wasVisible;

        /// <summary>Called every frame; adds the button once the Mods screen exists.</summary>
        internal static void Tick()
        {
            try
            {
                ModLogos.Tick();
                _window?.Tick();
            }
            catch (Exception ex)
            {
                _window = null; // no error in every frame
                Extender.LogError("Mods window failed: " + ex);
            }
            if (_broken || !Plugin.PanelEnabled || Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + CheckSeconds;
            try
            {
                EnsureButton();
                CloseIfLeft();
            }
            catch (Exception ex)
            {
                _broken = true; // do not retry every second
                Extender.LogError("Status panel button failed, panel is off: " + ex);
            }
        }

        public static RectTransform FindModsPanel()
        {
            var menu = MainMenuController.Instance;
            if (menu == null || menu.components == null) return null;
            for (var i = 0; i < menu.components.Count; i++)
            {
                var c = menu.components[i];
                if (c != null && c.component == MainMenuController.Component.mods) return c.rect;
            }
            return null;
        }

        /// <summary>The button object, or null if it is not there.</summary>
        public static Transform FindButton()
        {
            var panel = FindModsPanel();
            var area = panel == null ? null : panel.Find("ButtonArea");
            return area == null ? null : area.Find(ButtonName);
        }

        public static Transform FindPanel()
        {
            var panel = FindModsPanel();
            return panel == null ? null : panel.Find(PanelName);
        }

        private static void EnsureButton()
        {
            var panel = FindModsPanel();
            if (panel == null) return;
            var area = panel.Find("ButtonArea");
            var back = area == null ? null : area.Find("Back");
            if (back == null || area.Find(ButtonName) != null) return;

            var go = UnityEngine.Object.Instantiate(back.gameObject, area);
            go.name = ButtonName;
            var rect = go.GetComponent<RectTransform>();
            var backRect = back.GetComponent<RectTransform>();
            rect.anchoredPosition = backRect.anchoredPosition + new Vector2(backRect.sizeDelta.x + 16f, 0f);
            PanelUi.Rewire(go, "SOD Extender", OpenPanel);
        }

        /// <summary>The player left the Mods screen another way (Esc): next time it must show the mod list again.</summary>
        private static void CloseIfLeft()
        {
            var panel = FindPanel();
            var visible = panel != null && panel.gameObject.activeInHierarchy;
            if (_wasVisible && !visible) ClosePanel();
            _wasVisible = visible;
        }

        public static void OpenPanel()
        {
            var host = FindModsPanel();
            if (host == null) return;
            ClosePanel();

            PanelUi.Use(host);
            var root = PanelUi.Box(host, PanelName, PanelUi.Clear);
            root.Fill().GetComponent<Image>().raycastTarget = true; // no clicks on the menu behind it
            // The game's background lets the city through, and text over it is hard to read.
            var backdrop = PanelUi.Box(host.Find("Background"), "SodExtenderBackdrop", PanelUi.Window).Fill();
            backdrop.SetAsFirstSibling(); // under the thin frame of the background
            _backdrop = backdrop.gameObject;
            try
            {
                _window = new ModsWindow(root, ClosePanel);
                _window.ShowList();
                // The game's frame stays. Its title, list and buttons go away while ours are open; ClosePanel brings them back.
                for (var i = 0; i < host.childCount; i++)
                {
                    var child = host.GetChild(i).gameObject;
                    if (child == root.gameObject || !child.activeSelf || Frame.Contains(child.name)) continue;
                    child.SetActive(false);
                    _hidden.Add(child);
                }
            }
            catch
            {
                ClosePanel(); // never leave a half-built window over the game's screen
                throw;
            }
        }

        public static void ClosePanel()
        {
            _window = null;
            if (_backdrop != null) UnityEngine.Object.DestroyImmediate(_backdrop);
            _backdrop = null;
            foreach (var g in _hidden)
                if (g != null) g.SetActive(true);
            _hidden.Clear();
            var old = FindPanel();
            if (old != null)
            {
                old.gameObject.SetActive(false);
                old.name = "Old"; // it goes away at the end of the frame
                UnityEngine.Object.Destroy(old.gameObject);
            }
        }
    }
}
