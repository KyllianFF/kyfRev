# kyfRev

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/logo/kyfrev-logotype-sombre.png">
  <img src="assets/logo/kyfrev-logotype-clair.png" alt="Le logotype de kyfRev : son icône, puis son nom" width="207">
</picture>

kyfRev est une application Windows pour écrire ses fiches de révision et les revoir au bon moment, selon la méthode
des J. Elle s'adresse aux étudiants et à tous ceux qui préparent un examen ou une certification. Elle est gratuite, libre
et en français, et vos fiches restent des fichiers ordinaires, rangés sur votre ordinateur.

[Télécharger](https://github.com/KyllianFF/kyfRev/releases) · [Guide](docs/guide-utilisateur.md) ·
[Journal des modifications](CHANGELOG.md) ·
[![État des essais automatiques sur main](https://github.com/KyllianFF/kyfRev/actions/workflows/verification.yml/badge.svg?branch=main)](https://github.com/KyllianFF/kyfRev/actions/workflows/verification.yml)

<p><picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/captures/readme/aujourdhui-sombre.png">
  <img src="docs/captures/readme/aujourdhui-clair.png" alt="La vue « Aujourd'hui » : 24 éléments à réviser, dont 8 en retard, un examen dans 20 jours, la liste des fiches avec leur étape et, à droite, les jours à venir et les révisions de la semaine">
</picture></p>

> [!NOTE]
> kyfRev est en **préversion** : la dernière version publiée est la **1.1.0-beta.5**, du 23 novembre 2026, et il n'y a pas
> encore de version stable. Les captures montrent la version en développement, qui diffère par endroits de celle à
> télécharger, à commencer par les couleurs du thème sombre. Ce qui porte la mention *(prochaine version)* n'est pas
> encore dans les fichiers à télécharger.

## Ce que fait kyfRev

### Réviser au bon moment

La méthode des J consiste à revoir un cours à intervalles de plus en plus longs : le jour même (J0), puis 1, 3, 7, 14 et
30 jours après la révision précédente. kyfRev tient ce calendrier pour vous, à partir du jour où vous avez vraiment
révisé. Une fiche arrivée au bout est archivée, puis rappelée de temps en temps.

- « Aujourd'hui » liste ce qui est à revoir ; « Commencer » enchaîne le tout.
- Les mots en gras, les passages surlignés et des zones d'une image peuvent être masqués : vous cherchez la réponse avant
  de l'afficher.
- « J'avais oublié » fait reculer d'une étape, sans tout recommencer.
- *(Prochaine version)* Vous tapez votre réponse et kyfRev la compare, comme sur la capture ; si vous hésitez, il vous
  donne un indice.

<p><picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/captures/readme/reviser-sombre.png">
  <img src="docs/captures/readme/reviser-clair.png" alt="Une fiche d'histoire en révision : des mots masqués dans le texte et dans un tableau, deux réponses tapées puis comparées et, en bas, « J'avais oublié » et « Valider la révision J3 »">
</picture></p>

### Écrire

« Écrire » s'utilise comme un traitement de texte : un ruban, des tableaux, des images, des formules, des diagrammes, des
pages A4 ou A5 à imprimer. L'enregistrement est automatique et les versions précédentes sont gardées.

Chaque fiche est un fichier Markdown : du texte simple, avec quelques signes pour la mise en forme. Vous pouvez l'écrire
directement, ou ne jamais voir ces signes. Vos fiches sont réunies dans un « coffre », un dossier ordinaire de votre
ordinateur.

<p><picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/captures/readme/ecrire-sombre.png">
  <img src="docs/captures/readme/ecrire-clair.png" alt="Une fiche en écriture : le ruban de mise en forme au-dessus d'une page avec des titres, du gras, une liste et un tableau">
</picture></p>

### Lire

La fiche s'affiche mise en forme, avec son plan et vos passages. Surlignez un passage ou définissez un mot : il se révise
ensuite à part, avec son propre calendrier. Un mot défini est signalé dans toutes les fiches qui le contiennent, et
« Écouter » fait lire la fiche par les voix de Windows.

<p><picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/captures/readme/fiche-sombre.png">
  <img src="docs/captures/readme/fiche-clair.png" alt="Une fiche de biologie en lecture : un passage surligné, des mots définis, une équation, un dessin et un tableau, avec le plan à gauche et les passages à droite">
</picture></p>

### Retrouver ses fiches

Le « Carnet » réunit vos fiches de révision et vos simples notes, rangées par dossier. Ctrl+K cherche dans tous vos textes.
Ctrl+Maj+N note une idée au vol, à trier plus tard.

<p><picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/captures/readme/carnet-sombre.png">
  <img src="docs/captures/readme/carnet-clair.png" alt="Le Carnet : les dossiers à gauche, les fiches au milieu avec leur étape et leur date, l'aperçu de la fiche choisie à droite">
</picture></p>

### Dessiner un réseau

Pour qui étudie les réseaux, le module « Schémas réseau » dessine équipements, câbles, ports et VLAN, et en tire le plan
d'adressage. Un schéma s'insère dans une fiche et s'exporte en image. Le module s'active dans Paramètres › Modules et
extensions.

<p><picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/captures/readme/schemas-sombre.png">
  <img src="docs/captures/readme/schemas-clair.png" alt="L'éditeur de schémas réseau : Internet, deux pare-feu, un cœur de réseau et trois commutateurs, un pour la salle serveurs et un par étage, avec les serveurs, les postes, la borne Wi-Fi et le téléphone qu'ils relient ; chaque équipement porte son adresse, et les liaisons internes leurs VLAN">
</picture></p>

*(Prochaine version)* L'éditeur tel qu'il est sur cette capture, des schémas à plusieurs pages, l'échange avec draw.io, une
« Revue » qui relève les incohérences et les points de sécurité, et la simulation d'une panne.

<details>
<summary>Voir la simulation d'une panne</summary>

<p><picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/captures/readme/panne-sombre.png">
  <img src="docs/captures/readme/panne-clair.png" alt="La simulation d'une panne sur le même réseau : le pare-feu FW-1 est barré et ses liaisons sont en rouge ; les chemins en vert passent par FW-2, et le volet de droite compte les équipements relayés">
</picture></p>

</details>

### Et aussi

- **Préparer un examen** : fixez sa date pour un dossier, et « Resserrer… » ramène les révisions à la veille au plus
  tard. Après une absence, « Étaler… » répartit le retard sur les jours suivants.
- **Échanger** : partagez une fiche en PDF, en page web ou en Markdown, importez un dossier de notes (Obsidian, par
  exemple), exportez vers Anki ou vers un agenda.
- **Ajouter des extensions** : quiz, chronologie, vocabulaire et bilan de vos fiches, ou [la vôtre](docs/extensions/guide.md).
- **Adapter l'affichage** : thème clair, sombre ou à contraste élevé, taille du texte, fenêtre étroite ou très large.
- **Se faire aider** *(prochaine version)* : un assistant facultatif, éteint au départ, propose des reformulations, des
  mots à masquer ou à définir. Rien ne s'écrit sans votre accord. Ce qu'il envoie est dit [plus bas](#lassistant).

## Installer

Il vous faut **Windows 11 en 64 bits**. L'installateur accepte aussi Windows 10, mais je ne l'y ai pas essayé. Il n'y a rien
d'autre à préparer : WebView2, le composant de Microsoft qui affiche l'éditeur, est déjà dans Windows 11, et
l'installateur l'ajoute s'il manque.

1. Ouvrez la [page des versions](https://github.com/KyllianFF/kyfRev/releases) et prenez l'un des deux fichiers de
   la plus récente :

   | Fichier | Ce qu'il fait | Où vont vos fiches |
   |---|---|---|
   | `kyfRev-<version>-installation.exe` | Installe kyfRev, pour vous seul sans droits administrateur, ou pour tous | `Documents\kyfRev`, ou vos données d'application |
   | `kyfRev-<version>-portable.zip` | Se décompresse où vous voulez, clé USB comprise ; ouvrez `MesRévisions\Application\kyfRev.exe` | `MesRévisions\Coffre`, à côté de l'application |

2. **Windows peut afficher un avertissement**, car ces fichiers ne sont pas signés. S'ils viennent bien de la page des
   versions, choisissez « Informations complémentaires », puis « Exécuter quand même ». Si Smart App Control est actif, il
   peut bloquer kyfRev sans proposer ce choix.
3. À l'accueil, « **Essayer avec un coffre d'exemple** » ouvre dix fiches inventées, déjà en cours de révision, dans un
   dossier à part. « Créer mon coffre » commence le vôtre.

**Mettre à jour** : Paramètres › À propos › « Rechercher une mise à jour ». Installé, kyfRev télécharge la nouvelle version,
vérifie que c'est bien celle annoncée et l'installe quand vous le décidez. La version portable ouvre la page où la prendre.

<!-- À retirer dès qu'une version plus récente que la 1.1.0-beta.5 est publiée. -->
La 1.1.0-beta.5 cherche encore les mises à jour et le catalogue des extensions à l'ancienne adresse du dépôt, qui ne répond
plus. Pour passer à la version suivante, installez-la par-dessus, à la main, une seule fois.

**Désinstaller** ne touche ni à vos fiches ni à vos sauvegardes.

Si vous venez de la version 0.x, kyfRev reprend votre coffre sans conversion. Faites-en d'abord une copie :
[le guide dit comment passer de l'une à l'autre](docs/guide-utilisateur.md#depuis-une-version-0x).

## Vos données

- **Des fichiers ordinaires.** Vos fiches sont en Markdown et leur calendrier en JSON, lisibles sans kyfRev. Il n'y a pas de
  compte à créer. Si votre dossier Documents est synchronisé, avec OneDrive par exemple, le coffre qui s'y trouve l'est aussi.
- **Une sauvegarde par jour**, à l'ouverture, dans le dossier `Sauvegardes` à côté du coffre. kyfRev en garde une par jour
  sur 14 jours, une par semaine sur 8 semaines et une par mois sur 24 mois. Elles sont sur le même disque que vos fiches :
  gardez-en une copie ailleurs.
- **Une corbeille.** Une fiche supprimée s'y retrouve ; seule une suppression définitive, que vous confirmez, l'efface.
- **Un chiffrement facultatif.** « Chiffrer ce coffre… » crée une copie protégée par un mot de passe ; l'original reste en
  clair tant que vous ne le retirez pas. Sans le mot de passe ni la clé de récupération, le coffre est perdu. Le
  chiffrement protège vos fiches si le disque est volé ou si une copie s'égare, pas si l'ordinateur est piraté pendant que
  le coffre est ouvert : [ce qu'il protège, en détail](docs/chiffrement.md#le-modèle-de-menace).

### Quand kyfRev se connecte

kyfRev fonctionne hors ligne. Il ne se connecte que dans ces cas :

| Quand | Vers |
|---|---|
| Vous recherchez une mise à jour. La recherche au démarrage est coupée au départ. | GitHub |
| Vous ouvrez le catalogue des extensions, ou vous en installez une depuis lui. | GitHub |
| Vous activez le module Citations : il cherche alors une citation chaque jour, sauf si vous coupez cette recherche. | Wikiquote |
| Vous faites une demande à l'assistant *(prochaine version)*. | Anthropic |

L'installateur télécharge WebView2 chez Microsoft s'il manque ; ce composant a ses propres connexions, pour se mettre à jour
par exemple. Les extensions n'ont pas accès au réseau.

### L'assistant

*(Prochaine version.)* Il est éteint au départ et s'autorise coffre par coffre. Il passe par Claude Code, un programme
d'Anthropic que vous installez et auquel vous vous connectez vous-même : kyfRev ne voit ni votre compte ni votre mot de
passe. À chaque demande partent vers Anthropic les consignes réglées dans les Paramètres, « À propos de moi » si vous
l'avez rempli, et ce que vous lui confiez :

- une fiche entière, avec les noms de vos dossiers si vous demandez de la découper ;
- ou un passage et le paragraphe qui l'entoure, avec votre demande si vous en écrivez une ;
- ou un schéma, décrit en texte : équipements, adresses, VLAN, liens, zones et flux, et la phrase que vous avez écrite si
  vous demandez d'en dessiner un.

Avant l'envoi, une fenêtre dit ce qui part et peut en montrer le texte exact, jusqu'à ce que vous cochiez « Ne plus me le
demander pour ce coffre ». Les autres fiches, votre suivi et les fichiers de vos images ne partent pas.

## Documentation

- [Guide de l'utilisateur](docs/guide-utilisateur.md) ; dans l'application, F1 puis « Guide » ouvre celui de votre version
- [Journal des modifications](CHANGELOG.md)
- [Écrire une extension](docs/extensions/guide.md)
- [Design system](docs/design-system.md) : couleurs, polices, composants
- [Chiffrement](docs/chiffrement.md) et [politique de sécurité](SECURITY.md)
- [Plan du projet](docs/plan-de-refonte.md), avec ce qui reste à vérifier avant une version stable

Un défaut, une idée : [ouvrez une issue](https://github.com/KyllianFF/kyfRev/issues). Pour une faille de sécurité,
passez par [le signalement privé](SECURITY.md).

## Développer

kyfRev est écrit en C# avec .NET 10 et WPF. L'éditeur de texte et celui des schémas sont en TypeScript, dans
[`tools/visual-editor`](tools/visual-editor) et [`tools/schema-editor`](tools/schema-editor) ; leur version construite est
dans le dépôt, si bien que compiler kyfRev ne demande pas Node.

Prérequis : Windows 11 (ou Windows 10 22H2), [PowerShell 7](https://learn.microsoft.com/powershell/),
git, et le SDK .NET indiqué dans [global.json](global.json).

Préparer le poste (crochets git, outils figés et vérifiés). Vos commits gardent votre identité : le script n'y touche pas, et
dit comment la régler si elle manque. Pour seulement compiler, il n'est pas nécessaire :

```powershell
pwsh tools/setup.ps1
```

Compiler, tester, vérifier. Une partie des essais pilote la vraie application : ne touchez ni au clavier ni à la souris
pendant qu'ils tournent.

```powershell
dotnet build KyfRev.slnx
dotnet test --solution KyfRev.slnx
dotnet format KyfRev.slnx --verify-no-changes
dotnet slopwatch analyze --no-baseline --fail-on warning
```

Lancer l'application, ou la galerie des composants du [design system](docs/design-system.md) :

```powershell
dotnet run --project src/KyfRev.App
dotnet run --project src/KyfRev.App -- --galerie
```

Vérifier un coffre existant, sans rien y écrire :

```powershell
dotnet run --project src/KyfRev.Cli -- verifier "$env:USERPROFILE\Documents\kyfRev\Coffre"
```

Tests de mutation du domaine (quelques minutes ; aussi disponibles à la demande dans
l'onglet Actions, workflow « Mutation ») :

```powershell
pwsh tools/mutation.ps1
```

Construire l'installateur (avec [Inno Setup 6](https://jrsoftware.org/isinfo.php), la 6.7.3
comme dans l'intégration continue), puis l'essayer sans droits administrateur : installation,
mise à jour, retour en arrière refusé, désinstallation, dans un dossier temporaire :

```powershell
$installateur = pwsh tools/installer.ps1
pwsh tools/installer-tests.ps1 -Installateur $installateur
```

Les tests du domaine comparent aussi l'implémentation C# au cœur Rust de la version 0.x, à
partir de vecteurs de référence versionnés : voir [tools/reference-vectors](tools/reference-vectors/README.md).

**Les contributions sont bienvenues.** [CONTRIBUTING.md](CONTRIBUTING.md) dit comment signaler un défaut, préparer votre copie
du dépôt et proposer une modification. Pour un changement visible ou important, commencez par
[une issue](https://github.com/KyllianFF/kyfRev/issues/new/choose).

## Licence

[MIT](LICENSE) © 2026 KyllianFF.

Le code repris d'autres projets garde sa licence : voir les avis de
[`KyfRev.Rendering`](src/KyfRev.Rendering/THIRD-PARTY-NOTICES.md), de
[l'éditeur de texte](src/KyfRev.Presentation.Wpf/Editing/THIRD-PARTY-NOTICES.md) et de
[l'éditeur de schémas](src/KyfRev.Presentation.Wpf/Schemas/THIRD-PARTY-NOTICES.md), et les licences des
[polices](src/KyfRev.DesignSystem/Fonts). L'installateur dépose ces fichiers, avec la licence de
kyfRev et les avis des paquets NuGet publiés, dans le dossier `licences` de l'application.
