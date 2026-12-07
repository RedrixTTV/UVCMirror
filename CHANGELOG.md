# Changelog

UVCMirror was called UCMIROR from 1.24.0 to 2.0.5, and Redrix Mirror before that. Entries below 2.1.0 keep the name the app had at the time.

## 2.1.0
- Renamed from UCMIROR to **UVCMirror**, so the name reads as a word rather than a misspelling. UVC is USB Video Class, the standard USB capture cards use to appear in Windows. The program is now `UVCMirror.exe`, installed in `Program Files\UVCMirror`, with settings in `%LOCALAPPDATA%\UVCMirror` and saved profiles in the `profiles` folder next to it. Downloads are `UVCMirror-<version>-Setup.exe` and `UVCMirror-<version>.exe`. Nothing else about how it works has changed.
- Upgrading from UCMIROR is automatic: the installer closes and removes UCMIROR (keeping its settings) and keeps start at sign-in on if it was. Your settings move from `%LOCALAPPDATA%\UCMIROR`, and your saved profiles from UCMIROR's program folder, into UVCMirror's; a profile slot UVCMirror already has is never overwritten. The portable exe does the same on its first start. Redrix Mirror installs are still replaced as before.
- Repository, website, guide, screenshots and links updated for the new name.

## 2.0.5
First release from the UCMIROR repository, and the first set up for code signing. The app works as in 2.0.0 below, which was never published as a release.
- **Sidebar logo:** the settings window's logo is now the same white wireframe monitor as the taskbar icon, instead of the red TV badge. The tray icon keeps its red, orange and green status badge.
- **About page:** a **Buy me a coffee** button replaces **Check for updates**. It opens the project's support page in your browser, only when clicked.
- **No network use at all.** The update check is removed, both the button and the quiet check at startup with its tray balloon. New versions are on the Releases page. The repository and original-project links on About still open in your browser when clicked.
- **One version number for everything:** `version.txt`, read by the app, build.bat and the installer. `bump.bat` raises it: 2.0.5 → 2.1.0 … 2.9.0 → 3.0.0 (never 2.10.0); `bump.bat patch` and `bump.bat major` also work.
- **Optional code signing:** with `sign.local.bat` (copied from `sign.example.bat`), build.bat signs UCMIROR.exe and Inno Setup signs the installer and uninstaller. Without it the build is unsigned, as before. See SIGNING.md.
- **GitHub Actions** builds on every push and attaches `UCMIROR-<version>-Setup.exe`, `UCMIROR-<version>.exe` and `UCMIROR-<version>-Source.zip` to each published release. Once SignPath Foundation is set up (see SIGNING.md) it signs UCMIROR.exe and the installer for releases. It also checks that every bundled file is covered by THIRD-PARTY-NOTICES.md.
- Code signing policy, third-party notices and credits, and a funding link for the repository.
- Docs: a shorter README and one complete guide (docs/GUIDE.md), plus the configuration reference.

## 2.0.0
iGPU for monitor sources, partial redraw, settings clean-up, new icon

**Version numbers from here**: 2.0.0 follows 1.24.0, and the middle number now stops at 9 -
2.9.0 is followed by 3.0.0, not 2.10.0. (The release workflow refuses a 10.)

### dwm.exe memory: a leak fixed, and a readout in the log
- **Fixed: every failed or crashed render session left its window, swap chain and capture
  behind.** The cleanup only ran when a session ended normally. An exception while drawing or
  presenting - a GPU reset, or the swap chain refusing to be created while a game switches
  display mode - skipped it, the supervisor retried, and each retry added another mirror window,
  swap chain and capture session that dwm.exe held memory for until the app was closed. On a
  long session with a game that changes mode now and then, that looks like dwm.exe creeping up.
  The cleanup now runs on every way out of a session, each step on its own so one failure cannot
  leave the rest unreleased, and the log says when a session ended on an error.
- **dwm.exe's memory is written to the log**: when a session starts, every five minutes while
  mirroring, and 2 seconds after each stop or restart - RAM, and GPU memory (dedicated and
  shared, as Task Manager counts it), with UCMIROR's own GPU memory beside it. If dwm.exe drops
  back after a stop, Windows was just holding the mirror's buffers; if it does not, the cause is
  outside the app. Sampled off the render thread, so it never costs a frame.
- **New, opt-in: "Less video memory in dwm.exe"** (Sync & frames, `no_redirection_surface`).
  Creates the mirror window without a redirection surface, the window-sized copy dwm.exe keeps
  for every window and the swap chain never uses: about 8 MB at 1080p, 33 MB at 4K. If the swap
  chain refuses such a window it falls back to a normal one by itself; if the output shows
  black, turn it off.

### CPU: wake up less, everywhere
- **CPU saver** (Sync & frames, `cpu_saver`, on): while frames stream, the render thread sleeps
  on a high-resolution timer until just before each present is due, instead of waking for every
  game frame - and, with Desktop Duplication, for every mouse movement. A 240 fps game with a
  1000 Hz mouse went from about 1,200 wake-ups a second to 60, at the same 60 fps output, with
  the newest frame picked up on waking. The timer does not raise the system timer resolution.
- **WGC takes the newest waiting frame**, not the oldest, so sleeping never shows a stale one;
  the frames skipped still count towards the changed regions and the tight capture limit.
- **Efficiency mode while not mirroring.** With only the tray running, Windows 11 is told to
  run the app on efficiency cores at a low clock (EcoQoS); it is switched off before mirroring
  starts, never on the render or audio threads.
- **The mouse block polls by distance**: a hundred times a second only next to a blocked
  display, down to ten when the cursor is far away, hidden or confined - on an efficiency-mode
  thread.
- **Audio sleeps through silence**: a quarter of the buffer (20 ms by default) instead of waking
  every 5 ms, and silent packets are cleared in one go instead of byte by byte.
- **Smaller things**: no per-present allocation for partial redraw; dwm.exe memory sampled every
  five minutes instead of every minute.

### Display page: keep the mouse off displays while not mirroring
- **New Display page**, laid out like Windows Settings' display list: a card per display with its
  name, number and resolution, and one option on the right - **Block** - which lights up when
  on. Click it again to free the display. It applies whenever UCMIROR is not
  mirroring, so a capture card's display that stays on no longer swallows the cursor.
- **Every display on the desktop is listed**, from Windows' own monitor list rather than the
  mirror's capture list - so an EDID passthrough or emulator, a USB/DisplayLink display or a
  virtual display shows up too, even when DirectX does not report it as a capture output.
- **At least one display always stays free**: the page refuses to block the last one, and if a
  display is unplugged so that every remaining one is picked, nothing is blocked.
- **The display the Settings window is on is never blocked.** Its Block tile is greyed out
  ("UCMIROR is open here") and follows the window when it is moved to another display; a display
  picked earlier is set aside while the window is on it, and blocked again once it leaves or
  closes.
- **While mirroring it steps aside** the moment mirroring starts, and "Keep the mouse off the
  target display" alone decides, as before; it comes back the moment mirroring stops.
- **Same light method as the mirror's block**: the cursor position is polled on a below-normal
  thread (fast only while the cursor can reach a blocked display), no global mouse hook. The
  mirror and the Display page now share one blocker, which also handles several blocked displays
  side by side without passing the cursor between them. Saved as `passive_block_keys`, and part
  of a profile like every other setting.

### Profile page
- **Three profiles, each a complete copy of your settings**: every page, plus start at sign-in
  and start mirroring on launch. **Save here** asks before replacing a saved profile; **Load**
  puts it all back and offers to restart the render so display, GPU and audio settings apply.
- **Kept next to UCMIROR.exe**, in a `profiles` folder the installer makes writable and never
  removes - so they survive updates, reinstalls and uninstalls. (A copy where that folder can't
  be written keeps them in `%LOCALAPPDATA%\UCMIROR\profiles` and says so.)

### Audio applies on Start mirroring / Restart render
- **The Apply audio settings button is gone.** Audio settings now apply with the picture, when
  you press **Start mirroring** or **Restart render**. Both buttons also commit a number still
  being typed into a box first, so they always run with what is on screen.

### Settings moved, and old installs cleaned up
- **Settings are moved now, not copied.** Everything lives in `%LOCALAPPDATA%\UCMIROR`. Settings
  in `%LOCALAPPDATA%\RedrixMirror` (1.13-1.23) or beside the program (before 1.13) are moved
  there, never on top of settings already there, and the old copies are removed.
- **The installer cleans up what older installs left behind**: the old `RedrixMirror` settings
  folder (and the program folder the old script installs used, which had no uninstaller), a
  leftover per-user program folder, shortcuts pointing at the removed Redrix Mirror, and settings
  or logs left in the program folder.
- **The starting settings in Program Files are now `default_config.json`**, so there is never a
  second `mirror_config.json` beside the program that looks like the real one.

### Resources released at once
- **The swap chain's buffers are freed the moment mirroring stops or restarts.** D3D11 frees
  objects lazily, and the back buffer was still bound, so the buffers (and dwm.exe's copies of
  them when presenting across GPUs) could stay allocated until the device itself went.
- **The tray menu no longer leaks its items.** The Source, Window and Target submenus are rebuilt
  each time the menu opens; the old items are now disposed instead of piling up.

### New icon
- **A smooth-edged wireframe monitor**, white on transparent, for the program, its shortcuts and
  the installer. The tray icons keep their green / orange / red status colours.

### Partial redraw: only what changed is copied and drawn

**New: `partial_redraw` (on by default, Sync page: "Only redraw what changed").** A desktop,
an overlay or a game's HUD mostly sits still while a small part of the screen moves. Until now
every frame was copied out of the desktop in full and run through the shader in full anyway.

- **Capture:** Desktop Duplication reports which rectangles changed (and which moved) with
  every frame; WGC does the same on Windows 11 24H2+. Only those regions are copied into the
  mirror's texture. Changes in frames the pacer drops are carried over to the next copy, so
  nothing is missed. Older Windows builds (WGC) fall back to full copies, as before.
- **Render:** the swap chain now keeps its buffers' contents (flip-sequential), and each of the
  two buffers tracks what has gone stale in it. Only those areas are shaded again, through
  scissor rectangles, with a margin for bilinear filtering and the cursor's old and new spot.
- **Present:** the changed rectangles are passed to Windows (`Present1`), so dwm.exe has less to
  compose when the mirror is composited (for example when rendered on the iGPU).

**No quality trade-off.** The same shader draws the same pixels with the same position-based
dither, so the picture is bit-identical to a full redraw. Any change of setting, layout, crop,
source size or HDR state redraws everything; a failed or occluded present does too. As a safety
net both the copy and the draw are done in full every 120 frames (about 2 s at 60 fps).

The log's capture-cost line now also reports what share of the output was actually shaded.
Turn it off (needs a render restart) to get the previous full-frame behaviour.

### Render GPU now works with a monitor source

**Fixed: picking the iGPU did nothing in monitor mode.** With `capture_mode: monitor` (the
default, and what the tray's Source menu switches to) `render_gpu` was ignored: Desktop
Duplication only works from a device on the GPU driving the source monitor, so the mirror always
ran on the game's GPU and the iGPU sat at 0% in Task Manager. The only hint was one log line.

Now, when `render_gpu` points at a different adapter, a monitor source is captured through
Windows.Graphics.Capture (the same API the window source uses), which the DWM hands across
GPUs. The render device is created on the chosen adapter. `auto` is unchanged: Desktop
Duplication on the source monitor's own adapter.

The log says which path was taken (`capture=WGC (cross-GPU)` or `capture=Desktop Duplication`).
On Windows 10 a yellow capture border appears around the source monitor in WGC mode; Windows 11
hides it.

## 1.x (Redrix Mirror, then UCMIROR 1.24.0)
UCMIROR began as a modified build of [RitschyMirror](https://github.com/RitschyRigz/ritschy-mirror) 1.3.2 by RitschyRigz, released from 1.5.0 as **Redrix Mirror** and renamed **UCMIROR** in 1.24.0. The main steps:
- **1.24.0:** renamed to UCMIROR (Universal Capture Mirror); the installer replaces Redrix Mirror and carries settings and start at sign-in over.
- **1.21.0–1.23.0:** one borderless output with the mouse block as its own switch; Program Files installer that updates in place; tray quick settings; setting rows with short hints; monitor-mode cursor fix.
- **1.18.0–1.20.2:** forwarding one application's audio to the capture card (WASAPI process loopback); the capture limit on Windows 11 24H2 and the optional tight limit; 8-bit output by default.
- **1.13.0–1.17.0:** settings in `%LOCALAPPDATA%` that survive updates; half the data crossing between GPUs; fixes for crashes and a render thread that would not stop.
- **1.6.0–1.12.0:** the source as the only clock, rendering on any GPU in window mode, GPU priority, CPU affinity grid, two fixed present rates.
- **1.4.0–1.5.5:** an FPS cap and VRR present mode, a Windows 11 style dark interface, English throughout, a cleaner HDR → SDR shader, and the network listener and remote-control agent removed.
- **1.0.0–1.3.2 (RitschyMirror, by RitschyRigz):** monitor mirroring with HDR → SDR tone mapping, window capture, keeping the PC awake, self-healing capture, stable monitor selection.
