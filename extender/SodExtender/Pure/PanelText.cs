using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

// PURE FILE: no game, Unity, BepInEx or Harmony types. Also compiled into the offline tests.
namespace SodExtender
{
    /// <summary>Words and numbers of the mods window.</summary>
    public static class PanelText
    {
        /// <summary>Keeps user text from being read as rich-text tags.</summary>
        public static string Safe(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return "<noparse>" + text.Replace("</noparse>", "") + "</noparse>";
        }

        public static string Count(int n, string one) => n + " " + one + (n == 1 ? "" : "s");

        public static string Summary(int mods, int needAttention)
            => Count(mods, "mod") + (needAttention == 0 ? "" : $" · {needAttention} {(needAttention == 1 ? "needs" : "need")} attention");

        /// <summary>"FixControlRoom" and "2. Fix_Control room" become "Fix Control Room" and "Fix Control room".</summary>
        public static string Words(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            var text = Regex.Replace(name.Replace('_', ' '), @"^\s*\d+[.)]\s*", "");
            text = Regex.Replace(text, @"(?<=[\p{Ll}\d])(?=\p{Lu}(\p{Ll}|\p{Lu}))", " ");
            text = Regex.Replace(text, @"(?<=\p{Lu})(?=\p{Lu}\p{Ll}{2})", " ");
            return Regex.Replace(text, @"\s+", " ").Trim();
        }

        /// <summary>The mod's own notes in its settings file, for example a version number.</summary>
        public static bool IsInternal(string description)
            => description != null && Regex.IsMatch(description, @"^\s*\(?internal\b|\bdo not (edit|change|touch)\b", RegexOptions.IgnoreCase);

        /// <summary>The game keeps about 250 characters of the Workshop page as plain text. The page often starts
        /// with the mod's name, and the cut is in the middle of a word.</summary>
        public static string Description(string raw, string name)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            var text = Regex.Replace(raw, @"\[/?(b|i|u|h\d|url|img|list|olist|quote|code|strike|spoiler|hr|table|tr|td|th|\*)(=[^\]]*)?\]", " ", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"\s+", " ").Trim();
            var cut = text.Length >= 245;
            if (!string.IsNullOrEmpty(name) && text.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                var rest = text.Substring(name.Length);
                // "Skip Intro Start the game": the name is a title. "SOD Performance makes...": it is a part of the sentence.
                var start = rest.TrimStart(' ', '-', ':', '.', '—', '–', '|');
                if (start.Length > 0 && !char.IsLower(start[0])) text = start;
            }
            if (cut && !".!?".Contains(text[^1]))
            {
                var end = Regex.Matches(text, @"[.!?](?=\s)").Select(m => m.Index + 1).LastOrDefault();
                if (end >= 80) text = text.Substring(0, end);
                else if (text.LastIndexOf(' ') is var space && space > 0) text = text.Substring(0, space) + "…";
            }
            return text;
        }

        /// <summary>What happened and what the player can do. The exact error is on the Diagnostics page.</summary>
        public static (string What, string Todo) Problem(string error)
        {
            error ??= "";
            if (error.StartsWith("needs a newer SOD Extender")) return ("This mod needs a newer SOD Extender.", "Update SOD Extender, then restart the game.");
            var missing = Regex.Match(error, @"missing dependencies: (.+?)\.?( Install |$)");
            if (missing.Success) return ("Another mod is missing: " + missing.Groups[1].Value + ".", "Install it, then restart the game.");
            if (Regex.IsMatch(error, @"^\d+ errors? in patches")) return ("Turned off: it had too many errors.", "Restart the game to try again. If it stops again, tell the mod's author.");
            return ("This mod did not start.", "Update the mod. If that does not help, send its author the error from Diagnostics.");
        }

        public static string Blocked(int count) => count == 1
            ? "SOD Extender stopped 1 action outside the game. See Diagnostics."
            : $"SOD Extender stopped {count} actions outside the game. See Diagnostics.";

        /// <summary>One click on the arrow of a number. About 20 clicks cover a range; without a range the default sets the size.</summary>
        public static double Step(bool whole, double? min, double? max, double standard)
        {
            var step = min != null && max != null && max > min && max - min < 1e6
                ? Nice((max.Value - min.Value) / 20)
                : Math.Pow(10, Math.Floor(Math.Log10(Math.Max(Math.Abs(standard), 1)))) / 10;
            return whole ? Math.Max(1, Math.Round(step)) : step;
        }

        private static double Nice(double x)
        {
            var size = Math.Pow(10, Math.Floor(Math.Log10(x)));
            return (x / size < 1.5 ? 1 : x / size < 3.5 ? 2 : x / size < 7.5 ? 5 : 10) * size;
        }

        /// <summary>The next value on the grid of the step, inside the range.</summary>
        public static double Next(double value, int direction, double step, double? min, double? max)
        {
            var next = Math.Round((value + direction * step) / step) * step;
            // From 0.33 with step 0.1: up is 0.4, not 0.5 or 0.3.
            if (direction > 0 && next - step > value + step * 1e-6) next -= step;
            if (direction < 0 && next + step < value - step * 1e-6) next += step;
            if (max != null) next = Math.Min(next, max.Value);
            if (min != null) next = Math.Max(next, min.Value);
            return Math.Round(next, 6);
        }

        public static string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    }
}
