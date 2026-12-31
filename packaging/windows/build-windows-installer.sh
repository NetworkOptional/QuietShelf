#!/usr/bin/env bash
set -euo pipefail

# Cross-build the Windows win-x64 self-contained publish and compile the per-user NSIS setup.exe from Linux.
ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
APP_PROJ="$ROOT_DIR/src/QuietShelf.App/QuietShelf.App.csproj"

VERSION="${1:-$(grep -oPm1 '(?<=<Version>)[^<]+' "$ROOT_DIR/Directory.Build.props")}"
PUBLISH_DIR="$ROOT_DIR/dist/publish/win-x64"
OUT_FILE="$ROOT_DIR/dist/QuietShelf-${VERSION}-setup.exe"
NSI_FILE="$ROOT_DIR/packaging/windows/quietshelf.nsi"

echo "Publishing QuietShelf v${VERSION} (win-x64 self-contained)..."
rm -rf "$PUBLISH_DIR"
mkdir -p "$ROOT_DIR/dist"

dotnet publish "$APP_PROJ" \
  -c Release \
  -r win-x64 \
  --self-contained true \
  -p:PublishSingleFile=false \
  -p:DebugType=None \
  -p:DebugSymbols=false \
  -o "$PUBLISH_DIR"

if command -v makensis >/dev/null 2>&1; then
  echo "Compiling per-user NSIS installer: $OUT_FILE"
  makensis \
    -DAPP_VERSION="$VERSION" \
    -DPUBLISH_DIR="$PUBLISH_DIR" \
    -DOUT_FILE="$OUT_FILE" \
    "$NSI_FILE"
  echo "Created: $OUT_FILE"
  ls -lh "$OUT_FILE"
else
  echo "win-x64 publish succeeded at: $PUBLISH_DIR"
  echo "Note: 'makensis' is not installed on this host. Install 'nsis' or run build-windows-installer.ps1 on Windows."
fi
