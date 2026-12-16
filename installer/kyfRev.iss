; Installateur de kyfRev (plan de refonte, §5.5), pour Inno Setup 6.
;
; tools/installer.ps1 publie l'application (autonome, Windows x64), puis compile ce script en
; passant à ISCC :
;   /DVersion=1.0.0-alpha.1   version SemVer, dont la source unique est Directory.Build.props ;
;   /DNumericVersion=1.0.0.0  la même, sous la forme numérique des métadonnées de Windows ;
;   /DReleaseDate=…           date de publication en toutes lettres (« 1er novembre 2026 »), tirée
;                             de la section datée du CHANGELOG ; absente si la version n'est pas
;                             publiée ;
;   /DSource=…                dossier de l'application publiée ;
;   /DWebView2Setup=…         programme d'amorçage de WebView2, signé par Microsoft ;
;   /DSignTool=…              facultatif : outil de signature déclaré à ISCC par /S.
;
; Comme l'installeur de la 0.x :
; - installation pour l'utilisateur en cours par défaut, sans droits administrateur
;   (%LOCALAPPDATA%\Programs\kyfRev), ou pour tous dans Program Files, au choix (/ALLUSERS) ;
; - raccourcis dans le menu Démarrer et sur le Bureau, au choix ; /NOICONS n'en crée aucun ;
; - emplacement des fiches de chaque personne, Documents\kyfRev ou AppData (/COFFRE=documents
;   ou /COFFRE=donnees), écrit dans installation.json à côté de l'exécutable ;
; - mise à jour sur place, avec le dossier, les raccourcis et l'emplacement des fiches choisis
;   la première fois ;
; - une version plus récente déjà installée n'est jamais remplacée : rien n'est modifié, et le
;   code de sortie est 7 ;
; - kyfRev ouvert est détecté avant l'installation comme avant la désinstallation (AppMutex) ;
; - kyfRev se met à jour lui-même : une fois fermé, il lance l'installateur vérifié avec /VERYSILENT /SUPPRESSMSGBOXES
;   /NORESTART, /CURRENTUSER ou /ALLUSERS selon l'installation en place, et /RELANCER pour se rouvrir à la fin. Pendant
;   l'installation, l'installateur tient le mutex kyfRevInstallation : kyfRev lancé à ce moment se referme aussitôt,
;   sauf celui que l'installateur ouvre lui-même à la fin, avec --apres-installation ;
; - la licence de kyfRev, les avis de tiers, les avis des paquets NuGet et les licences des polices
;   sont installés dans {app}\licences, et retirés avec l'application ;
; - la désinstallation ne touche jamais aux coffres ni aux sauvegardes. Elle demande ce qu'il faut faire des réglages de
;   la personne qui désinstalle (%LOCALAPPDATA%\kyfRev\v1 : dernier coffre ouvert, préférences, extensions installées,
;   clé retenue d'un coffre chiffré, journal) : les supprimer, proposé d'abord, ou les conserver pour une prochaine
;   installation. Sans personne pour répondre (désinstallation silencieuse), ils sont conservés, sauf /REGLAGES=supprimer ;
;   /REGLAGES=garder les conserve sans poser la question. Seul ce que kyfRev y a écrit est retiré : un dossier qui a un
;   coffre n'est jamais touché, et les réglages des autres personnes de l'ordinateur restent dans leur profil ;
; - réglages gardés ou non, la désinstallation retire l'inscription qui lance kyfRev à l'ouverture de session, si elle lance
;   cette installation, et pour le compte qui désinstalle seulement ;
; - WebView2 s'installe s'il manque, après vérification de la signature de son programme d'amorçage ;
; - une nouvelle installation refuse le dossier de la 0.x : sa désinstallation y retirerait kyfRev.exe.
;   Une version déjà installée là, elle, se met à jour.

#ifndef Version
  #error Version manquante : /DVersion=<version SemVer>.
#endif
#ifndef NumericVersion
  #error Version numérique manquante : /DNumericVersion=<a.b.c.d>.
#endif
#ifndef Source
  #error Dossier de l'application publiée manquant : /DSource=<dossier>.
#endif
#ifndef WebView2Setup
  #error Programme d'amorçage de WebView2 manquant : /DWebView2Setup=<fichier>.
#endif

; Identité de l'application pour Windows : ne change jamais.
#define AppGuid "69A07F65-7110-4520-A128-737A61015928"

#ifdef ReleaseDate
  #define Published "Version " + Version + " publiée le " + ReleaseDate + "."
#else
  #define Published "Version " + Version + ", non publiée."
#endif

[Setup]
AppId={{{#AppGuid}}
AppName=kyfRev
AppVersion={#Version}
AppVerName=kyfRev {#Version}
AppPublisher=KyllianFF
AppCopyright=Copyright © 2026 KyllianFF
VersionInfoVersion={#NumericVersion}
VersionInfoTextVersion={#Version}
VersionInfoProductName=kyfRev
VersionInfoProductVersion={#NumericVersion}
VersionInfoProductTextVersion={#Version}
VersionInfoCompany=KyllianFF
VersionInfoCopyright=Copyright © 2026 KyllianFF
VersionInfoDescription=Installation de kyfRev
DefaultDirName={autopf}\kyfRev
DisableProgramGroupPage=yes
DisableWelcomePage=no
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
WizardStyle=modern dynamic
; Générées depuis assets/icon/kyfrev.svg par tools/icon/icon.cs ; Setup prend celles de l'échelle d'affichage.
SetupIconFile=..\assets\icon\kyfrev.ico
WizardImageFile=images\assistant-*.png
WizardSmallImageFile=images\petit-*.png
; En thème sombre, Setup ne prend pas les images ci-dessus : sans ces deux lignes, il montre son image par défaut.
WizardImageFileDynamicDark=images\assistant-*.png
WizardSmallImageFileDynamicDark=images\petit-*.png
ShowLanguageDialog=no
AppMutex=kyfRev,Global\kyfRev
SetupMutex=kyfRevInstallation
CloseApplications=yes
RestartApplications=no
UninstallDisplayName=kyfRev
UninstallDisplayIcon={app}\kyfRev.exe
OutputDir=Output
OutputBaseFilename=kyfRev-{#Version}-installation
Compression=lzma2/max
SolidCompression=yes
#ifdef SignTool
SignTool={#SignTool}
SignedUninstaller=yes
#endif

[Languages]
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Messages]
WelcomeLabel2=kyfRev organise vos fiches de révision selon la méthode des J.%n%n{#Published}%n%nChaque personne garde ses fiches, ses sauvegardes et ses réglages dans son propre profil.
ConfirmUninstall=Voulez-vous retirer %1 de cet ordinateur ?%n%nVos fiches et vos sauvegardes restent où elles sont : elles ne sont jamais effacées. La question suivante porte sur vos réglages.

[Files]
; Les polices sont dans les assemblys : Fonts ne contient que leurs licences, installées plus bas.
; La publication contient aussi licences\THIRD-PARTY-NOTICES-nuget.md, écrit par tools/installer.ps1.
Source: "{#Source}\*"; Excludes: "*.pdb,\Fonts"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Emplacement des fiches de chaque personne, lu au démarrage (mode installé).
Source: "installation-documents.json"; DestDir: "{app}"; DestName: "installation.json"; Check: VaultIn('documents'); Flags: ignoreversion
Source: "installation-donnees.json"; DestDir: "{app}"; DestName: "installation.json"; Check: VaultIn('donnees'); Flags: ignoreversion
; Licence de kyfRev, avis de tiers (deux fichiers du même nom dans le dépôt) et licences des polices.
Source: "..\LICENSE"; DestDir: "{app}\licences"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\src\KyfRev.Rendering\THIRD-PARTY-NOTICES.md"; DestDir: "{app}\licences"; DestName: "THIRD-PARTY-NOTICES-rendu.md"; Flags: ignoreversion
Source: "..\src\KyfRev.Presentation.Wpf\Editing\THIRD-PARTY-NOTICES.md"; DestDir: "{app}\licences"; DestName: "THIRD-PARTY-NOTICES-editeur.md"; Flags: ignoreversion
Source: "..\src\KyfRev.Presentation.Wpf\Schemas\THIRD-PARTY-NOTICES.md"; DestDir: "{app}\licences"; DestName: "THIRD-PARTY-NOTICES-schemas.md"; Flags: ignoreversion
Source: "..\src\KyfRev.DesignSystem\Fonts\OFL-*.txt"; DestDir: "{app}\licences"; Flags: ignoreversion
; Extrait seulement s'il faut installer WebView2.
Source: "{#WebView2Setup}"; DestName: "MicrosoftEdgeWebview2Setup.exe"; Flags: dontcopy

[Icons]
; L'identité de kyfRev chez Windows (WindowsToasts.AppId) : la notification du rappel du jour, avec ses boutons, vient de
; l'application que nomme le raccourci du menu Démarrer. Sans lui (case décochée), le rappel reste la bulle de l'icône.
Name: "{autoprograms}\kyfRev"; Filename: "{app}\kyfRev.exe"; AppUserModelID: "KyllianFF.kyfRev"; Check: ShortcutWanted(0)
Name: "{autodesktop}\kyfRev"; Filename: "{app}\kyfRev.exe"; AppUserModelID: "KyllianFF.kyfRev"; Check: ShortcutWanted(1)

[Run]
; L'installateur tient encore le mutex kyfRevInstallation : sans --apres-installation, kyfRev le verrait et se refermerait
; aussitôt, comme pendant une mise à jour.
Filename: "{app}\kyfRev.exe"; Parameters: "--apres-installation"; Description: "{cm:LaunchProgram,kyfRev}"; Flags: nowait postinstall skipifsilent
; Mise à jour lancée par kyfRev avec « Redémarrer maintenant » : il se rouvre à la fin, avec les droits de la personne.
Filename: "{app}\kyfRev.exe"; Parameters: "--apres-installation"; Flags: nowait runasoriginaluser; Check: ReopenWanted

[Code]
const
  UninstallKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{' + '{#AppGuid}' + '}_is1';
  LegacyKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\kyfRev';
  WebView2Clients = 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  { Ce que Windows lance à l'ouverture de session ; kyfRev y écrit la valeur « kyfRev » (SessionStartup.cs). }
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  { Ce que rend CompareStringOrdinal pour deux textes égaux. }
  CSTR_EQUAL = 2;

var
  { Raccourcis (menu Démarrer, Bureau) et emplacement des fiches : pages de l'assistant, gardées
    d'une installation à la suivante. }
  ShortcutsPage: TInputOptionWizardPage;
  VaultPage: TInputOptionWizardPage;
  { Version la plus récente déjà installée, pour l'utilisateur en cours ou pour tous ; vide sinon. }
  InstalledVersion: String;
  NewerInstalled: Boolean;

{ Vrai si la ligne de commande contient l'option Name (« /NOICONS »), en majuscules ou non. }
function HasSwitch(const Name: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
    if CompareText(ParamStr(I), Name) = 0 then
      Result := True;
end;

{ Vrai si la ligne de commande contient /NOICONS : aucun raccourci. }
function NoIcons: Boolean;
begin
  Result := HasSwitch('/NOICONS');
end;

{ Vrai si kyfRev a lancé sa mise à jour avec /RELANCER : il se rouvre à la fin. }
function ReopenWanted: Boolean;
begin
  Result := HasSwitch('/RELANCER');
end;

{ Vrai pour une mise à jour : kyfRev est déjà installé dans le mode choisi (utilisateur ou tous). }
function IsUpdate: Boolean;
begin
  Result := RegValueExists(HKA, UninstallKey, 'DisplayVersion');
end;

function Sign(Value: Integer): Integer;
begin
  if Value < 0 then
    Result := -1
  else if Value > 0 then
    Result := 1
  else
    Result := 0;
end;

function IsDigits(const S: String): Boolean;
var
  I: Integer;
begin
  Result := Length(S) > 0;
  for I := 1 to Length(S) do
    if (S[I] < '0') or (S[I] > '9') then
      Result := False;
end;

{ Ordre de deux identifiants SemVer : les numériques par valeur (sans zéro initial, la longueur
  départage d'abord), les autres dans l'ordre ASCII ; un numérique précède un alphanumérique. }
function CompareIdentifier(const A, B: String): Integer;
begin
  if IsDigits(A) and IsDigits(B) then
  begin
    if Length(A) <> Length(B) then
      Result := Sign(Length(A) - Length(B))
    else
      Result := Sign(CompareStr(A, B));
  end
  else if IsDigits(A) then
    Result := -1
  else if IsDigits(B) then
    Result := 1
  else
    Result := Sign(CompareStr(A, B));
end;

{ Ordre de deux suites d'identifiants séparés par des points ; à égalité, la plus courte d'abord. }
function CompareIdentifiers(const A, B: String): Integer;
var
  PartsA, PartsB: TArrayOfString;
  I: Integer;
begin
  PartsA := StringSplit(A, ['.'], stAll);
  PartsB := StringSplit(B, ['.'], stAll);
  Result := 0;
  I := 0;
  while (Result = 0) and (I < GetArrayLength(PartsA)) and (I < GetArrayLength(PartsB)) do
  begin
    Result := CompareIdentifier(PartsA[I], PartsB[I]);
    I := I + 1;
  end;
  if Result = 0 then
    Result := Sign(GetArrayLength(PartsA) - GetArrayLength(PartsB));
end;

{ Précédence SemVer 2.0.0 de A par rapport à B : -1, 0 ou 1. Les métadonnées de compilation
  (« +… ») ne comptent pas ; une préversion (« -alpha.1 ») précède la version publiée. }
function CompareVersions(A, B: String): Integer;
var
  PreA, PreB: String;
  P: Integer;
begin
  P := Pos('+', A);
  if P > 0 then
    A := Copy(A, 1, P - 1);
  P := Pos('+', B);
  if P > 0 then
    B := Copy(B, 1, P - 1);
  PreA := '';
  P := Pos('-', A);
  if P > 0 then
  begin
    PreA := Copy(A, P + 1, Length(A));
    A := Copy(A, 1, P - 1);
  end;
  PreB := '';
  P := Pos('-', B);
  if P > 0 then
  begin
    PreB := Copy(B, P + 1, Length(B));
    B := Copy(B, 1, P - 1);
  end;
  Result := CompareIdentifiers(A, B);
  if Result = 0 then
  begin
    if (PreA = '') and (PreB <> '') then
      Result := 1
    else if (PreA <> '') and (PreB = '') then
      Result := -1
    else if PreA <> '' then
      Result := CompareIdentifiers(PreA, PreB);
  end;
end;

{ La plus récente des deux versions, l'une ou l'autre pouvant être vide. }
function Newest(const A, B: String): String;
begin
  if (A = '') or ((B <> '') and (CompareVersions(B, A) > 0)) then
    Result := B
  else
    Result := A;
end;

function InitializeSetup: Boolean;
var
  ForUser, ForAll: String;
begin
  if not RegQueryStringValue(HKCU, UninstallKey, 'DisplayVersion', ForUser) then
    ForUser := '';
  if not RegQueryStringValue(HKLM, UninstallKey, 'DisplayVersion', ForAll) then
    ForAll := '';
  InstalledVersion := Newest(ForUser, ForAll);
  NewerInstalled := (InstalledVersion <> '') and (CompareVersions(InstalledVersion, '{#Version}') > 0);
  Result := True;
end;

procedure InitializeWizard;
var
  Choice: String;
begin
  ShortcutsPage := CreateInputOptionPage(wpSelectDir,
    'Raccourcis',
    'D''où lancer kyfRev ?',
    'Cochez les raccourcis à créer.',
    False, False);
  ShortcutsPage.Add('Dans le menu Démarrer');
  ShortcutsPage.Add('Sur le Bureau');
  ShortcutsPage.Values[0] := not NoIcons and (GetPreviousData('MenuDemarrer', 'oui') = 'oui');
  ShortcutsPage.Values[1] := not NoIcons and (GetPreviousData('Bureau', 'oui') = 'oui');

  VaultPage := CreateInputOptionPage(ShortcutsPage.ID,
    'Fiches et sauvegardes',
    'Où chaque personne range-t-elle ses fiches ?',
    'Chaque personne qui utilise cet ordinateur aura son propre coffre : ses fiches, ses sauvegardes et ses réglages restent dans son profil.',
    True, False);
  VaultPage.Add('Dans « Documents\kyfRev » : faciles à retrouver et à sauvegarder (recommandé)');
  VaultPage.Add('Dans les données d''application (AppData), hors de vue');
  { Le choix de la ligne de commande, sinon celui de l'installation précédente. }
  Choice := Lowercase(ExpandConstant('{param:COFFRE|}'));
  if (Choice <> 'documents') and (Choice <> 'donnees') then
    Choice := GetPreviousData('Coffre', 'documents');
  if Choice = 'donnees' then
    VaultPage.SelectedValueIndex := 1
  else
    VaultPage.SelectedValueIndex := 0;
end;

{ Oui ou non, comme le gardent les données de l'installation. }
function YesNo(Value: Boolean): String;
begin
  if Value then
    Result := 'oui'
  else
    Result := 'non';
end;

{ Raccourci coché : 0 pour le menu Démarrer, 1 pour le Bureau. }
function ShortcutWanted(Index: Integer): Boolean;
begin
  Result := ShortcutsPage.Values[Index];
end;

{ Rangement choisi : « documents » ou « donnees ». }
function VaultChoice: String;
begin
  if VaultPage.SelectedValueIndex = 1 then
    Result := 'donnees'
  else
    Result := 'documents';
end;

function VaultIn(const Choice: String): Boolean;
begin
  Result := VaultChoice = Choice;
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  SetPreviousData(PreviousDataKey, 'MenuDemarrer', YesNo(ShortcutWanted(0)));
  SetPreviousData(PreviousDataKey, 'Bureau', YesNo(ShortcutWanted(1)));
  SetPreviousData(PreviousDataKey, 'Coffre', VaultChoice);
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  if NewerInstalled then
    { Directement à l'étape qui annonce que rien ne sera modifié. }
    Result := True
  else if PageID = ShortcutsPage.ID then
    Result := NoIcons or IsUpdate
  else if PageID = VaultPage.ID then
    Result := IsUpdate
  else
    Result := False;
end;

{ Le dossier de la 0.x, pour l'utilisateur en cours ou pour tous ; vide si elle n'est pas installée. }
function LegacyFolder: String;
begin
  if not RegQueryStringValue(HKCU, LegacyKey, 'InstallLocation', Result) then
    if not RegQueryStringValue(HKLM, LegacyKey, 'InstallLocation', Result) then
      Result := '';
  Result := RemoveBackslashUnlessRoot(RemoveQuotes(Result));
end;

function InLegacyFolder: Boolean;
begin
  Result := (LegacyFolder <> '') and (CompareText(LegacyFolder, RemoveBackslashUnlessRoot(ExpandConstant('{app}'))) = 0);
end;

function WebView2Listed(const RootKey: Integer): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(RootKey, WebView2Clients, 'pv', Version) and (Version <> '') and (Version <> '0.0.0.0');
end;

{ Vrai si Windows reconnaît au fichier une signature valide de Microsoft. }
function SignedByMicrosoft(const FileName: String): Boolean;
var
  Code: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoProfile -NonInteractive -Command "$s = Get-AuthenticodeSignature -LiteralPath ''' + FileName + '''; ' +
    'if ($s.Status -eq ''Valid'' -and $s.SignerCertificate.Subject -match ''O=Microsoft Corporation'') { exit 0 } else { exit 1 }"',
    '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

procedure WebView2Missing(const Reason: String);
begin
  Log('WebView2 non installé : ' + Reason);
  SuppressibleMsgBox('WebView2 n''a pas pu être installé (' + Reason + '). kyfRev fonctionne sans lui, mais l''écriture s''ouvrira en Markdown, sans texte mis en forme, tant qu''il manque. Windows Update l''installe en général de lui-même.',
    mbInformation, MB_OK, IDOK);
end;

{ WebView2 est livré avec Windows 11 et par Windows Update : seul un poste qui ne l'a pas lance le programme d'amorçage. }
procedure InstallWebView2;
var
  Setup: String;
  Code: Integer;
begin
  if WebView2Listed(HKLM32) or WebView2Listed(HKCU) then
    Exit;
  WizardForm.StatusLabel.Caption := 'Installation de WebView2…';
  ExtractTemporaryFile('MicrosoftEdgeWebview2Setup.exe');
  Setup := ExpandConstant('{tmp}\MicrosoftEdgeWebview2Setup.exe');
  if not SignedByMicrosoft(Setup) then
    WebView2Missing('la signature de son programme d''installation n''est pas valide')
  else if not Exec(Setup, '/silent /install', '', SW_HIDE, ewWaitUntilTerminated, Code) then
    WebView2Missing('son programme d''installation n''a pas démarré')
  else if Code <> 0 then
    WebView2Missing('code ' + IntToStr(Code) + ', le réseau est peut-être coupé');
end;

{ La valeur d'une option « /NOM=valeur » de la ligne de commande, en majuscules ou non ; vide si elle n'y est pas. }
function SwitchValue(const Name: String): String;
var
  I: Integer;
  Prefix: String;
begin
  Result := '';
  Prefix := Name + '=';
  for I := 1 to ParamCount do
    if CompareText(Copy(ParamStr(I), 1, Length(Prefix)), Prefix) = 0 then
      Result := Copy(ParamStr(I), Length(Prefix) + 1, MaxInt);
end;

{ Les réglages de la personne qui désinstalle : ce que kyfRev retient sur cet ordinateur, hors de tout coffre. }
function SettingsFolder: String;
begin
  Result := ExpandConstant('{localappdata}\kyfRev\v1');
end;

{ Vrai si ce dossier est un coffre, en clair ou chiffré : rien n'y est jamais retiré. }
function HoldsVault(const Folder: String): Boolean;
begin
  Result := DirExists(Folder + '\.suivi') or FileExists(Folder + '\kyfrev-chiffre.json');
end;

{ Retire un dossier que kyfRev tient dans ses réglages, sauf s'il a un coffre. }
procedure RemoveOwnedFolder(const Folder: String);
begin
  if not DirExists(Folder) then
    Exit;
  if HoldsVault(Folder) then
    Log('Réglages : ' + Folder + ' a un coffre, rien n''y est retiré.')
  else if DelTree(Folder, True, True, True) then
    Log('Réglages : ' + Folder + ' retiré.')
  else
    Log('Réglages : ' + Folder + ' n''a pas pu être retiré en entier.');
end;

{ Retire les fichiers de ce nom dans le dossier des réglages, et dit dans le journal ce qu'il en est. }
procedure RemoveOwnedFiles(const Pattern: String);
begin
  if DelTree(Pattern, False, True, False) then
    Log('Réglages : ' + Pattern + ' retirés.')
  else
    Log('Réglages : ' + Pattern + ' n''ont pas pu être retirés en entier.');
end;

{ Demande ce qu'il faut faire des réglages ; vrai s'ils sont à supprimer. La suppression est proposée d'abord. Sans personne
  pour répondre, ils sont conservés, sauf /REGLAGES=supprimer. }
function SettingsToRemove: Boolean;
var
  Asked: String;
  Labels: TArrayOfString;
begin
  Asked := SwitchValue('/REGLAGES');
  if CompareText(Asked, 'supprimer') = 0 then
    Result := True
  else if (CompareText(Asked, 'garder') = 0) or UninstallSilent then
    Result := False
  else if not DirExists(SettingsFolder) then
    Result := False
  else
  begin
    SetArrayLength(Labels, 2);
    Labels[0] := 'Supprimer mes réglages';
    Labels[1] := 'Conserver mes réglages';
    Result := TaskDialogMsgBox('Que faire de vos réglages ?',
      'Vos fiches et vos sauvegardes ne sont jamais supprimées : votre coffre reste où il est.' + #13#10#13#10 +
      'Vos réglages sont ce que kyfRev retient sur cet ordinateur : le dernier coffre ouvert, l''apparence, les raccourcis, les extensions installées et la clé retenue d''un coffre chiffré.' + #13#10#13#10 +
      'Supprimés, une prochaine installation repartira de zéro : elle ne rouvrira pas votre coffre d''elle-même, et un coffre chiffré redemandera son mot de passe. Conservés, elle retrouvera votre coffre et vos choix.',
      mbConfirmation, MB_YESNO, Labels, 0) = IDYES;
  end;
  if Result then
    Log('Réglages : à supprimer.')
  else
    Log('Réglages : conservés.');
end;

{ Retire les réglages : seulement ce que kyfRev écrit dans son dossier, jamais un dossier inconnu ni un coffre. Les dossiers
  ne sont retirés que vides. }
procedure RemoveSettings;
var
  Own, Profile: String;
begin
  Own := SettingsFolder;
  Profile := ExpandConstant('{localappdata}\kyfRev');
  Log('Réglages : suppression dans ' + Own + '.');
  if not DirExists(Own) then
    Log('Réglages : ' + Own + ' n''existe pas.')
  else
  begin
    if HoldsVault(Own) then
    begin
      Log('Réglages : ' + Own + ' est un coffre, rien n''y est retiré.');
      Exit;
    end;
    { config-locale.json (dernier coffre), preferences.json, seance.json, cles-retenues.json ; le journal. Une écriture que
      kyfRev n'a pas finie (fermé net pendant qu'il enregistrait) laisse son fichier « .ecriture » à côté : il s'en va aussi. }
    RemoveOwnedFiles(Own + '\*.json');
    RemoveOwnedFiles(Own + '\*.ecriture');
    RemoveOwnedFiles(Own + '\*.log');
    RemoveOwnedFolder(Own + '\WebView2');
    RemoveOwnedFolder(Own + '\WebView2-extensions');
    RemoveOwnedFolder(Own + '\extensions');
    RemoveOwnedFolder(Own + '\catalogue');
    RemoveOwnedFolder(Own + '\mises-a-jour');
    RemoveDir(Own);
  end;
  { Le dernier coffre de la 0.x, que cette version relit à son premier lancement : retiré seulement si la 0.x n'est plus
    installée, puisqu'elle s'en sert encore sinon. Le reste de son dossier n'est pas touché. }
  if LegacyFolder = '' then
    DeleteFile(Profile + '\config-locale.json');
  RemoveDir(Profile);
end;

var
  { La réponse à la question des réglages, posée avant de retirer kyfRev et appliquée après. }
  RemovesSettings: Boolean;

{ kyfRev proposé pour les fichiers .md (rangée 35C), si l'utilisateur l'a demandé dans Paramètres › Démarrage : seul ce que
  kyfRev a écrit s'en va, son type de fichier et son nom dans « Ouvrir avec ». Le reste de .md n'est pas touché. }
procedure RemoveMarkdownAssociation;
begin
  if RegKeyExists(HKCU, 'Software\Classes\kyfRev.Markdown') then
  begin
    RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\kyfRev.Markdown');
    Log('Fichiers .md : kyfRev n''est plus proposé.');
  end;
  RegDeleteValue(HKCU, 'Software\Classes\.md\OpenWithProgids', 'kyfRev.Markdown');
end;

{ La comparaison de Windows pour les chemins : la casse ne compte dans aucun alphabet. CompareText ne plie que l'ASCII
  (« Élan » et « élan » différeraient), et AnsiUppercase passe par la page de code du poste : hors d'elle, deux chemins
  différents de même longueur se confondraient. }
function CompareStringOrdinal(S1: String; Count1: Integer; S2: String; Count2: Integer; IgnoreCase: BOOL): Integer;
  external 'CompareStringOrdinal@kernel32.dll stdcall uninstallonly';

{ kyfRev lancé à l'ouverture de session, si la personne l'a demandé dans Paramètres › Démarrage : oubliée là,
  l'inscription ferait chercher à Windows un programme absent. Elle n'est retirée que si elle lance cette installation : sa
  commande commence par le chemin de kyfRev.exe, guillemets compris, quoi qu'il y ait derrière (« --barre-etat »). Celle
  d'une copie portable, ou d'un chemin qui commence pareil et se prolonge, reste ; une valeur qui n'est pas du texte aussi. }
procedure RemoveSessionStartup;
var
  Command, Own, Start: String;
begin
  if not RegQueryStringValue(HKCU, RunKey, 'kyfRev', Command) then
    Exit;
  Own := '"' + ExpandConstant('{app}\kyfRev.exe') + '"';
  Start := Copy(Command, 1, Length(Own));
  if CompareStringOrdinal(Start, Length(Start), Own, Length(Own), True) <> CSTR_EQUAL then
    Log('Ouverture de session : l''inscription « kyfRev » lance un autre programme, elle reste.')
  else if RegDeleteValue(HKCU, RunKey, 'kyfRev') then
    Log('Ouverture de session : l''inscription de kyfRev est retirée.')
  else
    Log('Ouverture de session : l''inscription de kyfRev n''a pas pu être retirée.');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  Log(Format('Réglages : étape %d de la désinstallation, suppression demandée : %d.', [Ord(CurUninstallStep), Ord(RemovesSettings)]));
  if CurUninstallStep = usUninstall then
  begin
    RemovesSettings := SettingsToRemove;
    RemoveMarkdownAssociation;
    RemoveSessionStartup;
  end
  else if (CurUninstallStep = usPostUninstall) and RemovesSettings then
    RemoveSettings;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    InstallWebView2;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if InLegacyFolder and not IsUpdate then
    Result := 'kyfRev 0.x est installé dans ce dossier, et le retirer plus tard y effacerait aussi cette version. Rien n''a été modifié. Installez kyfRev pour vous seul, ou choisissez un autre dossier.'
  else if NewerInstalled then
    Result := FmtMessage('Une version plus récente de kyfRev (%1) est déjà installée sur cet ordinateur. Cette installation, en version %2, ne la remplace pas : rien n''est modifié.', [InstalledVersion, '{#Version}'])
  else
    Result := '';
end;
