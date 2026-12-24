using System;
using System.Collections;
using System.Linq;
using SodExtender;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static SodDevBridge.Api;

/// <summary>The status panel on the game's Mods screen. Needs the fixtures ExampleMod, TestBrokenLoad and
/// TestOverlap deployed and sod.extender.cfg [Panel] Enabled = true. Works on the object tree, so it runs
/// from the menu and from gameplay; it does not switch the visible menu screen.</summary>
public static class PanelTests
{
    private static string AllText(Transform root) =>
        string.Join("\n", root.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text));

    private static System.Collections.Generic.List<GameObject> Children(Transform t)
    {
        var list = new System.Collections.Generic.List<GameObject>();
        for (var i = 0; i < t.childCount; i++) list.Add(t.GetChild(i).gameObject);
        return list;
    }

    private static IEnumerator OpenPanel()
    {
        yield return WaitUntil(() => StatusPanel.FindButton() != null, 5f);
        Check(StatusPanel.FindButton() != null, "no SOD Extender button on the Mods screen (is [Panel] Enabled true?)");
        StatusPanel.FindButton().GetComponent<Button>().onClick.Invoke();
        yield return Wait(0.3f);
        Check(StatusPanel.FindPanel() != null, "the button did not open the panel");
    }

    private static IEnumerator ClosePanel()
    {
        var back = StatusPanel.FindPanel().Find("Page/ButtonArea/Back").GetComponent<Button>();
        back.onClick.Invoke();
        yield return Wait(0.3f);
    }

    private static Transform Part(string name) => StatusPanel.FindPanel().GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name == name);

    private static void Press(Transform button)
    {
        Check(button != null, "the button is missing");
        button.GetComponent<Button>().onClick.Invoke();
    }

    public static IEnumerator TestButtonAndPanelList()
    {
        yield return OpenPanel();
        var text = AllText(StatusPanel.FindPanel());
        Check(text.Contains("SOD Extender " + Plugin.Version), "version missing");
        foreach (var mod in Extender.Mods) Check(Part("Mod:" + mod.Name) != null, mod.Name + " has no row");
        Check(text.Contains("This mod did not start."), "a failed mod needs a plain reason");
        Check(!text.Contains("boom in OnLoad"), "the exact error belongs to Diagnostics");
        var failed = Part("Mod:TestBrokenLoad");
        Check(failed.Find("Mark") != null && failed.Find("Gear") == null, "a failed mod has a red mark and no settings");
        Check(failed.GetSiblingIndex() < Part("Mod:ExampleMod").GetSiblingIndex(), "failed mods come first");
        Check(Part("Mod:ExampleMod").Find("Gear") != null, "ExampleMod has settings: it needs the gear");
        Check(Part("Mod:TestOverlap").Find("Gear") == null, "TestOverlap has no settings");

        Press(Part("Right"));
        yield return Wait(0.2f);
        text = AllText(StatusPanel.FindPanel());
        Check(text.Contains("boom in OnLoad"), "error text of the failed mod missing in Diagnostics");
        Check(text.Contains("Player.Update"), "overlap line missing in Diagnostics");
        Press(StatusPanel.FindPanel().Find("Page/ButtonArea/Back"));
        yield return Wait(0.2f);
        Check(Part("Mod:ExampleMod") != null, "Back of Diagnostics must return to the list");
        yield return ClosePanel();
        Check(StatusPanel.FindPanel() == null, "panel is still there after Back");
    }

    /// <summary>Workshop mods show their picture, author and description.</summary>
    public static IEnumerator TestLogosAndDescriptions()
    {
        yield return OpenPanel();
        yield return Wait(1f); // one picture per frame
        var checkedMods = 0;
        foreach (var mod in Extender.Mods.Where(m => m.Directory != null && System.IO.File.Exists(System.IO.Path.Combine(m.Directory, "Preview.png"))))
        {
            var row = Part("Mod:" + mod.Name);
            Check(row.GetComponentInChildren<RawImage>().texture != null, mod.Name + ": no picture");
            Check(AllText(row).Length > mod.Name.Length + 60, mod.Name + ": no description: " + AllText(row));
            checkedMods++;
        }
        Check(checkedMods > 0, "needs a subscribed code mod with Preview.png");
        yield return ClosePanel();
    }

    /// <summary>What the mouse does: hover, click, leave. onClick.Invoke() alone missed the 0.4.0 bug.</summary>
    private static void MouseClick(GameObject target)
    {
        var e = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
        UnityEngine.EventSystems.ExecuteEvents.Execute(target, e, UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
        UnityEngine.EventSystems.ExecuteEvents.Execute(target, e, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        if (target != null) UnityEngine.EventSystems.ExecuteEvents.Execute(target, e, UnityEngine.EventSystems.ExecuteEvents.pointerExitHandler);
    }

    public static IEnumerator TestMouseClickStaysOnModsScreen()
    {
        yield return WaitUntil(() => StatusPanel.FindButton() != null, 5f);
        var menu = MainMenuController.Instance;
        // In gameplay the menu is closed and takes no clicks: open it as the pause menu.
        var opened = !menu.mainMenuActive;
        if (opened) menu.EnableMainMenu(true);
        try
        {
            yield return Wait(1f);
            menu.SetMenuComponent(MainMenuController.Component.mods);
            yield return Wait(1f);
            MouseClick(StatusPanel.FindButton().gameObject);
            yield return Wait(1f);
            Check(menu.currentComponent.component == MainMenuController.Component.mods, "the button left the Mods screen: " + menu.currentComponent.component);
            Check(StatusPanel.FindPanel() != null, "the button did not open the panel");
            foreach (var b in StatusPanel.FindPanel().GetComponentsInChildren<ButtonController>(false))
            {
                b.OnPointerEnter(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)); // threw in 0.4.0
                b.OnPointerExit(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
            }
            MouseClick(StatusPanel.FindPanel().Find("Page/ButtonArea/Back").gameObject);
            yield return Wait(1f);
            Check(StatusPanel.FindPanel() == null, "Back did not close the panel");
            Check(menu.currentComponent.component == MainMenuController.Component.mods, "Back of the panel left the Mods screen");
        }
        finally
        {
            menu.SetMenuComponent(MainMenuController.Component.mainMenuButtons);
            if (opened) menu.EnableMainMenu(false);
        }
        yield return Wait(1f);
    }

    public static IEnumerator TestGameModsScreenIntact()
    {
        var host = StatusPanel.FindModsPanel();
        Check(host != null, "no Mods screen");
        var before = Children(host).Where(g => g.name != StatusPanel.PanelName)
            .ToDictionary(g => g.GetInstanceID(), g => g.activeSelf);
        yield return OpenPanel();
        // while open, the game's own parts are hidden; after closing every one is back as it was
        yield return ClosePanel();
        foreach (var g in Children(host))
            if (before.TryGetValue(g.GetInstanceID(), out var was))
                Check(g.activeSelf == was, "Mods screen part changed: " + g.name);
        foreach (var name in new[] { "SettingsButtonsArea/RefreshButton", "SettingsButtonsArea/BrowseSteamWorkshopButton", "ButtonArea/Back" })
        {
            var t = host.Find(name);
            Check(t != null && t.gameObject.activeSelf, "game button missing or hidden: " + name);
            Check(t.GetComponent<Button>().onClick.GetPersistentEventCount() > 0, "game button lost its action: " + name);
        }
        Check(ModController.Instance != null && ModController.Instance.applyButton != null && ModController.Instance.workshopButton != null,
            "ModController buttons are gone");
        Check(host.Find("ButtonArea/Back").GetComponent<Button>().onClick.GetPersistentEventCount() == 2,
            "the game's Back button was rewired");
    }

    public static IEnumerator TestSettings()
    {
        var entry = (BepInEx.Configuration.ConfigEntry<bool>)Extender.Mods.First(m => m.Name == "ExampleMod").Config["General", "EnabledLogLine"];
        var start = entry.Value;
        yield return OpenPanel();
        Press(Part("Mod:ExampleMod").Find("Gear"));
        yield return Wait(0.2f);
        var row = Part("Setting:EnabledLogLine"); // never touch another mod's setting
        Check(row != null, "the gear did not open the settings");
        Press(row.Find("Toggle"));
        Check(entry.Value == !start, "toggle did not flip the setting");
        Check(row.Find("State").GetComponent<TMP_Text>().text == (start ? "Off" : "On"), "the word next to the toggle did not change");
        Press(row.Find("Toggle"));
        Check(entry.Value == start, "second click did not restore the setting");
        Press(StatusPanel.FindPanel().Find("Page/ButtonArea/Back"));
        yield return Wait(0.2f);
        Check(Part("Mod:ExampleMod") != null, "Back of the settings must return to the list");
        yield return ClosePanel();
    }

    /// <summary>Numbers, choices and the reset. ExampleMod gets test settings that are not saved to its file.</summary>
    public static IEnumerator TestNumbersChoicesAndReset()
    {
        var config = Extender.Mods.First(m => m.Name == "ExampleMod").Config;
        var saved = config.SaveOnConfigSet;
        config.SaveOnConfigSet = false;
        var size = config.Bind("Panel test", "Size", 0.5f, new BepInEx.Configuration.ConfigDescription("A number", new BepInEx.Configuration.AcceptableValueRange<float>(0f, 1f)));
        var mode = config.Bind("Panel test", "Mode", DayOfWeek.Sunday, "A choice");
        var key = config.Bind("Panel test", "Hotkey", KeyCode.F6, "A key");
        try
        {
            yield return OpenPanel();
            Press(Part("Mod:ExampleMod").Find("Gear"));
            yield return Wait(0.2f);
            Press(Part("Section:Panel test").Find("Tab"));
            yield return Wait(0.2f);
            Press(Part("Setting:Size").Find("Stepper/More"));
            Check(Mathf.Abs(size.Value - 0.55f) < 0.0001f, "number: " + size.Value);
            Check(Part("Setting:Size").Find("Stepper/Value").GetComponent<TMP_Text>().text.Contains("0.55"), "the number on the screen");
            Press(Part("Setting:Mode").Find("Stepper/Less"));
            Check(mode.Value == DayOfWeek.Saturday, "choice: " + mode.Value);
            Press(Part("Setting:Hotkey").Find("Key"));
            Check(AllText(Part("Setting:Hotkey")).Contains("Press a key"), "the key button does not wait");

            Press(Part("Right"));
            Check(size.Value != 0.5f, "one click must not reset");
            Press(Part("Right"));
            yield return Wait(0.2f);
            Check(size.Value == 0.5f && mode.Value == DayOfWeek.Sunday, "the second click resets");
            Check(Part("Setting:Size") != null, "the reset stays in the section");
            yield return ClosePanelFromSettings();
        }
        finally
        {
            config.Remove(size.Definition);
            config.Remove(mode.Definition);
            config.Remove(key.Definition);
            config.SaveOnConfigSet = saved;
        }
    }

    private static IEnumerator ClosePanelFromSettings()
    {
        yield return ClosePanel(); // to the list
        yield return ClosePanel();
        Check(StatusPanel.FindPanel() == null, "the window is still open");
    }

    /// <summary>Every page of every mod opens without an error.</summary>
    public static IEnumerator TestAllSettingsPagesOpen()
    {
        yield return OpenPanel();
        foreach (var name in Extender.Mods.Where(m => m.State == ModState.Loaded && m.Config != null && m.Config.Count > 0).Select(m => m.Name).ToList())
        {
            Press(Part("Mod:" + name).Find("Gear"));
            yield return null;
            var sections = StatusPanel.FindPanel().GetComponentsInChildren<Transform>(false).Where(t => t.name.StartsWith("Section:")).Select(t => t.name).ToList();
            foreach (var section in sections)
            {
                Press(Part(section).Find("Tab"));
                yield return null;
                Check(StatusPanel.FindPanel().GetComponentsInChildren<Transform>(false).Any(t => t.name.StartsWith("Setting:")), name + " " + section + ": empty page");
            }
            Press(StatusPanel.FindPanel().Find("Page/ButtonArea/Back"));
            yield return null;
        }
        yield return ClosePanel();
    }
}
