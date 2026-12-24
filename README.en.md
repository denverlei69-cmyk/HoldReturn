# HoldReturn

**Hold the right mouse button for half a second to press Enter in the ChatGPT and Codex desktop apps.** A short right-click still opens the context menu.

[Download for Windows x64](https://github.com/denverlei69-cmyk/HoldReturn/releases/latest/download/HoldReturn-win-x64.zip) · [Release notes and checksums](https://github.com/denverlei69-cmyk/HoldReturn/releases/latest) · [中文](README.md)

If a follow-up suggestion is already in your input box, you can send it without reaching for the keyboard. You can also use the gesture after dictating a message. You still choose the suggestion and review what you send.

![Ring, Keycap and Twin arcs on light and dark backgrounds](docs/preview.gif)

*The design preview includes magnified and slow-motion examples.*

## Getting started

1. On Windows 11 x64 with .NET Framework 4.8, extract **HoldReturn-win-x64.zip** and run **HoldReturn.exe**.
2. Find the circular **A** icon in the system tray. Double-click it for a visual preview that sends no keys.
3. Click an empty input in the ChatGPT or Codex desktop app. Keep the pointer there and hold the right mouse button for about 500 ms. Release when you see **↵**. Holding longer will not repeat Enter.
4. Right-click the tray icon to change styles, pause or exit. To uninstall, exit the program and delete the extracted files.

**Check focus first.** HoldReturn matches the foreground process by name. It cannot distinguish a text field from a dialog or button. Enter acts on the focused control and can submit a message or confirm an action. The animation signals that Enter was posted. It cannot confirm delivery of a message.

## Feedback

| Enter animation | While holding | On Enter |
| --- | --- | --- |
| A · Ring (default) | A fine progress ring | A gap opens for ↵ |
| B · Keycap | No progress indicator | A small keycap depresses |
| C · Twin arcs | No progress indicator | Two arcs converge around a mint badge |

Use **Enter animation → Progress** to enable progress on all styles or show only the confirmation. The selection takes effect on the next press and survives a restart.

## Scope and privacy

- Works with foreground processes named ChatGPT.exe or Codex.exe, not browser tabs. The app does not pick suggestions, read replies or automate conversations.
- Releasing early, switching windows, using modifiers or moving more than 18 physical pixels on either axis cancels the gesture. The utility does not remap the wheel or side buttons.
- Release promptly. Holding for over three seconds after Enter or moving too far can bring back the native menu. App versions, elevated windows and dialogs may affect behavior.
- Runs locally without network access, clipboard access or a global mouse hook. To pick contrasting colors, it samples a 15 × 15 pixel area around the pointer in memory at the start of a gesture or preview. It saves no images or chat text. Session counts stay in memory. Preferences are stored in %LOCALAPPDATA%\HoldReturn\choice.txt.
- This independent project is unaffiliated with OpenAI or any mouse vendor. The binary is unsigned. You can compare the release checksum or build from source.

## Build and test

Run these commands in PowerShell from the repository root on Windows x64. They use the .NET Framework C# compiler without downloading dependencies.

    .\scripts\build.ps1 -Package
    .\scripts\test.ps1
    .\scripts\test.ps1 -Desktop

The executable is in build and the release ZIP and checksum are in dist. The default tests render frames offscreen. The optional desktop checks briefly show overlays on each display and test hit detection, activation, tray choices and settings without sending real input.

[Report an issue](https://github.com/denverlei69-cmyk/HoldReturn/issues) with your Windows version, desktop client, display scaling and steps to reproduce. Please leave out private conversations.
