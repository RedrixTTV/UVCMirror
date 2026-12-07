# UVCMirror – mirror a monitor or game window to a capture card (HDR to SDR)

[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20me%20a%20coffee-support%20UVCMirror-FFDD00?logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/redrixgt)
[![Latest release](https://img.shields.io/github/v/release/RedrixTTV/UVCMirror?label=download)](https://github.com/RedrixTTV/UVCMirror/releases/latest)
[![Licence: MIT](https://img.shields.io/badge/licence-MIT-blue)](LICENSE)

**UVCMirror** (formerly called UCMIROR) is a free, open-source Windows tray app for **dual-PC streaming**. It mirrors a monitor, or just your game window, to an **HDMI capture card**, with proper **HDR → SDR tone mapping** (no more grey, washed-out stream), the mouse kept off the capture display, and the **game's own audio** sent to the card's HDMI audio. A lighter alternative to duplicating your display or running the OBS Fullscreen Projector on the gaming PC. The name comes from **UVC** (USB Video Class), the standard USB capture cards use.

![UVCMirror's Source & target page](docs/images/source.png)

**[Download](https://github.com/RedrixTTV/UVCMirror/releases/latest)** · **[Website](https://redrixttv.github.io/UVCMirror/)** · **[Full guide](docs/GUIDE.md)** · **[Buy me a coffee](https://buymeacoffee.com/redrixgt)**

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

1. Run `UVCMirror-<version>-Setup.exe` from the [Releases page](https://github.com/RedrixTTV/UVCMirror/releases/latest), or use the portable `UVCMirror-<version>.exe`.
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

## Questions

**How do I mirror my game to a capture card for dual-PC streaming?** Set the card's display to 1920 × 1080 at 60 Hz, pick your game window as the source and the capture card as the target, and press Start mirroring. The streaming PC sees it through the card.

**Why does my HDR game look grey or washed out on the capture card?** Capture cards take SDR. UVCMirror tone maps HDR to SDR on the GPU (BT.2390 by default); raise Paper white if it looks dark.

**How do I get game audio to the capture card without "Listen to this device"?** The Audio page captures one application's audio inside Windows and plays it to the card's HDMI audio, while the game keeps playing to your speakers.

**Which capture cards work?** Any card Windows shows as a display (HDMI capture cards from Elgato, AVerMedia, generic USB 3 cards and others). 1080p60 cards work best set to 1920 × 1080 at 60 Hz.

## Anti-cheat and privacy

UVCMirror captures with documented Windows APIs (Desktop Duplication, Windows.Graphics.Capture and per-application audio loopback). It never injects into a game, hooks it or reads its memory. It runs without administrator rights and sends nothing over the network: there is no update check, and the links on the About page open in your browser only when you click them. What it changes on your system is listed in the [code signing policy](CODE_SIGNING_POLICY.md#what-uvcmirror-changes-on-your-system).

**Use at your own risk.** UVCMirror comes with no warranty (see the licence). Builds aren't code-signed yet, so Windows SmartScreen may warn on first run.

## Build from source

1. Install the tools once: `winget install Microsoft.DotNet.SDK.9` and `winget install JRSoftware.InnoSetup`.
2. Double-click `build.bat`. You get `dist\UVCMirror-<version>.exe` and `dist\UVCMirror-<version>-Setup.exe`.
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

Settings and log: `%LOCALAPPDATA%\UVCMirror`. Profiles: the `profiles` folder next to `UVCMirror.exe`.

## Licence and credits

Free software under the [MIT License](LICENSE). UVCMirror is based on [RitschyMirror](https://github.com/RitschyRigz/ritschy-mirror) by RitschyRigz (MIT), whose copyright notice is kept in the licence. Credits and third-party components: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

UVCMirror is not affiliated with or endorsed by Microsoft, the OBS Project, NVIDIA, AMD, Intel or any capture-card maker. Product names are used only to describe compatibility.

If UVCMirror is useful to you, you can [buy me a coffee](https://buymeacoffee.com/redrixgt) (also on the app's About page).
