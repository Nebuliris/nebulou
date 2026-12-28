/* Sons synthétisés dans le navigateur, avec les mêmes recettes que src/Sounds.cs : aucun fichier audio. */
CC.sons = (function () {
  let audio = null;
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
  return {
    actif: false,
    // À appeler depuis un clic : les navigateurs n'autorisent le son qu'à la suite d'un geste
    activer(oui) { this.actif = oui; if (oui) { audio = audio || new (window.AudioContext || window.webkitAudioContext)(); audio.resume(); } },
    jouer(quoi, animal, volume = 0.4) {
      if (!this.actif || !audio) return;
      const s = audio.createBufferSource(), g = audio.createGain(), voix = quoi === "cri" || quoi === "reveil";
      s.buffer = synthese(voix ? animal.cri.type : quoi, animal.cri.hauteur || 1); g.gain.value = quoi === "reveil" ? volume * 0.6 : volume;
      s.connect(g).connect(audio.destination); s.start();
    }
  };
})();
