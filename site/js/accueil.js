(function () {
  const $ = s => document.querySelector(s), vedette = CC.trouver("renard");

  /* Le bouton principal propose la version de l'ordinateur du visiteur */
  {
    const u = navigator.userAgent, b = $("#telecharger");
    if (/Macintosh/.test(u) && !navigator.maxTouchPoints) { b.href = "telechargement/Nebulou-mac.zip?v=2.3.2"; b.textContent = "Télécharger pour Mac"; }
    else if (/Linux/.test(u) && !/Android/.test(u)) { b.href = "aide.html#linux"; b.removeAttribute("download"); b.textContent = "Télécharger pour Linux"; }
  }

  /* L'animal de l'accueil regarde la souris et se tourne vers elle */
  {
    const c = $("#vedette"), a = new CC.Acteur(vedette); let regard = 0, fait = 0; a.avancer(0.3);
    CC.animer(c, (x, l, h, dt) => {
      const e = Math.min(l / 185, h / 195, 3), r = c.getBoundingClientRect(), sy = h - (innerWidth > 800 ? Math.min(95, innerHeight * 0.11) : 62), vx = (CC.souris.x - r.left - l / 2) / e, vy = (CC.souris.y - r.top - sy) / e;
      const cap = Math.atan2(vy + 55, vx) * 180 / Math.PI;
      if (dt && a.id === "assis") a.capCible = Math.abs(vx) < 45 ? 90 : vx > 0 ? 45 : 135;
      if (a.finie) a.jouer("assis");
      const ec = ((cap - a.cap) % 360 + 540) % 360 - 180; regard += (Math.max(-30, Math.min(30, ec * 0.3)) - regard) * Math.min(1, dt * 7);
      if (fait && a.temps > fait) { fait = 0; }
      a.avancer(dt); x.translate(l / 2, sy); x.scale(e, e);
      CC.peindre(x, CC.construire(vedette, a.pose, a.cap, { temps: a.temps, visee: [vx, vy], regardLacet: a.id === "assis" ? regard : 0 }));
    });
    c.addEventListener("pointerdown", e => { const r = c.getBoundingClientRect(); a.reagir(e.clientX < r.left + r.width / 2 ? "patte-gauche" : "patte-droite"); });
  }

  /* Scène 1 : une souris de démonstration enchaîne les gestes, et l'animal y répond */
  {
    const jeu = new CC.Comportement(CC.trouver("chat-roux")), etapes = $("#geste").children;
    const gestes = [["Déplacer : il marche, puis il court", 3.2], ["Cliquer : il donne un coup de patte", 1.8], ["Glisser : il s'agrippe et se balance", 2.4], ["Faire défiler : il roule en boule", 1.8], ["Secouer : il en voit des étoiles", 4.8]];
    const total = gestes.reduce((s, g) => s + g[1], 0); let t = 1, etape = -1, clic = 0;
    CC.animer($("#gestes"), (x, l, h, dt) => {
      const s = Math.min(l / 430, h / 250); t = (t + dt) % total;
      let u = t, i = 0; while (u > gestes[i][1]) u -= gestes[i++][1];
      const e = { x: l * 0.62, y: h * 0.6, bas: false, molette: 0, gauche: 0, haut: 0, droite: l, basEcran: h };
      const nouveau = i !== etape; if (nouveau) { etape = i; for (let k = 0; k < etapes.length; k++) etapes[k].classList.toggle("actif", k === i); }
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
    let animal = CC.trouver("lapin"); const a = new CC.Acteur(animal); a.avancer(0.3);
    const p = CC.animer($("#choisi"), (x, l, h, dt) => {
      if (a.finie) a.jouer("assis"); a.avancer(dt); const e = Math.min(l / 200, h / 185) * 0.92; x.translate(l / 2, h * 0.74); x.scale(e, e);
      CC.peindre(x, CC.construire(a.animal, a.pose, a.cap, { temps: a.temps }));
    });
    CC.choix($("#mini"), CC.animaux, animal, n => { a.animal = n; if (!CC.immobile()) a.jouer("bond", true); else a.avancer(0); $("#nom").textContent = n.nom; p.redessiner(); });
  }

  /* Scène 3 : le centre du repère touche la cible */
  {
    const jeu = new CC.Comportement(CC.trouver("panda")); let t = 0, onde = 9, x0 = 0, y0 = 0, n = 0;
    CC.animer($("#cible"), (x, l, h, dt) => {
      const cibles = [[0.32, 0.4], [0.74, 0.38], [0.54, 0.76]], s = Math.min(l / 430, h / 250); t += dt; onde += dt;
      const i = Math.floor(t / 2.2), u = (t % 2.2) / 2.2, A = cibles[i % 3], B = cibles[(i + 1) % 3], k = Math.min(1, u / 0.42), q = k * k * (3 - 2 * k);
      const mx = l * (A[0] + (B[0] - A[0]) * q), my = h * (A[1] + (B[1] - A[1]) * q), clic = u > 0.62 && n !== i;
      if (clic) { n = i; onde = 0; x0 = l * B[0]; y0 = h * B[1]; }
      for (const c of cibles) { // une étoile, avec une croix fine en son centre
        const cx = l * c[0], cy = h * c[1]; x.fillStyle = "#fff3d0"; x.beginPath(); for (let q = 0; q < 10; q++) { const g = q % 2 ? 14 : 29, w = q * Math.PI / 5 - Math.PI / 2; x.lineTo(cx + g * Math.cos(w), cy + g * Math.sin(w)); } x.closePath(); x.lineJoin = "round"; x.lineWidth = 7; x.strokeStyle = "#fff3d0"; x.stroke(); x.fill();
        x.strokeStyle = "#2c1f4a"; x.lineWidth = 1.5; x.beginPath(); x.moveTo(cx - 9, cy); x.lineTo(cx + 9, cy); x.moveTo(cx, cy - 9); x.lineTo(cx, cy + 9); x.stroke();
      }
      const e = { x: mx, y: my, bas: false, molette: 0, clicG: clic, gauche: 0, haut: 0, droite: l, basEcran: h };
      if (dt) jeu.pas(dt, e, s * 0.95); else if (!jeu.pret) for (let j = 0; j < 40; j++) jeu.pas(0.016, e, s * 0.95);
      x.save(); x.translate(jeu.x, jeu.y); x.scale(s * 0.95, s * 0.95); CC.peindre(x, jeu.image()); x.restore();
      if (onde < 0.6) { x.strokeStyle = "#2c1f4a"; x.globalAlpha = 1 - onde / 0.6; x.lineWidth = 3; x.beginPath(); x.arc(x0, y0, 8 + onde * 70, 0, 7); x.stroke(); x.globalAlpha = 1; }
      x.translate(mx, my); CC.patte(x, 1.25); x.fillStyle = "#2c1f4a"; x.beginPath(); x.arc(0, 0, 2, 0, 7); x.fill();
    });
  }

  /* Scène 4 : sieste et pause fonctionnent vraiment */
  {
    const a = new CC.Acteur(CC.trouver("teckel")); a.avancer(0.3); let alpha = 1; const marche = $("#marche"), sieste = $("#sieste");
    const p = CC.animer($("#pause"), (x, l, h, dt) => {
      alpha += ((marche.checked ? 1 : 0) - alpha) * (dt ? Math.min(1, dt * 9) : 1);
      a.jouer(sieste.checked ? "dort" : "assis"); a.avancer(dt); if (!dt) a.avancer(1);
      const e = Math.min(l / 230, h / 185); x.translate(l / 2, h * 0.86); x.scale(e, e);
      if (alpha > 0.02) { x.translate(0, (1 - alpha) * 30); CC.peindre(x, CC.construire(a.animal, a.pose, a.cap, { temps: a.temps })); }
      if (alpha < 0.98) { x.globalAlpha = 1 - alpha; x.fillStyle = "#fff"; x.strokeStyle = "#2c1f4a"; x.lineWidth = 3; x.lineJoin = "round"; x.beginPath(); for (const q of [[-14, -78], [-14, -30], [-3, -40], [5, -21], [12, -24], [4, -42], [19, -43]]) x.lineTo(q[0], q[1]); x.closePath(); x.fill(); x.stroke(); }
    });
    marche.addEventListener("change", p.redessiner); sieste.addEventListener("change", p.redessiner);
  }
})();
