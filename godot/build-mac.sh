#!/usr/bin/env bash
# Builds the signed Mac zip: Godot export (its own signing is off, see README "Mac signing"),
# then an ad-hoc signature with rcodesign, then a zip that keeps permissions.
# Usage: godot/build-mac.sh [output.zip]     (run from anywhere; needs GODOT pointing at the 4.7.1 mono editor)
# rcodesign (apple-codesign 0.29.0, approved by Paul 2026-10-13) is downloaded once to ~/.cache/rcodesign if RCODESIGN is not set.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
out="$(realpath -m "${1:-$here/../build/mac/Praedra-mac.zip}")"
GODOT="${GODOT:-/tmp/godot/ed/Godot_v4.7.1-stable_mono_linux_x86_64/Godot_v4.7.1-stable_mono_linux.x86_64}"
RCV=0.29.0
if [ -z "${RCODESIGN:-}" ]; then
  RCODESIGN="$HOME/.cache/rcodesign/apple-codesign-$RCV-x86_64-unknown-linux-musl/rcodesign"
  if [ ! -x "$RCODESIGN" ]; then
    mkdir -p "$HOME/.cache/rcodesign"
    curl -fsSL "https://github.com/indygreg/apple-platform-rs/releases/download/apple-codesign%2F$RCV/apple-codesign-$RCV-x86_64-unknown-linux-musl.tar.gz" \
      | tar xz -C "$HOME/.cache/rcodesign"
  fi
fi
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir -p "$(dirname "$out")"
(cd "$here" && dotnet build -v q PraedraViewer.csproj -p:RestoreAdditionalProjectSources=/tmp/godot/nupkgs >/dev/null \
  && "$GODOT" --headless --path . --import >/dev/null 2>&1 \
  && "$GODOT" --headless --path . --export-release macOS "$work/unsigned.zip" >/dev/null 2>&1)
(cd "$work" && unzip -q unsigned.zip)
# our own icon in place of Godot's, before the signature: made from the dots in art/app-icon.json
[ -f "$work/Praedra.app/Contents/Resources/icon.icns" ] || { echo "the export has no Contents/Resources/icon.icns any more: where does the icon go now?"; exit 1; }
python3 -I "$here/../tools/app-icon/make-icns.py" "$here/art/app-icon.json" "$work/Praedra.app/Contents/Resources/icon.icns"
"$RCODESIGN" sign --entitlements-xml-file "$here/mac-entitlements.plist" "$work/Praedra.app" >/dev/null
rm -f "$out"
(cd "$work" && zip -qry "$out.tmp" Praedra.app)
mv "$out.tmp" "$out"
echo "signed Mac build: $out"
