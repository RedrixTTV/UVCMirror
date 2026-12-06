# UCMIROR

[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20me%20a%20coffee-support%20UCMIROR-FFDD00?logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/redrixgt)
[![Latest release](https://img.shields.io/github/v/release/RedrixTTV/UCMIROR?label=download)](https://github.com/RedrixTTV/UCMIROR/releases/latest)
[![Licence: MIT](https://img.shields.io/badge/licence-MIT-blue)](LICENSE)

**Universal Capture Mirror.** A lightweight Windows tray app that mirrors a monitor, or just your game window, to a capture card: with proper HDR → SDR tone mapping, the mouse kept off the card's display, and the game's own audio on the card's HDMI audio. Built for dual-PC streaming setups.

![UCMIROR's Source & target page](docs/images/source.png)

**[Download](https://github.com/RedrixTTV/UCMIROR/releases/latest)** · **[Full guide](docs/GUIDE.md)** · **[Buy me a coffee](https://buymeacoffee.com/redrixgt)**

## Features

| | |
|---|---|
| **Monitor or window** | Mirror a whole screen, or one window so alt-tab never shows your desktop |
| **HDR → SDR** | BT.2390, Reinhard, Hable or ACES tone mapping on the GPU, with live paper white, exposure and grading. SDR passes through untouched |
| **Fits the card** | Fit, stretch, top strip for ultrawide, or a cropped region, rendered at the card's own 1920 × 1080 |
| **Game audio** | Forwards one application's audio to the capture card, digitally, while it keeps playing to your speakers |
| **Light on the game** | Render on the integrated graphics, capture limits on Windows 11 24H2, partial redraw, a CPU saver and the lowest GPU priority |
| **Mouse block** | Keeps the cursor off the card's display while mirroring, and off any display you pick while not |
| **Profiles** | Three complete copies of your settings that survive updates and uninstalls |
| **Tray** | Coloured status icon and quick settings for source, window, target, 60/30 fps and tone mapping |

## Requirements

- Windows 10 (2004 / 19041 or later) or Windows 11, 64-bit
- Any DirectX 11 GPU; integrated graphics are fine
- A capture card, which Windows sees as a display
- Windows 11 24H2 or later for the capture limits (everything else works without)

## Quick start

1. Run `UCMIROR-<version>-Setup.exe` from the [Releases page](https://github.com/RedrixTTV/UCMIROR/releases/latest), or use the portable `UCMIROR-<version>.exe`.
2. Set the capture card's display to **1920 × 1080 at 60 Hz** in Windows display settings.
3. Double-click the tray icon. On **Source & target**, pick your game (or a monitor) and set **Target monitor** to the capture card.
4. Press **Start mirroring**. For HDR games, adjust **Paper white** on the **Image** page; for game audio, set up the **Audio** page.

## A look around

| Source & target | About |
|---|---|
| ![Source and target settings](docs/images/source.png) | ![About page with the support link](docs/images/about.png) |
| **Image** | |
| ![Tone mapping and grading](docs/images/image.png) | |

Every page is explained in the **[guide](docs/GUIDE.md)**, and every setting key in the **[configuration reference](docs/CONFIGURATION.md)**.

## Anti-cheat and privacy

UCMIROR captures with documented Windows APIs (Desktop Duplication, Windows.Graphics.Capture and per-application audio loopback). It never injects into a game, hooks it or reads its memory. It runs without administrator rights and sends nothing over the network: there is no update check, and the links on the About page open in your browser only when you click them. What it changes on your system is listed in the [code signing policy](CODE_SIGNING_POLICY.md#what-ucmiror-changes-on-your-system).

**Use at your own risk.** UCMIROR comes with no warranty (see the licence). Builds aren't code-signed yet, so Windows SmartScreen may warn on first run.

## Build from source

1. Install the tools once: `winget install Microsoft.DotNet.SDK.9` and `winget install JRSoftware.InnoSetup`.
2. Double-click `build.bat`. You get `dist\UCMIROR-<version>.exe` and `dist\UCMIROR-<version>-Setup.exe`.
3. The version lives in `version.txt`; `bump.bat` raises it.

GitHub Actions builds the same files on every push and attaches them to each published release. Signing: [SIGNING.md](SIGNING.md) and [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

<details>
<summary>Project layout</summary>

```
Capture/             Desktop Duplication, Windows.Graphics.Capture, window and monitor lists
Render/              the render loop, D3D11 renderer, shaders, pacing, partial redraw, mouse block
Audio/               per-application audio loopback to the capture card (WASAPI)
Shell/               tray, tray menu, profiles, settings location, dwm.exe memory readout
UI/                  theme and the owner-drawn controls
SettingsForm.cs      the settings window
MirrorConfig.cs      every setting and its default
installer/           Inno Setup script and the first-run settings
```
</details>

## Files

Settings and log: `%LOCALAPPDATA%\UCMIROR`. Profiles: the `profiles` folder next to `UCMIROR.exe`.

## Licence and credits

Free software under the [MIT License](LICENSE). UCMIROR is based on [RitschyMirror](https://github.com/RitschyRigz/ritschy-mirror) by RitschyRigz (MIT), whose copyright notice is kept in the licence. Credits and third-party components: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

UCMIROR is not affiliated with or endorsed by Microsoft, NVIDIA, AMD, Intel or any capture-card maker. Product names are used only to describe compatibility.

If UCMIROR is useful to you, you can [buy me a coffee](https://buymeacoffee.com/redrixgt) (also on the app's About page).
