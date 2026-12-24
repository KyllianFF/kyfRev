// Le petit réseau de la simulation : des noms et des adresses inventés, ceux de la capture « Réseau du siège ».

export const SCHEMA = {
  source: "internet",
  equipements: [
    { id: "internet", nom: "Internet", genre: "globe", x: 220, y: 34 },
    { id: "fw1", nom: "FW-1", genre: "parefeu", x: 120, y: 128 },
    { id: "fw2", nom: "FW-2", genre: "parefeu", x: 320, y: 128 },
    { id: "coeur", nom: "SW-Core", genre: "commutateur", x: 220, y: 222 },
    { id: "serveurs", nom: "SW-Serveurs", genre: "commutateur", x: 118, y: 318 },
    { id: "etage", nom: "SW-Etage1", genre: "commutateur", x: 322, y: 318 },
    { id: "web", nom: "SRV-Web", genre: "serveur", x: 58, y: 412 },
    { id: "fichiers", nom: "SRV-Fichiers", genre: "serveur", x: 166, y: 412 },
    { id: "poste", nom: "PC-101", genre: "poste", x: 274, y: 412 },
    { id: "borne", nom: "Borne-Etage1", genre: "borne", x: 382, y: 412 },
  ],
  liens: [
    { id: "i-fw1", a: "internet", b: "fw1" },
    { id: "i-fw2", a: "internet", b: "fw2" },
    { id: "fw1-fw2", a: "fw1", b: "fw2" },
    { id: "fw1-coeur", a: "fw1", b: "coeur" },
    { id: "fw2-coeur", a: "fw2", b: "coeur" },
    { id: "c-serveurs", a: "coeur", b: "serveurs" },
    { id: "c-etage", a: "coeur", b: "etage" },
    { id: "c-web", a: "serveurs", b: "web" },
    { id: "c-fichiers", a: "serveurs", b: "fichiers" },
    { id: "c-poste", a: "etage", b: "poste" },
    { id: "c-borne", a: "etage", b: "borne" },
  ],
};
