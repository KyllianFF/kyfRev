// Un petit fichier Visio de référence (37B), écrit à la main et zippé ici : les essais n'ont pas besoin de Visio.
// « Réseau siège.vsdx » : deux pages au premier plan (Rez-de-chaussée, Étage 1) et un arrière-plan (« Cartouche ») ;
// des formes reconnues (Switch, Router, Wireless access point), deux inconnues (« Catalyst 9300-48P », « Lecteur de
// badges »), leurs données, un conteneur, des connecteurs droit, à angle et courbe, un connecteur sans extrémité, un
// groupe, un texte, un rectangle et une image.

/** CRC-32 d'une archive ZIP. */
function crc32(octets: Uint8Array): number {
  let crc = 0xffffffff;
  for (const octet of octets) {
    crc ^= octet;
    for (let k = 0; k < 8; k++) crc = crc & 1 ? (crc >>> 1) ^ 0xedb88320 : crc >>> 1;
  }
  return (crc ^ 0xffffffff) >>> 0;
}

/** Une archive ZIP de ces entrées, compressées (deflate) ou stockées telles quelles. */
export async function ecrireZip(entrees: [string, Uint8Array | string][], compresser = true): Promise<Uint8Array> {
  const locaux: Uint8Array[] = [];
  const central: Uint8Array[] = [];
  let decalage = 0;
  for (const [nom, contenu] of entrees) {
    const donnees = typeof contenu === "string" ? new TextEncoder().encode(contenu) : contenu;
    const compressees = compresser
      ? new Uint8Array(await new Response(new Blob([donnees as BlobPart]).stream().pipeThrough(new CompressionStream("deflate-raw"))).arrayBuffer())
      : donnees;
    const octetsNom = new TextEncoder().encode(nom);
    const crc = crc32(donnees);
    const local = new Uint8Array(30 + octetsNom.length);
    const l = new DataView(local.buffer);
    l.setUint32(0, 0x04034b50, true);
    l.setUint16(4, 20, true);
    l.setUint16(6, 0x0800, true);
    l.setUint16(8, compresser ? 8 : 0, true);
    l.setUint32(14, crc, true);
    l.setUint32(18, compressees.length, true);
    l.setUint32(22, donnees.length, true);
    l.setUint16(26, octetsNom.length, true);
    local.set(octetsNom, 30);
    const entete = new Uint8Array(46 + octetsNom.length);
    const c = new DataView(entete.buffer);
    c.setUint32(0, 0x02014b50, true);
    c.setUint16(4, 20, true);
    c.setUint16(6, 20, true);
    c.setUint16(8, 0x0800, true);
    c.setUint16(10, compresser ? 8 : 0, true);
    c.setUint32(16, crc, true);
    c.setUint32(20, compressees.length, true);
    c.setUint32(24, donnees.length, true);
    c.setUint16(28, octetsNom.length, true);
    c.setUint32(42, decalage, true);
    entete.set(octetsNom, 46);
    locaux.push(local, compressees);
    central.push(entete);
    decalage += local.length + compressees.length;
  }
  const tailleCentral = central.reduce((n, e) => n + e.length, 0);
  const fin = new Uint8Array(22);
  const f = new DataView(fin.buffer);
  f.setUint32(0, 0x06054b50, true);
  f.setUint16(8, entrees.length, true);
  f.setUint16(10, entrees.length, true);
  f.setUint32(12, tailleCentral, true);
  f.setUint32(16, decalage, true);
  const tout = [...locaux, ...central, fin];
  const resultat = new Uint8Array(tout.reduce((n, e) => n + e.length, 0));
  let i = 0;
  for (const e of tout) {
    resultat.set(e, i);
    i += e.length;
  }
  return resultat;
}

/** Un PNG d'un pixel. */
export const PNG_PIXEL = Uint8Array.from(
  atob("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII="),
  (c) => c.charCodeAt(0),
);

const R = 'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"';
const V = 'xmlns="http://schemas.microsoft.com/office/visio/2012/main"';
const rel = (id: string, cible: string) => `<Relationship Id="${id}" Type="http://schemas.microsoft.com/visio/2010/relationships/page" Target="${cible}"/>`;
const rels = (...liens: string[]) => `<?xml version="1.0" encoding="utf-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">${liens.join("")}</Relationships>`;
const cell = (n: string, v: number | string) => `<Cell N="${n}" V="${v}"/>`;
/** Une forme posée : son centre et sa taille, en pouces. */
const pose = (x: number, y: number, l = 0.5, h = 0.4) => cell("PinX", x) + cell("PinY", y) + cell("Width", l) + cell("Height", h);
const donnee = (n: string, libelle: string, valeur: string) =>
  `<Row N="${n}">${cell("Value", valeur)}${cell("Label", libelle)}</Row>`;
/** Un connecteur de (x1, y1) à (x2, y2), ses sommets en coordonnées locales (le coin bas gauche de sa boîte). */
function connecteur(id: number, x1: number, y1: number, x2: number, y2: number, lignes: string): string {
  const [x0, y0] = [Math.min(x1, x2), Math.min(y1, y2)];
  const [l, h] = [Math.abs(x2 - x1), Math.abs(y2 - y1)];
  return `<Shape ID="${id}" NameU="Dynamic connector.${id}" Name="Connecteur dynamique.${id}" Type="Shape" Master="5">${cell("PinX", x0 + l / 2)}${cell("PinY", y0 + h / 2)}${cell("Width", l)}${cell("Height", h)}${cell("BeginX", x1)}${cell("BeginY", y1)}${cell("EndX", x2)}${cell("EndY", y2)}<Section N="Geometry" IX="0">${lignes}</Section></Shape>`;
}
const ligne = (t: string, ix: number, x: number, y: number) => `<Row T="${t}" IX="${ix}">${cell("X", x)}${cell("Y", y)}</Row>`;

const MAITRES = `<?xml version="1.0" encoding="utf-8"?><Masters ${V} ${R}>
<Master ID="1" NameU="Switch" Name="Commutateur"><Rel r:id="rId1"/></Master>
<Master ID="2" NameU="Router" Name="Routeur"><Rel r:id="rId2"/></Master>
<Master ID="3" NameU="Catalyst 9300-48P" Name="Catalyst 9300-48P"><Rel r:id="rId3"/></Master>
<Master ID="4" NameU="Badge reader" Name="Lecteur de badges"><Rel r:id="rId4"/></Master>
<Master ID="5" NameU="Dynamic connector" Name="Connecteur dynamique"><Rel r:id="rId5"/></Master>
<Master ID="6" NameU="Container 1" Name="Conteneur 1"><Rel r:id="rId6"/></Master>
<Master ID="7" NameU="Wireless access point" Name="Point d'accès"><Rel r:id="rId7"/></Master>
</Masters>`;
const maitre = (contenu: string) => `<?xml version="1.0" encoding="utf-8"?><MasterContents ${V}><Shapes><Shape ID="5" Type="Shape">${contenu}</Shape></Shapes></MasterContents>`;

const PAGES = `<?xml version="1.0" encoding="utf-8"?><Pages ${V} ${R}>
<Page ID="0" NameU="Page-1" Name="Rez-de-chaussée"><PageSheet>${cell("PageWidth", 11)}${cell("PageHeight", 8.5)}</PageSheet><Rel r:id="rId1"/></Page>
<Page ID="1" NameU="Page-2" Name="Étage 1"><PageSheet>${cell("PageWidth", 11)}${cell("PageHeight", 8.5)}</PageSheet><Rel r:id="rId2"/></Page>
<Page ID="2" NameU="Cartouche" Name="Cartouche" Background="1"><PageSheet>${cell("PageWidth", 11)}${cell("PageHeight", 8.5)}</PageSheet><Rel r:id="rId3"/></Page>
</Pages>`;

/** Le rez-de-chaussée : SW-RDC (avec ses données), R-RDC, un conteneur « Bureaux nord » où est un Catalyst, un groupe. */
const PAGE_1 = `<?xml version="1.0" encoding="utf-8"?><PageContents ${V} ${R}><Shapes>
<Shape ID="1" NameU="Switch.1" Name="Commutateur.1" Type="Group" Master="1">${pose(2, 6)}<Section N="Property">${donnee("IPAddress", "IP Address", "10.1.0.2")}${donnee("SubnetMask", "Subnet Mask", "255.255.255.0")}${donnee("NetworkName", "Network Name", "sw-rdc.siege.local")}${donnee("Manufacturer", "Manufacturer", "Cisco")}${donnee("ProductNumber", "Product Number", "C9200-24T")}</Section><Text>SW-RDC</Text></Shape>
<Shape ID="2" NameU="Router.2" Name="Routeur.2" Type="Shape" Master="2">${pose(5, 6)}<Text>R-RDC</Text></Shape>
<Shape ID="3" NameU="Container 1" Type="Shape" Master="6">${pose(3, 2.5, 4, 2.5)}<Text>Bureaux nord</Text></Shape>
<Shape ID="4" NameU="Catalyst 9300-48P.4" Type="Shape" Master="3">${pose(2, 2)}<Text>SW-E1-B</Text></Shape>
${connecteur(10, 2.25, 6, 4.75, 6, ligne("MoveTo", 1, 0, 0) + ligne("LineTo", 2, 2.5, 0))}
${connecteur(11, 2.35, 2, 5, 5.8, ligne("MoveTo", 1, 0, 0) + ligne("LineTo", 2, 2.65, 0) + ligne("LineTo", 3, 2.65, 3.8))}
${connecteur(12, 8, 1, 9, 1.5, ligne("MoveTo", 1, 0, 0) + ligne("LineTo", 2, 1, 0.5))}
<Shape ID="20" Type="Group">${pose(8, 6, 2, 1)}<Shapes><Shape ID="21" NameU="Badge reader.21" Type="Shape" Master="4">${pose(1, 0.5)}<Text>Lecteur de badges</Text></Shape></Shapes></Shape>
<Shape ID="30" Type="Shape">${pose(5.5, 8, 3, 0.4)}${cell("LinePattern", 0)}${cell("FillPattern", 0)}<Text>Rez-de-chaussée</Text></Shape>
<Shape ID="31" Type="Shape">${pose(9, 3, 1.5, 1)}<Section N="Geometry" IX="0">${ligne("MoveTo", 1, 0, 0)}${ligne("LineTo", 2, 1.5, 0)}</Section><Text>Sauvegarde</Text></Shape>
<Shape ID="40" Type="Foreign">${pose(9.5, 7.5, 1, 0.75)}<ForeignData ForeignType="Bitmap" CompressionType="PNG"><Rel r:id="rId1"/></ForeignData></Shape>
</Shapes><Connects>
<Connect FromSheet="10" FromCell="BeginX" ToSheet="1"/><Connect FromSheet="10" FromCell="EndX" ToSheet="2"/>
<Connect FromSheet="11" FromCell="BeginX" ToSheet="4"/><Connect FromSheet="11" FromCell="EndX" ToSheet="2"/>
</Connects></PageContents>`;

/** L'étage 1 : une borne Wi-Fi et un Catalyst, reliés par un connecteur courbe ; posé sur eux, sans collage. */
const PAGE_2 = `<?xml version="1.0" encoding="utf-8"?><PageContents ${V} ${R}><Shapes>
<Shape ID="1" NameU="Wireless access point.1" Type="Shape" Master="7">${pose(2, 6)}<Text>AP-E1-01</Text></Shape>
<Shape ID="2" NameU="Catalyst 9300-48P.2" Type="Shape" Master="3">${pose(6, 4)}<Text>SW-E1</Text></Shape>
${connecteur(3, 2, 6, 6, 4, ligne("MoveTo", 1, 0, 2) + `<Row T="NURBSTo" IX="2">${cell("X", 4)}${cell("Y", 0)}</Row>`)}
</Shapes></PageContents>`;

const CARTOUCHE = `<?xml version="1.0" encoding="utf-8"?><PageContents ${V}><Shapes><Shape ID="1" Type="Shape">${pose(5, 0.5, 10, 0.5)}<Text>Siège — plan réseau</Text></Shape></Shapes></PageContents>`;

/** Les parties du fichier de référence ; `sans` en retire. */
export function partiesDeReference(sans: string[] = []): [string, Uint8Array | string][] {
  const parties: [string, Uint8Array | string][] = [
    ["[Content_Types].xml", '<?xml version="1.0" encoding="utf-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"/>'],
    ["visio/document.xml", `<?xml version="1.0" encoding="utf-8"?><VisioDocument ${V}/>`],
    ["visio/masters/masters.xml", MAITRES],
    ["visio/masters/_rels/masters.xml.rels", rels(...[1, 2, 3, 4, 5, 6, 7].map((n) => rel(`rId${n}`, `master${n}.xml`)))],
    ["visio/masters/master1.xml", maitre(cell("Width", 0.6) + cell("Height", 0.3))],
    ["visio/masters/master2.xml", maitre(cell("Width", 0.5) + cell("Height", 0.5))],
    ["visio/masters/master3.xml", maitre(cell("Width", 0.7) + cell("Height", 0.25))],
    ["visio/masters/master4.xml", maitre(cell("Width", 0.3) + cell("Height", 0.4))],
    ["visio/masters/master5.xml", maitre(cell("BeginX", 0) + cell("EndX", 1))],
    ["visio/masters/master6.xml", maitre(`<Section N="User"><Row N="msvStructureType">${cell("Value", "Container")}</Row></Section>`)],
    ["visio/masters/master7.xml", maitre(cell("Width", 0.4) + cell("Height", 0.3))],
    ["visio/pages/pages.xml", PAGES],
    ["visio/pages/_rels/pages.xml.rels", rels(rel("rId1", "page1.xml"), rel("rId2", "page2.xml"), rel("rId3", "page3.xml"))],
    ["visio/pages/page1.xml", PAGE_1],
    ["visio/pages/_rels/page1.xml.rels", rels(rel("rId1", "../media/image1.png"))],
    ["visio/pages/page2.xml", PAGE_2],
    ["visio/pages/page3.xml", CARTOUCHE],
    ["visio/media/image1.png", PNG_PIXEL],
  ];
  return parties.filter(([nom]) => !sans.includes(nom));
}

/** Le fichier de référence, zippé. */
export const vsdxDeReference = (compresser = true): Promise<Uint8Array> => ecrireZip(partiesDeReference(), compresser);
