; VOC kurulum betiği (Inno Setup 6)
; Derleme: build-installer.ps1 (önce bağımsız yayın paketi üretir, sonra bu betiği derler)

#define AppName "VOC"
#ifndef AppVersion
  #define AppVersion "1.0.5"
#endif
#define AppExe "VOC.exe"
#ifndef SourceDir
  #define SourceDir "..\dist\VOC-sc"
#endif

[Setup]
AppId={{5B8E2F4A-9C1D-4E7B-A3F6-0D2C8B1E7A55}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=TH3
AppPublisherURL=https://github.com/eren-agalar/VOC
AppSupportURL=https://github.com/eren-agalar/VOC/issues
AppUpdatesURL=https://github.com/eren-agalar/VOC/releases
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
OutputDir=..\dist
OutputBaseFilename=VOC-Setup-{#AppVersion}
SetupIconFile=..\src\VOC\Assets\voc.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "assoc"; Description: "Video ve müzik dosyaları için ""Birlikte aç"" listesine ekle"; GroupDescription: "Dosya ilişkilendirme:"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\{cm:UninstallProgram,{#AppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Uygulama kaydı: Windows "Birlikte aç" menüsünde VOC görünsün
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "{#AppName}"; Flags: uninsdeletekey; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\DefaultIcon"; ValueType: string; ValueData: "{app}\{#AppExe},0"; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\VOC.Media"; ValueType: string; ValueData: "VOC medya dosyası"; Flags: uninsdeletekey; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\VOC.Media\DefaultIcon"; ValueType: string; ValueData: "{app}\{#AppExe},0"; Tasks: assoc
Root: HKA; Subkey: "Software\Classes\VOC.Media\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: assoc
; Varsayılan uygulamayı değiştirmeden yalnız "Birlikte aç" listesine eklenir
#define Ext(e) 'Root: HKA; Subkey: "Software\Classes\.' + e + '\OpenWithProgids"; ValueType: string; ValueName: "VOC.Media"; ValueData: ""; Flags: uninsdeletevalue; Tasks: assoc'
#emit Ext("mp4")
#emit Ext("mkv")
#emit Ext("avi")
#emit Ext("mov")
#emit Ext("wmv")
#emit Ext("webm")
#emit Ext("flv")
#emit Ext("m4v")
#emit Ext("mpg")
#emit Ext("mpeg")
#emit Ext("ts")
#emit Ext("m2ts")
#emit Ext("3gp")
#emit Ext("mp3")
#emit Ext("flac")
#emit Ext("wav")
#emit Ext("m4a")
#emit Ext("ogg")
#emit Ext("opus")
#emit Ext("m3u")
#emit Ext("m3u8")

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
; Uygulama içinden başlatılan sessiz güncellemeden sonra VOC yeniden açılır
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser; Check: IsAutoUpdate

[Code]
function IsAutoUpdate: Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;
