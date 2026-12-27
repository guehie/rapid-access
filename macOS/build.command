#!/bin/bash
set -eu
cd "$(dirname "$0")"
app="build/Rapid Access.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp Info.plist "$app/Contents/"
cp A4.pdf RapidAccess.icns ../artwork/keyboard.png "$app/Contents/Resources/"
for cpu in arm64 x86_64
do
    xcrun swiftc -O -target "$cpu-apple-macos13.0" Keyboard.swift Mapping.swift Keybed.swift RapidAccess.swift -o "build/RapidAccess-$cpu"
done
xcrun lipo -create build/RapidAccess-arm64 build/RapidAccess-x86_64 -output "$app/Contents/MacOS/RapidAccess"
codesign --force --sign - "$app"
codesign --verify --strict "$app"
echo "$app"
