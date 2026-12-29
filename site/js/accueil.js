(function () {
  const $ = s => document.querySelector(s), noir = CC.animaux[0];

  /* Le bouton principal propose la version de l'ordinateur du visiteur */
  {
    const u = navigator.userAgent, b = $("#telecharger");
    if (/Macintosh/.test(u) && !navigator.maxTouchPoints) { b.href = "telechargement/Nebulou-mac.zip?v=2.3.2"; b.textContent = "Télécharger pour Mac"; }
    else if (/Linux/.test(u) && !/Android/.test(u)) { b.href = "aide.html#linux"; b.removeAttribute("download"); b.textContent = "Télécharger pour Linux"; }
  }

  /* L'animal de l'accueil regarde la souris et se tourne vers elle */
  {
    const c = $("#vedette"), a = new CC.Acteur(noir); let regard = 0, fait = 0; a.avancer(0.3);
    CC.animer(c, (x, l, h, dt) => {
      const e = Math.min(l / 165, h / 165), r = c.getBoundingClientRect(), sy = h * 0.8, vx = (CC.souris.x - r.left - l / 2) / e, vy = (CC.souris.y - r.top - sy) / e;
      const cap = Math.atan2(vy + 55, vx) * 180 / Math.PI;
      if (dt && a.id === "assis") a.capCible = Math.abs(vx) < 45 ? 90 : vx > 0 ? 45 : 135;
      if (a.finie) a.jouer("assis");
      const ec = ((cap - a.cap) % 360 + 540) % 360 - 180; regard += (Math.max(-30, Math.min(30, ec * 0.3)) - regard) * Math.min(1, dt * 7);
      if (fait && a.temps > fait) { fait = 0; }
      a.avancer(dt); x.translate(l / 2, sy); x.scale(e, e);
      CC.peindre(x, CC.construire(noir, a.pose, a.cap, { temps: a.temps, visee: [vx, vy], regardLacet: a.id === "assis" ? regard : 0 }));
    });
    c.addEventListener("pointerdown", e => { const r = c.getBoundingClientRect(); a.reagir(e.clientX < r.left + r.width / 2 ? "patte-gauche" : "patte-droite"); });
  }

  /* Scène 1 : une souris de démonstration enchaîne les gestes, et l'animal y répond */
  {
    const jeu = new CC.Comportement(CC.trouver("chat-roux")), texte = $("#geste");
    const gestes = [["Déplacer : il marche, puis il court", 3.2], ["Cliquer : il donne un coup de patte", 1.8], ["Glisser : il s'agrippe et se balance", 2.4], ["Faire défiler : il roule en boule", 1.8], ["Secouer : il en voit des étoiles", 4.8]];
    const total = gestes.reduce((s, g) => s + g[1], 0); let t = 1, etape = -1, clic = 0;
    CC.animer($("#gestes"), (x, l, h, dt) => {
      const s = Math.min(l / 430, h / 250); t = (t + dt) % total;
      let u = t, i = 0; while (u > gestes[i][1]) u -= gestes[i++][1];
      const e = { x: l * 0.62, y: h * 0.6, bas: false, molette: 0, gauche: 0, haut: 0, droite: l, basEcran: h };
      const nouveau = i !== etape; if (nouveau) { etape = i; texte.textContent = gestes[i][0]; }
      if (i === 0) { const k = u / 3.2 * Math.PI * 2; e.x = l * (0.62 - 0.3 * Math.sin(k)); e.y = h * (0.62 - 0.14 * Math.sin(2 * k)); }
      if (i === 1) { const n = Math.floor(u / 0.55); if (u > 0.3 && n !== clic) { e[n % 2 ? "clicG" : "clicD"] = true; } clic = n; }
      if (i === 2) { e.bas = u > 0.1 && u < 2.2; const k = Math.min(1, u / 2.2); e.x = l * (0.62 - 0.22 * Math.sin(k * Math.PI * 2)); e.y = h * (0.6 - 0.32 * Math.sin(k * Math.PI)); }
      if (i === 3 && u < 1.1 && Math.floor(u * 8) !== Math.floor((u - dt) * 8)) e.molette = -1;
      if (i === 4 && u < 1.15) e.x += Math.abs((u * 11) % 2 - 1) * 130 * s - 65 * s;
      if (dt) jeu.pas(dt, e, s * 1.05); else if (!jeu.pret) for (let k = 0; k < 40; k++) jeu.pas(0.016, e, s * 1.05);
      x.save(); x.translate(jeu.x, jeu.y); x.scale(s * 1.05, s * 1.05); CC.peindre(x, jeu.image()); x.restore();
      x.translate(jeu.lx, jeu.ly); CC.patte(x, 1.05);
    });
  }

  /* Scène 2 : choisir son animal */
  {
    let animal = CC.trouver("renard"); const a = new CC.Acteur(animal); a.avancer(0.3);
    const p = CC.animer($("#choisi"), (x, l, h, dt) => {
      if (a.finie) a.jouer("assis"); a.avancer(dt); const e = Math.min(l / 200, h / 185); x.translate(l / 2, h * 0.86); x.scale(e, e);
      CC.peindre(x, CC.construire(a.animal, a.pose, a.cap, { temps: a.temps }));
    });
    CC.choix($("#mini"), ["renard", "chat-siamois", "carlin", "araignee-sauteuse", "lapin", "hamster", "ours", "panda"].map(CC.trouver), animal, n => { a.animal = n; if (!CC.immobile()) a.jouer("bond", true); else a.avancer(0); $("#nom").textContent = n.nom; p.redessiner(); });
  }

  /* Scène 3 : le centre du repère touche la cible */
  {
    const jeu = new CC.Comportement(CC.trouver("panda")); let t = 0, onde = 9, x0 = 0, y0 = 0, n = 0;
    CC.animer($("#cible"), (x, l, h, dt) => {
      const cibles = [[0.3, 0.32], [0.74, 0.4], [0.52, 0.72]], s = Math.min(l / 430, h / 250); t += dt; onde += dt;
      const i = Math.floor(t / 2.2), u = (t % 2.2) / 2.2, A = cibles[i % 3], B = cibles[(i + 1) % 3], k = Math.min(1, u / 0.42), q = k * k * (3 - 2 * k);
      const mx = l * (A[0] + (B[0] - A[0]) * q), my = h * (A[1] + (B[1] - A[1]) * q), clic = u > 0.62 && n !== i;
      if (clic) { n = i; onde = 0; x0 = l * B[0]; y0 = h * B[1]; }
      for (const c of cibles) { x.fillStyle = "#fcfbf8"; x.beginPath(); x.arc(l * c[0], h * c[1], 24, 0, 7); x.fill(); x.strokeStyle = "#1b1b1f"; x.lineWidth = 1.5; x.beginPath(); x.moveTo(l * c[0] - 34, h * c[1]); x.lineTo(l * c[0] + 34, h * c[1]); x.moveTo(l * c[0], h * c[1] - 34); x.lineTo(l * c[0], h * c[1] + 34); x.stroke(); }
      const e = { x: mx, y: my, bas: false, molette: 0, clicG: clic, gauche: 0, haut: 0, droite: l, basEcran: h };
      if (dt) jeu.pas(dt, e, s * 0.95); else if (!jeu.pret) for (let j = 0; j < 40; j++) jeu.pas(0.016, e, s * 0.95);
      x.save(); x.translate(jeu.x, jeu.y); x.scale(s * 0.95, s * 0.95); CC.peindre(x, jeu.image()); x.restore();
      if (onde < 0.6) { x.strokeStyle = "#1b1b1f"; x.globalAlpha = 1 - onde / 0.6; x.lineWidth = 3; x.beginPath(); x.arc(x0, y0, 8 + onde * 70, 0, 7); x.stroke(); x.globalAlpha = 1; }
      x.translate(mx, my); CC.patte(x, 1.25); x.fillStyle = "#1b1b1f"; x.beginPath(); x.arc(0, 0, 2, 0, 7); x.fill();
    });
  }

  /* Scène 4 : sieste et pause fonctionnent vraiment */
  {
    const a = new CC.Acteur(CC.trouver("teckel")); a.avancer(0.3); let alpha = 1; const marche = $("#marche"), sieste = $("#sieste");
    const p = CC.animer($("#pause"), (x, l, h, dt) => {
      alpha += ((marche.checked ? 1 : 0) - alpha) * (dt ? Math.min(1, dt * 9) : 1);
      a.jouer(sieste.checked ? "dort" : "assis"); a.avancer(dt); if (!dt) a.avancer(1);
      const e = Math.min(l / 230, h / 165); x.translate(l / 2, h * 0.84); x.scale(e, e);
      if (alpha > 0.02) { x.translate(0, (1 - alpha) * 30); CC.peindre(x, CC.construire(a.animal, a.pose, a.cap, { temps: a.temps })); }
      if (alpha < 0.98) { x.globalAlpha = 1 - alpha; x.fillStyle = "#fff"; x.strokeStyle = "#1b1b1f"; x.lineWidth = 3; x.lineJoin = "round"; x.beginPath(); for (const q of [[-14, -78], [-14, -30], [-3, -40], [5, -21], [12, -24], [4, -42], [19, -43]]) x.lineTo(q[0], q[1]); x.closePath(); x.fill(); x.stroke(); }
    });
    marche.addEventListener("change", p.redessiner); sieste.addEventListener("change", p.redessiner);
  }

  /* Fil conducteur : un hamster pousse sa pelote d'une scène à l'autre, au rythme du défilement */
  document.querySelectorAll(".piste canvas").forEach((c, i) => {
    const a = new CC.Acteur(CC.trouver("hamster")), sens = i % 2 ? -1 : 1; let pos = null, arret = 0; a.cap = a.capCible = sens > 0 ? 0 : 180;
    CC.animer(c, (x, l, h, dt) => {
      const r = c.getBoundingClientRect(), k = CC.immobile() ? 0.5 : Math.max(0, Math.min(1, (innerHeight * 0.96 - r.top) / (innerHeight * 0.86)));
      const but = sens > 0 ? -70 + k * (l + 110) : l + 70 - k * (l + 110), e = h / 125;
      if (pos === null) pos = but;
      const avant = pos; pos += (but - pos) * (dt ? Math.min(1, dt * 7) : 1); const v = dt ? (pos - avant) / dt / e : 0;
      if (Math.abs(v) > 14) { arret = 0; a.jouer(Math.abs(v) > 420 ? "course" : "marche"); a.vitesse = Math.max(0.7, Math.min(2, Math.abs(v) / 170)); a.capCible = v > 0 ? 0 : 180; } else if ((arret += dt) > 0.15) { a.vitesse = 1; a.jouer("assis"); a.capCible = sens > 0 ? 45 : 135; }
      a.avancer(dt); const sol = h * 0.84, R = 19 * e, px = pos + sens * 56 * e;
      x.fillStyle = "rgba(0,0,0,.16)"; x.beginPath(); x.ellipse(px, sol, R * 0.95, R * 0.26, 0, 0, 7); x.fill();
      x.save(); x.translate(px, sol - R + 2); CC.pelote(x, R, px / R); x.restore();
      x.translate(pos, sol); x.scale(e, e); CC.peindre(x, CC.construire(a.animal, a.pose, a.cap, { temps: a.temps }));
    });
  });
})();
