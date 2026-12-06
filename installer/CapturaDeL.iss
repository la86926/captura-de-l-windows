; Instalador de Captura de L para Windows (Inno Setup 6)
#ifndef AppVer
  #define AppVer "1.0.0"
#endif

[Setup]
AppId={{8C1E2A6B-4F3D-4C1B-9E7A-2D5F6A7B8C9D}
AppName=Captura de L
AppVersion={#AppVer}
AppVerName=Captura de L {#AppVer}
AppPublisher=Luis Anto
DefaultDirName={localappdata}\Programs\Captura de L
DefaultGroupName=Captura de L
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
OutputDir=..\out
OutputBaseFilename=Captura de L {#AppVer} - Instalador
SetupIconFile=..\src\CapturaDeL\Assets\app.ico
UninstallDisplayIcon={app}\CapturaDeL.exe
UninstallDisplayName=Captura de L
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
CloseApplications=force
ChangesAssociations=yes
RestartApplications=no

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el escritorio"
Name: "startup"; Description: "Abrir Captura de L al iniciar Windows"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion

[Icons]
Name: "{userprograms}\Captura de L"; Filename: "{app}\CapturaDeL.exe"
Name: "{userdesktop}\Captura de L"; Filename: "{app}\CapturaDeL.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Captura de L"; ValueData: """{app}\CapturaDeL.exe"" --bandeja"; Tasks: startup; Flags: uninsdeletevalue
; «Abrir con › Captura de L» para imágenes (las capturas guardadas vuelven con sus anotaciones editables).
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Captura de L"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\CapturaDeL.exe"" --abrir ""%1"""
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".png"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".jpg"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".jpeg"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".bmp"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".gif"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".webp"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".tif"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".tiff"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\CapturaDeL.Imagen"; ValueType: string; ValueName: ""; ValueData: "Imagen (Captura de L)"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\CapturaDeL.Imagen\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\CapturaDeL.exe,0"
Root: HKCU; Subkey: "Software\Classes\CapturaDeL.Imagen\shell\open"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Captura de L"
Root: HKCU; Subkey: "Software\Classes\CapturaDeL.Imagen\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\CapturaDeL.exe"" --abrir ""%1"""
Root: HKCU; Subkey: "Software\Classes\.png\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Imagen"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.jpg\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Imagen"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.jpeg\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Imagen"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.bmp\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Imagen"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.gif\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Imagen"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\.webp\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Imagen"; ValueData: ""; Flags: uninsdeletevalue
; «Abrir con › Captura de L» para videos: se abren en el editor de video.
Root: HKCU; Subkey: "Software\Classes\CapturaDeL.Video"; ValueType: string; ValueName: ""; ValueData: "Video (Captura de L)"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\CapturaDeL.Video\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\CapturaDeL.exe,0"
Root: HKCU; Subkey: "Software\Classes\CapturaDeL.Video\shell\open"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Captura de L"
Root: HKCU; Subkey: "Software\Classes\CapturaDeL.Video\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\CapturaDeL.exe"" --abrir ""%1"""
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".mp4"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\.mp4\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Video"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".mov"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\.mov\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Video"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".m4v"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\.m4v\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Video"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".avi"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\.avi\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Video"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".mkv"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\.mkv\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Video"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".webm"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\.webm\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Video"; ValueData: ""; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\Applications\CapturaDeL.exe\SupportedTypes"; ValueType: string; ValueName: ".wmv"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\.wmv\OpenWithProgids"; ValueType: string; ValueName: "CapturaDeL.Video"; ValueData: ""; Flags: uninsdeletevalue

[Run]
Filename: "{app}\CapturaDeL.exe"; Description: "Abrir Captura de L"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM CapturaDeL.exe /F"; Flags: runhidden; RunOnceId: "CerrarCapturaDeL"
