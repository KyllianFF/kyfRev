# Publier une version

La publication se fait **en local**, pour que l'étiquette et la version GitHub soient au nom de KyllianFF. La CI construit les
fichiers ; le script les reprend sans rien reconstruire.

## 1. Préparer

Sur une branche `release/x.y.z` :

1. `<Version>` dans `Directory.Build.props` ;
2. dans `CHANGELOG.md`, renommer `[Non publié]` en `## [x.y.z] - AAAA-MM-JJ`, ouvrir une nouvelle section `[Non publié]`, et
   compléter les liens de comparaison en bas du fichier ;
3. demande de fusion, puis fusion dans main. La date du CHANGELOG entre dans l'installateur et dans l'exécutable : la fusion doit
   venir après elle.

## 2. Publier

Attendre que la CI de main soit verte, puis, sur main à jour :

```powershell
pwsh tools/publier-version.ps1
```

Le script vérifie que l'étiquette, la version et le CHANGELOG concordent, que le dossier est propre, que le commit est le dernier
de main et que sa CI est verte, puis il télécharge l'installateur et la version portable. Il dit ce qu'il ferait, sans rien
modifier. Si tout convient :

```powershell
pwsh tools/publier-version.ps1 -Publier
```

Il pose l'étiquette annotée `vx.y.z`, la pousse et crée la version GitHub, marquée préversion si le numéro a un suffixe. Une
étiquette qui ne concorde pas fait échouer le workflow « Étiquette ».

## 3. Annoncer

La recherche de mise à jour lit une annonce signée. Elle donne la version publiée, et la taille et l'empreinte SHA-256 de son
installateur : kyfRev télécharge l'installateur depuis la version GitHub, et ne lance que celui qui leur correspond. Avec votre
clé de publication, jamais rangée dans le dépôt, sur le poste où `tools/publier-version.ps1` a repris les fichiers :

```powershell
dotnet run tools/catalogue/catalogue.cs -- version C:\chemin\hors\du\depot\kyfrev-1.pem x.y.z
```

L'outil prend `artifacts/publication/x.y.z/kyfRev-x.y.z-installation.exe`, le fichier même qui a été publié, et vérifie sa
version ; un autre chemin se donne en dernier argument. Puis proposer `mise-a-jour/` dans une demande de fusion. Tant que
l'annonce n'est pas fusionnée dans main, aucune copie installée ne voit la nouvelle version.

Chaque copie retient la dernière annonce qu'elle a prise (`annonce-vue.json`, parmi les données du poste) et refuse une annonce
signée plus ancienne : une version plus ancienne, ou la même annoncée un jour plus tôt. C'est ce qui empêche de rejouer une
vieille annonce pour cacher une mise à jour. Une annonce ne se retire donc pas en remettant la précédente : les copies qui ont
vu la nouvelle la refuseraient. Pour revenir sur une version, en annoncer une plus récente.

## 4. Mettre le README à jour

Dans la même demande de fusion que l'annonce, et pas avant : tant que la version n'est pas publiée, le README l'annoncerait à
tort.

1. La note du haut : le numéro et la date de la version publiée. Pour une version stable, retirer aussi « préversion » et la
   phrase qui dit qu'il n'y en a pas encore.
2. Les mentions « prochaine version » (les chercher sans tenir compte des majuscules) : retirer celles des fonctions qui sont
   dans la version publiée, d'après sa section du CHANGELOG.
3. Les captures de `docs/captures/readme`, si l'application a changé d'allure : les mêmes vues, en clair et en « Ardoise », avec
   un contenu inventé, et leurs textes alternatifs. Si elles montrent la version publiée, retirer de la note du haut la phrase
   qui dit le contraire.

## 5. Microsoft Store

Le paquet se construit à part, sans rien changer à l'installateur ni à la version portable. Il n'est pas signé : le Store le
signe. Ne l'installez pas sur un poste pour l'essayer, le workflow est là pour ça.

1. Une fois le nom réservé dans l'Espace partenaires, reporter dans `installer/store/identite.json` ce qu'il donne sous
   « Identité du produit » : `nom` (`KyllianFF.kyfRev` est à confirmer), `editeur` et `nomEditeur`. Une identité qui ne
   concorde pas est refusée à l'envoi. Si `nom` change, `PackageIdentity.PackageName` change avec lui : un essai et
   `tools/store.ps1` refusent qu'ils diffèrent.
2. Une fois la version dans `main`, y lancer à la main le workflow « Microsoft Store » (« Run workflow », branche `main`), et
   vérifier que l'exécution porte sur le commit de la version. Il construit le paquet
   (`tools/store.ps1`), puis l'installe, le lance et le retire sur la machine de GitHub (`tools/store-tests.ps1`). Son résumé
   dit chaque contrôle « réussi », « échoué » ou « non vérifié » : ce qui n'est pas vérifié reste à regarder.
3. Reprendre `paquet-store` de cette exécution-là, jamais d'une exécution lancée par une demande de fusion ni d'une autre
   branche : `kyfRev-<version>-store.msix` et son empreinte. Comparer les deux avant l'envoi :
   `(Get-FileHash <paquet>.msix -Algorithm SHA256).Hash` doit donner ce que dit le fichier `.sha256`, à la casse près.
4. L'envoyer dans l'Espace partenaires, qui demande pourquoi le paquet veut `runFullTrust` : c'est une application de bureau.

Le Store n'accepte que des numéros à quatre parties, dont la dernière est à lui, et qui augmentent toujours
(`tools/numero-store.ps1`) :

| Version | Numéro du paquet | Exemple |
| --- | --- | --- |
| `a.b.c-beta.n`, n de 1 à 98 | `a.b.(c × 100 + n).0` | 1.1.0-beta.7 : 1.1.7.0 |
| `a.b.c` | `a.b.(c × 100 + 99).0` | 1.1.0 : 1.1.99.0 |

Toute autre forme est refusée. Un numéro envoyé ne se reprend pas : pour corriger un paquet déjà publié, il faut une nouvelle
version.

## 6. winget

Une application publique du Microsoft Store se trouve aussi avec winget, par la source `msstore`. Pour que
`winget install KyllianFF.kyfRev` prenne l'installateur de GitHub, la version doit être proposée au dépôt
[microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs) :

1. L'annonce fusionnée dans main (étape 3), écrire et contrôler les trois fiches, sans rien installer ni envoyer :
   `pwsh tools/winget.ps1`. L'empreinte vient de l'annonce signée.
2. Copier `artifacts/winget/manifests` dans une copie du dépôt de Microsoft, et y ouvrir une demande de fusion : une seule
   version par demande. La première fois, Microsoft demande d'accepter son accord de contribution, en personne.
3. N'écrire la commande dans le README et sur le site qu'une fois la demande acceptée.

L'identifiant reste le même pour les bêtas et les versions stables : winget range `1.1.0-beta.8` avant `1.1.0`.
