# Journal des modifications

Toutes les modifications notables de kyfRev (génération .NET) sont consignées ici.

Le format suit [Keep a Changelog 1.1.0](https://keepachangelog.com/fr/1.1.0/) et le projet
respecte le [versionnement sémantique](https://semver.org/lang/fr/spec/v2.0.0.html).

## [Non publié]

## [1.1.0-beta.8] - 2026-12-24

### En bref
- Examens : une fiche déjà terminée revient une dernière fois la veille de l'examen, à l'étape « Veille ».
- Fermer kyfRev, quitter une fiche, verrouiller le coffre ou arrêter Windows enregistre d'abord ce que vous écrivez. Si
  c'est impossible, le texte est gardé à part et revient à la prochaine ouverture, ou une fenêtre vous dit pourquoi.
- Arrêter Windows ne coupe plus une conversion du coffre en plein travail. Si une coupure de courant laisse un dossier
  temporaire, kyfRev le signale au lancement suivant et propose de le retirer.
- Écrire : un enregistrement qui avait échoué est retenté quand vous revenez à la lecture, imprimez ou verrouillez, et
  kyfRev n'attend plus que deux secondes un éditeur figé.
- Définitions, citations et commentaires : une saisie en cours n'est plus perdue sans rien dire à la fermeture ou au
  verrouillage.
- Assistant : « Signaler » ouvre le formulaire d'anomalie pour un contenu qu'il a écrit.
- Sécurité : un fichier piégé ne ferme plus kyfRev à son ouverture, et le journal de diagnostic ne nomme plus votre coffre.

### Ajouté
- Examens : une fiche dont le cycle est terminé revient une dernière fois la veille de l'examen, à l'étape « Veille ».
  Jusqu'à présent, rien n'était plus prévu après J30, même si l'examen tombait des mois plus tard. Cela vaut aussi pour
  les fiches déjà archivées ; celles archivées à la main ou exclues des rappels ne reviennent pas.
- La ligne d'un examen dit combien de fiches déjà terminées reviendront la veille. La charge à venir et l'agenda exporté
  les comptent.
- Le texte d'une fiche qui n'a pas pu être enregistré n'est plus perdu quand kyfRev se ferme ou s'arrête d'un coup. Il est
  gardé à part, dans le coffre (chiffré si le coffre l'est), et revient à la prochaine ouverture.
- Fermer kyfRev sur une fiche encore tenue après cinq secondes, ou modifiée ailleurs, ne demande donc plus rien. La
  fenêtre ne paraît que si le texte ne peut pas non plus être gardé à part puis rendu : disque plein, coffre introuvable,
  fiche disparue.
- À l'ouverture du coffre, si la fiche n'a pas changé, son texte y est enregistré et un avis le dit ; l'ancien va dans
  l'historique.
- Si la fiche a changé entre-temps, un avis et une ligne d'Aujourd'hui le disent. « Ouvrir la fiche » vous mène aux deux
  versions, avec la date de votre texte ; celle que vous ne gardez pas va dans l'historique.
- « Fermer sans enregistrer » et « Continuer sans enregistrer » mettent ce texte dans l'historique de la fiche, si le
  coffre peut l'y mettre : il ne revient pas de lui-même.
- Quitter une fiche ne perd plus rien sans le dire. Jusqu'à présent, la nouvelle vue paraissait tout de suite, et un
  enregistrement qui échouait emportait le texte avec la page.
- Quitter une fiche, en Lire, en Réviser ou en Écrire (le menu, les onglets, Ctrl+1 à 9, la recherche, un lien, « Retour »,
  « Suivant » en séance, un fichier .md reçu) : kyfRev l'enregistre d'abord. S'il n'y a rien à enregistrer, ou si c'est
  enregistré aussitôt, la vue change sans rien montrer. Il en va de même pour un fichier ouvert d'ailleurs.
- Si l'enregistrement prend plus d'une demi-seconde, la pastille « Enregistrement avant de quitter la fiche… » paraît et
  la saisie s'arrête. Ensuite, comme à la fermeture : une fiche tenue est réessayée cinq secondes, puis une fenêtre dit
  pourquoi, et nomme la vue qui s'ouvrira (« … et ouvrira « Carnet » dès que ce sera fait. »). Dès que c'est enregistré,
  la vue s'ouvre seule.
- Dans cette fenêtre, « Revenir à la fiche » garde la fiche, et le menu revient sur elle. « Continuer sans enregistrer »
  (ou « Continuer quand même », « Continuer sans la garder », « Continuer sans ma version », « Continuer ») laisse ce
  texte et ouvre la vue demandée.
- Une autre demande pendant l'attente change la vue qui s'ouvrira : la dernière l'emporte. Fermer kyfRev pendant
  l'attente prend sa place, avec les textes de la fermeture.
- Les définitions, les schémas et les citations se quittent toujours sans attendre : ils gardent leur brouillon, que la
  fermeture et le verrouillage rattrapent.
- Citations : un formulaire modifié s'enregistre quand vous fermez kyfRev ou que le coffre se verrouille. Avant, il
  disparaissait en silence. Sans son texte, « Cette citation n'est pas finie » vous le dit à la fermeture ; au
  verrouillage, il est abandonné.
- Verrouillage : une fiche tenue par un autre programme, ou un coffre occupé, est réessayé cinq secondes, sous la pastille
  « Enregistrement avant de verrouiller… ». Ensuite, un avis dit que le coffre n'est pas encore verrouillé ; kyfRev réessaie
  toutes les deux secondes et le verrouille dès que c'est enregistré. Une frappe ou un clic dans kyfRev l'annule.
- Verrouiller pendant que kyfRev quitte une fiche n'est plus sans effet : vous restez sur la fiche, puis le coffre se
  verrouille.
- Changer de coffre depuis les Paramètres enregistre d'abord ce qui attend, dans toutes les vues, ou dit pourquoi ce n'est
  pas possible. « Revenir » garde le coffre actuel.
- Mettre à la corbeille la fiche ouverte la quitte d'abord : son texte s'enregistre, ou la fenêtre le dit, et « Revenir »
  la garde hors de la corbeille.
- Fermer kyfRev ne perd plus rien sans le dire. Jusqu'à présent, il se fermait même quand l'enregistrement avait échoué.
- Fermer kyfRev : à la croix, avec Alt+F4, par « Quitter » de l'icône de la barre d'état ou par « Redémarrer maintenant »
  d'une mise à jour, kyfRev enregistre d'abord ce qui s'écrit : la fiche, un fichier ouvert d'ailleurs, un schéma, une
  définition, un commentaire. Si tout est enregistré, il se ferme sans rien montrer.
- Fermer kyfRev : si l'enregistrement prend plus d'une demi-seconde, la pastille « Enregistrement avant de fermer… »
  paraît et la saisie s'arrête. Une fiche tenue par un autre programme (la synchronisation, l'antivirus) est réessayée
  cinq secondes au plus.
- Fermer kyfRev : au-delà de ces cinq secondes, ou pour toute autre raison, une fenêtre dit ce qui n'est ni enregistré ni
  gardé à part, et pourquoi. Si la fiche est tenue, le disque plein ou le coffre introuvable, kyfRev réessaie toutes les deux secondes
  et se ferme dès que c'est enregistré.
- Dans cette fenêtre, « Revenir à la fiche » (ou au schéma, au fichier, à la définition, au commentaire), Entrée ou Échap
  garde kyfRev ouvert et vous ramène à ce qui attend, même depuis une autre vue. « Fermer sans enregistrer » laisse ce
  texte et passe au suivant, s'il en reste, puis ferme.
- Fiche modifiée hors de kyfRev, si votre version n'a pas pu être gardée à part : « Fermer » la met dans l'historique. Si c'est impossible, kyfRev
  reste ouvert et le dit.
- Plusieurs textes en attente : ce que la page affichée n'a pas pu enregistrer vient en premier, puis ce qui demande un
  choix, puis ce qui attend. Tant que la page affichée a un texte en attente, revenir vous y laisse.
- La fenêtre paraît au bout de cinq secondes, même si un enregistrement dure encore. Une fois tout laissé, un autre texte
  peut alors s'afficher avant la fermeture.
- Pendant l'attente, la croix, la frappe, la navigation (le menu, même montré au survol, les onglets, la recherche), les
  commandes de la barre (thème, plein écran) et la capture rapide sont arrêtées. La fenêtre se réduit, s'agrandit et se
  zoome toujours, et le raccourci de verrouillage répond.
- Un fichier .md ouvert pendant l'attente s'ouvre quand vous revenez, si le texte où vous revenez est enregistré. Sinon,
  il est oublié.
- Verrouillage : si le coffre se verrouille pendant que la fenêtre attend votre choix, la fermeture s'arrête, puis le
  verrouillage se fait comme d'habitude.
- Verrouillage : si vous fermez kyfRev pendant que le coffre se verrouille, il attend la fin, sous la pastille.
  Verrouillé, kyfRev se ferme ; resté ouvert, la fermeture reprend.
- Si ce verrouillage attend une longue opération sur le coffre, la fenêtre « Votre texte n'est pas encore enregistré »
  paraît au bout de cinq secondes, sans nommer aucun texte. Le bouton de retour garde kyfRev ouvert et le verrouillage
  continue ; « Fermer sans enregistrer » ferme kyfRev.
- Mise à jour : si un texte garde kyfRev ouvert après « Redémarrer maintenant », rien ne s'installe. Un avis le dit, et la
  mise à jour s'installera à la prochaine fermeture. Si c'est le verrouillage du coffre qui arrête la fermeture, aucun
  avis : elle s'installera de même.
- Arrêt de Windows : à l'arrêt, au redémarrage ou à la déconnexion, kyfRev enregistre d'abord ce qui s'écrit, trois
  secondes au plus. Si tout est enregistré, ou gardé à part, Windows continue.
- Arrêt de Windows, texte ni enregistré ni gardé à part : kyfRev retient Windows. Son écran dit « Un texte n'est pas enregistré. », sans
  titre de fiche, et la fenêtre de kyfRev revient avec le message habituel, même cachée dans la barre d'état.
- Si le texte s'enregistre entre-temps, kyfRev se ferme ; de même avec « Fermer sans enregistrer ». Le bouton de retour
  le garde ouvert, et il ne retient plus Windows.
- Si vous arrêtez quand même, ou si Windows passe outre (il peut le faire seul au bout de quelques secondes), kyfRev fait
  un dernier essai de trois secondes, efface la clé du coffre et retire son icône de la barre d'état. Ce qui ne s'écrit
  pas est perdu.
- Arrêt de Windows et mise à jour : une mise à jour prévue ne s'installe jamais pendant un arrêt, même si kyfRev se ferme
  après l'avoir retenu. Elle attend la prochaine fermeture.
- Conversion coupée : une conversion du coffre coupée net (coupure de courant, plantage, arrêt de Windows au-delà des dix
  secondes) laisse son dossier temporaire. Au lancement suivant, une bande le signale au-dessus de la page, même sur
  l'accueil et l'écran de déverrouillage. Elle donne le nom du dossier ; son chemin complet est dans l'infobulle.
- Après un déchiffrement, la bande dit « Un déchiffrement interrompu a laissé une partie du coffre en clair dans « … » :
  elle se lit sans mot de passe. ». Après un chiffrement ou un renouvellement des clés, elle parle d'un coffre inachevé et
  rappelle que le vôtre n'a pas changé.
- Plusieurs dossiers restés passent un par un, le plus ancien d'abord. La bande ne prend pas le clavier, mais Tab y
  arrive avant la page, et le lecteur d'écran l'annonce une fois.
- « Afficher dans l'Explorateur » ouvre le dossier où il se trouve, le dossier resté sélectionné. La croix,
  « Plus tard », ferme la bande pour cette fois : elle revient au lancement suivant tant que le dossier est là.
- « Retirer… » demande confirmation, avec le nom du dossier, son chemin complet et ce qu'il contient (« 714 fichiers ·
  180 Mo »). « Retirer » efface ses fichiers pour de bon, sans passer par la Corbeille, et « Dossier retiré. » le
  confirme. Votre coffre n'est pas touché.
- Si un fichier ne s'efface pas, la fenêtre reste ouverte, le nomme et dit pourquoi ; « Réessayer » recommence. Ce qui
  reste est encore signalé au lancement suivant.
- kyfRev ne retire que le dossier qu'il a noté, à l'endroit exact où la conversion l'a créé, et n'efface rien
  au-dehors : un lien posé dedans, ou à la place d'un de ses dossiers pendant le retrait, est retiré comme lien, sans
  toucher à ce vers quoi il mène. Un dossier qui a changé depuis, sur un lien par exemple, n'est jamais vidé : une
  pastille le dit, et c'est à vous de le retirer. Un dossier ouvert comme coffre dans kyfRev n'est pas vidé non plus.
- Un autre dossier renommé comme lui n'est ni signalé ni effacé : kyfRev reconnaît le sien à l'identifiant que Windows lui
  a donné à sa création (les clés en FAT32 ou exFAT n'en donnent pas). Au-delà de 512 dossiers les uns dans les autres,
  « Retirer » s'arrête et nomme le premier.
- La page de la conversion : si son dossier temporaire reste, son message ajoute « kyfRev le signalera au prochain
  lancement. ». Son texte d'aide ne dit plus de le retirer à la main.
- kyfRev note le dossier dès sa création, parmi les réglages de cet ordinateur : jamais dans le coffre, ni dans l'export
  « Réglages de cet ordinateur ». Une copie portable lancée sur un autre ordinateur ne regarde pas les dossiers notés
  ailleurs. Si la note ne peut pas s'écrire, la conversion se fait quand même, sans la phrase du prochain lancement.
- kyfRev retient 100 dossiers au plus : au-delà, le plus ancien est oublié. Un dossier injoignable depuis plus de
  30 jours (sur une clé jamais rebranchée) l'est aussi.
- Les conversions de l'outil `kyfrev-coffre` ne sont pas notées : un dossier qu'il laisse n'est pas signalé.
- kyfRev peut être livré en paquet pour le Microsoft Store. Installé ainsi, il est mis à jour par le Store, se lance avec
  Windows si vous le voulez, et propose d'ouvrir vos fichiers .md. Il reprend le dernier coffre et les extensions d'une
  version déjà installée. Un coffre rangé dans les données d'application n'y est ni repris, ni ouvert, ni créé, et aucune
  sauvegarde n'y va : Windows garderait à part ce que le paquet y écrit, puis l'effacerait avec lui. L'outil
  `kyfrev-coffre` n'est pas dans ce paquet. Les versions installée et portable ne changent pas.
- Assistant : « Signaler », au pied de son volet, ouvre le formulaire d'anomalie dans le navigateur, sans rien y joindre.
  En fenêtre étroite, c'est une icône en haut du volet.

### Corrigé
- Charge à venir : les étapes projetées ne dépassent plus la veille d'un examen, comme les vraies échéances.
- Écrire : si l'éditeur ne répond pas quand vous demandez le Markdown, ou s'il s'arrête, un message le dit, et dit si vos
  derniers mots peuvent manquer. Avant, rien ne s'affichait dans le premier cas, et « Rien n'est perdu » dans le second.
- Imprimer (Ctrl+P) ne s'ouvre plus sur une version sans vos derniers mots quand l'enregistrement échoue : le message
  au-dessus du texte dit pourquoi.
- « Ajouter au coffre… » d'un fichier qui ne peut pas être enregistré dit pourquoi, au lieu de ne rien faire.
- La fenêtre s'agrandit et se zoome vraiment pendant que kyfRev enregistre avant de fermer ou de changer de vue.
- Écrire : un enregistrement qui avait échoué, parce que la synchronisation ou l'antivirus tenait la fiche, est retenté
  quand vous revenez à la lecture, imprimez ou verrouillez le coffre. Avant, « Lire » ne répondait plus et le coffre
  refusait de se verrouiller tant que vous n'aviez pas cliqué sur « Réessayer » ou retouché le texte.
- Écrire : « Modifié » restait affiché après une impression, alors que le texte était celui du disque. L'état est
  maintenant « Enregistré », et le message d'un échec réglé s'en va.
- Écrire, après « Garder ma version » : si l'enregistrement échouait à cet instant, ou si la fiche changeait encore sur le
  disque, kyfRev pouvait ensuite la tenir pour enregistrée, alors que le disque gardait l'autre version. Votre choix vaut
  maintenant jusqu'à ce qu'il soit écrit.
- Écrire, après « Recharger la version du disque » : un éditeur lent qui répondait juste après ne remet plus votre ancien
  texte par-dessus celui du disque.
- Écrire : passer au code pendant que le texte mis en forme prend encore un gros collage ne perd plus ce collage. Tant que
  l'éditeur n'a pas répondu, vous restez dans le texte mis en forme.
- Écrire et Schémas : quand l'éditeur se fige, une fenêtre de kyfRev ouverte par-dessus ne reste plus cachée derrière lui,
  et kyfRev ne l'attend plus que deux secondes avant de vous répondre, au lieu de six pour une fiche et de dix pour un
  schéma. Il est redemandé à chaque fois : un éditeur seulement lent, et non figé, finit par répondre, et rien de ce qu'il
  tenait n'est perdu.
- Écrire : « Lire » ne reste plus bloqué tant que l'éditeur est figé, quand rien n'y attendait d'être enregistré.
- Disque plein, ou fiche tenue par un autre programme : les essais répétés ne laissent plus de fichiers temporaires dans le
  coffre, et n'ajoutent plus à chaque fois la même version à l'historique.
- Définitions : une définition dont vous venez de changer le terme s'accroche au bon mot, et non à celui du terme d'avant,
  avec « Enregistrer » comme au verrouillage du coffre. Si ce terme n'est écrit nulle part, « Enregistrer » n'écrit rien
  avant de vous avoir proposé le lexique.
- Définitions, au verrouillage du coffre : une nouvelle définition à écrire dans un lexique est enregistrée comme les
  autres, au lieu d'être abandonnée. Si kyfRev cherche encore où accrocher son terme au bout de quelques secondes, le coffre
  reste ouvert et un avis le dit ; le verrouillage réessaie ensuite.
- Définitions : si la définition est refusée, « Écrire et définir » n'écrit plus le terme une fois de plus à chaque essai,
  même si vous retouchez l'explication entre deux essais : la ligne que kyfRev a écrite est remplacée, jamais une ligne que
  vous avez écrite ou changée vous-même.
- Lire : un commentaire refusé pendant que vous en ouvriez un autre n'est plus perdu. Sa saisie se rouvre avec son texte, et
  l'autre ne s'ouvre pas : redemandez-la une fois le premier enregistré.
- Lire et Écrire, au verrouillage du coffre : le texte de la fiche s'enregistre même si le commentaire ou la définition en
  cours est refusé, et cette saisie reste ouverte avec ce qui la bloque.
- Verrouillage : une vue qui s'arrête sur une erreur garde le coffre ouvert, avec l'avis habituel, au lieu de laisser
  croire qu'il est verrouillé. L'erreur est notée dans le journal de diagnostic, sans son message.
- Écrire : « Lire », cliqué juste après « Écrire » alors que l'éditeur démarre encore, revient à la lecture. Le clic était
  perdu, et le coffre ne se verrouillait pas à cet instant, même sans rien de tapé.
- Définitions : ouvrir « Nouvelle définition » depuis une recherche, sans rien y écrire, ne retient plus la conversion du
  coffre.
- Arrêt de Windows : une conversion du coffre (« Chiffrer ce coffre… », « Déchiffrer vers un dossier… »,
  « Renouveler toutes les clés… ») n'est plus coupée en plein travail par l'arrêt, le redémarrage ou la déconnexion.
  Avant, son dossier temporaire restait à côté de la destination, en clair après un déchiffrement, et rien ne le
  retirait, pas même le lancement suivant. La source n'a jamais été touchée.
- Arrêt de Windows pendant une conversion : kyfRev retient Windows. Son écran liste kyfRev avec la raison
  « Le coffre est en cours de chiffrement. », « Le coffre est en cours de déchiffrement. » ou
  « Les clés du coffre sont en cours de renouvellement. ». La fenêtre de kyfRev revient si elle était réduite, sans
  autre message : la page de la conversion montre où elle en est.
- La conversion finie, réussie ou non, kyfRev ne retient plus Windows et reste ouvert sur le résultat, avec ce qui
  reste à faire. Il ne se ferme pas de lui-même : relancez l'arrêt si vous l'aviez annulé.
- Si vous arrêtez quand même, ou si Windows passe outre (il peut le faire seul au bout de quelques secondes), kyfRev
  arrête la conversion entre deux fichiers et efface son dossier temporaire, dix secondes au plus. Rien n'est laissé en
  clair, et la source n'a pas changé. Une conversion qui en est à donner son nom au dossier finit : ce dernier renommage
  n'est jamais coupé.
- Au-delà de ces dix secondes, le dossier temporaire reste, comme après une coupure de courant ou un plantage. La
  conversion suivante vers la même destination le nomme et demande de le retirer à la main.
- Fermer kyfRev : pendant une conversion, la croix garde kyfRev ouvert même quand un fichier .md ouvert d'ailleurs la
  recouvre. Avant, elle ne regardait que la page affichée.
- Une conversion refusée ou arrêtée efface son dossier temporaire sans suivre les liens. Avant, si quelqu'un d'autre
  pouvait écrire à côté de la destination et y mettait un lien au mauvais moment, le nettoyage pouvait effacer des fichiers
  ailleurs. Si un lien ou un autre dossier a pris la place du dossier temporaire, kyfRev n'y efface rien et le dit. Un
  fichier tenu par un autre programme n'empêche plus d'effacer les autres.

### Sécurité
- Un fichier dont l'en-tête se cite lui-même fermait kyfRev d'un coup à son ouverture. La bibliothèque qui lit ces
  en-têtes, YamlDotNet, passe en 18.1.2 ([GHSA-r5w3-c3gf-w53h](https://github.com/advisories/GHSA-r5w3-c3gf-w53h)).
- Journal de diagnostic (`kyfRev.log`) : il ne nomme plus le coffre. Le chiffrement, le déchiffrement, le renouvellement
  des clés, le verrouillage et la sauvegarde du jour y écrivaient le chemin du coffre, avec son nom : seul le dossier de
  votre profil Windows était masqué. Une conversion y note maintenant son sens, son issue et le nombre de fichiers.
- Journal de diagnostic : l'échec de la sauvegarde du jour, de la rotation des sauvegardes ou de la préparation de la
  journée s'y note par sa cause, sa nature et le code de Windows. Son message, qui citait souvent un chemin, n'y est plus.
- Journal de diagnostic : un arrêt inattendu y garde l'erreur entière, mais le nom du coffre devient `<coffre>` dans les
  chemins qu'elle cite, avec ses voisins (« … chiffré », « … (en clair) »). Cela vaut pour le coffre ouvert, ceux ouverts
  plus tôt et celui à rouvrir au démarrage, ainsi que pour tout dossier qui contient un dossier d'un coffre.

## [1.1.0-beta.7] - 2026-12-16

### En bref
Ce résumé part de la 1.1.0-beta.5 : la 1.1.0-beta.6, préparée le 29 novembre, n'a jamais été publiée, et
[ses changements](https://github.com/KyllianFF/kyfRev/blob/main/CHANGELOG.md#110-beta6---2026-11-29) arrivent avec cette
version. Le dépôt de kyfRev a changé d'adresse, et la beta.5 cherche encore à l'ancienne : installez cette version
par-dessus, à la main, une seule fois.

- Réviser : tapez votre réponse, kyfRev la compare à la bonne et montre l'écart. Avant d'afficher une réponse, il demande
  si vous êtes « Sûr » ou « Hésitant » (Entrée l'affiche sans rien dire) ; sur un trou, « Hésitant » donne d'abord un indice.
- Séance : ce que vous avez oublié revient en fin de séance, sans changer le calendrier. Cela se coupe dans Paramètres ›
  Révisions.
- Thème sombre : « Comme Windows » prend maintenant « Ardoise », un sombre neutre et bleuté, quand Windows est en sombre.
  « Sombre » reste dans Paramètres › Apparence.
- Lire, Réviser, Écrire : la fiche reste au même endroit d'un mode à l'autre, et une fiche en pages ne perd plus de texte
  entre deux feuilles.
- Coffre synchronisé entre plusieurs ordinateurs : kyfRev prévient quand un autre poste l'a ouvert et relit ce qu'il y
  écrit. « Comparer et fusionner… », dans Santé du coffre, réunit deux versions d'une fiche en conflit.
- Coffre chiffré : une fois verrouillé, il le reste après un redémarrage. Il peut s'ouvrir avec Windows Hello, et
  « Renouveler toutes les clés… » le chiffre de nouveau si un mot de passe a pu être vu.
- Écrire : une image se rogne à sa place dans le texte, et les pages se coupent comme dans un traitement de texte.
  Insertion › Exercice ajoute un exercice de sous-réseau, VLSM, binaire ou hexadécimal, dont l'énoncé change à chaque
  révision.
- Statistiques : « Ce qui reste à chaque étape » montre à quelle étape vous oubliez le plus, et « Qui résistent » liste ce
  que vous oubliez souvent.
- Aujourd'hui : la colonne de droite se replie. Deux options, coupées au départ : un rappel du jour à l'heure choisie
  (Paramètres › Démarrage et barre d'état), et la liste du jour dans un fichier du coffre, à cocher sur le téléphone
  (Paramètres › Révisions).
- Schémas réseau, un module à activer dans Paramètres › Modules et extensions : l'éditeur est refait, et le plan prend toute
  la fenêtre. Un schéma peut avoir plusieurs pages, partir d'un modèle, s'échanger avec draw.io ou venir d'un fichier Visio.
- Schémas réseau, en mode « Avancé » : « Revue » relève les incohérences et les points de sécurité, « Simuler une panne… »
  montre ce qui s'arrête, « Réorganiser » range le plan.
- Assistant facultatif, éteint au départ : il propose des reformulations, des mots à masquer ou à définir, et aide à dessiner
  un schéma. Il passe par Claude Code, que vous installez et connectez vous-même. Ce que vous lui confiez part chez
  Anthropic ; rien ne s'écrit sans votre accord.

### Ajouté
- Schémas, « Configuration » : un switch, un cœur, un routeur ou un pare-feu a un onglet « Configuration » dans son
  tiroir : le squelette Cisco IOS de ce que le schéma sait de lui (nom d'hôte, VLAN, ports en accès ou en trunk, voix,
  agrégats, description vers l'équipement d'en face, adresses, passerelle, DNS), à copier ou à enregistrer en .txt.
  Trois lignes en tête disent ce qui manque (mots de passe, AAA, routage, spanning-tree) ; rien n'est inventé pour
  combler, les accents sont retirés, les références de secrets ne sortent jamais. Avec une configuration jointe, l'onglet
  montre les écarts sur ce que le schéma sait seulement, et « Montrer » amène le câble en cause au centre du plan.
- Schémas, « Exporter… » : un format « Configuration (texte) », un fichier .txt par équipement choisi, avec un aperçu.
- Schémas, « Décrire… » : on écrit le réseau en une phrase (« deux pare-feu vers Internet, deux cœurs, trois switchs
  d'accès reliés aux deux cœurs… »). L'assistant dit quoi poser et quoi relier, l'application vérifie chaque nom et
  chaque type, range les équipements par rôle comme « Réorganiser », à droite de ce qui est déjà sur la page, et montre
  le tout en pointillés. Le tiroir dit ce qui a été compris et ce qui ne l'a pas été. « Appliquer » (ou Ctrl+Entrée)
  pose tout d'un coup, un Ctrl+Z retire tout ; rien n'est écrit avant. Sans assistant sur le poste, l'application lit
  elle-même les nombres et les types, et pose sans câbles. On y arrive par « Ajouter », par « / » dès que la saisie
  fait plus de trois mots, et depuis un plan vide.
- Schémas, « Simuler une panne » : un interrupteur « Trafic » (touche T) montre par où chaque équipement joint
  l'extérieur. Le chemin est en vert, les câbles doublés non empruntés en pointillés gris, les câbles morts en rouge.
  Quand un équipement ou un câble tombe, le chemin se recalcule : le plan marque qui « prend le relais », et le tiroir
  dit qui est relayé et par où, qui ne change pas, et ce qui couvrirait un équipement resté sans chemin. « Montrer »
  ne garde allumés que les chemins d'une carte. Le chemin est déduit des câbles (le plus court) : le schéma ne sait
  rien de HSRP, de STP ni du routage, et le tiroir le rappelle. Rien n'est écrit dans le schéma.
- Schémas, « Présenter » : un bouton « Trafic » (touche T) montre les mêmes chemins et leurs secours.
- Schémas, « Trafic » : de fins tirets avancent sur les chemins, dans le sens du trafic ; un câble qui tombe bat deux
  fois puis reste rouge. Quand Windows demande des animations réduites, ou au-delà de 150 câbles empruntés, rien ne
  bouge : une pointe de flèche donne le sens sur chaque câble.
- Schémas, « Sécuriser » en deux temps (planches 55A à 55C) : l'assistant ne choisit plus dans une liste fermée et ne
  place rien. Il écrit une intention en six opérations (ajouter, insérer, doubler, zone, VLAN, relier), sur tous les
  types du catalogue, en désignant les équipements par leur nom ; l'application vérifie chaque opération, la place et
  la relie. Ni adresse, ni sous-réseau, ni position ne lui sont envoyés. Ce qui sort des douze ajouts connus porte
  « proposé par l'assistant » et n'est jamais gardé d'office. Ce que l'application refuse (type hors catalogue,
  équipement introuvable, doublon) est rangé sous « Non retenu », avec la raison.
- Schémas, placement des ajouts (planche 55B) : seuls le rang et la colonne qui gênent s'écartent ; les places données
  à la main restent. Pendant la prévisualisation, chaque équipement déplacé garde un contour pointillé à son ancienne
  place. « Réorganiser toute la page » est proposé dans le pied du volet, jamais fait d'office. Sur un plan dessiné de
  côté, avec des zones : une colonne s'ouvre pour ce qui se met en coupure et la zone s'élargit ; un double se pose du
  côté où aucun câble de son original ne court, à l'écart de son nom, et entre dans sa zone ; un ajout « à côté » ne se
  pose ni sur un câble ni dans le cadre d'une zone, et son câble n'enjambe personne ; un câble prévu contourne
  l'équipement qu'il aurait traversé, ou reprend le tracé du câble qu'il double. Les câbles tirés en parallèle entre
  le pare-feu et le cœur passent tous par la prévention d'intrusion.
- Schémas, volet « Sécuriser » (planche 55C) : chaque carte se garde ou s'écarte (« Gardé », ou Espace sur la carte), le
  plan se replace aussitôt ; une carte qui s'appuie sur un ajout écarté le dit. « Montrer » cadre l'ajout et ses
  voisins. Le pied dit ce qu'« Appliquer » fera (ajouts, équipements déplacés, « rien n'est écrit »). Entrée applique,
  Échap annule. Les règles de l'application passent par le même chemin : avec une prévention d'intrusion en coupure,
  aucun second câble ne la contourne plus du pare-feu au cœur.
- Schémas, insertion rapide (planche 54C) : « / » sur le plan ouvre une ligne sous le pointeur ; quelques lettres, Entrée,
  et l'équipement est posé là. S pose un switch et F un pare-feu sous le pointeur, quand rien n'est choisi. « Ajouter »
  (A), dans la barre du bas, ouvre le catalogue : une tuile cliquée se pose au prochain clic sur le plan, Maj+clic la
  pose tout de suite et garde le catalogue ouvert.
- Thème « Ardoise » (planche 53A) : un quatrième choix dans Paramètres › Apparence et dans la palette de commandes, à
  côté de « Comme Windows », « Clair » et « Sombre ». Un sombre neutre, tirant sur le bleu : le saphir marque ce qui est
  choisi, l'émeraude ce qui est prévu ou réussi, l'ambre avertit, le corail alerte. Toute l'application le suit, schémas
  compris. « Sombre » (Veillée) ne change pas. Le bouton de thème de la barre de titre revient au sombre que l'on avait.
  « Comme Windows » prend « Ardoise » quand Windows est en sombre. Pour tenir le contraste, les liens prennent un saphir
  plus clair que les boutons, et le bord des champs est plus clair que le filet des panneaux.
- Schémas, tracé d'une relation (planche 53E) : l'équipement survolé prend un halo à la couleur d'accent et le fil
  s'accroche à son bord, avec un point : on voit où la flèche finira avant de cliquer. Au clavier, Tab passe d'une cible
  possible à l'autre, dans l'ordre de lecture du plan (Maj+Tab revient), et Entrée pose la relation.
- Schémas, image de fond (planche 53E) : son verrou est un bouton de son volet, « Fond verrouillé ». Déverrouillée, elle
  se saisit, se déplace et se redimensionne, toujours sous tout ; reverrouillée, les clics la traversent de nouveau.
  Alt+clic la choisit toujours.
- Schémas, mode présentation (planche 53B) : « Présenter » dans l'en-tête (sous « Plus » en fenêtre étroite), ou la touche
  P. Le plan reste seul à l'écran, la fenêtre de kyfRev passe en plein écran sans barre de titre ni menu ; Échap, P ou F
  ramène tout. Rien ne se modifie : glisser et la molette déplacent la vue, ← et → changent de page, un clic sur un
  équipement dit son nom, son adresse et son rôle, le clic droit propose « Simuler une panne ». Le cartouche de l'export
  se pose en haut à droite, la légende se montre avec L, les câbles font 2 px au moins et les noms sont un cran plus
  gros. Une pilule en bas change de vue : Physique, Logique et VLAN, et « Sécurité », la vue physique avec les pastilles
  de la revue (un clic sur une pastille dit le point en une phrase). La vue du schéma, elle, ne change pas. En fenêtre
  étroite, les vues deviennent une liste. En mode simplifié, la pilule ne propose pas de changer de vue.
  Quand le schéma a plusieurs pages, la pilule commence par une bascule : page précédente, le nom de la page et son
  rang, page suivante ; au bout, la flèche s'éteint. En fenêtre étroite, il n'en reste que les flèches et le rang.
- Schémas, « Exporter… » (planche 53B) : une case « Fond clair, pour l'impression », cochée au départ ; décochée, l'image
  PNG ou SVG sort dans le thème à l'écran, sur son fond. Et un format PDF, qui ouvre la fenêtre « Imprimer » : on y
  choisit l'imprimante PDF de Windows, une page par feuille (un schéma à la fois).
- Schémas, « Espacer » et « Resserrer » (planche 53D) : deux boutons au bas du plan, deux entrées du menu « Réorganiser »
  (et de « Plus » en fenêtre étroite). Tout s'écarte du centre de 18 % : les distances changent, pas les tailles, et les
  alignements sont gardés. Sur les équipements choisis s'il y en a au moins deux, sinon sur toute la page. Les zones
  suivent, place et taille ; les notes et les textes suivent leur place ; les coudes et la courbure des câbles réglés à
  la main suivent le même écart. Un équipement verrouillé reste en place, et la consigne le dit. « Resserrer » est
  l'inverse exact : Espacer puis Resserrer rend le plan ; il se grise quand deux équipements se toucheraient. Le plan
  glisse en 220 ms (d'un coup en animations réduites) et se recadre s'il sort de la vue ; un seul Ctrl+Z défait le
  geste. Les places gardent désormais leurs décimales dans le fichier du schéma.
- Assistant, socle (rangée 47D) : un onglet « Assistant » dans les Paramètres. Éteint au départ ; tant qu'il l'est, kyfRev
  n'envoie jamais rien. Il répond par le programme Claude Code installé sur ce poste, avec le compte auquel vous vous y
  êtes connecté vous-même : kyfRev ne voit ni compte ni mot de passe, et le lance sans aucun outil (il ne lit aucun
  fichier, n'écrit rien, ne va pas sur le web), sans y mêler vos propres réglages de Claude Code (consignes, mémoire,
  automatismes). « Essayer » envoie une phrase d'essai, rien du coffre. Chaque coffre
  s'autorise à part, sur ce poste. Les cinq textes donnés à l'assistant (consignes communes, toute la fiche, un passage
  choisi, schéma réseau, à propos de moi) se lisent, se récrivent et se rétablissent.
- Assistant, fiche entière (rangées 47A et 47E) : en Écrire, dans un coffre qui l'autorise, un bouton « Assistant » au
  bout du ruban (sous « ⋯ » en fenêtre étroite) fait lire la fiche et ouvre un volet de propositions à côté d'elle, un
  tiroir sous elle quand la place manque. Quatre familles : reformuler, à masquer en révision, à définir (le mot rejoint
  le lexique de la fiche), manques (« À vérifier avec votre cours »). Rien ne s'écrit sans « Accepter », le texte proposé
  se retouche avant, et ce qui est accepté passe par l'éditeur : Ctrl+Z le défait. La première fois dans un coffre, une
  fenêtre montre ce qui part (la fiche, les consignes, « À propos de moi », avec leur nombre de mots, et le texte exact
  à la demande) ; « Ne plus me le demander pour ce coffre » est décochée au départ. Pendant la lecture, « Arrêter » ;
  sans rien à proposer ou en cas de panne, une phrase le dit, avec « Réessayer ». Un passage à masquer est mis en gras,
  seule façon de masquer dans kyfRev. Refermé puis rouvert, ou au retour de Lire ou de Réviser, le volet montre ce qu'il
  avait trouvé sans rien renvoyer ; « Redemander », dans son en-tête, fait relire la fiche. Rien n'est gardé une fois
  la fiche quittée.
- Assistant, réécrire toute la fiche (rangée 48A) : le volet s'ouvre sur deux choix, « Des propositions » et « Réécrire
  toute la fiche », et rien ne part avant ce choix. La version récrite ne s'écrit pas : elle se compare à la place de
  l'éditeur, le texte d'aujourd'hui à gauche, le proposé à droite, avec un interrupteur par bloc changé, « Tout prendre »
  et « Tout garder ». « Valider la bascule » écrit les blocs pris d'un seul geste (un Ctrl+Z ou « Annuler la bascule » le
  défait), « Annuler » ne touche à rien. Schémas, blocs de code, tableaux, images et lexique ne sont jamais récrits, même
  si l'assistant y a touché. Un bloc auquel tient un passage est gardé au départ, avec un avertissement. En fenêtre
  étroite, une carte par bloc avec « Avant / Après ». Ses consignes se règlent dans les Paramètres (« Réécrire la fiche »).
- Schémas : ce que le dessin ne dit pas (rangée 50). Chaque VLAN du schéma a un usage (utilisateurs, voix, serveurs,
  stockage et sauvegarde, gestion, invités, DMZ, production) ; sans choix, il se déduit du nom et s'écrit « (déduit) »,
  à confirmer. Chaque équipement a une criticité (normale, importante, critique), déduite du type tant qu'elle n'est pas
  choisie. Le menu « Relation » range ses treize genres en quatre groupes, dont trois nouveaux : flux de données (son
  nom, avec quatre propositions, et son débit se saisissent sitôt la flèche tracée), administration / supervision,
  authentification / annuaire. Un bouton de la barre d'outils masque ou montre les flèches de services et flux dès
  qu'il y en a une ; le réglage est aussi dans le menu de l'œil. L'assistant, si la sécurité lui est demandée, reçoit
  en plus l'usage, la criticité et ces relations, toujours montrés dans « ce qui part ».
- Schémas : le bouton « Réorganiser » reconnaît la topologie de la page à ses câbles (bus, anneau, étoile, étoile
  étendue, ligne, point à point, maillage partiel ou complet, arbre, hybride), le dit, et range la page dans la
  disposition qui lui va, en un geste que Ctrl+Z annule (rangée 51). Une autre disposition se demande dans le même menu :
  hiérarchie, étoile, anneau, ligne ou bus, maillage. Si l'assistant est activé, il peut recommander la topologie et dire
  pourquoi ; c'est toujours l'application qui place. En hiérarchie, le plan se lit comme un cœur de réseau : l'opérateur
  et le routeur en haut, le cœur au milieu, les switches d'accès dessous, les serveurs à gauche et le stockage à droite,
  jamais plus de six équipements de front. Sur un schéma dense, les câbles passent à angle et en peignes, les étiquettes
  en « Épuré » et les tailles suivent le rôle, sauf là où un réglage a déjà été fait à la main ; le tracé en peignes
  revient quand on repasse « à angle » après un autre tracé. Un équipement verrouillé, rangé dans une zone ou posé dans
  un cadre garde sa place, et le plan rangé s'écarte du cadre. Les machines virtuelles se posent près de leur hyperviseur
  s'il est seul ; sinon la revue conseille de les rattacher.
- Schémas : découper en pages (rangée 52F). Dans le menu « Réorganiser », « Découper en pages… » ouvre une proposition
  dans le volet : une page par rôle (cœur et accès, serveurs et stockage, virtualisation, postes et périphériques), à
  cocher et à renommer. « Créer » garde la page d'aujourd'hui telle quelle, renommée « Vue d'ensemble », et ajoute les
  autres à sa suite, leurs équipements rangés par « Réorganiser » avec leurs câbles ; un seul Ctrl+Z les retire. Un
  équipement charnière (un hyperviseur, le switch des postes) est dessiné sur les deux pages qu'il relie : c'est le
  même, modifié partout, avec une place et un tracé de câbles par page. Le retirer d'une page le laisse sur les autres.
  Un câble qui quitte la page finit en renvoi vers la page du rôle d'en face ; les câbles d'un même équipement vers une
  même page partagent désormais une pastille, qui les compte (« → Cœur et accès · 2 câbles »), le détail en infobulle. À partir de vingt
  équipements sur une page, la revue le propose dans « Lisibilité » ; rien ne se découpe tout seul. Un schéma dont un
  équipement est sur plusieurs pages s'écrit au format 4, qu'une version plus ancienne de kyfRev refuse d'ouvrir.
- Schémas : cartouche et légende (rangée 52E). Une image exportée (PNG, SVG) et une feuille imprimée peuvent porter un
  cartouche, posé sous le plan à droite : titre, vue, page et son rang, date du jour, numéro de révision. Deux cases,
  « Cartouche » et « Légende », dans « Exporter… » et dans une boîte « Imprimer le schéma » qui précède la fenêtre
  d'impression : le cartouche est coché pour l'impression, décoché pour une image ; la légende reste cochée. Ni l'un ni
  l'autre n'est un objet du plan, et rien ne recouvre un équipement.
- Schémas : « Établi par » est vide au départ, et aucun nom n'est écrit sans avoir été saisi. Le nom saisi est gardé
  pour les sorties suivantes, sur ce poste seulement.
- Schémas : chaque enregistrement compte une révision, écrite dans le schéma.
- Schémas : simuler une panne (rangée 52D). Un mode de la revue, ouvert par « Simuler une panne… », par le clic droit
  sur un équipement, ou par la carte d'un équipement critique qui tient par un seul voisin. Un clic sur un équipement
  ou un câble le met en panne, Maj+clic en ajoute un autre : il se barre, ses câbles passent en pointillés d'alerte, et
  tout ce qui n'a plus de chemin vers l'extérieur se grise, avec ce qu'il héberge. Sans extérieur sur la page, c'est le
  chemin vers le cœur qui compte. Le volet dit ce qui s'arrête, ce qui est coupé et les flux qui ne passent plus, et
  dresse la liste des points de défaillance uniques de la page, du plus grave au moins grave. Rien n'est écrit dans le
  schéma ; Échap quitte.
- Schémas : flux exposé (rangée 52B). Un flux de données venu d'Internet, d'un opérateur ou d'un service cloud vers
  l'intérieur est suivi le long des câbles : sans pare-feu sur le chemin et hors d'une zone DMZ, c'est un point
  critique, en tête de la revue et dans la couleur d'alerte. Un accès d'administration venu de l'extérieur (SSH, RDP,
  ou une relation « Administration ») l'est aussi, pare-feu ou non, tant qu'il ne passe pas par une passerelle VPN ou
  n'arrive pas sur un bastion. Sans flux dessiné, la règle ne dit rien.
- Schémas : pendant la revue, le chemin d'un flux exposé se trace en pointillés d'alerte et sa cible s'entoure. Sa
  pastille « ! » reste sur le plan revue fermée, et un clic ouvre sa carte. Ses remèdes (« Un pare-feu en tête », « Une
  DMZ derrière le pare-feu », « Passer par un bastion ») ouvrent la prévisualisation de « Sécuriser », réduite à ces
  ajouts.
- Schémas : vérification de niveau 3 (rangée 52C). Cinq règles fixes lisent les adresses IPv4 déjà saisies, sans rien
  demander : adresse en double (comparée nue, dans le même VLAN ou sans VLAN connu), câble dont les deux ports adressés
  ne sont pas dans le même sous-réseau, masque à part, passerelle hors du réseau ou que personne ne porte, adresse du
  réseau ou de diffusion donnée à une interface. Chacune propose sa correction : la première adresse libre (passerelles
  et adresses réservées écartées), le bout minoritaire aligné, le masque majoritaire, la passerelle du réseau.
- Schémas : pendant la revue, l'adresse en cause s'écrit en couleur d'alerte sous son équipement, et le câble entre deux
  sous-réseaux s'épaissit. Dans le plan IP, la ligne fautive prend la couleur d'alerte et dit pourquoi. Deux équipements
  qui partagent exprès une adresse (VRRP, HSRP, cluster) : « C'est une adresse virtuelle » le déclare et fait taire la
  règle.
- Schémas : dans la revue, chaque point porte sa correction (rangée 52A). Le bouton dit ce qu'il fait et le fait :
  « Passer en cuivre », « Aligner sur 1 Gbit/s », « Réactiver l'interface », « Les rattacher à ESXi 1 ». Un Ctrl+Z défait,
  et l'annonce du bas propose « Annuler ». Quand la valeur se choisit (deux vitesses, une adresse), « Modifier… » ouvre
  la proposition comme avant. La carte corrigée se replie en « Corrigé ». Ce qui ne se devine pas dit ce qu'il reste à
  écrire : « Saisir l'adresse MAC… ».
- Schémas : les câbles dont le support ne va pas sur leurs ports tiennent en une carte quand le remède est le même
  (« 14 liens : support fibre multimode à passer en cuivre »), corrigés d'un geste. Des machines virtuelles sans hôte
  déclaré, quand le schéma n'a qu'un hyperviseur, deviennent un point de la revue, avec de quoi les y rattacher.
- Schémas : la carte de la revue survolée, ou qui a le focus, entoure sur le plan les équipements et accentue les câbles
  dont elle parle ; un clic sur un numéro du plan ramène à sa carte. En fenêtre étroite, le plan suit la carte du
  tiroir. « Montrer » cadre dans ce que le volet ou le tiroir laisse voir du plan.
- Schémas : « Sécuriser ce schéma » se montre sur le plan lui-même, en prévisualisation (rangée 51C). Les ajouts
  paraissent en pointillés verts, numérotés comme leurs cartes ; les câbles rebranchés, en pointillés gris. Rien n'est
  écrit tant qu'on n'applique pas : « Appliquer sur le schéma » carte par carte (avec ce dont l'ajout a besoin), « Ignorer »,
  « Tout appliquer », « Annuler la prévisualisation » ; un Ctrl+Z retire ce qui vient d'être appliqué. « Dupliquer vers
  une variante… » garde la copie à côté. Chaque carte dit pourquoi : risque couvert, point de panne unique, VLAN et
  routage. Quand la place manque sous la sortie, ce qui est dessous descend d'un rang, zones et notes comprises.
- Schémas : les trois profils de sécurité s'appellent « Durcissement logique » (aucun matériel), « Standard (Périmètre &
  DMZ) » et « Haute Dispo (Critique / NIS 2) ». Le pare-feu commence au deuxième ; le bastion d'administration et le
  second lien WAN s'ajoutent à ce que l'application sait dessiner ; le second annuaire passe en Haute Dispo. Le pare-feu
  reprend tous les câbles de la sortie vers l'intérieur : aucun ne le contourne plus.
- Schémas : la pastille d'un port dit aussi le débit de son câble, « Gi0/1 · 10G » (rangée 51B). Sur un câble seul, là où le port
  s'écrit, le débit s'écrit avec lui : jamais l'un sans l'autre faute de place, et le nom du port se coupe avant le débit.
  Le badge d'un faisceau ne dit que ses ports ; « Débit des faisceaux », dans le menu Affichage, y ajoute le débit
  compté (« Po12 (G1/0/1–4) · 4×10G »), ou rien si les débits de ses câbles diffèrent. L'option est éteinte au départ.
  Un câble sans débit connu garde sa pastille d'avant. Les pastilles se posent à 22 % et à 78 % du câble, plus au milieu,
  où les mailles se croisent. En révision, la pastille d'un port caché reste le nom du port seul.
- Schémas : le répartiteur de charge est parmi les premiers équipements de la palette, et se trouve en cherchant
  « load balancer », « LB » ou « équilibreur ». « firewall », « router », « access point » trouvent aussi leur équipement.
- Schémas, fenêtre étroite : les trois boutons de criticité s'écrivent en entier, et le menu « Plus » a des titres de
  section (Vues, Câbles, Étiquettes, Édition, Fichier) ; la densité des étiquettes s'y règle aussi.
- La revue d'un schéma lit les usages, la criticité et les relations de services (rangée 50), par huit règles fixes,
  sans assistant : un seul serveur d'authentification, sans second ni paire ; le conseil d'authentifier l'accès (802.1X)
  sur un VLAN d'utilisateurs ou de voix ; une administration reçue hors du VLAN de gestion, ou partie d'un VLAN
  d'utilisateurs ou d'invités ; des accès d'administration sans aucun VLAN de gestion ; un flux plus rapide que le
  câble le plus lent de son chemin ; un flux entre deux réseaux que rien ne route, où « Montrer » cadre ses deux
  bouts ; une sauvegarde hébergée par la machine qu'elle sauvegarde ; un équipement critique tenu par un seul câble ou
  un seul voisin. Un usage seulement déduit du nom ne donne qu'un conseil. « Sécuriser… » s'ouvre depuis le point, et
  le niveau Standard propose un second serveur d'authentification. Le rangement par niveaux met côte à côte ce qu'un
  flux relie, quand les câbles n'y perdent rien.
- La revue d'un schéma corrige, range et sécurise (rangée 49). « Corriger » propose la valeur de chaque côté, l'ancienne
  barrée : débits différents aux deux bouts, VLAN différents ou absents d'un trunk, masque, passerelle, adresse en double,
  interface désactivée, support du câble ; rien n'est écrit avant « Appliquer », et « Tout corriger… » les applique d'un
  geste. Une adresse MAC en double ne se devine pas : « Corriger… » ouvre ses propriétés. Seuls les croisements qui
  gênent sont relevés, en un point : deux câbles sans rapport qui se coupent, un câble qui passe sur un équipement. Les
  croisements entre liens redondants (deux cœurs, des switches reliés aux deux) sont comptés à part et laissés : ils se
  lisent bien. Le point propose des places, en tirets sur le plan : échanger deux équipements de même rang, ou tout
  ranger par niveaux comme on dessine un réseau (l'extérieur en haut, puis la sortie, le pare-feu, les cœurs côte à
  côte, les switches, les serveurs, les postes), chaque niveau centré, à côté des zones et des équipements verrouillés,
  qui ne bougent pas. Si rien n'y gagne, il le dit et ne propose rien. « Sécuriser ce schéma… » propose trois
  niveaux (Essentiel, Standard, Renforcé) : pare-feu en tête, VLAN des invités et de gestion, DMZ, second lien, sonde ou
  prévention d'intrusion, pare-feu et cœurs doublés. L'assistant, s'il est là, choisit dans cette liste et explique ;
  sinon ce sont les règles de l'application, et rien ne part. « Créer une copie sécurisée » en fait un nouveau schéma,
  les ajouts marqués « prévus », sans adresse ; l'original reste tel quel.
- Revue d'un schéma réseau (rangée 47C) : dans l'éditeur de schémas en mode avancé, « Revue » ouvre un volet de points de
  vigilance numérotés comme sur le plan, en trois familles. La cohérence (adresses en double, masques, VLAN) et les câbles
  qui se croisent sont calculés par l'éditeur, sans assistant ; la sécurité se demande à l'assistant, à qui ne partent que
  les noms, les types, les adresses, les VLAN et les liens, après la fenêtre du premier envoi. « Montrer » amène l'élément
  au centre, « Corriger… » ouvre ses propriétés, « Ignorer » retire le point pour ce schéma. « Proposer une disposition »
  montre le plan rangé par niveaux avant de l'appliquer : seules les places changent. En fenêtre étroite, un tiroir montre
  un point à la fois.
- Assistant, sur un passage choisi (rangée 47B) : en Écrire, le clic droit du texte gagne une entrée « Assistant », et
  Ctrl+Espace ouvre les mêmes actions : reformuler, simplifier, développer, corriger l'orthographe, masquer l'essentiel,
  définir ce mot (pour un à trois mots) et une demande libre. Sans sélection, l'action vise le paragraphe du curseur.
  Seuls le passage et son paragraphe partent, jamais la fiche entière ; la première fois dans un coffre, la fenêtre
  d'avant l'envoi le montre. La réponse se pose dans une carte sous le texte, qui reste visible au-dessus :
  « Remplacer » écrit à la place (Ctrl+Z l'annule), « Insérer dessous » garde les deux, « Autre version » redemande,
  « Annuler » ou Échap ferme. Une définition va au lexique de la fiche. Pendant l'attente : « Arrêter ». Rien dans un
  bloc de code. Les deux éditeurs (mis en forme et Markdown) l'offrent.
- Assistant, découper et ranger (rangée 48B) : un troisième choix dans le volet. L'assistant lit la fiche, la liste de
  ses parties et les noms des dossiers du coffre (jamais les titres ni le texte des autres fiches ; la fenêtre du premier
  envoi le dit, avec leur nombre), et propose des fiches faites de parties entières, chacune avec un titre et un dossier.
  Une carte par fiche : le titre se retouche, le dossier se choisit dans la liste (un dossier à créer y est marqué
  « nouveau »), la case se décoche. Rien ne bouge sans « Découper » : les fiches créées gardent les étiquettes et
  l'étape, comme avec « Découper la fiche… » ; une partie qui porte un passage ou une définition reste. Un seul sujet :
  seulement un dossier conseillé et « Déplacer la fiche ». La fiche est enregistrée avant, et la page revient à la
  lecture de ce qui reste. Ses consignes se règlent dans les Paramètres (« Découper et ranger »).
- Schémas réseau, plan dense (rangée 44) : les câbles d'un même agrégat (Port-Channel) ne s'étiquettent plus qu'une fois.
  Un badge par bout, écrit en entier et posé hors des traits (« Po12 (G1/0/1–4) », « Po3 (G1/0/1–2,5) », jamais de « … »),
  et une seule pilule du mode contre le cercle (« Trunk · U 999 · T 100,101,102 »). Aucune étiquette ne couvre plus le nom
  ni l'adresse IP d'un équipement ; celle qui manque de place attend le survol de son câble. Dans l'éditeur, le câble
  survolé ou choisi ressort avec tout son faisceau et ses deux équipements, le reste s'estompe, et une barre au bas du plan
  dit son branchement (« Source D1 G1/0/1–4 · Po12 ↔ Destination D2 … Mode Trunk (natif 999 · tagués 100, 101, 102) ») ; un
  équipement survolé ou choisi fait ressortir tous ses câbles. « Étiquettes » (dans le menu de l'affichage, et dans la barre
  d'une fenêtre très large) règle la densité : Épuré (un badge court par agrégat ou trunk, « Po12 · Trunk »), Équilibré
  (par défaut : les interfaces aux bouts et la pilule du mode), Détaillé (en plus le nom et la note de chaque câble, et les
  étiquettes qui manquent de place). Le nom d'un câble ne s'écrit donc plus sur le plan qu'en « Détaillé », ou si le câble
  le demande dans son volet (« Libellés : Nom du lien ») ; le nom d'une relation reste montré. Le choix s'enregistre
  avec le schéma (`affichage.densite`) ; le format ne change pas autrement, et rien n'est recalculé au mouvement de la
  souris.
- Schémas réseau, câbles parallèles sans agrégat (rangée 45) : plusieurs câbles entre deux mêmes équipements, sans
  Port-Channel, n'ont plus qu'un badge par bout, posé hors des câbles et hors du nom de l'équipement. Des ports qui se
  suivent dans l'ordre s'écrivent en plage (« 1/1–4 », « G1/0/1–4 ») ; croisés ou non consécutifs, ils s'écrivent en pile
  dans une seule pastille, une ligne par câble, dans l'ordre où l'on voit les câbles (de haut en bas, ou de gauche à droite
  pour un faisceau vertical). Deux suites en sens inverse : celle qui descend s'écrit en pile, pour que le croisement se
  voie. Au milieu, une seule pilule si tous les câbles ont la même configuration ; sinon une pilule par configuration,
  avec ses ports devant (« 1/1,4 : Access · U 10 », « 1/2 ↔ 1/3 : Trunk · U 999 · T 100,101 »), empilées dans l'ordre des
  câbles. Pas de cercle ni de nom « Po » : c'est ce qui les distingue d'un agrégat. Dans l'éditeur, le brin survolé ou
  choisi ressort seul, ses deux ports et sa configuration écrits sur lui, et la barre du bas dit son branchement de bout
  en bout ; les étiquettes du faisceau s'estompent. Un câble qui a son propre réglage « Libellés », ou dont un port a été
  déplacé à la main, garde ses étiquettes à lui. En révision, un port ou un VLAN caché reste un champ par câble. L'export
  draw.io écrit la pile sur plusieurs lignes. Là où les ports ne sont pas montrés (mode simplifié, ports masqués par le
  schéma), rien ne change : chaque câble garde sa pilule, sans nom de port devant. Rien ne change dans le fichier du
  schéma : tout se calcule au dessin.
- Révision : l'indice quand on hésite (39C avec les paliers de la 39B). Sur un trou, « Hésitant » (ou 2) laisse la bulle
  ouverte et y montre environ 30 % des lettres de chaque mot, tirées au hasard, à leur place, avec un champ pour tenter sa
  réponse. « Plus d'indice » (ou ↓) passe à 50 % puis 70 % sans changer les lettres déjà montrées ; au dernier palier,
  « Voir » affiche le trou. Entrée compare comme « L'écrire » (« Identique, avec l'indice », « noté : hésitant »), Échap
  affiche. Toujours noté « hésitant ». Le même trou garde le même indice dans la journée ; une zone d'image n'en a pas.
- Exercices dans Écrire (38A) : Insertion › Exercice (groupe Révision) propose les quatre types, chacun avec ce qu'il
  demande, et en insère un au curseur sans réglage écrit. Dans la feuille, l'exercice paraît en carte, comme en lecture (son
  type, ses réglages en clair, un exemple d'énoncé, les champs grisés) ; il ne se tape pas, un clic le choisit. Choisi,
  l'onglet contextuel « Exercice » règle son type (changer de type garde ce qui sert encore) et ses réglages (masques et
  adresses ; réseau, besoins et adresses pour VLSM ; bits ou chiffres et questions pour binaire et hexadécimal), « Un autre
  exemple » redessine l'énoncé de la carte, et « Supprimer » le retire. Un réglage remis à sa valeur conseillée s'efface du
  bloc, qui garde la forme qu'on écrivait à la main ; Ctrl+Z défait chaque changement. Au clavier, Entrée ouvre les réglages,
  Suppr retire l'exercice, Échap revient au texte ; le clic droit propose Régler l'exercice…, Un autre exemple, Copier et
  Supprimer l'exercice. À l'étroit, la barre courte devient la barre « Exercice » (Régler, Autre exemple), et « Régler »
  ouvre un tiroir par le bas.
- Rappel du jour (32E) : kyfRev installé, c'est une vraie notification de Windows, avec « Commencer » (la séance des
  révisions du jour) et « Voir Aujourd'hui » ; un clic sur son texte ouvre Aujourd'hui. Coffre verrouillé, elle dit
  seulement que des révisions attendent, avec « Ouvrir kyfRev ». Sans le raccourci du menu Démarrer, notifications de
  kyfRev coupées dans Windows, ou en version portable, le rappel reste la bulle de l'icône.
- Raccourcis de la 0.x : Ctrl+Maj+O ouvre ou ferme le plan de la fiche (et se change dans Paramètres › Raccourcis) ;
  Ctrl+Maj+/ ouvre l'aide, comme F1, même dans un champ (« ? » se tapait mal sur un clavier français) ; en écriture, Ctrl+Tab et Ctrl+Maj+Tab passent à l'onglet suivant
  ou précédent du ruban, le curseur restant dans le texte.
- L'entrée « Santé du coffre » du menu porte, comme dans la 0.x, le nombre de points qui attendent une décision.
- Animations (rangées 19 et 20, chacune dans sa famille de Paramètres › Apparence) : l'élément suivant de la séance arrive
  en fondu, le bilan de fin monte en fondu ; l'aperçu du Carnet et d'Aujourd'hui change en fondu ; une ligne retirée
  d'Aujourd'hui ou des Archives s'efface et la liste se referme ; les sous-dossiers d'un dossier du Carnet, et les lignes
  d'un groupe d'Aujourd'hui qui tient à l'écran, arrivent en cascade à l'ouverture et s'effacent à la fermeture ; la
  recherche Ctrl+K paraît en fondu et garde sa hauteur pendant la frappe ; les barres du texte à trous, de l'écoute et de
  la révision guidée glissent depuis le haut ; l'historique de l'aperçu, les filtres, les étiquettes et « Nouvelle
  définition » se déplient ; la carte d'un mot défini, d'un lien et d'un équipement, et les fiches proposées après « [[ »,
  grandissent comme les menus ; l'état « Enregistré » change en fondu ; le titre d'une section des Paramètres entre avec
  son contenu ; les onglets Tableau et Image paraissent en fondu ; le menu montré au survol en mode concentration paraît en
  fondu ; « Ouverture de la fiche… » s'efface sous le texte, qui paraît en fondu ; les pastilles du Carnet, le survol des
  Archives et de la Charge, le bouton « Filtres » et le contour des champs changent de couleur en fondu.
- Schémas réseau, bibliothèque d'icônes pour draw.io (planche 45E) : dans la fenêtre d'export, sous « draw.io »,
  « Exporter la bibliothèque d'icônes (.xml)… » écrit « Icônes kyfRev.xml » dans le dossier choisi, sans rien écraser, et la
  fenêtre reste ouverte pour l'export du schéma. Le fichier est une bibliothèque de draw.io (« Fichier → Ouvrir une
  bibliothèque depuis ») : les 52 types du catalogue, dans l'ordre de la palette, chacun avec l'image, le style et la
  taille (56 × 56, proportions gardées) de l'export .drawio, sous son nom. Une icône glissée dans draw.io garde son
  type : importée dans kyfRev, elle est reconnue. Le fichier .drawio d'un schéma ne change pas.
- Formules : ce que le dessin natif (WpfMath) ne connaît pas (`\boxed`, `\xrightarrow`…) est composé par KaTeX,
  celui de l'éditeur, dans la page cachée qui dessine déjà les schémas, puis montré en image à la taille et dans la couleur
  du texte. Il se redessine au changement de thème, l'impression l'attend et le dessine en thème clair, le partage et
  l'aperçu de « Insérer une formule » s'en servent aussi. Une formule fausse reste en source TeX, avec son avis. C'est le
  repli prévu au §2.6 du plan : la parité avec la 0.8.0 n'a plus de fonction partielle.
- Coffre synchronisé : ce qu'un autre poste écrit se relit aussitôt. Le dossier du coffre ouvert est regardé ; une fiche
  ouverte en lecture se met à jour, une fiche en écriture sans changement ici reprend le texte du disque (un avis le dit),
  et avec des changements ici, c'est le conflit habituel. Le suivi relu ne perd aucune révision faite ici : une copie plus
  ancienne ramenée par la synchronisation laisse celui de ce poste, qui y est réécrit.
- Santé du coffre, dans un coffre chiffré : « Fichiers revenus à une version plus ancienne ». L'index retient l'empreinte
  de la dernière version de chaque objet ; une copie d'avant remise à sa place est nommée au lieu de passer en silence, et
  « Garder cette version » la garde à la demande. Un index sans empreinte (écrit par une version d'avant) se lit comme
  avant.
- Sûr ou hésitant, avant de voir (32D), toujours demandé, sans réglage : avant chaque passage, définition ou partie masquée, « Sûr » (1) ou « Hésitant » (2) affiche la réponse,
  sans un clic de plus ; Entrée l'affiche sans rien dire. Dans une fiche à trous, la bulle d'un trou demande « Sûr »,
  « Hésitant » ou « L'écrire » (l'ancienne bulle « Vous le savez ? Oui, je l'écris / Non, montrer » n'existe plus), et 1
  et 2 affichent le trou suivant. La révision garde ce qui a été dit (hésitant dès qu'un
  trou l'a été) ; le calendrier n'en dépend pas, même après un « sûr mais oublié ». À la révision suivante, une ligne dit
  « La dernière fois (J7, le 21 nov.), vous étiez sûr, et vous l'aviez oublié. », une seule fois. Dans Statistiques, à côté de « Ce qui reste à chaque étape » et sur
  la même période, « Sûr ou hésitant, avant de voir » : la part retrouvée et le nombre de révisions, avec le même seuil de
  20, une phrase (« Quand vous êtes sûr, vous retrouvez 9 fois sur 10. ») et les éléments « sûr, mais oublié » sous
  « Voir ». La révision ne garde « confiance » que si elle a été dite : un suivi sans elle reste identique à l'octet.
- Des exercices qui changent à chaque fois (33D). Un bloc ` ```exercice type=sous-reseau ` (ou `vlsm`, `binaire`,
  `hexadecimal`), avec des réglages simples (`masques: /24 à /30`, `adresses: privées`, `reseau: /24`, `besoins: 3`,
  `bits: 8`, `chiffres: 2`, `questions: 3`), tire un nouvel énoncé à chaque révision, le même toute la journée (la
  graine est le jour et le bloc). En lecture et dans l'aperçu d'Écrire, il montre un exemple d'énoncé et « Essayer » ; en
  révision, un champ par réponse, « Corriger » (Entrée), juste ou « attendu : 62 » écrit en toutes lettres, puis la
  correction pas à pas, qui dit d'où vient l'erreur (« Votre 64 compte aussi le réseau et la diffusion. »), et « Un autre
  énoncé », qui ne compte pas. La bande résume « 3 sur 4 justes à l'exercice » ; Valider et « J'avais oublié » décident
  seuls. Tout se calcule sur l'ordinateur, rien ne s'écrit dans la fiche, et l'éditeur visuel garde le bloc tel quel.
- Refaire un schéma de mémoire (34C). « Refaire ce schéma de mémoire… », dans le Détail d'un schéma (Plus) et au clic droit
  d'un schéma dans une fiche, ouvre une copie de la page jamais enregistrée : les équipements à leur place sans câbles, VLAN
  ni adresses (ce qui est coché), ou le plateau seul, où les équipements se posent et se reconnaissent par leur nom. On la
  remplit avec l'éditeur habituel ; « Comparer » montre le modèle, ce qui manque en tirets orangés, ce qui est faux en
  orangé, chaque écart numéroté sur le plan et dans la liste (équipements, câbles, agrégats, ports en mode avancé, VLAN,
  adresses et masques), « 14 justes sur 19 » ; « Le modèle » et « Le mien » montrent l'un ou l'autre. Depuis une fiche en
  révision, « J'avais oublié » est proposé à partir de trois écarts, sinon « Valider quand même » (« Valider » sans écart),
  et l'issue s'écrit dans la révision de la fiche au retour ; ailleurs, rien ne s'écrit. À l'étroit, la liste monte en
  tiroir sous le plan et « Abandonner » passe sous « ⋯ ».
- Une fiche peut demander la reconstruction : la ligne `reviser: de-memoire` du bloc `reseau` (case « Refaire de mémoire »
  de l'onglet Schéma du ruban). En révision, le schéma ne se montre pas d'emblée : un bandeau propose « Reconstruire de
  mémoire » ou « Voir le schéma ». Sans la ligne, rien ne change.
- Aujourd'hui sur le téléphone (35D). Paramètres › Révisions, « Aujourd'hui, aussi en fichier » (coupé au départ) : kyfRev
  écrit `Aujourd'hui.md` à la racine du coffre, à l'ouverture et chaque matin à 7 h tant qu'il tourne : les fiches et les
  passages à réviser, une case par élément, les définitions dans un bloc replié. Le fichier est une simple note, hors
  révision ; une synchronisation le porte au téléphone, où n'importe quelle application Markdown l'ouvre. À l'ouverture
  suivante, les cases cochées (`[x]`, ou `[-]` pour « J'avais oublié ») font poser la question sur Aujourd'hui :
  « 4 révisions faites ailleurs le 28/11 : les enregistrer ? ». Rien n'est enregistré sans réponse, et le fichier n'est pas
  réécrit tant que la question attend ; les révisions se valident au jour du fichier, puis il est réécrit pour aujourd'hui.
  Les copies de conflit d'une synchronisation sont relues aussi, sans perte, et jamais effacées. Un coffre chiffré refuse
  l'option : le fichier serait en clair, et le réglage le dit.
- Fusionner deux copies de conflit (37A). Quand un outil de synchronisation a gardé deux versions d'une fiche, Santé du
  coffre propose « Comparer et fusionner… » : les deux versions côte à côte, partie par partie (les titres de la fiche),
  les parties identiques gardées sans rien demander, les mots qui changent surlignés (barrés ici, soulignés dans la copie).
  Pour chaque différence : « Garder ceci » (Alt+1), « Garder cela » (Alt+2), « Les deux » (Alt+3, dans l'ordre choisi) ou
  « Écrire à la main… » ; F8 passe à la suivante, « Résultat » montre la fiche telle qu'elle sera écrite. « Fusionner »
  reste bloqué tant qu'une différence n'est pas réglée. La fiche garde son identifiant et son suivi ; la copie et la fiche
  d'avant vont dans la corbeille, et « Défaire la fusion » les remet. Le lecteur d'écran lit la partie, puis les deux
  versions. À 470 px, les parties dans une liste déroulante et les deux versions l'une sous l'autre (37D).
- Le suivi d'une fiche en conflit se fusionne seul, à l'ouverture du coffre et à « Analyser à nouveau » : chaque révision
  des deux postes gardée une fois, l'étape attendue recalculée. « Pour information » le dit (les révisions d'ici, celles de
  l'autre poste, la prochaine étape), avec « Défaire ». Quand les deux histoires ne s'accordent pas, rien n'est fusionné.
- D'un schéma ou d'une citation en conflit : « Garder l'original » ou « Garder la copie ».
- Paramètres › Données : les conflits réglés sont dans la corbeille, et « Restaurer » les défait. Rien ne s'efface : ce
  qui est mis de côté va dans `.suivi/corbeille/conflits/`.

### Modifié
- Contribuer : le dépôt est ouvert à tous. Chacun commite sous sa propre identité, et [CONTRIBUTING.md](https://github.com/KyllianFF/kyfRev/blob/main/CONTRIBUTING.md)
  dit comment faire, du signalement d'un défaut à la fusion. Des modèles guident les issues et les demandes de fusion.
- Mises à jour et catalogue d'extensions : le dépôt de kyfRev change d'adresse (`KyllianFF/kyfRev`), et kyfRev les cherche
  désormais là. Une version plus ancienne ne les trouve plus : installez celle-ci par-dessus, à la main, une seule fois.
- Thème : le sombre que kyfRev prend de lui-même est « Ardoise », et non plus « Sombre ». « Comme Windows » le prend quand
  Windows est en sombre. Depuis le clair, le bouton de thème de la barre de titre y mène aussi ; si vous aviez choisi
  « Sombre », il y revient, tant que kyfRev est ouvert. « Sombre » reste dans Paramètres › Apparence et dans la palette de
  commandes. Un thème déjà choisi à la main ne change pas, le contraste élevé non plus.
- Thème « Ardoise » : le rouge d'erreur, et le bleu quand il sert de texte (tuile « Aujourd'hui », boutons discrets), sont
  plus clairs et se lisent mieux, au survol aussi. Le tableau « Encre » prend des tons neutres au lieu de l'ivoire et du
  brun. Dans le code, les nombres passent au turquoise et ne se confondent plus avec les mots-clés. « Clair », « Sombre »
  et le contraste élevé gardent leurs couleurs.
- Schémas, « Simuler une panne » : le bandeau de la simulation passe sous l'en-tête du plan, qui le recouvrait en
  partie.
- Schémas, zones : le nom d'une zone est un badge posé sur sa bordure, et son fond est plus léger ; rien ne passe
  plus sur le nom.
- Schémas, notes : une note est un encart, avec une barre de couleur et un titre selon son genre (Info, Attention,
  Routage, au choix dans le tiroir). Les notes déjà posées deviennent des « Info », sans rien réécrire. Un clic sur
  la barre replie la note en pastille ; son texte revient au survol et au clavier, un clic la rouvre.
- Schémas : un double-clic sur un équipement, ou F2 quand il est choisi, ouvre son nom à sa place sur le plan. Entrée
  valide, Échap annule, Tab passe au suivant ; un nom vide est refusé.
- Schémas, « Réorganiser » : les équipements glissent jusqu'à leur place au lieu d'y sauter, comme pour « Espacer ».
  Rien ne glisse quand Windows demande des animations réduites.
- Schémas, câbles « à angle » : leurs coins sont arrondis, et un câble horizontal qui en croise un vertical passe
  par-dessus en un petit pont. Rien n'est déplacé : mêmes tracés, mêmes étiquettes. Les câbles droits et courbes ne
  changent pas. L'image, le SVG et le PDF exportés portent les mêmes coins et les mêmes ponts.
- Schémas, accueil : les vignettes sont en 16:9 (leur hauteur suit la largeur de la carte) et ne montrent plus ni
  adresses ni ports, illisibles à cette taille ; les noms restent. La carte n'a plus de bordure. Au survol et au
  clavier, une bande au bas de la vignette donne les compteurs, « Modifier » et « ⋯ » ; la date est à côté du nom.
  En fenêtre étroite ou sans survol possible, les compteurs restent écrits sous le nom.
- Schémas, Revue : un seul bouton plein dans le tiroir (« Demander à l'assistant », puis « Appliquer »). La
  correction d'un point garde son texte et sa place, en bouton à bordure fine.
- Schémas, le cadre de l'éditeur (planches 54B à 54D) : le plan prend toute la fenêtre. L'en-tête flotte en deux îlots (à
  gauche le retour, le titre, l'enregistrement, Annuler, Rétablir et la page ; à droite la vue, « Revue », « Présenter »,
  « Exporter… » et « ⋯ »), et une seule barre en bas réunit les outils, « Réorganiser ▾ » (avec Espacer et Resserrer), le
  zoom et « Affichage ▾ » (avec la grille) : la pilule du plan et la barre d'outils du haut n'en font plus qu'une. Le
  plateau permanent du bas est retiré, dans les deux modes : « Ajouter » et « / » le remplacent. La bande des pages
  s'ouvre depuis le nom de la page, dans l'en-tête. Le mode (Simplifié, Avancé), « Importer… », « Imprimer… », le plan
  IP et les propriétés du schéma sont sous « ⋯ ». L'exercice de dépannage et la comparaison « de mémoire » gardent
  leurs barres.
- Schémas, le tiroir (planche 54D) : le volet de droite ne prend plus de place à côté du plan. Il s'ouvre par-dessus,
  dès qu'un équipement ou un câble est choisi, et pour la revue, le découpage et la panne simulée. Échap ou la croix le
  referme sans lâcher la sélection. Sans rien de choisi, il n'est plus là : les propriétés du schéma se demandent sous
  « ⋯ ».
- Schémas : pendant qu'un schéma se modifie, le menu de l'application se replie de lui-même et revient à la fermeture.
  Son bouton le rouvre ; le mode concentration, retenu dans les réglages, n'est pas touché. En fenêtre étroite, la barre
  d'onglets reste.
- Schémas, image de fond (planche 53E) : elle se pose à 85 % si elle est claire, à 50 % si elle est foncée, mesuré à
  l'import (ce qui est transparent compte comme clair). Verrouillée, elle n'a plus de poignées et ne bouge plus aux
  flèches, même choisie : il faut la déverrouiller. Les images déjà posées gardent leur opacité.
- Schémas, barres du mode avancé (planche 53C), une étape avant le cadre flottant décrit plus haut. En haut, cinq outils, chacun avec sa lettre : « Sélection » (V),
  « Connecter ▾ » (C), « Relation ▾ » (R), « Zone ▾ » (Z, zones puis formes) et « Texte et média ▾ » (T : texte, note,
  flèche, image). « Connecter des interfaces… » est en tête du menu « Connecter ». C et R gardent leur sens d'avant
  quand un équipement ou une étiquette est choisi. En bas, une seule pilule au centre du plan : chercher, main, zoom,
  « Ajuster », « Espacer », « Resserrer », « Réorganiser ▾ » (qui quitte l'en-tête), « Affichage ▾ » et la grille.
  « Affichage ▾ » devient le seul endroit de la densité des étiquettes, du style des câbles et de la mini-carte, qui se
  pose au-dessus de la pilule. Le compte des équipements et des liens passe dans l'infobulle de « Diagnostic ». En
  fenêtre moyenne la pilule ne garde que ses icônes ; en fenêtre étroite, le zoom, « Ajuster » et « ⋯ » pour le reste.
  Le mode simplifié ne change pas.
- Schémas, équipement choisi ou survolé (planche 53G, variante G1) : plus de cadre ni de pavé gris. Un liseré net de la
  couleur d'accent suit le contour de l'icône, la même forme pleine est décalée en bas à droite, et l'icône monte (4 px
  choisie, 2 px survolée, en 120 ms ; d'un coup en animations réduites). La marque change donc avec chaque équipement,
  ceux du magasin comme les images à fond transparent. Le nom de l'équipement choisi passe en couleur d'accent. Au
  clavier, un anneau en pointillés dit où l'on est ; en contraste élevé de Windows, le cadre revient. L'export et
  l'impression ne changent pas.
- Exercices, partage, papier et statistiques (rangée 43, planches E à H). Dans un exercice, une seule ligne d'action sous
  les champs : « Corriger » avant ; après, « Recommencer » prend sa place (les champs se vident, l'énoncé reste), avec
  « Un autre énoncé » à côté et le score à droite. La correction se déplie sous cette ligne (220 ms), sur un fond doux, et
  chaque champ reçoit une pastille : « juste » en vert pâle, « attendu : … » en ambre pâle. Dans « Partager », « Copier
  la fiche » est en tête avec son propre bouton : un clic copie, la fenêtre se ferme et une pastille le dit ; les cinq
  fichiers sont des cartes, sur deux colonnes (une à l'étroit). Le papier d'une fiche (sans fin, A4, A5, A6, portrait ou
  paysage) se change sans passer par Écrire : sous « ⋯ » quand l'en-tête est étroit, dans la ligne d'état sous la fiche
  en Lire, et depuis le volet du pourcentage en Réviser. Ce choix vaut pour cette fiche et s'écrit dans son fichier ; les
  marges et « À toutes les fiches » restent dans Écrire. Avant la première révision, les Statistiques montrent une phrase,
  un bouton (« Voir les révisions du jour », ou « Ouvrir le carnet » s'il n'y a rien à réviser) et trois repères de ce que
  la page montrera, au lieu de cartes à zéro.
- Réviser plus doux (rangée 43, planches A à D). Les trous sont des pilules aux coins arrondis, de la largeur du texte
  caché : vert pâle pour le gras, ambre pâle pour un passage surligné. Afficher un trou efface sa pilule en 120 ms, sans
  que le texte bouge ; « Tout afficher » les efface ensemble. Le prochain trou au clavier porte l'anneau de focus, et le
  trou survolé change de filet. La bulle « Avant de voir » a trois boutons de même largeur, chacun avec sa touche (1, 2,
  O) ; avec l'indice elle change de titre au lieu de s'allonger, les lettres sont dans de petites pilules, et « Plus
  d'indice » et « Voir » sont côte à côte. En Réviser et en séance, la ligne du bas (format du papier, « Ajuster à la
  largeur », papier, zoom) se replie : il reste le pourcentage au bout de la bande de révision, qui ouvre un petit volet
  avec le zoom, l'ajustement et le papier ; à l'étroit, ce volet s'ouvre depuis « ⋯ ». En séance, la fiche quittée part de
  28 px vers la gauche et la suivante arrive de 28 px depuis la droite ; la bande de révision ne bouge pas. Animations
  réduites ou coupées : tout se fait d'un coup.
- Lire, Réviser, Écrire : un seul geste (rangée 42). De Réviser à Écrire, la fiche ne s'arrête plus en Lire : le ruban
  descend, les barres de la révision partent et les trous s'effacent en même temps, dès le clic, et l'éditeur prend le
  relais. Entre la lecture et l'écriture, qui ne coupent pas leurs lignes au même endroit, le relais passe par la feuille :
  le texte qui part s'efface (90 ms), puis celui qui arrive paraît (130 ms), sans que les deux se voient l'un sur l'autre.
  En quittant Écrire, le ruban s'efface en remontant avec la fiche, au lieu de laisser une bande vide. Sur des clics
  rapprochés, le dernier mode demandé gagne : « Écrire » redemandé pendant que l'écriture se quittait garde l'éditeur, et
  aucune image de la bascule ne reste posée. D'Écrire à Réviser, le passage par Lire ne change pas. Animations réduites ou
  coupées : tout se fait d'un coup, comme avant.
- Fenêtre étroite (rangée 41C) : une fiche qui a une feuille (A4, A5, A6) la montre entière, à l'échelle qui tient dans la
  place, en Lire, en Réviser et en Écrire, au lieu de ranger son texte autrement (ses sauts de page changeaient) ou de se
  faire défiler de côté. À 470 points, une A4 est montrée vers 53 % ; l'étiquette du zoom le dit. Le zoom choisi n'est pas
  touché : la fenêtre élargie, on le retrouve. Choisi à la main dans une fenêtre trop étroite pour lui (« + », « − », le
  curseur, le retour à 100 %), il est tenu, et la feuille se fait défiler de côté, en lecture comme en écriture ;
  « Ajuster à la largeur » rend la main à l'ajustement. Une fiche « Sans fin » ne change pas.
- Sous 600 points de large, « Retour » n'est plus que sa flèche (son nom reste dans l'infobulle et pour le lecteur
  d'écran). Dans la bande de révision étroite, l'étape et son échéance tiennent sur une ligne avec les boutons
  (« J1 · 2 j de retard », « Valider J1 ») ; un appui sur l'étape déplie la frise J0 à J30 au-dessus, un autre la replie.
  Une fois validée, « Révisée » prend la place du bouton, sans rien déplacer. En séance, la bande étroite garde ses deux
  rangées : « Fiche suivante… » est plus large que « Valider J1 ».
- Ouvrir une fiche ne laisse plus la fenêtre vide (rangée 41). La page restait invisible un tiers de seconde, le temps de
  se mettre en page. Son cadre est maintenant à l'écran dès la première image, avec une feuille en attente (des traits
  gris, une ligne de texte en contraste élevé), et le texte paraît en fondu par-dessus dès qu'il est prêt. La fiche ne
  monte plus de quelques pixels en arrivant ; les autres pages gardent leur arrivée.
- Fiche : un volet trouvé ouvert en arrivant (Plan, Passages, Liens) est à sa place tout de suite, au lieu de glisser et
  de pousser le texte. Ouvert ou fermé à la main, il glisse comme avant.
- Fiche : le nombre de pages et le nombre de trous s'écrivent « … » tant que la fiche se construit, puis se posent une
  seule fois, au lieu de changer à chaque morceau arrivé (« Page 1 sur 6 », puis 10, puis 12).
- Aujourd'hui plus calme (rangée 40). Les pastilles « 2 en retard · 2 aujourd'hui · 1 rappel » sous le nombre sont
  retirées : les tuiles de la liste le disent déjà. Deux avertissements (coffre à vérifier, rappels en souffrance) tiennent
  en une ligne, « 2 points d'attention », qui se déplie sur place et se replie à chaque visite ; un seul reste écrit en
  entier. « Voir dans Santé du coffre » est suivi d'un chevron. Dès que la colonne de droite tient (880 pixels), un bouton
  en haut à droite la replie et la rouvre, la liste grandissant ou rétrécissant avec elle en 220 ms (d'un coup en
  animations réduites, ou les volets coupés) : repliée, ses rappels reviennent dans la liste, la liste prend sa place, et
  l'aperçu puis la seconde carte viennent 300 pixels plus tôt. Le choix est gardé sur cet ordinateur.
- Une copie de conflit d'une fiche n'en fait plus un « fichier en double » : la fiche s'ouvre toujours, et la copie attend
  d'être fusionnée. Une copie de conflit d'un suivi n'est plus dite en plus « illisible ». `kyfrev-coffre verifier` la
  signale comme « copie-de-conflit ».
- Schémas réseau, élargir le module (37C). « Image… » pose un plan d'étage ou une photo de baie (PNG, JPEG, SVG sans
  script), copiés dans `schemas/images/` du coffre : la première image d'une page en fond, à 50 %, sous tout et verrouillée
  (Alt+clic la choisit), les autres en objets qui se déplacent et se redimensionnent. Son volet règle sa place, son
  opacité, sa description pour le lecteur d'écran et « En sombre, inverser ses couleurs » ; « Remplacer… », « Ajuster à la
  page », « Retirer » (le fichier reste). « Forme ▾ » remplace « Zone » : rectangle, ellipse, nuage, cylindre (un texte,
  une couleur, un remplissage), puis les zones, la note et la flèche. Chaque équipement a sa taille : petit, normal ou grand
  (le nom garde la sienne ; volet ou Maj+F10 › Taille). « Câbles » : droits, à angle ou courbes ; un câble ou une relation a
  son tracé (du schéma, droit, à angle, courbe), et une courbe sa poignée de courbure (Alt+flèches au clavier). Les exports
  PNG, SVG et draw.io et l'impression gardent images, formes et courbes. Les nouvelles clés ne s'écrivent que si elles
  servent : un schéma qui ne s'en sert pas reste identique à l'octet, et il reste au format 2 qu'une version précédente lit.
- Schémas réseau, ouvrir un fichier Visio (.vsdx) (37B), sans Visio ni réseau : pages, formes réseau reconnues à leur nom
  universel ou français, conteneurs en zones, texte en noms, données des formes en adresses, noms d'hôtes et inventaire,
  connecteurs en câbles qui gardent leur tracé, images posées comme images. Le compte rendu « Avant de garder » fait
  choisir le type des formes inconnues (leur nom en propose un), « Les montrer sur le plan », et « Retenir ces choix pour
  les prochains imports Visio ». Un ancien .vsd reçoit la phrase qui dit de l'enregistrer en .vsdx. Pas d'export .vsdx.
- Schémas réseau : le compte rendu d'un import draw.io s'intitule « Avant de garder », comme celui des sorties de
  commandes, et un connecteur courbe de draw.io reste courbe au lieu d'être redressé en coudé.
- Schémas réseau, à 470 pixels (37D) : la barre garde Choisir, Câble, Forme et Image… ; Texte, Relation, la vue, les
  câbles, Propriétés et Diagnostic passent sous « Plus ».

### Corrigé
- Écrire : une modification pouvait rester hors du disque alors que kyfRev affichait « Enregistré », jusqu'à la frappe
  suivante ou la fermeture. Une demande d'enregistrement arrivée pendant la précédente n'est plus oubliée, et l'état reste
  « Modifié » tant que l'éditeur n'a pas rendu son texte. Le défaut datait de la première bêta.
- Extensions : répondre à une sélection demandée par une extension, à l'instant où son délai d'attente se renouvelait,
  pouvait l'arrêter avec « pas de réponse ».
- Schémas, câble en main : la consigne et son bouton « Reposer (Échap) » se voient en entier à toutes les tailles ; les
  barres du haut les recouvraient. De même pour les consignes des outils Câble et Relation, et pour le bandeau de
  « Simuler une panne » quand la barre des pages est ouverte ; la recherche (Ctrl+F) ne les cache plus non plus. Un équipement caché derrière la consigne du câble peut être
  visé et cliqué.
- Schémas, « Simuler une panne » : l'interrupteur « Trafic » du bandeau répond à la souris ; les clics le traversaient.
- Schémas, Revue : les câbles et équipements dont parle une carte ressortent sur le plan, dans tous les thèmes ; ils s'effaçaient.
- Schémas, quand la fenêtre rétrécit : si tout le dessin se voyait, le plan le recadre en entier, sans jamais le grossir,
  à côté du tiroir s'il est ouvert (ce que le tiroir cachait ne compte pas comme hors de vue). Rendue à sa taille, la fenêtre retrouve le zoom d'avant, si l'on n'a pas touché au plan entre-temps. Si l'on avait
  zoomé ou glissé vers une partie du dessin, le plan garde son milieu et son zoom. Avant, il gardait son coin
  haut-gauche, et le dessin filait hors de la vue, par exemple en restaurant la fenêtre après l'avoir agrandie. Une page
  qu'on retrouve suit la même règle si la fenêtre a changé de taille entre-temps ; sinon, elle revient comme on l'a
  laissée. Ouvrir le tiroir ou l'élargir (onglet Ports) ne recadre pas le dessin : comme avant, il ne glisse que si ce
  qui est choisi se retrouvait caché.
- Schémas, cadrage entier : à l'entrée et à la sortie de la présentation, le plan se cadre entier une fois la fenêtre à
  sa nouvelle taille ; ensuite, chaque page se cadre entière à sa première visite dans le nouveau mode. Le cadrage fait
  à l'ouverture tombe juste, même avant que le plan ait sa taille.
- Schémas, « Décrire » sur un schéma vide : le réseau se range comme le fait « Réorganiser ». Les câbles sont à angle
  en peignes, les étiquettes épurées et les tailles par rôle quand le plan est dense, mais seulement là où rien n'a été
  réglé à la main : des câbles courbes ou une densité d'étiquettes choisie restent tels quels. Sur un schéma déjà
  dessiné, son tracé et ses étiquettes ne changent pas.
- Schémas, « Réorganiser » et « Décrire » : dans une strate, ce qui est câblé derrière un équipement d'un rôle plus en
  amont passe une ligne en dessous de lui : le pare-feu sous la CPE ou la box, la distribution sous le cœur, les
  serveurs sous leur switch d'accès. Avant, toute la strate tenait sur une ligne, et le câble qui les relie la longeait.
  Des équipements du même rôle câblés entre eux restent sur une ligne : deux cœurs, une paire de pare-feu, des switches
  en chaîne, un modem et son routeur. Une paire déclarée en haute disponibilité aussi, câblée ou non. Les machines
  hébergées restent sous leur hôte. Sur les grands sites, moins de câbles passent sur un équipement, et « Réorganiser »
  prend moins d'une seconde là où il en prenait plusieurs.
- Schémas, « Sécuriser » : le bastion d'une paire de pare-feu se pose à côté de celui de la paire qui est du côté voulu.
  Avec la prévention en coupure (Haute Dispo), il partait en biais depuis le second, par-dessus son jumeau.
- Lancement avec Windows : ouvrir une copie portable sur un poste où kyfRev est installé coupait le lancement du kyfRev
  installé. Son réglage restait coché, mais il ne s'ouvrait plus avec la session tant qu'on ne l'avait pas relancé à la
  main. Une copie où « Lancer kyfRev à l'ouverture de session » est décoché ne touche plus au lancement d'une autre.
- Schémas, revue : un équipement redessiné sur plusieurs pages (même nom, même type : l'opérateur, par exemple) n'est
  plus signalé comme un doublon d'adresse ou de MAC de lui-même. Deux homonymes sur une même page, ou un autre
  équipement à la même adresse, le restent ; le point ne nomme plus qu'une fois l'équipement redessiné.
- Fiche en pages : quand il ne restait presque plus de place à la feuille (un volet ouvert dans une fenêtre minuscule),
  son ajustement à la largeur tournait sans fin et l'application se fermait. La feuille s'arrête à sa plus petite échelle.
- Fiche, de Lire à Réviser : le volet Plan n'est plus coupé en haut pendant que la bande du texte à trous paraît. Il
  glissait bien vers sa nouvelle place, mais le bord haut du corps de la page le rognait pendant tout le trajet : son
  titre et sa première ligne disparaissaient un instant, avec un vide à leur place. La découpe s'ouvre maintenant du
  même pas que le glissement : le Plan reste entier, la bande semble le pousser. Le retour vers Lire ne change pas.
- Schémas réseau, faisceau plus large que l'icône (planche 46A) : des câbles parallèles sont écartés de 16 px, et le côté de
  l'icône d'un switch n'en fait que 29. À partir de trois câbles, ceux du bord passaient à côté de l'icône, filaient
  jusqu'à la hauteur de son centre, et celui du bas barrait le nom de l'équipement. Les câbles se posent maintenant en
  éventail : ils gardent leurs 16 px sur tout le trajet, et se rapprochent sur les 20 à 30 derniers pixels pour arriver
  sur le côté de l'icône, à intervalles égaux, dans le même ordre. Chaque bout se règle à part (vers un serveur, étroit,
  l'éventail ne se forme que de son côté), pour les câbles droits, coudés et courbes, et pour les traits d'un agrégat. Un
  faisceau qui tient sur le côté ne change pas : deux câbles, ou quatre qui arrivent par le dessus d'un switch. Les
  badges, les pilules et le cercle d'un agrégat restent où ils étaient. L'image exportée dessine les mêmes tracés ; dans
  un export draw.io, chaque câble reste un seul connecteur, attaché aux deux équipements. Rien ne change dans le
  fichier du schéma.
- Changement de vue : la zone centrale ne reste plus vide pendant que la vue suivante se prépare (près d'une demi-seconde
  à la première ouverture du Carnet). La vue quittée reste affichée, immobile, et s'en va d'un coup dès que la suivante
  se voit nettement : ni image vide entre les deux (un éclair clair en thème clair), ni superposition. Des clics
  rapprochés dans le menu ne laissent plus de vue à demi transparente ou décalée. Dans le Carnet, l'aperçu de la fiche choisie se construit une
  fois la vue posée, pour que rien de lourd ne se mette en page pendant qu'elle monte.
- Désinstallation en supprimant les réglages : une écriture que kyfRev n'avait pas finie (fermé net pendant qu'il
  enregistrait ses préférences) laissait un fichier « .ecriture » dans le dossier des réglages ; il s'en va aussi.
- Désinstallation avec « Lancer kyfRev à l'ouverture de session » allumé : Windows gardait l'ordre de lancer un programme
  qui n'était plus là. Cet ordre s'en va aussi, que vous gardiez ou non vos réglages. Il reste s'il lance une autre copie
  de kyfRev (portable, par exemple) et, après une installation pour tous, dans les comptes autres que celui qui
  désinstalle.
- Fiche en pages : du texte disparaissait en bas et en haut des feuilles, sous l'écart entre deux feuilles, et ne revenait
  qu'en changeant la taille de la fenêtre ou le zoom. La mise en pages ne se stabilisait pas : elle se refaisait jusqu'à
  sa limite, puis ne suivait plus le texte. Quatre causes, toutes corrigées : l'espace posé sur le premier élément d'une
  liste ou le premier paragraphe d'une citation se fondait dans leur marge, et grandissait à chaque passe ; un bloc de
  code coupé entre deux feuilles gardait son retour à la ligne, donc une ligne vide de plus ; l'en-tête d'un tableau répété
  sur une autre feuille emportait l'espace ouvert au-dessus de l'original ; sur papier réglé, le haut d'une ligne se
  mesurait sur sa première lettre (du gras le décalait). Si elle ne se stabilise toujours pas, elle reprend d'elle-même
  une seconde plus tard.
- Toutes les bascules entre Lire, Réviser et Écrire se font en fondu enchaîné, sans saut ni texte en double. L'image de la
  fiche posée pendant la bascule n'est plus décalée vers la droite de la largeur du plan ; elle reste calée sur le texte
  quand il glisse. L'éditeur ne se montre plus un instant à un autre endroit de la fiche avant de sauter au bon : il
  attend d'avoir dessiné son texte à sa place. Vers Écrire, sa page reçoit l'image de la lecture qu'il remplace et l'efface
  en fondu sur son texte : ce qui diffère d'un mode à l'autre (un exercice, une coupure de page) ne saute plus d'un coup.
  Entre Réviser et Écrire, la fiche passe par Lire : les trous s'effacent sur place, puis l'éditeur vient (et l'inverse au
  retour, Ctrl+E compris) ; la fiche à trous ne se fond plus directement dans l'éditeur. La fiche se garde à l'endroit où
  l'on regarde, au tiers de l'écran, plutôt que sur le premier bloc en haut : ce qui diffère bouge loin de l'œil.
- Lire ↔ Réviser en haut de la fiche : la barre du texte à trous ne rapetisse plus d'un coup ni ne part en deux temps. Quand
  la révision s'arrête, l'image de ses barres monte en s'effaçant pendant que la fiche et le plan remontent, au même
  instant, sur la même durée et la même courbe ; la mise en page ne change qu'une fois. Le plan n'est plus coupé en haut
  après la bascule ; « Sûr mais oublié » paraît en glissant au lieu de surgir.
- Écrire : une seule barre de défilement, au bord droit. La racine de la page ne défile plus (un menu ou une bulle qui
  dépassait en bas la faisait déborder, et deux barres paraissaient côte à côte) ; seul le corps défile.
- Juste après une bascule, « Aller à la page » ou un titre du plan n'est plus ramené en arrière : un saut demandé rend la
  main tout de suite.
- Insertion d'exercice : le type d'exercice reçoit le focus même quand la fenêtre n'est pas au premier plan (il l'a en
  revenant).
- Bascule vers Écrire et retour : plus de fiche vide ni de rectangle sombre. L'image de la lecture ne comprend plus
  l'éditeur en attente, posé hors de l'écran ; au retour, l'éditeur ne se cache qu'une fois son image à l'écran ; à l'entrée,
  la lecture reste dessous jusqu'à ce que la fenêtre de l'éditeur soit posée et dessinée.
- Lire, Réviser, Écrire : la fiche reste au même endroit d'un mode à l'autre. Le paragraphe en haut de l'écran se
  retrouve en haut de l'écran, au même haut, dans l'éditeur comme au retour en lecture (même relue parce que le texte a
  changé, et même en haut de la fiche, où le texte glisse jusqu'à sa place au lieu de sauter) ; l'éditeur ne s'ouvre plus
  en haut de la fiche. Entre Lire et Réviser, le texte ne bouge plus quand la barre du texte à trous paraît ou s'en va :
  la lecture défile d'autant, et le plan glisse avec la barre. Plus d'image vide ni de ruban posé sur Réviser : la fiche
  telle qu'elle était reste à l'écran le temps que l'autre mode se mette en place (trous dessinés, éditeur ouvert, fiche
  relue), puis s'efface en fondu enchaîné ; animations réduites ou coupées, le passage est net. « Lire » et « Réviser »
  depuis Écrire attendent que tout soit enregistré, et la lecture paraît directement dans le mode choisi.
- Écrire : Ctrl+Z, Ctrl+Y et Ctrl+Maj+Z défont et refont la fiche même quand le clavier est resté sur un bouton du ruban
  (un réglage d'exercice, une couleur) ; ils n'arrivaient pas à l'éditeur. Un champ du ruban garde les siens.
- Réviser : 1 et 2 répondent à la bulle « Sûr, Hésitant, L'écrire » même quand elle n'a pas le clavier (une fenêtre
  flottante ne le reçoit pas toujours) : c'est le texte qui répond pour elle, comme O et Échap. Sur un clavier français, la
  touche 2 compte avec ou sans Maj (elle donne « é » sans Maj, et ce caractère ne s'écrit plus en plus) ; le caractère « 1 » ou
  « 2 » d'un clavier virtuel répond aussi, dans une fiche comme sur la carte d'un passage ou d'une définition.
- Paramètres : après « Révisions », la section ouverte ensuite restait couverte par la page des révisions, peinte à
  l'écran alors qu'elle n'y était plus. Sa confirmation « Réglages enregistrés » changeait de forme au milieu du départ de
  la page (pastille ou bande), ce que WPF ne redessine pas ; ce changement attend désormais la fin du départ.
- Coffre synchronisé : quand les deux postes ont révisé la même fiche chacun de leur côté et que la synchronisation remplace
  le fichier du suivi (sans copie de conflit), la relecture gardait le suivi d'ici, et la prochaine écriture d'ici effaçait
  les révisions de l'autre poste. Les deux suivis se réunissent désormais sans perte, comme une copie de conflit (chaque
  révision gardée une fois, l'étape attendue recalculée), à la relecture comme avant toute écriture, coffre chiffré compris ;
  la réunion s'écrit (rien en lecture seule), un avis la dit, et « Pour information » dans Santé du coffre de quoi la
  défaire. Si les deux histoires ne s'accordent pas, le suivi de l'autre poste est gardé en copie de conflit, que Santé du
  coffre montre, au lieu d'être écrasé.
- La jauge du téléchargement d'une mise à jour n'est plus prise pour une animation en boucle (le journal le signalait) :
  le téléchargement et la conversion d'un coffre disent où ils en sont au rythme de l'interface, et une jauge qui change
  encore pendant qu'elle avance repart de là où elle est.
- Mise à jour : une annonce signée plus ancienne que la dernière vue sur ce poste (une copie d'avant, rejouée pour cacher
  une mise à jour) est refusée, et la recherche dit pourquoi ; kyfRev continue comme avant. La dernière annonce prise est
  retenue dans `annonce-vue.json`, parmi les données du poste.
- Verrouillage : un coffre chiffré que ce qui s'écrit empêche de verrouiller (un conflit, un disque plein) ne reste plus
  ouvert en silence, même de lui-même : un avis le dit, et il se verrouille une fois le texte enregistré.
- Coffre chiffré : une réécriture dont l'index ne s'écrit pas garde le texte écrit (l'empreinte suit avec l'index suivant).

### Sécurité
- Éditeur des fiches et schémas réseau : la bibliothèque DOMPurify, qui nettoie les formules, les SmartArt et les aperçus
  de schémas avant de les afficher, passe en 3.5.1. Les deux failles corrigées (GHSA-hrxw-jjj6-2g2j et
  GHSA-qm7q-q8h9-jg8q) ne touchaient pas kyfRev : elles portent sur l'option `SAFE_FOR_TEMPLATES`, qu'il n'utilise pas.
  Mermaid garde sa propre copie (3.4.12) et n'utilise pas non plus cette option.

## [1.1.0-beta.6] - 2026-11-29

Préparée ce jour-là, jamais publiée, donc sans étiquette : ses changements arrivent avec la 1.1.0-beta.7.

### Ajouté
- Écrire, rogner une image à sa place (36A) : « Rogner » (onglet Image, clic droit) montre l'image entière là où elle est,
  ce qui est écarté sous un voile, avec huit poignées en L ; le texte ne bouge pas. Entrée ou un clic hors de l'image garde
  le cadre, Échap rend l'image d'avant, Ctrl+Z défait. Le ruban a son groupe « Rognage » (Garder, Annuler, proportions
  libre, carré, 4:3, 16:9 ou d'origine, Image entière), la barre courte sa barre « Rognage », la barre d'état rappelle
  Entrée et Échap. Au clavier, Tab va de poignée en poignée, les flèches déplacent de 1 % (Maj : 10 %), et le lecteur
  d'écran dit la poignée et sa place. Le cadre s'écrit dans le titre de l'image, comme avant ; le double-clic garde son
  sens.
- Pages comme dans un traitement de texte (36B) : un paragraphe, un bloc de code, une citation se coupent entre deux
  lignes, avec au moins deux lignes de chaque côté ; un titre reste avec ce qui le suit ; une liste se coupe entre deux
  puces ; une image, une formule, un schéma jamais. La même coupe dans l'éditeur, en lecture et à l'impression. La barre
  d'état d'Écrire et de Lire dit « Page 3 sur 7 » (« 3/7 » à l'étroit ; rien en « Sans fin » ni en révision), et un clic
  ouvre « Aller à la page ».
- Ouvrir un fichier Markdown d'ailleurs (35C). Un fichier `.md` donné à kyfRev (double clic, « Ouvrir avec », glissé sur son
  icône, même quand kyfRev tourne déjà) s'ouvre en lecture, sous un bandeau « Ce fichier n'est pas dans votre coffre. » avec
  son chemin. « Écrire » l'écrit à sa place, avec les protections du coffre (écriture atomique, conflit s'il a changé
  ailleurs) ; « Réviser », les passages et les définitions attendent qu'il soit au coffre. Ses images et ses liens ne sortent
  pas de son dossier, et seules des images en sortent. « Ajouter au coffre… » le copie (ou le déplace, sauf dans un coffre
  chiffré) dans le dossier choisi, avec ses images, en fiche ou en note, puis l'ouvre. Paramètres › Démarrage et barre
  d'état, « Ouvrir les fichiers .md avec kyfRev » (coupé au départ) ajoute kyfRev à « Ouvrir avec », pour vous seul ; la
  désinstallation le retire.
- Schémas réseau : un dossier technique en un clic (35A). Dans le Détail d'un schéma, « Exporter… », « Dossier
  technique… » : page de garde et sommaire, pages du schéma, plan d'adressage, VLAN, inventaire, ports par switch,
  configurations jointes datées, et, si on les coche, les fiches liées en annexe et le diagnostic ; l'ordre se glisse (ou
  Alt+flèches). L'aperçu A4 reste sur papier blanc, même en sombre. En PDF par la fenêtre « Imprimer », en page web d'un
  seul fichier ou en Markdown (un dossier, le texte et une image par page du schéma), sans rien écraser ni envoyer. Le PDF
  a son en-tête courant (le titre du dossier à gauche, la partie en cours à droite) et, en bas, la date et « page 3 sur
  14 » ; la page de garde n'en a pas, et le sommaire prend le numéro de la page de chaque partie.
- Schémas dans les fiches : masquer en révision (34A). Une ligne `reviser-cache: adresses, vlan, interfaces, noms` sous
  `schema:` dans le bloc ` ```reseau ` cache ces champs en révision : une barre de même largeur par genre, sur le vrai
  dessin. Clic ou Entrée dévoile, R tape la réponse (comparée comme une réponse tapée, posée sous le schéma ; fausse,
  « J'avais oublié » est proposé sans être imposé), Ctrl+Entrée dévoile tout ; « Liste » montre les champs sous le plan,
  au clavier et au lecteur d'écran ; dans une fenêtre étroite (moins de 600 px), elle monte du bas en tiroir, au-dessus de
  la barre de révision, le plan restant en vue (Échap la referme). Les champs sont des trous de la fiche. Sans la ligne, rien ne change. En écriture,
  l'onglet « Schéma » du ruban écrit la ligne avec quatre cases. Au clic droit sur un schéma dans une fiche : « Modifier le
  schéma », « S'entraîner au dépannage… » (34B) et « Copier l'image ».
- Schémas dans les fiches : les équipements reliés aux fiches (34D). En lecture, les noms d'équipements, noms d'hôtes et
  adresses des schémas du coffre se marquent d'un tiret vert (noms exacts seulement) ; leur carte (survol, ou Maj+F10)
  montre l'illustration de l'équipement, celle de l'éditeur, et dit le type, l'adresse, les VLAN et « Schéma › Page », et un clic ouvre le schéma sur l'équipement. Chaque schéma règle ce
  qu'il marque (« Plus », « Marquer dans les fiches… » : noms et adresses, VLAN non par défaut ; seul un choix différent du
  défaut s'écrit dans le schéma, clé `marquage`). L'onglet Général d'un équipement liste « Fiches qui en parlent ».
- Schémas réseau : s'entraîner au dépannage (34B). Dans le Détail d'un schéma, « Plus », « S'entraîner au dépannage… »
  ouvre une copie en mémoire, jamais enregistrée, avec une à trois fautes (deux par défaut) : on clique un câble ou un
  équipement, le volet montre sa configuration, et l'on désigne ce qui ne va pas. La correction reprend les phrases du
  diagnostic, trouvée ou manquée. Le diagnostic reconnaît désormais un VLAN absent d'un trunk, un masque faux et une
  passerelle hors du réseau, dans tous les schémas.
- Schémas réseau : importer des sorties de commandes Cisco IOS et IOS-XE (35B). « Importer… », « Des sorties de
  commandes » : CDP, LLDP, VLAN, trunks, interfaces et configuration, collés avec l'invite ; un compte rendu dit ce qui
  sera créé (un voisin inconnu est proposé, coché), complété et à regarder ; « Garder » l'applique, Ctrl+Z le défait. La
  configuration est jointe à l'équipement, datée, en texte ordinaire dans schemas/configs/, sans jamais remplacer les
  précédentes ; l'onglet Inventaire les ouvre, compare les deux dernières et joint un fichier texte.
- Schémas réseau : le plan glisse juste assez pour garder la sélection visible (36F) quand le volet s'ouvre, que la
  sélection change ou que la fenêtre change de taille ; sans zoom, jamais pendant un glissement, en 200 ms (tout de suite
  si les animations sont réduites).
- Révision : taper sa réponse avant de la voir (33A). Il suffit de taper : le trou suivant devient un champ, à sa place
  dans la ligne ; Entrée compare et affiche, Entrée seule affiche comme avant. La comparaison (identique, presque,
  différent) se pose sous le trou, avec des marques (en trop barré et encadré, ce qui manque souligné) et une phrase que
  le lecteur d'écran dit ; majuscules, accents, espaces, article en tête et point final ne comptent pas ; une phrase compte
  ses mots retrouvés. « Je l'avais quand même » compte un écart comme retrouvé, pour cette fois. La bande résume les
  réponses ; Valider et « J'avais oublié » décident seuls du calendrier. Aussi sur la carte d'une définition ou d'un
  passage, dans une case cachée et sous une image masquée.
- Révision : les commandes abrégées (33B). Un bloc ` ```commandes ` ou ` ```ios ` se révise ligne par ligne, l'invite en
  vue ; la commande tapée est comparée avec la table des abréviations du coffre (une simple note désignée par
  `<!-- kyfrev abreviations -->`), que « Créer la table (Cisco IOS) » crée à la demande, remplie.
- Révision : les listes dans l'ordre (33C). `<!-- kyfrev liste ordre -->` au-dessus d'une liste numérotée la fait réviser
  élément par élément, ceux d'avant en vue et en pâle, le titre disant où l'on en est ; seul ce qui précède le tiret est
  demandé.
- Écrire, « À réviser dans l'ordre » (33C) : dans le groupe Paragraphe de l'Accueil (sous « Plus » en ruban réduit), un
  bouton à cocher, actif dans une liste numérotée, pose ou retire la ligne `<!-- kyfrev liste ordre -->` au-dessus
  d'elle ; Ctrl+Z la défait. Le texte mis en forme ne montre plus cette ligne dans le texte : une petite flèche, à
  gauche du premier numéro, marque la liste, et le lecteur d'écran le dit. La liste garde son texte à l'octet, et une fiche
  qui n'a pas la ligne ne change pas. Le même bouton dans la vue Markdown.
- Statistiques, « Ce qui reste à chaque étape » (32A) : pour chaque étape et pour les rappels, la part validée et la part
  « J'avais oublié », pour tout le coffre, un dossier ou une étiquette, sur 4, 12 ou 52 semaines ; une phrase dit l'étape la
  plus fragile, et rien n'est chiffré sous 20 révisions. Un vrai tableau pour le lecteur d'écran (en-têtes de lignes et de
  colonnes). En dessous, tous les dossiers d'un coup ; très large, ils viennent à côté. Tout vient de l'historique du
  suivi : rien n'est écrit dans le coffre.
- Statistiques, « Qui résistent » (32B) : les éléments oubliés au moins 4 fois depuis leur création, ce qu'on en sait, et
  des pistes : découper la fiche (chaque partie devient une fiche qui garde l'étape), ajouter une question ou une image.
  Rien n'est suspendu ni changé seul ; « Ne plus la signaler » la retire de la liste. Une ligne discrète sur Aujourd'hui ;
  le seuil et cette ligne se règlent dans Paramètres › Révisions, retenus sur cet ordinateur. Un élément souvent oublié le
  même jour qu'un autre a aussi « Grouper avec « … »… », qui ouvre « Notions à ne pas confondre » avec les deux.
- Séance : réapprendre ce qu'on avait oublié (32C). Après « J'avais oublié », l'élément revient en fin de séance, de
  nouveau masqué : « Je l'ai retrouvé » (Ctrl+Entrée) ou « Encore à revoir ». La barre de séance (« 2 à revoir en fin de
  séance ») et la bande (« revient à J3, … · et une fois en fin de séance ») le disent ; le bilan dit ce qu'il en est
  advenu. Seul le premier essai compte pour le calendrier : le second passage n'y écrit rien. Deux retours par élément et
  dix éléments par séance au plus ; activé au départ, réglé dans Paramètres › Révisions, « En fin de séance », sur cet
  ordinateur. Hors séance, rien ne revient.
- Séance : les notions à ne pas confondre (33E). Un groupe (OSPF, EIGRP, RIP ; des fiches, des passages ou des
  définitions) se déclare au clic droit d'une fiche ou d'une définition, « Notions à ne pas confondre… ». En séance, quand
  l'une est due, les autres viennent à sa suite sans compter pour le calendrier, puis « Qu'est-ce qui les distingue ? » :
  on l'écrit si l'on veut, leurs définitions viennent côte à côte. Les groupes s'écrivent dans une simple note du coffre,
  « Notions à ne pas confondre », lisible et modifiable à la main ; une ligne qui ne mène plus à rien y reste.
- Rappel du jour (32E) : Paramètres › Démarrage et barre d'état. À l'heure choisie, une fois par jour au plus et seulement
  s'il y a quelque chose à réviser, la bulle de l'icône de kyfRev dit combien de révisions attendent, jamais un titre ;
  coffre chiffré verrouillé, seulement que des révisions attendent. Coupé au départ ; il faut que kyfRev tourne.
- Paramètres : sept réglages proposés en 8A (rangée 36C), chacun dans sa section, marqués « NOUVEAU » six semaines et
  trouvés par la recherche (qui dit aussi le groupe de chaque réglage). « Première vue » (Démarrage et barre d'état) :
  Aujourd'hui, le Carnet ou la dernière vue ouverte. « Ouvrir une fiche » (Lecture) : depuis le Carnet, Aujourd'hui ou
  la recherche, une fiche s'ouvre en Lire (comme avant), en Réviser si elle est due, en Écrire, ou comme la dernière fois,
  fiche par fiche. Feuilles : une carte « Écriture » (souligner les fautes ou non ; français, anglais, ou les deux : un mot
  juste dans l'une n'est pas souligné) et une carte « Impression » (recto verso, numéros de page, marges, et le papier
  d'une fiche sans fin), ce que la fenêtre Imprimer propose d'abord. Sauvegardes et exports : le dossier des sauvegardes,
  choisi sur cet ordinateur (hors du coffre ; les anciennes restent où elles sont), « Ouvrir le dossier », et la durée de
  garde (jours, semaines, mois), rangée dans le coffre : la raccourcir montre d'abord ce qui partirait, rien n'est retiré
  sans votre accord ; « Tout garder » coupe la rotation. À propos : « Réglages de cet ordinateur », exportés dans un fichier
  .json et importés sur un autre poste (rien du coffre n'y est) ; « Annuler » défait un import juste après.
- Définitions : un mot écrit dans aucune fiche n'est plus refusé (rangée 36D). kyfRev propose de l'écrire dans un
  lexique — la fiche « Lexique » du dossier filtré, créée au besoin en simple note (elle ne se révise pas, ses définitions
  oui), la section « Lexique » d'une fiche choisie, ou la fiche « Lexique » à la racine — puis d'y accrocher la
  définition. La ligne (« - **Terme** : explication ») se montre d'abord, à sa place dans l'ordre alphabétique ; rien
  n'est écrit avant « Écrire et définir ». « Ouvrir » mène ensuite au lexique.
- Mise en page rangée dans le coffre (rangée 36E) : celle d'une fiche s'écrit dans la fiche, en première ligne
  (`<!-- kyfrev page A5 paysage marges=1,27 -->`), celle de toutes les fiches dans `.suivi/coffre.json` ; tous les postes du
  coffre les suivent. Le papier et le zoom restent propres à chaque ordinateur. Au premier lancement, chaque poste verse
  dans le coffre et dans les fiches ce qu'il avait retenu, une seule fois ; une fiche qui porte déjà la sienne l'emporte,
  sans question. La ligne ne se montre ni en lecture ni dans l'écriture ; un coffre qui ne s'en sert pas garde ses fichiers
  à l'octet près.
- Paramètres › Menu : chaque vue du menu a sa case (maquette 8A). Décochée, elle quitte le menu de gauche et ses onglets
  en fenêtre étroite, mais s'ouvre toujours par la recherche (Ctrl+K) et par Ctrl+chiffre, après les vues montrées.
  Aujourd'hui reste toujours. Le choix est retenu sur cet ordinateur, avec l'ordre du menu ; « Menu d'origine » remet
  l'ordre et remontre tout.
- Aujourd'hui, carte « Premiers pas » : « Ouvrir un coffre d'exemple » (maquette 14C), le même que celui de l'accueil,
  dans son dossier à part. Votre coffre est seulement fermé, sans rien y changer ; il se rouvre par Paramètres › Coffre et
  chiffrement › « Ouvrir un autre coffre… ».
- Schémas réseau : réunir des schémas en un seul, nouveau, à plusieurs pages (31C). Un schéma d'une page y devient une
  page à son titre, un schéma à plusieurs pages garde les siennes ; leur ordre se glisse (Alt+flèches au clavier). Tous
  les identifiants sont refaits ; les VLAN se réunissent par numéro (un nom différent : le premier est gardé, et la
  fenêtre le dit), les modèles de matériel par référence ; sur demande, deux équipements de même nom et de même adresse
  n'en font qu'un, ses câbles vers l'autre page devenant des renvois. Les originaux ne sont pas modifiés et, par défaut,
  sont archivés (les fiches qui les insèrent les montrent toujours). Dans l'éditeur : « Plus », « Réunir avec d'autres
  schémas… ».
- Schémas réseau : des pages d'un schéma à l'autre (31D). « + » sous le plan propose « Nouvelle page » ou « Pages d'un
  autre schéma… » : ses pages se choisissent sur leurs vignettes, se copient ou se déplacent ; Ctrl+Z retire l'ajout en
  une fois. Au clic droit sur un onglet : « Copier vers un autre schéma… », « Déplacer vers un autre schéma… » (Ctrl+Z
  la rend), « Copier dans un nouveau schéma » et « Détacher en un nouveau schéma » (la page quitte celui-ci pour un schéma à
  part, à son nom ; Ctrl+Z la rend). Un câble entre une page qui part et une page qui reste ne suit
  pas, et le compte rendu le dit ; entre deux pages qui partent ensemble, il suit.
- Schémas réseau : la recherche dans tous les schémas du coffre (archivés compris, marqués) trouve un équipement (nom,
  nom d'hôte), une adresse IP (entière, son début ou un réseau) ou un VLAN (numéro, nom) ; les résultats sont groupés,
  six par groupe avec « N de plus », disent « Schéma › Page » et y mènent, au clic comme au clavier. Une même adresse
  portée par deux équipements est marquée « même adresse », avec un conseil qui ne bloque rien. Dans l'éditeur, Ctrl+F
  propose « Ce schéma » ou « Tous les schémas ».
- Schémas réseau : nouveau schéma depuis un modèle. Cinq modèles câblés port à port, adressés et en VLAN (Petit bureau,
  Étage type, Site distant, Lab TP, Datacenter), et « Mes modèles » : un schéma, ou une page (clic droit sur son onglet),
  s'enregistre comme modèle, avec un nom et une description. Les modèles sont rangés à part (`schemas/modeles/`), hors de
  la liste des schémas et des fiches ; un modèle se supprime au clic droit sur sa vignette, après une question, et son
  fichier est mis de côté, pas effacé. Dans l'éditeur, « + », « Pages depuis un modèle… » ajoute les pages d'un modèle au
  schéma ouvert (Ctrl+Z les retire). Un VLAN trouvé par la recherche ouvre son schéma sur sa page.
- Schémas réseau : un accueil plus calme. Chaque carte montre l'aperçu, le nom, une ligne (« 10 équipements · 4 pages ·
  modifié hier ») et de petites étiquettes ; « Cité dans 3 fiches » et « 1 point à vérifier » ne paraissent que s'il y a
  lieu. Un clic ouvre le détail ; « Modifier » et « ⋯ » paraissent au survol et au clavier, le reste est au clic droit :
  Renommer, Épingler, Étiqueter…, Dupliquer, Ajouter à un schéma…, Enregistrer comme modèle…, Copier l'image, Exporter…,
  Imprimer…, Archiver, Supprimer…. Les pages se voient en petits traits sur la vignette, qui les fait défiler au survol.
  Une barre d'outils cherche (aussi dans les équipements et les adresses), filtre par étiquette et par « À vérifier »,
  trie (modifiés récemment, nom, taille) et passe de la grille à la liste, un choix retenu. Les schémas épinglés sont
  en tête. « Nouveau schéma ▾ » : vide, depuis un modèle, depuis un fichier draw.io, ou en réunissant des schémas.
- Schémas réseau : plusieurs schémas se choisissent (une case au coin de la vignette, Ctrl+clic, Maj+clic pour une
  suite, Ctrl+A pour tout ce qui est affiché, Échap pour lâcher) et se traitent ensemble depuis une barre en bas :
  réunir, ajouter à un schéma, étiqueter, exporter (un fichier par schéma, dans le dossier choisi), archiver, supprimer
  (après une question). La liste montre les mêmes schémas en tableau (pages, équipements, étiquettes, diagnostic, fiches,
  date), trié d'un clic sur un en-tête.
- Schémas réseau : les étiquettes (Lycée, Client, TP…) se posent à la main, avec celles déjà en usage proposées en tapant ;
  un schéma s'épingle en tête de l'accueil, et se renomme d'un double clic sur son nom (ou F2), Entrée pour garder, Échap
  pour annuler. Étiquettes et épingle sont écrites dans le schéma lui-même ; un schéma qui n'en a pas ne change pas. Une
  version précédente de kyfRev les lit sans erreur, mais les perd si elle réécrit le schéma.
- Schémas réseau : à 470 pixels, deux cartes par ligne, « Importer » sous « ⋯ », les étiquettes les plus utiles en puces
  et le reste sous « Filtres » ; sur un très grand écran, jusqu'à six cartes par ligne.
- Schémas réseau : un schéma peut avoir plusieurs pages (Étage 1, Étage 2, Salle serveurs…), en onglets sous le plan,
  avec le nombre d'équipements de chacune ; « + » en ajoute une, le clic droit renomme, duplique, déplace ou supprime
  (après une question, Ctrl+Z la rend), glisser un onglet le déplace. Un câble entre deux pages se dessine sur chacune en
  renvoi (« → Étage 2 · SW-Étage2 · 1/48 ») : un clic mène à l'autre page, un glissement déplace la pastille, dont la
  place est gardée pour chaque bout (« Remettre à sa place » l'oublie). La boîte de connexion range les équipements par
  page, et un câble pris en main (« Brancher un câble » sur un équipement, outil Câble) reste en main quand on change de
  page : il se branche sur un équipement de l'autre page. draw.io : une page de kyfRev est une page draw.io, à l'export
  comme à l'import, renvois compris ; l'import ne laisse plus de page de côté. Les pages se parcourent aussi sans
  l'éditeur : dans le détail d'un schéma (onglets au-dessus de l'aperçu, flèches au clavier ; un renvoi cliqué y mène,
  et l'image exportée, partagée ou imprimée est celle de la page montrée) et dans une fiche, où un petit sélecteur,
  au-dessus de l'aperçu, choisit la page montrée et imprimée. Un schéma à plusieurs pages s'écrit au format 3, que les
  versions précédentes refusent au lieu de le relire en une seule page ; un schéma d'une page ne change pas.
- Un coffre ouvert sur un autre poste (dossier synchronisé) : à l'ouverture, kyfRev le dit et propose « Ouvrir », « Lecture
  seule » ou « Annuler », sans rien écrire avant la réponse. En lecture seule, rien ne s'écrit, et une bande propose
  « Passer en écriture ». Pendant qu'il est ouvert, un avis paraît si un autre poste l'ouvre à son tour. Chaque poste
  note sa présence dans `.suivi/postes/`, chaque minute.
- Schémas réseau : l'export propose « draw.io », à retoucher dans draw.io, ou dans Visio en passant par draw.io. Les
  équipements y gardent les icônes de kyfRev ou prennent les formes réseau de draw.io ; leurs données (nom, type,
  adresse, VLAN, modèle, site, salle) se lisent dans « Modifier les données », les câbles gardent leurs ports, et le
  fichier porte le modèle complet, pour revenir dans kyfRev sans rien perdre.
- Schémas réseau : « Importer… » lit aussi les fichiers draw.io (.drawio, .xml), compressés ou non, dans un nouveau
  schéma ou à la place du schéma ouvert. Un fichier sorti de kyfRev reprend ce qui a changé dans draw.io ; un autre
  est traduit (formes réseau en équipements, connecteurs en câbles avec leurs ports, conteneurs en zones). Un compte
  rendu dit ce qui est entré et ce qu'il faut regarder, avant de garder l'import ou de l'annuler. Un fichier Visio
  (.vsdx) passe par draw.io.
- Chiffrement : « Renouveler toutes les clés… », dans la carte Chiffrement, si un mot de passe ou une clé a pu être vu.
  Une nouvelle clé de données, le mot de passe actuel ou un nouveau, une nouvelle clé de récupération : tout le coffre
  est chiffré de nouveau à côté, relu et comparé, puis reprend sa place ; l'ancien devient « … (ancien, à supprimer) ».
  Une ancienne sauvegarde ou l'historique du dossier synchronisé ne donne plus la clé du coffre d'aujourd'hui.
- Chiffrement : avec Windows Hello configuré, « Ouvrir avec Windows Hello sur cet ordinateur » remplace « Se souvenir ».
  La clé retenue est scellée par Windows Hello : le coffre ne s'ouvre plus seul au démarrage, mais d'un geste (code PIN,
  visage ou empreinte), aussi après un verrouillage. Le mot de passe reste à un clic. Sans Windows Hello, rien ne change.
- Schémas réseau : plusieurs ports d'un coup. Choisis sur la façade (clic, Maj+clic, Ctrl+clic) ou dans le tableau,
  ils passent ensemble en accès sur un VLAN, en trunk, en PoE, ou sont désactivés.
- Schémas réseau : « Ajouter des ports » ajoute une plage (« 1/0/25 à 1/0/48 ») d'un coup, au nommage des autres ports.
- Schémas réseau : « Copier la configuration » d'un équipement, puis « Coller sur… » : chaque port de même nom reprend
  le mode, les VLAN, l'activation et le PoE, et le VLAN de gestion suit ; les noms, les adresses et les câbles ne
  changent pas. Pratique pour plusieurs switchs d'étage pareils.
- Schémas réseau : le clic droit sur un équipement du plan ouvre les actions de « ⋯ », dans le même ordre (Connecter…,
  Dupliquer, Copier, Verrouiller la place, Copier la configuration, Coller sur…, puis Retirer… à part). Il choisit
  d'abord l'équipement ; avec plusieurs équipements choisis, il garde ce qui agit sur eux tous (Dupliquer, Copier,
  « Coller la configuration de … », Retirer…). Au clavier : touche Menu ou Maj+F10. En mode simplifié : Dupliquer,
  Copier, Verrouiller la place et Retirer….
- Schémas réseau : « Coller sur… » dit avant, pour chaque équipement, combien de ports seront repris. Quand les noms
  des ports diffèrent (« 1/0/1 » et « Gi1/0/1 »), il propose de les reprendre par leur place : même membre, même numéro.

### Modifié
- Réviser, réponse tapée : un clic sur un trou encore masqué pose sur lui une petite bulle, « Vous le savez ? ».
  « Oui, je l'écris » (O) ouvre le champ dans ce trou-là, le curseur dedans, prêt à
  taper ; Entrée compare et Échap referme sans rien afficher, comme avant. « Non, montrer » (N) l'affiche. Échap ou un
  clic ailleurs referme la bulle ; le lecteur d'écran dit « Trou 3 sur 9 : vous le savez ? ». Les trous se prennent ainsi
  dans l'ordre voulu : texte, case cachée d'un tableau, passage, définition, zone d'une image. Jusqu'ici, il fallait taper
  une lettre pour ouvrir le premier trou, puis cliquer le suivant. Au clavier, rien ne change : Entrée et Espace
  affichent directement le trou suivant, et taper une lettre ouvre le premier trou encore masqué ; les champs d'un
  schéma gardent leur clic et leur touche R.
- Image rognée : changer son cadre (ou « Rétablir ») garde les zones masquées qui y tiennent encore, sur la même partie de
  l'image ; jusqu'ici, un autre cadre les retirait toutes (fenêtre) ou les laissait se décaler (éditeur).
- La ligne d'état sous la fiche ne répète plus le nombre de pages quand « Page 3 sur 7 » le dit ; à l'étroit, elle ne
  garde que le numéro et le zoom.
- Écrire, ce qui est plus large que la colonne de texte (15A) : comme en lecture, un tableau, une image seule sur sa
  ligne ou un dessin (SmartArt, Mermaid, schéma réseau) garde sa largeur, jusqu'à celle de la colonne « Large », et
  déborde autant de chaque côté du texte ; la feuille s'élargit d'autant, le texte garde sa colonne et sa place, et le
  curseur, la sélection et le défilement ne bougent pas. Sur un papier, sur une feuille A4, A5 ou A6 et dans une fenêtre
  qui n'a que la place du texte, rien ne déborde. Jusqu'ici, ces blocs suivaient la colonne en écriture : un tableau
  large y paraissait plus serré qu'en lecture.
- Schémas réseau, impression : « Imprimer… » sort toutes les pages d'un schéma, une par feuille, dans l'ordre des
  onglets, chacune sous le titre du schéma et le nom de sa page (une page sans équipement est sautée) ; le PDF aussi,
  par « Microsoft Print to PDF ». L'aperçu s'ouvre sur la page montrée, et « Certaines », sous « Feuilles », propose
  déjà son numéro, pour n'imprimer qu'elle. Jusqu'ici, seule la page montrée s'imprimait. L'export en image (PNG, SVG)
  reste par page.
- L'aide de la première révision devient une bulle posée au-dessus de « Valider », sa pointe sur le bouton, à toutes les
  largeurs (maquette 14D) ; « Compris » est le bouton principal. Elle paraît en fondu. L'aide de la première fiche écrite
  prend la même forme.
- Le chevron d'un groupe d'Aujourd'hui et d'un dossier du Carnet tourne d'un quart de tour quand on le replie, au lieu de
  changer d'un coup (rangée 19). Il ne tourne pas quand les animations sont réduites ou que la famille « Menu et volets »
  est coupée.
- Un volet ou une barre qui glisse, et le texte qui suit un volet, sont mis en image le temps du trajet au lieu d'être
  redessinés à chaque image, puis redessinés tels quels à l'arrivée.
- Schémas réseau, mode avancé : le volet d'un équipement passe en quatre onglets, Général, Ports, Réseau et Inventaire,
  sous un en-tête qui montre son icône, son nom, son type et son statut ; le dernier onglet choisi le reste d'un
  équipement à l'autre. Le type se choisit dans une grille d'icônes, par famille, avec une recherche et les types
  récents d'abord. « ⋯ » regroupe Connecter, Dupliquer, Copier, Verrouiller la place et Retirer… ; la petite barre
  posée sur le plan ne garde que le nom et Connecter. En fenêtre étroite, le volet devient un tiroir par le bas.
- Schémas réseau : l'onglet Ports montre la façade de l'équipement, membre par membre, et un tableau des ports (mode,
  VLAN, vitesse, ce à quoi chacun est relié) ; le volet s'élargit à 460 pixels sur cet onglet quand la place le permet.
  L'onglet Réseau met la gestion à part, liste les interfaces de routage par VLAN et donne des conseils de bonne
  pratique, jamais bloquants (VLAN natif 1 sur un trunk, gestion sur le VLAN 1).
- Recherche : une fiche qui n'a pas changé ne se relit plus à chaque recherche ; son texte reste en mémoire le temps
  de la session (jamais sur le disque). Mesuré sur 2 000 fiches : 170 ms au lieu de 750 ms par recherche.
- Plus fluide, sans rien changer à l'écran : les squelettes de chargement cessent d'animer une fois cachés (Aujourd'hui et le
  Carnet ne redessinaient plus 60 fois par seconde pour rien) ; le clic sur un lien vers une fiche, « Déplacer… » et le
  clic droit dans le texte mis en forme n'attendent plus le coffre ou le correcteur en figeant l'interface.
- Carnet et Archives : la liste se refait une fois, 150 ms après la dernière lettre tapée dans la recherche, au lieu de
  se refaire à chaque lettre ; la frappe n'accroche plus sur un grand coffre.
- Aujourd'hui : la liste paraît sans attendre le parcours du dossier du coffre ; le compte des points à vérifier suit.
  La ligne d'avertissement garde sa place, en plus pâle avec le compte de la visite d'avant, le temps de le lire.
- Réviser : une longue fiche s'affiche par morceaux, comme en lecture, chacun déjà masqué ; l'écran ne se fige plus
  à l'ouverture (mesuré : 335 ms au pire au lieu de 953 ms sur 120 parties).

### Corrigé
- Schémas réseau : le menu « Exporter… » (et les autres menus) ne se referme plus tout seul juste après l'ouverture du
  Détail. Le Détail, plus haut que la fenêtre, faisait paraître la barre de défilement de la page, que le moteur signalait
  comme un redimensionnement : sa place est désormais toujours gardée. Un menu ne se referme plus que si la largeur de la
  fenêtre change vraiment, ou si la fenêtre de kyfRev perd la main (pas quand la main passe au reste de l'application).
- Imprimer : après avoir tourné les feuilles de l'aperçu, les pages envoyées à l'imprimante étaient décalées d'autant de
  feuilles (en voyant la quatrième, la première imprimée était la quatrième). Elles partent désormais dans l'ordre.
- Réviser, réponse tapée dans une case cachée d'un tableau : la comparaison prenait toute la hauteur de la case (plus de
  300 pixels, « Je l'avais quand même » coupé). Elle tient désormais sur une ligne, au bout du texte de la case : le
  signe et le mot tapé, barré s'il diffère ; la phrase entière est dans l'infobulle et dite au lecteur d'écran, et « Je
  l'avais quand même » est un petit bouton coché, aussi au clic droit. La case ne grandit que d'une ligne si le texte n'y
  laisse pas la place. Dans une case étroite, le champ où l'on tape en prend la largeur au lieu d'en déborder.
- Recherche (Ctrl+K) : la liste défile, avec sa barre, dans une petite fenêtre comme dans une grande. Les commandes
  formaient un seul groupe plus haut que la place, qui ne défilait pas : la fin de la liste (Paramètres…) restait cachée.
- Séance de révision : la fiche suivante s'ouvre en haut, et non plus à l'endroit où l'on avait laissé la précédente.
- Lecture d'une fiche : la molette avance de trois lignes de texte par cran (le réglage de Windows), en glissant, au
  lieu de sauter de 48 pixels ; un cran donné pendant le glissement le prolonge. Animations coupées : elle saute.
- Schémas réseau : coller une configuration sur un équipement dont les ports ne portent pas les mêmes noms ne
  semblait rien faire : l'annonce disait « collée » avec « 0 port réglé », et le VLAN de gestion changeait quand
  même. Désormais, sans port en commun, rien ne change et l'annonce le dit (« Aucun port de même nom
  sur … : rien n'a changé ») ; sinon elle dit combien de ports ont été repris et le VLAN de gestion.
- Schémas réseau, export draw.io : le fichier montre ce que montre kyfRev, dans la vue exportée et avec l'affichage du
  schéma. Le nom en gras et l'adresse dessous, sur une ligne juste sous l'icône (un nom long ne se coupe plus en trois) ;
  les étiquettes des ports et des câbles (« Access · U 1234 », « Trk1 · 1/5,3/5 », « Trunk · U 1 · T 10,20,30 »), là où
  kyfRev les pose, sans couvrir un nom ; la pastille « ×2 » d'un stack ; les zones en pointillé vert. Plusieurs câbles
  entre deux mêmes équipements ne se superposent plus : chacun garde son tracé, droit ou coudé, et un agrégat a un trait
  par port sous son cercle. Avec les icônes de kyfRev comme avec les formes réseau de draw.io. Ce qui n'est là que pour
  l'œil ne revient pas à l'import, où le modèle gardé dans le fichier prime : rien n'est créé en double. Dans draw.io, un
  équipement n'est plus rangé dans sa zone : les câbles passeraient sur son nom.
- Un coffre ouvert sur deux postes (dossier synchronisé) : avant d'écrire le suivi d'une fiche, ses passages ou les
  réglages, kyfRev relit le fichier si l'autre poste l'a changé. Une révision, un passage ou un examen ajouté là-bas
  n'est plus effacé par ce que ce poste écrit ensuite.
- Coffre chiffré ouvert sur deux postes : une fiche créée, déplacée ou effacée sur l'un ne perd plus son nom quand
  l'autre écrit son index. Avant de l'écrire, kyfRev le fusionne avec celui que la synchronisation a apporté.
- Extensions : une extension qui demanderait sans fin des adresses refusées ne fait plus grossir la mémoire ; seules les
  50 dernières sont gardées. Le réseau coupé est aussi vérifié pour WebTransport (HTTP/3).
- Le coffre retenu, les préférences du poste, la séance en cours, l'état des extensions et la mise à jour lancée
  s'écrivent d'un coup : une coupure ou un disque plein pendant l'écriture laisse l'ancien fichier entier, et non un
  fichier tronqué qui faisait oublier le coffre ou les réglages au démarrage suivant.
- Coffre : un fichier de suivi gardé ouvert par un autre programme (antivirus, synchronisation) n'empêche plus d'ouvrir
  le coffre ; une fiche enregistrée alors que son suivi ne s'écrivait pas ne donne plus de faux conflit ensuite. Un coffre
  dont le verrou n'avait pu être noté ne se dit plus « déjà ouvert » par la même fenêtre.
- Journal de diagnostic : après un échec d'écriture (fichier tenu par un antivirus ou une sauvegarde), il se taisait
  jusqu'à la fin de la session ; il se tait maintenant une minute, puis reprend.
- Lecture à voix haute : sans sortie audio (ou sans synthèse vocale dans Windows), lancer la lecture pouvait fermer
  kyfRev ; elle est maintenant refusée avec la raison, et réessayée une fois une sortie branchée.
- Écrire en Markdown : l'éditeur de la fiche d'avant suivait encore le champ, partagé d'une fiche à l'autre. Une autre
  fiche ouverte dans la même vue et écrite pouvait remplacer le texte de la première ; revenir écrire la même fiche
  donnait un faux conflit. La dernière frappe du texte mis en forme s'enregistre avant que son moteur ne se ferme.
- Sauvegarde du jour sur un disque plein (ou un quota de synchronisation atteint) : kyfRev s'arrêtait à chaque ouverture.
  L'échec est maintenant noté et le coffre s'ouvre ; une sauvegarde illisible se dit telle au lieu de tout arrêter.
- Imprimer : quand deux recherches d'imprimantes se suivaient, la première finie disait la recherche terminée alors que
  la seconde cherchait encore ; « Imprimer » restait sans imprimante un instant.

### Sécurité
- Chiffrement : les messages sur l'ancien mot de passe et l'ancienne clé de récupération sont exacts. Une copie plus
  ancienne du coffre (une sauvegarde, l'historique d'un dossier synchronisé) s'ouvre encore avec l'ancien secret, et donne
  accès au coffre d'aujourd'hui ; les messages laissaient croire que seules ces copies restaient ouvertes.
- Coffre chiffré : verrouillé, il le reste après une relance de kyfRev ou un redémarrage du poste. La clé retenue sur
  cet ordinateur le rouvrait sans mot de passe dès que l'application était relancée.
- Écrire : un fichier posé dans le dossier des fiches (par une synchronisation, une archive importée) n'est plus servi à
  l'éditeur que comme image ou comme données ; un script ne peut plus s'y exécuter.
- Importer un dossier de notes : une pièce jointe atteinte par une jonction ou un lien symbolique du dossier n'est plus
  copiée dans le coffre ; elle pouvait venir de n'importe où sur le poste.
- Partager « Markdown avec images » n'emporte plus que des fichiers des fiches. Un lien, même invisible à la lecture, vers
  le suivi, les réglages du coffre ou les données d'une extension mettait ce fichier dans l'archive, déchiffré.

## [1.1.0-beta.5] - 2026-11-23

### Corrigé
- Relancé alors qu'il tourne déjà, même réduit dans la barre d'état, kyfRev ne s'ouvre plus une seconde fois : la fenêtre
  déjà ouverte revient au premier plan. Lancé avec la session alors qu'il tourne, il ne fait rien.
- Séance : une fiche y garde sa mise en page, son papier, son zoom et sa colonne, comme ouverte depuis le Carnet. Sur un
  papier réglé, son texte quittait les lignes (et la feuille) en passant de Lire à Réviser ou Écrire ; le zoom changé
  en séance est retenu.
- Fiche relue (après une écriture, par exemple) : Ctrl+Entrée validait encore l'ancienne barre de révision, et rien ne
  se passait.

### Modifié
- Révision : « Étape attendue » devient une bande sous la fiche, de hauteur fixe. Valider n'y fait plus rien bouger :
  elle dit « J3 validée » et la prochaine étape, « Valider » laisse sa place à « Révisée aujourd'hui » (ou, en séance, à
  « Fiche suivante »), « J'avais oublié » s'efface en gardant la sienne. Plus de bulle de confirmation ; à l'étroit,
  « Reporter » passe dans « ⋯ ».
- Fiche ouverte : la barre du zoom a la couleur du menu, d'un bloc avec la bande de révision ; le plan, les passages et
  les rétroliens s'arrêtent un peu avant elle.
- Séance : après une validation, la fiche suivante vient seule en 1,5 s ; un trait le montre en haut de la bande. Échap, un
  clic ou la molette dans la fiche font rester. « Passer » et « Suivant » ont la même hauteur : la barre de séance ne
  bouge plus.
- Écrire : un clic dans le plan fait glisser la fiche jusqu'au titre, comme en lecture, au lieu d'y sauter ; dans la vue
  Markdown aussi. D'un coup avec les animations coupées.
- Aujourd'hui : un champ « Filtrer » remplace les boutons Tout / Fiches / Passages et le choix du dossier. Il comprend
  « fiche », « passage », un nom de dossier ou d'étiquette (la nouvelle fiche va alors dans ce dossier) et les mots d'un
  titre, sans tenir compte des accents ; Échap l'efface. La séance suit la liste.
- Aujourd'hui : trois tuiles (en retard, aujourd'hui, rappels) ne gardent d'un clic que les leurs, un second rend tout ;
  une barre dit où en est la journée (« 1 sur 5 fait · prochain : … »).
- Aujourd'hui : « Étaler… » passe dans l'en-tête de la première section de la journée, « Examen… » dans celui des
  examens, qui se montrent même sans examen. « Nouvelle fiche » et « Commencer » restent toujours en haut ; sans rien à
  réviser, « Commencer » est grisé et son infobulle dit pourquoi.
- Aujourd'hui : le bouton « Charge » disparaît. Le titre « À venir » ouvre la Charge ; un jour l'ouvre sur ce jour,
  choisi et détaillé.

## [1.1.0-beta.4] - 2026-11-22

### Ajouté
- Capture rapide : une palette au-dessus de tout, comme celle de PowerToys. Ctrl+Alt+N l'ouvre où que l'on soit, même kyfRev
  réduit dans la barre d'état, sans ouvrir sa fenêtre ; Ctrl+Maj+N dans kyfRev. On y tape une idée : Entrée la note dans la
  Boîte de réception, Ctrl+Entrée en fait une fiche, ou une note ; elle cherche aussi dans le coffre, ouvre « Aujourd'hui »
  (avec le nombre de révisions du jour) ou kyfRev. Coffre verrouillé ou absent : elle le dit, et propose d'ouvrir kyfRev.
- Barre d'état : Paramètres › Démarrage et barre d'état. La croix peut réduire kyfRev près de l'horloge au lieu de le fermer
  (une bulle le dit la première fois) ; kyfRev peut se lancer à l'ouverture de session, ouvert ou dans la barre d'état. Son
  icône ouvre kyfRev d'un clic ; son menu : Ouvrir, Capture rapide, Réviser maintenant, Paramètres, Quitter kyfRev.
- Nouvelle fiche : un champ « Étiquettes » ; celles du coffre sont proposées pendant qu'on écrit, comme dans « Étiquettes… ».

### Modifié
- Écrire : l'enregistrement est une icône (coche, flèches pendant l'enregistrement, avertissement en cas de souci),
  à gauche de « Plan » et « Passages ». Son infobulle dit l'état. Rien ne change plus de place quand on passe d'un mode à l'autre.
- Clic droit sur une fiche : le même menu partout (Carnet, Aujourd'hui, rappels, Archives, aperçus, fiche ouverte,
  Ctrl+K, Charge). En tête Lire, Réviser, Écrire, le mode en cours marqué ; puis Reporter à demain et Archiver (ou Remettre
  en révision et les rappels), Renommer, Étiquettes, Déplacer, Imprimer, Partager, modèle, note, Supprimer et les
  extensions. Ces actions se font maintenant depuis toutes les vues, et ce qui a abouti se dit en bas de la fenêtre.
- Fiche ouverte : sur un texte choisi, un passage, une image ou un mot défini, ce qu'on vise d'abord, puis « Fiche › »
  pour le reste. Les aperçus ont ce menu en français, à la place de « Copy / Select All ».
- Clic droit, la suite : un tableau se copie pour un tableur ; un schéma se modifie ou se copie en image ; une définition
  a la même forme dans l'onglet Définitions, avec sa fiche sous « Fiche › » ; un examen a « Modifier » et « Resserrer » en
  tête. Dans l'onglet Schémas, le menu prend le même dessin et les mêmes mots (« Copier l'image », « Supprimer… »).
- Carnet en deux volets : les dossiers à gauche, avec « Toutes les fiches », « À réviser » et « Non rangées » ; au milieu,
  les fiches du dossier choisi, rangées sous le nom de chaque sous-dossier. Un clic sur ce nom mène au sous-dossier. Les
  fiches s'écrivent en texte courant, avec une pastille pour leur état (à venir, aujourd'hui, en retard, note). Le filtre
  « Dossier » disparaît : le volet le remplace. La recherche porte sur tout le coffre. Sous 1 000 px de large, un bouton
  au-dessus de la liste ouvre les dossiers par la gauche, et par le bas en fenêtre étroite.
- Nouvelle fiche : la fenêtre au milieu de l'écran devient un volet qui glisse de la droite, le Carnet restant visible à
  côté. Le titre en grand ; « Dans Biologie › Cellule » pour le dossier ; « Fiche de révision / Note » côte à côte ; les
  modèles en vignettes qui montrent leur allure. Sous 600 px de large, le volet vient du bas. Une croix, Échap ou un clic
  à côté le referment.
- Confirmations (Déplacé, Archivé, Enregistré…) : une petite pastille au bas de la page, par-dessus, au lieu d'une bande
  qui poussait toute la page vers le bas. Elle reste 3 secondes (4 si le texte est long) ; un trait au bas de la pastille
  raccourcit avec le temps qui reste et s'arrête sous la souris ; Échap la ferme. Un avertissement sur une fiche ouverte
  (adresse introuvable, fiche liée absente) prend la même forme, et reste jusqu'à son ✕. Les erreurs restent dans la page.

### Corrigé
- Installation : la case « Exécuter kyfRev » de la dernière page ouvre bien kyfRev. Ouvert alors que l'installateur
  n'avait pas tout à fait fini, il se croyait au milieu d'une mise à jour et se refermait aussitôt, sans rien montrer.
  La réouverture après une mise à jour (« Redémarrer maintenant ») pouvait échouer de la même façon.
- Plein écran (F11) : le menu reste, pour changer de vue. La bande du haut de l'écran ne prend plus les clics des boutons
  de la page qui s'y trouvent.
- Carnet : en passant d'une fiche à une autre d'un autre format de page (une A4, puis une fiche sans fin), l'aperçu gardait la
  largeur de la précédente : la fiche, « Lire / Écrire » et « Historique » sortaient du cadre.
- Écrire : la feuille pouvait rester blanche jusqu'à ce que la souris bouge. Le moteur du texte décidait seul que sa fenêtre
  était cachée et cessait de dessiner ; kyfRev le lui interdit désormais.

## [1.1.0-beta.3] - 2026-11-18

### Ajouté
- Accueil : trois entrées côte à côte, « Créer mon coffre », « Ouvrir un coffre existant » et « Essayer avec un coffre
  d'exemple », puis la méthode des J dite en trois temps. En fenêtre étroite, elles se rangent l'une sous l'autre.
- Coffre d'exemple : dix fiches inventées sur six matières (histoire, biologie, réseaux, mathématiques, anglais,
  philosophie), avec leurs passages, leurs définitions, un schéma réseau, des citations et un examen, déjà en cours de
  révision : du retard, des révisions du jour et d'autres à venir, quel que soit le jour où il est créé. Il se crée dans
  son propre dossier « Exemple », à côté du coffre prévu, jamais dans le vôtre ; déjà créé, il est rouvert tel qu'il est.
  Pour revenir à votre coffre : Paramètres › Coffre et chiffrement.
- Aujourd'hui, « Premiers pas » : dans un coffre qui débute, une carte tient la place de « Rien à réviser aujourd'hui »
  avec trois pas qui se cochent seuls (écrire une première fiche, la réviser, surligner un passage ou définir un mot).
  Elle ne revient plus une fois les trois pas faits ou sur « Masquer les premiers pas » ; l'ordinateur le retient.
- Aide (F1) : un onglet « Guide » à côté des raccourcis. Le guide de kyfRev est livré dans le programme et se lit sans
  connexion, avec son plan (à gauche, ou dans une liste déroulante en fenêtre étroite). « Lire le guide » y mène depuis
  l'accueil, les premiers pas et Paramètres › À propos.
- Aides de la première fois : à la première révision et à la première fiche écrite, quelques lignes disent ce qui se
  passe. « Compris » ferme l'aide pour de bon ; « Ne plus montrer d'aide » les coupe toutes. Elles ne bloquent rien.
- Vues vides : le Carnet vide propose « Nouvelle fiche » ; les Définitions vides, « Voir comment faire », qui ouvre le
  guide sur la partie qui en parle.
- Paramètres › Apparence, « Largeur du texte » : la longueur des lignes d'une fiche sans mise en page, au choix entre
  « Étroite » (environ 80 caractères par ligne à la taille de texte normale), « Confortable » (environ 95, proposée
  d'abord) et « Large » (environ 115, la largeur qu'avaient toutes les fiches jusqu'ici). Elle vaut en lecture, en
  révision et en écriture. Une feuille A4, A5 ou A6 garde sa largeur.
- Écrire, ruban réduit : un petit bouton en bas à droite du ruban propose « Afficher en réduit » et « Afficher en
  étendu ». Réduit, le ruban tient sur une rangée, sans le nom des groupes, dans tous ses onglets : l'annulation, le
  style, la taille, la couleur, gras, italique, souligné, les listes, la citation, aligner à gauche et centrer restent
  sous la main ; « Plus » range barré, exposant, indice, code, la casse, agrandir et réduire le texte, aligner à droite
  et justifier. Le texte de la fiche y gagne une cinquantaine de pixels de hauteur. Le ruban reste étendu tant que vous
  ne le réduisez pas, l'ordinateur retient le choix, et les raccourcis clavier ne changent pas.
- Logotype : l'icône de kyfRev suivie de son nom en deux tons, à l'accueil, dans Paramètres › À propos et en tête du
  README (`assets/logo`, en clair et en sombre).
- Animation d'ouverture : quand la fenêtre paraît, les fiches de l'icône se feuillettent et se rangent en éventail, la
  dernière s'écrit (son titre, ses lignes, un passage surligné, puis la frise des J), et le nom arrive en fondu. À la
  toute première ouverture, sur l'accueil, elle prend un peu moins de cinq secondes et le logotype monte à sa place en
  tête de l'accueil ; toutes les fois suivantes elle dure un peu moins de trois secondes et laisse la place en fondu.
  Elle couvre toute la fenêtre, barre de titre comprise, et ne commence qu'une fois la fenêtre à l'écran : rien de
  l'interface ne paraît avant elle, et on la voit dès son début. Tant que la
  liste du jour se lit encore, le logotype reste affiché au lieu d'une vue vide. Un clic ou une touche la passe (dans
  un champ, comme le mot de passe d'un coffre chiffré, la touche tapée arrive au champ), et rien ne joue quand les
  animations sont réduites (Windows, ou Paramètres › Apparence).

### Modifié
- Désinstallation : le désinstallateur demande ce qu'il faut faire de vos réglages (le dernier coffre ouvert, l'apparence,
  les raccourcis, les extensions installées, la clé retenue d'un coffre chiffré), qu'il laissait toujours en place : les
  supprimer, proposé d'abord, ou les conserver pour une prochaine installation. Jusqu'ici, kyfRev réinstallé rouvrait le
  coffre d'avant sans qu'on le lui demande. Vos fiches et vos sauvegardes ne sont jamais supprimées, et un dossier qui a
  un coffre n'est jamais touché. Une désinstallation silencieuse conserve les réglages, sauf `/REGLAGES=supprimer` ;
  `/REGLAGES=garder` les conserve sans poser la question. L'installation et la mise à jour ne changent pas.
- Transitions : une fenêtre de dialogue arrive en fondu en montant un peu, une vue qui en remplace une autre arrive en
  fondu, les menus et les listes déroulantes s'ouvrent en fondu. Elles durent 120 ou 220 millièmes de seconde, et rien ne
  bouge quand les animations sont réduites (Windows, ou Paramètres › Apparence).
- L'icône de kyfRev se montre dans l'application : à l'accueil, à l'écran de déverrouillage d'un coffre chiffré (avec un
  cadenas en pastille) et dans Paramètres › À propos. Elle n'y paraissait qu'en petit, dans la barre de titre.
- Lecture : la colonne de texte d'une fiche sans mise en page passe de 820 à 680 pixels, soit d'environ 115 à environ
  95 caractères par ligne. « Large », dans Paramètres › Apparence, rend l'ancienne largeur.
- Lecture, ce qui est plus large que la colonne de texte : un tableau, une image seule sur sa ligne ou un schéma garde
  la place qu'il avait, jusqu'à 820 pixels, et déborde autant de chaque côté du texte. Seul le texte se resserre. Dans
  une fenêtre qui n'a que la place du texte, sur un papier (uni, lignes, carreaux) et sur une feuille A4, A5 ou A6,
  rien ne déborde. En écriture, ces blocs suivent encore la colonne : un tableau large y paraît plus serré qu'en lecture.
- Tableaux, en lecture : un tableau ajusté à son contenu garde la largeur que ses colonnes demandent, dans une colonne
  de texte plus étroite ou plus large que 820 pixels (une fenêtre étroite, le réglage de largeur), sur un papier et
  sur une feuille A4, A5 ou A6 ; jusqu'ici il se resserrait ou s'étirait. Sur un papier ou une feuille, la place d'un
  tableau se compte maintenant entre les marges, et plus sur toute la vue. Les tableaux d'une longue fiche qui
  arrivent après le premier écran prennent leurs largeurs comme ceux du début, sans attendre que la fenêtre change
  de taille.
- Aujourd'hui : une seule carte, celle de la liste à réviser, à toutes les largeurs. Le compte du jour n'est plus
  encadré ; les avertissements (un point à vérifier dans le coffre, un rappel qui attend depuis plus de 30 jours) sont
  des lignes dans leur couleur, un point devant, et celui du coffre porte un bouton « Voir dans Santé du coffre » ; un
  filet sépare les fiches de la liste ; la colonne de droite, à 300 pixels, sépare ses parties (rappels, à venir, cette
  semaine, encart d'un module) par de l'espace et un filet. Sur un grand écran, l'aperçu de la ligne choisie n'a plus
  de cadre, et sur un très grand écran les deux moitiés de la liste sont dans la même carte, un filet entre elles.
  Rien n'est retiré.
- Archives : les actions d'une fiche (ouvrir, remettre en révision, suspendre ou reprendre ses rappels) passent
  derrière un bouton « ⋯ », le même menu qu'au clic droit. Chaque fiche tient sur une ligne, sans répéter les mêmes
  boutons de ligne en ligne.
- Lisibilité : plus aucun texte sous 12 px (les jours et les mois de la charge à venir, le compteur du menu réduit à ses
  icônes, la pastille « partout » d'une définition, le numéro d'une liste dans le ruban), et les chevrons passent de 10
  à 12 px. Les boutons de la fenêtre (réduire, agrandir, fermer) gardent la taille que leur donne Windows.
- Écrire, historique des versions : la fenêtre se ferme par un bouton ordinaire. « Restaurer » y est le seul bouton plein,
  comme le veut la règle « une seule action principale par vue ».
- Écrire, ruban Insertion : « SmartArt » s'appelle « Diagramme » (« Insérer un diagramme », « Supprimer ce diagramme »).
  Ce qui est écrit dans les fiches ne change pas : les fiches existantes se lisent comme avant.
- Raccourcis changés (Paramètres › Raccourcis) : les infobulles, la recherche (Ctrl+K), le menu « ⋯ » et le clic droit
  d'une fiche, le bouton du menu dans la barre de titre et ce qu'entend un lecteur d'écran nomment maintenant la touche
  choisie, et la suivent dès qu'elle change. Jusqu'ici seule l'aide (F1) le faisait.
- Paramètres, « Chercher un réglage » : un résultat ouvre toujours sa section, et désigne maintenant le réglage dans la
  page. Sa ligne est amenée à la vue et entourée quelques secondes, et le clavier arrive sur sa commande quand elle peut
  le recevoir. Un réglage que la section ne montre pas (le chiffrement d'un coffre en clair, par exemple) ouvre sa
  section, sans plus.
- Schémas réseau d'un coffre chiffré : ce qui en sort est en clair, et kyfRev le dit. La fenêtre « Exporter le schéma »
  prévient avant le choix du dossier ; l'export du plan d'adressage et « Partager (copier l'image) » le disent dans leur
  annonce. Rien n'est empêché.

## [1.1.0-beta.2] - 2026-11-16

### Ajouté
- Mise à jour depuis kyfRev. « Rechercher une mise à jour » (Paramètres › À propos) télécharge la version trouvée dans
  kyfRev, avec sa progression, et vérifie sa taille et son empreinte SHA-256 contre l'annonce signée ; puis « Redémarrer
  maintenant » ferme kyfRev, l'installe sans aucune fenêtre et le rouvre, et « Plus tard » l'installe à la fermeture. Le
  nouveau réglage « Rechercher une mise à jour au démarrage », coupé par défaut, la propose à chaque ouverture : « Mettre à
  jour » ou « Retarder à la prochaine ouverture ». Au démarrage suivant, kyfRev dit si elle s'est installée, et propose de
  réessayer sinon. Installé pour tous, Windows demande l'autorisation d'un administrateur ; la version portable ouvre
  toujours la page de la version. L'annonce garde son format : la 1.1.0-beta.1 la lit encore.
  `tools/catalogue/catalogue.cs version` y signe la taille et l'empreinte de l'installateur publié.
- Écrire, repli des sections : une flèche dans la marge, à côté de chaque titre qui a du contenu, replie ou déplie tout ce
  qui le suit jusqu'au prochain titre de même niveau, titres de niveau inférieur compris. Alt+Maj+« - » replie la section
  où est le curseur, Alt+Maj+« + » la déplie. Le repli ne s'écrit pas dans la fiche et repart de zéro à chaque ouverture ;
  le curseur n'entre jamais dans un texte caché (la section se déplie), et la mise en pages ne compte pas ce qui est
  replié. Seuls les titres au premier niveau du texte ont une flèche, pas ceux d'une citation ou d'une liste.
- Écrire, clic droit sur la marque d'un saut de page ou d'une page blanche : « Supprimer le saut de page » ou « Supprimer
  la page blanche ». Ctrl+Z la remet.
- Imprimer : le choix du format de papier (A4, A5, A6), par défaut celui de la mise en page de la fiche. En choisir un
  autre refait les pages de l'aperçu pour ce papier, sans toucher à la fiche. Le choix Couleur / Noir et blanc, pour les
  fiches comme pour les schémas : en noir et blanc, l'aperçu et les feuilles envoyées sont en nuances de gris (300
  points par pouce), et l'imprimante le sait. Le choix reste d'une impression à l'autre.
- Schémas réseau, au clic droit sur la carte d'un schéma et dans son Détail : « Exporter… » (image PNG, image SVG ou
  modèle JSON), « Partager » (l'image du schéma va dans le presse-papiers, prête à coller) et « Imprimer… ». Jusqu'ici,
  l'export n'existait que dans l'éditeur. « Imprimer… » d'un schéma, ici comme dans l'éditeur, ouvre la fenêtre
  « Imprimer » de kyfRev, comme pour une fiche, et non plus la boîte d'impression du moteur web : le schéma seul, sous
  son titre, sur une feuille A4, en paysage s'il est plus large que haut.
- Définitions : « Nouvelle définition », en haut de l'onglet, s'ouvre en tête des cartes. Une définition s'attache à un
  mot écrit dans une fiche : à mesure que le terme s'écrit, l'onglet cherche où il est écrit et propose ces endroits,
  chacun dans sa phrase, le premier choisi d'avance. Un terme écrit nulle part le dit, et rien ne s'enregistre.
- Schémas réseau, deux modes de création dans l'éditeur, « Simplifié » et « Avancé », d'après leurs maquettes. Ce sont deux
  façons de travailler sur le même schéma : passer de l'un à l'autre ne change rien, et ce qui est fait en simplifié a de
  vrais ports en avancé. Le mode choisi est retenu sur l'ordinateur ; la première fois, Simplifié.
  - Simplifié : les outils Choisir, Câble, Texte, Zone et Effacer. Un câble se tire en deux clics d'un équipement à un
    autre, sans choisir de port (le premier port libre qui convient, créé s'il n'y en a pas) ; un clic tout près d'un
    équipement le vise aussi. Recommencer, ou « Ajouter un câble à côté » depuis sa bulle, tire un câble de plus entre
    les deux mêmes équipements : il prend le type des autres, mais ni leur agrégat ni leurs VLAN. La bulle d'un
    équipement règle son nom et son adresse IP, facultative : sans adresse, rien ne s'écrit sous lui.
  - Un câble se choisit seul, en surbrillance, et sa bulle ne règle que lui ; Ctrl+clic (ou Maj+clic, ou Ctrl+Entrée au
    clavier) en ajoute d'autres, qui se règlent alors ensemble. La bulle règle son type (cuivre, fibre, série, sans
    fil…), le nombre de câbles, et deux options distinctes : « Agrégat de liens », qui réunit en un agrégat (LACP) au
    moins deux câbles choisis entre deux mêmes équipements, et « Trunk », qui libère deux champs, « VLAN non tagué
    (untagged) » et « VLAN tagués (tagged) », écrits à l'identique aux deux bouts. Les deux se cumulent : le trunk d'un
    agrégat est celui de l'agrégat. Sans trunk, elle règle le VLAN d'accès de ses ports, un seul, non tagué. La bulle
    conseille sans bloquer : deux câbles aux mêmes VLAN entre deux commutateurs sans agrégat (boucle), trunk sans VLAN,
    VLAN 1 non tagué ou en accès, trunk vers un poste, liens d'agrégat dissemblables ; elle refuse un numéro hors de 1 à
    4094 ou un VLAN non tagué répété dans les tagués, et propose d'aligner deux bouts qui diffèrent.
  - Le câble choisi se tire : un câble droit prend un point de passage, un câble coudé déplace son coude ou son palier,
    et sa bulle revient où il s'arrête. Ses points de passage se voient, pour les tirer ou en retirer un d'un
    double-clic. Un texte libre se pose d'un clic, se déplace à la souris ou aux flèches, se modifie au double-clic.
  - Avancé : l'éditeur d'avant, avec ses interfaces, ses VLAN, ses vues et son diagnostic ; un outil « Relation » s'y
    ajoute.
  - Dans les deux modes, un plateau d'équipements au bas de l'éditeur remplace la bibliothèque : les familles en
    onglets, une recherche, et chaque équipement sous sa vraie icône, à glisser sur le schéma, ou à poser d'un clic ou
    d'Entrée. « Exporter… » et « Imprimer… » sont dans l'en-tête de l'éditeur. Un nouveau type de câble, « Haute
    disponibilité », relie les deux membres d'une paire : violet, en tirets long-court, lisible aussi en noir et blanc.

### Modifié
- Tailles du texte des fiches, alignées sur celles d'un traitement de texte et comptées en points : le corps vaut 12
  (17 pixels auparavant, soit 12,75 points), les titres 1 à 3 valent 20, 16 et 14, le titre 4 a la taille du corps en
  italique, les titres 5 et 6 la taille du corps. Les titres grandissent maintenant avec le réglage « Taille du texte
  des fiches » (Normale 12, Grande 14, Très grande 16), et l'écriture suit ce réglage comme la lecture. La liste des
  tailles du ruban est en points (8 à 36) et dit la taille du titre où est le curseur. Une taille déjà posée dans une
  fiche garde sa proportion : ce qui s'affichait « 20 » s'affiche « 14 ». Sur les grands carreaux, un titre 1 tient
  désormais sur une ligne.
- Barre de défilement d'une fiche : au bord droit de la fenêtre, en lecture, en révision et en écriture, et non plus
  contre la feuille. Le texte reste une colonne à largeur de lecture, centrée ; sur un papier, la feuille sans fin est
  une feuille de cette largeur, plus une nappe sur toute la fenêtre.
- Outil actif du ruban (gras, alignement, papier…) et choix actif d'un bouton à bascule : un contour de la couleur
  principale s'ajoute au fond, qui ne se distinguait pas du ruban en thème clair.
- Messages de réussite (« Supprimé définitivement. », « Déplacé. », « Réglages enregistrés. »…) : ils s'effacent
  d'eux-mêmes après le temps de les lire, de 5 à 12 secondes selon leur longueur, et restent tant que la souris ou le
  clavier est dessus. Les erreurs, les avertissements et le résultat d'un long travail (conversion du coffre, mise à
  jour, partage) restent affichés.
- Schémas réseau, agrégat et trunk sur le dessin : un agrégat de liens se voit par ses câbles, dessinés un par un (ils
  étaient fondus en un seul trait épais), sous un cercle qui les regroupe ; un trunk est annoté sur son câble, avec ses
  VLAN (« Trunk · U 1 · T 10,20,30 », U pour non tagué, T pour tagués), dans toutes les vues, la simplifiée comprise ;
  un câble en accès s'annote de même (« Access · U 30 »).
  Un trunk sans agrégat n'a pas de cercle ; un agrégat qui porte un trunk a son cercle et une seule annotation. Cela vaut
  pour l'éditeur, la liste, l'export et les schémas insérés dans les fiches. En mode avancé, la section « Agrégat de
  liens » ne s'intitule plus « (trunk) ».
- Schémas réseau, l'onglet : il ne se ferme plus quand on le quitte, et y revenir est immédiat (quelques millisecondes
  au lieu de deux à neuf secondes) ; la liste relit le coffre. Il se prépare aussi, caché, trois secondes après
  l'ouverture du coffre : le premier clic l'affiche tout de suite. Il se ferme avec le coffre (verrouillage, autre
  coffre, module coupé), après avoir enregistré ce qu'il avait à enregistrer. Dans une grande fenêtre, la liste et la
  lecture d'un schéma se tiennent au milieu, comme les autres pages, au lieu de rester collées à gauche.
- Définitions, d'après sa maquette : l'onglet comme les autres vues. Le titre, le compte (définitions, fiches, marquées
  partout) et « Nouvelle définition » en haut ; la recherche, le dossier, l'ordre (A → Z, par fiche, récentes) et le
  filtre « Marquées partout » sur une ligne ; les définitions en cartes, avec une pastille quand le mot est marqué
  partout, et « … » pour le reste. La colonne des dossiers disparaît ; en fenêtre étroite, une seule colonne.
- Paramètres › Menu : une vue se prend par sa ligne et se fait glisser à sa place, l'ordre s'écrivant quand on la lâche.
  Au clavier, ↑ et ↓ déplacent la vue choisie, Début et Fin l'envoient en tête ou en queue, Ctrl et les flèches passent
  d'une vue à l'autre sans rien déplacer. Les boutons ↑ ↓ restent ; une poignée signale qu'une ligne se prend, et un
  lecteur d'écran entend le nouveau rang de la vue déplacée.
- Carnet : l'icône « Importer » est une flèche qui descend dans un plateau ; la flèche vers une barre se lisait « aller
  au bout ».
- Fenêtre « Imprimer » en fenêtre étroite : les réglages puis l'aperçu, l'un sous l'autre, au lieu d'un aperçu qui
  sortait du cadre.
- Carnet, aperçu de la fiche choisie, refait d'après sa maquette : la fiche est une feuille posée sur le fond de la page,
  sans carte autour d'elle. Son titre est au-dessus d'elle, à son bord gauche ; « Lire » et « Écrire », accolés, à son
  bord droit ; les étapes du cycle et « Historique » au-dessous, sur sa largeur. Une fiche en pages se voit en feuilles
  séparées, le fond de la page entre elles et le rang de la suivante (« Page 2 sur 3 »). Sans papier choisi, la feuille
  est unie ; avec un papier, le texte de l'aperçu est posé sur ses lignes, comme en lecture.
- Paramètres : chaque section se lit dans une colonne centrée de 720 points au plus, le texte à gauche et chaque réglage
  à droite de son nom, à largeur fixe ; les blocs sont l'un sous l'autre à toutes les largeurs. Feuilles garde ses deux
  volets (1180 points), centrés eux aussi. En fenêtre étroite, la colonne prend toute la largeur.
- Paramètres › Apparence, d'après sa maquette : chaque réglage sur sa rangée, son nom en gras et ce qu'il fait à gauche, le
  réglage à droite, un filet entre deux rangées ; en fenêtre étroite, le réglage passe sous son nom. Le thème se choisit
  parmi trois boutons côte à côte (« Comme Windows », « Clair », « Sombre ») au lieu d'une liste. Les réglages qui valent
  aussitôt (animations, contraste, grands boutons) sont des bascules et non plus des cases. « Rétablir les réglages
  d'origine » est écrit dans la couleur principale.
- Paramètres : la taille du texte des fiches, l'interligne, la police et leur aperçu se règlent dans « Apparence » ;
  « Lecture » garde les mots définis et la lecture à voix haute. « Rétablir les réglages d'origine » suit ce rangement.
- Paramètres › Lecture, Raccourcis, Modules et extensions, Feuilles : la même bascule pour les mots définis, la capture
  rapide, les modules, le mode développeur, une extension et le papier. Les cases restent là où l'on enregistre d'un bloc
  (Révisions, chiffrement) et pour les droits d'une extension.

### Corrigé
- Coffre dans un dossier synchronisé (Proton Drive, OneDrive, iCloud) : chaque fichier écrit par kyfRev gardait
  l'attribut « temporaire » de Windows, et le service n'envoyait pas un fichier qui le porte ; un autre poste ne recevait
  qu'une partie du coffre. Le fichier d'écriture ne le porte plus, et à l'ouverture le coffre le retire des fichiers
  déjà écrits, sans changer leur contenu ni leur date : le service les envoie alors. Un dossier qui a le `.suivi` d'un
  coffre sans son `.suivi/coffre.json` n'est plus présenté comme « pas un coffre » : kyfRev dit que sa copie n'est pas
  finie, qu'il faut attendre la fin de la synchronisation, ou ouvrir d'abord le coffre, avec cette version, sur le poste
  qui l'a écrit ; rien n'y est écrit, pas même le verrou. Les dossiers d'un service de synchronisation ne sont plus pris
  pour des liens : le relevé du coffre y entre, et les copies de conflit de ses sous-dossiers ne passent plus inaperçues.
- Contraste élevé coché dans Paramètres : il prenait les couleurs de Windows, claires tant que Windows n'est pas lui-même
  en contraste élevé, si bien qu'avec le thème sombre on obtenait un contraste clair. Il a maintenant deux palettes, claire
  et sombre, qui suivent le thème choisi, chaque paire au-delà de 7:1 ; le bouton de thème de la barre de titre passe de
  l'une à l'autre. Quand Windows est en contraste élevé, ce sont toujours ses couleurs.
- Fenêtre agrandie : Windows la prenait pour une fenêtre en plein écran, et une barre des tâches qui se masque d'elle-même
  ne réapparaissait plus quand la souris touchait le bord de l'écran. La fenêtre laisse deux pixels libres sur ce bord ;
  en plein écran (F11), rien ne change.
- Schémas réseau : le moteur web prenait la souris au bord de la fenêtre de kyfRev, qui ne se redimensionnait plus par la
  droite ni par le bas tant que l'onglet était ouvert.
- Menu masqué, puis fenêtre rétrécie jusqu'à passer le menu en onglets : les onglets ne paraissaient pas et le bouton
  du menu avait quitté la barre de titre, si bien qu'on restait bloqué sur la page. Les onglets du bas ne se masquent
  plus ; le choix « masqué » reste retenu et reprend dès que la fenêtre retrouve son menu latéral.
- Coin supérieur droit de la fenêtre : la flèche de redimensionnement en diagonale n'y paraissait pas, le bouton
  « Fermer » l'emportant sur le cadre. Les quatre bords et les quatre coins redimensionnent maintenant, y compris
  au-dessus des boutons de la barre de titre.
- Carnet : plier ou déplier un dossier vidait puis relisait l'aperçu de la fiche choisie, d'où un clignotement.
- Papier réglé : le texte venu après un tableau, lui-même venu après une liste, pouvait ne pas tomber sur une ligne.

## [1.1.0-beta.1] - 2026-11-12

### Ajouté
- Papier réglé : le texte se pose sur les lignes, en lecture, en révision et en écriture. Chaque ligne de texte occupe
  un pas d'écriture : 8 mm sur les grands carreaux et le papier ligné, 10 mm (une ligne sur deux) sur les petits
  carreaux, les points et le millimétré. Entrée laisse une ligne vide, Maj+Entrée passe à la ligne du dessous ; un titre
  a une ligne vide avant lui, et un grand titre prend deux lignes des grands carreaux. Un tableau, une image, un schéma,
  une formule ou un bloc de code gardent leur hauteur ; le texte qui les suit reprend sur la première ligne entière. Les
  lignes du papier partent du texte : sur chaque feuille, la première ligne de texte est sur une ligne. Rien de cela ne
  touche l'impression, qui garde l'interligne du texte. Le pas est arrondi au trois-centième de pouce (30,08 et 37,76
  points), l'unité de la mise en page : le décor y perd un demi pour cent sur de vrais millimètres.
- Tableaux sur un papier réglé : chaque case a un fond plein, celui de la feuille ; l'en-tête, les bandes et les couleurs
  choisies restent par-dessus. La réglure ne passe plus à travers le texte d'un tableau.
- Police d'écriture : cinq polices pour le texte des fiches, en lecture, en révision et en écriture (l'écriture mise en
  forme gardait jusqu'ici la police de l'application) : sans empattements, avec empattements (Georgia), manuscrite (Segoe
  Print), au feutre (Ink Free), à chasse fixe. Les titres prennent la police choisie. Chaque papier a sa police
  conseillée, proposée d'un bouton : manuscrite sur les grands carreaux, à empattements sur le papier ligné, au feutre
  sur les points, à chasse fixe sur le millimétré, celle de l'application sinon. Une lettre manuscrite ne se pose pas
  toujours exactement sur la ligne : c'est le dessin de ces polices.
- Paramètres › Feuilles, refait d'après sa maquette : la feuille en quatre boutons avec leurs dimensions, l'orientation
  et les marges en boutons, des marges sur mesure tapées en centimètres ; « Les aligner sur ce réglage » ramène à la mise
  en page de toutes les fiches celles qui avaient la leur, et « Annuler » la leur rend ; une grille des papiers, un
  échantillon par papier et par type de feuille, avec un interrupteur « Montrer le papier » ; un aperçu de la feuille,
  de ses marges, de son papier et de la police ; le zoom des fiches ; la police d'écriture et celle que le papier
  conseille. « Rétablir les réglages d'origine » y remet aussi le zoom.
- Paramètres, « Chercher un réglage » : au-dessus de la liste des sections, quelques lettres suffisent, sans égard aux
  accents (« theme », « sombre », « anki », « marges »). Les résultats prennent la place de la liste ; chacun dit sa
  section et l'ouvre d'un clic. Entrée ouvre le premier, Échap rend la liste. La recherche mène à la section, elle ne
  désigne pas le réglage dans la page.
- Paramètres, « Rétablir les réglages d'origine » : en tête des sections retenues sur l'ordinateur (Apparence, Lecture,
  Feuilles, Menu, Raccourcis), le bouton remet les réglages de cette section seulement, et reste éteint tant que tout y
  est d'origine. « Annuler » rend les réglages d'avant, tant que l'on reste dans la section sans rien y changer. Les
  mises en page propres à une fiche ne sont pas touchées. Les sections du coffre n'ont pas ce bouton.
- Papier des feuilles : derrière le texte d'une fiche, une feuille de papier, à l'écran seulement (rien ne s'en imprime).
  Six papiers : uni, petits carreaux (5 mm), grands carreaux (la réglure des cahiers d'écolier, avec sa marge rouge),
  lignes, points, millimétré. Le papier se choisit une fois par type de feuille (sans fin, A4, A5, A6), pour toutes les
  fiches, dans le groupe « Papier » de l'onglet Mise en page ou dans Paramètres › Feuilles. Un bouton, à côté du zoom de la
  fiche et en tête du groupe « Papier », l'allume et l'éteint. Sur un papier réglé, les fonds des blocs de code et des
  citations laissent voir la réglure.
- Feuilles partout où une fiche se lit : avec une feuille A4, A5 ou A6, la page de la fiche, l'aperçu d'Aujourd'hui et du
  Carnet et l'aperçu de l'écriture en Markdown montrent les feuilles, l'écart entre elles et leur papier. Dans un aperçu
  plus étroit que la feuille, celle-ci est vue de plus loin pour tenir dans la largeur.
- « Imprimer… » au clic droit : dans le texte d'une fiche lue, sur une fiche du Carnet et sur une ligne d'Aujourd'hui (la
  fiche s'ouvre sur sa fenêtre d'impression).
- Paramètres › Feuilles : la mise en page de toutes les fiches (feuille, orientation, marges) et le papier de chaque type de
  feuille.
- Paramètres › Raccourcis : dix raccourcis se changent en tapant les nouvelles touches (recherche, aide, concentration,
  plein écran, valider, écrire, imprimer, partager, capture, verrouiller), avec refus d'une touche déjà prise et retour à
  l'origine. L'aide (F1) montre les touches en vigueur ; les infobulles et la recherche nomment encore celles d'origine.
- Paramètres › Menu : les vues du haut du menu se réordonnent, et Ctrl+1 à Ctrl+9 suivent.
- Imprimer (Ctrl+P) : une fenêtre au-dessus de la fiche, avec ses réglages à gauche et l'aperçu d'une feuille à droite,
  que l'on feuillette. On y choisit l'imprimante, le nombre de copies, les feuilles (toutes, ou certaines par leurs
  numéros et plages : « 1-2, 4 »), le recto seul ou le recto verso (bord long, bord court), l'orientation, les marges (par
  défaut celles de la fiche) et les numéros de page en bas, au format 1/4. Les pages sont celles de la mise en page de la
  fiche, sauts de page et en-têtes de tableau répétés compris ; une fiche restée en feuille sans fin s'imprime en A4. Ce
  qui sort est ce que montre l'aperçu, toujours en thème clair et sur fond blanc. « Imprimer la fiche » est aussi dans le
  menu des autres actions.
- Saut de page et page blanche : quand la fiche a une feuille (A4, A5, A6), l'onglet Insertion gagne un groupe « Pages ».
  « Saut de page » fait commencer la suite sur la page suivante ; « Page blanche » laisse une page entière vide. Chacun
  s'écrit dans la fiche, seul sur sa ligne, en un commentaire que les autres outils Markdown n'affichent pas
  (`<!-- kyfrev saut-de-page -->`, `<!-- kyfrev page-blanche -->`). En écriture, un trait pointillé le montre et il se
  retire comme un bloc ; en lecture il ne se voit pas ; sur la feuille sans fin il ne fait rien.
- Pages : un bloc coupé entre deux pages se ferme au bas de la première et se rouvre en haut de la suivante, au lieu de
  traverser les marges. L'en-tête d'un tableau coupé est répété en haut de chaque page ; une citation coupée, ou un
  tableau sans en-tête, dit « suite page suivante » puis « suite ». Ces rappels ne sont que de l'affichage : ils ne sont
  pas dans le texte de la fiche.
- Écrire : un onglet « Mise en page ». Il choisit la feuille de la fiche (sans fin, comme toujours, ou A4, A5, A6), son
  orientation (portrait, paysage) et ses marges (étroites, normales, larges, ou sur mesure au demi-centimètre), en icônes
  dont le nom se lit au survol. Le choix vaut « à toutes les fiches » ou « à cette fiche », qui garde alors la sienne. Il
  règle l'affichage en lecture, en révision et en écriture, et il est retenu sur cet ordinateur : le texte de la fiche
  n'est pas touché, et rien ne s'écrit dans le coffre.
- Pages : une fiche qui a une feuille se lit et s'écrit en pages, comme dans un traitement de texte, mais sans jamais
  couper un bloc. Le paragraphe, le titre ou l'élément de liste qui dépasserait le bas de la page commence la suivante ;
  un tableau court sur plusieurs pages sans qu'une ligne soit coupée ; une image ou un schéma ne chevauche jamais deux
  pages, et rétrécit s'il est plus haut qu'une page. Sous la fiche, à côté du zoom : la feuille, le nombre de pages, et
  « Ajuster à la largeur », qui règle le zoom pour que la feuille tienne dans la fenêtre.
- Schéma réseau : grouper et dégrouper. Plusieurs éléments choisis (Maj ou Ctrl + clic, ou un cadre tracé à la souris, qui
  prend maintenant aussi les notes et les zones qu'il contient) se groupent d'un bouton de la barre de la sélection, du
  panneau de propriétés ou par Ctrl+G : équipements, notes, zones et cadres. Un clic sur l'un d'eux les choisit alors tous,
  et ils se déplacent, s'alignent et se retirent ensemble ; un second clic sur un élément du groupe le choisit seul, pour
  le régler. Ctrl+Maj+G dégroupe sans rien déplacer. Un groupe ne dessine rien, et s'annule comme le reste. Le fichier du
  schéma ne gagne une clé (`ensembles`) que s'il y a un groupe : une version plus ancienne l'ignore.
- Schémas réseau : archiver et supprimer un schéma, par ses boutons (sur sa carte et dans son détail) comme au clic droit sur
  sa carte. Un schéma archivé quitte la liste, mais les fiches qui l'insèrent le montrent toujours ; un schéma supprimé va
  à la corbeille des schémas, après une confirmation qui nomme les fiches où il manquera. Rien n'est effacé : les archives
  et la corbeille se lisent sous la liste, et tout s'y restaure tel quel (`schemas/archives/`, `schemas/.supprimes/`).
- Écrire : le clic droit dans le texte montre la mise en forme déjà là (gras, italique, souligné, barré ressortent quand
  ils sont actifs), et retire d'un choix le bloc de code où est le curseur, ou l'image visée.
- Zoom de la fiche : en bas à droite d'une fiche, un curseur et deux boutons l'agrandissent ou la rétrécissent, de 50 à
  200 %, par pas de 10 ; le pourcentage ramène à 100 % d'un clic. Il vaut en lecture, en révision et en écriture, et il est
  retenu sur cet ordinateur. Il ne touche pas au reste de l'interface, dont la taille se règle toujours dans
  Paramètres › Apparence (et avec Ctrl + et Ctrl −).
- Fiches : deux boutons, « Nouvelle fiche » et « Nouvelle note » ; un choix toujours en vue, avec les nombres, entre tout,
  les fiches seules ou les notes seules ; et, au clic droit sur une fiche, « En faire une simple note » ou
  « En faire une fiche de révision ».
- Écrire : un onglet « Image », quand une image est choisie dans le texte mis en forme (un clic, ou un clic droit). Il
  règle sa taille (Petite, Moyenne, Grande, Pleine largeur, Origine, ou cinq points de plus ou de moins, en pourcentage de
  la largeur du texte), sa place (dans le texte, à gauche, au centre, à droite), son cadre (« Rogner… » trace le rectangle
  à garder, « Image entière » le retire), ses zones masquées et sa description. La lecture et la révision montrent l'image
  de la même façon. Tout s'écrit dans le titre Markdown de l'image, que les autres outils gardent
  (`![Cellule](cellule.png "kyfrev-largeur:60 kyfrev-position:centre kyfrev-cadre:10,5,80,90")`) : le fichier de l'image
  n'est jamais modifié, et un rognage se retire. Changer le cadre retire les zones masquées, qui n'y seraient plus à leur
  place. Une image dont le titre est une légende écrite à la main garde sa légende : l'onglet le dit et ne la règle pas.
- Notes : une fiche peut être une simple note, tenue hors des révisions. Elle s'écrit, se range, s'étiquette et se cherche
  comme les autres, mais n'a ni étape ni échéance et n'apparaît ni sur Aujourd'hui, ni dans la charge, ni dans une séance.
  Dans « Nouvelle fiche », la case « Simple note » la crée ainsi ; dans la vue Fiches, le filtre d'état gagne « Notes », et
  la liste dit « Note » à la place de l'étape. Sur une fiche, « En faire une note » (menu des autres actions) la sort des
  révisions, et « Mettre en révision » l'y fait entrer : à J0 ce jour-là si elle n'a jamais été révisée, sinon là où elle
  en était. Rien ne s'ajoute à l'historique. La boîte de réception de la capture rapide est désormais une note. Dans le
  coffre, une note porte `cycle.horsRevision` en plus de `cycle.suspendueLe`, écrits seulement pour elle : la 0.x et la
  bêta 1, qui ne connaissent ni l'un ni l'autre, la présentent comme une fiche à réviser.

- « J'avais oublié », à côté de « Valider », pour une fiche, un passage ou une définition. La révision compte, et l'étape
  recule d'un cran au lieu d'avancer : après un oubli à J7, c'est J3 qui revient trois jours plus tard, jamais en dessous de
  J1, et un oubli ne termine pas un cycle. La frise remet à faire les étapes revenues. Seul l'oubli s'écrit dans le coffre
  (`"souvenir": "oublie"` sur l'événement) : une validation ordinaire garde sa forme d'avant. Les statistiques comptent les
  révisions oubliées, et l'export de l'historique les signale. « Recommencer à J0 » reste, pour repartir de zéro.
- Rappel partie par partie : en révision, une fiche sans gras ni passage ne montre d'abord que ses titres et ce qui les
  précède. Entrée, Espace ou un clic affichent la partie suivante ; « Tout afficher » sert à relire seulement. Une fiche qui a
  du gras ou des passages garde son texte à trous. Les images et les schémas d'une partie masquée restent visibles.
- « Étaler… », sur Aujourd'hui. Après une absence : les révisions les plus fragiles restent aujourd'hui (celles dont le retard
  pèse le plus face à leur étape), les autres partent sur les jours suivants, sans dépasser le nombre par jour choisi, ce qui
  tombe déjà ces jours-là compris. Pour une pause annoncée, de 90 jours au plus : ce qui tombait pendant ces jours part après
  le retour. Le plan s'affiche avant d'être accepté et se recalcule à chaque changement. Ce sont des reports ordinaires,
  inscrits dans l'historique : rien ne recommence à J0, rien n'est validé.
- Aujourd'hui : une liste « dossier ou étiquette » restreint ce qui est à réviser, donc la séance que « Commencer » lance.
  Elle ne propose que les dossiers et les étiquettes de ce qui est dû ou à venir.
- « Suspendre », dans les autres actions de la barre de révision : la fiche ou le passage garde son étape et son échéance,
  mais ne se présente plus à réviser, ni dans la liste du jour, ni dans la charge, ni dans une séance, un étalement ou un
  resserrement. Il attend dans le groupe « Suspendues » d'Aujourd'hui, replié, et « Reprendre » le remet où il en était. Rien
  ne s'ajoute à l'historique ; dans le coffre, seule une clé `suspendueLe` paraît sur le cycle d'un élément suspendu.
- Paramètres › Révisions : « Lisser les échéances », coupé par défaut. Actif, à partir de J7, la prochaine étape peut se
  poser un jour avant ou après sa date exacte (deux à partir de J14, trois à partir de J30), sur le jour le moins chargé.
  Coupé, l'écart entre deux révisions vaut exactement le J, et rien ne s'écrit dans le coffre.
- Examens : une révision faite avant un examen ne place plus l'étape suivante après sa veille. La ligne d'un examen dit
  combien de fiches du dossier sont archivées, et « Resserrer… » propose, par une case jamais cochée d'office, de les
  remettre en révision.
- Importer un dossier de notes : ce qu'Obsidian écrit à sa façon est converti. Un encadré `> [!note] Titre` devient une
  citation qui commence par « Note : Titre » (les types courants sont traduits). Un surlignage `==texte==` devient du gras,
  que la révision masque comme un trou. Un commentaire `%%…%%`, qu'Obsidian ne montre pas à la lecture, n'est pas repris, et
  le bilan de l'import le dit note par note. Rien n'est touché dans le code, ni à la source.
- Formules : l'écriture chimique `\ce{…}` se dessine, en lecture comme au partage : symboles en romain, indices, charges,
  hydrates et flèches de réaction (`\ce{2H2 + O2 -> 2H2O}`, `\ce{SO4^2-}`, `\ce{N2 + 3H2 <=> 2NH3}`). C'est le cœur de
  mhchem, traduit pour le moteur de formules de kyfRev, pas tout mhchem.
- Sous le titre d'une fiche : sa date de création, son cycle à partir du deuxième, et son temps de lecture dès une minute.
- Paramètres › Sauvegardes et exports : « Passages et définitions pour Anki », un fichier à importer dans Anki ou AnkiDroid pour réviser
  en déplacement. Une définition donne son terme au recto, un passage son contexte troué ; chaque carte porte l'identifiant
  du passage, si bien qu'un nouvel import la met à jour sans la doubler. Ce qui est fait dans Anki ne revient pas.
- Paramètres › Sauvegardes et exports : « Échéances pour un agenda (.ics) ». Un événement d'une journée par jour de révision, qui dit
  combien de révisions tombent et lesquelles, et un par examen à venir. Les retards sont comptés aujourd'hui, les éléments
  suspendus n'y figurent pas, et un nouvel import met l'agenda à jour. Le texte des passages n'y est jamais écrit, mais
  les titres des fiches le sont : dans un agenda en ligne, ils quittent l'ordinateur, et le bouton le dit.
- Capture rapide : Ctrl+Maj+N, depuis n'importe quelle vue, ou « Capture rapide » dans Ctrl+K. La note s'ajoute, datée,
  à la fiche « Boîte de réception », à la racine des fiches ; créée au besoin, cette fiche est suspendue : elle n'entre pas
  dans les révisions. Sans coffre ouvert, ou coffre verrouillé, la capture ne s'ouvre pas.
- Paramètres › Raccourcis : « Capture rapide depuis n'importe quelle application (Ctrl+Alt+N) », coupé par défaut. Actif, le
  raccourci ramène la fenêtre de kyfRev devant et ouvre la capture. Il n'est demandé à Windows que si le réglage est actif,
  et rendu dès qu'on le coupe.
- Aujourd'hui : « Nouvelle fiche », qui la crée dans le dossier choisi dans la liste (la racine sinon) et l'ouvre en
  écriture.
- Étiquettes d'une fiche : celles déjà utilisées dans le coffre sont proposées pendant la saisie, la plus utilisée d'abord.
- Ctrl+P, dans une fiche, ouvre « Partager », d'où elle sort en PDF ou en page web à imprimer.
- L'aide (F1) liste cinq raccourcis de plus : afficher un trou, surligner, écrire, partager, noter une idée.
- Santé du coffre : une rubrique « Copies de conflit ». Quand un outil de synchronisation (Dropbox, OneDrive, Syncthing,
  Nextcloud) garde deux versions d'un fichier modifié sur deux postes, kyfRev ne lisait que l'original et la copie restait
  oubliée. Elles sont maintenant reconnues à leur nom, parmi les fiches, les citations, les schémas et dans le suivi, où
  une copie garde des révisions faites ailleurs. Elles comptent dans l'avertissement d'Aujourd'hui. Rien n'est ouvert,
  fusionné ni supprimé à votre place.
- Occlusion d'image : un clic droit sur une image, en lecture, propose « Masquer des zones… ». On y trace à la souris un
  rectangle sur chaque zone à retrouver (une étiquette d'anatomie, une région d'une carte, un nom sur un schéma) ; un clic
  sur un rectangle le retire. En révision, ces zones sont masquées et se dévoilent une à une, d'un clic ou avec Entrée,
  comme les trous du texte ; hors révision, l'image se voit entière. Les masques s'écrivent dans le titre Markdown de
  l'image (`![Cellule](cellule.png "kyfrev-masques:10,20,30,15")`, en pourcentages de l'image), que l'éditeur visuel et les
  autres outils gardent. Une image écrite par référence, ou qui a déjà un titre, ne peut pas en porter, et la fenêtre le dit.
  Sans souris : « Ajouter une zone », ou Inser sur l'image, pose une zone que les flèches déplacent (Ctrl pour aller plus
  vite) et dont Maj et les flèches changent la taille ; Page précédente et Page suivante passent d'une zone à l'autre,
  Suppr retire la zone choisie. Sa place et sa taille sont dites au lecteur d'écran. En écriture aussi, dans le texte mis en
  forme : le clic droit sur une image du coffre propose « Masquer des zones… », et les zones s'écrivent dans le texte en
  cours, qui s'enregistre comme d'habitude.
- Fiches : un filtre par étiquettes, comme la 0.x. Chaque pastille dit son nombre de fiches, on peut en choisir plusieurs, et
  « Tout afficher » les retire ; sur une fenêtre étroite, il se replie avec les autres filtres.
- Écrire : les boutons « Code dans le texte » et « Citation », dans le ruban et dans le clic droit.
- Mode concentration, comme la 0.x : un bouton dans la fiche, un autre dans la barre de la fenêtre pour en sortir, le texte
  garde la largeur de lecture même si la pleine largeur est choisie, et le mode est retenu sur l'ordinateur.

### Modifié
- Lecture : changer la taille du texte, l'interligne ou la police dans les paramètres refait aussitôt le texte des fiches
  déjà montrées (une fiche ouverte, un aperçu), sans attendre qu'on les rouvre.
- Paramètres : les onglets du haut laissent place à une liste de sections à gauche, rangées par portée. « Sur cet
  ordinateur » : Apparence, Lecture, Feuilles, Menu, Raccourcis ; « Dans ce coffre » : Révisions, Modules et extensions,
  Coffre et chiffrement, Sauvegardes et exports ; « kyfRev » : À propos. La section ouverte montre son titre et, en une
  ligne, ce qu'on y règle. L'ancien onglet Général se partage entre Apparence (thème, taille de l'interface,
  accessibilité) et Lecture (texte des fiches, aperçu, voix) ; l'ancien onglet Données entre Coffre et chiffrement et
  Sauvegardes et exports (sauvegardes, corbeille, exports) ; la capture rapide depuis une autre application est dans
  Raccourcis. Aucun réglage n'a changé de sens ni de valeur. En fenêtre étroite, la liste devient une liste déroulante
  au-dessus de la section.
- Paramètres n'a plus de « Largeur des fiches » : une fiche garde sa largeur de lecture, ou prend celle de sa feuille. Une
  préférence « toute la largeur » déjà enregistrée est ignorée.
- Ctrl+P ouvre « Imprimer » ; « Partager » (PDF, page web, Markdown), qui avait ce raccourci, passe à Ctrl+Maj+P.
- Schéma réseau : le bouton qui dessine un cadre nommé autour des équipements choisis s'appelle « Encadrer » ; « Grouper »
  désigne maintenant le vrai groupement.
- Écrire : mettre en forme depuis le ruban (gras, titre, liste, citation, alignement) laisse le curseur où il était, dans le
  texte : on continue de taper sans recliquer.
- Écrire : les onglets Tableau et Image du ruban sont en icônes. Chaque choix se montre par un dessin (un tableau dont la
  première ligne est pleine pour « Première ligne », dont seul le contour est tracé pour « Contour »…), le choix en cours
  ressort, et le nom de l'action se lit au survol et pour le lecteur d'écran. L'onglet Tableau tient ainsi sur une seule
  ligne de groupes, à la hauteur de l'Accueil.
- Menu latéral : il garde sa largeur dans toutes les vues, le Carnet compris ; seule une fenêtre plus étroite le réduit à
  sa colonne d'icônes. Dans cette colonne, chaque entrée est un bouton carré, tous de la même taille, avec l'icône en
  grand et sans texte : le nom se lit au survol.
- Écrire : le ruban garde la même hauteur d'un onglet à l'autre, celle de l'Accueil, et les titres des onglets Tableau et
  Image sont du texte seul, comme les autres.
- Écrire, fenêtre étroite : la barre courte du ruban n'a plus que des icônes, plus grandes, sur des boutons plus faciles à
  viser ; leur nom se lit au survol.
- Écrire, image : une image choisie a des poignées, aux quatre coins et sur les deux côtés ; les tirer change sa largeur,
  la hauteur suit, les proportions sont toujours gardées. « Rogner… » montre l'image entière, ce qui est écarté sous un
  voile, et un cadre à huit poignées qu'on tire ou qu'on déplace, comme dans un traitement de texte. Dans l'onglet Image, le
  groupe Taille a son grand bouton « Rogner » et la hauteur et la largeur en centimètres (en taper une change l'autre) ; la
  position se choisit par quatre icônes, dont celle en cours ressort.
- Carnet plus compact : « Nouvelle fiche » et « Nouvelle note » sont à droite du titre ; la recherche, les filtres (repliés
  sous « Filtres »), les trois affichages et les étiquettes (repliées sous « Étiquettes ») sont dans la colonne de la liste,
  qui s'élargit à 480 pixels pour ne plus couper les titres. L'aperçu prend le reste.
- Aperçu du Carnet : « Ouvrir la fiche » disparaît, « Lire » le faisait déjà ; « Historique » suit les étapes du cycle, sur
  la même ligne. Après une capture rapide, la vue affichée se relit : la note paraît dans le Carnet sans le quitter.
- La vue « Fiches » s'appelle « Carnet » : elle réunit les fiches de révision et les simples notes. Chaque ligne dit ce
  qu'est le document, dans une étiquette à droite : son étape et son échéance, « Archivée » ou « Note ». « Nouvelle fiche »
  et « Nouvelle note » sont sous le titre, chacun ouvrant sa fenêtre : la case « Simple note » n'existe plus. Les trois
  affichages sont des pastilles, et l'aperçu a ses boutons « Lire » et « Écrire ».
- Le menu masqué, montré au survol, occupe toute la hauteur de la fenêtre, et son bouton a son propre signe (une fenêtre et
  son volet de gauche).
- Ctrl+molette règle le zoom de la fiche, en lecture, en révision et en écriture.
- Menu latéral : son bouton est maintenant à gauche de la barre de titre, juste au-dessus de lui. Menu masqué, survoler le
  bouton le montre par-dessus la page, le temps que la souris y reste ; un clic le rend pour de bon. Dans la vue Fiches et
  sur une fiche ouverte, le menu se réduit de nouveau à ses icônes, même en fenêtre large : il ne change de taille qu'une
  fois la souris relâchée, pour ne plus faire choisir l'entrée passée sous le pointeur.
- Écrire : le clic droit sur une image a un menu court, comme celui d'une fiche (couper, copier, coller, puis « Masquer
  des zones… » et « Rogner… »), et il choisit l'image. Les onglets Tableau et Image ont la hauteur des autres.
- Barre de titre : le bouton du mode concentration est toujours là. Un clic masque le menu latéral pour laisser toute la
  largeur à la fiche, un autre le rend (Ctrl+Maj+F fait de même). Il n'apparaissait qu'une fois le menu masqué.

- L'application installée est précompilée (ReadyToRun) : au démarrage, son code n'attend plus le compilateur à la volée.
  L'installation pèse 7 Mo de plus (185 Mo au lieu de 178).
- Statistiques : « Série en cours » laisse la place à « Cette semaine », le nombre de révisions depuis lundi, avec la
  moyenne des quatre semaines d'avant. Un jour sans révision ne fait plus rien perdre.
- Une passe de finition sur toute l'interface. Les notifications perdent leur trait de couleur pour un filet discret, l'icône
  gardant la couleur de la gravité ; en thème sombre, les cartes se détachent par leur surface, sans ombre. Les espacements
  arbitraires passent sur la grille de 4 px, dans les vues comme dans l'éditeur visuel. Plus d'italique pour signaler un passage
  caché ou un aperçu vide : la couleur secondaire suffit. Le compteur d'une entrée du menu devient un nombre discret, et une
  permission nouvelle d'extension un mot plutôt qu'une pastille. Les chiffres des statistiques prennent la police à chasse fixe
  des autres compteurs, et le bilan de séance aligne ses chiffres à droite. Le texte des boutons des cartes Définitions et
  Citations s'aligne sur celui de la carte.

### Corrigé
- Ctrl+P en lecture ouvrait la fenêtre d'impression de Windows, sans aperçu : le texte lu prenait le raccourci pour lui
  avant la page. Il ouvre maintenant la fenêtre « Imprimer » de l'application, où que soit le clavier.
- Pages : avec certaines marges, la mise en pages de la lecture pouvait hésiter sans fin entre deux découpages (un bloc
  tantôt en bas d'une page, tantôt en haut de la suivante). Les marges de deux blocs qui se suivent se confondent ; le
  calcul en tient compte, et s'en tient de toute façon à un découpage après quelques mesures.
- Schémas réseau : un schéma ne pouvait être ni supprimé ni archivé, faute de commande.
- Écrire : l'onglet Tableau du ruban dépassait les autres de deux points, et les titres des groupes de l'onglet Insertion
  étaient plus hauts que ceux des autres onglets.
- Menu réduit à ses icônes : elles n'étaient pas entières, coupées à droite.
- Menus du clic droit : la marge de droite était plus large que celle de gauche, la place d'une barre de défilement étant
  gardée même quand il n'y en avait pas.
- Écrire : les onglets Tableau et Image ont enfin la hauteur d'Accueil et d'Insertion.
- Écrire : les boutons de mise en forme (gras, italique, listes, alignement…) montrent de nouveau que la mise en forme
  est active sous le curseur. Leur règle de style ne se déclenchait jamais.
- Écrire : une image choisie n'est plus assombrie par la couleur de sélection du moteur ; son contour suffit à la désigner.
- Plusieurs arrêts possibles en allant vite, relevés à la relecture du code : quitter l'écriture pendant le chargement
  d'une image, un message mal formé d'une extension, une demande de la vue Schémas qui échoue. Cliquer « Écrire » deux
  fois de suite (ou avec Ctrl+E) n'ouvre plus deux éditeurs, et « Lire » puis « Réviser » pendant un enregistrement ne
  relit plus la fiche deux fois.
- Un clic rapide sur la liste d'Aujourd'hui juste après avoir ouvert une fiche n'arrête plus l'application : le clic
  arrivait à une page déjà quittée. Le journal de diagnostic en gardait trois arrêts, tous au même endroit.
- L'assistant d'installation montre l'image de kyfRev en thème sombre aussi : il affichait celle d'Inno Setup.
- Une image a la même taille en lecture, en révision et en écriture : un pixel de l'image pour un pixel de la fiche, sans
  dépasser la largeur du texte. La lecture plafonnait sa hauteur à 560 pixels et suivait la résolution inscrite dans le
  fichier : une photo en hauteur y paraissait plus petite qu'en écriture.
- Dans une fenêtre de dialogue, l'anneau de focus d'un bouton posé contre le bord du contenu n'est plus coupé.

- `tools/design-captures` compile de nouveau, et une attente qui n'aboutit pas ne bloque plus l'outil : elle le dit au bout de
  20 secondes et passe à la suite.

## [1.0.0-beta.1] - 2026-11-08

### Ajouté

- Paramètres › À propos dit le jour où la version a été publiée ; une construction hors publication n'affiche que son numéro.
- L'installateur installe WebView2 s'il manque, après avoir vérifié que son programme d'amorçage est signé par Microsoft ; sans
  réseau, l'installation finit quand même et le dit. Il livre `kyfrev-coffre`, et une nouvelle installation refuse le dossier de la
  0.x, dont la désinstallation y effacerait `kyfRev.exe`. Paramètres › À propos signale la 0.x encore installée, avertit si elle
  partage le dossier de cette version, et ouvre la page des applications de Windows pour la retirer ; rien n'est retiré d'office.
- La publication d'une version : `tools/publier-version.ps1` vérifie que l'étiquette, la version et le CHANGELOG concordent, reprend les
  fichiers construits par la CI et publie sous l'identité de la personne qui le lance. `docs/publier-une-version.md` en donne les
  étapes, et le workflow « Étiquette » refuse une étiquette qui ne concorde pas. `docs/guide-utilisateur.md` : le guide de kyfRev.
- Rechercher une mise à jour, dans Paramètres › À propos, seulement à la demande. kyfRev lit dans le dépôt une annonce signée par les
  clés de publication, dit si une version plus récente existe et peut ouvrir sa page ; rien n'est téléchargé ni installé.
  `tools/catalogue/catalogue.cs version` écrit et signe cette annonce. Le jeton GitHub de la 0.x n'est pas repris : le dépôt est public.
- La version portable : `tools/portable.ps1` écrit `kyfRev-<version>-portable.zip`, avec `MesRévisions\Application` et son
  `portable.json`, un `LISEZMOI.txt` et l'empreinte SHA-256 de l'archive. Elle n'écrit rien dans le profil : un mot accepté
  reste en mémoire au lieu d'aller dans le dictionnaire de Windows, et les extensions téléchargées attendent dans ses
  données locales, comme en version installée, au lieu du dossier temporaire.
- Recherche dans le coffre, comme la 0.x. La vue Fiches cherche aussi dans le texte, avec un extrait où les mots sont
  surlignés. Ctrl+K donne, sous les commandes et à partir de deux lettres, les fiches, les passages, les définitions et les
  citations qui contiennent tous les mots, sans tenir compte de la casse, des accents ni des ligatures ; un résultat ouvre
  la fiche, le passage ou la citation. La recherche relit le coffre par son stockage, en clair comme chiffré : aucun index
  n'est écrit, les mots cherchés ne vont jamais au journal, et le verrouillage arrête la recherche en cours puis oublie ce
  qui a été cherché et trouvé. Une fiche ouverte en écriture par un autre programme est cherchée comme les autres, et le
  lecteur d'écran dit quand rien ne correspond.
- Partager une fiche : au clic droit dans la vue « Fiches » et dans le texte, et par le bouton « Partager » de la fiche, sous « ⋯ » quand
  la fenêtre est étroite. Page web d'un seul fichier, images et formules comprises ; PDF au format A4, enregistré directement dans le
  dossier choisi ; Markdown ; Markdown avec ses images (.zip) ; texte brut ; ou presse-papiers, avec la mise en forme. Le contenu est
  préparé comme la lecture, et rien n'y est chargé d'ailleurs. Le fichier créé est donné. Sur un coffre chiffré, la fenêtre dit que ce
  qui sort est en clair, et la fiche copiée ne va ni dans l'historique du presse-papiers ni sur les autres appareils.
- « Enregistrer comme modèle… » : au clic droit d'une fiche ou de son texte, sous le nom proposé, celui de la fiche.
- Importer un dossier de notes (Obsidian, Typora, VS Code…) : un bouton dans la vue « Fiches », le clic droit sur la place libre de la
  liste, et la liste vide. On choisit d'entrer ou non en révision ; le bilan dit les fiches, les images, les liens et ce qui n'a pas été repris.
  Fermer la fenêtre laisse l'import finir : un refus est dit dans la vue, et son bilan attend la prochaine ouverture.
- Rétroliens et aperçu d'une fiche liée, comme dans la 0.x. Dans la vue d'une fiche, en lecture, le panneau « Fiches qui
  mènent ici » suit les passages : chaque fiche, son dossier, le texte autour de son lien, et un clic pour l'ouvrir. Faute
  de place, il s'ouvre par-dessus le texte, depuis le bouton « Rétroliens » ou le menu « ⋯ ». Au survol d'un lien vers une
  fiche, ou quand il reçoit le focus, un aperçu dit son dossier, son titre, ses étiquettes, le début de son texte et son
  étape ; Échap le referme, et un clic dessus ouvre la fiche. Un lien encore masqué par un trou, en révision, n'en montre
  aucun. Seules les fiches qui mènent ici sont lues, rien n'est enregistré, et le tout se relit quand on revient sur la
  fiche : un texte modifié, un renommage ou un déplacement se voient. Un disque devenu inaccessible se dit dans le panneau.
- Les examens arrivent sur « Aujourd'hui » : un examen par dossier (ou pour tout le coffre), avec son compte à rebours, le
  nombre d'éléments actifs et ceux prévus après lui ; « Examen… » en fixe un, « Modifier… » et « Retirer l'examen… » suivent,
  et « Resserrer… » ramène, après confirmation, les échéances avant sa veille. Les lignes se pilotent au clavier : Entrée sur
  un examen ouvre ses actions.
- La charge des 30 prochains jours, depuis le bouton « Charge » d'« Aujourd'hui » : une colonne par jour, les échéances
  connues pleines sous les étapes projetées dessinées, la moyenne, le jour le plus chargé. Un jour choisi montre ses
  révisions ; « Déplacer… » reporte une échéance, sur le jour le moins chargé à trois jours au plus, comme dans la 0.x. À
  l'étroit, les colonnes se rangent sur deux rangées pour rester visables.
- La barre de révision propose « Valider à une date passée… », entre le lendemain de la dernière révision et aujourd'hui : le
  calendrier repart de ce jour-là, et une révision en avance sur ce jour demande confirmation. « Reporter à une date… »
  vient s'ajouter à demain et à dans 3 jours, comme dans la 0.x.
- Un champ de date dans le design system (`DateField`) : une date qui se tape ou se choisit dans un calendrier en français,
  aux couleurs de chaque thème, nommé pour le lecteur d'écran ; hors des jours permis, elle est refusée : le champ se vide,
  dit pourquoi, par écrit et au lecteur d'écran, et aucune action ne part sur la date d'avant.
- Un dialogue refermé rend le focus à ce qui le tenait, et changer de coffre efface tout ce que les vues avaient lu de l'ancien.
- Coffre chiffré, lot 4 : la preuve qu'aucun texte en clair ne reste sur le disque. Sur un coffre chiffré, le menu d'un mot
  propose « Accepter jusqu'à la fermeture de kyfRev », dans le code Markdown, au lieu d'écrire dans le dictionnaire de Windows. Le journal masque tout chemin
  qui entre dans le coffre, et ne nomme plus la citation trouvée. Les moteurs web ne téléversent plus de rapport de plantage,
  et le moteur des extensions ignore à son tour les variables d'environnement `WEBVIEW2_*`. L'aide des exports dit lesquels
  sont en clair. `kyfrev-coffre` gagne `changer-mot-de-passe` et `cle-de-recuperation`, sur un coffre fermé. `docs/chiffrement.md`
  écrit le modèle de menace.
- Coffre chiffré, lot 3 : « Chiffrer ce coffre… », dans Paramètres › Données, pour un coffre en clair. Une page en trois
  étapes : le mot de passe, deux fois ; la clé de récupération, montrée une seule fois avant la conversion ; puis la
  conversion, coffre fermé, vers un nouveau dossier voisin (« Coffre chiffré »), avec les fichiers écrits puis relus.
  Le coffre en clair n'est pas touché, et c'est à l'utilisateur de le retirer. « Déchiffrer vers un dossier… », dans la
  carte Chiffrement, fait le chemin inverse, dans le dossier choisi. La conversion de `kyfrev-coffre` passe dans
  `KyfRev.Conversion`, avec sa progression et un chiffrement préparé en deux temps ; `kyfrev-coffre verifier` lit aussi
  un coffre chiffré, avec son mot de passe ou sa clé de récupération, sans rien écrire.
- Coffre chiffré, lot 3 : la carte Chiffrement, dans Paramètres › Données, pour un coffre chiffré. « Changer le mot de
  passe… » ne réécrit aucune fiche : seule l'enveloppe de la clé change, et la clé de récupération comme la clé retenue
  restent valables. « Créer une nouvelle clé de récupération… » la prépare sans rien écrire et la montre une seule fois :
  elle ne remplace l'ancienne qu'une fois rangée et enregistrée ; annulée, ou interrompue par un verrouillage, elle ne
  change rien. Enregistrée, l'ancienne n'ouvre plus le coffre, mais les sauvegardes et les copies faites avant s'ouvrent
  encore avec elle. « Se souvenir sur cet ordinateur » se coche (avec le mot de passe) ou se décoche. Chaque fenêtre
  accepte aussi la clé de récupération, quand le mot de passe est perdu. « Verrouillage automatique » se règle : 5, 15,
  30 minutes, une heure ou jamais ; le réglage est dans le coffre (`verrouillage.apresMinutes` de `.suivi/coffre.json`,
  écrit seulement s'il diffère des 15 minutes par défaut), et le verrouillage de lui-même le suit sans relire le coffre.
  « Verrouiller maintenant » fait comme Ctrl+Maj+L. La clé copiée ne va ni dans l'historique du presse-papiers ni sur les
  autres appareils. Un mot de passe changé pendant un verrouillage se dit à la prochaine lecture de ce coffre.
- L'installateur livre `vcruntime140.dll` à côté de l'application : sur un poste sans le Redistribuable Visual C++, la
  bibliothèque de chiffrement ne se chargeait pas, et aucun coffre chiffré ne pouvait se créer ni s'ouvrir.
- Les dialogues donnent le focus à leur premier champ, puis à leurs boutons : « Annuler » ne passe plus devant. Entrée
  sur une case à cocher choisit le bouton par défaut au lieu de la cocher ; Espace la coche.
- Coffre chiffré, lot 3 : le coffre chiffré se verrouille. Ctrl+Maj+L (ou « Verrouiller le coffre chiffré » dans la
  recherche) le fait à la demande ; il se verrouille de lui-même après 15 minutes sans rien toucher dans toute la session
  de Windows, ce qui se tape dans le texte mis en forme compris, et dès que Windows se verrouille ou que le poste se met en
  veille, même derrière l'écran de déverrouillage d'un autre coffre ; un départ pendant une ouverture reste dû. Ce qui
  s'écrit s'enregistre d'abord : le texte de la fiche (le texte mis en forme compris, jusqu'à sa dernière frappe), le
  commentaire ou la définition en cours, un schéma (jusqu'au champ qu'on n'a pas quitté), un dessin, une formule ou un
  lien en cours d'insertion, une définition en cours de modification (abandonnée si elle ne peut pas l'être) ; une
  séance en cours se garde pour être reprise.
  Si ce qui s'écrit n'a pas pu l'être, le coffre reste ouvert. Ce qui n'est qu'un formulaire (le titre d'une nouvelle
  fiche, un renommage, les réglages non enregistrés, la réponse d'une sélection guidée) est abandonné. Puis l'écran de
  déverrouillage remplace les vues, le coffre se ferme et sa clé est effacée, avec son index en clair, et chaque vue
  oublie ce qu'elle avait lu (listes, aperçus, définitions, corbeille, réglages, journal et pages des extensions, dessins
  des schémas). Seul son mot de passe ou sa clé de récupération le rouvre : la clé retenue sur ce poste ne sert qu'au
  démarrage, et plus à ce coffre une fois verrouillé, jusqu'à ce qu'on le déverrouille.
- Coffre chiffré, lot 3 : l'application ouvre un coffre chiffré. Au démarrage, depuis l'accueil ou depuis Paramètres ›
  Données, il attend son mot de passe sur un écran de déverrouillage, sans menu ni recherche : rien de lui n'est lu
  avant. Perdu, sa clé de récupération l'ouvre. « Se souvenir sur cet ordinateur », décoché par défaut, laisse Windows
  garder sa clé pour la session : le coffre s'ouvre ensuite sans rien demander, sur ce poste et dans ce dossier
  seulement, et une clé qui ne l'ouvre plus est oubliée. Fermé, le coffre efface la copie de sa clé. Un autre coffre peut
  être ouvert à la place, ou celui qui restait ouvert retrouvé.
- Coffre chiffré, lot 2 : la session du coffre, ses sauvegardes et son analyse passent par une couche de stockage. Sur un
  coffre chiffré, chaque fichier devient un objet chiffré et l'index chiffré tient les chemins et les dossiers : rien en
  clair sur le disque, pas même un fichier temporaire. Ses sauvegardes restent chiffrées, se restaurent en un coffre
  chiffré et rendent une fiche manquante. Les essais de la session, dont les treize scénarios comparés à la 0.x, tournent
  sur les deux stockages.
- Coffre chiffré : une conversion coupée à n'importe quelle écriture laisse la source intacte et aucune destination. Elle
  n'efface que son propre dossier temporaire, celui qu'elle a créé et trouvé vide ; le reste d'une autre conversion,
  jamais. Tant qu'un dossier qui porte le nom exact d'un dossier temporaire de la destination est à côté d'elle, marqué ou
  non, la conversion refuse sans rien écrire, le nomme et demande de le retirer à la main. Une source qui porte le
  marqueur d'une conversion, ou dont un dossier parent le porte, est refusée, par une jonction, un nom court 8.3 ou un
  lecteur substitué sur ce dossier. Un dossier temporaire qui ne s'efface qu'en partie reste, et le message le nomme.
- Coffre chiffré : la session relit l'index une fois le verrou pris, et ne perd plus ce qu'un autre processus a écrit
  entre-temps. Un effacement définitif qui ne peut pas retirer un objet va jusqu'au bout, puis nomme ce qui est resté ;
  les sauvegardes ne recopient que les objets que l'index nomme, un seul par objet, quelle que soit la casse de leur nom.
  Un objet manquant n'empêche plus la sauvegarde, ni la restauration des autres fiches.
- Lecture : un terme défini dans une fiche se marque dans toutes les fiches qui le contiennent, d'un pointillé discret, distinct
  de celui d'une définition posée à sa place. Il se trouve en mot entier, sans tenir compte des majuscules, au singulier ou au
  pluriel, une fois par partie, ni dans un titre, ni dans du code, ni dans un lien. Le survol montre sa définition ; un clic
  ou le clic droit ouvre sa fiche sur elle, ou cesse de le marquer. Rien n'est écrit dans les fiches, et rien ne se marque en
  révision, où le mot donnerait la réponse. Le réglage est dans Paramètres › Général, et chaque définition a sa case dans
  l'onglet Définitions, pour un mot trop courant (champ `partout` de la définition, écrit seulement quand il vaut faux).
- Extensions : le catalogue signé. « Voir le catalogue », dans Paramètres › Modules et extensions, lit à la demande le
  catalogue publié dans le dépôt, et ne le prend que si sa signature (ECDSA P-256) est bonne, par une clé que
  l'application connaît, et si son numéro n'est pas plus ancien que le dernier vu. Chaque fichier d'une extension est
  vérifié par sa taille et son empreinte SHA-256 avant l'installation, qui montre ce qu'elle demande. La clé privée reste
  sur le poste de la personne qui publie ; `tools/catalogue/catalogue.cs` la crée, signe et vérifie
  (`docs/extensions/catalogue.md`). L'application connaît les clés publiques `kyfrev-1` et `kyfrev-2` (la seconde est celle
  de secours).
- Écrire : un onglet « Tableau » apparaît dans le ruban quand le curseur est dans un tableau, et disparaît quand il en sort.
  Il règle l'en-tête (première ligne, première colonne, ou les deux), la dernière ligne qui ressort (une synthèse, un total),
  les bandes (lignes ou colonnes, qui suivent l'en-tête), les traits (tous, horizontaux, verticaux, contour, sous l'en-tête
  ou aucun), le thème (Sobre, Forêt, Ambre, Ardoise, Prune, Encre, lisibles en clair comme en sombre) et la largeur (pleine
  page par défaut, ou ajustée au contenu). Pour la colonne du curseur : son alignement, la cacher en révision (ses cases deviennent des
  trous, l'en-tête reste lisible) et trier les lignes de A à Z puis de Z à A. Il reprend aussi l'ajout et le retrait des
  lignes et des colonnes. L'apparence s'écrit dans une seule ligne au-dessus du tableau, `<!-- kyfrev tableau … -->`, que
  GitHub, Obsidian et VS Code n'affichent pas ; un tableau sans cette ligne garde son apparence, et la lecture, l'aperçu,
  la révision et l'éditeur dessinent la même chose. Les flèches passent d'une case à l'autre, ↑ et ↓ comprises, sans jamais
  poser le curseur entre deux cases. Un tableau prend toute la largeur du texte (« Ajustée au contenu » reste un choix), et
  ses colonnes gardent leurs mots entiers tant qu'il le permet, à l'écriture comme en lecture.
- Coffre chiffré : `kyfrev-coffre chiffrer` et `dechiffrer` convertissent un coffre vers un nouveau dossier, la source
  intacte. Chaque fichier est relu et vérifié par son SHA-256, et rien n'est écrit si un seul ne correspond pas. Le
  coffre chiffré ne garde aucun nom en clair : des objets opaques et un index chiffré. La clé de récupération s'affiche
  une seule fois.
- Coffre chiffré, lot 1 : le noyau (`KyfRev.Infrastructure.Crypto`, sans écran pour l'instant). Une clé de données de
  256 bits par coffre, enveloppée en AES-256-GCM par la clé du mot de passe (Argon2id par libsodium, réglé sur le poste,
  64 Mio et 3 passes au moins ; PBKDF2-HMAC-SHA256 en option) et par une clé de récupération en 14 groupes base32 qui
  refuse les fautes de frappe. Chaque fichier en AES-256-GCM, nonce neuf à chaque écriture, lié au coffre et à son
  identifiant. La clé peut être retenue par Windows pour la session (DPAPI). Formats décrits dans `docs/chiffrement.md`.
- Fenêtre : l'application dessine sa barre de titre, aux couleurs du thème, avec le nom, la recherche (Ctrl+K), le thème clair
  ou sombre en un clic, les raccourcis clavier et les boutons de la fenêtre. Windows garde le déplacement, le redimensionnement,
  son menu et ses dispositions sur « Agrandir ».
- Recherche (Ctrl+K) : on tape directement dans la barre de titre, et la liste des commandes s'ouvre juste dessous, comme un
  menu : un clic à côté la ferme. En plein écran, la barre revient le temps d'une recherche.
- Clic droit, avec les actions rapides en tête du menu : texte d'une fiche et passages (« Écouter d'ici » compris), lignes
  d'« Aujourd'hui », fiches archivées, définitions, lignes de « Santé du coffre », champs de texte et éditeurs, dont les
  corrections restent dans le menu.
- Suppression définitive : dans « Éléments supprimés », chaque élément peut être effacé pour de bon, après confirmation.
- Vue « Fiches » : clic droit sur les fiches (ouvrir, réviser, modifier, renommer, étiquettes, déplacer, archiver, supprimer)
  et sur les dossiers (nouvelle fiche, nouveau dossier, renommer, déplacer, supprimer). Une suppression peut aussi être
  définitive, en le cochant.
- Vue « Fiches » : une vraie arborescence, avec des dossiers dans les dossiers, qui se plient et se déplient, y compris les
  dossiers vides ; un avertissement au-delà de trois sous-dossiers.
- Extensions : elles s'installent depuis un dossier, s'activent et se retirent dans « Modules et extensions », après avoir montré
  ce qu'elles demandent ; celles de la 0.x sont reprises au premier lancement. Leur code tourne à part, sans réseau. Leur vue a son
  entrée dans le menu et s'affiche en éléments natifs : ni style, ni lien, ni image ne passent.
- Extensions, contrat 2 : une extension peut déclarer son icône et un compteur pour son entrée du menu, des commandes dans la
  recherche (Ctrl+K), des entrées au clic droit des fiches et des dossiers, et un encart sur « Aujourd'hui ». Sa vue gagne les
  formulaires (les champs partent ensemble à l'envoi) et les barres de progression. L'installation montre chaque permission sur sa
  ligne, avec son poids : une alerte pour celles qui voient le contenu des fiches, une alerte rouge pour l'écriture, et une mise à
  jour marque celles qui sont nouvelles. Chaque permission se retire ensuite d'une case, et le reste après une mise à jour. Les
  types de l'objet `kyfrev` sont publiés dans `docs/extensions/kyfrev.d.ts`. Les extensions de la 0.x fonctionnent sans changement.
- Extensions : leurs blocs se dessinent dans les fiches, en lecture, en révision et dans l'aperçu, en éléments natifs comme leurs
  vues ; un bouton d'un bloc passe par l'extension, puis le bloc se redessine. Dans l'éditeur, le bloc s'affiche en image, et son
  langage se choisit dans la liste. Une extension qui ne répond pas laisse le bloc lisible, sous sa forme de texte, avec la raison.
- Extensions : la sélection guidée. Une extension demande un texte dans une fiche (une question, puis sa réponse) : une barre montre
  sa consigne au-dessus de la fiche, et l'on prend la sélection, l'écrit à la main s'il n'y est pas, passe ou termine ; le temps ne
  court pas pendant qu'on répond. Elle peut aussi ouvrir une fiche à un passage, et ajouter ses entrées au clic droit d'un texte
  sélectionné, avec la permission « selection ».
- Extension Quiz, version 2 (dossier `extensions/quiz`) : on crée un quiz depuis son menu, Ctrl+K ou le clic droit d'une fiche, puis
  on prend chaque question et sa réponse dans la fiche, à la chaîne, ou on les écrit à la main. Un texte sélectionné en lecture
  s'ajoute au quiz par le clic droit. En partie, les questions ratées reviennent en premier, « Voir dans la fiche » rouvre le
  passage d'origine, et le menu comme « Aujourd'hui » disent combien sont à revoir. Les blocs ` ```quiz ` restent lisibles et
  deviennent des quiz en un clic ; le score de la version 1 est gardé.
- Extension Chronologie, version 2 (dossier `extensions/chronologie`) : des frises nommées. Un texte sélectionné s'y ajoute par le
  clic droit, sa date déjà proposée ; le clic droit d'une fiche en extrait les dates, à cocher. Les dates se rangent d'elles-mêmes,
  avant J.-C. comprises, chacune rouvre son passage, et « Remettre dans l'ordre » en fait un jeu. Sur « Aujourd'hui », « Ce
  jour-là » rappelle un événement d'un jour comme celui-ci. Les blocs ` ```chronologie ` restent lisibles et font une frise en un
  clic.
- Extension Vocabulaire, version 2 (dossier `extensions/vocabulaire`) : un carnet par langue. Un mot sélectionné s'y ajoute par le
  clic droit, sa traduction demandée et sa phrase d'origine gardée. Les mots reviennent à J1, J3, J7, J14 et J30, comme les fiches,
  un mot raté le lendemain ; la réponse se dévoile ou s'écrit (sans compter casse, accents ni parenthèses), dans un sens ou dans
  l'autre. Le menu et « Aujourd'hui » comptent les mots à revoir. Les mots des blocs ` ```vocabulaire ` entrent dans un carnet en
  un clic, et les résultats de la version 1 sont gardés.
- Extension Bilan du coffre, version 2 (dossier `extensions/bilan`) : il aide à corriger, plus seulement à constater. Chaque fiche
  à étoffer, sans étiquette ou sans intertitre s'ouvre d'un clic ; une étiquette s'ajoute sur place ; une fiche peut être ignorée,
  puis reprise. Le bilan de chaque semaine est gardé pour en montrer l'évolution, et « Aujourd'hui » dit combien de fiches sont à
  étoffer. Il change des étiquettes, jamais le texte.
- Extensions, pour en écrire : « Créer une extension… » (Paramètres, « Modules et extensions ») crée un dossier prêt à modifier,
  au contrat 2, avec un script d'exemple, les types de l'objet `kyfrev` pour l'éditeur et un mode d'emploi, puis l'installe après
  confirmation. Le mode développeur, retenu sur ce poste, montre sous chaque extension le dossier d'où elle vient, « Recharger »,
  qui reprend ses fichiers (une permission nouvelle passe par la confirmation), et ses vingt dernières erreurs. Le guide est
  dans `docs/extensions/guide.md`.
- Extensions : avec la permission « fiches:creation », une extension crée des fiches (titre, dossier, texte, étiquettes) et change
  leurs étiquettes ; avec « fiches:ecriture », elle remplace leur texte, l'en-tête gardé. Aucune ne peut supprimer une fiche.
  Chaque texte remplacé reste dans les versions de la fiche, d'où il se remet, et chaque écriture est notée au journal de
  l'extension, dans le coffre : la carte « Extensions » montre les trente dernières. Une extension écrit au plus soixante fois
  par minute.
- Schéma réseau : le switch de cœur et le switch de distribution rejoignent la bibliothèque, avec leur icône.
- Écrire : tous les dessins passent par le même éditeur, après le choix du modèle dans la galerie : les SmartArt en liste, la carte
  mentale sur plusieurs niveaux, les schémas Mermaid en liste, les graphiques en tableau de valeurs. Tout dessin inséré depuis la
  galerie se rouvre pour être modifié et peut changer de modèle ; un schéma écrit ou retouché à la main reste dans son code.
- Écrire : un vrai éditeur d'organigramme. Les éléments se composent dans une liste, sur autant de niveaux qu'il faut, et un
  élément peut en avoir sous lui sans toucher aux autres ; le dessin suit la frappe, et un clic sur une boîte la choisit.
  Le bloc reste du texte lisible partout : une ligne par élément, décalée de deux espaces par niveau.
- Écrire : clic droit sur un schéma, un graphique ou un SmartArt pour le modifier, voir son code ou le supprimer.
- Écrire : la feuille se détache du fond, comme dans un traitement de texte, dans les deux thèmes.
- Module Schémas réseau : la vue et l'éditeur de topologie de la 0.x (équipements, ports, câbles, VLAN, plan d'adressage,
  exports et import), dans un îlot du moteur web. Il s'active par coffre dans Paramètres, onglet « Modules et extensions ».
- Un bloc ` ```reseau ` se dessine dans les fiches, en lecture comme en écriture. Il s'insère depuis le ruban (Insertion, Réseau),
  et un double clic ou « Modifier » ouvre l'éditeur, qui revient à la fiche une fois fermé.
- Vue « Fiches » : glisser-déposer d'une fiche ou d'un dossier vers un autre dossier, avec un défilement automatique près
  du haut et du bas de la liste.
- Module Citations : la vue « Citations » (recherche, étiquettes, tri, ajout, modification, corbeille), la citation du jour
  sur « Aujourd'hui », cherchée sur Wikiquote si ce réglage est activé, l'onglet « Modules et extensions » de « Paramètres » pour
  l'activer sans redémarrer, et, dans l'onglet « Données », les citations supprimées et leur export.
- Vue « Paramètres », onglet « Général » : le thème, la taille de l'interface, le confort de lecture des fiches (largeur,
  taille du texte, interligne, police), les animations, le contraste élevé, les petits
  boutons agrandis, la voix et la vitesse de lecture. Ces réglages sont retenus sur l'ordinateur, hors du coffre, et le zoom
  réglé au clavier aussi.
- Vue « Paramètres » : elle passe en onglets par thème. « Révisions » reprend la séquence et les rappels ; « Données »
  regroupe le coffre, les sauvegardes, les éléments supprimés et les exports ; « À propos » dit la version, le mode, le coffre
  et la licence.
- Les listes de choix suivent le thème, y compris le thème sombre.
- Vue « Santé du coffre », comme dans la 0.x : chaque problème attend une décision et rien n'est réparé sans vous. Fiches
  manquantes à restaurer depuis une sauvegarde, fichiers en double, fichiers non suivis, liens cassés, passages à vérifier,
  et le diagnostic à copier pour un signalement.
- Vue « Statistiques », comme dans la 0.x : la part des révisions faites à l'heure, les révisions validées, les jours
  actifs, la série en cours et son record, le calendrier d'activité sur 52 semaines, puis le détail par mois et par dossier.
  Rien n'y est enregistré : tout vient de l'historique du suivi.
- L'installation dépose la licence de kyfRev, les avis de tiers, ceux des paquets NuGet publiés (runtime .NET compris) et les
  licences des polices dans le dossier `licences` de l'application ; la désinstallation les retire avec elle.
- La fenêtre d'insertion d'une formule montre son aperçu pendant la saisie, et propose des exemples à reprendre.
- Les images SVG d'une fiche s'affichent en lecture, comme images : aucun script ni aucune adresse qu'elles contiennent n'agit.
- Changer la place d'un passage depuis son menu, même perdu : on sélectionne le nouveau texte, puis on garde sa progression
  ou on repart de J0. La corbeille de la fiche est au bas du volet des passages, d'où tout se restaure.
- Le code d'une fiche est coloré en lecture, selon son langage, avec les couleurs du thème : C#, C et C++, CSS, HTML, Java,
  JavaScript et TypeScript, JSON, PHP, PowerShell, Python, SQL, TeX, Visual Basic, XML et les différences de fichiers.
- Écouter une fiche : le bouton « Écouter » de la lecture fait lire la fiche par les voix de Windows, hors ligne, bloc par
  bloc. Le bloc lu ressort et vient au milieu de la vue. Pause, bloc voisin, vitesse et voix se règlent pendant la lecture.
  Une formule et une image sont nommées, le code et les dessins sont passés. Pendant une révision à trous, la voix se tait :
  elle dirait ce qui est masqué.
- Vue « Paramètres », première partie : la séquence des étapes, le rappel actif et les rappels de consolidation. La vue
  montre aussitôt les dates que donne la séquence saisie, et dit avant l'enregistrement que les cycles en cours gardent
  leur calendrier. Ce qui ne se lit pas ou que le coffre refuse est expliqué, et la saisie reste.
- Vue « Définitions » : le glossaire du coffre, par dossier, avec une recherche qui ignore les accents et la casse, sur le
  terme comme sur l'explication. Chaque définition dit d'où elle vient et quand elle revient en révision, se modifie sur
  place, et « Voir dans la fiche » ouvre la fiche sur le passage. Une position à vérifier ou un passage perdu est signalé.
- Historique d'une fiche : le bouton « Historique » du ruban montre chaque version en face du texte actuel, ce qui diffère
  marqué d'une couleur et d'un signe, et permet de la remettre. Le texte actuel est d'abord gardé : rien n'est jamais
  effacé. Quand une fiche a changé sur le disque, « Comparer » montre les deux versions avant de trancher.
- Fiche en révision : le bouton « Réviser », ou une fiche ouverte depuis Aujourd'hui ou une séance. Avec le rappel actif,
  ses passages et son gras sont masqués jusqu'au clic, ou jusqu'à Entrée, pour se les rappeler avant de les relire. Le trou
  garde la largeur du texte, le volet tait aussi ce qui est masqué, et « Tout afficher » ou « Remasquer » le permettent d'un
  coup.
- Galerie de l'onglet Insertion, comme celle d'Office : des catégories, une vignette par modèle, un aperçu qui suit le
  texte saisi. 17 SmartArt que kyfRev dessine lui-même, en un bloc de code lisible partout (`smartart cycle`, puis un
  élément par ligne). 9 schémas et 6 graphiques en Mermaid. Un SmartArt se rouvre dans la galerie par « Modifier… ».
- Les schémas et les graphiques Mermaid se dessinent enfin, en lecture et à l'écriture, avec les couleurs du thème, dans
  une page cachée fermée, sans accès au coffre. Un dessin n'est qu'une image : aucun lien ni script n'y agit. Ce qui ne
  se dessine pas se lit en code.
- Mise en forme étendue : couleur et taille du texte, alignement (gauche, centre, droite, justifié) et listes de
  tâches, à la manière d'un traitement de texte. Ctrl+L, Ctrl+R et Ctrl+J alignent. Une tâche se coche à sa place, et
  « [ ] » suivi d'une espace en crée une. Une couleur choisie reste lisible dans tous les thèmes : sa teinte reste, sa
  clarté s'adapte, et le contraste élevé la remplace par celle du système. Les fiches restent en Markdown : couleur et
  taille s'écrivent `<span style="…">`, l'alignement `<div align="…">`, les tâches `- [ ]`. Seules ces formes exactes
  sont reconnues, tout autre HTML reste du texte. kyfRev 0.8.0 les affiche comme du texte, sans rien perdre.
- Écriture d'une fiche : le bouton « Écrire » ou Ctrl+E ouvre le texte mis en forme, qui se modifie
  directement à sa place, comme dans un traitement de texte. Le bouton « Afficher le Markdown » ouvre le code
  à gauche et son rendu à droite. Ce que l'on ne touche pas reste identique à l'octet dans le fichier. Un ruban
  à la manière d'Office accompagne les deux. L'onglet Accueil met en forme (gras, italique, souligné, barré,
  exposant, indice, casse, titres, listes), l'onglet Insertion ajoute un tableau à la taille choisie, un bloc
  de code avec son langage, un lien, des images, une formule ou une ligne. Le texte s'enregistre 1,5 s après
  la dernière frappe, et aussi en quittant l'écriture ou en fermant la fenêtre. Si la fiche change sur le
  disque, rien n'est écrit et aucune version n'est perdue : on choisit celle à garder, l'autre va dans
  l'historique. `[[` propose les autres fiches et écrit un lien ordinaire. Les images se collent, se déposent
  ou se choisissent. Le correcteur de Windows souligne les fautes et propose ses corrections au clic droit.
- Surlignage dans le texte : les passages paraissent en ambre et les définitions en pointillé vert, à leur
  place, même si la fiche a changé. On sélectionne du texte, puis la touche H surligne, et le clic droit
  propose Annoter et Définir. Un passage dont le texte a changé se confirme ou se garde sans position.
  Pendant un rappel, un passage surligné compte comme à revoir.
- Lecture native d'une fiche : le Markdown s'affiche enfin mis en forme, dans la fiche et dans son aperçu,
  avec ses titres, listes, citations, tableaux, formules, notes, liens et images du coffre. La fiche se
  lit en trois volets : son plan, son texte et ses passages. Quand la fenêtre rétrécit, le plan puis les
  passages se replient et s'ouvrent à la demande par-dessus le texte, avec les mêmes boutons. Un lien
  mène à une autre fiche ou au navigateur du système, sans jamais charger quoi que ce soit du web. Une
  fiche de 20 000 mots paraît aussitôt : son début d'abord, la suite juste après.
- Moteur de rendu des fiches (`KyfRev.Rendering`) : il transforme le
  Markdown en un arbre de contenu, en tire le texte affiché et y retrouve les passages. Il reproduit à
  l'identique le texte, les positions et le ré-ancrage de la version 0.x sur les 230 documents et les
  116 modifications du corpus d'ancrage, et sur 1 149 cas limites calculés par la 0.x elle-même.
- Vue « Fiches » : toutes les fiches du coffre, par dossier, à chercher par titre ou étiquette, à filtrer
  par dossier et par état, et à trier. La fiche choisie s'affiche à côté de la liste quand la place le
  permet ; sinon, un clic l'ouvre. « Nouvelle fiche » la crée dans un dossier, existant ou nouveau, vide
  ou d'après un modèle, puis l'ouvre.
- Vue « Archives », comme dans la version 0.x : les fiches archivées, avec leur état de rappel, leurs
  cycles terminés et leur dernier rappel. On les cherche par titre ou étiquette, on les filtre par
  dossier, état de rappel, date d'archivage et nombre de cycles, et on les trie. Une fiche peut y être
  relue, exclue des rappels ou réincluse, et remise en révision ; rien n'y est supprimé. Sur une
  fenêtre étroite, les filtres se replient derrière un bouton, et ceux qui sont choisis restent
  visibles en étiquettes.
- Icône de kyfRev : un éventail de fiches du vert à l'ambre, sur l'exécutable, ses fenêtres et
  raccourcis, et l'installateur, dont l'assistant a aussi ses images. Elle reste nette de 16 à
  256 px et sur les fonds clairs comme sombres.
- Installateur Inno Setup 6 (`tools/installer.ps1`), avec l'application autonome : rien à
  installer d'autre, pas même le runtime .NET. Sans droits administrateur, il installe kyfRev
  pour l'utilisateur en cours (`%LOCALAPPDATA%\Programs\kyfRev`) ou, au choix, pour tous. Il
  propose les raccourcis dans le menu Démarrer et sur le Bureau, et l'emplacement des fiches de
  chaque personne (Documents ou AppData). Son accueil donne la version et sa date de
  publication. Comme celui de la version 0.x, il met à jour sur place en gardant les choix de la
  première installation et refuse de remplacer une version plus récente (code de sortie 7). Il
  attend que kyfRev soit fermé, et sa désinstallation ne touche à aucun coffre ni réglage. En
  installation silencieuse, `/COFFRE=documents|donnees` et `/NOICONS` fixent ces choix.
  L'intégration continue construit l'installateur et l'essaie à chaque envoi : installation,
  lancement, mise à jour, retour en arrière refusé, désinstallation.
- Séance d'étude, repensée : « Commencer (N) » sur la liste du jour (en retard, puis
  aujourd'hui, filtrée et triée), la progression visible (« Séance : 5 / 12 »), « Passer » tant
  que rien n'a été fait puis « Suivant » (Ctrl+→), « Terminer la séance », et le mode révision
  plein écran (F11, Échap pour en sortir). La séance est gardée sur ce poste à chaque pas :
  quittée ou interrompue, elle se reprend le même jour (« Reprendre la séance (3 restants) »).
  Le bilan de fin donne la durée, les éléments faits, reportés et restants. Au style Veillée, la
  progression occupe toute la largeur en haut de la page, et les boutons passent sous elle sur
  fenêtre étroite.
- Journal de diagnostic `kyfRev.log`, comme celui de la version 0.x : il s'allonge d'un démarrage
  à l'autre (chaque démarrage marqué, avec la version, le mode et le système), consigne les
  arrêts inattendus et les erreurs des tâches de fond, et devient `kyfRev.precedent.log`
  au-delà de 1 Mo : deux fichiers au plus. Comme le prévoit le plan, la rotation se fait aussi en
  cours d'exécution, et le dossier du profil de l'utilisateur y est masqué (`%USERPROFILE%`).
  Installé, il est rangé dans `%LOCALAPPDATA%\kyfRev\v1`, à part de celui de la 0.x.
- Réponse aux rappels de consolidation, comme dans la version 0.x : une fiche dont le rappel
  attend sa réponse propose « Fiche connue », « Certains points sont à revoir » (les passages à
  revoir se remettent à J0, et il en faut au moins un) ou « Fiche à revoir entièrement… », avec
  confirmation. Rien n'est enregistré tant qu'aucune réponse n'est choisie : quitter la fiche ne
  vaut pas réponse. Surligner un nouveau passage viendra avec la lecture native.
- Fiche et passage en révision, au centre de la page, sur 720 px au plus, avec la barre de révision
  toujours visible en bas : la frise des étapes, l'étape attendue, « Reporter » (à demain ou de
  3 jours), les autres actions et « Valider ». Ouverts d'un clic (ou d'Entrée) depuis la vue « Aujourd'hui »,
  comme dans la version 0.x. La barre de révision montre l'étape attendue et son échéance, la
  frise des étapes du cycle, « Valider la révision » (Ctrl+Entrée), une confirmation avant une
  révision en avance, le report à demain ou de 3 jours, « Recommencer à J0… » et « Archiver… »
  avec confirmation ; un élément archivé se remet en révision, une fiche archivée s'exclut des
  rappels ou y revient. Un passage est une carte mémoire : l'explication d'une définition reste
  cachée jusqu'à ce qu'on la demande ; avec le rappel actif, le passage aussi, remplacé par un
  trou dans le texte qui l'entoure, son commentaire servant d'indice. « Voir dans la fiche » et
  « Retour » ramènent d'où l'on vient. Le texte d'une fiche est encore montré tel qu'il est
  écrit : son rendu natif vient avec la lecture native.
- Vue « Aujourd'hui », au style Veillée : le résumé du jour (ce qu'il y a à réviser, en retard,
  aujourd'hui, en rappel, et de quoi commencer la séance) puis la liste, en retard d'abord, puis
  aujourd'hui, les rappels de consolidation et les sept jours à venir, qui ne sont plus repliés
  d'emblée. À côté de la liste si la page fait au moins 880 px, à sa suite sinon : les échéances
  des sept prochains jours, les révisions validées ces sept derniers jours et les encarts des
  modules, ancrés en bas. Ces cartes n'apparaissent que si elles ont quelque chose à montrer. À
  partir de 1 550 px de page, la ligne choisie se lit dans un aperçu (son texte, les étapes de son
  cycle, ce qui a été révisé), sans rien dévoiler d'un passage caché ou d'une définition : un clic
  choisit la ligne, un double clic ou Entrée l'ouvre. À partir de 2 150 px, la liste se partage en
  deux cartes et les échéances portent sur 14 jours.
  Chaque ligne montre la nature de l'élément (fiche, passage, définition), son dossier, ses
  étiquettes, son cycle, sa dernière révision, son étape et son retard ; avec le rappel actif, un
  passage reste caché et seul son commentaire sert d'indice. Filtre (tout, fiches, passages), tri
  (échéance, étape J, nombre de cycles, dernière révision, titre) dans un menu, avertissements de
  « Santé du coffre » et de rappels en souffrance, états vides. Sous 600 px, la liste passe avant
  le reste : le tri se réduit à son icône, le pied de liste disparaît, le retard passe sous le
  titre. Les groupes se replient à la souris ou au clavier (Entrée, Espace),
  le focus restant sur l'en-tête. La vue est relue à chaque ouverture ; sa liste est
  virtualisée : 2 000 fiches en retard s'affichent en moins de 150 ms, calcul non compris.
- Ouverture du coffre au démarrage et accueil, comme dans la version 0.x : le coffre du mode
  portable (`portable.json`), sinon le dernier ouvert, sinon celui que prévoit le mode installé
  (`installation.json` : Documents ou données d'application). Sans coffre ouvert, l'accueil
  propose de créer le coffre prévu (ou, en mode installé, d'en reprendre un existant), ou de
  choisir un dossier pour créer ou ouvrir un coffre ; un coffre qui n'a pas pu être ouvert y est
  signalé. Le menu et les vues n'apparaissent qu'avec un coffre ouvert.
- Reprise de la version 0.x installée : son dernier coffre ouvert
  (`%LOCALAPPDATA%\kyfRev\config-locale.json`) est rouvert au premier lancement, sans que ce
  fichier soit jamais modifié ; kyfRev retient désormais le sien dans `%LOCALAPPDATA%\kyfRev\v1`.
- Tableau de bord et archives, identiques à la version 0.x (treizième scénario comparé,
  50 opérations) : retards du plus ancien au plus récent, révisions du jour (fiches d'abord),
  rappels en attente, les sept jours à venir, charge des 30 jours (échéances connues et étapes
  projetées), examens, prochaine échéance, compteurs et problèmes de « Santé du coffre » ;
  archives avec l'état des rappels (au repos, éligible, en attente, exclue) et le dernier rappel.
  La journée est préparée de nouveau si l'application est restée ouverte après minuit. Sur un
  coffre de 2 000 fiches, le calcul prend moins de 150 ms.
- Coquille de l'application (`KyfRev.Presentation.Wpf`, `KyfRev.App`) : menu latéral dans
  l'ordre de la 0.x (Aujourd'hui, Fiches, Définitions, Archives, Statistiques, modules actifs ;
  Santé du coffre et Paramètres en bas), recherche de commandes (Ctrl+K, sans tenir compte des
  accents), aide des raccourcis (F1), mode concentration (Ctrl+Maj+F), zoom de 80 à 200 %
  (Ctrl+plus, Ctrl+moins, Ctrl+0), Ctrl+1 à Ctrl+9 pour les vues. Navigation complète au
  clavier, focus toujours visible, focus rendu à sa place à la fermeture de la recherche. Les
  vues encore à porter présentent ce qu'elles feront.
- Coquille adaptative, du téléphone à l'écran large : le menu suit la largeur de la fenêtre
  (divisée par le zoom). Sous 600 px, les trois premières vues en onglets en bas et les autres
  sous « Plus », la recherche et l'aide en haut ; de 600 à 1 399 px, une colonne d'icônes
  libellées ; à partir de 1 400 px, la barre latérale. Rien ne défile horizontalement : les
  largeurs fixes des vues deviennent des maximums, et un dialogue trop haut fait défiler son
  contenu entre son titre et ses boutons.
- Apparence : le thème suit Windows (barre de titre comprise) ou le choix de l'utilisateur ; le
  contraste élevé et la réduction des animations de Windows s'appliquent sans redémarrage
  (`KyfRev.Infrastructure.Windows`).
- Galerie des composants dans l'application (`kyfRev --galerie`), et captures de la coquille.
- Accessibilité vérifiée par les règles automatiques d'Accessibility Insights (Axe.Windows) sur
  l'application lancée : chaque vue, l'aide et la recherche, en clair et en sombre, sans erreur.
  Les composants se présentent aux lecteurs d'écran (dialogue, notification annoncée, pastille,
  état vide, squelette) ; les icônes décoratives sont ignorées.
- Design system (`KyfRev.DesignSystem`, `docs/design-system.md`) à l'identité « Veillée »,
  choisie parmi plusieurs propositions : vert forêt et ambre, thème clair « Jour » teinté de
  sauge, thème sombre « Veillée » chaud, et contraste élevé de Windows ; 38 rôles de couleur.
  Polices Atkinson Hyperlegible Next et Mono, conçues pour se lire sans effort, livrées avec
  l'application et leur licence (SIL OFL 1.1). Échelles régulières (typographie et espacements
  sur une grille de 4 px, rayons doux de 12 à 24 px, ombres légères, contrôles de 40 px de haut
  au moins, durées de 220 ms au plus, aucune si Windows demande de réduire les animations).
  Les 51 paires de couleurs employées ensemble atteignent 4,5:1 (texte) ou 3:1 (contours et
  repères) dans chaque thème, vérifiées par les tests ; le contour des champs et boutons dépasse
  3:1, contre 1,29:1 dans la 0.x. Un retard est ambre, une erreur brique. Aucune couleur n'est
  écrite hors des jetons.
- Composants : boutons, champ avec indication, carte, pastille (icône et libellé), menu,
  dialogue, notification, état vide et squelette de chargement. Focus clavier toujours visible,
  textes dans des ressources traduisibles. Captures des trois thèmes dans `docs/captures/j5`.
- Modularité : contrat `IKyfRevModule` et catalogue des modules (`ModuleCatalog`). Un module est
  compilé avec l'application, sans aucun chargement dynamique ; ses services ne sont déclarés
  que si le coffre l'active, et son absence ne touche pas au cœur. Points d'extension : entrée
  du menu, encart du tableau de bord, remarque de « Santé du coffre », recherche, format
  d'export, rendu d'un bloc.
- Module Citations (`KyfRev.Modules.Citations`) : citations du coffre (liste, ajout,
  modification, corbeille), citation du jour, encart « Citation du jour » et signalement des
  fichiers de citation illisibles. Citation du jour, pages à lire et réglages identiques à la
  version 0.x (douzième scénario comparé, 82 opérations).
- Citation du jour sur le Wikiquote francophone, comme en 0.x : seulement si le module et la
  recherche en ligne sont actifs, trois pages au plus par jour, nouvel essai une heure après un
  échec, rien de plus une fois la journée sans nouveauté. Lecture des pages comparée à la 0.x
  sur 806 wikitextes (modèles, liens, notes, entités, références incomplètes) et 6 080 tirages
  de pages du jour. Ces comparaisons ont révélé un défaut de la 0.x, corrigé depuis : une
  lettre accentuée placée peu après un « & » y arrêtait la lecture de la page.
- Lecteur HTTPS durci (`KyfRev.Infrastructure.Online`), seul accès au réseau : adresse en HTTPS
  seulement, ni redirection ni cookie, réponse limitée à 2 Mo et 20 secondes, UTF-8 strict,
  agent identifié (politique de Wikimedia). Seul le titre de la page demandée part.
- Couche Application (`KyfRev.Application`) : 56 cas d'usage, un par commande de la version 0.x,
  regroupés par domaine (coffre, fiches, édition, dossiers, corbeille, révision, rappels,
  annotations, examens, réglages, modèles, santé, sauvegardes, exports). Ils passent par des ports
  (le coffre, les sauvegardes, la mémoire des coffres) et prennent la date du jour d'une horloge
  injectée (`TimeProvider`), dans le fuseau local. Un refus rend le message de la 0.x.
- À l'ouverture d'un coffre, comme en 0.x : la journée est préparée, une sauvegarde est faite si
  aucune ne l'a été ce jour-là, puis la rotation ; un échec est journalisé sans bloquer
  l'ouverture. Le coffre précédent n'est fermé qu'une fois le nouveau ouvert.
- Vue d'une fiche ouverte et état de révision d'une fiche ou d'un passage, identiques à la 0.x
  (onzième scénario comparé, 49 opérations).
- Tableau de correspondance des 97 commandes de la 0.x (`docs/correspondance-commandes.md`),
  vérifié par les tests.
- Tests d'architecture : dépendances entre couches, aucune opération publique au nom de
  suppression, effacement de fichiers limité aux trois cas prévus (rotation des sauvegardes,
  fichiers temporaires).

- Corpus d'ancrage « Markdown → texte affiché → positions » (`tests/fixtures/ancrage`), calculé
  par les sources mêmes de la version 0.x dans Microsoft Edge : 230 documents (fiches de
  démonstration, cas ciblés, documents tirés au hasard), 2 355 passages ancrés et 1 024
  ré-ancrages après modification. La lecture native (J7) devra le reproduire à l'identique ;
  l'outil `tools/anchoring-corpus` le régénère, à l'octet près.
- Les exports du coffre de référence (suivi, historique, annotations, citations) sont comparés à
  l'octet à ceux de la 0.x : chaque sorte d'événement de suivi y figure.
- Coffre, sauvegardes, exports et santé, identiques à la version 0.x :
  - sauvegardes `.zip` vérifiées après écriture, hors du coffre, sans le verrou ; sauvegarde
    quotidienne ; rotation (14 jours, 8 semaines, 24 mois) qui ne touche que les copies nommées
    exactement comme des sauvegardes, jamais un dossier de coffre ;
  - restauration du coffre entier dans un nouveau dossier, ou d'une fiche manquante avec ses
    ressources, sans jamais écraser ; archive refusée avant toute écriture si un nom sort du
    coffre, si la taille annoncée est démesurée ou si une entrée ment sur sa taille ou son
    contenu (CRC-32) ;
  - exports : suivi et historique en CSV pour Excel (protégés contre l'injection de formules),
    annotations en Markdown, citations en Markdown et CSV, coffre entier ;
  - partage d'une fiche : Markdown, archive avec ses images, texte, page web aux images intégrées ;
  - import d'un dossier de notes (Obsidian, Typora…) : liens `[[…]]` convertis, pièces jointes
    copiées sous un nom sûr, dossiers cachés et types exécutables écartés, rien d'écrasé ;
  - « Santé du coffre » détaillée (liens cassés, passages à vérifier), doublon résolu en gardant
    l'original, suivi recréé, annotations supprimées.
- Un dixième scénario (114 opérations) comparé à la 0.x, et le script
  `tools/interop/sauvegardes.ps1` : chaque version restaure à l'identique les sauvegardes de
  l'autre.
- Coffre, écritures complémentaires, identiques à la version 0.x :
  - annotations : passages et définitions, commentaire et définition modifiés, ré-ancrage,
    passage changé (avec ou sans retour à J0), corbeille, méthode des J propre à chaque passage ;
    l'analyse signale les fichiers d'annotations illisibles (jamais réécrits) et les annotations
    orphelines ;
  - rappels : tirage du jour (une seule fois par jour), réponses aux rappels, exclusion et
    réinclusion ;
  - réglages et examens : réglages vérifiés, module Schémas, examens par dossier, échéances
    ramenées avant l'examen ;
  - citations : ajout, modification qui garde les champs d'autres outils, corbeille, citation du
    jour trouvée en ligne retenue dans le coffre ;
  - schémas réseau : création, enregistrement avec détection de conflit, copie ;
  - modèles de fiche (intégrés et du coffre) et données d'extension.
- Trois scénarios de plus (178 opérations) comparés à la 0.x : les neuf scénarios donnent des
  coffres identiques à l'octet près.
- Coffre, écriture des fiches (`VaultSession`), identique à la version 0.x :
  - ouverture : verrou, reprise d'une opération interrompue, analyse qui suit les fiches
    déplacées, modifiées, renommées ou étiquetées hors de l'application ;
  - fiches : création, adoption d'un fichier existant, enregistrement avec versions une fois
    par session et conflits, corps seul avec en-tête conservé, versions gardées et restaurées,
    étiquettes, opérations de la méthode des J ;
  - organisation : changement de titre, déplacement, ressources, dossiers, avec réécriture des
    liens sous la protection du journal d'opération ;
  - corbeille : fiche ou dossier entier, restauration à côté d'une place reprise ;
  - confinement au coffre, y compris face aux liens symboliques et aux jonctions.
- Noms de fichiers, éditions d'en-tête et liens Markdown comparés à la 0.x sur 9 000 cas, et six
  scénarios (195 opérations) rejoués avec les mêmes identifiants : coffres identiques à l'octet près.
- Script `tools/interop/ecriture.ps1` : un coffre écrit par cette version se rouvre dans la 0.x
  sans aucun signalement.
- Coffre (`KyfRev.Infrastructure.Vault`), lecture fidèle du format 1 :
  - chemins validés selon les mêmes règles que la version 0.x ;
  - empreintes SHA-256 des octets bruts ;
  - écriture atomique (temporaire, écriture forcée sur le disque, mise en place sans écrasement) ;
  - verrou du coffre compatible avec la version 0.x, dans les deux sens ;
  - lecture et réécriture à l'octet près de tous les fichiers JSON du coffre ;
  - lecture de l'en-tête YAML des fiches.
- Les champs inconnus sont désormais conservés à tous les niveaux des fichiers.
- Un en-tête YAML qui contient plusieurs documents est refusé, comme en 0.x.
- Outil `kyfrev-coffre verifier` : analyse un coffre en lecture seule (fiches déplacées,
  modifiées, manquantes, en double ou sans suivi, fichiers illisibles, format plus récent,
  opération interrompue, annotations orphelines) et produit un rapport en texte ou en JSON.
- Coffre de référence produit par la version 0.x (chaque sorte de fichier, d'événement de
  suivi, de résultat de rappel et d'état d'ancrage) et script d'interopération du verrou
  (`tools/interop/verrou.ps1`).
- Domaine (`KyfRev.Domain`) : méthode des J (séquence, cycles, échéances depuis la révision
  réellement faite, report, antidatation, redémarrage), archivage, rappels de consolidation
  (éligibilité en mois calendaires, repos progressif, tirage quotidien reproductible avec
  priorité anti-oubli), contrôle d'intégrité d'un suivi relu et graine du jour. Le suivi est
  immuable : une opération refusée ne modifie jamais rien.
- Tests du domaine : scénarios datés de la conception, propriétés sur des suites d'opérations
  aléatoires, et comparaison avec le cœur de la version 0.x sur 10 000 suites d'opérations,
  3 000 tirages, des flux ChaCha8 et 5 000 calculs de dates (`tools/reference-vectors`).
- Tests sous MSTest et Microsoft Testing Platform ; couverture minimale de 95 % des lignes
  exigée par l'intégration continue pour chaque module, mesurée par ses propres tests ; tests de mutation (Stryker.NET, score minimal de 80 %)
  par `tools/mutation.ps1` ou par le workflow « Mutation » lancé à la demande.
- Socle du dépôt : solution .NET 10 (`KyfRev.slnx`), SDK figé, configuration commune de
  compilation et d'analyse (avertissements bloquants, style imposé), gestion centralisée des
  paquets avec fichiers de verrouillage et audit des vulnérabilités.
- Gouvernance : crochets git et intégration continue qui vérifient l'identité des commits, le
  nom des branches, les fusions sur `main` et l'absence de secrets ; détection des raccourcis
  interdits (tests désactivés, avertissements masqués, exceptions avalées).
- Documentation : plan de refonte validé, glossaire du domaine, règles de contribution,
  politique de sécurité.

### Modifié

- Fenêtre : 470 × 540 au minimum à la taille normale, la disposition à onglets en bas gardée. Le minimum grandit avec le
  zoom de l'interface, qui s'arrête à ce que l'écran peut tenir et revient au zoom choisi sur un écran plus grand.
- Écrire : quand la place manque, le ruban laisse place à une barre courte (annuler, style, gras, italique, et selon la
  place la liste, rétablir et le lien). « Mise en forme » ouvre le reste dans un volet qui défile, avec ses onglets ; dans un
  tableau, un bouton « Tableau » ouvre ses réglages. L'historique, le Markdown, l'aperçu, le plan et les passages passent
  sous « ⋯ ». L'en-tête de la fiche tient alors sur une ligne : le retour, l'enregistrement en icône, les trois modes groupés
  avec leur icône. Plus aucun bouton ne passe sous un autre.
- L'application est compilée pour Windows x64 (`win-x64`), comme elle est livrée ; les
  bibliothèques restent indépendantes de la plateforme.
- Un dialogue ou une notification qui se ferme de lui-même garde la liaison de son ouverture :
  il peut se rouvrir quand le modèle de vue le demande.
- Grands coffres plus rapides : les liens cassés sont relevés sans relire les fiches qui n'ont
  pas changé (date et taille du fichier), et la vérification qu'un chemin reste dans le coffre
  n'examine plus que ses composants sous la racine réelle du coffre. Un chemin qui passe par un
  lien symbolique ou une jonction est toujours vérifié chemin par chemin.
- Le texte aux règles de Rust (minuscules, ordre des octets UTF-8) et le modèle des citations
  passent dans `KyfRev.Application`, partagés par le coffre et les modules.
- L'examen d'un dossier se « retire » (`WithdrawExam`) : plus aucun nom de suppression dans les
  opérations publiques.

### Sécurité

- Outil de référence (`tools/reference-vectors`, jamais livré) : bibliothèque `zip` passée en
  9.0.5, qui corrige une faille critique de lecture des archives (GHSA-m665-v7pm-7grj), comme
  dans la version 0.x.

### Corrigé

- Extensions : après une sélection guidée, une extension a de nouveau toute sa patience pour finir. Elle n'avait que le
  reste de celle qui courait, et pouvait être arrêtée à tort si la réponse tombait à la fin.
- Écrire : un processus graphique ou utilitaire du moteur web, relancé par Windows, n'arrête plus le texte mis en forme ;
  sans moteur WebView2 sur l'ordinateur, le message le dit, et le journal de diagnostic garde la raison de chaque arrêt.
- Fenêtre redimensionnée : un texte n'est plus réduit à quelques lettres par ligne entre des voisins qui gardent toute
  leur largeur. La barre de révision, les fiches archivées, la corbeille, la santé du coffre et la consigne d'une sélection
  guidée passent l'un sous l'autre dès que le texte perdrait sa place, mesurée, et non plus à partir d'une largeur fixe.
- Schémas réseau et éditeur visuel : plus d'éclair blanc à l'ouverture, en thème sombre surtout ; le moteur prend le fond du
  thème avant sa première page. L'îlot des schémas ne s'arrête plus quand il se ferme pendant qu'il répond.
- Recherche (Ctrl+K) : la liste reste sous le champ quand la fenêtre change de taille, et un clic ailleurs, même dans la barre
  de titre, la ferme ; l'icône de l'application accompagne son nom dans la barre de titre.
- Extensions : désactivée, une extension n'a plus aucune permission, et la carte le montre ; la réactiver repose la question,
  avec la même confirmation qu'à l'installation.
- Lecture : le plan marque la partie qui est en haut de la vue. En haut d'une fiche, il ne saute plus au titre suivant quand
  celui-ci est proche ; tout en bas, le dernier titre, qui ne peut plus monter, est marqué.
- Lecture : le numéro d'une liste n'est plus coupé à gauche, quels que soient sa longueur, la taille du texte et la police.
- Le curseur devient une main sur tout ce qui se clique, y compris les trous et les passages du texte.
- En révision, « Afficher le passage » et un clic dans le volet découvrent le passage masqué.
- Le passage visé depuis le volet ressort nettement dans le texte, dans les deux thèmes.
- L'indicateur de sélection au clavier reste dans le volet des passages et dans le plan.
- Les onglets ont un survol arrondi, comme le reste de l'application.
- Écrire : un document caché ne se construit plus (le rendu masqué se refaisait à chaque pause de frappe), et les images
  du coffre se lisent hors du fil de l'interface. Le passage en écriture bloque moins l'interface.
- Les dialogues de suppression définitive montrent un bouton distinct, qu'Entrée ne déclenche pas.
- Un clic sur un trou du texte l'affiche, et un clic sur un passage surligné le fait ressortir : le relâchement de la souris
  n'arrivait plus sur le texte visé.
- L'aperçu des fiches et d'« Aujourd'hui » replie son historique : il ne coupe plus le bas du texte.
- Archives : le survol couvre toute la ligne, et l'état et les actions tiennent sur la ligne du titre.
- Dans un champ de saisie, le texte commençait 12 pixels plus loin que le texte indicatif : il sautait à la première frappe.
- Sur une fenêtre étroite, les boutons d'une fiche passaient les uns sous les autres : ils vont à la ligne.
- Le texte d'un champ de plusieurs lignes ne colle plus au bord haut.
- Le libellé long d'une case à cocher était coupé : il passe maintenant à la ligne, en face de sa case.

[Non publié]: https://github.com/KyllianFF/kyfRev/compare/v1.1.0-beta.8...HEAD
[1.1.0-beta.8]: https://github.com/KyllianFF/kyfRev/compare/v1.1.0-beta.7...v1.1.0-beta.8
[1.1.0-beta.7]: https://github.com/KyllianFF/kyfRev/compare/v1.1.0-beta.5...v1.1.0-beta.7
[1.1.0-beta.6]: https://github.com/KyllianFF/kyfRev/compare/v1.1.0-beta.5...2fc487210730fb1811d46c702d7f6fe6ffede0c8
[1.1.0-beta.5]: https://github.com/KyllianFF/kyfRev/compare/v1.1.0-beta.4...v1.1.0-beta.5
[1.1.0-beta.4]: https://github.com/KyllianFF/kyfRev/compare/v1.1.0-beta.3...v1.1.0-beta.4
[1.1.0-beta.3]: https://github.com/KyllianFF/kyfRev/compare/v1.1.0-beta.2...v1.1.0-beta.3
[1.1.0-beta.2]: https://github.com/KyllianFF/kyfRev/compare/v1.1.0-beta.1...v1.1.0-beta.2
[1.1.0-beta.1]: https://github.com/KyllianFF/kyfRev/compare/v1.0.0-beta.1...v1.1.0-beta.1
[1.0.0-beta.1]: https://github.com/KyllianFF/kyfRev/releases/tag/v1.0.0-beta.1
