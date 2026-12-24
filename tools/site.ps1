#Requires -Version 7.0
<#
.SYNOPSIS
    Prépare le site public de kyfRev : copie site/ vers artifacts/site, à jour de la dernière version publiée.

.DESCRIPTION
    Le site est fait de fichiers écrits à la main : rien n'est construit. Ce script les copie, sans les essais ni les
    réglages, et inscrit dans index.html la version, la date, les tailles, les adresses et les empreintes de la version
    publiée la plus récente sur GitHub (les préversions comptent, les brouillons non). Les sources gardent des valeurs
    justes à leur date : ouvrir site/ directement marche aussi.

    Les endroits à remplir portent data-p="…" (texte) ou data-p-href="…" (adresse). Le script s'arrête si l'un d'eux
    manque, si une valeur n'a pas la forme attendue, ou s'il reste une trace de l'ancienne version.

    L'installateur est comparé à l'annonce signée du dépôt (mise-a-jour/derniere.json). Même version : l'empreinte et la
    taille doivent être les mêmes, sinon le script s'arrête. Autre version : il ne peut pas comparer, et le dit.

    Le lien vers le Microsoft Store est masqué tant que « microsoftStore » est vide dans site/reglages.json.

.PARAMETER Etiquette
    Une version précise (v1.1.0-beta.7), au lieu de la plus récente.

.PARAMETER Publication
    Un fichier JSON au format de « gh release view --json tagName,isPrerelease,publishedAt,url,assets », au lieu
    d'interroger GitHub.

.PARAMETER SansPublication
    Copie les fichiers avec les valeurs des sources, sans interroger GitHub.

.PARAMETER Depot
    Le dépôt des publications.

.EXAMPLE
    pwsh tools/site.ps1
    node site/essais/serveur.mjs artifacts/site
#>
[CmdletBinding(DefaultParameterSetName = 'Recente')]
param(
    [Parameter(ParameterSetName = 'Etiquette', Mandatory)] [string] $Etiquette,
    [Parameter(ParameterSetName = 'Fichier', Mandatory)] [string] $Publication,
    [Parameter(ParameterSetName = 'Sans', Mandatory)] [switch] $SansPublication,
    [string] $Depot = 'KyllianFF/kyfRev'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$racine = Split-Path $PSScriptRoot -Parent
$source = Join-Path $racine 'site'
$sortie = Join-Path $racine 'artifacts' 'site'
$francais = [cultureinfo]::GetCultureInfo('fr-FR')

function Read-Github([string[]] $Arguments) {
    $texte = & gh @Arguments
    if ($LASTEXITCODE -ne 0) { throw "gh $($Arguments -join ' ') a échoué (code $LASTEXITCODE)." }
    return $texte | ConvertFrom-Json
}

function Get-Publication {
    if ($Publication) { return Get-Content -Raw -LiteralPath $Publication | ConvertFrom-Json }
    $nom = $Etiquette
    if (-not $nom) {
        $toutes = Read-Github 'release', 'list', '--repo', $Depot, '--exclude-drafts', '--limit', '50', '--json', 'tagName,publishedAt'
        $nom = ($toutes | Sort-Object publishedAt -Descending | Select-Object -First 1).tagName
        if (-not $nom) { throw "Aucune version publiée dans $Depot." }
    }
    return Read-Github 'release', 'view', $nom, '--repo', $Depot, '--json', 'tagName,isPrerelease,publishedAt,url,assets'
}

function Get-Fichier($Version, [string] $Nom) {
    $fichier = @($Version.assets | Where-Object name -eq $Nom)
    if ($fichier.Count -ne 1) { throw "$($Version.tagName) n'a pas de fichier $Nom." }
    $adresse = "https://github.com/$Depot/releases/download/$($Version.tagName)/$Nom"
    if ($fichier[0].url -ne $adresse) { throw "Adresse inattendue pour $Nom : $($fichier[0].url)" }
    if ($fichier[0].digest -cnotmatch '^sha256:([0-9a-f]{64})$') { throw "Empreinte absente ou illisible pour $Nom." }
    return @{ Nom = $Nom; Adresse = $adresse; Empreinte = $Matches[1]; Octets = [long] $fichier[0].size; Taille = [string]::Format($francais, '{0:N1} Mo', $fichier[0].size / 1MB) }
}

# L'annonce est signée à la main, à part de la publication : un installateur remplacé sur GitHub ne lui correspond plus.
function Assert-Annonce([string] $Version, $Installateur) {
    $chemin = Join-Path $racine 'mise-a-jour' 'derniere.json'
    $annonce = Get-Content -Raw -LiteralPath $chemin | ConvertFrom-Json
    if ($annonce.version -cne $Version) {
        $sens = [semver] $Version -gt [semver] $annonce.version ? 'plus récente' : 'plus ancienne'
        Write-Warning "La $Version est $sens que l'annonce signée ($($annonce.version)) : l'installateur n'a pas pu lui être comparé."
        return
    }
    $attendu = $annonce.installateur
    if ($Installateur.Empreinte -cne $attendu.sha256 -or $Installateur.Octets -ne $attendu.taille) {
        throw ("L'installateur de la $Version sur GitHub n'est pas celui de l'annonce signée (mise-a-jour/derniere.json). " +
            "Annonce : $($attendu.sha256), $($attendu.taille) octets. GitHub : $($Installateur.Empreinte), $($Installateur.Octets) octets. " +
            "Le site n'est pas préparé.")
    }
    Write-Output "Installateur : le même que dans l'annonce signée."
}

# Remplace ce que le motif trouve entre ses deux groupes ; un motif qui ne trouve rien est une erreur, pas un oubli.
function Set-Endroit([string] $Texte, [string] $Motif, [string] $Valeur, [string] $Nom) {
    $script:trouves = 0
    $resultat = [regex]::Replace($Texte, $Motif, { param($m) $script:trouves++; $m.Groups[1].Value + $Valeur + $m.Groups[2].Value })
    if ($script:trouves -eq 0) { throw "index.html n'a plus d'endroit pour « $Nom »." }
    return $resultat
}

if (Test-Path -LiteralPath $sortie) { Remove-Item -LiteralPath $sortie -Recurse -Force }
$null = New-Item -ItemType Directory -Path $sortie
Get-ChildItem -LiteralPath $source | Where-Object Name -notin 'essais', 'reglages.json' |
    Copy-Item -Destination $sortie -Recurse

$page = Join-Path $sortie 'index.html'
$html = Get-Content -Raw -LiteralPath $page
$ancienne = [regex]::Match($html, '"softwareVersion": "([^"]+)"').Groups[1].Value

if (-not $SansPublication) {
    $v = Get-Publication
    if ($v.tagName -cnotmatch '^v(\d+\.\d+\.\d+(?:-[0-9A-Za-z.]+)?)$') { throw "Étiquette inattendue : $($v.tagName)" }
    $version = $Matches[1]
    $installateur = Get-Fichier $v "kyfRev-$version-installation.exe"
    $portable = Get-Fichier $v "kyfRev-$version-portable.zip"
    Assert-Annonce $version $installateur
    $jour = ([datetime] $v.publishedAt).ToUniversalTime()
    $date = $jour.ToString('d MMMM yyyy', $francais) -replace '^1 ', '1er '
    $iso = $jour.ToString('yyyy-MM-dd')
    $page_version = "https://github.com/$Depot/releases/tag/$($v.tagName)"

    $textes = [ordered]@{
        'canal' = $v.isPrerelease ? 'Préversion' : 'Version'
        'version' = $version
        'date' = $date
        'taille' = $installateur.Taille -replace ' ', '&nbsp;'
        'taille-portable' = $portable.Taille -replace ' ', '&nbsp;'
        'nom' = $installateur.Nom
        'empreinte' = $installateur.Empreinte
        'empreinte-portable' = $portable.Empreinte
    }
    foreach ($nom in $textes.Keys) { $html = Set-Endroit $html "(<[^>]*\sdata-p=`"$nom`"[^>]*>)[^<]*(<)" $textes[$nom] $nom }

    $adresses = [ordered]@{ 'installateur' = $installateur.Adresse; 'portable' = $portable.Adresse; 'page' = $page_version }
    foreach ($nom in $adresses.Keys) { $html = Set-Endroit $html "(data-p-href=`"$nom`" href=`")[^`"]*(`")" $adresses[$nom] $nom }

    $donnees = [ordered]@{
        'softwareVersion' = $version; 'datePublished' = $iso; 'fileSize' = $installateur.Taille
        'downloadUrl' = $installateur.Adresse; 'releaseNotes' = $page_version
    }
    foreach ($nom in $donnees.Keys) { $html = Set-Endroit $html "(`"$nom`": `")[^`"]*(`")" $donnees[$nom] $nom }

    $html = Set-Endroit $html '(data-p="date" datetime=")[^"]*(")' $iso 'datetime'
    $html = Set-Endroit $html '(<html [^>]*data-canal=")[^"]*(")' ($v.isPrerelease ? 'preversion' : 'stable') 'data-canal'
    if ($version -cne $ancienne -and $html -cmatch "(?<![\w.-])v?$([regex]::Escape($ancienne))(?![\w-]|\.\d)") {
        throw "index.html parle encore de la $ancienne."
    }
    Write-Output "Version : $version, du $date, $($installateur.Taille)."
}

$boutique = (Get-Content -Raw -LiteralPath (Join-Path $source 'reglages.json') | ConvertFrom-Json).microsoftStore
if ($boutique) {
    if ($boutique -cnotmatch '^https://apps\.microsoft\.com/[\w/?=&%.-]+$') { throw "Adresse du Microsoft Store inattendue : $boutique" }
    $html = Set-Endroit $html '(data-boutique href=")" hidden(>)' ($boutique.Replace('&', '&amp;') + '"') 'Microsoft Store'
    Write-Output "Microsoft Store : $boutique"
}

[IO.File]::WriteAllText($page, $html, [Text.UTF8Encoding]::new($false))
Write-Output "Site prêt : $sortie"
