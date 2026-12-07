# Code signing policy

> UVCMirror is applying to the SignPath Foundation open-source programme. Releases are unsigned until it is accepted.

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

## What is signed

Only files built by this repository's GitHub Actions workflow (`.github/workflows/build.yml`) from the public source in [RedrixTTV/UVCMirror](https://github.com/RedrixTTV/UVCMirror):

- `UVCMirror.exe` (released as the portable `UVCMirror-<version>.exe`, and installed by the installer)
- `UVCMirror-<version>-Setup.exe`

Every signing request is approved by hand. Nothing built elsewhere, and no third-party file, is signed with the project's certificate.

## Team roles

| Role | Members |
|---|---|
| Committers and reviewers | [RedrixTTV](https://github.com/RedrixTTV) |
| Approvers (approve each signing request) | [RedrixTTV](https://github.com/RedrixTTV) |

All members use multi-factor authentication on GitHub and SignPath.

## Privacy

UVCMirror does not send any information to any networked system. It talks only to Windows, the graphics driver and the audio devices on your own PC. Settings and the log stay in `%LOCALAPPDATA%\UVCMirror`, and saved profiles in the `profiles` folder next to `UVCMirror.exe`. The links on the About page (Buy me a coffee, this repository, the original project) open a web page in your browser only when you click them.

## What UVCMirror changes on your system

UVCMirror runs as a normal user, without administrator rights. While mirroring it captures the display or window you choose, draws it on the display you choose (usually a capture card) and, if you turn it on, plays one application's audio to the output you choose. It never changes display modes, Windows sound settings or other programs.

- **Mouse:** with "Keep the mouse off the target display" on (or displays blocked on the Display page), it keeps the cursor off those displays by moving it back and limiting it with `ClipCursor`, and releases it when it stops.
- **Sleep:** while mirroring it asks Windows to keep the display awake, as a video player does, and stops asking when mirroring stops.
- **Its own process only:** priority, CPU affinity, GPU scheduling priority and efficiency mode (EcoQoS) of UVCMirror itself, from its settings.
- **Registry (current user):** the optional "Start UVCMirror when I sign in" value under `Run`, and, only if you choose it on the GPU page, Windows' graphics preference for `UVCMirror.exe` under `DirectX\UserGpuPreferences`. Turning either off removes it.
- **Installer:** installs to Program Files with an uninstaller, optional shortcuts and the optional sign-in value, and a `profiles` folder that users can write to. It removes an older install of the same app (including one named UCMIROR or Redrix Mirror). Uninstalling removes the program, shortcuts and sign-in value, keeps the `profiles` folder, and asks before deleting your settings.
