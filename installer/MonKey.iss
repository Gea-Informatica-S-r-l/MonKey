; Setup di MonKey per Windows (Inno Setup 6.7).
; Aggiornamenti: MonKey (Update\UpdateChecker.cs) scarica il setup di una release e lo avvia con
;   /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /restart=1
; usando le scelte dell'installazione precedente; con /restart=1 alla fine riapre MonKey.
; Non si compila a mano: lo fa installer\Build-Setup.ps1, che pubblica l'app e passa
;   /DAppVersion=0.1.0  /DPublishDir=...\publish\win-x64  [/DSign /Smonkey=...]
; Con /DSign il setup e il programma di disinstallazione vengono firmati con il comando "monkey" (signtool).

#ifndef AppVersion
  #error Manca /DAppVersion: usa installer\Build-Setup.ps1
#endif
#ifndef PublishDir
  #error Manca /DPublishDir: usa installer\Build-Setup.ps1
#endif

#define AppName "MonKey"
#define AppExe "MonKey.exe"
#define Publisher "Gea Informatica S.r.l."
#define RepoUrl "https://github.com/Gea-Informatica-S-r-l/MonKey"

; Voci scaricate a richiesta: stessi file e impronte di tools\Get-PiperVoices.ps1 (da tenere allineati).
#define VoicesUrl "https://huggingface.co/rhasspy/piper-voices/resolve/main/it/it_IT"
#define RiccardoOnnx "it_IT-riccardo-x_low.onnx"
#define RiccardoOnnxSha "1368de15f123275a7ef951c9e5e30be0f58a032daa14a0da44037443c1d1d21b"
#define RiccardoJson "it_IT-riccardo-x_low.onnx.json"
#define RiccardoJsonSha "146ab9c634afe524e9fb7530f2510df7a42fb1db56b52658ca1fb3d98001a62a"
#define RiccardoSize 28134952

[Setup]
; AppId identifica MonKey per aggiornamenti e disinstallazione: non va mai cambiato.
AppId={{1BB579E9-EFE4-4397-AAE1-96D7D4270CBC}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#Publisher}
AppPublisherURL={#RepoUrl}
AppSupportURL={#RepoUrl}/issues
AppCopyright=© {#Publisher}
VersionInfoVersion={#AppVersion}
VersionInfoCompany={#Publisher}
VersionInfoDescription=Installazione di {#AppName}
; In Program Files per tutti gli utenti: è anche il requisito di uiAccess. Niente pagina per cambiare cartella.
DefaultDirName={autopf}\{#AppName}
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
LicenseFile=..\LICENSE
WizardStyle=modern
WizardImageFile=WizardImage.png
WizardSmallImageFile=WizardSmallImage.png
SetupIconFile=..\src\MonKey.Spike\MonKey.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
; Se MonKey è aperto, il setup lo chiude prima di sostituire i file.
CloseApplications=yes
RestartApplications=no
Compression=lzma2/max
SolidCompression=yes
OutputDir=..\publish\setup
OutputBaseFilename=MonKey-Setup-{#AppVersion}
#ifdef Sign
SignTool=monkey
SignedUninstaller=yes
#endif

[Languages]
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"

[Messages]
it.WelcomeLabel2=Questa procedura installa [name/ver] sul computer.%n%nMonKey è una tastiera a tasti grandi per lo schermo touch.%n%nChiudi le altre applicazioni prima di continuare.
it.WizardSelectComponents=Voci
it.SelectComponentsDesc=Scegli le voci per far parlare MonKey.
it.SelectComponentsLabel2=Serena è sempre inclusa. Riccardo si scarica da internet durante l'installazione.%nLe voci di Windows funzionano sempre, anche senza queste.
it.WizardSelectTasks=Opzioni
it.SelectTasksDesc=Cosa deve fare l'installazione?
it.SelectTasksLabel2=Scegli le opzioni, poi fai clic su Avanti.
it.FinishedLabel=MonKey è installato.%n%nAl primo avvio MonKey ti aiuta a scegliere lo schermo della tastiera e a provare la voce.

[Types]
; Un solo tipo: la pagina delle voci mostra solo le caselle, senza l'elenco dei tipi di installazione.
Name: "custom"; Description: "Personalizzata"; Flags: iscustom

[Components]
Name: "serena"; Description: "Serena, voce femminile (inclusa)"; Types: custom; Flags: fixed
Name: "riccardo"; Description: "Riccardo, voce maschile (da scaricare, 28 MB)"; ExtraDiskSpaceRequired: {#RiccardoSize}

[Tasks]
Name: "desktopicon"; Description: "Crea un'icona sul desktop"
Name: "autostart"; Description: "Avvia MonKey all'accesso a Windows"; Flags: unchecked
Name: "updates"; Description: "Controlla su internet se ci sono aggiornamenti (si può cambiare dalle opzioni)"

[Files]
; Tutta la cartella pubblicata (self-contained: .NET, Avalonia, ONNX Runtime, espeak-ng, dizionari, licenze, Serena).
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Riccardo, scaricato in {tmp} dalla pagina di download (vedi [Code]); se il download non è riuscito si salta.
Source: "{tmp}\{#RiccardoOnnx}"; DestDir: "{app}\Voices"; Components: riccardo; Flags: external ignoreversion skipifsourcedoesntexist
Source: "{tmp}\{#RiccardoJson}"; DestDir: "{app}\Voices"; Components: riccardo; Flags: external ignoreversion skipifsourcedoesntexist

[InstallDelete]
; Fino alla 0.1.0 l'eseguibile si chiamava MonKey.Spike.exe: aggiornando, i file col nome vecchio si tolgono.
Type: files; Name: "{app}\MonKey.Spike.exe"
Type: files; Name: "{app}\MonKey.Spike.dll"
Type: files; Name: "{app}\MonKey.Spike.deps.json"
Type: files; Name: "{app}\MonKey.Spike.runtimeconfig.json"

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Avvio all'accesso, per tutti gli utenti del computer (si può spegnere da Gestione attività > App di avvio).
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; \
  ValueData: """{app}\{#AppExe}"""; Tasks: autostart; Flags: uninsdeletevalue
; Senza l'opzione, un avvio automatico lasciato da un'installazione precedente si toglie.
Root: HKLM; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "{#AppName}"; \
  Flags: deletevalue; Tasks: not autostart

; Controllo degli aggiornamenti scelto qui: MonKey lo usa finché l'utente non sceglie nelle opzioni.
Root: HKLM; Subkey: "Software\MonKey"; Flags: uninsdeletekey
Root: HKLM; Subkey: "Software\MonKey"; ValueType: dword; ValueName: "CheckUpdates"; ValueData: 1; Tasks: updates
Root: HKLM; Subkey: "Software\MonKey"; ValueType: dword; ValueName: "CheckUpdates"; ValueData: 0; Tasks: not updates

[Run]
; Parte come l'utente che ha avviato il setup, non come amministratore.
Filename: "{app}\{#AppExe}"; Description: "Avvia MonKey adesso"; Flags: postinstall nowait skipifsilent runasoriginaluser
; Aggiornamento avviato da MonKey (/restart=1): lo riapre, sempre come l'utente che lo stava usando.
Filename: "{app}\{#AppExe}"; Flags: nowait runasoriginaluser; Check: RestartRequested

[Code]
var
  DownloadPage: TDownloadWizardPage;

function RestartRequested: Boolean;
begin
  Result := ExpandConstant('{param:restart|0}') = '1';
end;

// Riccardo già installato e intatto (aggiornamento): non serve scaricarlo di nuovo.
function RiccardoInstalled: Boolean;
var
  Onnx, Json: String;
begin
  Onnx := ExpandConstant('{app}\Voices\{#RiccardoOnnx}');
  Json := ExpandConstant('{app}\Voices\{#RiccardoJson}');
  Result := FileExists(Onnx) and FileExists(Json) and
    (CompareText(GetSHA256OfFile(Onnx), '{#RiccardoOnnxSha}') = 0) and (CompareText(GetSHA256OfFile(Json), '{#RiccardoJsonSha}') = 0);
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage('Scaricamento delle voci', 'Ogni file scaricato viene controllato prima di installarlo.', nil);
  DownloadPage.ShowBaseNameInsteadOfUrl := True;
end;

// Scarica le voci scelte prima dell'installazione. Se non riesce (niente internet, file diverso) lo dice
// e l'installazione continua senza quella voce.
function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpReady) and WizardIsComponentSelected('riccardo') and not RiccardoInstalled then begin
    DownloadPage.Clear;
    DownloadPage.Add('{#VoicesUrl}/riccardo/x_low/{#RiccardoOnnx}', '{#RiccardoOnnx}', '{#RiccardoOnnxSha}');
    DownloadPage.Add('{#VoicesUrl}/riccardo/x_low/{#RiccardoJson}', '{#RiccardoJson}', '{#RiccardoJsonSha}');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
      except
        // Una voce a metà non serve: si tolgono entrambi i file.
        DeleteFile(ExpandConstant('{tmp}\{#RiccardoOnnx}'));
        DeleteFile(ExpandConstant('{tmp}\{#RiccardoJson}'));
        if DownloadPage.AbortedByUser then
          Log('Download di Riccardo annullato.')
        else
          SuppressibleMsgBox('Non è stato possibile scaricare la voce di Riccardo (' + GetExceptionMessage + ').' + #13#10 + #13#10 +
            'MonKey si installa lo stesso, con Serena e le voci di Windows.', mbInformation, MB_OK, IDOK);
      end;
    finally
      DownloadPage.Hide;
    end;
  end;
end;

// Disinstallazione: le frasi, le parole imparate e le opzioni dell'utente restano, salvo che si scelga di toglierle.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
begin
  if CurUninstallStep = usPostUninstall then begin
    Data := ExpandConstant('{localappdata}\MonKey');
    if DirExists(Data) and
       (SuppressibleMsgBox('Eliminare anche le frasi pronte, le parole imparate e le opzioni di MonKey?' + #13#10 + #13#10 +
          'Se pensi di reinstallare MonKey, rispondi No.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES) then
      DelTree(Data, True, True, True);
  end;
end;
