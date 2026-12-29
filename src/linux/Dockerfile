# Image de construction et d'essai de la version Linux. QuickJS vient des sources du paquet Debian, vérifiées par apt.
FROM debian:trixie-slim AS quickjs
RUN sed -i 's/^Types: deb$/Types: deb deb-src/' /etc/apt/sources.list.d/debian.sources && apt-get update -qq \
 && apt-get install -y -qq --no-install-recommends dpkg-dev >/dev/null && mkdir /q && cd /q && apt-get source -qq quickjs && mv quickjs-*/ src

FROM ubuntu:22.04
RUN apt-get update -qq && DEBIAN_FRONTEND=noninteractive apt-get install -y -qq --no-install-recommends gcc make libc6-dev pkg-config libgtk-3-dev libxi-dev libxfixes-dev libxext-dev dpkg-dev \
  xvfb xdotool imagemagick x11-utils fonts-dejavu-core dbus-x11 xcompmgr openbox adwaita-icon-theme >/dev/null
COPY --from=quickjs /q/src /quickjs
RUN cd /quickjs && make -s libquickjs.a >/dev/null 2>&1 && mkdir -p /usr/local/include/quickjs && cp quickjs.h /usr/local/include/quickjs/ && cp libquickjs.a /usr/local/lib/ && sed -n 1,24p quickjs.c > /quickjs/LICENCE
