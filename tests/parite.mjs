// Vérifie que l'application (C#) et le site (JavaScript) dessinent exactement la même chose.
// Usage : ChatCurseur.exe --parite formes.txt   puis   node tests/parite.mjs formes.txt
import fs from "node:fs";
await import("../site/js/moteur.js");
await import("../site/js/donnees.js");
const CC = globalThis.CC, attendu = fs.readFileSync(process.argv[2], "utf8").trim().split(/\r?\n/), genres = { cap: 0, ell: 1, trait: 2, poly: 3, texte: 4 };
const obtenu = [];
function ecrire(im) {
  let a = 0, b = 0, c = 0, n = 0;
  for (const f of [...im.formes, ...im.effets]) {
    n++; c = (c * 31 + f.c + genres[f.k]) % 1000003;
    if (f.pts) { for (const p of f.pts) a += (p[0] + p[1]) * n; b += (f.w || 0) * n; }
    else if (f.k === "texte") a += (f.x + f.y * 2 + f.taille * 3) * n;
    else if (f.k === "ell") { a += (f.x + f.y * 2 + f.rx * 3) * n; b += (f.ry * 3 + f.ang) * n; }
    else { a += (f.x1 + f.y1 * 2 + f.r1 * 3) * n; b += (f.x2 + f.y2 * 2 + f.r2 * 3) * n; }
    b += f.a * n;
  }
  return [n, c, a, b];
}
for (const A of CC.animaux) for (const an of CC.bib.liste) for (let d = 0; d < 8; d++) {
  const a = new CC.Acteur(A); a.cap = a.capCible = d * 45 + 3; if (an.base) a.reagir(an.id); else a.jouer(an.id);
  for (let k = 0; k < 24; k++) { a.avancer(an.duree / 20); if (k % 4 === 3) obtenu.push([`${A.id}/${an.id}/${d}/${k}`, ecrire(CC.construire(A, a.pose, a.cap, { temps: a.temps }))]); }
}
const jeu = new CC.Comportement(CC.animaux[0]);
for (let k = 0; k < 4200; k++) {
  const t = k / 60, e = { x: 960, y: 540, bas: false, molette: 0, gauche: 0, haut: 0, droite: 1920, basEcran: 1080 };
  if (t < 12) { e.x = 960 + 700 * Math.sin(t * 1.1); e.y = 540 + 400 * Math.cos(t * 1.7); }
  else if (t < 14) e.x = 960 + 130 * (Math.floor(k / 5) % 2);
  else if (t > 20 && t < 23) e.x = 960 + 60 * Math.abs((t * 2) % 2 - 1);
  else if (t > 27 && t < 29) { e.bas = true; e.x = 960 + (t - 27) * 200; }
  else if (t > 31 && t < 32) e.molette = k % 6 === 0 ? -1 : 0;
  e.clicG = k === 2050; e.clicD = k === 2100; e.clicM = k === 2150; e.volume = k === 2220; e.attente = t > 40 && t < 43;
  jeu.pas(1 / 60, e, 1.25);
  if (k % 10 === 0) obtenu.push([`scenario/${k}`, [jeu.acteur.id, jeu.x, jeu.y, ...ecrire(jeu.image())]]);
}
let faux = 0;
if (obtenu.length !== attendu.length) { console.log(`Nombre d'images différent : ${attendu.length} / ${obtenu.length}`); faux++; }
obtenu.forEach(([nom, v], i) => {
  const w = (attendu[i] || "").split(" ");
  const ok = v.length === w.length && v.every((x, j) => typeof x === "string" ? x === w[j] : Math.abs(x - +w[j]) < 0.01 + Math.abs(x) * 1e-7);
  if (!ok && faux++ < 6) console.log(nom, v.join(" "), "| application :", w.join(" "));
});
console.log(faux ? `${faux} différence(s)` : `Parité parfaite sur ${obtenu.length} images`);
process.exit(faux ? 1 : 0);
