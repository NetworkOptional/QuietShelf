#!/usr/bin/env bash
set -euo pipefail

# Build a self-contained Debian/Ubuntu/Pop!_OS .deb package for QuietShelf (amd64).
ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
APP_PROJ="$ROOT_DIR/src/QuietShelf.App/QuietShelf.App.csproj"

VERSION="${1:-$(grep -oPm1 '(?<=<Version>)[^<]+' "$ROOT_DIR/Directory.Build.props")}"
ARCH="amd64"
PKG_NAME="quietshelf"
PUBLISH_DIR="$ROOT_DIR/dist/publish/linux-x64"
STAGE_DIR="$ROOT_DIR/dist/deb-stage/${PKG_NAME}_${VERSION}_${ARCH}"
OUT_DEB="$ROOT_DIR/dist/${PKG_NAME}_${VERSION}_${ARCH}.deb"

echo "Building QuietShelf v${VERSION} (.deb for ${ARCH})..."
rm -rf "$PUBLISH_DIR" "$STAGE_DIR"
mkdir -p "$ROOT_DIR/dist"

dotnet publish "$APP_PROJ" \
  -c Release \
  -r linux-x64 \
  --self-contained true \
  -p:PublishSingleFile=false \
  -p:DebugType=None \
  -p:DebugSymbols=false \
  -o "$PUBLISH_DIR"

mkdir -p \
  "$STAGE_DIR/DEBIAN" \
  "$STAGE_DIR/opt/quietshelf" \
  "$STAGE_DIR/usr/bin" \
  "$STAGE_DIR/usr/share/applications" \
  "$STAGE_DIR/usr/share/icons/hicolor/256x256/apps" \
  "$STAGE_DIR/usr/share/doc/quietshelf"

cp -a "$PUBLISH_DIR/." "$STAGE_DIR/opt/quietshelf/"
chmod 0755 "$STAGE_DIR/opt/quietshelf/QuietShelf"

cat > "$STAGE_DIR/usr/bin/quietshelf" <<'EOF'
#!/usr/bin/env bash
exec /opt/quietshelf/QuietShelf "$@"
EOF
chmod 0755 "$STAGE_DIR/usr/bin/quietshelf"

cp "$ROOT_DIR/packaging/linux/com.networkoptional.quietshelf.desktop" \
   "$STAGE_DIR/usr/share/applications/com.networkoptional.quietshelf.desktop"

cp "$ROOT_DIR/src/QuietShelf.App/Assets/quietshelf.png" \
   "$STAGE_DIR/usr/share/icons/hicolor/256x256/apps/quietshelf.png"

cp "$ROOT_DIR/LICENSE" "$STAGE_DIR/usr/share/doc/quietshelf/LICENSE"
cp "$ROOT_DIR/PRIVACY.md" "$STAGE_DIR/usr/share/doc/quietshelf/PRIVACY.md"
cp "$ROOT_DIR/THIRD_PARTY_NOTICES.md" "$STAGE_DIR/usr/share/doc/quietshelf/THIRD_PARTY_NOTICES.md"

INSTALLED_SIZE="$(du -sk "$STAGE_DIR" | awk '{print $1}')"

cat > "$STAGE_DIR/DEBIAN/control" <<EOF
Package: ${PKG_NAME}
Version: ${VERSION}
Section: utils
Priority: optional
Architecture: ${ARCH}
Installed-Size: ${INSTALLED_SIZE}
Maintainer: Dennis Ayotte <dennis@networkoptional.com>
Homepage: https://networkoptional.com
Depends: libc6, libgcc-s1, libstdc++6, libfontconfig1, libx11-6, libice6, libsm6
Description: Local-first physical video game preservation catalog
 QuietShelf is a local-first, Network Optional desktop application built in
 C# and .NET 10 for cataloging a 100% physical console video game collection
 and documenting offline playability without mandatory internet access,
 downloads or publisher servers.
EOF

dpkg-deb --build --root-owner-group "$STAGE_DIR" "$OUT_DEB"
echo "Created: $OUT_DEB"
ls -lh "$OUT_DEB"
