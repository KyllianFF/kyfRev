// Ce que la page annonce existe : liens internes, ancres, images, feuilles, modules. Et la CSP n'est contournée nulle part.
// Dossier contrôlé : SITE_DOSSIER (la copie de tools/site.ps1), sinon les sources.
import assert from "node:assert/strict";
import { existsSync, readdirSync, readFileSync, statSync } from "node:fs";
import { dirname, join, relative, resolve } from "node:path";
import { test } from "node:test";
import { fileURLToPath } from "node:url";

const dossier = resolve(process.env.SITE_DOSSIER ?? join(dirname(fileURLToPath(import.meta.url)), ".."));
const SITE = "https://kyllianff.github.io/kyfRev/";
const fichiers = readdirSync(dossier, { recursive: true })
  .map((nom) => nom.replaceAll("\\", "/"))
  .filter((nom) => !nom.startsWith("essais") && statSync(join(dossier, nom)).isFile());
const lire = (nom) => readFileSync(join(dossier, nom), "utf8");
const pages = fichiers.filter((nom) => nom.endsWith(".html"));
const ancres = (page) => new Set([...lire(page).matchAll(/\sid="([^"]+)"/g)].map((m) => m[1]));

/** Le fichier que désigne une adresse vue depuis une page, ou rien si elle sort du site. */
function cible(page, adresse) {
  const base = page === "404.html" ? SITE : new URL(page, SITE);
  const url = new URL(adresse.replaceAll("&amp;", "&"), base);
  if (!url.href.startsWith(SITE)) return null;
  const chemin = decodeURIComponent(url.pathname.slice(new URL(SITE).pathname.length));
  return { fichier: chemin === "" || chemin.endsWith("/") ? `${chemin}index.html` : chemin, ancre: url.hash.slice(1) };
}

test("le site a ses pages", () => {
  for (const nom of ["index.html", "404.html", "confidentialite/index.html", "robots.txt", "sitemap.xml"]) assert.ok(fichiers.includes(nom), nom);
});

for (const page of pages) {
  test(`${page} : chaque adresse interne existe`, () => {
    const html = lire(page).replace(/<base [^>]*>/, "");
    const adresses = [...html.matchAll(/\s(?:href|src)="([^"]*)"/g)].map((m) => m[1]);
    for (const m of html.matchAll(/\ssrcset="([^"]*)"/g)) adresses.push(...m[1].split(",").map((s) => s.trim().split(/\s+/)[0]));
    for (const m of html.matchAll(/content="(https:\/\/kyllianff\.github\.io\/[^"]*)"/g)) adresses.push(m[1]);
    for (const adresse of adresses) {
      if (adresse === "") {
        assert.match(html, /data-boutique href="" hidden/, "seul le lien vers le Microsoft Store, masqué, peut être vide");
        continue;
      }
      assert.ok(!adresse.startsWith("/"), `${adresse} : chemin absolu, cassé sous /kyfRev/`);
      const but = cible(page, adresse);
      if (!but) continue;
      assert.ok(existsSync(join(dossier, but.fichier)) && fichiers.includes(but.fichier), `${adresse} : ${but.fichier} manque`);
      if (but.ancre) assert.ok(ancres(but.fichier).has(but.ancre), `${adresse} : ancre absente`);
    }
  });

  test(`${page} : rien en ligne, rien d'ailleurs`, () => {
    const html = lire(page);
    assert.match(html, /http-equiv="Content-Security-Policy" content="default-src 'self';/);
    assert.doesNotMatch(html, /\sstyle="|<style|\son[a-z]+="/);
    for (const [, attributs] of html.matchAll(/<script([^>]*)>/g)) assert.match(attributs, /\ssrc="(?!https?:)|application\/ld\+json/);
    for (const [, adresse] of html.matchAll(/<(?:img|script|link rel="(?:icon|stylesheet|preload)")[^>]*(?:src|href)="(https?:[^"]*)"/g)) assert.fail(`${adresse} vient d'un autre site`);
  });

  test(`${page} : titres dans l'ordre, images décrites et dimensionnées, identifiants uniques`, () => {
    const html = lire(page);
    const niveaux = [...html.matchAll(/<h([1-6])[ >]/g)].map((m) => Number(m[1]));
    assert.equal(niveaux.filter((n) => n === 1).length, 1);
    niveaux.reduce((avant, n) => (assert.ok(n <= avant + 1, `h${avant} suivi de h${n}`), n));
    for (const [image] of html.matchAll(/<img[^>]*>/g)) assert.match(image, /(?=.*\salt=")(?=.*\swidth=")(?=.*\sheight=")/, image);
    const ids = [...html.matchAll(/\sid="([^"]+)"/g)].map((m) => m[1]);
    assert.equal(new Set(ids).size, ids.length);
  });
}

test("feuilles et modules : chaque fichier nommé existe", () => {
  for (const nom of fichiers.filter((f) => /\.(css|js)$/.test(f))) {
    const texte = lire(nom);
    const nommes = [...texte.matchAll(/url\("([^"]+)"\)|from "(\.[^"]+)"/g)].map((m) => m[1] ?? m[2]);
    for (const autre of nommes) assert.ok(existsSync(join(dossier, dirname(nom), autre)), `${nom} : ${autre} manque`);
    assert.doesNotMatch(texte, /innerHTML|insertAdjacentHTML|outerHTML|document\.write|\beval\(/, nom);
  }
});

test("les données JSON-LD se lisent, et disent la même version que la page", () => {
  const html = lire("index.html");
  const donnees = JSON.parse(/<script type="application\/ld\+json">([\s\S]*?)<\/script>/.exec(html)[1]);
  assert.equal(donnees["@type"], "SoftwareApplication");
  assert.equal(donnees.aggregateRating, undefined);
  for (const [, version] of html.matchAll(/data-p="version">([^<]+)</g)) assert.equal(version, donnees.softwareVersion);
  for (const [, adresse] of html.matchAll(/data-p-href="installateur" href="([^"]+)"/g)) assert.equal(adresse, donnees.downloadUrl);
});

test("le plan du site ne cite que des pages qui existent", () => {
  for (const [, adresse] of lire("sitemap.xml").matchAll(/<loc>([^<]+)<\/loc>/g)) {
    const but = cible("index.html", adresse);
    assert.ok(but && fichiers.includes(but.fichier), `${relative(SITE, adresse)} manque`);
  }
});
