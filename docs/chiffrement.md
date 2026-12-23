# Le coffre chiffré

Le chiffrement au repos est une option par coffre (plan de refonte, §2.8 et étape J8). Ce document décrit les formats du
noyau (`src/KyfRev.Infrastructure.Crypto`) : ce qui est écrit sur le disque, et ce que chaque vérification refuse. Ce
contre quoi il protège, et ce contre quoi il ne protège pas, se lit dans [Le modèle de menace](#le-modèle-de-menace).

## Les choix

- **Argon2id**, par libsodium (paquet NSec). Il est réglé sur le poste à la création pour durer environ 0,5 s, sans
  descendre sous 64 Mio de mémoire et 3 passes. libsodium ne calcule Argon2id que sur un seul fil, là où la RFC 9106
  en conseille quatre ; les passes ajoutées par le réglage compensent.
- **PBKDF2-HMAC-SHA256**, 600 000 itérations au moins, reste lisible en option.
- **Verrouillage automatique** après 15 minutes d'inactivité par défaut.
- **« Se souvenir sur cet ordinateur »** est proposé, et décoché par défaut.

## Les clés

- **La clé de données** : 256 bits aléatoires, une par coffre. Elle chiffre tous les fichiers et ne change qu'au renouvellement. Changer
  le mot de passe ou la clé de récupération ne réécrit donc aucun fichier. Il s'ensuit qu'une copie plus ancienne de
  l'en-tête (une sauvegarde, l'historique d'un dossier synchronisé) s'ouvre encore avec l'ancien secret, et en tire la
  clé qui lit aussi le coffre d'aujourd'hui : après la fuite d'un secret, en changer ne suffit pas. « Renouveler toutes
  les clés… » (voir plus bas) tire une nouvelle clé de données et chiffre de nouveau tout le coffre avec elle.
- **La clé du mot de passe** : tirée du mot de passe et d'un sel de 16 octets propre au coffre. Elle enveloppe la clé de
  données.
- **La clé de récupération** : 256 bits aléatoires, montrés une seule fois et écrits en base32 de Crockford (sans I, L,
  O ni U). Ils sont suivis de quatre caractères de contrôle, en 14 groupes de quatre. Une faute de frappe est refusée
  à la saisie. La clé qui enveloppe vient de HKDF-SHA256, salée par l'identifiant du coffre.
- **La clé retenue par Windows** (« se souvenir sur cet ordinateur ») : la clé de données protégée par DPAPI pour la
  session de l'utilisateur, avec une entropie propre à kyfRev et au coffre. Elle reste sur ce poste, jamais dans le
  coffre.
- **La clé Windows Hello de kyfRev**, si Windows Hello est configuré sur le poste : une clé RSA de 2 048 bits créée chez
  Windows (« Microsoft Passport Key Storage Provider », par NCrypt), propre à l'utilisateur, qui ne sort jamais de Windows
  et exige le code PIN, le visage ou l'empreinte à chaque usage. La clé retenue est alors d'abord scellée par elle, puis
  protégée par DPAPI comme plus haut, avec une autre entropie.

Chaque clé est effacée de la mémoire après usage (`CryptographicOperations.ZeroMemory`).

## L'en-tête

Un fichier JSON, sans rien de secret en clair :

```json
{
  "format": 1,
  "coffre": "v_01JC…",
  "contenu": "aes-256-gcm",
  "motDePasse": {
    "derivation": "argon2id",
    "memoireKio": 65536,
    "passes": 4,
    "sel": "…",
    "enveloppe": "…"
  },
  "recuperation": { "enveloppe": "…" }
}
```

Une enveloppe fait 60 octets : nonce (12), clé de données chiffrée (32), étiquette GCM (16). Ses données associées
lient son rôle (`mot-de-passe` ou `recuperation`), l'identifiant du coffre et, pour le mot de passe, chacun de ses
réglages. Changer un réglage ou l'identifiant dans le fichier fait échouer l'ouverture. Ça empêche aussi d'affaiblir
les réglages en cachette.

## Un fichier chiffré

| Octets | Contenu |
|---|---|
| 3 | `KYF` |
| 1 | version du format, `1` |
| 12 | nonce aléatoire, neuf à chaque écriture |
| n | contenu chiffré en AES-256-GCM |
| 16 | étiquette |

Les données associées sont `KYF`, la version, puis l'identifiant du coffre et celui du fichier, chacun précédé de sa
longueur. Un fichier recopié sous un autre identifiant, ou dans un autre coffre, ne s'ouvre plus.

## Le coffre sur le disque

Un coffre chiffré ne garde aucun nom en clair : ni les titres, ni les dossiers, ni le texte. Ce qui se voit : le nombre
d'objets, la taille de chacun (celle de son fichier, plus 32 octets) et sa date de dernière écriture. Se voient aussi la
taille et la date de `index.kyf` : sa taille grandit avec le nombre de fichiers et la longueur de leurs chemins, le
nombre de dossiers et la longueur de leurs chemins ; sa date est celle de la dernière écriture dans le coffre : depuis que l'index
retient l'empreinte de chaque version (voir plus bas), une réécriture l'écrit aussi. Les dates des objets le disaient déjà.

| Chemin | Contenu |
|---|---|
| `kyfrev-chiffre.json` | L'en-tête ci-dessus, en clair, sans rien de secret. |
| `index.kyf` | L'index, chiffré comme un fichier sous l'identifiant `index` : chaque chemin du coffre, son objet et l'empreinte de sa dernière version écrite (`empreinte`), puis les dossiers (vides compris). |
| `objets/<identifiant>.kyf` | Un fichier du coffre, chiffré sous son identifiant : 26 caractères de base32 de Crockford, tirés au hasard. |
| `.suivi/verrou`, `.suivi/verrou-info.json` | Le verrou de l'application, en clair comme pour un coffre en clair : le poste, le processus et l'heure d'ouverture, rien du contenu. |
| `.suivi/postes/<poste>.json` | La présence de chaque poste qui a le coffre ouvert, en clair comme le verrou : le nom du poste, l'heure d'ouverture et celle de la dernière minute où il l'a redit. Rien du contenu. |

Un objet recopié sous un autre identifiant, ou un index venu d'un autre coffre, ne s'ouvre pas : leurs données associées
les lient à leur place. Comme sous Windows, la casse ne distingue pas deux chemins, mais elle est gardée : un coffre
déchiffré revient tel qu'il était.

Chaque écriture passe par un fichier temporaire voisin, qui contient l'objet déjà chiffré, puis un remplacement : rien ne
s'écrit en clair, même un instant. Chaque opération est l'ancienne ou la nouvelle, jamais un mélange :

- **un fichier réécrit** garde son objet, remplacé d'un coup, avec un nonce neuf, puis l'index, qui retient l'empreinte de
  cette version. Si l'index ne s'écrit pas (un disque plein), le fichier reste écrit : son texte ne se perd pas pour un index
  en retard, et l'empreinte suit avec l'index suivant ;
- **un nouveau fichier** écrit son objet, puis l'index ; tant que l'index n'est pas écrit, le fichier n'existe pas ;
- **un déplacement, un renommage, un nouveau dossier** ne réécrivent que l'index ;
- **un effacement** réécrit l'index, puis efface les objets. Un objet qui ne s'efface pas (un autre programme le tient
  ouvert) reste sur le disque : l'effacement le dit et le nomme, comme un coffre en clair dit qu'un fichier n'a pas pu
  être effacé.

Si l'index ne s'écrit pas, l'index en mémoire redevient celui du disque. Un objet qu'aucune entrée ne nomme (une
écriture coupée net, un effacement empêché) est ignoré, et aucune sauvegarde ne le recopie. La taille et la date d'un fichier sont celles de son objet : un déplacement ne les change
pas, comme sur un disque.

**Sur deux postes**, dans un dossier synchronisé, chacun a lu l'index à l'ouverture et l'écrit en entier : celui d'un
poste effacerait ce que l'autre y a ajouté (une fiche créée là-bas perdrait son nom). Avant d'écrire l'index, le coffre
regarde donc s'il a changé sur le disque depuis qu'il l'a lu ou écrit (son empreinte). S'il a changé, il le fusionne
avec le sien : chaque chemin que ce poste a changé (ajouté, déplacé, renommé, effacé) garde ce que ce poste en a fait,
chaque autre chemin prend ce que dit l'index du disque ; de même pour les dossiers, et un fichier garde toujours ses
dossiers. Un même chemin changé des deux côtés garde la dernière écriture ; l'objet de l'autre reste sans nom. Un index du
disque qui ne se lit pas (abîmé, en cours de synchronisation) est écrasé, comme avant.

Le dossier du coffre ouvert est regardé. Quand la synchronisation apporte un index changé, le coffre le reprend aussitôt de
la même façon, sans rien écrire : fusionné avec le sien, il devient le point de départ de la fusion suivante. Chaque objet
changé est alors ramené au chemin que l'index lui donne, pour que la vue qui montre ce fichier le relise (voir le guide,
« Coffre dans un dossier synchronisé »). Les noms des objets ne disent rien de plus qu'avant : seul l'index, déchiffré en
mémoire, les relie aux chemins.

## Les versions des objets

Chaque entrée de l'index retient, sous `empreinte`, les 16 premiers octets du SHA-256 de l'objet chiffré tel que kyfRev l'a
écrit en dernier (en hexadécimal). Le chiffrement authentifié garantit déjà qu'un objet est de ce coffre et de ce fichier ;
l'empreinte ne sert qu'à reconnaître laquelle de ses versions est sur le disque. Un index sans empreinte (écrit avant elles,
ou par une version plus ancienne de kyfRev) se lit comme avant, et ces fichiers ne sont pas comparés.

La santé du coffre (et le compte des problèmes d'« Aujourd'hui ») lit l'index du disque, celui de la mémoire s'il ne s'ouvre
pas, et compare l'empreinte de chaque objet à la sienne. Un objet qui s'ouvre sous son identifiant mais n'est pas la version
retenue est nommé dans « Fichiers revenus à une version plus ancienne » : une copie d'avant remise à sa place (une
sauvegarde, l'historique du dossier synchronisé, quelqu'un qui écrit dans le dossier), ou une écriture d'un autre poste que
la synchronisation n'a pas fini d'apporter, ou faite par un kyfRev plus ancien. Rien n'est fait à sa place : « Garder cette
version » fait de celle qui est sur le disque la dernière (son empreinte entre dans l'index), sans rien changer au fichier ;
pour retrouver un texte perdu, ses versions et les sauvegardes restent là. Un objet qui ne s'ouvre pas (altéré, ou d'un autre
fichier) n'est pas une version : sa lecture le dit. Un objet déjà lu ne se relit que si sa taille ou sa date ont changé.

## La session sur un coffre chiffré

La session du coffre ne lit et n'écrit ses fichiers que par une couche de stockage : le port `VaultStorage`, dans
`KyfRev.Application` (la couche que les deux infrastructures partagent, sans dépendre l'une de l'autre). Chaque lecture,
écriture, création, déplacement, effacement, énumération, vérification d'existence ou de date y passe.
`DiskStorage.Instance` (dans `KyfRev.Infrastructure.Vault`) est le disque tel quel ; `EncryptedStorage` (dans
`KyfRev.Infrastructure.Crypto`) fait d'un coffre chiffré un disque : chaque chemin du coffre est une entrée de l'index, chaque
fichier un objet, et il pose ses propres fichiers par le disque qu'on lui donne. La session, les sauvegardes et l'analyse en
lecture seule s'y ouvrent sans rien savoir du chiffrement ; la racine de composition choisit le stockage.

La règle « rien ne s'efface » tient toujours : le stockage n'efface que par `Purge`, à la demande expresse depuis la
corbeille et pour le texte gardé à part d'une fiche. Le coffre chiffré y retire l'entrée de son index, puis ses objets ;
c'est le seul endroit où il efface un objet. Deux dossiers temporaires s'effacent, eux, hors du stockage, par la même
descente (`HeldErasure`) : celui d'une conversion refusée ou arrêtée, par elle-même (`VaultConversion` : son nom, un
dossier et non un lien, celui qu'elle a créé), et celui qu'une conversion coupée a laissé, à la demande expresse de la
personne (`ConversionLeftovers`, rangée 61) : le chemin noté sur ce poste, un dossier et non un lien, celui que la
conversion a créé (son identifiant, s'il est noté), son nom, son marqueur et l'absence de coffre ouvert dedans sont vérifiés
au moment d'effacer. Chaque dossier est tenu par son handle, sans suivre un lien ni partager l'effacement, et listé par ce
handle ; chaque élément s'ouvre par son nom relativement à lui, sans suivre un lien, et s'efface par son propre handle, sans
récursion. Ni un lien qui prend la place du dossier ou d'un sous-dossier, ni un lien dedans ne sont suivis : un lien dedans
est retiré comme lien, jamais sa cible. Un lien sur un dossier parent, posé avant la vérification, est refusé par celle du
chemin final, que seul le retrait d'un dossier resté fait. Une conversion qui réussit n'efface que son marqueur, par le
handle qui le tient depuis sa pose. La règle des effacements tient trois
comptes exacts, fichier par fichier, sur le code seul (un commentaire, qui finit à toute fin de ligne, n'efface rien) : les
effacements directs du disque, appelés ou passés comme délégués (`File.Delete`, `info.Delete`, `DeleteOnClose`), et
l'effacement par handle (`SetFileInformationByHandle`) ; chaque
purge (`.Purge`), quoi qui la reçoive (un stockage, ou l'effacement définitif d'un cas d'usage) ; et chaque `.Delete` qui
n'efface rien, d'une liste fermée d'écritures exactes (`FileShare.Delete`, `Key.Delete`, `SheetActionsText.Delete`),
nommé : `backupText.Delete()` ou `cacheKey.Delete()` comptent comme des effacements. Un effacement direct ne peut donc pas
prendre la place d'un appel `Purge`, ni se glisser sous un nom qui n'efface rien, sans qu'elle le voie ; et ses contrôles
lisent le code seul, qu'un appel mis en commentaire ne satisfait pas.

Un objet qui ne s'efface pas (un antivirus le tient ouvert) n'arrête pas l'effacement d'une fiche ou d'un dossier : le
stockage le dit par une `LeftOnDiskException` (le port de `KyfRev.Application`), qui signifie « effacé du coffre, resté
sur le disque », et non « rien n'a changé ». La session continue chaque effacement restant, puis dit en une fois ce qui
reste : la fiche ne reste jamais à moitié effacée, introuvable dans la corbeille mais encore sauvegardée.

Le stockage chiffré lit son index à l'ouverture, avant que la session prenne le verrou du coffre : un autre processus a
pu écrire entre-temps. La session le relit donc une fois le verrou pris (`VaultStorage.Reload`, sans effet pour le
disque) ; s'il ne s'ouvre plus, elle rend le verrou et refuse d'ouvrir le coffre.

Restent sur le disque, hors du coffre chiffré : le verrou, les dossiers des sauvegardes et des exports, les notes à
importer. Le stockage chiffré reste à celui qui l'a ouvert, qui le libère après la session : sa clé de données est alors
effacée de la mémoire.

## Les sauvegardes

- **Une sauvegarde** recopie les fichiers tels qu'ils sont posés sur le disque : pour un coffre chiffré, son en-tête, son
  index et les objets que l'index nomme, sans le verrou. Aucun titre, aucun dossier, aucun texte ne s'y lit. Le nombre de
  fichiers annoncé est celui du coffre. Un fichier dont l'objet manque sur le disque manque aussi à la sauvegarde, comme
  pour un coffre en clair : la sauvegarde réussit, et la fiche manquante ne s'y trouve pas.
- **Elle se restaure** telle quelle, en un coffre chiffré qui s'ouvre avec le même mot de passe : rien n'est déchiffré pour
  cela.
- **Une fiche manquante** revient d'une sauvegarde chiffrée par son index, ouvert avec la clé du coffre ; ou d'une
  sauvegarde faite avant le chiffrement, lue telle quelle. Celle d'un autre coffre, ou un objet altéré, est une sauvegarde
  inutilisable : rien n'est écrit.
- **Les exports et les partages** sont en clair : ils sont faits pour être lus ailleurs, et seulement à la demande. Seul
  « Coffre complet (.zip) », qui est une sauvegarde, garde le chiffrement du coffre. La fenêtre « Partager » le dit sur un
  coffre chiffré. Un PDF se met en page dans une page cachée du moteur web, en navigation privée : elle reçoit la fiche par
  la mémoire, ne charge rien d'autre, et rend le document en mémoire ; seul le fichier choisi est écrit. Une fiche copiée
  ne va ni dans l'historique du presse-papiers ni sur les autres appareils.

## L'outil `kyfrev-coffre`

```
kyfrev-coffre chiffrer <coffre en clair> <nouveau dossier> [--pbkdf2]
kyfrev-coffre dechiffrer <coffre chiffré> <nouveau dossier>
kyfrev-coffre verifier <coffre> [--json]
kyfrev-coffre changer-mot-de-passe <coffre chiffré> [--pbkdf2]
kyfrev-coffre cle-de-recuperation <coffre chiffré>
```

- **`changer-mot-de-passe`** et **`cle-de-recuperation`** ne réécrivent que l'en-tête, d'un seul geste, coffre fermé : un
  coffre ouvert dans kyfRev est refusé. Elles tiennent le verrou du coffre tout du long, en créant `.suivi/verrou` s'il n'existe
  pas encore : l'application ne l'ouvre pas pendant ce temps. Les deux acceptent le mot de passe ou la clé de récupération
  actuels ; si les réglages du mot de passe ne se lisent plus, seule la clé de récupération est essayée, et le dit. La nouvelle
  clé s'affiche une fois et ne remplace l'ancienne qu'après la réponse « oui » : une clé que personne n'a notée ne remplace
  jamais l'ancienne. Sur un refus, le code de sortie est 3 et l'en-tête n'a pas changé. Une sauvegarde faite avant garde son
  ancien en-tête, donc ses anciens secrets.

- **`verifier`** lit un coffre en clair comme un coffre chiffré. Pour un coffre chiffré, il demande son mot de passe ou sa
  clé de récupération (une ligne, sans écho), lit le coffre par sa clé et fait les mêmes contrôles qu'en clair ; il
  n'écrit aucun octet, pas même le verrou. Un mauvais secret est refusé, avec le code de sortie 3.

- **Toujours vers un nouveau dossier** : la destination ne doit pas exister, ni se trouver dans la source ou autour d'elle.
  La source reste intacte, pas même son verrou n'est écrit.
- **Le mot de passe** se tape deux fois, sans écho. Il fait au moins 12 caractères. `--pbkdf2` choisit PBKDF2 au lieu
  d'Argon2id.
- **La clé de récupération** s'affiche une seule fois, à la fin du chiffrement. `dechiffrer` accepte le mot de passe ou
  cette clé.
- **Le coffre ouvert dans kyfRev** est refusé : l'application tient son verrou.
- **La vérification** : chaque fichier écrit est relu et comparé à l'original par son SHA-256, et le chiffrement repart du
  mot de passe pour rouvrir l'en-tête écrit. Tout s'écrit d'abord dans un dossier temporaire voisin,
  `.<destination>.conversion-<nom tiré au hasard>`, qui ne prend le nom de la destination qu'une fois vérifié. Une
  conversion refusée ou coupée ne laisse jamais de coffre à moitié écrit.
- **Le marqueur** : une conversion crée son dossier temporaire, vérifie qu'il est vide (sinon ce n'est pas le sien, et elle
  refuse sans y toucher), puis y pose le fichier `.kyfrev-conversion`, créé et ouvert d'un même geste, que personne d'autre
  ne peut ouvrir. Elle le retire, par le handle qui le tient, juste avant de donner au dossier le nom de la destination ; si
  autre chose a pris son nom entre-temps, elle refuse. Deux fenêtres restent donc sans marqueur : avant sa pose (pour un chiffrement, le temps de poser l'en-tête d'un coffre vide), et entre son retrait et le
  renommage. Un déchiffrement coupé net dans la seconde laisse le coffre entier en clair, sans marqueur.
- **Une conversion n'efface que son propre dossier temporaire**, celui qu'elle a créé et trouvé vide. Refusée, elle le
  retire, son marqueur en dernier : tenu (ou repris, ou reposé s'il avait déjà été retiré) pendant que tout le reste
  s'efface, il n'est relâché qu'ensuite, puis effacé, et le dossier après lui. S'il ne peut être ni repris ni reposé, le
  dossier est vidé tout de même : il n'appartient qu'à elle. Le nettoyage ne suit pas un lien mis à la place du dossier ou
  dedans : il tient le dossier, et chaque sous-dossier pendant qu'il le vide, et vérifie que c'est un dossier, celui qu'elle
  a créé (son identifiant, que Windows lui a donné ; FAT32 et exFAT n'en donnent pas, et un autre dossier du même nom
  n'y est donc pas reconnu). Si un lien ou autre chose a pris sa place, rien n'y est effacé, et le message le dit. Si un
  fichier ne s'efface pas (un aperçu de l'Explorateur, un logiciel de synchronisation le tient ouvert), tout le reste
  s'efface ; le dossier reste, et le message le nomme, avec le fichier, et demande de le retirer à la main. Ailleurs que sous
  Windows, elle n'efface rien : le dossier reste, nommé. Une erreur
  imprévue (ni le disque, ni les droits, ni le chiffrement, ni un chemin refusé) remonte telle quelle et laisse le dossier
  en place, marqué : la conversion suivante le nomme.
- **Une conversion n'efface jamais le reste d'une autre.** Une conversion coupée net (arrêt brutal, disque perdu) peut
  laisser son dossier temporaire ; aucune autre ne le retire. Tant qu'un dossier qui porte le nom exact d'un dossier
  temporaire de la destination est à côté d'elle, marqué ou non (une conversion coupée, même dans une fenêtre sans marqueur,
  ou une conversion en cours), la conversion vers elle refuse, sans rien écrire : le message nomme le dossier, dit ce qu'il
  est (après un déchiffrement, il contient le coffre en clair) et demande de le retirer à la main. Le nom se compare sans la
  casse, comme sous Windows. Deux conversions vers la même destination ne se gênent donc pas : la seconde refuse. Une
  conversion coupée net est rare, et retirer un dossier nommé reste simple ; aucun nettoyage n'a ainsi à deviner ce qui lui
  appartient. Un dossier dont le nom n'a que le début de celui d'un dossier temporaire n'est ni touché, ni une raison de
  refuser. Un dossier voisin qui ne se lit pas fait refuser aussi. L'outil s'en tient là : il ne note rien et ne retire
  rien. L'application, elle, note chaque dossier temporaire dès sa création, le signale au lancement suivant s'il est
  resté, et ne l'efface que sur la demande expresse de la personne, après confirmation et des vérifications refaites au
  moment d'effacer (voir « Le dossier d'une conversion coupée », plus bas). Elle n'a rien à deviner non plus : elle ne
  part que de la note prise par la conversion qui a créé le dossier.
- **Une source dans un dossier temporaire** est refusée : la source, ou l'un de ses dossiers parents, porte le marqueur.
  Le disque le dit, quel que soit le chemin pris (une jonction, un nom court 8.3, un lecteur substitué sur le dossier
  temporaire), et le chemin réel, liens résolus, est remonté lui aussi. Un lecteur substitué ou un partage qui mène dans un
  sous-dossier n'est ni un lien ni un parent : il n'est pas refusé, mais rien n'est effacé pour autant. Pour garder un tel
  coffre, il faut retirer son marqueur, une fois sûr qu'aucune conversion ne tourne, puis le renommer.
- **Le verrou** (`.suivi/verrou`, `.suivi/verrou-info.json`) n'est pas recopié : c'est l'état de l'application, pas du
  contenu.

## L'ouverture dans l'application

- **Un coffre chiffré se reconnaît à son en-tête** (`kyfrev-chiffre.json`) : à son ouverture, au démarrage, depuis
  l'accueil ou depuis Paramètres › Coffre et chiffrement, l'application lui demande sa clé avant de rien lire de lui. Le port
  `IVaultKeys` (`KyfRev.Application`) reconnaît le coffre, tire sa clé et la retient ; `EncryptedVaults`
  (`KyfRev.Infrastructure.Crypto`) l'implémente, et ouvre aussi les coffres en clair, sur le disque, comme avant. Le
  coffre prévu du mode portable ou installé qui n'a que son en-tête (tout juste chiffré, son dossier de suivi n'est encore
  que dans son index) est reconnu comme un coffre existant, et non proposé à la création.
- **L'écran de déverrouillage** ne montre ni le menu ni la recherche. Il demande le mot de passe ou, s'il est perdu, la
  clé de récupération, telle qu'elle a été recopiée (tirets, espaces et majuscules indifférents). Le mot de passe passe
  du champ à la commande, et le champ est vidé aussitôt. La dérivation se fait hors du fil de l'interface. Un refus
  (mauvais mot de passe, faute de frappe, index illisible) laisse le coffre en attente, avec sa raison. Un autre coffre
  peut être ouvert à la place ; si le changement venait des paramètres, le coffre qui était ouvert le reste jusqu'au
  déverrouillage, et l'écran propose d'y revenir.
- **La session prend le stockage chiffré** : elle le libère en se fermant, et la copie de la clé qu'il gardait est
  effacée. Une session qui ne s'ouvre pas le libère tout de suite.
- **« Se souvenir sur cet ordinateur »**, décoché par défaut. Coché, la clé de données est protégée par Windows pour la
  session de l'utilisateur (DPAPI) et rangée dans `cles-retenues.json`, dans le dossier des données du poste (celui de
  l'application en mode portable) : l'identifiant du coffre, son dossier et la clé protégée, jamais la clé en clair. Elle
  ne sert qu'à ce coffre, dans ce dossier, dans cette session de Windows : une copie du coffre ailleurs, un autre compte
  ou un autre poste redemandent le mot de passe. Elle est vérifiée sur l'index avant de servir ; une clé qui ne l'ouvre
  plus est oubliée. Déverrouiller sans cocher oublie celle qui était retenue. Oublier réécrit le fichier, sans l'effacer.
  Coché, le coffre ne protège plus contre quelqu'un qui utilise la session de l'utilisateur, seulement contre un vol du
  disque.
- **Avec Windows Hello** (rangée 29C), la case devient « Ouvrir avec Windows Hello sur cet ordinateur ». La clé retenue
  est scellée par la clé Windows Hello de kyfRev (créée la première fois : Windows demande alors de confirmer que c'est
  bien l'utilisateur), puis protégée par DPAPI ; l'entrée porte `"hello": true`. Elle ne rouvre jamais le coffre seule,
  ni au démarrage, ni après une relance : l'écran de déverrouillage propose « Ouvrir avec Windows Hello », et Windows
  demande le code PIN, le visage ou l'empreinte dans sa fenêtre, posée sur celle de kyfRev. Elle sert aussi après un
  verrouillage : c'est le geste qui prouve la présence. « Utiliser le mot de passe » reste à un clic, sa case déjà cochée
  pour ne pas oublier la clé. Si l'utilisateur renonce, rien ne se dit ; si Windows refuse, la raison se dit et le mot de
  passe est demandé. Une création annulée ou refusée ne retient rien : jamais de repli silencieux vers la clé de session.
  Un programme lancé dans la session ne peut plus rouvrir le coffre sans ce geste. Un coffre ouvert sur un autre poste pose d'abord sa question (Ouvrir, Lecture
  seule, Annuler), avant le geste, qui ne se demande ainsi qu'une fois.

## Le verrouillage

- **À la demande** : Ctrl+Maj+L, ou « Verrouiller le coffre chiffré » dans la recherche (Ctrl+K), tant qu'un coffre
  chiffré est ouvert. Un coffre en clair ne se verrouille pas.
- **De lui-même** : après 15 minutes sans rien toucher dans toute la session de Windows (`GetLastInputInfo` : ce qui se
  tape dans le texte mis en forme compte aussi), et dès que la session de Windows se verrouille ou que le poste se met en
  veille (`IUserPresence`, `AutoLock`). Un départ qui tombe pendant une ouverture reste dû : le coffre se verrouille dès
  qu'il le peut, sauf si l'utilisateur est revenu entre-temps.
- **Même derrière un autre écran** : un coffre chiffré resté ouvert derrière l'écran de déverrouillage d'un autre coffre
  (choisi depuis les paramètres) se verrouille aussi, et c'est son écran qui s'affiche. Rien ne se verrouille pendant
  qu'une ouverture est en cours.
- **Dans cet ordre** (`VaultLocking`), pour que rien ne se perde ni ne reste :
  1. ce qui s'écrit s'enregistre (`ILeaving`) : le texte de la fiche, jusqu'à la dernière frappe du texte mis en forme
     (une frappe qui n'a pas été relue garde le coffre ouvert) ; le commentaire ou la définition en cours dans une fiche
     (s'il a changé depuis son ouverture) ; un dessin, une formule ou un lien en cours d'insertion ; un schéma, jusqu'au
     champ qu'on n'a pas encore quitté ; une définition en cours dans la vue « Définitions », modifiée ou nouvelle (dans le
     lexique prévu si son terme n'est écrit nulle part), même si la vue n'est pas affichée (incomplète, refusée ou changée
     ailleurs depuis, elle est abandonnée : un brouillon que personne ne voit ne garde pas le coffre ouvert ; une nouvelle
     dont la recherche de l'endroit n'a pas fini en quelques secondes le garde ouvert jusqu'à l'essai suivant). Une séance en
     cours se garde pour être reprise. Si ce qui s'écrit n'a pas pu l'être (un conflit, un refus, un disque plein, une vue
     arrêtée sur une erreur, notée au journal sans son message), le coffre reste ouvert, et un avis le dit, jamais en silence : on le croirait verrouillé (la
     session de Windows verrouillée, le poste en veille). Le verrouillage de lui-même réessaie ; une fois ce qui s'écrit
     enregistré, il verrouille, et l'avis s'en va. Ce qui n'est qu'un
     formulaire est abandonné : le titre d'une nouvelle fiche ou d'un nouveau schéma, un renommage ou un déplacement, les
     réglages non enregistrés, la réponse tapée pour une sélection guidée, les recherches ;
  2. l'écran de déverrouillage remplace les vues, qui se ferment : le texte mis en forme et les schémas, avec leur moteur
     web ;
  3. le coffre se ferme, une fois finie la lecture en cours : son verrou est libéré, sa clé effacée, et son index en clair
     (les chemins, donc les titres) oublié. Une recherche ne le retient pas : elle s'arrête à la fiche en cours dès que le
     verrouillage est demandé, et repart si le coffre reste ouvert ;
  4. chaque vue oublie ce qu'elle avait lu (`IForgetsVault`) : « Aujourd'hui » et ses examens, la charge à venir, les fiches et leur aperçu, la recherche et
     ce qu'elle a trouvé, les définitions, les archives, les statistiques, la santé du coffre, la corbeille et les données des paramètres, le
     journal, les erreurs et les pages des extensions (leur moteur repart à vide), les dessins des schémas ; les modules se
     déchargent. Une lecture partie avant n'y remet rien.
- **Seul son mot de passe ou sa clé de récupération le rouvre** : la clé retenue sur ce poste ne sert qu'au démarrage,
  sinon verrouiller ne protégerait de rien. Une fois verrouillé, il n'est plus ouvert par elle, ni par « Ouvrir un autre
  coffre… » ni par l'accueil, jusqu'à ce qu'on le déverrouille. Le verrouillage est noté à côté de la clé retenue
  (`"verrouille": true` dans `cles-retenues.json`) : relancer l'application ou redémarrer le poste ne le lève pas. La
  clé reste retenue, et sert de nouveau dès que le mot de passe a déverrouillé le coffre avec « Se souvenir » coché.
  Quelqu'un qui sait programmer dans la session de l'utilisateur peut toujours demander la clé à Windows : la marque
  empêche seulement qu'une simple relance contourne le verrou.
- **Ce que le verrouillage ne peut pas effacer** : les chaînes de .NET ne s'effacent pas (le mot de passe tapé, le texte
  lu), seulement leurs références ; la mémoire libérée, le fichier d'échange et la mise en veille prolongée peuvent en
  garder des traces, et ce qui a été copié reste dans le presse-papiers, et dans son historique s'il est activé. La clé de
  récupération copiée depuis la carte Chiffrement (par « Copier », le clavier ou le menu) est exclue de l'historique de
  Windows et du partage entre appareils, et signalée aux programmes qui surveillent le presse-papiers, qui peuvent
  l'ignorer ; elle reste jusqu'à la copie suivante. BitLocker reste recommandé.

## La carte Chiffrement

Dans Paramètres › Coffre et chiffrement, pour un coffre chiffré ouvert seulement. Chaque fenêtre qui demande le mot de passe propose
« J'utilise la clé de récupération » : la clé se saisit alors dans un champ qui la montre, comme sur l'écran de
déverrouillage. Ce qui a été tapé est vidé dès que la fenêtre se ferme ou se cache.

- **Changer le mot de passe** : le mot de passe actuel (ou la clé de récupération, s'il est perdu), puis le nouveau deux
  fois, de 12 caractères au moins. Seule l'enveloppe de la clé de données change, dans l'en-tête écrit de façon
  atomique : aucune fiche n'est réécrite, la clé de récupération et la clé retenue sur ce poste restent valables, et
  l'ancien mot de passe ne déverrouille plus le coffre tel qu'il est ; une copie plus ancienne (une sauvegarde, l'historique
  d'un dossier synchronisé) s'ouvre encore avec lui et donne la clé qui lit aussi le coffre d'aujourd'hui (voir « Les clés »).
  L'application le dit en ces termes. La dérivation est réglée sur le poste (Argon2id), hors du fil de l'interface.
- **Créer une nouvelle clé de récupération** : demande le mot de passe (ou la clé de récupération actuelle), puis prépare
  la nouvelle clé sans rien écrire et la montre une seule fois, à copier et à ranger. Elle ne remplace l'ancienne qu'une
  fois « J'ai rangé ma clé de récupération » coché et « Enregistrer cette clé » choisi : l'en-tête est alors réécrit,
  s'il est toujours celui qu'elle a lu, et la clé est oubliée de l'écran. « Annuler », Échap, un verrouillage ou
  l'application fermée la laissent de côté : rien n'a changé, l'ancienne reste la seule qui ouvre le coffre. Ainsi, une
  clé que personne n'a notée ne remplace jamais celle qui l'est, même quand le mot de passe est perdu. Enregistrée,
  l'ancienne ne déverrouille plus le coffre tel qu'il est ; les sauvegardes et les copies faites avant, dont l'historique
  d'un dossier synchronisé, gardent l'ancien en-tête : elles s'ouvrent encore avec elle et donnent la clé qui lit aussi le
  coffre d'aujourd'hui. L'application le dit en ces termes.
- **Se souvenir sur cet ordinateur** : coché, le mot de passe (ou la clé de récupération) est demandé et la clé retenue
  (voir plus haut) ; décoché, elle est oubliée tout de suite.
- **Verrouillage automatique** : après 5, 15, 30 minutes, une heure, ou jamais (l'inactivité ne verrouille plus, le départ de
  l'utilisateur si). Le réglage voyage avec le coffre : `"verrouillage": { "apresMinutes": … }` dans `.suivi/coffre.json`
  (0 pour jamais), écrit seulement s'il diffère des 15 minutes par défaut, si bien qu'un coffre qui ne l'a jamais changé
  reste identique, octet pour octet, à celui de la 0.x. Chiffré, ce fichier ne se lit ni ne se change sans la clé. Le
  délai est lu une fois à l'ouverture du coffre, puis repris de la carte à chaque réglage : le minuteur, qui regarde
  l'inactivité toutes les 20 secondes, ne touche pas au coffre, et ne regarde rien pour un coffre en clair. Un réglage
  refusé (le fichier tenu par un autre programme) le dit, chaque fois, et la liste remontre le délai toujours en
  vigueur.
- **Verrouiller maintenant** : comme Ctrl+Maj+L.

Chaque fenêtre donne le focus à son premier champ ; un refus se dit chaque fois, même s'il est le même que le précédent.

Un verrouillage peut tomber pendant une fenêtre de la carte : la carte oublie tout dès qu'il commence, avant que l'écran de
déverrouillage ne remplace les vues. Ce qu'il interrompt après coup se dit à la prochaine lecture de la carte pour ce même
coffre, et seulement pour lui, tant que l'application reste ouverte : un mot de passe changé pendant la dérivation (c'est
le nouveau qui ouvre le coffre), une nouvelle clé de récupération enregistrée pendant la fermeture, ou que le
verrouillage a empêché d'enregistrer (l'ancienne ouvre toujours le coffre).

## Chiffrer et déchiffrer depuis l'application

La conversion de l'outil sert aussi à l'application, sans changer de règles : toujours vers un nouveau dossier, la source
intacte, chaque fichier relu et comparé à l'original, un dossier temporaire voisin qui ne prend son nom qu'une fois
vérifié. Elle vit dans `KyfRev.Conversion`, le seul endroit, avec l'outil et la racine de composition, qui relie le coffre
en clair et le chiffrement ; la présentation n'y accède que par le port `IVaultConversion`.

- **« Chiffrer ce coffre… »**, dans la carte Coffre de Paramètres › Coffre et chiffrement, pour un coffre en clair. Une page remplace les
  vues, le coffre restant ouvert derrière elle tant que la conversion n'a pas commencé (« Annuler » y revient) :
  1. **le mot de passe**, deux fois, de 12 caractères au moins. Le chiffrement est alors préparé, sans rien écrire : la
     clé de données est tirée au hasard et enveloppée par le mot de passe (Argon2id, réglé sur le poste) et par une clé
     de récupération neuve ;
  2. **la clé de récupération**, montrée une seule fois, à copier (hors de l'historique du presse-papiers) et à ranger.
     « Retour » l'oublie : une autre viendra ;
  3. **la conversion**, une fois « J'ai rangé ma clé de récupération » coché. Le coffre se ferme d'abord, comme à un
     verrouillage (ce qui s'écrit s'enregistre, puis les vues oublient) : rien ne s'y écrit pendant la copie. La copie
     s'écrit dans « Coffre chiffré », à côté du coffre (« Coffre chiffré (2) » si le nom est pris), et la page montre
     les fichiers écrits puis relus.

  Ensuite, aucun coffre n'est ouvert : « Ouvrir le coffre chiffré » montre l'écran de déverrouillage, qui demande le mot
  de passe ; « Revenir au coffre en clair » le rouvre, intact. C'est à l'utilisateur de retirer le coffre en clair, une
  fois satisfait, **ainsi que ses sauvegardes d'avant** : le dossier `Sauvegardes`, à côté du coffre, garde des copies en
  clair du coffre d'avant, et la page le nomme. Ce dossier sert aussi au nouveau coffre et aux autres coffres rangés à
  côté : il ne se retire pas en entier. Sur un disque SSD, un fichier effacé peut encore se retrouver, et BitLocker
  reste recommandé. En mode portable, kyfRev rouvre toujours le même dossier au démarrage : pour que le nouveau coffre
  soit celui-là, il faut retirer l'ancien dossier, puis donner son nom au nouveau, et la page le dit.
- **« Déchiffrer vers un dossier… »**, dans la carte Chiffrement. La page demande le mot de passe ou la clé de
  récupération, et le dossier où écrire le coffre en clair (à côté du coffre chiffré par défaut). Le secret est vérifié
  avant que le coffre ne se ferme ; la copie s'écrit dans « Coffre (en clair) » (« (2) » si le nom est pris). Ensuite,
  « Ouvrir le coffre en clair » l'ouvre, et « Revenir au coffre chiffré » montre l'écran de déverrouillage, sauf si ce
  poste a retenu sa clé. Le coffre en clair se lit sans mot de passe, ses sauvegardes aussi : la page le dit.
- **« Renouveler toutes les clés… »**, dans la carte Chiffrement, quand un mot de passe ou une clé a pu être vu. La page
  suit les trois étapes du chiffrement :
  1. **le secret actuel** (le mot de passe, ou la clé de récupération), puis « Garder ce mot de passe » (par défaut, et
     seulement si personne d'autre ne le connaît) ou « En choisir un nouveau », tapé deux fois. Avec la clé de
     récupération, il faut un nouveau mot de passe : elle ne peut pas en tenir lieu. Le secret est vérifié, et une
     nouvelle clé de données tirée, enveloppée par le mot de passe et par une nouvelle clé de récupération, sans rien
     écrire. L'identifiant du coffre ne change pas : c'est le même coffre ;
  2. **la nouvelle clé de récupération**, montrée une seule fois, comme au chiffrement ;
  3. **le renouvellement** : le coffre se ferme, puis tout le coffre est lu avec l'ancienne clé et écrit avec la nouvelle
     dans « Coffre (nouvelles clés) », à côté, relu et comparé. Les dossiers s'échangent ensuite : le coffre renouvelé
     prend le nom du coffre, et l'ancien devient « Coffre (ancien, à supprimer) ». Si le second déplacement échoue, le
     premier est défait, et la page dit où est le coffre renouvelé.

  « Rouvrir le coffre » l'ouvre avec le mot de passe donné ; sa clé est retenue sur ce poste si l'ancienne l'était. Les
  sauvegardes faites avant, l'historique du dossier synchronisé et l'ancien coffre s'ouvrent encore avec l'ancien secret,
  mais ne donnent plus la clé du coffre d'aujourd'hui : la page dit de les supprimer.
- **Le verrou du coffre source** est tenu pendant toute la conversion, sans y rien écrire : une autre fenêtre de kyfRev le
  trouve pris, comme s'il était ouvert.
- **Ce qui reste comme à l'outil** : une conversion n'efface jamais le dossier temporaire qu'une autre a laissé (coupée
  par une coupure de courant ou un plantage, par exemple), et une conversion vers le même nom refuse en le nommant ; le
  coffre de départ, lui, n'a pas changé. Le dossier temporaire porte un nom qui commence par un point, à côté de la
  destination. La fenêtre ne se ferme pas pendant la conversion. Un coffre qui s'ouvre au même moment, ou un brouillon
  qui ne s'enregistre pas (une définition incomplète, par exemple), garde le coffre ouvert : rien n'est converti, et, à
  la différence d'un verrouillage, aucun brouillon n'est abandonné.
- **Le dossier d'une conversion coupée** est noté, puis signalé au lancement suivant (rangée 61). Dès qu'une conversion a
  créé son dossier temporaire et l'a trouvé vide, avant tout fichier et avant son marqueur, l'application note son chemin
  réel (liens résolus), son identifiant (le numéro de série du volume et les 128 bits que Windows donne au dossier, lus par
  un handle), la destination à côté de lui, la sorte de conversion, l'heure et le nom du poste. Un identifiant qui ne se lit
  pas (FAT32, exFAT) manque à la note, sans arrêter la conversion. La note va dans
  les réglages de ce poste (`preferences.json`) : jamais dans le coffre, jamais dans l'export des réglages, et un import
  de réglages ne la remplace pas. Elle s'écrit sur le fil de la conversion, jamais par l'interface, que la fin de session
  peut faire attendre. Si elle ne s'écrit pas (le disque des réglages plein), la conversion se fait quand même, et le
  journal le dit, sans chemin. Quand la conversion rend la main (réussie, refusée, arrêtée par la fin de session, ou sur
  une erreur imprévue), l'application regarde si le dossier est encore là : parti, la note est oubliée ; resté, elle est
  gardée, et le message de la page ajoute « kyfRev le signalera au prochain lancement. », si la note est écrite ; le
  dossier parent ne répond plus (une clé débranchée), elle est gardée sans rien dire.
- **Au lancement**, hors du fil de l'interface, chaque dossier noté sur ce poste est vérifié, du plus ancien au plus
  récent : parti, il est oublié ; injoignable, sa note attend, et elle est oubliée après plus de 30 jours ; tenu par une
  conversion (son marqueur ouvert), il attend le lancement suivant, sans être signalé ; changé (voir plus bas), il est
  oublié sans qu'on y touche ; sinon, une bande le signale au-dessus de la page, une à la fois. Une copie portable ne
  regarde que les notes prises sur le poste où elle tourne. La liste tient 100 notes au plus : au-delà, la plus ancienne
  part. Le journal dit ce qui arrive à chaque dossier, jamais son chemin.
- **Le retrait**, par « Retirer… » sur la bande puis « Retirer » dans la confirmation, est la seule fois où l'application
  efface un dossier temporaire qu'aucune conversion en cours n'a créé. Il ne se fait que si toutes ces vérifications
  passent, refaites au moment d'effacer :
  1. c'est exactement le chemin noté : le chemin complet, comparé sans la casse, et aucun lien sur le chemin ne mène
     ailleurs ;
  2. c'est un dossier, pas un lien : ni jonction ni lien symbolique. Un dossier d'un service de synchronisation (un point
     d'analyse sans cible) passe ; un point d'analyse qui ne se lit pas compte comme un lien. C'est aussi celui que la
     conversion a créé : son identifiant est celui de la note, au lancement, puis de nouveau une fois le dossier tenu. Une
     note sans identifiant s'en passe ; un identifiant noté qui ne se lit plus garde la note et n'efface rien ; un
     identifiant mal formé dans les réglages fait ignorer la note, sans toucher au dossier ;
  3. son nom est celui d'un dossier temporaire de la destination notée, à côté d'elle ;
  4. aucune conversion n'y travaille : son marqueur, s'il est là, n'est tenu par personne ;
  5. ce n'est pas un coffre ouvert.

  Si l'une des trois premières échoue, rien n'est effacé, la note est oubliée, et une pastille le dit : « Ce dossier a
  changé depuis la conversion : kyfRev n'y touche pas. Retirez-le à la main si vous n'en avez plus besoin. » Un marqueur
  tenu arrête le retrait avant tout effacement : la fenêtre dit que « .kyfrev-conversion » est utilisé par un autre
  programme. Le retrait tient le marqueur tout du long, et tient ouverts le dossier et chacun de ses sous-dossiers
  pendant qu'il les vide : aucun ne peut être renommé en cours de route, ni ses dossiers parents. Il ne passe jamais par
  un chemin rebâti, que Windows pourrait lire autrement (un nom qui finit par un point le perd) : chaque dossier se liste
  par son handle, et chaque élément s'ouvre par son nom depuis le dossier tenu, sans suivre un lien, puis s'efface par
  son propre handle. Il ne suit donc ni un lien qui prend la place du dossier ou d'un sous-dossier, même posé sur place
  une fois ce sous-dossier vidé, ni un lien dedans : un lien ou une jonction, même cassés, sont retirés comme liens,
  jamais leur cible. Un lien posé avant le retrait sur un dossier parent change le chemin final du dossier : la
  vérification 1 le refuse, et rien n'est effacé. Il vide chaque sous-dossier avant de l'effacer, jamais d'un seul
  coup. Il relâche ensuite le marqueur, l'efface, puis efface le dossier par le handle qui le tient depuis le début. Rien ne passe par la Corbeille ; sur un disque SSD, un fichier effacé peut encore se retrouver. Le retrait
  s'arrête au premier élément qui résiste et le nomme par son chemin dans le dossier : utilisé par un autre programme,
  ou refusé, avec le message de Windows dans sa langue, jamais celui de l'exception, qui dirait le chemin complet en
  anglais. La note est alors gardée. « Annuler » l'arrête entre deux éléments : ce qui est retiré l'est, et la note est
  gardée. Un dossier parti entre-temps est oublié. Le retrait ne descend pas au-delà de 512 dossiers les uns dans les
  autres, pour ne pas faire déborder la pile : il s'arrête là, dit que le nom est trop long, et nomme le premier dossier
  de la branche, à retirer à la main.
- **Hors du champ** : les conversions de l'outil, qui ne notent rien ; un dossier noté sur un autre poste ; et, après un
  renouvellement, « Coffre (ancien, à supprimer) » et « Coffre (nouvelles clés) », qui ne sont pas des dossiers
  temporaires : la page du renouvellement les nomme.
- **Si le coffre ne se rouvre pas** après la conversion (un disque retiré, par exemple), l'accueil dit pourquoi et propose
  d'en ouvrir un autre.

## Le modèle de menace

Le chiffrement au repos protège **un coffre lu hors de l'application** : un disque volé, une copie dans le nuage ou sur une
clé USB, une sauvegarde égarée, un poste dont on a retiré le disque. Celui qui n'a ni le mot de passe, ni la clé de
récupération, ni la session Windows qui a retenu la clé, ne lit ni les titres, ni les textes, ni les annotations, ni les
noms des dossiers et des fiches.

### Ce qui se voit quand même

- **Le nombre et la taille des fichiers** : un objet par fichier du coffre, de la taille de ce fichier plus 32 octets, ni
  rembourré ni regroupé ; la taille de `index.kyf` grandit avec le nombre de chemins et leur longueur.
- **Les dates d'écriture** des objets et de l'index : on voit quand le coffre a changé, pas ce qui a changé.
- **L'en-tête** `kyfrev-chiffre.json` : l'identifiant du coffre, les réglages de la dérivation, les enveloppes de la clé.
  Rien qui permette de l'ouvrir sans secret.
- **Le verrou** `.suivi/verrou-info.json` : le poste, le processus et l'heure de la dernière ouverture.

### Ce contre quoi il ne protège pas

- **Un poste compromis pendant que le coffre est ouvert** : un logiciel espion, un administrateur, un enregistreur de frappe.
  Le texte déchiffré est en mémoire, et le mot de passe passe par le clavier.
- **La mémoire de l'application.** La clé de données et les textes y sont tant que le coffre est ouvert ; le verrouillage
  fait oublier les vues et efface la clé, mais le moteur web et le ramasse-miettes ne promettent pas d'effacer leurs copies.
  L'hibernation et le fichier d'échange de Windows peuvent en écrire une partie : seul **BitLocker** couvre ce cas.
- **Un mot de passe faible.** Argon2id en ralentit l'essai, il ne le rend pas impossible.
- **Celui qui peut écrire dans le dossier.** Un objet modifié, ou recopié sous un autre identifiant, est refusé, pas réparé.
  Un objet est lié à son coffre et à son identifiant, pas à une version : un objet plus ancien du même fichier, remis à sa
  place, s'ouvre encore. Mais il ne passe plus en silence : l'index retient l'empreinte de la dernière version écrite, et la
  santé du coffre nomme le fichier (voir « Les versions des objets »). Un index plus ancien remis à sa place avec ses objets,
  lui, passe encore : rien hors du dossier ne retient la dernière version de l'index. Et rien n'empêche d'effacer le dossier :
  le chiffrement ne remplace pas les sauvegardes.
- **Ce que l'utilisateur sort lui-même du coffre** : un export, un copier-coller (le presse-papiers et son historique), le
  coffre déchiffré. Le suivi, les annotations et les citations exportés sont en clair, et l'application le dit ; un schéma
  exporté aussi, comme son plan d'adressage et son image copiée : la fenêtre d'export et les annonces le disent. « Coffre complet (.zip) » est une sauvegarde, il garde le chiffrement du coffre.
- **Ce que le coffre en clair a laissé derrière lui.** Après « Chiffrer ce coffre… », le coffre d'origine et ses sauvegardes
  restent en clair jusqu'à ce que l'utilisateur les retire ; sur un SSD, un fichier effacé peut encore se retrouver. Un
  déchiffrement coupé net laisse une partie du coffre en clair dans son dossier temporaire : l'application le signale au
  lancement suivant, mais ne le retire que sur demande.
- **Les anciens secrets dans les sauvegardes.** Une sauvegarde garde l'en-tête de son jour : l'ancien mot de passe et
  l'ancienne clé de récupération l'ouvrent encore. Après la fuite d'un secret, les changer ne suffit pas : il faut déchiffrer
  puis chiffrer de nouveau, ce qui tire une nouvelle clé de données. Cela ne protège que le nouveau coffre : l'ancien coffre
  chiffré et les sauvegardes d'avant s'ouvrent toujours avec le secret fuité, et le dossier déchiffré reste en clair. Il faut
  les retirer aussi.

### Ce qui reste sur le poste, hors du coffre

| Emplacement | Ce qu'on y trouve | Ce qui y est fait |
|---|---|---|
| Le journal, `kyfRev.log` et `kyfRev.precedent.log` | Des événements, des erreurs | Le dossier du profil est masqué, et tout chemin qui entre dans le coffre s'arrête à son premier dossier (`fiches/…`). La conversion, le verrouillage et la sauvegarde du jour ne nomment pas le coffre ; un refus du disque s'y note par sa cause, sa nature et son code, pas par son message. Un arrêt inattendu y garde l'erreur entière, mais le nom du coffre y devient `<coffre>` : celui des coffres ouverts pendant la session et du coffre à rouvrir, et le dossier qui contient `fiches/`, `objets/`, `index.kyf`… Les dossiers qui contiennent le coffre restent lisibles. |
| Le profil du moteur web, `WebView2` | Ses réglages, ses caches de scripts | Le texte d'une fiche lui parvient par la mémoire, en `no-store`, jamais par un fichier ni par le stockage d'une page. Aucun rapport de plantage ne part chez Microsoft ; un plantage du moteur peut en laisser un dans ce dossier, avec un morceau de sa mémoire. |
| Le profil du moteur des extensions, `WebView2-extensions` | Ses réglages, un éventuel rapport de plantage | Comme `WebView2` : un plantage peut y laisser un morceau de sa mémoire, donc du texte donné à une extension. |
| Le dictionnaire de Windows, `%APPDATA%\Microsoft\Spelling` | Les mots ajoutés par l'utilisateur | Sur un coffre chiffré, le menu d'un mot, dans le code Markdown, propose « Accepter jusqu'à la fermeture de kyfRev », qui n'écrit rien et vaut, dans ce code, pour tous les coffres jusqu'à ce que l'application se ferme. Le texte mis en forme, souligné par le moteur web, ne le propose pas, continue de souligner un mot ainsi accepté et n'a plus de remplacement à proposer pour lui. Ce qui a été ajouté depuis un coffre en clair y reste. |
| `cles-retenues.json` | La clé retenue, si l'utilisateur l'a demandé | Protégée par Windows (DPAPI) : elle s'ouvre dans sa session, sur ce poste ; quiconque ouvre cette session ouvre donc le coffre. Avec Windows Hello, elle est en plus scellée par lui : il faut aussi le code PIN, le visage ou l'empreinte. |
| `seance.json` | Le chemin du coffre et des identifiants, pendant une séance | Aucun texte de fiche. |
| `preferences.json` | L'apparence ; les dossiers temporaires des conversions coupées (leur chemin, celui de la destination, la sorte de conversion, l'heure, le poste) | Aucun texte de fiche. Un dossier noté est oublié une fois parti ou retiré ; ces chemins ne vont jamais dans l'export des réglages. |
| `config-locale.json` | Le chemin du dernier coffre ouvert | Aucun texte de fiche. |
| `annonce-vue.json` | La dernière annonce de version prise (version et jour) | Aucun texte de fiche. Une annonce signée plus ancienne est refusée. |
| `catalogue`, dans les données locales | Les extensions téléchargées qui attendent leur installation | Aucun texte de fiche. |

La recherche n'y ajoute rien : elle relit le coffre de bout en bout, par son stockage, sans index ni cache, et les mots
cherchés ne vont jamais au journal.

Le correcteur d'orthographe de Windows reçoit le texte par la mémoire, à la demande, sur ce poste. La lecture à voix haute
aussi, par le moteur de voix de Windows.

Un dessin et un schéma passent par le moteur web comme le reste. Une extension installée lit ce que ses permissions lui
donnent, dans son propre profil, le réseau coupé : lui accorder la lecture d'un coffre chiffré, c'est lui faire confiance.

### La preuve, et ses limites

Le scénario `J8_nothing_of_an_encrypted_vault_stays_readable_on_the_disk` lance la vraie application sur un coffre chiffré
qui porte un marqueur unique par endroit (titre, texte, dessin, passage, commentaire, terme, explication, frappe). Elle
lit, écrit, cherche, verrouille, se ferme. Avant le lancement, fiche écrite, coffre verrouillé et application fermée, les octets
du dossier d'essai (coffre, sauvegardes, journal, profil du moteur web, dossier temporaire) sont cherchés : en UTF-8 et en
UTF-16 sans tenir compte de la casse, et en base64 aux trois alignements. Les noms de fichiers sont cherchés tels quels, sans
tenir compte de la casse. Un fichier que le moteur tient est passé tant que l'application tourne ; le dernier passage attend
que tout soit lâché, et exige de tout avoir lu. Un témoin laissé en clair doit être trouvé, faute de quoi la preuve serait vide.

Elle ne voit pas ce qui est compressé (un marqueur court reste en général entier dans le format des caches de Chromium, sans
garantie), ni ce qui est écrit hors du dossier d'essai : le dictionnaire de Windows a son propre essai, et le fichier
d'échange reste du ressort de BitLocker.

## Ce que les tests vérifient

- **Le verrouillage** : il montre l'écran de déverrouillage, ferme le coffre (plus rien ne s'y lit ni ne s'y écrit, son
  verrou est libéré) et fait tout oublier aux vues ; la clé retenue ne le rouvre pas, même par « Ouvrir un autre
  coffre… », son mot de passe si. Il se fait aussi derrière l'écran d'un autre coffre, jamais pendant une ouverture. Rien
  ne se verrouille sans coffre chiffré ouvert, ni deux fois à la fois ; ce qui s'écrit et n'a pas pu être enregistré,
  sur la page affichée ou dans une vue qui garde un brouillon, garde le coffre ouvert ; une séance en cours est gardée.
  Le commentaire, la définition, le dessin et le lien en cours sont enregistrés, une frappe du texte mis en forme qui
  n'a pas été relue garde le coffre ouvert, un schéma s'enregistre jusqu'au champ qu'on n'a pas quitté. Un départ
  pendant une ouverture verrouille dès que possible, sauf retour de l'utilisateur. La composition fait oublier toutes
  les vues qui gardent ce qu'elles ont lu. L'inactivité verrouille après le délai (jamais, sans délai), le départ
  de l'utilisateur tout de suite ; la session verrouillée ou le poste en veille, et rien d'autre, comptent comme un
  départ. Chaque vue, chargée sur un vrai coffre, n'en garde rien une fois oubliée, et se remplit de nouveau à sa
  prochaine ouverture ; une lecture partie avant l'oubli n'y remet rien. Le coffre chiffré libéré n'a plus d'index en clair.
  Un verrouillage, de lui-même, que ce qui s'écrit empêche, le dit par un avis, puis verrouille au regard suivant une fois
  le texte enregistré, et l'avis s'en va.

- **Les versions des objets** : une copie d'avant d'un objet, remise à sa place, s'ouvre mais est nommée, y compris d'une
  autre session et après un déplacement, jusqu'à ce qu'on la garde, sans que le fichier change ; un objet d'un autre fichier,
  absent ou qui ne s'ouvre pas, n'est pas une version et ne se garde pas. Un index sans empreinte ne compare rien ; un index
  du disque illisible laisse comparer celui de la mémoire. La version écrite par un autre poste est prise de son index à la
  fusion. Une réécriture dont l'index ne s'écrit pas garde le texte, et l'index suivant rattrape l'empreinte. La santé du
  coffre nomme le fichier, le compte parmi les problèmes, et ne garde rien en lecture seule.
- **Les vecteurs publiés** : AES-256-GCM (McGrew et Viega, cas 13 et 14) et PBKDF2-HMAC-SHA256 (RFC 7914, §11).
- **Argon2id** : recalculé par une seconde implémentation, indépendante de libsodium, qui doit rendre les mêmes octets.
- **Un fichier chiffré** : chaque octet modifié, un à un, est refusé, comme un fichier tronqué, un autre identifiant, un
  autre coffre ou une autre clé.
- **L'en-tête** :
  - un mauvais mot de passe, une autre clé de récupération ou une faute de frappe sont refusés ;
  - un réglage ou l'identifiant changés dans le fichier, comme un en-tête illisible, sont refusés ;
  - un nouveau mot de passe garde la même clé de données et retire l'ancien ;
  - une nouvelle clé de récupération ne change rien tant qu'elle n'est pas enregistrée, ne s'enregistre que sur l'en-tête
    qu'elle a lu, et retire alors l'ancienne.
- **La clé retenue** ne s'ouvre que pour son coffre, dans cette session. Rangée par l'application, elle n'est écrite que
  protégée ; elle ne sert qu'à son dossier, sous toute écriture du même chemin, et ni à une copie ni sur un autre poste ;
  une clé que Windows ne rend pas, un en-tête illisible ou une clé qui n'ouvre plus l'index ne rendent rien, et la
  dernière est oubliée. Un fichier des clés illisible ne retient rien, puis se réécrit.
- **L'ouverture d'un coffre chiffré** : sans clé retenue, il attend sa clé et rien n'est ouvert ; un mauvais mot de passe
  ou un index absent le laissent en attente avec la raison ; déverrouillé, il est le coffre ouvert comme un autre (sa
  journée, sa sauvegarde du jour, retenu pour le démarrage suivant) et rien de lui n'est en clair sur le disque. Retenue,
  sa clé l'ouvre au démarrage suivant sans rien demander ; une clé qui n'a pas pu être retenue n'empêche pas l'ouverture.
  Fermée, la session a libéré son stockage chiffré ; une session qui ne s'ouvre pas aussi.
- **L'écran de déverrouillage**, au démarrage, depuis l'accueil et depuis les paramètres : sans menu ni recherche, son
  champ vidé après chaque essai, la clé de récupération à la place du mot de passe, un autre coffre (chiffré ou non) à
  la place, et le retour au coffre resté ouvert. Il tient dans une fenêtre de 470 pixels de large, en clair et en
  sombre, et chaque champ et bouton a son nom.
- **Le coffre sur le disque** : rien ne nomme ni ne montre une fiche. Un objet altéré, un objet recopié sous un autre
  identifiant, un index d'un autre coffre ou une mauvaise clé sont refusés, et un chemin qui sortirait du coffre aussi. Un
  index qui nomme deux fois le même fichier, d'un format inconnu ou qui désigne un objet invalide est refusé.
- **Le stockage chiffré face au disque** : chaque opération (création, remplacement, lecture, taille, date, déplacement,
  renommage de casse, dossier, effacement, énumération, motif) donne le même résultat ou la même erreur sur le disque et
  dans un coffre chiffré, et les mêmes fichiers relus. Une suite d'écritures est coupée à chaque écriture, une fois puis
  net : après chacune, l'index en mémoire est celui du disque, et tout ce qu'il nomme se relit.
- **La session sur les deux stockages** : ses essais tournent sur le disque puis sur un coffre chiffré. Les treize
  scénarios comparés à la 0.x y donnent le même coffre, à l'octet près, et le disque d'un coffre chiffré n'y montre que
  son en-tête, son index, un objet par fichier et le verrou. Les exports du coffre de référence chiffré sont ceux de la 0.x.
- **Les sauvegardes** : celle du coffre de référence chiffré ne laisse lire ni titre, ni dossier, ni texte, se restaure en un coffre
  chiffré identique, et rend une fiche manquante ; une sauvegarde d'un autre coffre ou altérée ne rend rien. Un objet
  manquant n'empêche ni la sauvegarde, ni la restauration des autres fiches ; un objet qu'un effacement n'a pas pu retirer
  est nommé, et ne part dans aucune sauvegarde.
- **L'index relu** : une session ouverte sur un stockage qui a lu l'index avant l'écriture d'un autre processus voit cette
  écriture et ne la perd pas ; un index qui ne s'ouvre plus laisse le verrou libre.
- **La conversion** : le coffre de référence, chiffré puis déchiffré par le mot de passe et par la clé de récupération,
  revient à l'octet près, et la source n'a pas changé. Deux saisies différentes, un mot de passe trop court, une
  destination qui existe ou dans la source, un dossier qui n'est pas un coffre, un coffre ouvert dans kyfRev, un mauvais
  secret ou un objet altéré : rien n'est écrit, et aucun dossier temporaire ne reste.
- **La conversion coupée** : dans chaque sens, chaque écriture échoue à son tour, une fois puis net. La source n'a pas
  changé, aucune destination n'existe. Coupée une fois, la conversion ne laisse rien ; coupée net, elle laisse son dossier
  temporaire : la suivante refuse, le nomme et n'y touche pas, puis réussit une fois qu'on l'a retiré à la main. Un fichier
  tenu dans le dossier temporaire après la vérification fait échouer le renommage : le dossier reste avec son marqueur, et
  le message le nomme. Un dossier qui porte le nom exact d'un dossier temporaire de la destination, marqué ou non, quelle
  que soit la casse, laissé, tenu par une conversion en cours ou ouvert dans kyfRev depuis, fait refuser et n'est pas
  touché ; deux conversions vers la même destination : la seconde refuse, la première réussit. Un dossier qui n'a que le
  début de ce nom est laissé tel quel. Un dossier temporaire qu'un autre programme a pris ou rempli juste avant n'est pas
  celui de la conversion : elle refuse sans le vider. Un dossier voisin qui ne se lit pas fait refuser ; une erreur
  d'argument refuse et retire le dossier ; une erreur imprévue remonte, et la conversion suivante nomme le dossier resté ;
  une destination apparue avant le renommage final n'est pas touchée. Une source dans un dossier marqué est refusée,
  atteinte par son chemin, par une jonction, par un nom court ou par un lecteur substitué ; une source atteinte par un
  lecteur substitué sur un sous-dossier n'est pas touchée. La clé qui relit le coffre écrit est effacée, même quand la
  relecture échoue.
- **Le nettoyage face aux jonctions**, sur un vrai disque : le dossier temporaire remplacé par une jonction, même cassée, par
  un autre dossier ou par un fichier : rien n'y est effacé, et le message le dit. Un sous-dossier remplacé par une jonction
  pendant le nettoyage, une jonction « d » à côté d'un dossier « d. », le dossier temporaire vidé puis changé sur place en
  point de montage, le marqueur échangé contre un dossier piégé : ce qui est ailleurs reste intact. Un fichier tenu
  n'empêche pas d'effacer le reste ; un dossier tenu par un autre programme est vidé, et reste marqué ; un dossier qui ne
  s'ouvre pas reste, marqué et nommé.
- **Le dossier d'une conversion coupée** : dans chaque sens, la note est prise une fois, sur le dossier temporaire tout
  juste créé et vide ; refusée avant de le créer, la conversion ne note rien. Le dossier est noté par son chemin réel, à
  côté de la destination ; parti à la fin, il est oublié ; resté (un fichier tenu, une erreur imprévue), sa note est
  gardée et la page ajoute sa phrase. Une note qui ne s'écrit pas n'arrête pas la conversion, et un dossier parent qui
  ne répond plus garde la note. Sur un vrai disque, avec de vraies jonctions : un dossier noté, avec ou sans marqueur,
  est à signaler ; un marqueur tenu le retient ; un dossier parti est oublié, un dossier injoignable gardé ; un dossier
  qui a changé n'est jamais touché. Le compte de la confirmation n'entre pas dans une jonction. Le retrait retire les
  liens et les jonctions, même cassés, comme liens, et leur cible reste intacte ; un dossier « d. » est vidé lui-même,
  jamais la cible d'une jonction « d » posée à côté ; un sous-dossier vidé puis changé sur place en point de montage
  n'est jamais traversé : le retrait s'arrête, et le retire comme lien à l'essai suivant ; le marqueur part après tout
  le reste, le dossier en dernier. L'effacement à la fermeture, celui des volumes qui ne connaissent pas l'effacement
  immédiat (FAT32, exFAT), est essayé sur un volume NTFS, son refus simulé. Un fichier tenu l'arrête et est nommé par son chemin dans le dossier ; un fichier en lecture
  seule, par le message de Windows ; « Annuler » l'arrête entre deux éléments. Le journal ne contient aucun chemin. La
  bande tient à 470 × 540, 1280 × 720 et 3440 × 1440, sur l'accueil et dans l'espace de travail, et la fenêtre de
  retrait aux mêmes tailles, en clair, sombre, Ardoise et contraste élevé clair et sombre.
- **L'effacement empêché** : un objet tenu par un autre programme, qu'il soit celui du suivi, des annotations ou du texte
  d'une fiche, ou celui d'une fiche d'un dossier, n'arrête pas l'effacement : tout le reste est effacé, et l'erreur nomme
  ce qui est resté.
- **La casse des objets** : un objet renommé en minuscules garde sa taille, sa date, et sa place dans les sauvegardes. Dans
  un dossier sensible à la casse, un jumeau qui ne diffère que par la casse du nom, de l'extension ou du dossier reste hors
  des sauvegardes tant que l'objet écrit exactement `objets/<identifiant>.kyf` est là, et une archive qui contient les deux
  se lit par l'écriture exacte.
