/* Moteur de Nébulou, version navigateur.
   Même calcul que src/Rig.cs, src/Animation.cs et src/Engine.cs : tests/parite.mjs compare les deux.
   Repère de l'animal : f vers l'avant, l vers sa gauche, z vers le haut, en unités (environ 100 de haut).
   Cap : 0 = droite de l'écran, 90 = face à nous, 180 = gauche, 270 = de dos. */
(function (racine) {
  "use strict";
  const RAD = Math.PI / 180, PLONGEE = 18 * RAD, CP = Math.cos(PLONGEE), SP = Math.sin(PLONGEE);
  const { sin, cos, sqrt, abs, max, min, PI, atan2, exp, round, floor } = Math;
  const borne = (v, a, b) => max(a, min(b, v));
  const lerp = (a, b, t) => a + (b - a) * t;
  const doux = t => t * t * (3 - 2 * t);
  const hex = s => parseInt(s.slice(1), 16);
  function mel(a, b, t) {
    const c = d => floor(((a >> d) & 255) + (((b >> d) & 255) - ((a >> d) & 255)) * t + 0.5);
    return (c(16) << 16) | (c(8) << 8) | c(0);
  }
  const lum = c => ((c >> 16) & 255) * 0.3 + ((c >> 8) & 255) * 0.59 + (c & 255) * 0.11;

  /* ---------- Animations ---------- */
  const bib = { defauts: {}, canaux: [], liste: [], parId: {} };
  const TOURNANTS = ["flip", "tour", "balance", "cote"];

  function chargerAnimations(d) {
    bib.defauts = d.defauts; bib.canaux = Object.keys(d.defauts); bib.liste = d.animations; bib.parId = {};
    for (const a of d.animations) bib.parId[a.id] = a;
  }

  function valeur(def, t) {
    if (typeof def === "number") return def;
    if (!Array.isArray(def)) {
      let s = sin(2 * PI * ((def.n || 1) * t + (def.p || 0)));
      if (def.positif) s = max(0, s);
      return (def.m || 0) + (def.a || 0) * s;
    }
    if (t <= def[0][0]) return def[0][1];
    for (let i = 1; i < def.length; i++) {
      const a = def[i - 1], b = def[i];
      if (t <= b[0]) {
        const u = (t - a[0]) / max(1e-6, b[0] - a[0]);
        return lerp(a[1], b[1], b[2] === "lineaire" ? u : doux(u));
      }
    }
    return def[def.length - 1][1];
  }

  // Écrit les canaux d'une animation dans la pose p. seuls = ne touche qu'aux canaux qu'elle définit.
  function echantillonner(id, t, animal, p, seuls) {
    const a = bib.parId[id];
    if (!seuls) {
      if (a.base) echantillonner(a.base, t, animal, p, false);
      else for (const c of bib.canaux) p[c] = bib.defauts[c];
    }
    for (const c in a.canaux) p[c] = valeur(a.canaux[c], t);
    const plus = animal && animal.animations && animal.animations[id];
    if (plus) for (const c in plus) p[c] = valeur(plus[c], t);
    return p;
  }

  /* L'acteur joue une animation à la fois, plus une réaction par-dessus (coup de patte, voix, attente).
     Chaque changement part de la pose affichée : il n'y a donc jamais de saut. */
  class Acteur {
    constructor(animal) {
      this.animal = animal; this.id = "assis"; this.t = 0; this.temps = 0; this.cap = 45; this.capCible = 45;
      this.pose = echantillonner("assis", 0, animal, {}, false);
      this.depart = null; this.fondu = 0; this.fonduDuree = 0.2;
      this.dessus = null; this.dessusT = 0; this.dessusPoids = 0; this.dessusFin = false;
      this.rouleau = 0; this.balance = 0; this.vitesse = 1; this.elan = 0; this.pointe = 0;
    }
    get duree() { return bib.parId[this.id].duree; }
    get finie() { return !bib.parId[this.id].boucle && this.t >= this.duree; }
    jouer(id, recommencer) {
      if (id === this.id && !recommencer) return;
      this.depart = Object.assign({}, this.pose); this.ecarts = [0, 0, 0, 0];
      // Sortir d'une rotation demande un fondu plus long, sinon le corps se déroule trop vite
      const tournait = this.id === "boule" || this.id === "etourdi" || this.id === "ronron";
      this.id = id; this.t = 0; this.fondu = 0; this.fonduDuree = max(bib.parId[id].fondu, tournait ? 0.34 : 0); this.rouleau = 0;
    }
    reagir(id) {
      // Deux réactions coup sur coup : la seconde part de la pose affichée
      if (this.dessus) { this.depart = Object.assign({}, this.pose); this.ecarts = [0, 0, 0, 0]; this.fondu = 0; this.fonduDuree = 0.1; }
      this.dessus = id; this.dessusT = 0; this.dessusFin = false;
    }
    cesser() { this.dessusFin = true; }
    avancer(dt) {
      this.temps += dt;
      const a = bib.parId[this.id];
      this.t += dt * this.vitesse;
      const u = a.boucle ? (this.t / a.duree) % 1 : min(1, this.t / a.duree);
      const p = this.pose;
      echantillonner(this.id, u, this.animal, p, false);
      if (this.id === "boule" && this.pilote) p.flip = this.rouleau;
      if (this.id === "accroche" && this.pilote) p.balance = this.balance;
      if (this.dessus) {
        const d = bib.parId[this.dessus];
        this.dessusT += dt;
        if (!d.boucle && this.dessusT >= d.duree) this.dessusFin = true;
        this.dessusPoids = borne(this.dessusPoids + (this.dessusFin ? -dt : dt) / d.fondu, 0, 1);
        const v = d.boucle ? (this.dessusT / d.duree) % 1 : min(1, this.dessusT / d.duree);
        const q = echantillonner(this.dessus, v, this.animal, {}, true);
        for (const c in q) p[c] = lerp(p[c], q[c], this.dessusPoids);
        if (this.dessusFin && this.dessusPoids <= 0) this.dessus = null;
      }
      // Dans un virage, la tête part en premier et la queue traîne derrière
      p.queueBat -= this.elan; p.queueBout -= this.elan * 1.3; p.lacet += this.elan * 0.3;
      // La pointe des oreilles suit la tête avec un léger retard
      const penchee = p.oreilles + p.tangage;
      this.pointe += (penchee - this.pointe) * (1 - exp(-11 * dt)); p.oreilleBout += borne((this.pointe - penchee) * 0.9, -28, 28);
      if (this.depart) {
        this.fondu += dt;
        const k = this.fondu / this.fonduDuree;
        if (k >= 1) this.depart = null;
        else {
          const e = doux(k);
          for (const c of bib.canaux) {
            let d = this.depart[c] - p[c];
            const i = TOURNANTS.indexOf(c);
            if (i >= 0) { d -= 360 * round((d - this.ecarts[i]) / 360); this.ecarts[i] = d; } // suit le même tour d'une image à l'autre
            p[c] += d * (1 - e);
          }
        }
      }
      if (this.temps % 4.1 < 0.14) p.yeux *= abs(this.temps % 4.1 / 0.07 - 1);
      // Le corps tourne toujours par le plus court chemin
      const ecart = ((this.capCible - this.cap) % 360 + 540) % 360 - 180;
      const virage = ecart * (1 - exp(-13 * dt));
      this.cap = ((this.cap + virage) % 360 + 360) % 360;
      this.elan += (borne(virage / max(dt, 1e-4) * 0.06, -45, 45) - this.elan) * (1 - exp(-9 * dt));
    }
  }

  /* ---------- Squelette et dessin ---------- */
  const VIDE = {};
  function couleurs(A, perso) {
    const c = A.couleurs, r = {};
    const pelage = perso && perso.pelage ? perso.pelage : c.pelage;
    const memes = perso && perso.pelage; // une couleur choisie remplace tout ce qui suit le pelage
    r.pelage = hex(pelage);
    r.tete = hex(memes || !c.tete ? pelage : c.tete);
    if (!c.tete || memes) r.tete = mel(r.tete, 0xffffff, lum(r.tete) < 70 ? 0.1 : 0.08);
    r.clair = hex(c.clair || "#FFF3E6");
    r.pattes = c.pattes ? hex(c.pattes) : r.pelage;
    r.membres = c.membres ? hex(c.membres) : r.pelage;
    r.oreilles = c.oreilles ? hex(c.oreilles) : r.tete;
    r.interieur = hex(c.interieur || "#F2A3AB");
    r.queue = c.queue ? hex(c.queue) : r.pelage;
    r.bout = c.bout ? hex(c.bout) : r.queue;
    r.motif = hex(c.motif || "#3A2A22");
    r.nez = hex(c.nez || "#2A2226");
    r.yeux = hex(perso && perso.yeux ? perso.yeux : c.yeux);
    r.trait = lum(r.tete) < 80 ? 0xd9d9e2 : 0x3b2f2e;
    return r;
  }

  /* ---------- Passages progressifs devant / derrière ----------
     Une partie qui passe devant une autre se découvre peu à peu, de son bout vers son attache : rien ne saute. */
  function etendue(formes, nx, ny, ext) { // place occupée le long d'une direction
    let a = 1e9, b = -1e9;
    for (const f of formes) {
      if (ext && !f.ext) continue;
      if (f.k === "ell") { const c = nx * cos(f.ang) + ny * sin(f.ang), q = ny * cos(f.ang) - nx * sin(f.ang), m = f.x * nx + f.y * ny, e = sqrt(f.rx * f.rx * c * c + f.ry * f.ry * q * q); a = min(a, m - e); b = max(b, m + e); }
      else if (f.k === "cap") { const u = f.x1 * nx + f.y1 * ny, v = f.x2 * nx + f.y2 * ny; a = min(a, u - f.r1, v - f.r2); b = max(b, u + f.r1, v + f.r2); }
      else for (const p of f.pts) { const u = p[0] * nx + p[1] * ny; a = min(a, u); b = max(b, u); }
    }
    return [a, b];
  }
  function polygone(f) {
    const p = [];
    if (f.k === "ell") { const c = cos(f.ang), s = sin(f.ang); for (let i = 0; i < 40; i++) { const t = i * PI / 20, x = f.rx * cos(t), y = f.ry * sin(t); p.push([f.x + x * c - y * s, f.y + x * s + y * c]); } return p; }
    const dx = f.x2 - f.x1, dy = f.y2 - f.y1, d = sqrt(dx * dx + dy * dy);
    if (d <= abs(f.r1 - f.r2) + 0.01) { const g = f.r1 > f.r2, x = g ? f.x1 : f.x2, y = g ? f.y1 : f.y2, q = g ? f.r1 : f.r2; for (let i = 0; i < 40; i++) p.push([x + q * cos(i * PI / 20), y + q * sin(i * PI / 20)]); return p; }
    const a = atan2(dy, dx), b = Math.acos((f.r1 - f.r2) / d);
    for (let i = 0; i <= 20; i++) { const t = a + b + (2 * PI - 2 * b) * i / 20; p.push([f.x1 + f.r1 * cos(t), f.y1 + f.r1 * sin(t)]); }
    for (let i = 0; i <= 20; i++) { const t = a - b + 2 * b * i / 20; p.push([f.x2 + f.r2 * cos(t), f.y2 + f.r2 * sin(t)]); }
    return p;
  }
  function couper(sortie, f, nx, ny, c) { // garde le côté où x * nx + y * ny > c
    const e = etendue([f], nx, ny, false);
    c += 1e-6; // un point pile sur la coupe est du côté caché, quel que soit l'arrondi
    if (e[1] <= c) return;
    if (e[0] >= c - 2e-6) { sortie.push(Object.assign({}, f, { ext: false })); return; }
    const ligne = f.k === "trait", p = ligne || f.k === "poly" ? f.pts : polygone(f), m = p.length; let q = [];
    const finir = () => { if (q.length > 1) sortie.push({ k: "trait", pts: q, w: f.w, c: f.c, a: f.a }); q = []; };
    for (let i = 0; i < m; i++) {
      const a = p[i], u = a[0] * nx + a[1] * ny - c;
      if (u > 0) q.push(a);
      if (ligne && i === m - 1) break;
      const b = p[(i + 1) % m], v = b[0] * nx + b[1] * ny - c;
      if (u > 0 !== v > 0) { const t = u / (u - v); q.push([a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]); if (ligne && u > 0) finir(); }
    }
    if (ligne) { finir(); return; }
    const loin = (a, b) => abs(a[0] - b[0]) + abs(a[1] - b[1]) > 0.2; // deux points presque confondus feraient déraper le tracé
    const v = []; for (const p of q) if (!v.length || loin(p, v[v.length - 1])) v.push(p);
    while (v.length > 1 && !loin(v[0], v[v.length - 1])) v.pop();
    q = v;
    if (q.length > 2) sortie.push({ k: "poly", pts: q, c: f.c, a: f.a, ext: false, relief: f.relief, h: f.h || (f.k === "ell" ? [f.y - f.ry, f.y + f.ry] : [min(f.y1 - f.r1, f.y2 - f.r2), max(f.y1 + f.r1, f.y2 + f.r2)]) });
  }
  // Droite qui découvre une partie devant un obstacle. k : 0 cachée, 1 entièrement devant
  function droite(formes, x, y, k, obstacle) {
    const n = sqrt(x * x + y * y);
    if (k <= 0 || n < 1e-6) return null;
    const nx = x / n, ny = y / n, a = etendue(formes, nx, ny, false), b = etendue(obstacle, nx, ny, true), h = min(a[1], b[1]), p = etendue(obstacle, -ny, nx, true);
    return h > b[0] ? { nx, ny, c: lerp(h + 4, b[0], k), b: b[1], p0: p[0], p1: p[1] } : null;
  }
  function trancher(formes, d, u) { // u : rang de la forme, de 0 (dessous) à 2 (dessus). Chacune dépasse un peu celle qu'elle recouvre : pas de fine ligne à la coupe
    const e = u * 2, tour = (l, x, y, c) => { const b = []; for (const f of l) couper(b, f, x, y, c); return b; };
    const a = tour(formes, d.nx, d.ny, d.c - e); // puis seulement à hauteur de l'obstacle
    return tour(tour(tour(a, -d.nx, -d.ny, -d.b - e), -d.ny, d.nx, d.p0 - e), d.ny, -d.nx, -d.p1 - e);
  }
  function decouvrir(sortie, formes, x, y, k, obstacle) {
    const d = droite(formes, x, y, k, obstacle);
    if (d) formes.forEach((f, i) => { for (const q of trancher([f], d, (i + 1) / formes.length)) sortie.push(q); });
  }
  // Bande peinte sur une surface ronde, entre deux bords : elle s'affine avec la perspective et s'arrête là où la surface tourne
  function ruban(g, bords, c) { // bords : [x1, y1, x2, y2, visible si > 0]
    let a = [], b = [];
    const finir = () => { if (a.length > 1) g.push({ k: "poly", pts: a.concat(b.reverse()), c, a: 1 }); a = []; b = []; };
    for (let i = 0; i < bords.length; i++) {
      const p = bords[i], u = p[4];
      if (i > 0) {
        const q = bords[i - 1], v = q[4];
        if (u > 0 !== v > 0) { const t = v / (v - u); a.push([lerp(q[0], p[0], t), lerp(q[1], p[1], t)]); b.push([lerp(q[2], p[2], t), lerp(q[3], p[3], t)]); if (v > 0) finir(); }
      }
      if (u > 0) { a.push([p[0], p[1]]); b.push([p[2], p[3]]); }
    }
    finir();
  }

  /* Construit la liste des formes d'une image. Formes :
     cap (capsule entre deux cercles), ell (ellipse), trait (ligne), poly, texte. ext = reçoit le contour. */
  function construire(A, P, cap, o) {
    o = o || VIDE;
    const K = couleurs(A, o.perso), C = A.corps, T = A.tete, araignee = A.espece === "araignee";
    const R = C.croupe, Q = C.poitrail, L = C.longueur, H = C.pattes, ep = C.epaisseur, ec = C.ecart;
    const as = P.assis, co = P.couche, bo = P.boule, pe = P.pendu, de = max(0, 1 - as - co - bo - pe);
    const Rb = (R + Q) * 0.5 * (araignee ? 1.25 : 1.4);
    const mix = (d, a, c, b, p) => d * de + a * as + c * co + b * bo + p * pe;

    // Torse : deux sphères, croupe et poitrail
    const La = min(L, 38); // assis, un animal long se tasse
    let ruF, ruZ, chF, chZ;
    if (araignee) {
      ruF = mix(-L * 0.5, -L * 0.5, -L * 0.5, -3, -3); chF = mix(L * 0.25, L * 0.25, L * 0.25, 3, 2);
      ruZ = mix(H + R * 0.7, H * 0.62 + R * 0.7, R * 0.92, Rb, H + R * 0.8); chZ = mix(H + Q, H * 0.62 + Q, Q + 1, Rb, H + R + L * 0.75);
    } else {
      ruF = mix(-L / 2, -La * 0.3, -L * 0.45, -3, -3); chF = mix(L / 2, La * 0.12, L * 0.45, 3, 2);
      ruZ = mix(H + R * 0.92, R * 0.95, R * 0.92, Rb, H + R + 2); chZ = mix(H + Q * 0.98, R * 0.95 + La * 0.54, Q * 0.92, Rb, H + R + L * 0.95);
    }
    const haut = P.haut, av = P.avant;
    // Le dos s'étire ou se ramasse, en gardant à peu près son volume ; hanches et épaules se balancent
    const et = P.etire * L * 0.5, vol = 1 - P.etire * 0.22, ha = P.hanche, epl = P.epaule;
    ruF -= et; chF += et;
    ruF += av; chF += av; ruZ += haut + P.croupeZ * H; chZ += haut + P.poitrailZ * H;
    const gonfle = 1 + P.souffle * 0.018;
    const rR = lerp(R * (araignee ? 1 : 1 + 0.12 * as), Rb, bo) * gonfle * vol, rQ = lerp(Q, Rb, bo) * gonfle * vol;

    // Tête
    const tr = T.rayon;
    const hF = mix(chF - av + T.avant, chF - av + T.avant * 0.55, chF - av + T.avant * 0.9, Rb * 0.42, chF - av + T.avant * 0.4) + av + P.teteF;
    const hZ = mix(chZ - haut + T.haut, chZ - haut + T.haut * 1.08, max(tr * 0.95, chZ - haut + T.haut * 0.5), Rb * 1.02, chZ - haut + T.haut * 0.75) + haut + P.teteZ;
    const griffeZ = lerp(chZ + T.haut * 0.75, H + R + L * 0.95 + T.haut * 0.75, pe) + tr + 15;

    // Rotation commune du corps autour de son centre
    // Il tombe toujours les pattes vers nous, qu'il regarde à gauche ou à droite
    const flip = P.flip * RAD, cote = P.cote * RAD * (cos(cap * RAD) < -1e-6 ? -1 : 1), yaw = (cap + P.tour) * RAD, bal = P.balance * RAD;
    const cF = (ruF + chF) / 2, cZ = (ruZ + chZ) / 2, rm = max(R, Q);
    const penche = min(1, 1 - cos(cote)), pZ = cZ + (haut + rm * 0.95 - cZ) * penche;
    const cf = cos(flip), sf = sin(flip), cc = cos(cote), sc = sin(cote), cy = cos(yaw), sy = sin(yaw);
    const cb = cos(bal), sb = sin(bal), eX = 1 + P.ecrase * 0.5, eY = 1 - P.ecrase;
    // Pivot du balancement : le point où l'animal s'accroche
    const pvX = 0, pvY = -griffeZ * CP;
    // Direction locale -> écran (x, y vers le bas) et profondeur (positive = vers nous)
    function dir(f, l, z) {
      const f1 = f * cf - z * sf, z1 = f * sf + z * cf;
      const l2 = l * cc - z1 * sc, z2 = l * sc + z1 * cc;
      const x = f1 * cy + l2 * sy, d = f1 * sy - l2 * cy, y = -z2 * CP + d * SP;
      return [x * cb - y * sb, x * sb + y * cb, d * CP + z2 * SP];
    }
    const c0x = cF * cy, c0d = cF * sy, c0y = -pZ * CP + c0d * SP, c0p = c0d * CP + pZ * SP;
    const bX = pvX + (c0x - pvX) * cb - (c0y - pvY) * sb, bY = pvY + (c0x - pvX) * sb + (c0y - pvY) * cb;
    function pt(f, l, z) {
      const d = dir(f - cF, l, z - cZ);
      return [(bX + d[0]) * eX, (bY + d[1]) * eY, c0p + d[2]];
    }

    const groupes = [];
    const groupe = (prof, bloc, x, y) => { const g = { prof, n: groupes.length, f: [], bloc, x, y }; groupes.push(g); return g.f; }; // bloc : 1 cou, 2 torse, 3 tête, 0 patte, -1 queue ; x, y : du corps vers le bout
    const capsule = (g, a, ra, b, rb, c, ext, relief) => g.push({ k: "cap", x1: a[0], y1: a[1], r1: ra, x2: b[0], y2: b[1], r2: rb, c, a: 1, ext, relief });
    const ellipse = (g, x, y, rx, ry, ang, c, ext, relief) => g.push({ k: "ell", x, y, rx, ry, ang, c, a: 1, ext, relief });
    const trait = (g, pts, w, c, a) => g.push({ k: "trait", pts, w, c, a: a === undefined ? 1 : a });
    // Pastille posée sur une sphère : se raccourcit en tournant, disparaît au bord
    function pastille(g, x, y, r, d, angle, c, alpha) {
      if (d[2] < 0) return;
      const ca = cos(angle), sa = sin(angle);
      ellipse(g, x + r * ca * d[0], y + r * ca * d[1], max(0.01, r * sa * d[2]), r * sa, atan2(d[1], d[0]), c, false, false);
      if (alpha !== undefined) g[g.length - 1].a = alpha;
    }

    // Torse
    const ru = pt(ruF, ha, ruZ), ch = pt(chF, epl, chZ), hd = pt(hF, epl * 0.6, hZ), reperes = [ru, ch, hd]; // reperes : pour les tests
    const torse = groupe((ru[2] + ch[2]) / 2, 2, 0, 0);
    {
      let aF = chF - ruF, aZ = chZ - ruZ; const n = max(1e-6, sqrt(aF * aF + aZ * aZ)); aF /= n; aZ /= n;
      // Cou : une articulation entre les épaules et la tête. Dessiné derrière elles, il comble seulement le creux.
      if (!araignee) {
        const rn = min(Q, tr) * 0.76, base = pt(chF - Q * 0.1, epl, chZ + Q * 0.2), mi = pt(lerp(chF, hF, 0.42) - 1.5, epl * 0.8, lerp(chZ, hZ, 0.5));
        const cou = groupe(min(ru[2] + ch[2], 2 * hd[2]) / 2 - 1, 1, 0, 0);
        capsule(cou, base, rQ * 0.86, mi, rn, K.pelage, true, false); capsule(cou, mi, rn, hd, rn, K.pelage, true, false);
      }
      // Colonne en plusieurs vertèbres : dos > 0 l'arrondit, dos < 0 la creuse
      const dos = araignee ? 0 : P.dos * min(1.2, L / 34), plie = u => 4 * u * (1 - u) * dos, nv = araignee ? 1 : 6, v = [ru];
      for (let i = 1; i < nv; i++) { const u = i / nv, b = plie(u); v.push(pt(lerp(ruF, chF, u) - aZ * b, lerp(ha, epl, u), lerp(ruZ, chZ, u) + aF * b)); }
      v.push(ch);
      let h0 = 1e9, h1 = -1e9; // un seul dégradé pour tout le dos
      for (let i = 0; i <= nv; i++) { const r = lerp(rR, rQ, i / nv); h0 = min(h0, v[i][1] - r); h1 = max(h1, v[i][1] + r); }
      for (let i = 0; i < nv; i++) { capsule(torse, v[i], lerp(rR, rQ, i / nv), v[i + 1], lerp(rR, rQ, (i + 1) / nv), K.pelage, true, true); torse[torse.length - 1].h = [h0, h1]; }
      const cache = q => { // distance entre un point et la vertèbre qui le cache le plus, vue depuis l'écran
        let m = 1e9;
        for (let i = 0; i <= nv; i++) { const x = q[0] - v[i][0], y = q[1] - v[i][1], d = max(0, q[2] - v[i][2]); m = min(m, sqrt(x * x + y * y + d * d) - lerp(rR, rQ, i / nv)); }
        return m;
      };
      if (A.ventre) {
        const d = dir(aZ * 0.9 + aF * 0.45, 0, -aF * (0.9 - 0.6 * as) + aZ * 0.05), n2 = sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]);
        pastille(torse, ch[0], ch[1], rQ, [d[0] / n2, d[1] / n2, d[2] / n2], A.ventre * RAD, K.clair);
      }
      for (const m of A.motifs || []) {
        if (m.zone !== "corps") continue;
        const coul = m.couleur ? hex(m.couleur) : K.motif;
        if (m.type === "rayures") {
          for (let i = 0; i < m.nombre; i++) {
            const u = m.nombre > 1 ? 0.02 + 0.96 * i / (m.nombre - 1) : 0.5;
            const r = lerp(rR, rQ, u) - 0.3, F = lerp(ruF, chF, u) - aZ * plie(u), Y = lerp(ha, epl, u), Z = lerp(ruZ, chZ, u) + aF * plie(u), bords = [];
            const pn = 4 * (1 - 2 * u) * dos / n, pm = sqrt(1 + pn * pn), tF = (aF - aZ * pn) / pm, tZ = (aZ + aF * pn) / pm; // la rayure suit la courbe du dos
            for (let j = 0; j <= 24; j++) {
              const t = j / 12 - 1, an = t * m.angle * RAD, s = sin(an), k = cos(an), nf = -tZ * k, nz = tF * k, w = m.epaisseur * 0.5 * sqrt(1 - t * t * t * t);
              const p = pt(F + nf * r - tF * w, Y + s * r, Z + nz * r - tZ * w), q = pt(F + nf * r + tF * w, Y + s * r, Z + nz * r + tZ * w);
              bords.push([p[0], p[1], q[0], q[1], min((dir(nf, s, nz)[2] - 0.05) * r, cache([(p[0] + q[0]) / 2, (p[1] + q[1]) / 2, (p[2] + q[2]) / 2]) + 1.5)]);
            }
            ruban(torse, bords, coul);
          }
        } else {
          const u = borne(m.u, 0, 1), an = (m.azimut || 0) * RAD, k = cos(an), r = lerp(rR, rQ, u);
          const q = pt(lerp(ruF, chF, u) - aZ * plie(u), lerp(ha, epl, u), lerp(ruZ, chZ, u) + aF * plie(u));
          pastille(torse, q[0], q[1], r, dir(-aZ * k, sin(an), aF * k), m.rayon * RAD, coul);
        }
      }
    }

    // Pattes
    const pe2 = [P.avgF, P.avgH, P.avdF, P.avdH, P.argF, P.argH, P.ardF, P.ardH], coups = [P.coupG, P.coupD];
    const portee = H + ep, viseX = o.visee ? o.visee[0] : cos(cap * RAD) * 60 + 6, viseY = o.visee ? o.visee[1] : -46;
    const frappes = [];
    function frappe(cote, epaule, pied, coup, larg) {
      // Chaque patte vise un peu de son côté : on distingue la gauche de la droite
      if (coup <= 0.001) return pied;
      const v = dir(0, cote, 0), dx = viseX + v[0] * 14 - epaule[0], dy = viseY + v[1] * 14 - cote * 5 - epaule[1], d = max(1, sqrt(dx * dx + dy * dy)), r = min(d, larg);
      if (coup > 0.5) frappes.push([epaule[0] + dx / d * r, epaule[1] + dy / d * r, atan2(dy, dx)]);
      return [lerp(pied[0], epaule[0] + dx / d * r, coup), lerp(pied[1], epaule[1] + dy / d * r, coup), pied[2]];
    }
    if (araignee) {
      const D = C.envergure, ANG = [44, 76, 112, 148];
      for (let i = 0; i < 4; i++) for (let s = 1; s >= -1; s -= 2) {
        const j = (i % 2 === 0) === (s > 0) ? 0 : 2; // deux groupes de quatre pattes alternent
        const F = pe2[j], Z = max(0, pe2[j + 1]), an = ANG[i] * RAD, base = chF * 0.4 + ruF * 0.1;
        const D2 = D * (1 + as * 0.04 + co * 0.12) * (i === 1 || i === 2 ? 0.92 : 1);
        let pF = base + cos(an) * D2 + F * D * 0.3, pL = s * sin(an) * D2, pZ2 = ep * 0.6 + Z * 16;
        const tF = cos(an) * Rb * 0.7, tL = s * sin(an) * Rb * 0.75, tZ = Rb * 0.7;
        pF = lerp(pF, tF, bo); pL = lerp(pL, tL, bo); pZ2 = lerp(pZ2, tZ, bo);
        const hgF = i === 0 ? 2 : cos(an) * D * 0.55 + F * 8, hgL = i === 0 ? s * 9 : s * D * 0.62, hgZ = i === 0 ? griffeZ : H + R * 1.2 - i * 6;
        pF = lerp(pF, hgF, pe); pL = lerp(pL, hgL, pe); pZ2 = lerp(pZ2, hgZ, pe);
        pZ2 += haut * (1 - pe);
        const hF2 = lerp(chF, ruF, 0.1 + i * 0.14), hL = s * Q * 0.6, hZ2 = lerp(chZ, ruZ, 0.25);
        const kF = lerp(hF2, pF, 0.52), kL = lerp(hL, pL, 0.55);
        const kZ = max(hZ2, pZ2) + mix(C.genou, C.genou * 1.05, C.genou * 0.95, 0, i === 0 ? -C.genou * 0.6 : C.genou * 0.5);
        const e = pt(hF2, hL + lerp(epl, ha, 0.1 + i * 0.14), hZ2); let k = pt(kF, kL, kZ), p = pt(pF, pL, pZ2);
        const coup = i === 0 ? coups[s > 0 ? 0 : 1] : 0;
        // Les pattes avant passent derrière la tête : le visage reste visible
        const g = groupe(i < 2 ? min(k[2] - 2, hd[2] - 1) : k[2] - 2, 0, p[0] - e[0], p[1] - e[1]);
        if (coup > 0) { p = frappe(s, e, p, coup, 50); k = [lerp(k[0], (e[0] + p[0]) / 2, coup), lerp(k[1], (e[1] + p[1]) / 2 - 8, coup), k[2]]; }
        const ombre = o.relief === false ? 0 : borne((c0p - k[2]) / (D * 1.6), 0, 0.28), cm = mel(K.membres, 0, ombre);
        reperes.push(k, p);
        capsule(g, e, ep * 1.05, k, ep * 0.9, cm, true, false);
        capsule(g, k, ep * 0.9, p, ep * 0.55, cm, true, false);
        if (A.couleurs.pattes) {
          const m1 = [lerp(k[0], p[0], 0.42), lerp(k[1], p[1], 0.42)], m2 = [lerp(k[0], p[0], 0.66), lerp(k[1], p[1], 0.66)];
          capsule(g, m1, ep * 0.76, m2, ep * 0.68, K.pattes, false, false);
        }
      }
    } else {
      const dosV = borne((sy + 0.9) / 0.5, 0, 1); // 0 quand on voit l'animal de dos : ses pattes restent derrière lui
      for (let i = 0; i < 4; i++) {
        const avant = i < 2, s = i % 2 === 0 ? 1 : -1, F = pe2[i * 2], Z = max(0, pe2[i * 2 + 1]);
        const eF = avant ? chF : ruF, eZ = avant ? chZ - Q * 0.3 : ruZ - R * 0.2, eL = s * ec * (avant ? 0.9 : 1) + (avant ? epl : ha);
        let pF, pL, pZ2;
        if (avant) {
          pF = mix(L / 2, chF - av + Q * 0.35, chF - av + Q + 5, Rb * 0.72, 3) + av;
          pL = s * mix(ec, ec * 0.72, ec * 0.85, 7, 9);
          pZ2 = mix(ep, ep, ep * 0.9, Rb * 0.62, griffeZ);
        } else {
          pF = mix(-L / 2, ruF - av + R * 1.05, ruF - av + R * 0.95, Rb * 0.5, ruF - av + 3) + av;
          pL = s * mix(ec, ec + R * 0.32, R * 0.82, 9, ec * 0.75);
          pZ2 = mix(ep, ep, ep * 0.9, Rb * 0.28, ep);
        }
        pF += F * portee; pZ2 += Z * portee + haut * (1 - pe);
        const e = pt(eF, eL, eZ); let p = pt(pF, pL, pZ2);
        const coup = avant ? coups[i] : 0;
        const g = groupe(e[2] + (avant ? as * 9 + co * 6 : as * 5) * dosV - as * (avant ? 8 : 16) * (1 - dosV) + bo * 4 + (avant ? pe * -30 : 0), 0, p[0] - e[0], p[1] - e[1] + 6);
        p = frappe(s, e, p, coup, 50);
        const ombre = o.relief === false ? 0 : borne((c0p - e[2] + 1) / (ec * 2.4), 0, 1) * 0.24 * (1 - bo);
        const cm = mel(K.membres, 0, ombre), cp = mel(K.pattes, 0, ombre);
        const r1 = (avant ? ep * 1.15 : lerp(ep * 1.5, R * 0.7, max(as, co))), r2 = ep;
        // Articulations : coude à l'avant, genou puis talon à l'arrière. Plus le pied est près du corps, plus la patte plie.
        const repos = H + (avant ? Q * 0.68 : R * 0.72) - ep, gF = pF - eF, gZ = pZ2 - eZ, gd = max(1e-6, sqrt(gF * gF + gZ * gZ));
        const pli = borne((1.15 - gd / repos) * repos * 0.75, 0, ep * 1.5) * min(1, gd / ep) * (1 - bo), nF = gZ / gd * pli, nZ = -gF / gd * pli, sol = (ep * 0.9 + haut) * (1 - pe);
        const joint = (u, k) => {
          const j = pt(eF + gF * u + nF * k, lerp(eL, pL, u), max(sol, eZ + gZ * u + nZ * k));
          return [lerp(j[0], lerp(e[0], p[0], u), coup), lerp(j[1], lerp(e[1], p[1], u) + 3, coup), j[2]];
        };
        const os = avant ? [e, joint(0.5, 1), p] : [e, joint(0.4, -1), joint(0.74, 0.75), p], ou = avant ? [0, 0.5, 1] : [0, 0.4, 0.74, 1], n = os.length - 1;
        for (let j = 1; j <= n; j++) { reperes.push(os[j]); capsule(g, os[j - 1], lerp(r1, r2, ou[j - 1]), os[j], lerp(r1, r2, ou[j]), cm, true, false); }
        // La patte levée retombe au poignet
        const flex = min(1, Z * 1.2) * (1 - pe) * (avant ? 0.95 : 0.75), v = dir(cos(flex), 0, -sin(flex));
        const av2 = (1 - coup) * (1 - pe) * ep * 0.5, bout = [p[0] + v[0] * av2, p[1] + v[1] * av2 * 0.8, p[2]];
        if (A.couleurs.pattes) {
          const h = C.chaussette || 0.45;
          for (let j = n; j > 0 && 1 - h < ou[j]; j--) { // la chaussette suit les articulations
            const u = max(0, (1 - h - ou[j - 1]) / (ou[j] - ou[j - 1])), a = [lerp(os[j - 1][0], os[j][0], u), lerp(os[j - 1][1], os[j][1], u)];
            capsule(g, a, lerp(r1, r2, max(1 - h, ou[j - 1])), os[j], lerp(r1, r2, ou[j]), cp, false, false);
          }
        }
        capsule(g, p, r2 * 1.06, bout, r2 * 1.02, cp, true, false);
      }
    }

    // Queue
    const Qe = A.queue;
    if (Qe && Qe.forme !== "aucune") {
      const n = 9, pas = Qe.longueur / n, relax = 1 - bo * 0.35, pts = [];
      let f = ruF - R * 0.8 * lerp(1, 0.55, max(as, pe)), l = ha, z = ruZ + R * lerp(0.35, -0.45, max(as, co)), g0 = Qe.forme === "boucle" ? 1 : 0;
      const plancher = max(1, Qe.epaisseur);
      for (let i = 0; i <= n; i++) {
        const u = i / n;
        let r = Qe.epaisseur;
        if (Qe.forme === "touffue") r *= 0.55 + 0.75 * sin(PI * min(1, u * 0.78 + 0.1));
        else if (Qe.forme === "courte") r *= 1 - u * 0.15;
        else r *= 1 - u * (Qe.pointe || 0.3);
        const q = pt(f, l, z); pts.push([q[0], q[1], q[2], r]);
        const inc = (P.queueHaut + P.queueCourbe * u + g0 * (60 + 190 * u) * (1 - max(co, bo))) * RAD, lac = (P.queueBat * (u + 0.12) + P.queueBout * u * u) * RAD;
        f -= cos(inc) * cos(lac) * pas * relax; l += cos(inc) * sin(lac) * pas * relax; z += sin(inc) * pas * relax;
        z = lerp(z, max(z, plancher + haut), (1 - pe) * (1 - bo) * (1 - penche)); // la queue ne passe pas sous le sol
      }
      reperes.push(pts[n]);
      const mid = pts[3], g = groupe(mid[2] + (co * 5 - 3) - bo * 40, -1, pts[n][0] - pts[0][0], pts[n][1] - pts[0][1]);
      const ombre = o.relief === false ? 0 : borne((c0p - mid[2]) / 90, 0, 0.09);
      for (let i = 0; i < n; i++) {
        const anneau = Qe.anneaux && i % 3 === 2, c = i >= n - (Qe.bout || 0) ? K.bout : anneau ? K.motif : K.queue;
        capsule(g, pts[i], pts[i][3], pts[i + 1], pts[i + 1][3], mel(c, 0, ombre), true, false);
      }
    }

    // Tête : on la tourne un peu vers nous de profil, pour toujours voir le visage
    const capV = cap + P.tour, face = sin(capV * RAD);
    const triche = 40 * cos(capV * RAD) * (face < 0 ? max(0, 1 + face * 0.9) : 1) * (1 - bo) * (1 - penche);
    const lac = -(P.lacet + triche + (o.regardLacet || 0) * (1 - bo)) * RAD, tan = (P.tangage + (araignee ? 2 : 6)) * RAD, til = P.tilt * RAD;
    const cl = cos(lac), sl = sin(lac), ct = cos(tan), st = sin(tan), ci = cos(til), si = sin(til);
    function td(f, l, z) { // direction dans le repère de la tête
      const l0 = l * ci - z * si, z0 = l * si + z * ci, f1 = f * ct - z0 * st, z1 = f * st + z0 * ct;
      return dir(f1 * cl - l0 * sl, f1 * sl + l0 * cl, z1);
    }
    const sph = (az, el) => td(cos(el * RAD) * cos(az * RAD), cos(el * RAD) * sin(az * RAD), sin(el * RAD));
    const larg = T.largeur || 1.1, hx = hd[0], hy = hd[1];
    const hautT = td(0, 0, 1), incl = atan2(hautT[0], -hautT[1]) * (1 - bo) * borne((abs(hautT[1]) + abs(hautT[0]) - 0.15) / 0.3, 0, 1);
    const cInc = cos(incl), sInc = sin(incl);
    const etire = d => { const u = (d[0] * cInc + d[1] * sInc) * (larg - 1); return [d[0] + u * cInc, d[1] + u * sInc, d[2]]; };
    const sur = (d, r) => { const e = etire(d); return [hx + e[0] * r, hy + e[1] * r, d[2]]; };
    const gT = groupe(hd[2] + tr * 0.5 + bo * 20, 3, hd[0] - (ru[0] + ch[0]) / 2, hd[1] - (ru[1] + ch[1]) / 2 - 6);
    const devant = [], crane = [];
    for (const s of [1, -1]) { // les joues élargissent le bas du visage
      const q = sur(sph(s * 42, -24), tr * 0.42);
      ellipse(crane, q[0], q[1], tr * 0.68, tr * 0.62, incl, K.tete, true, false);
    }
    ellipse(crane, hx, hy, tr * larg, tr, incl, K.tete, true, true);

    // Oreilles
    const O = A.oreilles;
    if (O) for (let s = 1; s >= -1; s -= 2) {
      const tress = sin(o.temps * 1.3 + s) > 0.985 && bo < 0.5 ? 6 : 0, az = O.azimut || 90, el = O.elevation;
      const b = sph(s * az, el), ar = P.oreilles + tress, f = td(1, 0, 0);
      const base = sur(b, tr * 0.8), liste = [];
      const dU = td(-sin(ar * RAD), s * O.ouverture, cos(ar * RAD)), nU = sqrt(1 + O.ouverture * O.ouverture);
      const d = [dU[0] / nU, dU[1] / nU], l = O.longueur, r = O.taille, ouv = f[2];
      if (O.forme === "pointues") {
        // Deux os : la pointe plie
        const ap = (ar + P.oreilleBout) * RAD, eU = td(-sin(ap), s * O.ouverture, cos(ap)), e2 = [eU[0] / nU, eU[1] / nU];
        const mi = [base[0] + d[0] * l * 0.5, base[1] + d[1] * l * 0.5], bout = [mi[0] + e2[0] * l * 0.5, mi[1] + e2[1] * l * 0.5];
        capsule(liste, base, r, mi, r * 0.635, K.oreilles, true, false); capsule(liste, mi, r * 0.635, bout, r * 0.27, K.oreilles, true, false);
        if (ouv > 0.06) {
          const w = min(1, (ouv - 0.06) * 1.6), i0 = [base[0] + d[0] * l * 0.12 + f[0] * r * 0.4, base[1] + d[1] * l * 0.12 + f[1] * r * 0.4], i1 = [mi[0] + f[0] * r * 0.28, mi[1] + f[1] * r * 0.28];
          capsule(liste, i0, r * 0.56 * w, i1, r * 0.32 * w, K.interieur, false, false);
          capsule(liste, i1, r * 0.32 * w, [mi[0] + e2[0] * l * 0.24 + f[0] * r * 0.2, mi[1] + e2[1] * l * 0.24 + f[1] * r * 0.2], r * 0.16 * w, K.interieur, false, false);
        }
      } else if (O.forme === "rondes") {
        const c = [base[0] + d[0] * l, base[1] + d[1] * l];
        capsule(liste, base, r * 0.7, c, r, K.oreilles, true, false);
        if (ouv > 0.05) ellipse(liste, c[0] + f[0] * r * 0.35, c[1] + f[1] * r * 0.35, r * 0.62 * min(1, (ouv - 0.05) * 1.5), r * 0.62, incl, K.interieur, false, false);
      } else if (O.forme === "longues") {
        const m1 = [base[0] + d[0] * l * 0.55, base[1] + d[1] * l * 0.55], pli = td(-sin((ar * 2.2 + 8 + P.oreilleBout) * RAD), s * (O.ouverture + 0.18), cos((ar * 2.2 + 8 + P.oreilleBout) * RAD));
        const m2 = [m1[0] + pli[0] * l * 0.45, m1[1] + pli[1] * l * 0.45];
        capsule(liste, base, r * 0.85, m1, r, K.oreilles, true, false); capsule(liste, m1, r, m2, r * 0.7, K.oreilles, true, false);
        if (ouv > 0.06) {
          const k = 0.52 * min(1, (ouv - 0.06) * 1.5), dx = f[0] * r * 0.3, dy = f[1] * r * 0.3;
          capsule(liste, [base[0] + dx, base[1] + dy], r * k, [m1[0] + dx, m1[1] + dy], r * k, K.interieur, false, false);
          capsule(liste, [m1[0] + dx, m1[1] + dy], r * k, [m2[0] + dx, m2[1] + dy], r * k * 0.6, K.interieur, false, false);
        }
      } else { // tombantes
        const g = td(-sin(ar * RAD) * 0.6, s * O.ouverture, -cos(ar * RAD));
        const m1 = [base[0] + td(0, s, 0)[0] * r * 0.25, base[1] + td(0, s, 0)[1] * r * 0.25];
        const ap = (ar - P.oreilleBout) * RAD, g2 = td(-sin(ap) * 0.6, s * O.ouverture, -cos(ap)), mi = [m1[0] + g[0] * l * 0.5, m1[1] + g[1] * l * 0.5];
        capsule(liste, m1, r * 0.7, mi, r * 0.85, K.oreilles, true, false); capsule(liste, mi, r * 0.85, [mi[0] + g2[0] * l * 0.5, mi[1] + g2[1] * l * 0.5], r, K.oreilles, true, false);
      }
      const k = borne(b[2] / 0.26, 0, 1);
      if (k < 1) { for (const f of liste) gT.push(f); decouvrir(devant, liste, b[0], b[1], k, crane); } else for (const f of liste) devant.push(f);
    }

    // Museau en relief, derrière la tête quand l'animal est de dos
    const M = A.museau, av0 = td(1, 0, 0);
    let mus = null;
    if (M) {
      const dm = sph(0, M.elevation), k = tr - M.taille + M.saillie;
      mus = { x: hx + dm[0] * k * 0.99, y: hy + dm[1] * k * 0.99, d: dm, r: M.taille };
    }
    const museau = g => {
      const larM = (M.largeur || 1.2);
      const rx = mus.r * (1 + (larM - 1) * max(0, mus.d[2]));
      const c = M.couleur ? hex(M.couleur) : K.clair, e = rx * 0.4 * max(0, mus.d[2]);
      for (const s of [-1, 1]) ellipse(g, mus.x + s * e * cInc, mus.y + s * e * sInc, rx - e, mus.r * 0.86, incl, c, true, false);
    };
    const vuMuseau = mus ? borne((mus.d[2] + 0.12) / 0.3, 0, 1) : 0;
    if (mus && vuMuseau < 1) museau(gT);
    for (const f of crane) gT.push(f);

    // Motifs du visage
    const lignes = (az, e1, e2, w, c, az2) => {
      const d = [], bords = [], n = 12;
      for (let i = 0; i <= n; i++) d.push(sph(lerp(az, az2 === undefined ? az : az2, i / n), lerp(e1, e2, i / n)));
      for (let i = 0; i <= n; i++) {
        const p = d[i], a = d[max(0, i - 1)], b = d[min(n, i + 1)], x = b[0] - a[0], y = b[1] - a[1], z = b[2] - a[2], t = i / n * 2 - 1;
        const cx = p[1] * z - p[2] * y, cy2 = p[2] * x - p[0] * z, cz = p[0] * y - p[1] * x, k = w * 0.5 * sqrt(1 - t * t * t * t) / (tr * max(1e-9, sqrt(cx * cx + cy2 * cy2 + cz * cz)));
        const u = sur([p[0] - cx * k, p[1] - cy2 * k, 0], tr * 0.985), v = sur([p[0] + cx * k, p[1] + cy2 * k, 0], tr * 0.985);
        bords.push([u[0], u[1], v[0], v[1], p[2] - 0.05]);
      }
      ruban(gT, bords, c);
    };
    for (const m of A.motifs || []) {
      if (m.zone !== "tete") continue;
      const c = m.couleur ? hex(m.couleur) : K.motif;
      if (m.type === "rayures") {
        for (const a of [-20, 0, 20]) lignes(a, a === 0 ? 38 : 45, 78, m.epaisseur, c);
        for (const s of [-1, 1]) { lignes(s * 62, 2, 6, m.epaisseur * 0.9, c, s * 100); lignes(s * 60, -16, -14, m.epaisseur * 0.9, c, s * 98); }
      } else for (const s of m.azimut ? [-1, 1] : [1]) {
        const d = sph(s * (m.azimut || 0), m.elevation || 0), e = etire(d);
        const ray = m.rayon * RAD * (m.azimut ? borne((d[2] - 0.1) / 0.25, 0, 1) : 1); // la tache rétrécit avant le bord de la tête
        if (ray > 0) pastille(gT, hx + (e[0] - d[0]) * tr * cos(ray), hy + (e[1] - d[1]) * tr * cos(ray), tr, d, ray, c);
      }
    }
    for (const s of [-1, 1]) { const d = sph(s * (A.yeux.ecart + 17), A.yeux.hauteur - 21); if (d[2] > 0.1) { const q = sur(d, tr * 0.97); ellipse(gT, q[0], q[1], tr * 0.19 * min(1, (d[2] - 0.1) * 1.5), tr * 0.115, incl, 0xf47c86, false, false); gT[gT.length - 1].a = lum(K.tete) < 80 ? 0.3 : 0.42; } }
    if (vuMuseau >= 1) museau(gT); else if (vuMuseau > 0) { const l = []; museau(l); decouvrir(gT, l, mus.d[0], mus.d[1], vuMuseau, crane); }

    // Yeux
    const E = A.yeux, vise = o.visee ? [o.visee[0] - hx, o.visee[1] - hy] : [av0[0] * 30, av0[1] * 30 + 6], nv = max(18, sqrt(vise[0] * vise[0] + vise[1] * vise[1]));
    const gx = vise[0] / nv, gy = vise[1] / nv, ouvert = borne(P.yeux, 0, 1), eto = P.etourdi;
    const loc = (cx, cy, x, y) => [cx + x * cInc - y * sInc, cy + x * sInc + y * cInc];
    for (let s = 1; s >= -1; s -= 2) {
      const d = sph(s * E.ecart, E.hauteur);
      if (d[2] > 0.1) {
        const q = sur(d, tr * 0.95), r = E.taille, ky = min(1, (d[2] - 0.1) / 0.26), kx = sqrt(max(0, 1 - d[0] * d[0])) * ky;
        const trace = E.fondSombre ? 0xf2f2f5 : K.trait;
        if (eto > 0.5) {
          const w = r * 0.75 * kx * s, h = r * 0.62 * ky; // yeux plissés : > <
          trait(gT, [loc(q[0], q[1], w, -h), loc(q[0], q[1], -w * 0.8, 0), loc(q[0], q[1], w, h)], 2.4 * ky, trace);
        } else if (ouvert < 0.22) {
          const w = r * 0.95 * kx, l = [];
          for (let i = 0; i <= 6; i++) { const u = i / 3 - 1; l.push(loc(q[0], q[1], u * w, (1 - u * u) * r * 0.6)); }
          trait(gT, l, 2.3 * ky, trace);
        } else {
          const rx = r * kx, ry = r * 1.12 * ky * ouvert;
          if (E.cercle !== false) { ellipse(gT, q[0], q[1], rx, ry, incl, 0x1d1a20, false, false); ellipse(gT, q[0], q[1], rx * 0.86, ry * 0.88, incl, K.yeux, false, false); }
          const pr = E.cercle === false ? 1 : E.pupille || 0.62, px = q[0] + gx * rx * (1 - pr) * 0.8, py = q[1] + gy * ry * (1 - pr) * 0.8;
          ellipse(gT, px, py, rx * pr * (E.fente || 1), ry * min(1, pr * 1.12), incl, 0x17171b, false, false);
          ellipse(gT, px - rx * 0.26, py - ry * 0.36, rx * 0.31, ry * 0.3, 0, 0xffffff, false, false);
          ellipse(gT, px + rx * 0.3, py + ry * 0.36, rx * 0.15, ry * 0.15, 0, 0xffffff, false, false);
        }
      }
    }
    for (const x of E.autres || []) for (const s of [-1, 1]) {
      const d = sph(s * x[0], x[1]);
      if (d[2] <= 0.05) continue;
      const v = min(1, (d[2] - 0.05) * 1.8), q = sur(d, tr * 0.96), r = x[2];
      ellipse(gT, q[0], q[1], r * v, r, incl, E.cercle === false ? 0x17171b : K.yeux, false, false);
      ellipse(gT, q[0], q[1], r * 0.62 * v, r * 0.62, incl, 0x17171b, false, false);
      if (r > 2) ellipse(gT, q[0] - r * 0.25, q[1] - r * 0.3, r * 0.25 * v, r * 0.25 * v, 0, 0xffffff, false, false);
    }

    // Nez, bouche, moustaches
    const mx = mus ? mus.x : hx, my = mus ? mus.y : hy, mr = mus ? mus.r : tr, me = mus ? M.elevation : 0;
    const nd = sph(0, me + (mus ? 24 : -26)), bd = sph(0, me + (mus ? -20 : -34)), bou = P.bouche;
    if (nd[2] > 0.02) {
      const vu = min(1, (nd[2] - 0.02) / 0.22);
      const nx = mx + nd[0] * mr, ny = my + nd[1] * mr, kx = max(0.35, sqrt(max(0, 1 - nd[0] * nd[0]))) * vu;
      const bx = mx + bd[0] * mr * 0.96, by = my + bd[1] * mr * 0.96, w = (mus ? mr * 0.42 : 4) * max(0.3, sqrt(max(0, 1 - bd[0] * bd[0]))) * vu;
      const ligne = M && lum(M.couleur ? hex(M.couleur) : K.clair) < 90 ? 0x958b92 : 0x4a3a38;
      if (bou > 0.05) {
        const h = mr * 0.62 * bou * (mus ? 1 : 0.5) * vu, q = loc(bx, by, 0, h * 0.35);
        ellipse(gT, q[0], q[1], w * 0.8, h, incl, 0x5a2430, false, false);
        const l = loc(bx, by, 0, h * 0.75); ellipse(gT, l[0], l[1], w * 0.52, h * 0.45, incl, 0xf08a96, false, false);
      } else {
        for (const s of [-1, 1]) {
          const l = [];
          for (let i = 0; i <= 5; i++) { const u = i / 5; l.push(loc(bx, by, s * u * w, sin(PI * u) * 1.9 - u * 0.6)); }
          trait(gT, l, 1.3 * vu, ligne);
        }
        if (M && M.nez) trait(gT, [[nx, ny], [bx, by]], 1.3 * vu, ligne);
      }
      if (M && M.nez) { // petit triangle arrondi
        const n = M.nez * vu, g0 = loc(nx, ny, -M.nez * 0.62 * kx, -n * 0.2), g1 = loc(nx, ny, M.nez * 0.62 * kx, -n * 0.2), b0 = loc(nx, ny, 0, n * 0.45);
        capsule(gT, g0, n * 0.52, g1, n * 0.52, K.nez, false, false); capsule(gT, loc(nx, ny, 0, -n * 0.1), n * 0.7, b0, n * 0.36, K.nez, false, false);
      }
    }
    if (A.crochets) for (const s of [-1, 1]) {
      const d = sph(s * 13, -48); if (d[2] < 0.05) continue;
      const q = sur(d, tr * 0.96), v = min(1, (d[2] - 0.05) * 5), b = loc(q[0], q[1], 0, A.crochets * v);
      capsule(gT, q, 2.6 * v, b, v, K.clair, false, false);
    }
    if (A.moustaches) for (const s of [-1, 1]) {
      const d = sph(s * 38, (me || -12) + 2); if (d[2] < 0.02) continue;
      const q = sur(d, tr * 0.95), c = td(0.25, s, 0);
      for (let i = 0; i <= 1; i++) {
        const v = td(0.1, s, 0.12 - i * 0.26), y0 = q[1] + i * 3.4 - 1;
        trait(gT, [[q[0], y0], [q[0] + v[0] * 7 + c[0], y0 + v[1] * 7 - 0.4], [q[0] + v[0] * 13 + c[0] * 2, y0 + v[1] * 13 + 0.6]], 0.8, lum(K.tete) < 80 ? 0xa9a9b8 : 0x6b5d58, 0.55 * min(1, (d[2] - 0.02) * 5));
      }
    }
    for (const f of devant) gT.push(f);

    groupes.sort((a, b) => a.prof - b.prof || a.n - b.n);
    const formes = [];
    const masse = []; // la tête et le torse comptent comme un seul obstacle
    for (const g of groupes) if (g.bloc > 1) for (const f of g.f) masse.push(f);
    groupes.forEach((g, i) => {
      g.t = g.f.map((f, r) => ({ f, o: [i], u: (r + 1) / g.f.length })); // le groupe et ce qui dépasse déjà devant lui ; o : les groupes traversés ; u : le rang
      for (let j = 0; j < i; j++) { // ce qui est à peine derrière dépasse déjà un peu devant
        const m = groupes[j], passe = m.bloc <= 0 ? g.bloc > 0 || m.bloc < g.bloc || (m.bloc === g.bloc && m.n < g.n) : m.bloc === 3 && g.bloc === 2;
        const k = passe ? 1 - (g.prof - m.prof) / 8 : 0;
        if (k <= 0) continue;
        const D = {}, ligne = q => { if (D[q] === undefined) { const a = groupes[q]; D[q] = droite(a.f, a.x, a.y, k, g.bloc > 0 && a.bloc <= 0 ? masse : g.f); } return D[q]; };
        for (const e of m.t) {
          let l = [e.f];
          e.o.forEach((q, n) => { const d = l.length ? ligne(q) : null; l = d ? trancher(l, d, n ? 1 + e.u : e.u) : []; });
          for (const f of l) g.t.push({ f, o: e.o.concat(i), u: e.u });
        }
      }
      for (const e of g.t) formes.push(e.f);
    });

    // Ombre au sol
    const rO = (araignee ? C.envergure * 0.72 : L * 0.42 + R * 0.75) * lerp(1, 0.8, max(as, bo)), alt = max(0, haut) / 60;
    const aO = 0.13 * (1 - pe) * max(0, 1 - alt);
    const ombre = aO > 0.005 ? { k: "ell", x: cF * cos(yaw) * 0.6, y: (araignee ? 2 : 1) + cF * sin(yaw) * SP * 0.6, rx: rO * (0.8 + 0.2 * abs(cos(yaw))) * (1 - alt * 0.5), ry: rO * 0.3 * (1 - alt * 0.5), ang: 0, c: 0x000000, a: aO } : null;

    const sommet = [hx + hautT[0] * tr, hy - tr * max(0.95, -hautT[1])];
    const front = sph(0, 50);
    return { formes, ombre, effets: effets(A, P, o, { hx, hy, tr, sommet, front, cap: capV, frappes, ep }), reperes, prise: griffeZ * CP, tete: [hx, hy, tr] };
  }

  // Hauteur, en unités, du point par lequel l'animal s'accroche
  function prise(A) { const C = A.corps, T = A.tete; return (C.pattes + C.croupe + C.longueur * (0.95) + T.haut * 0.75 + T.rayon + 15) * CP; }

  /* ---------- Effets autour de l'animal ---------- */
  function etoile(x, y, r, a) {
    const p = [];
    for (let i = 0; i < 10; i++) { const q = i % 2 ? r * 0.45 : r, b = a + i * PI / 5; p.push([x + q * sin(b), y - q * cos(b)]); }
    return p;
  }
  function coeur(x, y, r) {
    const p = [];
    for (let i = 0; i < 20; i++) { const a = i / 20 * 2 * PI, s = sin(a); p.push([x + r * s * s * s, y - r * (13 * cos(a) - 5 * cos(2 * a) - 2 * cos(3 * a) - cos(4 * a)) / 16]); }
    return p;
  }
  function effets(A, P, o, h) {
    const e = [], t = o.temps || 0, accent = o.accent === undefined ? 0xf2674a : o.accent;
    const poly = (pts, c, a) => { e.push({ k: "trait", pts, w: 3.4, c: 0xffffff, a, ferme: true }); e.push({ k: "poly", pts, c, a }); };
    if (P.etoiles > 0.01) for (let i = 0; i < 4; i++) {
      const a = t * 4 + i * PI / 2;
      poly(etoile(h.sommet[0] + cos(a) * 25, h.sommet[1] - 6 + sin(a) * 7, 6 * P.etoiles * (1 + 0.16 * sin(a)), a * 0.4), 0xf5b83d, min(1, P.etoiles));
    }
    if (P.zzz > 0.01) for (let i = 0; i < 3; i++) {
      const u = (t * 0.33 + i / 3) % 1, s = 2.6 + u * 4.4, x = h.hx + h.tr * 0.8 + u * 24 + sin(u * 7) * 2, y = h.hy - h.tr * 0.8 - u * 46, a = P.zzz * sin(PI * u);
      const z = [[x - s, y - s], [x + s, y - s], [x - s, y + s], [x + s, y + s]];
      e.push({ k: "trait", pts: z, w: 5, c: 0xffffff, a }); e.push({ k: "trait", pts: z, w: 2.2, c: 0x4a6b9c, a });
    }
    if (P.coeurs > 0.01) for (let i = 0; i < 3; i++) {
      const u = (t * 0.6 + i / 3) % 1, x = h.hx + (i - 1) * 21 + sin(u * 6 + i) * 4, y = h.hy - h.tr * 0.9 - u * 28;
      poly(coeur(x, y, (3.5 + u * 3.5) * P.coeurs), 0xee6a86, P.coeurs * sin(PI * u));
    }
    if (P.indicateur > 0.01) {
      const v = h.front, w = P.indicateur, x = h.hx + v[0] * h.tr * 0.9, y = h.hy + v[1] * h.tr * 0.9, a0 = t * 6, l = [];
      e.push({ k: "ell", x, y, rx: 9 * w, ry: 9 * w, ang: 0, c: 0xffffff, a: w });
      const c = []; for (let i = 0; i <= 20; i++) c.push([x + 5.6 * w * cos(i / 10 * PI), y + 5.6 * w * sin(i / 10 * PI)]);
      e.push({ k: "trait", pts: c, w: 2.4, c: 0xe4e2de, a: w });
      for (let i = 0; i <= 10; i++) l.push([x + 5.6 * w * cos(a0 + i * 0.17), y + 5.6 * w * sin(a0 + i * 0.17)]);
      e.push({ k: "trait", pts: l, w: 2.6, c: accent, a: w });
    }
    if (P.poussiere > 0.01) for (let i = 0; i < 3; i++) {
      const u = (t * 2.2 + i / 3) % 1, k = h.cap * RAD, r = (2 + u * 4) * P.poussiere;
      e.push({ k: "ell", x: -cos(k) * (26 + u * 24) + (i - 1) * 3, y: -sin(k) * SP * 60 - 3 - u * 6, rx: r, ry: r * 0.8, ang: 0, c: 0xffffff, a: 0.75 * (1 - u) * min(1, P.poussiere) });
    }
    if (P.impact > 0.01) for (const f of h.frappes) for (let i = -1; i <= 1; i++) {
      const w = P.impact, a = f[2] + i * 0.62, r = h.ep + 4 + (1 - w) * 6, l = r + 2 + 5 * w, p = [[f[0] + r * cos(a), f[1] + r * sin(a)], [f[0] + l * cos(a), f[1] + l * sin(a)]];
      if ((p[0][0] - h.hx) ** 2 + (p[0][1] - h.hy) ** 2 < h.tr * h.tr * 1.35) continue; // jamais sur le visage
      e.push({ k: "trait", pts: p, w: 4.6, c: 0xffffff, a: w }); e.push({ k: "trait", pts: p, w: 2.2, c: 0x3b2f2e, a: w });
    }
    if (P.bulle > 0.01) {
      const v = o.volume === undefined ? 0.5 : o.volume, k = P.bulle * (0.62 + v * 0.75), txt = A.cri.texte, s = cos(h.cap * RAD) < -0.3 ? -1 : 1;
      const l = (9 + txt.length * 4.3) * k, x = h.hx + s * (h.tr * 0.7 + l), y = h.hy - h.tr - 12 * k, ht = 10.5 * k;
      const q = [[x - s * l * 0.75, y + ht * 0.4], [x - s * l * 0.25, y + ht * 0.8], [h.hx + s * h.tr * 0.72, h.hy - h.tr * 0.45]];
      for (const [g, c] of [[1.8, 0x2a2a33], [0, 0xffffff]]) {
        if (g) e.push({ k: "trait", pts: q, w: g * 2, c, a: 1, ferme: true });
        else e.push({ k: "poly", pts: q, c, a: 1 });
        const r = ht + g; e.push({ k: "cap", x1: x - l + ht, y1: y, r1: r, x2: x + l - ht, y2: y, r2: r, c, a: 1 });
        if (!g) e.push({ k: "poly", pts: q, c, a: 1 });
      }
      e.push({ k: "texte", x, y, taille: 12.5 * k, s: txt, c: 0x2a2a33, a: 1 });
    }
    return e;
  }

  /* ---------- Peinture dans un canvas ---------- */
  const css = c => "#" + (c & 0xffffff).toString(16).padStart(6, "0");
  function chemin(x, f, g) {
    x.beginPath();
    if (f.k === "ell") { x.ellipse(f.x, f.y, f.rx + g, f.ry + g, f.ang, 0, 2 * PI); return; }
    const r1 = f.r1 + g, r2 = f.r2 + g, dx = f.x2 - f.x1, dy = f.y2 - f.y1, d = sqrt(dx * dx + dy * dy);
    if (d <= abs(r1 - r2) + 0.01) { const a = r1 > r2; x.arc(a ? f.x1 : f.x2, a ? f.y1 : f.y2, a ? r1 : r2, 0, 2 * PI); return; }
    const a = atan2(dy, dx), b = Math.acos((r1 - r2) / d);
    x.arc(f.x1, f.y1, r1, a + b, a - b + 2 * PI); x.arc(f.x2, f.y2, r2, a - b, a + b); x.closePath();
  }
  function degrade(x, f, h) {
    const g = x.createLinearGradient(0, h[0], 0, h[1]);
    g.addColorStop(0, css(mel(f.c, 0xffffff, 0.1))); g.addColorStop(0.55, css(f.c)); return g;
  }
  function peindre(x, image, o) {
    o = o || VIDE;
    const contour = o.contour || 0;
    const une = f => {
      x.globalAlpha = borne(f.a, 0, 1);
      if (f.k === "trait") {
        x.beginPath(); f.pts.forEach((p, i) => i ? x.lineTo(p[0], p[1]) : x.moveTo(p[0], p[1])); if (f.ferme) x.closePath();
        x.lineWidth = f.w; x.lineCap = x.lineJoin = "round"; x.strokeStyle = css(f.c); x.stroke();
      } else if (f.k === "poly") {
        x.beginPath(); f.pts.forEach((p, i) => i ? x.lineTo(p[0], p[1]) : x.moveTo(p[0], p[1])); x.closePath(); const p0 = f.pts[0]; x.moveTo(p0[0], p0[1]); x.lineTo(p0[0], p0[1]); x.closePath(); // ce second contour, vide, évite un défaut des navigateurs sur les formes convexes très fines
        x.fillStyle = f.relief && o.relief !== false ? degrade(x, f, f.h) : css(f.c); x.fill();
      } else if (f.k === "texte") {
        x.font = "700 " + f.taille + "px Figtree, 'Segoe UI', sans-serif"; x.textAlign = "center"; x.textBaseline = "middle"; x.fillStyle = css(f.c); x.fillText(f.s, f.x, f.y + f.taille * 0.04);
      } else {
        chemin(x, f, 0);
        if (f.relief && o.relief !== false) {
          const h = f.h || (f.k === "ell" ? [f.y - f.ry, f.y + f.ry] : [min(f.y1 - f.r1, f.y2 - f.r2), max(f.y1 + f.r1, f.y2 + f.r2)]);
          x.fillStyle = degrade(x, f, h);
        } else x.fillStyle = css(f.c);
        x.fill();
      }
    };
    x.save();
    if (image.ombre && o.ombre !== false) une(image.ombre);
    if (contour > 0) {
      x.globalAlpha = 1; x.fillStyle = o.couleurContour || "#FFFFFF";
      for (const f of image.formes) if (f.ext) { chemin(x, f, contour); x.fill(); }
    }
    for (const f of image.formes) une(f);
    if (o.effets !== false) for (const f of image.effets) une(f);
    x.restore();
  }

  /* ---------- Comportement : la même logique que l'application ---------- */
  class Comportement {
    constructor(animal) {
      this.acteur = new Acteur(animal); this.acteur.pilote = true;
      this.x = this.y = 0; this.pret = false;
      this.options = { patte: true, boule: true, accroche: true, etourdi: true, ronron: true, sommeil: true, etirement: true, attente: true, voix: true, marche: true };
      this.repos = 0; this.trajet = 0; this.tours = []; this.balV = 0; this.bal = 0; this.rouleV = 0; this.rouleT = 0;
      this.bas = false; this.tient = false; this.cote = -1; this.marche = false; this.court = false; this.visee = [40, -30]; this.temps = 0; this.dir = 1; this.regard = 0;
    }
    get animal() { return this.acteur.animal; }
    set animal(a) { this.acteur.animal = a; }
    /* e : x, y, bas, clicG, clicD, clicM, molette, attente, volume (bool), gauche, haut, droite, basEcran */
    pas(dt, e, s) {
      const A = this.acteur, O = this.options, X = Math.abs;
      if (!this.pret) { this.pret = true; this.lx = e.x; this.ly = e.y; this.x = e.x - 55 * s; this.y = e.y + 40 * s; }
      this.temps += dt;
      const dx = e.x - this.lx, dy = e.y - this.ly; this.lx = e.x; this.ly = e.y;
      const clic = e.clicG || e.clicD || e.clicM;
      const actif = dx !== 0 || dy !== 0 || e.bas || clic || e.molette;
      const dormait = A.id === "dort" || (A.id === "couche" && this.repos > 8);
      this.repos = actif ? 0 : this.repos + dt;

      // Demi-tours horizontaux : beaucoup et amples = secousse, plus lents = caresse
      if (dx !== 0) {
        if (Math.sign(dx) !== Math.sign(this.trajet)) {
          if (X(this.trajet) > 12 * s) this.tours.push([this.temps, X(this.trajet) / s]);
          this.trajet = 0;
        }
        this.trajet += dx;
      }
      while (this.tours.length && this.temps - this.tours[0][0] > 2.4) this.tours.shift();
      const forts = this.tours.filter(t => this.temps - t[0] <= 1 && t[1] > 50).length, n = this.tours.length;
      if (O.etourdi && !e.bas && forts >= 6 && A.id !== "etourdi") { A.jouer("etourdi"); this.tours = []; }
      else if (O.ronron && !e.bas && n >= 5 && this.tours[n - 1][0] - this.tours[n - 5][0] >= 0.95 && A.id !== "ronron" && A.id !== "etourdi") { A.jouer("ronron"); this.tours = []; }

      if (e.bas && !this.bas) { this.px = e.x; this.py = e.y; }
      this.bas = !!e.bas;
      const peut = O.accroche && e.bas && A.id !== "etourdi";
      if (peut && !this.tient && X(e.x - this.px) + X(e.y - this.py) > 12) { this.tient = true; A.jouer("accroche"); this.balV = 0; this.bal = 0; }
      if (this.tient && !peut) { this.tient = false; if (A.id === "accroche") A.jouer("bond"); this.marche = false; }

      if (clic && O.patte && !this.tient && A.id !== "etourdi" && A.id !== "boule") {
        A.reagir(e.clicM || (e.clicG && e.clicD) ? "deux-pattes" : e.clicG ? "patte-gauche" : "patte-droite");
      }
      if (e.volume && O.voix) { A.reagir("miaule"); }
      const attend = O.attente && e.attente;
      if (attend && !A.dessus) A.reagir("attente");
      if (!attend && A.dessus === "attente") A.cesser();

      if (e.molette && O.boule && !this.tient && A.id !== "etourdi") {
        A.jouer("boule"); this.rouleT = 0.6; this.rouleV = borne(this.rouleV - e.molette * 260, -900, 900);
      }
      if (A.id === "boule") {
        this.rouleT -= dt; this.rouleV *= exp(-2.5 * dt); A.rouleau -= this.rouleV * dt;
        if (this.rouleT <= 0) { this.rouleV = 0; A.jouer("assis"); }
      }
      this.balV += (-this.bal * 90 - this.balV * 5) * dt + borne(dx / s, -60, 60) * 3;
      this.bal = borne(this.bal + this.balV * dt, -62, 62); A.balance = this.bal;

      const id = A.id, joue = (id === "etourdi" || id === "ronron" || id === "bond" || id === "reveil") && !A.finie;
      if (this.tient) { this.x = e.x; this.y = e.y + prise(A.animal) * s; A.capCible = this.dir > 0 ? 45 : 135; }
      else if (id === "boule" || joue) { /* il finit son geste sur place */ }
      else if (dormait && actif && O.etirement) { A.jouer("reveil"); }
      else this.suivre(dt, e, s);
      A.avancer(dt);
      this.visee = [(e.x - this.x) / s, (e.y - this.y) / s];
      const vise = atan2(this.visee[1] + 60, this.visee[0]) / RAD, ec = ((vise - A.cap) % 360 + 540) % 360 - 180;
      const but = A.id === "assis" || A.id === "couche" ? borne(ec * 0.25, -22, 22) : 0;
      this.regard += (but - this.regard) * (1 - exp(-8 * dt));
    }
    suivre(dt, e, s) {
      const A = this.acteur;
      if (abs(this.x - e.x) > 15 * s) this.cote = this.x < e.x ? -1 : 1;
      let tx = e.x + this.cote * 55 * s;
      if (tx < e.gauche + 35 * s) { this.cote = 1; tx = e.x + 55 * s; }
      if (tx > e.droite - 35 * s) { this.cote = -1; tx = e.x - 55 * s; }
      const ty = max(e.haut + 105 * s, min(e.basEcran - 6 * s, e.y + 40 * s));
      const dx = tx - this.x, dy = ty - this.y, d = sqrt(dx * dx + dy * dy);
      if (d > 30 * s) this.marche = true;
      if (d < 3 * s) { this.marche = false; this.court = false; }
      if (this.marche) {
        const pas = min(d, max(90 * s, d * 7) * dt), v = pas / dt / s;
        this.x += dx / d * pas; this.y += dy / d * pas;
        if (!this.options.marche) { A.jouer("assis"); return; }
        if (v > 520) this.court = true; else if (v < 260) this.court = false;
        A.jouer(this.court ? "course" : "marche");
        A.vitesse = borne(v / (this.court ? 520 : 170), 0.7, this.court ? 1.5 : 2);
        if (d > 6 * s) {
          const an = atan2(dy, dx) / RAD, ec = ((an - A.capCible) % 360 + 540) % 360 - 180;
          if (abs(ec) > 28) A.capCible = (round(an / 45) * 45 + 360) % 360;
          if (abs(dx) > 6 * s) this.dir = dx > 0 ? 1 : -1;
        }
        return;
      }
      A.vitesse = 1; this.dir = -this.cote; A.capCible = this.cote < 0 ? 45 : 135;
      if (this.options.sommeil && this.repos > 8) { if (A.id !== "dort") { A.jouer("dort"); } }
      else if (this.options.sommeil && this.repos > 4.5) A.jouer("couche");
      else A.jouer("assis");
    }
    image(o) {
      return construire(this.animal, this.acteur.pose, this.acteur.cap, Object.assign({ temps: this.acteur.temps, visee: this.visee, regardLacet: this.regard }, o));
    }
  }

  racine.CC = { bib, chargerAnimations, echantillonner, Acteur, Comportement, construire, peindre, prise, couleurs, css };
})(typeof globalThis !== "undefined" ? globalThis : this);
