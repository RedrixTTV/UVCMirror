namespace UVCMirror;

/// <summary>
/// Where the settings live. Not next to the executable, which is where they used to live and
/// is why they had to be entered again after every update: each version installs into its own
/// folder, so the old settings stayed behind with the old build. They now live in the user's
/// profile, outside anything an installer replaces, and survive updates and reinstalls.
///
/// %LOCALAPPDATA%\UVCMirror rather than %APPDATA%: these are machine-specific settings -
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
                string dir = Path.Combine(root, "UVCMirror");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }
        catch { /* fall through */ }
        return AppContext.BaseDirectory;
    }

    private static readonly string[] SettingsFiles = { "mirror_config.json", "app_settings.json" };

    /// <summary>The app's earlier names, newest first: their settings folders and sign-in values.</summary>
    private static readonly string[] OldNames = { "UCMIROR", "RedrixMirror" };

    /// <summary>
    /// Settings from before a rename - %LOCALAPPDATA%\UCMIROR (2.0.x) or \RedrixMirror (up to
    /// 1.23.0) - are MOVED here: copied over (never on top of a file already here, so the newest
    /// name wins), then the old copies, old logs and the old folder are removed, so no stale
    /// second set of settings is left behind. Profiles that were kept in the old settings folder
    /// (where the app folder was read-only) come along too. "Start at sign-in" is carried over
    /// to the new name and executable as well.
    /// </summary>
    public static void MigrateFromOldNames()
    {
        string root;
        try { root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); }
        catch { return; }

        foreach (var name in OldNames)
        {
            try
            {
                string old = Path.Combine(root, name);
                if (!Directory.Exists(old) || SameDir(old, Dir)) continue;

                bool allSafe = true;
                foreach (var file in SettingsFiles)
                    allSafe &= MoveIfSafe(Path.Combine(old, file), Path.Combine(Dir, file));

                string oldProfiles = Path.Combine(old, "profiles");
                if (Directory.Exists(oldProfiles))
                {
                    try { Directory.CreateDirectory(Profiles.Dir); } catch { }
                    foreach (var f in Directory.GetFiles(oldProfiles, "profile*.json"))
                        allSafe &= MoveIfSafe(f, Path.Combine(Profiles.Dir, Path.GetFileName(f)));
                    try { if (!Directory.EnumerateFileSystemEntries(oldProfiles).Any()) Directory.Delete(oldProfiles); } catch { }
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
            catch { /* defaults instead - not worth failing a launch over */ }
        }

        try
        {
            const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (k == null) return;
            foreach (var name in OldNames)
            {
                if (k.GetValue(name) == null) continue;
                if (k.GetValue("UVCMirror") == null)
                    k.SetValue("UVCMirror", $"\"{Environment.ProcessPath}\"");
                k.DeleteValue(name, throwOnMissingValue: false);
            }
        }
        catch { }
    }

    /// <summary>Copy <paramref name="from"/> to <paramref name="to"/> unless a file is already
    /// there, then delete the original. False if anything failed, so the old folder is kept.</summary>
    private static bool MoveIfSafe(string from, string to)
    {
        if (!File.Exists(from)) return true;
        try
        {
            if (!File.Exists(to)) File.Copy(from, to);
            File.Delete(from);   // only reached once the file is safely in its new place
            return true;
        }
        catch { return false; }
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
