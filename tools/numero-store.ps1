#Requires -Version 7.0
<#
.SYNOPSIS
    Le numéro du paquet du Microsoft Store pour une version de kyfRev.

.DESCRIPTION
    Le Store ne connaît que des numéros à quatre parties, dont la dernière lui est réservée (toujours 0), et ne prend une
    mise à jour que si son numéro est plus grand. Une bêta et la version stable du même nom ont donc chacune le leur :

        a.b.c-beta.n  ->  a.b.(c*100+n).0     n de 1 à 98
        a.b.c         ->  a.b.(c*100+99).0

    1.1.0-beta.7 devient 1.1.7.0, 1.1.0 devient 1.1.99.0, 1.1.1-beta.1 devient 1.1.101.0. Toute autre forme est refusée,
    comme une première partie nulle ou une partie au-delà de 65535, que le Store refuserait.

.PARAMETER Version
    La version de kyfRev.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Version
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$nombre = '(0|[1-9][0-9]{0,4})'
# \z et non $, qui accepterait une fin de ligne ; -cnotmatch : « Beta » n'est pas « beta ».
if ($Version -cnotmatch "^$nombre\.$nombre\.$nombre(?:-beta\.([1-9][0-9]?))?\z") {
    throw "Version « $Version » sans numéro pour le Microsoft Store : a.b.c ou a.b.c-beta.n attendu."
}
$majeure, $mineure, $corrective = [int] $Matches[1], [int] $Matches[2], [int] $Matches[3]
$rang = $Matches.ContainsKey(4) ? [int] $Matches[4] : 99
if ($rang -eq 99 -and $Matches.ContainsKey(4)) {
    throw "Version « $Version » sans numéro pour le Microsoft Store : 99 est celui de la version stable, une bêta va jusqu'à 98."
}
$troisieme = $corrective * 100 + $rang
if ($majeure -eq 0 -or [Math]::Max([Math]::Max($majeure, $mineure), $troisieme) -gt 65535) {
    throw "Version « $Version » sans numéro pour le Microsoft Store : chaque partie va jusqu'à 65535, et la première n'est pas nulle."
}
"$majeure.$mineure.$troisieme.0"
