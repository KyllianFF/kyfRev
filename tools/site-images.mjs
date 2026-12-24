// Les images du site, faites des captures du README, sans rien installer : Edge, sans fenêtre, les redimensionne et les écrit
// en WebP, puis dessine l'image de partage (1200 × 630). À relancer quand une capture change :
//   node tools/site-images.mjs
import { spawn } from "node:child_process";
import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const RACINE = fileURLToPath(new URL("..", import.meta.url));
const CAPTURES = join(RACINE, "docs", "captures", "readme");
const SORTIE = join(RACINE, "site", "images");
const VUES = ["aujourdhui", "reviser", "ecrire", "fiche", "carnet", "panne"];
const LARGEURS = [1600, 800];

const edge = [process.env["ProgramFiles(x86)"], process.env.ProgramFiles]
  .filter(Boolean)
  .map((d) => join(d, "Microsoft", "Edge", "Application", "msedge.exe"))
  .find(existsSync);
if (!edge) throw new Error("Microsoft Edge est introuvable.");

const profil = mkdtempSync(join(tmpdir(), "kyfrev-site-"));
const processus = spawn(edge, ["--headless=new", "--disable-gpu", "--no-first-run", "--remote-debugging-port=0", `--user-data-dir=${profil}`, "about:blank"], { stdio: ["ignore", "ignore", "pipe"] });
const adresse = await new Promise((trouve, echec) => {
  let lu = "";
  processus.stderr.on("data", (bout) => {
    lu += bout;
    const vu = /DevTools listening on ws:\/\/([^/]+)\//.exec(lu);
    if (vu) trouve(vu[1]);
  });
  processus.on("exit", () => echec(new Error("Edge s'est arrêté.")));
});
const [page] = (await (await fetch(`http://${adresse}/json/list`)).json()).filter((cible) => cible.type === "page");
const prise = new WebSocket(page.webSocketDebuggerUrl);
await new Promise((ouverte) => prise.addEventListener("open", ouverte, { once: true }));
let numero = 0;
const attentes = new Map();
prise.addEventListener("message", ({ data }) => {
  const message = JSON.parse(data);
  if (message.error) attentes.get(message.id)?.echec(new Error(message.error.message));
  else attentes.get(message.id)?.fini(message.result);
  attentes.delete(message.id);
});
const demander = (method, params = {}) =>
  new Promise((fini, echec) => {
    attentes.set(++numero, { fini, echec });
    prise.send(JSON.stringify({ id: numero, method, params }));
  });
const calculer = async (expression) => {
  const { result, exceptionDetails } = await demander("Runtime.evaluate", { expression, awaitPromise: true, returnByValue: true });
  if (exceptionDetails) throw new Error(exceptionDetails.exception?.description ?? exceptionDetails.text);
  return result.value;
};
const enDonnees = (fichier, type) => `data:${type};base64,${readFileSync(fichier).toString("base64")}`;

try {
  for (const vue of VUES) {
    for (const theme of ["clair", "sombre"]) {
      const source = enDonnees(join(CAPTURES, `${vue}-${theme}.png`), "image/png");
      for (const largeur of LARGEURS) {
        const webp = await calculer(`(async () => {
          const image = new Image(); image.src = ${JSON.stringify(source)}; await image.decode();
          const toile = document.createElement("canvas");
          toile.width = ${largeur}; toile.height = Math.round(image.naturalHeight * ${largeur} / image.naturalWidth);
          const trait = toile.getContext("2d"); trait.imageSmoothingQuality = "high";
          trait.drawImage(image, 0, 0, toile.width, toile.height);
          return toile.toDataURL("image/webp", 0.86).split(",")[1];
        })()`);
        writeFileSync(join(SORTIE, `${vue}-${theme}-${largeur}.webp`), Buffer.from(webp, "base64"));
      }
    }
  }

  const police = (nom) => enDonnees(join(RACINE, "site", "polices", `${nom}.woff2`), "font/woff2");
  const partage = `<!DOCTYPE html><html lang="fr"><meta charset="utf-8"><style>
    @font-face { font-family: A; src: url(${police("AtkinsonHyperlegibleNext-Regular")}); font-weight: 400; }
    @font-face { font-family: A; src: url(${police("AtkinsonHyperlegibleNext-Bold")}); font-weight: 700; }
    @font-face { font-family: M; src: url(${police("AtkinsonHyperlegibleMono-Regular")}); }
    * { box-sizing: border-box; margin: 0; }
    body { position: relative; width: 1200px; height: 630px; overflow: hidden; background: #0f1115; color: #e6e9ef; font-family: A; }
    .texte { position: absolute; left: 64px; top: 56px; width: 520px; }
    .marque { display: flex; align-items: center; gap: 16px; font-size: 40px; font-weight: 700; }
    .marque img { width: 64px; } .marque b { color: #60a5fa; }
    h1 { margin-top: 44px; font-size: 62px; line-height: 1.06; letter-spacing: -0.02em; }
    p { margin-top: 24px; font-size: 27px; line-height: 1.4; color: #a3acba; }
    .capture { position: absolute; left: 640px; top: 72px; width: 860px; border-radius: 12px; border: 1px solid #262b36; }
    .regle { position: absolute; left: 0; right: 0; bottom: 0; height: 124px; background: #161920; border-top: 1px solid #262b36; }
    .regle i { position: absolute; top: 0; width: 1px; height: 12px; background: #6b7586; }
    .regle span { position: absolute; top: 28px; width: 28px; height: 28px; margin-left: -14px; border-radius: 50%; border: 3px solid #6b7586; background: #161920; }
    .regle span.fait { background: #3b82f6; border-color: #3b82f6; }
    .regle em { position: absolute; top: 68px; width: 60px; margin-left: -30px; text-align: center; font: 22px M; color: #e6e9ef; }
  </style><body><div class="texte"><div class="marque"><img src="${enDonnees(join(RACINE, "assets", "icon", "kyfrev.svg"), "image/svg+xml")}"><span>kyf<b>Rev</b></span></div>
    <h1>Écrivez vos fiches, kyfRev vous dit quand les revoir</h1><p>Application Windows gratuite et libre</p></div>
    <img class="capture" src="${enDonnees(join(CAPTURES, "reviser-sombre.png"), "image/png")}">
    <div class="regle">${Array.from({ length: 58 }, (_, j) => `<i style="left:${64 + j * 19.5}px"></i>`).join("")}${[0, 1, 4, 11, 25, 55].map((j, n) => `<span class="${n < 3 ? "fait" : ""}" style="left:${64 + j * 19.5}px"></span>${n === 1 ? "" : `<em style="left:${64 + j * 19.5}px">J${[0, 1, 3, 7, 14, 30][n]}</em>`}`).join("")}</div></body></html>`;
  await demander("Emulation.setDeviceMetricsOverride", { width: 1200, height: 630, deviceScaleFactor: 1, mobile: false });
  await calculer(`(async () => { document.open(); document.write(${JSON.stringify(partage)}); document.close(); await document.fonts.load("700 20px A"); await document.fonts.load("20px A"); await document.fonts.load("20px M"); await Promise.all([...document.images].map((i) => i.decode())); })()`);
  const { data } = await demander("Page.captureScreenshot", { format: "png" });
  writeFileSync(join(SORTIE, "partage.png"), Buffer.from(data, "base64"));

  // Le favicon.ico ne garde de l'icône que ses petites tailles : 16, 32 et 48 px.
  const ico = readFileSync(join(RACINE, "assets", "icon", "kyfrev.ico"));
  const petites = Array.from({ length: ico.readUInt16LE(4) }, (_, n) => ico.subarray(6 + 16 * n, 22 + 16 * n)).filter((e) => [16, 32, 48].includes(e[0]));
  const entete = Buffer.from(ico.subarray(0, 6));
  entete.writeUInt16LE(petites.length, 4);
  let place = 6 + 16 * petites.length;
  const entrees = petites.map((e) => {
    const copie = Buffer.from(e);
    copie.writeUInt32LE(place, 12);
    place += e.readUInt32LE(8);
    return copie;
  });
  const dessins = petites.map((e) => ico.subarray(e.readUInt32LE(12), e.readUInt32LE(12) + e.readUInt32LE(8)));
  writeFileSync(join(RACINE, "site", "favicon.ico"), Buffer.concat([entete, ...entrees, ...dessins]));
} finally {
  await demander("Browser.close").catch(() => processus.kill());
  await new Promise((fini) => (processus.exitCode === null ? processus.once("exit", fini) : fini()));
  rmSync(profil, { recursive: true, force: true, maxRetries: 5, retryDelay: 300 });
}
