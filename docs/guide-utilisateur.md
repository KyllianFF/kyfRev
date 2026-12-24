# Guide de kyfRev

kyfRev range vos fiches de révision en Markdown et vous les présente au bon moment, selon la méthode des J : J0, J1, J3, J7,
J14 et J30. Chaque étape tombe un nombre de jours après la révision réellement faite. Une fiche terminée est archivée, puis
rappelée de temps en temps pour la consolider.

Tout se passe sur votre ordinateur. kyfRev ne se connecte que si vous le lui demandez.

## Installer

Trois possibilités, sans droits administrateur :

- **Le [Microsoft Store](https://apps.microsoft.com/detail/9P73XBQM8N6J)**. Microsoft y signe kyfRev, et le Store le met à jour.
- **L'installateur**, `kyfRev-<version>-installation.exe`. Installez pour vous seul : c'est le choix proposé. Vos fiches vont
  dans `Documents\kyfRev`, ou dans vos données d'application si vous préférez.
- **La version portable**, `kyfRev-<version>-portable.zip`. Décompressez le dossier `MesRévisions` où vous voulez, clé USB
  comprise, et ouvrez `Application\kyfRev.exe`. Vos fiches sont dans `MesRévisions\Coffre`. kyfRev n'écrit rien dans votre profil.

Ces deux fichiers ne sont pas signés : Windows peut afficher un avertissement SmartScreen. Choisissez alors « Informations
complémentaires », puis « Exécuter quand même ».

WebView2, le moteur du texte mis en forme, est déjà présent sur Windows 11. S'il manque, l'installateur l'ajoute ; sans lui,
l'écriture s'ouvre en Markdown.

### Mettre à jour

Paramètres › À propos › « Rechercher une mise à jour » regarde si une version plus récente est publiée. Installé, kyfRev la
télécharge aussitôt et vérifie qu'elle est bien celle annoncée et signée, puis demande quand l'installer : « Redémarrer
maintenant » (kyfRev se ferme, s'installe sans rien vous demander et se rouvre) ou « Plus tard » (elle s'installe quand vous
fermez kyfRev). Vos fiches, vos réglages, le dossier et les raccourcis ne changent pas. Installé pour tous, Windows demande
l'autorisation d'un administrateur. Si un texte ne peut pas être enregistré et que vous revenez à lui, kyfRev reste ouvert,
rien ne s'installe, et la mise à jour attend la prochaine fermeture ; de même, sans avis, si le coffre se verrouille pendant
que kyfRev attend votre choix.

Avec « Rechercher une mise à jour au démarrage », coupé au départ, kyfRev regarde à chaque ouverture et vous propose
« Mettre à jour » ou « Retarder à la prochaine ouverture » ; rien ne se télécharge sans votre accord. La version portable,
elle, ne se met pas à jour seule : kyfRev ouvre la page de la nouvelle version.

Installé depuis le Microsoft Store, kyfRev est mis à jour par le Store : cette recherche n'y paraît pas, et l'outil
`kyfrev-coffre` n'est pas livré avec lui. kyfRev refuse alors d'ouvrir ou de créer un coffre, et de ranger des sauvegardes, dans
les données d'application de Windows (`AppData`) : elles y seraient perdues s'il était désinstallé.

kyfRev retient sur cet ordinateur la dernière annonce qu'il a prise (`annonce-vue.json`, parmi ses données). Une annonce signée
plus ancienne, qui pourrait être une copie d'avant servie pour cacher une mise à jour, est refusée : la recherche le dit, avec
les deux versions, et kyfRev continue comme avant. Réessayez plus tard.

### Désinstaller

Windows › Paramètres › Applications retire kyfRev. Vos fiches et vos sauvegardes ne sont jamais supprimées : le coffre reste
où il est. Le désinstallateur demande ensuite ce qu'il faut faire de vos réglages, c'est-à-dire ce que kyfRev retient sur
cet ordinateur hors du coffre (le dernier coffre ouvert, l'apparence, les raccourcis, les extensions installées, la clé
retenue d'un coffre chiffré) :

- **Supprimer mes réglages**, proposé d'abord : une prochaine installation repart de zéro. Elle ne rouvre pas votre coffre
  d'elle-même (rouvrez-le par « Ouvrir un coffre existant »), et un coffre chiffré redemande son mot de passe.
- **Conserver mes réglages** : une prochaine installation retrouve votre coffre et vos choix.

Seuls vos réglages sont concernés : ceux des autres personnes de l'ordinateur restent dans leur profil. Une désinstallation
sans question (silencieuse) les conserve, sauf avec l'option `/REGLAGES=supprimer`.

Installé depuis le Microsoft Store, kyfRev ne pose pas cette question : Windows efface vos réglages avec lui, et les textes
qu'il avait mis de côté quand un fichier `.md` ouvert hors du coffre n'a pas pu être enregistré ou a changé ailleurs. Vos
fiches et vos sauvegardes restent.

Que vous gardiez ou non vos réglages, kyfRev ne se lance plus avec Windows, sauf si c'est une autre copie, portable par
exemple, qui s'ouvrait ainsi. S'il était installé pour tous, la désinstallation ne retire ce lancement que du compte qui
désinstalle : celui de l'administrateur, si Windows vous a demandé son mot de passe. Dans les autres comptes, coupez d'abord
« Lancer kyfRev à l'ouverture de session » (Paramètres › Démarrage et barre d'état).

### Depuis une version 0.x

kyfRev reprend votre coffre sans conversion. Au premier lancement, il ouvre le dernier coffre de la 0.x et y écrit aussitôt.
**Faites d'abord une copie du dossier du coffre.** Une fois satisfait, Paramètres › À propos vous propose de retirer la 0.x ;
votre coffre n'est pas touché. N'installez pas « pour tous les utilisateurs » dans le dossier de la 0.x : l'installateur le refuse.

## Le coffre

À l'ouverture, kyfRev montre brièvement son logotype : les fiches se feuillettent, la dernière s'écrit, le nom arrive.
La toute première fois l'animation prend quelques secondes, ensuite un peu moins de trois ; un clic ou une touche la passe, et
elle ne joue pas quand les animations sont réduites (Paramètres › Apparence).

Pour voir kyfRev en marche avant d'écrire, l'accueil propose « Essayer avec un coffre d'exemple » : dix fiches inventées
sur six matières, déjà en cours de révision. Il se crée dans son propre dossier « Exemple », à côté du coffre prévu, et
ne touche jamais à vos fiches. Pour créer ou rouvrir votre coffre ensuite : Paramètres › Coffre et chiffrement. Dans un
coffre neuf, la carte « Premiers pas » d'Aujourd'hui propose aussi « Ouvrir un coffre d'exemple » : le même, au même
endroit ; votre coffre est seulement fermé, et se rouvre par Paramètres › Coffre et chiffrement › « Ouvrir un autre coffre… ».

Un coffre est un dossier : des fichiers Markdown et, dans `.suivi`, le calendrier de vos révisions. Ne modifiez pas `.suivi` à la
main. Paramètres › Coffre et chiffrement permet d'en ouvrir ou d'en créer un autre.

## Réviser

- **Aujourd'hui** liste ce qui est à réviser : fiches, passages, définitions, rappels. « Commencer » enchaîne le tout.
- En révision, le texte surligné et les mots en gras peuvent être masqués, pour vous forcer à les retrouver. Validez une fois la
  fiche relue, ou reportez-la.
- Une fiche sans gras ni passage ne montre d'abord que ses titres : rappelez-vous chaque partie, puis affichez-la (Entrée,
  Espace, ou un clic puis « Sûr » ou « Hésitant »). « Tout afficher » sert à relire seulement.
- **Un clic sur un trou** encore masqué pose une petite bulle : « Avant de voir, vous êtes : ». **Sûr** (ou 1) l'affiche
  en le disant pour la révision ; **L'écrire** (ou O) ouvre le champ dans ce trou-là, le curseur dedans. **Hésitant** (ou 2)
  laisse la bulle ouverte et y ajoute un **indice** : environ 30 % des lettres de chaque mot, tirées au hasard, à leur place
  (un mot d'une ou deux lettres reste caché), et un champ pour tenter votre réponse. **Plus d'indice** (ou ↓) montre 50 %
  puis 70 % des lettres, sans changer celles déjà montrées ; au dernier palier, **Voir** affiche le trou. Entrée compare
  votre réponse comme « L'écrire », Échap affiche le trou. C'est noté « hésitant » quoi qu'il arrive, et le même trou garde
  le même indice dans la journée. Une zone d'image n'a pas d'indice : « Hésitant » l'affiche. Échap ou un clic ailleurs referme la bulle sans rien afficher. Les trous se prennent ainsi dans l'ordre que vous voulez : texte, case cachée d'un tableau,
  passage, définition, zone d'une image. Au clavier, rien ne change : Entrée et Espace affichent directement le trou
  suivant.
- **Tapez votre réponse avant de la voir** : en révision, il suffit de taper ; le trou suivant devient un champ. Entrée
  compare et affiche (Entrée seule affiche, comme avant ; Échap referme le champ). Sous le trou, kyfRev dit **identique**,
  **presque** (une lettre en trop, en moins ou changée dans un mot d'au moins cinq lettres, jamais dans un nombre) ou
  **différent**, en marquant l'écart : la lettre en trop barrée et encadrée, celle qui manque soulignée. Majuscules,
  accents, espaces en trop, article en tête et point final ne comptent pas. Pour une phrase, il compte les mots retrouvés.
  « Je l'avais quand même » fait compter un écart comme retrouvé, pour cette fois : rien ne s'écrit dans la fiche. La
  bande résume (« 1 identique, 1 presque, 1 différent ») ; Valider et « J'avais oublié » restent seuls à décider. Le même
  champ existe pour une définition et pour un passage (sur leur carte), une case cachée d'un tableau et une zone d'image
  (sous l'image, avec son numéro ; là, kyfRev montre votre réponse à côté de la zone sans la comparer). Dans une case de
  tableau, la comparaison tient sur une ligne, au bout du texte de la case : le signe et le mot tapé, barré s'il diffère ;
  la phrase entière est dans l'infobulle, et « Je l'avais quand même » est le petit bouton coché (ou le clic droit).
- **Commandes abrégées** : un bloc de code marqué ` ```commandes ` (ou ` ```ios `) se révise ligne par ligne ; l'invite
  (`R1#`, `R1(config-if)#`) reste en vue, la commande se tape. kyfRev la compare avec la **table des abréviations** du
  coffre : « sh run » vaut « show running-config », « int g0/1 » vaut « interface GigabitEthernet0/1 » ; les numéros et
  les adresses comptent toujours. Cette table est une simple note du coffre, désignée par la ligne
  `<!-- kyfrev abreviations -->` juste au-dessus de son tableau (abrégé, puis complet) ; complétez-la comme une autre.
  Si le coffre n'en a pas, « Créer la table (Cisco IOS) », au-dessus de la fiche, la crée remplie. Une abréviation absente
  de la table donne « presque ».
- **Listes dans l'ordre** : la ligne `<!-- kyfrev liste ordre -->` juste au-dessus d'une liste numérotée la fait réviser
  élément par élément (couches OSI, messages DHCP, étapes d'une méthode). Ceux d'avant restent en vue, en pâle ; celui
  juste avant ressort ; le titre dit « 4 sur 7 », puis à la fin le compte du premier coup et ce qui est à revoir. Seul ce
  qui précède le tiret (« Discover — le client cherche un serveur ») est demandé. Inutile d'écrire la ligne : en Écrire,
  le curseur dans la liste, « À réviser dans l'ordre » (onglet Accueil, groupe Paragraphe ; sous « Plus » quand le ruban
  est réduit) la pose ou la retire, et Ctrl+Z la défait. Une petite flèche, à gauche du premier numéro, montre la liste
  marquée. Le même bouton sert dans la vue Markdown, et la liste du dehors est celle qui compte : une liste rangée dans
  un point d'une autre, ou dans une liste à puces, ne se marque pas seule.
- **Sûr ou hésitant, avant de voir** : toujours demandé, sans réglage. Avant de voir un passage, une définition ou une partie masquée, dites-le : **Sûr** (touche 1) ou
  **Hésitant** (touche 2) affiche aussitôt la réponse ; Entrée l'affiche sans rien dire. Dans une fiche à trous, la bulle d'un
  trou propose Sûr, Hésitant ou « L'écrire » (O), et 1 et 2 affichent le trou suivant. Le calendrier n'en dépend pas :
  Valider et « J'avais oublié » décident, comme avant. Si vous étiez sûr et l'aviez oublié, la révision suivante le dit
  une fois, au-dessus de l'élément (« La dernière fois (J7, le 21 nov.), vous étiez sûr, et vous l'aviez oublié. »). Dans
  Statistiques, « Sûr ou hésitant, avant de voir » compare la part retrouvée quand
  vous êtes sûr et quand vous hésitez, sur la période choisie pour les étapes (rien n'est chiffré sous 20 révisions), et
  « Voir » liste les éléments oubliés alors que vous étiez sûr.
- **Des exercices qui changent à chaque fois** : écrivez dans une fiche un bloc de code
  ` ```exercice type=sous-reseau `, avec, une par ligne, ses réglages (`masques: /24 à /30`, `adresses: privées` ou
  `toutes`). Les types : `sous-reseau` (une adresse et un masque ; réseau, diffusion, première adresse, nombre d'hôtes),
  `vlsm` (découper un réseau pour plusieurs besoins, du plus grand au plus petit, chacun à la suite ; `reseau: /24`,
  `besoins: 3`), `binaire` (`bits: 8`) et `hexadecimal` (`chiffres: 2`), dans les deux sens (`questions: 3`). En
  lecture, le bloc montre son type, un exemple d'énoncé et « Essayer ». En révision, l'énoncé du jour (le même toute la
  journée, un autre le lendemain) : tapez chaque réponse, puis « Corriger » (Entrée). Chaque champ dit « juste » ou
  « attendu : … », et la correction se déroule étape par étape, en disant d'où vient l'erreur. « Un autre énoncé »
  s'entraîne encore, sans compter. La bande résume « 3 sur 4 justes à l'exercice » : à vous de choisir entre Valider et
  « J'avais oublié ». Le bloc suit le calendrier de sa fiche ; rien ne s'écrit dans le fichier.
  Dans Écrire, sans passer par le Markdown : Insertion › Exercice ▾ (groupe Révision) insère l'un des quatre types au
  curseur. La feuille le montre en carte, comme en lecture ; un clic le choisit et ouvre l'onglet « Exercice » : le type
  (changer de type garde les réglages qui servent encore), ses réglages, « Un autre exemple » pour voir un autre énoncé, et
  « Supprimer ». Un réglage laissé à sa valeur conseillée ne s'écrit pas ; Ctrl+Z défait chaque changement. Au clavier,
  Entrée ouvre les réglages, Suppr retire l'exercice et Échap revient au texte ; le clic droit propose les mêmes actions.
  Dans une fenêtre étroite, l'exercice choisi remplace la barre courte par la barre « Exercice », dont « Régler » ouvre les
  réglages en tiroir, par le bas.
- **« J'avais oublié »**, à côté de « Valider » : la révision compte, mais l'étape recule d'un cran au lieu d'avancer (après un
  oubli à J7, la fiche revient à J3 trois jours plus tard). « Recommencer à J0 » reste pour repartir de zéro.
- **Réapprendre dans la séance** : en séance, ce que vous avez oublié revient une fois les autres faits. La barre de séance
  le dit (« 2 à revoir en fin de séance »), la bande aussi (« revient à J3, lun. 30 nov. · et une fois en fin de séance »).
  À la fin, « Pour finir : à revoir · 1 / 2 » : l'élément est de nouveau masqué ; « Je l'ai retrouvé » (Ctrl+Entrée, comme
  Valider) ou « Encore à revoir », qui le remet une fois de plus. Seul le premier essai compte pour le calendrier : ce second
  passage n'y change rien. « Terminer la séance » reste possible à tout moment, et le bilan dit ce que sont devenus ces
  oublis. Activé au départ, deux retours par élément et dix éléments au plus (au-delà, les plus anciens oublis d'abord) :
  Paramètres › Révisions, « En fin de séance », sur cet ordinateur. Hors séance, rien ne revient.
- **Les notions à ne pas confondre** : OSPF, EIGRP et RIP ; port d'accès et port trunk. Clic droit sur une fiche ou une
  définition, « Notions à ne pas confondre… » : nommez le groupe, ajoutez des fiches, des passages ou des définitions (le
  champ cherche à mesure). En séance, quand l'une est due, les autres viennent à sa suite sans compter pour le calendrier
  (décochez la case pour que seules celles qui sont dues se suivent) ; puis « Qu'est-ce qui les distingue ? » : écrivez-le si
  vous voulez, leurs définitions viennent côte à côte, et « Continuer ». Les groupes s'écrivent dans la fiche « Notions à ne
  pas confondre », à la racine du coffre, une simple note lisible et modifiable à la main : un titre `## Routage dynamique`
  par groupe, puis une ligne `- [[OSPF]]` par notion (`- [[Fiche]] « le passage »` pour un passage). Supprimer un groupe ne
  touche à aucune fiche.
- **Surlignez un passage** ou **créez une définition** depuis le texte : ils ont leur propre calendrier.
- **Un mot écrit nulle part** se définit quand même, depuis la vue Définitions : kyfRev propose de l'écrire dans un lexique
  (la fiche « Lexique » du dossier filtré, en simple note ; la section « Lexique » d'une fiche ; ou la fiche « Lexique » à la
  racine), montre la ligne à sa place dans l'ordre alphabétique, puis l'écrit et y accroche la définition par « Écrire et
  définir ».
- **Masquez des zones d'une image** : clic droit sur l'image, en lecture, puis « Masquer des zones… ». Tracez un rectangle
  sur chaque zone à retrouver ; en révision, elles sont cachées et se dévoilent une à une. Au clavier : Inser ajoute une
  zone, les flèches la déplacent, Maj et les flèches changent sa taille, Suppr la retire. Le même clic droit existe en
  écriture, dans le texte mis en forme.
- **Réglez une image** : en écriture, cliquez sur l'image ; tirez ses poignées pour la redimensionner, ou passez par
  l'onglet « Image » : « Rogner », hauteur et largeur en centimètres, place, zones masquées et description. Le fichier de l'image n'est pas modifié : « Rétablir » retire ces réglages.
- **Rognez une image à sa place** : « Rogner » (onglet Image, ou clic droit sur l'image) montre l'image entière là où elle
  est, ce qui est écarté sous un voile, avec huit poignées en L ; tirez-les, ou faites glisser le cadre. Le texte ne bouge
  pas. Entrée ou un clic hors de l'image garde le cadre, Échap rend l'image d'avant, Ctrl+Z défait ensuite. Le groupe
  « Rognage » du ruban (ou la barre « Rognage », quand la fenêtre est étroite) garde, annule, impose des proportions
  (libre, carré, 4:3, 16:9, d'origine) ou reprend l'image entière. Au clavier : Tab va d'une poignée à l'autre (les huit,
  puis le cadre), les flèches la déplacent de 1 % (avec Maj, de 10 %), et le lecteur d'écran dit la poignée et sa place
  (« Bord droit du cadre, à 82 % de la largeur de l'image »). Les zones masquées qui restent dans le cadre sont gardées,
  sur la même partie de l'image. Le double-clic sur une image ne rogne pas.
- La barre de révision permet aussi de valider à une date passée, ou de reporter à une date choisie.
- La première fois qu'une fiche s'ouvre en révision, une bulle au-dessus de « Valider » dit ce qu'il fait. « Compris » la
  ferme pour de bon ; « Ne plus montrer d'aide » coupe toutes les aides de la première fois.
- **Examens** : sur Aujourd'hui, « Examen… » fixe une date pour un dossier. « Resserrer… » ramène les échéances avant la veille,
  et peut remettre en révision les fiches archivées du dossier. Tant que l'examen n'est pas passé, une révision ne place
  jamais l'étape suivante après sa veille. Une fiche terminée revient une dernière fois la veille de l'examen, à l'étape
  « Veille », même si elle était archivée avant que vous fixiez la date. La ligne de l'examen dit combien de fiches déjà
  terminées reviendront. Validée ou oubliée, la fiche reste archivée ; non faite, elle disparaît après l'examen. Les fiches
  archivées à la main ou exclues des rappels ne reviennent pas.
- **Dossier ou étiquette** : sur Aujourd'hui, la liste à côté de « Tout / Fiches / Passages » restreint ce qui est à réviser,
  et la séance avec.
- **Suspendre** (dans « ⋯ » de la barre de révision) met une fiche ou un passage de côté sans rien perdre : il ne se présente
  plus à réviser, et attend dans « Suspendues », sur Aujourd'hui, jusqu'à « Reprendre ».
- **Zoom de la fiche** : le curseur en bas à droite, de 50 à 200 %. La taille de toute l'interface se règle à part, dans
  Paramètres › Apparence.
- **Nouvelle fiche** : dans la vue Carnet, un volet s'ouvre à droite (par le bas en fenêtre étroite), le Carnet restant
  visible. Le titre en haut ; « Dans … » pour choisir le dossier ; fiche de révision ou note ; ses étiquettes ; puis un modèle, dont la
  vignette montre l'allure (son contenu se lit au survol). Entrée crée la fiche, Échap ou un clic à côté referme le volet.
- **Capture rapide** : Ctrl+Alt+N (à activer dans Paramètres › Raccourcis), où que l'on soit, ou Ctrl+Maj+N dans kyfRev :
  une palette s'ouvre au-dessus de tout. Entrée note l'idée dans la Boîte de réception, Ctrl+Entrée en fait une fiche ;
  les flèches choisissent une autre action (note, recherche, réviser, ouvrir kyfRev). Échap la ferme.
- **Barre d'état** : Paramètres › Démarrage et barre d'état. Fermer peut réduire kyfRev près de l'horloge, et kyfRev peut
  se lancer avec Windows. Pour le quitter vraiment : clic droit sur son icône, « Quitter kyfRev ».
- **Rappel du jour** : Paramètres › Démarrage et barre d'état, « Rappel du jour » (coupé au départ), avec son heure. À
  cette heure, une fois par jour au plus, une notification de Windows part de l'icône de kyfRev : « 6 révisions aujourd'hui
  · 2 en retard », jamais un titre de fiche ; rien s'il n'y a rien à réviser. « Commencer » ouvre la séance, « Voir
  Aujourd'hui » et un clic sur son texte ouvrent Aujourd'hui (version portable, ou sans le raccourci du menu Démarrer :
  une bulle de l'icône, qu'un clic ouvre sur Aujourd'hui). Il faut que
  kyfRev tourne, même réduit : ordinateur éteint à l'heure choisie, le rappel vient au lancement suivant, le même jour. Coffre
  chiffré verrouillé, il dit seulement que des révisions vous attendent, avec « Ouvrir kyfRev ». « Ne pas déranger » de
  Windows le retient.
- **Aujourd'hui sur le téléphone** : Paramètres › Révisions, « Aujourd'hui, aussi en fichier » (coupé au départ, retenu sur
  cet ordinateur). kyfRev écrit `Aujourd'hui.md` à la racine du coffre, à son ouverture et chaque matin à 7 h s'il tourne :
  les fiches et les passages à réviser, une case par élément, les définitions dans un bloc replié. Votre synchronisation
  (Proton Drive, OneDrive…) le porte au téléphone, où n'importe quelle application Markdown l'ouvre ; ce n'est pas une
  fiche, il ne se révise pas. Cochez ce que vous avez revu (`[-]`, une case barrée, dit « J'avais oublié ») : à l'ouverture
  suivante, Aujourd'hui demande « 4 révisions faites ailleurs le 28/11 : les enregistrer ? ». Décochez ce que vous n'avez
  fait que survoler ; « Enregistrer » les valide au jour du fichier, puis le fichier est réécrit pour aujourd'hui. « Plus
  tard » repose la question à l'ouverture suivante : rien n'est compté sans votre accord, et le fichier n'est pas réécrit
  tant qu'elle attend. Si la synchronisation laisse une copie de conflit, ses cases sont lues aussi ; aucune copie n'est
  effacée. Un coffre chiffré refuse l'option : le fichier serait en clair, lisible sans votre mot de passe.
- **Ce qui reste à chaque étape** : dans Statistiques, pour J1, J3, J7, J14, J30, la Veille et les rappels, la part
  validée et la part « J'avais oublié », pour tout le coffre, un dossier ou une étiquette, sur 4, 12 ou 52 semaines. Une
  phrase dit l'étape la plus fragile. Sous 20 révisions, une étape n'a pas de chiffre. En dessous, tous les dossiers d'un
  coup : un clic sur une ligne la choisit en haut. Pour les rappels, « Fiche connue » compte comme validée, le reste comme
  un oubli. Tout vient de l'historique : rien n'est enregistré.
- **Qui résistent** : dans Statistiques, les fiches, passages et définitions oubliés au moins 4 fois depuis leur création,
  avec ce qu'on en sait (longue, sans commentaire, oubliée le même jour qu'une autre) et des pistes : « Découper la fiche… »
  (chaque partie cochée devient une fiche du même dossier, qui garde l'étape ; une partie qui porte un passage annoté ou
  une définition reste dans la fiche, et l'ancien texte est gardé dans ses versions), « Ajouter une question », « Ajouter
  une image » (elles ouvrent Écrire), et « Grouper avec « … »… » quand un élément est souvent oublié le même jour qu'un
  autre (il ouvre « Notions à ne pas confondre » avec les deux). Rien n'est suspendu ni modifié seul ; « Ne plus la
  signaler » la retire de la liste.
  Le nombre d'oublis et la ligne discrète d'Aujourd'hui se règlent dans Paramètres › Révisions, sur cet ordinateur.
- **Confirmations** : ce qui a abouti se dit dans une pastille au bas de la page, trois secondes ; la souris dessus la
  retient, Échap la ferme.
- **Une simple note** : « Nouvelle note », dans la vue Carnet. Elle s'écrit et se range comme une fiche, mais
  n'entre pas dans les révisions. La pastille « Notes » de la vue Carnet les montre ; « Mettre en révision », sur la note, en
  fait une fiche à apprendre, et « En faire une note » (dans « ⋯ ») fait l'inverse.
- **Lisser les échéances** (Paramètres › Révisions, coupé par défaut) pose les étapes longues sur un jour voisin moins chargé.
- **Charge** montre les 30 prochains jours, et permet de déplacer une échéance vers un jour moins chargé.
- **Étaler…**, sur Aujourd'hui : après une absence, gardez pour aujourd'hui les révisions les plus fragiles et répartissez les
  autres sur les jours suivants, sans dépasser le nombre par jour que vous donnez ; ou annoncez une pause, et ce qui tombait
  pendant ces jours part après votre retour. Le plan s'affiche avant d'être appliqué. Ce sont des reports : rien ne recommence.

## Écrire

Dans une fiche, « Écrire » ouvre le texte mis en forme ; le code Markdown s'affiche à côté si vous le demandez. L'enregistrement est
automatique, et l'historique garde les versions précédentes. Quand vous fermez kyfRev, il enregistre d'abord ce que vous
venez d'écrire ; s'il n'y arrive pas, il garde votre texte à part et vous le rend à la prochaine ouverture, ou reste ouvert
et dit pourquoi (voir « Protéger »). Le ruban insère images, tableaux, formules, dessins et schémas ;
Ctrl+Tab et Ctrl+Maj+Tab passent d'un de ses onglets à l'autre sans quitter le texte.
- **Quitter la fiche sans rien perdre** : changer de vue (le menu, les onglets, Ctrl+1 à 9, la recherche, un lien,
  « Retour », « Suivant » en séance) enregistre d'abord la fiche. S'il n'y a rien à enregistrer, la vue change aussitôt.
  Si cela prend plus d'une demi-seconde, la pastille « Enregistrement avant de quitter la fiche… » paraît et la saisie
  s'arrête ; une fiche tenue par un autre programme est réessayée cinq secondes. Ensuite, une fenêtre dit pourquoi et
  nomme la vue qui s'ouvrira : « Revenir à la fiche » (Entrée ou Échap) vous y laisse, le texte intact ; « Continuer sans
  enregistrer » ouvre la vue demandée : votre texte va dans l'historique de la fiche si le coffre peut l'y mettre, et la
  fiche garde le dernier enregistrement réussi. Tant que la fenêtre est
  ouverte, kyfRev réessaie toutes les deux secondes, et la vue s'ouvre seule dès que c'est enregistré. Une autre demande
  pendant l'attente change la vue qui s'ouvrira. Un fichier ouvert d'ailleurs suit la même règle. Les définitions, les
  schémas et les citations se quittent sans attendre : leur brouillon reste là au retour.
- **Un texte resté en attente** : si kyfRev s'est fermé avant d'avoir pu enregistrer une fiche, son texte revient à
  l'ouverture du coffre. La fiche n'a pas changé : il y est enregistré, et un avis le dit. Elle a changé depuis :
  Aujourd'hui l'affiche, et « Ouvrir la fiche » vous mène au choix habituel, avec la date de votre texte : « Comparer »,
  « Garder ma version » ou « Recharger la version du disque ». La version que vous ne gardez pas va dans l'historique. Tant
  que vous n'avez pas choisi, le texte attend. Une fiche encore tenue par un autre programme, ou présente en double, reste aussi signalée dans
  Aujourd'hui ; la passer en Écrire, une fois libre, l'enregistre.
- **Si le texte mis en forme ne répond pas** : « Afficher le Markdown » vous laisse dans le texte mis en forme, et un
  message le dit ; réessayez un peu après. S'il s'arrête, la fiche continue en Markdown, et le message dit si vos derniers
  mots peuvent manquer.
- Passer de Lire ou Réviser à Écrire, et revenir, garde l'endroit de la fiche : le paragraphe qui était en haut de l'écran
  y reste. Entre Lire et Réviser, le texte ne bouge pas, même quand la barre du texte à trous paraît au-dessus. Le passage
  se fait en fondu enchaîné ; animations réduites ou coupées (Paramètres › Apparence), il est net, au même endroit.
- Dans une formule, `\ce{…}` écrit de la chimie : `$\ce{2H2 + O2 -> 2H2O}$`, `$\ce{SO4^2-}$`.
- En lecture, une formule est dessinée à la taille et dans la couleur du texte. Ce que le dessin de kyfRev ne connaît pas
  (`\boxed`, `\xrightarrow`…) est dessiné comme dans l'éditeur, par KaTeX, à l'écran comme à l'impression. Une formule fausse
  reste écrite telle quelle, en code ; une bulle dit qu'elle est montrée sous sa forme de texte.
- Les tailles sont en points, comme dans un traitement de texte : 12 pour le texte, 20, 16 et 14 pour les titres 1 à 3 ;
  le titre 4 a la taille du texte, en italique. « Taille du texte des fiches », dans les Paramètres, grandit le tout.
- Une flèche dans la marge, à côté d'un titre, replie ou déplie tout ce qui est sous lui, sous-titres compris
  (Alt+Maj+« - » et Alt+Maj+« + »). Le repli n'est pas enregistré dans la fiche.
- Sur une feuille sans fin, le texte garde la colonne choisie (Paramètres › Apparence, « Largeur du texte ») ; un tableau,
  une image seule sur sa ligne ou un dessin plus large qu'elle garde sa largeur, jusqu'à celle de la colonne « Large », et
  dépasse autant de chaque côté, en lecture comme en écriture, où la feuille s'élargit d'autant. Sur un papier, sur une
  feuille A4, A5 ou A6, ou dans une fenêtre qui n'a que la place du texte, il reste dans la colonne.

L'onglet « Mise en page » du ruban donne une feuille à la fiche : sans fin (par défaut), A4, A5 ou A6, en portrait ou en
paysage, avec des marges étroites, normales, larges ou sur mesure. Le choix vaut pour toutes les fiches ou pour la fiche
ouverte seule. Celle de la fiche s'écrit dans la fiche, en première ligne (un commentaire que les autres outils
Markdown n'affichent pas, et que kyfRev ne montre pas) ; celle de toutes les fiches est rangée dans le coffre : tous vos
postes les suivent. Avec une feuille, la fiche se lit et s'écrit en pages, comme dans un traitement de texte : un
paragraphe, un bloc de code ou une citation se coupent entre deux lignes, avec au moins deux lignes de chaque côté (jamais
une ligne seule en bas ou en haut d'une page) ; un titre reste avec ce qui le suit ; une liste se coupe entre deux puces ;
un tableau court sur plusieurs pages sans qu'une ligne soit coupée ; une image, une formule ou un schéma ne se coupent
jamais, et un trop haut rétrécit pour tenir sur une page. La coupe est la même à l'écran, en lecture et à l'impression
(en révision, les paragraphes restent entiers, pour laisser leur place aux réponses). Sous la fiche, en Écrire et en Lire,
« Page 3 sur 7 » dit la page où l'on est (celle du curseur, ou celle du milieu de l'écran ; « 3/7 » quand la fenêtre est
étroite) : un clic ouvre « Aller à la page », où Entrée y va et Échap ferme. « Ajuster à la largeur » règle le zoom pour
que la feuille tienne dans la fenêtre. Avec une feuille, l'onglet Insertion propose « Saut de page » (la suite commence la
page suivante) et « Page blanche » (une page entière reste vide) ; un clic droit sur leur marque propose de la supprimer ; un tableau coupé répète son en-tête en haut de chaque
page, et une citation coupée dit « suite ».

Ctrl+P enregistre la fiche, puis ouvre « Imprimer » (si l'enregistrement échoue, il ne s'ouvre pas, et le message
au-dessus du texte dit pourquoi) : l'imprimante, le nombre de copies, les feuilles (toutes, ou certaines par leurs numéros :
« 1-2, 4 »), le recto verso (bord long ou bord court), le format du papier (A4, A5 ou A6, par défaut celui de la fiche),
l'orientation, les marges (par défaut celles de la fiche) et les numéros de page en bas, au format 1/4. L'aperçu montre
chaque feuille telle qu'elle sortira, et se refait quand vous changez de papier. Une fiche restée en feuille sans fin
s'imprime en A4, ou sur le papier choisi dans Paramètres › Feuilles › Impression, qui règle aussi ce que la fenêtre propose
d'abord : recto verso, numéros, marges. L'impression est toujours en thème clair, sur fond blanc.

Le groupe « Papier » de l'onglet Mise en page pose une feuille de papier derrière le texte : unie, à petits carreaux, à
grands carreaux, lignée, à points ou millimétrée. Le choix vaut pour toutes les fiches du même type de feuille (sans
fin, A4, A5, A6) ; le bouton à côté du zoom l'allume et l'éteint. C'est un décor de l'écran : il ne s'imprime pas.

Sur un papier réglé, le texte se pose sur les lignes, en lecture, en révision et en écriture : une ligne de texte par
ligne du papier (une sur deux sur les petits carreaux, les points et le millimétré). **Entrée** laisse une ligne vide,
**Maj+Entrée** passe à la ligne du dessous. Un tableau, une image ou un bloc de code prennent la place qu'il leur faut ;
le texte reprend ensuite sur la première ligne entière. Un tableau a un fond plein, pour rester lisible.

Paramètres › Feuilles règle tout cela pour toutes les fiches : la feuille, l'orientation, les marges, le papier de chaque
type de feuille, le zoom des fiches et la **police d'écriture** (sans empattements, avec empattements, manuscrite, au
feutre, à chasse fixe). Chaque papier a sa police conseillée, qu'un bouton applique. Un aperçu montre ce que cela donne.
La mise en page de toutes les fiches y est rangée dans le coffre ; le papier, le zoom et la police restent sur cet
ordinateur. La carte « Écriture » coupe le soulignement des fautes, ou choisit ses langues (français, anglais, ou les
deux : un mot juste dans l'une n'est pas souligné).

Dans Paramètres, les sections sont à gauche, rangées par portée : ce qui est retenu sur cet ordinateur (Apparence,
Lecture, Feuilles, Menu, Raccourcis), ce qui appartient au coffre ouvert (Révisions, Modules et extensions, Coffre et
chiffrement, Sauvegardes et exports), et À propos. Apparence règle le thème (comme Windows, clair, sombre, ou « Ardoise » : un sombre neutre où le bleu marque ce qui est
choisi, celui que prend « Comme Windows » quand Windows est en sombre), la taille de l'interface, le texte des fiches
(taille, interligne, police, largeur de la colonne) et l'accessibilité ; Lecture, le mode dans lequel une fiche s'ouvre (Lire, Réviser si elle est due, Écrire, ou comme la dernière fois), les mots
définis et la voix. Démarrage et barre d'état choisit aussi la première vue : Aujourd'hui, le Carnet ou la dernière ouverte. Raccourcis change dix raccourcis
clavier ; Menu change l'ordre des vues du menu, et celles qu'il montre : décochez une vue pour la retirer du menu, elle
s'ouvre toujours par la recherche (Ctrl+K) et par son raccourci Ctrl+chiffre, qui suit ceux des vues montrées ; Aujourd'hui
reste toujours. « Chercher un réglage », en haut de la liste, trouve un réglage par quelques lettres, ouvre sa section et l'y entoure. Dans une
section retenue sur l'ordinateur, « Rétablir les réglages d'origine » remet ceux de cette section ; « Annuler » les rend tant
que vous y restez. À propos › « Réglages de cet ordinateur » les exporte dans un fichier .json, à importer sur un autre
poste (rien du coffre n'y est) ; un import se défait par « Annuler », juste après.

## Retrouver

- **Carnet** montre vos dossiers à gauche et les fiches du dossier choisi au milieu, rangées sous le nom de chaque
  sous-dossier ; « À réviser » réunit celles du jour et celles en retard. Glissez une fiche sur un dossier pour l'y ranger.
  En fenêtre étroite, le bouton au-dessus de la liste ouvre les dossiers. La recherche porte sur tout le coffre, dans le
  texte, sans tenir compte des accents ni de la casse.
- **Ctrl+K** cherche partout : commandes, fiches, passages, définitions, citations.
- Le panneau **« Fiches qui mènent ici »** montre les liens entrants ; survolez un lien pour voir un aperçu de sa fiche.

## Échanger

- **Partager** une fiche : page web, PDF, Markdown, archive avec images, texte, presse-papiers.
- **Importer** un dossier de notes, Obsidian par exemple, depuis la vue Fiches. Les liens `[[…]]`, les encadrés `> [!note]` et le
  surlignage `==…==` sont convertis ; les commentaires `%%…%%` ne sont pas repris, et le bilan le dit.
- **Ouvrir un fichier Markdown d'ailleurs** : un fichier `.md` hors du coffre (un cours téléchargé, par exemple) s'ouvre
  dans kyfRev d'un double clic, par « Ouvrir avec », ou glissé sur son icône. Un bandeau dit qu'il n'est pas dans votre
  coffre, avec son chemin et « Montrer dans l'Explorateur ». Il se lit, et « Écrire » le modifie à sa place, enregistré comme
  une fiche (rien n'est écrasé s'il a changé ailleurs entre-temps). Réviser, surligner et définir attendent qu'il soit dans
  le coffre ; ses images ne se lisent que dans son dossier. « Ajouter au coffre… » le copie (par défaut) ou le déplace dans
  le dossier choisi, avec ses images, en fiche de révision ou en simple note, puis l'ouvre comme les autres ; un coffre
  chiffré n'en reçoit qu'une copie. Pour que kyfRev soit proposé pour les fichiers `.md` : Paramètres › Démarrage et barre
  d'état, « Ouvrir les fichiers .md avec kyfRev ». Windows garde le dernier mot : c'est lui qui demande quelle application
  les ouvre d'un double clic. La désinstallation retire ce réglage.
- **Exporter** le suivi, les annotations, les citations ou le coffre complet depuis Paramètres › Sauvegardes et exports.
- **Réviser ailleurs** : au même endroit, « Passages et définitions pour Anki » donne un fichier à importer dans Anki ou
  AnkiDroid, et « Échéances pour un agenda » un fichier `.ics`. Ce sont des copies à sens unique : ce que vous faites
  ailleurs ne revient pas dans kyfRev. L'agenda contient les titres de vos fiches.

Ce qui sort est en clair, même depuis un coffre chiffré, sauf le coffre complet.

## Protéger

- **La corbeille** garde ce que vous supprimez. Seule une suppression définitive, confirmée, l'efface.
- **Fermer sans rien perdre** : à la croix, avec Alt+F4 ou par « Quitter » de l'icône de la barre d'état, kyfRev enregistre
  d'abord ce qui s'écrit (une fiche, un fichier ouvert d'ailleurs, un schéma, une définition, une citation, un commentaire). Si cela
  prend plus d'une demi-seconde, la pastille « Enregistrement avant de fermer… » paraît et la saisie s'arrête. Une fiche
  tenue par un autre programme, comme la synchronisation ou l'antivirus, est réessayée cinq secondes. Ensuite, kyfRev se
  ferme : le texte de la fiche est gardé à part, dans le coffre (chiffré s'il l'est), et revient à la prochaine ouverture.
  Il en va de même, sans attendre, si la fiche a été modifiée hors de kyfRev. Si le texte ne peut être ni enregistré ni
  gardé à part (disque plein, coffre introuvable, fiche disparue), ou si ce n'est pas celui d'une fiche, une fenêtre dit pourquoi : « Revenir » (Entrée ou Échap) garde kyfRev ouvert et vous
  ramène au texte ; « Fermer sans enregistrer » laisse ce texte et passe au suivant, s'il en reste, puis ferme. Tant que la
  fenêtre est ouverte, kyfRev réessaie toutes
  les deux secondes quand la cause peut passer d'elle-même (fiche tenue, disque plein, disque du coffre débranché) et se
  ferme dès que c'est enregistré. Si une fiche modifiée hors de kyfRev n'a pas pu être gardée à part, « Choisir la version » vous y ramène, et
  « Fermer » met votre version dans son historique avant de fermer. Ce que la page affichée n'a pas pu enregistrer vient
  toujours en premier, ce qui demande un choix avant ce qui attend, et « Revenir » y reste ; plusieurs textes en attente
  passent ensuite un par un. Si la fenêtre est venue au bout de cinq secondes, pendant un enregistrement qui durait encore,
  elle ne dit que ce que kyfRev savait alors : une fois tout laissé, il vérifie encore chaque vue avant de fermer, et un
  autre texte peut s'afficher. Pendant l'attente, la croix, la frappe, la navigation (le menu, même montré au survol, les
  onglets, la recherche), les commandes de la barre (thème, plein écran) et la capture rapide sont arrêtées ; la fenêtre se
  réduit, s'agrandit et se zoome toujours, et le raccourci de verrouillage répond. Un fichier .md ouvert à ce moment ramène
  la fenêtre ; il s'ouvre au retour si le texte où l'on revient est enregistré, sinon il est oublié : rouvrez-le une fois le
  texte réglé. Si le coffre se verrouille pendant que la fenêtre attend votre choix, la fermeture s'arrête et le
  verrouillage se fait comme d'habitude. Si vous fermez kyfRev pendant qu'il se verrouille, il attend la fin, sous la
  pastille : verrouillé, il se ferme ; resté ouvert, la fermeture reprend. Si le verrouillage attend une longue opération sur
  le coffre, la fenêtre « Votre texte n'est pas encore enregistré » paraît au bout de cinq secondes, sans nommer aucun texte :
  « Revenir » garde kyfRev ouvert et le verrouillage continue, « Fermer sans enregistrer » ferme kyfRev.
- **Changer de coffre sans rien perdre** : « Ouvrir un autre coffre… » et « Créer un nouveau coffre… » (Paramètres ›
  Coffre et chiffrement) suivent la même règle, pour toutes les vues. « Revenir » garde le coffre actuel ; « Continuer sans
  enregistrer » ouvre l'autre.
- **Arrêter Windows sans rien perdre** : à l'arrêt, au redémarrage ou à la déconnexion, kyfRev enregistre d'abord ce qui
  s'écrit, trois secondes au plus ; une fiche tenue par un autre programme est réessayée pendant ce temps. Si tout est
  enregistré, ou gardé à part, Windows continue. Sinon, kyfRev retient Windows : son écran liste kyfRev avec la raison « Un texte n'est pas
  enregistré. », sans titre de fiche, et la fenêtre de kyfRev revient, même cachée dans la barre d'état, avec le message
  habituel. Si le texte s'enregistre pendant ce temps (fiche libérée, place retrouvée), ou si vous choisissez « Fermer sans
  enregistrer », kyfRev se ferme ; il ne relance pas un arrêt que vous avez annulé sur l'écran de Windows. « Revenir »
  garde kyfRev ouvert, et il ne retient plus Windows. Une mise à jour prévue ne s'installe pas pendant un arrêt, même quand
  kyfRev se ferme après l'avoir retenu : elle attend la prochaine fermeture. Limite connue : si personne ne touche à
  l'écran de Windows, Windows peut arrêter quand même au bout de quelques secondes. kyfRev fait alors un dernier essai de
  trois secondes ; ce qui ne s'écrit pas est perdu. Pendant une conversion du coffre (« Chiffrer ce coffre… »,
  « Déchiffrer vers un dossier… », « Renouveler toutes les clés… »), kyfRev retient aussi Windows, avec la raison
  « Le coffre est en cours de chiffrement. », « Le coffre est en cours de déchiffrement. » ou
  « Les clés du coffre sont en cours de renouvellement. », et sa fenêtre revient si elle était réduite. La conversion
  finie, réussie ou non, il ne retient plus Windows et reste ouvert sur le résultat : relancez l'arrêt si vous l'aviez
  annulé. Si Windows arrête quand même, kyfRev arrête la conversion entre deux fichiers et efface son dossier
  temporaire, dix secondes au plus : rien n'est laissé en clair, et la source n'a pas changé. Au-delà, le dossier
  reste, comme après une coupure de courant : kyfRev le signale au lancement suivant (voir **Une conversion coupée**,
  plus bas). Tant qu'il est là, une conversion vers la même destination refuse et le nomme.
- **Les sauvegardes** se font chaque jour à l'ouverture, dans le dossier `Sauvegardes` à côté du coffre, ou dans celui choisi
  sur cet ordinateur (Paramètres › Sauvegardes et exports › « Changer… »). Elles sont gardées 14 jours, 8 semaines et
  24 mois, une durée qui se règle au même endroit : la raccourcir montre d'abord ce qui partirait, et rien ne part sans
  votre accord.
- **Santé du coffre** signale les fichiers déplacés, les liens cassés et les annotations à vérifier ; son entrée du menu
  porte le nombre de points qui attendent une décision. Dans un coffre chiffré,
  elle nomme aussi les fichiers revenus à une version plus ancienne que la dernière écrite par kyfRev (une copie d'avant remise
  à leur place, ou une écriture d'un autre poste pas encore arrivée) ; « Garder cette version » en fait la dernière, sans
  rien changer au fichier.
- **Chiffrer** : Paramètres › Coffre et chiffrement › « Chiffrer ce coffre… » crée une copie chiffrée dans un nouveau dossier. **Notez la clé de
  récupération** : sans elle et sans le mot de passe, le coffre est perdu. Le coffre en clair reste en place tant que vous ne le
  retirez pas. Ctrl+Maj+L verrouille à tout moment. Si une fiche est tenue par un autre programme, kyfRev
  réessaie cinq secondes, sous la pastille « Enregistrement avant de verrouiller… ». Ensuite, un avis dit que le coffre
  n'est pas encore verrouillé : kyfRev réessaie toutes les deux secondes et le verrouille dès que c'est enregistré, sauf si
  vous tapez ou cliquez dans kyfRev entre-temps. Pour un conflit ou un disque plein, le coffre reste ouvert et un avis le
  dit ; réglez-le, puis verrouillez. Une définition ou une citation inachevée est abandonnée.
  Ce que le chiffrement protège, et ce qu'il ne protège pas, est écrit dans [le modèle de menace](chiffrement.md#le-modèle-de-menace).
- **Windows Hello** : si Windows Hello est configuré sur l'ordinateur, la case « Ouvrir avec Windows Hello sur cet
  ordinateur » de l'écran de déverrouillage retient la clé du coffre, scellée par Windows Hello. Le coffre ne s'ouvre
  jamais seul : au démarrage comme après un verrouillage, « Ouvrir avec Windows Hello » demande votre code PIN, votre
  visage ou votre empreinte. « Utiliser le mot de passe » reste à un clic.
- **Renouveler toutes les clés** : si votre mot de passe ou votre clé de récupération a pu être vu, Paramètres › Coffre et
  chiffrement › « Renouveler toutes les clés… » tire une nouvelle clé pour tout le coffre, avec le même mot de passe ou un
  nouveau, et une nouvelle clé de récupération à noter. Changer seulement le mot de passe ne suffit pas : l'ancienne clé
  de récupération ouvrirait encore le coffre.
- **Une conversion coupée** : chiffrer, déchiffrer ou renouveler les clés écrit d'abord dans un dossier temporaire, à côté
  de la destination, dont le nom commence par un point. Coupée net (une coupure de courant, un plantage, un arrêt de
  Windows qui passe outre), la conversion laisse ce dossier ; après un déchiffrement, une partie du coffre s'y lit sans
  mot de passe. Votre coffre, lui, n'a pas changé. Si la conversion s'arrête sur une erreur sans pouvoir retirer ce
  dossier (un fichier tenu par un autre programme), son message le nomme et ajoute « kyfRev le signalera au prochain
  lancement. ». Au lancement suivant, une bande paraît au-dessus de la page, même sur l'accueil ou l'écran de
  déverrouillage : « Un déchiffrement interrompu a laissé une partie du coffre en clair dans « … » : elle se lit sans mot
  de passe. », « Un chiffrement interrompu a laissé un coffre chiffré inachevé dans « … ». Votre coffre n'a pas
  changé. » ou « Un renouvellement des clés interrompu a laissé un coffre inachevé dans « … ». Votre coffre garde ses
  clés. ». Elle donne le nom du dossier ; son chemin complet s'affiche au survol du texte. Elle ne prend pas le clavier :
  Tab y arrive avant la page, et le lecteur d'écran la lit une fois. S'il reste plusieurs dossiers, ils passent un par
  un, le plus ancien d'abord. « Afficher dans l'Explorateur » ouvre le dossier où il se trouve, le dossier resté
  sélectionné, et la bande reste. La croix, « Plus tard », ferme la bande pour cette fois : rien n'est oublié, elle
  revient au lancement suivant tant que le dossier est là.
- **Retirer le dossier resté** : « Retirer… », sur la bande, ouvre « Retirer ce dossier ? », avec le nom du dossier, son
  chemin complet et ce qu'il contient (« 714 fichiers · 180 Mo »). « Retirer » efface ses fichiers pour de bon, sans
  passer par la Corbeille de Windows : cela ne se défait pas. Entrée ne le déclenche pas ; « Annuler » ou Échap ferme
  sans rien effacer. Pendant le retrait, la fenêtre reste ouverte et le bouton dit « Retrait… » ; « Annuler » l'arrête
  entre deux fichiers et ferme la fenêtre : ce qui est effacé l'est, et la bande reste. Une fois le dossier retiré, la
  pastille « Dossier retiré. » le dit, et le dossier suivant paraît, s'il y en a un. Si un fichier résiste, la fenêtre
  reste ouverte avec « Le dossier n'a pas pu être retiré entièrement », le fichier en cause et la raison : fermez le
  programme qui l'utilise (un aperçu de l'Explorateur, la synchronisation), puis « Réessayer ». Ce qui reste est encore
  signalé au lancement suivant. kyfRev ne retire que le dossier qu'il a noté, à l'endroit exact où la conversion l'a
  créé, et n'efface rien au-dehors : un lien posé dedans, ou à la place d'un de ses dossiers pendant le retrait, est
  retiré comme lien, sans toucher à ce vers quoi il mène. Un dossier qui a changé depuis (remplacé par un lien,
  par exemple) n'est jamais vidé : la pastille « Ce dossier a changé depuis la conversion : kyfRev n'y touche pas.
  Retirez-le à la main si vous n'en avez plus besoin. » le dit, la bande s'en va et kyfRev l'oublie. Un dossier ouvert
  comme coffre dans kyfRev n'est pas vidé non plus, ni un dossier qu'une conversion utilise encore.
- **Ce que kyfRev retient de ces dossiers** : le chemin du dossier, sa destination et la sorte de conversion, notés dès la
  création du dossier, avant tout fichier, parmi les réglages de cet ordinateur. Rien n'en va dans le coffre, ni dans le
  fichier qu'exporte À propos › « Réglages de cet ordinateur ». Un dossier parti est oublié sans rien dire. Un dossier sur
  un disque débranché attend son retour, sans bande ; injoignable depuis plus de 30 jours, il est oublié. kyfRev retient
  100 dossiers au plus : au-delà, le plus ancien part. Si la note ne peut pas s'écrire, la conversion se fait quand même,
  sans la phrase « kyfRev le signalera au prochain lancement. ». Ce qui n'est pas couvert : les conversions de l'outil
  `kyfrev-coffre`, qui ne note rien (son message nomme le dossier resté ; retirez-le à la main), et les dossiers notés
  sur un autre ordinateur : une copie portable ne regarde que ceux de l'ordinateur où elle tourne.

## Ajouter

Paramètres › Modules et extensions active les citations du jour et les schémas réseau, et installe des extensions, depuis un dossier
ou depuis le catalogue signé. Une extension n'a jamais le réseau, et demande chaque permission.

La vue Schémas réseau montre chaque schéma en carte : son aperçu, son nom, une ligne (« 10 équipements · 4 pages ·
modifié hier ») et ses étiquettes ; « Cité dans 3 fiches » et « 1 point à vérifier » ne paraissent que s'il y a lieu. Un
clic sur la carte ouvre son détail. Au survol, ou quand la carte a le clavier, « Modifier » ouvre l'éditeur et « ⋯ » le
reste des actions, les mêmes qu'au clic droit (ou touche Menu) : Renommer, Épingler, Étiqueter…, Dupliquer, Ajouter à un
schéma…, Enregistrer comme modèle…, Copier l'image, Exporter…, Imprimer…, Archiver, Supprimer…. Les petits traits au bas
de la vignette sont les pages du schéma : au survol, la vignette les montre l'une après l'autre. Un double clic sur le
nom (ou F2) le renomme sur place : Entrée garde, Échap annule. Un schéma épinglé reste en tête, sous « Épinglés ».

Au-dessus des cartes, la recherche trouve un schéma par son nom, ses équipements, leurs adresses, ses étiquettes et les
fiches qui le citent. Les puces filtrent par étiquette (un schéma qui porte l'une des étiquettes choisies) et par « À
vérifier » (le diagnostic y trouve un point) ; « Trier » range par date de modification, par nom ou par taille ;
« Grille » et « Liste » changent d'affichage, et le choix est retenu. La liste est un tableau (pages, équipements,
étiquettes, diagnostic, fiches, date) : un clic sur un en-tête trie par cette colonne, un second dans l'autre sens.
« Étiqueter… » pose et retire des étiquettes ; celles déjà en usage se proposent en tapant. Elles sont écrites dans le
schéma lui-même, comme l'épingle : une version précédente de kyfRev les perd si elle réécrit le schéma.

Plusieurs schémas se choisissent : la case au coin de la vignette (au survol), Ctrl+clic pour en ajouter un, Maj+clic pour
prendre toute une suite, Ctrl+A pour tout ce qui est affiché, Échap pour lâcher. Une barre paraît en bas : réunir en un
schéma, ajouter à un schéma, étiqueter, exporter (un fichier par schéma, dans le dossier choisi une fois), archiver,
supprimer (après une question). « Nouveau schéma ▾ » crée un schéma vide, depuis un modèle, depuis un fichier draw.io, ou
en réunissant des schémas. Dans une fenêtre étroite, les cartes vont par deux, « Importer » est sous « ⋯ » et le reste
des filtres, le tri et l'affichage sous « Filtres ».

Un schéma s'archive ou se supprime au clic droit sur sa carte, sous « ⋯ », ou depuis la barre des schémas choisis.
Archivé, il quitte la liste mais reste montré par les fiches qui l'insèrent ; supprimé, il va à la corbeille des schémas.
Les deux se retrouvent sous la liste et se restaurent : rien n'est effacé. Dans l'éditeur d'un schéma, plusieurs éléments choisis
(Maj ou Ctrl + clic, ou un cadre tracé à la souris) se groupent avec Ctrl+G et se manipulent alors ensemble ; un second clic
sur l'un d'eux le choisit seul, et Ctrl+Maj+G les dégroupe.

Dans l'éditeur, le plan prend toute la fenêtre, et le menu de l'application se replie pour lui laisser la place (il revient
à la fermeture ; son bouton le rouvre). Trois choses flottent au-dessus du plan. En haut à gauche : le retour, le titre,
l'enregistrement, Annuler et Rétablir, et la page montrée (son nom ouvre les pages : en changer, en ajouter, les renommer).
En haut à droite : la vue, « Revue », « Présenter », « Exporter… », et « ⋯ » pour le reste (le mode, les propriétés du
schéma, chercher, importer, imprimer, le plan IP). En bas, une seule barre : Sélection (V), la main (H), « Ajouter » (A),
Connecter (C), Relation (R), Zone (Z), Texte (T), « Réorganiser ▾ » (avec Espacer et Resserrer), le zoom, « Ajuster » et
« Affichage ▾ » (étiquettes, câbles, grille, mini-carte). Quand la fenêtre rétrécit, la barre perd ses noms, puis une
partie de ses boutons, qui passent sous son « ⋯ ».

« Ajouter » ouvre le catalogue des équipements : on tape quelques lettres, on clique une tuile, puis on clique sur le plan
(ou on la glisse) ; le catalogue se referme. Maj+clic pose tout de suite et le garde ouvert, pour en poser plusieurs. Plus
vite encore : « / » sur le plan ouvre une ligne sous le pointeur ; quelques lettres, Entrée, l'équipement est posé là. S
pose un switch et F un pare-feu sous le pointeur, quand rien n'est choisi.

Choisir un équipement ou un câble ouvre aussitôt son tiroir, à droite, par-dessus le plan ; le double-clic reste le
renommage sur le plan. Échap, ou la croix, referme le tiroir sans lâcher ce qui est choisi ; un second Échap le lâche. La
revue, le découpage en pages et la panne simulée s'ouvrent dans ce même tiroir. En fenêtre étroite, il monte du bas.

L'éditeur d'un schéma a deux modes, à choisir sous « ⋯ ». « Simplifié » va vite : on prend un équipement dans
« Ajouter », on tire un câble d'un équipement à un autre sans choisir de port, on donne un nom et, si l'on veut, une
adresse IP à un équipement, un type et un nombre de câbles à une liaison, et l'on pose du texte où l'on veut. « Avancé »
règle le reste : interfaces, VLAN, vues, diagnostic. C'est le même schéma dans les deux. Sur une liaison, « Agrégat de
liens » regroupe plusieurs câbles (ils se voient tous, sous un cercle) et « Trunk » demande ses VLAN, non tagué et tagués,
écrits sur le câble (« Trunk · U 1 · T 10,20,30 ») ; les deux se cumulent. Les câbles d'un même agrégat ne s'étiquettent
qu'une fois : un badge par bout, en entier (« Po12 (G1/0/1–4) »), et une pilule contre le cercle. En mode avancé, le câble
ou l'équipement survolé (ou choisi) ressort et le reste du plan s'estompe ; pour un câble, une barre au bas du plan dit son
branchement en clair, source, destination, mode et VLAN. Dans « Affichage ▾ » (dans la barre du bas),
« Étiquettes » règle leur densité pour ce schéma : « Épuré » ne garde qu'un badge court par agrégat ou trunk (les
interfaces paraissent au survol), « Équilibré » montre les interfaces aux bouts et la pilule du mode, « Détaillé » ajoute
le nom et la note de chaque câble et montre les étiquettes qui manquaient de place. Le nom d'un câble ne s'écrit donc sur
le plan qu'en « Détaillé », ou si ce câble le demande dans son volet. Plusieurs câbles tirés entre deux mêmes équipements
sans agrégat n'ont eux aussi qu'un badge par bout : une plage si leurs ports se suivent dans l'ordre (« 1/1–4 »), sinon une
pile, une ligne par câble, de haut en bas comme on voit les câbles (de gauche à droite s'ils sont verticaux). Si tous ont la
même configuration, une seule pilule le dit ; sinon chaque configuration a la sienne, avec ses ports devant (« 1/1,4 :
Access · U 10 », « 1/2 ↔ 1/3 : Trunk · U 999 · T 100,101 »). Survolez ou choisissez l'un de ces câbles : lui seul ressort,
avec ses deux ports et sa configuration, et la barre du bas dit d'où il part et où il arrive. Quand ces câbles sont
trop nombreux pour le côté de l'icône, ils s'y posent en éventail : écartés le long du trajet, rapprochés juste avant
l'équipement. Au clic droit sur la carte d'un schéma, ou dans son Détail : « Exporter… », « Partager » (son image
va dans le presse-papiers) et « Imprimer… ». Une image (PNG, SVG) sort sur fond clair ; la case « Fond clair, pour
l'impression » décochée, elle sort dans le thème à l'écran. « PDF » ouvre la fenêtre « Imprimer », où l'on choisit
l'imprimante PDF de Windows. Un export draw.io montre le schéma comme kyfRev, dans la vue montrée et
avec l'affichage choisi : noms et adresses, étiquettes des ports et des câbles, câbles parallèles côte à côte, agrégats
sous leur cercle ; avec les icônes de kyfRev ou les formes réseau de draw.io. Il porte aussi le modèle complet : c'est lui
qui revient à l'import, avec ce qui a changé dans draw.io.

Pour dessiner dans draw.io avec les icônes de kyfRev, la même fenêtre, sous « draw.io », propose « Exporter la bibliothèque
d'icônes (.xml)… » : elle écrit « Icônes kyfRev.xml » dans le dossier choisi et reste ouverte. Dans draw.io, « Fichier ›
Ouvrir une bibliothèque depuis › Périphérique » : les 52 icônes du catalogue paraissent dans la palette, sous leur nom, à
la taille de l'export. La bibliothèque ne dépend d'aucun schéma : une fois suffit. Une icône posée depuis elle garde son
type, et kyfRev la reconnaît à l'import.

Pendant le tracé d'une relation, l'équipement survolé prend un halo et le fil s'accroche à son bord : on voit où la
flèche finira avant de cliquer. Au clavier, Tab passe d'une cible à l'autre (Maj+Tab revient), Entrée pose.

« Présenter » (ou la touche P) montre le schéma seul, en plein écran et en lecture : glisser et la molette déplacent la
vue, ← et → changent de page (comme la bascule au début de la pilule, quand le schéma en a plusieurs), un clic sur un
équipement dit son nom, son adresse et son rôle, le clic droit propose « Simuler une panne », L montre la légende. La pilule du bas change de vue (Physique, Logique et VLAN, et « Sécurité » :
la vue physique avec les pastilles de la revue) sans rien changer au schéma. Échap, ou P, en sort.

Un plan d'étage ou une photo de baie se pose sur le plan : « Image… » (sous « Texte et média ▾ » en mode avancé, et sous « Forme ▾ »
en mode simplifié) choisit un PNG, un JPEG ou un SVG, qui est copié dans le dossier schemas/images/ du coffre. La première
image d'une page se pose en fond, à 85 % si elle est claire et à 50 % si elle est foncée (un plan foncé mangerait les
câbles) : sous tout, verrouillée, les clics la traversent ; Alt+clic sur le plan la choisit (le bas du plan le
rappelle), Tab aussi. Dans son volet, « Fond verrouillé » la déverrouille : elle se saisit alors, se déplace et se
redimensionne, toujours sous tout ; le même bouton la reverrouille. Son volet dit son fichier et sa taille, la met en fond ou en objet (une
seule image de fond par page ; une image objet se déplace et se redimensionne comme le reste, et garde sa proportion tirée
par un coin, Alt pour l'étirer), règle son opacité, sa description pour le lecteur d'écran (sans elle, l'image de fond
est tenue pour décorative) et « En sombre, inverser ses couleurs », pour un plan noir sur blanc : en thème sombre il
s'affiche inversé, une photo reste telle quelle. « Remplacer… » change d'image à la même place, « Ajuster à la page » la
pose sous ce qui est sur la page, « Retirer » l'enlève du schéma (son fichier reste dans le coffre). Un SVG qui porte un
script n'entre pas.

« Zone ▾ » en mode avancé, « Forme ▾ » en mode simplifié : un rectangle, une ellipse, un nuage ou un cylindre, qui porte un texte (double clic pour
l'écrire), une couleur et un remplissage, et ne prend aucun port ; les zones y sont aussi. En mode avancé, la note et la flèche sont sous « Texte et média ▾ ». Un clic
pose la forme à sa taille courante, un rectangle tiré à la taille voulue ; ses poignées la redimensionnent.

Chaque équipement a sa taille sur le plan : petit, normal ou grand (dans son volet, onglet Général, ou au clic droit,
Maj+F10 au clavier, « Taille »). La baie et le cœur se voient, les postes restent discrets ; le nom et l'adresse gardent
leur taille. « Câbles » a trois choix pour tout le schéma : droits, à angle, courbes. Un câble ou une relation peut faire
autrement, dans son volet (« Tracé » : du schéma, droit, à angle, courbe) ; une relation suit le schéma quand ses câbles
sont courbes, sinon elle reste droite. Une courbe choisie a une poignée en son milieu, qui règle sa courbure ; tirer le
câble lui-même fait de même, et au clavier, Alt+flèches (Maj : au pixel). Les exports PNG, SVG et draw.io, l'impression et
le dossier technique gardent les images, les formes et les courbes ; un connecteur courbe de draw.io revient courbe.
Ces nouveautés ne s'écrivent dans le schéma que si elles servent : un schéma qui ne s'en sert pas reste tel quel, et une
version précédente de kyfRev le lit sans erreur (elle ne montre pas les images et lit les formes comme des notes).

« Importer… » ouvre aussi un fichier Visio (.vsdx), sans Visio et sans réseau. Les pages deviennent des pages (pas
l'arrière-plan), les formes réseau des équipements, reconnues à leur nom universel (« Switch », « Router », « Wireless
access point »…) ou à leur nom français, les conteneurs des zones, le texte d'une forme son nom, les connecteurs des câbles
qui gardent leur tracé du fichier (droit, à angle ou courbe), les images des images du schéma ; les données des formes
(IP Address et Subnet Mask, Network Name, Manufacturer, Product Number, Serial Number, Asset Number) donnent l'adresse, le
nom d'hôte et l'inventaire. Le compte rendu, « Avant de garder », dit ce qui entre et fait choisir ce que deviennent les
formes inconnues : leur nom propose un type (« Catalyst » : un switch), sinon « Générique » ; « Les montrer sur le plan »
montre chaque page telle qu'importée, les formes inconnues entourées et numérotées, et « Retenir ces choix pour les
prochains imports Visio » (décochée au départ) les garde sur ce poste. Rien n'entre avant « Garder » ; les images rejoignent
alors schemas/images/. Un ancien fichier Visio (.vsd) ne se lit pas : dans Visio, « Enregistrer sous », type « Dessin Visio
(*.vsdx) ». kyfRev n'écrit pas de .vsdx : pour aller vers Visio, exportez en draw.io puis, dans draw.io, « Exporter en ›
VSDX », ou exportez en SVG, que Visio sait insérer.

Un schéma peut avoir plusieurs pages, comme dans draw.io : Étage 1, Étage 2, Salle serveurs… Les onglets sont sous le plan,
avec le nombre d'équipements de chaque page ; « + », « Nouvelle page » en ajoute une. Au clic droit sur un onglet : renommer, dupliquer,
déplacer, supprimer (après une question ; Ctrl+Z la rend, et elle reste dans les versions du schéma). Un double clic
renomme, glisser un onglet le déplace. Dans une fenêtre étroite, les onglets se replient en un menu. Un câble entre deux
pages se crée par la boîte de connexion détaillée (les équipements y sont rangés par page), ou à la main : prenez le câble
(« Brancher un câble » dans la petite barre d'un équipement, ou l'outil Câble), choisissez son premier port, puis cliquez
l'onglet d'une autre page (ou choisissez-la dans le menu des pages) : le câble reste en main, et la consigne le rappelle
(« Câble en main depuis Cœur (Étage 1) : choisissez un équipement, sur cette page ou une autre »). Choisissez l'équipement
et son port, comme d'habitude ; Échap repose le câble. Un câble entre deux pages se dessine sur chacune en renvoi, en
pointillé : « → Étage 2 · SW-Étage2 · 1/48 », la page, l'équipement et le port d'en face. Plusieurs câbles d'un même
équipement vers une même page partagent un renvoi, qui les compte (« → Étage 2 · 3 câbles ») ; son infobulle les détaille. Un clic sur le renvoi mène à
l'autre page ; tirée, la pastille se déplace (au clavier : les flèches, Maj pour aller plus vite), et sa place est gardée
pour chaque bout du câble ; « Remettre à sa place », sous la pastille choisie, la remet à côté de son équipement. Les vues
valent pour la page montrée ; le plan IP et le diagnostic regardent tout le schéma. Une image exportée (PNG, SVG) montre la
page à l'écran ; un fichier draw.io garde toutes les pages, une page draw.io par page, et revient avec elles.
« Imprimer… » sort toutes les pages, une par feuille, dans l'ordre des onglets, le nom de la page en tête de sa feuille
(une page sans équipement est sautée). L'aperçu s'ouvre sur la page montrée, et « Certaines », sous « Feuilles », propose
déjà son numéro : de quoi n'imprimer qu'elle. Pour un PDF, choisissez l'imprimante « Microsoft Print to PDF ».

Un dossier technique en un clic : dans le Détail d'un schéma, « Exporter… », « Dossier technique… » (sous « Plus » dans
une fenêtre étroite). Il réunit, tiré du schéma, une page de garde (titre, sous-titre, auteur, date) et un sommaire, les
pages du schéma, une par feuille, le plan d'adressage (réseaux, VLAN, passerelles, plages utilisées, équipements
administrables, sous-interfaces), les VLAN, l'inventaire, les ports de chaque switch et les configurations jointes, datées.
Les fiches qui citent le schéma (en annexe) et le diagnostic s'ajoutent en les cochant. L'ordre se change en glissant une
ligne, ou au clavier avec Alt+flèche haut ou bas ; la page de garde reste en tête. L'aperçu, sur papier blanc même en
sombre, se met à jour au fil des cases ; un clic sur une vignette montre la feuille en grand (dans une fenêtre étroite,
l'aperçu passe sous les choix, une feuille à la fois, avec des flèches). Trois formats : PDF, par la fenêtre « Imprimer »
(choisissez « Microsoft Print to PDF »), les pages du schéma tournées en paysage sur la feuille ou laissées droites ; page
web, un seul fichier, images comprises ; Markdown, un dossier avec le texte et une image par page du schéma, à relire et
compléter. Rien n'est envoyé : le fichier s'écrit là où vous le dites, sans en remplacer aucun. Imprimé, chaque feuille
après la page de garde porte en haut le titre du dossier et la partie en cours, en bas la date et « page 3 sur 14 », et
le sommaire donne la page de chaque partie ; la case « En-tête et numéros de page » de la fenêtre « Imprimer » les retire.

Le diagnostic (mode avancé) signale aussi un VLAN dont les deux côtés d'un trunk se servent mais que le trunk ne porte
pas, un masque différent de celui de son réseau (celui de la passerelle, ou de la plupart des voisins) et une passerelle
hors du réseau de l'équipement. Quand le volet s'ouvre ou que la sélection change, le plan glisse juste assez pour garder ce
qui est choisi visible, avec un peu de marge, sans changer le zoom (tout de suite si les animations sont réduites) ; rien ne
bouge si c'est déjà visible, ni pendant un glissement. Quand la fenêtre rétrécit et que tout le dessin se voyait, le plan le
recadre en entier, sans jamais le grossir ; rendue à sa taille, elle retrouve le zoom d'avant, si l'on n'a pas touché au plan
entre-temps. Si l'on avait zoomé ou glissé vers une partie du dessin, le plan garde son milieu et son zoom, et ce qui est
choisi reste visible.

Pour s'entraîner au dépannage : dans le Détail d'un schéma, « Plus », « S'entraîner au dépannage… ». On choisit la page,
le nombre de fautes (une à trois, deux par défaut, ou au hasard) et celles qui peuvent tomber : VLAN natif différent, VLAN
absent d'un trunk, masque faux, passerelle hors du réseau, adresse en double, port coupé. L'éditeur s'ouvre sur une copie
en mémoire, jamais enregistrée : l'original ne change pas. Un câble ou un équipement cliqué montre sa configuration dans le
volet (les deux bouts d'un lien ; les adresses, les masques et la passerelle d'un équipement), et la question « Qu'est-ce qui
ne va pas ici ? » : la réponse se désigne (Entrée), et un repère numéroté la marque sur le plan. « Corriger » donne la
correction, dans les phrases du diagnostic : trouvée, ou manquée (et, sur le bon objet, la faute qu'on y avait vue).
« Montrer sur le plan » repère les fautes, « Recommencer, autres fautes » tire une nouvelle copie, « Fermer » quitte. Le
résultat ne compte pas dans la révision des fiches.

Pour refaire un schéma de mémoire : dans le Détail d'un schéma, « Plus », « Refaire ce schéma de mémoire… » (ou au clic
droit sur un schéma dans une fiche). Au départ, les équipements à leur place, sans ce qu'on coche (câbles et ports, VLAN,
adresses) ; ou le plateau seul : on pose aussi les équipements, reconnus par leur nom (sans égard aux majuscules ni aux
accents). L'éditeur s'ouvre sur une copie de la page, jamais enregistrée, avec le temps passé en haut ; « ⋯ » change de mode
ou abandonne. En mode simplifié, les ports ne se choisissent pas : seuls les équipements reliés et le nombre de câbles
comptent ; en mode avancé, les ports aussi. « Comparer » pose le modèle : ce qui manque en tirets orangés, ce qui est faux
en orangé, chaque écart numéroté sur le plan et dans la liste à droite (un clic l'amène au centre du plan) ; « Le modèle »
et « Le mien » montrent l'un ou l'autre. Depuis une fiche en révision, l'issue s'écrit dans sa révision au retour :
« Valider » sans écart ; avec un ou deux écarts, « Valider quand même » est proposé et « J'avais oublié » possible ; à
partir de trois, « J'avais oublié » est proposé. « Refaire » repart d'une copie vide. Ouvert ailleurs, rien ne s'écrit :
« Refaire » ou « Fermer ». À l'étroit, la liste monte en tiroir sous le plan.

Dans l'éditeur, « Importer… », « Des sorties de commandes » : collez ce qu'un switch Cisco (IOS, IOS-XE) a répondu, telles
quelles, avec l'invite (« SW-Etage2#show cdp neighbors detail »), ou déposez un fichier .txt. kyfRev lit show cdp
neighbors detail, show lldp neighbors detail, show vlan brief, show interfaces trunk, show running-config et show ip
interface brief ; il reconnaît l'équipement par son invite (un autre se choisit, ou un nouveau se crée). « Lire »
(Ctrl+Entrée) montre d'abord ce qui sera créé (un voisin inconnu et son câble, proposés et cochés), complété (ports, VLAN,
trunks, nom d'hôte, adresse de gestion, câbles), et ce qui est à regarder (un voisin reconnu sous un autre nom, les ports
qui prennent leur nom IOS, une sortie laissée de côté). « Garder » l'applique, et Ctrl+Z le défait. Aucune connexion aux
équipements : seulement du texte. La configuration lue est jointe à l'équipement, datée, en texte ordinaire dans le dossier
schemas/configs/ du coffre ; une configuration s'ajoute toujours aux précédentes, sans jamais les remplacer. L'onglet
Inventaire de l'équipement les liste : « Ouvrir » en montre le texte, « Comparer les deux » montre ce qui a changé entre les
deux dernières, « Joindre un fichier… » en ajoute une depuis un fichier texte.

Les pages se parcourent aussi sans ouvrir l'éditeur. Dans le Détail d'un schéma, de petits onglets, au-dessus de
l'aperçu, montrent chaque page (au clavier : les flèches, Début et Fin) ; un renvoi cliqué dans l'aperçu mène à sa page,
ce qui s'exporte ou se partage depuis le Détail est la page montrée, et l'aperçu de l'impression s'ouvre sur elle.
Dans une fiche, l'aperçu montre la
première page, et un petit sélecteur, juste au-dessus, à droite, en choisit une autre (au clavier aussi, avec les
flèches) : elle reste choisie, et s'imprime, jusqu'à la fermeture de kyfRev. Un schéma à plusieurs pages s'écrit au
format 3 : une version de kyfRev qui ne connaît pas les pages refuse de l'ouvrir plutôt que de le relire en une seule.

Une page trop chargée se découpe : dans l'éditeur, « Réorganiser » puis « Découper en pages… » propose une page par
rôle (cœur et accès, serveurs et stockage, virtualisation, postes et périphériques). Cochez, renommez, puis « Créer » :
la page d'aujourd'hui reste telle quelle, en « Vue d'ensemble », et les autres la suivent, déjà rangées. Un équipement
qui relie deux rôles (un hyperviseur, le switch des postes) est dessiné sur les deux pages : c'est le même, et ce qu'on
y change vaut partout ; seule sa place, et le tracé de ses câbles, sont propres à chaque page. Le supprimer d'une page
le laisse sur les autres. Un seul Ctrl+Z retire les pages créées. À partir de vingt équipements sur une page, la revue
du schéma le propose ; rien ne se découpe tout seul. Un tel schéma s'écrit au format 4, qu'une version plus ancienne
refuse d'ouvrir.

Un schéma inséré dans une fiche peut cacher, en révision, ce qu'on veut retrouver : adresses et masques, VLAN des ports,
noms d'interfaces, noms d'équipements. Le réglage se fait en écriture : le curseur dans le schéma (ou « Voir le code »),
l'onglet « Schéma » du ruban apparaît, comme l'onglet « Image », avec ses quatre cases ; « Modifier… » ouvre l'éditeur.
Il s'écrit dans le bloc, sous `schema:`, une ligne `reviser-cache: adresses, vlan` (en Markdown, on peut l'écrire à la
main). Sans cette ligne, rien n'est caché. En révision, chaque champ caché est une barre de même largeur pour tous ceux de
son genre, qui ne trahit pas la longueur de la réponse ; au-dessus du schéma, son nom et « 11 champs cachés · 2
dévoilés ». Un clic ou Entrée sur une barre la dévoile ; R ouvre un champ pour taper la réponse (Entrée vérifie, Échap
revient) : juste, le champ passe au vert ; faux, il s'entoure d'orange et ce qui a été tapé s'écrit barré à côté, la
comparaison se pose sous le schéma comme pour un trou du texte, et « Réponse fausse : « J'avais oublié » est proposé »
s'affiche, sans rien décider : Valider et « J'avais oublié » décident seuls du calendrier. Ctrl+Entrée ou « Tout
dévoiler » dévoile tout le schéma. « Liste » ouvre la liste des champs sous le plan : Tab passe de l'un à l'autre, dans
l'ordre du plan, et le lecteur d'écran dit « Adresse de SW-Étage2, masquée » ; « Taper la réponse » et « Dévoiler » y
sont des boutons, pour le toucher. Dans une fenêtre étroite (moins de 600 px), la liste monte du bas en tiroir, au-dessus
de la barre de révision : le plan reste en vue au-dessus, ses lignes défilent, « Tout dévoiler » est à côté de son titre,
et Échap la referme. Les champs comptent dans « Texte à trous : 2 sur 14 affichés ». Une adresse se tape
avec son masque (« 10.0.99.12/24 »). Au clic droit sur un schéma dans une fiche : « Modifier le schéma »,
« S'entraîner au dépannage… » (les réglages du dépannage s'ouvrent ; les fermer revient à la fiche), « Refaire ce schéma
de mémoire… » et « Copier l'image ». Une fiche peut demander de refaire un schéma avant de le revoir : case « Refaire de
mémoire » de l'onglet « Schéma » du ruban, qui écrit `reviser: de-memoire` dans le bloc. En révision (rappel actif), un
bandeau « À refaire de mémoire » prend alors la place du schéma, avec « Reconstruire de mémoire » et « Voir le schéma ».
Sans la ligne, rien ne change.

Dans les fiches, en lecture, les noms d'équipements, les noms d'hôtes et les adresses des schémas du coffre se marquent
d'un tiret vert, comme les mots définis d'un pointillé : noms exacts seulement, majuscules comprises (« le switch de
l'étage 2 » n'est pas marqué), une adresse avec ou sans masque, à sa première apparition dans chaque partie, jamais dans
un titre, du code ou un lien. Au survol, une carte montre son illustration, celle de l'éditeur, et dit son type, l'adresse que montre le schéma, ses VLAN (« VLAN 10, 20,
30 · natif 99 · 26 ports ») et « Schéma › Page » ; un clic ouvre le schéma, l'équipement choisi, son volet ouvert en mode
avancé. Au clavier, le clic droit (Maj+F10) donne « Montrer la carte » et « Ouvrir le schéma à cet équipement ». Un nom
présent dans deux schémas montre les deux, chacun avec son bouton. En révision, les marques s'effacent. Chaque schéma
règle ce qu'il marque : dans l'éditeur, « Plus », « Marquer dans les fiches… » : noms (et noms d'hôtes), adresses, et
VLAN (écrits « VLAN 30 » ou « vlan 30 », jamais « 30 » seul), décoché au départ ; un schéma de TP qu'on recopie souvent
peut ne rien marquer. Dans l'éditeur, l'onglet Général d'un équipement liste « Fiches qui en parlent », avec ce qui l'y
nomme (« nom, adresse ») ; un clic ouvre la fiche au premier endroit où il est cité.

Des pages passent d'un schéma à l'autre. Dans l'éditeur, « + » sous le plan propose « Nouvelle page » ou « Pages d'un autre
schéma… » : choisissez le schéma, puis ses pages sur leurs vignettes, et « Les copier » (le schéma d'origine ne change pas)
ou « Les déplacer » (elles le quittent). Elles arrivent après les vôtres, la première montrée, et Ctrl+Z les retire toutes
en une fois ; le schéma d'origine, lui, garde ses versions. Le chemin inverse est au clic droit sur un onglet : « Copier
vers un autre schéma… », « Déplacer vers un autre schéma… » (Ctrl+Z la rend ici), « Copier dans un nouveau schéma »
(il prend le nom de la page ; celle-ci reste ici) et « Détacher en un nouveau schéma » (la page devient un schéma à part
entière et quitte celui-ci ; Ctrl+Z l'y rend, le nouveau schéma restant dans la liste ; un schéma d'une seule page ne se
détache pas). Un câble ne va pas d'un schéma à l'autre : entre une page qui part et une page qui
reste, il ne suit pas, et le compte rendu le dit ; entre deux pages qui partent ensemble, il suit. Un nom de page déjà
pris est précédé du titre du schéma d'où elle vient (« SANOM Norvil · Sudvil »). Les VLAN se retrouvent par numéro (en cas
de noms différents, celui du schéma qui reçoit est gardé, et le compte rendu le dit) et les modèles de matériel par
référence.

« Réunir des schémas » en fait un seul, nouveau, à plusieurs pages (dans l'éditeur : « Plus », « Réunir avec d'autres
schémas… »). Chaque schéma d'une page y devient une page à son titre ; un schéma à plusieurs pages garde les siennes.
L'ordre des pages se glisse (au clavier : Alt+flèche haut ou bas). Un équipement qu'on retrouve dans deux schémas, de
même nom et de même adresse, reste en double par défaut, un sur chaque page ; sur demande, il n'en fait qu'un, et ses
câbles vers l'autre page deviennent des renvois. Les VLAN se réunissent par numéro (en cas de noms différents, le premier
schéma l'emporte, et la fenêtre le dit), les modèles de matériel par référence. Les originaux ne sont jamais modifiés ;
« Archiver les schémas d'origine », coché par défaut, les range aux archives, et les fiches qui les insèrent les montrent
toujours. Pour revenir en arrière : supprimer le nouveau et désarchiver les autres.

La recherche cherche aussi dans tous les schémas du coffre (les archivés compris, marqués « archivé » ; pas la corbeille),
à partir de deux caractères : un équipement par son nom ou son nom d'hôte, une adresse IP entière, son début
(« 10.0.30. ») ou un réseau (« 10.0.30.0/24 »), un VLAN par son numéro (« 30 », « vlan 30 ») ou son nom. Les résultats
sont rangés en équipements, adresses et VLAN, six par groupe (« N de plus » montre le reste) ; chacun a son icône, son
adresse et « Schéma › Page ». Un clic, ou Entrée, l'ouvre, l'équipement choisi. Au clavier, flèche bas depuis le champ
entre dans les résultats, les flèches s'y déplacent, flèche haut sur le premier revient au champ. Une même adresse portée
par deux équipements, dans deux schémas ou dans un seul, est marquée « même adresse », avec un conseil (« 10.0.30.5 sert
dans deux schémas : à vérifier s'ils sont sur le même réseau. ») : rien n'est bloqué, ce peut être deux réseaux distincts.
Dans l'éditeur, la recherche (Ctrl+F) a deux portées : « Ce schéma » et « Tous les schémas » ; un résultat d'un autre
schéma ouvre celui-ci à la place, enregistré d'abord.

Un nouveau schéma peut partir d'un modèle : « Petit bureau » (box, switch, Wi-Fi, quatre postes), « Étage type » (switch
d'étage, bornes, prises), « Site distant » (routeur VPN, switch, NAS), « Lab TP » (deux routeurs, deux switchs, VLAN 10 et
20) et « Datacenter » (cœur, pare-feux en haute disponibilité, serveurs) sont déjà câblés port à port, adressés et
rangés en VLAN. Chaque vignette est dessinée comme les aperçus ; le nom du modèle est proposé, à changer, et « Créer » fait
un schéma neuf, sans lien avec le modèle. Ses propres modèles s'ajoutent sous « Mes modèles » : « Enregistrer comme
modèle… » garde un schéma entier, et, dans l'éditeur, le clic droit sur l'onglet d'une page propose « Enregistrer cette
page comme modèle… » (la page seule, ses câbles et les VLAN du schéma), avec un nom et une description. Les modèles sont
rangés à part dans le coffre (`schemas/modeles/`) : ils ne sont ni dans la liste des schémas ni dans les fiches. Au clic
droit sur la vignette d'un de ses modèles, ou par « ⋯ », « Supprimer le modèle… » le retire après une question ; son
fichier est rangé dans `schemas/modeles/.supprimes/`, pas effacé. Dans l'éditeur, une fenêtre de taille moyenne ou
étroite propose aussi « Enregistrer comme modèle… » et « Nouveau schéma depuis un modèle… » dans « Plus ». Un modèle sert aussi dans un schéma déjà commencé : « + » sous le
plan, « Pages depuis un modèle… », ajoute ses pages après les vôtres, sous leur nom, et Ctrl+Z les retire en une fois.

En mode avancé, un équipement choisi ouvre son volet : en tête, son icône, son nom, son type (un clic ouvre la grille
des types, avec une recherche et les types récents d'abord ; changer de type garde le nom, les ports et les connexions),
son statut et « ⋯ » (Connecter, Dupliquer, Copier, Verrouiller la place, Copier la configuration, Coller sur…, Retirer…).
Le clic droit sur un équipement du plan ouvre le même menu, au pointeur, en le choisissant d'abord ; au clavier, la
touche Menu ou Maj+F10 sur l'équipement qui a la main. Avec plusieurs équipements choisis, il garde ce qui agit sur eux
tous : Dupliquer, Copier, « Coller la configuration de … », Retirer…. En mode simplifié, il garde Dupliquer, Copier,
Verrouiller la place et Retirer…. Quatre onglets suivent, le dernier choisi restant choisi d'un équipement à l'autre : Général (nom, rôle, propriétés
propres au type), Ports, Réseau (gestion, adressage, interfaces de routage par VLAN, conseils) et Inventaire. L'onglet
Ports montre la façade, un carré par port, plein s'il est relié : un clic choisit un port, Maj+clic une suite, Ctrl+clic
en ajoute un ; les ports choisis passent ensemble en accès, en trunk, en PoE ou sont désactivés. « Ajouter des ports »
ajoute une plage d'un coup, au nommage des autres ports. « Copier la configuration » puis « Coller sur… » reprend le
réglage des ports de même nom (mode, VLAN, activation, PoE) et le VLAN de gestion sur d'autres équipements, pratique
pour plusieurs switchs d'étage pareils. La fenêtre dit, pour chaque équipement, combien de ports seront repris. Si les
noms diffèrent (« 1/0/1 » d'un côté, « Gi1/0/1 » de l'autre), elle propose de reprendre les ports par leur place : même
membre, même numéro ; « Par leur nom seulement » s'en tient aux noms. Après le collage, une annonce dit ce qui a été
repris (« 28 ports repris, VLAN de gestion 99 »), ou « Aucun port de même nom sur … : rien n'a changé ». Ctrl+Z annule
le collage en une fois. En fenêtre étroite, le volet devient un tiroir par le bas.

## Noter une idée

Ctrl+Maj+N ouvre la capture rapide depuis n'importe quelle vue. Votre note s'ajoute, datée, à la fiche « Boîte de
réception », qui reste hors de vos révisions : triez-la quand vous voulez. Dans Paramètres › Raccourcis, vous pouvez activer
Ctrl+Alt+N, qui fait la même chose depuis une autre application tant que kyfRev est ouvert.

## Raccourcis utiles

| Touche | Effet |
|---|---|
| Ctrl+K | Chercher partout |
| Ctrl+E | Passer de la lecture à l'écriture |
| Ctrl+Maj+O | Ouvrir ou fermer le plan de la fiche |
| Ctrl+Tab, Ctrl+Maj+Tab | En écriture, onglet suivant ou précédent du ruban |
| Ctrl+P | Imprimer la fiche : aperçu feuille par feuille, recto verso, copies |
| Ctrl+Maj+P | Partager la fiche : PDF, page web à imprimer |
| Ctrl+Maj+N | Noter une idée dans la boîte de réception |
| Entrée, Espace | En révision, afficher le trou ou la partie suivante |
| Ctrl+Maj+F | Mode concentration : masquer ou rendre le menu |
| Ctrl+Maj+L | Verrouiller un coffre chiffré |
| F1, Ctrl+Maj+/ (la touche « : / », ou le « / » du pavé numérique) | Aide des raccourcis |

## En cas de problème

**Coffre dans un dossier synchronisé** (Proton Drive, Dropbox, OneDrive, Syncthing, Nextcloud) : chaque poste note sa
présence dans le coffre. Si le coffre est déjà ouvert sur un autre poste, kyfRev le dit à l'ouverture et propose « Ouvrir »,
« Lecture seule » ou « Annuler », sans rien écrire avant votre réponse ; en lecture seule, rien ne s'écrit, et une bande
propose « Passer en écriture ». Pendant que vous travaillez, un avis paraît si un autre poste l'ouvre à son tour. Ce que la
synchronisation apporte d'un autre poste se relit aussitôt : une fiche ouverte en lecture se met à jour (sauf pendant une
révision ou la saisie d'un passage), une fiche en écriture où vous n'avez rien changé reprend le texte de l'autre poste, et un
avis le dit ; si vous l'aviez changée, le conflit habituel s'affiche (comparer, garder ma version, recharger). Une révision
faite ici n'est jamais perdue à la relecture du suivi, même si la synchronisation ramène une copie plus ancienne. Si les
deux postes ont révisé la même fiche chacun de leur côté, les deux suivis se réunissent sans rien perdre (chaque révision
gardée une fois, l'étape attendue recalculée) ; un avis le dit, et « Santé du coffre » le montre sous « Pour information »,
avec « Défaire ». Si les deux histoires ne s'accordent pas, aucune n'est écrasée : celle de l'autre poste est gardée en
copie de conflit, listée dans « Santé du coffre ». Écrire
des deux côtés à la fois reste à éviter : si deux postes modifient la même fiche sans se voir, l'outil de synchronisation
garde deux fichiers. « Santé du coffre » les liste sous « Copies de conflit ».

- **Une fiche** : « Comparer et fusionner… » ouvre les deux versions côte à côte, partie par partie (les parties sont les
  titres de la fiche). Les parties identiques passent sans rien demander ; dans les autres, les mots qui changent sont
  surlignés, barrés de votre côté et soulignés dans la copie. Pour chacune : « Garder ceci » (Alt+1), « Garder cela »
  (Alt+2), « Les deux » (Alt+3, dans l'ordre choisi) ou « Écrire à la main… » ; une partie qui n'est que d'un côté est
  reprise d'office, « Laisser » l'écarte. F8 passe à la différence suivante, « Résultat » montre la fiche telle qu'elle
  sera écrite. « Fusionner » attend que tout soit réglé ; rien n'est écrit avant. La fiche garde son identifiant et son
  suivi ; la copie et la fiche d'avant vont dans la corbeille, et « Défaire la fusion » les remet. Dans une fenêtre
  étroite, les parties se choisissent dans une liste et les deux versions viennent l'une sous l'autre.
- **Le suivi d'une fiche** (ses révisions) : il se fusionne seul, sans rien perdre. Chaque révision des deux postes est
  gardée une fois, et l'étape attendue se recalcule. « Pour information » le dit, avec « Défaire » ; la copie du suivi est
  dans la corbeille. Quand les deux histoires ne s'accordent pas (le même cycle fini sur les deux postes), rien n'est
  fusionné, et la copie reste signalée.
- **Un schéma ou une citation** : « Garder l'original » ou « Garder la copie » ; l'autre va dans la corbeille.

Tout ce qu'un conflit réglé a mis de côté se remet depuis Paramètres › Données (« Restaurer »). Les autres copies (des
annotations, des réglages) restent à comparer dans l'Explorateur.

Le journal `kyfRev.log` garde la trace des derniers démarrages : dans `%LOCALAPPDATA%\kyfRev\v1` pour une version installée, à côté
de `kyfRev.exe` pour la version portable. Il ne contient pas le texte de vos fiches.

**Un contenu écrit par l'assistant** : « Signaler », au pied de son volet (une icône en haut du volet dans une fenêtre
étroite), ouvre le formulaire d'anomalie dans votre navigateur. Rien de votre fiche n'y est joint ; la page est publique.

L'outil `kyfrev-coffre verifier <dossier>`, livré avec l'application, analyse un coffre sans rien y écrire.
