// Quand l'animal tourne, aucune partie ne doit passer d'un coup devant ou derrière une autre.
import { test } from "node:test";
import assert from "node:assert/strict";
await import(process.env.MOTEUR || "../site/js/moteur.js"); await import("../site/js/donnees.js");
const CC = globalThis.CC, L = 60, H = 58, PAS = 2, eloigne = (a, b) => Math.max(...[0, 8, 16].map(d => Math.abs((a >> d & 255) - (b >> d & 255)))) > 45;

function dansCapsule(f, x, y) { // réunion des cercles entre les deux bouts
  const dx = f.x2 - f.x1, dy = f.y2 - f.y1, d = Math.hypot(dx, dy), dr = f.r2 - f.r1;
  if (Math.hypot(x - f.x1, y - f.y1) < f.r1 || Math.hypot(x - f.x2, y - f.y2) < f.r2) return true;
  if (d <= Math.abs(dr)) return false;
  const u = ((x - f.x1) * dx + (y - f.y1) * dy) / d, v = Math.abs((y - f.y1) * dx - (x - f.x1) * dy) / d, t = Math.max(0, Math.min(1, (u + v * dr / Math.sqrt(d * d - dr * dr)) / d));
  return Math.hypot(u - t * d, v) < f.r1 + t * dr;
}
function dans(f, x, y) {
  if (f.k === "ell") { const c = Math.cos(f.ang), s = Math.sin(f.ang), a = x - f.x, b = y - f.y; return ((a * c + b * s) / f.rx) ** 2 + ((b * c - a * s) / f.ry) ** 2 < 1; }
  if (f.k === "cap") return dansCapsule(f, x, y);
  if (f.k === "trait") return f.pts.some((p, i) => i && dansCapsule({ x1: f.pts[i - 1][0], y1: f.pts[i - 1][1], x2: p[0], y2: p[1], r1: f.w / 2, r2: f.w / 2 }, x, y));
  let r = false; for (let i = 0, j = f.pts.length - 1; i < f.pts.length; j = i++) { const a = f.pts[i], b = f.pts[j]; if (a[1] > y !== b[1] > y && x < (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1]) + a[0]) r = !r; }
  return r;
}
function bornes(f) {
  if (f.k === "ell") { const r = Math.max(f.rx, f.ry); return [f.x - r, f.y - r, f.x + r, f.y + r]; }
  if (f.k === "cap") return [Math.min(f.x1 - f.r1, f.x2 - f.r2), Math.min(f.y1 - f.r1, f.y2 - f.r2), Math.max(f.x1 + f.r1, f.x2 + f.r2), Math.max(f.y1 + f.r1, f.y2 + f.r2)];
  const w = (f.w || 0) / 2, X = f.pts.map(p => p[0]), Y = f.pts.map(p => p[1]); return [Math.min(...X) - w, Math.min(...Y) - w, Math.max(...X) + w, Math.max(...Y) + w];
}
function image(formes) {
  const g = new Int32Array(L * H).fill(0x7fa8c9);
  for (const f of formes) {
    if (f.a < 0.5) continue;
    const b = bornes(f), i0 = Math.max(0, Math.ceil(b[0] / PAS + L / 2)), i1 = Math.min(L - 1, Math.floor(b[2] / PAS + L / 2)), j0 = Math.max(0, Math.ceil(b[1] / PAS + H - 4)), j1 = Math.min(H - 1, Math.floor(b[3] / PAS + H - 4));
    for (let j = j0; j <= j1; j++) for (let i = i0; i <= i1; i++) if (dans(f, (i - L / 2) * PAS, (j - H + 4) * PAS)) g[j * L + i] = f.c;
  }
  return g;
}
const compter = (g, h) => { let n = 0; for (let i = 0; i < g.length; i++) if (g[i] !== h[i] && eloigne(g[i], h[i])) n++; return n; };
for (const [id, anim] of [["chat-siamois", "marche"], ["tigre", "marche"], ["tigre", "course"], ["panda", "marche"], ["panda", "assis"], ["panda", "couche"], ["lapin", "assis"], ["chien-brun", "assis"], ["teckel", "couche"], ["araignee-sauteuse", "marche"]])
  test(`${id}, ${anim} : un tour complet sans saut`, () => {
    const A = CC.animaux.find(a => a.id === id), a = new CC.Acteur(A); a.jouer(anim); for (let i = 0; i < 20; i++) a.avancer(1 / 60);
    const vue = cap => image(CC.construire(A, a.pose, cap, { temps: 0.5 }).formes);
    let avant = vue(0), pire = 0, ou = 0;
    for (let cap = 1; cap <= 360; cap++) {
      const g = vue(cap); let bas = cap - 1, haut = cap, B = avant, C = g, n = compter(B, C);
      // Un mouvement disparaît quand le pas devient minuscule, un vrai saut garde sa taille
      for (let i = 0; i < 9 && n > 2; i++) { const m = (bas + haut) / 2, M = vue(m), p = compter(B, M), q = compter(M, C); if (p >= q) { haut = m; C = M; n = p; } else { bas = m; B = M; n = q; } }
      if (n > pire) { pire = n; ou = haut; }
      avant = g;
    }
    if (process.env.MESURE) console.log("saut", id, anim, pire, ou);
    assert.ok(pire <= 5, `${pire} points changent d'un coup à ${ou}°`);
  });

test("les rayures ne s'empilent pas en un paquet noir", () => {
  const T = CC.animaux.find(a => a.id === "tigre"), noir = parseInt(T.couleurs.motif.slice(1), 16), A = Object.assign({}, T, { queue: { forme: "aucune" }, motifs: T.motifs.filter(m => m.zone === "corps") });
  for (const anim of ["marche", "course"]) {
    const a = new CC.Acteur(A); a.jouer(anim); for (let i = 0; i < 20; i++) a.avancer(1 / 60);
    let pire = 0, ou = 0;
    for (let cap = 240; cap <= 300; cap += 5) { const n = image(CC.construire(A, a.pose, cap, {}).formes).filter(c => c === noir).length; if (n > pire) { pire = n; ou = cap; } }
    if (process.env.MESURE) console.log("rayures", anim, pire, ou);
    assert.ok(pire < 55, `${anim} : ${pire} points noirs à ${ou}°`);
  }
});
