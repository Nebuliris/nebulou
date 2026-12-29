// Partie commune des versions Mac et Linux
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync, readdirSync } from "node:fs";
import vm from "node:vm";
const lire = f => readFileSync(new URL("../" + f, import.meta.url), "utf8");
function nouveau() {
  const c = vm.createContext({}); for (const f of ["site/js/moteur.js", "site/js/donnees.js", "src/commun/bureau.js"]) vm.runInContext(lire(f), c, { filename: f });
  return vm.runInContext("B", c);
}
const renard = () => JSON.parse(lire("animaux/renard.animal"));
const modifie = f => { const a = renard(); a.id = "goupil"; a.nom = "Goupil"; f(a); return JSON.stringify(a); };

// Relit la suite de nombres comme le fait le code natif
function relire(B, n) {
  const S = B.S, r = []; let i = 4; assert.equal(S[3], n);
  while (i < n) {
    const g = S[i], l = { 1: 11, 2: 12, 3: 6 + 2 * S[i + 5], 4: 4 + 2 * S[i + 3], 5: 6 }[g]; assert.ok(l, "forme " + g);
    for (let k = i; k < i + l; k++) assert.ok(Number.isFinite(S[k]), `forme ${g}, valeur ${k - i}`);
    r.push(g); i += l;
  }
  assert.equal(i, n); return r;
}

test("chaque animal et chaque animation donnent une suite de formes lisible", () => {
  const B = nouveau(), anims = JSON.parse(lire("animations.json")).animations;
  for (const a of B.tous()) for (const an of anims) for (const cap of [0, 135, 270]) {
    const r = relire(B, B.figer(a.id, an.id, an.duree * 0.4, cap, 0, 0, 1)); assert.ok(r.length > 15, a.id + " " + an.id);
  }
});
test("l'animal rejoint la souris, réagit et s'endort", () => {
  const B = nouveau(); let t = 0; const pas = (x, y, b = 0, m = 0) => { relire(B, B.pas(t += 0.016, x, y, b, m, -1, 0, 0, 1920, 1080, 1, 1)); };
  for (let i = 0; i < 200; i++) pas(900, 500);
  assert.ok(Math.abs(B.jeu.x - 900) < 60 && Math.abs(B.jeu.y - 532) < 5); assert.ok(B.etat[2] === 242 && B.etat[3] === 206);
  pas(900, 500, 2); assert.equal(B.jeu.acteur.dessus, "patte-gauche"); pas(900, 500, 0, 1); assert.equal(B.jeu.acteur.id, "boule");
  for (let i = 0; i < 900; i++) pas(900, 500); assert.equal(B.jeu.acteur.id, "dort"); assert.equal(B.etat[4], 0.066);
  pas(900, 500, 32); assert.equal(B.jeu.acteur.dessus, "miaule"); for (let i = 0; i < 20; i++) pas(900, 500); assert.equal(B.texte(), "Miaou");
});
test("réglages : aller-retour, valeurs abîmées, fichier de Windows", () => {
  const B = nouveau(); B.regler("Taille", "1.2"); B.regler("Patte", "false"); B.choisir("panda"); B.regler("PelageColor", "#aabbcc");
  const C = nouveau(); C.lire(B.reglages()); assert.equal(C.reglages(), B.reglages()); assert.equal(C.valeurs().Animal, "panda"); assert.equal(C.jeu.options.patte, false);
  C.lire("Taille=abc\r\nContour=99\r\nContourColor=xx\r\nRelief=peut-être\r\nRaccourciModif=3\r\nAnimal=licorne\r\n__proto__=1\r\nn'importe quoi");
  const v = C.valeurs(); assert.deepEqual([v.Taille, v.Contour, v.ContourColor, v.Relief, v.Animal], [0.8, 6, "#FFFFFF", true, "chat-noir"]);
});
test("un fichier d'animal à l'ancien nom du projet reste accepté", () => {
  const B = nouveau(), t = lire("animaux/renard.animal");
  for (const f of ["nebulou/animal", "chat-curseur/animal"]) assert.ok(!JSON.parse(B.ajouter(t.replace("nebulou/animal", f).replace('"id": "renard"', '"id": "essai-nom"'))).erreur, f);
  B.retirer("essai-nom");
});
test("les 16 animaux passent la vérification, et un ajout se choisit puis se retire", () => {
  const B = nouveau(); for (const f of readdirSync(new URL("../animaux/", import.meta.url))) B.analyser(lire("animaux/" + f));
  assert.match(JSON.parse(B.ajouter(lire("animaux/renard.animal"))).erreur, /déjà inclus/);
  assert.equal(JSON.parse(B.ajouter(modifie(() => { }))).nom, "Goupil"); assert.equal(B.tous().length, 17); B.choisir("goupil"); assert.equal(B.jeu.animal.nom, "Goupil");
  assert.ok(JSON.parse(B.fenetre("mac")).ajoute); assert.ok(B.retirer("goupil")); assert.equal(B.valeurs().Animal, "chat-noir"); assert.ok(!B.retirer("renard"));
});
test("les fichiers abîmés sont refusés avec une explication", () => {
  const B = nouveau(), non = (texte, motif) => assert.match(JSON.parse(B.ajouter(texte)).erreur || "accepté", motif);
  non("", /abîmé/); non("[1]", /pas un fichier d'animal/); non("{}", /Nébulou/); non("{".repeat(9000), /abîmé/);
  non(modifie(a => { a.corps.longueur = 1e9; }), /corps\.longueur.*entre 10 et 70/); non(modifie(a => { a.id = "../x"; }), /id/); non(modifie(a => { delete a.yeux; }), /Il manque « yeux »/);
  non(modifie(a => { a.version = 2; }), /plus récente/); non(modifie(a => { a.couleurs.pelage = "rouge"; }), /couleur/); non(modifie(a => { a.cri.texte = "x".repeat(15); }), /14/);
  non(modifie(a => { a.animations = { vole: {} }; }), /vole/); non(modifie(a => { a.animations = { assis: { aile: 1 } }; }), /canal/); non(modifie(a => { a.animations = { assis: { haut: [[0, 1], ["x", 2]] } }; }), /mal formée/);
  assert.equal(B.tous().length, 16);
});
test("un animal réduit aux champs obligatoires se dessine", () => {
  const B = nouveau(), a = renard(), mini = { format: a.format, version: 1, id: "mini", nom: "Mini", famille: "petits", espece: "quadrupede", couleurs: { pelage: "#808080", yeux: "#202020" }, corps: { longueur: 30, croupe: 15, poitrail: 14, pattes: 8, epaisseur: 5, ecart: 8 }, tete: { rayon: 20, avant: 10, haut: 15 }, yeux: { taille: 5, ecart: 30, hauteur: 0 }, cri: { texte: "Oh" } };
  for (const plus of [{}, { museau: { taille: 6, saillie: 4, elevation: -10 } }, { oreilles: { forme: "rondes", taille: 6, longueur: 6, elevation: 40, ouverture: 1 }, queue: { forme: "fine", longueur: 30, epaisseur: 4 }, clair: null, motifs: null, ventre: null }]) {
    assert.equal(JSON.parse(B.ajouter(JSON.stringify(Object.assign({}, mini, plus)))).erreur, undefined);
    for (const cap of [0, 90, 200]) relire(B, B.figer("mini", "marche", 0.2, cap, 0, 0, 1));
  }
});
test("la fenêtre décrit des réglages qui existent", () => {
  const B = nouveau(); for (const s of ["mac", "linux"]) for (const r of JSON.parse(B.fenetre(s)).reglages) if (r.cle) assert.ok(B.regler(r.cle, r.valeur) || r.valeur === "", r.cle);
  for (const [id] of JSON.parse(B.fenetre("mac")).essais) { B.essayer(id); for (let i = 0; i < 300; i++) relire(B, B.apercu(0.016, 300, 260, 10, 10, i % 2 === 0)); }
});
