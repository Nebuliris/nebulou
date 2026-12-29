#!/bin/sh
# Construit la version Linux : sortie/Nebulou-linux-x64.tar.gz et sortie/nebulou_<version>_amd64.deb
# Se lance dans l'image décrite par src/linux/Dockerfile :
#   docker build -t nebulou-linux src/linux
#   docker run --rm -v "$PWD:/p" -w /p nebulou-linux sh src/linux/construire.sh
set -eu
cd "$(dirname "$0")/../.."
V=2.3.1
mkdir -p sortie
cp src/icone.png sortie/icone.png
gcc -std=gnu11 -O2 -Wall -Wno-deprecated-declarations -o sortie/nebulou src/linux/main.c \
  $(pkg-config --cflags --libs gtk+-3.0 x11 xi xfixes xext) -Wl,--as-needed -l:libquickjs.a -lm -ldl -lpthread
strip sortie/nebulou
P=$(mktemp -d); trap 'rm -rf "$P"' EXIT
D="$P/Nebulou"; mkdir "$D"
cp sortie/nebulou "$D/nebulou"; cp src/linux/LISEZMOI.txt src/linux/LICENCE-QuickJS.txt "$D/"
tar -C "$P" --owner=0 --group=0 -czf sortie/Nebulou-linux-x64.tar.gz Nebulou
R="$P/deb"; mkdir -p "$R/DEBIAN" "$R/usr/bin" "$R/usr/share/applications" "$R/usr/share/icons/hicolor/256x256/apps" "$R/usr/share/doc/nebulou"
cp sortie/nebulou "$R/usr/bin/"; cp src/linux/nebulou.desktop "$R/usr/share/applications/"; cp src/icone.png "$R/usr/share/icons/hicolor/256x256/apps/nebulou.png"
cp src/linux/LICENCE-QuickJS.txt "$R/usr/share/doc/nebulou/copyright"
find "$R" -type d -exec chmod 755 {} +; find "$R" -type f -exec chmod 644 {} +; chmod 755 "$R/usr/bin/nebulou"
cat > "$R/DEBIAN/control" <<F
Package: nebulou
Version: $V
Architecture: amd64
Maintainer: Nebuliris <https://nebuliris.fr>
Depends: libgtk-3-0 | libgtk-3-0t64, libxi6, libxfixes3, libxext6
Conflicts: chat-curseur
Replaces: chat-curseur
Section: games
Priority: optional
Homepage: https://nebuliris.fr
Description: Un petit animal qui suit la souris
 Il court derrière le pointeur, réagit aux clics et s'endort pendant les pauses.
F
dpkg-deb --root-owner-group --build "$R" "sortie/nebulou_${V}_amd64.deb" >/dev/null
ls -l sortie/*.deb sortie/*.tar.gz
