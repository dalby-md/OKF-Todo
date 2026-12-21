#define AppName "OKF Todo"
#define AppPublisher "OKF Todo"
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{8FAE17DA-240D-43E7-876C-7BF9AFB71387}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\Okf-Todo
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0
OutputDir=..\artifacts\installer
OutputBaseFilename=Okf-Todo-{#AppVersion}-win-x64-setup
SetupIconFile=..\Okf-Todo\wwwroot\favicon.ico
UninstallDisplayIcon={app}\Okf-Todo.exe
LicenseFile=..\LICENSE
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
#ifdef TestNoSystemChanges
AppMutex=OkfTodoSingleInstance_InstallerTest
CreateUninstallRegKey=no
#else
AppMutex=OkfTodoSingleInstance
#endif
CloseApplications=yes
RestartApplications=no

[Files]
Source: "..\artifacts\installer\staging\core\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\artifacts\installer\staging\okf\*"; DestDir: "{app}\okf"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\artifacts\installer\staging\integration\README.md"; DestDir: "{app}\integration"; Flags: ignoreversion

#ifndef TestNoSystemChanges
[Icons]
Name: "{group}\OKF Todo"; Filename: "{app}\Okf-Todo.exe"; WorkingDir: "{app}"; IconFilename: "{app}\Okf-Todo.exe"
#endif

[Run]
Filename: "{app}\Okf-Todo.exe"; Description: "Launch OKF Todo"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\integration\mcp-config.json"
Type: filesandordirs; Name: "{app}\mcp"
Type: dirifempty; Name: "{app}\integration"
Type: dirifempty; Name: "{app}\okf\todo-database"
Type: dirifempty; Name: "{app}\okf"

[Code]
procedure RemovePreviouslyInstalledMcpFiles;
begin
  DelTree(ExpandConstant('{app}\mcp'), True, True, True);
  DeleteFile(ExpandConstant('{app}\integration\mcp-config.json'));
end;

function JsonEscapePath(const Value: String): String;
begin
  Result := Value;
  StringChangeEx(Result, '\', '\\', True);
  StringChangeEx(Result, '"', '\"', True);
end;

procedure WriteMcpConfig;
var
  ConfigLines: TArrayOfString;
  ConfigPath: String;
  ExecutablePath: String;
begin
  ForceDirectories(ExpandConstant('{app}\integration'));
  ExecutablePath := JsonEscapePath(ExpandConstant('{app}\Okf-Todo.exe'));
  ConfigLines := [
    '{',
    '  "mcpServers": {',
    '    "okf-todo": {',
    '      "command": "' + ExecutablePath + '",',
    '      "args": ["--mcp"]',
    '    }',
    '  }',
    '}'
  ];
  ConfigPath := ExpandConstant('{app}\integration\mcp-config.json');
  if not SaveStringsToUTF8FileWithoutBOM(ConfigPath, ConfigLines, False) then
    RaiseException('Could not write UTF-8 MCP configuration to ' + ConfigPath);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
    RemovePreviouslyInstalledMcpFiles;

  if CurStep = ssPostInstall then
    WriteMcpConfig;
end;
