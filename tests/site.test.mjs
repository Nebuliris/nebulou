// Le site doit rester statique, sans lien cassé ni ressource extérieure.
import { test } from "node:test";
import assert from "node:assert/strict";
import { existsSync, readdirSync, readFileSync } from "node:fs";

const site = new URL("../site/", import.meta.url), lire = f => readFileSync(new URL(f, site), "utf8");
const pages = readdirSync(site).filter(f => f.endsWith(".html"));

test("les liens internes mènent quelque part", () => {
  assert.equal(pages.length, 5);
  for (const page of pages) for (const [, url] of lire(page).matchAll(/(?:href|src)="([^"]+)"/g)) {
    if (/^https:/.test(url)) continue;
    const [chemin, ancre] = url.split("#"), cible = chemin || page;
    assert.ok(existsSync(new URL(cible, site)), `${page} : ${url}`);
    if (ancre) assert.ok(lire(cible).includes(`id="${ancre}"`), `${page} : ${url}`);
  }
});

test("aucune ressource extérieure, aucun stockage", () => {
  for (const page of pages) assert.doesNotMatch(lire(page), /(?:src="|<link[^>]+href=")(?:https?:)?\/\//, page);
  assert.doesNotMatch(lire("css/site.css"), /url\(["']?(?:https?:)?\/\//);
  for (const f of readdirSync(new URL("js/", site))) assert.doesNotMatch(lire("js/" + f), /document\.cookie|localStorage|sessionStorage|sendBeacon|XMLHttpRequest|\bfetch\(/, f);
});

test("chaque animal est téléchargeable, à l'identique", () => {
  const source = new URL("../animaux/", import.meta.url), fichiers = readdirSync(source);
  assert.equal(fichiers.length, 16);
  for (const f of fichiers) assert.equal(lire("animaux/" + f), readFileSync(new URL(f, source), "utf8"), f);
});

test("chaque vrai cri existe, est crédité et arrive intact sur le site", () => {
  const racine = new URL("../", import.meta.url), credits = readFileSync(new URL("sons/CREDITS.md", racine), "utf8");
  let recus; new Function("CC", lire("js/enregistrements.js"))({ sons: { charger: l => { recus = l; } } });
  const utilises = readdirSync(new URL("animaux/", racine)).map(f => JSON.parse(readFileSync(new URL("animaux/" + f, racine), "utf8")).cri.son).filter(Boolean);
  assert.deepEqual([...utilises, "ronron"].sort(), Object.keys(recus).sort());
  for (const nom in recus) {
    const wav = readFileSync(new URL(`sons/${nom}.wav`, racine));
    assert.ok(credits.includes(`\`${nom}.wav\``), nom);
    assert.deepEqual([wav.readUInt16LE(22), wav.readUInt32LE(24), wav.readUInt16LE(34), wav.toString("latin1", 36, 40)], [1, 22050, 16, "data"], nom);
    assert.ok(wav.subarray(44).equals(Buffer.from(recus[nom], "base64")), nom);
  }
});
