/* Partie commune des versions Mac et Linux : réglages, animaux ajoutés, rythme et aperçus.
   Le code propre à chaque système (src/mac, src/linux) transmet la souris et dessine les formes reçues.
   Les dessins viennent de site/js/moteur.js, le même moteur que le site. */
var B = (function () {
  "use strict";
  const { max, min, abs, floor, ceil, round, atan2, PI, exp } = Math, hex = s => parseInt(s.slice(1), 16);
  const L = 300, H = 254, GX = 150, GY = 198; // cadre et point au sol, en unités, comme sous Windows

  /* ---------- Réglages : même fichier texte que sous Windows ---------- */
  const DEFAUTS = {
    Animal: "chat-noir", PelageColor: "", YeuxColor: "", ContourColor: "#FFFFFF", Contour: 0, Taille: 0.8, Relief: true,
    Marche: true, Patte: true, Accroche: true, Attente: true, Boule: true, Etourdi: true, Ronron: true, Sommeil: true, Etirement: true, Voix: true
  };
  const BORNES = { Contour: [0, 6], Taille: [0.4, 2] };
  let R = Object.assign({}, DEFAUTS);
  function regler(cle, v) {
    if (!Object.prototype.hasOwnProperty.call(DEFAUTS, cle)) return false;
    const d = DEFAUTS[cle]; v = String(v);
    if (typeof d === "boolean") { if (!/^(true|false)$/i.test(v)) return false; R[cle] = /^true$/i.test(v); }
    else if (typeof d === "number") { const n = Number(v); if (v.trim() === "" || !isFinite(n)) return false; R[cle] = max(BORNES[cle][0], min(BORNES[cle][1], n)); }
    else if (cle.endsWith("Color")) { if (v === "" ? cle === "ContourColor" : !/^#[0-9A-Fa-f]{6}$/.test(v)) return false; R[cle] = v.toUpperCase(); }
    else R[cle] = v;
    appliquer(); return true;
  }
  function lire(texte) {
    R = Object.assign({}, DEFAUTS);
    for (const ligne of texte.split(/\r?\n/)) { const i = ligne.indexOf("="); if (i > 0) regler(ligne.slice(0, i), ligne.slice(i + 1)); }
    R.Animal = trouver(R.Animal).id; appliquer();
  }
  const reglages = () => Object.keys(DEFAUTS).map(c => c + "=" + (typeof R[c] === "boolean" ? (R[c] ? "True" : "False") : R[c])).join("\n") + "\n";

  /* ---------- Lecture des fichiers .animal : mêmes règles que src/Animal.cs ---------- */
  const refuser = m => { throw new Error(m); };
  const estObjet = v => v !== null && typeof v === "object" && !Array.isArray(v);
  const FR = n => String(n).replace(".", ",");
  function noeud(d, nom) {
    if (!estObjet(d)) refuser(`« ${nom} » est mal formé.`);
    const cle = c => `« ${nom ? nom + "." + c : c} »`, val = c => Object.prototype.hasOwnProperty.call(d, c) ? d[c] : null;
    const manque = c => refuser(`Il manque ${cle(c)}.`);
    const N = {
      texte(c, defaut) {
        const v = val(c); if (v === null && defaut !== undefined) return defaut;
        if (defaut === undefined && (v === null || (typeof v === "string" && !v.trim()))) manque(c);
        if (typeof v !== "string" || v.length > 80) refuser(`${cle(c)} doit être un texte de 80 caractères au maximum.`);
        return v;
      },
      choix(c, l) { const s = N.texte(c); if (!l.includes(s)) refuser(`${cle(c)} doit valoir : ${l.join(", ")}.`); return s; },
      nombre(c, a, b, defaut) {
        const v = val(c); if (v === null) { if (defaut !== undefined) return defaut; manque(c); }
        if (typeof v !== "number" || !(v >= a && v <= b)) refuser(`${cle(c)} doit être un nombre entre ${FR(a)} et ${FR(b)}.`);
        return v;
      },
      oui(c) { const v = val(c); if (v !== null && typeof v !== "boolean") refuser(`${cle(c)} doit valoir true ou false.`); return v; },
      couleur(c, obligatoire) {
        const v = val(c); if (v === null) { if (obligatoire) manque(c); return; }
        if (typeof v !== "string" || !/^#[0-9A-Fa-f]{6}$/.test(v)) refuser(`${cle(c)} doit être une couleur, par exemple #F2674A.`);
      },
      objet(c, facultatif) { const v = val(c); if (v === null) { if (facultatif) return null; manque(c); } return noeud(v, nom ? nom + "." + c : c); },
      liste(c, n) { const v = val(c); if (v === null) return []; if (!Array.isArray(v) || v.length > n) refuser(`${cle(c)} doit être une liste de ${n} éléments au maximum.`); return v; }
    };
    return N;
  }
  // Retire les champs vides : le moteur attend soit une valeur, soit rien
  const sansNull = v => Array.isArray(v) ? v.map(sansNull) : estObjet(v) ? Object.fromEntries(Object.entries(v).filter(e => e[1] !== null).map(([c, x]) => [c, sansNull(x)])) : v;
  function pistes(d, ou) {
    if (!estObjet(d)) refuser(`« ${ou} » est mal formé.`);
    const borne = (v, n) => { if (typeof v !== "number" || !(abs(v) <= 1000)) refuser(`« ${n} » contient une valeur trop grande.`); };
    for (const c in d) {
      const nom = ou + "." + c, v = d[c];
      if (!CC.bib.canaux.includes(c)) refuser(`« ${nom} » : ce canal n'existe pas.`);
      if (typeof v === "number") borne(v, nom);
      else if (estObjet(v)) { const o = noeud(v, nom); o.nombre("m", -1000, 1000, 0); o.nombre("a", -1000, 1000, 0); o.nombre("n", 0, 20, 1); o.nombre("p", -1, 1, 0); o.oui("positif"); }
      else if (Array.isArray(v) && v.length > 0 && v.length <= 40) {
        v.forEach((k, i) => {
          if (!Array.isArray(k) || k.length < 2 || typeof k[0] !== "number" || typeof k[1] !== "number") refuser(`« ${nom} » contient une image clé mal formée.`);
          borne(k[0], nom); borne(k[1], nom); if (i > 0 && k[0] < v[i - 1][0]) refuser(`« ${nom} » : les images clés doivent être dans l'ordre.`);
        });
      } else refuser(`« ${nom} » est mal formé.`);
    }
  }
  function analyser(texte) {
    let d; if (texte.length > 256 * 1024) refuser("Le fichier est trop gros pour un fichier d'animal (256 Ko au maximum).");
    try { d = JSON.parse(texte.replace(/^\uFEFF/, "")); } catch (e) { refuser("Le fichier est abîmé ou incomplet."); }
    if (!estObjet(d)) refuser("Ce n'est pas un fichier d'animal.");
    const o = noeud(d, "");
    if (!["nebulou/animal", "chat-curseur/animal"].includes(o.texte("format", ""))) // l'ancien nom du projet reste accepté
      refuser("Ce n'est pas un fichier d'animal Nébulou.");
    if (o.nombre("version", 1, 1000) > 1) refuser("Ce fichier vient d'une version plus récente de Nébulou.");
    if (!/^[a-z0-9][a-z0-9-]{0,39}$/.test(o.texte("id"))) refuser("« id » doit contenir de 1 à 40 lettres minuscules, chiffres ou tirets.");
    o.texte("nom"); o.choix("famille", ["chats", "chiens", "araignees", "petits", "sauvages"]); o.texte("auteur", "");
    const araignee = o.choix("espece", ["quadrupede", "araignee"]) === "araignee";
    const c = o.objet("couleurs"); c.couleur("pelage", true); c.couleur("yeux", true);
    for (const n of ["clair", "interieur", "motif", "nez", "tete", "pattes", "membres", "oreilles", "queue", "bout"]) c.couleur(n);
    const k = o.objet("corps");
    k.nombre("longueur", 10, 70); k.nombre("croupe", 5, 30); k.nombre("poitrail", 5, 30); k.nombre("pattes", 2, 30); k.nombre("epaisseur", 1.5, 12); k.nombre("ecart", 2, 20); k.nombre("chaussette", 0, 1, 0);
    if (araignee) { k.nombre("envergure", 15, 70); k.nombre("genou", 0, 40); }
    const t = o.objet("tete"); t.nombre("rayon", 8, 32); t.nombre("largeur", 0.8, 1.4, 1); t.nombre("avant", 0, 30); t.nombre("haut", 0, 40);
    const y = o.objet("yeux"); y.nombre("taille", 1, 14); y.nombre("ecart", 5, 70); y.nombre("hauteur", -40, 50); y.nombre("pupille", 0.2, 1, 1); y.nombre("fente", 0.2, 1, 1); y.oui("cercle"); y.oui("fondSombre");
    for (const a of y.liste("autres", 6)) {
      if (!Array.isArray(a) || a.length !== 3) refuser("« yeux.autres » doit contenir des listes de 3 nombres.");
      if (a.some(v => typeof v !== "number" || abs(v) > 180)) refuser("« yeux.autres » contient une valeur incorrecte.");
    }
    let n = o.objet("oreilles", true);
    if (n) { n.choix("forme", ["pointues", "rondes", "longues", "tombantes"]); n.nombre("taille", 2, 20); n.nombre("longueur", 1, 45); n.nombre("azimut", 30, 150, 90); n.nombre("elevation", 0, 85); n.nombre("ouverture", 0, 2); }
    n = o.objet("museau", true);
    if (n) { n.nombre("taille", 2, 18); n.nombre("saillie", 0, 20); n.nombre("elevation", -45, 20); n.nombre("largeur", 0.6, 2, 1.2); n.nombre("nez", 0, 8, 0); n.couleur("couleur"); }
    n = o.objet("queue", true);
    if (n && n.choix("forme", ["fine", "touffue", "courte", "boucle", "aucune"]) !== "aucune") { n.nombre("longueur", 1, 70); n.nombre("epaisseur", 1, 16); n.nombre("pointe", 0, 0.95, 0); n.nombre("bout", 0, 9, 0); n.oui("anneaux"); }
    o.nombre("ventre", 0, 90, 0); o.nombre("crochets", 0, 12, 0); o.oui("moustaches");
    o.liste("motifs", 12).forEach((v, i) => {
      const m = noeud(v, `motifs[${i}]`), tete = m.choix("zone", ["corps", "tete"]) === "tete", type = m.choix("type", ["rayures", "tache"]); m.couleur("couleur");
      if (type === "rayures") { m.nombre("epaisseur", 0.5, 10); if (!tete) { m.nombre("nombre", 1, 10); m.nombre("angle", 5, 170); } }
      else { m.nombre("rayon", 2, 85); m.nombre("azimut", -180, 180, 0); if (tete) m.nombre("elevation", -90, 90, 0); else m.nombre("u", 0, 1); }
    });
    if (o.objet("cri").texte("texte").length > 14) refuser("« cri.texte » doit faire 14 caractères au maximum.");
    if (o.objet("animations", true)) for (const id in d.animations) {
      if (!Object.prototype.hasOwnProperty.call(CC.bib.parId, id)) refuser(`« animations » : l'animation « ${id} » n'existe pas.`);
      pistes(d.animations[id], "animations." + id);
    }
    return sansNull(d);
  }

  /* ---------- Animaux ---------- */
  const integres = CC.animaux.map(a => a.id);
  let tous = CC.animaux.slice();
  const trouver = id => tous.find(a => a.id === id) || tous[0];
  // Renvoie l'id et le nom de l'animal, ou l'explication du refus
  function ajouter(texte) {
    try {
      const a = analyser(texte);
      if (integres.includes(a.id)) refuser(`« ${trouver(a.id).nom} » est déjà inclus. Pour en faire une variante, changez son « id » dans le fichier.`);
      a.ajoute = true; const i = tous.findIndex(x => x.id === a.id); if (i < 0) tous.push(a); else tous[i] = a;
      if (R.Animal === a.id) appliquer();
      return JSON.stringify({ id: a.id, nom: a.nom });
    } catch (e) { return JSON.stringify({ erreur: e.message }); }
  }
  function retirer(id) {
    if (integres.includes(id)) return false;
    tous = tous.filter(a => a.id !== id); if (R.Animal === id) choisir(tous[0].id); return true;
  }
  function choisir(id) {
    if (id !== R.Animal) { R.Animal = trouver(id).id; R.PelageColor = R.YeuxColor = ""; }
    appliquer();
  }

  /* ---------- Formes, aplaties en une suite de nombres pour le code natif ----------
     1 ellipse  : a, couleur, haut, y0, y1, x, y, rx, ry, angle      (haut = couleur du haut du dégradé, -1 sans dégradé)
     2 capsule  : a, couleur, haut, y0, y1, x1, y1, r1, x2, y2, r2
     3 trait    : a, couleur, épaisseur, fermé, n, puis n points
     4 polygone : a, couleur, haut, y0, y1, n, puis n points
     5 texte    : a, couleur, x, y, taille                           (le texte est donné par B.texte()) */
  const S = new Float64Array(65536); let n = 0, texteBulle = "";
  function ecrire(...v) { if (n + v.length < S.length) for (const x of v) S[n++] = x; }
  function forme(f, g, couleur, relief) {
    const a = max(0, min(1, f.a === undefined ? 1 : f.a)), c = couleur === undefined ? f.c : couleur;
    const t = d => { const v = (c >> d) & 255; return floor(v + (255 - v) * 0.1 + 0.5) << d; }, haut = f.relief && relief && !g ? t(16) | t(8) | t(0) : -1;
    if (f.k === "trait" || f.k === "poly") {
      if (n + f.pts.length * 2 + 8 > S.length) return;
      if (f.k === "trait") ecrire(3, a, c, f.w, f.ferme ? 1 : 0, f.pts.length); else ecrire(4, a, c, haut, f.h ? f.h[0] : 0, f.h ? f.h[1] : 0, f.pts.length);
      for (const p of f.pts) { S[n++] = p[0]; S[n++] = p[1]; }
    } else if (f.k === "texte") { texteBulle = f.s; ecrire(5, a, c, f.x, f.y, f.taille); }
    else {
      const ell = f.k === "ell";
      const y0 = f.h ? f.h[0] : ell ? f.y - f.ry : min(f.y1 - f.r1, f.y2 - f.r2), y1 = f.h ? f.h[1] : ell ? f.y + f.ry : max(f.y1 + f.r1, f.y2 + f.r2);
      if (ell) ecrire(1, a, c, haut, y0, y1, f.x, f.y, f.rx + g, f.ry + g, f.ang);
      else ecrire(2, a, c, haut, y0, y1, f.x1, f.y1, f.r1 + g, f.x2, f.y2, f.r2 + g);
    }
  }
  // En-tête de quatre nombres : décalage x et y, échelle, nombre de valeurs. Puis les formes.
  function aplatir(image, dx, dy, s) {
    n = 4;
    if (image.ombre) forme(image.ombre, 0, undefined, false);
    if (R.Contour > 0) for (const f of image.formes) if (f.ext) forme(Object.assign({}, f, { a: 1 }), R.Contour, hex(R.ContourColor), false);
    for (const f of image.formes) forme(f, 0, undefined, R.Relief);
    for (const f of image.effets) forme(f, 0, undefined, false);
    S[0] = dx; S[1] = dy; S[2] = s; S[3] = n; return n;
  }
  const perso = () => ({ pelage: R.PelageColor, yeux: R.YeuxColor });

  /* ---------- L'animal du bureau ---------- */
  const jeu = new CC.Comportement(tous[0]); let avant = -1, changement = true, volume = 0.5;
  const etat = new Float64Array(8); // x, y, largeur et hauteur de la fenêtre, délai avant la prochaine image au repos
  function appliquer() {
    const a = trouver(R.Animal); if (jeu.animal !== a) jeu.animal = a; if (scene.animal !== a) scene.animal = a;
    for (const c of ["Marche", "Patte", "Accroche", "Attente", "Boule", "Etourdi", "Ronron", "Sommeil", "Etirement", "Voix"]) jeu.options[c[0].toLowerCase() + c.slice(1)] = R[c];
    changement = true;
  }
  /* t en secondes ; boutons : 1 gauche enfoncé, 2 clic gauche, 4 clic droit, 8 clic du milieu, 16 attente, 32 touche de volume.
     Les coordonnées ont leur origine en haut à gauche ; pixels = pixels réels pour une unité de coordonnée. */
  function pas(t, x, y, boutons, molette, son, gauche, haut, droite, bas, echelle, pixels) {
    const dt = avant < 0 ? 0.016 : max(0.001, min(0.05, t - avant)), s = R.Taille * echelle; avant = t; changement = false; if (son >= 0) volume = son;
    jeu.pas(dt, { x, y, bas: !!(boutons & 1), clicG: !!(boutons & 2), clicD: !!(boutons & 4), clicM: !!(boutons & 8), attente: !!(boutons & 16), volume: !!(boutons & 32), molette, gauche, haut, droite, basEcran: bas }, s);
    // Fenêtre posée sur un pixel entier ; la fraction restante est dessinée, ce qui évite les à-coups
    const ox = jeu.x - GX * s, oy = jeu.y - GY * s, fx = floor(ox * pixels) / pixels, fy = floor(oy * pixels) / pixels, id = jeu.acteur.id;
    etat[0] = fx; etat[1] = fy; etat[2] = ceil(L * s) + 2; etat[3] = ceil(H * s) + 2;
    etat[4] = jeu.acteur.dessus ? 0.013 : id === "dort" ? 0.066 : id === "couche" || (id === "assis" && jeu.repos > 0.6) ? 0.032 : 0.013;
    return aplatir(jeu.image({ perso: perso(), volume }), GX * s + ox - fx, GY * s + oy - fy, s);
  }
  const doitDessiner = () => changement;

  /* ---------- Aperçus de la fenêtre ---------- */
  const scene = new CC.Acteur(tous[0]); let regard = 0; scene.avancer(0.3);
  function apercu(dt, l, h, sx, sy, dedans) {
    if (scene.finie) scene.jouer("assis");
    const e = min(l, h) / 185, x = l / 2, y = h * 0.86, v = [(sx - x) / e, (sy - y) / e];
    const ec = dedans ? ((atan2(v[1] + 60, v[0]) * 180 / PI - scene.cap) % 360 + 540) % 360 - 180 : 0;
    const but = dedans && scene.id === "assis" ? max(-30, min(30, ec * 0.3)) : 0; regard += (but - regard) * (1 - exp(-8 * dt));
    scene.avancer(min(dt, 0.1));
    if (essai > 0 && (essai -= dt) <= 0) { scene.jouer("assis"); scene.cesser(); }
    return aplatir(CC.construire(scene.animal, scene.pose, scene.cap, { temps: scene.temps, visee: dedans ? v : undefined, regardLacet: regard, perso: perso() }), x, y, e);
  }
  let essai = 0;
  function essayer(id) {
    const a = CC.bib.parId[id]; if (!a) return;
    if (a.geste !== undefined && ["patte-gauche", "patte-droite", "deux-pattes", "miaule", "attente"].includes(id)) { scene.jouer("assis"); scene.reagir(id); essai = id === "attente" ? 2 : 0; }
    else { scene.jouer(id, true); essai = a.boucle ? 2.5 : 0; }
  }
  function vignette(id, l, h) {
    const a = new CC.Acteur(trouver(id)); a.avancer(0.3); const e = min(l, h) / 128, p = a.animal.id === R.Animal ? perso() : undefined;
    return aplatir(CC.construire(a.animal, a.pose, 45, { temps: 0.3, perso: p }), l / 2, h * 0.9, e);
  }
  // Une image choisie, pour les tests et la planche de contrôle
  function figer(id, anim, t, cap, x, y, e) {
    const a = new CC.Acteur(trouver(id)); a.jouer(anim, true); a.depart = null; a.capCible = a.cap = cap; a.avancer(t);
    return aplatir(CC.construire(a.animal, a.pose, cap, { temps: a.temps }), x, y, e);
  }

  /* ---------- Contenu de la fenêtre, le même sur Mac et Linux ---------- */
  function fenetre(systeme) {
    const bascule = (cle, texte) => ({ type: "bascule", cle, texte, valeur: R[cle] });
    const couleur = (cle, texte, naturel, palette) => ({ type: "couleur", cle, texte, naturel, palette, valeur: R[cle] });
    const curseur = (cle, texte) => ({ type: "curseur", cle, texte, min: BORNES[cle][0], max: BORNES[cle][1], valeur: R[cle] });
    const a = trouver(R.Animal);
    return JSON.stringify({
      animal: a.id, nom: a.nom, ajoute: !!a.ajoute, animaux: tous.map(x => ({ id: x.id, nom: x.nom })),
      essais: [["patte-droite", "Clic"], ["accroche", "Glisser"], ["boule", "Molette"], ["ronron", "Caresse"], ["etourdi", "Secousse"], ["dort", "Sieste"]],
      reglages: [
        { type: "titre", texte: "Apparence" },
        couleur("PelageColor", "Pelage", true, ["#2A2A33", "#8D97A8", "#F4EFE6", "#EE9A48", "#80522F", "#7A8FC4"]),
        couleur("YeuxColor", "Yeux", true, ["#F2B632", "#8CC751", "#64B4E6", "#F08A5D", "#FFFFFF", "#17171B"]),
        curseur("Taille", "Taille"), curseur("Contour", "Épaisseur du contour"),
        couleur("ContourColor", "Couleur du contour", false, ["#FFFFFF", "#17171B", "#F2B632", "#F2A3AB", "#64B4E6", "#F2674A"]),
        bascule("Relief", "Relief"),
        { type: "titre", texte: "Réactions" },
        bascule("Marche", "Marcher et courir"), bascule("Patte", "Coup de patte au clic"), bascule("Accroche", "S'agripper quand on fait glisser"),
        ...(systeme === "linux" ? [bascule("Attente", "Montrer que l'ordinateur charge")] : []),
        bascule("Boule", "Rouler avec la molette"), bascule("Etourdi", "Étourdi si on secoue fort"), bascule("Ronron", "Ronronner si on secoue doucement"),
        bascule("Sommeil", "Faire la sieste"), bascule("Etirement", "S'étirer au réveil"), bascule("Voix", "Répondre aux touches de volume"),
        { type: "titre", texte: "Général" },
        { type: "demarrage", texte: systeme === "mac" ? "Lancer à l'ouverture de session" : "Lancer au démarrage de l'ordinateur" },
        { type: "note", texte: systeme === "mac" ? "Ctrl + Option + C met l'animal en pause ou le ramène." : "Ctrl + Alt + C met l'animal en pause ou le ramène." },
        { type: "note", texte: systeme === "mac" ? "Fermer cette fenêtre laisse l'animal sur le bureau. Pour la rouvrir, utilisez l'icône de la barre des menus." : "Fermer cette fenêtre laisse l'animal sur le bureau. Pour la rouvrir, relancez Nébulou." }
      ]
    });
  }
  // Texte affiché à côté d'un curseur
  const mesure = (cle, v) => cle === "Contour" ? (v < 0.05 ? "Aucun" : FR(round(v * 10) / 10)) : round(v * 100) + " %";

  return {
    S, etat, texte: () => texteBulle, lire, reglages, regler, ajouter, retirer, choisir, pas, doitDessiner, apercu, essayer, vignette, figer, fenetre, mesure,
    tous: () => tous, valeurs: () => R, analyser, jeu
  };
})();
