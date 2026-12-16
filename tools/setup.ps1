#Requires -Version 7.0
<#
.SYNOPSIS
    Prépare un poste de développement kyfRev.

.DESCRIPTION
    - crochets versionnés dans .githooks et réglages git du dépôt ;
    - gitleaks, version figée et empreinte SHA-256 vérifiée, dans .tools/ (ignoré par git) ;
    - outils .NET locaux déclarés dans .config/dotnet-tools.json.
    L'identité git reste celle de la personne qui contribue : le script dit seulement si elle manque.
    Le script peut être relancé sans risque : il ne refait que ce qui manque.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$racine = Split-Path -Parent $PSScriptRoot
$gitleaksVersion = '8.30.1'
$gitleaksEmpreinte = 'd29144deff3a68aa93ced33dddf84b7fdc26070add4aa0f4513094c8332afc4e'

function Invoke-Git {
    git -C $racine @args
    if ($LASTEXITCODE -ne 0) { throw "git $args a échoué." }
}

Write-Host 'Crochets et réglages git du dépôt...'
Invoke-Git config core.hooksPath .githooks
Invoke-Git config core.autocrlf false
Invoke-Git config pull.ff only

# Sans Invoke-Git : pour une clé absente, git rend le code 1, et ce n'est pas une erreur ici.
$nom = git -C $racine config --get user.name
$courriel = git -C $racine config --get user.email

$dossierGitleaks = Join-Path $racine '.tools\gitleaks'
$exeGitleaks = Join-Path $dossierGitleaks 'gitleaks.exe'
$versionInstallee = if (Test-Path $exeGitleaks) { (& $exeGitleaks version) -replace '^v', '' } else { '' }

if ($versionInstallee -ne $gitleaksVersion) {
    Write-Host "Installation de gitleaks $gitleaksVersion dans .tools\gitleaks..."
    $archive = "gitleaks_${gitleaksVersion}_windows_x64.zip"
    $temporaire = Join-Path ([IO.Path]::GetTempPath()) $archive
    Invoke-WebRequest -UseBasicParsing -Uri "https://github.com/gitleaks/gitleaks/releases/download/v$gitleaksVersion/$archive" -OutFile $temporaire
    $empreinte = (Get-FileHash -Algorithm SHA256 -Path $temporaire).Hash.ToLowerInvariant()
    if ($empreinte -ne $gitleaksEmpreinte) {
        Remove-Item $temporaire
        throw "Empreinte de $archive inattendue ($empreinte) : téléchargement rejeté."
    }
    if (Test-Path $dossierGitleaks) { Remove-Item -Recurse -Force $dossierGitleaks }
    Expand-Archive -Path $temporaire -DestinationPath $dossierGitleaks
    Remove-Item $temporaire
}

Write-Host 'Outils .NET locaux...'
Push-Location $racine
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore a échoué.' }
}
finally {
    Pop-Location
}

Write-Host 'Poste prêt.'

if (-not ($nom -and $courriel)) {
    Write-Warning @'
Votre identité git n'est pas réglée : git demande un nom et un courriel pour valider un commit.
Les deux sont publics dans l'historique. Pour garder votre courriel privé, prenez l'adresse « noreply » que GitHub
vous donne dans Settings > Emails, de la forme <numéro>+<compte>@users.noreply.github.com :

    git config user.name 'Votre nom ou pseudonyme'
    git config user.email '<votre adresse noreply>'

Avec --global, le réglage vaut pour tous vos dépôts.
'@
}
