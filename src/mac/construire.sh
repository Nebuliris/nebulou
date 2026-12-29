#!/bin/bash
# Construit la version Mac (Intel et Apple Silicon) : sortie/Nebulou-mac.zip. Se lance sur un Mac avec les outils Xcode.
set -euo pipefail
cd "$(dirname "$0")/../.."
A="sortie/Nebulou.app"; rm -rf "$A" sortie/Nebulou-mac.zip; mkdir -p "$A/Contents/MacOS" "$A/Contents/Resources"
cp src/mac/Info.plist "$A/Contents/"; cp site/js/moteur.js site/js/donnees.js src/commun/bureau.js src/titres.ttf "$A/Contents/Resources/"
I=$(mktemp -d)/icone.iconset; mkdir "$I"
for t in 16 32 128 256; do sips -z $t $t src/icone.png --out "$I/icon_${t}x${t}.png" >/dev/null; done
for t in 16 128; do sips -z $((t*2)) $((t*2)) src/icone.png --out "$I/icon_${t}x${t}@2x.png" >/dev/null; done
iconutil -c icns "$I" -o "$A/Contents/Resources/icone.icns"
clang -fobjc-arc -O2 -Wall -Wno-deprecated-declarations -mmacosx-version-min=11.0 -arch x86_64 -arch arm64 -o "$A/Contents/MacOS/Nebulou" src/mac/main.m \
  -framework Cocoa -framework JavaScriptCore -framework CoreAudio -framework CoreText -framework Carbon -framework UniformTypeIdentifiers
strip -x "$A/Contents/MacOS/Nebulou"
codesign --force --sign - "$A"; codesign --verify --strict "$A" # signature locale, sans certificat Apple
ditto -c -k --keepParent "$A" sortie/Nebulou-mac.zip
lipo -info "$A/Contents/MacOS/Nebulou"; ls -l sortie/Nebulou-mac.zip
