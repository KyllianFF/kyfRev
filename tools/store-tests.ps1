#Requires -Version 7.0
<#
.SYNOPSIS
    Essaie le paquet du Microsoft Store : sa numérotation, puis le paquet installé, sur une machine de GitHub.

.DESCRIPTION
    1. la numérotation (tools/numero-store.ps1), partout ;
    2. avec -Paquet, sur une machine de l'intégration continue seulement (rien d'autre ne le permet : l'essai crée un
       certificat, l'approuve pour tout le poste, installe et lance kyfRev) :
       - une copie du paquet, signée par un certificat jetable, s'installe avec l'identité attendue ;
       - kyfRev démarre depuis le paquet : son journal, dans LocalState\v1, le dit, et il tourne encore un peu plus tard ;
       - réglé pour se lancer avec la session, sa tâche de démarrage est allumée chez Windows ;
       - rien n'est écrit dans le dossier d'installation, ni dans %LOCALAPPDATA%\kyfRev, ni dans la copie que Windows
         en ferait pour le paquet ;
       - la désinstallation retire le paquet et ses données ;
       - appcert, s'il est là, examine le paquet ; son rapport est gardé.
    Chaque contrôle est « réussi », « échoué » ou « non vérifié » ; ce dernier n'est jamais compté comme réussi. Le bilan
    est écrit dans artifacts/store/essais/bilan.md et dans le résumé de l'exécution. Un seul « échoué » fait échouer le script.

.PARAMETER Paquet
    Le paquet à essayer (résultat de tools/store.ps1) ; il n'est pas modifié.
#>
[CmdletBinding()]
param(
    [string] $Paquet
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# --- 1. La numérotation ---
$numero = Join-Path $PSScriptRoot 'numero-store.ps1'
$attendus = [ordered]@{
    '1.1.0-beta.1'     = '1.1.1.0'
    '1.1.0-beta.7'     = '1.1.7.0'
    '1.1.0-beta.98'    = '1.1.98.0'
    '1.1.0'            = '1.1.99.0'
    '1.1.1-beta.1'     = '1.1.101.0'
    '1.1.1'            = '1.1.199.0'
    '1.2.0-beta.1'     = '1.2.1.0'
    '2.0.0'            = '2.0.99.0'
    '65535.65535.654'  = '65535.65535.65499.0'
}
$precedent = [version] '0.0'
foreach ($version in $attendus.Keys) {
    $rendu = & $numero -Version $version
    if ($rendu -cne $attendus[$version]) { throw "Échec : $version donne $rendu, et non $($attendus[$version])." }
    if ([version] $rendu -le $precedent) { throw "Échec : $version ne passe pas après la version d'avant." }
    $precedent = [version] $rendu
}
$refusees = '1.1', '1.1.0.0', 'v1.1.0', '01.1.0', '1.1.0-beta', '1.1.0-beta.0', '1.1.0-beta.07', '1.1.0-beta.99', '1.1.0-beta.100',
    '1.1.0-Beta.1', '1.1.0-essai.3', '1.1.0-alpha.1', '1.1.0+abc', "1.1.0`n", ' 1.1.0', '0.9.0', '1.1.655', '65536.0.0', '1.65536.0'
foreach ($version in $refusees) {
    $rendu = $null
    try { $rendu = & $numero -Version $version }
    catch { Write-Verbose "Refusée, comme attendu : $($_.Exception.Message)" }
    if ($null -ne $rendu) { throw "Échec : « $version » devait être refusée, et donne $rendu." }
}
Write-Host "Numérotation : $($attendus.Count) versions dans l'ordre, $($refusees.Count) formes refusées."
if (-not $Paquet) { return }

# --- 2. Le paquet installé ---
if ($env:GITHUB_ACTIONS -ne 'true') { throw 'Le paquet ne s''essaie que sur une machine de GitHub : l''essai approuve un certificat et installe kyfRev.' }

$racine = Split-Path -Parent $PSScriptRoot
$essais = Join-Path $racine 'artifacts\store\essais'
$Paquet = (Resolve-Path $Paquet).Path
New-Item -ItemType Directory -Force $essais | Out-Null
# Le module Appx n'est sûr que dans Windows PowerShell.
Import-Module Appx -UseWindowsPowerShell -WarningAction SilentlyContinue

$bilan = [Collections.Generic.List[object]]::new()
function Add-Controle([string] $Nom, [ValidateSet('réussi', 'échoué', 'non vérifié')] [string] $Resultat, [string] $Detail = '') {
    $bilan.Add([pscustomobject]@{ Nom = $Nom; Resultat = $Resultat; Detail = $Detail })
    Write-Host "  $Resultat : $Nom$($Detail ? " ($Detail)" : '')"
}
function Test-Controle([string] $Nom, [bool] $Condition, [string] $Detail = '') {
    Add-Controle $Nom ($Condition ? 'réussi' : 'échoué') $Detail
}

# Attend que la condition soit vraie, une minute au plus.
function Wait-Vrai([scriptblock] $Condition, [int] $Secondes = 60) {
    $fin = [DateTime]::UtcNow.AddSeconds($Secondes)
    while ([DateTime]::UtcNow -lt $fin) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 500
    }
    return [bool] (& $Condition)
}

# Le manifeste, lu dans le paquet même.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($Paquet)
try {
    $lecteur = [IO.StreamReader]::new($archive.GetEntry('AppxManifest.xml').Open())
    try { $manifeste = [xml] $lecteur.ReadToEnd() } finally { $lecteur.Dispose() }
}
finally { $archive.Dispose() }
$identite = $manifeste.Package.Identity

$sdk = Get-ChildItem (Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin') -Directory -Filter '10.*' |
    Where-Object { Test-Path (Join-Path $_.FullName 'x64\signtool.exe') } |
    Sort-Object { [version] $_.Name } | Select-Object -Last 1
$signee = Join-Path $essais 'kyfRev-signe-pour-essai.msix'
$reserve = Join-Path $env:LOCALAPPDATA 'kyfRev'
$installe = $null
$certificat = $null
$journal = $null

# Le journal de kyfRev, tant que le paquet est là : sa désinstallation l'efface.
function Copy-Journal {
    if ($journal -and (Test-Path $journal)) { Copy-Item $journal (Join-Path $essais 'kyfRev-journal.txt') -Force }
}

try {
    if (-not $sdk) { throw 'Le SDK de Windows (signtool.exe) est introuvable.' }
    # Signé avec un certificat qui ne vit que le temps de l'essai, et approuvé sur cette machine seulement.
    Copy-Item $Paquet $signee -Force
    $certificat = New-SelfSignedCertificate -Type Custom -Subject $identite.Publisher -KeyUsage DigitalSignature `
        -CertStoreLocation 'Cert:\CurrentUser\My' -NotAfter (Get-Date).AddDays(1) `
        -TextExtension '2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}'
    $public = Join-Path $essais 'essai.cer'
    [IO.File]::WriteAllBytes($public, $certificat.Export([Security.Cryptography.X509Certificates.X509ContentType]::Cert))
    Import-Certificate -FilePath $public -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
    & (Join-Path $sdk.FullName 'x64\signtool.exe') sign /fd SHA256 /sha1 $certificat.Thumbprint $signee | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Signature de la copie impossible.' }

    if (Test-Path $reserve) { throw "$reserve existe déjà : l'essai ne dirait rien." }
    Add-AppxPackage -Path $signee
    $installe = Get-AppxPackage -Name $identite.Name
    Test-Controle 'le paquet s''installe' ($null -ne $installe)
    if (-not $installe) { throw 'Le paquet n''est pas installé.' }
    $famille = $installe.PackageFamilyName
    $dossier = $installe.InstallLocation
    Test-Controle 'son identité est celle du manifeste' ($installe.Name -eq $identite.Name -and $installe.Publisher -eq $identite.Publisher -and "$($installe.Version)" -eq $identite.Version) "$famille, $($installe.Version)"

    # Lancé avec la session, réglé d'avance : la tâche du paquet doit s'allumer.
    $paquetage = Join-Path $env:LOCALAPPDATA "Packages\$famille"
    $donnees = Join-Path $paquetage 'LocalState\v1'
    $journal = Join-Path $donnees 'kyfRev.log'
    New-Item -ItemType Directory -Force $donnees | Out-Null
    [IO.File]::WriteAllText((Join-Path $donnees 'preferences.json'), '{ "lancementSession": true, "lancementReduit": false }')

    # PowerShell déroule ce qu'une fonction rend : @(…) autour de chaque appel, sinon un seul élément n'est plus une liste, et aucun
    # n'est rien.
    function Get-Contenu { Get-ChildItem -LiteralPath $dossier -Recurse -File -Force | ForEach-Object { "$($_.FullName)|$($_.Length)|$($_.LastWriteTimeUtc.Ticks)" } | Sort-Object }
    $avant = $null
    try { $avant = @(Get-Contenu) } catch { Write-Host "Dossier d'installation illisible : $($_.Exception.Message)" }

    function Get-KyfRev { Get-Process kyfRev -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($dossier, [StringComparison]::OrdinalIgnoreCase) } }
    Start-Process "shell:AppsFolder\$famille!kyfRev"
    $demarre = Wait-Vrai { (Test-Path $journal) -and (Select-String -LiteralPath $journal -SimpleMatch 'Démarrage de kyfRev' -Quiet) }
    Test-Controle 'kyfRev démarre, et son journal est dans LocalState\v1' $demarre
    Test-Controle 'il se sait installé' ($demarre -and (Select-String -LiteralPath $journal -SimpleMatch '(installée)' -Quiet))
    Test-Controle 'sa fenêtre paraît' (Wait-Vrai { @(Get-KyfRev | Where-Object MainWindowHandle -NE 0).Count -gt 0 })
    Start-Sleep -Seconds 15
    Test-Controle 'il tourne encore après quinze secondes' (@(Get-KyfRev).Count -eq 1)
    Test-Controle 'aucun arrêt inattendu au journal' ($demarre -and -not (Select-String -LiteralPath $journal -SimpleMatch 'Arrêt inattendu' -Quiet))

    # Windows range l'état des tâches de démarrage ici ; 2 : allumée.
    $etat = "HKEY_CURRENT_USER\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\$famille\kyfRevSession"
    $valeur = [Microsoft.Win32.Registry]::GetValue($etat, 'State', $null)
    $refus = $demarre ? (Select-String -LiteralPath $journal -SimpleMatch 'Lancement avec la session' | Select-Object -Last 1) : $null
    if ($refus) { Add-Controle 'le lancement avec la session s''allume' 'échoué' $refus.Line }
    elseif ($null -eq $valeur) { Add-Controle 'le lancement avec la session s''allume' 'non vérifié' 'Windows n''en montre pas l''état' }
    else { Test-Controle 'le lancement avec la session s''allume' ($valeur -eq 2) "état $valeur" }

    if ($null -eq $avant) { Add-Controle 'rien n''est écrit dans le dossier d''installation' 'non vérifié' 'dossier illisible' }
    else {
        $ecarts = @(Compare-Object $avant @(Get-Contenu))
        Test-Controle 'rien n''est écrit dans le dossier d''installation' ($avant.Count -gt 0 -and $ecarts.Count -eq 0) "$($avant.Count) fichiers, $($ecarts.Count) écarts"
    }
    # Un paquet qui écrit dans AppData écrit en fait dans LocalCache : regarder seulement le vrai dossier ne dirait rien.
    $detourne = Join-Path $paquetage 'LocalCache\Local\kyfRev'
    Test-Controle 'rien n''est écrit dans %LOCALAPPDATA%\kyfRev' (-not (Test-Path $reserve) -and -not (Test-Path $detourne))

    Add-Controle 'le lancement par Windows à l''ouverture de la session' 'non vérifié' 'aucune session ne se rouvre ici'
    Add-Controle 'une notification et ses boutons' 'non vérifié' 'à regarder à l''écran'
    Add-Controle 'un fichier .md ouvert d''un double clic' 'non vérifié' 'à essayer à la main'

    foreach ($processus in @(Get-KyfRev)) {
        $null = $processus.CloseMainWindow()
        if (-not $processus.WaitForExit(20000)) { $processus.Kill(); $processus.WaitForExit() }
    }
    Copy-Journal

    Remove-AppxPackage -Package $installe.PackageFullName
    $installe = $null
    Test-Controle 'la désinstallation retire le paquet et ses données' ($null -eq (Get-AppxPackage -Name $identite.Name) -and (Wait-Vrai { -not (Test-Path $donnees) }))

    $appcert = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\App Certification Kit\appcert.exe'
    $rapport = Join-Path $essais 'appcert.xml'
    if (-not (Test-Path $appcert)) { Add-Controle 'le kit de certification (appcert)' 'non vérifié' 'absent de cette machine' }
    else {
        & $appcert reset | Out-Host
        $examen = Start-Process $appcert -ArgumentList 'test', '-appxpackagepath', "`"$signee`"", '-reportoutputpath', "`"$rapport`"" -PassThru -NoNewWindow
        if (-not $examen.WaitForExit([TimeSpan]::FromMinutes(20))) { $examen.Kill($true) }
        $verdict = (Test-Path $rapport) ? ([xml](Get-Content -Raw -LiteralPath $rapport)).DocumentElement.GetAttribute('OVERALL_RESULT') : ''
        switch ($verdict) {
            'PASS' { Add-Controle 'le kit de certification (appcert)' 'réussi' }
            'FAIL' { Add-Controle 'le kit de certification (appcert)' 'échoué' 'voir appcert.xml' }
            default { Add-Controle 'le kit de certification (appcert)' 'non vérifié' ($verdict ? "verdict $verdict, voir appcert.xml" : 'aucun rapport') }
        }
    }
}
catch {
    Add-Controle 'l''essai va jusqu''au bout' 'échoué' "$($_.Exception.Message) (ligne $($_.InvocationInfo.ScriptLineNumber))"
}
finally {
    # Même après un échec : la machine est rendue sans le paquet ni le certificat.
    if ($installe) {
        Get-Process kyfRev -ErrorAction SilentlyContinue | Stop-Process -Force
        try { Copy-Journal } catch { Write-Host "Journal non gardé : $($_.Exception.Message)" }
        Remove-AppxPackage -Package $installe.PackageFullName
    }
    if ($certificat) {
        Remove-Item "Cert:\CurrentUser\My\$($certificat.Thumbprint)" -Force
        Remove-Item "Cert:\LocalMachine\TrustedPeople\$($certificat.Thumbprint)" -Force -ErrorAction SilentlyContinue
    }
    Remove-Item $signee -Force -ErrorAction SilentlyContinue

    $lignes = @('# Paquet du Microsoft Store', '', "$(Split-Path -Leaf $Paquet), numéro $($identite.Version)", '', '| Contrôle | Résultat | Détail |', '| --- | --- | --- |')
    $lignes += $bilan | ForEach-Object { "| $($_.Nom) | $($_.Resultat) | $($_.Detail -replace '\|', '/' -replace '\r?\n', ' ') |" }
    Set-Content -LiteralPath (Join-Path $essais 'bilan.md') -Encoding utf8NoBOM -Value $lignes
    if ($env:GITHUB_STEP_SUMMARY) { Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Encoding utf8NoBOM -Value $lignes }
}

$echecs = @($bilan | Where-Object Resultat -EQ 'échoué')
$reserves = @($bilan | Where-Object Resultat -EQ 'non vérifié')
Write-Host "$($bilan.Count - $echecs.Count - $reserves.Count) réussis, $($echecs.Count) échoués, $($reserves.Count) non vérifiés."
if ($echecs.Count -gt 0) { throw "Échec : $($echecs.Nom -join ' ; ')." }
