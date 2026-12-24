#Requires -Version 7.0
<#
.SYNOPSIS
    Construit le paquet de kyfRev pour le Microsoft Store : artifacts/store/kyfRev-<version>-store.msix.

.DESCRIPTION
    - publie l'application, sans kyfrev-coffre (tools/publier-application.ps1) ;
    - n'en garde que ce qui sert au paquet : ni symboles, ni fichiers d'un autre mode, ni autre architecture ;
    - y ajoute les licences, comme l'installateur ;
    - génère les images depuis assets/icon (tools/icon/icon.cs) et leur index (makepri) ;
    - écrit le manifeste depuis installer/store/AppxManifest.xml, avec l'identité et le numéro du Store
      (tools/numero-store.ps1) ;
    - fait le paquet (makeappx) et écrit son empreinte SHA-256 à côté de lui.
    Le paquet n'est pas signé : le Store le signe. Rien n'est installé. WebView2 n'y est pas : Windows 11 l'a, et sans lui
    kyfRev le dit. Le chemin du paquet est le résultat du script.

    Il faut le SDK de Windows (makepri et makeappx), dans son dossier habituel.

.PARAMETER Nom
    Le nom du paquet, réservé dans l'Espace partenaires ; par défaut, celui d'installer/store/identite.json.

.PARAMETER Editeur
    L'éditeur (« CN=… ») que donne l'Espace partenaires ; par défaut, celui d'installer/store/identite.json.

.PARAMETER NomEditeur
    Le nom d'éditeur affiché ; par défaut, celui d'installer/store/identite.json.
#>
[CmdletBinding()]
param(
    [string] $Nom,
    [string] $Editeur,
    [string] $NomEditeur
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$racine = Split-Path -Parent $PSScriptRoot
$modeles = Join-Path $racine 'installer\store'
$sortie = Join-Path $racine 'artifacts\store'
$publication = Join-Path $sortie 'application'
$contenu = Join-Path $sortie 'contenu'

$identite = Get-Content -Raw -Encoding utf8 (Join-Path $modeles 'identite.json') | ConvertFrom-Json
if (-not $Nom) { $Nom = $identite.nom }
if (-not $Editeur) { $Editeur = $identite.editeur }
if (-not $NomEditeur) { $NomEditeur = $identite.nomEditeur }
# Sous un autre nom, kyfRev ne se saurait pas venu du Store, et écrirait à côté de son exécutable.
$attendu = Get-Content -Raw -Encoding utf8 (Join-Path $racine 'src\KyfRev.Infrastructure.Windows\PackageIdentity.cs')
if (-not $attendu.Contains("PackageName = `"$Nom`";")) { throw "Le nom « $Nom » n'est pas celui que kyfRev attend : changez aussi PackageIdentity.PackageName." }

# Le SDK de Windows le plus récent de ce poste.
$sdk = Get-ChildItem (Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin') -Directory -Filter '10.*' -ErrorAction SilentlyContinue |
    Where-Object { Test-Path (Join-Path $_.FullName 'x64\makeappx.exe') } |
    Sort-Object { [version] $_.Name } | Select-Object -Last 1
if (-not $sdk) { throw 'Le SDK de Windows (makeappx.exe) est introuvable : installez-le.' }
$outils = Join-Path $sdk.FullName 'x64'

if (Test-Path $sortie) { Remove-Item -Recurse -Force $sortie }
$version = (& (Join-Path $PSScriptRoot 'publier-application.ps1') -Destination $publication -SansOutil).Version
$numero = & (Join-Path $PSScriptRoot 'numero-store.ps1') -Version $version

# Les images et leur index, seuls dans le dossier : makepri range tout ce qu'il y trouve.
New-Item -ItemType Directory -Force $contenu | Out-Null
dotnet run (Join-Path $racine 'tools\icon\icon.cs') -- $racine (Join-Path $contenu 'Images') | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Images du paquet impossibles à générer.' }

$manifeste = Join-Path $contenu 'AppxManifest.xml'
$document = [Xml.XmlDocument]::new()
$document.PreserveWhitespace = $true
$document.Load((Join-Path $modeles 'AppxManifest.xml'))
$document.Package.Identity.Name = $Nom
$document.Package.Identity.Publisher = $Editeur
$document.Package.Identity.Version = $numero
$document.Package.Properties.PublisherDisplayName = $NomEditeur
$document.Save($manifeste)

& (Join-Path $outils 'makepri.exe') new /pr $contenu /cf (Join-Path $modeles 'priconfig.xml') /mn $manifeste /of (Join-Path $contenu 'resources.pri') /o | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Index des images impossible (makepri).' }

# L'application, sans ce qui ne sert pas dans le paquet. Les polices sont dans les assemblys : Fonts ne contient que leurs
# licences, copiées plus bas. installation.json et portable.json diraient un autre mode.
foreach ($fichier in Get-ChildItem $publication -Recurse -File -Force) {
    $relatif = [IO.Path]::GetRelativePath($publication, $fichier.FullName)
    if ($relatif -like '*.pdb' -or $relatif -like 'Fonts\*' -or $relatif -like 'kyfrev-coffre*' -or
        $relatif -in 'installation.json', 'portable.json' -or
        ($relatif -like 'runtimes\*' -and $relatif -notlike 'runtimes\win-x64\*')) {
        continue
    }
    $cible = Join-Path $contenu $relatif
    New-Item -ItemType Directory -Force (Split-Path -Parent $cible) | Out-Null
    Copy-Item -LiteralPath $fichier.FullName $cible
}

# Les mêmes licences que l'installateur (installer/kyfRev.iss) ; l'avis des paquets NuGet y est déjà.
$licences = Join-Path $contenu 'licences'
Copy-Item (Join-Path $racine 'LICENSE') (Join-Path $licences 'LICENSE.txt')
Copy-Item (Join-Path $racine 'src\KyfRev.Rendering\THIRD-PARTY-NOTICES.md') (Join-Path $licences 'THIRD-PARTY-NOTICES-rendu.md')
Copy-Item (Join-Path $racine 'src\KyfRev.Presentation.Wpf\Editing\THIRD-PARTY-NOTICES.md') (Join-Path $licences 'THIRD-PARTY-NOTICES-editeur.md')
Copy-Item (Join-Path $racine 'src\KyfRev.Presentation.Wpf\Schemas\THIRD-PARTY-NOTICES.md') (Join-Path $licences 'THIRD-PARTY-NOTICES-schemas.md')
Copy-Item (Join-Path $racine 'src\KyfRev.DesignSystem\Fonts\OFL-*.txt') $licences

$paquet = Join-Path $sortie "kyfRev-$version-store.msix"
& (Join-Path $outils 'makeappx.exe') pack /d $contenu /p $paquet /h SHA256 /o | Select-Object -Last 3 | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Paquet impossible (makeappx).' }

$empreinte = (Get-FileHash $paquet -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$paquet.sha256", "$empreinte  $(Split-Path -Leaf $paquet)`n", [Text.UTF8Encoding]::new($false))
$fichiers = @(Get-ChildItem $contenu -Recurse -File).Count
Write-Host "kyfRev $version, paquet $numero : $fichiers fichiers, $([Math]::Round((Get-Item $paquet).Length / 1MB, 1)) Mo, SHA-256 $empreinte"

# Seul résultat du script : le chemin du paquet.
$paquet
