(function () {
  const noms = { chats: "Chats", chiens: "Chiens", araignees: "Araignées", petits: "Petits animaux", sauvages: "Sauvages" };
  const grille = document.querySelector("#grille"), filtres = document.querySelector("#filtres"), compte = document.querySelector("#compte"), cartes = [];
  for (const a of CC.animaux) {
    const li = document.createElement("li"); li.className = "carte";
    li.innerHTML = `<button type="button" class="portrait ${a.famille}" aria-label="Animer : ${a.nom}"><canvas></canvas></button><h2>${a.nom}</h2><div class="actions"><a class="bouton" href="demo.html?animal=${a.id}" aria-label="Essayer : ${a.nom}">Essayer</a><a class="bouton" href="animaux/${a.id}.animal" download aria-label="Télécharger le fichier : ${a.nom}">Fichier</a></div>`;
    grille.append(li); cartes.push([li, a.famille]);
    const p = CC.portrait(li.querySelector("canvas"), a, 185, 0.86), b = li.querySelector("button");
    li.addEventListener("pointerenter", e => { if (e.pointerType === "mouse") p.activer(true); });
    li.addEventListener("pointerleave", e => { if (e.pointerType === "mouse") p.activer(false); });
    b.addEventListener("click", e => { if (e.pointerType !== "mouse") p.activer(!p.actif); });
  }
  const choisir = (famille, bouton) => {
    let n = 0; for (const [li, f] of cartes) { li.hidden = famille !== "tous" && f !== famille; if (!li.hidden) n++; }
    for (const b of filtres.children) b.setAttribute("aria-pressed", b === bouton); compte.textContent = n + (n > 1 ? " animaux affichés" : " animal affiché");
  };
  for (const [id, nom] of [["tous", "Tous"], ...Object.entries(noms)]) {
    const b = document.createElement("button"); b.type = "button"; b.className = "bouton"; b.textContent = nom; b.setAttribute("aria-pressed", id === "tous"); b.addEventListener("click", () => choisir(id, b)); filtres.append(b);
  }
})();
