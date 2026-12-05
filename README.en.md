# AuroraDock

[繁體中文](README.md) · [简体中文](README.zh-Hans.md) · **English** · [한국어](README.ko.md) · [日本語](README.ja.md)

AuroraDock v1.4.0 adds a floating glass Dock to Windows 11 for launching apps and switching or restoring windows. The glass surface refracts the wallpaper, with highlights and shadows around the edges. The Dock adjusts its width to fit its items, and running indicators follow the Windows accent color.

[Download the v1.4.0 Windows x64 installer](https://github.com/Lii010-Cyrus/AuroraDock/releases/download/v1.4.0/AuroraDock-1.4.0-win-x64-Setup.exe) · [Release notes and SHA-256](https://github.com/Lii010-Cyrus/AuroraDock/releases/tag/v1.4.0)

## Animations and screenshots

**Icon magnification, spring motion, and changing Dock width**

![Hovered and neighboring icons magnify and spring back. The Dock expands or contracts to fit its items.](images/dock-motion.gif)

**Normal window → compact when maximized → hidden in fullscreen → restored**

![The regular Dock becomes compact for a maximized window, disappears in fullscreen, and returns when fullscreen ends.](images/dock-window-modes.gif)

The images are cropped to the Dock on this PC. The animations show its rendered surface, with an empty frame while the Dock is hidden. [Normal Dock screenshot](images/dock-normal.png) · [Magnified icons on hover](images/dock-hover.png)

![Screenshot showing a live thumbnail of a minimized window on the right side of the Dock.](images/dock-minimized-window.png)

## Customize the desktop and manage windows

Right-click an empty part of the glass bar or the Dock’s Start icon to open settings.

| Task | How to do it |
|---|---|
| Make icons larger or smaller | Choose Small, Standard, or Large under **Icon size**. Hover to magnify an icon and its neighbors. Move away and they spring back. |
| Adjust motion and placement | Under **Animation**, choose Standard, Power saving, or Reduced motion. When multiple monitors are connected, use **Display** to place the Dock. |
| Organize apps and windows | Pin order follows Windows pins. Left-click to launch, switch, or restore. When an app has several windows, you can open a window picker. |
| Show minimized windows separately | Turn on **Show minimized windows separately**. When Windows makes DWM thumbnails available, live previews appear on the right. |
| Compact the Dock for a maximized window | **Compact Dock for maximized windows** is on by default. When the foreground window on the Dock’s display is maximized, the bar shrinks to approximately native taskbar height. |
| Hide the Dock in fullscreen | **Hide Dock in fullscreen** is on by default. When AuroraDock detects a fullscreen foreground window covering its display, the bar disappears. Leave fullscreen, minimize the window, or switch away to restore the appropriate Dock size. |
| Change the interface language | Under **Language**, choose one of the five built-in languages or follow the Windows display language. The choice takes effect immediately and is saved. |

Right-click an app to open its native Windows Jump List when one is available. Right-click a minimized preview to open the window menu, or hold Ctrl while right-clicking for its Jump List. Native menus follow the Windows display language. Windows continues to provide the clock, network, volume, power, and notification area.

**Shortcuts**　Ctrl+Alt+F11 opens the window switcher. Ctrl+Alt+F12 quits the Dock and restores the Windows taskbar.

## Install, update, and recover

1. Run the x64 installer above. Setup runs under your Windows user account and defaults to `%LOCALAPPDATA%\Programs\AuroraDock`.
2. Select **Start AuroraDock at Windows sign-in** if you want it to start automatically. You can also change this in Dock settings.
3. Before updating, press Ctrl+Alt+F12 to quit. Install to the same location to keep preferences in `settings.json`.

To uninstall, open Windows Settings → Apps → Installed apps → AuroraDock. If the Dock exits unexpectedly, its guard attempts to restore the taskbar. If it still needs recovery, restart Windows Explorer from Task Manager.

## Compatibility and source

The installer targets Windows 11 on Intel or AMD x64 with stock Explorer. If taskbar integration is unavailable, AuroraDock runs as a floating launcher and the Windows taskbar remains available. Borderless fullscreen has been tested. Exclusive fullscreen depends on the state reported by Windows, and behavior can vary by game.

On x64 Windows, run `powershell -File .\source\Build.ps1` to build the app. For the installer, pass the location of Inno Setup 7’s `ISCC.exe` to `Build-Setup.ps1` using `-InnoCompiler`. Output goes to `dist`. The source and installer scripts are available for inspection. Contact the author for permission to reuse or redistribute the source. [Inno Setup](https://jrsoftware.org/inno-setup/downloads)
