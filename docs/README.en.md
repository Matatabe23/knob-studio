![Knob Studio — USB macropad editor](banner.svg)

[Русский](../README.md) · [Releases and checksums](https://github.com/Matatabe23/knob-studio/releases) · [Build guide](BUILD.md)

**Knob Studio** is an independent USB editor for Mini Keyboard macropads. Pick a key or a knob direction on the diagram, assign an action, then review and write the changes. Switch between English and Russian in the toolbar.

| Windows 10 / 11 | Mac · Apple Silicon | Mac · Intel |
| :---: | :---: | :---: |
| [**Portable EXE**](https://github.com/Matatabe23/knob-studio/releases/latest/download/KnobStudio.exe) | [**Preview · ARM64 ZIP**](https://github.com/Matatabe23/knob-studio/releases/latest/download/KnobStudio-macOS-arm64.zip) | [**Preview · x86_64 ZIP**](https://github.com/Matatabe23/knob-studio/releases/latest/download/KnobStudio-macOS-x86_64.zip) |

![Windows PC actions](actions.png)

## First connection

1. Close the vendor utility and connect a single pad using a USB data cable.
2. Run the EXE or extract the ZIP and open `Knob Studio.app`. Builds lack a publisher certificate and Apple notarization. Your OS may block them.
3. Check that the detected key and knob counts match your pad. Save a backup profile before editing.
4. Choose one of three layers, then a key or a knob action (left, press, right). The active layer is switched on the pad itself.
5. Click **Write to device**. Keep the pad connected through verification. Check lighting visually because the pad does not report its current lighting.

## Hardware support

Both editions support shortcuts, media, mouse, macros of up to 18 steps, lighting and `.knob` profiles. The editor targets the classic three-layer Mini Keyboard HID protocol with ID `1189:8840` and detects 1–15 keys and 0–3 knobs. Select a layout next to the Mini Keyboard heading while offline.

A **12 + 2** pad was read over USB on Windows. Other sizes were simulated. The ID alone does not guarantee compatibility. Numbering may differ from the physical layout. If detection looks wrong, stop before writing and [report the model](https://github.com/Matatabe23/knob-studio/issues/new/choose).

![Mac hardware editor preview](mac.png)

## Windows extras

- **Volume step** — select a knob direction, choose **Media**, then **Volume up** or **Volume down**. Start at ×3. The multiplier applies immediately across knobs and layers.
- **VPN** — select a server in Happ, then choose a key → **PC** → **Happ VPN** → **Toggle VPN** → **Assign**.
- **Autoclicker** — set a mouse button and interval in milliseconds. Use the same key or Esc to stop.
- **Applications and APIs** — run a trusted EXE or PowerShell script, send an HTTP request, or combine JSON fields and IF / ELSE in a scenario.
- **Startup** — the gear icon controls launch at sign-in and starting in the system tray. Save again after moving the EXE.

Write the assignments and leave Knob Studio running in the tray for PC actions and volume multiplication. PC actions use global F13–F24 shortcuts, sometimes with modifiers. Another keyboard can trigger the same shortcuts. Pause actions from the tray as needed.

## Files and updates

Hardware profiles are interchangeable between platforms for matching layouts. Lighting is included only when selected in the editor. PC actions, scripts and API details stay in the Windows account, protected using DPAPI.

At startup Knob Studio checks GitHub Releases for a newer stable build. Downloads are verified against the asset SHA-256 digest and saved in `~/Downloads/Knob Studio/vX.Y.Z/`. Quit the old version and replace it manually. Downloaded files are never launched automatically.
