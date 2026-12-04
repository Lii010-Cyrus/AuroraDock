# AuroraDock

[繁體中文](README.md) | [English](README.en.md)

AuroraDock v1.3.0 is a per-user application launcher for Windows 11. Its floating glass Dock helps you launch, pin, and switch application windows while integrating with the Windows taskbar and Explorer.

## Screenshots

**Normal state**

![AuroraDock in its normal state](images/dock-normal.png)

**With a minimized window**

![AuroraDock showing a live thumbnail of a minimized window on the right](images/dock-minimized-window.png)

## Features

- The floating glass bar refracts the background and has highlighted edges and shadows. Its width adjusts to its contents. Hovered and neighboring icons magnify at different scales and spring back. Running indicators follow the Windows accent color.
- Left-click an icon to launch an app, switch to a window, or restore it. Apps with multiple windows offer a window picker.
- Pinned apps and their order reflect Windows pins. Where Windows exposes a Jump List, an app’s right-click menu uses the native Windows menu.
- Minimized windows show live previews when DWM thumbnails are available. Right-click a preview for the native window menu, or hold Ctrl while right-clicking to open the app’s Jump List. A fallback menu is shown when the original menu is unavailable.
- AuroraDock detects a foreground maximized window or borderless fullscreen window, compacts the bar to Windows taskbar height, then restores it when that window state ends.
- Windows continues to provide its native time, network, volume, power, and notification area.
- Press Ctrl+Alt+F11 to open the keyboard window switcher. Press Ctrl+Alt+F12 to quit AuroraDock and restore the taskbar.
- AuroraDock menus display Traditional Chinese or English based on the Windows display language. Native menus use the language provided by Windows.

If the Explorer application area cannot be integrated safely, v1.3.0 keeps the Windows taskbar visible and runs as a floating launcher. Explorer integration can become available after a restart.

## Download and install

1. Open the latest release and download `AuroraDock-1.3.0-win-x64-Setup.exe`. [Download the latest release](https://github.com/Lii010-Cyrus/AuroraDock/releases/latest)
2. Run the installer. It installs for the current user without administrator rights. The default location is `%LOCALAPPDATA%\Programs\AuroraDock`, and setup creates a Start menu shortcut.
3. To launch AuroraDock automatically, select “Start AuroraDock at Windows sign-in.” You can change this later in Dock settings. Launch AuroraDock from the installer or the Windows Start menu.

No separate runtime is required on supported Windows 11 systems, and AuroraDock has no dependency on an A drive.

The installer is currently unsigned. The release notes include a SHA-256 hash that you can use to verify the download. [Release notes and SHA-256](https://github.com/Lii010-Cyrus/AuroraDock/releases/latest)

## Settings and common tasks

Right-click an empty part of the glass background or the Dock’s Start icon to adjust icon size, animation, display, minimized previews, and compact mode.

| Task | Steps |
|---|---|
| Switch windows | Press Ctrl+Alt+F11 to open the keyboard switcher, or left-click a Dock icon. |
| Open settings | Right-click an empty part of the glass background or the Dock’s Start icon. |
| Update | Press Ctrl+Alt+F12 to quit AuroraDock, then run the newer installer and keep the existing install location. UI preferences in `settings.json` are retained. |
| Uninstall | Quit AuroraDock, then open Windows Settings → Apps → Installed apps → AuroraDock. Setup removes the app and its shortcuts. Your UI preferences and Windows taskbar pins remain available. |
| Restore the taskbar | If AuroraDock exits unexpectedly, its guard attempts to restore the native taskbar. If the session still looks distorted, restart Windows Explorer from Task Manager. Restart Windows normally if needed. |

## Compatibility

- The target is Windows 11 on Intel or AMD x64 with stock Explorer.
- Physical testing was performed on Windows 11 25H2 x64. This installer targets x64 Windows 11 and excludes ARM64 and Windows 10. Alternative shells and exclusive fullscreen have yet to be validated.
- If Explorer integration cannot be enabled safely, AuroraDock keeps the native taskbar visible and falls back to floating launcher mode.

## Source

The source and installer scripts are available for inspection. The repository currently has no license for reuse or redistribution of the source. [AuroraDock on GitHub](https://github.com/Lii010-Cyrus/AuroraDock)

Build the app on x64 Windows with `powershell -File .\source\Build.ps1`. To build the installer, pass the path to Inno Setup 7’s `ISCC.exe` to `Build-Setup.ps1` using `-InnoCompiler`. The installer is written to `dist`. [Inno Setup](https://jrsoftware.org/inno-setup/downloads)
