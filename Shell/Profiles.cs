using System.Text.Json;
using System.Text.Json.Nodes;

namespace UVCMirror;

/// <summary>
/// Three saved profiles: each one a complete copy of the app's settings - everything in
/// mirror_config.json, the app settings that are settings (not the remembered window position),
/// and whether the app starts at sign-in.
///
/// They are kept in a "profiles" folder NEXT TO UVCMirror.exe, so they outlive an update, a
/// reinstall and even an uninstall: the installer creates that folder writable for users and
/// never removes it. Where the exe's folder cannot be written (a portable copy somewhere
/// read-only), they fall back to %LocalAppData%\UVCMirror\profiles, and the Profile page says so.
///
/// A profile from an older version loads fine: settings it does not have keep their defaults,
/// and settings this version no longer knows are ignored - the same rules as mirror_config.json.
/// </summary>
internal static class Profiles
{
    public const int Count = 3;

    private static readonly Lazy<(string Dir, bool BesideExe)> Location = new(Resolve);

    public static string Dir => Location.Value.Dir;
    public static bool BesideExe => Location.Value.BesideExe;

    public static string PathOf(int slot) => Path.Combine(Dir, $"profile{slot}.json");

    private static (string, bool) Resolve()
    {
        string beside = Path.Combine(AppContext.BaseDirectory, "profiles");
        try
        {
            Directory.CreateDirectory(beside);
            string probe = Path.Combine(beside, ".write-test");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return (beside, true);
        }
        catch { /* read-only here: use the settings folder */ }

        string fallback = Path.Combine(UserData.Dir, "profiles");
        try { Directory.CreateDirectory(fallback); } catch { }
        return (fallback, false);
    }

    public sealed record Info(bool Exists, DateTime Saved, string AppVersion);

    /// <summary>What the Profile page shows for a slot. Never throws.</summary>
    public static Info Read(int slot)
    {
        try
        {
            string path = PathOf(slot);
            if (!File.Exists(path)) return new Info(false, default, "");
            var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            if (root?["mirror_config"] is not JsonObject) return new Info(false, default, "");
            DateTime saved = DateTime.TryParse((string?)root["saved"], out var d) ? d : File.GetLastWriteTime(path);
            return new Info(true, saved, (string?)root["app_version"] ?? "");
        }
        catch
        {
            return new Info(false, default, "");
        }
    }

    /// <summary>Save the current settings files (already written to disk) into a slot.</summary>
    public static void Save(int slot, string configPath, string appSettingsPath, bool startAtSignIn)
    {
        var app = ReadObject(appSettingsPath) ?? new JsonObject();
        foreach (var key in app.Select(kv => kv.Key).Where(IsUiState).ToList()) app.Remove(key);

        var root = new JsonObject
        {
            ["profile_format"] = 1,
            ["app_version"] = AppInfo.Version,
            ["saved"] = DateTime.Now.ToString("o"),
            ["start_at_sign_in"] = startAtSignIn,
            ["mirror_config"] = ReadObject(configPath) ?? new JsonObject(),
            ["app_settings"] = app,
        };
        Directory.CreateDirectory(Dir);
        MirrorConfig.WriteAtomically(PathOf(slot),
            root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    public sealed record Loaded(JsonObject MirrorConfig, JsonObject? AppSettings, bool? StartAtSignIn);

    /// <summary>Read a slot back. Null when it is empty or unreadable.</summary>
    public static Loaded? Load(int slot)
    {
        try
        {
            var root = JsonNode.Parse(File.ReadAllText(PathOf(slot))) as JsonObject;
            if (root?["mirror_config"] is not JsonObject cfg) return null;
            bool? signIn = root["start_at_sign_in"] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;
            return new Loaded((JsonObject)cfg.DeepClone(), root["app_settings"]?.DeepClone() as JsonObject, signIn);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>The remembered Settings window position and page: where the window was, not
    /// how the app is set up, so it is neither saved in a profile nor changed by loading one.</summary>
    public static bool IsUiState(string key) => key.StartsWith("ui_", StringComparison.OrdinalIgnoreCase);

    private static JsonObject? ReadObject(string path)
    {
        try { return JsonNode.Parse(File.ReadAllText(path)) as JsonObject; }
        catch { return null; }
    }
}
