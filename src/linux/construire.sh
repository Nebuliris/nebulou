#!/bin/sh
# Construit la version Linux : sortie/ChatCurseur-linux-x64.tar.gz et sortie/chat-curseur_<version>_amd64.deb
# Se lance dans l'image décrite par src/linux/Dockerfile :
#   docker build -t chat-curseur-linux src/linux
#   docker run --rm -v "$PWD:/p" -w /p chat-curseur-linux sh src/linux/construire.sh
set -eu
cd "$(dirname "$0")/../.."
V=2.1.0
mkdir -p sortie
cp src/icone.png sortie/icone.png
gcc -std=gnu11 -O2 -Wall -Wno-deprecated-declarations -o sortie/chat-curseur src/linux/main.c \
  $(pkg-config --cflags --libs gtk+-3.0 x11 xi xfixes xext) -Wl,--as-needed -l:libquickjs.a -lm -ldl -lpthread
strip sortie/chat-curseur
P=$(mktemp -d); trap 'rm -rf "$P"' EXIT
D="$P/ChatCurseur"; mkdir "$D"
cp sortie/chat-curseur "$D/chat-curseur"; cp src/linux/LISEZMOI.txt src/linux/LICENCE-QuickJS.txt "$D/"
tar -C "$P" --owner=0 --group=0 -czf sortie/ChatCurseur-linux-x64.tar.gz ChatCurseur
R="$P/deb"; mkdir -p "$R/DEBIAN" "$R/usr/bin" "$R/usr/share/applications" "$R/usr/share/icons/hicolor/256x256/apps" "$R/usr/share/doc/chat-curseur"
cp sortie/chat-curseur "$R/usr/bin/"; cp src/linux/chat-curseur.desktop "$R/usr/share/applications/"; cp src/icone.png "$R/usr/share/icons/hicolor/256x256/apps/chat-curseur.png"
cp src/linux/LICENCE-QuickJS.txt "$R/usr/share/doc/chat-curseur/copyright"
find "$R" -type d -exec chmod 755 {} +; find "$R" -type f -exec chmod 644 {} +; chmod 755 "$R/usr/bin/chat-curseur"
cat > "$R/DEBIAN/control" <<F
Package: chat-curseur
Version: $V
Architecture: amd64
Maintainer: Nebuliris <https://nebuliris.fr>
Depends: libgtk-3-0 | libgtk-3-0t64, libxi6, libxfixes3, libxext6
Section: games
Priority: optional
Homepage: https://nebuliris.fr
Description: Un petit animal qui suit la souris
 Il court derrière le pointeur, réagit aux clics et s'endort pendant les pauses.
F
dpkg-deb --root-owner-group --build "$R" "sortie/chat-curseur_${V}_amd64.deb" >/dev/null
ls -l sortie/*.deb sortie/*.tar.gz
