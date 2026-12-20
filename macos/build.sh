#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
arch=${1:-$(uname -m)}
test "$(uname -m)" = "$arch"
if [[ "${GITHUB_REF_TYPE:-}" == tag ]]; then
  version=$(python -c 'from updates import VERSION; print("v"+".".join(map(str,VERSION)))')
  test "$version" = "$GITHUB_REF_NAME"
fi
python -m unittest -v test_device test_updates
export QT_QPA_PLATFORM=offscreen
python studio.py --smoke
python -m PyInstaller --clean --noconfirm --windowed --onedir \
  --name "Knob Studio" --target-arch "$arch" \
  --osx-bundle-identifier com.matatabe23.knobstudio --hidden-import hid \
  --icon studio.icns studio.py
app="dist/Knob Studio.app"
bin="$app/Contents/MacOS/Knob Studio"
lipo "$bin" -verify_arch "$arch"
codesign --force --deep --sign - "$app"
codesign --verify --deep --strict "$app"
"$bin" --smoke
mkdir -p ../dist
ditto -c -k --sequesterRsrc --keepParent "$app" "../dist/KnobStudio-macOS-$arch.zip"
