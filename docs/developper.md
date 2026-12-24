# Développer kyfRev

kyfRev est écrit en C# avec .NET 10 et WPF. L'éditeur de texte et celui des schémas sont en TypeScript, dans
[`tools/visual-editor`](../tools/visual-editor) et [`tools/schema-editor`](../tools/schema-editor) ; leur version construite est
dans le dépôt, si bien que compiler kyfRev ne demande pas Node.

Prérequis : Windows 11 (ou Windows 10 22H2), [PowerShell 7](https://learn.microsoft.com/powershell/),
git, et le SDK .NET indiqué dans [global.json](../global.json).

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

Lancer l'application, ou la galerie des composants du [design system](design-system.md) :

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
partir de vecteurs de référence versionnés : voir [tools/reference-vectors](../tools/reference-vectors/README.md).

Pour proposer une modification : [CONTRIBUTING.md](../CONTRIBUTING.md).
