// Prépare le site : regroupe animations et animaux dans site/js/donnees.js, et copie les fichiers à télécharger.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
const racine = path.join(path.dirname(fileURLToPath(import.meta.url)), "..");
const lire = f => JSON.parse(fs.readFileSync(path.join(racine, f), "utf8"));
const ordre = ["chat-noir", "chat-roux", "chat-gris", "chat-siamois", "chien-brun", "carlin", "teckel", "araignee-noire", "araignee-sauteuse",
  "lapin", "souris", "hamster", "renard", "tigre", "ours", "panda"];
const animaux = ordre.map(id => lire(`animaux/${id}.animal`));
fs.writeFileSync(path.join(racine, "site/js/donnees.js"),
  "/* Fichier généré par outils/construire-site.mjs : ne pas modifier à la main. */\n" +
  "CC.chargerAnimations(" + JSON.stringify(lire("animations.json")) + ");\nCC.animaux = " + JSON.stringify(animaux) + ";\n");
fs.mkdirSync(path.join(racine, "site/animaux"), { recursive: true });
for (const id of ordre) fs.copyFileSync(path.join(racine, `animaux/${id}.animal`), path.join(racine, `site/animaux/${id}.animal`));
const exe = path.join(racine, "ChatCurseur.exe");
if (fs.existsSync(exe)) { fs.mkdirSync(path.join(racine, "site/telechargement"), { recursive: true }); fs.copyFileSync(exe, path.join(racine, "site/telechargement/ChatCurseur.exe")); }
// Versions Mac et Linux, si elles ont été construites (src/mac/construire.sh, src/linux/construire.sh)
const autres = { "ChatCurseur-mac.zip": /^ChatCurseur-mac\.zip$/, "ChatCurseur-linux-x64.tar.gz": /^ChatCurseur-linux-x64\.tar\.gz$/, "ChatCurseur-linux-x64.deb": /^chat-curseur_.*_amd64\.deb$/ };
const sortie = path.join(racine, "sortie"), prets = fs.existsSync(sortie) ? fs.readdirSync(sortie) : [];
for (const [nom, motif] of Object.entries(autres)) { const f = prets.filter(x => motif.test(x)).sort().pop(); if (f) fs.copyFileSync(path.join(sortie, f), path.join(racine, "site/telechargement", nom)); }
console.log(`${animaux.length} animaux, ${fs.existsSync(exe) ? "application copiée" : "application absente"}`);
