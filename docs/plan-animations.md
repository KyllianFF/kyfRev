# Animations d'interface : plan et liste des éléments

État au 21 novembre 2026, tableaux revus dans le code le 28 novembre, mis à jour le 29 novembre (restes des rangées 19 et 20). Les maquettes animées sont sur le canevas, rangée 19
(19A les trois cas prioritaires, 19B les blocs, 19C les nombres et la révision,
19D les réglages). La rangée 18 montre ce qui est déjà construit.

## Règles

1. **Deux durées** : rapide 120 ms, normale 220 ms (80 ms pour l'appui). Décélération
   douce, jamais de rebond, jamais de boucle.
2. **Le rendu seul est animé** : opacité, translation, échelle, découpe. La mise en page
   change une fois, avant ou après ; elle n'est jamais recalculée à chaque image.
3. **Ce qu'on lit ne bouge pas sans raison.** Entre Lire et Réviser, le texte est le
   même : rien ne s'estompe. Un bloc qui fait de la place à un autre bouge une fois.
4. **Un fondu de départ est plus court que celui d'arrivée** (120 ms contre 220 ms). Un bloc qui
   glisse pour se cacher met le même temps qu'à venir (220 ms) : on doit le voir partir.
5. **Les fenêtres natives ne s'animent pas** : l'éditeur d'Écrire et l'îlot des Schémas
   sont des pages web posées dans la fenêtre, que l'application ne peut ni estomper ni
   faire glisser. Ce qui les entoure s'anime. L'éditeur habille lui-même son texte de sa feuille, en fondu,
   sur la durée que l'application lui donne avec le thème (« --duree-entree »).
6. **Une seule porte** : toute animation passe par `Transitions.Moves`, avec sa famille. C'est là
   que se lisent le choix « Aucune », le réglage de Windows et les familles coupées.
7. **Une transition lancée pendant que l'application travaille part quand la nouvelle vue est
   affichée** (`Transitions.WhenShown`) : partie au clic, elle serait finie avant la première image ;
   attendre que l'application soit au repos la retarderait de plusieurs secondes sur une longue fiche.
8. **Redimensionner la fenêtre n'anime rien** : un bloc qui passe sous un autre parce
   que la place manque change d'un coup, comme aujourd'hui.

## Réglages (maquette 19D) : faits

Dans Paramètres › Apparence, la carte « Animations » remplace la case « Réduire les animations » :

- un choix en tête : **Toutes**, **Essentielles** (retour au toucher et sélection),
  **Aucune** ; « Aucune » est l'ancien réglage, et le fichier de préférences existant
  (`animationsReduites`) se relit tel quel ;
- si Windows demande moins d'animations, aucune ne joue : c'est dit dans la carte, sans interrupteur
  de plus ;
- **un interrupteur par famille** qui a déjà des animations, sept aujourd'hui (`animationsCoupees`
  dans les préférences). Chaque animation appartient à une famille et se coupe avec elle, sans
  redémarrer. « Nombres et jauges » et « Révision » auront le leur quand leurs animations existeront.

| Famille | Ce qu'elle couvre |
| --- | --- |
| Retour au toucher | survol et appui des boutons, coches, interrupteurs, état « Enregistré » |
| Sélection qui glisse | menu de gauche, onglets, sections des Paramètres, modes |
| Changement de vue et de mode | page qui arrive, Lire / Réviser / Écrire, ruban, élément suivant en séance |
| Menu et volets | menu réduit ou élargi, volets Plan, Passages et Liens, groupes et dossiers repliés, barres |
| Menus, fenêtres et avis | menus, listes déroulantes, dialogues, palette Ctrl+K, cartes de mot et de lien, avis |
| Listes | ligne ajoutée ou retirée, aperçu qui change, résultats de recherche |
| Nombres et jauges | compteurs, barres de la semaine et des statistiques, progression |
| Révision | trous révélés, étape validée, surlignage |
| Animation d'ouverture | les fiches du logo au lancement |

Construction : `Moves` reçoit la famille (`MotionKinds`) ; `DesignResources.MotionOff` garde les
familles coupées à côté de `ReducedMotion`, et les pose dans les ressources (`Kyf.Motion.Off`).
Une famille coupée donne une durée nulle, donc le chemin « sans animation » déjà essayé partout. Pas d'interrupteur par animation :
il y en aurait une quarantaine, et la page deviendrait illisible.

## Liste des éléments à animer

Priorité 1 : vu à chaque séance. Priorité 2 : vu chaque jour. Priorité 3 : finition.
« Fait » : dans main, ou dans la demande de fusion des correctifs.

### Retour au toucher

| Élément | Aujourd'hui | Proposé | Priorité |
| --- | --- | --- | --- |
| Boutons, coches, interrupteurs | animés | | fait |
| État « Enregistré » en écriture | l'icône change en fondu (120 ms, `Transitions.SwapKey`) | | fait |
| Capture rapide : « Noter » | la palette dit « Noté dans la Boîte de réception » avant de se fermer (la capture de secours, sans palette, se ferme encore sans rien dire) | | fait |
| Pastilles Tout / Révision / Notes du Carnet | fond lissé (`SmoothBrushes`) | | fait |
| Survol des lignes des Archives, des colonnes de la Charge à venir | fond lissé | | fait |
| Bordure des champs au survol et au focus, bouton « Filtres » | couleur lissée (l'épaisseur du focus change d'un coup) | | fait |

### Sélection qui glisse

| Élément | Aujourd'hui | Proposé | Priorité |
| --- | --- | --- | --- |
| Cadre du choix du menu et des sections des Paramètres | absent à la première ouverture, ne suit pas la largeur | présent, suit le menu, glisse | fait |
| Trait des onglets du ruban | ne glissait que dans un sens | glisse dans les deux | fait |
| Choix Lire / Réviser / Écrire | sautait | le cadre glisse d'un mode à l'autre | fait |
| Choix dans la liste du Carnet et d'Aujourd'hui | le cadre glisse dans le volet des dossiers du Carnet ; saute encore dans la liste des fiches et dans Aujourd'hui, exprès : ces listes sont virtualisées (leurs lignes sont recyclées au défilement), et le panneau qui glisse ne sait pas les porter sans risque | le cadre glisse (19B) | 2, en partie fait, le reste écarté |

### Changement de vue et de mode

| Élément | Aujourd'hui | Proposé | Priorité |
| --- | --- | --- | --- |
| Lire ↔ Réviser | le texte clignote | rien ne bouge | fait |
| Ruban à l'entrée en Écrire | d'un coup | descend de 8 px en fondu, son trait d'onglet avec lui | fait |
| Feuille de l'éditeur à l'entrée en Écrire | surgissait après un blanc | la fiche lue reste à l'écran jusqu'à ce que l'éditeur ait son texte ; sa feuille vient alors l'habiller en fondu | fait |
| Élément suivant en séance | la nouvelle arrive en fondu ; l'ancienne part d'un coup, comme une vue quittée (rang 3) | | fait |
| Bilan de fin de séance | monte de 8 px en fondu (`Transitions.Appears`) | | fait |
| « Ouverture… », squelettes → contenu (fiche, Aujourd'hui, Statistiques, Santé) | fondu croisé sur huit pages (rang 7) ; « Ouverture de la fiche… » s'efface sous le texte, qui paraît en fondu (pas pendant que la page arrive) | | fait |
| Paramètres : titre de la section | entre avec le contenu | | fait |
| Aide F1 : contenu d'un onglet, texte d'une section du guide | échange sec | fondu | 3 |
| Onglets Tableau et Image du ruban | paraissent en fondu (`SwappedIn`), partent d'un coup | | fait |
| Aller à un titre, à un passage, au trou suivant | défilement accompagné (rang 6) | | fait |

### Menu et volets

| Élément | Aujourd'hui | Proposé | Priorité |
| --- | --- | --- | --- |
| Menu réduit, élargi, masqué | d'un coup | le bord glisse, la page suit | fait |
| Fiche qui s'ouvre | invisible le temps de sa mise en page (fenêtre vide 310 à 420 ms), puis montée de 28 px | son cadre et une feuille en attente dès la première image (`Transitions.ArriveInPlace`) ; le texte paraît en fondu une fois mis en place et la feuille en attente s'efface dans la même image (`Transitions.EnterOnceLaidOut`) ; pas de montée | fait |
| Volet trouvé ouvert à l'ouverture d'une fiche | glissait et poussait le texte | posé d'un coup tant que la fiche se pose (`Transitions.Settling`) | fait |
| Nombre de pages et de trous pendant la construction | changeait à chaque morceau | « … » puis le compte, une fois | fait |
| Volets Plan, Passages, Liens (en colonne et par-dessus le texte) | d'un coup | glissent depuis leur bord et y retournent ; le texte se recentre une fois | fait |
| Barre de révision en passant à Écrire, et au retour | d'un coup | descend pour se cacher, remonte pour revenir | fait |
| Groupes d'Aujourd'hui, dossiers du Carnet | le chevron tourne ; les lignes d'un dossier qu'on ouvre arrivent en cascade, celles d'un dossier qu'on referme s'effacent et la suite remonte (`Transitions.Folds`, 40 lignes au plus). Aujourd'hui est virtualisé : seul un groupe dont toutes les lignes sont à l'écran s'anime, sinon tout change d'un coup | | fait (Aujourd'hui : s'il tient à l'écran) |
| Colonne de droite d'Aujourd'hui, repliée ou rouverte | sa largeur glisse vers la bande de son bouton et en revient, son contenu s'efface et revient en fondu, la liste grandit ou rétrécit avec elle (`Transitions.Breadth`, `Transitions.Veiled`, 220 ms, famille Volets) | | fait |
| Barres des trous, de l'écoute, de la révision guidée | glissent depuis le haut (`Transitions.Shown`) | | fait |
| Historique dans l'aperçu, filtres, étiquettes, diagnostic, options d'un module | historique, filtres et étiquettes se déplient depuis le haut (220 ms) ; diagnostic et options d'un module encore d'un coup | | 2, en partie fait |
| Carte « Nouvelle définition », carte en cours d'édition | « Nouvelle définition » se déplie ; la carte en cours d'édition change encore d'un coup | | 2, en partie fait |
| Bandeaux et alertes dans une page | l'avis paraît en montant et part en fondu ; ce qui suit saute | se déplient en poussant la suite | 2, en partie fait |
| Menu montré au survol en mode concentration | paraît en fondu (120 ms) ; sa fenêtre part d'un coup | | fait |

### Menus, fenêtres et avis

| Élément | Aujourd'hui | Proposé | Priorité |
| --- | --- | --- | --- |
| Menus, listes déroulantes, dialogues, avis | animés | | fait |
| Palette Ctrl+K | carte en fondu ; pendant la frappe, elle garde la plus grande hauteur prise (le champ vidé, elle la rend) | | fait |
| Carte d'un mot défini, carte d'un lien survolé, suggestions après « [[ » | comme les menus (92 % → 100 %, 220 ms) ; aussi la carte d'un équipement (34D) | | fait |
| Cadre du réglage trouvé par la recherche | posé puis retiré sec | fondu à l'arrivée et au départ | 3 |
| Avis « Passage surligné » dans la fiche | texte remplacé | fondu, puis s'efface | 3 |

### Listes

| Élément | Aujourd'hui | Proposé | Priorité |
| --- | --- | --- | --- |
| Fiche ajoutée | animée (trois au plus) | | fait |
| Ligne reportée, archivée, supprimée, mise à la corbeille | s'efface et la liste se referme dans le Carnet, les Définitions, les Citations, Aujourd'hui (première colonne) et les Archives ; jamais quand la liste change de largeur (une colonne de plus ou de moins) | | fait |
| Aperçu du Carnet et d'Aujourd'hui | une autre fiche : l'aperçu arrive en fondu (`Transitions.SwapKey`) | | fait |
| Résultats de la recherche (palette, réglages) | liste remplacée | fondu | 3 |
| Entrée de menu d'un module activé | s'insère d'un coup | arrive en fondu | 3 |
| Fiche déposée dans un dossier | quitte sa liste en s'effaçant ; arrive ailleurs d'un coup | la ligne arrive en fondu à sa place | 3, en partie fait |

### Nombres et jauges

| Élément | Aujourd'hui | Proposé | Priorité |
| --- | --- | --- | --- |
| « 17 éléments à réviser », pastilles, « 3 / 14 » | l'ancien sort par le haut, le nouveau arrive par le bas (rang 11) ; pas encore la pastille d'un groupe d'Aujourd'hui ni le compte de la liste du Carnet | | fait |
| Progression de séance, téléchargement de la mise à jour | la jauge avance | | fait |
| Barres de la semaine, des 7 jours, de la Charge, des Statistiques | poussent à l'arrivée, grandissent au changement | | fait |

### Révision

| Élément | Aujourd'hui | Proposé | Priorité |
| --- | --- | --- | --- |
| Trou découvert, « Tout afficher », définition affichée | la définition paraît en fondu ; les trous changent d'un coup, exprès (rang 11 : animer la couleur d'un morceau de texte refait la mise en page de la fiche à chaque image) | | fait, trous écartés |
| Valider : étape de la frise, coche, « Révisé aujourd'hui » | l'étape se remplit, la coche grandit, le trait avance, « Révisée aujourd'hui » paraît en fondu | | fait |
| « Passer » qui devient « Suivant » | fondu | | fait |
| Surlignage d'un passage, passage actif | fond posé sec, exprès (rang 11) | | écarté |
| Coches des premiers pas, des échantillons de papier | la coche grandit comme les autres | | fait |

### Ce que je propose de ne pas animer

- L'éditeur d'Écrire et l'îlot des Schémas, et leur échange avec le Markdown ou l'aperçu.
- Les blocs posés au-dessus de l'éditeur (conflit, avis, ruban réduit) : le bloc s'estompe,
  l'éditeur prend sa place d'un coup.
- Tout ce qui change parce que la fenêtre change de taille.
- La barre de titre en plein écran : la fenêtre change d'état au même instant.
- Le zoom, le papier d'une fiche, l'aperçu d'impression. (Le changement de thème, d'abord écarté, bascule en fondu : rang 10 de la liste « Fluidité ».)

## Fluidité : ce qui reste à gagner (maquettes, rangée 20)

Relevé après l'essai 11. Les animations d'arrivée sont en place ; ce qui donne encore une impression de coupure, c'est ce
qui part d'un coup, ce qui saute pour faire de la place, et l'application occupée pendant qu'elle anime.

| Rang | Point relevé | Modification proposée | Maquette |
| --- | --- | --- | --- |
| 1 (fait, à la demande : quand le pointeur ou le clavier arrive sur « Écrire ») | L'éditeur se crée à chaque entrée en écriture : 170 à 430 ms d'attente, pendant lesquels l'application est occupée et les animations sautent des images | Le créer d'avance, caché, dès que la fiche s'ouvre en lecture ; le garder d'une entrée à l'autre | 20A |
| 2 (fait, l'alignement seulement en haut de la fiche) | Le ruban pousse le texte d'un coup en paraissant ; au relais entre la fiche lue et l'éditeur, le texte change de place | Le texte descend avec le ruban (220 ms) ; la lecture et l'éditeur posent le premier bloc au même endroit, le titre de la fiche s'efface vers le haut | 20A |
| 3 (fait, sauf les menus : Windows retire leur fenêtre dès qu'ils se ferment, il n'y a plus rien à estomper ; sauf la vue quittée, qui disparaît d'un coup : seule la vue qui arrive bouge (elle monte de 28 px et se pose en 300 ms, sur la courbe des pages de Windows, mesurée sur PowerToys : 0,1 ; 0,9 ; 0,2 ; 1) ; et sauf le ruban, qui part de nouveau d'un coup en quittant l'écriture : resté à l'écran le temps de s'effacer, il se superposait aux barres de la lecture et gardait un éditeur qui n'existait plus) | Rien de ce qui part n'est animé : vue quittée, dialogue, menu, avis, ruban en quittant l'écriture | Un départ en 120 ms, sur une courbe qui accélère ; une vue arrive du côté où l'on va. Un avis garde son texte en s'effaçant, le ruban ce qu'il montrait ; rien de ce qui part ne reçoit plus de clic. L'image de la vue quittée est bornée à 1,5 million de points, pour ne pas retarder le changement sur un très grand écran | 20B |
| 4 (fait, en lecture et en révision ; en écriture, la fenêtre de l'éditeur ne peut pas glisser) | Un volet glisse, mais le texte saute à sa nouvelle place | Le texte glisse en même temps (position affichée animée, une seule mise en page) | 20C |
| 5 (fait pour le Carnet, les Définitions et les Citations : une à trois lignes visibles retirées, rien d'autre de changé) | Une ligne retirée disparaît et la liste remonte d'un coup | Elle s'efface (120 ms), la liste se referme (220 ms) | 20C |
| 6 (fait en lecture et en révision : titre du plan, passage, trou suivant, lecture à voix haute ; de loin, la vue saute d'abord tout près) | Aller à un titre, à un passage, au trou suivant : un saut | Défilement accompagné de 220 ms au plus | 20D |
| 7 (fait : le squelette rend sa place et s'efface sous le contenu, qui paraît en fondu ; huit pages) | Squelette remplacé d'un coup par le contenu | Fondu croisé de 220 ms | 20D |
| 8 (fait : à chaque fois qu'une vue montre sa liste pour la première fois, sauf si une ligne nouvelle y arrive ; les six premières lignes l'une après l'autre, les suivantes avec la sixième, pour que le bas de la liste ne soit pas là avant le haut ; pas pendant que la page de la liste arrive : un seul mouvement à l'écran) | Une liste entière paraît en bloc | Courte cascade : 35 ms d'écart, six lignes au plus | 20C |
| 9 (fait : deux courbes ; la troisième durée attend l'essai) | Une seule courbe pour tout, deux durées | Une courbe d'arrivée et une de départ ; une troisième durée (320 ms) pour les grandes surfaces, si l'essai le demande | 20B |
| 10 (fait : l'image de la fenêtre dans l'ancien thème s'efface par-dessus le nouveau ; l'éditeur et les schémas, fenêtres natives, changent d'eux-mêmes) | Le thème bascule d'un coup | Fondu des couleurs en 120 ms | 20D |
| 11 (fait : jauges et progression de séance qui avancent, compteurs dont l'ancienne valeur sort par le haut, barres de la semaine, de la Charge et des Statistiques qui poussent, étape validée qui se remplit avec sa coche et son trait, « Passer » qui devient « Suivant » en fondu ; les trous découverts et les passages surlignés changent d'un coup : animer la couleur d'un morceau de texte refait la mise en page de toute la fiche à chaque image ; la définition demandée et « Révisé aujourd'hui » paraissent en fondu, les coches des premiers pas et des papiers grandissent comme les autres) | Compteurs, jauges, étape validée, trous révélés : secs | Voir « Nombres et jauges » et « Révision » plus haut | 19C |
| 12 (fait : les volets et barres qui glissent, et le texte qui suit un volet, sont mis en image à l'échelle de l'écran le temps du trajet, puis redessinés ; pas au-delà de 4 millions de pixels ; la mesure sur un vrai écran reste à faire) | Les blocs qui glissent sont redessinés à chaque image | Les mettre en image le temps du trajet (`BitmapCache`) | — |

Les rangs 1 et 2 comptent le plus : ce sont eux qui séparent encore l'entrée en écriture d'un seul mouvement continu.

## Plan d'action

Une demande de fusion par lot, chacune avec ses essais (`InterfaceMotionTests`),
ses captures de 470 px à l'ultra-large en clair et en sombre, et un installateur d'essai.

1. **Correctifs** : cadre du choix, glissement réel, Lire ↔ Réviser, ruban, bord du menu.
2. **Réglages par famille** (fait) : la porte `Moves` par famille, les préférences, la page
   Apparence. Tout ce qui suit naît avec son interrupteur.
3. **Quatre outils communs**, petits et sans mise en page par image : montrer ou cacher
   un bloc en le faisant glisser (`Transitions.Shown`, fait), le déplier ou le replier (découpe), remplacer un contenu (fondu), retirer une ligne, faire changer un
   nombre ou une jauge. Chacun arrête proprement l'animation précédente s'il est relancé.
4. **Menu et volets** : volets de la fiche, groupes, dossiers, barres, bandeaux.
5. **Listes, aperçus, palette, cartes flottantes.**
6. **Nombres, jauges, révision, séance.**
7. **Finitions** : retours au toucher manquants, et le défilement accompagné s'il est retenu.

### Garde-fous

- Rien ne s'anime sur un élément qui n'est pas à l'écran ; ce qui est lancé pendant que
  l'application est occupée attend d'être affiché (`EnterOnceShown`).
- Chaque animation se termine sans rester accrochée (`FillBehavior.Stop`) : l'état final
  est celui de la mise en page, pas celui de l'animation.
- Dans une liste, trois lignes animées au plus à la fois ; au-delà, tout paraît d'un coup.
- Durée nulle (réglage, Windows, famille éteinte, essais) : le même code, sans animation.
- Chaque outil a un essai qui le relance en cours de route et un essai à durée nulle.
- Aucune animation ne part d'un gestionnaire de mise en page sans condition qui l'arrête : une
  mise en page qui relance une animation, laquelle redemande une mise en page, fait fermer
  l'application par WPF à la cent cinquante-troisième passe. Par sûreté, un élément qui lance
  plus de trente animations d'affilée, sans que l'application ait repris la main, est coupé
  (`Transitions.LoopCut`) et le journal dit lequel.
- Une rafale de valeurs n'est pas une boucle : une jauge, une barre de séance ou un compteur qui change encore pendant son
  trajet repart de là où il est, dans la même course (le 22/11, la jauge du téléchargement de la mise à jour était coupée
  dix-huit fois). Un travail qui dit où il en est (téléchargement, conversion) passe par `PacedProgress` : une dizaine de
  comptes par seconde au plus, toujours le dernier.
- Un avis ne se montre que s'il a quelque chose à dire (un titre ou un message), et ne s'efface
  en fondu que s'il a été vu : une page qui s'ouvre pose ses avis ouverts avant que ses liaisons
  ne les ferment, et ils paraissaient vides un instant.
- Dans une phrase qui porte un compte (« Texte à trous : 1 sur 3 affichés. »), seul le compte
  roule : la phrase est en morceaux, le reste ne bouge pas.
- Aucune animation par image sur le texte d'une fiche (couleur d'un `Run`) : chaque image
  referait la mise en page du document.
- L'image de la fenêtre (ancien thème) est prise sur la place que la mise en page lui
  donne, pas sur le contour de ce qu'elle dessine : un essai compare ses points à ceux de la fenêtre.
- Une page qui arrive est seule à bouger, et ne passe jamais sur la barre de titre, le menu ou les
  onglets : un essai le vérifie à 470, 1000 et 1500 px, en clair et en sombre.
