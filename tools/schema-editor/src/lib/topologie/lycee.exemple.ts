// Le réseau du lycée des planches 34 et 35, pour les essais : un routeur, un cœur, deux switchs d'étage en trunk, deux
// postes, une borne Wi-Fi. Le diagnostic n'en dit rien (sauf ce qui manque).

import { lireSchema } from "./format";
import type { Schema } from "./modele";

export const LYCEE = `{
  "format": 2, "id": "s_lycee", "titre": "Réseau du lycée", "vue": "physique",
  "vlans": [
    {"id": "v_10", "numero": 10, "nom": "ADMIN", "sousReseaux": []},
    {"id": "v_20", "numero": 20, "nom": "ELEVES", "sousReseaux": ["10.0.20.0/24"]},
    {"id": "v_30", "numero": 30, "nom": "PROFS", "sousReseaux": ["10.0.30.0/24"]},
    {"id": "v_99", "numero": 99, "nom": "GESTION", "sousReseaux": ["10.0.99.0/24"]}
  ],
  "equipements": [
    {"id": "d_rt", "type": "routeur", "nom": "R-Lycée", "position": {"x": 0, "y": 0}, "gestion": {"adresse": "10.0.99.254/24"},
     "interfaces": [{"id": "i_rt", "nom": "g0/0", "adresses": [{"adresse": "10.0.99.254", "prefixe": 24}], "vlan": {"mode": "acces", "acces": 99}}]},
    {"id": "d_coeur", "type": "switch-coeur", "nom": "Cœur", "position": {"x": 300, "y": 0}, "gestion": {"adresse": "10.0.99.1/24"}, "passerelle": "10.0.99.254",
     "interfaces": [
      {"id": "i_c24", "nom": "1/0/24", "vlan": {"mode": "acces", "acces": 99}},
      {"id": "i_c1", "nom": "1/0/1", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
      {"id": "i_c2", "nom": "1/0/2", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
      {"id": "i_v20", "nom": "Vlan20", "nature": "vlan", "genre": "virtuel", "adresses": [{"adresse": "10.0.20.254", "prefixe": 24}]},
      {"id": "i_v30", "nom": "Vlan30", "nature": "vlan", "genre": "virtuel", "adresses": [{"adresse": "10.0.30.254", "prefixe": 24}]}]},
    {"id": "d_sw1", "type": "switch", "nom": "SW-Étage1", "position": {"x": 100, "y": 200}, "gestion": {"adresse": "10.0.99.11/24"}, "passerelle": "10.0.99.254",
     "interfaces": [
      {"id": "i_s1u", "nom": "1/25", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
      {"id": "i_s13", "nom": "1/3", "vlan": {"mode": "acces", "acces": 20}},
      {"id": "i_s18", "nom": "1/8", "vlan": {"mode": "trunk", "natif": 99, "tagues": "20"}}]},
    {"id": "d_sw2", "type": "switch", "nom": "SW-Étage2", "position": {"x": 500, "y": 200}, "gestion": {"adresse": "10.0.99.12/24"}, "passerelle": "10.0.99.254",
     "interfaces": [
      {"id": "i_s2u", "nom": "1/25", "genre": "fibre", "vitesse": 1000, "vlan": {"mode": "trunk", "natif": 99, "tagues": "10,20,30"}},
      {"id": "i_s27", "nom": "1/7", "vlan": {"mode": "acces", "acces": 30}}]},
    {"id": "d_pc1", "type": "pc", "nom": "PC-Accueil", "position": {"x": 0, "y": 400}, "passerelle": "10.0.20.254",
     "interfaces": [{"id": "i_p1", "nom": "eth0", "adresses": [{"adresse": "10.0.20.31", "prefixe": 24}], "vlan": {"mode": "acces", "acces": 20}}]},
    {"id": "d_wifi", "type": "point-acces", "nom": "Wi-Fi Hall", "position": {"x": 200, "y": 400}, "gestion": {"adresse": "10.0.99.41/24"}, "passerelle": "10.0.99.254",
     "interfaces": [{"id": "i_w", "nom": "eth0", "vlan": {"mode": "trunk", "natif": 99, "tagues": "20"}}]},
    {"id": "d_pc2", "type": "pc", "nom": "PC-Prof", "position": {"x": 500, "y": 400}, "passerelle": "10.0.30.254",
     "interfaces": [{"id": "i_p2", "nom": "eth0", "adresses": [{"adresse": "10.0.30.21", "prefixe": 24}], "vlan": {"mode": "acces", "acces": 30}}]}
  ],
  "liens": [
    {"id": "l_rt", "a": {"equipement": "d_rt", "interface": "i_rt"}, "b": {"equipement": "d_coeur", "interface": "i_c24"}, "support": "cuivre", "points": []},
    {"id": "l_e1", "a": {"equipement": "d_coeur", "interface": "i_c1"}, "b": {"equipement": "d_sw1", "interface": "i_s1u"}, "support": "fibre-multimode", "points": []},
    {"id": "l_e2", "a": {"equipement": "d_coeur", "interface": "i_c2"}, "b": {"equipement": "d_sw2", "interface": "i_s2u"}, "support": "fibre-multimode", "points": []},
    {"id": "l_pc1", "a": {"equipement": "d_sw1", "interface": "i_s13"}, "b": {"equipement": "d_pc1", "interface": "i_p1"}, "support": "cuivre", "points": []},
    {"id": "l_wifi", "a": {"equipement": "d_sw1", "interface": "i_s18"}, "b": {"equipement": "d_wifi", "interface": "i_w"}, "support": "cuivre", "points": []},
    {"id": "l_pc2", "a": {"equipement": "d_sw2", "interface": "i_s27"}, "b": {"equipement": "d_pc2", "interface": "i_p2"}, "support": "cuivre", "points": []}
  ]
}`;

export const lycee = (): Schema => lireSchema(LYCEE).schema;
