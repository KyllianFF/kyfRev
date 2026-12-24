# Glossaire du domaine : français ↔ code

L'interface et la documentation sont en français ; les identifiants du code sont en anglais.
Ce glossaire fixe la correspondance. Les **clés JSON du coffre restent celles du format 1**
(en français) : la couche de persistance fait la traduction.

## Révision

| Terme | Code | Clé JSON (format 1) | Définition |
|---|---|---|---|
| Méthode des J | — | — | Révisions espacées : l'étape Jn tombe n jours après la révision précédente réellement faite. |
| Séquence | `ReviewSequence` | `sequence` | Liste croissante des J, commençant par 0 (défaut `[0, 1, 3, 7, 14, 30]`). |
| Étape | `Step` | `etape` | Index dans la séquence ; son libellé est « J7 ». |
| Cycle | `Cycle` | `cycle` | Passage complet de J0 à la dernière étape. |
| Échéance | `DueDate` | `echeance` | Date (locale) à laquelle l'étape attendue est due. |
| Révision | `Review` | `revision` | Validation d'une étape ; une seule par élément et par jour. |
| Reporter | `Postpone` | `report` | Déplacer l'échéance sans réviser. |
| Recommencer à J0 | `Restart` | `redemarrage` | Ouvrir un nouveau cycle le jour même. |
| Interruption | `Interruption` | `interruption` | Cycle abandonné avant sa dernière étape. |
| Archiver | `Archive` | `archivage` | Sortir l'élément des révisions actives (fin de cycle ou manuel). |
| Réactivation | `Reactivation` | `reactivation` | Retour d'un élément archivé en révision. |
| Origine du J0 | `StartOrigin` | `origine` | `creation`, `adoption`, `rappel`, `redemarrage`. |
| Suivi | `Tracking` | fichier `.suivi/fiches/<id>.json` | État, compteurs et historique d'un élément révisable. |
| Historique | `History` | `historique` | Événements en ajout seul ; jamais modifiés ni effacés. |
| Événement | `TrackingEvent` | `evt` | Révision, report, interruption, archivage, réactivation, rappel, inclusion, modification. |
| Compteurs | `CycleCounters` | `compteurs` | Cycles commencés, terminés, interrompus. |
| Élément révisable | `ReviewItem` | — | Fiche, passage annoté ou définition. |
| Séance | `StudySession` | — | Enchaînement des éléments dus du jour. |
| Rappel actif, texte à trous | `ActiveRecall`, `Cloze` | `rappelActif` | Passages et gras masqués jusqu'au clic pendant la révision. |

## Consolidation

| Terme | Code | Clé JSON (format 1) | Définition |
|---|---|---|---|
| Rappel de consolidation | `ConsolidationReminder` | `rappel` | Relecture d'une fiche archivée, tirée au hasard. |
| Règles des rappels | `ReminderRules` | `rappels` | Délai minimal, repos, places par jour, attente maximale. |
| Tirage du jour | `DailyDraw` | `tirages` | Sélection quotidienne, enregistrée dans `rappels.json`. |
| Niveau de repos | `RestLevel` | `niveauRepos` | Index dans la séquence de repos (2, 4, 8, 12 mois). |
| Éligible le | `EligibleOn` | `eligibleLe` | Date à partir de laquelle la fiche peut être tirée. |
| Fiche connue | `Known` | `connue` | Issue : repos plus long. |
| Certains points à revoir | `SomePointsToReview` | `certains_points_a_revoir` | Issue : repos remis à zéro, passages marqués à J0. |
| À revoir entièrement | `ReviewEntirely` | `a_revoir_entierement` | Issue : nouveau cycle. |

## Contenu

| Terme | Code | Clé JSON (format 1) | Définition |
|---|---|---|---|
| Coffre | `Vault` | `.suivi/coffre.json` | Dossier qui contient fiches, suivis et réglages. |
| Fiche | `Sheet` | fichier `fiches/**.md` | Fiche de révision en Markdown, avec en-tête YAML. |
| Dossier | `Folder` | — | Sous-dossier de `fiches/`. |
| Étiquette | `Tag` | `etiquettes` (ou `tags`) | Mot-clé de classement, écrit dans l'en-tête. |
| Ressource | `Attachment` | dossier `<Titre>.ressources/` | Image ou pièce jointe d'une fiche. |
| Rétrolien | `Backlink` | — | Fiche qui contient un lien vers la fiche ouverte. Rien n'est enregistré. |
| Aperçu d'une fiche | `SheetPreview` | — | Début d'une fiche liée, montré au survol ou au focus d'un lien. |
| Passage annoté | `Passage` | `annotations` | Surlignage, avec ou sans commentaire, révisé par la méthode des J. |
| Définition | `Definition` | `definition` | Annotation qui porte un terme et son explication. |
| Annotation | `Annotation` | `.suivi/annotations/<id>.json` | Passage ou définition rattaché à une fiche par son identifiant. |
| Ancre | `Anchor` | `ancre` | Citation exacte, contexte et position dans le texte rendu. |
| État d'ancrage | `AnchorState` | `etatAncrage` | `ancree` (`Anchored`), `a_verifier` (`NeedsReview`), `introuvable` (`NotFound`). |
| Texte rendu | `RenderedText` | — | Projection du Markdown sur laquelle les ancres sont comptées. |
| Empreinte | `Fingerprint` | `empreinte` | `sha256:` des octets bruts d'un fichier. |
| Modèle de fiche | `SheetTemplate` | dossier `modeles/` | Gabarit proposé à la création d'une fiche. |
| Citation | `Quote` | dossier `citations/` | Citation culturelle (module facultatif). |
| Citation du jour | `DailyQuote` | — | Celle trouvée en ligne ce jour-là, sinon une citation du coffre tirée au hasard du jour. |
| Citation trouvée en ligne | `OnlineQuoteSearch` | `.suivi/citation-en-ligne.json` | Citation du jour retenue sur le Wikiquote francophone, rangée dans `citations/` (`origine: wikiquote`). |
| Schéma réseau | `NetworkDiagram` | dossier `schemas/` | Topologie réseau citée par les fiches (module facultatif). |

## Coffre et fichiers

| Terme | Code | Clé JSON (format 1) | Définition |
|---|---|---|---|
| Emplacements | `IVaultLocations`, `VaultLocations` | `portable.json`, `installation.json`, `config-locale.json` | Mode de l'application, coffre prévu et dernier coffre ouvert, rouvert au démarrage. |
| Mode portable | `AppMode.Portable` | `portable.json` (`coffre`, chemin relatif) | Tout reste dans le dossier transportable : `MesRévisions\Application`, `Coffre`, `Sauvegardes`. |
| Mode installé | `AppMode.Installed` | `installation.json` (`coffre` : `documents` ou `donnees`) | Programme installé ; chaque utilisateur a son coffre dans ses Documents ou ses données d'application. |
| Installateur | `installer/kyfRev.iss`, `tools/installer.ps1` | `kyfRev-<version>-installation.exe` | Installe, met à jour ou retire kyfRev, pour l'utilisateur ou pour tous ; écrit `installation.json`. |
| kyfRev ouvert | `OpenMarker` | mutex `kyfRev` et `Global\kyfRev` | Signale à l'installateur que kyfRev est ouvert, pour qu'il demande de le fermer. |
| Dernier coffre | `IVaultLocations.Remember` | `config-locale.json` (`dernierCoffre`) | Coffre rouvert au démarrage ; jamais retenu en mode portable. |
| Journal de diagnostic | `DiagnosticLog` | `kyfRev.log`, `kyfRev.precedent.log` | Ce qui s'est passé d'un démarrage à l'autre, arrêts inattendus compris ; 1 Mo au plus par fichier, profil masqué. |
| Accueil | `WelcomePageViewModel` | — | Écran sans coffre ouvert : créer le coffre prévu, créer ou ouvrir un coffre choisi. |
| Vue « Aujourd'hui » | `DashboardPageViewModel` | — | Le tableau de bord à l'écran : groupes repliables, filtre, tri, avertissements. |
| Rappel actif | `Dashboard.ActiveRecall` | `revision.rappelActif` | Le texte d'un passage à réviser reste caché ; son commentaire sert d'indice. |
| Barre de révision | `ReviewBarViewModel` | — | Étape attendue, échéance, frise des étapes, valider, reporter, recommencer, archiver. |
| Frise des étapes | `StepMark` | — | J0 ✓ J1 ✓ J3 ● J7 : étapes faites (avec leur retard ou leur avance), attendue, à venir. |
| Texte à trous | `Cloze` | — | Le texte enregistré autour d'un passage, le passage remplacé par un trou dont on donne le nombre de mots. |
| Séance d'étude | `StudySessionViewModel`, `StudySession` | `seance.json` (données locales du poste) | Les éléments du jour l'un après l'autre : progression, passer ou suivant, bilan ; reprise le même jour. |
| Carte mémoire | `PassagePageViewModel` | — | Révision d'un passage ou d'une définition : ce qu'il faut se rappeler reste caché jusqu'à ce qu'on le demande. |
| Verrou | `VaultLock` | `.suivi/verrou` | Empêche deux instances d'ouvrir le même coffre. |
| Journal d'opération | `OperationJournal` | `.suivi/operation.json` | Opération multi-fichiers rejouée si elle a été interrompue. |
| Version | `SheetVersion` | `.suivi/versions/` | Copie d'une fiche avant écrasement. |
| Texte gardé à part | `KeptText` | `.suivi/en-attente/<id>.json` | Texte d'une fiche qui n'a pas pu être enregistré ; rendu à l'ouverture suivante du coffre. |
| Corbeille | `Trash` | `fiches/.supprimees/` | Éléments supprimés, restaurables tant qu'ils ne sont pas supprimés définitivement. |
| Sauvegarde | `Backup` | `Sauvegardes/coffre-*.zip` | Copie zip vérifiée du coffre, hors du coffre. |
| Santé du coffre | `VaultHealth` | — | Diagnostic sans réparation silencieuse. |
| Rotation | `RotationPolicy` | — | Copies conservées : 14 quotidiennes, 8 hebdomadaires, 24 mensuelles. |
| Restauration | `Restore` | `Coffre (restauré le AAAA-MM-JJ)` | Sauvegarde remise dans un nouveau dossier, jamais par-dessus le coffre. |
| Export | `Export` | `kyfRev - suivi AAAA-MM-JJ.csv`… | Fichier écrit hors du coffre, sans jamais écraser. |
| Partage | `ShareSheet` | — | Une fiche en Markdown, archive avec images, texte ou page web. |
| Import | `ImportFolder` | `fiches/<nom>` | Copie d'un dossier de notes (Obsidian…), liens `[[…]]` convertis. |
| Lien cassé | `BrokenLink` | — | Lien d'une fiche vers un fichier absent du coffre. |
| Garder l'original | `KeepOriginal` | — | Doublon résolu : les copies reçoivent un identifiant neuf. |
| Examen | `Exam` | `examens` | Date d'examen d'un dossier. |
| Resserrer | `Tighten` | — | Ramener les échéances avant la date d'examen. |
| Veille | `ExamEve` | `etape: "Veille"` | Dernière révision d'une fiche terminée, la veille d'un examen. |
| Réglages | `VaultSettings` | `.suivi/coffre.json` | Paramètres propres au coffre. |
| Module | `Module` | `modules` | Fonction interne activable par coffre (citations, schémas). |
| Extension | `Extension` | `extension.json` | Code tiers isolé qui ajoute des blocs ou une vue. |

## Application

| Terme | Code | Clé JSON (format 1) | Définition |
|---|---|---|---|
| Cas d'usage | `*UseCases` (`ReviewUseCases.Validate`…) | — | Une opération de l'application, reprise d'une commande de la 0.x (`[ZeroXCommand]`). |
| Port | `IVault`, `IQuoteStore`, `IVaultStore`, `IBackupFiles`, `IRecentVaults`, `IOnlineReader` | — | Ce dont les cas d'usage ont besoin, fourni par l'infrastructure. |
| Issue | `Outcome<T>` | — | Valeur rendue, ou refus avec un message prêt à afficher. |
| Refus | `OperationException` | — | Opération refusée par un port, avec le message de la 0.x. |
| Présent | `Present` | — | Jour local, instant exact et heure locale, lus sur l'horloge injectée. |
| Fiche ouverte | `OpenedSheet` | — | Fiche lue pour la lecture ou la révision ; l'ouvrir ne valide rien. |
| État de révision | `ReviewState` | — | Où en est une fiche ou un passage dans son calendrier, un jour donné. |
| Tableau de bord | `Dashboard`, `DueItem` | — | Retards, révisions du jour, rappels en attente, sept jours à venir et charge des 30 jours. |
| Charge | `WorkloadDay`, `ProjectedItem`, `WorkloadPageViewModel` | — | Par jour, les échéances connues et les étapes attendues si chaque révision est faite à son échéance. |
| Archives | `ArchivedSheetEntry`, `ReminderStatus` | — | Fiches archivées et où elles en sont des rappels : au repos, éligible, en attente, exclue. |
| Module | `IKyfRevModule`, `ModuleCatalog` | réglages du coffre (`citations.active`…) | Fonction facultative compilée avec l'application : ses services ne sont déclarés que si le coffre l'active. |
| Point d'extension | `INavigationContributor`, `IDashboardWidget`, `IVaultHealthCheck`, `ISearchProvider`, `IExportFormat`, `IBlockRenderer` | — | Ce qu'un module peut apporter : entrée du menu, encart du tableau de bord, remarque de santé, résultats de recherche, export, rendu d'un bloc. |
| Lecteur en ligne | `IOnlineReader`, `OnlineReader` | — | Seul accès au réseau : HTTPS, ni redirection ni cookie, réponse bornée en taille et en durée. |

## Design system

| Terme | Code | Clé JSON (format 1) | Définition |
|---|---|---|---|
| Gamme | `ColorRamp` (`Palette.Forest`, `Palette.Amber`) | — | Dix nuances (50 à 900) d'une couleur de l'identité Veillée : forêt, ambre. |
| Veillée | `Palette`, `ThemeColors`, `Typography` | — | L'identité visuelle de kyfRev : vert forêt et ambre, thème clair « Jour » et sombre « Veillée », polices Atkinson Hyperlegible. |
| Jeton | `Palette`, `Typography`, `Spacing`, `Radii`, `Elevation`, `Motion` | — | Valeur de référence de l'identité visuelle, écrite à un seul endroit. |
| Rôle | `ColorRole` | — | Usage d'une couleur (texte, fond, bouton principal…), traduit par chaque thème. |
| Thème | `ThemeKind` (`Light`, `Dark`, `Slate`, `HighContrast`) | — | Clair, sombre, « Ardoise » (le sombre par défaut), ou contraste élevé de Windows. |
| Contour de contrôle | `ColorRole.ControlBorder` | — | Bord d'un champ ou d'un bouton, au moins 3:1 sur tous les fonds. |
| Séparateur | `ColorRole.Divider` | — | Trait décoratif, jamais seul porteur d'une information. |
| Pastille | `Pill`, `PillKind` | — | Icône et court libellé : fiche, passage, rappel, retard, archivée, à vérifier. |
| Carte | `Card`, `ItemMarker` | — | Contenu posé sur la surface, avec un repère latéral selon ce qu'il présente. |
| Squelette | `Skeleton` | — | Place d'un contenu en cours de chargement. |
| État vide | `EmptyState` | — | Ce qu'affiche une vue sans contenu, avec l'action qui la remplit. |
| Coquille | `ShellWindow`, `ShellViewModel` | — | Fenêtre de l'application : menu latéral, page affichée, recherche, aide, mode concentration, zoom. |
| Recherche (Ctrl+K) | `ShellViewModel.PaletteResults`, `GlobalSearch` | recherche globale | Les vues et les commandes qui correspondent, puis ce qui est trouvé dans le coffre (fiches, passages, définitions, citations), sans tenir compte des accents ni de la casse. |
| Extrait | `ExcerptPiece`, `ExcerptText` | extrait | Le texte autour des mots trouvés, ceux-ci surlignés, sur deux lignes au plus. |
| Recherche dans le texte | `SearchWords`, `ISearchStore` | recherche dans les fiches | Tous les mots, dans le titre ou le texte ; le coffre se relit de bout en bout, par son stockage : aucun index n'est écrit. |
| Mode concentration | `ShellViewModel.IsFocusMode` | — | Menu masqué (Ctrl+Maj+F), comme dans la 0.x. |
| Apparence | `AppearanceController`, `ISystemAppearance`, `ThemePreference` | — | Thème choisi ou celui de Windows ; contraste élevé et animations réduites suivis sans redémarrage. |
| Racine de composition | `KyfRev.App` (`Composition`) | — | Seul endroit qui relie la présentation à l'infrastructure. |
| Coffre chiffré | `EncryptedVault`, `EncryptedStorage` | fichier `kyfrev-chiffre.json` | Coffre dont chaque fichier est un objet chiffré ; il ne s'ouvre qu'avec sa clé. |
| Déverrouiller | `VaultUseCases.Unlock`, `UnlockPageViewModel` | — | Ouvrir un coffre chiffré avec son mot de passe ou sa clé de récupération. |
| Verrouiller | `VaultUseCases.Lock`, `VaultLocking`, `AutoLock` | — | Fermer le coffre chiffré ouvert et tout faire oublier aux vues (Ctrl+Maj+L, après l'inactivité, au départ de l'utilisateur). |
| Clé de récupération | `RecoveryKey`, `VaultSecret.RecoveryKey` | — | 14 groupes de quatre caractères, montrés une fois : ils ouvrent le coffre sans son mot de passe. |
| Clé retenue | `RememberedKeys`, `IVaultKeys.Remember` | fichier `cles-retenues.json` (poste) | La clé d'un coffre chiffré, protégée par Windows pour la session, qui l'ouvre sans mot de passe sur ce poste. |
