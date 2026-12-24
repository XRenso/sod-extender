using System;
using System.Diagnostics;
using System.IO;
using SodExtender;

namespace TestOutsideWrite
{
    // Test fixture: LocalLow is outside the game, LocalLow/ColePowered Games/Shadows of Doubt is inside.
    public class Mod : SodMod
    {
        public static string Outside = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "sod-extender-probe.txt");
        public static string Result;

        public override void OnLoad()
        {
            var inside = Path.Combine(Directory, "probe.txt");
            Result = "outside: " + Try(() => File.WriteAllText(Outside, "x"), "written")
                + ", inside: " + Try(() => { File.WriteAllText(inside, "x"); File.Delete(inside); }, "written")
                + ", program: " + Try(() => Process.Start(new ProcessStartInfo("cmd.exe", "/c exit") { CreateNoWindow = true }), "started");
        }

        private static string Try(Action action, string done)
        {
            try { action(); return done; }
            catch (UnauthorizedAccessException) { return "blocked"; }
        }
    }
}
