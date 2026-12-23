#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef AppSource
  #error "Defina AppSource apontando para a pasta preparada do aplicativo."
#endif
#ifndef OutputDir
  #define OutputDir "."
#endif
#ifndef OutputBaseFilename
  #define OutputBaseFilename "SUB-Setup"
#endif

[Setup]
AppId={{A4A7A22E-229D-44B6-9D85-0A8BD0D4E425}
AppName=SUB - Sistema Único Bibliotecário
AppVersion={#AppVersion}
AppPublisher=LouasDev e colaboradores
DefaultDirName={autopf}\SUB
DefaultGroupName=SUB
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x86compatible x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseFilename}
SetupIconFile=..\SUB-SEEMG\sub-200x200px_icon.ico
UninstallDisplayIcon={app}\SUB.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
Uninstallable=yes
VersionInfoVersion={#AppVersion}
VersionInfoProductVersion={#AppVersion}
VersionInfoCompany=LouasDev
VersionInfoDescription=Instalador do SUB - Sistema Único Bibliotecário

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na Área de Trabalho para todos os usuários"; GroupDescription: "Atalhos:"; Flags: checkedonce

[Files]
Source: "{#AppSource}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Dirs]
Name: "{commonappdata}\SUB"; Permissions: admins-full system-full
Name: "{commonappdata}\SUB\Updater"; Permissions: admins-full system-full

[Icons]
Name: "{commonprograms}\SUB"; Filename: "{app}\SUB.exe"; WorkingDir: "{app}"
Name: "{commondesktop}\SUB"; Filename: "{app}\SUB.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\SUB.exe"; Description: "Abrir SUB"; Flags: postinstall nowait skipifsilent runasoriginaluser

[Code]
const
  Net48Release = 528040;
  Net48WebInstaller = 'https://go.microsoft.com/fwlink/?LinkId=2085155';

function Net48EstaInstalado: Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM,
    'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and
    (Release >= Net48Release);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Instalador: String;
  Parametros: String;
  CodigoSaida: Integer;
  Tamanho: Int64;
begin
  Result := '';
  if Net48EstaInstalado then
    exit;

  try
    Tamanho := DownloadTemporaryFile(Net48WebInstaller, 'ndp48-web.exe', '', nil);
  except
    Result :=
      'Este computador ainda não possui o Microsoft .NET Framework 4.8 e não foi possível baixá-lo pela internet.' + #13#10 + #13#10 +
      'Se este computador estiver sem internet (ambiente escolar/institucional), peça à equipe de TI para instalar o pacote offline do .NET Framework 4.8 e execute o instalador do SUB novamente.';
    exit;
  end;

  if Tamanho <= 0 then
  begin
    Result := 'O instalador do .NET Framework 4.8 não foi baixado corretamente. Verifique a conexão e tente novamente.';
    exit;
  end;

  Instalador := ExpandConstant('{tmp}\ndp48-web.exe');
  if WizardSilent then
    Parametros := '/q /norestart'
  else
    Parametros := '/passive /norestart';

  if not Exec(Instalador, Parametros, '', SW_SHOW, ewWaitUntilTerminated, CodigoSaida) then
  begin
    Result := 'Não foi possível iniciar a instalação do .NET Framework 4.8.';
    exit;
  end;

  if (CodigoSaida <> 0) and (CodigoSaida <> 3010) and (CodigoSaida <> 1641) then
    Result := 'A instalação do .NET Framework 4.8 falhou. Código: ' + IntToStr(CodigoSaida) + '.';
end;
