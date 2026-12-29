#!/bin/bash
# Essai de bout en bout dans un bureau X11 virtuel, sans rien toucher à l'ordinateur. Images et journal dans sortie/essai-linux/.
set -u
cd "$(dirname "$0")/../.."; O=$PWD/sortie/essai-linux; mkdir -p "$O"; rm -f "$O"/*; A=$PWD/sortie/nebulou; ECHECS=0
ok() { if [ "$1" = 0 ]; then echo "OK     $2"; else echo "ECHEC  $2"; ECHECS=$((ECHECS+1)); fi; }
export HOME; HOME=$(mktemp -d); export XDG_CONFIG_HOME=$HOME/.config; CFG=$XDG_CONFIG_HOME/nebulou
eval "$(dbus-launch --sh-syntax)"
Xvfb :7 -screen 0 1280x800x24 >/dev/null 2>&1 & export DISPLAY=:7; sleep 1; xsetroot -solid '#7FA8C9' 2>/dev/null; openbox >/dev/null 2>&1 & 
[ "${1:-}" = sans-transparence ] || { xcompmgr >/dev/null 2>&1 & }
sleep 1; xdotool mousemove 900 400
vue() { import -window root "$O/$1.png"; }
sous() { xwininfo -name "Nebulou (animal)" 2>/dev/null | awk '/Absolute upper-left X/{x=$4}/Absolute upper-left Y/{y=$4}/Width/{w=$2}/Map State/{print x+int(w/2), y, $3}'; }
"$A" --planche "$O/planche.png"; ok $? "planche dessinée"
# Réglages laissés par l'ancien nom du projet
V=$XDG_CONFIG_HOME/chat-curseur; mkdir -p "$V/animaux" "$XDG_CONFIG_HOME/autostart"; echo 'Taille=0.9' > "$V/reglages.txt"; echo '[Desktop Entry]' > "$XDG_CONFIG_HOME/autostart/chat-curseur.desktop"
"$A" --discret 2>"$O/journal.log" & P=$!; sleep 2.5; vue 1-assis
read -r x y e <<<"$(sous)"; echo "       animal en $x,$y $e pour une souris en 900,400"; [ "$e" = IsViewable ] && [ $((x-900)) -lt 60 ] && [ $((900-x)) -lt 60 ]; ok $? "l'animal est près de la souris"
xdotool mousemove 300 600; sleep 0.25; vue 2-course; sleep 1.5; read -r x y e <<<"$(sous)"; [ $((x-300)) -lt 60 ] && [ $((300-x)) -lt 60 ]; ok $? "il suit la souris"
xdotool click 1; sleep 0.12; vue 3-clic; sleep 0.6; xdotool click 4; sleep 0.15; vue 4-molette; sleep 1.2
xdotool mousedown 1; for i in 1 2 3 4 5; do xdotool mousemove $((300+i*30)) $((600-i*30)); sleep 0.05; done; sleep 0.4; vue 5-glisser; xdotool mouseup 1; sleep 1.2
xdotool key XF86AudioRaiseVolume; xdotool keydown XF86AudioRaiseVolume; sleep 0.35; vue 6-volume; xdotool keyup XF86AudioRaiseVolume; sleep 1
xdotool key ctrl+alt+c; sleep 0.4; [ -z "$(sous | grep IsViewable)" ]; ok $? "Ctrl + Alt + C le cache"; xdotool key ctrl+alt+c; sleep 0.4; sous | grep -q IsViewable; ok $? "le même raccourci le ramène"
# Les clics traversent l'animal : la fenêtre sous le pointeur n'est jamais la sienne
read -r x y e <<<"$(sous)"; xdotool mousemove "$x" $((y+120)); W=$(xdotool getmouselocation --shell | sed -n 's/^WINDOW=//p'); [ "$W" != "$(xdotool search --name 'animal')" ]; ok $? "les clics le traversent"
xdotool mousemove 1200 700
[ ! -e "$V" ] && grep -q '^Taille=0.9' "$CFG/reglages.txt" && [ -d "$CFG/animaux" ]; ok $? "les réglages de Chat Curseur sont repris"
[ ! -e "$XDG_CONFIG_HOME/autostart/chat-curseur.desktop" ] && grep -q "Exec=.*nebulou" "$XDG_CONFIG_HOME/autostart/nebulou.desktop"; ok $? "le lancement automatique est repris"
"$A" & sleep 2.5; vue 7-fenetre; [ "$(pgrep -xc nebulou)" = 1 ]; ok $? "un second lancement ouvre la fenêtre de l'animal déjà là"
[ -z "$(xdotool search --name '^N.*bulou$')" ]; [ $? = 1 ]; ok $? "la fenêtre est ouverte"
W=$(xdotool search --onlyvisible --name '^N.*bulou$' | tail -1); eval "$(xdotool getwindowgeometry --shell "$W")"
xdotool mousemove $((X+260)) $((Y+470)) click 1; sleep 1.5; vue 8-autre-animal; grep '^Animal=' "$CFG/reglages.txt"; ! grep -q '^Animal=chat-noir' "$CFG/reglages.txt"; ok $? "un clic choisit un autre animal et l'enregistre"
for i in 1 2 3 4 5 6 7 8; do xdotool mousemove $((X+700)) $((Y+400)) click 5; done; sleep 0.6; vue 9-reglages; for i in $(seq 30); do xdotool click 5; done; sleep 0.6; vue 10-bas
xdotool windowsize "$W" 700 500 2>/dev/null; sleep 0.6; vue 11-petite
xdotool windowactivate --sync "$W" key alt+F4; sleep 0.8; [ -z "$(xdotool search --onlyvisible --name "^N.*bulou$")" ]; ok $? "la fenêtre se ferme"; kill -0 $P; ok $? "fermer la fenêtre laisse l'animal"
kill $P; sleep 0.3
# Animal ajouté, fichier abîmé, réglages abîmés
mkdir -p "$CFG/animaux"; sed 's/"id": "renard"/"id": "goupil"/;s/"nom": "[^"]*"/"nom": "Goupil"/' animaux/renard.animal > "$CFG/animaux/goupil.animal"; echo '{"format":' > "$CFG/animaux/casse.animal"; printf 'Animal=goupil\nTaille=abc\nn importe' > "$CFG/reglages.txt"
"$A" 2>>"$O/journal.log" & P=$!; sleep 2.5; vue 12-ajoute; kill -0 $P; ok $? "démarre avec un animal ajouté et des fichiers abîmés"; kill $P; sleep 0.3
"$A" --mesure | tee "$O/mesure.log"
grep -viE "dconf|a11y|accessibility bus" "$O/journal.log" | grep -v '^$'; ! grep -qE "Erreur interne|CRITICAL" "$O/journal.log"; ok $? "aucune erreur dans le journal"
echo "$ECHECS échec(s)"; exit $ECHECS
