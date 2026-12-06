namespace UCMIROR;

/// <summary>
/// Where the settings live. Not next to the executable, which is where they used to live and
/// is why they had to be entered again after every update: each version installs into its own
/// folder, so the old settings stayed behind with the old build. They now live in the user's
/// profile, outside anything an installer replaces, and survive updates and reinstalls.
///
/// %LOCALAPPDATA%\UCMIROR rather than %APPDATA%: these are machine-specific settings -
/// which monitor, which GPU, which cores - and following a roaming profile onto another PC
/// would carry over answers that are wrong there.
/// </summary>
internal static class UserData
{
    /// <summary>The settings folder, created on first use. Falls back to the app folder if the
    /// profile cannot be written to, so the app still runs from a read-only or odd location.</summary>
    public static string Dir { get; } = Resolve();

    public static string Config => Path.Combine(Dir, "mirror_config.json");
    public static string AppSettings => Path.Combine(Dir, "app_settings.json");
    public static string Log => Path.Combine(Dir, "mirror.log");

    private static string Resolve()
    {
        try
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(root))
            {
                string dir = Path.Combine(root, "UCMIROR");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }
        catch { /* fall through */ }
        return AppContext.BaseDirectory;
    }

    private static readonly string[] SettingsFiles = { "mirror_config.json", "app_settings.json" };

    /// <summary>
    /// Settings from before the rename, in %LOCALAPPDATA%\RedrixMirror, are MOVED here: copied
    /// over (never on top of a file already here), then the old copies, old logs and the old
    /// folder are removed, so no stale second set of settings is left behind. "Start at sign-in"
    /// is carried over to the new name and executable as well.
    /// </summary>
    public static void MigrateFromRedrixMirror()
    {
        try
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string old = Path.Combine(root, "RedrixMirror");
            if (Directory.Exists(old) && !SameDir(old, Dir))
            {
                bool allSafe = true;
                foreach (var name in SettingsFiles)
                {
                    string from = Path.Combine(old, name);
                    if (!File.Exists(from)) continue;
                    string to = Path.Combine(Dir, name);
                    try
                    {
                        if (!File.Exists(to)) File.Copy(from, to);
                        File.Delete(from);   // only reached once the settings are safely here
                    }
                    catch { allSafe = false; }
                }
                if (allSafe)
                {
                    foreach (var log in Directory.GetFiles(old, "mirror*.log*"))
                        try { File.Delete(log); } catch { }
                    // The folder itself only if nothing else is left in it: an old portable
                    // copy someone still keeps there is theirs to delete, not ours.
                    try { if (!Directory.EnumerateFileSystemEntries(old).Any()) Directory.Delete(old); } catch { }
                }
            }
        }
        catch { /* defaults instead - not worth failing a launch over */ }

        try
        {
            const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (k?.GetValue("RedrixMirror") != null)
            {
                if (k.GetValue("UCMIROR") == null)
                    k.SetValue("UCMIROR", $"\"{Environment.ProcessPath}\"");
                k.DeleteValue("RedrixMirror", throwOnMissingValue: false);
            }
        }
        catch { }
    }

    /// <summary>
    /// Fill in anything still missing from the app folder: first settings an older version left
    /// beside the executable (moved here, where the folder can be written to - the installer
    /// removes the ones in Program Files itself), then the installer's starting settings,
    /// default_config.json, which stays where it is for the next first run.
    /// An existing file in the profile is never overwritten.
    /// </summary>
    public static void MigrateFromAppFolder()
    {
        try
        {
            string app = AppContext.BaseDirectory;
            if (SameDir(app, Dir)) return;

            foreach (var name in SettingsFiles)
            {
                string from = Path.Combine(app, name);
                if (!File.Exists(from)) continue;
                string to = Path.Combine(Dir, name);
                try
                {
                    if (!File.Exists(to)) File.Copy(from, to);
                    File.Delete(from);   // fails quietly in Program Files; the installer cleans that
                }
                catch { }
            }

            string seed = Path.Combine(app, "default_config.json");
            if (File.Exists(seed) && !File.Exists(Config)) File.Copy(seed, Config);
        }
        catch { /* settings simply start at their defaults - not worth failing a launch over */ }
    }

    private static bool SameDir(string a, string b)
        => string.Equals(Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar),
                         Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar),
                         StringComparison.OrdinalIgnoreCase);
}
