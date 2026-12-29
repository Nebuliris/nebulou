/* Vrais sons d'animaux (enregistrements.js, chargé seulement quand on active le son) et sons synthétisés pour le reste.
   Mêmes règles et mêmes recettes que src/Sounds.cs. */
CC.sons = (function () {
  let audio = null, vrais = null, demande = null;
  function synthese(type, h) {
    const R = audio.sampleRate, durees = { ronron: 2.2, patte: 0.12, etourdi: 0.9, ouaf: 0.2, couic: 0.22, tic: 0.3, grr: 0.7 };
    const n = Math.floor((durees[type] || 0.55) * R), b = audio.createBuffer(1, n, R), d = b.getChannelData(0), k = 22050 / R, P = 2 * Math.PI;
    let ph = 0, bas = 0;
    for (let i = 0; i < n; i++) {
      const t = i / n, s = i / R, env = Math.sin(Math.PI * t), bruit = Math.random() * 2 - 1; let f, v;
      switch (type) {
        case "patte": bas += (bruit - bas) * 0.35 * k; v = bas * env * (1 - t); break;
        case "ronron": bas += (bruit - bas) * 0.06 * k; v = bas * 2.2 * env * (0.55 + 0.45 * Math.sin(s * P * 25)); break;
        case "etourdi": f = 520 - 260 * t + 45 * Math.sin(s * 45); ph += P * f / R; v = Math.sin(ph) * 0.45 * env ** 0.6; break;
        case "ouaf": f = h * (330 - 190 * t); ph += P * f / R; bas += (bruit - bas) * 0.3 * k; v = (Math.sin(ph) + 0.6 * Math.sin(2 * ph) + 0.4 * Math.sin(3 * ph) + bas) * 0.42 * (1 - t) ** 1.4 * Math.min(1, t * 25); break;
        case "couic": f = h * (1500 + 700 * Math.sin(Math.PI * t)); ph += P * f / R; v = Math.sin(ph) * 0.3 * env; break;
        case "grr": f = h * (105 - 25 * t); ph += P * f / R; bas += (bruit - bas) * 0.12 * k; v = (Math.sin(ph) + 0.7 * Math.sin(2 * ph) + 0.5 * Math.sin(3 * ph) + bas * 2) * 0.32 * Math.sqrt(env) * (0.6 + 0.4 * Math.sin(s * P * 28)); break;
        case "tic": f = s % 0.1; v = f < 0.012 ? Math.sin(f * P * 1900 * h) * (1 - f / 0.012) * 0.6 : 0; break;
        default: f = h * (480 + 330 * Math.sin(Math.PI * t ** 0.7) - 120 * t); ph += P * f / R; v = (Math.sin(ph) + 0.5 * env * Math.sin(2 * ph) + 0.3 * env * Math.sin(3 * ph)) * 0.45 * env ** 0.6;
      }
      d[i] = Math.max(-1, Math.min(1, v));
    }
    return b;
  }
  function demander() {
    return demande = demande || new Promise(fini => {
      const s = document.createElement("script"); s.src = "js/enregistrements.js";
      s.onload = s.onerror = fini; document.head.append(s); // en cas d'échec, les sons synthétisés prennent le relais
    });
  }
  return {
    actif: false,
    charger(liste) {
      vrais = {};
      for (const nom in liste) {
        const o = Uint8Array.from(atob(liste[nom]), c => c.charCodeAt(0)), e = new Int16Array(o.buffer), b = audio.createBuffer(1, e.length, 22050), d = b.getChannelData(0);
        for (let i = 0; i < e.length; i++) d[i] = e[i] / 32768;
        vrais[nom] = b;
      }
    },
    // À appeler depuis un clic : les navigateurs n'autorisent le son qu'à la suite d'un geste
    activer(oui) { this.actif = oui; if (oui) { audio = audio || new (window.AudioContext || window.webkitAudioContext)(); audio.resume(); demander(); } },
    async jouer(quoi, animal, volume = 0.4) {
      if (!this.actif || !audio) return;
      if (!vrais) await demander();
      const s = audio.createBufferSource(), g = audio.createGain(), voix = quoi === "cri" || quoi === "reveil", vrai = vrais && vrais[voix ? animal.cri.son : quoi];
      s.buffer = vrai || synthese(voix ? animal.cri.type : quoi, animal.cri.hauteur || 1); g.gain.value = quoi === "reveil" ? volume * 0.6 : volume;
      s.connect(g).connect(audio.destination); s.start();
    }
  };
})();
