#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
[[ "$(uname -s)" == Darwin ]] || { echo 'Build on macOS 15 or later.' >&2; exit 1; }
version="$(tr -d '\r\n' < ../VERSION)"
[[ "$version" =~ ^[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}$ ]] || exit 1
mkdir -p build
stage="$(mktemp -d "$PWD/build/stage.XXXXXX")"
app="$stage/cptr.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
plutil -lint Info.plist
plutil -lint cptr.entitlements
cp ../LICENSE "$app/Contents/Resources/LICENSE"
cp cptr.icns "$app/Contents/Resources/"
cp -R ../Stickers "$app/Contents/Resources/"
cp Info.plist "$app/Contents/Info.plist"
plutil -replace CFBundleShortVersionString -string "$version" "$app/Contents/Info.plist"
plutil -replace CFBundleVersion -string "$version" "$app/Contents/Info.plist"
for arch in arm64 x86_64; do
  xcrun --sdk macosx swiftc -swift-version 5 -target "$arch-apple-macosx15.0" -O Sources/*.swift -o "$stage/$arch"
done
exe="$app/Contents/MacOS/cptr"
xcrun lipo -create "$stage/arm64" "$stage/x86_64" -output "$exe"
xcrun lipo "$exe" -verify_arch arm64 x86_64
if [[ -n "${SIGN_IDENTITY:-}" ]]; then
  codesign --force --options runtime --entitlements cptr.entitlements --timestamp --sign "$SIGN_IDENTITY" "$app"
else
  echo 'Ad hoc preview. Apple Developer ID signing and notarization are off.' >&2
  codesign --force --entitlements cptr.entitlements --sign - "$app"
fi
codesign --verify --strict --deep "$app"
if [[ -n "${NOTARY_PROFILE:-}" ]]; then
  [[ -n "${SIGN_IDENTITY:-}" ]] || { echo 'NOTARY_PROFILE requires SIGN_IDENTITY' >&2; exit 1; }
  ditto -c -k --keepParent "$app" "$stage/submission.zip"
  xcrun notarytool submit "$stage/submission.zip" --keychain-profile "$NOTARY_PROFILE" --wait
  xcrun stapler staple "$app"
  xcrun stapler validate "$app"
  spctl --assess --type execute "$app"
fi
# Only update the build pointer after compilation and signing succeed.
printf '%s\n' "$app" > build/latest.txt
echo "Built $app"
