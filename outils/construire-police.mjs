// L'application ne sait pas lire le format des polices du site (woff2). Ce script en tire src/titres.ttf (Mac)
// et src/titres.resources (Windows, police intégrée à l'exécutable). À relancer seulement si la police change.
import fs from "node:fs";
import path from "node:path";
import { brotliDecompressSync } from "node:zlib";
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";
const racine = path.join(path.dirname(fileURLToPath(import.meta.url)), ".."), w = fs.readFileSync(path.join(racine, "site/polices/bagel-fat-one-latin.woff2"));
const CONNUES = "cmap head hhea hmtx maxp name OS/2 post cvt_ fpgm glyf loca prep CFF_ VORG EBDT EBLC gasp hdmx kern LTSH PCLT VDMX vhea vmtx BASE GDEF GPOS GSUB".split(" ").map(t => t.replace("_", " "));

class Flux {
  constructor(b) { this.b = b; this.p = 0; }
  u8() { return this.b[this.p++]; }
  u16() { this.p += 2; return this.b.readUInt16BE(this.p - 2); }
  i16() { this.p += 2; return this.b.readInt16BE(this.p - 2); }
  u32() { this.p += 4; return this.b.readUInt32BE(this.p - 4); }
  prendre(n) { this.p += n; return this.b.subarray(this.p - n, this.p); }
  base128() { let v = 0, o; do { o = this.u8(); v = v * 128 + (o & 127); } while (o & 128); return v; }
  court() { const c = this.u8(); return c === 253 ? this.u16() : c === 255 ? this.u8() + 253 : c === 254 ? this.u8() + 506 : c; }
}
const f = new Flux(w); if (f.prendre(4).toString() !== "wOF2") throw new Error("woff2 attendu");
const genre = f.u32(); f.p = 12; const n = f.u16(); f.p = 20; const compresse = f.u32(); f.p = 48;
const tables = [];
for (let i = 0; i < n; i++) {
  const o = f.u8(), nom = (o & 63) === 63 ? f.prendre(4).toString() : CONNUES[o & 63], version = o >> 6, longueur = f.base128(), change = nom === "glyf" || nom === "loca" ? version !== 3 : version !== 0;
  if (!nom) throw new Error("table inconnue"); tables.push({ nom, change, taille: change ? f.base128() : longueur });
}
const donnees = new Flux(brotliDecompressSync(w.subarray(f.p, f.p + compresse))), T = {};
for (const t of tables) { t.b = Buffer.from(donnees.prendre(t.taille)); T[t.nom] = t; }

// Contours : woff2 les range par nature (points, drapeaux, coordonnées…), on les remet glyphe par glyphe
const xMin = [];
if (T.glyf.change) {
  const g = new Flux(T.glyf.b); g.p = 4; const nb = g.u16(); g.u16(); const tailles = Array.from({ length: 7 }, () => g.u32());
  const [contours, points, drapeaux, coords, composes, boites, instructions] = tailles.map(t => new Flux(g.prendre(t)));
  const carte = boites.prendre(4 * Math.floor((nb + 31) / 32)), sortie = [], loca = [0]; let pos = 0;
  const signe = (d, v) => d & 1 ? v : -v, i16 = l => { const b = Buffer.alloc(l.length * 2); l.forEach((v, i) => b.writeInt16BE(v, i * 2)); return b; }, u16 = v => { const b = Buffer.alloc(2); b.writeUInt16BE(v); return b; };
  for (let i = 0; i < nb; i++) {
    const c = contours.i16(), boite = carte[i >> 3] & (128 >> (i & 7)) ? boites.prendre(8) : null; let r = Buffer.alloc(0);
    if (c === -1) {
      const debut = composes.p; let d, instr = false;
      do { d = composes.u16(); composes.p += 2 + (d & 1 ? 4 : 2) + (d & 8 ? 2 : d & 64 ? 4 : d & 128 ? 8 : 0); instr ||= !!(d & 256); } while (d & 32);
      const corps = composes.b.subarray(debut, composes.p); let suite = []; if (instr) { const k = coords.court(); suite = [u16(k), instructions.prendre(k)]; }
      r = Buffer.concat([i16([-1]), boite, corps, ...suite]);
    } else if (c > 0) {
      const fins = []; let total = 0; for (let k = 0; k < c; k++) { total += points.court(); fins.push(total - 1); }
      const dr = [], dx = [], dy = []; let x = 0, y = 0, a = [1e9, 1e9, -1e9, -1e9];
      for (let k = 0; k < total; k++) {
        const o = drapeaux.u8(), d = o & 127, b = coords.prendre(d < 84 ? 1 : d < 120 ? 2 : d < 124 ? 3 : 4); let u, v;
        if (d < 10) { u = 0; v = signe(d, ((d & 14) << 7) + b[0]); } else if (d < 20) { u = signe(d, (((d - 10) & 14) << 7) + b[0]); v = 0; }
        else if (d < 84) { const q = d - 20; u = signe(d, 1 + (q & 48) + (b[0] >> 4)); v = signe(d >> 1, 1 + ((q & 12) << 2) + (b[0] & 15)); }
        else if (d < 120) { const q = d - 84; u = signe(d, 1 + (Math.floor(q / 12) << 8) + b[0]); v = signe(d >> 1, 1 + (((q % 12) >> 2) << 8) + b[1]); }
        else if (d < 124) { u = signe(d, (b[0] << 4) + (b[1] >> 4)); v = signe(d >> 1, ((b[1] & 15) << 8) + b[2]); }
        else { u = signe(d, (b[0] << 8) + b[1]); v = signe(d >> 1, (b[2] << 8) + b[3]); }
        dr.push(o & 128 ? 0 : 1); dx.push(u); dy.push(v); x += u; y += v; a = [Math.min(a[0], x), Math.min(a[1], y), Math.max(a[2], x), Math.max(a[3], y)];
      }
      const k = coords.court(); r = Buffer.concat([i16([c]), boite || i16(a), ...fins.map(u16), u16(k), instructions.prendre(k), Buffer.from(dr), i16(dx), i16(dy)]);
    }
    xMin.push(r.length ? r.readInt16BE(2) : 0); if (r.length % 4) r = Buffer.concat([r, Buffer.alloc(4 - r.length % 4)]);
    sortie.push(r); loca.push(pos += r.length);
  }
  T.glyf.b = Buffer.concat(sortie); T.loca.b = Buffer.alloc(loca.length * 4); loca.forEach((v, i) => T.loca.b.writeUInt32BE(v, i * 4)); T.head.b.writeInt16BE(1, 50);
}
if (T.hmtx.change) {
  const h = new Flux(T.hmtx.b), o = h.u8(), larges = T.hhea.b.readUInt16BE(34), nb = xMin.length, av = Array.from({ length: larges }, () => h.u16()), g = [];
  for (let i = 0; i < nb; i++) g.push((i < larges ? o & 1 : o & 2) ? xMin[i] : h.i16());
  const b = Buffer.alloc(larges * 4 + (nb - larges) * 2); for (let i = 0, p = 0; i < nb; i++) { if (i < larges) { b.writeUInt16BE(av[i], p); p += 2; } b.writeInt16BE(g[i], p); p += 2; } T.hmtx.b = b;
}
const somme = b => { let s = 0; for (let i = 0; i < b.length; i += 4) s = (s + ((b[i] << 24 >>> 0) + ((b[i + 1] || 0) << 16) + ((b[i + 2] || 0) << 8) + (b[i + 3] || 0))) >>> 0; return s; };
tables.sort((a, b) => a.nom < b.nom ? -1 : 1); const log = Math.floor(Math.log2(n)), tete = Buffer.alloc(12 + 16 * n); tete.writeUInt32BE(genre, 0);
[n, 16 << log, log, 16 * n - (16 << log)].forEach((v, i) => tete.writeUInt16BE(v, 4 + 2 * i)); T.head.b.writeUInt32BE(0, 8);
let pos = tete.length; const morceaux = [tete];
tables.forEach((t, i) => { const o = 12 + 16 * i; tete.write(t.nom, o, "latin1"); tete.writeUInt32BE(somme(t.b), o + 4); tete.writeUInt32BE(pos, o + 8); tete.writeUInt32BE(t.b.length, o + 12); const vide = (4 - t.b.length % 4) % 4; morceaux.push(t.b, Buffer.alloc(vide)); t.pos = pos; pos += t.b.length + vide; });
const ttf = Buffer.concat(morceaux); ttf.writeUInt32BE((0xB1B0AFBA - somme(ttf)) >>> 0, T.head.pos + 8);
const sortie = path.join(racine, "src/titres.ttf"), res = path.join(racine, "src/titres.resources"); fs.writeFileSync(sortie, ttf);
execFileSync("powershell.exe", ["-NoProfile", "-Command", "$w=New-Object Resources.ResourceWriter $env:NB_RES; $m=New-Object IO.MemoryStream (,[IO.File]::ReadAllBytes($env:NB_TTF)); $w.AddResource('titres.ttf',[IO.Stream]$m); $w.Generate(); $w.Close()"], { env: { ...process.env, NB_RES: res, NB_TTF: sortie }, stdio: "inherit" });
console.log(`police : ${ttf.length} octets, ${xMin.length} glyphes`);
