# Build and release

[Русский](../README.md) · [English](README.en.md) · [Workflow](../.github/workflows/build.yml)

## Windows

Use Windows with .NET Framework 4.8 and Windows PowerShell or PowerShell 7. From the repository root run

```powershell
.\windows\build.ps1
```

The script compiles and runs `tests/Simulation.cs` against a fake HID transport, then compiles the WPF app with the .NET Framework compiler. Distribute only `dist\KnobStudio.exe`. The simulation never opens a physical controller. The offline editor check in tests/EditorSmoke.cs exercises the preset library, repeat controls and editor lifecycle without loading local commands.

## macOS

Use native Python 3.12 for the target CPU on a Mac. Run from the repository root.

```sh
python3.12 -m venv .venv
source .venv/bin/activate
python -m pip install --only-binary=:all: -r macos/requirements.txt
bash macos/build.sh
```

The script tests the protocol and updater, runs the interface offscreen, builds the application with PyInstaller, checks its CPU architecture and ad hoc signature, runs a packaged smoke test, then archives the bundle under `dist/`. The two CPU architectures are built separately. Distribution with Apple notarization requires separate signing credentials.

To run just the Python unit tests, use `cd macos` and `python -m unittest -v test_device test_updates`. The unit tests only need the Python standard library.

## Testing the installer

Run `.\tests\self-update.ps1` on Windows to build two isolated test programs. The test replaces a running program at a renamed path, checks restart and cleanup, rejects altered downloads and exercises rollback on failed startup. No hardware is involved. Both Mac build jobs run `macos/test_package.py` against the actual ZIP and check extraction, the bundle identifier, version, signature, offscreen launch and rollback.

## Publish a stable build

1. Set the same release version in `windows/Ui.cs` (assembly version `X.Y.Z.0`) and `macos/updates.py` (`VERSION` tuple).
2. Commit, push to `main`, and check all three jobs under [Actions](https://github.com/Matatabe23/knob-studio/actions).
3. Tag the tested commit with `vX.Y.Z` and push that tag. Tag builds verify the embedded versions. Only the release job receives write access to contents.
4. Verify the three binaries and `SHA256SUMS.txt` under [Releases](https://github.com/Matatabe23/knob-studio/releases). Keep asset names stable for download links and startup checks.

Windows uses `Get-FileHash .\KnobStudio.exe -Algorithm SHA256`. On macOS, use `shasum -a 256 KnobStudio-macOS-*.zip`. Compare the output with the matching lines in the release checksum file.
