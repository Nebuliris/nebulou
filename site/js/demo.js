(function () {
  const $ = s => document.querySelector(s), terrain = $("#terrain"), canvas = $("#jeu");
  const jeu = new CC.Comportement(CC.trouver(new URLSearchParams(location.search).get("animal"))); window.demo = jeu;
  const m = { x: null, y: 0, bas: false, clics: [], molette: 0, voix: false, tactile: false }; let force = null, L = 0, H = 0, attrapees = 0, dehors = true;
  jeu.son = q => CC.sons.jouer(q, jeu.animal);
  const pelote = { la: false, x: 0, y: 0, vx: 0, vy: 0, angle: 0, prise: false, fin: 0 }, R = 21;

  const place = e => { const r = canvas.getBoundingClientRect(); m.x = e.clientX - r.left; m.y = e.clientY - r.top; m.tactile = e.pointerType !== "mouse"; dehors = false; };
  terrain.addEventListener("pointermove", place);
  terrain.addEventListener("pointerdown", e => {
    place(e); e.preventDefault(); try { terrain.setPointerCapture(e.pointerId); } catch (x) { /* pointeur déjà parti */ }
    if (pelote.la && !pelote.fin && Math.hypot(m.x - pelote.x, m.y - pelote.y) < R * 2) { pelote.prise = true; return; }
    force = null; if (e.button === 0) m.bas = true; m.clics.push(e.button);
  });
  const lacher = () => { m.bas = false; pelote.prise = false; };
  terrain.addEventListener("pointerup", lacher); terrain.addEventListener("pointercancel", lacher);
  terrain.addEventListener("pointerleave", e => { if (e.pointerType === "mouse") dehors = true; });
  terrain.addEventListener("contextmenu", e => e.preventDefault());
  terrain.addEventListener("wheel", e => { m.molette -= Math.sign(e.deltaY); }, { passive: true });
  addEventListener("keydown", e => { if (/^AudioVolume/.test(e.key)) m.voix = true; });

  function lancer() {
    const g = Math.random() < 0.5; Object.assign(pelote, { la: true, prise: false, fin: 0, x: g ? R : L - R, y: H * 0.45, vx: (g ? 1 : -1) * (320 + Math.random() * 260), vy: -160 - Math.random() * 160 });
  }
  function bouger(dt) {
    const p = pelote, sol = H - 34;
    if (p.prise) { p.vx = p.vx * 0.7 + (m.x - p.x) / Math.max(dt, 0.008) * 0.3; p.vy = p.vy * 0.7 + (m.y - p.y) / Math.max(dt, 0.008) * 0.3; p.x = m.x; p.y = Math.min(m.y, sol - R); return; }
    if (p.fin) { p.fin -= dt; if (p.fin <= 0) p.la = false; return; }
    p.vx = Math.max(-1400, Math.min(1400, p.vx)); p.vy = Math.min(1600, p.vy + 900 * dt); p.x += p.vx * dt; p.y += p.vy * dt; p.angle += p.vx * dt / R;
    if (p.y > sol - R) { p.y = sol - R; p.vy *= -0.55; if (Math.abs(p.vy) < 40) p.vy = 0; p.vx *= Math.exp(-0.9 * dt * (p.vy ? 6 : 1)); }
    if (p.x < R || p.x > L - R) { p.x = Math.max(R, Math.min(L - R, p.x)); p.vx *= -0.8; }
    if (p.y < R) { p.y = R; p.vy = Math.abs(p.vy); }
  }

  CC.animer(canvas, (x, l, h, dt) => {
    L = l; H = h; const s = Math.max(0.95, Math.min(1.5, l / 720));
    if (m.x === null) { m.x = l * 0.56; m.y = h * 0.68; }
    const e = { x: Math.min(l, Math.max(0, m.x)), y: Math.min(h, Math.max(0, m.y)), bas: m.bas, molette: m.molette, volume: m.voix, gauche: 0, haut: 0, droite: l, basEcran: h };
    for (const c of m.clics) e[["clicG", "clicM", "clicD"][c] || "clicG"] = true;
    if (dt) { m.clics.length = 0; m.molette = 0; m.voix = false; }
    const chasse = pelote.la && !pelote.fin && !pelote.prise;
    if (force) {
      force.t -= dt; const u = force.t;
      if (force.id === "accroche") { e.bas = u > 0.05; e.x += Math.sin((1.8 - u) * 5) * 90 * s; e.y -= Math.sin(Math.PI * u / 1.8) * 60 * s; }
      if (force.id === "attente") e.attente = true;
      if (u <= 0) force = null;
    } else if (chasse) { e.x = pelote.x; e.y = pelote.y - 6; e.bas = false; }
    if (dt) {
      if (pelote.la) bouger(dt);
      const id = jeu.acteur.id;
      jeu.pas(dt, e, s);
      if (chasse && id !== "bond" && Math.hypot(pelote.x - jeu.x, pelote.y + R - jeu.y) < 78 * s && Math.abs(pelote.vy) < 260) {
        jeu.acteur.jouer("bond", true); jeu.acteur.capCible = pelote.x > jeu.x ? 45 : 135;
        if (Math.random() < 0.55) { pelote.fin = 1.3; attrapees++; $("#score").textContent = attrapees + (attrapees > 1 ? " pelotes attrapées" : " pelote attrapée"); jeu.sonner("cri"); }
        else { pelote.vx = Math.sign(pelote.x - jeu.x || 1) * (300 + Math.random() * 240); pelote.vy = -280 - Math.random() * 160; jeu.sonner("patte"); }
      }
    } else if (!jeu.pret) for (let k = 0; k < 40; k++) jeu.pas(0.016, e, s);
    const boule = () => {
      if (!pelote.la) return; const k = pelote.fin ? Math.min(1, pelote.fin / 0.3) : 1, sol = h - 34;
      const pres = k * Math.max(0, 1 - (sol - R - pelote.y) / 220); // l'ombre s'efface quand la pelote monte
      x.fillStyle = `rgba(0,0,0,${0.16 * pres})`; x.beginPath(); x.ellipse(pelote.x, sol, R * 0.95, 5, 0, 0, 7); x.fill(); x.save(); x.translate(pelote.x, pelote.y); CC.pelote(x, R * k, pelote.angle); x.restore();
    };
    if (pelote.y + R < jeu.y) boule();
    x.save(); x.translate(jeu.x, jeu.y); x.scale(s, s); CC.peindre(x, jeu.image({ volume: 0.55 })); x.restore();
    if (pelote.y + R >= jeu.y) boule();
    if (!(m.tactile && !m.bas) && !(dehors && !force)) { x.translate(force ? e.x : m.x, force ? e.y : m.y); CC.patte(x, 1.1); }
  }, true); // la démo répond aux gestes du visiteur : elle reste jouable même avec les animations réduites

  const reactions = { "patte-gauche": "Clic gauche", "patte-droite": "Clic droit", "deux-pattes": "Clic central", accroche: "Glisser", attente: "Chargement", boule: "Molette", etourdi: "Secouer fort", ronron: "Secouer doucement", dort: "Sieste", miaule: "Volume" };
  for (const id in reactions) {
    const b = document.createElement("button"); b.type = "button"; b.className = "bouton"; b.textContent = reactions[id]; $("#reactions").append(b);
    b.addEventListener("click", () => {
      const a = jeu.acteur; force = null; jeu.repos = 0;
      if (id === "accroche") force = { id, t: 1.8 }; else if (id === "attente") force = { id, t: 2.4 };
      else if (id === "boule") { a.jouer("boule", true); jeu.rouleT = 1.1; jeu.rouleV = 620; }
      else if (id === "dort") { jeu.marche = false; a.jouer("dort"); jeu.repos = 9; jeu.sonner("ronron"); }
      else if (id === "miaule") { a.reagir(id); jeu.sonner("cri"); }
      else if (id.includes("patte")) { a.reagir(id); jeu.sonner("patte"); } else { a.jouer(id, true); jeu.sonner(id); }
    });
  }
  CC.choix($("#animaux"), CC.animaux, jeu.animal, a => { jeu.animal = a; $("#nom").textContent = a.nom; if (jeu.acteur.id !== "accroche") jeu.acteur.jouer("bond", true); });
  $("#nom").textContent = jeu.animal.nom;
  $("#pelote").addEventListener("click", lancer);
  const son = $("#son"); son.addEventListener("click", () => { const o = son.getAttribute("aria-pressed") !== "true"; son.setAttribute("aria-pressed", o); son.textContent = o ? "Son activé" : "Son coupé"; CC.sons.activer(o); if (o) jeu.sonner("cri"); });
})();
