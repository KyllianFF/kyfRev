// Un petit serveur local, sans paquet, qui montre le site sous /kyfRev/ comme GitHub Pages :
//   node site/essais/serveur.mjs [dossier] [port]
import { createReadStream, existsSync, statSync } from "node:fs";
import { createServer } from "node:http";
import { extname, join, normalize, resolve, sep } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const TYPES = {
  ".html": "text/html; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".js": "text/javascript; charset=utf-8",
  ".svg": "image/svg+xml",
  ".png": "image/png",
  ".webp": "image/webp",
  ".ico": "image/x-icon",
  ".woff2": "font/woff2",
  ".txt": "text/plain; charset=utf-8",
  ".xml": "application/xml; charset=utf-8",
};
const PREFIXE = "/kyfRev/";

export function servir(dossier, port = 0) {
  const racine = resolve(dossier);
  const serveur = createServer((demande, reponse) => {
    const chemin = decodeURIComponent(new URL(demande.url, "http://localhost").pathname);
    if (chemin === "/" || chemin === "/kyfRev") {
      reponse.writeHead(302, { location: PREFIXE }).end();
      return;
    }
    let fichier = chemin.startsWith(PREFIXE) ? normalize(join(racine, chemin.slice(PREFIXE.length))) : "";
    if (fichier !== racine && !fichier.startsWith(racine + sep)) fichier = "";
    if (fichier && existsSync(fichier) && statSync(fichier).isDirectory()) fichier = join(fichier, "index.html");
    const trouve = fichier !== "" && existsSync(fichier);
    const envoye = trouve ? fichier : join(racine, "404.html");
    reponse.writeHead(trouve ? 200 : 404, { "content-type": TYPES[extname(envoye)] ?? "application/octet-stream", "cache-control": "no-store" });
    createReadStream(envoye).pipe(reponse);
  });
  return new Promise((pret) => serveur.listen(port, "127.0.0.1", () => pret(serveur)));
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const dossier = process.argv[2] ?? fileURLToPath(new URL("..", import.meta.url));
  const serveur = await servir(dossier, Number(process.argv[3] ?? 8080));
  console.log(`${dossier}\nhttp://localhost:${serveur.address().port}${PREFIXE}   (Ctrl+C pour arrêter)`);
}
