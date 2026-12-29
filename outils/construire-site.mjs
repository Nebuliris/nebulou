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
// Sons en base64 : le site marche ainsi même ouvert directement depuis un dossier
const sons = fs.readdirSync(path.join(racine, "sons")).filter(f => f.endsWith(".wav")).map(f => [f.slice(0, -4), fs.readFileSync(path.join(racine, "sons", f)).subarray(44).toString("base64")]);
fs.writeFileSync(path.join(racine, "site/js/enregistrements.js"),
  "/* Fichier généré par outils/construire-site.mjs. Sons en domaine public (CC0) : voir sons/CREDITS.md. */\nCC.sons.charger(" + JSON.stringify(Object.fromEntries(sons)) + ");\n");
fs.mkdirSync(path.join(racine, "site/animaux"), { recursive: true });
for (const id of ordre) fs.copyFileSync(path.join(racine, `animaux/${id}.animal`), path.join(racine, `site/animaux/${id}.animal`));
const exe = path.join(racine, "ChatCurseur.exe");
if (fs.existsSync(exe)) { fs.mkdirSync(path.join(racine, "site/telechargement"), { recursive: true }); fs.copyFileSync(exe, path.join(racine, "site/telechargement/ChatCurseur.exe")); }
console.log(`${animaux.length} animaux, ${fs.existsSync(exe) ? "application copiée" : "application absente"}`);
