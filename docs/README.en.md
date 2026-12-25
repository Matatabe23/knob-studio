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

## Run without the editor

Once written, keyboard, media, mouse and macro assignments work with Knob Studio closed. Windows **Presets** includes 46 individual assignments and 7 three-action knob sets. Use the taskbar app category to bind a pinned app by position via Win+number. Repeat a keyboard macro up to 18 total steps using ×2, ×3 or Fill. Both editors can copy a layer while preserving lighting and skipping F13–F24 shortcuts.

For dedicated app shortcuts on Windows, select a key or knob action → **Keys → F13–F20**, then click the desired function key. You can add Ctrl, Shift, Alt or Win. Click **Write to device**, then press the device button in your target app's shortcut settings. These keys are usually absent from ordinary keyboards, keeping your everyday keys free. The target app must support these function keys. F13–F24 are also available through **Choose key** (in the key list on Mac). Click **Shortcuts** to return to the copy, paste and other quick picks.

## Transfer settings between Windows PCs

On the tested 12 + 2 firmware (version byte zero), **Memory → Save to device** stores a compact set in unused position 13 of layer 1. This experimental feature checks all 72 records before and after the write. Unknown data at the spare position blocks saving. The set covers volume step, language, the first Happ command and the first autoclicker in layer and key order. Save again after changes. **Clear saved set** restores the original spare position without erasing keys or local approvals.

On another PC open the portable EXE (2.5 or later) and review **Memory → Approve on this PC**. The multiplier is read automatically. The device language is used if no local preference exists. Neither scripts nor credentials are transferred. The compact set is separate from the .knob file. Happ must already be configured on that PC.

The pad cannot install desktop software by itself. Enable both startup settings for automatic operation at sign-in. The tray listens for USB notifications instead of polling. The editor loads when opened. Keep the tray running for PC actions and boosted volume.

## Windows extras

The PC tab includes 24 cards in four categories. Pick a control, choose an action, then click **Assign → Write to device**. Keep the editor running in the tray for PC actions.

| Category | Actions |
| --- | --- |
| Launch | Happ VPN, executable or PS1, website, folder, sets of up to eight links or folders, Windows settings |
| Audio | Default microphone and speakers, master volume, input gain, per-app volume and sound settings |
| Work | Text snippets, clipboard formatting, PNG screenshots, window management, timer, stopwatch |
| More | Autoclicker, shared counter, Game Bar shortcuts, PC status, HTTP and scenarios |

Choose **Audio → App volume**, enter an executable name or leave it blank for the foreground app, and choose a step. **Assign entire knob** configures down, mute toggle and up. Use the same feature for master volume, microphone level or a counter. The app must have a session on the default audio output. Muting the default input does not affect apps using a different microphone.

Text snippets expand `{date}`, `{time}`, `{year}` and `{day}`. Clipboard tools replace clipboard contents. Window-area captures include overlapping windows. Timers stop on action pause, reconnection or hotkey registration changes. Counter labels share values until exit. Game Bar shortcuts work as hardware bindings if Windows Game Bar is enabled. Other new actions remain local to the Windows account.

- **Volume step** — select a knob direction, choose **Media**, then **Volume up** or **Volume down**. Start at ×3. The multiplier applies immediately across knobs and layers.
- **VPN** — select a server in Happ, then choose a key → **PC** → **Happ VPN** → **Toggle VPN** → **Assign**.
- **Autoclicker** — set a mouse button and interval in milliseconds. Use the same key or Esc to stop.
- **Applications and APIs** — run a trusted EXE or PowerShell script, send an HTTP request, or combine JSON fields and IF / ELSE in a scenario.
- **Startup** — the gear icon controls launch at sign-in and starting in the system tray. Save again after moving the EXE.

Write the assignments and leave Knob Studio running in the tray for PC actions and volume multiplication. PC actions use global F13–F24 shortcuts, sometimes with modifiers. Another keyboard can trigger the same shortcuts. Pause actions from the tray as needed.

## Files and updates

Hardware profiles are interchangeable between platforms for matching layouts. Lighting is included only when selected in the editor. PC actions, scripts and API details stay in the Windows account, protected using DPAPI.

At startup Knob Studio checks GitHub Releases for a newer stable build. Downloads are verified against the asset SHA-256 digest and saved in `~/Downloads/Knob Studio/vX.Y.Z/`. When a verified newer build is ready, click **Update to …** at the top of the editor or in the Windows tray menu. Finish or discard pending edits first. The app replaces itself in its original location and restarts. If the destination is read-only, use the downloaded copy manually. On versions earlier than 2.6, install the new release manually once to get the update button.
