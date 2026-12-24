# Contribuer à kyfRev

Merci de vouloir aider. Vous pouvez signaler une anomalie, demander une fonctionnalité, corriger la documentation ou modifier le code.
Le projet est en français : l'interface, la documentation et les messages de commit. Le [code de conduite](CODE_OF_CONDUCT.md)
s'applique à tous les échanges.

- [Signaler une anomalie ou demander une fonctionnalité](#signaler-une-anomalie-ou-demander-une-fonctionnalité)
- [Signaler une faille de sécurité](#signaler-une-faille-de-sécurité)
- [Préparer votre poste](#préparer-votre-poste)
- [Proposer une modification](#proposer-une-modification)
- [Après l'ouverture](#après-louverture)
- [Dépendances](#dépendances)
- [Licence de vos contributions](#licence-de-vos-contributions)
- [Pour le mainteneur](#pour-le-mainteneur)

## Signaler une anomalie ou demander une fonctionnalité

[Ouvrez une issue](https://github.com/KyllianFF/kyfRev/issues/new/choose) : un modèle vous guide pour chaque cas.
Les issues sont publiques : n'y joignez ni votre coffre, ni une fiche personnelle.

**Pour tout changement visible ou important, commencez par une issue**, avant d'écrire du code. L'apparence de kyfRev se
valide avant d'être codée, sur une maquette ou une description : vous éviterez un travail qui ne pourrait pas être repris.
Une faute de frappe, un lien mort ou un petit correctif peuvent venir directement en demande de fusion (pull request).

## Signaler une faille de sécurité

Ne la décrivez pas dans une issue ni dans une demande de fusion. Signalez-la en privé : [SECURITY.md](SECURITY.md) dit
comment.

## Préparer votre poste

Il vous faut Windows 11 (ou Windows 10 22H2), [PowerShell 7](https://learn.microsoft.com/powershell/), git et le SDK .NET
indiqué dans [global.json](global.json). Node 24 ne sert que si vous modifiez l'éditeur de texte (`tools/visual-editor`) ou
celui des schémas (`tools/schema-editor`).

1. Créez votre copie du dépôt sur GitHub, avec le bouton « Fork ».
2. Clonez-la, puis préparez-la :

   ```powershell
   git clone https://github.com/<votre-compte>/kyfRev.git
   cd kyfRev
   git remote add upstream https://github.com/KyllianFF/kyfRev.git
   pwsh tools/setup.ps1
   ```

`tools/setup.ps1` active les crochets git de `.githooks/`, règle les fins de ligne et `git pull` pour ce dépôt seulement,
et installe les outils figés : gitleaks dans `.tools/`, les outils .NET de `.config/dotnet-tools.json`. Vous pouvez le
relancer sans risque.

Pour essayer l'application sans toucher à vos propres fiches, créez un coffre de données inventées avec
[`tools/coffre-essai`](tools/coffre-essai/README.md), puis lancez kyfRev et ouvrez ce coffre depuis l'accueil :

```powershell
dotnet run tools/coffre-essai/coffre-essai.cs -- "$env:TEMP\kyfRev-essai\Coffre"
dotnet run --project src/KyfRev.App
```

### Votre identité

Vos commits portent **votre** nom, ou votre pseudonyme, et votre adresse. Le script ne les choisit pas pour vous : s'ils
manquent, il dit comment les régler.

L'adresse d'un commit est publique et le reste. Mieux vaut prendre l'adresse « noreply » de GitHub, qui ne révèle pas la
vôtre : elle est dans les réglages de votre compte, à la page « Emails ». Pour ce dépôt seulement :

```powershell
git config user.name "Votre nom ou pseudonyme"
git config user.email "<votre adresse noreply>"
```

Si vous avez travaillé à plusieurs, les lignes `Co-authored-by` sont admises.

## Proposer une modification

### Créer une branche

Partez de la dernière version de `main`, et gardez une seule modification par branche :

```powershell
git fetch upstream
git switch --no-track -c fix/mon-sujet upstream/main
```

Le nom de la branche est de la forme `<type>/<sujet>`, le sujet en minuscules sans accent (lettres, chiffres, `.`, `_`, `-`) :

| Type | Usage |
|---|---|
| `feature/` | Nouvelle fonction |
| `fix/` | Correctif |
| `refactor/` | Restructuration sans changement de comportement |
| `docs/` | Documentation |
| `test/` | Tests seuls |
| `chore/` | Outillage, dépendances, intégration continue |
| `hotfix/` | Correctif urgent d'une version publiée, tiré de son étiquette (mainteneur) |
| `release/` | Préparation d'une version, `release/1.0.0` par exemple (mainteneur) |

Ce nom est vérifié à l'envoi, puis par l'intégration continue, y compris pour une branche venue d'un fork. Ne travaillez pas
directement sur `main` : l'envoi serait refusé. Si vous modifiez un fichier depuis le site de GitHub, remplacez le nom qu'il
propose (`patch-1`) par un nom de cette forme.

### Écrire le code et les commits

- L'interface est en français ; les identifiants du code C# sont en anglais. Le [glossaire](docs/glossaire.md) donne les
  correspondances.
- Ce qui se voit reprend les couleurs, les polices et les composants du [design system](docs/design-system.md), et reste
  lisible dans une fenêtre étroite (470 × 540) comme très large, dans chaque thème et en contraste élevé.
- La première ligne d'un commit dit ce qui change, en français ; la suite dit pourquoi, si cela ne va pas de soi. Vos
  commits entrent tels quels dans l'historique de `main`.
- Si l'utilisateur voit la différence, ajoutez une entrée à la rubrique `[Non publié]` du [CHANGELOG](CHANGELOG.md).
- Aucun secret (mot de passe, clé, jeton) dans un commit : gitleaks le bloque avant le commit, et l'intégration continue
  refait le contrôle.

### Vérifier avant d'envoyer

```powershell
dotnet build KyfRev.slnx
dotnet test --project tests/KyfRev.Domain.Tests
dotnet format KyfRev.slnx --verify-no-changes
dotnet slopwatch analyze --no-baseline --fail-on warning
```

Remplacez `KyfRev.Domain.Tests` par les projets de `tests/` qui couvrent ce que vous avez modifié.

**Vous n'avez pas à lancer la suite complète** (`dotnet test --solution KyfRev.slnx`). Elle contient `KyfRev.Acceptance.Tests`,
qui ouvre la vraie application et tape de vraies touches : il ne faut alors toucher ni au clavier ni à la souris.
L'intégration continue la lance de toute façon.

Elle vérifie aussi ces points :

- la couverture reste d'au moins 95 % des lignes dans chaque module. Si Smart App Control vous empêche de la mesurer sur
  votre poste, lisez-la dans le fichier « couverture » que l'intégration continue joint à ses résultats ;
- slopwatch ne signale rien : aucun test désactivé, aucun avertissement masqué, aucune exception avalée, aucune version de
  paquet hors de `Directory.Packages.props` ;
- l'éditeur de texte et celui des schémas correspondent à leurs sources. Si vous modifiez l'un d'eux, lancez dans son dossier
  `npm ci --ignore-scripts`, `npm run check`, `npm test` et `npm run build`, puis ajoutez au commit les fichiers construits
  dans `src/KyfRev.Presentation.Wpf`.

Une modification du domaine (`src/KyfRev.Domain`) garde en plus un score de mutation d'au moins 80 % :
`pwsh tools/mutation.ps1` le mesure, en quelques minutes.

### Ouvrir la demande de fusion

```powershell
git push -u origin fix/mon-sujet
```

Ouvrez ensuite la demande sur GitHub, vers la branche `main` de `KyllianFF/kyfRev`, et remplissez le modèle : ce qui
change et pourquoi, l'issue liée, ce que vous avez vérifié et ce que vous n'avez pas pu vérifier. Joignez des captures si
cela se voit.

Tant que le travail n'est pas fini, ouvrez-la en brouillon. La compilation et les essais ne tournent que sur une demande
prête.

## Après l'ouverture

1. **L'intégration continue vérifie votre demande.** Une demande venue d'un fork passe les mêmes contrôles que les autres.
   Pour votre première contribution, GitHub attend que le mainteneur autorise ces contrôles : il est normal qu'ils ne
   démarrent pas tout de suite.
2. **Le mainteneur relit.** La réponse peut tarder, et une proposition peut être refusée, surtout si elle n'a pas été discutée
   avant. S'il demande un changement, ajoutez des commits à la même branche : la demande se met à jour et les contrôles
   repartent. Si `main` a avancé et qu'il y a un conflit, fusionnez `upstream/main` dans votre branche.
3. **Si la proposition est retenue, le mainteneur la fusionne**, une fois les contrôles verts. Vos commits entrent dans `main`
   sans être réécrits ni regroupés, et vous en restez l'auteur.

## Dépendances

Avant d'ajouter une dépendance, parlez-en dans une issue.

- Versions définies uniquement dans `Directory.Packages.props`, ajoutées par `dotnet add package`. Joignez au commit les
  fichiers `packages.lock.json` qui changent : l'intégration continue refuse un verrou qui n'est pas à jour.
- Une version n'est adoptée que si elle est publiée depuis au moins **14 jours**, sous licence permissive. L'audit NuGet
  bloque la compilation à la moindre vulnérabilité connue.
- Un paquet publié avec l'application livre le texte de sa licence, ou celui-ci est rangé dans `installer/licences-nuget` :
  sans lui, `tools/avis-nuget.ps1` arrête la construction de l'installateur.
- Les actions GitHub sont épinglées par empreinte de commit.

## Licence de vos contributions

kyfRev est sous [licence MIT](LICENSE). En proposant une modification, vous acceptez qu'elle soit publiée sous cette même
licence, et vous confirmez que vous en avez le droit. Si vous reprenez du code d'un autre projet, dites-le dans la demande de
fusion, avec son adresse et sa licence.

## Pour le mainteneur

Cette partie ne concerne que la personne qui fusionne et publie.

### Exiger une identité sur son poste

`git config kyfrev.identite "Nom <courriel>"` est un réglage local et facultatif. Le crochet `commit-msg` refuse alors, sur
ce poste seulement, tout commit fait sous une autre identité, toute ligne `Co-authored-by` et toute adresse web en ligne
finale. Git ne lance pas ce crochet pour un `cherry-pick` ni un `rebase`.

### Relire la demande d'un inconnu

Lisez d'abord ses modifications sur GitHub, en particulier `.github/workflows`, `.githooks` et `tools`, avant d'autoriser les
contrôles : ils exécutent le code proposé. Puis fusionnez-la sur GitHub : rien ne s'exécute alors sur votre poste.

Ouvrir sa branche en local peut exécuter ses propres crochets git, avant même de compiler. Si vous en avez besoin, faites
d'abord pointer `core.hooksPath` vers le dossier `.githooks` d'un arbre de travail qui reste sur `main`.

### Fusionner dans main

`main` ne reçoit que des fusions sans avance rapide de branches bien nommées. Deux façons de faire :

- sur GitHub, avec « Create a merge commit », jamais « Squash and merge » ni « Rebase and merge » ;
- en local, pour vos propres branches :

  ```powershell
  git switch main
  git pull
  git merge --no-ff feature/mon-sujet
  git push
  ```

  La demande de fusion est marquée fusionnée après l'envoi.

Le crochet `pre-push` et l'intégration continue refusent tout commit fait directement sur `main` et toute fusion d'une branche
mal nommée.

### Brouillons et branches empilées

Un envoi sur une branche ne lance que la gouvernance. Les jobs sur Windows, longs (une quarantaine de minutes), ne tournent que
sur une demande de fusion prête et sur `main`. Pour plusieurs branches empilées, seule la dernière a besoin d'être prête, et de
viser `main` : elle contient les autres, et `main` ne reçoit qu'un envoi une fois toutes les fusions faites.

### Vérifier sans l'intégration continue

Quand elle ne peut pas tourner, `tools/verification-sandbox.ps1` refait ses étapes sur le commit en
cours dans Windows Sandbox, un Windows vierge et jetable, et finit par un bilan : Smart App Control n'y bloque pas les
assemblys tout juste compilées, et le poste reste utilisable.

`tools/verification-locale.ps1` fait la même chose directement sur le poste, si Windows Sandbox n'est pas activé. Ses scénarios
tapent alors de vraies touches : il ne faut toucher ni au clavier ni à la souris pendant ce temps, ou passer `-SansClavier`.

Dans les deux cas, ce qui n'a pas pu être essayé est marqué « non vérifié », et non réussi.

### Versions

- [Versionnement sémantique](https://semver.org/lang/fr/) strict. La version a une source unique : `<Version>` dans
  `Directory.Build.props`.
- Préversions `x.y.z-alpha.N` puis `x.y.z-beta.N`, puis `x.y.z`. La série `1.0.0` s'est arrêtée à `1.0.0-beta.1` : des
  fonctions s'y sont ajoutées avant sa sortie, et les préversions sont passées à `1.1.0-beta.N`. La première version stable
  prend le numéro de la série de préversions en cours, à la parité avec la 0.x (plan, J11).
- Une version se prépare dans `release/x.y.z` : version, section datée du CHANGELOG, puis fusion dans `main` et étiquette
  annotée `vX.Y.Z` créée en local. [Publier une version](docs/publier-une-version.md) donne chaque étape.
