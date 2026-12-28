// Tests du moteur côté site : node --test tests/
import test from "node:test";
import assert from "node:assert/strict";
await import("../site/js/moteur.js");
await import("../site/js/donnees.js");
const CC = globalThis.CC, DT = 1 / 60;
const image = (A, a) => CC.construire(A, a.pose, a.cap, { temps: a.temps });
function saut(p, q) { let m = 0; for (let i = 0; i < p.length; i++) m = Math.max(m, Math.hypot(p[i][0] - q[i][0], p[i][1] - q[i][1])); return m; }

test("16 animaux, 16 animations, 5 familles", () => {
  assert.equal(CC.animaux.length, 16); assert.equal(CC.bib.liste.length, 16);
  assert.equal(new Set(CC.animaux.map(a => a.famille)).size, 5);
});

test("chaque animation, pour chaque animal, dans les 8 directions : cadre respecté et aucun saut", () => {
  let pire = [0], cadre = [0, 0, 0, 0];
  for (const A of CC.animaux) for (const an of CC.bib.liste) for (let d = 0; d < 8; d++) {
    const a = new CC.Acteur(A); a.cap = a.capCible = d * 45;
    if (an.base) a.reagir(an.id); else a.jouer(an.id);
    let avant = null;
    for (let t = 0; t < an.duree * 2 + 0.4; t += DT) {
      a.avancer(DT);
      const im = image(A, a);
      for (const f of im.formes) {
        const x1 = f.k === "ell" ? f.x - Math.max(f.rx, f.ry) : f.k === "cap" ? Math.min(f.x1 - f.r1, f.x2 - f.r2) : Math.min(...f.pts.map(p => p[0]));
        const x2 = f.k === "ell" ? f.x + Math.max(f.rx, f.ry) : f.k === "cap" ? Math.max(f.x1 + f.r1, f.x2 + f.r2) : Math.max(...f.pts.map(p => p[0]));
        const y1 = f.k === "ell" ? f.y - Math.max(f.rx, f.ry) : f.k === "cap" ? Math.min(f.y1 - f.r1, f.y2 - f.r2) : Math.min(...f.pts.map(p => p[1]));
        const y2 = f.k === "ell" ? f.y + Math.max(f.rx, f.ry) : f.k === "cap" ? Math.max(f.y1 + f.r1, f.y2 + f.r2) : Math.max(...f.pts.map(p => p[1]));
        assert.ok(Number.isFinite(x1 + x2 + y1 + y2), `${A.id} ${an.id}`);
        cadre = [Math.min(cadre[0], x1), Math.min(cadre[1], y1), Math.max(cadre[2], x2), Math.max(cadre[3], y2)];
      }
      if (avant) { const s = saut(avant, im.reperes); if (s > pire[0]) pire = [s, A.id, an.id, d, +t.toFixed(2)]; }
      avant = im.reperes;
    }
  }
  console.log("plus grand déplacement par image :", pire, "cadre :", cadre.map(Math.round));
  assert.ok(pire[0] < 22, String(pire));
  assert.ok(cadre[0] > -128 && cadre[2] < 128 && cadre[1] > -178 && cadre[3] < 48, String(cadre));
});

test("aucun saut en passant de n'importe quelle animation à n'importe quelle autre", () => {
  let pire = [0];
  const boucles = CC.bib.liste.filter(a => !a.base);
  for (const A of CC.animaux) for (const x of boucles) for (const y of boucles) for (const moment of [0.3, 0.7]) {
    const a = new CC.Acteur(A); a.jouer(x.id); a.depart = null;
    for (let t = 0; t < x.duree * moment; t += DT) a.avancer(DT);
    let avant = image(A, a).reperes; a.jouer(y.id, true);
    for (let i = 0; i < 40; i++) { a.avancer(DT); const r = image(A, a).reperes, s = saut(avant, r); if (s > pire[0]) pire = [s, A.id, x.id, y.id, i]; avant = r; }
  }
  console.log("pire transition :", pire);
  assert.ok(pire[0] < 34, String(pire));
});

/* Comportement */
const E = (x, y, p) => Object.assign({ x, y, bas: false, clicG: false, clicD: false, clicM: false, molette: 0, attente: false, volume: false, gauche: 0, haut: 0, droite: 1920, basEcran: 1080 }, p);
const pendant = (c, s, e) => { for (let t = 0; t < s; t += DT) c.pas(DT, e, 1); };
const nouveau = () => { const c = new CC.Comportement(CC.animaux[0]); pendant(c, 0.5, E(500, 500)); return c; };
test("A1 marche puis court, dans les 8 directions", () => {
  for (let d = 0; d < 8; d++) {
    const c = nouveau(), a = d * Math.PI / 4, X = 900 + Math.cos(a) * 340, Y = 540 + Math.sin(a) * 340;
    pendant(c, 3, E(900, 540)); let court = false, marche = false; const caps = {};
    for (let i = 0; i < 90; i++) { c.pas(DT, E(X, Y), 1); court ||= c.acteur.id === "course"; marche ||= c.acteur.id === "marche"; if (c.marche) caps[c.acteur.capCible] = (caps[c.acteur.capCible] || 0) + 1; }
    assert.ok(court && marche, `dir ${d}`);
    if (d % 4 !== 0) assert.ok(caps[d * 45], `cap ${d * 45} : ${JSON.stringify(caps)}`);
  }
});
test("A2 pattes gauche, droite, puis les deux", () => {
  for (const [k, id] of [["clicG", "patte-gauche"], ["clicD", "patte-droite"], ["clicM", "deux-pattes"]]) {
    const c = nouveau(); c.pas(DT, E(500, 500, { [k]: true }), 1); assert.equal(c.acteur.dessus, id); pendant(c, 1, E(500, 500)); assert.equal(c.acteur.dessus, null);
  }
});
test("A3 s'agrippe exactement au point saisi et se balance", () => {
  const c = nouveau(); let max = 0;
  for (let i = 0; i < 60; i++) c.pas(DT, E(500 + i * 8, 500, { bas: true }), 1), max = Math.max(max, Math.abs(c.bal));
  assert.equal(c.acteur.id, "accroche"); assert.ok(max > 10);
  assert.ok(Math.abs(c.y - c.image().prise - 500) < 0.6, `${c.y - c.image().prise}`);
  c.pas(DT, E(972, 500), 1); assert.equal(c.acteur.id, "bond");
});
test("A4 indicateur pendant l'attente, puis il s'efface", () => {
  const c = nouveau(); pendant(c, 0.6, E(500, 500, { attente: true })); assert.ok(c.acteur.pose.indicateur > 0.95);
  pendant(c, 0.6, E(500, 500)); assert.equal(c.acteur.pose.indicateur, 0);
});
test("A5 roule dans le sens de la molette", () => {
  for (const s of [1, -1]) { const c = nouveau(); c.pas(DT, E(500, 500, { molette: s }), 1); pendant(c, 0.2, E(500, 500)); assert.equal(c.acteur.id, "boule"); assert.equal(Math.sign(c.acteur.rouleau), s); pendant(c, 1, E(500, 500)); assert.equal(c.acteur.id, "assis"); }
});
const secouer = (c, amp, demi, duree) => { const vus = new Set(); for (let t = 0; t < duree; t += DT) { const u = (t / demi) % 2, k = u < 1 ? u : 2 - u; c.pas(DT, E(500 + amp * k, 500), 1); vus.add(c.acteur.id); } return vus; };
test("A6 et A7 secouer fort étourdit, secouer doucement fait ronronner", () => {
  let c = nouveau(), v = secouer(c, 220, 0.09, 1.5); assert.ok(v.has("etourdi") && !v.has("ronron"), [...v].join());
  c = nouveau(); v = secouer(c, 60, 0.3, 3); assert.ok(v.has("ronron") && !v.has("etourdi"), [...v].join());
});
test("A8 et A9 s'assied, se couche, dort après 8 secondes, puis s'étire", () => {
  const c = nouveau(); pendant(c, 3, E(500, 500)); assert.equal(c.acteur.id, "assis"); pendant(c, 3, E(500, 500)); assert.equal(c.acteur.id, "couche");
  pendant(c, 3, E(500, 500)); assert.equal(c.acteur.id, "dort"); c.pas(DT, E(503, 500), 1); assert.equal(c.acteur.id, "reveil");
  pendant(c, 0.5, E(900, 700)); assert.equal(c.acteur.id, "reveil"); pendant(c, 1, E(900, 700)); assert.ok(["marche", "course"].includes(c.acteur.id));
});
test("A10 donne de la voix", () => { const c = nouveau(); c.pas(DT, E(500, 500, { volume: true }), 1); assert.equal(c.acteur.dessus, "miaule"); pendant(c, 0.4, E(500, 500)); assert.ok(c.acteur.pose.bulle > 0.9); });
test("chaque réaction se désactive", () => {
  const c = nouveau(); for (const k in c.options) c.options[k] = false;
  c.pas(DT, E(500, 500, { clicG: true, molette: 1, attente: true, volume: true }), 1); assert.equal(c.acteur.dessus, null);
  secouer(c, 220, 0.09, 1.5); pendant(c, 12, E(500, 500)); assert.equal(c.acteur.id, "assis");
});
test("reste dans l'écran, y compris sur un second écran à gauche", () => {
  const c = nouveau(); pendant(c, 4, E(0, 0)); assert.ok(c.x >= 35 && c.y >= 105); pendant(c, 4, E(1919, 1079)); assert.ok(c.x <= 1885 && c.y <= 1080);
  const e = E(-600, 300, { gauche: -1280, droite: 0, haut: -200, basEcran: 824 }); pendant(c, 4, e); assert.ok(Math.abs(c.x + 545) < 6 || Math.abs(c.x + 655) < 6);
});
