using System.Reflection;

namespace UVCMirror;

/// <summary>
/// Central app metadata (version from the assembly, repo/copyright for the About page).
///
/// The upstream project this is based on stays credited here, on the About page and in LICENSE,
/// because its MIT terms require the original notice to travel with the code. UVCMirror makes no
/// network requests of its own; the links on the About page open in the browser when clicked.
/// </summary>
internal static class AppInfo
{
    public const string Name = "UVCMirror";
    public const string FullName = "Capture card mirror";
    public const string Copyright = "© 2026 Redrix — MIT License";

    /// <summary>This project's repository, linked on the About page.</summary>
    public const string RepoUrl = "https://github.com/RedrixTTV/UVCMirror";

    /// <summary>The project's Buy Me a Coffee page, opened from About only when clicked.</summary>
    public const string SupportUrl = "https://buymeacoffee.com/redrixgt";

    /// <summary>Upstream project this is derived from, credited on the About page.</summary>
    public const string UpstreamName = "RitschyMirror";
    public const string UpstreamAuthor = "RitschyRigz";
    public const string UpstreamUrl = "https://github.com/RitschyRigz/ritschy-mirror";

    /// <summary>Clean version "1.5.0" (major.minor.build) from the assembly.</summary>
    public static string Version
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v is null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }
}
