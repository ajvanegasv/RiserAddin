; Inno Setup 6 script for RiserAddIn (Autodesk Revit 2023-2027 Plugin + Antigravity MCP Server)

#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#ifndef StagingDir
  #define StagingDir "staging"
#endif

#ifndef OutputDir
  #define OutputDir "output"
#endif

#define MyAppName "RiserAddIn"
#define MyAppPublisher "RiserAddIn"
#define McpExeName "RiserAddIn.McpServer.exe"

[Setup]
AppId={{5A7ABE7C-241B-431E-AC22-DAC82B68085E}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\RiserAddIn
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir={#OutputDir}
OutputBaseFilename=RiserAddIn-Setup-{#MyAppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayName=RiserAddIn (Plugin Revit + MCP)
CloseApplications=yes

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
; Spanish messages
spanish.TypeCustom=Instalación personalizada
spanish.CompRevitGroup=Plugin de Autodesk Revit
spanish.CompRevit2023=Autodesk Revit 2023
spanish.CompRevit2024=Autodesk Revit 2024
spanish.CompRevit2025=Autodesk Revit 2025
spanish.CompRevit2026=Autodesk Revit 2026
spanish.CompRevit2027=Autodesk Revit 2027
spanish.CompMcp=Servidor MCP para Antigravity (RiserAddIn.McpServer)
spanish.TaskGroupAntigravity=Configuración de Antigravity:
spanish.TaskConfigureAntigravity=Configurar automáticamente el servidor MCP "riser-mep" en Antigravity (mcp_config.json)
spanish.LaunchUserGuide=Abrir la guía rápida de uso (USER-GUIDE.txt)
spanish.DetectedLabel=Detectado
spanish.ConfiguringAntigravityStatus=Configurando servidor MCP "riser-mep" en Antigravity...
spanish.RevitRunningPrompt=Autodesk Revit se encuentra en ejecución.%n%nCierra todas las ventanas de Revit y haz clic en Reintentar para continuar con la instalación, o en Cancelar para salir.
spanish.NoRevitDetectedInfo=No se detectó automáticamente ninguna instalación de Autodesk Revit 2023–2027 en este equipo.%n%nPuedes marcar manualmente las versiones de Revit que deseas instalar o instalar únicamente el servidor MCP.
spanish.SelectAtLeastOneComponent=Debes seleccionar al menos un componente para instalar (una versión de Revit o el Servidor MCP).

; English messages
english.TypeCustom=Custom installation
english.CompRevitGroup=Autodesk Revit Plugin
english.CompRevit2023=Autodesk Revit 2023
english.CompRevit2024=Autodesk Revit 2024
english.CompRevit2025=Autodesk Revit 2025
english.CompRevit2026=Autodesk Revit 2026
english.CompRevit2027=Autodesk Revit 2027
english.CompMcp=MCP Server for Antigravity (RiserAddIn.McpServer)
english.TaskGroupAntigravity=Antigravity Configuration:
english.TaskConfigureAntigravity=Automatically configure the "riser-mep" MCP server in Antigravity (mcp_config.json)
english.LaunchUserGuide=Open quick start user guide (USER-GUIDE.txt)
english.DetectedLabel=Detected
english.ConfiguringAntigravityStatus=Configuring "riser-mep" MCP server in Antigravity...
english.RevitRunningPrompt=Autodesk Revit is currently running.%n%nPlease close all Revit windows and click Retry to continue installation, or Cancel to exit.
english.NoRevitDetectedInfo=No Autodesk Revit 2023–2027 installation was automatically detected on this machine.%n%nYou can manually select the Revit version(s) you want to install, or install only the MCP server.
english.SelectAtLeastOneComponent=Please select at least one component to install (a Revit version or the MCP Server).

[Types]
Name: "custom"; Description: "{cm:TypeCustom}"; Flags: iscustom

[Components]
Name: "revit"; Description: "{cm:CompRevitGroup}"; Types: custom
Name: "revit\r2023"; Description: "{cm:CompRevit2023}"; Types: custom
Name: "revit\r2024"; Description: "{cm:CompRevit2024}"; Types: custom
Name: "revit\r2025"; Description: "{cm:CompRevit2025}"; Types: custom
Name: "revit\r2026"; Description: "{cm:CompRevit2026}"; Types: custom
Name: "revit\r2027"; Description: "{cm:CompRevit2027}"; Types: custom
Name: "mcp"; Description: "{cm:CompMcp}"; Types: custom

[Tasks]
Name: "configure_antigravity"; Description: "{cm:TaskConfigureAntigravity}"; GroupDescription: "{cm:TaskGroupAntigravity}"; Components: mcp

[Files]
; Autodesk Revit 2023 Add-in
Source: "{#StagingDir}\revit\2023\RiserAddIn.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023"; Components: revit\r2023; Flags: ignoreversion
Source: "{#StagingDir}\revit\2023\RiserAddIn\*"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2023\RiserAddIn"; Components: revit\r2023; Flags: ignoreversion recursesubdirs createallsubdirs

; Autodesk Revit 2024 Add-in
Source: "{#StagingDir}\revit\2024\RiserAddIn.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024"; Components: revit\r2024; Flags: ignoreversion
Source: "{#StagingDir}\revit\2024\RiserAddIn\*"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2024\RiserAddIn"; Components: revit\r2024; Flags: ignoreversion recursesubdirs createallsubdirs

; Autodesk Revit 2025 Add-in
Source: "{#StagingDir}\revit\2025\RiserAddIn.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025"; Components: revit\r2025; Flags: ignoreversion
Source: "{#StagingDir}\revit\2025\RiserAddIn\*"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2025\RiserAddIn"; Components: revit\r2025; Flags: ignoreversion recursesubdirs createallsubdirs

; Autodesk Revit 2026 Add-in
Source: "{#StagingDir}\revit\2026\RiserAddIn.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026"; Components: revit\r2026; Flags: ignoreversion
Source: "{#StagingDir}\revit\2026\RiserAddIn\*"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2026\RiserAddIn"; Components: revit\r2026; Flags: ignoreversion recursesubdirs createallsubdirs

; Autodesk Revit 2027 Add-in
Source: "{#StagingDir}\revit\2027\RiserAddIn.addin"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027"; Components: revit\r2027; Flags: ignoreversion
Source: "{#StagingDir}\revit\2027\RiserAddIn\*"; DestDir: "{userappdata}\Autodesk\Revit\Addins\2027\RiserAddIn"; Components: revit\r2027; Flags: ignoreversion recursesubdirs createallsubdirs

; MCP Server
Source: "{#StagingDir}\mcp\*"; DestDir: "{app}\McpServer"; Components: mcp; Flags: ignoreversion recursesubdirs createallsubdirs

; Configuration helper script
Source: "scripts\configure-mcp.ps1"; DestDir: "{app}\Scripts"; Components: mcp; Flags: ignoreversion

; User guide
Source: "USER-GUIDE.txt"; DestDir: "{app}"; Flags: ignoreversion

[Run]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\Scripts\configure-mcp.ps1"" -Action Install -ServerName ""riser-mep"" -ExecutablePath ""{app}\McpServer\{#McpExeName}"""; StatusMsg: "{cm:ConfiguringAntigravityStatus}"; Tasks: configure_antigravity; Flags: runhidden waituntilterminated
Filename: "{app}\USER-GUIDE.txt"; Description: "{cm:LaunchUserGuide}"; Flags: postinstall shellexec skipifsilent unchecked

[UninstallRun]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\Scripts\configure-mcp.ps1"" -Action Remove -ServerName ""riser-mep"""; Components: mcp; Tasks: configure_antigravity; Flags: runhidden waituntilterminated; RunOnceId: "RemoveAntigravityMcp"

[UninstallDelete]
Type: files; Name: "{app}\mcp-config.log"
Type: files; Name: "{localappdata}\RiserAddIn\mcp-config.log"

[Code]
var
  RevitYears: array[0..4] of String;
  RevitDetected: array[0..4] of Boolean;
  DetectedRevitCount: Integer;
  ShownNoRevitNotice: Boolean;

function IsRevitVersionInstalled(const Year: String): Boolean;
begin
  Result :=
    RegKeyExists(HKLM64, 'SOFTWARE\Autodesk\Revit\Autodesk Revit ' + Year) or
    RegKeyExists(HKLM64, 'SOFTWARE\Autodesk\Revit\' + Year) or
    DirExists(ExpandConstant('{commonpf64}\Autodesk\Revit ' + Year)) or
    DirExists(ExpandConstant('{userappdata}\Autodesk\Revit\Addins\' + Year)) or
    DirExists(ExpandConstant('{commonappdata}\Autodesk\Revit\Addins\' + Year));
end;

function HasComponentsCliParam(): Boolean;
var
  I: Integer;
begin
  Result := False;
  for I := 1 to ParamCount do
  begin
    if CompareText(Copy(ParamStr(I), 1, 12), '/COMPONENTS=') = 0 then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function IsRevitRunning(): Boolean;
var
  ResultCode: Integer;
begin
  Result := False;
  if Exec(ExpandConstant('{cmd}'),
    '/C tasklist /FI "IMAGENAME eq Revit.exe" /NH | findstr /I "Revit.exe"',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    Result := (ResultCode = 0);
  end;
end;

function InitializeSetup(): Boolean;
var
  Response: Integer;
begin
  Result := True;
  if not WizardSilent then
  begin
    while IsRevitRunning() do
    begin
      Response := MsgBox(CustomMessage('RevitRunningPrompt'), mbConfirmation, MB_RETRYCANCEL);
      if Response = IDCANCEL then
      begin
        Result := False;
        Exit;
      end;
    end;
  end;
end;

procedure InitializeWizard();
var
  I, J: Integer;
  SelectionList: String;
  Caption: String;
  DetectedSuffix: String;
begin
  RevitYears[0] := '2023';
  RevitYears[1] := '2024';
  RevitYears[2] := '2025';
  RevitYears[3] := '2026';
  RevitYears[4] := '2027';

  DetectedRevitCount := 0;
  ShownNoRevitNotice := False;

  SelectionList := '!revit,mcp';

  for I := 0 to 4 do
  begin
    RevitDetected[I] := IsRevitVersionInstalled(RevitYears[I]);
    if RevitDetected[I] then
    begin
      DetectedRevitCount := DetectedRevitCount + 1;
      SelectionList := SelectionList + ',revit\r' + RevitYears[I];
    end
    else
    begin
      SelectionList := SelectionList + ',!revit\r' + RevitYears[I];
    end;
  end;

  if not HasComponentsCliParam() then
  begin
    WizardSelectComponents(SelectionList);
  end;

  DetectedSuffix := ' (' + CustomMessage('DetectedLabel') + ')';
  for I := 0 to 4 do
  begin
    if RevitDetected[I] then
    begin
      for J := 0 to WizardForm.ComponentsList.Items.Count - 1 do
      begin
        Caption := WizardForm.ComponentsList.ItemCaption[J];
        if (Pos(RevitYears[I], Caption) > 0) and (Pos(DetectedSuffix, Caption) = 0) then
        begin
          WizardForm.ComponentsList.ItemCaption[J] := Caption + DetectedSuffix;
          Break;
        end;
      end;
    end;
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpSelectComponents) and (DetectedRevitCount = 0) and (not ShownNoRevitNotice) and (not WizardSilent) then
  begin
    ShownNoRevitNotice := True;
    MsgBox(CustomMessage('NoRevitDetectedInfo'), mbInformation, MB_OK);
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  I: Integer;
  AnySelected: Boolean;
begin
  Result := True;
  if CurPageID = wpSelectComponents then
  begin
    AnySelected := WizardIsComponentSelected('mcp');
    if not AnySelected then
    begin
      for I := 0 to 4 do
      begin
        if WizardIsComponentSelected('revit\r' + RevitYears[I]) then
        begin
          AnySelected := True;
          Break;
        end;
      end;
    end;

    if not AnySelected then
    begin
      MsgBox(CustomMessage('SelectAtLeastOneComponent'), mbError, MB_OK);
      Result := False;
    end;
  end;
end;
