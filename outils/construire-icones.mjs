// Refait src/icone.png et src/icone.ico à partir de site/logo.svg. À relancer seulement si le logo change. Utilise Edge, sans fenêtre.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { execFileSync } from "node:child_process";
import { fileURLToPath, pathToFileURL } from "node:url";
const racine = path.join(path.dirname(fileURLToPath(import.meta.url)), ".."), travail = fs.mkdtempSync(path.join(os.tmpdir(), "nebulou-icones-"));
const edge = process.env.EDGE || "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe", logo = fs.readFileSync(path.join(racine, "site/logo.svg"), "utf8");
const tailles = [16, 24, 32, 48, 64, 256];
// Une seule capture contient toutes les tailles : chacune est lue dans la page elle-même
fs.writeFileSync(path.join(travail, "page.html"), `<pre id="o"></pre><script>
const svg = ${JSON.stringify(logo)}, i = new Image(); i.onload = () => { const r = ${JSON.stringify(tailles)}.map(n => { const c = document.createElement("canvas"); c.width = c.height = n; c.getContext("2d").drawImage(i, 0, 0, n, n); return c.toDataURL("image/png").split(",")[1]; }); document.getElementById("o").textContent = "[" + r.join("|") + "]"; };
i.src = "data:image/svg+xml;base64," + btoa(svg.replace("<svg ", '<svg width="256" height="256" '));</script>`);
const dom = execFileSync(edge, ["--headless=new", "--disable-gpu", "--user-data-dir=" + path.join(travail, "profil"), "--virtual-time-budget=4000", "--dump-dom", pathToFileURL(path.join(travail, "page.html")).href], { encoding: "utf8", stdio: ["ignore", "pipe", "ignore"], maxBuffer: 1 << 25 });
const images = dom.match(/<pre id="o">\[([^\]]+)\]/)[1].split("|").map(x => Buffer.from(x, "base64"));
const tete = Buffer.alloc(6 + 16 * images.length); tete.writeUInt16LE(1, 2); tete.writeUInt16LE(images.length, 4); let pos = tete.length;
images.forEach((im, k) => { const o = 6 + 16 * k; tete[o] = tete[o + 1] = tailles[k] & 255; tete.writeUInt16LE(1, o + 4); tete.writeUInt16LE(32, o + 6); tete.writeUInt32LE(im.length, o + 8); tete.writeUInt32LE(pos, o + 12); pos += im.length; });
fs.writeFileSync(path.join(racine, "src/icone.ico"), Buffer.concat([tete, ...images])); fs.writeFileSync(path.join(racine, "src/icone.png"), images.at(-1));
console.log(images.length + " tailles d'icône");
