; A parte que copia os arquivos. A janela que a pessoa vê é a Janela.xaml; quem junta tudo é o build.ps1 -Instalador.
#define Versao "1.0.1"
[Setup]
AppId={{7B0C6E52-3A0E-4C57-9C41-5E0D1E0A7F10}
AppName=NovaLauncher
AppVersion={#Versao}
AppPublisher=Lucas Arlen
DefaultDirName={autopf}\NovaLauncher
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir={#Saida}
OutputBaseFilename=interno
SetupIconFile=..\src\nova.ico
UninstallDisplayIcon={app}\NovaLauncher.exe
VersionInfoVersion={#Versao}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "mesa"; Description: "Criar um atalho na área de trabalho"

[Files]
Source: "{#Origem}\NovaLauncher.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Origem}\*.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "Licencas.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#Saida}\NovaLauncher-Remover.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\NovaLauncher"; Filename: "{app}\NovaLauncher.exe"
Name: "{autodesktop}\NovaLauncher"; Filename: "{app}\NovaLauncher.exe"; Tasks: mesa

; Se a pessoa ligou "Iniciar com o Windows", o registro sai junto com o programa.
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "NovaLauncher"; Flags: dontcreatekey uninsdeletevalue

[Run]
Filename: "{app}\NovaLauncher.exe"; Description: "Abrir o NovaLauncher"; Flags: nowait postinstall skipifsilent

[Code]
{ /andamento=<arquivo> conta à janela quanto já foi feito. }
procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
var Note: String;
begin
  Note := ExpandConstant('{param:andamento}');
  if (Note <> '') and (MaxProgress > 0) then SaveStringToFile(Note, IntToStr(Round(CurProgress * 100.0 / MaxProgress)), False);
end;

{ /dados=<pasta> leva a biblioteca de uma cópia portátil, se ainda não houver uma instalada. }
procedure CurStepChanged(Step: TSetupStep);
var From, Dest: String; Code: Integer;
begin
  if Step <> ssPostInstall then exit;
  From := ExpandConstant('{param:dados}');
  Dest := ExpandConstant('{param:destino|{userappdata}\NovaLauncher}');
  if (From <> '') and DirExists(From) and not FileExists(Dest + '\biblioteca.json') then
    Exec(ExpandConstant('{sys}\robocopy.exe'), '"' + RemoveBackslash(From) + '" "' + Dest + '" /E /NJH /NJS', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

{ Favoritos, coleções e tempo de jogo só saem se a pessoa quiser. }
procedure CurUninstallStepChanged(Step: TUninstallStep);
var Data: String;
begin
  if (Step <> usPostUninstall) or UninstallSilent then exit;
  Data := ExpandConstant('{userappdata}\NovaLauncher');
  if DirExists(Data) and (MsgBox('Apagar também seus favoritos, coleções e tempo de jogo?' + #13#10 + 'Os jogos não são afetados.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES) then
    DelTree(Data, True, True, True);
end;
