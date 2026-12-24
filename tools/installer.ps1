#Requires -Version 7.0
<#
.SYNOPSIS
    Construit l'installateur de kyfRev (installer/kyfRev.iss).

.DESCRIPTION
    - publie l'application, kyfrev-coffre et leurs avis (tools/publier-application.ps1) ;
    - télécharge le programme d'amorçage de WebView2 et vérifie qu'il est signé par Microsoft ;
    - compile l'installateur avec Inno Setup 6 : artifacts/installer/kyfRev-<version>-installation.exe,
      dont le chemin est le résultat du script.

.PARAMETER Iscc
    Compilateur d'Inno Setup 6 ; par défaut, celui installé pour l'utilisateur, sinon pour tous.

.PARAMETER Version
    Pour les essais seulement : remplace la version du dépôt.

.PARAMETER Signature
    Commande de signature au format d'Inno Setup ($f désigne le fichier à signer) ; sans elle,
    rien n'est signé.
#>
[CmdletBinding()]
param(
    [string] $Iscc,
    [string] $Version,
    [string] $Signature
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$racine = Split-Path -Parent $PSScriptRoot
$sortie = Join-Path $racine 'artifacts\installer'
$application = Join-Path $sortie 'application'

if (-not $Iscc) {
    $Iscc = @(
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $Iscc) { throw 'Inno Setup 6 est introuvable : installez-le, ou désignez ISCC.exe avec -Iscc.' }
}

# L'application, kyfrev-coffre et les avis des paquets.
$publiee = & (Join-Path $PSScriptRoot 'publier-application.ps1') -Destination $application -Version $Version
$Version = $publiee.Version
$dateTexte = $publiee.DateTexte
$numerique = ($Version -replace '-.*$') + '.0'

# Le programme d'amorçage de WebView2 : Microsoft le met à jour à la même adresse, seule sa signature le vérifie.
$amorcage = Join-Path $sortie 'MicrosoftEdgeWebview2Setup.exe'
Invoke-WebRequest 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $amorcage -MaximumRetryCount 6 -RetryIntervalSec 20
$authenticode = Get-AuthenticodeSignature -LiteralPath $amorcage
if ($authenticode.Status -ne 'Valid' -or $authenticode.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') {
    throw "Le programme d'amorçage de WebView2 n'est pas signé par Microsoft : $($authenticode.StatusMessage)"
}

$compilation = @('/Qp', "/O$sortie", "/DVersion=$Version", "/DNumericVersion=$numerique", "/DSource=$application", "/DWebView2Setup=$amorcage")
if ($dateTexte) { $compilation += "/DReleaseDate=$dateTexte" }
if ($Signature) { $compilation += "/Skyfrev=$Signature", '/DSignTool=kyfrev' }
& $Iscc @compilation (Join-Path $racine 'installer\kyfRev.iss') | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'Compilation de l''installateur impossible.' }

# Seul résultat du script : le chemin de l'installateur.
Join-Path $sortie "kyfRev-$Version-installation.exe"
