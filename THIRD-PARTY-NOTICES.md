# Third-party notices and credits

UVCMirror is licensed under the MIT License (see [LICENSE](LICENSE)). It is based on, and uses, the following third-party work. Each remains under its own licence.

## Original project

| Project | Author | Licence | |
|---|---|---|---|
| [RitschyMirror](https://github.com/RitschyRigz/ritschy-mirror) | RitschyRigz | MIT | UVCMirror started as a modified build of RitschyMirror (first as "Redrix Mirror", then "UCMIROR"). Part of its code is still in UVCMirror, so its copyright notice is kept in [LICENSE](LICENSE) and credited on the app's About page, as the MIT terms require. |

## Packages bundled in the built app

| Component | Author | Licence | Used for |
|---|---|---|---|
| .NET 9 runtime and Windows Forms (self-contained publish) | .NET Foundation and contributors | MIT | Runs the app without a separate .NET install |
| Vortice.Direct3D11, Vortice.DXGI, Vortice.D3DCompiler (and Vortice.DirectX, Vortice.Mathematics) | Amer Koleci and contributors | MIT | Direct3D 11, DXGI desktop duplication and shader compiling |
| SharpGen.Runtime, SharpGen.Runtime.COM | SharpGenTools contributors | MIT | COM interop used by Vortice |
| Microsoft.Windows.SDK.NET and WinRT.Runtime (C#/WinRT projection) | Microsoft | MIT | Windows.Graphics.Capture for window capture |

The licence text of each package ships inside its NuGet package. Every file bundled in UVCMirror is under an open-source licence; the CI build lists the bundled DLLs and fails if one isn't covered here.

## Not bundled, called at run time

| Component | Notes |
|---|---|
| Direct3D 11, DXGI, `d3dcompiler_47.dll`, Windows.Graphics.Capture, WASAPI and the process-loopback audio API | Part of Windows. UVCMirror does not include or redistribute any of these files. |
| Graphics drivers | Installed with your GPU. |

## Platform interfaces

Function signatures and structure layouts of public Windows APIs (WASAPI and process loopback, DWM, Desktop Duplication, user32 cursor functions, power requests, process information) are declared in UVCMirror's own code from Microsoft's public documentation, as any program calling those APIs must. No header files or SDK code are included.

## Build tools (not distributed)

| Tool | Licence |
|---|---|
| .NET 9 SDK | MIT |
| Pillow (used by `Assets/make_icon.py` to make the icons) | MIT-CMU (HPND) |
| Inno Setup 6 (Jordan Russell and Martijn Laan) | Inno Setup licence; installers made with it may be distributed freely, including commercially |

## Original work

Everything else in this repository was written for UVCMirror (or, for the parts kept from it, for RitschyMirror): the C# code, the HLSL shaders (tone mapping follows the published ITU-R BT.2390 method), the app and tray icons, and the installer script. No application was decompiled or disassembled to make it. Fonts are the Windows system fonts (Segoe UI, Segoe Fluent Icons); none are bundled.

## Trademarks

Windows, DirectX and Direct3D are trademarks of Microsoft. NVIDIA, AMD, Intel and capture-card brands are trademarks of their owners. UVCMirror is not affiliated with or endorsed by any of them; names are used only to describe compatibility.
