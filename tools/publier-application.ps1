#Requires -Version 7.0
<#
.SYNOPSIS
    Publie kyfRev et ce qu'il lui faut, prêt à être mis dans un installateur ou un paquet.

.DESCRIPTION
    Lancé par tools/installer.ps1 et tools/store.ps1 :
    - lit la version (Directory.Build.props) et, si elle est publiée, sa date dans la section
      datée du CHANGELOG ;
    - publie l'application autonome (runtime .NET inclus, Windows x64), la date de publication
      inscrite dans les métadonnées de l'exécutable (ReleaseDate) ;
    - y ajoute kyfrev-coffre, l'outil en ligne de commande du coffre ;
    - écrit dans la publication les avis des paquets NuGet publiés (tools/avis-nuget.ps1).
    Son résultat : Version, et DateTexte (« 8 novembre 2026 »), vide si la version n'est pas publiée.

.PARAMETER Destination
    Le dossier de la publication ; il est vidé d'abord.

.PARAMETER Version
    Pour les essais seulement : remplace la version du dépôt.

.PARAMETER SansOutil
    Sans kyfrev-coffre.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Destination,
    [string] $Version,
    [switch] $SansOutil
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$racine = Split-Path -Parent $PSScriptRoot

if (-not $Version) {
    $Version = dotnet msbuild (Join-Path $racine 'src\KyfRev.App\KyfRev.App.csproj') -getProperty:Version
    if ($LASTEXITCODE -ne 0) { throw 'Version du dépôt illisible.' }
    $Version = $Version.Trim()
}
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw "Version « $Version » non conforme à SemVer." }

# Date de publication : « ## [1.0.0-alpha.1] - 2026-11-15 » dans le CHANGELOG.
$section = Select-String -Path (Join-Path $racine 'CHANGELOG.md') -Pattern ('^## \[' + [regex]::Escape($Version) + '\] - (\d{4}-\d{2}-\d{2})$') |
    Select-Object -First 1
$date = $null
$dateTexte = $null
if ($section) {
    $date = $section.Matches[0].Groups[1].Value
    $jour = [DateOnly]::ParseExact($date, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)
    $francais = [Globalization.CultureInfo]::GetCultureInfo('fr-FR')
    $dateTexte = ($jour.Day -eq 1 ? '1er' : "$($jour.Day)") + ' ' + $jour.ToString('MMMM yyyy', $francais)
}

Write-Host "kyfRev $Version$($dateTexte ? ", publiée le $dateTexte" : ', non publiée')"

if (Test-Path $Destination) { Remove-Item -Recurse -Force $Destination }
$publication = @(
    'publish', (Join-Path $racine 'src\KyfRev.App\KyfRev.App.csproj'),
    '--configuration', 'Release', '--self-contained', '--output', $Destination,
    "-p:Version=$Version"
)
if ($date) { $publication += "-p:ReleaseDate=$date" }
dotnet @publication | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Publication de l''application impossible.' }
# libsodium (le chiffrement des coffres, par NSec) charge VCRUNTIME140.dll, que seul le Redistribuable Visual C++ met dans
# Windows ; la publication n'en porte qu'une copie renommée, pour .NET. Sans lui, sur un poste qui ne l'a pas, aucun coffre
# chiffré ne se crée ni ne s'ouvre : il est livré à côté de l'application.
$runtimeVc = Join-Path $env:SystemRoot 'System32\vcruntime140.dll'
if (-not (Test-Path $runtimeVc)) { throw 'vcruntime140.dll est introuvable : installez le Redistribuable Visual C++ sur ce poste.' }
Copy-Item $runtimeVc $Destination

# kyfrev-coffre, l'outil en ligne de commande du coffre, est livré à côté de l'application installée.
if (-not $SansOutil) {
    $outil = @(
        'publish', (Join-Path $racine 'src\KyfRev.Cli\KyfRev.Cli.csproj'),
        '--configuration', 'Release', '--self-contained', '--output', $Destination,
        "-p:Version=$Version"
    )
    dotnet @outil | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Publication de kyfrev-coffre impossible.' }
}
& (Join-Path $PSScriptRoot 'avis-nuget.ps1') -Publication $Destination

[pscustomobject]@{ Version = $Version; DateTexte = $dateTexte }
