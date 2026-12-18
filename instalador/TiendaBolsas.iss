; Instalador del Sistema Tienda de Bolsas (Inno Setup 6)
#define Nombre "Tienda de Bolsas"
#define Version "1.2.0"
#define Autor "David Antony Castillon Chumpitaz"
#define Exe "TiendaBolsas.exe"

[Setup]
AppId={{6B1E2A9C-4D7F-4C1B-9E3A-7A2F5C8D1B40}
AppName={#Nombre}
AppVersion={#Version}
AppVerName={#Nombre} {#Version}
AppPublisher={#Autor}
AppCopyright=© 2026 {#Autor}
DefaultDirName={autopf}\TiendaBolsas
DefaultGroupName={#Nombre}
DisableProgramGroupPage=yes
; Se instala para el usuario actual sin pedir permisos de administrador.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=Salida
OutputBaseFilename=TiendaBolsas-Instalador-{#Version}
SetupIconFile=..\TiendaBolsas.App\Recursos\app.ico
UninstallDisplayIcon={app}\{#Exe}
UninstallDisplayName={#Nombre}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "escritorio"; Description: "Crear un acceso directo en el escritorio"; GroupDescription: "Accesos directos:"

[Files]
Source: "..\publicar\{#Exe}"; DestDir: "{app}"; Flags: ignoreversion
; Fuentes que usa el catálogo PDF
Source: "..\publicar\LatoFont\*"; DestDir: "{app}\LatoFont"; Flags: ignoreversion recursesubdirs skipifsourcedoesntexist

[Icons]
Name: "{group}\{#Nombre}"; Filename: "{app}\{#Exe}"
Name: "{group}\Desinstalar {#Nombre}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#Nombre}"; Filename: "{app}\{#Exe}"; Tasks: escritorio

[Run]
Filename: "{app}\{#Exe}"; Description: "Abrir {#Nombre}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Los datos de la tienda (%LOCALAPPDATA%\TiendaBolsas) NO se borran al desinstalar.
Type: filesandordirs; Name: "{app}"
