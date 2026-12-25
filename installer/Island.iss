[Setup]
AppId=ClearIsland.Desktop
AppName=灵动岛
AppVersion=2026.12.25.1
VersionInfoVersion=2026.12.25.1
DefaultDirName={localappdata}\Programs\ClearIsland
DefaultGroupName=灵动岛
DisableProgramGroupPage=yes
DisableDirPage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0.17763
WizardStyle=modern
SetupIconFile=..\Island.ico
UninstallDisplayIcon={app}\灵动岛桌面版.exe
OutputDir=..\发布
OutputBaseFilename=灵动岛安装包-2026.12.25.1-x64
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
[Languages]
Name: "zhcn"; MessagesFile: "ChineseSimplified.isl"
[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "快捷方式"
[Files]
Source: "..\灵动岛桌面版.exe"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\灵动岛"; Filename: "{app}\灵动岛桌面版.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\灵动岛"; Filename: "{app}\灵动岛桌面版.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\灵动岛桌面版.exe"; Description: "启动灵动岛"; Flags: nowait postinstall skipifsilent; Check: CanLaunch
[Code]
function CanLaunch: Boolean;
begin
  Result := not CheckForMutexes('ClearDesk.Island.1');
end;
