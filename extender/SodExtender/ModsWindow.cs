using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static SodExtender.PanelUi;

namespace SodExtender
{
    /// <summary>The pages of the mods window: the list, the settings of one mod, and the diagnostics.
    /// StatusPanel opens and closes it.</summary>
    internal sealed class ModsWindow
    {
        internal const string BackPath = "ButtonArea/Back";
        private const float Pad = 20f, SideWidth = 300f, Gap = 12f;
        private const string DimText = "<color=#C4BFD8>", RestartText = "<color=#F0B050>Restart the game to apply</color>";
        private const float RowRight = 280f; // the room for the switch and the gear

        private readonly RectTransform _root;
        private readonly Action _close;
        private List<ModSettingsData> _gameMods = new();
        private RectTransform _page;
        private float _listPosition = 1f;
        private ConfigEntryBase _waitsForKey;
        private Action _keyDone;
        private int _askedAt;

        internal ModsWindow(RectTransform root, Action close)
        {
            _root = root;
            _close = close;
        }

        /// <summary>Every frame while the window is open.</summary>
        internal void Tick()
        {
            if (_waitsForKey != null) ReadKey();
        }

        // ---- the list of mods

        internal void ShowList()
        {
            NewPage();
            // The place of a row does not depend on its switch: a row must not jump away under the mouse.
            var mods = Extender.Mods.OrderBy(m => m.State == ModState.Failed ? 0 : m.Blocked.Count > 0 ? 1 : 2).Concat(NotLoaded()).ToList();
            var restart = GameMods.OrderChanged || mods.Any(ChangesAfterRestart);
            Header(null, "SOD Extender " + Plugin.Version, restart ? RestartText : PanelText.Summary(mods.Count, Extender.Mods.Count(m => m.State == ModState.Failed)));
            var list = List(_page, "Mods", Side, Inner);
            ButtonController first = null;
            foreach (var mod in mods)
            {
                var gear = ModRow(list, mod, list);
                first ??= gear;
            }
            if (mods.Count == 0) Text(ListRow(list, "Empty", 120f, Row), "No code mods yet. Subscribe to one in the Steam Workshop.", 24f, Dim, TextAlignmentOptions.Center).rectTransform.Fill(Pad, 0f, Pad);
            var back = Footer(_close, "Diagnostics", ShowDiagnostics);
            Button(back.transform.parent, "Order", "Load order", () => ShowOrder(null, 0)).GetComponent<RectTransform>().At(1f, 0.5f, -SideWidth - Gap, 0f, SideWidth, 52f);
            Canvas.ForceUpdateCanvases();
            list.verticalNormalizedPosition = _listPosition;
            Focus(first ?? back);
        }

        private ButtonController ModRow(ScrollRect list, ModRecord mod, ScrollRect scroll)
        {
            var loaded = Extender.Mods.Contains(mod);
            var failed = loaded && mod.State == ModState.Failed;
            var blocked = mod.Blocked.Count;
            var row = ListRow(list, "Mod:" + mod.Name, 132f, Row);
            if (failed || blocked > 0) Mark(row, failed ? Red : Amber);
            var info = InfoOf(mod);
            Logo(row, mod, info, 104f).At(0f, 0.5f, 20f, 0f, 104f, 104f);

            var by = string.IsNullOrEmpty(info?.creator) ? "" : "<size=80%>" + DimText + " \u2014 " + PanelText.Safe(info.creator) + "</color></size>";
            Text(row, PanelText.Safe(mod.Name) + by, 29f, loaded ? White : Dim, wrap: false).rectTransform.Fill(146f, 16f, RowRight, 78f);
            var description = PanelText.Description(info?.summary, mod.Name);
            string body;
            if (ChangesAfterRestart(mod))
                body = "<color=#F0B050>" + (loaded ? "Turns off" : "Turns on") + " after a restart.</color>\n" + PanelText.Safe(description);
            else if (failed)
            {
                var (what, todo) = PanelText.Problem(mod.Error);
                body = "<color=#FF8A9A>" + PanelText.Safe(what) + "</color>\n" + PanelText.Safe(todo);
            }
            else body = blocked > 0 ? "<color=#F0B050>" + PanelText.Blocked(blocked) + "</color>\n" + PanelText.Safe(description) : PanelText.Safe(description);
            Text(row, body, 22f, Dim).rectTransform.Fill(146f, 56f, RowRight, 10f);

            ButtonController onOff = null;
            if (info != null)
                onOff = Switch(row, 112f, () => info.enabled, () =>
                {
                    _listPosition = scroll.verticalNormalizedPosition;
                    GameMods.SetEnabled(info, !info.enabled);
                    ShowList();
                });
            if (failed || Entries(mod).Count == 0) return onOff;
            var gear = Button(row, "Gear", null, () =>
            {
                _listPosition = scroll.verticalNormalizedPosition;
                ShowSettings(mod, null);
            });
            gear.GetComponent<RectTransform>().At(1f, 0.5f, -20f, 0f, 72f, 72f);
            Icon(gear, "Cog", "...", 40f, 40f);
            return gear;
        }

        /// <summary>Code mods that are in the game's list, but were off when the game started.</summary>
        private IEnumerable<ModRecord> NotLoaded()
            => _gameMods.Where(g => (GameMods.HasCode(g) || GameMods.HasPlugins(g)) && !Extender.Mods.Any(m => InfoOf(m)?.Pointer == g.Pointer))
                .Select(g => new ModRecord { Name = g.name, Directory = GameMods.Folder(g) }).ToList();

        private bool ChangesAfterRestart(ModRecord mod) => InfoOf(mod) is { } info && info.enabled != Extender.Mods.Contains(mod);

        // ---- the load order

        /// <summary>moved and direction: the row that the player has just moved keeps the gamepad selection.</summary>
        private void ShowOrder(string moved, int direction)
        {
            var position = moved == null ? 1f : _page.GetComponentInChildren<ScrollRect>().verticalNormalizedPosition;
            NewPage();
            Header(null, "Load order", GameMods.OrderChanged ? RestartText : "The mod at the top loads first");
            var list = List(_page, "Order", Side, Inner);
            void Group(string title) => Text(ListRow(list, "Title", 48f, Clear), title, 25f, Title, TextAlignmentOptions.BottomLeft).rectTransform.Fill(Pad, 0f, Pad, 8f);
            var plugins = _gameMods.Where(GameMods.HasPlugins).ToList();
            if (plugins.Count > 0)
            {
                Group("Always first"); // BepInEx loads them before the game lists its mods
                foreach (var mod in plugins) OrderRow(list, mod, "");
                Group("Your order");
            }
            var code = _gameMods.Where(GameMods.HasCode).ToList();
            ButtonController focus = null;
            for (var i = 0; i < code.Count; i++)
            {
                var mod = code[i];
                var row = OrderRow(list, mod, (i + 1).ToString());
                if (i > 0) Arrow("Up", 90f, -Pad - 72f, code[i - 1], -1);
                if (i < code.Count - 1) Arrow("Down", -90f, -Pad, code[i + 1], 1);

                void Arrow(string name, float turn, float x, ModSettingsData place, int way)
                {
                    var arrow = Button(row, name, null, () =>
                    {
                        GameMods.Move(mod, place);
                        ShowOrder(mod.directory, way);
                    });
                    arrow.GetComponent<RectTransform>().At(1f, 0.5f, x, 0f, 60f, 48f);
                    Icon(arrow, "TinyArrow", name, 18f, 40f, turn);
                    if (focus == null || (moved == mod.directory && way == direction)) focus = arrow;
                }
            }
            if (code.Count == 0) Text(ListRow(list, "Empty", 120f, Row), "No code mods yet.", 24f, Dim, TextAlignmentOptions.Center).rectTransform.Fill(Pad, 0f, Pad);
            var back = Footer(ShowList, null, null);
            Canvas.ForceUpdateCanvases();
            list.verticalNormalizedPosition = position;
            Focus(focus ?? back);
        }

        private static RectTransform OrderRow(ScrollRect list, ModSettingsData mod, string number)
        {
            var row = ListRow(list, "Order:" + mod.name, 64f, Row);
            Text(row, number, 24f, Dim, TextAlignmentOptions.Left, false).rectTransform.Fill(Pad, 0f, Inner - 80f);
            var name = PanelText.Safe(mod.name) + (mod.enabled ? "" : "<size=80%>" + DimText + " \u2014 off</color></size>");
            Text(row, name, 26f, mod.enabled ? White : Dim, TextAlignmentOptions.Left, false).rectTransform.Fill(number.Length == 0 ? Pad : 70f, 0f, 180f);
            return row;
        }

        private static void Mark(RectTransform row, Color colour)
        {
            var mark = Box(row, "Mark", colour);
            mark.anchorMin = Vector2.zero;
            mark.anchorMax = new Vector2(0f, 1f);
            mark.pivot = new Vector2(0f, 0.5f);
            mark.anchoredPosition = Vector2.zero;
            mark.sizeDelta = new Vector2(6f, 0f);
        }

        /// <summary>What the game knows about the mod: author, description, folder of the picture. Null when it is not in its list.</summary>
        private ModSettingsData InfoOf(ModRecord mod)
            => _gameMods.FirstOrDefault(g => SameFolder(g.workshopPath, mod.Directory) || SameFolder(g.directory, mod.Directory));

        private static bool SameFolder(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try { return string.Equals(Path.GetFullPath(a).TrimEnd('/', '\\'), Path.GetFullPath(b).TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }

        private static RectTransform Logo(Transform parent, ModRecord mod, ModSettingsData info, float size)
        {
            var box = Box(parent, "Logo", Tile);
            var picture = Box(box, "Picture").Fill().gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            picture.color = Clear;
            var folder = File.Exists(Path.Combine(mod.Directory ?? "", "Preview.png")) ? mod.Directory : info?.workshopPath;
            if (!ModLogos.Show(folder, picture))
            {
                var letter = mod.Name.FirstOrDefault(char.IsLetterOrDigit);
                Text(box, letter == 0 ? "?" : char.ToUpperInvariant(letter).ToString(), size * 0.45f, Dim, TextAlignmentOptions.Center).rectTransform.Fill();
            }
            return box;
        }

        // ---- the settings of one mod

        /// <summary>What the player may change. "Internal, do not edit" is for the mod itself: not shown and not reset.</summary>
        private static List<ConfigEntryBase> Entries(ModRecord mod) => mod.Config == null ? new List<ConfigEntryBase>()
            : mod.Config.Keys.ToList().Select(k => mod.Config[k]).Where(e => !PanelText.IsInternal(e.Description?.Description)).ToList();

        private void ShowSettings(ModRecord mod, string section)
        {
            NewPage();
            var entries = Entries(mod);
            var sections = entries.Select(e => e.Definition.Section).Distinct().ToList();
            section ??= sections[0];
            Header(mod, mod.Name, PanelText.Count(entries.Count, "setting"));

            var side = List(_page, "Sections", Side, SideWidth, bar: false);
            foreach (var name in sections)
            {
                var row = ListRow(side, "Section:" + name, 52f, Clear); // ten fit without scrolling
                var chosen = name == section;
                var tab = Button(row, "Tab", null, () => ShowSettings(mod, name));
                tab.GetComponent<RectTransform>().Fill();
                Paint(tab, chosen ? Tile : Window);
                var label = Text(row, PanelText.Safe(PanelText.Words(name)), 23f, chosen ? White : Dim, TextAlignmentOptions.Left, false);
                label.rectTransform.Fill(Pad, 0f, 48f);
                label.enableAutoSizing = true; // a long name gets smaller before it is cut
                label.fontSizeMin = 19f;
                label.fontSizeMax = 23f;
                Text(row, entries.Count(e => e.Definition.Section == name).ToString(), 20f, Dim, TextAlignmentOptions.Right, false).rectTransform.Fill(SideWidth - 60f, 0f, 16f);
                if (chosen) Mark(row, Red);
            }

            var list = List(_page, "Settings", Side + SideWidth + Gap, Inner - SideWidth - Gap);
            ButtonController first = null;
            foreach (var entry in entries.Where(e => e.Definition.Section == section))
            {
                var control = SettingRow(list, entry);
                first ??= control;
            }

            ButtonController reset = null;
            var sure = false;
            var back = Footer(ShowList, "Reset to default", () =>
            {
                if (!sure)
                {
                    sure = true;
                    reset.text.text = "Click again to reset all";
                    return;
                }
                foreach (var entry in entries) Set(entry, entry.DefaultValue);
                ShowSettings(mod, section);
            }, "Saved at once. Some need a restart.");
            reset = _page.Find("ButtonArea/Right").GetComponent<ButtonController>();
            Canvas.ForceUpdateCanvases();
            list.verticalNormalizedPosition = 1f;
            Focus(first ?? back);
        }

        private ButtonController SettingRow(ScrollRect list, ConfigEntryBase entry)
        {
            var control = entry.SettingType == typeof(bool) ? 210f : 300f;
            var width = Inner - SideWidth - Gap - BarWidth - Pad - control;
            var about = entry.Description?.Description ?? "";
            var row = ListRow(list, "Setting:" + entry.Definition.Key, 76f, Row);
            var name = Text(row, PanelText.Safe(PanelText.Words(entry.Definition.Key)), 26f, White);
            var text = Text(row, PanelText.Safe(about), 21f, Dim);
            // The row is as high as its text: the player must be able to read all of it.
            var nameHeight = name.GetPreferredValues(name.text, width, 0f).y;
            var textHeight = about.Length == 0 ? 0f : text.GetPreferredValues(text.text, width, 0f).y + 4f;
            var size = row.GetComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = Mathf.Max(80f, nameHeight + textHeight + 34f);
            name.rectTransform.Fill(Pad, 16f, control, 0f);
            text.rectTransform.Fill(Pad, 16f + nameHeight + 4f, control, 0f);
            name.overflowMode = text.overflowMode = TextOverflowModes.Overflow;

            var type = entry.SettingType;
            if (type == typeof(bool)) return Toggle(row, entry);
            if (type == typeof(KeyCode)) return KeyButton(row, entry);
            if (IsNumber(type) || Choices(entry) != null) return Stepper(row, entry);
            var value = Text(row, PanelText.Safe(entry.BoxedValue?.ToString() is { Length: > 0 } s ? s : "(empty)"), 22f, Dim, TextAlignmentOptions.Right, false);
            value.rectTransform.At(1f, 0.5f, -Pad, 0f, control - Pad - 16f, 44f);
            return null;
        }

        private static ButtonController Toggle(RectTransform row, ConfigEntryBase entry)
            => Switch(row, Pad, () => (bool)entry.BoxedValue, () => Set(entry, !(bool)entry.BoxedValue));

        /// <summary>A switch with the word On or Off to its left. right: the distance from the right edge of the row.</summary>
        private static ButtonController Switch(RectTransform row, float right, Func<bool> isOn, Action flip)
        {
            var state = Text(row, "", 23f, Dim, TextAlignmentOptions.Right, false);
            state.name = "State";
            state.rectTransform.At(1f, 0.5f, -right - 100f, 0f, 60f, 44f);
            ButtonController button = null;
            RectTransform knob = null;
            void Refresh()
            {
                var on = isOn();
                state.text = on ? "On" : "Off";
                state.color = on ? White : Dim;
                Paint(button, on ? On : Off);
                knob.At(on ? 1f : 0f, 0.5f, on ? -6f : 6f, 0f, 32f, 32f);
            }
            button = Button(row, "Toggle", null, () =>
            {
                try { flip(); }
                finally { Refresh(); }
            });
            button.GetComponent<RectTransform>().At(1f, 0.5f, -right, 0f, 86f, 44f);
            knob = Box(button.transform, "Knob", White);
            Refresh();
            return button;
        }

        private static ButtonController Stepper(RectTransform row, ConfigEntryBase entry)
        {
            var frame = Box(row, "Stepper").At(1f, 0.5f, -Pad, 0f, 260f, 50f);
            Box(frame, "Field", Window).Fill(50f, 0f, 50f, 0f);
            var value = Text(frame, "", 24f, White, TextAlignmentOptions.Center, false);
            value.name = "Value";
            value.rectTransform.Fill(60f, 0f, 60f, 0f);
            void Refresh() => value.text = PanelText.Safe(IsNumber(entry.SettingType)
                ? PanelText.Number(Convert.ToDouble(entry.BoxedValue, CultureInfo.InvariantCulture)) : PanelText.Words(entry.BoxedValue?.ToString()));
            ButtonController Arrow(string name, int direction)
            {
                var arrow = Button(frame, name, null, () =>
                {
                    try { Move(entry, direction); }
                    finally { Refresh(); }
                });
                arrow.GetComponent<RectTransform>().At(direction < 0 ? 0f : 1f, 0.5f, 0f, 0f, 50f, 50f);
                Icon(arrow, "TinyArrow", direction < 0 ? "<" : ">", 18f, 40f, direction < 0 ? 180f : 0f);
                return arrow;
            }
            var less = Arrow("Less", -1);
            Arrow("More", 1);
            Refresh();
            return less;
        }

        private ButtonController KeyButton(RectTransform row, ConfigEntryBase entry)
        {
            ButtonController button = null;
            void Refresh() => button.text.text = PanelText.Safe(entry.BoxedValue.ToString());
            button = Button(row, "Key", "", () =>
            {
                _keyDone?.Invoke();
                _waitsForKey = entry;
                _askedAt = Time.frameCount;
                _keyDone = Refresh;
                button.text.text = "Press a key";
            });
            button.GetComponent<RectTransform>().At(1f, 0.5f, -Pad, 0f, 260f, 50f);
            Refresh();
            return button;
        }

        private static readonly KeyCode[] Keys = Enum.GetValues(typeof(KeyCode)).Cast<KeyCode>().Distinct()
            .Where(k => k != KeyCode.None && k < KeyCode.Mouse0) // no mouse buttons and no gamepad
            .Except(new[] { KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.AltGr, KeyCode.LeftWindows, KeyCode.RightWindows }) // Alt+Tab is not a choice
            .ToArray();

        private void ReadKey()
        {
            if (!Input.anyKeyDown || Time.frameCount == _askedAt) return; // Enter on the button is not the answer
            foreach (var key in Keys)
            {
                if (!Input.GetKeyDown(key)) continue;
                var entry = _waitsForKey;
                _waitsForKey = null;
                try { if (key != KeyCode.Escape) Set(entry, key is KeyCode.Backspace or KeyCode.Delete ? KeyCode.None : key); }
                catch (Exception ex) { Extender.LogError($"Setting {entry.Definition.Key}: {ex}"); }
                _keyDone?.Invoke();
                _keyDone = null;
                return;
            }
        }

        /// <summary>BepInEx checks the range and writes the .cfg file at once.</summary>
        private static void Set(ConfigEntryBase entry, object value) => entry.BoxedValue = value;

        private static bool IsNumber(Type type) => type != null && !type.IsEnum && Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal;

        /// <summary>The values to choose from: an enum or a list that the mod gave. Null: free text.</summary>
        private static List<object> Choices(ConfigEntryBase entry)
        {
            var allowed = entry.Description?.AcceptableValues;
            if (allowed?.GetType().GetProperty("AcceptableValues")?.GetValue(allowed) is Array values) return values.Cast<object>().ToList();
            return entry.SettingType.IsEnum ? Enum.GetValues(entry.SettingType).Cast<object>().Distinct().ToList() : null;
        }

        private static void Move(ConfigEntryBase entry, int direction)
        {
            var choices = Choices(entry);
            if (choices != null)
            {
                var at = choices.IndexOf(entry.BoxedValue);
                Set(entry, choices[(at + direction + choices.Count) % choices.Count]);
                return;
            }
            var range = entry.Description?.AcceptableValues;
            double? Limit(string name) => range?.GetType().GetProperty(name)?.GetValue(range) is { } v ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : null;
            double? min = Limit("MinValue"), max = Limit("MaxValue");
            var type = entry.SettingType;
            var whole = Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.UInt64;
            var step = PanelText.Step(whole, min, max, Convert.ToDouble(entry.DefaultValue, CultureInfo.InvariantCulture));
            var next = PanelText.Next(Convert.ToDouble(entry.BoxedValue, CultureInfo.InvariantCulture), direction, step, min, max);
            Set(entry, Convert.ChangeType(next, type, CultureInfo.InvariantCulture));
        }

        // ---- diagnostics

        private void ShowDiagnostics()
        {
            NewPage();
            Header(null, "Diagnostics", "For mod authors and bug reports");
            var list = List(_page, "Lines", Side, Inner);
            Group(list, "Errors", "No errors.", Extender.Mods.Where(m => m.State == ModState.Failed).Select(m => (m.Name, m.Error)));
            Group(list, "Stopped outside the game", "Nothing was stopped.", Extender.Mods.SelectMany(m => m.Blocked.Select(b => (m.Name, "Tried to " + b))));
            Group(list, "Mods that change the same part of the game. Usually this is fine", "None.", Extender.Conflicts.Select(c =>
            {
                var cut = c.IndexOf(": ", StringComparison.Ordinal);
                return cut < 0 ? (c, "") : (c.Substring(0, cut), c.Substring(cut + 2));
            }));
            var back = Footer(ShowList, null, null);
            Canvas.ForceUpdateCanvases();
            list.verticalNormalizedPosition = 1f;
            Focus(back);
        }

        private static void Group(ScrollRect list, string title, string empty, IEnumerable<(string Name, string Text)> lines)
        {
            Text(ListRow(list, "Title", 52f, Clear), title, 25f, Title, TextAlignmentOptions.BottomLeft).rectTransform.Fill(Pad, 0, Pad, 6f);
            var any = false;
            foreach (var (name, text) in lines)
            {
                any = true;
                Line2(list, PanelText.Safe(name) + "\n" + DimText + PanelText.Safe(text) + "</color>");
            }
            if (!any) Line2(list, DimText + empty + "</color>");
        }

        private static void Line2(ScrollRect list, string text)
        {
            var row = ListRow(list, "Line2", 60f, Row);
            var tmp = Text(row, text, 22f, White);
            var size = row.GetComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = tmp.GetPreferredValues(text, Inner - BarWidth - 2 * Pad, 0f).y + 24f;
            tmp.rectTransform.Fill(Pad, 12f, Pad, 0f);
            tmp.overflowMode = TextOverflowModes.Overflow;
        }

        // ---- parts of every page

        private void NewPage()
        {
            _waitsForKey = null;
            _keyDone = null;
            _gameMods = GameMods.All();
            if (_page != null)
            {
                _page.gameObject.SetActive(false);
                _page.name = "Old";
                UnityEngine.Object.Destroy(_page.gameObject); // not at once: the click of its button still runs
            }
            _page = Box(_root, "Page").Fill();
        }

        /// <summary>The title on the left, a short line on the right. A mod shows its picture and its name in the plain font.</summary>
        private void Header(ModRecord mod, string title, string line)
        {
            var head = Box(_page, "Header").At(0.5f, 1f, 0f, -92f, Inner, 56f);
            if (mod == null) TitleText(head, title).rectTransform.Fill(0f, 0f, 420f);
            else
            {
                Logo(head, mod, InfoOf(mod), 44f).At(0f, 0.5f, 0f, -1f, 44f, 44f);
                Text(head, PanelText.Safe(title), 31f, Title, TextAlignmentOptions.Left, false).rectTransform.Fill(60f, 0f, 200f);
            }
            Text(head, line, 23f, Dim, TextAlignmentOptions.Right, false).rectTransform.Fill(Inner - (mod == null ? 400f : 190f));
            Box(_page, "Rule", Rule).At(0.5f, 1f, 0f, -151f, Inner, 2f);
        }

        /// <summary>Back on the left, one more action on the right, a hint between them. Returns Back.</summary>
        private ButtonController Footer(Action back, string label, Action action, string hint = "")
        {
            var foot = Box(_page, "ButtonArea").At(0.5f, 0f, 0f, 46f, Inner, 52f);
            var button = Button(foot, "Back", "Back", back);
            button.buttonType = ButtonController.ButtonAudioType.back;
            button.GetComponent<RectTransform>().At(0f, 0.5f, 0f, 0f, SideWidth, 52f);
            if (label != null) Button(foot, "Right", label, action).GetComponent<RectTransform>().At(1f, 0.5f, 0f, 0f, SideWidth, 52f);
            Text(foot, hint, 21f, Dim, TextAlignmentOptions.Center, false).rectTransform.Fill(SideWidth + 10f, 0f, SideWidth + 10f);
            return button;
        }

        /// <summary>A gamepad or the arrow keys need a selected button to start from. The mouse does not.</summary>
        private static void Focus(ButtonController button)
        {
            if (button == null || InputController.Instance == null || InputController.Instance.mouseInputMode) return;
            button.button.Select();
        }
    }
}
