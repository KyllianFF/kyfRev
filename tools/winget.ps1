#Requires -Version 7.0
<#
.SYNOPSIS
    Écrit les fiches winget de la dernière version annoncée, sans rien envoyer.

.DESCRIPTION
    Lit la version, sa date et l'empreinte de son installateur dans l'annonce signée (mise-a-jour/derniere.json), puis écrit
    les trois fichiers que demande le dépôt microsoft/winget-pkgs, dans artifacts/winget, sous le chemin qu'ils y auront.
    « winget validate » les contrôle ensuite, sans rien installer. À lancer une fois l'annonce fusionnée dans main.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$racine = Split-Path -Parent $PSScriptRoot
$annonce = Get-Content -Raw (Join-Path $racine 'mise-a-jour/derniere.json') | ConvertFrom-Json -DateKind String
$version = $annonce.version
$empreinte = $annonce.installateur.sha256.ToUpperInvariant()
if ($version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw "Version « $version » non conforme à SemVer." }
if ($empreinte -notmatch '^[0-9A-F]{64}$') { throw 'L''empreinte de l''annonce n''est pas un SHA-256.' }

$script = Get-Content -Raw (Join-Path $racine 'installer/kyfRev.iss')
if ($script -notmatch '#define AppGuid "([0-9A-F-]{36})"') { throw 'AppGuid est introuvable dans installer/kyfRev.iss.' }
$produit = "{$($Matches[1])}_is1"

$paquet = 'KyllianFF.kyfRev'
$schema = '1.28.0'
$depot = 'https://github.com/KyllianFF/kyfRev'
$site = 'https://kyllianff.github.io/kyfRev'
$beta = $version.Contains('-')
$resume = "$($beta ? 'Bêta ouverte. ' : '')Écrivez vos fiches de révision, kyfRev vous dit quand les revoir."
$etat = $beta ? "`n  kyfRev est en bêta ouverte : l'application évolue encore, et des défauts restent possibles." : ''

$fichiers = [ordered] @{
    "$paquet.yaml"              = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.version.$schema.schema.json
PackageIdentifier: $paquet
PackageVersion: $version
DefaultLocale: fr-FR
ManifestType: version
ManifestVersion: $schema
"@
    "$paquet.installer.yaml"    = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.installer.$schema.schema.json
PackageIdentifier: $paquet
PackageVersion: $version
MinimumOSVersion: 10.0.22000.0
InstallerType: inno
InstallModes:
- interactive
- silent
- silentWithProgress
UpgradeBehavior: install
ProductCode: '$produit'
ReleaseDate: $($annonce.publieLe)
Installers:
- Architecture: x64
  Scope: user
  InstallerUrl: $depot/releases/download/v$version/kyfRev-$version-installation.exe
  InstallerSha256: $empreinte
  InstallerSwitches:
    Custom: /CURRENTUSER
- Architecture: x64
  Scope: machine
  InstallerUrl: $depot/releases/download/v$version/kyfRev-$version-installation.exe
  InstallerSha256: $empreinte
  InstallerSwitches:
    Custom: /ALLUSERS
  ElevationRequirement: elevatesSelf
ManifestType: installer
ManifestVersion: $schema
"@
    "$paquet.locale.fr-FR.yaml" = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.defaultLocale.$schema.schema.json
PackageIdentifier: $paquet
PackageVersion: $version
PackageLocale: fr-FR
Publisher: KyllianFF
PublisherUrl: https://github.com/KyllianFF
PublisherSupportUrl: $depot/issues/new/choose
PrivacyUrl: $site/confidentialite/
PackageName: kyfRev
PackageUrl: $site/
License: MIT
LicenseUrl: $depot/blob/v$version/LICENSE
ShortDescription: $resume
Description: |-
  kyfRev sert à écrire ses fiches de révision et à les revoir au bon moment, selon la méthode des J. Les fiches restent des fichiers texte ordinaires, dans un dossier de l'ordinateur, sans compte ni publicité.$etat
Moniker: kyfrev
Tags:
- fiches
- markdown
- repetition-espacee
- revision
ReleaseNotesUrl: $depot/releases/tag/v$version
ManifestType: defaultLocale
ManifestVersion: $schema
"@
}

$sortie = Join-Path $racine "artifacts/winget/manifests/k/KyllianFF/kyfRev/$version"
New-Item -ItemType Directory -Force $sortie | Out-Null
foreach ($nom in $fichiers.Keys) { Set-Content -Path (Join-Path $sortie $nom) -Value $fichiers[$nom] -Encoding utf8NoBOM }

winget validate --manifest $sortie --disable-interactivity
if ($LASTEXITCODE -ne 0) { throw 'winget refuse ces fiches.' }
Write-Host "Fiches winget de la version $version : $sortie"
