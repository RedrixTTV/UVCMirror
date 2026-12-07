# UVCMirror 2.1.0 — Complete Guide

Guide for UVCMirror 2.1.0 · [Download](https://github.com/RedrixTTV/UVCMirror/releases) · [Support the project](https://buymeacoffee.com/redrixgt)

UVCMirror (formerly called UCMIROR) is a Windows tray app that mirrors a monitor, or a single window such as your game, to a capture card. It tone maps HDR to SDR on the GPU, fits the picture to the card, keeps your mouse off the card's display, and can send the game's own audio to the card's HDMI audio. The name comes from UVC (USB Video Class), the standard USB capture cards use to appear in Windows.

## 1. What UVCMirror is for

In a two-PC streaming setup the gaming PC sends its picture through an HDMI capture card to a second PC, which encodes and streams. On the gaming PC the capture card is just another monitor, and UVCMirror decides what goes on it.

```
 Gaming PC                                         Streaming PC
┌─────────────────────────────────────┐   HDMI    ┌──────────────────────┐
│ Game ──► your monitor               │  video +  │ Capture card (USB)   │
│   └─► UVCMirror ──► capture card  ────┼──audio───►│   ──► OBS / Discord  │
│       (tone map, fit, game audio)   │           └──────────────────────┘
└─────────────────────────────────────┘
```

| The usual way | Its catch | UVCMirror |
| --- | --- | --- |
| Duplicate displays in Windows | Both displays share one mode; an HDR game arrives grey and washed out | Tone maps HDR to SDR and renders at the card's own size |
| OBS Fullscreen Projector | Needs OBS on the gaming PC; the mouse wanders onto the card's display | No OBS needed; the mouse is kept off that display |
| Windows "Listen to this device" | Only forwards an input, so game audio goes out through your DAC and back in | Takes the game's own audio inside Windows, before any hardware |

UVCMirror only uses documented Windows capture APIs. It never injects into a game, hooks it or reads its memory, and it sends nothing over the network.

## 2. Installing and first start

| You need | Why |
| --- | --- |
| Windows 10 (2004 / 19041+) or 11, 64-bit | The app is built for it |
| Any DirectX 11 GPU | Integrated graphics are fine, and often the best place to render |
| Windows 11 24H2 (26100+) | Only for the capture limits; older builds switch them off |
| A capture card | Anything that appears in Windows as a display |

**Install:** run `UVCMirror-<version>-Setup.exe` from the [Releases page](https://github.com/RedrixTTV/UVCMirror/releases/latest). Choose **all users** (Program Files, admin prompt) or **just me** (no admin), then the shortcuts and whether it starts when you sign in. It starts in the tray when it finishes.

**Portable:** `UVCMirror-<version>.exe` runs on its own from anywhere. Settings are kept in the same place either way.

**Updating:** run the newer installer. It finds the existing install, closes UVCMirror, updates it in place and reopens it. Settings and profiles are kept. It also removes an install still called UCMIROR (this app's name in 1.24.0–2.0.5) or Redrix Mirror (up to 1.23.0) and moves its settings and saved profiles over.

**Uninstalling** removes the program, shortcuts and the sign-in entry, keeps your profiles, and asks whether to delete your settings too (default: keep them).

> Until releases are code-signed, Windows may show *"Windows protected your PC"*. Click **More info → Run anyway**.

### Setting it up for a capture card

1. **Set the card's display to 1920 × 1080 at 60 Hz** in Windows *Settings → System → Display*. Many cards claim 4K but only send 1080p over USB; at 4K they scale down inside the card (soft picture) and often only take 30 Hz.
2. **Double-click the tray icon** to open Settings.
3. On **Source & target**: **Source mode** `window` (just the game) or `monitor` (a whole screen); pick the **Window** or **Source monitor**; set **Target monitor** to the capture card. Leave **Bit depth** at `8` and the render size at 1920 × 1080.
4. Press **Start mirroring**. The tray icon turns green once frames reach the card.
5. For an **HDR game**, adjust **Paper white** and **Exposure** on **Image** while watching the stream. Changes show straight away.
6. For **game audio**, open **Audio**: turn on forwarding, pick the game, set **Play to** to the capture card, then **Restart render**.
7. To keep it all, **Save here** on a **Profile**, and on **About** turn on **Start UVCMirror when I sign in** and **Start mirroring automatically**.

## 3. Window, tray and status

![The Source & target page](images/source.png)

The settings window follows your Windows light or dark mode and accent colour. The pages run down the sidebar. Each card is a list of settings: the name and a one-line hint on the left, the control on the right.

| At the top right of every page | Does |
| --- | --- |
| **Start / Stop mirroring** | Turns the mirror on and off |
| **Restart render** | Rebuilds the mirror; settings marked *render restart* take effect |
| **Close** | Hides the window; UVCMirror keeps running in the tray |

The **status** at the foot of the sidebar shows the frame rate being delivered, the present mode and the audio route. Its dot matches the tray icon:

| Tray icon / dot | Meaning |
| --- | --- |
| Red (grey dot) | Stopped |
| Orange | Starting, or on but nothing has reached the card yet |
| Green | Mirroring: frames are reaching the card |
| Red dot | Stopped with an error (see the log) |

**Tray menu:** double-click opens Settings. Right-click for Start / Stop mirroring, Settings…, Open log and Exit, plus quick settings:

| Menu item | Does |
| --- | --- |
| **Source monitor ▸** | Mirror this monitor (switches the source mode to *monitor*) |
| **Window ▸** | Mirror this window (switches the source mode to *window*) |
| **Target monitor ▸** | Draw on this display |
| **60 fps / 30 fps** | Present mode, applies live |
| **HDR tone mapping** | On or off, applies live |

A new source, window or target while mirroring restarts the render for you. The Start menu also has **UVCMirror Settings**, which opens straight into the window.

## 4. Source & target

**Capture source** (render restart)

| Setting | Does |
| --- | --- |
| Source mode | `monitor` mirrors a whole screen; `window` mirrors one application, so alt-tab never shows your desktop |
| Source monitor | The screen to mirror. Remembered by the monitor itself, so reordering monitors doesn't lose it |
| Window | The application to mirror. Remembered by program name and title. **↻** refreshes the list |
| Target monitor | The display to draw on: your capture card |

**Output**

| Setting | Does |
| --- | --- |
| Layout mode | `fit` (all of it, black bars if needed), `stretch` (fill, ignoring shape), `top_strip` (along the top, for ultrawide), `crop_region` (the rectangle from Crop). Same shape on both sides: all but `crop_region` look identical |
| Keep the mouse off the target display | Pushes the mouse back if it strays onto the card's display. On by default, live |
| Bit depth | **Leave at 8 for a capture card.** 10 only helps a true 10-bit display, and costs a conversion in `dwm.exe` |
| Render width / height | The size the mirror draws at, 1920 × 1080 by default. Match the card's display mode |

## 5. Image

**Tone mapping** is only used for an **HDR source**; SDR passes through untouched, and switching HDR on or off while it runs is noticed.

| Setting | Does |
| --- | --- |
| Tone mapping enabled | HDR → SDR conversion. Leave on |
| Operator | `bt2390` (default, ITU-R BT.2390: mid-tones untouched, highlights rolled off), `reinhard`, `hable`, `aces` |
| Applied to | `luminance` (default) keeps hues true; `channel` is punchier but bright colours drift towards white or yellow |
| Highlight desaturation | How much very bright colours fade towards white (luminance only) |
| Paper white (nits) | **The main brightness control** for HDR: raise it if the stream looks dark |
| Source peak (nits) | The source's brightest; set it near your game's or monitor's peak |

**Grading** (any source): Exposure in stops (+1 doubles), Saturation, Contrast and Gamma (1 = unchanged).

**Output quality:** *Dither the output* adds invisible noise before rounding to 8 bits so skies don't band. Leave on.

**While mirroring:** *Vertical offset* moves the picture for a card that crops an edge; *Show mouse cursor* draws the cursor in (off by default); *Prevent sleep and display power-off* keeps the PC awake while mirroring (on).

## 6. Sync & frames

| Setting | Does |
| --- | --- |
| Present mode | `vsync60` (60 fps, right for a 60 Hz card) or `vsync30` (halves the mirror's work). Fixed, because many cards report one refresh rate and accept any |
| Skip frames that did not change | A still scene costs almost nothing. Leave on |
| CPU saver | Wakes once per output frame instead of per game frame and mouse move (1,200 wake-ups a second down to 60 in testing). Same picture and latency. On, live |
| Only redraw what changed | Copies and shades only changed regions, bit-identical to a full redraw. On, render restart |
| Less video memory in dwm.exe | No spare window copy in `dwm.exe` (about 8 MB at 1080p, 33 MB at 4K). Off; turn off again if the output is black |
| Render thread priority | `above` (default), `normal`, `below` (game first), `highest` (uneven frame times on an idle GPU) |
| Tight capture limit | Window capture on Windows 11 24H2+. Off: Windows sends at most twice the output rate. On: measures the game and holds it to about 10% above, a third fewer copies at 200+ fps; falls back at once if frames run short |
| Run capture on its own thread | Overlaps capture with the vsync wait: a little more CPU, steadier pacing. Render restart |
| CPU affinity | Cores the mirror may use. None ticked = all, which is right for most setups. Render restart |

## 7. GPU

The **Graphics adapters** card lists every GPU, with the one drawing the mirror marked. If that is the *Microsoft Basic Render Driver*, the CPU is drawing every pixel: install or repair the graphics driver.

| Setting | Does |
| --- | --- |
| GPU priority | −7 to 7 against other apps; default −7, so the game always goes first |
| Capture format | `auto` (8-bit for SDR, FP16 for HDR), `fp16`, or `rgba8` (SDR only, half the memory traffic). Render restart |
| Render GPU | `auto`: a monitor source stays on its own GPU, a window source uses the card's GPU. `high_performance`: the GPU with most video memory. A number: that adapter. **Pick your integrated graphics to keep the mirror off the game's GPU** (a monitor source is then captured through Windows.Graphics.Capture). Render restart |
| Ask Windows for the high-performance GPU | Windows' per-app graphics preference; only with Render GPU `high_performance`, read at start |

## 8. Crop

Only for Layout mode `crop_region`. **X** and **Y** are the top-left corner and **Width** and **Height** the size, as fractions of the source (X 0.25, Y 0, Width 0.5, Height 1 shows the middle half). Live.

## 9. Audio

Sends one application's audio to the capture card's HDMI audio while it keeps playing to your speakers. The card gets the exact samples the game made, not your DAC's output.

| Setting | Does |
| --- | --- |
| Forward audio to the capture card | On or off (off by default) |
| Audio source | `process`: one application only. `device`: everything on your default output, notifications and voice chat included |
| Application | Program name without `.exe`, or a process ID. Pick from the list or type one that isn't running yet |
| Include the application's child processes | Leave on: many games and launchers play audio from another process |
| Play to | The capture card's playback device, not your speakers |
| Buffer (ms) | Absorbs the drift between your PC's and the card's clocks. 80 ms suits most; raise for clicks, lower for lag |
| Sample format | `32` (float, no conversion) or `16` for a device that refuses float |

Audio settings apply on **Start mirroring** and **Restart render**. Problems go to the log and never interrupt the picture. Per-application capture needs Windows 10 2004 or later.

## 10. Display, Profile and About

**Display** keeps the mouse off chosen displays while UVCMirror is **not** mirroring, for a capture card's display that stays on. Click **Block** on a display to light it up; click again to free it. At least one display always stays free, and the display the Settings window is on can't be blocked (*UVCMirror is open here*). Every desktop display is listed, including EDID passthroughs and USB displays; a display set to *Duplicate* must be set to *Extend* first. While mirroring, *Keep the mouse off the target display* decides instead. It watches the cursor rather than hooking the mouse, so it never holds up input in games.

**Profile** has three slots. **Save here** stores every setting (every page, plus start at sign-in and automatic mirroring) and asks before replacing one; **Load** puts them back and offers to restart the render. Profiles live in a `profiles` folder next to `UVCMirror.exe`, which the installer makes writable and never removes, so they survive updates and uninstalls. Copy a `profileN.json` to move one to another PC.

![The About page](images/about.png)

**About** shows the version and credits, and has:

| Item | Does |
| --- | --- |
| Buy me a coffee | Opens the project's [support page](https://buymeacoffee.com/redrixgt) in your browser, only when clicked |
| Repository and original project links | Open in your browser when clicked |
| Start UVCMirror when I sign in | Starts in the tray at sign-in |
| Start mirroring automatically | Starts mirroring as soon as UVCMirror launches |
| Open the log | Opens `mirror.log` in Notepad |

UVCMirror never checks for updates or contacts anything over the network. New versions are on the [Releases page](https://github.com/RedrixTTV/UVCMirror/releases).

## 11. When settings apply

| When | Settings |
| --- | --- |
| **Live** (within a quarter of a second) | Everything on Image and Crop, present mode, skip unchanged frames, CPU saver, render thread priority, tight capture limit, GPU priority, layout, mouse blocking, Display page |
| **Render restart** | Source mode, monitors and window, bit depth, render size, capture format, render GPU, partial redraw, less video memory in dwm.exe, threading, CPU affinity |
| **Start mirroring / Restart render** | Audio |

Settings save the moment they change. The full list of keys is in the [configuration reference](CONFIGURATION.md).

## 12. How it works

**Capture.** A monitor source uses DXGI Desktop Duplication on the monitor's own GPU, which also reports the changed and moved rectangles and hands the mouse pointer over separately. A window source, or a monitor source rendered on another GPU, uses Windows.Graphics.Capture; on Windows 11 24H2+ the mirror tells Windows the most frames it wants (the capture limit), so frames it would drop are never copied off the game's GPU.

**Pacing.** The source is the only clock. The render thread waits for a frame (never polls or spins), and with CPU saver sleeps on a high-resolution waitable timer until just before each present is due, then takes the newest frame. It never raises the system timer resolution.

**Rendering.** A D3D11 flip-model swap chain on a borderless window covering the target display. One pixel shader decodes the source (scRGB for HDR, sRGB for SDR), tone maps with BT.2390 or the chosen operator, grades, dithers and writes 8-bit output. With partial redraw only stale regions are shaded, through scissor rectangles, and passed to `Present1` as dirty rectangles; everything is redrawn on any setting change and every 120 frames as a safety net.

**Audio.** WASAPI process loopback (`VAD\Process_Loopback`) captures the chosen process tree, and a shared-mode render client plays to the card. A ring buffer sized by *Buffer (ms)* absorbs the clock drift, topping up with silence rather than stalling.

**Resilience.** A supervisor restarts a failed render session, releasing every window, swap chain and capture it made. `dwm.exe`'s memory is written to the log at start, every five minutes and after each stop, so a leak is easy to tell from Windows holding buffers.

**Light on the game.** GPU priority −7, an efficiency-mode (EcoQoS) process while not mirroring, cursor blocking by polling distance rather than a mouse hook, and skipping unchanged frames.

## 13. Keeping the game smooth

Biggest first, tested on an RTX 4080 SUPER with a 1440p HDR monitor and a 1080p60 USB card:

1. **Render on the integrated graphics** (*GPU → Render GPU*). The mirror then never competes with the game for the main GPU.
2. **Plug the capture card into the motherboard's** HDMI/DisplayPort, so its display belongs to the integrated graphics and the main GPU drops out of the output side.
3. **Match the card's mode to the render size** (1920 × 1080 at 60 Hz). The log warns if they differ.
4. **Leave bit depth at 8.** The log warns if it's 10.
5. **Let the capture limit work** (Windows 11 24H2+): look for `Capture throttled` in the log. At 200+ fps, also turn on **Tight capture limit**.
6. **Cap the game's frame rate.** Windows may composite every game frame for capture, so 240 fps costs four times 60.
7. **Use vsync30** if 30 fps on stream is acceptable.

Capturing always costs a little on the game's GPU; avoiding that would mean hooking the game, which is what anti-cheat looks for.

## 14. Troubleshooting

**The log** (*About → Open the log*, or the tray menu) is `%LOCALAPPDATA%\UVCMirror\mirror.log`:

| Log line | Means |
| --- | --- |
| `Output rendered by: ...` | Which GPU draws the mirror, and why |
| `WARNING: that is a SOFTWARE renderer` | The CPU is drawing: fix the graphics driver |
| `capture=WGC (cross-GPU)` / `capture=Desktop Duplication` | Which capture path a monitor source took |
| `Direct scan-out: not possible, because ...` | What makes Windows composite each frame |
| `Capture throttled: ...` / `Tight capture limit: ...` | The capture limits at work |
| `output_bit_depth is 10 but the target display is SDR` | Set Bit depth to 8 |
| `Render size ... differs from the target's mode` | Match them |
| `Audio: no running process matches "..."` | Start the app, then Restart render |

| Problem | Fix |
| --- | --- |
| Grey, washed-out picture | HDR source not tone mapped: turn on *Tone mapping enabled* |
| Too dark or bright | Paper white first, then Exposure |
| Neon or yellowish bright colours | *Applied to: luminance*, a little more highlight desaturation |
| Banding | *Dither the output* on |
| Blocky on the streaming PC | Card at 1080p60, card on a USB 3 port, then check the streaming app's bitrate |
| Edge cut off | *Vertical offset* |
| Occasional stutter on stream | Turn *Tight capture limit* off; check the game runs above 60 fps |
| Mirroring won't start | Read the last log lines: window not running (press ↻, pick it again), another program using Desktop Duplication, or a monitor unplugged |
| Card shows nothing | *Target monitor* must be the card; the icon stays orange until frames arrive |
| Output is black | Turn *Less video memory in dwm.exe* off |
| No game audio | Forwarding on and Restart render pressed; app running and matching; *Play to* is the card; card selected as audio source on the streaming PC |
| Audio clicks / lags | Raise / lower *Buffer (ms)* |
| Audio doubled | Turn off Windows' *Listen to this device* |
| Notifications on stream | *Audio source: process* |

**Resetting everything:** Exit from the tray, delete `%LOCALAPPDATA%\UVCMirror\mirror_config.json` (and `app_settings.json` for start-up options), and start UVCMirror again.

## 15. Files and building

| File | Holds |
| --- | --- |
| `%LOCALAPPDATA%\UVCMirror\mirror_config.json` | Every mirror and audio setting ([reference](CONFIGURATION.md)) |
| `%LOCALAPPDATA%\UVCMirror\app_settings.json` | Start at sign-in, automatic mirroring, window position |
| `%LOCALAPPDATA%\UVCMirror\mirror.log` | What the mirror did and why |
| `profiles\profile1-3.json` next to `UVCMirror.exe` | Saved profiles |

**Building:** install `winget install Microsoft.DotNet.SDK.9` and `winget install JRSoftware.InnoSetup`, then double-click `build.bat`. You get `dist\UVCMirror-<version>.exe` (self-contained) and `dist\UVCMirror-<version>-Setup.exe`. The version lives in `version.txt`; `bump.bat` raises it (2.1.0 → 2.2.0, and 2.9.x → 3.0.0, never 2.10.0; `bump.bat patch` and `bump.bat major` also work).

**Releases:** commit the new `version.txt`, then publish a release on GitHub tagged `v<version>`. The workflow builds it, signs it once SignPath is set up ([SIGNING.md](https://github.com/RedrixTTV/UVCMirror/blob/main/SIGNING.md)), and attaches the installer, the portable exe and a source zip.
