/* Outils communs aux pages : canvas nets, animation seulement quand c'est visible, apparition au défilement. */
(function () {
  const immobile = matchMedia("(prefers-reduced-motion: reduce)");
  CC.immobile = () => immobile.matches;
  CC.trouver = id => CC.animaux.find(a => a.id === id) || CC.animaux[0];
  CC.souris = { x: innerWidth * 0.3, y: innerHeight * 0.4, bouge: false };
  addEventListener("pointermove", e => { CC.souris.x = e.clientX; CC.souris.y = e.clientY; CC.souris.bouge = true; }, { passive: true });

  /* Anime un canvas. dessiner(ctx, largeur, hauteur, dt) est appelé à chaque image visible,
     ou une seule fois si le visiteur préfère les pages immobiles. */
  CC.animer = function (canvas, dessiner, toujours) {
    const x = canvas.getContext("2d"); let visible = false, id = 0, avant = 0, l = 0, h = 0;
    function image(dt) {
      const d = Math.min(devicePixelRatio || 1, 2), W = Math.round(l * d), H = Math.round(h * d);
      if (!W || !H) return;
      if (canvas.width !== W || canvas.height !== H) { canvas.width = W; canvas.height = H; }
      x.setTransform(d, 0, 0, d, 0, 0); x.clearRect(0, 0, l, h); dessiner(x, l, h, dt);
    }
    function boucle(t) {
      id = 0; const dt = (t - avant) / 1000;
      if (dt >= 0.012) { avant = t; image(Math.min(dt, 0.05)); }
      if (visible && (toujours || !CC.immobile())) id = requestAnimationFrame(boucle);
    }
    const relancer = () => { if (!id) { avant = performance.now(); id = requestAnimationFrame(boucle); } image(0); };
    new IntersectionObserver(e => { visible = e[e.length - 1].isIntersecting; if (visible) relancer(); }, { rootMargin: "80px" }).observe(canvas);
    new ResizeObserver(() => { l = canvas.clientWidth; h = canvas.clientHeight; image(0); }).observe(canvas);
    immobile.addEventListener("change", relancer);
    return { redessiner: () => image(0) };
  };

  // Portrait fixe, qui s'anime sur demande (survol, focus ou appui)
  CC.portrait = function (canvas, animal, unites, sol) {
    const a = new CC.Acteur(animal); let actif = false, phase = 0;
    a.avancer(0.3);
    const p = CC.animer(canvas, (x, l, h, dt) => {
      if (dt && actif) {
        phase += dt;
        const e = phase % 7; // marche en rond, puis quelques réactions
        if (e < 3.2) { a.jouer("marche"); a.capCible = (45 + Math.floor(e / 0.4) * 45) % 360; }
        else if (e < 4.4) a.jouer("boule"); else if (e < 5.4) a.jouer("bond"); else { a.jouer("assis"); a.capCible = 45; if (e < 5.45) a.reagir("miaule"); }
      } else if (dt) { a.jouer("assis"); a.capCible = 45; }
      a.avancer(dt);
      x.translate(l / 2, h * sol); x.scale(l / unites, l / unites);
      CC.peindre(x, CC.construire(a.animal, a.pose, a.cap, { temps: a.temps }));
    });
    return { activer(o) { if (o && !actif) phase = 0; actif = o; }, get actif() { return actif; }, set animal(n) { a.animal = n; a.avancer(0); p.redessiner(); } };
  };

  // Rangée de petits boutons pour choisir un animal
  CC.choix = function (conteneur, animaux, actuel, choisir) {
    for (const an of animaux) {
      const b = document.createElement("button"), c = document.createElement("canvas");
      b.type = "button"; b.title = an.nom; b.setAttribute("aria-label", an.nom); b.setAttribute("aria-pressed", an.id === actuel.id); b.append(c); conteneur.append(b);
      const a = new CC.Acteur(an); a.avancer(0.3); // une image fixe suffit
      new ResizeObserver(() => {
        const d = Math.min(devicePixelRatio || 1, 2), l = c.clientWidth; if (!l) return;
        c.width = c.height = l * d; const x = c.getContext("2d"); x.scale(d, d); x.translate(l / 2, l * 0.9); x.scale(l / 132, l / 132); CC.peindre(x, CC.construire(an, a.pose, 45, { temps: 0.3 }));
      }).observe(c);
      b.addEventListener("click", () => { for (const v of conteneur.children) v.setAttribute("aria-pressed", v === b); choisir(an); });
    }
  };

  // Pelote de laine
  CC.pelote = function (x, r, angle) {
    x.save(); x.fillStyle = "#fff"; x.beginPath(); x.arc(0, 0, r + 2.5, 0, 7); x.fill();
    x.rotate(angle); x.fillStyle = "#4f8f8b"; x.beginPath(); x.arc(0, 0, r, 0, 7); x.fill(); x.clip();
    x.strokeStyle = "#a9d3cd"; x.lineWidth = r * 0.09; x.lineCap = "round";
    for (let i = -2; i <= 2; i++) { x.beginPath(); x.ellipse(i * r * 0.32, 0, r * 0.5, r * 1.05, 0.5, 0, 7); x.stroke(); }
    x.strokeStyle = "#377571"; for (let i = -1; i <= 1; i++) { x.beginPath(); x.ellipse(0, i * r * 0.42, r * 1.1, r * 0.4, -0.5, 0, 7); x.stroke(); }
    x.restore();
  };
  // Repère de clic en forme de patte
  CC.patte = function (x, e, couleur = "#F2674A") {
    const o = [[0, 4.6, 7, 5.8], [-9, -1, 2.9, 3.8], [-3.3, -6.5, 2.9, 3.9], [3.3, -6.5, 2.9, 3.9], [9, -1, 2.9, 3.8]];
    x.save(); x.scale(e, e);
    for (const [g, c] of [[2, "#fff"], [0, couleur]]) { x.fillStyle = c; for (const r of o) { x.beginPath(); x.ellipse(r[0], r[1], r[2] + g, r[3] + g, 0, 0, 7); x.fill(); } }
    x.restore();
  };

  const vus = document.querySelectorAll(".apparait");
  if (vus.length && !CC.immobile()) {
    document.documentElement.classList.add("anime");
    const o = new IntersectionObserver(l => { for (const e of l) if (e.isIntersecting) { e.target.classList.add("vu"); o.unobserve(e.target); } }, { rootMargin: "0px 0px -12% 0px" });
    vus.forEach(v => o.observe(v));
  }
})();
