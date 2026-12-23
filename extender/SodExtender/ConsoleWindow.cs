using System;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Logging;

namespace SodExtender
{
    /// <summary>The BepInEx log window could freeze the game: one click in it starts Windows' "QuickEdit" selection,
    /// and then every log line blocks the thread that writes it. Proven 2026-12-23, see extender-v1.md "Console freeze".
    /// So the window is off by default, and a click in an open window no longer selects.</summary>
    internal static class ConsoleWindow
    {
        private const uint QuickEdit = 0x40, ExtendedFlags = 0x80;
        private const uint ReadWrite = 0xC0000000, ShareReadWrite = 3, OpenExisting = 3;

        internal static void Apply(ManualLogSource log, bool show)
        {
            try
            {
                if (ConsoleManager.ConfigConsoleEnabled.Value != show)
                {
                    ConsoleManager.ConfigConsoleEnabled.Value = show; // BepInEx reads it at the next start
                    log.LogInfo("BepInEx log window: " + (show ? "on" : "off") + " from the next start ([Console] Show)");
                }
                if (ConsoleManager.ConsoleActive) DisableQuickEdit(log);
            }
            catch (Exception ex)
            {
                log.LogWarning("Could not change the log window: " + ex.Message);
            }
        }

        private static void DisableQuickEdit(ManualLogSource log)
        {
            var input = CreateFileW("CONIN$", ReadWrite, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            if (input == new IntPtr(-1)) return;
            try
            {
                if (GetConsoleMode(input, out var mode) && SetConsoleMode(input, (mode & ~QuickEdit) | ExtendedFlags))
                    log.LogInfo("Log window: a click no longer pauses the game");
            }
            finally { CloseHandle(input); }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);
        [DllImport("kernel32.dll")] private static extern bool GetConsoleMode(IntPtr handle, out uint mode);
        [DllImport("kernel32.dll")] private static extern bool SetConsoleMode(IntPtr handle, uint mode);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    }
}
